using System;
using System.Collections.Generic;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;

namespace QudEvolutionBenchmark
{
    // v0.5.0 retained mastery (ARCHITECTURE 2.1, DL-03, R1 6). Native mutation rank still resets to 1
    // on evolution; QEB power formulas read E = min(Cap(stage), M + Level - 1) instead of Level.
    // M ("retained mastery") is a per-organ-class GameObject int property (no serialized part layout
    // change), monotone, recorded only at the commit point of QebEvolutionPart.Evolve from the
    // PRE-evolution stage and trained BaseLevel (temporary native boosts are never banked).
    public static class QebMastery
    {
        public const int Schema = 1, MaxStage = 5;
        public const string Prefix = "QebMastery.", SchemaKey = "QebMasterySchema", RevKey = "QebMasteryRev";
        public static int Cap(int stage) { return 10 + 2 * Math.Max(0, Math.Min(MaxStage, stage)); }
        public static int CapMax { get { return Cap(MaxStage); } }
        // Cached property keys: Effective is read from ability formulas, so never concatenate per call.
        static readonly Dictionary<string, string> keys = new Dictionary<string, string>();
        // Locked (review-kernel-fix F8): the status screen (RetainedMasteryText) may read mastery off the game thread
        // while combat formulas call Effective(); an uncontended lock costs far less than a corrupted dictionary.
        static string Key(string cls) { lock (keys) { string k; if (!keys.TryGetValue(cls, out k)) keys[cls] = k = Prefix + cls; return k; } }
        public static bool IsOrgan(BaseMutation m) { return m != null && m.Name != null && m.Name.StartsWith("Qeb", StringComparison.Ordinal); }
        // The organ's own stage expression (frozen branch/ancestry organs report their frozen stage).
        public static int Stage(BaseMutation m)
        {
            if (m == null || m.ParentObject == null) return 0;
            var law = m as QebLawOrgan; if (law != null) return law.Stage;
            var apex = m as QebCultivationOrgan; if (apex != null) return apex.Stage;
            var q = m as QebMutation; if (q != null) return q.MasteryStage;
            return Math.Max(0, m.ParentObject.GetIntProperty("QebRank"));
        }
        // Absent or invalid values read as 1 (no retained mastery); clamped, never written on read.
        public static int Retained(GameObject o, string cls)
        {
            if (o == null || string.IsNullOrEmpty(cls)) return 1;
            int v = o.GetIntProperty(Key(cls), 1); return v < 1 ? 1 : v > CapMax ? CapMax : v;
        }
        public static int Effective(BaseMutation m) { return m == null ? 0 : EffectiveAt(m, m.Level, Stage(m)); }
        // Live effective rank for an arbitrary displayed/native level (UI "this rank / next rank").
        // Contract DL-03 / ARCH 2.1: E = min(Cap(stage), M + Level - 1). Retained >= 1, so E >= Level
        // whenever Level <= Cap(stage) (a character that never evolved computes exactly as v0.4.0);
        // a native level boosted above the stage cap (Cap >= 10) is clamped to the cap by design.
        public static int EffectiveAt(BaseMutation m, int level, int stage)
        {
            level = Math.Max(1, level); if (m == null || m.ParentObject == null) return level;
            return Math.Min(Cap(stage), Math.Max(level, Retained(m.ParentObject, m.Name) + level - 1));
        }
        // Permanent rank: trained BaseLevel only (tonics, cooking, equipment and rapid levels excluded).
        public static int Permanent(BaseMutation m)
        {
            if (m == null) return 1; int s = Stage(m);
            return Math.Max(1, Math.Min(Cap(s), Retained(m.ParentObject, m.Name) + Math.Max(1, m.BaseLevel) - 1));
        }
        // Retained mastery this organ would carry after the next committed evolution.
        public static int Projected(BaseMutation m) { return m == null ? 1 : Math.Max(Retained(m.ParentObject, m.Name), Permanent(m)); }
        // Effective rank right after that evolution (native rank 1) at the organ's destination stage:
        // feed this to QebMutation.DescribeLevel / previews instead of a bare 1.
        public static int ProjectedAt(BaseMutation m, int destinationStage) { return Math.Max(1, Math.Min(Cap(destinationStage), Projected(m))); }
        public static string Explain(BaseMutation m)
        {
            if (m == null) return "";
            int level = m.Level, s = Stage(m), cap = Cap(s), kept = Retained(m.ParentObject, m.Name), e = EffectiveAt(m, level, s);
            string t = "Rank " + level + " | Effective mastery " + e;
            if (kept > 1) t += " (" + (kept - 1) + " retained)";
            if (kept + level - 1 > cap) t += " | capped at " + cap + " for stage " + s;
            return t;
        }

