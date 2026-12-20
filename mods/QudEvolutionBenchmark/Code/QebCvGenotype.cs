// v0.9.0 Human Cultivation Foundations - the Human Cultivator genotype class (compatibility shim, same reason as QebGenotypeCompat).
// 2.0.213 resolves a genotype entry's Class in namespace XRL.World.Parts.Genotype (BaseGenotype.Create); an entry with an empty Class
// would not create. The mod's own entry is given this plain BaseGenotype subclass after every data (re)load, only while its Class is empty.
// No native or DLC genotype is read or changed. The Monster genotype is untouched (QebGenotypeCompat).
using XRL;

namespace XRL.World.Parts.Genotype
{
#if !VERSION_1_0
    [System.Serializable]
    public class QebCultivatorGenotype : BaseGenotype
    {
    }
#endif
}

namespace QudEvolutionBenchmark
{
#if !VERSION_1_0
    [HasModSensitiveStaticCache]
    public static class QebCvGenotypeCompat
    {
        static bool subscribed;
        [ModSensitiveCacheInit]
        public static void Init()
        {
            if (!subscribed) { ModManager.AfterModSensitiveReset += Apply; subscribed = true; }
        }
        public static void Apply()
        {
            if (GenotypeFactory.TryGetGenotypeEntry(QebCv.GenotypeId, out var entry) && string.IsNullOrEmpty(entry.Class)) entry.Class = "QebCultivatorGenotype";
        }
    }
#endif
}
