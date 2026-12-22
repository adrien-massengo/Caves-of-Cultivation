using System;
using System.Collections.Generic;
using ConsoleLib.Console;
using UnityEngine;
using XRL;
using XRL.UI;
using XRL.World;
using GameObject = XRL.World.GameObject;
using ColorUtility = ConsoleLib.Console.ColorUtility;
using XRL.World.Effects;
using XRL.World.Parts;

// v0.5.6 creature indicators and drawn flames: threat rings (OptionQebThreatRings), health bars (OptionQebHealthBars),
// speech bubbles (OptionQebTalkMarkers) and flames on burning things (OptionQebBurningFlames). Presentation only: no
// Harmony, no saved state (no "talked" property), no events fired; the game thread only reads objects and, for flames,
// restores the colours the Burning effect flashes into one already-rendered buffer cell.
//
// Two halves:
//  * Game thread (QebMapOverlay, driven once per rendered frame by QebMapGround's after-render callback): for each
//    explored cell that is visible AND lit (VisibilityMap && (int)LightMap > 1, the Cell.Render rule for drawing
//    creatures), take the object Cell.Render drew (QebMapGround.Drawn, mirror of Cell:616-658) and, when it has a
//    Brain and is not the player, compute ring / bar / bubble; flames when a Render.Visible object of that cell has the
//    Burning effect. Entries go to a bounded struct array (<= 2000) swapped to the UI thread under a lock.
//  * UI thread (QebMapOverlayView, one DontDestroyOnLoad MonoBehaviour, boot like QxvBoot through GameManager.uiQueue):
//    each LateUpdate builds ONE mesh (reused mesh and vertex arrays, one material, one procedurally drawn 64x64 atlas
//    made once) with quads placed from GameManager.ConsoleCharacterTransform[x,y].position, so it follows the map
//    sprites at any zoom, with the HD tile layer, and during camera shake.
//
// Symbols (VERIFIED_LOCAL, 2.0.211.58 decompiles in <private build cache>,map}/, 2026-12-07):
//  * GameObject.Brain / Render / Physics fields; IsPlayerLed() -> Brain.IsPlayerLed() walks PartyLeader up to the player
//    or LeftBehindByPlayer (Brain:1484; followers, beguiled/proselytized/dominated companions and summons are party
//    members); IsHostileTowards(GameObject) -> Brain.IsHostileTowards; HasProperName (GameObject:1119); hitpoints /
//    baseHitpoints = Statistics["Hitpoints"].Value / BaseValue (GameObject:1164-1190); HasEffect<T>() exact type match
//    (GameObject:8380); GetPart<T>/HasPart<T>.
//  * XRL.World.Parts.ConversationScript.Quest (string); XRL.World.Parts.GenericInventoryRestocker (restocking
//    merchants); XRLGame.HasFinishedQuest(string) (XRLGame:1206).
//  * XRL.World.Effects.Burning: present while the object is aflame (EndTurn removes it when !Physics.IsAflame());
//    Burning.Render(RenderEvent) randomly sets ColorString &R/&r/&R/&Y with BackgroundString ^W/^W/^k/^k
//    (CoatedInPlasma: &G/&g/&G/&Y with ^g/^Y/^k/^k) and never DetailColor - that is the vanilla flashing. Physics.IsAflame
//    alone is temperature (Temperature >= FlameTemperature, Physics:652) and is NOT used, so a hot creature without the
//    Burning effect gets no flames.
//  * GameManager.Instance, CurrentGameView (== Options.StageViewID "Stage" for the map view), ConsoleCharacter
//    (ex3DSprite2[80,25]) / ConsoleCharacterTransform (Transform[80,25]); map sprites sit at getTileCenter(x,y) =
//    (x*16 - 632, 288 - y*24, z 100) (GameManager:1645), 16x24 world units per cell; the frame overlay sprites sit at
//    z 90 and the backdrop at z 1000, so lower z is nearer the camera. Tile sprites use "Kobold/Alpha Blended Dual
//    Color"/"Truecolor" whose serialized tags are Queue=Transparent (resources.assets, read 2026-12-07); this mesh uses
//    the Transparent-queue built-in "Sprites/Default" (name present in globalgamemanagers' always-included list) at
//    z = tile z - 2, so it sorts in front of the tiles and keeps behind anything nearer (overlay frame, UI).
//  * GameManager.uiQueue.queueTask(Action) (as QxvBoot / QcfWorld use it).
namespace QudEvolutionBenchmark
{
    public struct QebMapMark
    {
        public byte X, Y;
        public byte Ring;      // 0 none, 1 ally (player-led), 2 hostile
        public byte Bar;       // 0 none, 1..7 health step (7 = nearly full)
        public bool Bubble, Flame;
    }

