// QEB Xuanhuan Visual Overhaul - runtime theme for the native Unity UI (Objective H, DL-16).
//
// The native UI chrome (panel frames, borders, buttons, dividers) is a set of small standalone sprite textures
// referenced by prefabs; nothing loads them by path, so data files cannot replace them. This component re-skins
// them at run time without Harmony:
//  * Chrome: for every loaded UnityEngine.Sprite whose name has a PNG in <mod>/UiTheme/Sprites/, and whose texture
//    is a standalone texture of exactly that sprite's size, the texture's pixels are replaced in place
//    (ImageConversion.LoadImage). Rect, border, pivot and every prefab reference stay as they are, so layout and
//    input are untouched and future UI instances pick the art up automatically. The original pixels are kept in
//    memory and written back when the option is turned off or the component is destroyed.
//  * Palette: optional exact-colour remapping of UnityEngine.UI.Image tints (UiTheme/theme.txt "color." lines).
//  * Typography: OFL fonts in <mod>/Fonts/ become dynamic TextMeshPro font assets; the CJK face is appended to
//    TMP_Settings.fallbackFontAssets (additive: only used for glyphs the native font lacks) and the display face
//    is applied to title-like labels chosen by rules in theme.txt. Body text keeps the native monospace font.
// Nothing is saved. Any failure disables the affected part and leaves the native UI as it was.
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using XRL;

namespace QebXuanhuanVisual
{
    public sealed class QxvUiTheme : MonoBehaviour
    {
        public const string OptionChrome = "OptionQxvUiTheme";
        public const string OptionFonts = "OptionQxvUiFonts";

        static QxvUiTheme instance;

        // Diagnostics (read by tests; never saved).
        public static int SpritesReplaced, SpritesSkipped, SpritesRestored, TextsRestyled, ImagesTinted, Faults, Searches;
        public static bool Failed, FallbackFontOk, DisplayFontOk;
        public static string LastError = "";

        string root;
        readonly Dictionary<string, string> spriteFiles = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly HashSet<int> examinedTextures = new HashSet<int>();
        readonly Dictionary<int, Texture2D> replaced = new Dictionary<int, Texture2D>();
        readonly Dictionary<int, byte[]> originals = new Dictionary<int, byte[]>();
        readonly Dictionary<uint, Color32> palette = new Dictionary<uint, Color32>();
        readonly Dictionary<uint, Color32> paletteBack = new Dictionary<uint, Color32>();
        readonly HashSet<int> examinedTexts = new HashSet<int>();
        readonly Dictionary<TMP_Text, TMP_FontAsset> restyled = new Dictionary<TMP_Text, TMP_FontAsset>();
        readonly List<string> displayNames = new List<string>();
        readonly List<string> displayExclude = new List<string>();
        // Legacy (non-TextMeshPro) UnityEngine.UI.Text labels whose object or parent name contains one of these
        // (theme key legacy.names) are shown in the brush face through a TextMeshPro overlay: a child label that
        // copies the text, colour, size and alignment every frame while the legacy glyphs are hidden with the
        // CanvasRenderer alpha. The legacy component keeps its font, text and layout role untouched.
        // (A UnityEngine.Font built from a file path renders nothing in a legacy Text: NATIVE run fv-a1, DL-18.)
        const string MirrorName = "QXV Legacy Mirror";
        sealed class Mirror { public TextMeshProUGUI Tm; public float Alpha = 1f; }
        readonly List<string> legacyNames = new List<string>();
        readonly Dictionary<UnityEngine.UI.Text, Mirror> legacyMirrors = new Dictionary<UnityEngine.UI.Text, Mirror>();
        readonly List<UnityEngine.UI.Text> legacyDead = new List<UnityEngine.UI.Text>();
        float legacyScale = 1f; bool legacyFailed;
        public static int LegacyTextsRestyled;
        float displayMinSize = 9999f, displayScale = 1f;
        TMP_FontAsset fallbackFont, displayFont;
        bool fontsTried, chromeOn, fontsOn, paletteOn, loaded;
        float nextSprites, nextLight;
        readonly QxvPace pace = new QxvPace(0.5f, 2f);
        int step;                                                              // the next search of the pass in progress (1 to 4), 0: none
        readonly HashSet<int> otherSprites = new HashSet<int>();               // sprites without a file here: their name is read once
        int spritePasses;

