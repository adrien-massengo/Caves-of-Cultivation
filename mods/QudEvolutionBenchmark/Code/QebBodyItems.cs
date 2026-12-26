// v0.9.4 Body Cultivation - the goods: manual and medicine parts, one dose (all or nothing), the raw body core and the medicinal bath.
// Order of every use: everything is checked first (also for a body that has no state yet), then exactly one unit is taken, then plain numbers are written. A refused use
// changes nothing; a unit that cannot be taken leaves no new state behind.
using System;
using System.Collections.Generic;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Effects;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static class QebBodyMedicines
    {
        static QebBodyModel M { get { return QebBodyCore.Model; } }
        static QebBodyRules R { get { return QebBodyCore.R; } }

        public const string CoreCmd = "QebBodyAbsorbCore";
        /// <summary>A hunting core a body can absorb: a spiritual core of a beast, brood, devouring or draconic family.</summary>
        public static bool IsBodyCore(GameObject o)
        {
            if (o == null || o.GetTag("QebMatCategory", "") != "spiritual-core") return false;
            string f = o.GetTag("QebMatCoreFamily", ""); return f == "beast" || f == "brood" || f == "devouring" || f == "draconic";
        }

        /// <summary>What one unit of a medicine or a body core gives (null = it is neither). A core of grade g: half the Essence of the refined blood of the nearest grade, no scald.</summary>
        public static QebBodyDose DoseOf(GameObject o)
        {
            if (o == null) return null;
            if (o.HasPart<QebBodyMedicine>()) return M.Dose(o.Blueprint);
            if (!IsBodyCore(o)) return null;
            int g; if (!int.TryParse(o.GetTag("QebMatGrade", "0"), out g)) g = 0;
            var blood = M.Dose("blood", Math.Max(1, Math.Min(4, g)));
            return blood == null ? null : new QebBodyDose { Kind = "core", Grade = blood.Grade, Essence = blood.Essence / 2 };
        }

        /// <summary>Why this dose would be refused now (null = it would be taken).</summary>
        public static string Block(GameObject p, QebBodyDose d)
        {
            string b = QebBodyCore.Refusal(p); if (b != null) return b;
            if (d == null) return "This is no medicine of the body.";
            var body = QebBodyCore.Of(p); var r = R; int stage = body == null ? 0 : body.Stage;
            double ecap = QebBodyMath.EssenceCap(r, QebCv.R, stage), have = body == null ? 0 : body.Essence, vcap = QebBodyMath.VigorCap(r, stage), vigor = body == null ? vcap : body.VigorNow();
            if (d.Kind == "bath")
            {
                if (body != null && body.BathLeft > 0) return "A bath is already drawn. Finish it first (Body screen).";
                if (p.AreHostilesNearby()) return "You cannot lie in a bath with enemies close by.";
                if (AutoAct.IsActive()) return "You are busy.";
            }
            if (d.Tire > 0 && vigor < d.Tire / 100.0 * vcap) return "You are too tired for it: it takes " + (long)(d.Tire / 100.0 * vcap) + " Vigor, and you have " + (long)vigor + ".";
            if (d.Mend > 0) { var res = QebEcoBoon.FindResidue(p); if (res != null) return "Your meridians still ring from the last restorative; wait " + res.Duration + " more turn" + (res.Duration == 1 ? "" : "s") + "."; }
            bool rests = d.Kind != "bath" && d.Vigor > 0;
            if (QebBodyMath.Fits(r, d.Essence, ecap - have) || rests && QebBodyMath.Fits(r, d.Vigor / 100.0 * vcap, vcap - vigor) || d.Mend > 0 && QebBodyMath.Fits(r, d.Mend / 100.0 * p.baseHitpoints, p.baseHitpoints - p.hitpoints)) return null;
            return "You hold " + (long)have + " Essence of " + (long)ecap + ": less than half of this dose would fit" + (rests ? ", and you are not tired enough for its other half" : d.Mend > 0 ? ", and you are not wounded enough for its other half" : "") + ". It is not used.";
        }

        /// <summary>Use one unit: checked, then taken by 'consume', then given. False = nothing changed.</summary>
        public static bool Use(GameObject p, QebBodyDose d, string name, Func<bool> consume, out string text)
        {
            text = Block(p, d); if (text != null) return false;
            bool added = QebBodyCore.Of(p) == null; var body = QebBody.Require(p);
            bool taken = false; try { taken = consume(); } catch (Exception x) { MetricsManager.LogError("QebBodyMedicines.consume: " + x); }
            if (!taken) { if (added) p.RemovePart(body); text = "The " + name + " could not be used and was not used up."; return false; }
            text = Give(body, d, name);
            return true;
        }

        static string Give(QebBody body, QebBodyDose d, string name)
        {
            var p = body.ParentObject; body.Begun = true;
            double cap = body.EssenceCap(), vcap = body.VigorCap();
            if (d.Kind == "bath")
            {
                body.BathLeft = d.Essence; body.BathPerTurn = d.Essence / Math.Max(1, d.Turns); body.BathVigor = d.Vigor / 100.0 * vcap; body.BathName = name;
                return "You draw a " + name + " and lower yourself into it.";
            }
            double before = body.Essence; body.Essence = Math.Min(cap, body.Essence + d.Essence);
            string s = "The " + name + " goes into your flesh: " + (long)(body.Essence - before) + " Essence";
            if (d.Vigor > 0) { double v = body.VigorNow(), nv = Math.Min(vcap, v + d.Vigor / 100.0 * vcap); body.SetVigor(nv, XRLCore.CurrentTurn); s += " and " + (long)(nv - v) + " Vigor"; }
            if (d.Tire > 0) { double v = body.VigorNow(), nv = Math.Max(0, v - d.Tire / 100.0 * vcap); body.SetVigor(nv, XRLCore.CurrentTurn); s += ", for " + (long)(v - nv) + " Vigor"; }
            if (d.Mend > 0 && p.hitpoints < p.baseHitpoints)
            {
                int had = p.hitpoints; p.Heal(Math.Max(1, (int)(p.baseHitpoints * d.Mend / 100.0)), Message: false, FloatText: true); p.ApplyEffect(new QebPillResidue(QebEcoBoon.ResidueTurns)); s += " and " + (p.hitpoints - had) + " hit points";
            }
            s += ".";
            if (d.Scald > 0)
            {
                var hp = p.GetStat("Hitpoints");
                if (hp != null) { int cur = hp.Value, hurt = Math.Min(cur - 1, (int)(cur * d.Scald / 100.0)); if (hurt > 0) { hp.Penalty += hurt; s += " It scalds you (" + hurt + " hit points)."; } }
            }
            return s;
        }

        /// <summary>Use of one unit of this object (a carried or nearby medicine, or a body core): the item's own action and the Body screen both come here.</summary>
        public static bool UseItem(GameObject actor, GameObject item)
        {
            if (actor == null || item == null) return false;
            var d = DoseOf(item); string name = item.GetDisplayName(Stripped: true, Single: true);
            string block = item.IsTemporary ? "It is not real enough to nourish you." : Block(actor, d);
            if (block != null) { if (actor.IsPlayer()) Popup.ShowFail(block); return false; }
            if (d.Kind == "core" && actor.IsPlayer() && Popup.ShowYesNo("Absorb the " + name + " into your body? It is used up and gives " + (long)d.Essence + " Essence, half of what refined beast blood of its grade would give.") != DialogResult.Yes) return false;
            string text;
            if (!Use(actor, d, name, () => { var one = item.SplitFromStack(); one.Obliterate(); return true; }, out text)) { item.CheckStack(); if (actor.IsPlayer()) Popup.ShowFail(text); return false; }
            QebCv.Say("{{C|" + text + "}}");
            if (d.Kind == "bath") Soak(actor);
            else { QebSafeFx.Float(actor, "Essence", 'R'); actor.UseEnergy(1000, "Item"); }
            return true;
        }

        /// <summary>Why the soak cannot go on (null = it can).</summary>
        public static string SoakBlock(QebBody body)
        {
            string b = QebBodyCore.Refusal(body.ParentObject); if (b != null) return b;
            if (body.BathLeft <= 0) return "No bath is drawn.";
            if (body.Essence >= body.EssenceCap() - 1e-9) return "You can hold no more Essence now. The water keeps the rest.";
            return null;
        }

        /// <summary>One turn in the water: a share of the Essence and, with it, of the Vigor. What does not fit stays in the water.</summary>
        public static void SoakTurn(QebBody body)
        {
            double take = Math.Min(Math.Min(body.BathPerTurn, body.BathLeft), body.EssenceCap() - body.Essence); if (!(take > 0)) return;
            double vigor = body.BathVigor * take / body.BathLeft;
            body.Essence += take; body.BathLeft -= take; body.BathVigor -= vigor;
            body.SetVigor(body.VigorNow() + vigor, XRLCore.CurrentTurn);
            if (body.BathLeft <= 1e-6) { body.BathLeft = 0; body.BathPerTurn = 0; body.BathVigor = 0; body.BathName = ""; }
        }

        /// <summary>Lie down in the drawn water (also to go on after an interruption). The turn the command was given in ends here.</summary>
        public static bool Soak(GameObject p)
        {
            var body = QebBodyCore.Of(p); if (body == null) return false;
            string b = SoakBlock(body) ?? (p.AreHostilesNearby() ? "You cannot lie in a bath with enemies close by." : null);
            if (b != null) { if (p.IsPlayer()) Popup.ShowFail(b); return false; }
            QebBodyArts.Fx(p, "fx_bath", "Soaking", 'C');
            AutoAct.Action = new QebBodySoaking(p);
            p.UseEnergy(1000, "Body Cultivation");
            return true;
        }
    }

    public class QebBodySoaking : QebBodyAction
    {
        public QebBodySoaking(GameObject actor) : base(actor) { Max = int.MaxValue; }
        public override string GetDescription() { return "soaking"; }
        protected override string Broken { get { return "Your bath"; } }
        protected override string Kept { get { return " The water keeps what is left."; } }
        protected override bool Turn(QebBody body) { Why = QebBodyMedicines.SoakBlock(body); if (Why != null) return false; QebBodyMedicines.SoakTurn(body); return true; }
        protected override bool Finished(QebBody body) { return body.BathLeft <= 0 || body.Essence >= body.EssenceCap() - 1e-9; }
        protected override void Finish(QebBody body) { QebCv.Say(body.BathLeft <= 0 ? "{{c|The water has given all it had. You climb out.}}" : "{{c|You can hold no more. The water keeps the rest.}}"); }
    }
}

