using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XRL.World.Anatomy;
using XRL.World.Parts.Mutation;
using QudEvolutionBenchmark;

// v0.5.1 Cultivation Training Interface.
// The native Evolution page gains three sections (tabs): Evolution (the unchanged tree / list), Natural Weapons and
// Organs. Before this file, organ training was reachable on the page only through the List view toggle and
// innate-weapon tempering only through the Inventory -> Ctrl+E popup. Nothing here adds a progression rule: the
// data half only READS the existing systems (QebInnateWeapon, QebMastery, the OMP fields of QebEvolutionPart) and the
// two actions go through QebEvolutionPart.ApplyStatusAction to the shipped operations (TryTrainOrgan, Temper).

namespace XRL.World.Parts
{
    public partial class QebEvolutionPart
    {
        static ConsoleLib.Console.IRenderable OrganIcon(BaseMutation organ)
        {
            try { return organ == null ? null : organ.GetIcon(); } catch (Exception) { return null; }
        }

        static string OrganKind(string id, System.Xml.XmlElement descriptor)
        {
            if (id.EndsWith(".core", StringComparison.Ordinal)) return "Core organ";
            if (id.EndsWith(".secondary", StringComparison.Ordinal)) return "Secondary organ";
            var law = LawData.ForOrgan(id);
            if (law != null) return law.Kind == "ascension" ? law.Alignment + " ascension organ" : law.Kind == "heritage" ? "Heritage organ" : "Primary cultivation organ";
            if (descriptor.GetAttribute("Kind") == "cultivation") return "Cultivation organ";
            return "Form organ";
        }

        // Technique names of one organ split by its own stage: what it grants now, and what later stages add.
        static void OrganTechniques(string id, System.Xml.XmlElement descriptor, int stage, List<string> unlocked, List<string> upcoming)
        {
            Action<string, int, bool> add = (name, unlock, passive) =>
            {
                if (string.IsNullOrEmpty(name)) return;
                if (stage >= unlock) unlocked.Add(name + (passive ? " (passive)" : ""));
                else upcoming.Add(name + (passive ? " (passive)" : "") + " - at stage " + unlock);
            };
            string kind = descriptor.GetAttribute("Kind");
            var law = LawData.ForOrgan(id);
            if (law != null) { foreach (var t in law.Techniques) if (t != null) add(t.Name, t.Unlock, false); return; }
            if (kind == "cultivation")
            {
                var apex = QebApexData.Lineage(descriptor.GetAttribute("Lineage"));
                if (apex != null) foreach (var t in apex.Techniques) if (t != null) add(t.Name, t.Unlock, false);
                return;
            }
            QebMechTech[] rows = null;
            try { rows = QebMechCatalog.ForOrgan(id); } catch (Exception) { }
            if (rows != null && rows.Length > 0) { foreach (var t in rows) if (t != null) add(t.Name, t.Unlock, t.Passive); return; }
            string ability = descriptor.GetAttribute("Ability");
            if (ability != "" && ability != "none") add(QebAbilityData.Ability(ability).GetAttribute("Name"), 0, false);
        }

