using System;
using System.Collections.Generic;
using System.Text;
using XRL;
using XRL.World;
using XRL.World.Parts;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4b QebMechOrgan: the data-driven organ of the eight new lineages (MECHANICS_LIBRARY.md section 3 K-5 and 5).
//
// Binding contract (read by scripts/v050/build_catalog.py, which emits one sealed serializable subclass per new organ
// into Code/QebLawOrgans.Generated.cs): the two abstract string members below, and nothing else abstract.
//   OrganId    the catalog mutation id (qeb.m.<lineage>.<part or path>)
//   ProfileId  the law profile id (qeb.p.<lineage>.<path>) for a path law organ, "" for a starter organ
//
// One class, two modes:
//   * Law mode (ProfileId set): the organ IS a QebLawOrgan profile (Domains, ultimates, passive toggle, marks), and the
//     catalog Mechanic attribute of each row dispatches through QebMechanics (QebLawOrgan K-5: signature/support
//     resolve through the library; Domain beats and ultimate fronts add the mechanic riders).
//   * Starter mode (ProfileId ""): every row listed by the mutation's Techniques attribute is one native activated
//     ability (command qeb.cmd.mech.<lineage>.<part>[.n]), resolved by QebMechanics with the QebAreaPicker preview of
//     its section 1.5 class; Energy and Cooldown come from the row; stage = QebRank; mastery E = QebMastery.Effective.
//     The lineage core organ (<lineage Core=...>) also owns the lineage innate passives and the natural-weapon rider.
// Both modes: IQebTechniqueOrgan Quiescent (law field/windup idle, no cast in flight, no evo-guard reason), Cancel
// (law techniques + the Cancel hook), Sync (idempotent, GUID-preserving; settles only newly granted handles).
// Lifecycle (K-3): EndTurn -> QebMechanics.Observe (Evolve / ZoneChange hooks), AfterGameLoaded -> NotifyLoad,
// BeforeDeathRemoval -> NotifyDeath, TookDamage -> echo window. Passives are (re)applied post-commit only, never
// inside the evolution transaction (the coordinator rolls stats back on failure).
// Save safety: a NEW class; its only serialized field is MechSchema (appended after the QebLawOrgan layout). Every
// cache below is [NonSerialized] and rebuilt on demand; ability handles are found by command after a load.
// =====================================================================================================================
namespace XRL.World.Parts.Mutation
{
    [Serializable]
    public abstract class QebMechOrgan : QebLawOrgan
    {
        public abstract string OrganId { get; }
        public abstract string ProfileId { get; }
        public sealed override string ProfileKey { get { return ProfileId; } }
        public int MechSchema = 1;

        [NonSerialized] QebMechTech[] techs;
        [NonSerialized] Guid[] handles;
        [NonSerialized] string techError, lineageKey;
        [NonSerialized] bool techsKnown, lineageKnown, acting, passiveKnown;
        [NonSerialized] int passiveSerial;
        [NonSerialized] QebMechLineage lineage;
        static readonly List<Guid> strays = new List<Guid>(4);

        public bool LawMode { get { return !string.IsNullOrEmpty(ProfileId); } }
#if !VERSION_1_0
        // v0.6.1.5: same precedence as Mutate (law profile name, else the mechanic organ's own name).
        protected override string QebDynamicDisplayName() { string law = base.QebDynamicDisplayName(); return law ?? (!LawMode ? QebAbilityData.Mutation(OrganId).GetAttribute("Name") : null); }
#endif
        protected override int ProfileFreeStage(GameObject owner) { return owner == null ? 0 : Math.Max(0, Math.Min(5, owner.GetIntProperty("QebRank"))); }

