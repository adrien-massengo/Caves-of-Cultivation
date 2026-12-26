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
    public sealed class QebInhMaster { public string Blueprint = "", Name = "", Text = "", Tile = "", Colors = ""; }
    public sealed class QebInhDef
    {
        public string Id, Name, Kind, Land, Keeper, KeeperName, KeeperText, KeeperTile, KeeperColors, Relic, Teaching, Rule = "", Play = "";      // Rule: told at the gate and before entering (v1.2.0)
        public int Realm, Seals, ArrivalX, ArrivalY, ExitX, ExitY;
        public string[] Guardians, Leads, Fruits = new string[0];      // Leads: the inheritances whose rubbings the keeper carries
        public List<QebInhMaster> Masters = new List<QebInhMaster>();      // v1.2.0: empty with one keeper; else all of them, and the first is Keeper
        public List<string> Rows = new List<string>();
        public string Short { get { return char.ToLowerInvariant(Name[0]) + Name.Substring(1); } }
    }

    [HasModSensitiveStaticCache]
    [HasOptionFlagUpdate]
    [HasCallAfterGameLoaded]
    public static class QebInh
    {
        public const string OptionId = "OptionQebInheritances", GateBuilder = "QebInhGateBuilder", RealmBuilder = "QebInhRealmBuilder", SealTag = "QebInhSeal", Faction = "QebInheritance",
            KPlace = "QebInh.place.", KKnown = "QebInh.known.", KOpened = "QebInh.opened.", KDone = "QebInh.done.", KBack = "QebInh.back.", KFruit = "QebInh.fruit.", KFirst = "QebInh.first.", KOpens = "QebInh.opens.", KPeace = "QebInh.peace.", KSkin = "QebInh.skin.", KShades = "QebInh.shades.";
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
                QebXml.Check(root, "inheritance", "Id", "Name", "Realm", "Keeper", "Relic");
                foreach (XmlNode n in root.ChildNodes)
                {
                    var e = n as XmlElement; if (e == null) continue;
                    if (e.Name == "rules") { Spacing = QebXml.Int(e, "Spacing", Spacing); Depth = QebXml.Int(e, "Depth", Depth); SafeRadius = QebXml.Int(e, "SafeRadius", SafeRadius); continue; }
                    if (e.Name != "inheritance") continue;
                    var d = new QebInhDef { Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Kind = e.GetAttribute("Kind"), Land = e.GetAttribute("Land"), Keeper = e.GetAttribute("Keeper"), KeeperName = e.GetAttribute("KeeperName"),
                        KeeperText = e.GetAttribute("KeeperText"), KeeperTile = e.GetAttribute("KeeperTile"), KeeperColors = e.GetAttribute("KeeperColors"), Relic = e.GetAttribute("Relic"), Teaching = e.GetAttribute("Teaching"), Realm = QebXml.Int(e, "Realm", 1), Seals = QebXml.Int(e, "Seals", 0),
                        ArrivalX = QebXml.Int(e, "ArrivalX", 0), ArrivalY = QebXml.Int(e, "ArrivalY", 0), ExitX = QebXml.Int(e, "ExitX", 0), ExitY = QebXml.Int(e, "ExitY", 0), Guardians = e.GetAttribute("Guardians").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), Leads = e.GetAttribute("Leads").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries) };
                    d.Rule = e.GetAttribute("Rule"); d.Play = e.GetAttribute("Play"); if (d.Guardians.Length == 0 && d.Play != "hunter" && d.Play != "shades") throw new InvalidOperationException("Inheritances.xml: " + d.Id + " has no Guardians"); if (e.GetAttribute("Fruits").Length > 0) d.Fruits = e.GetAttribute("Fruits").Split(',');
                    foreach (XmlElement k in e.GetElementsByTagName("master")) d.Masters.Add(new QebInhMaster { Blueprint = k.GetAttribute("Keeper"), Name = k.GetAttribute("KeeperName"), Text = k.GetAttribute("KeeperText"), Tile = k.GetAttribute("KeeperTile"), Colors = k.GetAttribute("KeeperColors") });
                    if (d.Masters.Count > 0) d.Masters.Insert(0, new QebInhMaster { Blueprint = d.Keeper, Name = d.KeeperName, Text = d.KeeperText, Tile = d.KeeperTile, Colors = d.KeeperColors });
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
            foreach (var o in z.GetObjects(x => x.Brain != null && x != who && x.GetIntProperty(QebCv.RealmProperty, 0) == 0 && (x.Brain.Allegiance.ContainsKey(Faction) || x.HasPart<QebInhHost>()))) o.SetIntProperty(QebCv.RealmProperty, StageOf(d, o.HasPart<QebInhKeeper>()));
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

        // ------------------------------------------------------------------ one fruit (v1.2.0): several hang there, one may be taken, the others close for ever
        /// <summary>0 = nothing taken yet, else the number of the tree, counted from 1. A game state and not a field of the trees, so that all of them always agree.</summary>
        public static int FruitTaken(string id) { return G == null ? 0 : G.GetIntGameState(KFruit + id, 0); }
        public static bool TakeFruit(GameObject who, QebInhDef d, int index, out string text)
        {
            text = null;
            if (d == null || index < 0 || index >= d.Fruits.Length) { text = "Nothing hangs here."; return false; }
            if (who == null || !who.IsPlayer()) { text = "The branch does not bend for anybody but the visitor."; return false; }
            if (FruitTaken(d.Id) > 0) { text = "The branch is bare. One fruit was taken, and the others are gone for ever."; return false; }
            var o = GameObject.Create(d.Fruits[index]); if (o == null) { text = "Nothing hangs here."; return false; }
            G.SetIntGameState(KFruit + d.Id, index + 1); string name = o.an();
            if (!who.ReceiveObject(o) && o.InInventory != who) who.CurrentCell.AddObject(o);      // too full to carry it: it lies at the visitor's feet
            text = "You pick " + name + ". On the other branches the light goes out."; return true;
        }

        // ------------------------------------------------------------------ the hunter (v1.2.0): it travels under the sand, and each coffer that is opened for the first time brings it nearer
        /// <summary>How many steps of walking the hunter is away after the n-th of so many coffers: from HuntFar down to HuntNear, and there for the last ones.</summary>
        public const int HuntFar = 36, HuntNear = 3;
        public static int HuntSteps(int opened, int coffers) { int last = Math.Max(1, coffers - 1); return Math.Max(HuntNear, HuntFar - (HuntFar - HuntNear) * Math.Min(opened, last) / last); }
        /// <summary>Steps of walking from a cell to every other one of its zone; walls, pillars and landmarks stand in the way. -1 = cannot be reached.</summary>
        public static int[,] Steps(QebInhDef d, int x0, int y0, bool broken = false)
        {
            var s = new int[80, 25]; for (int x = 0; x < 80; x++) for (int y = 0; y < 25; y++) s[x, y] = -1;
            var q = new Queue<int>(); s[x0, y0] = 0; q.Enqueue(y0 * 80 + x0);
            while (q.Count > 0)
            {
                int c = q.Dequeue(), x = c % 80, y = c / 80;
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) { int u = x + dx, v = y + dy; if (u < 0 || v < 0 || u > 79 || v > 24 || s[u, v] >= 0 || "#pmfwsh".IndexOf(d.Rows[v][u]) >= 0) { if (!(broken && u >= 0 && v >= 0 && u < 80 && v < 25 && s[u, v] < 0 && d.Rows[v][u] == 'w' && x == x0 && y == y0)) continue; } s[u, v] = s[x, y] + 1; q.Enqueue(v * 80 + u); }
            }
            return s;
        }
        public static bool NearTheWay(QebInhDef d, int x, int y) { return Math.Max(Math.Abs(x - d.ArrivalX), Math.Abs(y - d.ArrivalY)) <= SafeRadius || Math.Max(Math.Abs(x - d.ExitX), Math.Abs(y - d.ExitY)) <= SafeRadius; }
        /// <summary>A coffer was opened for the first time. True when the hunter came nearer.</summary>
        public static bool Heard(string id, GameObject coffer)
        {
            try
            {
                var d = Get(id); var at = coffer == null ? null : coffer.CurrentCell; if (G == null || d == null || at == null) return false;
                int n = G.GetIntGameState(KOpens + id, 0) + 1; G.SetIntGameState(KOpens + id, n); var z = at.ParentZone;
                var o = z.GetObjects(x => x.HasPart<QebInhHunter>()).FirstOrDefault(); if (o == null || o.hitpoints <= 0 || o.CurrentCell == null || o.IsPlayerControlled() || o.IsPlayerLed()) return false;
                int all = d.Rows.Sum(r => r.Count(c => c == 'c')), want = HuntSteps(n, all); var s = Steps(d, at.X, at.Y); int has = s[o.CurrentCell.X, o.CurrentCell.Y]; if (has >= 0 && has <= want) return false;
                Cell best = null; int off = int.MaxValue, same = 0;
                for (int x = 0; x < 80; x++) for (int y = 0; y < 25; y++)
                {
                    int k = s[x, y]; if (k < HuntNear || has >= 0 && k >= has || NearTheWay(d, x, y)) continue; int miss = Math.Abs(k - want); if (miss > off) continue;
                    var c = z.GetCell(x, y); if (!c.IsEmpty() || !c.IsPassable(o)) continue;
                    if (miss < off) { best = c; off = miss; same = 1; } else if (XRL.Rules.Stat.Random(1, ++same) == 1) best = c;      // any of the equally good ones, each as likely
                }
                if (best == null || !o.DirectMoveTo(best, 0, true, true)) return false;
                bool here = want <= HuntNear; QebCv.Say(here ? "{{R|The sand beside you opens.}}" : "{{Y|Something moves under the sand. It is nearer than before.}}");
                if (here && The.Player != null && The.Player.CurrentZone == z) Call(o, The.Player, "for its goods"); return true;
            }
            catch (Exception ex) { MetricsManager.LogError("QebInh.Heard: " + ex); return false; }
        }

        // ------------------------------------------------------------------ the sleepers (v1.2.0): the game's own sleep without an end, which the game saves
        public const int CofferWakes = 10, DeathWakes = 5;
        /// <summary>Wakes those who sleep within so many steps of walking. Returns how many.</summary>
        public static int WakeNear(string id, Cell at, int steps)
        {
            var d = Get(id); if (d == null || at == null) return 0; int n = 0; var s = Steps(d, at.X, at.Y);
            foreach (var o in at.ParentZone.GetObjects(x => x.HasPart<QebInhSleeper>() && x.hitpoints > 0)) { int k = o.CurrentCell == null ? -1 : s[o.CurrentCell.X, o.CurrentCell.Y]; if (k < 0 || k > steps || !o.HasEffect<XRL.World.Effects.Asleep>()) continue; o.RemoveEffect<XRL.World.Effects.Asleep>(); if (o.Brain != null) o.Brain.Wake(); n++; if (The.Player != null && The.Player.CurrentZone == at.ParentZone && o.IsHostileTowards(The.Player)) Call(o, The.Player, "because something creaked"); }
            return n;
        }

        // ------------------------------------------------------------------ the guests (v1.2.0)
        /// <summary>0 = peace, 1 = the visitor was warned, 2 = the peace is over, for good.</summary>
        public static int Peace(string id) { return G == null ? 0 : G.GetIntGameState(KPeace + id, 0); }
        public static void Warn(string id) { if (Peace(id) != 0) return; G.SetIntGameState(KPeace + id, 1); var d = Get(id); if (The.Player != null && The.Player.IsPlayer()) Popup.Show("The talk around you stops.\n\n\"A guest's hand slips once,\" somebody says very politely. \"{{R|It does not slip twice.}}\""); }
        public static void EndPeace(string id, Zone z)
        {
            if (G == null || Peace(id) == 2) return; G.SetIntGameState(KPeace + id, 2); QebCv.Say("{{R|The peace of " + Get(id).Short + " is over.}}"); if (z != null) Rise(z);
        }
        /// <summary>After the end of the peace every guest of the zone is an enemy, like the inhabitants of any other realm.</summary>
        public static void Rise(Zone z) { foreach (var o in z.GetObjects(x => x.HasPart<QebInhHost>() && x.Brain != null && !x.IsPlayerControlled() && !x.IsPlayerLed())) o.GetPart<QebInhHost>().Rise(); }

        /// <summary>Sends an inhabitant after somebody. The game lets half of all placed creatures hibernate until they are first seen, and such a one follows no goal: so it is woken first.</summary>
        public static void Call(GameObject o, GameObject who, string why) { if (o == null || o.Brain == null || who == null) return; o.Brain.Wake(); o.Brain.WantToKill(who, why); }

        // ------------------------------------------------------------------ the marked walls (v1.2.0): a short way that has its price
        public const int HeatPercent = 15, HeatCalls = 3;
        public static bool Break(GameObject wall, GameObject who, string id)
        {
            var at = wall == null ? null : wall.CurrentCell; var d = Get(id); if (at == null || who == null || d == null) return false; var z = at.ParentZone; wall.Obliterate(null, true);
            Put(at, "QEB_Inh_Floor_" + id); var s = Steps(d, at.X, at.Y, true); QebCv.Say("{{R|The wall gives way, and the heat behind it comes out.}}");
            foreach (var o in z.GetObjects(x => x.Brain != null && x.hitpoints > 0 && Array.IndexOf(d.Guardians, x.Blueprint) >= 0 && !x.IsPlayerLed() && !x.IsPlayerControlled() && x.CurrentCell != null && s[x.CurrentCell.X, x.CurrentCell.Y] >= 0).OrderBy(x => s[x.CurrentCell.X, x.CurrentCell.Y]).Take(HeatCalls).ToList()) Call(o, who, "because the heat is out");
            int burn = Math.Min(Math.Max(1, who.baseHitpoints * HeatPercent / 100), who.hitpoints - 1); if (burn > 0) who.TakeDamage(burn, "from the heat of the kiln!", "Heat Environmental", null, null, null, null, null, null, null, false, true);
            return true;
        }
        static void Put(Cell c, string bp) { if (c.GetObjectCountWithPart("Physics") == 0 || !c.Objects.Any(o => o.Blueprint == bp)) c.AddObject(bp); }

        // ------------------------------------------------------------------ the shed skin (v1.2.0)
        /// <summary>0 = it lies there whole, 1 = burnt, 2 = the keeper has slipped into it.</summary>
        public static int Skin(string id) { return G == null ? 1 : G.GetIntGameState(KSkin + id, 0); }
        public const int RisesWith = 40, RisesFar = 20, RisesFaster = 25;
        /// <summary>The first fall of the keeper. True = it is not dead: small, quick and somewhere else.</summary>
        public static bool Rises(GameObject o, string id)
        {
            var d = Get(id); var at = o == null ? null : o.CurrentCell; if (G == null || d == null || at == null || Skin(id) != 0 || o.IsPlayerLed() || o.IsPlayerControlled() || o.IsTemporary) return false;
            var z = at.ParentZone; if (z.ZoneID != RealmZone(id) || !z.GetObjects(x => x.HasPart<QebInhSkin>()).Any()) return false;
            var s = Steps(d, at.X, at.Y); var far = new List<Cell>();
            for (int need = RisesFar; need > 0 && far.Count == 0; need -= 5) for (int x = 0; x < 80; x++) for (int y = 0; y < 25; y++) if (s[x, y] >= need && !NearTheWay(d, x, y)) { var c = z.GetCell(x, y); if (c.IsEmpty() && c.IsPassable(o)) far.Add(c); }
            if (far.Count == 0) return false;
            G.SetIntGameState(KSkin + id, 2); foreach (var x in z.GetObjects(q => q.HasPart<QebInhSkin>())) x.GetPart<QebInhSkin>().Show();
            var hp = o.GetStat("Hitpoints"); hp.BaseValue = Math.Max(1, QebVital.BareMax(hp) * RisesWith / 100) + (hp.BaseValue - QebVital.BareMax(hp)); hp.Penalty = 0; var speed = o.GetStat("Speed"); if (speed != null) speed.BaseValue += RisesFaster;
            if (o.Effects != null) foreach (var e in o.Effects.Where(e => e.IsOfType(XRL.World.EffectType.Negative)).ToList()) o.RemoveEffect(e);
            if (o.Brain != null) { o.Brain.Goals.Clear(); o.Brain.Target = null; }
            o.Render.Tile = "QEB/Inheritance/" + id + "_young.png"; o.DirectMoveTo(far[XRL.Rules.Stat.Random(0, far.Count - 1)], 0, true, true);
            QebCv.Say("{{R|" + d.KeeperName + " falls, and nobody is inside. Somewhere else in the temple something small gets up out of the shed skin.}}"); return true;
        }

        // ------------------------------------------------------------------ the shades (v1.2.0)
        /// <summary>The keepers whose shades stand at the last door: as many as there are places, each of another realm, chosen once and stored.</summary>
        public static List<QebInhDef> Shades(QebInhDef d)
        {
            int places = d.Rows.Sum(r => r.Count(c => c == 'h')); var ids = G.GetStringGameState(KShades + d.Id, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList(); ids.RemoveAll(i => Get(i) == null);
            if (ids.Count < places) { var rest = All.Where(x => x.Realm < d.Realm && !ids.Contains(x.Id)).Select(x => x.Id).ToList(); while (ids.Count < places && rest.Count > 0) { int i = XRL.Rules.Stat.Random(0, rest.Count - 1); ids.Add(rest[i]); rest.RemoveAt(i); } G.SetStringGameState(KShades + d.Id, string.Join(",", ids)); }
            return ids.Take(places).Select(Get).ToList();
        }
        static readonly string[] Measured = { "Level", "Hitpoints", "AV", "DV", "MA", "Strength", "Agility", "Toughness", "Intelligence", "Willpower", "Ego" };
        /// <summary>Nothing of a creature is weaker than in this other one.</summary>
        public static void NoWeaker(GameObject o, GameObject than) { foreach (var n in Measured) { var a = o.GetStat(n); var b = than.GetStat(n); if (a != null && b != null && a.BaseValue < b.BaseValue) a.BaseValue = b.BaseValue; } }

        // ------------------------------------------------------------------ the keeper falls
        /// <summary>v1.2.0, several masters: 0 = all stand, else the number of the one that fell first, counted from 1. A game state, so that a master in another zone learns of it too.</summary>
        public static int FirstFallen(string id) { return G == null ? 0 : G.GetIntGameState(KFirst + id, 0); }
        /// <summary>What the last keeper of a realm leaves besides its own things.</summary>
        public static IEnumerable<string> Last(QebInhDef d) { return new[] { "QEB_Inh_Seal_" + d.Id }.Concat(d.Leads.Select(l => "QEB_Inh_Rubbing_" + l)); }
        /// <summary>A master is about to fall (before its inventory drops). The first one passes on what it could do; the last one leaves the seal.</summary>
        public static void MasterFalls(GameObject o, QebInhMasters part)
        {
            try
            {
                var d = Get(part.Inheritance); if (G == null || d == null || G.GetIntGameState(KDone + d.Id, 0) > 0) return;
                int first = FirstFallen(d.Id);
                if (first == 0)
                {
                    G.SetIntGameState(KFirst + d.Id, part.Index + 1); QebCv.Say("{{W|" + d.Masters[part.Index].Name + " falls.}}");
                    var z = o.CurrentZone; if (z != null) foreach (var other in z.GetObjects(x => x != o && x.HasPart<QebInhMasters>())) other.GetPart<QebInhMasters>().Take();
                }
                else if (first != part.Index + 1) foreach (var bp in Last(d)) { var g = GameObject.Create(bp); if (g != null) o.ReceiveObject(g); }
            }
            catch (Exception ex) { MetricsManager.LogError("QebInh.MasterFalls: " + ex); }
        }
        public static void KeeperFell(string id, GameObject killer, GameObject dying = null)
        {
            try
            {
                var d = Get(id); if (G == null || d == null || G.GetIntGameState(KDone + id, 0) > 0) return;
                var m = dying == null ? null : dying.GetPart<QebInhMasters>(); if (m != null && FirstFallen(id) == m.Index + 1) return;      // the realm is fulfilled when the last one has fallen
                G.SetIntGameState(KDone + id, 1); QebCv.Say(m == null ? "{{W|The keeper of " + d.Short + " falls.}}" : "{{W|" + d.Masters[m.Index].Name + " falls. Nobody keeps " + d.Short + " any more.}}");
                if (killer != null && killer.IsPlayerControlled())
                    JournalAPI.AddAccomplishment("You laid low " + (d.Masters.Count == 0 ? d.KeeperName + ", keeper of " : string.Join(" and ", d.Masters.Select(x => x.Name)) + ", masters of ") + d.Short + ".", null, null, null, "general", MuralCategory.Generic, MuralWeight.Medium, null, -1L, true);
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
