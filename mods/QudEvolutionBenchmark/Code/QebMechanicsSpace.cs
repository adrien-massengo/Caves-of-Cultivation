using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;

// =====================================================================================================================
// v0.5.0 M4c-hive-void-space: MECHANICS_LIBRARY.md section 4.13 (QebMechanicsSpace). Canonical ids: barrier, pocket,
// portal, sever, reach-strike. Also the parameter readers shared by QebMechanicsHive.cs and QebMechanicsVoid.cs (QebHvs).
//
// Native basis (decompile of build 2.0.211.57; VERIFIED_LOCAL):
//   Forcefield fields RejectOwner, Creator, MissileOpaque, MovesWithOwner, AllowPassage/AllowFactions (AddAllowPassage
//     overloads), CanPass: XRL.World.Parts/Forcefield.cs:10-30, 144-225. "Player" faction = IsPlayerControlled.
//   Moving a field with its owner: RemoveFromContext + Cell.AddObject from EnteredCellEvent (ForceBubble.cs:214-256,
//     373-376 pattern).
//   Temporary.AddHierarchically(obj, turns, null, owner, true) adds the ExistenceSupport the QebSpawnAnchor part (spawn
//     owner's class) answers for any object carrying qeb.spawn.owner = owner ID (Temporary.cs:258; QebMechanicsSpawn.cs).
//   ObjectEnteredCellEvent dispatched to the objects of the destination cell (GameObject.cs:16572; CatacombsExitTeleporter
//     .cs:38 teleports from inside the handler): portal gates.
//   CommandEvent.Send fires the command as a string event on the actor when it HasRegisteredEvent (CommandEvent.cs:44-62):
//     the reach-strike activated ability is handled by its effect. AddActivatedAbility (GameObject.cs:14222),
//     RemoveActivatedAbility (:13928), ActivatedAbilities.GetAbilityByCommand (ActivatedAbilities.cs:273).
//   GameObject.GetPrimaryWeapon (:11411), IsNatural (:4571), MeleeWeapon.BaseDamage, Stat.Roll(string) (Stat.cs:772).
//
// State and cleanup (section 1.4):
//   barrier/pocket fields: C-SPAWN. Native Forcefield objects with Temporary + ExistenceSupport keyed to the owner (owner
//     death or zone change: unsupported, expire natively). The owner keeps its own field book (string property
//     qeb.fields, IDs resolved lazily, cap 96 objects in at most 6 groups; a group = one barrier). Evolution and death
//     expire every field (hooks); zone change forgets the book; load drops the transient cache.
//   QebSeamHem (C-EFFECT, owner): moves its group's fields with the owner. QebPocketed (C-EFFECT, prisoner): crush per
//     turn, owner drain, shield. QebReachEdge (C-EFFECT with charges, caster): grants the "reach cut" ability while it
//     lasts. QebPortalGate (NEW IPart on a fold-gate spawn; Schema 1). All new classes: save-safe.
// Guards: G-POL/G-PROT through QebMx.Harm and QebWorld.Strike; fields never on creatures, solid cells, stairs, zone
//   edges or existing forcefields; SafePath (QebSpawnFactory.ExitSafe) unless the player itself may pass; Spawns budget
//   1 per barrier group and Effects budget 1 per field object (deviation D-S1); Relocations budget per portal transit;
//   sever damage through QebWorld.Strike (G-DEPTH); one portal transit per creature per turn (C-LEDGER KMove).
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    // ---------------- shared readers (hive, void, space) ----------------
    internal static class QebHvs
    {
        public static bool Law(QebMechContext c) { return c.Phase == QebMechPhase.DomainBeat || c.Phase == QebMechPhase.UltimateFront; }
        // Refuse only as an explicit resolver cast; riders and law phases affect nobody instead.
        public static int Fail(QebMechContext c, string why) { if (c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast) { c.Reason = c.Reason ?? why; return -1; } return 0; }
        public static string Text(QebMechContext c, QebMechAtom a, string key) { return QebParam.Src(c, a, key, QebRow.Rider).Params.Str(key); }
        public static bool Mode(QebMechContext c, QebMechAtom a, string word)
        {
            var m = (a ?? c.Atom ?? c.Tech.Atoms[0]).Params.Str("mode");
            return m != null && (m == word || QebMx.ListHas(m, word));
        }
        // The atom's own key, then the technique's row for riders; linear prose.
        public static int Num(QebMechContext c, QebMechAtom a, string key, int def) { return QebParam.Num(c, a, key, def, QebRow.Rider, QebProse.Linear); }
        public static int First(QebMechContext c, QebMechAtom a, string[] keys, int def) { return QebParam.First(c, a, keys, def, QebRow.Rider); }
        public static int Pct(QebMechContext c, QebMechAtom a, string key, int def) { return QebParam.Pct(c, a, key, def, QebRow.Rider); }
        // First "a-b" (or "a,b") integer pair inside prose ("70-96 Physical", "150-200 Holy + 15 ..."). Allocation-free.
        public static bool ProsePair(string s, out int lo, out int hi)
        {
            lo = hi = 0; if (string.IsNullOrEmpty(s)) return false;
            int i = 0, n = s.Length;
            while (i < n)
            {
                if (s[i] < '0' || s[i] > '9') { i++; continue; }
                int a = 0, j = i; while (j < n && s[j] >= '0' && s[j] <= '9' && a < 1000000) a = a * 10 + (s[j++] - '0');
                int k = j; while (k < n && s[k] == ' ') k++;
                bool comma = k == j && k < n && s[k] == ',';   // "70,95" is a pair; "radius 2, 40-55" is not
                if (k < n && (s[k] == '-' || comma || s[k] == '–'))
                {
                    k++; if (!comma) while (k < n && s[k] == ' ') k++;
                    if (k < n && s[k] >= '0' && s[k] <= '9')
                    {
                        int b = 0; while (k < n && s[k] >= '0' && s[k] <= '9' && b < 1000000) b = b * 10 + (s[k++] - '0');
                        lo = a; hi = Math.Max(a, b); return a > 0;
                    }
                }
                i = j;
            }
            return false;
        }
        static bool HasLetter(string s) { for (int i = 0; i < s.Length; i++) if (char.IsLetter(s[i])) return true; return false; }
        // A damage range from the first present key: the atom's own params, then the technique root's (riders reuse the
        // technique's damage). Catalog values (callers pass them through c.Roll). false when none is found.
        public static bool Damage(QebMechContext c, QebMechAtom a, string[] keys, out int lo, out int hi)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                var at = pass == 0 ? a : c.Tech.Atoms[0];
                if (pass == 1 && (at == a || a.Index == 0)) break;
                var p = at.Params;
                for (int i = 0; i < keys.Length; i++)
                {
                    string key = keys[i];
                    if (key == "damage" && p.Has("low") && p.Ints("low") != null)
                    {
                        lo = c.Int(at, "low", 0); hi = Math.Max(lo, c.Int(at, "high", lo)); if (lo > 0) return true;
                    }
                    string s = p.Str(key); if (s == null) continue;
                    if (HasLetter(s)) { if (ProsePair(s, out lo, out hi)) return true; int l = p.Lead(key, -1); if (l > 0) { lo = hi = l; return true; } continue; }
                    QebMx.Range(c, at, key, -1, -1, out lo, out hi); if (lo > 0) return true;
                }
            }
            lo = hi = 0; return false;
        }
        // "ignore_av": "all" (or absent with shear = true) -> Shear packet (no AV roll); a number -> extra penetration.
        public static string ArmorRule(QebMechContext c, QebMechAtom a, string type, bool shearWhenAbsent, ref int pen)
        {
            string s = Text(c, a, "ignore_av");
            if (s == null) return shearWhenAbsent ? "Shear" : type;
            if (s.IndexOf("all", StringComparison.OrdinalIgnoreCase) >= 0 && (s.IndexOf('|') < 0 || c.Stage >= 5)) return "Shear";
            int add = Num(c, a, "ignore_av", 0); if (add >= 12) return "Shear";
            pen += Math.Max(0, add); return type;
        }
        // The primary natural weapon's dice ("1d4" when there is none).
        public static int WeaponRoll(GameObject o, out int pen)
        {
            pen = 0; string dice = "1d4";
            try
            {
                var w = o == null ? null : o.GetPrimaryWeapon();
                var mw = w == null ? null : w.GetPart<MeleeWeapon>();
                if (mw != null && w.IsNatural() && !string.IsNullOrEmpty(mw.BaseDamage)) { dice = mw.BaseDamage; pen = Math.Max(0, mw.PenBonus); }
                return Math.Max(1, XRL.Rules.Stat.Roll(dice));
            }
            catch { return XRL.Rules.Stat.Random(1, 4); }
        }
        // Allocation-free list of live hostile/neutral creatures within r of a cell, nearest first is not guaranteed.
        public static GameObject Nearest(GameObject actor, Cell from, int r, bool hostileOnly, GameObject except)
        {
            if (from == null) return null; var z = from.ParentZone; GameObject best = null; int bd = int.MaxValue;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    var cell = ApexGeo.At(z, from.X + dx, from.Y + dy); if (cell == null) continue;
                    foreach (var o in ApexCombat.Creatures(cell, actor))
                    {
                        if (o == except) continue;
                        if (hostileOnly ? !QebWorld.Hostile(actor, o) : QebWorld.Ally(actor, o)) continue;
                        if (QebWorld.Protected(o, false)) continue;
                        int d = Math.Max(Math.Abs(dx), Math.Abs(dy)); if (d < bd) { bd = d; best = o; }
                    }
                }
            return best;
        }
    }

    // ---------------- barrier field factory and owner book (C-SPAWN, section 4.13) ----------------
    public static class QebField
    {
        public const string BookProp = "qeb.fields", GroupProp = "qeb.field.group", SerialProp = "qeb.field.serial";
        public const int MaxGroups = 6, MaxFields = 96, MaxGroupCells = 64;
        static readonly QebPerCreature<List<GameObject>> cache = new QebPerCreature<List<GameObject>>();
        static readonly List<GameObject> scratch = new List<GameObject>(96);
        static List<GameObject> Book(GameObject owner)
        {
            List<GameObject> l; if (cache.Try(owner, out l)) return l;
            l = cache.Of(owner);
            QebMechanics.Resolve(owner, BookProp, l); return l;   // once per load (G-ZONE)
        }
        static void Write(GameObject owner, List<GameObject> l)
        {
            if (l.Count == 0) { owner.RemoveStringProperty(BookProp); return; }
            var sb = new System.Text.StringBuilder(l.Count * 8);
            for (int i = 0; i < l.Count; i++) { if (i > 0) sb.Append(','); sb.Append(l[i].ID); }
            owner.SetStringProperty(BookProp, sb.ToString());
        }
        static bool Prune(GameObject owner, List<GameObject> l)
        {
            bool changed = false; var z = owner.CurrentZone;
            for (int i = l.Count - 1; i >= 0; i--) { var o = l[i]; if (!QebWorld.Valid(o) || o.CurrentZone != z || GroupOf(o) == 0) { l.RemoveAt(i); changed = true; } }   // no group: the instance is another object now
            if (changed) { QebMechanics.Resolve(owner, BookProp, l); l.RemoveAll(o => GroupOf(o) == 0); }   // as for spawns
            return changed;
        }
        public static int Live(GameObject owner, List<GameObject> into)
        {
            into.Clear(); if (owner == null) return 0;
            var l = Book(owner); if (Prune(owner, l)) Write(owner, l);
            into.AddRange(l); return into.Count;
        }
        public static int GroupOf(GameObject f) { return f == null ? 0 : f.GetIntProperty(GroupProp, 0); }
        public static int Groups(GameObject owner, out int oldest)
        {
            Live(owner, scratch); oldest = int.MaxValue; int n = 0;
            for (int i = 0; i < scratch.Count; i++)
            {
                int g = GroupOf(scratch[i]); bool seen = false;
                for (int j = 0; j < i; j++) if (GroupOf(scratch[j]) == g) { seen = true; break; }
                if (!seen) { n++; if (g < oldest) oldest = g; }
            }
            scratch.Clear(); return n;
        }
        public static int Count(GameObject owner, int group)
        {
            Live(owner, scratch); int n = 0;
            for (int i = 0; i < scratch.Count; i++) if (group == 0 || GroupOf(scratch[i]) == group) n++;
            scratch.Clear(); return n;
        }
        static void Kill(GameObject o, bool silent)
        {
            if (!QebWorld.Valid(o)) return;
            var t = o.GetPart<XRL.World.Parts.Temporary>(); if (t != null) t.Expire(silent); else o.Obliterate(null, silent);
        }
        public static int ExpireGroup(GameObject owner, int group)
        {
            if (owner == null) return 0; var l = Book(owner); int n = 0;
            for (int i = l.Count - 1; i >= 0; i--) { var o = l[i]; if (group == 0 || GroupOf(o) == group) { l.RemoveAt(i); Kill(o, true); n++; } }
            Write(owner, l); return n;
        }
        public static int ExpireAll(GameObject owner) { return ExpireGroup(owner, 0); }
        public static void Forget(GameObject owner) { if (owner == null) return; List<GameObject> l; if (cache.Try(owner, out l)) l.Clear(); owner.RemoveStringProperty(BookProp); }
        public static void ResetCache() { cache.Clear(); }
        public static int NewGroup(GameObject owner)
        {
            int g = Math.Max(0, owner.GetIntProperty(SerialProp, 0)) + 1; if (g > 1000000) g = 1;
            owner.SetIntProperty(SerialProp, g); return g;
        }
        public static void CollectGroup(GameObject owner, int group, List<GameObject> into)
        {
            into.Clear(); Live(owner, scratch);
            for (int i = 0; i < scratch.Count; i++) if (GroupOf(scratch[i]) == group) into.Add(scratch[i]);
            scratch.Clear();
        }

        // Pure placement rule: 0 = valid, else an ApexShape rejection code.
        public static byte Refusal(GameObject owner, Cell cell, Cell from)
        {
            if (cell == null || from == null || cell.ParentZone != from.ParentZone) return ApexShape.RejSight;
            if (cell.IsSolid() || cell.IsEdge()) return ApexShape.RejSolid;
            if ((owner != null && cell == owner.CurrentCell) || QebSpawnFactory.HasCreature(cell)) return ApexShape.RejCap;
            if (cell.HasObjectWithPart("Forcefield") || cell.HasStairs()) return ApexShape.RejCap;
            return 0;
        }
        // The player can always walk through: the owner is the player or player-led and allies pass.
        public static bool PlayerPasses(GameObject owner, bool allies) { return owner != null && (owner.IsPlayer() || (allies && owner.IsPlayerLed())); }

        // One native Forcefield (Creator = owner, RejectOwner = false). allies: player-controlled creatures pass when the
        // owner is player-side, else the listed friends (at most 8) pass. Charges nothing (the caller charges).
        public static GameObject Make(GameObject owner, Cell cell, int turns, int group, string techId, bool opaque, bool allies, List<GameObject> friends, bool moves)
        {
            GameObject o = null;
            try
            {
                o = GameObject.Create("Forcefield"); if (o == null) return null;
                var ff = o.GetPart<Forcefield>(); if (ff == null) { o.Obliterate(null, true); return null; }
                ff.Creator = owner; ff.RejectOwner = false; ff.MissileOpaque = opaque; ff.MovesWithOwner = moves;
                if (allies)
                {
                    if (owner.IsPlayer() || owner.IsPlayerLed()) ff.AddAllowPassage("Player");
                    else if (friends != null) for (int i = 0; i < friends.Count && i < 8; i++) if (friends[i] != owner) ff.AddAllowPassage(friends[i]);
                }
                o.SetStringProperty(QebSpawnFactory.OwnerProp, owner.ID);
                if (cell.ParentZone != null && cell.ParentZone.ZoneID != null) o.SetStringProperty(QebSpawnFactory.ZoneProp, cell.ParentZone.ZoneID);
                if (!string.IsNullOrEmpty(techId)) o.SetStringProperty(QebSpawnFactory.TechProp, techId);
                o.SetIntProperty(GroupProp, group);
                owner.RequirePart<QebSpawnAnchor>();
                XRL.World.Parts.Temporary.AddHierarchically(o, Math.Max(1, Math.Min(99, turns)), null, owner, true);
                cell.AddObject(o);
                if (o.CurrentCell != cell) { o.Obliterate(null, true); return null; }
                var l = Book(owner); Prune(owner, l);
                if (l.Count >= MaxFields) { o.Obliterate(null, true); return null; }
                l.Add(o); Write(owner, l);
                return o;
            }
            catch (Exception e)
            {
                MetricsManager.LogWarning("QEB field failed: " + e.Message);
                if (o != null && QebWorld.Valid(o)) { try { o.Obliterate(null, true); } catch { } }
                return null;
            }
        }
    }

    // ---------------- section 4.13 handlers ----------------
    public sealed class QebSpaceModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("barrier", QebSpace.Barrier, QebMechFlags.Spawns | QebMechFlags.Notes, QebSpace.BarrierShape);
            QebMechanics.Register("pocket", QebSpace.Pocket, QebMechFlags.Harmful | QebMechFlags.Spawns | QebMechFlags.Notes);
            QebMechanics.Register("portal", QebSpace.Portal, QebMechFlags.Moves | QebMechFlags.Spawns | QebMechFlags.Notes, null, QebSpace.PortalCheck);
            QebMechanics.Register("sever", QebSpace.Sever, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes);
            QebMechanics.Register("reach-strike", QebSpace.ReachStrike, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.AddHook(QebMechHookKind.Evolve, QebSpace.OnEvolve);
            QebMechanics.AddHook(QebMechHookKind.Death, QebSpace.OnDeath);
            QebMechanics.AddHook(QebMechHookKind.ZoneChange, QebSpace.OnZone);
            QebMechanics.AddHook(QebMechHookKind.Load, QebSpace.OnLoad);
        }
    }

    public static class QebSpace
    {
        internal static void OnEvolve(GameObject o) { QebField.ExpireAll(o); QebReachEdge.RemoveFrom(o); }
        internal static void OnDeath(GameObject o) { QebField.ExpireAll(o); }
        internal static void OnZone(GameObject o) { QebField.Forget(o); }   // fields stay behind and expire (ExistenceSupport)
        internal static void OnLoad(GameObject o) { QebField.ResetCache(); }

        static readonly string[] TurnKeys = { "turns", "duration", "hedge_turns", "ring_turns", "cage_turns" };
        static readonly string[] LengthKeys = { "line_length", "length" };
        static readonly string[] RingKeys = { "ring_radius", "radius" };
        static readonly List<Cell> plan = new List<Cell>(64), planB = new List<Cell>(64);
        static readonly List<GameObject> made = new List<GameObject>(64), friendsTmp = new List<GameObject>(8);

        const byte FormRing = 0, FormAcross = 1, FormAlong = 2;
        static byte Form(QebMechContext c, QebMechAtom a)
        {
            var g = c.Tech.Geometry;
            if (QebHvs.Mode(c, a, "ring") || QebHvs.Mode(c, a, "rim") || QebHvs.Mode(c, a, "self") || g == QebMechGeo.Ring || g == QebMechGeo.Self || g == QebMechGeo.Target || g == QebMechGeo.Ally || g == QebMechGeo.Disc) return FormRing;
            string shape = QebHvs.Text(c, a, "shape");
            if (shape != null && shape.IndexOf("perpendicular", StringComparison.OrdinalIgnoreCase) >= 0) return FormAcross;
            return QebHvs.First(c, a, LengthKeys, -1) > 0 ? FormAlong : FormAcross;
        }
        static Cell RingCenter(QebMechContext c, Cell cursor)
        {
            var g = c.Tech.Geometry;
            if (g == QebMechGeo.Self || cursor == null) return c.Origin;
            if (g == QebMechGeo.Ring || g == QebMechGeo.Disc) return c.Tech.SelfCentred ? c.Origin : cursor;
            return cursor;
        }
        static int CellCap(QebMechContext c, QebMechAtom a) { return QebMx.Clamp(QebHvs.Num(c, a, "seam_cells_cap", QebField.MaxGroupCells), 1, QebField.MaxGroupCells); }
        static int RingRadius(QebMechContext c, QebMechAtom a) { return QebMx.Clamp(QebHvs.First(c, a, RingKeys, 1), 1, 9); }
        static int LineCells(QebMechContext c, QebMechAtom a, byte form)
        {
            return form == FormAlong ? QebMx.Clamp(QebHvs.First(c, a, LengthKeys, 5), 1, Math.Min(CellCap(c, a), 16)) : QebMx.Clamp(QebHvs.Num(c, a, "cells", 3 + (c.Stage >= 5 ? 2 : 0)), 1, Math.Min(CellCap(c, a), 11));
        }
        static bool Allies(QebMechContext c, QebMechAtom a)
        {
            string p = QebHvs.Text(c, a, "passage"); if (p == "0" || p == "false") return false;
            return c.Policy != QebPolicy.Indiscriminate;
        }
        static bool Opaque(QebMechContext c, QebMechAtom a, byte form)
        {
            string s = QebHvs.Text(c, a, "MissileOpaque") ?? QebHvs.Text(c, a, "missile_opaque") ?? QebHvs.Text(c, a, "forcefield.MissileOpaque");
            if (s != null) return s == "1" || s == "true";
            string v = QebHvs.Text(c, a, "value") ?? QebHvs.Text(c, a, "hedge");
            if (v != null && (v.IndexOf("MissileOpaque=true", StringComparison.Ordinal) >= 0 || v.IndexOf("MissileOpaque true", StringComparison.Ordinal) >= 0)) return true;
            return form == FormRing;
        }
        // Pure planner shared by the preview shape and the resolution (T-PREV parity). Fills `into` with field cells;
        // rejected cells go to `sink` (may be null). Returns the form.
        static byte Plan(QebMechContext c, QebMechAtom a, Cell cursor, byte form, int radiusOverride, List<Cell> into, ApexShape sink)
        {
            into.Clear(); var o = c.Origin; if (o == null) return form;
            int cap = CellCap(c, a);
            bool allies = Allies(c, a), safe = !QebField.PlayerPasses(c.Actor, allies);
            if (form == FormRing)
            {
                var center = radiusOverride > 0 ? (cursor ?? o) : RingCenter(c, cursor); if (center == null) return form;
                int r = radiusOverride > 0 ? radiusOverride : RingRadius(c, a);
                var z = center.ParentZone;
                for (int dy = -r; dy <= r && into.Count < cap; dy++)
                    for (int dx = -r; dx <= r && into.Count < cap; dx++)
                    {
                        if (!QebDomain.OnRim(dx, dy, r)) continue;
                        var cell = ApexGeo.At(z, center.X + dx, center.Y + dy); if (cell == null) continue;
                        byte why = QebField.Refusal(c.Actor, cell, center);
                        if (why == 0 && r > 1 && !ApexGeo.Clear(center, cell)) why = ApexShape.RejSight;
                        if (why == 0 && safe && !QebSpawnFactory.ExitSafe(z, cell, into)) why = ApexShape.RejSolid;
                        if (why == 0) into.Add(cell); else if (sink != null) sink.Reject(cell, why);
                    }
                return form;
            }
            if (cursor == null || cursor == o) return form;
            if (form == FormAlong)
            {
                int len = LineCells(c, a, form);
                double ang = ApexGeo.Angle(o, cursor);
                for (int i = 1; i <= len; i++)
                {
                    var cell = ApexGeo.Step(o, ang, i); if (cell == null) break;
                    if (cell.IsSolid()) { if (sink != null) sink.Reject(cell, ApexShape.RejSolid); break; }   // walls stop the line
                    if (into.Contains(cell)) continue;
                    byte why = QebField.Refusal(c.Actor, cell, o);
                    if (why == 0 && safe && !QebSpawnFactory.ExitSafe(cell.ParentZone, cell, into)) why = ApexShape.RejSolid;
                    if (why == 0) into.Add(cell); else if (sink != null) sink.Reject(cell, why);
                }
                return form;
            }
            // across: n cells centred on the cursor, perpendicular to the caster -> cursor direction
            int n = LineCells(c, a, form);
            int sx = Math.Sign(cursor.X - o.X), sy = Math.Sign(cursor.Y - o.Y), px = -sy, py = sx;
            var zz = cursor.ParentZone;
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) / 2 * ((i & 1) == 1 ? 1 : -1);   // 0, +1, -1, +2, -2 ...
                var cell = ApexGeo.At(zz, cursor.X + k * px, cursor.Y + k * py); if (cell == null) continue;
                byte why = QebField.Refusal(c.Actor, cell, o);
                if (why == 0 && safe && !QebSpawnFactory.ExitSafe(zz, cell, into)) why = ApexShape.RejSolid;
                if (why == 0) into.Add(cell); else if (sink != null) sink.Reject(cell, why);
            }
            return form;
        }
        // Preview: field cells (Main) plus the cells they shelter or border (Second), so riders (ward, strike) see them.
        internal static ApexShape BarrierShape(QebMechContext c, Cell cursor)
        {
            var o = c.Origin; var s = new ApexShape(o.ParentZone, QebDomain.DiscArea(12) + 64); var a = c.Tech.Atoms[0];
            byte form = Plan(c, a, cursor, Form(c, a), 0, planB, s);
            for (int i = 0; i < planB.Count; i++) s.Add(planB[i], ApexShape.Main);
            if (form == FormRing)
            {
                var center = RingCenter(c, cursor); int r = QebMx.Clamp(QebHvs.First(c, a, RingKeys, 1), 1, 9);
                if (center != null) { s.Add(center, ApexShape.Second); if (r > 1) ApexGeo.Disk(s, center, r - 1, ApexShape.Second); }
            }
            else
                for (int i = 0; i < planB.Count; i++)
                    foreach (var adj in planB[i].GetLocalAdjacentCells()) if (adj != null && !s.Contains(adj) && !adj.IsSolid()) s.Add(adj, ApexShape.Second);
            planB.Clear();
            return s;
        }

        // ---------------- barrier ----------------
        internal static int Barrier(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null)) return 0;
            if (c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;   // seamkin: the field rules are built in
            bool law = QebHvs.Law(c);
            int turns = QebMx.Clamp(QebHvs.First(c, a, TurnKeys, 5 + c.Stage), 1, 30);
            const int beatCells = 3, beatTurns = 3;
            if (c.Facts != null) { byte f = Form(c, a); return law ? c.Note("cells", beatCells, "turns", Math.Min(turns, beatTurns)) : c.Note("cells", f == FormRing ? 0 : LineCells(c, a, f), "ring", f == FormRing ? RingRadius(c, a) : 0, "turns", turns); }
            int oldest; int groups = QebField.Groups(actor, out oldest);
            if (law)
            {
                if (groups >= QebField.MaxGroups) return 0;   // law beats top up, never evict
                if (c.Phase == QebMechPhase.UltimateFront && (QebHvs.Mode(c, a, "rim") || c.Tech.Geometry == QebMechGeo.Ring))
                {
                    if (c.Beat > 0) return 0;
                    Plan(c, a, c.Cursor ?? c.Origin, FormRing, Math.Max(1, Math.Min(12, c.Radius)), plan, null);
                }
                else
                {
                    GameObject foe = null; int bd = int.MaxValue; var list = c.Victims.Count > 0 ? c.Victims : c.Foes;
                    for (int i = 0; i < list.Count; i++) { var h = list[i]; if (!QebMx.Harm(c, h, true)) continue; int d = ApexGeo.Dist(c.Origin, h.CurrentCell); if (d >= 2 && d < bd) { bd = d; foe = h; } }
                    if (foe == null) return 0;
                    var mid = ApexGeo.Step(c.Origin, ApexGeo.Angle(c.Origin, foe.CurrentCell), Math.Max(1, bd / 2));
                    if (mid == null) return 0;
                    Plan(c, a, mid, FormAcross, 0, plan, null);
                    if (plan.Count > beatCells) plan.RemoveRange(beatCells, plan.Count - beatCells);
                    turns = Math.Min(turns, beatTurns);
                }
            }
            else Plan(c, a, c.Cursor ?? c.Origin, Form(c, a), 0, plan, null);
            if (plan.Count == 0) return QebHvs.Fail(c, "there is no room for a seam there.");
            if (!law && groups >= QebField.MaxGroups) QebField.ExpireGroup(actor, oldest);   // explicit cast at the cap: the oldest seam lets go
            if (!c.Charge(QebCharge.Spawns)) { plan.Clear(); return QebHvs.Fail(c, "the working is spent for now."); }
            byte form = law ? FormAcross : Form(c, a);
            bool allies = Allies(c, a), opaque = Opaque(c, a, form);
            bool moves = !law && (QebHvs.Mode(c, a, "moves_with_owner") || QebHvs.Num(c, a, "MovesWithOwner", 0) > 0) && RingCenter(c, c.Cursor) == c.Origin;
            friendsTmp.Clear(); var fr = QebMx.Friends(c); for (int i = 0; i < fr.Count && friendsTmp.Count < 8; i++) friendsTmp.Add(fr[i]);
            int group = QebField.NewGroup(actor), n = 0;
            for (int i = 0; i < plan.Count; i++)
            {
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebField.Make(actor, plan[i], turns, group, c.Tech.Id, opaque, allies, friendsTmp, moves) != null) n++;
            }
            plan.Clear(); friendsTmp.Clear();
            if (n == 0) return QebHvs.Fail(c, "the seam will not hold there.");
            if (moves) QebSeamHem.Grant(actor, c.Tech.Id, group, QebMx.Clamp(QebHvs.First(c, a, RingKeys, 1), 1, 3), turns);
            if (c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast) c.Message = c.Label + ": a seam of " + n + " folds closes.";
            return n;
        }

        // ---------------- pocket ----------------
        static readonly string[] CrushKeys = { "crush_per_turn", "crush", "per_turn_inside" };
        static readonly string[] CloseKeys = { "initial", "damage_on_close", "damage" };
        internal static int Pocket(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            bool law = QebHvs.Law(c), mass = QebHvs.Mode(c, a, "mass");
            int turns = QebMx.Clamp(QebHvs.First(c, a, TurnKeys, 3), 1, 8);
            int clo, chi, klo, khi;
            bool crush = QebHvs.Damage(c, a, CrushKeys, out klo, out khi);
            if (!QebHvs.Damage(c, a, CloseKeys, out clo, out chi)) { clo = 4 + 2 * c.Stage; chi = 8 + 3 * c.Stage; }
            int pen = c.Pen(4); string type = QebHvs.ArmorRule(c, a, "Physical", false, ref pen);
            int drain = QebMx.Clamp(QebHvs.Pct(c, a, "owner_drain_pct", 0), 0, 50);
            int cap = c.Ultimate ? c.Cap : law ? QebMx.Clamp(QebHvs.Num(c, a, "oubliettes_per_beat", 1), 1, 8) : mass ? Math.Min(48, c.Cap) : 1;
            if (c.Facts != null) return c.Note("turns", turns, "damage", law ? new QebSpan(0, 0) : c.Span(clo, chi), "crush", crush ? c.Span(klo, khi) : new QebSpan(0, 0), "share", drain, "count", cap, "dc", law || QebMx.SaveStat(QebHvs.Text(c, a, "save"), null) == null ? 0 : QebMx.Dc(c, a, null, 14 + c.Stage));
            var list = law ? c.Victims : c.Foes; int n = 0;
            if (!law && !mass && c.Target != null && !list.Contains(c.Target) && QebMx.Harm(c, c.Target)) list.Insert(0, c.Target);
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h) || QebWorld.Ally(actor, h)) continue;   // mass/law: hostile and neutral only (section 6)
                if (!c.Charge(QebCharge.Effects)) break;
                int fields = 0;
                if (!law && !mass)
                {
                    int oldest; if (QebField.Groups(actor, out oldest) >= QebField.MaxGroups) QebField.ExpireGroup(actor, oldest);
                    var hc = h.CurrentCell; int group = QebField.NewGroup(actor);
                    if (c.Charge(QebCharge.Spawns))
                        foreach (var cell in hc.GetLocalAdjacentCells())
                        {
                            if (cell == null || QebField.Refusal(actor, cell, hc) != 0 || !c.Charge(QebCharge.Effects)) continue;
                            if (!QebField.PlayerPasses(actor, false) && !QebSpawnFactory.ExitSafe(cell.ParentZone, cell, null)) continue;
                            if (QebField.Make(actor, cell, turns, group, c.Tech.Id, true, false, null, false) != null) fields++;
                        }
                }
                if (!law)
                {
                    int dmg = c.Roll(clo, chi);
                    if (QebMx.SaveStat(QebHvs.Text(c, a, "save"), null) != null && QebMx.Saves(c, a, h, null, 14 + c.Stage)) dmg /= 2;
                    int dealt = c.Strike(h, type, dmg, pen);
                    if (drain > 0 && dealt > 0) QebVital.Heal(actor, actor, Math.Max(1, dealt * drain / 100));
                }
                QebRooted.Grant(h, actor, c.Tech.Id, turns, 0, 0, "pocket");
                QebPocketed.Grant(h, actor, c.Tech.Id, turns, crush ? c.Scale(klo) : 0, crush ? c.Scale(khi) : 0, type, pen, drain, c.Policy, c.Stage, c.Rank);
                n++;
            }
            if (n == 0) return QebHvs.Fail(c, "nothing there can be folded away.");
            return n;
        }

        // ---------------- portal ----------------
        static readonly List<GameObject> gates = new List<GameObject>(8);
        static readonly List<Cell> reserved = new List<Cell>(2);
        internal static string PortalCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0) return null;
            var k = QebSpawnFactory.Kind("fold-gate");
            if (k == null || QebSpawnFactory.Blueprint(k, null) == null) return "the fold cannot open (missing gate blueprint).";
            // m5-fix (I-03): the preview (DefaultShape Pair) draws exactly the chosen cells, so refuse any point Portal
            // would relocate. With both points valid, GateCell returns the first point itself (d = 0) and the second
            // point itself (it is >= 2 from the first), so the gates open exactly where the picker showed them.
            if (cursor == null || QebSpawnFactory.PlaceRefusal(c.Actor, k, cursor, cursor, null) != 0) return "choose an open, empty cell.";
            if (c.Second != null)
            {
                if (QebSpawnFactory.PlaceRefusal(c.Actor, k, c.Second, c.Second, null) != 0) return "choose an open, empty cell for the second point.";
                if (ApexGeo.Dist(cursor, c.Second) < 2) return "choose a second point at least 2 cells from the first.";
            }
            return null;
        }
        static Cell GateCell(QebMechContext c, QebSpawnKind k, Cell near, int r, Cell avoid)
        {
            if (near == null) return null; var z = near.ParentZone;
            for (int d = 0; d <= r; d++)
                for (int dy = -d; dy <= d; dy++)
                    for (int dx = -d; dx <= d; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != d) continue;
                        var cell = ApexGeo.At(z, near.X + dx, near.Y + dy); if (cell == null || cell == avoid) continue;
                        if (avoid != null && ApexGeo.Dist(cell, avoid) < 2) continue;   // exits never land on (or beside) the other gate
                        if (QebSpawnFactory.PlaceRefusal(c.Actor, k, cell, cell, null) == 0) return cell;
                    }
            return null;
        }
        internal static int Portal(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null) || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            if (QebHvs.Law(c)) return 0;   // a gate pair is opened by an explicit cast only
            int nearR = QebMx.Clamp(QebHvs.Num(c, a, "near_gate_range", 2), 1, 4);
            int turns = QebMx.Clamp(QebHvs.First(c, a, TurnKeys, 8), 1, 30), pairs = QebMx.Clamp(QebHvs.Num(c, a, "pairs", 1), 1, 2);
            int lo, hi; if (!QebHvs.Damage(c, a, SwallowKeys, out lo, out hi)) { lo = 0; hi = 0; }
            int uses = QebMx.Clamp(QebHvs.Num(c, a, "uses", 0), 0, 99), drain = QebMx.Clamp(QebHvs.Pct(c, a, "owner_drain_pct", 0), 0, 50);
            int wardPool = c.Scale(QebHvs.Num(c, a, "ally_ward_pool", 0)), wardTurns = QebMx.Clamp(QebHvs.Num(c, a, "ward_turns", 4), 1, 10);
            if (c.Facts != null) return c.Note("turns", turns, "pairs", pairs, "near", nearR, "damage", hi > 0 ? c.Span(lo, hi) : new QebSpan(0, 0), "uses", uses, "share", drain, "ward", QebHvs.Num(c, a, "ally_ward_pool", 0) > 0 ? wardPool : 0, "ward_turns", wardTurns);
            var k = QebSpawnFactory.Kind("fold-gate"); if (k == null) return QebHvs.Fail(c, "the fold cannot open.");
            Cell first, second;
            if (c.Second != null) { first = c.Cursor; second = c.Second; }
            else { second = c.Cursor ?? c.Origin; first = c.Origin; }
            var ca = GateCell(c, k, first, first == c.Origin ? nearR : 1, null);
            var cb = GateCell(c, k, second, 2, ca);
            if (ca == null || cb == null || ca == cb) return QebHvs.Fail(c, "there is no room for both gates.");
            // pair cap per technique: at the cap, this technique's gates close first
            QebMechanics.SpawnLive(actor, gates); int mine = 0;
            for (int i = 0; i < gates.Count; i++) if (QebSpawnFactory.KindOf(gates[i]) == k && gates[i].GetStringProperty(QebSpawnFactory.TechProp) == c.Tech.Id) mine++;
            if (mine / 2 >= pairs) for (int i = 0; i < gates.Count; i++) if (QebSpawnFactory.KindOf(gates[i]) == k && gates[i].GetStringProperty(QebSpawnFactory.TechProp) == c.Tech.Id) QebSpawnFactory.Expire(gates[i], true);
            gates.Clear();
            string why;
            var ga = QebSpawnFactory.Create(actor, "fold-gate", ca, turns, c.Policy, ref c.Budget, out why, c.Tech.Id);
            if (ga == null) return QebHvs.Fail(c, why ?? "the fold will not open.");
            var gb = QebSpawnFactory.Create(actor, "fold-gate", cb, turns, c.Policy, ref c.Budget, out why, c.Tech.Id);
            if (gb == null) { QebSpawnFactory.Expire(ga, true); return QebHvs.Fail(c, why ?? "the fold will not open."); }
            bool maw = QebHvs.Mode(c, a, "maw") || QebHvs.Num(c, a, "one_way", 0) > 0;
            string mode = QebHvs.Mode(c, a, "consecrated") ? "consecrated" : maw ? "maw" : "open";
            ga.AddPart(new QebPortalGate { PartnerID = gb.ID, Mode = mode, Mouth = true, Uses = uses, Low = c.Scale(lo), High = c.Scale(hi), Drain = drain, Policy = (int)c.Policy, Stage = c.Stage, Rank = c.Rank, Ward = wardPool, WardTurns = wardTurns });
            gb.AddPart(new QebPortalGate { PartnerID = ga.ID, Mode = mode, Mouth = !maw, Uses = uses, Low = c.Scale(lo), High = c.Scale(hi), Drain = drain, Policy = (int)c.Policy, Stage = c.Stage, Rank = c.Rank, Ward = wardPool, WardTurns = wardTurns });
            if (c.AtomIndex == 0) c.Message = c.Label + ": a fold opens between two points.";
            return 2;
        }
        // One transit (called from the gate part). Relocation rules and budget via QebMove (late bound by owner tech).
        internal static bool Transit(GameObject owner, GameObject gate, QebPortalGate g, GameObject mover, GameObject partner)
        {
            var pc = partner.CurrentCell; if (pc == null) return false;
            var tech = QebMechCatalog.Tech(gate.GetStringProperty(QebSpawnFactory.TechProp)); if (tech == null) return false;
            var c = QebMechanics.Begin(owner, tech, null, g.Stage, g.Rank, QebMechPhase.Reaction, QebMechFamily.Support);
            try
            {
                c.Policy = (QebPolicy)Math.Max(0, Math.Min(3, g.Policy));
                reserved.Clear(); reserved.Add(pc);
                bool friendly = mover == owner || QebWorld.Ally(owner, mover);
                var dest = QebMove.NearestFree(mover, pc, 2, null, reserved, c.Policy == QebPolicy.Indiscriminate);
                reserved.Clear();
                if (dest == null || QebSpawnFactory.KindAt(dest, "fold-gate") != null) return false;
                var from = mover.CurrentCell;
                if (QebMove.Teleport(c, mover, dest, !friendly) != null) return false;
                if (g.Mode == "maw" && g.High > 0 && mover != owner)
                {
                    int amt = ApexCombat.Roll(g.Low, g.High);
                    if (QebMx.React(owner, mover, "Physical", amt, c.Pen(4), "the fold's throat", c.Policy == QebPolicy.Protective ? QebPolicy.Discriminating : c.Policy, QebWorld.FamNone) && g.Drain > 0) QebVital.Heal(owner, owner, Math.Max(1, amt * g.Drain / 100));
                }
                if (g.Ward > 0 && friendly && c.Charge(QebCharge.Effects)) ApexCombat.Ward(owner, mover, "the lit door", "All", g.Ward, g.WardTurns);
                return from != mover.CurrentCell;
            }
            finally { QebMechanics.End(c); }
        }

        // ---------------- sever ----------------
        static readonly string[] SeverKeys = { "damage" }, AccusedKeys = { "accused_damage" }, UnaccusedKeys = { "hostile_unaccused_damage" }, SwallowKeys = { "swallow_damage" };
        static readonly string[] GappedKeys = { "gapped_per_hit", "gapped", "on_hit_gapped", "gapped.stacks_applied" };
        static readonly List<GameObject> severed = new List<GameObject>(48);
        internal static int Sever(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive) return 0;
            int lo, hi; bool weapon = false;
            string dtext = QebHvs.Text(c, a, "damage");
            if (dtext != null && dtext.IndexOf("roll", StringComparison.OrdinalIgnoreCase) >= 0) { weapon = true; lo = 1; hi = 4; }
            else if (!QebHvs.Damage(c, a, SeverKeys, out lo, out hi)) { lo = 3 + c.Stage; hi = 6 + 2 * c.Stage; }
            int pen = c.Pen(4); string type = QebHvs.ArmorRule(c, a, "Physical", true, ref pen);
            int mult = QebHvs.Pct(c, a, "accused_multiplier", 0);
            int gapped = QebMx.Clamp(QebHvs.First(c, a, GappedKeys, 0), 0, 4);
            bool accusedMode = QebHvs.Mode(c, a, "accused_in_sight");
            int cap = Math.Min(48, Math.Max(1, c.Cap)), n = 0, tl = 1 + c.Stage / 2, th = 2 + c.Stage; const int bleed = 4;
            int alo = 0, ahi = 0, ulo = 0, uhi = 0;
            if (accusedMode) { QebHvs.Damage(c, a, AccusedKeys, out alo, out ahi); QebHvs.Damage(c, a, UnaccusedKeys, out ulo, out uhi); }
            if (c.Facts != null)
                return accusedMode ? c.Note("accused", c.Span(alo, ahi), "others", uhi > 0 ? c.Span(ulo, uhi) : new QebSpan(0, 0), "stacks", gapped, "turns", gapped > 0 ? bleed : 0, "tick", c.Span(tl, th))
                    : c.Note("damage", weapon ? new QebSpan(0, 0) : c.Span(lo, hi), "accused_share", mult > 100 ? mult : 0, "stacks", gapped, "turns", gapped > 0 ? bleed : 0, "tick", gapped > 0 ? c.Span(tl, th) : new QebSpan(0, 0));
            severed.Clear();
            if (accusedMode) GatherSight(c, 12, cap);
            else { var list = c.AtomIndex == 0 ? c.Foes : c.Victims; for (int i = 0; i < list.Count && severed.Count < cap; i++) if (!severed.Contains(list[i])) severed.Add(list[i]); }
            for (int i = 0; i < severed.Count; i++)
            {
                var h = severed[i]; if (!QebMx.Harm(c, h)) continue;
                bool accused = QebNamedMark.Has(actor, h, "Accused") || QebNamedMark.Has(actor, h, "Indicted");
                int amt;
                if (accusedMode)
                {
                    if (accused && ahi > 0) amt = c.Roll(alo, ahi); else if (!accused && uhi > 0 && QebWorld.Hostile(actor, h)) amt = c.Roll(ulo, uhi); else continue;
                }
                else if (weapon) { int wp; amt = c.Scale(QebHvs.WeaponRoll(actor, out wp)) + XRL.Rules.Stat.Random(1, 4); }
                else amt = c.Roll(lo, hi);
                if (!accusedMode && accused && mult > 100) amt = amt * mult / 100;
                if (accused && (accusedMode || mult > 100)) QebNamedMark.Paid = h;
                int hurt; try { hurt = c.Strike(h, type, amt, pen); } finally { QebNamedMark.Paid = null; }
                if (hurt <= 0) continue;
                n++;
                if (gapped > 0 && ApexCombat.Alive(h) && c.Charge(QebCharge.Effects))
                {
                    bool capped;
                    QebAffliction.Add(h, actor, c.Tech.Id, "gapped", gapped, 6, bleed, 0, c.Scale(tl), c.Scale(th), "Shear", c.Stage, c.Rank, out capped);
                }
            }
            severed.Clear();
            return n;
        }
        // Visible creatures around the caster (accused_in_sight). Bounded: radius r, cap.
        static void GatherSight(QebMechContext c, int r, int cap)
        {
            var o = c.Origin; if (o == null) return; var z = o.ParentZone; bool player = c.Actor.IsPlayer();
            for (int dy = -r; dy <= r && severed.Count < cap; dy++)
                for (int dx = -r; dx <= r && severed.Count < cap; dx++)
                {
                    var cell = ApexGeo.At(z, o.X + dx, o.Y + dy); if (cell == null || cell == o) continue;
                    if (player ? !cell.IsVisible() : !ApexGeo.Clear(o, cell)) continue;
                    foreach (var h in ApexCombat.Creatures(cell, c.Actor)) if (severed.Count < cap && !severed.Contains(h)) severed.Add(h);
                }
        }

        // ---------------- reach-strike ----------------
        internal static int ReachStrike(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction || QebHvs.Law(c)) return 0;
            int turns = QebMx.Clamp(QebHvs.First(c, a, TurnKeys, 5), 1, 20);
            int reach = QebMx.Clamp(QebHvs.Num(c, a, "reach", 3), 2, 6);
            int heal = QebMx.Clamp(QebHvs.Pct(c, a, "on_hit_heal_pct", 0), 0, 50), gap = QebMx.Clamp(QebHvs.Num(c, a, "on_hit_gapped", 0), 0, 3);
            int charges = QebMx.Clamp(QebHvs.Num(c, a, "charges", turns), 1, 20);
            if (c.Facts != null) return c.Note("reach", reach, "turns", turns, "charges", charges, "share", heal, "gapped", gap);
            if (!c.Charge(QebCharge.Effects)) return QebHvs.Fail(c, "the working is spent for now.");
            if (!QebReachEdge.Grant(actor, c.Tech.Id, turns, charges, reach, heal, gap, c.Stage, c.Rank, (int)c.Family)) return QebHvs.Fail(c, "the edge will not lengthen.");
            if (c.AtomIndex == 0) c.Message = c.Label + ": your edge reaches " + reach + " cells for " + turns + " turns.";
            return 1;
        }
        // One reach cut, from the effect's activated ability. Kernel Strike with the natural weapon's dice; LOS required.
        internal static bool Cut(GameObject actor, QebReachEdge e)
        {
            var tech = QebMechCatalog.Tech(e.Source); if (tech == null) return false;
            var c = QebMechanics.Begin(actor, tech, null, e.Stage, e.Rank, QebMechPhase.Cast, (QebMechFamily)Math.Max(0, Math.Min(5, e.Family)));
            try
            {
                c.Policy = QebPolicy.Precise;
                var o = c.Origin; if (o == null) return false;
                Cell cell;
                if (actor.IsPlayer())
                    cell = QebMove.PickCell(c, "reach cut", e.Reach, cur => cur == null || cur == o ? "choose a creature." : ApexGeo.Dist(o, cur) > e.Reach ? "choose a creature within " + e.Reach + "." : !ApexGeo.Clear(o, cur) ? "choose a creature in clear line." : QebMove.CreatureOn(actor, cur) == null ? "choose a creature." : null);
                else { var t0 = actor.Brain == null ? null : actor.Brain.Target; cell = t0 == null ? null : t0.CurrentCell; }
                if (cell == null || ApexGeo.Dist(o, cell) > e.Reach || !ApexGeo.Clear(o, cell)) return false;
                var h = QebMove.CreatureOn(actor, cell); if (h == null || !QebWorld.Affects(actor, h, QebPolicy.Precise) || QebWorld.Ally(actor, h)) return false;
                int pen; int amt = QebHvs.WeaponRoll(actor, out pen);
                int dealt = c.Strike(h, "Physical", c.Scale(amt), c.Pen(4 + pen));
                if (dealt > 0)
                {
                    if (e.HealPct > 0) QebVital.Heal(actor, actor, Math.Max(1, dealt * e.HealPct / 100));
                    if (e.Gapped > 0 && ApexCombat.Alive(h) && c.Charge(QebCharge.Effects)) { bool capped; QebAffliction.Add(h, actor, e.Source, "gapped", e.Gapped, 6, 4, 0, c.Scale(1 + c.Stage / 2), c.Scale(2 + c.Stage), "Shear", c.Stage, c.Rank, out capped); }
                }
                actor.UseEnergy(1000, "Physical Skill");
                return true;
            }
            finally { QebMechanics.End(c); }
        }
    }
}

