using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;

// v0.5.2 rendering-agnostic effect bus. Contract: docs/post_v051_training_and_shader/FX_BUS.md.
// The gameplay mod raises plain-data events; an optional renderer mod installs one handler and answers with the
// legacy visual categories it took over. With no handler installed every call site runs the v0.5.1 pixel effect
// exactly as before. Nothing here is serialized, draws game RNG, or changes a game object.
namespace QudEvolutionBenchmark
{
    // Legacy visual categories a handler can take over, per event.
    [Flags]
    public enum QebFxTake
    {
        None = 0, TechniqueParticles = 1, DomainBeatParticles = 2, UltimateParticles = 4, PassiveParticles = 8,
        DomainOverlay = 16, EvolutionAnimation = 32, PickerCells = 64
    }
    // Values 1-12 are H01-H12 of MOD_VISUAL_INVENTORY section D; 13 (OverlayFrame) is not implemented.
    public enum QebFxKind : byte
    {
        TechniqueResolved = 1, DomainOpened = 2, DomainBeat = 3, DomainClosed = 4, UltimateGathered = 5, UltimateFront = 6,
        UltimateEnded = 7, PassiveChanged = 8, PassivePulse = 9, EvolutionCommitted = 10, AreaPreviewFrame = 11,
        AreaPreviewClosed = 12, StrikeLanded = 14, SpawnCreated = 15, InnateWeaponHit = 16, Relocated = 17, WorldChanged = 18,
        SpawnExpired = 19, InnateWeaponTempered = 20
    }
    // Which resolver produced the event: legacy starter mutation, Apex organ, law kernel, mechanic library (law
    // organ row), fixed starter organ (angel, devil, taotie), mechanic-library starter row.
    public enum QebFxEngine : byte { Legacy = 0, Apex = 1, Law = 2, Mech = 3, Starter = 4, MechStarter = 5 }
    public enum QebFxEnd : byte { Expired = 0, Consumed = 1, Cancelled = 2, LeftZone = 3, OwnerGone = 4, Resolved = 5, Dispersed = 6 }

    // One map cell. Role is the ApexShape role (0 none, 1 Main, 2 Second, 3 Safe, 4 Node, 5 Cross, 6 Body).
    // Tag is event specific: QebCellClass in AreaPreviewFrame, front index in UltimateGathered, otherwise 0.
    // Flags: Visible = the player saw the cell when the event was raised (Cell.IsVisible, the test every legacy
    // visual draws by). A renderer draws nothing on a cell without it.
    public struct QebFxCell
    {
        public const byte Visible = 1;
        public short X, Y; public byte Role, Tag, Flags;
        public QebFxCell(int x, int y, byte role, byte tag, byte flags = 0) { X = (short)x; Y = (short)y; Role = role; Tag = tag; Flags = flags; }
    }

    // Base of every payload. Plain data only; arrays are never written again after the event is raised.
    public abstract class QebFxEvent
    {
        public readonly QebFxKind Kind;
        public int Seq;                 // bus-wide, increasing
        public long Turn;               // XRLCore.CurrentTurn when raised
        public int Actor;               // transient key of the acting object (0 = none); never saved
        public string ActorBlueprint;
        public bool ActorIsPlayer;
        public int ActorX = -1, ActorY = -1;   // the actor's cell when raised (-1 = none)
        public bool ActorVisible;       // the player saw that cell when raised
        public string Zone;             // zone id of that cell (or of the event's own cell when the actor has none)
        public bool ZoneActive;         // that zone was the active (displayed) zone when raised
        protected QebFxEvent(QebFxKind kind) { Kind = kind; }
    }
    public sealed class QebFxTechnique : QebFxEvent
    {
        public QebFxEngine Engine;
        public string Ability, Type, Slot, Law, Lineage, Alignment, Element;
        public int Stage, Mastery;
        public int Field, Windup;       // transient ids of the Domain / wind-up this cast created (0 = none)
        public bool Enhanced, Assisted;
        public int OriginX = -1, OriginY = -1, AimX = -1, AimY = -1, Aim2X = -1, Aim2Y = -1;
        public bool OriginVisible, AimVisible;
        public QebFxCell[] Cells, Struck;
        public QebFxTechnique() : base(QebFxKind.TechniqueResolved) { }
    }
    public sealed class QebFxDomainOpened : QebFxEvent
    {
        public int Field; public QebFxEngine Engine;
        public string Ability, Name, Law, Lineage, Alignment, Element;
        public int AnchorX, AnchorY, Radius, Tier, Stage, Mastery, BeatsTotal, TargetCap, Policy, Terrain;
        public double Facing;           // radians, Math.Atan2(dy, dx) from the anchor toward the aimed side
        public bool Enhanced, Follow, Pierce, AnchorVisible;
        public bool Replay;             // announced again for an open Domain (overlays released, new handler); same Field
        public QebFxCell[] Cells;
        public QebFxDomainOpened() : base(QebFxKind.DomainOpened) { }
    }
    public sealed class QebFxDomainBeat : QebFxEvent
    {
        public int Field, Beat, BeatsLeft, AnchorX, AnchorY, Radius;
        public bool Enhanced, Moved, AnchorVisible;
        public QebFxCell[] Cells;       // only when Moved (a following Domain was rebuilt around a new anchor); else null
        public QebFxCell[] Struck;
        public QebFxDomainBeat() : base(QebFxKind.DomainBeat) { }
    }
    public sealed class QebFxDomainClosed : QebFxEvent
    {
        public int Field; public QebFxEnd Reason; public string Text;
        public QebFxDomainClosed() : base(QebFxKind.DomainClosed) { }
    }
    public sealed class QebFxUltimateGathered : QebFxEvent
    {
        public int Windup; public QebFxEngine Engine;
        public string Ability, Name, Law, Lineage, Alignment, Element;
        public bool Assisted, Enhanced;
        public int Fronts, ResolveIn, TargetCap, Policy, Terrain, TargetX = -1, TargetY = -1, CenterX = -1, CenterY = -1;
        public bool TargetVisible;
        public bool Replay;             // announced again for an open wind-up; same Windup
        public int Next;                // first front that has not resolved yet (0 unless Replay)
        public QebFxCell[] Cells;       // Tag = front index (law 0-2, Apex 0)
        public QebFxUltimateGathered() : base(QebFxKind.UltimateGathered) { }
    }
    public sealed class QebFxUltimateFront : QebFxEvent
    {
        public int Windup, Index, Fronts; public bool Last;
        public QebFxCell[] Cells, Struck;
        public QebFxUltimateFront() : base(QebFxKind.UltimateFront) { }
    }
    public sealed class QebFxUltimateEnded : QebFxEvent
    {
        public int Windup; public QebFxEnd Reason;
        public QebFxUltimateEnded() : base(QebFxKind.UltimateEnded) { }
    }
    public sealed class QebFxPassiveChanged : QebFxEvent
    {
        public QebFxEngine Engine;
        public bool On, Shown;          // On = the player's toggle; Shown = the rim is displayed now
        public bool Replay;             // still shown: the owner moved, changed zone, or the overlays were released
        public int Radius; public bool Pierce;
        public string Ability, Law, Lineage, Alignment, Element;
        public QebFxPassiveChanged() : base(QebFxKind.PassiveChanged) { }
    }
    public sealed class QebFxPassivePulse : QebFxEvent
    {
        public const byte Aura = 0, LawRule = 1;
        public QebFxEngine Engine; public byte Pulse;
        public int Field;               // LawRule only: the Domain whose rule fired
        public string Ability, Law, Lineage, Alignment, Element, Text;
        public QebFxCell[] Struck;
        public QebFxPassivePulse() : base(QebFxKind.PassivePulse) { }
    }
    public sealed class QebFxEvolution : QebFxEvent
    {
        public string FromForm, ToForm, Edge, Alignment, Affinity, Motifs;
        public int Stage; public bool ReducedMotion;
        public bool LegacyAvailable;    // false: the pixel sequence cannot play (its catalog did not load); nothing to take over
        public QebFxEvolution() : base(QebFxKind.EvolutionCommitted) { }
    }
    public sealed class QebFxAreaPreview : QebFxEvent
    {
        public int Pick;                // transient id of the open picker
        public int Revision;            // changes whenever Cells is a new array
        public string Label, Law, Timing, Invalid;
        public int Policy, Range, Cap, Terrain, OriginX, OriginY, CursorX, CursorY;
        public bool Facing, Visible, Blink, ReducedMotion, Dense;
        public QebFxCell[] Cells;       // Tag = QebCellClass; shared by every frame of one Revision
        public QebFxAreaPreview() : base(QebFxKind.AreaPreviewFrame) { }
    }
    public sealed class QebFxAreaPreviewClosed : QebFxEvent
    {
        public int Pick; public bool Confirmed; public int ChosenX = -1, ChosenY = -1;
        public QebFxAreaPreviewClosed() : base(QebFxKind.AreaPreviewClosed) { }
    }
    public sealed class QebFxStrike : QebFxEvent
    {
        public int Target; public string TargetBlueprint; public bool TargetIsPlayer, Killed, Visible;
        public int TargetX, TargetY, Amount, Policy; public byte Family;
        public string Type, Label;
        public QebFxStrike() : base(QebFxKind.StrikeLanded) { }
    }
    public sealed class QebFxSpawn : QebFxEvent
    {
        public int Spawn; public string SpawnKind, Group, Blueprint, Technique;
        public int X = -1, Y = -1, Turns; public bool Creature, Silent, Visible;
        public bool Lost;               // expired only: the mod noticed afterwards that the spawn is gone; no cell, no kind
        public QebFxSpawn(bool created) : base(created ? QebFxKind.SpawnCreated : QebFxKind.SpawnExpired) { }
    }
    public sealed class QebFxInnateHit : QebFxEvent
    {
        public int Defender; public int DefenderX = -1, DefenderY = -1;
        public string Weapon, Element, Realm, Lineage;
        public int Tier, Penetrations, Damage; public bool Critical, Killed, Visible;
        public QebFxInnateHit() : base(QebFxKind.InnateWeaponHit) { }
    }
    public sealed class QebFxInnateTempered : QebFxEvent
    {
        public int FromTier, Tier; public string Realm, Element, Lineage;
        public QebFxInnateTempered() : base(QebFxKind.InnateWeaponTempered) { }
    }
    public sealed class QebFxRelocated : QebFxEvent
    {
        public int Mover; public bool MoverIsActor, MoverIsPlayer, Involuntary, FromVisible, ToVisible;
        public int FromX, FromY, ToX, ToY; public string Technique;
        public QebFxRelocated() : base(QebFxKind.Relocated) { }
    }
    public sealed class QebFxWorldChanged : QebFxEvent
    {
        public const byte TerrainDamaged = 1, Explosion = 2;
        public byte Change; public int X, Y, Magnitude, Count; public string Type; public bool Visible;
        public QebFxWorldChanged() : base(QebFxKind.WorldChanged) { }
    }