        // ---------------- catalog ----------------
        // Starter-mode rows (null in law mode or when the catalog row is broken; TechniqueError says why).
        public QebMechTech[] Techniques
        {
            get
            {
                if (techsKnown) return techs;
                techsKnown = true;
                if (LawMode) return techs = null;
                try { techs = QebMechCatalog.ForOrgan(OrganId); handles = new Guid[techs.Length]; }
                catch (Exception e) { techs = null; techError = e.Message; MetricsManager.LogWarning("QEB mechanic organ " + OrganId + " disabled: " + e.Message); }
                return techs;
            }
        }
        public string TechniqueError { get { var t = Techniques; return techError; } }
        public string LineageKey
        {
            get
            {
                if (lineageKey == null) { try { lineageKey = QebAbilityData.Mutation(OrganId).GetAttribute("Lineage"); } catch { lineageKey = ""; } }
                return lineageKey;
            }
        }
        public QebMechLineage Lineage { get { if (!lineageKnown) { lineageKnown = true; lineage = QebMechCatalog.Lineage(LineageKey); } return lineage; } }
        // The lineage core organ owns the innate passives and the natural-weapon rider (exactly one per lineage).
        public bool IsCore
        {
            get
            {
                if (LawMode) return false; var l = Lineage;
                return l != null && (l.Core != "" ? l.Core == OrganId : OrganId.EndsWith(".core", StringComparison.Ordinal));
            }
        }
        int IndexOf(string command)
        {
            var list = Techniques; if (list == null || command == null) return -1;
            for (int i = 0; i < list.Length; i++) if (!list[i].Passive && list[i].Command == command) return i;
            return -1;
        }
        static bool InTransaction(GameObject owner) { var evo = owner == null ? null : owner.GetPart<QebEvolutionPart>(); return evo != null && evo.Journal != ""; }

        // ---------------- descriptions ----------------
        public override string GetDescription()
        {
            int e = ParentObject == null ? 0 : E;
            if (LawMode) return DescribeLaw(Profile, Stage, e);
            var lines = new List<string>(8);
            try { lines.Add(QebAbilityData.Mutation(OrganId).GetAttribute("Passive")); } catch { lines.Add("Fixed starter organ."); }
            if (TechniqueError != null) lines.Add("(this organ is disabled: " + techError + ")");
            int s = ParentObject == null ? 0 : Stage; var list = Techniques;
            if (list != null) for (int i = 0; i < list.Length; i++) lines.Add((s >= list[i].Unlock ? "" : "[stage " + list[i].Unlock + "] ") + list[i].Name + " - " + Describe(list[i], s, e));
            if (IsCore) { var l = Lineage; for (int i = 0; i < l.Innates.Length; i++) lines.Add("Innate: " + l.Innates[i].Name + " - " + QebAbilityText.Effect(l.Innates[i], s, e)); }
            return string.Join("\n", lines.ToArray());
        }
        public override string GetLevelText(int level)
        {
            if (LawMode) return base.GetLevelText(level);
            int s = ParentObject == null ? 0 : Stage, e = ParentObject == null ? Math.Max(1, level) : QebMastery.EffectiveAt(this, level, s);
            return "Rank " + level + " (effective mastery " + e + ", stage " + s + "): amounts +" + QebScale.StarterBonus(e, s) + " then x" + QebScale.StarterPct(s) + "%, +" + (s > 0 ? QebScale.PenBonus(e) : 0) + " penetration, rider severity x" + QebScale.SeverityPct(s, e) + "%. Reach, geometry and cooldowns are fixed by the form.";
        }

