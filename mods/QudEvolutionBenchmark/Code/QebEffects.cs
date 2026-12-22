using System;
using XRL;
using XRL.World;
namespace XRL.World.Effects
{
    [Serializable]
    public class QebGuard : Effect
    {
        public int Magnitude;
        public QebGuard() { DisplayName = "Monster guard"; Duration = 3; }
        public QebGuard(int magnitude) : this() { Magnitude = magnitude; }
        public override string GetDetails() { return "+" + Magnitude + " AV for " + Duration + " turns."; }
        public override bool UseStandardDurationCountdown() { return true; }
        public override bool Apply(GameObject Object)
        {
            if (Object.HasEffect<QebGuard>() || Object.HasEffect<QebStoneAnchor>()) return false;
            StatShifter.SetStatShift("AV", Magnitude);
            return true;
        }
        public override void Remove(GameObject Object) { StatShifter.RemoveStatShifts(); }
    }
    [Serializable]
    public class QebStoneAnchor : Effect
    {
        public int Armor, MovePenalty;
        public QebStoneAnchor() { DisplayName = "Stone anchor"; Duration = 3; }
        public QebStoneAnchor(int rank) : this() { rank = Math.Min(4, Math.Max(1, rank)); Armor = 3 + rank; MovePenalty = Math.Max(10, 40 - 10 * rank); }
        // v0.5.0 C-02 (SCALING.md row 10): effective mastery past the v0.4 clamp of 4 counts up to 4 + 2*stage
        // (stage 0 = the 1-arg constructor). Same serialized fields; only their values grow.
        public QebStoneAnchor(int rank, int stage) : this() { Armor = ArmorAt(rank, stage); MovePenalty = Math.Max(10, 40 - 10 * Math.Min(4, Math.Max(1, rank))); }
        public static int ArmorAt(int rank, int stage) { return 3 + Math.Min(4, Math.Max(1, rank)) + QudEvolutionBenchmark.QebScale.SecondaryExtra(rank, stage) / 2; }
        public override bool UseStandardDurationCountdown() { return true; }
        public override string GetDetails() { return "+" + Armor + " AV, -2 DV, +" + MovePenalty + " MoveSpeed (slower); cannot combine with Monster guard or refresh."; }
        public override bool Apply(GameObject obj)
        {
            if (obj.HasEffect<QebStoneAnchor>() || obj.HasEffect<QebGuard>()) return false;
            StatShifter.SetStatShift("AV", Armor); StatShifter.SetStatShift("DV", -2); StatShifter.SetStatShift("MoveSpeed", MovePenalty); return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
    }
    [Serializable]
    public class QebOrbitShield : Effect
    {
        public int PerHit, Remaining;
        public QebOrbitShield() { DisplayName = "Orbit shield"; Duration = 3; }
        public QebOrbitShield(int rank) : this() { rank = Math.Min(4, Math.Max(1, rank)); PerHit = 2 + rank; Remaining = 3 + 3 * rank; }
        // v0.5.0 C-02 (SCALING.md row 10): stage-extended rank (see QebStoneAnchor); +1 turn from stage 4.
        public QebOrbitShield(int rank, int stage) : this() { PerHit = PerHitAt(rank, stage); Remaining = TotalAt(rank, stage); Duration += QudEvolutionBenchmark.QebScale.SecondaryTurns(stage); }
        public static int PerHitAt(int rank, int stage) { return 2 + Math.Min(4, Math.Max(1, rank)) + QudEvolutionBenchmark.QebScale.SecondaryExtra(rank, stage) / 2; }
        public static int TotalAt(int rank, int stage) { return 3 + 3 * Math.Min(4, Math.Max(1, rank)) + 3 * QudEvolutionBenchmark.QebScale.SecondaryExtra(rank, stage); }
        public override bool UseStandardDurationCountdown() { return true; }
        public override string GetDetails() { return "Absorb up to " + PerHit + " per positive hit; " + Remaining + " total absorption remains for " + Duration + " turns. All damage categories, after resistance and early vetoes; cannot refresh."; }
        public override bool Apply(GameObject obj) { return !obj.HasEffect<QebOrbitShield>() && Remaining > 0; }
        public override bool WantEvent(int id, int cascade) { return id == BeforeTookDamageEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent e)
        {
            // Native non-veto notification immediately before HP loss. One modern
            // handler only; no legacy registration, deferred callback or target ref.
            if (Duration > 0 && Remaining > 0 && e.Damage != null && e.Damage.Amount > 0)
            {
                int absorbed = Math.Min(e.Damage.Amount, Math.Min(PerHit, Remaining));
                e.Damage.Amount -= absorbed; Remaining -= absorbed;
                // The native floating number precedes this hook. Report only the
                // actual absorption; never invent a corrected native total.
                if(absorbed>0&&Object.IsPlayer())XRL.Messages.MessageQueue.AddPlayerMessage("Orbit Shield absorbs "+absorbed+" damage ("+Remaining+" capacity remains).",'M');
                if (Remaining == 0) Object.RemoveEffect(this);
            }
            return base.HandleEvent(e);
        }
    }
    [Serializable]
    public class QebRimeChill : Effect
    {
        public int Magnitude;
        public QebRimeChill() { DisplayName = "Rime chill"; Duration = 3; }
        public QebRimeChill(int magnitude) : this() { Magnitude = magnitude; }
        public override bool UseStandardDurationCountdown() { return true; }
        public override string GetDetails() { return "+" + Magnitude + " MoveSpeed (slower) for " + Duration + " turns. Independent of source; no terrain freezing; cannot refresh."; }
        public override bool Apply(GameObject obj)
        {
            if (Magnitude <= 0 || obj.HasEffect<QebRimeChill>()) return false;
            StatShifter.SetStatShift("MoveSpeed", Magnitude); return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
    }
    [Serializable]
    public class QebDistraction : Effect
    {
        public int Magnitude;
        public QebDistraction() { DisplayName = "Pocket distraction"; Duration = 3; }
        public QebDistraction(int magnitude) : this() { Magnitude = magnitude; }
        public override bool UseStandardDurationCountdown() { return true; }
        public override string GetDetails() { return "-" + Magnitude + " DV; cannot be refreshed."; }
        public override bool Apply(GameObject obj)
        {
            if (obj.HasEffect<QebDistraction>()) return false;
            StatShifter.SetStatShift("DV", -Magnitude); return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
    }
    [Serializable]
    public class QebCoilGrip : Effect
    {
        public int Magnitude; public string SourceID;
        public QebCoilGrip() { DisplayName = "Coil grip"; Duration = 3; }
        public QebCoilGrip(int magnitude, string source) : this() { Magnitude = magnitude; SourceID = source; }
        public override bool UseStandardDurationCountdown() { return true; }
        public override string GetDetails() { return "+" + Magnitude + " MoveSpeed while held adjacent to the living source; movement can break the grip."; }
        bool SourcePresent()
        {
            if (Object == null || Object.CurrentCell == null || Object.IsInGraveyard() || Object.Stat("Hitpoints") <= 0) return false;
            // Persist only identity, never a GameObject pointer. Resolve among the
            // current zone's adjacent organs so unloaded/dead sources cannot grip.
            // v0.5.0: iterate cell.Objects directly (GetObjectsWithPart allocates a list per cell per event).
            foreach (var cell in Object.CurrentCell.GetLocalAdjacentCells())
            {
                var objs = cell.Objects;
                for (int i = 0, n = objs.Count; i < n; i++)
                {
                    var obj = objs[i]; if (SourceID == null || obj.GetStringProperty("id") != SourceID) continue;   // not .ID: reading it gives every neighbour a saved identity
                    var m = obj.GetPart<XRL.World.Parts.Mutations>();
                    if (m != null && GameObject.Validate(obj) && !obj.IsInGraveyard() && obj.Stat("Hitpoints") > 0 && m.GetMutationByName("QebSnakeSecondary") != null) return true;
                }
            }
            return false;
        }
        public override bool Apply(GameObject obj)
        {
            if (obj.HasEffect<QebCoilGrip>() || !SourcePresent()) return false;
            StatShifter.SetStatShift("MoveSpeed", Magnitude); return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
        public override void Register(GameObject obj, IEventRegistrar registrar) { registrar.Register("AfterMoved"); base.Register(obj, registrar); }
        void CheckSource() { if (!SourcePresent()) Object.RemoveEffect(this); }
        public override bool WantEvent(int id, int cascade) { return id == BeginTakeActionEvent.ID || id == EndTurnEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(BeginTakeActionEvent e) { CheckSource(); return base.HandleEvent(e); }
        public override bool HandleEvent(EndTurnEvent e) { CheckSource(); return base.HandleEvent(e); }
        public override bool FireEvent(Event e) { if (e.ID == "AfterMoved") CheckSource(); return base.FireEvent(e); }
    }
    [Serializable]
    public class QebAirVeil : Effect
    {
        public int Magnitude;
        public QebAirVeil() { DisplayName = "Crosswind veil"; Duration = 3; }
        public QebAirVeil(int magnitude) : this() { Magnitude = magnitude; }
        public override bool UseStandardDurationCountdown() { return true; }
        public override string GetDetails() { return "+" + Magnitude + " DV; not flight; cannot refresh."; }
        public override bool Apply(GameObject obj)
        {
            if (obj.HasEffect<QebAirVeil>()) return false;
            StatShifter.SetStatShift("DV", Magnitude); return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
    }
    [Serializable]
    public class QebScuttleGuard : Effect
    {
        public int Magnitude;
        public QebScuttleGuard() { DisplayName = "Claw scuttle guard"; Duration = 2; }
        public QebScuttleGuard(int magnitude) : this() { Magnitude = magnitude; }
        public override bool UseStandardDurationCountdown() { return true; }
        public override string GetDetails() { return "+" + Magnitude + " DV after a native adjacent step; cannot refresh."; }
        public override bool Apply(GameObject obj)
        {
            if (obj.HasEffect<QebScuttleGuard>()) return false;
            StatShifter.SetStatShift("DV", Magnitude); return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
    }
}
