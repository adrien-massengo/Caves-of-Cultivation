// v0.9.5 Spiritual Arsenal - what the player reads: the rules on an item and the screen (Cultivation screen -> Spiritual arsenal). Every number comes from the calculation in use.
using System;
using System.Collections.Generic;
using System.Text;
using ConsoleLib.Console;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    public static class QebArsUi
    {
        static string N(double v) { return ((long)Math.Round(v)).ToString(); }

        static string GiftText(QebArsGift g, int v)
        {
            switch (g.Id)
            {
                case "pen": return "+" + v + " penetration";
                case "hit": return "+" + v + " to hit";
                case "move": return "+" + v + " move speed";
                case "carry": return "+" + v + " lbs carried";
                case "craft": return "+" + v + " craft standing for " + (g.Line == "pill" ? "pills" : g.Line == "treasure" ? "treasures" : g.Line == "refine" ? "refinement" : g.Line == "arsenal" ? "artifacts and talismans" : g.Line);
                case "av": case "dv": case "ma": return "+" + v + " " + g.Id.ToUpperInvariant();
                default: return "+" + v + " " + g.Id + " resistance";
            }
        }
        public static string Gifts(QebArsItem d, int share) { var l = new List<string>(); foreach (var g in d.Gifts) l.Add(GiftText(g, QebArsMath.Gift(g.Full, share))); return string.Join(", ", l); }

        /// <summary>One line on what an art does for this creature now.</summary>
        static string Numbers(GameObject who, QebMaTech t, bool talisman)
        {
            var sb = new StringBuilder(); var s = QebMa.StatsFor(who, t);
            sb.Append(N(s.SE)).Append(" spiritual energy"); if (!talisman) sb.Append(", recovers in ").Append(s.Cd).Append(" turns");
            if (s.Range > 0 && t.Fam.Id != "slip") sb.Append(", reach ").Append(s.Range); if (s.Radius > 0) sb.Append(", radius ").Append(s.Radius);
            if (s.Amount > 0) sb.Append(", about ").Append(N(s.Amount * (t.Fam.Id == "riposte" ? QebMa.Model.R("CounterFrac") : 1))).Append(" ").Append(s.DType.ToLowerInvariant()).Append(" damage before your realm multiplies it");
            if (s.DotTotal > 0) sb.Append(" and ").Append(N(s.DotTotal)).Append(" more over ").Append(s.DotTicks).Append(" turns");
            if (s.PoolFrac > 0) sb.Append(", absorbs ").Append(N(s.PoolFrac * 100)).Append("% of your hit points"); if (s.ReducePct > 0) sb.Append(", blows -").Append((int)s.ReducePct).Append("%");
            if (s.ResistPct > 0) sb.Append(", ").Append((int)s.ResistPct).Append("% against ").Append(s.Ward).Append(" harm"); if (s.HealFrac > 0) sb.Append(", restores ").Append(N(s.HealFrac * 100)).Append("% of your hit points");
            if (s.NegatePct > 0) sb.Append(", ").Append(s.NegatePct).Append("% to turn a blow aside, ").Append(s.Charges).Append(" times"); if (s.DeflectPct > 0) sb.Append(", ").Append(s.DeflectPct).Append("% to stop a missile, ").Append(s.Charges).Append(" times");
            if (s.Dv > 0) sb.Append(", DV +").Append(s.Dv); if (s.Dur > 0 && s.Amount <= 0 && t.Fam.Id != "mend" || t.Fam.Id == "riposte") sb.Append(", ").Append(s.Dur).Append(" turns");
            return sb.Append(".").ToString();
        }

        /// <summary>The state of a worn artifact in a few words.</summary>
        public static string State(QebArtifact a, GameObject who)
        {
            if (a.Share <= 0) return "asleep: " + (a.Block(who) ?? "");
            string s = "awake, resonance " + a.Share + "%"; if (a.Settling > 0) return s + ", settling (" + a.Settling + " turns)";
            return s + (a.Recovering > 0 ? ", its art recovers (" + a.Recovering + " turns)" : ", its art is ready");
        }

        public static string Rules(QebArtifact a, GameObject who)
        {
            var d = a.Def; if (d == null) return "Nothing answers from it."; var sb = new StringBuilder(); int asked = QebArs.Asked(d); bool can = QebArs.Refusal(who) == null; bool worn = can && a.Wearer == who;
            sb.Append(QebMa.Model.Grades[d.Grade].Name).Append("-grade ").Append(d.ClassLabel).Append(", ").Append(QebMa.Model.Elements[d.Element].Label).Append(". ");
            sb.Append("Wakes in the ").Append(QebCvMath.RealmNames[asked]).Append(" realm").Append(can && QebArs.Realm(who) < asked ? " (you are not there yet)" : "").Append(", full two realms above.\n");
            sb.Append("Gifts: ").Append(Gifts(d, worn && a.Share > 0 ? a.Share : 100)).Append(worn && a.Share > 0 && a.Share < 100 ? " (at " + a.Share + "%; full: " + Gifts(d, 100) + ")" : worn && a.Share > 0 ? "" : " (full)").Append(".\n");
            sb.Append("Art, ").Append(d.Art).Append(": ").Append(QebMa.Model.Families[d.Family].Text);
            int share = worn && a.Share > 0 ? a.Share : can ? QebArsMath.Share(QebArs.R, QebArs.Realm(who), asked) : 0;
            if (can) sb.Append(" ").Append(Numbers(who, QebArs.TechOf(d, share > 0 ? share : QebArs.R.ShareLow, a.Vein), false));
            if (a.Vein > 0) sb.Append(" Opened veins: ").Append(a.Vein).Append("% less cost and recovery.");
            if (worn) sb.Append("\nNow ").Append(State(a, who).TrimEnd('.')).Append(".");
            return sb.ToString();
        }
        public static string Rules(QebTalisman p, GameObject who)
        {
            var d = p.Def; if (d == null) return "The ink has faded."; bool can = QebArs.Refusal(who) == null;
            return QebMa.Model.Grades[d.Grade].Name + "-grade talisman, " + QebMa.Model.Elements[d.Element].Label + ". Answers from the " + QebCvMath.RealmNames[QebArs.Asked(d)] + " realm.\n" + QebMa.Model.Families[d.Family].Text
                + (can ? " " + Numbers(who, QebArs.TechOf(d, 0, 0), true) : "") + " Used up. The next talisman must wait " + QebArs.R.TalismanGap + " turns.";
        }

        static string Help()
        {
            var r = QebArs.R;
            return "{{W|Artifacts}} are weapons, treasures and tools that wake in the hands of a cultivator. Equip one and, from the realm it asks for, it gives its gifts and lends you its art as an ability.\n\n"
                + "{{W|Attunement}}: your spirit holds " + r.AttuneBase + " artifacts awake, one more for every " + r.AttunePerRealms + " realms, " + r.AttuneMax + " at most. Those you put on first count first; take one off to wake another.\n\n"
                + "{{W|Floating places}}: flying swords, guardian relics and some tools float around you, and a body has one place for them. The orbit methods among the spiritual techniques give one to four more. The number held awake stays as it is.\n\n"
                + "{{W|Resonance}} is " + r.ShareLow + "% in the realm an artifact asks for, " + r.ShareMid + "% one realm above and " + r.ShareFull + "% from two realms above. It raises the gifts and lowers what the art costs and how long it recovers. "
                + "It never adds to damage: your realm multiplies every blow exactly once, whatever strikes it.\n\n{{W|Arts}} follow the rules of your techniques: one guard, one ward, one mend and one evasion at a time. A newly equipped artifact settles for " + r.SettleTurns
                + " turns first. Its recovery is its own; taking it off changes nothing. A refused or cancelled art costs nothing.\n\n{{W|Talismans}} are burnt once, from the inventory. After one, the next must wait " + r.TalismanGap
                + " turns.\n\n{{W|Forging}}: the Cultivation Economy menu makes artifacts and talismans. Those of the Mortal grade are known to all; jade slips teach the rest. Vein Opening refines the art itself.";
        }

        public static void Open(GameObject who)
        {
            while (true)
            {
                QebArs.Sync(who); var worn = QebArs.Worn(who); int awake = 0; var opts = new List<string>(); var icons = new List<IRenderable>();
                foreach (var a in worn) { if (a.Share > 0) awake++; opts.Add(a.ParentObject.DisplayName + "\n{{y|" + State(a, who) + "}}"); icons.Add(a.ParentObject.RenderForUI()); }
                opts.Add("{{W|How it works}}"); icons.Add(new Renderable("QEB/Arsenal/skill_arsenal.png", " ", "&y", null, 'W'));
                string b = QebArs.Refusal(who);
                int pick = Popup.PickOption("Spiritual arsenal", b != null ? "{{r|" + b + "}}" : "Awake: {{W|" + awake + " of " + QebArs.AttuneMax(who) + "}}." + (worn.Count == 0 ? " You wear no artifact. Forge one in the Cultivation Economy menu, or look among tinkers, smiths and ruins." : ""),
                    Options: opts, Icons: icons, IntroIcon: new Renderable("QEB/Arsenal/skill_arsenal.png", " ", "&y", null, 'W'), AllowEscape: true, RespectOptionNewlines: true, MaxWidth: 90);
                if (pick < 0) return;
                if (pick >= worn.Count) Popup.Show(Help()); else Popup.Show(Rules(worn[pick], who), worn[pick].Def.Name);
            }
        }
    }
}
