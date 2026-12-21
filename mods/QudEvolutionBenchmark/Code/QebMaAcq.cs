using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using QudEvolutionBenchmark;
using XRL;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

// v0.9.2 Spiritual Martial Arts: how techniques are obtained. A technique manual is its own item (never a scripture, a formula or a jade slip). Studying it takes game time, is interrupted
// by danger, keeps its progress, and teaches the technique; the manual is not used up. Sect techniques are taught by the house library (requirements below), the sect steward and
// merchants sell Mortal manuals, hidden realms hold a guardian technique and a coffer technique, and ordinary loot tables carry the independent ones (MartialStock.xml).
namespace QudEvolutionBenchmark
{
    public static class QebMaAcquire
    {
        static string GrantKey(string id) { return "ma.taught." + id; }
        static QebCvScripture Shim(QebMaTech t) { return new QebCvScripture { Id = t.Id, Sect = t.Sect, Req = t.Req }; }

        public static GameObject MakeManual(string id)
        {
            var t = QebMa.Model.Tech(id); if (t == null) return null;
            try { return GameObject.Create(t.Blueprint); } catch (Exception x) { MetricsManager.LogError("QebMaAcquire.MakeManual " + id + ": " + x.Message); return null; }
        }

        public static string TeachBlock(GameObject p, QebCultivation cv, QebMartial mart, QebMaTech t)
        {
            if (cv == null || !cv.Started || mart == null) return "You have not begun your path.";
            if (!QebSects.Enabled()) return "The cultivation sects option is turned off.";
            if (!t.IsSect) return "That is not a house's technique.";
            if (mart.HasGrant(GrantKey(t.Id))) return "The house has already entrusted this manual to you.";
            if (mart.Knows(t.Id)) return "You already know this technique.";
            foreach (var term in QebCvAcquire.Check(p, cv, Shim(t))) if (!term.Ok) return "You must still " + term.Text + ".";
            return null;
        }

        public static bool Teach(GameObject p, QebCultivation cv, QebMartial mart, QebMaTech t, out string text)
        {
            text = TeachBlock(p, cv, mart, t); if (text != null) return false;
            var book = MakeManual(t.Id); if (book == null) { text = "The manual could not be made."; return false; }
            foreach (var raw in (t.Req ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string x = raw.Trim();
                if (x.StartsWith("gift:")) { int k = x.IndexOf('*'); int n; int.TryParse(x.Substring(k + 1), out n); if (!QebSects.TakeItem(p, x.Substring(5, k - 5), n)) { text = "The offering could not be taken."; return false; } }
                else if (x.StartsWith("merit:")) { int n; int.TryParse(x.Substring(6), out n); if (!QebSects.SpendMerit(n)) { text = "You lack the merit."; return false; } }
            }
            mart.Grant(GrantKey(t.Id)); mart.See(t.Id); p.ReceiveObject(book);
            text = "You are entrusted with the manual of " + t.Name + "."; return true;
        }

        /// <summary>The martial section of the house library: every technique of the house, what it needs, and the means to ask for its manual.</summary>
        public static void Library(GameObject p, QebSectDef sect)
        {
            var cv = p.GetPart<QebCultivation>(); var mart = QebMa.Of(p); var M = QebMa.Model; int last = 0;
            if (cv == null || mart == null) return;
            while (true)
            {
                var list = M.Techs.Where(t => t.Sect == sect.Id).OrderBy(t => t.Grade).ThenBy(t => t.Cat).ToList();
                var opts = new List<string>(); var icons = new List<ConsoleLib.Console.IRenderable>();
                foreach (var t in list)
                {
                    mart.See(t.Id);
                    string state = mart.Knows(t.Id) ? "{{g|learned}}" : mart.HasGrant(GrantKey(t.Id)) ? "{{g|entrusted}}" : TeachBlock(p, cv, mart, t) == null ? "{{G|ready to be taught}}" : "{{r|not yet}}";
                    opts.Add(QebMaUi.Named(t) + "  " + state + "\n{{y|" + M.Grades[t.Grade].Name + " " + QebMaUi.CatName(t.Cat).ToLowerInvariant() + ", " + t.El.Label + "}}");
                    icons.Add(QebMaUi.Tile(t.Tile.Substring("QEB/Martial/".Length).Replace(".png", "")));
                }
                opts.Add("{{c|Leave the shelves}}");
                int pick = Popup.PickOption(sect.Name + " - techniques", "\"Our arts are not scrolls to be read in a day. Earn them, and the manual is yours to study.\"", Options: opts, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, DefaultSelected: last, MaxWidth: 90);
                if (pick < 0 || pick >= list.Count) return; last = pick;
                var tt = list[pick]; var sb = new StringBuilder(QebMaUi.Describe(p, tt, false)); sb.Append("\n{{W|The house asks that you:}}\n");
                foreach (var term in QebCvAcquire.Check(p, cv, Shim(tt))) sb.Append((term.Ok ? "{{g|[done] " : "{{r|[ ] ") + term.Text + "}}\n");
                string block = TeachBlock(p, cv, mart, tt);
                if (block != null) { Popup.Show(sb + "\n" + block, tt.Name); continue; }
                if (Popup.ShowYesNo(sb + "\nAsk for the manual of " + tt.Name + " now?") != DialogResult.Yes) continue;
                string text; if (Teach(p, cv, mart, tt, out text)) Popup.Show(text + " Study the manual to learn the technique."); else Popup.ShowFail(text);
            }
        }

        // ------------------------------------------------------------------ hidden realms (called from QebCvAcquire.StockBoss / StockCache next to the scripture stock)
        public static void Stock(GameObject holder, string realm, string type)
        {
            try
            {
                if (holder == null || !QebMa.Enabled()) return;
                foreach (var a in QebMa.Model.Acq)
                    if (a.Type == type && a.Realm == realm && Stat.Random(1, 10000) <= (int)Math.Round(a.Chance * 100))
                    { var b = MakeManual(a.Technique); if (b != null) holder.ReceiveObject(b); }
            }
            catch (Exception x) { MetricsManager.LogError("QebMaAcquire.Stock: " + x); }
        }
    }

