using System;
using QudEvolutionBenchmark;

namespace XRL.World.Parts
{
    // Actor-local physiology. The native temperature pathway owns all threshold effects/events.
    // v0.5.0 (ARCHITECTURE 2.4, DL-06, R3 3): the body follows the form's Kelvin ladder (QebThermal), owner
    // thresholds are raised and restored, native drift is vetoed (homeostasis is the only regulator), own
    // changes cannot hit the owner, and a bounded aura (QebWorld budgets) pulses every PulseInterval turns.
    // SAVE SAFETY: the six public fields below are serialized positionally and are unchanged since v0.2.
    // All v0.5.0 persistent state is GameObject int properties (QebThermal.*); every other field is transient.
    [Serializable]
    public class QebElementalThermal : IPart
    {
        public int Equilibrium = 100;
        public bool Configured;
        public int PreviousInsulation, PreviousFreeze, PreviousBrittle;
        public bool HadInsulation;
        int Insulation { get { return Equilibrium == 100 ? 75 : 125; } }

        [NonSerialized] string syncedForm;
        [NonSerialized] bool synced, hot, thermal, regulating;
        [NonSerialized] int powerK, bodyMax, stage, warm;
        int Body { get { return Contained ? Equilibrium : bodyMax; } }
        bool Contained { get { return ParentObject.GetIntProperty(QebThermal.ContainedProp) == 1; } }

        void Configure()
        {
            var physics = ParentObject.Physics;
            if (Configured || physics == null) return;
            HadInsulation = ParentObject.HasIntProperty("ThermalInsulation");
            PreviousInsulation = ParentObject.GetIntProperty("ThermalInsulation", 5);
            PreviousFreeze = physics.FreezeTemperature;
            PreviousBrittle = physics.BrittleTemperature;
            ParentObject.SetIntProperty("ThermalInsulation", Insulation);
            if (Equilibrium == -100)
            {
                physics.FreezeTemperature = -200;
                physics.BrittleTemperature = -300;
            }
            Configured = true;
            // Initialization only. Loading never erases an externally altered
            // temperature or any native status. Native resistance still applies
            // to external effects; internal regulation follows the controller
            // convention of ignoring resistance for its own temperature change.
            regulating = true;
            try { physics.ProcessTemperatureChange(Equilibrium - physics.Temperature, ParentObject, IgnoreResistance: true); }
            finally { regulating = false; }
        }

