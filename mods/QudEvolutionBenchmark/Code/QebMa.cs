using System;
using System.Collections.Generic;
using System.Text;
using System.Xml;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.Rules;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;

// v0.9.2 Spiritual Martial Arts: the actor-aware engine. Nothing here is specific to the player: an NPC cultivator (a later milestone) calls the same Eligibility / Plan / Execute.
// Player-only parts (popups, the aiming picker, messages) live in QebMaUi and are reached only when the actor is the player and no aim was supplied.
//
// A cast has three phases, exactly like the rest of the mod (QebSafeFx):
//   1. VALIDATION  - Eligibility and Plan. Pure: no state changes. A refusal or a cancelled aim spends nothing.
//   2. COMMIT      - Run.Commit() is called immediately before the first gameplay mutation of the handler. From that moment the cast is paid for exactly once, whatever happens next
//                    (a handler exception is logged and swallowed: nothing is re-run, refunded or doubled).
//   3. PRESENTATION- QebSafeFx.Post only.
// REALM SCALING happens once: every damage packet is dealt through QebWorld.Strike with the caster as Attacker, so QebCultivation's AttackerDealingDamage / BeforeApplyDamage hooks apply the
// realm ratio to it. Techniques never multiply their own damage by a realm factor (the Stats() amount is level, family, grade, mastery and element only).
namespace QudEvolutionBenchmark
{
    public sealed class QebMaPlan
    {
        public string Refusal;                                  // null when the plan is valid
        public QebMaTech Tech; public QebMaStats S; public QebMaCtx Ctx;
        public Cell Origin, Aim, Dest;                          // Dest: where a mover ends
        public ApexShape Shape; public readonly List<GameObject> Targets = new List<GameObject>();
        public static QebMaPlan Refuse(string why) { return new QebMaPlan { Refusal = why }; }
    }
    public sealed class QebMaRun
    {
        public bool Committed, Effective; public string Message; public int Hits; public readonly List<GameObject> Struck = new List<GameObject>();
        public void Commit() { Committed = true; }
    }

    [HasModSensitiveStaticCache]
    public static class QebMa
    {
        public const string OptionId = "OptionQebSpiritualMartialArts", CastPrefix = "QebMaCast.", OpenCommand = "QebMaOpen", Category = "Spiritual Martial Arts";
        static QebMaModel model; static string loadError;
        [ModSensitiveCacheInit] public static void Reset() { model = null; loadError = null; }
        public static QebMaModel Model
        {
            get
            {
                if (model == null)
                {
                    try
                    {
                        var doc = QebXml.Load("qebMartial"); var root = doc.DocumentElement; QebXml.Check(root, "grade"); QebXml.Check(root, "mastery"); QebXml.Check(root, "element");
                        QebXml.Check(root, "family", "Id", "Cat"); QebXml.Check(root, "tech", "Id", "Cat"); model = QebMaModel.Parse(doc);
                    }
                    catch (Exception x) { loadError = x.Message; MetricsManager.LogError("QebMa.Load: " + x); throw; }
                }
                return model;
            }
        }
        public static string LoadError { get { return loadError; } }
        public static bool Enabled() { try { return QebCv.Enabled() && string.Equals(Options.GetOption(OptionId, "Yes"), "Yes", StringComparison.OrdinalIgnoreCase); } catch (Exception) { return true; } }
        public static string Command(string id) { return CastPrefix + id; }
        public static string IdOf(string command) { return command != null && command.StartsWith(CastPrefix, StringComparison.Ordinal) ? command.Substring(CastPrefix.Length) : null; }

        // ------------------------------------------------------------------ actors
        public static QebMartial Of(GameObject actor) { return actor == null || !QebCv.IsCultivator(actor) ? null : actor.RequirePart<QebMartial>(); }
        public static QebMartial Peek(GameObject actor) { return actor == null ? null : actor.GetPart<QebMartial>(); }
        public static bool Adjacent(GameObject a, GameObject b) { var ca = a == null ? null : a.CurrentCell; var cb = b == null ? null : b.CurrentCell; return ca != null && cb != null && ca.ParentZone == cb.ParentZone && ApexGeo.Dist(ca, cb) <= 1; }
        public static bool GuardSlotBusy(GameObject o) { return o != null && (o.HasEffect<QebMaBarrier>() || o.HasEffect<QebMaStance>() || o.HasEffect<QebMaRiposte>() || o.GetEffect<QebBodyArt>() != null && o.GetEffect<QebBodyArt>().Kind == "bulwark"); }
        public static bool EvasionSlotBusy(GameObject o) { return o != null && (o.HasEffect<QebMaAfterimage>() || o.HasEffect<QebMaEvade>() || o.HasEffect<QebMaDeflect>()); }
        static int Major(GameObject a) { var cv = a == null ? null : a.GetPart<QebCultivation>(); return cv == null ? 0 : cv.Major; }      // spiritual: what a technique asks for

