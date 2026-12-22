using System;
using System.Diagnostics;
using ConsoleLib.Console;
using XRL;
using XRL.Core;
using XRL.World;

// REM-019: faults stay with the feature that caused them.
// Native facts (2.0.213.26 decompile): XRLCore calls its after-render callbacks without a catch, and empties the list
// ([ModSensitiveStaticCache(true)]) in ModManager.ResetModSensitiveStaticCaches, which also runs in HotloadConfiguration.
namespace QudEvolutionBenchmark
{
    /// <summary>The log of faults that may come back every turn: the first three of each kind at each place.</summary>
    internal static class QebFault
    {
        static readonly System.Collections.Generic.Dictionary<string, int> seen = new System.Collections.Generic.Dictionary<string, int>();
        public static void Log(string place, Exception x)
        {
            int n; string key = place + ": " + x.GetType().Name; lock (seen) { seen.TryGetValue(key, out n); seen[key] = ++n; }
            if (n <= 3) MetricsManager.LogWarning("QEB " + place + (n == 3 ? " (later errors here are not logged): " : ": ") + x);
        }
        public static void Reset() { lock (seen) seen.Clear(); }
    }

    /// <summary>The one rule for a feature that throws: the third fault switches it off, and the player is told so in the next turn. The count starts again after 200 good
    /// calls in a row of the path that broke, when a game is started or loaded, and at a mod reset. A path is a way into the feature: event, turn, frame, start-up of a hook, window.</summary>
    internal sealed class QebLatch
    {
        public const int Event = 0, Turn = 1, Frame = 2, Hook = 3, Window = 4;
        const int Limit = 3, Calm = 200;
        static readonly System.Collections.Generic.List<QebLatch> all = new System.Collections.Generic.List<QebLatch>(); static readonly System.Collections.Generic.List<string> news = new System.Collections.Generic.List<string>();
        readonly string feature; volatile int faults; int calm, broken;
        /// <summary>feature: plain words for the player, as in "has switched off the quest helper".</summary>
        public QebLatch(string feature) { this.feature = feature; lock (all) all.Add(this); }
        public bool Off { get { return faults >= Limit; } }
        public void Good(int path) { if (faults == 0 || path != broken) return; lock (all) if (!Off && ++calm >= Calm) faults = 0; }
        public void Hit(Exception x, int path)
        {
            lock (all) { if (Off) return; faults++; calm = 0; broken = path; if (Off) news.Add(feature); }
            QebFault.Log(feature, x); if (Off) MetricsManager.LogWarning("QEB " + feature + ": switched off after " + Limit + " errors, until a game is loaded: " + x.Message);
        }
        public static void ResetAll() { lock (all) { foreach (var l in all) { l.faults = 0; l.calm = 0; } news.Clear(); } QebFault.Reset(); }
        /// <summary>Game thread, at the start of a player turn: a fault can also happen in the window thread or in the middle of a render.</summary>
        public static void Tell(XRLCore core)
        {
            if (news.Count == 0) return; string[] told; lock (all) { told = news.ToArray(); news.Clear(); }
            foreach (var f in told) try { XRL.Messages.MessageQueue.AddPlayerMessage("Caves of Cultivation has switched off " + f + " after repeated errors. Loading a game switches it on again."); } catch (Exception x) { QebFault.Log("message", x); }
        }
    }

    /// <summary>The native hooks of the mod: after a render, and at the end of a player turn. Render listeners run in the order in which they were added, in two groups.
    /// The first group stands where this mod registers when mods load. The overlays that are added at their first use come after the passes of mods loaded later
    /// (QxvAnimate and QxvGear register in their own start-up): they have always drawn on top of those, so they have a native hook of their own.</summary>
    [HasModSensitiveStaticCache]
    [HasGameBasedStaticCache]
    internal static class QebFrame
    {
        internal sealed class Listener { public string Name; public Action<XRLCore, ScreenBuffer> Draw; public QebLatch Latch; public long Ticks, MaxTicks, Calls; }
        static volatile Listener[] first = new Listener[0], late = new Listener[0];   // replaced, never changed: the game thread reads them without a lock
        static readonly object gate = new object(); static bool lateHooked;
        public static bool Measure;   // diagnostics only

        [ModSensitiveCacheInit]
        public static void Init()
        {
            QebLatch.ResetAll(); XRLCore.RegisterOnBeginPlayerTurnCallback(QebLatch.Tell);
            lateHooked = false; XRLCore.RegisterAfterRenderCallback(Draw);   // the native lists were emptied just before this call
            XRLCore.RegisterOnEndPlayerTurnCallback(QebEvoAnim.EndTurn, true);
            // work put off to the end of the player turn; what one queue defers to QebWorld waits one turn, as when QebWorld was hooked first
            XRLCore.RegisterOnEndPlayerTurnCallback(QebWorld.OnEndPlayerTurn); XRLCore.RegisterOnEndPlayerTurnCallback(QebTimeLedger.OnEndPlayerTurn);
            XRLCore.RegisterOnEndPlayerTurnCallback(XRL.World.Effects.QebEchoWatch.Drain); XRLCore.RegisterOnEndPlayerTurnCallback(XRL.World.Effects.QebAffliction.DrainHatches);
        }

