using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;
using QudEvolutionBenchmark;

// =====================================================================================================================
// v0.5.0 M4c QebMechanicsControl: MECHANICS_LIBRARY.md section 4.3 (hard control and suppression).
//
// Registered ids (QebControlModule): root, anchor-lock, stall, silence, cooldown-shift, stabilize, veto, beguile,
// pacify, rust, proscription.
// Saved state: NEW effect classes only (QebRooted, QebAnchorLock, QebSilenced, QebStabilized, QebVeto, QebBeguiler,
//   QebPacified, QebProscribed; all QebMechFx, Schema 1); the stall lockout is a C-WINDOW int property
//   (qeb.mech.lock.stall). Native Paralyzed / Beguiled / Rusted are serialized by the game.
// Native basis (decompile of build 2.0.211.57):
//   movement veto: "LeaveCell" / "IsMobile" string events, Forced and Type=Teleporting exempt, UseEnergy(1000) on a
//     refused step (XRL.World.Effects/Stuck.cs:433-480).  [root; the MoveSpeed +1000 fallback is applied as well]
//   transit veto: "InitiateRealityDistortionTransit" fired on the moving object by CellTeleport (GameObject.cs:2433-2448),
//     handled the same way by RealityStabilized (RealityStabilized.cs:269, :941).  [anchor-lock, stabilize]
//   Paralyzed(int Duration, int SaveTarget) (Paralyzed.cs:20); GameObject.ForfeitTurn(bool) (GameObject.cs:18033).
//   ActivatedAbilities.AbilityByGuid, ActivatedAbilityEntry.Cooldown (segments, 10 per round; setter registers the
//     CommandCooldown), Command, Class, Toggleable (ActivatedAbilities.cs:183, ActivatedAbilityEntry.cs:259-286).
//   ApplyEffectEvent: GameObject.ApplyEffect -> ApplyEffectEvent.Check -> HandleEvent false vetoes (GameObject.cs:6238,
//     ApplyEffectEvent.cs:66-80).  [veto, stabilize]
//   Beguiled(GameObject Beguiler, int Level, bool Independent) (Beguiled.cs:37). Its Apply calls Beguiling.SyncTarget,
//     which reads GetCompanionLimitEvent "Beguiling" (Beguiling.cs:263-288); a limit of 0 indexes an empty array, so the
//     caster carries QebBeguiler, which adds 1 to that limit exactly like Beguiling.HandleEvent(GetCompanionLimitEvent)
//     (Beguiling.cs:32-38). Beguiled.Remove ends the allegiance (RemoveAllegiance<AllyBeguile>, Beguiled.cs:103-114).
//   Brain.StopFighting(GameObject Target, bool Involuntary) (Brain.cs:1127).  [pacify]
//   Rusted: Apply requires a Metal part; an already Rusted item is destroyed (Rusted.cs:42-66), so rust never touches
//     an item that already has Rusted.
// =====================================================================================================================
namespace QudEvolutionBenchmark
{
    public sealed class QebControlModule : IQebMechanicModule
    {
        public void Register()
        {
            QebMechanics.Register("root", Root, QebMechFlags.Harmful | QebMechFlags.Notes, null, RootCheck);
            QebMechanics.Register("anchor-lock", AnchorLock, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("stall", Stall, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("silence", Silence, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("cooldown-shift", CooldownShift, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("stabilize", Stabilize, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("veto", Veto, QebMechFlags.Beneficial | QebMechFlags.Notes);
            QebMechanics.Register("beguile", Beguile, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("pacify", Pacify, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("rust", Rust, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.Register("proscription", Proscription, QebMechFlags.Harmful | QebMechFlags.Notes);
            QebMechanics.AddHook(QebMechHookKind.ZoneChange, EndCharm);
            QebMechanics.AddHook(QebMechHookKind.Death, EndCharm);
        }
        // beguile G-ZONE / caster death: the charm ends (QebBeguiler.Remove releases the target natively).
        static void EndCharm(GameObject o) { var b = QebMechFx.Find<QebBeguiler>(o, null); if (b != null) o.RemoveEffect(b); }
        // The player is never controlled by an ally's technique (Indiscriminate included).
        static bool PlayerShield(QebMechContext c, GameObject h) { return h.IsPlayer() && QebWorld.Ally(c.Actor, h); }

        // ---------------- root ----------------
        // v0.9.4, only for a row that crushes or needs a thread; every other binding row is cast as before.
        static string RootCheck(QebMechContext c, QebMechAtom a, Cell cursor)
        {
            if (a.Index != 0 || c.Phase != QebMechPhase.Cast || !(a.Params.Has("needs_thread") || a.Params.Has("crush_tick"))) return null;
            foreach (var h in ApexCombat.Creatures(cursor, c.Actor)) if (QebWorld.Ally(c.Actor, h)) return "choose a creature that is not your ally.";
            return !a.Params.Has("needs_thread") || QebLattice.Beside(c.Actor, cursor) ? null : "choose a creature on or beside one of your threads.";
        }
        static int Root(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", QebMx.Num(c, a, "bound_turns", QebMx.Num(c, a, "snared_turns_by_rank", 2))) + QebScale.SeverityTurns(c.Stage, c.Rank), 1, 4);
            string mode = c.Str(a, "mode", null);
            int brk = Math.Max(0, QebMx.Num(c, a, "break_damage", 0)), coil = mode == "bind" ? QebMx.Clamp(QebMx.Num(c, a, "coil_pct", 15), 0, 50) : 0;
            int cap = Math.Max(1, QebMx.Num(c, a, "max_bound", c.Cap + 8)), n = 0; var list = c.Victims;
            int crush = QebMx.Num(c, a, "crush_tick", 0), dv = Math.Abs(QebMx.Num(c, a, "bound_dv", 0)); bool full;   // v0.9.4 (draconic coil): the coils tighten every turn of the bond
            if (c.Facts != null) return c.Note("turns", turns, "break", brk, "coil", coil, "dc", QebMx.Dc(c, a, "Strength", 14 + c.Stage), "crush", crush > 0 ? c.Scale(crush) : 0, "dv", -dv);
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h) || PlayerShield(c, h) || h.IsFlying) continue;   // fliers are immune unless grounded
                int held = QebMx.Saves(c, a, h, "Strength", 14 + c.Stage) ? c.SavedTurns : turns; if (held <= 0) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (!QebRooted.Grant(h, c.Actor, c.Tech.Id, held, brk, coil, mode)) continue;
                n++; if (crush > 0 && c.Charge(QebCharge.Effects)) QebAffliction.Add(h, c.Actor, c.Tech.Id, "crushed", 1, 1, turns, dv, c.Scale(crush), c.Scale(crush), "Shear", c.Stage, c.Rank, out full);
            }
            return n;
        }

        // ---------------- anchor-lock ----------------
        static int AnchorLock(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", 3 + c.Stage / 2), 1, 20), n = 0; var list = c.Victims;
            if (c.Facts != null) return c.Note("turns", turns);
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true) || h.IsPlayer() && !QebWorld.Hostile(c.Actor, h)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebAnchorLock.Grant<QebAnchorLock>(h, c.Actor, c.Tech.Id, turns)) n++;
            }
            return n;
        }

        // ---------------- stall ----------------
        static int Stall(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            bool forfeit = c.Str(a, "mode", "paralyze") == "forfeit";
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", QebMx.Num(c, a, "stall_turns", 1)), 1, 3);
            int lockout = Math.Max(3, QebMx.Num(c, a, "per_target_lockout_turns", 3)), dc = QebMx.Num(c, a, "dc", 14 + c.Stage) + QebScale.DcBonus(c.Rank), n = 0;
            var list = c.Victims;
            if (c.Facts != null) return c.Note("turns", turns, "lockout", lockout, "dc", QebMx.Dc(c, a, "Willpower", 14 + c.Stage));
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h) || PlayerShield(c, h) || c.Tech.Params.At("allies_stall", c.Stage, 1) == 0 && QebWorld.Ally(c.Actor, h)) continue;
                if (QebMechanics.Locked(h, "stall")) continue;                       // G-ENERGY: no stun-lock (C-WINDOW)
                if (QebMx.Saves(c, a, h, "Willpower", 14 + c.Stage)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                bool ok;
                if (forfeit) { h.ForfeitTurn(); ok = true; }
                else ok = !h.HasEffect<Paralyzed>() && h.ApplyEffect(new Paralyzed(turns, dc), c.Actor);
                if (ok) { QebMechanics.Lock(h, "stall", lockout + (forfeit ? 0 : turns)); n++; }
            }
            return n;
        }

