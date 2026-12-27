using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;

// =====================================================================================================================
// v0.5.0 M4c-hive-void-space: MECHANICS_LIBRARY.md section 4.12 (QebMechanicsVoid). Canonical ids: annihilate, dissolve,
// counterfeit, entropy-contagion.
//
// Native basis (decompile of build 2.0.211.57; VERIFIED_LOCAL):
//   annihilate is a kernel QebWorld.Strike with the Disintegration attribute (K-1; never Disintegration.Disintegrate,
//     X-5/X-10). Structure is touched only through QebWorld.Terrain at the technique's terrain tier.
//   LiquidVolume.IsOpenVolume (MaxVolume == -1, a ground pool rather than a container), IsWadingDepth (open and Volume >=
//     200), UseDrams (empties and removes the pool at 0): XRL.World.Parts/LiquidVolume.cs:4541-4560, 4718-4733.
//   Gas part (XRL.World.Parts/Gas.cs:10). Temporary.Expire (Temporary.cs:220), ExistenceSupport (ExistenceSupport.cs:6),
//     "CloneOf" string property (XRL.World.Capabilities/Cloning.cs:52), "FugueCopy" (GameObject.cs:3693).
//   Beguiled.Beguiler / Proselytized.Proselytizer (XRL.World.Effects/Beguiled.cs:11, Proselytized.cs:11).
//   BeforeDeathRemovalEvent dispatched to the dying object (BeforeDeathRemovalEvent.cs:57-95): contagion spread.
// State: entropy-contagion only (QebContagion, NEW C-EFFECT class, Schema via QebMechFx); everything else is stateless.
// Guards: G-POL/G-PROT (QebMx.Harm, QebWorld.Strike/Protected); shallow open liquids only, never containers or deep
//   pools (Liquids budget); corpse rule as devour (not important, no contents); counterfeit never unmakes a creature that
//   is not a temporary summon, clone or QEB spawn, never the player or an important creature; contagion spreads at most
//   once per bearer, never into a bearer that already carries it, bounded by its chain budget, refused inside a family-4
//   packet (G-DEPTH), Effects budget per spread.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public sealed class QebVoidModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("annihilate", QebVoid.Annihilate, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes);
            QebMechanics.Register("dissolve", QebVoid.Dissolve, QebMechFlags.Terrain | QebMechFlags.Notes);
            QebMechanics.Register("counterfeit", QebVoid.Counterfeit, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("entropy-contagion", QebVoid.Contagion, QebMechFlags.Harmful | QebMechFlags.Notes);
        }
    }

    public static class QebVoid
    {
        // A multiplier written "2.0" / "1.5" / "150" as a percent (200 / 150 / 150); 0 when absent.
        internal static int Mult(QebMechContext c, QebMechAtom a, string key)
        {
            string s = QebHvs.Text(c, a, key); if (s == null) return 0;
            double d; if (!double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) return 0;
            return d <= 10 ? (int)Math.Round(d * 100) : (int)d;
        }
        // Counterfeit (section 4.12 / U-26): a temporary summon, an existence-supported object, a clone or a fugue copy;
        // never the player, the original player body or an important creature.
        public static bool IsCounterfeit(GameObject h)
        {
            if (h == null || h.IsPlayer() || h.IsOriginalPlayerBody() || h.IsImportant()) return false;
            return h.HasPart<XRL.World.Parts.Temporary>() || h.HasPart<ExistenceSupport>() || h.HasStringProperty("CloneOf") || h.HasTagOrProperty("FugueCopy");
        }

        // ---------------- annihilate ----------------
        static readonly string[] DamageKeys = { "damage" };
        internal static int Annihilate(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive) return 0;
            int lo, hi;
            if (!QebHvs.Damage(c, a, DamageKeys, out lo, out hi))
            {
                var root = c.Tech.Atoms[0];
                if (root.Params.Has("immediate_low")) { lo = c.Int(root, "immediate_low", 4); hi = Math.Max(lo, c.Int(root, "immediate_high", lo)); }
                else { lo = 4 + 2 * c.Stage; hi = 8 + 3 * c.Stage; }
            }
            string type = c.DamageType(a); if (type == "Physical" && c.Tech.Damage != "Disintegration") type = "Disintegration";
            int pen = c.Pen(4);
            int cfMult = Mult(c, a, "counterfeit_multiplier"), inMult = Mult(c, a, "indicted_multiplier");
            if (c.Facts != null)
            {
                int reserve = c.AtomIndex == 0 && a.Params.Has("reserve_spend_max") ? Math.Max(0, QebHvs.Num(c, a, "reserve_spend_max", 0)) : 0;
                return c.Note("damage", c.Span(lo, hi), "reserve", reserve, "reserve_each", reserve > 0 ? Math.Min(reserve, Math.Max(0, QebHvs.Num(c, a, "reserve_bonus_cap_per_target", reserve))) : 0, "counterfeit", cfMult, "indicted", inMult);
            }
            // Reserve spend (resolver only; an absorb.intake resolver in spend mode owns its own spending).
            int spend = 0, perCap = int.MaxValue; bool firstOnly = false;
            if (c.AtomIndex == 0 && a.Params.Has("reserve_spend_max"))
            {
                int max = Math.Max(0, QebHvs.Num(c, a, "reserve_spend_max", 0)), have = QebVital.Reserve(actor);
                string rule = QebHvs.Text(c, a, "reserve_rule") ?? "";
                if (rule.IndexOf("half", StringComparison.Ordinal) < 0 || have >= max) spend = Math.Min(max, have);
                firstOnly = rule.IndexOf("first", StringComparison.Ordinal) >= 0;
                perCap = Math.Max(0, QebHvs.Num(c, a, "reserve_bonus_cap_per_target", spend));
            }
            var list = c.AtomIndex == 0 ? c.Foes : c.Victims;
            int cap = Math.Max(1, c.Cap), n = 0, spent = 0;
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                if (c.AtomIndex > 0 && c.Struck.Contains(h) && !QebHvs.Mode(c, a, "stack")) continue;   // a rider never doubles an earlier packet of this cast
                int amt = c.Roll(lo, hi);
                if (spend > spent) { int add = Math.Min(perCap, spend - spent); amt += add; spent += add; if (firstOnly) spend = spent; }
                if (cfMult > 100 && IsCounterfeit(h)) amt = amt * cfMult / 100;
                if (inMult > 100 && QebNamedMark.Has(actor, h, "Indicted")) { amt = amt * inMult / 100; QebNamedMark.Paid = h; }
                try { if (c.Strike(h, type, amt, pen) > 0) n++; } finally { QebNamedMark.Paid = null; }
            }
            if (spent > 0) QebVital.ReserveAdd(actor, -spent, 200);
            // structural packets only at the technique's terrain tier (G-TIER), resolver casts only
            if (c.Terrain > 0 && c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast && c.Shape != null)
            {
                int packets = QebMx.Clamp(QebHvs.Num(c, a, "structural_packets_per_beat", 12), 0, 24), done = 0;
                for (int i = 0; i < c.Shape.Cells.Count && done < packets; i++)
                    done += QebWorld.Terrain(actor, c.Shape.Cells[i], c.Terrain, "Disintegration", c.Roll(lo, hi), c.Policy, ref c.Budget);
                n += done;
            }
            return n;
        }

        // ---------------- dissolve ----------------
        internal static int Dissolve(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            var s = c.Shape; if (c.Facts == null && (s == null || s.Cells.Count == 0)) return 0;
            int drams = QebMx.Clamp(QebHvs.Num(c, a, "drams_per_cell", 8), 1, 64);
            int cellCap = QebMx.Clamp(QebHvs.Num(c, a, "liquid_cells", 24), 1, 48);
            string what = (QebHvs.Text(c, a, "dissolves") ?? "") + " " + (QebHvs.Text(c, a, "spec") ?? "");
            bool corpses = QebHvs.Num(c, a, "corpses", 0) > 0 || what.IndexOf("corpse", StringComparison.OrdinalIgnoreCase) >= 0;
            int corpseCap = QebMx.Clamp(QebHvs.Num(c, a, "corpse_cap", 4), 0, 6), eaten = 0, cells = 0, n = 0;
            if (c.Facts != null) return c.Note("drams", drams, "cells", cellCap, "corpses", corpses ? corpseCap : 0);
            for (int i = 0; i < s.Cells.Count && cells < cellCap; i++)
            {
                var cell = s.Cells[i]; if (cell == null || cell.ParentZone != c.Zone || !s.Sees(cell)) continue;
                bool touched = false;
                var snap = QebWorld.Snapshot(cell);
                try
                {
                    for (int j = 0; j < snap.Count; j++)
                    {
                        var o = snap[j];
                        if (!QebWorld.Valid(o) || o.CurrentCell != cell || o == actor || o.Brain != null || o.IsImportant()) continue;
                        if (o.HasPart<Gas>())
                        {
                            if (!c.Charge(QebCharge.Liquids)) return n;
                            o.Obliterate(null, true); touched = true; n++; continue;
                        }
                        var lv = o.GetPart<LiquidVolume>();
                        if (lv != null && lv.IsOpenVolume() && lv.Volume > 0)
                        {
                            if (lv.IsWadingDepth() || o.IsOwned()) continue;   // shallow only: never deep pools (U-17)
                            if (!c.Charge(QebCharge.Liquids)) return n;
                            lv.UseDrams(Math.Min(drams, lv.Volume)); touched = true; n++; continue;
                        }
                        if (corpses && eaten < corpseCap && o.HasTag("Corpse") && !QebWorld.Protected(o, true) && (o.Inventory == null || o.Inventory.Objects.Count == 0))
                        {
                            if (!c.Charge(QebCharge.Effects)) continue;
                            if (o.Destroy(null, true)) { eaten++; touched = true; n++; }
                        }
                    }
                }
                finally { QebWorld.Release(snap); }
                if (touched) cells++;
            }
            return n;
        }

        // ---------------- counterfeit (excise, release) ----------------
        internal static int Counterfeit(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive) return 0;
            string mode = c.Str(a, "mode", null) ?? (a.Raw == "release" ? "release" : a.Raw == "excise" ? "expire" : "expire");
            if (QebMx.ListHas(mode, "release")) return Release(c, a);
            bool annihilate = QebMx.ListHas(mode, "annihilate");
            int cap = Math.Max(1, QebHvs.Law(c) && !c.Ultimate ? QebHvs.Num(c, a, "counterfeit_per_beat", c.Cap) : c.Cap), n = 0;
            int pct = QebHvs.Num(c, a, "counterfeit_expire_at_hp_pct", 100);
            int lo, hi; if (!QebHvs.Damage(c, a, DamageKeys, out lo, out hi)) { lo = 4 + c.Stage; hi = 8 + 2 * c.Stage; }
            if (c.Facts != null) return c.Note("threshold", pct, "removed", annihilate ? 3 : 1, "damage", annihilate ? c.Span(lo, hi) : new QebSpan(0, 0), "each_beat", QebHvs.Law(c) ? cap : 0);
            var list = c.AtomIndex == 0 ? c.Foes : c.Victims;
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                if (!QebWorld.Hostile(actor, h) && !QebNamedMark.Has(actor, h, "Indicted")) continue;   // hostile, or an Indicted neutral
                if (!c.Charge(QebCharge.Effects)) break;
                if (IsCounterfeit(h))
                {
                    int limit = pct + (QebNamedMark.Has(actor, h, "Indicted") ? 10 : 0);
                    var hp = h.GetStat("Hitpoints"); int now = hp == null ? 0 : hp.Value * 100 / Math.Max(1, hp.BaseValue);
                    if (now > limit) continue;   // still too whole: the annihilate rider's counterfeit multiplier applies instead
                    if (Unmake(c, h)) n++;
                    continue;
                }
                int removed = QebEffectsModule.DispelOne(h, 0, annihilate ? 3 : 1, null);
                if (removed <= 0) continue;
                n++;
                if (annihilate) c.Strike(h, "Disintegration", c.Roll(lo, hi) * removed, c.Pen(4));
            }
            return n;
        }
        static bool Unmake(QebMechContext c, GameObject h)
        {
            if (!string.IsNullOrEmpty(QebSpawnFactory.OwnerId(h))) { QebSpawnFactory.Expire(h, false); return true; }
            var t = h.GetPart<XRL.World.Parts.Temporary>();
            if (t != null) { t.Expire(false); return true; }
            var hp = h.GetStat("Hitpoints"); if (hp == null) return false;
            return c.Strike(h, "Shear", Math.Min(QebWorld.MaxAmount, hp.Value + 10), 0) > 0;   // clones and existence-supported copies: one lethal packet
        }
        // release: strip a charm another creature holds over a creature in the hit set (cleanse charm-strip semantics).
        static int Release(QebMechContext c, QebMechAtom a)
        {
            if (c.Facts != null) return c.Note();
            var actor = c.Actor; int n = 0, cap = Math.Max(1, c.Cap);
            var list = c.AtomIndex == 0 ? c.Foes : c.Victims;
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (h == null || h == actor || !ApexCombat.Alive(h) || QebWorld.Protected(h, false)) continue;
                bool freed = false;
                var b = h.GetEffect<Beguiled>(); if (b != null && b.Beguiler != actor) freed |= h.RemoveEffect(b);
                var p = h.GetEffect<Proselytized>(); if (p != null && p.Proselytizer != actor) freed |= h.RemoveEffect(p);
                if (freed) n++;
            }
            return n;
        }

        // ---------------- entropy-contagion ----------------
        internal static int Contagion(QebMechContext c, QebMechAtom a)
        {
            var actor = c.Actor; if (actor == null && c.Facts == null || c.Phase == QebMechPhase.Passive || c.Phase == QebMechPhase.Reaction) return 0;
            int stacks = QebMx.Clamp(QebHvs.Num(c, a, "stacks_spread", QebHvs.Num(c, a, "wavefront_stacks", 1)), 1, 4);
            int targets = QebMx.Clamp(QebHvs.Num(c, a, "contagion_targets", 1), 1, 4);
            int range = QebMx.Clamp(QebHvs.Num(c, a, "spread_radius", QebHvs.Num(c, a, "contagion_range", 2)), 1, 5);
            int chain = QebMx.Clamp(QebHvs.Num(c, a, "contagion_chain_cap", 6), 1, 16);
            if (c.Facts != null) return c.Note("stacks", stacks, "targets_each", targets, "reach", range, "chain", chain);
            var list = c.AtomIndex == 0 ? c.Foes : c.Victims; int n = 0, cap = Math.Max(1, c.Cap + 8);
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h) || !ApexCombat.Alive(h)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                bool capped;
                if (QebMechFx.Find<QebAffliction>(h, null) == null || !HasUnravelling(h))
                    QebAffliction.Add(h, actor, c.Tech.Id, "unravelling", stacks, QebAffliction.DefaultMax("unravelling"), QebAffliction.DefaultTurns("unravelling") + QebScale.SeverityTurns(c.Stage, c.Rank), 0, 0, 0, "Disintegration", c.Stage, c.Rank, out capped);
                if (QebContagion.Grant(h, actor, c.Tech.Id, stacks, targets, range, chain, c.Policy, c.Stage, c.Rank)) n++;
            }
            return n;
        }
        internal static bool HasUnravelling(GameObject h) { return QebAffliction.On(h, "unravelling") != null; }
    }
}

