using System;
using System.Collections.Generic;
using QudShaderLibrary;
using UnityEngine;

// The only file that names Qud Shader Library types (QudShaders, ShaderFX, ShaderCamera).
namespace QebCelestialFx
{
    // One custom shader value. Kind: 0 float, 1 vector, 2 colour.
    public sealed class QcfValue
    {
        public string Name; public byte Kind; public float F; public Vector4 V; public Color C;
        public static QcfValue Vec(string name, float x, float y, float z, float w) { return new QcfValue { Name = name, Kind = 1, V = new Vector4(x, y, z, w) }; }
        public static QcfValue Col(string name, Color c) { return new QcfValue { Name = name, Kind = 2, C = c }; }
    }

    // Everything needed to start one effect.
    internal sealed class QcfPlay
    {
        public string Shader;
        public float Seconds, Amount, FadeIn, FadeOut, Delay, Refire;
        public int Layer, X, Y;
        public XRL.World.GameObject Follow;
        public List<QcfValue> Contract;         // the uniform contract of this mod's own shaders (null for stock effects)
        public QcfValue[] Values;               // per-effect custom values from the table
        public string TextureName; public Texture Texture;
        public string FormName; public Texture Form;   // evolutions: the new form's tile (_Form)
        public Texture Noise, Atlas;            // v0.5.3: _QNoise (shared, repeat) and the optional _QAtlas (clamp), own shaders only
        public int Matter;                      // v0.5.3 pass 2: matter1 of the effect (QcfVariants.Matter1); 0 for stock effects
    }

    // A started effect. All members are used on the Unity main thread, except Ended (read anywhere).
    internal sealed class QcfHandle
    {
        internal ShaderFX Fx;
        public volatile bool Ended;
        public int Frame;

        // On screen: started at least two frames ago (the library adds it on the next pass of the UI queue) and not ended.
        public bool Live { get { return !Ended && Time.frameCount - Frame >= 2; } }
        public void Move(int x, int y) { if (!Ended) Fx.At(x, y); }
        // The library reads Amount on every frame; it may be changed while the effect runs.
        public void Strength(float amount) { if (!Ended) Fx.Amount = amount; }
        public void SetVector(string name, Vector4 v) { if (!Ended) Fx.SetLater(name, v); }
        public void Stamp(string name, float x, float y, float w) { if (!Ended) Fx.Stamp(name, x, y, w); }
        // The library has no immediate stop: zero strength and fade first (LIBRARY_API.md 8.7).
        public void Stop(bool fast)
        {
            if (Ended) return;
            if (fast) { Fx.Amount = 0f; Fx.FadeOut = 0f; }
            Fx.Stop();
        }
    }

    internal static class QcfLibrary
    {
        static volatile HashSet<string> loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static volatile bool Available;
        public static string Status = "not probed";
        public static string Version { get { return QudShaders.VERSION; } }
        // Unity main thread. Loads the library's bundles if they are not loaded yet, then records which of the given
        // shader names really exist. QudShaders.Has and a non-null Play result prove nothing when no bundle loaded.
        public static void Probe(IEnumerable<string> names)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool ok = false;
            try
            {
                ok = QudShaders.Available;
                if (ok) foreach (string n in names) if (!string.IsNullOrEmpty(n) && QudShaders.GetShader(n) != null) found.Add(n);
                Status = QudShaders.Status;
            }
            catch (Exception x) { ok = false; Status = "probe failed: " + x.Message; }
            if (ok) RegisterPaths(found);
            loaded = found; Available = ok;
            if (ok) WarmUp(Bases(found));
        }

