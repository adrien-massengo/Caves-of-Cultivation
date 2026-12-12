using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using XRL;
using XRL.Rules;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;

// v0.5.7 equipment comparison (Options > Caves of Cultivation > OptionQebEquipmentComparison, checkbox, default Yes).
// Shows what an item would change compared with what the player has in the slot it would use. Original
// implementation, no Harmony, no saved state, never changes equipment or character state. MIT licence like the rest
// of the mod. This file: the comparison itself and the Look/description block. QebEquipCompareUi.cs: the short tags
// in the inventory, pick-up/selection and trade lists.
//
// Game symbols (VERIFIED_LOCAL, game build 2.0.211.58 decompile):
//   * XRL.World.GameObject.getComparisonBodypart(GameObject) - the part the game's own inventory tooltip compares
//     with (Qud.UI.InventoryLine.setData sets tooltipCompareGo = part.Equipped ?? part.DefaultBehavior). Armour/Clothes:
//     first part of Armor.WornOn with nothing equipped, else the first such part. Shields: the Shield.WornOn part that
//     holds a shield, else the first. Missile weapons: first empty part of MissileWeapon.GetSlotType(), else the
//     first. Melee weapons: the first PRIMARY part of MeleeWeapon.Slot that has something equipped, else null (the
//     primary part it found is then discarded); this feature then uses that same primary part (first Primary part of
//     the slot type, else the first part of the type). Thrown weapons go to "Thrown Weapon" parts (not compared here).
//   * Usability, without equipping anything: the query the equipment screen itself uses to list what fits a slot
//     (XRL.World.Parts.Inventory.GetEquipmentListForSlot -> QueryEquippableListEvent.FromPool(Actor, Item, SlotType,
//     RequireDesirable, RequirePossible) sent to the item; Armor/Shield/MeleeWeapon/MissileWeapon add the item when it
//     fits, including the slots-required and gigantic checks), plus the "too small" rule of BodyPart.DoEquip
//     (gigantic creature, non-gigantic item) and GameObject.GetSlotsRequiredFor(Actor, SlotType, FloorAtOne).
//   * Armor (XRL.World.Parts.Armor): AV/DV as shown in the display name, i.e. GetDisplayStatBonusEvent.GetFor(item,
//     part, "AV"|"DV", value), hidden when the ArmorStatsOverride property/tag exists or DisplayArmorStatsOnlyWhenEquipped
//     applies; MA, Heat, Cold, Elec, Acid, Strength, Agility, Toughness, Intelligence, Willpower, Ego,
//     SpeedBonus - SpeedPenalty ("Quickness"), CarryBonus ("carry capacity", %), ToHit ("to hit in melee") are
//     known to the player only when the description shows them: Armor.Describe and
//     ShouldDescribeStatBonusEvent.Check(item, part, <same words as Armor.DescribeBonus>, amount). AV/DV of armour
//     worn on several parts of one type are averaged by Armor.RecalculateArmor: Body.GetTypeArmorInfo(type, ref First,
//     ref Count, ref AV, ref DV), Math.Round(AV / Count), unless BodyPart.VariantTypeModel().NoArmorAveraging.
//   * Shield (XRL.World.Parts.Shield): AV (only while blocking, per its own description), DV (stat shift while
//     equipped); both shown only with DisplayStats. SpeedPenalty is never shown to the player and is not compared.
//   * MeleeWeapon: stats are shown only with the ShowMeleeWeaponStats tag/property (display name and description).
//     BaseDamage (average via XRL.Rules.Stat.RollAverageCached), penetration exactly as the display name computes it
//     (GetNormalPenetration(player) + RuleSettings.VISUAL_PENETRATION_BONUS; skipped when
//     IsAdaptivePenetrationActiveEvent.Check is true: adaptive, not a fixed number), HitBonus ("To-Hit"), Ego,
//     MaxStrengthBonus (bonus cap), Skill (weapon class).
//   * MissileWeapon: the description shows only the weapon class, an accuracy band from WeaponAccuracy (<=0 Very
//     High, <5 High, <10 Medium, <25 Low, else Very Low), AmmoPerAction (>1) and ShotsPerAction (>1 with
//     ShowShotsPerAction). Projectile damage comes from ammunition and is not compared.
//   * Weight: Physics.WeightEach (per item, the value the game's lists show). Weight unit: the inventory shows
//     "lbs.", the pick-up list "#".
//   * Natural gear: NaturalEquipment part (BeginBeingUnequippedEvent fails: "You can't remove ..."), IsNatural();
//     BodyPart.DefaultBehavior (fists, bites, the mod's innate weapons) is what a part uses while nothing is equipped.
//   * Understood(): epistemic status 2. Look text: OwnerGetShortDescriptionEvent (see QebLookInfo.cs), which the game
//     only sends for known objects.
namespace QudEvolutionBenchmark
{
    public enum QebCompareKind { None, Compared, FreeSlot, VsNatural, NaturalGear }

