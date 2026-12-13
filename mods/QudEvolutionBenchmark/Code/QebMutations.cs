using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Effects;

namespace XRL.World.Parts.Mutation
{
    // All design descriptors come from EvolutionCatalog.xml, never a second graph.
    public static class QebAbilityData
    {
        static readonly Dictionary<string, XmlElement> mutations = new Dictionary<string, XmlElement>();
        static readonly Dictionary<string, XmlElement> abilities = new Dictionary<string, XmlElement>();
        static bool loaded;
        static void Load()
        {
            if (loaded) return;
            foreach (var file in DataManager.GetXMLFilesWithRoot("qebEvolution"))
            {
                var doc = new XmlDocument(); doc.Load(file.Path);
                foreach (XmlElement e in doc.SelectNodes("/qebEvolution/mutations/mutation")) mutations.Add(e.GetAttribute("Id"), e);
                foreach (XmlElement e in doc.SelectNodes("/qebEvolution/abilities/ability")) abilities.Add(e.GetAttribute("Id"), e);
            }
            if (mutations.Count == 0 || abilities.Count == 0) throw new InvalidOperationException("QEB ability catalog incomplete");
            // Ownership is the source of truth: every ability names an existing owner,
            // every single-ability organ points back to its ability, and every
            // cultivation organ lists exactly the techniques it owns.
            foreach (var pair in abilities)
            {
                string owner = pair.Value.GetAttribute("Owner");
                if (owner != "qeb.part.evolution" && !mutations.ContainsKey(owner)) throw new InvalidOperationException("QEB ability without owner: " + pair.Key);
                if (owner != "qeb.part.evolution" && mutations[owner].GetAttribute("Kind") == "cultivation" && !mutations[owner].GetAttribute("Techniques").Split(',').Contains(pair.Key))
                    throw new InvalidOperationException("QEB technique not listed by its organ: " + pair.Key);
            }
            // Every active organ resolves to exactly its declared owner; menu is separate.
            foreach (var pair in mutations)
            {
                string id = pair.Value.GetAttribute("Ability");
                if (id != "none" && id != "" && (!abilities.ContainsKey(id) || abilities[id].GetAttribute("Owner") != pair.Key))
                    throw new InvalidOperationException("QEB organ/ability ownership mismatch: " + pair.Key);
            }
            loaded = true;
        }
        public static XmlElement Mutation(string id) { Load(); return mutations[id]; }
        public static int MutationCount { get { Load(); return mutations.Count; } }
        public static int AbilityCount { get { Load(); return abilities.Count; } }
        public static XmlElement Ability(string id) { Load(); return abilities[id]; }
    }

