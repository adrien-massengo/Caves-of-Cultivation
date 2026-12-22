// v0.9.4 Body Cultivation - the saved state, the fold into the one realm factor, the benefits and the actions (training, study, method, breakthrough).
// Design: docs/v094_body_cultivation/BODY_CULTIVATION_DESIGN.md. The arithmetic is in QebBodyMath, medicines and baths in QebBodyItems.cs, arts in QebBodyArts.cs.
// Native facts (decompile of 2.0.213.26): ActionManager.ProcessSingleTurn sends EndTurnEvent to every live creature once per game turn; StatShifter.SetStatShift
// without baseValue changes Bonus/Penalty and never BaseValue; GameObject.PerformThrow adds the damage attribute "Thrown" with Weapon = Projectile = the thrown thing;
// MissileWeapon.MissileHit passes Weapon = the launcher and Projectile; MissileWeapon.ProjectilePenetrationStat "Strength" (Compound Bow, Turbow in Items.xml);
// GeomagneticDisc damage carries "PseudoThrown" (its penetration is the target's armour, not Strength).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Qud.API;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebBodyCore
    {
        public const string OptionId = "OptionQebBodyCultivation", ArtCommand = "QebBodyArt", TempleSect = "iron_mountain";
        static QebBodyModel model; static string loadError;
        public static QebBodyModel Model { get { if (model == null) Load(); return model; } }
        public static QebBodyRules R { get { return Model.Rules; } }
        public static string LoadError { get { if (model == null) Load(); return loadError; } }

        [ModSensitiveCacheInit]
        public static void Reset() { model = null; loadError = null; }

        static void Load()
        {
            try
            {
                var doc = QebXml.Load("qebBody", "1");
                foreach (var r in new[] { "realm", "grade", "spec", "art", "method" }) QebXml.Check(doc.DocumentElement, r);
                QebXml.Check(doc.DocumentElement, "medicine", "Blueprint");
                loadError = null; model = QebBodyModel.Parse(doc);
            }
            catch (Exception x) { loadError = x.Message; model = new QebBodyModel(); MetricsManager.LogError("QebBodyCore.Load: " + x); }   // empty model: everything declines
        }

        /// <summary>The option of its own and Human cultivation (section 10).</summary>
        public static bool Enabled()
        {
            try { return string.Equals(Options.GetOption(OptionId, "Yes"), "Yes", StringComparison.OrdinalIgnoreCase) && QebCv.Enabled(); }
            catch (Exception) { return true; }
        }

        /// <summary>The body's medicines are the craft of those who refine a body: nobody else is shown them or can make them.</summary>
        public static bool RecipeHidden(GameObject o, string recipe) { return recipe != null && recipe.StartsWith("body.", StringComparison.Ordinal) && Refusal(o) != null; }
        public static QebBody Of(GameObject o) { return o == null ? null : o.GetPart<QebBody>(); }
        /// <summary>The body state when it changes anything: an untouched character (no part, or stage 0 and no method) computes exactly as before.</summary>
        public static QebBody Folding(GameObject o)
        {
            var b = o == null ? null : o.GetPart<QebBody>();
            return b != null && (b.Stage > 0 || !string.IsNullOrEmpty(b.Method)) && Enabled() && LoadError == null ? b : null;
        }

        /// <summary>Why this creature cannot act on its body at all (null = it can). Monsters never can.</summary>
        public static string Refusal(GameObject o)
        {
            if (!QebCv.Enabled()) return "Human cultivation is turned off in the options.";
            if (!Enabled()) return "Body cultivation is turned off in the options.";
            var cv = o == null ? null : o.GetPart<QebCultivation>(); if (cv == null) return "Only a Human Cultivator can refine the body this way.";
            if (!cv.Started) return "You have not begun your path yet.";
            if (LoadError != null) return "The body cultivation data could not be read.";
            return null;
        }

        /// <summary>The same rule for a damage type of a martial technique (QebWorld.Strike sends Physical and Shear as blows, every other type as it is named; no projectile).</summary>
        public static bool Bodily(string type) { return QebBodyMath.Physical((type ?? "").Split(' ')); }

        /// <summary>A packet the body itself drives: physical, and a blow, a thrown thing or the shot of a launcher that takes its penetration from Strength.
        /// The one rule for native and martial packets.</summary>
        public static bool Bodily(Damage damage, GameObject weapon, GameObject projectile)
        {
            if (damage == null || !QebBodyMath.Physical(damage.Attributes)) return false;
            if (projectile == null || damage.HasAttribute("Thrown")) return true;
            var launcher = weapon == null ? null : weapon.GetPart<MissileWeapon>();
            return launcher != null && launcher.ProjectilePenetrationStat == "Strength";
        }
    }

    /// <summary>Common shape of the body actions: one real turn per tick, bound to the body that began them; what is done stays done when they are interrupted.</summary>
    public abstract class QebBodyAction : OngoingAction
    {
        public GameObject Actor; public int Done, Max = 500; public string Why;
        int lastHp = -1; bool told;
        static QebBodyAction last; static long lastTurn;
        public static void Hurt() { var a = last; last = null; try { if (a != null && !a.told && The.Game != null && The.Game.Turns - lastTurn <= 1) { a.told = true; QebCv.Say("{{r|" + a.Broken + " is interrupted: you were hurt." + a.Kept + "}}"); } } catch (Exception) { } }
        protected QebBodyAction(GameObject actor) { Actor = actor; lastHp = actor == null ? -1 : actor.hitpoints; }
        protected abstract string Broken { get; }
        protected abstract string Kept { get; }
        /// <summary>Do one turn's work; false (with Why) ends the action.</summary>
        protected abstract bool Turn(QebBody body);
        protected abstract bool Finished(QebBody body);
        protected abstract void Finish(QebBody body);
        protected QebBody Body { get { var p = The.Player; return p == null || p != Actor ? null : p.GetPart<QebBody>(); } }
        public override bool ShouldHostilesInterrupt() { return true; }
        public override string GetInterruptBecause() { return Why; }
        public override bool Continue()
        {
            var p = The.Player; var body = Body;
            if (body == null) { Why = "you are no longer the one who began"; return false; }
            if (!Turn(body)) return false;
            Done++; p.UseEnergy(1000, "Body Cultivation"); lastHp = p.hitpoints;
            return true;
        }
        public override bool CanComplete() { var body = Body; return body == null || Finished(body); }
        public override void Complete() { var body = Body; if (body != null) Finish(body); }
        public override void Interrupt()
        {
            var p = The.Player; if (p == null || told) return;
            try { last = this; lastTurn = The.Game.Turns; } catch (Exception) { }
            string why = Why; if (string.IsNullOrEmpty(why) && lastHp >= 0 && p.hitpoints < lastHp) why = "you were hurt";
            if (string.IsNullOrEmpty(why)) return;
            told = true; QebCv.Say("{{r|" + Broken + " is interrupted: " + why.TrimEnd('.') + "." + Kept + "}}");
        }
    }

    public class QebBodyTraining : QebBodyAction
    {
        public bool Fed;      // began with Essence: the session ends when that is used up
        public QebBodyTraining(GameObject actor, bool fed) : base(actor) { Fed = fed; }
        public override string GetDescription() { return "tempering the body"; }
        protected override string Broken { get { return "Your training"; } }
        protected override string Kept { get { return ""; } }
        protected override bool Turn(QebBody body) { Why = body.TrainBlock(); if (Why != null) return false; body.TrainTurn(); return true; }
        protected override bool Finished(QebBody body) { return Done >= Max || body.Temper >= body.Need() - 1e-9 || Fed && body.Essence <= 1e-9 || body.VigorNow() < 1; }
        protected override void Finish(QebBody body)
        {
            if (body.Temper >= body.Need() - 1e-9)
            {
                string b = body.BreakBlock();
                QebCv.Say(b == null ? "{{Y|Your body strains at the edge of its stage. You are ready to attempt a breakthrough.}} (Body screen)" : "{{y|Your body is tempered as far as this stage goes.}} " + b);
            }
            else if (Fed && body.Essence <= 1e-9) QebCv.Say("{{y|The Essence in you is used up. Further training without medicine is slow.}}");
            else if (body.VigorNow() < 1) QebCv.Say("{{y|You are too tired to go on. Vigor returns while you do other things.}}");
            else QebCv.Say("{{y|You finish your session of training.}}");
        }
    }

    public class QebBodyStudying : QebBodyAction
    {
        public string Id;
        public QebBodyStudying(GameObject actor, string id) : base(actor) { Id = id; Max = int.MaxValue; }
        public override string GetDescription() { return "studying"; }
        protected override string Broken { get { return "Your study"; } }
        protected override string Kept { get { return " What you have understood is kept."; } }
        protected override bool Turn(QebBody body) { Why = body.StudyTurnBlock(Id); if (Why != null) return false; body.StudyTurn(Id); return true; }
        protected override bool Finished(QebBody body) { return body.StudyDone(Id); }
        protected override void Finish(QebBody body) { body.FinishStudy(Id); }
    }
}