    public sealed class QebCompareEntry
    {
        public string Short, Long, Unit, LongUnit;
        public double Delta;
        public bool LowerIsBetter, Fraction;
        public int Priority;
        public bool Better { get { return LowerIsBetter ? Delta < 0 : Delta > 0; } }
    }

    public sealed class QebCompareResult
    {
        public QebCompareKind Kind;
        public string Reason = "";
        public bool Gear;
        public XRL.World.GameObject Item, Other;
        public BodyPart Part;
        public string SlotType;
        public bool Missile;
        public int PrimaryCompared;      // primary stats (AV, DV, damage, PV, accuracy...) known on both sides
        public readonly List<QebCompareEntry> Entries = new List<QebCompareEntry>(12);
        public readonly List<string> Notes = new List<string>(6);
    }

    [HasModSensitiveStaticCache]
    public static class QebEquipCompare
    {
        sealed class Handler : IEventHandler
        {
            public bool HandleEvent(OwnerGetShortDescriptionEvent E) { QebEquipCompare.OnDescribe(E); return true; }
        }

        sealed class Profile
        {
            public bool Armor, ArmorShown; public int AV, DV; public Armor ArmorPart;
            public bool Shield, ShieldShown; public int BlockAV, ShieldDV;
            public readonly int[] Bonus = new int[BonusCount];
            public readonly bool[] Known = new bool[BonusCount];
            public bool Melee, MeleeShown, PVAdaptive; public string Dice, Skill, Stat; public double Avg; public int PV, Hit, Cap;
            public bool Missile, ShotsShown; public int Band, Shots, Ammo; public string MSkill;
            public int Weight; public bool Conditional;
        }

        const int BonusCount = 14, RowMax = 3, AlternativesMax = 3;
        // Same words as Armor.DescribeBonus (ShouldDescribeStatBonusEvent receives exactly these).
        static readonly string[] DescribeNames = { "MA", "Heat Resistance", "Cold Resistance", "Electrical Resistance", "Acid Resistance", "Strength", "Agility", "Toughness", "Intelligence", "Willpower", "Ego", "Quickness", "carry capacity", "to hit in melee" };
        static readonly string[] ShortNames = { "MA", "Heat", "Cold", "Elec", "Acid", "Str", "Agi", "Tou", "Int", "Wil", "Ego", "Quick", "Carry", "MeleeHit" };
        static readonly string[] LongNames = { "MA", "heat resistance", "cold resistance", "electrical resistance", "acid resistance", "Strength", "Agility", "Toughness", "Intelligence", "Willpower", "Ego", "Quickness", "carry capacity", "to-hit in melee" };
        static readonly int[] BonusPriority = { 20, 30, 31, 32, 33, 40, 41, 42, 43, 44, 45, 25, 50, 46 };
        static readonly string[] Bands = { "Very High", "High", "Medium", "Low", "Very Low" };
        static readonly Handler handler = new Handler();
        static bool faulted, startLogged;

        // Diagnostics (read by the test controller by reflection; never saved).
        public static int Computations, BlocksAppended, TagsApplied, TagsRestored, TaggedNow;
        public static string LastTag = "", LastBlock = "", LastDecision = "";
        public static int UiPolls, UiFlags, UiRows, UiItems;

        [ModSensitiveCacheInit]
        public static void Init()
        {
            Computations = 0; BlocksAppended = 0; TagsApplied = 0; TagsRestored = 0; TaggedNow = 0;
            LastTag = ""; LastBlock = ""; LastDecision = ""; UiPolls = 0; UiFlags = 0; UiRows = 0; UiItems = 0; faulted = false;
            QebPlayerHook.Add(handler, OwnerGetShortDescriptionEvent.ID, Wanted);
            QebEquipCompareUi.Boot();
            if (!startLogged) { startLogged = true; MetricsManager.LogInfo("QEB equipment comparison: ready (option " + QebPresentationOptions.EquipmentComparison + ")."); }
        }

        // Option on, Bright Qud's own comparison not active, no error this session.
        public static bool Active { get { return !faulted && QebPresentationOptions.EquipmentComparisonOn && !QebCompat.StepAsideEquipmentComparison; } }
        static bool Wanted() { return !faulted && QebPresentationOptions.EquipmentComparisonOn; }

        internal static void Fault(string where, Exception x)
        {
            if (faulted) return;
            faulted = true;
            MetricsManager.LogWarning("QEB equipment comparison: disabled for this session after an error in " + where + ": " + x);
        }