    [Serializable]
    public abstract class QebMutation : BaseMutation, QudEvolutionBenchmark.IQebNpcOrgan
    {
        [NonSerialized] bool digesting;
        public abstract string DescriptorID { get; }
        XmlElement Descriptor { get { return QebAbilityData.Mutation(DescriptorID); } }
#if !VERSION_1_0
        // v0.6.1.5 (game 2.0.213): BaseMutation.SetDisplayName was removed; display names now come from the
        // MutationEntry or an override of GetDisplayName(DisplayNameRequest). The name set in Mutate is cached
        // (never saved) and recomputed from the organ's own data after a load.
        [NonSerialized] string qebDisplayName;
        protected void SetDisplayName(string name) { qebDisplayName = name; }
        protected string QebDynamicDisplayName() { return Descriptor.GetAttribute("Name"); }
        protected override void GetDisplayName(DisplayNameRequest Request)
        {
            string name = qebDisplayName;
            if (string.IsNullOrEmpty(name)) { try { name = qebDisplayName = QebDynamicDisplayName(); } catch (Exception) { name = null; } }
            if (Request.Base && !string.IsNullOrEmpty(name)) { Request.Builder.Append(name); Request.Base = false; }
            base.GetDisplayName(Request);
        }
#endif
        XmlElement Ability { get { var id = Descriptor.GetAttribute("Ability"); return id == "none" || id == "" ? null : QebAbilityData.Ability(id); } }
        string Command { get { return "qeb.cmd." + Ability.GetAttribute("Id").Substring(6); } }
        bool IsSecondary { get { return DescriptorID.EndsWith(".secondary", StringComparison.Ordinal); } }
        int GuardMagnitude { get { return DescriptorID == "qeb.m.skeleton.secondary" ? BraceAV(Effective, Rank) : 1 + Potency; } }
        // v0.4.0: a branch organ (qeb.m.<lineage>.<branch>) whose owner forked into a
        // Holy/Demonic ascension stays at Stage 1 potency; lineage core/secondary organs
        // keep scaling with the form rank. Derived from the saved form id, never stored.
        int Rank
        {
            get
            {
                int r = ParentObject.GetIntProperty("QebRank");
                if (r == 0 && !ParentObject.IsPlayer() && ParentObject.GetPart<XRL.World.Parts.QebEvolutionPart>() == null) return QudEvolutionBenchmark.QebNpcCombat.Rank(ParentObject, NpcBranch);   // v0.6.3 wild NPC rank provider
                return r > 1 && FrozenBranch ? 1 : r;
            }
        }
        string NpcBranch { get { var parts = DescriptorID.Split('.'); return parts.Length != 4 || parts[3] == "core" || parts[3] == "secondary" ? null : "qeb.p." + parts[2] + "." + parts[3]; } }
        // ---------------- v0.6.3 NPC entry points (QebNpcCombat only; the player never calls these) ----------------
        [NonSerialized] Cell npcAim;
        public bool NpcBusy { get { return false; } }
        public bool NpcUsable(int slot)
        {
            var o = ParentObject; if (o == null || o.IsPlayer() || Ability == null || ActivatedAbilityID == Guid.Empty) return false;
            return IsMyActivatedAbilityUsable(ActivatedAbilityID, o);
        }
        public int NpcReach(int slot) { return 4; }
        public QudEvolutionBenchmark.ApexShape NpcShape(int slot, Cell target, out string refusal) { refusal = null; return null; }
        public bool NpcCast(int slot, Cell aim, int cooldownPct)
        {
            var actor = ParentObject; if (actor == null || actor.IsPlayer() || aim == null) return false;
            var id = ActivatedAbilityID; npcAim = aim; bool ok;
            try { ok = Activate(); } finally { npcAim = null; }
            if (ok && cooldownPct > 100) QudEvolutionBenchmark.QebNpcCooldown.Scale(this, id, actor, cooldownPct);
            return ok;
        }
        public void NpcRelease(string reason) { }
        bool FrozenBranch
        {
            get
            {
                var parts = DescriptorID.Split('.'); if (parts.Length != 4 || parts[3] == "core" || parts[3] == "secondary") return false;
                var evo = ParentObject.GetPart<XRL.World.Parts.QebEvolutionPart>(); if (evo == null) return false;
                string branch = "qeb.p." + parts[2] + "." + parts[3];
                return evo.CurrentPath != branch && evo.CurrentAncestry == branch;
            }
        }
        int Potency { get { return 1 + Rank + Math.Max(0, Effective - 1) / 2; } }
        // v0.5.0 C-02 (SCALING.md row 10): every secondary keeps its v0.4 clamp K = min(k, E) and adds the stage-
        // extended remainder X = QebScale.SecondaryExtra(E, stage) (0 at stage 0, at most 10 at stage 5 with E >= 14).
        // One formula per secondary (its own identity); description and activation share these helpers.
        static int K(int e, int cap) { return Math.Min(cap, Math.Max(1, e)); }
        static int X(int e, int stage) { return QudEvolutionBenchmark.QebScale.SecondaryExtra(e, stage); }
        internal static int RimeSlow(int e, int s) { return 10 + 10 * K(e, 4) + 4 * X(e, s); }
        internal static int FurnaceDamage(int e, int s) { return 3 + 3 * K(e, 4) + 3 * X(e, s); }
        internal static int ScuttleDV(int e, int s) { return K(e, 3) + X(e, s) / 3; }
        internal static int VeilDV(int e, int s) { return 1 + K(e, 3) + X(e, s) / 3; }
        internal static int CoilSlow(int e, int s) { return 20 + 20 * K(e, 4) + 5 * X(e, s); }
        internal static int CoilStrength(int e, int s) { return 2 * K(e, 4) + 2 * X(e, s); }
        internal static int FeintDV(int e, int s) { return 1 + K(e, 3) + X(e, s) / 3; }
        internal static int FeintMA(int e, int s) { return 6 + K(e, 4) + X(e, s); }
        internal static int PushForce(int e, int s) { return 200 * K(e, 4) + 100 * X(e, s); }
        internal static int SlipCells(int e, int s) { return K(e, 2) + X(e, s) / 5; }
        // Skeleton Brace: v0.4 clamp 9 extended by the stage (9 + s).
        internal static int BraceAV(int e, int s) { return 1 + Math.Min(9 + Math.Max(0, Math.Min(5, s)), Math.Max(1, e)); }
        static int Turns(int s) { return QudEvolutionBenchmark.QebScale.SecondaryTurns(s); }
        // v0.5.0 (ARCHITECTURE 2.1, DL-03): power formulas read the effective rank
        // E = min(Cap(stage), M + Level - 1); the displayed native rank still resets to 1.
        // Never below native Level while Level <= Cap(stage), so an organ without retained mastery computes as v0.4.0.
        int Effective { get { return QudEvolutionBenchmark.QebMastery.Effective(this); } }
        // The organ's own stage for the mastery cap (frozen branch organs report 1). Property only:
        // no serialized field is added to this saved class.
        public int MasteryStage { get { return ParentObject == null ? 0 : Rank; } }
        public override string GetDescription() {return ParentObject == null ? DescribeOrgan(Descriptor) : DescribeOrgan(Descriptor) + "\n" + QudEvolutionBenchmark.QebMastery.Explain(this);}
        // Organ preview for any descriptor: cultivation organs list their technique ladder.
        public static string DescribeAny(XmlElement descriptor, int formRank) {
            if (descriptor.GetAttribute("Kind") == "cultivation") return QebCultivationOrgan.Describe(QudEvolutionBenchmark.QebApexData.Lineage(descriptor.GetAttribute("Lineage")), formRank);
            if (descriptor.GetAttribute("Kind") == "law") return QebLawOrgan.Describe(QudEvolutionBenchmark.LawData.ForOrgan(descriptor.GetAttribute("Id")), formRank);
            return DescribeOrgan(descriptor);
        }
        public static string DescribeOrgan(XmlElement descriptor) {
            string descriptorID=descriptor.GetAttribute("Id");
            string abilityID=descriptor.GetAttribute("Ability");
            var ability=abilityID==""||abilityID=="none"?null:QebAbilityData.Ability(abilityID);
            string passive=descriptor.GetAttribute("Passive");
            if(passive.StartsWith("Owns ",StringComparison.Ordinal)&&ability!=null){
                string kind=ability.GetAttribute("Type");
                string action=kind=="heal"?"Restore your own missing HP; full health rejects the activation."
                    :kind=="guard"?"Brace with temporary armor; an existing Monster guard or Stone Anchor cannot be refreshed."
                    :kind=="move"?"Take a bounded native movement path through clear visible cells; collisions and hazards still apply."
                    :kind=="mental"?"Attack one visible creature's mind using native mental penetration."
                    :"Strike one visible creature at range using native armor penetration and "+(kind=="physical"?"bludgeoning":kind)+" damage.";
                return ability.GetAttribute("Name")+": "+action+" Transformation rank strengthens this organ even when evolution resets its mutation rank.";
            }
            if(descriptorID.EndsWith(".core",StringComparison.Ordinal))passive+=" "+QudEvolutionBenchmark.QebDescriptions.Text("lineage","qeb.f."+descriptorID.Split('.')[2]+".root","Capabilities");
            return passive;
        }
        // Native "this rank / next rank" panels pass a native level; describe its effective rank
        // (retained mastery added, stage-capped). Cooldowns keep reading the native level.
        public override string GetLevelText(int level)
        {
            if (ParentObject == null) return DescribeLevel(level, 0);
            int stage = Rank, e = QudEvolutionBenchmark.QebMastery.EffectiveAt(this, level, stage);
            string text = DescribeLevel(e, stage, level);
            return e == Math.Max(1, level) ? text : text + " (rank " + level + ", effective mastery " + e + ")";
        }

