// v0.9.6 Ancient Inheritances - the parts of gate, keeper and rubbing. New saved classes; no released class changes.
using System;
using QudEvolutionBenchmark;
using XRL.UI;

#if !VERSION_1_0
namespace XRL.World.Parts
{
    /// <summary>Mode "enter" stands in the wilderness, "exit" inside. Stepping onto it asks once; the way back is always open.</summary>
    [Serializable]
    public class QebInhGate : QebVersionedPart
    {
        public string Inheritance = "", Mode = "enter";
        protected override int CurrentVersion { get { return 1; } }
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == ObjectEnteredCellEvent.ID || ID == GetShortDescriptionEvent.ID; }

        [NonSerialized] bool noted;
        /// <summary>Found by sight, as the game's SecretObject does it: a thing is drawn only when it is seen. (Furniture gets no EndTurnEvent: ActionManager sends that to the game.)</summary>
        public override bool Render(RenderEvent E)
        {
            if (!noted && Mode == "enter")
                try { if (QebInh.Known(Inheritance)) noted = true; else if (QebInh.Enabled() && The.Player != null && !The.Player.IsConfused && ParentObject.IsVisible()) { noted = true; QebInh.Learn(Inheritance, true); } }
                catch (Exception ex) { noted = true; MetricsManager.LogError("QebInhGate.Render: " + ex); }
            return base.Render(E);
        }
        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            var d = QebInh.Get(Inheritance);
            if (d != null && E.Postfix != null) E.Postfix.Append(Mode == "exit" ? "\n{{c|Leads:}} back to the ordinary world." : "\n{{c|Leads to:}} " + d.Name + " (" + d.Kind + ").\n{{c|Asks for:}} " + QebInh.Asked(d) + (d.Seals > 0 ? ", and the seals of " + d.Seals + " keepers" : "") + ".");
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(ObjectEnteredCellEvent E)
        {
            try { if (E.Object != null && E.Object.IsPlayer()) Step(E.Object); }
            catch (Exception ex) { MetricsManager.LogError("QebInhGate: " + ex); }
            return base.HandleEvent(E);
        }
        void Step(GameObject who)
        {
            var d = QebInh.Get(Inheritance); string text;
            if (Mode == "exit")
            {
                if (Popup.ShowYesNo("Step back through the golden gate into the ordinary world?") == DialogResult.Yes && !QebInh.Leave(who, d, out text)) Popup.ShowFail(text);
                return;
            }
            if (d == null) return;
            text = QebInh.Refusal(who, d); if (text != null) { Popup.ShowFail(text); return; }
            if (Popup.ShowYesNo("The way stands open. Step through into " + d.Short + "?\n\nIts keepers are measured for " + QebInh.Asked(d) + ". The way back opens beside where you arrive, and stays open.") != DialogResult.Yes) return;
            if (!QebInh.Enter(who, d, ParentObject.CurrentCell, out text)) Popup.ShowFail(text);
        }
    }

    /// <summary>The keeper of a realm. What it carries is ordinary inventory and drops with it.</summary>
    [Serializable]
    public class QebInhKeeper : QebVersionedPart
    {
        public string Inheritance = "";
        protected override int CurrentVersion { get { return 1; } }
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == BeforeDeathRemovalEvent.ID; }
        public override bool HandleEvent(BeforeDeathRemovalEvent E) { if (E.Dying == ParentObject) QebInh.KeeperFell(Inheritance, E.Killer); return base.HandleEvent(E); }
    }

    /// <summary>A stone rubbing: read once, it writes the place into the journal. One that tells nothing new is not used up.</summary>
    [Serializable]
    public class QebInhRubbing : QebVersionedPart
    {
        public const string Cmd = "QebInhRead";
        public string Inheritance = "";
        protected override int CurrentVersion { get { return 1; } }
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID; }
        public override bool HandleEvent(GetInventoryActionsEvent E) { if (E.Actor != null && E.Actor.IsPlayer()) E.AddAction(new InventoryAction { Name = "QebInhRead", Display = "read", Command = Cmd, Key = 'r', AsMinEvent = true }); return base.HandleEvent(E); }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd) return base.HandleEvent(E);
            var d = QebInh.Get(Inheritance);
            if (!QebInh.Enabled()) { Popup.ShowFail("The lines lead nowhere. (Ancient inheritances are turned off in the options.)"); return false; }
            if (d == null || QebInh.GateZone(Inheritance) == null) { Popup.ShowFail("The lines lead nowhere in this world."); return false; }
            if (!QebInh.Learn(Inheritance, false)) { Popup.ShowFail("You already know the way to " + d.Short + "."); return false; }
            ParentObject.SplitFromStack(); ParentObject.Obliterate(); E.Actor.UseEnergy(1000, "Item");
            Popup.Show("You follow the lines with a finger until the ink is gone. Now you know the way to " + d.Short + ".\n\nIt asks for " + QebInh.Asked(d) + ". The place is in your journal."); E.RequestInterfaceExit(); return false;
        }
    }
}
#else
// 2.0.211: inert, like the sects (their placement code is not built on the old default branch).
namespace XRL.World.Parts
{
    [Serializable] public class QebInhGate : QebVersionedPart { public string Inheritance = "", Mode = "enter"; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhKeeper : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhRubbing : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } }
}
#endif
