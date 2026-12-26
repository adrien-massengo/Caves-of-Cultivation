using System;
using System.Collections.Generic;
using System.Text;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

// v0.7.0 Cultivation Economy: the ONE resource transaction service used by alchemy, medicine, treasure forging, gourd refilling and
// equipment / artifact refinement. See docs/v070_cultivation_economy/RESOURCE_TRANSACTION_CONTRACT.md.
//
//   1 selection      QebEcoRecipe / QebEcoPath tier chosen in the menu
//   2 eligibility    option, learned formula, standing, target validity (Plan*)
//   3 resolution     ingredients are picked ONLY from the actor's own top-level inventory (never equipped items, never nested
//                    containers), most-constrained slot first, lowest qualifying grade first; one remaining-count map per plan,
//                    so no unit is counted twice across slots
//   4 quantities     every slot must be filled exactly; otherwise the plan carries a Refusal and Commit does nothing
//   5 preparation    Commit re-plans from the CURRENT state and refuses if anything differs from what the player confirmed; then
//                    the output object is created (not placed) or the refinement is checked
//   6 commitment     the plan is single-use: it is marked used before anything is touched, so a repeated confirmation or a double
//                    click can never run the body twice
//   7 consumption    stack counts are lowered (never below the plan) and fully used stacks are DETACHED, not destroyed
//   8 delivery       the output enters the inventory (or the refined part is applied). This is the commit point.
//                    Before it, any exception rolls everything back (counts restored, detached stacks re-added, output discarded)
//   9 finalisation   detached stacks are obliterated; after the commit point a fault can never undo or repeat the operation;
//                    feedback (messages, effects) happens after, outside the transaction, and cannot fail it
// Failure model: nothing is swallowed before the commit point (rollback + a visible refusal and a logged error); after it the result is
// the committed one. The only test seam is StepHook (observation events). It contains no fault logic; a TEST-ONLY controller mod may
// subscribe and throw to exercise the paths.
namespace QudEvolutionBenchmark
{
    public sealed class QebEcoPick { public GameObject Obj; public string Blueprint, Name; public int Count; }
    public sealed class QebEcoSlotView { public string Slot, Need; public int Qty, Have; public bool Ok; public string Chosen = ""; }

    public sealed class QebEcoPlan
    {
        public string Op;                       // recipe | refill | refine
        public QebEcoRecipe Recipe; public QebEcoPath Path; public QebEcoTier Tier; public GameObject Target; public string Element = "";
        public List<QebEcoPick> Picks = new List<QebEcoPick>();
        public List<QebEcoSlotView> Slots = new List<QebEcoSlotView>();
        public string Refusal;                  // null = ready to commit
        public string Summary = "";             // what the player gets
        public bool Used;                       // set by Commit before it touches anything
        public string Title { get { return Recipe != null ? Recipe.Name : Path != null ? Path.Name + " " + Roman(Tier == null ? 0 : Tier.N) : ""; } }
        public static string Roman(int n) { return n == 1 ? "I" : n == 2 ? "II" : n == 3 ? "III" : n.ToString(); }
    }

    public sealed class QebEcoResult
    {
        public bool Ok, Committed; public string Message = ""; public GameObject Output; public string Error;
    }

    public static class QebEcoTx
    {
        /// <summary>Observation seam for the test controller: names "validated", "prepared", "consume:N", "consumed", "delivered".</summary>
        public static event Action<string> StepHook;
        static void Step(string name) { var h = StepHook; if (h != null) h(name); }

        public static int Commits, Rollbacks, Refusals;       // diagnostics read by the test controller (never saved)
        public static string LastError = "";

        // ------------------------------------------------------------------ resolution
        sealed class Cand { public GameObject Obj; public QebEcoAttr Attr; public int Units, Left, Order; }   // objects are told apart by reference: reading .ID would give each a saved identity

        static List<GameObject> Inventory(GameObject actor)
        {
            var list = new List<GameObject>();
            var inv = actor == null ? null : actor.Inventory;
            if (inv != null) foreach (var o in inv.GetObjectsDirect()) if (o != null && o.Equipped == null) list.Add(o);
            return list;
        }

        public static string Display(GameObject o) { try { return o.GetDisplayName(Stripped: true, Single: true); } catch (Exception) { return o.Blueprint; } }

