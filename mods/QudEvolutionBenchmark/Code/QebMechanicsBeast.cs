using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4c-elemental-beast (beast half): MECHANICS_LIBRARY.md section 4.15 (kirin and dragon mechanics).
//
// Registered ids (IQebMechanicModule QebBeastModule): kirin.hoofprint, kirin.pyrefeed, kirin.consecrate, kirin.footing,
//   kirin.av-theft, kirin.grazenot, kirin.peace, dragon.tide, dragon.crush, dragon.interpose.
// Other library ids are reached only through the registry by id (afflict, redirect) with QebMx.Synth atoms; nothing
//   else is re-registered here. Shared helpers: QebElem (QebMechanicsElemental.cs).
// Saved state: only NEW classes below (Schema = 1): QebConsecration (IPart on the owner; max 1), QebHoofPulse (IPart on
//   a QEB hoofprint spawn), QebHoofTrail / QebFooting / QebPeace / QebInterposeStance (QebMechFx effects). GameObject
//   int properties: qeb.mech.grazenot (passive flag), qeb.mech.tide (ebb/flood toggle), registry lock "consecrate".
// Transient state: scratch lists and the last-left cell of a hoof trail ([NonSerialized], safe to lose on load).
// Native basis (decompile of build 2.0.211.57), VERIFIED_LOCAL:
//   CanBeInvoluntarilyMovedEvent (PooledEvent, cascade 17; a false HandleEvent vetoes Physics.IsMoveable(Involuntary),
//     which native Push and QebWorld.Push/QebMove.Teleport(involuntary) consult): XRL.World/CanBeInvoluntarilyMovedEvent.cs:33-46.
//   GetToHitModifierEvent (Actor, Target, Modifier, Checking "Actor"/"Target"): XRL.World/GetToHitModifierEvent.cs:71-136.
//   LeftCellEvent (IObjectCellInteractionEvent: Object, Cell = destination, Forced): XRL.World/LeftCellEvent.cs.
//   TookDamageEvent (IDamageEvent.Actor/Damage): XRL.World/IDamageEvent.cs.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public sealed class QebBeastModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("kirin.hoofprint", Hoofprint, QebMechFlags.Spawns | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("kirin.pyrefeed", Pyrefeed, QebMechFlags.Harmful | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("kirin.consecrate", Consecrate, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("kirin.footing", Footing, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("kirin.av-theft", AvTheft, QebMechFlags.Harmful | QebMechFlags.Notes, null, AvTheftCheck);
            QebMechanics.Register("kirin.grazenot", Grazenot, QebMechFlags.Passive | QebMechFlags.Beneficial);
            QebMechanics.Register("kirin.peace", Peace, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("dragon.tide", Tide, QebMechFlags.Harmful | QebMechFlags.Moves | QebMechFlags.Notes);
            QebMechanics.Register("dragon.crush", Crush, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("dragon.interpose", Interpose, QebMechFlags.Beneficial | QebMechFlags.Moves | QebMechFlags.Notes);
            QebMechanics.AddHook(QebMechHookKind.Evolve, OnEvolve);
            QebMechanics.AddHook(QebMechHookKind.ZoneChange, OnZone);
            QebMechanics.AddHook(QebMechHookKind.Death, OnZone);
            QebMove.AddAnchor(FootingAnchor);
        }
        // Consecration ends on evolution, zone change and death; the tide toggle returns to Flood on evolution.
        // Self-cast effects (QebHoofTrail, QebFooting, QebInterposeStance) are removed by the Effects module (C-EFFECT).
        static void OnEvolve(GameObject o) { if (o == null) return; QebConsecration.End(o); o.RemoveIntProperty(QebElem.TideProp); }
        static void OnZone(GameObject o) { if (o != null) QebConsecration.End(o); }
        static string FootingAnchor(GameObject o) { var f = o == null ? null : QebMechFx.Find<QebFooting>(o, null); return f != null && f.Planted() ? (o.IsPlayer() ? "you" : o.t()) + " will not be moved from this ground." : null; }

        // =============================================================================================================
        // kirin.hoofprint (4.15): spawn kind "hoofprint" (C-SPAWN, fields group) on cells of the line / shape, plus a
        // trail window (QebHoofTrail) that leaves one print per turn on the cell the kirin left. Max 6 live prints;
        // Spawns budget per print (factory). Ember (heat toward the owner's core) or heal tile (Holy/Verdant/Tide rows).
        // Graze-not: prints never heat terrain or plants (creatures on the print only).
        // =============================================================================================================
        static readonly List<GameObject> live = new List<GameObject>(24);
        internal static int LivePrints(GameObject owner)
        {
            QebMechanics.SpawnLive(owner, live); int n = 0;
            for (int i = 0; i < live.Count; i++) { var k = QebSpawnFactory.KindOf(live[i]); if (k != null && k.Id == "hoofprint") n++; }
            live.Clear(); return n;
        }
        // One print (shared by the cast and the trail). Returns true when placed.
        internal static bool Print(GameObject owner, Cell cell, int turns, string mode, int stage, string techId, QebPolicy policy, ref QebBudget b)
        {
            if (owner == null || cell == null || LivePrints(owner) >= 6) return false;
            string why; var o = QebSpawnFactory.Create(owner, "hoofprint", cell, turns, policy, ref b, out why, techId);
            if (o == null) return false;
            var p = o.RequirePart<QebHoofPulse>(); p.Mode = mode; p.Stage = stage;
            return true;
        }
        static string PrintMode(QebMechContext c, QebMechAtom a)
        {
            string m = QebElem.Str(c, a, "effect");
            if (m != null && (m.IndexOf("heal", StringComparison.OrdinalIgnoreCase) >= 0)) return "heal";
            if (c.Tech != null && c.Tech.Id != null && (c.Tech.Id.IndexOf(".holy", StringComparison.Ordinal) >= 0 || c.Tech.Id.IndexOf(".verdant", StringComparison.Ordinal) >= 0)) return "heal";
            return "ember";
        }
        static int Hoofprint(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Facts == null && (c.Actor == null || c.Origin == null)) return 0;
            bool law = QebElem.Law(c);
            int turns = QebMx.Clamp(QebElem.Num(c, a, "ember_turns", "turns", 4 + c.Stage), 2, 20);
            int want = QebMx.Clamp(QebElem.Num(c, a, "embers", QebElem.Num(c, a, "ember_nodes", 3)), 1, 6);
            if (law) want = 1;   // U-22: one spawn per beat
            if (c.Facts != null) return c.Note("count", want, "turns", turns);
            string mode = PrintMode(c, a); int n = 0;
            if (c.Ultimate)      // "Twelve embers ring the disc"
            {
                int all = QebMx.Clamp(QebElem.Num(c, a, "embers", 3), 1, 12); string why = null;
                return QebSpawnFactory.Ring(c, "hoofprint", c.Share(all), all, c.Radius, turns, o => { var p = o.RequirePart<QebHoofPulse>(); p.Mode = mode; p.Stage = c.Stage; }, ref why);
            }
            if (c.Shape != null)
                for (int i = 0; i < c.Shape.Cells.Count && n < want; i++)
                {
                    var cell = c.Shape.Cells[i]; if (cell == c.Actor.CurrentCell || QebSpawnFactory.HasCreature(cell)) continue;
                    if (Print(c.Actor, cell, turns, mode, c.Stage, c.Tech.Id, c.Policy, ref c.Budget)) n++;
                    else if (LivePrints(c.Actor) >= 6) break;
                }
            // The trail window (casts only): one print per turn on the cell the kirin leaves.
            if (!law && c.Phase == QebMechPhase.Cast) { QebHoofTrail.Arm(c.Actor, c.Tech.Id, mode, c.Stage, turns, c.Policy); n++; }
            return n;
        }

        // =============================================================================================================
        // kirin.pyrefeed (4.15): C-COUNTER (Auspice; Portent on Demonic rows, which is the counter those forms carry).
        // +1 per burning creature nearby, once per creature per turn (C-LEDGER). Resolver: the fires in the shape are
        // eaten (benign Extinguish; fires_eaten_cap 10; heal_per_fire), burning foes have the fire pulled out.
        // =============================================================================================================
        static int Pyrefeed(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Facts == null && (c.Actor == null || c.Shape == null)) return 0;
            bool law = QebElem.Law(c), resolver = c.AtomIndex == 0 && !law;
            string row = QebElem.Demonic(c) ? "Portent" : "Auspice";
            int fcap = QebMx.Clamp(QebElem.Num(c, a, "fires_eaten_cap", 10), 0, 10), each = QebMx.Clamp(QebElem.Num(c, a, "heal_per_fire", 3), 0, 6), bd = QebElem.Num(c, a, "burning_creature_damage", 0);
            if (c.Facts != null) return c.Note("fires", resolver ? fcap : 0, "heal", resolver ? each : 0, "damage", resolver && bd > 0 ? c.Scale(bd) + c.Rank : 0);
            int gain = 0, fires = 0, heal = 0;
            for (int i = 0; i < c.Shape.Cells.Count && i < 128; i++)
            {
                var cell = c.Shape.Cells[i]; var objs = cell.Objects;
                for (int j = objs.Count - 1; j >= 0; j--)
                {
                    if (j >= objs.Count) continue; var o = objs[j]; if (o == c.Actor || !o.IsAflame()) continue;
                    if (o.Brain != null && ApexCombat.Alive(o))
                    {
                        if (QebMechanics.Gate(c.Actor, QebElem.KPyre, o, 1)) gain++;   // once per creature per turn
                        if (resolver && fires < fcap && QebMx.Harm(c, o) && QebWorld.Extinguish(c.Actor, o, c.Policy, ref c.Budget))
                        {
                            // M7 (run mech-b3): "Burning hostiles and neutrals ... are extinguished, take 10-24 plus your
                            // effective rank in Heat, and you heal half of it." Before, the fire was put out for the
                            // plant heal and a strike rider burned every hostile in the disc, burning or not.
                            fires++;
                            if (bd <= 0) heal += each;
                            else { int dealt = c.Strike(o, "Heat", c.Roll(bd, bd) + c.Rank, c.Pen(0)); if (dealt > 0) heal += dealt / 2; }
                        }
                    }
                    else if (resolver && fires < fcap && QebWorld.Extinguish(c.Actor, o, QebWorld.AreaPolicy(c.Policy), ref c.Budget)) { fires++; heal += each; }
                }
            }
            if (resolver) gain += fires / 3;
            if (gain > 0) QebMechanics.CounterAdd(c.Actor, row, gain);
            if (heal > 0) QebVital.Heal(c.Actor, c.Actor, heal);
            return gain + fires;
        }

        // =============================================================================================================
        // kirin.consecrate (4.15): one consecrated disc per owner (QebConsecration part; max 1, a new one replaces the
        // old). Each turn: the owner and allies inside heal ally_regen (heal cap 25%/turn), hostiles inside gain Dread
        // (afflict state, once per 3 turns per creature). Ends on expiry, zone change, evolution and death.
        // =============================================================================================================
        static int Consecrate(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Facts == null && (c.Actor == null || c.Origin == null)) return 0;
            bool law = QebElem.Law(c);
            var center = c.Tech.SelfCentred ? c.Origin : (c.Cursor ?? c.Origin);
            if (law && c.Shape != null && c.Shape.Center != null) center = c.Shape.Center;
            int r = QebMx.Clamp(QebElem.Num(c, a, "consecrated_radius", c.Radius > 0 ? c.Radius : 2), 1, 4);
            int turns = QebMx.Clamp(QebElem.Num(c, a, "consecrated_turns", QebElem.Num(c, a, "stone_turns", "turns", 10)), 2, 30);
            int regen = QebMx.Clamp(QebElem.Num(c, a, "ally_regen", 2 + c.Stage / 2), 0, 10), dread = QebMx.Clamp(QebElem.Num(c, a, "hostile_dread", 1), 0, 3);
            if (c.Facts != null) return c.Note("radius", r, "turns", turns, "regen", regen, "dread", dread);
            var cur = c.Actor.GetPart<QebConsecration>();
            if (law && cur != null && cur.Active()) { QebMechanics.Lock(c.Actor, QebConsecration.LockKey, Math.Max(QebMechanics.LockLeft(c.Actor, QebConsecration.LockKey), turns)); return 1; }
            QebConsecration.Set(c.Actor, center, r, turns, regen, dread, c.Tech.Id, c.Stage, c.Rank, c.Policy);
            return 1;
        }

        // =============================================================================================================
        // kirin.footing (4.15): while standing still, immunity to push, pull, knockback and forced relocation: the
        // QebFooting effect vetoes CanBeInvoluntarilyMovedEvent (native) and answers QebMove.Anchored (QEB moves). A
        // voluntary step ends it. Footing level 1..3; duration from `duration`/`turns`.
        // =============================================================================================================
        static int Footing(QebMechContext c, QebMechAtom a)
        {
            if (c.Actor == null && c.Facts == null || c.Phase == QebMechPhase.Reaction) return 0;
            int level = QebMx.Clamp(QebElem.Num(c, a, "footing", QebElem.Num(c, a, "owner_footing", 3)), 1, 3);
            int turns = c.Phase == QebMechPhase.Passive ? 0 : QebMx.Clamp(QebElem.Num(c, a, "duration", "turns", 10), 1, 30);
            if (c.Facts != null) return c.Note("level", level, "turns", turns);
            if (c.Str(a, "target", null) == "friends") { int n = 0; foreach (var f in QebMx.Friends(c)) if (QebMx.Help(c, f) && c.Charge(QebCharge.Effects) && QebFooting.Grant(f, c.Actor, c.Tech.Id, level, turns)) n++; return n; }
            return QebFooting.Grant(c.Actor, c.Actor, c.Tech.Id, level, turns) ? 1 : 0;
        }

        // =============================================================================================================
        // kirin.av-theft (4.15): eats Corroded stacks (QebAffliction "corroded") off victims: +1 caster AV per stack
        // (C-EFFECT QebMechShift, caster gain cap +6), heal 3 and 2 Acid per stack. Without stacks: a StatShifter pair,
        // target AV -amount (never below 0) and caster AV +amount (cap +6), same turns.
        // =============================================================================================================
        // M7 (run mech-b3): with no Corroded stack and no armour to strip in the disc the cast committed and did nothing.
        const string NoRust = "there is no rust to eat and no armour to strip within reach.";
        internal static string AvTheftCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            var o = c.Origin; if (a.Index != 0 || c.Actor == null || o == null || c.Phase != QebMechPhase.Cast) return null;
            var center = c.Tech.SelfCentred ? o : (cursor ?? o); int r = Math.Max(1, c.Radius); var z = o.ParentZone;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    var cell = ApexGeo.At(z, center.X + dx, center.Y + dy); if (cell == null) continue; var objs = cell.Objects;
                    for (int k = 0, m = objs.Count; k < m; k++)
                    {
                        var h = objs[k]; if (h == c.Actor || h.Brain == null || !QebMx.Harm(c, h)) continue;
                        if (h.Stat("AV") > 0) return null;
                        var fx = h.Effects; for (int j = 0, q = fx.Count; j < q; j++) { var x = fx[j] as QebAffliction; if (x != null && x.Variant == "corroded" && x.Stacks > 0) return null; }
                    }
                }
            return NoRust;
        }
        static int AvTheft(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Actor == null && c.Facts == null) return 0;
            const int most = 6, bite = 2, mend = 3;
            int amount = QebMx.Clamp(QebElem.Num(c, a, "amount", 1 + c.Stage / 2), 1, 6), turns = QebMx.Clamp(QebElem.Num(c, a, "turns", 20), 1, 40);
            if (c.Facts != null) return c.Note("av", amount, "turns", turns, "most", most, "damage", bite, "heal", mend);
            var list = c.Victims; int n = 0, eaten = 0, paired = 0;
            for (int i = 0; i < list.Count && i < 32; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                QebAffliction rust = null; var fx = h.Effects;
                for (int j = 0, m = fx.Count; j < m; j++) { var x = fx[j] as QebAffliction; if (x != null && x.Variant == "corroded" && x.Stacks > 0) { rust = x; break; } }
                if (rust != null)
                {
                    int s = rust.Stacks; h.RemoveEffect(rust); eaten += s; n++;
                    c.Strike(h, "Acid", bite * s, c.Pen(0));
                    continue;
                }
                if (QebElem.Law(c) && !QebMechanics.Gate(c.Actor, QebElem.KAvTheft, h, 3)) continue;
                int av = Math.Max(0, h.Stat("AV")), take = Math.Min(amount, av);
                if (take <= 0 || !c.Charge(QebCharge.Effects)) continue;
                if (QebMechShift.Grant(h, c.Actor, c.Tech.Id, "{{r|stripped}}", "AV", -take, turns)) { paired += take; n++; }
            }
            int gain = eaten + paired;
            if (gain > 0)
            {
                var old = QebMechShift.Find(c.Actor, c.Tech.Id, "AV"); int have = old == null ? 0 : old.Amount;
                int now = Math.Min(most, have + gain);
                if (now > have) QebMechShift.Grant(c.Actor, c.Actor, c.Tech.Id, "{{Y|gilded}}", "AV", now, turns);
                if (eaten > 0) QebVital.Heal(c.Actor, c.Actor, mend * eaten);
            }
            if (n == 0 && c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast) { c.Reason = NoRust; return -1; }
            return n;
        }

        // =============================================================================================================
        // kirin.grazenot (4.15): passive flag on the kirin (int property). Hoofprints and Protective writes of this pair
        // of files never touch vegetation terrain while it is set (caster-sourced T1 vegetation skipped).
        // =============================================================================================================
        static int Grazenot(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase != QebMechPhase.Passive || c.Actor == null) return 0;
            if (c.Actor.GetIntProperty(QebElem.GrazeProp, 0) != 1) c.Actor.SetIntProperty(QebElem.GrazeProp, 1);
            return 1;
        }

        // =============================================================================================================
        // kirin.peace (4.15): substitute - hostiles hit by the row strike at -10 to hit (QebPeace, GetToHitModifierEvent)
        // and are Hindered for `turns`; the kirin's own damage ends the peace on that creature.
        // =============================================================================================================
        static int Peace(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Actor == null && c.Facts == null) return 0;
            int turns = QebMx.Clamp(QebElem.Num(c, a, "peace_turns", 3), 1, 10), n = 0;
            const int slow = 10; if (c.Facts != null) return c.Note("turns", turns, "slow", c.HinderAmount(slow), "slow_turns", c.HinderTurns(turns));
            var list = c.Victims;
            for (int i = 0; i < list.Count && n < 48; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true) || !c.Charge(QebCharge.Effects)) continue;
                if (QebPeace.Grant(h, c.Actor, c.Tech.Id, turns)) { ApexCombat.Hinder(c.Actor, h, "Kirin's Peace", turns, move: slow); n++; }
            }
            return n;
        }

        // =============================================================================================================
        // dragon.tide (4.15): alternating Flood (push away, flood_push) and Ebb (pull toward, ebb_pull); law beats
        // alternate by beat parity, casts by the qeb.mech.tide toggle. Pushes budget (QebWorld.Push); anchored, flying,
        // important creatures stay. Soaked via the registry afflict; one floodwater spawn on Flood beats.
        // =============================================================================================================
        static int Tide(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Facts == null && (c.Actor == null || c.Origin == null) || c.Policy == QebPolicy.Protective) return 0;
            int push = QebMx.Clamp(QebElem.Num(c, a, "flood_push", 1), 1, 2), pull = QebMx.Clamp(QebElem.Num(c, a, "ebb_pull", 1), 1, 2), wet = QebMx.Clamp(QebElem.Num(c, a, "floodwater_turns", 6), 2, 20);
            bool soaks = QebElem.Has(c, a, "soaked") || QebElem.Has(c, a, "soaked_stacks");
            if (c.Facts != null) { if (soaks) QebElem.Inline(c, QebMx.Synth(a, 2, "afflict", "variant", "soaked")); return c.Note("push", push, "pull", pull, "turns", wet); }
            bool law = QebElem.Law(c), flood;
            if (law) flood = (c.Beat & 1) == 1;
            else { flood = c.Actor.GetIntProperty(QebElem.TideProp, 0) == 0; c.Actor.SetIntProperty(QebElem.TideProp, flood ? 1 : 0); }
            int dist = flood ? push : pull, n = 0;
            var list = c.Victims;
            for (int i = 0; i < list.Count && i < 32; i++)
            {
                var h = list[i]; var hc = h == null ? null : h.CurrentCell;
                if (hc == null || !QebMx.Harm(c, h) || h.IsFlying || h.IsImportant() || QebMove.Anchored(h) != null) continue;
                if (!flood && ApexGeo.Dist(hc, c.Origin) <= 1) continue;
                string dir = flood ? ApexCombat.Toward(c.Origin, hc) : ApexCombat.Toward(hc, c.Origin);
                if (dir != null && QebWorld.Push(c.Actor, h, dir, 500, dist, c.Policy, ref c.Budget)) n++;
            }
            if (soaks) n += QebElem.Inline(c, QebMx.Synth(a, 2, "afflict", "variant", "soaked"));
            if (flood)
            {
                string why = null; var at = list.Count > 0 && list[0] != null && list[0].CurrentCell != null ? list[0].CurrentCell : (c.Cursor ?? c.Origin);
                n += QebElem.Water(c, "floodwater", at, 1, wet, ref why);
            }
            return n;
        }

        // =============================================================================================================
        // dragon.crush (4.15): Pressure stacks through the registry afflict (variant pressure, stacks from the row's
        // pressure keys, cap stacks_cap or the afflict default 5). At the cap afflict calls dragon.crush back in the
        // Reaction phase on that one bearer: one Shear burst, then the pressure is removed (burst once per bearer per
        // cap; C-LEDGER once per turn). crush_all on ultimate fronts bursts every pressured victim (+bonus per stack).
        // =============================================================================================================
        static readonly string[] pressureKeys = { "pressure_stacks", "pressure_per_beat", "indicted_pressure_per_beat", "hostile_pool_pressure", "well_pressure", "pressure" };
        static int Crush(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Actor == null && c.Facts == null) return 0;
            int lo, hi; QebMx.Range(c, QebElem.Src(c, a, "burst"), "burst", 8 + 3 * c.Stage, 14 + 4 * c.Stage, out lo, out hi);
            if (c.Facts != null) c.Note("burst", c.Span(lo, hi));   // and the pressure below
            if (c.Phase == QebMechPhase.Reaction)
            {
                int done = 0;
                for (int i = 0; i < c.Foes.Count; i++) if (Burst(c, c.Foes[i], lo, hi, 0)) done++;
                return done;
            }
            int n = 0;
            if (c.Phase == QebMechPhase.UltimateFront && QebElem.Flag(c, a, "crush_all"))
            {
                int per = QebMx.Clamp(QebElem.Num(c, a, "bonus_pct_per_pressure", 10), 0, 50); var list = c.Victims;
                for (int i = 0; i < list.Count && i < 48; i++) if (Burst(c, list[i], lo, hi, per)) n++;
                return n;
            }
            // Apply pressure: the synthetic afflict atom copies the params of the atom that carries the pressure key.
            string key = null; QebMechAtom src = a;
            for (int i = 0; i < pressureKeys.Length && key == null; i++) if (QebElem.Has(c, a, pressureKeys[i])) { key = pressureKeys[i]; src = QebElem.Src(c, a, key); }
            var synth = key == null || key == "pressure_stacks" ? QebMx.Synth(src, 3, "afflict", "variant", "pressure")
                : QebMx.Synth(src, 3, "afflict", "variant", "pressure", "pressure_stacks", src.Params.Str(key));
            if (src.Params.Has("stacks_cap") && !synth.Params.Has("max_stacks")) synth.Params.Set("max_stacks", src.Params.Str("stacks_cap"));
            return QebElem.Inline(c, synth);
        }
        static bool Burst(QebMechContext c, GameObject h, int lo, int hi, int perStack)
        {
            if (!QebMx.Harm(c, h)) return false;
            QebAffliction p = null; var fx = h.Effects;
            for (int j = 0, m = fx.Count; j < m; j++) { var x = fx[j] as QebAffliction; if (x != null && x.Variant == "pressure") { p = x; break; } }
            if (p == null || (c.Phase == QebMechPhase.Reaction && p.Stacks < p.Max)) return false;
            if (!QebMechanics.Gate(c.Actor, QebElem.KCrush, h, 1)) return false;
            int amt = c.Roll(lo, hi); if (perStack > 0) amt += amt * perStack * p.Stacks / 100;
            h.RemoveEffect(p);   // the stacks reset: one burst per cap
            return c.Strike(h, "Shear", amt, 0) > 0;
        }

        // =============================================================================================================
        // dragon.interpose (4.15): redirect (mode shelter, pct 50 default) for allies in the radius through the registry
        // redirect handler, after the dragon first moves beside the most injured ally (QebMove.Teleport: anchor check,
        // Relocations budget). A stance (QebInterposeStance) answers later calls: at most one relocation per turn,
        // `reactions` answers per stance, each ally once.
        // =============================================================================================================
        static int Interpose(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Actor == null && c.Facts == null || QebElem.Law(c)) return 0;
            int turns = QebMx.Clamp(QebElem.Num(c, a, "stance_turns", "turns", 10), 1, 30);
            int answers = QebMx.Clamp(QebElem.Num(c, a, "reactions", 3), 1, 6), radius = QebMx.Clamp(c.Radius > 0 ? c.Radius : QebElem.Num(c, a, "radius", 5), 1, 8);
            var share = QebMx.Synth(a, 1, "redirect", "pct", QebElem.Str(c, a, "pct") ?? "50", "turns", QebElem.Str(c, a, "stance_turns") ?? QebElem.Str(c, a, "turns") ?? "10");
            if (c.Facts != null) { QebElem.Inline(c, share); return c.Note("turns", turns, "answers", answers, "reach", radius); }
            // First answer now: beside the most injured ally (relocation rules).
            GameObject worst = null; int worstPct = 100; var fr = QebMx.Friends(c);
            for (int i = 0; i < fr.Count; i++)
            {
                var f = fr[i]; if (f == c.Actor || !QebMx.Help(c, f)) continue;
                int max = QebVital.MaxHP(f), pc = max <= 0 ? 100 : 100 * f.Stat("Hitpoints") / max; if (pc < worstPct) { worstPct = pc; worst = f; }
            }
            int n = 0;
            if (worst != null && worstPct < 100 && ApexGeo.Dist(c.Actor.CurrentCell, worst.CurrentCell) > 1)
                if (QebInterposeStance.Beside(c, worst)) { answers--; n++; QebMechanics.Gate(c.Actor, QebElem.KInterpose, worst, 100000); }
            // Raw catalog strings (stage arrays stay stage-indexed inside the cached synthetic atom).
            n += QebElem.Inline(c, share);
            if (answers > 0 && QebInterposeStance.Grant(c.Actor, c.Tech.Id, answers, radius, turns, c.Stage, c.Rank)) n++;
            return n > 0 ? n : 1;
        }
    }
}

