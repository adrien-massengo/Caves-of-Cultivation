using System;
using System.Collections.Generic;
using System.Text;
using QudEvolutionBenchmark;
using XRL.Core;
using XRL.Rules;
using XRL.World.Anatomy;

namespace XRL.World.Parts
{
    // v0.6.1.5: game 2.0.213 added XRL.Catalog, which name lookup from this namespace finds before the imported
    // QudEvolutionBenchmark.Catalog; the alias keeps the mod's catalogue (valid on 2.0.211 too).
    using Catalog = QudEvolutionBenchmark.Catalog;
    // v0.5.0 Objective A (ARCHITECTURE 2.7, DL-09, R2 3). Innate-weapon progression lives on the ACTOR
    // (new part, own schema, no GameObject fields). The anatomy's default natural weapons are disposable
    // projections: Apply() edits them in place (dice, penetration, to-hit, Slot, optional ElementalDamage
    // rider) and is re-run on DecorateDefaultEquipmentEvent (every native regenerate), after evolution
    // commit and on load. No weapon object is ever created, equipped or placed in inventory, so object
    // identity is preserved for QebBodyAdapter's evolution-transaction validation.
    [Serializable]
    public class QebInnateWeapon : IPart
    {
        // Persistent state of a NEW class (field order is the save layout from v0.5.0 on; append only).
        public int Schema = 1;
        public int Tier;
        public int Refinement;
        public int RefinementEarned;
        // Transient gain limiter (ARCH 2.7: diminishing per turn, capped per zone); safe to lose on load.
        [NonSerialized] long gainTurn = -1;
        [NonSerialized] int gainedThisTurn; // qualifying hits seen this turn
        [NonSerialized] bool applying;
        [NonSerialized] List<BodyPart> scratch; // reused by Apply: no per-call list allocation
        public const int MaxTier = 10, GainPerTurn = 2, ZoneGainCap = 40, SecondHitChance = 50, RiderTier = 2;
        // review-kernel-fix F9: the zone-visit cap is persistent on the actor (GameObject int properties, no part
        // layout change), so a reload no longer refills it; a zone change refills it only after ZoneRefillTurns
        // turns since the visit's counter started, so hopping back and forth across a border refills it at most
        // once per window.
        public const int ZoneRefillTurns = 100;
        public const string GainZoneProperty = "QebInnateGainZone", GainCountProperty = "QebInnateGainCount", GainSinceProperty = "QebInnateGainSince";
        // Stable FNV-1a hash of the zone ID (string.GetHashCode is not guaranteed stable across runs). No allocation.
        static int ZoneHash(string s)
        {
            if (s == null) return 0; uint h = 2166136261u;
            for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619u; }
            return h == 0 ? 1 : (int)h;
        }
        public const string RiderProperty = "QebInnateRider", FeatureProperty = "ShowAsPhysicalFeature";
        // Die ladder; index = tier (+1 for handless lineages, so index 11 exists only for them).
        static readonly string[] Dice = { null, "1d4", "1d6", "1d8", "2d4", "2d5", "2d6", "2d8", "3d6", "3d7", "3d8", "3d10" };
        static readonly int[] Pen = { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5 };
        static readonly int[] Hit = { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5 };
        static readonly string[] RiderDice = { null, null, "1d3", "1d3", "1d4", "1d4", "1d6+1", "1d6+1", "1d8+3", "1d8+3", "1d8+6" };
        static readonly int[] RiderChance = { 0, 0, 25, 25, 35, 35, 50, 50, 65, 65, 100 };
        public static readonly string[] Realms = { "Mortal", "Tempered", "Spirit-Forged", "Earth-Grade", "Mystic", "Heaven-Grade", "Saint", "Sovereign", "Immortal", "Dao-Touched", "Transcendent" };
        public static int TemperCost(int tier) { return 10 + 10 * Math.Max(0, tier); }
        public static int RefinementCeiling { get { return 2 * TemperCost(MaxTier); } }
        public static int StageOf(GameObject o) { return o == null ? 0 : Math.Max(0, Math.Min(5, o.GetIntProperty("QebRank"))); }
        public static int TierCap(GameObject o) { return Math.Min(MaxTier, 2 * StageOf(o)); }