        // ---------------- plain-language mechanic text (M5-tree-aoe; the open M4 follow-up "Describe for mech law
        // organs") ----------------
        // Built only from the parsed catalog row (Effect text, geometry, reach/radius/angle/cap, policy, terrain tier,
        // damage family and the row's low/high/save/dc params) and the handler flags each atom registered
        // (QebMechanics.Info: Harmful/Beneficial/Damage/Moves/Spawns/Terrain/Passive). Nothing is claimed that the row or
        // a registered flag does not carry; an atom without a handler is named dormant. UI/description path only.
        // v0.9.4: e is the effective rank of the creature described (0 = a preview). A text with tokens (QebAbilityText)
        // states its amounts itself, so the row's base numbers are not repeated behind it.
        public static string Describe(QebMechTech t, int stage, int e = 0)
        {
            if (t == null) return "";
            int s = Math.Max(0, stage), rank = e; var sb = new StringBuilder(240); bool numbers = QebAbilityText.Templated(t);
            string effect = string.IsNullOrEmpty(t.Effect) ? t.Name : QebAbilityText.Effect(t, s, e).Trim();
            if (numbers) QebAbilityText.Basis(t, ref s, ref rank);
            sb.Append(effect); if (!effect.EndsWith(".", StringComparison.Ordinal) && !effect.EndsWith(".)", StringComparison.Ordinal)) sb.Append('.');
            string off = QebBoon.Inactive(t); if (off != null) sb.Append(' ').Append(off);   // M7f: never promise a boon this version does not apply
            sb.Append(" Area: ").Append(Area(t, s, rank)).Append('.');
            string amounts = numbers ? null : Amounts(t, s); if (amounts != null) sb.Append(' ').Append(amounts);
            sb.Append(" Works by: ").Append(Riders(t)).Append('.');
            if (!t.Passive) sb.Append(" Energy ").Append(t.Energy).Append(", cooldown ").Append(QebAbilityText.Cooldown(t, s, rank)).Append('.');
            return sb.ToString();
        }
        public static string Area(QebMechTech t, int s, int e = 0)
        {
            int reach = t.Range(s), radius = t.Radius(s), cap = t.Cap(s) + (t.Law && t.Slot == "s" ? QebScale.TargetBonus(e) : 0); string a;
            switch (t.Geometry)
            {
                case QebMechGeo.Self: a = radius > 0 ? "a radius-" + radius + " disc around you" : "yourself"; break;
                case QebMechGeo.Target: a = "one creature within " + reach; break;
                case QebMechGeo.Ally: a = "one ally within " + reach; break;
                case QebMechGeo.Cell: a = "one cell within " + reach; break;
                case QebMechGeo.Line: a = "a line of length " + reach; break;
                case QebMechGeo.Cone: a = "a " + t.Angle + "-degree cone of length " + reach; break;
                case QebMechGeo.Disc: a = "a radius-" + radius + " disc" + (t.SelfCentred ? " around you" : " centred within " + reach); break;
                case QebMechGeo.Ring: a = "a radius-" + radius + " ring" + (t.SelfCentred ? " around you" : " centred within " + reach); break;
                case QebMechGeo.Star: a = "a radius-" + radius + " star around you"; break;
                case QebMechGeo.Pair: a = "two chosen points within " + reach; break;
                case QebMechGeo.Adj: a = "the 8 cells around you"; break;
                case QebMechGeo.SpawnCells: a = "open cells within " + reach; break;
                default: a = "everything you can see in this zone"; break;
            }
            if (t.Geometry != QebMechGeo.Self || radius > 0) a += ", up to " + cap + " creature" + (cap == 1 ? "" : "s");
            a += " (" + QebDomain.PolicyName(t.Policy) + (t.Terrain > 0 ? ", terrain tier " + t.Terrain : "") + ")";
            return a;
        }
        static string Amounts(QebMechTech t, int s)
        {
            var p = t.Params; int lo = p.At("low", s, -1), hi = p.At("high", s, -1); string save = p.Str("save"); int dc = p.At("dc", s, -1);
            bool damage = false;
            for (int i = 0; i < t.Atoms.Length && !damage; i++) { var info = t.Atoms[i].Info; damage = info != null && info.Has(QebMechFlags.Damage); }
            var sb = new StringBuilder(80);
            if (lo >= 0 && hi >= 0) sb.Append("Base ").Append(lo).Append('-').Append(hi).Append(damage && !string.IsNullOrEmpty(t.Damage) ? " " + t.Damage.ToLowerInvariant().Replace(" ", " and ") + " damage" : "").Append(" (scaled by stage and mastery).");
            if (!string.IsNullOrEmpty(save)) { if (sb.Length > 0) sb.Append(' '); sb.Append(save).Append(" save").Append(dc > 0 ? " DC " + dc : "").Append('.'); }
            return sb.Length == 0 ? null : sb.ToString();
        }
        // The atom chain in order (resolver first), each with the behaviour its registered handler declares.
        public static string Riders(QebMechTech t)
        {
            if (t == null || t.Atoms.Length == 0) return "nothing";
            var sb = new StringBuilder(120);
            for (int i = 0; i < t.Atoms.Length; i++)
            {
                if (i == 1) sb.Append(", then "); else if (i > 1) sb.Append(", ");
                var a = t.Atoms[i]; sb.Append((a.Id ?? "").Replace('.', ' ').Replace('-', ' ').Replace('_', ' '));
                var info = a.Info;
                if (info == null || info.Handler == null) { sb.Append(" (dormant: not yet awakened)"); continue; }
                string tags = "";
                if (info.Has(QebMechFlags.Damage)) tags += "/damage";
                else if (info.Has(QebMechFlags.Harmful)) tags += "/hinders";
                if (info.Has(QebMechFlags.Beneficial)) tags += "/aids allies";
                if (info.Has(QebMechFlags.Moves)) tags += "/moves creatures";
                if (info.Has(QebMechFlags.Spawns)) tags += "/summons";
                if (info.Has(QebMechFlags.Terrain)) tags += "/alters terrain";
                if (info.Has(QebMechFlags.Passive)) tags += "/standing";
                if (tags.Length > 0) sb.Append(" (").Append(tags.Substring(1)).Append(')');
            }
            return sb.ToString();
        }
        // Law mode: the kernel text of QebLawOrgan.Describe with every mechanic row's raw "[mechanic; ...]" summary and
        // raw "Law riders each beat/front: a+b+c" suffix replaced by the plain text above (same rows, same numbers).
        public static string DescribeLaw(LawProfile p, int stage, int e = 0)
        {
            string text = QebLawOrgan.Describe(p, stage, e);
            if (p == null) return text;
            for (int i = 0; i < p.Techniques.Length; i++) text = LawRowText(p.Techniques[i], stage, e, text);
            return text;
        }
        static string LawRowText(LawTechnique t, int stage, int e, string text)
        {
            if (t == null || t.Mech == null || string.IsNullOrEmpty(text)) return text;
            if (t.Slot == "s" || t.Slot == "p") return text.Replace(QebMechanics.Describe(t.Mech, stage, e), Describe(t.Mech, stage, e));
            if (t.Slot == "d" || t.Slot == "u")
            {
                string beat = t.Slot == "d" ? "beat" : "front";
                return text.Replace(" Law riders each " + beat + ": " + t.Mechanic + ".", " Law riders each " + beat + ": " + Riders(t.Mech) + ".");
            }
            return text;
        }
        // Ability tooltips of a mech law organ: the same replacement per row.
        protected override string LawText(LawProfile p, LawTechnique t, int stage, int e) { return LawRowText(t, stage, e, base.LawText(p, t, stage, e)); }
        protected override void WriteTexts(GameObject owner, int stage, int e)
        {
            if (LawMode) { base.WriteTexts(owner, stage, e); return; }
            var list = Techniques; if (list == null) return;
            for (int i = 0; i < list.Length; i++) { if (list[i].Passive) continue; var id = Handle(owner, i); var en = id == Guid.Empty ? null : owner.GetActivatedAbility(id); if (en != null) en.Description = Describe(list[i], stage, e); }
        }

