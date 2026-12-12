// v0.6.1.5 compatibility (game 2.0.213, Diaspora branch). Compiled only when the game's mod compiler does NOT define
// VERSION_1_0 (XRL.ModManager.GetCompilerService defines VERSION_<marketing major>_<minor>; the 1.0 line, 2.0.211.58,
// defined VERSION_1_0, 2.0.213.22 defines VERSION_1_2), so 1.0 builds keep exactly the v0.6.1 behaviour.
//
// Defect fixed (VERIFIED_LOCAL, 2.0.213.22): genotypes became part entries. At embark
// XRL.CharacterBuilds.Qud.QudGenotypeModule.handleBootEvent calls GameObject.AddPart(GenotypeEntry.CreateInstance()),
// i.e. XRL.World.Parts.Genotype.BaseGenotype.Create, which resolves the entry's Class in the namespace
// XRL.World.Parts.Genotype. The Monster genotype has Class="" (Genotypes.xml, unchanged so the 2.0.211 data stays
// byte-identical), the type resolves to null and creation throws, so a Monster could not embark. BaseGenotype also
// sets the "Genotype" string property that every Monster check reads (GameObject.GetGenotype) and contributes the
// genotype's Progression on BeforeLevelGainedEvent.
//
// Fix: a plain BaseGenotype subclass for the Monster genotype, and the entry's Class is pointed at it after every
// genotype load (the factory reloads on ModManager.ModSensitiveReset; AfterModSensitiveReset runs after it). Only the
// mod's own entry is touched, and only while its Class is empty; no native or DLC genotype is read or changed.
using XRL;

namespace XRL.World.Parts.Genotype
{
#if !VERSION_1_0
    [System.Serializable]
    public class QebMonsterGenotype : BaseGenotype
    {
    }
#endif
}

namespace QudEvolutionBenchmark
{
#if !VERSION_1_0
    [HasModSensitiveStaticCache]
    public static class QebGenotypeCompat
    {
        public const string MonsterGenotype = "qeb.genotype.monster";
        public const string MonsterGenotypeClass = "QebMonsterGenotype";
        static bool subscribed;

        [ModSensitiveCacheInit]
        public static void Init()
        {
            if (!subscribed)
            {
                ModManager.AfterModSensitiveReset += Apply;
                subscribed = true;
            }
        }

        static bool reported;

        public static void Apply()
        {
            string genotype;
            if (!GenotypeFactory.TryGetGenotypeEntry(MonsterGenotype, out var entry)) genotype = "entry missing: Monster genotype unavailable";
            else if (string.IsNullOrEmpty(entry.Class)) { entry.Class = MonsterGenotypeClass; genotype = "class set to " + MonsterGenotypeClass; }
            else genotype = "class " + entry.Class + " kept";
            if (reported) return;
            // One-time diagnostic (Player.log): which engine line and compatibility path this session runs, and the state
            // of the one data hook. Nothing is written anywhere else; nothing is saved.
            reported = true;
            ModInfo dlc = ModManager.GetMod("Diaspora");
            MetricsManager.LogInfo("Caves of Cultivation compatibility: game " + ModManager.CoreVersion + " (marketing " + ModManager.MarketingVersion
                + "), 2.0.213+ code path; Monster genotype: " + genotype + "; Diaspora DLC: " + (dlc == null ? "not present" : dlc.IsEnabled ? "enabled (left native)" : "present, disabled") + ".");
        }
    }
#endif
}
