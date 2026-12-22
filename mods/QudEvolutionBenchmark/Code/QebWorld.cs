using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Parts;

// v0.5.0 Objective D (ARCHITECTURE 2.3, DL-05, R3 4-5). World policy, collateral and the bounded
// environmental-reaction kernel. Owns no saved state: every field below is static and transient.
//
// ---------------- public API summary (for the Domain / law integrator) ----------------
//  enum QebPolicy { Indiscriminate, Discriminating, Precise, Protective }   ParsePolicy("Discriminating", fallback)
//  QebBudget b = QebBudget.Beat();              per-beat budget (temps 48, ignitions/freezes 12, damage 96,
//                                               structural 12, spawns 4, pushes 6, explosions 1); pass by ref.
//  Affects(actor, obj, policy)                  THE targeting predicate (caster never, except Protective).
//  Protected(obj, destructive)                  DL-05 hard exclusions (X1-X4, X6 always; X2 important, X9 heritage
//                                               only when destructive). Terrain border/tier rules live in Terrain().
//  Ally(actor, obj)                             party test used by Discriminating / Protective.
//  TerrainTier(obj)                             -1 not terrain (creature/item/liquid), 0 never, 1 vegetation/furniture/
//                                               doors, 2 ordinary or owned walls, 3 natural rock (exact allowlist).
//  Strike(actor, target, type, amount, pen, label, policy[, ref b])   native TakeDamage, Accidental when the
//                                               victim is not hostile to the actor. "Physical" rolls native AV
//                                               penetration; "Mental" uses QebMental.Penetrates; elements land and
//                                               native resistance applies. Important targets only under Precise.
//  Heat(actor, obj, nativeDelta, min, max, policy, ref b[, vaporize])  one clamped native temperature write
//                                               (long math, +-20000), never vaporizes VaporTemperature>=1500 objects.
//                                               Protective writes are benign: toward ambient only, never past it.
//  Heat(actor, cell, nativeDelta, policy, ref b[, min, max, vaporize]) the same over a cell snapshot; returns writes.
//  Ignite / Freeze / Extinguish / Thaw(actor, obj, policy, ref b)       native threshold crossings.
//  Terrain(actor, cell, tier, type, amount, policy, ref b)              native TakeDamage on terrain of tier 1..tier.
//                                               Skips zone-edge walls (X7) and owned objects unless Indiscriminate (X10).
//  Budgets: the per-turn ceiling (ZoneTemps...) is keyed on XRLCore.CurrentTurn and shared by every caller.
//  Explode(actor, cell, force, policy, ref b[, terrainTier, seedRadius, bonusDamage])  Physics.ApplyExplosion,
//                                               Local, with a pre-seeded Hit skip list (owner, protected, allies...).
//  Push(actor, target, direction, force, maxDistance, policy, ref b)    native Physics.Push.
//  Snapshot(cell) / Release(list)               pooled deterministic cell snapshot (always Release in finally).
//  Busy / Depth                                 re-entrancy guard: helpers called from inside a native dispatch of
//                                               another helper are deferred (object packets) or refused (cell/area).
//  Drain()                                      run deferred packets now (also runs at end of every player turn).
//  Reset()                                      drop transient queue/counters (call on load).
//  Diagnostics: Skipped, Refused, Deferred, Dropped, Writes, Packets, Crossings.
// v0.5.0 M4b kernel extensions (MECHANICS_LIBRARY section 3):
//  K-1 KnownType(type) / CheckType(type, where): the damage type table (Physical, Mental, Heat, Cold, Electric, Acid,
//      Poison, Soul, Disintegration, Radiant, Void, Shear). Loaders call CheckType so an unknown string throws at
//      catalog load; Strike itself still passes any other string verbatim (historical behaviour). Soul = QebMental
//      contest (Toughness save fallback for a Brain without MA, U-14; no Brain = inanimate, no Soul damage); Shear =
//      Physical that ignores AV (no penetration roll, never a raw attribute); Disintegration is an attribute only and
//      never routes to native Disintegration.Disintegrate (X-5, X-10).
//  K-2 QebBudget.Relocations 8/beat 32/zone-turn, Effects 64/256, Liquids 16/48. Charge(kind, ref b, zone) / Can(...)
//      give every counter (old and new) one public take/peek entry for library mechanics.
//  K-4 reaction families: Strike(..., ref b, family) with FamRedirect 1, FamRetaliate 2, FamEcho 3, FamDeath 4. The
//      family is stored in the deferral queue entry; while a family-F packet resolves, InFamily(F) is true and any new
//      family-F packet is refused, so a reaction never triggers a reaction of its own family in the same packet.
// Rules: never call a helper while iterating Cell.Objects directly (use Snapshot); never pass sentinel amounts.
namespace QudEvolutionBenchmark
{
    public enum QebPolicy { Indiscriminate, Discriminating, Precise, Protective }
    // K-2: one name per budget counter for QebWorld.Charge / Can.
    public enum QebCharge : byte { Temps, Ignites, Damage, Structural, Spawns, Pushes, Explosions, Relocations, Effects, Liquids }

    // Value type: copy-free when passed by ref, no allocation. Each beat starts from Beat().
    public struct QebBudget
    {
        public int Temps, Ignites, Damage, Structural, Spawns, Pushes, Explosions, Skipped;
        // K-2 (MECHANICS_LIBRARY section 3): library counters. Never serialized (only transient fields hold budgets).
        public int Relocations, Effects, Liquids;
        public static QebBudget Beat()
        {
            QebBudget b; b.Temps = 48; b.Ignites = 12; b.Damage = 96; b.Structural = 12; b.Spawns = 4; b.Pushes = 6; b.Explosions = 1; b.Skipped = 0;
            b.Relocations = 8; b.Effects = 64; b.Liquids = 16; return b;
        }
        // Percent scaling for lighter/heavier pulses (aura uses a fraction of a beat). Never below 1 of each.
        public static QebBudget Scaled(int pct)
        {
            var b = Beat(); pct = Math.Max(1, Math.Min(400, pct));
            b.Temps = Math.Max(1, b.Temps * pct / 100); b.Ignites = Math.Max(1, b.Ignites * pct / 100); b.Damage = Math.Max(1, b.Damage * pct / 100);
            b.Structural = Math.Max(1, b.Structural * pct / 100); b.Spawns = Math.Max(1, b.Spawns * pct / 100); b.Pushes = Math.Max(1, b.Pushes * pct / 100);
            b.Relocations = Math.Max(1, b.Relocations * pct / 100); b.Effects = Math.Max(1, b.Effects * pct / 100); b.Liquids = Math.Max(1, b.Liquids * pct / 100);
            return b;
        }
    }

