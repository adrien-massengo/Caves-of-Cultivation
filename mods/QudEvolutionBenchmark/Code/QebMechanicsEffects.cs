using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4c QebMechanicsEffects: MECHANICS_LIBRARY.md section 4.2 (afflict, cleanse, dispel, duration-shift,
// mark.named) plus the shared helpers (QebMx) the other M4c files (Control, Vitality, Ledger) use.
//
// Registered ids (IQebMechanicModule QebEffectsModule): afflict, cleanse, dispel, duration-shift, mark.named.
// Saved state: only the NEW effect classes at the bottom of this file (QebMechFx base, QebAffliction, QebNamedMark).
//   Every QebMechFx carries Schema = 1 and stores the caster as an ID string resolved lazily in the bearer's zone
//   (G-ZONE: a caster that cannot be resolved once is treated as gone for the rest of the session).
// Transient state: QebMx tick budget, variant inference cache, pending seeded hatches (8 slots, drained at the end of
//   the player turn), the original-duration table of duration-shift. All of it is safe to lose on load.
// Native basis (decompile of build 2.0.211.57):
//   Effect TYPE_* bits, Duration, DeepCopy, UseStandardDurationCountdown: XRL.World/Effect.cs:44-92, 420, 620, 659.
//   GameObject.ApplyEffect -> ApplyEffectEvent.Check -> Effect.CanBeAppliedTo: XRL.World/GameObject.cs:6232-6255.
//   "Regenerating" (natural regen veto) and "Healing" (healing amount) string events: Ill.cs FireEvent pattern;
//     Stomach.ProcessNaturalHealing (Stomach.cs:646-660), GameObject.Heal (GameObject.cs:3391-3400).
//   GetEnergyCostEvent (Amount/LinearReduction, Passive): XRL.World/GetEnergyCostEvent.cs:53-95 (lagging).
//   BeforeTookDamageEvent / TookDamageEvent (IDamageEvent.Damage/Actor/Projectile): XRL.World/IDamageEvent.cs.
//   BeforeDeathRemovalEvent dispatched to the dying object: XRL.World/BeforeDeathRemovalEvent.cs:57-95.
//   XRLCore.RegisterOnEndPlayerTurnCallback: same call QebWorld uses for its deferral queue.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    // ---------------- shared helpers for the M4c mechanic files (allocation-free on per-turn paths) ----------------
    public static class QebMx
    {
        // Per-game-turn budget for effect ticks and reactions that run outside any cast (one shared beat per turn).
        static QebBudget tick; static long tickTurn = long.MinValue; static XRLGame tickGame;
        public static ref QebBudget TickBudget()
        {
            long now = XRLCore.CurrentTurn;
            if (tickTurn != now || tickGame != The.Game) { tick = QebBudget.Beat(); tickTurn = now; tickGame = The.Game; }
            return ref tick;
        }
        public static bool TickCharge(QebCharge kind, GameObject near) { return QebWorld.Charge(kind, ref TickBudget(), near == null ? null : near.CurrentZone); }

        public static bool Single(QebMechContext c)
        {
            var g = c.Tech == null ? QebMechGeo.Self : c.Tech.Geometry;
            return g == QebMechGeo.Target || g == QebMechGeo.Ally || g == QebMechGeo.Cell || g == QebMechGeo.Pair;
        }
        // Harmful admission (G-POL/G-PROT, section 1.6): never the caster, never under Protective, important only under a
        // single-target Precise technique, allies only under Indiscriminate (or never when hostileOnly).
        public static bool Harm(QebMechContext c, GameObject h, bool hostileOnly = false)
        {
            if (h == null || h == c.Actor || c.Policy == QebPolicy.Protective || !ApexCombat.Alive(h) || h.Brain == null) return false;
            if (QebWorld.Protected(h, false)) return false;
            if (h.IsImportant() && !(c.Policy == QebPolicy.Precise && Single(c))) return false;
            if (QebWorld.NpcSpares(c.Actor, h)) return false;   // v0.6.3: a wild NPC caster harms hostile creatures only
            if (hostileOnly) return QebWorld.Hostile(c.Actor, h);
            if (QebWorld.Ally(c.Actor, h) && c.Policy != QebPolicy.Indiscriminate) return false;
            return true;
        }
        // Beneficial admission (inversion rule): the caster or its allies, never hostiles, whatever the policy.
        public static bool Help(QebMechContext c, GameObject f)
        {
            if (f == null || !ApexCombat.Alive(f)) return false;
            return f == c.Actor || (!QebWorld.Hostile(c.Actor, f) && QebWorld.Ally(c.Actor, f));
        }
        public static List<GameObject> Friends(QebMechContext c)
        {
            if (c.Friends.Count == 0 && c.Phase != QebMechPhase.Reaction && c.Actor != null) c.Friends.Add(c.Actor);
            return c.Friends;
        }

        // The type bits of any effect. Game 2.0.213 natives state them in Effect.Type only; GetEffectType() answers 1 for them. The mod's own come through either way.
        public static int Bits(Effect e)
        {
#if VERSION_1_0
            return e.GetEffectType();
#else
            return (int)e.Type;
#endif
        }
        // May a working end or shorten this effect? The mod's own classes decide by their bits alone. Any other needs the game's Removable bit,
        // and stays when it is a disease, comes from equipment or has no end.
        public static bool Loose(Effect e, int bits)
        {
            return e.GetType().Assembly == typeof(QebMx).Assembly || ((bits & Effect.TYPE_REMOVABLE) != 0 && (bits & (Effect.TYPE_DISEASE | Effect.TYPE_EQUIPMENT)) == 0 && e.Duration < Effect.DURATION_INDEFINITE);
        }

        // Numbers: a stage-indexed int (QebMechParams.At), else a prose value's leading integer, else def.
        public static int Num(QebMechContext c, QebMechAtom a, string key, int def) { return QebParam.Num(c, a, key, def, QebRow.Never, QebProse.Lead); }
        public static int Num(QebMechContext c, QebMechAtom a, string k1, string k2, int def) { return Num(c, a, k1, Num(c, a, k2, def)); }
        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
        // The family scaling of a cast (QebMechContext.Scale) for what an effect does turns later.
        public static int Scaled(QebMechFamily family, int stage, int rank, int v) { return new QebMechContext { Family = family, Stage = stage, Rank = Math.Max(1, rank) }.Scale(v); }
        public static int Pct(QebMechContext c, QebMechAtom a, string key, int def) { return QebParam.Pct(c, a, key, def, QebRow.Never); }
        public static int StageIndex(QebMechParams p, int n, int stage) { return p.StageIndex(n, stage, 4); }
        // Damage range: low/high params, else a "damage" pair or stage list of pairs ("12,18", "20,28|28,38|38,52",
        // "22-32|30-42"), else the defaults. Values are catalog values (callers pass them through c.Roll / c.Scale).
        public static void Range(QebMechContext c, QebMechAtom a, string key, int dlo, int dhi, out int lo, out int hi)
        {
            var p = (a ?? c.Atom ?? c.Tech.Atoms[0]).Params;
            if (key == "damage" && p.Has("low")) { lo = c.Int(a, "low", dlo); hi = Math.Max(lo, c.Int(a, "high", lo)); return; }
            string s = p.Str(key); lo = dlo; hi = dhi; if (s == null) return;
            int[] v = Pairs(s);
            if (v == null)
            {
                // M7e (run mech-a12, draconic coil.demonic support "12,16,20,26"): a plain list of three or more numbers
                // is one value per stage, not its leading number.
                var ints = p.Ints(key); if (ints != null && ints.Length >= 3) { lo = hi = p.At(key, c.Stage, dlo); return; }
                int l = p.Lead(key, -1); if (l > 0) { lo = l; hi = l; } return;
            }
            int n = v.Length / 2, i = n == 1 ? 0 : Clamp(StageIndex(p, n, c.Stage), 0, n - 1);
            lo = v[2 * i]; hi = Math.Max(lo, v[2 * i + 1]);
        }
        static readonly ConcurrentDictionary<string, int[]> pairs = new ConcurrentDictionary<string, int[]>(StringComparer.Ordinal);
        static int[] Pairs(string s)
        {
            int[] r; if (pairs.TryGetValue(s, out r)) return r;
            r = null;
            var seg = s.Split('|');
            var tmp = new int[seg.Length * 2]; bool ok = true;
            for (int i = 0; i < seg.Length && ok; i++)
            {
                var part = seg[i].Trim(); int cut = part.IndexOf(','); if (cut < 0 && part.Length > 1) cut = part.IndexOf('-', 1);
                int a, b = 0;
                if (cut < 0) { ok = int.TryParse(part, out a); tmp[2 * i] = a; tmp[2 * i + 1] = a; continue; }
                ok = int.TryParse(part.Substring(0, cut).Trim(), out a) && int.TryParse(part.Substring(cut + 1).Trim(), out b);
                if (ok) { tmp[2 * i] = a; tmp[2 * i + 1] = Math.Max(a, b); }
            }
            // A plain comma list of exactly two numbers is one low,high pair (not a 2-entry stage array).
            if (ok) r = tmp;
            if (pairs.Count < 512) pairs[s] = r;
            return r;
        }
        static readonly string[] statNames = { "Strength", "Agility", "Toughness", "Intelligence", "Willpower", "Ego" };
        // "native Toughness save DC 16/17/18 by rank" -> Toughness; "none"/"0" -> null (no save); absent -> def.
        public static string SaveStat(string s, string def)
        {
            if (s == null) return def;
            if (s == "none" || s == "0" || s == "no") return null;
            for (int i = 0; i < statNames.Length; i++) if (s.IndexOf(statNames[i], StringComparison.OrdinalIgnoreCase) >= 0) return statNames[i];
            return def;
        }
        // True when the target saves (the effect is resisted). dc = catalog dc (stage array or prose lead) + DcBonus(E).
        public static bool Saves(QebMechContext c, QebMechAtom a, GameObject h, string defStat, int defDc)
        {
            string stat = SaveStat(c.Str(a, "save", null), defStat); if (stat == null) return false;
            return c.Resists(h, stat, Dc(c, a, defStat, defDc));
        }
        // The save difficulty Saves uses; 0 = this row grants no save.
        public static int Dc(QebMechContext c, QebMechAtom a, string defStat, int defDc) { return SaveStat(c.Str(a, "save", null), defStat) == null ? 0 : Num(c, a, "dc", defDc) + QebScale.DcBonus(c.Rank); }
        // '|' or ',' separated name list membership without allocation.
        public static bool ListHas(string list, string name)
        {
            if (string.IsNullOrEmpty(list) || string.IsNullOrEmpty(name)) return false;
            int at = 0;
            while ((at = list.IndexOf(name, at, StringComparison.Ordinal)) >= 0)
            {
                int end = at + name.Length;
                bool left = at == 0 || list[at - 1] == '|' || list[at - 1] == ',' || list[at - 1] == ' ';
                bool right = end == list.Length || list[end] == '|' || list[end] == ',' || list[end] == ' ';
                if (left && right) return true;
                at = end;
            }
            return false;
        }
        // Damage family of a native packet, for reactions that re-emit an already resolved amount.
        public static bool IsHeat(Damage d) { return d != null && d.IsHeatDamage(); }
        public static bool IsCold(Damage d) { return d != null && d.IsColdDamage(); }
        public static void Note(GameObject actor, string text) { ApexCombat.Note(actor, text); }
        // A reaction packet (redirect, retaliate, proscription, on-death): always deferred to the QebWorld queue (16 slots,
        // drained at the end of the player turn) so it never resolves inside the native damage/move dispatch that
        // triggered it (G-DEPTH). The family gate (K-4) refuses a reaction of the family currently resolving.
        public static bool React(GameObject actor, GameObject target, string type, int amount, int pen, string label, QebPolicy policy, byte fam)
        {
            return QebWorld.Post(actor, target, type, amount, pen, label, policy, fam);
        }
        // Run another registered mechanic (late binding by canonical id) on ONE target, in a nested pooled context that
        // shares the caller's budget. Used for follow-ups (on_cap execute/root/stall, judge -> execute). Refused beyond
        // QebMechanics.MaxDepth. The synthetic atom is cached by the caller.
        public static int RunOn(QebMechContext c, QebMechAtom atom, GameObject target)
        {
            if (c == null || atom == null || target == null || QebMechanics.Depth >= QebMechanics.MaxDepth) return 0;
            var info = atom.Info; if (info == null || info.Handler == null) return 0;
            var n = QebMechanics.Begin(c.Actor, c.Tech, c.Organ, c.Stage, c.Rank, QebMechPhase.Reaction, c.Family);
            try
            {
                n.Budget = c.Budget; n.Policy = c.Policy; n.Terrain = c.Terrain; n.Target = target; n.Cursor = target.CurrentCell; n.Shape = c.Shape;
                n.Foes.Add(target); n.Struck.Add(target); n.Atom = atom; n.AtomIndex = 1;
                var scope = QebScale.Enter(c.Stage, c.Rank);
                int r;
                try { r = info.Handler(n, atom); }
                catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB mechanic follow-up " + atom.Id + " failed: " + e.Message); r = 0; }
                finally { QebScale.Exit(scope); }
                c.Budget = n.Budget; c.Dealt += n.Dealt;
                return Math.Max(0, r);
            }
            finally { QebMechanics.End(n); }
        }
        // A synthetic atom (id + params copied from a parent atom, then overrides), built once per (parent, id).
        static readonly ConcurrentDictionary<QebMechAtom, QebMechAtom[]> synth = new ConcurrentDictionary<QebMechAtom, QebMechAtom[]>();
        public static QebMechAtom Synth(QebMechAtom parent, int slot, string id, string k1 = null, string v1 = null, string k2 = null, string v2 = null)
        {
            QebMechAtom[] arr;
            if (!synth.TryGetValue(parent, out arr)) { arr = new QebMechAtom[4]; synth[parent] = arr; }
            var s = arr[slot];
            if (s == null || s.Id != id)
            {
                var p = new QebMechParams(parent.Params.Parent); p.CopyFrom(parent.Params);
                if (k1 != null) p.Set(k1, v1); if (k2 != null) p.Set(k2, v2);
                arr[slot] = s = new QebMechAtom { Id = id, Raw = id, Index = parent.Index, Params = p };
            }
            return s;
        }
        public static GameObject Find(GameObject near, string id)
        {
            if (near == null || string.IsNullOrEmpty(id)) return null;
            var z = near.CurrentZone; return z == null ? null : z.FindObjectByID(id);
        }
        // Lineage of a creature (QebInnateWeapon owns the lookup; used for C-COUNTER cleanup on evolution).
        public static string LineageOf(GameObject o) { return o == null ? null : XRL.World.Parts.QebInnateWeapon.Lineage(o); }
    }

    // ---------------- section 4.2 handlers ----------------
    public sealed class QebEffectsModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("afflict", Afflict, QebMechFlags.Harmful | QebMechFlags.Notes, null, SeedCheck);
            QebMechanics.Register("cleanse", Cleanse, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("dispel", Dispel, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("duration-shift", DurationShift, QebMechFlags.Harmful | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("mark.named", NamedMark, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.AddHook(QebMechHookKind.Evolve, OnEvolve);
            QebMechanics.AddHook(QebMechHookKind.Load, OnLoad);
        }
        // C-EFFECT: self effects the evolving creature cast on itself are removed (afflictions it carries from others and
        // marks it holds on others persist to natural expiry).
        static void OnEvolve(GameObject o) { QebMechFx.RemoveSelfCast(o); }
        static void OnLoad(GameObject o) { QebAffliction.ResetPending(); }

        // ---------------- afflict ----------------
        static readonly string[] variants = { "dread", "soaked", "rime", "pressure", "aged", "gapped", "stretched", "contracted", "unravelling", "frostbite",
            "cracked", "drowning", "seeded", "parched", "buried", "proclaimed", "lagging", "staggered", "encrusted", "rung", "corroded", "mired", "chilled" };
        static readonly ConcurrentDictionary<QebMechAtom, string> variantCache = new ConcurrentDictionary<QebMechAtom, string>();
        public static string Normalize(string v)
        {
            if (string.IsNullOrEmpty(v)) return null;
            v = v.Trim().ToLowerInvariant();
            switch (v)
            {
                case "unravel": case "unraveling": case "entropy": return "unravelling";
                case "seed": case "brood-seed": return "seeded";
                case "stretch": return "stretched";
                case "contract": return "contracted";
                case "lag": case "time.lag": return "lagging";
                case "age": case "time.age": return "aged";
                case "soak": return "soaked";
                case "rust": case "rusted": return "corroded";
                case "proclaim": return "proclaimed";
                case "stagger": return "staggered";
                case "chill": return "chilled";
                case "frost": return "frostbite";
                case "shock": case "thermal.shock": return "cracked";
                case "drown": return "drowning";
                case "bury": return "buried";
                case "mire": return "mired";
            }
            for (int i = 0; i < variants.Length; i++) if (variants[i] == v) return v;
            return null;
        }
        // variant param, else a variant-keyed param (aged_stacks, stretch_movespeed, unravelling ...). The player text is never read
        // (v0.9.4: the 34 rows that named the affliction only there carry the param). Cached per atom (catalog-lifetime objects).
        static string Variant(QebMechContext c, QebMechAtom a)
        {
            string v;
            if (variantCache.TryGetValue(a, out v)) return v;
            v = Normalize(a.Params.Str("variant")) ?? Normalize(a.Params.Str("effect"));
            if (v == null)
            {
                if (a.Params.Has("aged_stacks") || a.Params.Has("aged") || a.Params.Has("aged_turns")) v = "aged";
                else if (a.Params.Has("unravelling")) v = "unravelling";
                else if (a.Params.Has("stretch_movespeed")) v = "stretched";
                else if (a.Params.Has("contract_movespeed")) v = "contracted";
                else if (a.Params.Has("seeded_turns")) v = "seeded";
            }
            if (v == null) QebMechanics.Warn((c.Tech == null ? "?" : c.Tech.Id) + ": afflict has no variant; the rider does nothing.");
            variantCache[a] = v;
            return v;
        }
        static readonly ConcurrentDictionary<string, string[]> vkeys = new ConcurrentDictionary<string, string[]>(StringComparer.Ordinal);
        static string[] VKeys(string v) { string[] k; if (!vkeys.TryGetValue(v, out k)) vkeys[v] = k = new[] { v + "_stacks", v + "_turns" }; return k; }

        // v0.9.4: a row whose seed hatches (`hatch_on_death`) needs one living creature that is no ally.
        static string SeedCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || c.Phase != QebMechPhase.Cast || !a.Params.Has("hatch_on_death")) return null;
            foreach (var h in ApexCombat.Creatures(cursor, c.Actor)) if (QebMx.Harm(c, h) && QebVital.Drainable(h)) return null;
            return "choose a living creature that is not your ally.";
        }
        // The damage an affliction of this row deals at each turn of its bearer. A row without a tick of its own has a base of 0,
        // and scaling adds the mastery term to it: nothing at effective rank 1, some damage from then on. Used by the cast and the texts.
        static QebSpan Tick(QebMechContext c, QebMechAtom a, string v)
        {
            int lo, hi; QebMx.Range(c, a, "tick", 0, 0, out lo, out hi);
            if (lo <= 0 && (v == "gapped" || v == "drowning")) { lo = 1 + c.Stage / 2; hi = 2 + c.Stage; }
            return c.Span(lo, hi);
        }
        static int Afflict(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string v = Variant(c, a); if (v == null) return 0;
            bool beneficial = QebAffliction.Beneficial(v);
            var keys = VKeys(v);
            int stacks = QebMx.Clamp(QebMx.Num(c, a, "stacks", QebMx.Num(c, a, "stacks_per_hit", QebMx.Num(c, a, keys[0], 1))), 1, 10);
            int max = QebMx.Clamp(QebMx.Num(c, a, "max_stacks", QebMx.Num(c, a, "max_stacks_by_stage", QebAffliction.DefaultMax(v))), 1, 20);
            int held = Math.Min(max - 1, QebMx.Num(c, a, "most_by_hits", 0));   // v0.9.4 (void touch): hits alone stop here, below the cap, which stays with the techniques
            int turns = QebMx.Num(c, a, "turns", QebMx.Num(c, a, "duration", QebMx.Num(c, a, keys[1], QebAffliction.DefaultTurns(v))));
            if (!beneficial) turns += QebScale.SeverityTurns(c.Stage, c.Rank);
            turns = QebMx.Clamp(turns, 1, 60);
            int mag = v == "stretched" ? QebMx.Num(c, a, "stretch_movespeed", 25 + 5 * Math.Max(0, c.Stage - 2)) : v == "contracted" ? QebMx.Num(c, a, "contract_movespeed", -25) : v == "chilled" ? QebMx.Num(c, a, "speed", 6) : 0;
            var tick = Tick(c, a, v); string ttype = v == "drowning" || v == "gapped" ? "Shear" : c.DamageType(a);
            bool halve = c.Str(a, "save_effect", null) != null;
            int cap = Math.Max(1, c.Int(a, "afflict_targets", c.Cap + 8)), n = 0;
            if (c.Facts != null) { c.Facts.Ticks.Add(QebAffliction.TickText(v, tick, ttype, turns)); return c.Note("stacks", stacks, "most", held > 0 ? held : max, "turns", turns, "move", mag, "tick", tick, "dc", QebMx.Dc(c, a, null, 14 + c.Stage), "unmake", v == "unravelling" ? UnmakePct(c, a) : 0, "burst", v == "seeded" && a.Params.Has("survive_damage") ? c.Scale(a.Params.At("survive_damage", c.Stage, 0)) : 0, "motes", v == "seeded" ? a.Params.At("hatch_on_death", c.Stage, 0) : 0); }
            var list = beneficial ? QebMx.Friends(c) : c.Victims;
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i];
                if (beneficial ? !QebMx.Help(c, h) : !QebMx.Harm(c, h)) continue;
                int add = stacks, low = tick.Low, high = tick.High; string of = ttype;
                if (!beneficial && QebMx.Saves(c, a, h, null, 14 + c.Stage)) { if (!halve) continue; add = stacks / 2; if (add <= 0) continue; }
                if (held > 0) { var on = QebAffliction.On(h, v); if (on != null)
                {   // hits never lengthen what only a technique can lay, and never weaken the harm a technique put on the stacks
                    int most = Math.Min(held, on.Max - 1); if (on.Stacks > most) continue;
                    add = Math.Max(0, Math.Min(add, most - on.Stacks));   // 0: the stacks last longer
                    if (on.TickLow + on.TickHigh > low + high) { low = on.TickLow; high = on.TickHigh; of = on.TickType; }
                } }
                if (!c.Charge(QebCharge.Effects)) break;
                bool capped;
                var fx = QebAffliction.Add(h, c.Actor, c.Tech.Id, v, add, max, turns, mag, low, high, of, c.Stage, c.Rank, out capped);
                if (fx == null) continue;
                n++;
                if (capped) OnCap(c, a, h, fx);
            }
            return n;
        }
        // At the cap, once per affliction instance: unravelling -> execute, buried -> root, pressure -> dragon.crush (late
        // bound: skipped while that id is unregistered), or an explicit on_cap id. Runs through QebMx.RunOn (depth-guarded,
        // shared budget, one target).
        static int UnmakePct(QebMechContext c, QebMechAtom a) { return Math.Max(1, QebMx.Num(c, a, "unmake_hp_pct", QebMx.Num(c, a, "execute_pct", 15))); }
        static void OnCap(QebMechContext c, QebMechAtom a, GameObject h, QebAffliction fx)
        {
            if (fx.CapFired) return;
            string id = QebMechanics.Canonical(c.Str(a, "on_cap", null) ?? "");
            if (id == null) id = fx.Variant == "unravelling" ? "execute" : fx.Variant == "buried" ? "root" : fx.Variant == "pressure" ? "dragon.crush" : null;
            if (id == null || id == "afflict") return;
            fx.CapFired = true;
            QebMechAtom s;
            if (id == "execute") s = QebMx.Synth(a, 0, "execute", "threshold_pct", UnmakePct(c, a).ToString());
            else s = QebMx.Synth(a, 0, id);
            QebMx.RunOn(c, s, h);
        }

        // ---------------- cleanse ----------------
        static int Cleanse(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int mask = QebMx.Num(c, a, "mask", QebMx.Num(c, a, "effect_type_mask", 0));
            int count = QebMx.Clamp(QebMx.Num(c, a, "count", QebMx.Num(c, a, "cleanse_max", QebMx.Num(c, a, "cleanse_per_ally", QebMx.Num(c, a, "max_removed", 1 + c.Stage / 2)))), 1, 8);
            bool charm = c.Str(a, "mode", null) == "charm-strip";
            string deny = c.Str(a, "deny", null);
            if (c.Facts != null) return c.Note("count", count);
            int n = 0; var list = QebMx.Friends(c);
            for (int i = 0; i < list.Count; i++)
            {
                var f = list[i]; if (!QebMx.Help(c, f) && !(charm && IsCharmed(f))) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                int removed = CleanseOne(c.Actor, f, mask, count, deny);
                if (charm) removed += StripCharm(f, count - removed);
                if (removed > 0) n++;
            }
            return n;
        }
        static bool IsCharmed(GameObject f) { return f != null && (f.HasEffect<Beguiled>() || f.HasEffect<Proselytized>()); }
        // Remove up to count NEGATIVE|REMOVABLE effects (mask: also require one of those mechanism bits), never VOLUNTARY,
        // never the deny list (TimeCubed, Phased, QEB phase/stasis/possession/projection classes), never a QEB control
        // effect the cleanser itself applied.
        public static int CleanseOne(GameObject cleanser, GameObject f, int mask, int count, string deny)
        {
            int removed = 0; var fx = f.Effects;
            for (int i = fx.Count - 1; i >= 0 && removed < count; i--)
            {
                if (i >= fx.Count) continue;
                var e = fx[i]; if (e == null) continue;
                int t = QebMx.Bits(e);
                if ((t & Effect.TYPE_NEGATIVE) == 0 || (t & Effect.TYPE_REMOVABLE) == 0 || (t & Effect.TYPE_VOLUNTARY) != 0 || !QebMx.Loose(e, t)) continue;
                if (mask != 0 && (t & mask & Effect.TYPES_MECHANISM) == 0) continue;
                if (Denied(e, deny) || OwnControl(e, cleanser)) continue;
                if (f.RemoveEffect(e)) removed++;
            }
            return removed;
        }
        static int StripCharm(GameObject f, int count)
        {
            int removed = 0; var fx = f.Effects;
            for (int i = fx.Count - 1; i >= 0 && removed < Math.Max(1, count); i--)
            {
                if (i >= fx.Count) continue;
                var e = fx[i];
                // Native Remove ends the allegiance (Beguiled.Remove -> RemoveAllegiance<AllyBeguile>), never a Brain edit here.
                if ((e is Beguiled || e is Proselytized) && f.RemoveEffect(e)) removed++;
            }
            return removed;
        }
        public static bool Denied(Effect e, string deny)
        {
            if (e is TimeCubed || e is Phased) return true;
            string n = e.ClassName;
            if (n.StartsWith("Qeb", StringComparison.Ordinal) && (n.IndexOf("Phase", StringComparison.Ordinal) >= 0 || n.IndexOf("Stasis", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("Possess", StringComparison.Ordinal) >= 0 || n.IndexOf("Project", StringComparison.Ordinal) >= 0 || n.IndexOf("Indwell", StringComparison.Ordinal) >= 0)) return true;
            return deny != null && QebMx.ListHas(deny, n);
        }
        static bool OwnControl(Effect e, GameObject cleanser)
        {
            if (cleanser == null) return false;
            var m = e as QebMechFx; if (m != null) return m.CasterID == cleanser.ID;
            var h = e as QebApexHinder; if (h != null) return h.SourceID == cleanser.ID;
            var s = e as QebMechShift; if (s != null) return s.CasterID == cleanser.ID;
            return false;
        }

        // ---------------- dispel ----------------
        static int Dispel(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int mask = QebMx.Num(c, a, "mask", 0);
            int count = QebMx.Clamp(QebMx.Num(c, a, "count", QebMx.Num(c, a, "dispel_max", 1)), 1, 6);
            if (c.Facts != null) return c.Note("count", count, "dc", QebMx.Dc(c, a, null, 13 + c.Stage));
            string deny = c.Str(a, "deny", null); int n = 0; var list = c.Victims;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true)) continue;
                if (QebMx.Saves(c, a, h, null, 13 + c.Stage)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (DispelOne(h, mask, count, deny) > 0) n++;
            }
            return n;
        }
        // Remove up to count finite beneficial effects (not NEGATIVE, not VOLUNTARY, 0 < Duration < 9999, not denied).
        public static int DispelOne(GameObject h, int mask, int count, string deny)
        {
            int removed = 0; var fx = h.Effects;
            for (int i = fx.Count - 1; i >= 0 && removed < count; i--)
            {
                if (i >= fx.Count) continue;
                var e = fx[i]; if (e == null || e.Duration <= 0 || e.Duration >= Effect.DURATION_INDEFINITE) continue;
                int t = QebMx.Bits(e);
                if ((t & (Effect.TYPE_NEGATIVE | Effect.TYPE_VOLUNTARY)) != 0 || !QebMx.Loose(e, t)) continue;
                if (mask != 0 && (t & mask & Effect.TYPES_MECHANISM) == 0) continue;
                var m = e as QebMechFx; if (m != null && m.Passive) continue;
                if (Denied(e, deny)) continue;
                if (h.RemoveEffect(e)) removed++;
            }
            return removed;
        }

        // ---------------- duration-shift ----------------
        sealed class Box { public int Original; }
        static readonly ConditionalWeakTable<Effect, Box> originals = new ConditionalWeakTable<Effect, Box>();
        static int DurationShift(QebMechContext c, QebMechAtom a)
        {
            string sel = c.Str(a, "selector", "hostile-beneficial");
            if (c.Phase == QebMechPhase.Passive)   // each turn: QebDripRecord
            {
                if (sel != "self-negative-temporal") return 0;
                int extra = QebMx.Clamp(QebMx.Num(c, a, "extra_tick_per_turn", 0), 0, 5); if (c.Facts != null) return c.Note("turns", extra);
                return QebDripRecord.OwnHours(c.Actor, c.Tech.Id, extra) ? 1 : 0;
            }
            int delta = c.Int(a, "delta", int.MinValue);
            if (delta == int.MinValue) { int minus = QebMx.Num(c, a, "duration_minus", QebMx.Num(c, a, "fast_forward_turns", 2 + c.Stage / 2)); delta = -Math.Abs(minus); }
            delta = QebMx.Clamp(delta, -30, 30);
            int floor = Math.Max(1, QebMx.Num(c, a, "min_remaining", 1)), n = 0;
            bool hostile = sel.StartsWith("hostile", StringComparison.Ordinal), self = sel.StartsWith("self", StringComparison.Ordinal);
            bool wantNeg = sel.IndexOf("negative", StringComparison.Ordinal) >= 0, temporal = sel.IndexOf("temporal", StringComparison.Ordinal) >= 0;
            var list = hostile ? c.Victims : QebMx.Friends(c);
            // M7 (run mech-a6): a friendly row may also mend ("each heals 12-18 at stage 2": `heal`, a range by stage).
            // The parameter was parsed but never applied, so "Ripen the Mending" did nothing to a merely wounded ally.
            int hlo = 0, hhi = 0; if (!hostile && c.Str(a, "heal", null) != null) QebMx.Range(c, a, "heal", 0, 0, out hlo, out hhi);
            if (c.Facts != null) return c.Note("turns", Math.Abs(delta), "heal", c.Span(hlo, hhi));
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                if (hostile ? !QebMx.Harm(c, h, true) : self ? h != c.Actor : !QebMx.Help(c, h)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                bool mended = hhi > 0 && QebVital.Heal(c.Actor, h, c.Roll(hlo, hhi)) > 0;
                if (Shift(h, delta, floor, hostile, wantNeg, temporal) > 0 || mended) n++;
            }
            return n;
        }
        // Finite effects of one creature, good or bad ones, last delta turns longer or shorter. Returns how many changed.
        public static int Shift(GameObject h, int delta, int floor, bool hostile, bool wantNeg, bool temporal)
        {
            int touched = 0; var fx = h.Effects;
            for (int j = 0; j < fx.Count; j++)
            {
                var e = fx[j]; if (e == null || e.Duration <= 0 || e.Duration >= Effect.DURATION_INDEFINITE) continue;   // permanent: untouched
                int t = QebMx.Bits(e); bool neg = (t & Effect.TYPE_NEGATIVE) != 0;
                if (neg != wantNeg || (t & Effect.TYPE_VOLUNTARY) != 0 || !QebMx.Loose(e, t)) continue;
                if (temporal && (t & Effect.TYPE_TEMPORAL) == 0) continue;
                if (Denied(e, null)) continue;
                int d = delta;
                if (d > 0 && (neg && !hostile)) continue;   // never extends a negative effect on an ally or self
                if (d > 0)
                {
                    Box b; if (!originals.TryGetValue(e, out b)) { b = new Box { Original = e.Duration }; originals.Add(e, b); }
                    d = Math.Min(d, Math.Max(0, 2 * b.Original - e.Duration));   // never beyond 2x the original duration
                    if (d <= 0) continue;
                }
                int next = Math.Max(Math.Min(e.Duration, floor), e.Duration + d);
                if (next != e.Duration) { e.Duration = next; touched++; }
            }
            return touched;
        }

        // ---------------- mark.named ----------------
        static int NamedMark(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string name = QebNamedMark.NormalizeName(c.Str(a, "name", c.Str(a, "mark", null))) ?? "Named";
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", QebMx.Num(c, a, "accuse_turns", 10)), 1, 100);
            int bonus = QebMx.Clamp(QebMx.Num(c, a, "bonus", QebNamedMark.DefaultBonus(name)), 0, 100);
            if (c.Facts != null) return c.Note("turns", turns, "bonus", bonus);
            int n = 0; var list = c.Victims;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebNamedMark.Grant(h, c.Actor, c.Tech.Id, name, turns, bonus)) n++;
            }
            return n;
        }
    }
}

