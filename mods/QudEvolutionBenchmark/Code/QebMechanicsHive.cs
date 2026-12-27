using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;

// =====================================================================================================================
// v0.5.0 M4c-hive-void-space: MECHANICS_LIBRARY.md section 4.11 (QebMechanicsHive). Canonical ids: hive.collective,
// hive.shared-sight, hive.comb, hive.converge, hive.assimilate, hive.lattice, hive.bore, hive.coalesce, hive.edict,
// hive.reknit, hive.sacrifice, hive.carry.
//
// Drones are the owner's QEB spawns of group "drones" (QebSpawnFactory kind "drone", owner-keyed ExistenceSupport,
// same zone only). Every hive id reads them through QebHive.Drones (bounded by the 24-spawn registry cap).
// Native basis (decompile of build 2.0.211.57; VERIFIED_LOCAL):
//   Brain.Target getter/setter (XRL.World/Brain.cs:512-545): converge retarget (the library's HYPOTHESIS is now
//     VERIFIED_LOCAL as a settable property; whether the AI keeps the hint is a game test).
//   "AttackerAfterDamage" string event on the attacker with Defender/Weapon (XRL.World.Parts/Combat.cs:1499-1509): Bound
//     (edict) and the Bore bite (natural weapons: GameObject.IsNatural).
//   Paralyzed(int Duration, int SaveTarget) (XRL.World.Effects/Paralyzed.cs). AddLight through QebMechLight.
//   BeforeTookDamageEvent (collective share, Bore vulnerability), BeforeBeginTakeActionEvent (per-turn pulses).
// State (section 1.4): QebHivePulse (NEW C-EFFECT on the core, one per innate/technique source: collective, sight,
//   comb, carry), QebSignalled (C-EFFECT on the target), QebLattice (C-EFFECT on the core holding virtual nodes as a
//   string), QebBores (C-EFFECT on the core), QebBound (C-EFFECT on the target). Drones lost in this zone: core int
//   property qeb.hive.lost (cap 6). All new classes carry Schema (QebMechFx); no existing saved class changes.
// Guards: G-DEPTH (QebMx.React for every packet raised inside a damage dispatch; family 1 for the shared wound, family 4
//   for bursts), G-POL/G-PROT through QebWorld.Strike and QebMx.Harm, Spawns budget through QebSpawnFactory.Create,
//   Effects budget for marks, once-per-turn ledgers (C-LEDGER KMove/KAfflict), DL-05 exclusions (important, the
//   original player body, the player party) for assimilation, cleanup by the QebMechFx evolve sweep plus the hooks below.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public sealed class QebHiveModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("hive.collective", QebHive.Collective, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("hive.shared-sight", QebHive.SharedSight, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("hive.comb", QebHive.Comb, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("hive.carry", QebHive.Carry, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("hive.converge", QebHive.Converge, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes);
            QebMechanics.Register("hive.assimilate", QebHive.Assimilate, QebMechFlags.Harmful | QebMechFlags.Spawns | QebMechFlags.Notes, null, QebHive.AssimilateCheck);
            QebMechanics.Register("hive.lattice", QebHive.Lattice, QebMechFlags.Harmful | QebMechFlags.Notes, QebHive.LatticeShape, QebHive.LatticeCheck);
            QebMechanics.Register("hive.bore", QebHive.Bore, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes, null, QebHive.BoreCheck);
            QebMechanics.Register("hive.coalesce", QebHive.Coalesce, QebMechFlags.Beneficial | QebMechFlags.Notes, null, QebHive.CoalesceCheck);
            QebMechanics.Register("hive.edict", QebHive.Edict, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("hive.reknit", QebHive.Reknit, QebMechFlags.Beneficial | QebMechFlags.Spawns | QebMechFlags.Notes, null, QebHive.ReknitCheck);
            QebMechanics.Register("hive.sacrifice", QebHive.Sacrifice, QebMechFlags.Harmful | QebMechFlags.Notes, null, QebHive.SacrificeCheck);
            QebMechanics.AddHook(QebMechHookKind.ZoneChange, QebHive.OnZone);
            QebMechanics.AddHook(QebMechHookKind.Death, QebHive.OnDeath);
            QebMechanics.AddHook(QebMechHookKind.Evolve, QebHive.OnEvolve);
        }
    }

    public static class QebHive
    {
        public const string LostProp = "qeb.hive.lost", SignalProp = "qeb.hive.signal", Brood = "Brood";
        public const int MaxLost = 6;
        internal static void OnZone(GameObject o) { if (o == null) return; o.RemoveIntProperty(LostProp); o.RemoveStringProperty(SignalProp); }
        internal static void OnDeath(GameObject o) { if (o == null) return; o.RemoveIntProperty(LostProp); o.RemoveStringProperty(SignalProp); }
        internal static void OnEvolve(GameObject o) { if (o != null) o.RemoveStringProperty(SignalProp); }   // own effects: QebMechFx evolve sweep

        // ---------------- registry readers ----------------
        static readonly List<GameObject> spawnTmp = new List<GameObject>(24);
        // Live drones of `owner` in its zone, optionally within r of `near`. `into` is cleared. Bounded by the spawn cap.
        public static int Drones(GameObject owner, List<GameObject> into, Cell near, int r)
        {
            into.Clear(); if (owner == null) return 0; var z = owner.CurrentZone; if (z == null) return 0;
            QebMechanics.SpawnLive(owner, spawnTmp);
            for (int i = 0; i < spawnTmp.Count; i++)
            {
                var o = spawnTmp[i]; var oc = o.CurrentCell;
                if (o.Brain == null || oc == null || oc.ParentZone != z || !ApexCombat.Alive(o) || QebSpawnFactory.Group(o) != "drones") continue;
                if (near != null && r >= 0 && ApexGeo.Dist(near, oc) > r) continue;
                into.Add(o);
            }
            spawnTmp.Clear(); return into.Count;
        }
        public static bool IsDrone(GameObject owner, GameObject o) { return o != null && QebSpawnFactory.IsOwn(owner, o) && QebSpawnFactory.Group(o) == "drones"; }
        // A daughter shape from what the creature was (mother.s / mother.u): quick or ranged -> lancer, armoured -> warden,
        // a mind -> seer, else a kin-mote.
        static string Variant(GameObject h)
        {
            if (h == null) return "kinmote";
            if (h.Stat("Ego") >= 22 || h.Stat("Intelligence") >= 22) return "seer";
            if (h.Stat("AV") >= 8) return "warden";
            if (h.Stat("Agility") >= 22 || h.HasPart<MissileWeapon>()) return "lancer";
            return "kinmote";
        }
        static readonly List<Cell> place = new List<Cell>(8);
        // One drone on a free cell within r of `center` (Spawns budget, group/total caps through the factory).
        public static GameObject Bud(GameObject owner, Cell center, int r, string variant, string techId, QebPolicy policy, ref QebBudget b, out string reason)
        {
            reason = null; var k = QebSpawnFactory.Kind("drone"); if (k == null || center == null) { reason = "no drone kind."; return null; }
            var z = center.ParentZone;
            for (int d = 0; d <= Math.Max(0, Math.Min(4, r)); d++)
                for (int dy = -d; dy <= d; dy++)
                    for (int dx = -d; dx <= d; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != d) continue;
                        var cell = ApexGeo.At(z, center.X + dx, center.Y + dy); if (cell == null) continue;
                        if (QebSpawnFactory.PlaceRefusal(owner, k, cell, center, null) != 0) continue;
                        return QebSpawnFactory.Create(owner, "drone", cell, k.Turns, policy == QebPolicy.Protective ? QebPolicy.Discriminating : policy, ref b, out reason, techId, variant);
                    }
            reason = "there is no room for a drone."; return null;
        }
        public static int Lost(GameObject owner) { return owner == null ? 0 : QebMx.Clamp(owner.GetIntProperty(LostProp, 0), 0, MaxLost); }
        public static void LostAdd(GameObject owner, int n) { if (owner != null && n != 0) { int v = QebMx.Clamp(Lost(owner) + n, 0, MaxLost); if (v == 0) owner.RemoveIntProperty(LostProp); else owner.SetIntProperty(LostProp, v); } }

        // "DC 13+S", "DC 14/15/16/17/18 by rank", "DC 18" -> int; def when absent. Allocation-free.
        internal static int Dc(QebMechContext c, string s, int def)
        {
            if (s == null) return def; int at = s.IndexOf("DC", StringComparison.Ordinal); if (at < 0) return def;
            return After(c, s, at + 2, def);
        }
        // The integer (or "/"-separated rank list, or "+S" stage form) starting at s[i].
        internal static int After(QebMechContext c, string s, int i, int def)
        {
            int n = s.Length; while (i < n && (s[i] == ' ' || s[i] == '+')) i++;
            if (i >= n || s[i] < '0' || s[i] > '9') return def;
            int want = QebMx.Clamp(c.Rank - 1, 0, 5), idx = 0, v = 0, pick = def;
            while (i < n)
            {
                v = 0; bool any = false; while (i < n && s[i] >= '0' && s[i] <= '9' && v < 100000) { v = v * 10 + (s[i++] - '0'); any = true; }
                if (!any) break;
                if (idx <= want) pick = v;
                if (i < n && s[i] == '/') { i++; idx++; continue; }
                break;
            }
            if (idx == 0 && i + 1 < n && s[i] == '+' && s[i + 1] == 'S') pick += c.Stage;
            return pick;
        }

        // ---------------- innates: per-turn pulses on the core ----------------
        static QebHivePulse Pulse(QebMechContext c, string role, int turns)
        {
            var p = QebMechFx.Find<QebHivePulse>(c.Actor, c.Tech.Id);
            if (p == null)
            {
                p = new QebHivePulse { Role = role };
                p.Bind(c.Actor, c.Tech.Id, turns <= 0);
                if (turns > 0) p.Duration = turns;
                if (!c.Actor.ApplyEffect(p, c.Actor)) return null;
                p = QebMechFx.Find<QebHivePulse>(c.Actor, c.Tech.Id);
            }
            else if (turns > 0 && !p.Passive) p.Duration = Math.Max(p.Duration, turns);
            if (p != null) { p.Role = role; p.Stage = c.Stage; p.Rank = c.Rank; }
            return p;
        }
        static bool Own(QebMechContext c) { return c.Phase == QebMechPhase.Passive || c.AtomIndex == 0 || c.Phase == QebMechPhase.UltimateFront; }

        internal static int Collective(QebMechContext c, QebMechAtom a)
        {
            if (c.Actor == null && c.Facts == null || !Own(c)) return 0;
            if (c.Phase == QebMechPhase.UltimateFront && c.Beat > 0) return 0;
            bool innate = c.Phase == QebMechPhase.Passive;
            int pct = innate ? QebHvs.Pct(c, a, "shared_wound_fraction_by_stage", QebHvs.Pct(c, a, "share_pct", 20)) : QebHvs.Pct(c, a, "shared_wound_fraction", QebHvs.Pct(c, a, "share_pct", 50));
            int turns = innate ? 0 : QebMx.Clamp(QebHvs.Num(c, a, "duration", 8), 1, 20);
            pct = QebMx.Clamp(pct, 0, innate ? 50 : 80);   // at most 50% of the core's damage is shared, 80% for the time of the ultimate that says so
            int link = QebMx.Clamp(QebHvs.Num(c, a, "link_range", 8 + c.Stage), 1, 16), sever = QebMx.Clamp(QebHvs.Num(c, a, "severance_damage", 1 + c.Stage), 0, 12), ward = innate ? 0 : QebHvs.Num(c, a, "brood_ward", 0);
            if (c.Facts != null) return c.Note("share", pct, "turns", turns, "link", link, "sever", sever, "ward", ward > 0 ? c.Scale(ward) : 0);
            var p = Pulse(c, "collective", turns); if (p == null) return 0;
            p.Share = pct; p.Link = link; p.Sever = sever;
            if (!innate)
            {
                if (ward > 0) { var d = droneA; Drones(c.Actor, d, null, -1); for (int i = 0; i < d.Count; i++) if (c.Charge(QebCharge.Effects)) ApexCombat.Ward(c.Actor, d[i], c.Label, "All", c.Scale(ward), turns); d.Clear(); }
            }
            return 1;
        }
        internal static int SharedSight(QebMechContext c, QebMechAtom a)
        {
            if (c.Actor == null && c.Facts == null || !Own(c) || QebHvs.Law(c)) return 0;
            bool innate = c.Phase == QebMechPhase.Passive;
            int turns = innate ? 0 : QebMx.Clamp(QebHvs.Num(c, a, "duration_by_rank", QebHvs.Num(c, a, "duration", 10)), 1, 30);
            int sight = QebMx.Clamp(QebHvs.Num(c, a, "radius", 2), 1, 4), bonus = innate ? 0 : 10;
            if (c.Facts != null) return c.Note("sight", sight, "turns", turns, "bonus", bonus);
            var p = Pulse(c, "sight", turns); if (p == null) return 0;
            p.Radius = sight; p.Bonus = bonus;
            if (!innate) p.Tick(true);
            return 1;
        }
        internal static int Comb(QebMechContext c, QebMechAtom a)
        {
            if (c.Actor == null && c.Facts == null || c.Phase != QebMechPhase.Passive) return 0;   // innate only (JSON: settle territory)
            int settle = QebMx.Clamp(QebHvs.Num(c, a, "settle_turns", 5), 1, 20), still = QebMx.Clamp(QebHvs.Num(c, a, "settle_radius", 3), 0, 6), reach = QebMx.Clamp(QebHvs.Num(c, a, "radius", 3 + c.Stage), 1, 8);
            int av = QebMx.Clamp(QebHvs.Num(c, a, "inside.drone_av", 2), 0, 6), dv = c.Stage >= 3 ? 2 : 1;
            if (c.Facts != null) return c.Note("settle", settle, "still", still, "reach", reach, "av", av, "dv", dv);
            var p = Pulse(c, "comb", 0); if (p == null) return 0;
            p.SettleTurns = settle; p.SettleRadius = still; p.Radius = reach; p.DroneAv = av; p.HostileDv = dv;
            return 1;
        }
        internal static int Carry(QebMechContext c, QebMechAtom a)
        {
            if (c.Facts != null) return c.Note();
            if (c.Actor == null || c.Phase != QebMechPhase.Passive) return 0;   // innate only (JSON: brood folds through zone changes)
            return Pulse(c, "carry", 0) != null ? 1 : 0;
        }

        // ---------------- hive.converge ----------------
        static readonly List<GameObject> droneA = new List<GameObject>(24), droneB = new List<GameObject>(24), targets = new List<GameObject>(48);
        static readonly int[] packets = new int[48], landed = new int[48];
        static readonly string[] ReachKeys = { "drone_reach_by_rank", "drone_reach", "reach_by_rank", "reach" };
        static readonly string[] CapKeys = { "max_packets_on_target_by_rank", "max_packets_per_target_by_rank", "max_packets_per_target_S0", "packets_per_target" };
        static readonly string[] HolyKeys = { "holy_bonus_by_rank" };
        internal static int Converge(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            int reach = QebMx.Clamp(QebHvs.First(c, a, ReachKeys, 6), 1, 12);
            int cap = QebMx.Clamp(QebHvs.First(c, a, CapKeys, 2 + c.Stage / 2), 1, 8);
            int drill = QebHvs.Num(c, a, "drill_bonus_by_rank", 0), flat = c.Rank / 5 + Math.Max(0, drill);
            int scent = QebHvs.Pct(c, a, "scent_marked_bonus", 25);
            int hlo = 0, hhi = 0; QebHvs.Damage(c, a, HolyKeys, out hlo, out hhi);
            if (c.Facts != null) return c.Note("reach", reach, "bites", cap, "bonus", flat, "scent", scent, "holy", hhi > 0 ? c.Span(hlo, hhi) : new QebSpan(0, 0));
            targets.Clear();
            if (c.Tech.Params.Has("aggressors_only")) Aggressors(c, reach);
            else if (c.Target != null && c.Target != actor && QebMx.Harm(c, c.Target)) targets.Add(c.Target);
            else { var list = c.AtomIndex == 0 ? c.Foes : c.Victims; for (int i = 0; i < list.Count && targets.Count < 48; i++) if (QebMx.Harm(c, list[i], true)) targets.Add(list[i]); }
            if (targets.Count == 0) return QebHvs.Fail(c, "choose a hostile your brood can reach.");
            bool spill = QebHvs.Text(c, a, "spill") != null, retarget = c.Phase == QebMechPhase.Cast;
            string type = c.DamageType(a); int pen = c.Pen(4);
            Drones(actor, droneA, null, -1);
            for (int i = 0; i < targets.Count; i++) { packets[i] = 0; landed[i] = 0; }
            int n = 0;
            for (int d = 0; d < droneA.Count && d < 16; d++)
            {
                var dr = droneA[d]; var dc = dr.CurrentCell; if (dc == null) continue;
                // nearest listed target within reach with a clear line and room under its packet cap
                int best = -1, bd = int.MaxValue;
                for (int i = 0; i < targets.Count; i++)
                {
                    var h = targets[i]; var hc = h.CurrentCell; if (hc == null || packets[i] >= cap || !ApexCombat.Alive(h)) continue;
                    int dist = ApexGeo.Dist(dc, hc); if (dist > reach || dist >= bd || (dist > 1 && !ApexGeo.Clear(dc, hc))) continue;
                    best = i; bd = dist;
                }
                GameObject victim = null;
                if (best >= 0) { victim = targets[best]; packets[best]++; }
                else if (spill && targets[0].CurrentCell != null && ApexGeo.Dist(dc, targets[0].CurrentCell) <= reach)
                    victim = QebHvs.Nearest(actor, targets[0].CurrentCell, 1, true, targets[0]);
                if (victim == null) continue;
                int wp; int amt = c.Scale(QebHvs.WeaponRoll(dr, out wp)) + flat + (hhi > 0 ? c.Roll(hlo, hhi) : 0);
                if (scent > 0 && (QebMechanics.MarkOf(actor, victim) > 0 || QebNamedMark.Has(actor, victim, "Witnessed"))) amt += amt * scent / 100;
                int dealt = QebWorld.Strike(dr, victim, type, amt, pen + wp, c.Label, c.Policy, ref c.Budget, QebWorld.FamNone);
                if (dealt > 0) { n++; c.Dealt += dealt; if (!c.Struck.Contains(victim)) c.Struck.Add(victim); if (best >= 0) landed[best]++; }
                if (retarget && dr.Brain != null && ApexCombat.Alive(victim) && QebWorld.Hostile(actor, victim)) dr.Brain.Target = victim;
            }
            droneA.Clear();
            BlindPacked(c, a);
            if (retarget && targets.Count > 0 && ApexCombat.Alive(targets[0]) && c.Charge(QebCharge.Effects)) QebSignalled.Grant(targets[0], actor, c.Tech.Id, 3);
            targets.Clear();
            if (n == 0 && c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast) c.Message = c.Label + ": no drone has a clear line to bite.";
            return Math.Max(n, 0);
        }

        // `aggressors_only` (swarm.holy signature, v0.9.4): the hostiles that are after the caster or its kin right now, or that the ledger names,
        // and that a drone can reach in a clear line. The row aims at nothing, so without this it never had a target.
        static void Aggressors(QebMechContext c, int reach)
        {
            Drones(c.Actor, droneA, null, -1);
            foreach (var d in droneA)
                for (int dy = -reach; dy <= reach; dy++)
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        var cell = ApexGeo.At(d.CurrentCell.ParentZone, d.CurrentCell.X + dx, d.CurrentCell.Y + dy); if (cell == null) continue;
                        foreach (var h in ApexCombat.Creatures(cell, c.Actor))
                            if (targets.Count < 48 && !targets.Contains(h) && QebMx.Harm(c, h, true) && (QebLedger.Recorded(c.Actor, h) || Hunts(c.Actor, h)) && (Math.Max(Math.Abs(dx), Math.Abs(dy)) <= 1 || ApexGeo.Clear(d.CurrentCell, cell))) targets.Add(h);
                    }
            droneA.Clear();
        }
        static bool Hunts(GameObject actor, GameObject h) { var t = h.Brain == null ? null : h.Brain.Target; return t != null && (t == actor || QebSpawnFactory.IsOwn(actor, t) || QebWorld.Ally(actor, t)); }

        // M4-followups: the holy signature's `blind` ("native Blind 1 turn on a target that takes 3+ packets"): every listed
        // target that took at least `blind_packets` landed drone packets this resolution (prose "takes N+", default 3) is
        // Blinded for `blind_turns` (prose "Blind N turn", default 1). Native XRL.World.Effects.Blind(int Duration)
        // (Effects/Blind.cs:14); never stacks (skipped when already Blind); Effects budget per grant. Reads `targets`
        // and `landed` before Converge clears them; allocation-free (prose parsed in place).
        static void BlindPacked(QebMechContext c, QebMechAtom a)
        {
            string s = QebHvs.Text(c, a, "blind"); if (s == null) return;
            int need = QebMx.Clamp(NumAfter(s, "takes ", QebHvs.Num(c, a, "blind_packets", 3)), 1, 8);
            int turns = QebMx.Clamp(NumAfter(s, "Blind ", QebHvs.Num(c, a, "blind_turns", 1)), 1, 10);
            for (int i = 0; i < targets.Count; i++)
            {
                var h = targets[i]; if (landed[i] < need || !ApexCombat.Alive(h) || h.HasEffect<XRL.World.Effects.Blind>() || !QebMx.Harm(c, h)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                h.ApplyEffect(new XRL.World.Effects.Blind(turns), c.Actor);
            }
        }
        // The integer right after `word` in prose ("takes 3+ packets" -> 3); def when absent.
        static int NumAfter(string s, string word, int def)
        {
            int at = s.IndexOf(word, StringComparison.Ordinal); if (at < 0) return def;
            int i = at + word.Length, v = 0; bool any = false;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9' && v < 1000) { v = v * 10 + (s[i++] - '0'); any = true; }
            return any ? v : def;
        }

        // ---------------- hive.assimilate ----------------
        static readonly string[] AssimReach = { "reach_by_rank", "reach" };
        static readonly string[] Threshold = { "hp_threshold_pct_by_rank", "living.hp_threshold_pct" };
        static readonly string[] OnSave = { "on_save_damage_by_rank", "living.on_save", "on_save" };
        static readonly List<GameObject> corpses = new List<GameObject>(4);
        // M7 (run mech-a4): what an explicit cast will find, asked before the cast (no save rolled, nothing spent): the
        // creature under the cursor by the handler's own rules, else a corpse within reach. Before, the picker took any
        // creature and "nothing within reach can be folded in." appeared only after confirming.
        internal static string AssimilateCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            var actor = c.Actor; var o = c.Origin; if (a.Index != 0 || actor == null || o == null || c.Phase != QebMechPhase.Cast) return null;
            int reach = QebMx.Clamp(QebHvs.Text(c, a, "reach") == "adjacent" ? 1 : QebHvs.First(c, a, AssimReach, 1), 1, 3);
            int pct = QebMx.Clamp(QebHvs.First(c, a, Threshold, 25), 1, 60);
            string lc = QebHvs.Text(c, a, "level_cap") ?? QebHvs.Text(c, a, "living.level_cap") ?? QebHvs.Text(c, a, "assimilation");
            int over = lc == null ? 2 : After(c, lc, Math.Max(0, lc.IndexOf('+')), 2);
            var h = cursor == null || cursor == o ? null : QebMove.CreatureOn(actor, cursor); string why = null;
            if (h != null)
            {
                var hp = h.GetStat("Hitpoints");
                if (!QebMx.Harm(c, h, true)) why = "that creature cannot be folded in";
                else if (ApexGeo.Dist(o, h.CurrentCell) > reach) why = "it is beyond your reach (" + reach + ")";
                else if (h.IsImportant() || h.IsPlayer() || h.IsOriginalPlayerBody() || h.IsPlayerLed() || h.HasTagOrProperty("NoDamage") || h.Brain == null) why = "that creature is never assimilated";
                else if (hp == null || hp.Value * 100 > hp.BaseValue * pct) why = "it is not beaten yet (" + pct + "% health or less)";
                else if (h.Level > actor.Level + over) why = "it is too strong for you to fold in";
                else return null;
            }
            var z = o.ParentZone;
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    var cell = ApexGeo.At(z, o.X + dx, o.Y + dy); if (cell == null) continue;
                    var objs = cell.Objects;
                    for (int i = 0, m = objs.Count; i < m; i++)
                    {
                        var x = objs[i];
                        if (x.Brain == null && x.HasTag("Corpse") && !x.IsImportant() && !x.IsOwned() && !QebWorld.Protected(x, true) && (x.Inventory == null || x.Inventory.Objects.Count == 0)) return null;
                    }
                }
            return why == null ? "nothing within reach can be folded in." : why + ", and no corpse lies within reach.";
        }
        // M7 (run mech-a7): lattice.holy signature ("echo", mode facet). The row was mapped to the kernel echo atom, which
        // only arms a later repeat, so "strike one hostile with light ... every jewel that can see it reflects the strike"
        // struck nobody. One Holy packet (base_by_rank; +named_bonus_pct on a Named target), then one reflection per jewel
        // with a clear line to the target, at echo_pct of the damage dealt, at most max_echoes.
        static readonly string[] FacetBase = { "base_by_rank" }, FacetPct = { "echo_pct_by_rank" }, FacetMax = { "max_echoes_by_rank" };
        internal static int Facet(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase != QebMechPhase.Cast || c.Actor == null && c.Facts == null) return 0;   // under the law the kernel's front is the strike
            int lo, hi; if (!QebHvs.Damage(c, a, FacetBase, out lo, out hi)) { lo = 6 + 4 * c.Stage; hi = 10 + 6 * c.Stage; }
            int bonus = QebMx.Clamp(QebHvs.Num(c, a, "named_bonus_pct", 25), 0, 100), pct = QebMx.Clamp(QebHvs.First(c, a, FacetPct, 30), 5, 100), max = QebMx.Clamp(QebHvs.First(c, a, FacetMax, 2), 0, 6);
            if (c.Facts != null) return c.Note("damage", c.Span(lo, hi), "bonus", bonus, "share", pct, "echoes", max);
            var h = c.Target ?? (c.Foes.Count > 0 ? c.Foes[0] : null);
            if (h == null || h.CurrentCell == null || !QebMx.Harm(c, h)) return QebHvs.Fail(c, "choose a hostile.");
            int amt = c.Roll(lo, hi);
            if (QebNamedMark.Has(c.Actor, h, "Named")) amt += amt * bonus / 100;
            QebNamedMark.Paid = h;
            try {
            int dealt = c.Strike(h, "Holy", amt, c.Pen(4)); if (dealt <= 0) return 1;
            int jewels = Math.Min(max, QebLattice.Seeing(c.Actor, h.CurrentCell)), n = 1;
            for (int i = 0; i < jewels && ApexCombat.Alive(h) && h.CurrentCell != null; i++) if (c.Strike(h, "Holy", Math.Max(1, dealt * pct / 100), c.Pen(4)) > 0) n++;
            return n;
            } finally { QebNamedMark.Paid = null; }
        }
        internal static string CoalesceCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || c.Actor == null || c.Origin == null || c.Phase != QebMechPhase.Cast) return null;
            int reach = QebMx.Clamp(QebHvs.First(c, a, AssimReach, 3), 1, 5);
            int n = Drones(c.Actor, droneB, c.Origin, reach); droneB.Clear();
            return n > 0 ? null : "no drone is close enough to swallow.";
        }
        internal static int Assimilate(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            bool law = QebHvs.Law(c); if (c.Phase == QebMechPhase.DomainBeat || (law && c.Beat > 0)) return 0;
            int reach = QebMx.Clamp(QebHvs.Text(c, a, "reach") == "adjacent" ? 1 : QebHvs.First(c, a, AssimReach, 1), 1, 3);
            int pct = QebMx.Clamp(QebHvs.First(c, a, Threshold, law ? 40 : 25), 1, 60);
            string lc = QebHvs.Text(c, a, "level_cap") ?? QebHvs.Text(c, a, "living.level_cap") ?? QebHvs.Text(c, a, "assimilation");
            int over = law ? 6 : lc == null ? 2 : After(c, lc, Math.Max(0, lc.IndexOf('+')), 2);
            string st = QebHvs.Text(c, a, "save") ?? QebHvs.Text(c, a, "living.save") ?? QebHvs.Text(c, a, "assimilation");
            int dc = Dc(c, st, law ? 18 : 13 + c.Stage) + QebScale.DcBonus(c.Rank);
            int cap = law ? c.Cap : 1, n = 0;
            const int corpseBrood = 3; int lo, hi; string os = QebHvs.Text(c, a, "living.on_save");
            if (os != null && os.IndexOf("d6", StringComparison.Ordinal) >= 0 || !QebHvs.Damage(c, a, OnSave, out lo, out hi)) { lo = 1 + c.Stage; hi = 6 + c.Stage; }
            if (c.Facts != null) return c.Note("reach", reach, "threshold", pct, "levels", over, "dc", dc, "count", law ? cap : 0, "damage", law ? new QebSpan(0, 0) : c.Span(lo, hi), "brood", corpseBrood);
            var o = c.Origin;
            // living creatures first (the cursor's creature for an explicit cast)
            var list = law ? c.Victims : c.Foes;
            if (!law && c.Target != null && c.Target != actor && !list.Contains(c.Target)) list.Insert(0, c.Target);
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; var hc = h == null ? null : h.CurrentCell;
                if (hc == null || !QebMx.Harm(c, h, true) || (!law && ApexGeo.Dist(o, hc) > reach)) continue;
                if (h.IsImportant() || h.IsPlayer() || h.IsOriginalPlayerBody() || h.IsPlayerLed() || h.HasTagOrProperty("NoDamage") || h.Brain == null) continue;   // DL-05 exclusions
                var hp = h.GetStat("Hitpoints"); if (hp == null || hp.Value * 100 > hp.BaseValue * pct || h.Level > actor.Level + over) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                n++;
                if (LawCombat.Save(actor, h, "Toughness", dc, c.Label))
                {
                    if (law) continue;   // the law kernel's front damage already landed
                    c.Strike(h, "Physical", c.Roll(lo, hi), c.Pen(4));
                    continue;
                }
                string variant = Variant(h);
                c.Strike(h, "Shear", Math.Min(QebWorld.MaxAmount, hp.Value + 10), 0);   // the lethal Assimilation packet (native death, kill credit)
                if (!ApexCombat.Alive(h))
                {
                    string why; Bud(actor, hc, 1, variant, c.Tech.Id, c.Policy, ref c.Budget, out why);
                    if (why != null && actor.IsPlayer()) QebMx.Note(actor, c.Label + ": " + why);
                }
            }
            if (law || n > 0) return n;
            // a corpse within reach: +3 Brood and a free kin-mote (devour guards)
            corpses.Clear(); var z = o.ParentZone;
            for (int dy = -reach; dy <= reach && corpses.Count == 0; dy++)
                for (int dx = -reach; dx <= reach && corpses.Count == 0; dx++)
                {
                    var cell = ApexGeo.At(z, o.X + dx, o.Y + dy); if (cell == null) continue;
                    var objs = cell.Objects;
                    for (int i = 0, m = objs.Count; i < m; i++)
                    {
                        var x = objs[i];
                        if (x.Brain == null && x.HasTag("Corpse") && !x.IsImportant() && !x.IsOwned() && !QebWorld.Protected(x, true) && (x.Inventory == null || x.Inventory.Objects.Count == 0)) { corpses.Add(x); break; }
                    }
                }
            if (corpses.Count == 0) { corpses.Clear(); return QebHvs.Fail(c, "nothing within reach can be folded in."); }
            var corpse = corpses[0]; corpses.Clear(); var cc = corpse.CurrentCell;
            if (!c.Charge(QebCharge.Effects)) return QebHvs.Fail(c, "the working is spent for now.");
            if (!corpse.Destroy(null, true)) return QebHvs.Fail(c, "the body will not fold.");
            QebMechanics.CounterAdd(actor, Brood, corpseBrood);
            string r2; Bud(actor, cc, 1, "kinmote", c.Tech.Id, c.Policy, ref c.Budget, out r2);
            if (c.AtomIndex == 0) c.Message = c.Label + ": the body folds into the brood.";
            return 1;
        }

        // ---------------- hive.lattice ----------------
        static readonly string[] LatRange = { "range_by_rank", "range" };
        static readonly string[] PluckKeys = { "pluck_by_rank", "pluck" };
        internal static string LatticeCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || cursor == null) return null;
            if (cursor.IsSolid() || cursor.IsEdge()) return "choose an open cell.";
            int range = QebMx.Clamp(QebHvs.First(c, a, LatRange, 6), 1, 12);
            if (c.Origin != null && ApexGeo.Dist(c.Origin, cursor) > range) return "choose a cell within " + range + ".";
            var objs = cursor.Objects; for (int i = 0, n = objs.Count; i < n; i++) if (objs[i].IsImportant()) return "something there cannot hold a jewel.";
            int cost = QebHvs.Num(c, a, "brood_cost", 3), nodes = QebLattice.PermanentCount(c.Actor);
            if (cost > 0 && nodes < QebLattice.MaxNodes && QebMechanics.CounterGet(c.Actor, Brood) < cost) return "you need " + cost + " Brood.";
            return null;
        }
        // Preview: the jewel (Node) and the threads it would draw to existing jewels and the core (Cross).
        internal static ApexShape LatticeShape(QebMechContext c, Cell cursor)
        {
            var o = c.Origin; var s = new ApexShape(o.ParentZone, 256); if (cursor == null) return s;
            s.Add(cursor, ApexShape.Node);
            var lat = QebMechFx.Find<QebLattice>(c.Actor, null); int len = QebMx.Clamp(QebHvs.Num(c, c.Tech.Atoms[0], "thread_range", 8), 2, 13);
            if (ApexGeo.Dist(o, cursor) <= len && ApexGeo.Clear(o, cursor)) ApexGeo.Segment(s, o, cursor, ApexShape.Cross);
            if (lat != null) lat.PreviewThreads(s, cursor, len);
            return s;
        }
        internal static int Lattice(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null) || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            if (c.Phase == QebMechPhase.DomainBeat || (c.Phase == QebMechPhase.UltimateFront && c.Beat > 0)) return 0;
            int len = QebMx.Clamp(QebHvs.Num(c, a, "thread_range", 8), 2, 13), cost = QebMx.Clamp(QebHvs.Num(c, a, "brood_cost", 3), 0, 12);
            int lo, hi; if (!QebHvs.Damage(c, a, PluckKeys, out lo, out hi)) { lo = 0; hi = 0; }
            if (c.Facts != null) return c.Phase == QebMechPhase.UltimateFront ? c.Note() : c.Note("reach", len, "cost", cost, "damage", hi > 0 ? c.Span(lo, hi) : new QebSpan(0, 0), "most", QebLattice.MaxNodes);
            var lat = QebLattice.Get(actor, c.Tech.Id); if (lat == null) return 0;
            lat.Policy = (int)c.Policy;
            if (c.Phase == QebMechPhase.UltimateFront)
            {
                // temporary nodes outside the cap: a ring of 8 (radius 6) or 4 corner knots (radius 9 square), 20 turns
                string nodes = QebHvs.Text(c, a, "nodes") ?? "";
                bool corners = nodes.IndexOf("corner", StringComparison.OrdinalIgnoreCase) >= 0;
                var center = corners ? c.Origin : (c.Cursor ?? c.Origin); int placed = 0;
                int clo, chi; string cross = QebHvs.Text(c, a, "crossing");
                if (cross != null && QebHvs.ProsePair(cross, out clo, out chi)) { lat.CrossLow = c.Scale(clo); lat.CrossHigh = c.Scale(chi); }
                int count = corners ? 4 : 8, r = corners ? 6 : 6;
                for (int i = 0; i < count; i++)
                {
                    int dx, dy;
                    if (corners) { dx = (i & 1) == 0 ? -r : r; dy = (i & 2) == 0 ? -r : r; }
                    else { double ang = i * Math.PI / 4; dx = (int)Math.Round(Math.Cos(ang) * r); dy = (int)Math.Round(Math.Sin(ang) * r); }
                    var cell = Free(c, ApexGeo.At(center.ParentZone, center.X + dx, center.Y + dy), center);
                    if (cell != null && c.Charge(QebCharge.Effects) && lat.Add(cell, 20, 13)) placed++;
                }
                lat.Duration = Math.Max(lat.Duration, 20);
                return placed;
            }
            var at = c.Cursor; if (at == null || at.IsSolid() || at.IsEdge()) return QebHvs.Fail(c, "choose an open cell.");
            bool rehang = lat.PermanentCount() >= QebLattice.MaxNodes;
            if (!rehang && cost > 0 && !QebMechanics.CounterSpend(actor, Brood, cost)) return QebHvs.Fail(c, "you need " + cost + " Brood.");
            if (!c.Charge(QebCharge.Effects)) return QebHvs.Fail(c, "the working is spent for now.");
            if (rehang) lat.RemoveOldestPermanent();
            if (!lat.Add(at, 0, len)) return QebHvs.Fail(c, "the jewel will not hang there.");
            // pluck: every hostile on a thread attached to the new jewel takes it once
            int n = 1;
            if (hi > 0)
            {
                targets.Clear(); lat.Attached(at, actor, targets, 24);
                string type = c.DamageType(a); int pen = c.Pen(4);
                for (int i = 0; i < targets.Count; i++) { var h = targets[i]; if (QebMx.Harm(c, h, true) && c.Strike(h, type, c.Roll(lo, hi), pen) > 0) n++; }
                targets.Clear();
            }
            return n;
        }
        static Cell Free(QebMechContext c, Cell cell, Cell center)
        {
            if (cell == null) return null;
            if (!cell.IsSolid() && !cell.IsEdge() && !cell.HasObjectWithPart("Forcefield")) return cell;
            foreach (var adj in cell.GetLocalAdjacentCells()) if (adj != null && !adj.IsSolid() && !adj.IsEdge()) return adj;
            return null;
        }

        // ---------------- hive.bore ----------------
        static readonly string[] BiteKeys = { "bite_by_rank", "bite", "damage" };
        internal static string BoreCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0) return null;
            if (QebMechanics.Locked(c.Actor, "hive.bore")) return "your Bores are sealed for " + QebMechanics.LockLeft(c.Actor, "hive.bore") + " turns.";
            return null;
        }
        internal static int Bore(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase != QebMechPhase.Cast) return 0;
            int reach = QebMx.Clamp(QebHvs.First(c, a, AssimReach, 2), 1, 4), price = QebMx.Clamp(QebHvs.Num(c, a, "price_hp_by_rank", 3), 0, 20);
            int lo, hi; if (!QebHvs.Damage(c, a, BiteKeys, out lo, out hi)) { lo = 8 + 3 * c.Stage; hi = 12 + 4 * c.Stage; }
            if (c.Facts != null) return c.Note("reach", reach, "price", price, "damage", c.Span(lo, hi));
            if (QebMechanics.Locked(actor, "hive.bore")) return QebHvs.Fail(c, "your Bores are sealed.");
            var h = c.Target; if (h == null || h == actor || !QebMx.Harm(c, h)) return QebHvs.Fail(c, "choose a creature to bite.");
            if (ApexGeo.Dist(c.Origin, h.CurrentCell) > reach) return QebHvs.Fail(c, "choose a creature within " + reach + ".");
            var hp = actor.GetStat("Hitpoints");
            if (hp != null) price = Math.Min(price, Math.Max(0, hp.Value - 1));   // the price never kills
            if (price > 0) QebWorld.Strike(null, actor, "Shear", price, 0, "the new mouth", QebPolicy.Precise, ref c.Budget, QebWorld.FamNone);
            int n = c.Strike(h, "Physical", c.Roll(lo, hi), c.Pen(4)) > 0 ? 1 : 0;
            if (c.Charge(QebCharge.Effects)) QebBores.Open(actor, c.Tech.Id, 1, c.Stage, c.Rank);
            return n;
        }

        // ---------------- hive.coalesce ----------------
        internal static int Coalesce(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction || c.Phase == QebMechPhase.DomainBeat) return 0;
            if (c.Phase == QebMechPhase.UltimateFront)
            {
                if (c.Facts != null) return c.Note();
                if (c.Beat > 0) return 0;
                // the last face: every Bore and the engorgement are consumed, the core heals 25%, Bores sealed 20 turns
                int bores = QebBores.Close(actor);
                QebMechShift.RemoveSource(actor, "hive.engorged");
                QebVital.Heal(actor, actor, Math.Max(1, QebVital.MaxHP(actor) / 4));
                QebMechanics.Lock(actor, "hive.bore", 20);
                return 1 + bores;
            }
            int reach = QebMx.Clamp(QebHvs.First(c, a, AssimReach, 3), 1, 5);
            int per = QebMx.Clamp(QebHvs.Num(c, a, "per_drone_max_hp_by_rank", 6), 0, 20);
            int turns = QebMx.Clamp(QebHvs.Num(c, a, "duration", 40), 1, 100);
            const int swallows = 8, most = 80;
            if (c.Facts != null) return c.Note("reach", reach, "hp", per > 0 ? c.Scale(per) : 0, "turns", turns, "count", swallows, "most", most);
            Drones(actor, droneB, c.Origin, reach);
            int n = 0, heal = 0;
            for (int i = 0; i < droneB.Count && n < swallows; i++)
            {
                var d = droneB[i]; var dh = d.GetStat("Hitpoints");
                heal += dh == null ? 0 : Math.Max(0, dh.Value) / 2;
                QebSpawnFactory.Expire(d, false); n++;
            }
            droneB.Clear();
            if (n == 0) return QebHvs.Fail(c, "no drone is close enough to swallow.");
            QebHivePulse.Discount(actor, n);
            if (per > 0)
            {
                var old = QebMechShift.Find(actor, "hive.engorged", "Hitpoints");
                int amount = Math.Min(most, (old == null ? 0 : old.Amount) + c.Scale(per) * n);
                QebMechShift.Grant(actor, actor, "hive.engorged", "{{r|engorged}}", "Hitpoints", amount, turns);
            }
            if (heal > 0) QebVital.Heal(actor, actor, heal);
            if (n >= 2 && !QebMechanics.Locked(actor, "hive.bore")) QebBores.Open(actor, c.Tech.Id, n / 2, c.Stage, c.Rank);
            if (c.AtomIndex == 0) c.Message = c.Label + ": the mass swallows " + n + " drone" + (n == 1 ? "" : "s") + ".";
            return n;
        }

        // ---------------- hive.edict ----------------
        static readonly string[] BoundHoly = { "bound_holy_by_rank" }, ResistHoly = { "on_resist_holy_by_rank" };
        internal static int Edict(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            bool law = QebHvs.Law(c); if (c.Phase == QebMechPhase.UltimateFront && c.Beat > 0) return 0;
            int turns = law && c.Phase == QebMechPhase.UltimateFront ? 6 : QebMx.Clamp(QebHvs.Num(c, a, "bound_turns_by_rank", 3), 1, 8);
            int cap = c.Ultimate ? c.Cap : QebMx.Clamp(QebHvs.Num(c, a, "target_cap_by_rank", law ? 24 : 8), 1, 24);
            int blo, bhi; if (!QebHvs.Damage(c, a, BoundHoly, out blo, out bhi)) { blo = 10 + 3 * c.Stage; bhi = 14 + 5 * c.Stage; }
            int rlo, rhi; bool resistDamage = QebHvs.Damage(c, a, ResistHoly, out rlo, out rhi); const int speed = 10;
            if (c.Facts != null) return c.Note("turns", turns, "count", cap, "damage", c.Span(blo, bhi), "resisted", !law && resistDamage ? c.Span(rlo, rhi) : new QebSpan(0, 0), "speed", law ? 0 : speed);
            var list = law ? c.Victims : c.Foes; int n = 0;
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true) || h.Brain == null) continue;
                if (law && !QebNamedMark.Has(actor, h, "Named")) continue;   // under the law only the Named are Bound
                if (!c.Charge(QebCharge.Effects)) break;
                if (!law && !QebMental.Penetrates(actor, h, c.Stage, c.Rank))
                {
                    if (resistDamage) c.Strike(h, "Holy", c.Roll(rlo, rhi), c.Pen(4));
                    continue;
                }
                if (QebBound.Grant(h, actor, c.Tech.Id, turns, c.Scale(blo), c.Scale(bhi), c.Stage, c.Rank)) n++;
            }
            // library: the hive's own drones in the area are hastened for the same turns (own spawns only)
            if (!law)
            {
                Drones(actor, droneB, c.Origin, Math.Max(1, c.Radius));
                for (int i = 0; i < droneB.Count; i++) if (c.Charge(QebCharge.Effects)) QebMechShift.Grant(droneB[i], actor, c.Tech.Id, "{{Y|heeding}}", "Speed", speed, turns);
                droneB.Clear();
            }
            return n;
        }

        // ---------------- hive.reknit ----------------
        internal static string ReknitCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0) return null;
            if (QebMechanics.Locked(c.Actor, "hive.reknit")) return "the net is still knitting (" + QebMechanics.LockLeft(c.Actor, "hive.reknit") + " turns).";
            if (Lost(c.Actor) <= 0) return "no drone has fallen here to re-knit.";
            return null;
        }
        internal static int Reknit(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null) || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            if (c.Phase == QebMechPhase.UltimateFront && c.Beat > 0) return 0;
            const int rest = 10; int most = c.Phase == QebMechPhase.UltimateFront ? MaxLost : c.Phase == QebMechPhase.DomainBeat ? 1 : QebMx.Clamp(QebHvs.Num(c, a, "count_by_rank", QebHvs.Num(c, a, "count", 1)), 1, MaxLost);
            if (c.Facts != null) return c.Note("count", most, "lockout", rest);
            if (QebMechanics.Locked(actor, "hive.reknit")) return QebHvs.Fail(c, "the net is still knitting.");
            int lost = Lost(actor); if (lost <= 0) return QebHvs.Fail(c, "no drone has fallen here to re-knit.");
            int want = c.Phase == QebMechPhase.UltimateFront ? lost : Math.Min(most, lost);
            int n = 0; string why = null;
            for (int i = 0; i < want; i++) { if (Bud(actor, c.Origin, 2, "kinmote", c.Tech.Id, QebPolicy.Discriminating, ref c.Budget, out why) == null) break; n++; }
            if (n == 0) return QebHvs.Fail(c, why ?? "there is no room to re-knit.");
            LostAdd(actor, -n);
            QebMechanics.Lock(actor, "hive.reknit", rest);   // library guard: at most once per 10 turns
            if (c.AtomIndex == 0) c.Message = c.Label + ": " + n + " fallen drone" + (n == 1 ? " is" : "s are") + " re-knit.";
            return n;
        }

        // ---------------- hive.sacrifice ----------------
        static readonly string[] BurstKeys = { "burst_by_rank", "burst", "sacrifice" };
        static readonly List<GameObject> burst = new List<GameObject>(16), struckOnce = new List<GameObject>(48);
        static readonly int[] burstHits = new int[48];
        internal static string SacrificeCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || c.Tech.Geometry != QebMechGeo.Target) return null;
            var t = cursor == null ? null : QebMove.CreatureOn(c.Actor, cursor);
            return t != null && IsDrone(c.Actor, t) ? null : "choose one of your drones.";
        }
        internal static int Sacrifice(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction || c.Phase == QebMechPhase.DomainBeat) return 0;
            bool ult = c.Phase == QebMechPhase.UltimateFront; if (ult && c.Beat > 0) return 0;
            int radius = ult ? 2 : QebMx.Clamp(QebHvs.Num(c, a, "burst_radius_by_rank", 1), 1, 2);
            int lo, hi; if (!QebHvs.Damage(c, a, BurstKeys, out lo, out hi)) { lo = 20 + 4 * c.Stage; hi = 28 + 6 * c.Stage; }
            int mult = QebVoid.Mult(c, a, "daughter_multiplier"); if (mult <= 100) mult = 150;
            int heal = ult ? 0 : QebMx.Clamp(QebHvs.Num(c, a, "heal_pct_max_hp_by_rank", 0), 0, 50);
            if (c.Facts != null) return c.Note("burst_radius", radius, "damage", c.Span(lo, hi), "daughter", mult, "heal", heal);
            burst.Clear();
            if (ult) { Drones(actor, droneB, null, -1); for (int i = 0; i < droneB.Count && burst.Count < 12; i++) burst.Add(droneB[i]); droneB.Clear(); }
            else
            {
                var t = c.Target ?? (c.Cursor == null ? null : QebMove.CreatureOn(actor, c.Cursor));
                if (t == null || !IsDrone(actor, t) || !ApexCombat.Alive(t)) return QebHvs.Fail(c, "choose one of your drones.");
                burst.Add(t);
            }
            if (burst.Count == 0) return QebHvs.Fail(c, "you have no drone to spend.");
            string type = QebHvs.Text(c, a, "damage") == "Acid" || ult ? "Acid" : c.DamageType(a); int pen = c.Pen(4);
            int perTarget = ult ? 4 : 1;   // JSON (mother.demonic.u): at most 4 bursts counted per target
            struckOnce.Clear(); int n = 0, spent = 0;
            for (int b = 0; b < burst.Count; b++)
            {
                var d = burst[b]; var at = d.CurrentCell; if (at == null) continue;
                bool daughter = d.Blueprint != null && d.Blueprint.IndexOf("kinmote", StringComparison.Ordinal) < 0;   // lancer, warden, seer, mawling
                QebSpawnFactory.Expire(d, true); spent++;
                var z = at.ParentZone;
                for (int dy = -radius; dy <= radius; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        var cell = ApexGeo.At(z, at.X + dx, at.Y + dy); if (cell == null || (dx != 0 || dy != 0) && !ApexGeo.Clear(at, cell)) continue;
                        var objs = cell.Objects;
                        for (int i = objs.Count - 1; i >= 0; i--)
                        {
                            if (i >= objs.Count) continue;
                            var h = objs[i]; if (h == actor || h.Brain == null || !ApexCombat.Alive(h)) continue;   // the caster is never hit
                            int k = struckOnce.IndexOf(h);
                            if (k < 0) { if (struckOnce.Count >= burstHits.Length) continue; k = struckOnce.Count; struckOnce.Add(h); burstHits[k] = 0; }
                            if (burstHits[k] >= perTarget) continue;
                            burstHits[k]++;
                            int amt = c.Roll(lo, hi); if (daughter) amt = amt * mult / 100;
                            if (c.Strike(h, type, amt, pen, QebWorld.FamDeath) > 0) n++;   // family 4: no chain detonation
                        }
                    }
            }
            burst.Clear(); struckOnce.Clear();
            QebHivePulse.Discount(actor, spent);
            if (heal > 0) QebVital.Heal(actor, actor, Math.Max(1, QebVital.MaxHP(actor) * heal / 100));
            return Math.Max(1, n);
        }
    }
}

