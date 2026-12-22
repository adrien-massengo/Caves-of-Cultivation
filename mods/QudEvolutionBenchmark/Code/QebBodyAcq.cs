// v0.9.4 Body Cultivation - how methods and temple baths are had: the house's teaching (elder or library), the Temple's Tempering Hall, the start manual of a
// Temple outer disciple and the manuals of the hidden realms. Requirements are the data strings of the scriptures (QebCvAcquire.Check / Pay), not a second rule.
// One manual of a method per character from a house, ever: the grant key "body.<id>" is kept with the other grants (QebCultivation.Grant), so asking adds no body state.
using System;
using System.Collections.Generic;
using System.Text;
using QudEvolutionBenchmark;
using XRL;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static class QebBodyAcquire
    {
        static QebBodyModel M { get { return QebBodyCore.Model; } }
        public static string GrantKey(string id) { return "body." + id; }
        public const string StartMethod = "stone_lifting";      // the first lesson of the Temple

        public static List<QebBodyMethod> OfHouse(string sect)
        {
            var l = M.Methods.FindAll(x => x.Sect == sect); l.Sort((a, b) => a.Grade.CompareTo(b.Grade)); return l;
        }
        public static List<QebCvAcquire.Term> Check(GameObject p, QebCultivation cv, QebBodyMethod m) { return QebCvAcquire.Check(p, cv, new QebCvScripture { Sect = m.Sect, Req = m.Req }); }

        static GameObject MakeManual(QebBodyMethod m) { return GameObject.Create(m.Blueprint); }

        /// <summary>Why the house does not hand over this manual now (null = it does).</summary>
        public static string AcquireBlock(GameObject p, QebBodyMethod m)
        {
            string b = QebBodyCore.Refusal(p); if (b != null) return b;
            if (!QebSects.Enabled()) return "The cultivation sects option is turned off.";
            if (m == null || string.IsNullOrEmpty(m.Sect)) return "That is not a house's method.";
            if (QebSects.Member() != m.Sect) return "The house teaches its own members only.";
            var cv = p.GetPart<QebCultivation>(); var body = QebBodyCore.Of(p);
            if (cv.HasGrant(GrantKey(m.Id))) return "The house has already entrusted this manual to you.";
            if (body != null && body.Knows(m.Id)) return "You already know this method.";
            foreach (var t in Check(p, cv, m)) if (!t.Ok) return "You must still " + t.Text + ".";
            return null;
        }

        /// <summary>Hand over the manual, record the grant, then take what it asks. A refused request changes nothing.</summary>
        public static bool Acquire(GameObject p, QebBodyMethod m, out string text)
        {
            text = AcquireBlock(p, m); if (text != null) return false;
            var book = MakeManual(m); if (book == null) { text = "The manual could not be made."; return false; }
            if (!QebGoods.Hand(p, book)) { text = "The manual could not be handed over."; return false; }
            p.GetPart<QebCultivation>().Grant(GrantKey(m.Id)); QebCvAcquire.Pay(p, m.Req);
            text = "You are entrusted with " + m.Name + ".";
            return true;
        }

        /// <summary>The house's teaching of the body: the elder's answer and the library's body shelf.</summary>
        public static void Teach(GameObject p, QebSectDef sect)
        {
            string refusal = QebBodyCore.Refusal(p) ?? (QebSects.Member() != sect.Id ? "The house teaches its own members only." : null);
            var list = refusal == null ? OfHouse(sect.Id) : null;
            if (refusal == null && list.Count == 0) refusal = "This house teaches no way of tempering the body.";
            if (refusal != null) { Popup.ShowFail(refusal); return; }
            var cv = p.GetPart<QebCultivation>();
            while (true)
            {
                var body = QebBodyCore.Of(p); var opts = new List<string>(); var icons = new List<ConsoleLib.Console.IRenderable>();
                foreach (var m in list)
                {
                    string state = body != null && body.Knows(m.Id) ? "{{g|learned}}" : cv.HasGrant(GrantKey(m.Id)) ? "{{g|entrusted}}" : AcquireBlock(p, m) == null ? "{{G|ready to be taught}}" : "{{r|not yet}}";
                    opts.Add("{{W|" + m.Name + "}}  " + state + "\n{{y|" + M.Grades[m.Grade].Name + ", " + m.Element + ", " + M.Specs[m.Spec].Label + "}}");
                    icons.Add(new ConsoleLib.Console.Renderable(m.Tile, " ", "&y", null, 'W'));
                }
                opts.Add("{{c|Leave}}");
                int pick = Popup.PickOption(sect.Name + " - the body", "\"The house has its ways of tempering the body. Each is taught to those who have earned it.\"", Options: opts, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90);
                if (pick < 0 || pick >= list.Count) return;
                var x = list[pick]; var sb = new StringBuilder(QebBodyUi.Describe(p, x)); sb.Append("\n\n{{W|The house asks that you:}}\n");
                foreach (var t in Check(p, cv, x)) sb.Append((t.Ok ? "{{g|[done] " : "{{r|[ ] ") + t.Text + "}}\n");
                string block = AcquireBlock(p, x);
                if (block != null) { Popup.Show(sb.ToString() + "\n" + block, x.Name); continue; }
                if (Popup.ShowYesNo(sb.ToString() + "\nAsk to be taught " + x.Name + " now?") != DialogResult.Yes) continue;
                string text; if (Acquire(p, x, out text)) Popup.Show(text + " Study the manual to learn it."); else Popup.ShowFail(text);
            }
        }

        // ------------------------------------------------------------------ the Tempering Hall (Iron Mountain Body Temple)
        public static int BathGrade(int rank) { return Math.Max(1, Math.Min(4, rank)); }

        /// <summary>The temple bath for this member: what it gives and costs, or why not (null = it can be had).</summary>
        public static string BathBlock(GameObject p, out QebBodyDose dose, out int cost)
        {
            dose = null; cost = 0;
            string b = QebBodyCore.Refusal(p); if (b != null) return b;
            if (!QebSects.Enabled() || QebSects.Member() != QebBodyCore.TempleSect) return "The Tempering Hall is open to the Temple's members only.";
            for (int grade = BathGrade(QebSects.Rank()); grade >= 1 && (dose == null || b != null || cost > QebSects.Merit()); grade--)      // the best bath of the rank that this body can take and its merit can pay
            {
                var d = M.Dose("bath", grade); if (d == null) continue;
                string why = QebBodyMedicines.Block(p, d); if (dose != null && (why != null || b == null && QebBodyCore.R.HallMerit[grade - 1] > QebSects.Merit())) continue;      // what the body refuses gives way to a bath that fits, even if only its price is then the answer
                dose = d; cost = QebBodyCore.R.HallMerit[grade - 1]; b = why;
            }
            if (dose == null) return "The hall has no bath to offer.";
            if (b != null) return b;
            if (QebSects.Merit() < cost) return "This bath costs " + cost + " merit; you have " + QebSects.Merit() + ".";
            return null;
        }

        /// <summary>A soak on the spot, never a thing to carry: payment and start are one step, then you lie down in it.</summary>
        public static bool TempleBath(GameObject p, out string text)
        {
            QebBodyDose dose; int cost;
            text = BathBlock(p, out dose, out cost); if (text != null) return false;
            if (!QebBodyMedicines.Use(p, dose, "temple bath", () => QebSects.SpendMerit(cost), out text)) return false;
            text = "The hall's attendants draw your bath (" + cost + " merit).";
            QebBodyMedicines.Soak(p);
            return true;
        }

        static string Lore()
        {
            var sb = new StringBuilder("\"Hear the seven realms of the body.\"\n\n");
            foreach (var r in M.Realms) sb.Append("{{W|" + r.Name + "}}" + (r.Index == 0 ? "  where every body begins" : "  from level " + QebCv.R.LevelReq[r.Index]) + "\n");
            sb.Append("\nEach has four steps: " + string.Join(", ", M.Steps) + ".\n\"Temper by training. Medicine is what you temper with: without it the work is slow. Spirit and body help one another when neither is left far behind.\"");
            return sb.ToString();
        }

        /// <summary>The master's Tempering Hall.</summary>
        public static void Hall(GameObject p, QebSectDef sect)
        {
            string refusal = sect.Id != QebBodyCore.TempleSect ? "This house keeps no Tempering Hall." : QebBodyCore.Refusal(p) ?? (QebSects.Member() != sect.Id ? "The Tempering Hall is open to the Temple's members only." : null);
            if (refusal != null) { Popup.ShowFail(refusal); return; }
            while (true)
            {
                QebBodyDose dose; int cost; string block = BathBlock(p, out dose, out cost);
                var opts = new List<string>
                {
                    "{{W|A temple bath}}" + (dose == null ? "" : ", " + M.Grades[dose.Grade - 1].Name) + " (" + cost + " merit, you have " + QebSects.Merit() + ")\n{{y|" + (dose == null ? "" : (long)dose.Essence + " Essence and your Vigor back over " + dose.Turns + " turns. ") + "}}" + (block == null ? "" : "{{r|" + block + "}}"),
                    "{{W|The state of your body}}",
                    "{{W|The seven realms}}",
                    "{{c|Leave the hall}}"
                };
                int pick = Popup.PickOption("The Tempering Hall", "Steam and the smell of herbs. Stone tubs stand in rows.", Options: opts, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90,
                    IntroIcon: QebBodyUi.Tile("hall"));
                if (pick == 0) { string text; if (!TempleBath(p, out text)) { Popup.ShowFail(text); continue; } QebCv.Say("{{C|" + text + "}}"); Popup.Show(text + " Take your leave and lie down in it."); return; }
                if (pick == 1) { Popup.Show(QebBodyUi.Status(p), "Your body"); continue; }
                if (pick == 2) { Popup.Show(Lore(), "The seven realms"); continue; }
                return;
            }
        }

        // ------------------------------------------------------------------ the start and the hidden realms
        /// <summary>A new outer disciple of the Temple: the first manual, once.</summary>
        public static bool GiveStart(GameObject p, QebCultivation cv, bool last)
        {
            var m = M.Method(StartMethod); if (m == null || cv.HasGrant(GrantKey(m.Id))) return true;
            if (!QebGoods.Give(p, () => MakeManual(m), m.Blueprint, last)) return false;
            cv.Grant(GrantKey(m.Id)); return true;
        }

        /// <summary>The body manuals of a hidden realm's guardian or coffer, beside what it already held (only when the zone is first built).</summary>
        public static void Stock(GameObject holder, string realm, string type)
        {
            try
            {
                if (holder == null || QebBodyCore.LoadError != null) return;
                foreach (var a in M.Acq)
                    if (a.Type == type && a.Realm == realm && Stat.Random(1, 10000) <= (int)Math.Round(a.Chance * 100))
                    { var b = MakeManual(M.Method(a.Method)); if (b != null) holder.ReceiveObject(b); }
            }
            catch (Exception x) { MetricsManager.LogError("QebBodyAcquire.Stock: " + x); }
        }
    }
}
