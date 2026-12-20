// v0.9.0 Human Cultivation Foundations - the Cultivation screen.
//
// A menu of the game's own popups (Popup.PickOption / Show / ShowYesNo), exactly as the v0.7.0 Cultivation Economy menu: keyboard, mouse and
// gamepad navigation, scrolling and Escape are the engine's. Opened with the command QebCvOpen (Alt+C) or from the inventory/status screen
// ("Cultivation" next to "Monster Evolution"). Every entry does something: Cultivate (starts the absorption action), Attempt breakthrough
// (checks, then the roll), Realm ladder (all 28 stages with their multipliers, needs and your position), Scripture (yours, carried books,
// the catalogue with where each is obtained). Techniques, body and artifact pages are NOT shown: they do not exist yet.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ConsoleLib.Console;
using Qud.UI;
using QudEvolutionBenchmark;
using XRL;
using XRL.UI;
using XRL.UI.Framework;
using XRL.World;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static class QebCvUi
    {
        public static string KeyHint()
        {
            try { string d = ControlManager.getCommandInputDescription(QebCv.OpenCommand, false); if (!string.IsNullOrEmpty(d)) return d; } catch (Exception) { }
            return "Alt+C";
        }

        static string Bar(double v, double max, int w = 24)
        {
            int n = max <= 0 ? 0 : (int)Math.Round(w * Math.Min(1.0, v / max));
            return "{{g|" + new string('=', n) + "}}{{K|" + new string('-', w - n) + "}}";
        }
        static string N(double v) { return ((long)Math.Round(v)).ToString("N0"); }
        static string X(double v) { return v >= 100 ? v.ToString("N0") : v >= 10 ? v.ToString("0.#") : v.ToString("0.###"); }

        public static IRenderable RealmIcon(int major)
        {
            var r = QebCv.Model.Realms[Math.Max(0, Math.Min(major, QebCv.Model.Realms.Count - 1))];
            return new Renderable("QEB/Cultivation/realm_" + r.Glyph + ".png", " ", "&y", null, 'W');
        }

        static IRenderable Tile(string name) { return new Renderable("QEB/Cultivation/" + name + ".png", " ", "&y", null, 'W'); }

        /// <summary>A one-button popup with an icon (the game's Show has none).</summary>
        public static void Notice(string title, string text, string tile)
        {
            Popup.PickOption(title, text, Options: new List<string> { "Continue" }, IntroIcon: Tile(tile), AllowEscape: true, RespectOptionNewlines: true);
        }

        public static string Status(QebCultivation cv)
        {
            var M = QebCv.Model; var R = QebCv.R; var sc = cv.ScriptureDef; var t = cv.TalentDef; var m = cv.Multipliers();
            double env = cv.EnvMult(), cap = cv.Capacity(), need = cv.Need(), cost = cv.Cost();
            double abs = QebCvMath.AbsorbRate(R, cv.Stage) * m.Absorb * env, refine = QebCvMath.RefineRate(R, cv.Stage) * m.Refine;
            var sb = new StringBuilder();
            sb.Append("{{W|" + cv.StageName + "}}   (stage " + (cv.Stage + 1) + " of 28, major realm " + (cv.Major + 1) + " of 7)\n");
            sb.Append("Talent: {{W|" + t.Name + "}}   Scripture: {{W|" + (sc == null ? "none (bare breathing)" : sc.Name) + "}}");
            if (sc != null) sb.Append("\n  " + M.Grades[sc.Grade].Name + ", " + M.Qualities[Math.Max(0, Math.Min(cv.Quality, M.Qualities.Count - 1))].Name + " quality, element " + sc.Element + ", " + M.Specs[sc.Spec].Label);
            sb.Append("\n\nProgress          " + Bar(cv.Progress, need) + "  " + N(cv.Progress) + " / " + N(need));
            sb.Append("\nSpiritual energy  " + Bar(cv.SE, cap) + "  " + N(cv.SE) + " / " + N(cap));
            if (cv.Boost > 0) sb.Append("\n{{C|Spirit stone: " + cv.Boost + " turns of doubled absorption left.}}");
            sb.Append("\n\nAbsorbing " + X(abs) + " Qi per turn here (place x" + X(env) + "); refining up to " + X(refine) + " per turn at " + X(m.Refine / Math.Max(0.0001, m.Spec.Refine)) + " efficiency.");
            if (QebCvMath.StrainEff(R, cv.Strain) < 1.0) sb.Append("\n{{r|You are fatigued from long cultivation (x" + X(QebCvMath.StrainEff(R, cv.Strain)) + "). Rest and it passes.}}");
            double go = cv.OffenceG(), gd = cv.DefenceG();
            sb.Append("\n\nPower: against an ordinary creature your blows land x" + X(go) + " as hard, and its blows land x" + X(QebCvMath.Ratio(R, 1.0, gd)) + " as hard.");
            int rp = M.Realms[cv.Major].ResistPct; if (rp > 0) sb.Append("\nYour Qi turns aside " + rp + "% of afflictions and incapacitating effects.");
            sb.Append("\n\n");
            if (cv.Stage >= QebCvMath.LastStage) sb.Append("{{Y|You have reached the Peak of Mahayana.}} No stage lies beyond it.");
            else
            {
                string next = QebCvMath.StageName(cv.Stage + 1);
                sb.Append("Next: {{W|" + next + "}}  needs Progress " + N(need) + ", spiritual energy " + N(cost) + (cv.LevelRequired() > 0 ? ", character level " + cv.LevelRequired() : "") + ".  Success " + cv.ChancePct() + "%.");
                string b = cv.BreakBlock(); sb.Append(b == null ? "\n{{G|You can attempt it now.}}" : "\n{{y|" + b + "}}");
            }
            return sb.ToString();
        }

        public static void Open(QebCultivation cv)
        {
            if (cv == null) return;
            int last = 0;
            while (true)
            {
                var opts = new List<string>(); var keys = new List<char>();
                opts.Add("{{W|Cultivate}}\n{{y|Absorb Qi for up to 500 turns (stops when a hostile appears, you are hurt, or you are ready to break through).}}"); keys.Add('c');
                opts.Add("{{W|Attempt breakthrough}}\n{{y|Spend spiritual energy to enter the next stage.}}"); keys.Add('b');
                opts.Add("{{W|Realm ladder}}\n{{y|All 28 stages: power, cost and where you stand.}}"); keys.Add('r');
                opts.Add("{{W|Scripture}}\n{{y|Your scripture, the books you carry, and the catalogue.}}"); keys.Add('s');
                opts.Add("{{W|How cultivation works}}"); keys.Add('h');
                var icons = new List<IRenderable> { Tile("fx_absorb"), Tile("fx_breakthrough"), RealmIcon(Math.Min(cv.Major + 1, 6)), Tile(cv.ScriptureDef == null ? "skill_qi" : "scr_" + cv.ScriptureDef.Id), Tile("skill_cultivation") };
                int pick = Popup.PickOption("Cultivation", Status(cv), Options: opts, Hotkeys: keys, Icons: icons, IntroIcon: RealmIcon(cv.Major), AllowEscape: true, RespectOptionNewlines: true, DefaultSelected: last, MaxWidth: 90);
                if (pick < 0) return;
                last = pick;
                switch (pick)
                {
                    case 0: cv.StartCultivating(); return;
                    case 1: Breakthrough(cv); break;
                    case 2: Ladder(cv); break;
                    case 3: Scriptures(cv); break;
                    case 4: Help(); break;
                }
            }
        }

        static void Breakthrough(QebCultivation cv)
        {
            string b = cv.BreakBlock();
            if (b != null) { Popup.ShowFail(b); return; }
            string to = QebCvMath.StageName(cv.Stage + 1); bool major = QebCvMath.IsMajorStep(cv.Stage);
            string q = "Attempt to break through to {{W|" + to + "}}?\n\nCost: " + N(cv.Cost()) + " spiritual energy (paid even if you fail).\nSuccess: " + cv.ChancePct() + "%."
                + (major ? "\nIf it fails: you lose a quarter of your Progress, are injured (never fatally), and must rest " + QebCv.R.FailLockoutTurns + " turns." : "\nA breakthrough inside a realm cannot fail.")
                + "\nYour level, skills and equipment are not changed.";
            if (Popup.ShowYesNo(q) != DialogResult.Yes) return;
            string text; bool ok = cv.TryBreakthrough(out text);
            if (ok && major) Notice("Breakthrough", text + "\n\nYou have entered the {{W|" + QebCv.Model.Realms[cv.Major].Name + "}} realm. Your blows land x" + X(cv.OffenceG()) + " as hard on ordinary creatures.", "fx_breakthrough");
            else if (ok) Notice("Breakthrough", text, "fx_breakthrough");
            else Notice("Breakthrough failed", text, "fx_absorb");
        }

        static void Ladder(QebCultivation cv)
        {
            var M = QebCv.Model; var R = QebCv.R; var sb = new StringBuilder();
            sb.Append("Each major realm multiplies your power by x" + X(R.MajorMult) + "; each stage inside a realm by x" + X(R.MinorMult) + ". The first number is how hard you hit an ordinary creature.\n");
            for (int mj = 0; mj < QebCvMath.Majors; mj++)
            {
                sb.Append("\n{{W|" + M.Realms[mj].Name + "}}" + (mj > 0 ? "  (level " + R.LevelReq[mj] + " to enter)" : "") + "\n");
                for (int mn = 0; mn < 4; mn++)
                {
                    int s = mj * 4 + mn; string mark = s == cv.Stage ? "{{Y|>> }}" : s < cv.Stage ? "{{g|ok }}" : "   ";
                    sb.Append(mark + QebCvMath.StageName(s).PadRight(32) + " x" + X(QebCvMath.Growth(R, s)).PadRight(10) + " progress " + N(QebCvMath.Need(R, s)) + "\n");
                }
            }
            Popup.Show(sb.ToString(), "Realm ladder");
        }

        static void Scriptures(QebCultivation cv)
        {
            var M = QebCv.Model;
            var carried = new List<GameObject>();
            foreach (var o in cv.ParentObject.Inventory.GetObjects()) if (o.HasPart<QebScripture>()) carried.Add(o);
            var opts = new List<string> { "{{W|Your scripture}}", "{{W|Scriptures you carry}} (" + carried.Count + ")", "{{W|Catalogue of all scriptures}} (" + M.Scriptures.Count + ")" };
            int pick = Popup.PickOption("Scripture", "A scripture sets how fast you absorb and refine Qi, how much spiritual energy you can hold, and how likely a major breakthrough is. Higher grades are better at all of these. You can change scripture by studying a book from your inventory.", Options: opts, AllowEscape: true);
            if (pick == 0) { var sc = cv.ScriptureDef; Popup.Show(sc == null ? "You practise no scripture: bare breathing is slow and inefficient." : Describe(sc, cv.Quality)); }
            else if (pick == 1)
            {
                if (carried.Count == 0) { Popup.Show("You carry no scripture books."); return; }
                var lab = carried.Select(o => o.DisplayName).ToList();
                int p2 = Popup.PickOption("Scriptures you carry", "Choose one to study.", Options: lab, AllowEscape: true);
                if (p2 >= 0) { var part = carried[p2].GetPart<QebScripture>(); part.Study(cv.ParentObject); }
            }
            else if (pick == 2) Catalogue();
        }

        static string Describe(QebCvScripture s, int quality)
        {
            var M = QebCv.Model; var g = M.Grades[s.Grade]; var sp = M.Specs[s.Spec]; double q = M.Qualities[Math.Max(0, Math.Min(quality, M.Qualities.Count - 1))].Mult;
            return "{{W|" + s.Name + "}}\n" + g.Name + ", element " + s.Element + ", " + sp.Label + ".\n" + s.Text + "\n\nSource: " + s.Source + "\nAbsorption x" + X(g.Absorb * sp.Absorb * q) + " (quality x" + X(q) + "); refinement efficiency x" + X(g.Refine * sp.Refine)
                + "; capacity x" + X(g.Capacity) + "; breakthrough +" + g.Chance + "%.\nEffective up to the " + M.Realms[g.Ceiling].Name + " realm; beyond it absorption halves and breakthroughs get harder, but nothing is forbidden."
                + (sp.Offense != 1 || sp.Durability != 1 ? "\nIn combat: offence x" + X(sp.Offense) + ", durability x" + X(sp.Durability) + "." : "");
        }

        static void Catalogue()
        {
            var M = QebCv.Model; var sb = new StringBuilder("Where each scripture is obtained: sect scriptures are entrusted to members who reach rank 2 (Earth), 3 (Sky) and 4 (Heaven); introductory scriptures are the sect's gift to its outer disciples; independent scriptures are found, inherited or given.\n");
            for (int g = 0; g < 4; g++)
            {
                sb.Append("\n{{W|" + M.Grades[g].Name + "}}\n");
                foreach (var s in M.Scriptures) if (s.Grade == g) sb.Append("  " + s.Name + "  (" + s.Element + ", " + s.Spec + "; " + s.Source + ")\n");
            }
            Popup.Show(sb.ToString(), "Catalogue");
        }

        static void Help()
        {
            var R = QebCv.R;
            Popup.Show("{{W|How cultivation works}}\n\n"
                + "{{W|Absorb.}} The Cultivate action spends real turns drawing Qi into spiritual energy, up to your capacity. It stops when a hostile appears or you are hurt.\n\n"
                + "{{W|Refine.}} Spiritual energy above a reserve is refined into Progress, which is kept. A breakthrough needs Progress for the stage AND spiritual energy to pay for it, so you must keep absorbing.\n\n"
                + "{{W|Breakthrough.}} Inside a realm a breakthrough always succeeds. Between realms it needs a character level and can fail; talent and scripture grade improve the odds. It never resets your level, skills or equipment.\n\n"
                + "{{W|Power.}} Your blows land x" + X(R.MajorMult) + " as hard per realm on a lower-realm creature, and theirs land that much softer on you. Equal realms fight as the base game does. Hunger, thirst, poison and the environment are not softened.\n\n"
                + "{{W|Fatigue.}} After " + R.StrainFree + " turns of unbroken cultivation, absorption slows. Rest, adventure, and return.\n\n"
                + "{{W|Experience.}} Ordinary experience and levels are separate: they never give Progress, and Progress never gives experience.");
        }
    }

