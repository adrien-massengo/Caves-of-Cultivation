using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts.Mutation;

// =====================================================================================================================
// v0.5.0 M4b QebMechanics: the parameterized mechanic library kernel (MECHANICS_LIBRARY.md sections 1, 3 and 4.1).
// Owns no saved state of its own: the registry, context pool, ledgers and per-creature observation table are static
// and transient. Persistent library state uses GameObject int/string properties (C-COUNTER, C-WINDOW, C-SPAWN) or
// the serialized effect classes at the bottom of this file (QebMechShift, QebMechLight).
//
// ------------------------------------------- STABLE PUBLIC API (implement against this) -------------------------------
// Catalog contract (generator, EvolutionCatalog.xml <ability> rows; full text in impl/M4b-foundation.md):
//   Mechanic="atom+atom..."      section 1.1 grammar: canonical ids or section 8 aliases, no parentheses, at most 6 atoms,
//                                no duplicates. The FIRST atom is the resolver (targeting, geometry, preview, commit);
//                                later atoms are riders run in order on the same hit set, budget and policy.
//   Geometry="cone"              section 1.5 class word (self target ally cell line cone disc ring star pair adj
//                                spawn-cells zone-visible; aliases aura touch adjacent beam breath burst summon ...).
//   Policy, Terrain, Energy, Cooldown ("n" or "t3,t4,t5"), Unlock, Damage (K-1 type table), Icon, Name, Effect.
//   Damage outside the table is normalized once at load (NormalizeType: first table word, Holy = Radiant, else
//   Physical) and logged in CatalogWarnings; it never throws at run time.
//   Passive="1"                  no activated ability: resolved on the owner in QebMechPhase.Passive (innate rows).
//   <param Key="low" Value="12,17,23,30,38"/>              resolver (first atom) parameter, flat.
//   <param Atom="afflict" Key="variant" Value="unravelling"/>   rider parameter (Atom = the rider's canonical id;
//                                Atom = the resolver's own id is the same as a flat key).
//   Row attributes Range Radius Reach Caps Low High Stages Save DC become resolver params (range radius reach caps
//   low high stages save dc) unless a <param> set the key. Prose values ("8+S", "adjacent creature") are kept as text
//   (Str) and read as absent by Int/At; QebMechParams.Lead(key, def) takes a prose value's leading integer.
//   Numeric arrays are comma separated and stage-indexed (QebMechParams.At): by a "stages"/"tiers" array of the same
//   length when present, else length 6 = stage 0..5, 5 = 1..5, 4 = 2..5, 3 = 3..5 (Domain tiers).
//   <lineages><lineage Id Core><innate .../><weaponrider .../></lineage>: QebMechCatalog.Lineage(key) -> Innates
//   (Passive rows of the lineage core organ) and WeaponRider (run by the core organ on natural-weapon hits).
//
// Organs (Code/QebMechOrgan.cs, one sealed generated subclass per new organ, members OrganId and ProfileId):
//   law mode (ProfileId set) = a QebLawOrgan profile: signature/support rows with Mechanic resolve here (Cast);
//   Domain beats and ultimate fronts keep the law kernel and call LawRiders(...) with the kernel's struck set
//   (phases DomainBeat/UltimateFront: Damage atoms and the profile's law verbs, c.Skip, are not repeated; a refusing
//   first atom does not stop the riders). starter mode (ProfileId "") = one activated ability per row, family
//   Starter. Every phase may be invoked repeatedly for Passive rows (Mutate, load, Sync, each evolution): passive
//   handlers must be idempotent (refresh, never stack) and should key their effects by c.Tech.Id (organ removal
//   calls QebMechShift/QebMechLight.RemoveSource(owner, tech id)).
//
// Registry:
//   interface IQebMechanicModule { void Register(); }   any non-abstract class with a public parameterless constructor
//        is found by reflection once (first use) and its Register() called; it calls QebMechanics.Register(...).
//   QebMechanics.Register(id, handler, flags[, shape][, check])   id must be a canonical id (section 8.1).
//   delegate int QebMechHandler(QebMechContext c, QebMechAtom atom)
//        return < 0 to refuse (set c.Reason; only meaningful for the resolver: nothing is spent), 0 = nothing affected
//        (the cast still commits), > 0 = number of creatures/cells affected.
//   delegate ApexShape QebMechShape(QebMechContext c, Cell cursor)   optional resolver geometry override; must be PURE
//        (no RNG, events, writes): the AoE picker previews with the same builder (T-PREV parity).
//   delegate string QebMechCheck(QebMechContext c, QebMechAtom atom, Cell cursor)   optional refusal text (any atom).
//   QebMechFlags: Harmful, Beneficial, Damage (pure damage packet: skipped on law Domain beats/ultimate fronts, where
//        the law kernel already dealt the profile's Damage), Passive (static/service atom, no-op when cast), Moves,
//        Spawns, Terrain, Notes (v0.9.4: the handler reports its numbers for the ability's text, see c.Facts).
//   Hooks (K-3): AddHook(QebMechHookKind.Evolve|ZoneChange|Load|Death|Cancel, QebMechHook fn); AddBusy(QebMechBusy fn)
//        (evo-guard: a non-null reason makes every QebMechOrgan non-quiescent, so evolution is refused).
//
// Context (QebMechContext, pooled class, one per nesting level; never keep it after End):
//   Actor Organ Tech Atom AtomIndex Stage Rank(E) Policy Terrain Phase Family Origin Cursor Second Zone Target Shape
//   Foes   creatures a HARMFUL atom may affect (policy-admitted; empty under Protective, section 1.6)
//   Friends allies + caster in the area (BENEFICIAL atoms; never hostiles whatever the policy)
//   Struck  creatures the resolver actually damaged (c.Strike adds them); Victims = Struck when the resolver is a
//           Damage atom, else Foes (what harmful riders should iterate).
//   Budget (QebBudget, use ref c.Budget or c.Charge(kind)), Dealt, Cooldown (override, -1 = catalog), Reason, Message,
//   Beat (Domain beat / ultimate front index), Tag (handler scratch, cleared per Begin), Skip (law verbs, law phases).
//   Helpers: Int(key,def) Int(atom,key,def) Str(...) Flag(...) Scale(v) Roll(lo,hi) Pen(base) Strike(t,type,amt,pen[,fam])
//            Charge(kind) Label Cap Range Radius.
//
// Pipeline (K-5):  c = Begin(actor, tech, organ, stage, E, phase, family) ... Cast(c, cursor) | Passive(c) | Resolve(c)
//                  ... End(c).  Aim(c) runs the QebAreaPicker with Preview(c) (section 1.5 classes); Describe(tech,stage).
//   Guards: depth <= MaxDepth (G-DEPTH for nested resolutions), QebScale scope = (stage, E), world integrity (stops when
//   the actor dies or leaves the zone), per-atom exception isolation, Victims/Friends pruned before every rider.
//
// Shared helpers: C-WINDOW Lock/Unlock/Locked/LockLeft; C-COUNTER CounterGet/CounterAdd/CounterSpend/CounterCap;
//   C-SPAWN SpawnAdd/SpawnRemove/SpawnLive/SpawnClear; C-LEDGER Gate(actor, kind, target, turns); transient marks
//   MarkAdd/MarkOf/MarkSpend; KAfflict/KMove/KDrain/KSpawn ledger kinds (G-LEDGER, QebDomain.Key compatible).
//   Lifecycle (K-3): Observe(owner) (end of turn: detects evolution and zone change, returns the evolution serial),
//   NotifyLoad, NotifyDeath, NotifyEvolve, CancelOwner, EvolutionRefusal. Wired from QebMechOrgan: EndTurnEvent ->
//   Observe (Evolve fires post-commit, never inside the transaction), AfterGameLoadedEvent -> NotifyLoad,
//   BeforeDeathRemovalEvent -> NotifyDeath, Cancel -> CancelOwner, Quiescent -> EvolutionRefusal (evo-guard),
//   TookDamageEvent -> EchoReact, AttackerAfterDamage (core organ, own default natural weapon) -> WeaponHit.
//   Law entry: LawRiders(actor, organ, tech, stage, E, phase, shape, anchor, hits, census, skip, beat, ref budget).
//
// Built-in ids registered here: kernel adapters strike ward mark push pull seal echo law.absorb terrain, passive
//   services thermal.aura thermal.suppress hover domain.circle anatomy evo-guard, and the section 4.1 ids statshift
//   light blind execute counter weapon.rider.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public enum QebMechGeo : byte { Self, Target, Ally, Cell, Line, Cone, Disc, Ring, Star, Pair, Adj, SpawnCells, ZoneVisible }
    public enum QebMechPhase : byte { Cast, DomainBeat, UltimateFront, Passive, Reaction }
    // Which QebScale family row scales amounts (SCALING.md): starter organs, law signature/support/Domain/ultimate, passive.
    public enum QebMechFamily : byte { Starter, Signature, Support, Domain, Ultimate, Passive }
    [Flags] public enum QebMechFlags { None = 0, Harmful = 1, Beneficial = 2, Damage = 4, Passive = 8, Moves = 16, Spawns = 32, Terrain = 64, Notes = 128 }
    public enum QebMechHookKind : byte { Evolve = 0, ZoneChange = 1, Load = 2, Death = 3, Cancel = 4 }

    public delegate int QebMechHandler(QebMechContext c, QebMechAtom atom);
    public delegate ApexShape QebMechShape(QebMechContext c, Cell cursor);
    public delegate string QebMechCheck(QebMechContext c, QebMechAtom atom, Cell cursor);
    public delegate void QebMechHook(GameObject creature);
    public delegate string QebMechBusy(GameObject creature);

    public interface IQebMechanicModule { void Register(); }

    public sealed class QebMechInfo
    {
        public string Id, Module; public QebMechHandler Handler; public QebMechFlags Flags; public QebMechShape Shape; public QebMechCheck Check;
        public bool Has(QebMechFlags f) { return (Flags & f) != 0; }
    }

    // ---------------- parameters (parsed once at catalog load; lookups allocate nothing) ----------------
    public sealed class QebMechParams
    {
        public static readonly QebMechParams Empty = new QebMechParams(null);
        readonly Dictionary<string, string> text = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, int[]> ints = new Dictionary<string, int[]>(StringComparer.Ordinal);
        public readonly QebMechParams Parent;   // riders inherit "stages"/"tiers" from the technique root
        public QebMechParams(QebMechParams parent) { Parent = parent; }
        public int Count { get { return text.Count; } }
        public IEnumerable<string> Keys { get { return text.Keys; } }
        public void Set(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            value = value ?? ""; text[key] = value;
            int[] v; if (TryInts(value, out v)) ints[key] = v; else ints.Remove(key);
        }
        static bool TryInts(string s, out int[] v)
        {
            v = null; if (string.IsNullOrEmpty(s)) return false;
            var parts = s.Split(','); var r = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++) if (!int.TryParse(parts[i].Trim(), out r[i])) return false;
            v = r; return true;
        }
        public bool Has(string key) { return key != null && text.ContainsKey(key); }
        // Leading integer of a prose value ("20% +4% per weapon tier" -> 20); def when there is none.
        public int Lead(string key, int def)
        {
            string s = Str(key); if (s == null) return def;
            int i = 0, n = 0; bool neg = false; while (i < s.Length && s[i] == ' ') i++;
            if (i < s.Length && s[i] == '-') { neg = true; i++; }
            int start = i; while (i < s.Length && s[i] >= '0' && s[i] <= '9' && n < 100000000) n = n * 10 + (s[i++] - '0');
            return i == start ? def : neg ? -n : n;
        }
        public void CopyFrom(QebMechParams other) { if (other != null) foreach (var kv in other.text) Set(kv.Key, kv.Value); }
        public string Str(string key, string def = null) { string v; return key != null && text.TryGetValue(key, out v) && v.Length > 0 ? v : def; }
        public int[] Ints(string key) { int[] v; return key != null && ints.TryGetValue(key, out v) ? v : null; }
        public bool Flag(string key, bool def = false)
        {
            string v = Str(key); if (v == null) return def;
            return v == "1" || v == "true" || v == "yes" ? true : v == "0" || v == "false" || v == "no" ? false : def;
        }
        int[] Index(string key) { int[] v; if (ints.TryGetValue(key, out v)) return v; return Parent == null ? null : Parent.Index(key); }
        // Stage-indexed read: an explicit "stages" (or "tiers") array of the same length selects the entry (nearest lower
        // stage, clamped); otherwise the array length gives the convention (6: 0..5, 5: 1..5, 4: 2..5, 3: 3..5).
        public int At(string key, int stage, int def)
        {
            int r = AtRaw(key, stage, def);
            // M7f: the armed boon of the running cast boosts the keys this technique holds (QebBoon).
            if (QebBoon.Root != null && (this == QebBoon.Root || Parent == QebBoon.Root) && key != null && ints.ContainsKey(key)) r = QebBoon.Adjust(key, r);
            return r;
        }
        int AtRaw(string key, int stage, int def)
        {
            int[] v; if (key == null || !ints.TryGetValue(key, out v) || v.Length == 0) return def;
            return v[Math.Max(0, Math.Min(v.Length - 1, StageIndex(v.Length, stage, 1)))];
        }
        // The entry of a list of n values at a stage, not clamped. `two` is the stage at which a list of two starts: 1
        // here and in QebMechRead, 4 for the pairs and fractions of QebMx.
        internal int StageIndex(int n, int stage, int two)
        {
            if (n <= 1) return 0;
            var st = Index("stages"); if (st == null || st.Length != n) st = Index("tiers");
            if (st != null && st.Length == n) { int pick = 0; for (int i = 0; i < n; i++) if (st[i] <= stage) pick = i; return pick; }
            return n >= 6 ? stage : n == 2 ? stage - two : stage - 6 + n;
        }
    }

    public sealed class QebMechAtom
    {
        public string Id, Raw; public int Index; public QebMechParams Params;
        internal QebMechInfo info; internal int infoVersion = -1;
        internal QebMechAtom inner;   // weapon.rider: the effect atom it wraps (built once, cached)
        public QebMechInfo Info { get { if (infoVersion != QebMechanics.Version) { info = QebMechanics.Info(Id); infoVersion = QebMechanics.Version; } return info; } }
    }

    // One catalog technique with a Mechanic string (a QebMechOrgan ability or a QebLawOrgan slot).
    public sealed class QebMechTech
    {
        public string Id, Name, Owner, Slot, Type, Mechanic, Icon, Damage, Effect, Command, GeometryName;
        public int Unlock, Energy; public int[] Cooldown = new int[0];
        public QebMechGeo Geometry; public QebPolicy Policy; public int Terrain; public bool Passive, Law;
        public QebMechAtom[] Atoms = new QebMechAtom[0];
        public QebMechParams Params = new QebMechParams(null);
        public QebMechAtom Resolver { get { return Atoms[0]; } }
        [NonSerialized] internal string sealKind;
        public int CooldownAt(int stage) { if (Cooldown.Length == 0) return 0; if (Cooldown.Length == 1) return Cooldown[0]; return Cooldown[Math.Max(0, Math.Min(Cooldown.Length - 1, stage - 3))]; }
        // M7: a Target row that names a burst radius (see QebMechanics.Burst).
        public bool BurstRow { get { return Geometry == QebMechGeo.Target && (Params.Has("burst_radius") || Params.Has("radius") || Params.Has("consecrated_radius")); } }
        // M7 (run mech-a6): riders do not see the row's flat params, so when the resolver (first atom) deals no damage
        // itself, the row's stated damage ("each takes radiance (22-32 Heat ...)", "takes 31-44 Physical") reached nobody:
        // a strike rider fell back to its small default and a radiance rider dealt nothing. The first damage rider of
        // such a row now inherits the row's damage keys, unless the catalog scoped its own (<param Atom=...>).
        static readonly string[] DamageKeys = { "damage", "low", "high", "type", "pen", "save", "dc", "save_effect" };
        bool damageInherited;
        internal void InheritDamage()
        {
            if (damageInherited) return;
            lock (Params) { if (!damageInherited) { InheritDamageOnce(); damageInherited = true; } }   // the ability texts may ask first, from the UI thread
        }
        void InheritDamageOnce()
        {
            if (Atoms == null || Atoms.Length < 2) return;
            // The row's damage: `damage`/`low` holding numbers (not a bare type name such as "Holy"), or the ghost rows'
            // dice in `hostiles` ("2d6+E Holy; x2 against ...").
            string dmg = Params.Str("damage"), alt = Params.Str("hostiles"); bool numeric = Params.Has("low");
            // "hostiles and neutrals take 10-24 Cold" (kirin frost.demonic support): the row's damage
            // under another name (run mech-a10: the strike rider dealt its default instead).
            string named = dmg == null ? Params.Str("creature_damage") : null; if (named != null) dmg = named;
            if (!numeric && dmg != null) for (int i = 0; i < dmg.Length; i++) if (dmg[i] >= '0' && dmg[i] <= '9') { numeric = true; break; }
            bool aliased = !numeric && QebTps.DiceAt(alt) >= 0;
            if (!numeric && !aliased) return;
            var first = Atoms[0].Info; string fid = Atoms[0].Id;
            if (first == null || first.Has(QebMechFlags.Damage) || fid == "radiance" || fid == "pocket" || fid == "portal" || fid == "drain") return;   // the resolver deals the row's damage itself
            // The deferred atom books the row's damage and pays it later (run mech-a7), except on a row whose deferred
            // part is a stayed blow (time stilled.holy signature): there the radiance lands at once (M7e).
            if (!Params.Has("stayed_blow")) for (int i = 0; i < Atoms.Length; i++) if (Atoms[i].Id == "deferred") return;
            for (int i = 1; i < Atoms.Length; i++)
            {
                var info = Atoms[i].Info; if (info == null || (!info.Has(QebMechFlags.Damage) && Atoms[i].Id != "radiance")) continue;
                var p = Atoms[i].Params; if (p == null || p == Params || p.Has("damage") || p.Has("low")) return;
                if (aliased) { p.Set("damage", alt); return; }
                if (named != null) { p.Set("damage", named); return; }
                for (int k = 0; k < DamageKeys.Length; k++) if (!p.Has(DamageKeys[k]) && Params.Has(DamageKeys[k])) p.Set(DamageKeys[k], Params.Str(DamageKeys[k], ""));
                return;   // one damage rider only: one packet per target
            }
        }
        public bool SelfCentred { get { return Geometry == QebMechGeo.Self || Geometry == QebMechGeo.Adj || Geometry == QebMechGeo.Star || ((Geometry == QebMechGeo.Disc || Geometry == QebMechGeo.Ring) && (Params.Str("center") == "self" || Params.At("range", 1, Params.At("reach", 1, -1)) == 0)); } }
        public int Range(int stage)
        {
            int d;
            switch (Geometry) { case QebMechGeo.Self: d = 0; break; case QebMechGeo.Adj: d = 1; break; case QebMechGeo.Cone: d = 4; break; case QebMechGeo.Disc: case QebMechGeo.Ring: case QebMechGeo.SpawnCells: d = 4; break; case QebMechGeo.ZoneVisible: d = 80; break; default: d = 6; break; }
            // M7f (run mech-f1): a line or cone that states its own length is aimed within that length. Before, the
            // kirin's 3-cell charge accepted (and struck) a creature 5 cells away.
            if (Geometry == QebMechGeo.Line && Params.Ints("line_length") != null)
            {
                d = Params.At("line_length", stage, d); string sc = Params.Str("scales");   // the same growth the lunge itself reads (QebMechRead.StageSteps)
                if (sc != null && sc.IndexOf("stages 2 and 4", StringComparison.Ordinal) >= 0) d += (stage >= 2 ? 1 : 0) + (stage >= 4 ? 1 : 0);
            }
            else if (Geometry == QebMechGeo.Cone) d = Params.At("cone_length", stage, d);
            return Math.Max(0, Params.At("range", stage, Params.At("reach", stage, Params.At("length", stage, d))));
        }
        public int Radius(int stage)
        {
            int d;
            switch (Geometry) { case QebMechGeo.Disc: case QebMechGeo.SpawnCells: d = 2; break; case QebMechGeo.Ring: d = 3; break; case QebMechGeo.Star: d = 4; break; default: d = 0; break; }
            return Math.Max(0, Math.Min(15, Params.At("radius", stage, d)));
        }
        public int Cap(int stage)
        {
            int d = Geometry == QebMechGeo.Target || Geometry == QebMechGeo.Ally || Geometry == QebMechGeo.Cell || Geometry == QebMechGeo.Pair ? 2 : 12;
            if (Geometry == QebMechGeo.Target) d = BurstRow ? 12 : Math.Max(d, Params.At("allies", stage, 0));   // M7: a burst is an area; "up to 2-4 allies" (kirin.aurous.holy support) is that row's cap
            // M7e (run mech-a12, draconic torch.holy signature "burns up to 2-3"): a line's stated pierce count is its cap.
            if (Geometry == QebMechGeo.Line) d = Params.At("pierce_targets", stage, d);
            return Math.Max(1, Params.At("caps", stage, Params.At("cap", stage, Params.At("targets", stage, Params.At("max_targets", stage, d)))));
        }
        public int Angle { get { return Math.Max(15, Math.Min(180, Params.At("angle", 1, 45))); } }

        static QebMechGeo ParseGeo(string g, string where)
        {
            switch (g)
            {
                case "": case "self": case "aura": return QebMechGeo.Self;
                case "target": case "touch": case "adjacent-target": return QebMechGeo.Target;
                case "ally": case "target-ally": return QebMechGeo.Ally;
                case "cell": case "target-cell": return QebMechGeo.Cell;
                case "line": case "beam": return QebMechGeo.Line;
                case "cone": case "breath": return QebMechGeo.Cone;
                case "disc": case "burst": case "ally-disc": case "ally-aura": return QebMechGeo.Disc;
                case "ring": return QebMechGeo.Ring;
                case "star": return QebMechGeo.Star;
                case "pair": case "swap": case "link": return QebMechGeo.Pair;
                case "adj": case "adjacent": return QebMechGeo.Adj;
                case "spawn-cells": case "summon": return QebMechGeo.SpawnCells;
                case "zone-visible": return QebMechGeo.ZoneVisible;
            }
            throw new InvalidOperationException("Unknown QEB mechanic geometry '" + g + "' in " + where + ".");
        }
        static int[] Ints(XmlElement e, string name)
        {
            string raw = e.GetAttribute(name); if (raw == "") return new int[0];
            var parts = raw.Split(','); var r = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++) r[i] = int.Parse(parts[i].Trim());
            return r;
        }
        static readonly string[] RowKeys = { "Range", "range", "Radius", "radius", "Reach", "reach", "Caps", "caps", "Low", "low", "High", "high", "Stages", "stages", "Save", "save", "DC", "dc" };
        // Load-time parse and validation (section 1.1, K-1). requireCost: an activated row must cost Energy > 0 and
        // Cooldown > 0 (as LawData/QebApexData require); Passive rows and law toggles are exempt.
        public static QebMechTech FromXml(XmlElement a, bool requireCost)
        {
            string id = a.GetAttribute("Id");
            var t = new QebMechTech
            {
                Id = id, Name = a.GetAttribute("Name"), Owner = a.GetAttribute("Owner"), Slot = a.GetAttribute("Slot"), Type = a.GetAttribute("Type"),
                Mechanic = a.GetAttribute("Mechanic").Trim(), Icon = a.GetAttribute("Icon"), Damage = a.GetAttribute("Damage"), Effect = a.GetAttribute("Effect"),
                GeometryName = a.GetAttribute("Geometry").Trim().ToLowerInvariant(), Passive = a.GetAttribute("Passive") == "1"
            };
            int v;
            t.Unlock = int.TryParse(a.GetAttribute("Unlock"), out v) ? v : 0;
            t.Energy = int.TryParse(a.GetAttribute("Energy"), out v) ? v : 0;
            t.Cooldown = Ints(a, "Cooldown");
            t.Geometry = ParseGeo(t.GeometryName, id);
            t.Policy = QebWorld.ParsePolicy(a.GetAttribute("Policy"), QebPolicy.Discriminating);
            t.Terrain = int.TryParse(a.GetAttribute("Terrain"), out v) ? Math.Max(0, Math.Min(3, v)) : 0;
            t.Command = id.StartsWith("qeb.a.", StringComparison.Ordinal) ? "qeb.cmd.mech." + id.Substring(6) : "qeb.cmd.mech." + id;
            if (requireCost && !t.Passive && (t.Energy <= 0 || t.Cooldown.Length == 0 || t.Cooldown[0] <= 0)) throw new InvalidOperationException("QEB mechanic technique cost missing: " + id);
            t.Damage = QebMechanics.NormalizeType(t.Damage, id);   // K-1 table (non-table strings: logged catalog warning)
            t.Atoms = QebMechanics.Parse(t.Mechanic, id);
            var byAtom = new Dictionary<string, QebMechParams>(StringComparer.Ordinal);
            foreach (XmlNode n in a.ChildNodes)
            {
                var p = n as XmlElement; if (p == null || p.Name != "param") continue;
                string atom = p.GetAttribute("Atom").Trim(), key = p.GetAttribute("Key");
                if (atom != "") { string canon = QebMechanics.Canonical(atom); if (canon == null) throw new InvalidOperationException("QEB mechanic param for unknown atom '" + atom + "' in " + id + "."); atom = canon; }
                QebMechParams target;
                if (atom == "" || atom == t.Atoms[0].Id) target = t.Params;
                else if (!byAtom.TryGetValue(atom, out target)) byAtom[atom] = target = new QebMechParams(t.Params);
                target.Set(key, p.GetAttribute("Value"));
            }
            // Row attributes the generator emits beside the params (Range, Radius; law signature Stages/Low/High/Reach/
            // Caps/Save/DC) become resolver params unless an explicit <param> already set the key.
            for (int i = 0; i < RowKeys.Length; i += 2)
                if (a.HasAttribute(RowKeys[i]) && !t.Params.Has(RowKeys[i + 1])) t.Params.Set(RowKeys[i + 1], a.GetAttribute(RowKeys[i]));
            for (int i = 0; i < t.Atoms.Length; i++)
            {
                QebMechParams own;
                t.Atoms[i].Params = i == 0 ? t.Params : byAtom.TryGetValue(t.Atoms[i].Id, out own) ? own : new QebMechParams(t.Params);
            }
            return t;
        }
    }

    // Mechanic organs' technique lists, built from the already-parsed QebAbilityData descriptors (no second XML parse).
    public static class QebMechCatalog
    {
        static readonly Dictionary<string, QebMechTech[]> organs = new Dictionary<string, QebMechTech[]>(StringComparer.Ordinal);
        static readonly Dictionary<string, QebMechTech> byId = new Dictionary<string, QebMechTech>(StringComparer.Ordinal);
        public static QebMechTech[] ForOrgan(string organId)
        {
            QebMechTech[] list; if (organId == null) return new QebMechTech[0];
            if (organs.TryGetValue(organId, out list)) return list;
            lock (QebXml.Gate) return organs.TryGetValue(organId, out list) ? list : Read(organId);
        }
        static QebMechTech[] Read(string organId)
        {
            QebMechTech[] list; var d = QebAbilityData.Mutation(organId);
            var ids = d.GetAttribute("Techniques").Split(',');
            var tmp = new List<QebMechTech>(ids.Length);
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i].Trim(); if (id == "") continue;
                var a = QebAbilityData.Ability(id);
                if (a.GetAttribute("Owner") != organId) throw new InvalidOperationException("QEB mechanic technique ownership mismatch: " + id);
                if (a.GetAttribute("Mechanic") == "") throw new InvalidOperationException("QEB mechanic organ technique without Mechanic: " + id);
                var t = QebMechTech.FromXml(a, true); tmp.Add(t); byId[id] = t;
            }
            list = tmp.ToArray(); organs[organId] = list; return list;
        }
        public static QebMechTech Tech(string id) { QebMechTech t; if (id == null) return null; lock (QebXml.Gate) return byId.TryGetValue(id, out t) ? t : null; }
        internal static void Remember(QebMechTech t) { if (t != null && !string.IsNullOrEmpty(t.Id)) lock (QebXml.Gate) byId[t.Id] = t; }

        // <lineages><lineage Id Core ...><innate Id Name Mechanic Text><param .../></innate><weaponrider Mechanic>...
        // Built once on first use. A bad row is skipped with a catalog warning instead of disabling the lineage.
        static volatile Dictionary<string, QebMechLineage> lineages;
        public static QebMechLineage Lineage(string key)
        {
            if (lineages == null) lock (QebXml.Gate) if (lineages == null) LoadLineages();
            QebMechLineage l; return key != null && lineages.TryGetValue(key, out l) ? l : null;
        }
        static void LoadLineages()
        {
            var map = new Dictionary<string, QebMechLineage>(StringComparer.Ordinal);
            try
            {
                var rows = new XmlDocument();   // for the rows made up from path deltas: the shared document is never changed
                foreach (XmlElement l in QebXml.Evolution.SelectNodes("/qebEvolution/lineages/lineage"))
                {
                    var row = new QebMechLineage { Id = l.GetAttribute("Id"), Core = l.GetAttribute("Core"), Body = l.GetAttribute("Body") };
                    var innate = new List<QebMechTech>();
                    foreach (XmlNode n in l.ChildNodes)
                    {
                        var e = n as XmlElement; if (e == null || (e.Name != "innate" && e.Name != "weaponrider")) continue;
                        string where = e.Name == "innate" ? e.GetAttribute("Id") : "qeb.weaponrider." + row.Id;
                        try
                        {
                            var t = QebMechTech.FromXml(e, false);
                            t.Id = where; t.Owner = row.Core; if (t.Name == "") t.Name = e.Name == "innate" ? where : "natural weapon rider";
                            if (t.Effect == "") t.Effect = e.GetAttribute("Text");
                            if (e.Name == "innate") { t.Passive = true; innate.Add(t); } if (e.Name != "innate" || t.Atoms[0].Id == "weapon.rider") row.WeaponRider = t;   // v0.9.4: an innate may be the rider itself (void)
                            Remember(t);
                        }
                        catch (Exception x) { QebMechanics.Warn(where + " skipped: " + x.Message); }
                    }
                    row.Innates = innate.ToArray();
                    ReadPathDeltas(rows, l, row);
                    if (row.Id != "") map[row.Id] = row;
                }
            }
            catch (Exception x) { QebMechanics.Warn("lineage rows unreadable: " + x.Message); }
            lineages = map;
        }
        // M4-followups: <pathdelta Path="qeb.p.<lineage>.<path>"><param Key="*_mechanic" Value="atom[+atom]"/>...</pathdelta>
        // (MECHANICS_LIBRARY 7.8: burrow_mechanic). Each *_mechanic param becomes one synthetic Passive technique (Id
        // "qeb.pathdelta.<path>.<key>", Owner = the Path, Slot = the key) whose resolver params are the delta's other
        // params (prose kept as text). A bad row is skipped with a catalog warning.
        static void ReadPathDeltas(XmlDocument doc, XmlElement l, QebMechLineage row)
        {
            foreach (XmlNode n in l.ChildNodes)
            {
                var pd = n as XmlElement; if (pd == null || pd.Name != "pathdelta") continue;
                string path = pd.GetAttribute("Path"); if (path == "") continue;
                List<QebMechTech> techs = null;
                foreach (XmlNode m in pd.ChildNodes)
                {
                    var prm = m as XmlElement; if (prm == null || prm.Name != "param") continue;
                    string key = prm.GetAttribute("Key"), value = prm.GetAttribute("Value").Trim();
                    if (!key.EndsWith("_mechanic", StringComparison.Ordinal) || value == "") continue;
                    string where = "qeb.pathdelta." + path + "." + key;
                    try
                    {
                        var e = doc.CreateElement("innate");
                        e.SetAttribute("Id", where); e.SetAttribute("Name", where); e.SetAttribute("Mechanic", value); e.SetAttribute("Passive", "1");
                        foreach (XmlNode q in pd.ChildNodes)
                        {
                            var other = q as XmlElement; if (other == null || other.Name != "param") continue;
                            string k = other.GetAttribute("Key"); if (k == "" || k.EndsWith("_mechanic", StringComparison.Ordinal)) continue;
                            var c = doc.CreateElement("param"); c.SetAttribute("Key", k); c.SetAttribute("Value", other.GetAttribute("Value")); e.AppendChild(c);
                        }
                        var t = QebMechTech.FromXml(e, false);
                        t.Id = where; t.Owner = path; t.Slot = key; t.Passive = true;
                        (techs ?? (techs = new List<QebMechTech>(2))).Add(t);
                        Remember(t);
                    }
                    catch (Exception x) { QebMechanics.Warn(where + " skipped: " + x.Message); }
                }
                if (techs != null) row.PathDeltas[path] = techs.ToArray();
            }
        }
        // The path-delta techniques declared for one path id (null when none). Lineage key = third segment of the id.
        public static QebMechTech[] PathDelta(string pathId)
        {
            if (pathId == null || !pathId.StartsWith("qeb.p.", StringComparison.Ordinal)) return null;
            int dot = pathId.IndexOf('.', 6); string key = dot < 0 ? pathId.Substring(6) : pathId.Substring(6, dot - 6);
            var l = Lineage(key); QebMechTech[] r;
            return l != null && l.PathDeltas.TryGetValue(pathId, out r) ? r : null;
        }
    }
    public sealed class QebMechLineage
    {
        public string Id, Core, Body; public QebMechTech[] Innates = new QebMechTech[0]; public QebMechTech WeaponRider;
        public readonly Dictionary<string, QebMechTech[]> PathDeltas = new Dictionary<string, QebMechTech[]>(StringComparer.Ordinal);
    }

    // ---------------- per-cast context (pooled; one per nesting level) ----------------
    public sealed class QebMechContext
    {
        public GameObject Actor; public BaseMutation Organ; public QebMechTech Tech; public QebMechAtom Atom; public int AtomIndex;
        public int Stage, Rank; public QebPolicy Policy; public int Terrain; public QebMechPhase Phase; public QebMechFamily Family;
        public Cell Origin, Cursor, Second; public Zone Zone; public GameObject Target;
        public ApexShape Shape;
        public readonly List<GameObject> Foes = new List<GameObject>(32), Friends = new List<GameObject>(16), Struck = new List<GameObject>(32);
        public readonly List<Cell> Cells = new List<Cell>(64);   // handler scratch
        public QebBudget Budget;
        public int Dealt, Affected, Resolved, Cooldown = -1, Beat;
        public string Reason, Message;
        public object Tag;
        public bool Later;             // the second or third front of an ultimate: friends were helped with the first (see HelpsOnce)
        public HashSet<GameObject> Saved;   // an ultimate whose text knows one save for blow and effect: who has made it
        /// <summary>A save against an effect. Where the text ties blow and effect to one save (one_save=1) the roll of the blow counts; one_save=2: the effect comes all the same.</summary>
        public bool Resists(GameObject h, string stat, int dc) { return Saved != null ? Tech.Params.At("one_save", Stage, 1) == 1 && Saved.Contains(h) : LawCombat.Save(Actor, h, stat, dc, Label); }
        /// <summary>How long an effect still holds who has made the save of the ultimate ("shortens the bind to 1 turn"); 0: not at all.</summary>
        public int SavedTurns { get { return Saved == null ? 0 : Tech.Params.At("saved_turns", Stage, 0); } }
        public Dictionary<GameObject, int> Given; public int FrontDealt, FrontKills, DealtBefore;   // what this front of an ultimate dealt and killed, before any rider
        public HashSet<string> Skip;   // law phases: law verbs the kernel already resolved (the profile's Verbs)
        internal bool InUse;
        // v0.9.4: a probe (QebAbilityText) runs a handler marked QebMechFlags.Notes without a world to learn the numbers its
        // description shows. The handler computes its values first and then says "if (c.Facts != null) return c.Note(...)"
        // before it touches a creature, a cell, a budget or the random generator. Null in play.
        internal QebFacts Facts;
        internal int Note(params object[] pairs) { Facts.Add((Atom ?? Tech.Atoms[0]).Id, pairs); return 0; }
        internal QebSpan Span(int low, int high) { return new QebSpan(Scale(low), Scale(high)); }   // what Roll(low, high) can give
        // What ApexCombat.Hinder makes of a duration and an amount inside this technique's scope (SCALING.md row 8).
        internal int HinderTurns(int turns) { return Math.Max(1, Math.Min(6, turns + QebScale.SeverityTurns(Stage, Rank))); }
        internal int HinderAmount(int amount) { return QebScale.Percent(amount, QebScale.SeverityPct(Stage, Rank)); }
        internal void Reset()
        {
            Facts = null;
            Saved = null; Actor = null; Organ = null; Tech = null; Atom = null; AtomIndex = 0; Stage = 0; Rank = 1; Policy = QebPolicy.Discriminating; Terrain = 0; Skip = null; Later = false; FrontDealt = FrontKills = DealtBefore = 0; Given = null;
            Phase = QebMechPhase.Cast; Family = QebMechFamily.Starter; Origin = Cursor = Second = null; Zone = null; Target = null; Shape = null;
            Foes.Clear(); Friends.Clear(); Struck.Clear(); Cells.Clear(); Budget = QebBudget.Beat(); Dealt = Affected = Resolved = Beat = 0; Cooldown = -1; BoonPoints = BoonPct = BoonPen = 0; BoonArmed = false; Boon = BoonPrev = null; BoonRoot = null;
            Reason = Message = null; Tag = null;
        }
        public string Label { get { return Tech == null ? "the working" : Tech.Name; } }
        public int G { get { return Math.Min(4, Math.Max(0, Rank - 1)); } }
        public int Range { get { return Tech.Range(Stage); } }
        public int Radius { get { return Tech.Radius(Stage); } }
        public int Cap { get { return Whole ? Math.Max(Tech.Cap(Stage), Math.Max(Struck.Count, Friends.Count)) : Tech.Cap(Stage) + (Family == QebMechFamily.Signature ? QebScale.TargetBonus(Rank) : 0); } }
        /// <summary>Domains and ultimates act on everyone they strike (v1.2.1).</summary>
        public bool Whole { get { return Phase == QebMechPhase.DomainBeat || Phase == QebMechPhase.UltimateFront; } }
        public bool Ultimate { get { return Phase == QebMechPhase.UltimateFront; } }
        /// <summary>Of a number that an ultimate states in all, the share of this front: 12 make 4, 4 and 4; 8 make 2, 3 and 3.</summary>
        public int Share(int all) { return all * (Beat + 1) / 3 - all * Beat / 3; }
        public bool ResolverDamages { get { var i = Tech == null || Tech.Atoms.Length == 0 ? null : Tech.Atoms[0].Info; return i != null && i.Has(QebMechFlags.Damage); } }
        // What a harmful rider should iterate: the creatures the resolver damaged, or (non-damaging resolver) the admitted foes.
        public List<GameObject> Victims { get { return ResolverDamages || Phase == QebMechPhase.DomainBeat || Phase == QebMechPhase.UltimateFront ? Struck : Foes; } }
        public int Int(string key, int def) { return (Atom ?? Tech.Atoms[0]).Params.At(key, Stage, def); }
        public int Int(QebMechAtom a, string key, int def) { return (a ?? Atom ?? Tech.Atoms[0]).Params.At(key, Stage, def); }
        public string Str(string key, string def = null) { return (Atom ?? Tech.Atoms[0]).Params.Str(key, def); }
        public string Str(QebMechAtom a, string key, string def) { return (a ?? Atom ?? Tech.Atoms[0]).Params.Str(key, def); }
        public bool Flag(QebMechAtom a, string key, bool def) { return (a ?? Atom ?? Tech.Atoms[0]).Params.Flag(key, def); }
        // C-02 family scaling (SCALING.md rows 1-4, 9, 11): catalog value + additive mastery term, then the family percent.
        public int Scale(int value)
        {
            switch (Family)
            {
                case QebMechFamily.Signature: return QebScale.Percent(value + G, QebScale.SignaturePct(Stage, Rank) * (100 + BoonPct) / 100);
                case QebMechFamily.Support: return QebScale.Percent(value + 2 * G, QebScale.WardPct(Stage, Rank) * (100 + BoonPct) / 100);
                case QebMechFamily.Domain: return QebScale.Percent(value + G, QebScale.DomainPct(Rank));
                case QebMechFamily.Ultimate: return QebScale.Percent(value + 2 * G, QebScale.UltimatePct(Rank));
                case QebMechFamily.Passive: return value + QebScale.PassiveBonus(Rank);
                default: return QebScale.Percent(value + QebScale.StarterBonus(Rank, Stage), QebScale.StarterPct(Stage) * (100 + BoonPct) / 100);
            }
        }
        public int Roll(int low, int high) { return ApexCombat.Roll(Scale(low), Scale(high)); }
        // M7f (QebBoon): the clause armed for this cast, the points it will pay, and its damage percent / penetration.
        public QebBoon.Clause Boon, BoonPrev; public QebMechParams BoonRoot; public int BoonPoints, BoonPrevPoints, BoonPct, BoonPen; public bool BoonArmed;
        public int Pen(int basePen)
        {
            switch (Family)
            {
                case QebMechFamily.Starter: return basePen + (Stage > 0 ? QebScale.PenBonus(Rank) : 0);
                case QebMechFamily.Domain: case QebMechFamily.Passive: return basePen + Math.Max(3, Stage) + QebScale.DomainPen(Rank);
                case QebMechFamily.Ultimate: return basePen + 2 + Math.Max(3, Stage) + QebScale.PenBonus(Rank);
                default: return basePen + Stage + QebScale.PenBonus(Rank) + BoonPen;
            }
        }
        // One kernel packet (QebWorld.Strike: policy, protection, budget, native attribution) recorded in Struck/Dealt.
        public int Strike(GameObject target, string type, int amount, int pen, byte family = QebWorld.FamNone)
        {
            int dealt = QebWorld.Strike(Actor, target, type, amount, pen, Label, Policy, ref Budget, family);
            if (dealt > 0) { Dealt += dealt; if (!Struck.Contains(target)) Struck.Add(target); }
            return dealt;
        }
        public bool Charge(QebCharge kind) { return QebWorld.Charge(kind, ref Budget, Zone); }
        public string DamageType(QebMechAtom a)
        {
            string t = Str(a, "type", null) ?? Str(a, "damage_type", null);
            if (t != null && QebWorld.KnownType(t)) return t;
            return Tech != null && Tech.Damage != "" && Tech.Damage != "None" ? Tech.Damage : "Physical";
        }
    }

    public static class QebMechanics
    {
        public const int MaxAtoms = 8, MaxDepth = 3;
        // G-LEDGER kinds for library riders (QebDomain.Key compatible: law organ 1-15 and Apex 16-47 are taken).
        public const int KAfflict = 7, KMove = 8, KDrain = 9, KSpawn = 10;
        public static int Version { get; private set; }
        public static int Refused, Missing, Faults;

        // ---------------- canonical ids and aliases (section 8, generated from MECHANICS_LIBRARY.md) ----------------
        const string CanonicalData = "absorb.intake afflict anatomy anchor-lock annihilate barrier beguile blind blood-price breath burrow cleanse consequence cooldown-shift counter counterfeit darkness deferred devour discharge dispel dissolve domain.circle dragon.crush dragon.interpose dragon.tide drain duration-shift echo energy-grant entomb entropy-contagion evo-guard execute flight fold fold-other haste heal heat-theft hive.assimilate hive.bore hive.carry hive.coalesce hive.collective hive.comb hive.converge hive.edict hive.lattice hive.reknit hive.sacrifice hive.shared-sight hover hp-shift indwell judge kill-credit kirin.av-theft kirin.consecrate kirin.footing kirin.grazenot kirin.hoofprint kirin.peace kirin.pyrefeed law.absorb leap ledger lift light liquid mark mark.named pacify phase phase.anchor phase.other phase.pass phase.strike pocket portal possess projection proscription pull push quake radiance reach-strike redirect relocate retaliate rewind root rust seal sever silence slow snapshot soul-rend soul-strike spawn spawn.registry speed-theft spire spirit-pressure spirit-vulnerability stabilize stall stasis stasis.hold statshift strike swap swim terrain thermal.aura thermal.cycle thermal.suppress veto ward weapon.rider";
        const string AliasData = "absorb=absorb.intake;absorb.link=absorb.intake;absorb.spend=absorb.intake;accuse=mark.named;anatomy.clepsydra-core=anatomy;anatomy.drake=anatomy;anatomy.kirin=anatomy;anatomy.swarm-core=anatomy;anatomy.void-core=anatomy;anchor_lock=anchor-lock;astral-projection=projection;astral-projection.swap=swap;barrier_ownership=barrier;body.essence=anatomy;bound-echo=projection;cleanse.self=cleanse;consume=devour;contract=afflict;control-veto=veto;crease_reach=reach-strike;crush=strike;devour.spend=devour;dragon.afflict=afflict;dragon.bind=root;dragon.burden=redirect;dragon.burrow=burrow;dragon.cleanse=cleanse;dragon.devour=devour;dragon.dive=leap;dragon.drain=drain;dragon.drowning=afflict;dragon.excavate=terrain;dragon.flight=flight;dragon.floodwater=liquid;dragon.gale=push;dragon.heat_theft=heat-theft;dragon.hoard=counter;dragon.lift=lift;dragon.lunge=leap;dragon.night=darkness;dragon.pearl=counter;dragon.pressure=dragon.crush;dragon.quake=quake;dragon.rain=liquid;dragon.scales=statshift;dragon.spire=spire;dragon.storm_eye=counter;dragon.stormcloud=spawn;dragon.swim=swim;dragon.verdict=ledger;dragon.years=counter;drain-readiness=cooldown-shift;drone=spawn;entropy=afflict;entropy.duration-eat=duration-shift;entropy.unmake=execute;essence-harvest=kill-credit;excavate=terrain;excise=counterfeit;fold_other=fold-other;gapped=afflict;ghost.bloodless=veto;ghost.darkness=darkness;ghost.deed-ledger=ledger;ghost.drain=drain;ghost.dread=afflict;ghost.entomb=entomb;ghost.escort-phase=phase.other;ghost.evolution-guard=evo-guard;ghost.exorcise=cleanse;ghost.fed=hp-shift;ghost.forget=pacify;ghost.haunt-anchor=spawn;ghost.indwell=indwell;ghost.phase-other=phase.other;ghost.phase-pass=phase.pass;ghost.radiance=radiance;ghost.shade-summon=spawn;ghost.spirit-vulnerability=spirit-vulnerability;ghost.veil=phase;ghost.veil-anchor=phase.anchor;ghost.veil-strike=phase.strike;ghost.verdict=judge;hive.brood=counter;hive.brood-seed=afflict;hive.existence-support=spawn.registry;hive.interpose=redirect;hive.knot-swap=swap;hive.node=hive.lattice;hive.reabsorb=spawn.registry;hive.reflect=echo;hive.registry=spawn.registry;hive.snare=root;hive.thread=hive.lattice;hive.thread-drain=drain;hive.ward-mirror=ward;hollow-light=light;intercession=redirect;judgment-ledger=ledger;kirin.afflict=afflict;kirin.anchor=kirin.footing;kirin.auspice=counter;kirin.av_theft=kirin.av-theft;kirin.balllightning=spawn;kirin.bellward=ward;kirin.buried=afflict;kirin.charge=counter;kirin.cloudstep=leap;kirin.cloudtread=flight;kirin.desiccate=liquid;kirin.devour_corpse=devour;kirin.edge=counter;kirin.encase=stasis;kirin.entwine=root;kirin.frostbite=afflict;kirin.heat_theft=heat-theft;kirin.icebridge=liquid;kirin.magnet=pull;kirin.parched=afflict;kirin.pelt=statshift;kirin.plant=spawn;kirin.portent=counter;kirin.proclaim=afflict;kirin.reflect=retaliate;kirin.rime=afflict;kirin.rimeshroud=ward;kirin.root=root;kirin.seeded=afflict;kirin.shadetree=spawn;kirin.sinkhole=spawn;kirin.soaked=afflict;kirin.spring=liquid;kirin.waterstride=swim;law.echo=echo;law.mark=mark;law.pull=pull;law.push=push;law.seal=seal;law.ward=ward;life-drain=drain;light.aura=light;lunge=leap;native:AddLight=light;native:Blind=blind;native:HealsNaturallyEvent=afflict;native:IFlightSource=hover;native:LifeDrain=drain;native:Paralyzed=stall;native:Rusted=rust;native:StatShifter=statshift;null=dispel;null.dispel=dispel;null.lengthen=cooldown-shift;null.silence=silence;null.stabilize=stabilize;qeb.soul.rule=soul-strike;release=counterfeit;retaliation=retaliate;seal-ward=veto;self-buff=statshift;siphon=speed-theft;soul-bind=redirect;soul-bind.protective=redirect;soul-rend.restore=soul-rend;stretch=afflict;structural=terrain;thermal.shock=afflict;time.age=afflict;time.consequence=consequence;time.deferred=deferred;time.drain=drain;time.echo=spawn;time.energy_grant=energy-grant;time.haste=haste;time.hours_bank=counter;time.lag=afflict;time.ledger=stasis.hold;time.moment_theft=counter;time.own_hours=duration-shift;time.retribution=ledger;time.rewind=rewind;time.ripen=duration-shift;time.slow=slow;time.snapshot=snapshot;time.speed_theft=speed-theft;time.stall=stall;time.stasis=stasis;time.weather=terrain";
        static HashSet<string> canonical; static Dictionary<string, string> alias;
        static void LoadIds()
        {
            if (canonical != null) return;
            var c = new HashSet<string>(CanonicalData.Split(' '), StringComparer.Ordinal);
            var a = new Dictionary<string, string>(256, StringComparer.Ordinal);
            foreach (var pair in AliasData.Split(';')) { int eq = pair.IndexOf('='); if (eq > 0) a[pair.Substring(0, eq)] = pair.Substring(eq + 1); }
            alias = a; canonical = c;
        }
        public static bool IsCanonical(string id) { LoadIds(); return id != null && canonical.Contains(id); }
        public static int CanonicalCount { get { LoadIds(); return canonical.Count; } }
        // Raw design id -> canonical id (null when unknown). "law.X" and bare "X" are the same id, except law.absorb.
        public static string Canonical(string raw)
        {
            LoadIds(); if (string.IsNullOrEmpty(raw)) return null;
            string s = raw.Trim(); string c;
            if (canonical.Contains(s)) return s;
            if (alias.TryGetValue(s, out c)) return c;
            if (s.StartsWith("law.", StringComparison.Ordinal) && canonical.Contains(s.Substring(4))) return s.Substring(4);
            return null;
        }
        // Section 1.1 grammar. Throws at catalog load on any violation (unknown atom, parentheses, > 6 atoms, duplicate).
        public static QebMechAtom[] Parse(string mechanic, string where)
        {
            if (string.IsNullOrEmpty(mechanic)) throw new InvalidOperationException("Empty QEB mechanic string in " + where + ".");
            if (mechanic.IndexOf('(') >= 0 || mechanic.IndexOf(')') >= 0) throw new InvalidOperationException("Parenthetical modifier in QEB mechanic '" + mechanic + "' (" + where + "): move it to params.mode.");
            var raw = mechanic.Split('+');
            if (raw.Length > MaxAtoms) throw new InvalidOperationException("QEB mechanic '" + mechanic + "' has more than " + MaxAtoms + " atoms (" + where + ").");
            var atoms = new QebMechAtom[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                string r = raw[i].Trim(), id = Canonical(r);
                if (id == null) throw new InvalidOperationException("Unknown QEB mechanic atom '" + r + "' in " + where + ".");
                for (int j = 0; j < i; j++) if (atoms[j].Id == id) throw new InvalidOperationException("Duplicate QEB mechanic atom '" + id + "' in " + where + ".");
                atoms[i] = new QebMechAtom { Id = id, Raw = r, Index = i, Params = QebMechParams.Empty };
            }
            return atoms;
        }

        // ---------------- catalog warnings and damage-type normalization (K-1) ----------------
        public static readonly List<string> CatalogWarnings = new List<string>();
        public static void Warn(string text)
        {
            if (CatalogWarnings.Count >= 256 || CatalogWarnings.Contains(text)) return;
            CatalogWarnings.Add(text); MetricsManager.LogWarning("QEB mechanics catalog: " + text);
        }
        // K-1: a table entry (or space-separated list of entries) is returned unchanged; "" and "None" stay as they are.
        // Anything else (generator pass-through prose: "Holy", "Heat/Cold", "Physical 50% / Electric 50%", "Heat (Day
        // eye) or Cold (Night eye)") becomes its first table word, Holy reading as Radiant (library 4.9/4.14 treat them
        // as one family), else Physical, with one logged warning per row instead of failing the whole catalog.
        static readonly char[] typeSeparators = { '/', ' ', '(', ')', ',', ';', '%' };
        public static string NormalizeType(string raw, string where)
        {
            if (string.IsNullOrEmpty(raw) || raw == "None" || QebWorld.KnownType(raw)) return raw ?? "";
            string pick = null;
            var words = raw.Split(typeSeparators, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length && pick == null; i++)
            {
                if (words[i] == "Holy") pick = "Radiant";
                else if (QebWorld.KnownType(words[i])) pick = words[i];
            }
            if (pick == null) pick = "Physical";
            Warn(where + ": damage type '" + raw + "' is not in the K-1 table; resolved as '" + pick + "'.");
            return pick;
        }

        // ---------------- registry ----------------
        static readonly Dictionary<string, QebMechInfo> registry = new Dictionary<string, QebMechInfo>(StringComparer.Ordinal);
        static volatile bool modulesLoaded; static bool loadingModules; static string currentModule;
        public static void Register(string id, QebMechHandler handler, QebMechFlags flags, QebMechShape shape = null, QebMechCheck check = null)
        {
            if (!IsCanonical(id)) throw new InvalidOperationException("QebMechanics.Register: '" + id + "' is not a canonical mechanic id (MECHANICS_LIBRARY 8.1).");
            if (handler == null) throw new ArgumentNullException("handler");
            if (registry.ContainsKey(id)) { MetricsManager.LogWarning("QEB mechanics: duplicate registration of '" + id + "' by " + currentModule + " ignored (kept " + registry[id].Module + ")."); return; }
            registry[id] = new QebMechInfo { Id = id, Handler = handler, Flags = flags, Shape = shape, Check = check, Module = currentModule ?? "QebMechanics" };
            Version++;
        }
        public static QebMechInfo Info(string id) { EnsureModules(); QebMechInfo i; return id != null && registry.TryGetValue(id, out i) ? i : null; }
        public static bool Implemented(string id) { var i = Info(id); return i != null && i.Handler != null; }
        public static int RegisteredCount { get { EnsureModules(); return registry.Count; } }
        // First use: built-ins, then every IQebMechanicModule in this assembly (each library file adds one module class).
        public static void EnsureModules()
        {
            if (modulesLoaded) return;
            lock (QebXml.Gate) if (!modulesLoaded && !loadingModules) LoadModules();   // the modules themselves ask again while they register
        }
        static void LoadModules()
        {
            loadingModules = true;
            try
            {
                currentModule = "QebMechanics"; BuiltIn.Register();
                Type[] types;
                try { types = typeof(QebMechanics).Assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                var iface = typeof(IQebMechanicModule);
                for (int i = 0; i < types.Length; i++)
                {
                    var ty = types[i];
                    if (ty == null || ty.IsAbstract || ty.IsInterface || !iface.IsAssignableFrom(ty) || ty.GetConstructor(Type.EmptyTypes) == null) continue;
                    currentModule = ty.Name;
                    try { ((IQebMechanicModule)Activator.CreateInstance(ty)).Register(); }
                    catch (Exception e) { MetricsManager.LogWarning("QEB mechanics module " + ty.Name + " failed to register: " + e); }
                }
            }
            finally { currentModule = null; loadingModules = false; modulesLoaded = true; Version++; }
        }

        // ---------------- lifecycle hooks (K-3) ----------------
        static readonly List<QebMechHook>[] hooks = { new List<QebMechHook>(), new List<QebMechHook>(), new List<QebMechHook>(), new List<QebMechHook>(), new List<QebMechHook>() };
        static readonly List<QebMechBusy> busy = new List<QebMechBusy>();
        public static void AddHook(QebMechHookKind kind, QebMechHook fn) { if (fn != null && !hooks[(int)kind].Contains(fn)) hooks[(int)kind].Add(fn); }
        public static void AddBusy(QebMechBusy fn) { if (fn != null && !busy.Contains(fn)) busy.Add(fn); }
        static void Fire(QebMechHookKind kind, GameObject o)
        {
            EnsureModules();
            var list = hooks[(int)kind];
            for (int i = 0; i < list.Count; i++)
            {
                try { list[i](o); }
                catch (Exception e) { Faults++; MetricsManager.LogWarning("QEB mechanics " + kind + " hook failed: " + e.Message); }
            }
        }
        // evo-guard: the first reason a registered predicate gives (phased, possessing, projecting, in stasis, ...).
        public static string EvolutionRefusal(GameObject o)
        {
            if (o == null) return null; EnsureModules();
            for (int i = 0; i < busy.Count; i++)
            {
                string why = null;
                try { why = busy[i](o); } catch (Exception e) { Faults++; MetricsManager.LogWarning("QEB evo-guard predicate failed: " + e.Message); }
                if (why != null) return why;
            }
            return null;
        }

        sealed class State { public string Form; public Zone Zone; public long Turn = long.MinValue; public int Evolutions, Lasting; public bool Loaded, Dead, KillWatch; public object Herald; }
        static readonly QebPerCreature<State> states = new QebPerCreature<State>();
        static XRLGame lastGame;
        static State StateOf(GameObject o)
        {
            if (lastGame != The.Game) { lastGame = The.Game; ResetTransient(); }
            return states.Of(o);
        }
        static string FormOf(GameObject o) { var evo = o.GetPart<XRL.World.Parts.QebEvolutionPart>(); return evo == null ? null : evo.FormId; }
        // Called by mechanic organs at end of turn (and before a cast): fires Evolve once per committed form change
        // (post-commit, never inside the evolution transaction) and ZoneChange once per zone change. Allocation-free
        // after the first call; deduplicated per creature per turn. Returns a serial: when it has risen, each organ puts its
        // own passive rows on again (after an evolution, or when lasting effects are missing).
        public static int Observe(GameObject o)
        {
            if (o == null) return 0;
            var s = StateOf(o); long now = XRLCore.CurrentTurn;
            if (s.Turn == now) return s.Evolutions;
            s.Turn = now; int before = s.Evolutions;
            if (s.Dead && ApexCombat.Alive(o)) s.Dead = false;   // v1.3.0: brought back to life; its next death is a death again
            string form = FormOf(o);
            if (!string.Equals(form, s.Form, StringComparison.Ordinal))
            {
                bool first = s.Form == null; s.Form = form;
                if (!first) { s.Evolutions++; Fire(QebMechHookKind.Evolve, o); }
            }
            var z = o.CurrentZone;
            if (z != s.Zone) { bool first = s.Zone == null; s.Zone = z; if (!first) Fire(QebMechHookKind.ZoneChange, o); }
            // v1.3.0: fewer lasting effects than after the last look means that somebody else took them off (another mod, at a return from death).
            // What loading and evolving put on comes back here, what the organs put on through the serial.
            if (s.Evolutions == before && s.Lasting > 0 && LastingEffects(o) < s.Lasting && ApexCombat.Alive(o))
            {
                s.Evolutions++; if (s.KillWatch) XRL.World.Effects.QebKillWatch.Ensure(o); ApplyPathDeltas(o);
            }
            CountLasting(o, s);
            return s.Evolutions;
        }
        // The effects without an end that organs, loading and evolving put on their owner (Passive in our four effect classes).
        static int LastingEffects(GameObject o)
        {
            int n = 0; var fx = o.Effects;
            for (int i = 0, m = fx.Count; i < m; i++)
            {
                var e = fx[i]; var a = e as XRL.World.Effects.QebMechFx; if (a != null) { if (a.Passive) n++; continue; }
                var b = e as XRL.World.Effects.QebMechShift; if (b != null) { if (b.Passive) n++; continue; }
                var c = e as XRL.World.Effects.QebTpsFx; if (c != null) { if (c.Passive) n++; continue; }
                var d = e as XRL.World.Effects.QebMechLight; if (d != null && d.Passive) n++;
            }
            return n;
        }
        static void CountLasting(GameObject o, State s) { s.Lasting = LastingEffects(o); s.KillWatch = s.Lasting > 0 && XRL.World.Effects.QebMechFx.Find<XRL.World.Effects.QebKillWatch>(o, null) != null; }
        // An organ has put its passive rows on: from here on they are expected.
        public static void NoteLasting(GameObject o) { if (o != null) CountLasting(o, StateOf(o)); }
        public static void NotifyLoad(GameObject o)
        {
            if (o == null) return;
            var s = StateOf(o); if (s.Loaded) return;
            s.Loaded = true; s.Form = FormOf(o); s.Zone = o.CurrentZone;
            Fire(QebMechHookKind.Load, o);
        }
        // Every organ reports the death; the first one counts. v1.3.0: when that same organ reports again, it is another death (the creature
        // was brought back and fell again before it ended a turn).
        public static void NotifyDeath(GameObject o, object herald = null)
        {
            if (o == null) return;
            var s = StateOf(o); if (s.Dead && (herald == null || herald != s.Herald)) return;
            s.Dead = true; s.Herald = herald; Fire(QebMechHookKind.Death, o);
        }
        public static void CancelOwner(GameObject o, string reason) { if (o != null) Fire(QebMechHookKind.Cancel, o); }
        // M4-followups: the <pathdelta> *_mechanic reader (QebMechCatalog.PathDelta). Resolved as Passive rows on the
        // owner after every evolution and load (Evolve/Load hooks registered by BuiltIn): the form's exact path (a holy or
        // demonic route) first, then its primary ancestry path, a key the exact path declares is not repeated from the
        // primary. Stage = the form rank (root forms carry no rank and declare nothing). Handlers are idempotent syncs
        // that also re-check eligibility themselves. Allocates only on evolution/load (form id split).
        public static int ApplyPathDeltas(GameObject o)
        {
            if (o == null || !QebWorld.Valid(o)) return 0;
            string form = FormOf(o); if (string.IsNullOrEmpty(form) || !form.StartsWith("qeb.f.", StringComparison.Ordinal)) return 0;
            var p = form.Split('.'); int rank;
            if (p.Length < 5 || !int.TryParse(p[p.Length - 1], out rank)) return 0;
            string primary = "qeb.p." + p[2] + "." + p[3], exact = p.Length >= 6 ? primary + "." + p[4] : primary;
            var own = QebMechCatalog.PathDelta(exact);
            int n = RunDeltas(o, own, null, rank);
            if (exact != primary) n += RunDeltas(o, QebMechCatalog.PathDelta(primary), own, rank);
            return n;
        }
        static int RunDeltas(GameObject o, QebMechTech[] list, QebMechTech[] shadow, int rank)
        {
            if (list == null) return 0; int n = 0;
            for (int i = 0; i < list.Length; i++)
            {
                var t = list[i]; bool hidden = false;
                if (shadow != null) for (int j = 0; j < shadow.Length && !hidden; j++) hidden = shadow[j].Slot == t.Slot;
                if (hidden) continue;
                var c = Begin(o, t, null, rank, 1, QebMechPhase.Passive, QebMechFamily.Passive);
                try { if (Passive(c) > 0) n++; }
                catch (Exception e) { Faults++; MetricsManager.LogWarning("QEB path delta " + t.Id + " failed: " + e.Message); }
                finally { End(c); }
            }
            return n;
        }
        static void PathDeltaHook(GameObject o) { ApplyPathDeltas(o); }
        // Static transient tables (C-LEDGER, marks, pool). Runs when the game instance changes (load / new game).
        public static void ResetTransient()
        {
            marks.Clear(); spawnCache.Clear(); ledgers.Clear();
            depth = 0; QebBoon.Clear(); for (int i = 0; i < pool.Length; i++) if (pool[i] != null) { pool[i].InUse = false; pool[i].Reset(); }
            echoArmed.Clear();
        }

        // ---------------- context pool ----------------
        static readonly QebMechContext[] pool = new QebMechContext[MaxDepth + 2];
        public static QebMechContext Begin(GameObject actor, QebMechTech tech, BaseMutation organ, int stage, int rank, QebMechPhase phase, QebMechFamily family)
        {
            QebMechContext c = null;
            for (int i = 0; i < pool.Length; i++) { var p = pool[i] ?? (pool[i] = new QebMechContext()); if (!p.InUse) { c = p; break; } }
            if (c == null) c = new QebMechContext();   // overflow: never shared, never pooled
            c.Reset(); c.InUse = true;
            c.Actor = actor; c.Tech = tech; c.Organ = organ; c.Stage = Math.Max(0, Math.Min(5, stage)); c.Rank = Math.Max(1, rank); c.Phase = phase; c.Family = family;
            if (tech != null) { c.Policy = QebWorld.NpcPolicy(actor, tech.Policy); c.Terrain = tech.Terrain; }   // v0.6.3: a wild NPC caster is never Indiscriminate
            c.Origin = actor == null ? null : actor.CurrentCell; c.Zone = c.Origin == null ? null : c.Origin.ParentZone;
            if (tech != null && actor != null) QebBoon.Arm(c);
            return c;
        }
        public static void End(QebMechContext c) { if (c != null) { QebBoon.Disarm(c); c.Reset(); c.InUse = false; } }

        // ---------------- refusal, geometry, gathering (cast AND preview share these) ----------------
        static GameObject CreatureOn(GameObject actor, Cell cell)
        {
            foreach (var o in ApexCombat.Creatures(cell, actor)) if (ApexCombat.Seen(actor, o)) return o;
            return null;
        }
        // M7 (run mech-a3): a law profile marked Grounded ("..., grounded" in its description) never reaches airborne
        // creatures. The kernel applies that to Domain and ultimate packets (LawCombat.Eligible); library signature
        // and support rows now apply the same rule to hostile targets, in the refusal (preview) and in Gather (cast).
        static bool GroundedLaw(QebMechContext c) { var lo = c.Organ as QebLawOrgan; var p = lo == null ? null : lo.Profile; return p != null && p.Grounded; }
        // (run mech-a7: the row's Protective policy alone decides; "purely beneficial resolver" also caught the kernel
        // `echo` atom of a damaging signature.)
        static bool Helping(QebMechContext c) { return c.Tech != null && c.Tech.Geometry == QebMechGeo.Target && !PointAim(c.Tech) && c.Policy == QebPolicy.Protective; }
        // M7 (run mech-a6): a Target row whose resolver puts something on the ground or carries the caster there (spawn,
        // liquid, leap, hive.lattice, kirin.consecrate: "a bare cell within 6", "an empty cell within 4", "a visible empty
        // cell within 3", "hang a jewel on a cell"), or that names a burst radius, also takes an open cell with nobody on
        // it. Their handlers already work from the cursor; before, the picker answered "choose a creature." on every
        // empty cell, so these rows could only be aimed at a creature.
        static bool PointAim(QebMechTech t)
        {
            if (t == null || t.Geometry != QebMechGeo.Target || t.Atoms.Length == 0) return false;
            string id = t.Atoms[0].Id; return id == "spawn" || id == "liquid" || id == "leap" || id == "hive.lattice" || id == "kirin.consecrate" || t.BurstRow;
        }
        // M7 (run mech-a6): "hostiles and neutrals within 1 (2 from stage 4)" on a Target row (`burst_radius`, `radius`,
        // `consecrated_radius`): the disc around the chosen cell is part of the shape and is gathered like any area.
        // Before, the radius was parsed and ignored: only the creature on the chosen cell was reached.
        static int Burst(QebMechContext c)
        {
            var t = c.Tech; if (t == null || !t.BurstRow) return 0; var p = t.Params;
            return Math.Max(0, Math.Min(4, p.At("burst_radius", c.Stage, p.At("radius", c.Stage, p.At("consecrated_radius", c.Stage, 0)))));
        }
        // M7 (run mech-a6): a Target row that names a count ("1-3 allies", "up to 2-5 visible hostiles": `targets`, or
        // `allies` on a helping row) reaches the chosen creature plus the nearest others of the same side in range and
        // clear line; they are part of the shape (role Second), so the preview shows exactly who is reached. Before,
        // only the chosen creature was. Rows with their own gathering rule (relocate, point and burst rows) keep it.
        static int CompanyCount(QebMechContext c)
        {
            var t = c.Tech; if (t == null || t.Geometry != QebMechGeo.Target || t.Atoms.Length == 0 || t.Atoms[0].Id == "relocate" || PointAim(t)) return 1;
            var p = t.Params; return Math.Max(1, Math.Min(8, p.At("targets", c.Stage, Helping(c) ? p.At("allies", c.Stage, 1) : 1)));
        }
        static void AddCompany(QebMechContext c, ApexShape s, Cell cursor)
        {
            int want = CompanyCount(c) - 1; var o = c.Origin; if (want <= 0 || c.Actor == null || o == null || cursor == null) return;
            var z = o.ParentZone; int reach = Math.Max(1, c.Range); bool helping = Helping(c);
            for (int k = 0; k < want; k++)
            {
                Cell best = null; int bd = int.MaxValue;   // nearest to the chosen cell; ties in reading order (deterministic)
                for (int dy = -reach; dy <= reach; dy++)
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        var cell = ApexGeo.At(z, o.X + dx, o.Y + dy); if (cell == null || cell == cursor || cell == o || s.Contains(cell)) continue;
                        int d = ApexGeo.Dist(cursor, cell); if (d >= bd) continue;
                        var f = CreatureOn(c.Actor, cell); if (f == null || !ApexGeo.Clear(o, cell)) continue;
                        if (helping ? !QebWorld.Ally(c.Actor, f) : !QebWorld.Hostile(c.Actor, f) || !QebWorld.Affects(c.Actor, f, c.Policy)) continue;
                        bd = d; best = cell;
                    }
                if (best == null) return;
                s.Add(best, ApexShape.Second);
            }
        }
        public static bool Beneficial(QebMechTech t) { var i = t == null || t.Atoms.Length == 0 ? null : t.Atoms[0].Info; return i != null && i.Has(QebMechFlags.Beneficial) && !i.Has(QebMechFlags.Harmful); }
        // Refusal text for an aim, or null. Pure (reads the world only).
        public static string Refusal(QebMechContext c, Cell cursor)
        {
            var t = c.Tech; var o = c.Origin;
            if (t == null || o == null) return "you cannot act here.";
            if (cursor == null || cursor.ParentZone != o.ParentZone) return "choose a point in this zone.";
            var res = t.Atoms[0].Info;
            if (res == null) return "this working has not awakened yet (" + t.Atoms[0].Id + ").";
            int range = c.Range;
            if (!t.SelfCentred)
            {
                if (ApexGeo.Dist(o, cursor) > Math.Max(1, range)) return "choose a point within " + Math.Max(1, range) + ".";
                if (cursor != o && !ApexGeo.Clear(o, cursor) && t.Geometry != QebMechGeo.ZoneVisible) return "choose a point in clear line.";
                switch (t.Geometry)
                {
                    case QebMechGeo.Target:
                        {
                            // M7 (run mech-a4): a helping row (Protective policy) takes an
                            // ally or the caster's own cell, as its handlers already expect ("choose an ally (or yourself)");
                            // before, the picker accepted a hostile (refused or wasted at cast) and refused the caster.
                            bool helping = Helping(c);
                            var on = helping && cursor == o ? c.Actor : CreatureOn(c.Actor, cursor);
                            if (on == null && PointAim(t)) { if (cursor.IsSolid()) return "choose an open cell."; break; }
                            if (on == null) return helping ? "choose an ally (or yourself)." : "choose a creature.";
                            if (helping && !QebWorld.Ally(c.Actor, on)) return "choose an ally (or yourself).";
                            if (on.IsFlying && !QebWorld.Ally(c.Actor, on) && GroundedLaw(c)) return "this grounded law cannot reach an airborne creature.";
                        }
                        break;
                    case QebMechGeo.Pair:
                        {
                            // M4-followups: a Pair whose resolver places things (Spawns: portal gates) takes two OPEN cells;
                            // any other Pair keeps the creature rule for its first point. The first point may be held to
                            // `first_range` (near gate / mouth); the second to the row range (far gate / exit: `range`).
                            bool cells = res.Has(QebMechFlags.Spawns);
                            if (cells) { if (cursor.IsSolid()) return "choose an open cell."; }
                            else if (CreatureOn(c.Actor, cursor) == null) return "choose a creature.";
                            if (c.Second != null)
                            {
                                int first = FirstRange(c);
                                if (ApexGeo.Dist(o, cursor) > first) return "choose the first point within " + first + ".";
                                if (c.Second == cursor || c.Second.ParentZone != o.ParentZone || ApexGeo.Dist(o, c.Second) > Math.Max(1, range)) return "choose two different points within " + Math.Max(1, range) + ".";
                                if (cells && c.Second.IsSolid()) return "choose an open cell for the second point.";
                                if (c.Second != o && !ApexGeo.Clear(o, c.Second)) return "choose a second point in clear line.";
                            }
                        }
                        break;
                    case QebMechGeo.Ally:
                        { var a = cursor == o ? c.Actor : CreatureOn(c.Actor, cursor); if (a == null || !QebWorld.Ally(c.Actor, a)) return "choose an ally (or yourself)."; }
                        break;
                    case QebMechGeo.Cell: if (cursor.IsSolid()) return "choose an open cell."; break;
                    case QebMechGeo.Line: case QebMechGeo.Cone: if (cursor == o) return "choose a direction."; break;
                }
            }
            for (int i = 0; i < t.Atoms.Length; i++)
            {
                var info = t.Atoms[i].Info; if (info == null || info.Check == null) continue;
                string why;
                try { why = info.Check(c, t.Atoms[i], cursor); }
                catch (Exception e) { Faults++; MetricsManager.LogWarning("QEB mechanic " + t.Atoms[i].Id + " check failed: " + e.Message); return "the technique cannot be shaped here."; }
                if (why != null) return why;
            }
            return null;
        }
        // Pair geometry: reach of the first point (`first_range`, clamped to the row range; the row range when absent).
        public static int FirstRange(QebMechContext c)
        {
            int max = Math.Max(1, c.Range); if (c.Tech == null) return max;
            int fr = c.Tech.Params.At("first_range", c.Stage, -1);
            return fr > 0 ? Math.Min(fr, max) : max;
        }
        // The resolution shape: the resolver's own builder when it registered one, else the section 1.5 default.
        public static ApexShape BuildShape(QebMechContext c, Cell cursor)
        {
            var info = c.Tech.Atoms[0].Info;
            if (info != null && info.Shape != null)
            {
                try { return info.Shape(c, cursor); }
                catch (Exception e) { Faults++; MetricsManager.LogWarning("QEB mechanic " + c.Tech.Atoms[0].Id + " shape failed: " + e.Message); }
            }
            return DefaultShape(c, cursor);
        }
        public static ApexShape DefaultShape(QebMechContext c, Cell cursor)
        {
            var t = c.Tech; var o = c.Origin; var z = o.ParentZone; int r = c.Radius, range = c.Range;
            if (cursor == null) cursor = o;
            ApexShape s;
            switch (t.Geometry)
            {
                case QebMechGeo.Self:
                    s = new ApexShape(z, QebDomain.DiscArea(r) + 4);
                    if (r > 0) ApexGeo.Disk(s, o, r, ApexShape.Main); else s.Add(o, ApexShape.Main);
                    break;
                case QebMechGeo.Target: case QebMechGeo.Ally: case QebMechGeo.Cell:
                    {
                        int burst = t.Geometry == QebMechGeo.Target ? Burst(c) : 0;
                        s = new ApexShape(z, burst > 0 ? QebDomain.DiscArea(burst) + 4 : 8); s.Add(cursor, ApexShape.Main);
                        if (burst > 0) ApexGeo.Disk(s, cursor, burst, ApexShape.Second);
                        else if (t.Geometry == QebMechGeo.Target) AddCompany(c, s, cursor);
                    }
                    break;
                case QebMechGeo.Pair:
                    s = new ApexShape(z, 4); s.Add(cursor, ApexShape.Main); if (c.Second != null && c.Second != cursor) s.Add(c.Second, ApexShape.Main); break;
                case QebMechGeo.Line:
                    s = new ApexShape(z, 4 + 2 * range); if (cursor != o) ApexGeo.Ray(s, o, ApexGeo.Angle(o, cursor), Math.Max(1, range), ApexShape.Main); break;
                case QebMechGeo.Cone:
                    s = new ApexShape(z, 8 + 4 * range * range); if (cursor != o) ApexGeo.Cone(s, o, cursor, Math.Max(1, range), t.Angle, ApexShape.Main); break;
                case QebMechGeo.Disc:
                    { var center = t.SelfCentred ? o : cursor; s = new ApexShape(z, QebDomain.DiscArea(Math.Max(1, r)) + 4); ApexGeo.Disk(s, center, Math.Max(1, r), ApexShape.Main); }
                    break;
                case QebMechGeo.Ring:
                    { var center = t.SelfCentred ? o : cursor; s = new ApexShape(z, QebDomain.DiscArea(Math.Max(1, r)) + 4); Ring(s, center, Math.Max(1, r), Math.Max(1, t.Params.At("width", c.Stage, 1))); }
                    break;
                case QebMechGeo.Star:
                    s = new ApexShape(z, 8 * Math.Max(1, r) + 4);
                    for (int k = 0; k < 8; k++) ApexGeo.Ray(s, o, k * Math.PI / 4, Math.Max(1, r), ApexShape.Main);
                    break;
                case QebMechGeo.Adj:
                    s = new ApexShape(z, 9);
                    foreach (var a in o.GetLocalAdjacentCells()) if (a != null) s.Add(a, ApexShape.Main);
                    break;
                case QebMechGeo.SpawnCells:
                    {
                        var center = t.SelfCentred ? o : cursor; int rr = Math.Max(1, r);
                        s = new ApexShape(z, QebDomain.DiscArea(rr) + 4);
                        for (int dy = -rr; dy <= rr; dy++)
                            for (int dx = -rr; dx <= rr; dx++)
                            {
                                if (!QebDomain.InDisc(dx, dy, rr)) continue;
                                var cell = ApexGeo.At(z, center.X + dx, center.Y + dy); if (cell == null || cell == o) continue;
                                if (!cell.IsSolid() && cell.IsEmptyFor(c.Actor) && ApexGeo.Clear(center, cell)) s.Add(cell, ApexShape.Main);
                                else s.Reject(cell, cell.IsSolid() ? ApexShape.RejSolid : ApexShape.RejSight);
                            }
                    }
                    break;
                case QebMechGeo.ZoneVisible:
                    {
                        s = new ApexShape(z, 400); bool player = c.Actor != null && c.Actor.IsPlayer(); int lim = Math.Max(1, range);
                        for (int y = 0; y < z.Height && s.Cells.Count < 400; y++)
                            for (int x = 0; x < z.Width && s.Cells.Count < 400; x++)
                            {
                                var cell = z.GetCell(x, y); if (cell == null || ApexGeo.Dist(o, cell) > lim) continue;
                                if (player ? cell.IsVisible() : ApexGeo.Clear(o, cell)) s.Add(cell, ApexShape.Main);
                            }
                    }
                    break;
                default: s = new ApexShape(z, 4); s.Add(cursor, ApexShape.Main); break;
            }
            return s;
        }
        static void Ring(ApexShape s, Cell center, int r, int w)
        {
            if (center == null) return;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (!QebDomain.InDisc(dx, dy, r) || QebDomain.InDisc(dx, dy, r - w)) continue;
                    var c = ApexGeo.At(s.Zone, center.X + dx, center.Y + dy); if (c == null) continue;
                    if (ApexGeo.Clear(center, c)) s.Add(c, ApexShape.Main);
                    else s.Reject(c, c.IsSolid() ? ApexShape.RejSolid : ApexShape.RejSight);
                }
        }
        // Foes (harmful, by policy) and Friends (allies + caster, beneficial inversion rule, section 1.6) from the shape.
        public static void Gather(QebMechContext c)
        {
            c.Foes.Clear(); c.Friends.Clear(); c.Struck.Clear(); c.Target = null;
            var s = c.Shape; var actor = c.Actor; if (s == null || actor == null) return;
            var t = c.Tech; int cap = c.Cap;
            bool single = (t.Geometry == QebMechGeo.Target && !t.BurstRow) || t.Geometry == QebMechGeo.Ally || t.Geometry == QebMechGeo.Cell || t.Geometry == QebMechGeo.Pair;
            if (single)
            {
                cap = Math.Max(cap, CompanyCount(c));
                for (int i = 0; i < s.Cells.Count; i++)
                {
                    var cell = s.Cells[i];
                    var o = cell == c.Origin && (t.Geometry == QebMechGeo.Ally || Helping(c)) ? actor : CreatureOn(actor, cell); if (o == null) continue;
                    if (c.Target == null && cell == c.Cursor) c.Target = o;
                    if (o != actor && c.Policy != QebPolicy.Protective && QebWorld.Affects(actor, o, c.Policy) && c.Foes.Count < cap && !(o.IsFlying && GroundedLaw(c))) c.Foes.Add(o);
                    if (QebWorld.Ally(actor, o) && c.Friends.Count < cap) c.Friends.Add(o);
                }
                return;
            }
            if (c.Policy != QebPolicy.Protective) ApexCombat.AffectedInto(actor, s, cap, c.Policy, c.Foes);
            if (c.Foes.Count > 0 && GroundedLaw(c)) for (int i = c.Foes.Count - 1; i >= 0; i--) if (c.Foes[i].IsFlying) c.Foes.RemoveAt(i);
            if (t.Geometry == QebMechGeo.Self || s.Contains(c.Origin)) c.Friends.Add(actor);
            for (int i = 0; i < s.Cells.Count && c.Friends.Count < cap + 1; i++)
            {
                var cell = s.Cells[i]; if (cell == c.Origin || !s.Sees(cell)) continue;
                var objs = cell.Objects;
                for (int j = 0, n = objs.Count; j < n; j++) { var o = objs[j]; if (o != actor && o.Brain != null && ApexCombat.Ally(actor, o) && !c.Friends.Contains(o)) c.Friends.Add(o); }
            }
        }
        static void Prune(List<GameObject> l, GameObject actor)
        {
            for (int i = l.Count - 1; i >= 0; i--) { var o = l[i]; if (o == null || (o != actor && !ApexCombat.Alive(o))) l.RemoveAt(i); }
        }
        static int Refuse(QebMechContext c, string why) { c.Reason = c.Reason ?? why; Refused++; return -1; }

        // ---------------- pipeline (K-5) ----------------
        static int depth;
        public static int Depth { get { return depth; } }
        // Aim, build, gather and resolve one cast. < 0 = refused (nothing may be spent by the caller).
        public static int Cast(QebMechContext c, Cell cursor)
        {
            if (c == null || c.Tech == null || c.Actor == null) return -1;
            if (c.Origin == null) return Refuse(c, "you are nowhere.");
            if (cursor == null) cursor = c.Origin;
            c.Cursor = cursor;
            var why = Refusal(c, cursor); if (why != null) return Refuse(c, why);
            c.Shape = BuildShape(c, cursor);
            Gather(c);
            int r = Resolve(c);
            if (r >= 0 && c.Phase == QebMechPhase.Cast) QebBoon.Commit(c);   // M7f: reserves are paid only by a cast that committed
            return r;
        }
        // A passive row (QebMechPhase.Passive): resolved on the owner alone (Friends = owner, no foes, no shape).
        public static int Passive(QebMechContext c)
        {
            if (c == null || c.Actor == null || c.Tech == null) return -1;
            c.Phase = QebMechPhase.Passive; c.Foes.Clear(); c.Friends.Clear(); c.Struck.Clear(); c.Friends.Add(c.Actor); c.Target = c.Actor; c.Cursor = c.Origin;
            return Resolve(c);
        }
        // The atoms a phase leaves out (the resolution and the ability text ask the same question).
        internal static bool Skips(QebMechContext c, QebMechAtom a, QebMechInfo info)
        {
            if (c.Phase == QebMechPhase.DomainBeat || c.Phase == QebMechPhase.UltimateFront)
            {
                if (info.Has(QebMechFlags.Damage)) return true;   // the law kernel already dealt this beat's damage
                if (c.Later && HelpsOnce(a, info)) return true;
                if (c.Phase == QebMechPhase.UltimateFront && c.Facts == null && c.Beat < 2 && a.Params.Flag("last_front")) return true;
                if (c.Skip != null && c.Skip.Contains(a.Id == "law.absorb" ? "absorb" : a.Id)) return true;   // law verb: the kernel resolved it
            }
            return info.Has(QebMechFlags.Passive) && c.Phase != QebMechPhase.Passive && a.Index > 0;
        }
        // An ultimate falls in three fronts. What strikes acts on whoever each front struck; what helps comes once, with the first front.
        // Of the row: "once" for a part that both helps and harms, "each_front" for help that is stated for each beat, "last_front".
        static bool HelpsOnce(QebMechAtom a, QebMechInfo info)
        {
            if (a.Params.Flag("once")) return true;
            return info.Has(QebMechFlags.Beneficial) && !info.Has(QebMechFlags.Harmful) && !info.Has(QebMechFlags.Spawns) && a.Id != "devour" && a.Id != "law.absorb" && !a.Params.Flag("each_front") && !a.Params.Flag("last_front");
        }
        // Resolver then riders on the shared hit set, budget and policy. Returns the resolver's result (< 0 refused).
        public static int Resolve(QebMechContext c)
        {
            if (c == null || c.Tech == null || c.Tech.Atoms.Length == 0 || !QebWorld.Valid(c.Actor)) return -1;
            if (depth >= MaxDepth) return Refuse(c, "the working folds back on itself.");
            c.Tech.InheritDamage();
            depth++;
            var scope = QebScale.Enter(c.Stage, c.Rank);
            try
            {
                var atoms = c.Tech.Atoms; int riders = 0; bool lawPhase = c.Phase == QebMechPhase.DomainBeat || c.Phase == QebMechPhase.UltimateFront;
                for (int i = 0; i < atoms.Length; i++)
                {
                    var a = atoms[i]; var info = a.Info;
                    if (info == null)
                    {
                        Missing++;
                        if (i == 0 && c.Phase == QebMechPhase.Cast) return Refuse(c, "this working has not awakened yet (" + a.Id + ").");
                        continue;
                    }
                    if (Skips(c, a, info)) continue;
                    Prune(c.Foes, c.Actor); Prune(c.Friends, c.Actor); Prune(c.Struck, c.Actor);
                    c.Atom = a; c.AtomIndex = i;
                    int r;
                    if (c.Phase == QebMechPhase.Cast) QebCast.Effect();   // a handler may change the world anywhere
                    try { r = info.Handler(c, a); }
                    catch (Exception e)
                    {
                        Faults++; MetricsManager.LogWarning("QEB mechanic " + a.Id + " (" + c.Tech.Id + ") failed: " + e);
                        if (i == 0 && !lawPhase)
                        {
                            if (c.Phase != QebMechPhase.Cast) return Refuse(c, "the working falters.");
                            c.Message = c.Tech.Name + ": the working breaks off."; c.Resolved = 0; return 0;   // it may have had effects: a committed cast (see QebCast)
                        }
                        r = 0;
                    }
                    // In a law phase the cast is already committed: a refusing first atom affects nobody, riders still run.
                    if (i == 0 && r < 0 && lawPhase) { r = 0; c.Reason = null; }
                    if (i == 0) { if (r < 0) { Refused++; if (c.Reason == null) c.Reason = "nothing answers the working."; return -1; } c.Resolved = r; }
                    else if (r > 0) riders += r;
                    // World integrity: riders stop once the caster is gone or has been moved out of the zone.
                    if (!ApexCombat.Alive(c.Actor) || c.Actor.CurrentCell == null || c.Actor.CurrentCell.ParentZone != c.Zone) break;
                }
                c.Affected = c.Resolved + riders;
                return c.Resolved;
            }
            finally { c.Atom = null; QebScale.Exit(scope); depth--; }
        }

        // K-5 law dispatch: the mechanic atoms of a law Domain/ultimate row on the law kernel's struck set for one beat
        // or front. Damage atoms and the profile's own law verbs (skip) are not repeated; the beat budget is shared
        // (copied in and back out). Friends = caster + allied creatures of the census inside the shape (all of them, v1.2.1).
        // Allocation-free (pooled context). Returns the number of creatures/cells the riders affected.
        // helped (v1.3.0): who is helped, when the caller knows it better than the census; it stands instead of caster and census. dealt: by this front.
        public static int LawRiders(GameObject actor, BaseMutation organ, QebMechTech tech, int stage, int rank, QebMechPhase phase, ApexShape shape, Cell anchor,
            List<GameObject> hits, List<GameObject> census, HashSet<string> skip, int beat, ref QebBudget budget, List<GameObject> helped = null, int dealt = 0, int before = 0, Dictionary<GameObject, int> given = null, HashSet<GameObject> saved = null)
        {
            if (tech == null || actor == null || !ApexCombat.Alive(actor)) return 0;
            var c = Begin(actor, tech, organ, stage, rank, phase, phase == QebMechPhase.UltimateFront ? QebMechFamily.Ultimate : QebMechFamily.Domain);
            try
            {
                c.Shape = shape; c.Cursor = anchor ?? c.Origin; c.Beat = beat; c.Skip = skip; c.Budget = budget;
                c.Later = phase == QebMechPhase.UltimateFront && beat > 0; c.FrontDealt = dealt; c.DealtBefore = before; c.Given = given; c.Saved = saved; if (phase == QebMechPhase.UltimateFront && hits != null) { c.Budget.Pushes += hits.Count; c.Budget.Relocations += hits.Count; QebDomain.Room(ref c.Budget, hits.Count); }   // "every" foe is moved, not the first six
                if (phase == QebMechPhase.UltimateFront && beat == 0 && helped != null) c.Budget.Effects += 6 * helped.Count;   // walls and springs of the same front must not use up the help
                if (hits != null) for (int i = 0; i < hits.Count; i++) if (!ApexCombat.Alive(hits[i])) c.FrontKills++;
                if (hits != null) for (int i = 0; i < hits.Count; i++) { var h = hits[i]; if (h != null && h != actor && ApexCombat.Alive(h)) { c.Struck.Add(h); c.Foes.Add(h); } }
                if (helped != null) { for (int i = 0; i < helped.Count; i++) c.Friends.Add(helped[i]); }
                else c.Friends.Add(actor);
                if (census != null && helped == null)
                    for (int i = 0; i < census.Count; i++)
                    {
                        var o = census[i];
                        if (o != null && o != actor && o.Brain != null && ApexCombat.Alive(o) && ApexCombat.Ally(actor, o) && (shape == null || shape.Contains(o.CurrentCell))) c.Friends.Add(o);
                    }
                Resolve(c);
                budget = c.Budget;
                return Math.Max(0, c.Affected);
            }
            catch (Exception e) { Faults++; MetricsManager.LogWarning("QEB law riders " + tech.Id + " failed: " + e.Message); return 0; }
            finally { End(c); }
        }

        // ---------------- AoE preview (K3 picker, section 1.5 classes) ----------------
        public static QebAreaRequest Preview(QebMechContext c)
        {
            var t = c.Tech; var info = t.Atoms[0].Info; bool friendly = Beneficial(t);
            int range = t.SelfCentred ? 0 : Math.Max(1, c.Range);
            var q = new QebAreaRequest
            {
                Actor = c.Actor, Label = t.Name, Range = range == 0 ? 1 : range, Visible = !t.SelfCentred && t.Geometry != QebMechGeo.ZoneVisible,
                Policy = friendly ? QebPolicy.Protective : c.Policy, Terrain = c.Terrain, Cap = c.Cap,
                Build = cur => BuildShape(c, cur), Check = cur => Refusal(c, cur)
            };
            string note = (info == null ? t.Atoms[0].Id : t.Atoms[0].Id) + (t.Atoms.Length > 1 ? " + " + (t.Atoms.Length - 1) + " rider" + (t.Atoms.Length > 2 ? "s" : "") : "");
            q.Roles(QebCellClass.Guaranteed, QebCellClass.Secondary, QebCellClass.Guaranteed, QebCellClass.Secondary, QebCellClass.Secondary)
             .Notes(note, "rider spill", "node", "crossing", "ground");
            return q;
        }
        // Player aim through QebAreaPicker (Escape/right click = null, free). Self-centred rows need no aim. A Pair row
        // picks two points: c.Cursor is not set here, c.Second receives the second point. Non-players get the origin
        // for self-centred rows and null otherwise (callers pass an explicit aim).
        public static Cell Aim(QebMechContext c)
        {
            if (c == null || c.Actor == null || c.Origin == null) return null;
            var t = c.Tech;
            if (t.SelfCentred && t.Geometry != QebMechGeo.Disc && t.Geometry != QebMechGeo.Ring) return c.Origin;
            if (!c.Actor.IsPlayer()) return t.SelfCentred ? c.Origin : null;
            if (t.SelfCentred) { var self = QebAreaPicker.Pick(Preview(c)); return self == null ? null : c.Origin; }
            c.Second = null;
            var q0 = Preview(c);
            if (t.Geometry == QebMechGeo.Pair)
            {
                int fr = FirstRange(c);   // M4-followups: the first point (near gate / mouth) has its own reach
                if (fr < q0.Range) { q0.Range = fr; q0.Check = cur => cur != null && c.Origin != null && ApexGeo.Dist(c.Origin, cur) > fr ? "choose the first point within " + fr + "." : Refusal(c, cur); }
            }
            var first = QebAreaPicker.Pick(q0); if (first == null) return null;
            if (t.Geometry != QebMechGeo.Pair) return first;
            var q = Preview(c); q.Label = t.Name + ": choose the second point";
            q.Build = cur => { c.Second = cur; try { return BuildShape(c, first); } finally { c.Second = null; } };
            q.Check = cur => { c.Second = cur; try { return Refusal(c, first); } finally { c.Second = null; } };
            var second = QebAreaPicker.Pick(q); if (second == null) return null;
            c.Second = second; return first;
        }
        public static string Describe(QebMechTech t, int stage, int e = 0)
        {
            if (t == null) return "";
            int s = Math.Max(0, stage), rank = e; var sb = new System.Text.StringBuilder(160);
            sb.Append(string.IsNullOrEmpty(t.Effect) ? t.Name : QebAbilityText.Effect(t, s, e));
            if (QebAbilityText.Templated(t)) QebAbilityText.Basis(t, ref s, ref rank);
            string off = QebBoon.Inactive(t); if (off != null) sb.Append(' ').Append(off);   // M7f: never promise a boon this version does not apply
            sb.Append(" [").Append(t.Mechanic).Append("; ").Append(t.GeometryName == "" ? "self" : t.GeometryName);
            if (!t.SelfCentred) sb.Append(", reach ").Append(t.Range(s));
            if (t.Radius(s) > 0) sb.Append(", radius ").Append(t.Radius(s));
            sb.Append(", ").Append(QebDomain.PolicyName(t.Policy)); if (t.Terrain > 0) sb.Append(", terrain tier ").Append(t.Terrain);
            sb.Append("]");
            for (int i = 0; i < t.Atoms.Length; i++) if (!Implemented(t.Atoms[i].Id)) { sb.Append(" (").Append(t.Atoms[i].Id).Append(" not yet awakened)"); break; }
            if (!t.Passive) sb.Append(" Energy ").Append(t.Energy).Append(", cooldown ").Append(QebAbilityText.Cooldown(t, s, rank)).Append('.');
            return sb.ToString();
        }

        // ---------------- C-WINDOW lockouts (serialized int properties, absolute turn stamps) ----------------
        static readonly Dictionary<string, string> lockKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        static string LockKey(string key) { string k; if (!lockKeys.TryGetValue(key, out k)) lockKeys[key] = k = "qeb.mech.lock." + key; return k; }
        static int Stamp(long turn) { return (int)Math.Max(int.MinValue + 1, Math.Min(int.MaxValue, turn)); }
        public static void Lock(GameObject o, string key, int turns) { if (o != null && key != null && turns > 0) o.SetIntProperty(LockKey(key), Stamp(XRLCore.CurrentTurn + turns)); }
        public static void Unlock(GameObject o, string key) { if (o != null && key != null) o.RemoveIntProperty(LockKey(key)); }
        public static int LockLeft(GameObject o, string key)
        {
            if (o == null || key == null) return 0; int v = o.GetIntProperty(LockKey(key), 0); if (v == 0) return 0;
            long left = v - XRLCore.CurrentTurn; return left > 0 ? (int)Math.Min(int.MaxValue, left) : 0;
        }
        public static bool Locked(GameObject o, string key) { return LockLeft(o, key) > 0; }

        // ---------------- C-COUNTER rows (serialized int properties, capped) ----------------
        static readonly Dictionary<string, int> caps = new Dictionary<string, int>(StringComparer.Ordinal)
        { { "Pearl", 10 }, { "Hoard", 50 }, { "Years", 10 }, { "Auspice", 5 }, { "Portent", 5 }, { "Brood", 12 }, { "Edge", 5 }, { "Charge", 6 }, { "StormCharge", 10 }, { "Drops", 9 }, { "Moments", 3 }, { "Fed", 5 } };
        static readonly Dictionary<string, string> rowLineage = new Dictionary<string, string>(StringComparer.Ordinal)
        { { "Pearl", "draconic" }, { "Hoard", "draconic" }, { "Years", "draconic" }, { "StormCharge", "draconic" }, { "Auspice", "kirin" }, { "Portent", "kirin" }, { "Edge", "kirin" }, { "Charge", "kirin" }, { "Brood", "hivemind" }, { "Drops", "time" }, { "Moments", "time" }, { "Fed", "ghost" } };
        static readonly Dictionary<string, string> rowKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        static string RowKey(string row) { string k; if (!rowKeys.TryGetValue(row, out k)) rowKeys[row] = k = "qeb.mech." + row; return k; }
        public static int CounterCap(string row) { int c; return row != null && caps.TryGetValue(row, out c) ? c : 10; }
        public static int CounterGet(GameObject o, string row) { return o == null || row == null ? 0 : Math.Max(0, Math.Min(CounterCap(row), o.GetIntProperty(RowKey(row), 0))); }
        public static int CounterAdd(GameObject o, string row, int n)
        {
            if (o == null || row == null) return 0;
            int v = Math.Max(0, Math.Min(CounterCap(row), CounterGet(o, row) + n));
            if (v == 0) o.RemoveIntProperty(RowKey(row)); else o.SetIntProperty(RowKey(row), v);
            return v;
        }
        // M7e. A counter gain a row states per unit of what its resolver did ("<row>_gain" = "+1 per 3 fires",
        // "<row>_per_cell" = 2): explicit casts only. Returns the points gained.
        public static int GainPer(QebMechContext c, string row, int units)
        {
            if (units <= 0 || c == null || c.Tech == null || c.Phase != QebMechPhase.Cast) return 0;
            string low = row.ToLowerInvariant(), v = c.Tech.Params.Str(low + "_gain"); int amt = 0, per = 1;
            if (v == null) { amt = c.Tech.Params.At(low + "_per_cell", c.Stage, 0); }
            else
            {
                int i = 0; while (i < v.Length && (v[i] < '0' || v[i] > '9')) i++;
                while (i < v.Length && v[i] >= '0' && v[i] <= '9') amt = amt * 10 + (v[i++] - '0');
                int p = v.IndexOf(" per ", StringComparison.Ordinal);
                if (p >= 0) { p += 5; int q = 0; bool any = false; while (p < v.Length && v[p] >= '0' && v[p] <= '9') { q = q * 10 + (v[p++] - '0'); any = true; } if (any) per = Math.Max(1, q); }
            }
            int g = Math.Min(20, amt) * (units / per); if (g > 0) CounterAdd(c.Actor, row, g);
            return g;
        }
        public static bool CounterSpend(GameObject o, string row, int n) { if (n <= 0) return true; if (CounterGet(o, row) < n) return false; CounterAdd(o, row, -n); return true; }

        // ---------------- C-SPAWN owner ID list (serialized string property; references resolved lazily) ----------------
        public const string SpawnProperty = "qeb.mech.spawns";
        public const int SpawnCap = 24;
        static readonly QebPerCreature<List<GameObject>> spawnCache = new QebPerCreature<List<GameObject>>();
        static List<GameObject> SpawnList(GameObject owner)
        {
            List<GameObject> l;
            if (spawnCache.Try(owner, out l)) return l;
            l = spawnCache.Of(owner);
            Resolve(owner, SpawnProperty, l); return l;   // once per load (G-ZONE)
        }
        // Adds the objects named by a saved id list that are in the owner's zone and not listed yet.
        internal static void Resolve(GameObject owner, string property, List<GameObject> l)
        {
            string ids = owner.GetStringProperty(property); var z = owner.CurrentZone; if (string.IsNullOrEmpty(ids) || z == null) return;
            foreach (var id in ids.Split(',')) { if (id.Length == 0) continue; var o = z.FindObjectByID(id); if (o != null && QebWorld.Valid(o) && !l.Contains(o)) l.Add(o); }
        }
        static void SpawnWrite(GameObject owner, List<GameObject> l)
        {
            if (l.Count == 0) { owner.RemoveStringProperty(SpawnProperty); return; }
            var sb = new System.Text.StringBuilder(l.Count * 8);
            for (int i = 0; i < l.Count; i++) { if (i > 0) sb.Append(','); sb.Append(l[i].ID); }
            owner.SetStringProperty(SpawnProperty, sb.ToString());
        }
        public static bool SpawnAdd(GameObject owner, GameObject spawn)
        {
            if (owner == null || spawn == null) return false;
            var l = SpawnList(owner); PruneSpawns(owner, l);
            if (l.Contains(spawn)) return true; if (l.Count >= SpawnCap) return false;
            l.Add(spawn); SpawnWrite(owner, l); return true;
        }
        public static void SpawnRemove(GameObject owner, GameObject spawn) { if (owner == null) return; var l = SpawnList(owner); if (l.Remove(spawn)) SpawnWrite(owner, l); }
        public static void SpawnClear(GameObject owner) { if (owner == null) return; SpawnList(owner).Clear(); owner.RemoveStringProperty(SpawnProperty); }
        static bool PruneSpawns(GameObject owner, List<GameObject> l)
        {
            bool changed = false; var z = owner.CurrentZone;
            // v0.5.2 (H15): an entry dropped here ended without Expire (timer, death, another zone); announced once, without a cell.
            for (int i = l.Count - 1; i >= 0; i--) { var o = l[i]; if (!QebWorld.Valid(o) || o.CurrentZone != z || !QebSpawnFactory.IsOwn(owner, o)) { l.RemoveAt(i); changed = true; if (QebFxBus.Active) QebFxEmit.Spawn(false, owner, o, null, null, 0, null, true, null, true); } }
            // An owner thawed into its old instance keeps this list, but its entries may be other objects now: ask the saved ids before they are written over.
            if (changed) { Resolve(owner, SpawnProperty, l); l.RemoveAll(o => !QebSpawnFactory.IsOwn(owner, o)); }
            return changed;
        }
        // Live same-zone spawns into a caller list (cleared). Prunes dead or out-of-zone entries (C-SPAWN).
        public static int SpawnLive(GameObject owner, List<GameObject> into)
        {
            into.Clear(); if (owner == null) return 0;
            var l = SpawnList(owner); if (PruneSpawns(owner, l)) SpawnWrite(owner, l);
            into.AddRange(l); return into.Count;
        }

        // ---------------- C-LEDGER gates (transient, per actor, turn-stamped) ----------------
        sealed class Ledger { public readonly Dictionary<long, long> Stamps = new Dictionary<long, long>(64); }
        static readonly QebPerCreature<Ledger> ledgers = new QebPerCreature<Ledger>();
        static readonly List<long> expired = new List<long>(64);
        // True (and recorded) when (kind, target, extra) has no record younger than `turns` turns for this actor.
        // turns <= 1 = once per game turn. Bounded at 256 entries per actor (expired entries purged when full).
        public static bool Gate(GameObject actor, int kind, GameObject target, int turns, int extra = 0)
        {
            if (actor == null) return false;
            var l = ledgers.Of(actor).Stamps; long now = XRLCore.CurrentTurn, key = QebDomain.Key(kind, target, extra), at;
            int window = Math.Max(1, turns);
            if (l.TryGetValue(key, out at) && now - at < window) return false;
            if (l.Count >= 256 && !l.ContainsKey(key))
            {
                expired.Clear(); foreach (var kv in l) if (now - kv.Value >= 64) expired.Add(kv.Key);
                for (int i = 0; i < expired.Count; i++) l.Remove(expired[i]);
                if (l.Count >= 256) l.Clear();
            }
            l[key] = now; return true;
        }
        public static void ForgetLedger(GameObject actor) { Ledger l; if (actor != null && ledgers.Try(actor, out l)) l.Stamps.Clear(); }

        // ---------------- transient marks (the kernel `mark` verb outside a law organ; MaxMarks 3) ----------------
        static readonly Dictionary<long, int> marks = new Dictionary<long, int>(128);
        static readonly List<long> markScratch = new List<long>(32);
        static long MarkKey(GameObject a, GameObject t) { return ((long)a.BaseID << 32) | (uint)t.BaseID; }
        public static int MarkOf(GameObject actor, GameObject target) { int v; return actor != null && target != null && marks.TryGetValue(MarkKey(actor, target), out v) ? v : 0; }
        public static int MarkAdd(GameObject actor, GameObject target, int n)
        {
            if (actor == null || target == null || n <= 0) return 0;
            if (marks.Count >= 512) marks.Clear();
            long k = MarkKey(actor, target); int v = Math.Min(QebLawOrgan.MaxMarks, MarkOf(actor, target) + n); marks[k] = v; return v;
        }
        static void ForgetMarks(GameObject actor)
        {
            if (actor == null || marks.Count == 0) return; long hi = (long)actor.BaseID << 32; markScratch.Clear();
            foreach (var kv in marks) if ((kv.Key & unchecked((long)0xFFFFFFFF00000000L)) == hi) markScratch.Add(kv.Key);
            for (int i = 0; i < markScratch.Count; i++) marks.Remove(markScratch[i]);
        }

        // ---------------- echo window (kernel `echo` verb outside a law Domain) ----------------
        sealed class Echo { public int Amount; }
        static readonly QebPerCreature<Echo> echoArmed = new QebPerCreature<Echo>();
        static void EchoArm(GameObject owner, int amount) { echoArmed.Of(owner).Amount = amount; }
        static void ForgetEcho(GameObject owner) { Echo e; if (echoArmed.Try(owner, out e)) e.Amount = 0; }
        // Called by mechanic organs from TookDamageEvent: one family-3 counter packet while the window is open.
        public static bool EchoReact(GameObject owner, GameObject attacker)
        {
            Echo e; if (owner == null || attacker == null || attacker == owner || !echoArmed.Try(owner, out e) || e.Amount <= 0) return false;
            int amount = e.Amount; if (!Locked(owner, "echo")) { e.Amount = 0; return false; }
            if (QebWorld.InFamily(QebWorld.FamEcho) || !ApexCombat.Alive(attacker) || !QebWorld.Hostile(owner, attacker)) return false;
            e.Amount = 0; Unlock(owner, "echo");
            var b = QebBudget.Beat();
            return QebWorld.Strike(owner, attacker, "Physical", Math.Max(1, amount), 6, "the echo", QebPolicy.Discriminating, ref b, QebWorld.FamEcho) > 0;
        }

        // ---------------- weapon.rider entry (for the innate weapon owner; QebInnateWeapon wiring is a follow-up) ----------------
        // Runs a technique whose resolver is `weapon.rider` against one target hit by a natural weapon.
        public static int WeaponHit(GameObject actor, GameObject target, QebMechTech rider, BaseMutation organ)
        {
            if (rider == null || actor == null || target == null || !ApexCombat.Alive(target)) return 0;
            var c = Begin(actor, rider, organ, Math.Max(0, actor.GetIntProperty("QebRank")), organ == null ? 1 : Math.Max(1, QebMastery.Effective(organ)), QebMechPhase.Reaction, QebMechFamily.Starter);
            try
            {
                c.Target = target; c.Cursor = target.CurrentCell;
                if (QebWorld.Affects(actor, target, QebPolicy.Discriminating) && QebWorld.Hostile(actor, target)) c.Foes.Add(target);
                return Resolve(c);
            }
            finally { End(c); }
        }

        // =============================== built-in handlers ===============================
        static class BuiltIn
        {
            public static void Register()
            {
                // Kernel adapters (section 2): emitted as the existing verbs and services, never re-implemented.
                QebMechanics.Register("strike", Strike, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes);
                QebMechanics.Register("ward", Ward, QebMechFlags.Beneficial | QebMechFlags.Notes);
                QebMechanics.Register("mark", Mark, QebMechFlags.Harmful | QebMechFlags.Notes);
                QebMechanics.Register("push", Push, QebMechFlags.Harmful | QebMechFlags.Moves | QebMechFlags.Notes);
                QebMechanics.Register("pull", Pull, QebMechFlags.Harmful | QebMechFlags.Moves | QebMechFlags.Notes);
                QebMechanics.Register("seal", Seal, QebMechFlags.Harmful | QebMechFlags.Notes);
                QebMechanics.Register("echo", Echo, QebMechFlags.Beneficial | QebMechFlags.Notes);
                QebMechanics.Register("law.absorb", Absorb, QebMechFlags.Beneficial | QebMechFlags.Notes, null, QebSoulModule.GatherCheck);
                QebMechanics.Register("terrain", Terrain, QebMechFlags.Harmful | QebMechFlags.Terrain | QebMechFlags.Notes);
                QebMechanics.Register("thermal.aura", Service, QebMechFlags.Passive);
                QebMechanics.Register("thermal.suppress", Service, QebMechFlags.Passive);
                QebMechanics.Register("hover", Service, QebMechFlags.Passive);
                QebMechanics.Register("domain.circle", Service, QebMechFlags.Passive);
                QebMechanics.Register("anatomy", Service, QebMechFlags.Passive);
                QebMechanics.Register("evo-guard", Service, QebMechFlags.Passive);
                // Section 4.1 shared ids.
                QebMechanics.Register("statshift", StatShift, QebMechFlags.Beneficial | QebMechFlags.Harmful | QebMechFlags.Notes);
                QebMechanics.Register("light", Light, QebMechFlags.Beneficial | QebMechFlags.Notes);
                QebMechanics.Register("blind", Blind, QebMechFlags.Harmful | QebMechFlags.Notes);
                QebMechanics.Register("execute", Execute, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes);
                QebMechanics.Register("counter", Counter, QebMechFlags.Notes, null, CounterCheck);
                QebMechanics.Register("weapon.rider", WeaponRider, QebMechFlags.Harmful | QebMechFlags.Notes);
                // Lifecycle cleanup (section 1.4 classes owned by this file).
                AddHook(QebMechHookKind.Evolve, OnEvolve);
                AddHook(QebMechHookKind.ZoneChange, OnZone);
                AddHook(QebMechHookKind.Death, OnDeath);
                // M4-followups: <pathdelta> *_mechanic rows (burrow_mechanic) after every evolution and load.
                AddHook(QebMechHookKind.Evolve, PathDeltaHook);
                AddHook(QebMechHookKind.Load, PathDeltaHook);
            }
            static int Service(QebMechContext c, QebMechAtom a) { return 0; }   // passive/static: data read by its kernel service
            static int Cap(QebMechContext c, QebMechAtom a, string key) { return Math.Max(1, c.Int(a, key, c.Cap)); }

            static int Strike(QebMechContext c, QebMechAtom a)
            {
                string type = c.DamageType(a); string mode = c.Str(a, "mode", null);
                if (mode == "crush" || mode == "ignore_av") type = "Shear";
                int low = c.Int(a, "low", c.Int(a, "damage", 0)), high = c.Int(a, "high", low);
                if (high <= 0) { string ds = c.Str(a, "damage", null); if (ds != null && ds.IndexOf(',') > 0) QebMx.Range(c, a, "damage", 0, 0, out low, out high); }   // M7: "11,16|15,21|..." (range by stage)
                // M7 (run mech-a10): kirin.av-theft deals its own Acid per stack eaten and kirin.pyrefeed its own Heat
                // per fire pulled out; a strike rider without numbers behind them hit every hostile in the disc for a
                // default amount, stacks, fire or none.
                if (high <= 0 && c.AtomIndex > 0 && c.Phase == QebMechPhase.Cast && (c.Tech.Atoms[0].Id == "kirin.av-theft" || c.Tech.Atoms[0].Id == "kirin.pyrefeed")) return 0;
                if (high <= 0) { low = 2 + c.Stage; high = 5 + 2 * c.Stage; }
                int pen = c.Pen(c.Int(a, "pen", 4)), cap = Cap(c, a, "caps"), n = 0;
                if (c.Facts != null) return c.Note("damage", c.Span(low, high), "hits", Math.Min(cap, c.Cap), "pen", pen);
                for (int i = 0; i < c.Foes.Count && n < cap; i++) { var h = c.Foes[i]; if (!ApexCombat.Alive(h)) continue; if (c.Strike(h, type, c.Roll(low, high), pen) > 0) n++; }
                return n;
            }
            static int Ward(QebMechContext c, QebMechAtom a)
            {
                int pool = c.Int(a, "pool", c.Int(a, "ward", 0)); if (pool <= 0) pool = 4 + 2 * c.Stage;
                int each = c.Int(a, "per_rank", 0); pool = each > 0 ? pool + each * c.Rank : c.Scale(pool);      // "10 + 3 per effective rank" is a sum of its own
                string purse = c.Str(a, "purse", null); int held = purse == null || c.Facts != null ? 0 : Math.Max(0, QebMechanics.CounterGet(c.Actor, purse)); pool += held;   // "plus 1 per Hoard, all of it is spent" (below, when a ward stands)
                int turns = Math.Max(1, c.Int(a, "turns", 3)); string family = c.Str(a, "family", "All");
                if (c.Str(a, "mode", null) == "one-charge") turns = Math.Max(turns, 5);
                int cap = c.Tech.Geometry == QebMechGeo.Self && c.Radius == 0 ? 1 : Cap(c, a, "ward_targets"), n = 0;
                bool petition = c.Str(a, "mode", null) == "petition" && c.Phase == QebMechPhase.Cast; if (c.Facts != null && petition) return QebPour.Petition(c, a, cap);
                if (c.Facts != null) return c.Note("pool", pool, "turns", turns, "allies", cap - 1, "ally_pool", Math.Max(1, pool * Math.Max(1, c.Int(a, "ally_pct", 100)) / 100));
                if (c.Friends.Count == 0 && c.Phase != QebMechPhase.Reaction) c.Friends.Add(c.Actor);
                if (petition) return QebPour.Petition(c, a, cap);
                bool over = c.Phase == QebMechPhase.UltimateFront; var list = c.Friends; if (c.Str(a, "target", null) == "brood") { list = new List<GameObject>(16); QebHive.Drones(c.Actor, list, null, -1); }
                for (int i = 0; i < list.Count && n < cap; i++)
                {
                    var f = list[i]; if (!c.Charge(QebCharge.Effects)) break; int mine = f == c.Actor ? pool : Math.Max(1, pool * Math.Max(1, c.Int(a, "ally_pct", 100)) / 100);
                    if (over ? ApexCombat.WardOver(c.Actor, f, c.Label, family, mine, turns) : ApexCombat.Ward(c.Actor, f, c.Label, family, mine, turns)) n++;
                }
                if (held > 0 && n > 0) QebMechanics.CounterSpend(c.Actor, purse, held);
                return n;
            }
            static int Mark(QebMechContext c, QebMechAtom a)
            {
                int n = Math.Max(1, c.Int(a, "marks", 1)), done = 0; var law = c.Organ as QebLawOrgan; var list = c.Victims;
                if (c.Facts != null) return c.Note("marks", n);
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i]; if (h == c.Actor || !ApexCombat.Alive(h)) continue;
                    if (law == null || !law.MechMark(h, n)) MarkAdd(c.Actor, h, n);   // Primary laws keep no table
                    done++;
                }
                return done;
            }
            static int Push(QebMechContext c, QebMechAtom a) { return Shove(c, a, false); }
            static int Pull(QebMechContext c, QebMechAtom a) { return Shove(c, a, true); }
            static int Shove(QebMechContext c, QebMechAtom a, bool pull)
            {
                int dist = Math.Max(1, Math.Min(6, c.Int(a, "distance", c.Int(a, "cells", 1)))), force = Math.Max(100, c.Int(a, "force", 500));
                if (c.Facts != null) return c.Note("cells", dist);
                int cap = c.Phase == QebMechPhase.UltimateFront ? Math.Max(1, c.Victims.Count) : Cap(c, a, "move_targets"), n = 0; var from = c.Shape != null && c.Shape.Center != null && !c.Tech.SelfCentred ? c.Shape.Center : c.Origin;
                if (c.Str(a, "mode", null) == "gale") from = c.Origin;
                if (c.Str(a, "mode", null) == "furniture") return Lurch(c, dist, force);
                bool rim = c.Str(a, "mode", null) == "rim";      // dragged outwards, and only who carries metal
                var list = c.Victims;
                for (int i = 0; i < list.Count && n < cap; i++)
                {
                    var h = list[i]; var hc = h.CurrentCell; if (h == c.Actor || hc == null || h.IsFlying || h.IsImportant()) continue;
                    if (pull && c.Str(a, "mode", null) == "haul") { if (Haul(c, h, dist, force)) n++; continue; }
                    if (rim && !Metallic(h) || c.Str(a, "mode", null) == "line" && c.Shape != null && c.Shape.Cells.Contains(hc)) continue;      // "onto the nearest line": who stands on one stays there
                    if (pull && !rim && ApexGeo.Dist(hc, c.Origin) <= 1) continue;
                    string dir = pull && !rim ? ApexCombat.Toward(hc, c.Origin) : ApexCombat.Toward(from == hc ? c.Origin : from, hc);
                    if (dir == null) continue;
                    // M7 (run mech-b1): only into free cells. A native push into an occupied cell shoves the occupant on,
                    // and in a packed line that chain reached the caster: five hostiles each slid one cell and the caster
                    // was carried to the far end of the line (kirin.aurous and draconic.abyss.demonic signatures).
                    int room = 0, far = c.Saved != null && c.Saved.Contains(h) ? Math.Min(dist, c.Tech.Params.At("saved_move", c.Stage, dist)) : dist; var step = hc;
                    for (int k = 0; k < far; k++) { step = step.GetCellFromDirection(dir); if (step == null || step == c.Origin || step.IsSolid() || step.HasObjectWithPart("Combat")) break; room++; }
                    if (rim) { int edge = c.Tech.Params.At("radius", c.Stage, 9) - ApexGeo.Dist(hc, c.Origin); if (room > edge) room = edge; }
                    if (room <= 0) continue;
                    if (QebWorld.Push(c.Actor, h, dir, force, room, c.Policy, ref c.Budget)) n++;
                }
                return n;
            }
            static bool Metallic(GameObject h)
            {
                if (h.HasPart<XRL.World.Parts.Metal>()) return true; bool found = false;
                if (h.Body != null) h.Body.ForeachEquippedObject(e => { if (e != null && e.HasPart<XRL.World.Parts.Metal>()) found = true; });
                return found;
            }
            // mode="furniture": up to six loose pieces of furniture, two in each front, on this front's ground lurch toward the nearest foe it struck.
            static int Lurch(QebMechContext c, int dist, int force)
            {
                if (c.Shape == null || c.Victims.Count == 0) return 0; var loose = new List<GameObject>(2);
                for (int i = 0; i < c.Shape.Cells.Count && loose.Count < 2; i++)
                {
                    var objs = c.Shape.Cells[i].Objects;
                    for (int j = 0; j < objs.Count && loose.Count < 2; j++) { var o = objs[j]; if (o.Brain == null && !o.IsOwned() && QebWorld.TerrainTier(o) == 1 && !o.HasPart("PlantProperties") && !QebWorld.Protected(o, true) && o.GetBlueprint().DescendsFrom("Furniture")) loose.Add(o); }
                }
                int n = 0;
                foreach (var o in loose)
                {
                    GameObject near = null; foreach (var h in c.Victims) if (h.CurrentCell != null && (near == null || ApexGeo.Dist(o.CurrentCell, h.CurrentCell) < ApexGeo.Dist(o.CurrentCell, near.CurrentCell))) near = h;
                    if (near == null || ApexGeo.Dist(o.CurrentCell, near.CurrentCell) <= 1) continue; string dir = ApexCombat.Toward(o.CurrentCell, near.CurrentCell); int room = 0; var step = o.CurrentCell;
                    for (int k = 0; k < dist; k++) { step = step.GetCellFromDirection(dir); if (step == null || step == c.Origin || step.IsSolid() || step.HasObjectWithPart("Combat")) break; room++; }
                    if (room > 0 && QebWorld.Push(c.Actor, o, dir, force, room, c.Policy, ref c.Budget)) n++;
                }
                return n;
            }
            // mode="haul": one cell at a time, aimed anew each time, until the creature is beside the caster or blocked.
            static bool Haul(QebMechContext c, GameObject h, int dist, int force)
            {
                bool moved = false;
                for (int k = 0; k < dist; k++)
                {
                    var hc = h.CurrentCell; if (hc == null || !ApexCombat.Alive(h) || ApexGeo.Dist(hc, c.Origin) <= 1) break;
                    string dir = ApexCombat.Toward(hc, c.Origin); var step = dir == null ? null : hc.GetCellFromDirection(dir);
                    if (step == null || step.IsSolid() || step.HasObjectWithPart("Combat") || !QebWorld.Push(c.Actor, h, dir, force, 1, c.Policy, ref c.Budget)) break;
                    moved = true;
                }
                return moved;
            }
            static int Seal(QebMechContext c, QebMechAtom a)
            {
                var law = c.Organ as QebLawOrgan; var p = law == null ? null : law.Profile; var list = c.Victims; int n = 0;
                string save = c.Str(a, "save", "Willpower"); int dc = c.Int(a, "dc", 13 + c.Stage) + QebScale.DcBonus(c.Rank);
                string kind = c.Tech.sealKind ?? (c.Tech.sealKind = "Sealed by " + c.Tech.Name);
                const int slow = 35, less = -1;
                if (c.Facts != null)
                {
                    var own = c.Tech.Law ? LawData.ForOrgan(c.Tech.Owner) : null; int mv = slow, dv = less, av = 0, ma = 0;   // a law organ binds by its law's save
                    if (own != null) { LawCombat.Bind(own, out mv, out dv, out av, out ma); dc = own.SaveDC(Math.Max(3, c.Stage)) + 1 + QebScale.DcBonus(c.Rank); }
                    return c.Note("turns", c.HinderTurns(1), "slow", c.HinderAmount(mv), "dv", c.HinderAmount(dv), "av", c.HinderAmount(av), "ma", c.HinderAmount(ma), "dc", dc);
                }
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i]; if (h == c.Actor || !ApexCombat.Alive(h) || h.IsImportant() || !c.Charge(QebCharge.Effects)) continue;
                    bool applied = p != null ? LawCombat.Control(c.Actor, h, p, Math.Max(3, c.Stage), c.Label, 1 + QebScale.DcBonus(c.Rank))
                        : !c.Resists(h, save, dc) && ApexCombat.Hinder(c.Actor, h, kind, 1, move: slow, dv: less);
                    if (applied) n++;
                }
                return n;
            }
            static int Echo(QebMechContext c, QebMechAtom a)
            {
                if (c.Str(a, "mode", null) == "facet") return QebHive.Facet(c, a);   // hivemind lattice.holy signature (M7)
                int turns = Math.Max(1, c.Int(a, "turns", 3)), low = c.Int(a, "low", 4 + c.Stage), high = c.Int(a, "high", 8 + 2 * c.Stage);
                if (c.Facts != null) return c.Note("damage", c.Span(low, high), "turns", turns);
                int amount = c.Roll(low, high);
                Lock(c.Actor, "echo", turns); EchoArm(c.Actor, amount); return 1;
            }
            static int Absorb(QebMechContext c, QebMechAtom a)
            {
                if (QebSoulModule.Gathers(c, a)) return QebSoulModule.Gather(c, a);   // soul rend's support
                if (c.Phase == QebMechPhase.UltimateFront)      // "You heal half of what you eat": of what this front dealt
                {
                    int share = Math.Max(0, Math.Min(100, c.Int(a, "heal_pct", 0))), top = Math.Max(1, Math.Min(100, c.Int(a, "heal_cap_pct", 50))); if (c.Facts != null) return c.Note("share", share, "most", top);
                    int limit = QebVital.MaxHP(c.Actor) * top / 100, due = Math.Min((c.DealtBefore + c.FrontDealt) * share / 100, limit); return QebVital.HealUpTo(c, c.Actor, due) > 0 ? 1 : 0;
                }
                const int most = 6, turns = 2;
                if (c.Facts != null) return c.Note("pool", most, "turns", turns);
                if (c.Dealt <= 0) return 0;
                return ApexCombat.Ward(c.Actor, c.Actor, c.Label, c.Str(a, "family", "All"), Math.Min(most, c.Dealt / 2 + 1), turns) ? 1 : 0;
            }
            static int Terrain(QebMechContext c, QebMechAtom a)
            {
                if (c.Facts == null && (c.Shape == null || c.Policy == QebPolicy.Protective)) return 0;
                string mode = c.Str(a, "mode", "structural");
                int tier = Math.Max(c.Terrain, c.Int(a, "tier", 0)); tier = Math.Min(tier, mode == "excavate" ? 3 : mode == "weather" ? 1 : 2);
                int low = c.Int(a, "low", 6 + c.Stage), high = c.Int(a, "high", 12 + 2 * c.Stage);
                if (c.Facts != null) return c.Note("tier", tier, "damage", c.Span(low, high));
                if (tier <= 0) return 0;
                string type = c.DamageType(a); string attr = type == "Physical" || type == "Shear" ? "Bludgeoning" : type;
                int amount = c.Roll(low, high), n = 0;
                for (int i = 0; i < c.Shape.Cells.Count; i++)
                {
                    var cell = c.Shape.Cells[i]; if (!c.Shape.Sees(cell)) continue;
                    n += QebWorld.Terrain(c.Actor, cell, tier, attr, amount, c.Policy, ref c.Budget);
                    if (c.Budget.Structural <= 0 && c.Budget.Damage <= 0) break;
                }
                return n;
            }
            // statshift: stat, amount[] (signed), turns (0 = passive while the organ lives), target self|ally|hostile.
            static int StatShift(QebMechContext c, QebMechAtom a)
            {
                string stat = c.Str(a, "stat", null); int amount = c.Int(a, "amount", 0);
                if (c.Facts == null && (stat == null || amount == 0)) return 0;
                int turns = c.Phase == QebMechPhase.Passive ? 0 : Math.Max(0, c.Int(a, "turns", 0) + (amount < 0 && c.Str(a, "target", null) != "self" ? QebScale.SeverityTurns(c.Stage, c.Rank) : 0));
                string target = c.Str(a, "target", amount > 0 ? "self" : "hostile");
                if (c.Phase == QebMechPhase.Passive) target = "self";
                if (c.Facts != null) return c.Note("amount", stat == null ? 0 : amount, "turns", target == "self" ? turns : Math.Max(1, turns));
                int cap = Cap(c, a, "shift_targets");
                if (stat.IndexOf(',') >= 0) { int all = 0; foreach (var one in stat.Split(',')) all += ShiftAll(c, a, target, one.Trim(), amount, turns, cap); return all; }
                return ShiftAll(c, a, target, stat, amount, turns, cap);
            }
            static int ShiftAll(QebMechContext c, QebMechAtom a, string target, string stat, int amount, int turns, int cap)
            {
                int n = 0; if (target == "self") return QebMechShift.Grant(c.Actor, c.Actor, c.Tech.Id, c.Label, stat, amount, turns) ? 1 : 0;
                var list = target == "ally" ? c.Friends : c.Victims;
                for (int i = 0; i < list.Count && n < cap; i++)
                {
                    var h = list[i]; if (!ApexCombat.Alive(h) || !c.Charge(QebCharge.Effects)) continue;
                    if (target != "ally" && (h == c.Actor || QebWorld.Ally(c.Actor, h) && c.Policy != QebPolicy.Indiscriminate || QebWorld.NpcSpares(c.Actor, h))) continue;
                    if (QebMechShift.Grant(h, c.Actor, c.Tech.Id, c.Label, stat, amount, Math.Max(1, turns))) n++;
                }
                return n;
            }
            // light: radius 1..6 (G cap), turns (0 = passive), target self (default) or friends.
            static int Light(QebMechContext c, QebMechAtom a)
            {
                int r = Math.Max(1, Math.Min(6, c.Int(a, "radius", c.Int(a, "light_radius", 2)))), turns = c.Phase == QebMechPhase.Passive ? 0 : Math.Max(1, c.Int(a, "turns", 10));
                if (c.Facts != null) return c.Note("radius", r, "turns", turns);
                if (c.Str(a, "target", "self") != "friends") return QebMechLight.Grant(c.Actor, c.Actor, c.Tech.Id, r, turns) ? 1 : 0;
                int n = 0;
                for (int i = 0; i < c.Friends.Count && n < 8; i++) if (c.Charge(QebCharge.Effects) && QebMechLight.Grant(c.Friends[i], c.Actor, c.Tech.Id, r, turns)) n++;
                return n;
            }
            static int Blind(QebMechContext c, QebMechAtom a)
            {
                int turns = Math.Max(1, c.Int(a, "turns", 3) + QebScale.SeverityTurns(c.Stage, c.Rank)); string save = c.Str(a, "save", "Toughness");
                int dc = c.Int(a, "dc", 12 + c.Stage) + QebScale.DcBonus(c.Rank), n = 0; var list = c.Victims;
                if (c.Facts != null) return c.Note("turns", turns, "dc", dc);
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i]; if (h == c.Actor || !ApexCombat.Alive(h) || h.HasEffect<XRL.World.Effects.Blind>() || !c.Charge(QebCharge.Effects)) continue;
                    int left = c.Resists(h, save, dc) ? c.SavedTurns : turns; if (left <= 0) continue;
                    if (h.ApplyEffect(new XRL.World.Effects.Blind(left), c.Actor)) n++;
                }
                return n;
            }
            // execute: threshold_pct (HP <= x% of max) kills through Strike; important targets and allies take the fallback.
            static int Execute(QebMechContext c, QebMechAtom a)
            {
                int threshold = Math.Max(0, Math.Min(50, c.Int(a, "threshold_pct", 0)));
                string type = c.DamageType(a); string kill = type == "Physical" ? "Shear" : type;
                int low = c.Int(a, "low", c.Int(a, "damage", 3 + c.Stage)), high = c.Int(a, "high", low + 3), pen = c.Pen(c.Int(a, "pen", 4)), n = 0;
                if (c.Facts != null) return c.Note("threshold", threshold, "damage", c.Span(low, high));
                var list = c.Victims;
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i]; if (h == c.Actor || !ApexCombat.Alive(h)) continue;
                    var hp = h.GetStat("Hitpoints"); if (hp == null) continue;
                    bool meets = threshold > 0 && (long)hp.Value * 100 <= (long)Math.Max(1, hp.BaseValue) * threshold;
                    if (meets && !h.IsImportant() && !QebWorld.Ally(c.Actor, h)) { if (c.Strike(h, kill, hp.Value + 1, pen) > 0) n++; }
                    else if (c.Phase == QebMechPhase.Cast && c.AtomIndex == 0 && c.Strike(h, type, c.Roll(low, high), pen) > 0) n++;
                }
                return n;
            }
            // counter: row, mode gain (default) | spend, amount (gain), cost (spend), per_hit (gain once per victim).
            static string CounterCheck(QebMechContext c, QebMechAtom a, Cell cursor)
            {
                string row = c.Str(a, "row", null); if (a.Index == 0 && c.Str(a, "mode", null) == "wear") return QebPour.WearCheck(c, row);
                if (c.Str(a, "mode", "gain") != "spend") return null;
                int cost = Math.Max(1, c.Int(a, "cost", c.Int(a, "spend", 1)));
                return row == null || CounterGet(c.Actor, row) >= cost ? null : "needs " + cost + " " + row + " (you hold " + CounterGet(c.Actor, row) + ").";
            }
            static int Counter(QebMechContext c, QebMechAtom a)
            {
                string row = c.Str(a, "row", null), mode = c.Str(a, "mode", "gain"); if (row == null) return c.Facts != null ? c.Note() : 0;
                if (mode == "shed" || mode == "wear") return c.Phase != QebMechPhase.Cast ? 0 : mode == "shed" ? QebPour.Shed(c, a, row) : QebPour.Wear(c, a, row);
                if (mode == "spend")
                {
                    int cost = Math.Max(1, c.Int(a, "cost", c.Int(a, "spend", 1)));
                    if (c.Facts != null) return c.Note("cost", cost, "most", CounterCap(row));
                    if (!CounterSpend(c.Actor, row, cost)) { c.Reason = "needs " + cost + " " + row + "."; return c.AtomIndex == 0 ? -1 : 0; }
                    return cost;
                }
                // M7e: "each cell drunk banks 2 Years" (draconic jiao.demonic support): a per-cell row gains for what
                // the resolver did and nothing when it did nothing (before: always 1).
                if (c.AtomIndex > 0 && c.Tech.Params.Has(row.ToLowerInvariant() + "_per_cell")) return c.Facts != null ? c.Note("gain", c.Tech.Params.At(row.ToLowerInvariant() + "_per_cell", c.Stage, 0), "most", CounterCap(row)) : GainPer(c, row, c.Resolved);
                // M7g (DL-24, run sav-b2): a passive row names the reserve; being applied (creation, evolution, the first
                // turn after a load) is not a gain. Before, every load gave +1 of each innate reserve.
                if (c.Phase == QebMechPhase.Passive) return c.Facts != null ? c.Note("most", CounterCap(row)) : 0;
                int amount = Math.Max(1, c.Int(a, "amount", 1));
                // M7f: "edge_gain=3", "charge_gain=3", "edge_gain=fill to cap" state the amount at row level; the rider
                // added 1. A per-unit gain ("+1 per 3 fires") is not this rider's (GainPer, called by its resolver).
                if (c.AtomIndex > 0 && !a.Params.Has("amount"))
                {
                    string gain = c.Tech.Params.Str(row.ToLowerInvariant() + "_gain");
                    if (gain != null && gain.IndexOf(" per ", StringComparison.Ordinal) < 0)
                    {
                        if (gain.IndexOf("fill", StringComparison.OrdinalIgnoreCase) >= 0) amount = CounterCap(row);
                        else { int g = 0, i = 0; while (i < gain.Length && (gain[i] < '0' || gain[i] > '9')) i++; while (i < gain.Length && gain[i] >= '0' && gain[i] <= '9' && g < 1000) g = g * 10 + (gain[i++] - '0'); if (g > 0) amount = g; }
                    }
                }
                if (c.Facts != null) return c.Note("gain", amount, "most", CounterCap(row));
                if (c.Flag(a, "per_hit", false)) { int hits = c.Victims.Count; if (hits == 0) return 0; amount *= hits; }
                CounterAdd(c.Actor, row, amount); return amount;
            }
            // weapon.rider: chance (int, or prose whose leading integer is the base; "per weapon tier" adds chance_per_tier
            // (default 4) x the innate weapon tier), chance_cap (default 60), effect = a canonical atom id or an afflict
            // variant name ("lagging"). The wrapped atom is built once (rider params copied, variant set) and run on the
            // hit target. Damage atoms are refused (G-DEPTH: a rider applies an effect only, once per attack).
            static int WeaponRider(QebMechContext c, QebMechAtom a)
            {
                if (c.Phase == QebMechPhase.Passive && c.Facts == null) return 0;   // an innate row that is the rider waits for the hit
                int chance = c.Int(a, "chance", -1), step = c.Int(a, "chance_per_tier", chance < 0 && a.Params.Str("chance", "").IndexOf("per weapon tier", StringComparison.Ordinal) >= 0 ? 4 : 0);
                if (chance < 0) chance = a.Params.Lead("chance", 20);
                int most = Math.Max(0, Math.Min(100, c.Int(a, "chance_cap", 60))); bool once = c.Int(a, "per_target_per_turn", 0) > 0;
                var inner = a.inner;
                if (inner == null)
                {
                    string raw = c.Str(a, "effect", null); if (raw == null) return 0;
                    string id = Canonical(raw); if (id == "weapon.rider") return 0;
                    var p = new QebMechParams(a.Params.Parent); p.CopyFrom(a.Params);
                    if (id == null) { id = "afflict"; if (!p.Has("variant")) p.Set("variant", raw); }
                    a.inner = inner = new QebMechAtom { Id = id, Raw = raw, Index = a.Index, Params = p };
                }
                var info = inner.Info; if (info == null || info.Handler == null || info.Has(QebMechFlags.Damage)) return 0;
                var prev = c.Atom; var phase = c.Phase; var family = c.Family;
                if (c.Facts != null) { c.Note("chance", Math.Min(most, chance), "chance_most", step > 0 ? most : 0); if (!info.Has(QebMechFlags.Notes)) return 0; c.Phase = QebMechPhase.Reaction; c.Family = QebMechFamily.Starter; }   // as WeaponHit runs it
                else
                {
                    var w = step > 0 ? XRL.World.Parts.QebInnateWeapon.For(c.Actor) : null; chance = Math.Min(most, chance + Math.Max(0, step) * (w == null ? 0 : Math.Max(0, w.Tier)));
                    if (chance <= 0 || XRL.Rules.Stat.Random(1, 100) > chance) return 0;
                    if (once && !Gate(c.Actor, KAfflict, c.Target, 1, 0xB17E)) return 0;
                }
                c.Atom = inner;
                try { return Math.Max(0, info.Handler(c, inner)); }
                finally { c.Atom = prev; c.Phase = phase; c.Family = family; }
            }
            // C-EFFECT self effects cast by the evolving creature are removed (section 1.4); counters keep only rows
            // of the creature's own lineage; ledgers and marks of the creature are cleared.
            static void OnEvolve(GameObject o)
            {
                QebMechShift.RemoveOwn(o); QebMechLight.RemoveOwn(o);
                string lineage = XRL.World.Parts.QebInnateWeapon.Lineage(o);
                foreach (var kv in rowLineage) if (kv.Value != lineage && o.GetIntProperty(RowKey(kv.Key), 0) != 0) o.RemoveIntProperty(RowKey(kv.Key));
                ForgetLedger(o); ForgetMarks(o); ForgetEcho(o);
            }
            static void OnZone(GameObject o) { ForgetLedger(o); ForgetMarks(o); ForgetEcho(o); List<GameObject> l; if (spawnCache.Try(o, out l) && PruneSpawns(o, l)) SpawnWrite(o, l); }
            static void OnDeath(GameObject o) { ForgetLedger(o); ForgetMarks(o); ForgetEcho(o); }
        }
    }
}

