// v0.9.0 Human Cultivation Foundations + v0.9.1 Cultivation Scriptures - the start of a Human Cultivator's path and the scripture item (study, take up).
//
// WHEN: the first turn of a new Human Cultivator (QebCultivation.HandleEvent(BeginTakeActionEvent), guarded by the saved Started flag
//   and, while a step is still open, by the game state QebCvStartOpen, so loading a save, re-entering a zone or reinstalling the mod can never run it twice). Character creation itself stays the game's own
//   (genotype, origin subtype, attributes, equipment from the origin's population); the talent and the scripture are chosen in two popups
//   here, before the first move. The start has three parts, each idempotent through QebCultivation.Grant keys:
//     1. talent (chosen or random by weight), scripture (inherited / independent / the sect's introductory scripture)
//     2. outer disciples: QebSects.Enroll (real membership: rank 1, merit 0, token, admission reputation, rival shift) and a placement
//        at the sect's seat through GameObject.ZoneTeleport (the engine picks a free cell when the preferred one is blocked)
//     3. heirs: the family jade pendant and the physical scripture
// NOT DONE HERE: stage bonuses (QebCultivation.ApplyEffects), starting equipment (the game gives it from the subtype's Gear population).
using System;
using System.Collections.Generic;
using System.Text;
using ConsoleLib.Console;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static class QebCvStart
    {
        // The start is a list of steps. A step that fails does not stop the others and is tried again on the next turns, MaxTries times in all; what is done is never done twice.
        const string KOpen = "QebCvStartOpen";      // game state "seed of the character|tries so far|step,step": the steps still open; absent = nothing is missing
        const string OldFailure = "start sequence failed";      // how StartNote begins when v0.9.0 to v0.9.3 gave up at the first error
        const string Repaired = "start completed later";      // ... and after the repair has begun
        const int MaxTries = 3, MaxMisses = 5;
        static XRLGame session; static int misses;      // failed readings of the cultivation data in this session (a loaded game is a new XRLGame); never saved

        static List<string> Open(QebCultivation cv, out int tries)
        {
            tries = 0; string v = The.Game == null ? "" : The.Game.GetStringGameState(KOpen, ""); if (v.Length == 0) return null;
            var f = v.Split('|'); return f.Length == 3 && f[0] == cv.Seed.ToString() && int.TryParse(f[1], out tries) ? new List<string>(f[2].Split(',')) : null;
        }
        public static bool Due(QebCultivation cv) { int n; return !cv.Started || cv.StartNote != null && cv.StartNote.StartsWith(OldFailure, StringComparison.Ordinal) || Waiting(Open(cv, out n)); }
        static bool Waiting(List<string> open) { return open != null && (QebSects.Enabled() || open.Exists(x => x != "join")); }      // "join" alone waits until sects are turned on

        static List<string> Steps(QebCvOrigin origin)
        {
            var l = new List<string> { "choose" };
            if (origin.Sect.Length > 0) { l.Add("enrol"); l.Add("place"); if (origin.Sect == QebBodyCore.TempleSect && QebBodyCore.Enabled()) l.Add("bodybook"); } else if (origin.Id == "heir") { l.Add("pendant"); l.Add("book"); }
            l.Add("effects"); return l;
        }

        /// <summary>A character whose start broke in v0.9.0 to v0.9.3: only the steps whose absence the saved state proves. Not repaired, because it cannot be told from a loss in play: the keepsakes of an heir
        /// with "heir.items" (recorded before they were handed over), the own standing of a disciple whose enrolment broke midway, and the journey to the seat. "join" is the enrolment without that journey.</summary>
        static List<string> Missing(QebCultivation cv, GameObject p, QebCvOrigin origin)
        {
            var l = new List<string>(); bool chosen = cv.Talent >= 0, method = cv.ScriptureDef != null; var g = The.Game;
            if (!chosen || !method) l.Add("choose");
            if (origin.Sect.Length > 0 && !cv.HasGrant("enrolled." + origin.Sect))
            {
                if (chosen && QebSects.Member() == origin.Sect) { if (QebSects.BrokeMidway(p, QebSects.Get(origin.Sect))) { g.SetIntGameState(QebSects.KEnrol, 3); l.Add("join"); } }
                else if (!chosen && !g.HasIntGameState(QebSects.KRank) && QebSects.Applicant().Length == 0) l.Add("join");     // never reached, and no house joined since
            }
            if (origin.Id == "heir" && !cv.HasGrant("heir.items")) { l.Add("pendant"); if (!method) l.Add("book"); }
            if (cv.OriginId.Length == 0) l.Add("effects");      // the data could not be read: origin and starting stage were never set either; Go sets them
            return l;
        }

        /// <summary>Goes on with the start. Without the cultivation data nothing is changed (not started, no note), so it is tried again: MaxMisses times in a session, then after the game is loaded again.</summary>
        public static void Run(QebCultivation cv)
        {
            if (session != The.Game) { session = The.Game; misses = 0; }
            if (misses >= MaxMisses) return;
            try
            {
                if (QebCv.Model.Origins.Count == 0) QebCv.Reset();      // an earlier reading failed and left an empty model: read the file again
                var M = QebCv.Model; var origin = M.OriginBySubtype(cv.ParentObject.GetSubtype()) ?? M.Origin("wanderer"); if (origin == null) throw new InvalidOperationException("no origin in the cultivation data");
                Go(cv, M, origin); misses = 0;
            }
            catch (Exception x)
            {
                MetricsManager.LogError("QebCvStart.Run: " + x);
                if (++misses == MaxMisses) QebCv.Say("{{R|The start of your cultivation cannot be completed now: the mod's data could not be read. It is tried again when you load this game.}}");
            }
        }

        static void Go(QebCultivation cv, QebCvModel M, QebCvOrigin origin)
        {
            var p = cv.ParentObject; lastFatePick = -1; bool begin = !cv.Started, fated = false; int tries;
            if (cv.Seed == 0) cv.Seed = ((long)Stat.Random(1, 2000000000) << 20) ^ (long)Stat.Random(1, 1000000) ^ XRLCore.CurrentTurn;
            bool repair = cv.StartNote.StartsWith(OldFailure, StringComparison.Ordinal);
            var todo = repair ? Missing(cv, p, origin) : Open(cv, out tries) ?? Steps(origin); if (repair || Open(cv, out tries) == null) tries = 0;
            if (begin || cv.OriginId.Length == 0) { cv.OriginId = origin.Id; cv.Stage = begin ? origin.Stage : Math.Max(cv.Stage, origin.Stage); }
            if (repair) cv.StartNote = Repaired;
            bool old = cv.StartNote.StartsWith(Repaired, StringComparison.Ordinal);
            bool last = ++tries >= MaxTries; var note = new List<string>(); if (cv.StartNote.Length > 0) note.Add(cv.StartNote);
            var open = new List<string>();
            foreach (var step in todo)
            {
                bool done = false;
                try { done = Do(step, cv, p, M, origin, open, last, note, ref fated); } catch (Exception x) { MetricsManager.LogError("QebCvStart." + step + ": " + x); }
                if (!done) open.Add(step);
            }
            bool wait = !QebSects.Enabled() && open.Remove("join");      // not a failure and not given up: it costs no try
            if (open.Count > 0 && !last) The.Game.SetStringGameState(KOpen, cv.Seed + "|" + tries + "|" + string.Join(",", open) + (wait ? ",join" : ""));
            else
            {
                if (wait) The.Game.SetStringGameState(KOpen, cv.Seed + "|0|join"); else The.Game.RemoveStringGameState(KOpen);
                if (origin.Id == "heir") cv.Grant("heir.items");
                if (open.Count > 0) note.Add("given up: " + string.Join(",", open));
            }
            cv.StartNote = string.Join("; ", note);
            if (begin && (last || !open.Contains("choose")))
            {
                cv.SE = 0; cv.Progress = 0; cv.Started = true;
                QebCv.Say("{{Y|Your path begins: " + origin.Name + ", " + QebCvMath.StageName(cv.Stage) + ".}}");
                try { Intro(cv, origin); } catch (Exception x) { MetricsManager.LogError("QebCvStart.Intro: " + x); }
            }
            else if (old && todo.Count > 0 && open.Count == 0)
                QebCv.Say(wait ? "{{Y|Your place in your sect waits until cultivation sects are turned on in the options.}}" : "{{Y|What was missing from the beginning of your path has been made good.}}");
            if (last && (fated || open.Count > 0))
                QebCv.Say("{{R|The beginning of your path met an error." + (fated ? " Fate chose for you: " + M.Talents[cv.Talent].Name + ", " + cv.ScriptureDef.Name + "." : "") + (open.Count > 0 ? " Not given: " + string.Join(", ", open.ConvertAll(StepName)) + "." : "") + "}}");
        }

        const string NoHouse = "Sect: {{r|none. Cultivation sects are not active in this game, so your path begins without a house, its token or its seat.}}";
        static string StepName(string step) { switch (step) { case "choose": return "talent and scripture"; case "enrol": case "join": return "the place in your sect"; case "place": return "the journey to its gates"; case "pendant": return "the jade pendant"; case "book": return "the family scripture"; case "bodybook": return "the first body manual"; default: return "the effects of your stage"; } }

        /// <summary>One step; false or an exception = still open. last: the final try, which settles for less instead of failing (fate chooses, goods lie at the feet).</summary>
        static bool Do(string step, QebCultivation cv, GameObject p, QebCvModel M, QebCvOrigin origin, List<string> open, bool last, List<string> note, ref bool fated)
        {
            var def = origin.Sect.Length > 0 ? QebSects.Get(origin.Sect) : null; string refusal = null;
            switch (step)
            {
                case "choose":
                    try { Choose(cv, M, origin); }
                    catch (Exception x) { if (!last) throw; MetricsManager.LogError("QebCvStart.choose: " + x); Fate(cv, M, origin); fated = true; }
                    note.Add("talent " + M.Talents[cv.Talent].Id); note.Add("scripture " + cv.ScriptureId + " quality " + M.Qualities[cv.Quality].Name);
                    return true;
                case "join": if (!QebSects.Enabled()) return false; goto case "enrol";
                case "enrol":
                    try { QebSects.EnsureSeats(); } catch (Exception x) { MetricsManager.LogError("QebCvStart.EnsureSeats: " + x); }
                    if (def == null || !QebSects.Enroll(p, def, out refusal, last)) { note.Add("NOT enrolled (" + (refusal ?? "sect unavailable") + ")"); return true; }     // refused, not failed
                    if (The.Game.HasIntGameState(QebSects.KEnrol)) return false;
                    cv.Grant("enrolled." + def.Id); note.Add("enrolled in " + def.Id); return true;
                case "place":
                    if (def == null || QebSects.Member() != def.Id) return !open.Contains("enrol");      // only a member is brought to the gates
                    bool ok; string where = Place(p, def, out ok); if (ok || last) note.Add("placed: " + where); return ok;
                case "pendant": return QebGoods.Give(p, () => GameObject.Create("QEB_Cv_JadePendant"), "QEB_Cv_JadePendant", last);
                case "book": var s = cv.ScriptureDef; return s != null && QebGoods.Give(p, () => MakeScripture(s.Id, 2), s.Blueprint, last);
                case "bodybook":      // v0.9.4: a new outer disciple of the Temple receives the first body manual
                    if (!QebBodyCore.Enabled() || def == null || QebSects.Member() != def.Id) return !open.Contains("enrol");
                    return QebBodyAcquire.GiveStart(p, cv, last);
                default: if (cv.Talent < 0) return false; cv.ApplyEffects(); return true;
            }
        }

        // v0.9.1: talent and scripture are chosen, then REVIEWED (origin, talent effects, scripture grade and properties, sect, benefits) and may be chosen again.
        // "Let fate decide" is rolled once: choosing again keeps the rolled talent, so reviewing is never a re-roll. What the character already has is kept.
        static void Choose(QebCultivation cv, QebCvModel M, QebCvOrigin origin)
        {
            int fate = -1, quality = cv.Quality, talent = cv.Talent; string sid = cv.ScriptureId; bool method = cv.ScriptureDef != null;
            do
            {
                if (cv.Talent < 0) talent = ChooseTalent(M, ref fate);
                if (!method) sid = ChooseScripture(M, origin, out quality);
            }
            while (!Review(M, origin, talent, sid, quality, !cv.Started));
            Take(cv, talent, sid, quality, method);
        }
        static void Fate(QebCultivation cv, QebCvModel M, QebCvOrigin origin)
        {
            var starters = Starters(M); bool sect = origin.Sect.Length > 0;
            Take(cv, cv.Talent >= 0 ? cv.Talent : Weighted(M), sect ? origin.Sect + "_0" : starters[Stat.Random(0, starters.Count - 1)].Id, origin.Id == "heir" ? 2 : 1, cv.ScriptureDef != null);
        }
        static void Take(QebCultivation cv, int talent, string sid, int quality, bool method) { cv.Talent = talent; cv.StateSchema = 2; if (!method) cv.SetScripture(sid, quality); }
        static List<QebCvScripture> Starters(QebCvModel M) { var l = new List<QebCvScripture>(); foreach (var s in M.Scriptures) if (s.Starter && s.Sect.Length == 0) l.Add(s); return l; }

        static string TalentLine(QebCvTalent t) { return "absorbs Qi x" + t.Absorb.ToString("0.##") + ", holds x" + t.Capacity.ToString("0.##") + ", major breakthroughs +" + t.Chance + " points"; }

        static int ChooseTalent(QebCvModel M, ref int fate)
        {
            var labels = new List<string>();
            var icons = new List<IRenderable>();
            foreach (var t in M.Talents) { labels.Add("{{W|" + t.Name + "}}\n{{y|" + t.Text + " (" + TalentLine(t) + ".)}}"); icons.Add(QebTint.Icon("QEB/Cultivation/talent_" + t.Id + ".png")); }
            icons.Add(QebTint.Icon("QEB/Cultivation/realm_sun.png"));
            labels.Add("{{c|Let fate decide}}\n{{y|Mortal " + M.Talents[0].Weight + "%, Earth " + M.Talents[1].Weight + "%, Sky " + M.Talents[2].Weight + "%, Heaven " + M.Talents[3].Weight + "%.}}");
            int pick = Popup.PickOption("Spiritual talent",
                "Your spirit root decides how readily Qi comes to you: how fast you absorb it, how much you can hold, and how often a major breakthrough succeeds. It never limits how far you can go.\n\nChoose your talent, or leave it to fate.",
                Options: labels, Icons: icons, AllowEscape: false, RespectOptionNewlines: true);
            if (pick >= 0 && pick < M.Talents.Count) return pick;
            if (fate < 0) fate = Weighted(M);
            return fate;
        }

        /// <summary>The review page of the first-turn flow: everything chosen, in one place, with the option to choose again.</summary>
        static bool Review(QebCvModel M, QebCvOrigin origin, int talent, string sid, int quality, bool begin)
        {
            int pick = Popup.PickOption("Your path", ReviewText(M, origin, talent, sid, quality, begin), Options: new List<string> { begin ? "{{W|Begin this path}}" : "{{W|Go on with this path}}", "{{c|Choose again}}" }, AllowEscape: false, RespectOptionNewlines: true, MaxWidth: 90);
            return pick != 1;
        }
        /// <summary>begin: a new character; otherwise a repair, which gives neither the starting stage nor a journey and the keepsakes only where they are proved missing, so nothing of that is promised.</summary>
        static string ReviewText(QebCvModel M, QebCvOrigin origin, int talent, string sid, int quality, bool begin)
        {
            var t = M.Talents[talent]; var s = M.Scripture(sid); var sb = new StringBuilder();
            sb.Append("{{W|" + origin.Name + "}}" + (begin ? "   starts at {{W|" + QebCvMath.StageName(origin.Stage) + "}}" : "") + "\n" + origin.Text + "\n\n");
            sb.Append("Talent: {{W|" + t.Name + "}} - " + TalentLine(t) + ". It never caps a realm.\n");
            if (s != null) sb.Append("Scripture: {{W|" + s.Name + "}} - " + QebCvUi.Brief(s, quality) + "\n");
            if (!begin) return sb.ToString();
            if (origin.Sect.Length > 0 && !QebSects.Enabled()) sb.Append(NoHouse + "\n");
            else if (origin.Sect.Length > 0) { var d = QebSects.Get(origin.Sect); if (d != null) sb.Append("Sect: {{W|" + d.Name + "}}, outer disciple (rank 1): its token, its standing and its seat; you will be placed at its gates.\n"); }
            else if (origin.Id == "heir") sb.Append("Keepsakes: the family jade pendant and a physical copy of the scripture (it is yours to keep or sell once you know it).\n");
            else sb.Append("No sect: you may apply to any house later; independent scriptures are found on the road, in shops and in old places.\n");
            sb.Append("\nOrdinary character level, skills, attributes and equipment are the game's own; cultivation is a second, separate progress.");
            return sb.ToString();
        }
        public static int Weighted(QebCvModel M)
        {
            int total = 0; foreach (var t in M.Talents) total += Math.Max(1, t.Weight);
            int r = Stat.Random(1, total), acc = 0;
            for (int i = 0; i < M.Talents.Count; i++) { acc += Math.Max(1, M.Talents[i].Weight); if (r <= acc) return i; }
            return 0;
        }

        static int lastFatePick = -1;   // 'whichever comes to hand' is rolled once per start, like the talent
        static string ChooseScripture(QebCvModel M, QebCvOrigin origin, out int quality)
        {
            if (origin.Sect.Length > 0) { quality = 1; return origin.Sect + "_0"; }
            quality = origin.Id == "heir" ? 2 : 1;
            var starters = Starters(M);
            var labels = new List<string>(); var icons = new List<IRenderable>();
            foreach (var s in starters) icons.Add(QebTint.Icon(s.Tile));
            icons.Add(QebTint.Icon("QEB/Cultivation/realm_dot.png"));
            foreach (var s in starters) labels.Add("{{W|" + s.Name + "}}\n{{y|" + s.Text + " (" + QebCvUi.Brief(s, quality) + ")}}");
            labels.Add("{{c|Whichever comes to hand}}");
            int pick = Popup.PickOption(origin.Id == "heir" ? "Your family's scripture" : "The scripture you found on the road",
                origin.Id == "heir" ? "Every family of standing keeps one scripture and hands it down. Which is yours? (It is of Fine quality: it was copied by careful hands.)"
                    : "A wanderer learns from whatever scripture crosses the road. Which one did you take up?",
                Options: labels, Icons: icons, AllowEscape: false, RespectOptionNewlines: true);
            if (pick < 0 || pick >= starters.Count) pick = lastFatePick = lastFatePick >= 0 ? lastFatePick : Stat.Random(0, starters.Count - 1);
            return starters[pick].Id;
        }

        /// <summary>Another mod may break after the arrival: what counts is where the player stands.</summary>
        static bool Travel(GameObject p, string zone, int x, int y, QebSectDef def)
        {
            try { if (p.ZoneTeleport(zone, x, y, null, null, null, null, "You arrive at the gates of " + def.Name + ".", true)) return true; } catch (Exception ex) { MetricsManager.LogError("QebCvStart.Travel: " + ex); }
            return p.CurrentZone != null && p.CurrentZone.ZoneID == zone;
        }

        static string Place(GameObject p, QebSectDef def, out bool ok)
        {
            ok = false;
            try
            {
                QebSects.EnsureSeats();
                string zone = QebSects.SeatZoneId(def.Id);
                if (zone == null) { ok = true; return "no seat built; stayed where the game started you"; }
                ok = Travel(p, zone, 40, 20, def) || Travel(p, zone, -1, -1, def);
                return ok ? zone : "teleport failed; stayed where the game started you";
            }
            catch (Exception x) { MetricsManager.LogError("QebCvStart.Place: " + x); return "placement error: " + x.Message; }
        }

        public static GameObject MakeScripture(string id, int quality)
        {
            var s = QebCv.Model.Scripture(id); if (s == null) return null;
            var o = GameObject.Create(s.Blueprint); if (o == null) return null;
            var part = o.GetPart<QebScripture>(); if (part != null) part.Quality = quality;
            return o;
        }

        static void Intro(QebCultivation cv, QebCvOrigin origin)
        {
            var M = QebCv.Model; var sc = cv.ScriptureDef;
            var sb = new StringBuilder();
            sb.Append("{{W|" + origin.Name + "}}\n" + origin.Text + "\n\n");
            sb.Append("Stage: {{W|" + QebCvMath.StageName(cv.Stage) + "}}\nTalent: {{W|" + M.Talents[cv.Talent].Name + "}}\nScripture: {{W|" + (sc == null ? "none" : sc.Name) + "}}");
            if (origin.Sect.Length > 0) { var d = QebSects.Get(origin.Sect); if (d != null && QebSects.Member() == d.Id) sb.Append("\nSect: {{W|" + d.Name + "}} (" + QebSects.RankName(d, QebSects.Rank()) + ")"); }
            if (origin.Sect.Length > 0 && QebSects.Member() != origin.Sect) sb.Append("\n" + (QebSects.Enabled() ? "Sect: {{r|none. The house did not enrol you.}}" : NoHouse));
            sb.Append("\n\nUse {{W|Cultivate}} from your abilities to absorb Qi. Open the Cultivation screen with {{W|" + QebCvUi.KeyHint() + "}}.");
            Popup.Show(sb.ToString());
        }

        /// <summary>Sect rank rewards: a rank-r member of a sect is entrusted with that sect's scripture of grade r-1 (rank 2 Earth, 3 Sky, 4 Heaven) exactly once.</summary>
        public static void OnRank(GameObject player, QebSectDef s, int rank)
        {
            var cv = player == null ? null : player.GetPart<QebCultivation>();
            if (cv == null || !cv.Started || rank < 2 || rank > 4) return;
            string id = s.Id + "_" + (rank - 1);
            if (QebCv.Model.Scripture(id) == null || cv.HasGrant("rank." + id)) return;
            var book = MakeScripture(id, 1); if (book == null) return;
            if (!QebGoods.Hand(player, book) || !cv.Grant("rank." + id)) return;   // the grant is recorded only once the book is handed over
            cv.Discover(id);
            QebCv.Say("{{Y|" + s.Name + " entrusts you with " + QebCv.Model.Scripture(id).Name + ".}}");
        }
    }
}