        /// <summary>Fills views and picks for the given slots. Returns false (and a reason) when any slot cannot be filled.</summary>
        static bool Resolve(GameObject actor, List<QebEcoSlot> slots, string forcedAffinity, string forcedAffinitySlot, out List<QebEcoSlotView> views, out List<QebEcoPick> picks, out string why)
        {
            views = new List<QebEcoSlotView>(); picks = new List<QebEcoPick>(); why = null;
            var inv = Inventory(actor);
            var cands = new List<Cand>();
            foreach (var o in inv) { var a = QebEco.Attr(o); if (a != null) cands.Add(new Cand { Obj = o, Attr = a, Units = o.Count, Left = o.Count, Order = cands.Count }); }
            var order = new List<int>();
            var units = new int[slots.Count]; var fits = new List<Cand>[slots.Count];
            for (int i = 0; i < slots.Count; i++)
            {
                fits[i] = new List<Cand>();
                foreach (var c in cands)
                {
                    if (!c.Attr.Matches(slots[i].Match)) continue;
                    if (forcedAffinity != null && slots[i].Slot == forcedAffinitySlot && c.Attr.Affinity != forcedAffinity) continue;
                    fits[i].Add(c); units[i] += c.Units;
                }
                fits[i].Sort((x, y) => { int g = x.Attr.Grade.CompareTo(y.Attr.Grade); return g != 0 ? g : string.CompareOrdinal(x.Obj.Blueprint, y.Obj.Blueprint) != 0 ? string.CompareOrdinal(x.Obj.Blueprint, y.Obj.Blueprint) : x.Order.CompareTo(y.Order); });
                order.Add(i);
            }
            order.Sort((a, b) => { int c = units[a].CompareTo(units[b]); return c != 0 ? c : a.CompareTo(b); });   // most constrained first, stable
            var chosen = new string[slots.Count]; var ok = new bool[slots.Count]; var picked = new List<QebEcoPick>();
            // v0.9.1 artisan thrift: an active scripture with the property saves ONE unit of the single largest slot of 3 or more (decided here, so the plan the player confirms and the plan Commit rebuilds always agree)
            int thrift = QebCv.Thrift(actor), thriftSlot = -1;
            if (thrift > 0) { int best = 2; for (int i = 0; i < slots.Count; i++) if (slots[i].Qty > best) { best = slots[i].Qty; thriftSlot = i; } }
            foreach (int i in order)
            {
                int need = slots[i].Qty - (i == thriftSlot ? thrift : 0); var sb = new StringBuilder();
                foreach (var c in fits[i])
                {
                    if (need <= 0) break;
                    int have = c.Left; if (have <= 0) continue;
                    int take = Math.Min(have, need);
                    c.Left = have - take; need -= take;
                    picked.Add(new QebEcoPick { Obj = c.Obj, Blueprint = c.Obj.Blueprint, Name = Display(c.Obj), Count = take });
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(take).Append("x ").Append(Display(c.Obj));
                }
                chosen[i] = sb.ToString(); ok[i] = need <= 0;
            }
            for (int i = 0; i < slots.Count; i++)
                views.Add(new QebEcoSlotView { Slot = slots[i].Slot, Need = Describe(slots[i]), Qty = slots[i].Qty - (i == thriftSlot ? thrift : 0), Have = units[i], Ok = ok[i], Chosen = chosen[i] });
            // merge picks of the same object (it may serve two slots) into one entry per object
            var merged = new Dictionary<GameObject, QebEcoPick>();
            foreach (var p in picked)
            {
                QebEcoPick m; if (merged.TryGetValue(p.Obj, out m)) m.Count += p.Count; else { merged[p.Obj] = p; picks.Add(p); }
            }
            for (int i = 0; i < slots.Count; i++) if (!ok[i]) { why = "You lack the materials: " + Describe(slots[i]) + " x" + (slots[i].Qty - (i == thriftSlot ? thrift : 0)) + "."; return false; }
            return true;
        }

