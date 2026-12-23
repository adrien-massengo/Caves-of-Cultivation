// v0.9.1 Cultivation Scriptures - how scriptures are acquired from sects and hidden realms, and the insight item part.
//
//   Sect library (tutelage): the elder of a house you belong to lists the house's four scriptures with what each needs. The requirements are DATA (Cultivation.xml scripture Req):
//     member, rank>=N, realm>=N, mastery:ID>=N, assigns>=N, standing>=N, seen:REALM, gift:BLUEPRINT*N, merit:N
//   Still Water Hermitage keeps two RANKS only, so its Sky and Heaven scriptures are taught on mastery, realm, assignments, standing, a gift and a discovery instead of rank.
//   One book per scripture per character, ever: the grant key "rank.<id>" is shared with the rank reward of v0.9.0, so joining, leaving and rejoining (or asking twice) never repeats it.
//   Hidden realms: the guardian and the spirit coffers receive their scripture when the realm zone is FIRST built (QebRealmBuilder); a zone already built is never rebuilt, so an
//   explored realm is untouched and such a character reaches every scripture by merchants and exploration instead.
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
    public static class QebCvAcquire
    {
        const string AssignKey = "QebCvAssign.";
        public static int Assigns(string sect) { try { return The.Game.GetIntGameState(AssignKey + sect, 0); } catch (Exception) { return 0; } }
        /// <summary>Called by the sect system when an assignment is reported done: a persistent per-house count (the library's 'assigns' requirement).</summary>
        public static void OnAssign(string sect) { try { if (The.Game != null && !string.IsNullOrEmpty(sect)) The.Game.SetIntGameState(AssignKey + sect, Assigns(sect) + 1); } catch (Exception) { } }

        public sealed class Term { public string Text; public bool Ok; }

        static int N(string v) { int n; return int.TryParse(v, out n) ? n : int.MaxValue; }

        public static List<Term> Check(GameObject p, QebCultivation cv, QebCvScripture s)
        {
            var list = new List<Term>(); var M = QebCv.Model; var def = QebSects.Get(s.Sect);
            foreach (var raw in (s.Req ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = raw.Trim(); var term = new Term();
                if (t == "member") { term.Text = "belong to " + (def == null ? "the house" : def.Name); term.Ok = def != null && QebSects.Member() == def.Id; }
                else if (t.StartsWith("rank>=")) { int n = N(t.Substring(6)); term.Text = "hold the rank of " + (def == null ? "?" : QebSects.RankName(def, Math.Min(n, def.MaxRank))); term.Ok = QebSects.Rank() >= n && (def == null || QebSects.Member() == def.Id); }
                else if (t.StartsWith("realm>=")) { int n = N(t.Substring(7)); term.Text = "reach the " + M.Realms[Math.Min(n, 6)].Name + " realm"; term.Ok = cv.Major >= n; }
                else if (t.StartsWith("mastery:"))
                {
                    int k = t.IndexOf(">="); string id = t.Substring(8, k - 8); int n = N(t.Substring(k + 2)); var o = M.Scripture(id);
                    term.Text = "master " + (o == null ? id : o.Name) + " to " + M.Mastery[Math.Min(n, M.Mastery.Count - 1)].Name; term.Ok = cv.MasteryOf(id) >= n;
                }
                else if (t.StartsWith("assigns>=")) { int n = N(t.Substring(9)); int have = Assigns(s.Sect); term.Text = "complete " + n + " assignments for the house (" + have + " so far)"; term.Ok = have >= n; }
                else if (t.StartsWith("standing>=")) { int n = N(t.Substring(10)); int have = def == null ? 0 : QebSects.RepOf(def.Faction); term.Text = "stand at " + n + " with the house (you stand at " + have + ")"; term.Ok = have >= n; }
                else if (t.StartsWith("seen:")) { string id = t.Substring(5); var r = QebSects.Realm(id); term.Text = "have entered " + (r == null ? id : r.Name); term.Ok = The.Game != null && The.Game.GetIntGameState(QebSects.KRealmSeen + id, 0) > 0; }
                else if (t.StartsWith("gift:"))
                {
                    int k = t.IndexOf('*'); string bp = t.Substring(5, k - 5); int n = N(t.Substring(k + 1));
                    term.Text = "offer " + n + " x " + QebGoods.Name(bp) + " (consumed)"; term.Ok = QebGoods.Count(p, bp) >= n;
                }
                else if (t.StartsWith("merit:")) { int n = N(t.Substring(6)); term.Text = "spend " + n + " merit"; term.Ok = QebSects.Merit() >= n; }
                else { term.Text = "(unknown requirement " + t + ")"; term.Ok = false; }
                list.Add(term);
            }
            return list;
        }

        public static string GrantKey(string id) { return "rank." + id; }

        /// <summary>Why the scripture cannot be taught now (null = it can).</summary>
        public static string AcquireBlock(GameObject p, QebCultivation cv, QebCvScripture s)
        {
            if (cv == null || !cv.Started) return "You have not begun your path.";
            if (!QebSects.Enabled()) return "The cultivation sects option is turned off.";
            if (string.IsNullOrEmpty(s.Sect)) return "That is not a house's scripture.";
            if (cv.HasGrant(GrantKey(s.Id))) return "The house has already entrusted this scripture to you.";
            if (cv.Knows(s.Id)) return "You already know this scripture.";
            foreach (var t in Check(p, cv, s)) if (!t.Ok) return "You must still " + t.Text + ".";
            return null;
        }

        /// <summary>Takes the gifts and merit of a requirement list that Check has just found met (after the goods were handed over).</summary>
        public static void Pay(GameObject p, string req)
        {
            foreach (var raw in (req ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = raw.Trim(); int k = t.IndexOf('*'); bool ok = true;
                if (t.StartsWith("gift:")) ok = QebGoods.Take(p, t.Substring(5, k - 5), N(t.Substring(k + 1))); else if (t.StartsWith("merit:")) ok = QebSects.SpendMerit(N(t.Substring(6)));
                if (!ok) MetricsManager.LogError("QebCvAcquire.Pay: not taken: " + t);
            }
        }

        /// <summary>Teach it: hand over the manual, record the grant, then take the gifts and merit. All requirements were checked first; a refused request changes nothing.</summary>
        public static bool Acquire(GameObject p, QebCultivation cv, QebCvScripture s, out string text)
        {
            text = AcquireBlock(p, cv, s); if (text != null) return false;
            var book = QebCvStart.MakeScripture(s.Id, 1); if (book == null) { text = "The book could not be made."; return false; }   // nothing is paid or recorded unless the book exists
            if (!QebGoods.Hand(p, book)) { text = "The book could not be handed over."; return false; }
            cv.Grant(GrantKey(s.Id)); cv.Discover(s.Id); Pay(p, s.Req);
            text = "You are entrusted with " + s.Name + ".";
            return true;
        }

        /// <summary>The library service of a sect elder: every scripture of the house, what it needs, and the means to ask for one.</summary>
        public static void Library(GameObject p, QebSectDef sect)
        {
            var cv = p.GetPart<QebCultivation>(); var M = QebCv.Model;
            if (cv == null || !cv.Started) { Popup.ShowFail("The elder cannot teach one who has not begun the path of cultivation."); return; }
            if (QebSects.Member() != sect.Id) { Popup.ShowFail("The library opens only to members."); return; }
            while (true)
            {
                var list = new List<QebCvScripture>(); foreach (var s in M.Scriptures) if (s.Sect == sect.Id) list.Add(s);
                list.Sort((a, b) => a.Grade.CompareTo(b.Grade));
                var opts = new List<string>(); var icons = new List<ConsoleLib.Console.IRenderable>();
                foreach (var s in list)
                {
                    cv.Discover(s.Id);
                    string state = cv.Knows(s.Id) ? "{{g|learned}}" : cv.HasGrant(GrantKey(s.Id)) ? "{{g|entrusted}}" : AcquireBlock(p, cv, s) == null ? "{{G|ready to be taught}}" : "{{r|not yet}}";
                    opts.Add("{{W|" + s.Name + "}}  " + state + "\n{{y|" + M.Grades[s.Grade].Name + ", " + s.Element + ", " + M.Specs[s.Spec].Label + "}}");
                    icons.Add(new ConsoleLib.Console.Renderable(s.Tile, " ", "&y", null, 'W'));
                }
                bool ma = QebMa.Enabled(); if (ma) { opts.Add("{{W|Martial techniques}}\n{{y|The fighting arts of the house: manuals, what each needs, and who may be taught.}}"); icons.Add(QebMaUi.Tile("skill_martial")); }
                bool tempering = QebBodyCore.Enabled() && QebBodyAcquire.OfHouse(sect.Id).Count > 0; int bodyAt = list.Count + (ma ? 1 : 0);
                if (tempering) { opts.Add("{{W|Body methods}}\n{{y|How the house tempers the body: manuals, what each needs, and who may be taught.}}"); icons.Add(QebBodyUi.Tile("skill_body")); }
                opts.Add("{{c|Leave the library}}");
                int pick = Popup.PickOption(sect.Name + " - the library", "\"What the house knows, it teaches those who have earned it. Ask, and I will tell you what is still wanting.\"", Options: opts, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90);
                if (pick >= list.Count && ma && pick == list.Count) { QebMaAcquire.Library(p, sect); continue; }
                if (tempering && pick == bodyAt) { QebBodyAcquire.Teach(p, sect); continue; }
                if (pick < 0 || pick >= list.Count) return;
                var sc = list[pick];
                var sb = new StringBuilder(QebCvUi.Describe(sc, 1)); sb.Append("\n\n{{W|The house asks that you:}}\n");
                foreach (var t in Check(p, cv, sc)) sb.Append((t.Ok ? "{{g|[done] " : "{{r|[ ] ") + t.Text + "}}\n");
                string block = AcquireBlock(p, cv, sc);
                if (block != null) { Popup.Show(sb.ToString() + "\n" + block, sc.Name); continue; }
                if (Popup.ShowYesNo(sb.ToString() + "\nAsk to be taught " + sc.Name + " now?") != DialogResult.Yes) continue;
                string text; if (Acquire(p, cv, sc, out text)) Popup.Show(text + " Study the book to learn it."); else Popup.ShowFail(text);
            }
        }

        // ------------------------------------------------------------------ hidden realms (called by QebRealmBuilder when the zone is first built)
        public static void StockCache(GameObject chest, string realm)
        {
            try
            {
                if (chest == null) return;
                foreach (var a in QebCv.Model.Acq)
                    if (a.Type == "realm_cache" && a.Realm == realm && Stat.Random(1, 10000) <= (int)Math.Round(a.Chance * 100))
                    { var b = QebCvStart.MakeScripture(a.Scripture, 1); if (b != null) chest.ReceiveObject(b); }
                QebMaAcquire.Stock(chest, realm, "realm_cache");
                QebBodyAcquire.Stock(chest, realm, "realm_cache");      // v0.9.4: after the older stock, which is rolled as before
                QebArs.Stock(chest, realm, "realm_cache");
            }
            catch (Exception x) { MetricsManager.LogError("QebCvAcquire.StockCache: " + x); }
        }
        public static void StockBoss(GameObject boss, string realm)
        {
            try
            {
                if (boss == null) return;
                foreach (var a in QebCv.Model.Acq)
                    if (a.Type == "realm_boss" && a.Realm == realm && Stat.Random(1, 10000) <= (int)Math.Round(a.Chance * 100))
                    { var b = QebCvStart.MakeScripture(a.Scripture, 1); if (b != null) boss.ReceiveObject(b); }
                QebMaAcquire.Stock(boss, realm, "realm_boss");
                QebBodyAcquire.Stock(boss, realm, "realm_boss");
                QebArs.Stock(boss, realm, "realm_boss");
            }
            catch (Exception x) { MetricsManager.LogError("QebCvAcquire.StockBoss: " + x); }
        }
    }
}

namespace XRL.World.Parts
{
    /// <summary>Attached (by blueprint merge) to the hunting materials: a spiritual core may be used to draw insight into the ACTIVE scripture. Consumed; bounded by the data.</summary>
    [Serializable]
    public class QebCvInsightCore : IPart
    {
        public const string Cmd = "QebCvInsight";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID; }
        bool IsCore() { string c = ParentObject.GetTag("QebMatCategory", ""); return c == "spiritual-core" || c == "affinity-essence"; }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (IsCore() && E.Actor != null && E.Actor.HasPart<QebCultivation>()) E.AddAction("QebCvInsight", "draw insight", Cmd, Key: 'n', FireOnActor: false);
            // v0.9.4: the body's own use of a core. An action here, not a new part: a part more would stop new cores stacking with older ones (GameObject.SameAs counts parts).
            if (QebBodyMedicines.IsBodyCore(ParentObject) && E.Actor != null && E.Actor.HasPart<QebCultivation>() && QebBodyCore.Enabled()) E.AddAction("QebBodyAbsorb", "absorb into the body", QebBodyMedicines.CoreCmd, Key: 'b', FireOnActor: false);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command == QebBodyMedicines.CoreCmd) { E.RequestInterfaceExit(); QebBodyMedicines.UseItem(E.Actor, ParentObject); return false; }
            if (E.Command != Cmd) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            var cv = E.Actor == null ? null : E.Actor.GetPart<QebCultivation>(); if (cv == null || !cv.Started || !IsCore()) return false;
            string block = cv.InsightBlock(ParentObject);
            if (block != null) { if (E.Actor.IsPlayer()) Popup.ShowFail(block); return false; }
            if (E.Actor.IsPlayer() && Popup.ShowYesNo("Draw the qi of this " + (ParentObject.GetTag("QebMatCategory", "") == "affinity-essence" ? "essence (half the strength of a core)" : "core") + " into your practice of " + cv.ScriptureDef.Name + "? It is used up. Insight can supply at most " + (int)(QebCv.R.InsightFrac * 100) + "% of the points to Perfected; the rest must be practised.") != DialogResult.Yes) return false;
            string text; ParentObject.SplitFromStack();
            if (!cv.UseInsight(ParentObject, out text)) { if (E.Actor.IsPlayer()) Popup.ShowFail(text); return false; }
            ParentObject.Obliterate();
            QebCv.Say("{{C|" + text + "}}");
            E.Actor.UseEnergy(1000, "Item");
            return false;
        }
    }
}
