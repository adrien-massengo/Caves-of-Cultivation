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
//
// v0.5.6 - Xuanhuan tile presentation toggle (option OptionQebXuanhuanTiles, default Yes; the option is declared by
// the gameplay mod's Options.xml and read here by ID only). All symbols VERIFIED_LOCAL, game 2.0.211.58 decompile
// (<private build cache> and .../xuanhuan/dec):
//  * Kobold.SpriteManager.Load: Resources.Load<KoboldDatabaseScriptable>("KoboldDatabase").koboldTextureInfos is the
//    list of the base game's texture paths; each base key is then loaded on demand with
//    Resources.Load<exTextureInfo>("TextureInfo/" + path) (SpriteManager.LoadTextureInfo). Mod PNGs replace the
//    InfoMap entry of the same key (ModManager.ActiveMods in order, ModFile.Type == ModFileType.Sprite,
//    ModFile.RelativeName below a "textures" folder), so the base exTextureInfo of a shadowed key is never loaded by
//    the game. KoboldDatabaseScriptable (global namespace) has one field: string[] koboldTextureInfos.
//  * GameManager.Update draws a tile cell only when CurrentTile[x,y] changes (then textureInfo =
//    SpriteManager.GetTextureInfo(tile) and the shader is switched through CurrentShadermode[x,y] and
//    SpriteManager.GetShaderMode(textureInfo.ShaderMode)); glyph cells use CharInfos[c] and are reassigned on every
//    buffer update. LateUpdate runs after that, on the Unity main thread.
//  * When the option is No: every map cell whose key is last provided by this companion (and exists in the base
//    list) is given the base game's own exTextureInfo for that key, cached per key, with the sprite's shader kept in
//    step with the info's ShaderMode (CurrentShadermode updated too, so the game's own bookkeeping stays coherent).
//    The HD layer and composed walls are off in that mode. Keys of other mods (gameplay forms etc.) are left alone.
//    Only the map is affected: interface icons and other SpriteManager consumers keep the 16x24 companion file.
//  * When Yes everything behaves as in v0.5.0. Switching applies on the next LateUpdate block (<= 32 frames).
//
// v0.6.0 (Workstream A, sprite sharpness): bilinear filtering is used only while the twin is shown SMALLER than its own
// size (cell < 48 px; 1920x1080 "Cover" = 33.3 px measured), where it averages instead of dropping rows. From 1x upward
// (zoomed-in map, large windows) twins and composed HD walls are point-sampled so pixel art stays crisp;
// OptionQxvHiResSmooth=No keeps point sampling everywhere. Re-evaluated with the cell size every 32 frames
// (ApplyFilterToAll on a change). HdBilinear publishes the rule for the equipment overlay's HD atlas (QxvGear).
//
// v0.6.0 - creature artwork switch (option OptionQebXuanhuanCreatureArt, default Yes, declared by the gameplay mod's
// Options.xml with Requires OptionQebXuanhuanTiles==Yes; read here by ID only). When it is No (and the tile presentation
// is Yes), every map cell whose tile key lies under "Creatures/" and is last provided by this companion is drawn with the
// base game's own texture for that key (same mechanism as the presentation toggle above: BaseArt), and gets no HD twin.
// Terrain, plants, items, walls and liquids keep the companion's art; keys of other mods (the gameplay mod's Monster
// forms "QEB/...", which also serve the living-world NPCs) are never touched. Creature keys without a base asset keep the
// companion art. "Creatures/" is the base game's own folder for creature and NPC tiles (812 creature blueprints use it;
// static census in evidence/v060/render/NOTES.md, A2); the interface side is QxvUiTiles.
//
// v0.6.1 (Workstream B) - item artwork switch (option OptionQebXuanhuanItemArt, default Yes, declared by the gameplay
// mod's Options.xml with Requires OptionQebXuanhuanTiles==Yes; read here by ID only, as a string). The creature switch
// is generalised to a folder mask (ReadBaseArtMask: FolderCreatures for "Creatures/", FolderItems for "Items/"): with
// the item option No, every map cell whose key lies under "Items/" and is last provided by this companion shows the
// base game's own texture for that key (BaseArt, no HD twin), exactly like the creature switch; QxvUiTiles does the
// same for interface tiles and QxvAnimate does not animate those keys. Applies within one option read (<= 32 frames);
// Yes restores the companion art and its HD twin. Keys without a base asset keep the companion art.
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
        public const string OptionPresentation = "OptionQebXuanhuanTiles";
        public const string OptionCreatureArt = "OptionQebXuanhuanCreatureArt";
        public const string CreatureFolder = "creatures/";        // normalised key prefix of creature and NPC tiles
        public const string OptionItemArt = "OptionQebXuanhuanItemArt";
        public const string ItemFolder = "items/";                // normalised key prefix of item tiles (v0.6.1)
        public const string OptionWorldMapArt = "OptionQebXuanhuanWorldMapArt";   // v0.6.5, declared by the gameplay mod
        public const string WorldDir = "Terrain/WorldMap/";       // v0.6.5: world-map art lives under its own keys (never shadows a base key)
        public const int FolderCreatures = 1, FolderItems = 2;     // base-art folder mask bits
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
        // Presentation toggle diagnostics: PresentationOn mirrors OptionQebXuanhuanTiles; VanillaOn is the applied state;
        // VanillaSwaps counts cells given base art; VanillaKeys / VanillaMissing count keys resolved to base art / keys of
        // this companion without a base asset; OwnKeys = keys last provided by this companion.
        public static bool PresentationOn = true, VanillaOn;
        public static int VanillaSwaps, VanillaKeys, VanillaMissing, OwnKeys;
        public static string VanillaNote = "";
        // Creature artwork switch: CreatureArtOff = applied state (presentation on, creature art off); CreatureBase =
        // creature textures resolved to base art. HdBilinear = HD textures are sampled bilinearly (minified + smooth).
        public static bool CreatureArtOff, HdBilinear = true;
        public static int CreatureBase;
        // Item artwork switch (v0.6.1): ItemArtOff = applied state (presentation on, item art off); ItemBase = item
        // textures resolved to base art.
        public static bool ItemArtOff;
        public static int ItemBase;
        // World-map artwork (v0.6.5): WorldArtOn = the active zone is the world map, the tile presentation and the world-map
        // option are Yes (cells whose key has a Terrain/WorldMap twin show it); WorldArtOff = the world map with the option No
        // (companion keys show the base game's own art, only on the world map). WorldSwaps counts cells given world art.
        public static bool WorldArtOn, WorldArtOff, WorldZone;
        public static int WorldSwaps, WorldBase, WorldKeys;

        // Effective creature-art setting shared with QxvUiTiles: the companion's creature art is shown only while both the
        // tile presentation and the creature artwork options are Yes.
        public static bool ReadCreatureArtOn()
        {
            return (ReadBaseArtMask() & FolderCreatures) == 0;
        }

        // v0.6.1: folders whose companion keys show the base game's own art: the folder's artwork option is No, or the
        // tile presentation is No (then both folders, so the interface tiles of QxvUiTiles match the map, which shows
        // only base art through VanillaOn, as in v0.6.0; integration review fix). QxvHiRes itself reads the options
        // separately; QxvAnimate is already off while the presentation is No.
        public static int ReadBaseArtMask()
        {
            try
            {
                if (string.Equals(XRL.UI.Options.GetOption(OptionPresentation, "Yes"), "No", StringComparison.OrdinalIgnoreCase)) return FolderCreatures | FolderItems;
                int m = 0;
                if (string.Equals(XRL.UI.Options.GetOption(OptionCreatureArt, "Yes"), "No", StringComparison.OrdinalIgnoreCase)) m |= FolderCreatures;
                if (string.Equals(XRL.UI.Options.GetOption(OptionItemArt, "Yes"), "No", StringComparison.OrdinalIgnoreCase)) m |= FolderItems;
                return m;
            }
            catch (Exception) { return 0; }
        }

        // Base-art folder of a normalised key (0: not switchable).
        public static int FolderOf(string normKey)
        {
            if (normKey == null) return 0;
            if (normKey.StartsWith(CreatureFolder, StringComparison.Ordinal)) return FolderCreatures;
            if (normKey.StartsWith(ItemFolder, StringComparison.Ordinal)) return FolderItems;
            return 0;
        }

        // Which source each displayed key resolved to: 'v' base game art, 'c' companion (no base asset or toggle on),
        // 'h' companion HD twin, 'w' composed wall, 'o' another mod / not a companion key. Read via SourceOf.
        static readonly Dictionary<string, char> sourceOf = new Dictionary<string, char>(1024, StringComparer.Ordinal);

        public static string SourceOf(string tileOrKey)
        {
            if (tileOrKey == null) return "unseen";
            string k = NormKey(tileOrKey);
            char c;
            lock (sourceOf) { if (!sourceOf.TryGetValue(k, out c)) return "unseen"; }
            switch (c)
            {
                case 'v': return "vanilla";
                case 'c': return "companion";
                case 'h': return "companion-hd";
                case 'w': return "composed-wall";
                default: return "other";
            }
        }

        public static int SourceCount { get { lock (sourceOf) return sourceOf.Count; } }

        static void NoteSource(string key, char c)
        {
            if (key == null) return;
            lock (sourceOf) { if (sourceOf.Count > 8192) sourceOf.Clear(); sourceOf[key] = c; }
        }

        // SpriteManager.GetKey re-implemented (VERIFIED_LOCAL Kobold.SpriteManager.GetKey): ASCII lower case, '\\' and
        // '_' become '/', cut at the first '.', "assets/content/textures/" prefix removed. Own buffer: the game's
        // KeyBuffer is shared and not safe to use from another thread.
        public static string NormKey(string path)
        {
            if (path == null) return null;
            char[] buf = new char[path.Length];
            int n = 0;
            for (int i = 0; i < path.Length; i++)
            {
                char c = path[i];
                if (c == '.') break;
                if (c == '\\' || c == '_') c = '/';
                else if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                buf[n++] = c;
            }
            string k = new string(buf, 0, n);
            const string P = "assets/content/textures/";
            return k.StartsWith(P, StringComparison.Ordinal) ? k.Substring(P.Length) : k;
        }

        readonly exTextureInfo[,] seen = new exTextureInfo[W, H];   // texture last left on the sprite (ours or native)
        readonly exTextureInfo[,] ldOf = new exTextureInfo[W, H];   // native texture of a cell currently showing HD
        readonly bool[,] hdOn = new bool[W, H];
        readonly Dictionary<exTextureInfo, exTextureInfo> pair = new Dictionary<exTextureInfo, exTextureInfo>(512);
        Dictionary<exTextureInfo, int> charIndex;
        int frame;
        bool optEnabled = true, optSmooth = true, optWalls = true, optPresentation = true, optCreature = true, optItem = true, optWorld = true, optRead;
        bool minify = true;                                        // twin drawn below its own size: bilinear allowed

        // Presentation toggle state (built lazily, only once the option is No).
        Dictionary<string, string> basePath;                       // base key -> resource path (KoboldDatabase)
        HashSet<string> ownKeys;                                   // keys whose last provider is this companion
        readonly Dictionary<string, exTextureInfo> baseInfo = new Dictionary<string, exTextureInfo>(256, StringComparer.Ordinal);
        readonly HashSet<exTextureInfo> baseInfos = new HashSet<exTextureInfo>();
        static bool bqLogged;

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
                if (!bqLogged && QxvMods.IsActive(QxvMods.BrightQudId))
                {
                    bqLogged = true;
                    MetricsManager.LogInfo("QXV tiles: Bright Qud is active; it may redraw map cells over the Xuanhuan companion's art (its own sprite sets decide).");
                }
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
            basePath = null; ownKeys = null; baseInfo.Clear(); baseInfos.Clear();
            VanillaKeys = 0; VanillaMissing = 0; OwnKeys = 0;
            lock (sourceOf) sourceOf.Clear();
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
                optPresentation = !string.Equals(XRL.UI.Options.GetOption(OptionPresentation, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
                optCreature = !string.Equals(XRL.UI.Options.GetOption(OptionCreatureArt, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
                optItem = !string.Equals(XRL.UI.Options.GetOption(OptionItemArt, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
                optWorld = !string.Equals(XRL.UI.Options.GetOption(OptionWorldMapArt, "Yes"), "No", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { optEnabled = true; optSmooth = true; optWalls = true; optPresentation = true; optCreature = true; optItem = true; optWorld = true; }
            PresentationOn = optPresentation;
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
                    bool before = optSmooth, beforeMin = minify;
                    ReadOptions();
                    CellPixels = MeasureCellPixels();
                    minify = CellPixels < 2f * CellH - 0.5f;
                    HdBilinear = optSmooth && minify;
                    if (before != optSmooth || beforeMin != minify) ApplyFilterToAll();
                    float scale = CellPixels / CellH;
                    // Presentation off: base-game art on the map, no HD layer, no composed walls.
                    bool van = !optPresentation;
                    bool want = optEnabled && !van && (Active ? scale >= ScaleOff : scale >= ScaleOn);
                    bool walls = optWalls && !van;
                    bool crOff = !van && !optCreature;
                    bool itOff = !van && !optItem;
                    if (want != Active || walls != WallsOn || van != VanillaOn || crOff != CreatureArtOff || itOff != ItemArtOff)
                    {
                        // The replacement of a cell depends on all switches: start again from the native state.
                        RestoreAll();
                        Active = want; WallsOn = walls; VanillaOn = van; CreatureArtOff = crOff; CreatureBase = 0;
                        ItemArtOff = itOff; ItemBase = 0;
                        pair.Clear(); PairCount = 0; HdPairs = 0; WallPairs = 0;
                        Array.Clear(seen, 0, seen.Length);
                        lock (sourceOf) sourceOf.Clear();
                    }
                }
                // World-map artwork: depends on the option AND on whether the active zone is the world map, which can change
                // between two option reads (entering or leaving the map), so it is evaluated every frame (one cached bool).
                bool wz = false;
                try { XRL.World.Zone az = The.ActiveZone; wz = az != null && az.IsWorldMap(); } catch (Exception) { }
                WorldZone = wz;
                bool wOn = wz && !VanillaOn && optWorld, wOff = wz && !VanillaOn && !optWorld;
                if (wOn != WorldArtOn || wOff != WorldArtOff)
                {
                    RestoreAll();
                    WorldArtOn = wOn; WorldArtOff = wOff; WorldBase = 0;
                    pair.Clear(); PairCount = 0; HdPairs = 0; WallPairs = 0;
                    Array.Clear(seen, 0, seen.Length);
                    lock (sourceOf) sourceOf.Clear();
                }
                if (!Active && !WallsOn && !VanillaOn && !CreatureArtOff && !ItemArtOff && !WorldArtOn && !WorldArtOff) return;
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
                            Assign(gm, s, x, y, hd);
                            if (baseInfos.Contains(hd)) { s.customSize = false; VanillaSwaps++; }   // native size, as the game would draw it
                            else { s.width = CellW; s.height = CellH; s.customSize = true; if (WorldArtOn) WorldSwaps++; }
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
            if (VanillaOn)
            {
                string key = tile != null ? NormKey(tile) : null;
                if (key == null)
                {
                    int g = CharOf(gm, info);
                    if (g >= 0) key = "text/" + g;
                }
                hd = key != null ? BaseArt(key) : null;
                pair[info] = hd; PairCount++;
                return hd;
            }
            if ((WorldArtOn || WorldArtOff) && tile != null)
            {
                string wk = NormKey(tile);
                if (WorldArtOn)
                {
                    // the twin of this key under Terrain/WorldMap (HD twin when the HD layer is active): keys without one stay as they are
                    string rest = wk.StartsWith("terrain/", StringComparison.Ordinal) ? wk.Substring(8) : wk;
                    string wpath = WorldDir + rest + ".png";
                    exTextureInfo wt;
                    if (SpriteManager.HasTextureInfo(wpath))
                    {
                        exTextureInfo h2;
                        if (Active && SpriteManager.HasTextureInfo(Prefix + wpath) && SpriteManager.TryGetTextureInfo(Prefix + wpath, out h2)
                            && h2 != null && h2.texture != null && h2.width * 3 == h2.height * 2) { ApplyFilter(h2); hd = h2; HdPairs++; }
                        else if (SpriteManager.TryGetTextureInfo(wpath, out wt) && wt != null && wt.texture != null && !ReferenceEquals(wt, info)
                                 && wt.width * 3 == wt.height * 2) { ApplyFilter(wt); hd = wt; }
                        if (!ReferenceEquals(hd, null))
                        {
                            NoteSource(wk, 'h'); WorldKeys++;
                            pair[info] = hd; PairCount++;
                            return hd;
                        }
                    }
                }
                else
                {
                    // world-map artwork off: the base game's own texture for companion keys, on the world map only
                    hd = BaseArt(wk);
                    if (!ReferenceEquals(hd, null)) { NoteSource(wk, 'v'); pair[info] = hd; PairCount++; WorldBase++; return hd; }
                }
            }
            if ((CreatureArtOff || ItemArtOff) && tile != null)
            {
                // Creature / item artwork off: the base game's own texture (no HD twin) for companion keys of that folder.
                string ck = NormKey(tile);
                int fo = FolderOf(ck);
                if ((fo == FolderCreatures && CreatureArtOff) || (fo == FolderItems && ItemArtOff))
                {
                    hd = BaseArt(ck);
                    if (!ReferenceEquals(hd, null))
                    {
                        NoteSource(ck, 'v');          // also on a BaseArt cache hit (census after repeated switches)
                        pair[info] = hd; PairCount++;
                        if (fo == FolderCreatures) CreatureBase++; else ItemBase++;
                        return hd;
                    }
                }
            }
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
            char src = ReferenceEquals(hd, null) ? '\0' : 'h';
            if (ReferenceEquals(hd, null) && WallsOn && tile != null)
            {
                hd = ComposeWall(tile);
                if (!ReferenceEquals(hd, null)) { WallPairs++; src = 'w'; }
            }
            if (tile != null) NoteSource(NormKey(tile), src != '\0' ? src : 'c');
            pair[info] = hd; PairCount++;
            return hd;
        }

        // ---- presentation off: the base game's own texture for a key this companion shadows -----------------------
        exTextureInfo BaseArt(string key)
        {
            exTextureInfo t;
            if (baseInfo.TryGetValue(key, out t)) return t;
            t = null;
            char src = 'o';
            if (ownKeys == null) BuildOwnKeys();
            if (basePath == null) BuildBasePaths();
            string res;
            if (ownKeys.Contains(key))
            {
                src = 'c';
                if (basePath.TryGetValue(key, out res))
                {
                    exTextureInfo b = Resources.Load<exTextureInfo>("TextureInfo/" + res);
                    if (b != null && b.texture != null && (b.ShaderMode == 0 || b.ShaderMode == 1))
                    {
                        t = b; baseInfos.Add(b); VanillaKeys++; src = 'v';
                    }
                    else VanillaMissing++;
                }
                else VanillaMissing++;
            }
            baseInfo[key] = t;
            NoteSource(key, src);
            return t;
        }

        void BuildBasePaths()
        {
            string note;
            basePath = QxvMods.BasePaths(out note);
            VanillaNote = note;
        }

        void BuildOwnKeys()
        {
            ownKeys = QxvMods.CompanionKeys();
            OwnKeys = ownKeys.Count;
        }

        // Assigns a texture to a map sprite and keeps the sprite's shader and GameManager.CurrentShadermode in step
        // with the texture's ShaderMode (the same bookkeeping GameManager.Update does when it assigns a tile).
        static void Assign(GameManager gm, ex3DSprite2 s, int x, int y, exTextureInfo t)
        {
            s.textureInfo = t;
            int[,] modes = gm.CurrentShadermode;
            if (t == null || modes == null) return;
            int m = t.ShaderMode;
            if ((m == 0 || m == 1) && modes[x, y] != m)
            {
                s.shader = SpriteManager.GetShaderMode(m);
                modes[x, y] = m;
            }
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
            tex.filterMode = (useHd && optSmooth && minify) ? FilterMode.Bilinear : FilterMode.Point;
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
            tex.filterMode = optSmooth && minify ? FilterMode.Bilinear : FilterMode.Point;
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
                    if (ReferenceEquals(s.textureInfo, seen[x, y]) && !ReferenceEquals(ld, null)) Assign(gm, s, x, y, ld);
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

    // Mod identity helpers shared by the companion's components (no reference to any other mod's types).
    // VERIFIED_LOCAL: XRL.ModManager.ActiveMods (Rack<ModInfo>), ModInfo.ID / Active / Files (Rack<ModFile>),
    // ModFile.RelativeName (path relative to the mod folder, lower case) / Type (ModFileType.Sprite for .png).
    internal static class QxvMods
    {
        public const string CompanionId = "qeb.visual.xuanhuan";
        public const string BrightQudId = "BrightQud";

        public static bool IsActive(string id)
        {
            try
            {
                foreach (ModInfo m in ModManager.ActiveMods)
                    if (m != null && m.Active && string.Equals(m.ID, id, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception) { }
            return false;
        }

        // This companion: by manifest ID, or (renamed/repackaged copy) by carrying this component's source file.
        public static bool IsCompanion(ModInfo m)
        {
            if (m == null) return false;
            if (string.Equals(m.ID, CompanionId, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (ModFile f in m.Files)
                if (f != null && f.Name != null && f.Name == "qxvhires.cs") return true;
            return false;
        }

        public static ModInfo Companion()
        {
            try
            {
                foreach (ModInfo m in ModManager.ActiveMods)
                    if (IsCompanion(m)) return m;
            }
            catch (Exception) { }
            return null;
        }

        // Base key -> resource path from the base game's texture list (KoboldDatabase), the first entry winning as in the
        // game (KoboldMap.TryAdd). Empty when the list is missing (note says why).
        public static Dictionary<string, string> BasePaths(out string note)
        {
            Dictionary<string, string> basePath = new Dictionary<string, string>(16384, StringComparer.Ordinal);
            KoboldDatabaseScriptable db = Resources.Load<KoboldDatabaseScriptable>("KoboldDatabase");
            string[] list = db != null ? db.koboldTextureInfos : null;
            if (list == null) { note = "KoboldDatabase not found: base art unavailable, companion art kept"; return basePath; }
            for (int i = 0; i < list.Length; i++)
            {
                string p = list[i];
                if (string.IsNullOrEmpty(p)) continue;
                string k = QxvHiRes.NormKey(p);
                if (!basePath.ContainsKey(k)) basePath[k] = p;
            }
            note = "base list " + basePath.Count + " keys";
            return basePath;
        }

        // Keys whose last provider (ModManager.ActiveMods order, later mods win) is this companion.
        public static HashSet<string> CompanionKeys()
        {
            HashSet<string> ownKeys = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, bool> last = new Dictionary<string, bool>(16384, StringComparer.Ordinal);
            foreach (ModInfo m in ModManager.ActiveMods)
            {
                if (m == null) continue;
                bool own = IsCompanion(m);
                foreach (ModFile f in m.Files)
                {
                    if (f == null || f.Type != ModFileType.Sprite || f.RelativeName == null) continue;
                    string k = TextureKey(f.RelativeName);
                    if (k != null) last[k] = own;
                }
            }
            foreach (KeyValuePair<string, bool> kv in last) if (kv.Value) ownKeys.Add(kv.Key);
            return ownKeys;
        }

        // Texture key of a mod file, as SpriteManager.Load derives it: the part of the relative path after the last
        // "textures" folder, normalised with GetKey. Returns null for files outside a textures folder.
        public static string TextureKey(string rel)
        {
            int at = -1;
            for (int i = rel.Length - 9; i >= 0; i--)
            {
                if (string.CompareOrdinal(rel, i, "textures", 0, 8) != 0) continue;
                char after = rel[i + 8];
                if ((after == '\\' || after == '/') && (i == 0 || rel[i - 1] == '\\' || rel[i - 1] == '/')) { at = i; break; }
            }
            return at < 0 ? null : QxvHiRes.NormKey(rel.Substring(at + 9));
        }
    }
}