        public static QebMaCtx Context(GameObject actor)
        {
            var cv = actor.GetPart<QebCultivation>(); var sc = cv == null ? null : cv.ScriptureDef; var mart = Peek(actor);
            return new QebMaCtx { Stage = cv == null ? 0 : cv.Stage, Level = actor.Level, Capacity = cv == null ? 0 : cv.Capacity(), ScriptureElement = sc == null ? null : sc.Element };
        }
        /// <summary>A technique or the art of an artifact, by the id its effects carry.</summary>
        public static QebMaTech Named(string id) { return id != null && id.StartsWith("ars.", StringComparison.Ordinal) ? QebArs.Tech(id) : Model.Tech(id); }
        public static int MasteryOf(GameObject actor, QebMaTech t) { var m = Peek(actor); return m == null ? 0 : Model.MasteryStage(t.Grade, m.Points(t.Id)); }
        public static QebMaStats StatsFor(GameObject actor, QebMaTech t)
        {
            var c = Context(actor); c.Mastery = MasteryOf(actor, t); var s = QebMaMath.Stats(Model, t, c); double x = QebCvNpcWorld.CastPower(actor, c.Stage); if (x != 1) { s.Amount *= x; s.DotTotal *= x; } return s;
        }

        // ------------------------------------------------------------------ eligibility (pure)
        /// <summary>Why the actor cannot use this technique right now, or null. Never changes anything.</summary>
        public static string Eligibility(GameObject actor, QebMaTech t, bool checkCooldown = true)
        {
            if (actor == null || t == null) return "no technique.";
            if (!Enabled()) return "Spiritual Martial Arts is turned off in the options.";
            var cv = actor.GetPart<QebCultivation>(); var mart = Peek(actor);
            if (cv == null || !cv.Started || mart == null) return "you have not begun to cultivate.";
            if (!mart.Knows(t.Id)) return "you do not know this technique.";
            if (t.Sustained) return "it works by itself while it is in the loadout.";
            if (cv.Major < t.G.MinMajor) return "this technique needs the " + QebCvMath.RealmNames[t.G.MinMajor] + " realm.";
            var s = StatsFor(actor, t);
            if (cv.SE + 1e-9 < s.SE) return "not enough spiritual energy (" + (long)cv.SE + " of " + (long)s.SE + ").";
            if (checkCooldown)
            {
                // v0.9.3 (A3): a technique is used through its native activated ability, so only an EQUIPPED technique (one that has an ability and therefore a native cooldown) can be used - by the player
                // (who can only reach it through that ability) and by an NPC (whose fixed loadout is equipped once). An unequipped technique has no ability to cool down, which would make taking it off
                // and putting it back a way around its cooldown; the cooldown left on an unequipped technique is kept (Sync/Cd) and comes back with it.
                var g = mart.AbilityOf(t.Id);
                if (g == Guid.Empty) return "the technique is not in the loadout.";
                if (actor.IsActivatedAbilityCoolingDown(g)) return "the technique has not recovered yet.";
            }
            if (!ApexCombat.Alive(actor)) return "you cannot act.";
            return null;
        }

        // ------------------------------------------------------------------ movement safety
        public static string MoveRefusal(GameObject mover, Cell dest)
        {
            var z = mover == null || mover.CurrentCell == null ? null : mover.CurrentCell.ParentZone;
            if (z == null || z.IsWorldMap()) return "you cannot do that here.";
            string a = QebMove.Anchored(mover); if (a != null) return a;
            string r = QebMove.DestRefusal(mover, dest, z, false); if (r != null) return r;
            if (dest.X <= 0 || dest.Y <= 0 || dest.X >= z.Width - 1 || dest.Y >= z.Height - 1) return "that is too close to the edge of the area.";
            if (dest.HasObjectWithPart("StairsUp") || dest.HasObjectWithPart("StairsDown") || dest.HasObjectWithPart("QebRealmGate")) return "that is a threshold; techniques cannot carry you through it.";
            if (dest.HasObjectWithTag("Gate") || dest.HasObjectWithPart("Door") && !dest.IsPassable(mover)) return "that way is shut.";
            return null;
        }
        static bool PathOk(Cell a, Cell b) { return ApexGeo.Clear(a, b) && !QebMove.ForcefieldBetween(a, b); }

