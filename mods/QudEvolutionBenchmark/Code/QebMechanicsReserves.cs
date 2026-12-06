// QebMechanicsReserves.cs - v0.5.0 M7g (DL-24): the innate gain rules of the kirin's and the dragon's reserves.
//
// Found by the save and reload run sav-b2: after loading, a kirin held one more Auspice and one more Portent. Cause:
// the innate rows "Auspice of the Omen-Beast", "Portent of the Captured Omen" and the dragon's Pearl row are passive
// `counter` rows, and the counter handler added 1 every time passives were applied (creation, evolution, the first
// turn after a load). That accident was also the only innate source of those reserves: the gain rules the rows state
// were not implemented. The handler no longer adds in the passive phase, and this file implements the stated rules:
//
//   Kirin, Primary and Holy   +1 Auspice at the end of every 8th consecutive turn (6th on Holy) in which the kirin
//                             harmed no creature that was not hostile to it; such a harm costs 2 Auspice (once per
//                             turn) and restarts the count; +1 per kill of a hostile creature that is not trifling.
//   Kirin, Demonic rank 2+    Auspice held converts 1:1 into Portent and is no longer gained; +1 Portent at the end of
//                             a turn in which it dealt harm (+1 more when a non-hostile was harmed, at most +2);
//                             +1 per kill; -1 per 6 turns without harm.
//   Dragon                    +1 Pearl per landed natural-weapon hit (at most 1 per turn); +1 per kill of a creature
//                             that is not trifling.
// Not implemented (stated by the rows): the plant-destruction loss of Auspice, the Demonic "path hunger event",
// Ravenous (no natural regeneration at full Portent), and the caps "3 + stage" (the kernel caps stay 5 / 5 / 10).
// The helping gain of Auspice is in QebMechanicsBoon.cs (auspice_gain).
//
// State: int properties on the creature (the kernel's storage pattern for counters), so it is saved with it and no
// serialized class changes shape. Called from QebKillWatch (an effect every organ owner already carries).
using System;
using XRL.World;

namespace QudEvolutionBenchmark
{
    public static class QebReserves
    {
        public const string PCalm = "qeb.res.calm", PQuiet = "qeb.res.quiet", PWrong = "qeb.res.wrong", PHarm = "qeb.res.harm", PHit = "qeb.res.hit";
        public const int CalmTurns = 8, CalmTurnsHoly = 6, QuietTurns = 6;
        static string Lineage(GameObject o) { string l = QebMx.LineageOf(o); return l == "kirin" || l == "draconic" ? l : null; }
        static string Alignment(GameObject o) { var q = o.GetPart<XRL.World.Parts.QebEvolutionPart>(); return q == null ? "" : q.CurrentAlignment ?? ""; }
        public static bool DemonicKirin(GameObject o) { return Alignment(o) == "Demonic" && o.GetIntProperty("QebRank") >= 2; }
        static void Say(GameObject o, string row, int was)
        {
            int now = QebMechanics.CounterGet(o, row); if (now == was || !o.IsPlayer()) return;
            ApexCombat.Note(o, (now > was ? "You gain " + (now - was) : "You lose " + (was - now)) + " " + row + " (" + now + " of " + QebMechanics.CounterCap(row) + ").");
        }
        static void Add(GameObject o, string row, int n) { int was = QebMechanics.CounterGet(o, row); QebMechanics.CounterAdd(o, row, n); Say(o, row, was); }
        static void Set(GameObject o, string key, int v) { if (v <= 0) o.RemoveIntProperty(key); else o.SetIntProperty(key, v); }

        // The creature is about to deal damage as the attacker (AttackerDealingDamageEvent, before the damage).
        public static void NoteDamage(GameObject o, GameObject victim, GameObject weapon, bool projectile, int amount)
        {
            if (o == null || victim == null || victim == o || amount <= 0 || victim.Brain == null) return;
            string l = Lineage(o); if (l == null) return;
            if (l == "kirin")
            {
                o.SetIntProperty(PHarm, 1);
                if (!victim.IsHostileTowards(o)) o.SetIntProperty(PWrong, 1);
            }
            else if (weapon != null && !projectile && weapon.IsNatural() && o.GetIntProperty(PHit, 0) == 0)
            {
                o.SetIntProperty(PHit, 1); Add(o, "Pearl", 1);
            }
        }
        public static void NoteKill(GameObject o, GameObject dying)
        {
            if (o == null || dying == null || dying == o || dying.Brain == null || dying.IsTrifling) return;
            string l = Lineage(o); if (l == null) return;
            if (l == "draconic") { Add(o, "Pearl", 1); return; }
            if (DemonicKirin(o)) { Add(o, "Portent", 1); return; }
            bool hostile; try { hostile = dying.IsHostileTowards(o); } catch { hostile = false; }
            if (hostile) Add(o, "Auspice", 1);
        }
        // End of the creature's turn (EndTurnEvent).
        public static void EndTurn(GameObject o)
        {
            if (o == null) return; string l = Lineage(o); if (l == null) return;
            if (l == "draconic") { if (o.GetIntProperty(PHit, 0) != 0) o.RemoveIntProperty(PHit); return; }
            bool wrong = o.GetIntProperty(PWrong, 0) != 0, harm = o.GetIntProperty(PHarm, 0) != 0;
            if (wrong) o.RemoveIntProperty(PWrong); if (harm) o.RemoveIntProperty(PHarm);
            if (DemonicKirin(o))
            {
                int held = QebMechanics.CounterGet(o, "Auspice");
                if (held > 0) { int was = QebMechanics.CounterGet(o, "Portent"); QebMechanics.CounterAdd(o, "Auspice", -held); QebMechanics.CounterAdd(o, "Portent", held); Say(o, "Portent", was); }
                if (o.GetIntProperty(PCalm, 0) != 0) o.RemoveIntProperty(PCalm);
                if (harm) { Add(o, "Portent", wrong ? 2 : 1); Set(o, PQuiet, 0); }
                else
                {
                    int quiet = o.GetIntProperty(PQuiet, 0) + 1;
                    if (quiet >= QuietTurns) { Add(o, "Portent", -1); quiet = 0; }
                    Set(o, PQuiet, quiet);
                }
                return;
            }
            if (wrong) { Add(o, "Auspice", -2); Set(o, PCalm, 0); return; }
            int calm = o.GetIntProperty(PCalm, 0) + 1;
            if (calm >= (Alignment(o) == "Holy" ? CalmTurnsHoly : CalmTurns)) { Add(o, "Auspice", 1); calm = 0; }
            Set(o, PCalm, calm);
        }
    }
}
