using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using QudEvolutionBenchmark;
using XRL;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Conversations;
using XRL.World.Parts;

// v0.6.4 Cultivation Societies. Original code, MIT like the rest of the mod, no Harmony.
//
// The twelve wild cultivation factions (WildFactions.xml, stable ids) become "societies": discoverable, listed in the game's own reputation screen once
// discovered, with their own conversations, with reputation earned and lost through the game's own Reputation class.
//
// Native mechanisms used (VERIFIED_LOCAL, decompile of game 2.0.213.22, kept in the private research cache):
//   Faction.Visible is serialized with the save (Factions.Save/Load) and is what the reputation screen lists (Qud.UI/FactionsStatusScreen.UpdateViewFromData).
//   Reputation.Modify / Reputation.Get (Reputation.cs), GivesRep (kill reputation exactly once through its KillRepDone flag, and the water ritual's
//   reward), GetWaterRitualReputationAmountEvent (dispatched to the player: WaterRitual.ModifyReputation), conversation delegates discovered by
//   ModManager.GetMethodsWithAttribute(ConversationDelegate, HasConversationDelegate) (ConversationDelegates.LoadDelegates).
// What is stored: the game's own faction table (Visible), the player's reputation values (native), the set of discovered societies (one string game
//   state, QebSocKnown), the capped total of reputation gained from kills per society (int game states), and two small properties on a creature
//   (QebSocRepDone, QebSocRitual). The player's stance toward a society is DERIVED on demand from the current form and never stored.
// Option off: factions are hidden again (Visible=false), no discovery, no new reputation effects, no new ritual attachments; stored values stay.
#if !VERSION_1_0
namespace QudEvolutionBenchmark
{
    public class QebSociety
    {
        public string Id, Name, Kind, Aspect, Conversation, Orientation, Territory;
        public bool SectReady;
        public HashSet<string> Lineages = new HashSet<string>(), Ritual = new HashSet<string>();
    }

    [HasOptionFlagUpdate]
    [HasCallAfterGameLoaded]
    public static class QebSocieties
    {
        public const string OptionId = "OptionQebCultivationSocieties";
        public const string KnownKey = "QebSocKnown", GainKey = "QebSocGain.", DoneKey = "QebSocRepDone", RitualKey = "QebSocRitual";
        public static int Discoveries, KillAwards, RitualAttached, AdjustedRituals;   // test-only diagnostics, never saved
        public static string LastDiscovery = "", LastAward = "";

        static bool loaded;
        static readonly List<QebSociety> all = new List<QebSociety>();
        static readonly Dictionary<string, QebSociety> byId = new Dictionary<string, QebSociety>();
        static readonly Dictionary<string, QebSociety> byLineage = new Dictionary<string, QebSociety>();
        static readonly int[] unit = new int[6], ritualRep = new int[6];
        static int hostilePct, foePct, hatePct, kinPct, aspectPct, gainCap, ritualMinStage, rKin, rAspect, rOpposed;
        // known set cache, keyed by the game it was read from
        static object knownFor; static HashSet<string> known = new HashSet<string>();

        static int I(XmlElement e, string a) { return int.Parse(e.GetAttribute(a), CultureInfo.InvariantCulture); }
        static void Fill(HashSet<string> set, string csv) { foreach (var s in csv.Split(',')) if (s.Length > 0) set.Add(s); }

        public static void Load()
        {
            if (loaded) return;
            var files = DataManager.GetXMLFilesWithRoot("qebSocieties");
            if (files.Count != 1) throw new InvalidOperationException("Exactly one qebSocieties file required, found " + files.Count);
            var doc = new XmlDocument(); doc.Load(files[0].Path);
            if (doc.DocumentElement.GetAttribute("SchemaVersion") != "1") throw new InvalidOperationException("Unknown qebSocieties schema.");
            foreach (XmlNode n in doc.DocumentElement.ChildNodes)
            {
                var e = n as XmlElement; if (e == null) continue;
                if (e.Name == "rules")
                {
                    for (int i = 0; i < 6; i++) unit[i] = I(e, "Stage" + i);
                    hostilePct = I(e, "HostilePct"); foePct = I(e, "FoePct"); hatePct = I(e, "HatePct"); kinPct = I(e, "KinPct"); aspectPct = I(e, "AspectPct"); gainCap = I(e, "GainCap");
                }
                else if (e.Name == "ritual")
                {
                    ritualMinStage = I(e, "MinStage"); rKin = I(e, "KinPct"); rAspect = I(e, "AspectPct"); rOpposed = I(e, "OpposedPct");
                    for (int i = 0; i < 6; i++) ritualRep[i] = I(e, "Rep" + i);
                }
                else if (e.Name == "society")
                {
                    var s = new QebSociety { Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Kind = e.GetAttribute("Kind"), Aspect = e.GetAttribute("Aspect"),
                        Conversation = e.GetAttribute("Conversation"), Orientation = e.GetAttribute("Orientation"), Territory = e.GetAttribute("Territory"), SectReady = e.GetAttribute("SectReady") == "yes" };
                    Fill(s.Lineages, e.GetAttribute("Lineages")); Fill(s.Ritual, e.GetAttribute("Ritual"));
                    all.Add(s); byId[s.Id] = s;
                    foreach (var l in s.Lineages) byLineage[l] = s;
                }
            }
            if (all.Count == 0) throw new InvalidOperationException("Empty qebSocieties data.");
            loaded = true;
        }

