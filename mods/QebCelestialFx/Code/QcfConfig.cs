using System;
using XRL.UI;

namespace QebCelestialFx
{
    // Immutable snapshot of the options this mod obeys. Read on the Unity main thread, used from any thread.
    public sealed class QcfConfig
    {
        public const string IdEnabled = "OptionQcfEnabled", IdMode = "OptionQcfMode", IdIntensity = "OptionQcfIntensity", IdQuality = "OptionQcfQuality",
            IdFlashLimit = "OptionQcfFlashLimit", IdTargeting = "OptionQcfTargeting", IdGameplayReducedMotion = "OptionQebReducedMotion";
        // Index = QcfGroup.
        static readonly string[] GroupIds = { "OptionQcfAttacks", "OptionQcfTechniques", "OptionQcfDomains", "OptionQcfUltimates", "OptionQcfEvolutions", "OptionQcfAuras", "OptionQcfStatus" };
        static readonly float[] StrengthByIntensity = { 0.6f, 1f, 1.35f };
        static readonly int[] PassesByQuality = { 2, 4, 6 };
        // v0.5.3 status indicators: a budget of their own (they never take a pass from the effects above), nearest first.
        static readonly int[] StatusByQuality = { 2, 4, 6 };

        public bool On, Off, Reduced, FlashLimit, NoColour, NoWarp, Targeting;
        public int Intensity = 1, Quality = 1;      // 0 low, 1 normal, 2 high
        public readonly bool[] Groups = new bool[7];

        public bool Active { get { return On && !Off; } }
        // The flash limiter never lets "High" raise the strength.
        public float Strength { get { float s = StrengthByIntensity[Intensity]; return FlashLimit && s > 1f ? 1f : s; } }
        // Most effects (each one is a full-screen pass) alive at the same time.
        public int Passes { get { return PassesByQuality[Quality]; } }
        // Status indicators alive at the same time (each a small sustained pass that returns early far from its creature).
        public int StatusCap { get { return StatusByQuality[Quality]; } }
        public bool Allows(QcfGroup g) { return Active && Groups[(int)g]; }

        public static QcfConfig Read()
        {
            var c = new QcfConfig();
            c.On = Yes(IdEnabled, true);
            string mode = Options.GetOption(IdMode, "Full");
            c.Off = Is(mode, "Off");
            // Reduced motion: this mod's mode, or the gameplay mod's own reduced-motion option.
            c.Reduced = Is(mode, "Reduced motion") || Yes(IdGameplayReducedMotion, false);
            c.Intensity = Level(Options.GetOption(IdIntensity, "Normal"));
            c.Quality = Level(Options.GetOption(IdQuality, "Normal"));
            // Photosensitivity: this mod's limiter, or the game's "Disable most tile-based flashing effects".
            c.FlashLimit = Yes(IdFlashLimit, true) || Options.DisableTextAnimationEffects;
            c.NoColour = Options.DisableFullscreenColorEffects;
            c.NoWarp = Options.DisableFullscreenWarpEffects;
            c.Targeting = Yes(IdTargeting, true);
            for (int i = 0; i < GroupIds.Length; i++) c.Groups[i] = Yes(GroupIds[i], true);
            return c;
        }

        public bool Same(QcfConfig o)
        {
            if (o == null || On != o.On || Off != o.Off || Reduced != o.Reduced || FlashLimit != o.FlashLimit || NoColour != o.NoColour || NoWarp != o.NoWarp ||
                Targeting != o.Targeting || Intensity != o.Intensity || Quality != o.Quality) return false;
            for (int i = 0; i < Groups.Length; i++) if (Groups[i] != o.Groups[i]) return false;
            return true;
        }

        public override string ToString()
        {
            return (Active ? (Reduced ? "reduced motion" : "full") : "off") + ", intensity " + Intensity + ", quality " + Quality + " (" + Passes + " passes)" +
                (FlashLimit ? ", flash limit" : "") + (NoColour ? ", colour effects disabled" : "") + (NoWarp ? ", warp effects disabled" : "");
        }

        static bool Is(string value, string expected) { return string.Equals(value, expected, StringComparison.OrdinalIgnoreCase); }
        // A checkbox is stored as "Yes" or "No".
        static bool Yes(string id, bool fallback) { return Is(Options.GetOption(id, fallback ? "Yes" : "No"), "Yes"); }
        static int Level(string v) { return Is(v, "Low") ? 0 : Is(v, "High") ? 2 : 1; }
    }
}
