using System;
using System.Collections.Generic;
using ConsoleLib.Console;
using XRL;
using XRL.Core;
using XRL.World;

// v0.5.6 "Always award XP" (Options > Caves of Cultivation, section Progression > OptionQebAlwaysAwardXP, default No).
// Original implementation, no Harmony, no saved state. MIT licence like the rest of the mod.
//
// Native path (VERIFIED_LOCAL, game build 2.0.211.58 decompile, <private build cache>):
//   * GameObject.AwardXPTo(Subject, ...) -> Subject.AwardXP(XPValue, Tier = victim Level / 5, Minimum 0,
//     Maximum int.MaxValue, ...) only when the victim has no NoXP tag/property and *XPValue > 0; XPValue is
//     removed afterwards (GameObject.decompiled.cs 13761-13780). Every other AwardXP caller defaults to Tier -1.
//   * AwardXPEvent.Send -> Experience.HandleEvent(AwardXPEvent) (XRL.World.Parts.Experience):
//       NoXPGain -> nothing; AwardingXPEvent.Check(E, E.Actor) -> num = Amount;
//       if (TierScaling && Tier >= 0) { d = (HasStat("Level") ? Level / 5 : 1) - Tier;
//                                        d > 2 -> 0; d > 1 -> num / 10; d > 0 -> num / 2 }
//       num = max(num, Minimum); num = min(num, Maximum); if XPMul != 1 -> (int)(num * XPMul); if num > 0 grant.
//       Then the ORIGINAL Amount is passed up to the party leader (PassedUpFrom) or, for the player, down to every
//       player-led creature with a Brain within 10 cells (Zone.FastSquareSearch(x, y, 10, "Brain")).
//   * AwardingXPEvent.Check(IXPEvent Parent, IEventSource Source): only if Source.WantEvent(AwardingXPEvent.ID);
//     copies the parent fields in (IXPEvent.ApplyTo), sends to The.Game then to Source, and copies every field
//     (Minimum included) back to the AwardXPEvent before the scaling above.
//   * GameObject.WantEvent(int, int) returns true when RegisteredEvents contains the ID, so a transient
//     GameObject.RegisterEvent(IEventHandler, AwardingXPEvent.ID) (Serialize defaults to false: never written to a
//     save) is enough for the actor to receive the event. XRL.IEventHandler.HandleEvent(AwardingXPEvent) is a
//     default interface method; GameObject.HasRegisteredEventFrom(int, IEventHandler), UnregisterEvent(handler, id).
//   * XRLCore.RegisterOnBeginPlayerTurnCallback / RemoveOnBeginPlayerTurnCallback (Action<XRLCore>) and
//     XRLCore.RegisterAfterRenderCallback (Action<XRLCore, ScreenBuffer>, game thread, no remove API).
//
// Rule: for an award with TierScaling && Tier >= 0 && Amount > 0 (kill XP and the kill XP passed along from it)
// the handler raises IXPEvent.Minimum to max(Minimum, 1). The native clamp then turns a scaled 0 into 1 and leaves
// every positive scaled amount unchanged; nothing is added twice (the minimum is a floor, not a bonus). Tier -1
// sources, NoXP victims and XPValue <= 0 never reach the rule; level thresholds, skill points and evolution are
// untouched (they react to the XP stat as usual). XPMul (a game option) still applies after the clamp.
namespace QudEvolutionBenchmark
{
    // Keeps transient (never saved) event handlers registered on whatever body the player currently controls.
    // Game thread only (begin-player-turn callback and after-render callback). Shared by QebXpPolicy and QebLookInfo.
    [HasModSensitiveStaticCache]
    [HasGameBasedStaticCache]
    internal static class QebPlayerHook
    {
        sealed class Slot
        {
            public IEventHandler Handler;
            public int EventId;
            public Func<bool> Wanted;
            public GameObject On;
        }

        static readonly List<Slot> slots = new List<Slot>(4);
        static readonly Action<XRLCore> beginTurn = BeginTurn;
        static readonly Action<XRLCore, ScreenBuffer> afterRender = AfterRender;
        static readonly List<Action> turnListeners = new List<Action>(2);
        static bool renderHooked;          // XRLCore has no API to remove an after-render callback: hooked once
        static int stamp = -1;
        static bool faulted;

        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                // Remove first so a configuration hot-load (which runs this again) never adds a second copy.
                XRLCore.RemoveOnBeginPlayerTurnCallback(beginTurn);
                XRLCore.RegisterOnBeginPlayerTurnCallback(beginTurn);
                if (!renderHooked) { XRLCore.RegisterAfterRenderCallback(afterRender); renderHooked = true; }
                stamp = -1; faulted = false;
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB info hooks: start-up failed: " + x.Message); }
        }