        // ---------------------------------------------------------------- comparison

        // Real gear: an Armor or Shield part, or one of the four gear categories.
        static bool IsGear(XRL.World.GameObject item, string category)
        {
            return item.HasPart<Armor>() || item.HasPart<XRL.World.Parts.Shield>() || category == "Melee Weapons" || category == "Missile Weapons" || category == "Armor" || category == "Shields";
        }

        // forced: a specific body part (the equipment screen's empty-slot picker); null = the part the game compares with.
        // details: also build the explanatory notes of the Look block (names, alternatives); list tags do not need them.
        public static QebCompareResult Compute(XRL.World.GameObject player, XRL.World.GameObject item, BodyPart forced, bool details = true)
        {
            var r = new QebCompareResult { Item = item };
            Computations++;
            if (player == null || item == null || !XRL.World.GameObject.Validate(item)) return None(r, "no item");
            if (ReferenceEquals(item, player) || item.Equipped != null) return None(r, "equipped or carried as body equipment");
            if (!item.Understood()) return None(r, "not understood");
            string category = item.GetInventoryCategory();
            if (!IsGear(item, category)) return None(r, "not gear (" + category + ")");
            r.Gear = true;
            Body body = player.Body;
            if (body == null) return None(r, "your current body has no body plan");
            MeleeWeapon melee = item.GetPart<MeleeWeapon>();
            BodyPart part = forced;
            if (part == null)
            {
                try { part = player.getComparisonBodypart(item); } catch (Exception) { part = null; }
                if (part == null && category == "Melee Weapons" && melee != null) part = PrimaryOf(body, melee.Slot);
            }
            if (part == null) return None(r, "your current body has no slot for it");
            if (part.Type == "Thrown Weapon") return None(r, "thrown weapons are not compared");
            r.Part = part; r.SlotType = part.Type;
            if (!RoleFits(item, category, part.Type)) return None(r, "in a " + part.Type + " slot it would only be an improvised weapon");
            string unusable = Unusable(player, body, item, part.Type);
            if (unusable != null) return None(r, unusable);

            XRL.World.GameObject other = part.Equipped;
            if (other == null)
            {
                if (part.DefaultBehavior != null && melee != null && category == "Melee Weapons") { other = part.DefaultBehavior; r.Kind = QebCompareKind.VsNatural; }
                else r.Kind = QebCompareKind.FreeSlot;
            }
            else if (ReferenceEquals(other, item)) return None(r, "equipped");
            else if (other.HasPart<NaturalEquipment>())
            {
                r.Other = other; r.Kind = QebCompareKind.NaturalGear;
                LastDecision = "natural gear in " + part.Type;
                return r;
            }
            else r.Kind = QebCompareKind.Compared;
            r.Other = other;
            if (other != null && !other.Understood()) return None(r, "you do not understand the item in that slot");

            Profile a = Read(item, player), b = other != null ? Read(other, player) : Empty();
            r.Missile = a.Missile && !a.Melee && !a.Armor && !a.Shield;
            Diff(r, a, b);
            if (details) Notes(r, player, body, item, other, a, b);
            LastDecision = r.Kind + " " + part.Type + " vs " + (other == null ? "nothing" : other.Blueprint) + " entries=" + r.Entries.Count;
            return r;
        }

        static QebCompareResult None(QebCompareResult r, string why)
        {
            r.Kind = QebCompareKind.None; r.Reason = why; LastDecision = "none: " + why;
            return r;
        }

        // The equipment screen lists for a hand every item that can be wielded, e.g. a buckler as an improvised weapon:
        // its armour or shield statistics would not apply there, so it is compared only in the slot of its own role.
        static bool RoleFits(XRL.World.GameObject item, string category, string type)
        {
            Armor armor = item.GetPart<Armor>();
            if (armor != null && (armor.WornOn == type || armor.WornOn == "*")) return true;
            XRL.World.Parts.Shield shield = item.GetPart<XRL.World.Parts.Shield>();
            if (shield != null && shield.WornOn == type) return true;
            MissileWeapon missile = item.GetPart<MissileWeapon>();
            if (missile != null && missile.GetSlotType() == type) return true;
            MeleeWeapon melee = item.GetPart<MeleeWeapon>();
            if (melee != null && melee.Slot == type && (category == "Melee Weapons" || item.HasTagOrProperty("ShowMeleeWeaponStats"))) return true;
            return false;
        }

        static BodyPart PrimaryOf(Body body, string slot)
        {
            if (string.IsNullOrEmpty(slot)) return null;
            List<BodyPart> list = body.GetPart(slot);
            if (list == null || list.Count == 0) return null;
            for (int i = 0; i < list.Count; i++) if (list[i].Primary) return list[i];
            return list[0];
        }

