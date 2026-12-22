using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Effects;
using QudEvolutionBenchmark;

namespace QudEvolutionBenchmark
{
    // Per-cast context handed to a lineage law. Never stored.
    public sealed class ApexCast
    {
        public GameObject Actor;
        public XRL.World.Parts.Mutation.QebCultivationOrgan Organ;
        public ApexLineage Lineage;
        public ApexTechnique Technique;
        public int Stage, Rank;
        public Cell Origin { get { return Actor.CurrentCell; } }
        public Zone Zone { get { return Actor.CurrentCell.ParentZone; } }
        public QebApexField Field { get { return Organ.Field; } }
        // Rank is the organ's effective mastery E (QebMastery.Effective, DL-03), never the bare native Level.
        // Bonus keeps the v0.4 additive term (its saturation is the floor); C-02 curves multiply on top (QebScale).
        public int Bonus(int perRank, int cap) { return Math.Min(cap, Math.Max(0, Rank - 1) * perRank); }
    }

    // Transient Dao Domain record. Deliberately NOT serialized: a load never restores
    // geometry, never replays a beat and never refunds a committed cost.
    // v0.5.0 (K2, ARCHITECTURE 2.5): Shape is a sovereign disc of Radius around Anchor; the lineage law draws
    // its pattern roles inside it and every other disc cell is Body ground (no Safe cells). Per-creature memory
    // is keyed by GameObject reference (no ID strings) and bounded by QebDomain.MarkCap; once-gates are long
    // keys with no 256 ceiling. BeatHit is the set struck this beat (the base Body pass never repeats them) and
    // Ledger/Source tie every packet to the caster's per-turn beat ledger (K-07).
    public sealed class QebApexField
    {
        public string FieldId, ZoneId, Name, Lineage;
        public GameObject Owner;
        public Zone Zone;
        public Cell Anchor;
        public double Facing;
        public ApexShape Shape;
        public int Tier, BeatsTotal, BeatsLeft, Serial, Beat, Charges, MaxCharges, Temper, TemperCap, TargetCap, Low, High;
        public bool Manifested, Consumed, Enhanced;
        public readonly List<Cell> Nodes = new List<Cell>();
        public readonly List<double> Lanes = new List<double>();
        public readonly List<string> LaneFamilies = new List<string>();
        public readonly QebTargets<int> Marks = new QebTargets<int>();
        public readonly QebTargets<int> Immune = new QebTargets<int>();
        public readonly HashSet<long> Once = new HashSet<long>();
        public readonly QebTargets<bool> Inside = new QebTargets<bool>();
        public readonly HashSet<GameObject> Pending = new HashSet<GameObject>();
        public readonly List<GameObject> Exposed = new List<GameObject>();
        public byte OwnerRole;
        // v0.5.0 sovereign-disc state (transient).
        public int Radius, Terrain, Source, TerrainCursor; public bool Pierce, Follow; public QebPolicy Policy; public string Element;
        public QebDomainLedger Ledger; public QebBudget Budget;
        public readonly List<GameObject> Census = new List<GameObject>(64);
        public readonly HashSet<GameObject> BeatHit = new HashSet<GameObject>();
        public readonly List<Cell> TerrainCells = new List<Cell>(64);
        // v0.5.2 QebFxBus (transient, presentation only): event id, overlay ownership token, last announced anchor.
        public int FxId, FxOverlay, FxSeen; public Cell FxAnchor;
        public int Mark(GameObject o, int add, int cap)
        {
            int v; Marks.TryGetValue(o, out v); v = Math.Min(cap, v + add);
            if (Marks.Count < QebDomain.MarkCap || Marks.ContainsKey(o)) Marks[o] = v; return v;
        }
        public int MarkOf(GameObject o) { int v; return o != null && Marks.TryGetValue(o, out v) ? v : 0; }
        public bool First(int kind, GameObject o = null, int extra = 0) { return Once.Add(QebDomain.Key(kind, o, extra)); }
        // Pattern length scaled from the v0.4 tier lengths to this disc (never shorter than the legacy length;
        // the territory clips anything past the rim).
        public int Span(int legacy) { return Math.Min(Math.Max(legacy, Radius), Math.Max(legacy, legacy * Radius / 7)); }
        public bool Pattern(Cell c) { return Shape != null && Shape.Is(c, ApexShape.PatternRoles); }
    }

    public sealed class QebApexWindup
    {
        public ApexShape Shape;
        public bool Assisted, Enhanced;
        public int ResolveAt, Cap, Low, High;
        public Cell Target, Center;
        public string Label;
        public QebApexField Consumed;
        public int FxId, FxOverlay, FxSeen;   // v0.5.2 QebFxBus (transient, presentation only)
    }
}

namespace XRL.World.Parts.Mutation
{
    // One trainable cultivation organ per Apex lineage. It owns four individually
    // tracked native activated abilities, unlocked by form rank 1/2/3/5. All grants
    // are idempotent: Sync never duplicates a handle and preserves existing GUIDs.
    [Serializable]
    public abstract class QebCultivationOrgan : BaseMutation, IQebTechniqueOrgan, IQebNpcOrgan
    {
        public abstract string LineageKey { get; }
        public Guid SignatureID = Guid.Empty, SupportID = Guid.Empty, DomainAbilityID = Guid.Empty, UltimateID = Guid.Empty;
        public int SchemaVersion = 1;
        [NonSerialized] public QebApexField Field;
        [NonSerialized] public QebApexWindup Windup;
        [NonSerialized] int serial;
        [NonSerialized] bool active;
        [NonSerialized] Cell lastCell;
        [NonSerialized] public bool NextVerdictOutlet;
        [NonSerialized] HashSet<GameObject> chargedBy;
        // v0.3.1 passive Domain: transient only. The preference itself is the named
        // native int property ApexModes.PassiveProperty mirrored by the toggle state.
        [NonSerialized] int passiveWarm;
        [NonSerialized] string passiveZone, passiveLabelState;
        [NonSerialized] bool passiveSuspended;
        [NonSerialized] Cell passiveCenter;
        [NonSerialized] Zone passiveZoneObj;
        [NonSerialized] ApexShape passiveAura;
        [NonSerialized] public int PassivePulses, LastPassiveHits;
        // v0.5.0 transient caches (safe to lose on load): one cast context per slot (re-entrancy safe: a packet
        // landing mid-cast never rewrites another slot's context), passive handle, census, hit list and source.
        [NonSerialized] ApexCast[] contexts;
        [NonSerialized] Guid passiveGuid;
        [NonSerialized] int passiveSource;
        [NonSerialized] List<GameObject> passiveCensus, passiveHit;
        // v0.5.2 QebFxBus (transient, presentation only): passive-rim overlay token and last announced rim state.
        [NonSerialized] public int FxPassive, FxPassiveSeen;
        [NonSerialized] public Cell FxPassiveAt;
        HashSet<GameObject> ChargedBy { get { return chargedBy ?? (chargedBy = new HashSet<GameObject>()); } }

