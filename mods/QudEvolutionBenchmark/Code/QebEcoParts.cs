using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Effects;

// v0.7.0 Cultivation Economy: item parts and effects. Original code, MIT, no Harmony, no abilities, no mutations, no permanent stats.
//   QebConsumable  pills and medicines: inventory action "use" (works for every body: it is not food, drink or a liquid container)
//   QebTreasure    activated spiritual treasures: no slot, cooldown and charges stored on the item, nothing granted to the body
//   QebManual      jade slips: study once, learned formulae live in game state "QebEco.Learned"
//   QebRefinement  one refinement path per item, finite tiers, effects applied to the item's own native fields (or stat shifts while worn)
//   QebPillBoon / QebRegenBoon / QebPillResidue  the only things placed on a creature; temporary, expire on their own, serialised natively
// Stacking policy (QebEcoBoon.Check): one boon per kind, a stronger one replaces a weaker, at most two stat boons at once (pills and treasures
// share the limit), restorative items share a 15-turn residue. Boons are bounded temporary stat shifts; none is a permanent attribute.
namespace QudEvolutionBenchmark
{
    public static class QebEcoBoon
    {
        public const int MaxStatBoons = 2, ResidueTurns = 15;
        public static string GroupOf(string boon) { return boon == "heal" || boon == "regen" ? "recovery" : boon == "cleanse" ? "cleanse" : "stat"; }

        public static string Label(string boon)
        {
            switch (boon)
            {
                case "ironbone": return "iron-bone"; case "spiritward": return "spirit ward"; case "might": return "tiger-sinew"; case "swift": return "wind-step";
                case "ward_flame": return "ember ward"; case "ward_frost": return "rime ward"; case "ward_bolt": return "thunder ward"; case "ward_acid": return "vitriol ward";
                case "fortify": return "fortified"; case "regen": return "spring regeneration";
                case "agile": return "monkey-limb"; case "tough": return "ox-marrow"; case "will": return "mountain-heart"; case "mind": return "lamp-oil"; case "tongue": return "silver-tongue";
                case "willow": return "willow-body"; case "stride": return "cloud-sandal"; case "porter": return "porter's back"; case "walls": return "four-walls"; case "candle": return "two-ended candle";
                default: return boon;
            }
        }

