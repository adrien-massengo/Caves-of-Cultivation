// v0.9.4 Body Cultivation - the pure arithmetic (docs/v094_body_cultivation/BODY_CULTIVATION_DESIGN.md). NO game types, like QebCvMath, whose 28-step index,
// growth, need, breakthrough chance and roll are reused here and not copied. Every number a screen shows comes from a function of this file.
using System;
using System.Collections.Generic;

namespace QudEvolutionBenchmark
{
    /// <summary>What one use of a body art gives (the amounts grow with the method's grade and the body realm).</summary>
    /// <summary>Save: the number that a creature thrown off its feet must reach. HealNow: percent of the hit points at once. Reach: cells of a breath.</summary>
    public struct QebBodyArtValues { public int AV, Strength, DV, Move, Resist, Turns, Save, HealNow, Reach; public double HealPct; }

    public static class QebBodyMath
    {
        public static double Between(double v, double lo, double hi) { return double.IsNaN(v) || v < lo ? lo : v > hi ? hi : v; }
        public static int Realm(int stage) { return QebCvMath.Major(stage); }

        public static double EssenceCap(QebBodyRules r, QebCvRules cv, int stage) { return Math.Round(r.EssenceCapFrac * QebCvMath.Need(cv, stage)); }
        public static double VigorCap(QebBodyRules r, int stage) { return Math.Round(r.VigorBase + r.VigorStep * QebCvMath.Clamp(stage)); }
        /// <summary>Vigor now: what was stored, plus one for every turn since rest began to count. A turn counter that was turned back gives nothing; a far jump fills, never more.</summary>
        public static double Vigor(QebBodyRules r, int stage, double stored, long restFrom, long now)
        {
            double cap = VigorCap(r, stage), v = Between(stored, 0, cap);
            return now > restFrom ? Math.Min(cap, v + ((double)now - restFrom)) : v;
        }
        /// <summary>The turn from which rest counts after a training turn taken now: a slow body's action lasts more than one turn, and those turns are training, not rest.</summary>
        public static long RestFrom(long now, int speed) { return now + Math.Max(1, (100 + Math.Max(1, speed) - 1) / Math.Max(1, speed)); }

        public static double Constitution(QebBodyRules r, int toughness) { return Between(1.0 + r.ConstitutionStep * (toughness - r.ToughnessBase), r.ConstitutionMin, r.ConstitutionMax); }
        /// <summary>Takes the place of the talent in a major breakthrough.</summary>
        public static int ConstitutionChance(QebBodyRules r, int toughness) { return (int)Math.Round(Between(r.ChanceStep * (toughness - r.ToughnessBase), 0, r.ChanceMax)); }

        /// <summary>Temper one training turn would give with Essence at hand.</summary>
        public static double Rate(QebBodyRules r, int stage, double methodTemper, double constitution, double mastery, double specTemper, double place, double settle, double ceiling)
        {
            return r.TrainBase * Math.Pow(r.TrainGrowth, QebCvMath.Clamp(stage)) * methodTemper * constitution * mastery * specTemper * place * settle * ceiling;
        }
        /// <summary>One training turn. The part of the rate that Essence covers is gained in full and uses that much Essence; the rest gives DryFrac of itself. Returns the Temper gained.</summary>
        public static double Train(QebBodyRules r, double rate, double need, ref double temper, ref double essence)
        {
            double room = need - temper; if (!(room > 0) || !(rate > 0)) return 0;
            double fed = Math.Min(Math.Max(0, essence), Math.Min(rate, room)), dry = Math.Min(room - fed, (rate - fed) * r.DryFrac);
            essence = Math.Max(0, essence - fed); temper = Math.Min(need, temper + fed + dry);
            return fed + dry;
        }
        public static double BreakCost(QebBodyRules r, int stage, double essenceCap) { return Math.Round(essenceCap * (QebCvMath.IsMajorStep(stage) ? r.BreakCostMajor : r.BreakCostMinor)); }

