using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;

// =====================================================================================================================
// v0.9.4 ability texts with numbers from the calculation itself (docs/v094_body_cultivation/TEXT_GUIDE.md).
//
// An Effect text names a number instead of stating it: "Heals {heal} and roots the foe for {root.turns turn}." The value
// comes from a probe: the row's own handlers run with QebMechContext.Facts set, compute what they compute in play and
// report it (QebMechContext.Note) before they touch the world. So a text cannot say anything else than the play does.
//
// Tokens:  {atom.fact} (exact) | {fact} (one atom only) | {range} {radius} {targets} {cooldown} {energy} {angle}
//          {domain.x} on Domain rows | {auspice.x} and the other reserve rows (QebBoon)
//          {x noun} "3 turns", "1 turn" | {x ally/allies} own plural | {+x} always signed | {~x} without its sign
//          [[ ... ]] is left out where a token in it is 0 or absent.
// Values are those of the stage and effective rank given; before the unlock or without a creature (rank 0) those of the first
// useful rank (nearly always 1) at the unlock stage or the previewed one, which the description says. Check(t) lists the mistakes of a text (offline
// validator, tools/qeb/abilities); in play a broken token reads "some" and is logged, never shown raw.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    // An amount: one number, or what a roll can give.
    public struct QebSpan
    {
        public readonly int Low, High;
        public QebSpan(int low, int high) { Low = Math.Min(low, high); High = Math.Max(low, high); }
        public bool Zero { get { return Low == 0 && High == 0; } }
        public override string ToString() { return Low == High ? Low.ToString() : Low + "-" + High; }
    }

    // What the handlers of one row reported: "atom.fact" -> amount.
    public sealed class QebFacts
    {
        public readonly SortedDictionary<string, QebSpan> Values = new SortedDictionary<string, QebSpan>(StringComparer.Ordinal);
        public readonly HashSet<string> Conflicts = new HashSet<string>(StringComparer.Ordinal);   // reported twice with different amounts
        public readonly List<string> Silent = new List<string>();                                  // atoms that ran and reported nothing
        public readonly List<string> Ticks = new List<string>();                                   // the damage per turn of each affliction placed, as a sentence (null = none)
        internal int Notes;
        internal void Add(string atom, object[] pairs)
        {
            Notes++;
            for (int i = 0; i + 1 < pairs.Length; i += 2) Put(atom + "." + pairs[i], pairs[i + 1] is QebSpan ? (QebSpan)pairs[i + 1] : new QebSpan((int)pairs[i + 1], (int)pairs[i + 1]));
        }
        internal void Put(string key, int value) { Put(key, new QebSpan(value, value)); }
        internal void Put(string key, QebSpan v)
        {
            QebSpan old; if (Values.TryGetValue(key, out old) && (old.Low != v.Low || old.High != v.High)) Conflicts.Add(key); else Values[key] = v;
        }
    }

    public static class QebAbilityText
    {
        static readonly ConcurrentDictionary<KeyValuePair<QebMechTech, int>, QebFacts> cache = new ConcurrentDictionary<KeyValuePair<QebMechTech, int>, QebFacts>();
        static readonly ConcurrentDictionary<string, bool> warned = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);
        static int version = -1;

        // ---------------- the numbers of a row ----------------
        public static QebFacts Facts(QebMechTech t, int stage, int e)
        {
            stage = Math.Max(0, Math.Min(5, stage)); e = Math.Max(1, Math.Min(99, e));
            if (version != QebMechanics.Version || cache.Count > 4096) { version = QebMechanics.Version; cache.Clear(); }
            var key = new KeyValuePair<QebMechTech, int>(t, stage * 100 + e); QebFacts f;
            if (!cache.TryGetValue(key, out f)) cache[key] = f = Probe(t, stage, e);
            return f;
        }
        internal static QebMechContext Context(QebMechTech t, int stage, int e)
        {
            string slot = t.Law ? t.Slot : "";
            return new QebMechContext
            {
                Tech = t, Stage = stage, Rank = e, Policy = t.Policy, Terrain = t.Terrain, Facts = new QebFacts(),
                Phase = t.Passive ? QebMechPhase.Passive : slot == "d" ? QebMechPhase.DomainBeat : slot == "u" ? QebMechPhase.UltimateFront : QebMechPhase.Cast,
                Family = t.Passive ? QebMechFamily.Passive : slot == "s" ? QebMechFamily.Signature : slot == "p" ? QebMechFamily.Support : slot == "d" ? QebMechFamily.Domain : slot == "u" ? QebMechFamily.Ultimate : QebMechFamily.Starter
            };
        }
        static QebFacts Probe(QebMechTech t, int stage, int e)
        {
            var c = Context(t, stage, e); var f = c.Facts; t.InheritDamage();
            var p = t.Law ? LawData.ForOrgan(t.Owner) : null; if (p != null && (t.Slot == "d" || t.Slot == "u")) c.Skip = p.Verbs;
            for (int i = 0; i < t.Atoms.Length; i++)
            {
                var a = t.Atoms[i]; var info = a.Info;
                if (info == null || QebMechanics.Skips(c, a, info)) continue;
                if (!info.Has(QebMechFlags.Notes)) { f.Silent.Add(a.Id); continue; }
                c.Atom = a; c.AtomIndex = i; int before = f.Notes;
                try { info.Handler(c, a); } catch (Exception x) { Warn(t.Id + "/" + a.Id, x.Message); }
                if (f.Notes == before) f.Silent.Add(a.Id);
            }
            QebSpan own; int cd = f.Values.TryGetValue(t.Atoms[0].Id + ".cooldown", out own) && own.High > 0 ? own.High : t.CooldownAt(stage);
            f.Put("range", c.Range); f.Put("radius", c.Radius); f.Put("targets", c.Cap); f.Put("cooldown", cd); f.Put("energy", t.Energy); f.Put("angle", t.Angle);
            foreach (var k in QebBoon.Of(t))
            {
                string row = k.Row.ToLowerInvariant() + ".";
                f.Put(row + "cost", k.Cost); f.Put(row + "damage", k.PctFlat); f.Put(row + "each", k.PctPer); f.Put(row + "pen", k.PenPer); f.Put(row + "reach", k.Reach); f.Put(row + "count", k.Count); f.Put(row + "radius", k.Radius);
            }
            if (p != null && t.Slot == "d")
            {
                var d = p.DomainAt(stage, e);
                f.Put("domain.damage", new QebSpan(d.Low, d.High)); f.Put("domain.ground", new QebSpan(QebDomain.Ground(d.Low), QebDomain.Ground(d.High))); f.Put("domain.crossing", new QebSpan(QebDomain.Crossing(d.Low), QebDomain.Crossing(d.High)));
                f.Put("domain.beats", d.Beats); f.Put("domain.radius", d.Radius); f.Put("domain.targets", d.Cap); f.Put("domain.dc", d.DC);
                bool refuge = p.Has("ward") || p.Holy; f.Put("domain.refuge", refuge ? d.Refuge : 0); f.Put("domain.refuge_turns", refuge ? QebDomain.RefugeTurns : 0);
            }
            return f;
        }

        // ---------------- texts ----------------
        public static bool Templated(QebMechTech t) { return t != null && t.Effect != null && (t.Effect.IndexOf('{') >= 0 || t.Effect.IndexOf("[[", StringComparison.Ordinal) >= 0); }
        // The stage and rank whose values a description shows; false = base values (not unlocked, or nobody's ability).
        public static bool Basis(QebMechTech t, ref int stage, ref int e)
        {
            int first = FirstRank(t); bool live = e >= first && stage >= t.Unlock; if (live) return true;
            stage = Math.Max(stage, t.Unlock); if (t.Law && t.Slot == "d") stage = Math.Max(3, stage);
            e = first; return false;
        }
        // The lowest effective rank at which the row does something: a list by rank may begin with zeros ("0,2,2,3,4").
        public static int FirstRank(QebMechTech t)
        {
            int first = Leading(t.Params); foreach (var a in t.Atoms) first = Math.Max(first, Leading(a.Params)); return first;
        }
        static int Leading(QebMechParams p)
        {
            int first = 1; if (p != null) foreach (var k in p.Keys) if (k.EndsWith("_by_rank", StringComparison.Ordinal)) { var v = p.Ints(k); int n = 0; while (v != null && n < v.Length - 1 && v[n] == 0) n++; first = Math.Max(first, n + 1); }
            return first;
        }
        // The Effect text with its numbers, and what they are based on where that is not the creature's present state.
        public static string Effect(QebMechTech t, int stage, int e)
        {
            string text = t.Effect ?? ""; bool live = Basis(t, ref stage, ref e); string harm = Ticks(t, stage, e); if (!Templated(t)) return Join(text, harm);
            string error; text = Join(Fill(text, Facts(t, stage, e), out error), harm);
            if (error != null) Warn(t.Id, error);
            return live ? text : text.TrimEnd() + " (Base values: stage " + stage + ", rank " + e + ".)";
        }
        static string Join(string text, string more) { if (more == "") return text; text = text.TrimEnd(); return text + (text == "" || text.EndsWith(".", StringComparison.Ordinal) ? "" : ".") + (text == "" ? "" : " ") + more; }
        // What the afflictions of a row do to their bearer at each turn, without anybody writing it down; "" when nothing, or
        // when the text says it itself with the tick token.
        public static string Ticks(QebMechTech t, int stage, int e)
        {
            Basis(t, ref stage, ref e); if (t.Effect != null && (t.Effect.IndexOf("{afflict.tick", StringComparison.Ordinal) >= 0 || t.Effect.IndexOf("{tick", StringComparison.Ordinal) >= 0)) return "";
            string s = ""; foreach (var x in Facts(t, stage, e).Ticks) if (x != null && s.IndexOf(x, StringComparison.Ordinal) < 0) s += (s == "" ? "" : " ") + x; return s;
        }
        public static int Cooldown(QebMechTech t, int stage, int e) { return Facts(t, stage, e).Values["cooldown"].High; }

        internal static string Fill(string text, QebFacts f, out string error)
        {
            error = null; var sb = new StringBuilder(text.Length + 32); int i = 0;
            while (i < text.Length)
            {
                int o = text.IndexOf("[[", i, StringComparison.Ordinal);
                if (o < 0) { Tokens(sb, text.Substring(i), f, false, ref error); break; }
                Tokens(sb, text.Substring(i, o - i), f, false, ref error);
                int z = text.IndexOf("]]", o, StringComparison.Ordinal); if (z < 0) { error = error ?? "[[ without ]]"; Tokens(sb, text.Substring(o + 2), f, false, ref error); break; }
                var part = new StringBuilder(); if (Tokens(part, text.Substring(o + 2, z - o - 2), f, true, ref error)) sb.Append(part);
                i = z + 2;
            }
            return sb.ToString();
        }
        // Appends the text with its tokens resolved; false = a token of an optional part has no value here.
        static bool Tokens(StringBuilder sb, string text, QebFacts f, bool optional, ref string error)
        {
            int i = 0; bool all = true;
            while (i < text.Length)
            {
                int o = text.IndexOf('{', i); if (o < 0) { sb.Append(text, i, text.Length - i); break; }
                sb.Append(text, i, o - i); int z = text.IndexOf('}', o); if (z < 0) { error = error ?? "{ without }"; sb.Append("some"); break; }
                string token = text.Substring(o + 1, z - o - 1), why; QebSpan v; i = z + 1;
                char sign = token.Length > 0 && (token[0] == '+' || token[0] == '~') ? token[0] : ' '; if (sign != ' ') token = token.Substring(1);
                int s = token.IndexOf(' '); string noun = s < 0 ? null : token.Substring(s + 1), name = s < 0 ? token : token.Substring(0, s);
                if (!Resolve(f, name, out v, out why)) { if (!optional || why != Absent) error = error ?? "{" + name + "}: " + why; all = false; v = new QebSpan(0, 0); if (!optional) { sb.Append("some"); if (noun != null) Noun(sb.Append(' '), noun, 2); } continue; }
                if (v.Zero) { all = false; if (!optional) error = error ?? "{" + name + "}: 0 here"; }
                if (sign == '~') v = new QebSpan(Math.Abs(v.Low), Math.Abs(v.High)); else if (sign == '+' && v.Low > 0) sb.Append('+');
                sb.Append(v.ToString()); if (noun != null) Noun(sb.Append(' '), noun, v.High);
            }
            return all;
        }
        static void Noun(StringBuilder sb, string noun, int n)
        {
            int k = noun.IndexOf('/'); if (k >= 0) sb.Append(Math.Abs(n) == 1 ? noun.Substring(0, k) : noun.Substring(k + 1));
            else { sb.Append(noun); if (Math.Abs(n) != 1) sb.Append('s'); }
        }
        const string Absent = "no atom of this row reports it";
        static bool Resolve(QebFacts f, string name, out QebSpan v, out string why)
        {
            why = null;
            if (f.Values.TryGetValue(name, out v)) { if (f.Conflicts.Contains(name)) { why = "two atoms report different amounts"; return false; } return true; }
            string hit = null;
            if (name.IndexOf('.') < 0)
                foreach (var kv in f.Values)
                {
                    int dot = kv.Key.LastIndexOf('.'); if (dot < 0 || dot != kv.Key.Length - name.Length - 1 || !kv.Key.EndsWith(name, StringComparison.Ordinal) || Prefixed(kv.Key)) continue;
                    if (hit != null) { why = "ambiguous (" + hit + ", " + kv.Key + ")"; return false; }
                    hit = kv.Key;
                }
            if (hit != null) return Resolve(f, hit, out v, out why);
            why = Absent; return false;
        }
        // Domain and reserve numbers are always named in full.
        static bool Prefixed(string key) { return key.StartsWith("domain.", StringComparison.Ordinal) || key.StartsWith("auspice.", StringComparison.Ordinal) || key.StartsWith("portent.", StringComparison.Ordinal) || key.StartsWith("pearl.", StringComparison.Ordinal) || key.StartsWith("charge.", StringComparison.Ordinal) || key.StartsWith("drops.", StringComparison.Ordinal) || key.StartsWith("edge.", StringComparison.Ordinal); }

        // Every mistake of a row's text over the stages it can be used at; empty = correct.
        public static List<string> Check(QebMechTech t)
        {
            var bad = new List<string>(); if (!Templated(t)) return bad;
            var seen = new Dictionary<string, bool>(StringComparer.Ordinal);   // optional part -> shown at least once
            int from = t.Law && t.Slot == "d" ? Math.Max(3, t.Unlock) : t.Unlock;
            for (int stage = from; stage <= 5; stage++)
                foreach (int e in new[] { FirstRank(t), 6, 12, 20 })
                {
                    var f = Facts(t, stage, e); string error; string text = Fill(t.Effect, f, out error);
                    if (error == null && (text.IndexOf('{') >= 0 || text.IndexOf('}') >= 0 || text.IndexOf("[[", StringComparison.Ordinal) >= 0 || text.IndexOf("]]", StringComparison.Ordinal) >= 0)) error = "unbalanced brackets";
                    if (error != null) { string line = "stage " + stage + ": " + error; if (!bad.Contains(line)) bad.Add(line); }
                    for (int o = t.Effect.IndexOf("[[", StringComparison.Ordinal); o >= 0; o = t.Effect.IndexOf("[[", o + 2, StringComparison.Ordinal))
                    {
                        int z = t.Effect.IndexOf("]]", o, StringComparison.Ordinal); if (z < 0) break;
                        string part = t.Effect.Substring(o + 2, z - o - 2), none = null; bool shown = Tokens(new StringBuilder(), part, f, true, ref none);
                        bool was; seen[part] = seen.TryGetValue(part, out was) && was || shown;
                        if (part.IndexOf('{') < 0) { string line = "[[" + part + "]] has no token"; if (!bad.Contains(line)) bad.Add(line); }
                    }
                }
            foreach (var kv in seen) if (!kv.Value && kv.Key.IndexOf('{') >= 0) bad.Add("[[" + kv.Key + "]] is never shown");
            return bad;
        }
        static void Warn(string id, string what) { if (warned.TryAdd(id + what, true)) QebMechanics.Warn("ability text " + id + ": " + what); }
    }
}
