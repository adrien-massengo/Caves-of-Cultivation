using System;
using System.Reflection;
using System.Text;
using XRL;
using XRL.Liquids;
using XRL.World.Parts;

// v0.9.3 native-defect guard (launch-9 evidence: evidence/v093/recovery/opus_step_c_raw.md, ACCEPT.json l9.steps.B).
// The game's BaseLiquidRenderPart.RenderPrimary assigns Blueprint.Frozen.RenderString to the render event with no null check,
// and Blood, Salt and Algae ship without <frozen><renderString> in StreamingAssets/Base/Liquids.xml. A frozen pool of one of
// them at wading depth (200 or more drams) therefore leaves Cell.Render with a null render string and the game thread then
// faults on every frame, so the turn never advances. Cold powers of this mod (Monster Elemental Freeze, QebThermal, Apex cold
// terrain) can freeze such a pool in ordinary play, as can a vanilla Freezing Ray.
// This class fills ONLY null frozen render strings of the shared, factory-owned, in-memory liquid render blueprints
// (BaseLiquid.Render.Blueprint.Frozen.RenderString) with the liquid's own wading character, or "~" when it has none.
// It is idempotent, touches nothing that is saved (no part, no effect, no serializable type, no instance field, no Harmony)
// and re-runs on every game start or load because a mod-sensitive reset can rebuild those blueprints.
namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    [HasGameBasedStaticCache]
    public static class QebLiquidRenderGuard
    {
        // Diagnostics only: entries filled by all calls so far in this process. Static, never serialized.
        public static int Fixed;

        // Main menu / mod reload. Never forces the game's liquid table to be built this early (it would be cached from
        // whatever blueprints exist at that moment); it only repairs a table that is already built. The table is rebuilt
        // and repaired for certain in OnGame, which runs before any zone of a started or loaded game is rendered.
        [ModSensitiveCacheInit]
        public static void OnModsLoaded()
        {
            try
            {
                FieldInfo f = typeof(LiquidVolume).GetField("_Liquids", BindingFlags.NonPublic | BindingFlags.Static);
                if (f != null && f.GetValue(null) != null) Apply();
            }
            catch (Exception) { }
        }

        // New game or load.
        [GameBasedCacheInit]
        public static void OnGame()
        {
            Apply();
        }

        // Returns the number of entries filled by THIS call (0 when nothing was missing).
        public static int Apply()
        {
            int n = 0;
            try
            {
                foreach (BaseLiquid l in LiquidVolume.getAllLiquids())
                {
                    try
                    {
                        var bp = l == null || l.Render == null ? null : l.Render.Blueprint;
                        var fz = bp == null ? null : bp.Frozen;
                        if (fz == null || fz.RenderString != null) continue;
                        fz.RenderString = string.IsNullOrEmpty(bp.WadingRenderChar) ? "~" : bp.WadingRenderChar;
                        n++;
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception x)
            {
                try { MetricsManager.LogWarning("QebLiquidRenderGuard: " + x.Message); } catch (Exception) { }
            }
            Fixed += n;
            return n;
        }

        // One line for diagnostics: fixed=<Fixed> liquids=<count> nullFrozen=<ids whose frozen render string is still null, or ->
        public static string State()
        {
            try
            {
                int count = 0;
                var nul = new StringBuilder();
                foreach (BaseLiquid l in LiquidVolume.getAllLiquids())
                {
                    count++;
                    try
                    {
                        var bp = l == null || l.Render == null ? null : l.Render.Blueprint;
                        var fz = bp == null ? null : bp.Frozen;
                        if (fz != null && fz.RenderString == null)
                        {
                            if (nul.Length > 0) nul.Append(',');
                            nul.Append(l.ID ?? l.GetType().Name);
                        }
                    }
                    catch (Exception) { }
                }
                return "fixed=" + Fixed + " liquids=" + count + " nullFrozen=" + (nul.Length == 0 ? "-" : nul.ToString());
            }
            catch (Exception x)
            {
                return "fixed=" + Fixed + " state-error=" + x.GetType().Name;
            }
        }
    }
}