    public static class QebWorld
    {
        public const int MaxAmount = 20000;
        // Zone ceiling per game turn (HYP defaults, R3 4.2; shared by every caster in the zone).
        public const int ZoneTemps = 192, ZoneIgnites = 32, ZoneDamage = 256, ZoneStructural = 24, ZoneSpawns = 12, ZonePushes = 24, ZoneExplosions = 2;
        public const int ZoneRelocations = 32, ZoneEffects = 256, ZoneLiquids = 48;   // K-2
        public static int Skipped, Refused, Deferred, Dropped, Writes, Packets, Crossings;
        public static int Depth;
        public static bool Busy { get { return Depth > 0; } }

        // ---------------- policy ----------------
        public static QebPolicy ParsePolicy(string s, QebPolicy fallback)
        {
            switch (s)
            {
                case "Indiscriminate": return QebPolicy.Indiscriminate;
                case "Discriminating": return QebPolicy.Discriminating;
                case "Precise": return QebPolicy.Precise;
                case "Protective": return QebPolicy.Protective;
                default: return fallback;
            }
        }
        public static bool Valid(GameObject o) { return o != null && GameObject.Validate(o) && !o.IsInGraveyard(); }
        public static bool Hostile(GameObject actor, GameObject o)
        {
            return actor != null && o != null && o != actor && (o.IsHostileTowards(actor) || actor.IsHostileTowards(o));
        }
        // Party: the caster, creatures it leads, its leader/party, and player-led creatures for the player.
        public static bool Ally(GameObject actor, GameObject o)
        {
            if (o == null || actor == null) return false;
            if (o == actor) return true;
            if (o.Brain == null || Hostile(actor, o)) return false;
            return o.IsLedBy(actor) || actor.IsLedBy(o) || o.InSamePartyAs(actor) || (actor.IsPlayer() && o.IsPlayerLed());
        }
        public static bool Affects(GameObject actor, GameObject obj, QebPolicy p)
        {
            if (!Valid(obj) || Protected(obj, false)) return false;
            if (obj == actor) return p == QebPolicy.Protective;
            // v0.6.3: a wild NPC caster harms only creatures that are hostile to it and never its party, whatever the technique's own policy
            // (140 catalogue techniques are Indiscriminate for the player). Launch v063-v1: an Indiscriminate Domain hurt the player and neutral villagers.
            if (p != QebPolicy.Protective && actor != null && !actor.IsPlayer() && QebNpcCombat.IsCombatant(actor)) return Hostile(actor, obj) && !Ally(actor, obj);
            switch (p)
            {
                case QebPolicy.Indiscriminate: return true;
                case QebPolicy.Precise: return true; // the caller passes only its chosen target(s)
                // v0.6.3: a wild NPC caster never harms neutral or allied creatures (native hostility decides); the player keeps v0.6.2 rules.
                case QebPolicy.Discriminating: return actor == null || (!Ally(actor, obj) && (actor.IsPlayer() || !QebNpcCombat.IsCombatant(actor) || Hostile(actor, obj)));
                case QebPolicy.Protective: return actor != null && Ally(actor, obj);
            }
            return false;
        }
        // Precise is valid only for an explicit single target the caller chose. Every area/beat path (Gather,
        // Targets, Near, cell passes) reads it as Discriminating (review-kernel-fix F3, DL-05).
        // v0.6.3: Indiscriminate (140 catalogue techniques) is a player-side choice; an AI caster is always bounded to hostile targets and unowned property.
        public static QebPolicy NpcPolicy(GameObject actor, QebPolicy p) { return p == QebPolicy.Indiscriminate && actor != null && !actor.IsPlayer() && QebNpcCombat.IsCombatant(actor) ? QebPolicy.Discriminating : p; }
        // v0.6.3: true when a wild NPC caster must spare this creature (not hostile to it, or in its party). Always false for the player and non-wild actors.
        public static bool NpcSpares(GameObject actor, GameObject o) { return actor != null && o != null && o != actor && !actor.IsPlayer() && QebNpcCombat.IsCombatant(actor) && (!Hostile(actor, o) || Ally(actor, o)); }
        public static QebPolicy AreaPolicy(QebPolicy p) { return p == QebPolicy.Precise ? QebPolicy.Discriminating : p; }
        // Area helpers spread to bystanders only for these two policies.
        public static bool Collateral(QebPolicy p) { return p == QebPolicy.Indiscriminate || p == QebPolicy.Discriminating; }

        // DL-05 hard exclusions. destructive=false: engine abstractions, native indestructible, excavatory
        // transitions, world map (X1, X3, X4, X6). destructive=true adds important (X2) and heritage (X9).
        public static bool Protected(GameObject obj, bool destructive)
        {
            if (obj == null || !obj.IsReal || obj.IsScenery) return true;
            if (obj.HasPart<NoDamage>() || obj.HasTag("ExcavatoryTerrainFeature")) return true;
            var c = obj.CurrentCell;
            if (c != null && c.OnWorldMap()) return true;
            if (!destructive) return false;
            return obj.IsImportant() || (Class(obj) & KHeritage) != 0;
        }

