using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Effects;
using XRL.World.Parts;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4c-elemental-beast (elemental half): MECHANICS_LIBRARY.md section 4.14 (elemental).
//
// Registered ids (IQebMechanicModule QebElementalModule): breath, discharge, radiance, flight, thermal.cycle, heat-theft,
//   liquid, swim, quake, spire, darkness. (burrow is not owned here.)
// Shared helpers QebElem (parameter fall-back for riders, law-phase test, refusal, form/path reading) are used by the
//   beast half (QebMechanicsBeast.cs).
// Saved state: only NEW classes defined at the bottom of this file (Schema = 1):
//   QebMechFlight (IPart, IFlightSource; organ-bound flight level), QebMechSwim (QebMechFx; MoveSpeed bonus in liquid),
//   QebSpringPulse (IPart on a QEB spring spawn). GameObject int properties: qeb.mech.eye (thermal.cycle C-WINDOW
//   phase, 0 follow the calendar / 1 day / 2 night) and the registry lock "flight.bonus".
// Transient state: scratch lists (static, cleared before use), safe to lose on load.
// Native basis (decompile of build 2.0.211.57), VERIFIED_LOCAL:
//   GameObject.Discharge(TargetCell, Voltage, Damage, ..., Owner, Source, Target, ..., Skip, SkipList ...): GameObject.cs:15221.
//   XRL.World.Parts.Blackout (OnlyIfCharged, Lit, ConfusionSuspends, Radius): Parts/Blackout.cs.
//   IFlightSource members, Flight.AbilitySetup/AbilityTeardown/StartFlying/StopFlying/MaintainFlight/CheckFlight/
//     SyncFlying/FailFlying/EnvironmentAllowsFlight: XRL.World.Capabilities/Flight.cs:72-471.
//   XRL.World.Calendar.IsDay(): Calendar.cs:347. LiquidVolume.Volume/IsOpenVolume/IsWadingDepth/IsSwimmingDepth:
//     Parts/LiquidVolume.cs:67, 4541-4555. Cell.GetOpenLiquidVolume/HasOpenLiquidVolume/HasSwimmingDepthLiquid/
//     HasStairs: Cell.cs:1585, 9267-9366. GameObject.IsFlying/IsAflame/IsOwned/HasTagOrProperty: GameObject.cs.
//   Parts/Temporary.Duration (public field): Parts/Temporary.cs:9. StairsDown.PullDown: Parts/StairsDown.cs:19.
// Never called: native SpacetimeVortex, Precognition, Disintegration.Disintegrate, MagneticPulse, GrowPlant, BreatherBase,
//   Wings or any equipment-based breather/flight.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    // ---------------- shared helpers for the elemental and beast halves (allocation-free per beat) ----------------
    internal static class QebElem
    {
        // C-LEDGER kinds private to this pair of files (QebMechanics uses 7..10).
        public const int KHeatTheft = 40, KPyre = 41, KConsecrate = 42, KCrush = 43, KInterpose = 44, KAvTheft = 45, KHoof = 46, KTide = 47, KPeace = 48;
        public const string EyeProp = "qeb.mech.eye", GrazeProp = "qeb.mech.grazenot", TideProp = "qeb.mech.tide";

        public static bool Law(QebMechContext c) { return c.Phase == QebMechPhase.DomainBeat || c.Phase == QebMechPhase.UltimateFront; }
        // A refusal only means something for the resolver of a cast; elsewhere "nothing happened".
        public static int Fail(QebMechContext c, string why) { if (c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast) { c.Reason = c.Reason ?? why; return -1; } return 0; }
        // Mechanic-specific keys: the atom's own params, else the technique's flat params (riders cannot see those
        // otherwise). Never used for generic damage keys, so a rider never double-dips the resolver's damage.
        public static QebMechAtom Src(QebMechContext c, QebMechAtom a, string key) { return QebParam.Src(c, a, key, QebRow.Always); }
        public static bool Has(QebMechContext c, QebMechAtom a, string key) { return Src(c, a, key).Params.Has(key); }
        public static int Num(QebMechContext c, QebMechAtom a, string key, int def) { return QebParam.Num(c, a, key, def, QebRow.Always, QebProse.Lead); }
        public static int Num(QebMechContext c, QebMechAtom a, string k1, string k2, int def) { return Has(c, a, k1) ? Num(c, a, k1, def) : Num(c, a, k2, def); }
        public static string Str(QebMechContext c, QebMechAtom a, string key) { return Src(c, a, key).Params.Str(key); }
        public static bool Flag(QebMechContext c, QebMechAtom a, string key) { var s = Src(c, a, key); return s.Params.Flag(key, s.Params.Lead(key, 0) > 0); }
        // Run another registered handler (late bound by id) inline on this context's lists, with a synthetic atom.
        public static int Inline(QebMechContext c, QebMechAtom synth)
        {
            if (c == null || synth == null) return 0;
            var info = synth.Info; if (info == null || info.Handler == null) return 0;
            var prev = c.Atom; c.Atom = synth;
            try { return Math.Max(0, info.Handler(c, synth)); }
            catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB inline " + synth.Id + " failed: " + e.Message); return 0; }
            finally { c.Atom = prev; }
        }
        // Spirit vulnerability: the QEB ghost lineage (VERIFIED_LOCAL lineage key) or an "Undead" tag/property
        // (HYPOTHESIS: no native Undead tag was verified in the decompile; harmless when absent).
        public static bool Spirit(GameObject h) { return h != null && (QebMx.LineageOf(h) == "ghost" || h.HasTagOrProperty("Undead")); }
        // Day/night of the thermal eye: forced by the eye property, else the native calendar.
        public static bool Day(GameObject o)
        {
            int eye = o == null ? 0 : o.GetIntProperty(EyeProp, 0);
            if (eye == 1) return true; if (eye == 2) return false;
            try { return Calendar.IsDay(); } catch { return true; }
        }
        public static bool Demonic(QebMechContext c) { return c.Tech != null && c.Tech.Id != null && c.Tech.Id.IndexOf(".demonic", StringComparison.Ordinal) >= 0; }
        public static bool Kirin(QebMechContext c) { return c.Tech != null && c.Tech.Id != null && c.Tech.Id.IndexOf(".kirin.", StringComparison.Ordinal) >= 0; }
        // Liquids may not land in owned buildings unless Indiscriminate (DL-05 X10), never on stairs or deep liquid.
        public static bool LiquidOk(Cell cell, QebPolicy policy)
        {
            if (cell == null || cell.IsSolid() || cell.HasStairs() || cell.HasSwimmingDepthLiquid() || cell.OnWorldMap()) return false;
            if (policy == QebPolicy.Indiscriminate) return true;
            var objs = cell.Objects; for (int i = 0, n = objs.Count; i < n; i++) if (objs[i].IsOwned()) return false;
            return true;
        }
        static readonly List<Cell> spots = new List<Cell>(16);
        // C-SPAWN liquid: up to `want` QEB spawns of `kind` (floodwater / spring) next to `center` (or on it when free).
        // Liquids + Spawns budgets; never deep, never stairs, owned cells only under Indiscriminate. Returns placed.
        public static int Water(QebMechContext c, string kind, Cell center, int want, int turns, ref string why)
        {
            if (center == null || want <= 0) return 0;
            var k = QebSpawnFactory.Kind(kind); if (k == null) return 0;
            spots.Clear(); QebSpawnFactory.Candidates(c, k, "target", center, 2, want + 4, spots, null);
            int n = 0;
            for (int i = 0; i < spots.Count && n < want; i++)
            {
                var cell = spots[i]; if (!LiquidOk(cell, c.Policy)) continue;
                if (!c.Charge(QebCharge.Liquids)) { why = why ?? "the water is spent for now."; break; }
                string r; var o = QebSpawnFactory.Create(c.Actor, kind, cell, turns, c.Policy, ref c.Budget, out r, c.Tech.Id);
                if (o == null) { why = why ?? r; if (r != null && r.IndexOf("missing blueprint", StringComparison.Ordinal) >= 0) break; continue; }
                if (kind == "spring") { var p = o.RequirePart<QebSpringPulse>(); p.Policy = (int)c.Policy; }
                n++;
            }
            spots.Clear();
            return n;
        }
    }

    public sealed class QebElementalModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("breath", Breath, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Terrain | QebMechFlags.Notes, BreathShape);
            QebMechanics.Register("discharge", Discharge, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes);
            QebMechanics.Register("radiance", Radiance, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("flight", Flight, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("thermal.cycle", ThermalCycle, QebMechFlags.Harmful | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("heat-theft", HeatTheft, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("liquid", Liquid, QebMechFlags.Spawns | QebMechFlags.Terrain | QebMechFlags.Notes, null, LiquidCheck);
            QebMechanics.Register("swim", Swim, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("quake", Quake, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Terrain | QebMechFlags.Notes);
            QebMechanics.Register("spire", Spire, QebMechFlags.Harmful | QebMechFlags.Spawns | QebMechFlags.Terrain | QebMechFlags.Moves | QebMechFlags.Notes);
            QebMechanics.Register("darkness", Darkness, QebMechFlags.Harmful | QebMechFlags.Spawns | QebMechFlags.Notes);
            // M4-followups: Mountain Vein (dragon.burrow), reached only through <pathdelta> burrow_mechanic (the kernel's
            // path-delta reader resolves it as a Passive row after every evolution and load).
            QebMechanics.Register("burrow", Burrow, QebMechFlags.Passive | QebMechFlags.Moves);
            QebMechanics.AddHook(QebMechHookKind.Evolve, OnEvolve);
            QebMechanics.AddHook(QebMechHookKind.Death, OnDeath);
        }
        // Evolution: organ-bound flight lands safely and is re-granted at the new level by the passive re-application;
        // the thermal eye returns to the calendar. Self-cast QebMechSwim is removed by the Effects module (QebMechFx).
        // Mountain Vein is kept only while the new form still qualifies (a bearer inside rock is set down first).
        static void OnEvolve(GameObject o) { if (o == null) return; QebMechFlight.Strip(o, true); o.RemoveIntProperty(QebElem.EyeProp); QebMechBurrow.Revalidate(o); }
        static void OnDeath(GameObject o) { if (o != null) o.RemoveIntProperty(QebElem.EyeProp); }

        static readonly List<GameObject> scratch = new List<GameObject>(16);

        // =============================================================================================================
        // breath (4.14): custom cone/line from Geometry.GetCone (ApexGeo.Cone) - never BreatherBase. Damage budget per
        // packet; Heat/Cold types write one temperature step per struck target and, when the technique has a terrain
        // tier, one cell pass (Temps budget, tier-gated, X7/X10 inside QebWorld.Heat). Preview class: CONE.
        // =============================================================================================================
        static ApexShape BreathShape(QebMechContext c, Cell cursor)
        {
            var t = c.Tech; var o = c.Origin; if (t == null || o == null) return QebMechanics.DefaultShape(c, cursor);
            if (cursor == null) cursor = o;
            var r = t.Atoms[0];
            if (t.Geometry == QebMechGeo.Cone)
            {
                int len = QebMx.Clamp(QebMx.Num(c, r, "cone_length", c.Range), 1, 12), ang = QebMx.Clamp(QebMx.Num(c, r, "cone_angle", t.Angle), 15, 180);
                var s = new ApexShape(o.ParentZone, 8 + 4 * len * len);
                if (cursor != o) ApexGeo.Cone(s, o, cursor, len, ang, ApexShape.Main);
                return s;
            }
            if (t.Geometry == QebMechGeo.Line && r.Params.Has("line_length"))
            {
                int len = QebMx.Clamp(QebMx.Num(c, r, "line_length", c.Range), 1, 16);
                var s = new ApexShape(o.ParentZone, 4 + 2 * len);
                if (cursor != o) ApexGeo.Ray(s, o, ApexGeo.Angle(o, cursor), len, ApexShape.Main);
                return s;
            }
            return QebMechanics.DefaultShape(c, cursor);
        }
        static int Breath(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            var list = c.AtomIndex == 0 ? c.Foes : c.Victims;
            int lo, hi; QebMx.Range(c, a, "damage", 4 + c.Stage, 8 + 2 * c.Stage, out lo, out hi);
            string type = c.DamageType(a);
            if (type == "Heat Cold" || type == "Cold Heat") type = QebElem.Day(c.Actor) ? "Heat" : "Cold";   // the thermal eye picks the half
            bool heat = type.StartsWith("Heat", StringComparison.Ordinal), cold = type.StartsWith("Cold", StringComparison.Ordinal);
            int pen = c.Pen(QebMx.Num(c, a, "pen", 4)), cap = Math.Max(1, c.Cap + 8), n = 0;
            int burnBonus = QebElem.Num(c, a, "burning_bonus_pct", 0), burnHeal = QebElem.Num(c, a, "heal_pct_from_burning", 0), burnDealt = 0;
            int step = QebMx.Clamp(QebElem.Num(c, a, "temperature", 30 + 15 * c.Stage), 10, 400);
            if (c.Facts != null) return c.Note("damage", c.Span(lo, hi), "dc", QebMx.Dc(c, a, null, 14 + c.Stage), "degrees", heat || cold ? step : 0, "burning", QebMx.Clamp(burnBonus, 0, 200), "share", QebMx.Clamp(burnHeal, 0, 100), "most", burnHeal > 0 ? QebElem.Num(c, a, "heal_cap", 20) : 0);
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (h == c.Actor || !ApexCombat.Alive(h)) continue;
                int amt = c.Roll(lo, hi);
                bool burning = h.IsAflame();
                if (burning && burnBonus > 0) amt += amt * QebMx.Clamp(burnBonus, 0, 200) / 100;
                if (QebMx.Saves(c, a, h, null, 14 + c.Stage)) amt /= 2;
                if (amt <= 0) continue;
                int d = c.Strike(h, type, amt, pen);
                if (d <= 0) continue;
                n++; if (burning) burnDealt += d;
                if ((heat || cold) && ApexCombat.Alive(h)) QebWorld.Heat(c.Actor, h, heat ? step : -step, null, null, c.Policy, ref c.Budget);
            }
            // Terrain pass (cells without creatures; tier from the row's Terrain attribute; Temps budget).
            if ((heat || cold) && c.Terrain > 0 && c.Shape != null && c.Policy != QebPolicy.Protective)
                for (int i = 0; i < c.Shape.Cells.Count && i < 48 && c.Budget.Temps > 0; i++)
                {
                    var cell = c.Shape.Cells[i]; if (QebSpawnFactory.HasCreature(cell)) continue;
                    QebWorld.Heat(c.Actor, cell, heat ? step : -step, c.Policy, ref c.Budget, null, null, false, c.Terrain);
                }
            // extinguish=1 (cold or water breath): fires in the shape go out (benign; Temps budget).
            if (QebElem.Flag(c, a, "extinguish") && c.Shape != null)
                for (int i = 0; i < c.Shape.Cells.Count && i < 48; i++)
                {
                    var objs = c.Shape.Cells[i].Objects;
                    for (int j = objs.Count - 1; j >= 0; j--) { if (j >= objs.Count) continue; var o = objs[j]; if (o.IsAflame()) QebWorld.Extinguish(c.Actor, o, QebWorld.AreaPolicy(c.Policy), ref c.Budget); }
                }
            if (burnHeal > 0 && burnDealt > 0)
            {
                int heal = Math.Min(QebElem.Num(c, a, "heal_cap", 20), burnDealt * QebMx.Clamp(burnHeal, 0, 100) / 100);
                if (heal > 0) QebVital.Heal(c.Actor, c.Actor, heal);
            }
            return n;
        }

        // =============================================================================================================
        // discharge (4.14): native GameObject.Discharge only under Indiscriminate, or Precise on a single target (voltage
        // 1, every other creature nearby in the SkipList); otherwise Strike(Electric) on the hit set plus bounded jumps.
        // Damage budget charged per packet (one charge for the native call). Discriminating never hurts a companion.
        // =============================================================================================================
        static readonly List<GameObject> skip = new List<GameObject>(32);
        static int Discharge(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            bool rider = c.AtomIndex > 0;
            var list = rider ? c.Victims : c.Foes;
            if (list.Count == 0 && c.Facts == null) return rider ? 0 : QebElem.Fail(c, "nothing there can carry the charge.");
            int lo, hi, pen = c.Pen(QebMx.Num(c, a, "pen", 4)), n = 0;
            if (!rider || a.Params.Has("damage")) QebMx.Range(c, a, "damage", 4 + c.Stage, 8 + 2 * c.Stage, out lo, out hi);
            else
            {
                // A rider arc: a fraction of the resolver's damage (arc_damage_pct, default 50).
                QebMx.Range(c, c.Tech.Atoms[0], "damage", 4 + c.Stage, 8 + 2 * c.Stage, out lo, out hi);
                int pct = QebMx.Clamp(QebMx.Pct(c, QebElem.Src(c, a, "arc_damage_pct"), "arc_damage_pct", 50), 10, 100);
                lo = Math.Max(1, lo * pct / 100); hi = Math.Max(lo, hi * pct / 100);
            }
            int voltage = QebMx.Clamp(QebElem.Num(c, a, "voltage", 1), 1, 3);
            int jumps = QebMx.Clamp(QebElem.Num(c, a, "jumps", rider ? 0 : voltage - 1), 0, 4), jumpPct = QebMx.Clamp(QebMx.Pct(c, QebElem.Src(c, a, "jump_pct"), "jump_pct", 50), 10, 100);
            int radius = QebMx.Clamp(QebElem.Num(c, a, "arc_radius", 2), 1, 4), arcs = QebElem.Num(c, a, "arc_targets", 2);
            if (c.Facts != null) return c.Note("damage", c.Span(lo, hi), "arcs", rider ? Math.Max(1, arcs) : 0, "jumps", jumps, "share", jumps > 0 ? jumpPct : 0, "radius", radius, "dc", rider ? 0 : QebMx.Dc(c, a, null, 14 + c.Stage));
            var first = list[0];
            bool native = !rider && ApexCombat.Alive(first) && first != c.Actor &&
                (c.Policy == QebPolicy.Indiscriminate || (c.Policy == QebPolicy.Precise && QebMx.Single(c)));
            if (native && QebMx.Harm(c, first) && c.Charge(QebCharge.Damage))
            {
                skip.Clear(); skip.Add(c.Actor);
                var fc = first.CurrentCell; var z = fc.ParentZone; int r = 3 + voltage;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        var cell = ApexGeo.At(z, fc.X + dx, fc.Y + dy); if (cell == null) continue;
                        var objs = cell.Objects;
                        for (int j = 0, m = objs.Count; j < m && skip.Count < 32; j++)
                        {
                            var o = objs[j]; if (o == first || o == c.Actor) continue;
                            // Precise: only the target; Indiscriminate: never the caster, protected or important objects.
                            if (c.Policy == QebPolicy.Precise || QebWorld.Protected(o, false) || o.IsImportant()) skip.Add(o);
                        }
                    }
                int dealt;
                QebWorld.Depth++;
                try { dealt = c.Actor.Discharge(fc, c.Policy == QebPolicy.Precise ? 1 : voltage, c.Roll(lo, hi), null, null, c.Actor, c.Actor, first, null, c.Actor, skip); }
                finally { QebWorld.Depth--; skip.Clear(); }
                c.Dealt += Math.Max(0, dealt); if (!c.Struck.Contains(first)) c.Struck.Add(first);
                return 1;
            }
            int cap = Math.Max(1, rider ? arcs : c.Cap + 4);
            scratch.Clear();
            for (int i = 0; i < list.Count && scratch.Count < 16; i++) scratch.Add(list[i]);
            try
            {
                for (int i = 0; i < scratch.Count && n < cap; i++)
                {
                    var h = scratch[i]; if (h == c.Actor || !ApexCombat.Alive(h)) continue;
                    if (rider) { if (Arc(c, h, radius, "Electric", c.Roll(lo, hi), pen)) n++; continue; }
                    int amt = c.Roll(lo, hi); if (QebMx.Saves(c, a, h, null, 14 + c.Stage)) amt /= 2;
                    if (amt > 0 && c.Strike(h, "Electric", amt, pen) > 0) n++;
                    for (int j = 0; j < jumps; j++) if (!Arc(c, h, radius, "Electric", Math.Max(1, amt * jumpPct / 100), pen)) break;
                }
            }
            finally { scratch.Clear(); }
            return n;
        }
        // One arc from `from` to the nearest admitted creature within `radius` not yet struck by this cast.
        static bool Arc(QebMechContext c, GameObject from, int radius, string type, int amount, int pen)
        {
            var fc = from == null ? null : from.CurrentCell; if (fc == null || amount <= 0) return false;
            var z = fc.ParentZone;
            for (int r = 1; r <= radius; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var cell = ApexGeo.At(z, fc.X + dx, fc.Y + dy); if (cell == null) continue;
                        var h = QebMove.CreatureOn(c.Actor, cell);
                        if (h == null || h == from || c.Struck.Contains(h) || !QebMx.Harm(c, h) || !ApexGeo.Clear(fc, cell)) continue;
                        return c.Strike(h, type, amount, pen) > 0;
                    }
            return false;
        }

        // =============================================================================================================
        // radiance (4.14): Strike (Heat default; Soul; Radiant for Radiant/Holy) + caster light + optional blind (the
        // registry "blind" handler). Harmful, not Damage: in law phases it adds light, blind and the spirit bonus only.
        // Undead or ghost targets take +25% (spirit vulnerability). Preview class: DISC.
        // =============================================================================================================
        static string RadType(QebMechContext c, QebMechAtom a)
        {
            string t = c.Str(a, "type", null) ?? c.Str(a, "damage_type", null);
            if (t == "Holy" || t == "Radiant") return "Radiant";
            if (t == "Soul") return "Soul";
            if (t != null && QebWorld.KnownType(t)) return t;
            return c.Tech != null && (c.Tech.Damage == "Radiant" || c.Tech.Damage == "Soul") ? c.Tech.Damage : "Heat";
        }
        static int Radiance(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            bool law = QebElem.Law(c);
            var list = c.AtomIndex == 0 && !law ? c.Foes : c.Victims;
            string type = RadType(c, a);
            bool damage = !law && (c.AtomIndex == 0 || a.Params.Has("damage"));
            int lo, hi; QebMx.Range(c, a, "damage", 3 + c.Stage, 6 + 2 * c.Stage, out lo, out hi);
            string ds = c.Str(a, "damage", null); bool dice = QebTps.DiceAt(ds) >= 0;
            int light = QebElem.Num(c, a, "light_radius", "light", 0), lightTurns = QebMx.Clamp(QebElem.Num(c, a, "light_turns", 5), 1, 50);
            if (c.Facts != null && QebElem.Flag(c, a, "blind")) QebElem.Inline(c, QebMx.Synth(a, 1, "blind"));
            if (c.Facts != null)
                return c.Note("damage", !damage ? new QebSpan(0, 0) : dice ? QebTps.Spread(ds, c.Rank, c.Stage) : c.Span(lo, hi), "spirit_damage", damage ? new QebSpan(0, 0) : new QebSpan(Math.Max(1, c.Scale(lo) / 4), Math.Max(1, c.Scale(hi) / 4)),
                    "dc", damage ? QebMx.Dc(c, a, null, 14 + c.Stage) : 0, "light", light > 0 ? QebMx.Clamp(light, 1, 6) : 0, "light_turns", light > 0 ? lightTurns : 0);
            int pen = c.Pen(QebMx.Num(c, a, "pen", 4)), cap = Math.Max(1, c.Cap + 8), n = 0;
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (h == c.Actor || !ApexCombat.Alive(h)) continue;
                bool spirit = QebElem.Spirit(h);
                if (damage)
                {
                    // M7 (run mech-a7): the ghost rows state dice ("3d6+E holy"); they were read as their leading digit.
                    int amt = dice ? QebTps.Dice(ds, c.Rank, c.Stage, lo) : c.Roll(lo, hi); if (spirit) amt += Math.Max(1, amt / 4);
                    if (QebMx.Saves(c, a, h, null, 14 + c.Stage)) amt /= 2;
                    if (amt > 0 && c.Strike(h, type, amt, pen) > 0) n++;
                }
                else if (spirit)
                {
                    // Law phase: the kernel already dealt the beat; spirits take the +25% share as one extra packet.
                    int bonus = Math.Max(1, c.Roll(lo, hi) / 4);
                    if (c.Strike(h, type, bonus, pen) > 0) n++;
                }
                else n++;
            }
            if (light > 0 && QebMechLight.Grant(c.Actor, c.Actor, c.Tech.Id, QebMx.Clamp(light, 1, 6), lightTurns)) n++;
            if (QebElem.Flag(c, a, "blind")) n += QebElem.Inline(c, QebMx.Synth(a, 1, "blind"));
            return n;
        }

        // =============================================================================================================
        // flight (4.14): QEB IFlightSource (QebMechFlight, QebElementalHover pattern without LINQ). Passive rows (innate
        // cloudtread / cloud-riding) set the organ-bound level from the lineage path table; level 0 removes the part
        // after a safe landing (X-9: no Wings, no equipment). Rider (kirin.thunder.p): +flight_level_bonus for `turns`
        // (C-WINDOW lock "flight.bonus"). Evolution strips and re-grants (Evolve hook + passive re-application).
        // =============================================================================================================
        // FlightLevel by rank 1..5 per path (lineage JSON physiology_delta; 0 = none). Holy/demonic rows override where
        // the design gives one; draconic holy/demonic inherit the primary; kirin demonic loses flight except thunder.
        static readonly Dictionary<string, int[]> flightTable = new Dictionary<string, int[]>(StringComparer.Ordinal)
        {
            { "kirin.flame", new[] { 0, 0, 1, 2, 3 } }, { "kirin.flame.holy", new[] { 0, 2, 2, 3, 3 } },
            { "kirin.tide", new[] { 0, 0, 0, 1, 2 } }, { "kirin.tide.holy", new[] { 0, 1, 2, 2, 3 } },
            { "kirin.loam", new[] { 0, 0, 0, 0, 0 } }, { "kirin.loam.holy", new[] { 0, 0, 0, 1, 1 } },
            { "kirin.verdant", new[] { 0, 0, 0, 1, 2 } }, { "kirin.verdant.holy", new[] { 0, 1, 2, 2, 3 } },
            { "kirin.aurous", new[] { 0, 0, 1, 2, 2 } }, { "kirin.aurous.holy", new[] { 0, 1, 2, 2, 3 } },
            { "kirin.thunder", new[] { 1, 2, 2, 3, 4 } }, { "kirin.thunder.holy", new[] { 1, 2, 3, 4, 5 } }, { "kirin.thunder.demonic", new[] { 1, 2, 2, 3, 4 } },
            { "kirin.frost", new[] { 0, 0, 1, 2, 2 } }, { "kirin.frost.holy", new[] { 0, 1, 2, 2, 3 } },
            { "draconic.jiao", new[] { 0, 0, 1, 2, 3 } }, { "draconic.torch", new[] { 0, 0, 1, 2, 3 } },
            { "draconic.rain", new[] { 3, 4, 5, 6, 7 } }, { "draconic.coil", new[] { 0, 0, 0, 0, 0 } }, { "draconic.abyss", new[] { 0, 0, 0, 1, 2 } },
        };
        // Flight level of a creature's current form ("qeb.f.<lineage>.<path>[.holy|.demonic].<rank>"); 0 = none.
        public static int FlightLevelFor(GameObject o)
        {
            var evo = o == null ? null : o.GetPart<QebEvolutionPart>(); string form = evo == null ? null : evo.FormId;
            if (string.IsNullOrEmpty(form)) return 0;
            var p = form.Split('.'); if (p.Length < 5 || p[0] != "qeb" || p[1] != "f") return 0;
            string lineage = p[2], path = p[3], align = p.Length >= 6 ? p[4] : null; int rank;
            if (!int.TryParse(p[p.Length - 1], out rank)) return 0;   // the root form has no rank suffix: no flight
            rank = QebMx.Clamp(rank, 1, 5);
            int[] row = null; string key = lineage + "." + path;
            if (align != null && flightTable.TryGetValue(key + "." + align, out row)) return row[rank - 1];
            if (align == "demonic" && lineage == "kirin") return 0;          // Demonic kirin lose flight (thunder listed above)
            return flightTable.TryGetValue(key, out row) ? row[rank - 1] : 0;   // draconic holy/demonic inherit the primary
        }
        static int Flight(QebMechContext c, QebMechAtom a)
        {
            int bonus = QebMx.Clamp(QebElem.Num(c, a, "flight_level_bonus", 1), 1, 3), turns = QebMx.Clamp(QebElem.Num(c, a, "turns", 10), 1, 50);
            if (c.Facts != null) return c.Phase == QebMechPhase.Cast ? c.Note("levels", bonus, "turns", turns) : c.Note();
            if (c.Actor == null) return 0;
            if (c.Phase == QebMechPhase.Passive)
            {
                int level = FlightLevelFor(c.Actor);
                return QebMechFlight.Sync(c.Actor, level, c.Tech.Id) ? 1 : 0;
            }
            if (QebElem.Law(c) || c.Phase == QebMechPhase.Reaction) return 0;
            // Cast rider: a temporary bonus to an existing organ-bound flight (ground fallback: nothing to raise).
            var part = c.Actor.GetPart<QebMechFlight>(); if (part == null || part.Level <= 0) return 0;
            part.Bonus = bonus; QebMechanics.Lock(c.Actor, QebMechFlight.BonusLock, turns);
            return 1;
        }

        // =============================================================================================================
        // thermal.cycle (4.14): self-toggle "Open/Close the Eye" (native day/night is a HYPOTHESIS in the library; the
        // calendar is only the default while the eye was never flipped). C-WINDOW state = int property qeb.mech.eye.
        // Cast: flip, pulse (dawn Heat / dusk Cold) on admitted foes, then day light or night DV on the caster. Law and
        // rider phases: one temperature step toward the eye on victims; allies are clamped toward ambient (ally_clamp,
        // Protective write). Thermal clamps are QebWorld.Heat's (vapor/flame/brittle caps, Temps budget).
        // =============================================================================================================
        static int ThermalCycle(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Actor == null && c.Facts == null) return 0;
            int step = QebMx.Clamp(QebElem.Num(c, a, "temperature", 25 + 10 * c.Stage), 10, 300), n = 0;
            if (c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast)
            {
                int lo, hi; QebMx.Range(c, a, "pulse_damage", 6, 15, out lo, out hi);
                int radius = QebMx.Clamp(QebElem.Num(c, a, "pulse_radius", 2 + c.Stage / 2), 1, 5), lr = QebMx.Clamp(QebElem.Num(c, a, "day.light_radius", 3), 1, 6), dv = QebMx.Clamp(QebElem.Num(c, a, "night.owner_dv", 2 + c.Stage / 2), 0, 8);
                if (c.Facts != null) return c.Note("damage", c.Span(lo, hi), "radius", radius, "light", lr, "dv", dv, "degrees", step);
                bool day = !QebElem.Day(c.Actor);   // flip
                c.Actor.SetIntProperty(QebElem.EyeProp, day ? 1 : 2); int pen = c.Pen(4);
                string type = day ? "Heat" : "Cold"; var o = c.Origin;
                for (int dy = -radius; dy <= radius && o != null; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (!QebDomain.InDisc(dx, dy, radius)) continue;
                        var cell = ApexGeo.At(o.ParentZone, o.X + dx, o.Y + dy); if (cell == null || cell == o || !ApexGeo.Clear(o, cell)) continue;
                        var h = QebMove.CreatureOn(c.Actor, cell); if (h == null || !QebMx.Harm(c, h)) continue;
                        if (c.Strike(h, type, c.Roll(lo, hi), pen) > 0) { n++; if (!c.Foes.Contains(h)) c.Foes.Add(h); QebWorld.Heat(c.Actor, h, day ? step : -step, null, null, c.Policy, ref c.Budget); }
                    }
                // C-WINDOW: day light / night DV on the caster (passive while the eye stays; replaced on the next flip).
                QebMechLight.RemoveSource(c.Actor, c.Tech.Id); QebMechShift.RemoveSource(c.Actor, c.Tech.Id);
                if (day) QebMechLight.Grant(c.Actor, c.Actor, c.Tech.Id, lr, 0);
                else { if (dv > 0) QebMechShift.Grant(c.Actor, c.Actor, c.Tech.Id, day ? "noon" : "dusk", "DV", dv, 0); }
                QebMx.Note(c.Actor, day ? "The eye opens: noon." : "The eye closes: night.");
                return n + 1;
            }
            if (c.Facts != null) return c.Note("degrees", step);
            // Riders and law beats: victims drift toward the eye, allies are clamped toward ambient.
            bool toward = QebElem.Day(c.Actor);
            if (c.Policy != QebPolicy.Protective)
            {
                var list = c.Victims;
                for (int i = 0; i < list.Count && i < 32; i++)
                {
                    var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                    if (QebWorld.Heat(c.Actor, h, toward ? step : -step, null, null, c.Policy, ref c.Budget)) n++;
                }
            }
            var fr = QebMx.Friends(c);
            for (int i = 0; i < fr.Count && i < 16; i++)
            {
                var f = fr[i]; if (f == c.Actor || !QebMx.Help(c, f)) continue;
                var ph = f.Physics; if (ph == null) continue;
                int dev = ph.Temperature - ph.AmbientTemperature; if (dev > -10 && dev < 10) continue;
                if (QebWorld.Heat(c.Actor, f, dev > 0 ? -step : step, null, null, QebPolicy.Protective, ref c.Budget)) n++;
            }
            return n;
        }

        // =============================================================================================================
        // heat-theft (4.14): victims are cooled (QebWorld Heat, Temps budget, once per creature per turn in law beats);
        // in the resolver cast fires in the shape go out (benign Extinguish, cap fires_eaten/10). The caster heals from
        // the theft (QebVital.Heal, 25%/turn cap) up to heal_cap / heal_cap_per_beat; chilled riders use afflict.
        // =============================================================================================================
        static int HeatTheft(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            bool law = QebElem.Law(c);
            int step = QebMx.Clamp(QebElem.Num(c, a, "kelvin", "temperature", 30 + 15 * c.Stage), 10, 400), n = 0, heal = 0;
            int per = QebMx.Clamp(QebElem.Num(c, a, "heat_theft_per_beat", "gain", 2), 0, 10);
            int fcap = QebMx.Clamp(QebElem.Num(c, a, "fires_eaten_cap", 10), 0, 10), each = QebMx.Clamp(QebElem.Num(c, a, "heal_per_fire", 1), 0, 5), hcap = QebElem.Num(c, a, law ? "heal_cap_per_beat" : "heal_cap", law ? 24 : 10);
            int pct = QebMx.Clamp(QebMx.Pct(c, QebElem.Src(c, a, "owner_heal_pct"), "owner_heal_pct", QebMx.Pct(c, QebElem.Src(c, a, "drain_pct"), "drain_pct", 0)), 0, 50);
            if (c.Facts != null && QebElem.Has(c, a, "chilled")) QebElem.Inline(c, QebMx.Synth(a, 1, "afflict", "variant", "chilled"));
            if (c.Facts != null) return c.Note("degrees", step, "heal", per, "fires", c.AtomIndex == 0 && !law ? fcap : 0, "per_fire", c.AtomIndex == 0 && !law ? each : 0, "share", pct, "most", Math.Max(0, hcap));
            var list = c.Victims;
            for (int i = 0; i < list.Count && i < 32; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                if (law && !QebMechanics.Gate(c.Actor, QebElem.KHeatTheft, h, 1)) continue;
                if (QebWorld.Heat(c.Actor, h, -step, null, null, c.Policy, ref c.Budget)) { n++; heal += per; }
            }
            int fires = 0;
            if (c.AtomIndex == 0 && !law && c.Shape != null)
            {
                for (int i = 0; i < c.Shape.Cells.Count && fires < fcap; i++)
                {
                    var objs = c.Shape.Cells[i].Objects;
                    for (int j = objs.Count - 1; j >= 0 && fires < fcap; j--)
                    {
                        if (j >= objs.Count) continue; var o = objs[j];
                        if (o.Brain == null && o.IsAflame() && QebWorld.Extinguish(c.Actor, o, QebWorld.AreaPolicy(c.Policy), ref c.Budget)) { fires++; heal += each; }
                    }
                }
            }
            if (c.Dealt > 0) heal += c.Dealt * pct / 100;
            heal = Math.Min(heal, Math.Max(0, hcap));
            if (heal > 0) QebVital.Heal(c.Actor, c.Actor, heal);
            if (QebElem.Has(c, a, "chilled") && n > 0) QebElem.Inline(c, QebMx.Synth(a, 1, "afflict", "variant", "chilled"));
            QebMechanics.GainPer(c, "Portent", fires);   // M7e: "every 3 fires put out feed 1 Portent" (kirin frost.demonic support)
            return n + fires;
        }

        // =============================================================================================================
        // liquid (4.14): modes flood | rain | drink | freeze | spring (and "rain|flood"). C-SPAWN through the factory
        // (kinds floodwater, spring); Liquids budget; shallow only, never on stairs or deep pools, no liquid in owned
        // buildings unless Indiscriminate; at most one water spawn per law beat (U-22). Never refuses: 0 = nothing done.
        // =============================================================================================================
        static string Mode(QebMechContext c, QebMechAtom a)
        {
            string m = a.Params.Str("mode");
            // M7e (run mech-a12): draconic jiao.demonic support is authored with mode "flood" but its text and its
            // `drinks` parameter state a drink; it made four floodwater cells instead of drinking any.
            if (m == "flood" && QebElem.Has(c, a, "drinks") && QebElem.Has(c, a, "heal_per_cell")) return "drink";
            if (m != null) return m;
            if (QebElem.Has(c, a, "floodwater_cells") || QebElem.Has(c, a, "floodwater_per_front") || QebElem.Has(c, a, "floodwater_spawns_per_beat")) return "flood";
            if (QebElem.Has(c, a, "spring_turns") || QebElem.Has(c, a, "springs")) return "spring";
            if (QebElem.Has(c, a, "cells_drunk")) return "drink";
            if (QebElem.Has(c, a, "ice_turns")) return "freeze";
            if (QebElem.Has(c, a, "soaked_turns")) return "rain";
            return "flood";
        }
        static int Liquid(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Facts == null && (c.Actor == null || c.Origin == null)) return 0;
            string mode = Mode(c, a); bool law = QebElem.Law(c); int n = 0; string why = null;
            bool flood = mode.IndexOf("flood", StringComparison.Ordinal) >= 0, rain = mode.IndexOf("rain", StringComparison.Ordinal) >= 0;
            if (c.Facts != null && mode == "drink") return c.Note("cells", DrinkCells(c, a), "heal", DrinkHeal(c, a), "reach", DrinkReach(c), "damage", c.AtomIndex == 0 && !law ? c.Scale(QebElem.Num(c, a, "damage_to_occupant", 0)) : 0);
            if (c.Facts != null && rain) QebElem.Inline(c, Soaking(a));
            if (c.Facts != null && !flood && mode != "spring") return c.Note();
            if (rain) n += Rain(c, a);
            if (flood)
            {
                int want = QebMx.Clamp(QebElem.Num(c, a, "floodwater_cells", "cells", 2 + c.Stage / 2), 1, 8);
                if (law) want = Math.Min(want, Math.Min(1, QebElem.Num(c, a, "floodwater_spawns_per_beat", "floodwater_per_front", 1)));
                int turns = QebMx.Clamp(QebElem.Num(c, a, "floodwater_turns", "turns", 10), 2, 40);
                if (c.Facts != null) return c.Note("cells", want, "turns", turns);
                n += Water(c, "floodwater", want, turns, ref why);
            }
            if (mode == "spring" && c.Ultimate && c.Facts == null)
            {
                int all = QebMx.Clamp(QebElem.Num(c, a, "springs", 3), 1, 18);      // "Twelve springs erupt across 9 cells over three beats"
                return n + QebSpawnFactory.Ring(c, "spring", c.Share(all), all, 3 * (c.Beat + 1), QebMx.Clamp(QebElem.Num(c, a, "spring_turns", "turns", 20), 2, 60), o => o.RequirePart<QebSpringPulse>().Policy = (int)c.Policy, ref why);
            }
            if (mode == "spring")
            {
                int want = QebMx.Clamp(QebElem.Num(c, a, "springs", 1), 1, 2); if (law) want = 1;
                int turns = QebMx.Clamp(QebElem.Num(c, a, "spring_turns", "turns", 20), 2, 60);
                if (c.Facts != null) return c.Note("cells", want, "turns", turns);
                n += Water(c, "spring", want, turns, ref why);
            }
            if (mode == "drink") n += Drink(c, a);
            if (mode == "freeze") n += Freeze(c, a);
            if (n == 0 && why != null && c.AtomIndex == 0 && !law) QebMx.Note(c.Actor, c.Label + ": " + why);
            return n;
        }
        // Water spawns next to the struck/admitted creatures first, else around the cursor.
        static int Water(QebMechContext c, string kind, int want, int turns, ref string why)
        {
            int n = 0; var list = c.Victims;
            for (int i = 0; i < list.Count && n < want; i++) { var h = list[i]; if (h != null && h.CurrentCell != null) n += QebElem.Water(c, kind, h.CurrentCell, 1, turns, ref why); }
            if (n < want) n += QebElem.Water(c, kind, c.Cursor ?? c.Origin, want - n, turns, ref why);
            return n;
        }
        static QebMechAtom Soaking(QebMechAtom a) { return QebMx.Synth(a, 2, "afflict", "variant", "soaked"); }
        static int Rain(QebMechContext c, QebMechAtom a)
        {
            int n = 0;
            if (c.Policy != QebPolicy.Protective && c.Victims.Count > 0) n += QebElem.Inline(c, Soaking(a));
            // Fires in the shape (or on friends) go out.
            if (c.Shape != null)
                for (int i = 0; i < c.Shape.Cells.Count && i < 48; i++)
                {
                    var objs = c.Shape.Cells[i].Objects;
                    for (int j = objs.Count - 1; j >= 0; j--) { if (j >= objs.Count) continue; var o = objs[j]; if (o.IsAflame() && QebWorld.Extinguish(c.Actor, o, QebWorld.AreaPolicy(c.Policy), ref c.Budget)) n++; }
                }
            var fr = QebMx.Friends(c);
            for (int i = 0; i < fr.Count && i < 16; i++) { var f = fr[i]; if (f.IsAflame() && QebWorld.Extinguish(c.Actor, f, QebPolicy.Protective, ref c.Budget)) n++; }
            return n;
        }
        // drink: QEB floodwater/spring spawns first; native shallow open puddles (Volume < 200, unowned) for kirin rows only.
        // M7e: the creatures standing in a drunk cell are the row's only victims ("standing in a cell you drank":
        // kirin tide.demonic, draconic jiao.demonic). Before, the riders afflicted every creature in the disc, drunk
        // cell or not, and nothing at all had to be drunk. A row without `cells_drunk` drinks every cell in reach.
        static readonly List<GameObject> soaked = new List<GameObject>(16);
        static void Soak(QebMechContext c, Cell cell)
        {
            foreach (var x in ApexCombat.Creatures(cell, c.Actor)) if (!soaked.Contains(x)) soaked.Add(x);
        }
        static void KeepSoaked(List<GameObject> list, GameObject actor) { for (int i = list.Count - 1; i >= 0; i--) if (list[i] != actor && !soaked.Contains(list[i])) list.RemoveAt(i); }
        // M7e (run mech-a14): a drink with nothing in reach committed and did nothing. It is refused before anything is
        // spent. Pure: the same cells Sip would take, nothing written.
        static string LiquidCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || c.Phase != QebMechPhase.Cast || c.Actor == null || Mode(c, a) != "drink") return null;
            var o = c.Origin ?? c.Actor.CurrentCell; if (o == null) return null;
            bool native = QebElem.Kirin(c); int r = Math.Max(1, Math.Min(4, c.Radius > 0 ? c.Radius : c.Tech.Radius(c.Stage) > 0 ? c.Tech.Radius(c.Stage) : 2));
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    var cell = ApexGeo.At(o.ParentZone, o.X + dx, o.Y + dy); if (cell == null) continue;
                    if (QebSpawnFactory.KindAt(cell, "floodwater") != null || QebSpawnFactory.KindAt(cell, "spring") != null) return null;
                    if (!native) continue;
                    var pool = cell.GetOpenLiquidVolume(); var lv = pool == null ? null : pool.LiquidVolume;
                    if (lv != null && lv.IsOpenVolume() && !lv.IsWadingDepth() && lv.Volume < 200 && !pool.IsOwned() && !pool.IsImportant() && !QebWorld.Protected(pool, true)) return null;
                }
            return native ? "there is no shallow liquid within " + r + " to drink." : "there is no floodwater within " + r + " to drink.";
        }
        static int Drink(QebMechContext c, QebMechAtom a)
        {
            soaked.Clear();
            int n = Sip(c, a);
            if (c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast)
            {
                int dmg = QebElem.Num(c, a, "damage_to_occupant", 0);
                if (dmg > 0)
                    for (int i = 0; i < soaked.Count; i++)
                    {
                        var h = soaked[i]; if (!QebMx.Harm(c, h)) continue;
                        int amt = c.Roll(dmg, dmg); if (QebMx.Saves(c, a, h, null, 14 + c.Stage)) amt /= 2;
                        if (amt > 0) c.Strike(h, c.DamageType(a), amt, c.Pen(0));
                    }
                KeepSoaked(c.Foes, c.Actor); KeepSoaked(c.Friends, c.Actor);
                QebMechanics.GainPer(c, "Portent", n);
            }
            soaked.Clear();
            return n;
        }
        static int DrinkCells(QebMechContext c, QebMechAtom a) { return QebElem.Has(c, a, "cells_drunk") ? QebMx.Clamp(QebElem.Num(c, a, "cells_drunk", 3), 1, 8) : 8; }
        static int DrinkHeal(QebMechContext c, QebMechAtom a) { return QebMx.Clamp(QebElem.Num(c, a, "heal_per_cell", 4), 0, 20); }
        static int DrinkReach(QebMechContext c) { return Math.Max(1, Math.Min(4, c.Radius > 0 ? c.Radius : 2)); }
        static int Sip(QebMechContext c, QebMechAtom a)
        {
            int want = DrinkCells(c, a), each = DrinkHeal(c, a), n = 0;
            bool native = QebElem.Kirin(c); var o = c.Origin; int r = DrinkReach(c);
            for (int d = 0; d <= r && n < want; d++)
                for (int dy = -d; dy <= d && n < want; dy++)
                    for (int dx = -d; dx <= d && n < want; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != d) continue;
                        var cell = ApexGeo.At(o.ParentZone, o.X + dx, o.Y + dy); if (cell == null) continue;
                        var w = QebSpawnFactory.KindAt(cell, "floodwater") ?? QebSpawnFactory.KindAt(cell, "spring");
                        if (w != null) { if (!c.Charge(QebCharge.Liquids)) return Heal(c, n, each); Soak(c, cell); QebSpawnFactory.Expire(w, true); n++; continue; }
                        if (!native) continue;
                        var pool = cell.GetOpenLiquidVolume(); var lv = pool == null ? null : pool.LiquidVolume;
                        if (lv == null || !lv.IsOpenVolume() || lv.IsWadingDepth() || lv.Volume >= 200 || pool.IsOwned() || pool.IsImportant() || QebWorld.Protected(pool, true)) continue;
                        if (!c.Charge(QebCharge.Liquids)) return Heal(c, n, each);
                        Soak(c, cell); pool.Obliterate(null, true); n++;
                    }
            return Heal(c, n, each);
        }
        static int Heal(QebMechContext c, int cells, int each) { if (cells > 0 && each > 0) QebVital.Heal(c.Actor, c.Actor, cells * each); return cells; }
        // freeze: walkable ice through QebWorld.Freeze on open liquid in the shape. A Protective row freezes with the
        // Discriminating gate (a Protective temperature write may only move toward ambient; logged deviation).
        static int Freeze(QebMechContext c, QebMechAtom a)
        {
            if (c.Shape == null) return 0;
            var pol = c.Policy == QebPolicy.Protective ? QebPolicy.Discriminating : QebWorld.AreaPolicy(c.Policy); int n = 0;
            for (int i = 0; i < c.Shape.Cells.Count && i < 32; i++)
            {
                var cell = c.Shape.Cells[i]; if (cell.HasStairs()) continue;
                var pool = cell.GetOpenLiquidVolume(); if (pool == null || pool.IsOwned()) continue;
                if (!c.Charge(QebCharge.Liquids)) break;
                if (QebWorld.Freeze(c.Actor, pool, pol, ref c.Budget)) n++;
            }
            return n;
        }

        // =============================================================================================================
        // swim (4.14): passive or granted waterstride. The native Swimming effect is never vetoed; QebMechSwim adds a
        // MoveSpeed bonus while the bearer stands in a cell with an open liquid volume (speed -25, stride -40).
        // =============================================================================================================
        static int Swim(QebMechContext c, QebMechAtom a)
        {
            string mode = a.Params.Str("mode") ?? QebElem.Str(c, a, "mode") ?? "speed"; if (mode != "stride") mode = "speed";
            int turns = QebMx.Clamp(QebElem.Num(c, a, "waterstride_turns", "turns", 10), 1, 60), n = 0;
            if (c.Facts != null) return c.Note("move", mode == "stride" ? 40 : 25, "turns", c.Phase == QebMechPhase.Passive ? 0 : turns);
            if (c.Actor == null) return 0;
            if (c.Phase == QebMechPhase.Passive) return QebMechSwim.Grant(c.Actor, c.Actor, c.Tech.Id, mode, 0) ? 1 : 0;
            var fr = QebMx.Friends(c);
            for (int i = 0; i < fr.Count && i < 16; i++)
            {
                var f = fr[i]; if (!QebMx.Help(c, f) || !c.Charge(QebCharge.Effects)) continue;
                if (QebMechSwim.Grant(f, c.Actor, c.Tech.Id, mode, turns)) n++;
            }
            return n;
        }

        // =============================================================================================================
        // quake (4.14): Strike + optional prone (registry stall) + terrain. Fliers are immune. Terrain through
        // QebWorld.Terrain (Structural budget, DL-05 tier/edge/owned gates) only when the row has no terrain atom.
        // Preview class: DISC.
        // =============================================================================================================
        static int Quake(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            var list = c.AtomIndex == 0 ? c.Foes : c.Victims;
            int lo, hi; QebMx.Range(c, a, "damage", 6 + 2 * c.Stage, 10 + 3 * c.Stage, out lo, out hi);
            if (c.Facts != null && QebElem.Has(c, a, "prone")) QebElem.Inline(c, QebMx.Synth(a, 1, "stall", "turns", "1"));
            if (c.Facts != null) return c.Note("damage", c.Span(lo, hi), "dc", QebMx.Dc(c, a, null, 14 + c.Stage), "dug", QebMx.Clamp(QebElem.Num(c, a, "excavate_cells", 6), 0, 12));
            string type = c.DamageType(a); int pen = c.Pen(QebMx.Num(c, a, "pen", 4)), cap = Math.Max(1, c.Cap + 8), n = 0;
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (h == c.Actor || !ApexCombat.Alive(h) || h.IsFlying) continue;
                int amt = c.Roll(lo, hi); if (QebMx.Saves(c, a, h, null, 14 + c.Stage)) amt /= 2;
                if (amt > 0 && c.Strike(h, type, amt, pen) > 0) n++;
            }
            if (n > 0 && QebElem.Has(c, a, "prone")) QebElem.Inline(c, QebMx.Synth(a, 1, "stall", "turns", "1"));
            int tier = Math.Min(c.Terrain, QebMx.Clamp(QebElem.Num(c, a, "terrain_tier", "tier", 0), 0, 3));
            if (tier > 0 && c.Shape != null && !HasAtom(c.Tech, "terrain"))
            {
                int tlo = Math.Max(1, lo), cells = QebMx.Clamp(QebElem.Num(c, a, "excavate_cells", 6), 0, 12), done = 0;
                for (int i = 0; i < c.Shape.Cells.Count && done < cells; i++)
                    if (QebWorld.Terrain(c.Actor, c.Shape.Cells[i], tier, "Physical", c.Roll(tlo, hi), c.Policy, ref c.Budget) > 0) done++;
            }
            return n;
        }
        static bool HasAtom(QebMechTech t, string id) { if (t == null) return false; for (int i = 0; i < t.Atoms.Length; i++) if (t.Atoms[i].Id == id) return true; return false; }

        // =============================================================================================================
        // spire (4.14): spawn kind "spire" (C-SPAWN, blocking, ExitSafe inside the factory). Never placed on a creature:
        // the occupant is first pushed one cell away from the caster (refused when it cannot move), then the spire rises
        // in the vacated cell and the occupant is struck. Without victims spires rise on free cells around the caster.
        // At most 4 per cast, 1 per law beat (U-22).
        // =============================================================================================================
        static readonly List<Cell> spireCells = new List<Cell>(8);
        static int Spire(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Facts == null && (c.Actor == null || c.Origin == null)) return 0;
            bool law = QebElem.Law(c);
            int want = QebElem.Num(c, a, "spires", QebElem.Num(c, a, "pillars", QebElem.Num(c, a, "stones", QebElem.Num(c, a, "spire_nodes", 2))));
            want = QebMx.Clamp(want, 1, 4);
            if (law) want = Math.Min(want, QebMx.Clamp(QebElem.Num(c, a, "spires_per_beat", 1), 1, 1));
            int turns = QebMx.Clamp(QebElem.Num(c, a, "spire_turns", "stone_turns", 20), 3, 40), n = 0; string why = null;
            if (c.Ultimate && c.Facts == null)      // "Eight stone spires rise on the rim", or a number with each beat, on the ring of that beat
            {
                int each = QebElem.Num(c, a, "spires_per_beat", 0), all = each > 0 ? 3 * each : QebMx.Clamp(QebElem.Num(c, a, "spires", QebElem.Num(c, a, "stones", 3)), 1, 12); var radii = c.Tech.Params.Ints("ring_radii");
                return QebSpawnFactory.Ring(c, "spire", each > 0 ? each : c.Share(all), all, radii != null && radii.Length > c.Beat ? radii[c.Beat] : c.Radius, turns, null, ref why);
            }
            int lo = 2 + c.Stage, hi = 4 + 2 * c.Stage; if (a.Params.Has("damage")) QebMx.Range(c, a, "damage", 4 + c.Stage, 8 + 2 * c.Stage, out lo, out hi);
            if (c.Facts != null) return c.Note("count", want, "turns", turns, "damage", c.Span(lo, hi));
            if (c.Policy != QebPolicy.Protective)
            {
                var list = law ? c.Victims : c.Foes;
                for (int i = 0; i < list.Count && n < want; i++)
                {
                    var h = list[i]; var from = h == null ? null : h.CurrentCell;
                    if (from == null || !QebMx.Harm(c, h) || h.IsFlying || QebMove.Anchored(h) != null || QebSpawnFactory.KindAt(from, "spire") != null) continue;
                    string dir = ApexCombat.Toward(c.Origin, from); if (dir == null) continue;
                    if (!QebWorld.Push(c.Actor, h, dir, 1000, 1, c.Policy, ref c.Budget) || h.CurrentCell == from) continue;
                    string r; var s = QebSpawnFactory.Create(c.Actor, "spire", from, turns, c.Policy, ref c.Budget, out r, c.Tech.Id);
                    if (s == null) { why = why ?? r; continue; }
                    n++;
                    c.Strike(h, "Physical", c.Roll(lo, hi), c.Pen(4));
                }
            }
            if (n < want && (!law || n == 0))
            {
                var k = QebSpawnFactory.Kind("spire"); spireCells.Clear();
                var center = c.Tech.SelfCentred ? c.Origin : (c.Cursor ?? c.Origin);
                QebSpawnFactory.Candidates(c, k, center == c.Origin ? "ring" : "target", center, 2, want - n, spireCells, null);
                for (int i = 0; i < spireCells.Count && n < want; i++)
                {
                    string r; var s = QebSpawnFactory.Create(c.Actor, "spire", spireCells[i], turns, c.Policy, ref c.Budget, out r, c.Tech.Id);
                    if (s == null) { why = why ?? r; if (r != null && r.IndexOf("missing blueprint", StringComparison.Ordinal) >= 0) break; continue; }
                    n++;
                }
                spireCells.Clear();
            }
            if (n == 0 && why != null && c.AtomIndex == 0 && !law) return QebElem.Fail(c, why);
            return n;
        }

        // =============================================================================================================
        // darkness (4.14): spawn emitter (kind "darkness") carrying the native Blackout part. Max 2 own emitters (law
        // beats refresh instead of spawning). Guard: when the caster is the player or the player's ally, the emitter is
        // placed as far from the player as the shape allows and its radius is clamped so the player and the cells
        // around them (radius 1) stay outside it. Preview class: DISC.
        // =============================================================================================================
        static readonly List<GameObject> live = new List<GameObject>(24);
        static int Darkness(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Facts == null && (c.Actor == null || c.Origin == null)) return 0;
            bool law = QebElem.Law(c);
            int r = QebMx.Clamp(QebElem.Num(c, a, "blackout_radius", "radius", 2 + c.Stage / 2), 1, 9);
            int turns = QebMx.Clamp(QebElem.Num(c, a, "turns", 8), 2, 40);
            if (c.Facts != null) return c.Note("radius", r, "turns", turns, "dv", OwnerDv(c, a));
            var player = The.Player; bool guard = player != null && (c.Actor == player || QebWorld.Ally(player, c.Actor)) && player.CurrentZone == c.Origin.ParentZone;
            // Existing own emitters: refresh (law beats always; casts when the cap of 2 is reached).
            QebMechanics.SpawnLive(c.Actor, live); GameObject oldest = null; int own = 0, oldestBorn = int.MaxValue;
            for (int i = 0; i < live.Count; i++)
            {
                var o = live[i]; var k = QebSpawnFactory.KindOf(o); if (k == null || k.Id != "darkness") continue;
                own++; int b = o.GetIntProperty(QebSpawnFactory.BornProp, 0); if (b < oldestBorn) { oldestBorn = b; oldest = o; }
            }
            live.Clear();
            if (oldest != null && (law || own >= 2))
            {
                var t = oldest.GetPart<XRL.World.Parts.Temporary>(); if (t != null) t.Duration = Math.Max(t.Duration, turns);
                var bo = oldest.GetPart<Blackout>(); if (bo != null) bo.Radius = Clamp(oldest.CurrentCell, player, guard, r);
                Owner(c, a, turns);
                return 1;
            }
            Cell at = c.Tech.SelfCentred ? c.Origin : (c.Cursor ?? c.Origin);
            if (guard)
            {
                // Farthest admissible cell of the shape from the player (bounded by the shape cap).
                var pc = player.CurrentCell; Cell best = null; int bestD = -1;
                if (c.Shape != null) for (int i = 0; i < c.Shape.Cells.Count; i++) { var cell = c.Shape.Cells[i]; int d = ApexGeo.Dist(cell, pc); if (d > bestD && !QebSpawnFactory.HasCreature(cell)) { bestD = d; best = cell; } }
                if (best != null && ApexGeo.Dist(at, pc) < bestD) at = best;
            }
            int rr = Clamp(at, player, guard, r);
            if (rr < 1) return QebElem.Fail(c, "the night would fall on you; aim it farther away.");
            if (QebSpawnFactory.HasCreature(at))
            {
                var k = QebSpawnFactory.Kind("darkness"); spireCells.Clear(); QebSpawnFactory.Candidates(c, k, "target", at, 1, 1, spireCells, null);
                at = spireCells.Count > 0 ? spireCells[0] : null; spireCells.Clear();
                if (at == null) return QebElem.Fail(c, "there is no room for the darkness.");
                rr = Clamp(at, player, guard, r); if (rr < 1) return QebElem.Fail(c, "the night would fall on you; aim it farther away.");
            }
            string why; var e = QebSpawnFactory.Create(c.Actor, "darkness", at, turns, c.Policy, ref c.Budget, out why, c.Tech.Id);
            if (e == null) return QebElem.Fail(c, why ?? "the darkness cannot take shape.");
            var blk = e.RequirePart<Blackout>(); blk.OnlyIfCharged = false; blk.Lit = true; blk.Radius = rr;
            Owner(c, a, turns);
            return 1;
        }
        // The guard radius: Chebyshev distance to the player minus 2 (player cell and its neighbours stay lit).
        static int Clamp(Cell at, GameObject player, bool guard, int r)
        {
            if (!guard || at == null || player == null || player.CurrentCell == null) return r;
            return Math.Min(r, ApexGeo.Dist(at, player.CurrentCell) - 2);
        }
        static int OwnerDv(QebMechContext c, QebMechAtom a) { return QebMx.Clamp(QebElem.Num(c, a, "owner_dv", 0), 0, 8); }
        static void Owner(QebMechContext c, QebMechAtom a, int turns)
        {
            int dv = OwnerDv(c, a);
            if (dv > 0) QebMechShift.Grant(c.Actor, c.Actor, c.Tech.Id, "long night", "DV", dv, turns);
        }

        // =============================================================================================================
        // burrow (4.14, alias dragon.burrow; draconic.json physiology_delta.burrow_mechanic of qeb.p.draconic.coil):
        // "Mountain Vein from rank 2: may move into natural rock (T3 allowlist, reusing QebEarthBurrow) at double move
        // cost; never through constructed walls, borders or checkpoint zones" (no excavation: the rock stays).
        // Passive only (the kernel path-delta reader, QebMechanics.ApplyPathDeltas): syncs the QebMechBurrow part on the
        // owner. The path (tech Owner = the <pathdelta> Path) and the minimum rank ("from rank N" in the `burrow` prose,
        // else `min_rank`, else 2) are re-checked on every blocked step, so holy/demonic coil forms inherit it.
        // =============================================================================================================
        static int Burrow(QebMechContext c, QebMechAtom a)
        {
            if (c.Actor == null) return 0;
            if (c.Phase != QebMechPhase.Passive) return QebElem.Fail(c, "Mountain Vein is a way of moving, not a working.");
            int min = QebMx.Clamp(QebMechBurrow.RankFromProse(QebElem.Str(c, a, "burrow"), QebElem.Num(c, a, "min_rank", 2)), 1, 5);
            string path = c.Tech == null ? null : c.Tech.Owner;
            return QebMechBurrow.Sync(c.Actor, c.Tech == null ? "" : c.Tech.Id, path, min) ? 1 : 0;
        }
    }
}