namespace XRL.World.Parts
{
    /// <summary>A cultivation manual (an item). It is a reusable physical object: studying it takes turns and teaches the method; the book is NOT used up, may be sold once the method is
    /// known, and a second copy never teaches anything twice. It is a cultivation scripture, not an alchemy formula: only the QebCv part reads it.</summary>
    [Serializable]
    public class QebScripture : IPart
    {
        public string ScriptureId = "";
        public int Quality = 1;
        public const string Cmd = "QebCvStudy", CmdTake = "QebCvTakeUp", CmdInsp = "QebCvInspect";

        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID || ID == TakenEvent.ID; }
        public override bool HandleEvent(TakenEvent E)
        {
            try { var cv = E.Actor == null ? null : E.Actor.GetPart<QebCultivation>(); if (cv != null && cv.Started) cv.Discover(ScriptureId); } catch (Exception) { }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            var cv = E.Actor == null ? null : E.Actor.GetPart<QebCultivation>();
            if (cv != null)
            {
                E.AddAction("QebCvInspect", "inspect scripture", CmdInsp, Key: 'i', FireOnActor: false);
                if (cv.Knows(ScriptureId)) { if (cv.ScriptureId != ScriptureId) E.AddAction("QebCvTakeUp", "take up", CmdTake, Key: 't', FireOnActor: false); }
                else E.AddAction("QebCvStudy", "study", Cmd, Key: 's', FireOnActor: false);
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd && E.Command != CmdTake && E.Command != CmdInsp) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            if (E.Command == Cmd) Study(E.Actor); else if (E.Command == CmdTake) TakeUp(E.Actor); else Inspect(E.Actor);
            return false;
        }

