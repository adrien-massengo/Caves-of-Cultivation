using System;
using System.Collections.Generic;
using UnityEngine;

namespace QebCelestialFx
{
    // An 80 x 25 data texture owned by this mod: the library never creates or destroys a texture it is given.
    // Bytes (the layout of QebFxMask) may be filled on any thread by the one caller that holds the mask;
    // the Unity object is created, uploaded and destroyed on the main thread only.
    public sealed class QcfMask
    {
        public Texture2D Texture;
        public readonly byte[] Bytes = new byte[QebFxMask.Bytes];
        internal bool Rented;
    }

    // Create, update and destroy data textures. The caller that rents a mask returns it.
    public static class QcfTextures
    {
        const int PoolMax = 8;
        internal const int RetireFrames = 600;
        static readonly List<QcfMask> pool = new List<QcfMask>();
        static QcfMask empty;
        public static int Created, Destroyed;

        // ---- Unity main thread
        public static QcfMask Rent()
        {
            QcfMask m = null;
            for (int i = pool.Count - 1; i >= 0 && m == null; i--) { if (pool[i].Texture != null) m = pool[i]; pool.RemoveAt(i); }
            if (m == null) m = new QcfMask { Texture = NewTexture() };
            m.Rented = true;
            return m;
        }
        public static void Upload(QcfMask m)
        {
            if (m == null || m.Texture == null) return;
            m.Texture.LoadRawTextureData(m.Bytes);
            m.Texture.Apply(false);
        }
        public static void Return(QcfMask m)
        {
            if (m == null || !m.Rented) return;
            m.Rented = false;
            if (m.Texture != null && pool.Count < PoolMax) pool.Add(m); else Destroy(m);
        }
        // A mask whose effect may still be drawing (its end was never reported): destroyed some hundred frames later.
        public static void Retire(QcfMask m)
        {
            if (m == null || !m.Rented) return;
            m.Rented = false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.uiQueue == null) { Destroy(m); return; }
            gm.uiQueue.queueTask(delegate { Destroy(m); }, RetireFrames);
        }
        // The shared all-zero mask ("no area": every cell far outside) for effects that have no cells.
        public static Texture Empty()
        {
            if (empty == null || empty.Texture == null) { empty = new QcfMask { Texture = NewTexture() }; Upload(empty); }
            return empty.Texture;
        }
        public static void DestroyAll()
        {
            for (int i = 0; i < pool.Count; i++) Destroy(pool[i]);
            pool.Clear();
            if (empty != null) { Destroy(empty); empty = null; }
            if (noise != null) { UnityEngine.Object.Destroy(noise); noise = null; Destroyed++; }
            if (atlas != null) { UnityEngine.Object.Destroy(atlas); atlas = null; Destroyed++; }
            sharedLoaded = false;
        }
        // Creates and uploads n pool masks now (start-up), so the first effects do not pay for the texture creation.
        public static void Prime(int n)
        {
            var got = new List<QcfMask>();
            for (int i = 0; i < n; i++) { QcfMask m = Rent(); Upload(m); got.Add(m); }
            for (int i = 0; i < got.Count; i++) Return(got[i]);
        }

        // ---- v0.5.3 shared textures (ART_TECH_CONTRACT section 3), loaded once on the Unity main thread from this mod's
        // own Textures folder, destroyed with the other textures. The game itself also registers every PNG of a mod's
        // Textures folder as a tile (Kobold.SpriteManager, point filtered); that copy is never used by this mod.
        //   _QNoise  Textures/qeb_noise.png  (scripts/v053/gen_noise.py, 256 x 256 RGBA): repeat, bilinear, no mip maps
        //   _QAtlas  Textures/qeb_atlas.png  (optional, scripts/v053/gen_atlas.py): clamp, bilinear, no mip maps
        public const string NoiseFile = "qeb_noise.png", AtlasFile = "qeb_atlas.png";
        static Texture2D noise, atlas;
        static bool sharedLoaded;
        public static Texture Noise() { return noise; }
        public static Texture Atlas() { return atlas; }
        public static void LoadShared(string modFolder)
        {
            if (sharedLoaded && noise != null) return;
            sharedLoaded = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            noise = LoadPng(modFolder, NoiseFile, TextureWrapMode.Repeat);
            atlas = LoadPng(modFolder, AtlasFile, TextureWrapMode.Clamp);
            QcfDiagnostics.Noise = (noise != null ? "_QNoise " + noise.width + "x" + noise.height + " " + noise.wrapMode + " " + noise.filterMode + " mips " + noise.mipmapCount : "_QNoise missing (shaders read their grey default)") +
                (atlas != null ? ", _QAtlas " + atlas.width + "x" + atlas.height : ", no _QAtlas") + ", " + sw.ElapsedMilliseconds + " ms";
        }
        static Texture2D LoadPng(string folder, string file, TextureWrapMode wrap)
        {
            try
            {
                if (string.IsNullOrEmpty(folder)) return null;
                string path = System.IO.Path.Combine(System.IO.Path.Combine(folder, "Textures"), file);
                if (!System.IO.File.Exists(path)) return null;
                // linear: the values are data (noise, flow vectors), never colour-converted; no mip chain
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                if (!t.LoadImage(System.IO.File.ReadAllBytes(path), true)) { UnityEngine.Object.Destroy(t); QcfDiagnostics.Note("texture not readable: " + path); return null; }
                t.wrapMode = wrap; t.filterMode = FilterMode.Bilinear; t.anisoLevel = 0; t.hideFlags = HideFlags.HideAndDontSave;
                Created++;
                return t;
            }
            catch (Exception x) { QcfDiagnostics.Fault("texture " + file, x); return null; }
        }
        static Texture2D NewTexture()
        {
            var t = new Texture2D(QebFxMask.Width, QebFxMask.Height, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Bilinear; t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
            Created++;
            return t;
        }
        static void Destroy(QcfMask m)
        {
            if (m.Texture != null) { UnityEngine.Object.Destroy(m.Texture); Destroyed++; }
            m.Texture = null;
        }

        // ---- any thread: the same operations, run at once on the main thread, else posted to the game's UI queue
        public static void RentLater(Action<QcfMask> ready) { QcfWorld.RunOnMain(delegate { ready(Rent()); }); }
        public static void UploadLater(QcfMask m) { QcfWorld.RunOnMain(delegate { Upload(m); }); }
        public static void ReturnLater(QcfMask m) { QcfWorld.RunOnMain(delegate { Return(m); }); }
    }