        // ------------------------------------------------------------------ planning (pure; the player preview draws exactly this)
        public static QebMaPlan Plan(GameObject actor, QebMaTech t, Cell aim)
        {
            var s = StatsFor(actor, t); var f = t.Fam; var o = actor.CurrentCell;
            if (o == null || o.ParentZone == null) return QebMaPlan.Refuse("you are nowhere.");
            var p = new QebMaPlan { Tech = t, S = s, Ctx = Context(actor), Origin = o, Aim = aim };
            var z = o.ParentZone;
            switch (f.Id)
            {
                case "barrier": case "stance": case "riposte": if (GuardSlotBusy(actor)) return QebMaPlan.Refuse("a guard technique is already active."); return p;
                case "ward": if (actor.HasEffect<QebMaWard>()) return QebMaPlan.Refuse("a ward is already active."); return p;
                case "mend": if (actor.HasEffect<QebMaMend>()) return QebMaPlan.Refuse("you are already mending."); if (actor.hitpoints >= actor.baseHitpoints) return QebMaPlan.Refuse("you are not wounded."); return p;
                case "afterimage": case "evade": case "deflect": if (EvasionSlotBusy(actor)) return QebMaPlan.Refuse("an evasive technique is already active."); return p;
                case "slip":
                    if (EvasionSlotBusy(actor)) return QebMaPlan.Refuse("an evasive technique is already active.");
                    p.Dest = SlipDest(actor, s.Range); if (p.Dest == null) return QebMaPlan.Refuse("there is nowhere safe to slip to."); return p;
            }
            if (aim == null || aim.ParentZone != z) return QebMaPlan.Refuse("choose a cell in this zone.");
            int dist = ApexGeo.Dist(o, aim);
            if (aim == o && f.Id != "burst" && f.Id != "descent") return QebMaPlan.Refuse("choose another cell.");
            if (dist > s.Range && f.Id != "pierce") return QebMaPlan.Refuse("that is out of reach (" + s.Range + " cells).");
            if (f.Id == "descent" && actor.HasEffect<QebMaPending>()) return QebMaPlan.Refuse("another technique is still gathering.");
            switch (f.Id)
            {
                case "bolt": case "lash": case "afflict": case "rend":
                case "arc":
                    {
                        if (!ApexGeo.Clear(o, aim)) return QebMaPlan.Refuse("there is no clear line.");
                        var tg = Foe(actor, aim); if (tg == null) return QebMaPlan.Refuse("no foe stands there.");
                        p.Shape = new ApexShape(z, 40); ApexGeo.Segment(p.Shape, o, aim, ApexShape.Main); p.Targets.Add(tg);
                        if (f.Id == "arc")
                        {
                            var ring = new ApexShape(z, 40); ApexGeo.Disk(ring, aim, s.Radius, ApexShape.Second);
                            foreach (var c in ring.Cells) { if (p.Targets.Count >= s.Targets) break; if (c == aim) continue; var x = Foe(actor, c); if (x != null && !p.Targets.Contains(x)) { p.Targets.Add(x); p.Shape.Add(c, ApexShape.Second); } }
                        }
                        return p;
                    }
                case "pierce":
                    {
                        p.Shape = new ApexShape(z, 40); ApexGeo.Ray(p.Shape, o, ApexGeo.Angle(o, aim), s.Range, ApexShape.Main);
                        foreach (var c in p.Shape.Cells) { if (p.Targets.Count >= s.Targets) break; var x = Foe(actor, c); if (x != null) p.Targets.Add(x); }
                        if (p.Targets.Count == 0) return QebMaPlan.Refuse("no foe stands in that line."); return p;
                    }
                case "burst": case "descent":
                    {
                        if (!ApexGeo.Clear(o, aim) && aim != o) return QebMaPlan.Refuse("there is no clear line.");
                        p.Shape = new ApexShape(z, 80); ApexGeo.Disk(p.Shape, aim, s.Radius, ApexShape.Main);
                        if (f.Id == "burst") { foreach (var c in p.Shape.Cells) { if (p.Targets.Count >= s.Targets) break; var x = Foe(actor, c); if (x != null) p.Targets.Add(x); } if (p.Targets.Count == 0) return QebMaPlan.Refuse("no foe stands in the blast."); }
                        return p;
                    }
                case "dash":
                    {
                        Cell last = null; var path = new ApexShape(z, 40); double ang = ApexGeo.Angle(o, aim);
                        for (int i = 1; i <= s.Range; i++)
                        {
                            var c = ApexGeo.Step(o, ang, i); if (c == null || c.ParentZone != z) break;
                            if (MoveRefusal(actor, c) != null) break; if (!PathOk(o, c)) break; last = c; path.Add(c, ApexShape.Main);
                        }
                        if (last == null) return QebMaPlan.Refuse("the way is blocked."); p.Dest = last; p.Shape = path; return p;
                    }
                case "charge":
                    {
                        var tg = Foe(actor, aim); if (tg == null) return QebMaPlan.Refuse("no foe stands there.");
                        if (dist < 2) return QebMaPlan.Refuse("the foe is already within reach.");
                        if (!PathOk(o, aim)) return QebMaPlan.Refuse("there is no clear line.");
                        Cell land = null; double ang = ApexGeo.Angle(o, aim); var path = new ApexShape(z, 40);
                        for (int i = 1; i < dist; i++) { var c = ApexGeo.Step(o, ang, i); if (c == null || c == aim) break; if (MoveRefusal(actor, c) != null) { break; } land = c; path.Add(c, ApexShape.Main); }
                        if (land == null || ApexGeo.Dist(land, aim) > 1) return QebMaPlan.Refuse("the way is blocked.");
                        p.Dest = land; p.Shape = path; p.Targets.Add(tg); return p;
                    }
                case "blink": case "leap":
                    {
                        // v0.9.3 (A2): blink used to accept any destination the PLAYER could see (Cell.IsVisible), so it crossed a see-through solid (a window, glass, a barred gate) and, for an NPC, checked
                        // the wrong viewer. Contract now: spatial techniques pass over creatures and low hazards but never through a solid structure; the route must be clear of solids and forcefields
                        // and the destination valid (MoveRefusal: zone edge, thresholds, realm gates, shut doors, hazards).
                        if (!ApexGeo.Clear(o, aim)) return QebMaPlan.Refuse("there is no clear line.");
                        string why = MoveRefusal(actor, aim); if (why != null) return QebMaPlan.Refuse(why);
                        if (QebMove.ForcefieldBetween(o, aim)) return QebMaPlan.Refuse("a forcefield bars the way.");
                        p.Dest = aim; p.Shape = new ApexShape(z, 40); ApexGeo.Segment(p.Shape, o, aim, ApexShape.Main); return p;
                    }
            }
            return QebMaPlan.Refuse("this technique cannot be used.");
        }
        /// <summary>A hostile creature the actor can see within ten cells: defences and movement count as an effective use (mastery) only then; otherwise they are practice.</summary>
        public static bool ThreatNear(GameObject actor)
        {
            try
            {
                var c = actor.CurrentCell; var z = c == null ? null : c.ParentZone; if (z == null) return false;
                var sh = new ApexShape(z, 400); ApexGeo.Disk(sh, c, 10, ApexShape.Main);
                foreach (var cell in sh.Cells) foreach (var x in ApexCombat.Creatures(cell, actor)) if (QebWorld.Hostile(actor, x) && !QebWorld.Ally(actor, x) && ApexCombat.Seen(actor, x)) return true;
            }
            catch (Exception) { }
            return false;
        }
        static GameObject Foe(GameObject actor, Cell c)
        {
            foreach (var x in ApexCombat.Creatures(c, actor)) if (QebWorld.Hostile(actor, x) && !QebWorld.Ally(actor, x) && !x.IsImportant() && ApexCombat.Seen(actor, x)) return x;
            return null;
        }
        static Cell SlipDest(GameObject actor, int range)
        {
            var o = actor.CurrentCell; var z = o.ParentZone; Cell best = null; int bestScore = -1; var foes = new List<Cell>();
            for (int fy = Math.Max(0, o.Y - 12); fy <= Math.Min(z.Height - 1, o.Y + 12); fy++) for (int fx = Math.Max(0, o.X - 12); fx <= Math.Min(z.Width - 1, o.X + 12); fx++) { var fc = z.GetCell(fx, fy); if (fc != null && Foe(actor, fc) != null) foes.Add(fc); }
            for (int dy = -range; dy <= range; dy++)
                for (int dx = -range; dx <= range; dx++)
                {
                    var c = ApexGeo.At(z, o.X + dx, o.Y + dy); if (c == null || c == o) continue;
                    if (MoveRefusal(actor, c) != null || !PathOk(o, c)) continue;
                    int near = 99;
                    foreach (var hc in foes) near = Math.Min(near, ApexGeo.Dist(c, hc));
                    int score = near * 10 + ApexGeo.Dist(o, c);
                    if (score > bestScore) { bestScore = score; best = c; }
                }
            return best;
        }