        // Same query the equipment screen uses to list what fits a slot (nothing is equipped or changed).
        static string Unusable(XRL.World.GameObject player, Body body, XRL.World.GameObject item, string type)
        {
            if (item.HasTagOrProperty("CannotEquip") || item.HasTagOrProperty("NoEquip")) return "it cannot be equipped";
            if (!item.WantEvent(QueryEquippableListEvent.ID, MinEvent.CascadeLevel)) return "it cannot be equipped";
            QueryEquippableListEvent E = QueryEquippableListEvent.FromPool(player, item, type, false, true);
            bool fits;
            try { item.HandleEvent(E); fits = E.List.Contains(item); }
            finally { QueryEquippableListEvent.ResetTo(ref E); }
            if (!fits) return "your current body cannot use it in a " + type + " slot";
            if (player.IsGiganticCreature && type != "Floating Nearby" && !item.IsGiganticEquipment && !item.HasPropertyOrTag("GiganticEquippable") && !item.IsNatural())
                return "it is too small for you";
            int need = item.GetSlotsRequiredFor(player, type, false);
            if (need < 1) return "it is too small for you";
            if (need > body.GetPartCount(type)) return "it needs " + need + " " + type + " slots";
            return null;
        }

        static int Band(int accuracy) { return accuracy <= 0 ? 0 : accuracy < 5 ? 1 : accuracy < 10 ? 2 : accuracy < 25 ? 3 : 4; }

        static Profile Empty()
        {
            var p = new Profile();
            for (int i = 0; i < BonusCount; i++) p.Known[i] = true;
            p.ArmorShown = true; p.ShieldShown = true;
            return p;
        }

        static Profile Read(XRL.World.GameObject o, XRL.World.GameObject player)
        {
            Profile p = Empty();
            Armor armor = o.GetPart<Armor>();
            if (armor != null)
            {
                p.Armor = true; p.ArmorPart = armor;
                p.ArmorShown = o.GetPropertyOrTag("ArmorStatsOverride") == null && !(o.HasPropertyOrTag("DisplayArmorStatsOnlyWhenEquipped") && o.Equipped == null);
                if (p.ArmorShown)
                {
                    p.AV = GetDisplayStatBonusEvent.GetFor(o, armor, "AV", armor.AV);
                    p.DV = GetDisplayStatBonusEvent.GetFor(o, armor, "DV", armor.DV);
                }
                int[] raw = { armor.MA, armor.Heat, armor.Cold, armor.Elec, armor.Acid, armor.Strength, armor.Agility, armor.Toughness, armor.Intelligence, armor.Willpower, armor.Ego, armor.SpeedBonus - armor.SpeedPenalty, armor.CarryBonus, armor.ToHit };
                for (int i = 0; i < BonusCount; i++)
                {
                    if (raw[i] == 0) continue;
                    if (armor.Describe && ShouldDescribeStatBonusEvent.Check(o, armor, DescribeNames[i], raw[i])) p.Bonus[i] = raw[i];
                    else p.Known[i] = false;      // the player cannot see it: never revealed, never compared
                }
            }
            XRL.World.Parts.Shield shield = o.GetPart<XRL.World.Parts.Shield>();
            if (shield != null)
            {
                p.Shield = true; p.ShieldShown = shield.DisplayStats;
                if (p.ShieldShown) { p.BlockAV = shield.AV; p.ShieldDV = shield.DV; }
            }
            // Most items carry an improvised MeleeWeapon part (1d2 cudgel) that the game never shows: only a weapon whose
            // statistics are shown, or anything listed as a melee weapon, counts as a melee weapon here.
            MeleeWeapon melee = o.GetPart<MeleeWeapon>();
            bool shown = melee != null && o.HasTagOrProperty("ShowMeleeWeaponStats");
            if (melee != null && (shown || o.GetInventoryCategory() == "Melee Weapons"))
            {
                p.Melee = true;
                p.MeleeShown = shown;
                if (p.MeleeShown)
                {
                    p.Dice = melee.BaseDamage; p.Skill = melee.Skill; p.Stat = melee.Stat;
                    try { p.Avg = Stat.RollAverageCached(melee.BaseDamage); } catch (Exception) { p.Avg = double.NaN; }
                    int bonus = 0; string symbol = "";
                    if (IsAdaptivePenetrationActiveEvent.Check(o, ref bonus, ref symbol)) p.PVAdaptive = true;
                    else p.PV = melee.GetNormalPenetration(player) + RuleSettings.VISUAL_PENETRATION_BONUS;
                    p.Hit = melee.HitBonus; p.Cap = melee.MaxStrengthBonus;
                    p.Bonus[10] += melee.Ego;
                }
                else if (melee.Ego != 0) p.Known[10] = false;
            }
            MissileWeapon missile = o.GetPart<MissileWeapon>();
            if (missile != null)
            {
                p.Missile = true; p.Band = Band(missile.WeaponAccuracy); p.Shots = missile.ShotsPerAction; p.ShotsShown = missile.ShowShotsPerAction;
                p.Ammo = missile.AmmoPerAction; p.MSkill = missile.Skill;
            }
            p.Weight = o.Physics != null ? o.Physics.WeightEach : 0;
            p.Conditional = o.HasPartDescendedFrom<IPoweredPart>();
            return p;
        }