        /// <summary>Plain-language requirement of a slot (shared with the menu).</summary>
        public static string Describe(QebEcoSlot s)
        {
            var parts = new List<string>(); string kind = null; string grade = null;
            foreach (var t in s.Match.Terms)
            {
                if (t.Key == "kind") kind = Pretty(t.Values);
                else if (t.Key == "grade") grade = (t.Op == 1 ? "grade " + t.Num + "+" : t.Op == 2 ? "grade up to " + t.Num : "grade " + t.Num);
                else parts.Add(Pretty(t.Values));
            }
            string text = (kind ?? "material") + (parts.Count > 0 ? " (" + string.Join("; ", parts) + ")" : "");
            return grade == null ? text : text + ", " + grade + GradeNote(s);
        }
        static string Pretty(string[] v) { return string.Join(" or ", v).Replace("herb-", "").Replace("elemental-plant", "elemental plant"); }
        static string GradeNote(QebEcoSlot s)
        {
            string k = null; foreach (var t in s.Match.Terms) if (t.Key == "kind") k = t.Values[0];
            if (k == "core") return " (0 mortal, 1 yellow, 2 mystic, 3 earth, 4 heaven, 5 sovereign)";
            if (k == "signature" || k == "essence" || k == "remnant" || k == "alignment") return " (0 lesser, 1 refined, 2 peerless)";
            return "";
        }

        // ------------------------------------------------------------------ planning (pure: reads state, mutates nothing)
        static QebEcoPlan Refuse(QebEcoPlan p, string why) { p.Refusal = why; return p; }

        public static QebEcoPlan PlanRecipe(GameObject actor, QebEcoRecipe r, GameObject target)
        {
            var p = new QebEcoPlan { Op = r.Cat == "refill" ? "refill" : "recipe", Recipe = r, Target = target };
            try
            {
                if (actor == null || r == null) return Refuse(p, "No operation selected.");
                if (!QebEco.Enabled()) return Refuse(p, "The Cultivation Economy option is turned off. Items, learned formulae and refinements you already have keep working.");
                if (QebBodyCore.RecipeHidden(actor, r.Id)) return Refuse(p, QebBodyCore.Refusal(actor));
                if (QebArs.RecipeHidden(r)) return Refuse(p, "The spiritual arsenal is turned off in the options.");
                if (!QebEco.IsUnlocked(r.Unlock)) return Refuse(p, "You have not learned this formula yet. Study its jade slip (found in ruins and caves, or bought from an apothecary).");
                int st = QebEco.Standing(actor) + QebArs.Craft(actor, QebArs.CraftLine(r.Cat));      // an awake tool lifts the standing, never the yield or the price
                if (st < r.Standing) return Refuse(p, "Your cultivation standing (" + st + ") is too low; this formula needs standing " + r.Standing + " (level " + (r.Standing * 6) + " or the matching Monster stage).");
                if (r.Cat == "refill")
                {
                    GameObject gourd = target;
                    if (gourd == null) foreach (var o in Inventory(actor)) { var tr = o.GetPart<QebTreasure>(); if (o.Blueprint == r.Target && tr != null && tr.MaxCharges > 0 && tr.Charges < tr.MaxCharges) { gourd = o; break; } }
                    string tw = gourd == null ? "You have no " + OutName(r.Target) + " that needs refilling." : GourdCheck(actor, gourd, r.Target);
                    if (tw != null) return Refuse(p, tw);
                    p.Target = gourd; p.Summary = "+1 charge for " + Display(gourd) + ".";
                }
                else
                {
                    if (string.IsNullOrEmpty(r.Out) || GameObjectFactory.Factory.GetBlueprintIfExists(r.Out) == null) return Refuse(p, "This formula's product is not available in this game.");
                    p.Summary = r.OutQty + "x " + OutName(r.Out) + ".";
                }
                string why;
                List<QebEcoSlotView> views; List<QebEcoPick> picks;
                bool ok = Resolve(actor, r.In, null, null, out views, out picks, out why);
                p.Slots = views; p.Picks = picks;
                if (!ok) return Refuse(p, why);
                return p;
            }
            catch (Exception ex) { LastError = "PlanRecipe " + r.Id + ": " + ex; MetricsManager.LogError("QebEcoTx.PlanRecipe: " + ex); return Refuse(p, "The formula could not be evaluated (see the log)."); }
        }

        static string GourdCheck(GameObject actor, GameObject g, string bp)
        {
            if (g == null || !GameObject.Validate(g)) return "That vessel is gone.";
            if (g.InInventory != actor && g.Equipped != actor) return "The vessel is not in your possession.";
            var tr = g.GetPart<QebTreasure>();
            if (g.Blueprint != bp || tr == null || tr.MaxCharges <= 0) return "That is not a refillable vessel.";
            if (tr.Charges >= tr.MaxCharges) return "That vessel is already full.";
            return null;
        }

