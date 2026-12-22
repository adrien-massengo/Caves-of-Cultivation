// QebMechanicsBoon.cs - v0.5.0 M7f (DL-23): reserves that a technique row states it spends for a boon, and the
// Auspice gain of the kirin's helping techniques.
//
// Found by the row review of milestone M7e: 60 rows state "Spend 1 Auspice for 2 more cells", "Spend all Portent for
// +5% damage per point", "spend 1 Pearl Charge: +1 cone length and +25% damage" and the like in a row parameter named
// after the reserve (auspice, portent, pearl, charge, drops, edge), and 13 rows state an `auspice_gain`. No code read
// those parameters: the reserves were shown, capped and (for Portent) partly fed, and nothing could spend them.
//
// What this file does, and only this:
//   - parses the parameter once per technique into a clause (reserve, cost, and the parts of the boon it recognises);
//   - on an explicit cast (QebMechPhase.Cast) by a creature that holds the cost, arms the clause for that context:
//     numeric reads of the boosted keys of that technique return the boosted value (QebMechParams.At), damage is
//     multiplied (QebMechContext.Scale) and penetration raised (QebMechContext.Pen); the area picker therefore
//     previews the longer reach, because it reads through the same context;
//   - spends the reserve only when the cast commits (QebMechanics.Cast returned >= 0);
//   - "spend all" clauses of ultimates are spent by the law organ at launch (QebLawOrgan.CastUltimate).
// A clause whose boon text holds no recognised part is never armed and never spent (Known == false): the row then
// behaves as before. The recognised parts are listed in impl/M7f-reserves.md together with the rows left unimplemented.
// The player option "OptionQebSpendReserves" (default Yes) turns all spending off; creatures other than the player
// always spend.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using XRL.UI;
using XRL.World;