namespace XRL.World.Effects
{
    using QudEvolutionBenchmark;

    // C-EFFECT (core) for the hive innates and the timed collective/sight casts. Role:
    //   collective: Share% of each wound (<= 50) is split among linked drones within Link (deferred family-1 Shear, the
    //     remainder to the nearest); chorus +1 DV/+1 MA per two linked drones (max +4); Sever damage per drone lost (max 3
    //     per turn, family 4 so no burst chains).
    //   sight: up to 8 drones shed light (Radius); hostiles next to a drone are Witnessed (Bonus).
    //   comb: settle territory (JSON): within SettleRadius of one spot for SettleTurns, a Comb of Radius forms there:
    //     drones inside +AV, hostiles inside -DV and marked once per 10 turns, +1 Brood every 12 turns inside.
    //   carry: the living drone count at the last turn in the old zone unfolds beside the core in the new one (Spawns
    //     budget per turn: at most 4 per turn); drones lost in this zone are recorded (qeb.hive.lost, cap 6).
    [Serializable]
    public class QebHivePulse : QebMechFx
    {
        public string Role = "collective", ZoneID = "";
        public int Share, Link = 8, Sever, Radius = 2, Bonus, SettleTurns = 5, SettleRadius = 3, DroneAv = 2, HostileDv = 1;
        public int Stage, Rank = 1, LastCount, AnchorX = -1, AnchorY = -1, Settle, CombTicks, Pending, Chorus;
        [NonSerialized] int spent; [NonSerialized] List<GameObject> prev; [NonSerialized] int[] prevDur;
        static readonly List<GameObject> ds = new List<GameObject>(24);
        public QebHivePulse() { DisplayName = "{{G|hive}}"; Duration = 1; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override bool SuppressInLookDisplay() { return true; }
        public override string GetDetails()
        {
            switch (Role)
            {
                case "collective": return Share + "% of each wound is split among linked drones.";
                case "sight": return "Your drones shed light; hostiles beside them are Witnessed.";
                case "comb": return Settle >= SettleTurns ? "The hive has settled a Comb of radius " + Radius + "." : "Settling (" + Settle + "/" + SettleTurns + ").";
                default: return "The brood folds into the knot when you change zones.";
            }
        }
        public bool Settled(Cell cell) { return Settle >= SettleTurns && cell != null && AnchorX >= 0 && Math.Max(Math.Abs(cell.X - AnchorX), Math.Abs(cell.Y - AnchorY)) <= Radius; }
        // A drone deliberately spent (coalesce, sacrifice) is not a loss.
        public static void Discount(GameObject owner, int n)
        {
            if (owner == null || n <= 0) return; var fx = owner.Effects;
            for (int i = 0, m = fx.Count; i < m; i++) { var p = fx[i] as QebHivePulse; if (p != null) { p.LastCount = Math.Max(0, p.LastCount - n); p.spent += n; } }
        }
        // Drones that died since last turn: gone from the registry while their Temporary had more than 1 turn left (a
        // natural expiry or a deliberate spend is not a loss). No baseline after a load: the first turn records only.
        int Losses(List<GameObject> now, bool baseline)
        {
            int lost = 0;
            if (prev == null) { prev = new List<GameObject>(24); prevDur = new int[24]; baseline = true; }
            if (!baseline)
                for (int i = 0; i < prev.Count; i++) if (prevDur[i] > 1 && !now.Contains(prev[i])) lost++;
            lost = Math.Max(0, lost - spent); spent = 0;
            prev.Clear();
            for (int i = 0; i < now.Count && i < prevDur.Length; i++) { prev.Add(now[i]); var t = now[i].GetPart<XRL.World.Parts.Temporary>(); prevDur[i] = t == null ? 999 : t.Duration; }
            return lost;
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || ID == BeforeTookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Duration > 0 && Object != null && !QebWorld.Busy) { try { Tick(false); } catch (Exception ex) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB hive pulse failed: " + ex.Message); } }
            return base.HandleEvent(E);
        }
        public void Tick(bool immediate)
        {
            var o = Object; var here = o == null ? null : o.CurrentCell; if (here == null) return;
            var z = here.ParentZone; string zid = z.ZoneID ?? "";
            int n = QebHive.Drones(o, ds, null, -1);
            bool moved = ZoneID != zid;
            if (moved)
            {
                if (Role == "carry" && ZoneID.Length > 0) Pending = QebMx.Clamp(LastCount - n, 0, 8);
                ZoneID = zid; LastCount = n; AnchorX = AnchorY = -1; Settle = 0;
            }
            int lost = immediate ? 0 : Losses(ds, moved);
            if (lost > 0)
            {
                if (Role == "carry") QebHive.LostAdd(o, lost);
                if (Role == "collective" && Sever > 0 && Passive) QebMx.React(null, o, "Shear", Sever * Math.Min(3, lost), 0, "the severed link", QebPolicy.Precise, QebWorld.FamDeath);
                if (Role == "collective" && Passive) Severance(o, lost);
            }
            if (moved && Role == "carry") CarryFold(o);
            LastCount = n;
            switch (Role)
            {
                case "collective": ChorusTick(o, here); break;
                case "sight": SightTick(o); break;
                case "comb": CombTick(o, here); break;
                case "carry": CarryTick(o, here); break;
            }
            if (Role == "carry") CarryRecord(o);
            ds.Clear();
        }
        // ---- M4-followups: collective forfeit rules (hivemind.json collective.severance_shock; innate params
        // severance_chorus_penalty_turns 10, forfeit_on_deaths_per_turn 3, forfeit_internal_cooldown 30). State lives in
        // core GameObject properties (no new serialized fields): int qeb.hive.sever = chorus penalty steps (max 3), valid
        // while the C-WINDOW lock "hive.sever" holds; lock "hive.forfeit" = the forfeit internal cooldown.
        public const string SeverProp = "qeb.hive.sever", SeverLock = "hive.sever", ForfeitLock = "hive.forfeit";
        int Param(string key, int def)
        {
            var t = QebMechCatalog.Tech(Source); if (t == null) return def;
            int v = t.Params.At(key, Stage, int.MinValue);
            return v == int.MinValue ? def : v;
        }
        public static int SeverSteps(GameObject o) { return o == null || !QebMechanics.Locked(o, SeverLock) ? 0 : QebMx.Clamp(o.GetIntProperty(SeverProp, 0), 0, 3); }
        void Severance(GameObject o, int lost)
        {
            int turns = QebMx.Clamp(Param("severance_chorus_penalty_turns", 10), 0, 50);
            if (turns > 0)
            {
                o.SetIntProperty(SeverProp, QebMx.Clamp(SeverSteps(o) + lost, 0, 3));   // one chorus step per linked drone lost, stacks to 3
                QebMechanics.Lock(o, SeverLock, turns);
            }
            int deaths = Param("forfeit_on_deaths_per_turn", 3), cd = QebMx.Clamp(Param("forfeit_internal_cooldown", 30), 1, 200);
            if (deaths <= 0 || lost < deaths || QebMechanics.Locked(o, ForfeitLock) || !ApexCombat.Alive(o)) return;
            QebMechanics.Lock(o, ForfeitLock, cd);
            // Native GameObject.ForfeitTurn (GameObject.cs:18033): energy to 0 (the player: SkipPlayerTurn). Runs at the
            // core's BeforeBeginTakeAction, so the turn it loses is the one right after the deaths.
            o.ForfeitTurn();
            if (o.IsPlayer()) QebMx.Note(o, "Too many of your bodies die at once; the knot reels and you lose your turn.");
        }
        // ---- M4-followups: carry remembers drone variants. The live drones' variants are recorded on the core (string
        // property qeb.hive.carried, comma list, rewritten only when the set changes: per-turn cost is a hash over the
        // registry, no allocation). On a zone change the last record becomes the queue qeb.hive.carrying; CarryTick
        // re-buds each queued variant (kin-mote when the list runs short). Dead drones were never in the last record.
        public const string CarriedProp = "qeb.hive.carried", CarryingProp = "qeb.hive.carrying";
        const string DronePrefix = "qeb.spawn.drone.";
        [NonSerialized] int carriedSig = int.MinValue;
        static readonly System.Text.StringBuilder carrySb = new System.Text.StringBuilder(96);
        void CarryRecord(GameObject o)
        {
            int sig = ds.Count * 7919;
            for (int i = 0; i < ds.Count; i++) { string bp = ds[i].Blueprint; sig = unchecked(sig * 31 + (bp == null ? 0 : bp.GetHashCode())); }
            if (sig == carriedSig) return;
            carriedSig = sig;
            if (ds.Count == 0) { o.RemoveStringProperty(CarriedProp); return; }
            carrySb.Length = 0;
            for (int i = 0; i < ds.Count && i < 12; i++)
            {
                string bp = ds[i].Blueprint ?? ""; if (carrySb.Length > 0) carrySb.Append(',');
                carrySb.Append(bp.StartsWith(DronePrefix, StringComparison.Ordinal) ? bp.Substring(DronePrefix.Length) : "kinmote");
            }
            o.SetStringProperty(CarriedProp, carrySb.ToString()); carrySb.Length = 0;
        }
        void CarryFold(GameObject o)
        {
            string last = o.GetStringProperty(CarriedProp, null);
            if (Pending > 0 && !string.IsNullOrEmpty(last)) o.SetStringProperty(CarryingProp, last); else o.RemoveStringProperty(CarryingProp);
            carriedSig = int.MinValue;   // the new zone's set is recorded fresh
        }
        // Next queued variant (removed from the queue); kin-mote when the queue is empty.
        static string NextCarried(GameObject o)
        {
            string q = o.GetStringProperty(CarryingProp, null); if (string.IsNullOrEmpty(q)) return "kinmote";
            int cut = q.IndexOf(','); string v = cut < 0 ? q : q.Substring(0, cut);
            if (cut < 0 || cut + 1 >= q.Length) o.RemoveStringProperty(CarryingProp); else o.SetStringProperty(CarryingProp, q.Substring(cut + 1));
            return v.Length == 0 ? "kinmote" : v;
        }
        void ChorusTick(GameObject o, Cell here)
        {
            if (!Passive) return;
            int linked = 0; for (int i = 0; i < ds.Count; i++) if (ApexGeo.Dist(here, ds[i].CurrentCell) <= Link) linked++;
            int bonus = Math.Max(0, Math.Min(4, linked / 2) - SeverSteps(o));   // M4-followups: severance weakens the chorus
            if (bonus == 0) { if (Chorus != 0) { QebMechShift.RemoveSource(o, "hive.chorus"); Chorus = 0; } return; }
            QebMechShift.Grant(o, o, "hive.chorus", "{{G|chorus}}", "DV", bonus, 2);
            QebMechShift.Grant(o, o, "hive.chorus", "{{G|chorus}}", "MA", bonus, 2);
            Chorus = bonus;
        }
        void SightTick(GameObject o)
        {
            int lights = 0, marks = 0;
            for (int i = 0; i < ds.Count && lights < 8; i++)
            {
                var d = ds[i]; QebMechLight.Grant(d, o, Source, Radius, 2); lights++;
                var dc = d.CurrentCell; if (dc == null || marks >= 16) continue;
                foreach (var adj in dc.GetLocalAdjacentCells())
                {
                    if (adj == null || marks >= 16) continue; var objs = adj.Objects;
                    for (int j = 0, m = objs.Count; j < m; j++)
                    {
                        var h = objs[j]; if (h.Brain == null || h == o || !ApexCombat.Alive(h) || !QebWorld.Hostile(o, h) || QebWorld.Protected(h, false)) continue;
                        if (QebNamedMark.Has(o, h, "Witnessed") || !QebMx.TickCharge(QebCharge.Effects, h)) continue;
                        QebNamedMark.Grant(h, o, Source, "Witnessed", 3, Bonus); marks++;
                    }
                }
            }
        }
        void CombTick(GameObject o, Cell here)
        {
            if (AnchorX < 0 || Math.Max(Math.Abs(here.X - AnchorX), Math.Abs(here.Y - AnchorY)) > SettleRadius) { AnchorX = here.X; AnchorY = here.Y; Settle = 0; CombTicks = 0; return; }
            if (Settle < SettleTurns) { Settle++; if (Settle == SettleTurns && o.IsPlayer()) QebMx.Note(o, "The hive settles; a Comb forms around you."); return; }
            var z = here.ParentZone;
            if (++CombTicks % 12 == 0) QebMechanics.CounterAdd(o, QebHive.Brood, 1);   // Brood refills twice as fast inside
            for (int i = 0; i < ds.Count; i++) { var d = ds[i]; if (Settled(d.CurrentCell)) QebMechShift.Grant(d, o, "hive.comb", "{{G|combed}}", "AV", DroneAv, 2); }
            // intruders: -DV while inside, marked as trespassers once per 10 turns (bounded scan, radius <= 8)
            int marked = 0;
            for (int dy = -Radius; dy <= Radius; dy++)
                for (int dx = -Radius; dx <= Radius; dx++)
                {
                    var cell = ApexGeo.At(z, AnchorX + dx, AnchorY + dy); if (cell == null) continue;
                    var objs = cell.Objects;
                    for (int j = 0, m = objs.Count; j < m && marked < 16; j++)
                    {
                        var h = objs[j]; if (h.Brain == null || h == o || !ApexCombat.Alive(h) || !QebWorld.Hostile(o, h) || QebWorld.Protected(h, false)) continue;
                        if (!QebMx.TickCharge(QebCharge.Effects, h)) return;
                        QebMechShift.Grant(h, o, "hive.comb", "{{r|trespassing}}", "DV", -HostileDv, 2); marked++;
                        if (QebMechanics.Gate(o, QebMechanics.KAfflict, h, 10, 0xC0B)) QebMechanics.MarkAdd(o, h, 1);
                    }
                }
        }
        void CarryTick(GameObject o, Cell here)
        {
            if (Pending <= 0) return;
            string why;
            while (Pending > 0)
            {
                string variant = PeekCarried(o);   // M4-followups: the drone comes back as what it was
                if (QebHive.Bud(o, here, 2, variant, Source, QebPolicy.Discriminating, ref QebMx.TickBudget(), out why) == null) { if (why != null && why.IndexOf("as many", StringComparison.Ordinal) >= 0) { Pending = 0; o.RemoveStringProperty(CarryingProp); } break; }
                NextCarried(o); Pending--; LastCount++;
            }
            if (Pending <= 0) o.RemoveStringProperty(CarryingProp);
        }
        static string PeekCarried(GameObject o)
        {
            string q = o.GetStringProperty(CarryingProp, null); if (string.IsNullOrEmpty(q)) return "kinmote";
            int cut = q.IndexOf(','); return cut == 0 ? "kinmote" : cut < 0 ? q : q.Substring(0, cut);
        }
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            var d = E.Damage;
            if (Role == "collective" && Duration > 0 && Share > 0 && d != null && d.Amount > 1 && Object != null && !QebWorld.InFamily(QebWorld.FamRedirect) && !QebVital.SelfPay)
            {
                try { Split(d, E.Actor); } catch (Exception ex) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB collective failed: " + ex.Message); }
            }
            return base.HandleEvent(E);
        }
        void Split(Damage d, GameObject attacker)
        {
            if (Passive)
            {
                var fx = Object.Effects;   // a timed collective (ultimate) supersedes the innate share
                for (int i = 0, m = fx.Count; i < m; i++) { var p = fx[i] as QebHivePulse; if (p != null && p != this && !p.Passive && p.Role == "collective" && p.Duration > 0 && p.Share >= Share) return; }
            }
            var here = Object.CurrentCell; if (here == null) return;
            QebHive.Drones(Object, ds, here, Link);
            for (int i = ds.Count - 1; i >= 0; i--) if (ds[i] == attacker) ds.RemoveAt(i);
            int n = Math.Min(8, ds.Count); if (n == 0) { ds.Clear(); return; }
            int cut = d.Amount * Math.Min(Passive ? 50 : 80, Share) / 100; if (cut <= 0) { ds.Clear(); return; }
            int per = cut / n, rest = cut - per * n, nearest = 0, nd = int.MaxValue;
            for (int i = 0; i < n; i++) { int dist = ApexGeo.Dist(here, ds[i].CurrentCell); if (dist < nd) { nd = dist; nearest = i; } }
            for (int i = 0; i < n; i++)
            {
                int amt = per + (i == nearest ? rest : 0);
                d.Amount -= QebWorld.Transfer(Object, null, ds[i], amt, "the shared wound", QebPolicy.Precise);
            }
            ds.Clear();
        }
    }