        // ---------------- blueprint classification (cached per blueprint name; allocation once) ----------------
        const int KWall = 1, KNatural = 2, KPlant = 4, KFurniture = 8, KHeritage = 16, KKnown = 64;
        static readonly Dictionary<string, int> classes = new Dictionary<string, int>(256, StringComparer.Ordinal);
        // Exact installed natural blueprints (Earth Burrow allowlist, QebEarthBurrow v0.4). Constructed/quest
        // variants, animated walls and arbitrary modded descendants do not inherit access.
        static readonly HashSet<string> natural = new HashSet<string>(StringComparer.Ordinal)
        { "Shale", "Sandstone", "Limestone", "Marl", "Halite", "Gypsum", "Black Shale", "Coral Rag", "Basalt", "Granite" };
        // R3 5.2 X9: heritage walls (VERIFIED_LOCAL names in Base/ObjectBlueprints/Walls.xml).
        static readonly string[] heritageWalls = { "SixDayStiltWall1", "SixDayStiltWall2", "SixDayStiltPillarWall1", "SixDayStiltPillarWall2",
            "CryptWall", "ColumbariumWall", "BaseSultanWall", "BaseMuralWall", "GolemInteriorWall", "Marble" };
        public static bool IsNaturalRock(GameObject o) { return o != null && natural.Contains(o.Blueprint); }
        static int Class(GameObject o)
        {
            int k; string name = o.Blueprint ?? "";
            if (classes.TryGetValue(name, out k)) return k;
            k = KKnown;
            var bp = o.GetBlueprint();
            if (bp != null)
            {
                bool wall = bp.IsWall();
                if (wall) k |= KWall;
                if (wall && natural.Contains(name)) k |= KNatural;
                if (bp.HasTag("Plant")) k |= KPlant;
                bool furniture = bp.DescendsFrom("Furniture");
                if (furniture) k |= KFurniture;
                for (int i = 0; i < heritageWalls.Length; i++) if (name == heritageWalls[i] || bp.DescendsFrom(heritageWalls[i])) { k |= KHeritage; break; }
                // Shrines, monuments, terminals, teleporters, wells, dais, tombstones: furniture at Vapor <= 1500.
                if (!wall && furniture && o.Physics != null && o.Physics.VaporTemperature <= 1500) k |= KHeritage;
            }
            classes[name] = k;
            return k;
        }
        public static int TerrainTier(GameObject o)
        {
            if (o == null || o.Brain != null || o.IsCombatObject()) return -1;
            int k = Class(o);
            bool wall = (k & KWall) != 0;
            if (!wall && (k & (KPlant | KFurniture)) == 0 && !o.IsDoor()) return -1;
            if (Protected(o, true) || (k & KHeritage) != 0) return 0;
            if (wall)
            {
                if (!o.IsDiggable()) return 0; // constructed/quest walls drop Diggable (R3 1.8)
                if (o.IsOwned()) return 2;     // owned structures only through structural tier, never excavated
                return (k & KNatural) != 0 ? 3 : 2;
            }
            return 1;
        }

        // ---------------- budgets: per beat (struct) and per zone-turn (static) ----------------
        // Keyed on the game turn only (XRLCore.CurrentTurn): alternating zones inside one turn shares, never resets,
        // the ceiling. Only the active zone normally runs mod reactions, so sharing is the strict, cheap choice.
        static long ceilTurn = long.MinValue; static XRLGame ceilGame;
        static int zTemps, zIgnites, zDamage, zStructural, zSpawns, zPushes, zExplosions, zRelocations, zEffects, zLiquids;
        static void Roll(Zone z)
        {
            long t = XRLCore.CurrentTurn;
            if (t == ceilTurn && ceilGame == The.Game) return;
            ceilTurn = t; ceilGame = The.Game;
            zTemps = ZoneTemps; zIgnites = ZoneIgnites; zDamage = ZoneDamage; zStructural = ZoneStructural; zSpawns = ZoneSpawns; zPushes = ZonePushes; zExplosions = ZoneExplosions;
            zRelocations = ZoneRelocations; zEffects = ZoneEffects; zLiquids = ZoneLiquids;
        }
        static Zone ZoneOf(GameObject a, GameObject b) { var c = a?.CurrentCell ?? b?.CurrentCell; return c?.ParentZone; }
        static bool Take(ref int beat, ref int zone, ref QebBudget b)
        {
            if (beat <= 0 || zone <= 0) { b.Skipped++; Skipped++; return false; }
            QebCast.Effect(); beat--; zone--; return true;   // every direct write comes through here
        }
        static bool Has(int beat, int zone) { return beat > 0 && zone > 0; }
        // K-2: public take/peek for library mechanics (one unit of the per-beat budget AND the zone-turn ceiling).
        // Charge spends and counts a skip when either is exhausted; Can only peeks. zone is informational (the ceiling
        // is keyed on the game turn, see Roll).
        public static bool Charge(QebCharge kind, ref QebBudget b, Zone zone)
        {
            Roll(zone);
            switch (kind)
            {
                case QebCharge.Temps: return Take(ref b.Temps, ref zTemps, ref b);
                case QebCharge.Ignites: return Take(ref b.Ignites, ref zIgnites, ref b);
                case QebCharge.Damage: return Take(ref b.Damage, ref zDamage, ref b);
                case QebCharge.Structural: return Take(ref b.Structural, ref zStructural, ref b);
                case QebCharge.Spawns: return Take(ref b.Spawns, ref zSpawns, ref b);
                case QebCharge.Pushes: return Take(ref b.Pushes, ref zPushes, ref b);
                case QebCharge.Explosions: return Take(ref b.Explosions, ref zExplosions, ref b);
                case QebCharge.Relocations: return Take(ref b.Relocations, ref zRelocations, ref b);
                case QebCharge.Effects: return Take(ref b.Effects, ref zEffects, ref b);
                case QebCharge.Liquids: return Take(ref b.Liquids, ref zLiquids, ref b);
            }
            return false;
        }
        public static bool Can(QebCharge kind, QebBudget b, Zone zone)
        {
            Roll(zone);
            switch (kind)
            {
                case QebCharge.Temps: return Has(b.Temps, zTemps);
                case QebCharge.Ignites: return Has(b.Ignites, zIgnites);
                case QebCharge.Damage: return Has(b.Damage, zDamage);
                case QebCharge.Structural: return Has(b.Structural, zStructural);
                case QebCharge.Spawns: return Has(b.Spawns, zSpawns);
                case QebCharge.Pushes: return Has(b.Pushes, zPushes);
                case QebCharge.Explosions: return Has(b.Explosions, zExplosions);
                case QebCharge.Relocations: return Has(b.Relocations, zRelocations);
                case QebCharge.Effects: return Has(b.Effects, zEffects);
                case QebCharge.Liquids: return Has(b.Liquids, zLiquids);
            }
            return false;
        }

