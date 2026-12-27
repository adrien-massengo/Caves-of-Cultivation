using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4c QebMechanicsVitality: MECHANICS_LIBRARY.md section 4.4 (heal, drain, HP shift, intake, redirect, retaliate).
//
// Registered ids (QebVitalityModule): heal, drain, hp-shift, devour, absorb.intake, redirect, retaliate, blood-price.
// Saved state: NEW effect classes (QebMechRegen, QebMechHpShift, QebIntake, QebRedirect, QebRetaliate; QebMechFx,
//   Schema 1) and the C-COUNTER int property qeb.mech.Reserve (absorb.intake; cap per technique, hard cap 200;
//   on evolution kept only for the void/draconic/kirin lineages). Native LifeDrain is serialized by the game.
// Transient state (QebVital): per-turn heal tally (G-HP 25% of max HP per target per turn from all library heals) and
//   per-turn redirect intake tally (the caster never takes more than 50% of its max HP per turn through redirect).
// Native basis (decompile of build 2.0.211.57):
//   GameObject.Heal(int Amount, bool Message, bool FloatText, bool RandomMinimum) fires "Healing" (GameObject.cs:3391);
//     mod call site QebMutations.cs:353.
//   LifeDrain(int Duration, int Level, string DamagePerRound, GameObject Drainer); ends when the drainer has no
//     hitpoints (XRL.World.Effects/LifeDrain.cs:28, :175-178).
//   BeforeTookDamageEvent (pre-HP, Damage.Amount writable; the QebApexWard pattern, QebApexEffects.cs) is the
//     redirect/intake hook, so the library's heal-back fallback is not needed. TookDamageEvent drives retaliate.
//   Effect.CanEffectTypeBeAppliedTo(TYPE_CIRCULATORY) = the "Bleeds" int property (Effect.cs:276-292): bloodless veto.
//   GameObject.HasTag("Corpse") (blueprint tag, BecomesKnownFor.cs:43), Destroy(string, bool) (GameObject.cs:4048),
//     Inventory.Objects (Inventory.cs:21).
// Every reaction packet goes through QebMx.React (deferred QebWorld.Strike with its K-4 family).
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public static class QebVital
    {
        static long turn = long.MinValue; static XRLGame game;
        static readonly Dictionary<int, int> healed = new Dictionary<int, int>(64), burden = new Dictionary<int, int>(16);
        static void Roll()
        {
            long now = XRLCore.CurrentTurn;
            if (now != turn || game != The.Game) { turn = now; game = The.Game; healed.Clear(); burden.Clear(); }
        }
        // True while a blood price is being paid: the caster's own redirect/intake effects ignore that packet.
        public static bool SelfPay;
        public static int MaxHP(GameObject o) { var hp = o == null ? null : o.GetStat("Hitpoints"); return hp == null ? 0 : Math.Max(1, hp.BaseValue); }
        // Max HP without anybody's shifts, ours or another mod's. Every share of ours is reckoned from it: from BaseValue, a
        // stranger's share that follows ours would change ours at the next recompute, and ours would no longer fit when it goes.
        public static int BareMax(Statistic hp)
        {
            if (hp == null) return 0; int n = hp.BaseValue; var s = hp.Shifts;
            if (s != null) for (int i = 0, c = s.Count; i < c; i++) { var x = s[i]; if (x.BaseValue) n -= x.Amount; }
            return n;
        }
        // One library heal (G-HP heal cap: 25% of max HP per target per game turn from all library sources). Returns HP
        // restored. overflowToWard: the part beyond missing HP tops an existing QebApexWard pool (at most +20).
        /// <summary>Healing out of what an ultimate deals: brings the creature to "due" in all, over the fronts. The stated share comes whole: the bound of a quarter of the health for each turn does not hold here (the user, 2026-12-27: "the life drains should heal their stated share").</summary>
        public static int HealUpTo(QebMechContext c, GameObject t, int due)
        {
            int had = 0; if (c.Given != null) c.Given.TryGetValue(t, out had); if (due <= had) return 0;
            int got = Heal(c.Actor, t, due - had, false, true); if (got > 0 && c.Given != null) c.Given[t] = had + got; return got;
        }
        public static int Heal(GameObject healer, GameObject t, int amount, bool overflowToWard = false, bool whole = false)
        {
            if (amount <= 0 || !ApexCombat.Alive(t)) return 0;
            var hp = t.GetStat("Hitpoints"); if (hp == null) return 0;
            Roll(); int used; healed.TryGetValue(t.BaseID, out used);
            int room = whole ? amount : Math.Max(1, MaxHP(t) / 4) - used; if (room <= 0) return 0;
            int want = Math.Min(amount, room), missing = Math.Max(0, MaxHP(t) - hp.Value), got = 0;
            if (missing > 0) got = Math.Max(0, t.Heal(Math.Min(want, missing), false, true, false));
            if (!whole) healed[t.BaseID] = used + want;
            if (overflowToWard && want > got) { var w = t.GetEffect<QebApexWard>(); if (w != null) w.Pool += Math.Min(20, want - got); }
            return got;
        }
        // Remaining redirect intake the recipient may take this turn (50% of its max HP).
        public static int BurdenRoom(GameObject o) { Roll(); int used; burden.TryGetValue(o.BaseID, out used); return Math.Max(0, MaxHP(o) / 2 - used); }
        public static void BurdenAdd(GameObject o, int n) { Roll(); int used; burden.TryGetValue(o.BaseID, out used); burden[o.BaseID] = used + n; }

        // C-COUNTER Reserve (absorb.intake): serialized int property, capped per call (cap) and at 200 overall.
        public const string ReserveKey = "qeb.mech.Reserve";
        public const string Life = "Hitpoints";   // QebIntake.Row of an intake that heals its owner by what it took (mode="heal")
        public static int Reserve(GameObject o) { return o == null ? 0 : Math.Max(0, Math.Min(200, o.GetIntProperty(ReserveKey, 0))); }
        public static int ReserveAdd(GameObject o, int n, int cap)
        {
            if (o == null) return 0;
            int v = Math.Max(0, Math.Min(Math.Min(200, Math.Max(1, cap)), Reserve(o) + n));
            if (n < 0) v = Math.Max(0, Reserve(o) + n);
            if (v == 0) o.RemoveIntProperty(ReserveKey); else o.SetIntProperty(ReserveKey, v);
            return v;
        }
        // Bloodless/inanimate: no drain heal (no hitpoints, no Brain, does not bleed, or a bloodless veto).
        public static bool SeededOrEntwined(GameObject h)
        {
            if (h == null) return false; var fx = h.Effects;
            for (int i = 0, n = fx.Count; i < n; i++)
            {
                if (fx[i] is XRL.World.Effects.QebRooted && fx[i].Duration > 0) return true;
                var af = fx[i] as XRL.World.Effects.QebAffliction; if (af != null && af.Duration > 0 && af.Variant == "seeded") return true;
            }
            return false;
        }
        public static bool Drainable(GameObject h)
        {
            return h != null && h.Brain != null && h.GetStat("Hitpoints") != null && Effect.CanEffectTypeBeAppliedTo(Effect.TYPE_CIRCULATORY, h) && !QebVeto.Blocks(h, Effect.TYPE_CIRCULATORY);
        }
        public static bool Covers(string families, Damage d)
        {
            if (string.IsNullOrEmpty(families) || families == "all" || families == "All" || d == null) return true;
            if (QebMx.ListHas(families, "Heat") && d.IsHeatDamage()) return true;
            if (QebMx.ListHas(families, "Cold") && d.IsColdDamage()) return true;
            if (QebMx.ListHas(families, "Electric") && d.IsElectricDamage()) return true;
            if (QebMx.ListHas(families, "Acid") && d.IsAcidDamage()) return true;
            if (QebMx.ListHas(families, "Mental") && d.HasAttribute("Mental")) return true;
            if (QebMx.ListHas(families, "Disintegration") && d.HasAttribute("Disintegration")) return true;
            if (QebMx.ListHas(families, "Physical") && !d.IsHeatDamage() && !d.IsColdDamage() && !d.IsElectricDamage() && !d.IsAcidDamage() && !d.HasAttribute("Mental")) return true;
            return false;
        }
    }

    public sealed class QebVitalityModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("heal", Heal, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("drain", Drain, QebMechFlags.Harmful | QebMechFlags.Notes, null, DrainCheck);
            QebMechanics.Register("hp-shift", HpShift, QebMechFlags.Beneficial | QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("devour", Devour, QebMechFlags.Beneficial | QebMechFlags.Notes, null, DevourCheck);
            QebMechanics.Register("absorb.intake", Intake, QebMechFlags.Beneficial | QebMechFlags.Harmful | QebMechFlags.Notes, null, IntakeCheck);
            QebMechanics.Register("redirect", Redirect, QebMechFlags.Beneficial | QebMechFlags.Harmful | QebMechFlags.Notes, null, RedirectCheck);
            QebMechanics.Register("retaliate", Retaliate, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("blood-price", BloodPrice, QebMechFlags.Harmful | QebMechFlags.Notes, null, BloodCheck);
            QebMechanics.AddHook(QebMechHookKind.Evolve, OnEvolve);
        }
        // C-COUNTER: Reserve survives an evolution only into a lineage that uses absorb.intake.
        static void OnEvolve(GameObject o)
        {
            string l = QebMx.LineageOf(o);
            if (l != "void" && l != "draconic" && l != "kirin" && o.GetIntProperty(QebVital.ReserveKey, 0) != 0) o.RemoveIntProperty(QebVital.ReserveKey);
        }
        static bool LawPhase(QebMechContext c) { return c.Phase == QebMechPhase.DomainBeat || c.Phase == QebMechPhase.UltimateFront; }

        // ---------------- heal ----------------
        // M7 (run mech-a10): on an explicit cast a heal rider without numbers of its own used to heal every ally a flat
        // default (about 24 at stage 5). All ten such rows state a derived heal instead, so the rider now heals what
        // the row states where the library can know it, and nothing otherwise:
        //   ally_heal_pct_of_dealt / heal_ally_pct_of_dealt: that share of the damage this cast dealt, to the
        //     most-injured ally within heal_radius (default 5) of the caster;
        //   heal_pct_of_recorded: that share of the harm each ally's ledger watch has seen it take (then forgotten);
        //   anything else (per cell drunk, per stack, per ball, of Reserve spent): the resolver's own business.
        static readonly string[] HealOwn = { "pct", "amount", "value", "heal", "regen" }, HealOfDealt = { "ally_heal_pct_of_dealt", "heal_ally_pct_of_dealt" }, HealCaps = { "ally_heal_cap", "heal_cap" };
        static bool OwnHeal(QebMechAtom a) { for (int i = 0; i < HealOwn.Length; i++) if (a.Params.Has(HealOwn[i])) return true; return false; }
        static int DerivedHeal(QebMechContext c)
        {
            var rp = c.Tech.Params; int cap = 0;
            for (int i = 0; i < HealCaps.Length; i++) if (rp.Has(HealCaps[i])) { cap = c.Scale(rp.At(HealCaps[i], c.Stage, 0)); break; }
            if (c.Facts != null)
            {
                for (int i = 0; i < HealOfDealt.Length; i++) if (rp.Has(HealOfDealt[i])) return c.Note("share", QebMx.Clamp(rp.At(HealOfDealt[i], c.Stage, 0), 0, 100), "most", cap, "radius", QebMx.Clamp(rp.At("heal_radius", c.Stage, 5), 1, 12));
                return rp.Has("heal_pct_of_recorded") ? c.Note("share", QebMx.Clamp(rp.At("heal_pct_of_recorded", c.Stage, 0), 0, 100), "most", cap) : 0;
            }
            for (int i = 0; i < HealOfDealt.Length; i++)
            {
                if (!rp.Has(HealOfDealt[i])) continue;
                int amt = c.Dealt * QebMx.Clamp(rp.At(HealOfDealt[i], c.Stage, 0), 0, 100) / 100; if (cap > 0) amt = Math.Min(cap, amt);
                if (amt <= 0 || c.Origin == null) return 0;
                int radius = QebMx.Clamp(rp.At("heal_radius", c.Stage, 5), 1, 12), worst = 0; GameObject best = null; var z = c.Origin.ParentZone;
                for (int dy = -radius; dy <= radius; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        var cell = ApexGeo.At(z, c.Origin.X + dx, c.Origin.Y + dy); if (cell == null) continue; var objs = cell.Objects;
                        for (int k = 0, m = objs.Count; k < m; k++)
                        {
                            var f = objs[k]; if (f == c.Actor || f.Brain == null || !QebMx.Help(c, f)) continue;
                            var hp = f.GetStat("Hitpoints"); int missing = hp == null ? 0 : hp.Penalty; if (missing > worst) { worst = missing; best = f; }
                        }
                    }
                return best != null && QebVital.Heal(c.Actor, best, amt) > 0 ? 1 : 0;
            }
            if (rp.Has("heal_pct_of_recorded"))
            {
                int pct = QebMx.Clamp(rp.At("heal_pct_of_recorded", c.Stage, 0), 0, 100), n = 0; var list = QebMx.Friends(c);
                for (int i = 0; i < list.Count; i++)
                {
                    var f = list[i]; if (!QebMx.Help(c, f)) continue;
                    int amt = QebLedgerWatch.TakenBy(f, c.Actor) * pct / 100; if (cap > 0) amt = Math.Min(cap, amt);
                    if (amt > 0 && QebVital.Heal(c.Actor, f, amt) > 0) { n++; QebLedgerWatch.Forget(f, c.Actor); }
                }
                return n;
            }
            return 0;
        }
        static int Heal(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            // M7 (run mech-a7): "when the field expires they heal ..." (stasis+heal): the heal is the release of the hold
            // (QebStasisHold), so the rider adds nothing now. Before, it also healed its default amount at once.
            if (c.AtomIndex > 0 && c.Tech.Params.Has("release_heal")) return c.Facts != null ? c.Note() : 0;
            if (c.AtomIndex > 0 && c.Phase == QebMechPhase.Cast && !OwnHeal(a)) return DerivedHeal(c);
            int pct = QebMx.Num(c, a, "pct", 0);
            int amount = c.Scale(QebMx.Num(c, a, "amount", QebMx.Num(c, a, "value", QebMx.Num(c, a, "heal", 4 + 2 * c.Stage))));
            int cap = QebMx.Num(c, a, "cap", 0), regen = QebMx.Num(c, a, "regen", 0), regenTurns = QebMx.Clamp(QebMx.Num(c, a, "regen_turns", 0), 0, 30);
            bool overflow = c.Flag(a, "overflow", false);
            if (c.Facts != null) return c.Note("amount", pct > 0 ? 0 : cap > 0 ? Math.Min(cap, amount) : amount, "share", pct, "most", cap, "regen", regenTurns > 0 ? c.Scale(regen) : 0, "regen_turns", regen > 0 ? regenTurns : 0);
            int n = 0, targets = c.Tech.Geometry == QebMechGeo.Self && c.Radius == 0 ? 1 : c.Cap + 4; var list = QebMx.Friends(c);
            // What the ultimates state (v1.3.0): of = "dealt" (pct of what this front dealt, shared among all), "wounds" (pct of what each lacks),
            // "kills" (amount for each kill of this front, at most three), "springs" (amount for each spring within 2); target = "brood": own drones only.
            string of = c.Str(a, "of", null); int kills = of == "kills" ? Math.Min(3, c.FrontKills) : 0, share = of == "dealt" ? (c.DealtBefore + c.FrontDealt) * pct / 100 / Math.Max(1, list.Count) : 0;
            if (of == "dealt") { foreach (var f in list) if (QebMx.Help(c, f) && QebVital.HealUpTo(c, f, cap > 0 ? Math.Min(cap, share) : share) > 0) n++; return n; }   // the cap holds for the whole ultimate
            if (of == "kills" && kills == 0) return 0;
            if (c.Str(a, "target", null) == "brood") { list = new List<GameObject>(16); QebMechanics.SpawnLive(c.Actor, list); }
            if (pct >= 100 && c.Str(a, "target", null) == "brood") { foreach (var d in list) if (QebMx.Help(c, d) && d.GetStat("Hitpoints").Penalty > 0) { d.Heal(d.GetStat("Hitpoints").Penalty, false, true, false); n++; } return n; }   // "your whole brood is healed": drones know no quarter a turn
            for (int i = 0; i < list.Count && n < targets; i++)
            {
                var f = list[i]; if (!QebMx.Help(c, f)) continue;   // never hostiles (beneficial inversion)
                int amt = pct > 0 ? QebVital.MaxHP(f) * pct / 100 : amount;
                if (of == "wounds") amt = f.GetStat("Hitpoints").Penalty * pct / 100; else if (of == "kills") amt = amount * kills; else if (of == "springs") amt = amount * Springs(f.CurrentCell);
                if (cap > 0) amt = Math.Min(cap, amt); if (of != null && amt <= 0) continue;
                if (c.Phase == QebMechPhase.UltimateFront && c.Flag(a, "spread", false)) { int quarter = Math.Max(1, QebVital.MaxHP(f) / 4); amt = Math.Min(quarter, amt - quarter * c.Beat); if (amt <= 0) continue; }   // more than the quarter that a turn can heal: the rest with the next fronts
                bool did = QebVital.Heal(c.Actor, f, amt, overflow) > 0;
                if (regen > 0 && regenTurns > 0 && c.Charge(QebCharge.Effects) && QebMechRegen.Grant(f, c.Actor, c.Tech.Id, c.Scale(regen), regenTurns)) did = true;
                if (did) n++;
            }
            return n;
        }

        static int Springs(Cell at)
        {
            int n = 0; if (at == null) return 0;
            for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { var cell = ApexGeo.At(at.ParentZone, at.X + dx, at.Y + dy); if (cell != null && QebSpawnFactory.KindAt(cell, "spring") != null) n++; }
            return n;
        }

        // ---------------- drain ----------------
        static readonly ConcurrentDictionary<string, string[]> diceLists = new ConcurrentDictionary<string, string[]>(StringComparer.Ordinal);
        static string Dice(QebMechContext c, QebMechAtom a, string def)
        {
            var p = (a ?? c.Atom).Params;
            string s = p.Str("damage_per_round") ?? p.Str("life_drain.DamagePerRound") ?? p.Str("lifedrain_damage_per_round");
            if (s == null && c.Tech != null) { p = c.Tech.Params; s = p.Str("lifedrain.per_round") ?? p.Str("lifedrain.damage_per_round"); }   // row-level (M7)
            if (s == null) return def;
            if (s.IndexOf('d') < 0 && s.IndexOf('|') < 0 && s.IndexOf(',') < 0) return s;   // one plain number
            string[] parts;
            if (!diceLists.TryGetValue(s, out parts)) { parts = s.Split(s.IndexOf('|') >= 0 ? '|' : ','); for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim(); if (diceLists.Count < 256) diceLists[s] = parts; }
            if (parts.Length == 0) return def;
            return parts[QebMx.Clamp(QebMx.StageIndex(p, parts.Length, c.Stage), 0, parts.Length - 1)];
        }
        static string DrainCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0) return null;
            // M7e (run mech-a14): "every Seeded or Entwined hostile" with none in reach committed and did nothing.
            if (c.Phase == QebMechPhase.Cast && c.Str(a, "mode", null) == "lifedrain" && c.Actor != null)
            {
                string only = c.Tech.Params.Str("targets"); if (only == null || only.IndexOf("Seeded", StringComparison.OrdinalIgnoreCase) < 0) return null;
                var o = c.Origin ?? c.Actor.CurrentCell; if (o == null) return null;
                int r = Math.Max(1, Math.Min(12, c.Radius > 0 ? c.Radius : c.Tech.Radius(c.Stage)));
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        var cell = ApexGeo.At(o.ParentZone, o.X + dx, o.Y + dy); if (cell == null) continue;
                        foreach (var h in ApexCombat.Creatures(cell, c.Actor)) if (!QebWorld.Ally(c.Actor, h) && QebVital.SeededOrEntwined(h)) return null;
                    }
                return "no Seeded or Entwined creature is within " + r + ".";
            }
            if (c.Str(a, "mode", null) != "thread") return null;
            return QebLattice.JewelsOf(c.Actor) > 0 ? null : "your lattice holds no jewel to salt.";
        }
        static int Drain(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string mode = c.Str(a, "mode", "strike");
            // M7 (run mech-a10): a drain rider of an explicit cast with no parameters of its own. Rows that state the
            // native effect ("native LifeDrain feeds you from it for 3 turns": lifedrain.duration, lifedrain.per_round)
            // got a share-of-damage heal instead and no effect; rows whose earlier atoms dealt nothing got an unstated
            // default packet. Now: the stated LifeDrain on the creatures this cast struck (all gathered hostiles when it
            // struck nobody by design, e.g. a pocket), or nothing when the cast dealt nothing.
            bool bare = c.AtomIndex > 0 && c.Phase == QebMechPhase.Cast && !a.Params.Has("mode") && !a.Params.Has("pct") && !a.Params.Has("damage") && !a.Params.Has("spec") && !a.Params.Has("value");
            bool rowDrain = bare && (c.Tech.Params.Has("lifedrain.duration") || c.Tech.Params.Has("lifedrain.per_round") || c.Tech.Params.Has("lifedrain.damage_per_round"));
            if (rowDrain)
            {
                int dur = QebMx.Clamp(c.Tech.Params.At("lifedrain.duration", c.Stage, 3), 1, 30), m = 0; string dice = Dice(c, a, "1d4");
                if (c.Facts != null) return c.Note("turns", dur, "per_turn", QebTps.Spread(dice, c.Rank, c.Stage));
                var hit = c.Struck.Count > 0 || c.Dealt > 0 ? c.Struck : c.Victims;
                for (int i = 0; i < hit.Count; i++)
                {
                    var h = hit[i]; if (!QebMx.Harm(c, h) || !QebVital.Drainable(h)) continue;
                    if (h.HasEffect<XRL.World.Effects.LifeDrain>() || !c.Charge(QebCharge.Effects)) continue;
                    if (h.ApplyEffect(new XRL.World.Effects.LifeDrain(dur, Math.Max(1, c.Rank), dice, c.Actor), c.Actor)) m++;
                }
                return m;
            }
            if (bare && c.Dealt <= 0 && c.Facts == null) return 0;
            // M7e: a drink row states its heal per cell and no share of damage (draconic jiao.demonic support).
            if (bare && !c.Tech.Params.Has("drain_pct") && c.Tech.Params.Has("heal_per_cell")) return c.Facts != null ? c.Note() : 0;
            if (mode == "thread")
            {
                // lattice.demonic support: the lattice itself drains for a while (QebLattice.Pulse); nothing is struck now.
                if (LawPhase(c) || c.Phase == QebMechPhase.Reaction) return 0;
                int turns = QebMx.Clamp(QebMx.Num(c, a, "duration_by_rank", QebMx.Num(c, a, "duration", 8)), 1, 20); string hunger = c.Stage >= 5 ? "1d8+4" : c.Stage == 4 ? "1d6+3" : "1d4+2";
                if (c.Facts != null) return c.Note("turns", turns, "per_turn", QebTps.Spread(hunger, c.Rank, c.Stage));
                if (QebLattice.JewelsOf(c.Actor) == 0) { if (a.Index == 0) { c.Reason = "your lattice holds no jewel to salt."; return -1; } return 0; }
                if (!QebLattice.Salt(c.Actor, turns, c.Rank, hunger)) return 0;
                if (c.AtomIndex == 0) c.Message = c.Label + ": your threads hunger for " + turns + " turns.";
                return 1;
            }
            int pct = QebMx.Clamp(QebMx.Pct(c, a, "pct", QebMx.Pct(c, a, "self_heal_fraction", bare ? c.Tech.Params.At("drain_pct", c.Stage, 25) : 25)), 0, 100);
            int healCap = QebMx.Num(c, a, "self_heal_cap_per_beat", 0);
            var list = c.Victims; int n = 0;
            if (mode == "lifedrain")
            {
                int dur = QebMx.Clamp(QebMx.Num(c, a, "duration", QebMx.Num(c, a, "life_drain.Duration", QebMx.Num(c, a, "lifedrain_duration", 4 + c.Stage))), 1, 30);
                string dpr = Dice(c, a, "1d" + (2 + 2 * Math.Min(3, c.Stage / 2)));
                if (c.Facts != null) return c.Note("turns", dur, "per_turn", QebTps.Spread(dpr, c.Rank, c.Stage), "dc", QebMx.Dc(c, a, null, 14 + c.Stage));
                // M7e (run mech-a12, kirin verdant.demonic support): "Every Seeded or Entwined hostile" drained all seven.
                string only = c.Tech.Params.Str("targets"); bool rooted = only != null && only.IndexOf("Seeded", StringComparison.OrdinalIgnoreCase) >= 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i]; if (!QebMx.Harm(c, h) || !QebVital.Drainable(h)) continue;
                    if (rooted && !QebVital.SeededOrEntwined(h)) continue;
                    if (QebMx.Saves(c, a, h, null, 14 + c.Stage)) continue;
                    if (h.HasEffect<XRL.World.Effects.LifeDrain>() || !c.Charge(QebCharge.Effects)) continue;
                    if (h.ApplyEffect(new XRL.World.Effects.LifeDrain(dur, Math.Max(1, c.Rank), dpr, c.Actor), c.Actor)) n++;
                }
                return n;
            }
            int gained = 0;
            // "You heal 25% of the damage dealt, at most ...": of all that the ultimate has dealt so far; what one turn does not let in comes with the next front (v1.2.1).
            if (c.Ultimate && a.Params.Has("share"))
            {
                int part = QebMx.Clamp(c.Int(a, "share", 0), 0, 100), most = c.Int(a, "most", 0), of = c.Int(a, "most_pct", 0);
                if (c.Facts != null) return c.Note("share", part, "most", most, "most_pct", of);
                int due = (int)Math.Min(int.MaxValue, (long)(c.DealtBefore + c.FrontDealt) * part / 100); if (most > 0) due = Math.Min(due, c.Flag(a, "each_beat", false) ? most * (c.Beat + 1) : most); if (of > 0) due = Math.Min(due, QebVital.MaxHP(c.Actor) * of / 100);
                return QebVital.HealUpTo(c, c.Actor, due) > 0 ? 1 : 0;
            }
            if (LawPhase(c))
            {
                // The law kernel already dealt this beat's damage: a fixed per-victim draught instead (no second packet).
                int per = Math.Max(1, QebMx.Num(c, a, "drain_per_hit", 1 + c.Stage / 2));
                if (c.Facts != null) return c.Note("heal", healCap > 0 ? Math.Min(healCap, per) : per, "most", healCap);
                for (int i = 0; i < list.Count; i++) if (QebVital.Drainable(list[i])) { gained += per; n++; }
            }
            else if (c.AtomIndex > 0 && c.Facts != null && a.Params.Str("mode", null) != "strike") return c.Note("share", pct, "most", healCap);
            else if (c.AtomIndex > 0 && c.Dealt > 0)
            {
                gained = c.Dealt * pct / 100;   // heal a pct of damage actually dealt this cast (after AV and resistance)
                for (int i = 0; i < c.Struck.Count; i++) if (QebVital.Drainable(c.Struck[i])) n++;
                if (n == 0) gained = 0;
            }
            else
            {
                int lo, hi; QebMx.Range(c, a, "damage", 2 + c.Stage, 5 + 2 * c.Stage, out lo, out hi);
                if (c.Facts != null) return c.Note("damage", c.Span(lo, hi), "share", pct, "most", healCap);
                string type = c.DamageType(a); int pen = c.Pen(QebMx.Num(c, a, "pen", 4)), cap = c.Cap;
                for (int i = 0; i < list.Count && n < cap; i++)
                {
                    var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                    int dealt = c.Strike(h, type, c.Roll(lo, hi), pen);
                    if (dealt > 0) { n++; if (QebVital.Drainable(h)) gained += dealt * pct / 100; }
                }
            }
            if (healCap > 0) gained = Math.Min(healCap, gained);
            if (gained > 0) QebVital.Heal(c.Actor, c.Actor, gained);   // the heal is not a Strike: it cannot recurse (G-DEPTH)
            return n;
        }

        // ---------------- hp-shift ----------------
        static int HpShift(QebMechContext c, QebMechAtom a)
        {
            string variant = c.Str(a, "variant", "fed");
            int pct = QebMx.Num(c, a, "max_hp_delta", variant == "frostbite" ? -2 : variant == "engorged" ? 4 : 5);
            int stacks = QebMx.Clamp(QebMx.Num(c, a, "stacks", 1), 1, 10), max = QebMx.Clamp(QebMx.Num(c, a, "max_stacks", variant == "fed" ? 5 : 8), 1, 20);
            if (c.Facts != null) return c.Note("hp", pct, "stacks", stacks, "most", max, "turns", c.Phase == QebMechPhase.Passive ? 0 : QebMx.Clamp(QebMx.Num(c, a, "turns", 20), 1, 200));
            if (c.Phase == QebMechPhase.Passive)
                return QebMechHpShift.Grant(c.Actor, c.Actor, c.Tech.Id, variant, pct, variant == "fed" ? 0 : stacks, max, 0) ? 1 : 0;   // fed reads the Fed counter
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", 20), 1, 200), n = 0;
            bool harmful = pct < 0; var list = harmful ? c.Victims : QebMx.Friends(c);
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (harmful ? !QebMx.Harm(c, h) : !QebMx.Help(c, h)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebMechHpShift.Grant(h, c.Actor, c.Tech.Id, variant, pct, stacks, max, turns)) n++;
            }
            return n;
        }

        // ---------------- devour ----------------
        static bool Eatable(GameObject o, GameObject actor)
        {
            return o != null && o != actor && o.Brain == null && o.HasTag("Corpse") && !o.IsImportant() && !QebWorld.Protected(o, true)
                && (o.Inventory == null || o.Inventory.Objects.Count == 0) && QebWorld.Valid(o);
        }
        static int CorpsesNear(GameObject actor, List<GameObject> into, int cap)
        {
            into.Clear(); var c0 = actor.CurrentCell; if (c0 == null) return 0;
            Scan(actor, c0, into, cap);
            foreach (var cell in c0.GetLocalAdjacentCells()) { if (into.Count >= cap) break; if (cell != null && cell.ParentZone == c0.ParentZone) Scan(actor, cell, into, cap); }
            return into.Count;
        }
        static void Scan(GameObject actor, Cell cell, List<GameObject> into, int cap)
        {
            var objs = cell.Objects;
            for (int i = 0, n = objs.Count; i < n && into.Count < cap; i++) if (Eatable(objs[i], actor) && !into.Contains(objs[i])) into.Add(objs[i]);
        }
        static readonly List<GameObject> corpses = new List<GameObject>(8), kills = new List<GameObject>(8);
        static string DevourCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0) return null;
            string src = c.Str(a, "source", "corpse");
            if (c.Str(a, "mode", null) == "spend") { string row = c.Str(a, "row", "Fed"); return QebMechanics.CounterGet(c.Actor, row) <= 0 ? "you hold no " + row + " to spend." : c.Actor.GetStat("Hitpoints").Penalty <= 0 && c.Str(a, "execute_threshold", null) == null ? "you are whole; keep what you hold." : null; }
            if (src.IndexOf("corpse", StringComparison.Ordinal) < 0) return null;
            int n = CorpsesNear(c.Actor, corpses, 1); corpses.Clear();
            if (n > 0) return null;
            // M7 (run mech-a4): a "corpse|kill" row was let through unseen and then refused at the cast; ask the same
            // kill ledger the cast reads.
            if (src.IndexOf("kill", StringComparison.Ordinal) >= 0) { int k = QebLedger.KillsSince(c.Actor, XRLCore.CurrentTurn - 1, kills); kills.Clear(); if (k > 0) return null; }
            return "there is nothing to devour within reach.";
        }
        static int Devour(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string src = c.Str(a, "source", "corpse"), reward = c.Str(a, "reward", "heal"), mode = c.Str(a, "mode", null);
            int heal = c.Scale(QebMx.Num(c, a, "heal_per_corpse", 4 + 2 * c.Stage));
            int gain = a.Params.Has("kill_reward") && QebMechanics.CounterCap(c.Str(a, "kill_reward", null)) > 0 ? Math.Max(1, QebMx.Num(c, a, "amount", 1)) : 0;   // of the row, for each kill
            if (c.Facts != null)
                return mode == "spend" ? c.Note("spend", QebMx.Clamp(QebMx.Num(c, a, "max_stacks_spent", 2), 1, 10), "share", QebMx.Num(c, a, "heal_pct_max_hp_per_stack", 6), "threshold", QebMx.Num(c, a, "execute_threshold", 0))
                    : c.Note("heal", heal, "corpses", src.IndexOf("corpse", StringComparison.Ordinal) >= 0 ? QebMx.Clamp(QebMx.Num(c, a, "corpse_cap", QebMx.Num(c, a, "corpses", 1)), 1, 6) : 0, "gain", gain, "most", gain > 0 ? QebMechanics.CounterCap(c.Str(a, "kill_reward", null)) : 0);
            if (mode == "spend")
            {
                string row = c.Str(a, "row", "Fed"); int have = QebMechanics.CounterGet(c.Actor, row);
                int spend = Math.Min(have, QebMx.Clamp(QebMx.Num(c, a, "max_stacks_spent", 2), 1, 10)); if (spend <= 0) return a.Index == 0 ? -1 : 0;
                int threshold = QebMx.Num(c, a, "execute_threshold", 0), each = Math.Max(1, QebVital.MaxHP(c.Actor) * QebMx.Num(c, a, "heal_pct_max_hp_per_stack", 6) / 100);
                if (threshold <= 0) spend = Math.Min(spend, (c.Actor.GetStat("Hitpoints").Penalty + each - 1) / each);   // only as many as the wounds can take
                if (spend <= 0) return a.Index == 0 ? -1 : 0;
                QebMechanics.CounterAdd(c.Actor, row, -spend); QebVital.Heal(c.Actor, c.Actor, QebVital.MaxHP(c.Actor) * QebMx.Num(c, a, "heal_pct_max_hp_per_stack", 6) * spend / 100);
                if (threshold > 0)
                {
                    var exec = QebMx.Synth(a, 0, "execute", "threshold_pct", threshold.ToString());
                    for (int i = 0; i < c.Victims.Count; i++) if (QebMx.Harm(c, c.Victims[i])) QebMx.RunOn(c, exec, c.Victims[i]);
                }
                return spend;
            }
            int done = 0;
            if (src.IndexOf("corpse", StringComparison.Ordinal) >= 0)
            {
                int cap = QebMx.Clamp(QebMx.Num(c, a, "corpse_cap", QebMx.Num(c, a, "corpses", 1)), 1, 6);
                CorpsesNear(c.Actor, corpses, cap);
                try
                {
                    for (int i = 0; i < corpses.Count; i++)
                    {
                        var o = corpses[i];
                        if (!QebMechanics.Gate(c.Actor, QebMechanics.KDrain, o, 100000, 0xDE) || !c.Charge(QebCharge.Effects)) continue;   // one devour per corpse ID
                        if (!o.Destroy("devoured", true)) continue;
                        done++; Reward(c, a, reward, heal);
                    }
                }
                finally { corpses.Clear(); }
            }
            if (src.IndexOf("kill", StringComparison.Ordinal) >= 0)
            {
                QebLedger.KillsSince(c.Actor, XRLCore.CurrentTurn - 1, kills);
                for (int i = 0; i < kills.Count; i++) if (QebMechanics.Gate(c.Actor, QebMechanics.KSpawn, kills[i], 100000, 0xDE)) { done++; Reward(c, a, c.Str(a, "kill_reward", reward), heal); }
                kills.Clear();
            }
            if (done == 0 && a.Index == 0 && c.Phase == QebMechPhase.Cast) { c.Reason = "there is nothing to devour within reach."; return -1; }
            return done;
        }
        static void Reward(QebMechContext c, QebMechAtom a, string reward, int heal)
        {
            if (reward == "engorged") { QebMechHpShift.Grant(c.Actor, c.Actor, c.Tech.Id, "engorged", QebMx.Num(c, a, "max_hp_delta", 4), 1, 8, QebMx.Clamp(QebMx.Num(c, a, "turns", 50), 1, 200)); QebVital.Heal(c.Actor, c.Actor, heal); return; }
            if (reward != "heal" && QebMechanics.CounterCap(reward) > 0 && char.IsUpper(reward[0])) { QebMechanics.CounterAdd(c.Actor, reward, Math.Max(1, QebMx.Num(c, a, "amount", 1))); return; }
            QebVital.Heal(c.Actor, c.Actor, heal);
        }

        // ---------------- absorb.intake ----------------
        static string IntakeCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || c.Str(a, "mode", "reserve") != "spend") return null;
            foreach (var x in c.Tech.Atoms) if (x.Id == "annihilate" && x.Params.Str("mode") == "stack") return null;   // v0.9.4: a row whose own blow lands beside the Reserve needs none
            return QebVital.Reserve(c.Actor) > 0 ? null : "your reserve is empty.";
        }
        static int Intake(QebMechContext c, QebMechAtom a)
        {
            string mode = c.Str(a, "mode", "reserve");
            int cap = QebMx.Clamp(QebMx.Num(c, a, "cap", QebMx.Num(c, a, "capacity_by_stage", QebMx.Num(c, a, "reservoir_cap", 60))), 1, 200);
            if (mode == "spend")
            {
                if (c.Phase == QebMechPhase.Passive) return 0;
                if (c.Facts != null) return c.Note("spend", QebMx.Num(c, a, "reserve_spend_max", cap), "per_target", QebMx.Num(c, a, "reserve_bonus_cap_per_target", QebMx.Num(c, a, "reserve_spend_max", cap)), "share", QebMx.Clamp(QebMx.Num(c, a, "ally_heal_pct", 100), 0, 100), "ally_share", QebMx.Clamp(QebMx.Pct(c, a, "ally_heal_fraction_of_spent", 0), 0, 100));
                int have = QebVital.Reserve(c.Actor); if (have <= 0) return 0;
                int spend = Math.Min(have, Math.Max(1, QebMx.Num(c, a, "reserve_spend_max", have)));
                int per = Math.Max(1, QebMx.Num(c, a, "reserve_bonus_cap_per_target", spend)), n = 0, used = 0;
                string type = c.DamageType(a); int pen = c.Pen(QebMx.Num(c, a, "pen", 4));
                var list = c.Victims;
                for (int i = 0; i < list.Count && used < spend; i++)
                {
                    var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                    int amt = Math.Min(per, spend - used);
                    if (c.Strike(h, type, amt, pen, QebWorld.FamRetaliate) > 0) n++;   // G-DEPTH family 2
                    used += amt;
                }
                // v0.9.4 (void vessel.holy signature): allies in the shape heal for a share of what the blow spent.
                int share = n > 0 ? QebMx.Clamp(QebMx.Pct(c, a, "ally_heal_fraction_of_spent", 0), 0, 100) : 0;
                if (share > 0) for (int i = 0; i < c.Friends.Count; i++) if (c.Friends[i] != c.Actor && QebMx.Help(c, c.Friends[i])) QebVital.Heal(c.Actor, c.Friends[i], used * share / 100);
                if (n == 0 && c.Phase != QebMechPhase.UltimateFront)      // an ultimate heals by a figure of its own; the Reserve waits for a front that strikes
                {
                    int healPct = QebMx.Clamp(QebMx.Num(c, a, "ally_heal_pct", 100), 0, 100);
                    var fr = QebMx.Friends(c);
                    for (int i = 0; i < fr.Count && used < spend; i++) { if (!QebMx.Help(c, fr[i])) continue; int got = QebVital.Heal(c.Actor, fr[i], (spend - used) * healPct / 100); if (got > 0) { used += got; n++; } }
                }
                if (used == 0 && (c.Phase == QebMechPhase.Cast || c.Phase == QebMechPhase.UltimateFront)) return 0;   // v0.9.4: nobody was struck or healed, nothing is poured out
                QebVital.ReserveAdd(c.Actor, -Math.Max(used, Math.Min(have, spend)), cap);
                return n;
            }
            int pct = QebMx.Clamp(QebMx.Pct(c, a, "pct", QebMx.Pct(c, a, "fraction", QebMx.Pct(c, a, "passive_fraction", 50))), 1, 100);
            int perPacket = QebMx.Clamp(QebMx.Num(c, a, "per_packet_cap", QebMx.Num(c, a, "per_packet_cap_by_stage", 6 + 2 * c.Stage)), 1, 100);
            int packets = QebMx.Clamp(QebMx.Num(c, a, "packets_per_turn", 3), 1, 10);
            int turns = c.Phase == QebMechPhase.Passive ? 0 : QebMx.Clamp(QebMx.Num(c, a, "turns", QebMx.Num(c, a, "duration_turns", QebMx.Num(c, a, "absorb_turns", 6))), 1, 100);
            string families = c.Str(a, "types", c.Str(a, "families", null));
            if (families == null && c.Str(a, "electric_absorb_pct", null) != null) families = "Electric";
            string row = mode == "convert" ? c.Str(a, "row", c.Str(a, "counter", a.Params.Has("hoard_per_absorbed") ? "Hoard" : "StormCharge")) : mode == "heal" ? QebVital.Life : null;
            int ratio = mode == "convert" ? QebMx.Clamp(QebMx.Num(c, a, "ratio", row == "Hoard" ? 5 : 3), 1, 20) : 1;
            if (c.Facts != null && a.Params.Has("siphon_damage")) c.Note("siphon", c.Scale(a.Params.At("siphon_damage", c.Stage, 0)), "siphon_reach", QebMx.Clamp(a.Params.At("siphon_range", c.Stage, 4), 1, 8), "siphon_gain", Math.Max(1, a.Params.At("charge_per_siphon", c.Stage, 1)));
            if (c.Facts != null) return c.Note("share", pct, "per_hit", perPacket, "hits", packets, "most", cap, "turns", turns, "ratio", ratio);
            int n2 = 0;
            if (QebIntake.Grant(c.Actor, c.Actor, c.Tech.Id, c.Actor.ID, pct, perPacket, packets, cap, families, row, ratio, turns)) n2++;
            if (mode == "link" && c.Phase != QebMechPhase.Passive)
            {
                var fr = QebMx.Friends(c);
                for (int i = 0; i < fr.Count && n2 < 1 + c.Cap; i++)
                {
                    var f = fr[i]; if (f == c.Actor || !QebMx.Help(c, f) || !c.Charge(QebCharge.Effects)) continue;
                    if (QebIntake.Grant(f, c.Actor, c.Tech.Id, c.Actor.ID, pct, perPacket, packets, cap, families, null, 1, Math.Max(1, turns))) n2++;
                }
            }
            return n2;
        }

        // ---------------- redirect ----------------
        static string RedirectCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || c.Str(a, "mode", null) != "interpose") return null;
            int n = QebMechanics.SpawnLive(c.Actor, kills); kills.Clear(); return n > 0 ? null : "you have no drone to stand between.";
        }
        static int Redirect(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string mode = c.Str(a, "mode", "shelter");
            int pct = QebMx.Clamp(QebMx.Pct(c, a, "pct", QebMx.Pct(c, a, "redirect_fraction", QebMx.Pct(c, a, "redirect_pct", QebMx.Pct(c, a, "transfer_pct_by_rank", QebMx.Pct(c, a, "redirect_base", 40))))), 5, 90);
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", QebMx.Num(c, a, "duration_turns", QebMx.Num(c, a, "duration", 6))), 1, 50);
            int range = QebMx.Clamp(QebMx.Num(c, a, "link_range", Math.Max(3, c.Range + 2)), 1, 20), n = 0;
            if (c.Facts != null) return c.Note("share", pct, "turns", turns, "reach", range);
            if (mode == "spread" || mode == "burden")
            {
                // Harmful: the caster's incoming damage is shared out among bound hostiles (spread) or one marked hostile.
                var sb = new System.Text.StringBuilder(64); int bound = 0, max = mode == "burden" ? 1 : 4; var list = c.Victims;
                for (int i = 0; i < list.Count && bound < max; i++) { var h = list[i]; if (!QebMx.Harm(c, h, true)) continue; if (bound > 0) sb.Append(','); sb.Append(h.ID); bound++; }
                if (bound == 0) return 0;
                return QebRedirect.Grant(c.Actor, c.Actor, c.Tech.Id, mode, pct, range, sb.ToString(), turns, c.Policy) ? bound : 0;
            }
            var fr = QebMx.Friends(c);
            for (int i = 0; i < fr.Count && n < c.Cap + 4; i++)
            {
                var f = fr[i]; if ((mode == "interpose" ? QebSpawnFactory.IsOwn(c.Actor, f) : f == c.Actor) || !QebMx.Help(c, f) || !c.Charge(QebCharge.Effects)) continue;   // drones stand before their maker too, never before each other
                if (QebRedirect.Grant(f, c.Actor, c.Tech.Id, mode, pct, range, c.Actor.ID, turns, QebPolicy.Precise)) n++;
            }
            return n;
        }

        // ---------------- retaliate ----------------
        static int Retaliate(QebMechContext c, QebMechAtom a)
        {
            int pct = QebMx.Clamp(QebMx.Pct(c, a, "pct", QebMx.Pct(c, a, "reflect_pct_inside", QebMx.Pct(c, a, "reflect_pct_by_rank", 25))), 1, 100);
            int cap = QebMx.Clamp(QebMx.Num(c, a, "cap", 10 + 4 * c.Stage), 1, 200);
            bool melee = c.Str(a, "types", "any").IndexOf("melee", StringComparison.Ordinal) >= 0;
            string type = c.Str(a, "mode", null) == "sever" || c.Str(a, "ignore_av", null) != null ? "Shear" : c.DamageType(a);
            int per = QebMx.Clamp(QebMx.Num(c, a, "reactions_per_beat", 4), 1, 12);
            int turns = c.Phase == QebMechPhase.Passive ? 0 : QebMx.Clamp(QebMx.Num(c, a, "turns", 5 + c.Stage), 1, 60);
            if (c.Facts != null) return c.Note("share", pct, "most", cap, "times", per, "turns", turns);
            if (c.Phase == QebMechPhase.Passive) return QebRetaliate.Grant(c.Actor, c.Actor, c.Tech.Id, pct, cap, melee, type, per, 0) ? 1 : 0;
            int n = 0, max = c.Tech.Geometry == QebMechGeo.Self && c.Radius == 0 ? 1 : c.Cap + 4; var fr = QebMx.Friends(c);
            for (int i = 0; i < fr.Count && n < max; i++)
            {
                var f = fr[i]; if (!QebMx.Help(c, f) || !c.Charge(QebCharge.Effects)) continue;
                if (QebRetaliate.Grant(f, c.Actor, c.Tech.Id, pct, cap, melee, type, per, turns)) n++;
            }
            return n;
        }

        // ---------------- blood-price ----------------
        static string BloodCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            var hp = c.Actor == null ? null : c.Actor.GetStat("Hitpoints"); if (hp == null) return "you have no blood to pay.";
            if (!c.Actor.IsPlayer() && a.Index == 0 && hp.Value * 2L < QebVital.MaxHP(c.Actor)) return "too wounded for a creature to pay.";   // creatures reach for a support when hurt
            return hp.Value <= 1 || (long)hp.Value * 10 < QebVital.MaxHP(c.Actor) ? "you are too wounded to pay the blood price." : null;   // disabled under 10% HP
        }
        static int BloodPrice(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Later) return 0;      // an ultimate is paid once, not with each front (v1.2.1)
            int pct = QebMx.Clamp(QebMx.Num(c, a, "hp_cost", QebMx.Num(c, a, "hp_cost_pct_current", QebMx.Num(c, a, "blood_price_pct_current_hp", 10))), 1, 50), bonus = QebMx.Clamp(QebMx.Num(c, a, "bonus", 200), 0, 400), n = 0;
            // v0.9.4 (soul pressure.demonic support): the price buys a sharper mind: +2 Ego per point of attack bonus, and QebSoulModule leaves the target's Willpower out while it lasts.
            int edge = QebMx.Clamp(QebMx.Num(c, a, "attack_bonus", 0), 0, 3), keen = QebMx.Clamp(QebMx.Num(c, a, "window_turns", 5), 1, 10);
            if (c.Facts != null) return edge > 0 ? c.Note("price", pct, "ego", 2 * edge, "turns", keen) : c.Note("price", pct, "back", bonus);
            var hp = c.Actor.GetStat("Hitpoints"); if (hp == null || hp.Value <= 1 || (long)hp.Value * 10 < QebVital.MaxHP(c.Actor)) { c.Reason = "you are too wounded to pay the blood price."; return a.Index == 0 ? -1 : 0; }
            int cost = Math.Min(hp.Value - 1, Math.Max(1, hp.Value * pct / 100)); if (cost <= 0) return 0;   // G-HP: never below 1 HP
            int paid;
            QebVital.SelfPay = true;
            try { paid = QebWorld.Strike(null, c.Actor, "Shear", cost, 0, c.Label, QebPolicy.Precise, ref c.Budget, QebWorld.FamRedirect); }
            finally { QebVital.SelfPay = false; }
            if (paid <= 0) return 0;
            if (edge > 0) return QebMechShift.Grant(c.Actor, c.Actor, QebSoulModule.Price, "{{r|marrow-keen}}", "Ego", 2 * edge, keen) ? 1 : 0;
            if (bonus > 0)
            {
                var list = c.Victims; int targets = Math.Max(1, c.Cap);
                for (int i = 0; i < list.Count && n < targets; i++) { var h = list[i]; if (!QebMx.Harm(c, h)) continue; if (c.Strike(h, "Shear", Math.Max(1, paid * bonus / 100), 0) > 0) n++; }
            }
            return Math.Max(1, n);
        }
    }
}