    public class QebMaStudying : OngoingAction
    {
        public string Id; public int Done; public string Why;
        int lastHp = -1; bool told;
        // The game's own damage code interrupts the action BEFORE the hit points are lowered and before TookDamage: Interrupt() remembers the action, and the TookDamage handler of the player's QebCultivation tells the reason (Hurt) in the same turn.
        static QebMaStudying last; static long lastTurn;
        public static void Hurt() { var a = last; last = null; try { if (a != null && !a.told && The.Game != null && The.Game.Turns - lastTurn <= 1) { a.told = true; XRL.Messages.MessageQueue.AddPlayerMessage(InterruptLine("you were hurt")); } } catch (Exception) { } }
        public QebMaStudying() { try { lastHp = The.Player == null ? -1 : The.Player.hitpoints; } catch (Exception) { } }
        public override string GetDescription() { return "studying a technique"; }
        public override bool ShouldHostilesInterrupt() { return true; }
        // v0.9.3 (A1): the game's own damage handler cancels the action BEFORE any part sees the injury, with no stated reason, so the reason is worked out here from the hit points
        // seen at the previous tick. Native prints nothing (null here); Interrupt() prints the one line, once.
        public override string GetInterruptBecause() { return null; }
        public static string InterruptLine(string why) { return "{{r|Your study is interrupted: " + why + ". What you have understood is kept.}}"; }
        public static int Need(GameObject p, QebMaTech t) { var cv = p.GetPart<QebCultivation>(); return QebMa.Model.StudyTurns(t, p.GetStatValue("Intelligence", 10), cv == null ? 0 : Math.Max(0, t.G.MinMajor - cv.Major)); }
        public override bool Continue()
        {
            var p = The.Player; var mart = p == null ? null : QebMa.Peek(p); var t = QebMa.Model.Tech(Id);
            if (mart == null || t == null) { Why = "you can no longer study"; return false; }
            if (p.AreHostilesNearby()) { Why = "an enemy is near"; return false; }
            mart.SetStudy(Id, mart.StudyDone(Id) + 1); Done++; p.UseEnergy(1000, "Study");
            lastHp = p.hitpoints;
            return true;
        }
        public override bool CanComplete() { var p = The.Player; var mart = p == null ? null : QebMa.Peek(p); var t = QebMa.Model.Tech(Id); return mart == null || t == null || mart.StudyDone(Id) >= Need(p, t); }
        public override void Complete() { var p = The.Player; var t = QebMa.Model.Tech(Id); if (p != null && t != null) { var mart = QebMa.Of(p); mart.SetStudy(Id, 0); QebMa.Learn(p, Id, true); } }
        public override void Interrupt()
        {
            var p = The.Player; if (p == null || told) return;
            try { last = this; lastTurn = The.Game.Turns; } catch (Exception) { }
            string why = Why;
            if (string.IsNullOrEmpty(why) && lastHp >= 0 && p.hitpoints < lastHp) why = "you were hurt";    // injured since the last tick
            if (string.IsNullOrEmpty(why)) return;                                                           // an enemy coming into view is announced by the game itself
            told = true; XRL.Messages.MessageQueue.AddPlayerMessage(InterruptLine(why));
        }
    }
}

namespace XRL.World.Parts
{
    /// <summary>A technique manual: an item that teaches one technique when studied and is not used up. Distinct from QebScripture (cultivation scriptures), alchemy formulae and jade slips.</summary>
    [Serializable]
    public class QebTechnique : IPart
    {
        public string TechId = "";
        public const string CmdStudy = "QebMaStudy", CmdInspect = "QebMaInspect";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID || ID == TakenEvent.ID; }
        public override bool HandleEvent(TakenEvent E)
        {
            try { var m = E.Actor == null ? null : QebMa.Peek(E.Actor); if (m != null) m.See(TechId); } catch (Exception) { }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (E.Actor != null && QebCv.IsCultivator(E.Actor) && QebMa.Enabled())
            {
                E.AddAction("QebMaInspect", "inspect technique", CmdInspect, Key: 'i', FireOnActor: false);
                var m = QebMa.Peek(E.Actor); if (m == null || !m.Knows(TechId)) E.AddAction("QebMaStudy", "study technique", CmdStudy, Key: 's', FireOnActor: false);
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != CmdStudy && E.Command != CmdInspect) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            if (E.Command == CmdStudy) Study(E.Actor); else Inspect(E.Actor);
            return false;
        }
        public void Inspect(GameObject actor)
        {
            var t = QebMa.Model.Tech(TechId); var m = QebMa.Of(actor); if (t == null || m == null || !actor.IsPlayer()) return;
            m.See(t.Id); Popup.Show(QebMaUi.Describe(actor, t, true));
        }
        public void Study(GameObject actor)
        {
            if (actor == null || !actor.IsPlayer()) return;   // studying is a player action (it drives the player's ongoing action); non-player cultivators learn through QebMa.Learn
            var cv = actor == null ? null : actor.GetPart<QebCultivation>(); var t = QebMa.Model.Tech(TechId); var m = QebMa.Of(actor);
            if (cv == null || !cv.Started || t == null || m == null) { if (actor != null && actor.IsPlayer()) Popup.ShowFail("The diagrams swim; you cannot make sense of them."); return; }
            if (m.Knows(t.Id)) { if (actor.IsPlayer()) Popup.Show("You already know " + t.Name + ". The manual need not be used up; it may be sold."); return; }
            if (actor.AreHostilesNearby()) { if (actor.IsPlayer()) Popup.ShowFail("You cannot study with enemies close by."); return; }
            int need = QebMaStudying.Need(actor, t), done = m.StudyDone(t.Id), left = Math.Max(0, need - done);
            string body = QebMaUi.Describe(actor, t, true) + "\nStudy needs " + need + " turns for you" + (done > 0 ? " (" + done + " done)" : "") + ": the grade sets it, your Intelligence shortens it, and a technique above your realm takes half again as long per realm short.";
            if (actor.IsPlayer() && Popup.ShowYesNo(body + "\n\nBegin to study now? (about " + left + " turns; stops when an enemy comes near or you are hurt; progress is kept)") != DialogResult.Yes) return;
            XRL.Messages.MessageQueue.AddPlayerMessage("{{c|You open the manual of " + t.Name + " and begin to study it (" + left + " turns remain).}}");
            AutoAct.Setting = ""; AutoAct.Action = new QebMaStudying { Id = t.Id };
            actor.UseEnergy(1000, "Study");   // settling in takes the turn the command was given in: the game starts an ongoing action at the beginning of the next turn (found in the first native run: without this the study waited for a keypress, which interrupted it)
        }
    }
}
