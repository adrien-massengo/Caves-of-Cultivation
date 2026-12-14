using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using QudEvolutionBenchmark;
using XRL;
using XRL.Rules;
using XRL.UI;
using XRL.World;

// v0.6.0 Living Cultivation World (Workstream C). Original code, MIT like the rest of the mod, no Harmony.
//
// Wild cultivation monsters enter the world ONLY through native population tables at zone build:
//   WildPopulationTables.xml merges one QEB_WildSlot_<habitat> item into named native creature lists (no native item is
//   removed or replaced). ZoneBuilderSandbox.PlacePopulationInRegion -> PopulationManager.Generate(table, "zonetier",
//   Z.NewTier) -> GameObject.Create(slot) -> GameObjectFactory.CreateObject fires BeforeObjectCreatedEvent on the slot ->
//   QebWildSlot sets E.ReplacementObject to the chosen QEB_Wild_<form> NPC (same pattern as the native
//   XRL.World.Parts.ReplaceObject part). VERIFIED_LOCAL, decompile of game 2.0.211.58.
// Selection (QebWildWorld.Pick, data in WildWorld.xml): lineage by habitat weights -> stage by the native zone tier
//   (ZoneManager.zoneGenerationContextTier, and the depth tier (Z-16)/5+2 for Z>15; never the player's level) -> primary
//   branch uniform within the lineage -> alignment (stage >= 2) -> form. Deterministic per zone: Stat.Random uses the
//   zone-build seed (ZoneManager.GenerateZone reseeds Stat from the world seed and zone ID).
// Density: QebWildWorld.Sync rescales the merged slot items in the live population tables (PopulationList.TotalWeight is
//   recomputed on every roll): Rare x0.5, Standard x1, Abundant x2 of the slot Chance (native multi-roll list above 100);
//   Off sets Weight 0 and Chance 0.
//   Only the slot's share changes; the stage curve is identical at every density. Zones already built keep their
//   creatures (zones are generated once, then cached/frozen/saved); Off means future zones generate none.
// Never in settlements: a slot in a zone whose world builder list holds a village/lair/story builder spawns nothing.
// NPCs carry QebWildForm (identity only, no per-turn events) and no QebEvolutionPart / Qeb* mutation, so no player-only
// code (evolution menu, mutation purchase, level reset, Dao Domains, laws, organs) can run on them.
namespace QudEvolutionBenchmark
{
    [HasOptionFlagUpdate]
    [HasCallAfterGameLoaded]
    public static class QebWildWorld
    {
        public const string OptionEnabled = "OptionQebWorldMonsters";
        public const string OptionDensity = "OptionQebWorldMonsterDensity";
        public const string SlotPrefix = "QEB_WildSlot_";
        static readonly string[] Align = { "Primary", "Holy", "Demonic" };
        static readonly string[] BlockedBuilders = { "Village", "Lair", "Dungeon", "Stockade", "Yurt", "Farm", "Outskirts", "Checkpoint", "Apegod", "FungalTrail", "MapBuilder" };

        sealed class Habitat { public string[] Lineages; public int[] Weights; public int[] Align; }
        sealed class Lineage { public string[] Branches; public int[] Align; }
        sealed class Merge { public string Population, Group, Habitat, Style; public int Weight, Chance; }

        static bool loaded;
        static Dictionary<int, int[]> stages;
        static Dictionary<string, Habitat> habitats;
        static Dictionary<string, Lineage> lineages;
        static Dictionary<string, List<string>> forms;
        static Dictionary<string, double> density;
        static List<Merge> merges;
        public static int FormCount;

        // Diagnostics read by the TEST-ONLY controller/probes (reflection); never saved.
        public static int Spawned, Suppressed, SyncCount, LastPatched, LastMissing;
        public static readonly int[] SpawnedByStage = new int[6];
        public static string LastPick = "", LastDensity = "";
        static object lastPops; static string lastZone;