        [GameBasedCacheInit]
        public static void GameReset() { QebLatch.ResetAll(); }

        public static void Add(string name, Action<XRLCore, ScreenBuffer> draw, bool onTop, QebLatch latch)
        {
            lock (gate)
            {
                var all = onTop ? late : first; foreach (var l in all) if (l.Name == name) return;
                var next = new Listener[all.Length + 1]; all.CopyTo(next, 0); next[all.Length] = new Listener { Name = name, Draw = draw, Latch = latch };
                if (onTop) { late = next; HookLate(); } else first = next;
            }
        }
        static void HookLate() { if (lateHooked) return; lateHooked = true; XRLCore.RegisterAfterRenderCallback(DrawLate); }

        // After a mod reset every mod has registered again by the first frame; the native loops go on to a callback added here in the next frame at the latest.
        static void Draw(XRLCore core, ScreenBuffer buffer) { if (!lateHooked && late.Length > 0) lock (gate) HookLate(); Run(first, core, buffer); }
        static void DrawLate(XRLCore core, ScreenBuffer buffer) { Run(late, core, buffer); }
        static void Run(Listener[] all, XRLCore core, ScreenBuffer buffer)
        {
            for (int i = 0; i < all.Length; i++)
            {
                var l = all[i]; if (l.Latch.Off) continue;
                long t = Measure ? Stopwatch.GetTimestamp() : 0;
                try { l.Draw(core, buffer); l.Latch.Good(QebLatch.Frame); } catch (Exception x) { l.Latch.Hit(x, QebLatch.Frame); }
                if (t != 0) { t = Stopwatch.GetTimestamp() - t; l.Calls++; l.Ticks += t; if (t > l.MaxTicks) l.MaxTicks = t; }
            }
        }

        public static string Report()
        {
            var s = new System.Text.StringBuilder();
            foreach (var all in new[] { first, late }) foreach (var l in all) s.Append(l.Name).Append(' ').Append(l.Calls).Append(' ').Append(l.Calls == 0 ? 0 : l.Ticks * 1000000 / Stopwatch.Frequency / l.Calls).Append(' ').Append(l.MaxTicks * 1000000 / Stopwatch.Frequency).Append(l.Latch.Off ? " off" : "").Append('|');
            return s.ToString();   // name, calls, mean and maximum in microseconds
        }
    }

    /// <summary>What one technique costs. A refusal or a fault before the first effect on the world is free; after it the cast costs its cooldown and its turn,
    /// each at most once, whatever a listener of the game throws. Without that a creature could repeat a broken technique for nothing in the same turn.</summary>
    internal struct QebCast
    {
        static int effects; int mark; bool open, paid;
        /// <summary>Called where a technique starts to change the world.</summary>
        public static void Effect() { unchecked { effects++; } }
        /// <summary>The aim is known: effects from here on belong to this cast.</summary>
        public void Open() { mark = effects; open = true; }
        public void Pay(XRL.World.Parts.Mutation.BaseMutation organ, GameObject actor, Guid id, int cooldown, int energy)
        {
            if (paid) return; paid = true;
            try { organ.CooldownMyActivatedAbility(id, cooldown, actor); }
            catch (Exception x)   // BeforeCooldownActivatedAbility is sent before the native value is set
            {
                MetricsManager.LogWarning("QEB cooldown of a technique: " + x);
                var e = actor.GetActivatedAbility(id); if (e != null && e.Cooldown <= 0) e.Cooldown = cooldown * 10;
            }
            var stat = actor.Energy; int before = stat == null ? 0 : stat.BaseValue;
            try { actor.UseEnergy(energy, "Physical Mutation"); }
            catch (Exception x)   // the native code subtracts between GetEnergyCostEvent and UseEnergyEvent
            {
                MetricsManager.LogWarning("QEB energy of a technique: " + x);
                if (stat != null && stat.BaseValue == before) stat.BaseValue -= energy;
            }
        }
        /// <summary>For the catch of a cast: true when it counts as used.</summary>
        public bool Broke(XRL.World.Parts.Mutation.BaseMutation organ, GameObject actor, Guid id, int cooldown, int energy, string name)
        {
            if (paid) return true; if (!open || effects == mark) return false;
            Pay(organ, actor, id, cooldown, energy); ApexCombat.Note(actor, name + ": the working breaks off."); return true;
        }
    }
}