        public ApexLineage Lineage { get { return QebApexData.Lineage(LineageKey); } }
#if !VERSION_1_0
        // v0.6.1.5 (game 2.0.213): BaseMutation.SetDisplayName was removed; display names now come from the
        // MutationEntry or an override of GetDisplayName(DisplayNameRequest). The name set in Mutate is cached
        // (never saved) and recomputed from the organ's own data after a load.
        [NonSerialized] string qebDisplayName;
        protected void SetDisplayName(string name) { qebDisplayName = name; }
        protected string QebDynamicDisplayName() { return Lineage.OrganName; }
        protected override void GetDisplayName(DisplayNameRequest Request)
        {
            string name = qebDisplayName;
            if (string.IsNullOrEmpty(name)) { try { name = qebDisplayName = QebDynamicDisplayName(); } catch (Exception) { name = null; } }
            if (Request.Base && !string.IsNullOrEmpty(name)) { Request.Builder.Append(name); Request.Base = false; }
            base.GetDisplayName(Request);
        }
#endif
        public ApexLaw Law { get { return ApexLaw.For(LineageKey); } }
        // v0.4.0: current-owner/profile validation. On the Apex path the stage is the form
        // rank; after a Holy/Demonic fork from Apex Stage 1 the organ stays frozen at Stage 1
        // (signature kept with its GUID/cooldown; later Apex techniques never unlock).
        public int Stage { get { return ParentObject == null ? 0 : StageFor(ParentObject); } }
        int StageFor(GameObject owner)
        {
            int rank = owner.GetIntProperty("QebRank"); var evo = owner.GetPart<QebEvolutionPart>(); var l = Lineage;
            if (evo == null && l != null && !owner.IsPlayer()) return QebNpcCombat.ApexStage(owner, l.Branch);   // v0.6.3: wild NPC stage provider
            if (evo == null || l == null || rank <= 1) return rank;
            return evo.CurrentPath == l.Branch ? rank : Math.Min(rank, 1);
        }
        // Commands are cached on the lineage at load (ApexLineage.Command0..3, PassiveCommand): no per-event strings.
        static string Command(ApexTechnique t) { return "qeb.cmd.apex." + t.Id.Split('.')[2] + "." + t.Slot; }
        string Cmd(int slot) { var l = Lineage; return l == null ? null : l.Command(slot); }
        Guid Handle(int slot) { return slot == 0 ? SignatureID : slot == 1 ? SupportID : slot == 2 ? DomainAbilityID : UltimateID; }
        void SetHandle(int slot, Guid id) { if (slot == 0) SignatureID = id; else if (slot == 1) SupportID = id; else if (slot == 2) DomainAbilityID = id; else UltimateID = id; }
        public Guid HandleFor(string slot) { return Handle("spdu".IndexOf(slot)); }

        public override string GetDescription() { return Describe(Lineage, Stage); }
        // Native "this rank / next rank" panels pass a native level: describe its effective mastery at this stage.
        public override string GetLevelText(int level) { int s = Stage; return LevelText(Lineage, QebMastery.EffectiveAt(this, level, s), s); }

        public static string Describe(ApexLineage l, int stage)
        {
            if (l == null) return "Cultivation organ.";
            var lines = new List<string> { l.OrganName + ": a trainable cultivation organ. Its four techniques unlock by transformation and each keeps its own native ability handle and cooldown." };
            foreach (var t in l.Techniques)
                lines.Add((stage >= t.Unlock ? "[unlocked] " : "[transformation " + t.Unlock + "] ") + t.Name + " - " + ApexLaw.For(l.Key).Summary(t.Slot) + " Energy " + t.Energy + ", cooldown " + (t.Slot == "d" ? string.Join("/", t.Cooldown) : t.Cooldown[0].ToString()) + ".");
            var d = l.Domain;
            lines.Add("Every Dao Domain is a sovereign disc centred on you (radius " + QebDomain.Radius(3, false) + "/" + QebDomain.Radius(4, false) + "/" + QebDomain.Radius(5, false) + ", " + QebDomain.EnhancedRadius + " Enhanced; walls belong to it" + (l.Pierce ? " and its law passes through them" : "; creatures need line of sight from its centre") + "). You choose only the facing of its law's pattern; every other cell of the disc is base ground that still strikes for " + QebDomain.BasePercent + "%. " + (l.Follow ? "It moves with you." : "It stays anchored where it rose (dormant beyond its radius + " + QebDomain.TetherSlack + ", gone if you leave the zone).") + " Policy: " + QebDomain.PolicyName(d.Policy) + (d.Terrain > 0 ? ", terrain tier " + d.Terrain : "") + ".");
            lines.Add("Transformation 4 develops the Domain (larger disc, more beats and targets). OMP training adds bounded potency; evolution resets rank to 1 without removing techniques.");
            var spec = ApexModes.Passive(l.Key);
            lines.Add((stage >= ApexModes.PassiveUnlock ? "[unlocked] " : "[transformation 5] ") + "Enhanced Domain - at transformation 5 the Domain manifests Enhanced: " + ApexLaw.For(l.Key).EnhancedSummary() + " (radius " + QebDomain.EnhancedRadius + ", up to " + QebDomain.EnhancedCap + " targets per beat, " + QebDomain.EnhancedBeats + "+ beats, +25% beat damage; a Domain-assisted ultimate drawing it reaches " + QebDomain.AssistedUltimateRadius + " and gains +" + QebDomain.EnhancedAssistedExtraTargets + " targets, +15% damage).");
            if (spec != null) lines.Add((stage >= ApexModes.PassiveUnlock ? "[unlocked] " : "[transformation 5] ") + ApexModes.PassiveLabel + " (" + spec.Name + ") - a native ON/OFF toggle: while ON, " + spec.Effect + ". Suspended while a Domain or ultimate is active; it resumes two turns after. Toggling is free and never pulses.");
            return string.Join("\n", lines);
        }
        // `level` is the effective mastery E described (C-02, SCALING.md): the v0.4 additive terms, then the stage
        // and mastery curves of QebScale.
        public static string LevelText(ApexLineage l, int level, int stage)
        {
            int e = Math.Max(1, level), extra = e - 1;
            return "Effective mastery " + e + " at transformation " + stage + ": signature +" + Math.Min(6, 2 * extra) + " damage then x" + QebScale.SignaturePct(stage, e) + "%, +" + QebScale.TargetBonus(e) + " targets, +" + QebScale.PenBonus(e) + " penetration; support +" + Math.Min(9, 3 * extra) + " ward then x" + QebScale.WardPct(stage, e) + "%; Domain beat +" + Math.Min(3, extra) + " then x" + QebScale.DomainPct(e) + "%, +" + QebScale.DomainBeats(e) + " beats; ultimate +" + Math.Min(9, 3 * extra) + " then x" + QebScale.UltimatePct(e) + "%; riders x" + QebScale.SeverityPct(stage, e) + "% severity, +" + QebScale.SeverityTurns(stage, e) + " turns. Cooldowns and Domain geometry stay form-based.";
        }

        public override void Register(GameObject Object, IEventRegistrar Registrar)
        {
            var l = Lineage;
            if (l != null) { for (int i = 0; i < 4; i++) Registrar.Register(l.Command(i)); Registrar.Register(l.PassiveCommand); }
            base.Register(Object, Registrar);
        }
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == CommandEvent.ID || ID == EndTurnEvent.ID || ID == TookDamageEvent.ID || ID == AfterGameLoadedEvent.ID || base.WantEvent(ID, cascade);
        }
        public override bool Mutate(GameObject GO, int Level = 1)
        {
            SetDisplayName(Lineage.OrganName);
            bool result = base.Mutate(GO, Level);
            Sync(GO, true);
            return result;
        }
        public override bool Unmutate(GameObject GO)
        {
            Cancel("organ removed");
            for (int i = 0; i < 4; i++) { var id = Handle(i); if (id != Guid.Empty) RemoveMyActivatedAbility(ref id, GO); SetHandle(i, Guid.Empty); }
            RemovePassive(GO);
            return base.Unmutate(GO);
        }
        public override void ObjectLoaded() { base.ObjectLoaded(); Field = null; Windup = null; active = false; contexts = null; ResetPassiveTransient(); }
        void ResetPassiveTransient() { passiveWarm = 0; passiveZone = null; passiveLabelState = null; passiveSuspended = false; passiveCenter = null; passiveAura = null; passiveZoneObj = null; passiveGuid = Guid.Empty; }

