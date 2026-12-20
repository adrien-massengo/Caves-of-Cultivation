// v0.9.0 Human Cultivation Foundations - the start of a Human Cultivator's path and the scripture item.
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
            var p = cv.ParentObject; var M = QebCv.Model;
            var origin = M.OriginBySubtype(p.GetSubtype()) ?? M.Origin("wanderer");
            var note = new StringBuilder();
            cv.OriginId = origin.Id; cv.Stage = origin.Stage;
            cv.Seed = ((long)Stat.Random(1, 2000000000) << 20) ^ (long)Stat.Random(1, 1000000) ^ XRLCore.CurrentTurn;
            cv.Talent = ChooseTalent(M);
            note.Append("talent " + M.Talents[cv.Talent].Id);
            string sid = ChooseScripture(M, origin, out int quality);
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

        static int ChooseTalent(QebCvModel M)
        {
            var labels = new List<string>();
            var icons = new List<IRenderable>();
            foreach (var t in M.Talents) { labels.Add("{{W|" + t.Name + "}}\n{{y|" + t.Text + "}}"); icons.Add(new Renderable("QEB/Cultivation/talent_" + t.Id + ".png", " ", "&y", null, 'W')); }
            icons.Add(new Renderable("QEB/Cultivation/realm_sun.png", " ", "&y", null, 'W'));
            labels.Add("{{c|Let fate decide}}\n{{y|Mortal " + M.Talents[0].Weight + "%, Earth " + M.Talents[1].Weight + "%, Sky " + M.Talents[2].Weight + "%, Heaven " + M.Talents[3].Weight + "%.}}");
            int pick = Popup.PickOption("Spiritual talent",
                "Your spirit root decides how readily Qi comes to you: how fast you absorb it, how much you can hold, and how often a major breakthrough succeeds. It never limits how far you can go.\n\nChoose your talent, or leave it to fate.",
                Options: labels, Icons: icons, AllowEscape: false, RespectOptionNewlines: true);
            if (pick >= 0 && pick < M.Talents.Count) return pick;
            return Weighted(M);
        }
        public static int Weighted(QebCvModel M)
        {
            int total = 0; foreach (var t in M.Talents) total += Math.Max(1, t.Weight);
            int r = Stat.Random(1, total), acc = 0;
            for (int i = 0; i < M.Talents.Count; i++) { acc += Math.Max(1, M.Talents[i].Weight); if (r <= acc) return i; }
            return 0;
        }

        static string ChooseScripture(QebCvModel M, QebCvOrigin origin, out int quality)
        {
            if (origin.Sect.Length > 0) { quality = 1; return origin.Sect + "_0"; }
            quality = origin.Id == "heir" ? 2 : 1;
            var starters = new List<QebCvScripture>(); foreach (var s in M.Scriptures) if (s.Starter && s.Sect.Length == 0) starters.Add(s);
            var labels = new List<string>(); var icons = new List<IRenderable>();
            foreach (var s in starters) icons.Add(new Renderable(s.Tile, " ", "&y", null, 'W'));
            icons.Add(new Renderable("QEB/Cultivation/realm_dot.png", " ", "&y", null, 'W'));
            foreach (var s in starters) labels.Add("{{W|" + s.Name + "}}\n{{y|" + s.Text + " (" + M.Grades[s.Grade].Name + ", " + s.Element + ", " + M.Specs[s.Spec].Label + ")}}");
            labels.Add("{{c|Whichever comes to hand}}");
            int pick = Popup.PickOption(origin.Id == "heir" ? "Your family's scripture" : "The scripture you found on the road",
                origin.Id == "heir" ? "Every family of standing keeps one scripture and hands it down. Which is yours? (It is of Fine quality: it was copied by careful hands.)"
                    : "A wanderer learns from whatever scripture crosses the road. Which one did you take up?",
                Options: labels, Icons: icons, AllowEscape: false, RespectOptionNewlines: true);
            if (pick < 0 || pick >= starters.Count) pick = Stat.Random(0, starters.Count - 1);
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
            if (QebCv.Model.Scripture(id) == null || !cv.Grant("rank." + id)) return;
            var book = MakeScripture(id, 1); if (book == null) return;
            player.ReceiveObject(book);
            QebCv.Say("{{Y|" + s.Name + " entrusts you with " + QebCv.Model.Scripture(id).Name + ".}}");
        }
    }
}

namespace XRL.World.Parts
{
    /// <summary>A scripture item. Study it (inventory action) to take it up as your scripture; the book is kept, so you can change scripture back.</summary>
    [Serializable]
    public class QebScripture : IPart
    {
        public string ScriptureId = "";
        public int Quality = 1;
        public const string Cmd = "QebCvStudy";

        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID; }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (E.Actor != null && E.Actor.HasPart<QebCultivation>()) E.AddAction("QebCvStudy", "study", Cmd, Key: 's', FireOnActor: false);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd) return base.HandleEvent(E);
            E.RequestInterfaceExit();
            Study(E.Actor);
            return false;
        }

        public void Study(GameObject actor)
        {
            var cv = actor == null ? null : actor.GetPart<QebCultivation>(); var s = QebCv.Model.Scripture(ScriptureId);
            if (cv == null || s == null) { if (actor != null && actor.IsPlayer()) Popup.ShowFail("The characters swim; you cannot make sense of them."); return; }
            if (cv.ScriptureId == s.Id && cv.Quality == Quality) { if (actor.IsPlayer()) Popup.ShowFail("You already practise this scripture."); return; }
            var M = QebCv.Model; var g = M.Grades[s.Grade];
            string cur = cv.ScriptureDef == null ? "none" : cv.ScriptureDef.Name;
            if (actor.IsPlayer() && Popup.ShowYesNo("Take up {{W|" + s.Name + "}} as your scripture?\n\n" + g.Name + ", " + M.Qualities[Math.Max(0, Math.Min(Quality, M.Qualities.Count - 1))].Name + " quality; element " + s.Element + "; " + M.Specs[s.Spec].Label + ".\nYour current scripture: " + cur + ".\n\nYour accumulated Progress is kept. Your spiritual energy is limited to what the new scripture can hold. You may change back at any time by studying the other book.") != DialogResult.Yes) return;
            cv.SetScripture(s.Id, Quality);
            QebCv.Say("{{Y|You take up " + s.Name + ".}}");
            actor.UseEnergy(1000, "Item");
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