        // ---------------- evolution transaction ----------------
        public sealed class Plan
        {
            internal GameObject Actor;
            internal int NewRevision, PriorSchema, PriorRev;
            internal bool HadSchema, HadRev;
            internal readonly List<string> Keys = new List<string>();
            internal readonly List<int> Values = new List<int>(), Prior = new List<int>();
            internal readonly List<bool> Had = new List<bool>();
            public int Count { get { return Keys.Count; } }
        }
        static Plan pending; // transient: one synchronous Evolve call at a time
        // Call BEFORE the transaction changes QebRank/pendingForm or resets ranks: stage and BaseLevel
        // are read from the pre-evolution form. Writes nothing.
        public static Plan Capture(GameObject o)
        {
            var plan = new Plan { Actor = o };
            if (o == null) return plan;
            var evo = o.GetPart<QebEvolutionPart>(); plan.NewRevision = evo == null ? 0 : evo.Revision + 1;
            plan.HadSchema = o.HasIntProperty(SchemaKey); plan.PriorSchema = o.GetIntProperty(SchemaKey);
            plan.HadRev = o.HasIntProperty(RevKey); plan.PriorRev = o.GetIntProperty(RevKey);
            var ms = o.GetPart<Mutations>();
            if (ms != null && ms.MutationList != null)
                foreach (var m in ms.MutationList)
                {
                    if (!IsOrgan(m) || plan.Keys.Contains(Key(m.Name))) continue;
                    string k = Key(m.Name);
                    plan.Keys.Add(k); plan.Had.Add(o.HasIntProperty(k)); plan.Prior.Add(o.GetIntProperty(k));
                    plan.Values.Add(Math.Min(CapMax, Math.Max(Retained(o, m.Name), Permanent(m))));
                }
            pending = plan;
            return plan;
        }
        // Commit point. M = max(M, E_before); idempotent (max, never a sum).
        public static void RecordAtCommit(GameObject o) { if (pending != null && ReferenceEquals(pending.Actor, o)) RecordAtCommit(o, pending); }
        public static void RecordAtCommit(GameObject o, Plan plan)
        {
            if (o == null || plan == null || !ReferenceEquals(plan.Actor, o)) return;
            for (int i = 0; i < plan.Keys.Count; i++) if (plan.Values[i] > o.GetIntProperty(plan.Keys[i], 1)) o.SetIntProperty(plan.Keys[i], plan.Values[i]);
            o.SetIntProperty(SchemaKey, Schema); o.SetIntProperty(RevKey, plan.NewRevision);
        }
        // Rollback inside Evolve: restore every captured property exactly (including absence).
        public static void Rollback(GameObject o, Plan plan)
        {
            if (o == null || plan == null || !ReferenceEquals(plan.Actor, o)) return;
            for (int i = 0; i < plan.Keys.Count; i++) { if (plan.Had[i]) o.SetIntProperty(plan.Keys[i], plan.Prior[i]); else o.RemoveIntProperty(plan.Keys[i]); }
            if (plan.HadSchema) o.SetIntProperty(SchemaKey, plan.PriorSchema); else o.RemoveIntProperty(SchemaKey);
            if (plan.HadRev) o.SetIntProperty(RevKey, plan.PriorRev); else o.RemoveIntProperty(RevKey);
            if (ReferenceEquals(pending, plan)) pending = null;
        }
        public static void Release(Plan plan) { if (ReferenceEquals(pending, plan)) pending = null; }

