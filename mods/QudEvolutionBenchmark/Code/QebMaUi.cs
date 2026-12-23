using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ConsoleLib.Console;
using Qud.UI;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

// v0.9.2 Spiritual Martial Arts: the player's screens (Alt+C -> Spiritual martial arts), the aiming picker and the starter choice. Presentation and input only: every
// decision that changes the game goes through QebMa (the engine), which an NPC cultivator will call without any of this.
namespace QudEvolutionBenchmark
{
    public static class QebMaUi
    {
        public static IRenderable Tile(string name) { return QebTint.Icon("QEB/Martial/" + name + ".png"); }
        public static string CatName(char c) { return c == 'O' ? "Offensive" : c == 'D' ? "Defensive" : c == 'E' ? "Evasive" : c == 'S' ? "Sustained" : "Movement"; }
        static string Price(GameObject actor, QebMaTech t) { return t.Sustained ? "+" + QebMaMath.OrbitPlaces(t) + " floating" : N(QebMa.StatsFor(actor, t).SE) + " SE"; }
        static string GradeColor(int g) { return g == 0 ? "y" : g == 1 ? "G" : g == 2 ? "C" : "Y"; }
        public static string Named(QebMaTech t) { return "{{" + GradeColor(t.Grade) + "|" + t.Name + "}}"; }
        static string N(double v) { return ((long)Math.Round(v)).ToString(); }
        static string Pct(double v) { return Math.Round(v * 100.0, 1).ToString("0.#") + "%"; }

        // ------------------------------------------------------------------ aiming
        public static Cell PickAim(GameObject actor, QebMaTech t, QebMaStats s)
        {
            var z = actor.CurrentZone;
            var req = new QebAreaRequest { Actor = actor, Label = t.Name, Range = Math.Max(1, t.Fam.Id == "pierce" ? s.Range : s.Range), Visible = true, Policy = QebPolicy.Discriminating };
            req.Build = c => { var p = QebMa.Plan(actor, t, c); return p.Shape ?? new ApexShape(z, 1); };
            req.Check = c => QebMa.Plan(actor, t, c).Refusal;
            if (t.Fam.Id == "descent") req.Timing = "falls " + QebMa.Model.RI("DescentDelay") + " turns after you cast";
            return QebAreaPicker.Pick(req);
        }

