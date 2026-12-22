using System;
using System.Collections.Generic;
using XRL.World;
using XRL.World.AI;

// REM-017. What the two NPC casting controllers have in common: QebNpcCombat (wild monsters, techniques of the forms) and QebCvNpc (human cultivators, martial techniques).
// What each of them wants to do, and what a cast costs, stays with the controller.
namespace QudEvolutionBenchmark
{
    /// <summary>What a casting creature remembers between turns: when it may cast again, and which techniques were refused a moment ago. Never saved.</summary>
    internal class QebNpcMind
    {
        public long NextTurn; public readonly Dictionary<string, long> Backoff = new Dictionary<string, long>();
        /// <summary>Turns until this technique is tried again; 0 = now.</summary>
        public long Wait(string id, long now) { long until; return Backoff.TryGetValue(id, out until) && now < until ? until - now : 0; }
        public void Refused(string id, long now) { Backoff[id] = now + 3; }
    }

    /// <summary>The best and the second best technique of one decision; the first of equals wins.</summary>
    internal sealed class QebNpcChoice
    {
        public string BestId, SecondId; public int Best, Second; public Cell BestAim, SecondAim;
        public void Take(string id, int score, Cell aim)
        {
            if (score > Best) { Second = Best; SecondId = BestId; SecondAim = BestAim; Best = score; BestId = id; BestAim = aim; }
            else if (score > Second) { Second = score; SecondId = id; SecondAim = aim; }
        }
        public void Offer(IAICommandListEvent E, string prefix, GameObject target, ref int proposed)
        {
            if (BestId != null) { E.Add(prefix + BestId, Math.Max(1, Math.Min(5, Best / 20)), null, false, false, target, BestAim); proposed++; }
            if (SecondId != null) { E.Add(prefix + SecondId, Math.Max(1, Math.Min(3, Second / 30)), null, false, false, target, SecondAim); proposed++; }
        }
    }

    internal static class QebNpcTarget
    {
        /// <summary>null = a valid combat target for this actor; otherwise the first reason it is not. An ally is never hostile (QebWorld.Ally).</summary>
        public static string Why(GameObject actor, GameObject t)
        {
            if (t == null) return "no-target"; if (t == actor) return "self"; if (!ApexCombat.Alive(t)) return "target-dead";
            if (!QebWorld.Hostile(actor, t)) return "not-hostile";
            var a = actor.CurrentCell; var c = t.CurrentCell; if (a == null || c == null) return "no-cell"; if (a.ParentZone != c.ParentZone) return "other-zone";
            return actor.HasLOSTo(t) ? null : "no-line-of-sight";
        }
        public static bool Valid(GameObject actor, GameObject t) { return Why(actor, t) == null; }
        /// <summary>The name of the actor at the start of a sentence.</summary>
        public static string Who(GameObject actor) { string who = actor.t(); return who.Length > 0 ? char.ToUpperInvariant(who[0]) + who.Substring(1) : who; }
    }
}