namespace XRL.World.Parts
{
    using QudEvolutionBenchmark;

    // Gate side of `portal` (section 4.13): on a fold-gate spawn. A creature that enters the gate's cell is folded to a
    // free cell next to the partner gate (never onto a gate: no chaining), once per creature per turn, through QebMove
    // (Relocations budget, reality-distortion honoured). consecrated: only the owner and its allies pass; a hostile that
    // steps on it is Named instead. maw: one way (mouth -> exit), the swallowed creature takes the throat packet.
    [Serializable]
    public class QebPortalGate : IPart
    {
        public int Schema = 1;
        public string PartnerID = "", Mode = "open";
        public bool Mouth = true;
        public int Uses, Low, High, Drain, Policy = 1, Stage, Rank = 1, Ward, WardTurns = 4;
        public override bool WantEvent(int ID, int cascade) { return ID == ObjectEnteredCellEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(ObjectEnteredCellEvent E)
        {
            var me = ParentObject; var mover = E.Object;
            if (me == null || mover == null || mover == me || mover.Brain == null || !Mouth || QebWorld.Busy || !ApexCombat.Alive(mover)) return base.HandleEvent(E);
            try
            {
                var owner = QebSpawnFactory.OwnerOf(me); if (owner == null) return base.HandleEvent(E);
                var partner = QebMx.Find(me, PartnerID); if (partner == null || !QebWorld.Valid(partner)) return base.HandleEvent(E);
                bool friendly = mover == owner || QebWorld.Ally(owner, mover);
                if (!friendly)
                {
                    if (Mode == "consecrated") { QebNamedMark.Grant(mover, owner, me.GetStringProperty(QebSpawnFactory.TechProp), "Named", 5, 20); return base.HandleEvent(E); }
                    if (Policy != (int)QebPolicy.Indiscriminate) return base.HandleEvent(E);   // a hostile is refused unless Indiscriminate
                }
                if (!QebMechanics.Gate(owner, QebMechanics.KMove, mover, 1, 0x7A)) return base.HandleEvent(E);   // one transit per creature per turn
                if (QebSpace.Transit(owner, me, this, mover, partner) && Uses > 0 && --Uses <= 0) { QebSpawnFactory.Expire(partner, true); QebSpawnFactory.Expire(me, true); }
            }
            catch (Exception ex) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB portal gate failed: " + ex.Message); }
            return base.HandleEvent(E);
        }
    }
}

namespace XRL.World.Effects
{
    using QudEvolutionBenchmark;

