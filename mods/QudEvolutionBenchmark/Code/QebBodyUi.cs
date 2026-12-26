// v0.9.4 Body Cultivation - the player's screens (Cultivation screen -> Body cultivation). Presentation and input only: every change goes through QebBody, QebBodyMedicines
// and QebBodyArts, and every number shown comes from the calculation those use.
using System;
using System.Collections.Generic;
using System.Text;
using ConsoleLib.Console;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static class QebBodyUi
    {
        static QebBodyModel M { get { return QebBodyCore.Model; } }
        static QebBodyRules R { get { return QebBodyCore.R; } }
        public static IRenderable Tile(string name) { return QebTint.Icon("QEB/Body/" + name + ".png"); }
        static string N(double v) { return ((long)Math.Floor(v + 1e-9)).ToString(); }
        static string X(double v) { return v >= 1000 ? ((long)Math.Round(v)).ToString() : v.ToString("0.##"); }

        /// <summary>The body state to show: the real one, or an unattached blank one, so that a screen never creates state.</summary>
        static QebBody View(GameObject p) { return QebBodyCore.Of(p) ?? new QebBody { ParentObject = p, Vigor = QebBodyMath.VigorCap(R, 0), VigorTurn = XRLCore.CurrentTurn }; }

        static string Props(QebBodyMethod m)
        {
            var s = M.Specs[m.Spec]; var l = new List<string>();
            foreach (var id in QebBodyModel.PropIds)
            {
                int bound = id == "av" ? R.PropAvMax : id == "dv" ? R.PropDvMax : id == "move" ? R.PropMoveMax : R.PropResistMax;
                int v = QebBody.Prop(m, s, id, bound); if (v == 0) continue;
                l.Add(id == "av" ? "AV +" + v : id == "dv" ? "DV +" + v : id == "move" ? "move speed +" + v : id + " resistance +" + v);
            }
            return string.Join(", ", l);
        }

        public static string Describe(GameObject p, QebBodyMethod m)
        {
            var g = M.Grades[m.Grade]; var s = M.Specs[m.Spec]; var a = M.ArtOf(m); var body = View(p); var sb = new StringBuilder();
            sb.Append("{{W|").Append(m.Name).Append("}}   {{y|").Append(g.Name).Append(", ").Append(s.Label).Append(", ").Append(m.Element).Append("}}\n\n").Append(m.Text).Append("\n\n");
            sb.Append("Training pace x").Append(X(g.Temper)).Append(", major breakthroughs +").Append(g.Chance).Append(", carries you to the ").Append(M.Realms[Math.Min(g.Ceiling, M.Realms.Count - 1)].Name).Append(" realm.\n");
            sb.Append("Each body realm: ").Append(s.Stat).Append(" +").Append((m.Grade + 1).ToString()).Append("/3.\n");
            string props = Props(m); if (props.Length > 0) sb.Append("While you practise it: ").Append(props).Append(".\n");
            if (s.Durability != 1) sb.Append("Your body withstands x").Append(X(s.Durability)).Append(" more.\n");
            if (s.Offense != 1) sb.Append("Your bodily blows land x").Append(X(s.Offense)).Append(" harder.\n");
            if (s.Regen != 1) sb.Append("Your flesh knits x").Append(X(s.Regen)).Append(" as fast.\n");
            int realm = Math.Max(1, body.Major);
            sb.Append("Body art {{W|").Append(a.Name).Append("}} (from ").Append(M.Realms[1].Name).Append("): ").Append(QebBodyArts.Describe(QebBodyMath.Art(M.KindOf(m), m.Grade, realm, a.Turns)))
              .Append(" at ").Append(M.Realms[realm].Name).Append("; ").Append(a.Vigor).Append(" Vigor, recovers in ").Append(a.Cooldown).Append(" turns.\n");
            if (body.Knows(m.Id))
            {
                var l = QebCv.Model.Mastery; int ms = body.MasteryOf(m.Id);
                if (l.Count > 0) { sb.Append("Mastery: {{Y|").Append(l[ms].Name).Append("}}"); if (ms < l.Count - 1) sb.Append(" (").Append(N(body.Points(m.Id))).Append(" of ").Append(N(QebCv.Model.MasteryPoints(m.Grade, ms + 1))).Append(" points)"); sb.Append('\n'); }
            }
            else
            {
                sb.Append("Study: ").Append(QebBody.StudyNeed(m)).Append(" turns");
                if (body.StudyDoneTurns(m.Id) > 0) sb.Append(" (").Append(body.StudyDoneTurns(m.Id)).Append(" done)");
                int min = R.StudyMinRealm[m.Grade]; if (min > 0) sb.Append("; needs the ").Append(M.Realms[min].Name).Append(" realm of the body or the ").Append(QebCv.Model.Realms[min].Name).Append(" realm of the spirit");
                sb.Append(".\n");
            }
            return sb.ToString();
        }

        /// <summary>The harmony of body and spirit, in words (empty while the body changes nothing).</summary>
        public static string Harmony(GameObject p)
        {
            var body = QebBodyCore.Folding(p); var cv = p.GetPart<QebCultivation>(); if (body == null || cv == null) return "";
            int hi = Math.Max(cv.Stage, body.Stage), lo = Math.Min(cv.Stage, body.Stage), lag = hi - lo; Func<double, string> pct = h => "{{Y|+" + (int)Math.Round((h - 1.0) * 100) + "%}}";
            double spirit = QebBodyMath.Harmony(R, cv.Stage, body.Stage), flesh = QebBodyMath.Harmony(R, body.Stage, cv.Stage);
            string weaker = body.Stage < cv.Stage ? "body" : "spirit";
            string s = "Harmony of body and spirit: " + (Math.Abs(spirit - flesh) < 0.005 ? pct(spirit) + "." : pct(spirit) + " on what the spirit gives, " + pct(flesh) + " on what the body gives.");
            if (lo < R.HarmonyBegin) s += " It grows over the first realm of your " + (cv.Stage == body.Stage ? "two paths" : weaker) + ".";
            if (lag > R.HarmonyFree) s += " {{r|Your " + weaker + " lags " + lag + " steps behind: beyond " + R.HarmonyFree + " the stronger path gains less from it, at " + (R.HarmonyFree + R.HarmonyFade) + " nothing.}}";
            return s;
        }

        public static string Status(GameObject p)
        {
            var body = View(p); var cv = p.GetPart<QebCultivation>(); var sb = new StringBuilder(); var m = body.MethodDef;
            sb.Append("Body: {{W|").Append(body.StageName).Append("}}\n");
            sb.Append("Temper ").Append(N(body.Temper)).Append(" / ").Append(N(body.Need())).Append("    Essence ").Append(N(body.Essence)).Append(" / ").Append(N(body.EssenceCap()))
              .Append("    Vigor ").Append(N(body.VigorNow())).Append(" / ").Append(N(body.VigorCap())).Append('\n');
            sb.Append("Method: ").Append(m == null ? "none (bare exercise, up to the " + M.Realms[R.BareCeiling].Name + " realm)" : "{{W|" + m.Name + "}}" + (body.Mastery == null ? "" : " (" + body.Mastery.Name + ")")).Append('\n');
            double rate = body.Rate();
            sb.Append("A turn of training now: ").Append(rate.ToString("0.##")).Append(" Temper with Essence, ").Append((rate * R.DryFrac).ToString("0.##")).Append(" without");
            if (body.PlaceFactor() > 1) sb.Append(" {{G|(the Temple's lands)}}");
            if (body.Settle > 0) sb.Append(" {{y|(your new method settles in ").Append(body.Settle).Append(" turns)}}");
            sb.Append(".\n");
            if (body.BathLeft > 0) sb.Append("A ").Append(body.BathName).Append(" waits with ").Append(N(body.BathLeft)).Append(" Essence left in it.\n");
            if (cv != null)
            {
                string h = Harmony(p); if (h.Length > 0) sb.Append(h).Append('\n');
                sb.Append("Power: blows and thrown weapons x").Append(X(cv.OffenceG(true))).Append(", other harm x").Append(X(cv.OffenceG())).Append(", harm to you divided by ").Append(X(1.0 / QebCvMath.Ratio(QebCv.R, 1.0, cv.DefenceG())))
                  .Append(" (against an ordinary creature).\n");
            }
            return sb.ToString();
        }

        static string How()
        {
            return "The body is refined beside the spirit, not instead of it.\n\n"
                + "{{W|Temper}} is progress to the next step. Training turns give it. {{W|Essence}} is medicine taken in and not yet worked into the body: with it training runs at full pace, "
                + "without it at " + (int)Math.Round(R.DryFrac * 100) + "%. {{W|Vigor}} is stamina: each training turn and each body art spends it, and it returns by one each turn spent on other things.\n\n"
                + "A {{W|breakthrough}} needs full Temper, " + (int)Math.Round(R.BreakCostMinor * 100) + "% of your Essence capacity (" + (int)Math.Round(R.BreakCostMajor * 100) + "% for a new realm) and half your Vigor. "
                + "A new realm can fail: a sturdy body (Toughness) helps. What the attempt cost is spent, and a failure takes a quarter of the rest.\n\n"
                + "{{W|Strength of body and spirit}}: for damage and toughness the higher of the two paths counts, and two paths kept close strengthen one another. The body drives blows, thrown weapons, "
                + "launchers drawn by Strength and techniques of plain force; fire, frost, lightning, acid, the mind, guns and explosions follow the spirit.";
        }

        // ------------------------------------------------------------------ the screen
        /// <summary>v0.9.7 (O6): the entry selected at first, as on the cultivation screen: the breakthrough when it is possible, else training.</summary>
        public static int First(QebBody body) { return body.BreakBlock() == null ? 1 : 0; }

        /// <summary>True when an action began and every screen should close.</summary>
        public static bool Open(GameObject p)
        {
            string refusal = QebBodyCore.Refusal(p); if (refusal != null) { Popup.ShowFail(refusal); return false; }
            int last = First(View(p));
            while (true)
            {
                var body = View(p); var known = body.KnownIds(); var manuals = Carried(p, o => o.HasPart<QebBodyManual>()); var goods = Carried(p, o => QebBodyMedicines.DoseOf(o) != null);
                string train = body.TrainBlock(), brk = body.BreakBlock();
                var opts = new List<string>
                {
                    "{{W|Train}}\n{{y|" + (train ?? "Spend turns tempering your body. Interrupted when a hostile comes into view or you are hurt.") + "}}",
                    "{{W|Attempt a breakthrough}}\n{{y|" + (brk ?? body.ChancePct() + "% chance; costs " + N(body.Cost()) + " Essence.") + "}}",
                    "{{W|Methods}} (" + known.Count + ")\n{{y|What you have learned; take up another.}}",
                    "{{W|Manuals you carry}} (" + manuals.Count + ")\n{{y|Study a body manual.}}",
                    "{{W|Medicine and cores}} (" + goods.Count + ")\n{{y|Refined blood, baths, pills and body cores.}}",
                    "{{W|How it works}}"
                };
                var keys = new List<char> { 't', 'b', 'm', 'c', 'u', 'h' };
                var icons = new List<IRenderable> { Tile("skill_body"), Tile("realm_" + Math.Min(body.Major, 6)), body.MethodDef == null ? Tile("skill_body") : Tile("art_" + body.MethodDef.Spec), Tile("man_" + StartId()), Tile("blood1"), Tile("skill_body") };
                if (body.BathLeft > 0) { opts.Add("{{W|Lie down in your bath again}}\n{{y|" + N(body.BathLeft) + " Essence is left in the water.}}"); keys.Add('r'); icons.Add(Tile("bath1")); }
                opts.Add("{{c|Back}}"); keys.Add('q'); icons.Add(Tile("skill_body"));
                int pick = Popup.PickOption("Body cultivation", Status(p), Options: opts, Hotkeys: keys, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90, IntroIcon: Tile("realm_" + Math.Min(body.Major, 6)), DefaultSelected: last);
                if (pick < 0 || pick >= keys.Count) return false;
                last = pick;
                switch (keys[pick])
                {
                    case 't': QebBody.StartTraining(p); if (AutoAct.Action is QebBodyTraining) return true; break;
                    case 'b':
                        {
                            if (brk != null) { Popup.ShowFail(brk); break; }
                            if (Popup.ShowYesNo("Attempt the breakthrough from " + body.StageName + "?\n\nChance " + body.ChancePct() + "%. It costs " + N(body.Cost()) + " Essence, paid before the attempt. A failure costs "
                                + (int)Math.Round(R.FailTemperLoss * 100) + "% of your Temper and remaining Essence, wounds you and needs " + R.FailLockoutTurns + " turns of rest.") != DialogResult.Yes) break;
                            var real = QebBodyCore.Of(p); if (real == null) break;
                            string text; real.TryBreakthrough(out text); Popup.Show(text); last = First(real); break;      // as the spiritual one: no turn passes
                        }
                    case 'm': if (Methods(p)) return true; break;
                    case 'c': if (Manuals(p, manuals)) return true; break;
                    case 'u': if (Goods(p, goods)) return true; break;
                    case 'h': Popup.Show(How(), "Body cultivation"); break;
                    case 'r': if (QebBodyMedicines.Soak(p)) return true; break;
                    default: return false;
                }
            }
        }

        static string StartId() { return QebBodyAcquire.StartMethod; }
        static List<GameObject> Carried(GameObject p, Func<GameObject, bool> which)
        {
            var l = new List<GameObject>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            if (p.Inventory != null) foreach (var o in p.Inventory.GetObjectsDirect()) if (o != null && !o.IsTemporary && which(o) && seen.Add(o.Blueprint)) l.Add(o);
            return l;
        }

        static bool Methods(GameObject p)
        {
            var body = QebBodyCore.Of(p); var ids = body == null ? new List<string>() : body.KnownIds();
            if (ids.Count == 0) { Popup.Show("You have learned no method yet. Study a manual: merchants sell some, houses teach their own, and hidden places keep the rest."); return false; }
            while (true)
            {
                var opts = new List<string>(); var icons = new List<IRenderable>();
                foreach (var id in ids) { var m = M.Method(id); opts.Add("{{W|" + m.Name + "}}" + (id == body.Method ? "  {{g|in practice}}" : "")); icons.Add(QebTint.Icon(m.Tile)); }
                int pick = Popup.PickOption("Methods", "", Options: opts, Icons: icons, AllowEscape: true, MaxWidth: 90);
                if (pick < 0 || pick >= ids.Count) return false;
                var x = M.Method(ids[pick]); string block = body.SwitchBlock(x.Id, false);
                if (block != null) { Popup.Show(Describe(p, x) + (x.Id == body.Method ? "" : "\n" + block), x.Name); continue; }
                if (Popup.ShowYesNo(Describe(p, x) + "\nTake it up now? It takes a turn and needs " + R.SettleTurns + " turns of training to settle before a breakthrough.") != DialogResult.Yes) continue;
                string text; bool ok = body.Activate(x.Id, false, out text); Popup.Show(text); if (ok) return true;
            }
        }

        static bool Manuals(GameObject p, List<GameObject> manuals)
        {
            if (manuals.Count == 0) { Popup.Show("You carry no body manual."); return false; }
            var opts = new List<string>(); var icons = new List<IRenderable>(); var defs = new List<QebBodyMethod>();
            foreach (var o in manuals)
            {
                var m = M.Method(o.GetPart<QebBodyManual>().Method); if (m == null) continue;
                defs.Add(m); opts.Add("{{W|" + m.Name + "}}\n{{y|" + (QebBody.StudyBlock(p, m.Id) ?? "Ready to study.") + "}}"); icons.Add(QebTint.Icon(m.Tile));
            }
            int pick = Popup.PickOption("Manuals you carry", "", Options: opts, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90);
            if (pick < 0 || pick >= defs.Count) return false;
            var x = defs[pick]; string block = QebBody.StudyBlock(p, x.Id);
            if (block != null) { Popup.Show(Describe(p, x) + "\n" + block, x.Name); return false; }
            if (Popup.ShowYesNo(Describe(p, x) + "\nStudy it now?") != DialogResult.Yes) return false;
            return QebBody.StartStudy(p, x.Id);
        }

        static bool Goods(GameObject p, List<GameObject> goods)
        {
            if (goods.Count == 0) { Popup.Show("You carry no medicine of the body and no body core."); return false; }
            var opts = new List<string>(); var icons = new List<IRenderable>();
            foreach (var o in goods)
            {
                var d = QebBodyMedicines.DoseOf(o);
                opts.Add(o.DisplayName + "\n{{y|" + X(d.Essence) + " Essence" + (d.Vigor > 0 ? ", " + X(d.Vigor) + "% of your Vigor" : "") + (d.Turns > 0 ? ", a soak of " + d.Turns + " turns" : "") + (d.Scald > 0 ? ", scalds " + X(d.Scald) + "% of your hit points" : "") + ". "
                    + (QebBodyMedicines.Block(p, d) ?? "") + "}}");
                icons.Add(o.RenderForUI());
            }
            int pick = Popup.PickOption("Medicine and cores", "", Options: opts, Icons: icons, AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90);
            if (pick < 0 || pick >= goods.Count) return false;
            return QebBodyMedicines.UseItem(p, goods[pick]);
        }
    }
}