        /// <summary>null = the boon may be applied now; otherwise the refusal text (the item is then NOT consumed or charged).</summary>
        public static string Check(GameObject actor, string boon, int magnitude, string cleanse)
        {
            string g = GroupOf(boon);
            if (g == "recovery")
            {
                if (boon == "heal" && actor.hitpoints >= actor.baseHitpoints) return "You are not wounded; there is nothing to restore.";
                var res = FindResidue(actor);
                if (res != null) return "Your meridians still ring from the last restorative; wait " + res.Duration + " more turn" + (res.Duration == 1 ? "" : "s") + ".";
                if (boon == "regen") foreach (var e in actor.Effects) if (e is QebRegenBoon) return "A spring regeneration is already running.";
                return null;
            }
            if (g == "cleanse")
            {
                foreach (string name in (cleanse ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) if (Has(actor, name)) return null;
                return "You have nothing that this can cure.";
            }
            QebPillBoon same = null; int others = 0;
            foreach (var e in actor.Effects) { var b = e as QebPillBoon; if (b == null) continue; if (b.Kind == boon) same = b; else others++; }
            if (same != null && same.Magnitude >= magnitude && same.Duration > 0) return "You are already under a " + Label(boon) + " boon of equal or greater strength (" + same.Duration + " turns left).";
            if (same == null && others >= MaxStatBoons) return "Your meridians cannot bear a third boon at once; let one fade first.";
            return null;
        }

        public static QebPillResidue FindResidue(GameObject actor) { foreach (var e in actor.Effects) { var r = e as QebPillResidue; if (r != null) return r; } return null; }

        static bool Has(GameObject actor, string effectClass)
        {
            foreach (var e in actor.Effects) if (e.GetType().Name == effectClass) return true;
            return false;
        }

        /// <summary>Applies the boon (caller already passed Check). Returns the player-visible result line.</summary>
        public static string Apply(GameObject actor, string boon, int magnitude, int duration, string cleanse, string what)
        {
            string g = GroupOf(boon);
            if (g == "recovery")
            {
                string line;
                if (boon == "heal")
                {
                    int amount = Math.Max(1, actor.baseHitpoints * magnitude / 100);
                    int before = actor.hitpoints; actor.Heal(amount, Message: false, FloatText: true); line = "You recover " + (actor.hitpoints - before) + " hit points.";
                }
                else
                {
                    if (!actor.ApplyEffect(new QebRegenBoon(magnitude, duration))) throw new InvalidOperationException("regeneration could not be applied");
                    line = "A cool spring runs through you (" + magnitude + "% of your health each turn for " + duration + " turns).";
                }
                actor.ApplyEffect(new QebPillResidue(ResidueTurns));
                return line;
            }
            if (g == "cleanse")
            {
                var names = new HashSet<string>((cleanse ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                var drop = new List<Effect>();
                foreach (var e in actor.Effects) if (names.Contains(e.GetType().Name)) drop.Add(e);
                foreach (var e in drop) actor.RemoveEffect(e);
                return drop.Count == 1 ? "It clears the " + drop[0].DisplayNameStripped.ToLowerInvariant() + "." : "It clears " + drop.Count + " afflictions.";
            }
            QebPillBoon old = null; foreach (var e in actor.Effects) { var b = e as QebPillBoon; if (b != null && b.Kind == boon) old = b; }
            // v0.7.1: apply the new boon BEFORE removing the weaker one, so a failed application can never lose the boon the player already had
            if (old != null && old.Duration <= 0) { actor.RemoveEffect(old); old = null; }   // an expired boon must not block its replacement
            if (!actor.ApplyEffect(new QebPillBoon(boon, magnitude, duration))) throw new InvalidOperationException("boon could not be applied");
            if (old != null) actor.RemoveEffect(old);
            return "A " + Label(boon) + " boon settles over you for " + duration + " turns.";
        }

        public static void Note(GameObject actor, string text) { if (actor != null && actor.IsPlayer() && !string.IsNullOrEmpty(text)) XRL.Messages.MessageQueue.AddPlayerMessage(text); }

        // Optional feedback through the existing Celestial Effects bus when present; never part of a transaction.
        public static void Feedback(GameObject actor, string kind)
        {
            if (actor == null || !actor.IsPlayer() || QebPresentationOptions.ReducedMotion) return;
            QebSafeFx.Float(actor, kind == "heal" || kind == "regen" ? "+" : kind == "cleanse" ? "~" : "^", kind == "cleanse" ? 'C' : kind == "heal" || kind == "regen" ? 'G' : 'W');
        }
    }
}

namespace XRL.World.Effects
{
    [Serializable]
    public class QebPillBoon : Effect
    {
        public string Kind = ""; public int Magnitude;
        public QebPillBoon() { DisplayName = "boon"; }
        public QebPillBoon(string kind, int magnitude, int duration) : this() { Kind = kind; Magnitude = magnitude; Duration = duration; DisplayName = QebEcoBoon.Label(kind); }
        public override bool UseStandardDurationCountdown() { return true; }
        public override string GetDescription() { return "{{g|" + QebEcoBoon.Label(Kind) + " boon}}"; }
        public override string GetDetails()
        {
            switch (Kind)
            {
                case "ironbone": return "+" + Magnitude + " AV for " + Duration + " turns.";
                case "spiritward": return "+" + Magnitude + " MA for " + Duration + " turns.";
                case "might": return "+" + Magnitude + " Strength for " + Duration + " turns.";
                case "swift": return "+" + Magnitude + " Speed for " + Duration + " turns.";
                case "agile": return "+" + Magnitude + " Agility for " + Duration + " turns."; case "tough": return "+" + Magnitude + " Toughness for " + Duration + " turns.";
                case "will": return "+" + Magnitude + " Willpower for " + Duration + " turns."; case "mind": return "+" + Magnitude + " Intelligence for " + Duration + " turns.";
                case "tongue": return "+" + Magnitude + " Ego for " + Duration + " turns."; case "willow": return "+" + Magnitude + " DV for " + Duration + " turns.";
                case "stride": return "You walk " + Magnitude + "% faster for " + Duration + " turns."; case "porter": return "You can carry " + Magnitude + " pounds more for " + Duration + " turns.";
                case "walls": return "+" + Magnitude + " heat, cold, electrical and acid resistance for " + Duration + " turns."; case "candle": return "+" + Magnitude + " Speed and " + CandlePrice + " DV less for " + Duration + " turns.";
                case "fortify": return "+" + Magnitude + " AV, +" + (Magnitude == 3 ? 6 : 9) + " MA, +" + (Magnitude == 3 ? 2 : 3) + " DV for " + Duration + " turns.";
                default: return "+" + Magnitude + " " + QebEcoBoon.Label(Kind).Replace(" ward", "") + " resistance for " + Duration + " turns.";
            }
        }
        public const int CandlePrice = 6;      // of DV, not of AV: AV cannot fall below 0, so whoever wears no armour would pay nothing
        // the load of the porter is a question of the game, not a stat
        public override bool WantEvent(int ID, int cascade) { return ID == GetMaxCarriedWeightEvent.ID && Kind == "porter" || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(GetMaxCarriedWeightEvent E) { if (Kind == "porter" && Duration > 0) E.Weight += Magnitude; return base.HandleEvent(E); }
        public override bool Apply(GameObject Object)
        {
            foreach (var e in Object.Effects) { var b = e as QebPillBoon; if (b != null && b != this && b.Kind == Kind && b.Magnitude >= Magnitude) return false; }
            switch (Kind)
            {
                case "ironbone": StatShifter.SetStatShift("AV", Magnitude); break;
                case "spiritward": StatShifter.SetStatShift("MA", Magnitude); break;
                case "might": StatShifter.SetStatShift("Strength", Magnitude); break;
                case "swift": StatShifter.SetStatShift("Speed", Magnitude); break;
                case "ward_flame": StatShifter.SetStatShift("HeatResistance", Magnitude); break;
                case "ward_frost": StatShifter.SetStatShift("ColdResistance", Magnitude); break;
                case "ward_bolt": StatShifter.SetStatShift("ElectricResistance", Magnitude); break;
                case "ward_acid": StatShifter.SetStatShift("AcidResistance", Magnitude); break;
                case "fortify": StatShifter.SetStatShift("AV", Magnitude); StatShifter.SetStatShift("MA", Magnitude == 3 ? 6 : 9); StatShifter.SetStatShift("DV", Magnitude == 3 ? 2 : 3); break;
                case "agile": StatShifter.SetStatShift("Agility", Magnitude); break;
                case "tough": StatShifter.SetStatShift("Toughness", Magnitude); break;
                case "will": StatShifter.SetStatShift("Willpower", Magnitude); break;
                case "mind": StatShifter.SetStatShift("Intelligence", Magnitude); break;
                case "tongue": StatShifter.SetStatShift("Ego", Magnitude); break;
                case "willow": StatShifter.SetStatShift("DV", Magnitude); break;
                case "stride": StatShifter.SetStatShift("MoveSpeed", -Magnitude); break;      // a lower move speed is faster
                case "porter": break;
                case "walls": StatShifter.SetStatShift("HeatResistance", Magnitude); StatShifter.SetStatShift("ColdResistance", Magnitude); StatShifter.SetStatShift("ElectricResistance", Magnitude); StatShifter.SetStatShift("AcidResistance", Magnitude); break;
                case "candle": StatShifter.SetStatShift("Speed", Magnitude); StatShifter.SetStatShift("DV", -CandlePrice); break;
                default: return false;
            }
            return true;
        }
        public override void Remove(GameObject Object) { StatShifter.RemoveStatShifts(); }
    }

    [Serializable]
    public class QebRegenBoon : Effect
    {
        public int Pct;
        public QebRegenBoon() { DisplayName = "spring regeneration"; }
        public QebRegenBoon(int pct, int duration) : this() { Pct = pct; Duration = duration; }
        public override bool UseStandardDurationCountdown() { return false; }   // one healing and one count per game turn, whatever the bearer's speed
        public override string GetDescription() { return "{{g|spring regeneration}}"; }
        public override string GetDetails() { return "Heals " + Pct + "% of maximum health each turn for " + Duration + " turns."; }
        public override bool Apply(GameObject Object) { return !Object.HasEffect<QebRegenBoon>() && Pct > 0; }
        public override bool WantEvent(int ID, int cascade) { return ID == EndTurnEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(EndTurnEvent E)
        {
            if (Duration > 0 && Object != null) { Duration--; if (Object.hitpoints > 0) Object.Heal(Math.Max(1, Object.baseHitpoints * Pct / 100), Message: false, FloatText: false); }
            return base.HandleEvent(E);
        }
    }

    [Serializable]
    public class QebPillResidue : Effect
    {
        public QebPillResidue() { DisplayName = "restorative residue"; }
        public QebPillResidue(int duration) : this() { Duration = duration; }
        public override bool UseStandardDurationCountdown() { return false; }   // game turns, like the regeneration it guards
        public override bool WantEvent(int ID, int cascade) { return ID == EndTurnEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(EndTurnEvent E) { if (Duration > 0) Duration--; return base.HandleEvent(E); }
        public override string GetDescription() { return "{{y|restorative residue}}"; }
        public override string GetDetails() { return "Another restorative cannot be taken for " + Duration + " turns."; }
        public override bool Apply(GameObject Object) { return !Object.HasEffect<QebPillResidue>(); }
    }
}

namespace XRL.World.Parts
{
    /// <summary>Pills and medicines. One use consumes exactly one unit, and only after the boon was applied.</summary>
    [Serializable]
    public class QebConsumable : IPart
    {
        public string Boon = "heal"; public int Magnitude, Duration, Grade; public string Cleanse = "";
        public const string Cmd = "QebEcoUse";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID; }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (E.Actor != null && E.Actor.IsCreature) E.AddAction("QebUse", "use", Cmd, Key: 'u', FireOnActor: false);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            Use(E.Actor);
            return false;
        }
        public static int Uses, Refused;
        public void Use(GameObject actor)
        {
            if (actor == null) return;
            string why = QebEcoBoon.Check(actor, Boon, Magnitude, Cleanse);
            if (why != null) { Refused++; if (actor.IsPlayer()) Popup.ShowFail(why); return; }
            GameObject one = ParentObject.SplitFromStack();     // the single unit being used; the rest of the stack stays in the pack
            string line;
            try { line = QebEcoBoon.Apply(actor, Boon, Magnitude, Duration, Cleanse, ParentObject.GetDisplayName(Stripped: true, Single: true)); }
            catch (Exception ex) { MetricsManager.LogError("QebConsumable.Use: " + ex); if (actor.IsPlayer()) Popup.ShowFail("The " + ParentObject.GetDisplayName(Stripped: true, Single: true) + " had no effect and was not used up."); ParentObject.CheckStack(); return; }
            Uses++;
            ParentObject.Obliterate();
            QebEcoBoon.Note(actor, line); QebEcoBoon.Feedback(actor, Boon);
            actor.UseEnergy(1000, "Item");
        }
    }

    /// <summary>Reusable spiritual treasure: activation applies a boon (or heals from a limited vessel), then the item cools down.</summary>
    [Serializable]
    public class QebTreasure : IPart
    {
        public string Boon = "spiritward"; public int Magnitude, Duration, Cooldown, Charges, MaxCharges, Grade;
        public long ReadyAt;            // XRLCore.CurrentTurn at which it is ready again
        public int CooldownCutPct;      // set by the Cooldown Tempering refinement
        public const string Cmd = "QebEcoActivate";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID || ID == GetShortDescriptionEvent.ID; }
        public int EffectiveCooldown { get { return Math.Max(1, Cooldown * (100 - Math.Min(90, CooldownCutPct)) / 100); } }
        // stateful treasures must not merge into one stack (the game's default IPart.SameAs compares only the part name)
        public override bool SameAs(IPart p)
        {
            var o = p as QebTreasure; if (o == null || !base.SameAs(p)) return false;
            return o.Charges == Charges && o.ReadyAt == ReadyAt && o.CooldownCutPct == CooldownCutPct && o.Boon == Boon && o.Magnitude == Magnitude;
        }
        public long TurnsLeft { get { return Math.Max(0, ReadyAt - XRLCore.CurrentTurn); } }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (E.Actor != null && E.Actor.IsCreature) E.AddAction("QebActivate", "activate", Cmd, Key: 'a', FireOnActor: false);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            string s = MaxCharges > 0 ? "Charges: " + Charges + "/" + MaxCharges + ". " : "";
            s += TurnsLeft > 0 ? "Cooling down: " + TurnsLeft + " turns." : "Ready.";
            if (CooldownCutPct > 0) s += " Tempered: cooldown " + EffectiveCooldown + " turns.";
            E.Postfix.AppendRules(s);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            Activate(E.Actor);
            return false;
        }
        string Cures { get { return ParentObject.GetTag("QebEcoCleanse", ""); } }      // v1.2.0: a tag of the blueprint, because a saved part keeps its fields
        public static int Activations, Refused;
        public bool Activate(GameObject actor)
        {
            if (actor == null) return false;
            string name = ParentObject.GetDisplayName(Stripped: true, Single: true);
            string why = null;
            if (TurnsLeft > 0) why = "The " + name + " is still cooling down (" + TurnsLeft + " turns).";
            else if (MaxCharges > 0 && Charges <= 0) why = "The " + name + " has no charge left. Its formula in the Cultivation Economy menu refills it.";
            else why = QebEcoBoon.Check(actor, Boon, Magnitude, Cures);
            if (why != null) { Refused++; if (actor.IsPlayer()) Popup.ShowFail(why); return false; }
            string line = QebEcoBoon.Apply(actor, Boon, Magnitude, Duration, Cures, name);   // throws before any state below changes
            if (MaxCharges > 0) Charges--;
            ReadyAt = XRLCore.CurrentTurn + EffectiveCooldown;
            Activations++;
            QebEcoBoon.Note(actor, line); QebEcoBoon.Feedback(actor, Boon);
            actor.UseEnergy(1000, "Item");
            return true;
        }
    }

    /// <summary>Jade slip: study to learn a set of formulae. Used up only when something new was learned.</summary>
    [Serializable]
    public class QebManual : IPart
    {
        public string Manual = "";
        public const string Cmd = "QebEcoStudy";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID; }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (E.Actor != null && E.Actor.IsCreature) E.AddAction("QebStudy", "study", Cmd, Key: 's', FireOnActor: false);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            Study(E.Actor);
            return false;
        }
        public static int Studied;
        public void Study(GameObject actor)
        {
            var man = QebEco.Manual(Manual);
            if (man == null) { if (actor.IsPlayer()) Popup.ShowFail("The slip is blank."); return; }
            if (QebEco.IsUnlocked(Manual)) { if (actor.IsPlayer()) Popup.ShowFail("You already know everything written on this slip."); return; }
            ParentObject.SplitFromStack();
            if (!QebEco.Learn(Manual)) { ParentObject.CheckStack(); return; }
            Studied++;
            ParentObject.Obliterate();
            var names = new List<string>();
            foreach (string id in man.Recipes) { var r = QebEco.Recipe(id); if (r != null) names.Add(r.Name); }
            foreach (string pt in man.Paths) { var p = QebEco.Path(pt.Split('#')[0]); if (p != null) names.Add(p.Name + " (layer " + pt.Split('#')[1] + ")"); }
            QebEcoBoon.Note(actor, "You study the jade slip and learn: " + string.Join("; ", names) + ".");
            if (actor.IsPlayer()) Popup.Show("You study the jade slip. New knowledge settles into place:\n\n" + string.Join("\n", names) + "\n\nOpen the Cultivation Economy menu (" + QebEcoUi.KeyHint() + ") to use it. The slip is used up; what it taught stays with this game.");
            actor.UseEnergy(1000, "Item");
        }
    }

