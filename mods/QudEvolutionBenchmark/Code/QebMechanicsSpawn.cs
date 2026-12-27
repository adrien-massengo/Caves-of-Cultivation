using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.AI;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;

// =====================================================================================================================
// v0.5.0 M4c-spawn: MECHANICS_LIBRARY.md section 4.6 (spawn factory and registry). Canonical ids: spawn, spawn.registry.
//
// State (section 1.4 C-SPAWN): every spawn is a dedicated qeb.spawn.* blueprint (ObjectBlueprints_QebSpawns.xml; native
// Forcefield/Stasisfield for the two field kinds) created with Temporary.AddHierarchically(obj, turns, null, owner,
// RootObjectValidateEveryTurn: true), which adds a native ExistenceSupport keyed to the owner. The owner carries the
// QebSpawnAnchor part (new class) that answers CheckExistenceSupportEvent: a spawn is supported only while the owner
// is alive and in the spawn's zone, so owner death and zone change expire spawns natively on the next turn tick or
// zone (de)activation. The owner ID list is the kernel's string property qeb.mech.spawns (QebMechanics.SpawnAdd/
// SpawnLive, resolved lazily and pruned after load, cap 24). Per-spawn data are GameObject string/int properties on
// the spawn (qeb.spawn.*). Evolution expires every spawn of the evolving owner (Evolve hook).
//
// Guards: Spawns budget (4/beat, 12/zone-turn) charged per object; per-owner group caps (drones 8, shades 3, echoes 2,
// plants 6, ball lightning 3, terrain 4, fields 6) with the oldest expiring first on an explicit cast (law beats only
// top up, never evict); total 24; spawns never carry QEB parts (stripped after creation, and the QEB parts/properties
// strip themselves from a replica on ReplicaCreatedEvent: G-NOCOPY); no native GrowPlant (G-NOSLEEP: plants are QEB
// blueprints); hostile-blocking kinds never land on a creature and never cut the player's last path to a zone edge
// (bounded BFS, allocation-free after the first call). Behaviours (ball lightning burst, storm bolt, haunt dread pulse,
// shade-tree regeneration, sinkhole mire, on_expire burst/heal/refund) run in the QebSpawnPulse part's TurnTick with
// a fresh per-tick QebBudget (zone-turn ceilings still apply) and route all damage through QebWorld.Strike.
//
// Public API for other groups (late binding by kind id, no type knowledge needed):
//   QebSpawnFactory.Kind(id)                     QebSpawnKind or null (ids and aliases below)
//   QebSpawnFactory.Create(owner, kind, cell, turns, policy, ref budget, out reason[, techId, variant])   one spawn
//   QebSpawnFactory.KindAt(cell, kind)           first live qeb spawn of that kind in the cell (e.g. sinkhole)
//   QebSpawnFactory.OwnerOf(obj) / IsOwn(owner, obj) / Group(obj) / CountGroup(owner, group)
//   QebSpawnFactory.Expire(obj, silent) / ExpireAll(owner)
//   QebSpawnFactory.ExitSafe(zone, cell, extraBlocked)   pure SafePath-style check (player still reaches an edge)
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    // ---------------- the parameter reader ----------------
    // Where a key the atom does not hold is looked for: nowhere, in the technique's row for riders, or always in the row.
    internal enum QebRow { Never, Rider, Always }
    // How a value that is not a plain list of integers is read: its leading integer; the linear form ("10 + 2*S turns",
    // "3 + E/2, cap 8"); or that form with a leading "+" and a "cap" anywhere. The last two index "<x>_by_rank" lists by rank.
    internal enum QebProse { Lead, Linear, Signed }

    // The only reader of technique numbers. QebMx, QebMechRead, QebHvs, QebTps and QebElem each name one choice of the
    // options above, because catalog values were balanced with them. Allocation-free except the first read of a fraction.
    internal static class QebParam
    {
        // The atom that holds the key; the given atom when neither it nor the row does.
        public static QebMechAtom Src(QebMechContext c, QebMechAtom a, string key, QebRow row)
        {
            if (a == null) a = (row == QebRow.Always ? null : c.Atom) ?? c.Tech.Atoms[0];
            if (row == QebRow.Never || a.Params.Has(key) || (row == QebRow.Rider && a.Index <= 0)) return a;
            var r = c.Tech == null || c.Tech.Atoms.Length == 0 ? null : c.Tech.Atoms[0];
            return r != null && r.Params.Has(key) ? r : a;
        }
        public static int Num(QebMechContext c, QebMechAtom a, string key, int def, QebRow row, QebProse prose)
        {
            var p = Src(c, a, key, row).Params; string s = p.Str(key); if (s == null) return def;
            var v = p.Ints(key); int r;
            if (prose == QebProse.Signed && s.Length > 1 && s[0] == '+') r = Linear(s, 1, c.Rank, c.Stage, def);
            else if (v == null) r = prose == QebProse.Lead ? p.Lead(key, def) : Linear(s, 0, c.Rank, c.Stage, def);
            else if (prose != QebProse.Lead && v.Length > 1 && key.EndsWith("_by_rank", StringComparison.Ordinal)) r = v[Math.Max(0, Math.Min(v.Length - 1, c.Rank - 1))];
            else r = p.At(key, c.Stage, def);
            if (prose == QebProse.Signed && r != def) { int cap = CapIn(s); if (cap > 0 && r > cap) r = cap; }
            return r;
        }
        // The first readable key of a list (keys are static arrays: no per-call allocation).
        public static int First(QebMechContext c, QebMechAtom a, string[] keys, int def, QebRow row)
        {
            for (int i = 0; i < keys.Length; i++) { int v = Num(c, a, keys[i], int.MinValue, row, QebProse.Linear); if (v != int.MinValue) return v; }
            return def;
        }
        // A percent read from an int ("50"), a fraction ("0.35"), or a stage array of either ("0.3,0.35,0.4,0.5").
        public static int Pct(QebMechContext c, QebMechAtom a, string key, int def, QebRow row)
        {
            var p = Src(c, a, key, row).Params; string s = p.Str(key); if (s == null) return def;
            if (p.Ints(key) != null) return p.At(key, c.Stage, def);
            int[] v = Fractions(s); if (v == null) return p.Lead(key, def);
            return v[QebMx.Clamp(p.StageIndex(v.Length, c.Stage, 4), 0, v.Length - 1)];
        }
        static readonly ConcurrentDictionary<string, int[]> fractions = new ConcurrentDictionary<string, int[]>(StringComparer.Ordinal);
        static int[] Fractions(string s)
        {
            int[] r; if (fractions.TryGetValue(s, out r)) return r;
            var parts = s.Split(','); r = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                double d; if (!double.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) { r = null; break; }
                r[i] = (int)Math.Round(d <= 1.0 && d >= 0 && parts[i].IndexOf('.') >= 0 ? d * 100 : d);
            }
            if (fractions.Count < 512) fractions[s] = r;
            return r;
        }
        internal static int Digits(string s, ref int i, out bool ok)
        {
            int n = 0; ok = false;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') { if (n < 100000000) n = n * 10 + (s[i] - '0'); i++; ok = true; }
            return n;
        }
        internal static void Spaces(string s, ref int i) { while (i < s.Length && s[i] == ' ') i++; }
        static int Var(char v, int e, int stage) { return v == 'E' || v == 'L' || v == 'R' ? e : v == 'S' ? stage : 1; }
        // "a", "a + b*E", "a+b*S", "a + E/2", optional "cap N" / "max N" anywhere after. E (and L, R) = effective rank,
        // S = stage. Returns def when the text has no leading integer at `from` (after spaces).
        public static int Linear(string s, int from, int e, int stage, int def)
        {
            if (string.IsNullOrEmpty(s)) return def;
            int i = Math.Max(0, from); Spaces(s, ref i); bool neg = false;
            if (i < s.Length && s[i] == '-') { neg = true; i++; }
            bool ok; int a = Digits(s, ref i, out ok); if (!ok) return def; if (neg) a = -a;
            int total = a; Spaces(s, ref i);
            if (i < s.Length && s[i] == '+')
            {
                i++; Spaces(s, ref i);
                int b = Digits(s, ref i, out ok); Spaces(s, ref i);
                if (ok && i < s.Length && s[i] == '*') { i++; Spaces(s, ref i); if (i < s.Length) total += b * Var(s[i], e, stage); }
                else if (ok) total += b;
                else if (i < s.Length && char.IsLetter(s[i]))
                {
                    int v = Var(s[i], e, stage); i++;
                    if (i < s.Length && s[i] == '/') { i++; int d = Digits(s, ref i, out ok); total += ok && d > 0 ? v / d : v; } else total += v;
                }
            }
            int cap = s.IndexOf("cap ", StringComparison.Ordinal); if (cap < 0) cap = s.IndexOf("max ", StringComparison.Ordinal);
            if (cap >= 0) { int j = cap + 4; int m = Digits(s, ref j, out ok); if (ok) total = Math.Min(total, m); }
            return total;
        }
        static int CapIn(string t)
        {
            int at = t.IndexOf("cap", StringComparison.Ordinal); if (at < 0) return 0;
            int i = at + 3; while (i < t.Length && (t[i] == ' ' || t[i] == '+')) i++;
            bool ok; return Digits(t, ref i, out ok);
        }
    }

    // ---------------- its form for QebMechanicsSpawn.cs and QebMechanicsMove.cs: own atom, linear prose ----------------
    internal static class QebMechRead
    {
        static QebMechParams P(QebMechContext c, QebMechAtom a) { return (a ?? c.Atom ?? c.Tech.Atoms[0]).Params; }
        public static int StageIndex(QebMechParams p, int n, int stage) { return Math.Max(0, Math.Min(n - 1, p.StageIndex(n, stage, 1))); }
        public static bool Has(QebMechContext c, QebMechAtom a, string key) { return P(c, a).Has(key); }
        public static int Num(QebMechContext c, QebMechAtom a, string key, int def) { return QebParam.Num(c, a, key, def, QebRow.Never, QebProse.Linear); }
        public static int First(QebMechContext c, QebMechAtom a, string[] keys, int def) { return QebParam.First(c, a, keys, def, QebRow.Never); }
        public static string Text(QebMechContext c, QebMechAtom a, string key) { return P(c, a).Str(key); }
        public static bool Contains(QebMechContext c, QebMechAtom a, string key, string word)
        {
            var s = P(c, a).Str(key); return s != null && s.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        // Damage pair: "lo,hi" ints, a numeric stage list (lo = hi), a stage-indexed "13,19|18,25|..." list or prose
        // "30-40 ...". False when absent.
        public static bool Range(QebMechContext c, QebMechAtom a, string key, out int lo, out int hi)
        {
            lo = hi = 0; var p = P(c, a); if (!p.Has(key)) return false;
            var v = p.Ints(key);
            if (v != null)
            {
                if (v.Length == 2) { lo = Math.Min(v[0], v[1]); hi = Math.Max(v[0], v[1]); return hi > 0; }
                lo = hi = p.At(key, c.Stage, 0); return hi > 0;
            }
            string s = p.Str(key); if (s == null) return false;
            int n = 1; for (int k = 0; k < s.Length; k++) if (s[k] == '|') n++;
            int want = StageIndex(p, n, c.Stage), seg = 0, i = 0;
            while (seg < want && i < s.Length) { if (s[i] == '|') seg++; i++; }
            QebParam.Spaces(s, ref i); bool ok; lo = QebParam.Digits(s, ref i, out ok); if (!ok) return false;
            QebParam.Spaces(s, ref i);
            if (i < s.Length && (s[i] == ',' || s[i] == '-')) { i++; QebParam.Spaces(s, ref i); hi = QebParam.Digits(s, ref i, out ok); if (!ok) hi = lo; } else hi = lo;
            if (hi < lo) { int t = lo; lo = hi; hi = t; }
            return hi > 0;
        }
        // "+1 <x> at stages 2 and 4" (designs' scaling prose).
        public static int StageSteps(QebMechContext c, QebMechAtom a)
        {
            var s = P(c, a).Str("scales"); if (s == null || s.IndexOf("stages 2 and 4", StringComparison.Ordinal) < 0) return 0;
            return (c.Stage >= 2 ? 1 : 0) + (c.Stage >= 4 ? 1 : 0);
        }
    }

    public sealed class QebSpawnKind
    {
        public string Id, Name, Blueprint, Group, Behaviour, OnExpire;
        public int Turns;
        public byte Ai;            // AiAlly (follower), AiHostileOnly (allegiance, no leader), AiInert (allegiance, never acts)
        public bool Creature, Blocking, OnCreature;
    }

    public static class QebSpawnFactory
    {
        public const byte AiAlly = 0, AiHostileOnly = 1, AiInert = 2;
        public const string OwnerProp = "qeb.spawn.owner", KindProp = "qeb.spawn.kind", TechProp = "qeb.spawn.tech", BornProp = "qeb.spawn.born";
        public const string LowProp = "qeb.spawn.low", HighProp = "qeb.spawn.high", PenProp = "qeb.spawn.pen", TypeProp = "qeb.spawn.type",
            PolicyProp = "qeb.spawn.policy", RadiusProp = "qeb.spawn.radius", RangeProp = "qeb.spawn.range", EveryProp = "qeb.spawn.every",
            StageProp = "qeb.spawn.stage", RankProp = "qeb.spawn.rank", RefundProp = "qeb.spawn.refund", ZoneProp = "qeb.spawn.zone";
        public const int TotalCap = QebMechanics.SpawnCap;

        // ---------------- kinds (section 4.6 list; internal kinds serve other library files) ----------------
        static readonly Dictionary<string, QebSpawnKind> kinds = new Dictionary<string, QebSpawnKind>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> kindAlias = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, int> groupCaps = new Dictionary<string, int>(StringComparer.Ordinal)
        { { "drones", 8 }, { "shades", 5 /* v1.3.0: was 3, below the 4 and 5 that the bound shades state for ranks 4 and 5 */ }, { "echoes", 4 /* M7 (run mech-a8): was 2, below the rows' own stated caps (time echo: 3 at rank 5; echo.demonic "2-4") */ }, { "plants", 6 }, { "lightning", 3 }, { "terrain", 4 }, { "fields", 6 } };
        static void K(string id, string name, string bp, string group, int turns, byte ai, bool creature, bool blocking = false, string behaviour = "", string onExpire = "", bool onCreature = false)
        {
            kinds[id] = new QebSpawnKind { Id = id, Name = name, Blueprint = bp, Group = group, Turns = turns, Ai = ai, Creature = creature, Blocking = blocking, Behaviour = behaviour, OnExpire = onExpire, OnCreature = onCreature };
        }
        static QebSpawnFactory()
        {
            K("drone", "drone", "qeb.spawn.drone.kinmote", "drones", 40, AiAlly, true);
            K("shade", "shade", "qeb.spawn.shade", "shades", 12, AiAlly, true);
            K("haunt-anchor", "haunt anchor", "qeb.spawn.haunt-anchor", "fields", 60, AiInert, false, false, "dread");
            K("time-echo", "echo", "qeb.spawn.time-echo", "echoes", 8, AiAlly, true);
            K("plant", "sprout", "qeb.spawn.plant", "plants", 12, AiHostileOnly, true);
            K("shade-tree", "shade tree", "qeb.spawn.shade-tree", "plants", 14, AiInert, true, false, "regen");
            K("ball-lightning", "ball lightning", "qeb.spawn.ball-lightning", "lightning", 6, AiInert, true, false, "burst");
            K("sinkhole", "sinkhole", "qeb.spawn.sinkhole", "terrain", 10, AiInert, false, true, "mire");
            K("stormcloud", "stormcloud", "qeb.spawn.stormcloud", "fields", 10, AiInert, false, false, "bolt");
            K("spring", "spring", "qeb.spawn.spring", "terrain", 20, AiInert, false);
            K("floodwater", "floodwater", "qeb.spawn.floodwater", "terrain", 10, AiInert, false);
            K("spire", "spire", "qeb.spawn.spire", "terrain", 20, AiInert, false, true);
            K("darkness", "darkness", "qeb.spawn.darkness", "fields", 10, AiInert, false);
            K("fold-gate", "fold gate", "qeb.spawn.fold-gate", "fields", 4, AiInert, false);
            K("forcefield", "forcefield", "Forcefield", "fields", 10, AiInert, false, true);
            K("stasisfield", "stasis field", "Stasisfield", "fields", 3, AiInert, false, false, "", "", true);
            K("light", "light", "qeb.spawn.light", "fields", 10, AiInert, false);
            K("hoofprint", "hoofprint", "qeb.spawn.hoofprint", "fields", 3, AiInert, false);
            // design atom aliases (section 8) and kind-name spellings used in params.kind
            string[] a = { "ghost.shade-summon", "shade", "ghost.haunt-anchor", "haunt-anchor", "time.echo", "time-echo", "echo", "time-echo",
                "kirin.plant", "plant", "kirin.balllightning", "ball-lightning", "balllightning", "ball-lightning", "kirin.shadetree", "shade-tree",
                "shadetree", "shade-tree", "kirin.sinkhole", "sinkhole", "dragon.stormcloud", "stormcloud", "drone", "drone", "po-shade", "shade",
                "darkness-emitter", "darkness", "light-emitter", "light", "fold_gate", "fold-gate" };
            for (int i = 0; i + 1 < a.Length; i += 2) kindAlias[a[i]] = a[i + 1];
        }
        public static QebSpawnKind Kind(string id)
        {
            if (string.IsNullOrEmpty(id)) return null; QebSpawnKind k; string alias;
            if (kinds.TryGetValue(id, out k)) return k;
            return kindAlias.TryGetValue(id, out alias) && kinds.TryGetValue(alias, out k) ? k : null;
        }
        public static int GroupCap(string group) { int c; return group != null && groupCaps.TryGetValue(group, out c) ? c : 4; }

        // Variant blueprint ("qeb.spawn.shade" + ".bound"), cached per (kind, variant); base blueprint when absent.
        static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, string>> variantCache = new ConcurrentDictionary<string, ConcurrentDictionary<string, string>>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> variantNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "kin-mote", "kinmote" }, { "watch-bead", "watchbead" }, { "shell-knot", "shellknot" }, { "sap-spitter", "sapspitter" }, { "lancer", "lancer" },
            { "warden", "warden" }, { "seer", "seer" }, { "lampmote", "lampmote" }, { "lampmotes", "lampmote" }, { "mawling", "mawling" }, { "mawlings", "mawling" },
            { "flood-mote", "kinmote" }, { "daughter", "lancer" }, { "bound", "bound" }, { "hungry", "hungry" }, { "witness", "witness" }
        };
        public static bool BlueprintExists(string bp)
        {
            try { return !string.IsNullOrEmpty(bp) && GameObjectFactory.Factory.HasBlueprint(bp); } catch { return false; }
        }
        public static string Blueprint(QebSpawnKind k, string variant)
        {
            if (k == null) return null;
            if (string.IsNullOrEmpty(variant)) return BlueprintExists(k.Blueprint) ? k.Blueprint : null;
            ConcurrentDictionary<string, string> byVariant; string bp;
            if (!variantCache.TryGetValue(k.Id, out byVariant)) variantCache[k.Id] = byVariant = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
            if (byVariant.TryGetValue(variant, out bp)) return bp;   // allocation-free once warm
            string suffix; if (!variantNames.TryGetValue(variant, out suffix)) suffix = variant;
            string stem = k.Id == "drone" ? "qeb.spawn.drone." : k.Blueprint + ".";
            bp = BlueprintExists(stem + suffix) ? stem + suffix : BlueprintExists(k.Blueprint) ? k.Blueprint : null;
            byVariant[variant] = bp; return bp;
        }

        // ---------------- ownership and lookup ----------------
        public static string OwnerId(GameObject o) { return o == null ? null : o.GetStringProperty(OwnerProp); }
        public static bool IsOwn(GameObject owner, GameObject o) { return owner != null && o != null && string.Equals(o.GetStringProperty(OwnerProp), owner.ID, StringComparison.Ordinal); }
        public static QebSpawnKind KindOf(GameObject o) { return o == null ? null : Kind(o.GetStringProperty(KindProp)); }
        public static string Group(GameObject o) { var k = KindOf(o); return k == null ? null : k.Group; }
        public static GameObject OwnerOf(GameObject o)
        {
            string id = OwnerId(o); if (string.IsNullOrEmpty(id)) return null;
            var z = o.CurrentZone; var found = z == null ? null : z.FindObjectByID(id);
            return found != null && QebWorld.Valid(found) ? found : null;
        }
        public static GameObject KindAt(Cell cell, string kind)
        {
            if (cell == null) return null; var objs = cell.Objects;
            for (int i = 0, n = objs.Count; i < n; i++)
            {
                var o = objs[i]; string k = o.GetStringProperty(KindProp);
                if (k != null && (kind == null || k == kind) && QebWorld.Valid(o)) return o;
            }
            return null;
        }
        static readonly List<GameObject> live = new List<GameObject>(24), live2 = new List<GameObject>(24);
        public static void Expire(GameObject o, bool silent)
        {
            if (o == null || !QebWorld.Valid(o)) return;
            var owner = OwnerOf(o); if (owner != null) QebMechanics.SpawnRemove(owner, o);
            if (QebFxBus.Active) QebFxEmit.Spawn(false, owner, o, KindOf(o), null, 0, null, silent);   // H15 (v0.5.2)
            var t = o.GetPart<XRL.World.Parts.Temporary>();
            if (t != null) t.Expire(silent); else o.Obliterate(null, silent);
        }
        public static int ExpireAll(GameObject owner)
        {
            if (owner == null) return 0;
            QebMechanics.SpawnLive(owner, live2); int n = live2.Count;
            for (int i = 0; i < live2.Count; i++) { var o = live2[i]; if (QebFxBus.Active) QebFxEmit.Spawn(false, owner, o, KindOf(o), null, 0, null, true); var t = o.GetPart<XRL.World.Parts.Temporary>(); if (t != null) t.Expire(true); else o.Obliterate(null, true); }
            live2.Clear(); QebMechanics.SpawnClear(owner); return n;
        }
        static GameObject Oldest(List<GameObject> l, string group, string tech = null)
        {
            GameObject best = null; int at = int.MaxValue;
            for (int i = 0; i < l.Count; i++)
            {
                var o = l[i]; if (!QebWorld.Valid(o)) continue;
                if (group != null) { var k = KindOf(o); if (k == null || k.Group != group) continue; }
                if (tech != null && !string.Equals(o.GetStringProperty(TechProp), tech, StringComparison.Ordinal)) continue;
                int b = o.GetIntProperty(BornProp, 0); if (b < at) { at = b; best = o; }
            }
            return best;
        }

        // ---------------- placement rules (pure: preview and resolution share them) ----------------
        public static bool HasCreature(Cell cell) { return QebMove.HasCreature(cell, null); }
        // 0 = valid; else an ApexShape rejection reason.
        public static byte PlaceRefusal(GameObject owner, QebSpawnKind k, Cell cell, Cell from, List<Cell> placed)
        {
            if (cell == null || from == null || cell.ParentZone != from.ParentZone) return ApexShape.RejSight;
            if (owner != null && cell == owner.CurrentCell && !k.OnCreature) return ApexShape.RejCap;
            if (cell.IsSolid()) return ApexShape.RejSolid;
            if (cell != from && !ApexGeo.Clear(from, cell)) return ApexShape.RejSight;
            if (placed != null && placed.Contains(cell)) return ApexShape.RejCap;
            if (!k.OnCreature && HasCreature(cell)) return ApexShape.RejCap;
            if (k.Creature && cell.HasSwimmingDepthLiquid()) return ApexShape.RejSolid;
            if (KindAt(cell, k.Id) != null) return ApexShape.RejCap;
            if (k.Blocking && !ExitSafe(cell.ParentZone, cell, placed)) return ApexShape.RejSolid;
            return 0;
        }
        static readonly List<Cell> rim = new List<Cell>(64), around = new List<Cell>(48);
        /// <summary>What an ultimate raises in a stated number stands evenly on a ring around the caster: "want" of it with this front, each front beside the places of the others.</summary>
        internal static int Ring(QebMechContext c, string kind, int want, int all, int radius, int turns, Action<GameObject> made, ref string why)
        {
            var k = Kind(kind); if (k == null || want <= 0) return 0; int n = 0; around.Clear(); Candidates(c, k, "ring", c.Origin, radius, 3 * want, around, null);
            for (int pass = 0; pass < 3 && n < want; pass++)
                for (int i = (c.Beat + pass) % 3; i < around.Count && n < want; i += 3)
                {
                    string r; var o = Create(c.Actor, kind, around[i], turns, c.Policy, ref c.Budget, out r, c.Tech.Id, null, all);
                    if (o == null) { why = why ?? r; if (r != null && r.IndexOf("missing blueprint", StringComparison.Ordinal) >= 0) { around.Clear(); return n; } continue; }
                    if (made != null) made(o); n++;
                }
            around.Clear(); return n;
        }
        // Fills `into` (not cleared) with up to `want` valid cells. rule: adjacent | target | ring | victims.
        public static int Candidates(QebMechContext c, QebSpawnKind k, string rule, Cell center, int radius, int want, List<Cell> into, ApexShape sink)
        {
            if (center == null || want <= 0) return 0;
            var z = center.ParentZone; int start = into.Count; radius = Math.Max(1, Math.Min(12, radius));
            if (rule == "ring")
            {
                for (int r = radius; r >= 1 && into.Count - start < want; r--)
                {
                    rim.Clear();
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            if (!QebDomain.OnRim(dx, dy, r)) continue;
                            var cell = ApexGeo.At(z, center.X + dx, center.Y + dy); if (cell == null) continue;
                            byte why = PlaceRefusal(c.Actor, k, cell, center, into);
                            if (why == 0) rim.Add(cell); else if (sink != null) sink.Reject(cell, why);
                        }
                    int need = want - (into.Count - start);
                    if (rim.Count <= need) { into.AddRange(rim); continue; }
                    for (int i = 0; i < need; i++) into.Add(rim[i * rim.Count / need]);   // spread evenly along the rim
                }
                rim.Clear();
                return into.Count - start;
            }
            int rMin = rule == "target" ? 0 : 1;
            for (int r = rMin; r <= radius && into.Count - start < want; r++)
                for (int dy = -r; dy <= r && into.Count - start < want; dy++)
                    for (int dx = -r; dx <= r && into.Count - start < want; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var cell = ApexGeo.At(z, center.X + dx, center.Y + dy); if (cell == null) continue;
                        byte why = PlaceRefusal(c.Actor, k, cell, center, into);
                        if (why == 0) into.Add(cell); else if (sink != null) sink.Reject(cell, why);
                    }
            return into.Count - start;
        }

        // ---------------- exit connectivity (hostile-blocking kinds; pure, bounded by the zone area) ----------------
        static int[] seen = new int[0], blockSeen = new int[0], queue = new int[0]; static int gen;
        // True when the player (if in this zone) can still reach a zone edge or stairs with `cell` (and `extra`) blocked,
        // or could not reach one even before (the placement is then not the cause).
        public static bool ExitSafe(Zone z, Cell cell, List<Cell> extra)
        {
            var player = The.Player; var pc = player == null ? null : player.CurrentCell;
            if (z == null || cell == null || pc == null || pc.ParentZone != z) return true;
            int solid = 0;
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue; var n = ApexGeo.At(z, cell.X + dx, cell.Y + dy);
                    if (n == null || n.IsSolid() || (extra != null && extra.Contains(n))) solid++;
                }
            if (solid < 2) return true;   // a cell with at most one blocked neighbour cannot cut a path on its own
            if (Reaches(z, pc, cell, extra)) return true;
            return !Reaches(z, pc, null, null);
        }
        static bool Reaches(Zone z, Cell start, Cell block, List<Cell> extra)
        {
            int w = z.Width, h = z.Height, size = w * h;
            if (seen.Length < size) { seen = new int[size]; blockSeen = new int[size]; queue = new int[size]; gen = 0; }
            if (++gen == int.MaxValue) { Array.Clear(seen, 0, seen.Length); Array.Clear(blockSeen, 0, blockSeen.Length); gen = 1; }
            if (block != null) blockSeen[block.Y * w + block.X] = gen;
            if (extra != null) for (int i = 0; i < extra.Count; i++) { var e = extra[i]; if (e != null && e.ParentZone == z) blockSeen[e.Y * w + e.X] = gen; }
            int head = 0, tail = 0; queue[tail++] = start.Y * w + start.X; seen[start.Y * w + start.X] = gen;
            while (head < tail)
            {
                int idx = queue[head++], x = idx % w, y = idx / w;
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1) return true;
                var here = z.GetCell(x, y); if (here != null && here != start && here.HasStairs()) return true;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy; if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int ni = ny * w + nx; if (seen[ni] == gen || blockSeen[ni] == gen) continue;
                        seen[ni] = gen; var n = z.GetCell(nx, ny); if (n == null || n.IsSolid()) continue;
                        queue[tail++] = ni;
                    }
            }
            return false;
        }

        // ---------------- creation (one object) ----------------
        public static GameObject Create(GameObject owner, string kind, Cell cell, int turns, QebPolicy policy, ref QebBudget b, out string reason, string techId = null, string variant = null, int room = 0, bool free = false)
        {
            reason = null; var k = Kind(kind); if (k == null) { reason = "unknown spawn kind '" + kind + "'."; return null; }
            if (owner == null || cell == null) { reason = "nowhere to place it."; return null; }
            var oc = owner.CurrentCell; if (oc == null || cell.ParentZone != oc.ParentZone) { reason = "choose a cell in this zone."; return null; }
            if (PlaceRefusal(owner, k, cell, cell, null) != 0) { reason = "there is no room for the " + k.Name + "."; return null; }
            string bp = Blueprint(k, variant); if (bp == null) { reason = "the " + k.Name + " cannot take shape (missing blueprint)."; return null; }
            // room: an ultimate that states more of a kind than its group holds counts its own only. free: the hold of stopped time, one for each foe, whatever their number.
            QebMechanics.SpawnLive(owner, live2); int total = live2.Count, inGroup = 0;
            for (int i = 0; i < live2.Count; i++) { var kk = KindOf(live2[i]); if (kk != null && kk.Group == k.Group && (room == 0 || string.Equals(live2[i].GetStringProperty(TechProp), techId, StringComparison.Ordinal))) inGroup++; }
            live2.Clear();
            if (!free && (inGroup >= Math.Max(room, GroupCap(k.Group)) || total >= TotalCap)) { reason = "you already hold as many " + k.Name + "s as you can."; return null; }
            if (!free && !QebWorld.Charge(QebCharge.Spawns, ref b, cell.ParentZone)) { reason = "the working is spent for now."; return null; }
            var o = Make(owner, k, bp, cell, turns, techId, 0, 0, 0, null, policy, 0, 1, null, 0, 0);
            if (o == null) reason = "the " + k.Name + " could not take shape.";
            return o;
        }
        static GameObject Make(GameObject owner, QebSpawnKind k, string bp, Cell cell, int turns, string techId, int hp, int low, int high, string type, QebPolicy policy, int pen, int rank, string onExpire, int radius, int stage)
        {
            GameObject o = null;
            try
            {
                o = GameObject.Create(bp); if (o == null) return null;
                // G-NOCOPY: a spawn never carries QEB organ or evolution state.
                var evo = o.GetPart<QebEvolutionPart>(); if (evo != null) o.RemovePart(evo);
                var inn = o.GetPart<QebInnateWeapon>(); if (inn != null) o.RemovePart(inn);
                o.SetStringProperty(OwnerProp, owner.ID); o.SetStringProperty(KindProp, k.Id);
                if (!string.IsNullOrEmpty(techId)) o.SetStringProperty(TechProp, techId);
                if (cell.ParentZone != null && cell.ParentZone.ZoneID != null) o.SetStringProperty(ZoneProp, cell.ParentZone.ZoneID);   // birth zone: a follower that crosses zones expires
                o.SetIntProperty(BornProp, (int)Math.Max(int.MinValue + 1, Math.Min(int.MaxValue, XRLCore.CurrentTurn)));
                o.SetIntProperty(PolicyProp, (int)policy + 1); o.SetIntProperty(StageProp, stage); o.SetIntProperty(RankProp, Math.Max(1, rank));
                if (high > 0) { o.SetIntProperty(LowProp, Math.Max(1, low)); o.SetIntProperty(HighProp, Math.Max(low, high)); o.SetIntProperty(PenProp, Math.Max(0, pen)); }
                if (!string.IsNullOrEmpty(type)) o.SetStringProperty(TypeProp, type);
                if (radius > 0) o.SetIntProperty(RadiusProp, radius);
                var xp = o.GetStat("XPValue"); if (xp != null) xp.BaseValue = 0;
                // m5-fix (native probe D1): every spawn is Temporary; mark it trifling (native int property "trifling",
                // VERIFIED_LOCAL decompile XRL.World/GameObject.cs:1232 IsTrifling) so a player-led summon expiring or
                // dying never raises the native companion-death modal (GameObject.cs:4099 checks !IsTrifling).
                o.IsTrifling = true;
                if (k.Creature && hp > 0) { var st = o.GetStat("Hitpoints"); if (st != null) { st.BaseValue = Math.Max(1, Math.Min(2000, hp)); st.Penalty = 0; } }
                string expire = string.IsNullOrEmpty(onExpire) ? k.OnExpire : onExpire;
                // The behaviour part is added BEFORE Temporary so its TurnTick runs first on the final turn (on_expire).
                if (!string.IsNullOrEmpty(k.Behaviour) || !string.IsNullOrEmpty(expire))
                    o.AddPart(new QebSpawnPulse { Behaviour = k.Behaviour ?? "", OnExpire = expire ?? "" });
                var ff = o.GetPart<Forcefield>(); if (ff != null) { ff.Creator = owner; ff.RejectOwner = false; }
                owner.RequirePart<QebSpawnAnchor>();   // the support answer exists before ExistenceSupport can first ask
                XRL.World.Parts.Temporary.AddHierarchically(o, Math.Max(1, Math.Min(999, turns)), null, owner, true);
                cell.AddObject(o);
                if (o.CurrentCell != cell) { o.Obliterate(null, true); return null; }
                if (o.Brain != null)
                {
                    if (k.Ai == AiAlly) o.SetAlliedLeader<AllySummon>(owner, 0, Silent: true);
                    else o.TakeAllegiance<AllySummon>(owner);
                    if (k.Ai == AiInert) { o.Brain.Mobile = false; o.Brain.Passive = true; }
                }
                if (!QebMechanics.SpawnAdd(owner, o)) { Expire(o, true); return null; }
                if (QebFxBus.Active) QebFxEmit.Spawn(true, owner, o, k, bp, Math.Max(1, Math.Min(999, turns)), techId, false);   // H15 (v0.5.2)
                return o;
            }
            catch (Exception e)
            {
                MetricsManager.LogWarning("QEB spawn " + k.Id + " (" + bp + ") failed: " + e.Message);
                if (o != null && QebWorld.Valid(o)) { try { o.Obliterate(null, true); } catch { } }
                return null;
            }
        }

        // ---------------- handler: spawn ----------------
        static readonly string[] CountKeys = { "count", "buds_by_rank", "plants", "balls", "clouds", "past_selves", "node_echoes", "witnesses", "shade_trees", "sinkholes", "wells", "orbit_balls", "plant_nodes", "sprouts", "po_shades", "echoes_from_kills", "summons_per_beat" };
        static readonly string[] CapKeys = { "cap", "cap_by_rank", "anchors_max_by_rank", "cap_alive_by_rank", "echo_cap" };
        static readonly string[] RoomKeys = { "group_room" };      // an ultimate that states more of a kind than the group holds (seven po shades)
        static readonly string[] TurnKeys = { "turns", "duration", "lifetime", "plant_turns", "ball_turns", "cloud_turns", "echo_turns", "tree_turns", "sinkhole_turns", "anchor_duration", "past_self_turns", "shade_turns" };
        static readonly string[] DamageKeys = { "burst_damage", "bolt_damage", "damage" };
        static readonly string[] PlaceKeys = { "spawn_range", "place_within", "anchor_radius_place" };
        static readonly string[] RadiusKeys = { "anchor_radius", "regen_radius", "recall_radius" };
        static readonly string[] CostKeys = { "brood_cost", "brood_cost_each" };
        static readonly string[] PerBeatKeys = { "max_per_beat" };
        static readonly string[] RoleKeys = { "role", "variant", "mode" };

        static bool LawPhase(QebMechContext c) { return c.Phase == QebMechPhase.DomainBeat || c.Phase == QebMechPhase.UltimateFront; }
        static int Fail(QebMechContext c, string why) { if (c.AtomIndex == 0 && !LawPhase(c)) { c.Reason = c.Reason ?? why; return -1; } return 0; }
        static QebSpawnKind KindFor(QebMechContext c, QebMechAtom a)
        {
            var k = Kind(c.Str(a, "kind", null)); if (k != null) return k;
            k = Kind(a.Raw); if (k != null) return k;
            return Kind("drone");
        }
        static string VariantFor(QebMechContext c, QebMechAtom a, QebSpawnKind k, int serial)
        {
            for (int i = 0; i < RoleKeys.Length; i++)
            {
                string v = c.Str(a, RoleKeys[i], null); if (v == null) continue;
                if (k.Id == "drone" || variantNames.ContainsKey(v)) return v;
            }
            if (k.Id != "drone") return null;
            // Hive roster prose: roles_S0 "kin-mote|watch-bead", roles_from_S2 "shell-knot|sap-spitter"; buds cycle the roles.
            var r0 = Roles(c.Str(a, "roles_S0", null)); var r2 = c.Stage >= 2 ? Roles(c.Str(a, "roles_from_S2", null)) : null;
            int n0 = r0 == null ? 0 : r0.Length, n2 = r2 == null ? 0 : r2.Length, n = n0 + n2; if (n == 0) return null;
            int pick = Math.Abs(serial) % n;
            return pick < n0 ? r0[pick] : r2[pick - n0];
        }
        // Role roster prose split once per distinct string (cached: the beat path never allocates).
        static readonly ConcurrentDictionary<string, string[]> roleCache = new ConcurrentDictionary<string, string[]>(StringComparer.Ordinal);
        static string[] Roles(string s)
        {
            if (string.IsNullOrEmpty(s)) return null; string[] r;
            if (roleCache.TryGetValue(s, out r)) return r;
            r = s.Split('|'); for (int i = 0; i < r.Length; i++) r[i] = r[i].Trim();
            roleCache[s] = r; return r;
        }
        // Placement rule and centre for this atom (shape-independent so the preview and the cast agree).
        static string Rule(QebMechContext c, QebMechAtom a, out Cell center, out int radius, Cell cursor)
        {
            string rule = c.Str(a, "cell_rule", null); var t = c.Tech;
            bool rider = c.AtomIndex > 0 || LawPhase(c);
            if (rule == null)
            {
                if (rider) rule = "victims";
                else switch (t.Geometry)
                    {
                        case QebMechGeo.Self: case QebMechGeo.Adj: rule = "adjacent"; break;
                        case QebMechGeo.Disc: case QebMechGeo.Ring: case QebMechGeo.Star: rule = "ring"; break;
                        default: rule = "target"; break;
                    }
            }
            radius = QebMechRead.First(c, a, PlaceKeys, rule == "ring" ? Math.Max(1, c.Radius) : rule == "adjacent" ? 1 : 2);
            if (rule == "adjacent" || (rule == "target" && QebMechRead.Contains(c, a, "placement", "adjacent") && cursor == c.Origin)) { center = c.Origin; return "adjacent"; }
            if (rule == "ring")
            {
                center = c.Shape != null && c.Shape.Center != null ? c.Shape.Center : t.SelfCentred || LawPhase(c) ? c.Origin : cursor ?? c.Origin;
                return "ring";
            }
            center = cursor ?? (c.Target != null ? c.Target.CurrentCell : null) ?? c.Origin;
            return rule == "victims" ? "victims" : "target";
        }
        // M7 (run mech-a7): "Send 2-4 starving echoes" (time echo.demonic support, mode hungry) names no count key; its
        // cap is the count. Before, one echo was sent.
        static int Want(QebMechContext c, QebMechAtom a)
        {
            int w = QebMechRead.First(c, a, CountKeys, -1);
            // M7f (run mech-f1, kirin verdant signature "plants=1,1,2,2,2" made one plant at every stage): a spawn rider
            // with parameters of its own did not see the row's named count. The generic "count" stays own-only.
            if (w < 0 && a != null && a.Params != c.Tech.Params)
                for (int i = 1; i < CountKeys.Length; i++) if (c.Tech.Params.Ints(CountKeys[i]) != null) { w = c.Tech.Params.At(CountKeys[i], c.Stage, -1); break; }
            if (w < 0) w = QebMechRead.Text(c, a, "mode") == "hungry" ? QebMechRead.First(c, a, CapKeys, 1) : 1;
            return Math.Max(0, Math.Min(12, w));
        }
        static int CapFor(QebMechContext c, QebMechAtom a, QebSpawnKind k)
        {
            int cap = Math.Max(GroupCap(k.Group), QebMechRead.First(c, a, RoomKeys, 0)), own = QebMechRead.First(c, a, CapKeys, -1);
            if (c.Boon != null && c.Boon.Count > 0) cap += c.Boon.Count;   // M7f: a bought spawn is not eaten by the group cap
            return own >= 0 ? Math.Min(cap, own) : cap;
        }
        static readonly List<Cell> previewCells = new List<Cell>(16);
        // Fills `into` with the cells this atom would use. Pure.
        static int Plan(QebMechContext c, QebMechAtom a, QebSpawnKind k, Cell cursor, int want, List<Cell> into, ApexShape sink)
        {
            Cell center; int radius; string rule = Rule(c, a, out center, out radius, cursor);
            if (rule == "victims")
            {
                var v = c.Victims;
                if (v.Count == 0 && LawPhase(c)) { rule = "ring"; center = c.Shape != null && c.Shape.Center != null ? c.Shape.Center : c.Origin; radius = Math.Max(1, c.Radius); }
                else if (v.Count == 0) { rule = "target"; center = cursor ?? c.Origin; }
                else
                {
                    for (int i = 0; i < v.Count && into.Count < want; i++) { var vc = v[i] == null ? null : v[i].CurrentCell; if (vc != null) Candidates(c, k, "adjacent", vc, 2, 1, into, sink); }
                    // M7f (run mech-f2): one cell per victim left a row that states two plants with one when it struck a
                    // single creature. The rest of an explicit cast's count goes beside the first victim.
                    if (into.Count < want && c.Ultimate) Candidates(c, k, "ring", c.Origin, Math.Max(1, c.Radius - 3), want - into.Count, into, sink);      // the stated number comes, however few were struck
                    if (into.Count < want && !LawPhase(c)) { var vc0 = v[0] == null ? null : v[0].CurrentCell; if (vc0 != null) Candidates(c, k, "adjacent", vc0, 2, want - into.Count, into, sink); }
                    return into.Count;
                }
            }
            if (c.Ultimate && rule == "ring" && sink == null)      // each front beside the places of the others: evenly around the caster at the end
            {
                around.Clear(); Candidates(c, k, rule, center, radius, 3 * want, around, null);
                for (int pass = 0; pass < 3; pass++) for (int i = (c.Beat + pass) % 3; i < around.Count && into.Count < want; i += 3) into.Add(around[i]);
                around.Clear(); return into.Count;
            }
            Candidates(c, k, rule, center, radius, want, into, sink);
            return into.Count;
        }
        // Resolver geometry: the section 1.5 default shape plus the spawn cells (Node role; SPAWN-CELLS rows show only
        // the cells that will be used as Guaranteed and the refused ones as Obstructed).
        internal static ApexShape Shape(QebMechContext c, Cell cursor)
        {
            var a = c.Tech.Atoms[0]; var k = KindFor(c, a); if (cursor == null) cursor = c.Origin;
            ApexShape s;
            if (c.Tech.Geometry == QebMechGeo.SpawnCells) s = new ApexShape(c.Origin.ParentZone, 64);
            else s = QebMechanics.DefaultShape(c, cursor);
            previewCells.Clear();
            int want = Math.Min(Want(c, a), CapFor(c, a, k));
            Plan(c, a, k, cursor, Math.Max(1, Math.Min(want, 4)), previewCells, s);
            for (int i = 0; i < previewCells.Count; i++) s.Add(previewCells[i], c.Tech.Geometry == QebMechGeo.SpawnCells ? ApexShape.Main : ApexShape.Node);
            previewCells.Clear();
            return s;
        }
        internal static string Check(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0) return null;
            var k = KindFor(c, a); if (Blueprint(k, null) == null) return "the " + k.Name + " cannot take shape (missing blueprint " + k.Blueprint + ").";
            if (CapFor(c, a, k) <= 0) return "you cannot hold a " + k.Name + " yet.";
            int cost = QebMechRead.First(c, a, CostKeys, 0);
            if (cost > 0 && QebMechanics.CounterGet(c.Actor, "Brood") < cost) return "needs " + cost + " Brood (you hold " + QebMechanics.CounterGet(c.Actor, "Brood") + ").";
            return null;
        }
        static int Turns(QebMechContext c, QebMechAtom a, QebSpawnKind k)
        {
            int t = QebMechRead.First(c, a, TurnKeys, -1);
            if (t <= 0) t = k.Turns + (k.Creature ? c.Stage : 0);
            return Math.Max(1, Math.Min(200, t));
        }
        static int Hp(QebMechContext c, QebMechAtom a)
        {
            if (QebMechRead.Has(c, a, "hp")) { int v = QebMechRead.Num(c, a, "hp", 0); if (v > 0) return v; }
            int pct = HpShare(c, a); var hp = pct <= 0 || c.Actor == null ? null : c.Actor.GetStat("Hitpoints");
            if (hp != null) return Math.Max(1, hp.BaseValue * pct / 100);
            string s = QebMechRead.Text(c, a, "shade_stats");
            if (s != null) { int at = s.IndexOf("HP ", StringComparison.Ordinal); if (at >= 0) { int v = QebParam.Linear(s, at + 3, c.Rank, c.Stage, 0); if (v > 0) return Math.Min(120, v); } }
            return 0;   // blueprint HP
        }
        // Percent of the caster's max HP that an echo has; 0 = not stated that way.
        static int HpShare(QebMechContext c, QebMechAtom a)
        {
            string s = QebMechRead.Text(c, a, "echo_hp"); return s == null || s.IndexOf('%') < 0 ? 0 : Math.Max(0, Math.Min(100, QebParam.Linear(s, 0, c.Rank, c.Stage, 0)));
        }
        static void Power(QebMechContext c, QebMechAtom a, QebSpawnKind k, out int low, out int high)
        {
            low = high = 0;
            for (int i = 0; i < DamageKeys.Length; i++) if (QebMechRead.Range(c, a, DamageKeys[i], out low, out high)) break;
            if (high <= 0)
            {
                if (k.Behaviour == "burst") { low = 6 + 2 * c.Stage; high = 10 + 3 * c.Stage; }
                else if (k.Behaviour == "bolt") { low = 4 + c.Stage; high = 6 + 2 * c.Stage; }
                else if (k.Behaviour == "regen") { low = high = Math.Max(1, QebMechRead.Num(c, a, "regen", 2 + c.Stage / 2)); }
                else { low = 3 + c.Stage; high = 6 + 2 * c.Stage; }
            }
            if (k.Behaviour != "regen") { low = c.Scale(low); high = Math.Max(low, c.Scale(high)); }
        }
        static string OnExpire(QebMechContext c, QebMechAtom a)
        {
            string s = QebMechRead.Text(c, a, "on_expire"); if (s == null) return null;
            if (s.IndexOf("heal", StringComparison.OrdinalIgnoreCase) >= 0) return "heal";
            if (s.IndexOf("refund", StringComparison.OrdinalIgnoreCase) >= 0) return "refund";
            if (s.IndexOf("burst", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("replay", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("strike", StringComparison.OrdinalIgnoreCase) >= 0) return "burst";
            return null;
        }
        // Every live spawn of the row's kind that the caster owns within `recall_radius` is removed without its expiry
        // effect; the caster heals `heal_per_ball` for each (catalog value, not scaled) and gains `portent_per_ball`.
        static int Recall(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; var tp = c.Tech.Params; var k = KindFor(c, a);
            int r = QebMx.Clamp(tp.At("recall_radius", c.Stage, 6), 1, 12), each = QebMx.Clamp(tp.At("heal_per_ball", c.Stage, 8), 0, 40), feed = QebMx.Clamp(tp.At("portent_per_ball", c.Stage, 1), 0, 3);
            if (c.Facts != null) return c.Note("reach", r, "heal", each, "gain", feed);
            QebMechanics.SpawnLive(actor, live); int n = 0;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var o = live[i]; var kk = KindOf(o); var oc = o.CurrentCell;
                if (kk == null || kk.Id != k.Id || oc == null || oc.ParentZone != c.Zone || ApexGeo.Dist(oc, c.Origin) > r) continue;
                Expire(o, true); n++;
            }
            live.Clear();
            if (n == 0) return 0;
            if (each > 0) QebVital.Heal(actor, actor, each * n);
            if (feed > 0) QebMechanics.CounterAdd(actor, "Portent", feed * n);
            return n;
        }
        internal static int Handler(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null) || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            if (c.Facts == null && c.Policy == QebPolicy.Protective && LawPhase(c) && c.Friends.Count == 0) return 0;
            bool law = LawPhase(c);
            // M7e (run mech-a12, kirin thunder.demonic support "Swallow the Lightning"): a row that states a heal per
            // ball recalls the caster's own spawns of that kind instead of making one.
            if (!law && c.Tech.Params.Has("heal_per_ball")) return Recall(c, a);
            var k = KindFor(c, a); string variant0 = VariantFor(c, a, k, 0);
            if (Blueprint(k, variant0) == null) return Fail(c, "the " + k.Name + " cannot take shape (missing blueprint " + k.Blueprint + ").");
            int cap = CapFor(c, a, k); if (cap <= 0) return Fail(c, "you cannot hold a " + k.Name + " yet.");
            int want = Want(c, a); if (want <= 0) return 0;
            int cost = QebMechRead.First(c, a, CostKeys, 0);
            int turns = Turns(c, a, k), hp = Hp(c, a), low, high, radius = QebMechRead.First(c, a, RadiusKeys, k.Behaviour == "dread" || k.Behaviour == "regen" ? 2 : 0); Power(c, a, k, out low, out high);
            if (c.Facts != null)
                return c.Note("count", Math.Min(want, law ? Math.Max(1, QebMechRead.First(c, a, PerBeatKeys, 2)) : cap), "most", Math.Min(want, cap), "cap", cap, "turns", turns, "hp", hp, "hp_share", HpShare(c, a), "damage", k.Behaviour == "regen" ? new QebSpan(0, 0) : new QebSpan(low, high), "regen", k.Behaviour == "regen" ? low : 0,
                    "reach", radius, "cost", cost, "cooldown", Math.Max(0, QebMechRead.Num(c, a, "cooldown_by_rank", -1)), "bolt_range", k.Behaviour == "bolt" ? Math.Max(1, QebMechRead.Num(c, a, "bolt_range", 3)) : 0, "bolt_every", k.Behaviour == "bolt" ? Math.Max(1, QebMechRead.Num(c, a, "bolt_every_turns", 2)) : 0);
            QebMechanics.SpawnLive(actor, live);
            int inGroup = 0, byTech = 0;
            for (int i = 0; i < live.Count; i++)
            {
                var kk = KindOf(live[i]); if (kk == null || kk.Group != k.Group) continue; inGroup++;
                if (string.Equals(live[i].GetStringProperty(TechProp), c.Tech.Id, StringComparison.Ordinal)) byTech++;
            }
            // A technique's own cap counts what that technique made, the cap of the group counts all of the kind: a caster with several
            // organs must not lose the shades of one to the lower cap of another (v1.3.0).
            int room = Math.Max(GroupCap(k.Group), QebMechRead.First(c, a, RoomKeys, 0)) + (c.Boon != null ? Math.Max(0, c.Boon.Count) : 0);
            if (law) want = Math.Min(Math.Min(Math.Min(want, cap) - byTech, room - inGroup), Math.Max(1, QebMechRead.First(c, a, PerBeatKeys, 2)));   // top up, never evict
            else want = Math.Min(want, cap);
            want = Math.Min(want, Math.Max(0, c.Budget.Spawns));
            if (cost > 0) want = Math.Min(want, QebMechanics.CounterGet(actor, "Brood") / cost);
            if (want <= 0) { live.Clear(); return law ? 0 : Fail(c, cost > 0 ? "needs " + cost + " Brood." : "no " + k.Name + " can rise now."); }
            var cells = c.Cells; cells.Clear();
            Plan(c, a, k, c.Cursor ?? c.Origin, want, cells, null);
            if (cells.Count == 0) { live.Clear(); return Fail(c, "there is no room for the " + k.Name + "."); }
            // Explicit cast at the cap: the oldest of the group (then of all spawns) expires first.
            if (!law)
            {
                int mine = byTech + cells.Count - cap, gone = 0;
                for (; gone < mine; gone++) { var own = Oldest(live, k.Group, c.Tech.Id); if (own == null) break; live.Remove(own); Expire(own, false); }
                int over = Math.Min(cells.Count, inGroup - gone + cells.Count - room);      // never more than come
                for (int i = 0; i < over; i++) { var old = Oldest(live, k.Group); if (old == null) break; live.Remove(old); Expire(old, false); }
                over = live.Count + cells.Count - TotalCap;
                for (int i = 0; i < over; i++) { var old = Oldest(live, null); if (old == null) break; live.Remove(old); Expire(old, false); }
            }
            live.Clear();
            int pen = c.Pen(4); string type = k.Behaviour == "burst" || k.Behaviour == "bolt" ? (c.Tech.Damage == "" || c.Tech.Damage == "None" || c.Tech.Damage == "Physical" ? "Electric" : c.DamageType(a)) : c.DamageType(a);
            string expire = OnExpire(c, a);
            int made = 0, serial = QebMechanics.CounterGet(actor, "Brood") + (int)(XRLCore.CurrentTurn & 0xFFFF);
            for (int i = 0; i < cells.Count; i++)
            {
                if (!c.Charge(QebCharge.Spawns)) break;
                string bp = Blueprint(k, VariantFor(c, a, k, serial + i)) ?? Blueprint(k, null); if (bp == null) break;
                var o = Make(actor, k, bp, cells[i], turns, c.Tech.Id, hp, low, high, type, c.Policy, pen, c.Rank, expire, radius, c.Stage);
                if (o == null) continue;
                if (k.Behaviour == "bolt") { o.SetIntProperty(RangeProp, Math.Max(1, QebMechRead.Num(c, a, "bolt_range", 3))); o.SetIntProperty(EveryProp, Math.Max(1, QebMechRead.Num(c, a, "bolt_every_turns", 2))); }
                if (expire == "refund" && cost > 0) o.SetIntProperty(RefundProp, Math.Max(1, cost / 2));
                made++;
            }
            if (cost > 0 && made > 0) QebMechanics.CounterSpend(actor, "Brood", cost * made);
            if (c.AtomIndex == 0 && !law)
            {
                int cd = QebMechRead.Num(c, a, "cooldown_by_rank", -1); if (cd > 0) c.Cooldown = cd;
                if (made == 0) return Fail(c, "the " + k.Name + " could not take shape.");
                c.Message = c.Label + ": " + made + " " + k.Name + (made == 1 ? "" : "s") + " rise" + (made == 1 ? "s" : "") + ".";
            }
            return made;
        }

        // ---------------- handler: spawn.registry ----------------
        static readonly string[] ReachKeys = { "reach", "range", "recall_radius" };
        static int ReabsorbReach(QebMechContext c, QebMechAtom a)
        {
            for (int i = 0; i < ReachKeys.Length; i++)
            {
                string s = QebMechRead.Text(c, a, ReachKeys[i]); if (s == null) continue;
                if (s.IndexOf("adjacent", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
                int v = QebMechRead.Num(c, a, ReachKeys[i], -1); if (v > 0) return Math.Min(8, v);
            }
            return 8;
        }
        static string RegistryMode(QebMechContext c, QebMechAtom a)
        {
            string m = c.Str(a, "mode", null);
            if (m == "reabsorb" || m == "support" || m == "registry") return m;
            if (a.Raw == "hive.reabsorb" || QebMechRead.Has(c, a, "refund")) return "reabsorb";
            return "support";
        }
        static GameObject PickOwn(QebMechContext c, List<GameObject> l, int reach, Cell cursor)
        {
            var o = c.Origin; GameObject best = null; int bd = int.MaxValue;
            for (int i = 0; i < l.Count; i++)
            {
                var s = l[i]; var sc = s.CurrentCell; if (sc == null || !ApexCombat.Alive(s)) continue;
                int d = ApexGeo.Dist(o, sc); if (d > reach) continue;
                if (cursor != null && sc == cursor) return s;
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }
        internal static string RegistryCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || RegistryMode(c, a) != "reabsorb") return null;
            QebMechanics.SpawnLive(c.Actor, live2); var pick = PickOwn(c, live2, ReabsorbReach(c, a), cursor); live2.Clear();
            return pick == null ? "none of your spawns is within reach." : null;
        }
        internal static int Registry(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null)) return 0;
            if (RegistryMode(c, a) != "reabsorb") return c.Facts != null ? c.Note() : 0;   // registry service: existence support is native (QebSpawnAnchor)
            if (c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            int reach = ReabsorbReach(c, a); bool all = c.Str(a, "select", "nearest") == "all";
            int n = 0, refund = Math.Max(0, QebMechRead.Num(c, a, "refund", 1));
            int healPct = Math.Max(0, Math.Min(100, QebMechRead.Num(c, a, "heal_core", 0)));
            if (c.Facts != null) return c.Note("reach", reach, "gain", refund, "heal", healPct);
            QebMechanics.SpawnLive(actor, live);
            string row = c.Str(a, "row", "Brood");
            for (int guard = 0; guard < 24; guard++)
            {
                var s = PickOwn(c, live, reach, all ? null : c.Cursor); if (s == null) break;
                live.Remove(s);
                int hp = s.Stat("Hitpoints");
                if (refund > 0) QebMechanics.CounterAdd(actor, row, refund);
                if (healPct > 0 && hp > 0) actor.Heal(Math.Max(1, hp * healPct / 100), Message: false, FloatText: true);
                Expire(s, true); n++;
                if (!all) break;
            }
            live.Clear();
            if (n == 0) return Fail(c, "none of your spawns is within reach.");
            if (c.AtomIndex == 0) c.Message = c.Label + ": " + n + " reabsorbed.";
            return n;
        }

        // ---------------- lifecycle (K-3 hooks) ----------------
        internal static void OnEvolve(GameObject o) { ExpireAll(o); }   // C-SPAWN: all spawns expire on a form change
        internal static void OnDeath(GameObject o) { ExpireAll(o); }   // immediate; ExistenceSupport is the fallback (owner not alive)
    }

    public sealed class QebMechanicsSpawnModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("spawn", QebSpawnFactory.Handler, QebMechFlags.Spawns | QebMechFlags.Notes, QebSpawnFactory.Shape, QebSpawnFactory.Check);
            QebMechanics.Register("spawn.registry", QebSpawnFactory.Registry, QebMechFlags.Spawns | QebMechFlags.Beneficial | QebMechFlags.Notes, null, QebSpawnFactory.RegistryCheck);
            QebMechanics.AddHook(QebMechHookKind.Evolve, QebSpawnFactory.OnEvolve);
            QebMechanics.AddHook(QebMechHookKind.Death, QebSpawnFactory.OnDeath);
        }
    }
}