        public static IList<QebSociety> All { get { Load(); return all; } }
        public static QebSociety Get(string id) { Load(); QebSociety s; return id != null && byId.TryGetValue(id, out s) ? s : null; }
        public static QebSociety OfLineage(string lineage) { Load(); QebSociety s; return lineage != null && byLineage.TryGetValue(lineage, out s) ? s : null; }
        static int Stage(int n) { return n < 0 ? 0 : n > 5 ? 5 : n; }

        public static bool Enabled()
        {
            try { return string.Equals(Options.GetOption(OptionId, "Yes"), "Yes", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return true; }
        }

        // ------------------------------------------------------------------ discovery
        static HashSet<string> Known()
        {
            var g = The.Game; if (g == null) return known;
            if (!ReferenceEquals(knownFor, g)) { knownFor = g; known = new HashSet<string>(); Fill(known, g.GetStringGameState(KnownKey, "")); }
            return known;
        }
        public static bool IsKnown(string id) { return id != null && Known().Contains(id); }

        /// <summary>Marks a society as discovered (once) and makes its faction visible in the reputation screen.</summary>
        public static bool Discover(string id, string how)
        {
            try
            {
                if (!Enabled() || The.Game == null) return false;
                var s = Get(id); if (s == null) return false;
                var k = Known(); if (!k.Add(id)) return false;
                The.Game.SetStringGameState(KnownKey, string.Join(",", k));
                Discoveries++; LastDiscovery = id + ":" + how;
                Sync();
                XRL.Messages.MessageQueue.AddPlayerMessage("You have learned of " + s.Name + ". Their standing is now listed in your reputation.");
                return true;
            }
            catch (Exception ex) { MetricsManager.LogError("QebSocieties.Discover: " + ex); return false; }
        }

        /// <summary>Idempotent: faction visibility follows (option on AND discovered). Also the minimal migration for older saves.</summary>
        public static void Sync()
        {
            try
            {
                if (The.Game == null) return;
                Load(); bool on = Enabled(); var k = Known(); var rep = The.Game.PlayerReputation;
                foreach (var s in all)
                {
                    var f = Factions.GetIfExists(s.Id); if (f == null) continue;
                    bool want = on && k.Contains(s.Id);
                    if (f.Visible != want) f.Visible = want;
                    if (rep != null && !rep.Any(s.Id)) rep.Set(f, f.InitialPlayerReputation);   // factions of older saves that never had a stored value (same rule as QebWildWorld)
                }
            }
            catch (Exception ex) { MetricsManager.LogError("QebSocieties.Sync: " + ex); }
        }

        [CallAfterGameLoaded] public static void OnGameLoaded() { knownFor = null; Sync(); }
        [OptionFlagUpdate] public static void OnOptionsChanged() { if (The.Game != null) Sync(); }

        // ------------------------------------------------------------------ per-creature glue (called from QebWildForm)
        static QebSociety SocietyOf(GameObject o) { var f = o.GetPart<QebWildForm>(); return f == null ? null : OfLineage(f.Lineage); }

        /// <summary>Called when a wild creature is created: every member speaks with its society's conversation; sentient members also carry the water-ritual machinery.</summary>
        public static void Prepare(GameObject o)
        {
            try
            {
                if (!Enabled()) return;
                var f = o.GetPart<QebWildForm>(); var s = f == null ? null : OfLineage(f.Lineage);
                if (s == null) return;
                var cs = o.GetPart<ConversationScript>();
                if (cs == null) o.AddPart(new ConversationScript { ConversationID = s.Conversation }); else cs.ConversationID = s.Conversation;
                if (s.Ritual.Contains(f.Lineage) && f.Stage >= ritualMinStage) AttachRitual(o, s, f.Stage);
            }
            catch (Exception ex) { MetricsManager.LogError("QebSocieties.Prepare: " + ex); }
        }

        static void AttachRitual(GameObject o, QebSociety s, int stage)
        {
            var g = o.GetPart<GivesRep>();
            if (g == null) { g = new GivesRep(); o.AddPart(g); }
            g.repValue = ritualRep[Stage(stage)];
            g.relatedFactions.Clear();
            // Deliberate relations only (WildFactions.xml feelings of OTHER societies about this one): friends lose, enemies gain when this creature is slain, mirrored in the ritual.
            foreach (var other in all)
            {
                if (other.Id == s.Id) continue;
                var of = Factions.GetIfExists(other.Id); int v;
                if (of == null || !of.FactionFeeling.TryGetValue(s.Id, out v)) continue;
                string status = v >= 25 ? "friend" : v <= -100 ? "hate" : v <= -25 ? "dislike" : null;
                if (status != null) g.relatedFactions.Add(new FriendorFoe(other.Id, status, null));
            }
            o.SetIntProperty(RitualKey, 1); RitualAttached++;
        }

        /// <summary>Per turn of a wild creature (cheap): discovery by sighting, and the option's effect on the ritual offer.</summary>
        public static void Notice(GameObject o)
        {
            try
            {
                bool on = Enabled();
                bool has = o.HasProperty(RitualKey);
                if (has && !on) o.RemoveIntProperty(RitualKey);                         // option off: the ritual choice disappears
                else if (!has && on && o.GetPart<GivesRep>() != null) { var f = o.GetPart<QebWildForm>(); var s = f == null ? null : OfLineage(f.Lineage); if (s != null && s.Ritual.Contains(f.Lineage)) o.SetIntProperty(RitualKey, 1); }
                if (!on) return;
                var soc = SocietyOf(o); if (soc == null || IsKnown(soc.Id)) return;
                if (o.IsVisible()) Discover(soc.Id, "sighting");
            }
            catch (Exception ex) { MetricsManager.LogError("QebSocieties.Notice: " + ex); }
        }

        /// <summary>The player looks at a member: discovery, and one line naming its society (sleeping creatures never take a turn, so they are found this way).</summary>
        public static void Looked(GameObject o, GetShortDescriptionEvent e)
        {
            try
            {
                if (!Enabled()) return;
                var soc = SocietyOf(o); if (soc == null) return;
                if (!IsKnown(soc.Id)) Discover(soc.Id, "look");
                if (e != null && e.Postfix != null && IsKnown(soc.Id)) e.Postfix.Append("\n{{c|Society:}} " + soc.Name + ".");
            }
            catch (Exception ex) { MetricsManager.LogError("QebSocieties.Looked: " + ex); }
        }

        // ------------------------------------------------------------------ reputation on a kill (non-sentient members; sentient ones use the native GivesRep)
        static string Aspect(GameObject o) { var f = o.GetPart<QebWildForm>(); return f == null ? "Primary" : f.Alignment; }

        static void Award(string faction, int amount, string because, ref int budgetLeft)
        {
            if (amount == 0) return;
            if (amount > 0) { if (budgetLeft <= 0) return; if (amount > budgetLeft) amount = budgetLeft; }
            var f = Factions.GetIfExists(faction); if (f == null) return;
            The.Game.PlayerReputation.Modify(faction, amount, "QebSociety", because, null, !f.Visible, false);
            LastAward = faction + ":" + amount;
        }

        public static void Killed(GameObject o, IEvent ev, GameObject killer)
        {
            try
            {
                if (!Enabled() || The.Game == null || killer == null || !killer.IsPlayerControlled() || o == null) return;
                var s = SocietyOf(o); if (s == null) return;
                if (o.GetIntProperty(DoneKey) > 0) return;
                if (o.GetPart<GivesRep>() != null) { o.SetIntProperty(DoneKey, 1); Discover(s.Id, "kill"); return; }   // the native legendary kill handles its own reputation
                if (o.IsTemporary || o.IsPlayerControlled() || o.GetStringProperty(QebHunting.SrcKey) != o.ID) return;          // clones, summons, dominated creatures never count
                o.SetIntProperty(DoneKey, 1);                                          // first: a failure below can never produce a second award
                var f = o.GetPart<QebWildForm>(); int u = unit[Stage(f.Stage)];
                bool hostile = false; try { hostile = o.IsHostileTowards(killer); } catch (Exception) { }
                Discover(s.Id, "kill");
                int none = 0;
                Award(s.Id, -(hostile ? u * hostilePct / 100 : u), "because you slew one of theirs", ref none);
                var own = Factions.GetIfExists(s.Id);
                string aspect = Aspect(o);
                foreach (var other in all)
                {
                    if (other.Id == s.Id) continue;
                    var of = Factions.GetIfExists(other.Id); int v;
                    int delta = 0;
                    if (of != null && of.FactionFeeling.TryGetValue(s.Id, out v))
                    {
                        if (v <= -100) delta = u * hatePct / 100; else if (v <= -25) delta = u * foePct / 100; else if (v >= 25) delta = -(u * kinPct / 100);
                    }
                    // Holy / Demonic ascension forms matter to the two hosts whichever lineage they come from.
                    if (aspect == "Holy" && other.Aspect == "holy") delta -= u * aspectPct / 100;
                    else if (aspect == "Holy" && other.Aspect == "demonic") delta += u * aspectPct / 100;
                    else if (aspect == "Demonic" && other.Aspect == "demonic") delta -= u * aspectPct / 100;
                    else if (aspect == "Demonic" && other.Aspect == "holy") delta += u * aspectPct / 100;
                    if (delta == 0) continue;
                    int left = gainCap - The.Game.GetIntGameState(GainKey + other.Id, 0);
                    if (delta > 0)
                    {
                        int give = Math.Min(delta, Math.Max(0, left));
                        if (give <= 0) continue;
                        The.Game.SetIntGameState(GainKey + other.Id, gainCap - left + give);
                        delta = give;
                    }
                    int unlimited = int.MaxValue / 2;
                    Award(other.Id, delta, delta > 0 ? "because you slew an enemy of theirs" : "because you slew a friend of theirs", ref unlimited);
                }
                KillAwards++;
            }
            catch (Exception ex) { MetricsManager.LogError("QebSocieties.Killed: " + ex); }
        }

        // ------------------------------------------------------------------ derived stance (never stored)
        /// <summary>kin | aspect | opposed | neutral | none. Derived from the player's current form on every call.</summary>
        public static string Stance(GameObject player, QebSociety s)
        {
            try
            {
                if (player == null || s == null) return "none";
                var ev = player.GetPart<QebEvolutionPart>(); if (ev == null) return "none";
                string lineage = null; var parts = (ev.Starter ?? "").Split('.'); if (parts.Length > 2) lineage = parts[2];
                string align = ev.CurrentAlignment ?? "";
                if (lineage != null && s.Lineages.Contains(lineage)) return "kin";
                if ((align == "Holy" && s.Aspect == "holy") || (align == "Demonic" && s.Aspect == "demonic")) return "aspect";
                if ((align == "Holy" && s.Aspect == "demonic") || (align == "Demonic" && s.Aspect == "holy")) return "opposed";
                return "neutral";
            }
            catch (Exception) { return "none"; }
        }

        public static string StanceToward(GameObject player, GameObject speaker) { return Stance(player, speaker == null ? null : SocietyOf(speaker)); }

        /// <summary>GetWaterRitualReputationAmountEvent (dispatched to the player): kin and like-minded cultivators earn more, opposed ones less.</summary>
        public static void AdjustRitual(GameObject player, GetWaterRitualReputationAmountEvent e)
        {
            try
            {
                if (!Enabled() || e.SpeakingWith == null) return;
                string st = StanceToward(player, e.SpeakingWith);
                int pct = st == "kin" ? rKin : st == "aspect" ? rAspect : st == "opposed" ? rOpposed : 0;
                if (pct == 0 || e.Amount == 0) return;
                e.Amount += e.Amount * pct / 100; AdjustedRituals++;
            }
            catch (Exception ex) { MetricsManager.LogError("QebSocieties.AdjustRitual: " + ex); }
        }
    }