    public delegate QebFxTake QebFxHandler(QebFxEvent e);

    public static class QebFxBus
    {
        public const int ApiVersion = 1;
        // Overlay ownership lapses when the handler has not renewed it for this long (wall clock, any thread).
        // Above the 250 ms the engine sleeps per frame while its window is unfocused.
        public const int OverlayStaleMS = 750;
        public const int MapWidth = 80, MapHeight = 25;
        const long Never = long.MinValue / 2;

        static volatile QebFxHandler handler;
        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        static int seq, lastId, faulted, overlayEpoch = 1;
        static long overlayStamp = Never;
        // Base = the engine's saved id when the key was given (GameObject._BaseID, a plain field; the ID getters
        // assign an id and are never read here). Spawn = announced by SpawnCreated and not yet by SpawnExpired.
        sealed class Key { public int Id, Base; public bool Spawn; }
        static readonly ConditionalWeakTable<GameObject, Key> actors = new ConditionalWeakTable<GameObject, Key>();
        static readonly ConditionalWeakTable<GameObject, Key>.CreateValueCallback newKey = MakeKey;
        static Key MakeKey(GameObject o) { return new Key { Id = NextId(), Base = o._BaseID }; }

        public static int Faults { get; private set; }

        // The single renderer hook; null = legacy visuals only. Replacing it hands every overlay back to the legacy
        // tint; open Domains, wind-ups and rims are announced again to the new handler at their owner's next tick.
        // Meant to be set once, when the renderer mod starts.
        public static QebFxHandler Handler { get { return handler; } set { handler = value; ReleaseOverlays(); } }
        // Call sites test this before building a payload.
        public static bool Active { get { return handler != null; } }

        // Categories a handler may take for each event kind; anything else in its answer is ignored.
        public static QebFxTake Offered(QebFxKind kind)
        {
            switch (kind)
            {
                case QebFxKind.TechniqueResolved: return QebFxTake.TechniqueParticles;
                case QebFxKind.DomainBeat: return QebFxTake.DomainBeatParticles;
                case QebFxKind.UltimateFront: return QebFxTake.UltimateParticles;
                case QebFxKind.PassivePulse: return QebFxTake.PassiveParticles;
                case QebFxKind.DomainOpened: case QebFxKind.UltimateGathered: case QebFxKind.PassiveChanged: return QebFxTake.DomainOverlay;
                case QebFxKind.EvolutionCommitted: return QebFxTake.EvolutionAnimation;
                case QebFxKind.AreaPreviewFrame: return QebFxTake.PickerCells;
                default: return QebFxTake.None;
            }
        }
        // Synchronous, on the thread running the turn. None when there is no handler, when it declines or when it throws.
        public static QebFxTake Raise(QebFxEvent e)
        {
            var h = handler; if (h == null || e == null) return QebFxTake.None;
            try { e.Seq = Interlocked.Increment(ref seq); return h(e) & Offered(e.Kind); }
            catch (Exception x) { Fault(e.Kind, x); return QebFxTake.None; }
        }
        // The same payload again, Seq unchanged (an area-preview frame on which nothing changed).
        internal static QebFxTake Reraise(QebFxEvent e)
        {
            var h = handler; if (h == null || e == null) return QebFxTake.None;
            try { return h(e) & Offered(e.Kind); }
            catch (Exception x) { Fault(e.Kind, x); return QebFxTake.None; }
        }
        // One warning per event kind per session; never rethrows.
        internal static void Fault(QebFxKind kind, Exception x)
        {
            try
            {
                Faults++;
                int bit = 1 << ((int)kind & 31), seen;
                do { seen = faulted; if ((seen & bit) != 0) return; } while (Interlocked.CompareExchange(ref faulted, seen | bit, seen) != seen);
                MetricsManager.LogWarning("QEB fx bus: " + kind + " failed, legacy visual used (logged once per event kind): " + x);
            }
            catch { }
        }

