using System;
using System.Collections.Generic;
using QudEvolutionBenchmark;

// The only file of the director that names the effect bus of Qud Evolution Benchmark (QebFxBus, its events and
// flags; contract: docs/post_v051_training_and_shader/FX_BUS.md, ApiVersion 1). A change of the bus is a change here.
namespace QebCelestialFx
{
    internal static class QcfBusAdapter
    {
        public const int SupportedApi = 1;
        const int KnownMax = 64;
        // A sight sample of the bus older than this says nothing: the last known value stays.
        const int SightAgeMS = 500;
        // Read through a field: the bus constant is compiled into this assembly.
        static readonly int BusApi = QebFxBus.ApiVersion;
        static readonly QebFxHandler handler = OnFx;
        static readonly object knownGate = new object();
        // Open Domains and wind-ups, described once so that their beats and fronts know element, law and target
        // even when the director drew nothing for the opening. Never saved.
        static readonly Dictionary<long, QcfCue> known = new Dictionary<long, QcfCue>();
        static volatile string zoneSeen;

        public static int Api { get { return BusApi; } }
        // The gameplay mod's compiled assembly: the game's ModManager knows its folder by it (form tiles).
        public static System.Reflection.Assembly GameplayAssembly { get { return typeof(QebFxBus).Assembly; } }
        public static bool ApiOk { get { return BusApi == SupportedApi; } }
        public static bool Installed { get { return QebFxBus.Handler == handler; } }

        // The bus has one hook. A handler of another renderer is left in place. Installed from the start-up probe
        // and switched by the options only; the bus announces everything that is open again after each change.
        public static bool Install()
        {
            if (!ApiOk) return false;
            QebFxHandler now = QebFxBus.Handler;
            if (now == handler) return true;
            if (now != null) return false;
            QebFxBus.Handler = handler;
            return true;
        }
        // Without a handler the gameplay mod builds no payload and draws exactly what it draws without this mod.
        public static void Uninstall() { if (QebFxBus.Handler == handler) QebFxBus.Handler = null; }

        // Any thread. Every cell overlay goes back to the gameplay mod's own tint, and the bus announces every open
        // Domain, wind-up and shown rim again at its owner's next turn (Replay): the way to hand back one overlay,
        // and to be offered again what was declined or abandoned.
        public static void ReleaseOverlays() { QebFxBus.ReleaseOverlays(); }
        // Called once per rendered frame while this mod is able to draw, whether or not an overlay is open.
        public static void RenewOverlay() { QebFxBus.RenewOverlay(); }

        // Any thread: a new game, a load, the end of a game.
        public static void Forget()
        {
            lock (knownGate) { known.Clear(); recipes.Clear(); }
            zoneSeen = null;
            QcfWatch.Forget();
        }
        // Any thread: the displayed zone is now this one. Everything recorded for another zone is void.
        public static void ZoneIs(string zone)
        {
            if (zone == null || zone == zoneSeen) return;
            zoneSeen = zone;
            QcfDiagnostics.Count(ref QcfDiagnostics.ZoneChanges);
            lock (knownGate)
            {
                List<long> gone = null;
                foreach (KeyValuePair<long, QcfCue> k in known) if (k.Value.Zone != zone) (gone ?? (gone = new List<long>())).Add(k.Key);
                if (gone != null) for (int i = 0; i < gone.Count; i++) known.Remove(gone[i]);
                recipes.Clear();
            }
            // what the watches remembered for another zone
            QcfWatch.ZoneIs(zone);
            QcfDirector.Abandon(delegate (QcfSlot s) { return s.Cue.Zone != zone; }, true);
        }

