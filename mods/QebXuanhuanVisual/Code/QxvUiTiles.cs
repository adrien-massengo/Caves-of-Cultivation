// QEB Xuanhuan Visual Overhaul - high-resolution tiles in the native interface (Objective G-04, DL-19).
//
// The interface draws an object's tile through UIThreeColorProperties: image.sprite =
// Kobold.SpriteManager.GetUnitySprite(tile) (inventory and equipment lists, ability bar, look box, character
// sheets, trade, pickers). GetUnitySprite builds one 16x24 UnityEngine.Sprite per texture and caches it, so the
// QebHD twins used by the map layer (QxvHiRes.cs) never reach those screens, where tiles are drawn two to four
// times larger than on the map.
//
// This component gives those images the 32x48 twin, without Harmony and without touching the game's cache:
//  * LD->HD texture pairs are taken from this mod's own Textures/QebHD files (key -> SpriteManager.TryGetTextureInfo
//    for the base key and for "QebHD/<key>"), a few hundred per frame after start.
//  * The game's sprite cache (SpriteManager.SpriteMap, private static, read through reflection, READ ONLY) tells
//    which cached 16x24 sprite belongs to which texture. For each such sprite that has a twin, one HD sprite is
//    created on the twin's texture with twice the pixels-per-unit, so its world and native size are unchanged.
//  * Every frame, after the game's own updates, each live UIThreeColorProperties image that shows a paired 16x24
//    sprite is given the HD sprite. Colours, material, flips and layout are the game's.
//  * Particle effects and every other user of GetUnitySprite keep the 16x24 sprite (they read its pixels).
// Turning the high-resolution option off, a mod reload or any error puts the 16x24 sprites back.
//
// v0.6.0 (Workstream A, sprite sharpness): v0.5.6 drew the twin's own texture with bilinear filtering (default
// OptionQxvHiResSmooth=Yes); interface tiles are shown 1.5x to 4x the twin's size (conversation portrait, character
// sheet, chargen icons), so bilinear magnification blurred them (diagnosis: SPRITE_RENDERING_DIAGNOSIS.md). Now each
// interface image gets a "sharp" copy of the twin, made when the image is first seen: the twin is enlarged by an
// integer factor k = ceil(on-screen height / twin height) (1..4; the on-screen height is measured through the canvas,
// so UI scale is included) with nearest-neighbour, then sampled bilinearly, so every source pixel stays a solid block
// and only block borders get a <= 1 screen-pixel blend at non-integer scales. OptionQxvHiResSmooth=No samples the same
// copies with point filtering (hard edges; switched in place). Copies are keyed (16x24 sprite, k), bounded (MaxSharp):
// on overflow the copies no live image shows are freed (their images, if any, get the 16x24 sprite back); a mod reload
// frees them all. The map layer's texture (shared with QxvHiRes) is never touched here. Only UIThreeColorProperties tile
// images are changed: fonts, shader effects and interface art keep their own filtering.
//
// v0.6.0 - creature artwork switch (OptionQebXuanhuanCreatureArt; effective setting QxvHiRes.ReadCreatureArtOn: tile
// presentation AND creature art). When off, an interface tile image that shows this companion's 16x24 sprite for a
// "Creatures/" key is given the base game's own sprite for that key (KoboldDatabase path -> Resources.Load of the
// base exTextureInfo -> SpriteManager.GetUnitySprite, the game's own public builder; VERIFIED_LOCAL Kobold/SpriteManager.cs
// GetUnitySprite(exTextureInfo)), so menus (conversation portrait, trade, inventory, look, character sheet) match the
// map. Terrain, items and the gameplay mod's Monster forms keep their art. Switching back restores the companion sprite.
// If the private field is ever renamed the feature simply stays off (logged once).
//
// v0.6.1 (Workstream B) - the creature switch generalised to a folder mask (QxvHiRes.ReadBaseArtMask): the table of
// companion keys with a base asset now covers "Creatures/" and "Items/" keys (each tagged with its folder), and an
// interface image of a companion sprite is given the base game's sprite while that folder's artwork option is No
// (OptionQebXuanhuanCreatureArt, OptionQebXuanhuanItemArt). Inventory, equipment, trade, pick-up, look and container
// rows therefore show the base item icon with the item option No; Yes restores the companion sprite (and its sharp HD
// copy). UiSourceOf(key) reports what an interface image of a key would show (diagnostics).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kobold;
using UnityEngine;
using UnityEngine.UI;
using XRL;

