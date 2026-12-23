// v0.9.2 Spiritual Martial Arts - the pure arithmetic of techniques. NO game types are used in this file (BCL only): the same source is compiled by the unit
// tests (tests/v092/unit) with a plain csc and by the game inside the mod.
//
// Realm scaling (docs/v092_spiritual_martial_arts/GRADE_AND_REALM_SCALING.md). Three separate dimensions, none of them multiplied twice:
//   1. DAMAGE: the technique's amount is built from the caster's LEVEL, the family, the grade, the mastery and the element ONLY. The realm enters through the game's
//      own damage hook (QebCultivation: ScaleDamage = base x Ratio(attacker G, defender G), applied once per native damage packet), so a Golden Core cultivator's
//      strike is 12^k as hard against a lower realm without any extra factor here. Periodic and secondary damage are separate native packets: each is scaled once.
//   2. PROTECTION, EVASION, RECOVERY (pools, percentages, durations): a mild, bounded POTENCY of the caster's own stage (1 + 0.18/major realm, at most x2.25), and every
//      grade has its own hard ceiling, so a realm can never lift a lower grade above a higher one. Protection acts on damage AFTER the realm ratio and the native armour
//      and resistance have been applied; it is additive to them, never a second realm ratio.
//   3. COST AND RANGE: cost falls 3% per major realm (at most 18%), range and duration rise slowly (1 per three / two major realms, bounded).
using System;

namespace QudEvolutionBenchmark
{
    public struct QebMaCtx
    {
        public int Stage, Level, Mastery; public double Capacity; public string ScriptureElement;
    }

    /// <summary>Everything a technique does for a caster in a given state. Derived, never saved.</summary>
    public sealed class QebMaStats
    {
        public double CostFrac, SE, Amount, DotTotal, PoolFrac, ReducePct, ResistPct, HealFrac, Drain;
        public int Cd, Energy, Range, Radius, Targets, Dur, Pen, DotTicks, Displace, RiderTurns, AvBonus, Dv, NegatePct, DeflectPct, Charges;
        public bool Anchored; public string DType, Rider, Ward;
    }

    public static class QebMaMath
    {
        public const int Stages = 28;
        public static int Clamp(int stage) { return stage < 0 ? 0 : stage >= Stages ? Stages - 1 : stage; }
        public static int Major(int stage) { return Clamp(stage) / 4; }
        public static int Minor(int stage) { return Clamp(stage) % 4; }

        public static double Unit(QebMaModel m, int level) { return m.R("UnitBase") + m.R("UnitPerLevel") * Math.Max(1, level); }
        /// <summary>Bounded potency of the caster's own stage for pools, reductions, recovery (never a damage multiplier).</summary>
        public static double Potency(QebMaModel m, int stage)
        {
            stage = Clamp(stage);
            return Math.Min(m.R("PotencyMax"), 1.0 + m.R("RealmPotency") * Major(stage) + m.R("RealmPotencyMinor") * Minor(stage));
        }
        public static int RealmRange(QebMaModel m, int major) { return Math.Min(m.RI("RealmRangeMax"), major / m.RI("RealmRangeDiv")); }
        public static int RealmDur(QebMaModel m, int major) { return Math.Min(m.RI("RealmDurMax"), major / m.RI("RealmDurDiv")); }
        public static double CostRealm(QebMaModel m, int major) { return Math.Max(m.R("RealmCostMin"), 1.0 - m.R("RealmCostStep") * major); }

        /// <summary>v0.9.5: the extra floating places an orbit method gives: one for Mortal grade to four for Heaven; none for anything else.</summary>
        public static int OrbitPlaces(QebMaTech t) { return t == null || t.Family != "orbit" ? 0 : t.Grade + 1; }

        public static bool IsDamageFamily(string f)
        {
            switch (f) { case "bolt": case "arc": case "pierce": case "burst": case "lash": case "afflict": case "rend": case "descent": case "charge": case "riposte": return true; }
            return false;
        }

