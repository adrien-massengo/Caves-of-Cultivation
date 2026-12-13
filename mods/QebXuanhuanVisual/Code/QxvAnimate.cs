// QEB Xuanhuan Visual Overhaul - animated map tiles (v0.5.6, option OptionQebAnimatedTiles, default No).
//
// What it does: plants sway, flames flicker, crystals glint, water sloshes, supernatural lights twinkle and simple
// machines turn, by swapping a few map cells per beat to one of 1-3 extra frames derived from the companion's own
// mask art (scripts/v056/art/anim_frames.py -> Textures/QebAnim/<path>_aN.png, HD twins under QebHD/QebAnim/).
// Frames are masks like the base tiles, so each object's own colours still apply. No gameplay state is touched.
//
// Hooks and symbols (VERIFIED_LOCAL, game 2.0.211.58 decompiles in <private build cache>):
//  * XRL.Core.XRLCore.RegisterAfterRenderCallback(Action<XRLCore, ScreenBuffer>) - static, appends to a list that
//    RenderBaseToBuffer / RenderMapToBuffer call on the game thread right after Zone.Render(buffer) and before
//    _Console.DrawBuffer; there is no unregister API (stale-assembly guard below).
//  * ConsoleLib.Console.ScreenBuffer.Buffer (ConsoleChar[,]); ConsoleChar._Tile / _Char public fields. The Tile
//    property setter also clears Char, imposterExtra and soundExtra, so the field is written directly: only the
//    texture path changes. Zone.Render re-sets every cell from the RenderEvent on the next render, so nothing has
//    to be restored.
//  * XRL.World.Zone.GetExplored / GetVisibility / GetLight(x, y), Width, Height; LightLevel > 1 means lit (the rule
//    Cell.Render uses). Remembered (explored, not visible or dark) cells are never animated.
//  * GameManager.Update reassigns a cell's texture when CurrentTile[x,y] != tile, through SpriteManager.GetTextureInfo;
//    QxvHiRes then maps the frame path P to "QebHD/" + P when the HD layer is active.
//  * Reduced motion: XRL.UI.Options.DisableTextAnimationEffects, Options.DisableAllIdleTileAnimations (static bool
//    option flags) or OptionQebReducedMotion = Yes -> no swaps.
//    Idle rendering (ConsoleLib.Console.Keyboard.IdleWait, called from the XRLCore player-turn loop after
//    RenderBase): with DisableAllIdleTileAnimations off it waits KeyEvent.WaitOne(Options.ThrottleAnimationRate) =
//    20 ms (100 ms with ThrottleAnimation) and loops, so the map re-renders continuously while the player waits;
//    with it on it blocks on KeyEvent.WaitOne() until input, so nothing would animate anyway.
//  * Bright Qud: steps aside when the mod "BrightQud" is active and its OptionBrightQudTileAnimation is Yes.
//  * Off (or presentation toggle OptionQebXuanhuanTiles = No): the callback returns after one cached option check.
//  * v0.6.1 (Workstream B): the v0.6.0 creature flag is generalised to a folder (QxvHiRes.FolderOf): keys under
//    "Creatures/" are not animated while OptionQebXuanhuanCreatureArt is No and keys under "Items/" are not animated
//    while OptionQebXuanhuanItemArt is No (QxvHiRes.ReadBaseArtMask), so a switched-off folder never shows companion
//    animation frames over the base game's art.
using System;
using System.Collections.Generic;
using System.IO;
using ConsoleLib.Console;
using Kobold;
using XRL;
using XRL.Core;
using XRL.World;

namespace QebXuanhuanVisual
{
    [HasModSensitiveStaticCache]
    public static class QxvAnimate
    {
        public const string OptionAnimated = "OptionQebAnimatedTiles";
        public const string OptionReduced = "OptionQebReducedMotion";
        public const string OptionBrightQudAnim = "OptionBrightQudTileAnimation";
        const string OwnerKey = "QXV.Animate.Owner";
        const int W = 80, H = 25;

        // Diagnostics (read by tests; never saved).
        public static int AnimatedKeys, SwapsLastFrame, Faults;
        public static bool Running, Failed;
        public static string Note = "";