        static void Add(QebCompareResult r, double delta, string shortName, string longName, int priority, bool lowerBetter = false, string unit = "", string longUnit = "", bool fraction = false)
        {
            if (Math.Abs(delta) < 0.0001) return;
            r.Entries.Add(new QebCompareEntry { Delta = delta, Short = shortName, Long = longName, Priority = priority, LowerIsBetter = lowerBetter, Unit = unit, LongUnit = longUnit, Fraction = fraction });
        }

        static void Diff(QebCompareResult r, Profile a, Profile b)
        {
            bool vsNothing = r.Kind == QebCompareKind.FreeSlot;
            // Armour AV/DV (as displayed). Compared when either side has armour and both sides show it.
            if ((a.Armor || b.Armor) && a.ArmorShown && b.ArmorShown && !(a.Shield && !a.ShieldShown) && !(b.Shield && !b.ShieldShown))
            {
                r.PrimaryCompared++;
                Add(r, a.AV - b.AV, "AV", "AV", 10);
                Add(r, (a.DV + a.ShieldDV) - (b.DV + b.ShieldDV), "DV", "DV", 11);
            }
            else if ((a.Shield || b.Shield) && a.ShieldShown && b.ShieldShown && !a.Armor && !b.Armor)
            {
                r.PrimaryCompared++;
                Add(r, a.ShieldDV - b.ShieldDV, "DV", "DV", 11);
            }
            if ((a.Shield || b.Shield) && a.ShieldShown && b.ShieldShown)
            {
                r.PrimaryCompared++;
                Add(r, a.BlockAV - b.BlockAV, "Block AV", "shield AV (when blocking)", 12);
            }
            for (int i = 0; i < BonusCount; i++)
            {
                if (!a.Known[i] || !b.Known[i]) continue;
                string s = ShortNames[i], l = LongNames[i], unit = "", lunit = "";
                if (i == 12) { unit = "%"; lunit = "%"; }
                if (i == 13) s = "Hit";
                Add(r, a.Bonus[i] - b.Bonus[i], s, l, BonusPriority[i], false, unit, lunit);
            }
            // Melee: only when both sides are melee weapons whose statistics the player can see.
            if (a.Melee && b.Melee && a.MeleeShown && b.MeleeShown)
            {
                r.PrimaryCompared++;
                if (!double.IsNaN(a.Avg) && !double.IsNaN(b.Avg)) Add(r, a.Avg - b.Avg, "Dmg", "average damage", 1, false, "", "", true);
                if (!a.PVAdaptive && !b.PVAdaptive) Add(r, a.PV - b.PV, "PV", "penetration (PV)", 2);
                Add(r, a.Hit - b.Hit, "Hit", "weapon to-hit", 3);
            }
            else if (vsNothing && a.Melee && a.MeleeShown) r.PrimaryCompared++;
            // Missile: accuracy band (lower band index = more accurate), projectiles and ammunition per shot.
            if (a.Missile && b.Missile)
            {
                r.PrimaryCompared++;
                Add(r, b.Band - a.Band, "Acc", "accuracy band", 1);
                if (a.ShotsShown && b.ShotsShown) Add(r, a.Shots - b.Shots, "Shots", "projectiles per shot", 2);
                Add(r, a.Ammo - b.Ammo, "Ammo", "ammunition per shot", 4, true);
            }
            if (!vsNothing || a.Weight != 0) Add(r, a.Weight - b.Weight, "Wt", "weight", 60, true, "#", " lbs.");
            r.Entries.Sort((x, y) => x.Priority.CompareTo(y.Priority));
        }