        // ------------------------------------------------------------------ execution
        /// <summary>Use a technique. aim == null: the player is asked where (cancel = free); an NPC supplies its aim. Returns true when the technique went off (and was paid for, once).</summary>
        public static bool Execute(GameObject actor, string techId, Cell aim, bool interactive = true)
        {
            var t = Model.Tech(techId); if (t == null || actor == null) return false;
            string why = Eligibility(actor, t);
            if (why != null) { ApexCombat.Note(actor, t.Name + ": " + why); return false; }
            var mart = Peek(actor);
            return Perform(actor, t, aim, interactive, "Physical Mutation", s => { var g = mart.AbilityOf(t.Id); if (g != Guid.Empty) actor.CooldownActivatedAbility(g, s.Cd); }, run => Award(actor, mart, t, run));
        }

        /// <summary>v0.9.5: aim, plan, resolve and the one payment, for a learned technique and for the art of an artifact alike. The caller has checked that the actor may use it;
        /// recover starts the recovery (and uses up what is used up), after comes last and may be null.</summary>
        public static bool Perform(GameObject actor, QebMaTech t, Cell aim, bool interactive, string energy, Action<QebMaStats> recover, Action<QebMaRun> after)
        {
            var s = StatsFor(actor, t);
            bool needsAim = t.Fam.Rng > 0 && t.Fam.Id != "slip";
            if (needsAim && aim == null)
            {
                if (!actor.IsPlayer() || !interactive) return false;
                aim = QebMaUi.PickAim(actor, t, s); if (aim == null) return false;      // cancelled: free
            }
            var plan = Plan(actor, t, aim);
            if (plan.Refusal != null) { ApexCombat.Note(actor, t.Name + ": " + plan.Refusal); return false; }
            var cv = actor.GetPart<QebCultivation>(); var run = new QebMaRun();
            Cell from = actor.CurrentCell;
            try { Resolve(actor, plan, run); }
            catch (Exception x) { MetricsManager.LogError("QEB martial " + t.Id + (run.Committed ? " (after commit; nothing is re-run)" : "") + ": " + x); }
            if (!run.Committed) { if (run.Message != null) ApexCombat.Note(actor, t.Name + ": " + run.Message); return false; }
            // charged exactly once, whatever happened after the commit
            try { cv.SE = Math.Max(0, cv.SE - s.SE); } catch (Exception x) { MetricsManager.LogError("QEB martial charge (SE) " + t.Id + ": " + x); }
            try { recover(s); } catch (Exception x) { MetricsManager.LogError("QEB martial charge (cooldown) " + t.Id + ": " + x); }
            try { actor.UseEnergy(s.Energy, energy); } catch (Exception x) { MetricsManager.LogError("QEB martial charge (energy) " + t.Id + ": " + x); }
            try { if (after != null) after(run); } catch (Exception x) { MetricsManager.LogError("QEB martial charge (mastery) " + t.Id + ": " + x); }
            if (run.Message != null) ApexCombat.Note(actor, run.Message);
            var shape = plan.Shape; var hit = run.Struck; var dest = plan.Dest ?? plan.Aim;
            QebSafeFx.Post("martial.cast", () => QebMaFx.Play(actor, t, s, from, dest, shape, hit));
            return true;
        }

