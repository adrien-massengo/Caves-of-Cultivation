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
// If the private field is ever renamed the feature simply stays off (logged once).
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
        const int RescanFrames = 12;        // how often the list of live tile images and the sprite cache are re-read

        static QxvUiTiles instance;

        // Diagnostics (read by tests; never saved).
        public static int Pairs, HdSprites, Swaps, Restores, Faults, LiveImages;
        public static bool Active, Failed, Ready;
        public static string LastError = "";

        readonly Dictionary<exTextureInfo, exTextureInfo> pairs = new Dictionary<exTextureInfo, exTextureInfo>(8192);
        readonly Dictionary<Sprite, Sprite> hdOf = new Dictionary<Sprite, Sprite>(512);     // cached 16x24 sprite -> HD sprite
        readonly Dictionary<Sprite, Sprite> ldOf = new Dictionary<Sprite, Sprite>(512);     // HD sprite -> cached 16x24 sprite
        readonly HashSet<exTextureInfo> examined = new HashSet<exTextureInfo>();
        UIThreeColorProperties[] live = new UIThreeColorProperties[0];
        List<string> keys; int keyAt;
        FieldInfo cacheField; bool cacheTried;
        int lastCacheCount = -1; object lastCache;
        int frame; bool optEnabled = true, optSmooth = true;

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
            foreach (KeyValuePair<Sprite, Sprite> kv in ldOf) if (kv.Key != null) Destroy(kv.Key);
            pairs.Clear(); hdOf.Clear(); ldOf.Clear(); examined.Clear();
            keys = null; keyAt = 0; lastCacheCount = -1; lastCache = null;
            Pairs = 0; HdSprites = 0; Ready = false; Failed = false; Active = false;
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

        // New entries of the game's sprite cache: make the HD sprite for those that have a twin.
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
                if (!pairs.TryGetValue(kv.Key, out hd) || hd == null || hd.texture == null) continue;
                Texture2D tex = hd.texture;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = optSmooth ? FilterMode.Bilinear : FilterMode.Point;
                Sprite ld = kv.Value;
                float ppu = ld.pixelsPerUnit * hd.width / Mathf.Max(1f, ld.rect.width);
                Sprite s = Sprite.Create(tex, new Rect(hd.x, hd.y, hd.width, hd.height), new Vector2(0.5f, 0.5f), ppu);
                s.name = "QXV HD tile";
                hdOf[ld] = s; ldOf[s] = ld; HdSprites++;
            }
        }

        void LateUpdate()
        {
            if (Failed) return;
            try
            {
                if ((frame++ % RescanFrames) == 0)
                {
                    bool was = optEnabled, smooth = optSmooth;
                    try
                    {
                        optEnabled = !string.Equals(XRL.UI.Options.GetOption(QxvHiRes.OptionEnabled, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
                        optSmooth = !string.Equals(XRL.UI.Options.GetOption(QxvHiRes.OptionSmooth, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
                    }
                    catch (Exception) { optEnabled = true; optSmooth = true; }
                    if (was && !optEnabled) RestoreAll();
                    if (smooth != optSmooth)
                        foreach (KeyValuePair<Sprite, Sprite> kv in ldOf)
                            if (kv.Key != null && kv.Key.texture != null) kv.Key.texture.filterMode = optSmooth ? FilterMode.Bilinear : FilterMode.Point;
                    Active = optEnabled;
                    if (!optEnabled) return;
                    if (keys == null) ListKeys();
                    if (Ready)
                    {
                        ReadCache();
                        live = UnityEngine.Object.FindObjectsByType<UIThreeColorProperties>(FindObjectsSortMode.None);
                        LiveImages = live.Length;
                    }
                }
                if (!optEnabled) return;
                if (!Ready) { if (keys != null) PairBatchStep(); return; }
                if (hdOf.Count == 0) return;
                for (int i = 0; i < live.Length; i++)
                {
                    UIThreeColorProperties u = live[i];
                    if (u == null) continue;
                    Image img = u.image;
                    if (img == null) continue;
                    Sprite s = img.sprite, hd;
                    if (!ReferenceEquals(s, null) && hdOf.TryGetValue(s, out hd) && hd != null) { img.sprite = hd; Swaps++; }
                }
            }
            catch (Exception x)
            {
                Failed = true; Faults++; LastError = x.Message;
                try { RestoreAll(); } catch (Exception) { }
                MetricsManager.LogWarning("QXV UI tiles: disabled after an error; 16x24 interface tiles retained: " + x);
            }
        }

        // Put the game's own sprite back on every image that shows one of ours (active or not).
        void RestoreAll()
        {
            if (ldOf.Count == 0) return;
            UIThreeColorProperties[] all = Resources.FindObjectsOfTypeAll<UIThreeColorProperties>();
            for (int i = 0; i < all.Length; i++)
            {
                UIThreeColorProperties u = all[i];
                if (u == null || u.image == null) continue;
                Sprite s = u.image.sprite, ld;
                if (!ReferenceEquals(s, null) && ldOf.TryGetValue(s, out ld)) { u.image.sprite = ld; Restores++; }
            }
        }

        void OnDestroy()
        {
            try { RestoreAll(); } catch (Exception) { }
            if (ReferenceEquals(instance, this)) instance = null;
        }
    }
}
