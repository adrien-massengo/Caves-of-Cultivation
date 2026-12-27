using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4c-time-phase-soul (3/3) QebMechanicsSoul: MECHANICS_LIBRARY.md section 4.10. Canonical ids: soul-strike,
// soul-rend, spirit-pressure, projection. Shared helpers in QebMechanicsTime.cs (same owner).
//
// soul-strike: one kernel QebWorld.Strike of type Soul per target. The kernel owns the contest (K-1: the QebMental
//   psionic contest for a mind, a Toughness save for a Brain without MA, nothing for an object without a Brain), so a
//   packet that lands IS a penetration. Penetrations for the base + per_pen dice are derived deterministically from the
//   QebMental attack bonus against the target's Willpower modifier (1 + margin/3, capped by max_pen; HYPOTHESIS model of
//   "each penetration adds 1d6"); they are recorded per cast for a following soul-rend rider.
// soul-rend: base-value Hitpoints shift (max HP, the QebMechHpShift pattern), stacking to 30% (G-HP: at most -50% of
//   base, current HP >= 1); steal mode is a stat pair through QebTpsLink (at most 3 per stat, both sides expire
//   together); restore mode clears rends from allies.
// spirit-pressure: QebMental contest per target in the resolver shape (DISC/CONE), gated once per turn per target
//   (G-LEDGER KCtl); penetrations add Pressed stacks, forfeit (registered `stall`, late bound) or dread (`afflict`).
// projection: the spawn factory's dedicated `shade` kind (never a copy of the caster, G-NOCOPY; Temporary plus
//   ExistenceSupport keyed to the caster, so it expires on the caster's death or zone change); bound-echo watches a
//   victim and raises an allied echo on its death within the window (end-of-turn queue, G-ZONE checked).
// Saved state: NEW effect classes only (QebSoulRend, QebSoulPressed, QebEchoWatch), QebTpsFx (Schema 1).
// Native basis: StatShifter.SetStatShift(GameObject, string, int, bool baseValue): XRL.World/StatShifter.cs:122;
//   Beguiled / Proselytized effects: XRL.World.Effects; BeforeDeathRemovalEvent.Dying (dispatched to the dying object):
//   XRL.World/BeforeDeathRemovalEvent.cs:57-95; GameObject.StatMod / Stat.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public sealed class QebSoulModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("soul-strike", SoulStrike, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes);
            QebMechanics.Register("soul-rend", SoulRend, QebMechFlags.Harmful | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("spirit-pressure", SpiritPressure, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("projection", Projection, QebMechFlags.Spawns | QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.AddHook(QebMechHookKind.Load, OnLoad);
        }
        static void OnLoad(GameObject o) { QebEchoWatch.ResetQueue(); PenClear(); }

        // ---------------- per-cast penetration table (transient, 32 entries) ----------------
        static readonly GameObject[] penObj = new GameObject[32]; static readonly int[] penN = new int[32];
        static int penCount; static QebMechTech penTech; static long penTurn = long.MinValue;
        static void PenClear() { for (int i = 0; i < penObj.Length; i++) penObj[i] = null; penCount = 0; penTech = null; }
        static void PenStart(QebMechContext c) { PenClear(); penTech = c.Tech; penTurn = XRLCore.CurrentTurn; }
        static void PenNote(QebMechContext c, GameObject h, int n)
        {
            if (penTech != c.Tech || penTurn != XRLCore.CurrentTurn) PenStart(c);
            for (int i = 0; i < penCount; i++) if (penObj[i] == h) { penN[i] = Math.Max(penN[i], n); return; }
            if (penCount < penObj.Length) { penObj[penCount] = h; penN[penCount] = n; penCount++; }
        }
        public static int PensOf(QebMechContext c, GameObject h)
        {
            if (penTech != c.Tech || penTurn != XRLCore.CurrentTurn) return 0;
            for (int i = 0; i < penCount; i++) if (penObj[i] == h) return penN[i];
            return 0;
        }
        public const string Price = "qeb.soul.price";   // source of the Ego that a blood price bought
        // The Willpower modifier a Soul packet meets; one that would weaken it does not count while a blood price lasts.
        static int Will(QebMechContext c, GameObject h) { int m = h.StatMod("Willpower"); return m > 0 && QebMechShift.Find(c.Actor, Price, "Ego") != null ? 0 : m; }
        static int Pens(QebMechContext c, GameObject h, int max)
        {
            int margin = QebMental.AttackBonus(c.Actor, c.Stage, c.Rank) - Will(c, h);
            return QebMx.Clamp(1 + margin / 3, 1, Math.Max(1, max));
        }

        // ---------------- soul-strike ----------------
        static int SoulStrike(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            if (c.AtomIndex == 0 && c.Facts == null) PenStart(c);
            var list = c.AtomIndex == 0 ? c.Foes : c.Victims;
            int cap = c.AtomIndex == 0 ? (c.Tech.Geometry == QebMechGeo.Line && QebTps.Has(c, a, "pierce_targets") ? QebMx.Clamp(QebTps.Num(c, a, "pierce_targets", 1), 1, 8) : Math.Max(1, c.Cap)) : 64;
            string own = a.Params.Str("type"); string type = own != null && QebWorld.KnownType(own) ? own : "Soul";
            int maxPen = QebMx.Clamp(QebTps.Num(c, a, "max_pen", 2), 1, 5);
            string perPen = QebTps.Str(c, a, "per_pen"); if (QebTps.DiceAt(perPen) < 0) perPen = "1d6";
            bool hasBase = QebTps.Has(c, a, "base"); int baseAmt = hasBase ? QebTps.Num(c, a, "base", 2) : 0;
            bool egoBonus = QebTps.Has(c, a, "ego_over_will_bonus"); const string usual = "1d4+E/2";
            if (c.Facts != null)
            {
                var each = QebTps.Spread(perPen, c.Rank, c.Stage); int sure = c.Scale(baseAmt); 
                return hasBase ? c.Note("damage", new QebSpan(Math.Max(1, sure), sure + maxPen * each.High), "base", sure, "per_pen", each, "pens", maxPen, "hits", Math.Min(cap, c.Cap), "ego", egoBonus ? 20 : 0)
                    : c.Note("damage", QebTps.AmountSpan(c, a, "damage", usual), "hits", Math.Min(cap, c.Cap), "ego", egoBonus ? 20 : 0);
            }
            int n = 0;
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                int pens = Pens(c, h, maxPen), amount;
                if (hasBase)
                {
                    amount = c.Scale(baseAmt);
                    for (int k = 0; k < pens; k++) amount += QebTps.Dice(perPen, c.Rank, c.Stage, 3);
                    if (c.AtomIndex == 0 && QebMx.Single(c)) amount -= Math.Max(0, Will(c, h));   // starter text: minus the target's Willpower modifier
                }
                else amount = QebTps.Amount(c, a, "damage", QebTps.Dice(usual, c.Rank, c.Stage, 2));
                if (egoBonus) amount += QebMx.Clamp(c.Actor.Stat("Ego") - h.Stat("Willpower"), 0, 20);
                amount = Math.Max(1, amount);
                int dealt = c.Strike(h, type, amount, c.Pen(0));
                if (dealt > 0) { PenNote(c, h, pens); OnPenetrate(c, a, h); }
                n++;
            }
            return n;
        }
        static void OnPenetrate(QebMechContext c, QebMechAtom a, GameObject h)
        {
            if (!ApexCombat.Alive(h)) return;
            if (QebTps.Mentions(c, a, "on_penetrate", "dread")) QebMx.RunOn(c, QebMx.Synth(a, 1, "afflict", "variant", "dread"), h);
            int unmoor = QebTps.Num(c, a, "unmoor_ma", 0);
            if (unmoor > 0) QebMechShift.Grant(h, c.Actor, QebTps.Key(c, ".unmoor"), "{{m|unmoored}}", "MA", -QebMx.Clamp(unmoor, 1, 4), QebMx.Clamp(QebTps.Num(c, a, "unmoor_turns", 1), 1, 6));
            string release = QebTps.Str(c, a, "release_effects_on_pen");
            if (release != null)
            {
                if (QebMx.ListHas(release, "Beguiled")) h.RemoveEffect<Beguiled>();
                if (QebMx.ListHas(release, "Proselytized")) h.RemoveEffect<Proselytized>();
            }
        }

        // ---------------- gather (law.absorb resolver with `damage_per_3pct_rend`: soul rend's support, v0.9.4) ----------------
        // One rended creature takes the dice once per 3% of rend it carries (at most 30%: ten times), scaled like any
        // support; the caster heals a share of what really landed. A blow the mind resists leaves the rend where it is.
        internal const int DeepestRend = 30;   // percent of max HP
        internal static bool Gathers(QebMechContext c, QebMechAtom a) { return a.Index == 0 && c.Phase == QebMechPhase.Cast && a.Params.Has("damage_per_3pct_rend"); }
        internal static string GatherCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (!Gathers(c, a) || cursor == null) return null;
            foreach (var h in ApexCombat.Creatures(cursor, c.Actor)) if (QebMx.Harm(c, h) && QebTpsFx.Find<QebSoulRend>(h, null) != null) return null;
            return "choose a creature that carries a soul-rend.";
        }
        internal static int Gather(QebMechContext c, QebMechAtom a)
        {
            GameObject h = null; QebSoulRend e = null; string dice = c.Str(a, "damage_per_3pct_rend", null); int share = QebMx.Clamp(QebMx.Pct(c, a, "heal_pct_of_dealt", 100), 0, 100);
            if (c.Facts != null) { var die = QebTps.Spread(dice, c.Rank, c.Stage); return c.Note("full", c.Span(DeepestRend / 3 * die.Low, DeepestRend / 3 * die.High), "share", share); }
            for (int i = 0; i < c.Foes.Count && e == null; i++) if (QebMx.Harm(c, c.Foes[i])) e = QebTpsFx.Find<QebSoulRend>(h = c.Foes[i], null);
            if (e == null) { c.Reason = "choose a creature that carries a soul-rend."; return -1; }
            int sum = 0;
            for (int k = Math.Max(1, e.Pct / 3); k > 0; k--) sum += QebTps.Dice(dice, c.Rank, c.Stage, 3);
            int dealt = c.Strike(h, "Soul", c.Scale(sum), 0);
            if (dealt <= 0) { c.Message = c.Label + ": the mind holds its loose thread; the rend stays."; return 0; }
            QebSoulRend.Clear(h);
            int got = QebVital.Heal(c.Actor, c.Actor, dealt * share / 100);
            c.Message = c.Label + ": " + dealt + " torn out, " + got + " healed."; return 1;
        }

        // ---------------- soul-rend ----------------
        static int SoulRend(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string mode = a.Params.Str("mode", "rend");
            int n = 0;
            if (mode == "restore")
            {
                if (c.Facts != null) return c.Note();
                var friends = QebMx.Friends(c);
                for (int i = 0; i < friends.Count; i++) { var f = friends[i]; if (QebMx.Help(c, f)) n += QebSoulRend.Clear(f); }
                return n;
            }
            var list = c.Victims;
            if (QebTps.Has(c, a, "steal"))
            {
                // Library steal: stat points from the target to the caster, at most 3 per stat, expiring together.
                string stat = QebTps.Str(c, a, "stat", "Willpower"); if (!QebMechShift.Allowed(stat)) stat = "Willpower";
                int amt = QebMx.Clamp(QebTps.Num(c, a, "steal", 2), 1, 3), turns = QebMx.Clamp(QebTps.Num(c, a, "turns", 10), 1, 60);
                if (c.Facts != null) return c.Note("stolen", amt, "turns", turns);
                string key = QebTps.Key(c, ".rend.steal");
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i]; if (!QebMx.Harm(c, h) || !h.HasStat(stat)) continue;
                    if (!c.Charge(QebCharge.Effects)) break;
                    if (!QebMechShift.Grant(h, c.Actor, key, "{{m|soul-rent}}", stat, -amt, turns)) continue;
                    QebTpsLink.Add(c.Actor, key, stat, amt, 3, h, turns, "{{M|rent soul}}"); n++;
                }
                return n;
            }
            bool flat = QebTps.Has(c, a, "rend_pct_on_pen") && !QebTps.Has(c, a, "rend_pct_per_pen");
            int per = QebMx.Clamp(QebTps.Num(c, a, "rend_pct_per_pen", QebTps.Num(c, a, "rend_pct_on_pen", 3)), 1, 30);
            int cap = QebMx.Clamp(QebTps.Num(c, a, "rend_cap_pct", DeepestRend), 1, DeepestRend);
            int t2 = QebMx.Clamp(QebTps.Num(c, a, "rend_duration", QebTps.Num(c, a, "turns", 20)), 1, 60);
            if (c.Facts != null) return c.Note("share", per, "most", cap, "turns", t2);
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h) || h.GetStat("Hitpoints") == null) continue;
                int pens = Math.Max(1, PensOf(c, h));
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebSoulRend.Add(h, c.Actor, c.Tech.Id, flat ? per : per * pens, cap, t2)) n++;
            }
            return n;
        }

        // ---------------- spirit-pressure ----------------
        static int SpiritPressure(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            if (c.AtomIndex == 0 && c.Facts == null) PenStart(c);
            var list = c.AtomIndex == 0 ? c.Foes : c.Victims; int cap = c.AtomIndex == 0 ? Math.Max(1, c.Cap) : 64;
            int stacks = QebMx.Clamp(QebTps.Num(c, a, "pressed_stacks_on_pen", 0), 0, 3), pmax = QebMx.Clamp(QebTps.Num(c, a, "pressed_max", 3), 1, 5);
            int pturns = QebMx.Clamp(QebTps.Num(c, a, "pressed_turns", 4), 1, 10);
            string eff = QebTps.Str(c, a, "effect");
            bool forfeit = QebTps.Num(c, a, "forfeit_on_pen", 0) > 0 || (eff != null && eff.IndexOf("stall", StringComparison.OrdinalIgnoreCase) >= 0);
            bool dread = eff != null && eff.IndexOf("dread", StringComparison.OrdinalIgnoreCase) >= 0;
            if (c.Facts != null) return c.Note("stacks", stacks, "most", pmax, "turns", stacks > 0 ? pturns : 0);
            int n = 0, pressed = 0, tried = 0;
            for (int i = 0; i < list.Count && tried < cap; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                tried++;
                if (!QebMechanics.Gate(c.Actor, QebDomain.KCtl, h, 1, 0x7E31)) continue;   // G-LEDGER: once per target per turn
                // In an ultimate the blow has already broken into the mind of everyone here: no second contest.
                if (c.Phase != QebMechPhase.UltimateFront && !QebMental.Penetrates(c.Actor, h, c.Stage, c.Rank)) continue;
                n++; PenNote(c, h, 1);
                if (stacks > 0 && c.Charge(QebCharge.Effects)) pressed += QebSoulPressed.Add(h, c.Actor, c.Tech.Id, stacks, pmax, pturns);
                if (forfeit && ApexCombat.Alive(h)) QebMx.RunOn(c, QebMx.Synth(a, 2, "stall", "mode", "forfeit"), h);
                if (dread && ApexCombat.Alive(h)) QebMx.RunOn(c, QebMx.Synth(a, 1, "afflict", "variant", "dread"), h);
            }
            if (pressed > 0 && QebTps.Has(c, a, "siphon_per_stack"))
            {
                // design (pressure.demonic): +1 MA and +3 Speed per stack laid, at most +6 MA / +18 Speed, 6 turns (G-SPEED)
                QebMechShift.Grant(c.Actor, c.Actor, QebTps.Key(c, ".siphon.ma"), "{{M|siphoning}}", "MA", Math.Min(6, pressed), 6);
                QebMechShift.Grant(c.Actor, c.Actor, QebTps.Key(c, ".siphon.speed"), "{{M|siphoning}}", "Speed", Math.Min(18, 3 * pressed), 6);
            }
            return n;
        }

        // ---------------- projection ----------------
        static readonly List<GameObject> live = new List<GameObject>(24);
        public const string ProjProp = "qeb.proj";
        public static int CountProjections(GameObject owner, string mode, out GameObject oldest)
        {
            oldest = null; int n = 0, born = int.MaxValue;
            QebMechanics.SpawnLive(owner, live);
            for (int i = 0; i < live.Count; i++)
            {
                var o = live[i]; string m = o.GetStringProperty(ProjProp); if (m == null || (mode != null && m != mode)) continue;
                n++; int b = o.GetIntProperty(QebSpawnFactory.BornProp, 0); if (b < born) { born = b; oldest = o; }
            }
            live.Clear(); return n;
        }
        public static void SetHp(GameObject o, int hp)
        {
            var st = o == null ? null : o.GetStat("Hitpoints");
            if (st != null) { st.BaseValue = Math.Max(1, Math.Min(2000, hp)); st.Penalty = 0; }
        }
        static int Projection(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Actor == null && c.Facts == null) return 0;
            string mode = a.Params.Str("mode", "double");
            int n = 0;
            if (mode == "bound-echo")
            {
                int window = QebMx.Clamp(QebTps.Num(c, a, "kill_window_turns", 3), 1, 10);
                int turns = QebMx.Clamp(QebTps.Num(c, a, "echo_duration", 12), 1, 60);
                int cap = QebMx.Clamp(QebTps.Num(c, a, "echo_cap", 2), 1, 3);
                if (c.Facts != null) return c.Note("window", window, "turns", turns, "most", cap);
                var list = c.AtomIndex == 0 ? c.Foes : c.Victims;
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i];
                    if (!QebMx.Harm(c, h) || h.IsImportant() || h.Brain == null || h.GetStringProperty(QebSpawnFactory.OwnerProp) != null) continue;
                    if (QebEchoWatch.Grant(h, c, window, turns, cap, 25)) n++;
                }
                return n;
            }
            bool envoy = mode == "envoy";
            int count = QebMx.Clamp(QebTps.Num(c, a, "doubles", 1), 1, 3);
            int cap2 = QebMx.Clamp(QebTps.Num(c, a, envoy ? "envoys_max" : "doubles_max", 1), 1, 3);
            int life = QebMx.Clamp(QebTps.Num(c, a, "duration", QebTps.Num(c, a, "double_duration", 10)), 1, 60);
            int pct = QebMx.Clamp(QebTps.Num(c, a, "double_hp_pct_of_caster_max", QebTps.Num(c, a, "hp_pct", 30)), 5, 100);
            if (c.Facts != null) return c.Note("count", Math.Min(count, cap2), "most", cap2, "turns", life, "hp_share", pct);
            var hp = c.Actor.GetStat("Hitpoints"); int casterMax = hp == null ? 10 : Math.Max(1, hp.BaseValue);
            var center = c.Cursor ?? c.Origin; c.Cells.Clear();
            for (int k = 0; k < count; k++)
            {
                GameObject oldest; int have = CountProjections(c.Actor, mode, out oldest);
                if (have >= cap2)
                {
                    if (QebTps.LawPhase(c) || oldest == null) break;   // law beats only top up; an explicit cast replaces the oldest
                    QebSpawnFactory.Expire(oldest, true);
                }
                Cell cell = null;
                if (k == 0 && (c.Tech.Geometry == QebMechGeo.Cell) && center != null && center != c.Origin && QebMove.DestRefusal(c.Actor, center, c.Zone, false) == null) cell = center;
                if (cell == null) cell = QebMove.NearestFree(c.Actor, center, 3, center, c.Cells, false);
                if (cell == null) { if (n == 0) return QebTps.Fail(c, "there is no room for your double."); break; }
                string why;
                var o = QebSpawnFactory.Create(c.Actor, "shade", cell, life, c.Policy, ref c.Budget, out why, c.Tech.Id, mode);
                if (o == null) { if (n == 0) return QebTps.Fail(c, why ?? "your double cannot take shape."); break; }
                o.SetStringProperty(ProjProp, mode);
                SetHp(o, casterMax * pct / 100);
                c.Cells.Add(cell); n++;
            }
            return n;
        }
    }
}

