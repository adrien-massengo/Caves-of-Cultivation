// QebMechanicsPour.cs - v0.9.4: the dragon's supports that pour out a banked reserve (Years, Hoard). They gained 1 before.
//
// One rule for all three: hand out first, then pay once for what was really handed out (CounterSpend, all or nothing).
//   counter mode="shed"      (draconic.jiao support)          Years heal the caster; the fewest Years that cover the healing are paid.
//   counter mode="wear"      (draconic.abyss.demonic support) Hoard becomes max HP (percent) and AV for some turns; refused below `hoard_min`.
//   ward    mode="petition"  (draconic.abyss.holy support)    Hoard becomes wards and healing for the caster and the allies in the disc.
using System;
using System.Collections.Generic;
using XRL.World;
using XRL.World.Effects;

namespace QudEvolutionBenchmark
{
    public static class QebPour
    {
        // The fewest units, at most `held`, whose worth reaches `need`.
        static int Fewest(int held, int need, Func<int, int> worth) { int n = need <= 0 ? 0 : 1; while (n > 0 && n < held && worth(n) < need) n++; return Math.Min(n, held); }

        internal static int Shed(QebMechContext c, QebMechAtom a, string row)
        {
            int per = c.Tech.Params.At("heal_per_year", c.Stage, 0), full = QebMechanics.CounterCap(row); if (c.Facts != null) return c.Note("heal", c.Scale(full * per), "most", full);
            int held = QebMechanics.CounterGet(c.Actor, row); if (held <= 0 || per <= 0) return 0;
            int got = QebVital.Heal(c.Actor, c.Actor, c.Scale(held * per)), pay = Fewest(held, got, n => c.Scale(n * per));
            QebMechanics.CounterSpend(c.Actor, row, pay); return pay;
        }

        static int Spend(QebMechContext c) { return Math.Max(1, c.Tech.Params.At("hoard_spend", c.Stage, 10)); }
        static int Purse(QebMechContext c, string row) { return Math.Min(QebMechanics.CounterGet(c.Actor, row), Spend(c)); }
        static int Least(QebMechContext c) { return Math.Max(1, c.Tech.Params.At("hoard_min", c.Stage, 5)); }
        internal static string WearCheck(QebMechContext c, string row)
        {
            int min = Least(c), held = QebMechanics.CounterGet(c.Actor, row);
            return held < min ? "needs " + min + " " + row + " (you hold " + held + ")." : QebMechFx.Find<QebMechHpShift>(c.Actor, c.Tech.Id) != null ? "you already wear your treasure." : null;
        }
        internal static int Wear(QebMechContext c, QebMechAtom a, string row)
        {
            var rp = c.Tech.Params; int each = Math.Max(1, rp.At("max_hp_pct_per_hoard", c.Stage, 1)), av = rp.At("av_per_5_hoard", c.Stage, 1), turns = Math.Max(1, rp.At("turns", c.Stage, 15));
            if (c.Facts != null) return c.Note("spend", Spend(c), "least", Least(c), "hp", Spend(c) * each, "av", Spend(c) * av / 5, "turns", turns);
            if (WearCheck(c, row) != null) return -1; int n = Purse(c, row);
            bool any = QebMechHpShift.Grant(c.Actor, c.Actor, c.Tech.Id, "worn", each, n, n, turns);
            any |= QebMechShift.Grant(c.Actor, c.Actor, c.Tech.Id, "{{Y|clad in drowned wealth}}", "AV", n * av / 5, turns);
            return any && QebMechanics.CounterSpend(c.Actor, row, n) ? n : -1;
        }

        static readonly List<GameObject> askers = new List<GameObject>(16);
        // Each gets the greater of the empty-handed ward and an equal share of 2 per unit, up to the cap, and 1 HP per unit.
        internal static int Petition(QebMechContext c, QebMechAtom a, int cap)
        {
            const string row = "Hoard"; var rp = c.Tech.Params; int bare = rp.At("no_hoard_ward", c.Stage, 8), most = rp.At("ward_cap", c.Stage, 24), turns = Math.Max(1, rp.At("turns", c.Stage, 3)), open = 0, n = 0, healed = 0;
            Func<int, int> pool = h => Math.Min(most, c.Scale(Math.Max(bare, 2 * h / Math.Max(1, open))));
            if (c.Facts != null) return c.Note("spend", Spend(c), "pool", new QebSpan(pool(0), pool(Spend(c))), "turns", turns, "allies", cap - 1);
            askers.Clear(); foreach (var f in QebMx.Friends(c)) if (askers.Count < cap && QebMx.Help(c, f)) { askers.Add(f); if (!f.HasEffect<QebApexWard>()) open++; }
            int purse = Purse(c, row);
            int share = pool(purse), pay = share > pool(0) ? Fewest(purse, share, pool) : 0; bool warded = false;
            foreach (var f in askers)
            {
                if (!c.Charge(QebCharge.Effects)) break;
                bool w = ApexCombat.Ward(c.Actor, f, c.Label, "All", share, turns); int got = purse > 0 ? QebVital.Heal(c.Actor, f, purse) : 0;
                warded |= w; healed = Math.Max(healed, got); if (w || got > 0) n++;
            }
            askers.Clear(); QebMechanics.CounterSpend(c.Actor, row, Math.Max(warded ? pay : 0, healed)); return n;
        }
    }
}