        static string OutName(string bp)
        {
            try { var o = GameObject.CreateSample(bp); string n = o == null ? bp : o.GetDisplayName(Stripped: true, Single: true); return n; } catch (Exception) { return bp; }
        }

        /// <summary>Kinds of items a path can be applied to, with a reason when an item cannot take refinement at all.</summary>
        public static string Ineligible(GameObject actor, GameObject t, QebEcoPath path)
        {
            if (t == null || !GameObject.Validate(t)) return "That item is gone.";
            if (t.InInventory != actor && t.Equipped != actor) return "You do not hold that item.";
            if (t.IsNatural()) return "Natural weapons and body parts are trained in the Evolution screen, not refined here.";
            if (t.IsImportant()) return "Quest or story items cannot be refined.";
            if (!t.Understood()) return "You do not understand this item well enough to refine it.";
            if (t.Count > 1) return "Refinement changes a single item: split the stack first.";
            if (path != null && path.Applies == "weapon") { var mw = t.GetPart<MeleeWeapon>(); if (mw != null && !QebRefinement.DamageSupported(mw.BaseDamage)) return "This weapon's damage cannot be refined here."; }
            if (path != null)
            {
                if (path.Applies == "armor" && t.GetPart<Armor>() == null) return "That is not armour.";
                if (path.Applies == "weapon" && t.GetPart<MeleeWeapon>() == null) return "That is not a melee weapon.";
                if (path.Applies == "artifact" && (t.GetPart<QebTreasure>() == null || t.GetPart<QebTreasure>().Cooldown <= 0)) return "That is not a reusable spiritual treasure.";
                if (path.Applies == "spirit" && (t.GetPart<QebArtifact>() == null || t.GetPart<QebArtifact>().Def == null)) return "That is not an artifact with an art of its own.";
                if (path.Applies == "spirit" && !QebArs.Enabled()) return "The spiritual arsenal is turned off in the options.";
            }
            return null;
        }

        public static QebEcoPlan PlanRefine(GameObject actor, QebEcoPath path, int tierN, GameObject target, string element)
        {
            var tier = path == null || tierN < 1 || tierN > path.Tiers.Count ? null : path.Tiers[tierN - 1];
            var p = new QebEcoPlan { Op = "refine", Path = path, Tier = tier, Target = target, Element = element ?? "" };
            try
            {
                if (actor == null || path == null || tier == null) return Refuse(p, "No operation selected.");
                if (!QebEco.Enabled()) return Refuse(p, "The Cultivation Economy option is turned off. Items, learned formulae and refinements you already have keep working.");
                if (!QebEco.IsUnlocked(tier.Unlock)) return Refuse(p, "You have not learned this refinement layer yet (jade slip: " + (tier.Unlock == "basic" ? "none needed" : tier.Unlock) + ").");
                int st = QebEco.Standing(actor) + QebArs.Craft(actor, "refine");
                if (st < tier.Standing) return Refuse(p, "Your cultivation standing (" + st + ") is too low; layer " + tierN + " needs standing " + tier.Standing + ".");
                string bad = Ineligible(actor, target, path); if (bad != null) return Refuse(p, bad);
                var cur = target.GetPart<QebRefinement>();
                int have = cur == null ? 0 : cur.Tier;
                if (cur != null && cur.Path != path.Id) return Refuse(p, "This item already carries the " + (QebEco.Path(cur.Path) == null ? cur.Path : QebEco.Path(cur.Path).Name) + " refinement. An item takes one path only.");
                if (tierN != have + 1) return Refuse(p, have >= path.MaxTier ? "This item is fully refined on this path." : "The next layer is " + (have + 1) + ".");
                bool elemental = false; string essSlot = null;
                foreach (var s in tier.In) if (s.Match.Text.Contains("affinity=flame|frost|bolt|acid")) { elemental = true; essSlot = s.Slot; }
                if (elemental)
                {
                    string el = cur != null && !string.IsNullOrEmpty(cur.Element) ? cur.Element : p.Element;
                    if (string.IsNullOrEmpty(el)) return Refuse(p, "Choose the element (flame, frost, bolt or acid) by naming an essence.");
                    if (cur != null && !string.IsNullOrEmpty(cur.Element) && p.Element.Length > 0 && p.Element != cur.Element) return Refuse(p, "This item is attuned to " + cur.Element + " and cannot change element.");
                    p.Element = el;
                }
                string why; List<QebEcoSlotView> views; List<QebEcoPick> picks;
                bool ok = Resolve(actor, tier.In, elemental ? p.Element : null, essSlot, out views, out picks, out why);
                p.Slots = views; p.Picks = picks;
                p.Summary = Effects(path, tier, p.Element);
                if (!ok) return Refuse(p, why);
                return p;
            }
            catch (Exception ex) { LastError = "PlanRefine: " + ex; MetricsManager.LogError("QebEcoTx.PlanRefine: " + ex); return Refuse(p, "The refinement could not be evaluated (see the log)."); }
        }