namespace XRL.World.Parts
{
    using QudEvolutionBenchmark;

    // kirin.consecrate: owner-side consecrated disc. NEW class (Schema 1); expiry is the registry lock "consecrate"
    // (C-WINDOW, absolute turn stamp). Per turn (TurnTick): bounded disc scan (r <= 4: 61 cells), heal allies inside,
    // Dread on hostiles inside (once per 3 turns each), per-turn tick budget (Effects).
    [Serializable]
    public class QebConsecration : IPart
    {
        public const string LockKey = "consecrate";
        public int Schema = 1;
        public int X, Y, Radius = 2, Regen, Dread, Stage, Rank = 1, Policy = (int)QebPolicy.Protective;
        public string ZoneID = "", Source = "";
        public static void Set(GameObject owner, Cell center, int r, int turns, int regen, int dread, string source, int stage, int rank, QebPolicy policy)
        {
            if (owner == null || center == null || center.ParentZone == null) return;
            var p = owner.GetPart<QebConsecration>(); if (p == null) { p = new QebConsecration(); owner.AddPart(p); }
            p.X = center.X; p.Y = center.Y; p.Radius = r; p.Regen = regen; p.Dread = dread; p.Source = source ?? ""; p.Stage = stage; p.Rank = rank;
            p.Policy = (int)policy; p.ZoneID = center.ParentZone.ZoneID ?? "";
            QebMechanics.Lock(owner, LockKey, turns);
        }
        public static void End(GameObject owner)
        {
            if (owner == null) return; var p = owner.GetPart<QebConsecration>();
            QebMechanics.Unlock(owner, LockKey); if (p != null) owner.RemovePart(p);
        }
        public bool Active()
        {
            var o = ParentObject; var z = o == null ? null : o.CurrentZone;
            return z != null && z.ZoneID == ZoneID && QebMechanics.Locked(o, LockKey);
        }
        public bool Inside(Cell c) { return c != null && c.ParentZone != null && c.ParentZone.ZoneID == ZoneID && QebDomain.InDisc(c.X - X, c.Y - Y, Radius); }
        public override bool WantTurnTick() { return true; }
        public override void TurnTick(long TimeTick, int Amount)
        {
            var o = ParentObject; if (o == null) return;
            try
            {
                if (!Active() || !ApexCombat.Alive(o)) { End(o); return; }
                var z = o.CurrentZone; int r = QudEvolutionBenchmark.QebMx.Clamp(Radius, 1, 4);
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (!QebDomain.InDisc(dx, dy, r)) continue;
                        var cell = ApexGeo.At(z, X + dx, Y + dy); if (cell == null) continue;
                        var h = cell == o.CurrentCell ? o : QebMove.CreatureOn(o, cell); if (h == null) continue;
                        if (h == o || (!QebWorld.Hostile(o, h) && QebWorld.Ally(o, h)))
                        {
                            if (Regen > 0) QebVital.Heal(o, h, Regen);
                        }
                        else if (Dread > 0 && QebWorld.Hostile(o, h) && !QebWorld.Protected(h, false) && QebMechanics.Gate(o, QebElem.KConsecrate, h, 3)
                            && QudEvolutionBenchmark.QebMx.TickCharge(QebCharge.Effects, o))
                        {
                            bool capped; QebAffliction.Add(h, o, Source, "dread", Dread, QebAffliction.DefaultMax("dread"), 3, 0, 0, 0, null, Stage, Rank, out capped);
                        }
                    }
            }
            catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB consecration tick failed: " + e.Message); }
        }
        public override bool WantEvent(int ID, int cascade) { return ID == ReplicaCreatedEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(ReplicaCreatedEvent E) { if (E.Object == ParentObject) E.WantToRemove(this); return base.HandleEvent(E); }
    }