        // v0.5.3 (per-matter and motif variants, ART_TECH_CONTRACT 7a / 7b). The library registers every shader of a bundle
        // under the part of its shader path after the LAST '/' (ShaderRegistry.LoadBundle:
        // AddShader(s.name.Substring(s.name.LastIndexOf('/') + 1), ...), ShaderRegistry.cs line 126, VERIFIED_LOCAL in the
        // Workshop copy of Qud Shader Library 1.2.0). Variants are therefore named with a unique leaf,
        // "Hidden/Qeb/_QebStrike_fire" / "Hidden/Qeb/_QebMotif_kirin" (scripts/v053/gen_variants.py), which the library
        // registers by itself as "_QebStrike_fire"; nothing is re-registered and no stock name is shadowed. This only
        // discovers which variant leaves the loaded bundle really holds (Resources.FindObjectsOfTypeAll, a Unity call this
        // repository already uses in src/QebXuanhuanVisual) and adds them to the probed set; a legacy "<family>/<leaf>"
        // path (pre-rename bundle) is counted and ignored.
        public const string PathPrefix = "Hidden/Qeb/";
        public static string RegisterNote = "not run";
        static void RegisterPaths(HashSet<string> found)
        {
            int registered = 0, unsupported = 0, legacy = 0;
            try
            {
                Shader[] all = Resources.FindObjectsOfTypeAll<Shader>();
                for (int i = 0; i < all.Length; i++)
                {
                    Shader s = all[i];
                    string path = s == null ? null : s.name;
                    if (path == null || !path.StartsWith(PathPrefix, StringComparison.Ordinal)) continue;
                    string leaf = path.Substring(PathPrefix.Length);
                    if (leaf.IndexOf('/') >= 0) { legacy++; continue; }
                    if (!QcfVariants.IsVariant(leaf)) continue;          // a base shader: probed by the table already
                    if (!s.isSupported) { unsupported++; continue; }     // as the library itself skips them
                    if (QudShaders.GetShader(leaf) == null) continue;    // not registered by the library: not playable
                    if (found.Add(leaf)) registered++;
                }
                RegisterNote = registered + " variant shaders found" + (unsupported > 0 ? ", " + unsupported + " unsupported here" : "") +
                    (legacy > 0 ? ", " + legacy + " legacy '/' names ignored" : "");
            }
            catch (Exception x) { RegisterNote = "variant discovery failed after " + registered + ": " + x.Message; }
        }
        // The base (family) shaders of a set of names (the variants are "<family>_<leaf>", QcfVariants.IsVariant).
        internal static List<string> Bases(IEnumerable<string> names)
        {
            var list = new List<string>();
            foreach (string n in names) if (!string.IsNullOrEmpty(n) && !QcfVariants.IsVariant(n)) list.Add(n);
            return list;
        }