        // ------------------------------------------------------------------ the fold (section 4)
        /// <summary>The dual harmony of the path at stage 'own' with the other path at stage 'other': 1 when the other has not begun or lags too far.</summary>
        public static double Harmony(QebBodyRules r, int own, int other)
        {
            own = QebCvMath.Clamp(own); other = QebCvMath.Clamp(other);
            double begun = r.HarmonyBegin <= 0 ? 1.0 : Math.Min(1.0, (double)Math.Min(own, other) / r.HarmonyBegin);
            return 1.0 + (r.HarmonyBase + r.HarmonyRise * Math.Min(Realm(own), Realm(other)) / (QebCvMath.Majors - 1.0)) * Close(r, own, other) * begun;
        }
        /// <summary>The harmony as it enters durability. An equal or weaker attacker's harm is divided by the durability to the power DurabilityExp (QebCvMath.Ratio); this root makes the gain there the harmony itself, not more.</summary>
        public static double Guard(QebCvRules cv, double harmony) { return cv.DurabilityExp <= 1 ? harmony : Math.Pow(harmony, 1.0 / cv.DurabilityExp); }
        /// <summary>1 while the other path is at most HarmonyFree steps behind, falling to 0 over HarmonyFade steps more.</summary>
        public static double Close(QebBodyRules r, int own, int other)
        {
            int lag = Math.Max(0, QebCvMath.Clamp(own) - QebCvMath.Clamp(other));
            return r.HarmonyFade <= 0 ? (lag <= r.HarmonyFree ? 1.0 : 0.0) : Between(1.0 - (lag - r.HarmonyFree) / (double)r.HarmonyFade, 0, 1);
        }

        /// <summary>A packet with no element: heat, cold, electricity, acid, light, disintegration, the mind, poison and the rest are never driven by a body.
        /// The attribute names are those of the game (XRL.World.Damage.Is*Damage, DamageTypes.xml, the TakeDamage calls; decompile of 2.0.213.26).</summary>
        public static bool Physical(IList<string> attributes)
        {
            if (attributes == null) return true;
            for (int i = 0; i < attributes.Count; i++)
                switch (attributes[i])
                {
                    case "Fire": case "Heat": case "Steam": case "Cold": case "Ice": case "Freeze":
                    case "Electric": case "Electrical": case "Electricity": case "Lightning": case "Shock": case "Acid":
                    case "Light": case "Laser": case "Radiant": case "Disintegrate": case "Disintegration": case "Void": case "Plasma":
                    case "Mental": case "Psionic": case "Soul": case "Illusion": case "Dream": case "Poison": case "Asphyxiation": case "Gas":
                    case "Cosmic": case "Umbral": case "Normality": case "Drain": case "Metabolic":
                    case "Explosion": case "Explosive": case "Explosives": case "Concussion":
                    case "PseudoThrown": case "reflected": case "Bleeding":
                        return false;
                }
            return true;
        }

        // ------------------------------------------------------------------ benefits, arts, doses
        public static QebBodyArtValues Art(string spec, int grade, int realm, int baseTurns)
        {
            var v = new QebBodyArtValues { Turns = baseTurns };
            switch (spec)
            {
                case "bulwark": v.AV = 2 + grade + realm / 3; v.Turns = baseTurns + grade; break;
                case "titan": v.Strength = Math.Min(8, 2 + grade + realm / 2); v.Turns = baseTurns + grade; break;
                case "undying": v.HealPct = 2 + grade / 2.0; break;
                case "fleet": v.Move = 30 + 10 * grade; v.DV = 2 + grade; break;
                case "furnace": v.Resist = 15 + 5 * grade; v.AV = 1; break;
                case "tortoise": v.AV = 5 + 2 * grade + realm / 3; v.Move = -60; v.Turns = baseTurns + grade; break;      // v1.2.0: twice the armour of a rooted stance, and hardly a step
                case "stamp": v.Save = 14 + 2 * grade + realm; break;
                case "seal": v.HealNow = 10 + 2 * grade; break;
                case "eel": v.DV = 4 + 2 * grade; break;
                case "bellows": v.Reach = 1 + grade / 2; break;
            }
            return v;
        }
        /// <summary>Hit points knit this turn; the fraction is carried.</summary>
        public static int Regen(QebBodyRules r, int maxHp, int realm, double specMult, ref double carry)
        {
            carry += r.RegenFrac * realm * specMult * Math.Max(0, maxHp);
            if (!(carry >= 0) || carry > 1e9) carry = 0;
            int n = (int)carry; carry -= n; return n;
        }
        /// <summary>A dose is taken only when at least DoseFit of it has room.</summary>
        public static bool Fits(QebBodyRules r, double dose, double room) { return dose > 0 && room + 1e-9 >= dose * r.DoseFit; }
    }
}