        static void Notes(QebCompareResult r, XRL.World.GameObject player, Body body, XRL.World.GameObject item, XRL.World.GameObject other, Profile a, Profile b)
        {
            BodyPart part = r.Part;
            string type = part.Type;
            // Melee detail.
            if (a.Melee && a.MeleeShown)
            {
                var sb = new StringBuilder(96);
                sb.Append("{{K|Damage}} ").Append(a.Dice).Append(" {{K|(avg ").Append(Num(a.Avg)).Append(")}}");
                if (b.Melee && b.MeleeShown) sb.Append(" {{K|vs}} ").Append(b.Dice).Append(" {{K|(avg ").Append(Num(b.Avg)).Append(")}}");
                if (!a.PVAdaptive)
                {
                    sb.Append("{{K|; PV}} ").Append(a.PV);
                    if (b.Melee && b.MeleeShown && !b.PVAdaptive) sb.Append(" {{K|vs}} ").Append(b.PV);
                    sb.Append(" {{K|(with your ").Append(a.Stat).Append(" bonus up to the weapon's cap)}}");
                }
                else sb.Append("{{K|; adaptive penetration, not compared}}");
                r.Notes.Add(sb.ToString());
                if (b.Melee && b.MeleeShown && (a.Skill != b.Skill || a.Cap != b.Cap))
                    r.Notes.Add("{{K|Class}} " + SkillName(a.Skill) + " {{K|vs}} " + SkillName(b.Skill) + "{{K|; bonus cap}} " + Cap(a.Cap) + " {{K|vs}} " + Cap(b.Cap));
            }
            else if (a.Melee && !a.MeleeShown) r.Notes.Add("{{K|Its weapon statistics are not shown, so they are not compared.}}");
            if (a.Melee && a.MeleeShown && b.Melee && !b.MeleeShown && other != null) r.Notes.Add("{{K|Your}} " + Name(other) + "{{K|'s weapon statistics are not shown, so damage is not compared.}}");
            // Missile detail.
            if (a.Missile)
            {
                string s = "{{K|Accuracy}} " + Bands[a.Band];
                if (b.Missile) s += " {{K|vs}} " + Bands[b.Band];
                s += "{{K|; projectile damage comes from the ammunition and is not compared.}}";
                r.Notes.Add(s);
            }
            if (a.Shield || b.Shield) r.Notes.Add("{{K|Shield AV only counts when you block an attack.}}");
            if (a.Armor && !a.ArmorShown) r.Notes.Add("{{K|Its AV and DV are not shown, so they are not compared.}}");
            // Armour averaging over several parts of one type: the change to YOUR AV/DV (Armor.RecalculateArmor rule).
            if (a.Armor && a.ArmorShown && b.ArmorShown && a.ArmorPart != null && (a.ArmorPart.WornOn == type || a.ArmorPart.WornOn == "*"))
            {
                bool noAveraging = false;
#if VERSION_1_0
                try { noAveraging = part.VariantTypeModel().NoArmorAveraging == true; } catch (Exception) { }
#else
                // v0.6.1.5 (game 2.0.213): BodyPartType.NoArmorAveraging was replaced by the part's AveragingGroup
                // (XRL.World.Anatomy.AveragingGroups; None = no averaging), the key Armor.RecalculateArmor now uses.
                noAveraging = part.AveragingGroup == AveragingGroups.None;
#endif
                if (!noAveraging)
                {
                    XRL.World.GameObject first = null; int count = 0, av = 0, dv = 0;
#if VERSION_1_0
                    body.GetTypeArmorInfo(type, ref first, ref count, ref av, ref dv);
#else
                    body.GetTypeArmorInfo(part.AveragingGroup, ref first, ref count, ref av, ref dv);
#endif
                    if (count > 1)
                    {
                        Armor oldArmor = other != null ? other.GetPart<Armor>() : null;
                        bool oldCounted = oldArmor != null && (oldArmor.WornOn == type || oldArmor.WornOn == "*") && part.FirstSlotForEquipped;
                        int nav = av - (oldCounted ? oldArmor.AV : 0) + a.ArmorPart.AV, ndv = dv - (oldCounted ? oldArmor.DV : 0) + a.ArmorPart.DV;
                        int dAV = (int)Math.Round((double)nav / count) - (int)Math.Round((double)av / count);
                        int dDV = (int)Math.Round((double)ndv / count) - (int)Math.Round((double)dv / count);
                        r.Notes.Add("{{K|On you: armour on your}} " + count + " " + type + " {{K|slots is averaged, so your}} " + Colour("AV", dAV, false) + "{{K|,}} " + Colour("DV", dDV, false) + "{{K|.}}");
                    }
                }
            }
            // Two-handed and multi-slot items.
            int need = 1, otherNeed = 1;
            try { need = item.GetSlotsRequiredFor(player, type, true); if (other != null && r.Kind == QebCompareKind.Compared) otherNeed = other.GetSlotsRequiredFor(player, type, true); } catch (Exception) { }
            if (need > 1) r.Notes.Add("{{K|It needs}} " + need + " " + type + " {{K|slots.}}");
            if (otherNeed > 1) r.Notes.Add("{{K|Your}} " + Name(other) + " {{K|uses}} " + otherNeed + " " + type + " {{K|slots.}}");
            // Other parts of the same type (several hands, heads, feet...).
            List<BodyPart> same = body.GetPart(type);
            if (same != null && same.Count > 1)
            {
                var sb = new StringBuilder(96);
                int shown = 0;
                for (int i = 0; i < same.Count; i++)
                {
                    BodyPart o = same[i];
                    if (ReferenceEquals(o, part)) continue;
                    if (shown == AlternativesMax) { sb.Append("{{K|, +").Append(same.Count - 1 - shown).Append(" more}}"); break; }
                    if (shown > 0) sb.Append("{{K|,}} ");
                    sb.Append(Slot(o)).Append(" {{K|(}}");
                    if (o.Equipped != null) sb.Append(Name(o.Equipped)); else if (o.DefaultBehavior != null) sb.Append("{{K|natural}} ").Append(Name(o.DefaultBehavior)); else sb.Append("{{K|empty}}");
                    sb.Append("{{K|)}}");
                    shown++;
                }
                if (shown > 0) r.Notes.Add("{{K|Also fits (compared above with the slot the game picks):}} " + sb);
            }
            if (a.Conditional || b.Conditional) r.Notes.Add("{{K|Effects that need charge or activation are not compared.}}");
        }