namespace XRL.World.Effects
{
    // C-EFFECT statshift (MECHANICS_LIBRARY 4.1): one instance per (source technique, stat) per bearer; a second grant
    // refreshes (amount and duration), never stacks. Guards: G-SPEED (+60 library total on Speed/MoveSpeed bonus side,
    // Speed never below 1), G-HP (Hitpoints shift floor -50% of base, current HP stays >= 1). Passive (0 turns) shifts
    // never count down and are removed by QebMechanics' Evolve hook / organ removal.
    [Serializable]
    public class QebMechShift : Effect
    {
        public string Source = "", Stat = "", CasterID = ""; public int Amount; public bool Passive;
        public QebMechShift() { DisplayName = "shifted"; Duration = 1; }
        static readonly HashSet<string> stats = new HashSet<string>(StringComparer.Ordinal)
        { "Strength", "Agility", "Toughness", "Intelligence", "Willpower", "Ego", "AV", "DV", "MA", "Speed", "MoveSpeed", "HeatResistance", "ColdResistance", "ElectricResistance", "AcidResistance", "Hitpoints" };
        public static bool Allowed(string stat) { return stat != null && stats.Contains(stat); }
        public static QebMechShift Find(GameObject o, string source, string stat)
        {
            if (o == null) return null; var fx = o.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var s = fx[i] as QebMechShift; if (s != null && s.Source == source && s.Stat == stat) return s; }
            return null;
        }
        int Clamp(GameObject o, int amount)
        {
            if (Stat == "Speed" || Stat == "MoveSpeed")
            {
                int total = 0; var fx = o.Effects;
                for (int i = 0, n = fx.Count; i < n; i++) { var s = fx[i] as QebMechShift; if (s != null && s != this && s.Stat == Stat) total += s.Amount; }
                bool faster = Stat == "Speed" ? amount > 0 : amount < 0;   // MoveSpeed: lower is faster
                if (faster) amount = Stat == "Speed" ? Math.Min(amount, Math.Max(0, 60 - total)) : Math.Max(amount, Math.Min(0, -60 - total));
                if (Stat == "Speed" && amount < 0) amount = Math.Max(amount, 1 - (o.Stat("Speed") - GetShift(o)));
            }
            else if (Stat == "Hitpoints" && amount < 0)
            {
                var hp = o.GetStat("Hitpoints"); if (hp == null) return 0;
                amount = Math.Max(amount, -hp.BaseValue / 2); amount = Math.Max(amount, -(hp.Value + GetShift(o) - 1));
            }
            return amount;
        }
        int GetShift(GameObject o) { return Amount != 0 && StatShifter != null ? StatShifter.GetStatShift(o, Stat) : 0; }
        public static bool Grant(GameObject target, GameObject caster, string source, string label, string stat, int amount, int turns)
        {
            if (target == null || !Allowed(stat) || !target.HasStat(stat) || amount == 0) return false;
            var old = Find(target, source, stat);
            if (old != null)
            {
                int a = old.Clamp(target, amount); old.Amount = a; old.StatShifter.SetStatShift(stat, a);
                if (turns <= 0) { old.Passive = true; old.Duration = 9999; } else if (!old.Passive) old.Duration = Math.Max(old.Duration, turns);
                return true;
            }
            var e = new QebMechShift { Source = source ?? "", Stat = stat, Amount = amount, CasterID = caster == null ? "" : caster.ID, Passive = turns <= 0 };
            e.DisplayName = string.IsNullOrEmpty(label) ? "shifted" : label; e.Duration = turns <= 0 ? 9999 : Math.Min(999, turns);
            return target.ApplyEffect(e, caster);
        }
        public static void RemoveOwn(GameObject o)
        {
            if (o == null) return; string id = o.ID; var fx = o.Effects;
            for (int i = fx.Count - 1; i >= 0; i--) { var s = fx[i] as QebMechShift; if (s != null && s.CasterID == id) o.RemoveEffect(s); }
        }
        public static void RemoveSource(GameObject o, string source)
        {
            if (o == null) return; var fx = o.Effects;
            for (int i = fx.Count - 1; i >= 0; i--) { var s = fx[i] as QebMechShift; if (s != null && s.Source == source) o.RemoveEffect(s); }
        }
        public override bool UseStandardDurationCountdown() { return !Passive; }
        public override int GetEffectType() { return Amount < 0 ? TYPE_GENERAL | TYPE_NEGATIVE : TYPE_GENERAL; }
        public override string GetDetails() { return Stat + " " + (Amount > 0 ? "+" : "") + Amount + (Passive ? " (innate)." : " for " + Duration + " turns; refreshes, never stacks."); }
        public override bool Apply(GameObject obj)
        {
            if (!Allowed(Stat) || Find(obj, Source, Stat) != null) return false;
            Amount = Clamp(obj, Amount); if (Amount == 0) return false;
            StatShifter.SetStatShift(Stat, Amount);
            return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
    }

