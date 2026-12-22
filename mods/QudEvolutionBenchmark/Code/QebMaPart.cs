using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using QudEvolutionBenchmark;
using XRL;
using XRL.Rules;
using XRL.World;
using XRL.World.Effects;

// v0.9.2 Spiritual Martial Arts: saved state and the finite effects the techniques leave behind.
//
// SERIALIZATION (permanent rule). Nothing here is added to QebCultivation, QebCvKeep or any other part of an earlier release: the martial state is the NEW companion
// part QebMartial, created on demand by QebMa.Of(actor). A save from v0.9.0 or v0.9.1 simply does not contain it. Every effect class below is new as well.
// Effects hold only strings, numbers and ids (no object references), so they survive saving, zone changes and the death of the caster, and expire by their duration.
namespace XRL.World.Parts
{
    /// <summary>The martial-arts knowledge and loadout of one cultivator (player now, NPC cultivators later: nothing here is player-specific).</summary>
    [Serializable]
    public class QebMartial : IPart
    {
        public int Schema = 1;
        public string Known = "";        // 'id:points;...'  learned techniques and their mastery points
        public string Slots = "";        // ';'-separated equipped technique ids, in slot order
        public string Abil = "";         // 'id=guid;...'  native activated ability of each equipped technique
        public string Award = "";        // 'id=turn;...'  the last mastery award, per technique
        public string Granted = "";      // ';'-separated one-time grant keys
        public string Seen = "";         // ';'-separated technique ids the owner has met (manuals inspected, shown in the catalogue)
        public string StudyProg = "";
        public string Cd = "";           // 'id=turns;...' cooldown turns left on a technique that was taken off the loadout (put back when it is equipped again)    // 'id=turns;...' study progress (kept when a study is interrupted)