        // ---------------- migration (v0.4.0 and earlier saves) ----------------
        // Once per save (and again only if QebMasteryRev < Revision): walk the unique catalog chain
        // root -> current form and credit each traversed edge's Core / Organ gate minimum as the
        // forward rule would have for a minimally trained organ (provable lower bound: the gate passed
        // at that commit). Never adds organs, never lowers M, never grants a class the actor lacks.
        // Transient failure marker: a throwing backfill (e.g. a catalog id the dictionary lacks) is tried at
        // most once per load per (actor, revision) instead of re-walking and logging on every player turn.
        // SchemaKey/RevKey are NOT written on failure, so a fixed catalog retries on the next load.
        static string failedId; static int failedRev = -1;
        public static void Backfill(GameObject o)
        {
            if (o == null) return;
            var evo = o.GetPart<QebEvolutionPart>(); if (evo == null || string.IsNullOrEmpty(evo.FormId)) return;
            int revision = evo.Revision;
            if (o.GetIntProperty(SchemaKey) == Schema && o.GetIntProperty(RevKey, -1) >= revision) return;
            string actorId = o.ID; if (revision == failedRev && failedId != null && string.Equals(failedId, actorId, StringComparison.Ordinal)) return;
            try
            {
                var chain = new List<XElement>(); string form = evo.FormId; XElement e;
                while ((e = Catalog.Edge(form)) != null && chain.Count < 16) { chain.Add(e); form = Catalog.S(e, "From"); }
                var bound = new Dictionary<string, int>();
                for (int i = chain.Count - 1; i >= 0; i--)
                {
                    var edge = chain[i]; var from = Catalog.Form(Catalog.S(edge, "From")); int cap = Cap(Number(from, "Rank"));
                    foreach (var x in from.Elements("mutation"))
                    {
                        string id = Catalog.S(x, "Id");
                        if (id.EndsWith(".core", StringComparison.Ordinal)) { Accumulate(bound, Catalog.S(Catalog.Mutation(id), "Class"), Number(edge, "Core"), cap); break; }
                    }
                    string organ = Catalog.S(edge, "OrganId");
                    if (organ != "") Accumulate(bound, Catalog.S(Catalog.Mutation(organ), "Class"), Number(edge, "Organ"), cap);
                }
                var ms = o.GetPart<Mutations>();
                foreach (var kv in bound)
                {
                    if (ms == null || ms.GetMutationByName(kv.Key) == null) continue;
                    int value = Math.Min(CapMax, kv.Value);
                    if (value > o.GetIntProperty(Key(kv.Key), 1)) { o.SetIntProperty(Key(kv.Key), value); MetricsManager.LogInfo("QEB mastery backfill " + kv.Key + "=" + value); }
                }
                o.SetIntProperty(SchemaKey, Schema); o.SetIntProperty(RevKey, revision);
            }
            catch (Exception ex) { failedId = actorId; failedRev = revision; MetricsManager.LogInfo("QEB mastery backfill skipped: " + ex.Message); }
        }
        static int Number(XElement e, string k) { int v; return int.TryParse(Catalog.S(e, k), out v) ? v : 0; }
        static void Accumulate(Dictionary<string, int> bound, string cls, int gate, int cap)
        {
            if (string.IsNullOrEmpty(cls) || gate <= 0) return;
            int m; if (!bound.TryGetValue(cls, out m)) m = 1;
            bound[cls] = Math.Max(m, Math.Min(cap, m + gate - 1));
        }
    }
}
