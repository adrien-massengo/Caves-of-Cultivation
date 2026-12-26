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
            if (d != null && E.Postfix != null) E.Postfix.Append(Mode == "exit" ? "\n{{c|Leads:}} back to the ordinary world." : "\n{{c|Leads to:}} " + d.Name + " (" + d.Kind + ").\n{{c|Asks for:}} " + QebInh.Asked(d) + (d.Seals > 0 ? ", and the seals of " + d.Seals + " keepers" : "") + "." + (d.Rule.Length > 0 ? "\n{{c|Its rule:}} " + d.Rule : ""));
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
            if (Popup.ShowYesNo("The way stands open. Step through into " + d.Short + "?\n\n" + (d.Rule.Length > 0 ? "{{W|" + d.Rule + "}}\n\n" : "") + "Its keepers are measured for " + QebInh.Asked(d) + ". The way back opens beside where you arrive, and stays open.") != DialogResult.Yes) return;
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
        public override bool HandleEvent(BeforeDeathRemovalEvent E) { if (E.Dying == ParentObject) QebInh.KeeperFell(Inheritance, E.Killer, ParentObject); return base.HandleEvent(E); }
    }

    /// <summary>v1.2.0: a coffer whose first opening matters. The game says "Opening" every time and for everybody, so the coffer remembers by itself.</summary>
    [Serializable]
    public class QebInhCoffer : QebVersionedPart
    {
        public string Inheritance = ""; public bool Opened;
        protected override int CurrentVersion { get { return 1; } }
        public override bool SameAs(IPart p) { return false; }
        string Play { get { var d = QebInh.Get(Inheritance); return d == null ? "" : d.Play; } }
        public override void Register(GameObject o, IEventRegistrar r) { r.Register("Opening"); r.Register("BeforeOpen"); base.Register(o, r); }
        public override bool FireEvent(Event E)
        {
            if (E.ID == "BeforeOpen" && !Opened && Play == "guests" && !Ask()) return false;
            if (E.ID == "Opening" && !Opened)
            {
                Opened = true;
                switch (Play)
                {
                    case "hunter": QebInh.Heard(Inheritance, ParentObject); break;
                    case "sleepers": if (QebInh.WakeNear(Inheritance, ParentObject.CurrentCell, QebInh.CofferWakes) > 0) QebCv.Say("{{Y|The lid creaks. Somebody near you wakes.}}"); break;
                    case "guests":
                    {
                        string k = QebInh.KOpens + Inheritance; int n = The.Game.GetIntGameState(k, 0) + 1; The.Game.SetIntGameState(k, n);
                        if (n == 1 && QebInh.Peace(Inheritance) < 2) QebCv.Say("{{G|This one is a gift.}} The others belong to the house."); else QebInh.EndPeace(Inheritance, ParentObject.CurrentZone); break;
                    }
                }
            }
            return base.FireEvent(E);
        }
        /// <summary>In peace the first coffer is free; before another one the visitor is asked. The event names nobody, so only a visitor who stands beside it is asked, and nobody else gets it open.</summary>
        bool Ask()
        {
            if (QebInh.Peace(Inheritance) == 2 || The.Game.GetIntGameState(QebInh.KOpens + Inheritance, 0) == 0) return true;
            var p = The.Player; if (p == null || p.CurrentZone != ParentObject.CurrentZone || p.DistanceTo(ParentObject) > 1) return false;
            return Popup.ShowYesNo("You have had your gift. Whoever opens a second coffer is no guest any more, and {{R|everybody here will be your enemy}}.\n\nOpen it?") == DialogResult.Yes;
        }
    }

    /// <summary>v1.2.0: one that sleeps until something near it is opened or dies. The sleep is an ordinary effect of the game.</summary>
    [Serializable]
    public class QebInhSleeper : QebVersionedPart
    {
        public string Inheritance = "";
        protected override int CurrentVersion { get { return 1; } }
        public override bool SameAs(IPart p) { return false; }
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == EarlyBeforeDeathRemovalEvent.ID; }
        /// <summary>The game lets every cry for help within twenty cells wake who sleeps. Here only what lies near wakes them. Such an event reaches registered handlers alone, WantEvent is never asked.</summary>
        public override void Register(GameObject o, IEventRegistrar r) { r.Register(AIHelpBroadcastEvent.ID); base.Register(o, r); }
        public override bool HandleEvent(AIHelpBroadcastEvent E) { return !ParentObject.HasEffect<XRL.World.Effects.Asleep>() && base.HandleEvent(E); }
        public override bool HandleEvent(EarlyBeforeDeathRemovalEvent E) { if (E.Dying == ParentObject && QebInh.WakeNear(Inheritance, ParentObject.CurrentCell, QebInh.DeathWakes) > 0) QebCv.Say("{{Y|Somebody near it wakes.}}"); return base.HandleEvent(E); }
    }

    /// <summary>v1.2.0: an inhabitant that keeps the peace. The game asks twice before a creature takes a blow amiss: "CanBeAngeredByDamage", and after every attack with a weapon, hit or miss, "CanBeAngeredByBeingAttacked". Here the peace answers both.</summary>
    [Serializable]
    public class QebInhHost : QebVersionedPart
    {
        public string Inheritance = "";
        protected override int CurrentVersion { get { return 1; } }
        public override bool SameAs(IPart p) { return false; }
        public override void Register(GameObject o, IEventRegistrar r) { r.Register("CanBeAngeredByDamage"); r.Register("CanBeAngeredByBeingAttacked"); base.Register(o, r); }
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == EarlyBeforeDeathRemovalEvent.ID || ID == ZoneActivatedEvent.ID || ID == GetShortDescriptionEvent.ID || ID == TookDamageEvent.ID || ID == AfterAddOpinionEvent.ID; }
        bool InPeace { get { return QebInh.Peace(Inheritance) < 2; } }
        /// <summary>A blow that was meant: not an accident, not gas, not what goes on by itself.</summary>
        public static bool Meant(Damage d) { return d != null && d.Amount > 0 && !d.HasAttribute("Accidental") && !d.HasAttribute("Gas") && !d.HasAttribute("Unavoidable") && !d.HasAttribute("Environmental"); }
        public override bool FireEvent(Event E)
        {
            if ((E.ID == "CanBeAngeredByDamage" || E.ID == "CanBeAngeredByBeingAttacked") && InPeace)
            {
                var by = E.GetGameObjectParameter("Attacker"); if (by == null) return base.FireEvent(E); if (!by.IsPlayer()) return by.IsPlayerLed() || by.IsPlayerControlled() ? false : base.FireEvent(E);      // a companion's blow would otherwise be laid at its leader's door
                if (E.ID == "CanBeAngeredByDamage" && !Meant(E.GetParameter("Damage") as Damage) || !Slip()) return false;
            }
            return base.FireEvent(E);
        }
        /// <summary>A blow of the visitor. The first is forgiven with a warning, and so is everything else in the same turn (one sweep, one slip); true = the peace is over.</summary>
        bool Slip()
        {
            long now = The.Game.Turns; string k = QebInh.KPeace + Inheritance + ".turn";
            if (QebInh.Peace(Inheritance) == 0) { The.Game.SetInt64GameState(k, now); QebInh.Warn(Inheritance); return false; }
            if (The.Game.GetInt64GameState(k, 0L) == now) return false;
            QebInh.EndPeace(Inheritance, ParentObject.CurrentZone); return true;
        }
        /// <summary>Some skills of the game (a slam that is resisted, a dismembering blow) ask nobody and write the grudge down at once. In peace it is forgotten again, and counts as the blow it was.</summary>
        public override bool HandleEvent(AfterAddOpinionEvent E)
        {
            if (E.Actor == ParentObject && InPeace && E.Subject != null && E.Opinion != null && E.Opinion.Value < 0 && E.Subject.IsPlayerControlled() && (!E.Subject.IsPlayer() || !(E.Opinion is XRL.World.AI.OpinionAttack) || !Slip()))
            { XRL.World.AI.OpinionList l; if (ParentObject.Brain.Opinions.TryGetValue(E.Subject.BaseID, out l)) l.Remove(E.Opinion); }
            return base.HandleEvent(E);
        }
        /// <summary>What is no blow (gas, poison, a companion) costs no peace, but nobody lets himself be killed that way: below half its life a guest defends itself, and so do the others.</summary>
        public override bool HandleEvent(TookDamageEvent E)
        {
            var p = The.Player; var by = E.Actor;
            if (E.Object == ParentObject && InPeace && E.Damage != null && E.Damage.Amount > 0 && ParentObject.hitpoints * 2 < ParentObject.baseHitpoints && p != null && p.CurrentZone == ParentObject.CurrentZone && (by == null || (by.IsPlayer() ? !Meant(E.Damage) : by.IsPlayerControlled())))
                QebInh.EndPeace(Inheritance, ParentObject.CurrentZone);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(EarlyBeforeDeathRemovalEvent E) { if (E.Dying == ParentObject && InPeace && E.Killer != null && (E.Killer.IsPlayerControlled() || E.Killer.IsPlayerLed())) QebInh.EndPeace(Inheritance, ParentObject.CurrentZone); return base.HandleEvent(E); }
        public override bool HandleEvent(ZoneActivatedEvent E) { if (!InPeace) Rise(); return base.HandleEvent(E); }
        public override bool HandleEvent(GetShortDescriptionEvent E) { if (InPeace && E.Postfix != null) E.Postfix.Append("\n{{c|It keeps the peace of the house.}}"); return base.HandleEvent(E); }
        public void Rise()
        {
            var b = ParentObject.Brain; if (b == null || b.Allegiance.Hostile || ParentObject.IsPlayerControlled() || ParentObject.IsPlayerLed()) return;
            var a = b.Allegiance; a.Clear(); a[QebInh.Faction] = 100; a.Calm = false; a.Hostile = true; var p = The.Player; if (p != null && p.CurrentZone == ParentObject.CurrentZone) QebInh.Call(ParentObject, p, "because the peace is over");
        }
    }

    /// <summary>v1.2.0: something of a realm that the visitor does one thing with, once, after a question.</summary>
    [Serializable]
    public abstract class QebInhThing : QebVersionedPart
    {
        public string Inheritance = "";
        protected override int CurrentVersion { get { return 1; } }
        protected abstract string Label { get; } protected abstract string Question { get; } protected abstract bool Open { get; } protected abstract string Told { get; }
        protected abstract void Do(GameObject who);
        public override bool SameAs(IPart p) { return false; }
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetShortDescriptionEvent.ID || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID || ID == CanSmartUseEvent.ID || ID == CommandSmartUseEvent.ID; }
        public override bool HandleEvent(GetShortDescriptionEvent E) { if (E.Postfix != null) E.Postfix.Append("\n{{c|" + Told + "}}"); return base.HandleEvent(E); }
        public override bool HandleEvent(GetInventoryActionsEvent E) { if (Open && E.Actor != null && E.Actor.IsPlayer()) E.AddAction(new InventoryAction { Name = "QebInhDo", Display = Label, Command = "QebInhDo", Key = 'b', AsMinEvent = true }); return base.HandleEvent(E); }
        public override bool HandleEvent(InventoryActionEvent E) { if (E.Command != "QebInhDo") return base.HandleEvent(E); Try(E.Actor, true); E.RequestInterfaceExit(); return false; }
        public override bool HandleEvent(CanSmartUseEvent E) { return !Open || E.Actor == null || !E.Actor.IsPlayer(); }      // false = it can be used
        public override bool HandleEvent(CommandSmartUseEvent E) { if (!Open || E.Actor == null || !E.Actor.IsPlayer()) return base.HandleEvent(E); Try(E.Actor, true); return false; }
        public bool Try(GameObject who, bool ask)
        {
            if (!Open || who == null || !who.IsPlayer() || ask && Popup.ShowYesNo(Question) != DialogResult.Yes) return false;
            who.UseEnergy(1000, "Physical"); Do(who); return true;
        }
    }
    [Serializable]
    public class QebInhMarked : QebInhThing
    {
        protected override string Label { get { return "break it open"; } } protected override bool Open { get { return ParentObject.CurrentCell != null; } }
        protected override string Question { get { return "It is hot behind this wall. If you break it, {{R|the heat comes out and burns you, and those who stand guard near it come}}.\n\nBreak it open?"; } }
        protected override string Told { get { return "It is thin and can be broken open. The heat behind it would come out, and the guards would come."; } }
        protected override void Do(GameObject who) { QebInh.Break(ParentObject, who, Inheritance); }
    }
    [Serializable]
    public class QebInhSkin : QebInhThing
    {
        protected override string Label { get { return "burn it"; } } protected override bool Open { get { return QebInh.Skin(Inheritance) == 0; } }
        protected override string Question { get { return "A whole skin, soft and dry. Burn it?"; } }
        protected override string Told { get { int s = QebInh.Skin(Inheritance); return s == 0 ? "It is whole. Somebody could still slip into it." : s == 1 ? "It is ash. Nobody will wear it any more." : "It is torn from the inside. It is empty now."; } }
        protected override void Do(GameObject who) { The.Game.SetIntGameState(QebInh.KSkin + Inheritance, 1); QebCv.Say("{{W|The skin burns with a small, clear flame. Somewhere in the temple somebody cries out.}}"); Show(); }
        public void Show() { int s = QebInh.Skin(Inheritance); if (s != 0 && ParentObject.Render != null) ParentObject.Render.Tile = "QEB/Inheritance/" + Inheritance + (s == 1 ? "_ash.png" : "_torn.png"); }
    }
    /// <summary>v1.2.0: the keeper with the shed skin. The game asks before every death; the first time the answer is no.</summary>
    [Serializable]
    public class QebInhShedder : QebVersionedPart
    {
        public string Inheritance = "";
        protected override int CurrentVersion { get { return 1; } }
        public override bool SameAs(IPart p) { return false; }
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == BeforeDieEvent.ID; }
        public override bool HandleEvent(BeforeDieEvent E) { if (E.Dying == ParentObject && QebInh.Rises(ParentObject, Inheritance)) return false; return base.HandleEvent(E); }
    }
    /// <summary>v1.2.0: the shade of an old keeper; only a mark.</summary>
    [Serializable] public class QebInhShade : QebVersionedPart { public string Inheritance = "", Of = ""; protected override int CurrentVersion { get { return 1; } } public override bool SameAs(IPart p) { return false; } }

    /// <summary>v1.2.0: marks the keeper that hunts. Where it is, the game saves; how many coffers were opened is a game state.</summary>
    [Serializable] public class QebInhHunter : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } public override bool SameAs(IPart p) { return false; } }

    /// <summary>v1.2.0: one of several masters of a realm. When the first has fallen, the others take over the native abilities of its blueprint, once. The abilities themselves are saved by the game.</summary>
    [Serializable]
    public class QebInhMasters : QebVersionedPart
    {
        public string Inheritance = ""; public int Index; public bool Took;
        protected override int CurrentVersion { get { return 1; } }
        public override bool SameAs(IPart p) { return false; }
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == EarlyBeforeDeathRemovalEvent.ID || ID == ZoneActivatedEvent.ID || ID == GetShortDescriptionEvent.ID; }
        public override bool HandleEvent(EarlyBeforeDeathRemovalEvent E) { if (E.Dying == ParentObject) QebInh.MasterFalls(ParentObject, this); return base.HandleEvent(E); }
        public override bool HandleEvent(ZoneActivatedEvent E) { Take(); return base.HandleEvent(E); }
        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            var d = QebInh.Get(Inheritance); int first = QebInh.FirstFallen(Inheritance);
            if (Took && d != null && first > 0 && first <= d.Masters.Count && E.Postfix != null) E.Postfix.Append("\n{{c|It has taken over what " + d.Masters[first - 1].Name + " could do.}}");
            return base.HandleEvent(E);
        }
        public bool Take()
        {
            var d = QebInh.Get(Inheritance); int first = QebInh.FirstFallen(Inheritance); if (Took || d == null || first == 0 || first == Index + 1 || first > d.Masters.Count || ParentObject.IsPlayerControlled() || ParentObject.IsPlayerLed()) return false;
            Took = true; var have = ParentObject.RequirePart<Mutations>(); var from = GameObjectFactory.Factory.GetBlueprintIfExists(d.Masters[first - 1].Blueprint); if (from == null) return false;
            foreach (var b in from.Mutations.Values)
            {
                try
                {
                    var entry = b.Entry as MutationEntry; if (entry == null || (object)b.T == null) continue; var m = entry.CreateInstance(); if (m == null || have.HasMutation(m)) continue;      // the same way as the game's own factory
                    b.InitializePartInstance(m); if (m.CapOverride == -1) m.CapOverride = m.Level; have.AddMutation(m, m.Level);
                }
                catch (Exception ex) { MetricsManager.LogError("QebInhMasters.Take " + b.Name + ": " + ex); }
            }
            QebCv.Say("{{R|" + d.Masters[Index].Name + " takes over what " + d.Masters[first - 1].Name + " could do.}}"); return true;
        }
    }

    /// <summary>v1.2.0: one of several trees, of which only one gives its fruit. What was taken stands in the game state (QebInh.FruitTaken); the tree only knows which one it is.</summary>
    [Serializable]
    public class QebInhFruit : QebVersionedPart
    {
        public const string Cmd = "QebInhPick", Bare = "QEB/Inheritance/tree_bare.png";
        public string Inheritance = ""; public int Index;
        protected override int CurrentVersion { get { return 1; } }
        QebInhDef Def { get { return QebInh.Get(Inheritance); } }
        public void Set(string id, int index) { Inheritance = id; Index = index; Show(); }
        public string Blueprint { get { var d = Def; return d == null || Index >= d.Fruits.Length ? null : d.Fruits[Index]; } }
        GameObjectBlueprint Hangs { get { return Blueprint == null ? null : GameObjectFactory.Factory.GetBlueprintIfExists(Blueprint); } }
        public bool Open { get { return QebInh.FruitTaken(Inheritance) == 0; } }
        /// <summary>The picture is changed when one is taken, in the whole zone; Render asks again for a tree that was elsewhere.</summary>
        public void Show() { if (!Open && ParentObject.Render != null && ParentObject.Render.Tile != Bare) ParentObject.Render.Tile = Bare; }
        public override bool SameAs(IPart p) { return false; }
        public override bool WantEvent(int ID, int cascade)
        {
            return base.WantEvent(ID, cascade) || ID == GetShortDescriptionEvent.ID || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID || ID == CanSmartUseEvent.ID || ID == CommandSmartUseEvent.ID || ID == ZoneActivatedEvent.ID;
        }
        public override bool HandleEvent(ZoneActivatedEvent E) { Show(); return base.HandleEvent(E); }
        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            var h = Hangs; if (E.Postfix != null) E.Postfix.Append(!Open ? "\nIts branches are bare, and nothing will grow here again." : h == null ? "" : "\n{{c|Here hangs:}} " + h.DisplayName() + ". " + h.GetPartParameter("Description", "Short", "") + "\n{{c|Of all the fruit in this place one may be taken.}} The others are gone when it is.");
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(GetInventoryActionsEvent E) { if (Open && E.Actor != null && E.Actor.IsPlayer()) E.AddAction(new InventoryAction { Name = "QebInhPick", Display = "pick the fruit", Command = Cmd, Key = 'p', AsMinEvent = true }); return base.HandleEvent(E); }
        public override bool HandleEvent(InventoryActionEvent E) { if (E.Command != Cmd) return base.HandleEvent(E); Pick(E.Actor, true); E.RequestInterfaceExit(); return false; }
        public override bool HandleEvent(CanSmartUseEvent E) { return E.Actor == null || !E.Actor.IsPlayer(); }      // false = it can be used
        public override bool HandleEvent(CommandSmartUseEvent E) { if (E.Actor == null || !E.Actor.IsPlayer()) return base.HandleEvent(E); Pick(E.Actor, true); return false; }
        public bool Pick(GameObject who, bool ask)
        {
            var h = Hangs; string text;
            if (Open && h != null && ask && who != null && who.IsPlayer() && Popup.ShowYesNo("Here hangs " + h.DisplayName() + ".\n\n" + h.GetPartParameter("Description", "Short", "") + "\n\nOnly one fruit in this place may be taken; the others are gone for ever. Take this one?") != DialogResult.Yes) return false;
            if (!QebInh.TakeFruit(who, Def, Index, out text)) { if (who != null && who.IsPlayer()) Popup.ShowFail(text); return false; }
            var z = ParentObject.CurrentZone; if (z != null) foreach (var o in z.GetObjects(x => x.HasPart<QebInhFruit>())) o.GetPart<QebInhFruit>().Show();
            who.UseEnergy(1000, "Item"); if (ask) Popup.Show(text); return true;
        }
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
    [Serializable] public class QebInhCoffer : QebVersionedPart { public string Inheritance = ""; public bool Opened; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhHunter : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhSleeper : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public abstract class QebInhThing : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhMarked : QebInhThing { }
    [Serializable] public class QebInhSkin : QebInhThing { }
    [Serializable] public class QebInhShedder : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhShade : QebVersionedPart { public string Inheritance = "", Of = ""; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhHost : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhMasters : QebVersionedPart { public string Inheritance = ""; public int Index; public bool Took; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhFruit : QebVersionedPart { public string Inheritance = ""; public int Index; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhKeeper : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } }
    [Serializable] public class QebInhRubbing : QebVersionedPart { public string Inheritance = ""; protected override int CurrentVersion { get { return 1; } } }
}
#endif
