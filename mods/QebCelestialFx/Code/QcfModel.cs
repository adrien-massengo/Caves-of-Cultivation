using System;
using System.Threading;
using XRL;

// QEB Celestial Effects: plain data shared by the adapter, the table and the director.
// Nothing in this mod is serialized: no part, no effect, no game system.
namespace QebCelestialFx
{
    // Event classes of the mapping table (CelestialFxTable.xml, attribute Event).
    public enum QcfClass : byte
    {
        None = 0, InnateHit, Strike, Technique, DomainOpen, DomainBeat, UltimateWindup, UltimateFront, PassiveRim, PassivePulse,
        Evolution, SpawnIn, SpawnOut, Relocated, Tempered, WorldChanged,
        // v0.5.3: a status indicator (_QebStatus), sustained, started by this mod's own read-only watch (QcfWatch), not by a bus event
        Status
    }
    // The option switch a class belongs to.
    public enum QcfGroup : byte { Attacks = 0, Techniques = 1, Domains = 2, Ultimates = 3, Evolutions = 4, Auras = 5, Statuses = 6 }
    public enum QcfSustain : byte { None = 0, Domain = 1, Windup = 2, Rim = 3, Status = 4 }
    // Decorated: an effect plays and the legacy visual stays. Taken: the effect replaces the legacy visual.
    public enum QcfAnswer : byte { NotTaken = 0, Decorated = 1, Taken = 2 }

    [Flags]
    public enum QcfTag
    {
        None = 0, Player = 1, Enhanced = 2, Assisted = 4, Critical = 8, Killed = 16, Last = 32, Creature = 64, Reduced = 128,
        Moved = 256, Follow = 512, Pierce = 1024, TargetPlayer = 2048, Involuntary = 4096, LawRule = 8192, Silent = 16384,
        DomainCast = 32768, UltimateCast = 65536, Explosion = 131072, Terrain = 262144,
        Hostile = 524288        // Status: the creature's brain holds a Kill goal on the player (fields only: Brain.Goals.Items, Kill._Target)
    }

    // One request to the director. Built by the adapter on the thread that raised the bus event; -1 = no cell.
    public sealed class QcfCue
    {
        public QcfClass Class;
        public int Seq, Actor;
        public long RaisedMS;
        public long Turn = -1;                  // XRLCore.CurrentTurn of the bus event (-1: not from the bus)
        // v0.5.3 recipe bookkeeping (QcfRecipe): where _QR / _QO came from, and for a technique damage packet (Strike) the
        // turn of the technique it inherited from (-1 none). Diagnostics and the strike rebind only.
        public string Recipe;
        public long InheritTurn = -1;
        public string Zone;
        public QcfTag Tags;
        public string Engine, Element, Alignment, Lineage, Law, Ability, Slot, Type;
        public int Stage = -1, Mastery = -1, Tier = -1, Radius, Fronts;
        public int Index = -1;                  // front index (UltimateFront), beat number (DomainBeat); -1 = none
        public int[] Hits;                      // DomainBeat: x, y of up to four struck creatures the player sees (stamps _Hit0.._Hit3)
        public int ActorX = -1, ActorY = -1, OriginX = -1, OriginY = -1, AimX = -1, AimY = -1, TargetX = -1, TargetY = -1, AnchorX = -1, AnchorY = -1;
        // The player saw that cell when the event was raised (from the bus payload; the engine is not asked).
        public bool ActorSeen, OriginSeen, AimSeen, TargetSeen, AnchorSeen;
        public bool AnySeen;                    // some cell of Area was seen
        public double Facing = double.NaN;      // radians, Atan2(dy, dx) in cell space
        public long SustainKey;                 // open events: the record this cue opens
        public long ParentKey;                  // one-shots: the sustained record they belong to (0 = none)
        public object Area;                     // the event's cells, kept only when a cell mask is wanted; read by the adapter alone
        public int AreaOriginX = -1, AreaOriginY = -1;
        public bool AreaPoints;                 // Area is a list of struck cells, not an area with roles
        public XRL.World.GameObject Follow;     // the player body (rim) or a marked creature (status), for a following anchor; handed to the library and QcfWorld.FollowSeen only

