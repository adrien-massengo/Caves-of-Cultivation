// v0.9.0 Human Cultivation Foundations + v0.9.1 Cultivation Scriptures - the cultivator's state, the Qi absorption and study actions, learned scriptures,
// mastery, scripture properties and the realm combat hooks.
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
                var doc = QebXml.Load("qebCultivation"); QebXml.Check(doc.DocumentElement, "scripture", "Id", "Spec", "Element");
                foreach (var r in new[] { "realm", "talent", "grade", "spec", "element", "prop", "mastery", "origin" }) QebXml.Check(doc.DocumentElement, r);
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
        /// the QebRealmStage property: that stage; a Monster: the first step of the realm of its evolution stage (v0.9.7); anything else: 1 (Early Mortal = the
        /// neutral element). Only the hooks of a cultivator ask, so fights without one are exactly as the base game and the Monster rules made them.</summary>
        public static double G(GameObject o, bool durability)
        {
            if (o == null) return 1.0;
            var cv = o.GetPart<XRL.World.Parts.QebCultivation>();
            if (cv != null) return durability ? cv.DefenceG() : cv.OffenceG();
            int st = StageOf(o);
            return st <= 0 ? 1.0 : QebCvMath.Growth(R, st);
        }

        /// <summary>v0.9.7: evolution stage 0 to 5 of a Monster, the player's or a wild one; 0 for everybody else. No limit by level: each evolution sets the level back to 1.</summary>
        public static int MonsterStage(GameObject o)
        {
            if (o == null) return 0;
            if (o.HasPart<XRL.World.Parts.QebEvolutionPart>()) return Math.Max(0, Math.Min(5, o.GetIntProperty("QebRank")));
            var wild = o.GetPart<XRL.World.Parts.QebWildForm>(); return wild == null ? 0 : Math.Max(0, Math.Min(5, wild.Stage));
        }
        /// <summary>One line for the player's own Monster; null while it is ordinary.</summary>
        public static string MonsterLine(GameObject o)
        {
            int s = Enabled() ? MonsterStage(o) : 0; return s <= 0 ? null : "In a fight with a cultivator you count as " + QebCvMath.RealmNames[s] + ".";
        }
        /// <summary>What a cultivator reads of a wild Monster, with the same limit as for other cultivators; null for every other viewer.</summary>
        public static string MonsterLook(GameObject o)
        {
            if (!Enabled() || o == null) return null; int s = Math.Max(MajorOf(o), 0); var me = The.Player; var mine = me == null ? null : me.GetPart<XRL.World.Parts.QebCultivation>();
            if (s <= 0 || mine == null || !mine.Started || IsCultivator(o)) return null;
            return "\n{{c|Realm:}} " + (s - MajorOf(me) < QebCvNpcWorld.Model.Rules.HideRealmGap ? "it counts as " + QebCvMath.RealmNames[s] + "." : "you cannot gauge it; it is like standing at the foot of a mountain.");
        }
        /// <summary>Realm stage of somebody who does not cultivate: a given one goes first, then the evolution stage. 0 = ordinary.</summary>
        static int StageOf(GameObject o) { int st = o.GetIntProperty(RealmProperty, 0); return st > 0 ? st : QebCvMath.MinorsPer * MonsterStage(o); }

        /// <summary>The offence of an author, kept as one whole number for harm that may outlive them: hundredths of G, plus one. 0 = not recorded (v0.9.3 and older).</summary>
        public static int Offence(GameObject o) { return 1 + (int)Math.Min(2e9, Math.Round(100 * G(o, false))); }
        /// <summary>The realm ratio for harm whose author is gone. An unrecorded author counts as an ordinary one.</summary>
        public static int ScaleLeft(int amount, int offence, GameObject target, ref double carry)
        {
            if (!Enabled() || target == null) return amount;
            return QebCvMath.ScaleDamage(R, amount, offence <= 0 ? 1.0 : (offence - 1) / 100.0, G(target, true), ref carry);
        }

        public static void Say(string msg) { try { MessageQueue.AddPlayerMessage(msg); } catch (Exception) { } }

        /// <summary>Major realm of any creature: a cultivator's own (the higher of spirit and body), the stage equivalent a creature carries, the evolution stage of a Monster, else 0 (ordinary).</summary>
        public static int MajorOf(GameObject o)
        {
            if (o == null) return 0;
            var cv = o.GetPart<XRL.World.Parts.QebCultivation>(); if (cv != null) return HighMajor(cv);
            int st = StageOf(o); return st <= 0 ? 0 : QebCvMath.Major(st);
        }

        /// <summary>How strong a cultivator judges another creature to be, for its decisions only (never for damage): the realm of one who has begun, the evolution stage of a Monster, else the realm its level would suit.</summary>
        public static int LikelyMajor(GameObject o)
        {
            var cv = o.GetPart<XRL.World.Parts.QebCultivation>(); if (cv != null && cv.Started) return HighMajor(cv);
            int stage = MonsterStage(o); if (stage > 0) return stage;
            int m = 0; for (int i = 1; i < R.LevelReq.Length; i++) if (o.Level >= R.LevelReq[i]) m = i; return m;
        }

        static int HighMajor(XRL.World.Parts.QebCultivation cv)
        {
            var body = QebBodyCore.Folding(cv.ParentObject); return body == null ? cv.Major : Math.Max(cv.Major, body.Major);
        }

        /// <summary>Artisan thrift: units the actor's active scripture saves on the largest ingredient of an alchemy or refinement operation (0 or 1; bounded by the data).</summary>
        public static int Thrift(GameObject actor)
        {
            try
            {
                var cv = actor == null ? null : actor.GetPart<XRL.World.Parts.QebCultivation>(); if (cv == null || !cv.Started || !Enabled()) return 0;
                double v = cv.Prop("thrift"); double cap; if (!Model.Bounds.TryGetValue("thrift", out cap)) cap = 1;
                return (int)Math.Min(cap, Math.Floor(v));
            }
            catch (Exception) { return 0; }
        }

        // diagnostics read by the test controller (never saved)
        public static int ResistChecks, ResistBlocked, StudyTurnsRun;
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

    /// <summary>The active "study a scripture" action: one real turn per tick; progress is saved on the character, so an interruption keeps what was done.</summary>
    public class QebCvStudying : OngoingAction
    {
        public string Id; public int Done;
        public string Why;
        int lastHp = -1; bool told;      // v0.9.3 (A1): see QebMaStudying
        static QebCvStudying last; static long lastTurn;
        public static void Hurt() { var a = last; last = null; try { if (a != null && !a.told && The.Game != null && The.Game.Turns - lastTurn <= 1) { a.told = true; QebCv.Say("{{r|Your study is interrupted: you were hurt. What you have understood is kept.}}"); } } catch (Exception) { } }
        // - the game cancels the action on injury without a reason, so it is found here and told once
        public QebCvStudying() { try { lastHp = The.Player == null ? -1 : The.Player.hitpoints; } catch (Exception) { } }
        public override string GetDescription() { return "studying"; }
        public override bool ShouldHostilesInterrupt() { return true; }
        public override string GetInterruptBecause() { return null; }
        public override bool Continue()
        {
            var p = The.Player; var cv = p == null ? null : p.GetPart<XRL.World.Parts.QebCultivation>();
            if (cv == null) { Why = "you can no longer study"; return false; }
            string block = cv.StudyTurnBlock(Id);
            if (block != null) { Why = block; return false; }
            cv.StudyTurn(Id); Done++; QebCv.StudyTurnsRun++;
            p.UseEnergy(1000, "Study"); lastHp = p.hitpoints;
            return true;
        }
        public override bool CanComplete() { var p = The.Player; var cv = p == null ? null : p.GetPart<XRL.World.Parts.QebCultivation>(); return cv == null || cv.StudyDone(Id); }
        public override void Complete() { var p = The.Player; var cv = p == null ? null : p.GetPart<XRL.World.Parts.QebCultivation>(); if (cv != null) cv.FinishStudy(Id); }
        public override void Interrupt()
        {
            var p = The.Player; if (p == null || told) return;
            try { last = this; lastTurn = The.Game.Turns; } catch (Exception) { }
            string why = Why; if (string.IsNullOrEmpty(why) && lastHp >= 0 && p.hitpoints < lastHp) why = "you were hurt";
            if (string.IsNullOrEmpty(why)) return;
            told = true; QebCv.Say("{{r|Your study is interrupted: " + why + ". What you have understood is kept.}}");
        }
    }
}

