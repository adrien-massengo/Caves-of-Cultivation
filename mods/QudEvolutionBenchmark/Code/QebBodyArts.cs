// v0.9.4 Body Cultivation - the body arts: the active method grants one activated ability by its specialisation, paid in Vigor. A refused use costs nothing.
using System;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static class QebBodyArts
    {
        static QebBodyModel M { get { return QebBodyCore.Model; } }

        public static QebBodyArtDef Def(QebBody body) { var s = body.SpecDef; return s == null ? null : M.Arts[s.Art]; }
        /// <summary>What the art of the active method gives now (all zero without a method).</summary>
        public static QebBodyArtValues Values(QebBody body)
        {
            var m = body.MethodDef; var a = Def(body);
            return m == null || a == null ? default(QebBodyArtValues) : QebBodyMath.Art(m.Spec, m.Grade, body.Major, a.Turns);
        }
        public static string Describe(QebBodyArtValues v)
        {
            string s = "";
            if (v.AV != 0) s += "AV +" + v.AV + ", ";
            if (v.Strength != 0) s += "Strength +" + v.Strength + ", ";
            if (v.Move != 0) s += "move speed +" + v.Move + ", ";
            if (v.DV != 0) s += "DV +" + v.DV + ", ";
            if (v.Resist != 0) s += "heat, cold, electric and acid resistance +" + v.Resist + ", ";
            if (v.HealPct > 0) s += "heals " + v.HealPct.ToString("0.#") + "% of your maximum hit points each turn, ";
            return s + "for " + v.Turns + " turns";
        }

        /// <summary>Another source of mending on this creature (the undying art does not add to it).</summary>
        public static bool Mending(GameObject o) { return o.HasEffect<QebMaMend>() || o.HasEffect<QebRegenBoon>() || o.HasEffect<QebMechRegen>(); }

        static Guid Id(QebBody body) { Guid g; return Guid.TryParse(body.Ability, out g) ? g : Guid.Empty; }

        /// <summary>Keeps the one ability in step with the method, the realm and the option. It is hidden, never removed, so a cooldown cannot be reset by switching.</summary>
        public static void Sync(QebBody body)
        {
            try
            {
                var p = body.ParentObject; if (p == null) return;
                bool on = QebBodyCore.Enabled() && QebBodyCore.LoadError == null; var a = on ? Def(body) : null; bool show = a != null && body.Major >= 1;
                if (!show) p.RemoveEffect<QebBodyArt>();
                var id = Id(body); var entry = id == Guid.Empty ? null : p.GetActivatedAbility(id);
                if (entry == null)
                {
                    if (!show) return;
                    id = p.AddActivatedAbility(a.Name, QebBodyCore.ArtCommand, "Cultivation", Description: a.Text, Icon: "*", AffectedByWillpower: false, AIDisable: true);
                    body.Ability = id.ToString(); entry = p.GetActivatedAbility(id); if (entry == null) return;
                }
                entry.Visible = show;
                if (!show) return;
                var m = body.MethodDef;
                entry.DisplayName = a.Name; entry.Description = a.Text + " Now: " + Describe(Values(body)) + ". Costs " + a.Vigor + " Vigor, recovers in " + a.Cooldown + " turns.";
                entry.UITileDefault = ConsoleLib.Console.Renderable.UITile("QEB/Body/art_" + m.Spec + ".png");
            }
            catch (Exception x) { MetricsManager.LogError("QebBodyArts.Sync: " + x); }
        }

        /// <summary>The part is going: the ability and the running art with it.</summary>
        public static void Drop(QebBody body)
        {
            var p = body.ParentObject; if (p == null) return;
            p.RemoveEffect<QebBodyArt>();
            var id = Id(body); if (id != Guid.Empty) p.RemoveActivatedAbility(ref id);
            body.Ability = "";
        }

        /// <summary>Why the art cannot be used now (null = it can).</summary>
        public static string Block(QebBody body)
        {
            var p = body.ParentObject; string b = QebBodyCore.Refusal(p); if (b != null) return b;
            var m = body.MethodDef; var a = Def(body); if (m == null || a == null) return "You practise no body method.";
            if (body.Major < 1) return "A body art needs the " + M.Realms[1].Name + " realm of the body.";
            if (p.HasEffect<QebBodyArt>()) return "A body art already runs.";
            var entry = Id(body) == Guid.Empty ? null : p.GetActivatedAbility(Id(body)); if (entry != null && entry.Cooldown > 0) return a.Name + " is not ready yet.";
            if (body.VigorNow() < a.Vigor) return "You are too tired: " + a.Name + " needs " + a.Vigor + " Vigor.";
            if (m.Spec == "bulwark" && QebMa.GuardSlotBusy(p)) return "Another guard is already held.";
            if (m.Spec == "undying" && Mending(p)) return "Another mending is already at work.";
            return null;
        }

        public static bool Use(QebBody body)
        {
            var p = body.ParentObject; string b = Block(body);
            if (b != null) { if (p.IsPlayer()) Popup.ShowFail(b); return false; }
            var m = body.MethodDef; var a = Def(body); var v = Values(body);
            if (!p.ApplyEffect(new QebBodyArt(m.Spec, a.Name, v))) { if (p.IsPlayer()) Popup.ShowFail(a.Name + " does not take hold."); return false; }
            body.SetVigor(body.VigorNow() - a.Vigor, XRLCore.CurrentTurn);
            var id = Id(body); if (id != Guid.Empty) p.CooldownActivatedAbility(id, a.Cooldown);
            if (p.IsPlayer()) QebCv.Say("{{Y|" + a.Name + ": " + Describe(v) + ".}}");
            Show(body, m, a);
            p.UseEnergy(1000, "Body Art");
            return true;
        }

        /// <summary>Celestial Effects first (rows qeb.body.&lt;art id&gt;), the pixel fallback when it does not take the cast. Presentation only: it cannot fail the art.</summary>
        static void Show(QebBody body, QebBodyMethod m, QebBodyArtDef a)
        {
            var p = body.ParentObject;
            QebSafeFx.Post("body.art", () =>
            {
                if (QebFxBus.Active && (QebFxEmit.CastBody(p, a.Id, m.Spec, m.Element, body.Stage, body.MasteryOf(m.Id)) & QebFxTake.TechniqueParticles) != 0) return;
                Fx(p, "art_" + m.Spec, a.Name, 'Y');
            });
        }

        /// <summary>A short word and the effect tile over the body (presentation only; the word alone with reduced motion).</summary>
        public static void Fx(GameObject o, string tile, string word, char color)
        {
            QebSafeFx.Float(o, word, color);
            QebSafeFx.Post("body.fx", () => { if (!QebPresentationOptions.ReducedMotion && o != null && o.CurrentCell != null) QebFx.Blip(o.CurrentCell, "QEB/Body/" + tile + ".png", "&" + color, "W", 0, 320, o); });
        }
    }
}