        // ---------------------------------------------------------------- text

        static string Num(double d)
        {
            if (double.IsNaN(d)) return "?";
            return Math.Abs(d - Math.Round(d)) > 0.001 ? d.ToString("0.0", CultureInfo.InvariantCulture) : ((int)Math.Round(d)).ToString(CultureInfo.InvariantCulture);
        }

        static string Signed(double d, bool fraction)
        {
            string s = fraction ? Num(d) : ((int)Math.Round(d)).ToString(CultureInfo.InvariantCulture);
            return d > 0 ? "+" + s : s;
        }

        static string Colour(string label, int delta, bool lowerBetter)
        {
            string c = delta == 0 ? "y" : (lowerBetter ? delta < 0 : delta > 0) ? "G" : "R";
            return "{{" + c + "|" + label + " " + (delta > 0 ? "+" : "") + delta + "}}";
        }

        static string EntryText(QebCompareEntry e, bool full)
        {
            string body = full ? e.Long + " " + Signed(e.Delta, e.Fraction) + e.LongUnit : e.Short + " " + Signed(e.Delta, e.Fraction) + e.Unit;
            return "{{" + (e.Better ? "G" : "R") + "|" + body + "}}";
        }

        static string Cap(int cap) { return cap >= MeleeWeapon.BONUS_CAP_UNLIMITED ? "no limit" : cap.ToString(CultureInfo.InvariantCulture); }

        static string SkillName(string skill)
        {
            switch (skill)
            {
                case "LongBlades": return "long blade";
                case "ShortBlades": return "short blade";
                case "Cudgel": return "cudgel";
                case "Axe": return "axe";
                case null: case "": return "none";
                default: return skill;
            }
        }

        static string Name(XRL.World.GameObject o)
        {
            if (o == null) return "?";
            try { return o.ShortDisplayName; } catch (Exception) { return o.Blueprint; }
        }

        static string Slot(BodyPart p)
        {
            if (p == null) return "?";
            try { return p.GetCardinalDescription(); } catch (Exception) { return p.Type; }
        }

        // Short list tag, e.g. "{{K|[}}{{G|AV +2}} {{R|DV -1}}{{K|]}}"; null when nothing should be shown.
        public static string RowTag(QebCompareResult r)
        {
            if (r == null) return null;
            switch (r.Kind)
            {
                case QebCompareKind.None: return null;
                case QebCompareKind.FreeSlot: return "{{K|[}}{{c|free slot}}{{K|]}}";
                case QebCompareKind.NaturalGear: return "{{K|[natural gear in slot]}}";
            }
            if (r.Entries.Count == 0)
            {
                if (r.Missile || r.PrimaryCompared == 0) return null;   // ammunition decides missile damage: no "same"
                return "{{K|[same]}}";
            }
            var sb = new StringBuilder(64);
            sb.Append("{{K|[}}");
            int max = RowMax;
            // vs a natural weapon: the numbers first (narrow pick lists cut the end of a row), the label last.
            if (r.Kind == QebCompareKind.VsNatural) max = 2;
            int n = Math.Min(max, r.Entries.Count);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(EntryText(r.Entries[i], false));
            }
            if (r.Entries.Count > n) sb.Append(" {{K|+").Append(r.Entries.Count - n).Append(" more}}");
            if (r.Kind == QebCompareKind.VsNatural) sb.Append(" {{K|vs natural}}");
            sb.Append("{{K|]}}");
            return sb.ToString();
        }

