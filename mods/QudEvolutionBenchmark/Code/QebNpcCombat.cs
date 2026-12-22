using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.AI.GoalHandlers;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;

// v0.6.3 Cultivation Combat AI. Original code, MIT like the rest of the mod, no Harmony.
//
// Wild cultivation NPCs (QebWildForm) fight with the SAME organ code the player uses (law organs, Apex organs, classic starter
// organs); nothing player-only is attached (no QebEvolutionPart, no training, no passive toggle). The seam is explicit:
//  * Hook: the supported native AI list events (AIGetOffensiveAbilityListEvent / AIGetDefensiveAbilityListEvent, consumed by
//    Kill.TrySpecial -> AICommandList.HandleCommandList -> CommandEvent.Send). VERIFIED_LOCAL, game 2.0.213.22.
//  * Offer: bounded scoring over the form's profile (NpcCombat.xml). It adds ONE proxy command per useful ability with the
//    native target and the chosen aim cell as TargetOverride/TargetCellOverride.
//  * Execute: the proxy command re-validates actor/target/aim and calls the organ's own entry (IQebNpcOrgan.NpcCast) with an
//    EXPLICIT aim cell (no UI picker). The organ spends its own energy once and sets its own cooldown; this class only scales
//    the cooldown by the stage floor. A refused cast spends nothing and the native brain falls back to its normal action.
//  * Cleanup: Release on death, option off, domination; the organs already end fields/windups on zone change.
// State is never serialized by this class: the organs and their native ability cooldowns are saved by the game; the only
// persisted marker is the int property QebNpcAtt on the creature.
namespace QudEvolutionBenchmark
{
    // What an organ must offer to be driven by an NPC. Implemented by QebLawOrgan, QebCultivationOrgan and QebMutation.
    // Roles of a slot: 0 signature, 1 support, 2 Domain, 3 ultimate (law/Apex organs); classic starters use slot 0.
    public interface IQebNpcOrgan
    {
        bool NpcUsable(int slot);                                     // unlocked at the creature's stage, handle present, off cooldown
        bool NpcBusy { get; }                                         // a Domain or ultimate of this organ is active
        int NpcReach(int slot);                                       // cast reach (signature/ultimate) or Domain radius
        ApexShape NpcShape(int slot, Cell target, out string refusal);// pure preview of the struck area; null shape = no area
        bool NpcCast(int slot, Cell aim, int cooldownPct);            // one committed cast through the organ's own code
        void NpcRelease(string reason);                               // cancel Field/Windup (idempotent)
    }

#if !VERSION_1_0
    public sealed class QebNpcStageRow { public int N, Max, CooldownMult, Gap; public bool Domain, Ultimate; }
    public sealed class QebNpcArchetype { public string Id, Style, Range, Tempo; public string[] Prefer; }
    public sealed class QebNpcForm { public string Id, Lineage, Branch, Alignment, Archetype, Path, Ancestry; public int Stage; public string[] Organs, Abilities; }

    // NPC cooldown floor: the organ sets its own cooldown; for wild creatures it is stretched by the stage percent.
    public static class QebNpcCooldown
    {
        public static void Scale(BaseMutation organ, Guid id, GameObject actor, int pct)
        {
            try
            {
                var e = actor.GetActivatedAbility(id); if (e == null) return;
                int cd = e.CooldownRounds, scaled = (cd * pct + 99) / 100;
                if (scaled > cd) organ.CooldownMyActivatedAbility(id, scaled, actor);
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebNpcCooldown.Scale (ignored): " + ex); }   // v0.6.3.1: runs after the commit; never reports failure
        }
    }

    public static class QebNpcData
    {
        static bool loaded;
        static QebNpcStageRow[] stages;
        static Dictionary<string, QebNpcArchetype> archetypes;
        static Dictionary<string, QebNpcForm> forms;
        public static int FormCount { get { Load(); return forms.Count; } }