namespace XRL.World.Effects
{
    /// <summary>A running body art. The undying art counts and heals by game turn; the others run down like other combat effects.</summary>
    [Serializable]
    public class QebBodyArt : Effect
    {
        public string Kind = "", Art = "";
        public int AV, Strength, DV, Move, Resist;
        public double HealPct;
        public QebBodyArt() { DisplayName = "body art"; Duration = 1; }
        public QebBodyArt(string kind, string art, QebBodyArtValues v) : this()
        {
            Kind = kind; Art = art; DisplayName = "{{Y|" + art + "}}"; AV = v.AV; Strength = v.Strength; DV = v.DV; Move = v.Move; Resist = v.Resist; HealPct = v.HealPct; Duration = Math.Max(1, v.Turns);
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override bool UseStandardDurationCountdown() { return Kind != "undying"; }
        public override string GetDescription() { return "{{Y|" + Art + "}}"; }
        public override string GetDetails()
        {
            return QebBodyArts.Describe(new QebBodyArtValues { AV = AV, Strength = Strength, DV = DV, Move = Move, Resist = Resist, HealPct = HealPct, Turns = Duration }) + ".";
        }
        public override bool Apply(GameObject obj)
        {
            if (obj.HasEffect<QebBodyArt>() || Kind == "bulwark" && QebMa.GuardSlotBusy(obj) || Kind == "undying" && QebBodyArts.Mending(obj)) return false;
            Shift("AV", AV); Shift("Strength", Strength); Shift("DV", DV); Shift("MoveSpeed", -Move);      // a lower move speed is faster
            Shift("HeatResistance", Resist); Shift("ColdResistance", Resist); Shift("ElectricResistance", Resist); Shift("AcidResistance", Resist);
            return true;
        }
        void Shift(string stat, int v) { if (v != 0) StatShifter.SetStatShift(stat, v); }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
        public override bool WantEvent(int ID, int cascade) { return ID == EndTurnEvent.ID && Kind == "undying" || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(EndTurnEvent E)
        {
            if (Duration > 0 && Object != null)
            {
                Duration--;
                if (Object.hitpoints > 0 && !QebBodyArts.Mending(Object)) Object.Heal(Math.Max(1, (int)(Object.baseHitpoints * HealPct / 100.0)), Message: false, FloatText: false);
            }
            return base.HandleEvent(E);
        }
    }
}