        // ---------------- events ----------------
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == PooledEvent<DecorateDefaultEquipmentEvent>.ID || ID == AfterGameLoadedEvent.ID || base.WantEvent(ID, cascade);
        }
        public override bool HandleEvent(DecorateDefaultEquipmentEvent E) { if (E.Object == ParentObject) Apply(); return base.HandleEvent(E); }
        public override bool HandleEvent(AfterGameLoadedEvent E) { Apply(); return base.HandleEvent(E); }
        public override void Register(GameObject Object, IEventRegistrar Registrar) { Registrar.Register("AttackerAfterDamage"); base.Register(Object, Registrar); }
        public override bool FireEvent(Event E) { if (E.ID == "AttackerAfterDamage") { Gain(E); if (QebFxBus.Active) QebFxEmit.InnateHit(ParentObject, this, E); } return base.FireEvent(E); }   // v0.5.2: H16 after the unchanged gain

        // A landed (damaging, penetrating) strike with one of the actor's own default natural weapons
        // against a creature that is not in the player's party. Original player body only. Diminishing
        // per turn (first qualifying hit +1, second +1 at SecondHitChance%, later hits nothing) and at
        // most ZoneGainCap points per zone visit, so a sleeping/immobile target cannot be farmed forever.
        void Gain(Event E)
        {
            var o = ParentObject; if (o == null || !o.IsPlayer() || !o.IsOriginalPlayerBody()) return;
            var weapon = E.GetGameObjectParameter("Weapon"); var target = E.GetGameObjectParameter("Defender");
            if (weapon == null || target == null || target == o || E.GetIntParameter("Penetrations") <= 0 || !target.IsCreature || target.IsPlayerLed() || !weapon.IsNatural() || !o.IsADefaultBehavior(weapon)) return;
            var zone = o.CurrentZone; int zh = ZoneHash(zone == null ? null : zone.ZoneID);
            int now = (int)Math.Max(0, Math.Min(int.MaxValue, XRLCore.CurrentTurn));
            int zoneGained = o.GetIntProperty(GainCountProperty), since = o.GetIntProperty(GainSinceProperty);
            if (zh != o.GetIntProperty(GainZoneProperty))
            {
                o.SetIntProperty(GainZoneProperty, zh);
                if (now - since >= ZoneRefillTurns || now < since) { zoneGained = 0; o.SetIntProperty(GainCountProperty, 0); o.SetIntProperty(GainSinceProperty, now); }
            }
            if (zoneGained >= ZoneGainCap) return;
            long turn = XRLCore.CurrentTurn; if (turn != gainTurn) { gainTurn = turn; gainedThisTurn = 0; }
            if (gainedThisTurn >= GainPerTurn) return;
            if (gainedThisTurn++ > 0 && !Stat.Chance(SecondHitChance)) return;
            o.SetIntProperty(GainCountProperty, zoneGained + 1);
            if (Refinement < RefinementCeiling) Refinement++;
            if (RefinementEarned < int.MaxValue) RefinementEarned++;
        }

        // ---------------- projection onto the natural weapons ----------------
        // Idempotent. Edits only weapons whose blueprint is the body part's own default (DefaultFist,
        // QEB_Bite, QEB_Pseudopod, QEB_ElementalContact, QEB_TaotieMaw ...): mutation-generated weapons
        // and real equipment are never touched. Tier 0 without a prior decoration only fixes Slot, so
        // older saves keep identical combat numbers until the player tempers.
        public void Apply()
        {
            var o = ParentObject; if (o == null || applying) return;
            var body = o.Body; if (body == null) return;
            applying = true;
            try
            {
                Tier = Math.Max(0, Math.Min(MaxTier, Tier));
                var parts = scratch ?? (scratch = new List<BodyPart>(16));
                parts.Clear(); body.GetParts(parts, true);
                bool hands = false;
                for (int i = 0; i < parts.Count; i++) if (parts[i].Type == "Hand") { hands = true; break; }
                string element = Element(o); int earthPen = Lineage(o) == "earth" ? 1 : 0;
                parts.Clear(); body.GetParts(parts);
                for (int i = 0; i < parts.Count; i++)
                {
                    var part = parts[i]; var d = part.DefaultBehavior;
                    if (d == null || part.DefaultBehaviorBlueprint == null || d.Blueprint != part.DefaultBehaviorBlueprint || !d.IsNatural()) continue;
                    var mw = d.GetPart<MeleeWeapon>(); if (mw == null) continue;
                    Decorate(d, mw, part, !hands, element, earthPen);
                }
            }
            catch (Exception ex) { MetricsManager.LogInfo("QEB innate weapon apply skipped: " + ex.Message); }
            finally { applying = false; if (scratch != null) scratch.Clear(); }
        }
        void Decorate(GameObject d, MeleeWeapon mw, BodyPart part, bool handless, string element, int earthPen)
        {
            // R2 F1: vanilla always sets Slot to the carrying part (Stinger, Horns, Bite).
            if (!string.IsNullOrEmpty(part.Type) && mw.Slot != part.Type && mw.Slot != part.VariantType) mw.Slot = part.Type;
            int t = Tier; var current = d.GetPart<QebInnateWeaponMark>();
            if (t <= 0 && current == null) return; // undecorated tier 0: Slot fix only (v0.4.0 numbers)
            // Already projected at this exact state (DecorateDefaultEquipmentEvent fires once per assigned
            // part during a native regenerate, plus once at the end): skip the blueprint re-read.
            if (current != null && t > 0 && current.Tier == t && current.Handless == handless && current.Element == element
                && (element == null || t < RiderTier || d.GetIntProperty(RiderProperty) == 1 || d.HasPart<ElementalDamage>())) return;
            var bp = GameObjectFactory.Factory.GetBlueprint(d.Blueprint); if (bp == null) return;
            string baseDie = bp.GetPartParameter("MeleeWeapon", "BaseDamage", "1");
            int basePen = bp.GetPartParameter("MeleeWeapon", "PenBonus", 0), baseHit = bp.GetPartParameter("MeleeWeapon", "HitBonus", 0);
            if (t <= 0)
            {
                mw.BaseDamage = baseDie; mw.PenBonus = basePen; mw.HitBonus = baseHit;
                RemoveRider(d); d.RemovePart<QebInnateWeaponMark>(); d.RemoveStringProperty(FeatureProperty);
                return;
            }
            string die = Dice[Math.Min(Dice.Length - 1, t + (handless ? 1 : 0))];
            if (AverageX2(die) < AverageX2(baseDie)) die = baseDie; // a tier never weakens a stronger blueprint die
            mw.BaseDamage = die;
            mw.PenBonus = basePen + Pen[t] + (handless ? t / 2 : 0) + (t >= RiderTier ? earthPen : 0);
            mw.HitBonus = baseHit + Hit[t];
            if (element != null && t >= RiderTier)
            {
                var ed = d.GetPart<ElementalDamage>(); bool ours = d.GetIntProperty(RiderProperty) == 1;
                if (ed == null) { ed = d.AddPart(new ElementalDamage()); d.SetIntProperty(RiderProperty, 1); ours = true; }
                if (ours) { ed.Damage = RiderDice[t]; ed.Attributes = element; ed.Chance = RiderChance[t]; }
            }
            else RemoveRider(d);
            // Description.cs:199 lists a default behaviour in Look when it carries ShowAsPhysicalFeature.
            d.SetStringProperty(FeatureProperty, "1");
            var mark = d.RequirePart<QebInnateWeaponMark>(); mark.Tier = t; mark.Handless = handless; mark.Element = element;
        }
        static void RemoveRider(GameObject d)
        {
            if (d.GetIntProperty(RiderProperty) != 1) return;
            var ed = d.GetPart<ElementalDamage>(); if (ed != null) d.RemovePart(ed);
            d.RemoveIntProperty(RiderProperty);
        }
        // "XdY+Z" / "XdY-Z" / "N" -> twice the mean (integer); unknown formats compare as 0.
        static int AverageX2(string dice)
        {
            if (string.IsNullOrEmpty(dice)) return 0;
            int n = 0, sides = 0, bonus = 0, sign = 1, i = 0, len = dice.Length; bool hasD = false;
            while (i < len && char.IsDigit(dice[i])) n = n * 10 + (dice[i++] - '0');
            if (i < len && (dice[i] == 'd' || dice[i] == 'D')) { hasD = true; i++; while (i < len && char.IsDigit(dice[i])) sides = sides * 10 + (dice[i++] - '0'); }
            if (i < len && (dice[i] == '+' || dice[i] == '-')) { sign = dice[i] == '-' ? -1 : 1; i++; while (i < len && char.IsDigit(dice[i])) bonus = bonus * 10 + (dice[i++] - '0'); }
            if (i != len) return 0;
            return (hasD ? n * (sides + 1) : 2 * n) + 2 * sign * bonus;
        }
        // Lineage key from the saved starter id "qeb.f.<key>.root"; "" for ordinary genotypes.
        // Cached per starter id: Apply runs on every DecorateDefaultEquipmentEvent, so never Substring per call.
        static readonly Dictionary<string, string> lineages = new Dictionary<string, string>();
        public static string Lineage(GameObject o)
        {
            var evo = o == null ? null : o.GetPart<QebEvolutionPart>(); string s = evo == null ? null : evo.Starter;
            if (string.IsNullOrEmpty(s)) return "";
            string key; if (lineages.TryGetValue(s, out key)) return key;
            if (!s.StartsWith("qeb.f.", StringComparison.Ordinal)) key = "";
            else { int end = s.IndexOf('.', 6); key = end < 0 ? s.Substring(6) : s.Substring(6, end - 6); }
            lineages[s] = key; return key;
        }
        // Only damage attributes verified against native ElementalDamage/Damage handling (R2 1.2, 3.3).
        static bool Verified(string a) { return a == "Heat" || a == "Cold" || a == "Electric" || a == "Acid" || a == "Umbral"; }
        // Catalog override (optional form attribute InnateElement, for new lineages) then lineage default.
        public static string Element(GameObject o)
        {
            var evo = o == null ? null : o.GetPart<QebEvolutionPart>(); if (evo == null) return null;
            try { if (Catalog.HasForm(evo.FormId)) { string a = Catalog.S(Catalog.Form(evo.FormId), "InnateElement"); if (a != "") return Verified(a) ? a : null; } } catch { }
            switch (Lineage(o))
            {
                case "fire": case "devil": return "Heat";
                case "ice": return "Cold";
                case "wind": return "Electric";
                default: return null; // water, earth (penetration instead), gravity, angel, taotie ...: no verified rider
            }
        }

        // ---------------- public API (Evolution menu / status page) ----------------
        public static QebInnateWeapon For(GameObject actor) { return actor == null ? null : actor.GetPart<QebInnateWeapon>(); }
        // Lazily attach to the original QEB player body (called from QebEvolutionPart.Ready).
        public static QebInnateWeapon Ensure(GameObject actor)
        {
            if (actor == null || !actor.IsPlayer()) return null;
            var w = actor.GetPart<QebInnateWeapon>(); if (w != null) return w;
            if (!actor.IsOriginalPlayerBody() || actor.GetPart<QebEvolutionPart>() == null) return null;
            w = actor.AddPart(new QebInnateWeapon()); w.Apply();
            return w;
        }
        public static void Refresh(GameObject actor) { var w = For(actor); if (w != null) w.Apply(); }
        static string Stats(int tier, bool handless, string baseDie, int earthPen)
        {
            if (tier <= 0) return baseDie + " (blueprint)";
            string die = Dice[Math.Min(Dice.Length - 1, tier + (handless ? 1 : 0))]; if (AverageX2(die) < AverageX2(baseDie)) die = baseDie;
            return die + ", +" + (Pen[tier] + (handless ? tier / 2 : 0) + (tier >= RiderTier ? earthPen : 0)) + " pen, +" + Hit[tier] + " to-hit";
        }
        public static string Summary(GameObject actor)
        {
            var w = For(actor); if (w == null) return "Innate weapon: no tempering progression on this body.";
            int t = Math.Max(0, Math.Min(MaxTier, w.Tier)), cap = TierCap(actor), stage = StageOf(actor);
            var body = actor.Body; bool hands = false; string baseDie = null; var sb = new StringBuilder();
            if (body != null) foreach (var part in body.GetParts(true)) if (part.Type == "Hand") { hands = true; break; }
            sb.Append("Innate weapon: ").Append(Realms[t]).Append(" (tier ").Append(t).Append("/").Append(MaxTier).Append("; cap ").Append(cap).Append(" at stage ").Append(stage).Append(" = 2 x stage)");
            sb.Append("\nRefinement: ").Append(w.Refinement).Append(" (lifetime ").Append(w.RefinementEarned).Append("). Landed natural-weapon strikes on non-party creatures refine it: 1 per turn, a second hit has a ").Append(SecondHitChance).Append("% chance of 1 more; at most ").Append(ZoneGainCap).Append(" per zone visit (a new zone refills this only after ").Append(ZoneRefillTurns).Append(" turns).");
            if (!hands) sb.Append("\nHandless lineage: +1 die step and +1 penetration per 2 tiers.");
            string element = Element(actor); int earthPen = Lineage(actor) == "earth" ? 1 : 0;
            if (element != null) sb.Append("\nElement rider from tier ").Append(RiderTier).Append(": ").Append(element);
            else if (earthPen > 0) sb.Append("\nEarth lineage: +1 penetration from tier ").Append(RiderTier).Append(".");
            if (body != null)
                foreach (var part in body.GetParts())
                {
                    var d = part.DefaultBehavior; var mw = d == null ? null : d.GetPart<MeleeWeapon>();
                    if (mw == null || part.DefaultBehaviorBlueprint == null || d.Blueprint != part.DefaultBehaviorBlueprint || !d.IsNatural()) continue;
                    var bp = GameObjectFactory.Factory.GetBlueprint(d.Blueprint); baseDie = bp == null ? mw.BaseDamage : bp.GetPartParameter("MeleeWeapon", "BaseDamage", "1");
                    sb.Append("\n").Append(part.Name).Append(": ").Append(mw.BaseDamage).Append(" damage, pen bonus ").Append(mw.PenBonus).Append(", to-hit ").Append(mw.HitBonus).Append(" (").Append(mw.Skill).Append(")");
                }
            if (t < MaxTier) sb.Append("\nNext: ").Append(Realms[t + 1]).Append(" - ").Append(Stats(t + 1, !hands, baseDie ?? "1d2", earthPen)).Append("; costs ").Append(TemperCost(t)).Append(" refinement and one action.");
            return sb.ToString();
        }
        // ---------------- v0.5.1 training interface (read-only; no gameplay change) ----------------
        // The same eligibility test Apply() and Summary() use: the body part's own default natural weapon.
        public static bool IsInnate(BodyPart part)
        {
            var d = part == null ? null : part.DefaultBehavior;
            return d != null && part.DefaultBehaviorBlueprint != null && d.Blueprint == part.DefaultBehaviorBlueprint && d.IsNatural() && d.GetPart<MeleeWeapon>() != null;
        }
        public static bool Handless(GameObject actor)
        {
            var body = actor == null ? null : actor.Body; if (body == null) return false;
            foreach (var part in body.GetParts(true)) if (part.Type == "Hand") return false;
            return true;
        }
        // What Decorate() would project onto this weapon at an arbitrary tier (same tables, same rules). Writes nothing.
        public static bool Project(GameObject actor, GameObject weapon, int tier, out string die, out int pen, out int hit, out string rider)
        {
            die = null; pen = hit = 0; rider = null;
            if (actor == null || weapon == null) return false;
            var bp = GameObjectFactory.Factory.GetBlueprint(weapon.Blueprint); if (bp == null) return false;
            string baseDie = bp.GetPartParameter("MeleeWeapon", "BaseDamage", "1");
            int basePen = bp.GetPartParameter("MeleeWeapon", "PenBonus", 0), baseHit = bp.GetPartParameter("MeleeWeapon", "HitBonus", 0);
            int t = Math.Max(0, Math.Min(MaxTier, tier));
            if (t <= 0) { die = baseDie; pen = basePen; hit = baseHit; return true; }
            bool handless = Handless(actor); string element = Element(actor); int earthPen = Lineage(actor) == "earth" ? 1 : 0;
            die = Dice[Math.Min(Dice.Length - 1, t + (handless ? 1 : 0))]; if (AverageX2(die) < AverageX2(baseDie)) die = baseDie;
            pen = basePen + Pen[t] + (handless ? t / 2 : 0) + (t >= RiderTier ? earthPen : 0);
            hit = baseHit + Hit[t];
            if (element != null && t >= RiderTier) rider = RiderDice[t] + " " + element + " (" + RiderChance[t] + "%)";
            return true;
        }
        public static bool CanTemper(GameObject actor, out string why)
        {
            var w = For(actor);
            if (w == null) { why = "Innate weapon progression is not active for this body."; return false; }
            if (!actor.IsPlayer() || !actor.IsOriginalPlayerBody() || actor.IsInGraveyard()) { why = "Original living player body required."; return false; }
            var evo = actor.GetPart<QebEvolutionPart>(); if (evo != null && !evo.TransactionIdle) { why = "Evolution state not ready."; return false; }
            if (actor.Body == null) { why = "No body."; return false; }
            int cap = TierCap(actor);
            if (w.Tier >= MaxTier) { why = "Already " + Realms[MaxTier] + "."; return false; }
            if (w.Tier >= cap) { why = "Tier cap " + cap + " reached at stage " + StageOf(actor) + "; evolve to raise it (cap = 2 x stage)."; return false; }
            int cost = TemperCost(w.Tier);
            if (w.Refinement < cost) { why = "Need " + cost + " refinement (have " + w.Refinement + ")."; return false; }
            why = "Ready"; return true;
        }
        public static bool Temper(GameObject actor)
        {
            string why; if (!CanTemper(actor, out why)) return false;
            var w = For(actor); int cost = TemperCost(w.Tier), before = w.Tier;
            w.Refinement -= cost; w.Tier = before + 1; w.Apply();
            actor.UseEnergy(1000);
            if (actor.IsPlayer()) AddPlayerMessage("Your natural weapons are tempered to " + Realms[w.Tier] + " (tier " + w.Tier + ").", 'G');
            if (QebFxBus.Active) QebFxEmit.InnateTempered(actor, before, w.Tier);   // H16 (v0.5.2)
            return true;
        }
    }

    // Display-only projection on a decorated natural weapon (overwritten by every Apply).
    [Serializable]
    public class QebInnateWeaponMark : IPart
    {
        public int Tier;
        public bool Handless;
        public string Element;
        static readonly string[] Adjectives = Build(false), Tags = Build(true);
        static string[] Build(bool tag)
        {
            var r = new string[QebInnateWeapon.MaxTier + 1];
            for (int i = 0; i < r.Length; i++) r[i] = tag ? "{{c|[tier " + i + "]}}" : QebInnateWeapon.Realms[i].ToLowerInvariant();
            return r;
        }
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == PooledEvent<GetDisplayNameEvent>.ID || ID == GetShortDescriptionEvent.ID || base.WantEvent(ID, cascade);
        }
        public override bool HandleEvent(GetDisplayNameEvent E)
        {
            if (Tier > 0 && Tier < Tags.Length) { E.AddAdjective(Adjectives[Tier]); E.AddTag(Tags[Tier]); }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            if (Tier > 0 && Tier < Tags.Length)
                E.Postfix.AppendRules("Innate weapon tempered to " + QebInnateWeapon.Realms[Tier] + " (tier " + Tier + "/" + QebInnateWeapon.MaxTier + ")" + (Handless ? "; handless lineage bonus" : "") + (Element != null && Tier >= QebInnateWeapon.RiderTier ? "; " + Element.ToLowerInvariant() + " rider" : "") + ". Temper it further from the Evolution menu.");
            return base.HandleEvent(E);
        }
    }
}