        // Fuller block for the Look / description text. Null when the item is not gear or must not be compared.
        public static string Block(QebCompareResult r)
        {
            if (r == null || !r.Gear) return null;
            var sb = new StringBuilder(256);
            switch (r.Kind)
            {
                case QebCompareKind.None:
                    if (r.Reason.StartsWith("your current body", StringComparison.Ordinal) || r.Reason.StartsWith("it ", StringComparison.Ordinal) || r.Reason.StartsWith("you do not", StringComparison.Ordinal))
                        return "{{K|Equipment comparison: no comparison;}} {{y|" + r.Reason + "}}{{K|.}}";
                    return null;
                case QebCompareKind.NaturalGear:
                    return "{{K|Compared with your}} " + Slot(r.Part) + "{{K|: it holds}} " + Name(r.Other) + "{{K|, natural gear that can't be removed, so this item would not replace it.}}";
                case QebCompareKind.FreeSlot:
                    sb.Append("{{K|Compared with your}} ").Append(Slot(r.Part)).Append("{{K|: nothing there now.}}");
                    if (r.Entries.Count > 0) { sb.Append(" {{K|It would add:}} "); AppendEntries(sb, r); }
                    break;
                default:
                    sb.Append(r.Kind == QebCompareKind.VsNatural ? "{{K|Compared with your natural}} " : "{{K|Compared with your}} ")
                      .Append(Name(r.Other)).Append(" {{K|(}}").Append(Slot(r.Part)).Append("{{K|):}} ");
                    if (r.Entries.Count == 0) sb.Append(r.Missile ? "{{K|no difference in accuracy, shots or weight.}}" : "{{K|no difference in the compared statistics.}}");
                    else AppendEntries(sb, r);
                    break;
            }
            for (int i = 0; i < r.Notes.Count; i++) sb.Append('\n').Append(r.Notes[i]);
            return sb.ToString();
        }

        static void AppendEntries(StringBuilder sb, QebCompareResult r)
        {
            for (int i = 0; i < r.Entries.Count; i++)
            {
                if (i > 0) sb.Append("{{K|,}} ");
                sb.Append(EntryText(r.Entries[i], true));
            }
            // no second full stop after a unit that already ends with one ("weight -15 lbs.")
            QebCompareEntry last = r.Entries.Count > 0 ? r.Entries[r.Entries.Count - 1] : null;
            if (last == null || last.LongUnit == null || !last.LongUnit.EndsWith(".")) sb.Append("{{K|.}}");
        }

        // ---------------------------------------------------------------- Look / description

        static void OnDescribe(OwnerGetShortDescriptionEvent E)
        {
            if (faulted || E == null) return;
            try
            {
                if (!Active) return;
                XRL.World.GameObject o = E.Object, player = The.Player;
                if (o == null || player == null || ReferenceEquals(o, player) || o.Brain != null) return;
                if (o.HasProperty("HideCon") || o.Equipped != null || !o.Understood()) return;
                string text = Block(Compute(player, o, null));
                if (string.IsNullOrEmpty(text)) return;
                if (E.Postfix.Length > 0 && E.Postfix[E.Postfix.Length - 1] != '\n') E.Postfix.Append('\n');
                E.Postfix.Append('\n').Append(text);
                BlocksAppended++;
                LastBlock = text;
            }
            catch (Exception x) { Fault("description", x); }
        }

        // TEST ONLY diagnostics (called by the test controller by reflection, on the game thread).
        public static string DiagCompare(XRL.World.GameObject item)
        {
            XRL.World.GameObject player = The.Player;
            QebCompareResult r = Compute(player, item, null);
            var sb = new StringBuilder(256);
            sb.Append("kind=").Append(r.Kind).Append(" reason=").Append(r.Reason)
              .Append(" part=").Append(r.Part == null ? "-" : r.Part.Type + "/" + r.Part.Name + (r.Part.Primary ? "*" : ""))
              .Append(" other=").Append(r.Other == null ? "-" : r.Other.Blueprint + "#" + r.Other.ID)
              .Append(" entries=");
            for (int i = 0; i < r.Entries.Count; i++) sb.Append(i > 0 ? "," : "").Append(r.Entries[i].Short).Append(':').Append(Signed(r.Entries[i].Delta, r.Entries[i].Fraction));
            sb.Append(" || tag=").Append(RowTag(r) ?? "<none>").Append(" || block=").Append((Block(r) ?? "<none>").Replace("\n", " ¶ "));
            return sb.ToString();
        }
    }
}
