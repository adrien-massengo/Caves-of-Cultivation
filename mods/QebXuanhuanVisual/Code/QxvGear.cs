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
//    "qeb.genotype.monster", tiles under "QEB/" except the player figures QEB/Cultivation/cv_*, v0.8.0); no reference to the gameplay assembly.
//  * Bright Qud: steps aside when "BrightQud" is active with OptionBrightQudNpcDoll and OptionBrightQudSpritesCreatures
//    both Yes (its doll only works with the creature sprite set on).
// v0.6.0 (Workstream A): the HD overlay atlas follows the map layer's sampling rule (QxvHiRes.HdBilinear: bilinear only
// while HD is shown below its own size, point from 1x upward), so zoomed-in overlays stay as crisp as the tiles under
// them. Anchor regions (SPRITE_TECH_SPEC.md section 5) are checked against the creature art statically by
// scripts/v060/render/gear_fit.py; overlays are unchanged and still drawn only for humanoid NPCs, never for tiles under
// "QEB/" (Monster forms and the living-world Monsters; since v0.8.0 except QEB/Cultivation/cv_*, the figures of Human Cultivators).
//
// v0.6.1 (Workstream B, Xuanhuan Arsenal) - extended, same architecture (after-render snapshot, triple buffer, one
// batched mesh, per-blueprint cache, <= 33 scans per second, visible lit cells only, MaxNpc):
//  * 42 overlay sprites: the 15 above (names, indices and meanings unchanged, open-face hood/helm kept) + 27 new ones
//    so that every catalogue overlay class has its own sprite (scripts/v061/gear/gear_art.py; Sprites below = atlas
//    order = gear_index.txt "S" row). Slots: back, body, feet, bracers, gloves, face, head, shield, off hand, main hand,
//    floating relic (MaxLayer 11).
//  * Overlay class per blueprint from Textures/QebGear/gear_index.txt (QxvGearData; catalogue "overlay" field +
//    B's overrides; '-' = never drawn). Blueprints outside the index (other mods) use the part-based fallback below
//    (Classify), which keeps the v0.5.6 rules. Cached per blueprint (spriteOf), cleared on Init.
//  * The player is dressed under OptionQebPlayerEquipment (default No), independently of OptionQebNpcEquipment.
//    The player's own cell is exempt from the light test (Cell.Render draws the player in the dark too).
//  * Monster forms (tiles under "QEB/", the player's forms and the living-world QEB_Wild_* NPCs) are dressed only
//    where the form's body-plan row allows (QxvGearData.FormOf: drawn slot groups + anchor offsets measured from the
//    form art by scripts/v061/gear/gear_data.py). Unknown QEB/ tiles are never dressed. Other figures: the v0.5.6
//    humanoid test, now also accepting the five base humanoid anatomies by name, so that a humanoid who lost both
//    arms keeps hat and boots (body-part loss itself needs no code: a lost part drops its equipment).
//  * Natural weapons and natural gear (IsNatural, DefaultBehavior) are never drawn; items in the "Thrown Weapon"
//    slot are not drawn; weapons are drawn only from Hand and Missile Weapon parts (the actually equipped item).
//    Dual wielding: main + mirrored off hand; more than two hands: the primary and the first other hand only;
//    two-handed weapons (UsesTwoSlots or held by 2+ hands) suppress the off-hand weapon.
//  * Unidentified items (Examiner.EpistemicStatus != 2, read only, never computed here) of the energy gun classes are
//    drawn as their mundane class, so an overlay never reveals more than the unknown item's category.
//  * Vertical fit for figures outside QEB/ (QxvGearView.Fit) also moves torso pieces and hand-held items between the
//    head and feet offsets (0 for figures on the anchors, i.e. the v0.6.0 placement for 162 of 206 NPC tiles).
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
        public const string OptionPlayerGear = "OptionQebPlayerEquipment";
        internal const string OwnerKey = "QXV.Gear.Owner";
        internal const int MaxNpc = 64, MaxLayer = 11;
        // Sprite order = atlas order = scripts/v061/gear/gearlib.py SPRITES (first 15: scripts/v056/art/gear_art.py NAMES).
        internal static readonly string[] Sprites = {
            "cloak", "robe", "lamellar", "boots", "mask", "hood", "helm", "shield", "blade", "dagger", "axe", "blunt", "polearm", "bow", "gun",
            "blade_curved", "blade_great", "axe_great", "hammer", "hammer_great", "mace", "club", "staff", "spear", "whip", "fist", "crossbow",
            "gun_pistol", "gun_pistol_energy", "gun_long", "gun_long_energy", "gun_heavy", "shield_heavy", "armor_light", "armor_medium",
            "armor_heavy", "back", "circlet", "eyewear", "gloves", "bracer", "floating",
            // v0.9.5 Spiritual Arsenal (0.8.0): appended; the artifacts of Caves of Cultivation name them in gear_index.txt
            "ars_jian", "ars_dao", "ars_spear", "ars_hammer", "ars_flying", "ars_shield", "ars_armour", "ars_robe", "ars_relic", "ars_crown", "ars_mask",
            "ars_cloak", "ars_boots", "ars_tool" };
        const byte SCloak = 0, SRobe = 1, SLamellar = 2, SBoots = 3, SMask = 4, SHood = 5, SHelm = 6, SShield = 7,
                   SBlade = 8, SDagger = 9, SAxe = 10, SBlunt = 11, SPolearm = 12, SBow = 13, SGun = 14,
                   SBladeGreat = 16, SAxeGreat = 17, SHammerGreat = 19, SWhip = 24, SGunPistol = 27, SGunPistolEnergy = 28,
                   SGunLong = 29, SGunLongEnergy = 30, SGunHeavy = 31, SShieldHeavy = 32, SGloves = 39, SBracer = 40,
                   SFloating = 41, SNone = 255;
        // Draw ranks, back to front.
        const int RBack = 0, RBody = 1, RFeet = 2, RBracer = 3, RGloves = 4, RFace = 5, RHead = 6, RShield = 7, ROff = 8, RMain = 9, RFloat = 10;
        // Anchors (which offset moves a sprite): head, body, hand, feet, floating.
        internal const byte AHead = 0, ABody = 1, AHand = 2, AFeet = 3, AFloat = 4;
        internal static readonly int[] GroupOf = new int[Sprites.Length];
        internal static readonly byte[] AnchorOf = new byte[Sprites.Length];
        static readonly int[] RankOf = new int[Sprites.Length];

        static QxvGear()
        {
            for (int i = 0; i < Sprites.Length; i++)
            {
                string s = Sprites[i];
                int g; byte a; int r;
                switch (s)
                {
                    case "hood": case "helm": case "circlet": case "ars_crown": g = QxvGearData.GHead; a = AHead; r = RHead; break;
                    case "mask": case "eyewear": case "ars_mask": g = QxvGearData.GFace; a = AHead; r = RFace; break;
                    case "robe": case "lamellar": case "armor_light": case "armor_medium": case "armor_heavy": case "ars_armour": case "ars_robe": g = QxvGearData.GBody; a = ABody; r = RBody; break;
                    case "cloak": case "back": case "ars_cloak": g = QxvGearData.GBack; a = ABody; r = RBack; break;
                    case "boots": case "ars_boots": g = QxvGearData.GFeet; a = AFeet; r = RFeet; break;
                    case "gloves": g = QxvGearData.GArms; a = AHand; r = RGloves; break;
                    case "bracer": g = QxvGearData.GArms; a = ABody; r = RBracer; break;
                    case "shield": case "shield_heavy": case "ars_shield": g = QxvGearData.GOff; a = AHand; r = RShield; break;
                    case "floating": case "ars_flying": case "ars_relic": case "ars_tool": g = QxvGearData.GFloat; a = AFloat; r = RFloat; break;
                    default: g = QxvGearData.GMain; a = AHand; r = RMain; break;          // weapons
                }
                GroupOf[i] = g; AnchorOf[i] = a; RankOf[i] = r;
            }
        }

        // Diagnostics (read by tests; never saved).
        public static int Dressed, Layers, Candidates, Faults, FormsDressed, Fallbacks;
        public static bool Running, Failed, PlayerDressed, NpcOn, PlayerOn;
        public static string Note = "";

        internal static readonly object Token = new object();

        internal sealed class Frame
        {
            public int Count, LayerCount;
            public readonly int[] X = new int[MaxNpc], Y = new int[MaxNpc], First = new int[MaxNpc], N = new int[MaxNpc];
            public readonly string[] Tile = new string[MaxNpc], Form = new string[MaxNpc], Who = new string[MaxNpc];
            public readonly bool[] Flip = new bool[MaxNpc], UseFit = new bool[MaxNpc], Player = new bool[MaxNpc];
            public readonly sbyte[] OHead = new sbyte[MaxNpc], OHeadX = new sbyte[MaxNpc], OBody = new sbyte[MaxNpc],
                                    OHand = new sbyte[MaxNpc], OFeet = new sbyte[MaxNpc];
            public readonly byte[] Spr = new byte[MaxNpc * MaxLayer];
            public readonly bool[] Mir = new bool[MaxNpc * MaxLayer];
            public readonly Color32[] Tint = new Color32[MaxNpc * MaxLayer];
            public void Clear()
            {
                Count = 0; LayerCount = 0;
                Array.Clear(Tile, 0, Tile.Length); Array.Clear(Form, 0, Form.Length); Array.Clear(Who, 0, Who.Length);
            }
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

        static bool registeredUi;
        static int nextRead, nextScan;
        static bool optNpc, optPlayer, bqStep, bqKnown, bqActive;
        static string lastZone;
        static readonly List<BodyPart> parts = new List<BodyPart>(32);
        static readonly GameObject[] seenItem = new GameObject[24];
        static readonly int[] seenHands = new int[24];
        static readonly Dictionary<string, byte> spriteOf = new Dictionary<string, byte>(512, StringComparer.Ordinal);
        // per-figure scratch, indexed by draw rank
        static readonly byte[] rankSpr = new byte[MaxLayer];
        static readonly Color32[] rankTint = new Color32[MaxLayer];
        static readonly HashSet<string> humanoidAnatomies = new HashSet<string>(StringComparer.Ordinal)
            { "Humanoid", "TailedBiped", "HumanoidRobot", "WoodenHumanoid", "HumanoidWithHandsFace" };   // Base/Bodies.xml

        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                Failed = false; Dressed = 0; Layers = 0; Candidates = 0; FormsDressed = 0; Fallbacks = 0; PlayerDressed = false; Note = "";
                nextRead = 0; nextScan = 0; bqKnown = false; lastZone = null; spriteOf.Clear();
                QxvGearData.Reset();
                QxvDlc.Reset();
                lock (Gate) { work.Clear(); ready.Clear(); front.Clear(); fresh = true; publishedNonEmpty = false; }
                AppDomain.CurrentDomain.SetData(OwnerKey, Token);
                XRLCore.RegisterAfterRenderCallback(AfterRender);   // the game empties its list just before every start-up (ModManager.ResetModSensitiveStaticCaches)
                GameManager gm = GameManager.Instance;
                if (gm != null && !registeredUi) { registeredUi = true; gm.uiQueue.queueTask(QxvGearView.Ensure); }
            }
            catch (Exception x)
            {
                Failed = true;
                MetricsManager.LogInfo("QXV gear: init failed, equipment overlay off: " + x.Message);
            }
        }

        static bool IsYes(string v) { return string.Equals(v, "Yes", StringComparison.OrdinalIgnoreCase); }

        // Either overlay option on (the view's switch).
        internal static bool ReadOption()
        {
            try { return IsYes(XRL.UI.Options.GetOption(OptionGear, "No")) || IsYes(XRL.UI.Options.GetOption(OptionPlayerGear, "No")); }
            catch (Exception) { return false; }
        }

        static void ReadOptions()
        {
            try
            {
                optNpc = IsYes(XRL.UI.Options.GetOption(OptionGear, "No"));
                optPlayer = IsYes(XRL.UI.Options.GetOption(OptionPlayerGear, "No"));
            }
            catch (Exception) { optNpc = false; optPlayer = false; }
            NpcOn = optNpc; PlayerOn = optPlayer;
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
            work.Clear(); Publish(); publishedNonEmpty = false; Dressed = 0; Layers = 0; PlayerDressed = false;
        }

        // Game thread, after Zone.Render and before the buffer is drawn.
        static void AfterRender(XRLCore core, ScreenBuffer buf)
        {
            if (Failed || !ReferenceEquals(AppDomain.CurrentDomain.GetData(OwnerKey), Token)) return;
            try
            {
                int now = Environment.TickCount;
                if (unchecked(now - nextRead) >= 0) { ReadOptions(); nextRead = unchecked(now + 250); }
                if ((!optNpc && !optPlayer) || bqStep) { Running = false; PublishEmpty(); return; }
                if (!registeredUi && GameManager.Instance != null) { registeredUi = true; GameManager.Instance.uiQueue.queueTask(QxvGearView.Ensure); }
                Zone z = core?.Game?.ZoneManager?.ActiveZone;
                ConsoleChar[,] b = buf?.Buffer;
                if (z == null || b == null) { PublishEmpty(); return; }
                string zid = z.ZoneID;
                bool zoneChanged = !string.Equals(zid, lastZone, StringComparison.Ordinal);
                if (!zoneChanged && unchecked(now - nextScan) < 0) return;       // at most ~33 scans per second
                nextScan = unchecked(now + 30); lastZone = zid;
                QxvGearData.EnsureLoaded();                                      // once (file read on the first scan)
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
            int dressed = 0, cand = 0, forms = 0;
            bool playerDressed = false;
            if (!z.IsWorldMap())
            {
                int w = Math.Min(Math.Min(80, z.Width), b.GetLength(0)), h = Math.Min(Math.Min(25, z.Height), b.GetLength(1));
                GameObject pl = The.Player;
                Cell pc = pl?.CurrentCell;
                int px = -1, py = -1;
                if (pc != null && ReferenceEquals(pc.ParentZone, z)) { px = pc.X; py = pc.Y; }
                // The player first, so MaxNpc never crowds the player out.
                if (optPlayer && px >= 0 && px < w && py >= 0 && py < h)
                {
                    int r = Consider(z, b, px, py, f, true);
                    if (r > 0) { cand++; if (r > 1) { dressed++; playerDressed = true; if (f.Form[f.Count - 1] != null) forms++; } }
                }
                if (optNpc)
                {
                    for (int x = 0; x < w && f.Count < MaxNpc; x++)
                    {
                        for (int y = 0; y < h && f.Count < MaxNpc; y++)
                        {
                            if (x == px && y == py) continue;
                            int r = Consider(z, b, x, y, f, false);
                            if (r > 0) { cand++; if (r > 1) { dressed++; if (f.Form[f.Count - 1] != null) forms++; } }
                        }
                    }
                }
            }
            Dressed = dressed; Layers = f.LayerCount; Candidates = cand; FormsDressed = forms; PlayerDressed = playerDressed;
        }

        // 0 = no candidate, 1 = candidate not dressed, 2 = dressed (one entry appended to f).
        static int Consider(Zone z, ConsoleChar[,] b, int x, int y, Frame f, bool playerCell)
        {
            if (!z.GetExplored(x, y) || !z.GetVisibility(x, y)) return 0;
            if (!playerCell && (int)z.GetLight(x, y) <= 1) return 0;
            ConsoleChar ch = b[x, y];
            if (ch == null || ch._Char != '\0' || ch._Tile == null) return 0;
            Cell c = z.GetCell(x, y);
            if (c == null) return 0;
            int n = c.Objects.Count;
            if (n == 0) return 0;
            GameObject[] arr = c.Objects.GetArray();
            GameObject top = null;
            int best = int.MinValue;
            for (int i = 0; i < n; i++)
            {
                GameObject o = arr[i];
                Render r = o?.Render;
                if (r == null || r.Never || !(r.Visible || (playerCell && o.IsPlayer()))) continue;
                if (r.RenderLayer >= best) { best = r.RenderLayer; top = o; }
            }
            if (top == null || top.Brain == null || top.Body == null) return 0;
            if (top.IsPlayer() != playerCell) return 0;
            return Dress(top, ch, x, y, f, playerCell) ? 2 : 1;
        }

        // ---- overlay class of an item ---------------------------------------------------------------------------
        static byte SpriteOfItem(GameObject e)
        {
            string bp = e.Blueprint ?? "";
            byte s;
            if (spriteOf.TryGetValue(bp, out s)) return s;
            s = QxvGearData.ClassOf(bp);
            if (s == QxvGearData.Unknown && QxvDlc.Owns(bp, e.Render?.Tile)) s = SNone;   // DLC items: never drawn
            else if (s == QxvGearData.NotDrawn) s = SNone;
            else if (s == QxvGearData.Unknown) { s = Classify(e); Fallbacks++; }
            if (spriteOf.Count >= 2048) spriteOf.Clear();
            spriteOf[bp] = s;
            return s;
        }

        // Part-based fallback for blueprints outside the index (other mods): the v0.5.6 rules, refined by slot.
        static byte Classify(GameObject e)
        {
            Shield sh = e.GetPart<Shield>();
            if (sh != null) return sh.AV >= 3 ? SShieldHeavy : SShield;
            Armor ar = e.GetPart<Armor>();
            if (ar != null)
            {
                int av = ar.AV, dv = ar.DV;
                switch (ar.WornOn)
                {
                    case "Body": return (av >= 4 || (av >= 3 && dv < 0)) ? SLamellar : SRobe;
                    case "Head": return (av >= 2 || dv < 0) ? SHelm : SHood;
                    case "Face": return SMask;
                    case "Back": return SCloak;
                    case "Feet": return SBoots;
                    case "Hands": return SGloves;
                    case "Arm": return SBracer;
                    case "Floating Nearby": return SFloating;
                }
            }
            MissileWeapon mw = e.GetPart<MissileWeapon>();
            if (mw != null)
            {
                if (e.HasTag("Bow")) return SBow;
                string sk = mw.Skill ?? "";
                if (sk == "Pistol") return SGunPistol;
                if (sk == "HeavyWeapons") return SGunHeavy;
                return SGun;
            }
            MeleeWeapon me = e.GetPart<MeleeWeapon>();
            if (me != null)
            {
                bool two = e.UsesTwoSlots;
                switch (me.Skill ?? "")
                {
                    case "LongBlades": return two ? SBladeGreat : SBlade;
                    case "ShortBlades": return SDagger;
                    case "Axe": return two ? SAxeGreat : SAxe;
                    case "Cudgel": return two ? SHammerGreat : SBlunt;
                    case "Whip": case "Chain": return SWhip;
                }
                return two ? SPolearm : SBlunt;
            }
            return SNone;
        }

        // An item the player does not understand shows only its general class (energy guns look like mundane ones).
        static byte Disguise(byte s, GameObject e)
        {
            if (s != SGunLongEnergy && s != SGunPistolEnergy) return s;
            Examiner ex = e.GetPart<Examiner>();
            if (ex == null || ex.EpistemicStatus == 2) return s;
            return s == SGunLongEnergy ? SGunLong : SGunPistol;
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

        static bool Dress(GameObject o, ConsoleChar ch, int x, int y, Frame f, bool isPlayer)
        {
            string tile = ch._Tile;
            QxvFormPlan plan = null;
            int mask;
            // v0.8.0: the figures of Human Cultivators (one per origin) are people, measured like any other figure (Fit), not Monster forms.
            if (tile.StartsWith("QEB/", StringComparison.OrdinalIgnoreCase) && !tile.StartsWith("QEB/Cultivation/cv_", StringComparison.OrdinalIgnoreCase))
            {
                // Monster forms and the living-world Monsters: only what the form's body plan allows.
                plan = QxvGearData.FormOf(tile);
                if (plan == null || plan.Mask == 0) return false;
                mask = plan.Mask;
            }
            else
            {
                if (QxvDlc.Owns(o.Blueprint, tile)) return false;              // DLC figures keep their native look
                if (o.HasPart("QebEvolutionPart")) return false;
                string geno = o.GetGenotype();
                if (geno != null && (string.Equals(geno, "Monster", StringComparison.OrdinalIgnoreCase)
                                     || string.Equals(geno, "qeb.genotype.monster", StringComparison.OrdinalIgnoreCase))) return false;
                mask = QxvGearData.GAll;
            }
            Body body = o.Body;
            if (body.GetBody() == null) return false;
            parts.Clear();
            body.GetParts(parts);
            if (plan == null)
            {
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
                bool humanoid = foot == 0 && ((heads > 0 && arms > 0 && hands > 0 && feet > 0)
                                              || (humanoidAnatomies.Contains(body.Anatomy ?? "") && (heads > 0 || feet > 0)));
                if (!humanoid) return false;                                    // humanoid figures only
            }

            for (int r = 0; r < MaxLayer; r++) rankSpr[r] = SNone;
            int seen = 0;
            GameObject main = null, off = null, ranged = null;
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPart p = parts[i];
                GameObject e = p?.Equipped;
                if (e == null || ReferenceEquals(e, p.DefaultBehavior) || e.IsNatural()) continue;
                string t = p.Type;
                if (t == "Thrown Weapon") continue;                             // carried for throwing, not shown
                int dup = -1;
                for (int j = 0; j < seen; j++) if (ReferenceEquals(seenItem[j], e)) { dup = j; break; }
                if (dup >= 0) { if (t == "Hand") seenHands[dup]++; continue; }
                if (seen < seenItem.Length) { seenItem[seen] = e; seenHands[seen] = t == "Hand" ? 1 : 0; seen++; }
                byte s = SpriteOfItem(e);
                if (s == SNone) continue;
                int g = GroupOf[s];
                if (g == QxvGearData.GMain)
                {
                    if (t == "Hand")
                    {
                        if (p.Primary && main == null) main = e;
                        else if (off == null) off = e;
                        else if (main == null) main = e;
                    }
                    else if (t == "Missile Weapon" && ranged == null) ranged = e;
                    continue;                                                   // weapons on other parts are not drawn
                }
                if ((mask & g) == 0) continue;                                  // the body plan does not show this slot
                Put(RankOf[s], Disguise(s, e), e);
            }
            for (int j = 0; j < seen; j++) seenItem[j] = null;
            bool mainTwo = main != null && (main.UsesTwoSlots || HandsOf(main) >= 2);
            if (main == null && off != null) { main = off; off = null; mainTwo = main.UsesTwoSlots; }
            if (ReferenceEquals(off, main)) off = null;
            if (main == null && ranged != null) { main = ranged; ranged = null; }
            if (main != null && (mask & QxvGearData.GMain) != 0) Put(RMain, Disguise(SpriteOfItem(main), main), main);
            if (rankSpr[RShield] == SNone && !mainTwo && (mask & QxvGearData.GOff) != 0)
            {
                GameObject second = off ?? ranged;
                if (second != null) Put(ROff, Disguise(SpriteOfItem(second), second), second);
            }

            int first = f.LayerCount, nLayers = 0;
            for (int r = 0; r < MaxLayer; r++)
            {
                if (rankSpr[r] == SNone) continue;
                int at = first + nLayers;
                f.Spr[at] = rankSpr[r];
                f.Mir[at] = r == ROff;                   // off-hand weapon: the main-hand sprite mirrored
                f.Tint[at] = rankTint[r];
                nLayers++;
            }
            if (nLayers == 0) return false;
            int i2 = f.Count++;
            f.X[i2] = x; f.Y[i2] = y; f.Tile[i2] = tile; f.Flip[i2] = ch.HFlip; f.First[i2] = first; f.N[i2] = nLayers;
            f.Player[i2] = isPlayer; f.Who[i2] = o.Blueprint;
            if (plan != null)
            {
                f.UseFit[i2] = false; f.Form[i2] = plan.Form;
                f.OHead[i2] = plan.Head; f.OHeadX[i2] = plan.HeadX; f.OBody[i2] = plan.Body; f.OHand[i2] = plan.Hand; f.OFeet[i2] = plan.Feet;
            }
            else
            {
                f.UseFit[i2] = true; f.Form[i2] = null;
                f.OHead[i2] = 0; f.OHeadX[i2] = 0; f.OBody[i2] = 0; f.OHand[i2] = 0; f.OFeet[i2] = 0;
            }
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

        // TEST/diagnostics: the overlay layers last published for map cell (x, y) ("" when none). Any thread.
        public static string Describe(int x, int y)
        {
            lock (Gate)
            {
                Frame f = fresh ? ready : front;
                for (int i = 0; i < f.Count; i++)
                {
                    if (f.X[i] != x || f.Y[i] != y) continue;
                    System.Text.StringBuilder sb = new System.Text.StringBuilder(160);
                    sb.Append(f.Player[i] ? "player " : "npc ").Append(f.Who[i]).Append(" tile=").Append(f.Tile[i])
                      .Append(" form=").Append(f.Form[i] ?? "-").Append(" flip=").Append(f.Flip[i])
                      .Append(f.UseFit[i] ? " offsets=fit" : " offsets=" + f.OHead[i] + "/" + f.OHeadX[i] + "/" + f.OBody[i] + "/" + f.OHand[i] + "/" + f.OFeet[i])
                      .Append(" layers=");
                    for (int j = 0; j < f.N[i]; j++)
                    {
                        int at = f.First[i] + j;
                        int s = f.Spr[at];
                        if (j > 0) sb.Append(',');
                        sb.Append(s < Sprites.Length ? Sprites[s] : "?" + s);
                        if (f.Mir[at]) sb.Append("(off)");
                    }
                    return sb.ToString();
                }
            }
            return "";
        }

        // TEST/diagnostics: overlay class that a blueprint resolves to (index, fallback or "-"); game thread for live objects.
        public static string ClassName(string blueprint)
        {
            QxvGearData.EnsureLoaded();
            byte s = QxvGearData.ClassOf(blueprint);
            if (s == QxvGearData.NotDrawn) return "-";
            if (s == QxvGearData.Unknown) return "fallback";
            return s < Sprites.Length ? Sprites[s] : "?";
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
                    if (!ReferenceEquals(t, f.Tile[i]) && !string.Equals(t, f.Tile[i], StringComparison.Ordinal)) continue;   // figure no longer drawn there
                    ex3DSprite2 s = cells[x, y];
                    if (ReferenceEquals(s, null)) continue;
                    Vector3 c = s.transform.position;
                    float z = c.z - ZOffset;
                    // Offsets in 24-row units = world units (a cell is 16x24 world units): measured on the displayed
                    // texture (Fit) for ordinary figures, from the form's body-plan row for Monster forms.
                    float oHead, oHeadX, oBody, oHand, oFeet;
                    if (f.UseFit[i]) { Vector4 fit = Fit(s.textureInfo); oHead = fit.x; oFeet = fit.y; oBody = fit.z; oHand = fit.w; oHeadX = 0f; }
                    else { oHead = f.OHead[i]; oHeadX = f.Flip[i] ? -f.OHeadX[i] : f.OHeadX[i]; oBody = f.OBody[i]; oHand = f.OHand[i]; oFeet = f.OFeet[i]; }
                    if (c.x - 11f < minX) minX = c.x - 11f; if (c.x + 11f > maxX) maxX = c.x + 11f;
                    if (c.y - 18f < minY) minY = c.y - 18f; if (c.y + 18f > maxY) maxY = c.y + 18f;
                    if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
                    for (int j = 0; j < f.N[i]; j++)
                    {
                        int at = f.First[i] + j;
                        int k = f.Spr[at];
                        if (k >= u0.Length) continue;
                        bool mir = f.Mir[at] ^ f.Flip[i];
                        float a = mir ? u1[k] : u0[k], b = mir ? u0[k] : u1[k];
                        float cx = c.x, cy = c.y;
                        switch (QxvGear.AnchorOf[k])
                        {
                            case QxvGear.AHead: cy -= oHead; cx += oHeadX; break;     // head pieces follow a lower/offset head
                            case QxvGear.AFloat: cy -= oHead; break;
                            case QxvGear.ABody: cy -= oBody; break;
                            case QxvGear.AHand: cy -= oHand; break;
                            case QxvGear.AFeet: cy += oFeet; break;                   // boots follow raised feet
                        }
                        int v = verts.Count;
                        verts.Add(new Vector3(cx - 8f, cy - 12f, z)); uvs.Add(new Vector2(a, v0));
                        verts.Add(new Vector3(cx - 8f, cy + 12f, z)); uvs.Add(new Vector2(a, v1));
                        verts.Add(new Vector3(cx + 8f, cy + 12f, z)); uvs.Add(new Vector2(b, v1));
                        verts.Add(new Vector3(cx + 8f, cy - 12f, z)); uvs.Add(new Vector2(b, v0));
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
        // v0.6.1: z = torso pieces (row 12), w = hand-held items and gloves (row 16.5), interpolated linearly between the
        // head offset (row 4) and the feet offset (row 21.5); 0 whenever x and y are 0 (scripts/v061/gear/gearlib.py fit_rows).
        readonly Dictionary<exTextureInfo, Vector4> fitOf = new Dictionary<exTextureInfo, Vector4>(256);
        public static int FitShifted, FitMeasured;

        Vector4 Fit(exTextureInfo t)
        {
            Vector4 r;
            if (ReferenceEquals(t, null)) return Vector4.zero;
            if (fitOf.TryGetValue(t, out r)) return r;
            r = Vector4.zero;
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
                        if (r.x != 0f || r.y != 0f)
                        {
                            float lo = -r.y;
                            r.z = Mathf.Round(r.x + (lo - r.x) * (8f / 17.5f));
                            r.w = Mathf.Round(r.x + (lo - r.x) * (12.5f / 17.5f));
                        }
                        FitMeasured++;
                        if (r.x != 0f || r.y != 0f) FitShifted++;
                    }
                }
            }
            catch (Exception) { r = Vector4.zero; }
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
            MetricsManager.LogInfo("QXV gear: equipment overlay on (" + Shader + ", queue " + mat.renderQueue + ", " + QxvGear.Sprites.Length + " sprites" + (atlasHd != null ? ", HD" : "") + ").");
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
