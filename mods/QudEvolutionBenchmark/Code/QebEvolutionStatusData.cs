using System;
using System.Collections.Generic;
using System.Linq;
using XRL.World.Parts.Mutation;
using QudEvolutionBenchmark;

namespace QudEvolutionBenchmark
{
    // v0.5.1: Weapon = one innate natural weapon on the Natural Weapons section (UI-only, never saved).
    internal enum EvolutionPanel { Overview, Branch, Organ, Weapon }

    internal sealed class EvolutionChoice
    {
        public EvolutionPanel Panel;
        public string Id, Name, Summary, Status, Description, Requirements, Commitment, Blockers, Anatomy;
        public bool Available;
        public string[,] Attributes;
        public string[] OrganChanges;
        // v0.5.4 evolution choices: "Required character level: N (current M...)", the remaining-requirements line, the
        // destination main attribute and its row in Attributes (-1 = none). UI-only, never saved.
        public string LevelLine, Remaining, MainAttribute;
        public int MainRow = -1;
        // v0.5.1 training sections: the action button label, the row/detail icon and the structured detail.
        public string Action;
        public ConsoleLib.Console.IRenderable Icon;
        public TrainingInfo Training;
    }

    // v0.5.1: structured detail of one trainable organ or innate weapon (built in QebEvolutionStatusTraining.cs).
    internal sealed class TrainingInfo
    {
        public string Kind;
        public string[] TrackNames, TrackNotes; public int TrackAt, TrackCap; public string TrackCaption;
        public string[] BarLabels; public int[] BarHave, BarOf;
        public string[,] Compare; public string CompareFrom = "Current", CompareTo = "Next";
        public string[] Facts, Checks, Unlocked, Upcoming, Notes;
        public string NotesTitle;
    }

    internal sealed class EvolutionSnapshot
    {
        public string FormId, Name, Lineage, Branch, Health, Description, Anatomy, Capabilities;
        public int Rank, Level, Points, XP;
        // v0.5.1 header and tab badges: innate-weapon line ("Tempered, tier 1/10, refinement 14") and readiness.
        public string WeaponLine; public bool WeaponReady;
        public IReadOnlyList<EvolutionChoice> Choices;
        // v0.5.0 (Objective J): the whole lineage graph for the tree view. Null with TreeError set when the
        // graph could not be read; the page then keeps the list view. UI-only, never saved.
        public EvolutionTree Tree;
        public string TreeError;
    }

    // v0.5.0 tree states. Inaccessible = a branch the owner's permanent route has already left.
    internal enum EvolutionNodeState { Current, Completed, Available, Locked, Inaccessible }

    internal sealed class EvolutionTreeNode
    {
        public string Id, Name, Path, Alignment, Tile, Color, Detail;
        // M5-tree-aoe (J-02): the path's display name (for a first-rank head: the primary path / Kirin affinity /
        // Draconic branch) and whether this is a final form (no outgoing edge). UI-only, never saved.
        public string PathName;
        public bool Final;
        // Parent/Branch/Choice are indices: Branch = the rank-1 ancestor (collapse unit, -1 for the starter);
        // Choice = index into EvolutionSnapshot.Choices when this form is a direct successor, else -1.
        public int Rank, Parent = -1, Branch = -1, Choice = -1;
        public int[] Children;
        public bool Ascension; // the edge INTO this node is an irreversible Holy/Demonic ascension fork
        public EvolutionNodeState State;
    }

    internal sealed class EvolutionTree
    {
        public string Starter;
        public int Current, MaxRank;
        public EvolutionTreeNode[] Nodes; // breadth-first from the starter; children ordered Holy, Primary, Demonic
    }

    // Inspection text for one node (built on selection only). Requirement lines are prefixed "MET: "/"UNMET: "
    // (the next step only), "LATER: " (a future step of the owner's route, judged when it becomes next),
    // "SEALED: " (a branch the route has left; never judged) or "DONE: " (forms already reached).
    internal sealed class EvolutionNodeDetail
    {
        public string Header, Description, Anatomy, Domain, Mastery, Previous;
        public string[] Requirements, Organs;
        public string[,] Attributes;
        // v0.5.4: the main attribute row of Attributes (-1 = none) and the note explaining the reference columns.
        public int MainRow = -1;
        public string AttributeNote;
    }
}

namespace XRL.World.Parts
{
    // v0.6.1.5: game 2.0.213 added XRL.Catalog, which name lookup from this namespace finds before the imported
    // QudEvolutionBenchmark.Catalog; the alias keeps the mod's catalogue (valid on 2.0.211 too).
    using Catalog = QudEvolutionBenchmark.Catalog;
    public partial class QebEvolutionPart
    {
        IEnumerable<XElement> NextEdges() { return Catalog.EdgesFrom(FormId); }
        public const string HeritagePrefix = "qeb.heritage:";
        // Organs the owner may train: the current form's catalog organs plus an attuned heritage organ.
        internal List<string> OwnedOrganIds()
        {
            var ids = Catalog.Form(FormId).Elements("mutation").Select(x => Catalog.S(x, "Id")).Distinct().ToList();
            string heritage = HeritageOrgan();
            if (heritage != null && ParentObject.GetPart<Mutations>()?.GetMutationByName(Catalog.S(Catalog.Mutation(heritage), "Class")) != null) ids.Add(heritage);
            return ids;
        }

