using System;
using XRL;
using XRL.World;

// v0.3.0 Apex finite statuses. Both are ordinary serializable native effects with
// bounded durations, source attribution and nonrefreshing application. They hold
// no references to Domains, particles or other actors, so they self-clean through
// the native duration countdown after source death, zone change or save/reload.
namespace XRL.World.Effects
{
    [Serializable]
    public class QebApexWard : Effect
    {
        public string Family = "All", SourceID = "";
        public int Pool, Absorbed, AV, Heat, Cold, Move;
        public QebApexWard() { DisplayName = "cultivation ward"; Duration = 3; }
        public QebApexWard(string label, string family, int pool, int turns, string source, int av, int heat, int cold, int move) : this()
        {
            DisplayName = label; Family = family; Pool = Math.Max(0, pool); Duration = Math.Max(1, turns); SourceID = source ?? "";
            AV = av; Heat = heat; Cold = cold; Move = move;
        }
        public override bool UseStandardDurationCountdown() { return true; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails()
        {
            return "Absorbs " + Pool + " more " + (Family == "All" ? "" : Family + " ") + "damage after native resistance for " + Duration + " turns" +
                (AV != 0 ? "; AV " + (AV > 0 ? "+" : "") + AV : "") + (Heat != 0 ? "; heat resistance " + (Heat > 0 ? "+" : "") + Heat : "") +
                (Cold != 0 ? "; cold resistance " + (Cold > 0 ? "+" : "") + Cold : "") + (Move != 0 ? "; MoveSpeed " + Move : "") + ". Cannot refresh or stack.";
        }
        public override bool Apply(GameObject obj)
        {
            if (obj.HasEffect<QebApexWard>() || Pool <= 0) return false;
            if (AV != 0) StatShifter.SetStatShift("AV", AV);
            if (Heat != 0) StatShifter.SetStatShift("HeatResistance", Heat);
            if (Cold != 0) StatShifter.SetStatShift("ColdResistance", Cold);
            if (Move != 0) StatShifter.SetStatShift("MoveSpeed", Move);
            return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
        public bool Covers(Damage damage)
        {
            if (damage == null) return false;
            switch (Family)
            {
                case "All": return true;
                case "Mental": return damage.HasAttribute("Mental") || damage.HasAttribute("Soul");
                case "Heat": return damage.IsHeatDamage();
                case "Thermal": return damage.IsHeatDamage() || damage.IsColdDamage() || damage.IsAcidDamage();
                case "Elemental": return damage.IsHeatDamage() || damage.IsColdDamage() || damage.IsAcidDamage() || damage.IsElectricDamage();
                case "Physical": return !damage.HasAttribute("Mental") && !damage.HasAttribute("Soul") && !damage.IsHeatDamage() && !damage.IsColdDamage() && !damage.IsAcidDamage() && !damage.IsElectricDamage();
                default: return false;
            }
        }
        public override bool WantEvent(int id, int cascade) { return id == BeforeTookDamageEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent e)
        {
            // Same native pre-HP notification as the established Orbit Shield: one
            // handler, absorbs after resistance, never deals or redirects damage.
            if (Duration > 0 && Pool > 0 && e.Damage != null && e.Damage.Amount > 0 && Covers(e.Damage))
            {
                int absorbed = Math.Min(e.Damage.Amount, Pool);
                e.Damage.Amount -= absorbed; Pool -= absorbed; Absorbed += absorbed;
                if (absorbed > 0 && Object.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage(DisplayName + " absorbs " + absorbed + " damage (" + Pool + " remains).", 'C');
                if (Pool == 0) Object.RemoveEffect(this);
            }
            return base.HandleEvent(e);
        }
    }

    // Generic finite control: one instance per kind per target, never refreshed.
    [Serializable]
    public class QebApexHinder : Effect
    {
        public string Kind = "", SourceID = "";
        public int Move, DV, AV, MA;
        public QebApexHinder() { DisplayName = "apex pressure"; Duration = 2; }
        public QebApexHinder(string kind, string source, int turns, int move, int dv, int av, int ma) : this()
        {
            // v0.5.0 C-02: the ceiling rises from 4 to 6 turns for stage/mastery severity (SCALING.md row 8).
            Kind = kind ?? ""; SourceID = source ?? ""; Duration = Math.Max(1, Math.Min(6, turns)); Move = move; DV = dv; AV = av; MA = ma;
            DisplayName = Kind;
        }
        public override bool UseStandardDurationCountdown() { return true; }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE; }
        public override string GetDetails()
        {
            return (Move != 0 ? "MoveSpeed +" + Move + " (slower). " : "") + (DV != 0 ? "DV " + DV + ". " : "") + (AV != 0 ? "AV " + AV + ". " : "") + (MA != 0 ? "MA " + MA + ". " : "") + Duration + " turns; cannot refresh.";
        }
        public override bool Apply(GameObject obj)
        {
            var fx = obj.Effects;   // v0.5.0: closure-free non-refresh check
            for (int i = 0, n = fx.Count; i < n; i++) { var h = fx[i] as QebApexHinder; if (h != null && h != this && h.Kind == Kind) return false; }
            if (Move != 0) StatShifter.SetStatShift("MoveSpeed", Move);
            if (DV != 0) StatShifter.SetStatShift("DV", DV);
            if (AV != 0) StatShifter.SetStatShift("AV", AV);
            if (MA != 0) StatShifter.SetStatShift("MA", MA);
            return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
    }
}