namespace XRL.World.Parts
{
    /// <summary>Body Cultivation of one body. Added by the first body action only, so loading an older save adds nothing. Saved by field name (QebVersionedPart).</summary>
    [Serializable]
    public class QebBody : QebVersionedPart
    {
        protected override int CurrentVersion { get { return 1; } }

        public bool Begun;                  // trained or dosed at least once
        public int Stage;                   // 0..27
        public double Temper;               // progress to the next step
        public double Essence;              // medicine taken in and not yet worked into the body
        public double Vigor;                // stamina, as it was when VigorTurn began to count
        public long VigorTurn;
        public string Method = "";
        public string Known = "";           // "id:mastery points;.."
        public string Study = "";           // "id=turns;.."
        public int Settle;                  // training turns until a newly taken-up method has settled
        public long Seed;
        public int Attempts;
        public long LockoutUntil;
        public double BathLeft, BathPerTurn, BathVigor;   // what the drawn water still holds
        public string BathName = "";
        public int LastMastery = -1;
        public string Ability = "";         // the art ability (Guid)
        public int Breakthroughs, Failures;
        public long TrainTurns;

        static QebBodyModel M { get { return QebBodyCore.Model; } }
        static QebBodyRules R { get { return QebBodyCore.R; } }
        static QebCvRules C { get { return QebCv.R; } }
        static long Now { get { return XRLCore.CurrentTurn; } }

