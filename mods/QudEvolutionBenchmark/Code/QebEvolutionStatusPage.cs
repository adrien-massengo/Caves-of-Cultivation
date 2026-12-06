using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Qud.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XRL;
using XRL.UI.Framework;
using XRL.World.Parts;
using Actor = XRL.World.GameObject;
using UIObject = UnityEngine.GameObject;

namespace QudEvolutionBenchmark
{
    public sealed partial class QebEvolutionStatusPage : MonoBehaviour, IStatusScreen
    {
        static readonly Color Ink = new Color32(218, 235, 226, 255);
        static readonly Color Muted = new Color32(163, 195, 184, 255);
        static readonly Color Accent = new Color32(122, 221, 199, 255);
        static readonly Color Warning = new Color32(246, 207, 123, 255);
        static readonly Color Surface = new Color32(10, 31, 32, 255);
        static readonly Color Inset = new Color32(16, 43, 44, 255);
        static readonly Color Focus = new Color32(40, 77, 73, 255);
        static readonly Color Hover = new Color32(31, 62, 60, 255);
        // v0.5.0 tree lanes and states (Objective J). Colour is never the only cue: every lane and state also
        // has a glyph and a frame shape (legend below the tree).
        static readonly Color HolyLane = new Color32(240, 206, 110, 255);
        static readonly Color DemonicLane = new Color32(214, 84, 96, 255);
        static readonly Color SealedInk = new Color32(96, 110, 108, 255);
        static readonly Color SealedDetail = new Color32(52, 62, 61, 255);
        static readonly float[] Zooms = { 1f, 1.5f, 2f, 3f };
        static readonly string[] ZoomNames = { "Zoom 1x", "Zoom 1.5x", "Zoom 2x", "Zoom 3x" };
        const string OverviewName = "Zoom: whole tree";
        const float MinOverview = .35f; // floor of the Fit overview scale (below 1x only when 1x cannot show the tree)
        const float TreeSplit = .58f, ColumnPitch = 150, RowPitch = 86, Margin = 28, FrameW = 44, FrameH = 58, TagH = 8;
        const int CollapseAbove = 3; // more first-rank branches than this: non-selected branches fold to their head
        // M5-tree-aoe (J-07): captions are 15 design px (R5 3.2 floor). The first-open view never starts below the zoom
        // step at which a caption is MinCaptionPx physical pixels tall (measured from the live viewport, so the native
        // UI scale, the sheet's extra scale and FitVisiblePage are all included). Fit still shows the whole tree.
        const float CaptionSize = 15, MinCaptionPx = 9f, LaneGutter = 76;
        static bool listPreferred; // session-only view preference (never saved)

        readonly List<Row> rows = new List<Row>();
        NavigationContext context;
        StatusScreensScreen parent;
        TMP_FontAsset font;
        TextMeshProUGUI title, identity, totals, feedback;
        Row action, cancel;
        RectTransform footer;
        const string ToggleCommand = "QebEvolutionTreeToggle", FitCommand = "QebEvolutionTreeFit", FocusCommand = "QebEvolutionTreeFocus", PreviewCommand = "QebEvolutionTreePreview";
        // v0.5.0 (H, J): in-tree preview of the evolution animation that leads INTO the selected form. Drawn on that
        // form's own tile from QebEvoAnim.Preview (pure catalog reads): nothing is drawn on the map, nothing commits.
        const int PreviewLoops = 3;
        int previewNode = -1, previewLength; string previewEdge, previewTile; char previewFg, previewDetail; float previewStart;
        ScrollRect navigationScroll, detailScroll;
        RectTransform navigationContent, detailContent;
        EvolutionSnapshot snapshot;
        Actor actor;
        int selection, generation;
        WeakReference<Actor> savedActor;
        string savedForm, savedChoice, notice;
        bool pending, review, actionFocused, fitted;
        int reviewFrame;
        // Pointer commit guard: the confirm button sits where "Review evolution" was, so a double-click's second
        // click must not commit. Clicks closer than this to opening the review are ignored (Windows default 500 ms).
        float reviewTime;
        const float ReviewClickGuard = .5f;
        Vector3 nativeScale;

        // Tree view (transient, rebuilt from the snapshot on every open/refresh; pooled views are reused).
        readonly List<NodeView> nodeViews = new List<NodeView>();
        readonly List<EdgeView> edgeViews = new List<EdgeView>();
        RectTransform treePane, treeViewport, treeContent, bandLayer, edgeLayer, nodeLayer, markLayer, treeCursor;
        TextMeshProUGUI zoomLabel, legend, hoverLine;
        // M5-tree-aoe (J-02): pooled path bands (one per first-rank branch, with the path/affinity name), Holy/Demonic
        // lane strips (one per ascension fork, tinted, with a lane word in the right gutter) and rank column headers.
        readonly List<Image> bandViews = new List<Image>(), laneViews = new List<Image>();
        readonly List<TextMeshProUGUI> bandLabels = new List<TextMeshProUGUI>(), laneTags = new List<TextMeshProUGUI>(), headerViews = new List<TextMeshProUGUI>();
        float[] bandLo, bandHi;
        int hovered = -1;
        static readonly Vector3[] cornerScratch = new Vector3[4];
        Row viewToggle, zoomIn, zoomOut, fitButton, focusButton;
        EvolutionTree tree;
        EvolutionNodeDetail[] details;
        float[] posX, posY, rowOf;
        int[] colOf, stackNode, stackChild;
        bool[] shown;
        string[] captions, badges; // per-refresh caption strings: plain / "YOU: " for current / folded "(+N)"
        int node = -1, zoomStep, contentRows, maxColumn;
        float overview; // > 0: Fit overview scale (< 1) replacing the discrete step; +/- return to the 1/1.5/2/3 steps
        bool treeMode, collapse, centrePending;
        string savedNode;

        public bool ActionPending => pending;
        public NavigationContext Context => context;

        public void Build()
        {
            Place((RectTransform)transform, Vector2.zero, Vector2.one, 0, 0, 0, 0);
            var root = GetComponentInParent<StatusScreensScreen>();
            font = root.Screens[1].GetComponentsInChildren<TextMeshProUGUI>(true)
                .Select(text => text.font).FirstOrDefault(asset => asset != null) ?? TMP_Settings.defaultFontAsset;

            var header = Panel("Current form", transform, Inset);
            Place(header, new Vector2(0, 1), Vector2.one, 10, -82, -10, -8);
            title = Text("Form name", header, "", 25, Accent);
            Place(title.rectTransform, new Vector2(0, 1), Vector2.one, 12, -34, -250, -4);
            viewToggle = MakeRow(header, () => { if (CanInteract() && !review) ToggleView(); });
            Place(viewToggle.Rect, new Vector2(1, 1), new Vector2(1, 1), -236, -40, -10, -8);
            identity = Text("Lineage and rank", header, "", 17, Ink);
            Place(identity.rectTransform, new Vector2(0, 1), Vector2.one, 12, -54, -12, -33);
            totals = Text("Level, HP and OMP", header, "", 17, Muted);
            Place(totals.rectTransform, new Vector2(0, 1), Vector2.one, 12, -73, -12, -52);

            navigationScroll = MakeScroll("Overview, evolutions and organs", transform, out navigationContent);
            Place((RectTransform)navigationScroll.transform, Vector2.zero, new Vector2(.31f, 1), 10, 12, -4, PaneTop);
            detailScroll = MakeScroll("Detail", transform, out detailContent);
            Place((RectTransform)detailScroll.transform, new Vector2(.31f, 0), Vector2.one, 4, 66, -10, PaneTop);
            BuildTreePane();
            BuildTabs(); // v0.5.1: Evolution / Natural Weapons / Organs

            footer = Panel("Actions", transform, Inset);
            Place(footer, new Vector2(.31f, 0), new Vector2(1, 0), 4, 12, -10, 60);
            feedback = Text("Action feedback", footer, "", 15, Ink);
            Place(feedback.rectTransform, Vector2.zero, new Vector2(.52f, 1), 10, 1, -2, -1);
            feedback.alignment = TextAlignmentOptions.MidlineLeft;
            ShrinkToFit(feedback, 15);
            cancel = MakeRow(footer, () => EndReview());
            Place(cancel.Rect, Vector2.zero, new Vector2(.33f, 1), 4, 4, -4, -4);
            action = MakeRow(footer, () => ActivatePrimary(true));
            Place(action.Rect, new Vector2(.52f, 0), Vector2.one, 2, 4, -4, -4);

            context = new NavigationContext("QEB Evolution")
            {
                buttonHandlers = new Dictionary<InputButtonTypes, Action>
                {
                    { InputButtonTypes.AcceptButton, Accept },
                    { InputButtonTypes.CancelButton, Back }
                },
                axisHandlers = new Dictionary<InputAxisTypes, Action>
                {
                    { InputAxisTypes.NavigationYAxis, Move },
                    { InputAxisTypes.NavigationXAxis, Sideways },
                    { InputAxisTypes.NavigationPageYAxis, Scroll },
                    { InputAxisTypes.NavigationVAxis, ZoomAxis }
                },
                // Mod commands (Commands.xml, Layer StatusScreens). Never NavigationPageXAxis: the root uses it for tabs.
                commandHandlers = new Dictionary<string, Action>
                {
                    { ToggleCommand, () => RunCommand(ToggleCommand, true) },
                    { FitCommand, () => RunCommand(FitCommand, true) },
                    { FocusCommand, () => RunCommand(FocusCommand, true) },
                    { PreviewCommand, () => RunCommand(PreviewCommand, true) },
                    { SectionCommands[0], () => RunCommand(SectionCommands[0], true) },
                    { SectionCommands[1], () => RunCommand(SectionCommands[1], true) },
                    { SectionCommands[2], () => RunCommand(SectionCommands[2], true) }
                },
                menuOptionDescriptions = new List<MenuOption>
                {
                    new MenuOption { InputCommand = "NavigationXYAxis", Description = "Select / scroll", disabled = true },
                    new MenuOption { InputCommand = "Accept", Description = "Select", disabled = true },
                    new MenuOption { InputCommand = "Cancel", Description = "Back", disabled = true },
                    new MenuOption { InputCommand = SectionCommands[0], Description = "Evolution" },
                    new MenuOption { InputCommand = SectionCommands[1], Description = "Weapons" },
                    new MenuOption { InputCommand = SectionCommands[2], Description = "Organs" },
                    new MenuOption { InputCommand = ToggleCommand, Description = "Tree / list" },
                    new MenuOption { InputCommand = FitCommand, Description = "Fit tree" },
                    new MenuOption { InputCommand = FocusCommand, Description = "Current form" },
                    new MenuOption { InputCommand = PreviewCommand, Description = "Preview evolution" },
                    new MenuOption { InputCommand = "V Positive", Description = "Zoom in", disabled = true },
                    new MenuOption { InputCommand = "V Negative", Description = "Zoom out", disabled = true }
                }
            };
        }