    // C-EFFECT `hive.converge` target ("Signalled"): for its duration the owner's drones within 8 that have no target
    // turn to it each turn. One signalled target per owner (the previous one is released).
    [Serializable]
    public class QebSignalled : QebMechFx
    {
        static readonly List<GameObject> ds = new List<GameObject>(24);
        public QebSignalled() { DisplayName = "{{r|signalled}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject owner, string source, int turns)
        {
            if (h == null || owner == null) return false;
            string prev = owner.GetStringProperty(QebHive.SignalProp);
            if (!string.IsNullOrEmpty(prev) && prev != h.ID)
            {
                var old = QebMx.Find(owner, prev);
                if (old != null) { var fx = old.Effects; for (int i = fx.Count - 1; i >= 0; i--) { var s = fx[i] as QebSignalled; if (s != null && s.CasterID == owner.ID) old.RemoveEffect(s); } }
            }
            owner.SetStringProperty(QebHive.SignalProp, h.ID);
            var e = Find<QebSignalled>(h, null);
            if (e != null && e.CasterID == owner.ID) { e.Duration = Math.Max(e.Duration, turns); return true; }
            e = new QebSignalled(); e.Bind(owner, source, false); e.Duration = Math.Max(1, turns);
            return h.ApplyEffect(e, owner);
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "A hive's drones are hunting it."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            var c = Duration > 0 ? LiveCaster : null;
            if (c != null && Object.CurrentCell != null)
            {
                QebHive.Drones(c, ds, Object.CurrentCell, 8);
                for (int i = 0; i < ds.Count; i++) { var b = ds[i].Brain; if (b != null && b.Target == null) b.Target = Object; }
                ds.Clear();
            }
            else if (Duration > 0 && c == null) Duration = 0;
            return base.HandleEvent(E);
        }
    }

