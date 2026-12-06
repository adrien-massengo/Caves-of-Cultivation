using System;
using System.Collections.Generic;
using System.Linq;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    // Narrow supported transition: naked, intact wisp -> golem. Body.Rebuild has
    // destructive gear/cybernetics fallbacks, so never ask it to handle possessions.
    public static class QebBodyAdapter
    {
        public sealed class Snapshot
        {
            public GameObject Actor;
            public Body Body;
            public string Anatomy;
            public string Target;
            public Inventory Inventory;
            public List<GameObject> Items;
            public Dictionary<string, GameObject> Natural;
            public Dictionary<BodyPart, GameObject> Equipment;
            public Dictionary<BodyPart, GameObject> Cybernetics;
            public Dictionary<GameObject, int> Counts;
            public Dictionary<GameObject, string> Blueprints;
            public Dictionary<Inventory, List<GameObject>> Containers;
            public bool Changed;
        }

        static Dictionary<string, BodyPart> Slots(Body body)
        {
            var ordinals = new Dictionary<string, int>();
            var result = new Dictionary<string, BodyPart>();
            foreach (var part in body.GetParts())
            {
                string basis = part.Type + ":" + part.Laterality;
                int ordinal; ordinals.TryGetValue(basis, out ordinal); ordinals[basis] = ordinal + 1;
                result.Add(basis + ":" + ordinal, part);
            }
            return result;
        }

        static void SafeNaked(GameObject actor, Body body)
        {
            if (body.GetDismemberedPartCount() != 0) throw new InvalidOperationException("Body change requires an intact body.");
            if (body.GetTopLevelDynamicParts().Count != 0) throw new InvalidOperationException("Remove temporary or extra body parts before changing anatomy.");
            if (body.GetEquippedObjectsExceptNatural().Count != 0 || body.GetParts().Any(p => p.Equipped != null))
                throw new InvalidOperationException("Unequip all worn, wielded, missile and floating equipment before this anatomy change. Items remain in your inventory.");
            if (body.GetParts().Any(p => p.Cybernetics != null)) throw new InvalidOperationException("Installed cybernetics block this anatomy change.");
            var mutations = actor.GetPart<Mutations>();
            if (mutations != null && mutations.MutationList.Any(m => m.AffectsBodyParts() || m.GeneratesEquipment()))
                throw new InvalidOperationException("A body-altering or equipment-generating mutation blocks this anatomy change.");
        }

        public static Snapshot Preflight(GameObject actor, string targetAnatomy)
        {
            var body = actor.GetPart<Body>();
            if (body == null) throw new InvalidOperationException("Body missing.");
            var inventory = actor.GetPart<Inventory>();
            if (inventory == null) throw new InvalidOperationException("Inventory missing.");
            // Lookup throws before any actor change if the registered target is absent.
            Anatomies.GetAnatomyOrFail(targetAnatomy);
            bool changes = body.Anatomy != targetAnatomy;
            if (changes && (body.Anatomy != "qeb.body.wisp" || targetAnatomy != "qeb.body.golem"))
                throw new InvalidOperationException("Unsupported anatomy change: " + body.Anatomy + " -> " + targetAnatomy);
            if (changes) SafeNaked(actor, body);
            var snapshot = new Snapshot { Actor = actor, Body = body, Anatomy = body.Anatomy, Target = targetAnatomy,
                Inventory = inventory, Items = new List<GameObject>(inventory.GetObjectsDirect()),
                Natural = Slots(body).ToDictionary(k => k.Key, k => k.Value.DefaultBehavior),
                Equipment = changes ? null : body.GetParts().ToDictionary(part => part, part => part.Equipped),
                Cybernetics = changes ? null : body.GetParts().ToDictionary(part => part, part => part.Cybernetics),
                Counts = new Dictionary<GameObject, int>(), Blueprints = new Dictionary<GameObject, string>(),
                Containers = new Dictionary<Inventory, List<GameObject>>() };
            CaptureContainer(inventory, snapshot);
            foreach (var item in body.GetEquippedObjectsExceptNatural()) CaptureItem(item, snapshot);
            return snapshot;
        }

        // Record nested contents too: an unchanged outer bag is not proof that its
        // original stack or contents survived a callback. Never transfer or split.
        static void CaptureContainer(Inventory inventory, Snapshot snapshot)
        {
            if (snapshot.Containers.ContainsKey(inventory)) return;
            var items = new List<GameObject>(inventory.GetObjectsDirect());
            snapshot.Containers.Add(inventory, items);
            foreach (var item in items) CaptureItem(item, snapshot);
        }
        static void CaptureItem(GameObject item, Snapshot snapshot)
        {
            if (snapshot.Counts.ContainsKey(item)) return;
            snapshot.Counts.Add(item, item.Count); snapshot.Blueprints.Add(item, item.Blueprint);
            var contents = item.GetPart<Inventory>();
            if (contents != null) CaptureContainer(contents, snapshot);
        }

        static void CheckInventory(GameObject actor, Snapshot snapshot)
        {
            if (!ReferenceEquals(actor, snapshot.Actor) || !ReferenceEquals(actor.GetPart<Body>(), snapshot.Body) || !ReferenceEquals(actor.GetPart<Inventory>(), snapshot.Inventory))
                throw new InvalidOperationException("Actor, body or inventory identity changed.");
            var current = snapshot.Inventory.GetObjectsDirect();
            if (current.Count != snapshot.Items.Count || snapshot.Items.Any(item => !current.Any(now => ReferenceEquals(now, item))))
                throw new InvalidOperationException("Inventory identity/count invariant failed during anatomy change.");
            foreach (var container in snapshot.Containers)
            {
                var items = container.Key.GetObjectsDirect();
                if (items.Count != container.Value.Count || container.Value.Any(item => !items.Contains(item) || item.InInventory != container.Key.ParentObject))
                    throw new InvalidOperationException("Inventory contents or ownership changed during evolution.");
            }
            if (snapshot.Counts.Any(item => !GameObject.Validate(item.Key) || item.Key.IsInGraveyard() || item.Key.Count != item.Value || item.Key.Blueprint != snapshot.Blueprints[item.Key]))
                throw new InvalidOperationException("Possession identity, stack or blueprint changed during evolution.");
        }

        static void RestoreNatural(Body body, Snapshot snapshot)
        {
            var slots = Slots(body);
            foreach (var pair in snapshot.Natural)
            {
                BodyPart slot;
                if (!slots.TryGetValue(pair.Key, out slot)) throw new InvalidOperationException("Natural attack slot missing: " + pair.Key);
                slot.DefaultBehavior = pair.Value;
                if (!ReferenceEquals(slot.DefaultBehavior, pair.Value)) throw new InvalidOperationException("Natural attack identity failed: " + pair.Key);
            }
        }

        public static void Apply(GameObject actor, string targetAnatomy, Snapshot snapshot)
        {
            CheckInventory(actor, snapshot);
            if (targetAnatomy != snapshot.Target || snapshot.Body.Anatomy != snapshot.Anatomy) throw new InvalidOperationException("Stale anatomy transaction.");
            if (snapshot.Anatomy == targetAnatomy) return;
            SafeNaked(actor, snapshot.Body);
            // Mark before Rebuild so coordinator invokes Restore even if it throws midway.
            snapshot.Changed = true;
            if (!snapshot.Body.Rebuild(targetAnatomy) || snapshot.Body.Anatomy != targetAnatomy) throw new InvalidOperationException("Anatomy rebuild failed.");
            RestoreNatural(snapshot.Body, snapshot);
            SafeNaked(actor, snapshot.Body);
            CheckInventory(actor, snapshot);
        }

        public static void Restore(GameObject actor, Snapshot snapshot)
        {
            if (!snapshot.Changed) { ValidateRestored(actor, snapshot); return; }
            CheckInventory(actor, snapshot);
            // Never force-remove new gear added by another mod's rebuild callbacks.
            SafeNaked(actor, snapshot.Body);
            if (!snapshot.Body.Rebuild(snapshot.Anatomy) || snapshot.Body.Anatomy != snapshot.Anatomy) throw new InvalidOperationException("Original anatomy restore failed; reload the pre-evolution save.");
            RestoreNatural(snapshot.Body, snapshot);
            ValidateRestored(actor, snapshot);
            snapshot.Changed = false;
        }

        static void CheckNatural(Snapshot snapshot, bool restored)
        {
            var slots = Slots(snapshot.Body);
            if ((restored || snapshot.Anatomy == snapshot.Target) && slots.Count != snapshot.Natural.Count)
                throw new InvalidOperationException("Body slot count changed.");
            foreach (var pair in snapshot.Natural)
            {
                BodyPart slot;
                if (!slots.TryGetValue(pair.Key, out slot) || !ReferenceEquals(slot.DefaultBehavior, pair.Value)
                    || (pair.Value != null && (!GameObject.Validate(pair.Value) || pair.Value.IsInGraveyard())))
                    throw new InvalidOperationException("Natural attack/slot identity changed: " + pair.Key);
            }
            if (snapshot.Equipment != null && snapshot.Equipment.Any(slot => !slots.Values.Contains(slot.Key) || !ReferenceEquals(slot.Key.Equipped, slot.Value)))
                throw new InvalidOperationException("Equipped item or limb identity changed during evolution callbacks.");
            if (snapshot.Cybernetics != null && snapshot.Cybernetics.Any(slot => !ReferenceEquals(slot.Key.Cybernetics, slot.Value)))
                throw new InvalidOperationException("Cybernetic identity changed during evolution callbacks.");
        }

        // Coordinator calls this again AFTER rank/stat restoration callbacks.
        // If proof fails it keeps RecoveryError and the journal for a safe reload.
        public static void ValidateRestored(GameObject actor, Snapshot snapshot)
        {
            CheckInventory(actor, snapshot);
            if (snapshot.Body.Anatomy != snapshot.Anatomy) throw new InvalidOperationException("Original anatomy not restored.");
            CheckNatural(snapshot, true);
        }

        // Also called after mutation lifecycles, not only immediately after Rebuild.
        public static void Validate(GameObject actor, Snapshot snapshot)
        {
            CheckInventory(actor, snapshot);
            if(snapshot.Body.Anatomy != snapshot.Target)
                throw new InvalidOperationException("Anatomy changed during evolution callbacks.");
            CheckNatural(snapshot, false);
        }
    }
}