        public static QebMaStats Stats(QebMaModel m, QebMaTech t, QebMaCtx c)
        {
            var s = new QebMaStats(); var g = t.G; var f = t.Fam; var e = t.El;
            int st = Clamp(c.Stage), major = st / 4;
            int mi = Math.Max(0, Math.Min(c.Mastery, m.Mastery.Count - 1)); var ms = m.Mastery[mi];
            double pot = Potency(m, st);
            double syn = (c.ScriptureElement != null && c.ScriptureElement == t.Element) ? 1.0 + m.R("SynergyPct") / 100.0 : 1.0;
            double g0 = m.Grades[0].Cost;
            s.CostFrac = g0 * (1.0 + f.K * (g.Cost / g0 - 1.0)) * f.Cost * ms.Cost * CostRealm(m, major);
            s.SE = Math.Max(1.0, Math.Round(c.Capacity * s.CostFrac));
            s.Cd = Math.Max(1, (int)Math.Round(f.Cd * (1.0 + f.K * (g.CdMul - 1.0)) * ms.Cd));
            s.Energy = f.En;
            s.DType = e.DType; s.Rider = e.Rider; s.Ward = e.Ward;
            bool mover = f.Cat == 'V';
            int ex = (mover ? g.RngV : g.RngO) + RealmRange(m, major) + ms.Range;
            if (f.Id == "dash" || f.Id == "leap" || f.Id == "blink" || f.Id == "charge") ex += e.Move;
            if (f.Rng > 0) s.Range = f.Id == "arc" ? 1 : f.Id == "slip" ? f.Rng + g.Id / 2 : Math.Min(20, f.Rng + ex);
            if (f.Rad > 0) s.Radius = Math.Min(4, f.Rad + g.Radius);
            s.Targets = f.Tg > 1 ? Math.Min(m.RI("AreaTargetMax"), f.Tg + g.Targets) : f.Tg;
            if (f.Dur > 0) s.Dur = f.Id == "mend" ? m.RI("MendTicks") : f.Dur + g.Dur + RealmDur(m, major);
            s.Pen = 4 + Math.Max(1, c.Level) / 5 + g.Pen + e.Pen;
            if (IsDamageFamily(f.Id))
            {
                s.Amount = Unit(m, c.Level) * f.Power * g.Power * ms.Power * e.Power * syn;
                if (f.Id == "rend") { s.DotTicks = Math.Min(m.RI("DotMaxTicks"), 3 + g.Id); s.DotTotal = s.Amount * m.R("DotMaxFrac"); }
                if (f.Id == "lash") s.Displace = 1 + (g.Id >= 3 ? 1 : 0);
                if (f.Id == "afflict" || f.Id == "rend") s.RiderTurns = Math.Min(6, Math.Max(1, s.Dur));
                if (t.Element == "blood" && f.Cat == 'O') s.Drain = m.R("DrainFrac");
            }
            switch (f.Id)
            {
                case "barrier": s.PoolFrac = Math.Min(Math.Min(m.R("PoolMaxFrac"), g.PoolCap), f.Power * g.Pool * pot * ms.Power); break;
                case "stance":
                    s.ReducePct = Math.Min(Math.Min(m.R("ReduceMax"), g.ReduceCap), (f.Power * 100.0 + g.Reduce) * (1.0 + (pot - 1.0) * 0.5) * ms.Power);
                    s.AvBonus = 1 + g.Id; s.Anchored = t.Element == "earth" || t.Element == "gravity"; break;
                case "ward": s.ResistPct = Math.Min(Math.Min(m.R("ResistMax"), g.ResistCap), (f.Power * 100.0 + g.Resist) * (1.0 + (pot - 1.0) * 0.5) * ms.Power); break;
                case "mend": s.HealFrac = Math.Min(Math.Min(m.R("MendCap"), g.HealCap), f.Power * g.Heal * pot * e.Heal * ms.Power); break;
                case "afterimage": s.NegatePct = (int)Math.Min(m.R("EvadeCap"), Math.Round(f.Power * 100.0) + g.Chance + e.Dv); s.Charges = 1 + g.Charges; break;
                case "evade": s.Dv = (int)Math.Min(Math.Min(m.R("DvMax"), g.DvCap), 6 + g.Dv + e.Dv + major / 2); break;
                case "slip": s.Dv = Math.Min(g.DvCap, 4 + g.Dv + e.Dv); break;
                case "deflect": s.DeflectPct = (int)Math.Min(g.DeflectCap, Math.Round((48 + 10 * g.Id) * ms.Power)); s.Charges = g.Id <= 1 ? 1 : g.Id; break;
                case "riposte": s.Charges = 1; break;
            }
            if (t.IsArt)
            {
                s.Amount *= t.ArtPower; s.DotTotal *= t.ArtPower; s.CostFrac *= t.ArtCost;
                s.SE = Math.Max(1.0, Math.Round(c.Capacity * s.CostFrac)); s.Cd = Math.Max(1, (int)Math.Round(s.Cd * t.ArtCd));
            }
            return s;
        }