        public static string Effects(QebEcoPath path, QebEcoTier t, string element)
        {
            var sb = new StringBuilder();
            foreach (var kv in t.Fx)
            {
                if (sb.Length > 0) sb.Append(", ");
                int v = kv.Value;
                switch (kv.Key)
                {
                    case "AV": sb.Append(v >= 0 ? "+" : "").Append(v).Append(" AV"); break;
                    case "DV": sb.Append(v >= 0 ? "+" : "").Append(v).Append(" DV"); break;
                    case "MA": sb.Append(v >= 0 ? "+" : "").Append(v).Append(" MA"); break;
                    case "R": sb.Append("+").Append(v).Append("% ").Append(ElementName(element)).Append(" resistance"); break;
                    case "Dmg": sb.Append(v >= 0 ? "+" : "").Append(v).Append(" damage"); break;
                    case "Hit": sb.Append(v >= 0 ? "+" : "").Append(v).Append(" to-hit"); break;
                    case "Pen": sb.Append(v >= 0 ? "+" : "").Append(v).Append(" penetration"); break;
                    case "Vein": sb.Append("its art costs and recovers ").Append(v).Append("% less"); break;
                    case "Cd": sb.Append("-").Append(v).Append("% cooldown"); break;
                }
            }
            return sb.ToString();
        }
        public static string ElementName(string element) { return element == "flame" ? "heat" : element == "frost" ? "cold" : element == "bolt" ? "electrical" : element == "acid" ? "acid" : "elemental"; }

        // ------------------------------------------------------------------ commit
        sealed class Held { public GameObject Obj; public int Count, Before; public bool Full; }

        static QebEcoResult Fail(string msg) { Refusals++; return new QebEcoResult { Ok = false, Committed = false, Message = msg }; }

        static bool SamePicks(QebEcoPlan a, QebEcoPlan b)
        {
            if (a.Picks.Count != b.Picks.Count) return false;
            var d = new Dictionary<GameObject, int>(); foreach (var p in a.Picks) d[p.Obj] = p.Count;
            foreach (var p in b.Picks) { int c; if (!d.TryGetValue(p.Obj, out c) || c != p.Count) return false; }
            return true;
        }

