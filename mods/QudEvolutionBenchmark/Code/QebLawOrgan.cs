using System;
using System.Collections.Generic;
using System.Linq;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;
using QudEvolutionBenchmark;

namespace QudEvolutionBenchmark
{
    // Shared contract for organs that own transient Domain/ultimate state. The evolution
    // coordinator requires every such organ to be quiescent and re-syncs them after a
    // transformation (v0.3.x Apex organs and v0.4.0 law organs alike).
    public interface IQebTechniqueOrgan
    {
        bool Quiescent { get; }
        void Cancel(string reason);
        void Sync(GameObject owner, bool settle);
    }

    // Transient law Domain. Never serialized: a load never restores geometry, replays a
    // beat or refunds a committed cost.
    // v0.5.0 (K2, ARCHITECTURE 2.5, DL-07): the territory is a disc of Radius around Anchor (the caster's tile at
    // cast; moved to the caster every beat when Follow). The primitive is an internal role pattern; every other
    // disc cell carries Body. No Safe cells, no escape trimming. Once-gates are long keys (QebDomain.Key) with no
    // 512 ceiling; the interaction table is keyed by GameObject and capped at QebDomain.TrackCap.
    public sealed class LawField
    {
        public string FieldId, ZoneId, Name;
        public GameObject Owner; public Zone Zone; public Cell Anchor; public double Facing;
        public ApexShape Shape;
        public int Tier, BeatsTotal, BeatsLeft, Beat, Cap, Low, High, DC, Hits, HitCap;
        public bool Manifested, Consumed, Enhanced;
        public int Radius, Terrain, Source, TerrainCursor; public bool Follow, Pierce; public QebPolicy Policy;
        public LawFrame Frame; public QebBudget Budget;
        public readonly HashSet<long> Once = new HashSet<long>();
        public bool First(int kind, GameObject o, int extra = 0) { return Once.Add(QebDomain.Key(kind, o, extra)); }
        // Lineage-law interaction memory (transient, bounded to QebDomain.TrackCap creatures per Domain).
        public readonly Dictionary<GameObject, LawTrack> Track = new Dictionary<GameObject, LawTrack>();
        public readonly List<GameObject> Census = new List<GameObject>(64), Struck = new List<GameObject>(32);
        public readonly List<Cell> TerrainCells = new List<Cell>(64);
        public int TokensSeen, BeatStrikes;
        // v0.5.2 QebFxBus (transient, presentation only): event id, overlay ownership token, last announced anchor.
        public int FxId, FxOverlay, FxSeen; public Cell FxAnchor;
    }
    public sealed class LawTrack
    {
        public GameObject Obj; public Cell Last; public int Base, Dx, Dy, Tag, Count, LawHits, Attacked, Seen; public byte AttackRole, Roles; public bool AttackedWarded;
    }
    public sealed class LawWindup
    {
        public ApexShape Shape; public readonly List<List<Cell>> Fronts = new List<List<Cell>>();
        public int Front, ResolveAt, Cap, Low, High, Hits, Dealt; public bool Assisted, Enhanced; public string Label;
        public readonly HashSet<GameObject> Struck = new HashSet<GameObject>(), Saved = new HashSet<GameObject>();   // one hit per target per ultimate; who has halved it by a save
        public readonly Dictionary<GameObject, int> Given = new Dictionary<GameObject, int>();   // healed so far out of the damage dealt: a cap holds for the whole ultimate
        // v0.5.0: world policy and terrain of the ultimate slot; Ground = terrain candidates (the drawn Domain's
        // territory when assisted, a radius-3 disc at the impact point otherwise).
        public QebPolicy Policy; public int Terrain, TerrainCursor; public QebBudget Budget;
        public readonly List<Cell> Ground = new List<Cell>(64);
        public int FxId, FxOverlay, FxSeen; public Cell FxTarget;   // v0.5.2 QebFxBus (transient, presentation only)
    }
    public sealed class LawOutcome
    {
        public bool Committed; public string Reason, Message; public int Cooldown = -1;
        public ApexShape Shape; public readonly List<GameObject> Hit = new List<GameObject>();
        public static LawOutcome Reject(string reason) { return new LawOutcome { Reason = reason }; }
    }
}

namespace XRL.World.Parts.Mutation
{
    // v0.6.1.5: game 2.0.213 added XRL.Catalog, which name lookup from this namespace finds before the imported
    // QudEvolutionBenchmark.Catalog; the alias keeps the mod's catalogue (valid on 2.0.211 too).
    using Catalog = QudEvolutionBenchmark.Catalog;
    // v0.4.0 law organ: one data-driven class for every new ascension, new-primary and
    // heritage organ. Five native handles (signature, support, Domain, ultimate, passive
    // toggle) unlock by the catalog ladder. Stage is resolved from the CURRENT form, not
    // the global rank alone: an organ never powers a route its owner no longer walks.
    // v0.5.0 (K2): circular sovereign Domains (DL-07), world policy per slot (DL-05), one per-caster beat ledger
    // (K-07), allocation-free beat/passive/interaction paths (R8 4.4). Serialized field layout is unchanged.
    // v0.5.0 M4b (K-5): a catalog row with a Mechanic attribute (LawTechnique.Mech, new lineages only) dispatches
    // signature/support casts to QebMechanics and adds mechanic riders to Domain beats and ultimate fronts.
    // Quiescent/Cancel/Sync are virtual for QebMechOrgan; Stage asks ProfileFreeStage when there is no profile.
    [Serializable]
    public abstract class QebLawOrgan : BaseMutation, IQebTechniqueOrgan, IQebNpcOrgan
    {
        public abstract string ProfileKey { get; }
        public Guid SignatureID = Guid.Empty, SupportID = Guid.Empty, DomainAbilityID = Guid.Empty, UltimateID = Guid.Empty;
        public int SchemaVersion = 1;
        public const string PassiveProperty = "QebLawPassive";
        public const int MaxTokens = 3, MaxMarks = 3, MarkTable = QebDomain.MarkCap;
        [NonSerialized] public LawField Field;
        [NonSerialized] public LawWindup Windup;
        [NonSerialized] int serial, passiveWarm, tokenBeat = -1;
        [NonSerialized] bool active, primed, passiveSuspended;
        [NonSerialized] string passiveZone, passiveLabel;
        [NonSerialized] QebTargets<int> marks;   // no world-wide ID search, no ID strings
        [NonSerialized] List<string> tokens;
        [NonSerialized] Dictionary<Guid, int> ancestryCooldowns;
        [NonSerialized] public int PassivePulses, LastPassiveHits, AncestryPrimes, TokensGained, TokensSpent;
        // v0.5.0 transient caches (safe to lose on load): profile, passive handle, passive aura and its census.
        [NonSerialized] LawProfile profile;
        [NonSerialized] Guid passiveGuid;
        [NonSerialized] int passiveSource;
        [NonSerialized] ApexShape passiveAura;
        [NonSerialized] Cell passiveCenter;
        [NonSerialized] List<GameObject> passiveCensus, passiveHit, cited;
        [NonSerialized] ApexShape frontScratch;                  // review-kernel-fix F6: ResolveFront scratch
        [NonSerialized] List<GameObject> frontHit, frontAffected;
        // v0.5.2 QebFxBus (transient, presentation only): passive-rim overlay token and last announced rim state.
        [NonSerialized] public int FxPassive, FxPassiveSeen;
        [NonSerialized] public Cell FxPassiveAt;
        QebTargets<int> Marks { get { return marks ?? (marks = new QebTargets<int>()); } }
        public List<string> Tokens { get { return tokens ?? (tokens = new List<string>()); } }

        public LawProfile Profile { get { return profile ?? (profile = LawData.Profile(ProfileKey)); } }
#if !VERSION_1_0
        // v0.6.1.5 (game 2.0.213): BaseMutation.SetDisplayName was removed; display names now come from the
        // MutationEntry or an override of GetDisplayName(DisplayNameRequest). The name set in Mutate is cached
        // (never saved) and recomputed from the organ's own data after a load.
        [NonSerialized] string qebDisplayName;
        protected void SetDisplayName(string name) { qebDisplayName = name; }
        protected virtual string QebDynamicDisplayName() { var p = Profile; return p != null ? QebAbilityData.Mutation(p.Organ).GetAttribute("Name") : null; }
        protected override void GetDisplayName(DisplayNameRequest Request)
        {
            string name = qebDisplayName;
            if (string.IsNullOrEmpty(name)) { try { name = qebDisplayName = QebDynamicDisplayName(); } catch (Exception) { name = null; } }
            if (Request.Base && !string.IsNullOrEmpty(name)) { Request.Builder.Append(name); Request.Base = false; }
            base.GetDisplayName(Request);
        }
#endif
        public bool Taotie { get { var p = Profile; return p != null && p.Lineage == "taotie"; } }
        // Current-owner/profile validation. Ascension and heritage organs act only on their
        // own path; a new-primary organ whose owner forked into Holy/Demonic keeps its
        // Stage-1 techniques (signature) and never unlocks later primary techniques.
        public int Stage
        {
            get
            {
                var o = ParentObject; var p = Profile; if (o == null) return 0;
                if (p == null) return ProfileFreeStage(o);   // M4b: 0 for every QebLawOrgan; QebMechOrgan starter rows read QebRank
                var evo = o.GetPart<QebEvolutionPart>(); if (evo == null) return QebNpcCombat.LawStage(o, p.Id, p.Kind == "primary");   // v0.6.3: wild NPC stage provider
                int rank = o.GetIntProperty("QebRank"); string path = evo.CurrentPath;
                if (path == p.Id) return rank;
                if (p.Kind == "primary" && evo.CurrentAncestry == p.Id) return Math.Min(rank, 1);
                return 0;
            }
        }
        // The organ of o that carries this technique (null when it is gone): the stage and mastery an effect of o works with now.
        internal static QebLawOrgan Holding(GameObject o, string techId)
        {
            var m = o == null ? null : o.GetPart<Mutations>(); if (m == null || techId == null) return null;
            foreach (var x in m.MutationList) { var l = x as QebLawOrgan; if (l != null && l.Profile != null) foreach (var t in l.Profile.Techniques) if (t.Id == techId) return l; }
            return null;
        }
        // v0.5.0: E is the effective mastery (QebMastery.Effective, DL-03). G keeps the v0.4 additive term
        // min(4, E - 1) as the floor; the C-02 family curves (QebScale, SCALING.md) multiply on top of it, so E keeps
        // mattering past the old saturation at rank 5.
        public int E { get { return Math.Max(1, QebMastery.Effective(this)); } }
        public int G { get { return Math.Min(4, Math.Max(0, E - 1)); } }
        Guid Handle(int i) { return i == 0 ? SignatureID : i == 1 ? SupportID : i == 2 ? DomainAbilityID : UltimateID; }
        void SetHandle(int i, Guid g) { if (i == 0) SignatureID = g; else if (i == 1) SupportID = g; else if (i == 2) DomainAbilityID = g; else UltimateID = g; }
        public Guid HandleFor(string slot) { return Handle("spdu".IndexOf(slot)); }
        // M4b: Quiescent/Cancel/Sync are virtual so the data-driven QebMechOrgan can extend them (evo-guard, starter rows).
        public virtual bool Quiescent { get { return Field == null && Windup == null; } }
        protected virtual int ProfileFreeStage(GameObject owner) { return 0; }
        public bool HasPresentation { get { return Field != null || Windup != null || PassiveShown; } }
        // Contract radii (ARCHITECTURE 2.5): passive aura at stage 5, ultimate reach.
        public int PassiveRadius { get { var p = Profile; return Math.Max(QebDomain.PassiveRadius, p == null ? 0 : p.PassiveReach); } }
        static int UltimateReach(LawProfile p, bool assisted) { return assisted ? Math.Max(p.AssistReach, QebDomain.AssistedUltimateRadius) : Math.Max(p.UltReach, QebDomain.SoloUltimateRadius); }

        // ---------------- descriptions ----------------
        public override string GetDescription() { return Describe(Profile, Stage, ParentObject == null ? 0 : E); }
        public override string GetLevelText(int level)
        {
            int s = Stage, e = Math.Max(1, QebMastery.EffectiveAt(this, level, s)), g = Math.Min(4, e - 1);
            return "Rank " + level + " (effective mastery " + e + ", stage " + s + "): signature +" + g + " then x" + QebScale.SignaturePct(s, e) + "%, +" + QebScale.TargetBonus(e) + " targets, " + (Profile != null && Profile.Techniques[0].Mech != null ? "" : "+" + QebScale.ReachBonus(e) + " reach, ") + "+" + QebScale.PenBonus(e) + " penetration; support ward +" + 2 * g + " then x" + QebScale.WardPct(s, e) + "%; Domain beats +" + g + " then x" + QebScale.DomainPct(e) + "%, +" + QebScale.DomainBeats(e) + " beats, save DC +" + QebScale.DcBonus(e) + "; ultimate +" + 2 * g + " then x" + QebScale.UltimatePct(e) + "%; riders x" + QebScale.SeverityPct(s, e) + "% severity. Cooldowns and Domain geometry stay form-based.";
        }
        // e: the effective rank of the creature described; 0 = nobody's organ yet (a preview), base values.
        public static string Describe(LawProfile p, int stage, int e = 0)
        {
            if (p == null) return "Cultivation law organ.";
            var lines = new List<string>();
            string kind = p.Kind == "ascension" ? p.Alignment + " ascension law" : p.Kind == "heritage" ? "opt-in heritage law" : "primary branch law";
            lines.Add(p.Name + " - " + kind + " (" + p.Primitive + " pattern, " + p.Damage.ToLower() + " damage, " + p.Save + " save" + (p.Grounded ? ", grounded" : "") + ").");
            lines.Add("Law: " + p.Law + ".");
            foreach (var t in p.Techniques)
                lines.Add((stage >= t.Unlock ? "[unlocked] " : "[stage " + t.Unlock + "] ") + t.Name + " - " + Summary(p, t, stage, e));
            if (p.Ancestry != "") lines.Add("Ancestry: " + p.Ancestry + ".");
            lines.Add("Counterplay: " + p.Counterplay + ".");
            return string.Join("\n", lines);
        }
        static string Policy(QebPolicy policy, int terrain)
        {
            return QebDomain.PolicyName(policy) + (terrain > 0 ? ", terrain tier " + terrain : "");
        }
        static string Summary(LawProfile p, LawTechnique t, int stage, int e)
        {
            // M4b K-5: mechanic rows (new lineages only). Signature/support resolve through QebMechanics; Domain,
            // ultimate and passive keep the law kernel and add the mechanic riders to every beat/front.
            if (t.MechError != null) return "(this technique is disabled: " + t.MechError + ")";
            if (t.Mech != null && (t.Slot == "s" || t.Slot == "p")) return QebMechanics.Describe(t.Mech, stage, e);
            if (t.Mech != null && t.Slot != "toggle") return SummaryCore(p, t, stage, e) + " Law riders each " + (t.Slot == "d" ? "beat" : "front") + ": " + t.Mechanic + "." + (QebAbilityText.Ticks(t.Mech, stage, e) == "" ? "" : " " + QebAbilityText.Ticks(t.Mech, stage, e));
            return SummaryCore(p, t, stage, e);
        }
        static string SummaryCore(LawProfile p, LawTechnique t, int stage, int e)
        {
            int s = Math.Max(2, Math.Min(5, stage));
            switch (t.Slot)
            {
                case "s": return "reach " + t.ByStage(t.Reach, s) + ", up to " + t.ByStage(t.Caps, s) + " creatures (" + Policy(p.Policy[0], 0) + "), " + t.ByStage(t.Low, s) + "-" + t.ByStage(t.High, s) + " " + p.Damage.ToLower() + (p.Holy ? "; marks judgment" : p.Demonic ? "; writes a debt" : "") + ". Energy " + t.Energy + ", cooldown " + t.Cooldown + ".";
                case "p": return "ward " + t.ByStage(t.Pool, s) + " (" + p.Ward + ")" + (t.ByStage(t.Step, s) > 0 ? ", checked step up to " + t.ByStage(t.Step, s) : "") + (p.Holy ? "; shares half with one adjacent ally" : p.Demonic ? "; brands one adjacent foe" : "") + ". Cooldown " + t.Cooldown + ".";
                case "d":
                    var d = p.DomainAt(stage, stage >= t.Unlock ? Math.Max(1, e) : 1); int radius = d.Radius, beats = d.Beats;   // v0.9.4: the numbers of the cast itself
                    return "sovereign disc of radius " + radius + " centred on you (" + QebDomain.DiscArea(radius) + " cells; " + (p.Follow ? "it moves with you" : "anchored where you cast it") + (p.Pierce ? "; its law passes through walls" : "; creatures need line of sight from its centre") + "): " + p.Primitive + " pattern roles inside, base ground everywhere else (no safe cells). " + beats + " beats, every creature in it each beat (" + Policy(p.Policy[2], p.Terrain[2]) + "), " + d.Low + "-" + d.High + " per beat (base ground " + QebDomain.BodyPercent + "%), save DC " + d.DC + ". Stage 4 adds the second role; stage 5 manifests Enhanced (radius " + QebDomain.EnhancedRadius + "). Cooldown " + string.Join("/", t.DomainCooldown) + ".";
                case "u": return "three announced fronts over the whole circle of radius " + UltimateReach(p, false) + " around you, on everyone there (" + (FoesOnly(p) ? "foes only; friends and bystanders are spared" : Policy(p.Policy[3], p.Terrain[3])) + (p.Pierce ? "; through walls" : "; line of sight from you") + "), " + p.UltLow * Blows(t) + "-" + p.UltHigh * Blows(t) + Terms(t) + "; drawing a live Domain (consumed once): radius " + UltimateReach(p, true) + " and the whole ground of the Domain, +" + p.AssistLow * Blows(t) + "-" + p.AssistHigh * Blows(t) + ". Each creature is struck once. Cooldown " + t.Cooldown + " / " + t.AssistCooldown + " assisted.";
                default: return "passive Domain toggle, OFF by default: every " + p.PassiveInterval + " turns every hostile creature (" + Policy(p.Policy[4], 0) + ") within a radius-" + Math.Max(QebDomain.PassiveRadius, p.PassiveReach) + " disc that follows you take " + p.PassiveLow + "-" + p.PassiveHigh + ". Suspended while a Domain or ultimate is active.";
            }
        }