    /// <summary>One refinement path on one item (one path only, finite tiers). Effects live in the item's own native fields so Look and the
    /// equipment comparison show them; they are recorded as deltas so a failed commit can be undone exactly.</summary>
    [Serializable]
    public class QebRefinement : IPart
    {
        public string Path = ""; public int Tier; public string Element = "";
        public int AvD, DvD, MaD, ResD, HitD, PenD, DmgD;
        public string ResStat = "";
        public string BaseDamage0 = "";
        public bool Fresh;              // transient marker for a rollback within one commit; never meaningful afterwards
        public sealed class Snapshot { public string Path, Element, ResStat, BaseDamage0; public int Tier, AvD, DvD, MaD, ResD, HitD, PenD, DmgD, Cut; }

        public Snapshot Take() { var tr0 = ParentObject == null ? null : ParentObject.GetPart<QebTreasure>(); return new Snapshot { Cut = tr0 == null ? 0 : tr0.CooldownCutPct, Path = Path, Element = Element, ResStat = ResStat, BaseDamage0 = BaseDamage0, Tier = Tier, AvD = AvD, DvD = DvD, MaD = MaD, ResD = ResD, HitD = HitD, PenD = PenD, DmgD = DmgD }; }

        public void Restore(Snapshot s)
        {
            Revert();
            Path = s.Path; Element = s.Element; ResStat = s.ResStat; BaseDamage0 = s.BaseDamage0; Tier = s.Tier;
            Apply(s.AvD, s.DvD, s.MaD, s.ResD, s.HitD, s.PenD, s.DmgD, s.ResStat);
            var tr = ParentObject == null ? null : ParentObject.GetPart<QebTreasure>(); if (tr != null) tr.CooldownCutPct = s.Cut;
        }

