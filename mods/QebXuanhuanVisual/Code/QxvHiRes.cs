// QEB Xuanhuan Visual Overhaul - high-resolution map tile layer (Objective G-04, DL-15).
//
// How it works (all native symbols verified in the 2.0.211.57 decompile):
//  * The pack ships two textures per overhauled tile: a 16x24 mask at the base key (what every native consumer
//    sees: UI icons, thrown-item VFX, particles, save icons) and an optional high-resolution mask under the
//    parallel key "QebHD/<base path>" (Kobold.SpriteManager loads every mod PNG under Textures/ by path).
//  * GameManager draws the map with 80x25 persistent ex3DSprite2 objects (GameManager.ConsoleCharacter). A sprite
//    takes its quad size from its texture unless exSpriteBase.customSize is set (SpriteBuilder.SimpleUpdateVertexBuffer),
//    which is why an oversized PNG at the base key overflows its cell (probe P1).
//  * After the game has assigned a cell's texture, this component (LateUpdate, Unity main thread) swaps in the
//    HD texture when one exists and pins that sprite's quad to 16x24 world units with customSize. Cells that show
//    no HD texture are returned to the native state (customSize false), so they behave exactly as without the mod.
//  * Painted walls (ZoneManager.PaintWall: "<family>-<N NE E SE S SW W NW as 0/1>", 256 variants per family) are not
//    shipped as files. The pack ships one five-tile KIT per family (QebKit/Walls/<family> 80x24 and
//    QebKit/WallsHD/<family> 160x48: outer corners, N/S edges, E/W edges, inner corners, enclosed). The variant a
//    cell asks for is assembled from four kit quadrants the first time it is seen and cached (DL-17). Composed
//    walls are shown at every zoom level (16x24 below the HD threshold); other consumers keep the native wall.
//  * No Harmony, no base-file change, no saved state. If C# mods are disabled or anything here throws, the map
//    simply keeps the 16x24 textures.
using System;
using System.Collections.Generic;
using Kobold;
using UnityEngine;
using XRL;

