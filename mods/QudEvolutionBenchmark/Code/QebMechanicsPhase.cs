using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4c-time-phase-soul (2/3) QebMechanicsPhase: MECHANICS_LIBRARY.md section 4.9 (Ghost phasing and possession).
// Canonical ids: phase, phase.anchor, phase.strike, phase.pass, phase.other, entomb, possess, spirit-vulnerability,
// indwell. Shared helpers (QebTps, QebTimeLedger, QebTpsFx) live in QebMechanicsTime.cs (same owner).
//
// G-PHASE: native Phased is always applied with Duration 9999 (no native countdown, so native Phased.Remove never runs on
// expiry) and owned by a QebVeilGuard C-EFFECT that counts the turns itself. Before Phased is removed the guard runs the
// Pauli pre-check (open ground, no other creature): if it fails, the bearer is moved (DirectMoveTo) to the nearest free
// cell within the search radius (or to the QebVeilAnchor's last open cell), otherwise the phase is extended one turn (at
// most 3 times), then a forced CellTeleport to the nearest free cell within 12; if even that fails the phase is kept.
// Native Phased.Remove (which kills on a Pauli violation, Phased.cs:178-206) therefore only ever runs on open ground.
// Reality stabilization pre-relocates the bearer to open ground before native Phased handles the event.
// Evo-guard: phased, possessing or indwelling creatures cannot evolve (AddBusy).
// G-ORIG: possession never swaps bodies (native Dominated is not used, library 4.9 default); the cast is refused while the
// player is not in the original body (GameObject.IsOriginalPlayerBody). The thrall is a native Beguiled through the
// registered `beguile` mechanic (late bound by id); QebPossession on the caster enforces the forced-return rules.
// G-DEPTH: every follow-up packet (crush, release, eviction, host drain, holy rider) is a QebTimeLedger entry.
// Saved state: NEW effect classes only (QebVeilGuard, QebVeilAnchor, QebImmured, QebPossession, QebSpiritVuln,
// QebIndwell), all QebTpsFx (Schema 1).
// Native basis (decompile of build 2.0.211.57):
//   Phased(int Duration), Apply fires "ApplyPhased", Remove Pauli relocation/death, RealityStabilizeEvent, world-map
//     removal: XRL.World.Effects/Phased.cs:28,108-128,150-215
//   Omniphase(int Duration, string SourceKey, bool Visual): XRL.World.Effects/Omniphase.cs:39
//   Paralyzed(int Duration, int SaveTarget): XRL.World.Effects/Paralyzed.cs:20
//   Beguiled.Beguiler: XRL.World.Effects/Beguiled.cs:11; Dominated: XRL.World.Effects/Dominated.cs
//   GameObject.DirectMoveTo(Cell, int, bool Forced, bool IgnoreCombat, ...) :2789, CellTeleport :2418,
//     IsOriginalPlayerBody :10988, GetPhase :8257, Level :629
//   AttackerDealtDamageEvent sent to the attacker (Object = defender): XRL.World/AttackerDealtDamageEvent.cs:56,
//     XRL.World.Parts/Physics.cs:3696; Damage.HasAttribute: XRL.World/Damage.cs:101
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public sealed class QebPhaseModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("phase", Phase, QebMechFlags.Beneficial | QebMechFlags.Moves | QebMechFlags.Notes, null, PhaseCheck);
            QebMechanics.Register("phase.anchor", Anchor, QebMechFlags.Passive | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("phase.strike", PhaseStrike, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Moves | QebMechFlags.Notes, null, StrikeCheck);
            QebMechanics.Register("phase.pass", PhasePass, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Moves | QebMechFlags.Notes, null, PassCheck);
            QebMechanics.Register("phase.other", PhaseOther, QebMechFlags.Harmful | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("entomb", Entomb, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("possess", Possess, QebMechFlags.Harmful | QebMechFlags.Notes, null, PossessCheck);
            QebMechanics.Register("spirit-vulnerability", SpiritVulnerability, QebMechFlags.Passive | QebMechFlags.Notes);
            QebMechanics.Register("indwell", Indwell, QebMechFlags.Beneficial | QebMechFlags.Moves | QebMechFlags.Notes, null, IndwellCheck);
            QebMechanics.AddHook(QebMechHookKind.ZoneChange, OnZoneOrDeath);
            QebMechanics.AddHook(QebMechHookKind.Death, OnZoneOrDeath);
            QebMechanics.AddHook(QebMechHookKind.Cancel, OnZoneOrDeath);
            QebMechanics.AddBusy(Busy);
        }
        static void OnZoneOrDeath(GameObject o)
        {
            var p = QebTpsFx.Find<QebPossession>(o, null); if (p != null) p.End(false);
        }
        static string Busy(GameObject o)
        {
            if (o == null) return null;
            if (o.HasEffect<Phased>()) return "you cannot change while veiled.";
            if (QebTpsFx.Find<QebPossession>(o, null) != null) return "you cannot change while you wear a host.";
            return null;
        }

        // ---------------- phase (the veil toggle) ----------------
        static string PhaseCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (c.Tech == null || c.Tech.Atoms.Length == 0 || c.Tech.Atoms[0] != a) return null;
            var o = c.Actor; if (o == null) return null;
            var g = QebTpsFx.Find<QebVeilGuard>(o, null);
            if (g != null && g.CasterID == o.ID) return g.CanManifest() ? null : "there is no open ground within " + g.Radius + " to manifest on.";
            if (o.HasEffect<Phased>()) return "the veil you wear is not your own.";
            if (o.OnWorldMap()) return "the veil cannot be raised on the world map.";
            if (QebTpsFx.Find<QebPossession>(o, null) != null) return "you cannot raise the veil while you wear a host.";
            if (QebMechanics.Locked(o, "salt")) return "salt still burns the veil.";
            return null;
        }
        static int Phase(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Actor == null && c.Facts == null) return 0;
            bool sustained = c.Stage >= QebTps.Num(c, a, "sustained_from_stage", 2); int ended = QebMx.Clamp(QebTps.Num(c, a, "cooldown_from_stage_2", 10), 0, 200), early = QebTps.Has(c, a, "cooldown_stage_0_1") ? Math.Max(40, 103 - 3 * c.Rank) : -1;
            int turns = sustained ? Effect.DURATION_INDEFINITE : QebMx.Clamp(QebTps.Num(c, a, "duration_stage_0_1", QebTps.Num(c, a, "turns", 7 + c.Rank)), 1, 60);
            if (c.Facts != null) return c.Note("turns", sustained ? 0 : turns, "cooldown", Math.Max(0, sustained ? ended : early), "from_stage", QebTps.Num(c, a, "sustained_from_stage", 2));
            var o = c.Actor;
            var g = QebTpsFx.Find<QebVeilGuard>(o, null);
            if (g != null && g.CasterID == o.ID)
            {
                if (!g.Manifest()) return QebTps.Fail(c, "there is no open ground within " + g.Radius + " to manifest on.");
                c.Cooldown = sustained ? ended : -1;
                return 1;
            }
            if (o.HasEffect<Phased>()) return QebTps.Fail(c, "the veil you wear is not your own.");
            var anchor = QebTpsFx.Find<QebVeilAnchor>(o, null);
            int radius = anchor != null ? anchor.Radius : QebMx.Clamp(QebTps.Num(c, a, "search_radius", 3), 1, 6);
            if (QebVeilGuard.Grant(o, o, c.Tech.Id, "self", turns, radius) == null) return QebTps.Fail(c, "the veil will not take you.");
            // Stage 0-1: native Phasing cooldown max(40, 103-3E); from the sustained stage the veil is dropped at will, so
            // raising it costs no cooldown and dropping it costs cooldown_from_stage_2.
            c.Cooldown = sustained ? 0 : early;
            return 1;
        }

        // ---------------- phase.anchor ----------------
        // Design (ghost.veil-anchor innate): records the last open cell the Ghost stood on; QebVeilGuard uses it as the
        // fallback manifest cell. Library (cast/rider): Omniphase on phased hostiles so in-phase attacks reach them.
        static int Anchor(QebMechContext c, QebMechAtom a)
        {
            int turns = QebMx.Clamp(QebTps.Num(c, a, "turns", 2), 1, 5), n = 0, near = QebMx.Clamp(QebTps.Num(c, a, "search_radius", 3), 1, 6); var list = c.Victims;
            if (c.Facts != null) return c.Phase == QebMechPhase.Passive ? c.Note("reach", near) : c.Note("turns", turns);
            if (c.Phase == QebMechPhase.Passive) return QebVeilAnchor.Ensure(c.Actor, c.Tech.Id, near) != null ? 1 : 0;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true) || !h.HasEffect<Phased>() || h.HasEffect<Omniphase>()) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (h.ApplyEffect(new Omniphase(turns, "qeb.veil-anchor", true), c.Actor)) n++;
            }
            return n;
        }

        // ---------------- phase.strike ----------------
        static bool NearSolid(Cell cell)
        {
            if (cell == null) return false; if (cell.IsSolid()) return true;
            var z = cell.ParentZone;
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { if (dx == 0 && dy == 0) continue; var n = ApexGeo.At(z, cell.X + dx, cell.Y + dy); if (n != null && n.IsSolid()) return true; }
            return false;
        }
        static string StrikeCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (!QebTps.Mentions(c, a, "requirement", "Veiled")) return null;
            var o = c.Actor; if (o == null) return null;
            if (!o.HasEffect<Phased>()) return "you must be veiled.";
            if (!NearSolid(o.CurrentCell)) return "you must be inside or beside solid matter.";
            return null;
        }
        // A short step out of the wall: the open cell beside the target nearest the caster, within `step` cells.
        static Cell Beside(GameObject o, GameObject h, int step)
        {
            var hc = h.CurrentCell; var oc = o.CurrentCell; if (hc == null || oc == null) return null;
            Cell best = null; int bd = int.MaxValue; var z = hc.ParentZone;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var cell = ApexGeo.At(z, hc.X + dx, hc.Y + dy); if (cell == null) continue;
                    int d = ApexGeo.Dist(oc, cell); if (d > step || d >= bd) continue;
                    if (QebMove.DestRefusal(o, cell, z, false) == null) { bd = d; best = cell; }
                }
            return best;
        }
        // One kernel packet under a momentary Omniphase on a phased caster (the design's grave-chill touch; removed in
        // the same action).
        public static int StrikeAcross(QebMechContext c, GameObject h, string type, int amount)
        {
            Omniphase om = null; var o = c.Actor;
            if (o.HasEffect<Phased>() && !o.HasEffect<Omniphase>()) { om = new Omniphase(1, "qeb.veil-strike", false); if (!o.ApplyEffect(om)) om = null; }
            try { return c.Strike(h, type, amount, c.Pen(0)); }
            finally { if (om != null && QebWorld.Valid(o)) o.RemoveEffect(om); }
        }
        static int PhaseStrike(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            const string usual = "2d6+E"; if (c.Facts != null) return c.Note("damage", QebTps.AmountSpan(c, a, "damage", usual), "step", QebTps.Has(c, a, "move") ? QebMx.Clamp(QebTps.Num(c, a, "step_range", 2), 1, 4) : 0);
            var o = c.Actor; bool ambush = QebTps.Has(c, a, "ambush") && QebTps.SolidAt(o.CurrentCell);
            string type = c.DamageType(QebTps.Src(c, a, "type"));
            var list = c.AtomIndex == 0 ? c.Foes : c.Victims; int cap = Math.Max(1, c.Cap), n = 0;
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                if (c.Target != null && QebMx.Single(c) && h != c.Target) continue;
                if (n == 0 && c.AtomIndex == 0 && QebTps.Has(c, a, "move") && ApexGeo.Dist(o.CurrentCell, h.CurrentCell) > 1)
                {
                    var dest = Beside(o, h, QebMx.Clamp(QebTps.Num(c, a, "step_range", 2), 1, 4));
                    if (dest != null) QebMove.Teleport(c, o, dest, false);
                }
                int amount = QebTps.Amount(c, a, "damage", QebTps.Dice(usual, c.Rank, c.Stage, 6));
                if (ambush) amount = amount * 3 / 2;
                int dealt = StrikeAcross(c, h, type, amount);
                if (dealt > 0 && ambush) QebMechShift.Grant(h, o, QebTps.Key(c, ".offguard"), "{{r|off guard}}", "DV", -4, 1);
                n++;
            }
            return n;
        }

        // ---------------- phase.pass ----------------
        // Pure plan along the 8-direction from the caster toward the cursor. Adjacent mode (reach "adjacent creature"):
        // the first cell must hold a creature and the end is the cell directly beyond it. Library mode: up to `range`
        // cells through creatures; the walk ends on the last free cell. A solid end cell is allowed only while veiled.
        // An IsImportant creature is struck but never passed through.
        static Cell Plan(QebMechContext c, QebMechAtom a, Cell cursor, out string why)
        {
            why = null; var o = c.Actor; var oc = c.Origin;
            if (o == null || oc == null || cursor == null || cursor == oc) { why = "choose a direction."; return null; }
            int dx = Math.Sign(cursor.X - oc.X), dy = Math.Sign(cursor.Y - oc.Y);
            bool adjacent = QebTps.Mentions(c, a, "reach", "adjacent");
            int travel = adjacent ? 2 : QebMx.Clamp(QebTps.Num(c, a, "range", 3), 1, 8);
            bool veiled = o.HasEffect<Phased>(); var z = oc.ParentZone; Cell end = null; bool sawCreature = false;
            for (int step = 1; step <= travel; step++)
            {
                var cell = ApexGeo.At(z, oc.X + dx * step, oc.Y + dy * step); if (cell == null) break;
                var cr = QebMove.CreatureOn(o, cell);
                if (cr != null)
                {
                    sawCreature = true;
                    if (cr.IsImportant()) break;
                    if (adjacent && step > 1) break;
                    continue;
                }
                if (adjacent && step == 1) { why = "drift through an adjacent creature."; return null; }
                bool open = QebMove.DestRefusal(o, cell, z, false) == null;
                bool wall = veiled && cell.IsSolid() && cell.X > 0 && cell.Y > 0 && cell.X < z.Width - 1 && cell.Y < z.Height - 1;
                if (!open && !wall) break;
                end = cell;
                if (adjacent || !sawCreature) { if (adjacent) break; }
            }
            if (adjacent && end == null) why = "there is no room beyond it.";
            else if (end == null && !sawCreature) why = "there is nothing to pass through.";
            return end;
        }
        static string PassCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (c.Tech == null || c.Tech.Atoms.Length == 0 || c.Tech.Atoms[0] != a) return null;
            string why; Plan(c, a, cursor, out why); return why;
        }
        static int PhasePass(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase != QebMechPhase.Cast || c.AtomIndex != 0) return 0;   // a resolver of its own (Moves): never a rider
            string spec = QebTps.Str(c, a, "strike") ?? QebTps.Str(c, a, "damage"); const string usual = "1d6+E/2";
            bool chill = QebTps.Has(c, a, "chill"); int dread = QebTps.Num(c, a, "dread", 0), n = 0;
            if (c.Facts != null) return c.Note("damage", QebTps.DiceAt(spec) >= 0 ? QebTps.Spread(spec, c.Rank, c.Stage) : QebTps.AmountSpan(c, a, "damage", usual), "dread", dread);
            string why; var end = Plan(c, a, c.Cursor, out why);
            if (why != null && end == null && QebTps.Mentions(c, a, "reach", "adjacent")) return QebTps.Fail(c, why);
            var o = c.Actor; var oc = c.Origin; var z = oc.ParentZone;
            int dx = Math.Sign(c.Cursor.X - oc.X), dy = Math.Sign(c.Cursor.Y - oc.Y);
            int far = end == null ? 1 : ApexGeo.Dist(oc, end);
            string type = c.DamageType(QebTps.Src(c, a, "type"));
            for (int step = 1; step <= far; step++)
            {
                var cell = ApexGeo.At(z, oc.X + dx * step, oc.Y + dy * step); if (cell == null) break;
                var h = QebMove.CreatureOn(o, cell); if (h == null || !QebMx.Harm(c, h)) continue;
                if (!QebMechanics.Gate(o, QebMechanics.KMove, h, 1, 0x7E11)) continue;   // each creature passed is hit once
                int amount = QebTps.DiceAt(spec) >= 0 ? QebTps.Dice(spec, c.Rank, c.Stage, 3) : QebTps.Amount(c, a, "damage", QebTps.Dice(usual, c.Rank, c.Stage, 3));
                if (StrikeAcross(c, h, type, amount) > 0)
                {
                    if (chill && h.Physics != null) { int floor = h.Physics.BrittleTemperature + 1; QebWorld.Heat(o, h, -20, floor, null, c.Policy, ref c.Budget); }
                    if (dread > 0) QebMx.RunOn(c, QebMx.Synth(a, 1, "afflict", "variant", "dread", "stacks", dread.ToString()), h);
                }
                n++;
            }
            if (end != null && end != o.CurrentCell)
            {
                string fail = QebMove.Teleport(c, o, end, false);
                if (fail != null) ApexCombat.Note(o, c.Label + ": " + fail);
            }
            return Math.Max(1, n);
        }

        // ---------------- phase.other ----------------
        static int PhaseOther(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string mode = QebTps.Str(c, a, "mode", c.Policy == QebPolicy.Protective ? "escort" : "hostile");
            int turns;
            if (QebTps.Has(c, a, "turns") || QebTps.Has(c, a, "duration")) turns = QebTps.Num(c, a, "turns", QebTps.Num(c, a, "duration", 2 + c.Stage / 2));
            else turns = QebTps.Has(c, a, "allies") ? (c.Stage >= 5 ? 8 : 3 + c.Stage) : 2 + c.Stage / 2;
            turns = QebMx.Clamp(turns, 1, 12);
            int n = 0, cap = QebTps.Has(c, a, "escort_cap") ? QebMx.Clamp(QebTps.Num(c, a, "escort_cap", 8), 1, 8) + 1 : 2 + c.Stage / 2;
            if (c.Facts != null) return c.Note("turns", turns, "allies", mode == "escort" ? cap - 1 : 0);
            if (mode == "escort")
            {
                var list = QebMx.Friends(c);
                for (int i = 0; i < list.Count && n < cap; i++)
                {
                    var f = list[i]; if (!QebMx.Help(c, f)) continue;
                    if (f.HasEffect<Phased>() && QebTpsFx.Find<QebVeilGuard>(f, null) == null) continue;   // a foreign phase is left alone
                    if (!c.Charge(QebCharge.Effects)) break;
                    if (QebVeilGuard.Grant(f, c.Actor, c.Tech.Id, f == c.Actor ? "self" : "escort", turns, 3) != null) n++;
                }
                return n;
            }
            // hostile: a single-target row may also take an ally in (no roll; ally rules)
            if (QebMx.Single(c) && c.Target != null && QebMx.Help(c, c.Target) && c.Target != c.Actor)
                return QebVeilGuard.Grant(c.Target, c.Actor, c.Tech.Id, "escort", turns, 3) != null ? 1 : 0;
            var victims = c.Victims; int cap2 = Math.Max(1, c.Cap);
            for (int i = 0; i < victims.Count && n < cap2; i++)
            {
                var h = victims[i];
                if (!QebMx.Harm(c, h) || h.IsPlayer() || h.IsImportant() || h.HasEffect<Phased>()) continue;   // the player is never phased hostilely
                if (QebTps.LawPhase(c) && !QebMechanics.Gate(c.Actor, QebMechanics.KMove, h, turns + 1, 0x7E12)) continue;
                if (!QebMental.Penetrates(c.Actor, h, c.Stage, c.Rank)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebVeilGuard.Grant(h, c.Actor, c.Tech.Id, "hostile", turns, 3) != null) n++;
            }
            return n;
        }

        // ---------------- entomb ----------------
        // Default immure (library 4.9 / section 6): native Paralyzed plus QebImmured (no movement, half damage from other
        // sources, crush each held turn, a final release blow). The in-wall Phased variant stays behind its feature flag.
        static int Entomb(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int maxT = QebMx.Clamp(QebTps.Num(c, a, "max_turns", 3), 1, 3);
            int turns = QebMx.Clamp(QebTps.Num(c, a, "turns", 1 + c.Stage / 2), 1, maxT);
            string crush = QebTps.Str(c, a, "damage"); if (QebTps.DiceAt(crush) < 0) crush = "2d6+E";
            string release = QebTps.Str(c, a, "release"); if (QebTps.DiceAt(release) < 0) release = "3d6+E";
            if (c.Facts != null) return c.Note("turns", turns, "damage", QebTps.Spread(crush, c.Rank, c.Stage), "release", QebTps.Spread(release, c.Rank, c.Stage), "dc", QebTps.Mentions(c, a, "penetration", "QebMental") ? 0 : QebMx.Dc(c, QebTps.Src(c, a, "save"), null, 14 + c.Stage));
            bool mental = QebTps.Mentions(c, a, "penetration", "QebMental") || !QebTps.Has(c, a, "save");
            var list = c.Victims; int cap = Math.Max(1, c.Cap), n = 0;
            if (QebTps.LawPhase(c) && !c.Ultimate)      // an ultimate immures everyone (v1.2.1)
            {
                // Domain: the most wounded hostile beside a wall, once per beat.
                GameObject pick = null; int worst = int.MaxValue;
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i]; if (!Eligible(c, h) || !NearSolid(h.CurrentCell)) continue;
                    var hp = h.GetStat("Hitpoints"); int pct = hp == null || hp.BaseValue <= 0 ? 100 : hp.Value * 100 / hp.BaseValue;
                    if (pct < worst) { worst = pct; pick = h; }
                }
                if (pick == null || !QebMechanics.Gate(c.Actor, QebMechanics.KAfflict, pick, 1, 0x7E21)) return 0;
                if (!c.Charge(QebCharge.Effects)) return 0;
                return QebImmured.Grant(pick, c, turns, crush, release) ? 1 : 0;
            }
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (!Eligible(c, h) || c.Flag(a, "foes", false) && !QebWorld.Hostile(c.Actor, h)) continue;
                bool resisted = !c.Flag(a, "no_save", false) && (mental ? !QebMental.Penetrates(c.Actor, h, c.Stage, c.Rank) : QebMx.Saves(c, QebTps.Src(c, a, "save"), h, "Strength", 14 + c.Stage));
                if (resisted) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebImmured.Grant(h, c, turns, crush, release)) n++;
            }
            return n;
        }
        static bool Eligible(QebMechContext c, GameObject h)
        {
            // never IsImportant, never an ally even under Indiscriminate (section 6), Brain-less objects are not held
            return QebMx.Harm(c, h) && !h.IsImportant() && !QebWorld.Ally(c.Actor, h) && h.Brain != null && QebTpsFx.Find<QebImmured>(h, null) == null;
        }

        // ---------------- possess ----------------
        static string PossessCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (c.Tech == null || c.Tech.Atoms.Length == 0 || c.Tech.Atoms[0] != a) return null;
            var o = c.Actor; if (o == null) return null;
            if (o.IsPlayer() && !o.IsOriginalPlayerBody()) return "you are not in your own body.";   // G-ORIG
            if (QebTpsFx.Find<QebPossession>(o, null) != null) return "you already wear a host.";
            if (QebTps.Has(c, a, "range_by_rank") && cursor != null && c.Origin != null)
            {
                int reach = Math.Max(1, QebTps.Num(c, a, "range_by_rank", 1));
                if (ApexGeo.Dist(c.Origin, cursor) > reach) return reach <= 1 ? "you must touch the host." : "the host must be within " + reach + ".";
            }
            return null;
        }
        static int Possess(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase != QebMechPhase.Cast) return 0;   // a cast of its own: never a law beat or reaction
            int max = QebMx.Clamp(QebTps.Num(c, a, "max_turns", 10), 1, 10);
            int turns = QebMx.Clamp(QebTps.Num(c, a, "duration_cap_by_rank", QebTps.Num(c, a, "turns", max)), 1, max);
            bool drain = QebTps.Str(c, a, "variant") == "drain";
            string evict = drain ? (QebTps.DiceAt(QebTps.Str(c, a, "eviction")) >= 0 ? QebTps.Str(c, a, "eviction") : "3d8+2*E") : "";
            int k = QebTps.Mentions(c, a, "level_cap", "3*S") ? 3 : 2;
            if (c.Facts != null) return c.Note("turns", turns, "levels", QebTps.Has(c, a, "level_cap") ? k * Math.Max(1, c.Stage) : 0, "drain", drain ? 2 + c.Stage : 0, "eviction", QebTps.Spread(evict, c.Rank, c.Stage));
            var o = c.Actor;
            GameObject h = c.Target; if (h == null && c.Foes.Count > 0) h = c.Foes[0];
            if (h == null || !QebMx.Harm(c, h, true)) return QebTps.Fail(c, "choose a hostile creature.");
            if (h.IsPlayer() || h.IsImportant() || h.Brain == null || !h.HasStat("Level") || h.HasTagOrProperty("Noclone") || h.HasEffect<Dominated>() || h.HasEffect<Beguiled>())
                return QebTps.Fail(c, "that will cannot be worn.");
            if (QebTps.Has(c, a, "level_cap") && h.Level > o.Level + k * Math.Max(1, c.Stage)) return QebTps.Fail(c, "that will is too strong for you.");
            // The thrall itself: the registered beguile mechanic (late bound; its own mental contest, one charm per caster).
            int r = QebMx.RunOn(c, QebMx.Synth(a, 0, "beguile", "turns", "10", "max_level", "99"), h);
            if (r <= 0 || !QebPossession.BeguiledBy(h, o)) { ApexCombat.Note(o, c.Label + ": " + h.t() + " resists you."); return 0; }
            if (!QebPossession.Grant(o, h, c, turns, drain ? 2 + c.Stage : 0, evict, drain && QebTps.Has(c, a, "on_host_death")))
            {
                QebPossession.Release(h, o); return QebTps.Fail(c, "the thread will not hold.");
            }
            return 1;
        }

        // ---------------- spirit-vulnerability ----------------
        static int Mult(QebMechContext c, QebMechAtom a, string key, int defPct)
        {
            string s = QebTps.Str(c, a, key); double d;
            if (s == null || !double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) return defPct;
            return QebMx.Clamp((int)Math.Round(d * 100), 0, 300);
        }
        static int SpiritVulnerability(QebMechContext c, QebMechAtom a)
        {
            if (c.Facts != null && c.Phase == QebMechPhase.Passive)
                return QebTps.Has(c, a, "bonus_pct") ? c.Note("bonus", QebMx.Clamp(QebTps.Num(c, a, "bonus_pct", 25), 0, 100))
                    : c.Note("soul", Mult(c, a, "soul_and_psionic_multiplier", 125) - 100, "holy", Mult(c, a, "holy_multiplier.primary", 150) - 100, "holy_if_demonic", Mult(c, a, "holy_multiplier.demonic", 150) - 100, "holy_if_holy", Mult(c, a, "holy_multiplier.holy", 150) - 100);
            if (c.Phase != QebMechPhase.Passive || c.Actor == null) return 0;
            int soul, holy;
            if (QebTps.Has(c, a, "bonus_pct")) { soul = holy = 100 + QebMx.Clamp(QebTps.Num(c, a, "bonus_pct", 25), 0, 100); }
            else
            {
                var evo = c.Actor.GetPart<XRL.World.Parts.QebEvolutionPart>(); string form = evo == null ? null : evo.FormId;
                string align = form == null ? "primary" : form.IndexOf("demonic", StringComparison.OrdinalIgnoreCase) >= 0 ? "demonic" : form.IndexOf("holy", StringComparison.OrdinalIgnoreCase) >= 0 ? "holy" : "primary";
                holy = Mult(c, a, align == "demonic" ? "holy_multiplier.demonic" : align == "holy" ? "holy_multiplier.holy" : "holy_multiplier.primary", 150);
                soul = Mult(c, a, "soul_and_psionic_multiplier", 125);
            }
            return QebSpiritVuln.Ensure(c.Actor, c.Tech.Id, soul, holy) ? 1 : 0;
        }

        // ---------------- indwell ----------------
        static GameObject Furniture(Cell cell)
        {
            if (cell == null) return null; var objs = cell.Objects;
            for (int i = 0, n = objs.Count; i < n; i++) { var x = objs[i]; if (x.Brain == null && QebWorld.TerrainTier(x) == 1 && !QebWorld.Protected(x, true)) return x; }
            return null;
        }
        static string IndwellCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (c.Tech == null || c.Tech.Atoms.Length == 0 || c.Tech.Atoms[0] != a) return null;
            if (QebTps.Str(c, a, "mode", "object") != "object") return null;
            if (Furniture(cursor) == null) return "choose furniture or a statue to dwell in.";
            if (c.Actor != null && c.Actor.HasEffect<Phased>()) return "you are already veiled.";
            return null;
        }
        static int Indwell(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string mode = QebTps.Str(c, a, "mode", "object");
            int turns = QebMx.Clamp(QebTps.Num(c, a, "duration", QebTps.Num(c, a, "turns", 6 + c.Stage)), 1, 30);
            if (mode == "ally")
            {
                // Design (haunt.holy): the Ghost stands behind one ally (or itself); holy rider on the ally's melee hits;
                // the ward and the mental shield are the row's ward and veto riders; tether ends it.
                int tether = QebMx.Clamp(QebTps.Num(c, a, "range", 3), 1, 9);
                string holy = QebTps.Str(c, a, "holy_rider"); if (QebTps.DiceAt(holy) < 0) holy = "1d6+S";
                if (c.Facts != null) return c.Note("turns", turns, "tether", tether, "damage", QebTps.Spread(holy, c.Rank, c.Stage));
                var t = c.Target ?? (c.Cursor == c.Origin ? c.Actor : null);
                if (t == null || !QebMx.Help(c, t)) return QebTps.Fail(c, "choose an ally (or yourself).");
                return QebIndwell.Grant(t, c, turns, tether, holy) ? 1 : 0;
            }
            // Library object mode: the Ghost slips into a tier-1 furniture object (never destroyed), veiled, +DV; leaving
            // (expiry or toggle) is a guarded manifest onto a free adjacent cell.
            const int hidden = 4; if (c.Facts != null) return c.Note("turns", turns, "dv", hidden);
            var cell = c.Cursor; var host = Furniture(cell);
            if (host == null) return QebTps.Fail(c, "choose furniture or a statue to dwell in.");
            if (c.Policy != QebPolicy.Indiscriminate && host.Physics != null && !string.IsNullOrEmpty(host.Physics.Owner)) return QebTps.Fail(c, "that belongs to someone.");
            if (QebVeilGuard.Grant(c.Actor, c.Actor, c.Tech.Id, "indwell", turns, 1) == null) return QebTps.Fail(c, "the veil will not take you.");
            if (cell != c.Actor.CurrentCell)
            {
                string fail = QebMove.Teleport(c, c.Actor, cell, false);
                if (fail != null) { var g = QebTpsFx.Find<QebVeilGuard>(c.Actor, c.Tech.Id); if (g != null) g.Manifest(); return QebTps.Fail(c, fail); }
            }
            QebMechShift.Grant(c.Actor, c.Actor, QebTps.Key(c, ".indwell"), "{{K|indwelling}}", "DV", hidden, turns);
            return 1;
        }
    }
}