        // ---------------- native lifecycle ----------------
        public override void Register(GameObject Object, IEventRegistrar Registrar)
        {
            var p = Profile; if (p != null) for (int i = 0; i < 5; i++) Registrar.Register(p.Command(i));
            base.Register(Object, Registrar);
        }
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == CommandEvent.ID || ID == EndTurnEvent.ID || ID == TookDamageEvent.ID || ID == BeforeTookDamageEvent.ID || ID == AfterGameLoadedEvent.ID || ID == BeforeAbilityManagerOpenEvent.ID || base.WantEvent(ID, cascade);
        }
        public override bool Mutate(GameObject GO, int Level = 1)
        {
            var p = Profile; if (p != null) SetDisplayName(QebAbilityData.Mutation(p.Organ).GetAttribute("Name"));   // M4b: QebMechOrgan starter rows have no profile
            bool result = base.Mutate(GO, Level); Sync(GO, true); return result;
        }
        public override bool Unmutate(GameObject GO)
        {
            Cancel("organ removed");
            for (int i = 0; i < 4; i++) { var id = Handle(i); if (id != Guid.Empty) RemoveMyActivatedAbility(ref id, GO); SetHandle(i, Guid.Empty); }
            RemovePassive(GO);
            return base.Unmutate(GO);
        }
        public override void ObjectLoaded() { base.ObjectLoaded(); ResetTransient(); }
        void ResetTransient()
        {
            Field = null; Windup = null; active = false; primed = false; passiveWarm = 0; passiveSuspended = false; passiveZone = null; passiveLabel = null;
            marks = null; tokens = null; ancestryCooldowns = null; tokenBeat = -1; passiveGuid = Guid.Empty; passiveAura = null; passiveCenter = null; QebLawVisuals.Forget(this);
        }
        public override bool HandleEvent(AfterGameLoadedEvent E) { ResetTransient(); Sync(ParentObject, true); return base.HandleEvent(E); }
        public override bool HandleEvent(CommandEvent E) { int i = SlotOf(E.Command); if (i >= 0) { Run(i); return false; } return base.HandleEvent(E); }
        public override bool FireEvent(Event E) { int i = SlotOf(E.ID); if (i >= 0) { Run(i); return false; } return base.FireEvent(E); }
        int SlotOf(string cmd) { var p = Profile; if (p == null || cmd == null) return -1; for (int i = 0; i < 5; i++) if (cmd == p.Command(i)) return i; return -1; }
        void Run(int i) { if (i == 4) TogglePassive(); else Activate(i, null); }

        // Idempotent grant/removal for the current stage; retained GUIDs and cooldowns untouched.
        public virtual void Sync(GameObject owner, bool settle)
        {
            owner = owner ?? ParentObject; var p = Profile; if (owner == null || p == null) return;
            int stage = Stage, e = E; var abilities = owner.GetPart<ActivatedAbilities>();
            for (int i = 0; i < 4; i++)
            {
                var t = p.Techniques[i]; var id = Handle(i);
                if (stage >= t.Unlock)
                {
                    if (id == Guid.Empty || owner.GetActivatedAbility(id) == null)
                    {
                        id = AddMyActivatedAbility(t.Name, p.Command(i), "Monster Evolution", Description: LawText(p, t, stage, e), Icon: "*", AffectedByWillpower: false, TickPerTurn: true, AIDisable: true, who: owner, UITileDefault: ConsoleLib.Console.Renderable.UITile(t.Icon));
                        SetHandle(i, id);
                        if (settle && id != Guid.Empty) CooldownMyActivatedAbility(id, Math.Min(10, t.Cooldown), owner);
                    }
                }
                else if (id != Guid.Empty) { RemoveMyActivatedAbility(ref id, owner); SetHandle(i, Guid.Empty); }
                var kept = Handle(i) == Guid.Empty ? null : owner.GetActivatedAbility(Handle(i));
                if (kept != null) kept.Description = LawText(p, t, stage, e);
                if (abilities != null && abilities.AbilityByGuid != null)
                {
                    string cmd = p.Command(i); var keep = Handle(i);
                    foreach (var stray in abilities.AbilityByGuid.Where(x => x.Value != null && x.Value.Command == cmd && x.Key != keep).Select(x => x.Key).ToList()) { var g = stray; RemoveMyActivatedAbility(ref g, owner); }
                }
            }
            SyncPassive(owner, stage);
        }
        // v0.9.4: the stored ability descriptions carry the numbers of the present stage and effective rank. They are
        // written again when either changes (looked at once per turn of the player) and before the Abilities screen opens.
        [NonSerialized] int textBasis;   // 0 = not looked at yet
        protected void RefreshTexts(GameObject owner, bool force)
        {
            if (owner == null) return; int stage = Stage, e = E, now = 100 * stage + e; if (!force && now == textBasis) return;
            textBasis = now; WriteTexts(owner, stage, e);
        }
        protected virtual void WriteTexts(GameObject owner, int stage, int e)
        {
            var p = Profile; if (p == null) return;
            for (int i = 0; i < 4; i++)
            {
                var id = Handle(i); var entry = id == Guid.Empty ? null : owner.GetActivatedAbility(id);
                if (entry != null) entry.Description = LawText(p, p.Techniques[i], stage, e);
            }
        }
        protected virtual string LawText(LawProfile p, LawTechnique t, int stage, int e) { return Summary(p, t, stage, e); }
        public override bool HandleEvent(BeforeAbilityManagerOpenEvent E) { RefreshTexts(ParentObject, true); return base.HandleEvent(E); }
        public int HandleCount() { int n = 0; for (int i = 0; i < 4; i++) if (Handle(i) != Guid.Empty && ParentObject.GetActivatedAbility(Handle(i)) != null) n++; return n + (PassiveEntry() != null ? 1 : 0); }

