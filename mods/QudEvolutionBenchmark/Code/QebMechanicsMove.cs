using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.Rules;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Effects;
using XRL.World.Parts;

// =====================================================================================================================
// v0.5.0 M4c-move: MECHANICS_LIBRARY.md section 4.7 (relocation kernel). Canonical ids: fold, fold-other, swap, relocate,
// leap, lift.
//
// Shared relocation rules (QebMove): teleports are GameObject.CellTeleport(cell, Mutation: organ, EnergyCost: 0) which
// honours reality distortion (InitiateRealityDistortionTransit); steps/hops are DirectMoveTo. Destinations are same-zone,
// not solid for the mover, IsEmptyFor, creature-free and forcefield-free; ground hazards (swimming-depth liquid, a
// PullDown pit, navigation weight >= 30 [HYPOTHESIS threshold: native liquid weights reach 30-60]) are refused for
// involuntary/ally moves unless the technique is Indiscriminate. Every relocation charges QebBudget Relocations (8/beat,
// 32/zone-turn). Moving another creature against its will needs Physics.IsMoveable(Involuntary), not G-PROT, not
// IsImportant (unless Precise), and is refused while QebWorld.Depth > 0 (the same nesting rule QebWorld.Push uses); the
// teleport itself runs with QebWorld.Depth raised so reactions cannot chain relocations. Anchoring: the canonical
// `anchor-lock` mechanic (another group) only has to call QebMechanics.Lock(target, "anchor-lock", turns); further
// anchors register a predicate with QebMove.AddAnchor. No direct type reference to another group's code.
//
// State: only lift keeps state (QebMechLift: a NEW IPart + IFlightSource class, Schema field; the native flight lookup
// GetFirstFlightSourcePart finds parts only, so a part instead of an effect). It removes itself on landing, on evolution
// (Evolve hook) and from replicas.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public static class QebMove
    {
        public const string AnchorLock = "anchor-lock";
        static readonly List<QebMechBusy> anchors = new List<QebMechBusy>(4);
        // Another group's anchor (e.g. a stabilization field) returns refusal text for a creature, or null.
        public static void AddAnchor(QebMechBusy fn) { if (fn != null && !anchors.Contains(fn)) anchors.Add(fn); }
        public static string Anchored(GameObject o)
        {
            if (o == null) return null;
            if (QebMechanics.Locked(o, AnchorLock)) return "space is anchored around " + (o.IsPlayer() ? "you" : "it") + ".";
            for (int i = 0; i < anchors.Count; i++)
            {
                string why = null;
                try { why = anchors[i](o); } catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB anchor predicate failed: " + e.Message); }
                if (why != null) return why;
            }
            return null;
        }
        public static bool Pit(Cell cell)
        {
            if (cell == null) return false; var objs = cell.Objects;
            for (int i = 0, n = objs.Count; i < n; i++) { var s = objs[i].GetPart<StairsDown>(); if (s != null && s.PullDown) return true; }
            return false;
        }
        // Harmful ground for a grounded mover (fly = false treats a flier as grounded: landing checks).
        public static bool Hazard(GameObject mover, Cell cell, bool fly = true)
        {
            if (cell == null) return true;
            if (fly && mover != null && mover.IsFlying) return false;
            if (cell.HasSwimmingDepthLiquid() || Pit(cell)) return true;
            if (mover == null || !fly) return false;
            try { return cell.GetNavigationWeightFor(mover, IgnoreCreatures: true) >= 30; } catch { return false; }
        }
        public static bool HasCreature(Cell cell, GameObject except)
        {
            var objs = cell.Objects;
            for (int i = 0, n = objs.Count; i < n; i++) { var o = objs[i]; if (o != except && (o.IsCombatObject() || (o.Brain != null && ApexCombat.Alive(o)))) return true; }
            return false;
        }
        public static GameObject CreatureOn(GameObject actor, Cell cell)
        {
            foreach (var o in ApexCombat.Creatures(cell, actor)) return o;
            return null;
        }
        // Destination refusal text for a mover, or null. Pure.
        public static string DestRefusal(GameObject mover, Cell dest, Zone zone, bool hazardOk)
        {
            if (mover == null || dest == null || zone == null || dest.ParentZone != zone) return "choose a cell in this zone.";
            if (dest == mover.CurrentCell) return "choose another cell.";
            if (dest.IsSolidFor(mover) || dest.IsSolid()) return "that cell is solid.";
            if (!dest.IsEmptyFor(mover) || HasCreature(dest, mover)) return "that cell is occupied.";
            if (dest.HasObjectWithPart("Forcefield")) return "a forcefield holds that cell.";
            if (!hazardOk && Hazard(mover, dest)) return "that ground is not safe.";
            return null;
        }
        // True when a forcefield stands on the straight path (exclusive of both ends). Allocation-free Bresenham.
        public static bool ForcefieldBetween(Cell a, Cell b)
        {
            if (a == null || b == null || a.ParentZone != b.ParentZone) return false;
            int x0 = a.X, y0 = a.Y, x1 = b.X, y1 = b.Y, dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
            for (int guard = 0; guard < 200; guard++)
            {
                if (x0 == x1 && y0 == y1) return false;
                int e2 = 2 * err; if (e2 >= dy) { err += dy; x0 += sx; } if (e2 <= dx) { err += dx; y0 += sy; }
                if (x0 == x1 && y0 == y1) return false;
                var c = ApexGeo.At(a.ParentZone, x0, y0); if (c != null && c.HasObjectWithPart("Forcefield")) return true;
            }
            return false;
        }
        // Nearest valid destination around `center` (Chebyshev rings 0..maxR, row-major inside a ring: deterministic).
        public static Cell NearestFree(GameObject mover, Cell center, int maxR, Cell losFrom, List<Cell> reserved, bool hazardOk)
        {
            if (center == null || mover == null) return null; var z = center.ParentZone; maxR = Math.Max(0, Math.Min(12, maxR));
            for (int r = 0; r <= maxR; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var c = ApexGeo.At(z, center.X + dx, center.Y + dy); if (c == null) continue;
                        if (reserved != null && reserved.Contains(c)) continue;
                        if (losFrom != null && c != losFrom && !ApexGeo.Clear(losFrom, c)) continue;
                        if (DestRefusal(mover, c, z, hazardOk) == null) return c;
                    }
            return null;
        }
        // One teleport. Returns refusal text, or null when the mover now stands on dest.
        public static string Teleport(QebMechContext c, GameObject mover, Cell dest, bool involuntary, bool charge = true)
        {
            if (!QebWorld.Valid(mover) || mover.CurrentCell == null) return "it is gone.";
            if (involuntary)
            {
                if (QebWorld.Depth > 0) return "space will not fold twice at once.";
                if (QebWorld.Protected(mover, false) || !Physics.IsMoveable(mover, true)) return "it cannot be moved.";
                if (mover.IsImportant() && c.Policy != QebPolicy.Precise) return "it is too important to move.";
            }
            string anchored = Anchored(mover); if (anchored != null) return anchored;
            if (charge && !c.Charge(QebCharge.Relocations)) return "the folding is spent for now.";
            Cell fxFrom = QebFxBus.Active ? mover.CurrentCell : null;   // v0.5.2: departure cell, for the effect bus only
            QebWorld.Depth++;
            try { mover.CellTeleport(dest, Mutation: c.Organ, EnergyCost: 0, Forced: involuntary, ReducedVisualEffects: true); }
            finally { QebWorld.Depth--; }
            if (fxFrom != null) QebFxEmit.Relocated(c, mover, fxFrom, dest, involuntary);   // H17 (raised only when the mover arrived)
            return mover.CurrentCell == dest ? null : "space will not fold there.";
        }
        // Undo of a partial sequence: forced, no reality check, no budget (the attempt already paid).
        public static bool Revert(GameObject o, Cell back)
        {
            if (!QebWorld.Valid(o) || back == null || o.CurrentCell == back) return true;
            QebWorld.Depth++;
            try { o.CellTeleport(back, EnergyCost: 0, Forced: true, VisualEffects: false, SkipRealityDistortion: true); }
            finally { QebWorld.Depth--; }
            return o.CurrentCell == back;
        }
        // Atomic exchange (section 4.7 swap): A to a staging cell, B to A's cell, A to B's cell; any failure reverts.
        public static string Swap(QebMechContext c, GameObject a, GameObject b, bool bInvoluntary)
        {
            var ca = a.CurrentCell; var cb = b.CurrentCell; if (ca == null || cb == null || ca.ParentZone != cb.ParentZone) return "it is not in this zone.";
            if (!QebWorld.Can(QebCharge.Relocations, c.Budget, ca.ParentZone) || c.Budget.Relocations < 2) return "the folding is spent for now.";
            if (bInvoluntary)
            {
                if (QebWorld.Depth > 0) return "space will not fold twice at once.";
                if (QebWorld.Protected(b, false) || !Physics.IsMoveable(b, true)) return "it cannot be moved.";
                if (b.IsImportant() && c.Policy != QebPolicy.Precise) return "it is too important to move.";
            }
            string why = Anchored(a) ?? Anchored(b); if (why != null) return why;
            if ((a.HasEffect<Phased>() || b.HasEffect<Phased>()) && (ca.IsSolid() || cb.IsSolid())) return "a phased body cannot fold into solid ground.";   // G-PHASE
            var stage = NearestFree(a, ca, 3, null, null, false); if (stage == null) return "there is no room to fold through.";
            if (!c.Charge(QebCharge.Relocations)) return "the folding is spent for now.";
            QebWorld.Depth++;
            try
            {
                a.CellTeleport(stage, Mutation: c.Organ, EnergyCost: 0, ReducedVisualEffects: true);
                if (a.CurrentCell != stage) return "space will not fold there.";
                b.CellTeleport(ca, Mutation: c.Organ, EnergyCost: 0, Forced: bInvoluntary, ReducedVisualEffects: true);
                if (b.CurrentCell != ca) { Revert(a, ca); return "space will not fold there."; }
                if (DestRefusal(a, cb, ca.ParentZone, true) != null) { Revert(b, cb); Revert(a, ca); return "the far cell filled before the fold closed."; }
                a.CellTeleport(cb, Mutation: c.Organ, EnergyCost: 0, ReducedVisualEffects: true, SkipRealityDistortion: true);
                if (a.CurrentCell != cb) { Revert(b, cb); Revert(a, ca); return "the fold slipped and closed."; }
            }
            finally { QebWorld.Depth--; }
            c.Charge(QebCharge.Relocations);
            if (QebFxBus.Active) { QebFxEmit.Relocated(c, a, ca, cb, false); QebFxEmit.Relocated(c, b, cb, ca, bInvoluntary); }   // H17 (v0.5.2)
            return null;
        }
        // Player destination pick inside a handler (QebAreaPicker; Escape = null). `check` gets each hovered cell.
        public static Cell PickCell(QebMechContext c, string label, int range, Func<Cell, string> check)
        {
            if (c.Actor == null || !c.Actor.IsPlayer()) return null;
            var q = new QebAreaRequest
            {
                Actor = c.Actor, Label = label, Range = Math.Max(1, range), Visible = false, Policy = QebPolicy.Protective, Cap = 1,
                Build = cur => { var s = new ApexShape(c.Origin.ParentZone, 2); if (cur != null) s.Add(cur, ApexShape.Main); return s; },
                Check = check
            };
            return QebAreaPicker.Pick(q);
        }
        public static bool Seeable(GameObject actor, Cell cell)
        {
            if (actor == null || cell == null) return false;
            if (actor.IsPlayer()) return cell.IsVisible() || cell.IsExplored();
            var o = actor.CurrentCell; return o != null && ApexGeo.Clear(o, cell);
        }
        static bool LawPhase(QebMechContext c) { return c.Phase == QebMechPhase.DomainBeat || c.Phase == QebMechPhase.UltimateFront; }
        static int Fail(QebMechContext c, string why) { if (c.AtomIndex == 0 && !LawPhase(c)) { c.Reason = c.Reason ?? why; return -1; } return 0; }

        // ================================================= fold =================================================
        static readonly string[] FoldReachKeys = { "reach", "range", "fold_reach" };
        static int FoldReach(QebMechContext c, QebMechAtom a) { return Math.Max(1, Math.Min(12, QebMechRead.First(c, a, FoldReachKeys, 3 + c.Rank / 2))); }
        static string FoldCheck(QebMechContext c, QebMechAtom a, GameObject actor, Cell dest, int reach)
        {
            var o = actor.CurrentCell; if (o == null) return "you are nowhere.";
            if (ApexGeo.Dist(o, dest) > reach) return "choose a cell within " + reach + ".";
            if (!Seeable(actor, dest)) return "choose a cell you can see or remember.";
            if (c.Flag(a, "los", false) && !ApexGeo.Clear(o, dest)) return "choose a cell in clear line.";
            if (ForcefieldBetween(o, dest)) return "a forcefield bars the fold.";
            return DestRefusal(actor, dest, o.ParentZone, true);
        }
        // Explicit destination for cursor geometries (cell / target / pair); null for Self rows (picked in the handler).
        static Cell FoldCursorDest(QebMechContext c, Cell cursor)
        {
            var t = c.Tech;
            if (t.Geometry == QebMechGeo.Pair && c.Second != null) return c.Second;
            if (t.Geometry == QebMechGeo.Cell) return cursor;
            if (t.Geometry == QebMechGeo.Target && cursor != null) return NearestFree(c.Actor, cursor, 1, c.Origin, null, true);
            return null;
        }
        internal static string FoldRefusal(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0) return null;
            string why = Anchored(c.Actor); if (why != null) return why;
            if (c.Str(a, "mode", null) == "allies") return FoldAlliesCheck(c, a);
            var dest = FoldCursorDest(c, cursor); if (dest == null) return null;
            return FoldCheck(c, a, c.Actor, dest, FoldReach(c, a));
        }
        internal static ApexShape FoldShape(QebMechContext c, Cell cursor)
        {
            var s = QebMechanics.DefaultShape(c, cursor ?? c.Origin);
            var dest = FoldCursorDest(c, cursor); if (dest != null) s.Add(dest, ApexShape.Node);
            return s;
        }
        static readonly List<Cell> reserved = new List<Cell>(48);
        internal static int Fold(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null)) return 0;
            if (LawPhase(c) || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;   // beat riders: the Domain's own movement rules, not a fold
            int reach = FoldReach(c, a);
            if (c.Facts != null) return c.Note("reach", reach);
            if (c.Str(a, "mode", null) == "allies") return FoldAllies(c, a);
            string anchored = Anchored(actor); if (anchored != null) return Fail(c, anchored);
            Cell dest = FoldCursorDest(c, c.Cursor);
            // m5-fix (native probe D2): a self-centred row's cursor is the caster's own cell when aimed through
            // QebMechanics.Aim (players and NPCs alike), so any other cursor is an explicit destination from a
            // coordinator/fixture (QebMechOrgan.Activate(techId, aim)); use it instead of opening the picker.
            if (dest == null && c.Tech.SelfCentred && c.Cursor != null && c.Cursor != c.Origin) dest = c.Cursor;
            if (dest == null)
            {
                if (actor.IsPlayer())
                {
                    var ctx = c; var atom = a;
                    dest = PickCell(c, c.Label + ": fold to", reach, cur => cur == null ? "choose a cell." : FoldCheck(ctx, atom, actor, cur, reach));
                    if (dest == null) { c.Reason = "you let the fold go."; return -1; }   // Escape: free
                }
                else dest = NpcFoldAway(actor, reach);
            }
            if (dest == null) return Fail(c, "there is nowhere to fold.");
            string why = FoldCheck(c, a, actor, dest, reach); if (why != null) return Fail(c, why);
            var from = actor.CurrentCell;
            why = Teleport(c, actor, dest, false); if (why != null) return Fail(c, why);
            if (c.Flag(a, "afterimage", false) || c.Str(a, "afterimage", null) != null)
            {
                string r; QebSpawnFactory.Create(actor, "fold-gate", from, 3, c.Policy, ref c.Budget, out r, c.Tech.Id);
            }
            if (c.AtomIndex == 0) c.Message = c.Label + ": you fold " + ApexGeo.Dist(from, dest) + " cells.";
            return 1;
        }
        // NPC fold without an aim: away from its brain target, nearest valid cell to the ideal point.
        static Cell NpcFoldAway(GameObject actor, int reach)
        {
            var b = actor.Brain; var t = b == null ? null : b.Target; var o = actor.CurrentCell;
            if (t == null || o == null || t.CurrentCell == null || t.CurrentZone != actor.CurrentZone) return null;
            int dx = Math.Sign(o.X - t.CurrentCell.X), dy = Math.Sign(o.Y - t.CurrentCell.Y); if (dx == 0 && dy == 0) dx = 1;
            var ideal = ApexGeo.At(o.ParentZone, Math.Max(0, Math.Min(o.ParentZone.Width - 1, o.X + dx * reach)), Math.Max(0, Math.Min(o.ParentZone.Height - 1, o.Y + dy * reach)));
            var c = NearestFree(actor, ideal, 2, null, null, false);
            return c != null && ApexGeo.Dist(o, c) <= reach && ApexGeo.Clear(o, c) ? c : null;
        }
        // M7 (run mech-a4): the same search as FoldAllies without moving anyone, so the picker refuses before the cast
        // does ("no ally is within reach of the fold." used to appear only after confirming).
        static string FoldAlliesCheck(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; var o = c.Origin; if (actor == null || o == null) return null; var z = o.ParentZone;
            int reach = Math.Max(2, Math.Min(12, QebMechRead.Num(c, a, "fold_reach", 6)));
            for (int r = 2; r <= reach; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var cell = ApexGeo.At(z, o.X + dx, o.Y + dy); var f = CreatureOn(actor, cell);
                        if (f == null || !QebWorld.Ally(actor, f) || f.IsPlayer() && f != actor || !Seeable(actor, cell)) continue;
                        if (NearestFree(f, o, 2, o, null, false) != null) return null;
                    }
            return "no ally is within reach of the fold.";
        }
        // seam (mode allies): up to N allies within fold_reach are folded beside the caster (nearest first).
        static int FoldAllies(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; var o = c.Origin; var z = o.ParentZone;
            int n = Math.Max(1, Math.Min(8, QebMechRead.Num(c, a, "allies_folded", 1))), reach = Math.Max(2, Math.Min(12, QebMechRead.Num(c, a, "fold_reach", 6))), done = 0;
            reserved.Clear();
            for (int r = 2; r <= reach && done < n; r++)
                for (int dy = -r; dy <= r && done < n; dy++)
                    for (int dx = -r; dx <= r && done < n; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var cell = ApexGeo.At(z, o.X + dx, o.Y + dy); var f = CreatureOn(actor, cell);
                        if (f == null || !QebWorld.Ally(actor, f) || f.IsPlayer() && f != actor || !Seeable(actor, cell)) continue;
                        var dest = NearestFree(f, o, 2, o, reserved, false); if (dest == null) { done = n; break; }
                        reserved.Add(dest);
                        if (Teleport(c, f, dest, false) == null) { done++; if (!c.Friends.Contains(f)) c.Friends.Add(f); }
                    }
            reserved.Clear();
            if (done == 0) return Fail(c, "no ally is within reach of the fold.");
            if (c.AtomIndex == 0) c.Message = c.Label + ": " + done + " " + (done == 1 ? "ally folds" : "allies fold") + " to your side.";
            return done;
        }

        // ============================================== fold-other ==============================================
        static readonly string[] OtherReachKeys = { "relocate_radius", "dest_radius", "range" };
        static readonly string[] DcKeys = { "dc" };
        static bool NoSave(string s) { return s == null || s.StartsWith("none", StringComparison.OrdinalIgnoreCase); }
        static int Dc(QebMechContext c, QebMechAtom a) { return QebMechRead.First(c, a, DcKeys, 13 + c.Stage) + QebScale.DcBonus(c.Rank); }
        static string OtherDestCheck(QebMechContext c, GameObject target, Cell from, Cell dest, int radius, bool hazardOk)
        {
            if (dest == null) return "choose a cell.";
            if (ApexGeo.Dist(from, dest) > radius) return "choose a cell within " + radius + " of where it stands.";
            if (!Seeable(c.Actor, dest)) return "choose a cell you can see.";
            return DestRefusal(target, dest, from.ParentZone, hazardOk);
        }
        internal static int FoldOther(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null) || LawPhase(c) || c.Phase == QebMechPhase.Passive) return 0;
            int radius = Math.Max(1, Math.Min(10, QebMechRead.First(c, a, OtherReachKeys, 3)));
            if (c.Facts != null) { int slo, shi; QebMechRead.Range(c, a, "damage", out slo, out shi); return c.Note("reach", radius, "damage", c.Span(slo, shi), "dc", NoSave(c.Str(a, "save", null)) ? 0 : Dc(c, a)); }
            var t = c.Target ?? (c.Foes.Count > 0 ? c.Foes[0] : null);
            if (t == null || t == actor || !ApexCombat.Alive(t)) return Fail(c, "choose a creature.");
            var from = t.CurrentCell; bool hostile = !QebWorld.Ally(actor, t), hazardOk = c.Policy == QebPolicy.Indiscriminate;
            if (hostile && (QebWorld.Protected(t, false) || !Physics.IsMoveable(t, true) || (t.IsImportant() && c.Policy != QebPolicy.Precise)))
                return Fail(c, "it cannot be moved.");
            string mode = c.Str(a, "dest", null);
            Cell dest = null;
            if (c.Tech.Geometry == QebMechGeo.Pair && c.Second != null) dest = c.Second;
            else if (mode != "caster" && actor.IsPlayer() && c.Phase == QebMechPhase.Cast)
            {
                var ctx = c; var who = t; var at = from;
                dest = PickCell(c, c.Label + ": where it falls out", ApexGeo.Dist(c.Origin, from) + radius, cur => OtherDestCheck(ctx, who, at, cur, radius, hazardOk));
                if (dest == null) { c.Reason = "you let the fold go."; return -1; }
            }
            else dest = NearestFree(t, c.Origin, Math.Max(1, radius), c.Origin, null, hazardOk);   // beside the caster
            if (dest == null) return Fail(c, "there is nowhere to put it.");
            bool chosen = dest == c.Second || (mode != "caster" && actor.IsPlayer() && c.Phase == QebMechPhase.Cast);
            string bad = chosen ? OtherDestCheck(c, t, from, dest, radius, hazardOk) : DestRefusal(t, dest, from.ParentZone, hazardOk);
            if (bad != null) return Fail(c, bad);
            // Save: kept in place and the shear is halved (the strike rider then skips it).
            string save = c.Str(a, "save", null);
            if (hostile && !NoSave(save) && c.Charge(QebCharge.Effects) && LawCombat.Save(actor, t, save, Dc(c, a), c.Label))
            {
                int lo, hi;
                if (QebMechRead.Range(c, a, "damage", out lo, out hi)) c.Strike(t, c.DamageType(a), Math.Max(1, c.Roll(lo, hi) / 2), c.Pen(4));
                c.Foes.Remove(t);
                if (c.AtomIndex == 0) c.Message = c.Label + ": it holds its ground.";
                return 0;
            }
            string why = Teleport(c, t, dest, hostile); if (why != null) return Fail(c, why);
            if (c.AtomIndex == 0) c.Message = c.Label + ": the floor folds under it.";
            return 1;
        }

        // ================================================= swap =================================================
        static GameObject Partner(QebMechContext c, QebMechAtom a, Cell cursor, out string why)
        {
            why = null; var actor = c.Actor; string kind = c.Str(a, "partner", "creature");
            var p = cursor == null ? null : CreatureOn(actor, cursor);
            if (p == null && c.Target != null && c.Target != actor) p = c.Target;
            if (p == null) { why = "choose a creature to trade places with."; return null; }
            if (kind == "drone" && !(QebSpawnFactory.IsOwn(actor, p) && QebSpawnFactory.Group(p) == "drones")) { why = "choose one of your own drones."; return null; }
            if (kind == "projection")
            {
                bool own = (QebSpawnFactory.IsOwn(actor, p) && p.GetStringProperty(QebSoulModule.ProjProp) != null)
                    || string.Equals(p.GetStringProperty("qeb.projection.owner"), actor.ID, StringComparison.Ordinal);
                if (!own) { why = "choose your own projection."; return null; }
                if (actor.IsPlayer() && !actor.IsOriginalPlayerBody()) { why = "you are not in your own body."; return null; }   // G-ORIG
            }
            int range = QebMechRead.Num(c, a, "range_by_rank", -1);
            if (range == 0) { why = "you cannot trade places yet."; return null; }
            if (range > 0 && c.Origin != null && p.CurrentCell != null && ApexGeo.Dist(c.Origin, p.CurrentCell) > range) { why = "choose a partner within " + range + "."; return null; }
            return p;
        }
        internal static string SwapRefusal(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0) return null; string why; Partner(c, a, cursor, out why); return why ?? Anchored(c.Actor);
        }
        internal static int Swap(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null) || LawPhase(c) || c.Phase == QebMechPhase.Passive) return 0;
            if (c.Facts != null) { int near = QebMechRead.Num(c, a, "range_by_rank", -1); return c.Note("reach", near > 0 ? near : c.Range, "cooldown", Math.Max(0, QebMechRead.Num(c, a, "cooldown_by_rank", -1))); }
            string why; var p = Partner(c, a, c.Cursor, out why); if (p == null) return Fail(c, why);
            bool involuntary = !QebWorld.Ally(actor, p) && !QebSpawnFactory.IsOwn(actor, p);
            why = Swap(c, actor, p, involuntary); if (why != null) return Fail(c, why);
            if (!c.Friends.Contains(actor)) c.Friends.Add(actor);
            if (!involuntary && !c.Friends.Contains(p)) c.Friends.Add(p);
            int cd = QebMechRead.Num(c, a, "cooldown_by_rank", -1); if (cd > 0 && c.AtomIndex == 0) c.Cooldown = cd;
            if (c.AtomIndex == 0) c.Message = c.Label + ": you trade places.";
            return 1;
        }

        // =============================================== relocate ===============================================
        // Deterministic plan shared by the preview and the resolution: movers sorted by (distance to centre, y, x),
        // each assigned the nearest valid cell to its ideal point with already-assigned cells reserved.
        static readonly List<GameObject> order = new List<GameObject>(48), probe = new List<GameObject>(48);
        static readonly List<Cell> plan = new List<Cell>(48);
        static readonly string[] RelocCapKeys = { "count_cap", "cap_targets", "targets", "max_targets" };
        static readonly string[] PointKeys = { "court_point_range", "gather_radius" };
        static string Mode(QebMechContext c, QebMechAtom a) { return c.Str(a, "mode", "gather"); }
        static Cell Centre(QebMechContext c, Cell cursor)
        {
            var t = c.Tech;
            if (t.Geometry == QebMechGeo.Target || t.Geometry == QebMechGeo.Cell || t.Geometry == QebMechGeo.Pair) return cursor ?? c.Origin;
            if (LawPhase(c) || t.SelfCentred) return c.Shape != null && c.Shape.Center != null ? c.Shape.Center : c.Origin;
            return c.Shape != null && c.Shape.Center != null ? c.Shape.Center : cursor ?? c.Origin;
        }
        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
        // Ideal point for a mover at p (before the nearest-valid search).
        static Cell Ideal(string mode, Cell centre, Cell axis, Cell p, int radius)
        {
            var z = centre.ParentZone; int dx = p.X - centre.X, dy = p.Y - centre.Y, x, y;
            switch (mode)
            {
                case "antipode": x = centre.X - dx; y = centre.Y - dy; break;
                case "mirror":
                    {
                        int ax = axis == null ? 0 : axis.X - centre.X, ay = axis == null ? 0 : axis.Y - centre.Y;
                        if (ax == 0 && ay == 0) { x = centre.X - dx; y = centre.Y - dy; break; }
                        double len2 = ax * ax + ay * ay, dot = (dx * ax + dy * ay) / len2;
                        x = centre.X + (int)Math.Round(2 * dot * ax - dx); y = centre.Y + (int)Math.Round(2 * dot * ay - dy);
                    }
                    break;
                case "rotate": x = centre.X - dy; y = centre.Y + dx; break;
                case "scatter":
                    {
                        int d = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
                        x = centre.X + (int)Math.Round((double)dx * radius / d); y = centre.Y + (int)Math.Round((double)dy * radius / d);
                    }
                    break;
                default: return centre;   // gather / convene / compaction / throat: toward the point
            }
            return ApexGeo.At(z, Clamp(x, 0, z.Width - 1), Clamp(y, 0, z.Height - 1));
        }
        static bool Toward(string mode) { return mode != "antipode" && mode != "mirror" && mode != "rotate" && mode != "scatter"; }
        static int Key(Cell centre, GameObject o) { var p = o.CurrentCell; return p == null ? int.MaxValue : ApexGeo.Dist(centre, p) * 10000 + p.Y * 100 + p.X; }
        static void Sort(List<GameObject> l, Cell centre)
        {
            for (int i = 1; i < l.Count; i++) { var o = l[i]; int k = Key(centre, o), j = i - 1; while (j >= 0 && Key(centre, l[j]) > k) { l[j + 1] = l[j]; j--; } l[j + 1] = o; }
        }
        static bool Movable(QebMechContext c, GameObject o)
        {
            var actor = c.Actor;
            if (o == null || o == actor || !ApexCombat.Alive(o) || QebSpawnFactory.IsOwn(actor, o) || QebWorld.Ally(actor, o)) return false;
            if (QebWorld.Protected(o, false) || !Physics.IsMoveable(o, true)) return false;
            return !o.IsImportant() || c.Policy == QebPolicy.Precise;
        }
        // Fills plan (parallel to movers) with destinations (null = no valid cell). Pure.
        static void Plan(QebMechContext c, QebMechAtom a, List<GameObject> movers, Cell centre, Cell axis)
        {
            plan.Clear(); string mode = Mode(c, a); bool toward = Toward(mode), hazardOk = c.Policy == QebPolicy.Indiscriminate;
            int radius = Math.Max(1, c.Radius > 0 ? c.Radius : 4);
            for (int i = 0; i < movers.Count; i++)
            {
                var m = movers[i]; var p = m.CurrentCell; Cell dest = null;
                if (p != null)
                {
                    var ideal = Ideal(mode, centre, axis, p, radius);
                    dest = toward ? NearestFree(m, ideal, Math.Max(1, ApexGeo.Dist(ideal, p) - 1), ideal, plan, hazardOk)
                                  : NearestFree(m, ideal, 3, null, plan, hazardOk);
                    if (dest != null && toward && ApexGeo.Dist(dest, centre) >= ApexGeo.Dist(p, centre)) dest = null;   // never pushed outward by a gather
                }
                plan.Add(dest);
            }
        }
        static int RelocCap(QebMechContext c, QebMechAtom a) { return Math.Max(1, Math.Min(48, QebMechRead.First(c, a, RelocCapKeys, c.Cap))); }
        internal static ApexShape RelocShape(QebMechContext c, Cell cursor)
        {
            var a = c.Tech.Atoms[0]; cursor = cursor ?? c.Origin;
            var s = QebMechanics.DefaultShape(c, cursor);
            var centre = Centre(c, cursor);
            // Target/cell convene rows: the court gathers creatures around the chosen point (Gather reads the shape).
            if (c.Tech.Geometry == QebMechGeo.Target || c.Tech.Geometry == QebMechGeo.Cell)
            {
                int r = Math.Max(1, Math.Min(8, QebMechRead.First(c, a, PointKeys, 3))), cap = RelocCap(c, a), n = 0;
                for (int d = 1; d <= r && n < cap; d++)
                    for (int dy = -d; dy <= d && n < cap; dy++)
                        for (int dx = -d; dx <= d && n < cap; dx++)
                        {
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != d) continue;
                            var cell = ApexGeo.At(cursor.ParentZone, cursor.X + dx, cursor.Y + dy); var o = CreatureOn(c.Actor, cell);
                            if (o != null && Movable(c, o) && ApexGeo.Clear(cursor, cell) && QebWorld.Affects(c.Actor, o, QebWorld.AreaPolicy(c.Policy))) { s.Add(cell, ApexShape.Main); n++; }
                        }
            }
            // Destination overlay (the preview shows each destination).
            probe.Clear(); ApexCombat.AffectedInto(c.Actor, s, RelocCap(c, a), QebWorld.AreaPolicy(c.Policy), probe);
            for (int i = probe.Count - 1; i >= 0; i--) if (!Movable(c, probe[i])) probe.RemoveAt(i);
            while (probe.Count > 8) probe.RemoveAt(probe.Count - 1);   // one beat's relocations
            Sort(probe, centre); Plan(c, a, probe, centre, cursor);
            for (int i = 0; i < plan.Count; i++) if (plan[i] != null) s.Add(plan[i], ApexShape.Node);
            probe.Clear(); plan.Clear();
            return s;
        }
        internal static int Relocate(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null) || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            if (c.Facts != null) return c.Note("count", RelocCap(c, a), "dc", NoSave(c.Str(a, "save", null)) ? 0 : Dc(c, a));
            bool law = LawPhase(c); var centre = Centre(c, c.Cursor); if (centre == null) return 0;
            var src = c.Victims; order.Clear(); int cap = RelocCap(c, a);
            for (int i = 0; i < src.Count && order.Count < cap; i++) if (Movable(c, src[i])) order.Add(src[i]);
            if (order.Count == 0) { order.Clear(); return Fail(c, "nothing here can be moved."); }
            Sort(order, centre);
            while (order.Count > Math.Max(0, c.Budget.Relocations)) order.RemoveAt(order.Count - 1);
            Plan(c, a, order, centre, c.Cursor);
            string save = c.Str(a, "save", null); bool saves = !NoSave(save); int dc = Dc(c, a), moved = 0;
            for (int i = 0; i < order.Count; i++)
            {
                var m = order[i]; var dest = plan[i]; if (dest == null || !ApexCombat.Alive(m)) continue;
                if (law && !QebMechanics.Gate(actor, QebMechanics.KMove, m, 1)) continue;   // once per creature per turn (G-LEDGER)
                if (saves && c.Charge(QebCharge.Effects) && LawCombat.Save(actor, m, save, dc, c.Label)) continue;
                if (DestRefusal(m, dest, centre.ParentZone, c.Policy == QebPolicy.Indiscriminate) != null) continue;   // world changed under the plan
                if (Teleport(c, m, dest, true) == null) moved++;
                if (!QebWorld.Can(QebCharge.Relocations, c.Budget, c.Zone)) break;
            }
            order.Clear(); plan.Clear();
            if (moved == 0 && !law) return Fail(c, "nothing would fold.");
            if (c.AtomIndex == 0 && !law) c.Message = c.Label + ": " + moved + " moved.";
            return moved;
        }

        // ================================================= leap =================================================
        static readonly string[] LengthKeys = { "line_length", "length", "range", "reach" };
        static readonly string[] BonusKeys = { "bonus", "bite_bonus" };
        static readonly string[] PenKeys = { "pen_bonus" };
        static string LeapMode(QebMechContext c, QebMechAtom a)
        {
            string m = c.Str(a, "mode", null); if (m == "lunge" || m == "hop" || m == "dive") return m;
            if (a.Raw == "dragon.dive") return "dive";
            if (a.Raw == "kirin.cloudstep") return "hop";
            return c.Tech.Geometry == QebMechGeo.Line ? "lunge" : "hop";
        }
        static int LeapLength(QebMechContext c, QebMechAtom a) { return Math.Max(1, Math.Min(10, QebMechRead.First(c, a, LengthKeys, 3) + QebMechRead.StageSteps(c, a))); }
        static Cell PathCell(Cell o, double angle, int i)
        {
            return ApexGeo.At(o.ParentZone, o.X + (int)Math.Round(Math.Cos(angle) * i), o.Y + (int)Math.Round(Math.Sin(angle) * i));
        }
        static double Angle(Cell o, Cell cursor) { return Math.Atan2(cursor.Y - o.Y, cursor.X - o.X); }
        // Lunge walk (pure): last free cell reached and the first hostile met on the line (or null).
        static Cell LungeEnd(QebMechContext c, Cell o, Cell cursor, int len, out GameObject foe)
        {
            foe = null; if (cursor == null || cursor == o) return o;
            double ang = Angle(o, cursor); Cell last = o, prev = null;
            for (int i = 1; i <= len; i++)
            {
                var cell = PathCell(o, ang, i); if (cell == null || cell == prev) continue; prev = cell;
                var who = CreatureOn(c.Actor, cell);
                if (who != null) { if (QebWorld.Hostile(c.Actor, who) && QebWorld.Affects(c.Actor, who, QebWorld.AreaPolicy(c.Policy))) foe = who; break; }
                if (cell.IsSolidFor(c.Actor) || !cell.IsEmptyFor(c.Actor) || Hazard(c.Actor, cell) || cell.HasObjectWithPart("Forcefield")) break;
                last = cell;
            }
            return last;
        }
        static Cell HopDest(QebMechContext c, Cell cursor)
        {
            if (cursor == null) return null;
            if (CreatureOn(c.Actor, cursor) != null) return NearestFree(c.Actor, cursor, 1, c.Origin, null, false);   // target rows: land beside it
            return cursor;
        }
        // One extra cell only when the hop is aimed at a creature (it lands beside it). An empty cell is the landing
        // cell itself and stays within the stated length (M7: the picker now accepts empty cells for this row).
        static int HopSlack(QebMechContext c, Cell cursor) { return c.Tech.Geometry == QebMechGeo.Target && CreatureOn(c.Actor, cursor) != null ? 1 : 0; }
        static string HopCheck(QebMechContext c, Cell dest, int len)
        {
            if (dest == null) return "there is no room to land.";
            if (ApexGeo.Dist(c.Origin, dest) > len) return "choose a cell within " + len + ".";
            if (!Seeable(c.Actor, dest)) return "choose a cell you can see.";
            return DestRefusal(c.Actor, dest, c.Origin.ParentZone, false);
        }
        internal static string LeapRefusal(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || cursor == null) return null;
            string mode = LeapMode(c, a); int len = LeapLength(c, a);
            if (mode == "dive" && !c.Actor.IsFlying) { mode = "lunge"; len = 3; }
            if (mode == "hop") return HopCheck(c, HopDest(c, cursor), len + HopSlack(c, cursor));
            GameObject foe; var end = LungeEnd(c, c.Origin, cursor, len, out foe);
            return end == c.Origin && foe == null ? "there is no room to lunge." : null;
        }
        internal static ApexShape LeapShape(QebMechContext c, Cell cursor)
        {
            var a = c.Tech.Atoms[0]; var o = c.Origin; cursor = cursor ?? o;
            string mode = LeapMode(c, a); int len = LeapLength(c, a);
            if (mode == "dive" && !c.Actor.IsFlying) { mode = "lunge"; len = 3; }
            var s = new ApexShape(o.ParentZone, len + 12);
            if (mode == "hop") { var d = HopDest(c, cursor); if (d != null) s.Add(d, ApexShape.Main); if (cursor != d) s.Add(cursor, ApexShape.Node); return s; }
            if (cursor == o) return s;
            ApexGeo.Ray(s, o, Angle(o, cursor), len, ApexShape.Main);
            if (mode == "dive")
            {
                GameObject foe; var end = LungeEnd(c, o, cursor, len, out foe);
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if (dx != 0 || dy != 0) s.Add(ApexGeo.At(o.ParentZone, end.X + dx, end.Y + dy), ApexShape.Node);
            }
            return s;
        }
        static int WeaponDamage(QebMechContext c, QebMechAtom a)
        {
            string dice = null;
            try { var w = c.Actor.Body == null ? null : c.Actor.Body.GetMainWeapon(); var mw = w == null ? null : w.GetPart<MeleeWeapon>(); if (mw != null) dice = mw.BaseDamage; } catch { }
            int dmg = 0;
            try { dmg = string.IsNullOrEmpty(dice) ? Stat.Random(1, 4) : Stat.Roll(dice); } catch { dmg = Stat.Random(1, 4); }
            for (int i = 0; i < BonusKeys.Length; i++)
            {
                string b = c.Str(a, BonusKeys[i], null); if (b == null) continue;
                try { dmg += b.IndexOf('d') > 0 ? Stat.Roll(b) : Math.Max(0, QebMechRead.Num(c, a, BonusKeys[i], 0)); } catch { }
                break;
            }
            return Math.Max(1, dmg + c.G);
        }
        static int StrikeOne(QebMechContext c, QebMechAtom a, GameObject foe, int pct)
        {
            int lo, hi, amount = QebMechRead.Range(c, a, "damage", out lo, out hi) ? c.Roll(lo, hi) : WeaponDamage(c, a);
            amount = Math.Max(1, amount * pct / 100);
            string save = c.Str(a, "save", null), effect = c.Str(a, "save_effect", null);
            if (!NoSave(save) && effect != null && effect.IndexOf("half", StringComparison.OrdinalIgnoreCase) >= 0 && LawCombat.Save(c.Actor, foe, save, Dc(c, a), c.Label))
                amount = Math.Max(1, amount / 2);
            return c.Strike(foe, c.DamageType(a), amount, c.Pen(3 + Math.Max(0, QebMechRead.First(c, a, PenKeys, 0))));
        }
        internal static int Leap(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; var o = c.Origin; if (c.Facts == null && (actor == null || o == null) || LawPhase(c) || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            string mode = LeapMode(c, a); int len = LeapLength(c, a), pct = 100;
            if (c.Facts != null) { int dlo, dhi; QebMechRead.Range(c, a, "damage", out dlo, out dhi); return c.Note("cells", len, "damage", mode == "hop" ? new QebSpan(0, 0) : c.Span(dlo, dhi)); }
            if (mode == "dive" && !actor.IsFlying) { mode = "lunge"; len = 3; pct = 75; }   // ground fallback: lunge 3 cells, -25%
            var cursor = c.Cursor ?? o;
            if (mode == "hop")
            {
                var dest = HopDest(c, cursor); string why = HopCheck(c, dest, len + HopSlack(c, cursor)); if (why != null) return Fail(c, why);
                if (!c.Charge(QebCharge.Relocations)) return Fail(c, "the leap is spent for now.");
                var from = actor.CurrentCell;
                if (!actor.DirectMoveTo(dest, 0, Forced: false, IgnoreCombat: true) || actor.CurrentCell != dest) return Fail(c, "you cannot land there.");
                if (c.Str(a, "landing", null) != null && c.Str(a, "landing", "").IndexOf("print", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string r; QebSpawnFactory.Create(actor, "hoofprint", from, 3, c.Policy, ref c.Budget, out r, c.Tech.Id);
                    QebSpawnFactory.Create(actor, "hoofprint", dest, 3, c.Policy, ref c.Budget, out r, c.Tech.Id);
                }
                if (c.AtomIndex == 0) c.Message = c.Label + ": you leap " + ApexGeo.Dist(from, dest) + " cells.";
                return 1;
            }
            GameObject foe; var end = LungeEnd(c, o, cursor, len, out foe);
            if (end == o && foe == null) return Fail(c, "there is no room to lunge.");
            if (end != o)
            {
                if (!c.Charge(QebCharge.Relocations)) return Fail(c, "the leap is spent for now.");
                double ang = Angle(o, cursor); Cell prev = null;
                for (int i = 1; i <= len && actor.CurrentCell != end; i++)
                {
                    var step = PathCell(o, ang, i); if (step == null || step == prev) continue; prev = step;
                    if (!actor.DirectMoveTo(step, 0, Forced: false, IgnoreCombat: true) || actor.CurrentCell != step) break;   // stops at the first obstruction
                    if (step == end) break;
                }
            }
            // The leap's own strike replaces the separate strike rider (no double hit): Foes are cleared, Struck carries on.
            c.Foes.Clear();
            int n = 0; var here = actor.CurrentCell;
            if (mode == "dive")
            {
                for (int dy = -1; dy <= 1 && here != null; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue; var h = CreatureOn(actor, ApexGeo.At(here.ParentZone, here.X + dx, here.Y + dy));
                        if (h != null && QebWorld.Affects(actor, h, QebWorld.AreaPolicy(c.Policy)) && StrikeOne(c, a, h, pct) > 0) n++;
                    }
            }
            else if (foe != null && here != null && foe.CurrentCell != null && ApexGeo.Dist(here, foe.CurrentCell) <= 1 && StrikeOne(c, a, foe, pct) > 0) n++;
            if (n > 0) QebReserves.NoteBite(actor, c.Tech.Params.At("pearl_on_hit", c.Stage, 0));
            if (c.AtomIndex == 0) c.Message = c.Label + (n > 0 ? ": you strike " + n + "." : ": you lunge " + ApexGeo.Dist(o, here ?? o) + " cells.");
            return Math.Max(1, n);
        }

        // ================================================= lift =================================================
        static readonly string[] LiftTurnKeys = { "turns", "lift_turns", "flight_turns" };
        static readonly string[] MoveKeys = { "move_cells", "lift_cells" };
        internal static int Lift(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (c.Facts == null && (actor == null || c.Origin == null) || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            int turns = Math.Max(1, Math.Min(10, QebMechRead.First(c, a, LiftTurnKeys, 2))), move = Math.Max(0, Math.Min(10, QebMechRead.First(c, a, MoveKeys, 0)));
            if (c.Facts != null) return c.Note("turns", turns, "cells", move);
            bool law = LawPhase(c); int n = 0;
            // Single-target rows (target / ally / pair): one creature, optionally carried up to move_cells.
            if (!law && (c.Tech.Geometry == QebMechGeo.Target || c.Tech.Geometry == QebMechGeo.Ally || c.Tech.Geometry == QebMechGeo.Pair || c.Tech.Geometry == QebMechGeo.Self))
            {
                var t = c.Target ?? (c.Friends.Count > 0 ? c.Friends[0] : actor);
                if (t == null || !ApexCombat.Alive(t) || !QebWorld.Ally(actor, t)) return Fail(c, "choose an ally (or yourself).");
                if (move > 0)
                {
                    var from = t.CurrentCell; Cell dest = null;
                    if (c.Tech.Geometry == QebMechGeo.Pair && c.Second != null) dest = c.Second;
                    else if (actor.IsPlayer() && c.Phase == QebMechPhase.Cast)
                    {
                        var who = t; var ctx = c;
                        dest = PickCell(c, c.Label + ": carry " + (t == actor ? "yourself" : "them") + " to", ApexGeo.Dist(c.Origin, from) + move,
                            cur => cur == null ? "choose a cell." : ApexGeo.Dist(from, cur) > move ? "choose a cell within " + move + " of them." : !cur.IsVisible() ? "choose a visible cell." : DestRefusal(who, cur, from.ParentZone, false));
                        if (dest == null) { c.Reason = "you let the lift go."; return -1; }
                    }
                    if (dest != null) { string why = Teleport(c, t, dest, false); if (why != null) return Fail(c, why); }
                }
                if (Raise(t, actor, c.Label, turns)) n++;
                if (!c.Friends.Contains(t)) c.Friends.Add(t);
                if (c.AtomIndex == 0) c.Message = c.Label + ": " + (t == actor ? "you rise" : "they rise") + " on the wind.";
                return Math.Max(1, n);
            }
            var f = c.Friends; int cap = Math.Max(1, c.Cap);
            for (int i = 0; i < f.Count && n < cap; i++) { if (!c.Charge(QebCharge.Effects)) break; if (Raise(f[i], actor, c.Label, turns)) n++; }
            return n;
        }
        // Flight for `turns` through a QEB flight source part; creatures that already fly (or have their own flight
        // source) are skipped so the native per-source Flying bookkeeping is never shared.
        public static bool Raise(GameObject t, GameObject caster, string label, int turns)
        {
            if (t == null || !ApexCombat.Alive(t)) return false;
            var existing = t.GetPart<QebMechLift>();
            if (existing != null) { existing.TurnsLeft = Math.Max(existing.TurnsLeft, turns); return true; }
            if (t.IsFlying || t.GetFirstFlightSourcePart() != null || !Flight.EnvironmentAllowsFlight(t)) return false;
            var p = new QebMechLift { TurnsLeft = turns, CasterID = caster == null ? "" : caster.ID, Source = label ?? "" };
            t.AddPart(p);
            if (!Flight.StartFlying(t, t, p)) { t.RemovePart(p); return false; }
            return true;
        }
        internal static void OnEvolve(GameObject o) { var p = o == null ? null : o.GetPart<QebMechLift>(); if (p != null) p.Land(true); }
    }

    public sealed class QebMechanicsMoveModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("fold", QebMove.Fold, QebMechFlags.Moves | QebMechFlags.Beneficial | QebMechFlags.Notes, QebMove.FoldShape, QebMove.FoldRefusal);
            QebMechanics.Register("fold-other", QebMove.FoldOther, QebMechFlags.Moves | QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("swap", QebMove.Swap, QebMechFlags.Moves | QebMechFlags.Notes, null, QebMove.SwapRefusal);
            QebMechanics.Register("relocate", QebMove.Relocate, QebMechFlags.Moves | QebMechFlags.Harmful | QebMechFlags.Notes, QebMove.RelocShape);
            QebMechanics.Register("leap", QebMove.Leap, QebMechFlags.Moves | QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes, QebMove.LeapShape, QebMove.LeapRefusal);
            QebMechanics.Register("lift", QebMove.Lift, QebMechFlags.Moves | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.AddHook(QebMechHookKind.Evolve, QebMove.OnEvolve);
        }
    }
}

namespace XRL.World.Parts
{
    using QudEvolutionBenchmark;

    // lift (section 4.7): a short QEB flight source. Lands through the native Flight.StopFlying path (Gravitate) after
    // moving off a pit or deep liquid to the nearest safe cell. New class (save-safe); removes itself when done.
    [Serializable]
    public class QebMechLift : IPart, IFlightSource
    {
        public int Schema = 1;
        public int TurnsLeft;
        public bool Flying;
        public Guid Ability = Guid.Empty;
        public string CasterID = "", Source = "";
        [NonSerialized] bool landing;
        public int FlightLevel { get { return 1; } }
        public int FlightBaseFallChance { get { return 0; } }
        public bool FlightRequiresOngoingEffort { get { return false; } }
        public string FlightEvent { get { return "qeb.cmd.lift"; } }
        public string FlightActivatedAbilityClass { get { return "Monster"; } }
        public string FlightSourceDescription { get { return string.IsNullOrEmpty(Source) ? "a lifting wind" : Source; } }
        public bool FlightFlying { get { return Flying; } set { Flying = value; } }
        public Guid FlightActivatedAbilityID { get { return Ability; } set { Ability = value; } }

        public override bool WantTurnTick() { return true; }
        public override void TurnTick(long TimeTick, int Amount)
        {
            try
            {
                var o = ParentObject; if (o == null) return;
                if (Flying && !o.HasEffect<Flying>()) Flying = false;   // knocked down by something else
                TurnsLeft -= Math.Max(1, Amount);
                if (TurnsLeft <= 0 || !Flying) Land(false);
            }
            catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB lift tick failed: " + e.Message); }
        }
        // Safe landing, then the native flight end, then the part removes itself.
        public void Land(bool silent)
        {
            var o = ParentObject; if (o == null || landing) return;
            landing = true;
            try
            {
                var cell = o.CurrentCell;
                if (Flying && cell != null && QebMove.Hazard(o, cell, false))
                {
                    var z = cell.ParentZone; Cell safe = null;
                    for (int r = 1; r <= 6 && safe == null; r++)
                        for (int dy = -r; dy <= r && safe == null; dy++)
                            for (int dx = -r; dx <= r && safe == null; dx++)
                            {
                                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                                var c = ApexGeo.At(z, cell.X + dx, cell.Y + dy);
                                if (c != null && !c.IsSolidFor(o) && c.IsEmptyFor(o) && !QebMove.HasCreature(c, o) && !QebMove.Hazard(o, c, false)) safe = c;
                            }
                    if (safe != null) QebMove.Revert(o, safe);
                }
                if (Flying) Flight.StopFlying(o, o, this, Silent: silent);
                Flying = false;
                o.RemovePart(this);
            }
            finally { landing = false; }
        }
        public override void Remove()
        {
            if (Flying && !landing && ParentObject != null) { Flying = false; try { Flight.StopFlying(ParentObject, ParentObject, this, Silent: true); } catch { } }
            base.Remove();
        }
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == EnteredCellEvent.ID || ID == ObjectStoppedFlyingEvent.ID || ID == ReplicaCreatedEvent.ID || base.WantEvent(ID, cascade);
        }
        public override bool HandleEvent(EnteredCellEvent e) { if (Flying && !landing) Flight.CheckFlight(ParentObject, ParentObject, this); return base.HandleEvent(e); }
        public override bool HandleEvent(ObjectStoppedFlyingEvent e) { if (!landing) Flight.SyncFlying(ParentObject, ParentObject, this); return base.HandleEvent(e); }
        public override bool HandleEvent(ReplicaCreatedEvent E)
        {
            if (E.Object == ParentObject) { if (Flying) { Flying = false; try { Flight.StopFlying(ParentObject, ParentObject, this, Silent: true); } catch { } } E.WantToRemove(this); }
            return base.HandleEvent(E);
        }
    }
}