        static int AttributeDelta(XElement old, XElement stat)
        {
            return Catalog.N(stat, "Value") -
                Catalog.N(old.Elements("stat").Single(s => Catalog.S(s, "Name") == Catalog.S(stat, "Name")), "Value");
        }

        static int HealthDelta(XElement old, XElement target) => Catalog.N(target, "HP") - Catalog.N(old, "HP");

        // v0.5.4: a form's core attributes for a character who spent no attribute points: the starter's catalogue (creation)
        // values plus every planned permanent gain on the unique route from the starter. Catalogue-only; UI reference.
        internal static Dictionary<string, int> ReferenceAttributes(string formId)
        {
            var route = new List<string>();
            for (string at = formId; ; )
            {
                var into = Catalog.Edge(at);
                if (into == null) break;
                route.Add(at); at = Catalog.S(into, "From");
                if (route.Count > Progression.MaxRank + 1) throw new InvalidOperationException("QEB route too long at " + formId);
            }
            var starter = Catalog.Form(Catalog.S(Catalog.Form(formId), "Starter"));
            var values = new Dictionary<string, int>();
            foreach (string n in Progression.Attributes)
                values[n] = Catalog.N(starter.Elements("stat").Single(s => Catalog.S(s, "Name") == n), "Value");
            foreach (string at in route)
            {
                var plan = Progression.PlanInto(at);
                foreach (string n in Progression.Attributes) values[n] += plan.GainOf(n);
            }
            return values;
        }

