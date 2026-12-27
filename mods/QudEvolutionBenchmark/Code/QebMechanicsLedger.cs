using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4c QebMechanicsLedger: MECHANICS_LIBRARY.md section 4.5 (deed and judgment ledgers).
//
// Registered ids (QebLedgerModule): ledger, kill-credit, judge.
// C-LEDGER (QebLedger, static, transient): entries (owner, attacker) -> damage sum, last-hit turn, window. At most 64
//   entries (one zone's worth: the ledger empties whenever the player's zone or the game changes, and on load), purged
//   for a creature on its death (kill watch, kill credit, death hook). Plus a 16-slot recent-kill ring (killer, dying,
//   turn) read by kill-credit and devour(kill), because a creature killed earlier in the same cast is pruned before the
//   rider atom runs.
// Saved state: NEW effect classes QebLedgerWatch, QebKillWatch, QebKillCredit (QebMechFx, Schema 1). Named marks are
//   QebNamedMark (QebMechanicsEffects.cs).
// Counter rows: the kernel row table (QebMechanics.caps) is not owned by this file; rewards name existing rows only.
// Native basis (decompile of build 2.0.211.57):
//   TookDamageEvent (IDamageEvent: Damage, Actor) on the damaged object; KilledEvent (IDeathEvent: Dying, Killer)
//   dispatched to the Killer (KilledEvent.cs:85); BeforeDeathRemovalEvent dispatched to the Dying object
//   (BeforeDeathRemovalEvent.cs:83); GameObject.PartyLeader for a summon's owner.
// Reading the ledger never causes a reaction: reader damage is an ordinary cast Strike of the reading technique.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public static class QebLedger
    {
        struct Entry { public int Owner, Attacker, Sum, Window; public long Turn; }
        struct Kill { public int Killer, Dying; public long Turn; public GameObject Victim; }
        public const int MaxEntries = 64;
        static readonly Entry[] entries = new Entry[MaxEntries]; static int count;
        static readonly Kill[] kills = new Kill[16]; static int killHead;
        static XRLGame game; static Zone zone;
        static void Sync()
        {
            var z = The.Player == null ? null : The.Player.CurrentZone;
            if (game != The.Game || z != zone) { game = The.Game; zone = z; Clear(); }
        }
        public static void Clear() { count = 0; for (int i = 0; i < kills.Length; i++) kills[i] = default(Kill); killHead = 0; }
        static int IndexOf(int owner, int attacker) { for (int i = 0; i < count; i++) if (entries[i].Owner == owner && entries[i].Attacker == attacker) return i; return -1; }
        static void RemoveAt(int i) { count--; if (i < count) entries[i] = entries[count]; entries[count] = default(Entry); }
        // Records amount dealt by attacker against owner's side. The oldest (or an expired) entry is evicted at the cap.
        public static void Record(GameObject owner, GameObject attacker, int amount, int window)
        {
            if (owner == null || attacker == null || owner == attacker || amount <= 0) return;
            Sync(); long now = XRLCore.CurrentTurn; int i = IndexOf(owner.BaseID, attacker.BaseID);
            if (i < 0)
            {
                if (count >= MaxEntries)
                {
                    int victim = 0;
                    for (int j = 0; j < count; j++)
                    {
                        if (now - entries[j].Turn > entries[j].Window) { victim = j; break; }
                        if (entries[j].Turn < entries[victim].Turn) victim = j;
                    }
                    RemoveAt(victim);
                }
                i = count++; entries[i] = new Entry { Owner = owner.BaseID, Attacker = attacker.BaseID };
            }
            entries[i].Sum = Math.Min(QebWorld.MaxAmount, entries[i].Sum + amount); entries[i].Turn = now; entries[i].Window = Math.Max(entries[i].Window, Math.Max(1, window));
        }
        static int Live(GameObject owner, GameObject target)
        {
            if (owner == null || target == null || !ApexCombat.Alive(target)) return -1;
            Sync(); int i = IndexOf(owner.BaseID, target.BaseID); if (i < 0) return -1;
            if (XRLCore.CurrentTurn - entries[i].Turn > entries[i].Window) { RemoveAt(i); return -1; }
            return i;
        }
        // Public reader API: true when target harmed owner's side within its window.
        public static bool Recorded(GameObject owner, GameObject target) { return Live(owner, target) >= 0; }
        public static int Sum(GameObject owner, GameObject target) { int i = Live(owner, target); return i < 0 ? 0 : entries[i].Sum; }
        // Severity tier 0..3: 1 any entry, 2 >= 10% of the owner's max HP, 3 >= 25%; an Indicted/Sentenced mark adds 1.
        public static int Severity(GameObject owner, GameObject target)
        {
            int s = 0, i = Live(owner, target);
            if (i >= 0)
            {
                long sum = entries[i].Sum, max = Math.Max(1, QebVital.MaxHP(owner));
                s = sum * 4 >= max ? 3 : sum * 10 >= max ? 2 : 1;
            }
            if (QebNamedMark.Has(owner, target, "Indicted") || QebNamedMark.Has(owner, target, "Sentenced")) s++;
            else if (s == 0 && QebNamedMark.Has(owner, target, null)) s = 1;
            return Math.Min(3, s);
        }
        public static void Consume(GameObject owner, GameObject target) { if (owner == null || target == null) return; Sync(); int i = IndexOf(owner.BaseID, target.BaseID); if (i >= 0) RemoveAt(i); }
        // G: a creature's entries (either side) are purged on its death.
        public static void Purge(GameObject o)
        {
            if (o == null) return; int id = o.BaseID;
            for (int i = count - 1; i >= 0; i--) if (entries[i].Owner == id || entries[i].Attacker == id) RemoveAt(i);
        }
        public static void NoteKill(GameObject killer, GameObject dying)
        {
            if (killer == null || dying == null) return; Sync();
            long now = XRLCore.CurrentTurn;
            for (int i = 0; i < kills.Length; i++) if (kills[i].Dying == dying.BaseID && kills[i].Turn == now && kills[i].Victim != null) return;
            kills[killHead] = new Kill { Killer = killer.BaseID, Dying = dying.BaseID, Turn = now, Victim = dying };
            killHead = (killHead + 1) % kills.Length;
            Purge(dying);
        }
        // Creatures killed by killer (or by its summons) at or after turn `since`. Allocation-free (caller's list).
        public static int KillsSince(GameObject killer, long since, List<GameObject> into)
        {
            into.Clear(); if (killer == null) return 0; Sync(); int id = killer.BaseID;
            for (int i = 0; i < kills.Length; i++)
            {
                var k = kills[i]; if (k.Victim == null || k.Turn < since) continue;
                if (k.Killer == id) into.Add(k.Victim);
            }
            return into.Count;
        }
        public static bool Credits(GameObject owner, GameObject killer)
        {
            if (owner == null || killer == null) return false;
            if (killer == owner) return true;
            var leader = killer.PartyLeader; return leader != null && leader == owner;
        }
    }

    public sealed class QebLedgerModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("ledger", Ledger, QebMechFlags.Harmful | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("kill-credit", KillCredit, QebMechFlags.Harmful | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("judge", Judge, QebMechFlags.Harmful | QebMechFlags.Damage | QebMechFlags.Notes);
            QebMechanics.AddHook(QebMechHookKind.Load, Watch);
            QebMechanics.AddHook(QebMechHookKind.Evolve, Watch);
            QebMechanics.AddHook(QebMechHookKind.ZoneChange, Forget);
            QebMechanics.AddHook(QebMechHookKind.Death, QebLedger.Purge);
        }
        // The kill ring needs a watcher on every QEB organ holder before its first kill (KilledEvent reaches the killer).
        static void Watch(GameObject o) { QebKillWatch.Ensure(o); }
        static void Forget(GameObject o) { if (o != null && o.IsPlayer()) QebLedger.Clear(); else QebLedger.Purge(o); }

        static string MarkName(QebMechContext c, QebMechAtom a)
        {
            string m = c.Str(a, "mark", null); if (m == null) return null;
            return QebNamedMark.NormalizeName(m);
        }

        // ---------------- ledger ----------------
        static int Ledger(QebMechContext c, QebMechAtom a)
        {
            int window = QebMx.Clamp(QebMx.Num(c, a, "window", 10), 1, 50);
            string record = c.Str(a, "record", "allies"), mark = MarkName(c, a);
            int markTurns = QebMx.Clamp(QebMx.Num(c, a, "mark_turns", window), 1, 50), watch = QebMx.Clamp(QebMx.Num(c, a, "watch_turns", window), 1, 50);
            if (c.Facts != null)
            {
                int share = QebMx.Clamp(QebMx.Pct(c, a, "ledger_fraction", QebMx.Pct(c, a, "deed_return_pct", QebMx.Pct(c, a, "bonus_pct", 0))), 0, 200); var row = c.Tech.Params;
                string own = c.Phase != QebMechPhase.Cast ? null : row.Has("witnessed_turns") ? "Witnessed" : row.Has("verdict_turns") ? "Verdict" : null, key = own == "Witnessed" ? "witnessed" : "verdict";
                if (own == null) return c.Note("turns", window, "watch", watch, "mark_turns", mark == null ? 0 : markTurns, "bonus", mark == null ? 0 : QebNamedMark.DefaultBonus(mark), "share", c.Phase == QebMechPhase.Cast ? share : 0, "most", share > 0 && c.Phase == QebMechPhase.Cast ? QebMx.Clamp(QebMx.Num(c, a, "bonus_cap", 10 + 5 * c.Stage), 1, 500) : 0);
                int plain = QebMx.Clamp(row.At(key + "_bonus_pct", c.Stage, QebNamedMark.DefaultBonus(own)), 0, 100);
                return c.Note("turns", window, "mark_turns", QebMx.Clamp(row.At(key + "_turns", c.Stage, markTurns), 1, 50), "bonus", plain, "guilty", Math.Max(plain, QebMx.Clamp(row.At("guilty_bonus_pct", c.Stage, plain), 0, 100)));
            }
            QebKillWatch.Ensure(c.Actor);
            if (c.Phase == QebMechPhase.Passive) return QebLedgerWatch.Grant(c.Actor, c.Actor, c.Tech.Id, window, record, mark, markTurns, 0) ? 1 : 0;
            int n = 0;
            // install the watch on the protected side (the caster only for record=caster)
            if (record == "caster") { if (c.Charge(QebCharge.Effects) && QebLedgerWatch.Grant(c.Actor, c.Actor, c.Tech.Id, window, record, mark, markTurns, watch)) n++; }
            else
            {
                var fr = QebMx.Friends(c);
                for (int i = 0; i < fr.Count && i < c.Cap + 8; i++)
                {
                    var f = fr[i]; if (!QebMx.Help(c, f) || !c.Charge(QebCharge.Effects)) continue;
                    if (QebLedgerWatch.Grant(f, c.Actor, c.Tech.Id, window, record, mark, markTurns, watch)) n++;
                }
            }
            // read: victims already in the ledger are marked, and a reader technique deals its bonus (consumes the entry)
            int pct = QebMx.Clamp(QebMx.Pct(c, a, "ledger_fraction", QebMx.Pct(c, a, "deed_return_pct", QebMx.Pct(c, a, "bonus_pct", 0))), 0, 200);
            int cap = QebMx.Clamp(QebMx.Num(c, a, "bonus_cap", 10 + 5 * c.Stage), 1, 500);
            bool damage = pct > 0 && c.Phase == QebMechPhase.Cast;
            string type = c.DamageType(a); int pen = c.Pen(QebMx.Num(c, a, "pen", 4));
            var list = c.Victims;
            // M7e (run mech-a12): "Each one is Witnessed for 6 turns ... (+35% if the ledger shows it hurt an ally)"
            // (draconic torch.holy, jiao.holy signatures). Rows that state the mark's own turns give it to every creature
            // the cast struck; a ledger entry only raises the bonus. Before, only creatures already in the ledger were marked.
            string each = c.Phase != QebMechPhase.Cast ? null : c.Tech.Params.Has("witnessed_turns") ? "Witnessed" : c.Tech.Params.Has("verdict_turns") ? "Verdict" : null;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                if (each != null)
                {
                    if (!QebMx.Harm(c, h) || !c.Charge(QebCharge.Effects)) continue;
                    string low = each == "Witnessed" ? "witnessed" : "verdict"; int guilt = QebLedger.Sum(c.Actor, h);
                    int bonus = QebMx.Clamp(c.Tech.Params.At(low + "_bonus_pct", c.Stage, QebNamedMark.DefaultBonus(each)), 0, 100);
                    if (guilt > 0) bonus = Math.Max(bonus, QebMx.Clamp(c.Tech.Params.At("guilty_bonus_pct", c.Stage, bonus), 0, 100));
                    if (QebNamedMark.Grant(h, c.Actor, c.Tech.Id, each, QebMx.Clamp(c.Tech.Params.At(low + "_turns", c.Stage, markTurns), 1, 50), bonus)) n++;
                    continue;
                }
                if (!QebMx.Harm(c, h, true)) continue;
                int sum = QebLedger.Sum(c.Actor, h); if (sum <= 0) continue;
                if (mark != null && c.Charge(QebCharge.Effects)) QebNamedMark.Grant(h, c.Actor, c.Tech.Id, mark, markTurns, QebNamedMark.DefaultBonus(mark));
                if (damage && c.Strike(h, type, Math.Min(cap, Math.Max(1, sum * pct / 100)), pen) > 0) QebLedger.Consume(c.Actor, h);
                n++;
            }
            return n;
        }

        // ---------------- kill-credit ----------------
        static readonly List<GameObject> ring = new List<GameObject>(16);
        static int KillCredit(QebMechContext c, QebMechAtom a)
        {
            if (c.Facts == null) QebKillWatch.Ensure(c.Actor);
            int window = QebMx.Clamp(QebMx.Num(c, a, "window", 3), 1, 20);
            string reward = c.Str(a, "reward", c.Str(a, "row", "heal"));
            int amount = Math.Max(1, QebMx.Num(c, a, "amount", 1)), heal = c.Scale(QebMx.Num(c, a, "heal", QebMx.Num(c, a, "heal_per_kill", 3 + c.Stage)));
            if (c.Phase == QebMechPhase.Passive) return 0;
            if (c.Facts != null) return c.Note("turns", window, "gain", RowReward(reward) ? amount : 0, "heal", RowReward(reward) ? 0 : heal);
            int n = 0;
            // kills earlier in this same cast (pruned from Victims before this atom): credit them now, once per target
            QebLedger.KillsSince(c.Actor, XRLCore.CurrentTurn, ring);
            for (int i = 0; i < ring.Count; i++) if (QebMechanics.Gate(c.Actor, QebMechanics.KSpawn, ring[i], 100000, 0xC4)) { Grant(c.Actor, reward, amount, heal); n++; }
            ring.Clear();
            // survivors carry a credit stamp: their death within the window (by the caster or its summons) credits once
            var list = c.Victims;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true) || !c.Charge(QebCharge.Effects)) continue;
                if (QebKillCredit.Grant(h, c.Actor, c.Tech.Id, window, reward, amount, heal)) n++;
            }
            return n;
        }
        static bool RowReward(string reward) { return !string.IsNullOrEmpty(reward) && reward != "heal" && char.IsUpper(reward[0]); }   // points of a counter row, else a heal
        public static void Grant(GameObject owner, string reward, int amount, int heal)
        {
            if (!ApexCombat.Alive(owner)) return;
            if (RowReward(reward)) QebMechanics.CounterAdd(owner, reward, amount);
            else QebVital.Heal(owner, owner, heal);
        }

        // ---------------- judge ----------------
        static int Judge(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int lo, hi; QebMx.Range(c, a, "sentence", 0, 0, out lo, out hi);
            if (hi <= 0) QebMx.Range(c, a, "damage", 4 + 2 * c.Stage, 8 + 3 * c.Stage, out lo, out hi);
            int threshold = QebMx.Clamp(QebMx.Num(c, a, "threshold", QebMx.Num(c, a, "execute_threshold", QebMx.Num(c, a, "threshold_pct", 0))), 0, 50);
            string type = c.DamageType(a); int pen = c.Pen(QebMx.Num(c, a, "pen", 4)), n = 0;
            var exec = threshold > 0 ? QebMx.Synth(a, 1, "execute", "threshold_pct", threshold.ToString()) : null;
            // As the resolver of an explicit cast judge reads the gathered hostiles: Victims is the struck set of a
            // damaging resolver, which is still empty when that resolver itself runs (run mech-b1: nothing was judged).
            var list = c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast ? c.Foes : c.Victims;
            string ds = c.Str(a, "damage", null); bool dice = QebTps.DiceAt(ds) >= 0; int deedCap = 20 + 8 * c.Stage;   // "up to 60 at rank 5"
            if (c.Facts != null) return c.Note("damage", dice ? QebTps.Spread(ds, c.Rank, c.Stage) : c.Span(lo, hi), "most", deedCap, "threshold", dice ? 0 : threshold);
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true)) continue;
                int tier = QebLedger.Severity(c.Actor, h);
                // M7 (run mech-a7): a row that states its own dice ("takes 2d8+E holy damage plus everything it has done",
                // ghost nether.holy) strikes for them whatever the ledger says, plus the recorded deeds (the row's cap);
                // before, an unledgered target took nothing and a ledgered one the leading digit of the formula.
                if (dice)
                {
                    int deeds = Math.Min(QebLedger.Sum(c.Actor, h), deedCap);
                    if (c.Strike(h, type, QebTps.Dice(ds, c.Rank, c.Stage, lo) + Math.Max(0, deeds), pen) > 0) { n++; if (deeds > 0) QebLedger.Consume(c.Actor, h); }
                    continue;
                }
                if (tier <= 0) continue;   // unledgered, unmarked: nothing
                var hp = h.GetStat("Hitpoints");
                if (exec != null && hp != null && !h.IsImportant() && (long)hp.Value * 100 <= (long)Math.Max(1, hp.BaseValue) * threshold)
                {
                    if (QebMx.RunOn(c, exec, h) > 0) { n++; continue; }
                }
                int amt = c.Roll(lo, hi) * (2 + tier) / 3;   // tiers 1/2/3 -> 100/133/167%
                if (QebNamedMark.Has(c.Actor, h, "Indicted") || QebNamedMark.Has(c.Actor, h, "Sentenced")) QebNamedMark.Paid = h;   // it has paid its mark with the higher sentence
                try { if (c.Strike(h, type, amt, pen) > 0) n++; } finally { QebNamedMark.Paid = null; }
            }
            return n;
        }
    }
}

