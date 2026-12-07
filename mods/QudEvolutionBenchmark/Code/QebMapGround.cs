using System;
using ConsoleLib.Console;
using UnityEngine;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using GameObject = XRL.World.GameObject;
using ColorUtility = ConsoleLib.Console.ColorUtility;

// v0.5.6 map presentation, game-thread half: "Coloured ground" (OptionQebColouredGround) and "Clearer remembered
// areas" (OptionQebClearMemory), plus the per-frame driver of the creature-indicator / flame scan (QebMapOverlay).
// Presentation only: reads game state, writes only the already-rendered ScreenBuffer cells. No Harmony, no saved
// state, no events fired, no objects touched.
//
// Hooks and symbols (all VERIFIED_LOCAL, 2.0.211.58 decompiles in <private build cache>,map}/, 2026-12-07):
//  * XRLCore.RegisterAfterRenderCallback(Action<XRLCore, ScreenBuffer>) (XRLCore:652) appends to a private static list
//    that is never cleared and has no unregister; it is invoked on the game thread right after
//    ActiveZone.Render(buffer) in RenderBaseToBuffer (XRLCore:2477-2527) and RenderMapToBuffer (XRLCore:2426-2452).
//    One callback per assembly; a mod reload loads a new assembly whose Init takes the AppDomain-wide owner token,
//    so a callback left behind by the previous assembly sees a foreign token and returns at once.
//  * Zone.Render(ScreenBuffer, X1, Y1, X2, Y2) (Zone:5715-5740): for each cell (j,i) it calls
//    Map[j][i].Render(E, VisibilityMap[n], LightMap[n], ExploredMap[n], Keyboard.bAlt, ...) then Buf.Buffer[j,i].Set(E),
//    n = j + i * Width. The same public arrays (Zone:269-275) are read here, so "visible", "lit" and "explored" are
//    exactly what that frame was drawn with.
//  * Cell.Render (Cell:539-841): flag3 = (int)Lit > 1; remembered look `if (!Visible || !flag3) { ColorString = "&K";
//    DetailColor = "k" (tiles) }`; the drawn object is the highest RenderLayer (>=) among objects with Render, !Never,
//    Visible and (visible&&lit || RenderIfDark), with the "solid" occlusion rule (ConsiderSolidInRenderingContext /
//    ...For(player) when the player is adjacent) and XRLCore.RenderHiddenPlayer; the floor paint (PaintTile,
//    PaintTileColor / PaintColorString, PaintDetailColor) is drawn only when XRLCore.RenderFloorTextures, and its
//    colours are applied only when Visible. Drawn() below mirrors that choice without firing CustomRender, Seen() or
//    ComponentRender (read-only).
//  * ConsoleChar.Set(RenderEvent) (ConsoleChar:392-425) sets Background from RenderEvent.GetBackgroundColor(), which
//    defaults to ColorUtility.FastColorMap['k'] (RenderEvent:325-344); with LightLevel.Darkvision it adds +0.025 green.
//    ConsoleChar.Clear() sets _TileBackground = _Background = The.Color.DefaultBackground = ColorMap['k']
//    (ColorUtility.ColorCollection.Load). GameManager draws a map sprite's backcolor from ConsoleChar.Background
//    (GameManager:3262-3298), so "default background" = both ~ ColorMap['k']; ground sets both (as QebLawVisuals.Tint).
//  * Zone.IsWorldMap(), Zone.IsInside() (TryGetZoneProperty "Inside", else Z > 10 off the world map; Zone:4174-4186),
//    Zone.Z, Zone.GetTerrainObject() (Zone:3117), GameObject.Blueprint, Render.TileColor/ColorString/DetailColor/
//    RenderLayer/Visible/RenderIfDark/Never/Tile (Render:44-164), Options.UseTiles (Options:606),
//    XRLCore.RenderFloorTextures / RenderHiddenPlayer (XRLCore:281-283), Keyboard.bAlt (Zone:5722).
//
// Rules: never touches an unexplored cell; ground only where the background is still the default black (liquids,
// Domains, paint backgrounds, law tints and other mods keep theirs); Foreground/Detail are changed only by the memory
// feature and only while the cell still shows the native "&K"/"k" remembered colours over the exact tile the game
// chose. The world map and the Alt (overlay) view are left native. Both options off: one cached flag test per frame.
namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    [HasGameBasedStaticCache]
    public static class QebMapGround
    {
        const string OwnerKey = "QEB.v056.MapRender.Owner";
        const int W = 80, H = 25, N = W * H;
        const int RefreshMS = 3000;

        // Unique per loaded assembly; the newest Init publishes it in the AppDomain (shared by every mod assembly).
        static readonly object Token = new object();
        static bool registered;
        static bool failedGround, failedMemory, loggedStart;

        // Diagnostics (tests; never saved).
        public static int GroundCells, MemoryCells;
        public static string LastZone;

        // Per-zone cell cache (game thread only).
        static Zone cachedZone;
        static string cachedZoneId;
        static int cacheStamp = -1;
        static readonly bool[] have = new bool[N];
        static readonly Color[] groundLit = new Color[N], groundDim = new Color[N];
        static int zoneKind;              // 0 outdoor, 1 inside/building, 2 underground
        static Color zoneSource;          // fallback source colour for the zone (terrain), alpha 0 = none
        static int zoneHash;

        // Flags re-read at most every 250 ms (QebPresentationOptions caches too; QebCompat.StepAside* reads options).
        static int flagStamp = -1;
        static bool wantGround, wantMemory;

        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                AppDomain.CurrentDomain.SetData(OwnerKey, Token);
                Clear();
                Register();
                QebMapOverlay.Boot();
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB map: init failed: " + x.Message); }
        }

        // New game / load: same guards; drops the zone caches.
        [GameBasedCacheInit]
        public static void GameInit()
        {
            try
            {
                if (AppDomain.CurrentDomain.GetData(OwnerKey) == null) AppDomain.CurrentDomain.SetData(OwnerKey, Token);
                Clear();
                Register();
                QebMapOverlay.Boot();
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB map: game init failed: " + x.Message); }
        }

        static void Register()
        {
            if (registered) return;
            registered = true;
            XRLCore.RegisterAfterRenderCallback(Paint);
        }

        static void Clear()
        {
            cachedZone = null; cachedZoneId = null; cacheStamp = -1; flagStamp = -1;
            Array.Clear(have, 0, N);
            GroundCells = 0; MemoryCells = 0;
            QebMapOverlay.ResetGame();
        }

        internal static bool IsOwner { get { return ReferenceEquals(AppDomain.CurrentDomain.GetData(OwnerKey), Token); } }

        static void ReadFlags()
        {
            int now = Environment.TickCount;
            if (flagStamp != -1 && unchecked(now - flagStamp) < 250) return;
            flagStamp = now;
            bool tiles = Options.UseTiles;
            wantGround = !failedGround && tiles && QebPresentationOptions.ColouredGroundOn && !QebCompat.StepAsideGround;
            wantMemory = !failedMemory && tiles && QebPresentationOptions.ClearMemoryOn && !QebCompat.StepAsideMemory;
            QebMapOverlay.ReadFlags();
        }

        // ------------------------------------------------------------------ after-render callback (game thread)
        static void Paint(XRLCore core, ScreenBuffer buffer)
        {
            if (!IsOwner) return;                       // stale callback of a reloaded assembly
            ReadFlags();
            bool overlay = QebMapOverlay.Wanted;
            if (!wantGround && !wantMemory && !overlay)
            {
                QebMapOverlay.PublishEmptyIfNeeded();
                GroundCells = 0; MemoryCells = 0;
                return;
            }
            Zone zone = null;
            try
            {
                GameObject player = The.Player;
                zone = The.ZoneManager == null ? null : The.ZoneManager.ActiveZone;
                if (zone == null || player == null || buffer == null || zone.IsWorldMap() || Keyboard.bAlt || zone.Map == null
                    || zone.VisibilityMap == null || zone.LightMap == null || zone.ExploredMap == null)
                {
                    QebMapOverlay.PublishEmptyIfNeeded();
                    return;
                }
                if (!ReferenceEquals(zone, cachedZone) || zone.ZoneID != cachedZoneId)
                {
                    EnterZone(zone);
                    QebMapOverlay.ZoneChanged();
                }
                else if (unchecked(Environment.TickCount - cacheStamp) > RefreshMS)
                {
                    Array.Clear(have, 0, N);
                    cacheStamp = Environment.TickCount;
                }
                if (!loggedStart)
                {
                    loggedStart = true;
                    MetricsManager.LogInfo("QEB map: ground/memory/indicator pass active (after-render callback).");
                }

                Cell playerCell = player.CurrentCell;
                bool playerHere = playerCell != null && playerCell.ParentZone == zone;
                int w = Math.Min(Math.Min(zone.Width, buffer.Width), W), h = Math.Min(Math.Min(zone.Height, buffer.Height), H);
                int zw = zone.Width;
                bool[] vis = zone.VisibilityMap, exp = zone.ExploredMap;
                LightLevel[] light = zone.LightMap;
                Color k = ColorUtility.ColorMap['k'];
                int ground = 0, memory = 0;
                QebMapOverlay.BeginFrame(zone);
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int n = x + y * zw;
                        if (!exp[n]) continue;                                    // never touch unexplored cells
                        ConsoleChar ch = buffer[x, y];
                        if (ch == null) continue;
                        Cell cell = zone.Map[x][y];
                        if (cell == null) continue;
                        bool lit = (int)light[n] > 1;
                        bool live = vis[n] && lit;                                // Cell.Render: !Visible || !flag3 = remembered
                        bool near = playerHere && Math.Abs(playerCell.X - x) <= 1 && Math.Abs(playerCell.Y - y) <= 1;
                        if (live)
                        {
                            if (overlay) QebMapOverlay.VisitLiveCell(cell, ch, x, y, player, near);
                        }
                        else if (wantMemory && ClearMemory(cell, ch, player, near)) memory++;
                        if (wantGround && IsDefaultBackground(ch, k))
                        {
                            int i = x + y * W;
                            if (!have[i]) Derive(cell, x, y, i);
                            Color g = live ? groundLit[i] : groundDim[i];
                            if (light[n] == LightLevel.Darkvision && !Options.DisableFullscreenColorEffects) g.g += 0.025f;   // native darkvision hint (ConsoleChar.Set)
                            ch.Background = g; ch.TileBackground = g;
                            ground++;
                        }
                    }
                }
                QebMapOverlay.EndFrame();
                GroundCells = ground; MemoryCells = memory;
            }
            catch (Exception x)
            {
                // One log line; ground and memory switch themselves off for the session. If the shared pass still
                // fails with only the indicators running, the indicators switch off too (QebMapOverlay.Fail logs once).
                if (!failedGround || !failedMemory)
                {
                    failedGround = true; failedMemory = true; flagStamp = -1;
                    MetricsManager.LogWarning("QEB map: ground/memory pass disabled after an error: " + x);
                }
                else QebMapOverlay.Fail(x);
                GroundCells = 0; MemoryCells = 0;
            }
        }

        static bool Near(Color a, Color b, float tol)
        {
            return Math.Abs(a.r - b.r) <= tol && Math.Abs(a.g - b.g) <= tol && Math.Abs(a.b - b.b) <= tol;
        }

        // Background still the game's default 'k' (darkvision adds +0.025 green), no backdrop request, not cleared.
        internal static bool IsDefaultBackground(ConsoleChar ch, Color k)
        {
            if (ch.BackdropBleedthrough || ch.WantsBackdrop != null) return false;
            return Near(ch.Background, k, 0.03f) && Near(ch.TileBackground, k, 0.01f);
        }

        // ------------------------------------------------------------------ drawn-object choice (mirror of Cell.Render)
        // Read-only replica of Cell.Render's selection loop (Cell:616-658). liveCell = visible && lit (flag4).
        internal static GameObject Drawn(Cell cell, bool liveCell, GameObject player, bool nearPlayer)
        {
            var rack = cell.Objects;
            if (rack == null) return null;
            int count = rack.Count;
            GameObject[] arr = rack.GetArray();
            GameObject best = null;
            int layer = -1;
            bool solid = false;
            bool hiddenPlayerRule = XRLCore.RenderHiddenPlayer;
            for (int j = 0; j < count && j < arr.Length; j++)
            {
                GameObject o = arr[j];
                if (o == null) continue;
                XRL.World.Parts.Render r = o.Render;
                if (r == null || r.Never) continue;
                bool hp = hiddenPlayerRule && ReferenceEquals(o, player);
                if (solid && !hp && !SolidForRender(o, player, nearPlayer)) continue;
                if (hp || (r.Visible && (liveCell || r.RenderIfDark)))
                {
                    if (r.RenderLayer >= layer) { best = o; layer = r.RenderLayer; }
                    if (!solid && SolidForRender(o, player, nearPlayer)) solid = true;
                }
            }
            return best;
        }

        static bool SolidForRender(GameObject o, GameObject player, bool nearPlayer)
        {
            return nearPlayer ? o.ConsiderSolidInRenderingContextFor(player) : o.ConsiderSolidInRenderingContext();
        }

        // ------------------------------------------------------------------ colour helpers
        // Same parsing as RenderEvent.GetForegroundColor / GetDetailColor (RenderEvent:264-293).
        internal static bool TryForeground(string colorString, out Color c)
        {
            c = default(Color);
            if (string.IsNullOrEmpty(colorString)) return false;
            int i = colorString.LastIndexOf('&');
            if (i < 0 || i + 1 >= colorString.Length) return false;
            return TryCode(colorString[i + 1], out c);
        }
        internal static bool TryBackground(string colorString, out Color c)
        {
            c = default(Color);
            if (string.IsNullOrEmpty(colorString)) return false;
            int i = colorString.LastIndexOf('^');
            if (i < 0 || i + 1 >= colorString.Length) return false;
            return TryCode(colorString[i + 1], out c);
        }
        internal static bool TryCode(char code, out Color c)
        {
            return ColorUtility.ColorMap.TryGetValue(code, out c);
        }
        // The object's base colours as Cell.Render copies them into the event (tiles: TileColor, else ColorString).
        internal static bool BaseColours(XRL.World.Parts.Render r, out Color fg, out Color detail)
        {
            detail = default(Color);
            string cs = !string.IsNullOrEmpty(r.TileColor) ? r.TileColor : r.ColorString;
            if (!TryForeground(cs, out fg)) fg = ColorUtility.ColorMap['y'];
            if (string.IsNullOrEmpty(r.DetailColor) || !TryCode(r.DetailColor[0], out detail)) detail = fg;
            return true;
        }

        // Remembered look: darker, desaturated, with a faint cool (night ink) tint; still readable.
        static readonly Color NightInk = new Color(0.06f, 0.08f, 0.13f, 1f);
        internal static Color Remembered(Color c)
        {
            float h, s, v;
            Color.RGBToHSV(c, out h, out s, out v);
            s *= 0.45f;
            v = 0.10f + v * 0.40f;
            Color o = Color.HSVToRGB(h, s, v);
            o = Color.Lerp(o, NightInk, 0.18f);
            o.a = 1f;
            return o;
        }

        // ------------------------------------------------------------------ clearer remembered areas
        // Only when the cell still carries the native "&K"/"k" remembered colours and its tile is exactly the tile the
        // game chose (object Render.Tile or the floor PaintTile); otherwise the cell is left alone.
        static bool ClearMemory(Cell cell, ConsoleChar ch, GameObject player, bool near)
        {
            if (ch.Char != '\0' || ch.Tile == null) return false;           // tiles mode only (text cells stay native)
            var map = ColorUtility.ColorMap;
            if (!Near(ch.Foreground, map['K'], 0.004f) || !Near(ch.Detail, map['k'], 0.004f)) return false;
            Color fg, detail;
            GameObject o = Drawn(cell, false, player, near);
            XRL.World.Parts.Render r = o == null ? null : o.Render;
            if (r != null && (XRLCore.RenderFloorTextures || r.RenderLayer > 0))
            {
                if (!string.Equals(ch.Tile, r.Tile, StringComparison.Ordinal)) return false;
                BaseColours(r, out fg, out detail);
            }
            else
            {
                if (!XRLCore.RenderFloorTextures || string.IsNullOrEmpty(cell.PaintTile)
                    || !string.Equals(ch.Tile, cell.PaintTile, StringComparison.Ordinal)) return false;
                string cs = !string.IsNullOrEmpty(cell.PaintTileColor) ? cell.PaintTileColor : cell.PaintColorString;
                if (!TryForeground(cs, out fg)) return false;              // unknown real colour: keep native
                if (string.IsNullOrEmpty(cell.PaintDetailColor) || !TryCode(cell.PaintDetailColor[0], out detail)) detail = fg;
            }
            ch.Foreground = Remembered(fg);
            ch.Detail = Remembered(detail);
            return true;
        }

        // ------------------------------------------------------------------ coloured ground
        static void EnterZone(Zone zone)
        {
            cachedZone = zone; cachedZoneId = zone.ZoneID;
            LastZone = cachedZoneId;
            Array.Clear(have, 0, N);
            cacheStamp = Environment.TickCount;
            zoneHash = cachedZoneId == null ? 0 : cachedZoneId.GetHashCode();
            bool inside = false;
            try { inside = zone.IsInside(); } catch (Exception) { }
            zoneKind = zone.Z > 10 ? 2 : inside ? 1 : 0;
            zoneSource = default(Color);
            try
            {
                GameObject terrain = zoneKind == 2 ? null : zone.GetTerrainObject();
                Color fg, d;
                if (terrain != null && terrain.Render != null && BaseColours(terrain.Render, out fg, out d))
                {
                    zoneSource = Color.Lerp(fg, d, 0.25f); zoneSource.a = 1f;
                    string bp = terrain.Blueprint ?? "";
                    // A few terrain families get a fixed hue so they read as the right ground (ink-wash earth tones).
                    if (Has(bp, "Jungle") || Has(bp, "Forest") || Has(bp, "Grass") || Has(bp, "Wood")) zoneSource = Hsv(0.27f, 0.45f, 0.6f);
                    else if (Has(bp, "Desert") || Has(bp, "Dune") || Has(bp, "Salt")) zoneSource = Hsv(0.11f, 0.40f, 0.8f);
                    else if (Has(bp, "Hill") || Has(bp, "Mountain") || Has(bp, "Canyon")) zoneSource = Hsv(0.07f, 0.35f, 0.6f);
                    else if (Has(bp, "Marsh") || Has(bp, "Swamp") || Has(bp, "Water") || Has(bp, "Lake")) zoneSource = Hsv(0.45f, 0.35f, 0.5f);
                }
            }
            catch (Exception) { zoneSource = default(Color); }
        }
        static bool Has(string s, string part) { return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }
        static Color Hsv(float h, float s, float v) { Color c = Color.HSVToRGB(h, s, v); c.a = 1f; return c; }

        static void Derive(Cell cell, int x, int y, int i)
        {
            Color src;
            bool known = SourceColour(cell, out src);
            if (!known && zoneSource.a > 0f) { src = zoneSource; known = true; }
            float h, s, v;
            if (known) Color.RGBToHSV(src, out h, out s, out v); else { h = 0f; s = 0f; v = 0f; }
            float value = zoneKind == 2 ? 0.12f : zoneKind == 1 ? 0.17f : 0.21f;
            if (!known || s < 0.12f)
            {
                // neutral source: warm earth outdoors, warm dark floor in buildings, cool slate underground
                if (zoneKind == 2) { h = 0.60f; s = 0.10f; }
                else if (zoneKind == 1) { h = 0.07f; s = 0.24f; }
                else { h = 0.085f; s = 0.22f; }
            }
            else s = Mathf.Clamp(s * 0.42f, 0.10f, zoneKind == 2 ? 0.16f : 0.30f);
            // deterministic per-cell grain (no flicker): +/-5% value, a hint of ink-wash texture
            int hash = unchecked((x * 73856093) ^ (y * 19349663) ^ zoneHash);
            float grain = ((hash >> 8) & 255) / 255f - 0.5f;
            value *= 1f + grain * 0.10f;
            Color lit = Color.HSVToRGB(h, s, value); lit.a = 1f;
            Color dim = Color.HSVToRGB(h, s * 0.6f, value * 0.55f);
            dim = Color.Lerp(dim, NightInk, 0.20f); dim.a = 1f;
            groundLit[i] = lit; groundDim[i] = dim; have[i] = true;
        }

        // What the game knows about the cell's floor: the floor paint colour, else the colour of the lowest
        // non-creature, non-solid object (terrain decoration / floor objects).
        static bool SourceColour(Cell cell, out Color src)
        {
            src = default(Color);
            string cs = !string.IsNullOrEmpty(cell.PaintTileColor) ? cell.PaintTileColor : cell.PaintColorString;
            Color fg, detail;
            if (TryForeground(cs, out fg))
            {
                if (!string.IsNullOrEmpty(cell.PaintDetailColor) && TryCode(cell.PaintDetailColor[0], out detail)) fg = Color.Lerp(fg, detail, 0.3f);
                src = fg; return true;
            }
            var rack = cell.Objects;
            if (rack == null) return false;
            GameObject[] arr = rack.GetArray();
            int count = rack.Count, layer = int.MaxValue;
            XRL.World.Parts.Render pick = null;
            for (int j = 0; j < count && j < arr.Length; j++)
            {
                GameObject o = arr[j];
                if (o == null || o.Brain != null || (o.Physics != null && o.Physics.Takeable)) continue;   // no creatures, no loose items
                XRL.World.Parts.Render r = o.Render;
                if (r == null || r.Never || !r.Visible || r.RenderLayer > 5) continue;
                if (o.ConsiderSolidInRenderingContext()) continue;
                if (r.RenderLayer < layer) { layer = r.RenderLayer; pick = r; }
            }
            if (pick == null) return false;
            BaseColours(pick, out fg, out detail);
            src = Color.Lerp(fg, detail, 0.3f);
            return true;
        }
    }
}
