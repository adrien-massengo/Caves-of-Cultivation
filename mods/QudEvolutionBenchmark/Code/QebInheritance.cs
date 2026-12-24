// v0.9.6 Ancient Inheritances - hidden realms that no sect keeps: table, places in the world, entry, return, discovery.
// Design: docs/v096_ancient_inheritances/INHERITANCE_DESIGN.md. The four realms of the sects (QebSects) are another system and are not touched here.
// Native facts (decompile of 2.0.213.26): the depth of a zone sets its tier only; the zone property SkipTerrainBuilders leaves the builders we registered as the only ones;
// GameObject.ZoneTeleport moves only the one it is called on and falls back to a random reachable cell when the wanted one refuses.
// Everything stored is a native game state "QebInh.<what>.<id>"; absent = not yet.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using Qud.API;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

#if !VERSION_1_0
namespace QudEvolutionBenchmark
{
    public sealed class QebInhDef
    {
        public string Id, Name, Kind, Land, Keeper, KeeperName, KeeperText, KeeperTile, KeeperColors, Relic, Teaching;
        public int Realm, Seals, ArrivalX, ArrivalY, ExitX, ExitY;
        public string[] Guardians, Leads;      // Leads: the inheritances whose rubbings the keeper carries
        public List<string> Rows = new List<string>();
        public string Short { get { return char.ToLowerInvariant(Name[0]) + Name.Substring(1); } }
    }

    [HasModSensitiveStaticCache]
    [HasOptionFlagUpdate]
    [HasCallAfterGameLoaded]
    public static class QebInh
    {
        public const string OptionId = "OptionQebInheritances", GateBuilder = "QebInhGateBuilder", RealmBuilder = "QebInhRealmBuilder", SealTag = "QebInhSeal", Faction = "QebInheritance",
            KPlace = "QebInh.place.", KKnown = "QebInh.known.", KOpened = "QebInh.opened.", KDone = "QebInh.done.", KBack = "QebInh.back.";
        public const int GateX = 40, GateY = 12;
        public static int Spacing = 5, Depth = 40, SafeRadius = 8;
        static List<QebInhDef> all; static Dictionary<string, QebInhDef> byId;
        // test-only diagnostics, never saved
        public static int GatesBuilt, RealmsBuilt, Entries, Exits; public static long LastGateMs, LastRealmMs; public static string LastBuild = "";

        static XRLGame G { get { return The.Game; } }
        public static bool Enabled() { return string.Equals(Options.GetOption(OptionId, "Yes"), "Yes", StringComparison.OrdinalIgnoreCase); }

        // ------------------------------------------------------------------ table
        [ModSensitiveCacheInit]
        public static void Reset() { all = null; byId = null; }
        public static List<QebInhDef> All { get { if (all == null) Load(); return all; } }
        public static QebInhDef Get(string id) { var l = All; QebInhDef d; return id != null && byId.TryGetValue(id, out d) ? d : null; }

        static void Load()
        {
            lock (QebXml.Gate)
            {
                if (all != null) return;
                var root = QebXml.Load("qebInheritances", "1").DocumentElement; var l = new List<QebInhDef>(); var m = new Dictionary<string, QebInhDef>(StringComparer.Ordinal);
                QebXml.Check(root, "inheritance", "Id", "Name", "Realm", "Guardians", "Keeper", "Relic");
                foreach (XmlNode n in root.ChildNodes)
                {
                    var e = n as XmlElement; if (e == null) continue;
                    if (e.Name == "rules") { Spacing = QebXml.Int(e, "Spacing", Spacing); Depth = QebXml.Int(e, "Depth", Depth); SafeRadius = QebXml.Int(e, "SafeRadius", SafeRadius); continue; }
                    if (e.Name != "inheritance") continue;
                    var d = new QebInhDef { Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Kind = e.GetAttribute("Kind"), Land = e.GetAttribute("Land"), Keeper = e.GetAttribute("Keeper"), KeeperName = e.GetAttribute("KeeperName"),
                        KeeperText = e.GetAttribute("KeeperText"), KeeperTile = e.GetAttribute("KeeperTile"), KeeperColors = e.GetAttribute("KeeperColors"), Relic = e.GetAttribute("Relic"), Teaching = e.GetAttribute("Teaching"), Realm = QebXml.Int(e, "Realm", 1), Seals = QebXml.Int(e, "Seals", 0),
                        ArrivalX = QebXml.Int(e, "ArrivalX", 0), ArrivalY = QebXml.Int(e, "ArrivalY", 0), ExitX = QebXml.Int(e, "ExitX", 0), ExitY = QebXml.Int(e, "ExitY", 0), Guardians = e.GetAttribute("Guardians").Split(','), Leads = e.GetAttribute("Leads").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries) };
                    foreach (XmlElement r in e.GetElementsByTagName("row")) d.Rows.Add(r.InnerText);
                    if (d.Rows.Count != 25 || d.Rows.Any(r => r.Length != 80)) throw new InvalidOperationException("Inheritances.xml: the map of " + d.Id + " is not 80x25");
                    l.Add(d); m[d.Id] = d;
                }
                byId = m; all = l;
            }
        }