        public NavigationContext ShowScreen(Actor current, StatusScreensScreen root)
        {
            parent = root;
            actor = current;
            gameObject.SetActive(true);
            Refresh();
            FitVisiblePage();
            return context;
        }

        // keepView: an in-page refresh after an action on the same form keeps the user's zoom and pan.
        void Refresh(bool keepView = false)
        {
            snapshot = null;
            if (actor != null && ReferenceEquals(The.Player, actor) && ReferenceEquals(StatusScreensScreen.GO, actor))
            {
                try { snapshot = actor.GetPart<QebEvolutionPart>()?.ReadStatusPage(); }
                catch (Exception error) { MetricsManager.LogWarning("QEB Evolution details: " + error.Message); }
            }
            selection = 0;
            bool same = snapshot != null && savedActor != null && savedActor.TryGetTarget(out var previousActor) &&
                ReferenceEquals(previousActor, actor) && savedForm == snapshot.FormId;
            if (same)
            {
                int previous = snapshot.Choices.ToList().FindIndex(choice => ChoiceKey(choice) == savedChoice);
                if (previous >= 0) selection = previous;
            }
            ClampSelectionToSection();
            BuildTree(same ? savedNode : null, keepView && same);
            review = actionFocused = false;
            title.text = snapshot?.Name ?? "Evolution unavailable";
            identity.text = snapshot == null ? "" : snapshot.Lineage + " lineage  /  " + snapshot.Branch + "  /  Rank " + snapshot.Rank + "/5";
            totals.text = snapshot == null ? "" : "Level " + snapshot.Level + "    HP " + snapshot.Health + "    OMP " + snapshot.Points +
                (snapshot.WeaponLine == null ? "" : "    " + snapshot.WeaponLine);
            BuildRows();
            navigationScroll.verticalNormalizedPosition = 1;
            ApplyMode();
            PaintDetail();
            KeepRowVisible();
        }

        static string ChoiceKey(EvolutionChoice choice) => choice.Panel + ":" + choice.Id;
        // List: the selected row. Tree: the actionable choice behind the selected node (direct successors only);
        // every other node is inspection-only and yields no action.
        EvolutionChoice Choice => snapshot == null ? null : !treeMode ? snapshot.Choices[selection] :
            TreeNode != null && TreeNode.Choice >= 0 && TreeNode.Choice < snapshot.Choices.Count ? snapshot.Choices[TreeNode.Choice] : null;
        EvolutionTreeNode TreeNode => tree == null || node < 0 || node >= tree.Nodes.Length ? null : tree.Nodes[node];

        void BuildRows()
        {
            Clear(navigationContent);
            rows.Clear();
            rowChoice.Clear();
            if (snapshot == null) return;

            EvolutionPanel? last = null;
            for (int i = 0; i < snapshot.Choices.Count; i++)
            {
                var choice = snapshot.Choices[i];
                if (!InSection(choice)) continue; // v0.5.1: each section lists only its own rows
                if (choice.Panel != last)
                {
                    if (choice.Panel == EvolutionPanel.Organ && last == EvolutionPanel.Overview)
                        Section(navigationContent, "Evolution complete");
                    Section(navigationContent, choice.Panel == EvolutionPanel.Branch ? "Next forms" :
                        choice.Panel == EvolutionPanel.Organ ? "Owned organs" :
                        choice.Panel == EvolutionPanel.Weapon ? "Innate weapons" : "Overview");
                    last = choice.Panel;
                }
                int index = i;
                var row = MakeRow(navigationContent, () =>
                {
                    if (CanInteract() && !review) Select(index);
                });
                row.Rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 58;
                if (section != PageSection.Evolution) AddRowIcon(row, choice.Icon);
                rows.Add(row);
                rowChoice.Add(i);
            }
        }

        void PaintFocus()
        {
            if (treeMode) PaintTreeFocus();
            else
            {
            for (int r = 0; r < rows.Count; r++)
            {
                int i = rowChoice[r];
                var item = snapshot.Choices[i];
                bool focused = !review && !actionFocused && i == selection;
                string line = item.Summary;
                if (item.Panel == EvolutionPanel.Branch) line += " / " + item.Status;
                rows[r].Paint(item.Name + "\n" + line, focused, false);
            }
            // v0.4.0: long branch labels can wrap to three lines; grow a row to its text (minimum the original 58).
            // v0.5.1: lay the list out first. Freshly built rows still had their default 100 px width here, so the
            // first paint measured the text against a sliver and stretched every row to several times its height.
            LayoutRebuilder.ForceRebuildLayoutImmediate(navigationContent);
            bool grown = false;
            foreach (var r in rows)
            {
                float w = r.Label.rectTransform.rect.width; if (w <= 0) continue;
                float need = Mathf.Max(58f, Mathf.Ceil(r.Label.GetPreferredValues(r.Label.text, w, 0).y) + 6f);
                var size = r.Rect.GetComponent<LayoutElement>();
                if (size != null && Mathf.Abs(size.preferredHeight - need) > 0.5f) { size.preferredHeight = need; grown = true; }
            }
            if (grown) LayoutRebuilder.ForceRebuildLayoutImmediate(navigationContent);
            }
            bool available = Choice?.Available == true;
            action.Rect.gameObject.SetActive(available);
            bool attune = Choice?.Id != null && Choice.Id.StartsWith(XRL.World.Parts.QebEvolutionPart.HeritagePrefix, StringComparison.Ordinal);
            action.Paint(review ? (attune ? Choice.Name : "Become " + Choice.Name) : Choice?.Panel == EvolutionPanel.Branch ?
                "Review evolution" : Choice?.Action ?? "Train / 1 OMP", actionFocused, review);
            cancel.Rect.gameObject.SetActive(review);
            cancel.Paint("Cancel", review && !actionFocused, false);
            feedback.gameObject.SetActive(!review);
            // D4: with no action button shown the hint takes the whole footer instead of wrapping in its left half.
            feedback.rectTransform.anchorMax = new Vector2(available ? .52f : 1f, 1);
            bool training = !treeMode && Choice?.Training != null;
            feedback.text = !string.IsNullOrEmpty(notice) ? notice : training && !available ?
                (string.IsNullOrEmpty(Choice.Blockers) ? "Not available yet: " + Choice.Status : "Not yet: " + Choice.Blockers) : available ?
                (actionFocused ? "Select again to continue." : training ? "Select, then select again (or click the button) to " +
                    (Choice.Panel == EvolutionPanel.Weapon ? "temper." : "train.") : treeMode ? "Select to focus the review action. Committing always asks to confirm." :
                    "Select to focus action. Use sideways navigation to scroll.") :
                treeMode ? "Arrows move between forms (past the last one they pan). +/- zoom, drag to pan. Inspecting never commits." :
                snapshot?.TreeError != null ? "Tree view unavailable: " + snapshot.TreeError :
                "Use sideways navigation or the mouse wheel to scroll.";
        }

        void PaintDetail()
        {
            Clear(detailContent);
            var choice = Choice;
            if (snapshot == null || (choice == null && !treeMode))
                AddText("Close this menu and try Inventory -> Ctrl+E from your original Monster body.");
            else if (review && choice != null)
                PaintReview(choice);
            else if (treeMode)
                PaintTreeNode();
            else if (choice.Panel == EvolutionPanel.Branch)
                PaintBranch(choice);
            else if (choice.Training != null)
                PaintTraining(choice); // v0.5.1: organs and innate weapons share one structured detail
            else if (choice.Panel == EvolutionPanel.Organ)
                PaintOrgan(choice);
            else
                PaintOverview();
            PaintFocus();
            LayoutRebuilder.ForceRebuildLayoutImmediate(detailContent);
            detailScroll.verticalNormalizedPosition = 1;
        }

        void PaintOverview()
        {
            AddText("Current form", 23, Accent);
            AddText(snapshot.Description);
            Section(detailContent, "Base attributes");
            PaintAttributes(Choice.Attributes, false);
            Section(detailContent, "Anatomy and capabilities");
            AddText(snapshot.Anatomy);
            AddText(snapshot.Capabilities);
            Section(detailContent, "Evolution and organ training");
            AddText(snapshot.Choices.Any(c => c.Panel == EvolutionPanel.Branch) ?
                "Select a next form to compare it. Select an owned organ to see its effect and training cost." :
                "This form has reached the end of its evolution path. Owned organs can still be trained.");
            AddText("Training: the Organs section " + KeyHint(SectionCommands[2]) + " spends OMP on owned organs; the Natural Weapons section " +
                KeyHint(SectionCommands[1]) + " tempers your innate weapons with refinement.");
            AddText("Recovery menu: Inventory -> Ctrl+E.");
        }

        void PaintBranch(EvolutionChoice choice)
        {
            AddText(choice.Name, 23, Accent);
            AddText(choice.Summary + "  /  " + choice.Status, 18, choice.Available ? Accent : Warning);
            if (!choice.Available) AddText("Needed / " + choice.Blockers, 17, Warning);
            AddText(choice.Description);
            AddText(choice.Commitment, 17, Warning);
            Section(detailContent, "Requirements");
            // v0.5.4: the required character level and every remaining requirement first, then each live check.
            if (choice.LevelLine != null) AddText(choice.LevelLine, 18, choice.LevelLine.EndsWith("met)", StringComparison.Ordinal) ? Accent : Warning);
            if (choice.Remaining != null) AddText(choice.Remaining, 17, choice.Available ? Accent : Warning);
            foreach (string line in choice.Requirements.Split('\n'))
                AddText(line, 17, line.StartsWith("UNMET", StringComparison.Ordinal) ? Warning : Ink);
            PaintChanges(choice);
        }

        void PaintOrgan(EvolutionChoice choice)
        {
            AddText(choice.Name, 23, Accent);
            AddText(choice.Status, 18, choice.Available ? Accent : Warning);
            AddText(snapshot.Points + " OMP available. " + choice.Requirements, 17, Muted);
            AddText(choice.Description);
            foreach (string change in choice.OrganChanges) AddText(change);
        }

        void PaintReview(EvolutionChoice choice)
        {
            if (choice.Id != null && choice.Id.StartsWith(XRL.World.Parts.QebEvolutionPart.HeritagePrefix, StringComparison.Ordinal))
            {
                AddText("Heritage attunement", 23, Warning);
                AddText(choice.Commitment, 18, Warning);
                AddText("Level, XP, OMP and mutation ranks are unchanged. Attunement spends one action.");
                PaintChanges(choice);
                return;
            }
            AddText("Permanent evolution", 23, Warning);
            AddText(snapshot.Name + " -> " + choice.Name + "  /  " + choice.Summary, 19, Ink);
            AddText(choice.Commitment, 18, Warning);
            if (choice.LevelLine != null) AddText(choice.LevelLine + "  /  " + (choice.Remaining ?? ""), 17, choice.Available ? Accent : Warning);
            Section(detailContent, "Reset and spent");
            AddText("Level " + snapshot.Level + " -> 1     XP " + snapshot.XP + " -> 0     OMP " + snapshot.Points + " -> 0\n" +
                "All mutation ranks reset to 1. Evolution spends one action.");
            Section(detailContent, "Preserved");
            AddText("Skills, inventory, equipment, identity and earned rewards stay. Wounds carry forward. " +
                "Retained abilities keep their cooldowns. New abilities start on cooldown.");
            PaintChanges(choice);
        }