        // ---------------- silence ----------------
        static int Silence(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", QebMx.Num(c, a, "silence_turns", 2)), 1, 4);
            string scope = c.Str(a, "scope", "abilities"), allow = c.Str(a, "allow", "");
            int n = 0; var list = c.Victims;
            if (c.Facts != null) return c.Note("turns", turns, "dc", QebMx.Dc(c, a, null, 14 + c.Stage));
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true) || PlayerShield(c, h)) continue;
                if (QebMx.Saves(c, a, h, null, 14 + c.Stage)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebSilenced.Grant(h, c.Actor, c.Tech.Id, turns, scope == "mutations", allow)) n++;
            }
            return n;
        }

        // ---------------- cooldown-shift ----------------
        // QEB Domain / ultimate / toggle commands are never shifted (qeb.cmd.law.<k>.d|u|toggle, qeb.cmd.apex.<l>.d|u).
        public static bool Protected(ActivatedAbilityEntry e)
        {
            var cmd = e == null ? null : e.Command; if (cmd == null) return true;
            if (!cmd.StartsWith("qeb.cmd.", StringComparison.Ordinal)) return false;
            return cmd.EndsWith(".d", StringComparison.Ordinal) || cmd.EndsWith(".u", StringComparison.Ordinal) || cmd.EndsWith(".toggle", StringComparison.Ordinal) || e.Toggleable;
        }
        static int CooldownShift(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            bool steal = c.Str(a, "mode", "lengthen") == "steal";
            int rounds = QebMx.Clamp(Math.Abs(QebMx.Num(c, a, "delta", QebMx.Num(c, a, "cooldown_add_rounds", QebMx.Num(c, a, "steal_cooldown_rounds", 2)))), 1, 10);
            int count = QebMx.Clamp(QebMx.Num(c, a, "count", 2), 1, 6), lockout = Math.Max(0, QebMx.Num(c, a, "per_target_lockout_turns", 0));
            if (c.Facts != null) return c.Note("rounds", rounds, "abilities", count, "lockout", lockout, "back", steal ? Math.Max(1, QebMx.Num(c, a, "self_cooldown_reduction_cap", 6)) : 0, "dc", QebMx.Dc(c, a, null, 14 + c.Stage));
            int stolen = 0, n = 0; var list = c.Victims;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true) || PlayerShield(c, h)) continue;
                if (lockout > 0 && !QebMechanics.Gate(c.Actor, QebMechanics.KAfflict, h, lockout, 0xCD)) continue;
                if (QebMx.Saves(c, a, h, null, 14 + c.Stage)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                int done = Lengthen(h, rounds * 10, count);
                if (done > 0) { n++; stolen += rounds; }
            }
            if (steal && stolen > 0) Shorten(c.Actor, 10 * Math.Min(stolen, Math.Max(1, QebMx.Num(c, a, "self_cooldown_reduction_cap", 6))));
            return n;
        }
        // Only abilities already on cooldown are lengthened; a shift never pushes a cooldown past 100 rounds.
        public static int Lengthen(GameObject h, int segments, int count)
        {
            var aa = h == null ? null : h.ActivatedAbilities; if (aa == null || aa.AbilityByGuid == null || segments <= 0) return 0;
            int done = 0;
            foreach (var kv in aa.AbilityByGuid)
            {
                if (done >= count) break;
                var e = kv.Value; if (e == null || Protected(e)) continue;
                try { int cd = e.Cooldown; if (cd > 0 && cd < 1000) { e.Cooldown = Math.Min(1000, cd + segments); done++; } }
                catch (Exception x) { MetricsManager.LogWarning("QEB cooldown-shift skipped an ability: " + x.Message); }
            }
            return done;
        }
        // The caster's own QEB signature/support/starter cooldowns: each shortened by up to half of what remains, never
        // below one round (never free); Domains, ultimates and toggles untouched. budget = total segments for this cast.
        public static int Shorten(GameObject o, int budget)
        {
            var aa = o == null ? null : o.ActivatedAbilities; if (aa == null || aa.AbilityByGuid == null || budget <= 0) return 0;
            int used = 0;
            foreach (var kv in aa.AbilityByGuid)
            {
                if (used >= budget) break;
                var e = kv.Value; if (e == null || e.Command == null || !e.Command.StartsWith("qeb.cmd.", StringComparison.Ordinal) || Protected(e)) continue;
                try
                {
                    int cd = e.Cooldown; if (cd <= 10) continue;
                    int cut = Math.Min(budget - used, Math.Min(cd / 2, cd - 10)); if (cut <= 0) continue;
                    e.Cooldown = cd - cut; used += cut;
                }
                catch (Exception x) { MetricsManager.LogWarning("QEB cooldown steal skipped an ability: " + x.Message); }
            }
            return used;
        }

        // ---------------- stabilize ----------------
        static int Stabilize(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", QebMx.Num(c, a, "stabilize_turns", 2)), 1, 10), n = 0; var list = c.Victims;
            if (c.Facts != null) return c.Note("turns", turns);
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                // Never native RealityStabilized (section 6): anchor-lock semantics plus a dispel of beneficial
                // TEMPORAL|DIMENSIONAL effects, plus a veto on new QEB-sourced ones for the duration.
                bool any = QebAnchorLock.Grant<QebStabilized>(h, c.Actor, c.Tech.Id, turns);
                if (QebEffectsModule.DispelOne(h, Effect.TYPE_TEMPORAL | Effect.TYPE_DIMENSIONAL, 2, null) > 0) any = true;
                if (any) n++;
            }
            return n;
        }

        // ---------------- veto ----------------
        const string ControlList = "Confused|Terrified|Paralyzed|Beguiled|Dominated|Proselytized|Stun";
        static int Veto(QebMechContext c, QebMechAtom a)
        {
            string mode = c.Str(a, "mode", c.Str(a, "veto_types.mode", "contest"));
            string allow = c.Str(a, "allowlist", c.Str(a, "veto_types.allowlist", c.Str(a, "effects", ControlList)));
            int bits = QebMx.Num(c, a, "bits", 0);
            if (bits == 0) { var arr = (a ?? c.Atom).Params.Ints("bits") ?? (a ?? c.Atom).Params.Ints("veto_effect_type_bits"); if (arr != null) for (int i = 0; i < arr.Length; i++) bits |= arr[i]; }
            if (mode == "bits" && bits == 0) bits = Effect.TYPE_RESPIRATORY | Effect.TYPE_CIRCULATORY;   // bloodless
            int charges = QebMx.Clamp(QebMx.Num(c, a, "charges", QebMx.Num(c, a, "vetoes_per_ally", 2)), 1, 10);
            int turns = c.Phase == QebMechPhase.Passive ? 0 : QebMx.Clamp(QebMx.Num(c, a, "turns", QebMx.Num(c, a, "duration_turns", 10)), 1, 100);
            int dc = QebMx.Num(c, a, "dc", 14 + c.Stage) + QebScale.DcBonus(c.Rank), once = QebMx.Clamp(QebMx.Num(c, a, "once_per_turns", 3), 1, 20);
            if (c.Facts != null) return c.Note("charges", charges, "turns", turns, "every", once, "dc", dc);
            if (c.Phase == QebMechPhase.Passive) return QebVeto.Grant(c.Actor, c.Actor, c.Tech.Id, mode, allow, bits, charges, dc, once, 0) ? 1 : 0;
            int n = 0, cap = c.Tech.Geometry == QebMechGeo.Self && c.Radius == 0 ? 1 : c.Cap + 4; var list = QebMx.Friends(c);
            for (int i = 0; i < list.Count && n < cap; i++)
            {
                var f = list[i]; if (!QebMx.Help(c, f)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebVeto.Grant(f, c.Actor, c.Tech.Id, mode, allow, bits, charges, dc, once, turns)) n++;
            }
            return n;
        }

        // ---------------- beguile ----------------
        static int Beguile(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", 2 + c.Stage / 2), 1, 30), over = QebMx.Num(c, a, "max_level", 2);
            string stat = QebMx.SaveStat(c.Str(a, "save", null), null);
            if (c.Facts != null) return c.Note("turns", turns, "levels", over, "dc", QebMx.Dc(c, a, null, 14 + c.Stage));
            var list = c.Victims;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                if (!QebMx.Harm(c, h, true) || h.IsImportant() || h.IsPlayer() || h.Brain == null || h.Level > c.Actor.Level + over) continue;
                bool resisted = stat != null ? QebMx.Saves(c, a, h, stat, 14 + c.Stage) : !QebMental.Penetrates(c.Actor, h, c.Stage, c.Rank);
                if (resisted) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebBeguiler.Charm(c.Actor, h, c.Tech.Id, turns)) return 1;   // one beguiled creature per caster
            }
            return 0;
        }

        // ---------------- pacify ----------------
        static int Pacify(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", 3 + c.Stage / 2), 1, 20), n = 0;
            string stat = QebMx.SaveStat(c.Str(a, "save", null), null); var list = c.Victims;
            if (c.Facts != null) return c.Note("turns", turns, "dc", QebMx.Dc(c, a, null, 14 + c.Stage));
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true) || h.IsImportant() || h.IsPlayer() || h.Brain == null) continue;
                bool resisted = stat != null ? QebMx.Saves(c, a, h, stat, 14 + c.Stage) : !QebMental.Penetrates(c.Actor, h, c.Stage, c.Rank);
                if (resisted) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebPacified.Grant(h, c.Actor, c.Tech.Id, turns)) n++;
            }
            return n;
        }

        // ---------------- rust ----------------
        static readonly List<GameObject> equipped = new List<GameObject>(16);
        static int Rust(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            int count = QebMx.Clamp(QebMx.Num(c, a, "count", 1), 1, 4), chance = QebMx.Clamp(QebMx.Num(c, a, "rust_chance_pct", 100), 0, 100), n = 0;
            var list = c.Victims;
            if (c.Facts != null) return c.Note("items", count, "chance", chance, "dc", QebMx.Dc(c, a, null, 13 + c.Stage));
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                // Hostile creatures only, regardless of the technique policy (section 6); never the player or player-led.
                if (!ApexCombat.Alive(h) || h == c.Actor || h.IsPlayer() || h.IsPlayerLed() || !QebWorld.Hostile(c.Actor, h) || QebWorld.Ally(c.Actor, h)) continue;
                if (chance < 100 && XRL.Rules.Stat.Random(1, 100) > chance) continue;
                if (c.Saved == null && QebMx.Saves(c, a, h, null, 13 + c.Stage)) continue;      // in an ultimate the save is for the blow: the item rusts all the same
                equipped.Clear();
                try
                {
                    h.GetEquippedObjects(equipped); int done = 0;
                    for (int j = 0; j < equipped.Count && done < count; j++)
                    {
                        var item = equipped[j];
                        if (item == null || !item.HasPart<Metal>() || item.HasEffect<Rusted>() || QebWorld.Protected(item, true)) continue;   // never dust an item
                        if (!c.Charge(QebCharge.Effects)) break;
                        if (item.ApplyEffect(new Rusted(), c.Actor)) done++;   // stays equipped (X-6)
                    }
                    if (done > 0) n++;
                }
                finally { equipped.Clear(); }
            }
            return n;
        }

        // ---------------- proscription ----------------
        static int Proscription(QebMechContext c, QebMechAtom a)
        {
            if (c.Phase == QebMechPhase.Passive) return 0;
            string forbid = c.Str(a, "forbidden", null);
            if (forbid == null) forbid = a.Params.Has("edicts.workings") ? "mutation" : a.Params.Has("edicts.violence") ? "attack" : a.Params.Has("edicts.transit") ? "move" : "mutation";
            int turns = QebMx.Clamp(QebMx.Num(c, a, "turns", 4 + c.Stage), 1, 20), lo, hi;
            QebMx.Range(c, a, "damage_per_violation", 0, 0, out lo, out hi);
            if (hi <= 0) QebMx.Range(c, a, "damage", 6 + 2 * c.Stage, 10 + 3 * c.Stage, out lo, out hi);
            string type = QebWorld.KnownType(c.Str(a, "type", null) ?? "") ? c.Str(a, "type", null) : "Disintegration";
            int n = 0; var list = c.Victims;
            if (c.Facts != null) return c.Note("turns", turns, "damage", c.Span(lo, hi));
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; if (!QebMx.Harm(c, h, true)) continue;
                if (!c.Charge(QebCharge.Effects)) break;
                if (QebProscribed.Grant(h, c.Actor, c.Tech.Id, forbid, turns, c.Scale(lo), c.Scale(hi), type, c.Stage, c.Rank)) n++;
            }
            return n;
        }
    }
}