namespace XRL.World.Effects
{
    // soul-rend (4.10): max-HP rend as a base-value Hitpoints shift, Pct stacking to Cap (<= 30); G-HP floors (-50% of
    // base, current HP >= 1). Removing it restores max HP.
    [Serializable]
    public class QebSoulRend : QebTpsFx
    {
        public int Pct, Cap = 30;
        public QebSoulRend() { DisplayName = "{{M|soul-rent}}"; Duration = 1; }
        public static bool Add(GameObject h, GameObject caster, string source, int pct, int cap, int turns)
        {
            var e = Find<QebSoulRend>(h, null);
            if (e != null) { e.Cap = Math.Max(1, Math.Min(QebSoulModule.DeepestRend, cap)); e.Pct = Math.Min(e.Cap, e.Pct + pct); e.Duration = Math.Max(e.Duration, turns); e.Recompute(); return true; }
            e = new QebSoulRend { Cap = Math.Max(1, Math.Min(QebSoulModule.DeepestRend, cap)) }; e.Pct = Math.Min(e.Cap, Math.Max(1, pct));
            e.Bind(caster, source, false); e.Duration = Math.Max(1, turns);
            return h.ApplyEffect(e, caster);
        }
        public static int Clear(GameObject f)
        {
            if (f == null) return 0; int n = 0; var fx = f.Effects;
            for (int i = fx.Count - 1; i >= 0; i--) { if (i >= fx.Count) continue; var r = fx[i] as QebSoulRend; if (r != null) { f.RemoveEffect(r); n++; } }
            return n;
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Max HP -" + Pct + "% (soul-rend)."; }
        public override bool Apply(GameObject obj) { return obj != null && obj.GetStat("Hitpoints") != null && !HarmRefused(obj); }
        public override void Applied(GameObject obj) { Recompute(); base.Applied(obj); }
        void Recompute()
        {
            var o = Object; var hp = o == null ? null : o.GetStat("Hitpoints"); if (hp == null) return;
            int current = StatShifter.GetStatShift(o, "Hitpoints", true), baseMax = QebVital.BareMax(hp); if (baseMax <= 0) return;
            int want = -baseMax * Pct / 100;
            want = Math.Max(want, -baseMax / 2);                 // G-HP floor
            want = Math.Max(want, -(hp.Value - current - 1));     // current HP stays >= 1
            want = Math.Min(0, want);
            StatShifter.SetStatShift(o, "Hitpoints", want, true);
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); base.Remove(obj); }
    }

