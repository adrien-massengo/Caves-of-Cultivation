using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using XRL;
using XRL.Core;
using XRL.Rules;
using XRL.World;
using XRL.World.Effects;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4c-time-phase-soul (1/3) QebMechanicsTime: MECHANICS_LIBRARY.md section 4.8. Canonical ids: haste, slow,
// speed-theft, energy-grant, stasis, stasis.hold, deferred, consequence, snapshot, rewind.
// Also hosts the helpers shared by QebMechanicsPhase.cs and QebMechanicsSoul.cs (same owner): QebTps (param readers
// with resolver fallback, dice), QebTime (GrantLock, slowed-by table), QebTimeLedger (C-LEDGER pending packets) and the
// effect base QebTpsFx.
//
// Guards: G-SPEED (every Speed change is a kernel QebMechShift: +60 library total, Speed floor 1; slows are native
// TimeDilatedIndependent with the penalty multiplier capped at 0.9); G-ENERGY (QebTime.Grant: one grant per 10 turns per
// creature through the C-WINDOW lock "time.grant", energy base clamped to 1999 as TimeCubed does; never turn
// processing; a 0-energy technique is refused); G-DEPTH (every deferred, consequence, hold release and crush packet is a
// QebTimeLedger entry resolved at the end of the player turn through QebWorld.Strike with family 4, FamDeath, so a
// deferred packet never re-defers and nothing resolves inside a native damage dispatch); G-ZONE (ledger entries drop
// when actor and target no longer share a zone; ZoneChange/Death/Load hooks purge them); G-BUDGET (Effects counter per
// applied effect, the per-turn QebMx.TickBudget for ledger resolution, Spawns via the spawn factory, Relocations via
// QebMove.Teleport).
// Saved state: NEW effect classes only (QebTpsFx base with Schema 1; QebTpsLink, QebStasisHold, QebDeferWard,
// QebConsequence, QebDripRecord). Transient: the ledger, the slowed-by table, QebDripRecord's ring (cleared on load,
// as the design's drip_count row specifies), QebStasisHold's stored damage (dropped on load, library 4.8).
// Native basis (decompile of build 2.0.211.57):
//   TimeDilatedIndependent(int Duration, double SpeedPenaltyMultiplier), Sync(): XRL.World.Effects/TimeDilatedIndependent.cs:21,60
//   GameObject.Energy (Statistic) and the TimeCubed base-value write / "< 2000" rule: XRL.World/GameObject.cs:140,
//     XRL.World.Effects/TimeCubed.cs:50,78
//   Stasis.EligibleForStasis, Stasis vetoes BeforeApplyDamageEvent: XRL.World.Effects/Stasis.cs:89,230;
//     Stasisfield.ProcessStasis/ShutdownStasis: XRL.World.Parts/Stasisfield.cs:80,101; GameObject.IsInStasis :17301
//   BeforeApplyDamageEvent / BeforeTookDamageEvent (IDamageEvent.Damage/Actor): XRL.World/IDamageEvent.cs; dispatch order
//     Physics.cs:3300 (BeforeApplyDamage) before :3751 (BeforeTookDamage)
//   Effect standard countdown on BeforeBeginTakeActionEvent for Brain objects: XRL.World/Effect.cs:659-666
//   GameObject.Heal(int, bool, bool, bool) :3391; XRLCore.RegisterOnEndPlayerTurnCallback (QebWorld uses it)
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    // ---------------- shared readers (Time, Phase, Soul): rider atom first, then the resolver's flat params ----------------
    public static class QebTps
    {
        // Riders carry few params of their own; the generator puts most numbers on the resolver (flat). An atom's own
        // key wins; otherwise the resolver's (section 1.1: one technique, one parameter block).
        public static QebMechAtom Src(QebMechContext c, QebMechAtom a, string key) { return QebParam.Src(c, a, key, QebRow.Always); }
        public static bool Has(QebMechContext c, QebMechAtom a, string key) { return Src(c, a, key).Params.Has(key); }
        public static string Str(QebMechContext c, QebMechAtom a, string key, string def = null) { return Src(c, a, key).Params.Str(key, def); }
        public static bool Mentions(QebMechContext c, QebMechAtom a, string key, string word)
        {
            var s = Str(c, a, key); return s != null && s.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        // Stage-indexed int, "_by_rank" list, or prose linear form ("7+E turns", "2 + S/2", "+10 + E, cap +20").
        public static int Num(QebMechContext c, QebMechAtom a, string key, int def) { return QebParam.Num(c, a, key, def, QebRow.Always, QebProse.Signed); }
        // Percent from "40", "0.35" or a stage list of either.
        public static int Pct(QebMechContext c, QebMechAtom a, string key, int def) { return QebParam.Pct(c, a, key, def, QebRow.Always); }
        // Damage range from `key` (pairs, stage lists, low/high on the resolver). False when the value is dice prose
        // (use Dice) or absent.
        public static bool Range(QebMechContext c, QebMechAtom a, string key, out int lo, out int hi)
        {
            lo = hi = 0; var s = Src(c, a, key);
            if (s != null && s.Params.Has(key))
            {
                if (DiceAt(s.Params.Str(key)) >= 0) return false;
                QebMx.Range(c, s, key, 0, 0, out lo, out hi); return hi > 0;
            }
            var r = c.Tech != null && c.Tech.Atoms.Length > 0 ? c.Tech.Atoms[0] : null;
            if (key == "damage" && r != null && r.Params.Has("low")) { QebMx.Range(c, r, "damage", 0, 0, out lo, out hi); return hi > 0; }
            return false;
        }
        // One amount: a dice expression in `key` ("2d6+E Cold"), else a range rolled through c.Roll (family scaling),
        // else def (already final).
        public static int Amount(QebMechContext c, QebMechAtom a, string key, int def)
        {
            string t = Str(c, a, key);
            if (DiceAt(t) >= 0) return Dice(t, c.Rank, c.Stage, def);
            int lo, hi; if (Range(c, a, key, out lo, out hi)) return c.Roll(lo, hi);
            return def;
        }
        // Everything Amount(c, a, key, def) can give, `usual` being the dice of def.
        internal static QebSpan AmountSpan(QebMechContext c, QebMechAtom a, string key, string usual = null)
        {
            string t = Str(c, a, key); int lo, hi;
            return DiceAt(t) >= 0 ? Spread(t, c.Rank, c.Stage) : Range(c, a, key, out lo, out hi) ? c.Span(lo, hi) : Spread(usual, c.Rank, c.Stage);
        }
        // Index of the first "NdM" in s, or -1. Allocation-free.
        public static int DiceAt(string s)
        {
            if (string.IsNullOrEmpty(s)) return -1;
            for (int i = 1; i + 1 < s.Length; i++)
                if (s[i] == 'd' && s[i - 1] >= '0' && s[i - 1] <= '9' && s[i + 1] >= '0' && s[i + 1] <= '9') { int j = i - 1; while (j > 0 && s[j - 1] >= '0' && s[j - 1] <= '9') j--; return j; }
            return -1;
        }
        static int Digits(string s, ref int i) { int n = 0; while (i < s.Length && s[i] >= '0' && s[i] <= '9') { if (n < 100000) n = n * 10 + (s[i] - '0'); i++; } return n; }
        static int Var(char v, int e, int stage) { return v == 'S' ? stage : e; }
        // Rolls the first "NdM" with trailing "+k", "+E", "+S", "+E/2", "+2*E" terms (N <= 20, M <= 100). def when none.
        public static int Dice(string s, int e, int stage, int def) { return Sum(s, e, stage, def, 0); }
        // The least and the most the same dice text can give (for the ability texts); a text without dice is one number.
        public static QebSpan Spread(string s, int e, int stage)
        {
            if (DiceAt(s) < 0) { int n = QebParam.Linear(s, 0, e, stage, 0); return new QebSpan(n, n); }
            return new QebSpan(Sum(s, e, stage, 0, -1), Sum(s, e, stage, 0, 1));
        }
        // side: 0 rolls, -1 every die shows 1, 1 every die shows its highest face.
        static int Sum(string s, int e, int stage, int def, int side)
        {
            int at = DiceAt(s); if (at < 0) return def;
            int i = at, n = Digits(s, ref i); i++; int m = Digits(s, ref i);
            n = Math.Max(1, Math.Min(20, n)); m = Math.Max(1, Math.Min(100, m));
            int total = 0; for (int k = 0; k < n; k++) total += side == 0 ? Stat.Random(1, m) : side < 0 ? 1 : m;
            while (i < s.Length)
            {
                while (i < s.Length && s[i] == ' ') i++;
                if (i >= s.Length || (s[i] != '+' && s[i] != '-')) break;
                int sign = s[i] == '-' ? -1 : 1; i++;
                while (i < s.Length && s[i] == ' ') i++;
                int term;
                if (i < s.Length && s[i] >= '0' && s[i] <= '9')
                {
                    int k2 = Digits(s, ref i);
                    if (i + 1 < s.Length && s[i] == '*' && (s[i + 1] == 'E' || s[i + 1] == 'S' || s[i + 1] == 'L')) { term = k2 * Var(s[i + 1], e, stage); i += 2; }
                    else term = k2;
                }
                else if (i < s.Length && (s[i] == 'E' || s[i] == 'S' || s[i] == 'L'))
                {
                    term = Var(s[i], e, stage); i++;
                    if (i < s.Length && s[i] == '/') { i++; int d = Digits(s, ref i); if (d > 0) term /= d; }
                }
                else break;
                total += sign * term;
            }
            return Math.Max(0, total);
        }
        // Cached "<tech id><suffix>" source keys (per cast; never on a per-turn path).
        static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, string>> keyCache = new ConcurrentDictionary<string, ConcurrentDictionary<string, string>>(StringComparer.Ordinal);
        public static string Key(QebMechContext c, string suffix)
        {
            string tech = c.Tech == null ? "qeb" : c.Tech.Id;
            ConcurrentDictionary<string, string> d; if (!keyCache.TryGetValue(suffix, out d)) keyCache[suffix] = d = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
            string k; if (!d.TryGetValue(tech, out k)) d[tech] = k = tech + suffix;
            return k;
        }
        public static bool HasAtom(QebMechTech t, string id)
        {
            if (t == null) return false;
            for (int i = 0; i < t.Atoms.Length; i++) if (t.Atoms[i].Id == id) return true;
            return false;
        }
        public static bool LawPhase(QebMechContext c) { return c.Phase == QebMechPhase.DomainBeat || c.Phase == QebMechPhase.UltimateFront; }
        // Refuse only as the resolver of a cast (section 4.1 grammar); a rider or a law phase just affects nothing.
        public static int Fail(QebMechContext c, string why)
        {
            if (c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast) { c.Reason = c.Reason ?? why; return -1; }
            return 0;
        }
        public static bool SolidAt(Cell cell) { return cell != null && cell.IsSolid(); }
        // Pauli pre-check (G-PHASE): the cell is open ground and no other live creature shares it.
        public static bool SafeGround(GameObject o, Cell cell)
        {
            if (cell == null || cell.IsSolid()) return false;
            foreach (var x in ApexCombat.Creatures(cell, o)) return false;
            return true;
        }
    }

    // ---------------- G-ENERGY / slowed-by record ----------------
    public static class QebTime
    {
        public const string GrantLock = "time.grant";
        public const int GrantLockTurns = 10, EnergyCeiling = 1999;
        public static bool GrantBlocked(GameObject o) { return o == null || QebMechanics.Locked(o, GrantLock); }
        // TimeCubed-style energy grant: base value raised, total clamped to 1999 (never reaches the 2000 extra-turn
        // threshold), shared 10-turn lockout for every library grant. Returns the energy actually granted.
        public static int Grant(GameObject o, int amount)
        {
            if (o == null || o.Energy == null || amount <= 0 || GrantBlocked(o)) return 0;
            int before = o.Energy.BaseValue, after = Math.Min(EnergyCeiling, before + Math.Min(1000, amount));
            if (after <= before) return 0;
            o.Energy.BaseValue = after;
            QebMechanics.Lock(o, GrantLock, GrantLockTurns);
            return after - before;
        }
        sealed class SlowMark { public int By; public long Until; }
        static readonly QebPerCreature<SlowMark> slows = new QebPerCreature<SlowMark>();
        public static void NoteSlow(GameObject actor, GameObject target, int turns)
        {
            if (actor == null || target == null) return;
            var m = slows.Of(target); m.By = actor.BaseID; m.Until = XRLCore.CurrentTurn + Math.Max(1, turns);
        }
        public static bool SlowedBy(GameObject actor, GameObject target)
        {
            SlowMark m;
            return actor != null && target != null && slows.Try(target, out m) && m.By == actor._BaseID && m.Until >= XRLCore.CurrentTurn && target.HasEffect<TimeDilatedIndependent>();
        }
        // Per-cast correlation between a resolver and its riders (haste drops spent, siphon moments). Reset per context.
        internal static QebMechContext lastCtx; internal static int lastDrops, lastMoments;
        internal static void Note(QebMechContext c, int drops, int moments) { if (lastCtx != c) { lastCtx = c; lastDrops = 0; lastMoments = 0; } lastDrops += drops; lastMoments += moments; }
        internal static int Drops(QebMechContext c) { return lastCtx == c ? lastDrops : 0; }
        internal static int Moments(QebMechContext c) { return lastCtx == c ? lastMoments : 0; }
    }

    // ---------------- C-LEDGER: pending time packets (deferred, consequence, hold release, crush, heals) ----------------
    // 64 fixed slots, at most 4 pending damage packets per target, drained at the end of every player turn through
    // QebWorld.Strike with family 4 (FamDeath): a resolving packet can never be deferred again (QebDeferWard skips while
    // family 4 resolves). Transient: cleared when the game changes (load); ZoneChange/Death hooks purge the creature's
    // entries (hostile packets dropped, ally forgive packets forgiven, so neither side loses). Allocation-free.
    public static class QebTimeLedger
    {
        public const byte KHostile = 0, KForgive = 1, KEcho = 2, KHeal = 3;
        struct Packet
        {
            public bool Live; public byte Kind; public GameObject Actor, Target; public string Type, Label;
            public int Amount, Pen, Pct, Cap, HealPct, Stage, Rank; public long Due, Last; public QebPolicy Policy; public Cell Where;
        }
        public const int Slots = 64, PerTarget = 4;
        static readonly Packet[] slots = new Packet[Slots];
        static int live; static XRLGame game;
        public static int Live { get { return live; } }
        public static int Resolved, Dropped;
        static void Sync() { if (game != The.Game) { Clear(); game = The.Game; } }
        public static void Clear() { for (int i = 0; i < Slots; i++) slots[i] = default(Packet); live = 0; }
        public static int Pending(GameObject target)
        {
            int n = 0; if (target == null) return 0;
            for (int i = 0; i < Slots; i++) if (slots[i].Live && slots[i].Target == target && slots[i].Kind != KHeal) n++;
            return n;
        }
        public static bool Has(GameObject actor, GameObject target, byte kind, long due)
        {
            for (int i = 0; i < Slots; i++) { var p = slots[i]; if (p.Live && p.Actor == actor && p.Target == target && p.Kind == kind && p.Due == due) return true; }
            return false;
        }
        public static bool Add(byte kind, GameObject actor, GameObject target, string type, int amount, int pen, int delay, int pctPerTurn, int cap, int healPct, QebPolicy policy, string label, int stage, int rank)
        {
            Sync();
            if (target == null || amount <= 0) return false;
            if (kind != KHeal && Pending(target) >= PerTarget) { Dropped++; return false; }
            int free = -1; for (int i = 0; i < Slots; i++) if (!slots[i].Live) { free = i; break; }
            if (free < 0) { Dropped++; return false; }
            long now = XRLCore.CurrentTurn; int c = cap > 0 ? Math.Min(QebWorld.MaxAmount, cap) : 200;
            slots[free] = new Packet
            {
                Live = true, Kind = kind, Actor = actor, Target = target, Type = type ?? "Physical", Label = label ?? "time", Amount = Math.Min(c, amount), Pen = pen,
                Pct = Math.Max(0, Math.Min(100, pctPerTurn)), Cap = c, HealPct = Math.Max(0, Math.Min(100, healPct)), Stage = stage, Rank = Math.Max(1, rank),
                Due = now + Math.Max(0, Math.Min(20, delay)), Last = now, Policy = policy, Where = target.CurrentCell
            };
            live++; return true;
        }
        // deferred(resolve): every pending hostile packet of this actor resolves at the end of this turn.
        public static int ResolveNow(GameObject actor)
        {
            int n = 0; long now = XRLCore.CurrentTurn;
            for (int i = 0; i < Slots; i++) if (slots[i].Live && slots[i].Actor == actor && (slots[i].Kind == KHostile || slots[i].Kind == KEcho)) { slots[i].Due = Math.Min(slots[i].Due, now); n++; }
            return n;
        }
        public static void DropFor(GameObject o)
        {
            if (o == null || live == 0) return;
            for (int i = 0; i < Slots; i++) if (slots[i].Live && (slots[i].Actor == o || slots[i].Target == o)) Drop(i);
        }
        static void Drop(int i) { if (slots[i].Live) { slots[i] = default(Packet); live--; Dropped++; } }
        internal static void OnEndPlayerTurn(XRLCore core) { if (live > 0) Drain(); }
        static GameObject NearestHostile(GameObject actor, Cell where, int r)
        {
            if (actor == null || where == null) return null; var z = where.ParentZone; GameObject best = null; int bd = int.MaxValue;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    var cell = ApexGeo.At(z, where.X + dx, where.Y + dy); if (cell == null) continue;
                    foreach (var o in ApexCombat.Creatures(cell, actor))
                    {
                        if (!QebWorld.Hostile(actor, o)) continue;
                        int d = Math.Max(Math.Abs(dx), Math.Abs(dy)); if (d < bd) { bd = d; best = o; }
                    }
                }
            return best;
        }
        public static int Drain()
        {
            if (live == 0 || QebWorld.Depth > 0) return 0;
            if (game != The.Game) { Clear(); game = The.Game; return 0; }
            long now = XRLCore.CurrentTurn; int done = 0;
            for (int i = 0; i < Slots; i++)
            {
                if (!slots[i].Live) continue;
                var p = slots[i];
                bool actorOk = p.Actor != null && ApexCombat.Alive(p.Actor);
                if (p.Kind != KEcho && !ApexCombat.Alive(p.Target)) { Drop(i); continue; }
                if (p.Kind != KForgive && !actorOk) { Drop(i); continue; }
                var tz = p.Target != null && QebWorld.Valid(p.Target) ? p.Target.CurrentZone : (p.Where == null ? null : p.Where.ParentZone);
                if (actorOk && tz != p.Actor.CurrentZone) { Drop(i); continue; }   // G-ZONE: hostile dropped, forgive forgiven
                if (p.Pct > 0 && now > p.Last)
                {
                    long steps = Math.Min(10, now - p.Last); int amt = p.Amount;
                    for (int k = 0; k < steps && amt < p.Cap; k++) amt = Math.Min(p.Cap, amt + Math.Max(1, amt * p.Pct / 100));
                    slots[i].Amount = amt; slots[i].Last = now; p.Amount = amt;
                }
                if (now < p.Due) continue;
                var target = p.Target;
                if (p.Kind == KEcho && !ApexCombat.Alive(target)) target = NearestHostile(p.Actor, p.Where, 3);
                slots[i] = default(Packet); live--;
                if (target == null || !ApexCombat.Alive(target)) { Dropped++; continue; }
                var scope = QebScale.Enter(p.Stage, p.Rank);
                try
                {
                    ref QebBudget b = ref QebMx.TickBudget();
                    switch (p.Kind)
                    {
                        case KHeal: if (QebVital.Heal(p.Actor, target, p.Amount) > 0) done++; break;
                        case KForgive:
                            if (actorOk && QebWorld.Strike(p.Actor, target, p.Type, p.Amount, p.Pen, p.Label, QebPolicy.Indiscriminate, ref b, QebWorld.FamDeath) > 0) done++;
                            break;
                        default:
                            {
                                int dealt = QebWorld.Strike(p.Actor, target, p.Type, p.Amount, p.Pen, p.Label, p.Policy, ref b, QebWorld.FamDeath);
                                if (dealt > 0) { done++; if (p.HealPct > 0 && actorOk) QebVital.Heal(p.Actor, p.Actor, dealt * p.HealPct / 100); }
                            }
                            break;
                    }
                }
                catch (Exception e) { QebMechanics.Faults++; MetricsManager.LogWarning("QEB time ledger packet failed: " + e.Message); }
                finally { QebScale.Exit(scope); }
            }
            Resolved += done;
            return done;
        }
    }

    // ---------------- section 4.8 handlers ----------------
    public sealed class QebTimeModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("haste", Haste, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("slow", Slow, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("speed-theft", SpeedTheft, QebMechFlags.Harmful | QebMechFlags.Notes, null, SpeedTheftCheck);
            QebMechanics.Register("energy-grant", EnergyGrant, QebMechFlags.Beneficial | QebMechFlags.Notes, null, EnergyCheck);
            QebMechanics.Register("stasis", Stasis, QebMechFlags.Harmful | QebMechFlags.Beneficial | QebMechFlags.Spawns | QebMechFlags.Notes);
            QebMechanics.Register("stasis.hold", StasisHold, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("deferred", Deferred, QebMechFlags.Harmful | QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("consequence", Consequence, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("snapshot", Snapshot, QebMechFlags.Beneficial | QebMechFlags.Passive | QebMechFlags.Notes);
            QebMechanics.Register("rewind", Rewind, QebMechFlags.Beneficial | QebMechFlags.Moves | QebMechFlags.Notes, null, RewindCheck);
            // One Evolve hook removes every QebTpsFx the creature cast on itself (Time, Phase and Soul effects; passive
            // rows are re-applied post-commit by the organ). The ledger follows ZoneChange/Death/Load.
            QebMechanics.AddHook(QebMechHookKind.Evolve, OnEvolve);
            QebMechanics.AddHook(QebMechHookKind.ZoneChange, OnZone);
            QebMechanics.AddHook(QebMechHookKind.Death, OnDeath);
            QebMechanics.AddHook(QebMechHookKind.Load, OnLoad);
            QebMechanics.AddBusy(StasisBusy);
        }
        static void OnEvolve(GameObject o) { QebTpsFx.RemoveSelfCast(o); }
        static void OnZone(GameObject o) { QebTimeLedger.DropFor(o); }
        static void OnDeath(GameObject o) { QebTimeLedger.DropFor(o); }
        static void OnLoad(GameObject o) { QebTimeLedger.Clear(); }
        static string StasisBusy(GameObject o) { return o != null && o.IsInStasis() ? "you are held outside time." : null; }

        // ---------------- haste ----------------
        static int Haste(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int speed = QebMx.Clamp(QebTps.Num(c, a, "speed", QebTps.Num(c, a, "owner_speed", 10 + 2 * c.Stage)), 1, 60);
            int turns = QebMx.Clamp(QebTps.Num(c, a, "turns", QebTps.Num(c, a, "owner_speed_turns", 5)), 1, 30);
            int spent = 0;
            if (c.AtomIndex == 0 && QebTps.Has(c, a, "extra_turns_per_drop"))
            {
                int per = QebTps.Num(c, a, "extra_turns_per_drop", 1), max = QebMx.Clamp(QebTps.Num(c, a, "max_drops", 10), 0, 10);
                if (c.Facts != null) return c.Note("speed", speed, "turns", turns, "per_drop", per, "drops", max);
                int have = Math.Min(max, QebMechanics.CounterGet(c.Actor, "Drops"));
                if (have > 0 && QebMechanics.CounterSpend(c.Actor, "Drops", have)) { spent = have; turns = Math.Min(30, turns + per * have); }
            }
            if (c.Facts != null) return c.Note("speed", speed, "turns", turns);
            QebTime.Note(c, spent, 0);
            // Resolver: the gathered friends (self, or allies of a Protective disc). Rider: the caster, or the friends of a
            // Protective technique (beneficial inversion rule).
            bool friends = c.AtomIndex == 0 || c.Policy == QebPolicy.Protective || c.Str(a, "target", null) == "friends";
            string src = QebTps.Key(c, ".haste"); int n = 0;
            if (!friends) return QebMechShift.Grant(c.Actor, c.Actor, src, "{{C|hasted}}", "Speed", speed, turns) ? 1 : 0;
            var list = QebMx.Friends(c); int cap = Math.Max(1, c.Cap + 1);
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var f = list[i]; if (!QebMx.Help(c, f)) continue;
                if (f != c.Actor && !c.Charge(QebCharge.Effects)) break;
                if (QebMechShift.Grant(f, c.Actor, src, "{{C|hasted}}", "Speed", speed, turns)) n++;
            }
            return n;
        }

        // ---------------- slow ----------------
        // Native TimeDilatedIndependent per target (the design's named native; Speed never below 10% of base, i.e. >= 1).
        static int Slow(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int pct = QebTps.Pct(c, a, "slow_percent", QebTps.Pct(c, a, "plate_slow_percent", 25));
            int turns = QebTps.Num(c, a, "slow_turns", QebTps.Num(c, a, "amber_turns", QebTps.Num(c, a, "turns", 4)));
            if (QebTps.LawPhase(c) && !QebTps.Has(c, a, "slow_turns")) turns = 2;   // Domain: "slowed while inside", refreshed per beat
            bool halveOnSave = QebTps.Has(c, a, "save_effect");
            if (c.Facts != null) return c.Note("percent", pct <= 0 ? 0 : QebMx.Clamp(pct, 5, 90), "turns", QebMx.Clamp(turns, 1, 20), "dc", QebMx.Dc(c, QebTps.Src(c, a, "save"), null, 14 + c.Stage));
            int n = 0; var list = c.Victims;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                int p = pct, t = turns;
                if (QebMx.Saves(c, QebTps.Src(c, a, "save"), h, null, 14 + c.Stage)) { if (!halveOnSave) continue; p /= 2; t = Math.Max(1, t / 2); }
                if (p <= 0) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (Dilate(h, c.Actor, QebMx.Clamp(t, 1, 20), QebMx.Clamp(p, 5, 90))) { QebTime.NoteSlow(c.Actor, h, t); n++; }
            }
            return n;
        }
        public static bool Dilate(GameObject h, GameObject actor, int turns, int pct)
        {
            double mult = Math.Min(0.9, Math.Max(0.05, pct / 100.0));
            var old = h.GetEffect<TimeDilatedIndependent>();
            if (old != null)
            {
                old.Duration = Math.Max(old.Duration, turns);
                if (!old.SpeedPenaltyMultiplier.HasValue || old.SpeedPenaltyMultiplier.Value < mult) { old.SpeedPenaltyMultiplier = mult; old.Sync(); }
                return true;
            }
            return h.ApplyEffect(new TimeDilatedIndependent(turns, mult), actor);
        }

        // ---------------- speed-theft ----------------
        // M7e (run mech-a14): taking moments with no slowed creature in reach committed and did nothing.
        static string SpeedTheftCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || c.Phase != QebMechPhase.Cast || c.Actor == null || QebTps.Str(c, a, "mode", "pair") != "siphon") return null;
            var o = c.Origin ?? c.Actor.CurrentCell; if (o == null) return null;
            int r = QebMx.Clamp(QebTps.Num(c, a, "radius", 5), 1, 9);
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (!QebDomain.InDisc(dx, dy, r)) continue;
                    var cell = ApexGeo.At(o.ParentZone, o.X + dx, o.Y + dy); if (cell == null) continue;
                    foreach (var h in ApexCombat.Creatures(cell, c.Actor)) if (QebTime.SlowedBy(c.Actor, h) || QebSoulPressed.By(h, c.Actor)) return null;
                }
            return "no creature you have slowed is within " + r + ".";
        }
        static int SpeedTheft(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string mode = QebTps.Str(c, a, "mode", "pair");
            string key = QebTps.Key(c, ".theft");
            if (mode == "siphon")
            {
                // Moments: creatures near the caster that it has slowed (or pressed, Soul); +per moment, capped (G-SPEED).
                int r = QebMx.Clamp(QebTps.Num(c, a, "radius", 5), 1, 9), per = QebMx.Clamp(QebTps.Num(c, a, "speed_per_moment", 3), 1, 10);
                int cap = QebMx.Clamp(QebTps.Num(c, a, "speed_cap", 18), 1, 60), turns = QebMx.Clamp(QebTps.Num(c, a, "turns", 4), 1, 20);
                if (c.Facts != null) return c.Note("speed", per, "most", cap, "turns", turns, "radius", r);
                var o = c.Origin; var z = c.Zone; int moments = 0; GameObject first = null;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (!QebDomain.InDisc(dx, dy, r)) continue;
                        var cell = ApexGeo.At(z, o.X + dx, o.Y + dy); if (cell == null) continue;
                        foreach (var h in ApexCombat.Creatures(cell, c.Actor)) if (QebTime.SlowedBy(c.Actor, h) || QebSoulPressed.By(h, c.Actor)) { moments++; if (first == null) first = h; }
                    }
                QebTime.Note(c, 0, moments);
                if (moments == 0) return 0;
                return QebMechShift.Grant(c.Actor, c.Actor, key, "{{C|stolen moments}}", "Speed", Math.Min(cap, per * moments), turns) ? moments : 0;
            }
            int amount = QebMx.Clamp(QebTps.Num(c, a, "speed_stolen", QebTps.Num(c, a, "amount", 6)), 1, 30);
            int t2 = QebMx.Clamp(QebTps.Num(c, a, "steal_turns", QebTps.Num(c, a, "turns", 5)), 1, 20);
            int capPair = QebMx.Clamp(QebTps.Num(c, a, "speed_cap", 60), 1, 60);
            if (c.Facts != null) return c.Note("speed", amount, "most", capPair, "turns", t2, "dc", QebMx.Dc(c, QebTps.Src(c, a, "save"), null, 14 + c.Stage));
            int n = 0; var list = c.Victims;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h) || !h.HasStat("Speed")) continue;
                if (QebMx.Saves(c, QebTps.Src(c, a, "save"), h, null, 14 + c.Stage)) continue;   // save: no theft
                if (!c.Charge(QebCharge.Effects)) break;
                if (!QebMechShift.Grant(h, c.Actor, key, "{{c|robbed of time}}", "Speed", -amount, t2)) continue;
                QebTpsLink.Add(c.Actor, key, "Speed", amount, capPair, h, t2, "{{C|stolen time}}");
                n++;
            }
            return n;
        }

        // ---------------- energy-grant ----------------
        static string EnergyCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (c.Tech != null && c.Tech.Energy <= 0 && !c.Tech.Passive) return "a working that costs no time cannot lend any.";
            if (c.Tech != null && c.Tech.Atoms.Length > 0 && c.Tech.Atoms[0] == a && QebTime.GrantBlocked(c.Actor)) return "time will not lend twice so soon.";
            return null;
        }
        static int EnergyGrant(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Tech == null || c.Tech.Energy <= 0) return 0;   // G-ENERGY: never free
            if (c.Facts != null)
                return c.Note("energy", QebMx.Clamp(QebTps.Num(c, a, "energy_grant", QebTps.Num(c, a, "energy_grant.amount", QebTps.Num(c, a, "amount", 500))), 1, 1000), "rank", QebTps.Num(c, a, "energy_grant.unlock_rank", 0),
                    "drops", QebTps.Num(c, a, "energy_grant.requires_drops", 0), "moments", QebTps.Num(c, a, "energy_grant.requires_moments", 0));
            int unlock = QebTps.Num(c, a, "energy_grant.unlock_rank", 0); if (unlock > 0 && c.Rank < unlock) return 0;
            int drops = QebTps.Num(c, a, "energy_grant.requires_drops", 0); if (drops > 0 && QebTime.Drops(c) < drops) return 0;
            int moments = QebTps.Num(c, a, "energy_grant.requires_moments", 0); if (moments > 0 && QebTime.Moments(c) < moments) return 0;
            int amount = QebTps.Num(c, a, "energy_grant", QebTps.Num(c, a, "energy_grant.amount", QebTps.Num(c, a, "amount", 500)));
            if (QebTime.GrantBlocked(c.Actor)) return QebTps.Fail(c, "time will not lend twice so soon.");
            int got = QebTime.Grant(c.Actor, QebMx.Clamp(amount, 1, 1000));
            if (got > 0) ApexCombat.Note(c.Actor, "Borrowed time floods into you (+" + got + " energy).");
            return got > 0 ? 1 : 0;
        }

        // ---------------- stasis ----------------
        // One native Stasisfield per held creature through the spawn factory (Temporary, ExistenceSupport keyed to the
        // caster: owner death or zone change ends it). Hostiles: save, at most 3 turns. Allies: at most 2 turns, the
        // player at most 1 (library HYPOTHESIS fallback: no voluntary early exit is assumed). Never the caster's own cell
        // unless self_allowed_from_rank. A same-cast stasis.hold rider's ledger is installed BEFORE the field so it sees
        // the damage native Stasis bounces.
        static int Stasis(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string mode = QebTps.Str(c, a, "mode", c.Policy == QebPolicy.Protective ? "ally" : "any");
            int baseTurns = QebTps.Num(c, a, "stasis_turns", QebTps.Num(c, a, "turns", QebTps.Num(c, a, "basin_stasis_turns", QebTps.Num(c, a, "hostile_stasis_turns", 2))));
            int selfRank = QebTps.Num(c, a, "self_allowed_from_rank", 99);
            bool hold = QebTps.HasAtom(c.Tech, "stasis.hold");
            int cap = Math.Max(1, c.Ultimate ? c.Cap : QebTps.LawPhase(c) ? 1 : c.Cap), n = 0; string only = QebTps.Str(c, a, "marked", null);      // an ultimate stops the time of everyone (v1.2.1); "marked": of the marked only
            if (c.Facts != null) return c.Note("ally_turns", QebMx.Clamp(baseTurns, 1, 2), "player_turns", 1, "turns", QebMx.Clamp(baseTurns, 1, 3), "held", cap, "heal", QebTps.AmountSpan(c, a, "release_heal"), "self_rank", selfRank, "dc", QebMx.Dc(c, QebTps.Src(c, a, "save"), "Willpower", 14 + c.Stage));
            for (int pass = 0; pass < 2 && n < cap; pass++)
            {
                // pass 0: allies (ally/any modes); pass 1: hostiles (encase/hostile/any modes)
                bool allyPass = pass == 0;
                if (allyPass && (mode == "encase" || mode == "hostile" || c.Phase == QebMechPhase.UltimateFront)) continue;   // "Allies are not held"
                if (!allyPass && mode == "ally") continue;
                var list = allyPass ? c.Friends : c.Victims;
                for (int i = 0; i < list.Count && n < cap; i++)
                {
                    var h = list[i]; if (h == null || !ApexCombat.Alive(h) || h.IsInStasis() || !XRL.World.Effects.Stasis.EligibleForStasis(h)) continue;
                    if (allyPass)
                    {
                        if (!QebMx.Help(c, h)) continue;
                        if (h == c.Actor && c.Rank < selfRank) continue;   // owner_cell: never (unless allowed from a rank)
                        if (mode == "any" && c.Target != null && h != c.Target) continue;
                    }
                    else
                    {
                        if (!QebMx.Harm(c, h, mode == "hostile")) continue;   // "hostile": no strangers either
                        if (only != null && !XRL.World.Effects.QebNamedMark.Has(c.Actor, h, only)) continue;
                        if (!c.Flag(a, "no_save", false) && QebMx.Saves(c, QebTps.Src(c, a, "save"), h, "Willpower", 14 + c.Stage)) continue;
                    }
                    int turns = QebMx.Clamp(baseTurns, 1, allyPass ? (h.IsPlayer() ? 1 : 2) : 3);
                    if (!c.Charge(QebCharge.Effects)) return n;
                    QebStasisHold pre = null;
                    if (hold || QebTps.Has(c, a, "release_heal"))
                    {
                        int hlo = 0, hhi = 0; if (allyPass) QebTps.Range(c, a, "release_heal", out hlo, out hhi);
                        pre = QebStasisHold.Grant(h, c, allyPass ? 0 : 1, turns, c.Scale(hlo), c.Scale(hhi));
                    }
                    string why;
                    var field = QebSpawnFactory.Create(c.Actor, "stasisfield", h.CurrentCell, turns, c.Policy, ref c.Budget, out why, c.Tech.Id, null, 0, c.Ultimate);
                    if (field == null || !h.IsInStasis())
                    {
                        if (pre != null) { pre.Cancelled = true; h.RemoveEffect(pre); }
                        if (field != null) QebSpawnFactory.Expire(field, true);
                        if (n == 0 && c.Reason == null && why != null) c.Reason = why;
                        continue;
                    }
                    n++;
                }
            }
            if (n == 0 && c.AtomIndex == 0 && c.Phase == QebMechPhase.Cast && c.Reason != null) return -1;
            return n;
        }

        // ---------------- stasis.hold ----------------
        static int StasisHold(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            if (c.Facts != null) return c.Note("most", XRL.World.Effects.QebStasisHold.CapOf(c, a), "share", XRL.World.Effects.QebStasisHold.MultOf(c, a), "burst", QebTps.AmountSpan(c, a, "release_burst"));
            int n = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                var list = pass == 0 ? c.Victims : c.Friends;
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i]; if (h == null || !h.IsInStasis()) continue;
                    var e = QebTpsFx.Find<QebStasisHold>(h, c.Tech.Id);
                    if (e == null) e = QebStasisHold.Grant(h, c, pass == 0 ? 1 : 0, 3, 0, 0);
                    if (e == null) continue;
                    e.Configure(c, a); n++;
                }
            }
            return n;
        }

        // ---------------- deferred ----------------
        static int Deferred(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string mode = QebTps.Str(c, a, "mode", c.Policy == QebPolicy.Protective ? "forgive" : "compound");
            if (mode == "resolve") return c.Facts != null ? c.Note() : QebTimeLedger.ResolveNow(c.Actor);
            if (mode == "forgive")
            {
                int pct = QebMx.Clamp(QebTps.Pct(c, a, "ally_forgive_percent", QebTps.Pct(c, a, "forgive_percent", QebTps.Pct(c, a, "pct", 25))), 0, 90);
                int delay = QebMx.Clamp(QebTps.Num(c, a, "ally_defer_turns", QebTps.Num(c, a, "defer_turns", QebTps.Num(c, a, "delay", 2))), 1, 6);
                int turns = QebMx.Clamp(QebTps.Num(c, a, "turns", 3), 1, 10), n = 0;
                if (c.Facts != null) return c.Note("forgiven", pct, "delay", delay, "turns", turns);
                var list = QebMx.Friends(c);
                for (int i = 0; i < list.Count; i++)
                {
                    var f = list[i]; if (!QebMx.Help(c, f)) continue;
                    if (!c.Charge(QebCharge.Effects)) break;
                    if (QebDeferWard.Grant(f, c.Actor, c.Tech.Id, pct, delay, turns)) n++;
                }
                return n;
            }
            // M7e, "stayed blow" (time stilled.holy signature): no debt. While the mark lasts, what the marked creature
            // deals to the caster's allies arrives `stay_delay` turns late and at `stay_percent` strength.
            if (QebTps.Has(c, a, "stayed_blow"))
            {
                int turns = QebMx.Clamp(QebTps.Num(c, a, "mark_turns", 3), 1, 10), n = 0; var marked = c.Victims;
                int keep = QebMx.Clamp(QebTps.Pct(c, a, "stay_percent", 50), 10, 90), late = QebMx.Clamp(QebTps.Num(c, a, "stay_delay", 1), 1, 6);
                if (c.Facts != null) return c.Note("share", keep, "delay", late, "turns", turns);
                for (int i = 0; i < marked.Count; i++)
                {
                    var h = marked[i]; if (!QebMx.Harm(c, h)) continue;
                    if (!c.Charge(QebCharge.Effects)) break;
                    if (XRL.World.Effects.QebStayedBlow.Grant(h, c.Actor, c.Tech.Id, keep, late, turns)) n++;
                }
                return n;
            }
            // compound (or a plain countdown): the debt is booked now and paid later through the ledger.
            int lo, hi; bool dice = QebTps.DiceAt(QebTps.Str(c, a, "debt_base")) >= 0 || QebTps.DiceAt(QebTps.Str(c, a, "damage")) >= 0;
            bool have = QebTps.Range(c, a, "debt_base", out lo, out hi) || QebTps.Range(c, a, "damage", out lo, out hi) || QebTps.Range(c, a, "release", out lo, out hi);
            if (!have && !dice) return 0;
            string owed = dice ? QebTps.DiceAt(QebTps.Str(c, a, "debt_base")) >= 0 ? "debt_base" : "damage" : null;
            int dly = QebMx.Clamp(QebTps.Num(c, a, "delay", QebTps.Num(c, a, "amber_turns", QebTps.Num(c, a, "countdown_turns", QebTps.Num(c, a, "defer_turns", 2)))), 1, 10);
            int per = QebTps.Pct(c, a, "compound_per_turn", QebTps.Pct(c, a, "deferred_compound_per_beat", QebTps.Pct(c, a, "compound_per_beat", 0)));
            bool compound = mode == "compound";
            int cap = QebMx.Clamp(QebTps.Num(c, a, "deferred_cap_per_target", QebTps.Num(c, a, "debt_cap_per_target", 200)), 1, 400);
            // "You heal x% of what is paid" (time stilled.demonic): only rows that carry a drain atom heal from the debt.
            int heal = QebTps.HasAtom(c.Tech, "drain") ? QebMx.Clamp(QebTps.Pct(c, a, "heal_fraction", 0), 0, 50) : 0;
            if (c.Facts != null)
            {
                var debt = dice ? QebTps.AmountSpan(c, a, owed) : c.Span(lo, hi); if (compound && per <= 0) debt = new QebSpan(debt.Low * 125 / 100, debt.High * 125 / 100);
                return c.Note("damage", debt, "delay", dly, "growth", compound ? per : 0, "most", cap, "share", heal, "dc", QebMx.Dc(c, QebTps.Src(c, a, "save"), null, 14 + c.Stage));
            }
            string type = c.DamageType(QebTps.Src(c, a, "type"));
            bool halve = QebTps.Has(c, a, "save_effect");
            int count = 0; var victims = c.Victims;
            for (int i = 0; i < victims.Count; i++)
            {
                var h = victims[i]; if (!QebMx.Harm(c, h)) continue;
                int amount = dice ? QebTps.Amount(c, a, owed, 0) : c.Roll(lo, hi);
                int grow = compound ? per : 0;
                if (compound && per <= 0) amount = amount * 125 / 100;   // library compound: x1.25 at resolution
                if (QebMx.Saves(c, QebTps.Src(c, a, "save"), h, null, 14 + c.Stage)) { if (!halve) continue; grow = 0; amount /= 2; }   // "debt not compounding"
                if (amount <= 0) continue;
                if (QebTimeLedger.Add(QebTimeLedger.KHostile, c.Actor, h, type, amount, c.Pen(0), dly, grow, cap, heal, c.Policy, c.Label, c.Stage, c.Rank)) count++;
            }
            return count;
        }

        // ---------------- consequence ----------------
        // Design (time echo): the blow lands again after consequence_delay_turns at consequence_fraction, on the nearest
        // hostile within 3 when the first target is dead; an Agility save halves it. Library: a `trigger` param instead
        // installs QebConsequence (the target is punished once when it attacks / moves / acts within n turns).
        static int Consequence(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string type = c.DamageType(QebTps.Src(c, a, "type"));
            int lo, hi; bool dice = QebTps.DiceAt(QebTps.Str(c, a, "damage")) >= 0;
            if (!QebTps.Range(c, a, "damage", out lo, out hi) && !dice) { lo = 4 + 2 * c.Stage; hi = 8 + 3 * c.Stage; }
            int n = 0; var list = c.Victims;
            string trigger = QebTps.Str(c, a, "trigger");
            if (trigger != null)
            {
                int turns = QebMx.Clamp(QebTps.Num(c, a, "turns", 3), 1, 10);
                if (c.Facts != null) return c.Note("damage", dice ? new QebSpan(0, 0) : c.Span(lo, hi), "turns", turns);
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i]; if (!QebMx.Harm(c, h)) continue;
                    if (!c.Charge(QebCharge.Effects)) break;
                    if (QebConsequence.Grant(h, c, trigger, turns, dice ? 0 : c.Scale(lo), dice ? 0 : c.Scale(hi), type)) n++;
                }
                return n;
            }
            int frac = QebMx.Clamp(QebTps.Pct(c, a, "consequence_fraction", 50), 10, 100);
            int delay = QebMx.Clamp(QebTps.Num(c, a, "consequence_delay_turns", QebTps.Num(c, a, "delay", 2)), 1, 10);
            if (c.Facts != null)
            {
                var full = dice ? QebTps.AmountSpan(c, a, "damage") : c.Span(lo, hi);
                return c.Note("damage", new QebSpan(full.Low * frac / 100, full.High * frac / 100), "share", frac, "delay", delay, "dc", QebMx.Dc(c, QebTps.Src(c, a, "save"), null, 14 + c.Stage));
            }
            long due = XRLCore.CurrentTurn + delay;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h) || QebTimeLedger.Has(c.Actor, h, QebTimeLedger.KEcho, due)) continue;   // once per bearer turn
                int amount = (dice ? QebTps.Amount(c, a, "damage", 0) : c.Roll(lo, hi)) * frac / 100;
                if (QebMx.Saves(c, QebTps.Src(c, a, "save"), h, null, 14 + c.Stage)) amount /= 2;
                if (amount <= 0) continue;
                if (QebTimeLedger.Add(QebTimeLedger.KEcho, c.Actor, h, type, amount, c.Pen(0), delay, 0, QebWorld.MaxAmount, 0, c.Policy, c.Label, c.Stage, c.Rank)) n++;
            }
            return n;
        }

        // ---------------- snapshot ----------------
        static int Snapshot(QebMechContext c, QebMechAtom a)
        {
            int buffer = QebMx.Clamp(QebTps.Num(c, a, "buffer_turns", 3), 1, 5);
            if (c.Facts != null) return c.Note("turns", buffer);
            if (c.Actor == null) return 0;
            bool passive = c.Phase == QebMechPhase.Passive;
            var rec = QebDripRecord.Ensure(c.Actor, c.Tech.Id, buffer, passive, passive ? 0 : QebMx.Clamp(QebTps.Num(c, a, "turns", 10), 1, 50));
            if (rec == null) return 0;
            if (!passive) rec.Record(true);
            return 1;
        }

        // ---------------- rewind ----------------
        static string RewindCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (c.Tech == null || c.Tech.Atoms.Length == 0 || c.Tech.Atoms[0] != a) return null;
            var rec = QebTpsFx.Find<QebDripRecord>(c.Actor, null);
            int slot; if (rec == null || !rec.Get(1, out slot)) return "no drop has been counted yet.";
            return null;
        }
        static int Rewind(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive || c.Actor == null && c.Facts == null) return 0;
            bool self = QebTps.Has(c, a, "self_rewind");
            int back = QebMx.Clamp(QebTps.Num(c, a, "lookback_turns", self ? 3 : 2), 1, 5);
            if (self && QebTps.Mentions(c, a, "self_rewind", "lookback 3")) back = 3;
            int cap = QebMx.Clamp(QebTps.Num(c, a, "hp_cap", 8 + 2 * c.Rank), 1, 400);
            if (self && QebTps.Mentions(c, a, "self_rewind", "doubled")) cap *= 2;
            if (c.Facts != null) return c.Note("turns", back, "most", cap);
            var rec = QebTpsFx.Find<QebDripRecord>(c.Actor, null);
            int slot; if (rec == null || !rec.Get(back, out slot)) return QebTps.Fail(c, "no drop has been counted yet.");
            var o = c.Actor; var z = o.CurrentZone;
            if (z == null || rec.ZoneOf(slot) != z.ZoneID) return QebTps.Fail(c, "the record does not reach across zones.");
            int done = 0;
            // HP: up to the recorded value, capped (manual use: no 25% reaction cap, never above the record).
            var hp = o.GetStat("Hitpoints");
            if (hp != null && rec.HpOf(slot) > hp.Value) { int got = o.Heal(Math.Min(cap, rec.HpOf(slot) - hp.Value), true, true, false); if (got > 0) done++; }
            // Effects: removable negative effects gained since the record.
            done += rec.RemoveNewNegatives(slot);
            // Position: same zone, open and empty (relocation rules; reality distortion honoured by the teleport).
            var cell = ApexGeo.At(z, rec.XOf(slot), rec.YOf(slot));
            if (cell != null && cell != o.CurrentCell && QebMove.DestRefusal(o, cell, z, false) == null && QebMove.Teleport(c, o, cell, false) == null) done++;
            rec.ClearRing();   // the snapshot is consumed
            ApexCombat.Note(o, "The hand of the clock turns back.");
            return Math.Max(1, done);
        }
    }
}