        // ------------------------------------------------------------------ places
        public static bool Place(string id, out int px, out int py)
        {
            px = py = -1; var s = G == null ? "" : G.GetStringGameState(KPlace + id, ""); var p = s.Split('.');
            return p.Length == 2 && int.TryParse(p[0], out px) && int.TryParse(p[1], out py);
        }
        public static string GateZone(string id) { int x, y; return Place(id, out x, out y) ? Surface(x, y) : null; }
        public static string RealmZone(string id) { int x, y; return Place(id, out x, out y) ? Below(x, y) : null; }
        static string Surface(int x, int y) { return QebSects.World + "." + x + "." + y + ".1.1.10"; }
        static string Below(int x, int y) { return QebSects.World + "." + x + "." + y + ".1.1." + Depth; }

        /// <summary>Chooses once per game, from the world seed, an untouched parasang for each inheritance that has none, and registers its two builders. The seats of the sects go first.
        /// Land is a wish of the place, never a reason for it not to exist: the rules are relaxed step by step.</summary>
        public static int EnsurePlaces()
        {
            int placed = 0;
            try
            {
                if (G == null || !Enabled()) return 0;
                QebSects.Load(); if (QebSects.Enabled()) QebSects.EnsureSeats();      // the names of the lands stand in its table, whether sects are on or off
                Zone map = null; List<int[]> taken = null;
                foreach (var d in All)
                {
                    int x, y; if (Place(d.Id, out x, out y)) { Register(d, x, y); continue; }
                    if (map == null)
                    {
                        map = The.ZoneManager.GetZone(QebSects.World); if (map == null) return placed; taken = new List<int[]>();
                        foreach (var s in QebSects.All) if (QebSects.SeatParasang(s.Id, out x, out y)) taken.Add(new[] { x, y });
                        foreach (var o in All) if (Place(o.Id, out x, out y)) taken.Add(new[] { x, y });
                    }
                    int tier; if (!Choose(map, d, taken, out x, out y, out tier)) { MetricsManager.LogError("QebInh.EnsurePlaces: no free parasang for " + d.Id); continue; }
                    if (tier > 0) MetricsManager.LogInfo("QebInh.EnsurePlaces: " + d.Id + " placed with relaxed rules (tier " + tier + ")");
                    G.SetStringGameState(KPlace + d.Id, x + "." + y); taken.Add(new[] { x, y }); placed++; Register(d, x, y);
                }
            }
            catch (Exception ex) { MetricsManager.LogError("QebInh.EnsurePlaces: " + ex); }
            return placed;
        }