namespace XRL.World.Parts
{
    /// <summary>A body refinement manual. Studying it takes turns; it is not used up.</summary>
    [Serializable]
    public class QebBodyManual : QebVersionedPart
    {
        protected override int CurrentVersion { get { return 1; } }
        public string Method = "";
        public const string Cmd = "QebBodyStudy";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID; }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (E.Actor != null && E.Actor.HasPart<QebCultivation>()) E.AddAction("QebBodyStudy", "study body method", Cmd, Key: 's', FireOnActor: false);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            if (E.Actor != null) QebBody.StartStudy(E.Actor, Method);
            return false;
        }
    }

    /// <summary>Refined beast blood, medicinal bath, tendon-tempering pill. What it gives is data (BodyCultivation.xml, by blueprint). One use takes one unit.</summary>
    [Serializable]
    public class QebBodyMedicine : QebVersionedPart
    {
        protected override int CurrentVersion { get { return 1; } }
        public string Kind = "";
        public int Grade;
        public const string Cmd = "QebBodyUse";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID; }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (E.Actor != null && E.Actor.HasPart<QebCultivation>()) E.AddAction("QebBodyUse", "use", Cmd, Key: 'u', FireOnActor: false);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            QebBodyMedicines.UseItem(E.Actor, ParentObject);
            return false;
        }
    }
}
