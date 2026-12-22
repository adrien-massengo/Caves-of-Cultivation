using System;
using System.Collections.Generic;
using XRL;
using XRL.World;

// v0.6.3.1: optional visual effects must never decide whether gameplay happened.
//
// A cultivation action has three phases:
//   1. VALIDATION   - refusals return false and spend nothing (energy, cooldown and gameplay state are untouched).
//   2. COMMIT       - gameplay effects, cooldown and ONE energy expenditure.
//   3. PRESENTATION - particles, overlays, Celestial Effects events. Optional.
// Every presentation call that runs after (or while) the commit goes through QebSafeFx.Post. An exception there is logged once per
// call site and swallowed: the action stays committed, nothing is spent twice, nothing is re-tried and nothing reaches the turn loop.
// Gameplay code is NOT routed through this class; an unrelated gameplay exception still surfaces to the caller as before.
namespace QudEvolutionBenchmark
{
    public static class QebSafeFx
    {
        // Diagnostics (never saved): how many presentation faults were absorbed, and the last site.
        public static int Faults;
        public static string LastFault = "";
        static readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);

        // Seam for the TEST-ONLY controller (set by reflection; production code never assigns it, so it is always null in play).
        // It is called with the site name immediately before the presentation runs; whatever it throws is treated exactly like a
        // presentation fault. The code that throws lives only in the controller mod, which is not part of any release archive.
        static Action<string> probe;

        /// <summary>A short text that floats up from a creature. The game draws the text letter by letter as it is given and takes the colour
        /// apart from it (Cell.ParticleText, CombatJuice.floatingText), so colour codes inside the text would be shown: they are removed.</summary>
        public static void Float(GameObject o, string text, char color)
        {
            Post("floating text", () => { if (o != null && o.CurrentCell != null) o.ParticleText(ConsoleLib.Console.ColorUtility.StripFormatting(text), color); });
        }

        public static void Post(string site, Action presentation)
        {
            try
            {
                var p = probe; if (p != null) p(site);
                presentation();
            }
            catch (Exception e)
            {
                Faults++; LastFault = site;
                try { if (warned.Add(site)) MetricsManager.LogWarning("QEB presentation fault at " + site + " (the action stays committed): " + e.GetType().Name + ": " + e.Message); }
                catch (Exception) { }
            }
        }
    }
}