        static bool Choose(Zone map, QebInhDef d, List<int[]> taken, out int bx, out int by, out int tier)
        {
            bx = by = -1;
            for (tier = 0; tier < 7; tier++)      // first the open ground around it goes, then some of the distance, then the land, the rest of the distance last
            {
                int space = tier == 6 ? 1 : tier == 3 ? 2 : tier == 2 || tier == 5 ? Math.Max(2, Spacing - 2) : Spacing, best = int.MaxValue;
                for (int px = 3; px < map.Width - 3; px++)
                    for (int py = 3; py < map.Height - 3; py++)
                    {
                        var c = map.GetCell(px, py); var land = QebSects.TerrainGroupOf(c);
                        if (land == null || !QebSects.PlainCell(c) || tier < 4 && d.Land != "any" && land != d.Land) continue;
                        if (taken.Any(t => Math.Max(Math.Abs(t[0] - px), Math.Abs(t[1] - py)) < space)) continue;
                        if (tier == 0 && !Around(map, px, py)) continue;
                        int score = G.GetWorldSeed("QebInh." + d.Id + "." + px + "." + py) & 0x7fffffff; if (score >= best || !Free(px, py)) continue;
                        best = score; bx = px; by = py;
                    }
                if (bx >= 0) return true;
            }
            return false;
        }
        internal static bool Around(Zone map, int px, int py) { for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (!QebSects.PlainCell(map.GetCell(px + dx, py + dy))) return false; return true; }
        /// <summary>As QebSects.ZoneFree, but the game gives every zone of the canyons and hills its own canyon builders (JoppaWorldBuilder): those shape the land and put nothing there. Asked to be without any builder,
        /// no canyon and no hill of a real world was ever free (seen in the game: five realms off their land).</summary>
        static bool Wild(string zoneId)
        {
            var zm = The.ZoneManager; if (zm.IsZoneBuilt(zoneId) || zm.CachedZonesContains(zoneId) || QebWildWorld.BlockedZone(zoneId)) return false;
            ZoneBuilderCollection l; if (!zm.ZoneBuilders.TryGetValue(zoneId, out l) || l == null) return true;
            foreach (ZoneBuilderBlueprint z in l) if (z == null || z.Class == null || !z.Class.StartsWith("Canyon", StringComparison.Ordinal)) return false;
            return true;
        }
        /// <summary>All nine zones of the parasang on the surface.</summary>
        internal static bool OpenGround(int px, int py)
        {
            for (int zx = 0; zx < 3; zx++) for (int zy = 0; zy < 3; zy++) if (!Wild(QebSects.World + "." + px + "." + py + "." + zx + "." + zy + ".10")) return false;
            return true;
        }
        static bool Free(int px, int py) { return OpenGround(px, py) && QebSects.ZoneFree(Below(px, py)); }

        internal const int AfterTerrain = 6010;      // ZoneManager.AddZonePostBuilderAfterTerrain, which takes no parameters: at 5000 the jungle is planted after us, over the clearing and the gate (seen in the game)
        static void Register(QebInhDef d, int px, int py)
        {
            var zm = The.ZoneManager; string a = Surface(px, py), b = Below(px, py);
            if (!zm.IsZoneBuilt(a) && !zm.CachedZonesContains(a)) { if (zm.CountBuildersFor(a, x => x.Class == GateBuilder) == 0) zm.AddZoneBuilder(a, AfterTerrain, GateBuilder, "Inheritance", d.Id); zm.SetZoneProperty(a, "NoBiomes", "Yes"); }
            if (zm.IsZoneBuilt(b) || zm.CachedZonesContains(b)) return;
            if (zm.CountBuildersFor(b, x => x.Class == RealmBuilder) == 0) zm.AddZoneBuilder(b, 3000, RealmBuilder, "Inheritance", d.Id);
            zm.SetZoneProperty(b, "SkipTerrainBuilders", "Yes"); zm.SetZoneProperty(b, "NoBiomes", "Yes");      // slime, tar, rust and fungi are laid over a zone after its builders
        }

        [CallAfterGameLoaded]
        public static void OnGameLoaded() { EnsurePlaces(); }
        [OptionFlagUpdate]
        public static void OnOptionsChanged() { if (G != null) EnsurePlaces(); }

        // ------------------------------------------------------------------ discovery
        public static bool Known(string id) { return G != null && G.GetIntGameState(KKnown + id, 0) > 0; }
        public static bool Learn(string id, bool say)
        {
            var d = Get(id); string zone = d == null ? null : GateZone(id); if (zone == null || Known(id)) return false;
            G.SetIntGameState(KKnown + id, 1);
            JournalAPI.AddMapNote(zone, "The way to " + d.Short + " (" + d.Kind + "). It asks for " + Asked(d) + ".", "Ruins", new[] { "inheritance" }, "qebinh." + id, true, false, -1L, true);
            if (say) QebCv.Say("{{C|You have found the way to " + d.Short + ".}} (Journal updated.)");
            return true;
        }