        public static void Ensure()
        {
            try
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("QXV UiTheme");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    instance = go.AddComponent<QxvUiTheme>();
                    MetricsManager.LogInfo("QXV UI: theme component attached.");
                }
                else instance.Reload();
            }
            catch (Exception x)
            {
                Failed = true; LastError = x.Message;
                MetricsManager.LogWarning("QXV UI: attach failed; native UI retained: " + x.Message);
            }
        }

        void Reload()
        {
            RestoreChrome(); RestoreFonts(); RestorePalette();
            spriteFiles.Clear(); examinedTextures.Clear(); examinedTexts.Clear(); palette.Clear(); paletteBack.Clear();
            displayNames.Clear(); displayExclude.Clear(); legacyNames.Clear(); displayMinSize = 9999f; displayScale = 1f; legacyScale = 1f;
            loaded = false; Failed = false; spritePasses = 0; nextSprites = 0f; nextLight = 0f; step = 0; otherSprites.Clear(); pace.Now();
        }

        void LoadConfig()
        {
            loaded = true;
            ModInfo mod = ModManager.GetMod(typeof(QxvUiTheme).Assembly);
            root = mod != null ? mod.Path : null;
            if (string.IsNullOrEmpty(root)) { Failed = true; LastError = "mod path not found"; return; }
            string dir = Path.Combine(root, "UiTheme", "Sprites");
            if (Directory.Exists(dir))
                foreach (string f in Directory.GetFiles(dir, "*.png"))
                    spriteFiles[Path.GetFileNameWithoutExtension(f)] = f;
            string cfg = Path.Combine(root, "UiTheme", "theme.txt");
            if (File.Exists(cfg))
            {
                foreach (string raw in File.ReadAllLines(cfg))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    if (k == "display.minSize") float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out displayMinSize);
                    else if (k == "display.scale") float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out displayScale);
                    else if (k == "display.names") AddList(displayNames, v);
                    else if (k == "display.exclude") AddList(displayExclude, v);
                    else if (k == "legacy.names") AddList(legacyNames, v);
                    else if (k == "legacy.scale") { float f; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) && f > 0.3f && f < 3f) legacyScale = f; }
                    else if (k.StartsWith("color.", StringComparison.Ordinal))
                    {
                        Color32 a, b;
                        if (Hex(k.Substring(6), out a) && Hex(v, out b) && !palette.ContainsKey(Key(a))) { palette[Key(a)] = b; if (!paletteBack.ContainsKey(Key(b))) paletteBack[Key(b)] = a; }
                    }
                }
            }
            MetricsManager.LogInfo("QXV UI: " + spriteFiles.Count + " chrome sprites, " + palette.Count + " palette entries, display rules " + displayNames.Count + "/" + displayMinSize);
        }

        static void AddList(List<string> list, string v)
        {
            foreach (string s in v.Split(',')) { string t = s.Trim(); if (t.Length > 0) list.Add(t); }
        }

        static bool Hex(string s, out Color32 c)
        {
            c = new Color32(0, 0, 0, 255);
            if (s.Length != 6 && s.Length != 8) return false;
            uint v;
            if (!uint.TryParse(s, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out v)) return false;
            if (s.Length == 6) v = (v << 8) | 0xFF;
            c = new Color32((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
            return true;
        }

        static uint Key(Color32 c) { return ((uint)c.r << 24) | ((uint)c.g << 16) | ((uint)c.b << 8) | c.a; }

        static bool Opt(string id)
        {
            try { return !string.Equals(XRL.UI.Options.GetOption(id, "Yes"), "No", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return true; }
        }

        void Update()
        {
            if (Failed) return;
            float now = Time.unscaledTime;
            if (step == 0 && now < nextLight) return;
            try
            {
                if (step != 0) { Searching(now); return; }
                nextLight = now + 0.1f;
                if (!loaded) LoadConfig();
                if (Failed) return;
                bool wantChrome = Opt(OptionChrome), wantFonts = Opt(OptionFonts);
                if (wantChrome != chromeOn)
                {
                    chromeOn = wantChrome; pace.Now();
                    if (!chromeOn) { RestoreChrome(); RestorePalette(); }
                    else { examinedTextures.Clear(); spritePasses = 0; nextSprites = 0f; }
                }
                if (wantFonts != fontsOn)
                {
                    fontsOn = wantFonts; pace.Now();
                    if (!fontsOn) RestoreFonts(); else examinedTexts.Clear();
                }
                if (!pace.Due(QxvPace.View, 0L, now)) return;
                step = 1; Searching(now);
            }
            catch (Exception x)
            {
                Failed = true; Faults++; LastError = x.Message;
                try { RestoreChrome(); RestoreFonts(); RestorePalette(); } catch (Exception) { }
                MetricsManager.LogWarning("QXV UI: disabled after an error; native UI retained: " + x);
            }
        }

        // One search in a frame: each looks through every loaded object (QxvPace.cs).
        void Searching(float now)
        {
            for (bool made = false; step != 0 && !made;)
            {
                int s = step; step = s == 4 ? 0 : s + 1;                       // moved on first: a fault does not repeat the same search
                made = Search(s, now); if (made) Searches++;
            }
        }

        bool Search(int s, float now)
        {
            switch (s)
            {
                case 1:
                    if (!chromeOn || spriteFiles.Count == 0 || now < nextSprites) return false;
                    // Frequent at first (prefabs load during start-up), then a slow watch for late-loaded assets.
                    nextSprites = now + (spritePasses++ < 20 ? 1.5f : 6f);
                    ReplaceChrome(); return true;
                case 2:
                    if (!chromeOn || palette.Count == 0) return false;
                    paletteOn = true; TintImages(palette); return true;
                case 3:
                    if (!fontsOn) return false;
                    EnsureFonts(); if (displayFont == null) return false;
                    RestyleTexts(); return true;
                default:
                    if (!fontsOn || displayFont == null || legacyNames.Count == 0 || legacyFailed) return false;
                    RestyleLegacy(); return true;
            }
        }

        // ---- chrome -------------------------------------------------------------------------------------------

        void ReplaceChrome()
        {
            Sprite[] all = Resources.FindObjectsOfTypeAll<Sprite>();
            for (int i = 0; i < all.Length; i++)
            {
                Sprite s = all[i];
                string file;
                if (s == null) continue;
                int sid = s.GetInstanceID();
                if (otherSprites.Contains(sid)) continue;
                if (!spriteFiles.TryGetValue(s.name, out file)) { otherSprites.Add(sid); continue; }
                Texture2D tex = s.texture;
                if (tex == null) continue;
                int id = tex.GetInstanceID();
                if (!examinedTextures.Add(id)) continue;
                Rect r = s.rect;
                if ((int)r.width != tex.width || (int)r.height != tex.height) { SpritesSkipped++; continue; }   // packed in an atlas
                byte[] png = File.ReadAllBytes(file);
                if (png.Length < 24 || Be(png, 16) != tex.width || Be(png, 20) != tex.height) { SpritesSkipped++; continue; }
                byte[] backup = Snapshot(tex);
                if (backup == null) { SpritesSkipped++; continue; }
                FilterMode fm = tex.filterMode; TextureWrapMode wm = tex.wrapMode;
                if (tex.LoadImage(png, false) && tex.width == (int)r.width && tex.height == (int)r.height)
                {
                    tex.filterMode = fm; tex.wrapMode = wm;
                    originals[id] = backup; replaced[id] = tex; SpritesReplaced++;
                }
                else
                {
                    // Should not happen (sizes were checked); put the original back at once.
                    tex.LoadImage(backup, false); tex.filterMode = fm; tex.wrapMode = wm; SpritesSkipped++;
                }
            }
        }

        static int Be(byte[] b, int o) { return (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]; }

        static byte[] Snapshot(Texture2D tex)
        {
            RenderTexture rt = null; RenderTexture prev = RenderTexture.active; Texture2D copy = null;
            try
            {
                rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                FilterMode fm = tex.filterMode; tex.filterMode = FilterMode.Point;
                Graphics.Blit(tex, rt);
                tex.filterMode = fm;
                RenderTexture.active = rt;
                copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                copy.Apply();
                return copy.EncodeToPNG();
            }
            catch (Exception) { return null; }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (copy != null) UnityEngine.Object.Destroy(copy);
            }
        }

        void RestoreChrome()
        {
            foreach (KeyValuePair<int, Texture2D> kv in replaced)
            {
                Texture2D tex = kv.Value; byte[] png;
                if (tex == null || !originals.TryGetValue(kv.Key, out png)) continue;
                FilterMode fm = tex.filterMode; TextureWrapMode wm = tex.wrapMode;
                tex.LoadImage(png, false); tex.filterMode = fm; tex.wrapMode = wm; SpritesRestored++;
            }
            replaced.Clear(); originals.Clear(); examinedTextures.Clear();
        }

        // ---- palette ------------------------------------------------------------------------------------------

        void TintImages(Dictionary<uint, Color32> map)
        {
            Image[] all = Resources.FindObjectsOfTypeAll<Image>();
            for (int i = 0; i < all.Length; i++)
            {
                Image im = all[i];
                if (im == null) continue;
                Color32 c = im.color, to;
                if (map.TryGetValue(Key(c), out to)) { im.color = to; ImagesTinted++; }
            }
        }

        void RestorePalette()
        {
            if (!paletteOn) return;
            paletteOn = false;
            if (paletteBack.Count > 0) TintImages(paletteBack);
        }

        // ---- typography ---------------------------------------------------------------------------------------

        void EnsureFonts()
        {
            if (fontsTried) return;
            fontsTried = true;
            string dir = Path.Combine(root, "Fonts");
            fallbackFont = MakeFont(Path.Combine(dir, "ZCOOLXiaoWei-Regular.ttf"), "QXV ZCOOL XiaoWei (OFL)", false);
            if (fallbackFont != null && TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(fallbackFont))
            {
                TMP_Settings.fallbackFontAssets.Add(fallbackFont);
                FallbackFontOk = true;
            }
            displayFont = MakeFont(Path.Combine(dir, "MaShanZheng-Regular.ttf"), "QXV Ma Shan Zheng (OFL)", true);
            if (displayFont != null)
            {
                // Anything the brush face lacks (box drawing, key glyphs) falls back to the native default font.
                if (displayFont.fallbackFontAssetTable == null) displayFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (TMP_Settings.defaultFontAsset != null) displayFont.fallbackFontAssetTable.Add(TMP_Settings.defaultFontAsset);
                DisplayFontOk = true;
            }
            MetricsManager.LogInfo("QXV UI: fonts fallback=" + FallbackFontOk + " display=" + DisplayFontOk + (LastError.Length > 0 ? " (" + LastError + ")" : ""));
        }

        // Characters the display face is asked for up front (Basic Latin and Latin-1 letters).
        static string PreloadChars()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int c = 32; c < 127; c++) sb.Append((char)c);
            for (int c = 0xA1; c <= 0xFF; c++) sb.Append((char)c);
            return sb.ToString();
        }

        // A dynamic TextMeshPro font asset from an OFL file, built on a UnityEngine.Font made from that file (the bare
        // path is the fallback route). Two things were learnt in the game (run tour-a2, DL-18):
        //  * A bold or italic label never looks a character up in its own font asset unless that asset names a
        //    typeface for the weight (TMP_FontAssetUtilities: weight table first, then the fallback list). With an
        //    empty weight table every bold title took its letters from the fallback (the native face) and cached
        //    them, which mixed brush and native letters. The asset therefore names ITSELF for every weight and for
        //    italics: one OFL file is all there is.
        //  * With preload = true the Basic Latin and Latin-1 characters are rasterised once at creation, so that no
        //    title pays for glyph rendering when a screen opens.
        static TMP_FontAsset MakeFont(string path, string name, bool preload)
        {
            try
            {
                if (!File.Exists(path)) return null;
                TMP_FontAsset f = null; bool viaFont = false;
                try
                {
                    Font src = new Font(path);
                    if (src != null)
                    {
                        src.name = name + " source"; UnityEngine.Object.DontDestroyOnLoad(src);
                        f = TMP_FontAsset.CreateFontAsset(src, 72, 7, GlyphRenderMode.SDFAA, 2048, 2048);
                        viaFont = f != null;
                    }
                }
                catch (Exception) { f = null; }
                if (f == null) f = TMP_FontAsset.CreateFontAsset(path, 0, 72, 7, GlyphRenderMode.SDFAA, 2048, 2048);
                if (f == null) { LastError = "CreateFontAsset returned null for " + Path.GetFileName(path); return null; }
                f.name = name;
                UnityEngine.Object.DontDestroyOnLoad(f);
                TMP_FontWeightPair[] weights = f.fontWeightTable;
                if (weights != null)
                    for (int i = 0; i < weights.Length; i++) { weights[i].regularTypeface = f; weights[i].italicTypeface = f; }
                int loaded = -1; string missing = null;
                if (preload)
                {
                    f.TryAddCharacters(PreloadChars(), out missing);
                    loaded = f.characterTable.Count;
                }
                MetricsManager.LogInfo("QXV UI: font '" + name + "' route=" + (viaFont ? "font-object" : "file-path") + (preload ? " preloaded=" + loaded + " missing=" + (missing == null ? 0 : missing.Length) : ""));
                return f;
            }
            catch (Exception x) { LastError = Path.GetFileName(path) + ": " + x.Message; return null; }
        }

        bool WantsDisplay(TMP_Text t)
        {
            string n = t.name, p = t.transform.parent != null ? t.transform.parent.name : "";
            for (int i = 0; i < displayExclude.Count; i++)
                if (n.IndexOf(displayExclude[i], StringComparison.OrdinalIgnoreCase) >= 0 || p.IndexOf(displayExclude[i], StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (t.fontSize >= displayMinSize) return true;
            for (int i = 0; i < displayNames.Count; i++)
                if (n.IndexOf(displayNames[i], StringComparison.OrdinalIgnoreCase) >= 0 || p.IndexOf(displayNames[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        void RestyleTexts()
        {
            TMP_Text[] all = Resources.FindObjectsOfTypeAll<TMP_Text>();
            for (int i = 0; i < all.Length; i++)
            {
                TMP_Text t = all[i];
                if (t == null || !examinedTexts.Add(t.GetInstanceID())) continue;
                if (t.gameObject.scene.name == null) continue;                 // prefab assets are never edited
                TMP_FontAsset f = t.font;
                if (f == null || ReferenceEquals(f, displayFont) || !WantsDisplay(t)) continue;
                restyled[t] = f;
                t.font = displayFont;
                if (displayScale != 1f && !t.enableAutoSizing) t.fontSize = t.fontSize * displayScale;
                TextsRestyled++;
            }
        }

        void RestyleLegacy()
        {
            UnityEngine.UI.Text[] all = Resources.FindObjectsOfTypeAll<UnityEngine.UI.Text>();
            for (int i = 0; i < all.Length; i++)
            {
                UnityEngine.UI.Text t = all[i];
                if (t == null || t.gameObject.scene.name == null || legacyMirrors.ContainsKey(t)) continue;   // never prefab assets
                string n = t.gameObject.name, pn = t.transform.parent != null ? t.transform.parent.gameObject.name : "";
                bool want = false;
                for (int k = 0; k < legacyNames.Count && !want; k++)
                    want = n.IndexOf(legacyNames[k], StringComparison.OrdinalIgnoreCase) >= 0 || pn.IndexOf(legacyNames[k], StringComparison.OrdinalIgnoreCase) >= 0;
                if (!want) continue;
                TextMeshProUGUI tm = null;
                Transform old = t.transform.Find(MirrorName);                  // a clone of a mirrored label brings its overlay along
                if (old != null) tm = old.GetComponent<TextMeshProUGUI>();
                if (tm == null)
                {
                    GameObject g = new GameObject(MirrorName, typeof(RectTransform));
                    g.layer = t.gameObject.layer;
                    RectTransform rt = (RectTransform)g.transform;
                    rt.SetParent(t.transform, false);
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                    g.AddComponent<LayoutElement>().ignoreLayout = true;
                    tm = g.AddComponent<TextMeshProUGUI>();
                }
                tm.font = displayFont; tm.raycastTarget = false; tm.richText = t.supportRichText;
                tm.overflowMode = TextOverflowModes.Overflow;
                Mirror m = new Mirror(); m.Tm = tm;
                legacyMirrors[t] = m;
                LegacyTextsRestyled++;
            }
        }

        static TextAlignmentOptions Align(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Center;
            }
        }

        // Every frame, after the game's own Update: keep each overlay equal to its legacy label and the legacy glyphs hidden.
        void LateUpdate()
        {
            if (legacyMirrors.Count == 0) return;
            try
            {
                foreach (KeyValuePair<UnityEngine.UI.Text, Mirror> kv in legacyMirrors)
                {
                    UnityEngine.UI.Text t = kv.Key; Mirror m = kv.Value; TextMeshProUGUI tm = m.Tm;
                    if (t == null || tm == null) { legacyDead.Add(t); continue; }
                    if (!t.gameObject.activeInHierarchy) continue;
                    if (tm.enabled != t.enabled) tm.enabled = t.enabled;
                    if (!t.enabled) continue;
                    string s = t.text ?? "";
                    if (tm.text != s) tm.text = s;
                    float size = t.fontSize;
                    if (t.resizeTextForBestFit)
                    {
                        int used = t.cachedTextGenerator.fontSizeUsedForBestFit; float ppu = t.pixelsPerUnit;
                        if (used > 0 && ppu > 0f) size = used / ppu;
                    }
                    size *= legacyScale;
                    if (Mathf.Abs(tm.fontSize - size) > 0.01f) tm.fontSize = size;
                    TextAlignmentOptions al = Align(t.alignment);
                    if (tm.alignment != al) tm.alignment = al;
                    TextWrappingModes wrap = t.horizontalOverflow == HorizontalWrapMode.Wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                    if (tm.textWrappingMode != wrap) tm.textWrappingMode = wrap;
                    FontStyles fs = t.fontStyle == FontStyle.Italic || t.fontStyle == FontStyle.BoldAndItalic ? FontStyles.Italic : FontStyles.Normal;
                    if (tm.fontStyle != fs) tm.fontStyle = fs;
                    Color c = t.color;
                    if (tm.color != c) tm.color = c;
                    CanvasRenderer cr = t.canvasRenderer;
                    float a = cr.GetAlpha();
                    if (a != 0f) { m.Alpha = a; cr.SetAlpha(0f); }               // a tween or a rebuild set it this frame
                    Color rc = cr.GetColor(); rc.a = m.Alpha;
                    CanvasRenderer mr = tm.canvasRenderer;
                    if (mr.GetColor() != rc) mr.SetColor(rc);
                }
                if (legacyDead.Count > 0)
                {
                    // Unity-destroyed keys compare equal to null but keep their hash: rebuild without them.
                    List<KeyValuePair<UnityEngine.UI.Text, Mirror>> keep = new List<KeyValuePair<UnityEngine.UI.Text, Mirror>>();
                    foreach (KeyValuePair<UnityEngine.UI.Text, Mirror> kv in legacyMirrors)
                        if (kv.Key != null && kv.Value.Tm != null) keep.Add(kv);
                        else if (kv.Value.Tm != null) Destroy(kv.Value.Tm.gameObject);
                    legacyMirrors.Clear(); legacyDead.Clear();
                    for (int i = 0; i < keep.Count; i++) legacyMirrors[keep[i].Key] = keep[i].Value;
                }
            }
            catch (Exception x)
            {
                legacyFailed = true; Faults++; LastError = "legacy overlay: " + x.Message;
                try { RestoreLegacy(); } catch (Exception) { }
                MetricsManager.LogWarning("QXV UI: legacy label overlay disabled after an error; native labels retained: " + x);
            }
        }

        void RestoreLegacy()
        {
            foreach (KeyValuePair<UnityEngine.UI.Text, Mirror> kv in legacyMirrors)
            {
                if (kv.Value.Tm != null) Destroy(kv.Value.Tm.gameObject);
                if (kv.Key != null) kv.Key.canvasRenderer.SetAlpha(kv.Value.Alpha);
            }
            legacyMirrors.Clear(); legacyDead.Clear();
        }

        void RestoreFonts()
        {
            RestoreLegacy();
            foreach (KeyValuePair<TMP_Text, TMP_FontAsset> kv in restyled)
            {
                if (kv.Key == null || kv.Value == null) continue;
                if (displayScale != 1f && !kv.Key.enableAutoSizing) kv.Key.fontSize = kv.Key.fontSize / displayScale;
                kv.Key.font = kv.Value;
            }
            restyled.Clear(); examinedTexts.Clear();
            // The CJK fallback is additive and harmless; it stays registered until the game exits.
        }

        void OnDestroy()
        {
            try { RestoreChrome(); RestoreFonts(); RestorePalette(); } catch (Exception) { }
            if (ReferenceEquals(instance, this)) instance = null;
        }
    }
}