        // Transient ids (fields, wind-ups, pickers, actors). Increasing, never saved, never reused in a session.
        public static int NextId() { return Interlocked.Increment(ref lastId); }
        internal static int Id(ref int slot) { if (slot == 0) slot = NextId(); return slot; }
        // The key of an engine instance. The engine pools and reuses instances (GameObject.Pool / Get), so the key
        // is given anew when the instance carries another saved id than before.
        internal static int ActorKey(GameObject o)
        {
            if (o == null) return 0;
            var k = actors.GetValue(o, newKey); int b = o._BaseID;
            if (k.Base != b) { if (k.Base != 0) { k.Id = NextId(); k.Spawn = false; } k.Base = b; }
            return k.Id;
        }
        // created: a new key, whatever the instance was before. Expired: the key, once, and only for a spawn that
        // was announced; else 0. A live object with another saved id is a reused instance, not that spawn.
        internal static int SpawnKey(GameObject o, bool created, bool lost)
        {
            if (o == null) return 0;
            Key k;
            if (created) { actors.Remove(o); k = actors.GetValue(o, newKey); k.Spawn = true; return k.Id; }
            if (!actors.TryGetValue(o, out k) || !k.Spawn) return 0;
            k.Spawn = false;
            return !lost && k.Base != 0 && k.Base != o._BaseID ? 0 : k.Id;
        }

        // ---- overlay ownership (rule "Overlay ownership is per frame") ----
        // A handler that took DomainOverlay for a Domain, wind-up or passive rim calls RenewOverlay on every frame
        // it is able to draw. The legacy tint for those records is skipped only while the stamp is fresh; it resumes
        // on the next rendered frame after the stamp goes stale, after ReleaseOverlays, or after the handler changes.
        // ReleaseOverlays is also the resync: every open Domain, wind-up and shown rim is announced again (Replay)
        // at its owner's next tick, and the answer gives a new token.
        public static int OverlayEpoch { get { return Volatile.Read(ref overlayEpoch); } }
        public static void RenewOverlay() { Interlocked.Exchange(ref overlayStamp, clock.ElapsedMilliseconds); }
        public static void ReleaseOverlays() { Interlocked.Increment(ref overlayEpoch); Interlocked.Exchange(ref overlayStamp, Never); }
        public static bool OverlayFresh { get { return clock.ElapsedMilliseconds - Interlocked.Read(ref overlayStamp) <= OverlayStaleMS; } }
        // epoch = OverlayEpoch read BEFORE the event was raised: a release or a handler change in between leaves a dead token.
        internal static int OverlayToken(QebFxTake taken, int epoch) { return (taken & QebFxTake.DomainOverlay) != 0 ? epoch : 0; }
        // token 0 (never taken) answers false at once: the legacy overlay path costs one integer test per record.
        internal static bool OverlayHeld(int token) { return token != 0 && token == Volatile.Read(ref overlayEpoch) && handler != null && OverlayFresh; }

        // ---- sight of held overlays ----
        // While a renderer holds the overlay of a record, the legacy painter does not tint it; on every rendered
        // frame it stores here, for each cell of that record, whether the player sees the cell (the test it tints
        // by) and when. One entry per map cell of the displayed zone: (ms + 1) * 4 + bits; 0 = never sampled.
        public const int SightSeen = 1, SightRim = 2;
        static readonly long[] sight = new long[MapWidth * MapHeight];
        static string sightZone;        // painter thread only
        // Any thread. -1: that cell was not sampled within maxAgeMS. Else SightSeen (the player saw it) and
        // SightRim (it is a cell of a shown passive rim) as bits.
        public static int Sight(int x, int y, int maxAgeMS)
        {
            if (x < 0 || y < 0 || x >= MapWidth || y >= MapHeight) return -1;
            long v = Volatile.Read(ref sight[y * MapWidth + x]);
            return v == 0 || clock.ElapsedMilliseconds + 1 - (v >> 2) > maxAgeMS ? -1 : (int)(v & 3);
        }
        // Painter thread (after-render callback), for a held record only. center != null: a passive aura of radius r.
        internal static void See(List<Cell> cells, Cell center = null, int r = 0)
        {
            try
            {
                if (cells == null || cells.Count == 0) return;
                var z = cells[0].ParentZone; string id = z == null ? null : z.ZoneID;
                if (id != sightZone) { Array.Clear(sight, 0, sight.Length); sightZone = id; }
                long stamp = (clock.ElapsedMilliseconds + 1) << 2;
                for (int i = 0; i < cells.Count; i++)
                {
                    var c = cells[i]; if (c.X < 0 || c.Y < 0 || c.X >= MapWidth || c.Y >= MapHeight) continue;
                    long v = stamp | (c.IsVisible() ? (long)SightSeen : 0L);
                    if (center != null && QebDomain.OnRim(c.X - center.X, c.Y - center.Y, r)) v |= SightRim;
                    Volatile.Write(ref sight[c.Y * MapWidth + c.X], v);
                }
            }
            catch (Exception) { }   // a missed sample only; the painter's own catch would drop every tracked overlay
        }
    }

    // Payload builders, called only behind QebFxBus.Active. Each one copies what it needs into plain data, raises
    // the event and returns the handler's answer; any exception is reported once and answers None.
    internal static class QebFxEmit
    {
        static readonly QebFxCell[] NoCells = new QebFxCell[0];

