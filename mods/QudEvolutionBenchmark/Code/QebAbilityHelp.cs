using System;
using System.Collections.Generic;
using System.Text;
using ConsoleLib.Console;
using Qud.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XRL;
using XRL.Core;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;

// v0.5.6 ability help (Options > Caves of Cultivation, section Interface and Information > OptionQebAbilityHelp, default Yes):
// pointing at an ability-bar button with the mouse, or moving the keyboard/gamepad selection to one, shows a short
// explanation above the bar. Original implementation, no Harmony, no saved state. MIT licence like the rest of the mod.
//
// Game symbols (VERIFIED_LOCAL, game build 2.0.211.58 decompile, <private build cache>):
//   * Qud.UI.AbilityBar : SingletonWindowBase<AbilityBar> (public static instance); WindowBase.Visible (active and
//     canvas enabled), WindowBase.canvas; AbilityBar.ButtonArea (public RectTransform, parent of the buttons; the bar
//     destroys foreign children of ButtonArea, so nothing is ever parented there). AbilityBar.Update only handles
//     the "Next/Previous Ability" commands while GameManager.CurrentGameView == "Stage".
//   * Qud.UI.AbilityBarButton: public string command (= ActivatedAbilityEntry.Command, set in AbilityBar.Update),
//     public bool _highlighted (the keyboard/gamepad selection; only set when "Use Ability" is mapped),
//     public TextMeshProUGUI Text (its font is reused).
//   * XRL.World.Parts.ActivatedAbilities.GetAbilityByCommand(string); ActivatedAbilityEntry: DisplayName, Class,
//     Description (filled from the "ActivatedAbility.<command>" template by AddAbility when none is given),
//     DisabledMessage, Enabled, Toggleable, ToggleState, Cooldown (segments; the current remaining cooldown),
//     CooldownRounds (= ceil(Cooldown / 10)), IsAttack, IsRealityDistortionBased, IsWorldMapUsable, ID.
//     The entry does NOT store the total cooldown, a range or a cost, so none is shown.
//   * BaseMutation.ActivatedAbilityID (Guid) links a mutation to its ability; BaseMutation.GetDescription().
//   * Qud.UI.RTF.FormatToRTF(string, opacity, blockWrap, strip) turns {{X|...}} markup into TMP rich text (the bar
//     itself converts on the game thread in its after-render callback).
//   * XRLCore.RegisterAfterRenderCallback (game thread; the idle loop renders continuously).
//   * GameManager.Instance.uiQueue / CurrentGameView; Options.MouseInput.
// Threads: the UI component only reads Unity objects and publishes the wanted command; the game-thread after-render
// callback reads the player's ability and publishes finished rich text under a lock.
namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebAbilityHelpBoot
    {
        static bool renderHooked;   // no remove API for after-render callbacks: hooked once per process

        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                if (!renderHooked) { XRLCore.RegisterAfterRenderCallback(QebAbilityHelp.AfterRender); renderHooked = true; }
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.uiQueue != null) gm.uiQueue.queueTask(QebAbilityHelp.Ensure);
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB ability help: start-up failed: " + x.Message); }
        }
    }

    public sealed class QebAbilityHelp : MonoBehaviour
    {
        const int PollFrames = 3, MaxDescriptionChars = 420;
        const float SelectionSeconds = 6f, IdleMouseSeconds = 30f, BaseFont = 15f, Pad = 8f, MaxWidth = 560f;
        static QebAbilityHelp instance;

        // Diagnostics (read by the test controller; never saved).
        public static int Shown;
        public static string LastText = "";

        // UI thread -> game thread
        static volatile string wanted;
        // game thread -> UI thread (under gate)
        static readonly object gate = new object();
        static string builtFor, builtRtf;
        static int builtSerial;
        // game thread only
        static string lastBuiltCmd; static int lastBuiltAt;
        static bool gameFaulted;

        Canvas canvas; RectTransform panel; TextMeshProUGUI text;
        int frame, shownSerial = -1, lastChildCount = -1;
        string shownFor, lastSelected;
        float selectionUntil, mouseMovedAt;
        Vector3 lastMouse;
        bool faulted, primed, mouseBroken;
        readonly Vector3[] corners = new Vector3[4];

        public static void Ensure()
        {
            try
            {
                if (instance != null) return;
                var go = new UnityEngine.GameObject("QEB Ability Help");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<QebAbilityHelp>();
                MetricsManager.LogInfo("QEB ability help: ready (option " + QebPresentationOptions.AbilityHelp + ").");
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB ability help: attach failed: " + x.Message); }
        }

        void OnDestroy() { if (instance == this) instance = null; wanted = null; }

        // ---- UI thread ----
        void Update()
        {
            if (faulted || ++frame % PollFrames != 0) return;
            try { Poll(); }
            catch (Exception x)
            {
                faulted = true; wanted = null;
                Hide();
                MetricsManager.LogWarning("QEB ability help: disabled for this session after an error: " + x);
            }
        }

        void Poll()
        {
            if (!QebPresentationOptions.AbilityHelpOn || QebCompat.StepAsideAbilityHelp) { Idle(); return; }
            GameManager gm = GameManager.Instance;
            AbilityBar bar = SingletonWindowBase<AbilityBar>.instance;
            if (gm == null || gm.CurrentGameView != "Stage" || bar == null || !bar.Visible || bar.ButtonArea == null) { Idle(); return; }
            Canvas root = bar.canvas != null ? bar.canvas.rootCanvas : null;
            if (root == null) { Idle(); return; }
            Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;

            // Hover counts while the pointer was moved recently, so a mouse left resting on the bar does not pin a panel.
            Vector3 mouse = lastMouse;
            if (!mouseBroken)
            {
                try { mouse = Input.mousePosition; }
                catch (Exception) { mouseBroken = true; MetricsManager.LogWarning("QEB ability help: no legacy mouse position; selection help only."); }
            }
            if ((mouse - lastMouse).sqrMagnitude > 0.5f) { lastMouse = mouse; mouseMovedAt = Time.unscaledTime; }
            bool mouseLive = !mouseBroken && XRL.UI.Options.MouseInput && Time.unscaledTime - mouseMovedAt < IdleMouseSeconds;

            Transform area = bar.ButtonArea;
            AbilityBarButton hovered = null, selected = null;
            int count = area.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform t = area.GetChild(i);
                if (!t.gameObject.activeInHierarchy) continue;
                AbilityBarButton b = t.GetComponent<AbilityBarButton>();
                if (b == null || string.IsNullOrEmpty(b.command)) continue;
                if (b._highlighted && selected == null) selected = b;
                if (mouseLive && hovered == null && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)t, mouse, cam)) hovered = b;
            }

            // A changed selection (not a rebuilt bar) shows its help for a few seconds.
            string sel = selected != null ? selected.command : null;
            if (sel != lastSelected)
            {
                if (primed && sel != null && count == lastChildCount) selectionUntil = Time.unscaledTime + SelectionSeconds;
                lastSelected = sel;
            }
            primed = true; lastChildCount = count;

            AbilityBarButton target = hovered ?? (selected != null && Time.unscaledTime < selectionUntil ? selected : null);
            if (target == null) { wanted = null; HidePanel(); return; }
            wanted = target.command;

            string rtf = null; int serial;
            lock (gate) { if (builtFor == target.command) rtf = builtRtf; serial = builtSerial; }
            if (rtf == null) { HidePanel(); return; }   // the game thread fills it on its next render
            Show(root, cam, bar, target, rtf, serial);
        }

        // Option off, bar hidden or another screen: forget the selection baseline too.
        void Idle()
        {
            wanted = null; lastSelected = null; primed = false; selectionUntil = 0;
            HidePanel();
        }

        void Build(TMP_FontAsset font)
        {
            var go = new UnityEngine.GameObject("QEB Ability Help Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;      // own canvas: no mask clips it; no raycaster: no clicks taken
            canvas.overrideSorting = true;

            var p = new UnityEngine.GameObject("Panel", typeof(RectTransform));
            p.transform.SetParent(go.transform, false);
            panel = (RectTransform)p.transform;
            panel.anchorMin = panel.anchorMax = Vector2.zero; panel.pivot = Vector2.zero;
            Image bg = p.AddComponent<Image>();
            bg.color = new Color(0.055f, 0.06f, 0.07f, 0.94f);
            bg.raycastTarget = false;

            var tgo = new UnityEngine.GameObject("Text", typeof(RectTransform));
            tgo.transform.SetParent(p.transform, false);
            var tr = (RectTransform)tgo.transform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.pivot = new Vector2(0, 1);
            text = tgo.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.richText = true;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.color = new Color(0.82f, 0.84f, 0.80f, 1f);
            p.SetActive(false);
        }

        void Show(Canvas root, Camera cam, AbilityBar bar, AbilityBarButton target, string rtf, int serial)
        {
            if (panel == null) Build(target.Text != null ? target.Text.font : null);
            float scale = Mathf.Max(0.5f, root.scaleFactor);
            canvas.sortingOrder = root.sortingOrder + 10;

            bar.ButtonArea.GetWorldCorners(corners);
            Vector2 areaTopLeft = RectTransformUtility.WorldToScreenPoint(cam, corners[1]);
            Vector2 areaTopRight = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            ((RectTransform)target.transform).GetWorldCorners(corners);
            Vector2 buttonLeft = RectTransformUtility.WorldToScreenPoint(cam, corners[1]);

            bool changed = shownFor != target.command || shownSerial != serial || !panel.gameObject.activeSelf;
            if (changed)
            {
                text.fontSize = BaseFont * scale;
                text.text = rtf;
                float pad = Pad * scale;
                float maxW = Mathf.Min(MaxWidth * scale, Mathf.Max(200f * scale, areaTopRight.x - areaTopLeft.x));
                // Never past 45 % of the screen height (the map centre stays clear), at most 35 % tall.
                float maxH = Mathf.Max(60f * scale, Mathf.Min(Screen.height * 0.35f, Screen.height * 0.45f - areaTopLeft.y - 6f * scale));
                Vector2 pref = text.GetPreferredValues(rtf, maxW - 2 * pad, 0);
                float w = Mathf.Min(maxW, pref.x + 2 * pad);
                float h = Mathf.Min(maxH, text.GetPreferredValues(rtf, w - 2 * pad, 0).y + 2 * pad);
                panel.sizeDelta = new Vector2(w, h);
                ((RectTransform)text.transform).offsetMin = new Vector2(pad, pad);
                ((RectTransform)text.transform).offsetMax = new Vector2(-pad, -pad);
                if (shownFor != target.command || !panel.gameObject.activeSelf) Shown++;
                shownFor = target.command; shownSerial = serial;
                LastText = ConsoleLib.Console.ColorUtility.StripFormatting(StripTags(rtf));
            }
            // Just above the bar, aligned with the button, kept on screen; it never reaches the middle of the map.
            float x = Mathf.Clamp(buttonLeft.x, 2f, Mathf.Max(2f, Screen.width - panel.sizeDelta.x - 2f));
            panel.anchoredPosition = new Vector2(x, areaTopLeft.y + 6f * scale);
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
        }

        void HidePanel()
        {
            if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
            shownFor = null;
        }
        void Hide() { try { HidePanel(); } catch (Exception) { } }

        static string StripTags(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            bool tag = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '<') { tag = true; continue; }
                if (c == '>' && tag) { tag = false; continue; }
                if (!tag) sb.Append(c);
            }
            return sb.ToString();
        }

        // ---- game thread ----
        internal static void AfterRender(XRLCore core, ScreenBuffer buffer)
        {
            string cmd = wanted;
            if (cmd == null || gameFaulted) return;
            int now = Environment.TickCount;
            if (cmd == lastBuiltCmd && unchecked(now - lastBuiltAt) < 250) return;   // cooldowns refresh 4 times a second
            bool newHover = cmd != lastBuiltCmd;
            lastBuiltCmd = cmd; lastBuiltAt = now;
            try
            {
                XRL.World.GameObject player = The.Player;
                if (newHover && player != null) RefreshDescriptions(player);
                ActivatedAbilities abilities = player != null ? player.ActivatedAbilities : null;
                ActivatedAbilityEntry entry = abilities != null ? abilities.GetAbilityByCommand(cmd) : null;
                string markup = entry != null ? Describe(player, entry) : null;
                string rtf = markup != null ? Qud.UI.RTF.FormatToRTF(markup) : null;
                lock (gate)
                {
                    if (builtFor != cmd || builtRtf != rtf) builtSerial++;
                    builtFor = cmd; builtRtf = rtf;
                }
            }
            catch (Exception x)
            {
                gameFaulted = true;
                MetricsManager.LogWarning("QEB ability help: disabled for this session after an error: " + x);
            }
        }

        // An ability's stored Description is built without values (ActivatedAbilities.AddAbility: Template.Build(null)),
        // so "+<stat Name=Multiplier/>% move speed" reads "+% move speed". The game fills the values when its Abilities
        // screen opens: XRL.UI.AbilityManager sends BeforeAbilityManagerOpenEvent.Check(The.Player) and each part
        // answers with DescribeMyActivatedAbility(ID, CollectStats) (VERIFIED_LOCAL 2.0.211.58: XRL.World.
        // BeforeAbilityManagerOpenEvent, XRL.World.Parts.Run.HandleEvent). The handlers only rebuild ability
        // descriptions/names (74 handlers reviewed), so sending the same event once per new hover is what the game does.
        static void RefreshDescriptions(XRL.World.GameObject player)
        {
            if (describeFaulted) return;
            try { XRL.World.BeforeAbilityManagerOpenEvent.Check(player); }
            catch (Exception x)
            {
                describeFaulted = true;   // keep showing the stored descriptions
                MetricsManager.LogWarning("QEB ability help: description refresh disabled after an error: " + x.Message);
            }
        }

        static bool describeFaulted;

        static string Describe(XRL.World.GameObject player, ActivatedAbilityEntry e)
        {
            var sb = new StringBuilder(256);
            sb.Append("{{W|").Append(string.IsNullOrEmpty(e.DisplayName) ? e.Command : e.DisplayName).Append("}}");
            if (!string.IsNullOrEmpty(e.Class)) sb.Append("  {{K|").Append(e.Class).Append("}}");
            if (e.Toggleable) sb.Append("  {{K|[}}").Append(e.ToggleState ? "{{g|on}}" : "{{y|off}}").Append("{{K|]}}");
            sb.Append('\n');
            if (!e.Enabled)
            {
                sb.Append("{{R|Unavailable}}");
                if (!string.IsNullOrEmpty(e.DisabledMessage)) sb.Append(" {{K|-}} ").Append(e.DisabledMessage);
            }
            else if (e.Cooldown > 0) sb.Append("{{C|Cooling down:}} ").Append(e.CooldownRounds).Append(e.CooldownRounds == 1 ? " round left" : " rounds left");
            else sb.Append("{{G|Ready}}");
            if (e.IsAttack) sb.Append("  {{K|attack}}");
            if (e.IsRealityDistortionBased) sb.Append("  {{K|reality distortion}}");
            if (e.IsWorldMapUsable) sb.Append("  {{K|usable on the world map}}");
            string desc = e.Description;
            if (string.IsNullOrEmpty(desc) || desc[0] == '<') desc = MutationDescription(player, e.ID);
            if (!string.IsNullOrEmpty(desc))
            {
                desc = desc.Trim();
                if (desc.Length > MaxDescriptionChars)
                {
                    // Too long: plain text (so no markup is cut in half), shortened at a word boundary.
                    desc = ConsoleLib.Console.ColorUtility.StripFormatting(desc).Trim();
                    if (desc.Length > MaxDescriptionChars)
                    {
                        int cut = desc.LastIndexOf(' ', MaxDescriptionChars - 3);
                        desc = desc.Substring(0, cut > 200 ? cut : MaxDescriptionChars - 3) + "...";
                    }
                }
                sb.Append('\n').Append(desc);
            }
            return sb.ToString();
        }

        // The ability's own description is missing: the mutation that owns it (BaseMutation.ActivatedAbilityID).
        static string MutationDescription(XRL.World.GameObject player, Guid id)
        {
            if (player == null || id == Guid.Empty) return null;
            Mutations part = player.GetPart<Mutations>();
            if (part == null || part.MutationList == null) return null;
            List<BaseMutation> list = part.MutationList;
            for (int i = 0; i < list.Count; i++)
            {
                BaseMutation m = list[i];
                if (m == null || m.ActivatedAbilityID != id) continue;
                string d = null;
                try { d = m.GetDescription(); } catch (Exception) { }
                return string.IsNullOrEmpty(d) || d[0] == '<' ? null : d;
            }
            return null;
        }
    }
}