        TrainingInfo OrganTraining(string id, System.Xml.XmlElement descriptor, BaseMutation organ, string reason, int level)
        {
            var info = new TrainingInfo();
            try
            {
                info.Kind = OrganKind(id, descriptor);
                if (organ == null) { info.Checks = new[] { "UNMET: This organ is missing from your body." }; return info; }
                int stage = QebMastery.Stage(organ), cap = QebMastery.Cap(stage), kept = QebMastery.Retained(ParentObject, organ.Name), effective = QebMastery.Effective(organ);
                int nativeMax = organ.GetMaxLevel(), nativeCap = organ.GetMutationCap(), bonus = organ.Level - organ.BaseLevel;
                int trainCap = Math.Min(level, nativeMax);
                if (nativeCap > 0) trainCap = Math.Min(trainCap, nativeCap - bonus);
                trainCap = Math.Max(trainCap, organ.BaseLevel);
                info.BarLabels = new[]
                {
                    "Base rank " + organ.BaseLevel + " of " + trainCap + " trainable at character level " + level,
                    "Effective mastery " + effective + " of " + cap + " (the mastery cap at stage " + stage + ")"
                };
                info.BarHave = new[] { organ.BaseLevel, Math.Min(effective, cap) };
                info.BarOf = new[] { trainCap, cap };
                info.Facts = new[]
                {
                    "OMP available: " + OrganPoints + ". Training one rank costs 1 OMP and one action.",
                    "Effective mastery " + effective + " = base rank " + organ.BaseLevel + (bonus != 0 ? " (" + organ.Level + " with temporary modifiers)" : "") +
                        (kept > 1 ? " + " + (kept - 1) + " retained from earlier forms" : "; nothing retained from earlier forms yet") + "."
                };
                var checks = new List<string>
                {
                    (OrganPoints >= 1 ? "MET: " : "UNMET: ") + "1 OMP to spend (you have " + OrganPoints + "; each character level gained grants 1)",
                    (organ.BaseLevel < level ? "MET: " : "UNMET: ") + "Base rank below your character level (rank " + organ.BaseLevel + ", level " + level + ")",
                    (organ.CanIncreaseLevel() ? "MET: " : "UNMET: ") + "Below the native mutation limits (maximum rank " + nativeMax + (nativeCap > 0 ? "; rank " + nativeCap + " at your level" : "") + ")"
                };
                if (reason != "Ready" && reason != "Need 1 OMP" && reason != "At character-level cap" && reason != "Native mutation cap") checks.Add("UNMET: " + reason);
                info.Checks = checks.ToArray();
                var unlocked = new List<string>(); var upcoming = new List<string>();
                try { OrganTechniques(id, descriptor, stage, unlocked, upcoming); } catch (Exception) { }
                info.Unlocked = unlocked.ToArray(); info.Upcoming = upcoming.ToArray();
                info.NotesTitle = "Retained mastery";
                info.Notes = new[]
                {
                    "Evolution returns the displayed base rank to 1, but the strength you trained is banked as retained mastery at that moment. " +
                        "Effective mastery never falls; it is only capped by stage (" + cap + " now, " + QebMastery.CapMax + " at stage " + QebMastery.MaxStage + ").",
                    "If you evolved now, this organ would carry effective mastery " + QebMastery.Projected(organ) + " at base rank 1 (before the next stage's cap)."
                };
            }
            catch (Exception error) { info.Notes = new[] { "Some details are unavailable: " + error.Message }; }
            return info;
        }

        static string WeaponIcon(GameObject weapon, BodyPart part)
        {
            string key = (weapon.Blueprint ?? "") + " " + (weapon.GetPart<MeleeWeapon>()?.Attributes ?? "");
            string art = key.Contains("Bite") || key.Contains("Maw") || key.Contains("Mandible") ? "fang" :
                key.Contains("Horn") ? "horn" : key.Contains("Hoof") ? "hoof" : key.Contains("Tail") ? "tail" :
                key.Contains("Rim") || key.Contains("Edge") || key.Contains("Gnomon") ? "edge" :
                part.Type == "Hand" || key.Contains("Fist") ? "fist" : "touch";
            return "QEB/UI/weapon_" + art + ".png";
        }

