using System;
using System.Text;
using System.Threading.Tasks;
using XRL;
using XRL.UI;

// v0.5.6 compatibility detection (no Harmony, read-only). Two Workshop mods overlap features that Caves of Cultivation
// now provides itself; they are detected by their verified identities (VERIFIED_LOCAL, 2026-12-07):
//   * Bright Qud 0.23.15 by mverdide: manifest "ID": "BrightQud" (Workshop 3825185564).
//   * Always Award XP: no manifest; the game registers it under its Workshop ID "1526211226" (ordinary build_log
//     "FINAL LOAD ORDER 1: 1526211226").
// "Active" is ModInfo.Active: the mod was loaded in this session (a change in the Mods menu needs a restart anyway).
// When a reference mod is active, the overlapping Caves of Cultivation feature steps aside (callers ask
// QebCompat.StepAside*) so the same thing is never drawn or awarded twice; the Options button explains it.
namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebCompat
    {
        public const string BrightQudId = "BrightQud";
        public const ulong BrightQudWorkshop = 3825185564UL;
        public const string AlwaysAwardXPId = "1526211226";
        public const ulong AlwaysAwardXPWorkshop = 1526211226UL;
        public const string XuanhuanId = "qebvisualxuanhuan";
        public const string CelestialId = "qebfxcelestial";
        public const string ShaderLibraryId = "QudShaderLibrary";

        static int cachedFrame = -1;
        static bool brightQud, alwaysXp, xuanhuan, celestial, shaderLib;
        static bool logged;

        [ModSensitiveCacheInit]
        public static void Reset() { cachedFrame = -1; logged = false; }

        static bool Active(string id, ulong workshop)
        {
            try
            {
                for (int i = 0; i < ModManager.ActiveMods.Count; i++)
                {
                    ModInfo m = ModManager.ActiveMods[i];
                    if (m == null) continue;
                    if (string.Equals(m.ID, id, StringComparison.OrdinalIgnoreCase)) return true;
                    if (workshop != 0 && m.WorkshopInfo != null && m.WorkshopInfo.WorkshopId == workshop) return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        static void Refresh()
        {
            int now = Environment.TickCount;
            if (cachedFrame != -1 && unchecked(now - cachedFrame) < 2000) return;
            cachedFrame = now;
            brightQud = Active(BrightQudId, BrightQudWorkshop);
            alwaysXp = Active(AlwaysAwardXPId, AlwaysAwardXPWorkshop);
            xuanhuan = Active(XuanhuanId, 0);
            celestial = Active(CelestialId, 0);
            shaderLib = Active(ShaderLibraryId, 0);
            if (!logged)
            {
                logged = true;
                MetricsManager.LogInfo("QEB compat: Bright Qud=" + brightQud + " AlwaysAwardXP=" + alwaysXp + " Xuanhuan=" + xuanhuan
                    + " Celestial=" + celestial + " ShaderLibrary=" + shaderLib);
            }
        }

        public static bool BrightQudActive { get { Refresh(); return brightQud; } }
        public static bool AlwaysAwardXPActive { get { Refresh(); return alwaysXp; } }
        public static bool XuanhuanActive { get { Refresh(); return xuanhuan; } }
        public static bool CelestialActive { get { Refresh(); return celestial; } }
        public static bool ShaderLibraryActive { get { Refresh(); return shaderLib; } }

        // Bright Qud draws its own map helpers, ground, memory and theme when its options are on. Caves of Cultivation
        // steps aside only for the feature whose Bright Qud counterpart is switched on, read from Bright Qud's own
        // option IDs (its Options.xml, VERIFIED_LOCAL; defaults are its own defaults).
        static bool BrightOption(string id, string def)
        {
            if (!BrightQudActive) return false;
            try { return string.Equals(Options.GetOption(id, def), "Yes", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }
        public static bool StepAsideRings { get { return BrightOption("OptionBrightQudThreatRings", "Yes"); } }
        public static bool StepAsideHealthBars { get { return BrightOption("OptionBrightQudHealthBars", "Yes"); } }
        public static bool StepAsideTalkMarkers { get { return BrightOption("OptionBrightQudTalkMarkers", "Yes"); } }
        public static bool StepAsideFlames { get { return BrightOption("OptionBrightQudFireOverlay", "Yes"); } }
        public static bool StepAsideGround { get { return BrightOption("OptionBrightQudGround", "Yes"); } }
        public static bool StepAsideMemory { get { return BrightOption("OptionBrightQudClearMemory", "Yes"); } }
        public static bool StepAsideAnimatedTiles { get { return BrightOption("OptionBrightQudTileAnimation", "No"); } }
        public static bool StepAsideNpcEquipment { get { return BrightOption("OptionBrightQudNpcDoll", "Yes"); } }
        public static bool StepAsideAbilityHelp { get { return BrightOption("OptionBrightQudAbilityHelp", "Yes"); } }
        public static bool StepAsideExplainPowers { get { return BrightOption("OptionBrightQudExplainPowers", "Yes"); } }
        public static bool StepAsideLookStats
        {
            get
            {
                if (!BrightQudActive) return false;
                try { return !string.Equals(Options.GetOption("OptionBrightQudLookStatsMode", "With scanning"), "Off", StringComparison.OrdinalIgnoreCase); }
                catch (Exception) { return false; }
            }
        }
        // v0.5.7: Bright Qud's item comparison (Compare.cs) has no options row; it reads OptionBrightQudCompareItems with
        // default "Yes", and its quest banner reads OptionBrightQudQuestBanner (Options.xml, default "Yes"). VERIFIED_LOCAL
        // Bright Qud 0.23.15 BrightQud.cs Settings.Refresh. When it is loaded with these on, ours steps aside so tags and
        // trackers are never shown twice.
        public static bool StepAsideEquipmentComparison { get { return BrightOption("OptionBrightQudCompareItems", "Yes"); } }
        public static bool StepAsideQuestHelper { get { return BrightOption("OptionBrightQudQuestBanner", "Yes"); } }
        public static bool StepAsideTheme
        {
            get
            {
                if (!BrightQudActive) return false;
                try { return !string.Equals(Options.GetOption("OptionBrightQudTheme", "Qud teal"), "Qud teal", StringComparison.OrdinalIgnoreCase); }
                catch (Exception) { return false; }
            }
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            sb.Append("{{W|Caves of Cultivation compatibility}}\n\n");
#if VERSION_1_0
            sb.Append("{{R|This is the game's default branch (2.0.211).}} Not part of the mod here, whatever the options say: cultivation sects and their realms, cultivation societies, human cultivators in the world and the combat AI of wild Monsters. They need the game's 2.0.213 version. The mod is not tested on this branch.\n\n");
#endif
            sb.Append("QEB Xuanhuan Visual: ").Append(XuanhuanActive ? "{{G|active}}" : "{{K|not loaded}} (Xuanhuan tiles, animated tiles and visible NPC equipment need it)").Append('\n');
            sb.Append("QEB Celestial Effects: ").Append(CelestialActive ? "{{G|active}}" : "{{K|not loaded}}").Append('\n');
            sb.Append("Qud Shader Library: ").Append(ShaderLibraryActive ? "{{G|active}}" : "{{K|not loaded}}").Append("\n\n");
            sb.Append("Always Award XP (Workshop): ");
            if (AlwaysAwardXPActive) sb.Append("{{Y|active}}. Its rule and ours both give at least 1 XP and never add up; you may disable it, Caves of Cultivation's option does the same.\n");
            else sb.Append("{{K|not loaded}}.\n");
            sb.Append("Bright Qud (Workshop): ");
            if (!BrightQudActive) sb.Append("{{K|not loaded}}.\n");
            else
            {
                sb.Append("{{Y|active}}. Caves of Cultivation steps aside where Bright Qud's matching option is on:\n");
                Line(sb, "rings", StepAsideRings); Line(sb, "health bars", StepAsideHealthBars); Line(sb, "speech bubbles", StepAsideTalkMarkers);
                Line(sb, "flames", StepAsideFlames); Line(sb, "coloured ground", StepAsideGround); Line(sb, "remembered areas", StepAsideMemory);
                Line(sb, "animated tiles", StepAsideAnimatedTiles); Line(sb, "NPC equipment", StepAsideNpcEquipment);
                Line(sb, "ability explanations", StepAsideAbilityHelp); Line(sb, "mutation and skill explanations", StepAsideExplainPowers);
                Line(sb, "key stats", StepAsideLookStats); Line(sb, "interface theme", StepAsideTheme);
                Line(sb, "equipment comparison", StepAsideEquipmentComparison); Line(sb, "quest helper", StepAsideQuestHelper);
                sb.Append("Bright Qud also redraws map tiles itself, so Xuanhuan replacement tiles may be hidden under its art while it is enabled.\n");
            }
            return sb.ToString();
        }
        static void Line(StringBuilder sb, string what, bool aside)
        {
            sb.Append("  ").Append(what).Append(": ").Append(aside ? "{{Y|Bright Qud's}}" : "{{G|Caves of Cultivation's}}").Append('\n');
        }

        // Options > Caves of Cultivation > "Show compatibility status" (Options.xml OnClick; invoked on the UI thread).
        public static async Task<bool> ShowReport()
        {
            try { await Popup.ShowAsync(Report(), CopyScrap: false, Capitalize: false, DimBackground: true, LogMessage: false); }
            catch (Exception x) { MetricsManager.LogWarning("QEB compat: report failed: " + x.Message); }
            return false;
        }
    }
}