        // ---------------- shared ----------------
        static void Fill(QebFxEvent e, GameObject actor, Cell fallback = null)
        {
            e.Turn = XRLCore.CurrentTurn;
            Cell c = null;
            if (actor != null)
            {
                e.Actor = QebFxBus.ActorKey(actor); e.ActorBlueprint = actor.Blueprint; e.ActorIsPlayer = actor.IsPlayer();
                c = actor.CurrentCell; if (c != null) { e.ActorX = c.X; e.ActorY = c.Y; e.ActorVisible = c.IsVisible(); }
            }
            var z = (c ?? fallback) == null ? null : (c ?? fallback).ParentZone;
            if (z != null) { e.Zone = z.ZoneID; e.ZoneActive = z.IsActive(); }
        }
        // Cell.IsVisible: an array read of the displayed zone, false for any other zone (the legacy draw test).
        static byte Seen(Cell c) { return c.IsVisible() ? QebFxCell.Visible : (byte)0; }
        static QebFxCell[] Cells(ApexShape s, byte tag = 0)
        {
            if (s == null || s.Cells.Count == 0) return NoCells;
            var l = s.Cells; var a = new QebFxCell[l.Count];
            for (int i = 0; i < a.Length; i++) { var c = l[i]; a[i] = new QebFxCell(c.X, c.Y, s.Role(c), tag, Seen(c)); }
            return a;
        }
        static QebFxCell[] Cells(List<Cell> l, ApexShape roles)
        {
            if (l == null || l.Count == 0) return NoCells;
            var a = new QebFxCell[l.Count];
            for (int i = 0; i < a.Length; i++) { var c = l[i]; a[i] = new QebFxCell(c.X, c.Y, roles == null ? (byte)0 : roles.Role(c), 0, Seen(c)); }
            return a;
        }
        // Cells of the listed creatures that still stand somewhere.
        static QebFxCell[] Where(List<GameObject> hit)
        {
            if (hit == null || hit.Count == 0) return NoCells;
            int n = 0; for (int i = 0; i < hit.Count; i++) if (Placed(hit[i])) n++;
            if (n == 0) return NoCells;
            var a = new QebFxCell[n]; n = 0;
            for (int i = 0; i < hit.Count && n < a.Length; i++) if (Placed(hit[i])) { var c = hit[i].CurrentCell; a[n++] = new QebFxCell(c.X, c.Y, 0, 0, Seen(c)); }
            return a;
        }
        static QebFxCell[] Where(HashSet<GameObject> hit)
        {
            if (hit == null || hit.Count == 0) return NoCells;
            var l = new List<QebFxCell>(hit.Count);
            foreach (var h in hit) if (Placed(h)) { var c = h.CurrentCell; l.Add(new QebFxCell(c.X, c.Y, 0, 0, Seen(c))); }
            return l.Count == 0 ? NoCells : l.ToArray();
        }
        static QebFxCell[] One(Cell c, byte role) { return c == null ? NoCells : new[] { new QebFxCell(c.X, c.Y, role, 0, Seen(c)) }; }
        static bool Placed(GameObject o) { return GameObject.Validate(o) && o.CurrentCell != null; }
        static string AlignmentOf(GameObject o)
        {
            var evo = o == null ? null : o.GetPart<QebEvolutionPart>();
            return evo == null ? "" : evo.CurrentAlignment;
        }
        // "qeb.a.<lineage>.<row>" -> lineage.
        static string LineageOf(string ability)
        {
            if (ability == null || !ability.StartsWith("qeb.a.", StringComparison.Ordinal)) return "";
            int end = ability.IndexOf('.', 6); return end < 0 ? ability.Substring(6) : ability.Substring(6, end - 6);
        }
        static void Point(Cell c, out int x, out int y) { if (c == null) { x = -1; y = -1; } else { x = c.X; y = c.Y; } }
        static void Point(Cell c, out int x, out int y, out bool seen) { Point(c, out x, out y); seen = c != null && c.IsVisible(); }