        // ------------------------------------------------------------------ entry
        /// <summary>A Human Cultivator is measured by realm, anybody else by the level at which a cultivator may enter that realm.</summary>
        public static bool ByRealm(GameObject o) { return QebCv.IsCultivator(o) && QebCv.Enabled(); }
        public static string Asked(QebInhDef d) { return "the " + QebCvMath.RealmNames[d.Realm] + " realm, or level " + QebCv.R.LevelReq[d.Realm] + " from those who do not cultivate" + (d.Realm <= MonsterStages ? ", or evolution stage " + d.Realm + " from a Monster" : ""); }
        const int MonsterStages = 5;
        /// <summary>v0.9.7: a Monster is let in by its evolution stage or by its level, whichever is enough: each evolution sets the level back to 1, so the level alone shut out the evolved ones.</summary>
        static bool Known(GameObject who, QebInhDef d) { return ByRealm(who) ? QebCv.MajorOf(who) >= d.Realm : who.Level >= QebCv.R.LevelReq[d.Realm] || QebCv.MonsterStage(who) >= d.Realm; }
        public static int SealsOf(GameObject who)
        {
            var kinds = new HashSet<string>(); if (who?.Inventory != null) foreach (var o in who.Inventory.Objects) { var t = o.GetTag(SealTag); if (!string.IsNullOrEmpty(t)) kinds.Add(t); }
            return kinds.Count;
        }
        /// <summary>null = the way is open.</summary>
        public static string Refusal(GameObject who, QebInhDef d)
        {
            if (d == null || who == null) return "The way is shut.";
            if (!Enabled()) return "The way lies still. (Ancient inheritances are turned off in the options.)";
            if (!Known(who, d))
                return ByRealm(who) ? "The way does not know you yet. It asks for the " + QebCvMath.RealmNames[d.Realm] + " realm." : "The way does not know you yet. It asks for level " + QebCv.R.LevelReq[d.Realm] + (who.HasPart<QebEvolutionPart>() && d.Realm <= MonsterStages ? " or evolution stage " + d.Realm : "") + ".";
            int n = d.Seals == 0 ? 0 : SealsOf(who);
            return n < d.Seals ? "The way asks for the seals of " + d.Seals + " keepers. You carry " + n + "." : null;
        }

        static bool In(GameObject who, string zone) { return who.CurrentZone != null && who.CurrentZone.ZoneID == zone; }
        static bool Pass(GameObject who, string zone, int x, int y, string words)
        {
            try { who.ZoneTeleport(zone, x, y, null, null, null, null, words, true); } catch (Exception ex) { MetricsManager.LogError("QebInh.Pass " + zone + ": " + ex); }
            return In(who, zone);      // where the visitor stands decides, not what the call says
        }
        /// <summary>The nearest cell to x, y that the visitor can stand on; cells that the game counts as reachable first.</summary>
        public static Cell Standing(Zone z, int x, int y, GameObject who)
        {
            foreach (bool strict in new[] { true, false })
                for (int r = 0; r < 80; r++)
                    for (int cx = Math.Max(0, x - r); cx <= Math.Min(z.Width - 1, x + r); cx++)
                        for (int cy = Math.Max(0, y - r); cy <= Math.Min(z.Height - 1, y + r); cy++)
                        {
                            if (Math.Max(Math.Abs(cx - x), Math.Abs(cy - y)) != r) continue;
                            var c = z.GetCell(cx, cy); if (c != null && c.IsEmpty() && c.IsPassable(who) && !c.IsSolidFor(who) && !c.HasObject(o => o.HasPart<QebInhGate>()) && (!strict || c.IsReachable())) return c;
                        }
            return null;
        }

        public static bool Enter(GameObject who, QebInhDef d, Cell gate, out string text)
        {
            text = Refusal(who, d); if (text != null) return false;
            string zone = RealmZone(d.Id); var from = gate ?? who.CurrentCell; if (zone == null || from == null) { text = "The way has no end in this world."; return false; }
            var back = Standing(from.ParentZone, from.X, from.Y, who) ?? from; string there = back.ParentZone.ZoneID + "|" + back.X + "|" + back.Y;
            if (!Pass(who, zone, d.ArrivalX, d.ArrivalY, "You step through, and the world turns over.")) { text = "The way would not open."; return false; }
            G.SetStringGameState(KBack + d.Id, there); G.SetIntGameState(KOpened + d.Id, 1); Learn(d.Id, false); Entries++; Measure(who.CurrentZone, who, d); return true;      // stored only now: a passage that happened
        }

