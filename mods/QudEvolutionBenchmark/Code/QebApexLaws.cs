using System;
using System.Collections.Generic;
using System.Linq;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Effects;

// v0.5.0 (K2, ARCHITECTURE 2.5, DL-05/07): every Domain is a sovereign disc; the lineage law draws pattern roles
// inside it (lengths scaled by QebApexField.Span) and the organ fills the rest with Body ground. Beat targeting
// is role-mask based over the beat census (no per-beat closures), admitted by the Domain policy, claimed in the
// caster ledger; v0.4 Safe refuges became Body ground, Node eddies/lees or Second lobes (see impl/K2-domains.md).
// Once-gates are long keys; per-creature memory is keyed by reference. Mental riders use QebMental (DL-04).
// v0.3.0 Apex lineage laws. Each law composes the shared bounded geometry and
// native adjudication primitives into that lineage's governing principle. Numeric
// tuning comes from the catalog; only shapes and riders live here. Class C/D
// research mechanics use the research's documented lower-risk routes (see
// docs/post_v030_apex/DOMAIN_IMPLEMENTATION_MATRIX.csv for every deviation).
namespace QudEvolutionBenchmark
{
    public sealed class ApexAim
    {
        public Cell Cell; public int Mode; public string Family;
        public static ApexAim At(Cell c, int mode = 0) { return c == null ? null : new ApexAim { Cell = c, Mode = mode }; }
    }
    public sealed class ApexOutcome
    {
        public bool Committed; public string Reason, Message;
        public ApexShape Shape; public QebApexField Field; public QebApexWindup Windup;
        public readonly List<GameObject> Hit = new List<GameObject>();
        public readonly List<Cell> Fx = new List<Cell>();
        public static ApexOutcome Reject(string reason) { return new ApexOutcome { Committed = false, Reason = reason }; }
    }

    public abstract class ApexLaw
    {
        static Dictionary<string, ApexLaw> laws;
        public static ApexLaw For(string key)
        {
            if (laws == null)
                laws = new Dictionary<string, ApexLaw> {
                    {"slime",new SlimeLaw()},{"goblin",new GoblinLaw()},{"kobold",new KoboldLaw()},{"skeleton",new SkeletonLaw()},
                    {"snake",new SnakeLaw()},{"water",new WaterLaw()},{"wind",new WindLaw()},{"fire",new FireLaw()},
                    {"earth",new EarthLaw()},{"ice",new IceLaw()},{"gravity",new GravityLaw()} };
            ApexLaw law; if (!laws.TryGetValue(key ?? "", out law)) throw new InvalidOperationException("Unknown Apex law " + key); return law;
        }
        public abstract string Summary(string slot);
        // Enhanced (transformation 5) Domain law, one line per lineage.
        public abstract string EnhancedSummary();
        // Native ability text: Domains state their player origin and Enhanced law.
        public string Text(string slot)
        {
            if (slot != "d") return Summary(slot);
            return "Rises from your own tile; you choose only its facing. " + Summary(slot) + " Transformation 5 (Enhanced): " + EnhancedSummary();
        }
        protected const double PI = Math.PI;

        // ---------- aiming (native pickers; cancellation returns null, free) ----------
        protected virtual PickTarget.PickStyle SignatureStyle { get { return PickTarget.PickStyle.Cone; } }
        protected virtual int SignatureRadius(ApexCast c) { return 60; }
        protected virtual int SignatureRange(ApexCast c) { return 6; }
        public virtual ApexAim Aim(ApexCast c)
        {
            if (!c.Actor.IsPlayer()) return null;
            switch (c.Technique.Slot)
            {
                // v0.5.0 (K3): the signature previews its exact area (SignatureShape) in the mod-owned picker.
                case "s": return ApexAim.At(QebAreaPicker.Pick(SignaturePreview(c)));
                case "p": return AimSupport(c);
                // v0.3.1: the Domain rises from the caster's tile; the picker chooses only its facing.
                case "d": return ApexAim.At(PickFacing(c));
                default:
                    bool assisted = c.Field != null && !c.Field.Consumed;
                    return ApexAim.At(Pick(c, PickTarget.PickStyle.Burst, assisted ? 4 : 3, assisted ? QebDomain.AssistedUltimateRadius : QebDomain.SoloUltimateRadius));
            }
        }
        protected static Cell PickFacing(ApexCast c)
        {
            var o = c.Origin;
            return PickTarget.ShowPicker(PickTarget.PickStyle.Line, 1, 8, o.X, o.Y, Locked: false, VisLevel: AllowVis.Any, Label: c.Technique.Name + ": choose its facing (it rises from your tile)", EnforceRange: true);
        }
        protected static Cell Pick(ApexCast c, PickTarget.PickStyle style, int radius, int range)
        {
            var o = c.Origin;
            return PickTarget.ShowPicker(style, radius, range, o.X, o.Y, Locked: false, VisLevel: AllowVis.OnlyVisible, Label: c.Technique.Name, EnforceRange: true);
        }
        // ---------- signature area (v0.5.0 K3, ARCHITECTURE 2.6, DL-08) ----------
        // SignatureShape is the signature's exact struck area for a target cell, cast from `from` (the caster's tile,
        // or Kobold's predicted landing cell). Signature() resolves with this same builder, and the player's aim goes
        // through QebAreaPicker drawing it. Builders are pure: no RNG, no movement, no events, no state writes.
        // null = no area at that point (refused aim).
        public abstract ApexShape SignatureShape(ApexCast c, Cell from, Cell target);
        // The organ's engine-side check for slot 0 (QebApexOrgan.Activate): same zone, within 6, clear line.
        public virtual string SignatureRefusal(ApexCast c, Cell target)
        {
            return target == null || target.ParentZone != c.Zone || ApexGeo.Dist(c.Origin, target) > 6 || !ApexGeo.Clear(c.Origin, target) ? "choose a visible point within 6." : null;
        }
        // Preview cell origin of the area (Kobold charges first).
        protected virtual Cell SignatureFrom(ApexCast c, Cell target) { return c.Origin; }
        protected virtual string SignatureTiming(ApexCast c) { return null; }
        // Class map for AreaStrike signatures: every admitted creature in shape order up to the cap is struck, so all
        // roles read Guaranteed (riders with saves are named on the hover line).
        protected virtual void SignatureRoles(QebAreaRequest q) { q.Notes("main", "secondary arm", "node", "link", "ground"); }
        public QebAreaRequest SignaturePreview(ApexCast c)
        {
            var t = c.Technique;
            var q = new QebAreaRequest { Actor = c.Actor, Label = t.Name, Range = Math.Min(6, SignatureRange(c)), Visible = true, Policy = t.Policy, Terrain = 0, Cap = Cap(c),
                Timing = SignatureTiming(c), Build = cur => SignatureShape(c, SignatureFrom(c, cur), cur), Check = cur => SignatureRefusal(c, cur) };
            SignatureRoles(q);
            return q;
        }

        protected virtual ApexAim AimSupport(ApexCast c) { return SelfOrAdjacentAlly(c); }
        // Self or one adjacent party member: a native option list; Escape cancels free.
        protected static ApexAim SelfOrAdjacentAlly(ApexCast c, int reach = 1)
        {
            var allies = ApexCombat.Allies(c.Actor, c.Origin.GetLocalAdjacentCells(reach, false), 6).Where(a => a != c.Actor).ToList();
            if (allies.Count == 0) return ApexAim.At(c.Origin);
            var names = new List<string> { "Yourself" }; names.AddRange(allies.Select(a => a.ShortDisplayName));
            int choice = Popup.ShowOptionList(Title: c.Technique.Name, Options: names, AllowEscape: true, Intro: "Choose the warded creature.");
            if (choice < 0) return null;
            return ApexAim.At(choice == 0 ? c.Origin : allies[choice - 1].CurrentCell);
        }

        // ---------- shared helpers ----------
        // v0.5.0 C-02 (SCALING.md rows 1, 2, 6): c.Rank is the effective mastery E. The v0.4 additive Bonus is kept
        // as the floor and the family curve multiplies it: signature x SignaturePct(s, E), support pools x
        // WardPct(s, E); signature caps gain TargetBonus(E) (the AoE preview reads the same Cap, K3 parity).
        protected static int Sig(ApexCast c, bool low) { var t = c.Technique; return ApexModes.Percent(t.ByStage(low ? t.Low : t.High, c.Stage) + c.Bonus(2, 6), QebScale.SignaturePct(c.Stage, c.Rank)); }
        protected static int Cap(ApexCast c) { return c.Technique.ByStage(c.Technique.Caps, c.Stage) + QebScale.TargetBonus(c.Rank) + (c.Organ.NextVerdictOutlet && c.Lineage.Key == "goblin" ? 1 : 0); }
        protected static int Pool(ApexCast c) { var t = c.Technique; return ApexModes.Percent(t.ByStage(t.Pool, c.Stage) + c.Bonus(3, 9), QebScale.WardPct(c.Stage, c.Rank)); }
        // Signature physical penetration: 3 + stage (v0.4) + PenBonus(E).
        protected static int SigPen(ApexCast c) { return 3 + c.Stage + QebScale.PenBonus(c.Rank); }
        protected static double Toward(Cell a, Cell b) { return a == b ? 0 : ApexGeo.Angle(a, b); }
        protected static string Key(GameObject o, string tag) { return tag + ":" + o.ID; }
        protected static void Band(ApexShape s, Cell origin, double angle, int length, int width, byte role, int skip = 1)
        {
            for (int w = 0; w < width; w++)
            {
                int offset = w - (width - 1) / 2;
                var start = offset == 0 ? origin : ApexGeo.Step(origin, angle + PI / 2, offset);
                if (start != null && !start.IsSolid()) ApexGeo.Ray(s, start, angle, length, role, offset == 0 ? skip : 0);
            }
        }
        // Resolve one packet per unique hostile in the shape, in shape order.
        protected ApexOutcome AreaStrike(ApexCast c, ApexShape s, int cap, Func<GameObject, int> bonus = null)
        {
            // v0.5.0: creatures the technique's policy admits (signatures Discriminating by default).
            var policy = c.Technique.Policy; var b = QebBudget.Beat();
            var targets = ApexCombat.Affected(c.Actor, s, cap, policy);
            if (targets.Count == 0) return ApexOutcome.Reject("no hostile creature stands in the shaped area.");
            var outcome = new ApexOutcome { Committed = true, Shape = s };
            foreach (var t in targets)
            {
                if (!ApexCombat.Alive(t)) continue;
                int amount = ApexCombat.Roll(Sig(c, true), Sig(c, false)) + (bonus == null ? 0 : bonus(t));
                int dealt = ApexCombat.Strike(c.Actor, t, DamageFor(c, s, t, c.Technique.Damage), amount, SigPen(c), c.Technique.Name, policy, ref b);
                outcome.Hit.Add(t);
                if (ApexCombat.Alive(t)) SignatureRider(c, t, s, dealt);
            }
            outcome.Message = c.Technique.Name + " engulfs " + targets.Count + (targets.Count == 1 ? " foe." : " foes.");
            return outcome;
        }
        public virtual string DamageFor(ApexCast c, ApexShape s, GameObject t, string fallback) { return fallback; }
        protected virtual void SignatureRider(ApexCast c, GameObject t, ApexShape s, int dealt) { }
        // Ward a set of party members once each. Returns the number actually warded.
        protected static int WardAll(ApexCast c, IEnumerable<GameObject> who, string family, int pool, int turns, int av = 0, int heat = 0, int cold = 0, int move = 0)
        {
            int n = 0; foreach (var a in who.Distinct()) if (ApexCombat.Ward(c.Actor, a, c.Technique.Name, family, pool, turns, av, heat, cold, move)) n++; return n;
        }
        protected static ApexOutcome Warded(ApexCast c, int n, ApexShape s = null)
        {
            if (n == 0) return ApexOutcome.Reject("no eligible creature can receive the ward (wards cannot stack or refresh).");
            return new ApexOutcome { Committed = true, Shape = s, Message = c.Technique.Name + " shelters " + n + (n == 1 ? " creature." : " creatures.") };
        }
        // Native step-by-step movement along a bounded clear path (shared with the
        // established safe-move rules). Any completed step commits the action.
        // The ground route of a travel support: the cells entered in order, ending on the target, or null when the
        // target is not a clear, open cell reachable within `range` steps. Pure (reads the world only): Travel moves
        // along it and PathPreview draws it, so the previewed path is the path taken (I-03). The move itself can
        // still stop early when a step is refused at the moment it is made.
        protected static List<Cell> Route(ApexCast c, Cell target, int range)
        {
            var actor = c.Actor; var start = c.Origin;
            if (target == null || start == null || target == start || target.ParentZone != c.Zone || !target.IsEmptyFor(actor) || !ApexGeo.Clear(start, target)) return null;
            var queue = new Queue<Cell>(); var prev = new Dictionary<Cell, Cell>(); var depth = new Dictionary<Cell, int>();
            queue.Enqueue(start); prev[start] = null; depth[start] = 0;
            while (queue.Count > 0 && !prev.ContainsKey(target))
            {
                var cur = queue.Dequeue(); if (depth[cur] >= range) continue;
                foreach (var n in cur.GetLocalAdjacentCells())
                    if (n.ParentZone == start.ParentZone && !prev.ContainsKey(n) && n.IsEmptyFor(actor) && !n.IsSolidFor(actor)) { prev[n] = cur; depth[n] = depth[cur] + 1; queue.Enqueue(n); }
            }
            if (!prev.ContainsKey(target)) return null;
            var steps = new List<Cell>(); for (var x = target; x != start; x = prev[x]) steps.Add(x); steps.Reverse();
            return steps;
        }
        // v0.5.0 (I-01/I-03): travel supports aim in the mod-owned picker, which draws the route (Second) and the
        // landing cell (Main) from Route. Escape cancels free, as with the native picker it replaces.
        protected ApexAim PathAim(ApexCast c, int range, string refusal)
        {
            var q = new QebAreaRequest { Actor = c.Actor, Label = c.Technique.Name + ": choose where to land", Range = Math.Max(1, range), Visible = true, Policy = QebPolicy.Protective, Terrain = 0, Cap = 1,
                Build = cur =>
                {
                    var r = Route(c, cur, range); if (r == null) return null;
                    var s = new ApexShape(c.Zone, r.Count + 1);
                    for (int i = 0; i < r.Count; i++) s.Add(r[i], i == r.Count - 1 ? ApexShape.Main : ApexShape.Second);
                    return s;
                },
                Check = cur => Route(c, cur, range) == null ? refusal : null };
            q.Roles(QebCellClass.Guaranteed, QebCellClass.Secondary, QebCellClass.Guaranteed, QebCellClass.Guaranteed, QebCellClass.Guaranteed);
            q.Notes("landing cell", "path", "", "", "");
            return ApexAim.At(QebAreaPicker.Pick(q));
        }
        protected static int Travel(ApexCast c, Cell target, int range, ApexShape trail = null)
        {
            var actor = c.Actor;
            var steps = Route(c, target, range);
            if (steps == null) return 0;
            int moved = 0;
            foreach (var step in steps)
            {
                if (!step.IsEmptyFor(actor)) break;
                var from = actor.CurrentCell;
                if (!actor.Move(from.GetDirectionFromCell(step), Forced: false, System: false, IgnoreGravity: false, NoStack: true, AllowDashing: false, DoConfirmations: true, EnergyCost: 0)) break;
                moved++; if (trail != null) trail.Add(from, ApexShape.Second);
                if (actor.CurrentCell != step) break;
            }
            return moved;
        }