    // C-EFFECT `hive.bore` (core): open Bores (max 7). +4% damage taken per Bore; every natural-weapon hit bites once more
    // per Bore (one deferred packet, 1d3 per Bore). Closed by the ultimate (coalesce) or by evolution.
    [Serializable]
    public class QebBores : QebMechFx
    {
        public const int Max = 7;
        public int Count, Stage, Rank = 1;
        public QebBores() { DisplayName = "{{r|bored}}"; Duration = 1; }
        public static int Open(GameObject o, string source, int n, int stage, int rank)
        {
            if (o == null || n <= 0) return 0;
            var e = Find<QebBores>(o, null);
            if (e == null) { e = new QebBores { Stage = stage, Rank = rank }; e.Bind(o, source, true); if (!o.ApplyEffect(e, o)) return 0; e = Find<QebBores>(o, null); if (e == null) return 0; }
            int before = e.Count; e.Count = Math.Min(Max, e.Count + n);
            if (e.Count >= Max && before < Max && o.IsPlayer()) QebMx.Note(o, "The seventh Bore opens.");
            return e.Count - before;
        }
        public static int Close(GameObject o) { var e = Find<QebBores>(o, null); if (e == null) return 0; int n = e.Count; o.RemoveEffect(e); return n; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return Count + " open Bore" + (Count == 1 ? "" : "s") + ": +" + Count + " bite on natural hits, +" + 4 * Count + "% damage taken."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeTookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            if (Count > 0 && E.Damage != null && E.Damage.Amount > 0) E.Damage.Amount += Math.Max(1, E.Damage.Amount * 4 * Count / 100);
            return base.HandleEvent(E);
        }
        public override void Register(GameObject Object, IEventRegistrar Registrar) { Registrar.Register("AttackerAfterDamage"); base.Register(Object, Registrar); }
        public override bool FireEvent(Event E)
        {
            if (E.ID == "AttackerAfterDamage" && Count > 0 && !QebWorld.Busy)
            {
                try
                {
                    var def = E.GetGameObjectParameter("Defender"); var w = E.GetGameObjectParameter("Weapon");
                    if (def != null && def != Object && w != null && w.IsNatural() && ApexCombat.Alive(def) && QebMechanics.Gate(Object, QebMechanics.KAfflict, def, 1, 0xB0E))
                    {
                        int amt = 0; for (int i = 0; i < Count; i++) amt += XRL.Rules.Stat.Random(1, 3);
                        QebMx.React(Object, def, "Physical", amt, 4 + Stage, "the open Bores", QebPolicy.Discriminating, QebWorld.FamNone);
                    }
                }
                catch (Exception ex) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB bores failed: " + ex.Message); }
            }
            return base.FireEvent(E);
        }
    }