        static readonly CultureInfo CI = CultureInfo.InvariantCulture;
        static Dictionary<string, string> Map(string s)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(s)) return d;
            foreach (var part in s.Split(';')) { int i = part.IndexOfAny(new[] { ':', '=' }); if (i > 0) d[part.Substring(0, i)] = part.Substring(i + 1); }
            return d;
        }
        static string Join(Dictionary<string, string> d, char sep)
        {
            var sb = new StringBuilder(); foreach (var kv in d) { if (sb.Length > 0) sb.Append(';'); sb.Append(kv.Key).Append(sep).Append(kv.Value); }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ casting by command (the native activated ability of an equipped technique)
        public override bool WantEvent(int ID, int cascade) { return ID == CommandEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(CommandEvent E)
        {
            string id = QebMa.IdOf(E.Command);
            if (id != null) { try { QebMa.Execute(ParentObject, id, null); } catch (Exception x) { MetricsManager.LogError("QebMartial.Command: " + x); } return false; }
            return base.HandleEvent(E);
        }
        public override bool FireEvent(Event E)
        {
            // CommandEvent.Send fires this legacy event first; consuming it keeps the modern dispatch from casting a second time.
            string id = QebMa.IdOf(E.ID);
            if (id != null) { try { QebMa.Execute(ParentObject, id, null); } catch (Exception x) { MetricsManager.LogError("QebMartial.Fire: " + x); } return false; }
            return base.FireEvent(E);
        }

        // ------------------------------------------------------------------ known techniques and mastery
        public bool Knows(string id) { return !string.IsNullOrEmpty(id) && Map(Known).ContainsKey(id); }
        public double Points(string id) { string v; double p; return Map(Known).TryGetValue(id ?? "", out v) && double.TryParse(v, NumberStyles.Float, CI, out p) ? p : 0; }
        public List<string> KnownIds() { var l = new List<string>(Map(Known).Keys); l.Sort(StringComparer.Ordinal); return l; }
        public int KnownCount { get { return Map(Known).Count; } }
        public bool Learn(string id) { var d = Map(Known); if (string.IsNullOrEmpty(id) || d.ContainsKey(id)) return false; d[id] = "0"; Known = Join(d, ':'); return true; }
        public void SetPoints(string id, double pts) { var d = Map(Known); if (!d.ContainsKey(id)) return; d[id] = Math.Round(pts, 3).ToString("0.###", CI); Known = Join(d, ':'); }
        public void Forget(string id) { var d = Map(Known); if (d.Remove(id)) Known = Join(d, ':'); Unequip(id); }

        // ------------------------------------------------------------------ loadout
        public List<string> SlotIds() { var l = new List<string>(); if (!string.IsNullOrEmpty(Slots)) foreach (var s in Slots.Split(';')) if (s.Length > 0) l.Add(s); return l; }
        public bool Equipped(string id) { return SlotIds().Contains(id); }
        public void SetSlots(List<string> ids) { Slots = string.Join(";", ids); }
        public bool Unequip(string id) { var l = SlotIds(); if (!l.Remove(id)) return false; SetSlots(l); return true; }
        public Guid AbilityOf(string id) { string v; Guid g; return Map(Abil).TryGetValue(id ?? "", out v) && Guid.TryParse(v, out g) ? g : Guid.Empty; }
        public int CdOf(string id) { string v; int n; return Map(Cd).TryGetValue(id ?? "", out v) && int.TryParse(v, NumberStyles.Integer, CI, out n) ? n : 0; }
        public void SetCd(string id, int turns) { var d = Map(Cd); if (turns <= 0) d.Remove(id); else d[id] = turns.ToString(CI); Cd = Join(d, '='); }
        public void SetAbility(string id, Guid g) { var d = Map(Abil); if (g == Guid.Empty) d.Remove(id); else d[id] = g.ToString("N"); Abil = Join(d, '='); }
        public List<string> AbilityIds() { return new List<string>(Map(Abil).Keys); }

        // ------------------------------------------------------------------ mastery award bookkeeping (the anti-loop gap)
        public long LastAward(string id) { string v; long t; return Map(Award).TryGetValue(id ?? "", out v) && long.TryParse(v, NumberStyles.Integer, CI, out t) ? t : 0; }
        public void SetAward(string id, long turn) { var d = Map(Award); d[id] = turn.ToString(CI); Award = Join(d, '='); }

        // ------------------------------------------------------------------ study progress
        public int StudyDone(string id) { string v; int n; return Map(StudyProg).TryGetValue(id ?? "", out v) && int.TryParse(v, NumberStyles.Integer, CI, out n) ? n : 0; }
        public void SetStudy(string id, int turns) { var d = Map(StudyProg); if (turns <= 0) d.Remove(id); else d[id] = turns.ToString(CI); StudyProg = Join(d, '='); }

        // ------------------------------------------------------------------ one-time grants and discovery
        public bool Grant(string key) { var set = new HashSet<string>((Granted ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)); if (!set.Add(key)) return false; Granted = string.Join(";", set); return true; }
        public bool HasGrant(string key) { return new HashSet<string>((Granted ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)).Contains(key); }
        public bool IsSeen(string id) { return new HashSet<string>((Seen ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)).Contains(id); }
        public void See(string id) { if (string.IsNullOrEmpty(id) || IsSeen(id)) return; Seen = string.IsNullOrEmpty(Seen) ? id : Seen + ";" + id; }
    }
}

namespace XRL.World.Effects
{
    // Shared by every guard-like effect: the caster's identity and what the effect came from.
    [Serializable]
    public abstract class QebMaEffect : Effect
    {
        public string TechId = "", SourceID = "";
        public int SourceMajor;          // the caster's major realm when the effect was made (for the afterimage realm comparison)
        public override bool UseStandardDurationCountdown() { return true; }
    }