namespace QudEvolutionBenchmark
{
    public static class QebBoon
    {
        public sealed class Clause
        {
            public string Row = "", Text = ""; public int Cost; public bool All, UpTo;
            public int Reach, Count, PctFlat, PctPer, PenPer, Radius;   // recognised parts (0 = absent)
            public bool Known { get { return Reach > 0 || Count > 0 || PctFlat > 0 || PctPer > 0 || PenPer > 0 || Radius > 0; } }
            // True when the boon text has a second half this file does not apply ("... and embers last twice as long").
            public bool Partial;
        }
        static readonly string[] Rows = { "Auspice", "Portent", "Pearl", "Charge", "Drops", "Edge" };
        static readonly string[] ReachKeys = { "line_length", "length", "range", "reach", "cone_length", "hedge_length" };
        static readonly string[] CountKeys = { "plants", "balls", "springs", "count" };
        static readonly string[] RadiusKeys = { "radius", "consecrated_radius", "pit_radius" };
        static readonly ConcurrentDictionary<QebMechParams, Clause[]> cache = new ConcurrentDictionary<QebMechParams, Clause[]>();
        static readonly Clause[] none = new Clause[0];
        static readonly Regex head = new Regex(@"^\s*spend\s+(all|up to\s+(\d+)|(\d+))[^:]*:\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex pctPer = new Regex(@"\+(\d+)% (?:damage )?(?:per|each)|\+(\d+)% damage each", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex pctFlat = new Regex(@"\+(\d+)% damage(?! per| each)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex reach = new Regex(@"\+(\d+) (?:line length|cone length|hedge length|range|cells)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex count = new Regex(@"\+(\d+) (?:plant|ball|spring)s?(?! per)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex penPer = new Regex(@"\+(\d+) penetration each", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex radius = new Regex(@"radius (\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static Clause[] Of(QebMechTech tech)
        {
            if (tech == null || tech.Params == null) return none;
            Clause[] r; if (cache.TryGetValue(tech.Params, out r)) return r;
            List<Clause> list = null;
            for (int i = 0; i < Rows.Length; i++)
            {
                string v = tech.Params.Str(Rows[i].ToLowerInvariant()); if (v == null) continue;
                var m = head.Match(v); if (!m.Success) continue;
                var c = new Clause { Row = Rows[i], Text = m.Groups[4].Value.Trim() };
                if (m.Groups[1].Value.StartsWith("all", StringComparison.OrdinalIgnoreCase)) c.All = true;
                else if (m.Groups[2].Success) { c.UpTo = true; c.Cost = int.Parse(m.Groups[2].Value); }
                else c.Cost = int.Parse(m.Groups[3].Value);
                string t = c.Text; Match x;
                if ((x = pctPer.Match(t)).Success) c.PctPer = int.Parse(x.Groups[1].Success ? x.Groups[1].Value : x.Groups[2].Value);
                else if ((x = pctFlat.Match(t)).Success) c.PctFlat = int.Parse(x.Groups[1].Value);
                if ((x = reach.Match(t)).Success) c.Reach = int.Parse(x.Groups[1].Value);
                if ((x = count.Match(t)).Success) c.Count = int.Parse(x.Groups[1].Value);
                else if (t.IndexOf("second spring", StringComparison.OrdinalIgnoreCase) >= 0) c.Count = 1;
                if ((x = penPer.Match(t)).Success) c.PenPer = int.Parse(x.Groups[1].Value);
                if (!c.All && (x = radius.Match(t)).Success) c.Radius = int.Parse(x.Groups[1].Value);
                // A per-point clause needs points; a fixed clause must not be read as per-point.
                if (!c.All && !c.UpTo) { if (c.PctPer > 0 && c.PctFlat == 0) { c.PctFlat = c.PctPer; } c.PctPer = 0; c.PenPer = 0; }
                int parts = (c.Reach > 0 ? 1 : 0) + (c.Count > 0 ? 1 : 0) + (c.PctFlat > 0 || c.PctPer > 0 ? 1 : 0) + (c.PenPer > 0 ? 1 : 0) + (c.Radius > 0 ? 1 : 0);
                c.Partial = c.Known && t.IndexOf(" and ", StringComparison.OrdinalIgnoreCase) >= 0 && parts < 2;
                // A boost needs a key of the row to act on; without one that part is dropped (the row keeps its default).
                if (c.Reach > 0 && !Any(tech, ReachKeys)) c.Reach = 0;
                if (c.Count > 0 && !Any(tech, CountKeys)) c.Count = 0;
                if (c.Radius > 0 && !Any(tech, RadiusKeys)) c.Radius = 0;
                (list ?? (list = new List<Clause>(2))).Add(c);
            }
            r = list == null ? none : list.ToArray();
            if (cache.Count < 2048) cache[tech.Params] = r;
            return r;
        }
        static bool Any(QebMechTech tech, string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (tech.Params.Ints(keys[i]) != null) return true;
                for (int k = 0; k < tech.Atoms.Length; k++) { var p = tech.Atoms[k].Params; if (p != null && p.Ints(keys[i]) != null) return true; }
            }
            return false;
        }
        public static bool Enabled(GameObject actor)
        {
            if (actor == null) return false;
            if (!actor.IsPlayer()) return true;
            try { return Options.GetOptionBool("OptionQebSpendReserves"); } catch { return true; }
        }

        // ---------------- the armed clause of the running cast (one technique at a time; nested casts restore) ----------------
        public static QebMechParams Root; static Clause armed; static int points;
        public static void Clear() { Root = null; armed = null; points = 0; }
        static bool Has(string[] keys, string key) { for (int i = 0; i < keys.Length; i++) if ((object)keys[i] == (object)key || keys[i] == key) return true; return false; }
        // Called by QebMechParams.At for a key that the technique holds.
        public static int Adjust(string key, int value)
        {
            var c = armed; if (c == null) return value;
            if (c.Reach > 0 && Has(ReachKeys, key)) return value + c.Reach;
            if (c.Count > 0 && Has(CountKeys, key)) return value + c.Count;
            if (c.Radius > 0 && Has(RadiusKeys, key)) return Math.Max(value, c.Radius);
            return value;
        }
        internal static void Arm(QebMechContext c)
        {
            c.BoonRoot = Root; c.BoonPrev = armed; c.BoonPrevPoints = points; c.Boon = null; c.BoonPct = 0; c.BoonPen = 0; c.BoonArmed = true;
            Root = null; armed = null; points = 0;
            if (c.Phase != QebMechPhase.Cast || c.Family == QebMechFamily.Ultimate || c.Family == QebMechFamily.Domain || !Enabled(c.Actor)) return;
            var cl = Of(c.Tech);
            for (int i = 0; i < cl.Length; i++)
            {
                var k = cl[i]; if (!k.Known || (k.All && k.PctPer <= 0 && k.PenPer <= 0)) continue;
                int have = QebMechanics.CounterGet(c.Actor, k.Row), pts = k.All ? have : k.UpTo ? Math.Min(have, k.Cost) : have >= k.Cost ? k.Cost : 0;
                if (pts <= 0) continue;
                c.Boon = k; armed = k; points = pts; Root = c.Tech.Params; c.BoonPoints = pts;
                c.BoonPct = k.PctFlat + k.PctPer * pts; c.BoonPen = k.PenPer * pts;
                return;   // one clause per cast
            }
        }
        internal static void Disarm(QebMechContext c)
        {
            if (!c.BoonArmed) return;
            Root = c.BoonRoot; armed = c.BoonPrev; points = c.BoonPrevPoints; c.BoonArmed = false; c.Boon = null; c.BoonRoot = null; c.BoonPrev = null;
        }
        // The cast committed: the reserve is paid, and a helping row earns its Auspice.
        internal static void Commit(QebMechContext c)
        {
            var k = c.Boon;
            if (k != null && c.BoonPoints > 0 && QebMechanics.CounterSpend(c.Actor, k.Row, c.BoonPoints))
            {
                string say = "You spend " + c.BoonPoints + " " + k.Row + ": " + k.Text + ".";
                if (c.Actor.IsPlayer()) c.Message = c.Message == null ? c.Label + ". " + say : c.Message + " " + say;
            }
            string g = c.Tech.Params.Str("auspice_gain");
            if (g != null && c.Phase == QebMechPhase.Cast)
            {
                int amt = 0, i = 0; while (i < g.Length && (g[i] < '0' || g[i] > '9')) i++;
                while (i < g.Length && g[i] >= '0' && g[i] <= '9') amt = amt * 10 + (g[i++] - '0');
                bool needsAlly = g.IndexOf("ally", StringComparison.OrdinalIgnoreCase) >= 0;
                bool helped = false;
                for (int f = 0; f < c.Friends.Count && !helped; f++) { var o = c.Friends[f]; if (o != null && o != c.Actor && ApexCombat.Alive(o)) helped = true; }
                if (amt > 0 && (helped || !needsAlly)) QebMechanics.CounterAdd(c.Actor, "Auspice", Math.Min(3, amt));
            }
        }
        // Ultimates ("spend all: +4% damage per Auspice spent"): every such reserve the creature holds is paid at launch.
        // Returns the damage percent to add (0 when nothing was held or the option is off).
        public static int SpendAllPct(GameObject actor, QebMechTech tech, out string said)
        {
            said = null; if (tech == null || !Enabled(actor)) return 0;
            var cl = Of(tech); int pct = 0;
            for (int i = 0; i < cl.Length; i++)
            {
                var k = cl[i]; if (!k.All || k.PctPer <= 0) continue;
                int have = QebMechanics.CounterGet(actor, k.Row); if (have <= 0 || !QebMechanics.CounterSpend(actor, k.Row, have)) continue;
                pct += k.PctPer * have; said = (said == null ? "" : said + " ") + "You spend " + have + " " + k.Row + " (+" + (k.PctPer * have) + "% damage).";
            }
            return pct;
        }
        // For the technique description: the boon of this row that is not active in this version, or null.
        public static string Inactive(QebMechTech tech)
        {
            var cl = Of(tech); string s = null;
            for (int i = 0; i < cl.Length; i++)
            {
                var k = cl[i];
                // A "spend all" clause is paid at an ultimate's launch for its damage percent only.
                bool dead = !k.Known || (k.All && k.PctPer <= 0 && k.PenPer <= 0);
                if (dead) s = (s == null ? "" : s + " ") + "(The " + k.Row + " boon of this technique is not active in this version.)";
                else if (k.Partial) s = (s == null ? "" : s + " ") + "(Only part of the " + k.Row + " boon is active in this version: " + Parts(k) + ".)";
            }
            return s;
        }
        public static string Parts(Clause k)
        {
            string s = "";
            if (k.Reach > 0) s += (s == "" ? "" : ", ") + "+" + k.Reach + " reach";
            if (k.Count > 0) s += (s == "" ? "" : ", ") + "+" + k.Count + " summoned";
            if (k.PctFlat > 0) s += (s == "" ? "" : ", ") + "+" + k.PctFlat + "% damage";
            if (k.PctPer > 0) s += (s == "" ? "" : ", ") + "+" + k.PctPer + "% damage per point";
            if (k.PenPer > 0) s += (s == "" ? "" : ", ") + "+" + k.PenPer + " penetration per point";
            if (k.Radius > 0) s += (s == "" ? "" : ", ") + "radius " + k.Radius;
            return s == "" ? "none" : s;
        }
    }
}