    // C-EFFECT (owner): the seam ring that moves with its owner (barrier modes moves_with_owner / self). On every move the
    // group's fields are re-hung on the free rim cells around the owner (ForceBubble pattern); a field with no free cell
    // expires. Ends when its fields are gone. Removed on evolution (QebMechFx self-cast).
    [Serializable]
    public class QebSeamHem : QebMechFx
    {
        public int Group, Radius = 1;
        static readonly List<GameObject> fields = new List<GameObject>(24);
        static readonly List<Cell> free = new List<Cell>(24);
        public QebSeamHem() { DisplayName = "{{B|hemmed}}"; Duration = 1; }
        public static bool Grant(GameObject owner, string source, int group, int radius, int turns)
        {
            var old = Find<QebSeamHem>(owner, null); if (old != null) owner.RemoveEffect(old);
            var e = new QebSeamHem { Group = group, Radius = Math.Max(1, Math.Min(3, radius)) };
            e.Bind(owner, source, false); e.Duration = Math.Max(1, turns);
            return owner.ApplyEffect(e, owner);
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "A ring of folded space travels with you."; }
        public override bool WantEvent(int ID, int cascade) { return ID == EnteredCellEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(EnteredCellEvent E)
        {
            if (Duration > 0 && Object != null && !QebWorld.Busy) { try { Rehang(); } catch (Exception ex) { MetricsManager.LogWarning("QEB seam hem failed: " + ex.Message); } }
            return base.HandleEvent(E);
        }
        void Rehang()
        {
            var o = Object; var here = o.CurrentCell; if (here == null) return;
            QebField.CollectGroup(o, Group, fields);
            if (fields.Count == 0) { Duration = 0; return; }
            free.Clear(); var z = here.ParentZone; int r = Radius;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (!QebDomain.OnRim(dx, dy, r)) continue;
                    var cell = ApexGeo.At(z, here.X + dx, here.Y + dy); if (cell == null) continue;
                    bool ours = false; var objs = cell.Objects;
                    for (int i = 0, n = objs.Count; i < n; i++) if (fields.Contains(objs[i])) { ours = true; break; }
                    if (ours) continue;
                    if (QebField.Refusal(o, cell, here) == 0) free.Add(cell);
                }
            for (int i = 0; i < fields.Count; i++)
            {
                var f = fields[i]; var fc = f.CurrentCell;
                if (fc != null && fc.ParentZone == z && QebDomain.OnRim(fc.X - here.X, fc.Y - here.Y, r)) continue;   // still on the rim
                if (free.Count == 0) { var t = f.GetPart<XRL.World.Parts.Temporary>(); if (t != null) t.Expire(true); else f.Obliterate(null, true); continue; }
                var to = free[free.Count - 1]; free.RemoveAt(free.Count - 1);
                f.RemoveFromContext(); to.AddObject(f);
                if (f.CurrentCell != to) f.Obliterate(null, true);
            }
            fields.Clear(); free.Clear();
        }
        public override void Remove(GameObject obj) { if (obj != null) QebField.ExpireGroup(obj, Group); base.Remove(obj); }
    }