        internal EvolutionSnapshot ReadStatusPage()
        {
            if (!StatusPageAvailable()) return null;

            var actor = ParentObject;
            var current = Catalog.Form(FormId);
            var mutations = actor.GetPart<Mutations>();
            var owned = OwnedOrganIds().ToArray();
            int level = actor.Stat("Level");
            var choices = new List<EvolutionChoice>
            {
                new EvolutionChoice
                {
                    Name = "Current form", Summary = "Attributes and capabilities",
                    Attributes = CompareAttributes(current, null, out int unusedMain)
                }
            };

            foreach (var edge in NextEdges())
            {
                string id = Catalog.S(edge, "To");
                var target = Catalog.Form(id);
                var eligibility = EvaluateEligibility(edge);
                string branch = QebDescriptions.Branch(target);
                var attributes = CompareAttributes(current, edge, out int mainRow);
                var changes = target.Elements("mutation").Select(node =>
                {
                    string organId = Catalog.S(node, "Id");
                    var organ = QebAbilityData.Mutation(organId);
                    string name = organ.GetAttribute("Name");
                    string abilityId = organ.GetAttribute("Ability");
                    string ability = string.IsNullOrEmpty(abilityId) || abilityId == "none" ? "" :
                        " / " + QebAbilityData.Ability(abilityId).GetAttribute("Name");
                    var existing = mutations?.GetMutationByName(organ.GetAttribute("Class"));
                    // m5-fix (native probe D3): a starter-mode QebMechOrgan derives from QebLawOrgan but has no law
                    // profile (Profile == null); test it first so the law branch never dereferences a null Profile.
                    if (existing is QebMechOrgan starter && !starter.LawMode)
                        return "Retain " + name + " / rank " + starter.Level + " -> 1\n" + StarterPreview(organId, Catalog.N(target, "Rank"));
                    if (existing is QebLawOrgan law && law.Profile != null)
                        return "Retain " + name + " / rank " + law.Level + " -> 1\n" + QebLawOrgan.Describe(law.Profile, Catalog.N(target, "Rank")) +
                            (Catalog.Alignment(target) != "Primary" && law.Profile.Kind == "primary" ? "\nFrozen at Stage 1 on the ascension path (signature kept; later primary techniques never unlock)." : "");
                    if (existing is QebCultivationOrgan cultivated)
                        return "Retain " + name + " / rank " + cultivated.Level + " -> 1\n" +
                            QebCultivationOrgan.Describe(cultivated.Lineage, Catalog.N(target, "Rank"));
                    if (existing is QebMutation currentOrgan)
                    {
                        // Retained mastery (ARCH 2.1): effective mastery never falls on evolution, so the preview
                        // describes the projected effective rank at native rank 1 (cooldowns read native rank 1).
                        int to = Catalog.N(target, "Rank"), projected = QebMastery.ProjectedAt(currentOrgan, to);
                        return "Retain " + name + ability + " / rank " + currentOrgan.Level + " -> 1 (effective mastery " + projected + ", cap " + QebMastery.Cap(to) + ")\n" +
                            RankComparison(currentOrgan.GetLevelText(currentOrgan.Level), currentOrgan.DescribeLevel(projected, to, 1));
                    }
                    if (organ.GetAttribute("Kind") == "law") return "Gain " + name + " / rank 1\n" + QebLawOrgan.Describe(LawData.ForOrgan(organId), Catalog.N(target, "Rank"));
                    return "Gain " + name + ability + " / rank 1\n" + QebMutation.DescribeAny(organ, Catalog.N(target, "Rank"));
                }).ToArray();
                choices.Add(new EvolutionChoice
                {
                    Panel = EvolutionPanel.Branch,
                    Id = id,
                    Name = Catalog.S(target, "Name"),
                    Summary = Catalog.ChoiceLabel(edge) + " / " + branch + " / rank " + Catalog.S(target, "Rank") + "/5",
                    Status = eligibility.Reasons.Count == 0 ? "Ready" : "Locked",
                    Available = eligibility.Reasons.Count == 0,
                    Description = QebDescriptions.Text("form", id) + "\n" +
                        QebDescriptions.Text("branch", Catalog.S(target, "Path")),
                    Requirements = string.Join("\n", eligibility.Checks),
                    Blockers = string.Join(" / ", eligibility.Reasons.Take(3)),
                    Commitment = (Revision == 0 ? "Permanently choose " + branch + "." : Catalog.ChoiceLabel(edge) == "Continue" ? "Continue: permanently advance along " + branch + "." :
                        Catalog.ChoiceLabel(edge) + ": permanently leave the primary route for " + branch + ".") + AscensionWarning(edge),
                    Attributes = attributes, MainRow = mainRow, MainAttribute = Progression.Plan(edge).Main,
                    LevelLine = RequiredLevelLine(edge), Remaining = RemainingLine(eligibility),
                    Anatomy = Catalog.S(current, "Body") == Catalog.S(target, "Body") ? null :
                        QebDescriptions.Body(Catalog.S(current, "Body")) + " to " + QebDescriptions.Body(Catalog.S(target, "Body")),
                    OrganChanges = changes
                });
            }

            string heritageOrgan = HeritageOrgan();
            if (heritageOrgan != null && HeritageReason() != "Attuned")
            {
                var law = LawData.ForOrgan(heritageOrgan); string reason = HeritageReason(); var d = Catalog.Mutation(heritageOrgan);
                choices.Add(new EvolutionChoice
                {
                    Panel = EvolutionPanel.Branch, Id = HeritagePrefix + heritageOrgan, Name = "Attune " + Catalog.S(d, "Name"),
                    Summary = "Heritage attunement / opt-in", Status = reason == "Ready" ? "Ready" : "Locked", Available = reason == "Ready",
                    Description = QebLawOrgan.Describe(law, Revision), Requirements = (Revision >= 3 ? "MET: " : "UNMET: ") + "Transformation 3 or later on this historical branch\n" + (reason == "Ready" ? "MET: " : "UNMET: ") + reason,
                    Blockers = reason == "Ready" ? "" : reason,
                    Commitment = "Permanent for this character. Costs one action; grants no OMP; does not evolve you, reset level/XP or change mutation ranks. Unavailable on ascension and Apex paths.",
                    Attributes = CompareAttributes(current, null, out int heritageMain), OrganChanges = new[] { "Gain " + Catalog.S(d, "Name") + " / rank 1" }
                });
            }
            string expectedBody = Catalog.S(current, "Body");
            foreach (string id in owned)
            {
                var descriptor = QebAbilityData.Mutation(id);
                var organ = mutations?.GetMutationByName(descriptor.GetAttribute("Class"));
                string reason = actor.GetPart<Body>()?.Anatomy == expectedBody ? TrainingReason(organ) :
                    "Restore the anatomy of your current form to train.";
                bool ready = reason == "Ready";
                int rank = organ?.Level ?? 0;
                int nextBase = (organ?.BaseLevel ?? 0) + 1;
                string abilityId = descriptor.GetAttribute("Ability");
                string ability = string.IsNullOrEmpty(abilityId) || abilityId == "none" ? "" :
                    QebAbilityData.Ability(abilityId).GetAttribute("Name") + "\n";
                choices.Add(new EvolutionChoice
                {
                    Action = "Train / 1 OMP", Icon = OrganIcon(organ), Training = OrganTraining(id, descriptor, organ, reason, level),
                    Panel = EvolutionPanel.Organ, Id = id, Name = descriptor.GetAttribute("Name"),
                    // v0.5.1: the row names base rank and effective mastery separately (mastery is kept through evolution).
                    Summary = rank > 0 ? "Base rank " + organ.BaseLevel + " / mastery " + QebMastery.Effective(organ) + " / " + (ready ? "1 OMP" : "Unavailable") : "Missing",
                    Status = ready ? "Ready / costs 1 OMP and one action" : "Unavailable / " + reason,
                    Available = ready, Blockers = ready ? "" : reason,
                    Description = ability + (organ == null ? QebMutation.DescribeOrgan(descriptor) : organ.GetDescription()),
                    Requirements = "Character-level cap " + level + ". Native mutation limits also apply.",
                    OrganChanges = organ == null ? Array.Empty<string>() : new[]
                    {
                        "Current / effective rank " + rank + " (base " + organ.BaseLevel + ")\n" + organ.GetLevelText(rank),
                        "After training / base rank " + nextBase + "\n" +
                            (ready ? organ.GetLevelText(nextBase) + (rank == organ.BaseLevel ? "" : "\n" +
                                "This preview uses base rank. Effective rank may vary with native modifiers.") : "Training is currently unavailable.")
                    }
                });
            }

            // v0.5.1: innate natural weapons (Natural Weapons section). Presentation only; a failure keeps the page.
            string weaponLine = null; bool weaponReady = false;
            try { AddWeaponChoices(choices, out weaponLine, out weaponReady); }
            catch (Exception error) { MetricsManager.LogWarning("QEB Evolution weapons section: " + error.Message); }

            var hp = actor.GetStat("Hitpoints");
            var snapshot = new EvolutionSnapshot
            {
                WeaponLine = weaponLine, WeaponReady = weaponReady,
                FormId = FormId, Name = Catalog.S(current, "Name"), Lineage = Catalog.S(Catalog.Form(Starter), "Name"),
                Rank = Revision, Branch = QebDescriptions.Branch(current), Level = level, Points = OrganPoints,
                XP = actor.Stat("XP"), Health = hp.Value + "/" + (hp.BaseValue + hp.Bonus),
                Description = QebDescriptions.Text("form", FormId), Anatomy = QebDescriptions.Body(expectedBody),
                Capabilities = QebDescriptions.Text("lineage", Starter, "Capabilities"), Choices = choices
            };
            // The tree is optional presentation: a failure leaves the historical list fully usable.
            try { snapshot.Tree = ReadEvolutionTree(choices); }
            catch (Exception error) { snapshot.TreeError = error.Message; }
            return snapshot;
        }

