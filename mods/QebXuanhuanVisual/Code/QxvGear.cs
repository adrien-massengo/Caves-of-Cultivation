// QEB Xuanhuan Visual Overhaul - visible NPC equipment (v0.5.6, option OptionQebNpcEquipment, default No).
//
// Small original overlays (Textures/QebGear/<name>.png 16x24 and QebHD/QebGear/<name>.png 32x48, truecolour, made by
// scripts/v056/art/gear_art.py) are drawn over humanoid NPCs the player can see, one per piece of gear they actually
// wear or wield: cloak, light/heavy body armour, boots, mask, light/heavy headgear, shield, off-hand and main-hand
// weapon (blade, dagger, axe, blunt, long/polearm, bow, gun). The map tile itself is not changed.
//
// Threads (contract): the game thread reads game objects in an after-render callback and publishes a bounded,
// lock-protected snapshot (triple buffer of preallocated arrays, no allocation per frame); a MonoBehaviour on the
// Unity main thread turns the newest snapshot into one batched mesh (one material, one draw call).
//
// Symbols (VERIFIED_LOCAL, game 2.0.211.58 decompiles in <private build cache> and .../xuanhuan/dec):
//  * XRLCore.RegisterAfterRenderCallback; XRLCore.Game.ZoneManager.ActiveZone; Zone.GetExplored / GetVisibility /
//    GetLight(x, y) (lit = LightLevel > 1, the rule of Cell.Render for creatures), Zone.GetCell, Zone.IsWorldMap,
//    Zone.ZoneID; Cell.Objects (ObjectRack: Count, GetArray()).
//  * Cell.Render shows the visible object with the highest Render.RenderLayer (Render.Never, Render.Visible); the
//    same choice is made here, so only the creature actually drawn in the cell is dressed.
//  * GameObject.Brain, .Body, .Render, .Blueprint, IsPlayer(), HasPart(string) (by part Name), GetGenotype()
//    (GetPropertyOrTag("Genotype")), IsNatural() (Natural / NaturalGear), HasTag(string), GetPart<T>(), UsesTwoSlots.
//  * XRL.World.Parts.Body.GetParts(List<BodyPart>) (appends the whole tree), GetBody(); XRL.World.Anatomy.BodyPart.Type,
//    .Equipped, .DefaultBehavior, .Primary. Body part type names ("Head", "Face", "Back", "Arm", "Hand", "Feet",
//    "Foot", "Missile Weapon") from Base/Bodies.xml <bodyparttype>; "Humanoid" anatomy = Head, Back, 2 Arm+Hand,
//    2 Missile Weapon, Hands, Feet (no "Foot"), whereas quadrupeds use "Foot".
//  * Parts.Armor.AV / DV (getters return _AV/_DV), Parts.Shield, Parts.MeleeWeapon.Skill ("Cudgel", "LongBlades",
//    "ShortBlades", "Axe", ... per ObjectBlueprints), Parts.MissileWeapon (bows carry tag "Bow" via BaseBow).
//  * Render.TileColor / ColorString (foreground "&x"), ConsoleLib.Console.ColorUtility.ColorMap (char -> Color).
//  * GameManager.Instance.ConsoleCharacter[x,y] (ex3DSprite2, 16x24 world units, centred on getTileCenter),
//    CurrentTile[x,y] (tile path last drawn; checked so an overlay is shown only while its NPC's tile is on screen),
//    exSpriteBase material render queue via the sprite's MeshRenderer.sharedMaterial.
//  * The gameplay mod's Monsters are skipped by name only (part "QebEvolutionPart", genotype "Monster" /
//    "qeb.genotype.monster", tiles under "QEB/"); no reference to the gameplay assembly.
//  * Bright Qud: steps aside when "BrightQud" is active with OptionBrightQudNpcDoll and OptionBrightQudSpritesCreatures
//    both Yes (its doll only works with the creature sprite set on).
// v0.6.0 (Workstream A): the HD overlay atlas follows the map layer's sampling rule (QxvHiRes.HdBilinear: bilinear only
// while HD is shown below its own size, point from 1x upward), so zoomed-in overlays stay as crisp as the tiles under
// them. Anchor regions (SPRITE_TECH_SPEC.md section 5) are checked against the creature art statically by
// scripts/v060/render/gear_fit.py; overlays are unchanged and still drawn only for humanoid NPCs, never for tiles under
// "QEB/" (Monster forms and the living-world Monsters).
using System;
using System.Collections.Generic;
using ConsoleLib.Console;
using Kobold;
using UnityEngine;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;
using GameObject = XRL.World.GameObject;