        public void Inspect(GameObject actor)
        {
            var cv = actor == null ? null : actor.GetPart<QebCultivation>(); var s = QebCv.Model.Scripture(ScriptureId);
            if (cv == null || s == null || !actor.IsPlayer()) return;
            cv.Discover(s.Id);
            Popup.Show(QebCvUi.Describe(s, Quality) + "\n\n" + QebCvUi.StatusLine(cv, s) + "\n\n" + QebCvUi.Compare(cv, s, Quality));
        }

        /// <summary>Study: shows what the book is and what it needs, then starts the study action (turns pass; interrupted by danger; progress is kept).</summary>
        public void Study(GameObject actor)
        {
            var cv = actor == null ? null : actor.GetPart<QebCultivation>(); var s = QebCv.Model.Scripture(ScriptureId);
            if (cv == null || s == null) { if (actor != null && actor.IsPlayer()) Popup.ShowFail("The characters swim; you cannot make sense of them."); return; }
            if (cv.Knows(s.Id)) { TakeUp(actor); return; }
            string b = cv.StudyBlock(s.Id); if (b != null) { if (actor.IsPlayer()) Popup.ShowFail(b); return; }
            var M = QebCv.Model; int need = cv.StudyNeed(s), done = cv.StudyDoneTurns(s.Id), left = Math.Max(0, need - done);
            int stones = QebGoods.Count(actor, "QEB_Cv_SpiritStone");
            var opts = new List<string> { "{{W|Study}}\n{{y|About " + left + " turns. You stop if an enemy comes near or you are hurt; what you have understood is kept.}}" };
            if (stones > 0 && actor.IsPlayer() && cv.StoneUses(s.Id, stones) > 0) opts.Add("{{W|Study with a spirit stone}}\n{{y|A stone is used up and clears " + M.Rules.StudyStoneTurns + " turns of the text (at most " + (int)(M.Rules.StudyStoneFrac * 100) + "% of the whole).}}");
            opts.Add("{{c|Not now}}");
            string body = QebCvUi.Describe(s, Quality) + "\n\nStudy needs " + need + " turns for you" + (done > 0 ? " (" + done + " done)" : "") + ": the grade sets it; your talent and Intelligence shorten it" + (cv.Major < M.StudyRecMajor[s.Grade] ? ", and you are below the realm this scripture expects, so it takes longer" : "") + ".";
            int pick = actor.IsPlayer() ? Popup.PickOption("Study: " + s.Name, body, Options: opts, IntroIcon: QebCvUi.Tile("scr_" + s.Id), AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90) : 0;
            if (pick < 0 || pick >= opts.Count - 1) return;
            cv.StartStudy(s.Id, pick == 1 ? 1 : 0);
        }