namespace QebXuanhuanVisual
{
    public sealed class QxvUiTiles : MonoBehaviour
    {
        const int PairBatch = 400;          // texture-pair lookups per frame while warming up
        const int RescanFrames = 12;        // how often the options and the sprite cache are re-read
        readonly QxvPace pace = new QxvPace(0.2f, 1f);   // when the list of live tile images is made again (a search costs about 9 ms)
        const int MaxSharp = 384;           // bound on sharp interface copies (k <= 4: at most 96 KB each)

        static QxvUiTiles instance;

        // Diagnostics (read by tests; never saved).
        public static int Pairs, HdSprites, Swaps, Restores, Faults, LiveImages, SharpSprites, Evicted, SharpBytes, Searches;
        public static int CreatureKeys, ItemKeys, BaseSprites, BaseSwaps;
        public static bool Active, Failed, Ready, CreatureArtOff, ItemArtOff;
        public static string LastError = "";

        readonly Dictionary<exTextureInfo, exTextureInfo> pairs = new Dictionary<exTextureInfo, exTextureInfo>(8192);
        readonly Dictionary<Sprite, exTextureInfo> hdOf = new Dictionary<Sprite, exTextureInfo>(512);   // cached 16x24 sprite -> its twin
        readonly Dictionary<long, Sprite> sharp = new Dictionary<long, Sprite>(256);                      // (16x24 sprite id, k) -> sharp copy
        readonly Dictionary<Sprite, Sprite> ldOf = new Dictionary<Sprite, Sprite>(512);     // sharp copy -> cached 16x24 sprite
        // Creature/item artwork switch: companion 16x24 texture of a Creatures/ or Items/ key -> base resource path (and
        // its folder bit); cached companion sprite -> that texture; companion sprite -> base sprite (null: no usable base
        // asset); base sprite -> companion sprite.
        readonly Dictionary<exTextureInfo, string> creatureRes = new Dictionary<exTextureInfo, string>(2048);
        readonly Dictionary<exTextureInfo, int> folderOf = new Dictionary<exTextureInfo, int>(2048);
        readonly Dictionary<Sprite, exTextureInfo> creatureLd = new Dictionary<Sprite, exTextureInfo>(256);
        readonly Dictionary<Sprite, Sprite> baseOf = new Dictionary<Sprite, Sprite>(256);
        readonly Dictionary<Sprite, Sprite> baseLd = new Dictionary<Sprite, Sprite>(256);
        bool creatureBuilt;
        readonly Vector3[] corners = new Vector3[4];
        readonly HashSet<exTextureInfo> examined = new HashSet<exTextureInfo>();
        readonly HashSet<Sprite> inUse = new HashSet<Sprite>();
        readonly List<long> dropKeys = new List<long>(64);
        UIThreeColorProperties[] live = new UIThreeColorProperties[0];
        List<string> keys; int keyAt;
        FieldInfo cacheField; bool cacheTried;
        int lastCacheCount = -1; object lastCache;
        int frame; bool optEnabled = true, optSmooth = true; int offMask;

