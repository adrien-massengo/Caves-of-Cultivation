// v0.9.0 Human Cultivation Foundations - the pure arithmetic of cultivation. NO game types are used in this file, so the same
// source is compiled by the unit tests (tests/v090/unit) with a plain csc and by the game inside the mod.
//
// Model (docs/v090_human_cultivation/DESIGN.md):
//   stage s = 4 * major + minor, 0..27 (7 major realms x Early/Middle/High/Peak)
//   G(s)   = MajorMult^major * MinorMult^minor            offence multiplier of a cultivator at stage s
//   rho    = G(attacker) / G(defender)                    1 for equal stages, so equal-realm fights are exactly as the game made them
//   damage = floor(base * f(rho) + carry), f(rho) = rho when rho >= 1 (offence advantage), rho^DurabilityExp when rho < 1 (a higher-realm
//            defender is somewhat harder to hurt than its offence advantage alone implies); fractional remainder carried, clamped.
// Everything is bounded: G(27) = 12^6 * 1.3^3 ~ 6.6e6; damage is clamped to DamageClamp before it becomes an int.
using System;

namespace QudEvolutionBenchmark
{
    /// <summary>Tunables. Defaults equal the shipped Cultivation.xml values; QebCvData.Load overwrites them from the XML.</summary>
    public sealed class QebCvRules
    {
        public double MajorMult = 12.0, MinorMult = 1.3, DurabilityExp = 1.15;
        public double NeedBase = 300.0, NeedGrowth = 1.24, AbsorbBase = 1.0, AbsorbGrowth = 1.15, CapacityBase = 200.0, CapacityGrowth = 1.15;
        public double RefineRatio = 1.5, ReserveFrac = 0.30, BreakCostMinor = 0.50, BreakCostMajor = 0.80;
        public int MajorBaseChance = 60, MajorChancePerRealm = -5, ChanceMin = 20, ChanceMax = 95;
        public double FailProgressLoss = 0.25, FailInjuryFrac = 0.30;
        public int FailLockoutTurns = 200, StrainFree = 800;
        public double StrainFloor = 0.25, OverCeilingAbsorb = 0.5;
        public int OverCeilingChance = 15, StatPerMajor = 1;
        public long DamageClamp = 1000000000L;
        public double StoneMult = 2.0; public int StoneTurns = 120, StoneCap = 600;
        public double SectZoneQi = 2.0, SectElementQi = 1.0, DepthQiStep = 0.05, DepthQiMax = 1.5, SafeZoneQi = 1.0;
        public int[] LevelReq = { 0, 5, 10, 16, 22, 28, 34 };
        // v0.9.1 scripture rules
        public double QualityEffMin = 1.00, QualityEffMax = 1.10;
        public int SettleTurns = 60; public double SettleAbsorb = 0.5;
        public int StudyIntBase = 20; public double StudyIntStep = 0.0125, StudyIntMin = 0.75, StudyIntMax = 1.15, StudyUnderRealm = 1.5;
        public int StudyStoneTurns = 30; public double StudyStoneFrac = 0.40, InsightFrac = 0.30, MasteryGain = 1;
        public int SwitchCost = 1000;
        // v0.9.1 realm resistance (negative effects): a lower-realm source is resisted fully (plus a step per realm of difference), an equal one by a fraction,
        // a higher one not at all, and an effect with no creature source (the environment) by a quarter
        public double ResistEqual = 0.5, ResistEnv = 0.25; public int ResistStep = 5, ResistMax = 90;
    }

    public static class QebCvMath
    {
        public const int Stages = 28, Majors = 7, MinorsPer = 4, LastStage = 27;
        public static readonly string[] RealmNames = { "Mortal", "Qi Gathering", "Foundation Establishment", "Golden Core", "Nascent Soul", "Soul Refinement", "Mahayana" };
        public static readonly string[] MinorNames = { "Early", "Middle", "High", "Peak" };

        public static int Clamp(int stage) { return stage < 0 ? 0 : stage > LastStage ? LastStage : stage; }
        public static int Major(int stage) { return Clamp(stage) / MinorsPer; }
        public static int Minor(int stage) { return Clamp(stage) % MinorsPer; }
        public static string StageName(int stage) { stage = Clamp(stage); return MinorNames[stage % MinorsPer] + " " + RealmNames[stage / MinorsPer]; }
        public static bool IsMajorStep(int fromStage) { return Clamp(fromStage) % MinorsPer == MinorsPer - 1 && fromStage < LastStage; }

