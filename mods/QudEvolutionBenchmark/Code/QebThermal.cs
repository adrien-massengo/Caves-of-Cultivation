using System;
using System.Collections.Generic;
using XRL;
using XRL.World;
using XRL.World.Parts;

// v0.5.0 Objective E (ARCHITECTURE 2.4, DL-06, R3 3). Effective-temperature model. Pure functions plus the
// aura pulse; the per-actor state lives on QebElementalThermal (unchanged serialized fields) and on GameObject
// int properties (QebThermal.*). Native temperature is Celsius-like (HYPOTHESIS, R3 0.2): native = round(K-273.15).
//
// API: Native(K)  Kelvin(native)  FormKelvin(formId, hotFallback, out thermal, out hot)  CoreK(o)  PowerK(o)
//      Contained(o)  Stage(o)  Radius(stage)  FieldNative(amb, body, d)  DamagePacket(fieldK, stage, hot)
//      Pulse(owner, bodyNow, bodyMax, powerK, stage, hot)  Ensure(o)  LightRadius(o)  Describe(o)
namespace QudEvolutionBenchmark
{
    public static class QebThermal
    {
        public const string Command = "qeb.cmd.thermal.contain";
        public const string ContainedProp = "QebThermal.Contained", SchemaProp = "QebThermal.Schema",
            PrevFlameProp = "QebThermal.PrevFlame", PrevVaporProp = "QebThermal.PrevVapor",
            SetFlameProp = "QebThermal.SetFlame", SetVaporProp = "QebThermal.SetVapor", SetInsulationProp = "QebThermal.SetInsulation",
            CoreKProp = "QebThermal.CoreK", StageProp = "QebThermal.Stage", HotProp = "QebThermal.Hot";
        public const int AmbientK = 298, BodyMin = -273, BodyMax = 9000, PulseInterval = 2, LiquidBoilVolume = 500;
        static readonly int[] radii = { 0, 1, 2, 3, 4, 6 };

        public static int Native(long kelvin)
        {
            long k = Math.Max(0L, Math.Min(60000L, kelvin));
            return (int)Math.Max(BodyMin, Math.Min(BodyMax, (long)Math.Round(k - 273.15)));
        }
        public static int Kelvin(int native) { return Math.Max(0, native + 273); }
        public static int Radius(int stage) { return radii[Math.Max(0, Math.Min(5, stage))]; }

        // ---------------- ladders (Kelvin by rank 0..5; HYPOTHESIS tuning, finals fixed by ARCHITECTURE 2.4) ----------------
        // Rank 0 keeps the historical starter equilibrium (100 / -100 native). Ascension paths begin at rank 2.
        static readonly int[] firePrimary = { 373, 1200, 1700, 2300, 2900, 3500 };
        static readonly int[] fireHoly = { 373, 1200, 2000, 3000, 4500, 6000 };    // 6,000 K > solar photosphere ~5,772 K
        static readonly int[] fireDemonic = { 373, 1200, 2200, 3400, 5400, 8000 };
        static readonly int[] icePrimary = { 173, 150, 120, 90, 65, 40 };
        static readonly int[] iceHoly = { 173, 150, 100, 50, 15, 2 };
        static readonly int[] iceDemonic = { 173, 150, 90, 40, 10, 0 };             // absolute zero (analytic; native -273)
        static readonly Dictionary<string, int[]> paths = new Dictionary<string, int[]>(StringComparer.Ordinal)
        {
            { "qeb.p.fire.inferno", new[] { 373, 1300, 1900, 2500, 3000, 3500 } },
            { "qeb.p.fire.phoenix", new[] { 373, 1100, 1600, 2200, 2800, 3500 } },
            { "qeb.p.fire.apex", new[] { 373, 1200, 1800, 2400, 3000, 3500 } },
            { "qeb.p.ice.glacier", new[] { 173, 150, 115, 85, 60, 40 } },
            { "qeb.p.ice.blizzard", new[] { 173, 145, 120, 90, 65, 40 } },
            { "qeb.p.ice.apex", new[] { 173, 150, 120, 90, 60, 40 } },
        };
        public static int Ladder(string path, string alignment, int rank, bool hot)
        {
            rank = Math.Max(0, Math.Min(5, rank));
            int[] l;
            if (alignment == "Holy") l = hot ? fireHoly : iceHoly;
            else if (alignment == "Demonic") l = hot ? fireDemonic : iceDemonic;
            else if (path == null || !paths.TryGetValue(path, out l) || (l[0] > AmbientK) != hot) l = hot ? firePrimary : icePrimary;
            return l[rank];
        }
        // Catalog override: form attribute Thermal = "<Kelvin>" | "fire:<Kelvin>" | "ice:<Kelvin>" | "none"/"off".
        // Without it the lineage ladder for (Path, Alignment, Rank) applies; non-catalog forms fall back to rank 0.
        public static int FormKelvin(string formId, bool hotFallback, out bool thermal, out bool hot)
        {
            thermal = true; hot = hotFallback;
            int rank = 0; string path = null, alignment = "Primary", spec = "";
            try
            {
                if (formId != null && Catalog.HasForm(formId))
                {
                    var f = Catalog.Form(formId);
                    spec = Catalog.S(f, "Thermal"); path = Catalog.S(f, "Path"); alignment = Catalog.Alignment(f);
                    int.TryParse(Catalog.S(f, "Rank"), out rank);
                }
            }
            catch (Exception) { spec = ""; path = null; rank = 0; }
            if (spec.Length > 0)
            {
                if (spec == "none" || spec == "off") { thermal = false; return hotFallback ? 373 : 173; }
                string num = spec; int colon = spec.IndexOf(':');
                if (colon > 0) { string kind = spec.Substring(0, colon); num = spec.Substring(colon + 1); if (kind == "fire") hot = true; else if (kind == "ice") hot = false; }
                int k; if (int.TryParse(num, out k) && k >= 0)
                {
                    if (colon <= 0) hot = k >= AmbientK;
                    return Math.Min(60000, k);
                }
            }
            return Ladder(path, alignment, rank, hot);
        }