        // ------------------------------------------------------------------ text
        public static string Describe(GameObject actor, QebMaTech t, bool detail)
        {
            var M = QebMa.Model; var g = M.Grades[t.Grade]; var sb = new StringBuilder();
            sb.Append(Named(t)).Append("   {{y|").Append(g.Name).Append(" grade, ").Append(CatName(t.Cat).ToLowerInvariant()).Append(", ").Append(t.El.Label).Append("}}\n");
            sb.Append(t.IsSect ? "{{y|Teaching of the " + (QebSects.Get(t.Sect) == null ? t.Sect : QebSects.Get(t.Sect).Name) + ".}}" : t.Kept ? "{{y|The legacy of an ancient inheritance.}}" : "{{y|An independent technique.}}").Append("\n\n").Append(t.Text).Append("\n");
            if (t.Sustained) { if (actor != null && QebCv.IsCultivator(actor)) sb.Append(QebOrbit.State(actor, t)); return sb.ToString(); }
            if (actor != null && QebCv.IsCultivator(actor))
            {
                var s = QebMa.StatsFor(actor, t); var cv = actor.GetPart<QebCultivation>();
                sb.Append("\n{{W|For you now}}: costs ").Append(N(s.SE)).Append(" spiritual energy (you hold ").Append(N(cv.SE)).Append("), recovers in ").Append(s.Cd).Append(" turns");
                if (s.Range > 0) sb.Append(", reaches ").Append(s.Range).Append(" cells"); if (s.Radius > 0) sb.Append(", radius ").Append(s.Radius); sb.Append(".\n");
                if (s.Amount > 0) sb.Append("Each blow: about ").Append(N(s.Amount)).Append(" ").Append(s.DType.ToLowerInvariant()).Append(" damage before your realm multiplies it (").Append(QebCvMath.RealmNames[cv.Major]).Append(": x").Append(cv.OffenceG(QebBodyCore.Bodily(s.DType)).ToString("0.#")).Append(" against ordinary creatures).\n");
                if (s.PoolFrac > 0) sb.Append("Absorbs up to ").Append(Pct(s.PoolFrac)).Append(" of your hit points for ").Append(s.Dur).Append(" turns.\n");
                if (s.ReducePct > 0) sb.Append("Blows are reduced by ").Append((int)s.ReducePct).Append("% for ").Append(s.Dur).Append(" turns.\n");
                if (s.ResistPct > 0) sb.Append((int)s.ResistPct).Append("% resistance to ").Append(s.Ward).Append(" harm for ").Append(s.Dur).Append(" turns.\n");
                if (s.HealFrac > 0) sb.Append("Restores ").Append(Pct(s.HealFrac)).Append(" of your hit points over ").Append(s.Dur).Append(" turns.\n");
                if (s.NegatePct > 0) sb.Append("Up to ").Append(s.Charges).Append(" blows may be turned aside (about ").Append(s.NegatePct).Append("% against an equal).\n");
                if (s.Dv > 0 && t.Fam.Id != "slip") sb.Append("Dodge +").Append(s.Dv).Append(" for ").Append(s.Dur).Append(" turns.\n");
                if (s.DeflectPct > 0) sb.Append("Up to ").Append(s.Charges).Append(" missiles turned aside (").Append(s.DeflectPct).Append("% each).\n");
                if (s.DotTotal > 0) sb.Append("The wound keeps bleeding for about ").Append(N(s.DotTotal)).Append(" more over ").Append(s.DotTicks).Append(" turns.\n");
                var mart = QebMa.Peek(actor); int ms = mart == null ? 0 : M.MasteryStage(t.Grade, mart.Points(t.Id));
                sb.Append("Mastery: {{Y|").Append(M.Mastery[ms].Name).Append("}}");
                if (mart != null && ms < M.Mastery.Count - 1) sb.Append(" (").Append(N(mart.Points(t.Id))).Append(" of ").Append(N(M.MasteryPoints(t.Grade, ms + 1))).Append(" points)");
                sb.Append("\n");
                string why = QebMa.Eligibility(actor, t, false); if (why != null && (mart != null && mart.Knows(t.Id))) sb.Append("{{r|Cannot use now: ").Append(why).Append("}}\n");
                else if (mart == null || !mart.Knows(t.Id)) sb.Append("{{y|Needs the ").Append(QebCvMath.RealmNames[g.MinMajor]).Append(" realm to use.}}\n");
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ the main screen
        public static void Open(GameObject actor)
        {
            var mart = QebMa.Of(actor); if (mart == null) return; int last = 0;
            while (true)
            {
                var carried = Carried(actor);
                var opts = new List<string>
                {
                    "{{W|Loadout}} (" + mart.SlotIds().Count + " of " + QebMa.Model.RI("SlotMax") + ")\n{{y|Choose which techniques are ready as abilities.}}",
                    "{{W|Known techniques}} (" + mart.KnownCount + ")\n{{y|Read what each does for you now and how well you have mastered it.}}",
                    "{{W|Manuals you carry}} (" + carried.Count + ")\n{{y|Study a technique manual. Studying takes time and is interrupted by danger.}}",
                    "{{W|Catalogue}}\n{{y|Every technique you have met or learned.}}",
                    "{{W|How it works}}"
                };
                var keys = new List<char> { 'l', 'k', 'm', 'c', 'h' };
                var icons = new List<IRenderable> { Tile("ma_slot_full"), Tile("ma_mastery_2"), Tile("ma_study"), Tile("cat_O"), Tile("skill_martial") };
                int pick = Popup.PickOption("Spiritual martial arts", Status(actor, mart), Options: opts, Hotkeys: keys, Icons: icons, IntroIcon: Tile("skill_martial"), AllowEscape: true, RespectOptionNewlines: true, DefaultSelected: last, MaxWidth: 90);
                if (pick < 0) return; last = pick;
                if (pick == 0) Loadout(actor, mart);
                else if (pick == 1) Known(actor, mart);
                else if (pick == 2) { Manuals(actor, carried); if (XRL.World.Capabilities.AutoAct.IsActive()) return; }
                else if (pick == 3) Catalogue(actor, mart);
                else Help();
            }
        }
        static string Status(GameObject actor, QebMartial mart)
        {
            var cv = actor.GetPart<QebCultivation>();
            return "Spiritual energy: {{C|" + N(cv.SE) + " / " + N(cv.Capacity()) + "}}   Realm: {{W|" + cv.StageName + "}}\nTechniques known: " + mart.KnownCount + " of " + QebMa.Model.Techs.Count + ". Techniques spend the same spiritual energy as cultivation; scripture mastery and technique mastery are separate." + Next(mart, Carried(actor).Count);
        }
        /// <summary>v0.9.7 (O6): what to do next, while nothing is ready to use; empty otherwise.</summary>
        public static string Next(QebMartial mart, int manuals)
        {
            if (mart.KnownCount == 0) return "\n{{W|Next:}} " + (manuals > 0 ? "study the manual you carry." : "find or buy a technique manual, or let a sect teach you.");
            return mart.SlotIds().Count == 0 ? "\n{{W|Next:}} put a technique into the loadout; only there it is ready to use." : "";
        }

        static void Help()
        {
            Popup.Show("{{W|Spiritual martial arts}}\n\nA technique is learned from a manual (found, bought, taught by a sect or won in a hidden realm), then equipped as an ability. It spends spiritual energy and a cooldown, and its power comes from your level, its grade (Mortal, Earth, Sky, Heaven) and your mastery of it.\n\n" +
                "{{W|Your realm}} multiplies the damage of every blow you strike, techniques included, exactly once; techniques never add a second realm multiplier. Barriers, stances, wards and evasions are bounded instead, so no realm makes you untouchable.\n\n" +
                "{{W|Slots}}: one guard technique (barrier, stance or riposte), one ward, one mend and one evasion can be active at a time. A refused or cancelled technique costs nothing.\n\n{{W|Orbit methods}} are never cast. While one is in the loadout and its realm is reached, one to four more things can float around you, by its grade; only the best one counts. If a place goes, what floated there returns to your pack; a thing that would perish or cannot be taken off keeps its place until it is gone.\n\nMovement techniques never carry you through stairs, gates or doors that are shut, and never out of the area.");
        }

        // ------------------------------------------------------------------ loadout
        static void Loadout(GameObject actor, QebMartial mart)
        {
            var M = QebMa.Model; int last = 0;
            while (true)
            {
                var slots = mart.SlotIds(); var opts = new List<string>(); var icons = new List<IRenderable>(); int max = M.RI("SlotMax");
                for (int i = 0; i < max; i++)
                {
                    if (i < slots.Count) { var t = M.Tech(slots[i]); opts.Add((i + 1) + ". " + Named(t) + "  {{y|" + CatName(t.Cat).ToLowerInvariant() + ", " + Price(actor, t) + "}}\n{{y|Select to unequip.}}"); icons.Add(Tile(t.Tile.Substring("QEB/Martial/".Length).Replace(".png", ""))); }
                    else { opts.Add((i + 1) + ". {{K|empty}}\n{{y|Select to equip a known technique.}}"); icons.Add(Tile("ma_slot_empty")); }
                }
                int pick = Popup.PickOption("Loadout", "Equipped techniques are ready as abilities on your ability bar (Spiritual Martial Arts). Orbit methods need no ability: they work by themselves.", Options: opts, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, DefaultSelected: last, MaxWidth: 90);
                if (pick < 0) return; last = pick;
                if (pick < slots.Count) { QebMa.Unequip(actor, slots[pick]); continue; }
                var free = mart.KnownIds().Where(id => !slots.Contains(id)).Select(id => M.Tech(id)).Where(t => t != null).OrderBy(t => t.Cat).ThenByDescending(t => t.Grade).ToList();
                if (free.Count == 0) { Popup.Show("You know no technique that is not already equipped."); continue; }
                var o2 = free.Select(t => Named(t) + "  {{y|" + M.Grades[t.Grade].Name + " " + CatName(t.Cat).ToLowerInvariant() + ", " + Price(actor, t) + "}}").ToList();
                var ic2 = free.Select(t => Tile(t.Tile.Substring("QEB/Martial/".Length).Replace(".png", ""))).ToList();
                int p2 = Popup.PickOption("Equip", "Choose a technique.", Options: o2, Icons: ic2, AllowEscape: true, MaxWidth: 90);
                if (p2 < 0) continue;
                string why = QebMa.Equip(actor, free[p2].Id); if (why != null) Popup.ShowFail(why);
            }
        }

        // ------------------------------------------------------------------ known techniques and catalogue
        static void Known(GameObject actor, QebMartial mart)
        {
            var M = QebMa.Model; int last = 0;
            while (true)
            {
                var list = mart.KnownIds().Select(id => M.Tech(id)).Where(t => t != null).OrderBy(t => t.Cat).ThenByDescending(t => t.Grade).ThenBy(t => t.Name).ToList();
                if (list.Count == 0) { Popup.Show("You know no technique yet."); return; }
                var opts = list.Select(t => Named(t) + "  {{y|" + M.Grades[t.Grade].Name + " " + CatName(t.Cat).ToLowerInvariant() + (t.Sustained ? "" : ", " + M.Mastery[M.MasteryStage(t.Grade, mart.Points(t.Id))].Name) + (mart.Equipped(t.Id) ? ", equipped" : "") + "}}").ToList();
                var icons = list.Select(t => Tile(t.Tile.Substring("QEB/Martial/".Length).Replace(".png", ""))).ToList();
                int pick = Popup.PickOption("Known techniques", "Select one to read it.", Options: opts, Icons: icons, AllowEscape: true, DefaultSelected: last, MaxWidth: 90);
                if (pick < 0) return; last = pick;
                Popup.Show(Describe(actor, list[pick], true));
            }
        }

        static void Catalogue(GameObject actor, QebMartial mart)
        {
            var M = QebMa.Model; int last = 0;
            while (true)
            {
                var list = M.Techs.OrderBy(t => t.Grade).ThenBy(t => t.Cat).ThenBy(t => t.Name).ToList();
                var opts = new List<string>(); var icons = new List<IRenderable>();
                foreach (var t in list)
                {
                    bool know = mart.Knows(t.Id), seen = know || mart.IsSeen(t.Id);
                    opts.Add(seen ? Named(t) + "  {{y|" + M.Grades[t.Grade].Name + " " + CatName(t.Cat).ToLowerInvariant() + (know ? ", known" : ", met") + "}}" : "{{K|Unmet technique}}  {{y|" + M.Grades[t.Grade].Name + " " + CatName(t.Cat).ToLowerInvariant() + "}}");
                    icons.Add(seen ? Tile(t.Tile.Substring("QEB/Martial/".Length).Replace(".png", "")) : Tile("ma_slot_empty"));
                }
                int pick = Popup.PickOption("Catalogue (" + M.Techs.Count + " techniques; " + mart.KnownCount + " learned)", "Techniques you have not met are shown only by grade and kind; where to find them is for you to discover.", Options: opts, Icons: icons, AllowEscape: true, DefaultSelected: last, MaxWidth: 90);
                if (pick < 0) return; last = pick;
                var tt = list[pick]; if (mart.Knows(tt.Id) || mart.IsSeen(tt.Id)) Popup.Show(Describe(actor, tt, true)); else Popup.Show("You have not yet met this technique. Grade: " + M.Grades[tt.Grade].Name + ". Kind: " + CatName(tt.Cat) + ".");
            }
        }

        static List<GameObject> Carried(GameObject actor)
        {
            var l = new List<GameObject>(); try { foreach (var o in actor.Inventory.GetObjectsDirect()) if (o.HasPart<QebTechnique>()) l.Add(o); } catch (Exception) { } return l;
        }
        static void Manuals(GameObject actor, List<GameObject> carried)
        {
            if (carried.Count == 0) { Popup.Show("You carry no technique manual."); return; }
            var M = QebMa.Model; var mart = QebMa.Of(actor);
            var opts = carried.Select(o => { var t = M.Tech(o.GetPart<QebTechnique>().TechId); return t == null ? "unreadable manual" : Named(t) + "  {{y|" + M.Grades[t.Grade].Name + " " + CatName(t.Cat).ToLowerInvariant() + (mart.Knows(t.Id) ? ", known" : "") + "}}"; }).ToList();
            int pick = Popup.PickOption("Manuals you carry", "Select a manual to study or inspect it.", Options: opts, AllowEscape: true, MaxWidth: 90);
            if (pick < 0) return; carried[pick].GetPart<QebTechnique>().Study(actor);
        }

        // ------------------------------------------------------------------ the first technique
        public static QebMaTech ChooseStarter(List<QebMaTech> opts)
        {
            var M = QebMa.Model; var o = opts.Select(t => Named(t) + "  {{y|" + CatName(t.Cat).ToLowerInvariant() + ", " + t.El.Label + "}}\n{{y|" + t.Text + "}}").ToList();
            var icons = opts.Select(t => Tile(t.Tile.Substring("QEB/Martial/".Length).Replace(".png", ""))).ToList();
            int pick = Popup.PickOption("Your first technique", "No sect has taught you a technique, so a wandering master's lesson is the one you remember best. Choose one; others can be found, bought or learned from a sect later.", Options: o, Icons: icons, AllowEscape: false, RespectOptionNewlines: true, MaxWidth: 90);
            return pick < 0 || pick >= opts.Count ? null : opts[pick];
        }
    }

    // ------------------------------------------------------------------ presentation: Celestial Effects first, the pixel sequence when it does not take the cast
    public static class QebMaFx
    {
        static string Color(QebMaTech t) { switch (t.Element) { case "fire": return "R"; case "ice": case "water": return "C"; case "lightning": return "Y"; case "wood": return "G"; case "blood": return "r"; case "yin": case "shadow": case "void": return "m"; case "light": return "W"; case "metal": return "y"; default: return "w"; } }
        public static void Play(GameObject actor, QebMaTech t, QebMaStats s, Cell from, Cell aim, ApexShape shape, List<GameObject> hit)
        {
            if (QebFxBus.Active && (QebFxEmit.CastMartial(actor, t, QebMa.Context(actor).Stage, QebMa.MasteryOf(actor, t), from, aim, shape, hit) & QebFxTake.TechniqueParticles) != 0) return;
            string c = Color(t);
            if (t.IsArt) QebArsFx.Play(actor, t, from, aim);
            QebSafeFx.Float(actor, t.Name, c[0]);
            if (hit != null) foreach (var h in hit) QebSafeFx.Float(h, "*", c[0]);
        }
        public static void Mark(ApexShape shape, string id)
        {
            var t = QebMa.Named(id); string c = t == null ? "w" : Color(t);
            foreach (var cell in shape.Cells) { try { cell.ParticleBlip("&" + c + "x", 8); } catch (Exception) { } }
        }
    }
}