#if VERSION_1_0
    [InventoryAndEquipmentStatusScreen.HasEquipmentScreenCommandsCallback]
    public static class QebCvInventoryUi {
        [InventoryAndEquipmentStatusScreen.EquipmentScreenCommandsCallback]
        public static void InventoryCommands(NavigationContext context,InventoryAndEquipmentStatusScreen screen)=>QebCvInventoryCommand.Add(context,screen);
    }
#else
    [InventoryUIPlugin]
    public class QebCvInventoryUi : IInventoryUIPlugin
    {
        public override void BeforeShow(InventoryAndEquipmentStatusScreen Screen, NavigationContext Context) { QebCvInventoryCommand.Add(Context, Screen); }
    }
#endif

    public static class QebCvInventoryCommand
    {
        const string Command = "QebCultivation";
        public static void Add(NavigationContext context, InventoryAndEquipmentStatusScreen screen)
        {
            if (context == null || screen == null) return;
            context.menuOptionDescriptions?.RemoveAll(x => x.Id == Command);
            context.commandHandlers?.Remove(Command);
            var actor = screen.GO;
            if (actor == null || actor != The.Player || !actor.HasPart<QebCultivation>() || !QebCv.Enabled()) return;
            if (context.menuOptionDescriptions == null || context.commandHandlers == null) return;
            context.menuOptionDescriptions.Add(new MenuOption { Id = Command, InputCommand = Command, Description = "Cultivation", KeyDescription = "" });
            context.commandHandlers[Command] = OpenCurrent;
        }
        static void OpenCurrent()
        {
            var actor = The.Player; if (actor == null) return; string id = actor.ID;
            var screens = UnityEngine.Resources.FindObjectsOfTypeAll<InventoryAndEquipmentStatusScreen>().Where(x => x.gameObject.activeInHierarchy).ToArray();
            if (screens.Length != 1 || screens[0].GO != actor) return;
            var roots = UnityEngine.Resources.FindObjectsOfTypeAll<StatusScreensScreen>().Where(x => x.gameObject.activeInHierarchy).ToArray();
            if (roots.Length != 1) return;
            roots[0].Exit();
            GameManager.Instance.gameQueue.queueTask(() =>
            {
                var current = The.Player;
                if (current != null && current.ID == id) { var cv = current.GetPart<QebCultivation>(); if (cv != null && cv.Started) QebCvUi.Open(cv); }
            });
        }
    }
}
