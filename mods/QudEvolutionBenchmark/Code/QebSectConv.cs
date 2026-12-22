using System;
using System.Linq;
using System.Text;
using QudEvolutionBenchmark;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Conversations;
using XRL.World.Parts;

// v0.8.0 Cultivation Sects: conversation glue. One action part (QebSectAct) does every service; one predicate (IfQebSect) shows or hides choices.
// Services run when the player picks the choice (EnterElementEvent): returning false stops the conversation step and the reason is shown, so a refused
// action never changes anything. Every change goes through QebSects (single place, all-or-nothing).
#if !VERSION_1_0
namespace XRL.World.Conversations.Parts
{
    public class QebSectAct : IConversationPart
    {
        public string Do = "", Arg = "";

        public override bool WantEvent(int ID, int Propagation) { return base.WantEvent(ID, Propagation) || ID == EnterElementEvent.ID; }

        static QebSectDef SpeakerSect()
        {
            var sp = The.Speaker; var n = sp == null ? null : sp.GetPart<QebSectNpc>();
            return n == null ? null : QebSects.Get(n.Sect);
        }

        public override bool HandleEvent(EnterElementEvent E)
        {
            try
            {
                var s = SpeakerSect(); var p = The.Player;
                if (s == null || p == null || !QebSects.Enabled()) { Popup.ShowFail("Nothing answers."); return false; }
                string text, refusal;
                switch (Do)
                {
                    case "apply":
                        if (QebSects.Apply(p, s, out refusal) == null) { Popup.ShowFail(refusal); return false; }
                        return base.HandleEvent(E);
                    case "initiate":
                        if (!QebSects.Initiate(p, s, out refusal)) { Popup.ShowFail(refusal); return false; }
                        Popup.Show("You are accepted into " + s.Name + " as " + QebSects.RankName(s, 1) + ". A token is pressed into your hands.\n\n" + QebSects.Status(p));
                        return base.HandleEvent(E);
                    case "withdraw":
                        if (QebSects.Applicant() == s.Id) QebSects.G_ClearApplicant();
                        return base.HandleEvent(E);
                    case "leave":
                        if (Popup.ShowYesNo("Leave " + s.Name + "? You lose your rank and merit and your standing here falls. You may apply again later.") != DialogResult.Yes) return false;
                        QebSects.Leave(p);
                        Popup.Show("You have left " + s.Name + ".");
                        return base.HandleEvent(E);
                    case "token":
                        if (QebSects.Member() != s.Id) { Popup.ShowFail("You are not of this house."); return false; }
                        QebSects.GiveToken(p, s); Popup.Show("A new token is placed in your hands."); return base.HandleEvent(E);
                    case "assign":
                        if (QebSects.NewAssignment(p, s, false, out text) == null) { Popup.ShowFail(text); return false; }
                        Popup.Show("Your assignment:\n\n" + text); return base.HandleEvent(E);
                    case "trial":
                        {
                            string block = QebSects.AdvanceBlock(p, s);
                            if (block != null) { Popup.ShowFail(block); return false; }
                            if (QebSects.TrialPassed(s) && QebSects.Advance(p, s, out text)) { Popup.Show(text); return base.HandleEvent(E); }      // passed earlier, when merit or standing was short
                            if (QebSects.NewAssignment(p, s, true, out text) == null) { Popup.ShowFail(text); return false; }
                            Popup.Show("Your rank trial:\n\n" + text); return base.HandleEvent(E);
                        }
                    case "report":
                        if (!QebSects.CompleteAssignment(p, s, out text)) { Popup.ShowFail(text); return false; }
                        Popup.Show(text + "\n\n" + QebSects.Status(p)); return base.HandleEvent(E);
                    case "abandon":
                        if (QebSects.Current() == null) { Popup.ShowFail("You carry no assignment."); return false; }
                        QebSects.AbandonAssignment(); Popup.Show("The assignment is struck from the ledger. Nothing is lost but the time."); return base.HandleEvent(E);
                    case "donate":
                        if (QebSects.Member() != s.Id) { Popup.ShowFail("Only members may give to the hall."); return false; }
                        if (QebSects.Donate(p, s, Arg, 5, 2, out text) <= 0) { Popup.ShowFail(text); return false; }
                        Popup.Show(text + " (Merit: " + QebSects.Merit() + ")"); return base.HandleEvent(E);
                    case "heal":
                        if (!QebSects.Heal(p, s, out text)) { Popup.ShowFail(text); return false; }
                        Popup.Show(text); return base.HandleEvent(E);
                    case "buy":
                        {
                            int idx; int.TryParse(Arg, out idx);
                            if (QebSects.BuyHall(p, s, idx, out text) == null) { Popup.ShowFail(text); return false; }
                            Popup.Show(text + " (Merit left: " + QebSects.Merit() + ")"); return base.HandleEvent(E);
                        }
                    case "status":
                        Popup.Show(s.Name + "\n\n" + QebSects.Status(p) + "\n\n" + QebSects.TerritoryLine(p)); return base.HandleEvent(E);
                    case "rumor":
                        {
                            var other = QebSects.All.FirstOrDefault(x => x.Id != s.Id && !QebSects.IsKnown(x.Id) && QebSects.SeatZoneId(x.Id) != null);
                            if (other == null) { Popup.Show("\"I have told you every house I know of.\""); return base.HandleEvent(E); }
                            QebSects.Discover(other.Id, "rumor"); Popup.Show("\"Then you should know of " + other.Name + ". Look in your journal.\""); return base.HandleEvent(E);
                        }
                    case "library":
                        QebCvAcquire.Library(p, s); return base.HandleEvent(E);
                    case "bodyteach":
                        QebBodyAcquire.Teach(p, s); return base.HandleEvent(E);      // v0.9.4: the checks and refusals are the action's own
                    case "bodyhall":
                        QebBodyAcquire.Hall(p, s); return base.HandleEvent(E);
                    case "lore":
                        {
                            var pr = (Arg ?? "").Split('|'); var r = QebSects.Realm(pr[0]);
                            if (r == null) { Popup.ShowFail("There is nothing to tell."); return false; }
                            if (pr.Length > 1 && pr[1] == "offer" && !QebSects.HasClue(r))
                            {
                                // an outsider earns the way with an offering (three of the house's own trial goods), never with rank
                                if (!QebGoods.Take(p, s.TrialItem, 3)) { Popup.ShowFail("The hermit asks for an offering first: 3 x " + QebGoods.Name(s.TrialItem) + ". You do not carry that many."); return false; }
                            }
                            QebSects.GiveClue(r, out text); Popup.Show(text); return base.HandleEvent(E);
                        }
                }
                Popup.ShowFail("Nothing happens."); return false;
            }
            catch (Exception ex) { MetricsManager.LogError("QebSectAct " + Do + ": " + ex); return false; }
        }
    }
}