namespace XRL.World.Effects
{
    // C-EFFECT root (4.3): movement veto (LeaveCell/IsMobile, the native Stuck pattern) plus the always-on fallback
    // MoveSpeed +1000; attacks stay allowed; forced moves and teleports are not vetoed. Ends at Duration (max 4), or once
    // break_damage has been taken. bind mode (coiling): the caster's later packets on the bearer gain CoilPct.
    [Serializable]
    public class QebRooted : QebMechFx
    {
        public int BreakDamage, Taken, CoilPct; public string Mode = "";
        public QebRooted() { DisplayName = "{{w|rooted}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, int turns, int brk, int coil, string mode)
        {
            var old = Find<QebRooted>(h, null);
            if (old != null) { old.Renew(caster, source); old.Duration = Math.Max(old.Duration, Math.Min(4, turns)); return true; }
            var e = new QebRooted { BreakDamage = brk, CoilPct = coil, Mode = mode ?? "" };
            e.Bind(caster, source, false); e.Duration = Math.Max(1, Math.Min(4, turns));
            if (mode == "bind") e.DisplayName = "{{w|bound}}"; else if (mode == "snare") e.DisplayName = "{{w|snared}}"; else if (mode == "entwine") e.DisplayName = "{{g|entwined}}";
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Can't move (attacks still allowed)." + (BreakDamage > 0 ? " Breaks after " + BreakDamage + " damage." : "") + (CoilPct > 0 ? " The binder's attacks deal +" + CoilPct + "%." : ""); }
        public override bool Apply(GameObject obj)
        {
            if (HarmRefused(obj)) return false;   // v0.6.3.1
            if (Find<QebRooted>(obj, null) != null && Find<QebRooted>(obj, null) != this) return false;
            if (obj.HasStat("MoveSpeed")) StatShifter.SetStatShift(obj, "MoveSpeed", 1000);
            return true;
        }
        public override void Remove(GameObject obj) { StatShifter.RemoveStatShifts(); base.Remove(obj); }
        public override void Register(GameObject Object, IEventRegistrar Registrar) { Registrar.Register("LeaveCell"); Registrar.Register("IsMobile"); base.Register(Object, Registrar); }
        public override bool FireEvent(Event E)
        {
            if (Duration > 0)
            {
                if (E.ID == "IsMobile") return false;
                if (E.ID == "LeaveCell" && !E.HasFlag("Forced") && E.GetStringParameter("Type") != "Teleporting")
                {
                    if (Object.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage("You are " + DisplayName + "!");
                    if (!E.HasParameter("Dragging")) Object.UseEnergy(1000);
                    return false;
                }
            }
            return base.FireEvent(E);
        }
        public override bool WantEvent(int ID, int cascade) { return ID == TookDamageEvent.ID || ID == BeforeTookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeTookDamageEvent E)
        {
            if (CoilPct > 0 && Duration > 0 && E.Damage != null && E.Damage.Amount > 0 && E.Actor != null && E.Actor.ID == CasterID)
                E.Damage.Amount += Math.Max(1, E.Damage.Amount * CoilPct / 100);
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(TookDamageEvent E)
        {
            if (BreakDamage > 0 && Duration > 0 && E.Damage != null && E.Damage.Amount > 0) { Taken += E.Damage.Amount; if (Taken >= BreakDamage) Duration = 0; }
            return base.HandleEvent(E);
        }
    }

    // C-EFFECT anchor-lock (4.3): vetoes the bearer's own reality-distortion transit (native blink/teleport).
    [Serializable]
    public class QebAnchorLock : QebMechFx
    {
        public QebAnchorLock() { DisplayName = "{{c|anchored}}"; Duration = 1; }
        public static bool Grant<T>(GameObject h, GameObject caster, string source, int turns) where T : QebAnchorLock, new()
        {
            var old = Find<T>(h, null);
            if (old != null) { old.Renew(caster, source); old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new T(); e.Bind(caster, source, false); e.Duration = Math.Max(1, turns);
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_DIMENSIONAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Cannot teleport or blink."; }
        public override void Register(GameObject Object, IEventRegistrar Registrar) { Registrar.Register("InitiateRealityDistortionTransit"); base.Register(Object, Registrar); }
        public override bool FireEvent(Event E)
        {
            if (Duration > 0 && E.ID == "InitiateRealityDistortionTransit" && E.GetGameObjectParameter("Object") == Object)
            {
                if (Object.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage("You are anchored in place.");
                return false;
            }
            return base.FireEvent(E);
        }
    }

    // C-EFFECT stabilize (4.3): anchor-lock plus a veto on new beneficial QEB-sourced TEMPORAL|DIMENSIONAL effects (phase,
    // haste). Never native RealityStabilized (section 6).
    [Serializable]
    public class QebStabilized : QebAnchorLock
    {
        public QebStabilized() { DisplayName = "{{c|stabilized}}"; Duration = 1; }
        public override string GetDetails() { return "Cannot teleport, blink, phase or be hastened by QEB workings."; }
        public override bool WantEvent(int ID, int cascade) { return ID == ApplyEffectEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(ApplyEffectEvent E)
        {
            var fx = E.Effect;
            if (Duration > 0 && fx != null && fx != this && fx.ClassName.StartsWith("Qeb", StringComparison.Ordinal))
            {
                int t = QebMx.Bits(fx);
                if ((t & TYPE_NEGATIVE) == 0 && (t & (TYPE_TEMPORAL | TYPE_DIMENSIONAL)) != 0) return false;
            }
            return base.HandleEvent(E);
        }
    }

    // C-EFFECT silence (4.3, fallback path: forced cooldown). While it lasts, every activated ability of the bearer
    // outside the allow list (scope mutations: only mutation-class entries) is held at >= the remaining rounds of
    // cooldown; natural attacks are untouched. Max 4 turns. HYPOTHESIS: a native ability-usable veto event exists; not used.
    [Serializable]
    public class QebSilenced : QebMechFx
    {
        public bool MutationsOnly; public string Allow = "";
        public QebSilenced() { DisplayName = "{{K|silenced}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, int turns, bool mutations, string allow)
        {
            var old = Find<QebSilenced>(h, null);
            if (old != null) { old.Renew(caster, source); old.Duration = Math.Max(old.Duration, Math.Min(4, turns)); old.Hold(); return true; }
            var e = new QebSilenced { MutationsOnly = mutations, Allow = allow ?? "" };
            e.Bind(caster, source, false); e.Duration = Math.Max(1, Math.Min(4, turns));
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_MENTAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Cannot use " + (MutationsOnly ? "mutations" : "activated abilities") + "."; }
        public override bool Apply(GameObject obj) { if (HarmRefused(obj) || Find<QebSilenced>(obj, null) != null) return false; return true; }
        public override void Applied(GameObject obj) { Hold(); base.Applied(obj); }
        public void Hold()
        {
            var aa = Object == null ? null : Object.ActivatedAbilities; if (aa == null || aa.AbilityByGuid == null || Duration <= 0) return;
            int want = 10 * Math.Min(4, Duration);
            foreach (var kv in aa.AbilityByGuid)
            {
                var e = kv.Value; if (e == null || e.Toggleable) continue;
                if (MutationsOnly && (e.Class == null || e.Class.IndexOf("Mutation", StringComparison.OrdinalIgnoreCase) < 0)) continue;
                if (Allow.Length > 0 && (QebMx.ListHas(Allow, e.Command) || QebMx.ListHas(Allow, e.DisplayName))) continue;
                try { if (e.Cooldown < want) e.Cooldown = want; } catch (Exception x) { MetricsManager.LogWarning("QEB silence skipped an ability: " + x.Message); }
            }
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E) { Hold(); return base.HandleEvent(E); }
    }

    // C-EFFECT veto (4.3): refuses NEGATIVE effects on application (ApplyEffectEvent). Modes: contest (a Willpower save
    // against the next listed control effect, then a once_per_turns lockout), charges (N listed effects blocked, then it
    // expires), bits (effects carrying the type bits, e.g. bloodless RESPIRATORY|CIRCULATORY; innate when Passive).
    // Mode bits never blocks a beneficial (non-NEGATIVE) effect; the other two block what their list names.
    [Serializable]
    public class QebVeto : QebMechFx
    {
        public string Mode = "contest", Allow = ""; public int Bits, Charges, Dc = 15, Once = 3;
        public QebVeto() { DisplayName = "{{Y|warded mind}}"; Duration = 1; }
        public static bool Grant(GameObject f, GameObject caster, string source, string mode, string allow, int bits, int charges, int dc, int once, int turns)
        {
            if (f == null) return false;
            var fx = f.Effects;
            for (int i = 0, n = fx.Count; i < n; i++)
            {
                var v = fx[i] as QebVeto;
                if (v != null && v.Source == source) { if (turns > 0 && !v.Passive) v.Duration = Math.Max(v.Duration, turns); v.Charges = Math.Max(v.Charges, charges); v.Bits = bits; v.Allow = allow ?? ""; return true; }
            }
            var e = new QebVeto { Mode = mode ?? "contest", Allow = allow ?? "", Bits = bits, Charges = charges, Dc = dc, Once = once };
            e.Bind(caster, source, turns <= 0); if (turns > 0) e.Duration = turns;
            e.DisplayName = e.Mode == "bits" ? "{{K|bloodless}}" : e.Mode == "charges" ? "{{Y|seal-ward}}" : "{{Y|warded mind}}";
            return f.ApplyEffect(e, caster);
        }
        // Public reader (drain veto bits): true when a veto on o blocks effects with any of these type bits.
        public static bool Blocks(GameObject o, int bits)
        {
            if (o == null) return false; var fx = o.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var v = fx[i] as QebVeto; if (v != null && v.Duration > 0 && v.Mode == "bits" && (v.Bits & bits) != 0) return true; }
            return false;
        }
        public override int GetEffectType() { return TYPE_GENERAL; }
        public override string GetDetails()
        {
            return Mode == "bits" ? "Immune to effects of type mask " + Bits + "." : Mode == "charges" ? "Blocks the next " + Charges + " of: " + Allow + "." : "Resists the next control effect with a Willpower save.";
        }
        public override bool WantEvent(int ID, int cascade) { return ID == ApplyEffectEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(ApplyEffectEvent E)
        {
            var fx = E.Effect;
            if (Duration > 0 && fx != null && fx != this)
            {
                int t = QebMx.Bits(fx);   // the lists name control effects; the game calls three of them (Beguiled, Dominated, Proselytized) not negative
                if ((Mode != "bits" || (t & TYPE_NEGATIVE) != 0) && Blocked(fx, t, E.Actor))
                {
                    if (Object.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage("Your " + DisplayName + " turns aside " + fx.DisplayNameStripped + ".");
                    return false;
                }
            }
            return base.HandleEvent(E);
        }
        bool Blocked(Effect fx, int t, GameObject actor)
        {
            switch (Mode)
            {
                case "bits": return (t & Bits & TYPES_MECHANISM) != 0 && (t & TYPE_DISEASE) == 0;      // an illness of the game is a task of its own
                case "charges":
                    if (Charges <= 0 || !QebMx.ListHas(Allow, fx.ClassName)) return false;
                    if (--Charges <= 0) Duration = 0;
                    return true;
                default:
                    if (!QebMx.ListHas(Allow.Length > 0 ? Allow : "Confused|Terrified|Paralyzed|Beguiled|Dominated|Proselytized|Stun", fx.ClassName) || QebMechanics.Locked(Object, "veto")) return false;
                    if (!LawCombat.Save(actor, Object, "Willpower", Dc, "control")) return false;
                    QebMechanics.Lock(Object, "veto", Once); return true;
            }
        }
    }

    // C-EFFECT on the CASTER (4.3 beguile): owns the single charm. Adds 1 to the caster's "Beguiling" companion limit
    // (Beguiling.cs:32 pattern) so native Beguiled.Apply -> SyncTarget is well defined for a caster without the native
    // mutation, counts the charm down, and on removal (expiry, zone change, death, evolution) removes the target's
    // Beguiled, whose own Remove ends the allegiance.
    [Serializable]
    public class QebBeguiler : QebMechFx
    {
        public string TargetID = "";
        [NonSerialized] GameObject target;
        public QebBeguiler() { DisplayName = "{{m|beguiling}}"; Duration = 1; }
        public override int GetEffectType() { return TYPE_GENERAL | TYPE_VOLUNTARY; }
        public override string GetDetails() { return "Holds one creature charmed."; }
        public static bool Charm(GameObject caster, GameObject h, string source, int turns)
        {
            var old = Find<QebBeguiler>(caster, null); if (old != null) caster.RemoveEffect(old);   // the older charm is released
            var link = new QebBeguiler { TargetID = h.ID, target = h }; link.Bind(caster, source, false); link.Duration = Math.Max(1, turns);
            if (!caster.ApplyEffect(link, caster)) return false;
            bool ok;
            try { ok = h.ApplyEffect(new Beguiled(caster, 0, true), caster); }
            catch (Exception x) { MetricsManager.LogWarning("QEB beguile failed natively: " + x.Message); ok = false; }
            if (!ok) { link.TargetID = ""; link.target = null; caster.RemoveEffect(link); }
            return ok;
        }
        public override bool WantEvent(int ID, int cascade) { return ID == GetCompanionLimitEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(GetCompanionLimitEvent E)
        {
            if (Duration > 0 && E.Means == "Beguiling" && E.Actor == Object) E.Limit++;
            return base.HandleEvent(E);
        }
        public override void Remove(GameObject obj)
        {
            try
            {
                var t = target != null && QebWorld.Valid(target) ? target : QebMx.Find(obj, TargetID);
                if (t != null)
                {
                    var fx = t.Effects;
                    for (int i = fx.Count - 1; i >= 0; i--) { if (i >= fx.Count) continue; var b = fx[i] as Beguiled; if (b != null && b.Beguiler == obj) t.RemoveEffect(b); }
                }
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB beguile release failed: " + x.Message); }
            target = null; TargetID = "";
            base.Remove(obj);
        }
    }

    // C-EFFECT pacify (4.3): the bearer stops fighting the caster (native Brain.StopFighting(caster)) and is re-pacified
    // on each of its turns while the caster is its target; the caster damaging it ends the effect.
    [Serializable]
    public class QebPacified : QebMechFx
    {
        public QebPacified() { DisplayName = "{{G|pacified}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, int turns)
        {
            var old = Find<QebPacified>(h, null); if (old != null) { old.Renew(caster, source); old.Duration = Math.Max(old.Duration, turns); old.Calm(); return true; }
            var e = new QebPacified(); e.Bind(caster, source, false); e.Duration = Math.Max(1, turns);
            if (!h.ApplyEffect(e, caster)) return false;
            e.Calm(); return true;
        }
        public override int GetEffectType() { return TYPE_MENTAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Has forgotten its quarrel."; }
        void Calm()
        {
            var c = LiveCaster; var b = Object == null ? null : Object.Brain;
            if (c != null && b != null) { try { b.StopFighting(c, true); } catch (Exception x) { MetricsManager.LogWarning("QEB pacify failed natively: " + x.Message); } }
        }
        public override bool WantEvent(int ID, int cascade) { return ID == BeforeBeginTakeActionEvent.ID || ID == TookDamageEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            var b = Object == null ? null : Object.Brain;
            if (Duration > 0 && b != null && b.Target != null && b.Target.ID == CasterID) Calm();
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(TookDamageEvent E)
        {
            if (Duration > 0 && E.Actor != null && E.Actor.ID == CasterID) Duration = 0;
            return base.HandleEvent(E);
        }
    }

    // C-EFFECT proscription (4.3): the bearer is punished (one deferred family-2 packet, max once per bearer turn) when it
    // breaks the edict: attack (BeginAttack), move (voluntary LeaveCell), or mutation (fallback detection: at the start of
    // its turn its total ability cooldown rose, i.e. it used an activated ability; HYPOTHESIS: no native ability-use
    // event visible to an effect on the user was confirmed).
    [Serializable]
    public class QebProscribed : QebMechFx
    {
        public string Forbidden = "mutation", Type = "Disintegration"; public int Low, High, Stage, Rank = 1, Violations;
        [NonSerialized] long punished = long.MinValue; [NonSerialized] int lastSum = -1;
        public QebProscribed() { DisplayName = "{{r|proscribed}}"; Duration = 1; }
        public static bool Grant(GameObject h, GameObject caster, string source, string forbidden, int turns, int lo, int hi, string type, int stage, int rank)
        {
            var old = Find<QebProscribed>(h, null); if (old != null) { old.Renew(caster, source); old.Duration = Math.Max(old.Duration, turns); return true; }
            var e = new QebProscribed { Forbidden = forbidden ?? "mutation", Low = Math.Max(1, lo), High = Math.Max(Math.Max(1, lo), hi), Type = type ?? "Disintegration", Stage = stage, Rank = rank };
            e.Bind(caster, source, false); e.Duration = Math.Max(1, turns);
            return h.ApplyEffect(e, caster);
        }
        public override int GetEffectType() { return TYPE_MENTAL | TYPE_NEGATIVE | TYPE_REMOVABLE; }
        public override string GetDetails() { return "Forbidden to " + (Forbidden == "attack" ? "attack" : Forbidden == "move" ? "move" : "use its abilities") + ": " + Low + "-" + High + " " + Type + " per violation."; }
        public override void Applied(GameObject obj) { lastSum = CooldownSum(obj); base.Applied(obj); }
        public override void Register(GameObject Object, IEventRegistrar Registrar)
        {
            if (Forbidden == "attack") Registrar.Register("BeginAttack");
            if (Forbidden == "move") Registrar.Register("LeaveCell");
            base.Register(Object, Registrar);
        }
        public override bool FireEvent(Event E)
        {
            if (Duration > 0 && ((E.ID == "BeginAttack" && Forbidden == "attack") || (E.ID == "LeaveCell" && Forbidden == "move" && !E.HasFlag("Forced") && E.GetStringParameter("Type") != "Teleporting"))) Punish();
            return base.FireEvent(E);
        }
        public override bool WantEvent(int ID, int cascade) { return (Forbidden == "mutation" && ID == BeforeBeginTakeActionEvent.ID) || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(BeforeBeginTakeActionEvent E)
        {
            if (Forbidden == "mutation" && Duration > 0)
            {
                int sum = CooldownSum(Object);
                if (lastSum >= 0 && sum > lastSum + 10) Punish();   // an ability went on cooldown since the last turn
                lastSum = sum;
            }
            return base.HandleEvent(E);
        }
        static int CooldownSum(GameObject o)
        {
            var aa = o == null ? null : o.ActivatedAbilities; if (aa == null || aa.AbilityByGuid == null) return 0;
            int s = 0; foreach (var kv in aa.AbilityByGuid) { var e = kv.Value; if (e != null) { try { s += Math.Max(0, e.Cooldown); } catch { } } }
            return s;
        }
        void Punish()
        {
            long now = XRLCore.CurrentTurn; if (punished == now) return;   // max one punishment per bearer turn
            punished = now; Violations++;
            var scope = QebScale.Enter(Stage, Rank);
            try { QebMx.React(LiveCaster, Object, Type, ApexCombat.Roll(Low, High), 0, "the proscription", QebPolicy.Discriminating, QebWorld.FamRetaliate); }
            finally { QebScale.Exit(scope); }
        }
    }
}