namespace XRL.World.Effects
{
    // Base of every M4c-time-phase-soul effect (NEW class, Schema 1): source technique, caster ID resolved lazily in the
    // bearer's zone (G-ZONE: a caster that cannot be resolved once is treated as gone), passive flag. DeepCopy keeps
    // the subclass data but drops the caster link (copies are inert).
    [Serializable]
    public abstract class QebTpsFx : Effect
    {
        public string Source = "", CasterID = ""; public bool Passive; public int Schema = 1;
        [NonSerialized] GameObject casterCache; [NonSerialized] bool casterLost;
        public override bool UseStandardDurationCountdown() { return !Passive; }
        public GameObject Caster
        {
            get
            {
                if (string.IsNullOrEmpty(CasterID) || casterLost) return null;
                if (casterCache != null && QudEvolutionBenchmark.QebWorld.Valid(casterCache) && casterCache.ID == CasterID) return casterCache;
                if (Object != null && Object.ID == CasterID) { casterCache = Object; return Object; }
                casterCache = QudEvolutionBenchmark.QebMx.Find(Object, CasterID);
                if (casterCache == null) casterLost = true;
                return casterCache;
            }
        }
        public GameObject LiveCaster { get { var c = Caster; return c != null && ApexCombat.Alive(c) && Object != null && c.CurrentZone == Object.CurrentZone ? c : null; } }
        // v0.6.3.1: same rule as QebMechFx.HarmRefused (a negative effect of a wild NPC caster is refused for a creature the caster must spare)
        public bool HarmRefused(GameObject obj)
        {
            if (obj == null || string.IsNullOrEmpty(CasterID) || (GetEffectType() & TYPE_NEGATIVE) == 0) return false;
            var c = Caster; return c != null && c != obj && QudEvolutionBenchmark.QebWorld.NpcSpares(c, obj);
        }
        public override bool Apply(GameObject obj) { return !HarmRefused(obj); }
        public void Bind(GameObject caster, string source, bool passive)
        {
            CasterID = caster == null ? "" : caster.ID; casterCache = caster; casterLost = false; Source = source ?? ""; Passive = passive;
            if (passive) Duration = DURATION_INDEFINITE;
        }
        public void Renew(GameObject caster, string source) { if (caster != null && LiveCaster == null) Bind(caster, source, Passive); }   // as QebMechFx.Renew
        public override Effect DeepCopy(GameObject Parent)
        {
            var e = (QebTpsFx)base.DeepCopy(Parent); e.CasterID = ""; e.Source = ""; e.casterCache = null; e.casterLost = true; return e;
        }
        // Evolve hook (C-EFFECT): every effect of this family the creature cast on itself is removed (passives are
        // re-applied after the commit by the organ).
        public static void RemoveSelfCast(GameObject o)
        {
            if (o == null) return; string id = o.ID; var fx = o.Effects;
            for (int i = fx.Count - 1; i >= 0; i--) { if (i >= fx.Count) continue; var m = fx[i] as QebTpsFx; if (m != null && m.CasterID == id) o.RemoveEffect(m); }
        }
        public static T Find<T>(GameObject o, string source) where T : QebTpsFx
        {
            if (o == null) return null; var fx = o.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var m = fx[i] as T; if (m != null && (source == null || m.Source == source)) return m; }
            return null;
        }
    }

    // C-EFFECT pair link on the CASTER (speed-theft pair, soul-rend steal): the caster's gain (kernel QebMechShift with
    // the same source key as the partners' losses) is per * live partners, capped; partners that died, left the zone or
    // lost their shift stop counting; on removal the caster's gain and every resolvable partner's loss end together.
    [Serializable]
    public class QebTpsLink : QebTpsFx
    {
        public string Stat = "Speed", Partners = "", Label = ""; public int Per = 1, Cap = 60, Count;
        [NonSerialized] GameObject[] cache; [NonSerialized] bool resolved;
        public QebTpsLink() { DisplayName = "{{C|bound}}"; Duration = 1; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return Stat + " drawn from " + Count + " partner" + (Count == 1 ? "" : "s") + "."; }
        public static void Add(GameObject caster, string key, string stat, int per, int cap, GameObject partner, int turns, string label)
        {
            if (caster == null || partner == null) return;
            var l = Find<QebTpsLink>(caster, key);
            if (l == null)
            {
                l = new QebTpsLink { Stat = stat, Per = Math.Max(1, per), Cap = Math.Max(1, cap), Label = label ?? "" };
                l.Bind(caster, key, false); l.Duration = Math.Max(1, turns);
                if (!caster.ApplyEffect(l, caster)) return;
            }
            l.Duration = Math.Max(l.Duration, turns); l.Per = Math.Max(1, per);
            string id = partner.ID;
            if (QudEvolutionBenchmark.QebMx.ListHas(l.Partners, id) == false)
            {
                int n = 0; for (int i = 0; i < l.Partners.Length; i++) if (l.Partners[i] == ',') n++;
                if (l.Partners.Length == 0) l.Partners = id; else if (n < 7) l.Partners = l.Partners + "," + id;
                l.resolved = false;
            }
            l.Recount();
        }
        void Resolve()
        {
            if (resolved) return; resolved = true;
            if (cache == null) cache = new GameObject[8]; for (int i = 0; i < cache.Length; i++) cache[i] = null;
            if (string.IsNullOrEmpty(Partners) || Object == null) return;
            var parts = Partners.Split(',');
            for (int i = 0; i < parts.Length && i < cache.Length; i++) cache[i] = QudEvolutionBenchmark.QebMx.Find(Object, parts[i]);
        }
        public void Recount()
        {
            if (Object == null) return; Resolve(); int n = 0;
            for (int i = 0; i < cache.Length; i++)
            {
                var p = cache[i]; if (p == null) continue;
                if (!ApexCombat.Alive(p) || p.CurrentZone != Object.CurrentZone || QebMechShift.Find(p, Source, Stat) == null) { cache[i] = null; continue; }
                n++;
            }
            Count = n;
            if (n == 0) { Duration = 0; return; }
            QebMechShift.Grant(Object, Object, Source, Label.Length > 0 ? Label : "{{C|bound}}", Stat, Math.Min(Cap, Per * n), Math.Max(1, Duration));
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Duration > 0) Recount();
            return base.HandleEvent(E);
        }
        public override void Remove(GameObject obj)
        {
            try
            {
                QebMechShift.RemoveSource(obj, Source);
                if (cache != null) for (int i = 0; i < cache.Length; i++) { var p = cache[i]; if (p != null && QudEvolutionBenchmark.QebWorld.Valid(p)) QebMechShift.RemoveSource(p, Source); }
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB link release failed: " + x.Message); }
            base.Remove(obj);
        }
    }

    // stasis.hold / stasis release (4.8): applied BEFORE the stasis field so its BeforeApplyDamageEvent handler runs
    // ahead of native Stasis (which vetoes the damage). Technique damage the caster aims at the held creature is stored
    // (transient: dropped on load) up to Cap and released once, through the ledger (family 4), when stasis ends;
    // an ally hold heals on release instead.
    [Serializable]
    public class QebStasisHold : QebTpsFx
    {
        public int Hostile, Cap = 200, MultPct = 100, Burst, HealLow, HealHigh, Stage, Rank = 1, PolicyId; public string Type = "Physical";
        public bool SawStasis, Released, Cancelled;
        [NonSerialized] int stored;
        public QebStasisHold() { DisplayName = "{{c|held}}"; Duration = 1; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return Hostile != 0 ? "Harm aimed at it is held until time resumes (" + stored + "/" + Cap + ")." : "Will be restored when time resumes."; }
        public static QebStasisHold Grant(GameObject h, QudEvolutionBenchmark.QebMechContext c, int hostile, int turns, int healLow, int healHigh)
        {
            var e = Find<QebStasisHold>(h, c.Tech.Id);
            if (e == null)
            {
                e = new QebStasisHold { Hostile = hostile, Stage = c.Stage, Rank = c.Rank, PolicyId = (int)c.Policy, Type = c.DamageType(null) };
                e.Bind(c.Actor, c.Tech.Id, false); e.Duration = Math.Max(1, turns) + 3;
                if (!h.ApplyEffect(e, c.Actor)) return null;
            }
            e.Duration = Math.Max(e.Duration, turns + 3);
            if (healHigh > 0) { e.HealLow = healLow; e.HealHigh = healHigh; }
            return e;
        }
        internal static int CapOf(QudEvolutionBenchmark.QebMechContext c, QudEvolutionBenchmark.QebMechAtom a) { return QudEvolutionBenchmark.QebMx.Clamp(QudEvolutionBenchmark.QebTps.Num(c, a, "ledger_cap_per_target", QudEvolutionBenchmark.QebTps.Num(c, a, "store", 200)), 1, 200); }
        internal static int MultOf(QudEvolutionBenchmark.QebMechContext c, QudEvolutionBenchmark.QebMechAtom a) { return QudEvolutionBenchmark.QebMx.Clamp(QudEvolutionBenchmark.QebTps.Pct(c, a, "ledger_release_multiplier", 100), 50, 150); }
        public void Configure(QudEvolutionBenchmark.QebMechContext c, QudEvolutionBenchmark.QebMechAtom a)
        {
            Cap = CapOf(c, a); MultPct = MultOf(c, a);
            int lo, hi; if (QudEvolutionBenchmark.QebTps.Range(c, a, "release_burst", out lo, out hi)) Burst = c.Roll(lo, hi);
        }
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == BeforeApplyDamageEvent.ID || ID == BeforeBeginTakeActionEvent.ID || ID == SingletonEvent<EndTurnEvent>.ID || base.WantEvent(ID, cascade);
        }
        public override bool HandleEvent(BeforeApplyDamageEvent E)
        {
            if (Hostile != 0 && !Released && Object != null && Object.IsInStasis() && E.Damage != null && E.Actor != null && E.Actor.ID == CasterID)
            { SawStasis = true; stored = Math.Min(Cap, stored + Math.Max(0, E.Damage.Amount)); }
            return base.HandleEvent(E);
        }
        void Check()
        {
            if (Released || Object == null) return;
            if (Object.IsInStasis()) { SawStasis = true; return; }
            if (SawStasis) { Release(); Object.RemoveEffect(this); }
        }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E) { Check(); return base.HandleEvent(E); }
        public override bool HandleEvent(EndTurnEvent E) { Check(); return base.HandleEvent(E); }
        void Release()
        {
            if (Released || Cancelled) return; Released = true;
            var caster = LiveCaster; if (caster == null || Object == null) return;
            if (Hostile != 0)
            {
                int amount = stored * MultPct / 100 + Burst; stored = 0;
                if (amount > 0) QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KHostile, caster, Object, Type, amount, 0, 0, 0, QudEvolutionBenchmark.QebWorld.MaxAmount, 0, (QudEvolutionBenchmark.QebPolicy)PolicyId, "time resumes", Stage, Rank);
            }
            else if (HealHigh > 0)
                QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KHeal, caster, Object, "heal", ApexCombat.Roll(HealLow, HealHigh), 0, 0, 0, 0, 0, QudEvolutionBenchmark.QebPolicy.Protective, "time resumes", Stage, Rank);
        }
        public override void Remove(GameObject obj) { if (SawStasis) Release(); base.Remove(obj); }
    }

    // deferred(forgive) (4.8): an ally's incoming packets are cut before HP and re-booked (minus pct forgiven) as one
    // ledger packet `Delay` turns later (at most 3 per turn, 4 pending per target). A packet resolving as family 4 is
    // never deferred again; on zone change or load the pending part is forgiven.
    [Serializable]
    public class QebDeferWard : QebTpsFx
    {
        public int Pct = 25, Delay = 2;
        [NonSerialized] long turn = long.MinValue; [NonSerialized] int used;
        public QebDeferWard() { DisplayName = "{{Y|deferred}}"; Duration = 1; }
        public static bool Grant(GameObject f, GameObject caster, string source, int pct, int delay, int turns)
        {
            var old = Find<QebDeferWard>(f, source);
            if (old != null) { old.Renew(caster, source); old.Pct = pct; old.Delay = delay; old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new QebDeferWard { Pct = pct, Delay = delay }; e.Bind(caster, source, false); e.Duration = Math.Max(1, turns);
            return f.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Harm is postponed " + Delay + " turns and " + Pct + "% of it is forgiven."; }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeTookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            var d = E.Damage;
            if (Duration > 0 && d != null && d.Amount > 0 && E.Actor != null && E.Actor != Object && !QudEvolutionBenchmark.QebWorld.InFamily(QudEvolutionBenchmark.QebWorld.FamDeath) && QudEvolutionBenchmark.QebWorld.Family != QudEvolutionBenchmark.QebWorld.FamDeath)
            {
                long now = XRLCore.CurrentTurn; if (turn != now) { turn = now; used = 0; }
                if (used < 3)
                {
                    int keep = d.Amount * (100 - Pct) / 100;
                    if (keep <= 0 || QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KForgive, E.Actor, Object, "Shear", keep, 0, Delay, 0, QudEvolutionBenchmark.QebWorld.MaxAmount, 0, QudEvolutionBenchmark.QebPolicy.Indiscriminate, "a postponed wound", 0, 1))
                    { d.Amount = 0; used++; }
                }
            }
            return base.HandleEvent(E);
        }
    }

    // deferred, stayed blow (M7e; time stilled.holy signature): carried by the marked hostile. Damage it deals to an
    // ally of the caster (not to the caster) is taken out of the blow and booked on the time ledger: `Keep` percent of
    // it lands `Delay` turns later, the rest is forgiven. At most three blows a turn; ledger payments are not stayed
    // again. AttackerDealingDamageEvent is sent to the attacker before the damage is applied (VERIFIED_LOCAL,
    // XRL.World/AttackerDealingDamageEvent.cs Check; called from XRL.World.Parts/Physics.cs).
    [Serializable]
    public class QebStayedBlow : QebTpsFx
    {
        public int Keep = 50, Delay = 1;
        [NonSerialized] long turn = long.MinValue; [NonSerialized] int used;
        public QebStayedBlow() { DisplayName = "{{Y|hand stayed}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, int keep, int delay, int turns)
        {
            var old = Find<QebStayedBlow>(h, source);
            if (old != null) { old.Renew(caster, source); old.Keep = keep; old.Delay = delay; old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new QebStayedBlow { Keep = keep, Delay = delay }; e.Bind(caster, source, false); e.Duration = Math.Max(1, turns);
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Its blows against the allies of the one who stayed it land " + Delay + (Delay == 1 ? " turn" : " turns") + " late and at " + Keep + "% strength."; }
        public override bool WantEvent(int ID, int cascade) { return ID == AttackerDealingDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(AttackerDealingDamageEvent E)
        {
            var d = E.Damage; var t = E.Object;
            if (Duration > 0 && d != null && d.Amount > 0 && E.Actor == Object && t != null && t != Object && !QudEvolutionBenchmark.QebWorld.InFamily(QudEvolutionBenchmark.QebWorld.FamDeath) && QudEvolutionBenchmark.QebWorld.Family != QudEvolutionBenchmark.QebWorld.FamDeath)
            {
                var caster = LiveCaster;
                if (caster != null && t != caster && QudEvolutionBenchmark.QebWorld.Ally(caster, t))
                {
                    long now = XRLCore.CurrentTurn; if (turn != now) { turn = now; used = 0; }
                    if (used < 3)
                    {
                        int keep = d.Amount * Keep / 100;
                        if (keep <= 0 || QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KForgive, Object, t, "Shear", keep, 0, Delay, 0, QudEvolutionBenchmark.QebWorld.MaxAmount, 0, QudEvolutionBenchmark.QebPolicy.Indiscriminate, "a stayed blow", 0, 1))
                        { d.Amount = 0; used++; }
                    }
                }
            }
            return base.HandleEvent(E);
        }
    }

    // consequence, library trigger mode (4.8): the bearer is punished once, through the ledger, the first time it
    // attacks ("attack"), voluntarily leaves its cell ("move") or starts a turn ("act") within the duration.
    [Serializable]
    public class QebConsequence : QebTpsFx
    {
        public string Trigger = "attack", Type = "Physical"; public int Low, High, Stage, Rank = 1, PolicyId; public bool Fired;
        public QebConsequence() { DisplayName = "{{r|bound to consequence}}"; Duration = 1; }
        public static bool Grant(GameObject h, QudEvolutionBenchmark.QebMechContext c, string trigger, int turns, int low, int high, string type)
        {
            var old = Find<QebConsequence>(h, c.Tech.Id);
            if (old != null) { old.Renew(c.Actor, c.Tech.Id); old.Duration = Math.Max(old.Duration, turns); return true; }
            string t = trigger.IndexOf("move", StringComparison.OrdinalIgnoreCase) >= 0 ? "move" : trigger.IndexOf("attack", StringComparison.OrdinalIgnoreCase) >= 0 ? "attack" : "act";
            var e = new QebConsequence { Trigger = t, Type = type, Low = Math.Max(1, low), High = Math.Max(Math.Max(1, low), high), Stage = c.Stage, Rank = c.Rank, PolicyId = (int)c.Policy };
            if (high <= 0) { e.Low = 4 + 2 * c.Stage; e.High = 8 + 3 * c.Stage; }
            e.Bind(c.Actor, c.Tech.Id, false); e.Duration = Math.Max(1, turns);
            return h.ApplyEffect(e, c.Actor);
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "If it " + (Trigger == "move" ? "moves" : Trigger == "attack" ? "attacks" : "acts") + ", the consequence lands (" + Low + "-" + High + ")."; }
        public override void Register(GameObject Object, IEventRegistrar Registrar)
        {
            if (Trigger == "attack") Registrar.Register("BeginAttack");
            if (Trigger == "move") Registrar.Register("LeaveCell");
            base.Register(Object, Registrar);
        }
        public override bool WantEvent(int ID, int cascade) { return (Trigger == "act" && ID == BeforeBeginTakeActionEvent.ID) || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E) { if (Trigger == "act") Punish(); return base.HandleEvent(E); }
        public override bool FireEvent(Event E)
        {
            if ((E.ID == "BeginAttack" && Trigger == "attack") || (E.ID == "LeaveCell" && Trigger == "move" && !E.HasFlag("Forced"))) Punish();
            return base.FireEvent(E);
        }
        void Punish()
        {
            if (Fired || Duration <= 0 || Object == null) return;
            var caster = LiveCaster; if (caster == null) return;
            Fired = true; Duration = 0;   // once: removed by the countdown on the bearer's next turn
            QudEvolutionBenchmark.QebTimeLedger.Add(QudEvolutionBenchmark.QebTimeLedger.KHostile, caster, Object, Type, ApexCombat.Roll(Low, High), 0, 0, 0, QudEvolutionBenchmark.QebWorld.MaxAmount, 0, (QudEvolutionBenchmark.QebPolicy)PolicyId, "the consequence", Stage, Rank);
        }
    }

    // snapshot (4.8; the design's time.innate.drip_count): the bearer's state at the start of each of its last turns
    // (HP, x/y, zone ID, the removable negative effects it carried). The ring is transient: cleared on zone change,
    // evolution (the Evolve hook removes the effect, the organ re-applies the passive row) and load (the design's
    // cleared_on list; the library's "survives a reload" is the documented deviation). Allocation-free after warm-up.
    [Serializable]
    public class QebDripRecord : QebTpsFx
    {
        public const int Ring = 6;
        public int Buffer = 3;
        [NonSerialized] int[] hp, xs, ys; [NonSerialized] string[] zones; [NonSerialized] List<Effect>[] negs;
        [NonSerialized] int head = -1, count, hurry; [NonSerialized] long lastTurn = long.MinValue;
        // v0.9.4 (time.innate.own_hours): time effects that harm the bearer lose n more turns at each of its turns. Not saved: the organ applies its passive rows again after a load.
        public static bool OwnHours(GameObject o, string source, int n)
        {
            var e = n <= 0 ? null : Find<QebDripRecord>(o, null) ?? Ensure(o, source, 3, true, 0); if (e == null) return false;
            e.hurry = n; return true;
        }
        public QebDripRecord() { DisplayName = "{{c|counting drops}}"; Duration = 1; }
        public static QebDripRecord Ensure(GameObject o, string source, int buffer, bool passive, int turns)
        {
            var e = Find<QebDripRecord>(o, null);
            if (e != null) { e.Buffer = Math.Max(1, Math.Min(Ring - 1, buffer)); if (!passive && !e.Passive) e.Duration = Math.Max(e.Duration, turns); return e; }
            e = new QebDripRecord { Buffer = Math.Max(1, Math.Min(Ring - 1, buffer)) };
            e.Bind(o, source, passive); if (!passive) e.Duration = Math.Max(1, turns);
            return o.ApplyEffect(e, o) ? e : null;
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Remembers the last " + Buffer + " drops (" + count + " counted)."; }
        void Init()
        {
            if (hp != null) return;
            hp = new int[Ring]; xs = new int[Ring]; ys = new int[Ring]; zones = new string[Ring]; negs = new List<Effect>[Ring];
            for (int i = 0; i < Ring; i++) negs[i] = new List<Effect>(4);
            head = -1; count = 0;
        }
        public void ClearRing() { Init(); head = -1; count = 0; for (int i = 0; i < Ring; i++) { negs[i].Clear(); zones[i] = null; } }
        public void Record(bool force)
        {
            var o = Object; if (o == null || o.CurrentCell == null) return;
            Init(); long now = XRLCore.CurrentTurn; if (!force && now == lastTurn) return; lastTurn = now;
            var z = o.CurrentZone; string zid = z == null ? null : z.ZoneID;
            if (count > 0 && zones[head] != zid) ClearRing();
            head = (head + 1) % Ring; if (count < Ring) count++;
            var st = o.GetStat("Hitpoints"); hp[head] = st == null ? 0 : st.Value;
            xs[head] = o.CurrentCell.X; ys[head] = o.CurrentCell.Y; zones[head] = zid;
            var l = negs[head]; l.Clear(); var fx = o.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var e = fx[i]; int t = QebMx.Bits(e); if ((t & TYPE_NEGATIVE) != 0 && (t & TYPE_REMOVABLE) != 0) l.Add(e); }
        }
        // The entry `back` turns old (0 = start of this turn), or the oldest kept within Buffer.
        public bool Get(int back, out int slot)
        {
            slot = -1; if (hp == null || count == 0) return false;
            int k = Math.Max(0, Math.Min(Math.Min(back, Buffer), count - 1));
            slot = ((head - k) % Ring + Ring) % Ring; return true;
        }
        public int HpOf(int slot) { return hp[slot]; }
        public int XOf(int slot) { return xs[slot]; }
        public int YOf(int slot) { return ys[slot]; }
        public string ZoneOf(int slot) { return zones[slot]; }
        public int RemoveNewNegatives(int slot)
        {
            var o = Object; if (o == null) return 0; var had = negs[slot]; var fx = o.Effects; int n = 0;
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                if (i >= fx.Count) continue; var e = fx[i]; int t = QebMx.Bits(e);
                if ((t & TYPE_NEGATIVE) == 0 || (t & TYPE_REMOVABLE) == 0 || (t & TYPE_VOLUNTARY) != 0 || !QebMx.Loose(e, t) || had.Contains(e)) continue;
                o.RemoveEffect(e); n++;
            }
            return n;
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E) { Record(false); if (hurry > 0) QebEffectsModule.Shift(Object, -hurry, 1, false, true, true); return base.HandleEvent(E); }
    }
}