        // New game or load: the old body belongs to the previous game; forget it (its registration was transient).
        [GameBasedCacheInit]
        public static void GameReset()
        {
            lock (slots) { for (int i = 0; i < slots.Count; i++) slots[i].On = null; }
            stamp = -1;
        }

        internal static void Add(IEventHandler handler, int eventId, Func<bool> wanted)
        {
            lock (slots)
            {
                for (int i = 0; i < slots.Count; i++) if (ReferenceEquals(slots[i].Handler, handler) && slots[i].EventId == eventId) return;
                slots.Add(new Slot { Handler = handler, EventId = eventId, Wanted = wanted });
            }
        }

        internal static void OnTurn(Action a) { lock (turnListeners) { if (!turnListeners.Contains(a)) turnListeners.Add(a); } }

        static void BeginTurn(XRLCore core)
        {
            if (faulted) return;
            Sync();
            Action[] copy;
            lock (turnListeners) copy = turnListeners.ToArray();
            for (int i = 0; i < copy.Length; i++) { try { copy[i](); } catch (Exception x) { Fault(x); } }
        }

        // Catches an option switched on in the Options screen (no turn passes there) within 250 ms.
        static void AfterRender(XRLCore core, ScreenBuffer buffer)
        {
            if (faulted) return;
            int now = Environment.TickCount;
            if (stamp != -1 && unchecked(now - stamp) < 250) return;
            stamp = now;
            Sync();
        }

        static void Sync()
        {
            try
            {
                GameObject player = The.Player;
                lock (slots)
                {
                    for (int i = 0; i < slots.Count; i++)
                    {
                        Slot s = slots[i];
                        bool want = player != null && s.Wanted();
                        if (s.On != null && (!ReferenceEquals(s.On, player) || !want))
                        {
                            s.On.UnregisterEvent(s.Handler, s.EventId);   // body swap or option off
                            s.On = null;
                        }
                        if (!want) continue;
                        if (!player.HasRegisteredEventFrom(s.EventId, s.Handler)) player.RegisterEvent(s.Handler, s.EventId);
                        s.On = player;
                    }
                }
            }
            catch (Exception x) { Fault(x); }
        }