namespace XRL.World.Parts
{
    using QudEvolutionBenchmark;

    // flight (4.14): organ-bound QEB flight source. NEW class (Schema 1). Level comes from the lineage path table and
    // is re-set by the passive row after every evolution/load; level 0 strips the part after a safe landing. The rider
    // bonus is valid only while the registry lock "flight.bonus" holds (C-WINDOW). Mirrors QebElementalHover/QebMechLift
    // without LINQ. Removal over a pit or deep liquid first moves the bearer to the nearest safe cell.
    [Serializable]
    public class QebMechFlight : IPart, IFlightSource
    {
        public const string BonusLock = "flight.bonus";
        public int Schema = 1;
        public int Level, Bonus;
        public bool Flying;
        public Guid Ability = Guid.Empty;
        public string Source = "";
        [NonSerialized] bool landing;
        public int FlightLevel { get { int b = Bonus > 0 && ParentObject != null && QebMechanics.Locked(ParentObject, BonusLock) ? Bonus : 0; return Math.Max(1, Level + b); } }
        public int FlightBaseFallChance { get { return 0; } }
        public bool FlightRequiresOngoingEffort { get { return false; } }
        public string FlightEvent { get { return "qeb.cmd.mech.flight"; } }
        public string FlightActivatedAbilityClass { get { return "Monster"; } }
        public string FlightSourceDescription { get { return "cloud-treading"; } }
        public bool FlightFlying { get { return Flying; } set { Flying = value; } }
        public Guid FlightActivatedAbilityID { get { return Ability; } set { Ability = value; } }