        // `level` is the effective rank described; `cooldownLevel` (default: same) the native level
        // that drives level-based cooldowns, which v0.5.0 mastery deliberately leaves unchanged.
        internal string DescribeLevel(int level, int formRank, int cooldownLevel = -1)
        {
            if (cooldownLevel < 0) cooldownLevel = level;
            int p = 1 + formRank + Math.Max(0, level - 1) / 2;
            if (Ability == null) return "Fixed passive. Mutation rank resets to 1 on evolution.";
            // v0.5.0 C-02: numbers come from the same helpers Activate uses (stage-extended mastery, SCALING.md row 10).
            int s = formRank, n = level + 1, turns = 3 + Turns(s);
            string beyond = s > 0 ? " Mastery beyond the v0.4 clamp counts up to " + (4 + 2 * Math.Max(0, Math.Min(5, s))) + " at stage " + s + "." : " Stage 0: v0.4 values (mastery beyond the clamp counts after evolving).";
            if (DescriptorID == "qeb.m.gravity.secondary")
                return "+1 DV. Orbit Shield: absorb up to " + QebOrbitShield.PerHitAt(level, s) + " per hit from total " + QebOrbitShield.TotalAt(level, s) + " for " + turns + " turns (next rank " + QebOrbitShield.PerHitAt(n, s) + "/" + QebOrbitShield.TotalAt(n, s) + ")." + beyond + " Applies to all positive damage after native resistance/early vetoes; zero damage does not consume capacity. No AV or projectile interception. Cooldown 14; no refresh, one normal action on application.";
            if (DescriptorID == "qeb.m.ice.secondary")
                return "+5 cold resistance (total 20 with Rime Essence; -15 heat remains). Rime Field: visible adjacent hostile creatures gain +" + RimeSlow(level, s) + " MoveSpeed (slower) for " + turns + " target turns (next rank +" + RimeSlow(n, s) + ")." + beyond + " Cold resistance reduces the slow proportionally; 100% blocks it. No refresh; native effect veto applies. Cooldown 12, one normal action if any applies. Finite independent chills, no terrain freezing.";
            if (DescriptorID == "qeb.m.fire.secondary")
                return "+5 cold resistance (core vulnerability remains). Furnace Pulse: " + FurnaceDamage(level, s) + " native Heat damage to each visible adjacent hostile creature once (next rank " + FurnaceDamage(n, s) + ")." + beyond + " Caster, allies, neutrals and terrain excluded. Cooldown 12; one normal action only if any target loses HP. Resistance and native veto apply. No temperature or terrain changes.";
            if (DescriptorID == "qeb.m.earth.secondary")
                return "+1 AV. Stone Anchor: +" + QebStoneAnchor.ArmorAt(level, s) + " AV, -2 DV, +" + Math.Max(10, 40 - 10 * K(level, 4)) + " MoveSpeed (slower) for 3 turns (next rank +" + QebStoneAnchor.ArmorAt(n, s) + " AV)." + beyond + " Cooldown 14; one normal action. Cannot refresh or combine with Monster guard. Training retains an active stance; the next activation improves.";
            if (DescriptorID == "qeb.m.kobold.secondary")
                return "+5 heat resistance. Claw Scuttle: one clear adjacent native step, then +" + ScuttleDV(level, s) + " DV for 2 turns (next rank +" + ScuttleDV(n, s) + ")." + beyond + " Cooldown 10; one normal action if movement commits, even if the bonus is vetoed. Existing scuttle guard, cancellation or zero steps reject free. Not mining.";
            if (DescriptorID == "qeb.m.wind.secondary")
                return "-5 MoveSpeed (faster walking, no flight). Crosswind Veil grants +" + VeilDV(level, s) + " DV for " + turns + " turns; next rank +" + VeilDV(n, s) + "." + beyond + " Self only, cooldown 12, one normal base-1000 action; existing veil/native veto rejects without charge or refresh.";
            if (DescriptorID == "qeb.m.snake.secondary")
                return "+1 DV. Coil Grip: adjacent creature gains +" + CoilSlow(level, s) + " MoveSpeed (slower) for at most " + turns + " turns while you remain alive, adjacent and in this zone. Next rank: +" + CoilSlow(n, s) + ". Stronger targets (Strength above yours +" + CoilStrength(level, s) + ") reject." + beyond + " Cooldown 12; one normal action on application, no refresh or damage.";
            if (DescriptorID == "qeb.m.goblin.secondary")
                return "+1 MA. Pocket Feint: one visible creature within 2 cells suffers -" + FeintDV(level, s) + " DV for " + turns + " turns. Next rank: -" + FeintDV(n, s) + " DV. MA >= " + FeintMA(level, s) + " or existing distraction rejects." + beyond + " Cooldown 10; one normal base-1000 action only on application; no refresh.";
            if (DescriptorID == "qeb.m.water.secondary")
                return "+10 cold resistance. Push one creature within 2 cells one clear cell away. Force " + PushForce(level, s) + "; next rank " + PushForce(n, s) + "." + beyond + " 12-turn cooldown, one normal base-1000 action only on movement. Liquids, solid/occupied landing cells and zone crossings are rejected. Evolution resets the displayed rank to 1; retained mastery persists.";
            if (DescriptorID == "qeb.m.skeleton.secondary")
                return "+1 AV (fixed, nonstacking). Brace: +" + BraceAV(level, s) + " AV for 3 turns, 14-turn cooldown, one normal base-1000 action. Existing Monster guard cannot be refreshed. Next rank: +" + BraceAV(n, s) + " temporary AV (clamp " + (9 + Math.Max(0, Math.Min(5, s))) + " at stage " + s + "). Evolution resets the displayed rank to 1; retained mastery persists.";
            if (DescriptorID == "qeb.m.slime.secondary")
                return "+1 DV (fixed, nonstacking). Slurry Slip: up to " + SlipCells(level, s) + " clear cells. Cooldown " + SlipCooldown(cooldownLevel) + " turns; one normal 1000 base-energy action, randomized by the engine. Next rank: " + SlipCells(n, s) + " cells, " + SlipCooldown(cooldownLevel + 1) + " turns." + beyond + " Evolution resets the displayed rank to 1; retained mastery persists.";
            string kind = Ability.GetAttribute("Type");
            string details = kind == "heal" ? "Heal up to " + (3 + 2 * p) + " HP."
                : kind == "guard" ? "+" + (1 + p) + " AV for 3 turns; existing guard cannot be refreshed."
                : kind == "move" ? "Move along a safe visible path up to " + MovementRangeAt(level, formRank) + " tiles."
                : "One target within 4 tiles: 1d4+" + (2 * p) + " " + kind + " damage on penetration.";
            return details + " Cooldown: " + Ability.GetAttribute("Cooldown") + " turns. Potency: " + p + ". Form potency and retained mastery persist through evolution; the displayed mutation rank resets to 1.";
        }
        public override void Register(GameObject Object, IEventRegistrar Registrar)
        {
            if (Ability != null) Registrar.Register(Command);
            if (DescriptorID == "qeb.m.snake.core") Registrar.Register("BeforeApplyDamage");
            if (ElementalMetabolism)
            {
#if VERSION_1_0
                Registrar.Register("CalculatingThirst");
                Registrar.Register("BecameHungry");
                Registrar.Register("BecameFamished");
#else
                // v0.6.1.5 (game 2.0.213): Stomach became Nutrition + Hydration (SustenancePart); thirst no longer raises
                // CalculatingThirst and BecameFamished is gone. Decay is asked through GetSustenanceDecayEvent.
                Registrar.Register(PooledEvent<GetSustenanceDecayEvent>.ID);
                Registrar.Register("BecameHungry");
#endif
            }
            base.Register(Object, Registrar);
        }
#if !VERSION_1_0
        // v0.6.1.5: the 2.0.211 effect (no thirst, hunger cleared) as zero Nutrition and Hydration decay.
        public override bool HandleEvent(GetSustenanceDecayEvent E)
        {
            if (ElementalMetabolism && E.Statistic != null && (E.Statistic.Name == "Nutrition" || E.Statistic.Name == "Hydration")) E.Multiplier = 0;
            return base.HandleEvent(E);
        }
#endif
        public bool ElementalMetabolism
        {
            get
            {
                switch (DescriptorID)
                {
                    case "qeb.m.water.core": case "qeb.m.wind.core": case "qeb.m.fire.core":
                    case "qeb.m.earth.core": case "qeb.m.ice.core": case "qeb.m.gravity.core": return true;
                    default: return false;
                }
            }
        }
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == CommandEvent.ID
                || (DescriptorID == "qeb.m.water.core" && ID == GetSwimmingPerformanceEvent.ID)
                || (DescriptorID == "qeb.m.slime.core" && (ID == OwnerGetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID))
                || base.WantEvent(ID, cascade);
        }
        public bool CanDigest(GameObject item)
        {
            if (DescriptorID != "qeb.m.slime.core" || digesting || !GameObject.Validate(item)
                || item.IsInGraveyard() || item.Count < 1 || item.InInventory != ParentObject || item.Equipped != null
                || item.IsOwned() || item.IsImportant() || item.HasTagOrProperty("QuestItem") || item.HasTagOrProperty("Important")
                || !item.HasPart<XRL.World.Parts.Food>() || !item.HasTag("Meat")) return false;
            var blueprint = item.GetBlueprint();
            return blueprint != null && (blueprint.InheritsFrom("Raw Meat") || item.HasTag("Corpse"));
        }
        public override bool HandleEvent(OwnerGetInventoryActionsEvent E)
        {
            if (E.Actor == ParentObject && CanDigest(E.Object))
                E.AddAction("QebDigest", "digest", "qeb.cmd.digest", Key: 'd', FireOnActor: true);
            return base.HandleEvent(E);
        }
        public bool Digest(GameObject item)
        {
            if (!CanDigest(item) || ParentObject.IsInGraveyard() || ParentObject.Stat("Hitpoints") <= 0) return false;
            digesting = true;
            try
            {
                // Exactly one native Eat dispatch. Food + Stacker own satiation,
                // consumption vetoes, illness, energy and one-unit destruction.
                // No custom split, item deletion, healing, XP or OMP grant.
                return InventoryActionEvent.Check(item, ParentObject, item, "Eat");
            }
            finally { digesting = false; }
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (DescriptorID == "qeb.m.slime.core" && E.Actor == ParentObject && E.Command == "qeb.cmd.digest")
            {
                Digest(E.Item);
                E.RequestInterfaceExit();
                // Consume the wrapper. Its nested native Eat already ran the
                // standard after-inventory callbacks; never dispatch them twice.
                return false;
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(GetSwimmingPerformanceEvent E)
        {
            if (DescriptorID == "qeb.m.water.core" && E.Actor == ParentObject && ParentObject.CurrentCell != null)
            {
                foreach (var item in ParentObject.CurrentCell.Objects)
                {
                    var liquid = item.GetPart<XRL.World.Parts.LiquidVolume>();
                    // Native water and salt-water only; no oil/acid/lava mixtures.
                    // IsWadingDepth does not call this performance event recursively.
                    if (liquid != null && liquid.IsWadingDepth() && liquid.ComponentLiquids.Count > 0
                        && liquid.ComponentLiquids.Keys.All(id => id == "water" || id == "salt"))
                    {
                        E.MoveSpeedPenalty = Math.Min(E.MoveSpeedPenalty, 0);
                        break;
                    }
                }
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(CommandEvent E)
        {
            if (Ability != null && E.Command == Command) { bool used = Activate(); return IsSecondary ? false : used; }
            return base.HandleEvent(E);
        }
        public override bool FireEvent(Event E)
        {
            if (ElementalMetabolism)
            {
                // Native Stomach dispatches this before subtracting normal thirst.
                // Do not replenish Water or any container; hostile drains remain native.
                if (E.ID == "CalculatingThirst") E.SetParameter("Amount", 0);
                // ClearHunger resets this actor's native counter. UpdateHunger(0)
                // emits neither event, so this boundary callback cannot recurse.
#if VERSION_1_0
                else if (E.ID == "BecameHungry" || E.ID == "BecameFamished")
                    ParentObject.GetPart<XRL.World.Parts.Stomach>()?.ClearHunger();
#else
                else if (E.ID == "BecameHungry")
                    XRL.World.Parts.Nutrition.Sated.Raise(ParentObject);
#endif
            }
            if (DescriptorID == "qeb.m.snake.core" && E.ID == "BeforeApplyDamage")
            {
                var damage = E.GetParameter("Damage") as Damage;
                if (damage != null && damage.HasAttribute("Poison")) damage.Amount = damage.Amount * 85 / 100;
            }
            // CommandEvent.Send first fires this legacy event. False consumes it and
            // prevents a second modern dispatch (also on cancellation/rejection).
            if (Ability != null && E.ID == Command) { bool used = Activate(); return IsSecondary ? false : used; }
            return base.FireEvent(E);
        }
        public override bool Mutate(GameObject GO, int Level = 1)
        {
            SetDisplayName(Descriptor.GetAttribute("Name"));
            if (Ability != null)
            {
                ActivatedAbilityID = AddMyActivatedAbility(Ability.GetAttribute("Name"), Command, "Monster Evolution", Description: DescribeOrgan(Descriptor), Icon: "*", AffectedByWillpower: false, TickPerTurn: true, UITileDefault: ConsoleLib.Console.Renderable.UITile(IconPath));
                if (GO.GetIntProperty("QebRank") > 0) CooldownMyActivatedAbility(ActivatedAbilityID, AbilityCooldown);
            }
            ApplyPassive();
#if VERSION_1_0
            if (ElementalMetabolism) GO.GetPart<XRL.World.Parts.Stomach>()?.ClearHunger();
#else
            if (ElementalMetabolism) XRL.World.Parts.Nutrition.Sated.Raise(GO);
#endif
            return base.Mutate(GO, Level);
        }
        void ApplyPassive()
        {
            // Species constants are passive source mappings, not form packages.
            switch (DescriptorID)
            {
                case "qeb.m.ascendant": StatShifter.SetStatShift("AV", 1); break;
                case "qeb.m.earth.secondary": StatShifter.SetStatShift("AV", 1); break;
                case "qeb.m.fire.secondary": StatShifter.SetStatShift("ColdResistance", 5); break;
                case "qeb.m.ice.secondary": StatShifter.SetStatShift("ColdResistance", 5); break;
                case "qeb.m.gravity.secondary": StatShifter.SetStatShift("DV", 1); break;
                case "qeb.m.kobold.secondary": StatShifter.SetStatShift("HeatResistance", 5); break;
                case "qeb.m.wind.secondary": StatShifter.SetStatShift("MoveSpeed", -5); break;
                case "qeb.m.snake.secondary": StatShifter.SetStatShift("DV", 1); break;
                case "qeb.m.goblin.secondary": StatShifter.SetStatShift("MA", 1); break;
                case "qeb.m.water.secondary": StatShifter.SetStatShift("ColdResistance", 10); break;
                case "qeb.m.skeleton.secondary": StatShifter.SetStatShift("AV", 1); break;
                case "qeb.m.slime.secondary": StatShifter.SetStatShift("DV", 1); break;
                case "qeb.m.slime.core": StatShifter.SetStatShift("AcidResistance", 15); break;
                case "qeb.m.goblin.core": case "qeb.m.wind.core": StatShifter.SetStatShift("DV", 1); break;
                case "qeb.m.kobold.core": case "qeb.m.fire.core": StatShifter.SetStatShift("HeatResistance", 15); StatShifter.SetStatShift("ColdResistance", -15); break;
                case "qeb.m.skeleton.core": case "qeb.m.earth.core": StatShifter.SetStatShift("AV", 1); break;
                case "qeb.m.water.core": StatShifter.SetStatShift("ColdResistance", 10); break;
                case "qeb.m.ice.core": StatShifter.SetStatShift("ColdResistance", 15); StatShifter.SetStatShift("HeatResistance", -15); break;
                case "qeb.m.gravity.core": StatShifter.SetStatShift("MA", 1); break;
            }
        }
        public override bool Unmutate(GameObject GO)
        {
            if (ActivatedAbilityID != Guid.Empty) RemoveMyActivatedAbility(ref ActivatedAbilityID);
            StatShifter.RemoveStatShifts();
            if (DescriptorID == "qeb.m.earth.secondary") GO.RemoveEffect<QebStoneAnchor>();
            if (DescriptorID == "qeb.m.gravity.secondary") GO.RemoveEffect<QebOrbitShield>();
            // Guard is a separate timed effect; retain its original magnitude/duration.
            return base.Unmutate(GO);
        }
        bool Activate()
        {
            if (!IsMyActivatedAbilityUsable(ActivatedAbilityID)) return false;
            var actor = ParentObject;
            if (actor.CurrentCell == null || actor.Stat("Hitpoints") <= 0) return false;
            string kind = Ability.GetAttribute("Type");
            int p = Potency, e = Effective, s = Rank;
            Cell cueCell = null;
            Cell visualOrigin=actor.CurrentCell;
            GameObject visualTarget=null;
            Cell fxAim = null;   // v0.5.2: aimed cell, for the effect bus only
            if (kind == "heal")
            {
                if (actor.GetStat("Hitpoints").Penalty <= 0) return false;
                if (actor.Heal(3 + 2 * p) > 0) cueCell = actor.CurrentCell;
            }
            else if (kind == "guard")
            {
                // Reject instead of refreshing an existing guard: no duration/magnitude stacking.
                if (actor.HasEffect<QebGuard>() || actor.HasEffect<QebStoneAnchor>()) return false;
                if (!actor.ApplyEffect(new QebGuard(GuardMagnitude))) return false;
                cueCell = actor.CurrentCell;
            }
            else if (kind == "orbitshield")
            {
                if (!actor.ApplyEffect(new QebOrbitShield(e, s), actor)) return false;
                cueCell = actor.CurrentCell;
            }
            else if (kind == "rime")
            {
                bool applied = false;
                foreach (var target in AdjacentHostiles())
                {
                    if (!GameObject.Validate(target) || target.IsInGraveyard() || target.Stat("Hitpoints") <= 0) continue;
                    int magnitude = RimeSlow(e, s) * (100 - Math.Max(0, Math.Min(100, target.Stat("ColdResistance")))) / 100;
                    var chill = new QebRimeChill(magnitude); chill.Duration += Turns(s);
                    if (magnitude > 0 && target.ApplyEffect(chill, actor)) applied = true;
                }
                if (!applied) return false;
                cueCell=actor.CurrentCell;
            }
            else if (kind == "furnace")
            {
                bool injured = false;
                // Snapshot once; death/movement callbacks cannot duplicate a target.
                foreach (var target in AdjacentHostiles())
                {
                    if (!GameObject.Validate(target) || target.IsInGraveyard() || target.Stat("Hitpoints") <= 0) continue;
                    var hitpoints = target.GetStat("Hitpoints");
                    if (hitpoints == null) continue;
                    int before = hitpoints.Value;
                    target.TakeDamage(FurnaceDamage(e, s), "from Furnace Pulse!", Attributes: "Heat", Owner: actor, Attacker: actor, Source: actor);
                    if (hitpoints.Value < before) injured = true;
                }
                if (!injured) return false;
                cueCell=actor.CurrentCell;
            }
            else if (kind == "anchor")
            {
                if (!actor.ApplyEffect(new QebStoneAnchor(e, s), actor)) return false;
                cueCell = actor.CurrentCell;
            }
            else if (kind == "scuttle")
            {
                if (actor.HasEffect<QebScuttleGuard>()) return false;
                var origin = actor.CurrentCell;
                if (!MoveSafely()) return false;
                // Movement is already committed: a native bonus veto must not
                // refund the move or permit free repeat movement.
                actor.ApplyEffect(new QebScuttleGuard(ScuttleDV(e, s)), actor);
                cueCell = origin;
            }
            else if (kind == "evade")
            {
                if (actor.HasEffect<QebAirVeil>()) return false;
                var veil = new QebAirVeil(VeilDV(e, s)); veil.Duration += Turns(s);
                if (!actor.ApplyEffect(veil, actor)) return false;
                cueCell = actor.CurrentCell;
            }
            else if (kind == "coil")
            {
                var cell = AimCell(kind, 1, true); fxAim = cell;
                var target = ControlTarget(cell, 1);
                if (target == null || ControlGate(kind, target, e, s) != null) return false;
                var grip = new QebCoilGrip(CoilSlow(e, s), actor.ID); grip.Duration += Turns(s);
                if (!target.ApplyEffect(grip, actor)) return false;
                cueCell = cell;visualTarget=target;
            }
            else if (kind == "trick")
            {
                var cell = AimCell(kind, 2, true); fxAim = cell;
                var target = ControlTarget(cell, 2);
                // A deterministic native MA gate is intentional; rejection and
                // native ApplyEffect veto spend neither energy nor cooldown.
                if (target == null || ControlGate(kind, target, e, s) != null) return false;
                var feint = new QebDistraction(FeintDV(e, s)); feint.Duration += Turns(s);
                if (!target.ApplyEffect(feint, actor)) return false;
                cueCell = cell;visualTarget=target;
            }
            else if (kind == "push")
            {
                var cell = AimCell(kind, 2, true); fxAim = cell;
                if (!PushSafely(cell)) return false;
                cueCell = actor.CurrentCell;
            }
            else if (kind == "move")
            {
                var origin = actor.CurrentCell;
                if (!MoveSafely()) return false;
                cueCell = origin;
            }
            else
            {
                var cell = AimCell(kind, 4, true); fxAim = cell;
                var target = RangedTarget(cell);
                if (target == null) return false;
                // One damage roll; use engine armor/mental penetration for hit rejection.
                bool hit = kind == "mental" ? QudEvolutionBenchmark.QebMental.Penetrates(actor, target, Rank, e)
                    : XRL.Rules.Stat.RollDamagePenetrations(XRL.Rules.Stats.GetCombatAV(target), 3 + p, 3 + p) > 0;
                if (hit)
                {
                    string damageType;
                    switch (kind) { case "acid": damageType = "Acid"; break; case "heat": damageType = "Heat"; break; case "cold": damageType = "Cold"; break; case "electric": damageType = "Electric"; break; case "poison": damageType = "Poison"; break; case "mental": damageType = "Mental"; break; default: damageType = "Bludgeoning"; break; }
                    var hitpoints = target.GetStat("Hitpoints");
                    int beforeDamage = hitpoints == null ? 0 : hitpoints.Value;
                    target.TakeDamage(XRL.Rules.Stat.Random(1, 4) + 2 * p, "from " + Ability.GetAttribute("Name") + "!", Attributes: damageType, Owner: actor, Attacker: actor, Source: actor);
                    // A penetration alone does not prove injury (immunity, wards,
                    // event vetoes). Display a confirmed-damage cue only for HP loss.
                    if (hitpoints != null && hitpoints.Value < beforeDamage) {cueCell = cell;visualTarget=target;}
                }
            }
            CooldownMyActivatedAbility(ActivatedAbilityID, AbilityCooldown);
            // Move(EnergyCost:0) preserves native collisions/hazards without a
            // walking charge. One UseEnergy here uses native 90-110% variance.
            UseEnergy(1000, "Physical Mutation");
            // v0.5.2 (H01): raised for every committed cast, also a miss (cueCell == null); the legacy cue plays unless a renderer took it.
            QudEvolutionBenchmark.QebSafeFx.Post("classic.cast", () => {
            var fxTaken = QudEvolutionBenchmark.QebFxBus.Active ? QudEvolutionBenchmark.QebFxEmit.CastLegacy(this, Ability.GetAttribute("Id"), kind, Ability.GetAttribute("Damage"), s, e, actor, visualOrigin, fxAim, cueCell, visualTarget) : QudEvolutionBenchmark.QebFxTake.None;
            if (cueCell != null && (fxTaken & QudEvolutionBenchmark.QebFxTake.TechniqueParticles) == 0) {
                if(visualTarget!=null)QudEvolutionBenchmark.QebVisuals.AttackCue(Ability.GetAttribute("Id"),actor,visualTarget,visualOrigin,cueCell);
                else QudEvolutionBenchmark.QebVisuals.Cue(Ability.GetAttribute("Id"), cueCell,actor);
            }
            });
            return true;
        }
        // Explicit interim icon mapping is catalog data; no synthetic secondary art.
        string IconPath { get { return Ability.HasAttribute("Icon") ? Ability.GetAttribute("Icon") : "QEB/Abilities/" + Ability.GetAttribute("Id").Substring(6).Replace('.', '_') + "_icon.png"; } }
        // Rank 2 unlocks the second step; later ranks reduce cooldown to a floor.
        static int SlipCooldown(int level) { return Math.Max(8, 12 - Math.Max(0, level - 2) / 2); }
        int AbilityCooldown { get { return DescriptorID == "qeb.m.slime.secondary" ? SlipCooldown(Level) : int.Parse(Ability.GetAttribute("Cooldown")); } }
        int MovementRange => MovementRangeAt(Effective, ParentObject == null ? 0 : Rank);

        int MovementRangeAt(int level, int formRank)
        {
            if (DescriptorID == "qeb.m.kobold.secondary") return 1;
            if (DescriptorID == "qeb.m.slime.secondary") return SlipCells(level, formRank);
            return Ability.HasAttribute("Range") ? int.Parse(Ability.GetAttribute("Range")) : Math.Min(4, 2 + formRank / 2);
        }
        // v0.6.3: "visible" meant visible to the PLAYER. A wild NPC caster is bound by its own line of sight (already tested by HasLOSTo on the cell), not by the player's view.
        bool SeenBy(GameObject o) { return !ParentObject.IsPlayer() || o.IsVisible(); }
        GameObject ControlTarget(Cell cell, int range)
        {
            var actor = ParentObject;
            if (cell == null || cell.ParentZone != actor.CurrentCell.ParentZone || actor.DistanceTo(cell) > range || !actor.HasLOSTo(cell)) return null;
            foreach (var obj in cell.GetObjectsWithPart("Combat"))
                if (obj != actor && GameObject.Validate(obj) && !obj.IsInGraveyard() && obj.Stat("Hitpoints") > 0 && SeenBy(obj)) return obj;
            return null;
        }
        List<GameObject> AdjacentHostiles()
        {
            var actor = ParentObject; var result = new List<GameObject>(); var seen = new HashSet<GameObject>();
            foreach (var cell in actor.CurrentCell.GetLocalAdjacentCells())
            {
                if (cell.ParentZone != actor.CurrentCell.ParentZone || !actor.HasLOSTo(cell)) continue;
                foreach (var obj in cell.GetObjectsWithPart("Combat"))
                    if (obj != actor && seen.Add(obj) && GameObject.Validate(obj) && !obj.IsInGraveyard() && obj.Stat("Hitpoints") > 0 && SeenBy(obj) && (obj.IsHostileTowards(actor) || actor.IsHostileTowards(obj))) result.Add(obj);
            }
            return result;
        }
        // v0.5.0 (M5-tree-aoe, I-03): pure push plan shared by the AoE preview and PushSafely (same checks, same order).
        // Returns the refusal (null = the push may be attempted); target/direction/next are set when it is null.
        string PushPlan(Cell cell, out GameObject target, out string direction, out Cell next)
        {
            var actor = ParentObject; target = null; direction = null; next = null;
            if (cell == null || cell.ParentZone != actor.CurrentCell.ParentZone || actor.DistanceTo(cell) > 2 || !actor.HasLOSTo(cell)) return "choose a visible creature within 2.";
            foreach (var obj in cell.GetObjectsWithPart("Combat")) if (obj != actor && SeenBy(obj)) { target = obj; break; }
            if (target == null || target.GetPart<Physics>() == null) return "no creature there to push.";
            direction = actor.CurrentCell.GetDirectionFromCell(cell);
            next = cell.GetCellFromDirection(direction);
            // No chain pushes or forced liquid/zone entry. Native Push still checks
            // anchoring, kinetic resistance and Move events; never assign coordinates.
            if (next == null || next.ParentZone != cell.ParentZone || !next.IsEmptyFor(target) || next.IsSolidFor(target)) return "nothing open behind it to push it into.";
            foreach (var liquid in next.GetObjectsWithPart("LiquidVolume")) return "it would be forced into a liquid.";
            return null;
        }
        bool PushSafely(Cell cell)
        {
            var actor = ParentObject; GameObject target; string direction; Cell next;
            if (PushPlan(cell, out target, out direction, out next) != null) return false;
            var origin = target.CurrentCell;
            bool pushed = target.GetPart<Physics>().Push(direction, PushForce(Effective, Rank), MaxDistance: 1, IgnoreGravity: false, Involuntary: true, Actor: actor);
            return pushed && target.CurrentCell != origin;
        }
        // Pure gates of the two control kinds (shared by the preview and Activate): null = the effect may be applied.
        string ControlGate(string kind, GameObject target, int e, int s)
        {
            var actor = ParentObject;
            if (kind == "coil")
            {
                if (target.Stat("Strength") > actor.Stat("Strength") + CoilStrength(e, s)) return target.ShortDisplayNameStripped + " is too strong to coil (Strength " + target.Stat("Strength") + " > " + (actor.Stat("Strength") + CoilStrength(e, s)) + ").";
                if (target.HasEffect<QebCoilGrip>()) return target.ShortDisplayNameStripped + " is already gripped.";
                return null;
            }
            if (target.Stat("MA") >= FeintMA(e, s)) return target.ShortDisplayNameStripped + "'s mental armour " + target.Stat("MA") + " resists the feint (needs below " + FeintMA(e, s) + ").";
            if (target.HasEffect<QebDistraction>()) return target.ShortDisplayNameStripped + " is already distracted.";
            return null;
        }
        // The single creature a ranged secondary strikes (same checks Activate always made).
        GameObject RangedTarget(Cell cell)
        {
            var actor = ParentObject;
            if (cell == null || cell.ParentZone != actor.CurrentCell.ParentZone || actor.DistanceTo(cell) > 4 || !actor.HasLOSTo(cell)) return null;
            foreach (var o in cell.GetObjectsWithPart("Combat")) if (o != actor && SeenBy(o)) return o;
            return null;
        }
        // Player aim: QebAreaPicker draws the exact cells the resolution reads (I-01..I-05; Escape/right click = null,
        // free: every caller returns false before cooldown/energy). Non-players keep the native picker unchanged.
        Cell AimCell(string kind, int range, bool requireCombat)
        {
            var actor = ParentObject;
            if (!actor.IsPlayer()) { var given = npcAim; npcAim = null; return given; }   // v0.6.3: explicit NPC aim, never a UI picker
            return QudEvolutionBenchmark.QebAreaPicker.Pick(AimPreview(kind, range));
        }
        QudEvolutionBenchmark.QebAreaRequest AimPreview(string kind, int range)
        {
            var actor = ParentObject; var origin = actor.CurrentCell; int e = Effective, s = Rank; string name = Ability.GetAttribute("Name");
            // m5-fix: Precise for the explicit single-target aims (coil, trick, push, ranged). The resolution
            // (RangedTarget/ControlTarget/PushPlan) strikes the chosen creature even when it IsImportant(), so the preview
            // must not call it "spared"; Precise skips that branch and keeps the friendly/neutral collateral confirmation.
            var q = new QudEvolutionBenchmark.QebAreaRequest { Actor = actor, Label = name, Range = Math.Max(1, range), Visible = true, Policy = QudEvolutionBenchmark.QebPolicy.Precise, Cap = 1 };
            if (kind == "move" || kind == "scuttle")
            {
                // Destination (Main) and the checked route (Second): a movement prompt or hazard can stop you early.
                q.Policy = QudEvolutionBenchmark.QebPolicy.Protective; q.Cap = 9999;
                q.Build = cur => { var sh = new QudEvolutionBenchmark.ApexShape(origin.ParentZone, range + 2); var steps = SafePathPlan(cur, range); if (steps != null) for (int i = 0; i < steps.Count; i++) sh.Add(steps[i], i == steps.Count - 1 ? QudEvolutionBenchmark.ApexShape.Main : QudEvolutionBenchmark.ApexShape.Second); return sh; };
                q.Check = cur => cur == origin || SafePathPlan(cur, range) == null ? "no checked clear path within " + range + "." : null;
                q.Roles(QudEvolutionBenchmark.QebCellClass.Guaranteed, QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary)
                 .Notes("destination", "route step (a prompt or hazard may stop you here)", "", "", "");
                return q;
            }
            if (kind == "push")
            {
                // Target (Main) and the one cell it is pushed into (Second: native kinetic resistance may refuse).
                q.Build = cur => { var sh = new QudEvolutionBenchmark.ApexShape(origin.ParentZone, 3); GameObject t; string d; Cell n; if (PushPlan(cur, out t, out d, out n) == null) { sh.Add(cur, QudEvolutionBenchmark.ApexShape.Main); sh.Add(n, QudEvolutionBenchmark.ApexShape.Second); } else if (cur != null && cur != origin) sh.Add(cur, QudEvolutionBenchmark.ApexShape.Main); return sh; };
                q.Check = cur => { GameObject t; string d; Cell n; return PushPlan(cur, out t, out d, out n); };
                q.Roles(QudEvolutionBenchmark.QebCellClass.Guaranteed, QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary)
                 .Notes("pushed creature", "landing cell (native anchoring/kinetic resistance may refuse)", "", "", "");
                return q;
            }
            q.Build = cur => { var sh = new QudEvolutionBenchmark.ApexShape(origin.ParentZone, 1); if (cur != null && cur != origin) sh.Add(cur, QudEvolutionBenchmark.ApexShape.Main); return sh; };
            if (kind == "coil" || kind == "trick")
            {
                q.Check = cur => { var t = ControlTarget(cur, range); return t == null ? "choose a visible creature within " + range + "." : ControlGate(kind, t, e, s); };
                q.Notes(kind == "coil" ? "coil grip (Strength gate passed)" : "pocket feint (MA gate passed)", "", "", "", "");
                return q;
            }
            // Ranged strikes roll native penetration; the mental kind rolls mental penetration (DL-04): Secondary.
            q.Check = cur => RangedTarget(cur) == null ? "choose a visible creature within 4." : null;
            if (kind == "mental") q.Roles(QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary, QudEvolutionBenchmark.QebCellClass.Secondary);
            q.Notes(kind == "mental" ? "mental strike (native mental penetration roll)" : "strike (native armour penetration roll)", "", "", "", "");
            return q;
        }
        bool MoveSafely()
        {
            var actor = ParentObject;
            int range = MovementRange;
            var target = AimCell(Ability.GetAttribute("Type"), range, false);
            return MoveAlongSafePath(target, range);
        }
        // Pure bounded breadth-first route (shared by the preview and MoveAlongSafePath): the steps to target, or null.
        List<Cell> SafePathPlan(Cell target, int range)
        {
            var actor = ParentObject;
            if (target == null || actor.CurrentCell == null || target.ParentZone != actor.CurrentCell.ParentZone || !target.IsEmptyFor(actor) || !actor.HasLOSTo(target)) return null;
            // Bounded breadth-first path through empty adjacent cells.
            var queue = new Queue<Cell>(); var previous = new Dictionary<Cell, Cell>(); var depth = new Dictionary<Cell, int>();
            var start = actor.CurrentCell; queue.Enqueue(start); previous[start] = null; depth[start] = 0;
            while (queue.Count > 0 && !previous.ContainsKey(target))
            {
                var c = queue.Dequeue(); if (depth[c] >= range) continue;
                foreach (var next in c.GetLocalAdjacentCells())
                {
                    if (next.ParentZone != start.ParentZone || previous.ContainsKey(next) || !next.IsEmptyFor(actor) || next.IsSolidFor(actor) || !actor.HasLOSTo(next)) continue;
                    previous[next] = c; depth[next] = depth[c] + 1; queue.Enqueue(next);
                }
            }
            if (!previous.ContainsKey(target)) return null;
            var steps = new List<Cell>(); for (var c = target; c != start; c = previous[c]) steps.Add(c); steps.Reverse();
            return steps;
        }
        // Shared by the picker route and bounded engine fixtures; selection stays in MoveSafely.
        // Any completed step commits the activation; a later veto stops movement but
        // does not refund a successful escape. Zero completed steps charge nothing.
        bool MoveAlongSafePath(Cell target, int range)
        {
            var actor = ParentObject;
            // Every actual step uses normal Move with confirmations/hazard checks; never assigns CurrentCell.
            var steps = SafePathPlan(target, range);
            if (steps == null) return false;
            bool moved = false;
            foreach (var step in steps)
            {
                if (!step.IsEmptyFor(actor)) break;
                // Installed GetDirectionFromCell(Target) returns receiver -> Target.
                // Reversing these cells walked away from the validated path.
                string direction = actor.CurrentCell.GetDirectionFromCell(step);
                if (!actor.Move(direction, Forced: false, System: false, IgnoreGravity: false, NoStack: true, AllowDashing: false, DoConfirmations: true, EnergyCost: 0)) break;
                moved = true;
                // A movement callback may redirect the actor. Commit the completed
                // step but stop instead of following stale coordinates.
                if (actor.CurrentCell != step) break;
            }
            return moved;
        }
    }
    [Serializable] public sealed class QebAscendant : QebMutation { public override string DescriptorID { get { return "qeb.m.ascendant"; } } }
    [Serializable] public sealed class QebSlimeSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.slime.secondary"; } } }
    [Serializable] public sealed class QebSlimeCore : QebMutation { public override string DescriptorID { get { return "qeb.m.slime.core"; } } }
    [Serializable] public sealed class QebSlimeDigestor : QebMutation { public override string DescriptorID { get { return "qeb.m.slime.digestor"; } } }
    [Serializable] public sealed class QebSlimeBastion : QebMutation { public override string DescriptorID { get { return "qeb.m.slime.bastion"; } } }
    [Serializable] public sealed class QebGoblinSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.goblin.secondary"; } } }
    [Serializable] public sealed class QebGoblinCore : QebMutation { public override string DescriptorID { get { return "qeb.m.goblin.core"; } } }
    [Serializable] public sealed class QebGoblinRaider : QebMutation { public override string DescriptorID { get { return "qeb.m.goblin.raider"; } } }
    [Serializable] public sealed class QebGoblinSaboteur : QebMutation { public override string DescriptorID { get { return "qeb.m.goblin.saboteur"; } } }
    [Serializable] public sealed class QebKoboldSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.kobold.secondary"; } } }
    [Serializable] public sealed class QebKoboldCore : QebMutation { public override string DescriptorID { get { return "qeb.m.kobold.core"; } } }
    [Serializable] public sealed class QebKoboldDragon : QebMutation { public override string DescriptorID { get { return "qeb.m.kobold.dragon"; } } }
    [Serializable] public sealed class QebKoboldDelver : QebMutation { public override string DescriptorID { get { return "qeb.m.kobold.delver"; } } }
    [Serializable] public sealed class QebSkeletonSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.skeleton.secondary"; } } }
    [Serializable] public sealed class QebSkeletonCore : QebMutation { public override string DescriptorID { get { return "qeb.m.skeleton.core"; } } }
    [Serializable] public sealed class QebSkeletonKnight : QebMutation { public override string DescriptorID { get { return "qeb.m.skeleton.knight"; } } }
    [Serializable] public sealed class QebSkeletonOracle : QebMutation { public override string DescriptorID { get { return "qeb.m.skeleton.oracle"; } } }
    [Serializable] public sealed class QebSnakeSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.snake.secondary"; } } }
    [Serializable] public sealed class QebSnakeCore : QebMutation { public override string DescriptorID { get { return "qeb.m.snake.core"; } } }
    [Serializable] public sealed class QebSnakeVenom : QebMutation { public override string DescriptorID { get { return "qeb.m.snake.venom"; } } }
    [Serializable] public sealed class QebSnakeConstrictor : QebMutation { public override string DescriptorID { get { return "qeb.m.snake.constrictor"; } } }
    [Serializable] public sealed class QebWaterSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.water.secondary"; } } }
    [Serializable] public sealed class QebWaterCore : QebMutation { public override string DescriptorID { get { return "qeb.m.water.core"; } } }
    [Serializable] public sealed class QebWaterTide : QebMutation { public override string DescriptorID { get { return "qeb.m.water.tide"; } } }
    [Serializable] public sealed class QebWaterFrostspring : QebMutation { public override string DescriptorID { get { return "qeb.m.water.frostspring"; } } }
    [Serializable] public sealed class QebWindSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.wind.secondary"; } } }
    [Serializable] public sealed class QebWindCore : QebMutation { public override string DescriptorID { get { return "qeb.m.wind.core"; } } }
    [Serializable] public sealed class QebWindStorm : QebMutation { public override string DescriptorID { get { return "qeb.m.wind.storm"; } } }
    [Serializable] public sealed class QebWindZephyr : QebMutation { public override string DescriptorID { get { return "qeb.m.wind.zephyr"; } } }
    [Serializable] public sealed class QebFireSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.fire.secondary"; } } }
    [Serializable] public sealed class QebFireCore : QebMutation { public override string DescriptorID { get { return "qeb.m.fire.core"; } } }
    [Serializable] public sealed class QebFireInferno : QebMutation { public override string DescriptorID { get { return "qeb.m.fire.inferno"; } } }
    [Serializable] public sealed class QebFirePhoenix : QebMutation { public override string DescriptorID { get { return "qeb.m.fire.phoenix"; } } }
    [Serializable] public sealed class QebEarthSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.earth.secondary"; } } }
    [Serializable] public sealed class QebEarthCore : QebMutation { public override string DescriptorID { get { return "qeb.m.earth.core"; } } }
    [Serializable] public sealed class QebEarthBulwark : QebMutation { public override string DescriptorID { get { return "qeb.m.earth.bulwark"; } } }
    [Serializable] public sealed class QebEarthQuake : QebMutation { public override string DescriptorID { get { return "qeb.m.earth.quake"; } } }
    [Serializable] public sealed class QebIceSecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.ice.secondary"; } } }
    [Serializable] public sealed class QebIceCore : QebMutation { public override string DescriptorID { get { return "qeb.m.ice.core"; } } }
    [Serializable] public sealed class QebIceGlacier : QebMutation { public override string DescriptorID { get { return "qeb.m.ice.glacier"; } } }
    [Serializable] public sealed class QebIceBlizzard : QebMutation { public override string DescriptorID { get { return "qeb.m.ice.blizzard"; } } }
    [Serializable] public sealed class QebGravitySecondary : QebMutation { public override string DescriptorID { get { return "qeb.m.gravity.secondary"; } } }
    [Serializable] public sealed class QebGravityCore : QebMutation { public override string DescriptorID { get { return "qeb.m.gravity.core"; } } }
    [Serializable] public sealed class QebGravitySingularity : QebMutation { public override string DescriptorID { get { return "qeb.m.gravity.singularity"; } } }
    [Serializable] public sealed class QebGravityOrbit : QebMutation { public override string DescriptorID { get { return "qeb.m.gravity.orbit"; } } }
}