        static string Signed(int value) { return value >= 0 ? "+" + value : value.ToString(); }
        static string Capital(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        // One choice per distinct innate natural weapon (identical weapons on several limbs share a row). The
        // refinement tier belongs to the actor, so every row shows the same track and one tempering refines them all.
        void AddWeaponChoices(List<EvolutionChoice> choices, out string headerLine, out bool ready)
        {
            var actor = ParentObject; var w = QebInnateWeapon.For(actor); var body = actor.Body;
            headerLine = null; ready = false;
            if (w == null || body == null)
            {
                choices.Add(new EvolutionChoice
                {
                    Panel = EvolutionPanel.Weapon, Id = "weapon:none", Name = "Innate weapons not ready", Summary = "Pass one turn, then reopen",
                    Status = "Unavailable", Blockers = "Innate-weapon progression attaches on your first turn in this body.",
                    Training = new TrainingInfo { Kind = "Innate weapon", Notes = new[] { "Innate-weapon progression attaches to your original Monster body on its first turn. Close this screen, pass one turn and reopen it." }, NotesTitle = "Why nothing is listed" }
                });
                return;
            }
            int tier = Math.Max(0, Math.Min(QebInnateWeapon.MaxTier, w.Tier)), cap = QebInnateWeapon.TierCap(actor), stage = QebInnateWeapon.StageOf(actor), max = QebInnateWeapon.MaxTier;
            string why; ready = QebInnateWeapon.CanTemper(actor, out why);
            int cost = tier < max ? QebInnateWeapon.TemperCost(tier) : 0;
            headerLine = "Innate weapons: " + QebInnateWeapon.Realms[tier] + " (tier " + tier + "/" + max + "), refinement " + w.Refinement + (tier < max ? "/" + cost : "");
            bool handless = QebInnateWeapon.Handless(actor); string element = QebInnateWeapon.Element(actor); bool earth = QebInnateWeapon.Lineage(actor) == "earth";

            var groups = new List<List<BodyPart>>();
            foreach (var part in body.GetParts())
            {
                if (!QebInnateWeapon.IsInnate(part)) continue;
                var d = part.DefaultBehavior; var mw = d.GetPart<MeleeWeapon>();
                var match = groups.FirstOrDefault(g =>
                {
                    var o = g[0].DefaultBehavior; var om = o.GetPart<MeleeWeapon>();
                    return o.Blueprint == d.Blueprint && om.BaseDamage == mw.BaseDamage && om.PenBonus == mw.PenBonus && om.HitBonus == mw.HitBonus;
                });
                if (match == null) groups.Add(new List<BodyPart> { part }); else match.Add(part);
            }
            if (groups.Count == 0)
            {
                choices.Add(new EvolutionChoice
                {
                    Panel = EvolutionPanel.Weapon, Id = "weapon:none", Name = "No innate weapons", Summary = "Nothing to refine on this body",
                    Status = "Unavailable", Blockers = "This body has no natural weapon of its own.",
                    Training = new TrainingInfo { Kind = "Innate weapon", NotesTitle = "Why nothing is listed", Notes = new[]
                    {
                        "Only the natural weapons that belong to your form's own anatomy (bites, claws, fists, elemental contact and similar) can be refined. " +
                        "Weapons granted by a mutation and equipment you wield are not innate weapons and are never changed here.",
                        "If a limb that carries a natural weapon is dismembered or covered, it returns here once the limb is restored."
                    } }
                });
                return;
            }

            var realms = QebInnateWeapon.Realms;
            var checks = new List<string>();
            if (tier >= max) checks.Add("MET: The highest realm, " + realms[max] + ", is reached. Nothing further to temper.");
            else
            {
                checks.Add((tier < cap ? "MET: " : "UNMET: ") + "Tier below your stage cap (tier " + tier + ", cap " + cap + " = 2 x stage " + stage + (tier < cap ? ")" : "; evolve to raise it)"));
                checks.Add((w.Refinement >= cost ? "MET: " : "UNMET: ") + cost + " refinement for the next tier (you have " + w.Refinement + ")");
                if (!ready && tier < cap && w.Refinement >= cost) checks.Add("UNMET: " + why);
            }
            string caption = realms[tier] + ", tier " + tier + " of " + max + ". Attainable at stage " + stage + ": tier " + cap +
                (cap < max ? " (the cap is 2 x stage; each evolution raises it by 2)." : ".") + (tier < max ? " Next: " + realms[tier + 1] + " for " + cost + " refinement and one action." : "");
            var notes = new List<string>
            {
                "Landed strikes with your own natural weapons on creatures outside your party earn refinement: 1 per turn, and a second hit in the same turn has a " +
                    QebInnateWeapon.SecondHitChance + "% chance of 1 more. At most " + QebInnateWeapon.ZoneGainCap + " per zone visit; a new zone refills that only after " +
                    QebInnateWeapon.ZoneRefillTurns + " turns. Lifetime earned: " + w.RefinementEarned + ".",
                "Tempering refines every innate weapon of this body together: the tier belongs to you, not to one limb. Tier and refinement are kept through evolution."
            };

            int index = 0;
            foreach (var g in groups)
            {
                var part = g[0]; var d = part.DefaultBehavior; var mw = d.GetPart<MeleeWeapon>();
                string name = Capital(d.Render != null && !string.IsNullOrEmpty(d.Render.DisplayName) ? ConsoleLib.Console.ColorUtility.StripFormatting(d.Render.DisplayName) : d.Blueprint);
                string where = string.Join(", ", g.Select(p => p.Name));
                var ed = d.GetPart<ElementalDamage>();
                string riderNow = ed == null ? "none" : ed.Damage + " " + ed.Attributes + " (" + ed.Chance + "%)";
                string die = null, rider = null; int pen = 0, hit = 0;
                bool projected = tier < max && QebInnateWeapon.Project(actor, d, tier + 1, out die, out pen, out hit, out rider);
                string[,] compare;
                if (projected)
                {
                    compare = new string[4, 4]
                    {
                        { "Damage", mw.BaseDamage, die, die == mw.BaseDamage ? "" : "improved" },
                        { "Penetration bonus", Signed(mw.PenBonus), Signed(pen), pen == mw.PenBonus ? "" : Signed(pen - mw.PenBonus) },
                        { "To-hit bonus", Signed(mw.HitBonus), Signed(hit), hit == mw.HitBonus ? "" : Signed(hit - mw.HitBonus) },
                        { "Element rider", riderNow, rider ?? "none", (rider ?? "none") == riderNow ? "" : "improved" }
                    };
                }
                else
                {
                    compare = new string[4, 4]
                    {
                        { "Damage", mw.BaseDamage, "", "" }, { "Penetration bonus", Signed(mw.PenBonus), "", "" },
                        { "To-hit bonus", Signed(mw.HitBonus), "", "" }, { "Element rider", riderNow, "", "" }
                    };
                }
                var ladder = new string[max + 1];
                for (int t = 0; t <= max; t++)
                {
                    string ld, lr; int lp, lh;
                    string stats = QebInnateWeapon.Project(actor, d, t, out ld, out lp, out lh, out lr) ?
                        ld + ", pen " + Signed(lp) + ", to-hit " + Signed(lh) + (lr == null ? "" : ", rider " + lr) : "";
                    ladder[t] = (t < tier ? "+ " : t == tier ? "@ " : t <= cap ? "> " : "# ") + t + " " + realms[t] + ": " + stats +
                        (t == 0 ? " (untempered)" : " / costs " + QebInnateWeapon.TemperCost(t - 1)) + (t > cap ? " / needs stage " + ((t + 1) / 2) : "");
                }
                var facts = new List<string>
                {
                    "Carried by: " + where + (g.Count > 1 ? " (" + g.Count + " identical weapons)" : "") + ". Skill: " + mw.Skill + ". Attribute: " + mw.Stat + " (modifier " + Signed(actor.StatMod(mw.Stat)) + ")."
                };
                if (handless) facts.Add("Handless lineage: one die step higher and +1 penetration per 2 tiers.");
                if (element != null) facts.Add("Element rider from tier " + QebInnateWeapon.RiderTier + ": " + element + " damage on a hit.");
                else if (earth) facts.Add("Earth lineage: +1 penetration from tier " + QebInnateWeapon.RiderTier + " instead of an element rider.");
                char fg = element == "Heat" ? 'R' : element == "Cold" ? 'C' : element == "Electric" ? 'W' : element == "Acid" ? 'G' : element == "Umbral" ? 'm' : 'y';
                choices.Add(new EvolutionChoice
                {
                    Panel = EvolutionPanel.Weapon, Id = "weapon:" + d.Blueprint + ":" + index++, Name = name + (g.Count > 1 ? " x" + g.Count : ""),
                    Summary = realms[tier] + " / " + mw.BaseDamage + ", pen " + Signed(mw.PenBonus) + ", to-hit " + Signed(mw.HitBonus),
                    Status = ready ? "Ready / costs " + cost + " refinement and one action" : tier >= max ? "Complete / " + realms[max] : "Locked / " + why,
                    Available = ready, Blockers = ready ? "" : why, Action = "Temper / " + cost + " refinement",
                    Icon = ConsoleLib.Console.Renderable.UITile(WeaponIcon(d, part), fg, tier > 0 ? 'W' : 'w'),
                    Training = new TrainingInfo
                    {
                        Kind = "Innate weapon", TrackNames = realms, TrackAt = tier, TrackCap = cap, TrackCaption = caption, TrackNotes = ladder,
                        BarLabels = tier < max ? new[] { "Refinement " + w.Refinement + " of " + cost + " for " + realms[tier + 1] } : new[] { "Refinement " + w.Refinement + " (nothing left to temper)" },
                        BarHave = new[] { tier < max ? Math.Min(w.Refinement, cost) : 1 }, BarOf = new[] { tier < max ? cost : 1 },
                        Compare = compare, CompareFrom = "Tier " + tier, CompareTo = projected ? "Tier " + (tier + 1) : "",
                        Facts = facts.ToArray(), Checks = checks.ToArray(), Notes = notes.ToArray(), NotesTitle = "Earning refinement"
                    }
                });
            }
        }
    }
}

namespace QudEvolutionBenchmark
{
    internal enum PageSection { Evolution, Weapons, Organs }