        static void Award(GameObject actor, QebMartial mart, QebMaTech t, QebMaRun run)
        {
            var M = Model; long now = XRLCore.CurrentTurn;
            double pts = QebMaMath.MasteryAward(M, now, mart.LastAward(t.Id), run.Effective, !run.Effective);
            if (pts <= 0) return;
            int before = M.MasteryStage(t.Grade, mart.Points(t.Id));
            mart.SetPoints(t.Id, mart.Points(t.Id) + pts); mart.SetAward(t.Id, now);
            int after = M.MasteryStage(t.Grade, mart.Points(t.Id));
            if (after > before && actor.IsPlayer()) { XRL.Messages.MessageQueue.AddPlayerMessage("{{Y|Your mastery of " + t.Name + " deepens: " + M.Mastery[after].Name + ".}}"); QebSafeFx.Float(actor, M.Mastery[after].Name, 'Y'); }
        }

        static string Label(QebMaTech t) { return t.Name; }
        static void Resolve(GameObject actor, QebMaPlan p, QebMaRun run)
        {
            var t = p.Tech; var s = p.S; var f = t.Fam; var b = QebBudget.Beat(); int major = QebCv.MajorOf(actor); string src = actor.ID;      // only marks the effect it leaves: how the afterimage measures itself against an attacker, who counts the same way
            switch (f.Id)
            {
                case "bolt": case "arc": case "pierce": case "burst": case "lash": case "afflict": case "rend":
                    {
                        int per = QebMaMath.ClampDamage(Model, s.Amount); int first = 0;
                        foreach (var tg in p.Targets)
                        {
                            if (!ApexCombat.Alive(tg)) continue;
                            if (!run.Committed) run.Commit();
                            int share = f.Id == "arc" && first++ > 0 ? Math.Max(1, per / 2) : per;     // the chained targets take half
                            int dealt = QebWorld.Strike(actor, tg, s.DType, share, s.Pen, Label(t), QebPolicy.Discriminating, ref b);
                            if (dealt > 0) { run.Hits++; run.Effective = true; run.Struck.Add(tg); }
                            if (!ApexCombat.Alive(tg)) continue;
                            Rider(actor, tg, t, s, f.Id == "afflict" || f.Id == "rend" || f.Id == "lash");
                            if (f.Id == "lash" && s.Displace > 0) { string dir = ApexGeo.Direction(Math.Sign(tg.CurrentCell.X - actor.CurrentCell.X), Math.Sign(tg.CurrentCell.Y - actor.CurrentCell.Y)); ApexCombat.Shove(actor, tg, dir, s.Displace); }
                            if (f.Id == "rend" && s.DotTotal > 0 && dealt > 0) { int tick = Math.Max(1, (int)Math.Round(s.DotTotal / Math.Max(1, s.DotTicks))); if (tg.ApplyEffect(new QebMaDot(t.Id, t.Name, tick, s.DotTicks, s.Pen, s.DType, src) { SourceMajor = QebCv.Offence(actor) })) run.Effective = true; }
                            if (s.Drain > 0 && dealt > 0) { int heal = QebMaMath.DrainPoints(Model, s.Drain, dealt, actor.baseHitpoints, tg.baseHitpoints); if (heal > 0) { actor.Heal(heal, Message: false); } }
                        }
                        run.Message = t.Name + (run.Hits > 0 ? " strikes " + run.Hits + (run.Hits == 1 ? " foe." : " foes.") : " finds no purchase.");
                        break;
                    }
                case "descent":
                    {
                        var z = actor.CurrentZone;
                        var d = new QebMaPending { TechId = t.Id, DisplayName = t.Name, ZoneID = z.ZoneID, X = p.Aim.X, Y = p.Aim.Y, Radius = s.Radius, Amount = QebMaMath.ClampDamage(Model, s.Amount), Pen = s.Pen, DType = s.DType, Label = t.Name, Duration = Model.RI("DescentDelay"), Family = f.Id, Cap = s.Targets, SourceID = src, SourceMajor = major };
                        if (!actor.ApplyEffect(d)) { run.Message = "another technique is still gathering."; break; }   // nothing happened: nothing is charged
                        run.Commit(); run.Effective = ThreatNear(actor); run.Message = t.Name + " gathers above the marked ground; it falls in " + d.Duration + " turns.";
                        break;
                    }
                case "barrier":
                    run.Commit(); run.Effective = actor.ApplyEffect(new QebMaBarrier(t.Id, t.Name, QebMaMath.PoolPoints(Model, s.PoolFrac, actor.baseHitpoints), s.Dur, src, major)) && ThreatNear(actor);
                    run.Message = t.Name + " closes around you."; break;
                case "stance":
                    run.Commit(); run.Effective = actor.ApplyEffect(new QebMaStance(t.Id, t.Name, s.ReducePct, s.AvBonus, s.Anchored, s.Dur, src, major)) && ThreatNear(actor);
                    run.Message = "You settle into " + t.Name + "."; break;
                case "ward":
                    run.Commit(); run.Effective = actor.ApplyEffect(new QebMaWard(t.Id, t.Name, s.Ward, s.ResistPct, s.Dur, src, major)) && ThreatNear(actor);
                    run.Message = t.Name + " wraps you in a ward against " + s.Ward + " harm."; break;
                case "mend":
                    run.Commit(); run.Effective = actor.ApplyEffect(new QebMaMend(t.Id, t.Name, QebMaMath.HealPoints(s.HealFrac, actor.baseHitpoints), s.Dur, src, major)) && ThreatNear(actor);
                    run.Message = t.Name + " begins to knit your wounds."; break;
                case "riposte":
                    run.Commit(); run.Effective = actor.ApplyEffect(new QebMaRiposte(t.Id, t.Name, s.Charges, QebMaMath.ClampDamage(Model, s.Amount * Model.R("CounterFrac")), s.Pen, s.DType, s.Dur, src, major)) && ThreatNear(actor);
                    run.Message = "You wait in " + t.Name + "."; break;
                case "afterimage":
                    run.Commit(); run.Effective = actor.ApplyEffect(new QebMaAfterimage(t.Id, t.Name, s.Charges, s.NegatePct, s.Dur, src, major)) && ThreatNear(actor);
                    run.Message = t.Name + " leaves an afterimage in your place."; break;
                case "evade":
                    run.Commit(); run.Effective = actor.ApplyEffect(new QebMaEvade(t.Id, t.Name, s.Dv, s.Dur, src, major)) && ThreatNear(actor);
                    run.Message = "You move with " + t.Name + "."; break;
                case "deflect":
                    run.Commit(); run.Effective = actor.ApplyEffect(new QebMaDeflect(t.Id, t.Name, s.Charges, s.DeflectPct, s.Dur, src, major)) && ThreatNear(actor);
                    run.Message = t.Name + " readies against missiles."; break;
                case "slip": case "dash": case "blink": case "leap":
                    {
                        if (!Move(actor, p.Dest)) { run.Message = "you could not move."; break; }   // committed only once the move happened
                        run.Commit(); run.Effective = ThreatNear(actor);
                        if (f.Id == "slip" && s.Dv > 0) actor.ApplyEffect(new QebMaEvade(t.Id, t.Name, s.Dv, Math.Max(1, s.Dur), src, major));
                        run.Message = t.Name + "."; break;
                    }
                case "charge":
                    {
                        if (!Move(actor, p.Dest)) { run.Message = "you could not move."; break; }
                        run.Commit(); run.Effective = true; var tg = p.Targets[0];
                        if (ApexCombat.Alive(tg))
                        {
                            int dealt = QebWorld.Strike(actor, tg, s.DType, QebMaMath.ClampDamage(Model, s.Amount), s.Pen, Label(t), QebPolicy.Discriminating, ref b);
                            if (dealt > 0) { run.Hits++; run.Struck.Add(tg); }
                        }
                        run.Message = t.Name + " carries you into the fight."; break;
                    }
            }
        }