        // Idempotent technique grant/removal for the current form rank. Newly created
        // handles begin on a bounded settling cooldown; retained handles are untouched.
        public void Sync(GameObject owner = null, bool settle = true)
        {
            owner = owner ?? ParentObject; var l = Lineage; if (owner == null || l == null) return;
            int stage = StageFor(owner);
            var abilities = owner.GetPart<ActivatedAbilities>();
            for (int i = 0; i < 4; i++)
            {
                var t = l.Techniques[i]; var id = Handle(i);
                if (stage >= t.Unlock)
                {
                    if (id == Guid.Empty || owner.GetActivatedAbility(id) == null)
                    {
                        id = AddMyActivatedAbility(t.Name, l.Command(i), "Monster Evolution", Description: ApexLaw.For(l.Key).Text(t.Slot), Icon: "*", AffectedByWillpower: false, TickPerTurn: true, AIDisable: true, who: owner, UITileDefault: ConsoleLib.Console.Renderable.UITile(t.Icon));
                        SetHandle(i, id);
                        if (settle && id != Guid.Empty) CooldownMyActivatedAbility(id, Math.Min(10, t.CooldownAt(stage)), owner);
                    }
                }
                else if (id != Guid.Empty) { RemoveMyActivatedAbility(ref id, owner); SetHandle(i, Guid.Empty); }
                // Retained handles keep their GUID and cooldown; only the native description text is refreshed.
                var kept = Handle(i) == Guid.Empty ? null : owner.GetActivatedAbility(Handle(i));
                if (kept != null) kept.Description = ApexLaw.For(l.Key).Text(t.Slot);
                // Remove any stray duplicate handle for this command (migration/restoration safety).
                if (abilities != null && abilities.AbilityByGuid != null)
                {
                    string cmd = l.Command(i); var keep = Handle(i);
                    foreach (var stray in abilities.AbilityByGuid.Where(x => x.Value != null && x.Value.Command == cmd && x.Key != keep).Select(x => x.Key).ToList())
                    { var g = stray; RemoveMyActivatedAbility(ref g, owner); }
                }
            }
            SyncPassive(owner, stage);
        }

