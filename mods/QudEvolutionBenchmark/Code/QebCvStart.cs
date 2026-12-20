// v0.9.0 Human Cultivation Foundations + v0.9.1 Cultivation Scriptures - the start of a Human Cultivator's path and the scripture item (study, take up).
//
// WHEN: the first turn of a new Human Cultivator (QebCultivation.HandleEvent(BeginTakeActionEvent), guarded by the saved Started flag,
//   so loading a save, re-entering a zone or reinstalling the mod can never run it twice). Character creation itself stays the game's own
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
        public static void Run(QebCultivation cv)
        {
            var p = cv.ParentObject; var M = QebCv.Model; lastFatePick = -1;
            var origin = M.OriginBySubtype(p.GetSubtype()) ?? M.Origin("wanderer");
            var note = new StringBuilder();
            cv.OriginId = origin.Id; cv.Stage = origin.Stage;
            cv.Seed = ((long)Stat.Random(1, 2000000000) << 20) ^ (long)Stat.Random(1, 1000000) ^ XRLCore.CurrentTurn;
            // v0.9.1: talent and scripture are chosen, then REVIEWED (origin, talent effects, scripture grade and properties, sect, benefits) and may be chosen again.
            // "Let fate decide" is rolled once: choosing again keeps the rolled talent, so reviewing is never a re-roll.
            int fate = -1, quality; string sid; int talent;
            while (true)
            {
                talent = ChooseTalent(M, ref fate);
                sid = ChooseScripture(M, origin, out quality);
                if (Review(M, origin, talent, sid, quality)) break;
            }
            cv.Talent = talent; cv.StateSchema = 2;
            note.Append("talent " + M.Talents[cv.Talent].Id);
            cv.SetScripture(sid, quality);
            note.Append("; scripture " + sid + " quality " + M.Qualities[quality].Name);
            string where = "";
            if (origin.Sect.Length > 0)
            {
                var def = QebSects.Get(origin.Sect); string refusal = null;
                try { QebSects.EnsureSeats(); } catch (Exception x) { MetricsManager.LogError("QebCvStart.EnsureSeats: " + x); }
                if (def != null && QebSects.Enroll(p, def, out refusal))
                {
                    cv.Grant("enrolled." + def.Id); note.Append("; enrolled in " + def.Id);
                    where = Place(p, def);
                    note.Append("; placed: " + where);
                }
                else note.Append("; NOT enrolled (" + (refusal ?? "sect unavailable") + ")");
            }
            else if (origin.Id == "heir") GrantHeirItems(cv, p, sid, 2, note);
            cv.ApplyEffects();
            cv.SE = 0; cv.Progress = 0; cv.Started = true; cv.StartNote = note.ToString();
            QebCv.Say("{{Y|Your path begins: " + origin.Name + ", " + QebCvMath.StageName(cv.Stage) + ".}}");
            Intro(cv, origin, where);
        }

        static string TalentLine(QebCvTalent t) { return "absorbs Qi x" + t.Absorb.ToString("0.##") + ", holds x" + t.Capacity.ToString("0.##") + ", major breakthroughs +" + t.Chance + " points"; }

        static int ChooseTalent(QebCvModel M, ref int fate)
        {
            var labels = new List<string>();
            var icons = new List<IRenderable>();
            foreach (var t in M.Talents) { labels.Add("{{W|" + t.Name + "}}\n{{y|" + t.Text + " (" + TalentLine(t) + ".)}}"); icons.Add(new Renderable("QEB/Cultivation/talent_" + t.Id + ".png", " ", "&y", null, 'W')); }
            icons.Add(new Renderable("QEB/Cultivation/realm_sun.png", " ", "&y", null, 'W'));
            labels.Add("{{c|Let fate decide}}\n{{y|Mortal " + M.Talents[0].Weight + "%, Earth " + M.Talents[1].Weight + "%, Sky " + M.Talents[2].Weight + "%, Heaven " + M.Talents[3].Weight + "%.}}");
            int pick = Popup.PickOption("Spiritual talent",
                "Your spirit root decides how readily Qi comes to you: how fast you absorb it, how much you can hold, and how often a major breakthrough succeeds. It never limits how far you can go.\n\nChoose your talent, or leave it to fate.",
                Options: labels, Icons: icons, AllowEscape: false, RespectOptionNewlines: true);
            if (pick >= 0 && pick < M.Talents.Count) return pick;
            if (fate < 0) fate = Weighted(M);
            return fate;
        }

        /// <summary>The review page of the first-turn flow: everything chosen, in one place, with the option to choose again.</summary>
        static bool Review(QebCvModel M, QebCvOrigin origin, int talent, string sid, int quality)
        {
            var t = M.Talents[talent]; var s = M.Scripture(sid); var sb = new StringBuilder();
            sb.Append("{{W|" + origin.Name + "}}   starts at {{W|" + QebCvMath.StageName(origin.Stage) + "}}\n" + origin.Text + "\n\n");
            sb.Append("Talent: {{W|" + t.Name + "}} - " + TalentLine(t) + ". It never caps a realm.\n");
            if (s != null) sb.Append("Scripture: {{W|" + s.Name + "}} - " + QebCvUi.Brief(s, quality) + "\n");
            if (origin.Sect.Length > 0) { var d = QebSects.Get(origin.Sect); if (d != null) sb.Append("Sect: {{W|" + d.Name + "}}, outer disciple (rank 1): its token, its standing and its seat; you will be placed at its gates.\n"); }
            else if (origin.Id == "heir") sb.Append("Keepsakes: the family jade pendant and a physical copy of the scripture (it is yours to keep or sell once you know it).\n");
            else sb.Append("No sect: you may apply to any house later; independent scriptures are found on the road, in shops and in old places.\n");
            sb.Append("\nOrdinary character level, skills, attributes and equipment are the game's own; cultivation is a second, separate progress.");
            int pick = Popup.PickOption("Your path", sb.ToString(), Options: new List<string> { "{{W|Begin this path}}", "{{c|Choose again}}" }, AllowEscape: false, RespectOptionNewlines: true, MaxWidth: 90);
            return pick != 1;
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
            var starters = new List<QebCvScripture>(); foreach (var s in M.Scriptures) if (s.Starter && s.Sect.Length == 0) starters.Add(s);
            var labels = new List<string>(); var icons = new List<IRenderable>();
            foreach (var s in starters) icons.Add(new Renderable(s.Tile, " ", "&y", null, 'W'));
            icons.Add(new Renderable("QEB/Cultivation/realm_dot.png", " ", "&y", null, 'W'));
            foreach (var s in starters) labels.Add("{{W|" + s.Name + "}}\n{{y|" + s.Text + " (" + QebCvUi.Brief(s, quality) + ")}}");
            labels.Add("{{c|Whichever comes to hand}}");
            int pick = Popup.PickOption(origin.Id == "heir" ? "Your family's scripture" : "The scripture you found on the road",
                origin.Id == "heir" ? "Every family of standing keeps one scripture and hands it down. Which is yours? (It is of Fine quality: it was copied by careful hands.)"
                    : "A wanderer learns from whatever scripture crosses the road. Which one did you take up?",
                Options: labels, Icons: icons, AllowEscape: false, RespectOptionNewlines: true);
            if (pick < 0 || pick >= starters.Count) pick = lastFatePick = lastFatePick >= 0 ? lastFatePick : Stat.Random(0, starters.Count - 1);
            return starters[pick].Id;
        }

        static string Place(GameObject p, QebSectDef def)
        {
            try
            {
                QebSects.EnsureSeats();
                string zone = QebSects.SeatZoneId(def.Id);
                if (zone == null) return "no seat built; stayed where the game started you";
                bool ok = false;
                try { ok = p.ZoneTeleport(zone, 40, 20, null, null, null, null, "You arrive at the gates of " + def.Name + ".", true); } catch (Exception) { ok = false; }
                if (!ok) { try { ok = p.ZoneTeleport(zone, -1, -1, null, null, null, null, "You arrive at the gates of " + def.Name + ".", true); } catch (Exception) { ok = false; } }
                return ok ? zone : "teleport failed; stayed where the game started you";
            }
            catch (Exception x) { MetricsManager.LogError("QebCvStart.Place: " + x); return "placement error: " + x.Message; }
        }

        static void GrantHeirItems(QebCultivation cv, GameObject p, string scriptureId, int quality, StringBuilder note)
        {
            if (!cv.Grant("heir.items")) return;
            try
            {
                var pendant = GameObject.Create("QEB_Cv_JadePendant"); if (pendant != null) p.ReceiveObject(pendant);
                var book = MakeScripture(scriptureId, quality); if (book != null) p.ReceiveObject(book);
                note.Append("; heirlooms granted");
            }
            catch (Exception x) { MetricsManager.LogError("QebCvStart.Heir: " + x); }
        }

        public static GameObject MakeScripture(string id, int quality)
        {
            var s = QebCv.Model.Scripture(id); if (s == null) return null;
            var o = GameObject.Create(s.Blueprint); if (o == null) return null;
            var part = o.GetPart<QebScripture>(); if (part != null) part.Quality = quality;
            return o;
        }

        static void Intro(QebCultivation cv, QebCvOrigin origin, string where)
        {
            var M = QebCv.Model; var sc = cv.ScriptureDef;
            var sb = new StringBuilder();
            sb.Append("{{W|" + origin.Name + "}}\n" + origin.Text + "\n\n");
            sb.Append("Stage: {{W|" + QebCvMath.StageName(cv.Stage) + "}}\nTalent: {{W|" + M.Talents[cv.Talent].Name + "}}\nScripture: {{W|" + (sc == null ? "none" : sc.Name) + "}}");
            if (origin.Sect.Length > 0) { var d = QebSects.Get(origin.Sect); if (d != null && QebSects.Member() == d.Id) sb.Append("\nSect: {{W|" + d.Name + "}} (" + QebSects.RankName(d, QebSects.Rank()) + ")"); }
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
            var book = MakeScripture(id, 1); if (book == null) return;   // the grant is recorded only once the book exists
            if (!cv.Grant("rank." + id)) return;
            cv.Discover(id); player.ReceiveObject(book);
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
            int stones = QebSects.CountItem(actor, "QEB_Cv_SpiritStone");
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
            if (cv.Boost >= R.StoneCap) { if (E.Actor.IsPlayer()) Popup.ShowFail("You already hold all the Qi you can use."); return false; }
            ParentObject.SplitFromStack();
            cv.Boost = Math.Min(R.StoneCap, cv.Boost + R.StoneTurns);
            ParentObject.Obliterate();
            QebCv.Say("{{C|The spirit stone crumbles and its Qi settles into you: " + cv.Boost + " turns of doubled absorption.}}");
            E.Actor.UseEnergy(1000, "Item");
            return false;
        }
    }
}
