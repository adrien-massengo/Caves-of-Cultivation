using System;
using System.Text;
using QudEvolutionBenchmark;
using XRL;
using XRL.Rules;
using XRL.UI;
using XRL.World;

// v0.8.0 Cultivation Sects: parts attached by blueprint (SectObjectBlueprints.xml). Original code, MIT, no Harmony.
// Every part is inert when the Cultivation Sects option is off, and none of them stores anything in the creature except the two identity strings.
#if !VERSION_1_0
namespace XRL.World.Parts
{
    /// <summary>Identity and behaviour hooks of a sect member (warden, disciple, steward, elder, master). Per-turn work: one visibility test until its sect is known.</summary>
    [Serializable]
    public class QebSectNpc : IPart
    {
        public string Sect = "", Role = "";

        public override bool WantEvent(int ID, int cascade)
        {
            return base.WantEvent(ID, cascade) || ID == EndTurnEvent.ID || ID == GetShortDescriptionEvent.ID || ID == BeforeDeathRemovalEvent.ID;
        }

        public override bool HandleEvent(EndTurnEvent E)
        {
            try { if (QebSects.Enabled() && !QebSects.IsKnown(Sect) && ParentObject.IsVisible()) QebSects.Discover(Sect, "sighting"); }
            catch (Exception ex) { MetricsManager.LogError("QebSectNpc.EndTurn: " + ex); }
            if (!ParentObject.HasPart<QebCvNpc>()) QebCvNpcWorld.Adopt(ParentObject);       // v0.9.3: a sect member of an older save takes up its cultivator profile once (no field of this part changed)
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            try
            {
                var s = QebSects.Get(Sect);
                if (s != null && E.Postfix != null && QebSects.Enabled())
                {
                    if (!QebSects.IsKnown(Sect)) QebSects.Discover(Sect, "look");
                    E.Postfix.Append("\n{{c|Sect:}} ").Append(s.Name).Append(" (").Append(s.Orientation).Append("), ").Append(Role).Append('.');
                }
            }
            catch (Exception ex) { MetricsManager.LogError("QebSectNpc.Look: " + ex); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(BeforeDeathRemovalEvent E)
        {
            try
            {
                if (E.Dying == ParentObject && QebSects.Enabled() && E.Killer != null && E.Killer.IsPlayerControlled() && QebSects.Member() == Sect)
                {
                    // killing one of your own house: the house will not forget (the native GivesRep on the creature already adjusts reputation); the membership is lost.
                    XRL.Messages.MessageQueue.AddPlayerMessage("{{R|You have shed the blood of your own house. It will not take you back lightly.}}");
                    QebSects.Leave(The.Player);   // a companion may have struck the blow: the member who loses house and token is the player
                }
            }
            catch (Exception ex) { MetricsManager.LogError("QebSectNpc.Death: " + ex); }
            return base.HandleEvent(E);
        }
    }

    /// <summary>A sect banner or gate: discovers its sect when seen, and names the sect in its description.</summary>
    [Serializable]
    public class QebSectBanner : IPart
    {
        public string Sect = "";

        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == EndTurnEvent.ID || ID == GetShortDescriptionEvent.ID; }

        public override bool HandleEvent(EndTurnEvent E)
        {
            try { if (QebSects.Enabled() && !QebSects.IsKnown(Sect) && ParentObject.IsVisible()) QebSects.Discover(Sect, "banner"); }
            catch (Exception ex) { MetricsManager.LogError("QebSectBanner.EndTurn: " + ex); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            try
            {
                var s = QebSects.Get(Sect);
                if (s != null && E.Postfix != null) E.Postfix.Append("\n{{c|Sect:}} ").Append(s.Name).Append(" (").Append(s.Orientation).Append(").");
            }
            catch (Exception ex) { MetricsManager.LogError("QebSectBanner.Look: " + ex); }
            return base.HandleEvent(E);
        }
    }

    /// <summary>The membership token: its description shows the holder's standing. It is an ordinary carried item (no effect).</summary>
    [Serializable]
    public class QebSectToken : IPart
    {
        public string Sect = "";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetShortDescriptionEvent.ID; }
        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            try
            {
                if (E.Postfix != null && QebSects.Enabled() && The.Player != null && QebSects.Member() == Sect) E.Postfix.Append("\n\n").Append(QebSects.Status(The.Player));
                else if (E.Postfix != null) E.Postfix.Append("\n\n{{y|You are not of this house; the token is only a plaque.}}");
            }
            catch (Exception ex) { MetricsManager.LogError("QebSectToken.Look: " + ex); }
            return base.HandleEvent(E);
        }
    }

