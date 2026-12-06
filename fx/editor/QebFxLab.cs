// QEB effects lab: a Unity editor service for the v0.5.2 shader effects (original work of this project).
//
// Started once in batch mode (with graphics):
//   Unity.exe -batchmode -projectPath <project> -executeMethod QebFxLab.Serve -requests <folder> -logFile <log>
// It then serves request files dropped into <folder>:
//   <id>.req.json  ->  <id>.done.json   (requests are handled one at a time, oldest first)
// Kinds:
//   render  compiles the named shaders with the real Unity compiler and renders them the way the Qud Shader Library's
//           ShaderCamera does in the game (same uniforms, same pass chaining, same envelope), over a map image, at the
//           requested times, into PNG files. This is what lets effects be judged on rendered pixels outside the game.
//   build   builds every shader under a folder into one asset bundle per installed platform (what the mod ships).
//   ping    answers with the editor version.
// A file named server.stop in the folder ends the service.
// Nothing here is shipped in a mod package; the game never compiles this file.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class QebFxLab
{
    [Serializable] public class NamedFloat { public string name; public float value; }
    [Serializable] public class NamedVec { public string name; public float x, y, z, w; }
    [Serializable] public class NamedTex { public string name; public string path; public bool point; public bool repeat; }
    [Serializable] public class Stamp { public string name; public float x, y, w, at; }      // sets (x, y, at, w) once effect time >= at ... see Apply
    [Serializable]
    public class Layer
    {
        public string shader;                 // asset path, or the play name (last part of the shader path)
        public float seconds = 4f, amount = 1.25f, fadeIn = 0.35f, fadeOut = 0.5f, delay = 0f, refire = 0f;
        public int layer = 0;
        public float cellX = -1f, cellY = -1f;   // anchor cell; negative = the request's player cell
        public NamedFloat[] floats; public NamedVec[] vectors; public NamedVec[] colors; public NamedTex[] textures; public Stamp[] stamps;
    }
    [Serializable]
    public class Request
    {
        public string id, kind = "render", outDir;
        // render
        public int width = 1920, height = 1080;
        public string background;             // PNG drawn as the map; empty = flat dark grey
        public float mapX0 = 0.00625f, mapY0 = 0.02f, mapDX = 0.0125f, mapDY = 0.04f;   // _CellMap (vUv of cell 0,0 centre; step per cell)
        public float playerX = 40f, playerY = 12f;
        public float[] times;                 // seconds on the shared clock; one PNG per entry
        public Layer[] layers;
        public string prefix;                 // output file prefix (default: id)
        // build
        public string shaderFolder = "Assets/QebFx", bundle = "qebfx";
    }
    [Serializable]
    public class Response
    {
        public string id; public bool ok; public string unity; public float ms;
        public List<string> errors = new List<string>(); public List<string> warnings = new List<string>(); public List<string> files = new List<string>();
    }

    static string Dir;
    static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, DateTime> TextureTimes = new Dictionary<string, DateTime>();

    static string Arg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return null;
    }

    public static void Serve()
    {
        Dir = Arg("-requests");
        if (string.IsNullOrEmpty(Dir)) { Debug.LogError("QEBFX: -requests <folder> is required"); EditorApplication.Exit(2); return; }
        Directory.CreateDirectory(Dir);
        EditorSettings.asyncShaderCompilation = false;      // never render with the placeholder shader
        ShaderUtil.allowAsyncCompilation = false;
        File.WriteAllText(Path.Combine(Dir, "server.ready"), Application.unityVersion + " " + SystemInfo.graphicsDeviceType + " " + SystemInfo.graphicsDeviceName + " colorSpace=" + QualitySettings.activeColorSpace);
        Debug.Log("QEBFX lab serving " + Dir);
        EditorApplication.update += Tick;
    }

    static double NextScan;
    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < NextScan) return;
        NextScan = EditorApplication.timeSinceStartup + 0.05;
        try
        {
            if (File.Exists(Path.Combine(Dir, "server.stop")))
            {
                File.Delete(Path.Combine(Dir, "server.stop"));
                if (File.Exists(Path.Combine(Dir, "server.ready"))) File.Delete(Path.Combine(Dir, "server.ready"));
                EditorApplication.Exit(0);
                return;
            }
            string[] reqs = Directory.GetFiles(Dir, "*.req.json");
            if (reqs.Length == 0) return;
            Array.Sort(reqs, delegate (string a, string b) { return File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)); });
            string file = reqs[0];
            string text;
            try { text = File.ReadAllText(file); } catch (IOException) { return; }       // still being written
            Response res = new Response { unity = Application.unityVersion };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                Request req = JsonUtility.FromJson<Request>(text);
                res.id = req.id;
                if (req.kind == "ping") res.ok = true;
                else if (req.kind == "build") Build(req, res);
                else Render(req, res);
            }
            catch (Exception ex) { res.ok = false; res.errors.Add(ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace); }
            res.ms = watch.ElapsedMilliseconds;
            string done = file.Substring(0, file.Length - ".req.json".Length) + ".done.json";
            File.WriteAllText(done + ".tmp", JsonUtility.ToJson(res, true));
            if (File.Exists(done)) File.Delete(done);
            File.Move(done + ".tmp", done);
            File.Delete(file);
        }
        catch (Exception ex) { Debug.LogError("QEBFX tick: " + ex); }
    }

    // ------------------------------------------------------------------------------------------------ shaders

    static Shader Find(string name, Response res)
    {
        Shader s = null;
        if (name.EndsWith(".shader", StringComparison.OrdinalIgnoreCase)) s = AssetDatabase.LoadAssetAtPath<Shader>(name.Replace('\\', '/'));
        else
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets" }))
            {
                Shader c = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                if (c != null && (c.name == name || c.name.EndsWith("/" + name, StringComparison.OrdinalIgnoreCase))) { s = c; break; }
            }
        }
        if (s == null) { res.errors.Add("no shader: " + name); return null; }
        Messages(s, res);
        return s;
    }

    static bool Messages(Shader s, Response res)
    {
        bool bad = false;
        foreach (ShaderMessage m in ShaderUtil.GetShaderMessages(s))
        {
            string line = s.name + " (" + m.file + ":" + m.line + "): " + m.message;
            if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) { res.errors.Add(line); bad = true; }
            else if (!res.warnings.Contains(line)) res.warnings.Add(line);
        }
        if (ShaderUtil.ShaderHasError(s) && !bad) { res.errors.Add(s.name + ": shader has errors"); bad = true; }
        return !bad;
    }

    static Texture2D Tex(string path, bool point, bool repeat)
    {
        string key = path + "|" + point + "|" + repeat;
        DateTime stamp = File.GetLastWriteTimeUtc(path);
        Texture2D t;
        if (Textures.TryGetValue(key, out t) && t != null && TextureTimes[key] == stamp) return t;
        t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(path));
        t.filterMode = point ? FilterMode.Point : FilterMode.Bilinear;
        t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        t.hideFlags = HideFlags.HideAndDontSave;
        Textures[key] = t; TextureTimes[key] = stamp;
        return t;
    }

    // ------------------------------------------------------------------------------------------------ render

    /// <summary>The library's envelope (ShaderCamera.Envelope): fade-in, fade-out, negative when over.</summary>
    static float Envelope(Layer L, float t)
    {
        float env = L.fadeIn > 0f ? Mathf.Clamp01(t / L.fadeIn) : 1f;
        if (L.seconds > 0f)
        {
            if (t > L.seconds) return -1f;
            if (L.fadeOut > 0f) env = Mathf.Min(env, Mathf.Clamp01((L.seconds - t) / L.fadeOut));
        }
        return env;
    }

    static void Render(Request req, Response res)
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        if (req.layers == null || req.layers.Length == 0) { res.errors.Add("no layers"); return; }
        if (req.times == null || req.times.Length == 0) req.times = new[] { 0.5f };
        string outDir = string.IsNullOrEmpty(req.outDir) ? Dir : req.outDir;
        Directory.CreateDirectory(outDir);
        int w = Mathf.Clamp(req.width, 16, 8192), h = Mathf.Clamp(req.height, 16, 8192);

        List<Layer> layers = new List<Layer>(req.layers);
        layers.Sort(delegate (Layer a, Layer b) { return a.layer.CompareTo(b.layer); });       // List.Sort is unstable, as in the library
        Material[] mats = new Material[layers.Count];
        for (int i = 0; i < layers.Count; i++)
        {
            Shader s = Find(layers[i].shader, res);
            if (s == null) continue;
            mats[i] = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
        }
        if (res.errors.Count > 0) { foreach (Material m in mats) if (m != null) UnityEngine.Object.DestroyImmediate(m); return; }

        Texture2D back = null;
        if (!string.IsNullOrEmpty(req.background)) back = Tex(req.background, false, false);
        RenderTexture source = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32), a = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32), b = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
        Texture2D read = new Texture2D(w, h, TextureFormat.RGB24, false);
        try
        {
            if (back != null) Graphics.Blit(back, source);
            else { RenderTexture.active = source; GL.Clear(true, true, new Color(0.06f, 0.07f, 0.08f, 1f)); RenderTexture.active = null; }
            float aspect = (float)w / h;
            Vector4 cellMap = new Vector4(req.mapX0, req.mapY0, req.mapDX, req.mapDY);
            for (int f = 0; f < req.times.Length; f++)
            {
                float now = req.times[f];
                RenderTexture current = source;
                for (int i = 0; i < layers.Count; i++)
                {
                    Layer L = layers[i];
                    float t = now - L.delay;
                    if (t < 0f) continue;
                    float env = Envelope(L, t);
                    if (env < 0f) continue;
                    float cx = L.cellX < 0f ? req.playerX : L.cellX, cy = L.cellY < 0f ? req.playerY : L.cellY;
                    Vector2 focus = new Vector2(cellMap.x + cx * cellMap.z, cellMap.y + cy * cellMap.w);
                    // the library re-fires bursts every Refire seconds unless the effect is within 1.5 s of its end
                    float click = t;
                    if (L.refire > 0f)
                    {
                        float last = L.seconds > 0f ? Mathf.Max(0f, L.seconds - 1.5f) : float.MaxValue;
                        float fired = Mathf.Floor(Mathf.Min(t, last) / L.refire) * L.refire;
                        click = t - fired;
                    }
                    Material m = mats[i];
                    m.SetFloat("_Amt", L.amount * env);
                    m.SetFloat("_T", t);
                    m.SetFloat("_Prog", L.seconds > 0f ? Mathf.Clamp01(t / L.seconds) : Mathf.Repeat(t / 8f, 1f));
                    m.SetFloat("_Aspect", aspect);
                    m.SetVector("_Focus", new Vector4(focus.x, focus.y, 0f, 0f));
                    m.SetVector("_Click", new Vector4(focus.x, focus.y, click, 0f));
                    m.SetVector("_Cells", new Vector4(80f, 25f, 0f, 0f));
                    m.SetVector("_Player", new Vector4(req.playerX, req.playerY, 0f, 0f));
                    m.SetVector("_CellMap", cellMap);
                    if (L.floats != null) foreach (NamedFloat v in L.floats) m.SetFloat(v.name, v.value);
                    if (L.vectors != null) foreach (NamedVec v in L.vectors) m.SetVector(v.name, new Vector4(v.x, v.y, v.z, v.w));
                    if (L.colors != null) foreach (NamedVec v in L.colors) m.SetColor(v.name, new Color(v.x, v.y, v.z, v.w));
                    if (L.textures != null) foreach (NamedTex v in L.textures) m.SetTexture(v.name, Tex(v.path, v.point, v.repeat));
                    // ShaderFX.Stamp(name, x, y, w, delay): the vector is (x, y, moment, w), the moment on the effect's clock
                    if (L.stamps != null) foreach (Stamp v in L.stamps) m.SetVector(v.name, new Vector4(v.x, v.y, v.at, v.w));
                    RenderTexture next = current == a ? b : a;
                    Graphics.Blit(current, next, m);
                    current = next;
                }
                RenderTexture.active = current;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                read.Apply(false);
                RenderTexture.active = null;
                string name = (string.IsNullOrEmpty(req.prefix) ? req.id : req.prefix) + "-" + f.ToString("00", CultureInfo.InvariantCulture) + ".png";
                string path = Path.Combine(outDir, name);
                File.WriteAllBytes(path, read.EncodeToPNG());
                res.files.Add(path.Replace('\\', '/'));
            }
            res.ok = true;
        }
        finally
        {
            RenderTexture.active = null;
            source.Release(); a.Release(); b.Release();
            UnityEngine.Object.DestroyImmediate(source); UnityEngine.Object.DestroyImmediate(a); UnityEngine.Object.DestroyImmediate(b);
            UnityEngine.Object.DestroyImmediate(read);
            foreach (Material m in mats) if (m != null) UnityEngine.Object.DestroyImmediate(m);
        }
    }

    // ------------------------------------------------------------------------------------------------ build

    static void Build(Request req, Response res)
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        if (string.IsNullOrEmpty(req.outDir)) { res.errors.Add("outDir is required"); return; }
        List<string> shaders = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { req.shaderFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Shader s = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (s == null) { res.errors.Add("could not load " + path); continue; }
            Messages(s, res);
            shaders.Add(path);
        }
        if (shaders.Count == 0) res.errors.Add("no shaders under " + req.shaderFolder);
        if (res.errors.Count > 0) return;
        var targets = new List<KeyValuePair<BuildTarget, string>>
        {
            new KeyValuePair<BuildTarget, string>(BuildTarget.StandaloneWindows64, "windows"),
            new KeyValuePair<BuildTarget, string>(BuildTarget.StandaloneOSX, "osx"),
            new KeyValuePair<BuildTarget, string>(BuildTarget.StandaloneLinux64, "linux")
        };
        bool any = false;
        foreach (var t in targets)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, t.Key)) { res.warnings.Add("build support not installed: " + t.Value); continue; }
            string dir = Path.Combine(req.outDir, t.Value);
            Directory.CreateDirectory(dir);
            AssetBundleBuild b = new AssetBundleBuild { assetBundleName = req.bundle + "_" + t.Value, assetNames = shaders.ToArray() };
            var manifest = BuildPipeline.BuildAssetBundles(dir, new[] { b }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, t.Key);
            if (manifest == null) { res.errors.Add("build failed: " + t.Value); continue; }
            any = true;
            res.files.Add(Path.Combine(dir, req.bundle + "_" + t.Value).Replace('\\', '/'));
        }
        res.warnings.Add("shaders: " + shaders.Count);
        res.ok = any && res.errors.Count == 0;
    }
}