    public static class QebMapOverlay
    {
        public const int MaxEntries = 2000, BarSteps = 7;

        // Diagnostics (tests; never saved).
        public static int Rings, Bars, Bubbles, Flames, Quads, Snapshots;
        public static string LastError;

        // ---- flags (game thread; refreshed by QebMapGround.ReadFlags at most every 250 ms) ----
        internal static readonly QebLatch Latch = new QebLatch("the rings, bars, bubbles and flames on the map");
        static bool rings, bars, talk, flames, reduced, broke;   // broke: this frame has had its fault
        public static bool Wanted { get { return !Latch.Off && (rings || bars || talk || flames); } }

        internal static void ReadFlags()
        {
            rings = QebPresentationOptions.ThreatRingsOn && !QebCompat.StepAsideRings;
            bars = QebPresentationOptions.HealthBarsOn && !QebCompat.StepAsideHealthBars;
            talk = QebPresentationOptions.TalkMarkersOn && !QebCompat.StepAsideTalkMarkers;
            flames = QebPresentationOptions.BurningFlamesOn && !QebCompat.StepAsideFlames;
            reduced = QebPresentationOptions.ReducedMotion;
        }

        // ---- snapshot (back: game thread only; front: under gate) ----
        static readonly object gate = new object();
        static QebMapMark[] back = new QebMapMark[MaxEntries], front = new QebMapMark[MaxEntries];
        static int backCount, frontCount, frontTick, frontVersion;
        static bool frontReduced;
        static int rCount, bCount, tCount, fCount;
        static int lastEnsure = -1;

        // ---- per-object relation cache (game thread), refreshed every 300 ms per object, cleared on zone change ----
        struct Rel { public int Stamp; public byte Ring; public bool Talk; }
        static readonly Dictionary<GameObject, Rel> rel = new Dictionary<GameObject, Rel>(64);

