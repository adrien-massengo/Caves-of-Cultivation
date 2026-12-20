// v0.9.0 Human Cultivation Foundations - the cultivator's state, the Qi absorption action and the realm combat hooks.
//
// WHAT (docs/v090_human_cultivation/DESIGN.md):
//   QebCultivation (IPart on the Human Cultivator body, blueprint QEB_Cv_Body)
//     Stage 0..27, accumulated Progress, spiritual energy SE (the expendable reserve), talent, scripture + quality, breakthrough
//     attempts. All state is plain serialised fields of this one part (save-safe, namespaced by the part name); the game's own
//     StatShifter carries the attribute bonuses idempotently (SetStatShift with the same name replaces, never stacks).
//   QebCvCultivating (OngoingAction) is the active "Cultivate" command: one real turn per tick (1000 energy), interrupted by hostiles
//     (the engine's own autoact rule) or by taking damage. Absorption lives only in that action: waiting, reloading or resting never
//     produces Progress.
//   Combat: AttackerDealingDamageEvent (attacker side) and BeforeApplyDamageEvent (defender side) scale CREATURE-SOURCED damage by
//     QebCvMath.ScaleDamage. Environmental, starvation, poison-tick and self damage (no attacker) are never scaled.
// Verified symbols (decompile of 2.0.213.22): XRL.OngoingAction, XRL.World.Capabilities.AutoAct (Action, Interrupt), Physics.TakeDamage
//   event order (BeforeApplyDamageEvent -> AttackerDealingDamageEvent -> ... -> BeforeTookDamageEvent), IPart.StatShifter, BaseSkill.
using System;
using System.Collections.Generic;
using System.Text;
using System.Xml;
using Qud.API;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.Messages;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;

namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebCv
    {
        public const string OptionId = "OptionQebHumanCultivation", OpenCommand = "QebCvOpen", CultivateCommand = "QebCvCultivate", GenotypeId = "qeb.genotype.cultivator";
        public const string RealmProperty = "QebRealmStage";   // integration point: any creature may carry a stage-equivalent (default none = ordinary)
        static QebCvModel model;
        static string loadError;
        public static readonly string[] Attributes = { "Strength", "Agility", "Toughness", "Intelligence", "Willpower", "Ego" };

        public static QebCvModel Model { get { if (model == null) Load(); return model; } }
        public static QebCvRules R { get { return Model.Rules; } }
        public static string LoadError { get { return loadError; } }

        [ModSensitiveCacheInit]
        public static void Reset() { model = null; loadError = null; }

        static void Load()
        {
            try
            {
                var files = DataManager.GetXMLFilesWithRoot("qebCultivation");
                if (files.Count != 1) throw new InvalidOperationException("Exactly one qebCultivation file required, found " + files.Count);
                var doc = new XmlDocument(); doc.Load(files[0].Path);
                model = QebCvModel.Parse(doc);
            }
            catch (Exception x)
            {
                loadError = x.Message; MetricsManager.LogError("QebCv.Load: " + x);
                model = new QebCvModel();   // empty model: the cultivation part then declines to act instead of throwing every turn
                throw;
            }
        }

        public static bool Enabled()
        {
            try { return string.Equals(Options.GetOption(OptionId, "Yes"), "Yes", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return true; }
        }

        public static bool IsCultivator(GameObject o) { return o != null && o.HasPart<XRL.World.Parts.QebCultivation>(); }

        /// <summary>Offence multiplier G of any creature. A cultivator: its stage (with its scripture's specialisation); a creature that carries
        /// the QebRealmStage property: that stage; anything else: 1 (Early Mortal = the neutral element, so ordinary creatures and evolved Monsters
        /// are exactly as the base game and the Monster rules made them).</summary>
        public static double G(GameObject o, bool durability)
        {
            if (o == null) return 1.0;
            var cv = o.GetPart<XRL.World.Parts.QebCultivation>();
            if (cv != null) return durability ? cv.DefenceG() : cv.OffenceG();
            int st = o.GetIntProperty(RealmProperty, 0);
            return st <= 0 ? 1.0 : QebCvMath.Growth(R, st);
        }

        public static void Say(string msg) { try { MessageQueue.AddPlayerMessage(msg); } catch (Exception) { } }
    }

    /// <summary>The active "Cultivate" action (autoact). One tick = one game turn.</summary>
    public class QebCvCultivating : OngoingAction
    {
        public int Max = 500, Done;
        public string Why;
        public override string GetDescription() { return "cultivating"; }
        public override bool ShouldHostilesInterrupt() { return true; }
        public override string GetInterruptBecause() { return Why; }
        public override bool Continue()
        {
            var p = The.Player; var cv = p == null ? null : p.GetPart<XRL.World.Parts.QebCultivation>();
            if (cv == null) { Why = "you can no longer cultivate"; return false; }
            string block = cv.CultivateBlock();
            if (block != null) { Why = block; return false; }
            cv.CultivateTurn();
            Done++;
            p.UseEnergy(1000, "Cultivation");
            return true;
        }
        public override bool CanComplete()
        {
            var p = The.Player; var cv = p == null ? null : p.GetPart<XRL.World.Parts.QebCultivation>();
            return cv == null || Done >= Max || cv.ReadyToBreak() || cv.Saturated();
        }
        public override void Complete()
        {
            var p = The.Player; var cv = p == null ? null : p.GetPart<XRL.World.Parts.QebCultivation>(); if (cv == null) return;
            if (cv.ReadyToBreak())
            {
                string b = cv.BreakBlock();
                QebCv.Say(b == null ? "{{Y|You feel the stage give way at its edges. You are ready to attempt a breakthrough.}} (Cultivation screen: " + QebCvUi.KeyHint() + ")"
                    : "{{y|You have gathered all you can for this stage.}} " + b);
            }
            else if (cv.Saturated()) QebCv.Say("{{y|You can hold no more Qi for now.}}");
            else QebCv.Say("{{y|You finish your session of cultivation.}}");
        }
        public override void Interrupt() { if (!string.IsNullOrEmpty(Why)) QebCv.Say("{{r|Your cultivation is interrupted: " + Why + ".}}"); }
    }
}