        static void Fault(Exception x)
        {
            if (faulted) return;
            faulted = true;
            MetricsManager.LogWarning("QEB info hooks: disabled for this session after an error: " + x);
        }
    }

    [HasModSensitiveStaticCache]
    [HasGameBasedStaticCache]
    public static class QebXpPolicy
    {
        sealed class Handler : IEventHandler
        {
            public bool HandleEvent(AwardingXPEvent E) { QebXpPolicy.OnAwarding(E); return true; }
        }

        const int CompanionCap = 64, PassDownRadius = 10, ZoneRadius = 80, RescanTurns = 10;
        static readonly Handler handler = new Handler();
        static readonly List<GameObject> companions = new List<GameObject>(16);
        static string scannedZone;
        static int turns;
        static bool faulted, compatLogged, startLogged;

        // Diagnostics (read by the test controller; never saved).
        public static int Raised, Seen;
        public static string LastDecision = "none";

        [ModSensitiveCacheInit]
        public static void Init()
        {
            Raised = 0; Seen = 0; LastDecision = "none"; faulted = false;
            QebPlayerHook.Add(handler, AwardingXPEvent.ID, Wanted);
            QebPlayerHook.OnTurn(Turn);
            if (!startLogged) { startLogged = true; MetricsManager.LogInfo("QEB xp: Always award XP hook ready (option " + QebPresentationOptions.AlwaysAwardXP + ")."); }
        }

        [GameBasedCacheInit]
        public static void GameReset()
        {
            lock (companions) companions.Clear();
            scannedZone = null; turns = 0;
        }

        static bool Wanted() { return !faulted && QebPresentationOptions.AlwaysAwardXPOn; }

        // Pure replica of Experience.HandleEvent(AwardXPEvent) scaling (XPMul 1, Maximum int.MaxValue, Minimum 0)
        // plus this rule. receiverLevel is the receiver's Level stat. Returns the XP that would be granted.
        public static int Predict(int amount, int receiverLevel, int tier, bool on)
        {
            int num = amount, minimum = 0;
            if (tier >= 0)
            {
                int d = receiverLevel / 5 - tier;
                if (d > 2) num = 0;
                else if (d > 1) num /= 10;
                else if (d > 0) num /= 2;
                if (on && amount > 0 && minimum < 1) minimum = 1;
            }
            if (num < minimum) num = minimum;
            return num > 0 ? num : 0;
        }

        static void OnAwarding(AwardingXPEvent E)
        {
            if (faulted || E == null) return;
            try
            {
                if (!QebPresentationOptions.AlwaysAwardXPOn) return;
                GameObject actor = E.Actor;
                if (!E.TierScaling || E.Tier < 0 || E.Amount <= 0) return;
                // The player's award is checked before Experience passes the same kill XP down to the player-led
                // creatures within 10 cells: they get the handler now, so the rule applies to each of them too.
                if (actor != null && actor.IsPlayer() && E.PassedUpFrom == null) RegisterNear(actor, PassDownRadius);
                Seen++;
                int before = E.Minimum;
                if (E.Minimum < 1) { E.Minimum = 1; Raised++; }
                if (!compatLogged && QebCompat.AlwaysAwardXPActive)
                {
                    compatLogged = true;
                    MetricsManager.LogInfo("QEB xp: Always Award XP (Workshop 1526211226) is also loaded; both rules give at least 1 XP, so kill XP is never doubled.");
                }
                int level = actor != null && actor.HasStat("Level") ? actor.Stat("Level") : 5;
                LastDecision = (actor == null ? "?" : actor.Blueprint) + (actor != null && actor.IsPlayer() ? " (player)" : "") + ": amount " + E.Amount + ", tier " + E.Tier +
                    ", receiver tier " + (level / 5) + ", minimum " + before + "->" + E.Minimum + ", native " + Predict(E.Amount, level, E.Tier, false) + " -> " + Predict(E.Amount, level, E.Tier, true);
            }
            catch (Exception x)
            {
                faulted = true;
                MetricsManager.LogWarning("QEB xp: disabled for this session after an error: " + x);
            }
        }

        // Begin of a player turn: on a zone change and every few turns, the companions in the active zone get the
        // handler too, so their own kills (and the XP passed up from them) follow the same rule. Bounded.
        static void Turn()
        {
            if (faulted) return;
            if (!QebPresentationOptions.AlwaysAwardXPOn) { if (companions.Count > 0) ReleaseCompanions(); return; }
            GameObject player = The.Player;
            Zone zone = The.ActiveZone;
            if (player == null || zone == null) return;
            turns++;
            if (zone.ZoneID == scannedZone && turns % RescanTurns != 0) return;
            scannedZone = zone.ZoneID;
            RegisterNear(player, ZoneRadius);
        }

        static void RegisterNear(GameObject player, int radius)
        {
            Cell cell = player.GetCurrentCell();
            if (cell == null || cell.ParentZone == null) return;
            List<GameObject> near = cell.ParentZone.FastSquareSearch(cell.X, cell.Y, radius, "Brain");
            lock (companions)
            {
                for (int i = companions.Count - 1; i >= 0; i--)
                {
                    GameObject c = companions[i];
                    if (c == null || !GameObject.Validate(c) || !c.IsPlayerLed()) { if (c != null) c.UnregisterEvent(handler, AwardingXPEvent.ID); companions.RemoveAt(i); }
                }
                for (int i = 0; i < near.Count && companions.Count < CompanionCap; i++)
                {
                    GameObject o = near[i];
                    if (o == null || ReferenceEquals(o, player) || !o.IsPlayerLed()) continue;
                    if (o.HasRegisteredEventFrom(AwardingXPEvent.ID, handler)) continue;
                    o.RegisterEvent(handler, AwardingXPEvent.ID);       // transient: Serialize defaults to false
                    companions.Add(o);
                }
            }
        }

        static void ReleaseCompanions()
        {
            lock (companions)
            {
                for (int i = 0; i < companions.Count; i++) { GameObject c = companions[i]; if (c != null) c.UnregisterEvent(handler, AwardingXPEvent.ID); }
                companions.Clear();
            }
            scannedZone = null;
        }
    }
}