    // Guard slot. Absorbs a pool of damage AFTER the game's realm scaling and native resistance (BeforeTookDamage runs after both); never a second realm ratio.
    [Serializable]
    public class QebMaBarrier : QebMaEffect
    {
        public int Pool, Absorbed;
        public QebMaBarrier() { DisplayName = "spirit barrier"; Duration = 6; }
        public QebMaBarrier(string tech, string name, int pool, int turns, string source, int major) : this() { TechId = tech; DisplayName = name; Pool = Math.Max(1, pool); Duration = Math.Max(1, turns); SourceID = source ?? ""; SourceMajor = major; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Absorbs " + Pool + " more damage (after your resistances) for " + Duration + " turns."; }
        public override bool Apply(GameObject obj) { return !QebMa.GuardSlotBusy(obj); }
        public override bool WantEvent(int id, int cascade) { return id == BeforeTookDamageEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent e)
        {
            if (Duration > 0 && Pool > 0 && e.Damage != null && e.Damage.Amount > 0)
            {
                int a = 0; int pool = Pool; a = QebMaMath.BarrierAbsorb(ref pool, e.Damage.Amount); Pool = pool;
                e.Damage.Amount -= a; Absorbed += a;
                if (a > 0 && Object.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage(DisplayName + " absorbs " + a + " damage (" + Pool + " remains).", 'C');
                if (Pool <= 0) Object.RemoveEffect(this);
            }
            return base.HandleEvent(e);
        }
    }

    // Guard slot. A percentage of every blow is turned aside and the stance grants armour; it cannot be combined with a barrier or a riposte stance.
    [Serializable]
    public class QebMaStance : QebMaEffect
    {
        public double Pct; public int AV; public bool Anchor;
        public QebMaStance() { DisplayName = "spirit stance"; Duration = 6; }
        public QebMaStance(string tech, string name, double pct, int av, bool anchor, int turns, string source, int major) : this() { TechId = tech; DisplayName = name; Pct = pct; AV = av; Anchor = anchor; Duration = Math.Max(1, turns); SourceID = source ?? ""; SourceMajor = major; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Blows are reduced by " + (int)Pct + "% and AV +" + AV + (Anchor ? "; you cannot be shoved." : "") + " for " + Duration + " turns."; }
        public override bool Apply(GameObject obj) { if (QebMa.GuardSlotBusy(obj)) return false; if (AV != 0) StatShifter.SetStatShift("AV", AV); return true; }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
        public override bool WantEvent(int id, int cascade) { return id == BeforeTookDamageEvent.ID || id == PooledEvent<CanBeInvoluntarilyMovedEvent>.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent e)
        {
            if (Duration > 0 && e.Damage != null && e.Damage.Amount > 0) e.Damage.Amount = QebMaMath.ReduceDamage(e.Damage.Amount, Pct);
            return base.HandleEvent(e);
        }
        public override bool HandleEvent(CanBeInvoluntarilyMovedEvent e)
        {
            if (Anchor && Duration > 0 && e.Object == Object) return false;   // an earth or gravity stance cannot be shoved, pulled or thrown
            return base.HandleEvent(e);
        }
    }

    // Ward slot. A percentage resistance against the damage family of its element.
    [Serializable]
    public class QebMaWard : QebMaEffect
    {
        public double Pct; public string Family = "Elemental";
        public QebMaWard() { DisplayName = "spirit ward"; Duration = 8; }
        public QebMaWard(string tech, string name, string family, double pct, int turns, string source, int major) : this() { TechId = tech; DisplayName = name; Family = family; Pct = pct; Duration = Math.Max(1, turns); SourceID = source ?? ""; SourceMajor = major; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return Family + " damage is reduced by " + (int)Pct + "% for " + Duration + " turns."; }
        public override bool Apply(GameObject obj) { return !obj.HasEffect<QebMaWard>(); }
        public bool Covers(Damage d)
        {
            if (d == null) return false;
            switch (Family)
            {
                case "Heat": return d.IsHeatDamage();
                case "Cold": return d.IsColdDamage();
                case "Electric": return d.IsElectricDamage();
                case "Poison": return d.HasAttribute("Poison");
                case "Acid": return d.IsAcidDamage();
                case "Mental": return d.HasAttribute("Mental") || d.HasAttribute("Soul");
                case "Physical": return !d.HasAttribute("Mental") && !d.HasAttribute("Soul") && !d.IsHeatDamage() && !d.IsColdDamage() && !d.IsAcidDamage() && !d.IsElectricDamage();
                case "Radiant": return d.HasAttribute("Light") || d.HasAttribute("Radiant") || d.HasAttribute("Laser");
                case "Void": return d.HasAttribute("Disintegration") || d.HasAttribute("Void");
                default: return d.IsHeatDamage() || d.IsColdDamage() || d.IsElectricDamage() || d.IsAcidDamage();
            }
        }
        public override bool WantEvent(int id, int cascade) { return id == BeforeTookDamageEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent e)
        {
            if (Duration > 0 && e.Damage != null && e.Damage.Amount > 0 && Covers(e.Damage)) e.Damage.Amount = QebMaMath.ReduceDamage(e.Damage.Amount, Pct);
            return base.HandleEvent(e);
        }
    }

    // Guard slot. The next blows that land from an adjacent creature are answered at once with a strike of the technique's own element.
    [Serializable]
    public class QebMaRiposte : QebMaEffect
    {
        public int Charges, Amount, Pen; public string DType = "Physical", Label = "a riposte"; public bool Busy;
        public QebMaRiposte() { DisplayName = "riposte stance"; Duration = 6; }
        public QebMaRiposte(string tech, string name, int charges, int amount, int pen, string dtype, int turns, string source, int major) : this() { TechId = tech; DisplayName = name; Charges = Math.Max(1, charges); Amount = Math.Max(1, amount); Pen = pen; DType = dtype; Label = name; Duration = Math.Max(1, turns); SourceID = source ?? ""; SourceMajor = major; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Answers the next " + Charges + " adjacent blow" + (Charges > 1 ? "s" : "") + " with a counterstrike, for " + Duration + " turns."; }
        public override bool Apply(GameObject obj) { return !QebMa.GuardSlotBusy(obj); }
        public override bool WantEvent(int id, int cascade) { return id == TookDamageEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(TookDamageEvent e)
        {
            try
            {
                if (!Busy && Duration > 0 && Charges > 0 && e.Actor != null && e.Actor != Object && e.Damage != null && e.Damage.Amount > 0 && QebMa.Adjacent(Object, e.Actor) && QebWorld.Hostile(Object, e.Actor))
                {
                    Busy = true; Charges--;
                    var b = QebBudget.Beat();
                    // the strike itself is scaled once by the game's attacker hook; nothing is multiplied here
                    try { QebWorld.Strike(Object, e.Actor, DType, Amount, Pen, Label, QebPolicy.Precise, ref b); } finally { Busy = false; }
                    if (Charges <= 0) Object.RemoveEffect(this);
                }
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB riposte: " + x.Message); }
            return base.HandleEvent(e);
        }
    }

    // Evasion slot. Charges that turn a blow aside entirely; the chance depends on the realm difference to the attacker (bounded, never certain, never hopeless).
    [Serializable]
    public class QebMaAfterimage : QebMaEffect
    {
        public int Charges, Pct, Spent;
        public QebMaAfterimage() { DisplayName = "afterimage"; Duration = 6; }
        public QebMaAfterimage(string tech, string name, int charges, int pct, int turns, string source, int major) : this() { TechId = tech; DisplayName = name; Charges = Math.Max(1, charges); Pct = pct; Duration = Math.Max(1, turns); SourceID = source ?? ""; SourceMajor = major; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Up to " + Charges + " blow" + (Charges > 1 ? "s" : "") + " strike an afterimage instead (about " + Pct + "% against an equal), for " + Duration + " turns."; }
        public override bool Apply(GameObject obj) { return !QebMa.EvasionSlotBusy(obj); }
        public override bool WantEvent(int id, int cascade) { return id == BeforeTookDamageEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent e)
        {
            if (Duration > 0 && Charges > 0 && e.Damage != null && e.Damage.Amount > 0)
            {
                int chance = QebMaMath.EvadeChance(QebMa.Model, Pct, SourceMajor, QebCv.MajorOf(e.Actor));
                if (Stat.Random(1, 100) <= chance)
                {
                    e.Damage.Amount = 0; Charges--; Spent++;
                    if (Object.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage("The blow strikes only an afterimage.", 'C');
                    if (Charges <= 0) Object.RemoveEffect(this);
                }
            }
            return base.HandleEvent(e);
        }
    }

    // Evasion slot. A bounded dodge bonus for some turns.
    [Serializable]
    public class QebMaEvade : QebMaEffect
    {
        public int DV;
        public QebMaEvade() { DisplayName = "fleet step"; Duration = 6; }
        public QebMaEvade(string tech, string name, int dv, int turns, string source, int major) : this() { TechId = tech; DisplayName = name; DV = dv; Duration = Math.Max(1, turns); SourceID = source ?? ""; SourceMajor = major; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "DV +" + DV + " for " + Duration + " turns."; }
        public override bool Apply(GameObject obj) { if (QebMa.EvasionSlotBusy(obj)) return false; StatShifter.SetStatShift("DV", DV); return true; }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); }
    }

    // Evasion slot. Missile and thrown damage may be turned aside (charges).
    [Serializable]
    public class QebMaDeflect : QebMaEffect
    {
        public int Charges, Pct;
        public QebMaDeflect() { DisplayName = "deflecting guard"; Duration = 6; }
        public QebMaDeflect(string tech, string name, int charges, int pct, int turns, string source, int major) : this() { TechId = tech; DisplayName = name; Charges = Math.Max(1, charges); Pct = pct; Duration = Math.Max(1, turns); SourceID = source ?? ""; SourceMajor = major; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Up to " + Charges + " missile" + (Charges > 1 ? "s" : "") + " are turned aside (" + Pct + "% each), for " + Duration + " turns."; }
        public override bool Apply(GameObject obj) { return !QebMa.EvasionSlotBusy(obj); }
        public override bool WantEvent(int id, int cascade) { return id == BeforeTookDamageEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent e)
        {
            if (Duration > 0 && Charges > 0 && e.Damage != null && e.Damage.Amount > 0 && (e.Projectile != null || e.Indirect == false && e.Actor != null && !QebMa.Adjacent(Object, e.Actor)) && e.Damage.HasAttribute("Physical") | e.Projectile != null)
            {
                if (Stat.Random(1, 100) <= Pct)
                {
                    e.Damage.Amount = 0; Charges--;
                    if (Object.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage("You turn the missile aside.", 'C');
                    if (Charges <= 0) Object.RemoveEffect(this);
                }
            }
            return base.HandleEvent(e);
        }
    }

    // Mend slot. Hit points returned over several turns; refused when already whole.
    [Serializable]
    public class QebMaMend : QebMaEffect
    {
        public int Total, Left, Ticks;
        public QebMaMend() { DisplayName = "mending breath"; Duration = 5; }
        public QebMaMend(string tech, string name, int total, int ticks, string source, int major) : this() { TechId = tech; DisplayName = name; Total = Math.Max(1, total); Left = Total; Ticks = Math.Max(1, ticks); Duration = Ticks; SourceID = source ?? ""; SourceMajor = major; }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "Restores " + Left + " more hit points over " + Duration + " turns."; }
        public override bool Apply(GameObject obj) { return !obj.HasEffect<QebMaMend>(); }
        public override bool WantEvent(int id, int cascade) { return id == EndTurnEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(EndTurnEvent e)
        {
            if (Left > 0 && Duration > 0)
            {
                int per = Math.Max(1, (int)Math.Ceiling(Left / (double)Math.Max(1, Duration)));
                int give = Math.Min(Left, per);
                int before = Object.hitpoints; Object.Heal(give, Message: false);
                Left -= give;   // hit points already full still use the tick up; the total is a ceiling, never a debt
                if (Left <= 0) Object.RemoveEffect(this);
            }
            return base.HandleEvent(e);
        }
    }

    // Periodic damage (rend): one tick in each of the next Ticks game turns, whatever the bearer's speed (tick and countdown share EndTurn).
    // Each tick is its own native damage packet, scaled once by the game's attacker hook like any other. A wound outlives its author: it then has no
    // attacker, so no hook scales it, and the offence the author had when it was dealt counts instead: here SourceMajor holds QebCv.Offence, not a realm
    // (released versions never set or read it on this class).
    [Serializable]
    public class QebMaDot : QebMaEffect
    {
        public int Per, Ticks, Pen; public string DType = "Physical", Label = "a rending wound"; public bool Busy;
        [NonSerialized] double left;
        public QebMaDot() { DisplayName = "rending wound"; Duration = 4; }
        public QebMaDot(string tech, string name, int per, int ticks, int pen, string dtype, string source) : this() { TechId = tech; DisplayName = name; Label = name; Per = Math.Max(1, per); Ticks = Math.Max(1, ticks); Duration = Ticks; Pen = pen; DType = dtype; SourceID = source ?? ""; }
        public override bool UseStandardDurationCountdown() { return false; }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE | TYPE_METABOLIC; }
        public override string GetDetails() { return Per + " damage each turn for " + Duration + " more turns."; }
        public override bool Apply(GameObject obj) { var fx = obj.Effects; for (int i = 0; i < fx.Count; i++) { var d = fx[i] as QebMaDot; if (d != null && d != this && d.TechId == TechId && d.SourceID == SourceID) return false; } return true; }
        public override bool WantEvent(int id, int cascade) { return id == EndTurnEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(EndTurnEvent e)
        {
            if (!Busy && Duration > 0 && Per > 0)
            {
                Busy = true;
                try
                {
                    GameObject src = null; try { src = SourceID.Length > 0 ? GameObject.FindByID(SourceID) : null; } catch (Exception) { }
                    if (src == Object || !GameObject.Validate(src)) src = null;
                    var b = QebBudget.Beat();
                    QebWorld.Strike(src, Object, DType, src == null ? QebCv.ScaleLeft(Per, SourceMajor, Object, ref left) : Per, Pen, Label, QebPolicy.Precise, ref b);
                }
                catch (Exception x) { MetricsManager.LogWarning("QEB dot: " + x.Message); }
                finally { Busy = false; Duration--; }
            }
            return base.HandleEvent(e);
        }
    }

    // Telegraphed area damage (descent). Lives on the caster, remembers the cell by zone id and coordinates, resolves after its delay if the caster is still in that zone.
    [Serializable]
    public class QebMaPending : QebMaEffect
    {
        public string ZoneID = "", DType = "Physical", Label = "a descending technique", Family = "";
        public int X, Y, Radius, Amount, Pen, Cap, Rider, Delay; public bool Done;
        public QebMaPending() { DisplayName = "gathering technique"; Duration = 2; }
        public override bool UseStandardDurationCountdown() { return false; }   // counted in EndTurn below: a fast caster must not lose the technique
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails() { return "A technique descends on a marked place in " + Duration + " turns."; }
        public override bool Apply(GameObject obj) { return !obj.HasEffect<QebMaPending>(); }
        public override bool WantEvent(int id, int cascade) { return id == EndTurnEvent.ID || base.WantEvent(id, cascade); }
        public override bool HandleEvent(EndTurnEvent e)
        {
            if (Done) return base.HandleEvent(e);
            try
            {
                var z = Object.CurrentZone;
                if (z == null || z.ZoneID != ZoneID) { Done = true; Object.RemoveEffect(this); return base.HandleEvent(e); }   // left the zone: the technique is lost, nothing resolves elsewhere
                if (Duration <= 1) { Done = true; QebMa.ResolveDescent(this, z); Object.RemoveEffect(this); }
                else { QebMa.MarkDescent(this, z); Duration--; }
            }
            catch (Exception x) { Done = true; MetricsManager.LogWarning("QEB descent: " + x.Message); try { Object.RemoveEffect(this); } catch (Exception) { } }
            return base.HandleEvent(e);
        }
    }
}