        // ---------------- K-1 damage type table ----------------
        static readonly HashSet<string> types = new HashSet<string>(StringComparer.Ordinal)
        { "Physical", "Mental", "Heat", "Cold", "Electric", "Acid", "Poison", "Soul", "Disintegration", "Radiant", "Void", "Shear" };
        // A type string is one table entry, or several space-separated entries (an attribute list such as
        // "Disintegration Void"; the first entry routes the packet).
        public static bool KnownType(string type)
        {
            if (string.IsNullOrEmpty(type)) return false;
            if (type.IndexOf(' ') < 0) return types.Contains(type);
            var parts = type.Split(' ');
            for (int i = 0; i < parts.Length; i++) if (parts[i].Length > 0 && !types.Contains(parts[i])) return false;
            return true;
        }
        // Load-time validation (K-1): an unknown string is a catalog error, never a run-time surprise.
        public static void CheckType(string type, string where)
        {
            if (!KnownType(type)) throw new InvalidOperationException("Unknown QEB damage type '" + type + "' in " + where + ".");
        }
        static string Route(string type) { if (type == null) return null; int sp = type.IndexOf(' '); return sp < 0 ? type : type.Substring(0, sp); }

        // ---------------- K-4 reaction families ----------------
        public const byte FamNone = 0, FamRedirect = 1, FamRetaliate = 2, FamEcho = 3, FamDeath = 4;
        static byte family;
        // The family of the packet whose native damage is resolving right now (0 outside any family packet).
        public static byte Family { get { return family; } }
        public static bool InFamily(byte f) { return f != FamNone && family == f; }

        // ---------------- pooled snapshots ----------------
        static readonly List<GameObject>[] pool = { new List<GameObject>(16), new List<GameObject>(16), new List<GameObject>(16), new List<GameObject>(16) };
        static int poolTop;
        public static List<GameObject> Snapshot(Cell c)
        {
            var l = poolTop < pool.Length ? pool[poolTop] : new List<GameObject>(16);
            poolTop++; l.Clear();
            if (c != null) { var objs = c.Objects; for (int i = 0, n = objs.Count; i < n; i++) l.Add(objs[i]); }
            return l;
        }
        // LIFO-checked (review-kernel-fix F7): only the most recent live snapshot is released; a double release,
        // an out-of-order release or a foreign list leaves the pool alone (counted and logged once), so a live
        // snapshot is never handed to a second user. Overflow lists (beyond the pool) are never reused.
        public static int ReleaseMismatches;
        public static void Release(List<GameObject> l)
        {
            if (l == null) return;
            bool top = poolTop > pool.Length ? Array.IndexOf(pool, l) < 0 : poolTop > 0 && ReferenceEquals(pool[poolTop - 1], l);
            if (top) { l.Clear(); poolTop--; return; }
            if (ReleaseMismatches++ == 0) MetricsManager.LogWarning("QEB QebWorld.Release: snapshot released out of order (pool left unchanged).");
        }