namespace XRL.World.Effects
{
    // C-EFFECT ledger watch (4.5): on a protected creature for Window turns (passive: indefinite). Damage dealt to the
    // bearer by a hostile is recorded in C-LEDGER under the watch owner (the caster); record=kills records only the
    // bearer's killer. With a mark, the recorded attacker is named (at most 8 marks per game turn from all watches).
    [Serializable]
    public class QebLedgerWatch : QebMechFx
    {
        public int Window = 10, MarkTurns = 10; public string Record = "allies", Mark = "";
        public int Taken;   // harm this creature took from hostiles while watched (M7: "heals a share of the harm the ledger records against it")
        public static int TakenBy(GameObject f, GameObject caster)
        {
            if (f == null || caster == null) return 0; var fx = f.Effects; int sum = 0;
            for (int i = 0, n = fx.Count; i < n; i++) { var w = fx[i] as QebLedgerWatch; if (w != null && w.CasterID == caster.ID) sum += w.Taken; }
            return Math.Min(QebWorld.MaxAmount, sum);
        }
        public static void Forget(GameObject f, GameObject caster)
        {
            if (f == null || caster == null) return; var fx = f.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var w = fx[i] as QebLedgerWatch; if (w != null && w.CasterID == caster.ID) w.Taken = 0; }
        }
        static long markTurn = long.MinValue; static int marksThisTurn;
        public QebLedgerWatch() { DisplayName = "{{y|witnessed}}"; Duration = 1; }
        public static bool Grant(GameObject f, GameObject caster, string source, int window, string record, string mark, int markTurns, int turns)
        {
            var old = Find<QebLedgerWatch>(f, source);
            if (old != null) { old.Renew(caster, source); old.Window = window; old.Mark = mark ?? ""; old.MarkTurns = markTurns; if (!old.Passive && turns > 0) old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new QebLedgerWatch { Window = window, Record = record ?? "allies", Mark = mark ?? "", MarkTurns = markTurns };
            e.Bind(caster, source, turns <= 0); if (turns > 0) e.Duration = turns;
            return f.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Harm done to this creature is remembered for " + Window + " turns."; }
        GameObject Owner { get { return CasterID == Object.ID ? Object : LiveCaster; } }
        public override bool WantEvent(int ID, int cascade) { return ID == TookDamageEvent.ID || ID == BeforeDeathRemovalEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(TookDamageEvent E)
        {
            var att = E.Actor;
            if (Duration > 0 && Record != "kills" && att != null && att != Object && E.Damage != null && E.Damage.Amount > 0 && QebWorld.Hostile(Object, att))
            {
                var owner = Owner; if (owner != null && att != owner) { QebLedger.Record(owner, att, E.Damage.Amount, Window); Name(owner, att); Taken = Math.Min(QebWorld.MaxAmount, Taken + E.Damage.Amount); }
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(BeforeDeathRemovalEvent E)
        {
            var k = E.Killer;
            if (Duration > 0 && E.Dying == Object && k != null && k != Object && ApexCombat.Alive(k))
            {
                var owner = Owner; if (owner != null && owner != Object && k != owner) { QebLedger.Record(owner, k, Math.Max(1, QebVital.MaxHP(owner)), Window); Name(owner, k); }
            }
            return base.HandleEvent(E);
        }
        void Name(GameObject owner, GameObject att)
        {
            if (Mark.Length == 0) return;
            long now = XRLCore.CurrentTurn; if (markTurn != now) { markTurn = now; marksThisTurn = 0; }
            if (marksThisTurn >= 8) return;
            marksThisTurn++;
            QebNamedMark.Grant(att, owner, Source, Mark, MarkTurns, QebNamedMark.DefaultBonus(Mark));
        }
    }

    // C-EFFECT kill watch (4.5, hidden): on a QEB creature; each KilledEvent it receives writes the recent-kill ring.
    [Serializable]
    public class QebKillWatch : QebMechFx
    {
        public QebKillWatch() { DisplayName = ""; Duration = DURATION_INDEFINITE; }
        public static void Ensure(GameObject o)
        {
            if (o == null || !ApexCombat.Alive(o) || Find<QebKillWatch>(o, null) != null) return;
            var e = new QebKillWatch(); e.Bind(o, "qeb.killwatch", true);
            o.ApplyEffect(e, o);
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_VOLUNTARY; }
        public override string GetDescription() { return null; }
        public override string GetDetails() { return null; }
        public override bool SuppressInLookDisplay() { return true; }
        public override bool SuppressInStageDisplay() { return true; }
        public override bool WantEvent(int ID, int cascade) { return ID == KilledEvent.ID || ID == EndTurnEvent.ID || ID == AttackerDealingDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(KilledEvent E)
        {
            if (E.Killer == Object && E.Dying != null) { QebLedger.NoteKill(Object, E.Dying); QudEvolutionBenchmark.QebReserves.NoteKill(Object, E.Dying); }
            return base.HandleEvent(E);
        }
        // M7g (DL-24): the innate gain rules of the reserves (QebMechanicsReserves.cs). No field is added to this class.
        public override bool HandleEvent(EndTurnEvent E) { QudEvolutionBenchmark.QebReserves.EndTurn(Object); return base.HandleEvent(E); }
        public override bool HandleEvent(AttackerDealingDamageEvent E)
        {
            if (E.Actor == Object && E.Object != null && E.Damage != null) QudEvolutionBenchmark.QebReserves.NoteDamage(Object, E.Object, E.Weapon, E.Projectile != null, E.Damage.Amount);
            return base.HandleEvent(E);
        }
    }

    // C-EFFECT kill credit (4.5): on a surviving victim for Window turns. If it dies to the owner, or to a creature whose
    // party leader is the owner (a summon), the owner gets its reward once (one credit per target ID, kernel Gate).
    [Serializable]
    public class QebKillCredit : QebMechFx
    {
        public string Reward = "heal"; public int Amount = 1, Heal = 3;
        public QebKillCredit() { DisplayName = "{{K|marked for harvest}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, int window, string reward, int amount, int heal)
        {
            var fx = h.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var o = fx[i] as QebKillCredit; if (o != null && o.CasterID == caster.ID) { o.Duration = Math.Max(o.Duration, window); return true; } }
            var e = new QebKillCredit { Reward = reward ?? "heal", Amount = amount, Heal = heal };
            e.Bind(caster, source, false); e.Duration = Math.Max(1, window);
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE; }
        public override string GetDetails() { return "Its death feeds another."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeDeathRemovalEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeDeathRemovalEvent E)
        {
            if (Duration > 0 && E.Dying == Object)
            {
                var owner = Caster;
                if (owner != null && QebLedger.Credits(owner, E.Killer) && QebMechanics.Gate(owner, QebMechanics.KSpawn, Object, 100000, 0xC4))
                {
                    if (E.Killer != owner) QebLedger.NoteKill(owner, Object);   // a summon's kill also feeds devour(kill)
                    QebLedgerModule.Grant(owner, Reward, Amount, Heal);
                }
                QebLedger.Purge(Object);
            }
            return base.HandleEvent(E);
        }
    }
}
