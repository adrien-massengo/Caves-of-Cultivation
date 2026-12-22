using System.Collections.Generic; using System.Runtime.CompilerServices; using XRL; using XRL.World;
namespace QudEvolutionBenchmark
{
    // Unsaved state of one creature. The game pools GameObject instances and uses them again for other creatures (GameObject.Pool), so an entry
    // belongs to the instance AND its BaseID (reset by the pool, unique within a game) AND the running game; anything else starts clean.
    public sealed class QebPerCreature<T> where T : class, new()
    {
        sealed class Slot { public XRLGame Game; public int Base; public T Value; }
        ConditionalWeakTable<GameObject, Slot> table = new ConditionalWeakTable<GameObject, Slot>();
        static readonly ConditionalWeakTable<GameObject, Slot>.CreateValueCallback make = _ => new Slot();
        public T Of(GameObject o)
        {
            var s = table.GetValue(o, make); int id = o.BaseID;
            if (s.Value == null || s.Base != id || s.Game != The.Game) { s.Game = The.Game; s.Base = id; s.Value = new T(); }
            return s.Value;
        }
        // Reads only: never gives the creature an id.
        public bool Try(GameObject o, out T value)
        {
            Slot s; value = o != null && table.TryGetValue(o, out s) && s.Base == o._BaseID && s.Game == The.Game ? s.Value : null;
            return value != null;
        }
        public void Clear() { table = new ConditionalWeakTable<GameObject, Slot>(); }
    }

    // The same rule for the small tables that one organ or Domain keeps about its targets: a value belongs to the instance and its BaseID.
    public sealed class QebTargets<V>
    {
        readonly Dictionary<GameObject, KeyValuePair<int, V>> d = new Dictionary<GameObject, KeyValuePair<int, V>>();
        public int Count { get { return d.Count; } }
        public Dictionary<GameObject, KeyValuePair<int, V>>.KeyCollection Keys { get { return d.Keys; } }
        public bool TryGetValue(GameObject o, out V v)
        {
            KeyValuePair<int, V> e; bool ok = d.TryGetValue(o, out e) && e.Key == o._BaseID; v = ok ? e.Value : default(V); return ok;
        }
        public bool ContainsKey(GameObject o) { V v; return TryGetValue(o, out v); }
        public V this[GameObject o] { set { d[o] = new KeyValuePair<int, V>(o.BaseID, value); } }
        public void Remove(GameObject o) { d.Remove(o); }
        public void Clear() { d.Clear(); }
    }
}