    public sealed partial class QebEvolutionStatusPage
    {
        // Ctrl+1/2/3 by default (Commands.xml, Layer StatusScreens; natively bound only in the Adventure layer).
        static readonly string[] SectionCommands = { "QebEvolutionSectionEvolution", "QebEvolutionSectionWeapons", "QebEvolutionSectionOrgans" };
        const float TabTop = -86, TabBottom = -120, PaneTop = -125;
        readonly Row[] tabs = new Row[3];
        readonly List<int> rowChoice = new List<int>(); // row index -> index into snapshot.Choices
        PageSection section;

        void BuildTabs()
        {
            var bar = Rect("Sections", transform);
            Place(bar, new Vector2(0, 1), Vector2.one, 10, TabBottom, -10, TabTop);
            for (int i = 0; i < tabs.Length; i++)
            {
                var target = (PageSection)i;
                tabs[i] = MakeRow(bar, () => { if (CanInteract() && !review) SetSection(target); });
                Place(tabs[i].Rect, new Vector2(i / 3f, 0), new Vector2((i + 1) / 3f, 1), i == 0 ? 0 : 3, 0, i == 2 ? 0 : -3, 0);
                tabs[i].Label.alignment = TextAlignmentOptions.Center;
                ShrinkToFit(tabs[i].Label, 17);
            }
        }