    // C-EFFECT light (MECHANICS_LIBRARY 4.1): AddLight(radius) on BeforeRenderEvent, radius capped at 6. Passive (0
    // turns) lights never count down and are removed by the Evolve hook.
    [Serializable]
    public class QebMechLight : Effect
    {
        public string Source = "", CasterID = ""; public int Radius = 2; public bool Passive;
        public QebMechLight() { DisplayName = "glowing"; Duration = 1; }
        public static bool Grant(GameObject target, GameObject caster, string source, int radius, int turns)
        {
            if (target == null) return false; var fx = target.Effects;
            for (int i = 0, n = fx.Count; i < n; i++)
            {
                var l = fx[i] as QebMechLight;
                if (l != null && l.Source == source) { l.Radius = Math.Max(1, Math.Min(6, radius)); if (turns <= 0) { l.Passive = true; l.Duration = 9999; } else if (!l.Passive) l.Duration = Math.Max(l.Duration, turns); return true; }
            }
            var e = new QebMechLight { Source = source ?? "", CasterID = caster == null ? "" : caster.ID, Radius = Math.Max(1, Math.Min(6, radius)), Passive = turns <= 0 };
            e.Duration = turns <= 0 ? 9999 : Math.Min(999, turns);
            return target.ApplyEffect(e, caster);
        }
        public static void RemoveOwn(GameObject o)
        {
            if (o == null) return; string id = o.ID; var fx = o.Effects;
            for (int i = fx.Count - 1; i >= 0; i--) { var l = fx[i] as QebMechLight; if (l != null && l.CasterID == id) o.RemoveEffect(l); }
        }
        public static void RemoveSource(GameObject o, string source)
        {
            if (o == null) return; var fx = o.Effects;
            for (int i = fx.Count - 1; i >= 0; i--) { var l = fx[i] as QebMechLight; if (l != null && l.Source == source) o.RemoveEffect(l); }
        }
        public override bool UseStandardDurationCountdown() { return !Passive; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Sheds light in radius " + Radius + "."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeRenderEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeRenderEvent E) { if (Duration > 0) AddLight(Math.Max(1, Math.Min(6, Radius))); return base.HandleEvent(E); }
    }
}