        // ------------------------------------------------------------------------------ the handler
        // Runs on the thread that raised the event (turn thread, Unity thread or a pool thread). Copies what it
        // needs, asks the director, answers at once. None = the gameplay mod draws its own effect.
        // Reads the payload only: what the player sees comes with the event, no game object is asked.
        // Wrapper: the time spent in this handler (game thread) goes to the slow-work record.
        static QebFxTake OnFx(QebFxEvent e)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            QebFxTake r = Handle(e);
            QcfDiagnostics.Mark("bus " + e.Kind, QcfDiagnostics.MsSince(t0));
            return r;
        }
        static QebFxTake Handle(QebFxEvent e)
        {
            QebFxKind kind = e.Kind;
            // Area previews are not handled: the cell marks of the picker are glyph coded and stay the game's own.
            if (kind == QebFxKind.AreaPreviewFrame || kind == QebFxKind.AreaPreviewClosed) { QcfDiagnostics.PreviewFrames++; return QebFxTake.None; }
            try
            {
                QcfDiagnostics.Count(ref QcfDiagnostics.Received);
                // Closing events are obeyed in every state.
                if (kind == QebFxKind.DomainClosed) { Closed(QcfCue.Key(QcfSustain.Domain, ((QebFxDomainClosed)e).Field, 0)); return QebFxTake.None; }
                if (kind == QebFxKind.UltimateEnded) { Closed(QcfCue.Key(QcfSustain.Windup, ((QebFxUltimateEnded)e).Windup, 0)); return QebFxTake.None; }
                if (kind == QebFxKind.PassiveChanged && !((QebFxPassiveChanged)e).Shown) { QcfDirector.Close(RimKey((QebFxPassiveChanged)e)); return QebFxTake.None; }
                QcfTable table = QcfState.Table;
                if (!QcfState.Ready || table == null) return QebFxTake.None;
                if (!e.ZoneActive || e.Zone == null) { QcfDiagnostics.Count(ref QcfDiagnostics.OffScreen); return QebFxTake.None; }
                ZoneIs(e.Zone);
                // nothing mapped or switched off: decline before anything is copied
                QcfClass simple = Simple(kind); QcfConfig cfg = QcfState.Config;
                if (simple != QcfClass.None && (cfg == null || !table.HasRows(simple) || !cfg.Allows(QcfClasses.Group(simple)))) { QcfDiagnostics.Count(ref QcfDiagnostics.Declined); return QebFxTake.None; }
                QcfCue cue = Build(e, table);
                if (cue == null) return QebFxTake.None;
                Learn(cue);
                // the summon dispersal watch remembers the creature of an announced, visible spawn (read-only, this thread)
                if (kind == QebFxKind.SpawnCreated) QcfWatch.SpawnCreated((QebFxSpawn)e, cue);
                else if (kind == QebFxKind.SpawnExpired) QcfWatch.SpawnExpired((QebFxSpawn)e);
                return QcfDirector.Offer(cue) == QcfAnswer.Taken ? QebFxBus.Offered(kind) : QebFxTake.None;
            }
            catch (Exception x) { QcfDiagnostics.Fault("event " + kind, x); return QebFxTake.None; }
        }

        // The class of an event that opens nothing and moves nothing (None for the others).
        static QcfClass Simple(QebFxKind kind)
        {
            switch (kind)
            {
                case QebFxKind.TechniqueResolved: return QcfClass.Technique;
                case QebFxKind.UltimateFront: return QcfClass.UltimateFront;
                case QebFxKind.PassivePulse: return QcfClass.PassivePulse;
                case QebFxKind.EvolutionCommitted: return QcfClass.Evolution;
                case QebFxKind.StrikeLanded: return QcfClass.Strike;
                case QebFxKind.SpawnCreated: return QcfClass.SpawnIn;
                case QebFxKind.SpawnExpired: return QcfClass.SpawnOut;
                case QebFxKind.InnateWeaponHit: return QcfClass.InnateHit;
                case QebFxKind.InnateWeaponTempered: return QcfClass.Tempered;
                case QebFxKind.Relocated: return QcfClass.Relocated;
                case QebFxKind.WorldChanged: return QcfClass.WorldChanged;
                default: return QcfClass.None;
            }
        }

        static void Closed(long key)
        {
            lock (knownGate) known.Remove(key);
            QcfDirector.Close(key);
        }
        static long RimKey(QebFxPassiveChanged p) { return QcfCue.Key(QcfSustain.Rim, p.Actor, (int)p.Engine); }

        // ------------------------------------------------------------------------------ recipe memory per actor (v0.5.3)
        // A technique damage packet (StrikeLanded, actor = the caster) says nothing about the technique that dealt it.
        // It takes the recipe (Ability, Law, Lineage) of the same actor's most recent technique-like event of the last
        // RecipeTurns game turns in this zone, else the actor's lineage, else nothing (the element). Plain values only;
        // cleared on a zone change, a new game and a load (Forget / ZoneIs); bounded.
        public const int RecipeTurns = 5, RecipeActors = 64;
        sealed class ActorRecipe { public string Ability, Law, Lineage, Zone; public long Turn = -1; public int Seq; public ActorRecipe Copy() { return (ActorRecipe)MemberwiseClone(); } }
        static readonly Dictionary<int, ActorRecipe> recipes = new Dictionary<int, ActorRecipe>();