    // kirin.hoofprint: behaviour of one QEB hoofprint spawn. NEW class (Schema 1). Each turn the creature standing on
    // the print is affected once: ember = one heat step toward half the owner's core temperature on hostiles (never
    // terrain or plants: graze-not), heal = the owner or an ally heals 1 + stage/2 (25%/turn heal cap).
    [Serializable]
    public class QebHoofPulse : IPart
    {
        public int Schema = 1;
        public string Mode = "ember";
        public int Stage;
        public override bool WantTurnTick() { return true; }
        public override void TurnTick(long TimeTick, int Amount)
        {
            try
            {
                var o = ParentObject; var cell = o == null ? null : o.CurrentCell; if (cell == null) return;
                var owner = QebSpawnFactory.OwnerOf(o); if (owner == null || !ApexCombat.Alive(owner)) return;
                var h = cell == owner.CurrentCell ? owner : QebMove.CreatureOn(owner, cell); if (h == null) return;
                if (Mode == "heal")
                {
                    if (h == owner || (!QebWorld.Hostile(owner, h) && QebWorld.Ally(owner, h))) QebVital.Heal(owner, h, 1 + Stage / 2);
                    return;
                }
                if (h == owner || !QebWorld.Hostile(owner, h) || QebWorld.Protected(h, false)) return;
                int cap = Math.Max(60, QebThermal.Native(QebThermal.PowerK(owner)) / 2);
                QebWorld.Heat(owner, h, 40 + 20 * Stage, null, cap, QebPolicy.Discriminating, ref QudEvolutionBenchmark.QebMx.TickBudget());
            }
            catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB hoofprint pulse failed: " + e.Message); }
        }
        public override bool WantEvent(int ID, int cascade) { return ID == ReplicaCreatedEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(ReplicaCreatedEvent E) { if (E.Object == ParentObject) E.WantToRemove(this); return base.HandleEvent(E); }
    }
}

namespace XRL.World.Effects
{
    using QudEvolutionBenchmark;