        void PaintTabs()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                bool on = (int)section == i;
                string label = i == 0 ? "Evolution" : i == 1 ? "Natural Weapons" : "Organs";
                string badge = snapshot == null ? "" : i == 1 && snapshot.WeaponReady ? "  - ready to temper" :
                    i == 2 && snapshot.Points > 0 ? "  - " + snapshot.Points + " OMP to spend" : "";
                var tab = tabs[i];
                tab.Focused = on;
                tab.Background.color = on ? Focus : Inset;
                tab.Border.enabled = on;
                tab.Label.color = on ? Accent : badge != "" ? Warning : Ink;
                tab.Label.text = label + " " + KeyHint(SectionCommands[i]) + badge;
            }
        }

        bool InSection(EvolutionChoice choice)
        {
            return section == PageSection.Weapons ? choice.Panel == EvolutionPanel.Weapon :
                section == PageSection.Organs ? choice.Panel == EvolutionPanel.Organ : choice.Panel != EvolutionPanel.Weapon;
        }

        int FirstInSection()
        {
            if (snapshot != null) for (int i = 0; i < snapshot.Choices.Count; i++) if (InSection(snapshot.Choices[i])) return i;
            return -1;
        }

        // Called from Refresh after the saved selection is restored: a training section never shows another panel's row.
        void ClampSelectionToSection()
        {
            if (snapshot == null) return;
            if (selection >= 0 && selection < snapshot.Choices.Count && InSection(snapshot.Choices[selection])) return;
            int first = FirstInSection();
            if (first < 0) { section = PageSection.Evolution; first = 0; }
            selection = first;
        }