        // ---------------- native lifecycle ----------------
        public override void Register(GameObject Object, IEventRegistrar Registrar)
        {
            var list = Techniques;
            if (list != null) for (int i = 0; i < list.Length; i++) if (!list[i].Passive) Registrar.Register(list[i].Command);
            if (IsCore) Registrar.Register("AttackerAfterDamage");
            base.Register(Object, Registrar);
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeDeathRemovalEvent.ID || base.WantEvent(ID, cascade); }
        public override bool Mutate(GameObject GO, int Level = 1)
        {
            if (!LawMode) { try { SetDisplayName(QebAbilityData.Mutation(OrganId).GetAttribute("Name")); } catch (Exception e) { MetricsManager.LogWarning("QEB mechanic organ " + OrganId + ": " + e.Message); } }
            return base.Mutate(GO, Level);   // QebLawOrgan: law display name when a profile exists, BaseMutation, then Sync(GO, true)
        }
        public override bool Unmutate(GameObject GO)
        {
            var list = Techniques;
            if (GO != null && list != null)
                for (int i = 0; i < list.Length; i++)
                {
                    if (list[i].Passive) { RemovePassive(GO, list[i]); continue; }
                    var id = Handle(GO, i); if (id != Guid.Empty) RemoveMyActivatedAbility(ref id, GO); handles[i] = Guid.Empty;
                }
            if (GO != null && IsCore) { var l = Lineage; for (int i = 0; i < l.Innates.Length; i++) RemovePassive(GO, l.Innates[i]); }
            passiveKnown = false;
            return base.Unmutate(GO);
        }
        static void RemovePassive(GameObject owner, QebMechTech t) { XRL.World.Effects.QebMechShift.RemoveSource(owner, t.Id); XRL.World.Effects.QebMechLight.RemoveSource(owner, t.Id); }
        public override bool HandleEvent(AfterGameLoadedEvent E)
        {
            var o = ParentObject; passiveKnown = false; ResetHandles();
            if (o != null) QebMechanics.NotifyLoad(o);
            return base.HandleEvent(E);   // QebLawOrgan: transient reset, then Sync(owner, true)
        }
        void ResetHandles() { if (handles != null) for (int i = 0; i < handles.Length; i++) handles[i] = Guid.Empty; }
        public override bool HandleEvent(CommandEvent E) { int i = IndexOf(E.Command); if (i >= 0) { Activate(i, null); return false; } return base.HandleEvent(E); }
        public override bool FireEvent(Event E)
        {
            if (E.ID == "AttackerAfterDamage") { WeaponRider(E); return base.FireEvent(E); }
            int i = IndexOf(E.ID); if (i >= 0) { Activate(i, null); return false; }
            return base.FireEvent(E);
        }
        public override bool HandleEvent(EndTurnEvent E) { var o = ParentObject; if (o != null) ObserveOwner(o); return base.HandleEvent(E); }
        public override bool HandleEvent(TookDamageEvent E)
        {
            var o = ParentObject;
            if (o != null && E.Actor != null && E.Actor != o && E.Damage != null && E.Damage.Amount > 0) QebMechanics.EchoReact(o, E.Actor);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(BeforeDeathRemovalEvent E) { var o = ParentObject; if (o != null && E.Dying == o) QebMechanics.NotifyDeath(o, this); return base.HandleEvent(E); }

        // ---------------- IQebTechniqueOrgan ----------------
        public override bool Quiescent { get { return base.Quiescent && !acting && QebMechanics.EvolutionRefusal(ParentObject) == null; } }
        public override void Cancel(string reason) { base.Cancel(reason); var o = ParentObject; if (o != null) QebMechanics.CancelOwner(o, reason); }
        // Idempotent grant/removal for the current stage. Retained GUIDs and cooldowns are untouched; a newly granted
        // handle is settled to min(10, cooldown) like QebLawOrgan, except at stage 0 (a fresh character starts ready).
        public override void Sync(GameObject owner, bool settle)
        {
            owner = owner ?? ParentObject; if (owner == null) return;
            if (LawMode) base.Sync(owner, settle); else SyncStarter(owner, settle);
            if (InTransaction(owner)) return;
            int serial = QebMechanics.Observe(owner);   // first: a pending Evolve hook clears own self effects before re-apply
            if (ApplyPassives(owner)) { passiveKnown = true; passiveSerial = serial; }
        }
        void SyncStarter(GameObject owner, bool settle)
        {
            var list = Techniques; if (list == null) return;
            int stage = Stage, rank = E; var aa = owner.GetPart<ActivatedAbilities>();
            for (int i = 0; i < list.Length; i++)
            {
                var t = list[i]; if (t.Passive) continue;
                var id = Handle(owner, i);
                if (stage >= t.Unlock)
                {
                    if (id == Guid.Empty)
                    {
                        id = AddMyActivatedAbility(t.Name, t.Command, "Monster Evolution", Description: Describe(t, stage, rank), Icon: "*", AffectedByWillpower: false, TickPerTurn: true, AIDisable: true, who: owner, UITileDefault: ConsoleLib.Console.Renderable.UITile(t.Icon));
                        handles[i] = id;
                        if (settle && stage > 0 && id != Guid.Empty) CooldownMyActivatedAbility(id, Math.Min(10, t.CooldownAt(stage)), owner);
                    }
                    else { var e = owner.GetActivatedAbility(id); if (e != null) e.Description = Describe(t, stage, rank); }
                }
                else if (id != Guid.Empty) { RemoveMyActivatedAbility(ref id, owner); handles[i] = Guid.Empty; }
                // Stray duplicates of this command (a lost handle after an interrupted transaction) are removed.
                if (aa != null && aa.AbilityByGuid != null)
                {
                    strays.Clear(); var keep = handles[i];
                    foreach (var kv in aa.AbilityByGuid) if (kv.Value != null && kv.Value.Command == t.Command && kv.Key != keep) strays.Add(kv.Key);
                    for (int k = 0; k < strays.Count; k++) { var g = strays[k]; RemoveMyActivatedAbility(ref g, owner); }
                    strays.Clear();
                }
            }
        }
        // The live handle of row i (cached; re-found by command after a load or a lost GUID).
        Guid Handle(GameObject owner, int i)
        {
            var list = Techniques; if (list == null || owner == null || i < 0 || i >= list.Length) return Guid.Empty;
            var t = list[i]; var id = handles[i];
            if (id != Guid.Empty) { var e = owner.GetActivatedAbility(id); if (e != null && e.Command == t.Command) return id; handles[i] = Guid.Empty; }
            var aa = owner.GetPart<ActivatedAbilities>(); if (aa == null || aa.AbilityByGuid == null) return Guid.Empty;
            foreach (var kv in aa.AbilityByGuid) if (kv.Value != null && kv.Value.Command == t.Command) { handles[i] = kv.Key; return kv.Key; }
            return Guid.Empty;
        }
        public Guid HandleOf(string techId)
        {
            var list = Techniques; if (list == null || ParentObject == null) return Guid.Empty;
            for (int i = 0; i < list.Length; i++) if (list[i].Id == techId) return Handle(ParentObject, i);
            return Guid.Empty;
        }

        // ---------------- passives (innate rows, Passive="1" rows) ----------------
        // Post-commit only. Re-applied after every committed evolution (the Evolve hook first removes the creature's
        // own C-EFFECT self effects), when lasting effects are missing (v1.3.0), on load and on Sync; passive handlers must therefore be idempotent (refresh).
        // Returns false when nothing could be evaluated yet (no owner, dead, inside a transaction).
        bool ApplyPassives(GameObject owner)
        {
            if (owner == null || !ApexCombat.Alive(owner) || InTransaction(owner)) return false;
            int stage = Stage, e = E;
            var list = Techniques;
            if (list != null) for (int i = 0; i < list.Length; i++) if (list[i].Passive && stage >= list[i].Unlock) RunPassive(owner, list[i], stage, e);
            if (IsCore) { var l = Lineage; for (int i = 0; i < l.Innates.Length; i++) if (stage >= l.Innates[i].Unlock) RunPassive(owner, l.Innates[i], stage, e); }
            QebMechanics.NoteLasting(owner); return true;
        }
        void RunPassive(GameObject owner, QebMechTech t, int stage, int e)
        {
            QebMechContext c = null;
            try { c = QebMechanics.Begin(owner, t, this, stage, e, QebMechPhase.Passive, QebMechFamily.Passive); QebMechanics.Passive(c); }
            catch (Exception x) { MetricsManager.LogWarning("QEB passive " + t.Id + ": " + x.Message); }
            finally { QebMechanics.End(c); }
        }
        // K-3: once per turn per creature (deduplicated in QebMechanics); re-applies this organ's passives after a
        // committed evolution or the first observation after a load.
        void ObserveOwner(GameObject owner)
        {
            int serial = QebMechanics.Observe(owner);
            if (passiveKnown && serial == passiveSerial) return;
            if (ApplyPassives(owner)) { passiveKnown = true; passiveSerial = serial; if (!LawMode) WriteTexts(owner, Stage, E); }
        }

        // ---------------- activation (starter mode) ----------------
        // Aim through QebAreaPicker (Escape is free), then resolver + riders; a refusal spends nothing. Energy and the
        // catalog cooldown (or the handler's c.Cooldown override) are spent only on a committed cast.
        public bool Activate(int index, Cell aim)
        {
            var o = ParentObject; var list = Techniques;
            if (acting || o == null || list == null || index < 0 || index >= list.Length || !ApexCombat.Alive(o) || o.CurrentCell == null) return false;
            var t = list[index]; if (t.Passive) return false;
            int stage = Stage; if (stage < t.Unlock) return false;
            var id = Handle(o, index); if (id == Guid.Empty || !IsMyActivatedAbilityUsable(id, o)) return false;
            if (InTransaction(o)) return false;
            acting = true; QebMechContext c = null; var cast = new QebCast();
            try
            {
                ObserveOwner(o);   // a pending Evolve/ZoneChange hook runs (and passives re-apply) before the cast
                c = QebMechanics.Begin(o, t, this, stage, E, QebMechPhase.Cast, QebMechFamily.Starter);
                var cell = aim ?? QebMechanics.Aim(c);
                if (cell == null) return false;   // cancelled: free
                if (cell.ParentZone != o.CurrentCell.ParentZone) { ApexCombat.Note(o, t.Name + ": choose a point in this zone."); return false; }
                cast.Open();
                if (QebMechanics.Cast(c, cell) < 0) { ApexCombat.Note(o, t.Name + ": " + (c.Reason ?? "nothing answers the working.")); return false; }
                cast.Pay(this, o, id, c.Cooldown >= 0 ? c.Cooldown : t.CooldownAt(stage), t.Energy);
                ApexCombat.Note(o, c.Message ?? (t.Name + ": " + (c.Affected > 0 ? c.Affected + " affected." : "nothing answers.")));
                var hit = new List<GameObject>(c.Struck.Count > 0 ? c.Struck : c.Foes.Count > 0 ? c.Foes : c.Friends);   // visuals keep their own copy
                // v0.5.2: the legacy sequence plays unless a renderer took this cast (H01).
                QebSafeFx.Post("mech.cast", () => { if (!QebFxBus.Active || (QebFxEmit.CastMechStarter(this, t, c, cell, hit, stage) & QebFxTake.TechniqueParticles) == 0) QebLawVisuals.Starter(t.Id, o, c.Shape, hit); });
                return true;
            }
            catch (Exception e) { MetricsManager.LogWarning("QEB mechanic " + t.Id + ": " + e); return cast.Broke(this, o, id, c != null && c.Cooldown >= 0 ? c.Cooldown : t.CooldownAt(stage), t.Energy, t.Name); }
            finally { QebMechanics.End(c); acting = false; }
        }
        // Fixture/coordinator entry: cast a row by id at an explicit cell (null = the picker for players).
        public bool Activate(string techId, Cell aim)
        {
            var list = Techniques; if (list == null) return false;
            for (int i = 0; i < list.Length; i++) if (list[i].Id == techId) return Activate(i, aim);
            return false;
        }

        // ---------------- natural-weapon rider (core organ; section 4.1 weapon.rider) ----------------
        // A landed (penetrating) hit with one of the owner's own default natural weapons runs the lineage <weaponrider>
        // row once on the defender (effect only, never damage). This organ is the only caller of QebMechanics.WeaponHit.
        void WeaponRider(Event E)
        {
            var o = ParentObject; if (o == null || !IsCore) return;
            var l = Lineage; if (l == null || l.WeaponRider == null) return;
            var weapon = E.GetGameObjectParameter("Weapon"); var target = E.GetGameObjectParameter("Defender");
            if (weapon == null || target == null || target == o || E.GetIntParameter("Penetrations") <= 0 || !weapon.IsNatural() || !o.IsADefaultBehavior(weapon)) return;
            try { QebMechanics.WeaponHit(o, target, l.WeaponRider, this); }
            catch (Exception x) { MetricsManager.LogWarning("QEB weapon rider " + l.Id + ": " + x.Message); }
            // v0.5.2 (H16): QebInnateWeapon raises the hit for bodies that carry it; this covers the others.
            if (QebFxBus.Active && o.GetPart<QebInnateWeapon>() == null) QebFxEmit.InnateHit(o, null, E);
        }
    }
}