namespace QebXuanhuanVisual
{
    [HasModSensitiveStaticCache]
    public static class QxvBoot
    {
        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm != null) { gm.uiQueue.queueTask(QxvHiRes.Ensure); gm.uiQueue.queueTask(QxvUiTheme.Ensure); gm.uiQueue.queueTask(QxvUiTiles.Ensure); }
            }
            catch (Exception x)
            {
                MetricsManager.LogWarning("QXV HD: boot failed; native tiles retained: " + x.Message);
            }
        }
    }

    public sealed class QxvHiRes : MonoBehaviour
    {
        public const string Prefix = "QebHD/";
        public const string OptionEnabled = "OptionQxvHiRes";
        public const string OptionSmooth = "OptionQxvHiResSmooth";
        public const string OptionWalls = "OptionQxvWalls";
        public const string KitLd = "QebKit/Walls/", KitHd = "QebKit/WallsHD/";
        const int W = 80, H = 25;
        const float CellW = 16f, CellH = 24f;
        // HD is used only when one map cell covers clearly more screen pixels than the 16x24 art has texels;
        // below that the hand-tuned 16x24 masks are sharper than a minified HD mask. Hysteresis avoids flicker.
        const float ScaleOn = 1.30f, ScaleOff = 1.20f;
        const string NativePrefix = "assets_content_textures_";

        static QxvHiRes instance;

        // Diagnostics (read by tests; never saved).
        public static int Swaps, Restores, Faults, ActiveCells, PairCount, HdPairs, WallKits, WallVariants, WallPairs;
        public static bool Active, Failed, WallsOn;
        public static float CellPixels;

        readonly exTextureInfo[,] seen = new exTextureInfo[W, H];   // texture last left on the sprite (ours or native)
        readonly exTextureInfo[,] ldOf = new exTextureInfo[W, H];   // native texture of a cell currently showing HD
        readonly bool[,] hdOn = new bool[W, H];
        readonly Dictionary<exTextureInfo, exTextureInfo> pair = new Dictionary<exTextureInfo, exTextureInfo>(512);
        Dictionary<exTextureInfo, int> charIndex;
        int frame;
        bool optEnabled = true, optSmooth = true, optWalls = true, optRead;

        sealed class WallKit
        {
            public Color32[] Ld, Hd;                 // five tiles side by side, rows bottom-up (Texture2D order)
            public int ShaderMode;
            public readonly exTextureInfo[] LdVar = new exTextureInfo[625], HdVar = new exTextureInfo[625];
        }
        readonly Dictionary<string, WallKit> kits = new Dictionary<string, WallKit>(32);   // null value: family has no kit
        readonly List<UnityEngine.Object> composed = new List<UnityEngine.Object>(256);

        public static void Ensure()
        {
            try
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("QXV HiRes");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    instance = go.AddComponent<QxvHiRes>();
                    MetricsManager.LogInfo("QXV HD: high-resolution tile layer attached.");
                }
                else instance.ResetForReload();
            }
            catch (Exception x)
            {
                Failed = true;
                MetricsManager.LogWarning("QXV HD: attach failed; native tiles retained: " + x.Message);
            }
        }

        // Mod (re)initialisation rebuilds SpriteManager's map: drop every cached texture pair.
        void ResetForReload()
        {
            RestoreAll();
            pair.Clear(); charIndex = null; PairCount = 0; HdPairs = 0; WallPairs = 0;
            Array.Clear(seen, 0, seen.Length);
            DropKits();
            optRead = false; Failed = false;
        }

        void ReadOptions()
        {
            optRead = true;
            try
            {
                optEnabled = !string.Equals(XRL.UI.Options.GetOption(OptionEnabled, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
                optSmooth = !string.Equals(XRL.UI.Options.GetOption(OptionSmooth, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
                optWalls = !string.Equals(XRL.UI.Options.GetOption(OptionWalls, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { optEnabled = true; optSmooth = true; optWalls = true; }
        }

        static float MeasureCellPixels()
        {
            Camera cam = GameManager.cameraMainCamera;
            if (cam == null || !cam.orthographic || cam.orthographicSize <= 0f) return 0f;
            return CellH * cam.pixelHeight / (2f * cam.orthographicSize);
        }

        void LateUpdate()
        {
            if (Failed) return;
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm == null) return;
                ex3DSprite2[,] cells = gm.ConsoleCharacter;
                if (cells == null || ReferenceEquals(cells[0, 0], null)) return;
                if ((frame++ & 31) == 0 || !optRead)
                {
                    bool before = optSmooth;
                    ReadOptions();
                    if (before != optSmooth) ApplyFilterToAll();
                    CellPixels = MeasureCellPixels();
                    float scale = CellPixels / CellH;
                    bool want = optEnabled && (Active ? scale >= ScaleOff : scale >= ScaleOn);
                    if (want != Active || optWalls != WallsOn)
                    {
                        // The replacement of a cell depends on both switches: start again from the native state.
                        RestoreAll();
                        Active = want; WallsOn = optWalls;
                        pair.Clear(); PairCount = 0; HdPairs = 0; WallPairs = 0;
                        Array.Clear(seen, 0, seen.Length);
                    }
                }
                if (!Active && !WallsOn) return;
                string[,] tiles = gm.CurrentTile;
                for (int x = 0; x < W; x++)
                {
                    for (int y = 0; y < H; y++)
                    {
                        ex3DSprite2 s = cells[x, y];
                        exTextureInfo info = s.textureInfo;
                        if (ReferenceEquals(info, seen[x, y])) continue;
                        exTextureInfo hd = ReferenceEquals(info, null) ? null : Resolve(gm, info, tiles[x, y]);
                        if (!ReferenceEquals(hd, null))
                        {
                            ldOf[x, y] = info;
                            s.textureInfo = hd;
                            s.width = CellW; s.height = CellH; s.customSize = true;
                            if (!hdOn[x, y]) { hdOn[x, y] = true; ActiveCells++; }
                            seen[x, y] = hd;
                            Swaps++;
                        }
                        else
                        {
                            if (hdOn[x, y]) { hdOn[x, y] = false; ActiveCells--; s.customSize = false; ldOf[x, y] = null; Restores++; }
                            seen[x, y] = info;
                        }
                    }
                }
            }
            catch (Exception x)
            {
                Failed = true; Faults++;
                try { RestoreAll(); } catch (Exception) { }
                MetricsManager.LogWarning("QXV HD: disabled after an error; native tiles retained: " + x);
            }
        }

        exTextureInfo Resolve(GameManager gm, exTextureInfo info, string tile)
        {
            exTextureInfo hd;
            if (pair.TryGetValue(info, out hd)) return hd;
            hd = null;
            string path = null;
            if (tile != null) { if (Active) path = Prefix + Strip(tile); }
            else if (Active)
            {
                int n = CharOf(gm, info);
                if (n >= 0) path = Prefix + "Text/" + n + ".png";
            }
            if (path != null && SpriteManager.HasTextureInfo(path))
            {
                exTextureInfo t;
                if (SpriteManager.TryGetTextureInfo(path, out t) && t != null && t.texture != null && !ReferenceEquals(t, info)
                    && t.width > 0 && t.height > 0 && t.width * 3 == t.height * 2)
                {
                    ApplyFilter(t);
                    hd = t; HdPairs++;
                }
            }
            if (ReferenceEquals(hd, null) && WallsOn && tile != null)
            {
                hd = ComposeWall(tile);
                if (!ReferenceEquals(hd, null)) WallPairs++;
            }
            pair[info] = hd; PairCount++;
            return hd;
        }

        // ---- painted walls: "<family>-<8 x 0/1>[.ext]" -> a variant assembled from the family's kit ----------------
        static bool ParseWall(string tile, out string family, out int mask)
        {
            family = null; mask = 0;
            int end = tile.IndexOf('.'); if (end < 0) end = tile.Length;
            if (end < 10 || tile[end - 9] != '-') return false;
            for (int i = 0; i < 8; i++)
            {
                char c = tile[end - 8 + i];
                if (c == '1') mask |= 1 << i; else if (c != '0') return false;
            }
            family = Strip(tile.Substring(0, end - 9));
            return family.Length > 0;
        }

        // Kit tile for one quadrant: v = wall above/below, h = wall beside, d = wall on the diagonal between them.
        static int Case(bool v, bool h, bool d)
        {
            if (!v && !h) return 0;
            if (h && !v) return 1;
            if (v && !h) return 2;
            return d ? 4 : 3;
        }

        exTextureInfo ComposeWall(string tile)
        {
            string family; int m;
            if (!ParseWall(tile, out family, out m)) return null;
            WallKit kit;
            if (!kits.TryGetValue(family, out kit)) { kit = LoadKit(family); kits[family] = kit; }
            if (kit == null) return null;
            bool n = (m & 1) != 0, ne = (m & 2) != 0, e = (m & 4) != 0, se = (m & 8) != 0, s = (m & 16) != 0, sw = (m & 32) != 0, w = (m & 64) != 0, nw = (m & 128) != 0;
            int cNW = Case(n, w, nw), cNE = Case(n, e, ne), cSW = Case(s, w, sw), cSE = Case(s, e, se);
            int key = cNW + 5 * cNE + 25 * cSW + 125 * cSE;
            bool useHd = Active && kit.Hd != null;
            exTextureInfo[] cache = useHd ? kit.HdVar : kit.LdVar;
            exTextureInfo v = cache[key];
            if (!ReferenceEquals(v, null)) return v;
            int tw = useHd ? 32 : 16, th = useHd ? 48 : 24;
            Color32[] src = useHd ? kit.Hd : kit.Ld;
            Color32[] px = new Color32[tw * th];
            int hw = tw / 2, hh = th / 2, stride = tw * 5;
            for (int r = 0; r < th; r++)                       // r counts from the bottom row
            {
                bool top = r >= hh;
                int cl = top ? cNW : cSW, cr = top ? cNE : cSE;
                Array.Copy(src, r * stride + cl * tw, px, r * tw, hw);
                Array.Copy(src, r * stride + cr * tw + hw, px, r * tw + hw, hw);
            }
            Texture2D tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = (useHd && optSmooth) ? FilterMode.Bilinear : FilterMode.Point;
            tex.Apply(false, true);
            v = ScriptableObject.CreateInstance<exTextureInfo>();
            v.texture = tex; v.width = tw; v.height = th; v.rawWidth = tw; v.rawHeight = th; v.x = 0; v.y = 0;
            v.ShaderMode = kit.ShaderMode;
            composed.Add(tex); composed.Add(v);
            cache[key] = v; WallVariants++;
            return v;
        }

        WallKit LoadKit(string family)
        {
            exTextureInfo ld;
            if (!SpriteManager.HasTextureInfo(KitLd + family) || !SpriteManager.TryGetTextureInfo(KitLd + family, out ld)
                || ld == null || ld.texture == null || ld.texture.width != 80 || ld.texture.height != 24) return null;
            WallKit kit = new WallKit();
            kit.Ld = ld.texture.GetPixels32(); kit.ShaderMode = ld.ShaderMode;
            exTextureInfo hd;
            if (SpriteManager.HasTextureInfo(KitHd + family) && SpriteManager.TryGetTextureInfo(KitHd + family, out hd)
                && hd != null && hd.texture != null && hd.texture.width == 160 && hd.texture.height == 48)
                kit.Hd = hd.texture.GetPixels32();
            WallKits++;
            return kit;
        }

        void DropKits()
        {
            for (int i = 0; i < composed.Count; i++)
                if (composed[i] != null) UnityEngine.Object.Destroy(composed[i]);
            composed.Clear(); kits.Clear(); WallKits = 0; WallVariants = 0;
        }

        static string Strip(string tile)
        {
            if (tile.Length > NativePrefix.Length && tile.StartsWith(NativePrefix, StringComparison.OrdinalIgnoreCase))
                return tile.Substring(NativePrefix.Length);
            if (tile.Length > NativePrefix.Length && tile.StartsWith("assets/content/textures/", StringComparison.OrdinalIgnoreCase))
                return tile.Substring(NativePrefix.Length);
            return tile;
        }

        int CharOf(GameManager gm, exTextureInfo info)
        {
            if (charIndex == null)
            {
                exTextureInfo[] chars = gm.CharInfos;
                if (chars == null || chars.Length < 256 || ReferenceEquals(chars[65], null)) return -1;   // not filled yet
                charIndex = new Dictionary<exTextureInfo, int>(256);
                for (int i = 0; i < chars.Length; i++)
                    if (!ReferenceEquals(chars[i], null) && !charIndex.ContainsKey(chars[i])) charIndex[chars[i]] = i;
            }
            int n;
            return charIndex.TryGetValue(info, out n) ? n : -1;
        }

        void ApplyFilter(exTextureInfo t)
        {
            Texture2D tex = t.texture;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = optSmooth ? FilterMode.Bilinear : FilterMode.Point;
            // HD is only shown between about 0.6x and 2x of its own size: always sample the full-resolution level
            // (without the bias a 1080p cell, 0.69x, would round to the blurry half-size mip level).
            tex.mipMapBias = -1f;
        }

        void ApplyFilterToAll()
        {
            foreach (KeyValuePair<exTextureInfo, exTextureInfo> kv in pair)
                if (!ReferenceEquals(kv.Value, null) && kv.Value.texture != null && kv.Value.texture.width > 16) ApplyFilter(kv.Value);
        }

        void RestoreAll()
        {
            GameManager gm = GameManager.Instance;
            ex3DSprite2[,] cells = gm != null ? gm.ConsoleCharacter : null;
            for (int x = 0; x < W; x++)
            {
                for (int y = 0; y < H; y++)
                {
                    if (!hdOn[x, y]) continue;
                    hdOn[x, y] = false;
                    exTextureInfo ld = ldOf[x, y]; ldOf[x, y] = null;
                    if (cells == null) continue;
                    ex3DSprite2 s = cells[x, y];
                    if (ReferenceEquals(s, null)) continue;
                    // Only undo our own swap: if the game has already assigned something else, leave it.
                    if (ReferenceEquals(s.textureInfo, seen[x, y]) && !ReferenceEquals(ld, null)) s.textureInfo = ld;
                    s.customSize = false;
                    seen[x, y] = s.textureInfo;
                    Restores++;
                }
            }
            ActiveCells = 0;
        }

        void OnDestroy()
        {
            try { RestoreAll(); DropKits(); } catch (Exception) { }
            if (ReferenceEquals(instance, this)) instance = null;
        }
    }
}