        // ---------------- H01 TechniqueResolved ----------------
        internal static QebFxTake CastLaw(QebLawOrgan o, LawTechnique t, LawOutcome outcome, Cell from, Cell aim, QebMechContext mc)
        {
            try
            {
                var actor = o.ParentObject; var p = o.Profile; var f = o.Field; var w = o.Windup;
                var e = new QebFxTechnique { Engine = mc != null ? QebFxEngine.Mech : QebFxEngine.Law, Ability = t.Id, Slot = t.Slot, Type = mc != null && mc.Tech != null ? mc.Tech.Type : "",
                    Law = p.Id, Lineage = p.Lineage, Alignment = p.Alignment, Element = string.IsNullOrEmpty(t.Damage) ? p.Damage : t.Damage, Stage = o.Stage, Mastery = o.E };
                Fill(e, actor);
                if (t.Slot == "d" && f != null) { e.Field = QebFxBus.Id(ref f.FxId); e.Enhanced = f.Enhanced; }
                else if (t.Slot == "u" && w != null) { e.Windup = QebFxBus.Id(ref w.FxId); e.Enhanced = w.Enhanced; e.Assisted = w.Assisted; }
                else e.Enhanced = f != null && f.Enhanced;
                Point(from ?? actor.CurrentCell, out e.OriginX, out e.OriginY, out e.OriginVisible); Point(aim, out e.AimX, out e.AimY, out e.AimVisible);
                if (mc != null) Point(mc.Second, out e.Aim2X, out e.Aim2Y);
                e.Cells = Cells(outcome.Shape); e.Struck = Where(outcome.Hit);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.TechniqueResolved, x); return QebFxTake.None; }
        }
        internal static QebFxTake CastApex(ApexCast c, ApexTechnique t, ApexOutcome o, Cell from, Cell aim)
        {
            try
            {
                var actor = c.Actor;
                var e = new QebFxTechnique { Engine = QebFxEngine.Apex, Ability = t.Id, Slot = t.Slot, Type = t.Type, Lineage = c.Lineage.Key, Alignment = AlignmentOf(actor), Element = t.Element, Stage = c.Stage, Mastery = c.Rank };
                Fill(e, actor);
                if (o.Field != null) { e.Field = QebFxBus.Id(ref o.Field.FxId); e.Enhanced = o.Field.Enhanced; }
                if (o.Windup != null) { e.Windup = QebFxBus.Id(ref o.Windup.FxId); e.Enhanced = o.Windup.Enhanced; e.Assisted = o.Windup.Assisted; }
                Point(from ?? actor.CurrentCell, out e.OriginX, out e.OriginY, out e.OriginVisible); Point(aim, out e.AimX, out e.AimY, out e.AimVisible);
                var cells = Cells(o.Shape);
                if (o.Fx.Count > 0)
                {
                    // Extra cells the law marked for its cue (no role).
                    var all = new QebFxCell[cells.Length + o.Fx.Count]; Array.Copy(cells, all, cells.Length);
                    for (int i = 0; i < o.Fx.Count; i++) { var x = o.Fx[i]; all[cells.Length + i] = new QebFxCell(x.X, x.Y, 0, 0, Seen(x)); }
                    cells = all;
                }
                e.Cells = cells; e.Struck = Where(o.Hit);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.TechniqueResolved, x); return QebFxTake.None; }
        }
        internal static QebFxTake CastMechStarter(QebMechOrgan organ, QebMechTech t, QebMechContext c, Cell aim, List<GameObject> hit, int stage)
        {
            try
            {
                var actor = organ.ParentObject;
                var e = new QebFxTechnique { Engine = QebFxEngine.MechStarter, Ability = t.Id, Slot = t.Slot, Type = t.Type, Lineage = organ.LineageKey, Alignment = AlignmentOf(actor), Element = t.Damage, Stage = stage, Mastery = organ.E };
                Fill(e, actor);
                Point(c.Origin ?? actor.CurrentCell, out e.OriginX, out e.OriginY, out e.OriginVisible); Point(aim, out e.AimX, out e.AimY, out e.AimVisible); Point(c.Second, out e.Aim2X, out e.Aim2Y);
                e.Cells = Cells(c.Shape); e.Struck = Where(hit);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.TechniqueResolved, x); return QebFxTake.None; }
        }
        internal static QebFxTake CastStarter(BaseMutation organ, string ability, string kind, string element, GameObject actor, Cell from, Cell aim, ApexShape shape, List<GameObject> hit)
        {
            try
            {
                var e = new QebFxTechnique { Engine = QebFxEngine.Starter, Ability = ability, Slot = "", Type = kind, Lineage = LineageOf(ability), Alignment = AlignmentOf(actor), Element = element, Stage = QebMastery.Stage(organ), Mastery = QebMastery.Effective(organ) };
                Fill(e, actor);
                Point(from ?? actor.CurrentCell, out e.OriginX, out e.OriginY, out e.OriginVisible); Point(aim, out e.AimX, out e.AimY, out e.AimVisible);
                e.Cells = Cells(shape); e.Struck = Where(hit);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.TechniqueResolved, x); return QebFxTake.None; }
        }
        // cue == null: the legacy path shows nothing for this cast (a miss, or a hit that removed no hit points).
        internal static QebFxTake CastLegacy(BaseMutation organ, string ability, string kind, string element, int stage, int mastery, GameObject actor, Cell from, Cell aim, Cell cue, GameObject target)
        {
            try
            {
                var e = new QebFxTechnique { Engine = QebFxEngine.Legacy, Ability = ability, Slot = "", Type = kind, Lineage = LineageOf(ability), Alignment = AlignmentOf(actor), Element = element, Stage = stage, Mastery = mastery };
                Fill(e, actor);
                // aim = the cell the player or AI aimed at; self-targeted rows have none and use the cue cell.
                Point(from, out e.OriginX, out e.OriginY, out e.OriginVisible); Point(aim ?? cue, out e.AimX, out e.AimY, out e.AimVisible);
                e.Cells = One(cue, ApexShape.Main);
                e.Struck = Placed(target) ? One(target.CurrentCell, 0) : NoCells;
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.TechniqueResolved, x); return QebFxTake.None; }
        }

        // v0.9.2: a spiritual martial-arts technique. The ability id qeb.ma.<technique id> keys the recipe rows of MartialFx.xml.
        internal static QebFxTake CastMartial(GameObject actor, QebMaTech t, int stage, int mastery, Cell from, Cell aim, ApexShape shape, List<GameObject> hit)
        {
            try
            {
                var e = new QebFxTechnique { Engine = QebFxEngine.Legacy, Ability = (t.IsArt ? "qeb." : "qeb.ma.") + t.Id, Slot = "", Type = t.Family, Lineage = "martial", Alignment = AlignmentOf(actor), Element = t.Element, Stage = stage, Mastery = mastery };
                Fill(e, actor);
                Point(from ?? actor.CurrentCell, out e.OriginX, out e.OriginY, out e.OriginVisible); Point(aim, out e.AimX, out e.AimY, out e.AimVisible);
                e.Cells = shape != null && shape.Cells.Count > 0 ? Cells(shape) : One(aim, ApexShape.Main); e.Struck = Where(hit);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.TechniqueResolved, x); return QebFxTake.None; }
        }

        // v0.9.4: a body art on its own user. The ability id qeb.body.<art id> keys the recipe rows of BodyFx.xml.
        internal static QebFxTake CastBody(GameObject actor, string art, string spec, string element, int stage, int mastery)
        {
            try
            {
                var e = new QebFxTechnique { Engine = QebFxEngine.Legacy, Ability = "qeb.body." + art, Slot = "", Type = spec, Lineage = "body", Alignment = AlignmentOf(actor), Element = element, Stage = stage, Mastery = mastery };
                Fill(e, actor);
                var at = actor.CurrentCell; Point(at, out e.OriginX, out e.OriginY, out e.OriginVisible); Point(at, out e.AimX, out e.AimY, out e.AimVisible);
                e.Cells = One(at, ApexShape.Main); e.Struck = NoCells;
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.TechniqueResolved, x); return QebFxTake.None; }
        }

        // ---------------- H02-H04 Domains ----------------
        // H02 and H05 store the answer themselves: FxSeen = the overlay epoch the record was announced under,
        // FxOverlay = the ownership token. replay: announced again by LawSync / ApexSync, same id.
        internal static void LawDomainOpened(QebLawOrgan o, LawField f, LawTechnique t, bool replay = false)
        {
            int epoch = QebFxBus.OverlayEpoch; f.FxSeen = epoch; f.FxOverlay = 0;
            try
            {
                var p = o.Profile;
                var e = new QebFxDomainOpened { Field = QebFxBus.Id(ref f.FxId), Engine = QebFxEngine.Law, Ability = t.Id, Name = f.Name, Law = p.Id, Lineage = p.Lineage, Alignment = p.Alignment,
                    Element = string.IsNullOrEmpty(t.Damage) ? p.Damage : t.Damage, AnchorX = f.Anchor.X, AnchorY = f.Anchor.Y, Radius = f.Radius, Tier = f.Tier, Stage = o.Stage, Mastery = o.E,
                    BeatsTotal = f.BeatsTotal, TargetCap = f.Cap, Policy = (int)f.Policy, Terrain = f.Terrain, Facing = f.Facing, Enhanced = f.Enhanced, Follow = f.Follow, Pierce = f.Pierce,
                    AnchorVisible = f.Anchor.IsVisible(), Replay = replay };
                Fill(e, o.ParentObject, f.Anchor);
                e.Cells = Cells(f.Shape); f.FxAnchor = f.Anchor;
                f.FxOverlay = QebFxBus.OverlayToken(QebFxBus.Raise(e), epoch);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.DomainOpened, x); }
        }
        internal static void ApexDomainOpened(ApexCast c, QebApexField f) { ApexDomain(c.Actor, c.Technique, c.Stage, c.Rank, f, false); }
        static void ApexDomain(GameObject actor, ApexTechnique t, int stage, int rank, QebApexField f, bool replay)
        {
            int epoch = QebFxBus.OverlayEpoch; f.FxSeen = epoch; f.FxOverlay = 0;
            try
            {
                // Apex stores the angle from the aimed point back to the caster; the payload uses the law convention.
                var e = new QebFxDomainOpened { Field = QebFxBus.Id(ref f.FxId), Engine = QebFxEngine.Apex, Ability = t.Id, Name = f.Name, Lineage = f.Lineage, Alignment = AlignmentOf(actor),
                    Element = f.Element, AnchorX = f.Anchor.X, AnchorY = f.Anchor.Y, Radius = f.Radius, Tier = f.Tier, Stage = stage, Mastery = rank,
                    BeatsTotal = f.BeatsTotal, TargetCap = f.TargetCap, Policy = (int)f.Policy, Terrain = f.Terrain, Facing = Math.Atan2(-Math.Sin(f.Facing), -Math.Cos(f.Facing)), Enhanced = f.Enhanced, Follow = f.Follow, Pierce = f.Pierce,
                    AnchorVisible = f.Anchor.IsVisible(), Replay = replay };
                Fill(e, actor, f.Anchor);
                e.Cells = Cells(f.Shape); f.FxAnchor = f.Anchor;
                f.FxOverlay = QebFxBus.OverlayToken(QebFxBus.Raise(e), epoch);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.DomainOpened, x); }
        }
        internal static QebFxTake LawBeat(QebLawOrgan o, LawField f)
        {
            try
            {
                var e = new QebFxDomainBeat { Field = QebFxBus.Id(ref f.FxId), Beat = f.Beat, BeatsLeft = f.BeatsLeft, AnchorX = f.Anchor.X, AnchorY = f.Anchor.Y, Radius = f.Radius, Enhanced = f.Enhanced, AnchorVisible = f.Anchor.IsVisible() };
                Fill(e, o.ParentObject, f.Anchor);
                if (f.FxAnchor != f.Anchor) { e.Moved = true; e.Cells = Cells(f.Shape); f.FxAnchor = f.Anchor; }
                e.Struck = Where(f.Struck);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.DomainBeat, x); return QebFxTake.None; }
        }
        internal static QebFxTake ApexBeat(ApexCast c, QebApexField f)
        {
            try
            {
                var e = new QebFxDomainBeat { Field = QebFxBus.Id(ref f.FxId), Beat = f.Beat, BeatsLeft = f.BeatsLeft, AnchorX = f.Anchor.X, AnchorY = f.Anchor.Y, Radius = f.Radius, Enhanced = f.Enhanced, AnchorVisible = f.Anchor.IsVisible() };
                Fill(e, c.Actor, f.Anchor);
                if (f.FxAnchor != f.Anchor) { e.Moved = true; e.Cells = Cells(f.Shape); f.FxAnchor = f.Anchor; }
                e.Struck = Where(f.BeatHit);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.DomainBeat, x); return QebFxTake.None; }
        }
        // Raised only for a Domain the current session announced (id != 0).
        internal static void DomainClosed(GameObject owner, int id, Cell anchor, QebFxEnd reason, string text)
        {
            if (id == 0) return;
            try
            {
                var e = new QebFxDomainClosed { Field = id, Reason = reason, Text = text };
                Fill(e, owner, anchor);
                QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.DomainClosed, x); }
        }
        // EndField: consumed by the ultimate, beats spent, or the owner left the zone.
        internal static QebFxEnd EndReason(bool consumed, int beatsLeft) { return consumed ? QebFxEnd.Consumed : beatsLeft <= 0 ? QebFxEnd.Expired : QebFxEnd.LeftZone; }
        // Cancel(reason): death or removal of the owner reads OwnerGone, everything else Cancelled.
        internal static QebFxEnd CancelReason(GameObject owner) { return owner == null || !ApexCombat.Alive(owner) ? QebFxEnd.OwnerGone : QebFxEnd.Cancelled; }

        // ---------------- H05-H07 ultimates ----------------
        internal static void LawGathered(QebLawOrgan o, LawWindup w, LawTechnique t, Cell target, int resolveIn, bool replay = false)
        {
            int epoch = QebFxBus.OverlayEpoch; w.FxSeen = epoch; w.FxOverlay = 0;
            try
            {
                var p = o.Profile; if (!replay) w.FxTarget = target;
                var e = new QebFxUltimateGathered { Windup = QebFxBus.Id(ref w.FxId), Engine = QebFxEngine.Law, Ability = t.Id, Name = w.Label, Law = p.Id, Lineage = p.Lineage, Alignment = p.Alignment,
                    Element = string.IsNullOrEmpty(t.Damage) ? p.Damage : t.Damage, Assisted = w.Assisted, Enhanced = w.Enhanced, Fronts = w.Fronts.Count, ResolveIn = resolveIn, TargetCap = w.Cap, Policy = (int)w.Policy, Terrain = w.Terrain,
                    Replay = replay, Next = w.Front };
                Fill(e, o.ParentObject, target);
                Point(target, out e.TargetX, out e.TargetY, out e.TargetVisible); e.CenterX = e.TargetX; e.CenterY = e.TargetY;
                int n = 0; for (int i = 0; i < w.Fronts.Count; i++) n += w.Fronts[i].Count;
                var a = new QebFxCell[n]; n = 0;
                for (int i = 0; i < w.Fronts.Count; i++) { var front = w.Fronts[i]; for (int j = 0; j < front.Count; j++) { var c = front[j]; a[n++] = new QebFxCell(c.X, c.Y, w.Shape.Role(c), (byte)i, Seen(c)); } }
                e.Cells = a;
                w.FxOverlay = QebFxBus.OverlayToken(QebFxBus.Raise(e), epoch);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.UltimateGathered, x); }
        }
        internal static void ApexGathered(ApexCast c, QebApexWindup w, int resolveIn) { ApexWindup(c.Actor, c.Technique, c.Lineage.Key, w, resolveIn, false); }
        static void ApexWindup(GameObject actor, ApexTechnique t, string lineage, QebApexWindup w, int resolveIn, bool replay)
        {
            int epoch = QebFxBus.OverlayEpoch; w.FxSeen = epoch; w.FxOverlay = 0;
            try
            {
                var e = new QebFxUltimateGathered { Windup = QebFxBus.Id(ref w.FxId), Engine = QebFxEngine.Apex, Ability = t.Id, Name = w.Label, Lineage = lineage, Alignment = AlignmentOf(actor),
                    Element = t.Element, Assisted = w.Assisted, Enhanced = w.Enhanced, Fronts = 1, ResolveIn = resolveIn, TargetCap = w.Cap, Policy = (int)t.Policy, Terrain = t.Terrain, Replay = replay };
                Fill(e, actor, w.Target);
                Point(w.Target, out e.TargetX, out e.TargetY, out e.TargetVisible); Point(w.Center ?? w.Target, out e.CenterX, out e.CenterY);
                e.Cells = Cells(w.Shape);
                w.FxOverlay = QebFxBus.OverlayToken(QebFxBus.Raise(e), epoch);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.UltimateGathered, x); }
        }
        internal static QebFxTake LawFront(QebLawOrgan o, LawWindup w, List<Cell> front, List<GameObject> hit)
        {
            try
            {
                var e = new QebFxUltimateFront { Windup = QebFxBus.Id(ref w.FxId), Index = w.Front, Fronts = w.Fronts.Count, Last = w.Front >= w.Fronts.Count - 1 };
                Fill(e, o.ParentObject);
                e.Cells = Cells(front, w.Shape); e.Struck = Where(hit);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.UltimateFront, x); return QebFxTake.None; }
        }
        internal static QebFxTake ApexFront(ApexCast c, QebApexWindup w, List<GameObject> targets)
        {
            try
            {
                var e = new QebFxUltimateFront { Windup = QebFxBus.Id(ref w.FxId), Index = 0, Fronts = 1, Last = true };
                Fill(e, c.Actor);
                e.Cells = Cells(w.Shape); e.Struck = Where(targets);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.UltimateFront, x); return QebFxTake.None; }
        }
        // Raised only for a wind-up the current session announced (id != 0).
        internal static void UltimateEnded(GameObject owner, int id, QebFxEnd reason)
        {
            if (id == 0) return;
            try
            {
                var e = new QebFxUltimateEnded { Windup = id, Reason = reason };
                Fill(e, owner);
                QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.UltimateEnded, x); }
        }

        // ---------------- resync (end of every owner tick) ----------------
        // A Domain or wind-up not yet announced under the current overlay epoch (overlays released, handler
        // installed or replaced after it opened) is announced again; then the rim state (H08).
        internal static void LawSync(QebLawOrgan o, int serial)
        {
            try
            {
                int epoch = QebFxBus.OverlayEpoch; var p = o.Profile;
                var f = o.Field; if (f != null && f.FxSeen != epoch && p != null) LawDomainOpened(o, f, p.Techniques[2], true);
                var w = o.Windup; if (w != null && w.FxSeen != epoch && p != null) LawGathered(o, w, p.Techniques[3], w.FxTarget, w.ResolveAt - serial, true);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.DomainOpened, x); }
            LawPassive(o, false);
        }
        internal static void ApexSync(QebCultivationOrgan o, int serial)
        {
            try
            {
                int epoch = QebFxBus.OverlayEpoch; var l = o.Lineage;
                var f = o.Field; if (f != null && f.FxSeen != epoch && l != null) ApexDomain(o.ParentObject, l.Techniques[2], o.Stage, Math.Max(1, QebMastery.Effective(o)), f, true);
                var w = o.Windup; if (w != null && w.FxSeen != epoch && l != null) ApexWindup(o.ParentObject, l.Techniques[3], l.Key, w, w.ResolveAt - serial, true);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.DomainOpened, x); }
            ApexPassive(o, false);
        }

        // ---------------- H08-H09 passives ----------------
        // Raised on a toggle (force) and whenever the announced state is out of date. Shown: not yet announced
        // under the current overlay epoch, or the owner stands on another cell (another zone included). Hidden:
        // only when the last announcement said shown. seen = epoch * 2 + shown; token = ownership of the legacy rim.
        internal static void LawPassive(QebLawOrgan o, bool force)
        {
            try
            {
                bool shown = o.PassiveShown; int epoch = QebFxBus.OverlayEpoch, state = epoch * 2 + (shown ? 1 : 0), was = o.FxPassiveSeen;
                var at = shown ? o.ParentObject.CurrentCell : null;
                if (!force && (shown ? was == state && o.FxPassiveAt == at : (was & 1) == 0)) { o.FxPassiveSeen = state; return; }
                o.FxPassiveSeen = state; o.FxPassiveAt = at;
                // The old token stays until the answer is in: a held rim is not tinted for a frame at each step of its owner.
                int token = 0;
                try
                {
                    var p = o.Profile; if (p == null) return; var t = p.Techniques[4];
                    var e = new QebFxPassiveChanged { Engine = QebFxEngine.Law, On = o.PassivePreferred, Shown = shown, Replay = shown && !force && (was & 1) == 1,
                        Radius = o.PassiveRadius, Pierce = p.Pierce, Ability = t.Id, Law = p.Id, Lineage = p.Lineage, Alignment = p.Alignment, Element = p.Damage };
                    Fill(e, o.ParentObject);
                    var taken = QebFxBus.Raise(e);
                    if (shown) token = QebFxBus.OverlayToken(taken, epoch);
                }
                finally { o.FxPassive = token; }
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.PassiveChanged, x); }
        }
        internal static void ApexPassive(QebCultivationOrgan o, bool force)
        {
            try
            {
                bool shown = o.PassiveShown; int epoch = QebFxBus.OverlayEpoch, state = epoch * 2 + (shown ? 1 : 0), was = o.FxPassiveSeen;
                var at = shown ? o.ParentObject.CurrentCell : null;
                if (!force && (shown ? was == state && o.FxPassiveAt == at : (was & 1) == 0)) { o.FxPassiveSeen = state; return; }
                o.FxPassiveSeen = state; o.FxPassiveAt = at;
                int token = 0;
                try
                {
                    var spec = ApexModes.Passive(o.LineageKey); var l = o.Lineage; if (spec == null || l == null) return;
                    // Ability = the passive's own command id, the id the catalog lists Apex passives under.
                    var e = new QebFxPassiveChanged { Engine = QebFxEngine.Apex, On = o.PassivePreferred, Shown = shown, Replay = shown && !force && (was & 1) == 1,
                        Radius = spec.Radius, Pierce = l.Pierce, Ability = l.PassiveCommand, Lineage = o.LineageKey, Alignment = AlignmentOf(o.ParentObject), Element = spec.Damage };
                    Fill(e, o.ParentObject);
                    var taken = QebFxBus.Raise(e);
                    if (shown) token = QebFxBus.OverlayToken(taken, epoch);
                }
                finally { o.FxPassive = token; }
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.PassiveChanged, x); }
        }
        internal static QebFxTake LawPulse(QebLawOrgan o, List<GameObject> hit)
        {
            try
            {
                var p = o.Profile;
                var e = new QebFxPassivePulse { Engine = QebFxEngine.Law, Pulse = QebFxPassivePulse.Aura, Ability = p.Techniques[4].Id, Law = p.Id, Lineage = p.Lineage, Alignment = p.Alignment, Element = p.Damage };
                Fill(e, o.ParentObject);
                e.Struck = Where(hit);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.PassivePulse, x); return QebFxTake.None; }
        }
        internal static QebFxTake LawRule(QebLawOrgan o, LawField f, GameObject h, string what)
        {
            try
            {
                var p = o.Profile;
                var e = new QebFxPassivePulse { Engine = QebFxEngine.Law, Pulse = QebFxPassivePulse.LawRule, Field = f == null ? 0 : QebFxBus.Id(ref f.FxId), Ability = p.Techniques[2].Id, Law = p.Id, Lineage = p.Lineage, Alignment = p.Alignment, Element = p.Damage, Text = what };
                Fill(e, o.ParentObject);
                e.Struck = Placed(h) ? One(h.CurrentCell, 0) : NoCells;
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.PassivePulse, x); return QebFxTake.None; }
        }
        internal static QebFxTake ApexPulse(ApexCast c, List<GameObject> hit)
        {
            try
            {
                var spec = ApexModes.Passive(c.Lineage.Key);
                var e = new QebFxPassivePulse { Engine = QebFxEngine.Apex, Pulse = QebFxPassivePulse.Aura, Ability = c.Lineage.PassiveCommand, Lineage = c.Lineage.Key, Alignment = AlignmentOf(c.Actor), Element = spec == null ? "" : spec.Damage };
                Fill(e, c.Actor);
                e.Struck = Where(hit);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.PassivePulse, x); return QebFxTake.None; }
        }

        // ---------------- H10 EvolutionCommitted ----------------
        internal static QebFxTake Evolution(GameObject p, string from, string to, string edge, int stage, string align, string affinity, string motifs, bool reduced, bool legacy = true)
        {
            try
            {
                var e = new QebFxEvolution { FromForm = from, ToForm = to, Edge = edge, Stage = stage, Alignment = align, Affinity = affinity, Motifs = motifs, ReducedMotion = reduced, LegacyAvailable = legacy };
                Fill(e, p);
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.EvolutionCommitted, x); return QebFxTake.None; }
        }
        // The pixel catalog has no sequence for this edge: stage and alignment come from the evolution catalog,
        // affinity and motifs are null, and there is no legacy sequence to take over.
        internal static void EvolutionUncatalogued(GameObject p, string from, string to, XElement edge, bool reduced)
        {
            try
            {
                var form = Catalog.Form(to); int stage; int.TryParse(Catalog.S(form, "Rank"), out stage);
                Evolution(p, from, to, Catalog.S(edge, "Id"), stage, Catalog.Alignment(form), null, null, reduced, false);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.EvolutionCommitted, x); }
        }

        // ---------------- H11-H12 area preview ----------------
        // The plan is copied once per cursor position (the world cannot change while the picker blocks the turn
        // thread). A frame on which nothing changed hands the previous payload to the handler again (same Seq).
        static int planPick, planX, planY, planRevision; static QebFxCell[] planCopy; static QebFxAreaPreview planFrame;
        internal static QebFxTake PreviewFrame(ref int pick, QebAreaRequest q, Cell origin, Cell cursor)
        {
            try
            {
                if (pick == 0) pick = QebFxBus.NextId();
                int cx = cursor == null ? -1 : cursor.X, cy = cursor == null ? -1 : cursor.Y;
                if (planCopy == null || planPick != pick || planX != cx || planY != cy) { planCopy = QebAreaPicker.FxPlan(); planPick = pick; planX = cx; planY = cy; planRevision++; }
                bool still = QebAreaPicker.ReducedMotion, blink = !still && XRLCore.CurrentFrame % 32 >= 16; string invalid = QebAreaPicker.Refusal;
                var e = planFrame;
                if (e != null && e.Pick == pick && e.Revision == planRevision && e.Blink == blink && e.ReducedMotion == still && e.Invalid == invalid) return QebFxBus.Reraise(e);
                e = new QebFxAreaPreview { Pick = pick, Revision = planRevision, Label = q.Label, Law = q.Law == null ? null : q.Law.Id, Timing = q.Timing, Invalid = invalid,
                    Policy = (int)q.Policy, Range = q.Range, Cap = q.Cap, Terrain = q.Terrain, OriginX = origin.X, OriginY = origin.Y, CursorX = cx, CursorY = cy,
                    Facing = q.Facing, Visible = q.Visible, ReducedMotion = still, Blink = blink, Dense = planCopy.Length > QebAreaPicker.DenseArea, Cells = planCopy };
                Fill(e, q.Actor, origin);
                planFrame = e;
                return QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.AreaPreviewFrame, x); return QebFxTake.None; }
        }
        internal static void PreviewClosed(int pick, GameObject actor, Cell origin, Cell chosen)
        {
            if (planPick == pick) { planCopy = null; planFrame = null; }
            try
            {
                var e = new QebFxAreaPreviewClosed { Pick = pick, Confirmed = chosen != null };
                Fill(e, actor, origin);
                Point(chosen, out e.ChosenX, out e.ChosenY);
                QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.AreaPreviewClosed, x); }
        }

        // ---------------- H14-H18 optional events (no legacy visual) ----------------
        internal static void Strike(GameObject actor, GameObject target, Cell at, string type, int dealt, string label, byte family, QebPolicy policy)
        {
            try
            {
                if (at == null) return;
                bool live = GameObject.Validate(target);
                var e = new QebFxStrike { Target = QebFxBus.ActorKey(target), TargetBlueprint = target.Blueprint, TargetIsPlayer = live && target.IsPlayer(), TargetX = at.X, TargetY = at.Y, Visible = at.IsVisible(),
                    Amount = dealt, Policy = (int)policy, Family = family, Type = type, Label = label, Killed = !live || target.IsInGraveyard() || target.Stat("Hitpoints") <= 0 };
                Fill(e, actor, at);
                QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.StrikeLanded, x); }
        }
        // Expired is raised at most once per announced spawn and never for a spawn that was not announced
        // (QebFxBus.SpawnKey). at: the cell to report instead of the object's own. lost: found gone afterwards;
        // the object may be destroyed, so nothing of it is read.
        internal static void Spawn(bool created, GameObject owner, GameObject o, QebSpawnKind k, string blueprint, int turns, string techId, bool silent, Cell at = null, bool lost = false)
        {
            try
            {
                if (o == null) return;
                int key = QebFxBus.SpawnKey(o, created, lost); if (key == 0) return;
                var c = lost ? null : at ?? o.CurrentCell;
                var e = new QebFxSpawn(created) { Spawn = key, SpawnKind = k == null ? null : k.Id, Group = k == null ? null : k.Group, Creature = k != null && k.Creature,
                    Blueprint = lost ? null : blueprint ?? o.Blueprint, Technique = lost ? null : techId ?? o.GetStringProperty(QebSpawnFactory.TechProp), Turns = turns, Silent = silent, Lost = lost };
                Fill(e, owner, c);
                Point(c, out e.X, out e.Y, out e.Visible);
                QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(created ? QebFxKind.SpawnCreated : QebFxKind.SpawnExpired, x); }
        }
        // A landed (penetrating) hit with one of the attacker's own default natural weapons; reads the native event only.
        internal static void InnateHit(GameObject attacker, QebInnateWeapon part, Event E)
        {
            try
            {
                var weapon = E.GetGameObjectParameter("Weapon"); var target = E.GetGameObjectParameter("Defender"); int pens = E.GetIntParameter("Penetrations");
                if (attacker == null || weapon == null || target == null || target == attacker || pens <= 0 || !weapon.IsNatural() || !attacker.IsADefaultBehavior(weapon)) return;
                var d = E.GetParameter("Damage") as Damage; int tier = part == null ? 0 : Math.Max(0, Math.Min(QebInnateWeapon.MaxTier, part.Tier));
                // The defender's cell as the engine captured it before the attack: a killed defender has left its cell by now.
                var at = E.GetParameter("Cell") as Cell ?? target.CurrentCell;
                var e = new QebFxInnateHit { Defender = QebFxBus.ActorKey(target), Weapon = weapon.Blueprint, Element = QebInnateWeapon.Element(attacker), Realm = QebInnateWeapon.Realms[tier], Lineage = QebInnateWeapon.Lineage(attacker),
                    Tier = tier, Penetrations = pens, Damage = d == null ? 0 : d.Amount, Critical = E.HasFlag("Critical"), Killed = !GameObject.Validate(target) || target.IsInGraveyard() || target.CurrentCell == null };
                Fill(e, attacker, at);
                Point(at, out e.DefenderX, out e.DefenderY, out e.Visible);
                QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.InnateWeaponHit, x); }
        }
        internal static void InnateTempered(GameObject actor, int before, int tier)
        {
            try
            {
                var e = new QebFxInnateTempered { FromTier = before, Tier = tier, Realm = QebInnateWeapon.Realms[Math.Max(0, Math.Min(QebInnateWeapon.MaxTier, tier))], Element = QebInnateWeapon.Element(actor), Lineage = QebInnateWeapon.Lineage(actor) };
                Fill(e, actor);
                QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.InnateWeaponTempered, x); }
        }
        // Raised only when the mover really stands on `to` afterwards.
        internal static void Relocated(QebMechContext c, GameObject mover, Cell from, Cell to, bool involuntary)
        {
            try
            {
                if (mover == null || from == null || to == null || from == to || mover.CurrentCell != to) return;
                var caster = c == null ? null : c.Actor;
                var e = new QebFxRelocated { Mover = QebFxBus.ActorKey(mover), MoverIsActor = mover == caster, MoverIsPlayer = mover.IsPlayer(), Involuntary = involuntary,
                    FromX = from.X, FromY = from.Y, ToX = to.X, ToY = to.Y, FromVisible = from.IsVisible(), ToVisible = to.IsVisible(), Technique = c == null || c.Tech == null ? null : c.Tech.Id };
                Fill(e, caster ?? mover, to);
                QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.Relocated, x); }
        }
        internal static void World(GameObject actor, Cell cell, byte change, int magnitude, int count, string type)
        {
            try
            {
                if (cell == null) return;
                var e = new QebFxWorldChanged { Change = change, X = cell.X, Y = cell.Y, Visible = cell.IsVisible(), Magnitude = magnitude, Count = count, Type = type };
                Fill(e, actor, cell);
                QebFxBus.Raise(e);
            }
            catch (Exception x) { QebFxBus.Fault(QebFxKind.WorldChanged, x); }
        }
    }
}