        static string[] Split(string s) { return string.IsNullOrEmpty(s) ? new string[0] : s.Split(','); }

        public static void Load()
        {
            if (loaded) return;
            var files = DataManager.GetXMLFilesWithRoot("qebNpcCombat");
            if (files.Count != 1) throw new InvalidOperationException("Exactly one qebNpcCombat file required, found " + files.Count);
            var doc = new XmlDocument(); doc.Load(files[0].Path);
            if (doc.DocumentElement.GetAttribute("SchemaVersion") != "1") throw new InvalidOperationException("Unknown qebNpcCombat schema.");
            var st = new QebNpcStageRow[6]; var ar = new Dictionary<string, QebNpcArchetype>(); var fm = new Dictionary<string, QebNpcForm>();
            foreach (XmlNode n in doc.DocumentElement.ChildNodes)
            {
                var e = n as XmlElement; if (e == null) continue;
                if (e.Name == "stage")
                {
                    int k = int.Parse(e.GetAttribute("N"), CultureInfo.InvariantCulture);
                    st[k] = new QebNpcStageRow { N = k, Max = int.Parse(e.GetAttribute("Max"), CultureInfo.InvariantCulture), Domain = e.GetAttribute("Domain") == "1", Ultimate = e.GetAttribute("Ultimate") == "1",
                        CooldownMult = int.Parse(e.GetAttribute("CooldownMult"), CultureInfo.InvariantCulture), Gap = int.Parse(e.GetAttribute("Gap"), CultureInfo.InvariantCulture) };
                }
                else if (e.Name == "archetype") ar[e.GetAttribute("Id")] = new QebNpcArchetype { Id = e.GetAttribute("Id"), Style = e.GetAttribute("Style"), Range = e.GetAttribute("Range"), Tempo = e.GetAttribute("Tempo"), Prefer = Split(e.GetAttribute("Prefer")) };
                else if (e.Name == "form")
                    fm[e.GetAttribute("Id")] = new QebNpcForm { Id = e.GetAttribute("Id"), Lineage = e.GetAttribute("Lineage"), Branch = e.GetAttribute("Branch"), Alignment = e.GetAttribute("Alignment"), Archetype = e.GetAttribute("Archetype"),
                        Path = e.GetAttribute("Path"), Ancestry = e.GetAttribute("Ancestry"), Stage = int.Parse(e.GetAttribute("Stage"), CultureInfo.InvariantCulture), Organs = Split(e.GetAttribute("Organs")), Abilities = Split(e.GetAttribute("Abilities")) };
            }
            for (int i = 0; i < 6; i++) if (st[i] == null) throw new InvalidOperationException("qebNpcCombat: missing stage row " + i);
            if (ar.Count == 0 || fm.Count == 0) throw new InvalidOperationException("Incomplete qebNpcCombat data.");
            stages = st; archetypes = ar; forms = fm; loaded = true;
        }
        public static QebNpcForm Form(string id) { Load(); QebNpcForm f; return id != null && forms.TryGetValue(id, out f) ? f : null; }
        public static QebNpcStageRow Stage(int n) { Load(); return stages[Math.Max(0, Math.Min(5, n))]; }
        public static QebNpcArchetype Archetype(string id) { Load(); QebNpcArchetype a; return id != null && archetypes.TryGetValue(id, out a) ? a : null; }
    }


    [HasOptionFlagUpdate]
    public static class QebNpcCombat
    {
        public const string OptionId = "OptionQebCultivationCombatAI";
        public const string AttachKey = "QebNpcAtt";
        public const string CmdPrefix = "QebNpcCast.";

        // Diagnostics read by the TEST-ONLY controller (reflection); never saved.
        public static int Attached, Offers, Proposed, Casts, Refusals, Gated;
        public static string LastCast = "", LastRefusal = "";
        public static readonly int[] CastsByRole = new int[5];   // s p d u basic