namespace XRL.World.Parts
{
    using QudEvolutionBenchmark;

    // Owner side of C-SPAWN: answers the native existence-support check for the owner's own spawns (same zone, owner
    // alive) and strips itself plus the spawn list from a replica of the owner (G-NOCOPY). New class: save-safe.
    [Serializable]
    public class QebSpawnAnchor : IPart
    {
        public int Schema = 1;
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == PooledEvent<CheckExistenceSupportEvent>.ID || ID == ReplicaCreatedEvent.ID || base.WantEvent(ID, cascade);
        }
        public override bool HandleEvent(CheckExistenceSupportEvent E)
        {
            var me = ParentObject; var o = E.Object;
            if (me != null && o != null && E.SupportedBy == me && string.Equals(o.GetStringProperty(QebSpawnFactory.OwnerProp), me.ID, StringComparison.Ordinal)
                && ApexCombat.Alive(me) && o.CurrentZone != null && o.CurrentZone == me.CurrentZone && BornHere(o))
                return false;   // supported
            return base.HandleEvent(E);
        }
        static bool BornHere(GameObject o)
        {
            string born = o.GetStringProperty(QebSpawnFactory.ZoneProp);
            return string.IsNullOrEmpty(born) || string.Equals(born, o.CurrentZone.ZoneID, StringComparison.Ordinal);
        }
        public override bool HandleEvent(ReplicaCreatedEvent E)
        {
            if (E.Object == ParentObject) { ParentObject.RemoveStringProperty(QebMechanics.SpawnProperty); E.WantToRemove(this); }
            return base.HandleEvent(E);
        }
    }

    // Spawn side: behaviour pulse and on_expire, once per game turn (TurnTick), bounded scans, fresh beat budget per tick.
    [Serializable]
    public class QebSpawnPulse : IPart
    {
        public int Schema = 1;
        public string Behaviour = "", OnExpire = "";
        public bool Fired;
        [NonSerialized] GameObject owner; [NonSerialized] long lookup; [NonSerialized] bool looked;
        static readonly QebMechAtom dread = MakeDread();
        static QebMechAtom MakeDread()
        {
            var p = new QebMechParams(null); p.Set("variant", "dread"); p.Set("turns", "3");
            return new QebMechAtom { Id = "afflict", Raw = "ghost.dread", Index = 1, Params = p };
        }
        public override bool WantTurnTick() { return true; }
        public override bool WantEvent(int ID, int cascade) { return ID == ReplicaCreatedEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(ReplicaCreatedEvent E)
        {
            if (E.Object == ParentObject)
            {
                var o = ParentObject; o.RemoveStringProperty(QebSpawnFactory.OwnerProp); o.RemoveStringProperty(QebSpawnFactory.KindProp); o.RemoveStringProperty(QebSpawnFactory.TechProp);
                E.WantToRemove(this);
            }
            return base.HandleEvent(E);
        }
        GameObject Owner()
        {
            if (owner != null && QebWorld.Valid(owner)) return owner;
            owner = null; long now = XRLCore.CurrentTurn; if (looked && now - lookup < 10 && now >= lookup) return null; looked = true; lookup = now;
            string id = ParentObject.GetStringProperty(QebSpawnFactory.OwnerProp); if (string.IsNullOrEmpty(id)) return null;
            var z = ParentObject.CurrentZone; owner = z == null ? null : z.FindObjectByID(id);
            if (owner == null && The.Player != null && The.Player.ID == id) owner = The.Player;
            return owner;
        }
        int P(string key, int def) { return ParentObject.GetIntProperty(key, def); }
        QebPolicy Policy { get { int v = P(QebSpawnFactory.PolicyProp, 0); return v <= 0 ? QebPolicy.Discriminating : (QebPolicy)(v - 1); } }
        string Type { get { return ParentObject.GetStringProperty(QebSpawnFactory.TypeProp) ?? "Physical"; } }
        int Roll() { int lo = P(QebSpawnFactory.LowProp, 3), hi = P(QebSpawnFactory.HighProp, lo); return ApexCombat.Roll(lo, hi); }
        public override void TurnTick(long TimeTick, int Amount)
        {
            try { Tick(Amount); }
            catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB spawn pulse " + Behaviour + " failed: " + e.Message); }
        }
        void Tick(int amount)
        {
            var me = ParentObject; var here = me == null ? null : me.CurrentCell; if (here == null) return;
            var o = Owner(); if (o == null || !ApexCombat.Alive(o) || o.CurrentZone != here.ParentZone) return;   // ExistenceSupport expires it
            var t = me.GetPart<Temporary>(); bool last = t != null && t.Duration > 0 && t.Duration <= Math.Max(1, amount);
            var b = QebBudget.Beat();
            switch (Behaviour)
            {
                case "burst": if (Burst(o, me, here, ref b)) return; break;
                case "bolt": Bolt(o, me, here, ref b); break;
                case "dread": Dread(o, me, here, ref b); break;
                case "regen": Regen(o, me, here, ref b); break;
                case "mire": Mire(o, here, ref b); break;
            }
            if (last && !Fired && !string.IsNullOrEmpty(OnExpire)) { Fired = true; Expire(o, me, ref b); }
            if (last && QebFxBus.Active) QebFxEmit.Spawn(false, o, me, QebSpawnFactory.KindOf(me), null, 0, null, false, here);   // H15 (v0.5.2): the timer ends this turn
        }
        internal static GameObject Nearest(GameObject owner, GameObject self, Cell from, int r, bool hostileOnly, QebPolicy policy)
        {
            GameObject best = null; int bd = int.MaxValue; var z = from.ParentZone;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int d = Math.Max(Math.Abs(dx), Math.Abs(dy)); if (d >= bd) continue;
                    var c = ApexGeo.At(z, from.X + dx, from.Y + dy); if (c == null) continue;
                    foreach (var x in ApexCombat.Creatures(c, owner))
                    {
                        if (x == self || x.GetStringProperty(QebSpawnFactory.OwnerProp) == owner.ID) continue;
                        if (hostileOnly ? !QebWorld.Hostile(owner, x) : !QebWorld.Affects(owner, x, QebWorld.AreaPolicy(policy))) continue;
                        if (d > 1 && !ApexGeo.Clear(from, c)) continue;
                        best = x; bd = d; break;
                    }
                }
            return best;
        }
        static bool StepToward(GameObject me, Cell to)
        {
            var from = me.CurrentCell; if (from == null || to == null) return false;
            Cell best = null; int bd = ApexGeo.Dist(from, to);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue; var c = ApexGeo.At(from.ParentZone, from.X + dx, from.Y + dy);
                    if (c == null || c.IsSolid() || QebSpawnFactory.HasCreature(c)) continue;
                    int d = ApexGeo.Dist(c, to); if (d < bd) { bd = d; best = c; }
                }
            return best != null && me.DirectMoveTo(best, 0, Forced: true, IgnoreCombat: true) && me.CurrentCell == best;
        }
        // Ball lightning: drifts up to 2 cells toward the nearest creature the technique policy admits, then bursts once.
        bool Burst(GameObject o, GameObject me, Cell here, ref QebBudget b)
        {
            var target = Nearest(o, me, here, 8, false, Policy); if (target == null) return false;
            for (int i = 0; i < 2 && ApexGeo.Dist(me.CurrentCell, target.CurrentCell) > 1; i++) if (!StepToward(me, target.CurrentCell)) break;
            if (me.CurrentCell == null || ApexGeo.Dist(me.CurrentCell, target.CurrentCell) > 1) return false;
            QebWorld.Strike(o, target, Type, Roll(), P(QebSpawnFactory.PenProp, 4), "ball lightning", Policy, ref b);
            Fired = true; QebSpawnFactory.Expire(me, true); return true;
        }
        // Stormcloud: every N turns a bolt at the nearest hostile within range (line of fire); otherwise drift 1 cell.
        void Bolt(GameObject o, GameObject me, Cell here, ref QebBudget b)
        {
            int range = Math.Max(1, P(QebSpawnFactory.RangeProp, 3)), every = Math.Max(1, P(QebSpawnFactory.EveryProp, 2));
            long now = XRLCore.CurrentTurn; int next = P("qeb.spawn.next", 0);
            var target = Nearest(o, me, here, 8, true, Policy); if (target == null) return;
            if (ApexGeo.Dist(here, target.CurrentCell) > range) { StepToward(me, target.CurrentCell); return; }
            if (now < next) return;
            me.SetIntProperty("qeb.spawn.next", (int)Math.Min(int.MaxValue, now + every));
            QebWorld.Strike(o, target, Type, Roll(), P(QebSpawnFactory.PenProp, 4), "the stormcloud", Policy, ref b);
        }
        // Haunt anchor: hostiles within the radius are dreaded once per turn (late-bound afflict 'dread'; fallback DV/MA shift).
        void Dread(GameObject o, GameObject me, Cell here, ref QebBudget b)
        {
            int r = Math.Max(1, Math.Min(4, P(QebSpawnFactory.RadiusProp, 2))), stage = P(QebSpawnFactory.StageProp, 1), n = 0;
            var info = QebMechanics.Info("afflict"); var tech = QebMechCatalog.Tech(me.GetStringProperty(QebSpawnFactory.TechProp));
            var z = here.ParentZone;
            for (int dy = -r; dy <= r && n < 8; dy++)
                for (int dx = -r; dx <= r && n < 8; dx++)
                {
                    var c = ApexGeo.At(z, here.X + dx, here.Y + dy); if (c == null) continue; var objs = c.Objects;
                    for (int i = 0; i < objs.Count && n < 8; i++)
                    {
                        var h = objs[i]; if (!ApexCombat.Creature(h) || !QebWorld.Hostile(o, h) || !QebWorld.Affects(o, h, QebPolicy.Discriminating)) continue;
                        if (!QebMechanics.Gate(o, QebMechanics.KAfflict, h, 1, 77) || !QebWorld.Charge(QebCharge.Effects, ref b, z)) continue;
                        bool done = false;
                        if (info != null && info.Handler != null && tech != null && QebMechanics.Depth == 0)
                        {
                            var ctx = QebMechanics.Begin(o, tech, null, stage, P(QebSpawnFactory.RankProp, 1), QebMechPhase.Reaction, QebMechFamily.Passive);
                            try { ctx.Foes.Add(h); ctx.Target = h; ctx.Atom = dread; ctx.AtomIndex = 1; ctx.Budget = b; done = info.Handler(ctx, dread) > 0; b = ctx.Budget; }
                            catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB haunt dread failed: " + e.Message); }
                            finally { QebMechanics.End(ctx); }
                        }
                        if (!done)
                        {
                            string src = "qeb.spawn.dread";
                            XRL.World.Effects.QebMechShift.Grant(h, o, src, "dread", "DV", -(2 + stage), 3);
                            XRL.World.Effects.QebMechShift.Grant(h, o, src, "dread", "MA", -(2 + stage), 3);
                        }
                        n++;
                    }
                }
        }
        // Shade tree: allies within the radius regain the stored amount each turn.
        void Regen(GameObject o, GameObject me, Cell here, ref QebBudget b)
        {
            int r = Math.Max(1, Math.Min(4, P(QebSpawnFactory.RadiusProp, 2))), amount = Math.Max(1, P(QebSpawnFactory.LowProp, 2)), n = 0; var z = here.ParentZone;
            for (int dy = -r; dy <= r && n < 8; dy++)
                for (int dx = -r; dx <= r && n < 8; dx++)
                {
                    var c = ApexGeo.At(z, here.X + dx, here.Y + dy); if (c == null) continue; var objs = c.Objects;
                    for (int i = 0; i < objs.Count && n < 8; i++)
                    {
                        var f = objs[i]; if (f == me || !ApexCombat.Creature(f) || !QebWorld.Ally(o, f)) continue;
                        var hp = f.GetStat("Hitpoints"); if (hp == null || hp.Value >= hp.BaseValue || !QebWorld.Charge(QebCharge.Effects, ref b, z)) continue;
                        f.Heal(amount, Message: false, FloatText: true); n++;
                    }
                }
        }
        // Sinkhole: a creature standing in it (not flying) is mired for the turn (move penalty), by the technique policy.
        void Mire(GameObject o, Cell here, ref QebBudget b)
        {
            var objs = here.Objects;
            for (int i = 0; i < objs.Count; i++)
            {
                var h = objs[i]; if (h == o || !ApexCombat.Creature(h) || h.IsFlying || !QebWorld.Affects(o, h, QebWorld.AreaPolicy(Policy))) continue;
                if (!QebWorld.Charge(QebCharge.Effects, ref b, here.ParentZone)) return;
                ApexCombat.Hinder(o, h, "Mired in a sinkhole", 1, move: 25);
            }
        }
        // on_expire: burst (adjacent creatures by policy, family on-death), heal (the owner), refund (Brood).
        void Expire(GameObject o, GameObject me, ref QebBudget b)
        {
            var here = me.CurrentCell; if (here == null) return;
            switch (OnExpire)
            {
                case "heal": o.Heal(Math.Max(1, P(QebSpawnFactory.LowProp, 4)), Message: false, FloatText: true); break;
                case "refund": QebMechanics.CounterAdd(o, "Brood", Math.Max(1, P(QebSpawnFactory.RefundProp, 1))); break;
                case "burst":
                    {
                        int n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                var c = ApexGeo.At(here.ParentZone, here.X + dx, here.Y + dy); if (c == null) continue; var objs = c.Objects;
                                for (int i = 0; i < objs.Count && n < 8; i++)
                                {
                                    var h = objs[i]; if (h == o || h == me || !ApexCombat.Creature(h) || !QebWorld.Hostile(o, h)) continue;
                                    if (QebWorld.Strike(o, h, Type, Roll(), P(QebSpawnFactory.PenProp, 4), "a fading echo", Policy, ref b, QebWorld.FamDeath) > 0) n++;
                                }
                            }
                    }
                    break;
            }
        }
    }
}