namespace XRL.World.Effects
{
    // G-PHASE guard (4.9): owns a native Phased(9999) on the bearer and its own turn count; removal is always preceded by
    // the Pauli pre-check and a relocation (see the file header). Modes: self (the veil), escort (an ally walks through
    // walls), hostile (a phase-out; negative, removable), indwell (inside furniture).
    [Serializable]
    public class QebVeilGuard : QebTpsFx
    {
        public string Mode = "self"; public int Left = 1, Radius = 3, Extensions; public bool OwnPhase, Released;
        public QebVeilGuard() { DisplayName = "{{K|veiled}}"; Duration = DURATION_INDEFINITE; }
        public override bool UseStandardDurationCountdown() { return false; }
        public override int GetEffectType() { return Mode == "hostile" ? TYPE_GENERAL | TYPE_NEGATIVE | TYPE_REMOVABLE : TYPE_GENERAL; }
        public override string GetDetails()
        {
            return (Mode == "hostile" ? "Pushed halfway out of the world" : "Veiled") + (Left >= DURATION_INDEFINITE ? " until released" : " for " + Left + " more turn" + (Left == 1 ? "" : "s")) + "; it will be set down on open ground.";
        }
        public static QebVeilGuard Grant(GameObject h, GameObject caster, string source, string mode, int turns, int radius)
        {
            if (h == null || !ApexCombat.Alive(h) || h.OnWorldMap()) return null;
            int left = turns >= DURATION_INDEFINITE ? DURATION_INDEFINITE : Math.Max(1, turns);
            var g = Find<QebVeilGuard>(h, null);
            if (g != null)
            {
                if (left == DURATION_INDEFINITE) g.Left = left; else if (g.Left != DURATION_INDEFINITE) g.Left = Math.Max(g.Left, left);
                g.Extensions = 0; return g;
            }
            g = new QebVeilGuard { Mode = mode ?? "self", Left = left, Radius = Math.Max(1, Math.Min(6, radius)) };
            g.Bind(caster, source, false); g.Duration = DURATION_INDEFINITE;
            if (mode == "hostile") g.DisplayName = "{{K|phased out}}";
            if (!h.ApplyEffect(g, caster)) return null;
            if (!h.HasEffect<Phased>())
            {
                g.OwnPhase = h.ApplyEffect(new Phased(DURATION_INDEFINITE), caster);
                if (!g.OwnPhase) { g.Released = true; h.RemoveEffect(g); return null; }
            }
            return g;
        }
        Cell Destination(GameObject o, Cell from, int r)
        {
            var dest = QudEvolutionBenchmark.QebMove.NearestFree(o, from, r, null, null, true);
            if (dest != null) return dest;
            var anchor = Find<QebVeilAnchor>(o, null);
            var last = anchor == null ? null : anchor.Last(from.ParentZone);
            return last != null && QudEvolutionBenchmark.QebMove.DestRefusal(o, last, from.ParentZone, true) == null ? last : null;
        }
        public bool CanManifest()
        {
            var o = Object; if (o == null || !o.HasEffect<Phased>()) return true;
            var cell = o.CurrentCell; return cell == null || QudEvolutionBenchmark.QebTps.SafeGround(o, cell) || Destination(o, cell, Radius) != null;
        }
        bool MoveTo(GameObject o, Cell dest, bool teleport)
        {
            QudEvolutionBenchmark.QebWorld.Depth++;
            try
            {
                if (teleport) o.CellTeleport(dest, EnergyCost: 0, Forced: true, VisualEffects: false, SkipRealityDistortion: true);
                else o.DirectMoveTo(dest, 0, true, true);
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB veil relocation failed: " + x.Message); }
            finally { QudEvolutionBenchmark.QebWorld.Depth--; }
            return o.CurrentCell == dest;
        }
        // Guarded manifest: open ground here, or moved to it first; then the owned Phased is removed. False = no ground.
        public bool Manifest() { return Manifest(Radius, false); }
        bool Manifest(int radius, bool teleport)
        {
            var o = Object; if (o == null) return true;
            if (OwnPhase && o.HasEffect<Phased>())
            {
                var cell = o.CurrentCell;
                if (cell != null && !cell.OnWorldMap() && !QudEvolutionBenchmark.QebTps.SafeGround(o, cell))
                {
                    var dest = Destination(o, cell, radius);
                    if (dest == null || !MoveTo(o, dest, teleport)) return false;
                }
                Released = true;
                o.RemoveEffect<Phased>();
            }
            Released = true;
            o.RemoveEffect(this);
            return true;
        }
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == BeforeBeginTakeActionEvent.ID || ID == EnteredCellEvent.ID || ID == PooledEvent<RealityStabilizeEvent>.ID || base.WantEvent(ID, cascade);
        }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            var o = Object;
            if (o != null && !Released)
            {
                if (!o.HasEffect<Phased>()) { Released = true; o.RemoveEffect(this); return base.HandleEvent(E); }   // the phase was lost elsewhere
                if (Mode == "escort" || Mode == "hostile") { var c = Caster; if (Mode == "escort" && c != null && !ApexCombat.Alive(c)) Left = Math.Min(Left, 1); }
                if (Left != DURATION_INDEFINITE && --Left <= 0)
                {
                    if (!Manifest(Radius, false))
                    {
                        Extensions++; Left = 1;
                        if (Extensions > 3 && !Manifest(12, true)) Extensions = 3;   // never die: keep the veil one more turn
                    }
                }
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(EnteredCellEvent E)
        {
            if (!Released && E.Cell != null && E.Cell.OnWorldMap()) Manifest(Radius, false);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(RealityStabilizeEvent E)
        {
            // Native Phased may be torn off by the stabilization: stand on open ground first (no Pauli death).
            var o = Object;
            if (!Released && o != null && o.CurrentCell != null && !QudEvolutionBenchmark.QebTps.SafeGround(o, o.CurrentCell))
            {
                var dest = Destination(o, o.CurrentCell, Math.Max(Radius, 3)); if (dest != null) MoveTo(o, dest, false);
            }
            return base.HandleEvent(E);
        }
        public override void Remove(GameObject obj)
        {
            // Removed by anything else (cleanse, dispel, evolution hook, death): the same guarded manifest, best effort.
            if (!Released && OwnPhase && obj != null && QudEvolutionBenchmark.QebWorld.Valid(obj) && obj.HasEffect<Phased>())
            {
                Released = true;
                var cell = obj.CurrentCell;
                bool safe = cell == null || cell.OnWorldMap() || QudEvolutionBenchmark.QebTps.SafeGround(obj, cell);
                if (!safe) { var dest = Destination(obj, cell, 12); safe = dest != null && MoveTo(obj, dest, true); }
                if (safe) obj.RemoveEffect<Phased>();
                else if (!Rearm(obj))
                {
                    // Never strand an owned Phased(9999): hand it to the native countdown (it materialises in place next turn).
                    var ph = obj.GetEffect<Phased>(); if (ph != null && ph.Duration > 1) ph.Duration = 1;
                    MetricsManager.LogWarning("QEB veil guard removed with no open ground near " + obj.DebugName + "; owned Phased set to expire natively.");
                }
            }
            base.Remove(obj);
        }
        // review-m4-fix: no open ground within 12 cells -> a fresh, non-removable guard retries the release next turn
        // (the bearer can still walk through solids meanwhile). Bounded per turn so a native "remove until clean" loop
        // cannot spin; dying bearers are never re-armed.
        static long rearmTurn = long.MinValue; static int rearmCount;
        bool Rearm(GameObject obj)
        {
            if (obj.IsDying || !ApexCombat.Alive(obj) || obj.OnWorldMap()) return false;
            long now = XRLCore.CurrentTurn; if (now != rearmTurn) { rearmTurn = now; rearmCount = 0; }
            if (++rearmCount > 8) return false;
            var g = new QebVeilGuard { Mode = "rearm", Left = 1, Radius = Radius, Extensions = 3, OwnPhase = true };
            g.Source = Source; g.CasterID = CasterID; g.Duration = DURATION_INDEFINITE;
            try { return obj.ApplyEffect(g, null) && obj.HasEffect<Phased>(); }
            catch (Exception x) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB veil re-arm failed: " + x.Message); return false; }
        }
    }

    // phase.anchor (design ghost.veil-anchor innate): the last open cell the bearer stood on (x, y and the zone ID).
    [Serializable]
    public class QebVeilAnchor : QebTpsFx
    {
        public int Radius = 3, LastX = -1, LastY = -1; public string LastZone = "";
        public QebVeilAnchor() { DisplayName = "{{K|anchored to the living world}}"; Duration = 1; }
        public static QebVeilAnchor Ensure(GameObject o, string source, int radius)
        {
            if (o == null) return null;
            var e = Find<QebVeilAnchor>(o, null);
            if (e != null) { e.Radius = radius; return e; }
            e = new QebVeilAnchor { Radius = radius }; e.Bind(o, source, true);
            if (!o.ApplyEffect(e, o)) return null;
            e.Note(); return e;
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Remembers the last open ground (search radius " + Radius + ")."; }
        void Note()
        {
            var cell = Object == null ? null : Object.CurrentCell;
            if (cell == null || cell.IsSolid() || cell.OnWorldMap()) return;
            LastX = cell.X; LastY = cell.Y; var z = cell.ParentZone; LastZone = z == null || z.ZoneID == null ? "" : z.ZoneID;
        }
        public Cell Last(Zone z) { return z == null || LastX < 0 || LastZone != z.ZoneID ? null : ApexGeo.At(z, LastX, LastY); }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || ID == SingletonEvent<EndTurnEvent>.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E) { Note(); return base.HandleEvent(E); }
        public override bool HandleEvent(EndTurnEvent E) { Note(); return base.HandleEvent(E); }
    }

    // entomb (4.9 immure): native Paralyzed is applied alongside; this effect blocks every cell exit, halves damage from
    // other sources, books one crush packet per held turn and a release blow on removal (all through the ledger).
    [Serializable]
    public class QebImmured : QebTpsFx
    {
        public string Crush = "2d6+E", Release = "3d6+E"; public int Stage, Rank = 1, PolicyId; public bool Released;
        [NonSerialized] long tickTurn = long.MinValue;
        public QebImmured() { DisplayName = "{{w|immured}}"; Duration = 1; }
        public static bool Grant(GameObject h, QudEvolutionBenchmark.QebMechContext c, int turns, string crush, string release)
        {
            if (Find<QebImmured>(h, null) != null) return false;
            var e = new QebImmured { Crush = crush ?? "2d6+E", Release = release ?? "3d6+E", Stage = c.Stage, Rank = c.Rank, PolicyId = (int)c.Policy };
            e.Bind(c.Actor, c.Tech.Id, false); e.Duration = Math.Max(1, Math.Min(3, turns));
            if (!h.ApplyEffect(e, c.Actor)) return false;
            h.ApplyEffect(new Paralyzed(e.Duration, 99), c.Actor);
            return true;
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Held in stone: cannot move, takes half damage from others, crushed each turn."; }
        public override void Register(GameObject Object, IEventRegistrar Registrar) { Registrar.Register("LeaveCell"); base.Register(Object, Registrar); }
        public override bool FireEvent(Event E)
        {
            if (E.ID == "LeaveCell" && Duration > 0) return false;   // immured: never moved
            return base.FireEvent(E);
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || ID == BeforeTookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            long now = XRLCore.CurrentTurn;
            if (Duration > 0 && tickTurn != now)
            {
                tickTurn = now; var caster = LiveCaster;
                if (caster != null) QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KHostile, caster, Object, "Physical", QudEvolutionBenchmark.QebTps.Dice(Crush, Rank, Stage, 4), 0, 0, 0, QudEvolutionBenchmark.QebWorld.MaxAmount, 0, (QudEvolutionBenchmark.QebPolicy)PolicyId, "the closing stone", Stage, Rank);
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            var d = E.Damage;
            if (Duration > 0 && d != null && d.Amount > 1 && (E.Actor == null || E.Actor.ID != CasterID)) d.Amount = d.Amount / 2;
            return base.HandleEvent(E);
        }
        public override void Remove(GameObject obj)
        {
            if (!Released)
            {
                Released = true; var caster = LiveCaster;
                if (caster != null && obj != null && ApexCombat.Alive(obj))
                    QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KHostile, caster, obj, "Physical", QudEvolutionBenchmark.QebTps.Dice(Release, Rank, Stage, 6), 0, 0, 0, QudEvolutionBenchmark.QebWorld.MaxAmount, 0, (QudEvolutionBenchmark.QebPolicy)PolicyId, "the cracking stone", Stage, Rank);
            }
            base.Remove(obj);
        }
    }

    // possess (4.9 default, no body swap): on the CASTER. The host is a native Beguiled thrall (registered beguile). Forced
    // return: turn cap, caster below 50% HP, caster losing more than 25% max HP in one turn, host gone / dead / out of
    // the zone / no longer beguiled; zone change, death and evolution of the caster end it. Drain variant: the host
    // loses 2+S Soul per turn to the caster (ledger, healed through the heal cap) and is evicted for 3d8+2E Soul.
    [Serializable]
    public class QebPossession : QebTpsFx
    {
        public string HostID = "", Evict = ""; public int Left = 6, DrainAmount, HpMark, Stage, Rank = 1, PolicyId; public bool FedOnDeath, Ended;
        [NonSerialized] GameObject host;
        public QebPossession() { DisplayName = "{{m|wearing a host}}"; Duration = 1; }
        public static bool BeguiledBy(GameObject h, GameObject caster)
        {
            if (h == null) return false; var fx = h.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var b = fx[i] as Beguiled; if (b != null && b.Beguiler == caster) return true; }
            return false;
        }
        public static void Release(GameObject h, GameObject caster)
        {
            if (h == null || !QudEvolutionBenchmark.QebWorld.Valid(h)) return;
            var fx = h.Effects;
            for (int i = fx.Count - 1; i >= 0; i--) { if (i >= fx.Count) continue; var b = fx[i] as Beguiled; if (b != null && b.Beguiler == caster) h.RemoveEffect(b); }
        }
        public static bool Grant(GameObject caster, GameObject h, QudEvolutionBenchmark.QebMechContext c, int turns, int drain, string evict, bool fed)
        {
            var e = new QebPossession { HostID = h.ID, host = h, Left = Math.Max(1, Math.Min(10, turns)), DrainAmount = Math.Max(0, drain), Evict = evict ?? "", FedOnDeath = fed, Stage = c.Stage, Rank = c.Rank, PolicyId = (int)c.Policy };
            var hp = caster.GetStat("Hitpoints"); e.HpMark = hp == null ? 0 : hp.Value;
            e.Bind(caster, c.Tech.Id, false); e.Duration = DURATION_INDEFINITE;
            return caster.ApplyEffect(e, caster);
        }
        public override bool UseStandardDurationCountdown() { return false; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "A thread of you wears another's will (" + Left + " turn" + (Left == 1 ? "" : "s") + " left)."; }
        GameObject Host
        {
            get
            {
                if (host != null && QudEvolutionBenchmark.QebWorld.Valid(host) && host.ID == HostID) return host;
                host = string.IsNullOrEmpty(HostID) ? null : QudEvolutionBenchmark.QebMx.Find(Object, HostID);
                return host;
            }
        }
        public void End(bool evict)
        {
            if (Ended) return; Ended = true;
            var o = Object; var h = Host;
            if (h != null)
            {
                Release(h, o);
                if (evict && Evict.Length > 0 && o != null && ApexCombat.Alive(o) && ApexCombat.Alive(h) && h.CurrentZone == o.CurrentZone)
                    QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KHostile, o, h, "Soul", QudEvolutionBenchmark.QebTps.Dice(Evict, Rank, Stage, 8), 0, 0, 0, QudEvolutionBenchmark.QebWorld.MaxAmount, 0, (QudEvolutionBenchmark.QebPolicy)PolicyId, "the eviction", Stage, Rank);
            }
            if (o != null && QudEvolutionBenchmark.QebWorld.Valid(o)) o.RemoveEffect(this);
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            var o = Object;
            if (!Ended && o != null)
            {
                var h = Host;
                if (h == null || !ApexCombat.Alive(h))
                {
                    if (FedOnDeath && h != null) QudEvolutionBenchmark.QebMechanics.CounterAdd(o, "Fed", 2);
                    End(false); return base.HandleEvent(E);
                }
                if (h.CurrentZone != o.CurrentZone || !BeguiledBy(h, o)) { End(true); return base.HandleEvent(E); }
                var hp = o.GetStat("Hitpoints");
                if (hp != null)
                {
                    int max = Math.Max(1, hp.BaseValue);
                    if (hp.Value * 2 < max || HpMark - hp.Value > max / 4) { End(true); return base.HandleEvent(E); }
                    HpMark = hp.Value;
                }
                if (--Left <= 0) { End(true); return base.HandleEvent(E); }
                if (DrainAmount > 0)
                    QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KHostile, o, h, "Soul", DrainAmount, 0, 0, 0, QudEvolutionBenchmark.QebWorld.MaxAmount, 100, QudEvolutionBenchmark.QebPolicy.Precise, "the hollowing", Stage, Rank);
            }
            return base.HandleEvent(E);
        }
        public override void Remove(GameObject obj)
        {
            if (!Ended) { Ended = true; var h = Host; if (h != null) Release(h, obj); }
            base.Remove(obj);
        }
    }

    // spirit-vulnerability (4.9 innate): incoming Soul / Psionic / Mental packets x SoulPct, Radiant / Holy x HolyPct
    // (form alignment: primary 150, holy 100, demonic 200 by the design). The packet is scaled in place before HP, so
    // no extra packet exists that could chain (G-DEPTH). Exact event: HYPOTHESIS until the native test.
    [Serializable]
    public class QebSpiritVuln : QebTpsFx
    {
        public int SoulPct = 125, HolyPct = 150;
        public QebSpiritVuln() { DisplayName = "{{K|unshelled}}"; Duration = 1; }
        public static bool Ensure(GameObject o, string source, int soul, int holy)
        {
            var e = Find<QebSpiritVuln>(o, null);
            if (e != null) { e.SoulPct = soul; e.HolyPct = holy; return true; }
            e = new QebSpiritVuln { SoulPct = soul, HolyPct = holy }; e.Bind(o, source, true);
            return o.ApplyEffect(e, o);
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Soul and psionic harm x" + SoulPct + "%, holy harm x" + HolyPct + "%."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeTookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            var d = E.Damage;
            if (d != null && d.Amount > 0)
            {
                int pct = 100;
                if (d.HasAttribute("Soul") || d.HasAttribute("Psionic") || d.HasAttribute("Mental")) pct = SoulPct;
                else if (d.HasAttribute("Radiant") || d.HasAttribute("Holy")) pct = HolyPct;
                if (pct != 100) d.Amount = Math.Max(0, Math.Min(QudEvolutionBenchmark.QebWorld.MaxAmount, d.Amount * pct / 100));
            }
            return base.HandleEvent(E);
        }
    }

    // indwell, design ally mode (4.9 / haunt.holy): the Ghost stands behind an ally; the ally's melee hits on hostiles add
    // a holy packet (ledger, at most 2 per turn); the bond ends when the Ghost is farther than the tether.
    [Serializable]
    public class QebIndwell : QebTpsFx
    {
        public string Holy = "1d6+S"; public int Tether = 3, Stage, Rank = 1;
        [NonSerialized] long turn = long.MinValue; [NonSerialized] int used;
        public QebIndwell() { DisplayName = "{{Y|indwelt}}"; Duration = 1; }
        public static bool Grant(GameObject t, QudEvolutionBenchmark.QebMechContext c, int turns, int tether, string holy)
        {
            var e = Find<QebIndwell>(t, null);
            if (e != null) { e.Duration = Math.Max(e.Duration, turns); e.Tether = tether; e.Holy = holy; e.Bind(c.Actor, e.Source, e.Passive); return true; }
            e = new QebIndwell { Holy = holy ?? "1d6+S", Tether = tether, Stage = c.Stage, Rank = c.Rank };
            e.Bind(c.Actor, c.Tech.Id, false); e.Duration = Math.Max(1, turns);
            return t.ApplyEffect(e, c.Actor);
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "An ancestor stands behind it: melee hits carry " + Holy + " holy fire."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || ID == AttackerDealtDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Duration > 0 && Object != null && CasterID != Object.ID)
            {
                var g = LiveCaster;
                if (g == null || Object.CurrentCell == null || g.CurrentCell == null || ApexGeo.Dist(g.CurrentCell, Object.CurrentCell) > Tether) Duration = 0;
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(AttackerDealtDamageEvent E)
        {
            if (Duration > 0 && E.Actor == Object && E.Object != null && E.Object != Object && E.Projectile == null && QudEvolutionBenchmark.QebWorld.Hostile(Object, E.Object))
            {
                long now = XRLCore.CurrentTurn; if (turn != now) { turn = now; used = 0; }
                if (used < 2)
                {
                    used++;
                    QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KHostile, Object, E.Object, "Radiant", QudEvolutionBenchmark.QebTps.Dice(Holy, Rank, Stage, 3), 0, 0, 0, QudEvolutionBenchmark.QebWorld.MaxAmount, 0, QudEvolutionBenchmark.QebPolicy.Discriminating, "ancestral fire", Stage, Rank);
                }
            }
            return base.HandleEvent(E);
        }
    }
}
