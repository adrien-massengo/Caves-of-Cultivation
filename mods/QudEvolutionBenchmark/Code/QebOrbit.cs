// v0.9.5 Orbit methods: the sustained techniques that give a cultivator more places of the kind "Floating Nearby" (Mortal 1, Earth 2, Sky 3, Heaven 4; only the best one counts).
// Nothing new is saved: which technique is in the loadout is in QebMartial, and the places are ordinary body parts of the game that carry a manager name, as the arms of a
// helping-hands harness do (decompile of 2.0.213.26: BodyPart.Manager is written with the body; BodyPart.RemovePart puts what was worn there back into the pack).
using System;
using System.Collections.Generic;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static class QebOrbit
    {
        public const string Manager = "QebOrbit", Slot = "Floating Nearby";

        /// <summary>The orbit method that counts for this creature now, or null: in the loadout, its realm reached, the option on.</summary>
        public static QebMaTech Best(GameObject o)
        {
            var mart = QebMa.Peek(o); if (mart == null || !QebMa.Enabled()) return null;
            var cv = o.GetPart<QebCultivation>(); if (cv == null || !cv.Started) return null;
            QebMaTech best = null;
            foreach (var id in mart.SlotIds()) { var t = QebMa.Model.Tech(id); if (t != null && t.Sustained && t.G.MinMajor <= cv.Major && (best == null || t.Grade > best.Grade)) best = t; }
            return best;
        }
        public static List<BodyPart> Places(GameObject o) { var l = new List<BodyPart>(); if (o != null && o.Body != null && o.Body.GetBody() != null) o.Body.GetPartsByManager(Manager, l); return l; }

        /// <summary>What must not be taken off by force: it perishes then (Symbiotic Firefly, Luminous Mote), it is cursed (Cyclopean Prism), or it grows there. Its place stays until it is gone.</summary>
        static bool Clings(BodyPart p) { var x = p.Equipped; return x != null && (x.HasPart<DestroyOnUnequip>() || x.HasPart<Cursed>() || x.IsNatural()); }

        /// <summary>Brings the extra places to the number the loadout asks for. Doing it twice changes nothing. A place that goes gives back what it held; empty ones go first.</summary>
        public static void Sync(GameObject o)
        {
            try
            {
                if (QebMa.Peek(o) == null || o.Body == null || o.Body.GetBody() == null) return;
                int want = QebMaMath.OrbitPlaces(Best(o)); var have = Places(o); if (have.Count == want) return;
                var root = o.Body.GetBody(); int was = have.Count; var back = new List<string>();
                for (int n = was; n < want; n++) root.AddPartAt(Slot, Manager: Manager, Extrinsic: true, InsertAfter: Slot, OrInsertBefore: (string)null);
                while (have.Count > want)
                {
                    int i = have.FindLastIndex(p => p.Equipped == null); if (i < 0) i = have.FindLastIndex(p => !Clings(p)); if (i < 0) break;
                    var held = have[i].Equipped; o.Body.RemovePart(have[i]); have.RemoveAt(i);
                    if (held != null && held.IsValid() && held.InInventory == o) back.Add(held.GetDisplayName(Stripped: true, Single: true));
                }
                int now = Math.Max(want, have.Count); if (!o.IsPlayer() || now == was) return;
                XRL.Messages.MessageQueue.AddPlayerMessage(now == 0 ? "{{y|No orbit method adds a place for floating things now.}}" : now > want ? "{{y|" + Kept(now - want) + "}}" : "{{C|Your orbit method now gives " + want + (want == 1 ? " more place" : " more places") + " for things that float around you.}}");
                if (back.Count > 0) XRL.Messages.MessageQueue.AddPlayerMessage("{{y|Back in your pack: " + string.Join(", ", back) + ".}}");
            }
            catch (Exception x) { MetricsManager.LogError("QebOrbit.Sync: " + x); }
        }

        static string Kept(int n) { return (n == 1 ? "One floating thing keeps its place" : n + " floating things keep their places") + (n == 1 ? ": it would perish or cannot be taken off. The place goes when the thing is gone." : ": they would perish or cannot be taken off. The places go when the things are gone."); }
        /// <summary>After a method was taken out of the loadout: says why a place is still there. Quiet when none is kept.</summary>
        public static void Tell(GameObject o) { if (o == null || !o.IsPlayer()) return; int n = Places(o).Count - QebMaMath.OrbitPlaces(Best(o)); if (n > 0) XRL.Messages.MessageQueue.AddPlayerMessage("{{y|" + Kept(n) + "}}"); }

        /// <summary>What an orbit method does for this creature, in one or two sentences.</summary>
        public static string State(GameObject o, QebMaTech t)
        {
            var cv = o.GetPart<QebCultivation>(); var mart = QebMa.Peek(o); int n = QebMaMath.OrbitPlaces(t); var best = Best(o);
            string s = "\n{{W|For you now}}: " + n + (n == 1 ? " more place" : " more places") + " for things that float around you (" + Slot + ").\n";
            if (mart == null || !mart.Knows(t.Id)) return s + "{{y|Needs the " + QebCvMath.RealmNames[t.G.MinMajor] + " realm to use.}}\n";
            if (cv == null || cv.Major < t.G.MinMajor) return s + "{{r|It does nothing until you reach the " + QebCvMath.RealmNames[t.G.MinMajor] + " realm.}}\n";
            if (!mart.Equipped(t.Id)) return s + "{{y|It works while it is in your loadout.}}\n";
            return s + (best == t ? "{{g|It is at work.}}\n" : best == null ? "{{r|It is not at work now.}}\n" : "{{y|It rests: " + best.Name + " is at work and gives more.}}\n");
        }
    }
}