    // C-EFFECT `hive.edict` (target): Bound under the comb-law. When it damages the owner, one of the owner's drones or an
    // ally, it is Named, takes Holy (deferred, family 2) and is Paralyzed for 1 turn; at most once per turn. A Bound
    // creature that keeps the peace is never harmed.
    [Serializable]
    public class QebBound : QebMechFx
    {
        public int Low, High, Stage, Rank = 1;
        public QebBound() { DisplayName = "{{Y|bound}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, int turns, int lo, int hi, int stage, int rank)
        {
            var e = Find<QebBound>(h, null);
            if (e != null && e.CasterID == caster.ID) { e.Duration = Math.Max(e.Duration, turns); e.Low = Math.Max(e.Low, lo); e.High = Math.Max(e.High, hi); return true; }
            if (e != null) return false;
            e = new QebBound { Low = Math.Max(1, lo), High = Math.Max(Math.Max(1, lo), hi), Stage = stage, Rank = rank };
            e.Bind(caster, source, false); e.Duration = Math.Max(1, Math.Min(8, turns));
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_MENTAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Bound by comb-law: harming the hive brings judgment (" + Low + "-" + High + " Holy) and a moment's paralysis."; }
        public override void Register(GameObject Object, IEventRegistrar Registrar) { Registrar.Register("AttackerAfterDamage"); base.Register(Object, Registrar); }
        public override bool FireEvent(Event E)
        {
            if (E.ID == "AttackerAfterDamage" && Duration > 0 && !QebWorld.Busy)
            {
                try
                {
                    var owner = LiveCaster; var def = E.GetGameObjectParameter("Defender");
                    if (owner != null && def != null && def != Object && (def == owner || QebHive.IsDrone(owner, def) || QebWorld.Ally(owner, def)) && QebMechanics.Gate(owner, QebMechanics.KAfflict, Object, 1, 0xED1))
                    {
                        QebNamedMark.Grant(Object, owner, Source, "Named", 10, 0);
                        var scope = QebScale.Enter(Stage, Rank);
                        try { QebMx.React(owner, Object, "Holy", ApexCombat.Roll(Low, High), 6 + Stage, "the comb-law", QebPolicy.Precise, QebWorld.FamRetaliate); }
                        finally { QebScale.Exit(scope); }
                        if (QebMx.TickCharge(QebCharge.Effects, Object)) Object.ApplyEffect(new Paralyzed(1, 0), owner);
                    }
                }
                catch (Exception ex) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB bound failed: " + ex.Message); }
            }
            return base.FireEvent(E);
        }
    }

    // C-EFFECT `hive.lattice` (core): virtual jewels (no node spawn blueprint exists: deviation) stored as a string
    // "x,y,expiry,len;..." in this zone (Zone). Max 6 permanent jewels plus up to 8 temporary ones (ultimates, outside the
    // cap); threads are recomputed each turn between jewels (and permanent jewels to the core) within thread length with a
    // clear line, max 12. A creature on a thread cell is snared once per turn (C-LEDGER KMove) and, when CrossHigh is set
    // (ultimate), cut for CrossLow-CrossHigh (deferred). Hostiles only unless the technique was Indiscriminate.
    [Serializable]
    public class QebLattice : QebMechFx
    {
        public const int MaxNodes = 6, MaxTemp = 8, MaxThreads = 12;
        public string Nodes = "", Zone = ""; public int CrossLow, CrossHigh, Policy = 1;
        // M7 (run mech-a6): "Salt the Threads With Hunger" (drain, mode thread). While HungerUntil is ahead, every creature
        // on a thread or within 1 of a jewel that is not the owner's own spawn (allies included, as the row says) takes
        // a native LifeDrain for 3 turns, once per creature per cast. The row was parsed but had no behaviour before.
        public long HungerUntil; public int HungerLevel; public string HungerDice = "";
        public static int JewelsOf(GameObject o)
        {
            var e = o == null ? null : Find<QebLattice>(o, null); if (e == null) return 0; e.Parse();
            var z = o.CurrentZone; return z != null && e.Zone == z.ZoneID ? e.count : 0;
        }
        public static int Seeing(GameObject o, Cell cell)
        {
            var e = o == null || cell == null ? null : Find<QebLattice>(o, null); if (e == null) return 0; e.Parse();
            var z = o.CurrentZone; if (z == null || e.Zone != z.ZoneID) return 0; int n = 0;
            for (int i = 0; i < e.count; i++) { var nc = ApexGeo.At(z, e.nx[i], e.ny[i]); if (nc != null && ApexGeo.Clear(nc, cell)) n++; }
            return n;
        }
        public static bool Salt(GameObject o, int turns, int level, string dice)
        {
            var e = o == null ? null : Find<QebLattice>(o, null); if (e == null) return false;
            e.HungerUntil = XRLCore.CurrentTurn + Math.Max(1, turns); e.HungerLevel = Math.Max(1, level); e.HungerDice = dice ?? "1d4+2"; return true;
        }
        [NonSerialized] bool parsed; [NonSerialized] int count;
        [NonSerialized] int[] nx, ny, nlen; [NonSerialized] long[] nexp;
        static readonly int[] ta = new int[MaxThreads + MaxNodes], tb = new int[MaxThreads + MaxNodes];
        public QebLattice() { DisplayName = "{{c|lattice}}"; Duration = 1; }
        public static QebLattice Get(GameObject o, string source)
        {
            var e = Find<QebLattice>(o, null); var z = o.CurrentZone;
            if (e != null) { e.Parse(); if (z != null && e.Zone != z.ZoneID) { e.Nodes = ""; e.count = 0; e.Zone = z.ZoneID ?? ""; } return e; }
            e = new QebLattice { Zone = z == null ? "" : z.ZoneID ?? "" }; e.Bind(o, source, true);
            return o.ApplyEffect(e, o) ? Find<QebLattice>(o, null) : null;
        }
        public static int PermanentCount(GameObject o) { var e = Find<QebLattice>(o, null); return e == null ? 0 : e.PermanentCount(); }
        void Parse()
        {
            if (parsed) return; parsed = true; count = 0;
            nx = new int[MaxNodes + MaxTemp]; ny = new int[MaxNodes + MaxTemp]; nlen = new int[MaxNodes + MaxTemp]; nexp = new long[MaxNodes + MaxTemp];   // once per instance (load)
            if (string.IsNullOrEmpty(Nodes)) return;
            var parts = Nodes.Split(';');   // once per load
            for (int i = 0; i < parts.Length && count < nx.Length; i++)
            {
                var f = parts[i].Split(','); if (f.Length < 4) continue;
                int x, y, l; long ex;
                if (int.TryParse(f[0], out x) && int.TryParse(f[1], out y) && long.TryParse(f[2], out ex) && int.TryParse(f[3], out l)) { nx[count] = x; ny[count] = y; nexp[count] = ex; nlen[count] = l; count++; }
            }
        }
        void Write()
        {
            var sb = new System.Text.StringBuilder(count * 12);
            for (int i = 0; i < count; i++) { if (i > 0) sb.Append(';'); sb.Append(nx[i]).Append(',').Append(ny[i]).Append(',').Append(nexp[i]).Append(',').Append(nlen[i]); }
            Nodes = sb.ToString();
        }
        void RemoveAt(int i) { for (int j = i; j < count - 1; j++) { nx[j] = nx[j + 1]; ny[j] = ny[j + 1]; nexp[j] = nexp[j + 1]; nlen[j] = nlen[j + 1]; } count--; }
        public int PermanentCount() { Parse(); int n = 0; for (int i = 0; i < count; i++) if (nexp[i] == 0) n++; return n; }
        public void RemoveOldestPermanent() { Parse(); for (int i = 0; i < count; i++) if (nexp[i] == 0) { RemoveAt(i); Write(); return; } }
        public bool Add(Cell cell, int turns, int len)
        {
            Parse(); if (cell == null) return false;
            for (int i = 0; i < count; i++) if (nx[i] == cell.X && ny[i] == cell.Y) return false;
            if (turns > 0) { int temp = 0; for (int i = 0; i < count; i++) if (nexp[i] != 0) temp++; if (temp >= MaxTemp) return false; }
            else if (PermanentCount() >= MaxNodes) return false;
            if (count >= nx.Length) return false;
            nx[count] = cell.X; ny[count] = cell.Y; nexp[count] = turns > 0 ? XRLCore.CurrentTurn + turns : 0; nlen[count] = len; count++;
            Write(); return true;
        }
        // Threads: pairs (a, b) of node indexes; b = -1 is the core. Returns the thread count (<= MaxThreads).
        int Threads(Cell core)
        {
            var z = core.ParentZone; int t = 0;
            for (int i = 0; i < count && t < MaxThreads; i++)
            {
                var ci = ApexGeo.At(z, nx[i], ny[i]); if (ci == null) continue;
                for (int j = i + 1; j < count && t < MaxThreads; j++)
                {
                    var cj = ApexGeo.At(z, nx[j], ny[j]); if (cj == null) continue;
                    if (ApexGeo.Dist(ci, cj) <= Math.Min(nlen[i], nlen[j]) && ApexGeo.Clear(ci, cj)) { ta[t] = i; tb[t] = j; t++; }
                }
                if (nexp[i] == 0 && t < MaxThreads && ApexGeo.Dist(ci, core) <= nlen[i] && ApexGeo.Clear(ci, core)) { ta[t] = i; tb[t] = -1; t++; }
            }
            return t;
        }
        // Creatures lying on threads attached to the node at `cell` (pluck). Bounded by `cap`.
        public void Attached(Cell cell, GameObject owner, List<GameObject> into, int cap)
        {
            Parse(); var core = owner.CurrentCell; if (core == null) return;
            int t = Threads(core), k = -1;
            for (int i = 0; i < count; i++) if (nx[i] == cell.X && ny[i] == cell.Y) k = i;
            for (int i = 0; i < t && into.Count < cap; i++) if (ta[i] == k || tb[i] == k) Walk(core, ta[i], tb[i], owner, into, cap);
        }
        public void PreviewThreads(ApexShape s, Cell cursor, int len)
        {
            Parse(); var z = cursor.ParentZone;
            for (int i = 0; i < count; i++)
            {
                var ci = ApexGeo.At(z, nx[i], ny[i]); if (ci == null) continue;
                s.Add(ci, ApexShape.Node);
                if (ApexGeo.Dist(ci, cursor) <= Math.Min(len, nlen[i]) && ApexGeo.Clear(ci, cursor)) ApexGeo.Segment(s, ci, cursor, ApexShape.Cross);
            }
        }
        // True when the cell lies on one of o's threads or beside a thread or a jewel (v0.9.4, lattice.demonic signature).
        public static bool Beside(GameObject o, Cell cell)
        {
            var e = o == null || cell == null ? null : Find<QebLattice>(o, null); if (e == null) return false; e.Parse();
            var core = o.CurrentCell; if (core == null || cell.ParentZone != core.ParentZone || e.Zone != core.ParentZone.ZoneID) return false;
            for (int i = 0; i < e.count; i++) { var nc = ApexGeo.At(core.ParentZone, e.nx[i], e.ny[i]); if (nc != null && ApexGeo.Dist(nc, cell) <= 1) return true; }
            for (int i = 0, t = e.Threads(core); i < t; i++) if (e.Walk(core, ta[i], tb[i], o, null, 1, cell)) return true;
            return false;
        }
        // Bresenham walk between two thread ends (exclusive of the ends); collects living creatures. Allocation-free.
        // With `near` it collects nobody and tells whether the thread passes within 1 of that cell.
        bool Walk(Cell core, int a, int b, GameObject owner, List<GameObject> into, int cap, Cell near = null)
        {
            var z = core.ParentZone; int x0 = nx[a], y0 = ny[a], x1 = b < 0 ? core.X : nx[b], y1 = b < 0 ? core.Y : ny[b];
            int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy, guard = 0;
            int x = x0, y = y0;
            while (guard++ < 40 && (near != null || into.Count < cap))
            {
                if (x == x1 && y == y1) break;
                int e2 = 2 * err; if (e2 >= dy) { err += dy; x += sx; } if (e2 <= dx) { err += dx; y += sy; }
                if (x == x1 && y == y1) break;
                var cell = ApexGeo.At(z, x, y); if (cell == null) break;
                if (near != null) { if (ApexGeo.Dist(cell, near) <= 1) return true; continue; }
                foreach (var h in ApexCombat.Creatures(cell, owner)) if (into.Count < cap && !into.Contains(h)) into.Add(h);
            }
            return false;
        }
        static readonly List<GameObject> caught = new List<GameObject>(24);
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override bool SuppressInLookDisplay() { return true; }
        public override string GetDetails() { Parse(); return count + " jewel" + (count == 1 ? "" : "s") + " hang in your lattice."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Duration > 0 && Object != null && !QebWorld.Busy) { try { Pulse(); } catch (Exception ex) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB lattice failed: " + ex.Message); } }
            return base.HandleEvent(E);
        }
        void Pulse()
        {
            Parse(); var o = Object; var core = o.CurrentCell; if (core == null) return;
            if (core.ParentZone.ZoneID != Zone) { count = 0; Nodes = ""; Zone = core.ParentZone.ZoneID ?? ""; CrossLow = CrossHigh = 0; HungerUntil = 0; return; }
            long now = XRLCore.CurrentTurn; bool changed = false;
            for (int i = count - 1; i >= 0; i--) if (nexp[i] != 0 && nexp[i] <= now) { RemoveAt(i); changed = true; }
            if (changed) { Write(); bool temp = false; for (int i = 0; i < count; i++) if (nexp[i] != 0) temp = true; if (!temp) CrossLow = CrossHigh = 0; }
            if (count == 0) return;
            int t = Threads(core); caught.Clear();
            for (int i = 0; i < t && caught.Count < 24; i++) Walk(core, ta[i], tb[i], o, caught, 24);
            var pol = (QebPolicy)Math.Max(0, Math.Min(3, Policy));
            for (int i = 0; i < caught.Count; i++)
            {
                var h = caught[i];
                if (QebWorld.Ally(o, h) && pol != QebPolicy.Indiscriminate || QebWorld.NpcSpares(o, h)) continue;
                if (QebWorld.Protected(h, false) || QebHive.IsDrone(o, h) || !QebMechanics.Gate(o, QebMechanics.KMove, h, 1, 0x1A7)) continue;   // once per turn
                if (!QebMx.TickCharge(QebCharge.Effects, h)) break;
                QebRooted.Grant(h, o, Source, 1, 0, 0, "snare");
                if (CrossHigh > 0) QebMx.React(o, h, "Physical", ApexCombat.Roll(CrossLow, CrossHigh), 6, "the lattice thread", pol == QebPolicy.Protective ? QebPolicy.Discriminating : pol, QebWorld.FamNone);
            }
            if (HungerUntil > now)
            {
                var z = core.ParentZone;
                for (int i = 0; i < count && caught.Count < 24; i++)   // next to a jewel counts as on the web
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            var cell = ApexGeo.At(z, nx[i] + dx, ny[i] + dy); if (cell == null) continue;
                            foreach (var h in ApexCombat.Creatures(cell, o)) if (caught.Count < 24 && !caught.Contains(h)) caught.Add(h);
                        }
                for (int i = 0; i < caught.Count; i++)
                {
                    var h = caught[i];
                    if (QebWorld.NpcSpares(o, h) || QebWorld.Protected(h, false) || QebSpawnFactory.IsOwn(o, h) || !QebVital.Drainable(h) || h.HasEffect<LifeDrain>()) continue;   // v0.6.3.1: a wild caster's hunger never reaches neutral or allied creatures
                    if (!QebMechanics.Gate(o, QebMechanics.KDrain, h, 13, 0x5A17)) continue;   // once per creature per cast (a salting lasts 12 turns at most)
                    if (!QebMx.TickCharge(QebCharge.Effects, h)) break;
                    h.ApplyEffect(new LifeDrain(3, Math.Max(1, HungerLevel), string.IsNullOrEmpty(HungerDice) ? "1d4+2" : HungerDice, o), o);
                }
            }
            else if (HungerUntil != 0) HungerUntil = 0;
            caught.Clear();
        }
    }
}