    [HasConversationDelegate]
    public static class QebSocietyDelegates
    {
        /// <summary>IfQebStance="kin|aspect|opposed|neutral": the player's derived stance toward the speaker's society.</summary>
        [ConversationDelegate]
        public static bool IfQebStance(DelegateContext Context)
        {
            try { return string.Equals(QebSocieties.StanceToward(The.Player, The.Speaker), Context.Value, StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }
    }
}

namespace XRL.World.Parts
{
    public partial class QebEvolutionPart
    {
        public override bool HandleEvent(GetWaterRitualReputationAmountEvent E)
        {
            if (ParentObject != null && ParentObject.IsPlayer()) QudEvolutionBenchmark.QebSocieties.AdjustRitual(ParentObject, E);
            return base.HandleEvent(E);
        }
    }
}
#else
namespace QudEvolutionBenchmark
{
    // 2.0.211 (VERSION_1_0): Cultivation Societies are not built on the default branch (its conversation delegate and reputation hooks were only
    // verified on 2.0.213.22), so wild creatures and factions behave as in 0.6.3.1.
    public static class QebSocieties
    {
        public const string OptionId = "OptionQebCultivationSocieties";
        public static bool Enabled() { return false; }
        public static void Prepare(XRL.World.GameObject o) { }
        public static void Notice(XRL.World.GameObject o) { }
        public static void Looked(XRL.World.GameObject o, XRL.World.GetShortDescriptionEvent e) { }
        public static void Killed(XRL.World.GameObject o, XRL.World.IEvent ev, XRL.World.GameObject killer) { }
    }
}
#endif