    // A form tile of the gameplay mod (Textures/<tile>, 16 x 24 PNG) as a texture of ours for the evolution shaders'
    // _Form: read from the gameplay mod's folder, decoded with Texture2D.LoadImage on the Unity main thread, bilinear,
    // clamp, no mip maps. Counted references: a texture is never destroyed while an effect holds it; when its last
    // effect ends it stays in a small cache (the same tile is often shown again soon) and the oldest unused one
    // beyond Keep is destroyed. Unity main thread only.
    public sealed class QcfForm { internal string Tile; internal Texture2D Texture; internal int Refs; internal long Used; }

    public static class QcfForms
    {
        const int Keep = 3;
        static readonly List<QcfForm> cache = new List<QcfForm>();
        static string root;
        static long serial;
        public static int Loaded, Destroyed;

        // The texture of a tile, or null (file missing or unreadable: the shaders then draw without a form).
        public static QcfForm Acquire(string tile)
        {
            if (string.IsNullOrEmpty(tile)) return null;
            QcfForm f = null;
            for (int i = 0; i < cache.Count; i++) if (cache[i].Tile == tile && cache[i].Texture != null) { f = cache[i]; break; }
            if (f == null)
            {
                Texture2D t = Load(tile);
                if (t == null) return null;
                f = new QcfForm { Tile = tile, Texture = t };
                cache.Add(f);
            }
            f.Refs++; f.Used = ++serial;
            Trim();
            return f;
        }
        public static Texture TextureOf(QcfForm f) { return f == null ? null : f.Texture; }

        // clean: the effect really ended. Otherwise (its end was never reported) the reference is dropped some
        // hundred frames later, as for the cell masks.
        public static void Release(QcfForm f, bool clean)
        {
            if (f == null) return;
            if (!clean)
            {
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.uiQueue != null) { gm.uiQueue.queueTask(delegate { Release(f, true); }, QcfTextures.RetireFrames); return; }
            }
            if (f.Refs > 0) f.Refs--;
            Trim();
        }
        public static void DestroyAll()
        {
            for (int i = 0; i < cache.Count; i++) Destroy(cache[i]);
            cache.Clear();
        }
        static void Trim()
        {
            while (true)
            {
                int unused = 0, oldest = -1;
                for (int i = 0; i < cache.Count; i++)
                {
                    if (cache[i].Refs > 0) continue;
                    unused++;
                    if (oldest < 0 || cache[i].Used < cache[oldest].Used) oldest = i;
                }
                if (unused <= Keep || oldest < 0) return;
                Destroy(cache[oldest]); cache.RemoveAt(oldest);
            }
        }
        static void Destroy(QcfForm f)
        {
            if (f.Texture != null) { UnityEngine.Object.Destroy(f.Texture); Destroyed++; }
            f.Texture = null;
        }
        static Texture2D Load(string tile)
        {
            try
            {
                if (root == null) root = QcfWorld.GameplayModFolder() ?? "";
                if (root.Length == 0) { QcfDiagnostics.Count(ref QcfDiagnostics.FormsMissing); return null; }
                string path = System.IO.Path.Combine(System.IO.Path.Combine(root, "Textures"), tile.Replace('/', System.IO.Path.DirectorySeparatorChar));
                if (!System.IO.File.Exists(path)) { QcfDiagnostics.Count(ref QcfDiagnostics.FormsMissing); QcfDiagnostics.Note("form tile not found: " + path); return null; }
                byte[] png = System.IO.File.ReadAllBytes(path);
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!t.LoadImage(png)) { UnityEngine.Object.Destroy(t); QcfDiagnostics.Count(ref QcfDiagnostics.FormsMissing); return null; }
                t.filterMode = FilterMode.Bilinear; t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
                Loaded++; QcfDiagnostics.Count(ref QcfDiagnostics.FormsLoaded);
                return t;
            }
            catch (Exception x) { QcfDiagnostics.Fault("form tile " + tile, x); return null; }
        }
    }
}