        void Remember()
        {
            if (snapshot == null) return;
            savedActor = new WeakReference<XRL.World.GameObject>(actor);
            savedForm = snapshot.FormId;
            if (selection >= 0 && selection < snapshot.Choices.Count) savedChoice = ChoiceKey(snapshot.Choices[selection]);
        }

        void SetSection(PageSection target)
        {
            if (snapshot == null || review || pending || target == section) return;
            StopPreview(true);
            section = target;
            actionFocused = false;
            notice = null;
            treeMode = target == PageSection.Evolution && tree != null && !listPreferred;
            if (target == PageSection.Evolution) selection = treeMode && TreeNode != null && TreeNode.Choice >= 0 ? TreeNode.Choice : 0;
            ClampSelectionToSection();
            Remember();
            if (treeMode)
            {
                LayoutTree();
                if (!centrePending) { ApplyZoom(); EnsureVisible(node); }
            }
            BuildRows();
            navigationScroll.verticalNormalizedPosition = 1;
            ApplyMode();
            PaintDetail();
            if (!treeMode) KeepRowVisible();
        }

        static void AddIcon(Transform owner, ConsoleLib.Console.IRenderable icon, RectTransform art)
        {
            var image = art.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            var tile = art.gameObject.AddComponent<UIThreeColorProperties>();
            tile.image = image;
            try { tile.FromRenderable(icon); image.enabled = image.sprite != null; }
            catch (Exception) { image.enabled = false; }
        }

        void AddRowIcon(Row row, ConsoleLib.Console.IRenderable icon)
        {
            if (icon == null) return;
            var art = Rect("Icon", row.Rect);
            Place(art, new Vector2(0, .5f), new Vector2(0, .5f), 8, -24, 40, 24);
            AddIcon(row.Rect, icon, art);
            Place(row.Label.rectTransform, Vector2.zero, Vector2.one, 48, 1, -7, -1);
        }

