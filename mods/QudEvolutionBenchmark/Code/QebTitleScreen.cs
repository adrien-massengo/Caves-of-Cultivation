// v0.5.4 Caves of Cultivation - main-menu title art.
//
// What the game does (VERIFIED_LOCAL, decompiled Assembly-CSharp 2.0.211.57 kept outside the repository, symbols
// re-checked by compiling against the installed 2.0.211.58 assembly):
//  * The main menu is the uGUI window Qud.UI.MainMenu (SingletonWindowBase<MainMenu>.instance). Its title logo is
//    image art under the public CanvasGroup field MainMenu.logoFader, which MainMenu.Show/DoIntroTween fade in.
//  * Mods are compiled by ModManager.Init (GameManager start-up coroutine) before XRLCore._Start shows the menu, and
//    ModManager.Init ends with ResetModSensitiveStaticCaches, which calls [ModSensitiveCacheInit] methods. Changing
//    the enabled mods from the Mods screen restarts the whole process (GameManager.Restart).
// What this file does (no Harmony, no base-game file, nothing saved):
//  * A DontDestroyOnLoad component polls a few times per second. While the mod option OptionQebTitleScreen is on
//    (default Yes) and the main menu exists, it adds ONE child Image ("QEB Cultivation Title") under the native logo
//    Image, over the native wordmark, with our original art (Title/QebTitleCavesOfCultivation.png, loaded by path; it is kept out
//    of Textures/ so the tile loader does not also import it), and hides the native logo pixels with
//    CanvasRenderer.SetAlpha(0). The child is anchored to the band of the native sprite where the "Caves of Qud"
//    wordmark is drawn (Placement), so it follows the native logo at every resolution and UI scale. The native Image keeps its sprite, rect, layout role and fade, so the menu layout,
//    buttons, navigation, version text, badges and background are untouched, and the art fades in with the logo.
//  * Turning the option off (or any error) destroys the child and puts the native alpha back: the original title is
//    shown again at once. Disabling or removing the mod restarts the game without this code: original title.
using System;
using System.IO;
using Qud.UI;
using UnityEngine;
using UnityEngine.UI;
using XRL;

namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebTitleBoot
    {
        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm != null) gm.uiQueue.queueTask(QebTitleScreen.Ensure);
            }
            catch (Exception x)
            {
                MetricsManager.LogWarning("QEB Title: boot failed; original title kept: " + x.Message);
            }
        }
    }

    public sealed class QebTitleScreen : MonoBehaviour
    {
        public const string Option = "OptionQebTitleScreen";
        public const string OverlayName = "QEB Cultivation Title";
        public const string ArtFolder = "Title";
        public const string ArtFile = "QebTitleCavesOfCultivation.png";
        // Placement. The native logo sprite ("logo", 2048x2048 in 2.0.211.58) is a square whose wordmark occupies a band
        // near its top; the Image shows it with preserveAspect inside a square rect. Word* is that band in sprite
        // coordinates (0..1 from the top-left, measured on native screenshots, see TITLE_SCREEN_REPORT.md). The art is
        // centred horizontally on the band, WidthFactor times as wide, at its own aspect ratio; its lower edge is at
        // ArtBottomV, just below the band, so the taller two-line art grows upward into the free space above the
        // wordmark and never reaches further toward the menu panel than the native logo does (800x600 is the tight case).
        public const float WordU0 = 0.206f, WordU1 = 0.779f, WordV0 = 0.070f, WordV1 = 0.143f;
        public const float WidthFactor = 1.0f;
        public const float ArtBottomV = 0.153f;

        static QebTitleScreen instance;

        // Diagnostics (read by the v0.5.4 title tests through reflection; never saved).
        public static bool Applied, Failed;
        public static int Applications, Restorations, Faults;
        public static string LastError = "", Target = "", Art = "";

        ModInfo mod;
        Texture2D texture;
        Sprite sprite;
        bool artTried;
        Image native;
        GameObject overlay;
        float nativeAlpha = 1f;
        float next;
        int misses;

        public static void Ensure()
        {
            try
            {
                if (instance != null) return;
                GameObject go = new GameObject("QEB Title Screen");
                UnityEngine.Object.DontDestroyOnLoad(go);
                instance = go.AddComponent<QebTitleScreen>();
                instance.mod = ModManager.GetMod(typeof(QebTitleScreen).Assembly);
                MetricsManager.LogInfo("QEB Title: component attached.");
            }
            catch (Exception x)
            {
                Failed = true; LastError = x.Message;
                MetricsManager.LogWarning("QEB Title: attach failed; original title kept: " + x.Message);
            }
        }

        bool Wanted()
        {
            if (Failed || mod == null || !mod.IsEnabled) return false;
            try { return !string.Equals(XRL.UI.Options.GetOption(Option, "Yes"), "No", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return true; }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            // Every frame, cheaply: while the art is shown, keep the native logo hidden even in the frame the menu
            // is shown again (the option lookup and the search stay on the 0.2 s poll below).
            try { if (overlay != null && native != null && native.canvasRenderer.GetAlpha() != 0f) native.canvasRenderer.SetAlpha(0f); }
            catch (Exception) { }
            if (now < next) return;
            next = now + 0.2f;
            try
            {
                MainMenu menu = SingletonWindowBase<MainMenu>.instance;
                if (!Wanted()) { if (overlay != null || Applied) Restore(Failed ? "error" : "option off"); }
                else if (menu != null && menu.gameObject.activeInHierarchy) Apply(menu);
                // A hidden menu keeps the art: it is a child of the menu and is hidden with it.
            }
            catch (Exception x)
            {
                Failed = true; Faults++; LastError = x.Message;
                try { Restore("error"); } catch (Exception) { }
                MetricsManager.LogWarning("QEB Title: disabled after an error; original title kept: " + x);
            }
        }

        void OnDestroy()
        {
            try { Restore("destroyed"); } catch (Exception) { }
            if (instance == this) instance = null;
        }

        void Apply(MainMenu menu)
        {
            if (overlay != null && native != null)
            {
#if !VERSION_1_0
                // 2.0.213: the logo art can be switched (OptionMainMenuLogo2); never stay over a logo that is no longer
                // the shown Classic/Modern one (the Diaspora logo always stays native).
                if (!native.gameObject.activeInHierarchy || OtherLogoShown(menu)) { Restore("native logo changed"); return; }
#endif
                // Already shown: keep the native logo hidden (a rebuild never resets CanvasRenderer alpha, but be safe).
                if (native.canvasRenderer.GetAlpha() != 0f) native.canvasRenderer.SetAlpha(0f);
                return;
            }
            if (overlay != null || Applied) Restore("target lost");
#if !VERSION_1_0
            if (OtherLogoShown(menu)) { misses = 0; return; }              // Diaspora logo art shown: native title
#endif
            Image logo = FindLogo(menu);
            if (logo == null)
            {
                // The menu may still be building its children: retry for about ten seconds of visible menu, then give up.
                if (++misses >= 50) Fail("native logo image not found under MainMenu.logoFader");
                return;
            }
            if (!LoadArt()) return;

            overlay = new GameObject(OverlayName, typeof(RectTransform));
            overlay.layer = logo.gameObject.layer;
            RectTransform rt = (RectTransform)overlay.transform;
            rt.SetParent(logo.rectTransform, false);
            Rect box = Placement(logo, (float)texture.width / texture.height);
            rt.anchorMin = box.min;
            rt.anchorMax = box.max;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            LayoutElement le = overlay.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            Image img = overlay.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.type = Image.Type.Simple;

            native = logo;
            nativeAlpha = logo.canvasRenderer.GetAlpha();
            logo.canvasRenderer.SetAlpha(0f);
            Applied = true; Applications++;
            Target = Path(logo.transform) + " sprite=" + (logo.sprite != null ? logo.sprite.name : "null") + " rect=" + logo.rectTransform.rect.width + "x" + logo.rectTransform.rect.height;
            MetricsManager.LogInfo("QEB Title: Caves of Cultivation title shown over " + Target + "; art " + Art);
        }

        void Restore(string why)
        {
            bool had = overlay != null || Applied;
            if (overlay != null) { Destroy(overlay); overlay = null; }
            if (native != null) native.canvasRenderer.SetAlpha(nativeAlpha);
            native = null;
            if (had)
            {
                Applied = false; Restorations++;
                MetricsManager.LogInfo("QEB Title: original title restored (" + why + ").");
            }
        }

        void Fail(string why)
        {
            Failed = true; LastError = why;
            MetricsManager.LogWarning("QEB Title: " + why + "; original title kept.");
        }

        // Anchor box (normalised in the native Image rect, y up) for the art: the wordmark band of the native sprite,
        // widened by WidthFactor, at the art's aspect, mapped through the native preserveAspect letterboxing.
        static Rect Placement(Image logo, float artAspect)
        {
            Rect r = logo.rectTransform.rect;
            float sw = logo.sprite.rect.width, sh = logo.sprite.rect.height;
            float bw = (WordU1 - WordU0) * sw * WidthFactor, bh = bw / artAspect;
            float cx = (WordU0 + WordU1) / 2f * sw, cy = ArtBottomV * sh - bh / 2f;
            float u0 = (cx - bw / 2f) / sw, u1 = (cx + bw / 2f) / sw, v0 = (cy - bh / 2f) / sh, v1 = (cy + bh / 2f) / sh;
            // drawn sprite area inside the rect (preserveAspect letterboxing); the whole rect when aspects match
            float ra = r.height > 0f ? r.width / r.height : 1f, sa = sw / sh, dx0 = 0f, dx1 = 1f, dy0 = 0f, dy1 = 1f;
            if (logo.preserveAspect && ra > sa * 1.001f) { float k = sa / ra; dx0 = (1f - k) / 2f; dx1 = 1f - dx0; }
            else if (logo.preserveAspect && ra < sa / 1.001f) { float k = ra / sa; dy0 = (1f - k) / 2f; dy1 = 1f - dy0; }
            float ax0 = dx0 + u0 * (dx1 - dx0), ax1 = dx0 + u1 * (dx1 - dx0);
            float ay0 = dy1 - v1 * (dy1 - dy0), ay1 = dy1 - v0 * (dy1 - dy0);
            return Rect.MinMaxRect(ax0, ay0, ax1, ay1);
        }

        // The native logo: the largest sprite-bearing Image under MainMenu.logoFader (our own child excluded).
        static Image FindLogo(MainMenu menu)
        {
            if (menu.logoFader == null) return null;
            Image best = null; float area = 0f;
            foreach (Image i in menu.logoFader.GetComponentsInChildren<Image>(true))
            {
                if (i == null || i.sprite == null || i.gameObject.name == OverlayName) continue;
#if !VERSION_1_0
                // 2.0.213: only the logo actually shown, never one under the Diaspora logo art, and only a square sprite
                // (the wordmark band constants above are measured on the square 2.0.211 logo sprite).
                if (!i.gameObject.activeInHierarchy || UnderOtherLogo(menu, i.transform)) continue;
                if (Mathf.Abs(i.sprite.rect.width - i.sprite.rect.height) > 0.01f * Mathf.Max(1f, i.sprite.rect.width)) continue;
#endif
                Rect r = i.rectTransform.rect;
                float a = Mathf.Abs(r.width * r.height);
                if (a > area) { area = a; best = i; }
            }
            return best;
        }

#if !VERSION_1_0
        // v0.6.1.5 (game 2.0.213, VERIFIED_LOCAL Qud.UI.MainMenu.Show): MainMenu.logos[0] is shown for
        // OptionMainMenuLogo2 "Modern", logos[1] for "Diaspora" (Base/Options.xml: values Classic,Diaspora, default
        // Diaspora); MainMenu.diasporaCard is the DLC store/notice card. The title art is placed only over the
        // Classic/Modern logo; while any other entry of MainMenu.logos is shown the native title stays untouched.
        static bool OtherLogoShown(MainMenu menu)
        {
            GameObject[] logos = menu.logos;
            if (logos == null) return false;
            for (int k = 1; k < logos.Length; k++)
                if (logos[k] != null && logos[k].activeInHierarchy) return true;
            return false;
        }

        static bool UnderOtherLogo(MainMenu menu, Transform t)
        {
            GameObject[] logos = menu.logos;
            if (logos == null) return false;
            for (int k = 1; k < logos.Length; k++)
                if (logos[k] != null && t.IsChildOf(logos[k].transform)) return true;
            if (menu.diasporaCard != null && t.IsChildOf(menu.diasporaCard.transform)) return true;
            return false;
        }
#endif

        bool LoadArt()
        {
            if (sprite != null) return true;
            if (artTried) return false;
            artTried = true;
            string root = mod != null ? mod.Path : null;
            if (string.IsNullOrEmpty(root)) { Fail("mod path not found"); return false; }
            string file = System.IO.Path.Combine(System.IO.Path.Combine(root, ArtFolder), ArtFile);
            if (!File.Exists(file)) { Fail("title art missing: " + file); return false; }
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!ImageConversion.LoadImage(t, File.ReadAllBytes(file), false) || t.width < 64 || t.height < 16)
            {
                Destroy(t); Fail("title art unreadable: " + file); return false;
            }
            t.name = "QebTitleCavesOfCultivation";
            t.filterMode = FilterMode.Trilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.anisoLevel = 4;
            t.Apply(true, true);
            texture = t;
            sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = "QebTitleCavesOfCultivation";
            Art = t.width + "x" + t.height + " mips=" + t.mipmapCount;
            return true;
        }

        static string Path(Transform t)
        {
            string p = t.name;
            for (Transform u = t.parent; u != null; u = u.parent) p = u.name + "/" + p;
            return p;
        }
    }
}