namespace QudEvolutionBenchmark
{
    [HasConversationDelegate]
    public static class QebSectDelegates
    {
        /// <summary>IfQebSect="a,b,c": every term must hold. Terms: enabled, member, other, nonmember, applicant, canapply, hasassign, noassign, assigndone, canadvance,
        /// notoken, rank>=N, service:X, hall:N (offered now), compatible.</summary>
        [ConversationDelegate]
        public static bool IfQebSect(DelegateContext Context)
        {
            try
            {
                var sp = The.Speaker; var np = sp == null ? null : sp.GetPart<QebSectNpc>(); var s = np == null ? null : QebSects.Get(np.Sect);
                if (s == null) return false;
                foreach (var raw in (Context.Value ?? "").Split(','))
                {
                    string t = raw.Trim(); if (t.Length == 0) continue;
                    if (!Term(s, t)) return false;
                }
                return true;
            }
            catch (Exception) { return false; }
        }

        static bool Term(QebSectDef s, string t)
        {
            bool on = QebSects.Enabled();
            if (t == "enabled") return on;
            if (!on) return false;
            string m = QebSects.Member(); var p = The.Player;
            switch (t)
            {
                case "member": return m == s.Id;
                case "other": return m.Length > 0 && m != s.Id;
                case "notmember": return m != s.Id;
                case "nonmember": return m.Length == 0;
                case "applicant": return QebSects.Applicant() == s.Id && m.Length == 0;
                case "canapply": return m.Length == 0 && QebSects.Applicant() != s.Id;
                case "hasassign": { var a = QebSects.Current(); return a != null && a.Sect == s.Id; }
                case "noassign": return QebSects.Current() == null;
                case "assigndone":
                    {
                        var a = QebSects.Current(); if (a == null || a.Sect != s.Id) return false;
                        return a.Kind == "deliver" ? QebGoods.Count(p, a.Item) >= a.N : a.Progress >= a.N;
                    }
                case "canadvance": return m == s.Id && QebSects.AdvanceBlock(p, s) == null && QebSects.Current() == null;
                case "notoken": return m == s.Id && QebGoods.Count(p, s.Token) == 0;
                case "compatible": return QebSects.PathRefusal(p, s) == null;
            }
            if (t.StartsWith("rank>=")) { int n; return m == s.Id && int.TryParse(t.Substring(6), out n) && QebSects.Rank() >= n; }
            if (t.StartsWith("service:")) return s.Services.Contains(t.Substring(8));
            if (t.StartsWith("hall:"))
            {
                int i; if (!int.TryParse(t.Substring(5), out i) || i < 0 || i >= s.Hall.Count) return false;
                var h = s.Hall[i]; return m == s.Id && QebSects.Rank() >= h.Rank && QebSects.Bought(s.Id, h.Item) < h.Limit;
            }
            if (t.StartsWith("clue:")) { var r = QebSects.Realm(t.Substring(5)); return r != null && !QebSects.HasClue(r); }
            return false;
        }
    }
}
#else
namespace XRL.World.Conversations.Parts { public class QebSectAct : IConversationPart { public string Do = "", Arg = ""; } }
namespace QudEvolutionBenchmark
{
    [HasConversationDelegate]
    public static class QebSectDelegates
    {
        [ConversationDelegate] public static bool IfQebSect(DelegateContext Context) { return false; }
    }
}
#endif