        // ---------------- v0.3.1 passive Dao Domain (native toggle) ----------------
        string PassiveCmd { get { var l = Lineage; return l != null ? l.PassiveCommand : ApexModes.PassiveCommand(LineageKey); } }
        // Cached handle (found by command; no saved field may be added): no closure or scan per turn once found.
        public ActivatedAbilityEntry PassiveEntry(GameObject owner = null)
        {
            owner = owner ?? ParentObject; if (owner == null) return null; string cmd = PassiveCmd;
            if (passiveGuid != Guid.Empty)
            {
                var e = owner.GetActivatedAbility(passiveGuid);
                if (e != null && e.Command == cmd) return e;
                passiveGuid = Guid.Empty;
            }
            var aa = owner.GetPart<ActivatedAbilities>();
            if (aa == null || aa.AbilityByGuid == null) return null;
            foreach (var kv in aa.AbilityByGuid) if (kv.Value != null && kv.Value.Command == cmd) { passiveGuid = kv.Key; return kv.Value; }
            return null;
        }
        public Guid PassiveHandle { get { var e = PassiveEntry(); return e == null ? Guid.Empty : e.ID; } }
        public bool PassivePreferred { get { return ParentObject != null && ParentObject.GetIntProperty(ApexModes.PassiveProperty) == 1; } }
        public bool PassiveEligible
        {
            get { var o = ParentObject; return o != null && Stage >= ApexModes.PassiveUnlock && PassivePreferred && (o.IsPlayer() || ApexModes.DiagnosticNonPlayerPassive) && ApexCombat.Alive(o) && !o.CurrentCell.ParentZone.IsWorldMap() && PassiveEntry(o) != null; }
        }
        public bool PassiveShown { get { return Field == null && Windup == null && !passiveSuspended && PassiveEligible; } }
        public bool HasPresentation { get { return Field != null || Windup != null || PassiveShown; } }
        public string PassiveState { get { return !PassivePreferred ? "OFF" : (Field != null || Windup != null || passiveSuspended) ? "SUSPENDED" : "ON"; } }
        // Passive territory: a Body-filled disc of the passive radius (5) that always follows the caster; one cached
        // shape re-centred in place when the caster moves (the overlay calls this every frame).
        public ApexShape PassiveAura()
        {
            var o = ParentObject; var spec = ApexModes.Passive(LineageKey); var l = Lineage;
            if (o == null || o.CurrentCell == null || spec == null) return null;
            var c = o.CurrentCell;
            if (passiveAura == null || passiveAura.Zone != c.ParentZone) { passiveAura = ApexShape.Disc(c, spec.Radius, l != null && l.Pierce); passiveCenter = null; }
            if (passiveCenter != c) { passiveAura.Reset(c, spec.Radius); QebDomain.Fill(passiveAura); passiveCenter = c; }
            return passiveAura;
        }
        void SyncPassive(GameObject owner, int stage)
        {
            var aa = owner.GetPart<ActivatedAbilities>(); string cmd = PassiveCmd; var spec = ApexModes.Passive(LineageKey); var l = Lineage;
            var existing = aa == null || aa.AbilityByGuid == null ? new List<Guid>() : aa.AbilityByGuid.Where(x => x.Value != null && x.Value.Command == cmd).Select(x => x.Key).ToList();
            if (stage < ApexModes.PassiveUnlock || spec == null || l == null) { RemovePassive(owner); return; }
            bool on = owner.GetIntProperty(ApexModes.PassiveProperty) == 1;
            Guid keep = existing.Count > 0 ? existing[0] : Guid.Empty;
            foreach (var extra in existing.Skip(1).ToList()) { var g = extra; RemoveMyActivatedAbility(ref g, owner); }
            if (keep == Guid.Empty)
            {
                string icon = l.Domain.Icon;
                keep = AddMyActivatedAbility(ApexModes.PassiveLabel + " [" + (on ? "ON" : "OFF") + "]", cmd, "Monster Evolution", Description: PassiveDescription(spec), Icon: "*",
                    Toggleable: true, DefaultToggleState: on, AffectedByWillpower: false, TickPerTurn: false, AIDisable: true, who: owner,
                    UITileDefault: ConsoleLib.Console.Renderable.UITile(icon, 'K', 'y'), UITileToggleOn: ConsoleLib.Console.Renderable.UITile(icon, 'Y', 'W'));
            }
            if (keep == Guid.Empty) return;
            passiveGuid = keep;
            var entry = owner.GetActivatedAbility(keep);
            if (entry != null) { entry.Description = PassiveDescription(spec); if (entry.ToggleState != on) ToggleMyActivatedAbility(keep, owner, Silent: true, SetState: on); }
            passiveLabelState = null; UpdatePassiveLabel(owner);
        }
        static string PassiveDescription(ApexPassiveSpec spec)
        {
            return "Toggle " + spec.Name + " ON or OFF. While ON and you are not sustaining a Domain or ultimate, " + spec.Effect + ". The aura is a radius-" + spec.Radius + " disc that follows you and is far weaker than your Domain. Effective mastery 3+ adds one more target (one more per further 6 mastery, at most +3) and mastery adds up to +5 damage. Toggling costs no energy and never triggers a pulse; the preference persists through saves. Inactive on the world map.";
        }
        void RemovePassive(GameObject owner)
        {
            if (owner == null) return;
            var aa = owner.GetPart<ActivatedAbilities>(); string cmd = PassiveCmd;
            if (aa != null && aa.AbilityByGuid != null)
                foreach (var g0 in aa.AbilityByGuid.Where(x => x.Value != null && x.Value.Command == cmd).Select(x => x.Key).ToList()) { var g = g0; RemoveMyActivatedAbility(ref g, owner); }
            if (owner.GetIntProperty(ApexModes.PassiveProperty) != 0) owner.RemoveIntProperty(ApexModes.PassiveProperty);
            ResetPassiveTransient(); QebApexVisuals.Forget(this);
            if (QebFxBus.Active) QebFxEmit.ApexPassive(this, false);   // H08: a shown rim is announced hidden
        }
        void UpdatePassiveLabel(GameObject owner)
        {
            var e = PassiveEntry(owner); if (e == null) return;
            string state = PassiveState; if (state == passiveLabelState) return;
            passiveLabelState = state;
            SetMyActivatedAbilityDisplayName(e.ID, ApexModes.PassiveLabel + " [" + state + "]", owner);
        }
        // Native toggle command handler (the native convention: the owning part flips
        // ToggleState). Free; resets the pulse interval so toggling never attacks.
        public bool TogglePassive()
        {
            var owner = ParentObject; var spec = ApexModes.Passive(LineageKey);
            if (owner == null || spec == null) return false;
            var e = PassiveEntry(owner);
            if (Stage < ApexModes.PassiveUnlock || e == null) { ApexCombat.Note(owner, ApexModes.PassiveLabel + " awakens only at the fifth transformation."); return false; }
            bool on = !PassivePreferred;
            if (on) owner.SetIntProperty(ApexModes.PassiveProperty, 1); else owner.RemoveIntProperty(ApexModes.PassiveProperty);
            ToggleMyActivatedAbility(e.ID, owner, Silent: true, SetState: on);
            passiveWarm = 0; passiveZone = null; passiveZoneObj = null; passiveSuspended = Field != null || Windup != null;
            UpdatePassiveLabel(owner);
            ApexCombat.Note(owner, ApexModes.PassiveLabel + " (" + spec.Name + ") is now " + PassiveState + (on && passiveSuspended ? ": it waits until your Domain or ultimate ends." : "."));
            if (on) QebApexVisuals.Track(this); else QebApexVisuals.Forget(this);
            if (QebFxBus.Active) QebFxEmit.ApexPassive(this, true);
            return true;
        }
        // One passive step per owner turn, after Domain beats and ultimate resolution.
        void PassiveTick(bool wasActive)
        {
            var owner = ParentObject; var spec = ApexModes.Passive(LineageKey);
            if (owner == null || spec == null) return;
            UpdatePassiveLabel(owner);
            if (!PassiveEligible) { passiveWarm = 0; passiveSuspended = false; passiveZone = null; passiveZoneObj = null; return; }
            if (wasActive || Field != null || Windup != null) { passiveWarm = 0; passiveSuspended = true; return; }
            if (passiveSuspended)
            {
                passiveSuspended = false; passiveWarm = 0;
                UpdatePassiveLabel(owner);
                ApexCombat.Note(owner, spec.Name + " resumes around you.");
                QebApexVisuals.Track(this);
            }
            // Zone crossing (object or id) restarts the interval: no arrival pulse.
            var zoneObj = owner.CurrentCell.ParentZone; string zone = zoneObj.ZoneID;
            if (passiveZoneObj != zoneObj || passiveZone != zone) { passiveZoneObj = zoneObj; passiveZone = zone; passiveWarm = 0; QebApexVisuals.Track(this); return; }
            if (++passiveWarm < spec.Interval) return;
            passiveWarm = 0; QebApexVisuals.Track(this);   // idempotent; restores the ring after any overlay reset
            var c = Context(2); var aura = PassiveAura(); if (aura == null) return;
            var census = passiveCensus ?? (passiveCensus = new List<GameObject>(32));
            var hit = passiveHit ?? (passiveHit = new List<GameObject>(8)); hit.Clear();
            QebDomain.Census(aura, 0, census);
            if (passiveSource == 0) passiveSource = QebDomainLedger.NewSource();
            LastPassiveHits = ApexModes.Pulse(c, spec, aura, census, QebDomainLedger.For(owner), passiveSource, hit); PassivePulses++;
            QebSafeFx.Post("apex.passive", () => { if (hit.Count > 0 && (!QebFxBus.Active || (QebFxEmit.ApexPulse(c, hit) & QebFxTake.PassiveParticles) == 0)) QebApexVisuals.PassivePulse(c, hit); });   // H09
        }
        public int HandleCount() { int n = 0; for (int i = 0; i < 4; i++) if (Handle(i) != Guid.Empty && ParentObject.GetActivatedAbility(Handle(i)) != null) n++; return n; }
        public bool Quiescent { get { return Field == null && Windup == null; } }