        static bool Move(GameObject actor, Cell dest)
        {
            string why = MoveRefusal(actor, dest); if (why != null) return false;     // validated again at the moment of moving
            return actor.CellTeleport(dest, EnergyCost: 0, Forced: false, ReducedVisualEffects: true);
        }

        // rider table: what each element does to a foe (finite, never refreshed by the same kind; Negative, so realm resistance applies)
        static readonly Dictionary<string, int[]> Riders = new Dictionary<string, int[]>
        {   //            move dv av ma
            { "burn",    new[] { 0, 0, -2, 0 } }, { "flow",    new[] { 20, 0, 0, 0 } }, { "stagger", new[] { 0, -3, 0, 0 } }, { "knock",   new[] { 15, 0, 0, 0 } },
            { "chill",   new[] { 35, 0, 0, 0 } }, { "shock",   new[] { 0, -3, 0, 0 } }, { "root",    new[] { 60, 0, 0, 0 } },  { "rend",    new[] { 0, 0, -3, 0 } },
            { "bleed",   new[] { 0, 0, -1, 0 } }, { "daze",    new[] { 0, 0, 0, -2 } }, { "blind",   new[] { 0, -4, 0, 0 } }, { "dazzle",  new[] { 0, -3, 0, 0 } },
            { "pull",    new[] { 25, 0, 0, 0 } }, { "fold",    new[] { 0, -2, 0, 0 } }, { "hollow",  new[] { 0, 0, -3, 0 } },
        };
        static void Rider(GameObject actor, GameObject target, QebMaTech t, QebMaStats s, bool full)
        {
            int[] r; if (!full || string.IsNullOrEmpty(s.Rider) || !Riders.TryGetValue(s.Rider, out r)) return;
            double m = 1.0 + 0.35 * t.Grade; int turns = Math.Max(2, Math.Min(6, s.RiderTurns > 0 ? s.RiderTurns : 2 + t.Grade));
            ApexCombat.Hinder(actor, target, "ma." + s.Rider, turns, (int)Math.Round(r[0] * m), (int)Math.Round(r[1] * m), (int)Math.Round(r[2] * m), (int)Math.Round(r[3] * m));
        }