        void PaintTraining(EvolutionChoice choice)
        {
            var t = choice.Training ?? new TrainingInfo();
            var head = Rect("Training heading", detailContent);
            var line = head.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.spacing = 10;
            line.childControlWidth = line.childControlHeight = true;
            line.childForceExpandWidth = line.childForceExpandHeight = false;
            line.childAlignment = TextAnchor.MiddleLeft;
            if (choice.Icon != null)
            {
                var art = Rect("Icon", head);
                var size = art.gameObject.AddComponent<LayoutElement>();
                size.minWidth = size.preferredWidth = 32; size.minHeight = size.preferredHeight = 48;
                AddIcon(head, choice.Icon, art);
            }
            var name = Text("Name", head, choice.Name, 23, Accent);
            name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            AddText((string.IsNullOrEmpty(t.Kind) ? "" : t.Kind + "  /  ") + choice.Status, 18, choice.Available ? Accent : Warning);

            if (t.TrackNames != null)
            {
                Section(detailContent, "Refinement track");
                PaintTrack(t);
                if (t.TrackCaption != null) AddText(t.TrackCaption, 16, Muted);
            }
            if (t.BarLabels != null)
            {
                if (t.TrackNames == null) Section(detailContent, "Rank and mastery");
                for (int i = 0; i < t.BarLabels.Length; i++) PaintBar(t.BarLabels[i], t.BarHave[i], t.BarOf[i], i == 0 ? Accent : HolyLane);
            }
            if (t.Facts != null) foreach (string fact in t.Facts) AddText(fact);
            if (t.Compare != null)
            {
                Section(detailContent, t.CompareTo == "" ? "Current values" : "This tier and the next");
                PaintAttributes(t.Compare, t.CompareTo != "", t.CompareFrom, t.CompareTo);
            }
            if (choice.OrganChanges != null && choice.OrganChanges.Length > 0)
            {
                Section(detailContent, "This rank and the next");
                foreach (string change in choice.OrganChanges) AddText(change);
            }
            if (t.Checks != null && t.Checks.Length > 0)
            {
                Section(detailContent, "Requirements");
                foreach (string check in t.Checks) AddText(check, 17, check.StartsWith("UNMET", StringComparison.Ordinal) ? Warning : Ink);
            }
            if ((t.Unlocked != null && t.Unlocked.Length > 0) || (t.Upcoming != null && t.Upcoming.Length > 0))
            {
                Section(detailContent, "Techniques");
                AddText("Unlocked: " + (t.Unlocked == null || t.Unlocked.Length == 0 ? "none yet" : string.Join(", ", t.Unlocked)));
                if (t.Upcoming != null && t.Upcoming.Length > 0) AddText("Upcoming: " + string.Join("; ", t.Upcoming), 17, Muted);
            }
            if (t.TrackNotes != null)
            {
                Section(detailContent, "Every tier  (+ attained   @ current   > attainable now   # needs a later stage)");
                foreach (string step in t.TrackNotes)
                    AddText(step, 16, step.StartsWith("@", StringComparison.Ordinal) ? Accent : step.StartsWith("+", StringComparison.Ordinal) ? Muted :
                        step.StartsWith(">", StringComparison.Ordinal) ? Ink : SealedInk);
            }
            if (t.Notes != null && t.Notes.Length > 0)
            {
                Section(detailContent, t.NotesTitle ?? "Notes");
                foreach (string note in t.Notes) AddText(note, 17, Muted);
            }
            if (!string.IsNullOrEmpty(choice.Description))
            {
                Section(detailContent, "Description");
                if (!string.IsNullOrEmpty(choice.Requirements)) AddText(choice.Requirements, 16, Muted);
                AddText(choice.Description);
            }
        }

        // One pip per tier: attained (filled), current (bright, taller), attainable at this stage (outlined), beyond
        // the stage cap (dim). The tier number is printed in every pip, so colour is never the only cue.
        void PaintTrack(TrainingInfo t)
        {
            var track = Rect("Refinement track", detailContent);
            var layout = track.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 4;
            layout.padding = new RectOffset(2, 2, 2, 2);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < t.TrackNames.Length; i++)
            {
                bool done = i < t.TrackAt, here = i == t.TrackAt, open = i > t.TrackAt && i <= t.TrackCap;
                var pip = Panel("Tier", track, here ? Accent : done ? Focus : open ? Inset : Surface);
                pip.GetComponent<Image>().raycastTarget = false;
                var size = pip.gameObject.AddComponent<LayoutElement>();
                size.minWidth = 0; size.flexibleWidth = 1; size.minHeight = size.preferredHeight = here ? 38 : 30;
                var edge = pip.gameObject.AddComponent<Outline>();
                edge.effectColor = here ? Ink : done ? Accent : open ? Warning : SealedInk;
                edge.effectDistance = new Vector2(1, 1);
                var label = Text("Tier number", pip, (here ? "@" : done ? "+" : open ? ">" : "#") + i, 15, here ? Surface : done ? Accent : open ? Ink : SealedInk);
                Place(label.rectTransform, Vector2.zero, Vector2.one, 0, 0, 0, 0);
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
            }
        }

        void PaintBar(string label, int have, int of, Color colour)
        {
            AddText(label, 17, Ink);
            var back = Panel("Progress", detailContent, Inset);
            back.GetComponent<Image>().raycastTarget = false;
            var size = back.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = 10;
            var fill = Panel("Progress fill", back, colour);
            fill.GetComponent<Image>().raycastTarget = false;
            Place(fill, Vector2.zero, new Vector2(of <= 0 ? 1 : Mathf.Clamp01(have / (float)of), 1), 0, 0, 0, 0);
        }
    }
}