namespace XRL.World.Effects
{
    using QudEvolutionBenchmark;

    // C-EFFECT `entropy-contagion` (section 4.12): when the bearer dies, unravelling spreads once to up to Targets nearest
    // eligible creatures within Range (hostile or neutral to the caster; allies only under Indiscriminate; never the
    // caster or a creature that already carries a contagion), each new bearer one link shorter (Chain). Spread is refused
    // inside a family-4 packet (on-death bursts cannot chain) and charges the per-turn Effects budget.
    [Serializable]
    public class QebContagion : QebMechFx
    {
        public int Stacks = 1, Targets = 1, Range = 2, Chain = 1, Policy = 1, Stage, Rank = 1; public bool Spread;
        static readonly List<GameObject> picks = new List<GameObject>(4);
        public QebContagion() { DisplayName = "{{K|contagious}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, int stacks, int targets, int range, int chain, QebPolicy policy, int stage, int rank)
        {
            if (h == null || chain <= 0) return false;
            var old = Find<QebContagion>(h, null);
            if (old != null) { old.Renew(caster, source); old.Duration = Math.Max(old.Duration, 8); return false; }
            var e = new QebContagion { Stacks = stacks, Targets = targets, Range = range, Chain = chain, Policy = (int)policy, Stage = stage, Rank = rank };
            e.Bind(caster, source, false); e.Duration = 8 + QebScale.SeverityTurns(stage, rank);
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "On death, its unravelling spreads to " + Targets + " creature" + (Targets == 1 ? "" : "s") + " within " + Range + "."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeDeathRemovalEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeDeathRemovalEvent E)
        {
            if (!Spread && Object != null && !QebWorld.InFamily(QebWorld.FamDeath))
            {
                Spread = true;
                try { SpreadNow(); } catch (Exception ex) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB contagion failed: " + ex.Message); }
            }
            return base.HandleEvent(E);
        }
        void SpreadNow()
        {
            var caster = Caster; var here = Object.CurrentCell; if (caster == null || here == null || Chain <= 1) return;
            picks.Clear(); var z = here.ParentZone; var pol = (QebPolicy)Math.Max(0, Math.Min(3, Policy));
            for (int d = 1; d <= Range && picks.Count < Targets; d++)
                for (int dy = -d; dy <= d && picks.Count < Targets; dy++)
                    for (int dx = -d; dx <= d && picks.Count < Targets; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != d) continue;
                        var cell = ApexGeo.At(z, here.X + dx, here.Y + dy); if (cell == null) continue;
                        foreach (var o in ApexCombat.Creatures(cell, caster))
                        {
                            if (picks.Count >= Targets) break;
                            if (o == Object || QebWorld.Protected(o, false) || o.IsImportant()) continue;
                            if (QebWorld.Ally(caster, o) && pol != QebPolicy.Indiscriminate || QebWorld.NpcSpares(caster, o)) continue;
                            if (Find<QebContagion>(o, null) != null || picks.Contains(o)) continue;
                            picks.Add(o);
                        }
                    }
            for (int i = 0; i < picks.Count; i++)
            {
                var o = picks[i]; if (!QebMx.TickCharge(QebCharge.Effects, o)) break;
                bool capped;
                QebAffliction.Add(o, caster, Source, "unravelling", Stacks, QebAffliction.DefaultMax("unravelling"), QebAffliction.DefaultTurns("unravelling"), 0, 0, 0, "Disintegration", Stage, Rank, out capped);
                Grant(o, caster, Source, Stacks, Targets, Range, Chain - 1, pol, Stage, Rank);
            }
            picks.Clear();
        }
    }
}
