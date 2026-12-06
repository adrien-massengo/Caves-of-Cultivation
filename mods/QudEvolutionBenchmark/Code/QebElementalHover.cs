using System;
using System.Linq;
using XRL.World.Capabilities;

namespace XRL.World.Parts
{
    // Blueprint-owned capability. No wing mutation, body part or global state.
    // Uses native flight restrictions: surface/whitelisted cells only.
    [Serializable]
    public class QebElementalHover : IPart, IFlightSource
    {
        public bool Flying;
        public Guid Ability = Guid.Empty;
        public int FlightLevel { get { return 1; } }
        public int FlightBaseFallChance { get { return 0; } }
        public bool FlightRequiresOngoingEffort { get { return false; } }
        public string FlightEvent { get { return "qeb.cmd.hover"; } }
        public string FlightActivatedAbilityClass { get { return "Monster"; } }
        public string FlightSourceDescription { get { return "elemental hover"; } }
        public bool FlightFlying { get { return Flying; } set { Flying = value; } }
        public Guid FlightActivatedAbilityID { get { return Ability; } set { Ability = value; } }

        void Setup()
        {
            if (Ability == Guid.Empty) Flight.AbilitySetup(ParentObject, ParentObject, this);
        }
        public override void Initialize() { base.Initialize(); Setup(); }
        public override void AddedAfterCreation() { base.AddedAfterCreation(); Setup(); }
        public override void Remove()
        {
            Flight.StopFlying(ParentObject, ParentObject, this, Silent: true);
            Flight.AbilityTeardown(ParentObject, ParentObject, this);
            base.Remove();
        }
        public override bool WantEvent(int id, int cascade)
        {
            return id == CommandEvent.ID || id == EndTurnEvent.ID || id == EnteredCellEvent.ID
                || id == ObjectStoppedFlyingEvent.ID || id == MovementModeChangedEvent.ID
                || id == BodyPositionChangedEvent.ID || id == AttemptToLandEvent.ID
                || id == GetMovementCapabilitiesEvent.ID || base.WantEvent(id, cascade);
        }
        public override bool HandleEvent(CommandEvent e)
        {
            if (e.Command != FlightEvent) return base.HandleEvent(e);
            Setup();
            if (!ParentObject.IsActivatedAbilityUsable(Ability)) return false;
            if (Flying)
            {
                // Voluntary landing must not silently drop the player down a shaft.
                if (ParentObject.CurrentCell != null && ParentObject.CurrentCell.Objects.Any(x => x.GetPart<StairsDown>()?.PullDown == true))
                {
                    ParentObject.Fail("Move over solid ground before ending your hover.");
                    return false;
                }
                Flight.StopFlying(ParentObject, ParentObject, this);
            }
            else Flight.StartFlying(ParentObject, ParentObject, this);
            return false;
        }
        public override bool HandleEvent(GetMovementCapabilitiesEvent e)
        {
            if (e.Actor == ParentObject)
            {
                Setup(); var ability = ParentObject.GetActivatedAbility(Ability);
                if (ability != null) e.Add(ability.DisplayName, FlightEvent, 19000, ability);
            }
            return base.HandleEvent(e);
        }
        public override bool HandleEvent(EndTurnEvent e) { Flight.MaintainFlight(ParentObject, ParentObject, this); return base.HandleEvent(e); }
        public override bool HandleEvent(EnteredCellEvent e) { Flight.CheckFlight(ParentObject, ParentObject, this); return base.HandleEvent(e); }
        public override bool HandleEvent(ObjectStoppedFlyingEvent e) { Flight.SyncFlying(ParentObject, ParentObject, this); return base.HandleEvent(e); }
        void MovementChanged(string to, bool involuntary)
        {
            if (!Flying || to == "Flying") return;
            if (involuntary) Flight.FailFlying(ParentObject, ParentObject, this);
            else Flight.StopFlying(ParentObject, ParentObject, this);
        }
        public override bool HandleEvent(BodyPositionChangedEvent e) { MovementChanged(e.To, e.Involuntary); return base.HandleEvent(e); }
        public override bool HandleEvent(MovementModeChangedEvent e) { MovementChanged(e.To, e.Involuntary); return base.HandleEvent(e); }
        public override bool HandleEvent(AttemptToLandEvent e)
        {
            if (Flying && Flight.StopFlying(ParentObject, ParentObject, this)) return false;
            return base.HandleEvent(e);
        }
    }
}
