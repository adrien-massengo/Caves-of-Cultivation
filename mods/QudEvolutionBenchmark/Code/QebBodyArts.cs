// v0.9.4 Body Cultivation - the body arts: the active method grants one activated ability by its specialisation, paid in Vigor. A refused use costs nothing.
using System;
using System.Collections.Generic;
using System.Linq;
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

        public static QebBodyArtDef Def(QebBody body) { return M.ArtOf(body.MethodDef); }
        /// <summary>What the art of the active method gives now (all zero without a method).</summary>
        public static QebBodyArtValues Values(QebBody body)
        {
            var m = body.MethodDef; var a = Def(body);
            return m == null || a == null ? default(QebBodyArtValues) : QebBodyMath.Art(M.KindOf(m), m.Grade, body.Major, a.Turns);
        }
        public static string Describe(QebBodyArtValues v)
        {
            string s = "";
            if (v.AV != 0) s += "AV +" + v.AV + ", ";
            if (v.Strength != 0) s += "Strength +" + v.Strength + ", ";
            if (v.Move != 0) s += "move speed " + (v.Move > 0 ? "+" : "") + v.Move + ", ";
            if (v.DV != 0) s += "DV +" + v.DV + ", ";
            if (v.Resist != 0) s += "heat, cold, electric and acid resistance +" + v.Resist + ", ";
            if (v.HealPct > 0) s += "heals " + v.HealPct.ToString("0.#") + "% of your maximum hit points each turn, ";
            if (v.HealNow > 0) s += "heals " + v.HealNow + "% of your maximum hit points at once, ";
            if (v.Save > 0) s += "enemies beside you save with Strength against " + v.Save + " or fall, ";
            if (v.Reach > 0) s += "clears the air " + (v.Reach == 1 ? "in the cells around you" : v.Reach + " cells far") + ", ";
            return v.Turns > 0 ? s + "for " + v.Turns + " turns" : s.TrimEnd(',', ' ');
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
                entry.UITileDefault = QebTint.Ability("QEB/Body/art_" + M.KindOf(m) + ".png");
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
            string kind = M.KindOf(m);
            if ((kind == "bulwark" || kind == "tortoise") && QebMa.GuardSlotBusy(p)) return "Another guard is already held.";
            if (kind == "undying" && Mending(p)) return "Another mending is already at work.";
            if (kind == "seal" && p.hitpoints >= p.baseHitpoints && !p.HasEffect<Bleeding>()) return "You have no wound to close.";
            if (kind == "stamp" && Beside(p).Count == 0) return "No enemy stands on the ground beside you.";
            if (kind == "bellows" && !p.IsAflame() && Fumes(p, Values(body).Reach).Count == 0) return "There is neither fire on you nor gas around you.";
            return null;
        }

        public static bool Use(QebBody body)
        {
            var p = body.ParentObject; string b = Block(body);
            if (b != null) { if (p.IsPlayer()) Popup.ShowFail(b); return false; }
            var m = body.MethodDef; var a = Def(body); var v = Values(body);
            string kind = M.KindOf(m), done = null;
            if (kind == "stamp" || kind == "seal" || kind == "bellows") done = AtOnce(p, kind, v);
            else if (!p.ApplyEffect(new QebBodyArt(kind == "tortoise" ? "bulwark" : kind, a.Name, v))) { if (p.IsPlayer()) Popup.ShowFail(a.Name + " does not take hold."); return false; }
            body.SetVigor(body.VigorNow() - a.Vigor, XRLCore.CurrentTurn);
            var id = Id(body); if (id != Guid.Empty) p.CooldownActivatedAbility(id, a.Cooldown);
            if (kind == "eel") Free(p);
            if (p.IsPlayer()) QebCv.Say("{{Y|" + a.Name + ": " + (done ?? Describe(v)) + ".}}");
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
                Fx(p, "art_" + M.KindOf(m), a.Name, 'Y');
            });
        }

        // ------------------------------------------------------------------ v1.2.0: the arts that work at once
        /// <summary>Enemies in the cells around that have ground under their feet and are not lying already.</summary>
        static List<GameObject> Beside(GameObject p)
        {
            var l = new List<GameObject>(); if (p.CurrentCell == null) return l;
            foreach (var c in p.CurrentCell.GetLocalAdjacentCells()) foreach (var o in c.GetObjectsWithPart("Brain")) if (o != p && o.IsHostileTowards(p) && !o.IsFlying && o.PhaseMatches(p) && !o.HasEffect<Prone>()) l.Add(o);
            return l;
        }
        static List<Gas> Fumes(GameObject p, int reach)
        {
            var l = new List<Gas>(); if (p.CurrentCell == null) return l;
            foreach (var c in p.CurrentCell.GetLocalAdjacentCells(reach, true)) foreach (var o in c.GetObjectsWithPart("Gas")) { var g = o.GetPart<Gas>(); if (g != null && !o.IsPlayer() && !o.HasTag("Creature") && o.Brain == null) l.Add(g); }      // a creature of gas is no fume
            return l;
        }
        static string AtOnce(GameObject p, string kind, QebBodyArtValues v)
        {
            if (kind == "seal")
            {
                int before = p.hitpoints; bool bled = p.HasEffect<Bleeding>(); while (p.RemoveEffect<Bleeding>()) { }
                p.Heal(Math.Max(1, p.baseHitpoints * v.HealNow / 100), Message: false, FloatText: true); int got = p.hitpoints - before;
                return (got > 0 ? "you recover " + got + " hit points" : "") + (bled ? (got > 0 ? " and " : "") + "you stop bleeding" : "");
            }
            if (kind == "stamp")
            {
                int down = 0, stood = 0; foreach (var o in Beside(p)) if (!o.MakeSave("Strength", v.Save, p, null, "Knockdown", Source: p) && o.ApplyEffect(new Prone())) down++; else stood++;
                return down + (down == 1 ? " enemy falls" : " enemies fall") + (stood > 0 ? ", " + stood + " stay" + (stood == 1 ? "s" : "") + " standing" : "");
            }
            bool fire = p.IsAflame(); var fumes = Fumes(p, v.Reach); if (fire) { p.Physics.Temperature = p.Physics.AmbientTemperature; p.RemoveEffect<Burning>(); }
            foreach (var g in fumes) g.Dissipate();
            return (fire ? "the fire on you goes out" : "") + (fumes.Count > 0 ? (fire ? " and " : "") + "the air around you is clear" : "");
        }
        /// <summary>Out of webs, snares and holds, and on your feet.</summary>
        static void Free(GameObject p) { foreach (var e in p.Effects.Where(x => x is Stuck || x is Immobilized || x is Prone).ToList()) p.RemoveEffect(e); }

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