        static int[] Ints(string s) { var p = s.Split(','); var r = new int[p.Length]; for (int i = 0; i < p.Length; i++) r[i] = int.Parse(p[i], CultureInfo.InvariantCulture); return r; }
        static string Key(string lin, int stage, string branch, string align) { return lin + "|" + stage + "|" + branch + "|" + align; }

        public static void Load()
        {
            if (loaded) return;
            var files = DataManager.GetXMLFilesWithRoot("qebWildWorld");
            if (files.Count != 1) throw new InvalidOperationException("Exactly one qebWildWorld file required, found " + files.Count);
            var doc = new XmlDocument(); doc.Load(files[0].Path);
            if (doc.DocumentElement.GetAttribute("SchemaVersion") != "1") throw new InvalidOperationException("Unknown qebWildWorld schema.");
            var st = new Dictionary<int, int[]>(); var hb = new Dictionary<string, Habitat>(); var ln = new Dictionary<string, Lineage>();
            var fm = new Dictionary<string, List<string>>(); var dn = new Dictionary<string, double>(); var mg = new List<Merge>(); int n = 0;
            foreach (XmlNode node in doc.DocumentElement.ChildNodes)
            {
                var e = node as XmlElement; if (e == null) continue;
                switch (e.Name)
                {
                    case "stages": var w = Ints(e.GetAttribute("Weights")); if (w.Length != 6) throw new InvalidOperationException("stages row"); st[int.Parse(e.GetAttribute("Tier"), CultureInfo.InvariantCulture)] = w; break;
                    case "density": dn[e.GetAttribute("Id")] = double.Parse(e.GetAttribute("Factor"), CultureInfo.InvariantCulture); break;
                    case "habitat":
                        var parts = e.GetAttribute("Lineages").Split(',');
                        var h = new Habitat { Lineages = new string[parts.Length], Weights = new int[parts.Length], Align = Ints(e.GetAttribute("Align")) };
                        for (int i = 0; i < parts.Length; i++) { var kv = parts[i].Split(':'); h.Lineages[i] = kv[0]; h.Weights[i] = int.Parse(kv[1], CultureInfo.InvariantCulture); }
                        hb[e.GetAttribute("Id")] = h; break;
                    case "lineage": ln[e.GetAttribute("Id")] = new Lineage { Branches = e.GetAttribute("Branches").Split(','), Align = e.HasAttribute("Align") ? Ints(e.GetAttribute("Align")) : null }; break;
                    case "merge": mg.Add(new Merge { Population = e.GetAttribute("Population"), Group = e.GetAttribute("Group"), Habitat = e.GetAttribute("Habitat"), Style = e.GetAttribute("Style"), Weight = int.Parse(e.GetAttribute("Weight"), CultureInfo.InvariantCulture), Chance = int.Parse(e.GetAttribute("Chance"), CultureInfo.InvariantCulture) }); break;
                    case "form":
                        string k = Key(e.GetAttribute("Lineage"), int.Parse(e.GetAttribute("Stage"), CultureInfo.InvariantCulture), e.GetAttribute("Branch"), e.GetAttribute("Alignment"));
                        List<string> l; if (!fm.TryGetValue(k, out l)) fm[k] = l = new List<string>(); l.Add(e.GetAttribute("Blueprint")); n++; break;
                }
            }
            if (st.Count != 8 || hb.Count == 0 || ln.Count == 0 || n == 0) throw new InvalidOperationException("Incomplete qebWildWorld data.");
            stages = st; habitats = hb; lineages = ln; forms = fm; density = dn; merges = mg; FormCount = n; loaded = true;
        }