        // ---------------- passive toggle (OFF by default) ----------------
        // The handle is found by command (no saved field may be added) and cached transiently: no closure and no
        // dictionary scan per turn once found (R8 H14).
        public ActivatedAbilityEntry PassiveEntry(GameObject owner = null)
        {
            owner = owner ?? ParentObject; var p = Profile; if (owner == null || p == null) return null;
            string cmd = p.Command(4);
            if (passiveGuid != Guid.Empty)
            {
                var e = owner.GetActivatedAbility(passiveGuid);
                if (e != null && e.Command == cmd) return e;
                passiveGuid = Guid.Empty;
            }
            var aa = owner.GetPart<ActivatedAbilities>(); if (aa == null || aa.AbilityByGuid == null) return null;
            foreach (var kv in aa.AbilityByGuid) if (kv.Value != null && kv.Value.Command == cmd) { passiveGuid = kv.Key; return kv.Value; }
            return null;
        }
        // Per-organ preference key: a fork to another organ never inherits the toggle.
        // m5-fix (native probe D3): starter-mode QebMechOrgan rows have no profile; PrefKey is then null and every
        // passive read reports OFF instead of throwing.
        string PrefKey { get { var p = Profile; return p == null ? null : p.PassiveKey ?? (p.PassiveKey = PassiveProperty + "." + p.Key); } }
        public bool PassivePreferred { get { var k = PrefKey; return ParentObject != null && k != null && ParentObject.GetIntProperty(k) == 1; } }
        public bool PassiveEligible
        {
            get { var o = ParentObject; var p = Profile; return o != null && p != null && PassivePreferred && Stage >= p.Techniques[4].Unlock && o.IsPlayer() && ApexCombat.Alive(o) && !o.CurrentCell.ParentZone.IsWorldMap() && PassiveEntry(o) != null; }
        }
        public bool PassiveShown { get { return Field == null && Windup == null && !passiveSuspended && PassiveEligible; } }
        public string PassiveState { get { return !PassivePreferred ? "OFF" : (Field != null || Windup != null || passiveSuspended) ? "SUSPENDED" : "ON"; } }
        void SyncPassive(GameObject owner, int stage)
        {
            var p = Profile; var aa = owner.GetPart<ActivatedAbilities>(); string cmd = p.Command(4);
            var existing = aa == null || aa.AbilityByGuid == null ? new List<Guid>() : aa.AbilityByGuid.Where(x => x.Value != null && x.Value.Command == cmd).Select(x => x.Key).ToList();
            if (stage < p.Techniques[4].Unlock) { RemovePassive(owner); return; }
            bool on = owner.GetIntProperty(PrefKey) == 1;
            Guid keep = existing.Count > 0 ? existing[0] : Guid.Empty;
            foreach (var extra in existing.Skip(1).ToList()) { var g = extra; RemoveMyActivatedAbility(ref g, owner); }
            var t = p.Techniques[4];
            if (keep == Guid.Empty)
                keep = AddMyActivatedAbility(t.Name + " [" + (on ? "ON" : "OFF") + "]", cmd, "Monster Evolution", Description: LawText(p, t, stage, 0), Icon: "*", Toggleable: true, DefaultToggleState: on,
                    AffectedByWillpower: false, TickPerTurn: false, AIDisable: true, who: owner, UITileDefault: ConsoleLib.Console.Renderable.UITile(t.Icon, 'K', 'y'), UITileToggleOn: ConsoleLib.Console.Renderable.UITile(t.Icon, 'Y', 'W'));
            if (keep == Guid.Empty) return;
            passiveGuid = keep;
            var entry = owner.GetActivatedAbility(keep);
            if (entry != null) { entry.Description = LawText(p, t, stage, 0); if (entry.ToggleState != on) ToggleMyActivatedAbility(keep, owner, Silent: true, SetState: on); }
            passiveLabel = null; UpdatePassiveLabel(owner);
        }
        void RemovePassive(GameObject owner)
        {
            var p = Profile; if (owner == null || p == null) return;
            var aa = owner.GetPart<ActivatedAbilities>(); string cmd = p.Command(4);
            if (aa != null && aa.AbilityByGuid != null)
                foreach (var g0 in aa.AbilityByGuid.Where(x => x.Value != null && x.Value.Command == cmd).Select(x => x.Key).ToList()) { var g = g0; RemoveMyActivatedAbility(ref g, owner); }
            if (owner.GetIntProperty(PrefKey) != 0) owner.RemoveIntProperty(PrefKey);
            passiveWarm = 0; passiveSuspended = false; passiveZone = null; passiveGuid = Guid.Empty; passiveAura = null; passiveCenter = null;
            if (QebFxBus.Active) QebFxEmit.LawPassive(this, false);   // H08: a shown rim is announced hidden
        }
        void UpdatePassiveLabel(GameObject owner)
        {
            var p = Profile; if (p == null || (passiveGuid == Guid.Empty && passiveLabel == null && Stage < p.Techniques[4].Unlock)) return;
            var e = PassiveEntry(owner); if (e == null) return; string state = PassiveState; if ((object)state == passiveLabel) return;
            passiveLabel = state; SetMyActivatedAbilityDisplayName(e.ID, p.Techniques[4].Name + " [" + state + "]", owner);
        }
        public bool TogglePassive()
        {
            var owner = ParentObject; var p = Profile; if (owner == null || p == null) return false;
            var e = PassiveEntry(owner);
            if (Stage < p.Techniques[4].Unlock || e == null) { ApexCombat.Note(owner, p.Techniques[4].Name + " awakens only at the fifth stage."); return false; }
            bool on = !PassivePreferred;
            if (on) owner.SetIntProperty(PrefKey, 1); else owner.RemoveIntProperty(PrefKey);
            ToggleMyActivatedAbility(e.ID, owner, Silent: true, SetState: on);
            passiveWarm = 0; passiveZone = null; passiveSuspended = Field != null || Windup != null;
            UpdatePassiveLabel(owner);
            ApexCombat.Note(owner, p.Techniques[4].Name + " is now " + PassiveState + ".");
            if (on) QebLawVisuals.Track(this); else QebLawVisuals.Forget(this);
            if (QebFxBus.Active) QebFxEmit.LawPassive(this, true);
            return true;
        }
        // Passive territory: a Body-filled disc of PassiveRadius that always follows the caster. One cached shape
        // per organ, re-centred in place only when the caster moves (R8 H15: the overlay calls this every frame).
        public ApexShape PassiveAura()
        {
            var o = ParentObject; var p = Profile; var c = o == null ? null : o.CurrentCell; if (c == null || p == null) return null;
            int r = PassiveRadius;
            if (passiveAura == null || passiveAura.Zone != c.ParentZone) { passiveAura = ApexShape.Disc(c, r, p.Pierce); passiveCenter = null; }
            if (passiveCenter != c) { passiveAura.Reset(c, r); QebDomain.Fill(passiveAura); passiveCenter = c; }
            return passiveAura;
        }
        void PassiveTick(bool wasActive)
        {
            var owner = ParentObject; var p = Profile; if (owner == null || p == null) return;
            UpdatePassiveLabel(owner);
            if (!PassiveEligible) { passiveWarm = 0; passiveSuspended = false; passiveZone = null; return; }
            if (wasActive || Field != null || Windup != null) { passiveWarm = 0; passiveSuspended = true; return; }
            if (passiveSuspended) { passiveSuspended = false; passiveWarm = 0; UpdatePassiveLabel(owner); QebLawVisuals.Track(this); }
            string zone = owner.CurrentCell.ParentZone.ZoneID;
            if (passiveZone != zone) { passiveZone = zone; passiveWarm = 0; QebLawVisuals.Track(this); return; }
            if (++passiveWarm < p.PassiveInterval) return;
            passiveWarm = 0;
            var aura = PassiveAura(); if (aura == null) return;
            var census = passiveCensus ?? (passiveCensus = new List<GameObject>(32));
            var hit = passiveHit ?? (passiveHit = new List<GameObject>(8)); hit.Clear();
            QebDomain.Census(aura, 0, census);
            if (passiveSource == 0) passiveSource = QebDomainLedger.NewSource();
            int e = E, cap = QebDomain.NoLimit, n = 0;
            var b = QebDomain.BeatBudget(QebDomain.PassiveTargets); QebDomain.Room(ref b, census.Count); var policy = p.Policy[4];
            // review-kernel-fix F1: the unaimed passive admits hostile creatures only, whatever PassivePolicy says.
            var targets = QebDomain.Targets(owner, aura, census, cap, policy, ApexShape.AnyRole, QebDomainLedger.For(owner), passiveSource, hostileOnly: true);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (!LawCombat.Eligible(p, t, false)) continue;
                int dealt = ApexCombat.Strike(owner, t, p.Damage, ApexCombat.Roll(p.PassiveLow, p.PassiveHigh) + QebScale.PassiveBonus(e), 4 + QebScale.DomainPen(e), p.Techniques[4].Name, policy, ref b);
                if (dealt > 0) { n++; hit.Add(t); Rider(t, 1); }
            }
            LastPassiveHits = n; PassivePulses++;
            QebSafeFx.Post("law.passive", () => { if (hit.Count > 0 && (!QebFxBus.Active || (QebFxEmit.LawPulse(this, hit) & QebFxTake.PassiveParticles) == 0)) QebLawVisuals.Pulse(this, hit); });
        }

        // ---------------- alignment state (bounded, transient) ----------------
        // Holy: judgment marks (sentence on Domain beats). Demonic: debts (rupture on
        // Domain beats/ultimate). Primary: no mark table; the law's verbs act directly.
        public int MarkOf(GameObject o) { int v; return o != null && marks != null && marks.TryGetValue(o, out v) ? v : 0; }
        void AddMark(GameObject o, int n)
        {
            var p = Profile; if (p == null || p.Alignment == "Primary" || !ApexCombat.Alive(o) || n <= 0) return;
            var m = Marks;
            if (!m.ContainsKey(o) && m.Count >= MarkTable)
            {
                // Table full: forget marks on targets that died or left this zone (bounded, only when full).
                var zone = ParentObject == null ? null : ParentObject.CurrentZone; var drop = Lease();
                foreach (var k in m.Keys) if (!ApexCombat.Alive(k) || k.CurrentZone != zone || !m.ContainsKey(k)) drop.Add(k);
                for (int i = 0; i < drop.Count; i++) m.Remove(drop[i]);
                if (m.Count >= MarkTable) return;
            }
            m[o] = Math.Min(MaxMarks, MarkOf(o) + n);
        }
        int Spend(GameObject o) { int v = MarkOf(o); if (v > 0) marks.Remove(o); return v; }
        // M4b: the library `mark` verb on a law organ writes this organ's alignment table (spent by its Domain beats and
        // ultimate). False when the profile keeps no table (Primary alignment): the caller uses QebMechanics.MarkAdd.
        public bool MechMark(GameObject o, int n)
        {
            var p = Profile; if (p == null || p.Alignment == "Primary" || n <= 0 || !ApexCombat.Alive(o)) return false;
            AddMark(o, n); return MarkOf(o) > 0;
        }
        static List<GameObject> Lease() { return QebDomain.Lease(); }
        // Single rider after a damaging hit: alignment mark, then (stage >= 3) control save.
        void Rider(GameObject t, int marks, bool control = false, int dcBonus = 0)
        {
            var p = Profile; if (!ApexCombat.Alive(t)) return;
            if (p.Alignment != "Primary") AddMark(t, marks);
            if (control) LawCombat.Control(ParentObject, t, p, Math.Max(3, Stage), p.Name, dcBonus + (p.Has("seal") ? 1 : 0) + QebScale.DcBonus(E));
        }
        // Verb displacement: at most one checked step, never for flying/important foes.
        bool Displace(GameObject t, Cell from)
        {
            var p = Profile; if (!LawCombat.Eligible(p, t, true) || from == null || t.CurrentCell == null) return false;
            string dir = p.Has("push") ? ApexCombat.Toward(from, t.CurrentCell) : p.Has("pull") && ApexGeo.Dist(from, t.CurrentCell) > 1 ? ApexCombat.Toward(t.CurrentCell, from) : null;
            return dir != null && ApexCombat.Shove(ParentObject, t, dir, 400);
        }

        // ---------------- Taotie typed tokens ----------------
        // An eligible incoming hostile packet yields at most one type token per owner beat
        // (cap 3, transient). A token is only a category selector for FIXED Taotie outputs:
        // it never copies a stat, mutation, ability or enemy technique.
        // Lineage laws: remember hostile packets against the owner while a Domain stands. Recorded
        // before damage resolves so that a packet fully absorbed by a ward still counts as an attack.
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            var o = ParentObject; var f = Field;
            if (f != null && o != null && E.Damage != null && E.Damage.Amount > 0 && E.Actor != null && E.Actor != o && ApexCombat.Hostile(o, E.Actor) && E.Actor.CurrentCell != null)
            {
                var tr = TrackOf(f, E.Actor);
                if (tr != null) { if (tr.Seen == 0) tr.Seen = 1; tr.Attacked++; tr.AttackRole = f.Shape.Role(E.Actor.CurrentCell); tr.AttackedWarded = tr.AttackedWarded || o.HasEffect<XRL.World.Effects.QebApexWard>(); }
            }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(TookDamageEvent E)
        {
            var o = ParentObject;
            if (Taotie && Stage >= 2 && E.Damage != null && E.Damage.Amount > 0 && E.Actor != null && E.Actor != o && ApexCombat.Hostile(o, E.Actor) && tokenBeat != serial && Tokens.Count < MaxTokens)
            {
                string family = LawCombat.TokenFamily(E.Damage);
                if (family != null) { Tokens.Add(family); tokenBeat = serial; TokensGained++; if (o.IsPlayer()) ApexCombat.Note(o, Profile.Name + " captures a " + family.ToLower() + " token (" + Tokens.Count + "/" + MaxTokens + ")."); }
            }
            var f = Field; var p = Profile;
            // Echo verb: the first hostile hit per beat while a Domain stands answers once. v0.5.0: the echo now
            // spends the Domain's beat budget and hit ledger (R8 3.4 gap 4) and claims the caster ledger.
            if (f != null && p != null && p.Has("echo") && E.Actor != null && E.Actor != o && ApexCombat.Alive(E.Actor) && ApexCombat.Hostile(o, E.Actor) && InDomain(f, E.Actor) && f.First(QebDomain.KEcho, null, f.Beat) && Budget(f, E.Actor))
            {
                var scope = QebScale.Enter(Stage, this.E);   // C-02: a Mental echo uses this organ's stage and mastery
                try { ApexCombat.Strike(o, E.Actor, p.Damage, ApexCombat.Roll(f.Low, f.High) / 2, 4 + f.Tier + QebScale.DomainPen(this.E), f.Name, QebPolicy.Discriminating, ref f.Budget); }
                finally { QebScale.Exit(scope); }
            }
            return base.HandleEvent(E);
        }
        string TakeToken(bool distinctFirst = false)
        {
            if (Tokens.Count == 0) return null; QebCast.Effect(); string t = Tokens[0]; Tokens.RemoveAt(0); TokensSpent++; return t;
        }

        // ---------------- ancestry priming ----------------
        // Using the inherited Stage-1 technique (cooldown rises from zero) primes the law's
        // ancestry interaction once: the next signature or Domain beat applies it.
        IEnumerable<string> AncestorCommands()
        {
            var p = Profile; if (p == null) yield break;
            string organ = null;
            if (p.Kind == "heritage") organ = "qeb.m." + p.Key;
            else if (p.Kind == "ascension")
            {
                var form = Catalog.Root.Element("forms").Elements("form").FirstOrDefault(f => Catalog.S(f, "Path") == p.Id && Catalog.S(f, "Rank") == "2");
                var edge = form == null ? null : Catalog.Edge(Catalog.S(form, "Id"));
                organ = edge == null ? null : Catalog.S(edge, "OrganId");
            }
            if (string.IsNullOrEmpty(organ)) yield break;
            var d = QebAbilityData.Mutation(organ);
            string kind = d.GetAttribute("Kind"), ability = d.GetAttribute("Ability");
            if (kind == "cultivation") yield return "qeb.cmd.apex." + d.GetAttribute("Lineage") + ".s";
            else if (kind == "law") { var ap = LawData.ForOrgan(organ); if (ap != null) yield return ap.Command(0); }
            else if (ability != "" && ability != "none") yield return "qeb.cmd." + ability.Substring(6);
        }
        [NonSerialized] List<string> ancestorCache;
        void WatchAncestry()
        {
            var o = ParentObject; var aa = o == null ? null : o.GetPart<ActivatedAbilities>(); if (aa == null || aa.AbilityByGuid == null || Stage < 2) return;
            if (ancestorCache == null) ancestorCache = AncestorCommands().ToList();   // once per load
            if (ancestorCache.Count == 0) return;
            if (ancestryCooldowns == null) ancestryCooldowns = new Dictionary<Guid, int>();
            foreach (var kv in aa.AbilityByGuid)
            {
                if (kv.Value == null || !ancestorCache.Contains(kv.Value.Command)) continue;
                int prior; bool known = ancestryCooldowns.TryGetValue(kv.Key, out prior);
                int now = kv.Value.Cooldown;
                if (known && now > prior && !primed) { primed = true; AncestryPrimes++; if (o.IsPlayer()) ApexCombat.Note(o, "Your inherited technique stirs " + Profile.Name + ": the next law strike carries its ancestry."); }
                ancestryCooldowns[kv.Key] = now;
            }
        }
        // Apply the primed ancestry interaction to one target (bounded: one bonus packet rider).
        int ConsumeAncestry(GameObject t)
        {
            if (!primed || !ApexCombat.Alive(t)) return 0;
            primed = false; var p = Profile;
            if (p.AncestryVerbs.Contains("push") || p.AncestryVerbs.Contains("pull")) Displace(t, ParentObject.CurrentCell);
            if (p.AncestryVerbs.Contains("seal")) LawCombat.Control(ParentObject, t, p, Math.Max(3, Stage), p.Name, 1 + QebScale.DcBonus(E));
            AddMark(t, 1);
            return 3;
        }

        // ---------------- v0.6.3 NPC entry points (QebNpcCombat only; the player never calls these) ----------------
        public bool NpcBusy { get { return Field != null || Windup != null; } }
        public bool NpcUsable(int slot)
        {
            var o = ParentObject; var p = Profile; if (o == null || p == null || o.IsPlayer() || slot < 0 || slot > 3 || active) return false;
            var id = Handle(slot);
            return id != Guid.Empty && Stage >= p.Techniques[slot].Unlock && p.Techniques[slot].MechError == null && IsMyActivatedAbilityUsable(id, o);
        }
        public int NpcReach(int slot)
        {
            var p = Profile; int stage = Stage;
            if (slot == 0) return SignatureReach;
            if (slot == 2) return QebDomain.Radius(Math.Max(3, Math.Min(5, stage)), stage >= 5);
            if (slot == 3) return UltimateReach(p, UltimateAssisted(ParentObject.CurrentCell));
            return 0;
        }
        public ApexShape NpcShape(int slot, Cell target, out string refusal)
        {
            refusal = null; var o = ParentObject; var origin = o == null ? null : o.CurrentCell;
            if (origin == null || target == null || target.ParentZone != origin.ParentZone) { refusal = "no target"; return null; }
            var p = Profile;
            var mech = slot < 2 ? p.Techniques[slot].Mech : null;
            string aimed = mech == null ? null : mech.Params.Str("npc_aim");   // v0.9.4: "target": only a certain creature will do; "self": the own cell, but it can be refused. Every other support is cast on the own cell unasked
            if (aimed != null)
            {
                var c = QebMechanics.Begin(o, mech, this, Stage, E, QebMechPhase.Cast, slot == 0 ? QebMechFamily.Signature : QebMechFamily.Support);
                try { refusal = QebMechanics.Refusal(c, aimed == "self" ? origin : target); } finally { QebMechanics.End(c); }
                if (refusal != null || aimed == "self") return null;
                var one = new ApexShape(origin.ParentZone, 1); one.Add(target, ApexShape.Main); return one;
            }
            if (slot == 0)
            {
                if (mech != null) { refusal = null; var sh = new ApexShape(origin.ParentZone, 8); ApexGeo.Segment(sh, origin, target, ApexShape.Main); sh.Remove(origin); return sh; }
                refusal = SignatureRefusal(origin, target); return refusal != null ? null : SignatureShape(origin, target);
            }
            if (slot == 3)
            {
                bool assisted = UltimateAssisted(origin); bool enhanced = assisted && Field.Enhanced; int reach = UltimateReach(p, assisted);
                refusal = UltimateRefusal(origin, target, reach); return refusal != null ? null : UltimateShape(origin, target, assisted, enhanced, reach);
            }
            return null;
        }
        public bool NpcCast(int slot, Cell aim, int cooldownPct)
        {
            var actor = ParentObject; if (actor == null || actor.IsPlayer() || aim == null) return false;
            var id = Handle(slot);
            bool ok = Activate(slot, ApexAim.At(aim));
            if (ok && cooldownPct > 100) QebNpcCooldown.Scale(this, id, actor, cooldownPct);
            return ok;
        }
        public void NpcRelease(string reason) { if (Field != null || Windup != null) Cancel(reason); }

        // ---------------- activation ----------------
        public bool Activate(int slot, ApexAim aim)
        {
            var actor = ParentObject; var p = Profile;
            if (active || actor == null || p == null || !ApexCombat.Alive(actor) || slot < 0 || slot > 3) return false;
            var t = p.Techniques[slot]; var id = Handle(slot);
            if (Stage < t.Unlock || id == Guid.Empty || !IsMyActivatedAbilityUsable(id, actor)) return false;
            var evo = actor.GetPart<QebEvolutionPart>(); if (evo != null && evo.Journal != "") return false;
            if (t.MechError != null) { ApexCombat.Note(actor, t.Name + ": this technique is disabled (" + t.MechError + ")."); return false; }
            int due = CooldownOf(slot); active = true;
            var scope = QebScale.Enter(Stage, E);   // C-02 rider/mental scope, restored in finally
            // M4b K-5: a signature/support row with a Mechanic resolves through the library (aim, preview, resolver,
            // riders); Domain and ultimate rows keep the law kernel (their riders run per beat/front). Historical rows
            // have no Mechanic, so mech is always null for them and this method behaves exactly as before.
            var mech = slot < 2 ? t.Mech : null; QebMechContext mc = null; var cast = new QebCast();
            try
            {
                if (mech != null)
                {
                    QebMechanics.Observe(actor);
                    mc = QebMechanics.Begin(actor, mech, this, Stage, E, QebMechPhase.Cast, slot == 0 ? QebMechFamily.Signature : QebMechFamily.Support);
                    if (aim == null) aim = ApexAim.At(QebMechanics.Aim(mc));
                }
                else if (aim == null) aim = Aim(slot);
                if (aim == null || aim.Cell == null) return false;   // cancelled: free
                if (aim.Cell.ParentZone != actor.CurrentCell.ParentZone) { ApexCombat.Note(actor, t.Name + ": choose a point in this zone."); return false; }
                Cell fxFrom = QebFxBus.Active ? actor.CurrentCell : null;   // v0.5.2: pre-cast cell for the effect bus only
                cast.Open();
                var outcome = mech != null ? MechOutcome(mc, t, aim.Cell) : slot == 0 ? Signature(aim.Cell) : slot == 1 ? Support(aim.Cell) : slot == 2 ? CastDomain(aim.Cell) : CastUltimate(aim.Cell);
                if (outcome == null || !outcome.Committed) { if (outcome != null && outcome.Reason != null) ApexCombat.Note(actor, t.Name + ": " + outcome.Reason); return false; }
                cast.Pay(this, actor, id, outcome.Cooldown >= 0 ? outcome.Cooldown : due, t.Energy);
                if (outcome.Message != null) ApexCombat.Note(actor, outcome.Message);
                // v0.5.2: the legacy sequence plays unless a renderer took this cast (H01).
                QebSafeFx.Post("law.cast", () => { if (!QebFxBus.Active || (QebFxEmit.CastLaw(this, t, outcome, fxFrom, aim.Cell, mc) & QebFxTake.TechniqueParticles) == 0) QebLawVisuals.Play(this, t, outcome); });
                return true;
            }
            catch (Exception e) { MetricsManager.LogWarning("QEB law " + t.Id + ": " + e); return cast.Broke(this, actor, id, mc != null && mc.Cooldown >= 0 ? mc.Cooldown : due, t.Energy, t.Name); }
            finally { QebMechanics.End(mc); active = false; QebScale.Exit(scope); }
        }
        // Read before the cast: a drawn ultimate consumes the Domain that decides its cooldown.
        int CooldownOf(int slot)
        {
            var t = Profile.Techniques[slot]; int tier = Math.Max(3, Math.Min(5, Stage)); var o = ParentObject;
            return slot == 2 ? t.DomainCooldown[Math.Max(0, Math.Min(t.DomainCooldown.Length - 1, tier - 3))] : slot == 3 && o.CurrentCell != null && UltimateAssisted(o.CurrentCell) ? t.AssistCooldown : t.Cooldown;
        }
        // M4b K-5: one library cast as a law outcome (refusal = nothing spent; c.Cooldown -1 = catalog cooldown).
        static LawOutcome MechOutcome(QebMechContext c, LawTechnique t, Cell cell)
        {
            if (QebMechanics.Cast(c, cell) < 0) return LawOutcome.Reject(c.Reason ?? "nothing answers the working.");
            var o = new LawOutcome { Committed = true, Shape = c.Shape, Cooldown = c.Cooldown, Message = c.Message ?? (t.Name + ": " + c.Affected + " affected.") };
            o.Hit.AddRange(c.Struck.Count > 0 ? c.Struck : c.Foes.Count > 0 ? c.Foes : c.Friends);
            return o;
        }
        ApexAim Aim(int slot)
        {
            var o = ParentObject; if (!o.IsPlayer()) return null; var p = Profile; var t = p.Techniques[slot]; var c = o.CurrentCell; int s = Math.Max(2, Stage);
            switch (slot)
            {
                // v0.5.0 (K3, DL-08): signature, Domain and ultimate aim through QebAreaPicker, which previews the exact
                // shape from the same builder the cast resolves with; Escape/right click return null (free).
                case 0: return ApexAim.At(QebAreaPicker.Pick(SignaturePreview()));
                case 1:
                    int step = t.ByStage(t.Step, s);
                    if (step <= 0) return ApexAim.At(c);
                    // v0.5.0 (M5-tree-aoe, I-01/I-03): the checked step and the rider ring preview in QebAreaPicker
                    // (SupportShape/SupportRefusal mirror Support() below; Escape/right click return null, free).
                    return ApexAim.At(QebAreaPicker.Pick(SupportPreview()));
                case 2: return ApexAim.At(QebAreaPicker.Pick(DomainPreview()));
                default: return ApexAim.At(QebAreaPicker.Pick(UltimatePreview()));
            }
        }

        // ---------------- shared shape builders (cast AND preview; pure: no RNG, no events, no state) ----------------
        // C-02 (SCALING.md rows 6-7): reach and target cap gain small E bonuses; preview and cast read the same values.
        int SignatureReach { get { var t = Profile.Techniques[0]; return t.ByStage(t.Reach, Math.Max(2, Math.Max(1, Stage))) + QebScale.ReachBonus(E); } }
        int SignatureCap { get { var t = Profile.Techniques[0]; return t.ByStage(t.Caps, Math.Max(2, Math.Max(1, Stage))) + QebScale.TargetBonus(E); } }
        string SignatureRefusal(Cell origin, Cell target)
        {
            int reach = SignatureReach;
            return target == origin || ApexGeo.Dist(origin, target) > reach || !ApexGeo.Clear(origin, target) ? "choose a visible point within " + reach + "." : null;
        }
        ApexShape SignatureShape(Cell origin, Cell target)
        {
            int s = Math.Max(1, Stage), reach = SignatureReach;
            var shape = new ApexShape(origin.ParentZone, 10 + 4 * reach);
            ApexShapes.Build(shape, Profile.Primitive, new LawFrame(origin, ApexGeo.Angle(origin, target), reach), s, 1);
            ApexGeo.Segment(shape, origin, target, ApexShape.Main); shape.Remove(origin);
            return shape;
        }
        string DomainRefusal(Cell anchor, Cell facing)
        {
            if (Field != null) return "a Domain is already manifest.";
            if (Windup != null) return "a technique is gathering.";
            if (ApexGeo.Dist(anchor, facing) > 8) return "choose a facing within 8; the Domain is centred on you.";
            return null;
        }
        double DomainFacing(Cell anchor, Cell facing) { return facing == anchor ? DefaultFacing(ParentObject) : ApexGeo.Angle(anchor, facing); }
        int DomainCap(int stage) { return Profile.DomainAt(stage, 1).Cap; }
        ApexShape DomainDisc(LawFrame frame, int radius, int stage)
        {
            var shape = ApexShape.Disc(frame.O, radius, Profile.Pierce);
            ApexShapes.BuildDisc(shape, Profile.Primitive, frame, stage);
            return shape;
        }
        bool UltimateAssisted(Cell origin) { return Field != null && !Field.Consumed && Field.Zone == origin.ParentZone && ApexGeo.Dist(origin, Field.Anchor) <= QebDomain.Tether(Field.Radius); }
        string UltimateRefusal(Cell origin, Cell target, int reach)
        {
            if (Windup != null) return "a technique is already gathering.";
            return ApexGeo.Dist(origin, target) > reach || !ApexGeo.Clear(origin, target) ? "choose a visible point within " + reach + "." : null;
        }
        static int UltimatePace(bool assisted, bool enhanced) { return !assisted ? QebDomain.SoloUltimateTargets : QebDomain.AssistedUltimateTargets + (enhanced ? QebDomain.EnhancedAssistedExtraTargets : 0); }   // measure of the budgets, no limit of targets
        /// <summary>The ultimate strikes foes only: its text speaks of hostiles and spares friends and bystanders. In a full circle nobody can aim around them.</summary>
        static bool FoesOnly(LawProfile p) { var m = p.Techniques[3].Mech; return m == null || m.Params.Flag("foes_only"); }
        static QebPolicy UltimatePolicy(LawProfile p) { return p.Techniques[3].Mech == null ? QebPolicy.Discriminating : p.Policy[3]; }
        int UltimateRadius(bool assisted) { var m = Profile.Techniques[3].Mech; return UltimateReach(Profile, assisted) + (m != null && m.Params.Has("flying_bonus") && ParentObject.IsFlying ? 2 : 0); }
        ApexShape UltimateShape(Cell origin, Cell target, bool assisted, bool enhanced, int reach)
        {
            var p = Profile;
            var shape = QebDomain.Ground(origin, UltimateRadius(assisted), p.Pierce, assisted ? Field.Shape : null);
            ApexShapes.Build(shape, p.Primitive, new LawFrame(origin, ApexGeo.Angle(origin, target == origin ? origin : target), reach), 5, 2);
            ApexGeo.Disk(shape, target, 2, ApexShape.Main);
            return QebDomain.Close(shape);
        }

        // ---------------- AoE preview requests (K3, ARCHITECTURE 2.6) ----------------
        // Class map: signature and ultimate packets land on every admitted creature in shape order up to the cap
        // (all roles Guaranteed); a Domain beat strikes Main/Second/Node every beat (Node 125% + control save) and
        // Body ground at BodyPercent, Cross only on even beats from stage 5, so Cross and Body read as Secondary risk.
        QebAreaRequest SignaturePreview()
        {
            var o = ParentObject; var p = Profile; var t = p.Techniques[0]; var origin = o.CurrentCell; int s = Math.Max(2, Math.Max(1, Stage));
            var q = new QebAreaRequest { Actor = o, Label = t.Name, Range = SignatureReach, Visible = true, Policy = p.Policy[0], Terrain = 0, Cap = SignatureCap, Law = p,
                Build = cur => SignatureShape(origin, cur), Check = cur => SignatureRefusal(origin, cur) };
            q.Notes("main line", "secondary line", "node (control rider: " + p.Save + " save)", "crossing", "ground");
            return q;
        }
        // M5-tree-aoe (I-01, I-03): the support's checked step. Main = the landing tile (your own tile wards in place);
        // Second = the adjacent ring Support() scans from the landing tile for its single rider (Holy shelter: the
        // first adjacent party member; Demonic contract / push-pull: the first adjacent admitted creature). Only one
        // creature of that ring is touched and the brand allows a save, so the ring reads Secondary risk.
        bool SupportRider { get { var p = Profile; return p.Holy || p.Demonic || p.Has("push") || p.Has("pull"); } }
        string SupportRefusal(Cell origin, Cell target, int step)
        {
            if (target == origin) return ParentObject.HasEffect<XRL.World.Effects.QebApexWard>() ? "an existing ward cannot be refreshed and you did not move." : null;
            if (step <= 0 || ApexGeo.Dist(origin, target) > step) return "choose a clear tile within " + step + ".";
            return LawCombat.PathExists(ParentObject, target, step) ? null : "no checked clear path.";   // the pure search SafePath runs
        }
        ApexShape SupportShape(Cell origin, Cell target)
        {
            var shape = new ApexShape(origin.ParentZone, 10);
            if (target == null) return shape;
            shape.Add(target, ApexShape.Main);
            // Native Cell.GetLocalAdjacentCells: the 8 neighbours, never the cell itself (VERIFIED_LOCAL Cell.cs:324,7552).
            if (SupportRider) foreach (var c in target.GetLocalAdjacentCells()) shape.Add(c, ApexShape.Second);
            return shape;
        }
        QebAreaRequest SupportPreview()
        {
            var o = ParentObject; var p = Profile; var t = p.Techniques[1]; var origin = o.CurrentCell; int step = t.ByStage(t.Step, Math.Max(2, Stage));
            var q = new QebAreaRequest { Actor = o, Label = t.Name + ": step up to " + step + " (your own tile wards in place)", Range = Math.Max(1, step), Visible = true,
                Policy = p.Holy ? QebPolicy.Protective : QebPolicy.Discriminating, Terrain = 0, Law = p.Demonic ? p : null,
                Build = cur => SupportShape(origin, cur), Check = cur => SupportRefusal(origin, cur, step) };
            q.Roles(QebCellClass.Guaranteed, QebCellClass.Secondary, QebCellClass.Secondary, QebCellClass.Secondary, QebCellClass.Secondary)
             .Notes("landing tile: " + p.Ward.ToLower() + " ward on you", p.Holy ? "one adjacent ally may share half the ward (first found)" : p.Demonic ? "one adjacent creature may be branded (" + p.Save + " save)" : "one adjacent creature may be displaced", "", "", "");
            return q;
        }
        QebAreaRequest DomainPreview()
        {
            var o = ParentObject; var p = Profile; var t = p.Techniques[2]; var anchor = o.CurrentCell;
            int stage = Stage, tier = Math.Max(3, Math.Min(5, stage)); bool enhanced = stage >= 5; int radius = QebDomain.Radius(tier, enhanced);
            var q = new QebAreaRequest { Actor = o, Label = t.Name + ": choose the facing of its pattern (the disc is centred on you)", Range = 8, Visible = false, Facing = true,
                Policy = p.Policy[2], Terrain = p.Terrain[2], Cap = DomainCap(stage), Nearest = true, Law = p,
                Build = cur => DomainDisc(new LawFrame(anchor, DomainFacing(anchor, cur), radius), radius, stage), Check = cur => DomainRefusal(anchor, cur) };
            q.Roles(QebCellClass.Guaranteed, QebCellClass.Guaranteed, QebCellClass.Guaranteed, QebCellClass.Secondary, QebCellClass.Secondary)
             .Notes("main pattern, every beat", stage >= 4 ? "second pattern, every beat (2 marks)" : "second pattern, every beat", "node, every beat at 125% (control rider: " + p.Save + " save)",
                    stage >= 5 ? "crossing, 125% on even beats, ground on odd beats" : "crossing, struck as ground", "Domain ground, " + QebDomain.BodyPercent + "% each beat");
            return q;
        }
        QebAreaRequest UltimatePreview()
        {
            var o = ParentObject; var p = Profile; var t = p.Techniques[3]; var origin = o.CurrentCell;
            bool assisted = UltimateAssisted(origin), enhanced = assisted && Field.Enhanced; int reach = UltimateReach(p, assisted);
            var q = new QebAreaRequest { Actor = o, Label = t.Name + (assisted ? " (drawing your Domain)" : ""), Range = reach, Visible = true, Policy = UltimatePolicy(p), FoesOnly = FoesOnly(p), Guilty = Guilty, Terrain = p.Terrain[3],
                Law = p, Timing = "three fronts by distance over the next turns",
                Build = cur => UltimateShape(origin, cur, assisted, enhanced, reach), Check = cur => UltimateRefusal(origin, cur, reach) };
            q.Notes("impact", assisted ? "drawn Domain ground" : "front", "node (control rider: " + p.Save + " save)", "crossing", "ground");
            return q;
        }

        LawOutcome Signature(Cell target)
        {
            var o = ParentObject; var p = Profile; var t = p.Techniques[0]; int s = Math.Max(1, Stage); var origin = o.CurrentCell;
            int cap = SignatureCap, e = E;
            var refusal = SignatureRefusal(origin, target); if (refusal != null) return LawOutcome.Reject(refusal);
            var shape = SignatureShape(origin, target);   // the same builder the AoE preview draws (K3)
            var outcome = new LawOutcome { Committed = true, Shape = shape };
            string token = Taotie ? TakeToken() : null;
            string family = token != null && token != "Physical" && token != "Mental" && token != "Poison" ? token : p.Damage;
            // C-02 (SCALING.md row 1): (catalog + G + token) x SignaturePct(stage, E).
            int pct = QebScale.SignaturePct(Stage, e);
            int low = ApexModes.Percent(t.ByStage(t.Low, Math.Max(2, s)) + G + (token != null ? 3 : 0), pct), high = ApexModes.Percent(t.ByStage(t.High, Math.Max(2, s)) + G + (token != null ? 3 : 0), pct);
            var policy = p.Policy[0]; var b = QebBudget.Beat();
            // v0.5.0: policy-admitted creatures (Brain holders, not the Combat part only); important actors excluded
            // except under Precise (R8 3.4 gap 1).
            foreach (var h in ApexCombat.Affected(o, shape, cap, policy))
            {
                if (!LawCombat.Eligible(p, h, false)) continue;
                int bonus = ConsumeAncestry(h);
                int dealt = ApexCombat.Strike(o, h, family, ApexCombat.Roll(low, high) + bonus, 4 + s + QebScale.PenBonus(e), t.Name, policy, ref b);
                if (dealt <= 0) continue;
                outcome.Hit.Add(h);
                bool node = shape.Role(h.CurrentCell) == ApexShape.Node;
                Rider(h, 1, control: node && s >= 2);
                if (outcome.Hit.Count == 1 && (p.Has("push") || p.Has("pull"))) Displace(h, origin);
            }
            outcome.Message = t.Name + (token != null ? " refines a " + token.ToLower() + " token" : "") + ": " + outcome.Hit.Count + " creature" + (outcome.Hit.Count == 1 ? "" : "s") + " struck.";
            return outcome;
        }

        LawOutcome Support(Cell target)
        {
            var o = ParentObject; var p = Profile; var t = p.Techniques[1]; int s = Math.Max(2, Stage); var origin = o.CurrentCell;
            // C-02 (SCALING.md row 2): (catalog + 2G) x WardPct(stage, E).
            int pool = ApexModes.Percent(t.ByStage(t.Pool, s) + 2 * G, QebScale.WardPct(Stage, E)), step = t.ByStage(t.Step, s);
            bool moved = false;
            if (target != origin)
            {
                if (step <= 0 || ApexGeo.Dist(origin, target) > step) return LawOutcome.Reject("choose a clear tile within " + step + ".");
                moved = LawCombat.SafePath(o, target, step);
                if (!moved) return LawOutcome.Reject("no checked clear path.");
            }
            string token = Taotie ? TakeToken() : null;
            string family = token == null ? p.Ward : token == "Mental" ? "Mental" : token == "Physical" || token == "Poison" ? "Physical" : "Elemental";
            if (token != null) pool += 4;
            bool warded = ApexCombat.Ward(o, o, t.Name, family, pool, 3);
            var outcome = new LawOutcome { Committed = warded || moved };
            if (!outcome.Committed) return LawOutcome.Reject("an existing ward cannot be refreshed and you did not move.");
            if (p.Holy)
            {
                // Holy shelter: half the pool to one adjacent party member (non-refreshing).
                GameObject ally = null;
                foreach (var c in o.CurrentCell.GetLocalAdjacentCells()) { ally = QebDomain.AllyAt(o, c); if (ally != null && ally != o) break; ally = null; }
                if (ally != null && ApexCombat.Ward(o, ally, t.Name, family, Math.Max(1, pool / 2), 3)) outcome.Hit.Add(ally);
            }
            else if (p.Demonic)
            {
                // Demonic contract: brand one adjacent creature the support policy admits (debt) with a save for its hindrance.
                var foe = QebDomain.AdjacentCreature(o, o.CurrentCell, QebPolicy.Discriminating);
                if (foe != null && LawCombat.Eligible(p, foe, false)) { Rider(foe, 1, control: true); outcome.Hit.Add(foe); }
            }
            else if (p.Has("push") || p.Has("pull"))
            {
                var foe = QebDomain.AdjacentCreature(o, o.CurrentCell, QebPolicy.Discriminating);
                if (foe != null && Displace(foe, o.CurrentCell)) outcome.Hit.Add(foe);
            }
            outcome.Message = t.Name + ": " + (warded ? pool + "-point " + family.ToLower() + " ward" : "no new ward") + (moved ? " after a checked step" : "") + (token != null ? " (refined " + token.ToLower() + " token)" : "") + ".";
            return outcome;
        }

        // v0.5.0 Domain cast (DL-07): a disc of contract radius 6/8/10 (13 Enhanced) centred on the caster; the
        // aimed point only orients the internal pattern. Targets per beat and beats are max(catalog, contract).
        LawOutcome CastDomain(Cell facing)
        {
            var o = ParentObject; var p = Profile; var t = p.Techniques[2];
            var anchor = o.CurrentCell;
            var refusal = DomainRefusal(anchor, facing); if (refusal != null) return LawOutcome.Reject(refusal);
            int stage = Stage; var d = p.DomainAt(stage, E); int tier = d.Tier; bool enhanced = d.Enhanced;
            var f = new LawField
            {
                FieldId = Guid.NewGuid().ToString("N"), Owner = o, Zone = anchor.ParentZone, ZoneId = anchor.ParentZone.ZoneID, Anchor = anchor,
                Facing = DomainFacing(anchor, facing), Tier = tier, Name = (enhanced ? "Enhanced " : "") + p.Name,
                BeatsTotal = d.Beats, Cap = d.Cap, Low = d.Low, High = d.High, DC = d.DC, Enhanced = enhanced,
                Radius = d.Radius, Policy = p.Policy[2], Terrain = p.Terrain[2], Pierce = p.Pierce, Follow = p.Follow, Source = QebDomainLedger.NewSource()
            };
            f.BeatsLeft = f.BeatsTotal; f.HitCap = f.BeatsTotal * f.Cap; f.TokensSeen = TokensGained; f.Budget = QebDomain.BeatBudget(QebDomain.Cap(tier, enhanced));
            f.Frame = new LawFrame(anchor, f.Facing, f.Radius);
            f.Shape = DomainDisc(f.Frame, f.Radius, stage);   // the same builder the AoE preview draws (K3)
            if (f.Shape.Cells.Count < 4) return LawOutcome.Reject("there is no ground here to claim.");
            QebDomain.TerrainCells(f.Shape, f.Terrain, ApexShape.AnyRole, f.TerrainCells);
            QebCast.Effect(); Field = f; QebSafeFx.Post("law.track", () => QebLawVisuals.Track(this));
            QebSafeFx.Post("law.domain.open", () => { if (QebFxBus.Active) { QebFxEmit.LawDomainOpened(this, f, t); QebFxEmit.LawPassive(this, false); } });   // H02, then H08: the Domain suspends the rim at once
            return new LawOutcome { Committed = true, Shape = f.Shape,
                Message = f.Name + " claims the ground around you (radius " + f.Radius + ", " + f.Shape.Cells.Count + " cells, " + f.BeatsTotal + " beats, everyone in it each beat, " + QebDomain.PolicyName(f.Policy) + (f.Follow ? "; it moves with you" : "; anchored here") + (PassivePreferred ? "; passive suspended" : "") + "). The first beat follows your next action." };
        }
        static double DefaultFacing(GameObject o)
        {
            GameObject best = null; int d0 = 99;
            foreach (var cell in o.CurrentCell.GetLocalAdjacentCells(8, false))
                foreach (var x in ApexCombat.Creatures(cell))
                    if (ApexCombat.Hostile(o, x) && ApexCombat.Seen(o, x) && ApexGeo.Dist(o.CurrentCell, cell) < d0) { d0 = ApexGeo.Dist(o.CurrentCell, cell); best = x; }
            return best == null ? 0 : ApexGeo.Angle(o.CurrentCell, best.CurrentCell);
        }
        // Caster-following disc (Anchor="caster"): rebuild the territory in place around the new centre.
        void Recentre(LawField f, Cell center)
        {
            f.Anchor = center; f.Frame.Set(center, f.Facing, f.Radius);
            f.Shape.Reset(center, f.Radius);
            ApexShapes.BuildDisc(f.Shape, Profile.Primitive, f.Frame, Stage);
            QebDomain.TerrainCells(f.Shape, f.Terrain, ApexShape.AnyRole, f.TerrainCells); f.TerrainCursor = 0;
        }

        // One Domain beat over the whole disc: lineage laws first (at most half the cap), then one packet per
        // policy-admitted creature by role (Main/Second 100%, Node/Cross 125%, Body ground BodyPercent; Cross
        // answers on even beats and is Body ground on odd beats), then allied refuge on Body ground, then terrain.
        void Beat(LawField f)
        {
            var o = ParentObject; var p = Profile; int stage = Stage, e = E, pen = 5 + f.Tier + QebScale.DomainPen(e);
            f.BeatStrikes = 0; f.Struck.Clear(); f.Budget = QebDomain.BeatBudget(QebDomain.Cap(f.Tier, f.Enhanced));
            if (f.Follow && o.CurrentCell != f.Anchor && o.CurrentCell.ParentZone == f.Zone) Recentre(f, o.CurrentCell);
            QebDomain.Census(f.Shape, QebDomain.ScanSlack, f.Census); QebDomain.Room(ref f.Budget, f.Census.Count);
            var ledger = QebDomainLedger.For(o);
            Interact(f);
            var targets = QebDomain.Targets(o, f.Shape, f.Census, f.Cap, f.Policy, ApexShape.AnyRole, ledger, f.Source);
            for (int i = 0; i < targets.Count; i++)
            {
                var h = targets[i];
                if (f.Hits >= f.HitCap || f.BeatStrikes >= f.Cap) break;
                if (!ApexCombat.Alive(h) || !LawCombat.Eligible(p, h, false)) continue;
                byte role = f.Shape.Role(h.CurrentCell);
                if (role == ApexShape.Second && stage < 4) role = ApexShape.Main;
                if (role == ApexShape.Cross && (stage < 5 || f.Beat % 2 == 1)) role = ApexShape.Body;   // delayed cross-role response, alternating beats
                int amount = ApexCombat.Roll(f.Low, f.High);
                if (role == ApexShape.Node || role == ApexShape.Cross) amount = QebDomain.Crossing(amount);
                else if (role == ApexShape.Body) amount = QebDomain.Ground(amount);
                int spent = 0;
                if (p.Holy && MarkOf(h) > 0) { spent = Spend(h); amount += amount * spent / 4; }       // sentence
                else if (p.Demonic && MarkOf(h) > 0) { spent = Spend(h); amount += 3 * spent; }       // rupture
                amount += ConsumeAncestry(h);
                int dealt = ApexCombat.Strike(o, h, p.Damage, amount, pen, f.Name, f.Policy, ref f.Budget);
                f.Hits++; f.BeatStrikes++;
                if (dealt <= 0) continue;
                f.Struck.Add(h); OnLawHit(f, h);
                bool control = role == ApexShape.Node || (spent > 0 && f.First(QebDomain.KCtl, h, f.Beat / 2));
                Rider(h, spent > 0 ? 0 : (role == ApexShape.Second ? 2 : 1), control, f.Enhanced ? 1 : 0);
                if ((p.Has("push") || p.Has("pull")) && role == ApexShape.Main && f.First(QebDomain.KMove, h)) Displace(h, f.Anchor);
                if (p.Has("absorb") && p.Demonic && dealt > 0 && f.First(QebDomain.KAbsorb, null, f.Beat)) ApexCombat.Ward(o, o, f.Name, p.Ward, Math.Min(6, dealt / 2 + 1), 2);
            }
            // M4b K-5: mechanic riders of the Domain row on this beat's struck set (new lineages only; the kernel already
            // dealt the damage, and riders that duplicate the profile's law verbs are skipped).
            var dm = p.Techniques[2].Mech;
            if (dm != null) QebMechanics.LawRiders(o, this, dm, stage, e, QebMechPhase.DomainBeat, f.Shape, f.Anchor, f.Struck, f.Census, p.Verbs, f.Beat, ref f.Budget);
            // Refuge (v0.5.0 rewrite of the v0.4 Safe-cell rule): party members standing on the Domain's quiet Body
            // ground receive one finite ward per Domain (at most 4 per beat). Foes on the same ground are still struck.
            if (p.Has("ward") || p.Holy)
            {
                var party = QebDomain.Party(o, f.Shape, f.Census, 16, ApexShape.Bit(ApexShape.Body));
                for (int i = 0, n = 0; i < party.Count && n < 4; i++) { var ally = party[i]; if (f.First(QebDomain.KRefuge, ally) && ApexCombat.Ward(o, ally, f.Name, p.Ward, p.DomainAt(f.Tier, e).Refuge, QebDomain.RefugeTurns)) n++; }
            }
            if (f.Terrain > 0 && f.TerrainCells.Count > 0) QebDomain.TerrainPass(o, f.TerrainCells, ref f.TerrainCursor, f.Terrain, p.Damage, ApexCombat.Roll(f.Low, f.High), f.Policy, ref f.Budget);
            foreach (var t in f.Track.Values) if (t.Obj != null && t.Obj.CurrentCell != null && t.Obj.CurrentCell != t.Last) { t.Last = t.Obj.CurrentCell; t.Dx = t.Dy = 0; }
            QebSafeFx.Post("law.beat", () => { if (!QebFxBus.Active || (QebFxEmit.LawBeat(this, f) & QebFxTake.DomainBeatParticles) == 0) QebLawVisuals.Beat(this, f, f.Struck); });   // H03
        }

        LawOutcome CastUltimate(Cell target)
        {
            var o = ParentObject; var p = Profile; var t = p.Techniques[3]; var origin = o.CurrentCell;
            bool assisted = UltimateAssisted(origin);
            bool enhanced = assisted && Field.Enhanced;
            int reach = UltimateReach(p, assisted);
            var refusal = UltimateRefusal(origin, target, reach); if (refusal != null) return LawOutcome.Reject(refusal);
            var shape = UltimateShape(origin, target, assisted, enhanced, reach);   // the same builder the AoE preview draws (K3)
            if (shape.Cells.Count == 0) return LawOutcome.Reject("no open ground in reach.");
            // C-02 (SCALING.md row 4): mastery multiplies the ultimate (it only exists at stage 5).
            int pct = ApexModes.Percent(enhanced ? ApexModes.EnhancedUltimateDamagePercent : 100, QebScale.UltimatePct(E));
            // M7f (QebBoon): "Spend all Auspice for +4% damage per point". Paid here: every refusal is above this line.
            string boonSaid; int boon = QebBoon.SpendAllPct(o, t.Mech, out boonSaid);
            if (boon > 0) { QebCast.Effect(); pct = ApexModes.Percent(pct, 100 + boon); if (o.IsPlayer()) ApexCombat.Note(o, t.Name + ": " + boonSaid); }
            int low = p.UltLow + 2 * G + (assisted ? p.AssistLow : 0), high = p.UltHigh + 2 * G + (assisted ? p.AssistHigh : 0);
            int tokenBonus = 0;
            if (Taotie && assisted) { var spent = new HashSet<string>(); while (Tokens.Count > 0 && spent.Count < 3) { string k = TakeToken(); if (spent.Add(k)) tokenBonus += 4; } }
            var w = new LawWindup { Shape = shape, Assisted = assisted, Enhanced = enhanced, ResolveAt = serial + 2, Label = t.Name, Policy = p.Policy[3], Terrain = p.Terrain[3],
                Cap = QebDomain.NoLimit,
                Low = ApexModes.Percent(low + tokenBonus, pct), High = ApexModes.Percent(high + tokenBonus, pct) };
            if (w.Terrain > 0)
            {
                if (assisted) w.Ground.AddRange(Field.TerrainCells);
                else { var g = ApexShape.Disc(target, 3, p.Pierce); QebDomain.Fill(g); QebDomain.TerrainCells(g, w.Terrain, ApexShape.AnyRole, w.Ground); }
            }
            // Three announced fronts by distance from the caster: beats +2, +3, +4.
            var ordered = shape.Cells.Where(c => !c.IsSolid() && shape.Sees(c)).OrderBy(c => ApexGeo.Dist(origin, c)).ToList(); int per = Math.Max(1, (ordered.Count + 2) / 3);
            for (int i = 0; i < 3; i++) w.Fronts.Add(ordered.Skip(i * per).Take(i == 2 ? int.MaxValue : per).ToList());
            QebCast.Effect(); if (assisted) { Field.Consumed = true; EndField("consumed by " + t.Name, false); }
            Windup = w; QebSafeFx.Post("law.track", () => QebLawVisuals.Track(this));
            QebSafeFx.Post("law.gather", () => { if (QebFxBus.Active) { QebFxEmit.LawGathered(this, w, t, target, w.ResolveAt - serial); QebFxEmit.LawPassive(this, false); } });   // H05, then H08
            return new LawOutcome { Committed = true, Shape = shape,
                Message = t.Name + (assisted ? " draws the Domain into itself" : " gathers") + (tokenBonus > 0 ? ", pouring " + tokenBonus / 4 + " captured tokens" : "") + ": three fronts fall over the next turns; leave the marked ground." };
        }
        void ResolveFront()
        {
            var w = Windup; var o = ParentObject; var p = Profile;
            if (w == null || !ApexCombat.Alive(o) || o.CurrentCell == null || o.CurrentCell.ParentZone != w.Shape.Zone) { Windup = null; QebLawVisuals.Forget(this); if (w != null && QebFxBus.Active) QebFxEmit.UltimateEnded(o, w.FxId, QebFxEnd.Dispersed); return; }
            try { StrikeFront(w, o, p); }
            finally   // a front that breaks is spent like any other
            {
                w.Front++; w.ResolveAt = serial + 1;
                if (w.Front >= 3) { Windup = null; QebLawVisuals.Forget(this); ApexCombat.Note(o, w.Label + " resolves: " + w.Struck.Count + " creatures struck once each."); QebSafeFx.Post("law.ended", () => { if (QebFxBus.Active) QebFxEmit.UltimateEnded(o, w.FxId, QebFxEnd.Resolved); }); }
            }
        }
        // A foe, or a bystander whom the caster has marked for a deed ("Neutrals are spared unless Indicted").
        static int Blows(LawTechnique t) { return t.Mech == null ? 1 : Math.Max(1, t.Mech.Params.At("blows", 5, 1)); }
        static string Terms(LawTechnique t)
        {
            if (t.Mech == null) return ""; var m = t.Mech.Params; string half = m.Str("save_half"); int kin = m.At("ally_damage_pct", 5, 100), others = m.At("others_pct", 5, 100);
            return (half == null ? "" : ", half on a " + half + " save") + (kin < 100 ? ", " + kin + "% to friends" : "") + (others < 100 ? ", " + others + "% to foes without a deed or a mark" : "");
        }
        // What the row of an ultimate says about a blow (v1.2.1): friends take a share, those without a deed or a mark take a share, a save halves it. "blows": the text gives the
        // damage of each beat; everyone is struck once, for all beats together.
        int Blow(LawWindup w, LawProfile p, QebMechParams m, GameObject h, int amount)
        {
            var o = ParentObject; int stage = Math.Max(3, Stage); amount *= Math.Max(1, m.At("blows", stage, 1));
            if (QebWorld.Ally(o, h)) { int share = m.At("ally_damage_pct", stage, 100); if (share < 100) amount = Math.Max(1, amount * share / 100); }
            int others = m.At("others_pct", stage, 100); if (others < 100 && !QebWorld.Ally(o, h) && QebLedger.Sum(o, h) <= 0 && XRL.World.Effects.QebNamedMark.BonusPct(o, h) <= 0) amount = Math.Max(1, amount * others / 100);
            string half = m.Str("save_half"); bool bound = m.Flag("no_save_marked") && XRL.World.Effects.QebNamedMark.Has(o, h, "Indicted");
            if (half != null && !bound && LawCombat.Save(o, h, half, p.SaveDC(stage) + QebScale.DcBonus(E), p.Techniques[3].Name)) { w.Saved.Add(h); amount = Math.Max(1, amount / 2); }
            // What the creature is recorded to have done comes on top, whole: no save halves the written part.
            int back = m.At("deed_pct", stage, 0); if (back > 0) amount += Math.Min(m.At("deed_cap", stage, 100), QebLedger.Sum(o, h) * back / 100);
            return amount;
        }
        // Whoever this ultimate reaches where he stands: what it spares it must not burn or freeze with the ground either.
        bool Spares(GameObject h) { var p = Profile; return h.IsImportant() || !LawCombat.Eligible(p, h, false) || !QebWorld.Affects(ParentObject, h, UltimatePolicy(p)) || FoesOnly(p) && !Guilty(h); }
        bool Guilty(GameObject h) { var m = Profile.Techniques[3].Mech; return QebWorld.Hostile(ParentObject, h) || m != null && XRL.World.Effects.QebNamedMark.BonusPct(ParentObject, h, m.Params, Math.Max(3, Stage)) > 0; }
        void StrikeFront(LawWindup w, GameObject o, LawProfile p)
        {
            // review-kernel-fix F6: per-turn front resolution reuses organ-owned scratch (shape, hit and affected
            // lists) instead of allocating them every turn of the windup.
            var front = w.Fronts[w.Front]; var hit = frontHit ?? (frontHit = new List<GameObject>(16)); hit.Clear(); var reached = new List<GameObject>(16);
            w.Budget = QebDomain.BeatBudget(UltimatePace(w.Assisted, w.Enhanced));
            var frontShape = frontScratch;
            if (frontShape == null || frontShape.Zone != w.Shape.Zone) frontShape = frontScratch = new ApexShape(w.Shape.Zone, Math.Max(64, front.Count + 1));
            else frontShape.Reset(null, 0);
            frontShape.Cap = Math.Max(frontShape.Cap, front.Count + 1);
            for (int i = 0; i < front.Count; i++) frontShape.Add(front[i], w.Shape.Role(front[i]));
            var affected = frontAffected ?? (frontAffected = new List<GameObject>(16));
            // The last front finds everyone the first two have missed: whoever changed places meanwhile, or stands inside a wall.
            ApexCombat.AffectedInto(o, w.Front == 2 ? w.Shape : frontShape, w.Cap, UltimatePolicy(p), affected, unseen: true); if (w.Front == 2) ApexCombat.AtCentre(o, w.Shape, UltimatePolicy(p), affected); QebDomain.Room(ref w.Budget, affected.Count); bool foesOnly = FoesOnly(p); string raised = p.Techniques[3].Mech == null ? null : p.Techniques[3].Mech.Id;
            int frontDealt = 0; var row = p.Techniques[3].Mech;
            for (int ai = 0; ai < affected.Count; ai++)
            {
                var h = affected[ai];
                if (!LawCombat.Eligible(p, h, false) || foesOnly && !Guilty(h) || raised != null && h.GetStringProperty(QebSpawnFactory.TechProp) == raised && h.GetStringProperty(QebSpawnFactory.OwnerProp) == o.ID || !w.Struck.Add(h)) continue;   // nor what this very ultimate has raised
                int amount = ApexCombat.Roll(w.Low, w.High);
                if (p.Holy && MarkOf(h) > 0) amount += amount * Spend(h) / 4;
                else if (p.Demonic && MarkOf(h) > 0) amount += 4 * Spend(h);
                int more = row == null ? 0 : XRL.World.Effects.QebNamedMark.BonusPct(o, h, row.Params, Math.Max(3, Stage)), dealt; if (more > 0) amount += Math.Max(1, amount * more / 100);
                if (row != null) amount = Blow(w, p, row.Params, h, amount);
                if (row != null) XRL.World.Effects.QebNamedMark.Paid = h;
                try { dealt = ApexCombat.Strike(o, h, p.Damage, amount, 6 + Math.Max(3, Stage) + QebScale.PenBonus(E), w.Label, w.Policy, ref w.Budget); } finally { XRL.World.Effects.QebNamedMark.Paid = null; }
                w.Hits++; if (ApexCombat.Alive(h) || dealt > 0) reached.Add(h);      // armour that stops the blow stops neither time nor law
                if (dealt > 0) { frontDealt += dealt; hit.Add(h); Rider(h, 0, control: frontShape.Role(h.CurrentCell) == ApexShape.Node || w.Front == 2, w.Enhanced ? 1 : 0); }
            }
            // M4b K-5: mechanic riders of the ultimate row on this front's struck set (new lineages only).
            var um = row; int before = w.Dealt; w.Dealt += frontDealt;
            // The census of a front holds only who is struck, so the friends are looked for here: the caster and every ally in reach of the
            // ultimate, on the pattern or not. The kernel resolves none of the law's verbs in a front, so nothing is left out (v1.3.0; before,
            // no older ultimate reached a friend, and ward, push, pull, mark and seal of the row's own law never happened).
            if (um != null && ApexCombat.Alive(o) && o.CurrentCell != null)      // a blow thrown back may have killed the caster in this very front
            {
                int reach = UltimateReach(p, w.Assisted); var helped = new List<GameObject>(8) { o }; var near = new List<GameObject>(16); QebDomain.Census(ApexShape.Disc(o.CurrentCell, reach, p.Pierce), 0, near);
                foreach (var a in near) if (a != o && a.Brain != null && ApexCombat.Alive(a) && ApexCombat.Ally(o, a) && ApexGeo.Dist(o.CurrentCell, a.CurrentCell) <= reach) helped.Add(a);
                QebMechanics.LawRiders(o, this, um, Math.Max(3, Stage), E, QebMechPhase.UltimateFront, frontShape, o.CurrentCell, QebWorld.OfMind(p.Damage) ? hit : reached, affected, null, w.Front, ref w.Budget, helped, frontDealt, before, w.Given,      // of the soul: who has withstood the blow has withstood its hold
                    row.Params.Has("one_save") ? w.Saved : null);
                // "Any left at 15% health or less are sentenced and fall": after the last wave. Never the player: no wild caster ends a game unannounced.
                int fall = w.Front == 2 ? row.Params.At("fall_pct", Math.Max(3, Stage), 0) : 0;
                if (fall > 0) foreach (var h in new List<GameObject>(w.Struck)) if (ApexCombat.Alive(o) && ApexCombat.Alive(h) && !h.IsPlayer() && h.HasStat("Hitpoints") && !h.IsImportant() && QebWorld.Hostile(o, h) && h.CurrentZone == o.CurrentZone && (long)h.GetStat("Hitpoints").Value * 100 <= (long)QebVital.MaxHP(h) * fall) ApexCombat.Strike(o, h, "Shear", h.GetStat("Hitpoints").Value + 1, 20, w.Label, w.Policy, ref w.Budget);
            }
            if (w.Terrain > 0 && w.Ground.Count > 0) QebDomain.TerrainPass(o, w.Ground, ref w.TerrainCursor, w.Terrain, p.Damage, ApexCombat.Roll(w.Low, w.High), w.Policy, ref w.Budget, Spares);
            if (o.IsPlayer()) ApexCombat.Note(o, w.Label + " front " + (w.Front + 1) + "/3: " + hit.Count + " struck.");
            QebSafeFx.Post("law.front", () => { if (!QebFxBus.Active || (QebFxEmit.LawFront(this, w, front, hit) & QebFxTake.UltimateParticles) == 0) QebLawVisuals.Front(this, w, front, hit); });   // H06
        }

        // ---------------- lineage Domain laws (Holy/Demonic ascensions) ----------------
        // Each lineage x alignment has one written governing law (research DAO_DOMAIN_MATRIX
        // "governing_law"). It is resolved at the start of every Domain beat from bounded,
        // transient per-creature memory (positions, roles crossed, packets against the owner).
        // Consequences are one bounded native packet, one non-refreshing hindrance, one checked
        // single-tile displacement or one finite ward; never stats, mutations or copied abilities.
        // v0.5.0: the scan is the beat census (no per-cell lists), creatures are admitted by the Domain policy,
        // every packet must land inside the disc and be visible from its centre unless Pierce, and every packet
        // claims the caster ledger. Rules that referenced v0.4 Safe cells now reference roles inside the disc.
        [NonSerialized] public int LawFires, LawRefusals; [NonSerialized] public string LastLaw;
        [NonSerialized] string lawRule; [NonSerialized] bool lawRuleKnown;
        public string LawRule
        {
            get
            {
                if (lawRuleKnown) return lawRule;
                var p = Profile; lawRule = p == null || p.Kind != "ascension" ? null : p.Lineage + "." + (p.Holy ? "H" : "D"); lawRuleKnown = p != null; return lawRule;
            }
        }
        LawTrack TrackOf(LawField f, GameObject h)
        {
            LawTrack t; bool known = f.Track.TryGetValue(h, out t); if (known && t.Base == h._BaseID) return t;   // else the instance is another creature now
            if (!known && f.Track.Count >= QebDomain.TrackCap)
            {
                // Table full: forget creatures that died or left this zone, so later arrivals are still governed.
                var zone = ParentObject == null ? null : ParentObject.CurrentZone; var drop = Lease();
                foreach (var kv in f.Track) if (!ApexCombat.Alive(kv.Key) || kv.Key.CurrentZone != zone) drop.Add(kv.Key);
                for (int i = 0; i < drop.Count; i++) f.Track.Remove(drop[i]);
                if (f.Track.Count >= QebDomain.TrackCap) return null;
            }
            t = new LawTrack { Obj = h, Base = h.BaseID, Last = h.CurrentCell }; f.Track[h] = t; return t;
        }
        void OnLawHit(LawField f, GameObject h)
        {
            string rule = LawRule; if (rule == null) return; var t = TrackOf(f, h); if (t == null) return;
            t.LawHits++;
            if (rule == "skeleton.D")
            {
                if (t.Tag > 0) { t.Tag = 0; Fire(f, h, "spectral counter from the spoke tip", LawHit(f, h, 2, null)); }
                else if (t.LawHits >= 2) { t.Tag = 1; t.LawHits = 0; Fire(f, h, "a debt accrues on the spoke", true); }
            }
        }
        // Inside the sovereign disc and visible from its centre (Pierce: through walls).
        static bool InDomain(LawField f, GameObject h) { var c = h == null ? null : h.CurrentCell; return c != null && f.Shape.Contains(c) && f.Shape.Sees(c); }
        // Area admission: Precise reads as Discriminating over a Domain (review-kernel-fix F3, QebWorld.AreaPolicy).
        bool Admits(LawField f, GameObject h) { return ApexCombat.Alive(h) && InDomain(f, h) && QebWorld.Affects(ParentObject, h, QebWorld.AreaPolicy(f.Policy)) && !h.IsImportant(); }
        // Law packets share the beat's target cap (at most half of it), the Domain hit ledger and the caster ledger.
        bool Budget(LawField f, GameObject h)
        {
            if (f.Hits >= f.HitCap || f.BeatStrikes >= Math.Max(1, f.Cap / 2)) return false;
            var l = QebDomainLedger.For(ParentObject); if (l != null && !l.Claim(h, f.Source)) return false;
            f.Hits++; f.BeatStrikes++; return true;
        }
        bool LawHit(LawField f, GameObject h, int divisor, string type, int bonus = 0)
        {
            var p = Profile; if (!LawCombat.Eligible(p, h, false) || !Admits(f, h) || !Budget(f, h)) return false;
            return ApexCombat.Strike(ParentObject, h, type ?? p.Damage, Math.Max(1, ApexCombat.Roll(f.Low, f.High) / divisor) + bonus, 4 + f.Tier + QebScale.DomainPen(E), p.Name, f.Policy, ref f.Budget) > 0;
        }
        bool LawHinder(LawField f, GameObject h, string kind, int move = 0, int dv = 0, int av = 0)
        {
            var p = Profile; if (!Admits(f, h) || LawCombat.Save(ParentObject, h, p.Save, f.DC, p.Name)) return false;
            return ApexCombat.Hinder(ParentObject, h, kind, 1, move: move, dv: dv, av: av);
        }
        bool LawShove(LawField f, GameObject h, bool toward)
        {
            var p = Profile; if (!LawCombat.Eligible(p, h, true) || h.CurrentCell == null || !Admits(f, h)) return false;
            string dir = toward ? ApexCombat.Toward(h.CurrentCell, f.Anchor) : ApexCombat.Toward(f.Anchor, h.CurrentCell);
            return dir != null && ApexCombat.Shove(ParentObject, h, dir, 400);
        }
        bool LawMental(LawField f, GameObject h)
        {
            if (!Admits(f, h) || LawCombat.Save(ParentObject, h, "Willpower", f.DC, Profile.Name) || !Budget(f, h)) return false;
            return ApexCombat.Strike(ParentObject, h, "Mental", Math.Max(1, ApexCombat.Roll(f.Low, f.High) / 3), 4 + f.Tier + QebScale.DomainPen(E), Profile.Name, f.Policy, ref f.Budget) > 0;
        }
        void Fire(LawField f, GameObject h, string what, bool landed)
        {
            if (!landed) { LawRefusals++; return; }
            LawFires++; LastLaw = what;
            var o = ParentObject;
            if (o != null && o.IsPlayer()) ApexCombat.Note(o, f.Name + ": " + what + (h != null ? " (" + h.t() + ")" : "") + ".");
            QebSafeFx.Post("law.rule", () => { if (h != null && (!QebFxBus.Active || (QebFxEmit.LawRule(this, f, h, what) & QebFxTake.PassiveParticles) == 0)) QebLawVisuals.Pulse(this, h); });   // H09
        }
        // Allocation-free poison/acid probe: one Type-name test per effect class, cached (R8 H11).
        static readonly Dictionary<Type, bool> toxicTypes = new Dictionary<Type, bool>();
        static bool Toxic(GameObject h)
        {
            var fx = h.Effects;
            for (int i = 0, n = fx.Count; i < n; i++)
            {
                var ty = fx[i].GetType(); bool v;
                if (!toxicTypes.TryGetValue(ty, out v)) { string name = ty.Name; toxicTypes[ty] = v = name.Contains("Poison") || name.Contains("Acid"); }
                if (v) return true;
            }
            return false;
        }
        void Interact(LawField f)
        {
            string rule = LawRule; if (rule == null) return;
            var o = ParentObject; var p = Profile;
            // Allied crossings (ward laws): one finite ward per ally per Domain. v0.5.0: kobold.H tempers allies on the
            // quiet Body ground (former Safe side); wind.H any role.
            if (rule == "kobold.H" || rule == "wind.H")
            {
                var allies = QebDomain.Party(o, f.Shape, f.Census, 4, rule == "wind.H" ? ApexShape.AnyRole : ApexShape.Bit(ApexShape.Body));
                for (int i = 0; i < allies.Count; i++)
                {
                    var ally = allies[i];
                    if (f.First(QebDomain.KLawWard, ally)) Fire(f, ally, rule == "kobold.H" ? "a quiet-ground crossing tempers a ward" : "an allied crossing earns a movement ward", ApexCombat.Ward(o, ally, f.Name, p.Ward, 4 + f.Tier, 2, move: rule == "wind.H" ? -10 : 0));
                }
            }
            if (rule.StartsWith("taotie.", StringComparison.Ordinal) && TokensGained > f.TokensSeen)
            {
                f.TokensSeen = TokensGained;
                if (rule == "taotie.H")
                {
                    GameObject src = null;
                    foreach (var kv in f.Track) if (kv.Value.Attacked > 0 && ApexCombat.Alive(kv.Key)) { src = kv.Key; break; }
                    if (!o.HasEffect<XRL.World.Effects.QebApexWard>()) Fire(f, null, "an absorbed packet funds a typed ward", ApexCombat.Ward(o, o, f.Name, p.Ward, 4 + f.Tier, 2));
                    else if (src != null) Fire(f, src, "an absorbed packet discharges", LawHit(f, src, 2, null));
                }
                else foreach (var kv in f.Track) kv.Value.Tag = Math.Max(kv.Value.Tag, 1);   // typed echo: marks for the next inhale
            }
            var cite = cited ?? (cited = new List<GameObject>(8)); cite.Clear();
            int scanned = 0;
            for (int i = 0; i < f.Census.Count && scanned < QebDomain.TrackCap; i++)
            {
                var h = f.Census[i];
                if (h == o || !ApexCombat.Alive(h) || !QebWorld.Affects(o, h, QebWorld.AreaPolicy(f.Policy)) || h.IsImportant()) continue;
                scanned++;
                var t = TrackOf(f, h); if (t == null) continue;
                t.Seen++;
                var cur = h.CurrentCell; var prev = t.Last;
                bool moved = prev != null && prev != cur;
                byte r0 = f.Shape.Role(prev), r1 = f.Shape.Role(cur);
                bool wasIn = r0 != 0, isIn = r1 != 0;
                int dx = moved ? Math.Sign(cur.X - prev.X) : 0, dy = moved ? Math.Sign(cur.Y - prev.Y) : 0;
                bool turned = moved && (t.Dx != 0 || t.Dy != 0) && dx * t.Dx + dy * t.Dy < 0;
                Rule(rule, f, h, t, moved, r0, r1, wasIn, isIn, turned, cur, prev, cite);
                if (h.CurrentCell != null) t.Last = h.CurrentCell;
                if (moved) { t.Dx = dx; t.Dy = dy; }
                t.Attacked = 0;
            }
            if (rule == "angel.H" && cite.Count >= 2) for (int i = 0; i < cite.Count && i < 3; i++) Fire(f, cite[i], "a decree crosses the shared balcony", LawHit(f, cite[i], 2, null));
        }
        void Rule(string rule, LawField f, GameObject h, LawTrack t, bool moved, byte r0, byte r1, bool wasIn, bool isIn, bool turned, Cell cur, Cell prev, List<GameObject> cited)
        {
            var o = ParentObject; const byte Main = ApexShape.Main, Second = ApexShape.Second, Node = ApexShape.Node, Body = ApexShape.Body;
            var ledger = QebDomainLedger.For(o);
            switch (rule)
            {
                case "slime.H": if (isIn && Toxic(h)) { Fire(f, h, "a basin condenses the toxin into a lustral charge", LawHit(f, h, 2, null)); LawHinder(f, h, "lustral splash", av: -2); } break;
                case "slime.D":
                    if (t.Tag > 0 && isIn) { t.Tag = 0; Fire(f, h, "the next vent discharges a fermented tag", LawHit(f, h, 2, null)); LawHinder(f, h, "ferment tax", move: 20); }
                    if (moved && wasIn && isIn && r0 != r1) t.Tag = 1; break;
                case "goblin.H":
                    if (t.Tag > 0 && moved) { t.Tag = 0; Fire(f, h, "a watched attacker is flanked", LawHit(f, h, 2, null)); LawHinder(f, h, "flanked", dv: -2); }
                    if (t.Attacked > 0 && t.AttackRole == Main) t.Tag = 1; break;
                case "goblin.D":
                    if (t.Tag > 0 && moved) { t.Tag--; Fire(f, h, "a junction debt is cashed as a stumble", LawMental(f, h) | LawHinder(f, h, "stumble", move: 20)); }
                    if (moved && (r0 == Node || r1 == Node || (wasIn && isIn && r0 != r1))) t.Tag = Math.Min(2, t.Tag + 1); break;
                case "kobold.H": if (moved && r0 == Main && r1 != Main) Fire(f, h, "a furnace lash answers the hot-side crossing", LawHit(f, h, 2, "Heat")); break;
                case "kobold.D":
                    if (t.Attacked > 0 && ApexGeo.Dist(cur, o.CurrentCell) <= 1) t.Count += t.Attacked;
                    if (t.Count >= 2)
                    {
                        t.Count = 0; bool any = LawHit(f, h, 2, null);
                        var branch = QebDomain.Targets(o, f.Shape, f.Census, 3, f.Policy, ApexShape.Bit(Second), ledger, f.Source);
                        for (int i = 0; i < branch.Count; i++) { var e = branch[i]; any |= e != h && LawHit(f, e, 3, null); }
                        Fire(f, h, "a ground echo vents a crack along the branch", any);
                    }
                    break;
                case "skeleton.H":
                    if (t.Attacked > 0 && t.AttackRole == Main)
                    {
                        var seats = QebDomain.Targets(o, f.Shape, f.Census, 4, f.Policy, ApexShape.AnyRole, ledger, f.Source); GameObject other = null;
                        for (int i = 0; i < seats.Count && other == null; i++) if (seats[i] != h) other = seats[i];
                        Fire(f, other ?? h, "testimony fires a seat down a different aisle", other != null && LawHit(f, other, 2, null));
                    }
                    break;
                case "skeleton.D": break;   // resolved per law hit (OnLawHit)
                case "snake.H":
                    // v0.5.0: v0.4 refused entries through the Safe gate. The coil has no exempt gate now: cutting across a
                    // pattern cell from different ground hinders; stepping along Body ground (the gate) is merely watched.
                    if (moved && isIn && r1 != Body && r0 != r1) Fire(f, h, "cutting across the coil hinders", LawHinder(f, h, "cut coil", move: 20, dv: -1));
                    else if (!wasIn && isIn) LawRefusals++;
                    break;
                case "snake.D":
                    if (t.Tag > 0 && turned) { t.Tag = 0; Fire(f, h, "the return pulse singles out a doubling-back target", LawHit(f, h, 2, "Poison")); }
                    if (moved && wasIn && isIn && r0 != r1 && (r0 == Main || r0 == Second)) t.Tag = 1; break;
                case "water.H": if (isIn && Toxic(h)) Fire(f, h, "a toxin is decanted into a chilling discharge", LawHit(f, h, 2, "Cold")); break;
                case "water.D":
                    if (moved && MarkOf(h) > 0 && ApexGeo.Dist(cur, f.Anchor) > ApexGeo.Dist(prev, f.Anchor)) Fire(f, h, "a marked target is drawn back toward the channel", LawShove(f, h, true));
                    break;
                case "wind.H":
                    if (t.Tag > 0 && isIn) { t.Tag = 0; Fire(f, h, "the shear follows a marked entry vector", LawHit(f, h, 2, null)); }
                    if (!wasIn && isIn) t.Tag = 1; break;
                case "wind.D":
                    if (t.Tag > 0) { t.Tag = 0; Fire(f, h, "a gust crosses the evasion echo", LawHit(f, h, 2, null)); LawHinder(f, h, "shorn", dv: -2); }
                    if (isIn && turned) t.Tag = 1; break;
                case "fire.H":
                    if (t.Tag > 0 && isIn) { t.Tag = 0; Fire(f, h, "solar burn follows a judgment stamp", LawHit(f, h, 2, "Heat")); }
                    if (t.Attacked > 0 && t.AttackRole == Main) t.Tag = 1; break;
                case "fire.D":
                    if (t.Tag > 0)
                    {
                        t.Tag = 0; bool any = LawHit(f, h, 3, "Heat"); int n = 1;
                        // Contact chain over the beat census (v0.4 allocated two lists per adjacent cell).
                        for (int i = 0; i < f.Census.Count && n < 3; i++)
                        {
                            var e = f.Census[i]; if (e == h || e == o || e.CurrentCell == null || ApexGeo.Dist(e.CurrentCell, cur) > 1) continue;
                            if (ApexCombat.Alive(e) && QebWorld.Affects(o, e, f.Policy)) { any |= LawHit(f, e, 3, "Heat"); n++; }
                        }
                        Fire(f, h, "a primed ignition chain runs the contact line", any);
                    }
                    if (t.LawHits > 0) { t.Tag = 1; t.LawHits = 0; } break;
                case "earth.H": if (!wasIn && isIn) Fire(f, h, "a pressure buttress diverts the crossing", LawShove(f, h, false) || LawHinder(f, h, "buttressed", move: 20)); break;
                case "earth.D":
                    if (t.Tag > 0)
                    {
                        t.Tag = 0; bool any = false;
                        var shelf = QebDomain.Targets(o, f.Shape, f.Census, 3, f.Policy, ApexShape.Bit(Second) | ApexShape.Bit(Node), ledger, f.Source);
                        for (int i = 0; i < shelf.Count; i++) { var e = shelf[i]; if (!e.IsFlying) any |= LawHit(f, e, 2, null); }
                        Fire(f, h, "the brittle shelf cracks in a staggered fork", any);
                    }
                    if (t.Attacked > 0 && !h.IsFlying) t.Tag = 1; break;
                case "ice.H":
                    if (isIn && !moved) t.Count++; else t.Count = 0;
                    if (t.Count >= 2) { t.Count = 0; Fire(f, h, "a repeated plate record binds with cold", LawHinder(f, h, "cold bind", move: 30) | LawHit(f, h, 3, "Cold")); }
                    break;
                case "ice.D":
                    if (t.Tag > 0 && moved && r1 != r0 && isIn) { t.Tag = 0; Fire(f, h, "a shard tag splits on a fresh ray", LawHit(f, h, 2, "Cold")); }
                    else if (r1 == Node) t.Tag = 1;
                    break;
                case "gravity.H":
                    if (t.Tag > 0) { t.Tag = 0; Fire(f, h, "a deviation tag redirects along the tangent", LawShove(f, h, false) || LawHinder(f, h, "deviated", move: 20)); }
                    if (moved && isIn && ApexGeo.Dist(cur, f.Anchor) == ApexGeo.Dist(prev, f.Anchor)) t.Tag = 1; break;
                case "gravity.D":
                    if (moved && isIn) t.Count = Math.Min(3, t.Count + 1);
                    if (f.Beat % 2 == 0 && t.Count > 0) { int n = t.Count; t.Count = 0; Fire(f, h, n == 1 ? "the pull beat pays 1 shear" : n == 2 ? "the pull beat pays 2 shear" : "the pull beat pays 3 shear", LawHit(f, h, 3, null, 3 * n)); }
                    break;
                case "angel.H": if (t.Attacked > 0 && t.AttackedWarded) t.Tag = 1; if (t.Tag > 0) cited.Add(h); break;
                case "angel.D":
                    if (t.Tag > 0 && moved && r1 != Main) Fire(f, h, "an evaded lane answers with a Will recoil", LawMental(f, h));
                    t.Tag = r1 == Main ? 1 : 0; break;
                case "devil.H":
                    if (t.Tag > 0) { t.Tag = 0; Fire(f, h, "testimony imposes an attack penalty", LawHinder(f, h, "testimony", dv: -3, move: 10)); }
                    if (t.Attacked > 0 && t.AttackedWarded) t.Tag = 1; break;
                case "devil.D":
                    // v0.5.0: v0.4 cleared the debt on the "unsigned" Safe side. With no Safe cells the unsigned side is
                    // outside the contract: leaving the disc clears the debt; only pattern roles sign it (Body does not).
                    if (moved && wasIn && !isIn) { t.Roles = 0; t.Tag = 0; LawRefusals++; break; }
                    if (isIn && r1 != Body) t.Roles |= (byte)(1 << r1);
                    if (t.Tag > 0) { t.Tag = 0; t.Roles = 0; Fire(f, h, "the next side enforces the debt", LawHit(f, h, 2, null) | LawHinder(f, h, "forfeit", move: 10, dv: -1)); }
                    else if (Bits(t.Roles) >= 2) t.Tag = 1;
                    break;
                case "taotie.D":
                    if (t.Tag > 0 && isIn && r1 != Main) { t.Tag = 0; Fire(f, h, "the inhale draws a marked outer target", LawShove(f, h, true)); }
                    break;
            }
        }
        static int Bits(byte b) { int n = 0; while (b != 0) { n += b & 1; b >>= 1; } return n; }

        public void EndField(string reason, bool announce = true)
        {
            var f = Field; if (f == null) return; Field = null;
            if (announce && ParentObject != null) ApexCombat.Note(ParentObject, f.Name + " fades (" + reason + ").");
            if (Windup == null) QebLawVisuals.Forget(this);
            if (QebFxBus.Active) QebFxEmit.DomainClosed(ParentObject, f.FxId, f.Anchor, QebFxEmit.EndReason(f.Consumed, f.BeatsLeft), reason);   // H04
        }
        public virtual void Cancel(string reason)
        {
            var fxField = Field; var fxWindup = Windup;   // v0.5.2: kept for the effect bus only
            bool had = Field != null || Windup != null; Field = null; Windup = null; QebLawVisuals.Forget(this);
            if (had && ParentObject != null && reason != null) ApexCombat.Note(ParentObject, "Your law techniques disperse (" + reason + ").");
            if (had && QebFxBus.Active)
            {
                var end = QebFxEmit.CancelReason(ParentObject);
                if (fxField != null) QebFxEmit.DomainClosed(ParentObject, fxField.FxId, fxField.Anchor, end, reason);   // H04
                if (fxWindup != null) QebFxEmit.UltimateEnded(ParentObject, fxWindup.FxId, end);   // H07
            }
        }

        public override bool HandleEvent(EndTurnEvent E) { Tick(); var o = ParentObject; if (o != null && o.IsPlayer()) RefreshTexts(o, false); return base.HandleEvent(E); }
        // One owner beat. Public for disposable engine fixtures.
        public void Tick()
        {
            var o = ParentObject;
            if (o == null) { ResetTransient(); return; }
            // C-02: beats, law rules, ultimate fronts and the passive pulse resolve inside this organ's scope.
            var scope = QebScale.Enter(Stage, E);
            try { TickCore(o); } catch (Exception x) { QebFault.Log("turn of " + GetType().Name, x); } finally { QebScale.Exit(scope); }   // or the other parts of the creature miss their turn
        }
        void TickCore(GameObject o)
        {
            serial++;
            if (QebNpcCombat.Suspended(o)) { Cancel(null); return; }   // v0.6.3: option off, domination, death
            if (!ApexCombat.Alive(o)) { Cancel(null); if (QebFxBus.Active) QebFxEmit.LawPassive(this, false); return; }
            bool wasActive = Field != null || Windup != null;
            WatchAncestry();
            var f = Field;
            if (f != null)
            {
                if (o.CurrentCell == null || o.CurrentCell.ParentZone != f.Zone || f.Zone.ZoneID != f.ZoneId) EndField("you left its zone");
                else if (!f.Manifested) { f.Manifested = true; if (o.IsPlayer()) ApexCombat.Note(o, f.Name + " settles; " + f.BeatsLeft + " beats remain."); }
                else
                {
                    f.Beat++; f.BeatsLeft--;
                    try
                    {
                        if (f.Follow || ApexGeo.Dist(o.CurrentCell, f.Anchor) <= QebDomain.Tether(f.Radius)) Beat(f);
                        else if (o.IsPlayer()) ApexCombat.Note(o, f.Name + " lies dormant while you are beyond its tether.");
                    }
                    finally { if (Field == f && f.BeatsLeft <= 0) EndField("its beats are spent"); }   // also when the last beat breaks
                }
            }
            var w = Windup;
            if (w != null)
            {
                if (o.CurrentCell == null || o.CurrentCell.ParentZone != w.Shape.Zone) { Windup = null; QebLawVisuals.Forget(this); ApexCombat.Note(o, w.Label + " disperses."); if (QebFxBus.Active) QebFxEmit.UltimateEnded(o, w.FxId, QebFxEnd.Dispersed); }
                else if (serial >= w.ResolveAt) ResolveFront();
            }
            PassiveTick(wasActive);
            QebSafeFx.Post("law.sync", () => { if (QebFxBus.Active) QebFxEmit.LawSync(this, serial); });   // H02/H05 again after an overlay release, then H08 (changed rim state or owner cell)
        }
    }


    // v0.4.0 fixed starter organ (Angel, Devil, Taotie): one native activated ability,
    // retained at every form with its GUID and cooldown. Numbers are permanently fixed
    // (6-10 raw, R3, cap 3) apart from bounded organ-rank training (+1 per 2 ranks, max +2).
    [Serializable]
    public abstract class QebStarterOrgan : BaseMutation
    {
        public abstract string DescriptorID { get; }
        // Uses the native serialized BaseMutation.ActivatedAbilityID handle.
        public const string AppetiteProperty = "QebTaotieAppetite";
        public const int AppetiteCap = 2;
        System.Xml.XmlElement Descriptor { get { return QebAbilityData.Mutation(DescriptorID); } }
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
        System.Xml.XmlElement Ability { get { return QebAbilityData.Ability(Descriptor.GetAttribute("Ability")); } }
        string Command { get { return "qeb.cmd." + Ability.GetAttribute("Id").Substring(6); } }
        string Kind { get { return Ability.GetAttribute("Type"); } }
        int Cooldown { get { return int.Parse(Ability.GetAttribute("Cooldown")); } }
        // v0.5.0 (DL-03, C-02 SCALING.md row 11): the bonus reads effective mastery E (QebMastery.Effective; stage =
        // QebRank) with cap 2 + 2*stage (2 at stage 0 = v0.4); fan damage also gains StarterPct(stage) and
        // penetration +PenBonus(E). Reach, cap 3 and step distance stay fixed (the organ's identity).
        int StarterStage { get { return QebMastery.Stage(this); } }
        int Bonus { get { return QebScale.StarterBonus(QebMastery.Effective(this), StarterStage); } }
        // Penetration bonus only once evolved (stage 0 keeps the v0.4 penetration 4 exactly).
        static int PenAt(int e, int s) { return s > 0 ? QebScale.PenBonus(e) : 0; }
        int StarterPen { get { return PenAt(QebMastery.Effective(this), StarterStage); } }
        public override string GetDescription() { return Descriptor.GetAttribute("Passive"); }
        public override string GetLevelText(int level)
        {
            int s = ParentObject == null ? 0 : StarterStage, e = ParentObject == null ? Math.Max(1, level) : QebMastery.EffectiveAt(this, level, s);
            return "Rank " + level + " (effective mastery " + e + ", stage " + s + "): +" + QebScale.StarterBonus(e, s) + " damage or ward; strikes x" + QebScale.StarterPct(s) + "%, +" + PenAt(e, s) + " penetration. Reach, cap and distance are fixed.";
        }
        public override void Register(GameObject Object, IEventRegistrar Registrar) { Registrar.Register(Command); base.Register(Object, Registrar); }
        public override bool WantEvent(int ID, int cascade) { return ID == CommandEvent.ID || ID == AfterGameLoadedEvent.ID || base.WantEvent(ID, cascade); }
        public override bool Mutate(GameObject GO, int Level = 1)
        {
            SetDisplayName(Descriptor.GetAttribute("Name"));
            bool r = base.Mutate(GO, Level); Ensure(GO); return r;
        }
        public override bool Unmutate(GameObject GO) { var id = ActivatedAbilityID; if (id != Guid.Empty) RemoveMyActivatedAbility(ref id, GO); ActivatedAbilityID = Guid.Empty; return base.Unmutate(GO); }
        public override bool HandleEvent(AfterGameLoadedEvent E) { Ensure(ParentObject); return base.HandleEvent(E); }
        void Ensure(GameObject owner)
        {
            if (owner == null) return;
            if (ActivatedAbilityID == Guid.Empty || owner.GetActivatedAbility(ActivatedAbilityID) == null)
                ActivatedAbilityID = AddMyActivatedAbility(Ability.GetAttribute("Name"), Command, "Monster Evolution", Description: Ability.GetAttribute("Effect"), Icon: "*", AffectedByWillpower: false, TickPerTurn: true, AIDisable: true, who: owner, UITileDefault: ConsoleLib.Console.Renderable.UITile(Ability.GetAttribute("Icon")));
        }
        public override bool HandleEvent(CommandEvent E) { if (E.Command == Command) { Activate(null); return false; } return base.HandleEvent(E); }
        public override bool FireEvent(Event E) { if (E.ID == Command) { Activate(null); return false; } return base.FireEvent(E); }
        [NonSerialized] bool active;
        // ---------------- shared builders (cast AND preview; pure) ----------------
        string FanRefusal(Cell c, Cell aim) { return aim == c || ApexGeo.Dist(c, aim) > 3 ? "choose a direction within 3." : null; }
        ApexShape FanShape(Cell c, Cell aim)
        {
            var shape = new ApexShape(c.ParentZone, 12);
            if (DescriptorID == "qeb.m.taotie.core") { var f = new LawFrame(c, ApexGeo.Angle(c, aim), 1); foreach (var y in new[] { -1, 0, 1 }) { var cell = f.At(1, y); if (cell != null && !cell.IsSolid()) shape.Add(cell, ApexShape.Main); } }
            else ApexGeo.Cone(shape, c, aim, 3, 45, ApexShape.Main);
            shape.Remove(c);
            return shape;
        }
        static int StepRange(string kind) { return kind == "starter.step" ? 2 : 1; }
        // Preview only: the pure path check (LawCombat.SafePath, used at cast, searches the same path and then moves).
        string StepRefusal(GameObject o, Cell c, Cell aim, int range) { return aim == c || ApexGeo.Dist(c, aim) > range || !LawCombat.PathExists(o, aim, range) ? "no checked clear path." : null; }
        // Starter fans strike hostiles and neutrals (ApexCombat.Hostiles = Discriminating) up to 3 in shape order.
        QebAreaRequest FanPreview(GameObject o)
        {
            var c = o.CurrentCell; string save = Ability.GetAttribute("Save");
            var q = new QebAreaRequest { Actor = o, Label = Ability.GetAttribute("Name"), Range = 3, Visible = true, Policy = QebPolicy.Discriminating, Cap = 3,
                Build = cur => FanShape(c, cur), Check = cur => FanRefusal(c, cur) };
            q.Notes(string.IsNullOrEmpty(save) ? "fan" : "fan (hinder: " + save + " save)", "", "", "", "");
            return q;
        }
        // A checked step: the destination is the whole "area"; nothing is struck there.
        QebAreaRequest StepPreview(GameObject o, string kind)
        {
            var c = o.CurrentCell; int range = StepRange(kind);
            var q = new QebAreaRequest { Actor = o, Label = Ability.GetAttribute("Name"), Range = range, Visible = true, Policy = QebPolicy.Protective, Cap = 1,
                Timing = kind == "starter.backstep" ? "one hostile left beside your start tile may be signet-hindered (Willpower save)" : null,
                Build = cur => { var s = new ApexShape(c.ParentZone, 1); if (cur != c) s.Add(cur, ApexShape.Main); return s; },
                Check = cur => StepRefusal(o, c, cur, range) };
            q.Notes("destination (ward on arrival)", "", "", "", "");
            return q;
        }
        public bool Activate(Cell aim)
        {
            var o = ParentObject; if (active || o == null || !ApexCombat.Alive(o) || ActivatedAbilityID == Guid.Empty || !IsMyActivatedAbilityUsable(ActivatedAbilityID, o)) return false;
            var evo = o.GetPart<QebEvolutionPart>(); if (evo != null && evo.Journal != "") return false;
            active = true; var cast = new QebCast();
            try
            {
                var c = o.CurrentCell; string kind = Kind; bool done; string msg;
                if (aim == null && o.IsPlayer())
                {
                    // v0.5.0 (K3, DL-08): the fan previews its exact cells and the steps their checked destination in
                    // QebAreaPicker (same builders as below); Escape/right click return null (free).
                    if (kind == "starter.brace") aim = c;
                    else aim = QebAreaPicker.Pick(kind == "starter.fan" ? FanPreview(o) : StepPreview(o, kind));
                }
                if (aim == null || aim.ParentZone != c.ParentZone) return false;
                var hit = new List<GameObject>(); ApexShape shape = null; cast.Open();
                if (kind == "starter.fan")
                {
                    if (FanRefusal(c, aim) != null) { ApexCombat.Note(o, Ability.GetAttribute("Name") + ": " + FanRefusal(c, aim)); return false; }
                    shape = FanShape(c, aim);   // the same builder the AoE preview draws (K3)
                    string type = Ability.GetAttribute("Damage"), save = Ability.GetAttribute("Save");
                    // review-kernel-fix F4: same admission as QebAreaPicker.Classify (important creatures are excluded
                    // before the cap of 3), so the confirmed preview and the resolved hit set agree.
                    foreach (var h in ApexCombat.Hostiles(o, shape, 3, true))
                    {
                        if (!ApexGeo.Clear(c, h.CurrentCell)) continue;
                        if (ApexCombat.Strike(o, h, type, ApexModes.Percent(ApexCombat.Roll(6, 10) + Bonus, QebScale.StarterPct(StarterStage)), 4 + StarterPen, Ability.GetAttribute("Name")) <= 0) continue;
                        hit.Add(h);
                        if (!h.IsImportant() && !LawCombat.Save(o, h, save, 12 + o.GetIntProperty("QebRank"), Ability.GetAttribute("Name")))
                            ApexCombat.Hinder(o, h, Ability.GetAttribute("Name"), 1, dv: save == "Agility" ? -2 : 0, av: save == "Toughness" ? -1 : 0, move: save == "Strength" ? 10 : 0);
                    }
                    if (DescriptorID == "qeb.m.taotie.core" && hit.Any(ApexCombat.Alive)) o.SetIntProperty(AppetiteProperty, Math.Min(AppetiteCap, o.GetIntProperty(AppetiteProperty) + 1));
                    done = true; msg = Ability.GetAttribute("Name") + ": " + hit.Count + " struck" + (DescriptorID == "qeb.m.taotie.core" ? " (appetite " + o.GetIntProperty(AppetiteProperty) + "/" + AppetiteCap + ")" : "") + ".";
                }
                else if (kind == "starter.brace")
                {
                    int appetite = o.GetIntProperty(AppetiteProperty); int pool = 5 + Bonus + (appetite > 0 ? 3 : 0);
                    done = ApexCombat.Ward(o, o, Ability.GetAttribute("Name"), "Physical", pool, 3);
                    if (done && appetite > 0) { if (appetite > 1) o.SetIntProperty(AppetiteProperty, appetite - 1); else o.RemoveIntProperty(AppetiteProperty); }
                    msg = done ? Ability.GetAttribute("Name") + ": " + pool + "-point impact ward." : Ability.GetAttribute("Name") + ": an existing ward cannot be refreshed.";
                }
                else
                {
                    int range = StepRange(kind);
                    var start = c;
                    bool moved = aim != c && ApexGeo.Dist(c, aim) <= range && LawCombat.SafePath(o, aim, range);
                    bool warded = moved && ApexCombat.Ward(o, o, Ability.GetAttribute("Name"), kind == "starter.step" ? "Physical" : "Mental", (kind == "starter.step" ? 5 : 6) + Bonus, 3);
                    if (moved && kind == "starter.backstep")
                    {
                        // Signet: the one hostile left adjacent to the start tile is hindered on a failed Willpower save (cap one signet).
                        var foe = start.GetLocalAdjacentCells().SelectMany(x => x.GetObjectsWithPart("Combat")).FirstOrDefault(x => ApexCombat.Alive(x) && ApexCombat.Hostile(o, x) && !x.IsImportant());
                        if (foe != null && !LawCombat.Save(o, foe, "Willpower", 12 + o.GetIntProperty("QebRank"), "signet")) { ApexCombat.Hinder(o, foe, "Written signet", 1, dv: -1); hit.Add(foe); }
                    }
                    done = moved; msg = moved ? Ability.GetAttribute("Name") + ": checked step" + (warded ? " and ward" : "") + "." : Ability.GetAttribute("Name") + ": no checked clear path.";
                }
                ApexCombat.Note(o, msg);
                if (!done) return false;
                cast.Pay(this, o, ActivatedAbilityID, Cooldown, int.Parse(Ability.GetAttribute("Energy")));
                // v0.5.2: the legacy sequence plays unless a renderer took this cast (H01).
                QebSafeFx.Post("law.starter", () => { if (!QebFxBus.Active || (QebFxEmit.CastStarter(this, Ability.GetAttribute("Id"), kind, Ability.GetAttribute("Damage"), o, c, aim, shape, hit) & QebFxTake.TechniqueParticles) == 0) QebLawVisuals.Starter(Ability.GetAttribute("Id"), o, shape, hit); });
                return true;
            }
            catch (Exception e) { MetricsManager.LogWarning("QEB starter " + DescriptorID + ": " + e); return cast.Broke(this, o, ActivatedAbilityID, Cooldown, int.Parse(Ability.GetAttribute("Energy")), Ability.GetAttribute("Name")); }
            finally { active = false; }
        }
    }
}