        void PaintChanges(EvolutionChoice choice)
        {
            // v0.5.4: the permanent attribute gains of this evolution (the shared plan Evolve applies), main row highlighted.
            Section(detailContent, "Permanent attribute gains");
            if (choice.MainAttribute != null)
                AddText("Main attribute: " + choice.MainAttribute + " (highlighted) rises the most; every other core attribute rises too. " +
                    "Base values; kept through the level and mutation resets.", 17, Warning);
            PaintAttributes(choice.Attributes, true, mainRow: choice.MainRow);
            if (choice.Anatomy != null) AddText("Anatomy: " + choice.Anatomy);
            Section(detailContent, "Organs and abilities");
            foreach (string change in choice.OrganChanges) AddText(change);
        }

        void PaintAttributes(string[,] stats, bool compare, string from = "Current", string to = "Next", int mainRow = -1)
        {
            if (compare) AttributeRow("", from, to, "Change");
            for (int i = 0; i < stats.GetLength(0); i++)
                AttributeRow(stats[i, 0], stats[i, 1], compare ? stats[i, 2] : "", compare ? stats[i, 3] : "", i == mainRow);
        }

        // v0.5.4: main = the destination's main attribute: the whole row is gold and bold, its name already says "(main)".
        void AttributeRow(string name, string current, string next, string delta, bool main = false)
        {
            var line = Rect("Attributes", detailContent);
            var layout = line.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            var cells = new[] { name, current, next, delta };
            for (int i = 0; i < cells.Length; i++)
            {
                var text = Text("Value", line, cells[i], 17, main ? Warning : i == 3 && delta != "0" ? Accent : Ink);
                if (main) text.fontStyle = FontStyles.Bold;
                text.alignment = i == 0 ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
                var width = text.gameObject.AddComponent<LayoutElement>();
                width.minWidth = 0;
                width.preferredWidth = 0;
                width.flexibleWidth = i == 0 ? 2.2f : 1;
            }
        }

        bool CanInteract()
        {
            return gameObject.activeInHierarchy && parent != null && parent.Visible && context.IsActive(false) && !pending;
        }

        void Select(int index)
        {
            if (index == selection && !actionFocused) return;
            selection = index;
            actionFocused = false;
            savedActor = new WeakReference<Actor>(actor);
            savedForm = snapshot.FormId;
            savedChoice = ChoiceKey(Choice);
            notice = null;
            PaintDetail();
            KeepRowVisible();
        }

        void Move()
        {
            var input = context.currentEvent;
            input.Handle();
            if (!CanInteract() || snapshot == null || input.axisValue.GetValueOrDefault() == 0) return;
            int step = input.axisValue > 0 ? 1 : -1;
            if (review)
            {
                actionFocused = step > 0;
                PaintFocus();
                return;
            }
            if (treeMode) { MoveVertical(step); return; }
            if (rows.Count == 0) return;
            int at = Mathf.Max(0, rowChoice.IndexOf(selection));
            int next = rowChoice[Mathf.Clamp(at + (actionFocused && step < 0 ? 0 : step), 0, rows.Count - 1)];
            if (next != selection || actionFocused) Select(next);
        }

        void Scroll()
        {
            var input = context.currentEvent;
            input.Handle();
            if (!CanInteract() || input.axisValue.GetValueOrDefault() == 0) return;
            ScrollBy(detailScroll, -Mathf.Sign(input.axisValue.GetValueOrDefault()) * .78f);
        }