        internal static void Boot()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.uiQueue != null) { gm.uiQueue.queueTask(QebMapOverlayView.Ensure); lastEnsure = Environment.TickCount; }
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB map overlay: boot failed: " + x.Message); }
        }

        internal static void ResetGame()
        {
            rel.Clear();
            backCount = 0;
            Publish();
        }

        internal static void ZoneChanged()
        {
            rel.Clear();
            backCount = 0;
            Publish();          // clear at once; this frame's EndFrame publishes the new zone
        }

        internal static void PublishEmptyIfNeeded()
        {
            Rings = Bars = Bubbles = Flames = 0;    // diagnostics follow what is published, also on the early-return paths
            if (frontCount == 0) return;
            backCount = 0;
            Publish();
        }

        internal static void BeginFrame(Zone zone)
        {
            backCount = 0; rCount = bCount = tCount = fCount = 0; broke = false;
            if (rel.Count > 512) rel.Clear();
        }

        internal static void EndFrame()
        {
            if (!Wanted) { PublishEmptyIfNeeded(); Rings = Bars = Bubbles = Flames = 0; return; }
            Publish(); if (!broke) Latch.Good(QebLatch.Frame);
            Rings = rCount; Bars = bCount; Bubbles = tCount; Flames = fCount;
            // The view attaches itself through the UI queue; retry every 2 s until it reports in.
            if (!QebMapOverlayView.Attached && (lastEnsure == -1 || unchecked(Environment.TickCount - lastEnsure) > 2000)) Boot();
        }

        static void Publish()
        {
            lock (gate)
            {
                QebMapMark[] t = front; front = back; back = t;
                frontCount = backCount; frontTick = Environment.TickCount; frontReduced = reduced;
                frontVersion++;
            }
            backCount = 0;
            Snapshots++;
        }

        // UI thread: copy the newest snapshot (only when it changed); tick and reduced-motion are always refreshed.
        internal static void Copy(QebMapMark[] into, ref int count, ref int version, ref int tick, ref bool reducedMotion)
        {
            lock (gate)
            {
                tick = frontTick; reducedMotion = frontReduced;
                if (version == frontVersion) return;
                version = frontVersion;
                count = Math.Min(frontCount, into.Length);
                Array.Copy(front, into, count);
            }
        }

        internal static void Fail(Exception x, int path)
        {
            if (Latch.Off) return;
            LastError = x.GetType().Name + ": " + x.Message; Latch.Hit(x, path);
            if (Latch.Off && path == QebLatch.Frame) { backCount = 0; try { Publish(); } catch (Exception) { } }   // the marks belong to the game thread
        }

        // ------------------------------------------------------------------ per visible+lit cell (game thread)
        internal static void VisitLiveCell(Cell cell, ConsoleChar ch, int x, int y, GameObject player, bool near)
        {
            if (Latch.Off || backCount >= MaxEntries) return;
            try
            {
                GameObject o = QebMapGround.Drawn(cell, true, player, near);
                QebMapMark m = default(QebMapMark);
                if (o != null && o.Brain != null && !ReferenceEquals(o, player))
                {
                    if (rings || talk)
                    {
                        Rel r = Relation(o, player);
                        if (rings) m.Ring = r.Ring;
                        if (talk) m.Bubble = r.Talk;
                    }
                    if (bars)
                    {
                        int max = o.baseHitpoints, hp = o.hitpoints;
                        if (max > 0 && hp < max)
                        {
                            int step = hp <= 0 ? 1 : (int)Math.Ceiling(hp * (double)BarSteps / max);
                            m.Bar = (byte)Mathf.Clamp(step, 1, BarSteps);
                        }
                    }
                }
                if (flames)
                {
                    m.Flame = AnyBurning(cell);
                    if (m.Flame && o != null && o.HasEffect<Burning>()) Unflash(o, ch);
                }
                if (m.Ring == 0 && m.Bar == 0 && !m.Bubble && !m.Flame) return;
                m.X = (byte)x; m.Y = (byte)y;
                back[backCount++] = m;
                if (m.Ring != 0) rCount++;
                if (m.Bar != 0) bCount++;
                if (m.Bubble) tCount++;
                if (m.Flame) fCount++;
            }
            catch (Exception e) { if (!broke) { broke = true; Fail(e, QebLatch.Frame); } }   // many cells can break for one reason
        }

        static Rel Relation(GameObject o, GameObject player)
        {
            int now = Environment.TickCount;
            Rel r;
            if (rel.TryGetValue(o, out r) && unchecked(now - r.Stamp) < 300) return r;
            r = default(Rel);
            r.Stamp = now;
            bool led = o.IsPlayerLed();
            bool hostile = !led && o.IsHostileTowards(player);
            r.Ring = led ? (byte)1 : hostile ? (byte)2 : (byte)0;
            if (!led && !hostile)
            {
                ConversationScript cs = o.GetPart<ConversationScript>();
                if (cs != null)
                {
                    bool quest = false;
                    if (!string.IsNullOrEmpty(cs.Quest))
                    {
                        XRLGame game = The.Game;
                        quest = game != null && !game.HasFinishedQuest(cs.Quest);
                    }
                    r.Talk = quest || o.HasPart<GenericInventoryRestocker>() || o.HasProperName;
                }
            }
            rel[o] = r;
            return r;
        }

        static bool AnyBurning(Cell cell)
        {
            var rack = cell.Objects;
            if (rack == null) return false;
            GameObject[] arr = rack.GetArray();
            int count = rack.Count;
            for (int j = 0; j < count && j < arr.Length; j++)
            {
                GameObject o = arr[j];
                if (o == null) continue;
                XRL.World.Parts.Render r = o.Render;
                if (r == null || r.Never || !r.Visible) continue;
                if (o.HasEffect<Burning>()) return true;
            }
            return false;
        }

        // Undo only the Burning effect's flash on the drawn object's cell: when the buffer still shows one of the
        // effect's foreground/background pairs, put back the object's own foreground (not for player-controlled
        // objects, whose foreground may carry the game's HP colour) and its own background ('k' unless its
        // ColorString names one). Detail is never touched (Burning does not change it).
        static void Unflash(GameObject o, ConsoleChar ch)
        {
            var map = ColorUtility.ColorMap;
            Color f = ch.Foreground, b = ch.Background;
            bool fgHit = Near(f, map['R']) || Near(f, map['r']) || Near(f, map['Y']) || Near(f, map['G']) || Near(f, map['g']);
            bool bgHit = Near(b, map['W']) || Near(b, map['k']) || Near(b, map['g']) || Near(b, map['Y']);
            if (!fgHit || !bgHit) return;
            XRL.World.Parts.Render r = o.Render;
            if (r == null) return;
            Color fg, detail, bg;
            if (!o.IsPlayerControlled() && QebMapGround.BaseColours(r, out fg, out detail)) ch.Foreground = fg;
            if (!QebMapGround.TryBackground(r.ColorString, out bg)) bg = map['k'];
            ch.Background = bg;
        }

        static bool Near(Color a, Color b)
        {
            return Math.Abs(a.r - b.r) <= 0.004f && Math.Abs(a.g - b.g) <= 0.004f && Math.Abs(a.b - b.b) <= 0.004f;
        }
    }

    // ---------------------------------------------------------------------- UI thread
    public sealed class QebMapOverlayView : MonoBehaviour
    {
        public static volatile bool Attached;
        static QebMapOverlayView instance;

        const int Atlas = 64;
        const float CellW = 16f, CellH = 24f, ZOffset = 2f;
        const int MaxQuads = QebMapOverlay.MaxEntries * 7;   // ring + bar(2) + bubble + flames(3)

        // Atlas regions in texels, top-down: x, y, w, h.
        static readonly RectInt WhiteR = new RectInt(1, 1, 2, 2);
        static readonly RectInt RingR = new RectInt(0, 8, 32, 12);
        static readonly RectInt BubbleR = new RectInt(36, 0, 14, 12);
        const int FlameY = 24, FlameW = 12, FlameH = 18, FlameStride = 14, FlameFrames = 4;

        static readonly Color32 AllyCol = new Color32(96, 214, 140, 235), HostileCol = new Color32(226, 74, 58, 240);
        static readonly Color32 TrackCol = new Color32(12, 14, 20, 215), BubbleCol = new Color32(244, 234, 204, 255);
        static readonly Color32 White = new Color32(255, 255, 255, 255);
        static readonly Color32[] StepCol = BuildSteps();

        Mesh mesh;
        Material material;
        Texture2D atlas;
        MeshRenderer meshRenderer;
        Vector3[] verts;
        Vector2[] uvs;
        Color32[] cols;
        int[] tris;
        int cap, quads;
        readonly QebMapMark[] local = new QebMapMark[QebMapOverlay.MaxEntries];
        int localCount, version = -1, tick;
        bool reducedMotion, failed;
        float minX, minY, maxX, maxY, minZ, maxZ;

        public static void Ensure()
        {
            try
            {
                if (instance != null) return;
                UnityEngine.GameObject go = new UnityEngine.GameObject("QEB Map Overlay");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<QebMapOverlayView>();
            }
            catch (Exception x)
            {
                QebMapOverlay.LastError = "attach: " + x.Message;
                MetricsManager.LogWarning("QEB map overlay: attach failed: " + x.Message);
            }
        }

        void Awake()
        {
            try
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("UI/Default");
                if (shader == null) shader = Shader.Find("Unlit/Transparent");
                if (shader == null) throw new InvalidOperationException("no transparent built-in shader found");
                atlas = BuildAtlas();
                material = new Material(shader);
                material.mainTexture = atlas;
                material.name = "QEB map overlay";
                mesh = new Mesh();
                mesh.name = "QEB map overlay";
                mesh.MarkDynamic();
                gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                meshRenderer = gameObject.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = material;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.enabled = false;
                Grow(256);
                Attached = true;
                MetricsManager.LogInfo("QEB map overlay: attached (shader " + shader.name + ").");
            }
            catch (Exception x)
            {
                failed = true; Attached = true;   // do not keep re-attaching a view that cannot draw
                QebMapOverlay.LastError = "init: " + x.Message;
                MetricsManager.LogWarning("QEB map overlay: disabled, could not initialise: " + x);
            }
        }

        void Grow(int want)
        {
            int n = Math.Min(MaxQuads, Math.Max(want, cap * 2));
            if (n <= cap) return;
            Vector3[] v = new Vector3[n * 4]; Vector2[] u = new Vector2[n * 4]; Color32[] c = new Color32[n * 4]; int[] t = new int[n * 6];
            for (int q = 0; q < n; q++)
            {
                int b = q * 4, i = q * 6;
                t[i] = b; t[i + 1] = b + 1; t[i + 2] = b + 2; t[i + 3] = b; t[i + 4] = b + 2; t[i + 5] = b + 3;
            }
            if (verts != null && quads > 0)
            {
                Array.Copy(verts, v, quads * 4); Array.Copy(uvs, u, quads * 4); Array.Copy(cols, c, quads * 4);
            }
            verts = v; uvs = u; cols = c; tris = t; cap = n;
        }

        void Hide()
        {
            if (meshRenderer != null && meshRenderer.enabled) meshRenderer.enabled = false;
            QebMapOverlay.Quads = 0;
        }

        void LateUpdate()
        {
            if (!QebMapGround.IsOwner)
            {
                // A newer copy of the mod took over (mod reload): this view belongs to the old assembly.
                Hide();
                if (ReferenceEquals(instance, this)) { instance = null; Attached = false; }
                Destroy(gameObject);
                return;
            }
            if (failed) return;
            if (QebMapOverlay.Latch.Off) { Hide(); return; }
            try
            {
                QebMapOverlay.Copy(local, ref localCount, ref version, ref tick, ref reducedMotion);
                GameManager gm = GameManager.Instance;
                if (gm == null || localCount == 0 || gm.CurrentGameView != Options.StageViewID || unchecked(Environment.TickCount - tick) > 1000)
                {
                    Hide();
                    return;
                }
                Transform[,] tr = gm.ConsoleCharacterTransform;
                ex3DSprite2[,] spr = gm.ConsoleCharacter;
                if (tr == null || spr == null || ReferenceEquals(spr[0, 0], null)) { Hide(); return; }
                int layer = spr[0, 0].gameObject.layer;
                if (gameObject.layer != layer) gameObject.layer = layer;

                int baseFrame = reducedMotion ? 0 : (int)(Time.unscaledTime * 7f);   // ~7 fps, calm
                quads = 0;
                minX = minY = minZ = float.MaxValue; maxX = maxY = maxZ = float.MinValue;
                for (int e = 0; e < localCount; e++)
                {
                    QebMapMark m = local[e];
                    if (m.X >= 80 || m.Y >= 25) continue;
                    Transform t = tr[m.X, m.Y];
                    if (ReferenceEquals(t, null)) continue;
                    if (cap - quads < 7) { if (cap >= MaxQuads) break; Grow(cap * 2); }
                    Vector3 c = t.position;
                    float left = c.x - CellW * 0.5f, top = c.y + CellH * 0.5f, z = c.z - ZOffset;
                    // bottom: ring at the feet
                    if (m.Ring != 0) Quad(left, top - 18f, 16f, 6f, z, RingR, m.Ring == 1 ? AllyCol : HostileCol);
                    // middle/bottom: flames at the sides and one low in front
                    if (m.Flame)
                    {
                        int seed = m.X * 3 + m.Y * 5;
                        Quad(left - 1f, top - 11f, 6f, 9f, z, Flame((baseFrame + seed) % FlameFrames, reducedMotion ? 0 : -1), White);
                        Quad(left + 11f, top - 9f, 6f, 9f, z, Flame((baseFrame + seed + 2) % FlameFrames, reducedMotion ? 2 : -1), White);
                        Quad(left + 5.5f, top - 15f, 5f, 7.5f, z, Flame((baseFrame + seed + 1) % FlameFrames, reducedMotion ? 1 : -1), White);
                    }
                    // top: health bar (shortened when the bubble takes the top-right corner)
                    if (m.Bar != 0)
                    {
                        float x0 = 1f, w = m.Bubble ? 8.5f : 14f;
                        Quad(left + x0, top - 0.5f, w, 2.5f, z, WhiteR, TrackCol);
                        float fill = (w - 1f) * m.Bar / QebMapOverlay.BarSteps;
                        Quad(left + x0 + 0.5f, top - 1f, fill, 1.5f, z, WhiteR, StepCol[m.Bar]);
                    }
                    // top-right: speech bubble
                    if (m.Bubble) Quad(left + 9f, top, 7f, 6f, z, BubbleR, BubbleCol);
                }
                if (quads == 0) { Hide(); return; }
                mesh.Clear(true);
                mesh.SetVertices(verts, 0, quads * 4);
                mesh.SetUVs(0, uvs, 0, quads * 4);
                mesh.SetColors(cols, 0, quads * 4);
                mesh.SetTriangles(tris, 0, quads * 6, 0, false);
                mesh.bounds = new Bounds(new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f),
                    new Vector3(maxX - minX, maxY - minY, Math.Max(0.01f, maxZ - minZ)));
                if (!meshRenderer.enabled) meshRenderer.enabled = true;
                QebMapOverlay.Quads = quads; QebMapOverlay.Latch.Good(QebLatch.Window);
            }
            catch (Exception x)
            {
                Hide(); QebMapOverlay.Fail(x, QebLatch.Window);
            }
        }

        // Static frame under reduced motion (fixed per flame), else the animated one.
        static RectInt Flame(int frame, int staticFrame)
        {
            int f = staticFrame >= 0 ? staticFrame : frame;
            return new RectInt(f * FlameStride, FlameY, FlameW, FlameH);
        }

        void Quad(float x, float yTop, float w, float h, float z, RectInt r, Color32 col)
        {
            int b = quads * 4;
            float u0 = r.x / (float)Atlas, u1 = (r.x + r.width) / (float)Atlas;
            float vTop = 1f - r.y / (float)Atlas, vBot = 1f - (r.y + r.height) / (float)Atlas;
            verts[b] = new Vector3(x, yTop, z); verts[b + 1] = new Vector3(x + w, yTop, z);
            verts[b + 2] = new Vector3(x + w, yTop - h, z); verts[b + 3] = new Vector3(x, yTop - h, z);
            uvs[b] = new Vector2(u0, vTop); uvs[b + 1] = new Vector2(u1, vTop); uvs[b + 2] = new Vector2(u1, vBot); uvs[b + 3] = new Vector2(u0, vBot);
            cols[b] = col; cols[b + 1] = col; cols[b + 2] = col; cols[b + 3] = col;
            if (x < minX) minX = x; if (x + w > maxX) maxX = x + w;
            if (yTop - h < minY) minY = yTop - h; if (yTop > maxY) maxY = yTop;
            if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
            quads++;
        }

        void OnDestroy()
        {
            try
            {
                if (mesh != null) Destroy(mesh);
                if (material != null) Destroy(material);
                if (atlas != null) Destroy(atlas);
            }
            catch (Exception) { }
            if (ReferenceEquals(instance, this)) { instance = null; Attached = false; }
        }

        // ------------------------------------------------------------------ original procedural art (made once)
        static Color32[] BuildSteps()
        {
            // index 1 (almost dead) red -> 4 amber -> 7 (scratched) jade green
            Color red = new Color32(214, 64, 52, 255), amber = new Color32(226, 186, 72, 255), green = new Color32(104, 200, 110, 255);
            Color32[] s = new Color32[QebMapOverlay.BarSteps + 1];
            for (int i = 1; i <= QebMapOverlay.BarSteps; i++)
            {
                float t = (i - 1) / (float)(QebMapOverlay.BarSteps - 1);
                Color c = t < 0.5f ? Color.Lerp(red, amber, t * 2f) : Color.Lerp(amber, green, (t - 0.5f) * 2f);
                c.a = 1f;
                s[i] = c;
            }
            s[0] = s[1];
            return s;
        }

        static Color32[] px;
        static void Put(int x, int y, Color32 c)   // top-down texel coordinates
        {
            if (x < 0 || y < 0 || x >= Atlas || y >= Atlas) return;
            px[(Atlas - 1 - y) * Atlas + x] = c;
        }

        static Color32 Palette(char code, Color32 fallback)
        {
            Color c;
            return ColorUtility.ColorMap != null && ColorUtility.ColorMap.TryGetValue(code, out c) ? (Color32)c : fallback;
        }

        static Texture2D BuildAtlas()
        {
            px = new Color32[Atlas * Atlas];
            Color32 ink = new Color32(18, 16, 24, 150);
            // solid white block (bars)
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) Put(x, y, new Color32(255, 255, 255, 255));
            // ring: an ellipse band seen from above, front half a little stronger than the back half
            for (int v = 0; v < RingR.height; v++)
                for (int u = 0; u < RingR.width; u++)
                {
                    float dx = (u + 0.5f - RingR.width * 0.5f) / (RingR.width * 0.5f - 0.5f);
                    float dy = (v + 0.5f - RingR.height * 0.5f) / (RingR.height * 0.5f - 0.5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte front = (byte)(dy > 0f ? 255 : 170);
                    if (d <= 1f && d >= 0.70f) Put(RingR.x + u, RingR.y + v, new Color32(255, 255, 255, front));
                    else if (d < 0.70f && d >= 0.50f) Put(RingR.x + u, RingR.y + v, new Color32(255, 255, 255, 40));
                    else if (d > 1f && d <= 1.18f) Put(RingR.x + u, RingR.y + v, ink);
                }
            // speech bubble: rounded box, tail at the bottom left, three ink dots; ink outline
            bool[,] body = new bool[BubbleR.width, BubbleR.height];
            for (int v = 0; v < BubbleR.height; v++)
                for (int u = 0; u < BubbleR.width; u++)
                {
                    bool box = u >= 1 && u <= 12 && v >= 1 && v <= 8 && !((u == 1 || u == 12) && (v == 1 || v == 8));
                    bool tail = (v == 9 && u >= 2 && u <= 5) || (v == 10 && u >= 2 && u <= 3);
                    body[u, v] = box || tail;
                }
            Color32 dark = new Color32(26, 20, 16, 255);
            for (int v = 0; v < BubbleR.height; v++)
                for (int u = 0; u < BubbleR.width; u++)
                {
                    if (body[u, v])
                    {
                        bool dot = v >= 4 && v <= 5 && (u == 3 || u == 4 || u == 6 || u == 7 || u == 9 || u == 10);
                        Put(BubbleR.x + u, BubbleR.y + v, dot ? dark : new Color32(255, 255, 255, 255));
                    }
                    else
                    {
                        bool edge = (u > 0 && body[u - 1, v]) || (u < BubbleR.width - 1 && body[u + 1, v])
                            || (v > 0 && body[u, v - 1]) || (v < BubbleR.height - 1 && body[u, v + 1]);
                        if (edge) Put(BubbleR.x + u, BubbleR.y + v, dark);
                    }
                }
            // flames: four poses of a small teardrop flame in the mod's fire colours (R body, W/O heart, r rim)
            Color32 rim = Palette('r', new Color32(166, 74, 46, 255)), red = Palette('R', new Color32(215, 66, 0, 255));
            Color32 orange = Palette('O', new Color32(233, 159, 16, 255)), gold = Palette('W', new Color32(207, 192, 65, 255));
            float[] sway = { -1.6f, -0.4f, 1.4f, 0.4f }, tip = { 2.0f, 1.0f, 2.5f, 1.5f }, radius = { 4.6f, 4.4f, 4.8f, 4.5f };
            for (int f = 0; f < FlameFrames; f++)
            {
                float cy = 12f, baseY = 17f;
                for (int v = 0; v < FlameH; v++)
                    for (int u = 0; u < FlameW; u++)
                    {
                        float fy = v + 0.5f, fx = u + 0.5f;
                        if (fy < tip[f] || fy > baseY) continue;
                        float cx, hw;
                        if (fy >= cy)
                        {
                            float q = (fy - cy) / (baseY - cy);
                            cx = 6f; hw = radius[f] * Mathf.Sqrt(Mathf.Max(0f, 1f - q * q));
                        }
                        else
                        {
                            float t = (fy - tip[f]) / (cy - tip[f]);
                            cx = 6f + sway[f] * (1f - t) * (1f - t);
                            hw = radius[f] * Mathf.Pow(t, 0.85f);
                        }
                        if (hw <= 0.05f) continue;
                        float n = Mathf.Abs(fx - cx) / hw;
                        if (n > 1f) continue;
                        float t2 = (fy - tip[f]) / (baseY - tip[f]);
                        Color32 c = n > 0.78f ? rim : (n > 0.50f || t2 < 0.35f) ? red : (n > 0.25f || t2 < 0.60f) ? orange : gold;
                        c.a = n > 0.78f ? (byte)215 : (byte)245;
                        Put(f * FlameStride + u, FlameY + v, c);
                    }
            }
            Texture2D tex = new Texture2D(Atlas, Atlas, TextureFormat.RGBA32, false);
            tex.name = "QEB map overlay atlas";
            tex.filterMode = UnityEngine.FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply(false, true);
            px = null;
            return tex;
        }
    }
}