        public static bool Enabled()
        {
            try { return string.Equals(Options.GetOption(OptionEnabled, "Yes"), "Yes", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return true; }
        }

        public static string Density()
        {
            if (!Enabled()) return "Off";
            string d = "Standard";
            try { d = Options.GetOption(OptionDensity, "Standard"); } catch (Exception) { }
            return d == "Rare" || d == "Abundant" ? d : "Standard";
        }

        static int Weighted(int[] w, Func<int, int> rnd)
        {
            long total = 0; for (int i = 0; i < w.Length; i++) total += w[i];
            if (total <= 0) return -1;
            long r = rnd((int)total);
            for (int i = 0; i < w.Length; i++) { if (r < w[i]) return i; r -= w[i]; }
            return w.Length - 1;
        }

        public static int Tier(int contextTier, string zoneId)
        {
            int t = contextTier;
            try
            {
                var p = (zoneId ?? "").Split('.');
                int z; if (p.Length >= 6 && int.TryParse(p[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out z) && z > 15) t = Math.Max(t, (z - 16) / 5 + 2);
            }
            catch (Exception) { }
            return Math.Max(1, Math.Min(8, t));
        }

        // Pure selection (no game state). rnd(n) returns a uniform integer in [0, n). Returns the NPC blueprint or null.
        public static string Pick(string habitat, int tier, Func<int, int> rnd, out int stage)
        {
            Load(); stage = -1;
            Habitat h; if (!habitats.TryGetValue(habitat, out h)) return null;
            int li = Weighted(h.Weights, rnd); if (li < 0) return null;
            string lin = h.Lineages[li];
            stage = Weighted(stages[Math.Max(1, Math.Min(8, tier))], rnd);
            string branch = "none", align = "Primary";
            if (stage > 0)
            {
                Lineage L = lineages[lin];
                branch = L.Branches[rnd(L.Branches.Length)];
                if (stage >= 2) { int ai = Weighted(L.Align ?? h.Align, rnd); align = Align[Math.Max(0, ai)]; }
            }
            List<string> list;
            if (!forms.TryGetValue(Key(lin, stage, branch, align), out list) || list.Count == 0) return null;
            return list.Count == 1 ? list[0] : list[rnd(list.Count)];
        }

        public static bool BlockedZone(string zoneId)
        {
            try
            {
                var zm = The.ZoneManager;
                if (zm == null || string.IsNullOrEmpty(zoneId)) return false;
                ZoneBuilderCollection builders;
                if (!zm.ZoneBuilders.TryGetValue(zoneId, out builders) || builders == null) return false;
                foreach (ZoneBuilderBlueprint b in builders)
                {
                    string c = b?.Class ?? "";
                    for (int i = 0; i < BlockedBuilders.Length; i++) if (c.IndexOf(BlockedBuilders[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        // Called from QebWildSlot while a zone is being built. Null = spawn nothing.
        public static string PickForZone(string habitat)
        {
            try
            {
                Sync(false);
                string zoneId = ZoneManager.zoneGenerationContextZoneID;
                if (!Enabled() || BlockedZone(zoneId)) { Suppressed++; return null; }
                int stage;
                string bp = Pick(habitat, Tier(ZoneManager.zoneGenerationContextTier, zoneId), n => Stat.Random(0, n - 1), out stage);
                if (bp == null) { Suppressed++; return null; }
                Spawned++; if (stage >= 0 && stage < 6) SpawnedByStage[stage]++;
                LastPick = habitat + ":" + zoneId + ":" + bp;
                return bp;
            }
            catch (Exception ex) { Suppressed++; MetricsManager.LogError("QebWildWorld.PickForZone: " + ex); return null; }
        }

        static PopulationObject FindSlot(PopulationList list, string bp, int depth)
        {
            if (list == null || depth > 12) return null;
            foreach (var item in list.Items)
            {
                var o = item as PopulationObject;
                if (o != null && o.Blueprint == bp) return o;
                var sub = item as PopulationList;
                if (sub != null) { var r = FindSlot(sub, bp, depth + 1); if (r != null) return r; }
            }
            return null;
        }

        // Expected successes e (percent) as a native Chance string. PopulationItem.RollChance splits on ',' and rolls each
        // entry independently, so 140 -> "100,40" (one certain, one 40 % roll). Integer percents only: no decimal
        // separator can collide with the ',' list separator in any culture.
        public static string ChanceList(double e)
        {
            int p = (int)Math.Round(e, MidpointRounding.AwayFromZero);
            if (e > 0 && p < 1) p = 1;
            if (p <= 100) return p.ToString(CultureInfo.InvariantCulture);
            var parts = new List<string>();
            while (p > 100) { parts.Add("100"); p -= 100; }
            if (p > 0) parts.Add(p.ToString(CultureInfo.InvariantCulture));
            return string.Join(",", parts);
        }

        // Applies a density ("Off", "Rare", "Standard", "Abundant") to the merged slot items; returns how many it patched.
        public static int Apply(string d)
        {
            Load();
            var pops = PopulationManager.Populations;
            double f = 0; bool off = d == "Off" || !density.TryGetValue(d, out f);
            int patched = 0, missing = 0;
            foreach (var m in merges)
            {
                PopulationInfo info;
                PopulationObject o = pops.TryGetValue(m.Population, out info) ? FindSlot(info, SlotPrefix + m.Habitat, 0) : null;
                if (o == null) { missing++; continue; }
                if (off) { o.Weight = 0u; o.Chance = "0"; }
                else
                {
                    o.Weight = m.Style == "pickone" ? (uint)Math.Max(1, m.Weight) : 1u;
                    o.Chance = ChanceList(m.Chance * f);
                }
                patched++;
            }
            lastPops = pops; LastDensity = d; LastPatched = patched; LastMissing = missing; SyncCount++;
            if (missing > 0) MetricsManager.LogWarning("QebWildWorld: " + missing + " merged slot item(s) not found in the live population tables.");
            return patched;
        }

        public static void Sync(bool force)
        {
            try
            {
                string d = Density();
                string zone = ZoneManager.zoneGenerationContextZoneID;
                var pops = PopulationManager.Populations;
                if (!force && ReferenceEquals(pops, lastPops) && d == LastDensity && zone == lastZone) return;
                lastZone = zone;
                Apply(d);
            }
            catch (Exception ex) { MetricsManager.LogError("QebWildWorld.Sync: " + ex); }
        }

        [OptionFlagUpdate]
        public static void OnOptionsChanged()
        {
            if (The.Game == null) return;   // before a game exists the tables are synced lazily by the first slot or by load/new game
            Sync(true);
        }

        // Old saves: factions added by this version have no stored player reputation (Reputation.GetDefaultRep -> 0,
        // neutral). Give them the faction's InitialPlayerReputation exactly as Reputation.Init does for a new game.
        [CallAfterGameLoaded]
        public static void OnGameLoaded()
        {
            Sync(true);
            try
            {
                var rep = The.Game?.PlayerReputation;
                if (rep == null) return;
                foreach (var fac in Factions.Loop())
                {
                    if (fac == null || fac.Name == null || !fac.Name.StartsWith("Qeb", StringComparison.Ordinal)) continue;
                    if (!rep.Any(fac.Name)) rep.Set(fac, fac.InitialPlayerReputation);
                }
            }
            catch (Exception ex) { MetricsManager.LogError("QebWildWorld.OnGameLoaded: " + ex); }
        }
    }

    [PlayerMutator]
    public class QebWildNewGame : IPlayerMutator
    {
        public void mutate(GameObject player) { QebWildWorld.Sync(true); }
    }
}

namespace XRL.World.Parts
{
    // Identity of a wild cultivation NPC (read by tools/verbs). No events, no per-turn work.
    [Serializable]
    public class QebWildForm : IPart
    {
        public string FormId = "";
        public int Stage;
        public string Lineage = "";
        public string Branch = "none";
        public string Alignment = "Primary";

        // v0.6.2 Spiritual Hunting: see QebHunting.cs (provenance stamp, eligibility, one shared reward pathway).
        public override bool WantEvent(int ID, int cascade)
        {
#if !VERSION_1_0
            return base.WantEvent(ID, cascade) || QebWildFormHunt.Wants(ID) || ID == BeforeBeginTakeActionEvent.ID || ID == GetShortDescriptionEvent.ID || ID == AIGetOffensiveAbilityListEvent.ID || ID == AIGetDefensiveAbilityListEvent.ID || ID == PooledEvent<CommandEvent>.ID;
#else
            return base.WantEvent(ID, cascade) || QebWildFormHunt.Wants(ID);
#endif   // v0.6.3 combat AI
        }

        public override bool HandleEvent(ObjectCreatedEvent E)
        {
            QebHunting.Stamp(ParentObject);
            QebSocieties.Prepare(ParentObject);   // v0.6.4
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EarlyBeforeDeathRemovalEvent E)
        {
            if (E.Dying == ParentObject) QebHunting.Early(ParentObject);
            return base.HandleEvent(E);
        }

#if !VERSION_1_0
        // v0.6.4 Cultivation Societies (QebSocieties.cs): discovery by sighting and the ritual offer follow the option, once per turn of the creature.
        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            QebSocieties.Looked(ParentObject, E);   // looking at (or hovering over) a member also discovers its society, even while it sleeps
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            QebSocieties.Notice(ParentObject);
            return base.HandleEvent(E);
        }

        // v0.6.3 Cultivation Combat AI (QebNpcCombat.cs): offers through the native AI lists; the proxy command executes.
        public override bool HandleEvent(AIGetOffensiveAbilityListEvent E)
        {
            QebNpcCombat.Offer(ParentObject, E, false);
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(AIGetDefensiveAbilityListEvent E)
        {
            QebNpcCombat.Offer(ParentObject, E, true);
            return base.HandleEvent(E);
        }

        // Native convention (as Pyrokinesis): return false when the action was NOT taken so the brain tries another entry.
        public override bool HandleEvent(CommandEvent E)
        {
            if (E.Command != null && E.Command.StartsWith(QebNpcCombat.CmdPrefix, StringComparison.Ordinal))
            {
                if (E.Actor != ParentObject || !QebNpcCombat.Execute(ParentObject, E.Command, E.Target, E.TargetCell)) return false;
            }
            return base.HandleEvent(E);
        }

#endif

        public override bool HandleEvent(BeforeDeathRemovalEvent E)
        {
            if (E.Dying == ParentObject) QebNpcCombat.Release(ParentObject, "its caster fell");
            if (E.Dying == ParentObject) QebHunting.Grant(ParentObject, E, FormId);
            if (E.Dying == ParentObject) QebSocieties.Killed(ParentObject, E, E.Killer);   // v0.6.4
            if (E.Dying == ParentObject) { try { QebSects.OnWildKill(ParentObject, E.Killer); } catch (Exception ex) { MetricsManager.LogError("QebSects.OnWildKill: " + ex); } }   // v0.8.0
            return base.HandleEvent(E);
        }
    }

    // Invisible placeholder merged into native population tables; replaced at creation by a wild cultivation NPC.
    [Serializable]
    public class QebWildSlot : IPart
    {
        public string Habitat = "";

        public override bool WantEvent(int ID, int cascade)
        {
            return base.WantEvent(ID, cascade) || ID == BeforeObjectCreatedEvent.ID || ID == EnteredCellEvent.ID;
        }

        public override bool HandleEvent(BeforeObjectCreatedEvent E)
        {
            string bp = QebWildWorld.PickForZone(Habitat);
            if (bp != null) E.ReplacementObject = GameObject.Create(bp);
            return base.HandleEvent(E);
        }

        // Option off or blocked zone: the placeholder itself was placed; remove it (native GrassPaint pattern).
        public override bool HandleEvent(EnteredCellEvent E)
        {
            ParentObject.Obliterate(null, true);
            return false;
        }
    }
}