        void LateUpdate()
        {
            // First frame after an open or a new form: the viewport rect is final, so fit and centre once (no per-frame
            // work after). Refreshes that keep the view, and later Tree/List toggles, never set centrePending.
            if (centrePending && treeMode && treeViewport.rect.width > 1) { centrePending = false; overview = 0; zoomStep = OpeningStep(); ApplyZoom(); CentreOn(node); }
            if (previewNode >= 0) TickPreview();
            // Qud routes clicks to UI controls, but this status shell can omit
            // ScrollRect wheel events. Read the native wheel only over our panes.
            float wheel = Input.mouseScrollDelta.y;
            if (wheel == 0 || !XRL.UI.Options.MouseInput || !CanInteract()) return;
            var camera = parent.canvas.worldCamera;
            Vector2 pointer = Input.mousePosition;
            if (treeMode && RectTransformUtility.RectangleContainsScreenPoint(treeViewport, pointer, camera))
            {
                Vector2 local;
                if (!review && RectTransformUtility.ScreenPointToLocalPointInRectangle(treeViewport, pointer, camera, out local))
                    ZoomAbout(wheel > 0 ? 1 : -1, local.x - treeViewport.rect.xMin, local.y - treeViewport.rect.yMax);
            }
            else if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)detailScroll.transform, pointer, camera))
                ScrollBy(detailScroll, wheel * .18f);
            else if (!treeMode && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)navigationScroll.transform, pointer, camera))
                ScrollBy(navigationScroll, wheel * .18f);
        }

        static void ScrollBy(ScrollRect scroll, float pages)
        {
            float height = scroll.viewport.rect.height;
            float range = scroll.content.rect.height - height;
            if (range > 0)
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + pages * height / range);
        }

        void Accept()
        {
            context.currentEvent?.Handle();
            if (treeMode && !review && Choice == null && CanInteract()) { EnsureVisible(node); return; } // inspection-only node
            if (!CanInteract() || Choice == null) return;
            if (review)
            {
                if (actionFocused) ActivatePrimary(false);
                else if (Time.frameCount != reviewFrame) EndReview();
                return;
            }
            if (actionFocused) ActivatePrimary(false);
            else if (Choice.Available)
            {
                actionFocused = true;
                PaintFocus();
            }
        }

        void Back()
        {
            if (!review && !actionFocused && !pending) return; // Native Exit.
            context.currentEvent?.Handle();
            if (!CanInteract()) return;
            if (review) EndReview();
            else
            {
                actionFocused = false;
                PaintFocus();
            }
        }

        void EndReview()
        {
            if (!CanInteract()) return;
            review = false;
            actionFocused = false;
            PaintDetail();
        }

        void ActivatePrimary(bool mouse)
        {
            if (!CanInteract() || Choice?.Available != true) return;
            if (Choice.Panel == EvolutionPanel.Branch && !review)
            {
                review = true;
                actionFocused = false;
                reviewFrame = Time.frameCount;
                reviewTime = Time.unscaledTime;
                PaintDetail();
                return;
            }
            // Only a distinct, freshly pressed Accept can commit; pointer clicks also require a fresh click on the
            // relabelled confirm button at least ReviewClickGuard after the review opened (no double-click commit).
            if (review && (Time.frameCount == reviewFrame ||
                (mouse && Time.unscaledTime - reviewTime < ReviewClickGuard) ||
                (!mouse && !ControlManager.GetButtonPressedThisFrame("Accept")))) return;
            Apply(Choice);
        }

        async void Apply(EvolutionChoice choice)
        {
            var expectedActor = actor;
            string expectedForm = snapshot.FormId;
            int request = generation;
            pending = true;
            action.Rect.gameObject.SetActive(false);
            string result = "The player changed. Reopen Evolution to refresh.";
            try
            {
                // Use the Action overload, which releases and restores native UIHold.
                await APIDispatch.RunAndWaitAsync(() =>
                {
                    if (ReferenceEquals(The.Player, expectedActor) && ReferenceEquals(StatusScreensScreen.GO, expectedActor))
                        result = expectedActor.GetPart<QebEvolutionPart>()?.ApplyStatusAction(expectedForm, choice.Panel, choice.Id) ?? result;
                });
            }
            catch (Exception error)
            {
                MetricsManager.LogWarning("QEB Evolution action dispatch: " + error.Message);
                result = "Evolution action interrupted. Close this menu and reopen it to check your current form.";
            }
            if (this == null || request != generation) return;
            pending = false;
            if (gameObject.activeInHierarchy)
            {
                notice = result;
                Refresh(true);
            }
        }

        void KeepRowVisible()
        {
            int shownRow = rowChoice.IndexOf(selection);
            if (rows.Count == 0 || shownRow < 0) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(navigationContent);
            float range = navigationContent.rect.height - navigationScroll.viewport.rect.height;
            if (range <= 0) return;
            var row = rows[shownRow].Rect;
            float top = -row.anchoredPosition.y - row.rect.height * row.pivot.y;
            float viewportTop = (1 - navigationScroll.verticalNormalizedPosition) * range;
            float offset = Mathf.Clamp(viewportTop, top + row.rect.height - navigationScroll.viewport.rect.height, top);
            navigationScroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(offset / range);
        }

        ScrollRect MakeScroll(string name, Transform owner, out RectTransform content)
        {
            var box = Panel(name, owner, Surface);
            var clip = Panel("Viewport", box, Surface);
            Place(clip, Vector2.zero, Vector2.one, 0, 0, -13, 0);
            clip.gameObject.AddComponent<RectMask2D>();
            content = Rect("Contents", clip);
            Place(content, new Vector2(0, 1), Vector2.one, 0, 0, 0, 0);
            content.pivot = new Vector2(.5f, 1);
            var group = content.gameObject.AddComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(10, 10, 8, 10);
            group.spacing = 6;
            group.childControlHeight = true;
            group.childControlWidth = true;
            group.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var bar = Panel("Scroll bar", box, Inset);
            Place(bar, new Vector2(1, 0), Vector2.one, -11, 2, -2, -2);
            var track = Rect("Sliding area", bar);
            Place(track, Vector2.zero, Vector2.one, 0, 1, 0, -1);
            var handle = Panel("Scroll handle", track, Muted);
            Place(handle, Vector2.zero, Vector2.one, 1, 0, -1, 0);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            var scroll = box.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = clip;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.inertia = false;
            scroll.scrollSensitivity = 0;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        // ---------------- v0.5.0 evolution tree view (Objective J; ARCHITECTURE 2.8, DL-10, R5 3.2) ----------------
        // The layout is generated from snapshot.Tree (itself generated from the catalog graph, never a named
        // lineage) once per open/refresh. Selection repaints the cursor and, only when branches are folded,
        // re-positions the pooled views. No per-frame work besides the existing wheel check. Inspection never
        // commits: an actionable node feeds the unchanged review -> confirm -> ApplyStatusAction flow.

        sealed class NodeView
        {
            public RectTransform Rect, Gap, Ring, Fill;
            public Image Border, GapImage, RingImage, FillImage, Icon;
            public UIThreeColorProperties Tile;
            public TextMeshProUGUI State, Lane, Caption, Final;
            public CanvasGroup Group;
        }

        sealed class EdgeView
        {
            public RectTransform Line, Mark;
            public Image Image;
        }

        void BuildTreePane()
        {
            treePane = Panel("Evolution tree", transform, Surface);
            Place(treePane, Vector2.zero, new Vector2(TreeSplit, 1), 10, 12, -4, PaneTop);
            zoomOut = MakeRow(treePane, () => { if (CanInteract() && !review) ZoomBy(-1); });
            Place(zoomOut.Rect, new Vector2(0, 1), new Vector2(0, 1), 6, -36, 52, -6);
            zoomIn = MakeRow(treePane, () => { if (CanInteract() && !review) ZoomBy(1); });
            Place(zoomIn.Rect, new Vector2(0, 1), new Vector2(0, 1), 56, -36, 102, -6);
            zoomLabel = Text("Zoom", treePane, ZoomNames[0], 15, Muted);
            Place(zoomLabel.rectTransform, new Vector2(0, 1), new Vector2(0, 1), 110, -36, 220, -6);
            zoomLabel.alignment = TextAlignmentOptions.MidlineLeft;
            fitButton = MakeRow(treePane, () => RunCommand(FitCommand, false));
            Place(fitButton.Rect, new Vector2(1, 1), new Vector2(1, 1), -330, -36, -176, -6);
            focusButton = MakeRow(treePane, () => RunCommand(FocusCommand, false));
            Place(focusButton.Rect, new Vector2(1, 1), new Vector2(1, 1), -172, -36, -6, -6);
            zoomOut.Paint("-", false, false);
            zoomIn.Paint("+", false, false);
            fitButton.Label.fontSize = focusButton.Label.fontSize = 15; // labels (with live key hints) are painted in ApplyMode
            // D4: a rebound key can have a long name; these labels shrink to their frame instead of spilling out of it.
            ShrinkToFit(fitButton.Label, 15); ShrinkToFit(focusButton.Label, 15); ShrinkToFit(viewToggle.Label, 17);

            treeViewport = Panel("Tree viewport", treePane, Inset); // raycast target: a drag anywhere on it pans
            Place(treeViewport, Vector2.zero, Vector2.one, 6, 48, -6, -40);
            treeViewport.gameObject.AddComponent<RectMask2D>();
            treeViewport.gameObject.AddComponent<QebTreeDragSurface>().Page = this;
            treeContent = Layer("Tree contents", treeViewport);
            bandLayer = Layer("Path bands and lanes", treeContent); // drawn first: behind edges and forms
            edgeLayer = Layer("Edges", treeContent);
            treeCursor = Panel("Selection", treeContent, new Color(1, 1, 1, .10f));
            treeCursor.anchorMin = treeCursor.anchorMax = new Vector2(0, 1);
            treeCursor.sizeDelta = new Vector2(FrameW + 14, FrameH + 14);
            treeCursor.GetComponent<Image>().raycastTarget = false;
            var ring = treeCursor.gameObject.AddComponent<Outline>();
            ring.effectColor = Ink;
            ring.effectDistance = new Vector2(2, 2);
            nodeLayer = Layer("Forms", treeContent);
            markLayer = Layer("Irreversible markers", treeContent);

            // Hover/selection summary (J-03 hover info): the form under the pointer, else the selected form.
            hoverLine = Text("Hover summary", treePane, "", 14, Ink);
            Place(hoverLine.rectTransform, new Vector2(0, 1), Vector2.one, 224, -36, -334, -6);
            hoverLine.alignment = TextAlignmentOptions.MidlineLeft;
            hoverLine.textWrappingMode = TextWrappingModes.NoWrap;
            hoverLine.overflowMode = TextOverflowModes.Ellipsis;

            legend = Text("Legend", treePane,
                "@ you (large)  + completed  > available now  # locked  x sealed (abandoned)  * final form  ! irreversible ascension\n" +
                "- primary: jade thin frame   ^ Holy: gold double frame, gold lane   v Demonic: crimson heavy frame, crimson lane", 14, Muted);
            Place(legend.rectTransform, Vector2.zero, new Vector2(1, 0), 8, 2, -8, 46);
            legend.alignment = TextAlignmentOptions.MidlineLeft;
            legend.enableAutoSizing = true; legend.fontSizeMin = 10; legend.fontSizeMax = 14; // narrow panes shrink, never clip
            treePane.gameObject.SetActive(false);
        }

        static RectTransform Layer(string name, Transform owner)
        {
            var rect = Rect(name, owner);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        static string KeyHint(string command)
        {
            try
            {
                string key = ControlManager.getCommandInputDescription(command, false);
                // D4: "Control+T" made the three tree buttons wrap past their frames; the short modifier fits one line.
                return string.IsNullOrEmpty(key) ? "" : "[" + ConsoleLib.Console.ColorUtility.StripFormatting(key).Replace("Control", "Ctrl") + "]";
            }
            catch (Exception) { return ""; }
        }

        NodeView MakeNode()
        {
            int slot = nodeViews.Count;
            var v = new NodeView();
            v.Rect = Panel("Form node", nodeLayer, Muted);
            v.Rect.anchorMin = v.Rect.anchorMax = new Vector2(0, 1);
            v.Rect.sizeDelta = new Vector2(FrameW, FrameH);
            v.Border = v.Rect.GetComponent<Image>();
            var button = v.Rect.gameObject.AddComponent<Button>();
            button.targetGraphic = v.Border;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => ClickNode(slot));
            v.Gap = Panel("Frame gap", v.Rect, Inset);
            v.Ring = Panel("Frame ring", v.Rect, Muted);
            v.Fill = Panel("Frame fill", v.Rect, Inset);
            v.GapImage = v.Gap.GetComponent<Image>();
            v.RingImage = v.Ring.GetComponent<Image>();
            v.FillImage = v.Fill.GetComponent<Image>();
            v.GapImage.raycastTarget = v.RingImage.raycastTarget = v.FillImage.raycastTarget = false;
            var art = Rect("Form art", v.Rect);
            Place(art, new Vector2(.5f, .5f), new Vector2(.5f, .5f), -16, -24, 16, 24);
            v.Icon = art.gameObject.AddComponent<Image>();
            v.Icon.raycastTarget = false;
            v.Icon.preserveAspect = true;
            // Native 3-colour tile component (UIThreeColorProperties.cs, VERIFIED_LOCAL): colours the 16x24 form mask
            // exactly like native UI icons. One material instance per pooled view, reused across refreshes.
            v.Tile = art.gameObject.AddComponent<UIThreeColorProperties>();
            v.Tile.image = v.Icon;
            v.State = Text("State glyph", v.Rect, "", 15, Ink);
            Place(v.State.rectTransform, new Vector2(0, 1), new Vector2(0, 1), -18, -18, -2, 0);
            v.State.alignment = TextAlignmentOptions.TopRight;
            v.Lane = Text("Lane glyph", v.Rect, "", 15, Ink);
            Place(v.Lane.rectTransform, new Vector2(1, 1), new Vector2(1, 1), 2, -18, 18, 0);
            v.Lane.alignment = TextAlignmentOptions.TopLeft;
            v.Final = Text("Final form glyph", v.Rect, "*", 15, Warning);
            Place(v.Final.rectTransform, new Vector2(1, 0), new Vector2(1, 0), 2, 0, 18, 18);
            v.Final.alignment = TextAlignmentOptions.BottomLeft;
            // Pointer hover shows a one-line summary without selecting (inspection stays click/keyboard driven). A
            // dedicated enter/exit handler, not EventTrigger: EventTrigger implements every drag/scroll interface and
            // would stop a drag that starts on a node from bubbling to the viewport's pan surface.
            var hoverHandler = v.Rect.gameObject.AddComponent<QebTreeNodeHover>();
            hoverHandler.Page = this; hoverHandler.Slot = slot;
            v.Caption = Text("Form name", v.Rect, "", CaptionSize, Ink);
            // D5 (native run tree-a2): at 15 px the caption needs 18 px of height; in its former 17 px box the Ellipsis
            // overflow mode dropped the whole line, so no form name and no folded "(+N)" badge was ever drawn.
            Place(v.Caption.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), -ColumnPitch / 2 + 6, -23, ColumnPitch / 2 - 6, -2);
            v.Caption.alignment = TextAlignmentOptions.Top;
            v.Caption.textWrappingMode = TextWrappingModes.NoWrap;
            v.Caption.overflowMode = TextOverflowModes.Ellipsis;
            v.Group = v.Rect.gameObject.AddComponent<CanvasGroup>();
            nodeViews.Add(v);
            return v;
        }

        EdgeView MakeEdge()
        {
            var e = new EdgeView();
            e.Line = Panel("Edge", edgeLayer, Muted);
            e.Line.anchorMin = e.Line.anchorMax = new Vector2(0, 1);
            e.Image = e.Line.GetComponent<Image>();
            e.Image.raycastTarget = false;
            e.Mark = Panel("Irreversible", markLayer, new Color32(66, 38, 16, 255));
            e.Mark.anchorMin = e.Mark.anchorMax = new Vector2(0, 1);
            e.Mark.sizeDelta = new Vector2(16, 16);
            e.Mark.GetComponent<Image>().raycastTarget = false;
            var border = e.Mark.gameObject.AddComponent<Outline>();
            border.effectColor = Warning;
            border.effectDistance = new Vector2(1, 1);
            var bang = Text("Glyph", e.Mark, "!", 14, Warning);
            Place(bang.rectTransform, Vector2.zero, Vector2.one, 0, 0, 0, 0);
            bang.alignment = TextAlignmentOptions.Center;
            edgeViews.Add(e);
            return e;
        }

        void HideViews(int from)
        {
            for (int i = from; i < nodeViews.Count; i++) nodeViews[i].Rect.gameObject.SetActive(false);
            for (int i = from; i < edgeViews.Count; i++) { edgeViews[i].Line.gameObject.SetActive(false); edgeViews[i].Mark.gameObject.SetActive(false); }
            if (edgeViews.Count > 0) { edgeViews[0].Line.gameObject.SetActive(false); edgeViews[0].Mark.gameObject.SetActive(false); }
        }

        void BuildTree(string keep, bool keepView)
        {
            // Restore only a view the user already had this open (the first-open fit has run and the tree existed).
            StopPreview(false);   // the node views are repainted below
            bool restore = keepView && !centrePending && tree != null && treeContent != null;
            int keptStep = zoomStep; float keptOverview = overview; Vector2 keptPan = restore ? treeContent.anchoredPosition : Vector2.zero;
            tree = snapshot?.Tree;
            details = null;
            node = -1;
            centrePending = false;
            if (tree == null || tree.Nodes == null || tree.Nodes.Length == 0) { tree = null; treeMode = false; HideViews(0); return; }
            try
            {
                var nodes = tree.Nodes;
                int count = nodes.Length, heads = 0;
                details = new EvolutionNodeDetail[count];
                posX = new float[count]; posY = new float[count]; rowOf = new float[count];
                colOf = new int[count]; stackNode = new int[count]; stackChild = new int[count];
                shown = new bool[count]; captions = new string[count]; badges = new string[count];
                bandLo = new float[count]; bandHi = new float[count];
                hovered = -1;
                maxColumn = 0;
                for (int i = 0; i < count; i++)
                {
                    var n = nodes[i]; // breadth-first: a parent always precedes its children
                    colOf[i] = n.Parent < 0 ? Math.Max(0, n.Rank) : Math.Max(n.Rank, colOf[n.Parent] + 1);
                    maxColumn = Math.Max(maxColumn, colOf[i]);
                    if (n.Parent >= 0 && n.Branch == i) heads++;
                    stackChild[i] = 0;
                }
                for (int i = 0; i < count; i++) { int b = nodes[i].Branch; if (b >= 0 && b != i) stackChild[b]++; }
                for (int i = 0; i < count; i++)
                {
                    string name = ConsoleLib.Console.ColorUtility.StripFormatting(nodes[i].Name ?? nodes[i].Id);
                    captions[i] = i == tree.Current ? "YOU: " + name : name;
                    // Badge first (native run tree-c1): behind the name it was the part the caption's ellipsis cut off
                    // ("Ember-Hoof Faw..."), so a folded branch showed no count at all.
                    badges[i] = stackChild[i] > 0 ? "(+" + stackChild[i] + ") " + name : null;
                }
                collapse = heads > CollapseAbove;
                while (nodeViews.Count < count) MakeNode();
                while (edgeViews.Count < count) MakeEdge();
                HideViews(count);
                for (int i = 0; i < count; i++) PaintNodeView(i);
                node = tree.Current;
                if (keep != null) for (int i = 0; i < count; i++) if (nodes[i].Id == keep) { node = i; break; }
                treeMode = !listPreferred && section == PageSection.Evolution;
                LayoutTree();
                if (restore) { zoomStep = keptStep; overview = keptOverview; ApplyZoom(); SetPan(keptPan.x, keptPan.y); return; }
                zoomStep = 0; overview = 0;
                if (treeViewport.rect.width > 1) zoomStep = OpeningStep();
                ApplyZoom();
                if (treeViewport.rect.width > 1) CentreOn(node);
                centrePending = true; // first open (or a new form/actor): re-fit once the first frame has final rects
            }
            catch (Exception error)
            {
                MetricsManager.LogWarning("QEB Evolution tree view unavailable; list kept: " + error.Message);
                snapshot.TreeError = error.Message;
                tree = null;
                treeMode = false;
                HideViews(0);
            }
        }

        static string StateGlyph(EvolutionNodeState state)
        {
            switch (state)
            {
                case EvolutionNodeState.Current: return "@";
                case EvolutionNodeState.Completed: return "+";
                case EvolutionNodeState.Available: return ">";
                case EvolutionNodeState.Locked: return "#";
                default: return "x";
            }
        }

        static string StateText(EvolutionNodeState state)
        {
            switch (state)
            {
                case EvolutionNodeState.Current: return "@ Current form";
                case EvolutionNodeState.Completed: return "+ Completed: on your route";
                case EvolutionNodeState.Available: return "> Available now";
                case EvolutionNodeState.Locked: return "# Locked";
                default: return "x Sealed: your route abandoned this branch";
            }
        }

        static Color LaneColor(EvolutionTreeNode n) => n.Alignment == "Holy" ? HolyLane : n.Alignment == "Demonic" ? DemonicLane : Accent;

        static Color EdgeColor(EvolutionTreeNode n)
        {
            if (n.State == EvolutionNodeState.Inaccessible) return new Color(SealedInk.r, SealedInk.g, SealedInk.b, .45f);
            if (n.State == EvolutionNodeState.Current || n.State == EvolutionNodeState.Completed) return Ink;
            var c = LaneColor(n);
            if (n.State == EvolutionNodeState.Locked) c.a = .6f;
            return c;
        }

        static void InsetBy(RectTransform rect, float by) => Place(rect, Vector2.zero, Vector2.one, by, by, -by, -by);

        // Static per refresh: lane frame, state fill/glyphs and form art. Only the cursor changes on selection.
        void PaintNodeView(int i)
        {
            var n = tree.Nodes[i];
            var v = nodeViews[i];
            v.Rect.gameObject.SetActive(true);
            bool current = n.State == EvolutionNodeState.Current, sealedNode = n.State == EvolutionNodeState.Inaccessible;
            bool holy = n.Alignment == "Holy", demonic = n.Alignment == "Demonic";
            Color lane = LaneColor(n);
            Color fill = current ? Focus : n.State == EvolutionNodeState.Available ? Hover : n.State == EvolutionNodeState.Completed ? Inset : Surface;
            // Frame shape per lane, independent of colour: Holy double line, Demonic heavy single, primary thin single.
            float gap = demonic ? 4 : holy ? 2 : 1.5f;
            InsetBy(v.Gap, gap);
            InsetBy(v.Ring, holy ? 3.5f : gap);
            InsetBy(v.Fill, holy ? 5f : gap);
            v.Border.color = current ? Ink : sealedNode ? SealedInk : lane;
            v.GapImage.color = fill;
            v.RingImage.color = holy ? (sealedNode ? SealedInk : lane) : fill;
            v.FillImage.color = fill;
            v.Icon.enabled = false;
            if (!string.IsNullOrEmpty(n.Tile))
            {
                try
                {
                    v.Tile.FromRenderable(ConsoleLib.Console.Renderable.UITile(n.Tile, string.IsNullOrEmpty(n.Color) ? "y" : n.Color, string.IsNullOrEmpty(n.Detail) ? "w" : n.Detail));
                    v.Icon.enabled = v.Icon.sprite != null;
                }
                catch (Exception) { v.Icon.enabled = false; }
            }
            if (sealedNode && v.Icon.enabled) v.Tile.SetColors(SealedInk, SealedDetail, Color.clear);
            v.State.text = StateGlyph(n.State);
            v.State.color = sealedNode ? SealedInk : current || n.State == EvolutionNodeState.Available ? Accent : Ink;
            v.Lane.text = holy ? "^" : demonic ? "v" : "-";
            v.Lane.color = sealedNode ? SealedInk : lane;
            v.Caption.text = captions[i];
            v.Caption.color = sealedNode ? SealedInk : n.State == EvolutionNodeState.Completed ? Muted : current || n.State == EvolutionNodeState.Available ? Accent : Ink;
            v.Caption.fontStyle = sealedNode ? FontStyles.Strikethrough : FontStyles.Normal;
            v.Final.gameObject.SetActive(n.Final);
            v.Final.color = sealedNode ? SealedInk : Warning;
            v.Group.alpha = sealedNode ? .5f : n.State == EvolutionNodeState.Locked ? .85f : 1f;
            v.Rect.localScale = current ? new Vector3(1.18f, 1.18f, 1) : Vector3.one;
        }

        int Branch(int i) => tree == null || i < 0 || i >= tree.Nodes.Length ? -1 : tree.Nodes[i].Branch;

        // Layered by rank (column) with rows from an iterative post-order walk: leaves take successive rows and a
        // parent sits midway between its first and last visible child (children are ordered Holy, Primary,
        // Demonic, so each branch reads as three lanes). Large lineages fold every first-rank branch except the
        // current form's and the selected one's to its head node, which shows a "+N folded" badge.
        void LayoutTree()
        {
            if (tree == null) return;
            var nodes = tree.Nodes;
            int count = nodes.Length, keepA = Branch(tree.Current), keepB = Branch(node);
            for (int i = 0; i < count; i++)
            {
                int b = nodes[i].Branch;
                shown[i] = !collapse || b < 0 || b == i || b == keepA || b == keepB;
            }
            int sp = 0, rows = 0;
            stackNode[0] = 0;
            stackChild[0] = 0;
            while (sp >= 0)
            {
                int at = stackNode[sp], k = stackChild[sp];
                var kids = nodes[at].Children;
                while (kids != null && k < kids.Length && !shown[kids[k]]) k++;
                if (kids != null && k < kids.Length) { stackChild[sp] = k + 1; sp++; stackNode[sp] = kids[k]; stackChild[sp] = 0; continue; }
                int first = -1, last = -1;
                if (kids != null) for (int j = 0; j < kids.Length; j++) if (shown[kids[j]]) { if (first < 0) first = kids[j]; last = kids[j]; }
                rowOf[at] = first < 0 ? rows++ : (rowOf[first] + rowOf[last]) * .5f;
                sp--;
            }
            contentRows = rows;
            for (int i = 0; i < count; i++)
            {
                posX[i] = Margin + ColumnPitch * .5f + colOf[i] * ColumnPitch;
                posY[i] = Margin + TagH + FrameH * .5f + rowOf[i] * RowPitch;
                var v = nodeViews[i];
                v.Rect.gameObject.SetActive(shown[i]);
                if (!shown[i]) continue;
                v.Rect.anchoredPosition = new Vector2(posX[i], -posY[i]);
                bool foldedHead = collapse && nodes[i].Branch == i && i != keepA && i != keepB && badges[i] != null;
                v.Caption.text = foldedHead ? badges[i] : captions[i];
                // A folded head has its whole lane free to the right: its caption runs on from the left edge of its
                // box instead of being cut to the column width (native run tree-d1: "(+12) Ember-Ho...").
                v.Caption.overflowMode = foldedHead ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
                v.Caption.alignment = foldedHead ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Top;
            }
            for (int i = 1; i < count; i++) // edge i joins node i to its parent
            {
                var e = edgeViews[i];
                int p = nodes[i].Parent;
                bool on = shown[i] && p >= 0 && shown[p];
                e.Line.gameObject.SetActive(on);
                e.Mark.gameObject.SetActive(on && nodes[i].Ascension);
                if (!on) continue;
                float x0 = posX[p] + FrameW * .5f + 3, y0 = -posY[p], x1 = posX[i] - FrameW * .5f - 3, y1 = -posY[i];
                float dx = x1 - x0, dy = y1 - y0;
                bool route = nodes[i].State == EvolutionNodeState.Current || nodes[i].State == EvolutionNodeState.Completed;
                e.Line.anchoredPosition = new Vector2(x0 + dx * .5f, y0 + dy * .5f);
                e.Line.sizeDelta = new Vector2(Mathf.Sqrt(dx * dx + dy * dy), nodes[i].Ascension ? 4 : route ? 3 : 2);
                e.Line.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
                e.Image.color = EdgeColor(nodes[i]);
                if (nodes[i].Ascension) e.Mark.anchoredPosition = new Vector2(x0 + dx * .5f, y0 + dy * .5f);
            }
            LayoutBands(nodes, count);
            treeContent.sizeDelta = new Vector2(Margin * 2 + (maxColumn + 1) * ColumnPitch + LaneGutter, Margin * 2 + TagH + Math.Max(1, rows) * RowPitch);
        }

        // M5-tree-aoe (J-02): background structure generated from the same layout (no lineage named):
        //  * one band per first-rank branch spanning its visible rows, alternating shade, labelled with the path name
        //    (the primary path; for Kirin the affinity, for Draconic the branch) when the band is at least two rows;
        //  * one strip per ascension fork (the first Holy/Demonic form of a lane) across its row to the last column,
        //    tinted gold/crimson, with the lane word ("^ Holy" / "v Demonic") in the right gutter: lanes differ by
        //    tint, word, glyph and frame, never colour alone;
        //  * a header per rank column ("Starter", "Rank 1" ... "Rank N (final)").
        // Pooled views only; strings are concatenated per layout (open/refresh/fold change), never per frame.
        void LayoutBands(EvolutionTreeNode[] nodes, int count)
        {
            float right = Margin + (maxColumn + 1) * ColumnPitch;
            for (int i = 0; i < count; i++) { bandLo[i] = float.MaxValue; bandHi[i] = float.MinValue; }
            for (int i = 0; i < count; i++)
            {
                int b = nodes[i].Branch; if (b < 0 || !shown[i]) continue;
                if (rowOf[i] < bandLo[b]) bandLo[b] = rowOf[i];
                if (rowOf[i] > bandHi[b]) bandHi[b] = rowOf[i];
            }
            int bands = 0, lanes = 0;
            for (int h = 0; h < count; h++)
            {
                if (nodes[h].Parent < 0 || nodes[h].Branch != h || !shown[h] || bandLo[h] > bandHi[h]) continue;
                while (bandViews.Count <= bands) MakeBand();
                var band = bandViews[bands]; var label = bandLabels[bands];
                float top = Margin + TagH + FrameH * .5f + bandLo[h] * RowPitch - RowPitch * .5f + 2, bottom = Margin + TagH + FrameH * .5f + bandHi[h] * RowPitch + RowPitch * .5f - 2;
                float left = posX[h] - ColumnPitch * .5f + 2;
                band.gameObject.SetActive(true);
                band.color = bands % 2 == 0 ? new Color(1, 1, 1, .035f) : new Color(1, 1, 1, .07f);
                band.rectTransform.anchoredPosition = new Vector2(left, -top);
                band.rectTransform.sizeDelta = new Vector2(right - left, bottom - top);
                bool roomy = bandHi[h] - bandLo[h] >= .99f;
                label.gameObject.SetActive(roomy);
                if (roomy)
                {
                    label.text = "Path: " + ConsoleLib.Console.ColorUtility.StripFormatting(nodes[h].PathName ?? nodes[h].Name ?? "");
                    label.color = nodes[h].State == EvolutionNodeState.Inaccessible ? SealedInk : Muted;
                    label.rectTransform.anchoredPosition = new Vector2(left + 4, -top - 1);
                    label.rectTransform.sizeDelta = new Vector2(ColumnPitch - 8, 18);
                }
                bands++;
            }
            for (int i = 0; i < count; i++)
            {
                if (!nodes[i].Ascension || !shown[i]) continue;
                while (laneViews.Count <= lanes) MakeLane();
                var strip = laneViews[lanes]; var tag = laneTags[lanes];
                bool holy = nodes[i].Alignment == "Holy", sealedLane = nodes[i].State == EvolutionNodeState.Inaccessible;
                Color tint = holy ? HolyLane : DemonicLane;
                float cy = posY[i] + 6, left = posX[i] - ColumnPitch * .5f + 8;
                strip.gameObject.SetActive(true);
                strip.color = new Color(tint.r, tint.g, tint.b, sealedLane ? .05f : .11f);
                strip.rectTransform.anchoredPosition = new Vector2(left, -(cy - RowPitch * .5f + 4));
                strip.rectTransform.sizeDelta = new Vector2(right + LaneGutter - 6 - left, RowPitch - 8);
                tag.gameObject.SetActive(true);
                tag.text = holy ? "^ Holy" : "v Demonic";
                tag.color = sealedLane ? SealedInk : tint;
                tag.rectTransform.anchoredPosition = new Vector2(right + 2, -(posY[i] - 10));
                tag.rectTransform.sizeDelta = new Vector2(LaneGutter - 8, 20);
                lanes++;
            }
            for (int c = 0; c <= maxColumn; c++)
            {
                while (headerViews.Count <= c) MakeHeader();
                var head = headerViews[c];
                head.gameObject.SetActive(true);
                head.text = c == 0 ? "Starter" : "Rank " + c + (c == maxColumn ? " (final)" : "");
                head.rectTransform.anchoredPosition = new Vector2(Margin + c * ColumnPitch, -4);
                head.rectTransform.sizeDelta = new Vector2(ColumnPitch, 20);
            }
            for (int i = bands; i < bandViews.Count; i++) { bandViews[i].gameObject.SetActive(false); bandLabels[i].gameObject.SetActive(false); }
            for (int i = lanes; i < laneViews.Count; i++) { laneViews[i].gameObject.SetActive(false); laneTags[i].gameObject.SetActive(false); }
            for (int i = maxColumn + 1; i < headerViews.Count; i++) headerViews[i].gameObject.SetActive(false);
        }

        Image BandRect(string name)
        {
            var rect = Panel(name, bandLayer, Color.clear);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            var image = rect.GetComponent<Image>(); image.raycastTarget = false;
            return image;
        }
        TextMeshProUGUI BandText(string name, float size, TextAlignmentOptions align)
        {
            var text = Text(name, bandLayer, "", size, Muted);
            var rect = text.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            text.alignment = align; text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }
        void MakeBand() { bandViews.Add(BandRect("Path band")); bandLabels.Add(BandText("Path name", 13, TextAlignmentOptions.TopLeft)); }
        void MakeLane() { laneViews.Add(BandRect("Lane strip")); laneTags.Add(BandText("Lane word", 13, TextAlignmentOptions.MidlineLeft)); }
        void MakeHeader() { headerViews.Add(BandText("Rank column", 14, TextAlignmentOptions.Top)); }

        // ---------------- hover summary (J-03) and opening zoom (J-07) ----------------
        internal void HoverNode(int slot)
        {
            if (tree == null || !treeMode) return;
            hovered = slot >= 0 && slot < tree.Nodes.Length && shown != null && shown[slot] ? slot : -1;
            PaintHover();
        }
        void PaintHover()
        {
            if (hoverLine == null) return;
            int i = hovered >= 0 ? hovered : node;
            if (tree == null || i < 0 || i >= tree.Nodes.Length) { hoverLine.text = ""; return; }
            var n = tree.Nodes[i];
            string lane = n.Alignment == "Holy" ? "^ Holy" : n.Alignment == "Demonic" ? "v Demonic" : "- primary";
            // Same test LayoutTree uses for the "(+N)" caption (badges are built per refresh; stackChild is reused as
            // the layout walk's scratch stack, so it is not read here).
            string folded = collapse && n.Branch == i && badges[i] != null && i != Branch(tree.Current) && i != Branch(node) ? " | folded: select to unfold" : "";
            hoverLine.text = (hovered >= 0 ? "" : "Selected: ") + StateGlyph(n.State) + " " + ConsoleLib.Console.ColorUtility.StripFormatting(n.Name ?? n.Id) + " | " + StateText(n.State).Substring(2) +
                " | " + lane + " | rank " + n.Rank + (n.Final ? " (final)" : "") + (n.Ascension ? " | ! irreversible" : "") + folded;
            hoverLine.color = n.State == EvolutionNodeState.Inaccessible ? SealedInk : hovered >= 0 ? Accent : Ink;
        }

        // Screen pixels per design pixel of the tree viewport (UI scale x sheet scale x FitVisiblePage), measured.
        float PhysicalScale()
        {
            float w = treeViewport.rect.width; if (w <= 1) return 1;
            treeViewport.GetWorldCorners(cornerScratch);
            var cam = parent == null || parent.canvas == null ? null : parent.canvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, cornerScratch[0]), b = RectTransformUtility.WorldToScreenPoint(cam, cornerScratch[2]);
            float s = Mathf.Abs(b.x - a.x) / w;
            return s > .01f ? s : 1;
        }
        // Smallest discrete step whose captions reach MinCaptionPx physical pixels (3x at most).
        int LegibleStep()
        {
            float px = PhysicalScale();
            for (int s = 0; s < Zooms.Length; s++) if (CaptionSize * px * Zooms[s] >= MinCaptionPx) return s;
            return Zooms.Length - 1;
        }
        // First open / new form: the largest step that shows the whole tree, but never below the legible step.
        int OpeningStep() => Math.Max(FitStep(), LegibleStep());

        void PaintTreeFocus()
        {
            bool on = tree != null && node >= 0 && node < tree.Nodes.Length && shown[node];
            PaintHover();
            treeCursor.gameObject.SetActive(on);
            if (!on) return;
            treeCursor.anchoredPosition = new Vector2(posX[node], -posY[node]);
            float s = tree.Nodes[node].State == EvolutionNodeState.Current ? 1.18f : 1f;
            treeCursor.localScale = new Vector3(s, s, 1);
        }

        void ApplyMode()
        {
            if (tree == null) treeMode = false;
            treePane.gameObject.SetActive(treeMode);
            navigationScroll.gameObject.SetActive(!treeMode);
            float split = treeMode ? TreeSplit : .31f;
            Place((RectTransform)detailScroll.transform, new Vector2(split, 0), Vector2.one, 4, 66, -10, PaneTop);
            Place(footer, new Vector2(split, 0), new Vector2(1, 0), 4, 12, -10, 60);
            viewToggle.Rect.gameObject.SetActive(tree != null && section == PageSection.Evolution);
            PaintTabs();
            viewToggle.Paint((treeMode ? "List view " : "Tree view ") + KeyHint(ToggleCommand), false, false);
            // Re-read every open/refresh so a rebound Fit/Current key shows without a restart.
            fitButton.Paint("Fit " + KeyHint(FitCommand), false, false);
            focusButton.Paint("Current " + KeyHint(FocusCommand), false, false);
        }

        void ToggleView()
        {
            if (snapshot == null || section != PageSection.Evolution) return;
            if (tree == null)
            {
                notice = "Tree view unavailable" + (snapshot.TreeError == null ? "." : ": " + snapshot.TreeError);
                PaintFocus();
                return;
            }
            StopPreview(true);
            treeMode = !treeMode;
            listPreferred = !treeMode;
            actionFocused = false;
            notice = null;
            if (treeMode)
            {
                // Keep the list's selected evolution selected in the tree; anything else opens on the current form.
                int at = tree.Current;
                for (int i = 0; i < tree.Nodes.Length; i++) if (tree.Nodes[i].Choice >= 0 && tree.Nodes[i].Choice == selection) { at = i; break; }
                node = at;
                LayoutTree();
                // A view fitted earlier this open is kept (zoom unchanged); only bring the selection into view.
                // Before the first fit (opened in List view) the pending one-shot fit still runs in LateUpdate.
                if (!centrePending) { ApplyZoom(); EnsureVisible(node); }
            }
            else if (TreeNode != null) selection = TreeNode.Choice >= 0 ? TreeNode.Choice : 0;
            ApplyMode();
            PaintDetail();
            if (!treeMode) KeepRowVisible();
        }

        void RunCommand(string command, bool key)
        {
            if (key) context.currentEvent?.Handle();
            // Menu-bar clicks may move native focus off the page context, so they need only a visible page.
            bool ready = key ? CanInteract() : gameObject.activeInHierarchy && parent != null && parent.Visible && !pending;
            if (!ready || review || snapshot == null) return;
            int sectionIndex = Array.IndexOf(SectionCommands, command);
            if (sectionIndex >= 0) { SetSection((PageSection)sectionIndex); return; }
            if (command == ToggleCommand) ToggleView();
            else if (!treeMode || tree == null || node < 0) return;
            else if (command == FitCommand)
            {
                // Largest discrete step that shows the whole tree; when even 1x cannot, a one-off overview scale
                // (point-filtered art is then not pixel-exact; any +/- returns to the discrete steps).
                overview = 0;
                zoomStep = FitStep();
                if (!Fits(zoomStep)) { zoomStep = 0; overview = OverviewScale(); }
                ApplyZoom();
                if (FitsAt(Scale)) SetPan(0, 0); else CentreOn(node);
            }
            else if (command == FocusCommand)
            {
                SelectNode(tree.Current);
                CentreOn(tree.Current);
            }
            else if (command == PreviewCommand) TogglePreview();
        }

        // Pressing the key again stops a running preview. The starter has no incoming evolution.
        void TogglePreview()
        {
            if (previewNode >= 0) { StopPreview(true); return; }
            var n = TreeNode; if (n == null) return;
            var edge = Catalog.Edge(n.Id);
            string id = edge == null ? null : Catalog.S(edge, "Id");
            int length = id == null ? 0 : QebEvoAnim.PreviewLength(id);
            if (length <= 0)
            {
                notice = edge == null ? "This is the starting form: no evolution leads into it." : "No evolution animation is available for this form.";
                PaintFocus();
                return;
            }
            previewNode = node; previewEdge = id; previewLength = length; previewStart = Time.unscaledTime; previewTile = null;
            EnsureVisible(node);
            notice = "Preview: the evolution into " + n.Name + (QebEvoAnim.ReducedMotion ? " (reduced motion: final frame only)" : "") + ". " +
                KeyHint(PreviewCommand) + " again stops it. Nothing is committed.";
            PaintFocus();
            TickPreview();
        }

        void TickPreview()
        {
            if (!treeMode || tree == null || previewNode != node || previewNode >= tree.Nodes.Length || previewNode >= nodeViews.Count || review) { StopPreview(true); return; }
            int elapsed = (int)((Time.unscaledTime - previewStart) * 1000f);
            // Reduced motion shows one static frame; hold it as long as one loop, then restore the form's own art.
            if (elapsed >= previewLength * (QebEvoAnim.ReducedMotion ? 1 : PreviewLoops)) { StopPreview(true); return; }
            string tile; char f, d;
            if (!QebEvoAnim.Preview(previewEdge, elapsed, out tile, out f, out d) || string.IsNullOrEmpty(tile)) { StopPreview(true); return; }
            if (tile == previewTile && f == previewFg && d == previewDetail) return;   // same beat: nothing to redraw
            previewTile = tile; previewFg = f; previewDetail = d;
            var v = nodeViews[previewNode];
            try
            {
                v.Tile.FromRenderable(ConsoleLib.Console.Renderable.UITile(tile, f, d));
                v.Icon.enabled = v.Icon.sprite != null;
            }
            catch (Exception) { StopPreview(true); }
        }

        void StopPreview(bool repaint)
        {
            int i = previewNode; if (i < 0) return;
            previewNode = -1; previewEdge = null; previewTile = null;
            if (!repaint) return;
            if (tree != null && i < tree.Nodes.Length && i < nodeViews.Count && shown != null && i < shown.Length && shown[i]) PaintNodeView(i);
            if (notice != null && notice.StartsWith("Preview: ", StringComparison.Ordinal)) { notice = null; if (snapshot != null) PaintFocus(); }
        }

        void ClickNode(int slot)
        {
            if (CanInteract() && !review && treeMode) SelectNode(slot);
        }

        void SelectNode(int i)
        {
            if (tree == null || i < 0 || i >= tree.Nodes.Length) return;
            if (i == node && !actionFocused) { EnsureVisible(i); return; }
            if (i != node) StopPreview(true);
            int before = node;
            node = i;
            actionFocused = false;
            notice = null;
            savedActor = new WeakReference<Actor>(actor);
            savedForm = snapshot.FormId;
            savedNode = tree.Nodes[i].Id;
            if (tree.Nodes[i].Choice >= 0 && tree.Nodes[i].Choice < snapshot.Choices.Count)
            {
                selection = tree.Nodes[i].Choice;
                savedChoice = ChoiceKey(snapshot.Choices[selection]);
            }
            if (collapse && Branch(before) != Branch(i)) LayoutTree();
            PaintDetail();
            EnsureVisible(i);
        }

        // Up/down: nearest visible form in the same rank column. Left: parent. Right: the child in the same lane.
        // With no form in that direction the arrow pans the view one pitch instead (direct keyboard pan, ARCH 2.8).
        void MoveVertical(int step)
        {
            if (tree == null || node < 0) return;
            int best = -1;
            float bestGap = float.MaxValue;
            for (int i = 0; i < tree.Nodes.Length; i++)
            {
                if (!shown[i] || colOf[i] != colOf[node]) continue;
                float gap = (rowOf[i] - rowOf[node]) * step;
                if (gap > 0 && gap < bestGap) { bestGap = gap; best = i; }
            }
            if (best >= 0) SelectNode(best); else PanBy(0, step);
        }

        void MoveSideways(int step)
        {
            if (tree == null || node < 0) return;
            var n = tree.Nodes[node];
            if (step < 0) { if (n.Parent >= 0) SelectNode(n.Parent); else PanBy(-1, 0); return; }
            int best = -1;
            float bestGap = float.MaxValue;
            if (n.Children != null)
                for (int j = 0; j < n.Children.Length; j++)
                {
                    int c = n.Children[j];
                    float gap = Mathf.Abs(rowOf[c] - rowOf[node]);
                    if (gap < bestGap) { bestGap = gap; best = c; }
                }
            if (best >= 0) SelectNode(best); else PanBy(1, 0);
        }

        // Keyboard pan in node pitches (right > 0 reveals content to the right, down > 0 content below).
        void PanBy(float right, float down)
        {
            if (tree == null) return;
            float z = Scale;
            var p = treeContent.anchoredPosition;
            SetPan(p.x - right * ColumnPitch * z, p.y + down * RowPitch * z);
        }

        void Sideways()
        {
            if (!treeMode || review) { Scroll(); return; }
            var input = context.currentEvent;
            input.Handle();
            if (!CanInteract() || input.axisValue.GetValueOrDefault() == 0) return;
            MoveSideways(input.axisValue > 0 ? 1 : -1);
        }

        // Native V axis ("V Positive"/"V Negative": +/= and -, gamepad west/north; R5 2.1). List view leaves it alone.
        void ZoomAxis()
        {
            if (!treeMode) return;
            var input = context.currentEvent;
            input.Handle();
            if (!CanInteract() || review || input.axisValue.GetValueOrDefault() == 0) return;
            ZoomBy(input.axisValue > 0 ? 1 : -1);
        }

        float Scale => overview > 0 ? overview : Zooms[zoomStep];

        void ApplyZoom()
        {
            float z = Scale;
            treeContent.localScale = new Vector3(z, z, 1);
            zoomLabel.text = overview > 0 ? OverviewName : ZoomNames[zoomStep];
        }

        bool Fits(int step) => FitsAt(Zooms[step]);

        bool FitsAt(float z)
        {
            var view = treeViewport.rect;
            return treeContent.sizeDelta.x * z <= view.width + .5f && treeContent.sizeDelta.y * z <= view.height + .5f;
        }

        float OverviewScale()
        {
            var view = treeViewport.rect;
            float w = Mathf.Max(1, treeContent.sizeDelta.x), h = Mathf.Max(1, treeContent.sizeDelta.y);
            return Mathf.Clamp(Mathf.Min(view.width / w, view.height / h), MinOverview, 1f);
        }

        int FitStep()
        {
            for (int s = Zooms.Length - 1; s > 0; s--) if (Fits(s)) return s;
            return 0;
        }

        // Pan in viewport coordinates (origin top-left, y up). Content smaller than the view is centred.
        void SetPan(float x, float y)
        {
            float z = Scale, vw = treeViewport.rect.width, vh = treeViewport.rect.height;
            float cw = treeContent.sizeDelta.x * z, ch = treeContent.sizeDelta.y * z;
            x = cw <= vw ? (vw - cw) * .5f : Mathf.Clamp(x, vw - cw, 0);
            y = ch <= vh ? -(vh - ch) * .5f : Mathf.Clamp(y, 0, ch - vh);
            treeContent.anchoredPosition = new Vector2(x, y);
        }

        void CentreOn(int i)
        {
            if (tree == null || i < 0 || i >= tree.Nodes.Length) return;
            float z = Scale;
            SetPan(treeViewport.rect.width * .5f - posX[i] * z, -treeViewport.rect.height * .5f + posY[i] * z);
        }

        void EnsureVisible(int i)
        {
            if (tree == null || i < 0 || i >= tree.Nodes.Length) return;
            float z = Scale;
            var p = treeContent.anchoredPosition;
            float sx = p.x + posX[i] * z, sy = posY[i] * z - p.y, padX = ColumnPitch * .55f * z, padY = RowPitch * .6f * z;
            if (sx < padX || sx > treeViewport.rect.width - padX || sy < padY || sy > treeViewport.rect.height - padY) CentreOn(i);
            else SetPan(p.x, p.y); // re-clamp after a fold changed the content size
        }

        // Zoom about a viewport point (vx right of the left edge, vy <= 0 below the top edge): it stays fixed.
        void ZoomAbout(int step, float vx, float vy)
        {
            if (tree == null) return;
            // From the Fit overview, + returns to 1x and - is a no-op; otherwise move one discrete step.
            int next = overview > 0 ? (step > 0 ? 0 : -1) : Mathf.Clamp(zoomStep + step, 0, Zooms.Length - 1);
            if (next < 0 || (overview <= 0 && next == zoomStep)) return;
            float before = Scale, after = Zooms[next];
            overview = 0;
            var p = treeContent.anchoredPosition;
            float cx = (vx - p.x) / before, cy = (vy - p.y) / before;
            zoomStep = next;
            ApplyZoom();
            SetPan(vx - cx * after, vy - cy * after);
        }

        void ZoomBy(int step)
        {
            if (tree == null) return;
            if (node < 0) { ZoomAbout(step, treeViewport.rect.width * .5f, -treeViewport.rect.height * .5f); return; }
            float z = Scale;
            var p = treeContent.anchoredPosition;
            ZoomAbout(step, p.x + posX[node] * z, p.y - posY[node] * z); // keeps the selected form under the eye
            EnsureVisible(node);
        }

        internal void DragBy(PointerEventData data)
        {
            if (!treeMode || tree == null || !gameObject.activeInHierarchy || pending) return;
            Vector2 now, then;
            var camera = data.pressEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(treeViewport, data.position, camera, out now) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(treeViewport, data.position - data.delta, camera, out then)) return;
            var p = treeContent.anchoredPosition;
            SetPan(p.x + now.x - then.x, p.y + now.y - then.y);
        }

        EvolutionNodeDetail Detail(int i)
        {
            if (details == null || i < 0 || i >= details.Length) return new EvolutionNodeDetail { Description = "Details unavailable." };
            if (details[i] != null) return details[i];
            // A direct successor reuses the requirement checks ReadStatusPage already evaluated (no second live gate
            // evaluation on the UI thread); every other node is catalog-only plus cheap stat reads.
            int c = tree.Nodes[i].Choice;
            string checks = c >= 0 && snapshot != null && c < snapshot.Choices.Count ? snapshot.Choices[c].Requirements : null;
            try { details[i] = actor?.GetPart<QebEvolutionPart>()?.DescribeTreeNode(tree.Nodes[i].Id, checks); }
            catch (Exception error)
            {
                MetricsManager.LogWarning("QEB Evolution tree details: " + error.Message);
                details[i] = new EvolutionNodeDetail { Description = "Details unavailable: " + error.Message };
            }
            return details[i] ?? (details[i] = new EvolutionNodeDetail { Description = "Details unavailable." });
        }

        void PaintTreeNode()
        {
            var n = TreeNode;
            if (n == null)
            {
                AddText("The evolution tree could not be read. Use the List view " + KeyHint(ToggleCommand) + ".");
                return;
            }
            var d = Detail(node);
            var choice = Choice;
            bool current = node == tree.Current;
            AddText(n.Name, 23, n.State == EvolutionNodeState.Inaccessible ? SealedInk : LaneColor(n));
            AddText(StateText(n.State), 18, current || n.State == EvolutionNodeState.Available ? Accent :
                n.State == EvolutionNodeState.Locked ? Warning : Muted);
            if (d.Header != null) AddText(d.Header + (d.Previous == null ? "" : "  /  evolves from " + d.Previous), 16, Muted);
            if (n.Ascension) AddText("! Irreversible ascension: this fork permanently leaves the primary route.", 17, Warning);
            if (choice != null)
            {
                if (!choice.Available) AddText("Needed / " + choice.Blockers, 17, Warning);
                AddText(choice.Commitment, 17, Warning);
            }
            AddText(current ? snapshot.Description : d.Description);
            if (d.Requirements != null && d.Requirements.Length > 0)
            {
                Section(detailContent, "Requirements");
                foreach (string line in d.Requirements)
                    AddText(line, 17, line.StartsWith("UNMET", StringComparison.Ordinal) ? Warning :
                        line.StartsWith("LATER", StringComparison.Ordinal) || line.StartsWith("DONE", StringComparison.Ordinal) ||
                        line.StartsWith("SEALED", StringComparison.Ordinal) ? Muted : Ink);
            }
            Section(detailContent, "Attributes and HP");
            if (choice != null)
            {
                if (choice.MainAttribute != null) AddText("Main attribute: " + choice.MainAttribute + " (highlighted); permanent base gains.", 16, Warning);
                PaintAttributes(choice.Attributes, true, mainRow: choice.MainRow);
            }
            else if (current) PaintAttributes(snapshot.Choices[0].Attributes, false);
            else if (d.Attributes != null)
            {
                if (d.AttributeNote != null) AddText(d.AttributeNote, 16, Muted);
                PaintAttributes(d.Attributes, true, "Previous", "This form", d.MainRow);
            }
            string anatomy = choice?.Anatomy ?? d.Anatomy;
            if (anatomy != null) AddText("Anatomy: " + anatomy);
            Section(detailContent, "Organs and techniques");
            if (d.Organs != null) foreach (string line in d.Organs) AddText(line);
            if (choice != null && choice.OrganChanges != null)
            {
                Section(detailContent, "On evolution");
                foreach (string change in choice.OrganChanges) AddText(change);
            }
            Section(detailContent, "Dao Domain");
            AddText(d.Domain ?? "This form grants no Dao Domain of its own.");
            Section(detailContent, "Retained mastery");
            AddText(d.Mastery ?? "No retained mastery applies to this form's organs yet.", 17, Muted);
            if (current)
            {
                Section(detailContent, "Anatomy and capabilities");
                AddText(snapshot.Anatomy);
                AddText(snapshot.Capabilities);
                AddText("Organ training: Organs section " + KeyHint(SectionCommands[2]) + ". Innate-weapon tempering: Natural Weapons section " + KeyHint(SectionCommands[1]) +
                    ". Heritage attunement: List view " + KeyHint(ToggleCommand) + ". Recovery menu: Inventory -> Ctrl+E.", 17, Muted);
            }
            else if (n.State == EvolutionNodeState.Inaccessible) AddText("Inspection only: your permanent route has left this branch.", 17, Muted);
            else if (choice == null && n.State != EvolutionNodeState.Completed) AddText("Inspection only: this form becomes selectable when it is your next evolution.", 17, Muted);
        }


        sealed class Row
        {
            public RectTransform Rect;
            public Image Background;
            public TextMeshProUGUI Label;
            public Outline Border;
            public bool Focused;

            public void Paint(string label, bool focused, bool warning)
            {
                Focused = focused;
                Background.color = focused ? Focus : Inset;
                Border.enabled = focused;
                Label.color = warning ? Warning : Ink;
                Label.text = (focused ? "> " : "  ") + label;
            }
        }

        static void ShrinkToFit(TextMeshProUGUI label, float max)
        {
            label.enableAutoSizing = true; label.fontSizeMin = 11; label.fontSizeMax = max;
        }

        Row MakeRow(Transform owner, Action click)
        {
            var rect = Panel("Selectable", owner, Inset);
            var image = rect.GetComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => click());
            var border = rect.gameObject.AddComponent<Outline>();
            border.effectColor = Accent;
            border.effectDistance = new Vector2(1, 1);
            border.enabled = false;
            var label = Text("Label", rect, "", 17, Ink);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            Place(label.rectTransform, Vector2.zero, Vector2.one, 7, 1, -7, -1);
            var row = new Row { Rect = rect, Background = image, Border = border, Label = label };
            var hover = rect.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (!row.Focused) image.color = Hover; });
            hover.triggers.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => { if (!row.Focused) image.color = Inset; });
            hover.triggers.Add(exit);
            return row;
        }

        void AddText(string value, float size = 17, Color? color = null)
        {
            Text("Detail text", detailContent, value, size, color ?? Ink);
        }

        void Section(Transform owner, string value)
        {
            Text("Section", owner, value.ToUpperInvariant(), 16, Accent);
        }

        TextMeshProUGUI Text(string name, Transform owner, string value, float size, Color color)
        {
            var node = Rect(name, owner);
            var text = node.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.richText = false;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.text = ConsoleLib.Console.ColorUtility.StripFormatting(value);
            return text;
        }

        static RectTransform Rect(string name, Transform owner)
        {
            var node = new UIObject(name, typeof(RectTransform));
            var rect = (RectTransform)node.transform;
            rect.SetParent(owner, false);
            return rect;
        }

        static RectTransform Panel(string name, Transform owner, Color color)
        {
            var rect = Rect(name, owner);
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        static void Place(RectTransform rect, Vector2 min, Vector2 max, float left, float bottom, float right, float top)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(right, top);
        }

        static void Clear(RectTransform owner)
        {
            for (int i = owner.childCount - 1; i >= 0; i--)
            {
                var child = owner.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        void FitVisiblePage()
        {
            if (!(parent.scaleTarget is RectTransform target)) return;
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            float width = Mathf.Abs(corners[2].x - corners[0].x);
            float height = Mathf.Abs(corners[2].y - corners[0].y);
            float factor = Mathf.Min(1, Mathf.Min((Screen.width - 16) / Mathf.Max(1, width), (Screen.height - 16) / Mathf.Max(1, height)));
            if (factor >= 1) return;
            nativeScale = target.localScale;
            fitted = true;
            target.localScale = new Vector3(nativeScale.x * factor, nativeScale.y * factor, nativeScale.z);
        }

        public string GetNavigationCategory() => "StatusScreens";
        public ConsoleLib.Console.IRenderable GetTabIcon() => ConsoleLib.Console.Renderable.UITile("QEB/Abilities/evolve_icon.png");
        public string GetTabString() => "Evolution";
        public bool WantsCategoryBar() => false;

        public void HideScreen()
        {
            if (fitted && parent != null && parent.scaleTarget != null) parent.scaleTarget.localScale = nativeScale;
            fitted = false;
            ++generation;
            StopPreview(false);
            gameObject.SetActive(false);
            actor = null;
            snapshot = null;
            parent = null;
            pending = review = actionFocused = false;
            notice = null;
            if (feedback != null) feedback.text = "";
            tree = null; details = null; node = -1; centrePending = false;
            section = PageSection.Evolution; // v0.5.1: every open starts on the evolution tree
        }

        public bool Exit() { HideScreen(); return true; }
        void OnDestroy()
        {
            if (context == null) return;
            context.buttonHandlers.Clear();
            context.axisHandlers.Clear();
            context.commandHandlers?.Clear();
            context.parentContext = null;
        }

        public void CheckLayoutFrame() { }
        public void ResetLayoutFrame(int frames) { }
        public void PrepareLayoutFrame() { }
        public void FilterUpdated(string text) { }
        // Clicking a key hint in the native menu bar runs the same command as its key.
        public void HandleMenuOption(FrameworkDataElement data)
        {
            var option = data as MenuOption;
            if (option != null && (option.InputCommand == ToggleCommand || option.InputCommand == FitCommand || option.InputCommand == FocusCommand || option.InputCommand == PreviewCommand ||
                Array.IndexOf(SectionCommands, option.InputCommand) >= 0))
                RunCommand(option.InputCommand, false);
        }
        public void Prewarm() { }
    }

    // Pointer drag on the tree viewport pans the tree (native uGUI drag interfaces, as Qud.UI/FactionsLine.cs
    // uses them; R5 2.1). A drag that starts on a form node bubbles here too, and Unity cancels that node's click.
    public sealed class QebTreeDragSurface : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal QebEvolutionStatusPage Page;
        public void OnBeginDrag(PointerEventData data) { }
        public void OnDrag(PointerEventData data) { if (Page != null) Page.DragBy(data); }
        public void OnEndDrag(PointerEventData data) { }
    }

    // M5-tree-aoe (J-03 hover info): pointer enter/exit only, so drags and wheel events still reach the viewport.
    public sealed class QebTreeNodeHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal QebEvolutionStatusPage Page;
        internal int Slot;
        public void OnPointerEnter(PointerEventData data) { if (Page != null) Page.HoverNode(Slot); }
        public void OnPointerExit(PointerEventData data) { if (Page != null) Page.HoverNode(-1); }
    }
}