        public override bool HandleEvent(AfterGameLoadedEvent E)
        {
            Field = null; Windup = null; ResetPassiveTransient(); QebApexVisuals.Forget(this);
            Sync(ParentObject, true);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(CommandEvent E)
        {
            var l = Lineage;
            if (l != null) { string cmd = E.Command; for (int i = 0; i < 4; i++) if (cmd == l.Command(i)) { Activate(i, null); return false; } if (cmd == l.PassiveCommand) { TogglePassive(); return false; } }
            return base.HandleEvent(E);
        }
        public override bool FireEvent(Event E)
        {
            // CommandEvent.Send fires this legacy event first. Consuming it (false)
            // prevents the modern dispatch from casting a second time.
            var l = Lineage;
            if (l != null) { string cmd = E.ID; for (int i = 0; i < 4; i++) if (cmd == l.Command(i)) { Activate(i, null); return false; } if (cmd == l.PassiveCommand) { TogglePassive(); return false; } }
            return base.FireEvent(E);
        }

        public ApexCast Context(int slot)
        {
            var all = contexts ?? (contexts = new ApexCast[4]);
            var c = all[slot] ?? (all[slot] = new ApexCast());
            c.Actor = ParentObject; c.Organ = this; c.Lineage = Lineage; c.Technique = c.Lineage.Techniques[slot]; c.Stage = Stage; c.Rank = Math.Max(1, QebMastery.Effective(this));
            return c;
        }
        // Public engine/test entry: aim == null uses the native UI pickers.
        public bool Activate(int slot, ApexAim aim)
        {
            var actor = ParentObject; var l = Lineage;
            if (active || actor == null || l == null || !ApexCombat.Alive(actor)) return false;
            var t = l.Techniques[slot]; var id = Handle(slot);
            if (Stage < t.Unlock || id == Guid.Empty || !IsMyActivatedAbilityUsable(id, actor)) return false;
            var evolution = actor.GetPart<QebEvolutionPart>();
            if (evolution != null && evolution.Journal != "") return false;
            active = true;
            var scope = QebScale.Enter(Stage, QebMastery.Effective(this));   // C-02 rider/mental scope, restored in finally
            var cast = new QebCast();
            try
            {
                var c = Context(slot); var law = Law;
                // v0.5.0 (K3, DL-08): the player's signature point, Domain facing and ultimate point go through
                // QebAreaPicker, which draws the exact shape from the same builders the cast resolves with (signature:
                // ApexLaw.SignatureShape; Domain/ultimate: below); supports keep the law's own aim (QebApexLaws).
                if (aim == null) aim = !actor.IsPlayer() || slot == 1 ? law.Aim(c) : ApexAim.At(QebAreaPicker.Pick(slot == 0 ? law.SignaturePreview(c) : slot == 2 ? DomainPreview(c) : UltimatePreview(c)));
                if (aim == null) return false; // cancelled: free
                // Engine-side validation independent of the picker: same zone, range and clear line.
                if (aim.Cell == null || aim.Cell.ParentZone != c.Zone || (slot == 0 && (ApexGeo.Dist(c.Origin, aim.Cell) > 6 || !ApexGeo.Clear(c.Origin, aim.Cell))))
                { ApexCombat.Note(actor, t.Name + ": choose a visible point within reach."); return false; }
                Cell fxFrom = QebFxBus.Active ? actor.CurrentCell : null;   // v0.5.2: pre-cast cell for the effect bus only
                cast.Open();
                ApexOutcome outcome = slot == 0 ? law.Signature(c, aim) : slot == 1 ? law.Support(c, aim) : slot == 2 ? CastDomain(c, aim) : CastUltimate(c, aim);
                if (outcome == null || !outcome.Committed)
                {
                    if (outcome != null && outcome.Reason != null) ApexCombat.Note(actor, t.Name + ": " + outcome.Reason);
                    return false;
                }
                cast.Pay(this, actor, id, t.CooldownAt(c.Stage), t.Energy);
                if (outcome.Message != null) ApexCombat.Note(actor, outcome.Message);
                // v0.5.2: the legacy sequence plays unless a renderer took this cast (H01).
                QebSafeFx.Post("apex.cast", () => { if (!QebFxBus.Active || (QebFxEmit.CastApex(c, t, outcome, fxFrom, aim.Cell) & QebFxTake.TechniqueParticles) == 0) QebApexVisuals.Play(c, t, outcome); });
                return true;
            }
            catch (Exception e) { MetricsManager.LogWarning("QEB apex " + t.Id + ": " + e); return cast.Broke(this, actor, id, t.CooldownAt(Stage), t.Energy, t.Name); }
            finally { active = false; QebScale.Exit(scope); }
        }

        ApexOutcome CastDomain(ApexCast c, ApexAim aim)
        {
            // v0.3.1: the Domain always rises from the caster's own tile. The aimed cell
            // only chooses the facing (the front the Domain projects toward).
            var anchor = c.Origin; var facingPoint = aim.Cell;
            var refusal = DomainRefusal(c, facingPoint); if (refusal != null) return ApexOutcome.Reject(refusal);
            // The same geometry the AoE preview draws (K3); cast-only identity, ledger and budget are added here.
            var f = PlanField(c, anchor, facingPoint);
            f.FieldId = Guid.NewGuid().ToString("N"); f.Source = QebDomainLedger.NewSource(); f.Ledger = QebDomainLedger.For(c.Actor);
            f.BeatsLeft = f.BeatsTotal; f.Budget = QebDomain.BeatBudget(f.TargetCap);
            bool enhanced = f.Enhanced;
            if (f.Shape.Cells.Count < 4) return ApexOutcome.Reject("not enough ground around you for the Domain.");
            QebDomain.TerrainCells(f.Shape, f.Terrain, ApexShape.AnyRole, f.TerrainCells);
            QebCast.Effect(); Field = f; f.Serial = serial;
            lastCell = c.Origin;
            QebSafeFx.Post("apex.track", () => QebApexVisuals.Track(this));
            QebSafeFx.Post("apex.domain.open", () => { if (QebFxBus.Active) { QebFxEmit.ApexDomainOpened(c, f); QebFxEmit.ApexPassive(this, false); } });   // H02, then H08: the Domain suspends the rim at once
            return new ApexOutcome { Committed = true, Shape = f.Shape, Field = f, Message = f.Name + " claims the ground around you (radius " + f.Radius + ", " + f.Shape.Cells.Count + " cells, " + f.BeatsTotal + " beats, up to " + f.TargetCap + " per beat, " + QebDomain.PolicyName(f.Policy) + (f.Follow ? "; it moves with you" : "") + ")" + (enhanced && PassivePreferred ? "; your passive Domain is suspended until it ends" : "") + ". The first beat follows your next action." };
        }
        // ---------------- shared Domain/ultimate builders (cast AND preview; pure: no RNG, no events, no state) ----------------
        string DomainRefusal(ApexCast c, Cell facingPoint)
        {
            if (Field != null) return "a Domain is already manifest.";
            if (Windup != null) return "a technique is gathering.";
            var anchor = c.Origin;
            if (anchor == null || anchor.ParentZone != c.Zone) return "you cannot raise a Domain here.";
            if (facingPoint == null || facingPoint.ParentZone != c.Zone || ApexGeo.Dist(anchor, facingPoint) > 8) return "choose a facing within 8; the Domain rises from your own tile.";
            return null;
        }
        // A transient field with the full cast geometry: contract floors over the catalog row (DL-07), the disc, the
        // lineage pattern (Law.BuildField writes only this field) and Body ground. No identity, ledger or budget.
        // Facing convention (review-kernel-fix F5, kept deliberately): Apex Facing points from the facing point back
        // to the caster (Angle(facingPoint, anchor)); every Apex law builds its offensive lanes on Facing + PI,
        // i.e. toward the cursor and the picker arrow, and its refuge/gap/lee on Facing (the caster's back). The
        // law organ stores Angle(anchor, facing) instead; flipping either side alone would mirror every Apex pattern.
        QebApexField PlanField(ApexCast c, Cell anchor, Cell facingPoint)
        {
            bool enhanced = c.Stage >= ApexModes.PassiveUnlock;
            int tier = Math.Max(3, Math.Min(5, c.Stage));
            var t = c.Technique; var l = c.Lineage;
            var f = new QebApexField
            {
                Owner = c.Actor, Zone = c.Zone, ZoneId = c.Zone.ZoneID, Anchor = anchor, Name = (enhanced ? "Enhanced " : "") + t.Name, Lineage = LineageKey,
                Facing = facingPoint == anchor ? DefaultFacing(c) : ApexGeo.Angle(facingPoint, anchor), Tier = tier,
                // C-02 (SCALING.md row 3): K2 already enlarged disc/targets/beats by tier, so E adds at most +3 beats
                // and a modest DomainPct on the beat roll (no second stage multiplier).
                BeatsTotal = Math.Max(t.ByTier(t.Beats, tier) + (enhanced ? ApexModes.EnhancedExtraBeats : 0), QebDomain.Beats(tier, enhanced)) + QebScale.DomainBeats(c.Rank),
                TargetCap = Math.Max(t.ByTier(t.Caps, tier) + (enhanced ? ApexModes.EnhancedExtraTargets : 0), QebDomain.Cap(tier, enhanced)),
                Low = ApexModes.Percent(t.ByTier(t.Low, tier) + c.Bonus(1, 3), QebScale.DomainPct(c.Rank)), High = ApexModes.Percent(t.ByTier(t.High, tier) + c.Bonus(1, 3), QebScale.DomainPct(c.Rank)), Enhanced = enhanced,
                Radius = QebDomain.Radius(tier, enhanced), Policy = t.Policy, Terrain = t.Terrain, Element = string.IsNullOrEmpty(t.Element) ? "Physical" : t.Element,
                Pierce = l.Pierce, Follow = l.Follow
            };
            if (enhanced) { f.Low = ApexModes.Percent(f.Low, ApexModes.EnhancedDamagePercent); f.High = ApexModes.Percent(f.High, ApexModes.EnhancedDamagePercent); }
            f.Shape = ApexShape.Disc(anchor, f.Radius, f.Pierce);
            Law.BuildField(c, f);
            QebDomain.Fill(f.Shape);
            return f;
        }
        bool UltimateAssisted(ApexCast c) { return Field != null && !Field.Consumed && Field.Zone == c.Zone && ApexGeo.Dist(c.Origin, Field.Anchor) <= QebDomain.Tether(Field.Radius); }
        string UltimateRefusal(ApexCast c, Cell target, int reach)
        {
            if (Windup != null) return "a technique is already gathering.";
            return target == null || target.ParentZone != c.Zone || ApexGeo.Dist(c.Origin, target) > reach || !ApexGeo.Clear(c.Origin, target) ? "choose a visible point within " + reach + "." : null;
        }
        int UltimateCap(ApexTechnique t, bool assisted, bool enhanced) { return assisted ? Math.Max(t.FieldCap, QebDomain.AssistedUltimateTargets) + (enhanced ? QebDomain.EnhancedAssistedExtraTargets : 0) : Math.Max(t.SoloCap, QebDomain.SoloUltimateTargets); }
        ApexShape UltimatePlan(ApexCast c, Cell target, bool assisted, bool enhanced)
        {
            var t = c.Technique;
            int cells = assisted ? Field.Shape.Cells.Count + (enhanced ? ApexModes.Percent(t.FieldCells, ApexModes.EnhancedUltimateCellPercent) : t.FieldCells) : Math.Max(Math.Max(30, t.FieldCells * 2 / 3), QebDomain.DiscArea(QebDomain.SoloUltimateRadius));
            var shape = new ApexShape(c.Zone, cells);
            Law.UltimateShape(c, target, assisted ? Field : null, shape);
            // A Domain-assisted finale spends the prepared field itself: its whole visible territory joins the
            // strike (v0.4 excluded its Safe cells; there are none now).
            if (assisted) foreach (var cell in Field.Shape.Cells) if (Field.Shape.Sees(cell)) shape.Add(cell, ApexShape.Second);
            return shape;
        }

        // ---------------- AoE preview requests (K3, ARCHITECTURE 2.6) ----------------
        // Apex Domain beats are governed by the lineage law (pattern roles, often charge- or lane-gated), then a
        // base pass over Body ground at BasePercent for creatures the law did not strike: Main reads Guaranteed,
        // other pattern roles and Body ground read Secondary risk. Ultimates strike every admitted creature in shape
        // order up to the cap when they fall (after the next action): all roles Guaranteed.
        QebAreaRequest DomainPreview(ApexCast c)
        {
            var t = c.Technique; var anchor = c.Origin;
            bool enhanced = c.Stage >= ApexModes.PassiveUnlock; int tier = Math.Max(3, Math.Min(5, c.Stage));
            var q = new QebAreaRequest { Actor = c.Actor, Label = t.Name + ": choose its facing (it rises from your tile)", Range = 8, Visible = false, Facing = true,
                Policy = t.Policy, Terrain = t.Terrain, Cap = Math.Max(t.ByTier(t.Caps, tier) + (enhanced ? ApexModes.EnhancedExtraTargets : 0), QebDomain.Cap(tier, enhanced)), Nearest = true,
                Build = cur => PlanField(c, anchor, cur).Shape, Check = cur => DomainRefusal(c, cur) };
            q.Roles(QebCellClass.Guaranteed, QebCellClass.Secondary, QebCellClass.Secondary, QebCellClass.Secondary, QebCellClass.Secondary)
             .Notes("main pattern (lineage law)", "second pattern (lineage law)", "node (lineage law)", "crossing (lineage law)", "Domain ground, base pass " + QebDomain.BasePercent + "% if the law spared it");
            return q;
        }
        QebAreaRequest UltimatePreview(ApexCast c)
        {
            var t = c.Technique; bool assisted = UltimateAssisted(c), enhanced = assisted && Field.Enhanced;
            int reach = assisted ? QebDomain.AssistedUltimateRadius : QebDomain.SoloUltimateRadius;
            var q = new QebAreaRequest { Actor = c.Actor, Label = t.Name + (assisted ? " (drawing your Domain)" : ""), Range = reach, Visible = true, Policy = t.Policy, Terrain = t.Terrain,
                Cap = UltimateCap(t, assisted, enhanced), Timing = "falls after your next action",
                Build = cur => UltimatePlan(c, cur, assisted, enhanced), Check = cur => UltimateRefusal(c, cur, reach) };
            q.Notes("impact", assisted ? "drawn Domain ground" : "front", "node", "crossing", "ground");
            return q;
        }
        // Caster-following disc (Anchor="caster"): rebuild the pattern around the new centre, keeping the
        // lineage's banked resources (charges, temper, marks) and its facing.
        void Recentre(ApexCast c, QebApexField f, Cell center)
        {
            int charges = f.Charges, max = f.MaxCharges, temper = f.Temper, cap = f.TemperCap;
            f.Anchor = center; f.Shape.Reset(center, f.Radius);
            f.Nodes.Clear(); f.Lanes.Clear(); f.LaneFamilies.Clear();
            Law.BuildField(c, f); QebDomain.Fill(f.Shape);
            f.Charges = charges; f.MaxCharges = max; f.Temper = temper; f.TemperCap = cap;
            QebDomain.TerrainCells(f.Shape, f.Terrain, ApexShape.AnyRole, f.TerrainCells); f.TerrainCursor = 0;
        }
        // One Domain beat: the lineage law over its pattern roles (one packet per creature per beat), then the base
        // pass over Body ground for creatures the law did not strike (BasePercent), then the bounded terrain pass.
        void DomainBeat(ApexCast c, QebApexField f)
        {
            var actor = c.Actor;
            f.Budget = QebDomain.BeatBudget(f.TargetCap); f.BeatHit.Clear();
            if (f.Follow && actor.CurrentCell != f.Anchor && actor.CurrentCell.ParentZone == f.Zone) Recentre(c, f, actor.CurrentCell);
            QebDomain.Census(f.Shape, QebDomain.ScanSlack, f.Census);
            Law.Beat(c, f);
            int room = f.TargetCap - f.BeatHit.Count;
            if (room > 0)
            {
                var ground = QebDomain.Targets(actor, f.Shape, f.Census, room, f.Policy, ApexShape.Bit(ApexShape.Body), f.Ledger, f.Source);
                for (int i = 0; i < ground.Count; i++)
                {
                    var t = ground[i]; if (f.BeatHit.Contains(t) || !ApexCombat.Alive(t)) continue;
                    ApexCombat.Strike(actor, t, f.Element, Math.Max(1, ApexModes.Percent(ApexCombat.Roll(f.Low, f.High), QebDomain.BasePercent)), 3 + f.Tier + QebScale.DomainPen(c.Rank), f.Name, f.Policy, ref f.Budget);
                    f.BeatHit.Add(t);
                }
            }
            if (f.Terrain > 0 && f.TerrainCells.Count > 0) QebDomain.TerrainPass(actor, f.TerrainCells, ref f.TerrainCursor, f.Terrain, f.Element, ApexCombat.Roll(f.Low, f.High), f.Policy, ref f.Budget);
        }
        // Facing when the caster aims at its own tile: toward the nearest visible hostile within 8, else east.
        static double DefaultFacing(ApexCast c)
        {
            GameObject best = null; int d0 = 99;
            foreach (var cell in c.Origin.GetLocalAdjacentCells(8, false))
                foreach (var o in ApexCombat.Creatures(cell))
                    if (ApexCombat.Hostile(c.Actor, o) && ApexCombat.Seen(c.Actor, o) && ApexGeo.Dist(c.Origin, cell) < d0) { d0 = ApexGeo.Dist(c.Origin, cell); best = o; }
            return best == null ? Math.PI : ApexGeo.Angle(best.CurrentCell, c.Origin);
        }

        ApexOutcome CastUltimate(ApexCast c, ApexAim aim)
        {
            if (Windup != null) return ApexOutcome.Reject("a technique is already gathering.");
            var t = c.Technique; var target = aim.Cell;
            bool assisted = UltimateAssisted(c);
            bool enhanced = assisted && Field.Enhanced;
            // v0.5.0 reach: 9 standalone, 15 drawing a live Domain (ARCHITECTURE 2.5).
            int reach = assisted ? QebDomain.AssistedUltimateRadius : QebDomain.SoloUltimateRadius;
            var refusal = UltimateRefusal(c, target, reach); if (refusal != null) return ApexOutcome.Reject(refusal);
            var shape = UltimatePlan(c, target, assisted, enhanced);   // the same builder the AoE preview draws (K3)
            if (shape.Cells.Count == 0) return ApexOutcome.Reject("no open ground in reach.");
            int pct = enhanced ? ApexModes.EnhancedUltimateDamagePercent : 100;
            var w = new QebApexWindup { Shape = shape, Assisted = assisted, Enhanced = enhanced, ResolveAt = serial + 2,
                Cap = UltimateCap(t, assisted, enhanced),
                // C-02 (SCALING.md row 4): mastery multiplies the ultimate roll (the technique exists only at stage 5).
                Low = ApexModes.Percent(ApexModes.Percent(t.Low[0] + c.Bonus(3, 9), pct), QebScale.UltimatePct(c.Rank)), High = ApexModes.Percent(ApexModes.Percent(t.High[0] + c.Bonus(3, 9), pct), QebScale.UltimatePct(c.Rank)), Target = target, Center = assisted ? Field.Anchor : target, Label = t.Name };
            QebCast.Effect();
            if (assisted)
            {
                // Consume once: the field retires now; its prepared geometry lives only in the windup.
                Field.Consumed = true; w.Consumed = Field; EndField("consumed by " + t.Name, false);
            }
            Windup = w;
            QebSafeFx.Post("apex.track", () => QebApexVisuals.Track(this));
            QebSafeFx.Post("apex.gather", () => { if (QebFxBus.Active) { QebFxEmit.ApexGathered(c, w, w.ResolveAt - serial); QebFxEmit.ApexPassive(this, false); } });   // H05, then H08
            return new ApexOutcome { Committed = true, Shape = shape, Windup = w, Message = t.Name + (enhanced ? " draws the Enhanced Domain into itself" : assisted ? " draws the Domain into itself" : " gathers") + ". It falls after your next action; foes may still escape the marked ground." };
        }

        void ResolveUltimate()
        {
            var w = Windup; Windup = null;
            var actor = ParentObject;
            if (w == null || !ApexCombat.Alive(actor) || actor.CurrentCell == null || actor.CurrentCell.ParentZone != w.Shape.Zone) { QebApexVisuals.Forget(this); if (w != null && QebFxBus.Active) QebFxEmit.UltimateEnded(actor, w.FxId, QebFxEnd.Dispersed); return; }
            try { StrikeUltimate(w, actor); }
            finally
            {
                QebApexVisuals.Forget(this);
                QebSafeFx.Post("apex.ended", () => { if (QebFxBus.Active) QebFxEmit.UltimateEnded(actor, w.FxId, QebFxEnd.Resolved); });   // H07
            }
        }
        void StrikeUltimate(QebApexWindup w, GameObject actor)
        {
            var c = Context(3); var u = c.Technique; var policy = u.Policy;
            // v0.5.0: creatures admitted by the ultimate's policy (destructive: Indiscriminate by default), once each.
            var targets = ApexCombat.Affected(actor, w.Shape, w.Cap, policy);
            var b = QebDomain.BeatBudget(w.Cap);
            int hit = 0;
            foreach (var target in targets)
            {
                if (!ApexCombat.Alive(target) || !w.Shape.Contains(target.CurrentCell)) continue;
                Law.UltimatePrelude(c, target, w);
                if (!ApexCombat.Alive(target)) continue;
                int dealt = ApexCombat.Strike(actor, target, Law.DamageFor(c, w.Shape, target, u.Damage), ApexCombat.Roll(w.Low, w.High), 6 + c.Stage + QebScale.PenBonus(c.Rank), w.Label, policy, ref b);
                if (dealt > 0) hit++;
                if (ApexCombat.Alive(target)) Law.UltimateRider(c, target, w);
            }
            Law.UltimateAftermath(c, w);
            if (u.Terrain > 0)
            {
                var ground = new List<Cell>(64); int cursor = 0;
                QebDomain.TerrainCells(w.Shape, u.Terrain, ApexShape.AnyRole, ground);
                if (ground.Count > 0) QebDomain.TerrainPass(actor, ground, ref cursor, u.Terrain, string.IsNullOrEmpty(u.Element) ? "Physical" : u.Element, ApexCombat.Roll(w.Low, w.High), policy, ref b);
            }
            ApexCombat.Note(actor, w.Label + " resolves: " + targets.Count + " creatures in the marked ground, " + hit + " wounded.");
            QebSafeFx.Post("apex.resolve", () => { if (!QebFxBus.Active || (QebFxEmit.ApexFront(c, w, targets) & QebFxTake.UltimateParticles) == 0) QebApexVisuals.Resolve(c, w); });   // H06
        }

        public void EndField(string reason, bool announce = true)
        {
            var f = Field; if (f == null) return;
            Field = null;
            if (announce && ParentObject != null) ApexCombat.Note(ParentObject, f.Name + " fades (" + reason + ").");
            if (Windup == null) QebApexVisuals.Forget(this);
            if (QebFxBus.Active) QebFxEmit.DomainClosed(ParentObject, f.FxId, f.Anchor, QebFxEmit.EndReason(f.Consumed, f.BeatsLeft), reason);   // H04
        }
        public void Cancel(string reason)
        {
            var fxField = Field; var fxWindup = Windup;   // v0.5.2: kept for the effect bus only
            bool had = Field != null || Windup != null;
            Field = null; Windup = null; QebApexVisuals.Forget(this);
            if (had && ParentObject != null && reason != null) ApexCombat.Note(ParentObject, "Your cultivated techniques disperse (" + reason + ").");
            if (had && QebFxBus.Active)
            {
                var end = QebFxEmit.CancelReason(ParentObject);
                if (fxField != null) QebFxEmit.DomainClosed(ParentObject, fxField.FxId, fxField.Anchor, end, reason);   // H04
                if (fxWindup != null) QebFxEmit.UltimateEnded(ParentObject, fxWindup.FxId, end);   // H07
            }
        }

        public override bool HandleEvent(TookDamageEvent E)
        {
            var f = Field;
            if (f != null && E.Damage != null && E.Damage.Amount > 0 && E.Actor != null && E.Actor != ParentObject && ApexCombat.Hostile(ParentObject, E.Actor) && ChargedBy.Count < QebDomain.MarkCap && ChargedBy.Add(E.Actor))
            {
                var c = Context(2); var scope = QebScale.Enter(c.Stage, c.Rank);
                try { Law.OwnerHit(c, f, E.Actor); } finally { QebScale.Exit(scope); }
            }
            return base.HandleEvent(E);
        }
        // ---------------- v0.6.3 NPC entry points (QebNpcCombat only; the player never calls these) ----------------
        public bool NpcBusy { get { return Field != null || Windup != null; } }
        public bool NpcUsable(int slot)
        {
            var o = ParentObject; var l = Lineage; if (o == null || l == null || o.IsPlayer() || slot < 0 || slot > 3 || active) return false;
            var id = Handle(slot);
            return id != Guid.Empty && Stage >= l.Techniques[slot].Unlock && IsMyActivatedAbilityUsable(id, o);
        }
        public int NpcReach(int slot)
        {
            int stage = Stage;
            if (slot == 0) return 6;
            if (slot == 2) return QebDomain.Radius(Math.Max(3, Math.Min(5, stage)), stage >= ApexModes.PassiveUnlock);
            if (slot == 3) return QebDomain.SoloUltimateRadius;
            return 0;
        }
        public ApexShape NpcShape(int slot, Cell target, out string refusal)
        {
            refusal = null; var o = ParentObject; var origin = o == null ? null : o.CurrentCell;
            if (origin == null || target == null || target.ParentZone != origin.ParentZone) { refusal = "no target"; return null; }
            var c = Context(slot);
            if (slot == 0) { refusal = Law.SignatureRefusal(c, target); return refusal != null ? null : Law.SignatureShape(c, origin, target); }
            if (slot == 3)
            {
                bool assisted = UltimateAssisted(c), enhanced = assisted && Field.Enhanced; int reach = assisted ? QebDomain.AssistedUltimateRadius : QebDomain.SoloUltimateRadius;
                refusal = UltimateRefusal(c, target, reach); return refusal != null ? null : UltimatePlan(c, target, assisted, enhanced);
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

        public override bool HandleEvent(EndTurnEvent E) { Tick(); return base.HandleEvent(E); }
        // One owner beat. Exposed for disposable engine fixtures.
        public void Tick()
        {
            var actor = ParentObject;
            if (actor == null) { Field = null; Windup = null; ResetPassiveTransient(); QebApexVisuals.Forget(this); return; }
            // C-02: Domain beats, the ultimate and the passive pulse resolve inside this organ's scope.
            var scope = QebScale.Enter(Stage, QebMastery.Effective(this));
            try { TickCore(actor); } catch (Exception x) { QebFault.Log("turn of " + GetType().Name, x); } finally { QebScale.Exit(scope); }   // or the other parts of the creature miss their turn
        }
        void TickCore(GameObject actor)
        {
            serial++;
            if (QebNpcCombat.Suspended(actor)) { Cancel(null); return; }   // v0.6.3: option off, domination, death
            if (chargedBy != null) chargedBy.Clear();
            if (!ApexCombat.Alive(actor)) { Cancel(null); if (QebFxBus.Active) QebFxEmit.ApexPassive(this, false); return; }
            bool wasActive = Field != null || Windup != null;
            var f = Field;
            if (f != null)
            {
                if (actor.CurrentCell == null || actor.CurrentCell.ParentZone != f.Zone || f.Zone.ZoneID != f.ZoneId) EndField("you left its zone");
                else
                {
                    var c = Context(2); bool settled = f.Manifested; var from = lastCell; lastCell = actor.CurrentCell;
                    if (settled) { f.Beat++; f.BeatsLeft--; } else f.Manifested = true;   // first, so that a Domain whose turn breaks still ends
                    try
                    {
                        Law.OwnerMoved(c, f, from, actor.CurrentCell);
                        if (!settled) ApexCombat.Note(actor, f.Name + " settles; " + f.BeatsLeft + " beats remain.");
                        else if (f.Follow || ApexGeo.Dist(actor.CurrentCell, f.Anchor) <= QebDomain.Tether(f.Radius)) { DomainBeat(c, f); QebSafeFx.Post("apex.beat", () => { if (!QebFxBus.Active || (QebFxEmit.ApexBeat(c, f) & QebFxTake.DomainBeatParticles) == 0) QebApexVisuals.Beat(c, f); }); }
                        else ApexCombat.Note(actor, f.Name + " lies dormant while you are beyond its tether.");
                    }
                    finally
                    {
                        if (settled && Field == f && f.BeatsLeft <= 0) EndField("its beats are spent");
                        else if (settled && Field == f && f.BeatsLeft <= 2) ApexCombat.Note(actor, f.Name + ": " + f.BeatsLeft + " beats remain.");
                    }
                }
            }
            lastCell = actor.CurrentCell;
            var w = Windup;
            if (w != null)
            {
                if (actor.CurrentCell == null || actor.CurrentCell.ParentZone != w.Shape.Zone) { Windup = null; QebApexVisuals.Forget(this); ApexCombat.Note(actor, w.Label + " disperses."); if (QebFxBus.Active) QebFxEmit.UltimateEnded(actor, w.FxId, QebFxEnd.Dispersed); }
                else if (serial >= w.ResolveAt) ResolveUltimate();
                else ApexCombat.Note(actor, w.Label + " gathers over the marked ground...");
            }
            PassiveTick(wasActive);
            QebSafeFx.Post("apex.sync", () => { if (QebFxBus.Active) QebFxEmit.ApexSync(this, serial); });   // H02/H05 again after an overlay release, then H08 (changed rim state or owner cell)
        }
    }

    [Serializable] public sealed class QebApexSlime : QebCultivationOrgan { public override string LineageKey { get { return "slime"; } } }
    [Serializable] public sealed class QebApexGoblin : QebCultivationOrgan { public override string LineageKey { get { return "goblin"; } } }
    [Serializable] public sealed class QebApexKobold : QebCultivationOrgan { public override string LineageKey { get { return "kobold"; } } }
    [Serializable] public sealed class QebApexSkeleton : QebCultivationOrgan { public override string LineageKey { get { return "skeleton"; } } }
    [Serializable] public sealed class QebApexSnake : QebCultivationOrgan { public override string LineageKey { get { return "snake"; } } }
    [Serializable] public sealed class QebApexWater : QebCultivationOrgan { public override string LineageKey { get { return "water"; } } }
    [Serializable] public sealed class QebApexWind : QebCultivationOrgan { public override string LineageKey { get { return "wind"; } } }
    [Serializable] public sealed class QebApexFire : QebCultivationOrgan { public override string LineageKey { get { return "fire"; } } }
    [Serializable] public sealed class QebApexEarth : QebCultivationOrgan { public override string LineageKey { get { return "earth"; } } }
    [Serializable] public sealed class QebApexIce : QebCultivationOrgan { public override string LineageKey { get { return "ice"; } } }
    [Serializable] public sealed class QebApexGravity : QebCultivationOrgan { public override string LineageKey { get { return "gravity"; } } }
}