        // ---------------- v0.5.0 evolution tree (Objective J; ARCHITECTURE §2.8, DL-10) ----------------
        // Generated only from the catalog graph (Catalog.EdgesFrom / Catalog.Form / Catalog.Edge); no lineage
        // is named here. Read-only: never touches actor state. Built once per page open/refresh.
        const int MaxTreeNodes = 400;
        static int LaneOrder(XElement form) { string a = Catalog.Alignment(form); return a == "Holy" ? 0 : a == "Primary" ? 1 : a == "Demonic" ? 2 : 3; }
        static int SafeRank(XElement form) { int r; return int.TryParse(Catalog.S(form, "Rank"), out r) ? r : 0; }

        internal EvolutionTree ReadEvolutionTree(IReadOnlyList<EvolutionChoice> choices)
        {
            var nodes = new List<EvolutionTreeNode>(); var index = new Dictionary<string, int>(); var children = new List<List<int>>();
            nodes.Add(TreeNode(Catalog.Form(Starter), -1, -1)); index[Starter] = 0; children.Add(new List<int>());
            for (int i = 0; i < nodes.Count; i++)
            {
                var parent = nodes[i];
                foreach (var edge in Catalog.EdgesFrom(parent.Id).OrderBy(e => LaneOrder(Catalog.Form(Catalog.S(e, "To")))))
                {
                    string to = Catalog.S(edge, "To");
                    if (index.ContainsKey(to)) throw new InvalidOperationException("Evolution graph revisits " + to + ".");
                    if (nodes.Count >= MaxTreeNodes) throw new InvalidOperationException("Evolution graph too large for the tree view.");
                    var node = TreeNode(Catalog.Form(to), i, parent.Rank == 0 ? nodes.Count : parent.Branch);
                    node.Ascension = node.Alignment != "Primary" && parent.Alignment == "Primary";
                    index[to] = nodes.Count; children[i].Add(nodes.Count); nodes.Add(node); children.Add(new List<int>());
                }
            }
            int current;
            if (!index.TryGetValue(FormId, out current)) throw new InvalidOperationException("Current form is outside its lineage graph.");
            var done = new bool[nodes.Count]; var ahead = new bool[nodes.Count];
            for (int at = nodes[current].Parent; at >= 0; at = nodes[at].Parent) done[at] = true;
            var stack = new Stack<int>(); stack.Push(current);
            while (stack.Count > 0) foreach (int c in children[stack.Pop()]) { ahead[c] = true; stack.Push(c); }
            var direct = new Dictionary<string, int>();
            for (int i = 0; i < choices.Count; i++)
                if (choices[i].Panel == EvolutionPanel.Branch && choices[i].Id != null && !choices[i].Id.StartsWith(HeritagePrefix, StringComparison.Ordinal)) direct[choices[i].Id] = i;
            int maxRank = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i]; n.Children = children[i].ToArray(); maxRank = Math.Max(maxRank, n.Rank); n.Final = n.Children.Length == 0 && i != 0;
                int choice; if (direct.TryGetValue(n.Id, out choice)) n.Choice = choice;
                n.State = i == current ? EvolutionNodeState.Current : done[i] ? EvolutionNodeState.Completed :
                    n.Choice >= 0 ? (choices[n.Choice].Available ? EvolutionNodeState.Available : EvolutionNodeState.Locked) :
                    ahead[i] ? EvolutionNodeState.Locked : EvolutionNodeState.Inaccessible;
            }
            return new EvolutionTree { Starter = Starter, Current = current, MaxRank = maxRank, Nodes = nodes.ToArray() };
        }

        static EvolutionTreeNode TreeNode(XElement form, int parent, int branch)
        {
            return new EvolutionTreeNode
            {
                Id = Catalog.S(form, "Id"), Name = Catalog.S(form, "Name"), Path = Catalog.S(form, "Path"), Alignment = Catalog.Alignment(form),
                Tile = Catalog.S(form, "Tile"), Color = Catalog.S(form, "Color"), Detail = Catalog.S(form, "Detail"),
                Rank = SafeRank(form), Parent = parent, Branch = branch, PathName = PathLabel(form)
            };
        }
        static string PathLabel(XElement form)
        {
            try { return QebDescriptions.Branch(form); } catch (Exception) { return Catalog.S(form, "Path"); }
        }

        // Inspection of any node of the owner's lineage (current, past, future or sealed). Requirement
        // status is advisory: the authoritative gate stays EvaluateEligibility at commit time. liveChecks: the
        // direct successor's checks ReadStatusPage already evaluated (EvolutionChoice.Requirements), so this
        // UI-thread call never re-runs the live gate; without them a direct successor gets advisory lines.
        internal EvolutionNodeDetail DescribeTreeNode(string id, string liveChecks = null)
        {
            var p = ParentObject; var form = Catalog.Form(id); var edge = Catalog.Edge(id);
            var previous = edge == null ? null : Catalog.Form(Catalog.S(edge, "From"));
            bool next = edge != null && Catalog.S(edge, "From") == FormId;
            // Forms on the owner's own route (ancestors and the current form) report their gates as DONE.
            bool reached = false, ahead = false;
            for (string at = FormId; at != null && !reached; ) { reached = at == id; var into = Catalog.Edge(at); at = into == null ? null : Catalog.S(into, "From"); }
            // Descendants of the current form can still be reached; anything else off the route is sealed.
            for (string at = id; at != null && !ahead && !reached; ) { var into = Catalog.Edge(at); at = into == null ? null : Catalog.S(into, "From"); ahead = at == FormId; }
            bool sealedNode = !reached && !ahead;
            string later = sealedNode ? "SEALED: " : "LATER: ";
            var detail = new EvolutionNodeDetail
            {
                Header = QebDescriptions.Branch(form) + "  /  " + Catalog.Alignment(form) + "  /  rank " + SafeRank(form) + "/5",
                Description = QebDescriptions.Text("form", id) + (Catalog.S(form, "Path") == "none" ? "" : "\n" + QebDescriptions.Text("branch", Catalog.S(form, "Path"))),
                Previous = previous == null ? null : Catalog.S(previous, "Name"),
                Anatomy = previous == null || Catalog.S(previous, "Body") == Catalog.S(form, "Body") ? null :
                    QebDescriptions.Body(Catalog.S(previous, "Body")) + " to " + QebDescriptions.Body(Catalog.S(form, "Body")),
                Domain = DomainText(form), Mastery = RetainedMasteryText(form, reached, next, sealedNode)
            };
            var lines = new List<string>();
            if (edge != null && next && !string.IsNullOrEmpty(liveChecks)) lines.AddRange(liveChecks.Split('\n'));
            else if (edge != null)
            {
                int need;
                string from = Catalog.S(previous, "Name");
                // MET/UNMET only for the next step; every other line is LATER (own route) or SEALED (abandoned).
                if (int.TryParse(Catalog.S(edge, "Level"), out need))
                    lines.Add(next ? (p.Stat("Level") >= need ? "MET: " : "UNMET: ") + "Level " + need + " (current " + p.Stat("Level") + ")" :
                        later + "Level " + need + " as " + from + (sealedNode ? "" : " (level returns to 1 after each evolution)"));
                string stat = Catalog.S(edge, "Stat");
                if (stat != "" && int.TryParse(Catalog.S(edge, "Minimum"), out need))
                {
                    var s = p.GetStat(stat); int now = s == null ? 0 : s.BaseValue;
                    lines.Add((next ? (now >= need ? "MET: " : "UNMET: ") : later) + stat + " " + need + " (base now " + now + ")");
                }
                string skill = Catalog.S(edge, "Skill");
                if (skill != "" && skill != "none") lines.Add((next ? (p.HasSkill(skill) ? "MET: " : "UNMET: ") : later) + "Learn " + skill);
                if (int.TryParse(Catalog.S(edge, "Core"), out need) && need > 0)
                    lines.Add((next ? "" : later) + "Core mutation " + (Catalog.S(edge, "CoreBasis") == "base" ? "base " : "") + "rank " + need + (next ? "" : " (in " + from + ")"));
                if (int.TryParse(Catalog.S(edge, "Organ"), out need) && need > 0 && Catalog.S(edge, "OrganId") != "")
                    lines.Add((next ? "" : later) + Catalog.S(Catalog.Mutation(Catalog.S(edge, "OrganId")), "Name") + " trained rank " + need);
                lines.Add((next ? "" : later) + "Rest safely for ten turns with an intact body and no active Dao Domain");
                // Reached forms: every gate was passed at its commit (live values may have changed since).
                if (reached)
                    for (int i = 0; i < lines.Count; i++)
                    {
                        string l = lines[i];
                        if (l.StartsWith("MET: ", StringComparison.Ordinal)) l = l.Substring(5);
                        else if (l.StartsWith("UNMET: ", StringComparison.Ordinal)) l = l.Substring(7);
                        else if (l.StartsWith("LATER: ", StringComparison.Ordinal)) l = l.Substring(7);
                        lines[i] = "DONE: " + l;
                    }
            }
            detail.Requirements = lines.ToArray();
            // v0.5.4: core attributes are reference values (the starter's creation values plus every planned permanent gain
            // along this route, i.e. a character who spent no attribute points); the change column is the shared plan of the
            // edge into this form. Other stats and HP keep their catalogue values.
            var stats = form.Elements("stat").ToArray();
            var plan = edge == null ? null : Progression.Plan(edge);
            var reference = ReferenceAttributes(id);
            var referencePrevious = previous == null ? null : ReferenceAttributes(Catalog.S(previous, "Id"));
            detail.Attributes = new string[stats.Length + 1, 4];
            for (int i = 0; i <= stats.Length; i++)
            {
                string name = i < stats.Length ? Catalog.S(stats[i], "Name") : "Maximum HP (base)";
                bool core = i < stats.Length && Progression.IsAttribute(name);
                int now = core ? reference[name] : i < stats.Length ? Catalog.N(stats[i], "Value") : Catalog.N(form, "HP"), before = now;
                if (previous != null) before = core ? referencePrevious[name] : i < stats.Length ? Catalog.N(previous.Elements("stat").First(x => Catalog.S(x, "Name") == name), "Value") : Catalog.N(previous, "HP");
                int delta = core && plan != null ? plan.GainOf(name) : now - before;
                bool main = plan != null && name == plan.Main;
                if (main) detail.MainRow = i;
                detail.Attributes[i, 0] = main ? name + " (main)" : name; detail.Attributes[i, 1] = previous == null ? "-" : before.ToString();
                detail.Attributes[i, 2] = now.ToString(); detail.Attributes[i, 3] = delta > 0 ? "+" + delta : delta.ToString();
            }
            detail.AttributeNote = plan == null ? "Starting attributes are fixed by the species." :
                "Evolving into this form permanently raises every core attribute; main attribute " + plan.Main + " +" + plan.GainOf(plan.Main) +
                ". Values are for a character who spent no attribute points; your own values include any points you spent.";
            var organs = new List<string>(); var kept = new List<string>();
            var had = previous == null ? new HashSet<string>() : new HashSet<string>(previous.Elements("mutation").Select(x => Catalog.S(x, "Id")));
            foreach (var m in form.Elements("mutation"))
            {
                string organId = Catalog.S(m, "Id"); var organ = QebAbilityData.Mutation(organId);
                if (had.Contains(organId)) { kept.Add(organ.GetAttribute("Name")); continue; }
                organs.Add("Gain " + organ.GetAttribute("Name") + TechniqueList(organ));
            }
            if (kept.Count > 0) organs.Add("Keeps: " + string.Join(", ", kept));
            detail.Organs = organs.ToArray();
            return detail;
        }

        static string TechniqueList(System.Xml.XmlElement organ)
        {
            string kind = organ.GetAttribute("Kind");
            var names = new List<string>();
            var mech = new List<string>();
            if (kind == "law")
            {
                var law = LawData.ForOrgan(organ.GetAttribute("Id"));
                if (law != null)
                    foreach (var t in law.Techniques)
                    {
                        if (t == null) continue;
                        names.Add(t.Name + " (stage " + t.Unlock + ")");
                        // M5-tree-aoe: mechanic rows (new lineages) state their real area and atom chain (QebMechOrgan).
                        if (t.MechError != null) mech.Add(t.Name + ": disabled (" + t.MechError + ")");
                        else if (t.Mech != null && (t.Slot == "s" || t.Slot == "p")) mech.Add(t.Name + ": " + QebMechOrgan.Describe(t.Mech, Math.Max(1, t.Unlock)));
                        else if (t.Mech != null && (t.Slot == "d" || t.Slot == "u")) mech.Add(t.Name + ": law riders each " + (t.Slot == "d" ? "beat" : "front") + ": " + QebMechOrgan.Riders(t.Mech) + ".");
                    }
            }
            else if (kind == "mech")
            {
                // Data-driven starter organs (QebMechOrgan starter mode): every row the organ grants, with its unlock.
                QebMechTech[] rows = null;
                try { rows = QebMechCatalog.ForOrgan(organ.GetAttribute("Id")); } catch (Exception error) { mech.Add("Techniques unavailable: " + error.Message); }
                if (rows != null)
                    foreach (var t in rows)
                    {
                        if (t == null) continue;
                        string tag = t.Passive ? "passive" : "";
                        if (t.Unlock > 0) tag += (tag.Length > 0 ? ", " : "") + "stage " + t.Unlock;
                        names.Add(t.Name + (tag.Length > 0 ? " (" + tag + ")" : ""));
                        mech.Add(t.Name + ": " + QebMechOrgan.Describe(t, Math.Max(0, t.Unlock)));
                    }
            }
            else if (kind == "cultivation")
            {
                var apex = QebApexData.Lineage(organ.GetAttribute("Lineage"));
                if (apex != null) foreach (var t in apex.Techniques) if (t != null) names.Add(t.Name + " (stage " + t.Unlock + ")");
            }
            else
            {
                string ability = organ.GetAttribute("Ability");
                if (ability != "" && ability != "none") names.Add(QebAbilityData.Ability(ability).GetAttribute("Name"));
            }
            if (names.Count == 0) return " (passive)";
            return "\n  Techniques: " + string.Join(", ", names) + (mech.Count == 0 ? "" : "\n  - " + string.Join("\n  - ", mech));
        }

        // Domain of the form's own route: its law profile (primary/ascension) or a cultivation organ it owns.
        static string DomainText(XElement form)
        {
            var law = LawData.Profile(Catalog.S(form, "Path"));
            if (law != null && law.Kind != "heritage")
                foreach (var t in law.Techniques)
                {
                    if (t == null || t.Slot != "d") continue;
                    // M5-tree-aoe (J-03 Domain preview): contract radii by tier (QebDomain.Radius), the law and its
                    // policy, the catalog effect text, and a mechanic row's per-beat riders. Nothing beyond the data.
                    var sb = new System.Text.StringBuilder(t.Name + " (" + law.Name + "; unlocks at stage " + t.Unlock + ")");
                    sb.Append("\nSovereign disc centred on you: radius ").Append(QebDomain.Radius(3, false)).Append(" at stage 3, ").Append(QebDomain.Radius(4, false))
                      .Append(" at stage 4, Enhanced radius ").Append(QebDomain.Radius(5, true)).Append(" at stage 5; ")
                      .Append(law.Follow ? "it moves with you" : "anchored where cast").Append(law.Pierce ? "; its law passes through walls" : "; creatures need line of sight from its centre")
                      .Append("; ").Append(QebDomain.PolicyName(law.Policy[2])).Append('.');
                    if (!string.IsNullOrEmpty(law.Primitive)) sb.Append("\nPattern: ").Append(law.Primitive).Append(" roles inside, base ground everywhere else.");
                    if (!string.IsNullOrEmpty(t.Effect)) sb.Append('\n').Append(t.Effect);
                    if (t.MechError != null) sb.Append("\n(this Domain's mechanic row is disabled: ").Append(t.MechError).Append(')');
                    else if (t.Mech != null) sb.Append("\nLaw riders each beat: ").Append(QebMechOrgan.Riders(t.Mech)).Append('.');
                    if (!string.IsNullOrEmpty(law.Enhanced)) sb.Append("\nEnhanced: ").Append(law.Enhanced);
                    return sb.ToString();
                }
            foreach (var m in form.Elements("mutation"))
            {
                var organ = QebAbilityData.Mutation(Catalog.S(m, "Id"));
                if (organ.GetAttribute("Kind") != "cultivation") continue;
                var apex = QebApexData.Lineage(organ.GetAttribute("Lineage"));
                if (apex == null || apex.Domain == null) continue;
                string text = apex.Domain.Name + " (" + organ.GetAttribute("Name") + "; unlocks at stage " + apex.Domain.Unlock + ")";
                try { text += "\n" + ApexLaw.For(apex.Key).Text("d"); } catch (Exception) { }
                return text;
            }
            return null;
        }

        // INTEGRATION POINT — retained mastery (Objective C, ARCHITECTURE §2.1, DL-03). Uses only the contract API
        // of Code/QebMastery.cs: Explain(BaseMutation) for reached forms (the live state), ProjectedAt/Cap for forms
        // still ahead (effective mastery never falls on evolution: what the next commit would carry, at native
        // rank 1, capped by that form's stage), Retained(GameObject, class) for organs this form would grant.
        // Read-only (none of these write). Null = nothing retained to show.
        string RetainedMasteryText(XElement form, bool reached, bool next, bool sealedNode)
        {
            var mutations = ParentObject.GetPart<Mutations>();
            var lines = new List<string>();
            int rank = SafeRank(form);
            foreach (var m in form.Elements("mutation"))
            {
                var organ = QebAbilityData.Mutation(Catalog.S(m, "Id"));
                string cls = organ.GetAttribute("Class");
                if (string.IsNullOrEmpty(cls)) continue;
                var live = mutations?.GetMutationByName(cls);
                if (live != null)
                {
                    if (reached) { lines.Add(organ.GetAttribute("Name") + ": " + QebMastery.Explain(live)); continue; }
                    int projected = QebMastery.ProjectedAt(live, rank);
                    lines.Add(organ.GetAttribute("Name") + ": " + (sealedNode ? "would carry effective mastery " : next ? "effective mastery " : "at least effective mastery ") +
                        projected + " at rank 1 " + (sealedNode ? "(branch sealed; " : next ? "after evolving (" : "when reached (") + "cap " + QebMastery.Cap(rank) + ")");
                }
                else
                {
                    int kept = QebMastery.Retained(ParentObject, cls);
                    if (kept > 1) lines.Add(organ.GetAttribute("Name") + ": " + (kept - 1) + " retained rank(s) apply when gained");
                }
            }
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        static string RankComparison(string now, string next)
        {
            // Unchanged active descriptions still document fixed passives and caps.
            return now == next ? next : "Current: " + now + "\nProjected: " + next;
        }

        // m5-fix (D3): a retained starter-mode QebMechOrgan, described from its catalog rows at the target stage
        // (the same QebMechOrgan.Describe text the organ's own description uses; locked rows carry their unlock stage).
        static string StarterPreview(string organId, int stage)
        {
            QebMechTech[] rows;
            try { rows = QebMechCatalog.ForOrgan(organId); }
            catch (Exception error) { return "Techniques unavailable: " + error.Message; }
            var lines = new List<string>();
            if (rows != null)
                foreach (var t in rows)
                    if (t != null) lines.Add((stage >= t.Unlock ? "" : "[stage " + t.Unlock + "] ") + t.Name + (t.Passive ? " (passive)" : "") + " - " + QebMechOrgan.Describe(t, Math.Max(0, stage)));
            return lines.Count == 0 ? "Fixed starter organ." : string.Join("\n", lines.ToArray());
        }

        // v0.5.4: edge == null compares the current form with itself (no change). Otherwise the change of each core
        // attribute is the shared permanent plan (Progression.Plan, the one Evolve applies); mainRow marks the main one.
        string[,] CompareAttributes(XElement current, XElement edge, out int mainRow)
        {
            var target = edge == null ? current : Catalog.Form(Catalog.S(edge, "To"));
            var plan = edge == null ? null : Progression.Plan(edge);
            var stats = target.Elements("stat").ToArray();
            var table = new string[stats.Length + 1, 4];
            mainRow = -1;
            for (int i = 0; i < stats.Length; i++)
            {
                string name = Catalog.S(stats[i], "Name");
                bool main = plan != null && name == plan.Main;
                if (main) mainRow = i;
                Fill(i, main ? name + " (main)" : name, ParentObject.GetStat(name).BaseValue,
                    plan == null ? 0 : Progression.IsAttribute(name) ? plan.GainOf(name) : AttributeDelta(current, stats[i]));
            }
            Fill(stats.Length, "Maximum HP (base)", ParentObject.GetStat("Hitpoints").BaseValue, edge == null ? 0 : HealthDelta(current, target));
            return table;

            void Fill(int row, string name, int before, int delta)
            {
                table[row, 0] = name;
                table[row, 1] = before.ToString();
                table[row, 2] = (before + delta).ToString();
                table[row, 3] = delta > 0 ? "+" + delta : delta.ToString();
            }
        }

        internal string ApplyStatusAction(string expectedForm, EvolutionPanel panel, string id)
        {
            if (!StatusPageAvailable() || FormId != expectedForm || busy || menuOpen)
                return "The player or form changed. Reopen Evolution to refresh.";
            menuOpen = true;
            try
            {
                if (panel == EvolutionPanel.Organ)
                {
                    if (!TrainingContext()) return "Training requires the living original form and its usual anatomy.";
                    if (!OwnedOrganIds().Contains(id)) return "This organ does not belong to your current form.";
                    var mutations = ParentObject.GetPart<Mutations>();
                    var descriptor = Catalog.Mutation(id);
                    var organ = mutations?.GetMutationByName(Catalog.S(descriptor, "Class"));
                    string result = TryTrainOrgan(mutations, organ);
                    return result == "" ? Catalog.S(descriptor, "Name") + " trained to effective rank " + organ.Level + "." : result;
                }
                if (panel == EvolutionPanel.Weapon)
                {
                    // v0.5.1: the same shipped operation as the Inventory -> Ctrl+E entry "Refine innate weapon".
                    string why;
                    if (!QebInnateWeapon.CanTemper(ParentObject, out why)) return "Tempering unavailable: " + why;
                    var weapon = QebInnateWeapon.For(ParentObject);
                    int cost = QebInnateWeapon.TemperCost(weapon.Tier);
                    if (!QebInnateWeapon.Temper(ParentObject)) return "Tempering canceled.";
                    return "Innate weapons tempered to " + QebInnateWeapon.Realms[weapon.Tier] + " (tier " + weapon.Tier + "). " + cost + " refinement spent.";
                }
                if (panel != EvolutionPanel.Branch) return "Choose an organ or evolution first.";
                if (id != null && id.StartsWith(HeritagePrefix, StringComparison.Ordinal))
                {
                    if (id.Substring(HeritagePrefix.Length) != HeritageOrgan()) return "This attunement is no longer available.";
                    string failure = Attune();
                    return failure == "" ? "Attuned " + Catalog.S(Catalog.Mutation(HeritageOrgan()), "Name") + "." : failure;
                }
                var edge = NextEdges().SingleOrDefault(node => Catalog.S(node, "To") == id);
                if (edge == null) return "This evolution is no longer available.";
                string reason = Gate(edge);
                if (reason != "") return "Evolution locked: " + reason;
                var destination = Catalog.Form(id);
                Evolve(destination);
                return "Evolved into " + Catalog.S(destination, "Name") + ".";
            }
            catch (Exception error)
            {
                return RecoveryError == "" ? error.Message : RecoveryError;
            }
            finally
            {
                menuOpen = false;
            }
        }
    }
}

