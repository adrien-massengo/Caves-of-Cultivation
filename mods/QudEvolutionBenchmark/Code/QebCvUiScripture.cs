// v0.9.1 Cultivation Scriptures - the scripture pages of the Cultivation screen (your scripture and its mastery, learned scriptures, manuals you carry, the catalogue with
// filters, comparisons). Part of QebCvUi (same screen, same Alt+C entry): no second management system. Built from the game's own popups, so keyboard, mouse and gamepad are native.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ConsoleLib.Console;
using QudEvolutionBenchmark;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static partial class QebCvUi
    {
        public static string Brief(QebCvScripture s, int quality)
        {
            var M = QebCv.Model; var sb = new StringBuilder(M.Grades[s.Grade].Name + ", " + s.Element + ", " + M.Specs[s.Spec].Label);
            if (s.Props.Count > 0) { sb.Append("; "); bool first = true; foreach (var kv in s.Props) { if (!first) sb.Append(", "); first = false; sb.Append(M.Props[kv.Key].Describe(kv.Value)); } }
            return sb.ToString();
        }

        static string Mult(double v) { return "x" + X(v); }

        public static string Describe(QebCvScripture s, int quality)
        {
            var M = QebCv.Model; var g = M.Grades[s.Grade]; var sp = M.Specs[s.Spec]; var f = M.Fundamentals(s, quality, 0, false, false, false);
            var sb = new StringBuilder("{{W|" + s.Name + "}}\n" + g.Name + ", element " + s.Element + ", " + sp.Label + ".\n" + s.Text + "\n");
            sb.Append("\nAt first comprehension: absorption " + Mult(f.Absorb) + ", refinement " + Mult(f.Refine) + ", capacity " + Mult(f.Capacity) + ", major breakthrough +" + f.Chance + " points, effective up to the " + M.Realms[g.Ceiling].Name + " realm");
            sb.Append(" (beyond it absorption halves per realm and breakthroughs get harder, but nothing is forbidden).");
            if (s.Props.Count > 0) { sb.Append("\n{{W|Properties}} (only while it is your scripture):"); foreach (var kv in s.Props) sb.Append("\n  - " + M.Props[kv.Key].Label + ": " + M.Props[kv.Key].Describe(kv.Value)); }
            if (sp.Offense != 1 || sp.Durability != 1) sb.Append("\nIn combat: offence " + Mult(sp.Offense) + ", durability " + Mult(sp.Durability) + ".");
            if (!string.IsNullOrEmpty(s.Source)) sb.Append("\nSource: " + s.Source + ".");
            return sb.ToString();
        }

        public static string StatusLine(QebCultivation cv, QebCvScripture s)
        {
            var M = QebCv.Model;
            if (cv.Knows(s.Id)) { int ms = cv.MasteryOf(s.Id); return "{{g|Learned}}: " + M.Mastery[Math.Max(0, ms)].Name + (cv.ScriptureId == s.Id ? " (your scripture)" : "."); }
            if (cv.Manual(s.Id) != null)
            {
                if (M.StudyBlocked(s, cv.Major)) return "{{y|You hold the book, but need the " + M.Realms[M.StudyMinMajor[s.Grade]].Name + " realm to study it.}}";
                return "{{G|You hold the book}}: studying takes about " + cv.StudyNeed(s) + " turns for you.";
            }
            return "{{y|You do not hold it. Study would take about " + cv.StudyNeed(s) + " turns once you do.}}";
        }

        /// <summary>Side by side: your scripture as it is now, the candidate when first learned, and the candidate at your own mastery (the fair comparison).</summary>
        public static string Compare(QebCultivation cv, QebCvScripture s, int quality)
        {
            var M = QebCv.Model; var mine = cv.ScriptureDef;
            if (mine == null) return "You practise no scripture.";
            int mi = cv.MasteryIdx(); int q0 = Math.Max(0, Math.Min(quality, M.Qualities.Count - 1));
            var a = M.Fundamentals(mine, cv.Quality, mi, false, false, false);
            var c0 = M.Fundamentals(s, q0, 0, false, false, false);
            var c1 = M.Fundamentals(s, q0, mi, false, false, false);
            var sb = new StringBuilder("{{W|Compared with " + mine.Name + "}} (" + M.Mastery[mi].Name + ")\n");
            sb.Append("                 yours        this, first learned     this, at your mastery\n");
            sb.Append("Absorption       " + Mult(a.Absorb).PadRight(13) + Mult(c0.Absorb).PadRight(24) + Mult(c1.Absorb) + "\n");
            sb.Append("Refinement       " + Mult(a.Refine).PadRight(13) + Mult(c0.Refine).PadRight(24) + Mult(c1.Refine) + "\n");
            sb.Append("Capacity         " + Mult(a.Capacity).PadRight(13) + Mult(c0.Capacity).PadRight(24) + Mult(c1.Capacity) + "\n");
            sb.Append("Breakthrough     +" + (a.Chance + "").PadRight(12) + "+" + (c0.Chance + "").PadRight(23) + "+" + c1.Chance + "\n");
            sb.Append("Suited up to     " + M.Realms[a.Ceiling].Short.PadRight(13) + M.Realms[c0.Ceiling].Short.PadRight(24) + M.Realms[c1.Ceiling].Short);
            if (s.Grade > mine.Grade) sb.Append("\n{{G|A higher grade is better in all of these at equal mastery.}}");
            return sb.ToString();
        }

        static void MasteryLine(QebCultivation cv, StringBuilder sb)
        {
            var M = QebCv.Model; var sc = cv.ScriptureDef; if (sc == null) return;
            int mi = cv.MasteryIdx(); string next = mi + 1 < M.Mastery.Count ? M.Mastery[mi + 1].Name + " at " + N(M.MasteryPoints(sc.Grade, mi + 1)) : "the final stage";
            sb.Append("\nMastery: {{W|" + M.Mastery[mi].Name + "}}  " + N(cv.ActivePts) + " points (next: " + next + ")");
            if (cv.Settle > 0) sb.Append("\n{{r|Settling into this scripture: " + cv.Settle + " more turns of cultivation (half absorption, no breakthrough yet).}}");
        }

        static void Scriptures(QebCultivation cv)
        {
            var M = QebCv.Model; int last = 0;
            while (true)
            {
                var carried = Carried(cv); foreach (var o in carried) { var bp = o.GetPart<QebScripture>(); if (bp != null) cv.Discover(bp.ScriptureId); }
                var opts = new List<string> { "{{W|Your scripture}}\n{{y|Properties, mastery and how it compares.}}", "{{W|Learned scriptures}} (" + cv.KnownCount + ")\n{{y|Take up another, or review one.}}",
                    "{{W|Manuals you carry}} (" + carried.Count + ")\n{{y|Study, take up or inspect a book.}}", "{{W|Catalogue of all scriptures}} (" + M.Scriptures.Count + ")\n{{y|Learned, held, discovered and unknown, with filters.}}" };
                var icons = new List<IRenderable> { Tile("mastery_" + cv.MasteryIdx()), Tile(cv.ScriptureDef == null ? "skill_qi" : "scr_" + cv.ScriptureDef.Id), Tile("study"), Tile("scr_unknown") };
                int pick = Popup.PickOption("Scripture", "A scripture sets how fast you absorb and refine Qi, how much spiritual energy you hold and how likely a major breakthrough is; higher grades are better at all of these. Studying a book takes turns; mastery grows only by practice and is kept for each scripture.", Options: opts, Icons: icons, DefaultSelected: last, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90);
                if (pick < 0) return; last = pick;
                if (pick == 0) { var sc = cv.ScriptureDef; var sb = new StringBuilder(sc == null ? "You practise no scripture: bare breathing is slow and inefficient." : Describe(sc, cv.Quality)); MasteryLine(cv, sb); Popup.Show(sb.ToString(), "Your scripture"); }
                else if (pick == 1) Learned(cv);
                else if (pick == 2) { Manuals(cv, carried); if (XRL.World.Capabilities.AutoAct.IsActive()) return; }   // a study that began closes the screen, like Cultivate
                else Catalogue(cv);
            }
        }

        static List<GameObject> Carried(QebCultivation cv)
        {
            var l = new List<GameObject>(); try { foreach (var o in cv.ParentObject.Inventory.GetObjectsDirect()) if (o.HasPart<QebScripture>()) l.Add(o); } catch (Exception) { } return l;
        }

        static void Learned(QebCultivation cv)
        {
            var M = QebCv.Model;
            while (true)
            {
                var list = new List<QebCultivation.Know>(cv.KnowList()); list.Sort((a, b) => M.Scripture(b.Id).Grade.CompareTo(M.Scripture(a.Id).Grade));
                if (list.Count == 0) { Popup.Show("You have learned no scripture."); return; }
                var opts = new List<string>(); var icons = new List<IRenderable>();
                foreach (var k in list) { var s = M.Scripture(k.Id); var kk = cv.KnowOf(k.Id); opts.Add("{{W|" + s.Name + "}}" + (cv.ScriptureId == s.Id ? "  {{Y|(your scripture)}}" : "") + "\n{{y|" + M.Grades[s.Grade].Name + ", " + M.Mastery[M.MasteryStage(s.Grade, kk.Pts)].Name + "}}"); icons.Add(Tile("scr_" + s.Id)); }
                int pick = Popup.PickOption("Learned scriptures", "Choose one.", Options: opts, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90);
                if (pick < 0) return;
                var sc = M.Scripture(list[pick].Id); var know = cv.KnowOf(sc.Id);
                var sub = new List<string> { "{{W|Details and comparison}}" }; bool can = cv.ScriptureId != sc.Id; if (can) sub.Add("{{W|Take up}}\n{{y|Takes a turn; needs " + QebCv.R.SettleTurns + " turns of cultivation to settle.}}");
                int a = Popup.PickOption(sc.Name, Describe(sc, know.Q) + "\n\n" + StatusLine(cv, sc), Options: sub, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90);
                if (a == 0) Popup.Show(Describe(sc, know.Q) + "\n\n" + Compare(cv, sc, know.Q), sc.Name);
                else if (a == 1 && can)
                {
                    string b = cv.SwitchBlock(sc.Id); if (b != null) { Popup.ShowFail(b); continue; }
                    if (Popup.ShowYesNo("Take up {{W|" + sc.Name + "}}?\n\n" + Compare(cv, sc, know.Q) + "\n\nYour Progress is kept; spiritual energy can only fall to what the new method holds; every scripture keeps its own mastery; the new one needs " + QebCv.R.SettleTurns + " turns of cultivation to settle (half absorption, no breakthrough meanwhile).") != DialogResult.Yes) continue;
                    string text; if (cv.Activate(sc.Id, false, out text)) QebCv.Say("{{Y|" + text + "}}"); else Popup.ShowFail(text);
                }
            }
        }

        static void Manuals(QebCultivation cv, List<GameObject> carried)
        {
            if (carried.Count == 0) { Popup.Show("You carry no scripture books."); return; }
            var M = QebCv.Model; var opts = new List<string>(); var icons = new List<IRenderable>();
            foreach (var o in carried) { var bp = o.GetPart<QebScripture>(); var s = M.Scripture(bp.ScriptureId); opts.Add("{{W|" + (s == null ? o.DisplayName : s.Name) + "}}\n" + (s == null ? "" : StatusLine(cv, s))); icons.Add(s == null ? Tile("skill_cultivation") : Tile("scr_" + s.Id)); }
            int pick = Popup.PickOption("Manuals you carry", "Choose a book.", Options: opts, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90);
            if (pick < 0) return;
            var part = carried[pick].GetPart<QebScripture>();
            var sc = M.Scripture(part.ScriptureId); if (sc == null) return;
            var sub = new List<string> { "{{W|Inspect}}" }; if (cv.Knows(sc.Id)) { if (cv.ScriptureId != sc.Id) sub.Add("{{W|Take up}}"); } else sub.Add("{{W|Study}}");
            int a = Popup.PickOption(sc.Name, StatusLine(cv, sc), Options: sub, AllowEscape: true, RespectOptionNewlines: true);
            if (a < 0) return;
            if (a == 0) part.Inspect(cv.ParentObject); else if (cv.Knows(sc.Id)) part.TakeUp(cv.ParentObject); else part.Study(cv.ParentObject);
        }

        // ---- catalogue: learned / owned / discovered / unknown, with filters
        sealed class Filter { public int Grade = -1; public string Faction = "", Element = "", Spec = "", Status = ""; }
        static Filter filt = new Filter();

        public static string StateOf(QebCultivation cv, QebCvScripture s)
        {
            if (cv.Knows(s.Id)) return "learned";
            if (cv.Manual(s.Id) != null) return "owned";
            return Known(cv, s) ? "discovered" : "unknown";
        }
        /// <summary>Common knowledge: the starter scriptures, and the first two of a house you have heard of. Everything else must be found, held or listed by a library.</summary>
        static bool Known(QebCultivation cv, QebCvScripture s)
        {
            if (cv.IsDiscovered(s.Id)) return true;
            if (s.Grade == 0 && (s.Sect.Length == 0 || QebSects.IsKnown(s.Sect))) return true;
            if (s.Sect.Length > 0 && s.Grade == 1 && QebSects.IsKnown(s.Sect)) return true;
            return false;
        }

        static string Hint(QebCvScripture s)
        {
            if (s.Sect.Length > 0) { var d = QebSects.Get(s.Sect); return "Taught by " + (d == null ? "its house" : d.Name) + " to those who have earned it: the elder's library lists what is still wanting." + (s.Grade == 0 ? " Its steward sells the introductory scripture." : ""); }
            if (s.Kept) return "The legacy of an ancient inheritance. Its keeper holds the only copy; nobody sells it.";
            switch (s.Grade)
            {
                case 0: return "Common: sold by book merchants, and carried by wanderers.";
                case 1: return "Uncommon: sometimes sold by book merchants, apothecaries and tinkers, or found lying in caves and ruins.";
                case 2: return "Rare: with legendary scribes, in deep places, or kept in the old hidden realms.";
                default: return "A great inheritance. Those who guard such things do not sell them; seek the old places and the legendary.";
            }
        }

        static void Catalogue(QebCultivation cv)
        {
            var M = QebCv.Model;
            while (true)
            {
                var list = new List<QebCvScripture>();
                foreach (var s in M.Scriptures)
                {
                    string st = StateOf(cv, s);
                    if (filt.Grade >= 0 && s.Grade != filt.Grade) continue;
                    if (filt.Status.Length > 0 && st != filt.Status) continue;
                    if (st == "unknown" && (filt.Faction.Length > 0 || filt.Element.Length > 0 || filt.Spec.Length > 0)) continue;   // hidden attributes are not searchable
                    if (filt.Faction.Length > 0 && (filt.Faction == "independent" ? s.Sect.Length != 0 : s.Sect != filt.Faction)) continue;
                    if (filt.Element.Length > 0 && s.Element != filt.Element) continue;
                    if (filt.Spec.Length > 0 && s.Spec != filt.Spec) continue;
                    list.Add(s);
                }
                list.Sort((a, b) => { int c = a.Grade.CompareTo(b.Grade); return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name); });
                int nl = 0, no = 0, nd = 0, nu = 0; foreach (var s in M.Scriptures) { string st = StateOf(cv, s); if (st == "learned") nl++; else if (st == "owned") no++; else if (st == "discovered") nd++; else nu++; }
                string fdesc = (filt.Grade >= 0 ? M.Grades[filt.Grade].Name + " " : "") + (filt.Faction.Length > 0 ? (filt.Faction == "independent" ? "independent " : (QebSects.Get(filt.Faction) == null ? filt.Faction : QebSects.Get(filt.Faction).Short) + " ") : "") + (filt.Element.Length > 0 ? filt.Element + " " : "") + (filt.Spec.Length > 0 ? M.Specs[filt.Spec].Label + " " : "") + filt.Status;
                var opts = new List<string> { "{{c|Filter}}  " + (fdesc.Trim().Length == 0 ? "(showing all)" : "(" + fdesc.Trim() + ")") + "\n{{y|By grade, faction, element, specialisation or whether learned.}}" };
                var icons = new List<IRenderable> { Tile("skill_cultivation") };
                foreach (var s in list)
                {
                    string st = StateOf(cv, s);
                    if (st == "unknown") { opts.Add("{{K|Unknown scripture}}  {{K|(undiscovered)}}\n{{K|" + M.Grades[s.Grade].Name + "}}"); icons.Add(Tile("scr_unknown")); }
                    else
                    {
                        string tag = st == "learned" ? "{{g|learned" + (cv.ScriptureId == s.Id ? ", yours" : "") + "}}" : st == "owned" ? "{{G|owned, not yet studied}}" : "{{y|discovered}}";
                        opts.Add("{{W|" + s.Name + "}}  " + tag + "\n{{y|" + M.Grades[s.Grade].Name + ", " + (s.Sect.Length > 0 && QebSects.Get(s.Sect) != null ? QebSects.Get(s.Sect).Short : "independent") + ", " + s.Element + ", " + M.Specs[s.Spec].Label + "}}"); icons.Add(Tile("scr_" + s.Id));
                    }
                }
                int pick = Popup.PickOption("Catalogue of scriptures", M.Scriptures.Count + " known to exist: " + nl + " learned, " + no + " held, " + nd + " discovered, " + nu + " unknown. Unknown scriptures are revealed by finding, holding or being shown them.", Options: opts, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 96);
                if (pick < 0) return;
                if (pick == 0) { ChooseFilter(); continue; }
                var sc = list[pick - 1]; string state = StateOf(cv, sc);
                if (state == "unknown") { Popup.Show("A " + M.Grades[sc.Grade].Name + " scripture you have not yet heard of. It is revealed when you find a copy, hold one, or are shown it by a house's library.", "Unknown scripture"); continue; }
                int kq = cv.Knows(sc.Id) ? cv.KnowOf(sc.Id).Q : 1;
                Popup.Show(Describe(sc, kq) + "\n\n" + StatusLine(cv, sc) + "\n\n" + Hint(sc) + "\n\n" + (cv.Knows(sc.Id) && cv.ScriptureId == sc.Id ? "" : Compare(cv, sc, kq)), sc.Name);
            }
        }

        static void ChooseFilter()
        {
            var M = QebCv.Model;
            int what = Popup.PickOption("Filter the catalogue", "What do you want to filter by?", Options: new List<string> { "Grade", "Faction", "Element", "Specialisation", "Learned status", "{{c|Clear all filters}}" }, AllowEscape: true);
            if (what < 0) return;
            if (what == 5) { filt = new Filter(); return; }
            if (what == 0)
            {
                var o = new List<string> { "Any grade" }; foreach (var g in M.Grades) o.Add(g.Name);
                int p = Popup.PickOption("Grade", "", Options: o, AllowEscape: true); if (p >= 0) filt.Grade = p - 1;
            }
            else if (what == 1)
            {
                var ids = new List<string> { "", "independent" }; var o = new List<string> { "Any faction", "Independent" };
                foreach (var s in QebSects.All) { ids.Add(s.Id); o.Add(s.Name); }
                int p = Popup.PickOption("Faction", "", Options: o, AllowEscape: true); if (p >= 0) filt.Faction = ids[p];
            }
            else if (what == 2)
            {
                var ids = new List<string> { "" }; var o = new List<string> { "Any element" }; foreach (var e in M.Elements.Keys) { ids.Add(e); o.Add(e); }
                int p = Popup.PickOption("Element", "", Options: o, AllowEscape: true); if (p >= 0) filt.Element = ids[p];
            }
            else if (what == 3)
            {
                var ids = new List<string> { "" }; var o = new List<string> { "Any specialisation" }; foreach (var sp in M.Specs.Values) { ids.Add(sp.Id); o.Add(sp.Id + " (" + sp.Label + ")"); }
                int p = Popup.PickOption("Specialisation", "", Options: o, AllowEscape: true); if (p >= 0) filt.Spec = ids[p];
            }
            else
            {
                var ids = new List<string> { "", "learned", "owned", "discovered", "unknown" }; var o = new List<string> { "Any", "Learned", "Held, not yet studied", "Discovered, not held", "Unknown" };
                int p = Popup.PickOption("Status", "", Options: o, AllowEscape: true); if (p >= 0) filt.Status = ids[p];
            }
        }
    }
}