        /// <summary>The realm is built once, perhaps for somebody who does not cultivate (cultivation off, a borrowed body). The first cultivator who enters is met by realm; it is never taken back.</summary>
        static void Measure(Zone z, GameObject who, QebInhDef d)
        {
            if (z == null || !ByRealm(who)) return;
            foreach (var o in z.GetObjects(x => x.Brain != null && x != who && x.GetIntProperty(QebCv.RealmProperty, 0) == 0 && x.Brain.Allegiance.ContainsKey(Faction))) o.SetIntProperty(QebCv.RealmProperty, StageOf(d, o.HasPart<QebInhKeeper>()));
        }
        public static int StageOf(QebInhDef d, bool keeper) { return d.Realm * QebCvMath.MinorsPer + (keeper ? QebCvMath.MinorsPer - 1 : 0); }

        /// <summary>The teleport of the game asks the laws of space, and a visitor whose reality is held fast is refused. The way back must open for them too: then the game's own system move, which asks nobody.</summary>
        static bool Walk(GameObject who, string zone, Cell c, string words)
        {
            try { who.SystemLongDistanceMoveTo(c, 0, true); } catch (Exception ex) { MetricsManager.LogError("QebInh.Walk " + zone + ": " + ex); }
            if (!In(who, zone)) return false; if (who.IsPlayer()) Popup.Show(words); return true;
        }

        /// <summary>Asks no realm, no key and no option. The stored point, then the gate's own zone, then Joppa.</summary>
        public static bool Leave(GameObject who, QebInhDef d, out string text)
        {
            text = null; int x, y; var ways = new List<Tuple<string, int, int>>(); var p = d == null ? new string[0] : G.GetStringGameState(KBack + d.Id, "").Split('|');
            if (p.Length == 3 && int.TryParse(p[1], out x) && int.TryParse(p[2], out y)) ways.Add(Tuple.Create(p[0], x, y));
            if (d != null && GateZone(d.Id) != null) ways.Add(Tuple.Create(GateZone(d.Id), GateX, GateY + 1));
            ways.Add(Tuple.Create("JoppaWorld.11.22.1.1.10", 40, 20));
            foreach (var w in ways)
            {
                Cell c = null; try { var z = The.ZoneManager.GetZone(w.Item1); if (z != null) c = Standing(z, w.Item2, w.Item3, who); } catch (Exception ex) { MetricsManager.LogError("QebInh.Leave " + w.Item1 + ": " + ex); }
                const string words = "You step back into the ordinary world."; if (c != null && (Pass(who, w.Item1, c.X, c.Y, words) || Walk(who, w.Item1, c, words))) { Exits++; return true; }
            }
            text = "The way back would not open. Try again."; return false;
        }

        // ------------------------------------------------------------------ the keeper falls
        public static void KeeperFell(string id, GameObject killer)
        {
            try
            {
                var d = Get(id); if (G == null || d == null || G.GetIntGameState(KDone + id, 0) > 0) return;
                G.SetIntGameState(KDone + id, 1); QebCv.Say("{{W|The keeper of " + d.Short + " falls.}}");
                if (killer != null && killer.IsPlayerControlled())
                    JournalAPI.AddAccomplishment("You laid low " + d.KeeperName + ", keeper of " + d.Short + ".", null, null, null, "general", MuralCategory.Generic, MuralWeight.Medium, null, -1L, true);
            }
            catch (Exception ex) { MetricsManager.LogError("QebInh.KeeperFell: " + ex); }
        }
    }

    [PlayerMutator]
    public class QebInhNewGame : IPlayerMutator { public void mutate(GameObject player) { QebInh.EnsurePlaces(); } }
}
#else
// 2.0.211: inert, like the sects (their placement code is not built on the old default branch).
namespace QudEvolutionBenchmark { public static class QebInh { public const string OptionId = "OptionQebInheritances"; public static bool Enabled() { return false; } } }
#endif