        // ---------------- messages (one allocation per distinct label) ----------------
        static readonly Dictionary<string, string> messages = new Dictionary<string, string>(StringComparer.Ordinal);
        static string Message(string label)
        {
            if (string.IsNullOrEmpty(label)) return "from the blast!";
            string m; if (!messages.TryGetValue(label, out m)) messages[label] = m = "from " + label + "!";
            return m;
        }
        static void Note(GameObject actor, string text) { if (actor != null && actor.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage(text); }
        static int Clamp(long v) { return (int)Math.Max(-MaxAmount, Math.Min(MaxAmount, v)); }

        // ---------------- damage ----------------
        static QebBudget loose;
        public static int Strike(GameObject actor, GameObject target, string type, int amount, int pen, string label, QebPolicy policy)
        {
            loose = QebBudget.Beat(); return Strike(actor, target, type, amount, pen, label, policy, ref loose);
        }
        public static int Strike(GameObject actor, GameObject target, string type, int amount, int pen, string label, QebPolicy policy, ref QebBudget b)
        {
            return Strike(actor, target, type, amount, pen, label, policy, ref b, FamNone);
        }
        // K-4: fam tags the packet as a reaction of that family (FamRedirect..FamDeath); FamNone is the historical path.
        public static int Strike(GameObject actor, GameObject target, string type, int amount, int pen, string label, QebPolicy policy, ref QebBudget b, byte fam)
        {
            if (amount <= 0 || target == null || policy == QebPolicy.Protective) return 0;
            if (fam != FamNone && family == fam) { Refused++; return 0; }   // K-4: no same-family reaction inside its own packet
            // C-02: a deferred packet keeps the organ scope (stage, E) in the queue entry's unused Min/Max slots.
            if (Depth > 0) { Defer(KStrike, actor, target, type, amount, pen, label, policy, QebScale.RawStage, QebScale.RawRank, fam); return 0; }
            if (!CanStrike(actor, target, policy)) return 0;
            var hp = target.GetStat("Hitpoints");
            Roll(ZoneOf(target, actor));
            // Moved damage was already taken away from its first victim (see Transfer): a spent budget must not make it vanish.
            if (!Take(ref b.Damage, ref zDamage, ref b) && !settling) return 0;
            string route = Route(type);
            if (route == "Physical")
            {
                if (XRL.Rules.Stat.RollDamagePenetrations(XRL.Rules.Stats.GetCombatAV(target), pen, pen) <= 0) { Note(actor, label + " fails to penetrate " + target.t() + "."); return 0; }
            }
            else if (route == "Soul")
            {
                // K-1 / U-14: a mind takes the QebMental contest (Willpower-based MA resists); a Brain without an MA stat
                // (robots, turrets) gets a Toughness save; an object without a Brain is inanimate and takes no Soul damage.
                if (target.Brain == null) return 0;
                bool soul;
                if (target.HasStat("MA")) soul = actor != null && (QebScale.InScope ? QebMental.Penetrates(actor, target, QebScale.ScopeStage, QebScale.ScopeRank) : QebMental.Penetrates(actor, target));
                else soul = actor != null && !LawCombat.Save(actor, target, "Toughness", 12 + 2 * QebScale.ScopeStage + QebScale.DcBonus(QebScale.ScopeRank), label);
                if (!soul) { Note(actor, label + " is resisted by " + target.t() + "."); return 0; }
            }
            else if (route == "Shear") { }   // K-1: ignores AV (no penetration roll)
            else if (type == "Mental")
            {
                // ARCH 2.2 / DL-04: inside an organ's technique scope the contest uses that organ's stage and effective
                // mastery (QebScale scope); outside one, the form rank with E = 1 (Ego still counts).
                bool mind = actor != null && (QebScale.InScope ? QebMental.Penetrates(actor, target, QebScale.ScopeStage, QebScale.ScopeRank) : QebMental.Penetrates(actor, target));
                if (!mind) { Note(actor, label + " is resisted by " + target.t() + "."); return 0; }
            }
            int before = hp.Value;
            bool accidental = actor != null && !target.IsHostileTowards(actor); // Disintegration.cs:187 pattern
            // K-1: Physical and Shear land as Bludgeoning (extra listed attributes kept); everything else passes verbatim.
            string attribute = type == "Physical" ? "Bludgeoning" : route == "Physical" || route == "Shear" ? "Bludgeoning" + type.Substring(route.Length) : type;
            byte prevFamily = family; family = fam;
            Cell fxAt = QebFxBus.Active ? target.CurrentCell : null;   // v0.5.2: where the packet lands, for the effect bus only
            Depth++;
            try { target.TakeDamage(Clamp(amount), Message(label), Attributes: attribute, Owner: actor, Attacker: actor, Source: actor, Accidental: accidental); }
            finally { Depth--; family = prevFamily; }
            Packets++;
            var after = GameObject.Validate(target) ? target.GetStat("Hitpoints") : null;
            if (fxAt != null) QebFxEmit.Strike(actor, target, fxAt, type, Math.Max(0, before - (after != null ? after.Value : 0)), label, fam, policy);   // H14
            return Math.Max(0, before - (after != null ? after.Value : 0));
        }

        static bool CanStrike(GameObject actor, GameObject target, QebPolicy policy)
        {
            if (!Affects(actor, target, policy)) return false;
            // X2: collateral never kills quest/storied objects; an important object without a Brain (quest item,
            // stairs-like feature) is refused under every policy, Precise included (review-kernel-fix F3).
            if (target.IsImportant() && (policy != QebPolicy.Precise || target.Brain == null)) return false;
            var hp = target.GetStat("Hitpoints"); return hp != null && hp.Value > 0 && target.CurrentCell != null;
        }
        // A reaction packet for the end of the player turn. False when it was refused (nothing will happen).
        internal static bool Post(GameObject actor, GameObject target, string type, int amount, int pen, string label, QebPolicy policy, byte fam)
        {
            if (amount <= 0 || target == null || policy == QebPolicy.Protective) return false;
            if (InFamily(fam)) { Refused++; return false; }
            return Defer(KStrike, actor, target, type, Math.Min(MaxAmount, amount), pen, label, policy, QebScale.RawStage, QebScale.RawRank, fam);
        }
        // Damage that moves from one creature to another (shelter, spread, hive share). Returns how much the target will take: at most the hit points
        // it has left beside what is already on its way to it. The caller removes exactly that from the victim. What cannot be delivered in the end
        // (the target died, left or became a friend) goes back to the victim, so no damage is lost.
        // With an actor (the spread link) the packet is that actor's harm to a foe and the realm rule applies to it as to any other; without one it lands as it is.
        public static int Transfer(GameObject victim, GameObject actor, GameObject target, int amount, string label, QebPolicy policy)
        {
            if (amount <= 0 || victim == null || target == null || !CanStrike(actor, target, policy)) return 0;
            int room = target.GetStat("Hitpoints").Value;
            if (qGame == The.Game) for (int i = 0; i < qCount; i++) { var p = queue[(qHead + i) % queue.Length]; if (p.Victim != null && p.Target == target) room -= p.Amount; }
            amount = Math.Min(MaxAmount, Math.Min(amount, room));
            if (!Post(actor, target, "Shear", amount, 0, label, policy, FamRedirect)) return 0;
            int last = (qHead + qCount - 1) % queue.Length; queue[last].Victim = victim; queue[last].VictimBase = victim.BaseID; queue[last].TargetBase = target.BaseID;
            return amount;
        }
        static bool settling;
        static void Settle(Pending p, ref QebBudget b)
        {
            var actor = p.Actor != null && GameObject.Validate(p.Actor) ? p.Actor : null;
            settling = true;
            try
            {
                int give = Valid(p.Target) && p.Target._BaseID == p.TargetBase && CanStrike(actor, p.Target, p.Policy) ? Math.Min(p.Amount, p.Target.GetStat("Hitpoints").Value) : 0;
                if (give > 0) Strike(actor, p.Target, p.Type, give, p.Pen, p.Label, p.Policy, ref b, p.Family);
                if (give < p.Amount && Valid(p.Victim) && p.Victim._BaseID == p.VictimBase) Strike(null, p.Victim, p.Type, p.Amount - give, p.Pen, p.Label, QebPolicy.Precise, ref b, p.Family);
            }
            finally { settling = false; }
        }

        // Terrain of tier 1..tier in one cell takes native damage (walls die natively; nothing is deleted here).
        public static int Terrain(GameObject actor, Cell cell, int tier, string type, int amount, QebPolicy policy, ref QebBudget b)
        {
            policy = NpcPolicy(actor, policy);   // v0.6.3: wild NPC casters never use the player-only Indiscriminate rule
            if (Depth > 0) { Refused++; return 0; }
            if (cell == null || tier <= 0 || amount <= 0 || policy == QebPolicy.Protective || cell.OnWorldMap() || cell.ParentZone == null) return 0;
            bool edge = cell.IsEdge(); int n = 0;
            Roll(cell.ParentZone);
            var list = Snapshot(cell);
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];
                    if (!Valid(o) || o.CurrentCell != cell) continue;
                    int t = TerrainTier(o);
                    if (t <= 0 || t > Math.Min(3, tier)) continue;
                    if (t >= 2 && edge) continue; // X7 zone-border solidity
                    var hp = o.GetStat("Hitpoints"); if (hp == null || hp.Value <= 0) continue;
                    bool owned = o.IsOwned();
                    if (owned && policy != QebPolicy.Indiscriminate) continue; // X10: only catastrophes touch owned property
                    if (!(t == 2 && owned) && !OkayToDamageEvent.Check(o, actor)) continue; // native ownership/forcefield vetoes
                    if (t >= 2 ? !Take(ref b.Structural, ref zStructural, ref b) : !Take(ref b.Damage, ref zDamage, ref b)) break;
                    int a = Clamp(amount);
                    Depth++;
                    try { o.TakeDamage(ref a, Attributes: type, Owner: actor, Attacker: actor, Source: actor, Message: Message(null), Accidental: true, Indirect: true, SilentIfNoDamage: true); }
                    finally { Depth--; }
                    Packets++; n++;
                }
            }
            finally { Release(list); }
            if (n > 0 && QebFxBus.Active) QebFxEmit.World(actor, cell, QebFxWorldChanged.TerrainDamaged, tier, n, type);   // H18
            return n;
        }

        // ---------------- temperature ----------------
        // One clamped native write. Heat: Max caps (caller max, Vapor-1 unless vaporizing is allowed, Flame-1 when
        // the ignition budget is spent). Cold: Min caps (caller min, Brittle+1 for protected objects or when the
        // freeze budget is spent). A write never moves an object against its own direction.
        public static bool Heat(GameObject actor, GameObject obj, int nativeDelta, int? min, int? max, QebPolicy policy, ref QebBudget b, bool vaporize = false)
        {
            policy = NpcPolicy(actor, policy);   // v0.6.3: wild NPC casters never use the player-only Indiscriminate rule
            if (obj == null || nativeDelta == 0) return false;
            if (Depth > 0) { Defer(KHeat, actor, obj, null, nativeDelta, 0, null, policy, min ?? int.MinValue, max ?? int.MaxValue); return false; }
            if (!Affects(actor, obj, policy)) return false;
            var ph = obj.Physics; if (ph == null || ph.SpecificHeat == 0f) return false; // X11 inert
            Roll(ZoneOf(obj, actor));
            if (!Has(b.Temps, zTemps)) { b.Skipped++; Skipped++; return false; }
            bool destructive = Protected(obj, true);
            int t = ph.Temperature, delta = Clamp(nativeDelta);
            if (policy == QebPolicy.Protective)
            {
                // Benign only (R3 5.1): Protective writes move toward ambient and stop there.
                int amb = ph.AmbientTemperature;
                if (delta > 0 ? t >= amb : t <= amb) return false;
                if (delta > 0) max = Math.Min(max ?? amb, amb); else min = Math.Max(min ?? amb, amb);
                vaporize = false;
            }
            int? lo = null, hi = null;
            if (delta > 0)
            {
                long cap = max ?? 10000;
                bool vapor = vaporize && !destructive && ph.VaporTemperature < 1500 && Has(b.Spawns, zSpawns);
                if (!vapor) cap = Math.Min(cap, (long)ph.VaporTemperature - 1);
                if (!ph.IsAflame() && (destructive || !Has(b.Ignites, zIgnites))) cap = Math.Min(cap, (long)ph.FlameTemperature - 1);
                if (t >= cap) return false;
                hi = (int)Math.Max(-10000, Math.Min(10000, cap));
                if (min.HasValue) lo = min;
                if (vapor && (long)t + delta >= ph.VaporTemperature && hi.Value >= ph.VaporTemperature) Take(ref b.Spawns, ref zSpawns, ref b);
            }
            else
            {
                long floor = min ?? -10000;
                if (destructive) floor = Math.Max(floor, (long)ph.BrittleTemperature + 1);
                if (!ph.IsFrozen() && !Has(b.Ignites, zIgnites)) floor = Math.Max(floor, (long)ph.BrittleTemperature + 1);
                if (t <= floor) return false;
                lo = (int)Math.Max(-10000, Math.Min(10000, floor));
                if (max.HasValue) hi = max;
            }
            Take(ref b.Temps, ref zTemps, ref b);
            bool wasAflame = ph.IsAflame(), wasFrozen = ph.IsFrozen(), wasFreezing = ph.IsFreezing();
            bool changed;
            Depth++;
            try { changed = obj.TemperatureChange(delta, actor, Radiant: false, MinAmbient: false, MaxAmbient: false, IgnoreResistance: false, Phase: 0, Min: lo, Max: hi); }
            finally { Depth--; }
            if (!changed) return false;
            Writes++;
            if (GameObject.Validate(obj) && obj.Physics != null)
            {
                var p2 = obj.Physics;
                if ((!wasAflame && p2.IsAflame()) || (!wasFrozen && p2.IsFrozen()) || (!wasFreezing && p2.IsFreezing())) { Crossings++; Take(ref b.Ignites, ref zIgnites, ref b); }
            }
            return true;
        }
        // Cell form (review-kernel-fix F2): the same object gates as Terrain() — owned objects only under
        // Indiscriminate (X10), no tier>=2 terrain on a zone edge (X7), terrain only of tier 1..terrainTier (tier 0
        // "never" terrain is skipped). Non-terrain objects (creatures, items, liquids) keep the policy test only.
        public static int Heat(GameObject actor, Cell cell, int nativeDelta, QebPolicy policy, ref QebBudget b, int? min = null, int? max = null, bool vaporize = false, int terrainTier = 3)
        {
            policy = NpcPolicy(actor, policy);   // v0.6.3: wild NPC casters never use the player-only Indiscriminate rule
            if (Depth > 0) { Refused++; return 0; }
            if (cell == null || nativeDelta == 0 || cell.OnWorldMap()) return 0;
            policy = AreaPolicy(policy);
            bool edge = cell.IsEdge(); int cap = Math.Min(3, terrainTier);
            int n = 0; var list = Snapshot(cell);
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];
                    if (!Valid(o) || o.CurrentCell != cell) continue;
                    if (policy != QebPolicy.Indiscriminate && policy != QebPolicy.Protective && o.IsOwned()) continue; // X10
                    int t = TerrainTier(o);
                    if (t == 0 || t > cap || (t >= 2 && edge)) continue; // tier gate, X7
                    if (Heat(actor, o, nativeDelta, min, max, policy, ref b, vaporize)) n++;
                    if (b.Temps <= 0) break;
                }
            }
            finally { Release(list); }
            return n;
        }
        public static bool Ignite(GameObject actor, GameObject obj, QebPolicy policy, ref QebBudget b)
        {
            policy = NpcPolicy(actor, policy);   // v0.6.3: wild NPC casters never use the player-only Indiscriminate rule
            var ph = obj?.Physics; if (ph == null || ph.IsAflame() || ph.FlameTemperature > 9000 || Protected(obj, true)) return false;
            int target = ph.FlameTemperature + 50;
            return Heat(actor, obj, Clamp((long)target - ph.Temperature), null, target, policy, ref b);
        }
        public static bool Freeze(GameObject actor, GameObject obj, QebPolicy policy, ref QebBudget b)
        {
            policy = NpcPolicy(actor, policy);   // v0.6.3: wild NPC casters never use the player-only Indiscriminate rule
            var ph = obj?.Physics; if (ph == null || ph.IsFrozen() || ph.BrittleTemperature < -9000 || Protected(obj, true)) return false;
            int target = ph.BrittleTemperature - 25;
            return Heat(actor, obj, Clamp((long)target - ph.Temperature), target, null, policy, ref b);
        }
        // Firefighting convention (Firefighting.cs:176): toward ambient, never below it; benign, so protected
        // objects are allowed (only X1/X3/X4/X6 apply through Affects).
        public static bool Extinguish(GameObject actor, GameObject obj, QebPolicy policy, ref QebBudget b)
        {
            policy = NpcPolicy(actor, policy);   // v0.6.3: wild NPC casters never use the player-only Indiscriminate rule
            var ph = obj?.Physics; if (ph == null || !ph.IsAflame()) return false;
            if (Depth > 0) { Defer(KExtinguish, actor, obj, null, 0, 0, null, policy, 0, 0); return false; }
            if (!Affects(actor, obj, policy)) return false;
            Roll(ZoneOf(obj, actor));
            if (!Take(ref b.Temps, ref zTemps, ref b)) return false;
            int target = ph.FlameTemperature - 1; bool ok;
            Depth++;
            try { ok = obj.TemperatureChange(Clamp((long)target - ph.Temperature), actor, MinAmbient: true, IgnoreResistance: true, Max: target); }
            finally { Depth--; }
            if (ok) Writes++;
            return ok;
        }
        public static bool Thaw(GameObject actor, GameObject obj, QebPolicy policy, ref QebBudget b)
        {
            policy = NpcPolicy(actor, policy);   // v0.6.3: wild NPC casters never use the player-only Indiscriminate rule
            var ph = obj?.Physics; if (ph == null || !ph.IsFreezing()) return false;
            if (Depth > 0) { Refused++; return false; }
            if (!Affects(actor, obj, policy)) return false;
            Roll(ZoneOf(obj, actor));
            if (!Take(ref b.Temps, ref zTemps, ref b)) return false;
            int target = ph.FreezeTemperature + 1; bool ok;
            Depth++;
            try { ok = obj.TemperatureChange(Clamp((long)target - ph.Temperature), actor, MaxAmbient: true, IgnoreResistance: true, Min: Math.Min(target, ph.AmbientTemperature)); }
            finally { Depth--; }
            if (ok) Writes++;
            return ok;
        }

        // ---------------- explosion and forced movement ----------------
        static readonly List<GameObject> hit = new List<GameObject>(64);
        public static bool Explode(GameObject actor, Cell cell, int force, QebPolicy policy, ref QebBudget b, int terrainTier = 1, int seedRadius = 8, string bonusDamage = null)
        {
            policy = NpcPolicy(actor, policy);   // v0.6.3: wild NPC casters never use the player-only Indiscriminate rule
            if (Depth > 0) { Refused++; return false; }
            if (cell == null || force <= 0 || policy == QebPolicy.Protective || cell.OnWorldMap() || cell.ParentZone == null) return false;
            var z = cell.ParentZone; Roll(z);
            if (!Take(ref b.Explosions, ref zExplosions, ref b)) return false;
            hit.Clear(); if (actor != null) hit.Add(actor);
            int r = Math.Max(1, Math.Min(10, seedRadius));
            for (int y = Math.Max(0, cell.Y - r); y <= Math.Min(z.Height - 1, cell.Y + r); y++)
                for (int x = Math.Max(0, cell.X - r); x <= Math.Min(z.Width - 1, cell.X + r); x++)
                {
                    var c = z.GetCell(x, y); if (c == null) continue;
                    bool edge = c.IsEdge(); var objs = c.Objects;
                    for (int i = 0, n = objs.Count; i < n; i++)
                    {
                        var o = objs[i]; if (o == actor) continue;
                        bool seed;
                        if (Protected(o, true)) seed = true;
                        else
                        {
                            int t = TerrainTier(o);
                            if (t >= 0) seed = t == 0 || t > terrainTier || (t >= 2 && edge) || policy == QebPolicy.Precise;
                            else if (o.Brain != null) seed = policy == QebPolicy.Precise ? !Hostile(actor, o) : policy == QebPolicy.Discriminating && Ally(actor, o);
                            else seed = policy != QebPolicy.Indiscriminate; // loose items and liquids: exposed only to catastrophes
                        }
                        if (seed) hit.Add(o);
                    }
                }
            Depth++;
            try { Physics.ApplyExplosion(cell, Math.Min(force, 12000), null, hit, Local: true, Show: true, Owner: actor, BonusDamage: bonusDamage); }
            finally { Depth--; hit.Clear(); }
            Packets++;
            if (QebFxBus.Active) QebFxEmit.World(actor, cell, QebFxWorldChanged.Explosion, Math.Min(force, 12000), 1, null);   // H18
            return true;
        }
        public static bool Push(GameObject actor, GameObject target, string direction, int force, int maxDistance, QebPolicy policy, ref QebBudget b)
        {
            policy = NpcPolicy(actor, policy);   // v0.6.3: wild NPC casters never use the player-only Indiscriminate rule
            if (direction == null || force <= 0) return false;
            if (Depth > 0) { Refused++; return false; }
            if (!Affects(actor, target, policy) || policy == QebPolicy.Protective) return false;
            if (target.Brain == null && target.IsImportant()) return false; // quest items / stairs-like objects stay put
            var ph = target.Physics; var from = target.CurrentCell;
            if (ph == null || from == null || !Physics.IsMoveable(target)) return false;
            Roll(from.ParentZone);
            if (!Take(ref b.Pushes, ref zPushes, ref b)) return false;
            bool moved;
            Depth++;
            try { moved = ph.Push(direction, force, Math.Max(1, maxDistance), IgnoreGravity: false, Involuntary: true, Actor: actor); }
            finally { Depth--; }
            return moved && target.CurrentCell != from;
        }

        // ---------------- deferred queue (16 slots, drained at end of the player turn) ----------------
        const byte KStrike = 1, KHeat = 2, KExtinguish = 3;
        struct Pending { public byte Kind, Family; public GameObject Actor, Target, Victim; public string Type, Label; public int Amount, Pen, Min, Max, TargetBase, VictimBase; public QebPolicy Policy; public long Turn; }
        static readonly Pending[] queue = new Pending[16];
        static int qHead, qCount; static XRLGame qGame;
        static bool Defer(byte kind, GameObject actor, GameObject target, string type, int amount, int pen, string label, QebPolicy policy, int min, int max, byte fam = FamNone)
        {
            if (qGame != The.Game) { qHead = 0; qCount = 0; qGame = The.Game; }
            if (qCount >= queue.Length) { Dropped++; return false; }
            QebCast.Effect(); int i = (qHead + qCount) % queue.Length; qCount++; Deferred++;
            queue[i].Kind = kind; queue[i].Actor = actor; queue[i].Target = target; queue[i].Type = type; queue[i].Label = label;
            queue[i].Amount = amount; queue[i].Pen = pen; queue[i].Min = min; queue[i].Max = max; queue[i].Policy = policy; queue[i].Turn = XRLCore.CurrentTurn; queue[i].Family = fam; queue[i].Victim = null;
            return true;
        }
        // A blow that throws has left the queue already; the ones behind it still land in this turn.
        internal static void OnEndPlayerTurn(XRLCore core)
        {
            for (int i = 0; i < queue.Length && qCount > 0; i++) { try { Drain(); return; } catch (Exception x) { QebFault.Log("deferred damage", x); } }
        }
        public static int Drain()
        {
            if (Depth > 0 || qCount == 0) return 0;
            if (qGame != The.Game) { Reset(); return 0; }
            var b = QebBudget.Beat(); int n = 0; long now = XRLCore.CurrentTurn;
            while (qCount > 0)
            {
                var p = queue[qHead]; queue[qHead] = default(Pending); qHead = (qHead + 1) % queue.Length; qCount--;
                if (p.Victim != null) { Settle(p, ref b); n++; continue; }   // moved damage: neither its age nor the end of its sender cancels it
                if (now - p.Turn > 2 || !Valid(p.Target) || (p.Actor != null && !GameObject.Validate(p.Actor))) { Dropped++; continue; }
                switch (p.Kind)
                {
                    case KStrike:
                        {
                            var scope = QebScale.Enter(p.Min, p.Max);
                            try { if (Strike(p.Actor, p.Target, p.Type, p.Amount, p.Pen, p.Label, p.Policy, ref b, p.Family) > 0) n++; }
                            finally { QebScale.Exit(scope); }
                        }
                        break;
                    case KHeat:
                        if (Heat(p.Actor, p.Target, p.Amount, p.Min == int.MinValue ? (int?)null : p.Min, p.Max == int.MaxValue ? (int?)null : p.Max, p.Policy, ref b)) n++;
                        break;
                    case KExtinguish: if (Extinguish(p.Actor, p.Target, p.Policy, ref b)) n++; break;
                }
            }
            return n;
        }
        public static void Reset()
        {
            for (int i = 0; i < queue.Length; i++) queue[i] = default(Pending);
            qHead = 0; qCount = 0; qGame = The.Game; Depth = 0; poolTop = 0; hit.Clear(); family = FamNone;
            ceilTurn = long.MinValue; ceilGame = null;
        }
        public static string Diagnostics()
        {
            return "QebWorld writes=" + Writes + " packets=" + Packets + " crossings=" + Crossings + " skipped=" + Skipped + " refused=" + Refused + " deferred=" + Deferred + " dropped=" + Dropped + " queued=" + qCount;
        }
    }
}