        // ---------- per-lineage hooks ----------
        public abstract ApexOutcome Signature(ApexCast c, ApexAim aim);
        public abstract ApexOutcome Support(ApexCast c, ApexAim aim);
        public abstract void BuildField(ApexCast c, QebApexField f);
        public abstract void Beat(ApexCast c, QebApexField f);
        public abstract void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s);
        public virtual void UltimatePrelude(ApexCast c, GameObject t, QebApexWindup w) { }
        public virtual void UltimateRider(ApexCast c, GameObject t, QebApexWindup w) { }
        public virtual void UltimateAftermath(ApexCast c, QebApexWindup w) { }
        public virtual void OwnerMoved(ApexCast c, QebApexField f, Cell from, Cell to) { }
        public virtual void OwnerHit(ApexCast c, QebApexField f, GameObject attacker) { }

        // Domain-beat packet: one per creature per beat (BeatHit), under the Domain policy and beat budget;
        // QebWorld.Strike refuses quest-important targets for destructive packets.
        protected static int BeatStrike(ApexCast c, QebApexField f, GameObject t, string type, int bonus = 0)
        {
            if (!f.BeatHit.Add(t)) return 0;
            return ApexCombat.Strike(c.Actor, t, type, ApexCombat.Roll(f.Low, f.High) + bonus, 3 + f.Tier + QebScale.DomainPen(c.Rank), f.Name, f.Policy, ref f.Budget);
        }
        protected const int Main = 1 << ApexShape.Main, Second = 1 << ApexShape.Second, Node = 1 << ApexShape.Node, Cross = 1 << ApexShape.Cross, Ground = 1 << ApexShape.Body, Pattern = ApexShape.PatternRoles;
        // Beat targets on disc cells whose role is in mask (pattern roles by default; Body ground is the organ's
        // base pass): census order, visible from the centre unless Pierce, policy-admitted, ledger-claimed.
        protected static List<GameObject> BeatTargets(ApexCast c, QebApexField f, int mask = ApexShape.PatternRoles)
        {
            return QebDomain.Targets(c.Actor, f.Shape, f.Census, f.TargetCap, f.Policy, mask, f.Ledger, f.Source);
        }
        protected static IEnumerable<GameObject> PartyIn(ApexCast c, IEnumerable<Cell> cells, int cap = 3) { return ApexCombat.Allies(c.Actor, cells, cap); }
        // Party members on disc cells with a role in mask (census, allocation-free).
        protected static List<GameObject> Party(ApexCast c, QebApexField f, int mask, int cap = 3) { return QebDomain.Party(c.Actor, f.Shape, f.Census, cap, mask); }
        // Party members within dist of any listed cell (seats, footholds), census order.
        protected static List<GameObject> PartyNear(ApexCast c, QebApexField f, List<Cell> spots, int dist, int cap)
        {
            var list = QebDomain.Lease();
            for (int i = 0; i < f.Census.Count && list.Count < cap; i++)
            {
                var o = f.Census[i]; if (o == c.Actor || !ApexCombat.Alive(o) || !QebWorld.Ally(c.Actor, o)) continue;
                for (int k = 0; k < spots.Count; k++) if (ApexGeo.Dist(spots[k], o.CurrentCell) <= dist) { list.Add(o); break; }
            }
            return list;
        }
        // Domain shelters scale with the Domain family (DomainPct(E), SCALING.md row 3).
        protected static void ShelterOnce(ApexCast c, QebApexField f, int mask, string family, int pool, int turns, int cap = 3, int av = 0)
        {
            pool = ApexModes.Percent(pool, QebScale.DomainPct(c.Rank));
            var party = Party(c, f, mask, cap);
            for (int i = 0; i < party.Count; i++) { var a = party[i]; if (!a.IsFlying && f.First(QebDomain.KShelter, a)) ApexCombat.Ward(c.Actor, a, f.Name, family, pool, turns, av); }
        }
        protected static void ShelterOnce(ApexCast c, QebApexField f, List<GameObject> party, string family, int pool, int turns, int av = 0)
        {
            pool = ApexModes.Percent(pool, QebScale.DomainPct(c.Rank));
            for (int i = 0; i < party.Count; i++) { var a = party[i]; if (!a.IsFlying && f.First(QebDomain.KShelter, a)) ApexCombat.Ward(c.Actor, a, f.Name, family, pool, turns, av); }
        }
    }

    // ===================== Slime: Primordial Confluence =====================
    sealed class SlimeLaw : ApexLaw
    {
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Acid line that forks at its end; a reaction chain links up to three nearby foes. One packet per foe; 4/6/8/8/10 targets.";
                case "p": return "Thermal (acid/heat/cold) ward on yourself or an adjacent ally; inside a Reagent Sea pool it is stronger and feeds one charge.";
                case "d": return "Reagent Sea: 2/3/4 connected gel pools. Hostile hits on you while connected convert to charges; each beat a charge splashes acid across occupied pools. Allies on pools gain one thermal shelter.";
                default: return "Tide of Tenfold Dissolution: two acid fronts (solo) or branches from every pool (Domain); 52-70 acid and two-turn armor erosion. Consumes the Reagent Sea.";
            }
        }
        public override ApexShape SignatureShape(ApexCast c, Cell o, Cell target)
        {
            var s = new ApexShape(c.Zone, 48); double a = Toward(o, target);
            ApexGeo.Ray(s, o, a, 4, ApexShape.Main);
            var end = s.Cells.Count > 0 ? s.Cells[s.Cells.Count - 1] : o;
            int fork = (c.Stage >= 3 ? 3 : 2) + (c.Field != null && c.Field.Pattern(target) ? 1 : 0);
            ApexGeo.Ray(s, end, a + 0.6, fork, ApexShape.Second, 1); ApexGeo.Ray(s, end, a - 0.6, fork, ApexShape.Second, 1);
            // Reaction chain: cast-time snapshot, never recursive.
            int links = c.Stage >= 2 ? 3 : 2;
            foreach (var h in ApexCombat.Affected(c.Actor, s, 4, c.Technique.Policy))
                foreach (var n in h.CurrentCell.GetLocalAdjacentCells(2, false))
                    if (!s.Contains(n) && QebDomain.CreatureAt(c.Actor, n, c.Technique.Policy) != null) { if (links-- > 0) s.Add(n, ApexShape.Cross); break; }
            return s;
        }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("acid line", "fork", "node", "reaction link", "ground"); }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            return AreaStrike(c, SignatureShape(c, c.Origin, aim.Cell), Cap(c));
        }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            var who = QebDomain.AllyAt(c.Actor, aim.Cell);
            if (who == null) return ApexOutcome.Reject("no ally there.");
            var f = c.Field; bool pool = f != null && f.Shape.Is(who.CurrentCell, Main);   // a gel pool, not bare ground
            int n = ApexCombat.Ward(c.Actor, who, c.Technique.Name, "Thermal", Pool(c) + (pool ? 4 : 0), 6) ? 1 : 0;
            if (n > 0 && pool && f.First(QebDomain.KMantle)) f.Charges = Math.Min(f.MaxCharges, f.Charges + 1);
            return Warded(c, n);
        }
        public override string EnhancedSummary() { return "six pools (two flank pools added), every outer pool linked to its neighbours by reagent fronts that also splash, up to 8 charges, three opening charges."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int pools = f.Tier - 1 + (f.Enhanced ? 2 : 0); var a = f.Anchor; f.Nodes.Add(a);
            ApexGeo.Disk(f.Shape, a, 2, ApexShape.Main);
            for (int i = 1; i < pools; i++)
            {
                double ang = f.Facing + PI + (i == 1 ? 0.9 : i == 2 ? -0.9 : i == 4 ? PI / 2 : i == 5 ? -PI / 2 : 0);
                var p = ApexGeo.Step(a, ang, f.Span(i == 3 ? 7 : 5)); if (p == null || p.IsSolid() || !ApexGeo.Clear(a, p)) continue;
                ApexGeo.Segment(f.Shape, a, p, ApexShape.Second); ApexGeo.Disk(f.Shape, p, f.Tier >= 5 ? 2 : 1, ApexShape.Main); f.Nodes.Add(p);
            }
            if (f.Enhanced)
            {
                // Interconnected fronts: each outer pool links to the outer pool nearest to it.
                for (int i = 1; i < f.Nodes.Count; i++)
                {
                    var p = f.Nodes[i]; Cell q = null; int d0 = int.MaxValue;
                    for (int j = 1; j < f.Nodes.Count; j++) { var x = f.Nodes[j]; int d = ApexGeo.Dist(p, x); if (x != p && d < d0 && ApexGeo.Clear(p, x)) { d0 = d; q = x; } }
                    if (q != null) ApexGeo.Segment(f.Shape, p, q, ApexShape.Second);
                }
            }
            f.MaxCharges = Math.Min(f.Enhanced ? 8 : 6, f.Tier - 1 + (c.Rank >= 3 ? 1 : 0) + (c.Rank >= 4 ? 1 : 0) + (f.Enhanced ? 2 : 0));
            f.Charges = f.Enhanced ? 3 : 2; // documented charge-less fallback: prebudgeted relay pulses
        }
        public override void OwnerHit(ApexCast c, QebApexField f, GameObject attacker)
        {
            if (f.Pattern(c.Actor.CurrentCell) && f.Charges < f.MaxCharges) { f.Charges++; ApexCombat.Note(c.Actor, "The Reagent Sea dissolves the blow into a charge (" + f.Charges + "/" + f.MaxCharges + ")."); }
        }
        public override void Beat(ApexCast c, QebApexField f)
        {
            ShelterOnce(c, f, Pattern, "Thermal", 6 + 2 * f.Tier, 3);   // allies on the pools and fronts
            if (f.Charges <= 0) return;
            var targets = BeatTargets(c, f, f.Enhanced ? Main | Second | Cross : Main);
            if (targets.Count == 0) return;
            f.Charges--;
            for (int i = 0; i < targets.Count; i++) BeatStrike(c, f, targets[i], "Acid");
            ApexCombat.Note(c.Actor, "A reagent splash runs through the occupied pools (" + f.Charges + " charges left).");
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { double a = Toward(c.Origin, target); Band(s, c.Origin, a + 0.25, 8, 3, ApexShape.Main); Band(s, c.Origin, a - 0.25, 8, 3, ApexShape.Main); return; }
            foreach (var p in f.Nodes) { ApexGeo.Disk(s, p, 2, ApexShape.Second); Band(s, p, Toward(p, target), 8, 1 + Math.Min(2, f.Charges / 2), ApexShape.Main, 0); }
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w) { ApexCombat.Hinder(c.Actor, t, "Dissolved armor", 2, av: -3); }
    }

    // ===================== Goblin: Profane Edict =====================
    sealed class GoblinLaw : ApexLaw
    {
        static readonly string[] Families = { "Mental", "Elemental", "Physical", "Mental" };
        protected override PickTarget.PickStyle SignatureStyle { get { return PickTarget.PickStyle.Line; } }
        protected override int SignatureRadius(ApexCast c) { return 1; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Verdict chain: strike a visible foe, then link to the nearest foes within 3 (or any foe exposed by your Court). Each link rolls native mental penetration; 4/6/7/8/10 links.";
                case "p": return "Seal of the Broken Gate: declare Physical, Elemental or Mental; you and up to two allies within 2 gain a large ward against that family. Your next Verdict gains one link.";
                case "d": return "Court of Broken Seals: 2/3/4 declared lanes. Foes on a lane are sealed once (armor, resistance or mental armor against its family) and take a punitive mental pulse; allies gain one barrier. Seals expose foes to Verdict and Sentence.";
                default: return "Sentence of Falling Script: three lanes (solo) or the whole court (Domain); 44-64 mental and a separately resisted disorientation; exposed foes are also script-sealed.";
            }
        }
        public override string SignatureRefusal(ApexCast c, Cell target)
        {
            return target == null || target.ParentZone != c.Zone || QebDomain.CreatureAt(c.Actor, target, c.Technique.Policy) == null || ApexGeo.Dist(c.Origin, target) > 6 || !ApexGeo.Clear(c.Origin, target)
                ? "choose a visible hostile creature within 6." : null;
        }
        // Each link rolls native mental penetration (DL-04): the strike depends on a roll, so links read Secondary risk.
        protected override void SignatureRoles(QebAreaRequest q)
        {
            q.Roles(QebCellClass.Secondary, QebCellClass.Secondary, QebCellClass.Secondary, QebCellClass.Secondary, QebCellClass.Secondary)
             .Notes("first verdict (mental penetration roll)", "chain link (mental penetration roll)", "node", "link", "ground");
        }
        public override ApexShape SignatureShape(ApexCast c, Cell from, Cell target)
        {
            if (SignatureRefusal(c, target) != null) return null;
            return Chain(c, QebDomain.CreatureAt(c.Actor, target, c.Technique.Policy), Cap(c), new List<GameObject>());
        }
        // The verdict chain from the first creature: nearest admitted creature within 3 (or exposed by the Court) per link.
        ApexShape Chain(ApexCast c, GameObject first, int cap, List<GameObject> chain)
        {
            chain.Add(first); var s = new ApexShape(c.Zone, 16); s.Add(first.CurrentCell, ApexShape.Main);
            var f = c.Field; var last = first;
            while (chain.Count < cap)
            {
                GameObject next = null; int best = 99;
                foreach (var cell in last.CurrentCell.GetLocalAdjacentCells(f != null ? 6 : 3, false))
                    foreach (var o in cell.Objects)
                    {
                        if (o == c.Actor || !ApexCombat.Creature(o) || chain.Contains(o) || !QebWorld.Affects(c.Actor, o, c.Technique.Policy)) continue;
                        int d = ApexGeo.Dist(last.CurrentCell, cell);
                        bool exposed = f != null && f.MarkOf(o) > 0;
                        if ((d <= 3 || exposed) && ApexGeo.Clear(last.CurrentCell, cell) && d < best) { best = d; next = o; }
                    }
                if (next == null) break;
                chain.Add(next); s.Add(next.CurrentCell, ApexShape.Second); last = next;
            }
            return s;
        }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            var refusal = SignatureRefusal(c, aim.Cell); if (refusal != null) return ApexOutcome.Reject(refusal);
            var first = QebDomain.CreatureAt(c.Actor, aim.Cell, c.Technique.Policy);
            int cap = Cap(c); c.Organ.NextVerdictOutlet = false;
            var chain = new List<GameObject>(); var s = Chain(c, first, cap, chain);   // the same builder the AoE preview draws (K3)
            var outcome = new ApexOutcome { Committed = true, Shape = s, Message = "The verdict links " + chain.Count + " foes." }; var vb = QebBudget.Beat();
            foreach (var t in chain)
            {
                if (!ApexCombat.Alive(t)) continue;
                int dealt = ApexCombat.Strike(c.Actor, t, "Mental", ApexCombat.Roll(Sig(c, true), Sig(c, false)), 0, c.Technique.Name, c.Technique.Policy, ref vb);
                outcome.Hit.Add(t);
                if (dealt > 0 && ApexCombat.Alive(t)) ApexCombat.Hinder(c.Actor, t, "Edict-bound", 2, dv: -2);
            }
            return outcome;
        }
        protected override ApexAim AimSupport(ApexCast c)
        {
            int choice = Popup.ShowOptionList(Title: c.Technique.Name, Options: new[] { "Physical", "Elemental", "Mental" }, AllowEscape: true, Intro: "Declare the attack family your seal refuses.");
            return choice < 0 ? null : new ApexAim { Cell = c.Origin, Mode = choice, Family = new[] { "Physical", "Elemental", "Mental" }[choice] };
        }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            string family = aim.Family ?? "Physical";
            var who = new List<GameObject> { c.Actor }; who.AddRange(PartyIn(c, c.Origin.GetLocalAdjacentCells(2, false), 2));
            int n = WardAll(c, who, family, Pool(c), 4);
            if (n > 0) c.Organ.NextVerdictOutlet = true;
            return Warded(c, n);
        }
        public override string EnhancedSummary() { return "four lanes of length 8 and width 2; seals bite harder (physical AV -4, mental MA -4, elemental AV/MA -2) and last 3 turns; exposed foes take two marks; allied barriers 14."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int lanes = f.Tier - 1, length = f.Span(f.Enhanced ? 8 : f.Tier + 1), width = f.Enhanced ? 2 : 1;
            double[] angles = { f.Facing + PI / 2, f.Facing - PI / 2, f.Facing + PI, f.Facing };
            for (int i = 0; i < lanes; i++) { Band(f.Shape, f.Anchor, angles[i], length, width, ApexShape.Main, 0); f.Lanes.Add(angles[i]); f.LaneFamilies.Add(Families[i]); }
            if (f.Tier >= 5) f.Shape.Add(f.Anchor, ApexShape.Cross);
        }
        string LaneFamily(QebApexField f, Cell cell)
        {
            for (int i = 0; i < f.Lanes.Count; i++)
            {
                double a = Math.Atan2(cell.Y - f.Anchor.Y, cell.X - f.Anchor.X);
                double d = Math.Abs(Math.IEEERemainder(a - f.Lanes[i], 2 * PI));
                if (d < 0.5) return f.LaneFamilies[i];
            }
            return "Mental";
        }
        public override void Beat(ApexCast c, QebApexField f)
        {
            var targets = BeatTargets(c, f);
            for (int k = 0; k < targets.Count; k++)
            {
                var t = targets[k];
                if (!f.First(QebDomain.KSeal, t)) continue;
                string family = LaneFamily(f, t.CurrentCell); int turns = f.Enhanced ? 3 : 2, s = f.Enhanced ? 1 : 0;
                if (family == "Elemental") ApexCombat.Hinder(c.Actor, t, "Sealed (elemental)", turns, av: -1 - s, ma: -1 - s);
                else if (family == "Physical") ApexCombat.Hinder(c.Actor, t, "Sealed (physical)", turns, av: -3 - s);
                else ApexCombat.Hinder(c.Actor, t, "Sealed (mental)", turns, ma: -3 - s);
                f.Mark(t, f.Enhanced ? 2 : 1, 3);
                BeatStrike(c, f, t, "Mental");
                if (f.Shape.Role(t.CurrentCell) == ApexShape.Cross && ApexCombat.Alive(t)) ApexCombat.Hinder(c.Actor, t, "Edict-exposed", 1, dv: -2);
            }
            var party = Party(c, f, ApexShape.AnyRole, 3);
            for (int k = 0; k < party.Count; k++) { var a = party[k]; if (f.First(QebDomain.KBarrier, a)) ApexCombat.Ward(c.Actor, a, f.Name, LaneFamily(f, a.CurrentCell), f.Enhanced ? 14 : 10, 3); }
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { double a = Toward(c.Origin, target); foreach (var d in new[] { -0.5, 0, 0.5 }) Band(s, c.Origin, a + d, 6, 1, ApexShape.Main); return; }
            foreach (var a in f.Lanes) Band(s, f.Anchor, a, 8, 2, ApexShape.Main, 0);
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w)
        {
            if (QebMental.Penetrates(c.Actor, t, c.Stage, c.Rank)) ApexCombat.Hinder(c.Actor, t, "Disoriented", 1, dv: -3);
            if (w.Consumed != null && w.Consumed.MarkOf(t) > 0) ApexCombat.Hinder(c.Actor, t, "Script-sealed", 2, ma: -4);
        }
    }

    // ===================== Kobold: Wyrmforge Body =====================
    sealed class KoboldLaw : ApexLaw
    {
        protected override int SignatureRadius(ApexCast c) { return 60; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Crucible Charge: drive up to 2 clear cells toward the chosen point, then sweep a 60-degree cone from the final legal position. A forge Temper adds penetration and a stronger follow-through.";
                case "p": return "Aegis of Dragon Scale: heavy armor and ward for three turns with a cold liability; from transformation 4 one adjacent ally gains a lesser shield. Inside the Court it banks one Temper.";
                case "d": return "Court of Nine Embers: alternating hot and cool rays from a forge point. Hot rays scorch foes each beat; walking from a cool ray onto a hot ray tempers you (2/3/3 stacks). Allies shelter in the retreat pocket.";
                default: return "Grand Temper of the Wyrm: one major wedge (solo) or two staggered wedges widened by remaining Temper (Domain); 50-70 physical and a capped shove on a failed strength contest.";
            }
        }
        int ChargeLength(ApexCast c) { return c.Stage >= 4 ? 4 : 3; }
        // The legal charge destination (pure): up to 2 clear cells toward the target when it lies beyond the cone.
        Cell ChargeDest(ApexCast c, Cell target, double a)
        {
            var dest = c.Origin;
            if (ApexGeo.Dist(c.Origin, target) <= ChargeLength(c)) return dest;
            for (int i = 1; i <= 2; i++) { var n = ApexGeo.Step(c.Origin, a, i); if (n == null || !n.IsEmptyFor(c.Actor) || n.IsSolidFor(c.Actor)) break; dest = n; }
            return dest;
        }
        protected override Cell SignatureFrom(ApexCast c, Cell target) { return target == null ? c.Origin : ChargeDest(c, target, Toward(c.Origin, target)); }
        protected override string SignatureTiming(ApexCast c) { return "beyond " + ChargeLength(c) + " you charge up to 2 cells first; the cone is drawn from the landing cell"; }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("crucible cone", "secondary", "node", "link", "ground"); }
        // The cone from the cast cell (the caster's tile after the charge); the direction is fixed at aim time.
        public override ApexShape SignatureShape(ApexCast c, Cell from, Cell target) { return Cone(c, from, target, Toward(c.Origin, target)); }
        ApexShape Cone(ApexCast c, Cell from, Cell target, double a)
        {
            var s = new ApexShape(c.Zone, 40);
            ApexGeo.Cone(s, from, target == from ? ApexGeo.Step(from, a, 1) : target, ChargeLength(c), 60, ApexShape.Main);
            return s;
        }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            double a = Toward(c.Origin, aim.Cell);
            var trail = new ApexShape(c.Zone, 4); int moved = 0;
            var dest = ChargeDest(c, aim.Cell, a);
            if (dest != c.Origin) moved = Travel(c, dest, 2, trail);
            var s = Cone(c, c.Origin, aim.Cell, a);   // the same builder the AoE preview draws (K3), from the post-charge tile
            bool temper = c.Field != null && c.Field.Temper > 0;
            var outcome = AreaStrike(c, s, Cap(c), t => temper ? Sig(c, true) / 4 : 0);
            if (!outcome.Committed && moved > 0) outcome = new ApexOutcome { Committed = true, Shape = s, Message = "You charge, but the cone finds no foe." };
            if (outcome.Committed && temper) { c.Field.Temper--; ApexCombat.Note(c.Actor, "A Temper burns into the follow-through (" + c.Field.Temper + " left)."); }
            foreach (var cell in trail.Cells) outcome.Fx.Add(cell);
            return outcome;
        }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            int p = Pool(c);
            int n = ApexCombat.Ward(c.Actor, c.Actor, c.Technique.Name, "All", 2 * p, 3, av: p, cold: -15) ? 1 : 0;
            if (n > 0 && c.Stage >= 4)
            {
                var ally = PartyIn(c, c.Origin.GetLocalAdjacentCells(), 2).FirstOrDefault(x => x != c.Actor);
                if (ally != null && ApexCombat.Ward(c.Actor, ally, c.Technique.Name, "All", p, 3, av: p / 2)) n++;
            }
            if (n > 0 && c.Field != null && c.Field.First(QebDomain.KAegis)) c.Field.Temper = Math.Min(c.Field.TemperCap, c.Field.Temper + 1);
            return Warded(c, n);
        }
        public override string EnhancedSummary() { return "forge lanes of length 9 and width 2; Temper holds up to 4 and each stack adds +1 heat per beat; the first Temper of the court tempers your armor (AV +3, 12-point ward, 3 turns)."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int rays = f.Tier - 1, len = f.Span(f.Enhanced ? 9 : f.Tier == 3 ? 4 : 6), width = f.Enhanced ? 2 : 1; double away = f.Facing + PI;
            for (int i = 0; i < rays; i++)
            {
                double ang = away + (i - (rays - 1) / 2.0) * (rays == 2 ? PI / 2 : 0.7);
                Band(f.Shape, f.Anchor, ang, len, width, i % 2 == 0 ? ApexShape.Main : ApexShape.Second, 1); f.Lanes.Add(ang);
            }
            if (f.Tier >= 5) ApexGeo.Disk(f.Shape, f.Anchor, 1, ApexShape.Node); else f.Shape.Add(f.Anchor, ApexShape.Node);
            // v0.5.0: the v0.4 Safe retreat pocket is a Node pocket of the forge (not a refuge; foes there take base ground).
            foreach (var p in f.Anchor.GetLocalAdjacentCells()) if (Math.Abs(Math.IEEERemainder(Toward(f.Anchor, p) - f.Facing, 2 * PI)) < 0.8) f.Shape.Add(p, ApexShape.Node);
            f.TemperCap = f.Enhanced ? 4 : f.Tier == 3 ? 2 : 3;
        }
        public override void OwnerMoved(ApexCast c, QebApexField f, Cell from, Cell to)
        {
            if (from == null || to == null || from == to) return;
            if (f.Shape.Role(from) == ApexShape.Second && f.Shape.Role(to) == ApexShape.Main && f.Temper < f.TemperCap)
            {
                f.Temper++; ApexCombat.Note(c.Actor, "Cool to hot: the forge tempers you (" + f.Temper + "/" + f.TemperCap + ").");
                if (f.Enhanced && f.First(QebDomain.KTemperArmor)) ApexCombat.Ward(c.Actor, c.Actor, "Forge-tempered scales", "All", 12, 3, av: 3);
            }
        }
        public override void Beat(ApexCast c, QebApexField f)
        {
            var targets = BeatTargets(c, f, Main);
            for (int i = 0; i < targets.Count; i++) BeatStrike(c, f, targets[i], "Heat", f.Enhanced ? f.Temper : 0);
            ShelterOnce(c, f, Node, "All", 8 + 2 * f.Tier, 2);   // allies at the forge pocket
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { ApexGeo.Cone(s, c.Origin, target, 5, 70, ApexShape.Main); return; }
            int widen = Math.Min(3, f.Temper);
            ApexGeo.Cone(s, c.Origin, target, 6 + widen, 90, ApexShape.Main);
            // The second wedge is staggered from the Domain anchor; when the caster still stands on the
            // anchor (player-origin Domains) it is struck from a flank point two cells to the side.
            var apex2 = f.Anchor != c.Origin ? f.Anchor : (ApexGeo.Step(f.Anchor, ApexGeo.Angle(target, f.Anchor) + Math.PI / 2, 2) ?? ApexGeo.Step(f.Anchor, ApexGeo.Angle(target, f.Anchor) - Math.PI / 2, 2) ?? f.Anchor);
            if (apex2.IsSolid()) apex2 = f.Anchor;
            ApexGeo.Cone(s, apex2, target == apex2 ? c.Origin : target, 5 + widen, 70, ApexShape.Second);
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w)
        {
            if (t.Stat("Strength") < c.Actor.Stat("Strength") + 4 - XRL.Rules.Stat.Random(0, 6)) ApexCombat.Shove(c.Actor, t, ApexCombat.Toward(c.Origin, t.CurrentCell), 900);
        }
    }

    // ===================== Skeleton: Netherbone Regency =====================
    sealed class SkeletonLaw : ApexLaw
    {
        protected override int SignatureRadius(ApexCast c) { return 40; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Bone Procession: a physical rib fan from you and a mental fan from a second seat converge; a foe in both takes one mental packet. Cast beside an Ossuary seat to add a third fan.";
                case "p": return "Sepulchral Escort: up to two allies within 3 (or yourself) share a three-turn barrier pool.";
                case "d": return "Ossuary of Returning Voices: 2/3/4 witness seats with rays. Each beat a witnessed foe gains pressure; when two seats witness a foe at full pressure it suffers a major mental probe once. Allies beside a seat draw a guard.";
                default: return "Verdict of Empty Thrones: two heavy fans (solo) or fans from every seat (Domain); 46-68 mental, a daze on cross-judged foes and a barrier on up to three nearby allies.";
            }
        }
        Cell SecondLocus(ApexCast c, Cell target, out bool seat)
        {
            seat = false; var f = c.Field;
            if (f != null && f.Nodes.Count > 0)
            {
                var near = f.Nodes.OrderBy(n => ApexGeo.Dist(n, c.Origin)).First();
                if (ApexGeo.Clear(near, target)) { seat = ApexGeo.Dist(near, c.Origin) <= 1; return near; }
            }
            var side = ApexGeo.Step(c.Origin, Toward(c.Origin, target) + PI / 2, 2);
            return side != null && !side.IsSolid() && ApexGeo.Clear(c.Origin, side) ? side : c.Origin;
        }
        public override ApexShape SignatureShape(ApexCast c, Cell from, Cell target)
        {
            var s = new ApexShape(c.Zone, 48); bool seat;
            ApexGeo.Cone(s, from, target, 4, 40, ApexShape.Main);
            var second = SecondLocus(c, target, out seat);
            if (second != target) ApexGeo.Cone(s, second, target, 5, 30, ApexShape.Second);
            if (seat && c.Field.Nodes.Count > 1) { var third = c.Field.Nodes.First(n => n != second); if (third != target) ApexGeo.Cone(s, third, target, 5, 30, ApexShape.Second); }
            return s;
        }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("bone cone (physical)", "echo cone (mental)", "node", "link", "ground"); }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            return AreaStrike(c, SignatureShape(c, c.Origin, aim.Cell), Cap(c));
        }
        public override string DamageFor(ApexCast c, ApexShape s, GameObject t, string fallback)
        {
            if (c.Technique.Slot != "s") return fallback;
            return s.Role(t.CurrentCell) == ApexShape.Main ? "Physical" : "Mental";
        }
        protected override ApexAim AimSupport(ApexCast c) { return ApexAim.At(c.Origin); }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            var allies = PartyIn(c, c.Origin.GetLocalAdjacentCells(3, false), 3).Where(a => a != c.Actor).Take(2).ToList();
            int pool = Pool(c);
            if (allies.Count == 0) return Warded(c, ApexCombat.Ward(c.Actor, c.Actor, c.Technique.Name, "All", pool / 2, 3) ? 1 : 0);
            return Warded(c, WardAll(c, allies, "All", pool / allies.Count, 3));
        }
        public override string EnhancedSummary() { return "five witness seats at distance 4 whose width-2 rays (11 cells from each seat) cross the court and run well past you; judgment needs only two witnessed beats; one more seat-guard."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int seats = f.Tier - 1 + (f.Enhanced ? 1 : 0), ray = f.Tier + (f.Enhanced ? 1 : 0), dist = f.Enhanced ? 4 : 3, rayLen = f.Span(ray + (f.Enhanced ? 5 : 2));
            for (int i = 0; i < seats; i++)
            {
                double ang = f.Facing + PI / 2 + i * (2 * PI / seats);
                // Player-origin adaptation: a seat blocked by walls or the zone edge is drawn inward
                // to the farthest open, visible cell (minimum 2); open-ground seats are unchanged.
                Cell seat = null;
                for (int d = dist; d >= 2 && seat == null; d--)
                {
                    var s0 = ApexGeo.Step(f.Anchor, ang, d);
                    if (s0 != null && s0 != f.Anchor && !s0.IsSolid() && ApexGeo.Clear(f.Anchor, s0)) seat = s0;
                }
                if (seat == null) continue;
                f.Nodes.Add(seat); f.Shape.Add(seat, ApexShape.Node);
                // Witness rays converge through the anchor so the court's heart is cross-judged.
                Band(f.Shape, seat, ang + PI, rayLen, f.Tier >= 4 ? 2 : 1, ApexShape.Main);
                f.Lanes.Add(ang + PI);
            }
        }
        int Witnesses(QebApexField f, Cell cell)
        {
            int n = 0;
            for (int i = 0; i < f.Nodes.Count; i++)
            {
                var seat = f.Nodes[i];
                if (ApexGeo.Dist(seat, cell) <= 2 && ApexGeo.Clear(seat, cell)) { n++; continue; }
                if (i < f.Lanes.Count && f.Shape.Contains(cell) && Math.Abs(Math.IEEERemainder(Toward(seat, cell) - f.Lanes[i], 2 * PI)) < 0.55 && ApexGeo.Dist(seat, cell) <= f.Tier + 2 + (f.Enhanced ? 4 : 0)) n++;
            }
            return n;
        }
        public override void Beat(ApexCast c, QebApexField f)
        {
            int cap = f.Tier == 3 || f.Enhanced ? 2 : 3;
            var targets = BeatTargets(c, f);
            for (int k = 0; k < targets.Count; k++)
            {
                var t = targets[k];
                int w = Witnesses(f, t.CurrentCell); if (w == 0) continue;
                int m = f.Mark(t, 1, cap);
                ApexCombat.Hinder(c.Actor, t, "Witnessed", 2, ma: -2, dv: -1);   // converging soul pressure (finite, nonstacking)
                if (m >= cap && w >= 2 && f.First(QebDomain.KProbe, t)) { BeatStrike(c, f, t, "Mental"); ApexCombat.Note(c.Actor, "Two thrones judge " + t.t() + "."); }
            }
            int guard = f.Tier - 1 + (f.Enhanced ? 1 : 0);
            var party = PartyNear(c, f, f.Nodes, 1, 3);
            for (int k = 0; k < party.Count; k++) { var a = party[k]; if (guard > 0 && f.First(QebDomain.KSeatGuard, a) && ApexCombat.Ward(c.Actor, a, f.Name, "All", 10 + 2 * f.Tier, 3)) guard--; }
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { double a = Toward(c.Origin, target); foreach (var d in new[] { -0.35, 0.35 }) ApexGeo.Cone(s, c.Origin, ApexGeo.Step(c.Origin, a + d, 6) ?? target, 6, 40, ApexShape.Main); return; }
            foreach (var seat in f.Nodes) if (seat != target) ApexGeo.Cone(s, seat, target, 7, 45, ApexShape.Main);
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w)
        {
            if (w.Consumed != null && w.Consumed.MarkOf(t) >= 2 && QebMental.Penetrates(c.Actor, t, c.Stage, c.Rank)) ApexCombat.Hinder(c.Actor, t, "Dazed by the thrones", 1, dv: -4, ma: -2);
        }
        public override void UltimateAftermath(ApexCast c, QebApexWindup w)
        {
            int n = 0;
            foreach (var a in PartyIn(c, c.Origin.GetLocalAdjacentCells(3, false), 4).Where(a => a != c.Actor))
                if (n < 3 && ApexCombat.Ward(c.Actor, a, w.Label, "All", 12, 3)) n++;
        }
    }

    // ===================== Snake: Floodwyrm Apotheosis (vertical slice) =====================
    sealed class SnakeLaw : ApexLaw
    {
        protected override int SignatureRadius(ApexCast c) { return 100; }
        protected override int SignatureRange(ApexCast c) { return c.Stage >= 3 ? 4 : 3; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Flood Fang Wave: a 100-degree flood fan (3 cells, 4 from transformation 3). Each foe takes one physical packet and one resisted step away, or a short pressure slow if it cannot move. With the coil active the outer chord near the target joins the wave.";
                case "p": return "Wyrmwake Crossing: a native ground path of 4/5/6 cells, then a pressure-shedding ward. Starting or ending on the coil adds two cells and wakes allies standing in its gaps.";
                case "d": return "Coil Around the River Gate: a horseshoe (radius 3), nested coils (4) or two rings with two exits (5). Gaps stay safe. Foes touching or crossing the coil gain burden; two burden slows them, then grants recovery. Every second beat the rails sweep inward.";
                default: return "Heaven Draws the Coil: one great open arc (solo, 9 foes) or the whole coil drawn inward (Domain, 14 foes); 50-70 physical and one inward displacement, or a heavy slow if blocked.";
            }
        }
        public override ApexShape SignatureShape(ApexCast c, Cell from, Cell target)
        {
            int len = c.Stage >= 3 ? 4 : 3; var s = new ApexShape(c.Zone, 60);
            ApexGeo.Cone(s, from, target == from ? ApexGeo.Step(from, 0, 1) : target, len, 100, ApexShape.Main);
            var f = c.Field;
            if (f != null) foreach (var cell in f.Shape.WithRole(ApexShape.Main).Where(x => ApexGeo.Dist(x, target) <= 3).ToList()) s.Add(cell, ApexShape.Second);
            return s;
        }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("flood cone (shove or slow)", "Domain current", "node", "link", "ground"); }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            return AreaStrike(c, SignatureShape(c, c.Origin, aim.Cell), Cap(c));
        }
        protected override void SignatureRider(ApexCast c, GameObject t, ApexShape s, int dealt)
        {
            if (!ApexCombat.Shove(c.Actor, t, ApexCombat.Toward(c.Origin, t.CurrentCell), 500 + 100 * c.Stage))
                ApexCombat.Hinder(c.Actor, t, "Flood pressure", 1, move: 30);
        }
        protected override ApexAim AimSupport(ApexCast c) { return PathAim(c, Range(c), "no clear ground path to that point."); }
        int Range(ApexCast c) { return Math.Min(6, 2 + c.Stage) + (c.Field != null && c.Field.Pattern(c.Origin) ? 2 : 0); }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            var f = c.Field; var trail = new ApexShape(c.Zone, 10);
            int moved = Travel(c, aim.Cell, Range(c), trail);
            if (moved == 0) return ApexOutcome.Reject("no clear ground path to that point.");
            ApexCombat.Ward(c.Actor, c.Actor, c.Technique.Name, "All", Pool(c), 2);
            if (f != null && (f.Pattern(c.Origin) || trail.Cells.Any(f.Pattern)))
            {
                // v0.5.0: allies in the coil's gaps (its Body ground; v0.4 Safe gaps) wake.
                QebDomain.Census(f.Shape, 0, f.Census); var party = Party(c, f, Ground, 3);
                for (int i = 0; i < party.Count; i++) { var a = party[i]; if (f.First(QebDomain.KWake, a)) ApexCombat.Ward(c.Actor, a, "Floodwyrm wake", "All", 8 + 2 * f.Tier, 2); }
            }
            var o = new ApexOutcome { Committed = true, Shape = trail, Message = "You cross " + moved + " cells under a shedding wake." };
            return o;
        }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            double open = f.Facing; // the gap (Body ground since v0.5.0; v0.4 Safe) always faces the caster
            if (f.Tier == 3)
            {
                ApexGeo.ArcGap(f.Shape, f.Anchor, 3, 0, 2 * PI, ApexShape.Main, open, 0.45);
                ApexGeo.Arc(f.Shape, f.Anchor, 1, 0, 2 * PI, ApexShape.Second);
            }
            else if (f.Tier == 4)
            {
                ApexGeo.ArcGap(f.Shape, f.Anchor, 4, 0, 2 * PI, ApexShape.Main, open, 0.4);
                ApexGeo.ArcGap(f.Shape, f.Anchor, 2, 0, 2 * PI, ApexShape.Main, open + PI, 0.55);
                // v0.4 drew a Safe bypass arc between the coils here; it is plain Body ground now.
            }
            else if (!f.Enhanced)
            {
                ApexGeo.Arc(f.Shape, f.Anchor, 5, 0, 2 * PI, ApexShape.Main, a => Math.Abs(Math.IEEERemainder(a - open, 2 * PI)) < 0.32 || Math.Abs(Math.IEEERemainder(a - open - PI, 2 * PI)) < 0.32);
                ApexGeo.Arc(f.Shape, f.Anchor, 3, 0, 2 * PI, ApexShape.Main, a => Math.Abs(Math.IEEERemainder(a - open - PI / 2, 2 * PI)) < 0.5);
                ApexGeo.Arc(f.Shape, f.Anchor, 1, 0, 2 * PI, ApexShape.Second);
            }
            else
            {
                // Enhanced: three spiritual coils (radius 7, 5, 3) with staggered exits and an inner rail.
                ApexGeo.Arc(f.Shape, f.Anchor, 7, 0, 2 * PI, ApexShape.Main, a => Math.Abs(Math.IEEERemainder(a - open, 2 * PI)) < 0.25 || Math.Abs(Math.IEEERemainder(a - open - PI, 2 * PI)) < 0.25);
                ApexGeo.Arc(f.Shape, f.Anchor, 5, 0, 2 * PI, ApexShape.Main, a => Math.Abs(Math.IEEERemainder(a - open - PI / 2, 2 * PI)) < 0.35);
                ApexGeo.Arc(f.Shape, f.Anchor, 3, 0, 2 * PI, ApexShape.Main, a => Math.Abs(Math.IEEERemainder(a - open + PI / 2, 2 * PI)) < 0.45);
                ApexGeo.Arc(f.Shape, f.Anchor, 1, 0, 2 * PI, ApexShape.Second);
            }
            f.Nodes.Add(f.Anchor);
        }
        public override string EnhancedSummary() { return "three coils (radius 7, 5, 3) with staggered exits; the rails sweep every beat instead of every second beat; burden binds harder (MoveSpeed +55) and recovery is one beat shorter."; }
        static int Coil(QebApexField f) { return f.Enhanced ? 7 : f.Tier == 3 ? 3 : f.Tier == 4 ? 4 : 5; }
        // The coil's gap: the open wedge facing the caster (v0.4 Safe cells).
        static bool InGap(QebApexField f, Cell cell) { return cell != f.Anchor && Math.Abs(Math.IEEERemainder(Math.Atan2(cell.Y - f.Anchor.Y, cell.X - f.Anchor.X) - f.Facing, 2 * PI)) < 0.5; }
        public override void Beat(ApexCast c, QebApexField f)
        {
            int cap = f.Tier == 3 ? 2 : 3; bool sweep = f.Enhanced || f.Beat % 2 == 0;
            // Burden over the census within the coil radius + 1 (v0.4 allocated a CoilArea shape per beat). Burden is
            // not a packet, so it claims no ledger slot.
            var near = QebDomain.Near(c.Actor, f.Shape, f.Census, f.Anchor, Coil(f) + 1, Math.Max(14, f.TargetCap), f.Policy, null, 0);
            for (int k = 0; k < near.Count; k++)
            {
                var t = near[k];
                if (t.IsFlying) continue;
                var cell = t.CurrentCell; bool inside = ApexGeo.Dist(cell, f.Anchor) < Coil(f);
                bool wasInside; bool known = f.Inside.TryGetValue(t, out wasInside);
                if (f.Inside.Count < QebDomain.MarkCap || known) f.Inside[t] = inside;
                byte role = f.Shape.Role(cell);
                int immuneUntil; if (f.Immune.TryGetValue(t, out immuneUntil) && f.Beat < immuneUntil) continue;
                // Contact: on the coil, or breaking out of it anywhere but through its gap.
                bool contact = role == ApexShape.Main || (known && wasInside && !inside && !InGap(f, cell));
                if (!contact) continue;
                if (f.Mark(t, 1, cap) >= 2)
                {
                    if (ApexCombat.Hinder(c.Actor, t, "Coil-bound", 3, move: f.Enhanced ? 55 : 40)) ApexCombat.Note(c.Actor, t.t() + " is bound by the coil's burden.");
                    f.Marks[t] = 0; f.Immune[t] = f.Beat + (f.Enhanced ? 3 : 4);
                }
            }
            if (sweep)
            {
                var rails = BeatTargets(c, f, Main | Second);
                for (int k = 0; k < rails.Count; k++)
                {
                    var t = rails[k];
                    if (t.IsFlying) continue;
                    BeatStrike(c, f, t, "Physical");
                    if (ApexCombat.Alive(t)) ApexCombat.Shove(c.Actor, t, ApexCombat.Toward(t.CurrentCell, f.Anchor), 400 + 100 * f.Tier);
                }
                ApexCombat.Note(c.Actor, "The coil's rails sweep inward; the gaps stay open.");
            }
            else ApexCombat.Note(c.Actor, "The coil tightens; its rails sweep on the next beat.");
            ShelterOnce(c, f, Ground, "All", 8 + 2 * f.Tier, 2);   // allies on the open ground between the rails
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            double gap = Toward(target, c.Origin);
            if (f == null)
            {
                foreach (int r in new[] { 2, 3 }) ApexGeo.Arc(s, target, r, 0, 2 * PI, ApexShape.Main, a => Math.Abs(Math.IEEERemainder(a - gap, 2 * PI)) < 0.8);
                return;
            }
            int R = Coil(f);
            for (int r = R; r >= 1; r--) ApexGeo.Arc(s, f.Anchor, r, 0, 2 * PI, r == R ? ApexShape.Main : ApexShape.Second, a => Math.Abs(Math.IEEERemainder(a - f.Facing, 2 * PI)) < 0.3);
            s.Add(f.Anchor, ApexShape.Node);
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w)
        {
            if (!ApexCombat.Shove(c.Actor, t, ApexCombat.Toward(t.CurrentCell, w.Center), 1000)) ApexCombat.Hinder(c.Actor, t, "Drawn coil", 2, move: 50);
        }
    }

    // ===================== Water: Abyssal Current Throne =====================
    sealed class WaterLaw : ApexLaw
    {
        protected override PickTarget.PickStyle SignatureStyle { get { return PickTarget.PickStyle.Line; } }
        protected override int SignatureRadius(ApexCast c) { return 1; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Abyssal Bore: a narrow 4-cell wave that bends 45 degrees toward the larger crowd for 3 (4) more cells; each foe takes one physical packet and one resisted push along the wave. Hollow Sea bands extend it.";
                case "p": return "Mantle of the Slack Tide: choose an eddy within 4; up to three party members within 2 of it share a large barrier and move faster for four turns.";
                case "d": return "The Hollow Sea: 2/3/4 dry current bands with slack eddies. Each beat a foe on a band is pushed one cell along its current, or takes a pressure hit if it cannot move; band crossings flag pressure. Allies in eddies are sheltered. No real water.";
                default: return "Hollow Ocean Falls: two compressed bands (solo) or every current converging on the chosen point (Domain); 50-70 physical and one displacement toward the convergence; allies in eddies gain a countercurrent shield.";
            }
        }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            return AreaStrike(c, SignatureShape(c, c.Origin, aim.Cell), Cap(c));
        }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("torrent (shove)", "bend (shove)", "node", "link", "ground"); }
        // Of the two bends, the one that holds more hostiles (cast-time count, pure).
        public override ApexShape SignatureShape(ApexCast c, Cell from, Cell target)
        {
            double a = Toward(from, target); int bend = c.Stage >= 3 ? 4 : 3;
            ApexShape best = null; int bestCount = -1;
            foreach (var side in new[] { 1, -1 })
            {
                var s = new ApexShape(c.Zone, 30); ApexGeo.Ray(s, from, a, 4, ApexShape.Main);
                var end = s.Cells.Count > 0 ? s.Cells[s.Cells.Count - 1] : from;
                ApexGeo.Ray(s, end, a + side * PI / 4, bend, ApexShape.Second);
                var f = c.Field;
                if (f != null) for (int i = 0; i < f.Lanes.Count; i++) if (s.Cells.Any(x => f.Shape.Role(x) == ApexShape.Main)) { ApexGeo.Ray(s, s.Cells[s.Cells.Count - 1], f.Lanes[i], 3, ApexShape.Second); break; }
                int count = ApexCombat.Hostiles(c.Actor, s, 99, false).Count;
                if (count > bestCount) { best = s; bestCount = count; }
            }
            return best;
        }
        protected override void SignatureRider(ApexCast c, GameObject t, ApexShape s, int dealt)
        {
            int i = s.Cells.IndexOf(t.CurrentCell); var cell = t.CurrentCell;
            var prev = i > 0 ? s.Cells[i - 1] : c.Origin;
            ApexCombat.Shove(c.Actor, t, ApexCombat.Toward(prev, cell) ?? ApexCombat.Toward(c.Origin, cell), 500 + 100 * c.Stage);
        }
        // The eddy: every cell within 2 of the chosen point. One source for the preview and the resolution (I-03).
        static List<Cell> Eddy(Cell at) { return at.GetLocalAdjacentCells(2, true); }
        string EddyRefusal(ApexCast c, Cell at)
        {
            if (at == null || at.ParentZone != c.Zone || ApexGeo.Dist(c.Origin, at) > 4 || !ApexGeo.Clear(c.Origin, at)) return "choose a visible eddy within 4.";
            return PartyIn(c, Eddy(at), 3).Any() ? null : "no party member stands within 2 of that eddy.";
        }
        // v0.5.0 (I-01/I-03): the eddy is aimed in the mod-owned picker, which draws its cells and names the party
        // members it would ward (Protective policy: allies read as aided, nobody is collateral).
        protected override ApexAim AimSupport(ApexCast c)
        {
            var q = new QebAreaRequest { Actor = c.Actor, Label = c.Technique.Name + ": choose the eddy", Range = 4, Visible = true, Policy = QebPolicy.Protective, Terrain = 0, Cap = 3,
                Build = cur =>
                {
                    if (cur == null || cur.ParentZone != c.Zone) return null;
                    var cells = Eddy(cur); var s = new ApexShape(c.Zone, cells.Count + 1);
                    for (int i = 0; i < cells.Count; i++) s.Add(cells[i], ApexShape.Main);
                    return s;
                },
                Check = cur => EddyRefusal(c, cur) };
            q.Notes("eddy", "", "", "", "");
            return ApexAim.At(QebAreaPicker.Pick(q));
        }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            string refusal = EddyRefusal(c, aim.Cell);
            if (refusal != null) return ApexOutcome.Reject(refusal);
            var who = PartyIn(c, Eddy(aim.Cell), 3).ToList();
            return Warded(c, WardAll(c, who, "All", Math.Max(8, Pool(c) / who.Count + 4), 4, move: -10));
        }
        public override string EnhancedSummary() { return "four bands of length 9 crossed by two lateral countercurrents; foes where currents overlap are pushed and take one pressure packet; four slack eddies."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int bands = f.Tier - 1, len = f.Span(f.Enhanced ? 9 : f.Tier == 3 ? 4 : f.Tier == 4 ? 6 : 7);
            for (int i = 0; i < bands; i++)
            {
                double ang = f.Facing + PI + (i - (bands - 1) / 2.0) * 1.0;
                Band(f.Shape, f.Anchor, ang, len, 2, ApexShape.Main, 0); f.Lanes.Add(ang);
            }
            if (f.Enhanced)
                foreach (var side in new[] { PI / 2, -PI / 2 })
                {
                    // Lateral countercurrent across the front: overlaps become Cross cells.
                    var start = ApexGeo.Step(f.Anchor, f.Facing + PI, 4); if (start == null || start.IsSolid() || !ApexGeo.Clear(f.Anchor, start)) continue;
                    Band(f.Shape, start, f.Facing + PI + side, 6, 2, ApexShape.Second, 0); f.Lanes.Add(f.Facing + PI + side);
                }
            int pockets = f.Tier - 2 + (f.Enhanced ? 1 : 0);
            for (int i = 0; i < pockets; i++)
            {
                var p = ApexGeo.Step(f.Anchor, f.Facing + (i - (pockets - 1) / 2.0) * 1.2, 2);
                // v0.5.0: slack eddies are Node cells (v0.4 Safe): foes there take only base ground, allies are sheltered.
                if (p != null && !p.IsSolid() && ApexGeo.Clear(f.Anchor, p)) { f.Shape.Add(p, ApexShape.Node); f.Nodes.Add(p); int k = 0; foreach (var n in p.GetLocalAdjacentCells()) { if (k++ >= 2) break; f.Shape.Add(n, ApexShape.Node); } }
            }
        }
        double Current(QebApexField f, Cell cell)
        {
            double a = Toward(f.Anchor, cell), best = f.Lanes[0], d0 = 9;
            foreach (var l in f.Lanes) { double d = Math.Abs(Math.IEEERemainder(a - l, 2 * PI)); if (d < d0) { d0 = d; best = l; } }
            return best;
        }
        public override void Beat(ApexCast c, QebApexField f)
        {
            var targets = BeatTargets(c, f, f.Enhanced ? Main | Cross | Second : Main | Cross);
            for (int k = 0; k < targets.Count; k++)
            {
                var t = targets[k];
                bool cross = f.Shape.Role(t.CurrentCell) == ApexShape.Cross;
                if (cross) f.Mark(t, 1, 3);
                double a = Current(f, t.CurrentCell);
                bool pushed = ApexCombat.Shove(c.Actor, t, ApexGeo.Direction((int)Math.Round(Math.Cos(a) * 2), (int)Math.Round(Math.Sin(a) * 2)), 400 + 100 * f.Tier);
                if (!pushed || (f.Enhanced && cross)) BeatStrike(c, f, t, "Physical");   // one packet per beat at most
            }
            ShelterOnce(c, f, Node, "All", 8 + 2 * f.Tier, 2);   // allies in the eddies
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { double a = Toward(c.Origin, target); Band(s, c.Origin, a + 0.18, 7, 2, ApexShape.Main); Band(s, c.Origin, a - 0.18, 7, 2, ApexShape.Main); return; }
            foreach (var l in f.Lanes) { var end = ApexGeo.Step(f.Anchor, l, 6) ?? f.Anchor; ApexGeo.Segment(s, end, target, ApexShape.Main); Band(s, end, Toward(end, target), ApexGeo.Dist(end, target), 3, ApexShape.Main, 0); }
            ApexGeo.Disk(s, target, 2, ApexShape.Cross);
            foreach (var p in f.Nodes) s.Add(p, ApexShape.Node);   // eddies (v0.4 Safe; struck like any marked ground now)
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w)
        {
            if (!ApexCombat.Shove(c.Actor, t, ApexCombat.Toward(t.CurrentCell, w.Target), 1000)) ApexCombat.Hinder(c.Actor, t, "Undertow", 2, move: 40);
        }
        public override void UltimateAftermath(ApexCast c, QebApexWindup w)
        {
            foreach (var a in PartyIn(c, w.Shape.WithRole(ApexShape.Node), 3)) ApexCombat.Ward(c.Actor, a, "Countercurrent", "All", 14, 2);
        }
    }

    // ===================== Wind: Firmament Rend =====================
    sealed class WindLaw : ApexLaw
    {
        protected override PickTarget.PickStyle SignatureStyle { get { return PickTarget.PickStyle.Burst; } }
        protected override int SignatureRadius(ApexCast c) { return c.Stage >= 3 ? 3 : 2; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Cyclone Blades: two shear lines cross at the chosen point (a third lateral lane from transformation 4). One physical packet per foe; from transformation 2 a sideways gust shoves without extra damage. Your adjacent lee is never cut.";
                case "p": return "Ride the Wind Gap: a native path of 4/5/6 cells, then a strong landing ward; inside the Sky a nearby ally shares half of it.";
                case "d": return "Sky of Severed Vectors: 2/2/3 shear corridors (with a lee wedge at 4). Every second beat the corridors shear: physical damage and one lateral shove. Each beat one LOS-gated barrier forms on you or an ally in the lee. Projectiles are never rerouted.";
                default: return "Firmament Cleaving: a wide X (solo) or the corridors folded through their intersections (Domain); 49-69 physical and one crosswind displacement, or a ranged-vulnerability window if blocked.";
            }
        }
        public override ApexShape SignatureShape(ApexCast c, Cell from, Cell target)
        {
            if (SignatureRefusal(c, target) != null) return null;
            int L = c.Stage >= 3 ? 3 : 2; var s = new ApexShape(c.Zone, 40); var p = target;
            foreach (var a in new[] { PI / 4, 3 * PI / 4 }) { ApexGeo.Ray(s, p, a, L, ApexShape.Main, 0); ApexGeo.Ray(s, p, a + PI, L, ApexShape.Main, 1); }
            if (c.Stage >= 4) { ApexGeo.Ray(s, p, 0, L, ApexShape.Second, 1); ApexGeo.Ray(s, p, PI, L, ApexShape.Second, 1); }
            foreach (var lee in from.GetLocalAdjacentCells(1, true)) s.Remove(lee);
            return s;
        }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("cross-gale", "side gust", "node", "link", "ground (your lee is spared)"); }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            var refusal = SignatureRefusal(c, aim.Cell); if (refusal != null) return ApexOutcome.Reject(refusal);
            return AreaStrike(c, SignatureShape(c, c.Origin, aim.Cell), Cap(c));
        }
        protected override void SignatureRider(ApexCast c, GameObject t, ApexShape s, int dealt)
        {
            if (c.Stage < 2) return;
            double a = Toward(c.Origin, t.CurrentCell) + PI / 2;
            ApexCombat.Shove(c.Actor, t, ApexGeo.Direction((int)Math.Round(Math.Cos(a) * 2), (int)Math.Round(Math.Sin(a) * 2)), 400 + 100 * c.Stage);
        }
        protected override ApexAim AimSupport(ApexCast c) { return PathAim(c, Math.Min(6, 2 + c.Stage), "no clear path to that point."); }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            var trail = new ApexShape(c.Zone, 10);
            int moved = Travel(c, aim.Cell, Math.Min(6, 2 + c.Stage), trail);
            if (moved == 0) return ApexOutcome.Reject("no clear path to that point.");
            int p = Pool(c); ApexCombat.Ward(c.Actor, c.Actor, c.Technique.Name, "All", p, 2);
            if (c.Field != null) { var ally = PartyIn(c, c.Origin.GetLocalAdjacentCells(2, false), 3).FirstOrDefault(a => a != c.Actor); if (ally != null) ApexCombat.Ward(c.Actor, ally, c.Technique.Name, "All", p / 2, 2); }
            return new ApexOutcome { Committed = true, Shape = trail, Message = "You ride the gap " + moved + " cells and land behind a wind wall." };
        }
        public override string EnhancedSummary() { return "three shear corridors of length 12; they shear every beat; the lee becomes a 3-cell, 90-degree sheltered lane whose barrier is 6 points stronger."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int corridors = f.Tier == 5 ? 3 : 2, len = f.Span(f.Enhanced ? 12 : f.Tier == 3 ? 5 : f.Tier == 4 ? 7 : 8);
            for (int i = 0; i < corridors; i++)
            {
                double ang = f.Facing + PI + (corridors == 2 ? (i == 0 ? PI / 4 : -PI / 4) : (i - 1) * PI / 3);
                var start = ApexGeo.Step(f.Anchor, ang + PI, len / 2) ?? f.Anchor;
                if (start.IsSolid() || !ApexGeo.Clear(f.Anchor, start)) start = f.Anchor;
                Band(f.Shape, start, ang, len, 2, ApexShape.Main, 0); f.Lanes.Add(ang);
            }
            // v0.5.0: the lee wedge is a Node lane (v0.4 Safe): the corridors never shear it, foes there take only base ground.
            if (f.Enhanced) ApexGeo.Cone(f.Shape, f.Anchor, ApexGeo.Step(f.Anchor, f.Facing, 3) ?? f.Anchor, 3, 90, ApexShape.Node);
            else if (f.Tier >= 4) ApexGeo.Cone(f.Shape, f.Anchor, ApexGeo.Step(f.Anchor, f.Facing, 2) ?? f.Anchor, 2, 60, ApexShape.Node);
            else foreach (var n in f.Anchor.GetLocalAdjacentCells()) if (Math.Abs(Math.IEEERemainder(Toward(f.Anchor, n) - f.Facing, 2 * PI)) < 0.8) f.Shape.Add(n, ApexShape.Node);
        }
        public override void Beat(ApexCast c, QebApexField f)
        {
            if (f.Enhanced || f.Beat % 2 == 0)
            {
                var targets = BeatTargets(c, f, Main | Cross);
                for (int k = 0; k < targets.Count; k++)
                {
                    var t = targets[k];
                    BeatStrike(c, f, t, "Physical");
                    if (!ApexCombat.Alive(t)) continue;
                    double a = Toward(f.Anchor, t.CurrentCell) + PI / 2;
                    ApexCombat.Shove(c.Actor, t, ApexGeo.Direction((int)Math.Round(Math.Cos(a) * 2), (int)Math.Round(Math.Sin(a) * 2)), 400 + 100 * f.Tier);
                }
                ApexCombat.Note(c.Actor, "The severed vectors shear.");
            }
            else ApexCombat.Note(c.Actor, "The corridors draw breath; they shear on the next beat.");
            // One lee barrier per beat: you (anywhere in the Sky) first, else one ally in the lee.
            int pool = 8 + 2 * f.Tier + (f.Enhanced ? 6 : 0);
            if (!(f.Shape.Contains(c.Actor.CurrentCell) && !c.Actor.HasEffect<QebApexWard>() && ApexCombat.Ward(c.Actor, c.Actor, "Lee barrier", "All", pool, 1)))
            {
                var lee = Party(c, f, Node, 3);
                for (int k = 0; k < lee.Count; k++) { var a = lee[k]; if (!a.HasEffect<QebApexWard>() && ApexCombat.Ward(c.Actor, a, "Lee barrier", "All", pool, 1)) break; }
            }
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { foreach (var a in new[] { PI / 4, 3 * PI / 4 }) { Band(s, target, a, 6, 3, ApexShape.Main, 0); Band(s, target, a + PI, 6, 3, ApexShape.Main, 1); } foreach (var lee in c.Origin.GetLocalAdjacentCells(1, true)) s.Remove(lee); return; }
            foreach (var l in f.Lanes) Band(s, target, l, 8, 2, ApexShape.Main, 0);
            foreach (var l in f.Lanes) Band(s, target, l + PI, 8, 2, ApexShape.Main, 1);
            // v0.5.0: the drawn Sky no longer keeps a Safe lee out of the finale (no refuges).
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w)
        {
            double a = Toward(w.Target, t.CurrentCell) + PI / 2;
            if (!ApexCombat.Shove(c.Actor, t, ApexGeo.Direction((int)Math.Round(Math.Cos(a) * 2), (int)Math.Round(Math.Sin(a) * 2)), 1000)) ApexCombat.Hinder(c.Actor, t, "Windshorn", 1, dv: -3);
        }
    }

    // ===================== Fire: Crowned Solar Crucible =====================
    sealed class FireLaw : ApexLaw
    {
        protected override PickTarget.PickStyle SignatureStyle { get { return PickTarget.PickStyle.Line; } }
        protected override int SignatureRadius(ApexCast c) { return 1; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Prominence Lances: two diverging heat rays (6 cells, 7 from transformation 3). Inside the Crown they rotate around its lens. One heat packet per foe, no burning or terrain heat.";
                case "p": return "Corona Exchange: a heavy heat-tempered ward on yourself or an adjacent ally, and a visible heat ring that scorches adjacent foes once. A Crown mark strengthens it.";
                case "d": return "Crown of First Light: 2/3/4 radiant spokes from a lens with dark shelter wedges between. A foe on a spoke at one beat takes one heat packet at the next; intersections converge. Allies in the dark wedges gain a heat shield.";
                default: return "Zenith Collapses: two wide rays (solo) or four spoke wedges (Domain); 54-76 heat and one resisted dazzle window. Overlap never adds hits, light or tile heat.";
            }
        }
        Cell Lens(ApexCast c) { var f = c.Field; return f != null && ApexGeo.Dist(f.Anchor, c.Origin) <= Math.Max(8, f.Radius) ? f.Anchor : c.Origin; }
        // The twin beams leave the lens (the Domain anchor when near), not necessarily the caster's tile.
        public override ApexShape SignatureShape(ApexCast c, Cell from, Cell target)
        {
            var o = Lens(c); double a = Toward(o, target); int len = c.Stage >= 3 ? 7 : 6; var s = new ApexShape(c.Zone, 30);
            ApexGeo.Ray(s, o, a + 0.2, len, ApexShape.Main); ApexGeo.Ray(s, o, a - 0.2, len, ApexShape.Main);
            s.Remove(from);
            return s;
        }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("twin beam", "secondary", "node", "link", "ground"); }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            return AreaStrike(c, SignatureShape(c, c.Origin, aim.Cell), Cap(c));
        }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            var who = QebDomain.AllyAt(c.Actor, aim.Cell);
            if (who == null) return ApexOutcome.Reject("no ally there.");
            int extra = 0; var f = c.Field; if (f != null && f.Charges > 0) { f.Charges--; extra = 6; }
            if (!ApexCombat.Ward(c.Actor, who, c.Technique.Name, "All", Pool(c) + extra, 3, heat: 15)) return Warded(c, 0);
            var ring = new ApexShape(c.Zone, 8); foreach (var n in who.CurrentCell.GetLocalAdjacentCells()) ring.Add(n, ApexShape.Main);
            var rb = QebBudget.Beat(); var rp = c.Technique.Policy == QebPolicy.Protective ? QebPolicy.Discriminating : c.Technique.Policy;
            foreach (var t in ApexCombat.Affected(c.Actor, ring, 8, rp)) ApexCombat.Strike(c.Actor, t, "Heat", ApexCombat.Roll(4, 8 + c.Stage), 0, "the corona ring", rp, ref rb);
            return new ApexOutcome { Committed = true, Shape = ring, Message = "A corona closes around " + (who == c.Actor ? "you" : who.t()) + "." };
        }
        public override string EnhancedSummary() { return "six radiant spokes of length 10 around a 3x3 convergence where warned foes take +4 heat; three corona charges."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int spokes = f.Tier - 1 + (f.Enhanced ? 2 : 0), len = f.Span(f.Enhanced ? 10 : f.Tier == 3 ? 5 : f.Tier == 4 ? 6 : 8);
            for (int i = 0; i < spokes; i++) { double ang = f.Facing + PI / spokes + i * 2 * PI / spokes; ApexGeo.Ray(f.Shape, f.Anchor, ang, len, ApexShape.Main); f.Lanes.Add(ang); }
            f.Shape.Add(f.Anchor, ApexShape.Cross);
            if (f.Enhanced) foreach (var n in f.Anchor.GetLocalAdjacentCells()) if (!n.IsSolid()) f.Shape.Add(n, ApexShape.Cross);
            // v0.5.0: the dark wedges between spokes are Body ground (v0.4 Safe shelter cells are no longer drawn).
            if (f.Tier >= 4) foreach (var l in f.Lanes) { var n = ApexGeo.Step(f.Anchor, l, len); if (n != null && f.Shape.Is(n, Main)) { f.Shape.Add(n, ApexShape.Node); f.Nodes.Add(n); } }
            f.Charges = f.Enhanced ? 3 : f.Tier == 3 ? 1 : 2;
        }
        public override void Beat(ApexCast c, QebApexField f)
        {
            // Warned last beat: one heat packet now, even if the foe has left the rail.
            // Warned last beat: one heat packet now, even if the foe has left the rail (still within the disc + 2,
            // policy-admitted and ledger-claimed).
            var warned = QebDomain.Lease(); var ledger = f.Ledger;
            for (int k = 0; k < f.Exposed.Count && warned.Count < f.TargetCap; k++)
            {
                var t = f.Exposed[k];
                if (ApexCombat.Alive(t) && t.CurrentCell.ParentZone == f.Zone && ApexGeo.Dist(t.CurrentCell, f.Anchor) <= f.Radius + QebDomain.ScanSlack && QebWorld.Affects(c.Actor, t, f.Policy) && (ledger == null || ledger.Claim(t, f.Source))) warned.Add(t);
            }
            f.Exposed.Clear(); f.Pending.Clear();
            for (int k = 0; k < warned.Count; k++) { var t = warned[k]; BeatStrike(c, f, t, "Heat", f.Shape.Role(t.CurrentCell) == ApexShape.Cross ? (f.Enhanced ? 4 : 2) : 0); f.Pending.Add(t); }
            var rails = BeatTargets(c, f, Main | Cross | Node);
            for (int k = 0; k < rails.Count; k++) { var t = rails[k]; if (!f.Pending.Contains(t) && f.Exposed.Count < QebDomain.MarkCap) f.Exposed.Add(t); }
            ShelterOnce(c, f, Ground, "Heat", 8 + 2 * f.Tier, 3);   // allies in the dark wedges (Body ground)
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { double a = Toward(c.Origin, target); Band(s, c.Origin, a + 0.15, 7, 3, ApexShape.Main); Band(s, c.Origin, a - 0.15, 7, 3, ApexShape.Main); s.Remove(c.Origin); return; }
            foreach (var l in f.Lanes) { var tip = ApexGeo.Step(f.Anchor, l, 8) ?? f.Anchor; if (tip != f.Anchor) ApexGeo.Cone(s, f.Anchor, tip, 8, 30, ApexShape.Main); }
            s.Remove(c.Origin);
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w)
        {
            if (QebMental.Penetrates(c.Actor, t, c.Stage, c.Rank)) ApexCombat.Hinder(c.Actor, t, "Dazzled", 1, dv: -4);
        }
    }

    // ===================== Earth: Mountain Avatar =====================
    sealed class EarthLaw : ApexLaw
    {
        protected override int SignatureRadius(ApexCast c) { return 70; }
        protected override int SignatureRange(ApexCast c) { return c.Stage >= 3 ? 4 : 3; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Peakfall Pulse: a grounded fan toward the point and a shorter one behind you; from transformation 3 a fault leg travels on. One physical packet per foe and one strength-resisted stumble; flying foes are not staggered. Walls are untouched.";
                case "p": return "Mantle of the Mountain Hosts: you and up to two allies within 3 gain armor and a shared four-turn ward. No real terrain is created.";
                case "d": return "Assembly of Uprisen Peaks: 2/3/4 projected footholds and 1/2/3 fault legs. Each beat foes beside a foothold or on a fault take a tremor; fault foes stumble once. Allies beside a foothold gain cover. Overlays only.";
                default: return "Nine Peaks Bow: two broad fans (solo) or three fault legs from every foothold (Domain); 52-72 physical and a stumble on grounded foes.";
            }
        }
        public override ApexShape SignatureShape(ApexCast c, Cell o, Cell target)
        {
            int len = c.Stage >= 3 ? 4 : 3; double a = Toward(o, target); var s = new ApexShape(c.Zone, 50);
            var front = target == o ? ApexGeo.Step(o, 0, 1) : target;
            ApexGeo.Cone(s, o, front, len, 70, ApexShape.Main);
            var back = ApexGeo.Step(o, a + PI, 2); if (back != null) ApexGeo.Cone(s, o, back, 2, 70, ApexShape.Second);
            if (c.Stage >= 3) { var tip = ApexGeo.Step(o, a, len) ?? front; ApexGeo.Ray(s, tip, a, 3, ApexShape.Cross); }
            return s;
        }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("quake cone (stumble: Strength contest)", "back-shock (stumble: Strength contest)", "node", "fault ray (stumble: Strength contest)", "ground"); }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            return AreaStrike(c, SignatureShape(c, c.Origin, aim.Cell), Cap(c));
        }
        static bool StrengthResists(GameObject actor, GameObject t, int stage) { return t.Stat("Strength") + XRL.Rules.Stat.Random(1, 10) >= actor.Stat("Strength") + 4 + stage; }
        protected override void SignatureRider(ApexCast c, GameObject t, ApexShape s, int dealt)
        {
            if (!t.IsFlying && !StrengthResists(c.Actor, t, c.Stage)) ApexCombat.Hinder(c.Actor, t, "Stumbling", 1, move: 20, dv: -3);
        }
        protected override ApexAim AimSupport(ApexCast c) { return ApexAim.At(c.Origin); }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            var who = new List<GameObject> { c.Actor }; who.AddRange(PartyIn(c, c.Origin.GetLocalAdjacentCells(3, false), 3).Where(a => a != c.Actor).Take(2));
            return Warded(c, WardAll(c, who, "All", Pool(c) * 2 / 3, 4, av: 3));
        }
        public override string EnhancedSummary() { return "six footholds at distance 3 and four fault legs of length 8; footholds give cover worth 6 more points and AV +4."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int holds = f.Tier - 1 + (f.Enhanced ? 2 : 0), legs = f.Tier - 2 + (f.Enhanced ? 1 : 0), len = f.Span(f.Enhanced ? 8 : f.Tier + 1), dist = f.Enhanced ? 3 : 2;
            for (int i = 0; i < holds; i++)
            {
                double ang = f.Facing + PI / 2 + i * (2 * PI / holds);
                var h = ApexGeo.Step(f.Anchor, ang, dist); if (h == null || h.IsSolid() || !ApexGeo.Clear(f.Anchor, h)) continue;
                f.Nodes.Add(h); f.Shape.Add(h, ApexShape.Node);
                foreach (var n in h.GetLocalAdjacentCells()) if (!n.IsSolid()) f.Shape.Add(n, ApexShape.Second);
            }
            for (int i = 0; i < legs; i++) { double ang = f.Facing + PI + (i - (legs - 1) / 2.0) * 0.8; ApexGeo.Ray(f.Shape, f.Anchor, ang, len, ApexShape.Main); f.Lanes.Add(ang); }
        }
        public override void Beat(ApexCast c, QebApexField f)
        {
            // Tremor on every pattern role but the footholds themselves (v0.4: every non-Node cell).
            var targets = BeatTargets(c, f, Pattern & ~Node);
            for (int k = 0; k < targets.Count; k++)
            {
                var t = targets[k];
                if (t.IsFlying) continue;
                BeatStrike(c, f, t, "Physical");
                if (ApexCombat.Alive(t) && f.Shape.Role(t.CurrentCell) == ApexShape.Main && f.First(QebDomain.KStumble, t) && !StrengthResists(c.Actor, t, f.Tier)) ApexCombat.Hinder(c.Actor, t, "Stumbling", 1, move: 20, dv: -3);
            }
            ShelterOnce(c, f, PartyNear(c, f, f.Nodes, 1, 3), "All", 6 + 2 * f.Tier + (f.Enhanced ? 6 : 0), 2, f.Enhanced ? 4 : 3);
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { double a = Toward(c.Origin, target); foreach (var d in new[] { -0.4, 0.4 }) ApexGeo.Cone(s, c.Origin, ApexGeo.Step(c.Origin, a + d, 5) ?? target, 5, 60, ApexShape.Main); return; }
            foreach (var h in f.Nodes) { Band(s, h, Toward(h, target), Math.Max(4, ApexGeo.Dist(h, target) + 2), 3, ApexShape.Main, 0); s.Add(h, ApexShape.Node); }
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w)
        {
            if (!t.IsFlying && !StrengthResists(c.Actor, t, 5)) ApexCombat.Hinder(c.Actor, t, "Stumbling", 1, move: 20, dv: -3);
        }
    }

    // ===================== Ice: Profound Winter Crown =====================
    sealed class IceLaw : ApexLaw
    {
        protected override int SignatureRadius(ApexCast c) { return 45; }
        protected override int SignatureRange(ApexCast c) { return 4; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Glass Winter Lances: a 45-degree cold wedge (4 cells). Each rime-marked foe cracks and links once to one neighbour, consuming its marks. One cold packet per foe.";
                case "p": return "Deep Winter Bastion: a heat-focused ward and +25 heat resistance on yourself or an adjacent ally for four turns; a Court rime reserve adds more. Temperature is never altered.";
                case "d": return "Pale Winter Court: 2/3/3 visible winter bands with a relief wedge facing you. Each beat foes in a band are chilled and gain rime (2/3/3); at the threshold they are winter-held once, then recover. Allies in relief gain a heat shield.";
                default: return "When Winter Breaks: two ice sheets (solo) or the court's bands fractured in sequence (Domain); 50-72 cold and a severe hold on heavily marked foes, then all rime shatters.";
            }
        }
        public override ApexShape SignatureShape(ApexCast c, Cell from, Cell target) { return Shatter(c, from, target, null); }
        // Marked foes shatter into one adjacent creature each; `spent` (cast only) collects the marks to clear, so
        // the builder itself writes no state.
        ApexShape Shatter(ApexCast c, Cell from, Cell target, List<GameObject> spent)
        {
            var s = new ApexShape(c.Zone, 40); var f = c.Field;
            ApexGeo.Cone(s, from, target == from ? ApexGeo.Step(from, 0, 1) : target, 4, 45, ApexShape.Main);
            if (f != null)
                foreach (var h in ApexCombat.Affected(c.Actor, s, 10, c.Technique.Policy))
                {
                    if (f.MarkOf(h) <= 0) continue;
                    foreach (var x in h.CurrentCell.GetLocalAdjacentCells(2, false)) if (!s.Contains(x) && QebDomain.CreatureAt(c.Actor, x, c.Technique.Policy) != null) { s.Add(x, ApexShape.Cross); break; }
                    if (spent != null) spent.Add(h);
                }
            return s;
        }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("frost cone", "secondary", "node", "shatter link (from a marked foe)", "ground"); }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            var spent = new List<GameObject>();
            var s = Shatter(c, c.Origin, aim.Cell, spent);
            for (int i = 0; i < spent.Count; i++) c.Field.Marks[spent[i]] = 0;
            return AreaStrike(c, s, Cap(c));
        }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            var who = QebDomain.AllyAt(c.Actor, aim.Cell);
            if (who == null) return ApexOutcome.Reject("no ally there.");
            int extra = 0; var f = c.Field; if (f != null && f.Charges > 0) { f.Charges--; extra = 8; }
            return Warded(c, ApexCombat.Ward(c.Actor, who, c.Technique.Name, "Heat", Pool(c) + extra, 4, heat: 25) ? 1 : 0);
        }
        public override string EnhancedSummary() { return "four rime fronts (radius 2, 4, 6, 8) with a wider relief wedge; foes are winter-held after two marks (MoveSpeed +75); a consuming ultimate shatters every marked foe."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int[] radii = f.Enhanced ? EnhancedRadii : f.Tier == 3 ? Radii3 : f.Tier == 4 ? Radii4 : Radii5;
            double wedge = f.Enhanced ? 0.6 : 0.5;
            // The relief wedge facing the caster stays Body ground (v0.4: open gap); bands scale to the disc.
            for (int i = 0; i < radii.Length; i++) ApexGeo.ArcGap(f.Shape, f.Anchor, f.Span(radii[i]), 0, 2 * PI, ApexShape.Main, f.Facing, wedge);
            f.Shape.Add(f.Anchor, ApexShape.Node); f.Nodes.Add(f.Anchor);
        }
        static readonly int[] EnhancedRadii = { 2, 4, 6, 8 }, Radii3 = { 2, 3 }, Radii4 = { 3, 4, 5 }, Radii5 = { 2, 4, 6 };
        public override void Beat(ApexCast c, QebApexField f)
        {
            int cap = f.Tier == 3 || f.Enhanced ? 2 : 3;
            var targets = BeatTargets(c, f, Main);
            for (int k = 0; k < targets.Count; k++)
            {
                var t = targets[k];
                BeatStrike(c, f, t, "Cold");
                if (!ApexCombat.Alive(t)) continue;
                int immune; if (f.Immune.TryGetValue(t, out immune) && f.Beat < immune) continue;
                if (f.Mark(t, 1, cap) >= cap && f.First(QebDomain.KHold, t))
                {
                    int resist = Math.Max(0, Math.Min(100, t.Stat("ColdResistance")));
                    if (resist < 100 && ApexCombat.Hinder(c.Actor, t, "Winter-held", 2, move: (f.Enhanced ? 75 : 60) * (100 - resist) / 100)) ApexCombat.Note(c.Actor, t.t() + " is held by the winter court.");
                    f.Immune[t] = f.Beat + 3; f.Charges = Math.Min(f.Enhanced ? 4 : 3, f.Charges + 1);
                }
            }
            ShelterOnce(c, f, Ground, "Heat", 10 + 2 * f.Tier, 3);   // allies in the relief ground between the bands
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { double a = Toward(c.Origin, target); foreach (var d in new[] { -0.3, 0.3 }) ApexGeo.Cone(s, c.Origin, ApexGeo.Step(c.Origin, a + d, 6) ?? target, 6, 35, ApexShape.Main); return; }
            double toward = Toward(f.Anchor, target);
            for (int r = 1; r <= 7; r++) ApexGeo.Arc(s, f.Anchor, r, toward - 1.2, 2.4, r % 2 == 0 ? ApexShape.Main : ApexShape.Second);
        }
        public override void UltimateRider(ApexCast c, GameObject t, QebApexWindup w)
        {
            if (w.Consumed != null && w.Consumed.MarkOf(t) >= (w.Enhanced ? 1 : 2) && t.Stat("ColdResistance") < 50) ApexCombat.Hinder(c.Actor, t, "Shattered", 1, move: w.Enhanced ? 90 : 80);
        }
        public override void UltimateAftermath(ApexCast c, QebApexWindup w) { if (w.Consumed != null) w.Consumed.Marks.Clear(); }
    }

    // ===================== Gravity: Astral Weight Mandate =====================
    sealed class GravityLaw : ApexLaw
    {
        protected override PickTarget.PickStyle SignatureStyle { get { return PickTarget.PickStyle.Burst; } }
        protected override int SignatureRadius(ApexCast c) { return 1; }
        public override string Summary(string slot)
        {
            switch (slot)
            {
                case "s": return "Periapsis Spear: two trajectories from either side of you converge on the point. One physical packet per foe and a one-cell tug toward the convergence, or a weighted slow if blocked; foes on a Two Thrones seam take extra pressure.";
                case "p": return "Null-Mass Procession: move along a native path of up to 6 cells, or ward yourself or an adjacent ally with a kinetic shield. Both modes share one cooldown.";
                case "d": return "Two Thrones of Weight: a heavy lobe (radius 2/3/4) and a light refuge. Each beat foes in the heavy lobe are pulled one step toward its focus or crushed if they cannot move, and weighted once. Allies in the light lobe are shielded.";
                default: return "Orbit of Falling Stars: one falling lobe (solo) or both lobes and the seam (Domain); one pull toward the focus, then 52-74 physical. No double hit at the seam.";
            }
        }
        public override ApexShape SignatureShape(ApexCast c, Cell o, Cell target)
        {
            if (SignatureRefusal(c, target) != null) return null;
            var s = new ApexShape(c.Zone, 30); double a = Toward(o, target);
            foreach (var side in new[] { 1, -1 })
            {
                var from = ApexGeo.Step(o, a + side * PI / 2, 2);
                if (from == null || from.IsSolid() || !ApexGeo.Clear(o, from)) from = o;
                ApexGeo.Segment(s, from, target, ApexShape.Main);
            }
            s.Remove(o); s.Add(target, ApexShape.Node);
            return s;
        }
        protected override void SignatureRoles(QebAreaRequest q) { q.Notes("converging mass line (pulled to the well)", "secondary", "gravity well", "link", "ground"); }
        public override ApexOutcome Signature(ApexCast c, ApexAim aim)
        {
            var refusal = SignatureRefusal(c, aim.Cell); if (refusal != null) return ApexOutcome.Reject(refusal);
            var s = SignatureShape(c, c.Origin, aim.Cell);
            var f = c.Field;
            return AreaStrike(c, s, Cap(c), t => f != null && f.Shape.Role(t.CurrentCell) == ApexShape.Cross ? 3 : 0);
        }
        protected override void SignatureRider(ApexCast c, GameObject t, ApexShape s, int dealt)
        {
            var center = s.WithRole(ApexShape.Node).FirstOrDefault();
            if (center == null || t.CurrentCell == center) return;
            if (!ApexCombat.Shove(c.Actor, t, ApexCombat.Toward(t.CurrentCell, center), 500 + 100 * c.Stage)) ApexCombat.Hinder(c.Actor, t, "Weighted", 1, move: 25);
        }
        protected override ApexAim AimSupport(ApexCast c)
        {
            int mode = Popup.ShowOptionList(Title: c.Technique.Name, Options: new[] { "Null-mass path (move up to 6)", "Null-mass ward (you or an adjacent ally)" }, AllowEscape: true, Intro: "Both modes share one cooldown.");
            if (mode < 0) return null;
            if (mode == 0) { var p = PathAim(c, 6, "no clear path to that point."); if (p != null) p.Mode = 0; return p; }
            var w = SelfOrAdjacentAlly(c); if (w != null) w.Mode = 1; return w;
        }
        public override ApexOutcome Support(ApexCast c, ApexAim aim)
        {
            if (aim.Mode == 0)
            {
                var trail = new ApexShape(c.Zone, 8); int moved = Travel(c, aim.Cell, 6, trail);
                return moved == 0 ? ApexOutcome.Reject("no clear path to that point.") : new ApexOutcome { Committed = true, Shape = trail, Message = "You fall sideways " + moved + " cells along a null-mass path." };
            }
            var who = QebDomain.AllyAt(c.Actor, aim.Cell);
            if (who == null) return ApexOutcome.Reject("no ally there.");
            return Warded(c, ApexCombat.Ward(c.Actor, who, c.Technique.Name, "All", Pool(c), 3, av: 2) ? 1 : 0);
        }
        public override string EnhancedSummary() { return "heavy lobe radius 5 and light refuge radius 3, longer seam; the heavy lobe still pulls foes inward while foes on the seam are thrown one step outward (or crushed if blocked)."; }
        public override void BuildField(ApexCast c, QebApexField f)
        {
            int heavy = f.Enhanced ? 5 : f.Tier - 1, light = f.Enhanced ? 3 : f.Tier == 3 ? 1 : 2;
            ApexGeo.Disk(f.Shape, f.Anchor, heavy, ApexShape.Main); f.Nodes.Add(f.Anchor);
            var lf = ApexGeo.Step(f.Anchor, f.Facing, heavy + light + 1);
            // v0.5.0: the light lobe is a Second-role lobe (v0.4 Safe refuge): it does not pull, foes there take base ground.
            if (lf != null && !lf.IsSolid() && ApexGeo.Clear(f.Anchor, lf)) { ApexGeo.Disk(f.Shape, lf, light, ApexShape.Second); f.Nodes.Add(lf); if (f.Tier >= 4) ApexGeo.Segment(f.Shape, f.Anchor, lf, ApexShape.Second); }
            if (f.Tier >= 5) { int seam = heavy + (f.Enhanced ? 4 : 2); ApexGeo.Ray(f.Shape, f.Anchor, f.Facing + PI / 2, seam, ApexShape.Cross, 0); ApexGeo.Ray(f.Shape, f.Anchor, f.Facing - PI / 2, seam, ApexShape.Cross, 0); }
            f.Shape.Add(f.Anchor, ApexShape.Node);
        }
        public override void Beat(ApexCast c, QebApexField f)
        {
            var targets = BeatTargets(c, f, Main | Cross | Node);
            for (int k = 0; k < targets.Count; k++)
            {
                var t = targets[k];
                // Enhanced displacement choice: seam foes are thrown outward, lobe foes drawn inward.
                bool outward = f.Enhanced && f.Shape.Role(t.CurrentCell) == ApexShape.Cross;
                string dir = outward ? ApexCombat.Toward(f.Anchor, t.CurrentCell) : ApexCombat.Toward(t.CurrentCell, f.Anchor);
                if (t.CurrentCell == f.Anchor || !ApexCombat.Shove(c.Actor, t, dir, 400 + 100 * f.Tier)) BeatStrike(c, f, t, "Physical");
                else f.BeatHit.Add(t);   // displaced this beat: the base pass leaves it alone
                if (ApexCombat.Alive(t) && f.First(QebDomain.KWeight, t)) ApexCombat.Hinder(c.Actor, t, "Weighted", 2, move: 30);
            }
            ShelterOnce(c, f, Second, "All", 8 + 2 * f.Tier, 2, 3, 2);   // allies in the light lobe
        }
        public override void UltimateShape(ApexCast c, Cell target, QebApexField f, ApexShape s)
        {
            if (f == null) { ApexGeo.Disk(s, target, 3, ApexShape.Main); s.Remove(c.Origin); return; }
            ApexGeo.Disk(s, f.Anchor, 5, ApexShape.Main);
            ApexGeo.Ray(s, f.Anchor, f.Facing + PI / 2, 9, ApexShape.Cross, 0); ApexGeo.Ray(s, f.Anchor, f.Facing - PI / 2, 9, ApexShape.Cross, 0);
            if (f.Nodes.Count > 1) s.Remove(f.Nodes[1]);
            s.Remove(c.Origin);
        }
        public override void UltimatePrelude(ApexCast c, GameObject t, QebApexWindup w)
        {
            if (t.CurrentCell != w.Center) ApexCombat.Shove(c.Actor, t, ApexCombat.Toward(t.CurrentCell, w.Center), 900);
        }
    }
}
