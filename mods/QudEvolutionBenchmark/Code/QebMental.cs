using System;
using XRL.World;
using XRL.World.Capabilities;

namespace QudEvolutionBenchmark
{
    // v0.5.0 C-11 (ARCHITECTURE 2.2, DL-04, R1 4.3). QEB mental checks go through the native psionic
    // contest Mental.PerformAttack (as Confusion/Sunder Mind/Domination do) instead of
    // Stat.rollMentalAttackPenetrations (1d8 + Ego modifier only, no events). The attacker bonus
    // max(EgoMod, min(E, 2 + 2*stage)) + stage/2 mirrors native max(EgoMod, Level). Native defences stay
    // meaningful: combat MA (4 + MA + Willpower mod), Begin/BeforeMentalDefend vetoes, MentalShield
    // (vetoes TYPE_PSIONIC). Not REFLECTABLE: no MentalMirror semantics. Damage stays separate: the
    // handler only accepts the contest; callers apply their own single damage packet.
    public static class QebMental
    {
        public const string Command = "QebMentalStrike";
        static bool AcceptContest(MentalAttackEvent E) { return true; }
        static readonly Mental.Attack Accept = AcceptContest; // cached: no per-call delegate allocation
        public static int RankCap(int stage) { return 2 + 2 * Math.Max(0, stage); }
        public static int AttackBonus(GameObject actor, int stage, int effectiveRank)
        {
            stage = Math.Max(0, stage);
            return Math.Max(actor == null ? 0 : actor.StatMod("Ego"), Math.Min(Math.Max(1, effectiveRank), RankCap(stage))) + stage / 2;
        }
        // True when the mind is penetrated. Targets without an MA stat (no mind) are never penetrated.
        public static bool Penetrates(GameObject actor, GameObject target, int stage, int effectiveRank)
        {
            if (actor == null || target == null || !GameObject.Validate(target) || target.IsInGraveyard() || !target.HasStat("MA")) return false;
            return Mental.PerformAttack(Accept, actor, target, actor, Command, "1d8", Mental.TYPE_PSIONIC, int.MinValue, int.MinValue, AttackBonus(actor, stage, effectiveRank), 0);
        }
        // Convenience for callers without an organ: stage = form rank, E = 1 (Ego still counts).
        public static bool Penetrates(GameObject actor, GameObject target)
        {
            return Penetrates(actor, target, actor == null ? 0 : Math.Max(0, actor.GetIntProperty("QebRank")), 1);
        }
    }
}