    // spirit-pressure Pressed (design 4.10 / soul pressure): per stack -1 DV, -1 MA, -5 Speed (Speed floor 1), max stacks,
    // refreshes duration. QebSoulPressed.By marks the caster's "moments" for speed-theft siphon.
    [Serializable]
    public class QebSoulPressed : QebTpsFx
    {
        public int Stacks = 1, Max = 3;
        public QebSoulPressed() { DisplayName = "{{M|pressed}}"; Duration = 1; }
        public static int Add(GameObject h, GameObject caster, string source, int stacks, int max, int turns)
        {
            var e = Find<QebSoulPressed>(h, null);
            if (e != null)
            {
                int before = e.Stacks; e.Max = Math.Max(e.Max, max); e.Stacks = Math.Min(e.Max, e.Stacks + stacks); e.Duration = Math.Max(e.Duration, turns);
                if (caster != null) { e.Bind(caster, e.Source, e.Passive); }
                e.Recompute(); return e.Stacks - before;
            }
            e = new QebSoulPressed { Max = Math.Max(1, max) }; e.Stacks = Math.Min(e.Max, Math.Max(1, stacks));
            e.Bind(caster, source, false); e.Duration = Math.Max(1, turns);
            return h.ApplyEffect(e, caster) ? e.Stacks : 0;
        }
        public static bool By(GameObject h, GameObject caster)
        {
            if (h == null || caster == null) return false; var fx = h.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var p = fx[i] as QebSoulPressed; if (p != null && p.Duration > 0 && p.CasterID == caster.ID) return true; }
            return false;
        }
        public override int GetEffectType() { return TYPE_MENTAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Pressed x" + Stacks + ": -" + Stacks + " DV, -" + Stacks + " MA, -" + 5 * Stacks + " Speed."; }
        public override bool Apply(GameObject obj) { return obj != null && !HarmRefused(obj); }
        public override void Applied(GameObject obj) { Recompute(); base.Applied(obj); }
        void Shift(string stat, int amount) { if (Object != null && Object.HasStat(stat)) StatShifter.SetStatShift(stat, amount); }
        void Recompute()
        {
            var o = Object; if (o == null) return; int s = Math.Max(0, Stacks);
            Shift("DV", -s); Shift("MA", -s);
            if (o.HasStat("Speed"))
            {
                int own = StatShifter.GetStatShift(o, "Speed"), without = o.Stat("Speed") - own;
                Shift("Speed", -Math.Min(5 * s, Math.Max(0, without - 1)));   // G-SPEED floor 1
            }
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); base.Remove(obj); }
    }

    // projection bound-echo (4.10): a victim that dies within the window (any killer) is raised once as an allied echo of
    // the caster: the spawn factory's dedicated shade (variant "bound"), HP = HpPct of the victim's max (min 10). Queued
    // at death (8 slots) and created at the end of the player turn if the caster is alive in the same zone and holds
    // fewer than Cap echoes.
    [Serializable]
    public class QebEchoWatch : QebTpsFx
    {
        public int Turns = 12, Cap = 2, HpPct = 25, Stage, Rank = 1, PolicyId;
        public QebEchoWatch() { DisplayName = "{{K|soul-marked}}"; Duration = 1; }
        public static bool Grant(GameObject h, QudEvolutionBenchmark.QebMechContext c, int window, int turns, int cap, int hpPct)
        {
            var e = Find<QebEchoWatch>(h, null);
            if (e != null) { e.Duration = Math.Max(e.Duration, window); e.Bind(c.Actor, e.Source, e.Passive); return true; }
            e = new QebEchoWatch { Turns = turns, Cap = cap, HpPct = hpPct, Stage = c.Stage, Rank = c.Rank, PolicyId = (int)c.Policy };
            e.Bind(c.Actor, c.Tech.Id, false); e.Duration = Math.Max(1, window);
            return h.ApplyEffect(e, c.Actor);
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE; }
        public override string GetDetails() { return "If it dies now, its soul will be caged."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeDeathRemovalEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeDeathRemovalEvent E)
        {
            if (E.Dying == Object && Duration > 0)
            {
                var caster = LiveCaster; var cell = Object.CurrentCell; var hp = Object.GetStat("Hitpoints");
                if (caster != null && cell != null) Queue(caster, cell, Source, Turns, Cap, Math.Max(10, (hp == null ? 40 : hp.BaseValue) * HpPct / 100), PolicyId);
                Duration = 0;
            }
            return base.HandleEvent(E);
        }
        struct Pending { public GameObject Caster; public Cell Cell; public string Tech; public int Turns, Cap, Hp, PolicyId; public long Turn; }
        static readonly Pending[] queue = new Pending[8]; static int count; static XRLGame game;
        public static void ResetQueue() { for (int i = 0; i < queue.Length; i++) queue[i] = default(Pending); count = 0; }
        static void Queue(GameObject caster, Cell cell, string tech, int turns, int cap, int hp, int policy)
        {
            if (game != The.Game) { ResetQueue(); game = The.Game; }
            if (count >= queue.Length) return;
            queue[count++] = new Pending { Caster = caster, Cell = cell, Tech = tech, Turns = turns, Cap = cap, Hp = hp, PolicyId = policy, Turn = XRLCore.CurrentTurn };
        }
        internal static void Drain(XRLCore core)
        {
            if (count == 0) return;
            if (game != The.Game) { ResetQueue(); return; }
            int n = count; count = 0; long now = XRLCore.CurrentTurn;
            for (int i = 0; i < n; i++)
            {
                var p = queue[i]; queue[i] = default(Pending);
                if (now - p.Turn > 2 || p.Cell == null || !ApexCombat.Alive(p.Caster) || p.Caster.CurrentZone != p.Cell.ParentZone) continue;   // G-ZONE
                try
                {
                    GameObject oldest; if (QudEvolutionBenchmark.QebSoulModule.CountProjections(p.Caster, "bound-echo", out oldest) >= p.Cap) continue;
                    var cell = QudEvolutionBenchmark.QebMove.NearestFree(p.Caster, p.Cell, 2, null, null, false); if (cell == null) continue;
                    string why;
                    var o = QudEvolutionBenchmark.QebSpawnFactory.Create(p.Caster, "shade", cell, p.Turns, (QudEvolutionBenchmark.QebPolicy)p.PolicyId, ref QudEvolutionBenchmark.QebMx.TickBudget(), out why, p.Tech, "bound");
                    if (o == null) continue;
                    o.SetStringProperty(QudEvolutionBenchmark.QebSoulModule.ProjProp, "bound-echo");
                    QudEvolutionBenchmark.QebSoulModule.SetHp(o, p.Hp);
                }
                catch (Exception e) { QudEvolutionBenchmark.QebMechanics.Faults++; MetricsManager.LogWarning("QEB bound echo failed: " + e.Message); }
            }
        }
    }
}