        /// <summary>The state of this body, made on the first body action: full Vigor and a roll seed derived from the character's, so reloading cannot change it.</summary>
        public static QebBody Require(GameObject o)
        {
            var b = o.GetPart<QebBody>(); if (b != null) return b;
            var cv = o.GetPart<QebCultivation>();
            b = new QebBody { Seed = unchecked((long)QebCvMath.Mix((ulong)(cv == null ? 1L : cv.Seed) ^ 0x51B0D1E5UL)), Vigor = QebBodyMath.VigorCap(R, 0), VigorTurn = Now };
            return o.AddPart(b);
        }

        // ------------------------------------------------------------------ quantities
        public int Major { get { return QebCvMath.Major(Stage); } }
        public string StageName { get { return M.StageName(Stage); } }
        public QebBodyMethod MethodDef { get { return M.Method(Method); } }
        public QebBodySpec SpecDef { get { var m = MethodDef; return m == null ? null : M.Specs[m.Spec]; } }
        public QebBodyGrade GradeDef { get { var m = MethodDef; return m == null ? null : M.Grades[m.Grade]; } }
        public double Need() { return QebCvMath.Need(C, Stage); }
        public double EssenceCap() { return QebBodyMath.EssenceCap(R, C, Stage); }
        public double VigorCap() { return QebBodyMath.VigorCap(R, Stage); }
        public double VigorNow()
        {
            if (VigorTurn > Now + 100) VigorTurn = Now;      // the turn counter was turned back
            return QebBodyMath.Vigor(R, Stage, Vigor, VigorTurn, Now);
        }
        public void SetVigor(double v, long restFrom) { Vigor = QebBodyMath.Between(v, 0, VigorCap()); VigorTurn = restFrom; }
        /// <summary>The base value: neither the shifts of this mod nor other bonuses count, so the body's own gains never feed its training.</summary>
        public int Toughness() { var s = ParentObject.GetStat("Toughness"); return s == null ? (int)R.ToughnessBase : s.BaseValue; }