        public void TakeUp(GameObject actor)
        {
            var cv = actor == null ? null : actor.GetPart<QebCultivation>(); var s = QebCv.Model.Scripture(ScriptureId);
            if (cv == null || s == null) return;
            if (!cv.Knows(s.Id)) { Study(actor); return; }
            string b = cv.SwitchBlock(s.Id); if (b != null) { if (actor.IsPlayer()) Popup.ShowFail(b); return; }
            if (actor.IsPlayer() && Popup.ShowYesNo("Take up {{W|" + s.Name + "}} as your scripture?\n\n" + QebCvUi.Compare(cv, s, cv.KnowOf(s.Id).Q) + "\n\nYour Progress is kept; spiritual energy can only fall to what the new method holds; the old scripture's mastery is kept; the new one needs " + QebCv.R.SettleTurns + " turns of cultivation to settle (half absorption, no breakthrough meanwhile). This takes a turn.") != DialogResult.Yes) return;
            string text; if (cv.Activate(s.Id, false, out text)) QebCv.Say("{{Y|" + text + "}}"); else if (actor.IsPlayer()) Popup.ShowFail(text);
        }
    }
}

namespace XRL.World.Parts
{
    /// <summary>A spirit stone: absorb it from the inventory for a stock of boosted cultivation turns. Used up; the boost is spent only while cultivating.</summary>
    [Serializable]
    public class QebSpiritStone : IPart
    {
        public const string Cmd = "QebCvAbsorbStone";
        /// <summary>v1.2.0: the turns that this stone gives: the tag QebStoneTurns of its blueprint, else those of a common spirit stone.</summary>
        public static int TurnsOf(GameObject o) { int n; return o != null && int.TryParse(o.GetTag("QebStoneTurns", ""), out n) && n > 0 ? n : QebCv.R.StoneTurns; }
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID; }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (E.Actor != null && E.Actor.HasPart<QebCultivation>()) E.AddAction("QebCvAbsorbStone", "absorb", Cmd, Key: 'a', FireOnActor: false);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            var cv = E.Actor == null ? null : E.Actor.GetPart<QebCultivation>(); var R = QebCv.R;
            if (cv == null || !cv.Started) return false;
            int turns = TurnsOf(ParentObject);
            if (cv.Boost >= R.StoneCap) { if (E.Actor.IsPlayer()) Popup.ShowFail("You already hold all the Qi you can use."); return false; }
            if (turns > R.StoneTurns && R.StoneCap - cv.Boost < turns / 2) { if (E.Actor.IsPlayer()) Popup.ShowFail("You hold so much Qi that less than half of this stone would fit. It is not used."); return false; }
            ParentObject.SplitFromStack();
            cv.Boost = Math.Min(R.StoneCap, cv.Boost + turns);
            ParentObject.Obliterate();
            QebCv.Say("{{C|The spirit stone crumbles and its Qi settles into you: " + cv.Boost + " turns in which you draw in and refine more Qi.}}");
            E.Actor.UseEnergy(1000, "Item");
            return false;
        }
    }
}