        public bool Has(QcfTag t) { return (Tags & t) != 0; }
        // A description without the cell array and the followed object (kept for the beats and fronts of an open record).
        public QcfCue Describe() { var c = (QcfCue)MemberwiseClone(); c.Area = null; c.Follow = null; return c; }
        // A beat or a front says little about itself: it takes what it lacks from the record it belongs to.
        public void TakeFrom(QcfCue p)
        {
            if (p == null) return;
            if (Engine == null) Engine = p.Engine; if (Element == null) Element = p.Element; if (Alignment == null) Alignment = p.Alignment;
            if (Lineage == null) Lineage = p.Lineage; if (Law == null) Law = p.Law; if (Ability == null) Ability = p.Ability;
            if (Stage < 0) Stage = p.Stage; if (Mastery < 0) Mastery = p.Mastery; if (Tier < 0) Tier = p.Tier;
            if (Radius == 0) Radius = p.Radius; if (Fronts == 0) Fronts = p.Fronts;
            if (OriginX < 0) { OriginX = p.OriginX >= 0 ? p.OriginX : p.ActorX; OriginY = p.OriginX >= 0 ? p.OriginY : p.ActorY; OriginSeen = p.OriginX >= 0 ? p.OriginSeen : p.ActorSeen; }
            if (TargetX < 0) { TargetX = p.TargetX; TargetY = p.TargetY; TargetSeen = p.TargetSeen; }
            if (AnchorX < 0) { AnchorX = p.AnchorX; AnchorY = p.AnchorY; AnchorSeen = p.AnchorSeen; }
            if (double.IsNaN(Facing)) Facing = p.Facing;
            // what the opening said about the whole record (an assisted wind-up, an enhanced or following Domain)
            Tags |= p.Tags & (QcfTag.Assisted | QcfTag.Enhanced | QcfTag.Follow);
        }
        public static long Key(QcfSustain kind, int id, int sub) { return ((long)kind << 40) | ((long)(sub & 0xFF) << 32) | (uint)id; }
    }

    internal static class QcfClasses
    {
        public static QcfGroup Group(QcfClass c)
        {
            switch (c)
            {
                case QcfClass.InnateHit: case QcfClass.Strike: return QcfGroup.Attacks;
                case QcfClass.DomainOpen: case QcfClass.DomainBeat: return QcfGroup.Domains;
                case QcfClass.UltimateWindup: case QcfClass.UltimateFront: return QcfGroup.Ultimates;
                case QcfClass.PassiveRim: case QcfClass.PassivePulse: return QcfGroup.Auras;
                case QcfClass.Evolution: case QcfClass.Tempered: return QcfGroup.Evolutions;
                case QcfClass.Status: return QcfGroup.Statuses;
                default: return QcfGroup.Techniques;
            }
        }
        // evolution > ultimate > Domain > technique > strike > aura
        public static int Priority(QcfClass c)
        {
            switch (c)
            {
                case QcfClass.Evolution: return 60;
                case QcfClass.UltimateWindup: case QcfClass.UltimateFront: return 50;
                case QcfClass.DomainOpen: case QcfClass.DomainBeat: return 40;
                case QcfClass.Tempered: return 35;
                case QcfClass.Technique: return 30;
                case QcfClass.SpawnIn: case QcfClass.SpawnOut: case QcfClass.Relocated: return 25;
                case QcfClass.InnateHit: case QcfClass.Strike: return 20;
                case QcfClass.WorldChanged: return 15;
                case QcfClass.Status: return 5;
                default: return 10;
            }
        }
        public static QcfSustain Sustained(QcfClass c)
        {
            switch (c)
            {
                case QcfClass.DomainOpen: return QcfSustain.Domain;
                case QcfClass.UltimateWindup: return QcfSustain.Windup;
                case QcfClass.PassiveRim: return QcfSustain.Rim;
                case QcfClass.Status: return QcfSustain.Status;
                default: return QcfSustain.None;
            }
        }
    }

    // What the handler thread reads: replaced as a whole from the Unity main thread.
    internal static class QcfState
    {
        public static volatile QcfConfig Config;
        public static volatile QcfTable Table;
        public static volatile bool Ready;      // library available, table loaded, handler installed
        public static volatile bool Booted;     // the start-up probe has run
        public static volatile bool Failed;     // switched off for this session after repeated faults
    }