        public static void Ensure()
        {
            try
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("QXV UiTiles");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    instance = go.AddComponent<QxvUiTiles>();
                    MetricsManager.LogInfo("QXV UI tiles: component attached.");
                }
                else instance.ResetForReload();
            }
            catch (Exception x)
            {
                Failed = true; LastError = x.Message;
                MetricsManager.LogWarning("QXV UI tiles: attach failed; 16x24 interface tiles retained: " + x.Message);
            }
        }

        // A mod (re)load rebuilds SpriteManager's maps: every texture and sprite reference we hold is stale.
        void ResetForReload()
        {
            RestoreAll();
            DropSharp();
            pairs.Clear(); hdOf.Clear(); examined.Clear();
            creatureRes.Clear(); folderOf.Clear(); creatureLd.Clear(); baseOf.Clear(); baseLd.Clear(); creatureBuilt = false;
            keys = null; keyAt = 0; lastCacheCount = -1; lastCache = null; pace.Now();
            Pairs = 0; HdSprites = 0; CreatureKeys = 0; ItemKeys = 0; BaseSprites = 0; Ready = false; Failed = false; Active = false;
        }

        void ListKeys()
        {
            keys = new List<string>(8192);
            ModInfo mod = ModManager.GetMod(typeof(QxvUiTiles).Assembly);
            string root = mod != null ? mod.Path : null;
            if (string.IsNullOrEmpty(root)) return;
            string dir = Path.Combine(Path.Combine(root, "Textures"), "QebHD");
            if (!Directory.Exists(dir)) return;
            foreach (string f in Directory.EnumerateFiles(dir, "*.png", SearchOption.AllDirectories))
                keys.Add(f.Substring(dir.Length + 1));                         // e.g. "Creatures\sw_snapjaw.png"; GetKey normalises it
        }

        // Warm-up: resolve a batch of LD/HD texture pairs (dictionary lookups only; no texture is created).
        void PairBatchStep()
        {
            int end = Math.Min(keys.Count, keyAt + PairBatch);
            for (; keyAt < end; keyAt++)
            {
                string k = keys[keyAt];
                exTextureInfo ld, hd;
                if (!SpriteManager.TryGetTextureInfo(k, out ld) || ld == null) continue;
                if (!SpriteManager.TryGetTextureInfo(QxvHiRes.Prefix + k, out hd) || hd == null || ReferenceEquals(ld, hd)) continue;
                if (hd.texture == null || hd.width <= ld.width || hd.width * ld.height != hd.height * ld.width) continue;   // same aspect, larger
                pairs[ld] = hd;
            }
            Pairs = pairs.Count;
            if (keyAt >= keys.Count) { Ready = true; MetricsManager.LogInfo("QXV UI tiles: " + Pairs + " high-resolution pairs of " + keys.Count + " files."); }
        }

        // Creature or item artwork off, first time: companion creature and item keys that have a base asset (one pass,
        // lookups only; both folders at once, each entry tagged with its folder).
        void BuildCreatureTable()
        {
            creatureBuilt = true;
            string note;
            Dictionary<string, string> basePath = QxvMods.BasePaths(out note);
            int cr = 0, it = 0;
            foreach (string k in QxvMods.CompanionKeys())
            {
                int fo = QxvHiRes.FolderOf(k);
                if (fo == 0) continue;
                string res; exTextureInfo ld;
                if (!basePath.TryGetValue(k, out res) || !SpriteManager.TryGetTextureInfo(k, out ld) || ld == null) continue;
                creatureRes[ld] = res; folderOf[ld] = fo;
                if (fo == QxvHiRes.FolderCreatures) cr++; else it++;
            }
            CreatureKeys = cr; ItemKeys = it;
            examined.Clear(); lastCacheCount = -1;                              // let ReadCache look at every cached sprite again
            MetricsManager.LogInfo("QXV UI tiles: base-art table built, " + CreatureKeys + " creature and " + ItemKeys + " item tiles can use the base game's art (" + note + ").");
        }

        // TEST/diagnostics (UI thread): what an interface tile image of this key shows now: "base:<resource>" (the
        // base game's sprite, artwork switch off), "companion-hd" (sharp HD copy), "companion" or "unknown-key".
        public static string UiSourceOf(string key)
        {
            QxvUiTiles u = instance;
            if (u == null) return "no-component";
            exTextureInfo ld;
            if (key == null || !SpriteManager.TryGetTextureInfo(key, out ld) || ld == null) return "unknown-key";
            string res; int fo;
            if (u.offMask != 0 && u.creatureRes.TryGetValue(ld, out res) && u.folderOf.TryGetValue(ld, out fo) && (fo & u.offMask) != 0)
                return "base:" + res;
            exTextureInfo hd;
            if (u.optEnabled && Ready && u.pairs.TryGetValue(ld, out hd) && hd != null) return "companion-hd";
            return "companion";
        }

        Dictionary<exTextureInfo, Sprite> Cache()
        {
            if (!cacheTried)
            {
                cacheTried = true;
                cacheField = typeof(SpriteManager).GetField("SpriteMap", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (cacheField == null || cacheField.FieldType != typeof(Dictionary<exTextureInfo, Sprite>))
                {
                    cacheField = null; Failed = true; LastError = "SpriteManager.SpriteMap not found";
                    MetricsManager.LogWarning("QXV UI tiles: the game's sprite cache was not found; 16x24 interface tiles retained.");
                }
            }
            return cacheField == null ? null : cacheField.GetValue(null) as Dictionary<exTextureInfo, Sprite>;
        }

        // New entries of the game's sprite cache: note the HD twin and/or the creature key of each cached 16x24 sprite.
        void ReadCache()
        {
            Dictionary<exTextureInfo, Sprite> cache = Cache();
            if (cache == null) return;
            if (ReferenceEquals(cache, lastCache) && cache.Count == lastCacheCount) return;
            lastCache = cache; lastCacheCount = cache.Count;
            foreach (KeyValuePair<exTextureInfo, Sprite> kv in cache)
            {
                if (kv.Key == null || kv.Value == null || !examined.Add(kv.Key)) continue;
                exTextureInfo hd;
                if (pairs.TryGetValue(kv.Key, out hd) && hd != null && hd.texture != null) { hdOf[kv.Value] = hd; HdSprites++; }
                if (creatureBuilt && creatureRes.ContainsKey(kv.Key)) creatureLd[kv.Value] = kv.Key;
            }
        }

        // On-screen height in pixels of an interface image (screen-space overlay or camera canvas).
        float ScreenHeight(Image img)
        {
            img.rectTransform.GetWorldCorners(corners);
            Canvas root = img.canvas != null ? img.canvas.rootCanvas : null;
            Camera cam = root == null || root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            return Mathf.Abs(RectTransformUtility.WorldToScreenPoint(cam, corners[1]).y - RectTransformUtility.WorldToScreenPoint(cam, corners[0]).y);
        }

        // Sharp copy of a twin for one 16x24 sprite at integer factor k (nearest-neighbour enlargement).
        Sprite Sharp(Sprite ld, exTextureInfo hd, int k)
        {
            long key = ((long)ld.GetInstanceID() << 3) | (long)k;
            Sprite s;
            if (sharp.TryGetValue(key, out s) && s != null) return s;
            if (sharp.Count >= MaxSharp) Evict();
            int w = hd.width, h = hd.height, W = w * k, H = h * k;
            Color32[] src = hd.texture.GetPixels32();
            int tw = hd.texture.width;
            Color32[] dst = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                int sy = (hd.y + y / k) * tw + hd.x;
                for (int x = 0; x < W; x++) dst[y * W + x] = src[sy + x / k];
            }
            Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t.SetPixels32(dst);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = optSmooth ? FilterMode.Bilinear : FilterMode.Point;
            t.Apply(false, true);                                               // GPU only: no CPU copy kept
            float ppu = ld.pixelsPerUnit * W / Mathf.Max(1f, ld.rect.width);
            s = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), ppu);
            s.name = "QXV HD tile x" + k;
            sharp[key] = s; ldOf[s] = ld; SharpSprites = sharp.Count; SharpBytes += W * H * 4;
            return s;
        }

        // Cache full: free the copies no live image shows (images that still hold one, inactive screens, get their 16x24
        // sprite back first). If every copy is on screen, start again from the 16x24 sprites.
        void Evict()
        {
            inUse.Clear();
            for (int i = 0; i < live.Length; i++)
            {
                UIThreeColorProperties u = live[i];
                if (u != null && u.image != null && !ReferenceEquals(u.image.sprite, null)) inUse.Add(u.image.sprite);
            }
            dropKeys.Clear();
            foreach (KeyValuePair<long, Sprite> kv in sharp) if (kv.Value == null || !inUse.Contains(kv.Value)) dropKeys.Add(kv.Key);
            if (dropKeys.Count == 0) { RestoreAll(); DropSharp(); Evicted++; return; }
            RestoreAll(inUse);
            for (int i = 0; i < dropKeys.Count; i++)
            {
                Sprite s = sharp[dropKeys[i]];
                sharp.Remove(dropKeys[i]);
                if (s == null) continue;
                ldOf.Remove(s);
                if (s.texture != null) { SharpBytes -= s.texture.width * s.texture.height * 4; Destroy(s.texture); }
                Destroy(s);
                Evicted++;
            }
            SharpSprites = sharp.Count;
        }

        void DropSharp()
        {
            foreach (KeyValuePair<long, Sprite> kv in sharp)
                if (kv.Value != null) { if (kv.Value.texture != null) Destroy(kv.Value.texture); Destroy(kv.Value); }
            sharp.Clear(); ldOf.Clear(); SharpSprites = 0; SharpBytes = 0;
        }

        // The base game's own sprite for a companion creature sprite (null when the base asset is unusable).
        Sprite BaseSprite(Sprite ld, exTextureInfo info)
        {
            Sprite b;
            if (baseOf.TryGetValue(ld, out b)) return b;
            b = null;
            string res;
            if (creatureRes.TryGetValue(info, out res))
            {
                exTextureInfo bi = Resources.Load<exTextureInfo>("TextureInfo/" + res);
                if (bi != null && bi.texture != null && bi.width > 0 && bi.height > 0)
                {
                    b = SpriteManager.GetUnitySprite(bi);                     // the game's own builder (cached by it)
                    if (b != null) { baseLd[b] = ld; BaseSprites++; }
                }
            }
            baseOf[ld] = b;
            return b;
        }

        void LateUpdate()
        {
            if (Failed) return;
            try
            {
                if ((frame++ % RescanFrames) == 0)
                {
                    bool was = optEnabled, smooth = optSmooth; int wasOff = offMask;
                    try
                    {
                        optEnabled = !string.Equals(XRL.UI.Options.GetOption(QxvHiRes.OptionEnabled, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
                        optSmooth = !string.Equals(XRL.UI.Options.GetOption(QxvHiRes.OptionSmooth, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
                    }
                    catch (Exception) { optEnabled = true; optSmooth = true; }
                    offMask = QxvHiRes.ReadBaseArtMask();
                    CreatureArtOff = (offMask & QxvHiRes.FolderCreatures) != 0;
                    ItemArtOff = (offMask & QxvHiRes.FolderItems) != 0;
                    if (was && !optEnabled) RestoreAll();
                    if (wasOff != offMask) RestoreAll();                        // every image back to the game's sprite, then re-decide
                    if (offMask != 0 && !creatureBuilt) BuildCreatureTable();
                    if (smooth != optSmooth)
                        foreach (KeyValuePair<long, Sprite> kv in sharp)
                            if (kv.Value != null && kv.Value.texture != null) kv.Value.texture.filterMode = optSmooth ? FilterMode.Bilinear : FilterMode.Point;
                    Active = optEnabled;
                    if (!optEnabled && offMask == 0) return;
                    if (optEnabled && keys == null) ListKeys();
                    if (Ready || offMask != 0)
                    {
                        ReadCache();
                        if (pace.Due(QxvPace.View, unchecked(QxvPace.Turn * 100003L + lastCacheCount), Time.unscaledTime))
                        {
                            live = UnityEngine.Object.FindObjectsByType<UIThreeColorProperties>(FindObjectsSortMode.None);
                            LiveImages = live.Length; Searches++;
                        }
                    }
                }
                if (!optEnabled && offMask == 0) return;
                if (optEnabled && !Ready && keys != null) PairBatchStep();
                bool hdOn = optEnabled && Ready && hdOf.Count > 0;
                if (!hdOn && !(offMask != 0 && creatureLd.Count > 0)) return;
                for (int i = 0; i < live.Length; i++)
                {
                    UIThreeColorProperties u = live[i];
                    if (u == null) continue;
                    Image img = u.image;
                    if (img == null) continue;
                    Sprite s = img.sprite; exTextureInfo hd;
                    if (ReferenceEquals(s, null)) continue;
                    int fo;
                    if (offMask != 0 && creatureLd.TryGetValue(s, out hd) && folderOf.TryGetValue(hd, out fo) && (fo & offMask) != 0)
                    {
                        Sprite b = BaseSprite(s, hd);
                        if (b != null) { img.sprite = b; BaseSwaps++; continue; }
                    }
                    if (!hdOn || !hdOf.TryGetValue(s, out hd) || hd == null || hd.texture == null) continue;
                    float sh = ScreenHeight(img);
                    if (sh < 2f) continue;                      // not laid out yet: decide on a later frame
                    int k = Mathf.Clamp(Mathf.CeilToInt(sh / Mathf.Max(1, hd.height) - 0.05f), 1, 4);
                    img.sprite = Sharp(s, hd, k); Swaps++;
                }
            }
            catch (Exception x)
            {
                Failed = true; Faults++; LastError = x.Message;
                try { RestoreAll(); } catch (Exception) { }
                MetricsManager.LogWarning("QXV UI tiles: disabled after an error; 16x24 interface tiles retained: " + x);
            }
        }

        // Put the game's own sprite back on every image that shows one of ours (active or not), except sprites in keep.
        void RestoreAll(HashSet<Sprite> keep = null)
        {
            if (ldOf.Count == 0 && baseLd.Count == 0) return;
            UIThreeColorProperties[] all = Resources.FindObjectsOfTypeAll<UIThreeColorProperties>();
            for (int i = 0; i < all.Length; i++)
            {
                UIThreeColorProperties u = all[i];
                if (u == null || u.image == null) continue;
                Sprite s = u.image.sprite, ld;
                if (ReferenceEquals(s, null) || (keep != null && keep.Contains(s))) continue;
                if (ldOf.TryGetValue(s, out ld) || baseLd.TryGetValue(s, out ld)) { u.image.sprite = ld; Restores++; }
            }
        }

        void OnDestroy()
        {
            try { RestoreAll(); } catch (Exception) { }
            if (ReferenceEquals(instance, this)) instance = null;
        }
    }
}