        // ------------------------------------------------------------------ descent (called by QebMaPending)
        public static void MarkDescent(QebMaPending d, Zone z)
        {
            QebSafeFx.Post("martial.mark", () => { var c = ApexGeo.At(z, d.X, d.Y); if (c == null) return; var sh = new ApexShape(z, 80); ApexGeo.Disk(sh, c, d.Radius, ApexShape.Main); QebMaFx.Mark(sh, d.TechId); });
        }
        public static void ResolveDescent(QebMaPending d, Zone z)
        {
            var actor = d.Object; var c = ApexGeo.At(z, d.X, d.Y); if (actor == null || c == null) return;
            var sh = new ApexShape(z, 80); ApexGeo.Disk(sh, c, d.Radius, ApexShape.Main); var b = QebBudget.Beat(); var hit = new List<GameObject>(); int n = 0;
            foreach (var cell in sh.Cells)
            {
                if (n >= d.Cap) break; var tg = Foe(actor, cell); if (tg == null) continue; n++;
                int dealt = QebWorld.Strike(actor, tg, d.DType, d.Amount, d.Pen, d.Label, QebPolicy.Discriminating, ref b);
                if (dealt > 0) hit.Add(tg);
            }
            var t = Named(d.TechId);
            if (actor.IsPlayer()) ApexCombat.Note(actor, d.Label + " falls" + (hit.Count > 0 ? " on " + hit.Count + (hit.Count == 1 ? " foe." : " foes.") : " on empty ground."));
            if (t != null) QebSafeFx.Post("martial.descent", () => QebMaFx.Play(actor, t, QebMaMath.Stats(Model, t, Context(actor)), c, c, sh, hit));
        }

