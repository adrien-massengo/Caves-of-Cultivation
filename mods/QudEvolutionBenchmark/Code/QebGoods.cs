using System;
using System.Collections.Generic;
using XRL.World;

namespace QudEvolutionBenchmark
{
    // Goods as a price or a gift, the one rule for scriptures, manuals, techniques, sects and study: equipped and temporary things never count, a
    // stack is split, all or nothing. (Crafting has its own planned transaction with rollback, QebEcoTx.) Built on every game branch.
    public static class QebGoods
    {
        public static int Count(GameObject p, string bp)
        {
            int n = 0; if (p == null || p.Inventory == null) return 0;
            foreach (var o in p.Inventory.GetObjectsDirect()) if (o != null && o.Blueprint == bp && o.Equipped == null && !o.IsTemporary) n += o.Count;
            return n;
        }
        public static bool Take(GameObject p, string bp, int n)
        {
            if (n <= 0) return true; if (Count(p, bp) < n) return false;
            var list = new List<GameObject>(p.Inventory.GetObjectsDirect());
            foreach (var o in list)
            {
                if (n <= 0) break;
                if (o == null || o.Blueprint != bp || o.Equipped != null || o.IsTemporary) continue;
                int take = Math.Min(n, o.Count);
                if (take < o.Count) o.Count -= take;   // the unpaid rest keeps its object (SplitStack returns the remainder, not the part taken)
                else o.Obliterate();
                n -= take;
            }
            return n <= 0;
        }
        public static string Name(string bp)
        {
            try { var o = GameObject.CreateSample(bp); return o == null ? bp : o.DisplayNameStripped; } catch (Exception) { return bp; }
        }

        /// <summary>Hands over goods that were earned or paid for: into the pack, or at the feet when the pack refuses them. False = not delivered, so nothing may be charged or recorded.</summary>
        public static bool Hand(GameObject to, GameObject o)
        {
            if (to == null || o == null) return false;
            try { if (to.ReceiveObject(o)) return true; } catch (Exception x) { MetricsManager.LogError("QebGoods.Hand: " + x); }
            if (!GameObject.Validate(o) || o.InInventory == to) return true;      // broke after it was stowed or stacked
            if (to.CurrentCell == null) { o.Obliterate(); return false; }
            string what = o.t(); to.CurrentCell.AddObject(o); if (to.IsPlayer()) QebCv.Say("{{y|You cannot take " + what + " into your pack: it lies at your feet.}}"); return true;
        }

        /// <summary>A gift of the start: nothing when it is already carried; false = not given, try again. last: at the feet rather than not at all.</summary>
        public static bool Give(GameObject to, Func<GameObject> make, string bp, bool last)
        {
            if (Count(to, bp) > 0) return true;
            var o = make(); if (o == null || last) return Hand(to, o);
            try { return to.ReceiveObject(o); }
            finally { if (GameObject.Validate(o) && o.InInventory != to && o.Equipped != to) o.Obliterate(); }
        }
    }
}