        public static QebEcoResult Commit(GameObject actor, QebEcoPlan plan)
        {
            if (actor == null || plan == null) return Fail("Nothing to carry out.");
            if (plan.Used) return Fail("That operation was already carried out.");
            plan.Used = true;                                  // single use, before anything can fail
            if (plan.Refusal != null) return Fail(plan.Refusal);
            QebEcoPlan again = plan.Op == "refine" ? PlanRefine(actor, plan.Path, plan.Tier.N, plan.Target, plan.Element) : PlanRecipe(actor, plan.Recipe, plan.Target);
            if (again.Refusal != null) return Fail(again.Refusal);
            if (!SamePicks(plan, again) || again.Target != plan.Target && plan.Op != "refill") return Fail("Your pack changed while the menu was open. Open the formula again.");
            var held = new List<Held>(); GameObject output = null; bool delivered = false; QebRefinement.Snapshot snap = null; GameObject refined = null; int gourdBefore = -1; QebTreasure gourd = null;
            try
            {
                Step("validated");
                if (again.Op == "recipe")
                {
                    output = GameObject.Create(again.Recipe.Out);
                    if (output == null) throw new InvalidOperationException("output could not be created: " + again.Recipe.Out);
                    if (again.Recipe.OutQty > 1) { Stacker st; if (output.TryGetPart(out st)) st.StackCount = again.Recipe.OutQty; }
                }
                Step("prepared");
                int i = 0;
                foreach (var pick in again.Picks)
                {
                    if (!GameObject.Validate(pick.Obj) || pick.Obj.Count < pick.Count) throw new InvalidOperationException("ingredient changed: " + pick.Name);
                    var h = new Held { Obj = pick.Obj, Count = pick.Count, Before = pick.Obj.Count, Full = pick.Count >= pick.Obj.Count };
                    if (h.Full) { pick.Obj.RemoveFromContext(); held.Add(h); }
                    else { pick.Obj.Count = h.Before - h.Count; held.Add(h); }
                    Step("consume:" + (i++));
                }
                Step("consumed");
                // ---- commit point: deliver
                if (again.Op == "recipe")
                {
                    if (!actor.TakeObject(output, NoStack: false, Silent: true, EnergyCost: 0))
                    {
                        var cell = actor.CurrentCell; if (cell == null) throw new InvalidOperationException("output could not be delivered");
                        cell.AddObject(output);
                    }
                }
                else if (again.Op == "refill")
                {
                    gourd = again.Target.GetPart<QebTreasure>(); gourdBefore = gourd.Charges;
                    gourd.Charges = Math.Min(gourd.MaxCharges, gourd.Charges + 1);
                }
                else
                {
                    refined = again.Target; var part = refined.GetPart<QebRefinement>();
                    if (part == null) { part = new QebRefinement(); snap = null; refined.AddPart(part); part.Fresh = true; }
                    else snap = part.Take();
                    part.SetTier(again.Path, again.Tier, again.Element);
                }
                delivered = true;
                Step("delivered");
            }
            catch (Exception ex)
            {
                if (!delivered)
                {
                    LastError = "rollback: " + ex.Message;
                    Rollback(actor, held, output, refined, snap, gourd, gourdBefore);
                    Rollbacks++; MetricsManager.LogError("QebEcoTx.Commit rolled back: " + ex);
                    return new QebEcoResult { Ok = false, Committed = false, Error = ex.Message, Message = "The operation failed and was undone; nothing was consumed (" + ex.Message + ")." };
                }
                LastError = "post-commit: " + ex.Message;
                MetricsManager.LogError("QebEcoTx.Commit post-commit fault (operation stays committed): " + ex);
            }
            Finalize(held);
            Commits++;
            string msg = plan.Op == "refine" ? again.Target.GetDisplayName(Stripped: true, Single: true) + " is refined: " + again.Summary + "." : plan.Op == "refill" ? again.Summary : "You refine " + again.Summary;
            return new QebEcoResult { Ok = true, Committed = true, Output = output, Message = msg };
        }

        static void Rollback(GameObject actor, List<Held> held, GameObject output, GameObject refined, QebRefinement.Snapshot snap, QebTreasure gourd, int gourdBefore)
        {
            try
            {
                if (output != null && GameObject.Validate(output)) { try { if (output.InInventory != null || output.CurrentCell != null) output.RemoveFromContext(); output.Obliterate(); } catch (Exception e) { MetricsManager.LogError("QebEcoTx rollback output: " + e); } }
                if (refined != null) { var part = refined.GetPart<QebRefinement>(); if (part != null) { if (part.Fresh) { part.Revert(); refined.RemovePart(part); } else if (snap != null) part.Restore(snap); } }
                if (gourd != null && gourdBefore >= 0) gourd.Charges = gourdBefore;
                // pass 1: partially used stacks get their count back first, so a detached stack re-added in pass 2 merges into the right total
                for (int i = held.Count - 1; i >= 0; i--)
                {
                    var h = held[i]; if (h.Full) continue;
                    try { h.Obj.Count = h.Before; }
                    catch (Exception e) { MetricsManager.LogError("QebEcoTx rollback restore: " + e); }
                }
                for (int i = held.Count - 1; i >= 0; i--)
                {
                    var h = held[i]; if (!h.Full) continue;
                    try
                    {
                        if (h.Full) { if (!actor.TakeObject(h.Obj, NoStack: false, Silent: true, EnergyCost: 0)) { var c = actor.CurrentCell; if (c != null) c.AddObject(h.Obj); } }
                        else h.Obj.Count = h.Before;
                    }
                    catch (Exception e) { MetricsManager.LogError("QebEcoTx rollback restore: " + e); }
                }
            }
            catch (Exception e) { MetricsManager.LogError("QebEcoTx rollback: " + e); }
        }

        static void Finalize(List<Held> held)
        {
            foreach (var h in held)
            {
                if (!h.Full) continue;
                try { h.Obj.Obliterate(); }
                catch (Exception e) { MetricsManager.LogError("QebEcoTx finalize: " + e); }
            }
        }
    }
}