    /// <summary>Invisible placeholder merged into native creature tables; replaced at creation by a sect patrol inside that sect's territory (same pattern as QebWildSlot).</summary>
    [Serializable]
    public class QebSectSlot : IPart
    {
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == BeforeObjectCreatedEvent.ID || ID == EnteredCellEvent.ID; }

        public override bool HandleEvent(BeforeObjectCreatedEvent E)
        {
            try
            {
                string zone = ZoneManager.zoneGenerationContextZoneID;
                if (QebSects.Enabled() && !QebWildWorld.BlockedZone(zone))
                {
                    int inf; string owner = QebSects.TerritoryOfZone(zone, out inf);
                    if (owner != null && Stat.Random(1, 100) <= inf * QebSects.PatrolPct / 100)
                    {
                        string role = inf >= 50 && Stat.Random(1, 100) <= 20 ? "elder" : "disciple";
                        var bp = "QEB_Sect_" + owner + "_" + role;
                        var o = GameObject.Create(bp);
                        if (o != null) { E.ReplacementObject = o; QebSects.PatrolsSpawned++; QebSects.LastPatrol = zone + ":" + bp + ":" + inf; return base.HandleEvent(E); }
                    }
                }
                QebSects.PatrolsSuppressed++;
            }
            catch (Exception ex) { MetricsManager.LogError("QebSectSlot: " + ex); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EnteredCellEvent E) { ParentObject.Obliterate(null, true); return false; }
    }

    /// <summary>A realm gate: Mode "enter" (in a sect seat) or "exit" (inside the realm). Stepping onto it asks once; the way back is always open.</summary>
    [Serializable]
    public class QebRealmGate : IPart
    {
        public string Realm = "", Mode = "enter";

        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == ObjectEnteredCellEvent.ID || ID == GetShortDescriptionEvent.ID; }

        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            try
            {
                var r = QebSects.Realm(Realm);
                if (r != null && E.Postfix != null) E.Postfix.Append(Mode == "enter" ? "\n{{c|Leads to:}} a hidden realm, " + r.Name + "." : "\n{{c|Leads:}} back to the ordinary world.");
            }
            catch (Exception ex) { MetricsManager.LogError("QebRealmGate.Look: " + ex); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(ObjectEnteredCellEvent E)
        {
            try
            {
                var who = E.Object; if (who == null || !who.IsPlayer()) return base.HandleEvent(E);
                var r = QebSects.Realm(Realm); if (r == null) return base.HandleEvent(E);
                string text;
                if (Mode == "exit")
                {
                    if (Popup.ShowYesNo("Step back through the golden gate into the ordinary world?") != DialogResult.Yes) return base.HandleEvent(E);
                    if (!QebSects.ExitRealm(who, r, out text)) Popup.ShowFail(text);
                    return base.HandleEvent(E);
                }
                if (!QebSects.Enabled()) return base.HandleEvent(E);
                string why = QebSects.RealmRefusal(who, r);
                if (why != null) { Popup.ShowFail(why); return base.HandleEvent(E); }
                if (Popup.ShowYesNo("The gate shimmers. Step through into " + r.Name + "?\n\nThe way back opens beside where you arrive, and stays open.") != DialogResult.Yes) return base.HandleEvent(E);
                if (!QebSects.EnterRealm(who, r, ParentObject.CurrentCell, out text)) Popup.ShowFail(text);
            }
            catch (Exception ex) { MetricsManager.LogError("QebRealmGate: " + ex); }
            return base.HandleEvent(E);
        }
    }

    /// <summary>The guardian of a realm: marks the realm cleared when it falls (the relic is carried as ordinary inventory and drops with it).</summary>
    [Serializable]
    public class QebRealmBoss : IPart
    {
        public string Realm = "";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == BeforeDeathRemovalEvent.ID; }
        public override bool HandleEvent(BeforeDeathRemovalEvent E)
        {
            if (E.Dying == ParentObject) QebSects.RealmBossFell(Realm, E.Killer);
            return base.HandleEvent(E);
        }
    }
}
#else
namespace XRL.World.Parts
{
    // 2.0.211: the sect parts are inert (sects are not built on the default branch).
    [Serializable] public class QebSectNpc : IPart { public string Sect = "", Role = ""; }
    [Serializable] public class QebSectBanner : IPart { public string Sect = ""; }
    [Serializable] public class QebSectToken : IPart { public string Sect = ""; }
    [Serializable] public class QebSectSlot : IPart { }
    [Serializable] public class QebRealmGate : IPart { public string Realm = "", Mode = "enter"; }
    [Serializable] public class QebRealmBoss : IPart { public string Realm = ""; }
}
#endif