        // two refined items never stack with each other or with an unrefined one (the game's default IPart.SameAs compares only the part name)
        public override bool SameAs(IPart p)
        {
            var o = p as QebRefinement; if (o == null || !base.SameAs(p)) return false;
            return o.Path == Path && o.Tier == Tier && o.Element == Element && o.AvD == AvD && o.DvD == DvD && o.MaD == MaD && o.ResD == ResD && o.HitD == HitD && o.PenD == PenD && o.DmgD == DmgD;
        }

        /// <summary>Removes every effect this part applied (restores the item's native fields).</summary>
        public void Revert()
        {
            var armor = ParentObject == null ? null : ParentObject.GetPart<Armor>(); var weapon = ParentObject == null ? null : ParentObject.GetPart<MeleeWeapon>();
            if (armor != null) { if (AvD != 0) armor.AV -= AvD; if (DvD != 0) armor.DV -= DvD; }
            if (weapon != null) { weapon.PenBonus -= PenD; weapon.HitBonus -= HitD; if (DmgD != 0) weapon.BaseDamage = AddDamage(weapon.BaseDamage, -DmgD); }   // v0.7.1: undo the delta, never a stale snapshot string
            var wearer = ParentObject == null ? null : ParentObject.Equipped; if (wearer != null) StatShifter.RemoveStatShifts(wearer);
            AvD = DvD = MaD = ResD = HitD = PenD = DmgD = 0;
            var tr = ParentObject == null ? null : ParentObject.GetPart<QebTreasure>(); if (tr != null) tr.CooldownCutPct = 0;
        }

