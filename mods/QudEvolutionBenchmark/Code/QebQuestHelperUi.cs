using System;
using System.Collections.Generic;
using ConsoleLib.Console;
using Qud.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XRL;
using XRL.UI;
using XRL.UI.Framework;
using XRL.World;

// v0.5.7 quest helper, UI thread part (see QebQuestHelper.cs for the model). Original implementation, no Harmony.
// MIT licence like the rest of the mod.
//
// 1. The tracker panel: one DontDestroyOnLoad component with its own screen-space-overlay canvas (pattern of
//    QebAbilityHelp). Shown only while GameManager.CurrentGameView == "Stage" (the game sets Options.StageViewID =
//    "Stage" at each player turn; targeting is "PickTarget", looking "Looker", popups and menus have their own views),
//    the option is on, Bright Qud's quest banner is not, and something is tracked. Placed under the top status rows
//    (PlayerStatusBar.HPBar / XPBar / TopLeftSecondaryStatBlock and its buttons) at the left of the map area, clear of
//    the message log, minimap and nearby-objects windows (MovableSceneFrameWindowBase.windowFrame, when Visible),
//    otherwise at the right of the map area, otherwise below the window that is in the way; never lower than the
//    upper 60 % of the screen, so the ability bar (AbilityBar.ButtonArea / TargetArea) and the ability explanations
//    above it stay clear. Sizes follow the root canvas scaleFactor of the status bar (the game's "UI scale").
//    Colours: dark panel, teal header and accent line, the game's own palette; the Amber theme (QebTheme) recolours
//    these exactly like the game's chrome, because they pass its teal test, so nothing theme-specific is drawn here.
//    Text colours are markup ({{W|...}} etc.), which neither theme touches.
//    Mouse: only the header takes clicks (GraphicRaycaster on this canvas; overlay canvases are hit before the map's
//    TileAreaHandler, so a click on the header never moves the player): the header toggles compact / all
//    objectives, "[list]" opens the quest list. Both push the same commands as the keys (Keyboard.PushCommand).
// 2. The Quests page of the character sheet (Qud.UI.QuestsStatusScreen, no Harmony): while it is open, the command
//    QebQuestHelperTrack (Commands.xml, StatusScreens layer) is added to its scroll context's commandHandlers
//    (NavigationContext.OnInput; input bubbles from the highlighted QuestsLine.Context through its parents), a
//    MenuOption describes it in the bottom bar (NavigationController.GetMenuOptions walks the same parents), a click
//    on that bottom-bar entry is handled through StatusScreensScreen.menuOptionScroller.onSelected, and tracked quests
//    get a "[tracked]" suffix on their QuestsLine.titleText. VERIFIED_LOCAL 2.0.211.58: QuestsStatusScreen.ShowScreen
//    (creates commandHandlers only when null and sets "V Positive"/"V Negative"), QuestsLine.setData (rewrites the
//    title each refresh, so the suffix is re-applied), QuestsLine.selected, StatusScreensScreen.updateMenuBar.
namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebQuestHelperBoot
    {
        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.uiQueue != null) gm.uiQueue.queueTask(QebQuestHelperPanel.Ensure);
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB quest helper: panel start-up failed: " + x.Message); }
        }
    }

    // Clickable header parts of the panel.
    public sealed class QebQuestHelperClick : MonoBehaviour, IPointerClickHandler
    {
        public string Command;
        public void OnPointerClick(PointerEventData e)
        {
            if (e == null || e.button != PointerEventData.InputButton.Left) return;
            QebQuestHelperPanel.Clicked(Command);
        }
    }

    public sealed class QebQuestHelperPanel : MonoBehaviour
    {
        const string ObjectName = "QEB Quest Helper";
        const string Marker = " {{G|[tracked]}}";
        const float BaseFont = 15f, Pad = 7f, BaseWidth = 400f, Margin = 6f;
        static QebQuestHelperPanel instance;

        // ---- diagnostics (read by the test controller; never saved) ----
        public static bool PanelVisible;
        public static string PanelRect = "", Placement = "", PanelText = "";
        public static int Shown, QuestsPageHooks, MarkersApplied, PageToggles, Clicks;
        public static string LastPageSelection = "", HideReason = "not started";

        Canvas canvas;
        RectTransform panel, header, body, accent;
        TextMeshProUGUI title, buttons, text;
        int frame, shownSerial = -1, lastW, lastH;
        float shownScale = -1f;
        bool faulted, built;
        readonly Vector3[] corners = new Vector3[4];
        readonly Rect[] obstacles = new Rect[8];
        int obstacleCount;

        // Quests page state
        readonly List<QuestsLine> lines = new List<QuestsLine>(32);
        readonly MenuOption trackOption = new MenuOption { InputCommand = QebQuestHelper.TrackCommand, Description = "Track quest" };
        static readonly Action trackAction = TrackSelectedOnQuestsPage;
        static readonly UnityEngine.Events.UnityAction<FrameworkDataElement> menuClick = OnMenuOptionSelected;
        QuestsStatusScreen hookedScreen;
        NavigationContext lastActiveContext;
        int relisten;

        public static void Ensure()
        {
            try
            {
                if (instance != null) return;
                // A component left by an earlier load of the mod's assembly: remove it (its canvas goes with it).
                UnityEngine.GameObject old = UnityEngine.GameObject.Find(ObjectName);
                if (old != null) Destroy(old);
                var go = new UnityEngine.GameObject(ObjectName);
                DontDestroyOnLoad(go);
                instance = go.AddComponent<QebQuestHelperPanel>();
                MetricsManager.LogInfo("QEB quest helper: panel ready.");
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB quest helper: panel attach failed: " + x.Message); }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            try { Unhook(); } catch (Exception) { }
            PanelVisible = false;
        }

        internal static void Clicked(string command)
        {
            if (instance == null || !PanelVisible || string.IsNullOrEmpty(command)) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.CurrentGameView != "Stage") return;
            Clicks++;
            Keyboard.PushCommand(command);
        }

        void Update()
        {
            if (faulted) return;
            frame++;
            try
            {
                if (frame % 3 == 0) PollPanel();
                if (frame % 6 == 1) PollQuestsPage();
            }
            catch (Exception x)
            {
                faulted = true;
                try { HidePanel(); Unhook(); } catch (Exception) { }
                MetricsManager.LogWarning("QEB quest helper: panel disabled for this session after an error: " + x);
            }
        }

        // ============================================================== tracker panel

        void PollPanel()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.CurrentGameView != "Stage") { HidePanel("view"); return; }
            if (!QebQuestHelper.On) { HidePanel("off"); return; }
            string rtf; int serial; bool visible, expanded;
            QebQuestHelper.ReadPublished(out rtf, out serial, out visible, out expanded);
            if (!visible) { HidePanel("nothing tracked"); return; }
            // The status bar's canvas sits on a parent (UICanvasHost), so WindowBase.Visible cannot be used here.
            PlayerStatusBar bar = StatusBar();
            if (bar == null || bar.gameObject == null || !bar.gameObject.activeInHierarchy) { HidePanel("no status bar"); return; }
            Canvas own = bar.GetComponentInParent<Canvas>();
            Canvas root = own != null ? own.rootCanvas : null;
            if (root == null || !root.enabled) { HidePanel("status bar canvas off"); return; }
            float scale = root != null ? Mathf.Max(0.5f, root.scaleFactor) : 1f;
            if (!built) Build(bar);
            if (root != null) canvas.sortingOrder = root.sortingOrder + 5;

            bool changed = serial != shownSerial || !Mathf.Approximately(scale, shownScale) || Screen.width != lastW || Screen.height != lastH || !panel.gameObject.activeSelf;
            if (changed)
            {
                Layout(rtf, expanded, scale);
                if (!panel.gameObject.activeSelf) Shown++;
                shownSerial = serial; shownScale = scale; lastW = Screen.width; lastH = Screen.height;
            }
            if (changed || frame % 15 == 0) Place(bar, scale);
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
            PanelVisible = true; HideReason = "";
        }

        // PlayerStatusBar.Init does not call SingletonWindowBase.Init, so its static instance stays null
        // (game build 2.0.211.58 decompile, Qud.UI.PlayerStatusBar.Init): found once, then cached.
        PlayerStatusBar statusBar;
        int statusBarLookup = -1000;
        PlayerStatusBar StatusBar()
        {
            if (statusBar != null) return statusBar;
            if (frame - statusBarLookup < 120) return null;
            statusBarLookup = frame;
            statusBar = UnityEngine.Object.FindFirstObjectByType<PlayerStatusBar>(FindObjectsInactive.Include);
            return statusBar;
        }

        void Build(PlayerStatusBar bar)
        {
            built = true;
            TMP_FontAsset font = null;
            try { TextMeshProUGUI t = bar.PlayerNameText != null ? bar.PlayerNameText.GetComponent<TextMeshProUGUI>() : null; if (t != null) font = t.font; } catch (Exception) { }

            var go = new UnityEngine.GameObject("QEB Quest Helper Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            go.AddComponent<GraphicRaycaster>();      // only the header's graphics are raycast targets

            var p = new UnityEngine.GameObject("Panel", typeof(RectTransform));
            p.transform.SetParent(go.transform, false);
            panel = (RectTransform)p.transform;
            panel.anchorMin = panel.anchorMax = Vector2.zero; panel.pivot = Vector2.zero;
            Image bg = p.AddComponent<Image>();
            bg.color = new Color(0.055f, 0.06f, 0.07f, 0.92f);
            bg.raycastTarget = false;

            accent = NewRect("Accent", panel);
            accent.anchorMin = new Vector2(0, 0); accent.anchorMax = new Vector2(0, 1); accent.pivot = new Vector2(0, 0.5f);
            Image ai = accent.gameObject.AddComponent<Image>();
            ai.color = new Color(0.25f, 0.643f, 0.725f, 1f);     // the game's 'c' (#40A4B9)
            ai.raycastTarget = false;

            header = NewRect("Header", panel);
            header.anchorMin = new Vector2(0, 1); header.anchorMax = new Vector2(1, 1); header.pivot = new Vector2(0.5f, 1);
            Image hi = header.gameObject.AddComponent<Image>();
            hi.color = new Color(0.082f, 0.235f, 0.235f, 0.96f); // dark teal, like the game's header strips
            hi.raycastTarget = true;
            header.gameObject.AddComponent<QebQuestHelperClick>().Command = QebQuestHelper.ViewCommand;

            title = NewText("Title", header, font, TextAlignmentOptions.MidlineLeft);
            title.raycastTarget = false;
            buttons = NewText("Buttons", header, font, TextAlignmentOptions.MidlineRight);
            buttons.raycastTarget = true;
            buttons.gameObject.AddComponent<QebQuestHelperClick>().Command = QebQuestHelper.ListCommand;

            body = NewRect("Body", panel);
            body.anchorMin = Vector2.zero; body.anchorMax = Vector2.one; body.pivot = new Vector2(0, 1);
            text = body.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.richText = true;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.color = new Color(0.82f, 0.84f, 0.80f, 1f);
            p.SetActive(false);
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new UnityEngine.GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static TextMeshProUGUI NewText(string name, RectTransform parent, TMP_FontAsset font, TextAlignmentOptions align)
        {
            RectTransform r = NewRect(name, parent);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.alignment = align;
            t.color = new Color(0.82f, 0.84f, 0.80f, 1f);
            return t;
        }

        void Layout(string rtf, bool expanded, float scale)
        {
            float pad = Pad * scale, font = BaseFont * scale;
            float w = Mathf.Clamp(BaseWidth * scale, Mathf.Min(260f * scale, Screen.width * 0.45f), Mathf.Max(200f, Screen.width * 0.30f));
            float headerH = Mathf.Round(font * 1.6f);
            title.fontSize = font; buttons.fontSize = font; text.fontSize = font;
            // "[+]" / "[-]" sit in the title (not a raycast target: a click falls through to the header, which switches
            // the view); "[list]" has its own box at the right end, so only a click on it opens the list.
            title.text = "Quests  " + (expanded ? "[-]" : "[+]");
            buttons.text = "[list]";
            ((RectTransform)title.transform).offsetMin = new Vector2(pad + 2f * scale, 0); ((RectTransform)title.transform).offsetMax = new Vector2(-pad, 0);
            var br = (RectTransform)buttons.transform;
            br.anchorMin = new Vector2(1, 0); br.anchorMax = new Vector2(1, 1); br.pivot = new Vector2(1, 0.5f);
            br.anchoredPosition = new Vector2(-pad, 0);
            br.sizeDelta = new Vector2(Mathf.Max(buttons.GetPreferredValues("[list]").x, font * 3.6f) + 2f * scale, 0);
            header.sizeDelta = new Vector2(0, headerH);
            accent.sizeDelta = new Vector2(Mathf.Max(2f, 3f * scale), 0);

            text.text = rtf;
            float innerW = w - 2 * pad - 2f * scale;
            float maxH = Screen.height * 0.40f;
            float bodyH = text.GetPreferredValues(rtf, innerW, 0).y;
            float h = Mathf.Min(maxH, headerH + bodyH + 2 * pad);
            panel.sizeDelta = new Vector2(w, h);
            body.offsetMin = new Vector2(pad + 2f * scale, pad);
            body.offsetMax = new Vector2(-pad, -(headerH + pad * 0.6f));
            PanelText = QebQuestHelper.StripTags(rtf);
        }

        // ---- placement ----

        bool ScreenRect(Transform t, out Rect r)
        {
            r = default(Rect);
            RectTransform rt = t as RectTransform;
            if (rt == null || !rt.gameObject.activeInHierarchy) return false;
            Canvas c = rt.GetComponentInParent<Canvas>();
            Canvas root = c != null ? c.rootCanvas : null;
            if (root == null || !root.enabled) return false;
            Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            rt.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return r.width > 1f && r.height > 1f;
        }

        void TopOf(Transform t, ref float top)
        {
            Rect r;
            if (t != null && ScreenRect(t, out r) && r.yMin > Screen.height * 0.70f && r.yMin < top) top = r.yMin;
        }

        void AddWindow<T>(T w) where T : class, new()
        {
            var win = w as MovableSceneFrameWindowBase<T>;
            Rect r;
            if (win != null && win.Visible && win.windowFrame != null && obstacleCount < obstacles.Length && ScreenRect(win.windowFrame, out r)) obstacles[obstacleCount++] = r;
        }

        bool Clear(Rect r)
        {
            for (int i = 0; i < obstacleCount; i++) if (obstacles[i].Overlaps(r)) return false;
            return true;
        }

        void Place(PlayerStatusBar bar, float scale)
        {
            float m = Margin * scale;
            float top = Screen.height - 96f * scale;
            float statusTop = Screen.height;
            TopOf(bar.HPBar != null ? bar.HPBar.transform : null, ref statusTop);
            TopOf(bar.XPBar != null ? bar.XPBar.transform : null, ref statusTop);
            TopOf(bar.TopLeftSecondaryStatBlock != null ? bar.TopLeftSecondaryStatBlock.transform : null, ref statusTop);
            TopOf(bar.WindowPinButton != null ? bar.WindowPinButton.transform : null, ref statusTop);
            TopOf(bar.ExploreButton != null ? bar.ExploreButton.transform : null, ref statusTop);
            TopOf(bar.FindButton != null ? bar.FindButton.transform : null, ref statusTop);
            TopOf(bar.MinimapButton != null ? bar.MinimapButton.transform : null, ref statusTop);
            if (statusTop < Screen.height) top = statusTop;
            top -= m;
            float floor = Screen.height * 0.40f;     // never into the lower 40 % (ability bar, its explanations)

            obstacleCount = 0;
            AddWindow(SingletonWindowBase<MessageLogWindow>.instance);
            AddWindow(SingletonWindowBase<MinimapWindow>.instance);
            AddWindow(SingletonWindowBase<NearbyItemsWindow>.instance);

            // Side walls: windows docked against the left or right edge that reach into the band.
            float left = m, right = Screen.width - m;
            for (int i = 0; i < obstacleCount; i++)
            {
                Rect o = obstacles[i];
                if (o.yMax < floor || o.yMin > top) continue;
                if (o.xMin <= Screen.width * 0.02f && o.xMax < Screen.width * 0.5f) left = Mathf.Max(left, o.xMax + m);
                if (o.xMax >= Screen.width * 0.98f && o.xMin > Screen.width * 0.5f) right = Mathf.Min(right, o.xMin - m);
            }
            Vector2 size = panel.sizeDelta;
            if (size.x > right - left) { size.x = Mathf.Max(160f * scale, right - left); panel.sizeDelta = size; }

            Rect a = new Rect(left, top - size.y, size.x, size.y);
            Rect b = new Rect(right - size.x, top - size.y, size.x, size.y);
            Rect chosen = a; string where = "top-left";
            if (!Clear(a))
            {
                if (Clear(b)) { chosen = b; where = "top-right"; }
                else
                {
                    // Below whatever is in the way at the left, if it still leaves the lower 40 % clear.
                    float y = a.yMin;
                    for (int i = 0; i < obstacleCount; i++) if (obstacles[i].Overlaps(a)) y = Mathf.Min(y, obstacles[i].yMin - m - size.y);
                    Rect c = new Rect(left, y, size.x, size.y);
                    if (y >= floor && Clear(c)) { chosen = c; where = "below-window"; }
                    else where = "top-left (crowded)";
                }
            }
            if (chosen.yMin < floor)
            {
                // Taller than the space: keep the top edge and cut the bottom (the text ends in an ellipsis).
                float h = Mathf.Max(40f * scale, chosen.yMax - floor);
                chosen = new Rect(chosen.x, chosen.yMax - h, chosen.width, h);
                panel.sizeDelta = new Vector2(chosen.width, h);
            }
            panel.anchoredPosition = new Vector2(Mathf.Round(chosen.x), Mathf.Round(chosen.y));
            Placement = where + " obstacles=" + obstacleCount;
            PanelRect = (int)chosen.x + "," + (int)(Screen.height - chosen.yMax) + "," + (int)chosen.width + "x" + (int)chosen.height + " (left,top,size; screen " + Screen.width + "x" + Screen.height + ", scale " + scale.ToString("0.##") + ")";
        }

        void HidePanel(string why = "hidden")
        {
            if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
            PanelVisible = false; HideReason = why;
        }

        // ============================================================== Quests page of the character sheet

        void PollQuestsPage()
        {
            QuestsStatusScreen qs = SingletonWindowBase<QuestsStatusScreen>.instance;
            GameManager gm = GameManager.Instance;
            bool open = qs != null && qs.gameObject != null && qs.gameObject.activeInHierarchy && qs.controller != null && qs.controller.scrollContext != null
                && gm != null && gm.CurrentGameView != "Stage";
            if (!open) { lastActiveContext = null; return; }
            if (!QebQuestHelper.On) { Unhook(); return; }
            Hook(qs);

            // Markers and the selected quest.
            lines.Clear();
            LineRoot(qs).GetComponentsInChildren(false, lines);
            Quest selected = null;
            for (int i = 0; i < lines.Count; i++)
            {
                QuestsLine line = lines[i];
                QuestsLine.Context ctx = line != null ? line.GetNavigationContext() as QuestsLine.Context : null;
                Quest q = ctx != null && ctx.data != null ? ctx.data.quest : null;
                if (q == null || line.titleText == null) continue;
                Mark(line, QebQuestHelper.IsTracked(q.ID));
                if (line.selected) selected = q;
            }
            LastPageSelection = selected != null ? selected.ID : "";

            string desc = selected != null && QebQuestHelper.IsTracked(selected.ID) ? "Stop tracking" : "Track quest";
            StatusScreensScreen ss = SingletonWindowBase<StatusScreensScreen>.instance;
            if (trackOption.Description != desc)
            {
                trackOption.Description = desc;
                if (ss != null) ss.updateMenuBar = true;
                relisten = 3;
            }
            NavigationContext active = NavigationController.instance != null ? NavigationController.instance.activeContext : null;
            if (!ReferenceEquals(active, lastActiveContext)) { lastActiveContext = active; relisten = 3; }
            if (relisten > 0 && ss != null && ss.menuOptionScroller != null && ss.menuOptionScroller.onSelected != null)
            {
                // The bar's listeners are replaced whenever it is rebuilt (StatusScreensScreen.Update): re-attach ours
                // for a few polls after anything that rebuilds it.
                relisten--;
                ss.menuOptionScroller.onSelected.RemoveListener(menuClick);
                ss.menuOptionScroller.onSelected.AddListener(menuClick);
            }
        }

        // FrameworkScroller parents its line clones under childRoot (FrameworkScroller.BeforeShow), not under itself.
        static Transform LineRoot(QuestsStatusScreen qs)
        {
            return qs.controller.childRoot != null ? qs.controller.childRoot.transform : qs.controller.transform;
        }

        void Mark(QuestsLine line, bool isTracked)
        {
            string t = line.titleText.text ?? "";
            bool has = t.EndsWith(Marker, StringComparison.Ordinal);
            if (isTracked && !has) { line.titleText.SetText(t + Marker); MarkersApplied++; }
            else if (!isTracked && has) line.titleText.SetText(t.Substring(0, t.Length - Marker.Length));
        }

        void Hook(QuestsStatusScreen qs)
        {
            NavigationContext sc = qs.controller.scrollContext;
            if (sc.commandHandlers == null) sc.commandHandlers = new Dictionary<string, Action>();
            Action a;
            if (!sc.commandHandlers.TryGetValue(QebQuestHelper.TrackCommand, out a) || a != trackAction) sc.commandHandlers[QebQuestHelper.TrackCommand] = trackAction;
            List<MenuOption> opts = sc.menuOptionDescriptions;
            if (opts == null) sc.menuOptionDescriptions = opts = new List<MenuOption>();
            bool mine = false;
            for (int i = opts.Count - 1; i >= 0; i--)
            {
                if (opts[i] == null || opts[i].InputCommand != QebQuestHelper.TrackCommand) continue;
                if (ReferenceEquals(opts[i], trackOption)) mine = true; else opts.RemoveAt(i);   // left by an earlier assembly
            }
            if (!mine)
            {
                opts.Add(trackOption);
                StatusScreensScreen ss = SingletonWindowBase<StatusScreensScreen>.instance;
                if (ss != null) ss.updateMenuBar = true;
                relisten = 3;
            }
            if (!ReferenceEquals(hookedScreen, qs)) { hookedScreen = qs; QuestsPageHooks++; }
        }

        void Unhook()
        {
            QuestsStatusScreen qs = hookedScreen;
            hookedScreen = null;
            if (qs == null || qs.controller == null || qs.controller.scrollContext == null) return;
            NavigationContext sc = qs.controller.scrollContext;
            Action a;
            if (sc.commandHandlers != null && sc.commandHandlers.TryGetValue(QebQuestHelper.TrackCommand, out a) && a == trackAction) sc.commandHandlers.Remove(QebQuestHelper.TrackCommand);
            if (sc.menuOptionDescriptions != null) sc.menuOptionDescriptions.Remove(trackOption);
            StatusScreensScreen ss = SingletonWindowBase<StatusScreensScreen>.instance;
            if (ss != null && ss.menuOptionScroller != null && ss.menuOptionScroller.onSelected != null) ss.menuOptionScroller.onSelected.RemoveListener(menuClick);
            lines.Clear();
            LineRoot(qs).GetComponentsInChildren(false, lines);
            for (int i = 0; i < lines.Count; i++) if (lines[i] != null && lines[i].titleText != null) Mark(lines[i], false);
        }

        static void OnMenuOptionSelected(FrameworkDataElement data)
        {
            if (instance != null && ReferenceEquals(data, instance.trackOption)) TrackSelectedOnQuestsPage();
        }

        /// <summary>The Quests page action (UI thread): track or stop tracking the highlighted quest.</summary>
        public static void TrackSelectedOnQuestsPage()
        {
            QebQuestHelperPanel self = instance;
            if (self == null || !QebQuestHelper.On) return;
            QuestsStatusScreen qs = SingletonWindowBase<QuestsStatusScreen>.instance;
            if (qs == null || qs.controller == null) return;
            self.lines.Clear();
            LineRoot(qs).GetComponentsInChildren(false, self.lines);
            for (int i = 0; i < self.lines.Count; i++)
            {
                QuestsLine line = self.lines[i];
                if (line == null || !line.selected) continue;
                QuestsLine.Context ctx = line.GetNavigationContext() as QuestsLine.Context;
                Quest q = ctx != null && ctx.data != null ? ctx.data.quest : null;
                if (q == null || q.Finished) return;
                if (QebQuestHelper.ToggleFromQuestsPage(q.ID)) PageToggles++;
                self.PollQuestsPage();     // markers and the bottom-bar text at once
                return;
            }
        }
    }
}
