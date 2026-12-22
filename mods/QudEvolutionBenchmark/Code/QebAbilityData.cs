using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using XRL;

namespace XRL.World.Parts.Mutation
{
    // All design descriptors come from EvolutionCatalog.xml, never a second graph.
    public static class QebAbilityData
    {
        static Dictionary<string, XmlElement> mutations, abilities;
        static void Load()
        {
            if (QebAbilityData.abilities != null) return;
            var doc = QudEvolutionBenchmark.QebXml.Evolution; var mutations = new Dictionary<string, XmlElement>(); var abilities = new Dictionary<string, XmlElement>();
            foreach (XmlElement e in doc.SelectNodes("/qebEvolution/mutations/mutation")) mutations.Add(e.GetAttribute("Id"), e);
            foreach (XmlElement e in doc.SelectNodes("/qebEvolution/abilities/ability")) abilities.Add(e.GetAttribute("Id"), e);
            if (mutations.Count == 0 || abilities.Count == 0) throw new InvalidOperationException("QEB ability catalog incomplete");
            // Ownership is the source of truth: every ability names an existing owner,
            // every single-ability organ points back to its ability, and every
            // cultivation organ lists exactly the techniques it owns.
            foreach (var pair in abilities)
            {
                string owner = pair.Value.GetAttribute("Owner");
                if (owner != "qeb.part.evolution" && !mutations.ContainsKey(owner)) throw new InvalidOperationException("QEB ability without owner: " + pair.Key);
                if (owner != "qeb.part.evolution" && mutations[owner].GetAttribute("Kind") == "cultivation" && !mutations[owner].GetAttribute("Techniques").Split(',').Contains(pair.Key))
                    throw new InvalidOperationException("QEB technique not listed by its organ: " + pair.Key);
            }
            // Every active organ resolves to exactly its declared owner; menu is separate.
            foreach (var pair in mutations)
            {
                string id = pair.Value.GetAttribute("Ability");
                if (id != "none" && id != "" && (!abilities.ContainsKey(id) || abilities[id].GetAttribute("Owner") != pair.Key))
                    throw new InvalidOperationException("QEB organ/ability ownership mismatch: " + pair.Key);
            }
            QebAbilityData.mutations = mutations; QebAbilityData.abilities = abilities;
        }
        public static XmlElement Mutation(string id) { Load(); return mutations[id]; }
        public static int MutationCount { get { Load(); return mutations.Count; } }
        public static int AbilityCount { get { Load(); return abilities.Count; } }
        public static XmlElement Ability(string id) { Load(); return abilities[id]; }
    }
}