        /// <summary>Offence multiplier G(s). Exactly 1 at Early Mortal, so an ordinary creature (stage 0) is the neutral element.</summary>
        public static double Growth(QebCvRules r, int stage) { stage = Clamp(stage); return Math.Pow(r.MajorMult, stage / MinorsPer) * Math.Pow(r.MinorMult, stage % MinorsPer); }
        /// <summary>Effective durability of a stage against an ordinary (stage 0) attacker: G^DurabilityExp (display and tests).</summary>
        public static double Durability(QebCvRules r, int stage) { return Math.Pow(Growth(r, stage), r.DurabilityExp); }

        /// <summary>The damage multiplier for an attacker of offence G versus a defender of offence G (see header).</summary>
        public static double Ratio(QebCvRules r, double attackerG, double defenderG)
        {
            if (attackerG <= 0 || double.IsNaN(attackerG) || double.IsInfinity(attackerG)) attackerG = 1;
            if (defenderG <= 0 || double.IsNaN(defenderG) || double.IsInfinity(defenderG)) defenderG = 1;
            double rho = attackerG / defenderG;
            return rho >= 1.0 ? rho : Math.Pow(rho, r.DurabilityExp);
        }

        public static double Need(QebCvRules r, int stage) { return Math.Round(r.NeedBase * Math.Pow(r.NeedGrowth, Clamp(stage))); }
        public static double AbsorbRate(QebCvRules r, int stage) { return r.AbsorbBase * Math.Pow(r.AbsorbGrowth, Clamp(stage)); }
        public static double RefineRate(QebCvRules r, int stage) { return AbsorbRate(r, stage) * r.RefineRatio; }
        public static double Capacity(QebCvRules r, int stage, double capacityMult) { return Math.Round(r.CapacityBase * Math.Pow(r.CapacityGrowth, Clamp(stage)) * capacityMult); }
        public static double BreakCost(QebCvRules r, int stage, double capacity) { return Math.Round(capacity * (IsMajorStep(stage) ? r.BreakCostMajor : r.BreakCostMinor)); }

        /// <summary>Fatigue from continuous cultivation: 1 up to StrainFree consecutive turns, then StrainFree/strain down to StrainFloor.</summary>
        public static double StrainEff(QebCvRules r, int strain) { return StrainEff(r, strain, 1.0); }
        /// <summary>Same with a scripture's endurance (free turns multiplied by freeMult, bounded by the data).</summary>
        public static double StrainEff(QebCvRules r, int strain, double freeMult)
        {
            double free = r.StrainFree * (freeMult < 1.0 ? 1.0 : freeMult);
            if (strain <= free) return 1.0;
            double e = free / strain;
            return e < r.StrainFloor ? r.StrainFloor : e;
        }

        /// <summary>Percent chance (0..ResistMax) that a negative effect is turned aside. targetMajor: the defender's major realm; sourceMajor: the source creature's, or -1 when the effect has no creature source.</summary>
        public static double ResistPercent(QebCvRules r, int basePct, int targetMajor, int sourceMajor)
        {
            if (basePct <= 0) return 0;
            double v;
            if (sourceMajor < 0) v = basePct * r.ResistEnv;
            else if (targetMajor > sourceMajor) v = basePct + r.ResistStep * (targetMajor - sourceMajor - 1);
            else if (targetMajor == sourceMajor) v = basePct * r.ResistEqual;
            else v = 0;
            return v > r.ResistMax ? r.ResistMax : v < 0 ? 0 : v;
        }