        // ------------------------------------------------------------------ the loadout
        public static void Sync(GameObject actor)
        {
            var mart = Peek(actor); if (mart == null) return;
            var want = mart.SlotIds(); var have = mart.AbilityIds();
            foreach (var id in have) if (!want.Contains(id))
            {
                var g = mart.AbilityOf(id);
                if (g != Guid.Empty)
                {
                    try { ActivatedAbilityEntry e; if (actor.ActivatedAbilities != null && actor.ActivatedAbilities.AbilityByGuid != null && actor.ActivatedAbilities.AbilityByGuid.TryGetValue(g, out e)) mart.SetCd(id, e.CooldownTurns); } catch (Exception) { }   // unequipping must not wipe a cooldown
                    try { actor.RemoveActivatedAbility(ref g); } catch (Exception) { }
                }
                mart.SetAbility(id, Guid.Empty);
            }
            foreach (var id in want)
            {
                var t = Model.Tech(id); if (t == null || t.Sustained || mart.AbilityOf(id) != Guid.Empty && actor.ActivatedAbilities != null && actor.ActivatedAbilities.AbilityByGuid != null && actor.ActivatedAbilities.AbilityByGuid.ContainsKey(mart.AbilityOf(id))) continue;
                var g = actor.AddActivatedAbility(t.Name, Command(id), Category, Description: t.Text, Icon: "*", AffectedByWillpower: false, TickPerTurn: true, AIDisable: true, UITileDefault: QebTint.Ability(t.Tile));
                mart.SetAbility(id, g);
                int left = mart.CdOf(id); if (left > 0) { try { actor.CooldownActivatedAbility(g, left); } catch (Exception) { } } mart.SetCd(id, 0);   // the remaining cooldown comes back with the ability
            }
            QebOrbit.Sync(actor);
        }
        public static string Equip(GameObject actor, string id)
        {
            var mart = Of(actor); var t = Model.Tech(id); if (mart == null || t == null) return "no such technique.";
            if (!mart.Knows(id)) return "you do not know it.";
            var l = mart.SlotIds(); if (l.Contains(id)) return null;
            if (l.Count >= Model.RI("SlotMax")) return "all " + Model.RI("SlotMax") + " slots are full.";
            l.Add(id); mart.SetSlots(l); Sync(actor); return null;
        }
        public static void Unequip(GameObject actor, string id) { var mart = Peek(actor); if (mart != null && mart.Unequip(id)) { int had = QebOrbit.Places(actor).Count; Sync(actor); var t = Model.Tech(id); if (t != null && t.Sustained && QebOrbit.Places(actor).Count == had) QebOrbit.Tell(actor); } }

        /// <summary>Teach a technique (once). The first technique goes straight to the loadout when there is room.</summary>
        public static bool Learn(GameObject actor, string id, bool announce)
        {
            var mart = Of(actor); var t = Model.Tech(id); if (mart == null || t == null || !mart.Learn(id)) return false;
            mart.See(id); if (mart.SlotIds().Count < Model.RI("SlotMax")) Equip(actor, id);
            if (announce && actor.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage("{{G|You have learned " + t.Name + " (" + Model.Grades[t.Grade].Name + " " + QebMaUi.CatName(t.Cat).ToLowerInvariant() + ").}}");
            return true;
        }

        /// <summary>The first-turn grant: outer disciples receive their sect's first technique; others choose (player) or take the first independent starter (NPC).</summary>
        public static void StartGrants(GameObject actor)
        {
            var mart = Of(actor); var cv = actor.GetPart<QebCultivation>(); if (mart == null || cv == null || !cv.Started || mart.HasGrant("ma.start")) return;
            string sect = actor.IsPlayer() ? QebSects.Member() : "";
            QebMaTech starter = null; foreach (var t in Model.Techs) if (t.Starter && t.IsSect && t.Sect == sect) starter = t;
            if (starter != null) { Learn(actor, starter.Id, actor.IsPlayer()); mart.Grant("ma.start"); return; }
            var opts = new List<QebMaTech>(); foreach (var t in Model.Techs) if (t.Starter && !t.IsSect) opts.Add(t);
            if (opts.Count == 0) { mart.Grant("ma.start"); return; }
            QebMaTech pick = opts[0];
            if (actor.IsPlayer()) { var chosen = QebMaUi.ChooseStarter(opts); if (chosen == null) return; pick = chosen; }   // dismissed: asked again next turn, nothing granted
            Learn(actor, pick.Id, actor.IsPlayer()); mart.Grant("ma.start");
        }
    }
}