namespace XRL.World.Parts
{
    [Serializable]
    public class QebCultivation : IPart
    {
        public int StateSchema = 1;
        public bool Started;                 // the origin start sequence (talent, scripture, sect, keepsakes) has run exactly once
        public string OriginId = "";
        public int Stage;                    // 0..27
        public double Progress;              // accumulated progress toward the next stage (never spent except by a failed major breakthrough)
        public double SE;                    // spiritual energy: the expendable reserve (spent by breakthroughs)
        public int Talent = -1;              // -1 = not chosen yet
        public string ScriptureId = "";
        public int Quality = 1;              // index into the model's qualities
        public long Seed;                    // deterministic breakthrough rolls
        public int Attempts;
        public long LockoutUntil;
        public double Carry;                 // fractional damage remainder
        public int Boost;                    // turns of spirit-stone absorption bonus left (spent only while cultivating)
        public int Strain;                   // consecutive-cultivation fatigue
        public long LastCultTurn;
        public long CultTurns;               // statistics
        public int Breakthroughs, Failures;
        public string Granted = "";          // ';'-separated keys of one-time grants (origin items, sect scriptures by rank) so none is repeated by loading or re-entering
        public Guid Ability = Guid.Empty;
        public string StartNote = "";        // what the start sequence did (shown in the Cultivation screen and diagnostics)

        QebCvModel M { get { return QebCv.Model; } }
        QebCvRules R { get { return QebCv.R; } }

        // ------------------------------------------------------------------ lifecycle
        void Setup()
        {
            try
            {
                if (Ability == Guid.Empty)
                    Ability = AddMyActivatedAbility("Cultivate", QebCv.CultivateCommand, "Cultivation",
                        "Spend turns drawing Qi into your body and refining it into Progress toward your next stage. Interrupted when a hostile comes into view or you are hurt. Open the Cultivation screen (" + QebCvUi.KeyHint() + ") to see what you have gathered and to attempt a breakthrough.",
                        "*", AffectedByWillpower: false, AIDisable: true);
            }
            catch (Exception x) { MetricsManager.LogError("QebCultivation.Setup: " + x); }
        }
        public override void Initialize() { base.Initialize(); Setup(); }
        public override void AddedAfterCreation() { base.AddedAfterCreation(); Setup(); }
        public override void Remove() { try { RemoveMyActivatedAbility(ref Ability); } catch (Exception) { } base.Remove(); }