        // v0.5.0 resync: cheap no-op unless the form changed, the part was just loaded, or force is set.
        void Sync(bool force)
        {
            var o = ParentObject; var physics = o?.Physics;
            if (physics == null) return;
            Configure(); if (!Configured) return;
            var evo = o.GetPart<QebEvolutionPart>();
            string form = evo?.FormId;
            if (!force && synced && string.Equals(form, syncedForm, StringComparison.Ordinal)) return;
            synced = true; syncedForm = form;
            powerK = QebThermal.FormKelvin(form, Equilibrium >= 25, out thermal, out hot);
            if (!thermal) { powerK = hot ? 373 : 173; }
            bodyMax = thermal ? QebThermal.Native(powerK) : Equilibrium;
            stage = QebThermal.Stage(o);
            o.SetIntProperty(QebThermal.CoreKProp, thermal ? powerK : -1);
            o.SetIntProperty(QebThermal.HotProp, hot ? 1 : 0);
            o.SetIntProperty(QebThermal.StageProp, stage);
            Thresholds(physics);
            SyncAbility();
        }
        // Owner safety (R3 3.3). Originals are recorded once (schema 1) and restored only while still ours.
        void Thresholds(Physics physics)
        {
            var o = ParentObject;
            if (o.GetIntProperty(QebThermal.SchemaProp) != 1)
            {
                o.SetIntProperty(QebThermal.PrevFlameProp, physics.FlameTemperature);
                o.SetIntProperty(QebThermal.PrevVaporProp, physics.VaporTemperature);
                o.SetIntProperty(QebThermal.SchemaProp, 1);
            }
            int prevFlame = o.GetIntProperty(QebThermal.PrevFlameProp, 350), prevVapor = o.GetIntProperty(QebThermal.PrevVaporProp, 10000);
            int peak = Math.Max(bodyMax, Equilibrium);
            int flame = hot ? (int)Math.Min(10001L, Math.Max((long)prevFlame, (long)peak + 500)) : prevFlame;
            int vapor = hot ? Math.Max(prevVapor, 10001) : prevVapor;
            if (physics.FlameTemperature == prevFlame || physics.FlameTemperature == o.GetIntProperty(QebThermal.SetFlameProp, int.MinValue)) physics.FlameTemperature = flame;
            if (physics.VaporTemperature == prevVapor || physics.VaporTemperature == o.GetIntProperty(QebThermal.SetVaporProp, int.MinValue)) physics.VaporTemperature = vapor;
            o.SetIntProperty(QebThermal.SetFlameProp, flame);
            o.SetIntProperty(QebThermal.SetVaporProp, vapor);
            if (!hot)
            {
                // Native convention for immune objects (Freeze == Brittle, R3 1.4): never Freezing/Frozen.
                if (physics.FreezeTemperature == PreviousFreeze || physics.FreezeTemperature == -200) physics.FreezeTemperature = -9999;
                if (physics.BrittleTemperature == PreviousBrittle || physics.BrittleTemperature == -300) physics.BrittleTemperature = -9999;
            }
            // |body - ambient| + 500: no native radiation or drift from the owner; the aura is the only emitter.
            long extreme = hot ? Math.Max(bodyMax, Equilibrium) : Math.Min(bodyMax, Equilibrium);
            int insulation = (int)Math.Min(20000L, Math.Abs(extreme - 25) + 500);
            int current = o.GetIntProperty("ThermalInsulation", 5);
            if (current == Insulation || current == o.GetIntProperty(QebThermal.SetInsulationProp, int.MinValue) || current < insulation)
            {
                o.SetIntProperty("ThermalInsulation", insulation);
                o.SetIntProperty(QebThermal.SetInsulationProp, insulation);
            }
        }
        void SyncAbility()
        {
            var o = ParentObject; var entry = o.GetActivatedAbilityByCommand(QebThermal.Command);
            bool want = thermal && QebThermal.Radius(stage) > 0;
            if (!want)
            {
                if (entry != null) { Guid g = entry.ID; RemoveMyActivatedAbility(ref g); }
                return;
            }
            bool on = Contained; string name = hot ? "Contain Heat" : "Still the Cold";
            string text = (hot ? "Draw your heat inward" : "Hold your cold within") + ": while active your passive thermal aura stops and your body settles at its old " + Equilibrium + " degree equilibrium (safe in settlements). Techniques keep full power. Free toggle; the choice is saved.";
            if (entry == null)
            {
                AddMyActivatedAbility(name, QebThermal.Command, "Monster Evolution",
                    Description: text,
                    Icon: "*", Toggleable: true, DefaultToggleState: on, Silent: true, AffectedByWillpower: false, AIDisable: true, UITileDefault: QebTint.Ability(QebTint.Bare(QebThermal.Command, name)));
                // M8: announced in the message log like the abilities an evolution grants. The engine's own announcement
                // is a modal pop-up (ActivatedAbilities.AddAbility, VERIFIED_LOCAL), which appeared one turn after the
                // evolution, in the middle of play (NATIVE, run m8-fire2).
                if (o.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage("You have gained the activated ability {{Y|" + name + "}}.");
                return;
            }
            if (entry.DisplayName != name)
            {   // v1.0.0: a branch can lead from fire to ice; picture and text follow the name
                SetMyActivatedAbilityDisplayName(entry.ID, name); entry.Description = text; QebTint.Give(entry, QebTint.Bare(QebThermal.Command, name));
            }
            if (entry.ToggleState != on) ToggleMyActivatedAbility(entry.ID, null, Silent: true, SetState: on);
        }
        // M8: called by the evolution transaction right after a commit, so that the ladder, the owner's thresholds and
        // the containment ability follow the new form at once instead of at the next turn tick.
        public void Resync() { synced = false; Sync(true); }
        void Toggle()
        {
            Sync(false);
            var o = ParentObject; var entry = o.GetActivatedAbilityByCommand(QebThermal.Command);
            if (entry == null) return;
            bool on = !Contained;
            if (on) o.SetIntProperty(QebThermal.ContainedProp, 1); else o.RemoveIntProperty(QebThermal.ContainedProp);
            ToggleMyActivatedAbility(entry.ID, null, Silent: true, SetState: on);
            warm = 0;
            if (o.IsPlayer())
                XRL.Messages.MessageQueue.AddPlayerMessage(on ? (hot ? "You draw your heat inward." : "You hold your cold within.") : (hot ? "You let your heat blaze outward." : "You let your cold flood outward."));
        }

        public override bool WantEvent(int id, int cascade)
        {
            return id == ObjectCreatedEvent.ID || id == GetIdealTemperatureEvent.ID || id == BeforeTemperatureChangeEvent.ID
                || id == CanTemperatureReturnToAmbientEvent.ID || id == CommandEvent.ID || id == AfterGameLoadedEvent.ID
                || id == GetMaximumLiquidExposureEvent.ID
                || base.WantEvent(id, cascade);
        }
        public override bool HandleEvent(ObjectCreatedEvent e) { Configure(); return base.HandleEvent(e); }
        public override void AddedAfterCreation() { base.AddedAfterCreation(); Configure(); }
        public override bool HandleEvent(AfterGameLoadedEvent e)
        {
            // E-06: thresholds and temperature are native-serialized; re-derive transient state and re-establish.
            QebWorld.Reset(); synced = false; warm = 0; Sync(true);
            return base.HandleEvent(e);
        }
        public override bool HandleEvent(GetIdealTemperatureEvent e)
        {
            if (e.Object == ParentObject) { Sync(false); e.Temperature = Body; }
            return base.HandleEvent(e);
        }
        // Self-hit guard (R3 3.3, X5): the owner's own element, sent by the owner, never moves its own body; only
        // homeostasis does. Opposing-direction changes (an owner cooling itself, other actors) pass natively.
        public override bool HandleEvent(BeforeTemperatureChangeEvent e)
        {
            if (!regulating && Configured && e.Object == ParentObject && e.Actor == ParentObject)
            {
                bool h = synced ? hot : Equilibrium >= 25;
                if (h ? e.Amount > 0 : e.Amount < 0) e.Amount = 0;
            }
            return base.HandleEvent(e);
        }
        // DL-25 (M8): a liquid cannot stay on a body far outside its range. Without this a smear of blood from one
        // melee exchange held a 1,300 K body at 543 native degrees instead of 1,027 for as long as the coating lasted,
        // and a 6,000 K body at 3,284 (NATIVE, run m8-fire3): the engine pulls a coated body toward the liquid's
        // temperature every turn (LiquidVolume.ProcessExposure, VERIFIED_LOCAL) and never boils a coating off.
        // (1) Shed (below): at each turn tick the coating of an evolved, uncontained owner boils or burns away when
        //     the ladder value is above the liquid's own vapor or flame temperature, or freezes away when it is below
        //     its freeze temperature. (2) Such an owner also takes 60 + 8 x stage percent less liquid exposure (none at stage 5):
        //     GetMaximumLiquidExposureEvent is the engine's own reduction, used natively by Crysteel and Forcefield.
        // Stage 0 and a contained owner keep the full native behaviour (the historical 100 / -100 body).
        public const int ExposureBase = 60, ExposurePerStage = 8;
        public override bool HandleEvent(GetMaximumLiquidExposureEvent e)
        {
            if (Configured && synced && thermal && e.Object == ParentObject && stage >= 1 && !Contained)
                e.PercentageReduction = Math.Min(100, e.PercentageReduction + ExposureBase + ExposurePerStage * stage);
            return base.HandleEvent(e);
        }
        void Shed()
        {
            var o = ParentObject; var coat = o.GetEffect<XRL.World.Effects.LiquidCovered>();
            if (coat == null || coat.Liquid == null) return;
            // Blood boils at 1,200 native degrees but burns at 400 (LiquidBlood, VERIFIED_LOCAL): whichever comes first.
            if (hot ? bodyMax <= Math.Min(coat.Liquid.GetLiquidVaporTemperature(), coat.Liquid.GetLiquidFlameTemperature()) : bodyMax >= coat.Liquid.GetLiquidFreezeTemperature()) return;
            o.RemoveEffect(coat);
            if (o.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage(hot ? "The liquid on you boils away in a hiss." : "The liquid on you freezes and flakes away.");
        }
        public override bool HandleEvent(CanTemperatureReturnToAmbientEvent e)
        {
            if (Configured && e.Object == ParentObject) return false;
            return base.HandleEvent(e);
        }
        public override bool HandleEvent(CommandEvent e)
        {
            if (e.Command != QebThermal.Command) return base.HandleEvent(e);
            Toggle();
            return false;
        }
        public override bool WantTurnTick() { return true; }
        public override void TurnTick(long tick, int amount)
        {
            if (!GameObject.Validate(ParentObject) || ParentObject.IsInGraveyard()
                || ParentObject.Stat("Hitpoints") <= 0 || ParentObject.CurrentCell == null) return;
            Sync(false);
            var physics = ParentObject.Physics;
            if (physics == null || !Configured) return;
            if (thermal && stage >= 1 && !Contained) Shed();
            int target = Body;
            if (physics.Temperature != target)
            {
                // Homeostasis: max(10, |gap|/5) per turn (about five turns to recover), clamped to the target.
                long gap = Math.Abs((long)bodyMax - 25), step = Math.Max(10L, gap / 5);
                int change = (int)Math.Max(-step, Math.Min(step, (long)target - physics.Temperature));
                regulating = true;
                try { physics.ProcessTemperatureChange(change, ParentObject, IgnoreResistance: true, Min: change < 0 ? target : (int?)null, Max: change > 0 ? target : (int?)null); }
                finally { regulating = false; }
            }
            if (!thermal || Contained || QebThermal.Radius(stage) <= 0) { warm = 0; return; }
            if (++warm < QebThermal.PulseInterval) return;
            warm = 0;
            QebWorld.Drain();
            QebThermal.Pulse(ParentObject, physics.Temperature, bodyMax, powerK, stage, hot);
        }
        public override void Remove()
        {
            if (Configured && ParentObject != null)
            {
                var o = ParentObject;
                int insulation = o.GetIntProperty("ThermalInsulation", 5);
                if (insulation == Insulation || insulation == o.GetIntProperty(QebThermal.SetInsulationProp, int.MinValue))
                {
                    if (HadInsulation) o.SetIntProperty("ThermalInsulation", PreviousInsulation);
                    else o.RemoveIntProperty("ThermalInsulation");
                }
                var physics = o.Physics;
                if (physics != null)
                {
                    if (physics.FreezeTemperature == -200 || physics.FreezeTemperature == -9999) physics.FreezeTemperature = PreviousFreeze;
                    if (physics.BrittleTemperature == -300 || physics.BrittleTemperature == -9999) physics.BrittleTemperature = PreviousBrittle;
                    if (o.GetIntProperty(QebThermal.SchemaProp) == 1)
                    {
                        if (physics.FlameTemperature == o.GetIntProperty(QebThermal.SetFlameProp, int.MinValue)) physics.FlameTemperature = o.GetIntProperty(QebThermal.PrevFlameProp, 350);
                        if (physics.VaporTemperature == o.GetIntProperty(QebThermal.SetVaporProp, int.MinValue)) physics.VaporTemperature = o.GetIntProperty(QebThermal.PrevVaporProp, 10000);
                    }
                }
                var entry = o.GetActivatedAbilityByCommand(QebThermal.Command);
                if (entry != null) { Guid g = entry.ID; RemoveMyActivatedAbility(ref g); }
                string[] props = { QebThermal.SchemaProp, QebThermal.PrevFlameProp, QebThermal.PrevVaporProp, QebThermal.SetFlameProp, QebThermal.SetVaporProp,
                    QebThermal.SetInsulationProp, QebThermal.CoreKProp, QebThermal.HotProp, QebThermal.StageProp, QebThermal.ContainedProp };
                for (int i = 0; i < props.Length; i++) o.RemoveIntProperty(props[i]);
            }
            Configured = false; synced = false;
            base.Remove();
        }
    }
}