namespace XRL.World.Effects
{
    // Base of every M4c effect: caster ID (resolved lazily in the bearer's zone), source technique id, passive flag.
    // NEW class (Schema 1). DeepCopy keeps duration and the subclass data but drops the caster link (copies are inert).
    [Serializable]
    public abstract class QebMechFx : Effect
    {
        public string Source = "", CasterID = ""; public bool Passive; public int Schema = 1;
        [NonSerialized] GameObject casterCache; [NonSerialized] bool casterLost;
        public override bool UseStandardDurationCountdown() { return !Passive; }
        public GameObject Caster
        {
            get
            {
                if (string.IsNullOrEmpty(CasterID) || casterLost) return null;
                if (casterCache != null && QebWorld.Valid(casterCache) && casterCache.ID == CasterID) return casterCache;
                casterCache = QudEvolutionBenchmark.QebMx.Find(Object, CasterID);   // one zone scan, then cached or lost (G-ZONE)
                if (casterCache == null) casterLost = true;
                return casterCache;
            }
        }
        // The caster alive and in the bearer's zone (cross-zone resolution returns null, X-4/X-12).
        public GameObject LiveCaster { get { var c = Caster; return c != null && ApexCombat.Alive(c) && Object != null && c.CurrentZone == Object.CurrentZone ? c : null; } }
        // v0.6.3.1: an effect cast by a creature other than the player, whose caster is gone (dead, elsewhere), cannot be re-checked against the native
        // relationship any more. Such an effect must not keep dealing damage as if the bearer were still a legitimate victim (no field is stored: the player's
        // own ID is the only "player origin" that keeps the v0.6.2 behaviour).
        // v0.6.3.1: a NEGATIVE effect cast by a wild NPC is refused at application when the native relationship says the bearer must be spared
        // (neutral or allied). Re-evaluated at the moment of application, so a relationship that changed since the technique was prepared is honoured.
        public bool HarmRefused(GameObject obj)
        {
            if (obj == null || string.IsNullOrEmpty(CasterID) || (GetEffectType() & TYPE_NEGATIVE) == 0) return false;
            var c = Caster; return c != null && c != obj && QebWorld.NpcSpares(c, obj);
        }
        public override bool Apply(GameObject obj) { return !HarmRefused(obj); }
        public bool OrphanedNpcEffect { get { return !string.IsNullOrEmpty(CasterID) && LiveCaster == null && (The.Player == null || CasterID != The.Player.ID); } }
        // v0.6.3.1: the (live, non-player) caster must now spare the bearer (neutral or allied under the native relationship). Re-evaluated on every tick,
        // so a relationship that changed after the effect was applied is honoured immediately.
        public bool SparedByCaster { get { var c = LiveCaster; return c != null && c != Object && QebWorld.NpcSpares(c, Object); } }
        public void Bind(GameObject caster, string source, bool passive)
        {
            CasterID = caster == null ? "" : caster.ID; casterCache = caster; casterLost = false; Source = source ?? ""; Passive = passive;
            if (passive) Duration = DURATION_INDEFINITE;
        }
        // A second caster refreshes an effect whose own caster is gone: the effect is theirs from now on.
        public void Renew(GameObject caster, string source) { if (caster != null && LiveCaster == null) Bind(caster, source, Passive); }
        public override Effect DeepCopy(GameObject Parent)
        {
            var e = (QebMechFx)base.DeepCopy(Parent); e.CasterID = ""; e.Source = ""; e.casterCache = null; e.casterLost = true; return e;
        }
        // Evolve hook (C-EFFECT): every M4c effect the creature cast on itself is removed.
        public static void RemoveSelfCast(GameObject o)
        {
            if (o == null) return; string id = o.ID; var fx = o.Effects;
            for (int i = fx.Count - 1; i >= 0; i--) { if (i >= fx.Count) continue; var m = fx[i] as QebMechFx; if (m != null && m.CasterID == id && !(m is QebKillWatch)) o.RemoveEffect(m); }
        }
        public static T Find<T>(GameObject o, string source) where T : QebMechFx
        {
            if (o == null) return null; var fx = o.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var m = fx[i] as T; if (m != null && (source == null || m.Source == source)) return m; }
            return null;
        }
    }

    // C-EFFECT afflict (4.2): one instance per variant per bearer; stacks add up to Max and refresh the duration; at most
    // 6 distinct variants per bearer (the oldest is dropped). Per-stack stat deltas through this effect's StatShifter
    // (G-SPEED: Speed floor 1, contracted MoveSpeed no lower than -60; G-HP: frostbite keeps max HP >= 50% of base and
    // current HP >= 1). Ticks (gapped, drowning, explicit tick) run on the bearer's turn through the per-turn tick budget.
    [Serializable]
    public class QebAffliction : QebMechFx
    {
        public string Variant = "", TickType = "Physical";
        public int Stacks, Max = 5, Magnitude, TickLow, TickHigh, Stage, Rank = 1, LastThermal;
        public bool CapFired;
        [NonSerialized] long tickTurn = long.MinValue;
        public QebAffliction() { DisplayName = "afflicted"; Duration = 1; }

        public static QebAffliction On(GameObject h, string variant) { var fx = h.Effects; for (int i = 0; i < fx.Count; i++) { var a = fx[i] as QebAffliction; if (a != null && a.Variant == variant) return a; } return null; }
        public static bool Beneficial(string v) { return v == "contracted"; }
        public static int DefaultMax(string v)
        {
            switch (v)
            {
                case "buried": case "soaked": case "encrusted": case "rime": return 3;
                case "stretched": case "contracted": case "proclaimed": case "parched": case "seeded": case "staggered": case "mired": case "rung": return 1;
                case "unravelling": return 6;
                case "corroded": return 6;
                default: return 5;
            }
        }
        public static int DefaultTurns(string v) { return v == "lagging" ? 10 : v == "aged" ? 15 : v == "seeded" ? 6 : v == "parched" ? 6 : 5; }
        static string Display(string v)
        {
            switch (v)
            {
                case "dread": return "{{K|dread}}"; case "soaked": return "{{b|soaked}}"; case "rime": return "{{C|rime}}"; case "pressure": return "{{w|pressure}}";
                case "aged": return "{{y|aged}}"; case "gapped": return "{{m|gapped}}"; case "stretched": return "{{m|stretched}}"; case "contracted": return "{{G|contracted}}";
                case "unravelling": return "{{K|unravelling}}"; case "frostbite": return "{{C|frostbitten}}"; case "cracked": return "{{y|cracked}}"; case "drowning": return "{{B|drowning}}";
                case "seeded": return "{{g|seeded}}"; case "parched": return "{{w|parched}}"; case "buried": return "{{w|buried}}"; case "proclaimed": return "{{Y|proclaimed}}";
                case "lagging": return "{{c|lagging}}"; case "corroded": return "{{r|corroded}}"; case "chilled": return "{{C|chilled}}"; case "crushed": return "{{w|crushed}}";
                default: return v;
            }
        }
        public override int GetEffectType()
        {
            int fam;
            switch (Variant)
            {
                case "aged": fam = TYPE_METABOLIC | TYPE_TEMPORAL; break;
                case "parched": fam = TYPE_METABOLIC; break;
                case "cracked": case "corroded": fam = TYPE_STRUCTURAL; break;
                case "lagging": fam = TYPE_TEMPORAL; break;
                case "dread": fam = TYPE_MENTAL; break;
                case "drowning": fam = TYPE_RESPIRATORY; break;
                case "gapped": case "stretched": case "contracted": fam = TYPE_DIMENSIONAL; break;
                default: fam = TYPE_GENERAL; break;
            }
            return Beneficial(Variant) ? fam : fam | TYPE_NEGATIVE | TYPE_REMOVABLE;
        }
        // One sentence for an ability that places this affliction, and the amount as both it and the tooltip write it; null/"" without damage.
        internal static string TickText(string v, QebSpan tick, string type, int turns)
        {
            return tick.High <= 0 ? null : "While " + v + " lasts (" + turns + (turns == 1 ? " turn" : " turns") + "), it deals " + Amount(tick, type) + " each turn" + (v == "gapped" ? " per stack" : v == "drowning" ? " spent in liquid" : "") + ".";
        }
        static string Amount(QebSpan tick, string type) { return tick + (string.IsNullOrEmpty(type) ? "" : " " + type.ToLowerInvariant()) + " damage"; }
        public override string GetDetails()
        {
            int times = Variant == "gapped" ? Math.Max(1, Stacks) : 1; string harm = Amount(new QebSpan(TickLow * times, TickHigh * times), TickType) + " per turn";
            string s = Display(Variant) + (Max > 1 ? " x" + Stacks + "/" + Max : "") + ": ";
            switch (Variant)
            {
                case "dread": s += "-" + Stacks + " Willpower" + (Stacks >= 3 ? ", -2 DV" : ""); break;
                case "soaked": s += "Electric and Cold resistance -" + 10 * Stacks + ", Heat resistance +" + 10 * Stacks + ", fires go out"; break;
                case "rime": s += "MoveSpeed +" + 10 * Stacks + ", DV -" + Stacks; break;
                case "pressure": s += "Strength -" + Stacks + ", MoveSpeed +" + 5 * Stacks; break;
                case "aged": s += "Strength, Agility and Toughness -" + Stacks; break;
                case "gapped": case "drowning": s += harm + (Variant == "drowning" ? " while in liquid" : ""); break;
                case "crushed": s += TickLow + " damage per turn in the coils, DV -" + Magnitude; break;
                case "unravelling": s += "healing received -" + 10 * Stacks + "%"; break;
                case "frostbite": s += "max HP -" + 2 * Stacks + "%"; break;
                case "parched": s += "no natural regeneration"; break;
                case "lagging": s += "the next action costs 50 more energy"; break;
                default: s += "hindered"; break;
            }
            return s + (TickHigh > 0 && Variant != "gapped" && Variant != "drowning" ? ", " + harm : "") + ".";
        }
        // Add stacks (or create). capped = the cap was reached by this call for the first time.
        public static QebAffliction Add(GameObject h, GameObject caster, string source, string variant, int stacks, int max, int turns, int mag, int tickLow, int tickHigh, string tickType, int stage, int rank, out bool capped)
        {
            capped = false; if (h == null) return null;
            if (caster != null && !Beneficial(variant) && QebWorld.NpcSpares(caster, h)) return null;   // v0.6.3.1: stacking re-checks the relationship too
            QebAffliction found = null; int distinct = 0; QebAffliction oldest = null; var fx = h.Effects;
            for (int i = 0, n = fx.Count; i < n; i++)
            {
                var a = fx[i] as QebAffliction; if (a == null) continue;
                distinct++; if (oldest == null) oldest = a;
                if (a.Variant == variant) found = a;
            }
            if (found != null)
            {
                bool before = found.Stacks >= found.Max;
                found.Max = Math.Max(found.Max, max); found.Stacks = Math.Min(found.Max, found.Stacks + stacks);
                found.Duration = Math.Max(found.Duration, turns); found.Magnitude = mag != 0 ? mag : found.Magnitude;
                if (tickHigh > 0) { found.TickLow = tickLow; found.TickHigh = tickHigh; found.TickType = tickType; }
                found.Stage = stage; found.Rank = rank;
                if (caster != null) found.Bind(caster, source, found.Passive);   // also ends the "caster lost" state of the first caster
                found.Recompute();
                capped = !before && found.Stacks >= found.Max;
                return found;
            }
            if (distinct >= 6 && oldest != null) h.RemoveEffect(oldest);
            var e = new QebAffliction { Variant = variant, Max = Math.Max(1, max), Stacks = Math.Max(1, Math.Min(max, stacks)), Magnitude = mag, TickLow = tickLow, TickHigh = tickHigh, TickType = tickType ?? "Physical", Stage = stage, Rank = rank };
            e.Bind(caster, source, false); e.Duration = Math.Max(1, turns); e.DisplayName = Display(variant);
            if (!h.ApplyEffect(e, caster)) return null;
            capped = e.Stacks >= e.Max && e.Max > 1;
            return e;
        }
        public override bool Apply(GameObject obj)
        {
            if (obj == null || string.IsNullOrEmpty(Variant) || (!Beneficial(Variant) && HarmRefused(obj))) return false;
            var fx = obj.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var a = fx[i] as QebAffliction; if (a != null && a != this && a.Variant == Variant) return false; }
            Recompute();
            return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); base.Remove(obj); }
        public override Effect DeepCopy(GameObject Parent)
        {
            var e = (QebAffliction)base.DeepCopy(Parent); e.TickLow = 0; e.TickHigh = 0; e.CapFired = true; e.Magnitude = Variant == "stretched" || Variant == "contracted" ? Magnitude : 0; return e;
        }
        void Shift(string stat, int amount) { if (Object != null && Object.HasStat(stat)) StatShifter.SetStatShift(stat, amount); }
        // (Re)apply the per-stack deltas (SetStatShift updates in place; 0 removes).
        public void Recompute()
        {
            var o = Object; if (o == null) return;
            int s = Math.Max(0, Stacks);
            switch (Variant)
            {
                case "dread": Shift("Willpower", -s); Shift("DV", s >= 3 ? -2 : 0); break;
                case "soaked": Shift("ElectricResistance", -10 * s); Shift("ColdResistance", -10 * s); Shift("HeatResistance", 10 * s); break;
                case "rime": Shift("MoveSpeed", 10 * s); Shift("DV", -s); break;
                case "pressure": Shift("Strength", -s); Shift("MoveSpeed", 5 * s); break;
                case "aged": Shift("Strength", -s); Shift("Agility", -s); Shift("Toughness", -s); break;
                case "stretched": Shift("MoveSpeed", QudEvolutionBenchmark.QebMx.Clamp(Magnitude == 0 ? 25 : Math.Abs(Magnitude), 10, 60)); break;
                case "contracted": Shift("MoveSpeed", -QudEvolutionBenchmark.QebMx.Clamp(Magnitude == 0 ? 25 : Math.Abs(Magnitude), 5, 60)); break;   // G-SPEED: never faster than -60
                case "cracked": Shift("AV", -s); break;
                case "corroded": Shift("AV", -s); break;
                case "proclaimed": Shift("DV", -2); break;
                case "staggered": Shift("DV", -3); Shift("MoveSpeed", 10); break;
                case "encrusted": Shift("DV", -s); Shift("MoveSpeed", 10 * s); break;
                case "rung": Shift("DV", -3); Shift("Willpower", -2); break;
                case "crushed": Shift("DV", -Magnitude); break;
                case "mired": Shift("MoveSpeed", 20); Shift("DV", -2); break;
                case "buried": Shift("DV", -2 * s); Shift("MoveSpeed", 20 * s); break;
                case "chilled":
                    {
                        // G-SPEED: Speed never below 1 (the current shift is excluded from the base it reads).
                        int want = -Math.Abs(Magnitude == 0 ? 6 : Magnitude) * Math.Max(1, s);
                        int current = StatShifter.GetStatShift("Speed"), baseSpeed = o.Stat("Speed") - current;
                        Shift("Speed", Math.Max(want, Math.Min(0, 1 - baseSpeed)));
                    }
                    break;
                case "frostbite":
                    {
                        var hp = o.GetStat("Hitpoints"); if (hp == null) break;
                        int current = StatShifter.GetStatShift("Hitpoints", true);   // base-value shift: max HP (a non-base one would be healable Penalty)
                        int baseMax = QebVital.BareMax(hp); if (baseMax <= 0) break;
                        int want = -(baseMax * 2 * s + 99) / 100;
                        want = Math.Max(want, -baseMax / 2);                    // G-HP: max HP floor 50% of base
                        want = Math.Max(want, -(hp.Value - current - 1));        // G-HP: current HP stays >= 1
                        if (o.HasStat("Hitpoints")) StatShifter.SetStatShift("Hitpoints", Math.Min(0, want), true);
                    }
                    break;
            }
        }
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == BeforeBeginTakeActionEvent.ID || ID == BeforeTookDamageEvent.ID || ID == BeforeDeathRemovalEvent.ID || ID == GetEnergyCostEvent.ID || base.WantEvent(ID, cascade);
        }
        public override void Register(GameObject Object, IEventRegistrar Registrar)
        {
            if (Variant == "parched") { Registrar.Register("Regenerating"); Registrar.Register("Regenerating2"); }
            if (Variant == "unravelling") Registrar.Register("Healing");
            base.Register(Object, Registrar);
        }
        public override bool FireEvent(Event E)
        {
            // parched: natural regeneration vetoed (the Ill.cs pattern); unravelling: -10% healing received per stack.
            if (Duration > 0 && (E.ID == "Regenerating" || E.ID == "Regenerating2") && Variant == "parched") { E.SetParameter("Amount", 0); return E.ID != "Regenerating"; }
            if (Duration > 0 && E.ID == "Healing" && Variant == "unravelling")
                E.SetParameter("Amount", Math.Max(0, E.GetIntParameter("Amount") * (100 - Math.Min(90, 10 * Stacks)) / 100));
            return base.FireEvent(E);
        }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            var o = Object; long now = XRLCore.CurrentTurn;
            if (Duration > 0 && o != null && tickTurn != now)
            {
                tickTurn = now;
                // v0.6.3.1: a harmful variant cast by an NPC ends (and stops ticking) when its caster must now spare the bearer.
                if (!Beneficial(Variant) && SparedByCaster) { Duration = 0; return base.HandleEvent(E); }
                if (Variant == "crushed" && !InCoils(o)) { Duration = 0; return base.HandleEvent(E); }
                if (Variant == "soaked") { var p = o.Physics; if (p != null && p.IsAflame()) QebWorld.Extinguish(LiveCaster, o, QebPolicy.Indiscriminate, ref QudEvolutionBenchmark.QebMx.TickBudget()); }
                if (TickHigh > 0 && (Variant != "drowning" || InLiquid(o)))
                {
                    var caster = LiveCaster;
                    if (caster == null && OrphanedNpcEffect) return base.HandleEvent(E);   // v0.6.3.1: no damage on behalf of a vanished NPC caster
                    int amount = ApexCombat.Roll(TickLow, TickHigh) * (Variant == "gapped" ? Math.Max(1, Stacks) : 1);
                    var scope = QebScale.Enter(Stage, Rank);
                    try { QebWorld.Strike(caster, o, TickType, amount, 0, DisplayName, caster == null ? QebPolicy.Indiscriminate : QebPolicy.Precise, ref QudEvolutionBenchmark.QebMx.TickBudget()); }
                    finally { QebScale.Exit(scope); }
                }
                if (Variant == "seeded" && Duration == 1) Outgrow(o);
            }
            return base.HandleEvent(E);
        }
        // Last turn of a seed whose row states `survive_damage` (v0.9.4): one more bite, and what lives through it lets one mote out.
        // A bearer that dies of the bite died seeded: the death hatch below answers, never both.
        void Outgrow(GameObject o)
        {
            var t = QudEvolutionBenchmark.QebMechCatalog.Tech(Source); int v = t == null ? 0 : t.Params.At("survive_damage", Stage, 0);
            var caster = LiveCaster; if (v <= 0 || caster == null || !ApexCombat.Alive(o) || o.CurrentCell == null) return;
            var scope = QebScale.Enter(Stage, Rank);
            try { QebWorld.Strike(caster, o, TickType, QebMx.Scaled(QudEvolutionBenchmark.QebMechFamily.Support, Stage, Rank, v), 0, DisplayName, QebPolicy.Precise, ref QudEvolutionBenchmark.QebMx.TickBudget()); }
            finally { QebScale.Exit(scope); }
            if (ApexCombat.Alive(o) && o.CurrentCell != null) QueueHatch(caster, Source, o.CurrentCell, Stage, Rank, 1);
        }
        // The bond is there (on its last turn it has already counted down to 0) and its binder is beside the bearer.
        bool InCoils(GameObject o) { var r = Find<QebRooted>(o, null); var c = LiveCaster; return r != null && c != null && c.ID == r.CasterID && ApexGeo.Dist(c.CurrentCell, o.CurrentCell) <= 1; }
        static bool InLiquid(GameObject o) { var c = o.CurrentCell; return c != null && c.HasObjectWithPart("LiquidVolume"); }
        // cracked: the next Heat packet after Cold (or the reverse) deals +25% once.
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            if (Variant == "cracked" && Duration > 0 && E.Damage != null && E.Damage.Amount > 0)
            {
                int now = QudEvolutionBenchmark.QebMx.IsHeat(E.Damage) ? 1 : QudEvolutionBenchmark.QebMx.IsCold(E.Damage) ? 2 : 0;
                if (now != 0 && LastThermal != 0 && now != LastThermal) { E.Damage.Amount += Math.Max(1, E.Damage.Amount / 4); LastThermal = 0; }
                else if (now != 0) LastThermal = now;
            }
            return base.HandleEvent(E);
        }
        // lagging: +50 energy on the bearer's next action, one stack consumed per action.
        public override bool HandleEvent(GetEnergyCostEvent E)
        {
            if (Variant == "lagging" && Duration > 0 && Stacks > 0 && !E.Passive && E.Actor == Object && E.Amount > 0)
            {
                E.LinearReduction -= 50; Stacks--;
                if (Stacks <= 0) Duration = 0;
            }
            return base.HandleEvent(E);
        }
        // seeded: the death queues one hatch (spawn, late bound) in the corpse's cell; refused across zones (G-ZONE).
        public override bool HandleEvent(BeforeDeathRemovalEvent E)
        {
            if (Variant == "seeded" && E.Dying == Object) { var caster = LiveCaster; var cell = Object.CurrentCell; if (caster != null && cell != null) { var t = QudEvolutionBenchmark.QebMechCatalog.Tech(Source); QueueHatch(caster, Source, cell, Stage, Rank, t == null ? 0 : t.Params.At("hatch_on_death", Stage, 0)); } }
            return base.HandleEvent(E);
        }

        // ---------------- seeded hatch queue (8 slots, drained at the end of the player turn) ----------------
        struct Hatch { public GameObject Caster; public string Source; public Cell Cell; public int Stage, Rank, Motes; public long Turn; }
        static readonly Hatch[] hatches = new Hatch[8]; static int hatchCount; static XRLGame hatchGame;
        static void QueueHatch(GameObject caster, string source, Cell cell, int stage, int rank, int motes)
        {
            if (hatchGame != The.Game) { ResetPending(); hatchGame = The.Game; }
            if (hatchCount >= hatches.Length) return;
            hatches[hatchCount++] = new Hatch { Caster = caster, Source = source, Cell = cell, Stage = stage, Rank = rank, Motes = motes, Turn = XRLCore.CurrentTurn };
        }
        public static void ResetPending() { for (int i = 0; i < hatches.Length; i++) hatches[i] = default(Hatch); hatchCount = 0; }
        internal static void DrainHatches(XRLCore core)
        {
            if (hatchCount == 0) return;
            if (hatchGame != The.Game) { ResetPending(); return; }
            int n = hatchCount; hatchCount = 0; long now = XRLCore.CurrentTurn;
            for (int i = 0; i < n; i++)
            {
                var h = hatches[i]; hatches[i] = default(Hatch);
                if (now - h.Turn > 2 || h.Cell == null || !ApexCombat.Alive(h.Caster) || h.Caster.CurrentZone != h.Cell.ParentZone) continue;   // G-ZONE
                if (h.Motes > 0) { Motes(h.Caster, h.Source, h.Cell, h.Motes); continue; }
                var tech = QudEvolutionBenchmark.QebMechCatalog.Tech(h.Source); var info = QudEvolutionBenchmark.QebMechanics.Info("spawn");
                if (tech == null || info == null || info.Handler == null || QudEvolutionBenchmark.QebMechanics.Depth >= QudEvolutionBenchmark.QebMechanics.MaxDepth) continue;
                var c = QudEvolutionBenchmark.QebMechanics.Begin(h.Caster, tech, null, h.Stage, h.Rank, QudEvolutionBenchmark.QebMechPhase.Reaction, QudEvolutionBenchmark.QebMechFamily.Starter);
                try
                {
                    c.Cursor = h.Cell; c.Budget = QudEvolutionBenchmark.QebMx.TickBudget();
                    var atom = HatchAtom(tech.Id.IndexOf("kirin", StringComparison.Ordinal) >= 0 ? "plant" : "drone");   // qeb.spawn.plant (kirin.seeded) / qeb.spawn.drone (hive.brood-seed)
                    c.Atom = atom; var scope = QebScale.Enter(h.Stage, h.Rank);
                    try { info.Handler(c, atom); } finally { QebScale.Exit(scope); }
                    QudEvolutionBenchmark.QebMx.TickBudget() = c.Budget;
                }
                catch (Exception e) { QudEvolutionBenchmark.QebMechanics.Faults++; MetricsManager.LogWarning("QEB seeded hatch failed: " + e.Message); }
                finally { QudEvolutionBenchmark.QebMechanics.End(c); }
            }
        }
        // A stated number of motes in and around the cell, under the brood's own cap (v0.9.4).
        static void Motes(GameObject caster, string source, Cell cell, int n)
        {
            string why;
            for (int i = 0; i < 9 && n > 0; i++)
            {
                int k = i == 0 ? 4 : i <= 4 ? i - 1 : i;   // the cell itself first, then the eight around it
                var at = ApexGeo.At(cell.ParentZone, cell.X + k % 3 - 1, cell.Y + k / 3 - 1); if (at == null) continue;
                if (QudEvolutionBenchmark.QebSpawnFactory.Create(caster, "drone", at, 20, QebPolicy.Discriminating, ref QudEvolutionBenchmark.QebMx.TickBudget(), out why, source) != null) n--;
            }
        }
        static QudEvolutionBenchmark.QebMechAtom droneAtom, plantAtom;
        static QudEvolutionBenchmark.QebMechAtom HatchAtom(string kind)
        {
            var a = kind == "plant" ? plantAtom : droneAtom; if (a != null) return a;
            var p = new QudEvolutionBenchmark.QebMechParams(null); p.Set("kind", kind); p.Set("count", "1"); p.Set("turns", "20"); p.Set("cell_rule", "target cell"); p.Set("ai", "ally");
            a = new QudEvolutionBenchmark.QebMechAtom { Id = "spawn", Raw = "spawn", Index = 1, Params = p };
            if (kind == "plant") plantAtom = a; else droneAtom = a;
            return a;
        }
    }

    // C-EFFECT mark.named (4.2): a serialized named mark (Indicted, Accused, Witnessed, Verdict, Named, Sentenced) storing
    // the caster ID. Bonus applies only to the same caster's later techniques (QebNamedMark.BonusPct). At most 3 named
    // marks per bearer (the oldest is dropped); separate from the transient law `mark` counter. Ends when the caster
    // is dead or cannot be resolved in the bearer's zone (checked on the bearer's turn).
    [Serializable]
    public class QebNamedMark : QebMechFx
    {
        public string Name = "Named"; public int Bonus;
        public QebNamedMark() { DisplayName = "named"; Duration = 1; }
        static readonly string[] names = { "Indicted", "Accused", "Witnessed", "Verdict", "Named", "Sentenced" };
        public static string NormalizeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            for (int i = 0; i < names.Length; i++) if (s.IndexOf(names[i], StringComparison.OrdinalIgnoreCase) >= 0) return names[i];   // "Verdict|Witnessed|Indicted" -> first listed
            return null;
        }
        public static int DefaultBonus(string name) { return name == "Indicted" || name == "Sentenced" ? 50 : name == "Verdict" ? 25 : 20; }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE; }   // harmful bit, no damage; not REMOVABLE
        public override string GetDetails() { return Name + " by another: their techniques gain +" + Bonus + "% against this creature."; }
        public static bool Grant(GameObject h, GameObject caster, string source, string name, int turns, int bonus)
        {
            if (h == null || caster == null) return false;
            QebNamedMark found = null, oldest = null; int count = 0; var fx = h.Effects; string cid = caster.ID;
            for (int i = 0, n = fx.Count; i < n; i++)
            {
                var m = fx[i] as QebNamedMark; if (m == null) continue;
                count++; if (oldest == null) oldest = m;
                if (m.Name == name && m.CasterID == cid) found = m;
            }
            if (found != null) { found.Duration = Math.Max(found.Duration, turns); found.Bonus = Math.Max(found.Bonus, bonus); return true; }
            if (count >= 3 && oldest != null) h.RemoveEffect(oldest);
            var e = new QebNamedMark { Name = name, Bonus = bonus };
            e.Bind(caster, source, false); e.Duration = Math.Max(1, turns); e.DisplayName = "{{R|" + name.ToLowerInvariant() + "}}";
            return h.ApplyEffect(e, caster);
        }
        public override bool Apply(GameObject obj)
        {
            var fx = obj.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var m = fx[i] as QebNamedMark; if (m != null && m != this && m.Name == Name && m.CasterID == CasterID) return false; }
            return true;
        }
        // An ability that states a figure of its own for a marked foe has paid the mark already while it strikes that foe.
        [NonSerialized] public static GameObject Paid;
        /// <summary>Percent that a technique of this caster deals more to the marked creature: the best of its marks.
        /// row: an ultimate that states a figure of its own for the foes it finds marked or guilty ("The Indicted take +35%") counts by that figure.</summary>
        public static int BonusPct(GameObject caster, GameObject target, QebMechParams row = null, int stage = 0)
        {
            if (caster == null || target == null || caster == target || target == Paid) return 0; var fx = target.Effects; int best = 0; string cid = null;
            for (int i = 0, n = fx.Count; i < n; i++) { var m = fx[i] as QebNamedMark; if (m == null || m.Duration <= 0) continue; int more = m.Bonus; if (row != null) { more = row.At(m.Name.ToLowerInvariant() + "_bonus_pct", stage, m.Name == "Verdict" || m.Name == "Witnessed" ? row.At("guilty_bonus_pct", stage, more) : more); } if (more <= best) continue; if (cid == null) cid = caster.ID; if (m.CasterID == cid) best = more; }
            if (row != null && row.Has("guilty_bonus_pct") && QebLedger.Sum(caster, target) > 0) best = Math.Max(best, row.At("guilty_bonus_pct", stage, 0));
            return Math.Min(100, best);
        }
        public static bool Has(GameObject caster, GameObject target, string name = null)
        {
            if (target == null) return false; var fx = target.Effects; string cid = caster == null ? null : caster.ID;
            for (int i = 0, n = fx.Count; i < n; i++) { var m = fx[i] as QebNamedMark; if (m != null && m.Duration > 0 && (cid == null || m.CasterID == cid) && (name == null || m.Name == name)) return true; }
            return false;
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Duration > 0 && Caster == null) Duration = 0;   // the caster died or is unresolvable: the mark expires
            else if (Duration > 0) { var c = Caster; if (c != null && !ApexCombat.Alive(c)) Duration = 0; }
            return base.HandleEvent(E);
        }
    }
}
