// v0.9.7: what a new Monster player is told (docs/v097_great_overhaul/MEASUREMENTS.md, F18). A first window like the cultivator's, and one message when the level for an evolution is reached.
// Nothing is saved but one game state; no part gets a new field.
using System;
using System.Collections.Generic;
using System.Linq;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static class QebMonsterGuide
    {
        const string KTold = "QebMonsterGuideTold";

        /// <summary>A Monster at its very beginning that has not seen the first window.</summary>
        public static bool Due(GameObject p)
        {
            return p != null && p.IsPlayer() && The.Game != null && p.GetGenotype() == "qeb.genotype.monster" && p.GetIntProperty("QebRank") == 0
                && p.Stat("Level") == 1 && p.Stat("XP") == 0 && !The.Game.GetBooleanGameState(KTold);
        }

        static List<int> Levels(string form) { return Catalog.EdgesFrom(form).Select(e => Catalog.N(e, "Level")).ToList(); }

        public static string FirstText(string form)
        {
            var l = Levels(form); if (l.Count == 0) return null;
            return "{{W|The path of a Monster}}\n\nYou grow by evolving. Gain experience, and at level {{W|" + l.Min() + "}} your body can change for the first time. " + l.Count + " paths lie open to you, and the choice is permanent.\n\n"
                + "Open your character screen and turn to the {{W|Evolution}} page. It shows every path and what it still asks of you.\n\n"
                + "After an evolution you begin again at level 1. What your levels have given you stays yours, and your attributes rise for good.\n\n"
                + "Cultivators walk this world too. In a fight with them each evolution counts as one realm.";
        }

        public static void Begin(GameObject p)
        {
            try
            {
                if (!Due(p) || p.CurrentCell == null || p.CurrentZone.IsWorldMap()) return;
                The.Game.SetBooleanGameState(KTold, true);
                string text = FirstText(p.GetPart<QebEvolutionPart>().FormId); if (text != null) Popup.Show(text);
            }
            catch (Exception x) { MetricsManager.LogError("QebMonsterGuide.Begin: " + x); }
        }

        /// <summary>After a level: the one message, exactly at the level the next evolution asks for. Other requirements may be missing; the page names them.</summary>
        public static void Grown(GameObject p, string form, int level)
        {
            try
            {
                if (p == null || !p.IsPlayer() || !Levels(form).Contains(level)) return;
                QebCv.Say("{{Y|Level " + level + " is enough for your next evolution.}} The Evolution page of your character screen shows your paths and what each still asks of you.");
            }
            catch (Exception x) { MetricsManager.LogError("QebMonsterGuide.Grown: " + x); }
        }
    }
}