        static void Learn(QcfCue c)
        {
            if (c.Actor == 0) return;
            switch (c.Class)
            {
                case QcfClass.Technique: case QcfClass.DomainOpen: case QcfClass.DomainBeat: case QcfClass.UltimateWindup: case QcfClass.UltimateFront: case QcfClass.PassivePulse:
                    if (c.Ability == null && c.Law == null) break;
                    lock (knownGate)
                    {
                        ActorRecipe r = Slot(c.Actor);
                        r.Ability = c.Ability; r.Law = c.Law; if (c.Lineage != null) r.Lineage = c.Lineage; r.Zone = c.Zone; r.Turn = c.Turn; r.Seq = c.Seq;
                    }
                    // the cast's own packets were raised before it (same actor, same turn, smaller sequence number)
                    if (c.Class == QcfClass.Technique) QcfDirector.Rebind(c.Actor, c.Turn, c.Seq, c.Ability, c.Law, c.Lineage);
                    break;
                case QcfClass.InnateHit: case QcfClass.Tempered: case QcfClass.PassiveRim:
                    if (c.Lineage == null) break;
                    lock (knownGate) { ActorRecipe r = Slot(c.Actor); r.Lineage = c.Lineage; if (r.Zone == null) r.Zone = c.Zone; }
                    break;
            }
        }
        // v0.5.3 pass 2 (warm-up scope): the lineage key of the player ("kirin", ...; "" none) as the gameplay mod's own
        // natural-weapon code reads it (XRL.World.Parts.QebInnateWeapon.Lineage, public static, a read of the creature's
        // evolution part; already called by the gameplay mod for every natural-weapon effect event). Game thread.
        internal static string PlayerLineage(XRL.World.GameObject player)
        {
            try { return player == null ? null : XRL.World.Parts.QebInnateWeapon.Lineage(player); }
            catch (Exception) { return null; }
        }
        static ActorRecipe Slot(int actor)
        {
            ActorRecipe r;
            if (!recipes.TryGetValue(actor, out r))
            {
                if (recipes.Count >= RecipeActors) recipes.Clear();
                recipes[actor] = r = new ActorRecipe();
            }
            return r;
        }
        // StrikeLanded: inherit from the actor's memory.
        static void InheritRecipe(QcfCue c)
        {
            ActorRecipe r = null;
            lock (knownGate) { if (c.Actor != 0) recipes.TryGetValue(c.Actor, out r); if (r != null) r = r.Copy(); }
            if (r == null || r.Zone != c.Zone) return;
            if (r.Turn >= 0 && c.Turn >= 0 && c.Turn - r.Turn <= RecipeTurns && c.Turn >= r.Turn)
            {
                c.Ability = r.Ability; c.Law = r.Law; c.Lineage = r.Lineage; c.InheritTurn = r.Turn; c.Recipe = "inherit";
                QcfDiagnostics.Count(ref QcfDiagnostics.StrikeInherited);
            }
            else if (r.Lineage != null)
            {
                c.Lineage = r.Lineage; c.Recipe = "actor-lineage";
                QcfDiagnostics.Count(ref QcfDiagnostics.StrikeLineage);
            }
        }
        // Unity main thread, at start-up, before the handler is installed (v0.5.3 warm-up, first-use hitch): one
        // synthetic payload of every kind goes through what a real one goes through (Build, the table's Pick, the
        // recipe and the uniform contract, the mask fill) without being offered, so the code is compiled and the
        // first real event of the game does not pay for it (E2E 2: up to 17 ms at the first bus event). Nothing of it
        // is kept: the records it made are forgotten at the end. Returns the milliseconds spent.
        public static float Rehearse(QcfTable table, QcfConfig cfg)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (table == null || cfg == null) return 0f;
            var cells = new QebFxCell[] { new QebFxCell(40, 12, 0, 0, QebFxCell.Visible), new QebFxCell(41, 12, 0, 0, QebFxCell.Visible), new QebFxCell(41, 13, 1, 0, QebFxCell.Visible) };
            var events = new List<QebFxEvent>
            {
                new QebFxTechnique { Ability = "qeb.rehearsal", Slot = "s", Element = "Heat Cold", Lineage = "x", OriginX = 40, OriginY = 12, AimX = 42, AimY = 12, AimVisible = true, OriginVisible = true, Cells = cells, Struck = cells },
                new QebFxDomainOpened { Field = 1, Ability = "qeb.rehearsal", AnchorX = 40, AnchorY = 12, AnchorVisible = true, Radius = 2, Cells = cells },
                new QebFxDomainBeat { Field = 1, AnchorX = 40, AnchorY = 12, AnchorVisible = true, Struck = cells },
                new QebFxUltimateGathered { Windup = 1, Ability = "qeb.rehearsal", TargetX = 42, TargetY = 12, TargetVisible = true, CenterX = 42, CenterY = 12, Fronts = 2, Cells = cells },
                new QebFxUltimateFront { Windup = 1, Index = 1, Fronts = 2, Last = true, Cells = cells, Struck = cells },
                new QebFxPassivePulse { Ability = "qeb.rehearsal", Struck = cells },
                new QebFxEvolution { Edge = "qeb.rehearsal", Stage = 2 },
                new QebFxStrike { TargetX = 41, TargetY = 12, Visible = true, Type = "Heat" },
                new QebFxSpawn(true) { SpawnKind = "plant", X = 41, Y = 12, Visible = true },
                new QebFxInnateHit { Weapon = "x", DefenderX = 41, DefenderY = 12, Visible = true, Lineage = "x" },
            };
            var rgba = new byte[QebFxMask.Bytes];
            int n = 0;
            foreach (QebFxEvent e in events)
            {
                try
                {
                    e.Zone = "qeb.rehearsal"; e.ZoneActive = true; e.Actor = 1; e.ActorX = 40; e.ActorY = 12; e.ActorVisible = true; e.Turn = 1;
                    QcfCue c = Build(e, table);
                    if (c == null) continue;
                    if (c.Class == QcfClass.Strike) InheritRecipe(c);
                    QcfDirector.Rehearse(c, cfg, table);
                    FillMask(c, rgba);
                    n++;
                }
                catch (Exception x) { QcfDiagnostics.Note("rehearsal " + e.Kind + ": " + x.Message); }
            }
            lock (knownGate) { known.Clear(); recipes.Clear(); }
            QcfDiagnostics.Warm2 = "rehearsal " + n + "/" + events.Count + " kinds " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms";
            return (float)sw.Elapsed.TotalMilliseconds;
        }

        // Test hook (offline tests): the memory size.
        public static int RecipeMemory { get { lock (knownGate) return recipes.Count; } }

        static void Remember(long key, QcfCue cue)
        {
            QcfCue copy = cue.Describe();
            lock (knownGate) { if (known.Count >= KnownMax) known.Clear(); known[key] = copy; }
        }
        static void Inherit(QcfCue cue, long key)
        {
            QcfCue p;
            lock (knownGate) known.TryGetValue(key, out p);
            cue.ParentKey = key;
            cue.TakeFrom(p);
        }

        // ------------------------------------------------------------------------------ event -> cue
        static QcfCue Base(QebFxEvent e, QcfClass c)
        {
            var cue = new QcfCue { Class = c, Seq = e.Seq, Turn = e.Turn, Actor = e.Actor, Zone = e.Zone, ActorX = e.ActorX, ActorY = e.ActorY, ActorSeen = e.ActorVisible, RaisedMS = QcfDirector.NowMS };
            if (e.ActorIsPlayer) cue.Tags |= QcfTag.Player;
            return cue;
        }
        static void Tag(QcfCue cue, bool on, QcfTag t) { if (on) cue.Tags |= t; }
        static string Text(string s) { return string.IsNullOrEmpty(s) ? null : s; }
        // "Heat Cold" -> "Heat".
        static string Element(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            int i = s.IndexOf(' ');
            return i <= 0 ? s : s.Substring(0, i);
        }
        static bool Seen(QebFxCell c) { return (c.Flags & QebFxCell.Visible) != 0; }
        // own: the director will change the flags of these cells later (a sustained effect), so they are copied;
        // the arrays of a payload are never written.
        static void Area(QcfCue cue, QcfTable table, QebFxCell[] cells, int ox, int oy, bool points, bool own)
        {
            if (cells == null || cells.Length == 0 || !table.WantsCells(cue.Class)) return;
            cue.Area = own ? (QebFxCell[])cells.Clone() : cells; cue.AreaOriginX = ox; cue.AreaOriginY = oy; cue.AreaPoints = points;
            for (int i = 0; i < cells.Length && !cue.AnySeen; i++) cue.AnySeen = Seen(cells[i]);
        }
        // The first struck cell the player sees. None in sight: the target stays what it was.
        static void FirstSeen(QebFxCell[] cells, QcfCue c)
        {
            if (cells == null) return;
            for (int i = 0; i < cells.Length; i++) if (Seen(cells[i])) { c.TargetX = cells[i].X; c.TargetY = cells[i].Y; c.TargetSeen = true; return; }
        }
        // The cell of the set nearest to its middle, a seen one when there is any.
        static void Middle(QebFxCell[] cells, QcfCue c)
        {
            if (cells == null || cells.Length == 0) return;
            long sx = 0, sy = 0;
            for (int i = 0; i < cells.Length; i++) { sx += cells[i].X; sy += cells[i].Y; }
            long best = long.MaxValue; int at = -1; bool seen = false;
            for (int i = 0; i < cells.Length; i++)
            {
                long dx = cells[i].X * (long)cells.Length - sx, dy = cells[i].Y * (long)cells.Length - sy, d = dx * dx + dy * dy; bool s = Seen(cells[i]);
                if (at < 0 || (s && !seen) || (s == seen && d < best)) { best = d; at = i; seen = s; }
            }
            c.TargetX = cells[at].X; c.TargetY = cells[at].Y; c.TargetSeen = seen;
        }
        // The struck creatures of a beat the player sees, at most four (x, y pairs): the _Hit0.._Hit3 stamps. Null: none.
        public const int HitMax = 4;
        static int[] Hits(QebFxCell[] cells)
        {
            if (cells == null) return null;
            int[] hits = null; int n = 0;
            for (int i = 0; i < cells.Length && n < HitMax; i++)
            {
                if (!Seen(cells[i])) continue;
                if (hits == null) hits = new int[2 * HitMax];
                hits[2 * n] = cells[i].X; hits[2 * n + 1] = cells[i].Y; n++;
            }
            if (hits != null && n < HitMax) Array.Resize(ref hits, 2 * n);
            return hits;
        }
        static bool SeenAt(QebFxCell[] cells, int x, int y)
        {
            if (cells != null) for (int i = 0; i < cells.Length; i++) if (cells[i].X == x && cells[i].Y == y) return Seen(cells[i]);
            return false;
        }

        static QcfCue Build(QebFxEvent e, QcfTable table)
        {
            switch (e.Kind)
            {
                case QebFxKind.TechniqueResolved:
                {
                    var t = (QebFxTechnique)e; QcfCue c = Base(e, QcfClass.Technique);
                    c.Engine = t.Engine.ToString(); c.Ability = Text(t.Ability); c.Type = Text(t.Type); c.Slot = Text(t.Slot); c.Law = Text(t.Law);
                    c.Lineage = Text(t.Lineage); c.Alignment = Text(t.Alignment); c.Element = Element(t.Element); c.Stage = t.Stage; c.Mastery = t.Mastery;
                    c.OriginX = t.OriginX; c.OriginY = t.OriginY; c.OriginSeen = t.OriginVisible; c.AimX = t.AimX; c.AimY = t.AimY; c.AimSeen = t.AimVisible;
                    FirstSeen(t.Struck, c);
                    Tag(c, t.Enhanced, QcfTag.Enhanced); Tag(c, t.Assisted, QcfTag.Assisted); Tag(c, t.Field != 0, QcfTag.DomainCast); Tag(c, t.Windup != 0, QcfTag.UltimateCast);
                    Area(c, table, t.Cells, t.OriginX >= 0 ? t.OriginX : e.ActorX, t.OriginX >= 0 ? t.OriginY : e.ActorY, false, false);
                    return c;
                }
                case QebFxKind.DomainOpened:
                {
                    var d = (QebFxDomainOpened)e; QcfCue c = Base(e, QcfClass.DomainOpen);
                    c.SustainKey = QcfCue.Key(QcfSustain.Domain, d.Field, 0);
                    c.Engine = d.Engine.ToString(); c.Ability = Text(d.Ability); c.Law = Text(d.Law); c.Lineage = Text(d.Lineage); c.Alignment = Text(d.Alignment);
                    c.Element = Element(d.Element); c.Stage = d.Stage; c.Mastery = d.Mastery; c.Tier = d.Tier; c.Radius = d.Radius;
                    c.AnchorX = d.AnchorX; c.AnchorY = d.AnchorY; c.AnchorSeen = d.AnchorVisible; c.TargetX = d.AnchorX; c.TargetY = d.AnchorY; c.TargetSeen = d.AnchorVisible; c.Facing = d.Facing;
                    Tag(c, d.Enhanced, QcfTag.Enhanced); Tag(c, d.Follow, QcfTag.Follow); Tag(c, d.Pierce, QcfTag.Pierce);
                    Remember(c.SustainKey, c);
                    Area(c, table, d.Cells, d.AnchorX, d.AnchorY, false, true);
                    // announced again while its effect is still running: the cells and what is seen of them are new
                    if (d.Replay) QcfDirector.Moved(c.SustainKey, d.AnchorX, d.AnchorY, c.Area == null ? null : ((QebFxCell[])c.Area).Clone());
                    return c;
                }
                case QebFxKind.DomainBeat:
                {
                    var b = (QebFxDomainBeat)e; QcfCue c = Base(e, QcfClass.DomainBeat);
                    long key = QcfCue.Key(QcfSustain.Domain, b.Field, 0);
                    if (b.Moved)
                    {
                        lock (knownGate) { QcfCue p; if (known.TryGetValue(key, out p)) { p.AnchorX = b.AnchorX; p.AnchorY = b.AnchorY; p.TargetX = b.AnchorX; p.TargetY = b.AnchorY; } }
                        QcfDirector.Moved(key, b.AnchorX, b.AnchorY, table.WantsCells(QcfClass.DomainOpen) && b.Cells != null ? b.Cells.Clone() : null);
                    }
                    c.AnchorX = b.AnchorX; c.AnchorY = b.AnchorY; c.AnchorSeen = b.AnchorVisible; c.Radius = b.Radius; c.TargetX = b.AnchorX; c.TargetY = b.AnchorY; c.TargetSeen = b.AnchorVisible;
                    c.Index = b.Beat; c.Hits = Hits(b.Struck);
                    FirstSeen(b.Struck, c);
                    Tag(c, b.Enhanced, QcfTag.Enhanced); Tag(c, b.Moved, QcfTag.Moved); Tag(c, b.BeatsLeft <= 0, QcfTag.Last);
                    Inherit(c, key);
                    Area(c, table, b.Struck, b.AnchorX, b.AnchorY, true, false);
                    return c;
                }
                case QebFxKind.UltimateGathered:
                {
                    var u = (QebFxUltimateGathered)e; QcfCue c = Base(e, QcfClass.UltimateWindup);
                    c.SustainKey = QcfCue.Key(QcfSustain.Windup, u.Windup, 0);
                    c.Engine = u.Engine.ToString(); c.Ability = Text(u.Ability); c.Law = Text(u.Law); c.Lineage = Text(u.Lineage); c.Alignment = Text(u.Alignment);
                    c.Element = Element(u.Element); c.Fronts = u.Fronts;
                    c.TargetX = u.TargetX; c.TargetY = u.TargetY; c.TargetSeen = u.TargetVisible; c.AimX = u.TargetX; c.AimY = u.TargetY; c.AimSeen = u.TargetVisible;
                    c.AnchorX = u.CenterX; c.AnchorY = u.CenterY; c.AnchorSeen = u.CenterX == u.TargetX && u.CenterY == u.TargetY ? u.TargetVisible : SeenAt(u.Cells, u.CenterX, u.CenterY);
                    Tag(c, u.Assisted, QcfTag.Assisted); Tag(c, u.Enhanced, QcfTag.Enhanced);
                    Remember(c.SustainKey, c);
                    Area(c, table, u.Cells, e.ActorX >= 0 ? e.ActorX : u.CenterX, e.ActorX >= 0 ? e.ActorY : u.CenterY, false, true);
                    if (u.Replay) QcfDirector.Moved(c.SustainKey, c.TargetX, c.TargetY, c.Area == null ? null : ((QebFxCell[])c.Area).Clone());
                    return c;
                }
                case QebFxKind.UltimateFront:
                {
                    var f = (QebFxUltimateFront)e; QcfCue c = Base(e, QcfClass.UltimateFront);
                    c.Fronts = f.Fronts; c.Tier = -1; c.Index = f.Index;
                    Middle(f.Cells, c);
                    Tag(c, f.Last, QcfTag.Last);
                    Inherit(c, QcfCue.Key(QcfSustain.Windup, f.Windup, 0));
                    Area(c, table, f.Cells, e.ActorX >= 0 ? e.ActorX : c.TargetX, e.ActorX >= 0 ? e.ActorY : c.TargetY, false, false);
                    return c;
                }
                case QebFxKind.PassiveChanged:
                {
                    var p = (QebFxPassiveChanged)e; QcfCue c = Base(e, QcfClass.PassiveRim);      // Shown: the hidden case closed above
                    c.SustainKey = RimKey(p);
                    c.Engine = p.Engine.ToString(); c.Ability = Text(p.Ability); c.Law = Text(p.Law); c.Lineage = Text(p.Lineage); c.Alignment = Text(p.Alignment);
                    c.Element = Element(p.Element); c.Radius = p.Radius; c.AnchorX = e.ActorX; c.AnchorY = e.ActorY; c.AnchorSeen = e.ActorVisible;
                    Tag(c, p.Pierce, QcfTag.Pierce);
                    // The body is read here, on the thread that runs the turn, and is handed to the library only.
                    if (e.ActorIsPlayer) { c.Follow = QcfWorld.Player(); Tag(c, c.Follow != null, QcfTag.Follow); }
                    // the owner moved: a rim that is open goes with it (the bus says so at the end of the owner's turn)
                    if (p.Replay) QcfDirector.Moved(c.SustainKey, e.ActorX, e.ActorY, null);
                    return c;
                }
                case QebFxKind.PassivePulse:
                {
                    var p = (QebFxPassivePulse)e; QcfCue c = Base(e, QcfClass.PassivePulse);
                    c.Engine = p.Engine.ToString(); c.Ability = Text(p.Ability); c.Law = Text(p.Law); c.Lineage = Text(p.Lineage); c.Alignment = Text(p.Alignment);
                    c.Element = Element(p.Element); c.AnchorX = e.ActorX; c.AnchorY = e.ActorY; c.AnchorSeen = e.ActorVisible;
                    FirstSeen(p.Struck, c);
                    bool rule = p.Pulse == QebFxPassivePulse.LawRule;
                    Tag(c, rule, QcfTag.LawRule);
                    c.ParentKey = rule ? (p.Field == 0 ? 0 : QcfCue.Key(QcfSustain.Domain, p.Field, 0)) : QcfCue.Key(QcfSustain.Rim, e.Actor, (int)p.Engine);
                    Area(c, table, p.Struck, e.ActorX, e.ActorY, true, false);
                    return c;
                }
                case QebFxKind.EvolutionCommitted:
                {
                    var v = (QebFxEvolution)e; QcfCue c = Base(e, QcfClass.Evolution);
                    c.Ability = Text(v.ToForm); c.Type = Text(v.Edge); c.Law = Text(v.Motifs); c.Alignment = Text(v.Alignment); c.Element = Text(v.Affinity); c.Stage = v.Stage;
                    Tag(c, v.ReducedMotion, QcfTag.Reduced);
                    return c;
                }
                case QebFxKind.StrikeLanded:
                {
                    var s = (QebFxStrike)e; QcfCue c = Base(e, QcfClass.Strike);
                    c.Element = Element(s.Type); c.Type = Text(s.Label); c.TargetX = s.TargetX; c.TargetY = s.TargetY; c.TargetSeen = s.Visible;
                    c.OriginX = e.ActorX; c.OriginY = e.ActorY; c.OriginSeen = e.ActorVisible;
                    Tag(c, s.Killed, QcfTag.Killed); Tag(c, s.TargetIsPlayer, QcfTag.TargetPlayer);
                    InheritRecipe(c);
                    return c;
                }
                case QebFxKind.SpawnCreated: case QebFxKind.SpawnExpired:
                {
                    // An expiry the gameplay mod only noticed afterwards (Lost) has no cell: no row can anchor on it.
                    var s = (QebFxSpawn)e; QcfCue c = Base(e, e.Kind == QebFxKind.SpawnCreated ? QcfClass.SpawnIn : QcfClass.SpawnOut);
                    c.Type = Text(s.SpawnKind); c.Law = Text(s.Group); c.Ability = Text(s.Technique); c.TargetX = s.X; c.TargetY = s.Y; c.TargetSeen = s.Visible;
                    c.OriginX = e.ActorX; c.OriginY = e.ActorY; c.OriginSeen = e.ActorVisible;
                    Tag(c, s.Creature, QcfTag.Creature); Tag(c, s.Silent, QcfTag.Silent);
                    return c;
                }
                case QebFxKind.InnateWeaponHit:
                {
                    var h = (QebFxInnateHit)e; QcfCue c = Base(e, QcfClass.InnateHit);
                    c.Element = Element(h.Element); c.Lineage = Text(h.Lineage); c.Type = Text(h.Weapon); c.Tier = h.Tier;
                    c.TargetX = h.DefenderX; c.TargetY = h.DefenderY; c.TargetSeen = h.Visible; c.OriginX = e.ActorX; c.OriginY = e.ActorY; c.OriginSeen = e.ActorVisible;
                    Tag(c, h.Critical, QcfTag.Critical); Tag(c, h.Killed, QcfTag.Killed);
                    return c;
                }
                case QebFxKind.InnateWeaponTempered:
                {
                    var h = (QebFxInnateTempered)e; QcfCue c = Base(e, QcfClass.Tempered);
                    c.Element = Element(h.Element); c.Lineage = Text(h.Lineage); c.Tier = h.Tier;
                    return c;
                }
                case QebFxKind.Relocated:
                {
                    var r = (QebFxRelocated)e; QcfCue c = Base(e, QcfClass.Relocated);
                    c.Ability = Text(r.Technique); c.OriginX = r.FromX; c.OriginY = r.FromY; c.OriginSeen = r.FromVisible;
                    c.AimX = r.ToX; c.AimY = r.ToY; c.AimSeen = r.ToVisible; c.TargetX = r.ToX; c.TargetY = r.ToY; c.TargetSeen = r.ToVisible;
                    Tag(c, r.Involuntary, QcfTag.Involuntary);
                    if (r.MoverIsPlayer) c.Tags |= QcfTag.Player; else c.Tags &= ~QcfTag.Player;
                    return c;
                }
                case QebFxKind.WorldChanged:
                {
                    var w = (QebFxWorldChanged)e; QcfCue c = Base(e, QcfClass.WorldChanged);
                    c.Element = Element(w.Type); c.TargetX = w.X; c.TargetY = w.Y; c.TargetSeen = w.Visible; c.Tier = w.Magnitude;
                    Tag(c, w.Change == QebFxWorldChanged.Explosion, QcfTag.Explosion); Tag(c, w.Change == QebFxWorldChanged.TerrainDamaged, QcfTag.Terrain);
                    return c;
                }
                default: return null;      // a kind this version does not know
            }
        }

        // ------------------------------------------------------------------------------ sight of a running effect
        // While this mod holds the overlay of a Domain, a wind-up or a rim, the gameplay mod samples on every frame
        // it renders whether the player sees each of its cells (QebFxBus.Sight). Any thread; plain numbers only.

        // 1 seen, 0 not seen, -1 no recent sample (keep what was known).
        public static int Sight(int x, int y)
        {
            int v = QebFxBus.Sight(x, y, SightAgeMS);
            return v < 0 ? -1 : v & QebFxBus.SightSeen;
        }
        // Brings the seen flags of a sustained effect's own cells up to date. True when one changed.
        public static bool Resight(QcfCue cue)
        {
            var cells = cue.Area as QebFxCell[];
            if (cells == null || cue.AreaPoints) return false;
            bool changed = false;
            for (int i = 0; i < cells.Length; i++)
            {
                int v = QebFxBus.Sight(cells[i].X, cells[i].Y, SightAgeMS);
                if (v < 0) continue;
                byte flags = (v & QebFxBus.SightSeen) != 0 ? (byte)(cells[i].Flags | QebFxCell.Visible) : (byte)(cells[i].Flags & ~QebFxCell.Visible);
                if (flags != cells[i].Flags) { cells[i].Flags = flags; changed = true; }
            }
            return changed;
        }

        // ------------------------------------------------------------------------------ cell mask
        static readonly object maskGate = new object();
        static QebFxCell[] seenCells = new QebFxCell[QebFxMask.Width * QebFxMask.Height];
        static readonly byte[] whole = new byte[QebFxMask.Bytes];

        // Fills the 8000 bytes of a _QMask texture from the cells a cue kept. Any thread.
        // Only the cells the player sees are in the mask. The order channel (a) keeps the value it has in the mask
        // of the whole area, so a front does not change pace when a cell comes into sight.
        public static void FillMask(QcfCue cue, byte[] rgba)
        {
            var cells = cue.Area as QebFxCell[];
            if (cells == null) { Array.Clear(rgba, 0, QebFxMask.Bytes); return; }
            lock (maskGate)
            {
                if (seenCells.Length < cells.Length) seenCells = new QebFxCell[cells.Length];
                int n = 0;
                for (int i = 0; i < cells.Length; i++) if (Seen(cells[i])) seenCells[n++] = cells[i];
                if (cue.AreaPoints) { QebFxMask.BuildPoints(seenCells, rgba, n); return; }
                // the cells of a wind-up carry their front index: the fronts follow each other through the order channel
                int fronts = cue.Class == QcfClass.UltimateWindup ? Math.Max(1, cue.Fronts) : 1;
                if (n == cells.Length) { QebFxMask.Build(cells, cue.AreaOriginX, cue.AreaOriginY, rgba, -1, false, fronts, false); return; }
                QebFxMask.Build(seenCells, cue.AreaOriginX, cue.AreaOriginY, rgba, n, false, fronts, false);
                if (n == 0) return;
                QebFxMask.Build(cells, cue.AreaOriginX, cue.AreaOriginY, whole, -1, false, fronts, false);
                for (int i = 0; i < n; i++)
                {
                    int x = seenCells[i].X, y = seenCells[i].Y;
                    if (x < 0 || y < 0 || x >= QebFxMask.Width || y >= QebFxMask.Height) continue;
                    int o = ((QebFxMask.Height - 1 - y) * QebFxMask.Width + x) * 4 + 3;
                    rgba[o] = whole[o];
                }
            }
        }

        // The mask of a passive rim: the rim cells the gameplay mod sampled as seen, around (cx, cy). The bus sends
        // no cells for a rim. False (rgba untouched) when there is no recent sample at all (the last mask stays)
        // or when the cells are those of `sum` already.
        public static bool FillRimMask(int cx, int cy, int radius, byte[] rgba, ref int sum)
        {
            const int want = QebFxBus.SightSeen | QebFxBus.SightRim;
            lock (maskGate)
            {
                int n = 0, fresh = 0, reach = Math.Max(1, radius) + 2, h = 17;
                for (int y = Math.Max(0, cy - reach); y <= Math.Min(QebFxMask.Height - 1, cy + reach); y++)
                    for (int x = Math.Max(0, cx - reach); x <= Math.Min(QebFxMask.Width - 1, cx + reach); x++)
                    {
                        int v = QebFxBus.Sight(x, y, SightAgeMS);
                        if (v < 0) continue;
                        fresh++;
                        if ((v & want) != want) continue;
                        seenCells[n++] = new QebFxCell(x, y, QebFxMask.Body, 0, QebFxCell.Visible);
                        h = unchecked(h * 31 + y * QebFxMask.Width + x + 1);
                    }
                if (fresh == 0 || h == sum) return false;
                sum = h;
                QebFxMask.BuildPlain(seenCells, cx, cy, rgba, n);
                return true;
            }
        }
    }
}
