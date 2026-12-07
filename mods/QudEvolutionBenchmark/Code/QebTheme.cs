// v0.5.6 "Amber" interface theme (option OptionQebInterfaceTheme: "Game default" / "Amber"; read through
// QebPresentationOptions.AmberTheme). Original implementation: no Harmony, no saved state, UI thread only.
//
// WHAT IT DOES
//   A single DontDestroyOnLoad MonoBehaviour ("QEB Amber Theme") walks the interface canvases at a modest cadence and
//   moves the game's cool teal/cyan interface chrome onto a warm bronze -> amber -> gold ramp, keeping each colour's
//   HSV value (brightness) so contrast and every light/dark distinction stay as the game drew them.
//
// PALETTE (own design; value-indexed ramp, hue warms from bronze to gold as brightness rises)
//   Ramp anchors (value -> hue, saturation):  0.00 -> 27 deg, 0.78 | 0.25 -> 30 deg, 0.74 | 0.50 -> 35 deg, 0.66 |
//                                             0.75 -> 39 deg, 0.56 | 1.00 -> 43 deg, 0.40
//   Saturation of the result = ramp saturation x (0.4 + 0.6 x clamp01((source saturation - 0.08) / 0.35)), so pale
//   grey-teal greys become warm greys and strongly tinted chrome becomes full amber.
//   Role swatches (full strength, Python colorsys check of the same formula):
//     panel fill    v0.12  #1F1207      panel inset  v0.20  #33200D      frame dark   v0.32  #523617
//     frame line    v0.45  #735125      accent       v0.62  #9E793D      light accent v0.80  #CCA860
//     highlight     v0.95  #F2D38A
//   Examples: game 'k' #0F3B3A -> #3B250F, 'K' #155352 -> #533718, 'c' #40A4B9 -> #B99350, 'C' #77BFCF -> #CFAB64;
//   Evolution page Surface #0A1F20 -> #201308, Inset #102B2C -> #2C1B0B, Hover #1F3E3C -> #3E2710,
//   Focus #284D49 -> #4D3215, Muted #A3C3B8 -> #C3AF89. QebTheme.Palette lists the seven role swatches at run time.
//
// WHAT IS RECOLOURED (all rules are evaluated per element; anything that fails a rule is left exactly as it is)
//   Teal family test: HSV hue 140..215 deg, saturation > 0.08 and <= 0.90, value >= 0.03, alpha > 0.
//     (Saturation above 0.90 is excluded: fully saturated blues/cyans such as 'B' #0096FF are content colours. The cap
//     was 0.80 until the native check showed the target/effects strip "Target Area" #083433 at 0.85.)
//   * UnityEngine.UI.Image colour (Image.color) when it passes the teal test, on Images whose material uses the
//     default UI shader or the game's flat panel shader "UI/Textured-Overlay" (tile icons drawn with the game's
//     "UI Tile Material" / ThreeColor shaders, any other custom-shader image, RawImage and every other Graphic type
//     are never touched). The large interface panels (side dock, log and minimap headers, HP/XP bar backgrounds,
//     ability bar sections, status bar background) are sprite-less Images on "UI/Textured-Overlay" tinted by their
//     colour (VERIFIED_LOCAL, native hit test 2026-12-07, evidence/v056/native/theme-H2); without it the theme only
//     reached small elements. Sprite copies stay limited to default-shader Images.
//   * Image sprites: a recoloured COPY of a sprite (built once per source sprite, bounded cache) when at least 2% (and
//     at least 4) of its opaque pixels pass the teal test; only those pixels change. Not for sprites that are trimmed,
//     tightly packed or rotated in an atlas, larger than 512x512, or whose name looks like content art (contains '/',
//     '\', "tile", "logo", "splash", "title", "portrait", "creature", "map", "font"). While the Xuanhuan companion's
//     own interface re-skin (OptionQxvUiTheme) is on, sprites it replaces (its UiTheme/Sprites names on standalone
//     textures) are left to it.
//   * Selectable state colours (ColorBlock) and SpriteSwap state sprites, by the same rules.
//   * Shadow/Outline effectColor, by the colour rule.
//   * Text base colour (TextMeshPro TMP_Text.color, legacy UnityEngine.UI.Text.color, and the UITextSkin.color field
//     that re-applies it) ONLY for distinctly cyan chrome text: teal test plus saturation > 0.20 and value >= 0.35,
//     or exactly the Evolution page's own "Muted" label colour #A3C3B8. Text markup colours (rich-text tags inside the
//     string: item quality, warnings, damage, hostility, elements) are never touched; the game's body text grey 'y'
//     (#B1C9C3 / UITextSkin default) has saturation 0.12 and is therefore preserved.
//   Always preserved, by exact RGB: the Evolution page's semantic colours (jade primary lane #7ADDC7 and "met" text,
//   Holy gold #F0CE6E, Demonic crimson #D65460, warning #F6CF7B, sealed ink #606E6C and #343E3D).
//   Never touched: map tiles and world sprites (ex3DSprite2, not UI Graphics), anything outside a Canvas, prefab assets.
//
// LIFECYCLE
//   Boot: [HasModSensitiveStaticCache]/[ModSensitiveCacheInit] QebThemeBoot.Init queues QebTheme.Ensure on
//   GameManager.Instance.uiQueue (same pattern as the companion's QxvBoot). A component left by an earlier load of
//   the mod's assembly is found by name and destroyed (its OnDestroy restores what it changed). A reload of the same
//   assembly restores everything and clears every cache.
//   Option read every 0.25 s (shared 250 ms cached reader). "Game default", Bright Qud stepping in
//   (QebCompat.StepAsideTheme, logged once), a change of the companion's OptionQxvUiTheme, an error, or OnDestroy:
//   every recorded colour/sprite/state is put back when it still holds our value (a value the game has since set
//   itself is kept), one sweep puts back clones of themed objects, the recoloured sprite copies and their textures
//   are destroyed and all caches cleared. While off, Update costs one float comparison per frame.
//
// PERFORMANCE
//   Discovery: root canvases (Object.FindObjectsByType<Canvas>, inactive included, so screens that are built but
//   hidden are themed before they are shown) -> Component.GetComponentsInChildren(true, reusable list). The scan
//   interval adapts to its own cost: clamp(scan ms x 40, 0.5 s, 3 s) (about 2.5% of frame time at most).
//   No per-frame scans: LateUpdate only re-checks up to 200 of OUR OWN records per frame (round robin) so a colour the
//   game resets (repaint, state change) is re-themed before it is seen. An element the game rewrites more than 20
//   times in 2 s (a per-frame writer) is left native (no flip-flop). Sprite copies: at most 12 built per scan, at most 512 alive, readback
//   once per source sprite. Records bounded (40000 graphics, 8000 selectables/effects, 4096 sprite decisions,
//   4096 reverse colours); destroyed objects are pruned every 10 s.
//
// SYMBOLS (VERIFIED_LOCAL, 2026-12-07, build 2.0.211.58, Unity 6000.0.77f1; ilspycmd decompiles in
// <private build cache> and .../decompiled/):
//   UnityEngine.UI: Graphic.color (virtual get/set), Graphic.material, Graphic.defaultGraphicMaterial,
//     Image.sprite (get/set), Image.material (override), Selectable.colors/spriteState/transition,
//     ColorBlock.normalColor/highlightedColor/pressedColor/selectedColor/disabledColor + operator ==,
//     SpriteState.highlightedSprite/pressedSprite/selectedSprite/disabledSprite + Equals, Shadow.effectColor,
//     Text (legacy), RawImage (excluded).  TMPro.TMP_Text : MaskableGraphic, color override.
//   UnityEngine: Object.FindObjectsByType<T>(FindObjectsInactive, FindObjectsSortMode), Object.GetInstanceID,
//     Object.Destroy, Object.DontDestroyOnLoad, GameObject.Find(string), GameObject.AddComponent<T>,
//     Component.GetComponentsInChildren<T>(bool, List<T>), Component.GetComponentInParent<T>(bool),
//     Canvas (UIModule), Sprite.rect/textureRect/textureRectOffset/packed/packingMode/packingRotation/border/pivot/
//     pixelsPerUnit/texture, Sprite.Create(Texture2D, Rect, Vector2, float, uint, SpriteMeshType, Vector4),
//     Texture.isDataSRGB/filterMode/wrapMode, Texture2D(int,int,TextureFormat,bool mipChain,bool linear),
//     Texture2D.ReadPixels(Rect,int,int)/GetPixels32/SetPixels32/Apply(bool,bool),
//     Graphics.Blit(Texture, RenderTexture, Vector2 scale, Vector2 offset), RenderTexture.GetTemporary(int,int,int,
//     RenderTextureFormat,RenderTextureReadWrite)/ReleaseTemporary/active.
//   Game: GameManager.Instance, GameManager.uiQueue (ThreadTaskQueue.queueTask(Action,int)),
//     XRL.HasModSensitiveStaticCacheAttribute, XRL.ModSensitiveCacheInitAttribute, XRL.UI.UITextSkin.color (public
//     field re-applied to its TMP in Apply()), UIThreeColorProperties (sets "UI Tile Material" on tile images: why
//     non-default shaders are skipped), XRL.ModManager.ActiveMods, ModInfo.ID (manifest ID with non-word characters
//     removed: "qeb.visual.xuanhuan" -> "qebvisualxuanhuan") and ModInfo.Path.
//   Companion: src/QebXuanhuanVisual/Code/QxvUiTheme.cs replaces whole standalone chrome textures in place by sprite
//     name and remaps exact Image tints; this component never copies those sprites while that option is on, and
//     neither side matches the other's output colours, so they never alternate.
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XRL;
using XRL.UI;

namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebThemeBoot
    {
        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm != null) gm.uiQueue.queueTask(QebTheme.Ensure);
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB theme: boot failed; native interface kept: " + x.Message); }
        }
    }

    public sealed class QebTheme : MonoBehaviour
    {
        const string ObjectName = "QEB Amber Theme";
        const string QxvOption = "OptionQxvUiTheme";
        const string QxvMirrorName = "QXV Legacy Mirror";
        const float HueMin = 140f, HueMax = 215f, SatMin = 0.08f, SatMax = 0.90f;
        const int MaxGraphics = 40000, MaxOther = 8000, MaxSpriteDecisions = 4096, MaxCopies = 512, MaxReverse = 4096;
        const int BuildsPerScan = 12, WatchPerFrame = 200, MaxSpritePixels = 512 * 512;
        const int FightLimit = 20; const float FightWindow = 2f;

        // Diagnostics (read by tests; never saved).
        public static int Recoloured, SpritesBuilt, Restored, Tracked, GaveUp, Faults;
        public static bool Active, SteppedAside, Failed;
        public static float LastScanMs;
        public static string LastError = "";

        static QebTheme instance;

        // ---- palette ------------------------------------------------------------------------------------------

        static readonly float[] RampV = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        static readonly float[] RampH = { 27f, 30f, 35f, 39f, 43f };
        static readonly float[] RampS = { 0.78f, 0.74f, 0.66f, 0.56f, 0.40f };
        static readonly Color32 ModMuted = new Color32(163, 195, 184, 255);
        static readonly Color32[] Semantic =
        {
            new Color32(122, 221, 199, 255), new Color32(240, 206, 110, 255), new Color32(214, 84, 96, 255),
            new Color32(246, 207, 123, 255), new Color32(96, 110, 108, 255), new Color32(52, 62, 61, 255),
        };
        // Declared after the ramp tables: static initialisers run in textual order.
        public static readonly string Palette = BuildPalette();

        static void Ramp(float v, out float h, out float s)
        {
            v = Mathf.Clamp01(v);
            for (int i = 0; i < RampV.Length - 1; i++)
            {
                if (v > RampV[i + 1]) continue;
                float t = (v - RampV[i]) / (RampV[i + 1] - RampV[i]);
                h = Mathf.Lerp(RampH[i], RampH[i + 1], t); s = Mathf.Lerp(RampS[i], RampS[i + 1], t);
                return;
            }
            h = RampH[RampH.Length - 1]; s = RampS[RampS.Length - 1];
        }

        static string BuildPalette()
        {
            float[] vs = { 0.12f, 0.20f, 0.32f, 0.45f, 0.62f, 0.80f, 0.95f };
            string[] roles = { "panel fill", "panel inset", "frame dark", "frame line", "accent", "light accent", "highlight" };
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < vs.Length; i++)
            {
                float h, s; Ramp(vs[i], out h, out s);
                Color32 c = FromHsv(h, s, vs[i], 1f);
                if (i > 0) sb.Append(", ");
                sb.Append(roles[i]).Append(" #").Append(c.r.ToString("X2")).Append(c.g.ToString("X2")).Append(c.b.ToString("X2"));
            }
            return sb.ToString();
        }

        static void ToHsv(Color c, out float h, out float s, out float v)
        {
            float r = c.r, g = c.g, b = c.b;
            float max = Mathf.Max(r, Mathf.Max(g, b)), min = Mathf.Min(r, Mathf.Min(g, b)), d = max - min;
            v = max; s = max <= 0f ? 0f : d / max;
            if (d <= 0f) { h = 0f; return; }
            if (max == r) h = 60f * (((g - b) / d) % 6f);
            else if (max == g) h = 60f * ((b - r) / d + 2f);
            else h = 60f * ((r - g) / d + 4f);
            if (h < 0f) h += 360f;
        }

        static Color FromHsv(float h, float s, float v, float a)
        {
            h = ((h % 360f) + 360f) % 360f / 60f;
            int i = (int)h; float f = h - i;
            float p = v * (1f - s), q = v * (1f - s * f), t = v * (1f - s * (1f - f));
            switch (i)
            {
                case 0: return new Color(v, t, p, a);
                case 1: return new Color(q, v, p, a);
                case 2: return new Color(p, v, t, a);
                case 3: return new Color(p, q, v, a);
                case 4: return new Color(t, p, v, a);
                default: return new Color(v, p, q, a);
            }
        }

        static bool SameRgb(Color32 a, Color32 b) { return a.r == b.r && a.g == b.g && a.b == b.b; }

        static bool IsSemantic(Color c)
        {
            Color32 k = c;
            for (int i = 0; i < Semantic.Length; i++) if (SameRgb(k, Semantic[i])) return true;
            return false;
        }

        static bool Teal(Color c, out float s, out float v)
        {
            float h; ToHsv(c, out h, out s, out v);
            return h >= HueMin && h <= HueMax && s > SatMin && s <= SatMax && v >= 0.03f;
        }

        static bool IsChrome(Color c)
        {
            if (c.a <= 0.001f) return false;
            float s, v;
            return Teal(c, out s, out v) && !IsSemantic(c);
        }

        static bool IsChromeText(Color c)
        {
            if (c.a <= 0.001f) return false;
            if (SameRgb(c, ModMuted)) return true;
            float s, v;
            return Teal(c, out s, out v) && s > 0.20f && v >= 0.35f && !IsSemantic(c);
        }

        static Color Map(Color c)
        {
            float h, s, v; ToHsv(c, out h, out s, out v);
            float rh, rs; Ramp(v, out rh, out rs);
            float k = 0.4f + 0.6f * Mathf.Clamp01((s - SatMin) / 0.35f);
            return FromHsv(rh, rs * k, v, c.a);
        }

        static uint Key(Color c) { Color32 k = c; return ((uint)k.r << 24) | ((uint)k.g << 16) | ((uint)k.b << 8) | k.a; }

        // ---- records -------------------------------------------------------------------------------------------

        sealed class GRec
        {
            public Graphic G; public Image Img; public bool Text, ColourOnly;   // ColourOnly: panel-shader Image
            public bool HasColor; public Color Orig, Applied;
            public bool HasSprite; public Sprite OrigSprite, AppliedSprite;
            public UITextSkin Skin; public bool HasSkin; public Color SkinOrig;
            public bool Ignored; public int Resets; public float WindowStart;
        }
        sealed class SRec
        {
            public Selectable S;
            public bool HasC; public ColorBlock OrigC, AppC;
            public bool HasS; public SpriteState OrigS, AppS;
        }
        sealed class ERec { public Shadow E; public bool Has; public Color Orig, Applied; }

        readonly Dictionary<int, GRec> graphics = new Dictionary<int, GRec>(1024);
        readonly List<GRec> watch = new List<GRec>(1024);
        readonly Dictionary<int, SRec> selectables = new Dictionary<int, SRec>(256);
        readonly Dictionary<int, ERec> effects = new Dictionary<int, ERec>(256);
        readonly Dictionary<int, Sprite> spriteCopy = new Dictionary<int, Sprite>(256);     // source sprite id -> copy (null: leave)
        readonly Dictionary<int, Sprite> originalOf = new Dictionary<int, Sprite>(256);     // copy id -> source sprite
        readonly List<Sprite> copies = new List<Sprite>(256);
        readonly Dictionary<uint, Color> reverse = new Dictionary<uint, Color>(256);       // applied colour -> original
        readonly Dictionary<int, bool> materialOk = new Dictionary<int, bool>(64);
        readonly HashSet<string> qxvNames = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<uint, uint> pixelMemo = new Dictionary<uint, uint>(256);

        readonly List<Graphic> gBuf = new List<Graphic>(4096);
        readonly List<Selectable> sBuf = new List<Selectable>(512);
        readonly List<Shadow> eBuf = new List<Shadow>(256);
        readonly List<Canvas> roots = new List<Canvas>(64);
        readonly List<int> dead = new List<int>(256);

        float nextTick, nextScan, nextCompat, nextPrune;
        int buildsLeft, watchAt;
        bool qxvOn, qxvRead, stepAside, loggedAside, loggedOn, loggedFull, loggedGaveUp, buildsDeferred;

        // ---- lifecycle -----------------------------------------------------------------------------------------

        public static void Ensure()
        {
            try
            {
                if (instance != null) { instance.ResetForReload(); return; }
                // A component left by an earlier load of this assembly (mod reload): destroying it runs its own
                // OnDestroy, which restores every colour and sprite it changed.
                GameObject old = GameObject.Find(ObjectName);
                if (old != null) UnityEngine.Object.Destroy(old);
                GameObject go = new GameObject(ObjectName);
                UnityEngine.Object.DontDestroyOnLoad(go);
                instance = go.AddComponent<QebTheme>();
                MetricsManager.LogInfo("QEB theme: interface theme component attached (palette " + Palette + ").");
            }
            catch (Exception x)
            {
                Failed = true; LastError = x.Message;
                MetricsManager.LogWarning("QEB theme: attach failed; native interface kept: " + x.Message);
            }
        }

        void ResetForReload()
        {
            RestoreAll();
            Failed = false; qxvRead = false; loggedAside = false; nextTick = 0f; nextCompat = 0f;
        }

        void OnDestroy()
        {
            try { RestoreAll(); } catch (Exception) { }
            if (ReferenceEquals(instance, this)) instance = null;
        }

        void Fail(Exception x)
        {
            Failed = true; Faults++; LastError = x.Message;
            try { RestoreAll(); } catch (Exception) { }
            MetricsManager.LogWarning("QEB theme: disabled for this session after an error; native interface restored: " + x);
        }

        static bool QxvChromeOption()
        {
            if (!QebCompat.XuanhuanActive) return false;
            try { return !string.Equals(Options.GetOption(QxvOption, "Yes"), "No", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return true; }
        }

        void LoadQxvNames()
        {
            qxvNames.Clear();
            try
            {
                for (int i = 0; i < ModManager.ActiveMods.Count; i++)
                {
                    ModInfo m = ModManager.ActiveMods[i];
                    if (m == null || !string.Equals(m.ID, QebCompat.XuanhuanId, StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(m.Path)) continue;
                    string dir = Path.Combine(m.Path, "UiTheme", "Sprites");
                    if (!Directory.Exists(dir)) continue;
                    foreach (string f in Directory.GetFiles(dir, "*.png")) qxvNames.Add(Path.GetFileNameWithoutExtension(f));
                }
            }
            catch (Exception) { }
        }

        void Update()
        {
            if (Failed) return;
            float now = Time.unscaledTime;
            if (now < nextTick && !(Active && now >= nextScan)) return;
            try
            {
                if (now >= nextTick)
                {
                    nextTick = now + 0.25f;
                    bool want = QebPresentationOptions.AmberTheme;
                    if (want && (now >= nextCompat || !qxvRead))
                    {
                        nextCompat = now + 1f;
                        stepAside = QebCompat.StepAsideTheme;
                        bool q = QxvChromeOption();
                        if (!qxvRead || q != qxvOn)
                        {
                            // The companion's re-skin changed state: start again from the native interface so that sprites
                            // it now owns (or gave back) are decided afresh.
                            if (Active) RestoreAll();
                            qxvOn = q; qxvRead = true;
                            if (qxvOn) LoadQxvNames(); else qxvNames.Clear();
                        }
                    }
                    if (want && stepAside)
                    {
                        if (!loggedAside) { loggedAside = true; MetricsManager.LogInfo("QEB theme: Bright Qud's interface theme is active; the Amber theme steps aside."); }
                        SteppedAside = true; want = false;
                    }
                    else SteppedAside = false;
                    if (!want) { if (Active) RestoreAll(); return; }
                    if (!Active)
                    {
                        Active = true; nextScan = now; nextPrune = now + 10f;
                        if (!loggedOn) { loggedOn = true; MetricsManager.LogInfo("QEB theme: Amber interface theme on (Xuanhuan re-skin " + (qxvOn ? "on, " + qxvNames.Count + " sprites left to it" : "off") + ")."); }
                    }
                }
                if (Active && now >= nextScan) Scan(now);
            }
            catch (Exception x) { Fail(x); }
        }

        // Re-themes, before the frame is drawn, any of OUR elements whose colour or sprite the game has just reset.
        void LateUpdate()
        {
            if (!Active || Failed || watch.Count == 0) return;
            try
            {
                int n = Mathf.Min(WatchPerFrame, watch.Count);
                for (int i = 0; i < n; i++)
                {
                    if (watchAt >= watch.Count) watchAt = 0;
                    GRec r = watch[watchAt++];
                    if (r.Ignored || ReferenceEquals(r.G, null)) continue;
                    if (!r.G) continue;
                    if ((r.HasColor && r.G.color != r.Applied) || (r.HasSprite && r.Img.sprite != r.AppliedSprite)) Apply(r, false);
                }
            }
            catch (Exception x) { Fail(x); }
        }

        // ---- scanning ------------------------------------------------------------------------------------------

        void CollectRoots()
        {
            roots.Clear();
            Canvas[] all = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Canvas c = all[i];
                if (c == null) continue;
                Transform p = c.transform.parent;
                if (p != null && p.GetComponentInParent<Canvas>(true) != null) continue;      // nested: covered by its root
                roots.Add(c);
            }
        }

        void Scan(float now)
        {
            float t0 = Time.realtimeSinceStartup;
            buildsLeft = BuildsPerScan; buildsDeferred = false;
            CollectRoots();
            for (int c = 0; c < roots.Count; c++)
            {
                Canvas canvas = roots[c];
                if (canvas == null) continue;
                gBuf.Clear(); canvas.GetComponentsInChildren(true, gBuf);
                for (int i = 0; i < gBuf.Count; i++) { Graphic g = gBuf[i]; if (g != null) Visit(g); }
                sBuf.Clear(); canvas.GetComponentsInChildren(true, sBuf);
                for (int i = 0; i < sBuf.Count; i++) { Selectable s = sBuf[i]; if (s != null) VisitSelectable(s); }
                eBuf.Clear(); canvas.GetComponentsInChildren(true, eBuf);
                for (int i = 0; i < eBuf.Count; i++) { Shadow e = eBuf[i]; if (e != null) VisitEffect(e); }
            }
            gBuf.Clear(); sBuf.Clear(); eBuf.Clear(); roots.Clear();
            if (now >= nextPrune) { nextPrune = now + 10f; Prune(); }
            Tracked = graphics.Count + selectables.Count + effects.Count;
            LastScanMs = (Time.realtimeSinceStartup - t0) * 1000f;
            float interval = Mathf.Clamp(LastScanMs * 0.04f, 0.5f, 3f);
            if (buildsDeferred) interval = Mathf.Min(interval, 0.25f);
            nextScan = now + interval;
        }

        const string PanelShader = "UI/Textured-Overlay";
        readonly HashSet<int> panelMaterials = new HashSet<int>();

        bool DefaultShader(Graphic g)
        {
            Material m = g.material;
            if (m == null) return true;
            Material d = Graphic.defaultGraphicMaterial;
            if (ReferenceEquals(m, d)) return true;
            int id = m.GetInstanceID(); bool ok;
            if (materialOk.TryGetValue(id, out ok)) return ok;
            if (materialOk.Count >= 1024) { materialOk.Clear(); panelMaterials.Clear(); }
            ok = d != null && m.shader == d.shader;
            if (!ok && m.shader != null && m.shader.name == PanelShader) { ok = true; panelMaterials.Add(id); }
            materialOk[id] = ok;
            return ok;
        }

        void Visit(Graphic g)
        {
            GRec r;
            if (graphics.TryGetValue(g.GetInstanceID(), out r)) { if (!r.Ignored) Apply(r, true); return; }
            bool text = g is TMP_Text || g is UnityEngine.UI.Text;
            Image img = text ? null : g as Image;
            if (!text && img == null) return;                                // RawImage and custom graphics: never
            Color c = g.color;
            bool want;
            if (text) want = IsChromeText(c) || reverse.ContainsKey(Key(c));
            else
            {
                if (!DefaultShader(img)) return;                            // tile icons and shader-driven images
                want = IsChrome(c) || reverse.ContainsKey(Key(c));
                if (!want && !panelMaterials.Contains(img.material.GetInstanceID()))   // panel shader: colour only
                {
                    Sprite sp = img.sprite;
                    if (sp != null) want = originalOf.ContainsKey(sp.GetInstanceID()) || CopyFor(sp) != null;
                }
            }
            if (!want) return;
            if (text && g.gameObject.name == QxvMirrorName) return;           // the companion copies its colour each frame
            if (graphics.Count >= MaxGraphics)
            {
                if (!loggedFull) { loggedFull = true; MetricsManager.LogWarning("QEB theme: record limit reached; further interface elements stay native."); }
                return;
            }
            r = new GRec { G = g, Img = img, Text = text, ColourOnly = img != null && panelMaterials.Contains(img.material.GetInstanceID()) };
            if (text) r.Skin = g.GetComponent<UITextSkin>();
            graphics[g.GetInstanceID()] = r; watch.Add(r);
            Apply(r, true);
        }

        // Brings one record to the themed state. A value the game set after we themed it becomes the new original.
        void Apply(GRec r, bool canBuild)
        {
            Graphic g = r.G;
            Color c = g.color;
            if (r.HasColor && c != r.Applied) { r.HasColor = false; if (Fight(r)) return; }
            if (r.HasSkin && r.Skin != null && r.Skin.color != r.Applied) r.HasSkin = false;
            if (!r.HasColor)
            {
                Color orig;
                if (r.Text ? IsChromeText(c) : IsChrome(c))
                {
                    r.Orig = c; r.Applied = Map(c); r.HasColor = true;
                    RememberReverse(r.Applied, c);
                    g.color = r.Applied; Recoloured++;
                }
                else if (reverse.TryGetValue(Key(c), out orig)) { r.Orig = orig; r.Applied = c; r.HasColor = true; }   // clone of a themed object
            }
            if (r.HasColor && r.Skin != null && !r.HasSkin)
            {
                Color sc = r.Skin.color;
                if (sc == r.Orig) { r.SkinOrig = sc; r.Skin.color = r.Applied; r.HasSkin = true; }
                else { Color so; if (sc == r.Applied && reverse.TryGetValue(Key(sc), out so)) { r.SkinOrig = so; r.HasSkin = true; } }
            }
            if (r.Img != null && !r.ColourOnly)
            {
                Sprite sp = r.Img.sprite;
                if (r.HasSprite && sp != r.AppliedSprite) { r.HasSprite = false; if (Fight(r)) return; }
                if (!r.HasSprite && sp != null)
                {
                    Sprite src;
                    if (originalOf.TryGetValue(sp.GetInstanceID(), out src)) { r.OrigSprite = src; r.AppliedSprite = sp; r.HasSprite = true; }
                    else
                    {
                        Sprite copy = canBuild ? CopyFor(sp) : Decided(sp);
                        if (copy != null) { r.OrigSprite = sp; r.AppliedSprite = copy; r.HasSprite = true; r.Img.sprite = copy; Recoloured++; }
                    }
                }
            }
        }

        // Counts game resets; an element rewritten too often is left native instead of alternating.
        bool Fight(GRec r)
        {
            float now = Time.unscaledTime;
            if (now - r.WindowStart > FightWindow) { r.WindowStart = now; r.Resets = 0; }
            if (++r.Resets <= FightLimit) return false;
            r.Ignored = true; GaveUp++;
            if (r.HasSprite && r.Img != null && r.Img.sprite == r.AppliedSprite) r.Img.sprite = r.OrigSprite;
            r.HasSprite = false;
            if (r.HasColor && r.G.color == r.Applied) r.G.color = r.Orig;
            r.HasColor = false;
            if (r.HasSkin && r.Skin != null && r.Skin.color == r.Applied) r.Skin.color = r.SkinOrig;
            r.HasSkin = false;
            if (!loggedGaveUp) { loggedGaveUp = true; MetricsManager.LogInfo("QEB theme: an interface element is recoloured by the game every frame; it is left native."); }
            return true;
        }

        void RememberReverse(Color applied, Color orig)
        {
            uint k = Key(applied);
            if (reverse.ContainsKey(k) || reverse.Count >= MaxReverse) return;
            reverse[k] = orig;
        }

        void VisitSelectable(Selectable s)
        {
            int id = s.GetInstanceID();
            SRec r;
            if (!selectables.TryGetValue(id, out r))
            {
                if (selectables.Count >= MaxOther) return;
                ColorBlock cb0 = s.colors;
                bool want = Chromeish(cb0.normalColor) || Chromeish(cb0.highlightedColor) || Chromeish(cb0.pressedColor) || Chromeish(cb0.selectedColor) || Chromeish(cb0.disabledColor);
                if (!want && s.transition == Selectable.Transition.SpriteSwap)
                {
                    SpriteState ss0 = s.spriteState;
                    want = SpriteWanted(ss0.highlightedSprite) || SpriteWanted(ss0.pressedSprite) || SpriteWanted(ss0.selectedSprite) || SpriteWanted(ss0.disabledSprite);
                }
                if (!want) return;
                r = new SRec { S = s };
                selectables[id] = r;
            }
            ColorBlock cb = s.colors;
            if (r.HasC && cb != r.AppC) r.HasC = false;
            if (!r.HasC)
            {
                ColorBlock m = cb; bool any = false;
                m.normalColor = MapBlock(cb.normalColor, ref any); m.highlightedColor = MapBlock(cb.highlightedColor, ref any);
                m.pressedColor = MapBlock(cb.pressedColor, ref any); m.selectedColor = MapBlock(cb.selectedColor, ref any);
                m.disabledColor = MapBlock(cb.disabledColor, ref any);
                if (any) { r.OrigC = cb; r.AppC = m; r.HasC = true; s.colors = m; Recoloured++; }
            }
            if (s.transition == Selectable.Transition.SpriteSwap)
            {
                SpriteState ss = s.spriteState;
                if (r.HasS && !ss.Equals(r.AppS)) r.HasS = false;
                if (!r.HasS)
                {
                    SpriteState m = ss; bool any = false;
                    m.highlightedSprite = SwapSprite(ss.highlightedSprite, ref any); m.pressedSprite = SwapSprite(ss.pressedSprite, ref any);
                    m.selectedSprite = SwapSprite(ss.selectedSprite, ref any); m.disabledSprite = SwapSprite(ss.disabledSprite, ref any);
                    if (any) { r.OrigS = ss; r.AppS = m; r.HasS = true; s.spriteState = m; Recoloured++; }
                }
            }
        }

        bool Chromeish(Color c) { return IsChrome(c) || reverse.ContainsKey(Key(c)); }
        bool SpriteWanted(Sprite sp) { return sp != null && (originalOf.ContainsKey(sp.GetInstanceID()) || CopyFor(sp) != null); }

        Color MapBlock(Color c, ref bool any)
        {
            if (!IsChrome(c)) return c;
            any = true; Color m = Map(c); RememberReverse(m, c); return m;
        }

        Sprite SwapSprite(Sprite sp, ref bool any)
        {
            if (sp == null || originalOf.ContainsKey(sp.GetInstanceID())) return sp;
            Sprite copy = CopyFor(sp);
            if (copy == null) return sp;
            any = true; return copy;
        }

        void VisitEffect(Shadow e)
        {
            int id = e.GetInstanceID();
            ERec r;
            Color c = e.effectColor;
            if (!effects.TryGetValue(id, out r))
            {
                if (effects.Count >= MaxOther || !IsChrome(c)) return;
                r = new ERec { E = e };
                effects[id] = r;
            }
            if (r.Has && c != r.Applied) r.Has = false;
            if (!r.Has && IsChrome(c))
            {
                r.Orig = c; r.Applied = Map(c); r.Has = true; RememberReverse(r.Applied, c);
                e.effectColor = r.Applied; Recoloured++;
            }
        }

        // ---- sprites -------------------------------------------------------------------------------------------

        Sprite Decided(Sprite sp)
        {
            Sprite copy;
            return spriteCopy.TryGetValue(sp.GetInstanceID(), out copy) ? copy : null;
        }

        // The recoloured copy of a sprite, or null when the sprite is to be left as it is. Built at most once.
        Sprite CopyFor(Sprite sp)
        {
            int id = sp.GetInstanceID();
            Sprite copy;
            if (spriteCopy.TryGetValue(id, out copy)) return copy;
            if (spriteCopy.Count >= MaxSpriteDecisions) return null;
            if (!Eligible(sp)) { spriteCopy[id] = null; return null; }
            if (copies.Count >= MaxCopies) return null;
            if (buildsLeft <= 0) { buildsDeferred = true; return null; }  // decided on a later scan
            buildsLeft--;
            copy = Build(sp);
            spriteCopy[id] = copy;
            if (copy != null) { originalOf[copy.GetInstanceID()] = sp; copies.Add(copy); SpritesBuilt++; }
            return copy;
        }

        static readonly string[] DenyFragments = { "tile", "logo", "splash", "title", "portrait", "creature", "map", "font" };

        bool Eligible(Sprite sp)
        {
            Texture2D tex = sp.texture;
            if (tex == null) return false;
            if (sp.packed && (sp.packingMode != SpritePackingMode.Rectangle || sp.packingRotation != SpritePackingRotation.None)) return false;
            Rect tr = sp.textureRect, r = sp.rect;
            if (sp.textureRectOffset != Vector2.zero || Mathf.Abs(tr.width - r.width) > 0.5f || Mathf.Abs(tr.height - r.height) > 0.5f) return false;
            int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
            if (w < 1 || h < 1 || w * h > MaxSpritePixels) return false;
            string name = sp.name ?? "";
            if (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0) return false;
            for (int i = 0; i < DenyFragments.Length; i++)
                if (name.IndexOf(DenyFragments[i], StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // The companion re-skins these standalone chrome textures itself while its option is on.
            if (qxvOn && qxvNames.Contains(name) && (int)r.width == tex.width && (int)r.height == tex.height) return false;
            return true;
        }

        Sprite Build(Sprite sp)
        {
            Texture2D src = sp.texture;
            Rect tr = sp.textureRect;
            int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
            bool srgb = src.isDataSRGB;
            RenderTexture rt = null, prev = RenderTexture.active;
            Texture2D t = null; bool keep = false;
            try
            {
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
                FilterMode fm = src.filterMode;
                src.filterMode = FilterMode.Point;
                Graphics.Blit(src, rt, new Vector2(tr.width / src.width, tr.height / src.height), new Vector2(tr.x / src.width, tr.y / src.height));
                src.filterMode = fm;
                RenderTexture.active = rt;
                t = new Texture2D(w, h, TextureFormat.RGBA32, false, !srgb);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = prev;
                Color32[] px = t.GetPixels32();
                int opaque = 0, teal = 0;
                pixelMemo.Clear();
                for (int i = 0; i < px.Length; i++)
                {
                    Color32 p = px[i];
                    if (p.a == 0) continue;
                    opaque++;
                    uint k = ((uint)p.r << 24) | ((uint)p.g << 16) | ((uint)p.b << 8) | p.a, m;
                    if (!pixelMemo.TryGetValue(k, out m))
                    {
                        m = IsChrome(p) ? Key(Map(p)) : k;
                        if (pixelMemo.Count < 8192) pixelMemo[k] = m;
                    }
                    if (m == k) continue;
                    teal++;
                    px[i] = new Color32((byte)(m >> 24), (byte)(m >> 16), (byte)(m >> 8), (byte)m);
                }
                pixelMemo.Clear();
                if (teal < 4 || teal * 50 < opaque) return null;
                t.SetPixels32(px);
                t.filterMode = src.filterMode; t.wrapMode = TextureWrapMode.Clamp;
                t.name = "QEB Amber " + sp.name;
                t.Apply(false, true);
                Rect sr = sp.rect;
                Vector2 pivot = new Vector2(sr.width > 0 ? sp.pivot.x / sr.width : 0.5f, sr.height > 0 ? sp.pivot.y / sr.height : 0.5f);
                Sprite copy = Sprite.Create(t, new Rect(0, 0, w, h), pivot, sp.pixelsPerUnit, 0, SpriteMeshType.FullRect, sp.border);
                copy.name = "QEB Amber " + sp.name;
                keep = true;
                return copy;
            }
            catch (Exception x) { Faults++; LastError = "sprite " + sp.name + ": " + x.Message; return null; }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (!keep && t != null) UnityEngine.Object.Destroy(t);
            }
        }

        // ---- upkeep and restore --------------------------------------------------------------------------------

        void Prune()
        {
            dead.Clear();
            foreach (KeyValuePair<int, GRec> kv in graphics) if (!kv.Value.G) dead.Add(kv.Key);
            if (dead.Count > 0)
            {
                for (int i = 0; i < dead.Count; i++) graphics.Remove(dead[i]);
                watch.Clear(); foreach (GRec r in graphics.Values) watch.Add(r);
                watchAt = 0;
            }
            dead.Clear();
            foreach (KeyValuePair<int, SRec> kv in selectables) if (!kv.Value.S) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++) selectables.Remove(dead[i]);
            dead.Clear();
            foreach (KeyValuePair<int, ERec> kv in effects) if (!kv.Value.E) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++) effects.Remove(dead[i]);
            dead.Clear();
        }

        // Puts back every value that still holds ours, then clears every cache. Safe to call at any time.
        void RestoreAll()
        {
            bool any = graphics.Count > 0 || selectables.Count > 0 || effects.Count > 0 || copies.Count > 0 || reverse.Count > 0;
            Active = false;
            if (any)
            {
                for (int i = 0; i < watch.Count; i++)
                {
                    GRec r = watch[i];
                    if (!r.G) continue;
                    if (r.HasColor && r.G.color == r.Applied) { r.G.color = r.Orig; Restored++; }
                    if (r.HasSkin && r.Skin != null && r.Skin.color == r.Applied) r.Skin.color = r.SkinOrig;
                    if (r.HasSprite && r.Img != null && r.Img.sprite == r.AppliedSprite) { r.Img.sprite = r.OrigSprite; Restored++; }
                }
                foreach (SRec r in selectables.Values)
                {
                    if (!r.S) continue;
                    if (r.HasC && r.S.colors == r.AppC) { r.S.colors = r.OrigC; Restored++; }
                    if (r.HasS && r.S.spriteState.Equals(r.AppS)) { r.S.spriteState = r.OrigS; Restored++; }
                }
                foreach (ERec r in effects.Values)
                    if (r.E && r.Has && r.E.effectColor == r.Applied) { r.E.effectColor = r.Orig; Restored++; }
                Sweep();
            }
            for (int i = 0; i < copies.Count; i++)
            {
                Sprite s = copies[i];
                if (s == null) continue;
                Texture2D t = s.texture;
                UnityEngine.Object.Destroy(s);
                if (t != null) UnityEngine.Object.Destroy(t);
            }
            copies.Clear(); spriteCopy.Clear(); originalOf.Clear(); reverse.Clear(); materialOk.Clear(); panelMaterials.Clear();
            graphics.Clear(); watch.Clear(); selectables.Clear(); effects.Clear();
            watchAt = 0; Tracked = 0;
        }

        // Clones of themed objects that were instantiated after our last scan carry our colours or sprite copies
        // without a record: one pass over the canvases puts the originals back before the copies are destroyed.
        void Sweep()
        {
            CollectRoots();
            for (int c = 0; c < roots.Count; c++)
            {
                Canvas canvas = roots[c];
                if (canvas == null) continue;
                gBuf.Clear(); canvas.GetComponentsInChildren(true, gBuf);
                for (int i = 0; i < gBuf.Count; i++)
                {
                    Graphic g = gBuf[i];
                    if (g == null || graphics.ContainsKey(g.GetInstanceID())) continue;
                    Color orig;
                    if ((g is Image || g is TMP_Text || g is UnityEngine.UI.Text) && reverse.TryGetValue(Key(g.color), out orig)) { g.color = orig; Restored++; }
                    Image img = g as Image;
                    if (img != null && img.sprite != null)
                    {
                        Sprite src;
                        if (originalOf.TryGetValue(img.sprite.GetInstanceID(), out src)) { img.sprite = src; Restored++; }
                    }
                    if (g is TMP_Text)
                    {
                        UITextSkin skin = g.GetComponent<UITextSkin>();
                        if (skin != null && reverse.TryGetValue(Key(skin.color), out orig)) skin.color = orig;
                    }
                }
                sBuf.Clear(); canvas.GetComponentsInChildren(true, sBuf);
                for (int i = 0; i < sBuf.Count; i++)
                {
                    Selectable s = sBuf[i];
                    if (s == null || selectables.ContainsKey(s.GetInstanceID())) continue;
                    ColorBlock cb = s.colors; bool changed = false;
                    cb.normalColor = Unmap(cb.normalColor, ref changed); cb.highlightedColor = Unmap(cb.highlightedColor, ref changed);
                    cb.pressedColor = Unmap(cb.pressedColor, ref changed); cb.selectedColor = Unmap(cb.selectedColor, ref changed);
                    cb.disabledColor = Unmap(cb.disabledColor, ref changed);
                    if (changed) s.colors = cb;
                    SpriteState ss = s.spriteState; bool sc = false;
                    ss.highlightedSprite = Unswap(ss.highlightedSprite, ref sc); ss.pressedSprite = Unswap(ss.pressedSprite, ref sc);
                    ss.selectedSprite = Unswap(ss.selectedSprite, ref sc); ss.disabledSprite = Unswap(ss.disabledSprite, ref sc);
                    if (sc) s.spriteState = ss;
                }
                eBuf.Clear(); canvas.GetComponentsInChildren(true, eBuf);
                for (int i = 0; i < eBuf.Count; i++)
                {
                    Shadow e = eBuf[i]; Color orig;
                    if (e != null && !effects.ContainsKey(e.GetInstanceID()) && reverse.TryGetValue(Key(e.effectColor), out orig)) e.effectColor = orig;
                }
            }
            gBuf.Clear(); sBuf.Clear(); eBuf.Clear(); roots.Clear();
        }

        Color Unmap(Color c, ref bool changed)
        {
            Color o;
            if (!reverse.TryGetValue(Key(c), out o)) return c;
            changed = true; return o;
        }

        Sprite Unswap(Sprite sp, ref bool changed)
        {
            Sprite o;
            if (sp == null || !originalOf.TryGetValue(sp.GetInstanceID(), out o)) return sp;
            changed = true; return o;
        }
    }
}
