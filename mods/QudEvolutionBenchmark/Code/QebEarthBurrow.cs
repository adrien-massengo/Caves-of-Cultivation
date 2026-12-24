using System;
using System.Collections.Generic;
using XRL;
using QudEvolutionBenchmark;

namespace XRL.World.Parts
{
    [Serializable]
    public class QebEarthBurrow : IPart
    {
        public Guid Ability = Guid.Empty;
        [NonSerialized] bool working;
        [NonSerialized] GameObject workTarget;
        // Exact installed natural blueprints only (allowlist now shared as QebWorld.IsNaturalRock,
        // terrain tier 3). Constructed/quest variants, animated walls and arbitrary modded
        // descendants do not inherit access. v0.5.0 also routes the wall through the DL-05
        // world policy: QebWorld.Protected (important/heritage/NoDamage/excavatory) and tier 3.
        void Setup()
        {
            if (Ability == Guid.Empty)
                Ability = AddMyActivatedAbility("Earth Burrow", "qeb.cmd.earth.burrow", "Monster",
                    "Work an adjacent visible natural rock wall with your existing stone core. Native melee, penetration, damage vetoes and normal action cost apply; four penetrating hits normally excavate it. No doors, owned/important walls, zone edges or vertical passages.", "*", UITileDefault: QebTint.Ability(QebTint.Bare("qeb.cmd.earth.burrow", null)));
        }
        public override void Initialize() { base.Initialize(); Setup(); }
        public override void AddedAfterCreation() { base.AddedAfterCreation(); Setup(); }
        public override void Remove() { RemoveMyActivatedAbility(ref Ability); base.Remove(); }
        public override void Register(GameObject obj, IEventRegistrar registrar)
        {
            registrar.Register("DealDamage"); base.Register(obj, registrar);
        }
        public override bool WantEvent(int id, int cascade)
        {
            return id == CommandEvent.ID || id == GetMovementCapabilitiesEvent.ID || base.WantEvent(id, cascade);
        }
        public override bool HandleEvent(GetMovementCapabilitiesEvent e)
        {
            if (e.Actor == ParentObject) { Setup(); e.Add("Earth Burrow", "qeb.cmd.earth.burrow", 1500, ParentObject.GetActivatedAbility(Ability)); }
            return base.HandleEvent(e);
        }
        public override bool HandleEvent(CommandEvent e)
        {
            if (e.Command != "qeb.cmd.earth.burrow") return base.HandleEvent(e);
            Setup();
            if (!working && ParentObject.IsActivatedAbilityUsable(Ability))
                Excavate(e.TargetCell ?? PickWall());
            return false;
        }
        // v0.5.0 (I-01/I-03): the wall is chosen in the mod-owned area picker (range 1). Each hovered cell is judged by
        // Rejection, the same test Excavate applies, so a cell the picker accepts is a wall the action will work.
        // Non-player actors and a cancelled pick return null (free and silent, as before).
        Cell PickWall()
        {
            var p = ParentObject; var origin = p == null ? null : p.CurrentCell;
            if (origin == null || !p.IsPlayer()) return null;
            var q = new QebAreaRequest
            {
                Actor = p, Label = "Earth Burrow: choose an adjacent natural wall", Range = 1, Visible = true, Policy = QebPolicy.Precise, Terrain = 3, Cap = 1,
                Build = cur =>
                {
                    if (cur == null || cur.ParentZone != origin.ParentZone) return null;
                    // A one-cell territory: walls are solid, and only territory shapes admit solid cells.
                    var s = ApexShape.Disc(cur, 0, true); s.Add(cur, ApexShape.Main); return s;
                },
                Check = cur => { GameObject wall; string r = Rejection(cur, out wall); return r == "" ? "choose an adjacent wall." : r; }
            };
            q.Notes("wall to excavate", "", "", "", "");
            return QebAreaPicker.Pick(q);
        }
        string Rejection(Cell cell, out GameObject wall)
        {
            wall = null; var p = ParentObject; var origin = p?.CurrentCell;
            if (working || !GameObject.Validate(p) || p.IsInGraveyard() || p.Stat("Hitpoints") <= 0 || origin == null)
                return "You cannot burrow in your current state.";
            var body = p.GetPart<Body>();
            if (body == null || body.Anatomy != "qeb.body.stone-core" || body.GetDismemberedPartCount() != 0 || body.GetTopLevelDynamicParts().Count != 0)
                return "Earth Burrow requires your intact stone-core body.";
            if (cell == null) return ""; // native cancellation, free and silent
            if (origin.OnWorldMap() || cell.ParentZone != origin.ParentZone || Math.Max(Math.Abs(cell.X-origin.X),Math.Abs(cell.Y-origin.Y)) != 1)
                return "Choose an adjacent wall in this zone; vertical and world-map excavation is unavailable.";
            if (cell.X <= 0 || cell.Y <= 0 || cell.X >= cell.ParentZone.Width-1 || cell.Y >= cell.ParentZone.Height-1)
                return "Earth Burrow cannot excavate zone boundaries.";
            if (!cell.IsVisible() || !p.HasLOSTo(cell)) return "You must see the wall you intend to excavate.";
            int count = 0; var objects = cell.Objects;
            for (int i = 0; i < objects.Count; i++)
            {
                var x = objects[i];
                if (x.HasPart<StairsUp>() || x.HasPart<StairsDown>() || x.IsDoor() || x.Brain != null)
                    return "A creature, door or transition obstructs safe excavation.";
                if (x.IsWall()) { count++; wall = x; }
            }
            if (count != 1) { wall = null; return "There is no single natural wall here to excavate."; }
            if (!QebWorld.IsNaturalRock(wall) || QebWorld.TerrainTier(wall) != 3 || QebWorld.Protected(wall, true)
                || !wall.IsDiggable() || wall.HasPart<Body>() || wall.IsOwned() || wall.IsImportant()
                || wall.HasTagOrProperty("QuestItem") || wall.HasTagOrProperty("Important") || wall.HasTagOrProperty("Indestructible")
                || wall.HasTagOrProperty("ExcavatoryTerrainFeature") || !wall.HasStat("Hitpoints") || wall.Stat("Hitpoints") <= 0)
                return "This wall is constructed, protected, indestructible or outside Earth Burrow's natural terrain limits.";
            if (!OkayToDamageEvent.Check(wall,p)) return "Native ownership or structural protection prevents excavation.";
            return null;
        }
        public bool Excavate(Cell cell)
        {
            GameObject wall; string reason=Rejection(cell,out wall);
            if (reason != null) { if(reason!="") ParentObject?.Fail(reason); return false; }
            if (!ParentObject.CanMoveExtremities("Burrow",ShowMessage:true)) return false;
            var origin=ParentObject.CurrentCell;
            if (!GameObject.Validate(wall) || ParentObject.IsInGraveyard() || ParentObject.Stat("Hitpoints")<=0
                || origin==null || wall.CurrentCell!=cell || cell.ParentZone!=origin.ParentZone
                || Math.Max(Math.Abs(cell.X-origin.X),Math.Abs(cell.Y-origin.Y))!=1) return false;
            int before=wall.Stat("Hitpoints");
            working=true;workTarget=wall;
            try
            {
                // Supported normal attack dispatch: original natural weapon/body,
                // native hit/penetration/AV, target damage/death/terrain callbacks,
                // one native melee energy charge. No terrain deletion or movement.
                bool used=Combat.AttackObject(ParentObject,wall,Properties:"QebEarthBurrow",PenModifier:24,PenCapModifier:24);
                if (GameObject.Validate(ParentObject) && !ParentObject.IsInGraveyard() && ParentObject.CurrentCell==origin)
                {
                    if (!cell.Objects.Contains(wall)) DidX("excavate","a passage through the natural wall");
                    else if (wall.Stat("Hitpoints")<before) DidX("chip","away at the natural wall ("+wall.Stat("Hitpoints")+" HP remain)");
                    else ParentObject.Fail("Your native attack made no progress; the wall resisted or blocked the work.");
                }
                return used;
            }
            finally { workTarget=null;working=false; }
        }
        public override bool FireEvent(Event e)
        {
            // Native Drill raises damage to 25% base wall HP on a penetrating hit.
            // Apply that same bounded work only during this selected wall action.
            if (working && e.ID=="DealDamage" && e.GetGameObjectParameter("Attacker")==ParentObject && e.GetGameObjectParameter("Defender")==workTarget
                && GameObject.Validate(workTarget) && workTarget.CurrentCell?.ParentZone==ParentObject?.CurrentCell?.ParentZone)
            {
                var damage=e.GetParameter("Damage") as Damage;
                if (damage!=null && e.GetIntParameter("Penetrations")>0)
                    damage.Amount=Math.Max(damage.Amount,Math.Max(1,workTarget.GetStat("Hitpoints").BaseValue/4));
            }
            return base.FireEvent(e);
        }
    }
}