        // ---------------- actor queries (int properties; cheap, no allocation) ----------------
        public static bool Contained(GameObject o) { return o != null && o.GetIntProperty(ContainedProp) == 1; }
        public static int Stage(GameObject o) { return o == null ? 0 : Math.Max(0, Math.Min(5, o.GetIntProperty("QebRank"))); }
        public static bool IsThermal(GameObject o) { return o != null && o.HasPart<QebElementalThermal>() && o.GetIntProperty(CoreKProp, -1) >= 0; }
        // Full analytic power: techniques use it even while the aura is contained (E-09).
        public static int PowerK(GameObject o) { int k = o == null ? -1 : o.GetIntProperty(CoreKProp, -1); return k < 0 ? AmbientK : k; }
        public static bool Hot(GameObject o) { return o != null && o.GetIntProperty(HotProp, 1) == 1; }
        // Effective core temperature right now: scaled by how far opposing powers have pushed the native body.
        public static int CoreK(GameObject o)
        {
            var ph = o?.Physics; if (ph == null) return AmbientK;
            int power = PowerK(o), max = Native(power), amb = o.CurrentCell?.ParentZone?.BaseTemperature ?? 25;
            if (max == amb) return power;
            double ratio = Math.Max(0.0, Math.Min(1.0, (double)(ph.Temperature - amb) / (max - amb)));
            return (int)(AmbientK + (power - AmbientK) * ratio);
        }
        public static int LightRadius(GameObject o) { return Contained(o) ? 2 : Math.Min(8, 4 + Stage(o) / 2); }
        public static string Describe(GameObject o)
        {
            if (!IsThermal(o)) return "No elemental thermal identity.";
            int k = PowerK(o);
            return "Core " + k + " K (effective; native " + Native(k) + ")" + (Contained(o) ? ", contained" : ", aura radius " + Radius(Stage(o)));
        }

        // Adds the thermal part to a form whose catalog row declares Thermal (new Kirin/Draconic/Angel/Devil forms).
        // Historical Fire/Ice starters already carry it from ObjectBlueprints.xml. Never removes a part.
        public static bool Ensure(GameObject o)
        {
            if (o == null || o.Physics == null || o.HasPart<QebElementalThermal>()) return false;
            var evo = o.GetPart<QebEvolutionPart>(); if (evo == null) return false;
            string spec;
            try { if (!Catalog.HasForm(evo.FormId)) return false; spec = Catalog.S(Catalog.Form(evo.FormId), "Thermal"); }
            catch (Exception) { return false; }
            if (spec.Length == 0 || spec == "none" || spec == "off") return false;
            bool thermal, hot; FormKelvin(evo.FormId, true, out thermal, out hot);
            if (!thermal) return false;
            o.AddPart(new QebElementalThermal { Equilibrium = hot ? 100 : -100 });
            return true;
        }

        // ---------------- field model ----------------
        // FieldN(d) = Amb + (BodyNow - Amb) * min(1, (R0/d)^2), R0 = 1 (R3 3.1). d is Chebyshev distance; d<=1 is full.
        public static int FieldNative(int amb, int body, int d)
        {
            if (d <= 1) return body;
            return (int)(amb + (long)(body - amb) / ((long)d * d));
        }
        public static long FieldKelvin(int powerK, int d) { return d <= 1 ? powerK : AmbientK + (long)(powerK - AmbientK) / ((long)d * d); }
        // ceil(c * log2(1 + x)), c = 0.5 + 0.5*stage; heat x = dK/100, cold x = 4*dK/100 (the cold range is only
        // 298 K wide, so it is weighted to keep absolute zero meaningful). Exceeds native Burning's 5-6 cap.
        public static int DamagePacket(long fieldK, int stage, bool hot)
        {
            double dk = Math.Abs((double)fieldK - AmbientK);
            double x = hot ? dk / 100.0 : 4.0 * dk / 100.0;
            double c = 0.5 + 0.5 * Math.Max(0, Math.Min(5, stage));
            return (int)Math.Max(0, Math.Min(200, Math.Ceiling(c * Math.Log(1.0 + x, 2.0))));
        }