        /// <summary>One turn of cultivation. Qi is absorbed into spiritual energy (capped by capacity; the rest is wasted) and then
        /// refined from the energy above the reserve into accumulated Progress (capped at the stage's need).</summary>
        public static void Tick(QebCvRules r, int stage, double absorbMult, double refineEff, double capacity, double strainEff,
            ref double se, ref double progress, out double absorbed, out double refined)
        {
            double need = Need(r, stage);
            double a = AbsorbRate(r, stage) * absorbMult * strainEff;
            double room = capacity - se; if (room < 0) room = 0;
            absorbed = a < room ? a : room;
            se += absorbed;
            refined = 0;
            if (progress < need && refineEff > 0)
            {
                double avail = se - capacity * r.ReserveFrac; if (avail < 0) avail = 0;
                double spend = RefineRate(r, stage) * strainEff; if (spend > avail) spend = avail;
                double wanted = (need - progress) / refineEff; if (spend > wanted) spend = wanted;
                se -= spend; refined = spend * refineEff; progress += refined;
                if (progress > need) progress = need;
            }
            if (se > capacity) se = capacity;
            if (se < 0) se = 0;
        }

        /// <summary>Breakthrough success chance in percent. Minor steps always succeed (100).</summary>
        public static int BreakChance(QebCvRules r, int fromStage, int talentChance, int gradeChance, int scriptureCeiling)
        {
            if (!IsMajorStep(fromStage)) return 100;
            int target = Major(fromStage) + 1;
            int c = r.MajorBaseChance + r.MajorChancePerRealm * target + talentChance + gradeChance;
            int over = target - scriptureCeiling; if (over > 0) c -= r.OverCeilingChance * over;
            return c < r.ChanceMin ? r.ChanceMin : c > r.ChanceMax ? r.ChanceMax : c;
        }

        /// <summary>Absorption multiplier for realms beyond the scripture's ceiling (never zero: a scripture slows, it does not forbid).</summary>
        public static double CeilingAbsorb(QebCvRules r, int stage, int scriptureCeiling)
        {
            int over = Major(stage) - scriptureCeiling;
            return over > 0 ? Math.Pow(r.OverCeilingAbsorb, over) : 1.0;
        }

        /// <summary>Ambient Qi multiplier for a place: underground depth adds a little; a sect seat or sect realm doubles; a scripture
        /// the element match is carried by the capped env_sect scripture property since v0.9.1 (SectElementQi = 1).</summary>
        public static double EnvQi(QebCvRules r, int depthLevels, bool sectZone, bool elementMatch)
        {
            double m = r.SafeZoneQi + Math.Min(r.DepthQiMax - 1.0, Math.Max(0, depthLevels) * r.DepthQiStep);
            if (sectZone) { m = Math.Max(m, r.SectZoneQi); if (elementMatch) m *= r.SectElementQi; }
            return m;
        }

        // ------------------------------------------------------------------ combat
        /// <summary>base * Ratio(attackerG, defenderG) with long arithmetic, a carried fractional remainder (so a weak hit on a strong
        /// cultivator is not rounded to nothing for ever) and a hard clamp. Never negative; scaled results never exceed DamageClamp.
        /// Equal stages return the amount untouched.</summary>
        public static int ScaleDamage(QebCvRules r, int amount, double attackerG, double defenderG, ref double carry)
        {
            if (amount <= 0) return amount;
            double ratio = Ratio(r, attackerG, defenderG);
            if (Math.Abs(ratio - 1.0) < 1e-12) return amount;
            double v = amount * ratio + carry;
            if (double.IsNaN(v) || v < 0) { carry = 0; return amount; }
            double f = Math.Floor(v);
            if (f >= r.DamageClamp) { carry = 0; return (int)r.DamageClamp; }
            carry = v - f;
            return (int)f;
        }

        // ------------------------------------------------------------------ deterministic randomness (no save-scumming)
        public static ulong Mix(ulong z)
        {
            unchecked
            {
                z += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
        /// <summary>Roll 0..99 for attempt number `counter` of a character with `seed`. The same save always gives the same roll.</summary>
        public static int Roll(long seed, int counter) { return (int)(Mix(unchecked((ulong)seed) ^ Mix((ulong)counter + 0x51ED270BUL)) % 100UL); }

        // ------------------------------------------------------------------ simulation helpers (used by unit tests and calibration)
        /// <summary>Expected number of rounds for A (offence oa, hit damage da per round) to kill a creature with hp against durability dd.</summary>
        public static double RoundsToKill(QebCvRules r, double hp, double dmgPerRound, double attackerG, double defenderG) { return hp / Math.Max(1e-9, dmgPerRound * Ratio(r, attackerG, defenderG)); }
    }
}