namespace QebXuanhuanVisual
{
    [HasModSensitiveStaticCache]
    public static class QxvGear
    {
        public const string OptionGear = "OptionQebNpcEquipment";
        internal const string OwnerKey = "QXV.Gear.Owner";
        internal const int MaxNpc = 64, MaxLayer = 8;
        // Sprite order = scripts/v056/art/gear_art.py NAMES.
        internal static readonly string[] Sprites = { "cloak", "robe", "lamellar", "boots", "mask", "hood", "helm", "shield",
                                                      "blade", "dagger", "axe", "blunt", "polearm", "bow", "gun" };
        const byte SCloak = 0, SRobe = 1, SLamellar = 2, SBoots = 3, SMask = 4, SHood = 5, SHelm = 6, SShield = 7,
                   SBlade = 8, SDagger = 9, SAxe = 10, SBlunt = 11, SPolearm = 12, SBow = 13, SGun = 14, SNone = 255;

        // Diagnostics (read by tests; never saved).
        public static int Dressed, Layers, Candidates, Faults;
        public static bool Running, Failed;
        public static string Note = "";

        internal static readonly object Token = new object();

        internal sealed class Frame
        {
            public int Count, LayerCount;
            public readonly int[] X = new int[MaxNpc], Y = new int[MaxNpc], First = new int[MaxNpc], N = new int[MaxNpc];
            public readonly string[] Tile = new string[MaxNpc];
            public readonly bool[] Flip = new bool[MaxNpc];
            public readonly byte[] Spr = new byte[MaxNpc * MaxLayer];
            public readonly bool[] Mir = new bool[MaxNpc * MaxLayer];
            public readonly Color32[] Tint = new Color32[MaxNpc * MaxLayer];
            public void Clear() { Count = 0; LayerCount = 0; Array.Clear(Tile, 0, Tile.Length); }
        }

        // Triple buffer: the game thread fills `work`, Publish swaps it with `ready`; the UI thread swaps `ready` into `front`.
        static readonly object Gate = new object();
        static Frame work = new Frame(), ready = new Frame(), front = new Frame();
        static bool fresh, publishedNonEmpty;

        internal static Frame TakeLatest()
        {
            lock (Gate)
            {
                if (fresh) { Frame t = front; front = ready; ready = t; fresh = false; }
                return front;
            }
        }

        static void Publish()
        {
            lock (Gate) { Frame t = ready; ready = work; work = t; fresh = true; }
        }