        // ------------------------------------------------------------------ methods and mastery
        static List<KeyValuePair<string, double>> Pairs(string text, char mid)
        {
            var l = new List<KeyValuePair<string, double>>();
            foreach (var part in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int k = part.IndexOf(mid); if (k <= 0) continue; double v;
                double.TryParse(part.Substring(k + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
                l.Add(new KeyValuePair<string, double>(part.Substring(0, k), v >= 0 && v < 1e12 ? v : 0));
            }
            return l;
        }
        static string Put(string text, char mid, string id, double v, bool remove)
        {
            var l = Pairs(text, mid); var sb = new StringBuilder(); bool found = false;
            foreach (var p in l)
            {
                bool it = p.Key == id; found |= it; if (it && remove) continue;
                if (sb.Length > 0) sb.Append(';'); sb.Append(p.Key).Append(mid).Append((it ? v : p.Value).ToString("0.###", CultureInfo.InvariantCulture));
            }
            if (!found && !remove) { if (sb.Length > 0) sb.Append(';'); sb.Append(id).Append(mid).Append(v.ToString("0.###", CultureInfo.InvariantCulture)); }
            return sb.ToString();
        }
        public List<string> KnownIds() { var l = new List<string>(); foreach (var p in Pairs(Known, ':')) if (M.Method(p.Key) != null) l.Add(p.Key); return l; }
        public bool Knows(string id) { foreach (var p in Pairs(Known, ':')) if (p.Key == id) return true; return false; }
        public double Points(string id) { foreach (var p in Pairs(Known, ':')) if (p.Key == id) return p.Value; return 0; }
        public int MasteryOf(string id) { var m = M.Method(id); return m == null || QebCv.Model.Mastery.Count == 0 ? 0 : QebCv.Model.MasteryStage(m.Grade, Points(id)); }
        public QebCvMastery Mastery { get { var l = QebCv.Model.Mastery; return MethodDef == null || l.Count == 0 ? null : l[MasteryOf(Method)]; } }

        /// <summary>Add a method to the learned ones. Knowing it already changes nothing.</summary>
        public bool Learn(string id)
        {
            if (M.Method(id) == null || Knows(id)) return false;
            Known = Put(Known, ':', id, 0, false); return true;
        }

        public string SwitchBlock(string id, bool busyOk)
        {
            string b = QebBodyCore.Refusal(ParentObject); if (b != null) return b;
            if (!Knows(id) || M.Method(id) == null) return "You have not learned that method.";
            if (id == Method) return "That is already your method.";
            if (ParentObject.AreHostilesNearby()) return "You cannot change your method with enemies close by.";
            if (!busyOk && AutoAct.IsActive()) return "You are busy.";
            return null;
        }

        /// <summary>Take up a learned method. Temper, Essence and Vigor never rise by it; every mastery is kept; a change of method needs SettleTurns of training
        /// before a breakthrough and takes a turn.</summary>
        public bool Activate(string id, bool first, out string text, bool busyOk = false)
        {
            text = first ? null : SwitchBlock(id, busyOk); if (text != null) return false;
            var m = M.Method(id); if (m == null || !Knows(id)) { text = "You have not learned that method."; return false; }
            Method = id; Settle = first ? 0 : R.SettleTurns; LastMastery = MasteryOf(id);
            Essence = Math.Min(Essence, EssenceCap());
            ApplyBonuses(); QebBodyArts.Sync(this);
            text = "You take up " + m.Name + "." + (Settle > 0 ? " It needs " + Settle + " turns of training to settle." : "");
            if (!first) ParentObject.UseEnergy(1000, "Body Cultivation");
            return true;
        }

        // ------------------------------------------------------------------ study
        public static GameObject Manual(GameObject p, string id)
        {
            try { foreach (var o in p.Inventory.GetObjectsDirect()) { var b = o.GetPart<QebBodyManual>(); if (b != null && b.Method == id) return o; } } catch (Exception) { }
            return null;
        }
        public static int StudyNeed(QebBodyMethod m) { return R.StudyTurns[m.Grade]; }
        public int StudyDoneTurns(string id) { foreach (var p in Pairs(Study, '=')) if (p.Key == id) return (int)Math.Min(100000, p.Value); return 0; }
        public bool StudyDone(string id) { var m = M.Method(id); return m != null && StudyDoneTurns(id) >= StudyNeed(m); }

        public static string StudyBlock(GameObject p, string id)
        {
            string b = QebBodyCore.Refusal(p); if (b != null) return b;
            var m = M.Method(id); if (m == null) return "The figures make no sense to you.";
            var body = QebBodyCore.Of(p); if (body != null && body.Knows(id)) return "You already know this method.";
            if (Manual(p, id) == null) return "You do not hold the manual.";
            int min = R.StudyMinRealm[m.Grade];
            if (Math.Max(body == null ? 0 : body.Major, p.GetPart<QebCultivation>().Major) < min)
                return "You are not ready: a " + M.Grades[m.Grade].Name + " method needs the " + M.Realms[min].Name + " realm of the body, or the " + QebCv.Model.Realms[min].Name + " realm of the spirit.";
            if (p.AreHostilesNearby()) return "You cannot gather your mind with enemies close by.";
            if (AutoAct.IsActive()) return "You are busy.";
            return null;
        }
        public string StudyTurnBlock(string id)
        {
            if (!QebBodyCore.Enabled()) return "body cultivation is turned off in the options";
            if (Knows(id)) return "you already know it";
            if (Manual(ParentObject, id) == null) return "you no longer hold the manual";
            return null;
        }
        public void StudyTurn(string id) { Study = Put(Study, '=', id, StudyDoneTurns(id) + 1, false); }

        public static bool StartStudy(GameObject p, string id)
        {
            string b = StudyBlock(p, id); if (b != null) { if (p.IsPlayer()) Popup.ShowFail(b); return false; }
            var m = M.Method(id); var body = Require(p);
            QebCv.Say("{{c|You open " + m.Name + " and begin to study it (" + Math.Max(0, StudyNeed(m) - body.StudyDoneTurns(id)) + " turns remain).}}");
            AutoAct.Action = new QebBodyStudying(p, id);
            p.UseEnergy(1000, "Study");      // the turn the command was given in ends, or the action waits for another keypress
            return true;
        }

        public void FinishStudy(string id)
        {
            var m = M.Method(id); if (m == null || !Learn(id)) return;
            Study = Put(Study, '=', id, 0, true);
            QebCv.Say("{{Y|You have comprehended " + m.Name + ".}}");
            QebSafeFx.Float(ParentObject, "Comprehended", 'Y');
            string t;
            if (MethodDef == null) { if (Activate(id, true, out t)) QebCv.Say("{{Y|" + t + "}}"); }
            else if (ParentObject.IsPlayer() && Popup.ShowYesNo("You have learned {{W|" + m.Name + "}} (" + M.Grades[m.Grade].Name + ").\n\nTake it up as your method now?\nYour Temper, Essence and every mastery are kept; it takes a turn and needs "
                + R.SettleTurns + " turns of training to settle.") == DialogResult.Yes)
            { QebCv.Say(Activate(id, false, out t, true) ? "{{Y|" + t + "}}" : "{{y|" + t + "}}"); }
        }

        // ------------------------------------------------------------------ training
        /// <summary>1.5 in the lands and at the seat of the Iron Mountain Body Temple, for everybody; else 1.</summary>
        public double PlaceFactor()
        {
            try
            {
                var z = ParentObject.CurrentZone; if (z == null || !QebSects.Enabled()) return 1.0;
                int infl; string sid = QebSects.TerritoryOfZone(z.ZoneID, out infl);
                return sid == QebBodyCore.TempleSect && infl >= R.PlaceInfluence || QebSects.SeatZoneId(QebBodyCore.TempleSect) == z.ZoneID ? R.PlaceFactor : 1.0;
            }
            catch (Exception) { return 1.0; }
        }
        public int Ceiling { get { var g = GradeDef; return g == null ? R.BareCeiling : g.Ceiling; } }
        /// <summary>Temper a training turn would give now with Essence at hand.</summary>
        public double Rate()
        {
            var g = GradeDef; var s = SpecDef; var ms = Mastery;
            return QebBodyMath.Rate(R, Stage, g == null ? R.BareTemper : g.Temper, QebBodyMath.Constitution(R, Toughness()), ms == null ? 1.0 : ms.Absorb, s == null ? 1.0 : s.Temper,
                PlaceFactor(), Settle > 0 ? R.SettleFactor : 1.0, QebCvMath.CeilingAbsorb(C, Stage, Ceiling));
        }
        public string TrainBlock()
        {
            string b = QebBodyCore.Refusal(ParentObject); if (b != null) return b;
            if (Temper >= Need() - 1e-9) return Stage >= QebCvMath.LastStage ? "Your body can be tempered no further." : "Your body is tempered to the edge of this stage: attempt a breakthrough.";
            if (VigorNow() < 1) return "You are too tired. Vigor returns by one each turn you spend on other things.";
            return null;
        }
        /// <summary>One turn of training (the action spends the turn's energy). Vigor does not return during it.</summary>
        public void TrainTurn()
        {
            double temper = Temper, essence = Essence, rate = Rate();
            SetVigor(VigorNow() - 1, QebBodyMath.RestFrom(Now, ParentObject.GetStatValue("Speed", 100)));
            double got = QebBodyMath.Train(R, rate, Need(), ref temper, ref essence);
            Temper = temper; Essence = essence; TrainTurns++; Begun = true;
            if (Settle > 0) Settle--;
            if (got > 0) GainMastery(R.MasteryGain);
        }
        public void GainMastery(double pts)
        {
            var m = MethodDef; var l = QebCv.Model.Mastery; if (m == null || l.Count == 0) return;
            Known = Put(Known, ':', Method, Math.Min(QebCv.Model.MasteryPoints(m.Grade, l.Count - 1), Points(Method) + pts), false);
            int now = MasteryOf(Method); if (LastMastery < 0) LastMastery = now;
            if (now <= LastMastery) return;
            LastMastery = now;
            QebCv.Say("{{Y|Your mastery of " + m.Name + " deepens: " + l[now].Name + ".}}"); QebSafeFx.Float(ParentObject, l[now].Name, 'Y');
        }

        public static void StartTraining(GameObject p)
        {
            string b = QebBodyCore.Refusal(p); var probe = QebBodyCore.Of(p);
            if (b == null && probe != null) b = probe.TrainBlock();
            if (b == null && p.AreHostilesNearby()) b = "You cannot train with enemies close by.";
            if (b != null) { Popup.ShowFail(b); return; }
            if (AutoAct.IsActive()) return;
            var body = Require(p);
            QebCv.Say(body.Essence > 0 ? "{{c|You take your stance and begin to temper your body.}}" : "{{c|With no medicine in you, you begin bare exercise. It is slow.}}");
            AutoAct.Action = new QebBodyTraining(p, body.Essence > 0);
            p.UseEnergy(1000, "Body Cultivation");
        }

        // ------------------------------------------------------------------ breakthrough
        public double Cost() { return QebBodyMath.BreakCost(R, Stage, EssenceCap()); }
        public int LevelRequired() { return QebCvMath.IsMajorStep(Stage) ? C.LevelReq[Math.Min(Major + 1, C.LevelReq.Length - 1)] : 0; }
        public int ChancePct()
        {
            var g = GradeDef; var ms = Mastery;
            return QebCvMath.BreakChance(C, Stage, QebBodyMath.ConstitutionChance(R, Toughness()), (g == null ? 0 : g.Chance) + (ms == null ? 0 : ms.Chance), Ceiling);
        }
        public string BreakBlock()
        {
            string b = QebBodyCore.Refusal(ParentObject); if (b != null) return b;
            if (Stage >= QebCvMath.LastStage) return "You stand at " + M.StageName(QebCvMath.LastStage) + ". No stage lies beyond it.";
            if (Settle > 0) return "Your new method has not settled yet: " + Settle + " more turns of training.";
            if (Temper < Need() - 1e-9) return "Temper " + (long)Temper + " of " + (long)Need() + ": train further.";
            if (Essence < Cost() - 1e-9) return "Essence " + (long)Essence + " of " + (long)Cost() + " needed: take medicine first.";
            if (VigorNow() < VigorCap() * 0.5 - 1e-9) return "You are too tired: a breakthrough needs half your Vigor (" + (long)VigorNow() + " of " + (long)VigorCap() + ").";
            int lv = LevelRequired(); if (lv > ParentObject.Level) return "You need to be level " + lv + " to enter " + M.Realms[Math.Min(Major + 1, M.Realms.Count - 1)].Name + " (you are level " + ParentObject.Level + ").";
            if (Now < LockoutUntil) return "Your body is still recovering (" + (LockoutUntil - Now) + " turns).";
            if (ParentObject.AreHostilesNearby()) return "You cannot attempt a breakthrough with enemies close by.";
            return null;
        }
        /// <summary>The cost is paid before the roll; the roll is a pure function of the saved seed and attempt counter.</summary>
        public bool TryBreakthrough(out string text)
        {
            text = BreakBlock(); if (text != null) return false;
            int chance = ChancePct(); bool major = QebCvMath.IsMajorStep(Stage);
            int roll = QebCvMath.Roll(Seed, Attempts); Attempts++;
            Essence = Math.Max(0, Essence - Cost());
            if (chance >= 100 || roll < chance)
            {
                Stage++; Temper = 0; Breakthroughs++; ApplyBonuses(); QebBodyArts.Sync(this);
                text = "{{Y|Breakthrough!}} Your body reaches {{W|" + StageName + "}}.";
                QebCv.Say("{{Y|Your body breaks through to " + StageName + "!}}");
                QebBodyArts.Fx(ParentObject, "fx_breakthrough", "Breakthrough", 'Y');
                if (major) try { JournalAPI.AddAccomplishment("Your body reached the " + StageName + " stage.", null, null, null, "general", MuralCategory.Generic, MuralWeight.Low, null, -1L, true); } catch (Exception) { }
                return true;
            }
            Failures++; Temper = Math.Floor(Temper * (1.0 - R.FailTemperLoss)); Essence = Math.Floor(Essence * (1.0 - R.FailTemperLoss)); LockoutUntil = Now + R.FailLockoutTurns;
            var hp = ParentObject.GetStat("Hitpoints");
            if (hp != null) { int cur = hp.Value, hurt = Math.Min(cur - 1, (int)(cur * R.FailInjuryFrac)); if (hurt > 0) hp.Penalty += hurt; }
            text = "{{r|The breakthrough fails.}} Your flesh tears under the strain (" + roll + " against a " + chance + "% chance). You lose " + (int)Math.Round(R.FailTemperLoss * 100) + "% of your Temper and of the Essence left in you, and must rest " + R.FailLockoutTurns + " turns.";
            QebCv.Say("{{r|Your breakthrough fails and your body is hurt.}}"); QebSafeFx.Float(ParentObject, "Torn", 'r');
            return false;
        }

        // ------------------------------------------------------------------ the fold (section 4). Called once or twice per damage packet: nothing is allocated, and what derives
        // from the two stages and the method (the body's own side and both harmonies) is kept until one of them changes.
        [NonSerialized] double gbOff, gbDef, gbAsSpirit, gbGuard;
        [NonSerialized] int gbStage = -1, gbSpirit = -1;
        [NonSerialized] string gbMethod;
        [NonSerialized] QebBodyModel gbModel;
        void Own(int spirit)
        {
            var m = M; if (gbStage == Stage && gbSpirit == spirit && ReferenceEquals(gbMethod, Method) && ReferenceEquals(gbModel, m)) return;
            var r = m.Rules; var s = SpecDef; double g = QebCvMath.Growth(C, Stage), own = QebBodyMath.Harmony(r, Stage, spirit);
            gbAsSpirit = QebBodyMath.Harmony(r, spirit, Stage);
            gbOff = g * (s == null ? 1.0 : s.Offense) * own; gbDef = r.DefenceMult * g * (s == null ? 1.0 : s.Durability) * QebBodyMath.Guard(C, own); gbGuard = QebBodyMath.Guard(C, gbAsSpirit);
            gbStage = Stage; gbSpirit = spirit; gbMethod = Method; gbModel = m;
        }
        /// <summary>gs = the spiritual value at spiritual stage 'spirit'. A bodily packet may use the body's own, whichever is higher; never the product.</summary>
        public double FoldOffence(int spirit, double gs, bool bodily) { Own(spirit); double v = gs * gbAsSpirit; return bodily ? Math.Max(v, gbOff) : v; }
        public double FoldDefence(int spirit, double gs) { Own(spirit); return Math.Max(gs * gbGuard, gbDef); }

        // ------------------------------------------------------------------ derived bonuses (every key set every time, never accumulated)
        [NonSerialized] int shown;     // what ApplyBonuses last applied: 1 the body, 2 nothing (option off), 0 not yet
        public void ApplyBonuses()
        {
            try
            {
                bool on = QebBodyCore.Enabled() && QebBodyCore.LoadError == null; shown = on ? 1 : 2;
                var r = R; var m = on ? MethodDef : null; var s = m == null ? null : M.Specs[m.Spec]; int realm = on ? Major : 0;
                var sh = StatShifter;
                foreach (string a in QebCv.Attributes)
                    sh.SetStatShift(a, (a == "Strength" || a == "Toughness" ? r.StatPerRealm * realm : 0) + (s != null && a == s.Stat ? (m.Grade + 1) * realm / 3 : 0));
                sh.SetStatShift("AV", Math.Min(r.AvPerTwoRealmsMax, realm / 2) + Prop(m, s, "av", r.PropAvMax));
                sh.SetStatShift("DV", Prop(m, s, "dv", r.PropDvMax));
                sh.SetStatShift("MoveSpeed", -Prop(m, s, "move", r.PropMoveMax));      // a LOWER move speed is faster
                int res = Math.Min(r.ResistMax, r.ResistPerRealm * realm);
                sh.SetStatShift("HeatResistance", res + Prop(m, s, "heat", r.PropResistMax));
                sh.SetStatShift("ColdResistance", res + Prop(m, s, "cold", r.PropResistMax));
                sh.SetStatShift("ElectricResistance", res + Prop(m, s, "electric", r.PropResistMax));
                sh.SetStatShift("AcidResistance", res + Prop(m, s, "acid", r.PropResistMax));
            }
            catch (Exception x) { MetricsManager.LogError("QebBody.ApplyBonuses: " + x); }
        }
        /// <summary>The specialisation's own gift plus the method's property inside its bound.</summary>
        public static int Prop(QebBodyMethod m, QebBodySpec s, string id, int bound)
        {
            double a = 0, b = 0; if (m != null) { s.Props.TryGetValue(id, out a); m.Props.TryGetValue(id, out b); }
            return (int)Math.Round(a + Math.Min(bound, Math.Max(0, b)));
        }

        // ------------------------------------------------------------------ lifecycle
        /// <summary>After loading: every value back into its range (no save code of its own: the fields are read by name).</summary>
        void Clamp()
        {
            Stage = QebCvMath.Clamp(Stage); Vigor = QebBodyMath.Between(Vigor, 0, 1e6); Temper = QebBodyMath.Between(Temper, 0, 1e12); Essence = QebBodyMath.Between(Essence, 0, 1e12);
            BathLeft = QebBodyMath.Between(BathLeft, 0, 1e12); BathPerTurn = QebBodyMath.Between(BathPerTurn, 0, 1e12); BathVigor = QebBodyMath.Between(BathVigor, 0, 1e6);
            Settle = Math.Max(0, Settle); Attempts = Math.Max(0, Attempts);
            if (Method == null) Method = ""; if (Known == null) Known = ""; if (Study == null) Study = ""; if (BathName == null) BathName = ""; if (Ability == null) Ability = "";
            if (QebBodyCore.LoadError != null) return;
            Temper = Math.Min(Temper, Need()); Essence = Math.Min(Essence, EssenceCap()); Vigor = Math.Min(Vigor, VigorCap());
            Settle = Math.Min(Settle, R.SettleTurns); LockoutUntil = Math.Min(LockoutUntil, Now + R.FailLockoutTurns);
        }

        public override void Remove()
        {
            try { QebBodyArts.Drop(this); StatShifter.RemoveStatShifts(); } catch (Exception x) { MetricsManager.LogError("QebBody.Remove: " + x); }
            base.Remove();
        }

        public override bool WantEvent(int ID, int cascade)
        {
            return ID == CommandEvent.ID || ID == BeginTakeActionEvent.ID || ID == EndTurnEvent.ID || ID == AfterGameLoadedEvent.ID || base.WantEvent(ID, cascade);
        }
        public override bool HandleEvent(AfterGameLoadedEvent E)
        {
            try { Clamp(); ApplyBonuses(); QebBodyArts.Sync(this); } catch (Exception x) { MetricsManager.LogError("QebBody.Loaded: " + x); }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(BeginTakeActionEvent E)
        {
            if (shown != (QebBodyCore.Enabled() ? 1 : 2)) { ApplyBonuses(); QebBodyArts.Sync(this); }   // an option was switched
            return base.HandleEvent(E);
        }
        [NonSerialized] double regenCarry;
        [NonSerialized] long regenTurn = -1;
        public override bool HandleEvent(EndTurnEvent E)
        {
            try
            {
                if (Stage >= QebCvMath.MinorsPer && regenTurn != Now && QebBodyCore.Enabled())
                {
                    regenTurn = Now; var hp = ParentObject.GetStat("Hitpoints");
                    if (hp != null && hp.Penalty > 0 && ParentObject.hitpoints > 0)
                    {
                        var s = SpecDef; int n = QebBodyMath.Regen(R, ParentObject.baseHitpoints, Major, s == null ? 1.0 : s.Regen, ref regenCarry);
                        if (n > 0) ParentObject.Heal(n, Message: false, FloatText: false);
                    }
                }
            }
            catch (Exception x) { MetricsManager.LogError("QebBody.Regen: " + x); }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(CommandEvent E)
        {
            if (E.Command == QebBodyCore.ArtCommand) { QebBodyArts.Use(this); return false; }
            return base.HandleEvent(E);
        }
    }
}