        // Idempotent passive grant. Returns true when the creature now has the source at `level`.
        public static bool Sync(GameObject o, int level, string source)
        {
            if (o == null) return false;
            var p = o.GetPart<QebMechFlight>();
            if (level <= 0) { if (p != null) p.Strip(true); return false; }
            if (p == null) { p = new QebMechFlight { Level = level, Source = source ?? "" }; o.AddPart(p); }
            p.Level = level; p.Source = source ?? p.Source; p.Setup();
            return true;
        }
        public static void Strip(GameObject o, bool silent) { var p = o == null ? null : o.GetPart<QebMechFlight>(); if (p != null) p.Strip(silent); }
        void Setup() { if (Ability == Guid.Empty && ParentObject != null) Flight.AbilitySetup(ParentObject, ParentObject, this); }
        public override void AddedAfterCreation() { base.AddedAfterCreation(); Setup(); }
        // Safe landing (nearest non-hazard cell), native StopFlying, ability teardown, then the part removes itself.
        public void Strip(bool silent)
        {
            var o = ParentObject; if (o == null || landing) return;
            landing = true;
            try
            {
                if (Flying) { SafeCell(o); Flight.StopFlying(o, o, this, Silent: silent); }
                Flying = false;
                if (Ability != Guid.Empty) Flight.AbilityTeardown(o, o, this);
                o.RemovePart(this);
            }
            catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB flight strip failed: " + e.Message); }
            finally { landing = false; }
        }
        static void SafeCell(GameObject o)
        {
            var cell = o.CurrentCell; if (cell == null || !QebMove.Hazard(o, cell, false)) return;
            var z = cell.ParentZone;
            for (int r = 1; r <= 6; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var c = ApexGeo.At(z, cell.X + dx, cell.Y + dy);
                        if (c != null && !c.IsSolidFor(o) && c.IsEmptyFor(o) && !QebMove.HasCreature(c, o) && !QebMove.Hazard(o, c, false)) { QebMove.Revert(o, c); return; }
                    }
        }
        static bool PullDown(Cell cell)
        {
            if (cell == null) return false; var objs = cell.Objects;
            for (int i = 0, n = objs.Count; i < n; i++) { var s = objs[i].GetPart<StairsDown>(); if (s != null && s.PullDown) return true; }
            return false;
        }
        public override void Remove()
        {
            var o = ParentObject;
            if (o != null && !landing)
            {
                try { if (Flying) { Flying = false; Flight.StopFlying(o, o, this, Silent: true); } if (Ability != Guid.Empty) Flight.AbilityTeardown(o, o, this); } catch { }
            }
            base.Remove();
        }
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == CommandEvent.ID || ID == EndTurnEvent.ID || ID == EnteredCellEvent.ID || ID == ObjectStoppedFlyingEvent.ID
                || ID == MovementModeChangedEvent.ID || ID == BodyPositionChangedEvent.ID || ID == AttemptToLandEvent.ID
                || ID == GetMovementCapabilitiesEvent.ID || ID == ReplicaCreatedEvent.ID || base.WantEvent(ID, cascade);
        }
        public override bool HandleEvent(CommandEvent E)
        {
            if (E.Command != FlightEvent) return base.HandleEvent(E);
            Setup(); var o = ParentObject;
            if (!o.IsActivatedAbilityUsable(Ability)) return false;
            if (Flying)
            {
                if (PullDown(o.CurrentCell)) { o.Fail("Move over solid ground before you land."); return false; }
                Flight.StopFlying(o, o, this);
            }
            else Flight.StartFlying(o, o, this);
            return false;
        }
        public override bool HandleEvent(GetMovementCapabilitiesEvent E)
        {
            if (E.Actor == ParentObject) { Setup(); var ab = ParentObject.GetActivatedAbility(Ability); if (ab != null) E.Add(ab.DisplayName, FlightEvent, 19000, ab); }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(EndTurnEvent E)
        {
            var o = ParentObject;
            // Organ loss without an evolution (no QEB evolution part any more): land safely and go.
            if (o != null && !landing && o.GetPart<QebEvolutionPart>() == null) { Strip(true); return base.HandleEvent(E); }
            if (Bonus > 0 && o != null && !QebMechanics.Locked(o, BonusLock)) Bonus = 0;
            if (Flying) Flight.MaintainFlight(o, o, this);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(EnteredCellEvent E) { if (Flying && !landing) Flight.CheckFlight(ParentObject, ParentObject, this); return base.HandleEvent(E); }
        public override bool HandleEvent(ObjectStoppedFlyingEvent E) { if (!landing) Flight.SyncFlying(ParentObject, ParentObject, this); return base.HandleEvent(E); }
        void MovementChanged(string to, bool involuntary)
        {
            if (!Flying || to == "Flying") return;
            if (involuntary) Flight.FailFlying(ParentObject, ParentObject, this); else Flight.StopFlying(ParentObject, ParentObject, this);
        }
        public override bool HandleEvent(BodyPositionChangedEvent E) { MovementChanged(E.To, E.Involuntary); return base.HandleEvent(E); }
        public override bool HandleEvent(MovementModeChangedEvent E) { MovementChanged(E.To, E.Involuntary); return base.HandleEvent(E); }
        public override bool HandleEvent(AttemptToLandEvent E)
        {
            if (Flying && Flight.StopFlying(ParentObject, ParentObject, this)) return false;
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(ReplicaCreatedEvent E)
        {
            if (E.Object == ParentObject) { if (Flying) { Flying = false; try { Flight.StopFlying(ParentObject, ParentObject, this, Silent: true); } catch { } } E.WantToRemove(this); }
            return base.HandleEvent(E);
        }
    }

    // liquid spring (4.14): behaviour part on a QEB spring spawn. NEW class (Schema 1). Every 2 turns: fires within 1
    // go out (benign) and one adjacent floodwater spawn of the spring's owner is attempted (Liquids + Spawns from the
    // per-turn tick budget; factory caps; shallow-only placement rules). Bounded: 9 cells per tick.
    [Serializable]
    public class QebSpringPulse : IPart
    {
        public int Schema = 1;
        public int Policy = (int)QebPolicy.Discriminating;
        public int Tick;
        public override bool WantTurnTick() { return true; }
        public override void TurnTick(long TimeTick, int Amount)
        {
            try
            {
                var o = ParentObject; var cell = o == null ? null : o.CurrentCell; if (cell == null) return;
                if (++Tick % 2 != 0) return;
                var owner = QebSpawnFactory.OwnerOf(o); if (owner == null || !ApexCombat.Alive(owner)) return;
                var pol = (QebPolicy)QebMx.Clamp(Policy, 0, 3); Cell spot = null;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var c = ApexGeo.At(cell.ParentZone, cell.X + dx, cell.Y + dy); if (c == null) continue;
                        var objs = c.Objects;
                        for (int j = objs.Count - 1; j >= 0; j--) { if (j >= objs.Count) continue; var x = objs[j]; if (x.IsAflame()) QebWorld.Extinguish(owner, x, QebWorld.AreaPolicy(pol), ref QebMx.TickBudget()); }
                        if (spot == null && c != cell && QebElem.LiquidOk(c, pol) && !QebSpawnFactory.HasCreature(c) && QebSpawnFactory.KindAt(c, null) == null) spot = c;
                    }
                if (spot == null || !QebMx.TickCharge(QebCharge.Liquids, owner)) return;
                string why; QebSpawnFactory.Create(owner, "floodwater", spot, 6, pol, ref QebMx.TickBudget(), out why, o.GetStringProperty(QebSpawnFactory.TechProp));
            }
            catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB spring pulse failed: " + e.Message); }
        }
        public override bool WantEvent(int ID, int cascade) { return ID == ReplicaCreatedEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(ReplicaCreatedEvent E) { if (E.Object == ParentObject) E.WantToRemove(this); return base.HandleEvent(E); }
    }

    // burrow (4.14, M4-followups): Mountain Vein. NEW class (Schema 1; ints and strings only). The bearer may step INTO a
    // natural-rock cell (QebWorld.IsNaturalRock + TerrainTier 3: the QebEarthBurrow allowlist, never owned, constructed,
    // heritage, important or protected walls), leaving the rock intact, at double move cost; never on a zone border, the
    // world map or in a checkpoint zone. Native basis (VERIFIED_LOCAL, decompile of build 2.0.211.57):
    //   Physics.HandleEvent(ObjectEnteringCellEvent) (XRL.World.Parts/Physics.cs:2501-2540) blocks a mover on a solid
    //   object only if E.Object.FireEvent(Event "ObjectEnteringCellBlockedBySolid", "Object" = the solid) returns true;
    //   RealityStabilized.FireEvent (XRL.World.Effects/RealityStabilized.cs:900) is the native precedent for answering
    //   false. GameObject.UseEnergy(Amount, "Movement ...") applies the MoveSpeed scaling (GameObject.cs:3645-3672).
    //   Zone.IsCheckpoint() (XRL.World/Zone.cs:2277). Path and rank are re-read from QebEvolutionPart.FormId on every
    //   blocked step, so the part is inert on a form that does not qualify. Per-step cost: one cell scan, no allocation.
    [Serializable]
    public class QebMechBurrow : IPart
    {
        public int Schema = 1;
        public string Source = "", Path = "";
        public int MinRank = 2;
        [NonSerialized] bool notified;

        // Idempotent passive grant/strip. Returns true when the bearer now holds Mountain Vein.
        public static bool Sync(GameObject o, string source, string path, int minRank)
        {
            if (o == null) return false;
            var p = o.GetPart<QebMechBurrow>();
            if (string.IsNullOrEmpty(path)) { if (p != null) p.Strip(); return false; }
            if (p == null) { p = new QebMechBurrow(); o.AddPart(p); }
            p.Source = source ?? ""; p.Path = path; p.MinRank = Math.Max(1, Math.Min(5, minRank));
            if (!p.Eligible()) { p.Strip(); return false; }
            return true;
        }
        public static void Revalidate(GameObject o) { var p = o == null ? null : o.GetPart<QebMechBurrow>(); if (p != null && !p.Eligible()) p.Strip(); }
        // "Mountain Vein from rank 2: ..." -> 2; def when the prose names no rank. Allocation-free.
        public static int RankFromProse(string s, int def)
        {
            if (string.IsNullOrEmpty(s)) return def; int at = s.IndexOf("rank ", StringComparison.Ordinal); if (at < 0) return def;
            int i = at + 5, v = 0; bool any = false;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9' && v < 100) { v = v * 10 + (s[i++] - '0'); any = true; }
            return any ? v : def;
        }
        // The current form's ancestry path ("qeb.f.<lineage>.<path>[.holy|.demonic].<rank>" -> "qeb.p.<lineage>.<path>")
        // matches Path and its rank reaches MinRank. The root form has no rank and never qualifies.
        public bool Eligible()
        {
            var o = ParentObject; if (o == null || string.IsNullOrEmpty(Path)) return false;
            var evo = o.GetPart<QebEvolutionPart>(); string form = evo == null ? null : evo.FormId;
            if (string.IsNullOrEmpty(form) || !form.StartsWith("qeb.f.", StringComparison.Ordinal)) return false;
            int last = form.LastIndexOf('.'); int rank = 0;
            for (int i = last + 1; i < form.Length; i++) { char ch = form[i]; if (ch < '0' || ch > '9') return false; rank = rank * 10 + (ch - '0'); if (rank > 9) return false; }
            if (last < 0 || last == form.Length - 1 || rank < MinRank) return false;
            // ancestry = the first two segments after "qeb.f." must equal Path's after "qeb.p."
            if (!Path.StartsWith("qeb.p.", StringComparison.Ordinal)) return false;
            int n = Path.Length - 6;
            if (form.Length < 6 + n + 1 || string.CompareOrdinal(form, 6, Path, 6, n) != 0 || form[6 + n] != '.') return false;
            return true;
        }
        // The one solid object a step may enter: a qualifying natural-rock wall in a cell this bearer may burrow into.
        public bool Admits(GameObject wall)
        {
            var o = ParentObject; if (o == null || wall == null || o.IsFlying) return false;
            var cell = wall.CurrentCell; var here = o.CurrentCell; if (cell == null || here == null || cell.ParentZone != here.ParentZone) return false;
            var z = cell.ParentZone; if (z == null || cell.OnWorldMap()) return false;
            if (cell.X <= 0 || cell.Y <= 0 || cell.X >= z.Width - 1 || cell.Y >= z.Height - 1) return false;
            if (!wall.IsWall() || !QebWorld.IsNaturalRock(wall) || QebWorld.TerrainTier(wall) != 3 || QebWorld.Protected(wall, true)) return false;
            if (wall.IsOwned() || wall.HasTagOrProperty("Indestructible") || wall.HasPart<Body>()) return false;
            bool checkpoint; try { checkpoint = z.IsCheckpoint(); } catch { checkpoint = true; }
            if (checkpoint) return false;
            return Eligible();
        }
        static bool InRock(Cell cell)
        {
            if (cell == null) return false; var objs = cell.Objects;
            for (int i = 0, n = objs.Count; i < n; i++) { var x = objs[i]; if (x.IsWall() && QebWorld.IsNaturalRock(x)) return true; }
            return false;
        }
        // Strip: a bearer standing inside rock is first set down on the nearest open, non-hazard cell (within 6).
        public void Strip()
        {
            var o = ParentObject; if (o == null) return;
            var cell = o.CurrentCell;
            o.RemovePart(this);
            if (cell == null || !InRock(cell) || !cell.IsSolidFor(o)) return;
            var z = cell.ParentZone;
            for (int r = 1; r <= 6; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var c = ApexGeo.At(z, cell.X + dx, cell.Y + dy);
                        if (c != null && !c.IsSolidFor(o) && c.IsEmptyFor(o) && !QebMove.HasCreature(c, o) && !QebMove.Hazard(o, c, false)) { QebMove.Revert(o, c); return; }
                    }
        }
        public override void Register(GameObject Object, IEventRegistrar Registrar) { Registrar.Register("ObjectEnteringCellBlockedBySolid"); base.Register(Object, Registrar); }
        public override bool FireEvent(Event E)
        {
            if (E.ID == "ObjectEnteringCellBlockedBySolid")
            {
                bool pass = false;
                try { pass = Admits(E.GetGameObjectParameter("Object")); }
                catch (Exception ex) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB burrow check failed: " + ex.Message); }
                if (pass) return false;   // the rock parts for the bearer: Physics does not block (no excavation)
            }
            return base.FireEvent(E);
        }
        public override bool WantEvent(int ID, int cascade) { return ID == EnteredCellEvent.ID || ID == ReplicaCreatedEvent.ID || base.WantEvent(ID, cascade); }
        // Double move cost: a voluntary step that ends inside rock pays one more native movement charge.
        public override bool HandleEvent(EnteredCellEvent E)
        {
            if (E.Object == ParentObject && !E.Forced && !E.System && InRock(E.Cell) && ParentObject != null)
            {
                ParentObject.UseEnergy(1000, "Movement Burrow");
                if (!notified && ParentObject.IsPlayer()) { notified = true; XRL.Messages.MessageQueue.AddPlayerMessage("The rock's vein opens for you and closes behind (Mountain Vein: double move cost)."); }
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(ReplicaCreatedEvent E) { if (E.Object == ParentObject) E.WantToRemove(this); return base.HandleEvent(E); }
    }
}

namespace XRL.World.Effects
{
    using QudEvolutionBenchmark;

    // swim (4.14): C-EFFECT waterstride. NEW class (Schema via QebMechFx). MoveSpeed bonus (lower is faster) only while
    // the bearer's cell holds an open liquid volume; re-evaluated on entering a cell and at the start of its turn.
    [Serializable]
    public class QebMechSwim : QebMechFx
    {
        public string Mode = "speed"; public int Amount = 25; public bool Wet;
        public QebMechSwim() { DisplayName = "{{B|waterstriding}}"; Duration = 1; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Moves " + Amount + " faster while in water" + (Mode == "stride" ? " (at a run)" : "") + "."; }
        public static bool Grant(GameObject f, GameObject caster, string source, string mode, int turns)
        {
            if (f == null) return false;
            int amount = mode == "stride" ? 40 : 25;
            var old = Find<QebMechSwim>(f, source);
            if (old != null)
            {
                old.Mode = mode; old.Amount = Math.Max(old.Amount, amount);
                if (turns <= 0) { old.Passive = true; old.Duration = DURATION_INDEFINITE; } else if (!old.Passive) old.Duration = Math.Max(old.Duration, turns);
                old.Refresh(); return true;
            }
            var e = new QebMechSwim { Mode = mode, Amount = amount };
            e.Bind(caster, source, turns <= 0); if (turns > 0) e.Duration = Math.Min(999, turns);
            return f.ApplyEffect(e, caster);
        }
        public override bool Apply(GameObject obj) { Refresh(); return true; }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); base.Remove(obj); }
        void Refresh()
        {
            var o = Object; if (o == null) return;
            var cell = o.CurrentCell; bool wet = cell != null && cell.HasOpenLiquidVolume();
            if (wet == Wet && (!wet || StatShifter.GetStatShift(o, "MoveSpeed") == -Amount)) return;
            Wet = wet;
            if (o.HasStat("MoveSpeed")) StatShifter.SetStatShift("MoveSpeed", wet ? -QudEvolutionBenchmark.QebMx.Clamp(Amount, 0, 60) : 0);
        }
        public override bool WantEvent(int ID, int cascade) { return ID == EnteredCellEvent.ID || ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(EnteredCellEvent E) { if (E.Object == Object) Refresh(); return base.HandleEvent(E); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E) { Refresh(); return base.HandleEvent(E); }
    }
}