        sealed class Anim
        {
            public string[] Frames;     // index 1..n: texture path of frame n; [0] unused (base tile)
            public uint Period;
            public byte[] Seq;
            public int Folder;          // v0.6.1: QxvHiRes.FolderOf(key) (not animated while that folder's artwork option is off)
        }

        static readonly object Token = new object();
        static bool registered;
        static Dictionary<string, Anim> byKey;                       // normalised base key -> animation
        static Dictionary<string, Anim> byTile;                      // tile string as rendered -> animation or null
        static readonly string[,] lastTile = new string[W, H];       // per-cell memo (reference compare)
        static readonly Anim[,] lastAnim = new Anim[W, H];
        static int nextRead;
        static bool optOn, bqStep, bqKnown, bqActive;
        static int offMask;

        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                byKey = null; byTile = null; Failed = false; AnimatedKeys = 0; SwapsLastFrame = 0; Note = "";
                Array.Clear(lastTile, 0, lastTile.Length); Array.Clear(lastAnim, 0, lastAnim.Length);
                nextRead = 0; bqKnown = false;
                // Only this assembly's callback acts: an older copy left registered by a mod reload sees another owner.
                AppDomain.CurrentDomain.SetData(OwnerKey, Token);
                if (!registered)
                {
                    registered = true;
                    XRLCore.RegisterAfterRenderCallback(AfterRender);
                }
            }
            catch (Exception x)
            {
                Failed = true;
                MetricsManager.LogInfo("QXV anim: init failed, animation off: " + x.Message);
            }
        }

        static void ReadOptions()
        {
            try
            {
                if (!bqKnown) { bqActive = QxvMods.IsActive(QxvMods.BrightQudId); bqKnown = true; }
                optOn = IsYes(XRL.UI.Options.GetOption(OptionAnimated, "No"))
                        && !IsNo(XRL.UI.Options.GetOption(QxvHiRes.OptionPresentation, "Yes"))
                        && !IsYes(XRL.UI.Options.GetOption(OptionReduced, "No"));
                bqStep = bqActive && IsYes(XRL.UI.Options.GetOption(OptionBrightQudAnim, "No"));
                offMask = QxvHiRes.ReadBaseArtMask();
            }
            catch (Exception) { optOn = false; }
        }

        static bool IsYes(string v) { return string.Equals(v, "Yes", StringComparison.OrdinalIgnoreCase); }
        static bool IsNo(string v) { return string.Equals(v, "No", StringComparison.OrdinalIgnoreCase); }

        // Game thread, after Zone.Render and before the buffer is drawn.
        static void AfterRender(XRLCore core, ScreenBuffer buf)
        {
            if (Failed || !ReferenceEquals(AppDomain.CurrentDomain.GetData(OwnerKey), Token)) return;
            try
            {
                int now = Environment.TickCount;
                if (unchecked(now - nextRead) >= 0) { ReadOptions(); nextRead = unchecked(now + 250); }
                bool reduced = XRL.UI.Options.DisableTextAnimationEffects || XRL.UI.Options.DisableAllIdleTileAnimations;
                // v0.6.5: the world map is drawn with its own static artwork while that is on; the v0.6.0 animation frames are old art
                if (!optOn || bqStep || reduced || QxvHiRes.WorldArtOn) { Running = false; SwapsLastFrame = 0; return; }
                Zone z = core?.Game?.ZoneManager?.ActiveZone;
                ConsoleChar[,] b = buf?.Buffer;
                if (z == null || b == null) return;
                if (byKey == null || byTile == null) Load();
                Dictionary<string, Anim> keys = byKey, tiles = byTile;     // locals: Init may reset the statics
                if (keys == null || tiles == null || keys.Count == 0) { Running = false; return; }
                Running = true;
                int w = Math.Min(Math.Min(W, z.Width), b.GetLength(0)), h = Math.Min(Math.Min(H, z.Height), b.GetLength(1));
                uint t = unchecked((uint)now);
                int swaps = 0;
                for (int x = 0; x < w; x++)
                {
                    for (int y = 0; y < h; y++)
                    {
                        ConsoleChar ch = b[x, y];
                        if (ch == null || ch._Char != '\0') continue;
                        string tile = ch._Tile;
                        if (tile == null) continue;
                        Anim a;
                        if (ReferenceEquals(tile, lastTile[x, y])) a = lastAnim[x, y];
                        else { a = Lookup(tile, keys, tiles); lastTile[x, y] = tile; lastAnim[x, y] = a; }
                        if (a == null || (a.Folder & offMask) != 0) continue;   // base creature/item art is not animated
                        if (!z.GetExplored(x, y) || !z.GetVisibility(x, y) || (int)z.GetLight(x, y) <= 1) continue;
                        // per-cell phase so neighbouring cells do not move in lockstep
                        uint phase = (uint)((x * 73 + y * 151) % 97) * a.Period * (uint)a.Seq.Length / 97u;
                        int f = a.Seq[(int)(unchecked(t + phase) / a.Period % (uint)a.Seq.Length)];
                        if (f == 0) continue;
                        ch._Tile = a.Frames[f];
                        swaps++;
                    }
                }
                SwapsLastFrame = swaps;
            }
            catch (Exception x)
            {
                Failed = true; Faults++; Running = false;
                MetricsManager.LogInfo("QXV anim: disabled for this session after an error: " + x);
            }
        }

        static Anim Lookup(string tile, Dictionary<string, Anim> keys, Dictionary<string, Anim> tiles)
        {
            Anim a;
            if (tiles.TryGetValue(tile, out a)) return a;
            keys.TryGetValue(QxvHiRes.NormKey(tile), out a);      // one small allocation per distinct tile string
            if (tiles.Count >= 4096) tiles.Clear();
            tiles[tile] = a;
            return a;
        }

        // Reads Textures/QebAnim/anim_index.txt of this companion (written by scripts/v056/art/anim_frames.py) and keeps
        // the keys whose frame textures the sprite index actually holds.
        static void Load()
        {
            Dictionary<string, Anim> map = new Dictionary<string, Anim>(256, StringComparer.Ordinal);
            string file = null;
            ModInfo me = QxvMods.Companion();
            if (me != null)
            {
                foreach (ModFile f in me.Files)
                {
                    if (f == null || f.Name != "anim_index.txt" || f.RelativeName == null) continue;
                    string r = f.RelativeName.Replace('\\', '/');
                    if (r.EndsWith("textures/qebanim/anim_index.txt", StringComparison.Ordinal)) { file = f.OriginalName; break; }
                }
            }
            int dropped = 0;
            if (file != null && File.Exists(file))
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] c = line.Split('\t');
                    int period, n;
                    if (c.Length < 4 || !int.TryParse(c[1], out period) || !int.TryParse(c[3], out n) || period < 100 || n < 1 || n > 3) { dropped++; continue; }
                    string key = c[0];
                    Anim a = new Anim { Frames = new string[n + 1], Period = (uint)period, Seq = new byte[c[2].Length], Folder = QxvHiRes.FolderOf(QxvHiRes.NormKey(key)) };
                    bool ok = a.Seq.Length >= 2;
                    for (int i = 0; ok && i < a.Seq.Length; i++)
                    {
                        int d = c[2][i] - '0';
                        if (d < 0 || d > n) ok = false; else a.Seq[i] = (byte)d;
                    }
                    for (int i = 1; ok && i <= n; i++)
                    {
                        a.Frames[i] = "QebAnim/" + key + "/a" + i;
                        if (!SpriteManager.HasTextureInfo(a.Frames[i])) ok = false;
                    }
                    if (ok) map[key] = a; else dropped++;
                }
            }
            byTile = new Dictionary<string, Anim>(512, StringComparer.Ordinal);
            byKey = map;
            AnimatedKeys = map.Count;
            Note = file == null ? "anim_index.txt not found" : (map.Count + " keys, " + dropped + " dropped");
            MetricsManager.LogInfo("QXV anim: animated tiles on, " + Note + ".");
        }
    }
}