        // Unity main thread. The first draw of each of our shaders made the game stall (native test E2E 1, launch
        // e2e2: 2.1 s at the first _QebCast, 0.75 s at the first _QebEvolve, 0.43 s at the first _QebDomain), the
        // graphics driver preparing the programs on first use. v0.5.2 drew every shader once into a 16 x 16 target of
        // the default format with no texture bound, and a first use still cost 8-30 ms (E2E 2 and 3).
        // v0.5.3 (stage 1, at start-up): every pass of every own shader is drawn into a target of the size and format the
        // library's chain uses (the screen, RenderTextureFormat.Default as the map camera's LDR source), with every sampler
        // the shaders declare bound to a texture of its real kind (_MainTex a render texture, _QMask / _Form / _QAtlas
        // 2D textures, _QNoise the repeat-wrapped noise) and the contract vectors set, so the driver compiles the program
        // with the states of a real frame. Stage 2 (QcfDirector.WarmLibrary) plays each own shader once through the
        // library at strength 0 when the first map is shown. Times of both go to the boot line / diagnostics.
        // v0.5.3 pass 2: stage 1 draws the BASE shaders only (the family shaders of the table and the motif base); the
        // ~220 per-matter and motif variants are not drawn at start-up (QcfDirector warm-up stage 3 draws the few likely
        // for the current player once it is known; INTEGRATION.md section 14).
        public static string WarmNote = "not run";
        static void WarmUp(IEnumerable<string> names)
        {
            int n = 0, passes = 0; var sw = System.Diagnostics.Stopwatch.StartNew();
            RenderTexture src = null, dst = null;
            Texture2D form = null;
            int w = Math.Max(64, Screen.width), h = Math.Max(64, Screen.height);
            try
            {
                src = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.Default);
                dst = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.Default);
                form = new Texture2D(16, 24, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                foreach (string name in names)
                {
                    if (IsStock(name)) continue;
                    int p = Draw(name, src, dst, form, w, h);
                    if (p > 0) { passes += p; n++; }
                }
                // the first mask textures of the pool are created and uploaded now, not at the first effect
                QcfTextures.Prime(4);
                WarmNote = n + " own base shaders (" + passes + " passes, " + w + "x" + h + " " + RenderTextureFormat.Default + ") warmed up in " + sw.ElapsedMilliseconds + " ms";
            }
            catch (Exception x) { WarmNote = "warm-up failed after " + n + " shaders: " + x.Message; }
            finally
            {
                if (src != null) RenderTexture.ReleaseTemporary(src);
                if (dst != null) RenderTexture.ReleaseTemporary(dst);
                if (form != null) UnityEngine.Object.Destroy(form);
            }
        }
        // Every pass of one own shader drawn once with the states of a real frame. Returns the passes drawn (0: not drawable).
        static int Draw(string name, RenderTexture src, RenderTexture dst, Texture2D form, int w, int h)
        {
            Shader s = QudShaders.GetShader(name);
            if (s == null || !s.isSupported) return 0;
            Texture mask = QcfTextures.Empty(), noise = QcfTextures.Noise(), atlas = QcfTextures.Atlas();
            var m = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                m.SetTexture("_QMask", mask); if (form != null) m.SetTexture("_Form", form);
                if (noise != null) m.SetTexture("_QNoise", noise);
                if (atlas != null) m.SetTexture("_QAtlas", atlas);
                m.SetFloat("_Amt", 1f); m.SetFloat("_T", 0.5f); m.SetFloat("_Prog", 0.5f); m.SetFloat("_Aspect", (float)w / h);
                m.SetVector("_Focus", new Vector4(0.5f, 0.5f, 0f, 0f)); m.SetVector("_Cells", new Vector4(80f, 25f, 0f, 0f));
                m.SetVector("_CellMap", new Vector4(0.5f / 80f, 0.5f / 25f, 1f / 80f, 1f / 25f));
                m.SetVector("_QA", new Vector4(3f, 0.5f, 137f, 1f)); m.SetVector("_QB", new Vector4(0f, 0.5f, 1f, 0f));
                m.SetVector("_QD", new Vector4(40f, 12f, 42f, 12f)); m.SetVector("_QR", new Vector4(1f, 2f, 1f, 0f)); m.SetVector("_QO", new Vector4(0f, 1f, 0.5f, 0.3f));
                m.SetVector("_QG", new Vector4(1f, 0f, 0f, 0f));
                int count = Math.Max(1, m.passCount);
                for (int pass = 0; pass < count; pass++) Graphics.Blit(src, dst, m, pass);
                return count;
            }
            finally { UnityEngine.Object.Destroy(m); }
        }
        // Unity main thread, warm-up stage 3: one variant drawn as stage 1 draws a base (screen-sized targets from the
        // temporary pool). Returns the milliseconds spent, -1 when it could not be drawn.
        public static float WarmOne(string name)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            RenderTexture src = null, dst = null;
            try
            {
                if (!Available || !Has(name) || IsStock(name)) return -1f;
                int w = Math.Max(64, Screen.width), h = Math.Max(64, Screen.height);
                src = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.Default);
                dst = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.Default);
                return Draw(name, src, dst, null, w, h) > 0 ? (float)sw.Elapsed.TotalMilliseconds : -1f;
            }
            finally
            {
                if (src != null) RenderTexture.ReleaseTemporary(src);
                if (dst != null) RenderTexture.ReleaseTemporary(dst);
            }
        }
        // Names of the own BASE shaders the library loaded (for the stage-2 warm-up); variants are left to stage 3.
        public static List<string> OwnLoaded()
        {
            var list = new List<string>();
            foreach (string n in loaded) if (!IsStock(n) && !QcfVariants.IsVariant(n)) list.Add(n);
            return list;
        }
        // Any thread: that shader was loaded at the last probe.
        public static bool Has(string name) { return name != null && loaded.Contains(name); }
        public static int LoadedCount { get { return loaded.Count; } }
        // One of the library's 26 documented stock effects.
        public static bool IsStock(string name)
        {
            foreach (string n in QudShaders.Names) if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        // The library's image effect exists on the map camera and is enabled.
        public static bool CameraLive { get { ShaderCamera c = ShaderCamera.Instance; return c != null && c.isActiveAndEnabled; } }
        // The library has not played anything on the current map camera yet (it adds its component on the first Play).
        public static bool CameraAbsent { get { return ShaderCamera.Instance == null; } }

        // Unity main thread. Null when nothing can be drawn.
        public static QcfHandle Play(QcfPlay p)
        {
            if (!Available || p == null || !Has(p.Shader) || GameManager.MainCamera == null) return null;
            var fx = new ShaderFX(p.Shader);
            fx.For(p.Seconds).Strength(p.Amount).Fades(p.FadeIn, p.FadeOut).After(p.Delay).Refire(p.Refire).OnLayer(p.Layer);
            // At goes last so that a missing followed object falls back to the cell (LIBRARY_API.md 7.3).
            if (p.Follow != null) fx.Following(p.Follow);
            fx.At(p.X, p.Y);
            if (p.Contract != null) for (int i = 0; i < p.Contract.Count; i++) Apply(fx, p.Contract[i]);
            if (p.Values != null) for (int i = 0; i < p.Values.Length; i++) Apply(fx, p.Values[i]);
            if (p.TextureName != null && p.Texture != null) fx.Set(p.TextureName, p.Texture);
            if (p.FormName != null && p.Form != null) fx.Set(p.FormName, p.Form);
            if (p.Noise != null) fx.Set(QcfDirector.NoiseTexture, p.Noise);
            if (p.Atlas != null) fx.Set(QcfDirector.AtlasTexture, p.Atlas);
            var h = new QcfHandle { Fx = fx, Frame = Time.frameCount };
            // Runs on the main thread when the effect ends: finished, stopped by us, or stopped by somebody else.
            fx.Then(delegate (ShaderFX done) { h.Ended = true; });
            QudShaders.Play(fx);
            return h;
        }
        static void Apply(ShaderFX fx, QcfValue v)
        {
            if (v == null || string.IsNullOrEmpty(v.Name)) return;
            if (v.Kind == 0) fx.Set(v.Name, v.F); else if (v.Kind == 1) fx.Set(v.Name, v.V); else fx.Set(v.Name, v.C);
        }
    }
}