        /// <summary>A single number that says how much a technique can do for its family, used to compare grades of the SAME family (never across families).</summary>
        public static double Capability(QebMaModel m, QebMaTech t, QebMaStats s)
        {
            double rng = 1.0 + 0.04 * s.Range;
            switch (t.Family)
            {
                case "bolt": case "lash": case "afflict": case "charge": return s.Amount * rng * (t.Family == "lash" ? 1.0 + 0.1 * s.Displace : 1.0);
                case "arc": case "pierce": case "burst": case "descent": return s.Amount * s.Targets * rng;
                case "rend": return (s.Amount + s.DotTotal) * rng;
                case "riposte": return s.Amount * s.Charges;
                case "barrier": return s.PoolFrac * 100.0 * Math.Pow(Math.Max(1, s.Dur) / 8.0, 0.25);
                case "stance": return s.ReducePct * s.Dur / 8.0 + s.AvBonus;
                case "ward": return s.ResistPct * s.Dur / 14.0;
                case "mend": return s.HealFrac * 100.0;
                case "afterimage": return s.NegatePct / 100.0 * s.Charges * 10.0;
                case "evade": return s.Dv * s.Dur / 6.0;
                case "slip": return s.Dv * s.Dur / 3.0 + s.Range;
                case "deflect": return s.DeflectPct / 100.0 * s.Charges * 10.0;
                case "dash": case "leap": case "blink": return s.Range;
            }
            return 0;
        }

        /// <summary>Chance (percent) that an afterimage turns a blow aside: the technique's own chance plus or minus a step per major realm of difference, bounded to [floor, cap].</summary>
        public static int EvadeChance(QebMaModel m, int basePct, int defenderMajor, int attackerMajor)
        {
            int v = basePct + m.RI("EvadeRealmStep") * (defenderMajor - attackerMajor);
            return Math.Max(m.RI("EvadeFloor"), Math.Min(m.RI("EvadeCap"), v));
        }

        public static int ReduceDamage(int amount, double pct) { if (amount <= 0) return amount; double v = Math.Floor(amount * (1.0 - Math.Max(0, Math.Min(100, pct)) / 100.0) + 1e-9); return (int)Math.Max(0, v); }

        /// <summary>How much of a hit a barrier takes (returns the absorbed amount; pool shrinks by it). Never negative, never more than either the hit or the pool.</summary>
        public static int BarrierAbsorb(ref int pool, int amount) { if (amount <= 0 || pool <= 0) return 0; int a = Math.Min(amount, pool); pool -= a; return a; }

        /// <summary>The barrier pool in hit points: a share of maximum hit points, at least 1, never above the share ceiling.</summary>
        public static int PoolPoints(QebMaModel m, double frac, int maxHp) { return (int)Math.Max(1, Math.Round(Math.Min(m.R("PoolMaxFrac"), frac) * Math.Max(1, maxHp))); }

        /// <summary>Total heal as points; per-turn share is Total / ticks, remainder in the last tick.</summary>
        public static int HealPoints(double frac, int maxHp) { return (int)Math.Max(1, Math.Round(frac * Math.Max(1, maxHp))); }

        /// <summary>Blood drain: a share of the damage actually dealt, at most DrainCap of the caster's maximum hit points per cast; none from a foe weaker than DrainMinTargetFrac of the caster.</summary>
        public static int DrainPoints(QebMaModel m, double share, int dealt, int casterMaxHp, int targetMaxHp)
        {
            if (dealt <= 0 || share <= 0) return 0;
            if (targetMaxHp < m.R("DrainMinTargetFrac") * casterMaxHp) return 0;
            return (int)Math.Max(0, Math.Min(Math.Floor(dealt * share), Math.Floor(m.R("DrainCap") * casterMaxHp)));
        }

        public static int ClampDamage(QebMaModel m, double v) { if (double.IsNaN(v) || v < 1) return 1; double c = m.R("DamageClamp"); return v >= c ? (int)c : (int)Math.Floor(v); }

        // ------------------------------------------------------------------ mastery practice (anti-loop)
        /// <summary>Points a use is worth: 1 for a use that had an effect, PracticeFrac for a practice use, 0 when the previous award is closer than the gap.</summary>
        public static double MasteryAward(QebMaModel m, long now, long lastAward, bool effective, bool practice)
        {
            if (effective) return lastAward > 0 && now - lastAward < (long)m.R("MinGap") ? 0 : 1.0;
            return practice && !(lastAward > 0 && now - lastAward < (long)m.R("PracticeGap")) ? m.R("PracticeFrac") : 0.0;
        }
    }
}