        sealed class Ref { public string Id, Type, Name; public int Slot; public char Role; public BaseMutation Organ; public IQebNpcOrgan Npc; }
        sealed class State { public long NextTurn; public Ref[] Refs; public readonly Dictionary<string, long> Backoff = new Dictionary<string, long>(); public int Version; }
        static readonly QebPerCreature<State> states = new QebPerCreature<State>();

        public static bool Enabled()
        {
            try { return string.Equals(Options.GetOption(OptionId, "Yes"), "Yes", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return true; }
        }

        // A combatant is a living wild cultivation creature that is NOT controlled by the player.
        public static bool IsCombatant(GameObject o)
        {
            return o != null && !o.IsPlayer() && (o.HasPart<QebWildForm>() || o.HasPart<QebCvNpc>()) && !o.IsPlayerControlled() && !o.IsTemporary;   // v0.9.3: human cultivator NPCs are combatants too
        }
        // Gate used by organ ticks: false cancels Domains/windups of NPCs (option off, domination, death).
        public static bool Active(GameObject o) { return Enabled() && IsCombatant(o) && ApexCombat.Alive(o); }
        // Tick gate for the shared organs: true only for a wild cultivation creature (QebWildForm, not the player) that must stop its Domain/windup
        // (option off, domination, death). Other non-player owners keep the v0.6.2 behaviour.
        public static bool Suspended(GameObject o) { return o != null && !o.IsPlayer() && o.HasPart<QebWildForm>() && !Active(o); }

        public static QebNpcForm FormOf(GameObject o)
        {
            var wf = o?.GetPart<QebWildForm>();
            return wf == null ? null : QebNpcData.Form(wf.FormId);
        }

        // ---------------- stage providers (player code asked QebEvolutionPart; a wild creature has none) ----------------
        // Law organ stage: same rules as the player's path logic. Dominated/player bodies without an evolution part get 0 (inert).
        public static int LawStage(GameObject o, string profileId, bool primaryKind)
        {
            if (o == null || o.IsPlayer()) return 0;
            var f = FormOf(o); if (f == null) return 0;
            if (f.Path == profileId) return f.Stage;
            if (primaryKind && f.Ancestry == profileId) return Math.Min(f.Stage, 1);
            return 0;
        }
        // Apex organ stage: own branch -> rank, otherwise frozen at 1 (player rule).
        public static int ApexStage(GameObject o, string branch)
        {
            if (o == null || o.IsPlayer()) return 0;
            var f = FormOf(o); if (f == null) return 0;
            return f.Path == branch ? f.Stage : Math.Min(f.Stage, 1);
        }
        // Classic starter/branch organ rank (QebRank). `branch` null = lineage organ.
        public static int Rank(GameObject o, string branch)
        {
            if (o == null || o.IsPlayer()) return 0;
            var f = FormOf(o); if (f == null) return 0;
            if (branch != null && f.Path != branch && f.Ancestry == branch) return Math.Min(f.Stage, 1);
            return f.Stage;
        }

        // ---------------- attachment ----------------
        static State StateOf(GameObject o) { return states.Of(o); }

        static BaseMutation FindOrganOf(GameObject o, string cls)
        {
            var m = o.GetPart<Mutations>();
            return m == null ? null : m.GetMutationByName(cls);
        }

        // Idempotent and lazy: first AI offer of a creature (also for creatures generated before v0.6.3).
        static bool EnsureAttached(GameObject o, QebNpcForm f)
        {
            var st = StateOf(o);
            if (st.Refs != null) { bool same = true; foreach (var r in st.Refs) same &= r.Organ.ParentObject == o; if (same) return true; st.Refs = null; }   // thawed into its old instance: new organs
            long until0; if (st.Backoff.TryGetValue("attach", out until0) && XRLCore.CurrentTurn < until0) return false;
            try
            {
                int level = Math.Max(1, f.Stage);
                var muts = o.RequirePart<Mutations>();
                bool first = o.GetIntProperty(AttachKey) != 1;
                foreach (var cls in f.Organs)
                {
                    if (muts.GetMutationByName(cls) == null) muts.QebAddMutationByClass(cls, level);
                }
                if (first) { o.SetIntProperty(AttachKey, 1); Attached++; }
                var list = new List<Ref>(f.Abilities.Length);
                foreach (var id in f.Abilities)
                {
                    var ab = QebAbilityData.Ability(id);
                    string type = ab.GetAttribute("Type");
                    var owner = QebAbilityData.Mutation(ab.GetAttribute("Owner"));
                    var organ = FindOrganOf(o, owner.GetAttribute("Class"));
                    var npc = organ as IQebNpcOrgan;
                    if (organ == null || npc == null) continue;
                    int slot = 0; char role = 'b';
                    if (type.EndsWith(".signature", StringComparison.Ordinal)) { slot = 0; role = 's'; }
                    else if (type.EndsWith(".support", StringComparison.Ordinal)) { slot = 1; role = 'p'; }
                    else if (type.EndsWith(".domain", StringComparison.Ordinal)) { slot = 2; role = 'd'; }
                    else if (type.EndsWith(".ultimate", StringComparison.Ordinal)) { slot = 3; role = 'u'; }
                    list.Add(new Ref { Id = id, Type = type, Name = ab.GetAttribute("Name"), Slot = slot, Role = role, Organ = organ, Npc = npc });
                }
                st.Refs = list.ToArray();
                return true;
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebNpcCombat.EnsureAttached: " + ex); st.Refs = null; st.Backoff["attach"] = XRLCore.CurrentTurn + 50; return false; }   // retried later, not for ever
        }

        // ---------------- offering (native AI hook) ----------------
        static bool ValidTarget(GameObject actor, GameObject t)
        {
            if (t == null || t == actor || !ApexCombat.Alive(t) || !QebWorld.Hostile(actor, t)) return false;
            var a = actor.CurrentCell; var c = t.CurrentCell;
            if (a == null || c == null || a.ParentZone != c.ParentZone) return false;
            return actor.HasLOSTo(t);
        }

        static int Chance(QebNpcStageRow row, QebNpcArchetype arch)
        {
            int c = 30 + 10 * row.N;                       // 30..80
            if (arch != null) c += arch.Tempo == "aggressive" ? 10 : arch.Tempo == "cautious" ? -10 : 0;
            return Math.Max(15, Math.Min(90, c));
        }

        public static long OfferTicks, OfferCalls;   // diagnostics for the performance comparison (never saved)
        public static void Offer(GameObject actor, IAICommandListEvent E, bool defensive)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                if (!Enabled() || !IsCombatant(actor) || actor.CurrentCell == null) return;
                var f = FormOf(actor); if (f == null || f.Abilities.Length == 0) return;
                var target = E.Target ?? actor.Target;
                if (!ValidTarget(actor, target)) { Gated++; return; }
                if (!EnsureAttached(actor, f)) return;
                var st = StateOf(actor); if (st.Refs == null || st.Refs.Length == 0) return;
                long now = XRLCore.CurrentTurn;
                var row = QebNpcData.Stage(f.Stage); var arch = QebNpcData.Archetype(f.Archetype);
                if (now < st.NextTurn) { Gated++; return; }
                Offers++;
                if (Stat.Random(1, 100) > Chance(row, arch)) { Gated++; return; }
                int hp = actor.GetHPPercent();
                Ref best = null; int bestScore = 0; Cell bestAim = null;
                Ref second = null; int secondScore = 0; Cell secondAim = null;
                for (int i = 0; i < st.Refs.Length; i++)
                {
                    var r = st.Refs[i];
                    long until; if (st.Backoff.TryGetValue(r.Id, out until) && now < until) continue;
                    bool isDefensive = IsDefensiveRole(r);
                    if (isDefensive != defensive) continue;
                    if ((r.Role == 'd' && !row.Domain) || (r.Role == 'u' && !row.Ultimate)) continue;
                    if (!r.Npc.NpcUsable(r.Slot)) continue;
                    Cell aim; int score = Plan(actor, target, r, f, arch, hp, out aim);
                    if (score <= 0 || aim == null) continue;
                    // archetype preference nudges the choice (earlier in Prefer = slightly more likely)
                    int rank = arch == null ? 0 : Array.IndexOf(arch.Prefer, r.Role == 'b' ? "basic" : r.Role.ToString());
                    if (rank >= 0) score += Math.Max(0, 5 - rank) * 2;
                    if (score > bestScore) { second = best; secondScore = bestScore; secondAim = bestAim; best = r; bestScore = score; bestAim = aim; }
                    else if (score > secondScore) { second = r; secondScore = score; secondAim = aim; }
                }
                if (best != null) { E.Add(CmdPrefix + best.Id, Math.Max(1, Math.Min(5, bestScore / 20)), null, false, false, target, bestAim); Proposed++; }
                if (second != null) { E.Add(CmdPrefix + second.Id, Math.Max(1, Math.Min(3, secondScore / 30)), null, false, false, target, secondAim); Proposed++; }
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebNpcCombat.Offer: " + ex); }
            finally { OfferTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0; OfferCalls++; }
        }

        // Diagnostic (test controller only): why each technique would or would not be offered right now. Same checks as Offer, minus the random chance and the gap.
        public static string Explain(GameObject actor, GameObject target)
        {
            try
            {
                var f = FormOf(actor); if (f == null) return "no form";
                if (!EnsureAttached(actor, f)) return "attach failed";
                var st = StateOf(actor); var arch = QebNpcData.Archetype(f.Archetype); var row = QebNpcData.Stage(f.Stage);
                var sb = new System.Text.StringBuilder(); var ac = actor.CurrentCell; var tc0 = target == null ? null : target.CurrentCell;
                sb.Append("valid=" + ValidTarget(actor, target) + " alive=" + (target != null && ApexCombat.Alive(target)) + " hostile=" + (target != null && QebWorld.Hostile(actor, target)) + " los=" + (target != null && actor.HasLOSTo(target)) + " at=" + (ac == null ? "-" : ac.X + "," + ac.Y) + " tat=" + (tc0 == null ? "-" : tc0.X + "," + tc0.Y) + " hp=" + actor.GetHPPercent() + " ");
                foreach (var r in st.Refs)
                {
                    sb.Append(r.Role + ":" + r.Id + "=");
                    if ((r.Role == 'd' && !row.Domain) || (r.Role == 'u' && !row.Ultimate)) { sb.Append("stage-locked; "); continue; }
                    if (!r.Npc.NpcUsable(r.Slot)) { sb.Append("unusable(busy=" + r.Npc.NpcBusy + "); "); continue; }
                    Cell aim; int sc = Plan(actor, target, r, f, arch, actor.GetHPPercent(), out aim);
                    sb.Append(sc > 0 ? "score " + sc : "no (" + planWhy + ")").Append("; ");
                }
                return sb.ToString();
            }
            catch (Exception ex) { return "explain failed: " + ex.GetType().Name; }
        }

        static bool IsDefensiveRole(Ref r)
        {
            if (r.Role == 'p') return true;
            if (r.Role != 'b') return false;
            switch (r.Type) { case "heal": case "guard": case "anchor": case "evade": case "orbitshield": case "move": case "scuttle": return true; default: return false; }
        }

        static int Cells(GameObject actor, Cell c) { return c == null ? 99 : actor.DistanceTo(c); }

        // Bounded scoring. Returns 0 when the cast is not worthwhile or unsafe. aim = explicit cell handed to the organ.
        static string planWhy = "";   // last reason a technique was not planned (diagnostic only, never saved)
        static int Plan(GameObject actor, GameObject target, Ref r, QebNpcForm f, QebNpcArchetype arch, int hp, out Cell aim)
        {
            aim = null; planWhy = "";
            var tc = target.CurrentCell; var ac = actor.CurrentCell;
            int dist = actor.DistanceTo(target);
            string refusal;
            switch (r.Role)
            {
                case 's':
                {
                    var shape = r.Npc.NpcShape(r.Slot, tc, out refusal);
                    if (shape == null || refusal != null) { planWhy = "refused: " + (refusal ?? "no area"); return 0; }
                    int foes, friends; Count(actor, shape, out foes, out friends);
                    if (foes == 0 || friends > 0) { planWhy = foes == 0 ? "no hostile in the area" : "ally in the area"; return 0; }
                    aim = tc; return 40 + 12 * Math.Min(foes, 3) + (dist > 1 ? 6 : 0);
                }
                case 'u':
                {
                    if (hp < 40 || r.Npc.NpcBusy) { planWhy = hp < 40 ? "hit points below 40 percent" : "already channeling"; return 0; }
                    var shape = r.Npc.NpcShape(r.Slot, tc, out refusal);
                    if (shape == null || refusal != null) { planWhy = "refused: " + (refusal ?? "no area"); return 0; }
                    int foes, friends; Count(actor, shape, out foes, out friends);
                    if (foes == 0 || friends > 0) { planWhy = foes == 0 ? "no hostile in the area" : "ally in the area"; return 0; }
                    aim = tc; return 60 + 10 * Math.Min(foes, 3);
                }
                case 'd':
                {
                    if (r.Npc.NpcBusy || hp < 25) { planWhy = "busy or hurt"; return 0; }
                    int radius = r.Npc.NpcReach(r.Slot);
                    if (dist > Math.Max(2, radius - 1) || dist > 8) { planWhy = "target outside the Domain radius " + radius; return 0; }
                    int foes = 0, friends = 0;
                    foreach (var c in ac.GetLocalAdjacentCells(radius, false))
                    {
                        var objs = c.Objects;
                        for (int i = 0, n = objs.Count; i < n; i++)
                        {
                            var o = objs[i]; if (o == actor || !ApexCombat.Creature(o)) continue;
                            if (QebWorld.Hostile(actor, o)) foes++; else if (QebWorld.Ally(actor, o)) friends++;
                        }
                    }
                    if (foes == 0) { planWhy = "no hostile inside the Domain"; return 0; }
                    aim = tc; return 55 + 8 * Math.Min(foes, 3) - 6 * friends;
                }
                case 'p':
                {
                    if (hp >= 75 && !r.Npc.NpcBusy) { planWhy = "healthy: support not needed"; return 0; }
                    if (dist > 5) { planWhy = "target too far"; return 0; }
                    aim = ac; return 35 + (75 - Math.Min(75, hp)) / 2;
                }
                default: return PlanBasic(actor, target, r, hp, dist, out aim);
            }
        }

        static int PlanBasic(GameObject actor, GameObject target, Ref r, int hp, int dist, out Cell aim)
        {
            aim = null; var tc = target.CurrentCell; var ac = actor.CurrentCell;
            switch (r.Type)
            {
                case "acid": case "physical": case "heat": case "cold": case "poison": case "mental": case "electric":
                    if (dist > 4) return 0; aim = tc; return 28 + (dist > 1 ? 6 : 0);
                case "heal": if (hp >= 55) return 0; aim = ac; return 45 + (55 - hp) / 2;
                case "guard": case "anchor": case "evade": case "orbitshield":
                    if (dist > 3 || hp > 85) return 0; aim = ac; return 30;
                case "rime": case "furnace": if (dist > 1) return 0; aim = ac; return 34;
                case "coil": if (dist > 1) return 0; aim = tc; return 33;
                case "trick": case "push": if (dist > 2) return 0; aim = tc; return 30;
                case "move": case "scuttle":
                {
                    if (dist > 2 || hp > 50) return 0;
                    int range = r.Type == "scuttle" ? 1 : 3; Cell best = null; int bd = dist;
                    foreach (var c in ac.GetLocalAdjacentCells(range, false))
                    {
                        if (!c.IsEmptyFor(actor) || c.IsSolidFor(actor)) continue;
                        int d = c.DistanceTo(target); if (d > bd && actor.HasLOSTo(c)) { bd = d; best = c; }
                    }
                    if (best == null) return 0; aim = best; return 32 + (50 - hp) / 2;
                }
                default: return 0;
            }
        }

        // Hostiles the cast would affect (policy: hostile only for NPC actors) and party members standing in the area.
        static void Count(GameObject actor, ApexShape shape, out int foes, out int friends)
        {
            foes = ApexCombat.Affected(actor, shape, 12, QebPolicy.Discriminating).Count; friends = 0;
            var cells = shape.Cells;
            for (int i = 0; i < cells.Count && friends == 0; i++)
            {
                var objs = cells[i].Objects;
                for (int j = 0, n = objs.Count; j < n; j++) { var o = objs[j]; if (o != actor && ApexCombat.Creature(o) && QebWorld.Ally(actor, o)) { friends++; break; } }
            }
        }

        // ---------------- execution (proxy command) ----------------
        // Returns true when the cast COMMITTED (native: the action was taken), false when it was refused before commitment (native falls back).
        // v0.6.3.1: the return value is decided by the organ's commit and nothing after it. Bookkeeping, the chat line and the cooldown stretch run
        // after the commit and can never turn a committed cast into "not executed" (that would let the native brain take a second action).
        // Test-only diagnostics (read by the controller by reflection, never saved):
        public static int CommittedCasts, RefusedBeforeCommit, PostCommitFaults;
        public static bool Execute(GameObject actor, string command, GameObject target, Cell aimCell)
        {
            bool committed = false;
            try
            {
                if (!Enabled() || !IsCombatant(actor) || actor.CurrentCell == null || !command.StartsWith(CmdPrefix, StringComparison.Ordinal)) { Refusals++; RefusedBeforeCommit++; return false; }
                string id = command.Substring(CmdPrefix.Length);
                var f = FormOf(actor); var st = StateOf(actor);
                if (f == null || st.Refs == null) { Refusals++; RefusedBeforeCommit++; return false; }
                Ref r = null; for (int i = 0; i < st.Refs.Length; i++) if (st.Refs[i].Id == id) { r = st.Refs[i]; break; }
                if (r == null || !ValidTarget(actor, target)) { Refusals++; RefusedBeforeCommit++; return false; }
                var row = QebNpcData.Stage(f.Stage); long now = XRLCore.CurrentTurn;
                if (now < st.NextTurn || !r.Npc.NpcUsable(r.Slot)) { Refusals++; RefusedBeforeCommit++; return false; }
                // The aim must belong to this actor's zone and, for targeted roles, be the validated target's cell.
                if (aimCell == null || aimCell.ParentZone != actor.CurrentCell.ParentZone) { Refusals++; RefusedBeforeCommit++; return false; }
                bool visible = false; try { visible = actor.IsVisible(); } catch (Exception) { }
                committed = r.Npc.NpcCast(r.Slot, aimCell, row.CooldownMult);   // validation, commit, ONE energy charge, cooldown; presentation faults are absorbed inside
                if (!committed) { Refusals++; RefusedBeforeCommit++; LastRefusal = f.Id + ":" + id; st.Backoff[id] = now + 3; return false; }
                CommittedCasts++;
                try
                {
                    st.NextTurn = now + row.Gap; Casts++; CastsByRole[r.Role == 's' ? 0 : r.Role == 'p' ? 1 : r.Role == 'd' ? 2 : r.Role == 'u' ? 3 : 4]++; LastCast = f.Id + ":" + id;
                    if (visible) Say(actor, r);
                }
                catch (Exception ex) { PostCommitFaults++; MetricsManager.LogWarning("QebNpcCombat.Execute (after commit, ignored): " + ex); }
                return true;
            }
            catch (Exception ex)
            {
                // An exception before the commit is a refusal. After the commit it cannot happen (the post-commit work above is guarded), but if the organ itself
                // threw after committing, `committed` is still false here, which is the safe reading: the organ's own catch already logged it.
                MetricsManager.LogWarning("QebNpcCombat.Execute: " + ex); return committed;
            }
        }

        static void Say(GameObject actor, Ref r)
        {
            try
            {
                string who = actor.t(); who = who.Length > 0 ? char.ToUpperInvariant(who[0]) + who.Substring(1) : who;
                string verb = r.Role == 'u' ? " gathers " : r.Role == 'd' ? " raises " : " uses ";
                string tail = r.Role == 'u' ? ": leave the marked ground!" : r.Role == 'd' ? "." : ".";
                XRL.Messages.MessageQueue.AddPlayerMessage(who + verb + r.Name + tail);
            }
            catch (Exception) { }
        }

        // ---------------- cleanup ----------------
        public static void Release(GameObject o, string reason)
        {
            try
            {
                State st; if (o == null || !states.Try(o, out st) || st.Refs == null) return;
                for (int i = 0; i < st.Refs.Length; i++) st.Refs[i].Npc.NpcRelease(reason);
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebNpcCombat.Release: " + ex); }
        }

        // Abilities a player may perceive (Look): the creature's chosen technique names, no numbers.
        public static string Describe(GameObject o)
        {
            var f = FormOf(o); if (f == null || f.Abilities.Length == 0 || !Enabled()) return null;
            var names = new List<string>();
            foreach (var id in f.Abilities) { try { names.Add(QebAbilityData.Ability(id).GetAttribute("Name")); } catch (Exception) { } }
            if (names.Count == 0) return null;
            string text = "Cultivation techniques: " + string.Join(", ", names) + ".";
            State st; bool busy = false;
            if (states.Try(o, out st) && st.Refs != null) for (int i = 0; i < st.Refs.Length; i++) if (st.Refs[i].Npc.NpcBusy) busy = true;
            return busy ? text + " It is channeling a technique." : text;
        }

        [OptionFlagUpdate]
        public static void OnOptionsChanged()
        {
            try
            {
                if (The.Game == null || Enabled()) return;
                var zone = The.ZoneManager?.ActiveZone; if (zone == null) return;
                foreach (var o in zone.GetObjectsWithPart("QebWildForm")) Release(o, "option off");
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebNpcCombat.OnOptionsChanged: " + ex); }
        }
    }
#else
    // 2.0.211 (VERSION_1_0): the Cultivation Combat AI is not built on the default branch (its native AI hooks were only verified
    // against 2.0.213.22), so the shared organ code sees an inert provider and wild creatures keep their 0.6.2 behaviour.
    public static class QebNpcCooldown { public static void Scale(BaseMutation organ, Guid id, GameObject actor, int pct) { } }
    public static class QebNpcCombat
    {
        public const string OptionId = "OptionQebCultivationCombatAI";
        public const string AttachKey = "QebNpcAtt";
        public const string CmdPrefix = "QebNpcCast.";
        public static bool Enabled() { return false; }
        public static bool IsCombatant(XRL.World.GameObject o) { return false; }
        public static bool Active(XRL.World.GameObject o) { return false; }
        public static bool Suspended(XRL.World.GameObject o) { return false; }
        public static int LawStage(XRL.World.GameObject o, string profileId, bool primaryKind) { return 0; }
        public static int ApexStage(XRL.World.GameObject o, string branch) { return 0; }
        public static int Rank(XRL.World.GameObject o, string branch) { return 0; }
        public static string Describe(XRL.World.GameObject o) { return null; }
        public static void Release(XRL.World.GameObject o, string reason) { }
    }
#endif
}