    // Counters and the last error. Read by tests; never saved.
    public static class QcfDiagnostics
    {
        public static int Received, Taken, Decorated, Declined, OffScreen, DroppedBudget, DroppedStale, Coalesced, Stamped, Started, Stopped, Reasserted,
            Abandoned, PreviewFrames, Resets, ZoneChanges, Faults, EvolutionMisses, FormsLoaded, FormsMissing;
        // v0.5.3: how the recipe (_QR / _QO) of each started own effect resolved (QcfRecipe), technique damage packets that
        // inherited a technique's recipe (at once, or rebound when the technique's event came after the packet), the
        // status watch and the summon dispersal watch (QcfWatch).
        public static int RecipeAbility, RecipeLaw, RecipeLineage, RecipeFamily, RecipeNone, StrikeInherited, StrikeLineage, StrikeRebound,
            StatusScans, StatusShown, StatusClosed, SpawnsTracked, SpawnsUntracked, Dispersals, WatchMs100;
        // v0.5.3 pass 2: own effects started as a per-matter variant / as the base shader, motif layers started / not
        // started (quality, missing variant, untimed, play refused), and warm-up stage 3 (the player's lineage variants).
        public static int VariantPlayed, VariantBase, MotifStarted, MotifSkipped;
        public static string Noise = "not loaded", Warm2 = "not run", Warm3 = "not run";
        public static string LastError = "";
        public static string Library = "not probed";
        // Timing (Unity main thread). The slowest start of an effect and the slowest frame of this mod's own work
        // (options, lifetime, director) since start-up, each with Time.frameCount, so that a slow frame seen from
        // outside can be matched to this mod's work or ruled out.
        public static float SlowestStartMs, SlowestUpdateMs;
        public static string SlowestStart = "", SlowestUpdate = "";
        // The last 24 pieces of this mod's work that took 1 ms or more, oldest first, each tagged with the Unity frame
        // the main thread was in (Frame, written once per Update; the bus handler runs on the game thread).
        public static volatile int Frame;
        static readonly string[] slow = new string[24];
        static int slowNext;
        internal static float MsSince(long timestamp) { return (System.Diagnostics.Stopwatch.GetTimestamp() - timestamp) * 1000f / System.Diagnostics.Stopwatch.Frequency; }
        internal static void Mark(string what, float ms)
        {
            if (ms < 1f) return;
            lock (slow) { slow[slowNext % slow.Length] = "f" + Frame + " " + what + " " + ms.ToString("0.0"); slowNext++; }
        }
        public static string SlowWork()
        {
            lock (slow)
            {
                var b = new System.Text.StringBuilder();
                int n = Math.Min(slowNext, slow.Length);
                for (int i = slowNext - n; i < slowNext; i++) { if (b.Length > 0) b.Append("; "); b.Append(slow[i % slow.Length]); }
                return b.ToString();
            }
        }
        // The last 16 starts of this mod's own shaders with the recipe values sent (class, shader, _QR, _QO, where the recipe
        // came from), oldest first: what the director really sends, for the native tests (controller verb qcf53, log).
        static readonly string[] sent = new string[16];
        static int sentNext;
        internal static void Sent(string what) { lock (sent) { sent[sentNext % sent.Length] = what; sentNext++; } }
        public static string RecentSent()
        {
            lock (sent)
            {
                var b = new System.Text.StringBuilder();
                int n = Math.Min(sentNext, sent.Length);
                for (int i = sentNext - n; i < sentNext; i++) { if (b.Length > 0) b.Append(" | "); b.Append(sent[i % sent.Length]); }
                return b.ToString();
            }
        }
        internal static void Timed(string what, float ms, bool start)
        {
            if (start) { if (ms > SlowestStartMs) { SlowestStartMs = ms; SlowestStart = what; } }
            else if (ms > SlowestUpdateMs) { SlowestUpdateMs = ms; SlowestUpdate = what; }
        }
        static int logged;

        internal static void Count(ref int counter) { Interlocked.Increment(ref counter); }

        // Counts every fault; writes the first eight to the log, then stays silent.
        internal static void Fault(string site, Exception x)
        {
            try
            {
                Interlocked.Increment(ref Faults);
                LastError = site + ": " + (x == null ? "" : x.GetType().Name + ": " + x.Message);
                if (Interlocked.Increment(ref logged) <= 8) MetricsManager.LogWarning("QEB Celestial Effects: " + site + " failed, pixel effect used: " + x);
            }
            catch { }
        }
        internal static void Note(string message)
        {
            try { LastError = message; if (Interlocked.Increment(ref logged) <= 8) MetricsManager.LogWarning("QEB Celestial Effects: " + message); }
            catch { }
        }

        public static string Summary()
        {
            return "received=" + Received + " taken=" + Taken + " decorated=" + Decorated + " declined=" + Declined + " offScreen=" + OffScreen +
                " droppedBudget=" + DroppedBudget + " droppedStale=" + DroppedStale + " coalesced=" + Coalesced + " stamped=" + Stamped +
                " started=" + Started + " stopped=" + Stopped + " reasserted=" + Reasserted + " abandoned=" + Abandoned + " previewFrames=" + PreviewFrames +
                " resets=" + Resets + " zoneChanges=" + ZoneChanges + " faults=" + Faults + " evolutionMisses=" + EvolutionMisses + " formsLoaded=" + FormsLoaded +
                " formsMissing=" + FormsMissing + " recipe=[ability " + RecipeAbility + " law " + RecipeLaw + " lineage " + RecipeLineage + " family " + RecipeFamily +
                " none " + RecipeNone + "] strike=[inherited " + StrikeInherited + " lineage " + StrikeLineage + " rebound " + StrikeRebound + "] status=[scans " + StatusScans +
                " shown " + StatusShown + " closed " + StatusClosed + "] spawn=[tracked " + SpawnsTracked + " untracked " + SpawnsUntracked + " dispersals " + Dispersals +
                "] watchMaxMs=" + (WatchMs100 / 100f).ToString("0.00") + " variant=[played " + VariantPlayed + " base " + VariantBase + "] motif=[started " + MotifStarted + " skipped " + MotifSkipped + "] noise=[" + Noise + "] warm2=[" + Warm2 + "] warm3=[" + Warm3 + "] watch=[" + QcfWatch.Describe() + "] sent=[" + RecentSent() + "] slowestStart=[" + SlowestStart + "] slowestUpdate=[" + SlowestUpdate + "] slowWork=[" + SlowWork() + "] lastError=" + LastError + " library=" + Library;
        }
    }
}