        static bool registered, registeredUi;
        static int nextRead, nextScan;
        static bool optOn, bqStep, bqKnown, bqActive;
        static string lastZone;
        static readonly List<BodyPart> parts = new List<BodyPart>(32);
        static readonly GameObject[] seenItem = new GameObject[24];
        static readonly int[] seenHands = new int[24];
        static readonly Dictionary<string, int> kindOf = new Dictionary<string, int>(256, StringComparer.Ordinal);
        // per-NPC scratch, indexed by draw rank: 0 cloak, 1 body, 2 boots, 3 mask, 4 head, 5 shield, 6 off hand, 7 main hand
        static readonly byte[] rankSpr = new byte[MaxLayer];
        static readonly Color32[] rankTint = new Color32[MaxLayer];

        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                Failed = false; Dressed = 0; Layers = 0; Candidates = 0; Note = "";
                nextRead = 0; nextScan = 0; bqKnown = false; lastZone = null; kindOf.Clear();
                lock (Gate) { work.Clear(); ready.Clear(); front.Clear(); fresh = true; publishedNonEmpty = false; }
                AppDomain.CurrentDomain.SetData(OwnerKey, Token);
                if (!registered) { registered = true; XRLCore.RegisterAfterRenderCallback(AfterRender); }
                GameManager gm = GameManager.Instance;
                if (gm != null && !registeredUi) { registeredUi = true; gm.uiQueue.queueTask(QxvGearView.Ensure); }
            }
            catch (Exception x)
            {
                Failed = true;
                MetricsManager.LogInfo("QXV gear: init failed, NPC equipment overlay off: " + x.Message);
            }
        }

        static bool IsYes(string v) { return string.Equals(v, "Yes", StringComparison.OrdinalIgnoreCase); }

        internal static bool ReadOption()
        {
            try { return IsYes(XRL.UI.Options.GetOption(OptionGear, "No")); } catch (Exception) { return false; }
        }

        static void ReadOptions()
        {
            optOn = ReadOption();
            try
            {
                if (!bqKnown) { bqActive = QxvMods.IsActive(QxvMods.BrightQudId); bqKnown = true; }
                bqStep = bqActive && IsYes(XRL.UI.Options.GetOption("OptionBrightQudNpcDoll", "Yes"))
                         && IsYes(XRL.UI.Options.GetOption("OptionBrightQudSpritesCreatures", "Yes"));
            }
            catch (Exception) { bqStep = false; }
        }

        internal static bool StepAside { get { return bqStep; } }

        static void PublishEmpty()
        {
            if (!publishedNonEmpty) return;
            work.Clear(); Publish(); publishedNonEmpty = false; Dressed = 0; Layers = 0;
        }

        // Game thread, after Zone.Render and before the buffer is drawn.
        static void AfterRender(XRLCore core, ScreenBuffer buf)
        {
            if (Failed || !ReferenceEquals(AppDomain.CurrentDomain.GetData(OwnerKey), Token)) return;
            try
            {
                int now = Environment.TickCount;
                if (unchecked(now - nextRead) >= 0) { ReadOptions(); nextRead = unchecked(now + 250); }
                if (!optOn || bqStep) { Running = false; PublishEmpty(); return; }
                if (!registeredUi && GameManager.Instance != null) { registeredUi = true; GameManager.Instance.uiQueue.queueTask(QxvGearView.Ensure); }
                Zone z = core?.Game?.ZoneManager?.ActiveZone;
                ConsoleChar[,] b = buf?.Buffer;
                if (z == null || b == null) { PublishEmpty(); return; }
                string zid = z.ZoneID;
                bool zoneChanged = !string.Equals(zid, lastZone, StringComparison.Ordinal);
                if (!zoneChanged && unchecked(now - nextScan) < 0) return;       // at most ~33 scans per second
                nextScan = unchecked(now + 30); lastZone = zid;
                Running = true;
                Scan(z, b, work);
                publishedNonEmpty = work.Count > 0;
                Publish();
            }
            catch (Exception x)
            {
                Failed = true; Faults++; Running = false;
                try { work.Clear(); Publish(); } catch (Exception) { }
                MetricsManager.LogInfo("QXV gear: disabled for this session after an error: " + x);
            }
        }

        static void Scan(Zone z, ConsoleChar[,] b, Frame f)
        {
            f.Clear();
            int dressed = 0, cand = 0;
            if (!z.IsWorldMap())
            {
                int w = Math.Min(Math.Min(80, z.Width), b.GetLength(0)), h = Math.Min(Math.Min(25, z.Height), b.GetLength(1));
                for (int x = 0; x < w && f.Count < MaxNpc; x++)
                {
                    for (int y = 0; y < h && f.Count < MaxNpc; y++)
                    {
                        if (!z.GetExplored(x, y) || !z.GetVisibility(x, y) || (int)z.GetLight(x, y) <= 1) continue;
                        ConsoleChar ch = b[x, y];
                        if (ch == null || ch._Char != '\0' || ch._Tile == null) continue;
                        Cell c = z.GetCell(x, y);
                        if (c == null) continue;
                        int n = c.Objects.Count;
                        if (n == 0) continue;
                        GameObject[] arr = c.Objects.GetArray();
                        GameObject top = null;
                        int best = int.MinValue;
                        for (int i = 0; i < n; i++)
                        {
                            GameObject o = arr[i];
                            Render r = o?.Render;
                            if (r == null || r.Never || !r.Visible) continue;
                            if (r.RenderLayer >= best) { best = r.RenderLayer; top = o; }
                        }
                        if (top == null || top.Brain == null || top.Body == null || top.IsPlayer()) continue;
                        cand++;
                        if (Dress(top, ch, x, y, f)) dressed++;
                    }
                }
            }
            Dressed = dressed; Layers = f.LayerCount; Candidates = cand;
        }

        const int KShield = 1, KMissile = 2, KBow = 4, KMelee = 8, KArmor = 16, KHeavyBody = 32, KHeavyHead = 64,
                  KBlade = 128, KDagger = 256, KAxe = 512;

        static int Kind(GameObject e)
        {
            string bp = e.Blueprint ?? "";
            int k;
            if (kindOf.TryGetValue(bp, out k)) return k;
            k = 0;
            if (e.HasPart("Shield")) k |= KShield;
            if (e.GetPart<MissileWeapon>() != null) { k |= KMissile; if (e.HasTag("Bow")) k |= KBow; }
            MeleeWeapon mw = e.GetPart<MeleeWeapon>();
            if (mw != null)
            {
                k |= KMelee;
                string s = mw.Skill ?? "";
                if (s == "LongBlades") k |= KBlade;
                else if (s == "ShortBlades") k |= KDagger;
                else if (s == "Axe") k |= KAxe;
            }
            Armor ar = e.GetPart<Armor>();
            if (ar != null)
            {
                k |= KArmor;
                int av = ar.AV, dv = ar.DV;
                if (av >= 4 || (av >= 3 && dv < 0)) k |= KHeavyBody;
                if (av >= 2 || dv < 0) k |= KHeavyHead;
            }
            if (kindOf.Count >= 2048) kindOf.Clear();
            kindOf[bp] = k;
            return k;
        }

        static byte WeaponSprite(int k, bool twoHanded)
        {
            if ((k & KMissile) != 0) return (k & KBow) != 0 ? SBow : SGun;
            if ((k & KBlade) != 0) return SBlade;
            if (twoHanded) return SPolearm;
            if ((k & KDagger) != 0) return SDagger;
            if ((k & KAxe) != 0) return SAxe;
            return SBlunt;
        }

        // Item tint: the item's own foreground colour, half way from white; greys and black keep the art's own tones.
        static Color32 TintOf(GameObject e)
        {
            Render r = e.Render;
            if (r == null) return new Color32(255, 255, 255, 255);
            string s = !string.IsNullOrEmpty(r.TileColor) ? r.TileColor : r.ColorString;
            if (string.IsNullOrEmpty(s)) return new Color32(255, 255, 255, 255);
            int at = s.LastIndexOf('&');
            if (at < 0 || at + 1 >= s.Length) return new Color32(255, 255, 255, 255);
            char c = s[at + 1];
            Color col;
            if (c == 'y' || c == 'Y' || c == 'k' || c == 'K' || !ConsoleLib.Console.ColorUtility.ColorMap.TryGetValue(c, out col))
                return new Color32(255, 255, 255, 255);
            return new Color32((byte)(127 + col.r * 128), (byte)(127 + col.g * 128), (byte)(127 + col.b * 128), 255);
        }

        static void Put(int rank, byte spr, GameObject e)
        {
            if (rankSpr[rank] != SNone) return;
            rankSpr[rank] = spr;
            rankTint[rank] = TintOf(e);
        }

        static bool Dress(GameObject o, ConsoleChar ch, int x, int y, Frame f)
        {
            string tile = ch._Tile;
            if (tile.StartsWith("QEB/", StringComparison.OrdinalIgnoreCase)) return false;
            if (o.HasPart("QebEvolutionPart")) return false;
            string geno = o.GetGenotype();
            if (geno != null && (string.Equals(geno, "Monster", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(geno, "qeb.genotype.monster", StringComparison.OrdinalIgnoreCase))) return false;
            Body body = o.Body;
            if (body.GetBody() == null) return false;
            parts.Clear();
            body.GetParts(parts);
            int heads = 0, arms = 0, hands = 0, feet = 0, foot = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                string t = parts[i]?.Type;
                if (t == "Head") heads++;
                else if (t == "Arm") arms++;
                else if (t == "Hand") hands++;
                else if (t == "Feet") feet++;
                else if (t == "Foot") foot++;
            }
            if (heads == 0 || arms == 0 || hands == 0 || feet == 0 || foot > 0) return false;   // humanoid only

            for (int r = 0; r < MaxLayer; r++) rankSpr[r] = SNone;
            int seen = 0;
            GameObject main = null, off = null, ranged = null;
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPart p = parts[i];
                GameObject e = p?.Equipped;
                if (e == null || ReferenceEquals(e, p.DefaultBehavior) || e.IsNatural()) continue;
                string t = p.Type;
                int dup = -1;
                for (int j = 0; j < seen; j++) if (ReferenceEquals(seenItem[j], e)) { dup = j; break; }
                if (dup >= 0) { if (t == "Hand") seenHands[dup]++; continue; }
                if (seen < seenItem.Length) { seenItem[seen] = e; seenHands[seen] = t == "Hand" ? 1 : 0; seen++; }
                int k = Kind(e);
                switch (t)
                {
                    case "Body": if ((k & KArmor) != 0) Put(1, (k & KHeavyBody) != 0 ? SLamellar : SRobe, e); break;
                    case "Head": if ((k & KArmor) != 0) Put(4, (k & KHeavyHead) != 0 ? SHelm : SHood, e); break;
                    case "Back": if ((k & KArmor) != 0) Put(0, SCloak, e); break;
                    case "Face": if ((k & KArmor) != 0) Put(3, SMask, e); break;
                    case "Feet": if ((k & KArmor) != 0) Put(2, SBoots, e); break;
                    case "Arm": if ((k & KShield) != 0) Put(5, SShield, e); break;
                    case "Hand":
                        if ((k & KShield) != 0) Put(5, SShield, e);
                        else if ((k & KMelee) != 0 || (k & KMissile) != 0)
                        {
                            if (p.Primary && main == null) main = e;
                            else if (off == null) off = e;
                            else if (main == null) main = e;
                        }
                        break;
                    case "Missile Weapon": if ((k & KMissile) != 0 && ranged == null) ranged = e; break;
                }
            }
            for (int j = 0; j < seen; j++) seenItem[j] = null;
            bool mainTwo = main != null && (main.UsesTwoSlots || HandsOf(main) >= 2);
            if (main == null && off != null) { main = off; off = null; mainTwo = main.UsesTwoSlots; }
            if (ReferenceEquals(off, main)) off = null;
            if (main == null && ranged != null) { main = ranged; ranged = null; }
            if (main != null) Put(7, WeaponSprite(Kind(main), mainTwo), main);
            if (rankSpr[5] == SNone && !mainTwo)
            {
                GameObject second = off ?? ranged;
                if (second != null) Put(6, WeaponSprite(Kind(second), false), second);
            }

            int first = f.LayerCount, nLayers = 0;
            for (int r = 0; r < MaxLayer; r++)
            {
                if (rankSpr[r] == SNone) continue;
                int at = first + nLayers;
                f.Spr[at] = rankSpr[r];
                f.Mir[at] = r == 6;                      // off-hand weapon: the main-hand sprite mirrored
                f.Tint[at] = rankTint[r];
                nLayers++;
            }
            if (nLayers == 0) return false;
            int i2 = f.Count++;
            f.X[i2] = x; f.Y[i2] = y; f.Tile[i2] = tile; f.Flip[i2] = ch.HFlip; f.First[i2] = first; f.N[i2] = nLayers;
            f.LayerCount += nLayers;
            return true;
        }

        static int HandsOf(GameObject e)
        {
            // number of hands holding the item (two-handed weapons occupy both); bounded by the part list
            int n = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPart p = parts[i];
                if (p != null && p.Type == "Hand" && ReferenceEquals(p.Equipped, e)) n++;
            }
            return n;
        }
    }

    // Unity main thread: draws the newest snapshot as one batched mesh just in front of the map sprites (tile z - 1).
    public sealed class QxvGearView : MonoBehaviour
    {
        static QxvGearView instance;
        public static int Drawn;            // quads drawn in the last frame (diagnostics)
        const float ZOffset = 1f;           // in front of the tiles (z 100), behind the creature indicators (z 98)
        public static string Shader = "";

        Mesh mesh;
        MeshRenderer mr;
        Material mat;
        Texture2D atlasLd, atlasHd;
        bool ready, broken;
        int nextRead;
        bool optOn;
        readonly List<Vector3> verts = new List<Vector3>(1024);
        readonly List<Vector2> uvs = new List<Vector2>(1024);
        readonly List<Color32> cols = new List<Color32>(1024);
        readonly List<Vector4> tans = new List<Vector4>(1024);
        readonly List<Vector3> nors = new List<Vector3>(1024);
        readonly List<int> tris = new List<int>(1536);
        float[] u0 = new float[0], u1 = new float[0];
        float v0, v1;
        Texture2D atlasNow;

        public static void Ensure()
        {
            try
            {
                if (instance != null) return;
                UnityEngine.GameObject go = new UnityEngine.GameObject("QXV Gear");
                UnityEngine.Object.DontDestroyOnLoad(go);
                instance = go.AddComponent<QxvGearView>();
            }
            catch (Exception x)
            {
                QxvGear.Failed = true;
                MetricsManager.LogInfo("QXV gear: view attach failed, overlay off: " + x.Message);
            }
        }

        void Hide()
        {
            Drawn = 0;
            if (mr != null && mr.enabled) mr.enabled = false;
        }

        void LateUpdate()
        {
            // A mod reload leaves this object behind with the old assembly's code: let the new copy take over.
            if (!ReferenceEquals(AppDomain.CurrentDomain.GetData(QxvGear.OwnerKey), QxvGear.Token)) { Destroy(gameObject); return; }
            if (QxvGear.Failed || broken) { Hide(); return; }
            try
            {
                int now = Environment.TickCount;
                if (unchecked(now - nextRead) >= 0) { optOn = QxvGear.ReadOption() && !QxvGear.StepAside; nextRead = unchecked(now + 250); }
                if (!optOn) { Hide(); return; }
                QxvGear.Frame f = QxvGear.TakeLatest();
                GameManager gm = GameManager.Instance;
                if (f.Count == 0 || gm == null || XRLCore.Core == null || XRLCore.Core.Game == null) { Hide(); return; }
                ex3DSprite2[,] cells = gm.ConsoleCharacter;
                string[,] cur = gm.CurrentTile;
                if (cells == null || cur == null || ReferenceEquals(cells[0, 0], null)) { Hide(); return; }
                if (!ready && !Setup(cells[0, 0])) { Hide(); return; }

                bool hd = atlasHd != null && QxvHiRes.Active;      // HD gear exactly when the map shows HD tiles
                UseAtlas(hd ? atlasHd : atlasLd);
                if (hd)
                {
                    // v0.6.0: same sampling rule as the map's HD layer (QxvHiRes.HdBilinear: bilinear only while minified).
                    UnityEngine.FilterMode fm = QxvHiRes.HdBilinear ? UnityEngine.FilterMode.Bilinear : UnityEngine.FilterMode.Point;
                    if (atlasHd.filterMode != fm) atlasHd.filterMode = fm;
                }
                verts.Clear(); uvs.Clear(); cols.Clear(); tans.Clear(); nors.Clear(); tris.Clear();
                int quads = 0;
                float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
                for (int i = 0; i < f.Count; i++)
                {
                    int x = f.X[i], y = f.Y[i];
                    string t = cur[x, y];
                    if (!ReferenceEquals(t, f.Tile[i]) && !string.Equals(t, f.Tile[i], StringComparison.Ordinal)) continue;   // NPC no longer drawn there
                    ex3DSprite2 s = cells[x, y];
                    if (ReferenceEquals(s, null)) continue;
                    Vector3 c = s.transform.position;
                    float z = c.z - ZOffset;
                    Vector2 fit = Fit(s.textureInfo);
                    if (c.x - 8f < minX) minX = c.x - 8f; if (c.x + 8f > maxX) maxX = c.x + 8f;
                    if (c.y - 18f < minY) minY = c.y - 18f; if (c.y + 18f > maxY) maxY = c.y + 18f;
                    if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
                    for (int j = 0; j < f.N[i]; j++)
                    {
                        int at = f.First[i] + j;
                        int k = f.Spr[at];
                        if (k >= u0.Length) continue;
                        bool mir = f.Mir[at] ^ f.Flip[i];
                        float a = mir ? u1[k] : u0[k], b = mir ? u0[k] : u1[k];
                        // v0.6.0: head pieces follow a lower head, boots follow raised feet (Fit; 0 for figures on the anchors)
                        float cy = c.y + (k == KMask || k == KHood || k == KHelm ? -fit.x : k == KBoots ? fit.y : 0f);
                        int v = verts.Count;
                        verts.Add(new Vector3(c.x - 8f, cy - 12f, z)); uvs.Add(new Vector2(a, v0));
                        verts.Add(new Vector3(c.x - 8f, cy + 12f, z)); uvs.Add(new Vector2(a, v1));
                        verts.Add(new Vector3(c.x + 8f, cy + 12f, z)); uvs.Add(new Vector2(b, v1));
                        verts.Add(new Vector3(c.x + 8f, cy - 12f, z)); uvs.Add(new Vector2(b, v0));
                        Color32 tint = f.Tint[at];
                        for (int q = 0; q < 4; q++) { cols.Add(tint); tans.Add(Vector4.zero); nors.Add(Vector3.one); }
                        tris.Add(v); tris.Add(v + 1); tris.Add(v + 2); tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
                        quads++;
                    }
                }
                Drawn = quads;
                if (quads == 0) { Hide(); return; }
                mesh.Clear(false);
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(cols);
                mesh.SetTangents(tans);
                mesh.SetNormals(nors);
                mesh.SetTriangles(tris, 0, false);
                // Tight bounds: Unity orders transparent renderers by their bounds centre along the view axis. Fixed
                // bounds centred on the tiles' own depth (z 100) tied with the map sprites, which could then be drawn
                // after the overlay and hide it (found by the v0.5.6 native pixel check). Centred at tile z - ZOffset,
                // the overlay sorts in front of the tiles and behind the creature indicators (tile z - 2).
                mesh.bounds = new Bounds(new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f),
                    new Vector3(maxX - minX, maxY - minY, Math.Max(0.01f, maxZ - minZ)));
                if (!mr.enabled) mr.enabled = true;
            }
            catch (Exception x)
            {
                broken = true; QxvGear.Failed = true; QxvGear.Faults++;
                Hide();
                MetricsManager.LogInfo("QXV gear: overlay disabled for this session after an error: " + x);
            }
        }

        // v0.6.0 (Workstream A): vertical fit of the overlays to the figure actually drawn in the cell (any art set: the
        // companion's 16x24 or HD twin, or base art with the creature artwork switch off). The anchors of the overlay art
        // (SPRITE_TECH_SPEC.md section 5) assume a head top at row ~1 and feet on rows 20-23 of the 24-row cell. Measured
        // once per displayed texture (its opaque rows, in 24-row cell units): x = rows the head pieces (mask, hood, helm)
        // move down when the head top lies below row 4.5 (round(top - 2.9), at most 6: the hood's lower edge, row 4.4,
        // then sits about 1.5 rows below the head top); y = rows the boots move up when the feet end above row 21.5 (at
        // most 6). Both 0 for figures near the anchors (head top rows 0-4, feet ending on rows 22-24: 162 of the 206
        // current companion NPC tiles, scripts/v060/render/gear_fit.py), i.e. the v0.5.6 placement. Bounded cache.
        const int KBoots = 3, KMask = 4, KHood = 5, KHelm = 6;
        readonly Dictionary<exTextureInfo, Vector2> fitOf = new Dictionary<exTextureInfo, Vector2>(256);
        public static int FitShifted, FitMeasured;

        Vector2 Fit(exTextureInfo t)
        {
            Vector2 r;
            if (ReferenceEquals(t, null)) return Vector2.zero;
            if (fitOf.TryGetValue(t, out r)) return r;
            r = Vector2.zero;
            try
            {
                Texture2D tex = t.texture;
                if (tex != null && tex.isReadable && !t.rotated && t.width > 0 && t.height > 0 && t.width <= 64 && t.height <= 96)
                {
                    Color[] px = tex.GetPixels(t.x, t.y, t.width, t.height);     // rows bottom-up
                    int w = t.width, h = t.height, top = -1, bottom = -1;
                    for (int row = h - 1; row >= 0 && top < 0; row--)
                        for (int col = 0; col < w; col++) if (px[row * w + col].a > 0.5f) { top = h - 1 - row; break; }
                    for (int row = 0; row < h && bottom < 0; row++)
                        for (int col = 0; col < w; col++) if (px[row * w + col].a > 0.5f) { bottom = h - row; break; }
                    if (top >= 0 && bottom > 0)
                    {
                        float u = 24f / h, topRow = top * u, bottomEdge = bottom * u;
                        r.x = topRow > 4.5f ? Mathf.Min(6f, Mathf.Round(topRow - 2.9f)) : 0f;
                        r.y = bottomEdge < 21.5f ? Mathf.Min(6f, Mathf.Round(23f - bottomEdge)) : 0f;
                        FitMeasured++;
                        if (r.x != 0f || r.y != 0f) FitShifted++;
                    }
                }
            }
            catch (Exception) { r = Vector2.zero; }
            if (fitOf.Count >= 2048) fitOf.Clear();
            fitOf[t] = r;
            return r;
        }

        void UseAtlas(Texture2D t)
        {
            if (ReferenceEquals(atlasNow, t)) return;
            atlasNow = t;
            mat.mainTexture = t;
            int n = QxvGear.Sprites.Length, w = t.width / n, h = t.height;   // cell = sprite + 1 px transparent pad each side
            u0 = new float[n]; u1 = new float[n];
            for (int k = 0; k < n; k++) { u0[k] = (k * w + 1f) / t.width; u1[k] = (k * w + w - 1f) / t.width; }
            v0 = 1f / h; v1 = (h - 1f) / h;
        }

        bool Setup(ex3DSprite2 sample)
        {
            atlasLd = BuildAtlas(false);
            if (atlasLd == null) { broken = true; QxvGear.Note = "gear sprites missing"; MetricsManager.LogInfo("QXV gear: overlay sprites not found, overlay off."); return false; }
            atlasHd = BuildAtlas(true);
            Shader sh = UnityEngine.Shader.Find("Sprites/Default");
            if (sh == null || !sh.isSupported) sh = SpriteManager.GetShaderMode(1);      // Kobold truecolour fallback
            if (sh == null) { broken = true; return false; }
            Shader = sh.name;
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            MeshRenderer map = sample.GetComponent<MeshRenderer>();
            mat.renderQueue = map != null && map.sharedMaterial != null ? map.sharedMaterial.renderQueue : 3000;
            mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            gameObject.layer = sample.gameObject.layer;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.enabled = false;
            ready = true;
            MetricsManager.LogInfo("QXV gear: NPC equipment overlay on (" + Shader + ", queue " + mat.renderQueue + (atlasHd != null ? ", HD" : "") + ").");
            return true;
        }

        static Texture2D BuildAtlas(bool hd)
        {
            int w = hd ? 32 : 16, h = hd ? 48 : 24, cw = w + 2, ch = h + 2, n = QxvGear.Sprites.Length;
            Texture2D tex = new Texture2D(cw * n, ch, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = hd ? UnityEngine.FilterMode.Bilinear : UnityEngine.FilterMode.Point;
            tex.SetPixels32(new Color32[cw * n * ch]);
            for (int k = 0; k < n; k++)
            {
                string path = (hd ? "QebHD/QebGear/" : "QebGear/") + QxvGear.Sprites[k];
                exTextureInfo info;
                if (!SpriteManager.HasTextureInfo(path) || !SpriteManager.TryGetTextureInfo(path, out info) || info == null
                    || info.texture == null || info.texture.width != w || info.texture.height != h)
                {
                    UnityEngine.Object.Destroy(tex);
                    return null;
                }
                tex.SetPixels32(k * cw + 1, 1, w, h, info.texture.GetPixels32());
            }
            tex.Apply(false, true);
            return tex;
        }

        void OnDestroy()
        {
            if (ReferenceEquals(instance, this)) instance = null;
            if (mesh != null) Destroy(mesh);
            if (mat != null) Destroy(mat);
            if (atlasLd != null) Destroy(atlasLd);
            if (atlasHd != null) Destroy(atlasHd);
        }
    }
}