    // C-EFFECT `pocket` (section 4.13): held by the pocket (QebRooted is applied beside it), crushed each turn (deferred
    // QebWorld.Strike through QebMx.React), the owner drinks drain% of each crush, and damage from anyone but the owner is
    // halved while folded away (the shield of the mass mode). Ends with the owner (G-ZONE) or at Duration.
    [Serializable]
    public class QebPocketed : QebMechFx
    {
        public int Low, High, Pen, Drain, Policy = 1, Stage, Rank = 1; public string Type = "Physical";
        public QebPocketed() { DisplayName = "{{m|pocketed}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, int turns, int lo, int hi, string type, int pen, int drain, QebPolicy policy, int stage, int rank)
        {
            var old = Find<QebPocketed>(h, null);
            if (old != null) { old.Renew(caster, source); old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new QebPocketed { Low = Math.Max(0, lo), High = Math.Max(Math.Max(0, lo), hi), Type = type ?? "Physical", Pen = pen, Drain = drain, Policy = (int)(policy == QebPolicy.Protective ? QebPolicy.Discriminating : policy), Stage = stage, Rank = rank };
            e.Bind(caster, source, false); e.Duration = Math.Max(1, Math.Min(8, turns));
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_DIMENSIONAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Folded into a pocket of space" + (High > 0 ? ": crushed for " + Low + "-" + High + " each turn" : "") + "; harm from outside is halved."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || ID == BeforeTookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Duration > 0)
            {
                var c = LiveCaster;
                if (c == null) Duration = 0;
                else if (High > 0 && QebMx.TickCharge(QebCharge.Damage, Object))
                {
                    var scope = QebScale.Enter(Stage, Rank);
                    try
                    {
                        int amt = ApexCombat.Roll(Low, High);
                        if (QebMx.React(c, Object, Type, amt, Pen, "the pocket", (QebPolicy)Math.Max(0, Math.Min(2, Policy)), QebWorld.FamNone) && Drain > 0) QebVital.Heal(c, c, Math.Max(1, amt * Drain / 100));
                    }
                    finally { QebScale.Exit(scope); }
                }
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            if (Duration > 0 && E.Damage != null && E.Damage.Amount > 1 && (E.Actor == null || E.Actor.ID != CasterID)) E.Damage.Amount = E.Damage.Amount / 2;
            return base.HandleEvent(E);
        }
    }

    // C-EFFECT with charges `reach-strike` (section 4.13): grants the "reach cut" activated ability while it lasts; each use
    // is one kernel Strike with the natural weapon's dice at up to Reach cells (LOS), then on-hit heal and Gapped. The
    // ability is found by command (no GUID saved) and removed with the effect.
    [Serializable]
    public class QebReachEdge : QebMechFx
    {
        public const string Command = "QebReachCut";
        public int Charges = 1, Reach = 3, HealPct, Gapped, Stage, Rank = 1, Family;
        public QebReachEdge() { DisplayName = "{{m|reaching edge}}"; Duration = 1; }
        public static bool Grant(GameObject o, string source, int turns, int charges, int reach, int heal, int gap, int stage, int rank, int family)
        {
            var old = Find<QebReachEdge>(o, null);
            if (old != null) { old.Duration = Math.Max(old.Duration, turns); old.Charges = Math.Max(old.Charges, charges); old.Reach = reach; return true; }
            var e = new QebReachEdge { Charges = charges, Reach = reach, HealPct = heal, Gapped = gap, Stage = stage, Rank = rank, Family = family };
            e.Bind(o, source, false); e.Duration = Math.Max(1, turns);
            return o.ApplyEffect(e, o);
        }
        public static void RemoveFrom(GameObject o) { var e = Find<QebReachEdge>(o, null); if (e != null) o.RemoveEffect(e); }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Your edge cuts creatures up to " + Reach + " cells away (" + Charges + " cut" + (Charges == 1 ? "" : "s") + " left)."; }
        public override void Applied(GameObject obj)
        {
            if (obj != null && (obj.ActivatedAbilities == null || obj.ActivatedAbilities.GetAbilityByCommand(Command) == null))
                obj.AddActivatedAbility("Reach Cut", Command, "Mutations", "Cut a creature within reach with your natural edge.", "\u0010", AIDisable: true, UITileDefault: QebTint.Ability(QebTint.Bare(Command, null)));
            base.Applied(obj);
        }
        public override void Remove(GameObject obj)
        {
            var aa = obj == null ? null : obj.ActivatedAbilities; var entry = aa == null ? null : aa.GetAbilityByCommand(Command);
            if (entry != null) { var id = entry.ID; obj.RemoveActivatedAbility(ref id); }
            base.Remove(obj);
        }
        public override void Register(GameObject Object, IEventRegistrar Registrar) { Registrar.Register(Command); base.Register(Object, Registrar); }
        public override bool FireEvent(Event E)
        {
            if (E.ID == Command && Duration > 0 && Charges > 0 && Object != null)
            {
                bool cut = false;
                try { cut = QebSpace.Cut(Object, this); } catch (Exception ex) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB reach cut failed: " + ex.Message); }
                if (cut && --Charges <= 0) Duration = 0;
                return false;
            }
            return base.FireEvent(E);
        }
    }
}
