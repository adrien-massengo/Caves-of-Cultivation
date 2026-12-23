using System;
using System.Collections.Generic;
using System.Text;
using ConsoleLib.Console;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

// v0.7.0 Cultivation Economy: ONE menu for every operation (command QebCultivationEconomy, Alt+A, game thread). It uses the game's own popups
// (Popup.PickOption / ShowYesNo / Show), so keyboard, mouse and gamepad navigation are the game's own. Sections: Alchemy (pills), Spiritual
// medicine, Treasure forging, Equipment and artifact refinement, Recipe information. Every list shows grade, requirements, what you hold and
// whether you can do it now; nothing is consumed before an explicit confirmation, and the transaction (QebEcoTx) re-checks everything.
// Information boundary: only items the player understands are offered for refinement; unidentified items are not listed or described.
namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebEcoUi
    {
        sealed class Handler : IEventHandler
        {
            public bool HandleEvent(CommandEvent E) { if (E != null && E.Command == QebEco.Command) { try { Open(); } catch (Exception x) { MetricsManager.LogError("QebEcoUi: " + x); } } return true; }
        }
        static readonly Handler handler = new Handler();
        static bool craftableOnly;
        public static int Opens, Lists, Details;                // diagnostics read by the test controller (never saved)

        static readonly QebLatch latch = new QebLatch("the key of the Cultivation Economy menu");
        [ModSensitiveCacheInit]
        public static void Init()
        {
            try { QebPlayerHook.Add(handler, PooledEvent<CommandEvent>.ID, () => true, latch); }
            catch (Exception x) { MetricsManager.LogWarning("QEB economy: start-up failed: " + x.Message); }
        }

        public static string KeyHint()
        {
            try { string k = ControlManager.getCommandInputDescription(QebEco.Command, false); return string.IsNullOrEmpty(k) ? "Alt+A" : ColorUtility.StripFormatting(k); }
            catch (Exception) { return "Alt+A"; }
        }

        static GameObject Player { get { return The.Player; } }

        public static void Open()
        {
            var actor = Player; if (actor == null) return;
            Opens++;
            if (!QebEco.Enabled()) { Popup.Show("The {{W|Cultivation Economy}} option is turned off (Options > Caves of Cultivation). Items, learned formulae and refinements you already have keep working; turn the option on again to make and refine things."); return; }
            while (true)
            {
                int st = QebEco.Standing(actor);
                string intro = "Cultivation standing: {{W|" + st + "}}  (level " + actor.Level + " / 6, or your Monster stage; stronger formulae need more).\nShowing: " + (craftableOnly ? "{{g|only what you can make now}}" : "all formulae") + ".\n{{y|Ingredients: slain creatures leave cores and essences, herbs grow in the wild, tinkers and apothecaries sell some.}}";
                var opts = new List<string> {
                    "Alchemy: cultivation pills", "Spiritual medicine", "Treasure forging", "Equipment and artifact refinement", "Recipe information",
                    craftableOnly ? "Show all formulae" : "Show only what I can make now", "Close" };
                bool arsenal = QebArs.Enabled(); if (arsenal) { opts.Insert(3, "Artifact forging"); opts.Insert(4, "Talisman writing"); }
                int pick = Popup.PickOption("Cultivation Economy", intro, Options: opts, AllowEscape: true, RespectOptionNewlines: true);
                if (arsenal && (pick == 3 || pick == 4)) { RecipeList(actor, pick == 3 ? "arsenal" : "talisman", opts[pick]); continue; }
                if (arsenal && pick > 4) pick -= 2;
                if (pick < 0 || pick == 6) return;
                if (pick == 0) RecipeList(actor, "pill", "Alchemy: cultivation pills");
                else if (pick == 1) RecipeList(actor, "medicine", "Spiritual medicine");
                else if (pick == 2) RecipeList(actor, "treasure", "Treasure forging");
                else if (pick == 3) RefinementMenu(actor);
                else if (pick == 4) Book(actor);
                else craftableOnly = !craftableOnly;
            }
        }

        static string Mark(QebEcoPlan p, QebEcoRecipe r)
        {
            if (!QebEco.IsUnlocked(r.Unlock)) return "{{K|[?]}}";
            return p.Refusal == null ? "{{g|[+]}}" : "{{y|[ ]}}";
        }

        static void RecipeList(GameObject actor, string cat, string title)
        {
            while (true)
            {
                Lists++;
                var rows = new List<QebEcoRecipe>(); var labels = new List<string>();
                var all = new List<QebEcoRecipe>();
                foreach (var r in QebEco.Recipes) if ((r.Cat == cat || (cat == "treasure" && r.Cat == "refill")) && !QebBodyCore.RecipeHidden(actor, r.Id)) all.Add(r);
                all.Sort((a, b) => { int t = a.Tier.CompareTo(b.Tier); return t != 0 ? t : string.CompareOrdinal(a.Name, b.Name); });
                foreach (var r in all)
                {
                    var plan = QebEcoTx.PlanRecipe(actor, r, null);
                    bool can = plan.Refusal == null;
                    if (craftableOnly && !can) continue;
                    rows.Add(r);
                    labels.Add(Mark(plan, r) + " " + r.Name + "  {{K|tier " + r.Tier + ", standing " + r.Standing + (QebEco.IsUnlocked(r.Unlock) ? "" : ", unknown") + "}}");
                }
                if (rows.Count == 0) { Popup.Show(craftableOnly ? "You cannot make anything here right now. Turn off \"only what I can make now\" to see every formula." : "Nothing to show."); return; }
                labels.Add("Back");
                int pick = Popup.PickOption(title, "{{g|[+]}} you can make it now   {{y|[ ]}} known, materials missing   {{K|[?]}} formula not yet learned", Options: labels, AllowEscape: true);
                if (pick < 0 || pick >= rows.Count) return;
                Detail(actor, rows[pick], null);
            }
        }

        static void Detail(GameObject actor, QebEcoRecipe r, GameObject target)
        {
            Details++;
            var plan = QebEcoTx.PlanRecipe(actor, r, target);
            string text = DescribePlan(actor, plan);
            var opts = new List<string>();
            if (plan.Refusal == null) opts.Add(r.Cat == "refill" ? "Refill now" : "Refine now");
            opts.Add("Back");
            int pick = Popup.PickOption(r.Name, text, Options: opts, AllowEscape: true, RespectOptionNewlines: true);
            if (pick != 0 || plan.Refusal != null) return;
            Confirm(actor, plan);
        }

        public static string DescribePlan(GameObject actor, QebEcoPlan plan)
        {
            var sb = new StringBuilder();
            if (plan.Recipe != null)
            {
                var r = plan.Recipe;
                sb.Append("{{W|").Append(r.Name).Append("}}  (tier ").Append(r.Tier).Append(", needs standing ").Append(r.Standing).Append(")\n");
                if (!string.IsNullOrEmpty(r.Out)) { sb.Append("Makes: ").Append(plan.Summary).Append("\n"); string eff = EffectLine(r.Out); if (eff.Length > 0) sb.Append("Effect: ").Append(eff).Append("\n"); }
                else sb.Append("Does: ").Append(plan.Summary).Append("\n");
                if (!QebEco.IsUnlocked(r.Unlock)) sb.Append("{{K|Formula not learned: study the jade slip \"").Append(SlipName(r.Unlock)).Append("\".}}\n");
            }
            else if (plan.Path != null && plan.Tier != null)
            {
                sb.Append("{{W|").Append(plan.Path.Name).Append(" ").Append(QebEcoPlan.Roman(plan.Tier.N)).Append("}}  (").Append(plan.Path.Gist).Append("; layer ").Append(plan.Tier.N).Append(" of ").Append(plan.Path.MaxTier).Append(", needs standing ").Append(plan.Tier.Standing).Append(")\n");
                if (plan.Target != null) sb.Append("Item: ").Append(plan.Target.GetDisplayName(Stripped: true, Single: true)).Append("\n");
                sb.Append("Result: ").Append(plan.Summary).Append("\n");
                sb.Append("One path per item; layers must be taken in order; refining never removes the item's existing native modifications.\n");
            }
            sb.Append("\nMaterials:\n");
            if (plan.Slots.Count == 0) sb.Append("  (none)\n");
            foreach (var s in plan.Slots)
                sb.Append("  ").Append(s.Ok ? "{{g|[x]}}" : "{{r|[ ]}}").Append(" ").Append(s.Qty).Append("x ").Append(s.Need).Append("   {{K|you hold ").Append(s.Have).Append("}}").Append(s.Chosen.Length > 0 ? "\n        will use: " + s.Chosen : "").Append("\n");
            sb.Append("\n").Append(plan.Refusal == null ? "{{g|Ready.}} The listed materials are used up exactly once." : "{{r|" + plan.Refusal + "}}");
            return sb.ToString();
        }

        /// <summary>The name of the slip as it is sold and found, not its id.</summary>
        static string SlipName(string unlock)
        {
            foreach (var p in new[] { "QEB_Ars_", "QEB_Eco_" }) { GameObjectBlueprint b; if (GameObjectFactory.Factory.Blueprints.TryGetValue(p + unlock, out b)) return ConsoleLib.Console.ColorUtility.StripFormatting(b.DisplayName()); }
            return unlock;
        }

        static string EffectLine(string bp)
        {
            try
            {
                var o = GameObject.CreateSample(bp); var d = o == null ? null : o.GetPart<Description>(); if (d == null) return "";
                var ars = o.GetPart<QebArtifact>(); if (ars != null) return QebArsUi.Rules(ars, Player); var paper = o.GetPart<QebTalisman>(); if (paper != null) return QebArsUi.Rules(paper, Player);      // grade, realm, gifts and art; short enough to leave the button in sight
                string s = d.Short ?? ""; int i = s.IndexOf(". ", StringComparison.Ordinal);
                return i < 0 ? "" : s.Substring(i + 2).Split(new[] { " Use it" }, StringSplitOptions.None)[0].Trim();
            }
            catch (Exception) { return ""; }
        }

        static void Confirm(GameObject actor, QebEcoPlan plan)
        {
            var used = new StringBuilder();
            foreach (var p in plan.Picks) used.Append("  ").Append(p.Count).Append("x ").Append(p.Name).Append("\n");
            if (Popup.ShowYesNo("Use these materials for {{W|" + plan.Title + "}}?\n\n" + used + "\nThis cannot be undone.", AllowEscape: true, defaultResult: DialogResult.No) != DialogResult.Yes) return;
            var res = QebEcoTx.Commit(actor, plan);
            if (res.Committed)
            {
                QebEcoBoon.Note(actor, res.Message); QebEcoBoon.Feedback(actor, "heal");
                actor.UseEnergy(1000, "Item");
                Popup.Show(res.Message);
            }
            else Popup.ShowFail(res.Message);
        }

        // ------------------------------------------------------------------ refinement
        static void RefinementMenu(GameObject actor)
        {
            while (true)
            {
                var items = new List<GameObject>(); var labels = new List<string>();
                var seen = new HashSet<GameObject>();   // by reference: reading .ID would give each item a saved identity
                var all = new List<GameObject>(); all.AddRange(actor.GetEquippedObjects());
                if (actor.Inventory != null) all.AddRange(actor.Inventory.GetObjectsDirect());
                foreach (var o in all)
                {
                    if (o == null || !seen.Add(o)) continue;
                    bool armor = o.GetPart<Armor>() != null, weapon = o.GetPart<MeleeWeapon>() != null, art = o.GetPart<QebTreasure>() != null && o.GetPart<QebTreasure>().Cooldown > 0;
                    if (!armor && !weapon && !art) continue;
                    if (QebEcoTx.Ineligible(actor, o, null) != null) continue;
                    var rf = o.GetPart<QebRefinement>(); var p = rf == null ? null : QebEco.Path(rf.Path);
                    items.Add(o);
                    labels.Add(o.GetDisplayName(Stripped: true, Single: true) + (o.Equipped != null ? " {{K|(worn or wielded)}}" : "") + (p == null ? "" : "  {{g|" + p.Name + " " + QebEcoPlan.Roman(rf.Tier) + "/" + p.MaxTier + "}}"));
                }
                if (items.Count == 0) { Popup.Show("You carry nothing that can be refined: armour, melee weapons and reusable spiritual treasures that you fully understand, other than natural weapons, quest items and expansion-exclusive items."); return; }
                labels.Add("Back");
                int pick = Popup.PickOption("Refine which item?", "Refinement changes the item itself: it keeps its identity, native modifications, contents and slot. One path per item.", Options: labels, AllowEscape: true);
                if (pick < 0 || pick >= items.Count) return;
                RefinePaths(actor, items[pick]);
            }
        }

        static void RefinePaths(GameObject actor, GameObject item)
        {
            while (true)
            {
                if (!GameObject.Validate(item)) return;
                var cur = item.GetPart<QebRefinement>();
                var rows = new List<QebEcoPath>(); var labels = new List<string>(); var tiers = new List<int>();
                foreach (var p in QebEco.Paths)
                {
                    if (QebEcoTx.Ineligible(actor, item, p) != null) continue;
                    if (cur != null && cur.Path != p.Id) continue;
                    int next = (cur == null ? 0 : cur.Tier) + 1;
                    if (next > p.MaxTier) continue;
                    string el = cur != null ? cur.Element : "";
                    var plan = QebEcoTx.PlanRefine(actor, p, next, item, el.Length > 0 ? el : DefaultElement(actor, p));
                    if (craftableOnly && plan.Refusal != null) continue;
                    rows.Add(p); tiers.Add(next);
                    labels.Add((plan.Refusal == null ? "{{g|[+]}} " : "{{y|[ ]}} ") + p.Name + " " + QebEcoPlan.Roman(next) + "  {{K|" + p.Gist + "}}");
                }
                if (rows.Count == 0) { Popup.Show(cur != null ? "This item is fully refined on its path." : "No refinement path applies to this item right now."); return; }
                labels.Add("Back");
                int pick = Popup.PickOption("Refine " + item.GetDisplayName(Stripped: true, Single: true), "Choose a path. The next layer for each is shown.", Options: labels, AllowEscape: true);
                if (pick < 0 || pick >= rows.Count) return;
                var path = rows[pick]; int tn = tiers[pick];
                string element = cur != null ? cur.Element : "";
                if (NeedsElement(path) && string.IsNullOrEmpty(element))
                {
                    var names = new List<string> { "Flame (heat resistance; needs a flame essence)", "Frost (cold resistance; needs a frost essence)", "Bolt (electrical resistance; needs a bolt essence)", "Acid (acid resistance; needs an acid essence)", "Back" };
                    int e = Popup.PickOption("Attune to which element?", "The element is fixed once chosen.", Options: names, AllowEscape: true);
                    if (e < 0 || e > 3) continue;
                    element = new[] { "flame", "frost", "bolt", "acid" }[e];
                }
                var plan2 = QebEcoTx.PlanRefine(actor, path, tn, item, element);
                string text = DescribePlan(actor, plan2);
                var opts = new List<string>(); if (plan2.Refusal == null) opts.Add("Refine now"); opts.Add("Back");
                Details++;
                int ch = Popup.PickOption(path.Name + " " + QebEcoPlan.Roman(tn), text, Options: opts, AllowEscape: true, RespectOptionNewlines: true);
                if (ch == 0 && plan2.Refusal == null) Confirm(actor, plan2);
            }
        }

        static bool NeedsElement(QebEcoPath p) { foreach (var t in p.Tiers) foreach (var s in t.In) if (s.Match.Text.Contains("affinity=flame|frost|bolt|acid")) return true; return false; }
        static string DefaultElement(GameObject actor, QebEcoPath p) { return NeedsElement(p) ? "flame" : ""; }

        // ------------------------------------------------------------------ recipe information
        static void Book(GameObject actor)
        {
            var sb = new StringBuilder();
            sb.Append("Formulae marked {{g|known}} can be used now. {{K|Unknown}} ones are taught by jade slips found in caves and ruins, or bought from apothecaries and tinkers.\n\n");
            foreach (string cat in new[] { "pill", "medicine", "treasure", "arsenal", "talisman", "refill" })
            {
                if ((cat == "arsenal" || cat == "talisman") && !QebArs.Enabled()) continue;      // no empty headings
                sb.Append("{{W|").Append(cat == "pill" ? "Pills" : cat == "medicine" ? "Spiritual medicine" : cat == "treasure" ? "Treasures" : cat == "arsenal" ? "Artifacts" : cat == "talisman" ? "Talismans" : "Vessels").Append("}}\n");
                foreach (var r in QebEco.Recipes) if (r.Cat == cat && !QebBodyCore.RecipeHidden(actor, r.Id) && !QebArs.RecipeHidden(r)) sb.Append("  ").Append(QebEco.IsUnlocked(r.Unlock) ? "{{g|known}}  " : "{{K|unknown}}").Append(" ").Append(r.Name).Append("  (tier ").Append(r.Tier).Append(QebEco.IsUnlocked(r.Unlock) ? "" : "; slip: " + r.Unlock).Append(")\n");
            }
            sb.Append("\n{{W|Refinement paths}}\n");
            foreach (var p in QebEco.Paths)
            {
                sb.Append("  ").Append(p.Name).Append(" (").Append(p.Applies).Append("): ").Append(p.Gist).Append(", up to layer ").Append(p.MaxTier);
                var t1 = p.Tiers[0]; if (!QebEco.IsUnlocked(t1.Unlock)) sb.Append("  {{K|(slip: ").Append(t1.Unlock).Append(")}}");
                sb.Append("\n");
            }
            Popup.Show(sb.ToString(), Title: "Recipe information");
        }
    }
}