        void Apply(int av, int dv, int ma, int res, int hit, int pen, int dmg, string resStat)
        {
            var armor = ParentObject.GetPart<Armor>(); var weapon = ParentObject.GetPart<MeleeWeapon>();
            if (armor != null) { if (av != 0) armor.AV += av; if (dv != 0) armor.DV += dv; }
            if (weapon != null)
            {
                weapon.PenBonus += pen; weapon.HitBonus += hit;
                if (dmg != 0) { if (string.IsNullOrEmpty(BaseDamage0)) BaseDamage0 = weapon.BaseDamage; weapon.BaseDamage = AddDamage(weapon.BaseDamage, dmg); }
            }
            AvD = av; DvD = dv; MaD = ma; ResD = res; HitD = hit; PenD = pen; DmgD = dmg; ResStat = resStat;
            var wearer = ParentObject.Equipped; if (wearer != null) Shift(wearer);
        }

        /// <summary>Adds an integer to a native damage string (N, NdM or NdM+K); throws for any other shape (the plan refuses those earlier).</summary>
        public static string AddDamage(string baseDamage, int add)
        {
            string s = baseDamage.Trim(); int plus = 0; int idx = Math.Max(s.LastIndexOf('+'), s.LastIndexOf('-'));
            string dice = s;
            if (idx > 0) { plus = int.Parse(s.Substring(idx), CultureInfo.InvariantCulture); dice = s.Substring(0, idx); }
            int n; bool plain = int.TryParse(dice, NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
            if (!plain && !(dice.IndexOf('d') > 0)) throw new FormatException("unsupported damage " + baseDamage);
            int total = plus + add;
            return plain ? (n + total).ToString(CultureInfo.InvariantCulture) : dice + (total == 0 ? "" : (total > 0 ? "+" : "") + total.ToString(CultureInfo.InvariantCulture));
        }

        public static bool DamageSupported(string baseDamage)
        {
            try { AddDamage(baseDamage, 1); return true; } catch (Exception) { return false; }
        }

        public void SetTier(QebEcoPath path, QebEcoTier tier, string element)
        {
            var fx = tier.Fx; int v;
            bool armor = path.Applies == "armor", weapon = path.Applies == "weapon", art = path.Applies == "artifact";
            if (weapon && fx.TryGetValue("Dmg", out v) && !DamageSupported(ParentObject.GetPart<MeleeWeapon>().BaseDamage)) throw new InvalidOperationException("this weapon's damage cannot be refined");
            Revert();
            Path = path.Id; Tier = tier.N; Element = element ?? "";
            int av = 0, dv = 0, ma = 0, res = 0, hit = 0, pen = 0, dmg = 0; string resStat = "";
            if (fx.TryGetValue("AV", out v)) av = v; if (fx.TryGetValue("DV", out v)) dv = v; if (fx.TryGetValue("MA", out v)) ma = v;
            if (fx.TryGetValue("Hit", out v)) hit = v; if (fx.TryGetValue("Pen", out v)) pen = v; if (fx.TryGetValue("Dmg", out v)) dmg = v;
            if (fx.TryGetValue("R", out v)) { res = v; resStat = Element == "flame" ? "HeatResistance" : Element == "frost" ? "ColdResistance" : Element == "bolt" ? "ElectricResistance" : "AcidResistance"; }
            if (!armor) { av = dv = ma = res = 0; }
            if (!weapon) { hit = pen = dmg = 0; }
            Apply(av, dv, ma, res, hit, pen, dmg, resStat);
            if (art) { var tr = ParentObject.GetPart<QebTreasure>(); if (tr != null && fx.TryGetValue("Cd", out v)) tr.CooldownCutPct = v; }
            Fresh = false;
        }

        public override bool WantEvent(int ID, int cascade)
        {
            return base.WantEvent(ID, cascade) || ID == EquippedEvent.ID || ID == UnequippedEvent.ID || ID == GetShortDescriptionEvent.ID || ID == GetDisplayNameEvent.ID || ID == GetIntrinsicValueEvent.ID;
        }
        /// <summary>v0.7.1: the commercial value a refinement adds (data: EconomyData.xml tier Value). It is a pure function of the CURRENT path and layer, derived
        /// every time the price is asked, so it is never stored, never accumulates, is gone when the layer is gone and cannot be earned twice for one layer.</summary>
        public int ValueBonus { get { var p = QebEco.Path(Path); return Tier <= 0 || p == null || Tier > p.Tiers.Count ? 0 : Math.Max(0, p.Tiers[Tier - 1].Value); } }
        public override bool HandleEvent(GetIntrinsicValueEvent E) { E.Value += ValueBonus; return base.HandleEvent(E); }
        void Shift(GameObject who)
        {
            StatShifter.RemoveStatShifts(who);
            if (MaD != 0) StatShifter.SetStatShift(who, "MA", MaD);
            if (ResD != 0 && !string.IsNullOrEmpty(ResStat)) StatShifter.SetStatShift(who, ResStat, ResD);
        }
        public override bool HandleEvent(EquippedEvent E) { if (E.Actor != null && (MaD != 0 || ResD != 0)) Shift(E.Actor); return base.HandleEvent(E); }
        public override bool HandleEvent(UnequippedEvent E) { if (E.Actor != null) StatShifter.RemoveStatShifts(E.Actor); return base.HandleEvent(E); }
        public override bool HandleEvent(GetDisplayNameEvent E)
        {
            if (Tier > 0 && E.Understood() && !E.Object.HasProperName) { var p = QebEco.Path(Path); if (p != null) E.AddAdjective(p.Name.ToLowerInvariant() + " " + QebEcoPlan.Roman(Tier), 0); }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            if (Tier > 0)
            {
                var p = QebEco.Path(Path); var t = p == null || Tier > p.Tiers.Count ? null : p.Tiers[Tier - 1];
                E.Postfix.AppendRules("Refined: " + (p == null ? Path : p.Name) + " " + QebEcoPlan.Roman(Tier) + "/" + (p == null ? "?" : p.MaxTier.ToString()) + (t == null ? "" : " (" + QebEcoTx.Effects(p, t, Element) + ")") + ". One refinement path per item.");
            }
            return base.HandleEvent(E);
        }
    }
}