namespace XRL.World.Parts
{
    /// <summary>The v0.9.1 scripture state of a cultivator (see QebCultivation). A separate part so that saves written by v0.9.0, which have no such part, still load.</summary>
    [Serializable]
    public class QebCvKeep : IPart
    {
        public string Knowledge = "", Seen = "", StudyProg = "";
        public double ActivePts, ActiveIns;
        public int Settle;
        public int LastMastery = -1;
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
        // ---- v0.9.1 (StateSchema 2). The game reads a saved part field by field from a length-prefixed block, so a field added to THIS class makes every v0.9.0 save fail to load
        // (found by the native migration test). The new state therefore lives in the companion part QebCvKeep, which a v0.9.0 save simply does not contain; Migrate() fills it from
        // the old single scripture. These properties keep the rest of the code unchanged.
        QebCvKeep Keep { get { return ParentObject.RequirePart<QebCvKeep>(); } }
        public string Knowledge { get { return Keep.Knowledge; } set { Keep.Knowledge = value; } }           // learned scriptures: 'id:quality:points:insight;...'
        public string Seen { get { return Keep.Seen; } set { Keep.Seen = value; } }                         // discovered scripture ids (';'-separated)
        public string StudyProg { get { return Keep.StudyProg; } set { Keep.StudyProg = value; } }          // 'id=turns;...' study progress (kept when a study is interrupted)
        public double ActivePts { get { return Keep.ActivePts; } set { Keep.ActivePts = value; } }          // mastery points of the active scripture
        public double ActiveIns { get { return Keep.ActiveIns; } set { Keep.ActiveIns = value; } }          // the share of them that came from insight (cores)
        public int Settle { get { return Keep.Settle; } set { Keep.Settle = value; } }                      // cultivation turns until a newly taken-up scripture has settled
        public int LastMastery { get { return Keep.LastMastery; } set { Keep.LastMastery = value; } }       // mastery stage last announced for the active scripture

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
                // v0.9.7 (F21). An ability from an older save gets it when the save is loaded: once drawn, the game keeps a letter without a tile there, and copies of it for the other states.
                var entry = MyActivatedAbility(Ability);
                if (entry != null && (entry.UITileDefault == null || string.IsNullOrEmpty(entry.UITileDefault.Tile))) { entry.UITileDefault = QebTint.Ability("QEB/Cultivation/skill_cultivation.png"); entry.UITileToggleOn = entry.UITileCoolingDown = entry.UITileDisabled = null; }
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
            try { if (Started) { Migrate(); Setup(); ApplyEffects(); if (QebMa.Peek(ParentObject) != null) QebMa.Sync(ParentObject); } } catch (Exception x) { MetricsManager.LogError("QebCultivation.Loaded: " + x); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(BeginTakeActionEvent E)
        {
            if (Started && shown != (QebCv.Enabled() ? 1 : 2)) ApplyEffects();   // the option was switched
            if (Started) QebOrbit.Sync(ParentObject);    // v0.9.5: the floating places of an orbit method; before the artifacts, which may lose one
            if (Started) QebArs.Sync(ParentObject);      // v0.9.5: a changed realm, option or order of wearing; writes only differences
            if (ParentObject.IsPlayer() && ParentObject.CurrentCell != null && !ParentObject.CurrentZone.IsWorldMap() && QebCvStart.Due(this))
                QebCvStart.Run(this);      // reports its own errors
            try { if (Started && ParentObject.IsPlayer() && QebMa.Enabled() && ParentObject.CurrentCell != null && !ParentObject.CurrentZone.IsWorldMap() && (QebMa.Peek(ParentObject) == null || !QebMa.Peek(ParentObject).HasGrant("ma.start"))) QebMa.StartGrants(ParentObject); }
            catch (Exception x) { MetricsManager.LogError("QebMa.StartGrants: " + x); }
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
            try { if (ParentObject.IsPlayer() && (AutoAct.Action is QebCvCultivating || AutoAct.Action is QebCvStudying || AutoAct.Action is QebMaStudying || AutoAct.Action is QebBodyAction)) { var ms = AutoAct.Action as QebMaStudying; if (ms != null) ms.Why = "you were hurt"; var ba = AutoAct.Action as QebBodyAction; if (ba != null) ba.Why = "you were hurt"; AutoAct.Interrupt("you were hurt"); } else if (ParentObject.IsPlayer()) { QebMaStudying.Hurt(); QebCvStudying.Hurt(); QebBodyAction.Hurt(); } } catch (Exception) { }
            return base.HandleEvent(E);
        }

        // ------------------------------------------------------------------ stage, talent, scripture
        public QebCvTalent TalentDef { get { var m = M; return m.Talents.Count == 0 ? null : m.Talents[Talent < 0 ? 0 : Math.Min(Talent, m.Talents.Count - 1)]; } }
        public QebCvScripture ScriptureDef { get { return string.IsNullOrEmpty(ScriptureId) ? null : M.Scripture(ScriptureId); } }
        public int Major { get { return QebCvMath.Major(Stage); } }
        public string StageName { get { return QebCvMath.StageName(Stage); } }
        public bool IsOrdinary { get { return !Started; } }

        public struct Mults { public double Absorb, Refine, Capacity; public int GradeChance, Ceiling; public QebCvSpec Spec; public double Quality; public int Mastery; }
        /// <summary>Everything the active scripture, the talent and the mastery contribute (the place is added by EnvMult). Derived each call from the current state, never accumulated.</summary>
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
                r.Mastery = MasteryIdx(); var ms = M.Mastery[r.Mastery];
                r.Quality = M.QualityEff(Quality);
                r.Absorb = t.Absorb * g.Absorb * r.Quality * sp.Absorb * ms.Absorb;
                r.Refine = g.Refine * sp.Refine * (1.0 + sc.Prop("refine") / 100.0) * ms.Refine;
                r.Capacity = t.Capacity * g.Capacity * (1.0 + sc.Prop("cap") / 100.0) * ms.Capacity;
                r.GradeChance = g.Chance + (int)Math.Round(sc.Prop("steady")) + ms.Chance; r.Ceiling = g.Ceiling;
            }
            r.Absorb *= QebCvMath.CeilingAbsorb(R, Stage, r.Ceiling);
            return r;
        }
        public double Prop(string id) { var sc = ScriptureDef; return sc == null ? 0.0 : sc.Prop(id); }
        public int MasteryIdx() { var sc = ScriptureDef; return sc == null ? 0 : M.MasteryStage(sc.Grade, ActivePts); }
        // The realm factor is decided here and nowhere else. Body Cultivation is folded in by maximum, with the dual harmony (QebBody.FoldOffence), never multiplied on.
        public double OffenceG() { return OffenceG(false); }
        /// <summary>bodily: a packet the body itself drives (QebBodyCore.Bodily).</summary>
        public double OffenceG(bool bodily)
        {
            double g = QebCvMath.Growth(R, Stage) * Multipliers().Spec.Offense;
            var body = QebBodyCore.Folding(ParentObject); return body == null ? g : body.FoldOffence(Stage, g, bodily);
        }
        /// <summary>The same for one packet: what it is made of is looked at only when the body counts.</summary>
        double PacketG(IDamageEvent e)
        {
            double g = QebCvMath.Growth(R, Stage) * Multipliers().Spec.Offense;
            var body = QebBodyCore.Folding(ParentObject); return body == null ? g : body.FoldOffence(Stage, g, QebBodyCore.Bodily(e.Damage, e.Weapon, e.Projectile));
        }
        public double DefenceG()
        {
            double g = QebCvMath.Growth(R, Stage) * Multipliers().Spec.Durability;
            var body = QebBodyCore.Folding(ParentObject); return body == null ? g : body.FoldDefence(Stage, g);
        }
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
                    int infl; sid = QebSects.TerritoryOfZone(z.ZoneID, out infl); if (sid != null && infl >= QebSects.RichInfluence) sect = true; else sid = null;
                    var rl = QebSects.RealmOfZone(z.ZoneID); if (rl != null) { sect = true; sid = rl.Anchor; }
                }
                if (sect && sid != null)
                {
                    string el = null; foreach (var s in M.Scriptures) if (s.Sect == sid) { el = s.Element; break; }
                    var mine = ScriptureDef; match = el != null && mine != null && mine.Element == el;
                }
                double env = QebCvMath.EnvQi(R, depth, sect, match);
                var mine2 = ScriptureDef; if (mine2 != null) env *= M.EnvProduct(mine2, depth == 0, depth > 0, sect);
                return env;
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
            double eff = QebCvMath.StrainEff(R, Strain, 1.0 + Prop("fatigue") / 100.0), se = SE, pg = Progress;
            double stone = 1.0, quick = 1.0; if (Boost > 0) { stone = R.StoneMult; quick = R.StoneRefine; Boost--; }
            double settle = Settle > 0 ? R.SettleAbsorb : 1.0;
            QebCvMath.Tick(R, Stage, m.Absorb * EnvMult() * stone * settle, m.Refine, cap, eff, ref se, ref pg, out absorbed, out refined, quick);
            SE = se; Progress = pg; CultTurns++;
            if (Settle > 0) Settle--;
            // mastery grows only by practice: a turn that actually drew in or refined Qi (a saturated or blocked turn teaches nothing)
            if ((absorbed > 1e-6 || refined > 1e-6) && ScriptureDef != null) GainMastery(R.MasteryGain * (1.0 + Prop("mastery") / 100.0), false);
        }

        public void GainMastery(double pts, bool insight)
        {
            var sc = ScriptureDef; if (sc == null) return;
            double max = M.MasteryPoints(sc.Grade, M.Mastery.Count - 1);
            ActivePts = Math.Min(max, ActivePts + pts); if (insight) ActiveIns += pts;
            int now = MasteryIdx();
            if (LastMastery < 0) LastMastery = now;
            if (now > LastMastery)
            {
                LastMastery = now;
                QebCv.Say("{{Y|Your mastery of " + sc.Name + " deepens: " + M.Mastery[now].Name + ".}}");
                QebSafeFx.Float(ParentObject, M.Mastery[now].Name, 'Y');
            }
        }

        // ------------------------------------------------------------------ breakthrough
        public string BreakBlock()
        {
            if (!QebCv.Enabled()) return "Human cultivation is turned off in the options.";
            if (Stage >= QebCvMath.LastStage) return "You stand at the Peak of Mahayana. No stage lies beyond it.";
            if (Settle > 0) return "Your new scripture has not settled yet: " + Settle + " more turns of cultivation.";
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
            double soft = 1.0 - Math.Min(0.5, Prop("rebound") / 100.0);   // scripture recovery after failure (bounded)
            int lock_ = (int)Math.Round(R.FailLockoutTurns * soft);
            Failures++; Progress = Math.Floor(Progress * (1.0 - R.FailProgressLoss * soft)); SE = 0; LockoutUntil = XRLCore.CurrentTurn + lock_;
            var hp = ParentObject.GetStat("Hitpoints");
            if (hp != null) { int cur = hp.Value, hurt = Math.Min(cur - 1, (int)(cur * R.FailInjuryFrac * soft)); if (hurt > 0) hp.Penalty += hurt; }
            text = "{{r|The breakthrough fails.}} The Qi rebounds through your meridians (" + roll + " against a " + chance + "% chance). You lose " + (int)Math.Round(R.FailProgressLoss * soft * 100) + "% of your Progress, and must rest " + lock_ + " turns.";
            Feedback(major, false);
            return false;
        }

        void Feedback(bool major, bool ok)
        {
            try
            {
                QebCv.Say(ok ? "{{Y|You break through to " + StageName + "!}}" : "{{r|Your breakthrough fails and the Qi rebounds.}}");
                QebSafeFx.Float(ParentObject, ok ? "Breakthrough" : "Rebound", ok ? 'Y' : 'r');
                if (ok && major)
                {
                    try { JournalAPI.AddAccomplishment("You broke through to the " + StageName + " stage of cultivation.", null, null, null, "general", MuralCategory.Generic, MuralWeight.Low, null, -1L, true); } catch (Exception) { }
                }
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ derived bonuses (recomputed from scratch, never accumulated)
        [NonSerialized] int shown;   // what ApplyEffects last applied: 1 the realm, 2 nothing (option off), 0 not yet
        static readonly string[] StatProps = { "av", "dv", "ma", "heat", "cold", "move" };
        /// <summary>The attribute shifts of the realm and the element, and the passive properties of the ACTIVE scripture. Every key is set every time (0 clears it), so a changed scripture
        /// can never leave the previous scripture's bonus behind and calling this twice is the same as once. With Human cultivation turned off every key is 0:
        /// the character is an ordinary human until it is turned on again (realm, progress, scriptures and techniques are kept).</summary>
        public void ApplyEffects()
        {
            try
            {
                bool on = QebCv.Enabled(); shown = on ? 1 : 2;
                var sh = StatShifter; int per = on ? R.StatPerMajor * Major : 0; var sc = on ? ScriptureDef : null;
                string stat = null; int bonus = 0;
                if (sc != null) { QebCvElement el; if (M.Elements.TryGetValue(sc.Element, out el)) { stat = el.Stat; bonus = (sc.Grade + 1) * Major / 3; } }
                foreach (string a in QebCv.Attributes) sh.SetStatShift(a, per + (a == stat ? bonus : 0));
                foreach (string id in StatProps)
                {
                    QebCvProp def; if (!M.Props.TryGetValue(id, out def) || string.IsNullOrEmpty(def.Stat)) continue;
                    double cap; if (!M.Bounds.TryGetValue(id, out cap)) cap = 0;
                    int v = sc == null ? 0 : (int)Math.Min(cap, Math.Round(sc.Prop(id)));
                    sh.SetStatShift(def.Stat, id == "move" ? -v : v);   // MoveSpeed: a LOWER number is faster, so the 'light step' property subtracts
                }
            }
            catch (Exception x) { MetricsManager.LogError("QebCultivation.ApplyEffects: " + x); }
        }

        // ------------------------------------------------------------------ learned scriptures (knowledge), discovery, switching
        public sealed class Know { public string Id; public int Q; public double Pts, Ins; }
        public List<Know> KnowList()
        {
            var l = new List<Know>();
            foreach (var part in (Knowledge ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var f = part.Split(':'); if (f.Length < 4 || M.Scripture(f[0]) == null) continue;
                var k = new Know { Id = f[0] };
                int q; double pts, ins;
                int.TryParse(f[1], out q); double.TryParse(f[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pts); double.TryParse(f[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ins);
                k.Q = q; k.Pts = pts; k.Ins = ins; l.Add(k);
            }
            return l;
        }
        void WriteKnow(List<Know> l)
        {
            var sb = new StringBuilder();
            foreach (var k in l) { if (sb.Length > 0) sb.Append(';'); sb.Append(k.Id).Append(':').Append(k.Q).Append(':').Append(k.Pts.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(k.Ins.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)); }
            Knowledge = sb.ToString();
        }
        /// <summary>Flush the active scripture's live points into its knowledge entry (before saving the list or switching).</summary>
        void Sync(List<Know> l) { foreach (var k in l) if (k.Id == ScriptureId) { k.Pts = ActivePts; k.Ins = ActiveIns; k.Q = Quality; } }
        public Know KnowOf(string id)
        {
            var l = KnowList(); foreach (var k in l) if (k.Id == id) { if (id == ScriptureId) { k.Pts = ActivePts; k.Ins = ActiveIns; k.Q = Quality; } return k; }
            return null;
        }
        public bool Knows(string id) { if (string.IsNullOrEmpty(id)) return false; foreach (var k in KnowList()) if (k.Id == id) return true; return false; }
        public int KnownCount { get { return KnowList().Count; } }
        /// <summary>Mastery stage index of a learned scripture (-1 if not learned).</summary>
        public int MasteryOf(string id) { var k = KnowOf(id); var s = M.Scripture(id); return k == null || s == null ? -1 : M.MasteryStage(s.Grade, k.Pts); }

        /// <summary>Add a scripture to the learned list. Idempotent: knowing it already changes nothing (no second reward, no second mastery, no quality swap).</summary>
        public bool Learn(string id, int quality)
        {
            if (M.Scripture(id) == null || Knows(id)) return false;
            var l = KnowList(); Sync(l);
            l.Add(new Know { Id = id, Q = Math.Max(0, Math.Min(quality, M.Qualities.Count - 1)), Pts = 0, Ins = 0 }); WriteKnow(l);
            Discover(id); return true;
        }

        public bool IsDiscovered(string id)
        {
            if (Knows(id)) return true;
            foreach (var s in (Seen ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) if (s == id) return true;
            return false;
        }
        public void Discover(string id) { if (string.IsNullOrEmpty(id) || M.Scripture(id) == null || IsDiscovered(id)) return; Seen = string.IsNullOrEmpty(Seen) ? id : Seen + ";" + id; }

        /// <summary>Why a learned scripture cannot be taken up now (null = it can).</summary>
        public string SwitchBlock(string id, bool busyOk = false)
        {
            if (!QebCv.Enabled()) return "Human cultivation is turned off in the options.";
            if (!Started) return "You have not begun your path yet.";
            if (!Knows(id)) return "You have not learned that scripture.";
            if (id == ScriptureId) return "That is already your scripture.";
            if (ParentObject.AreHostilesNearby()) return "You cannot change your method with enemies close by.";
            if (!busyOk && AutoAct.IsActive()) return "You are busy.";
            return null;
        }

        /// <summary>Take up a learned scripture. Progress, fatigue, the lockout and the breakthrough seed are untouched; spiritual energy can only fall (to the new capacity), never rise;
        /// the old scripture's mastery is kept; every derived bonus is recomputed; the new method needs SettleTurns of cultivation before a breakthrough.</summary>
        public bool Activate(string id, bool free, out string text, bool busyOk = false)
        {
            text = null;
            if (!free) { text = SwitchBlock(id, busyOk); if (text != null) return false; }
            var s = M.Scripture(id); if (s == null || !Knows(id)) { text = "You have not learned that scripture."; return false; }
            var l = KnowList(); Sync(l);
            Know k = null; foreach (var x in l) if (x.Id == id) k = x;
            WriteKnow(l);
            double seBefore = SE;
            ScriptureId = id; Quality = k.Q; ActivePts = k.Pts; ActiveIns = k.Ins; LastMastery = MasteryIdx();
            double cap = Capacity(); double lost = Math.Max(0, SE - cap); SE = Math.Min(SE, cap);
            Settle = free ? 0 : R.SettleTurns;
            ApplyEffects();
            text = "You take up " + s.Name + " (" + M.Mastery[LastMastery].Name + ")." + (lost > 0.5 ? " " + (long)lost + " spiritual energy more than it can hold disperses." : "") + (Settle > 0 ? " It needs " + Settle + " turns of cultivation to settle." : "");
            if (!free) ParentObject.UseEnergy(R.SwitchCost, "Cultivation");
            return true;
        }

        /// <summary>Legacy entry used by the start sequence and fixtures: learn (if new) and take up at once, without a settling period.</summary>
        public bool SetScripture(string id, int quality)
        {
            if (M.Scripture(id) == null) return false;
            Learn(id, quality);
            if (id == ScriptureId) { Quality = Math.Max(0, Math.Min(quality, M.Qualities.Count - 1)); }
            string t; return id == ScriptureId ? true : Activate(id, true, out t);
        }

        /// <summary>Idempotent migration of a v0.9.0 character: the single active scripture becomes the first learned scripture with no mastery. Nothing else changes.</summary>
        public void Migrate()
        {
            if (StateSchema >= 2) { if (!string.IsNullOrEmpty(ScriptureId) && !Knows(ScriptureId) && M.Scripture(ScriptureId) != null) Learn(ScriptureId, Quality); return; }
            if (!string.IsNullOrEmpty(ScriptureId) && M.Scripture(ScriptureId) != null && !Knows(ScriptureId)) { Learn(ScriptureId, Quality); }
            ActivePts = 0; ActiveIns = 0; Settle = 0; LastMastery = MasteryIdx();
            StateSchema = 2;
        }

        // ------------------------------------------------------------------ study
        public int StudyNeed(QebCvScripture s) { return M.StudyNeed(s, Talent < 0 ? 0 : Talent, ParentObject.GetStatValue("Intelligence", 10), Major); }
        public int StudyDoneTurns(string id) { foreach (var part in (StudyProg ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) { int k = part.IndexOf('='); if (k > 0 && part.Substring(0, k) == id) { int v; int.TryParse(part.Substring(k + 1), out v); return v; } } return 0; }
        void SetStudy(string id, int v)
        {
            var l = new List<string>(); bool done = false;
            foreach (var part in (StudyProg ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) { int k = part.IndexOf('='); if (k > 0 && part.Substring(0, k) == id) { done = true; if (v > 0) l.Add(id + "=" + v); } else l.Add(part); }
            if (!done && v > 0) l.Add(id + "=" + v);
            StudyProg = string.Join(";", l);
        }
        public bool StudyDone(string id) { var s = M.Scripture(id); return s != null && StudyDoneTurns(id) >= StudyNeed(s); }
        /// <summary>The first carried manual of that scripture, or null.</summary>
        public GameObject Manual(string id)
        {
            try { foreach (var o in ParentObject.Inventory.GetObjectsDirect()) { var b = o.GetPart<QebScripture>(); if (b != null && b.ScriptureId == id) return o; } } catch (Exception) { }
            return null;
        }
        /// <summary>Why the study cannot start (null = it can).</summary>
        public string StudyBlock(string id)
        {
            if (!QebCv.Enabled()) return "Human cultivation is turned off in the options.";
            if (!Started) return "You have not begun your path yet.";
            var s = M.Scripture(id); if (s == null) return "The characters swim; you cannot make sense of them.";
            if (Knows(id)) return "You already know this scripture.";
            if (Manual(id) == null) return "You do not hold the book.";
            if (M.StudyBlocked(s, Major)) return "You are not ready for a " + M.Grades[s.Grade].Name + " scripture: you need the " + M.Realms[M.StudyMinMajor[s.Grade]].Name + " realm.";
            if (ParentObject.AreHostilesNearby()) return "You cannot gather your mind with enemies close by.";
            if (AutoAct.IsActive()) return "You are busy.";
            return null;
        }
        /// <summary>Per-turn check while studying (null = continue).</summary>
        public string StudyTurnBlock(string id)
        {
            if (!QebCv.Enabled()) return "human cultivation is turned off in the options";
            if (Knows(id)) return "you already know it";
            if (Manual(id) == null) return "you no longer hold the book";
            return null;
        }
        public void StartStudy(string id, int stones)
        {
            string b = StudyBlock(id); if (b != null) { if (ParentObject.IsPlayer()) Popup.ShowFail(b); return; }
            var s = M.Scripture(id); int need = StudyNeed(s);
            if (stones > 0)
            {   // spirit stones clarify the text: a bounded number of turns, paid in stones that are really consumed
                int use = StoneUses(id, stones);
                if (use > 0 && QebGoods.Take(ParentObject, "QEB_Cv_SpiritStone", use)) { SetStudy(id, StudyDoneTurns(id) + use * R.StudyStoneTurns); AddCredit(id, use * R.StudyStoneTurns); QebCv.Say("{{C|" + use + " spirit stone" + (use > 1 ? "s" : "") + " crumble; the text clears a little (" + use * R.StudyStoneTurns + " turns of study).}}"); }
            }
            QebCv.Say("{{c|You open " + s.Name + " and begin to study it (" + Math.Max(0, need - StudyDoneTurns(id)) + " turns remain).}}");
            AutoAct.Action = new QebCvStudying { Id = id };
            ParentObject.UseEnergy(1000, "Study");   // settling in takes the turn the command was given in (see StartCultivating)
        }
        /// <summary>How many spirit stones can still clarify this text (each one clears StudyStoneTurns turns; all together at most StudyStoneFrac of the whole). A short text takes none.</summary>
        public int StoneUses(string id, int stones)
        {
            var s = M.Scripture(id); if (s == null) return 0;
            int cap = (int)Math.Floor(StudyNeed(s) * R.StudyStoneFrac) - StudyCredit(id);
            int remain = StudyNeed(s) - StudyDoneTurns(id);   // never clarify more turns than are still to be studied
            return Math.Min(stones, Math.Max(0, Math.Min(cap, remain) / Math.Max(1, R.StudyStoneTurns)));
        }
        int StudyCredit(string id) { foreach (var part in (Granted ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) if (part.StartsWith("stc." + id + "=", StringComparison.Ordinal)) { int v; int.TryParse(part.Substring(5 + id.Length), out v); return v; } return 0; }
        void AddCredit(string id, int n)
        {
            var l = new List<string>(); bool done = false; int cur = StudyCredit(id);
            foreach (var part in (Granted ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) { if (part.StartsWith("stc." + id + "=", StringComparison.Ordinal)) { l.Add("stc." + id + "=" + (cur + n)); done = true; } else l.Add(part); }
            if (!done) l.Add("stc." + id + "=" + n);
            Granted = string.Join(";", l);
        }
        public void StudyTurn(string id) { SetStudy(id, StudyDoneTurns(id) + 1); }
        public void FinishStudy(string id)
        {
            var s = M.Scripture(id); if (s == null) return;
            var book = Manual(id); int q = 1; if (book != null) { var bp = book.GetPart<QebScripture>(); if (bp != null) q = bp.Quality; }
            bool isNew = Learn(id, q);
            if (isNew)
            {
                SetStudy(id, 0);
                QebCv.Say("{{Y|You have comprehended " + s.Name + ".}}");
                QebSafeFx.Float(ParentObject, "Comprehended", 'Y');
                if (ParentObject.IsPlayer() && Popup.ShowYesNo("You have learned {{W|" + s.Name + "}} (" + M.Grades[s.Grade].Name + ").\n\nTake it up as your scripture now?\nYour accumulated Progress is kept; your spiritual energy is limited to what it can hold; it needs " + R.SettleTurns + " turns of cultivation to settle. Your current scripture's mastery is kept and you may change back.") == DialogResult.Yes)
                { string t; if (Activate(id, false, out t, true)) QebCv.Say("{{Y|" + t + "}}"); else QebCv.Say("{{y|" + t + "}}"); }   // the study action is still the current action while it completes
            }
        }

        // ------------------------------------------------------------------ insight: spiritual cores deepen the ACTIVE scripture, up to a bounded share of the points to Perfected
        public string InsightBlock(GameObject core)
        {
            var sc = ScriptureDef; if (sc == null) return "You practise no scripture.";
            string cat = core == null ? "" : core.GetTag("QebMatCategory", "");
            if (cat != "spiritual-core" && cat != "affinity-essence") return "That is not a spiritual core or an essence.";
            if (ActiveIns + 0.5 >= M.InsightCap(sc.Grade)) return "This scripture has taken all the insight a core can give: the rest must be practised.";
            if (ActivePts + 0.5 >= M.MasteryPoints(sc.Grade, M.Mastery.Count - 1)) return "You have perfected this scripture.";
            return null;
        }
        public double InsightValue(GameObject core) { int g; if (!int.TryParse(core.GetTag("QebMatGrade", "0"), out g)) g = 0; double v = M.InsightPts[Math.Max(0, Math.Min(g, M.InsightPts.Length - 1))]; return core.GetTag("QebMatCategory", "") == "affinity-essence" ? Math.Floor(v / 2) : v; }
        public bool UseInsight(GameObject core, out string text)
        {
            text = InsightBlock(core); if (text != null) return false;
            var sc = ScriptureDef; double add = Math.Min(InsightValue(core), M.InsightCap(sc.Grade) - ActiveIns);
            GainMastery(add, true);
            text = "The core's qi settles into your practice of " + sc.Name + " (+" + (int)add + " mastery).";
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
                    E.Damage.Amount = QebCvMath.ScaleDamage(R, E.Damage.Amount, PacketG(E), QebCv.G(E.Object, true), ref Carry);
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
                if (!Started || !QebCv.Enabled() || E.Effect == null) return base.HandleEvent(E);
                var f = E.Effect;
                // only harmful effects; never beneficial, metabolic, voluntary or equipment effects (those stay untouched)
                if (!f.IsOfType(EffectType.Negative) || f.IsOfType(EffectType.Metabolic) || f.IsOfType(EffectType.Voluntary) || f.IsOfType(EffectType.Equipment)) return base.HandleEvent(E);
                var src = E.Actor;   // the effect's owner (ApplyEffect(effect, Owner)): null for the environment
                if (src == ParentObject) return base.HandleEvent(E);   // self-inflicted: never resisted
                int sm = (src != null && src.IsCreature) ? QebCv.MajorOf(src) : -1;
                int mine = QebCv.MajorOf(ParentObject);
                double pct = QebCvMath.ResistPercent(R, M.Realms[Math.Min(mine, M.Realms.Count - 1)].ResistPct, mine, sm);
                QebCv.ResistChecks++;
                if (pct > 0 && Stat.Random(1, 10000) <= (int)Math.Round(pct * 100))
                {
                    QebCv.ResistBlocked++;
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