namespace XRL.World.Effects
{
    // C-EFFECT heal over time (4.4 heal regen_turns): Amount per bearer turn through QebVital.Heal (G-HP 25% cap).
    [Serializable]
    public class QebMechRegen : QebMechFx
    {
        public int Amount;
        public QebMechRegen() { DisplayName = "{{G|regenerating}}"; Duration = 1; }
        public static bool Grant(GameObject f, GameObject caster, string source, int amount, int turns)
        {
            var old = Find<QebMechRegen>(f, source); if (old != null) { old.Renew(caster, source); old.Amount = Math.Max(old.Amount, amount); old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new QebMechRegen { Amount = Math.Max(1, amount) }; e.Bind(caster, source, false); e.Duration = Math.Max(1, turns);
            return f.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Regains " + Amount + " HP per turn."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E) { if (Duration > 0) QebVital.Heal(LiveCaster, Object, Amount); return base.HandleEvent(E); }
    }

    // C-EFFECT hp-shift (4.4): max HP shift by variant (fed: +pct per Fed counter stack, read on each bearer turn when
    // passive; engorged: +pct per stack; frostbite: -pct per stack). G-HP: library max-HP gains total at most +50% of base
    // (this and QebMechShift Hitpoints), losses floor at -50% of base, current HP stays >= 1, and expiry never kills.
    [Serializable]
    public class QebMechHpShift : QebMechFx
    {
        public string Variant = "fed"; public int Pct = 5, Stacks = 1, Max = 5;
        public QebMechHpShift() { DisplayName = "{{G|fed}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, string variant, int pct, int stacks, int max, int turns)
        {
            if (h == null || h.GetStat("Hitpoints") == null || pct == 0) return false;
            var fx = h.Effects;
            for (int i = 0, n = fx.Count; i < n; i++)
            {
                var o = fx[i] as QebMechHpShift;
                if (o != null && o.Variant == variant && o.Source == source)
                {
                    o.Pct = pct; o.Max = Math.Max(1, max); o.Stacks = variant == "fed" && o.Passive ? o.Stacks : Math.Min(o.Max, o.Stacks + stacks);
                    if (!o.Passive && turns > 0) o.Duration = Math.Max(o.Duration, turns);
                    o.Recompute(); return true;
                }
            }
            var e = new QebMechHpShift { Variant = variant ?? "fed", Pct = pct, Stacks = Math.Max(0, Math.Min(max, stacks)), Max = Math.Max(1, max) };
            e.Bind(caster, source, turns <= 0); if (turns > 0) e.Duration = turns;
            e.DisplayName = variant == "frostbite" ? "{{C|frostbitten}}" : variant == "engorged" ? "{{r|engorged}}" : variant == "worn" ? "{{Y|clad in drowned wealth}}" : "{{G|fed}}";
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return Pct < 0 ? TYPE_GENERAL | TYPE_NEGATIVE | TYPE_REMOVABLE : TYPE_GENERAL; }
        public override string GetDetails() { return "Max HP " + (Pct > 0 ? "+" : "") + Pct * Stacks + "% (" + Stacks + " stack" + (Stacks == 1 ? "" : "s") + ")."; }
        public override bool Apply(GameObject obj) { Recompute(obj); return true; }
        public override void Applied(GameObject obj) { Recompute(); base.Applied(obj); }
        void Recompute() { Recompute(Object); }
        void Recompute(GameObject o)
        {
            if (o == null) return;
            if (Variant == "fed" && Passive) Stacks = QudEvolutionBenchmark.QebMechanics.CounterGet(o, "Fed");
            var hp = o.GetStat("Hitpoints"); if (hp == null) return;
            int current = StatShifter.GetStatShift(o, "Hitpoints", true), baseMax = QebVital.BareMax(hp); if (baseMax <= 0) return;
            int want = baseMax * Pct * Math.Max(0, Stacks) / 100;
            if (want > 0)
            {
                int others = 0; var fx = o.Effects;   // library-wide +50% ceiling
                for (int i = 0, n = fx.Count; i < n; i++)
                {
                    var a = fx[i] as QebMechHpShift; if (a != null && a != this && a.Pct > 0) others += a.StatShifter.GetStatShift(o, "Hitpoints", true);
                    var s = fx[i] as QebMechShift; if (s != null && s.Stat == "Hitpoints" && s.Amount > 0) others += s.Amount;
                }
                want = Math.Min(want, Math.Max(0, baseMax / 2 - others));
            }
            else
            {
                want = Math.Max(want, -baseMax / 2);                 // G-HP floor
                want = Math.Max(want, -(hp.Value - current - 1));     // current HP stays >= 1
                want = Math.Min(0, want);
            }
            StatShifter.SetStatShift(o, "Hitpoints", want, true);   // base-value shift: max HP itself (a non-base shift is Bonus/Penalty, i.e. current HP)
        }
        public override void Remove(GameObject obj)
        {
            // Expiry never kills: before a gain is withdrawn, current HP is lifted so it stays >= 1 afterwards.
            var hp = obj == null ? null : obj.GetStat("Hitpoints");
            if (hp != null) { int shift = StatShifter.GetStatShift(obj, "Hitpoints", true); if (shift > 0 && hp.Value - shift < 1) hp.Penalty = Math.Max(0, hp.Penalty - (1 - (hp.Value - shift))); }
            StatShifter.RemoveStatShifts(); base.Remove(obj);
        }
        public override bool WantEvent(int ID, int cascade) { return (Variant == "fed" && Passive && ID == BeforeBeginTakeActionEvent.ID) || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Variant == "fed" && Passive && Object != null && QudEvolutionBenchmark.QebMechanics.CounterGet(Object, "Fed") != Stacks) Recompute();
            return base.HandleEvent(E);
        }
    }

    // C-EFFECT absorb.intake (4.4): absorbs pct of each covered incoming packet (per_packet_cap, packets per turn, the
    // owner's free reserve) before HP (BeforeTookDamageEvent). reserve: into the OWNER's Reserve counter (link: the owner
    // is the caster, the bearer an ally); convert: into a counter row (StormCharge, Hoard) at 1 point per ratio absorbed.
    // The Reserve decays 10% per turn after 3 turns without an absorbed packet. Distinct from law.absorb.
    [Serializable]
    public class QebIntake : QebMechFx
    {
        public string OwnerID = "", Families = "", Row = ""; public int Pct = 50, PerPacket = 6, Packets = 3, Cap = 60, Ratio = 1, Carry;
        public long LastAbsorb;
        [NonSerialized] long turn = long.MinValue; [NonSerialized] int used;
        public QebIntake() { DisplayName = "{{c|intake}}"; Duration = 1; }
        public static bool Grant(GameObject f, GameObject caster, string source, string owner, int pct, int perPacket, int packets, int cap, string families, string row, int ratio, int turns)
        {
            var old = Find<QebIntake>(f, source);
            if (old != null) { old.Renew(caster, source); old.Pct = pct; old.PerPacket = perPacket; old.Packets = packets; old.Cap = cap; if (!old.Passive && turns > 0) old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new QebIntake { OwnerID = owner ?? "", Pct = pct, PerPacket = perPacket, Packets = packets, Cap = cap, Families = families ?? "", Row = row ?? "", Ratio = Math.Max(1, ratio), LastAbsorb = XRLCore.CurrentTurn };
            e.Bind(caster, source, turns <= 0); if (turns > 0) e.Duration = turns;
            return f.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Draws in " + Pct + "% of " + (Families.Length > 0 ? Families + " " : "") + "damage (up to " + PerPacket + " a packet) into " + (Row == QebVital.Life ? "its own life" : Row.Length > 0 ? Row : "the reserve") + "."; }
        GameObject Owner { get { if (OwnerID.Length == 0 || OwnerID == Object.ID) return Object; return LiveCaster; } }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeTookDamageEvent.ID || ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            var d = E.Damage;
            if (Duration > 0 && d != null && d.Amount > 0 && !QebVital.SelfPay && QebVital.Covers(Families, d))
            {
                long now = XRLCore.CurrentTurn; if (turn != now) { turn = now; used = 0; }
                var owner = Owner;
                if (owner != null && used < Packets)
                {
                    int room = Row.Length > 0 ? int.MaxValue : Math.Max(0, Math.Min(200, Cap) - QebVital.Reserve(owner));
                    int take = Math.Min(Math.Min(PerPacket, d.Amount * Pct / 100), room);
                    if (take > 0)
                    {
                        d.Amount -= take; used++; LastAbsorb = now;
                        if (Row == QebVital.Life) QebVital.Heal(owner, owner, take);
                        else if (Row.Length > 0) { Carry += take; int pts = Carry / Ratio; if (pts > 0) { Carry -= pts * Ratio; QudEvolutionBenchmark.QebMechanics.CounterAdd(owner, Row, pts); } }
                        else QebVital.ReserveAdd(owner, take, Cap);
                    }
                }
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Duration > 0 && !Passive) Siphon();
            if (Row.Length == 0 && Object != null && (OwnerID.Length == 0 || OwnerID == Object.ID) && XRLCore.CurrentTurn - LastAbsorb >= 3)
            {
                int r = QebVital.Reserve(Object); if (r > 0) QebVital.ReserveAdd(Object, -Math.Max(1, r / 10), Cap);
            }
            return base.HandleEvent(E);
        }
        // `siphon_damage` (draconic rain.demonic support, v0.9.4): on each of its turns the bearer draws lightning out of the nearest
        // hostile in range and clear line; what really landed also adds to the row's counter.
        void Siphon()
        {
            var o = Object; if (o == null || o.CurrentCell == null || CasterID != o.ID) return;
            var t = QudEvolutionBenchmark.QebMechCatalog.Tech(Source); if (t == null || !t.Params.Has("siphon_damage")) return;
            var law = XRL.World.Parts.Mutation.QebLawOrgan.Holding(o, Source); if (law == null) return; int stage = law.Stage;
            var foe = XRL.World.Parts.QebSpawnPulse.Nearest(o, o, o.CurrentCell, QudEvolutionBenchmark.QebMx.Clamp(t.Params.At("siphon_range", stage, 4), 1, 8), true, QebPolicy.Discriminating); if (foe == null) return;
            int amount = QudEvolutionBenchmark.QebMx.Scaled(QudEvolutionBenchmark.QebMechFamily.Support, stage, law.E, t.Params.At("siphon_damage", stage, 0)), dealt; var scope = QebScale.Enter(stage, law.E);
            try { dealt = QebWorld.Strike(o, foe, "Electric", amount, 0, t.Name, QebPolicy.Discriminating, ref QudEvolutionBenchmark.QebMx.TickBudget()); }
            finally { QebScale.Exit(scope); }
            if (dealt > 0 && Row.Length > 0 && Row != QebVital.Life) QudEvolutionBenchmark.QebMechanics.CounterAdd(o, Row, Math.Max(1, t.Params.At("charge_per_siphon", stage, 1)));
        }
    }

    // C-EFFECT redirect (4.4). shelter/interpose/envoy (on an ally): pct of each incoming packet is cut before HP and
    // re-sent as one deferred family-1 Shear packet to the partner (shelter: the caster; interpose/envoy: the caster's
    // nearest live spawn within LinkRange, else the caster), at most 50% of the partner's max HP per turn.
    // spread/burden (on the caster): the cut is shared among the bound hostiles (Partners, comma IDs) in range.
    // G-DEPTH family 1: a redirected packet never redirects again (cross-linked shelters cannot ping-pong). The link
    // ends beyond LinkRange, when the partner dies or cannot be resolved (G-ZONE).
    [Serializable]
    public class QebRedirect : QebMechFx
    {
        public string Mode = "shelter", Partners = ""; public int Pct = 40, LinkRange = 6; public QebPolicy Policy = QebPolicy.Discriminating;
        [NonSerialized] List<GameObject> bound; [NonSerialized] List<int> boundIds;
        static readonly List<GameObject> spawns = new List<GameObject>(8);
        public QebRedirect() { DisplayName = "{{Y|sheltered}}"; Duration = 1; }
        public static bool Grant(GameObject f, GameObject caster, string source, string mode, int pct, int range, string partners, int turns, QebPolicy policy)
        {
            var old = Find<QebRedirect>(f, source);
            if (old != null) { old.Renew(caster, source); old.Pct = pct; old.LinkRange = range; old.Partners = partners ?? ""; old.bound = null; old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new QebRedirect { Mode = mode ?? "shelter", Pct = pct, LinkRange = range, Partners = partners ?? "", Policy = policy };
            e.Bind(caster, source, false); e.Duration = Math.Max(1, turns);
            e.DisplayName = e.Mode == "spread" ? "{{R|spreading pain}}" : e.Mode == "burden" ? "{{R|burdening}}" : e.Mode == "interpose" ? "{{Y|interposed}}" : "{{Y|sheltered}}";
            return f.ApplyEffect(e, caster);
        }
        bool Harmful { get { return Mode == "spread" || Mode == "burden"; } }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return Harmful ? Pct + "% of damage taken is passed to bound foes." : Pct + "% of damage taken is borne by another."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeTookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            var d = E.Damage;
            if (Duration > 0 && d != null && d.Amount > 0 && !QebWorld.InFamily(QebWorld.FamRedirect) && !QebVital.SelfPay && Object != null && Object.CurrentCell != null)
            {
                if (Harmful) Spread(d); else Shelter(d, E.Actor);
            }
            return base.HandleEvent(E);
        }
        void Shelter(Damage d, GameObject attacker)
        {
            var caster = LiveCaster; if (caster == null) { Duration = 0; return; }   // the recipient's death ends the link
            GameObject to = caster;
            if (Mode == "interpose" || Mode == "envoy")
            {
                QudEvolutionBenchmark.QebMechanics.SpawnLive(caster, spawns); int best = int.MaxValue;
                for (int i = 0; i < spawns.Count; i++) { var s = spawns[i]; if (s == Object || s == attacker || !ApexCombat.Alive(s)) continue; int dist = ApexGeo.Dist(s.CurrentCell, Object.CurrentCell); if (dist <= LinkRange && dist < best) { best = dist; to = s; } }
                spawns.Clear();
            }
            if (to == Object || to == attacker || (to == caster && Mode == "interpose")) return;   // no drone near: nobody steps in
            if (ApexGeo.Dist(to.CurrentCell, Object.CurrentCell) > LinkRange) { if (to == caster) Duration = 0; return; }   // the link breaks on distance
            int cut = QebWorld.Transfer(Object, null, to, Math.Min(d.Amount * Pct / 100, QebVital.BurdenRoom(to)), "the shared burden", QebPolicy.Precise);
            if (cut > 0) { d.Amount -= cut; QebVital.BurdenAdd(to, cut); }
        }
        void Spread(Damage d)
        {
            if (bound == null)
            {
                bound = new List<GameObject>(4); boundIds = new List<int>(4);
                var ids = Partners.Split(',');
                for (int i = 0; i < ids.Length; i++) { var o = QebMx.Find(Object, ids[i]); if (o != null) { bound.Add(o); boundIds.Add(o.BaseID); } }
            }
            int live = 0;
            for (int i = bound.Count - 1; i >= 0; i--) { var o = bound[i]; if (o._BaseID != boundIds[i] || !ApexCombat.Alive(o) || o.CurrentZone != Object.CurrentZone || ApexGeo.Dist(o.CurrentCell, Object.CurrentCell) > LinkRange) { bound.RemoveAt(i); boundIds.RemoveAt(i); } else live++; }
            if (live == 0) { Duration = 0; return; }
            int cut = d.Amount * Pct / 100; if (cut <= 0) return;
            for (int i = 0; i < live; i++) d.Amount -= QebWorld.Transfer(Object, Object, bound[i], cut / live + (i < cut % live ? 1 : 0), "the spread burden", Policy == QebPolicy.Protective ? QebPolicy.Discriminating : Policy);
        }
    }

    // C-EFFECT retaliate (4.4): pct of each packet taken (capped) returns to its attacker as one deferred family-2 packet.
    // A reflected packet never reflects (two retaliators resolve one reflection each). Melee-only skips projectiles and
    // attackers beyond 1 cell; any attacker beyond 8 cells is skipped. At most ReactionsPerTurn returns per bearer turn.
    [Serializable]
    public class QebRetaliate : QebMechFx
    {
        public int Pct = 25, Cap = 20, PerTurn = 4; public bool MeleeOnly; public string Type = "Physical";
        [NonSerialized] long turn = long.MinValue; [NonSerialized] int used;
        public QebRetaliate() { DisplayName = "{{R|retaliating}}"; Duration = 1; }
        public static bool Grant(GameObject f, GameObject caster, string source, int pct, int cap, bool melee, string type, int per, int turns)
        {
            var old = Find<QebRetaliate>(f, source);
            if (old != null) { old.Renew(caster, source); old.Pct = pct; old.Cap = cap; if (!old.Passive && turns > 0) old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new QebRetaliate { Pct = pct, Cap = cap, MeleeOnly = melee, Type = type ?? "Physical", PerTurn = per };
            e.Bind(caster, source, turns <= 0); if (turns > 0) e.Duration = turns;
            return f.ApplyEffect(e, caster);
        }
        // By the id of the caster, who may be elsewhere at this moment.
        bool MarkedBy(GameObject att, string name) { var fx = att.Effects; for (int i = 0; i < fx.Count; i++) { var m = fx[i] as QebNamedMark; if (m != null && m.Duration > 0 && m.Name == name && m.CasterID == CasterID) return true; } return false; }
        // A row that reflects only the blows of marked foes names the mark (retaliate "marked"); read from the row, so nothing new is saved.
        static string OnlyMarked(string source) { var t = QebMechCatalog.Tech(source); if (t != null) foreach (var a in t.Atoms) if (a.Id == "retaliate") return a.Params.Str("marked", null); return null; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Returns " + Pct + "% of " + (MeleeOnly ? "melee " : "") + "damage taken (up to " + Cap + ") to the attacker" + (OnlyMarked(Source) == null ? "." : ", if it is " + OnlyMarked(Source) + "."); }
        public override bool WantEvent(int ID, int cascade) { return ID == TookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(TookDamageEvent E)
        {
            var att = E.Actor; var d = E.Damage;
            if (Duration > 0 && att != null && att != Object && d != null && d.Amount > 0 && !QebWorld.InFamily(QebWorld.FamRetaliate) && ApexCombat.Alive(att) && Object.CurrentCell != null && att.CurrentCell != null)
            {
                int dist = ApexGeo.Dist(att.CurrentCell, Object.CurrentCell);
                string only = OnlyMarked(Source); if (only != null && !MarkedBy(att, only)) return base.HandleEvent(E);
                long now = XRLCore.CurrentTurn; if (turn != now) { turn = now; used = 0; }
                if (dist <= 8 && (!MeleeOnly || (E.Projectile == null && dist <= 1)) && used < PerTurn)
                {
                    used++;
                    QebMx.React(Object, att, Type, Math.Min(Cap, Math.Max(1, d.Amount * Pct / 100)), 0, "the retaliation", QebPolicy.Indiscriminate, QebWorld.FamRetaliate);
                }
            }
            return base.HandleEvent(E);
        }
    }
}