        // ---------------- aura pulse ----------------
        // Deterministic order: ring distance, then Y, then X (R3 4.1). Disc test dx^2+dy^2 <= R^2+R (ARCH 2.5).
        // Creatures: Indiscriminate except the owner, LOS beyond adjacency, native resistance on writes; damage
        // packets above boiling / below -50. Liquids: boil (small pools only) or freeze natively. Vegetation:
        // native ignition (heat only). Walls, items, furniture are not touched by the passive aura.
        public static int Pulse(GameObject owner, int bodyNow, int bodyMax, int powerK, int stage, bool hot)
        {
            var c0 = owner?.CurrentCell; if (c0 == null || c0.OnWorldMap() || QebWorld.Busy) return 0;
            var z = c0.ParentZone; if (z == null || !z.IsActive()) return 0;
            int R = Radius(stage); if (R <= 0) return 0;
            int amb = z.BaseTemperature, gap = bodyNow - amb;
            if (hot ? gap < 10 : gap > -10) return 0; // body pushed to ambient by opposing powers: aura is dead
            double ratio = bodyMax == amb ? 1.0 : Math.Max(0.0, Math.Min(1.0, (double)gap / (bodyMax - amb)));
            int effK = (int)(AmbientK + (powerK - AmbientK) * ratio);
            int stepCap = 40 + 40 * stage, writes = 0;
            var b = QebBudget.Beat();
            string label = hot ? "the searing heat" : "the killing frost", type = hot ? "Heat" : "Cold";
            for (int d = 0; d <= R; d++)
            {
                int field = FieldNative(amb, bodyNow, d);
                if (hot ? field - amb < 10 : amb - field < 10) break;
                bool harm = hot ? field >= 150 : field <= -50;
                int dmg = harm ? DamagePacket(FieldKelvin(effK, d), stage, hot) : 0;
                for (int dy = -d; dy <= d; dy++)
                {
                    int y = c0.Y + dy; if (y < 0 || y >= z.Height) continue;
                    for (int dx = -d; dx <= d; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != d || dx * dx + dy * dy > R * R + R) continue;
                        int x = c0.X + dx; if (x < 0 || x >= z.Width) continue;
                        var cell = z.GetCell(x, y); if (cell == null || cell.Objects.Count == 0) continue;
                        writes += PulseCell(owner, cell, d, field, dmg, stepCap, hot, type, label, ref b);
                        if (b.Temps <= 0) return writes;
                    }
                }
            }
            return writes;
        }
        static int PulseCell(GameObject owner, Cell cell, int d, int field, int dmg, int stepCap, bool hot, string type, string label, ref QebBudget b)
        {
            int n = 0; int los = d <= 1 ? 1 : 0; // 0 unknown, 1 yes, -1 no (computed once per cell, only for creatures)
            var list = QebWorld.Snapshot(cell);
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];
                    if (o == owner || !QebWorld.Valid(o) || o.CurrentCell != cell) continue;
                    var ph = o.Physics; if (ph == null) continue;
                    bool creature = o.Brain != null && o.GetStat("Hitpoints") != null;
                    bool liquid = !creature && o.IsOpenLiquidVolume();
                    bool plant = !creature && !liquid && hot && o.HasTag("Plant");
                    if (!creature && !liquid && !plant) continue;
                    if (creature)
                    {
                        if (los == 0) los = owner.HasLOSTo(cell) ? 1 : -1;
                        if (los < 0) continue;
                    }
                    if (!QebWorld.Affects(owner, o, QebPolicy.Indiscriminate)) continue;
                    int t = ph.Temperature;
                    if (hot ? t < field : t > field)
                    {
                        long want = ((long)field - t) / 2; if (want == 0) want = hot ? 1 : -1;
                        int delta = (int)Math.Max(-stepCap, Math.Min(stepCap, want));
                        bool vaporize = liquid && hot && o.LiquidVolume != null && o.LiquidVolume.Volume <= LiquidBoilVolume;
                        if (QebWorld.Heat(owner, o, delta, hot ? (int?)null : field, hot ? field : (int?)null, QebPolicy.Indiscriminate, ref b, vaporize)) n++;
                    }
                    if (creature && dmg > 0 && QebWorld.Valid(o) && o.CurrentCell == cell)
                        QebWorld.Strike(owner, o, type, dmg, 0, label, QebPolicy.Indiscriminate, ref b);
                    if (b.Temps <= 0) break;
                }
            }
            finally { QebWorld.Release(list); }
            return n;
        }
    }
}