    // kirin.hoofprint trail window (C-EFFECT, self-cast). The cell the kirin leaves (LeftCellEvent, transient) gets one
    // print at the start of its next turn (per-turn tick budget; live cap 6 enforced by QebBeastModule.Print).
    [Serializable]
    public class QebHoofTrail : QebMechFx
    {
        public string Mode = "ember"; public int Stage, PrintTurns = 4, Policy = (int)QebPolicy.Discriminating;
        [NonSerialized] Cell left;
        public QebHoofTrail() { DisplayName = "{{R|kindled hooves}}"; Duration = 1; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Leaves a hoofprint in each cell left (one per turn, at most 6)."; }
        public static void Arm(GameObject o, string source, string mode, int stage, int turns, QebPolicy policy)
        {
            if (o == null) return;
            var t = Find<QebHoofTrail>(o, source);
            if (t != null) { t.Duration = Math.Max(t.Duration, turns); t.Mode = mode; t.Stage = stage; t.PrintTurns = turns; return; }
            t = new QebHoofTrail { Mode = mode, Stage = stage, PrintTurns = turns, Policy = (int)policy };
            t.Bind(o, source, false); t.Duration = Math.Max(1, turns);
            o.ApplyEffect(t, o);
        }
        public override bool WantEvent(int ID, int cascade) { return ID == LeftCellEvent.ID || ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(LeftCellEvent E)
        {
            if (E.Object == Object && Duration > 0) { var c = Object.CurrentCell; if (c != null && !c.OnWorldMap()) left = c; }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            var cell = left; left = null;
            if (cell != null && Duration > 0 && Object != null && cell.ParentZone == Object.CurrentZone && cell != Object.CurrentCell && !QebSpawnFactory.HasCreature(cell))
            {
                try { QebBeastModule.Print(Object, cell, PrintTurns, Mode, Stage, Source, (QebPolicy)QebMx.Clamp(Policy, 0, 3), ref QebMx.TickBudget()); }
                catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB hoof trail failed: " + e.Message); }
            }
            return base.HandleEvent(E);
        }
    }

    // kirin.footing (C-EFFECT, self-cast). Planted cell recorded on apply; while the bearer stays there the native
    // involuntary-move check is vetoed and QebMove.Anchored refuses QEB relocation. A voluntary step ends the effect.
    [Serializable]
    public class QebFooting : QebMechFx
    {
        public int Footing = 3, X = -1, Y = -1;
        public QebFooting() { DisplayName = "{{w|planted}}"; Duration = 1; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Footing " + Footing + ": cannot be pushed, pulled or knocked back while standing still."; }
        public static bool Grant(GameObject o, GameObject caster, string source, int level, int turns)
        {
            if (o == null || o.CurrentCell == null) return false;
            var f = Find<QebFooting>(o, null);
            if (f != null)
            {
                f.Footing = Math.Max(f.Footing, level); f.X = o.CurrentCell.X; f.Y = o.CurrentCell.Y;
                if (turns <= 0) { f.Passive = true; f.Duration = DURATION_INDEFINITE; } else if (!f.Passive) f.Duration = Math.Max(f.Duration, turns);
                return true;
            }
            f = new QebFooting { Footing = level, X = o.CurrentCell.X, Y = o.CurrentCell.Y };
            f.Bind(caster, source, turns <= 0); if (turns > 0) f.Duration = turns;
            return o.ApplyEffect(f, caster);
        }
        public bool Planted() { var c = Object == null ? null : Object.CurrentCell; return Duration > 0 && Footing > 0 && c != null && c.X == X && c.Y == Y; }
        public override bool WantEvent(int ID, int cascade) { return ID == PooledEvent<CanBeInvoluntarilyMovedEvent>.ID || ID == LeftCellEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(CanBeInvoluntarilyMovedEvent E)
        {
            if (E.Object == Object && Planted()) return false;
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(LeftCellEvent E)
        {
            if (E.Object == Object && !E.Forced)
            {
                if (Passive) { var c = E.Cell; if (c != null) { X = c.X; Y = c.Y; } }   // passive footing re-plants on arrival
                else { Footing = 0; Duration = 0; }
            }
            return base.HandleEvent(E);
        }
    }

    // kirin.peace (C-EFFECT on a hostile): -10 to hit (GetToHitModifierEvent, Checking "Actor") until it expires or
    // the kirin damages the bearer (TookDamageEvent with the caster as Actor).
    [Serializable]
    public class QebPeace : QebMechFx
    {
        public int Penalty = 10;
        public QebPeace() { DisplayName = "{{G|at peace}}"; Duration = 1; }
        public override int GetEffectType() { return TYPE_MENTAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "-" + Penalty + " to hit; ends if the kirin strikes."; }
        public static bool Grant(GameObject h, GameObject caster, string source, int turns)
        {
            if (h == null || caster == null) return false;
            var p = Find<QebPeace>(h, null);
            if (p != null) { if (p.CasterID != caster.ID) return false; p.Duration = Math.Max(p.Duration, turns); return true; }
            p = new QebPeace(); p.Bind(caster, source, false); p.Duration = Math.Max(1, turns);
            return h.ApplyEffect(p, caster);
        }
        public override bool WantEvent(int ID, int cascade) { return ID == PooledEvent<GetToHitModifierEvent>.ID || ID == TookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(GetToHitModifierEvent E)
        {
            if (Duration > 0 && E.Actor == Object && E.Checking == "Actor") E.Modifier -= Penalty;
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(TookDamageEvent E)
        {
            if (Duration > 0 && E.Actor != null && E.Actor.ID == CasterID) { Duration = 0; Penalty = 0; }
            return base.HandleEvent(E);
        }
    }

    // dragon.interpose stance (C-EFFECT, self-cast): at the start of the dragon's turn (at most one answer per turn),
    // the most injured ally within Radius not yet answered gets the dragon beside it (QebMove.Teleport, voluntary:
    // anchor check + Relocations from the per-turn tick budget). Answers count down; bounded disc scan (r <= 8).
    [Serializable]
    public class QebInterposeStance : QebMechFx
    {
        public int Answers = 3, Radius = 5, Stage, Rank = 1;
        public QebInterposeStance() { DisplayName = "{{B|answering the call}}"; Duration = 1; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return Answers + " answer" + (Answers == 1 ? "" : "s") + " left: flies beside a hurt ally within " + Radius + "."; }
        public static bool Grant(GameObject o, string source, int answers, int radius, int turns, int stage, int rank)
        {
            if (o == null) return false;
            var s = Find<QebInterposeStance>(o, source);
            if (s != null) { s.Answers = Math.Max(s.Answers, answers); s.Radius = radius; s.Duration = Math.Max(s.Duration, turns); s.Stage = stage; s.Rank = rank; return true; }
            s = new QebInterposeStance { Answers = answers, Radius = radius, Stage = stage, Rank = rank };
            s.Bind(o, source, false); s.Duration = Math.Max(1, turns);
            return o.ApplyEffect(s, o);
        }
        // Move the context's actor to a free cell adjacent to `ally`. True when it now stands beside the ally.
        public static bool Beside(QebMechContext c, GameObject ally)
        {
            var ac = ally == null ? null : ally.CurrentCell; if (ac == null || c.Actor.CurrentCell == null) return false;
            var dest = QebMove.NearestFree(c.Actor, ac, 1, null, null, false);
            if (dest == null || dest == ac || ApexGeo.Dist(dest, ac) > 1) return false;
            return QebMove.Teleport(c, c.Actor, dest, false) == null;
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Duration > 0 && Answers > 0 && Object != null) { try { Answer(); } catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB interpose failed: " + e.Message); } }
            return base.HandleEvent(E);
        }
        void Answer()
        {
            var o = Object; var oc = o.CurrentCell; if (oc == null || !ApexCombat.Alive(o)) return;
            var z = oc.ParentZone; int r = QebMx.Clamp(Radius, 1, 8); GameObject worst = null; int worstPct = 100;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if ((dx == 0 && dy == 0) || !QebDomain.InDisc(dx, dy, r)) continue;
                    var cell = ApexGeo.At(z, oc.X + dx, oc.Y + dy); var f = QebMove.CreatureOn(o, cell);
                    if (f == null || QebWorld.Hostile(o, f) || !QebWorld.Ally(o, f) || ApexGeo.Dist(oc, cell) <= 1) continue;
                    int max = QebVital.MaxHP(f), pc = max <= 0 ? 100 : 100 * f.Stat("Hitpoints") / max;
                    if (pc < worstPct) { worstPct = pc; worst = f; }
                }
            if (worst == null || worstPct >= 100 || !QebMechanics.Gate(o, QebElem.KInterpose, worst, 100000)) return;
            var tech = QebMechCatalog.Tech(Source); if (tech == null) return;
            var c = QebMechanics.Begin(o, tech, null, Stage, Rank, QebMechPhase.Reaction, QebMechFamily.Support);
            try
            {
                c.Budget = QebMx.TickBudget(); c.Policy = QebPolicy.Precise;
                if (Beside(c, worst)) Answers--;
                QebMx.TickBudget() = c.Budget;
            }
            finally { QebMechanics.End(c); }
            if (Answers <= 0) Duration = 0;
        }
    }
}