        public override bool WantEvent(int ID, int cascade)
        {
            return ID == CommandEvent.ID || ID == BeginTakeActionEvent.ID || ID == AttackerDealingDamageEvent.ID || ID == BeforeApplyDamageEvent.ID
                || ID == ApplyEffectEvent.ID || ID == TookDamageEvent.ID || ID == AfterGameLoadedEvent.ID || base.WantEvent(ID, cascade);
        }

        public override bool HandleEvent(AfterGameLoadedEvent E)
        {
            try { if (Started) { Setup(); ApplyEffects(); } } catch (Exception x) { MetricsManager.LogError("QebCultivation.Loaded: " + x); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(BeginTakeActionEvent E)
        {
            if (!Started && ParentObject.IsPlayer() && ParentObject.CurrentCell != null && !ParentObject.CurrentZone.IsWorldMap())
            {
                try { QebCvStart.Run(this); }
                catch (Exception x) { MetricsManager.LogError("QebCvStart.Run: " + x); Started = true; StartNote = "start sequence failed: " + x.Message; }
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(CommandEvent E)
        {
            if (E.Command == QebCv.CultivateCommand) { if (ParentObject.IsPlayer()) StartCultivating(); return false; }
            if (E.Command == QebCv.OpenCommand) { if (ParentObject.IsPlayer() && Started) QebCvUi.Open(this); return false; }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(TookDamageEvent E)
        {
            try { if (ParentObject.IsPlayer() && AutoAct.Action is QebCvCultivating) AutoAct.Interrupt("you were hurt"); } catch (Exception) { }
            return base.HandleEvent(E);
        }

        // ------------------------------------------------------------------ stage, talent, scripture
        public QebCvTalent TalentDef { get { var m = M; return m.Talents.Count == 0 ? null : m.Talents[Talent < 0 ? 0 : Math.Min(Talent, m.Talents.Count - 1)]; } }
        public QebCvScripture ScriptureDef { get { return string.IsNullOrEmpty(ScriptureId) ? null : M.Scripture(ScriptureId); } }
        public int Major { get { return QebCvMath.Major(Stage); } }
        public string StageName { get { return QebCvMath.StageName(Stage); } }
        public bool IsOrdinary { get { return !Started; } }

        public struct Mults { public double Absorb, Refine, Capacity; public int GradeChance, Ceiling; public QebCvSpec Spec; public double Quality; }
        public Mults Multipliers()
        {
            var t = TalentDef; var sc = ScriptureDef; var r = new Mults { Spec = new QebCvSpec(), Quality = 1.0 };
            if (sc == null)
            {   // no scripture: bare breathing only (slow, inefficient, no ceiling beyond Qi Gathering)
                r.Absorb = t.Absorb * 0.5; r.Refine = 0.5; r.Capacity = t.Capacity; r.GradeChance = 0; r.Ceiling = 1;
            }
            else
            {
                var g = M.Grades[sc.Grade]; var sp = M.Specs[sc.Spec]; r.Spec = sp;
                r.Quality = M.Qualities[Math.Max(0, Math.Min(Quality, M.Qualities.Count - 1))].Mult;
                r.Absorb = t.Absorb * g.Absorb * r.Quality * sp.Absorb; r.Refine = g.Refine * sp.Refine; r.Capacity = t.Capacity * g.Capacity;
                r.GradeChance = g.Chance; r.Ceiling = g.Ceiling;
            }
            r.Absorb *= QebCvMath.CeilingAbsorb(R, Stage, r.Ceiling);
            return r;
        }
        public double OffenceG() { return QebCvMath.Growth(R, Stage) * Multipliers().Spec.Offense; }
        public double DefenceG() { return QebCvMath.Growth(R, Stage) * Multipliers().Spec.Durability; }
        public double Capacity() { return QebCvMath.Capacity(R, Stage, Multipliers().Capacity); }
        public double Need() { return QebCvMath.Need(R, Stage); }
        public double Cost() { return QebCvMath.BreakCost(R, Stage, Capacity()); }
        public int ChancePct() { var m = Multipliers(); return QebCvMath.BreakChance(R, Stage, TalentDef.Chance, m.GradeChance, m.Ceiling); }
        public int LevelRequired() { return QebCvMath.IsMajorStep(Stage) ? R.LevelReq[Math.Min(Major + 1, R.LevelReq.Length - 1)] : 0; }

        /// <summary>Environmental Qi multiplier of the current place (1 in the open; deeper levels a little more; sect lands and realms double).</summary>
        public double EnvMult()
        {
            try
            {
                var z = ParentObject.CurrentZone; if (z == null) return 1.0;
                int depth = z.Z > 10 ? z.Z - 10 : 0; bool sect = false, match = false; string sid = null;
                if (QebSects.Enabled())
                {
                    int infl; sid = QebSects.TerritoryOfZone(z.ZoneID, out infl); if (sid != null && infl >= 50) sect = true; else sid = null;
                    var rl = QebSects.RealmOfZone(z.ZoneID); if (rl != null) { sect = true; sid = rl.Anchor; }
                }
                if (sect && sid != null)
                {
                    string el = null; foreach (var s in M.Scriptures) if (s.Sect == sid) { el = s.Element; break; }
                    var mine = ScriptureDef; match = el != null && mine != null && mine.Element == el;
                }
                return QebCvMath.EnvQi(R, depth, sect, match);
            }
            catch (Exception) { return 1.0; }
        }

        public bool ReadyToBreak() { return Stage < QebCvMath.LastStage && Progress >= Need() - 1e-9 && SE >= Cost() - 1e-9; }
        public bool Saturated() { return Progress >= Need() - 1e-9 && SE >= Capacity() - 1e-9; }

        // ------------------------------------------------------------------ the action
        public string CultivateBlock()
        {
            if (!QebCv.Enabled()) return "human cultivation is turned off in the options";
            if (!Started) return "you have not begun your path yet";
            if (QebCv.LoadError != null) return "the cultivation data could not be read";
            if (Stage >= QebCvMath.LastStage && Saturated()) return null;
            return null;
        }

        public void StartCultivating()
        {
            var p = ParentObject;
            string b = CultivateBlock(); if (b != null) { Popup.ShowFail("You cannot cultivate: " + b + "."); return; }
            if (p.AreHostilesNearby()) { Popup.ShowFail("You cannot gather your mind with enemies close by."); return; }
            if (AutoAct.IsActive()) return;
            QebCv.Say("{{c|You settle into stillness and begin to draw in Qi.}}");
            AutoAct.Action = new QebCvCultivating();
            // Settling in takes a turn. The game starts an ongoing action at the beginning of the player's next turn, so the turn the command
            // was given in must end: without this the first session waited for another keypress, which then interrupted it (found in the first native run).
            p.UseEnergy(1000, "Cultivation");
        }

        /// <summary>One turn of cultivation (called only from QebCvCultivating.Continue, which also spends the turn's energy).</summary>
        public void CultivateTurn()
        {
            long now = XRLCore.CurrentTurn;
            if (LastCultTurn > 0 && now > LastCultTurn + 1) { long idle = now - LastCultTurn - 1; Strain = (int)Math.Max(0, Strain - idle / 2); }
            Strain++; LastCultTurn = now;
            var m = Multipliers(); double cap = Capacity(), absorbed, refined;
            double eff = QebCvMath.StrainEff(R, Strain), se = SE, pg = Progress;
            double stone = 1.0; if (Boost > 0) { stone = R.StoneMult; Boost--; }
            QebCvMath.Tick(R, Stage, m.Absorb * EnvMult() * stone, m.Refine, cap, eff, ref se, ref pg, out absorbed, out refined);
            SE = se; Progress = pg; CultTurns++;
        }

        // ------------------------------------------------------------------ breakthrough
        public string BreakBlock()
        {
            if (!QebCv.Enabled()) return "Human cultivation is turned off in the options.";
            if (Stage >= QebCvMath.LastStage) return "You stand at the Peak of Mahayana. No stage lies beyond it.";
            if (Progress < Need() - 1e-9) return "Progress " + (long)Progress + " of " + (long)Need() + ": you have not refined enough Qi yet.";
            if (SE < Cost() - 1e-9) return "Spiritual energy " + (long)SE + " of " + (long)Cost() + " needed: absorb more Qi to power the breakthrough.";
            int lv = LevelRequired(); if (lv > ParentObject.Level) return "You need to be level " + lv + " to enter " + M.Realms[Math.Min(Major + 1, 6)].Name + " (you are level " + ParentObject.Level + ").";
            if (XRLCore.CurrentTurn < LockoutUntil) return "Your meridians are still recovering (" + (LockoutUntil - XRLCore.CurrentTurn) + " turns).";
            if (ParentObject.AreHostilesNearby()) return "You cannot attempt a breakthrough with enemies close by.";
            return null;
        }

        /// <summary>Attempt the breakthrough. Requirements checked and the cost paid before anything changes; the roll is a pure function of the
        /// saved seed and attempt counter, so reloading an earlier save repeats the same outcome.</summary>
        public bool TryBreakthrough(out string text)
        {
            string block = BreakBlock(); if (block != null) { text = block; return false; }
            int chance = ChancePct(); double cost = Cost();
            int roll = QebCvMath.Roll(Seed, Attempts); Attempts++;
            SE = Math.Max(0, SE - cost);
            bool major = QebCvMath.IsMajorStep(Stage);
            if (chance >= 100 || roll < chance)
            {
                Stage++; Progress = 0; Breakthroughs++; ApplyEffects();
                SE = Math.Min(SE, Capacity());
                text = "{{Y|Breakthrough!}} You advance to {{W|" + StageName + "}}.";
                Feedback(major, true);
                return true;
            }
            Failures++; Progress = Math.Floor(Progress * (1.0 - R.FailProgressLoss)); SE = 0; LockoutUntil = XRLCore.CurrentTurn + R.FailLockoutTurns;
            var hp = ParentObject.GetStat("Hitpoints");
            if (hp != null) { int cur = hp.Value, hurt = Math.Min(cur - 1, (int)(cur * R.FailInjuryFrac)); if (hurt > 0) hp.Penalty += hurt; }
            text = "{{r|The breakthrough fails.}} The Qi rebounds through your meridians (" + roll + " against a " + chance + "% chance). You lose a quarter of your Progress, and must rest " + R.FailLockoutTurns + " turns.";
            Feedback(major, false);
            return false;
        }

        void Feedback(bool major, bool ok)
        {
            try
            {
                QebCv.Say(ok ? "{{Y|You break through to " + StageName + "!}}" : "{{r|Your breakthrough fails and the Qi rebounds.}}");
                ParentObject.ParticleText(ok ? "{{Y|Breakthrough}}" : "{{r|Rebound}}", ok ? 'Y' : 'r');
                if (ok && major)
                {
                    try { JournalAPI.AddAccomplishment("You broke through to the " + StageName + " stage of cultivation.", null, null, null, "general", MuralCategory.Generic, MuralWeight.Low, null, -1L, true); } catch (Exception) { }
                }
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ permanent but idempotent bonuses
        public void ApplyEffects()
        {
            try
            {
                var sh = StatShifter; int per = R.StatPerMajor * Major; var sc = ScriptureDef;
                string stat = null; int bonus = 0;
                if (sc != null) { QebCvElement el; if (M.Elements.TryGetValue(sc.Element, out el)) { stat = el.Stat; bonus = (sc.Grade + 1) * Major / 3; } }
                foreach (string a in QebCv.Attributes) sh.SetStatShift(a, per + (a == stat ? bonus : 0));
            }
            catch (Exception x) { MetricsManager.LogError("QebCultivation.ApplyEffects: " + x); }
        }

        public bool SetScripture(string id, int quality)
        {
            if (M.Scripture(id) == null) return false;
            ScriptureId = id; Quality = Math.Max(0, Math.Min(quality, M.Qualities.Count - 1));
            SE = Math.Min(SE, Capacity()); ApplyEffects();
            return true;
        }

        public bool Grant(string key) { var set = new HashSet<string>(Granted.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)); if (!set.Add(key)) return false; Granted = string.Join(";", set); return true; }
        public bool HasGrant(string key) { return new HashSet<string>(Granted.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)).Contains(key); }

        // ------------------------------------------------------------------ realm combat
        public override bool HandleEvent(AttackerDealingDamageEvent E)
        {
            try
            {
                if (Started && QebCv.Enabled() && E.Actor == ParentObject && E.Object != null && E.Object != ParentObject && E.Damage != null && E.Damage.Amount > 0)
                    E.Damage.Amount = QebCvMath.ScaleDamage(R, E.Damage.Amount, OffenceG(), QebCv.G(E.Object, true), ref Carry);
            }
            catch (Exception x) { MetricsManager.LogError("QebCultivation.Attack: " + x); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(BeforeApplyDamageEvent E)
        {
            try
            {
                // Defender side, only when the attacker is NOT itself a cultivator (the attacker's hook already applied the whole ratio).
                if (Started && QebCv.Enabled() && E.Object == ParentObject && E.Actor != null && E.Actor != ParentObject && E.Damage != null && E.Damage.Amount > 0
                    && !(E.Actor.HasPart<QebCultivation>() && QebCv.Enabled()))
                    E.Damage.Amount = QebCvMath.ScaleDamage(R, E.Damage.Amount, QebCv.G(E.Actor, false), DefenceG(), ref Carry);
            }
            catch (Exception x) { MetricsManager.LogError("QebCultivation.Defend: " + x); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(ApplyEffectEvent E)
        {
            try
            {
                if (!Started || !QebCv.Enabled() || E.Actor != ParentObject || E.Effect == null) return base.HandleEvent(E);
                var f = E.Effect;
                if (!f.IsOfType(Effect.TYPE_NEGATIVE) || f.IsOfType(Effect.TYPE_METABOLIC) || f.IsOfType(Effect.TYPE_VOLUNTARY) || f.IsOfType(Effect.TYPE_EQUIPMENT)) return base.HandleEvent(E);
                int pct = M.Realms[Math.Min(Major, M.Realms.Count - 1)].ResistPct;
                if (pct > 0 && Stat.Random(1, 100) <= pct)
                {
                    if (ParentObject.IsPlayer()) QebCv.Say("{{c|Your Qi shrugs off " + (f.DisplayName ?? "the affliction") + ".}}");
                    return false;
                }
            }
            catch (Exception x) { MetricsManager.LogError("QebCultivation.Resist: " + x); }
            return base.HandleEvent(E);
        }
    }
}

namespace XRL.World.Parts.Skill
{
    /// <summary>The Cultivation skill: granted free at character creation to the Human Cultivator genotype; no other creature can learn it.</summary>
    [Serializable]
    public class QebCvSkill : BaseSkill
    {
        public override bool MeetsRequirements(GameObject Object, bool ShowPopup)
        {
            bool ok = Object != null && Object.HasPart<QebCultivation>();
            if (!ok && ShowPopup) Popup.ShowFail("Only a Human Cultivator can learn Cultivation.");
            return ok;
        }
        public override bool IsVisibleFor(GameObject Object, string Context) { return Object != null && Object.HasPart<QebCultivation>() && base.IsVisibleFor(Object, Context); }
    }

    [Serializable]
    public class QebCvSkill_Qi : BaseSkill
    {
        public override bool MeetsRequirements(GameObject Object, bool ShowPopup) { return Object != null && Object.HasPart<QebCultivation>(); }
        public override bool IsVisibleFor(GameObject Object, string Context) { return Object != null && Object.HasPart<QebCultivation>() && base.IsVisibleFor(Object, Context); }
    }
}
