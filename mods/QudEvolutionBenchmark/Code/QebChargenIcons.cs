// v0.6.0 Workstream A - Monster character creation: readable species icons (no Harmony, no saved state, UI thread only).
//
// WHY (VERIFIED_LOCAL, decompile of 2.0.211.58):
//   QudSubtypeModule.choiceFromSubtype gives every species icon IconForegroundColor = The.Color.Gray (palette 'y',
//   #B1C9C3) and IconDetailColor = the subtype's DetailColor; TitledBigIconButton.setData copies them into the icon's
//   Qud.UI.ImageTinyFrame (selectedForegroundColor / selectedDetailColor); while not highlighted the frame uses its
//   prefab colours unselectedForegroundColor / unselectedDetailColor; the title text takes the border colour
//   (selectedBorderColor Yellow, unselectedBorderColor Black = palette 'K' #155352 unless chosen). The Monster tiles are
//   drawn mostly in the foreground colour, so all 22 species showed as grey silhouettes with dark-teal names.
// WHAT: while a character-creation screen is open, every ImageTinyFrame whose sprite is the tile of one of THIS mod's
//   subtypes (Subtypes.xml tiles under "QEB/") is given the colours the creature really has in play: foreground from
//   its body blueprint's Render ColorString (what QudGameBootModule gives the player), detail from the subtype; the
//   un-highlighted icon uses the same colours at 75 % brightness, and its name/border a readable grey ('y') instead of
//   'K'. The highlighted (selected) border/name stay the game's Yellow. Base-game subtypes and every other frame are
//   never touched. The build summary (QudBuildSummaryModule.GetSummaryBlock: foreground "Y" white unless a module answers
//   BootPlayerTileForeground, which QudSubtypeModule does not) showed the chosen Monster as a white silhouette: its
//   SummaryBlockControl icon gets the body's foreground colour too (only while the chosen subtype is one of ours and the
//   icon still has the game's white foreground and the subtype's detail colour). Amber/Game default themes: tile images use the game's UI Tile Material, which neither theme
//   recolours; the grey border is themed like any other chrome colour.
// COST: v0.6.0 A2 - the builder is found with GameManager.Instance.GetComponent<EmbarkBuilder>() every 0.5 s (EmbarkBuilder.Begin
//   adds it to the GameManager object and exitWithInfo/exitWithoutInfo destroy it: VERIFIED_LOCAL XRL.CharacterBuilds/EmbarkBuilder.cs),
//   not a scene-wide FindObjectOfType; in play this is one GetComponent call per 0.5 s. The frame scan (every 10 frames)
//   runs only while the builder exists, i.e. on the character-creation screens (species grid, breadcrumbs, genotype grid,
//   build library and summary all use ImageTinyFrame/SummaryBlockControl and are covered by the same sprite match).
//   Frames that do not colour by selection (colorBasedOnSelection false) get their ThreeColor set directly.
// Symbols: XRL.SubtypeFactory.Subtypes, SubtypeEntry.Tile/DetailColor/BodyObject, GameObjectFactory.Factory.Blueprints,
//   GameObjectBlueprint.GetPartParameter<string>("Render","ColorString"), Kobold.SpriteManager.GetUnitySprite(string),
//   ConsoleLib.Console.ColorUtility.ColorMap, Qud.UI.ImageTinyFrame (sprite, selected*/unselected* colours, Sync(bool)),
//   XRL.CharacterBuilds.EmbarkBuilder, XRL.HasModSensitiveStaticCache / ModSensitiveCacheInit, GameManager.uiQueue.
using System;
using System.Collections.Generic;
using UnityEngine;
using XRL;
using XRL.World;
using GameObject = UnityEngine.GameObject;

namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebChargenIconsBoot
    {
        [ModSensitiveCacheInit]
        public static void Init()
        {
            try { GameManager gm = GameManager.Instance; if (gm != null) gm.uiQueue.queueTask(QebChargenIcons.Ensure); }
            catch (Exception x) { MetricsManager.LogWarning("QEB chargen icons: boot failed; native icons kept: " + x.Message); }
        }
    }

    public sealed class QebChargenIcons : MonoBehaviour
    {
        static QebChargenIcons instance;
        public static int Frames, Applied, Faults;      // diagnostics (tests)
        public static bool Failed;
        static readonly Color Name = new Color(0.694f, 0.788f, 0.765f, 1f);   // palette 'y' #B1C9C3

        struct Pair { public Color Fg, Det; }
        Dictionary<Sprite, Pair> bySprite;
        Dictionary<string, Pair> byName;                // subtype name -> colours
        float nextFind; bool builder; int frame;
        XRL.CharacterBuilds.EmbarkBuilder builderObj;

        public static void Ensure()
        {
            try
            {
                if (instance != null) { instance.bySprite = null; return; }
                GameObject old = GameObject.Find("QEB Chargen Icons");
                if (old != null) Destroy(old);
                GameObject go = new GameObject("QEB Chargen Icons");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<QebChargenIcons>();
            }
            catch (Exception x) { Failed = true; MetricsManager.LogWarning("QEB chargen icons: attach failed: " + x.Message); }
        }

        static Color Col(char c, Color fallback)
        {
            Color v; return ConsoleLib.Console.ColorUtility.ColorMap.TryGetValue(c, out v) ? v : fallback;
        }

        void Build()
        {
            bySprite = new Dictionary<Sprite, Pair>();
            byName = new Dictionary<string, Pair>(StringComparer.Ordinal);
            foreach (SubtypeEntry st in SubtypeFactory.Subtypes)
            {
                if (st == null || string.IsNullOrEmpty(st.Tile) || st.Tile.IndexOf("QEB/", StringComparison.OrdinalIgnoreCase) < 0) continue;
                string cs = null;
                GameObjectBlueprint bp;
                if (!string.IsNullOrEmpty(st.BodyObject) && GameObjectFactory.Factory.Blueprints.TryGetValue(st.BodyObject, out bp))
                    cs = bp.GetPartParameter<string>("Render", "ColorString");
                int at = cs != null ? cs.LastIndexOf('&') : -1;
                Color fg = Col(at >= 0 && at + 1 < cs.Length ? cs[at + 1] : 'y', Name);
                Color det = Col(string.IsNullOrEmpty(st.DetailColor) ? 'Y' : st.DetailColor[0], Color.white);
                Sprite s = Kobold.SpriteManager.GetUnitySprite(st.Tile);
                if (s != null) bySprite[s] = new Pair { Fg = fg, Det = det };
                if (st.Name != null) byName[st.Name] = new Pair { Fg = fg, Det = det };
            }
        }

        void LateUpdate()
        {
            if (Failed) return;
            try
            {
                float now = Time.unscaledTime;
                if (now >= nextFind)
                {
                    nextFind = now + 0.5f;
                    GameManager gm = GameManager.Instance;
                    builderObj = gm != null ? gm.GetComponent<XRL.CharacterBuilds.EmbarkBuilder>() : null;
                    builder = builderObj != null;
                }
                if (!builder || (frame++ % 10) != 0) return;
                if (bySprite == null) Build();
                if (bySprite.Count == 0) return;
                int n = 0;
                foreach (Qud.UI.ImageTinyFrame f in FindObjectsByType<Qud.UI.ImageTinyFrame>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    Pair p;
                    if (f == null || f.sprite == null || !bySprite.TryGetValue(f.sprite, out p)) continue;
                    n++;
                    Color uf = Dim(p.Fg), ud = Dim(p.Det);
                    bool chosen = f.unselectedBorderColor == ConsoleLib.Console.ColorUtility.Colors.Cyan;
                    if (!f.colorBasedOnSelection)
                    {
                        // A frame that does not switch colours by selection keeps whatever its ThreeColor holds: set it directly.
                        if (f.useThreeColor && f.ThreeColor != null && (f.ThreeColor.Foreground != p.Fg || f.ThreeColor.Detail != p.Det))
                        { f.ThreeColor.SetColors(p.Fg, p.Det, Color.clear); Applied++; }
                        continue;
                    }
                    if (f.selectedForegroundColor == p.Fg && f.selectedDetailColor == p.Det && f.unselectedForegroundColor == uf && f.unselectedDetailColor == ud
                        && (chosen || f.unselectedBorderColor == Name)) continue;
                    f.selectedForegroundColor = p.Fg; f.selectedDetailColor = p.Det;
                    f.unselectedForegroundColor = uf; f.unselectedDetailColor = ud;
                    if (!chosen) f.unselectedBorderColor = Name;
                    f.Sync(true);
                    Applied++;
                }
                Frames = n;
                Summary();
            }
            catch (Exception x)
            {
                Failed = true; Faults++;
                MetricsManager.LogWarning("QEB chargen icons: disabled after an error; native icons kept: " + x);
            }
        }

        // Build summary: the chosen Monster in its own foreground colour instead of the game's white.
        void Summary()
        {
            var sub = builderObj != null ? builderObj.GetModule<XRL.CharacterBuilds.Qud.QudSubtypeModule>() : null;
            string name = sub != null && sub.data != null ? sub.data.Subtype : null;
            Pair p;
            if (name == null || !byName.TryGetValue(name, out p)) return;
            foreach (XRL.UI.Framework.SummaryBlockControl b in FindObjectsByType<XRL.UI.Framework.SummaryBlockControl>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                UIThreeColorProperties u = b != null ? b.image : null;
                if (u == null || !u.isActiveAndEnabled) continue;
                if (u.Foreground == ConsoleLib.Console.ColorUtility.Colors.White && u.Detail == p.Det) { u.Foreground = p.Fg; Applied++; }
            }
        }

        static Color Dim(Color c) { return new Color(c.r * 0.75f, c.g * 0.75f, c.b * 0.75f, c.a); }

        void OnDestroy() { if (ReferenceEquals(instance, this)) instance = null; }
    }
}
