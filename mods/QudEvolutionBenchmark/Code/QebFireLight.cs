using System;
using QudEvolutionBenchmark;

namespace XRL.World.Parts
{
    // Same native per-render light accumulation as LightSource, owned by the
    // living actor. No detached object, timer, cached cell or serialized emitter.
    // v0.5.0: radius follows the thermal stage (4..6) and dims to 2 while the heat is
    // contained (QebThermal.LightRadius reads int properties only; no state here).
    [Serializable]
    public class QebFireLight : IPart, ILightSource
    {
        public bool IsActive()
        {
            return GameObject.Validate(ParentObject) && !ParentObject.IsInGraveyard()
                && ParentObject.Stat("Hitpoints") > 0 && ParentObject.CurrentCell != null;
        }
        public int GetRadius() { return QebThermal.LightRadius(ParentObject); }
        public bool IsDarkvision() { return false; }
        public override bool WantEvent(int id, int cascade)
        {
            return id == BeforeRenderEvent.ID || base.WantEvent(id, cascade);
        }
        public override bool HandleEvent(BeforeRenderEvent e)
        {
            if (IsActive())
            {
                var cell = ParentObject.CurrentCell;
                cell.ParentZone.AddLight(cell.X, cell.Y, GetRadius());
            }
            return base.HandleEvent(e);
        }
    }
}
