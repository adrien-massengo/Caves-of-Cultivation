using System;
using System.Threading.Tasks;
using XRL;
using XRL.UI;

// v0.5.6 options reader shared by the presentation and information features (Options.xml, categories
// "Caves of Cultivation: ..."). Values are re-read at most every 250 ms, so a change made in the Options screen
// applies at once without a restart, and a feature that is off costs one integer comparison.
namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebPresentationOptions
    {
        public const string AlwaysAwardXP = "OptionQebAlwaysAwardXP";
        public const string XuanhuanTiles = "OptionQebXuanhuanTiles";
        public const string XuanhuanCreatureArt = "OptionQebXuanhuanCreatureArt";   // v0.6.0, read by the Xuanhuan companion
        public const string XuanhuanItemArt = "OptionQebXuanhuanItemArt";           // v0.6.1, read by the Xuanhuan companion
        public const string XuanhuanItemNames = "OptionQebXuanhuanItemNames";       // v0.6.1, item names and descriptions
        public const string XuanhuanCreatureNames = "OptionQebXuanhuanCreatureNames"; // v0.6.1, base-game creature names
        public const string XuanhuanGeoNames = "OptionQebXuanhuanGeoNames";             // v0.6.5, world-map terrain names
        public const string XuanhuanGeoDescriptions = "OptionQebXuanhuanGeoDescriptions"; // v0.6.5, world-map terrain descriptions
        public const string XuanhuanWorldMapArt = "OptionQebXuanhuanWorldMapArt";       // v0.6.5, read by the Xuanhuan companion
        public const string PlayerEquipment = "OptionQebPlayerEquipment";           // v0.6.1, read by the Xuanhuan companion
        public const string ColouredGround = "OptionQebColouredGround";
        public const string ClearMemory = "OptionQebClearMemory";
        public const string AnimatedTiles = "OptionQebAnimatedTiles";
        public const string BurningFlames = "OptionQebBurningFlames";
        public const string NpcEquipment = "OptionQebNpcEquipment";
        public const string TalkMarkers = "OptionQebTalkMarkers";
        public const string HealthBars = "OptionQebHealthBars";
        public const string ThreatRings = "OptionQebThreatRings";
        public const string InterfaceTheme = "OptionQebInterfaceTheme";
        public const string AbilityHelp = "OptionQebAbilityHelp";
        public const string ExplainPowers = "OptionQebExplainPowers";
        public const string LookStats = "OptionQebLookStats";
        public const string EquipmentComparison = "OptionQebEquipmentComparison";   // v0.5.7
        public const string QuestHelper = "OptionQebQuestHelper";                   // v0.5.7
        public const string ReducedMotionId = "OptionQebReducedMotion";

        public enum StatsMode { WithScanning, Always, Off }

        static int stamp = -1;
        static bool alwaysXp, xuanhuanTiles, ground, memory, animated, flames, gear, talk, bars, rings, abilityHelp, explain, amber, reduced, equipCompare, questHelper;
        static StatsMode stats = StatsMode.WithScanning;

        [ModSensitiveCacheInit]
        public static void Reset() { stamp = -1; }

        // Forces the next read to fetch fresh values (after the preset or a programmatic change).
        public static void Invalidate() { stamp = -1; }

        static bool Yes(string id, bool def)
        {
            try { return string.Equals(Options.GetOption(id, def ? "Yes" : "No"), "Yes", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return def; }
        }

        static void Refresh()
        {
            int now = Environment.TickCount;
            if (stamp != -1 && unchecked(now - stamp) < 250) return;
            stamp = now;
            alwaysXp = Yes(AlwaysAwardXP, false);
            xuanhuanTiles = Yes(XuanhuanTiles, true);
            ground = Yes(ColouredGround, false);
            memory = Yes(ClearMemory, false);
            animated = Yes(AnimatedTiles, false);
            flames = Yes(BurningFlames, false);
            gear = Yes(NpcEquipment, false);
            talk = Yes(TalkMarkers, false);
            bars = Yes(HealthBars, false);
            rings = Yes(ThreatRings, false);
            abilityHelp = Yes(AbilityHelp, true);
            explain = Yes(ExplainPowers, true);
            equipCompare = Yes(EquipmentComparison, true);
            questHelper = Yes(QuestHelper, true);
            string theme = "Game default", mode = "With scanning";
            try { theme = Options.GetOption(InterfaceTheme, "Game default"); mode = Options.GetOption(LookStats, "With scanning"); } catch (Exception) { }
            amber = string.Equals(theme, "Amber", StringComparison.OrdinalIgnoreCase);
            stats = string.Equals(mode, "Always", StringComparison.OrdinalIgnoreCase) ? StatsMode.Always
                : string.Equals(mode, "Off", StringComparison.OrdinalIgnoreCase) ? StatsMode.Off : StatsMode.WithScanning;
            bool own = false;
            try { own = Yes(ReducedMotionId, false); } catch (Exception) { }
            reduced = own || Options.DisableTextAnimationEffects || Options.DisableAllIdleTileAnimations;
        }

        public static bool AlwaysAwardXPOn { get { Refresh(); return alwaysXp; } }
        public static bool XuanhuanTilesOn { get { Refresh(); return xuanhuanTiles; } }
        public static bool ColouredGroundOn { get { Refresh(); return ground; } }
        public static bool ClearMemoryOn { get { Refresh(); return memory; } }
        public static bool AnimatedTilesOn { get { Refresh(); return animated; } }
        public static bool BurningFlamesOn { get { Refresh(); return flames; } }
        public static bool NpcEquipmentOn { get { Refresh(); return gear; } }
        public static bool TalkMarkersOn { get { Refresh(); return talk; } }
        public static bool HealthBarsOn { get { Refresh(); return bars; } }
        public static bool ThreatRingsOn { get { Refresh(); return rings; } }
        public static bool AmberTheme { get { Refresh(); return amber; } }
        public static bool AbilityHelpOn { get { Refresh(); return abilityHelp; } }
        public static bool ExplainPowersOn { get { Refresh(); return explain; } }
        public static StatsMode LookStatsMode { get { Refresh(); return stats; } }
        public static bool EquipmentComparisonOn { get { Refresh(); return equipCompare; } }
        public static bool QuestHelperOn { get { Refresh(); return questHelper; } }
        // Reduced motion: the mod's own accessibility option or either of the game's animation options.
        public static bool ReducedMotion { get { Refresh(); return reduced; } }
    }

    // "Apply preset: Integrated Xuanhuan Experience" (Options.xml OnClick, UI thread). Sets the recommended
    // presentation and information options; every one stays individually editable afterwards. Always Award XP is a
    // gameplay rule and is deliberately not touched by the preset.
    public static class QebPresets
    {
        public static readonly string[,] Integrated =
        {
            { QebPresentationOptions.XuanhuanTiles, "Yes" },
            { QebPresentationOptions.XuanhuanCreatureArt, "Yes" },   // v0.6.0; the world options are gameplay rules and are not touched
            { QebPresentationOptions.XuanhuanItemArt, "Yes" },       // v0.6.1
            { QebPresentationOptions.XuanhuanItemNames, "Yes" },     // v0.6.1
            { QebPresentationOptions.XuanhuanCreatureNames, "Yes" }, // v0.6.1
            { QebPresentationOptions.XuanhuanWorldMapArt, "Yes" },   // v0.6.5
            { QebPresentationOptions.XuanhuanGeoNames, "Yes" },      // v0.6.5
            { QebPresentationOptions.XuanhuanGeoDescriptions, "Yes" }, // v0.6.5
            { QebPresentationOptions.ColouredGround, "Yes" },
            { QebPresentationOptions.ClearMemory, "Yes" },
            { QebPresentationOptions.AnimatedTiles, "Yes" },
            { QebPresentationOptions.BurningFlames, "Yes" },
            { QebPresentationOptions.NpcEquipment, "Yes" },
            { QebPresentationOptions.PlayerEquipment, "Yes" },       // v0.6.1
            { QebPresentationOptions.TalkMarkers, "Yes" },
            { QebPresentationOptions.HealthBars, "Yes" },
            { QebPresentationOptions.ThreatRings, "Yes" },
            { QebPresentationOptions.InterfaceTheme, "Amber" },
            { QebPresentationOptions.AbilityHelp, "Yes" },
            { QebPresentationOptions.ExplainPowers, "Yes" },
            { QebPresentationOptions.LookStats, "Always" },
            { QebPresentationOptions.EquipmentComparison, "Yes" },
            { QebPresentationOptions.QuestHelper, "Yes" },
            { "OptionQebSpiritualHunting", "Yes" },                  // v0.6.2 (default Yes anyway)
            { "OptionQebCultivationCombatAI", "Yes" },               // v0.6.3 (default Yes anyway)
            { "OptionQebCultivationSocieties", "Yes" },              // v0.6.4 (default Yes anyway)
            { "OptionQebCultivationEconomy", "Yes" },                // v0.7.0 (default Yes anyway)
            { "OptionQebCultivationSects", "Yes" },                  // v0.8.0 (default Yes anyway)
            { "OptionQebSpiritualMartialArts", "Yes" },              // v0.9.2 (default Yes anyway)
            { "OptionQebHumanCultivatorWorld", "Yes" },              // v0.9.3 (default Yes anyway)
            { "OptionQebHumanCultivatorAI", "Yes" },                 // v0.9.3 (default Yes anyway)
        };

        public static void Apply(string[,] preset)
        {
            for (int i = 0; i < preset.GetLength(0); i++) Options.SetOption(preset[i, 0], preset[i, 1]);
            QebPresentationOptions.Invalidate();
            MetricsManager.LogInfo("QEB options: preset applied (" + preset.GetLength(0) + " options).");
        }

        public static async Task<bool> ApplyIntegrated()
        {
            try
            {
                Apply(Integrated);
                await Popup.ShowAsync("{{W|Integrated Xuanhuan Experience}} applied.\n\nXuanhuan tiles, creature and item artwork, cultivation-world item and creature names, Xuanhuan world-map artwork, geographical names and descriptions, coloured ground, clearer remembered areas, animated tiles, drawn flames, visible NPC and player equipment, speech bubbles, health bars, threat rings, the Amber interface and the information features (including equipment comparison and the quest helper) are on. Change any of them below as you like. Always Award XP and the living-world options were not changed.",
                    CopyScrap: false, Capitalize: false, DimBackground: true, LogMessage: false);
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB options: preset failed: " + x.Message); }
            return false;
        }
    }

    // Section headings of the "Caves of Cultivation" options category (Options.xml "=== Section ===" rows). The game has
    // no heading row type, so each heading is a Button (Qud.UI.OptionsMenuButtonRow; OnClick is required for buttons,
    // XRL.UI.Options:1630) whose OnClick does nothing; OptionsScreen.HandleSelect awaits the returned Task<bool> and
    // re-shows the list. Its help text (shown when highlighted) describes the section. VERIFIED_LOCAL, 2.0.211.58.
    public static class QebOptionSections
    {
        public static Task<bool> Heading() { return Task.FromResult(false); }
    }
}
