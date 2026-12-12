using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using XRL;
using XRL.World;
using XRL.World.AI.GoalHandlers;
using QudEvolutionBenchmark;

// v0.5.3 renderer-side watches, run once per player turn on the thread that runs the turn (XRLCore's begin-player-turn
// callback, QcfLifetime). Both only READ the game:
//   * status indicators: the visible creatures of the active zone that carry a status effect of the gameplay mod with
//     an indicator style (StStyle > 0 in RecipeFx.xml) get a sustained _QebStatus that follows them;
//   * summon dispersal (SE-9 of docs/v052): a creature announced by SpawnCreated that disappears without its
//     SpawnExpired (a passive spawn ends when its owner's turn passes, the gameplay mod does not announce it) gets
//     a SpawnOut at the last cell where the player saw it.
// What is read, and why it changes nothing (decompiled game 2.0.x):
//   Zone.Map / Zone.GetVisibility(x, y) (arrays), Cell.Objects (a list field), GameObject._Effects (the field; the
//   Effects property would create a rack), Effect.GetType().Name, GameObject.Blueprint (field), GameObject.IsValid()
//   (Physics != null and the graveyard flag), GameObject.CurrentCell (Physics.CurrentCell), Brain.Goals.Items and
//   Kill._Target (fields; Brain.Target and Kill.Target are NOT used: Kill.Target validates and may clear its field).
//   GameObject._BaseID (the field; the BaseID getter assigns an id and is NOT used) and Blueprint tell a remembered summon
//   from another object the game's pool reused (GameObject.Pool / GameObject.Get).
//   No ID property (those assign ids), no event, no random number, no write. Object references are kept only in
//   this mod's memory, bounded, and dropped on a zone change, a new game and a load.
namespace QebCelestialFx
{
    public static class QcfWatch
    {
        sealed class RefEq : IEqualityComparer<GameObject>
        {
            public bool Equals(GameObject a, GameObject b) { return ReferenceEquals(a, b); }
            public int GetHashCode(GameObject o) { return RuntimeHelpers.GetHashCode(o); }
        }
        sealed class Shown { public long Key; public string Effect, Zone; }
        sealed class Spawned
        {
            public int Spawn, Tries, BaseId; public GameObject Body; public string Blueprint, Zone; public int X, Y; public QcfCue Cue;
        }
        public struct StatusPick { public GameObject Body; public string Effect; public int Style, Count, X, Y, Distance; public bool Player, Hostile; }

        public const int SpawnMax = 32, IdMax = 512, MaxStatus = 6;
        static readonly object gate = new object();
        static readonly Dictionary<GameObject, int> ids = new Dictionary<GameObject, int>(new RefEq());
        static readonly Dictionary<GameObject, Shown> shown = new Dictionary<GameObject, Shown>(new RefEq());
        static readonly List<Spawned> spawns = new List<Spawned>();
        static int nextId = 1;

        // Any thread: a zone change, a new game, a load. The indicators this watch opened are closed (the director also
        // drops the slots of another zone itself); nothing it remembered is kept.
        public static void Forget()
        {
            List<long> keys = null;
            lock (gate)
            {
                foreach (Shown s in shown.Values) (keys ?? (keys = new List<long>())).Add(s.Key);
                shown.Clear(); spawns.Clear(); ids.Clear();
            }
            if (keys != null) for (int i = 0; i < keys.Count; i++) QcfDirector.Close(keys[i]);
        }
        // Any thread: the displayed zone is now this one; what was remembered for another zone is closed and dropped.
        public static void ZoneIs(string zone)
        {
            List<long> keys = null;
            lock (gate)
            {
                List<GameObject> gone = null;
                foreach (KeyValuePair<GameObject, Shown> k in shown) if (k.Value.Zone != zone) (gone ?? (gone = new List<GameObject>())).Add(k.Key);
                if (gone != null) foreach (GameObject o in gone) { (keys ?? (keys = new List<long>())).Add(shown[o].Key); shown.Remove(o); }
                for (int i = spawns.Count - 1; i >= 0; i--) if (spawns[i].Zone != zone) spawns.RemoveAt(i);
                if (shown.Count == 0) ids.Clear();
            }
            if (keys != null) for (int i = 0; i < keys.Count; i++) QcfDirector.Close(keys[i]);
        }
        public static int ShownCount { get { lock (gate) return shown.Count; } }
        public static int SpawnCount { get { lock (gate) return spawns.Count; } }
        public static string Describe()
        {
            lock (gate)
            {
                var b = new System.Text.StringBuilder();
                b.Append("statuses shown=" + shown.Count);
                foreach (KeyValuePair<GameObject, Shown> k in shown) b.Append(" [" + (k.Key == null ? "?" : k.Key.Blueprint) + ":" + k.Value.Effect + "]");
                b.Append("; spawns tracked=" + spawns.Count);
                foreach (Spawned s in spawns) b.Append(" [#" + s.Spawn + " " + s.Blueprint + (s.Body == null ? " unresolved" : " at " + s.X + "," + s.Y) + "]");
                return b.ToString();
            }
        }

        // ------------------------------------------------------------------------------ once per player turn
        public static void Turn()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                Zone zone = The.ActiveZone;
                GameObject player = The.Player;
                QcfDirector.PlayerLineage(QcfBusAdapter.PlayerLineage(player));
                Statuses(zone, player);
                Spawns(zone);
            }
            catch (Exception x) { QcfDiagnostics.Fault("watch", x); }
            float ms = QcfDiagnostics.MsSince(t0);
            int ms100 = (int)(ms * 100f);
            if (ms100 > QcfDiagnostics.WatchMs100) QcfDiagnostics.WatchMs100 = ms100;
            QcfDiagnostics.Mark("watch", ms);
        }

        // ------------------------------------------------------------------------------ status indicators
        internal static void Statuses(Zone zone, GameObject player)
        {
            QcfConfig cfg = QcfState.Config; QcfTable table = QcfState.Table;
            bool on = QcfState.Ready && cfg != null && table != null && cfg.Allows(QcfGroup.Statuses) && table.Drawable(QcfClass.Status) && zone != null && player != null;
            if (!on) { CloseAll(); return; }
            QcfDiagnostics.Count(ref QcfDiagnostics.StatusScans);
            List<StatusPick> picks = Select(zone, player, table, Math.Min(MaxStatus, cfg.StatusCap));
            string zoneId = zone.ZoneID;
            lock (gate)
            {
                // stop what is no longer chosen (status ended, creature dead or out of sight, others nearer)
                List<GameObject> gone = null, dropped = null;
                foreach (KeyValuePair<GameObject, Shown> k in shown)
                {
                    bool keep = false;
                    for (int i = 0; i < picks.Count; i++) if (ReferenceEquals(picks[i].Body, k.Key) && picks[i].Effect == k.Value.Effect) { keep = true; break; }
                    if (!keep) (gone ?? (gone = new List<GameObject>())).Add(k.Key);
                    // still chosen, but the director no longer holds its effect (mode or master switch turned off and on,
                    // a failed start, the per-frame follow guard): forgotten here so that it is offered again below
                    else if (!QcfDirector.Holds(k.Value.Key)) (dropped ?? (dropped = new List<GameObject>())).Add(k.Key);
                }
                if (gone != null)
                    for (int i = 0; i < gone.Count; i++) { QcfDirector.Close(shown[gone[i]].Key); shown.Remove(gone[i]); QcfDiagnostics.Count(ref QcfDiagnostics.StatusClosed); }
                if (dropped != null)
                    for (int i = 0; i < dropped.Count; i++) shown.Remove(dropped[i]);
                if (ids.Count > IdMax) { ids.Clear(); foreach (GameObject o in shown.Keys) ids[o] = nextId++; }
            }
            for (int i = 0; i < picks.Count; i++)
            {
                StatusPick p = picks[i];
                long key;
                lock (gate)
                {
                    if (shown.ContainsKey(p.Body)) continue;
                    int id;
                    if (!ids.TryGetValue(p.Body, out id)) { id = nextId++; if (nextId > 0xFFFFFF) nextId = 1; ids[p.Body] = id; }
                    key = QcfCue.Key(QcfSustain.Status, id, 0);
                }
                QcfCue c = Cue(p, zoneId, key);
                QcfAnswer a = QcfDirector.Offer(c);
                if (a == QcfAnswer.NotTaken) continue;
                lock (gate) shown[p.Body] = new Shown { Key = key, Effect = p.Effect, Zone = zoneId };
                QcfDiagnostics.Count(ref QcfDiagnostics.StatusShown);
            }
        }

        static QcfCue Cue(StatusPick p, string zoneId, long key)
        {
            var c = new QcfCue
            {
                Class = QcfClass.Status, Type = p.Effect, Zone = zoneId, SustainKey = key, RaisedMS = QcfDirector.NowMS, Index = p.Count,
                ActorX = p.X, ActorY = p.Y, ActorSeen = true, AnchorX = p.X, AnchorY = p.Y, AnchorSeen = true, TargetX = p.X, TargetY = p.Y, TargetSeen = true,
                Follow = p.Body, Recipe = "status"
            };
            c.Tags |= QcfTag.Follow;
            if (p.Player) c.Tags |= QcfTag.Player;
            if (p.Hostile) c.Tags |= QcfTag.Hostile;
            return c;
        }

        static void CloseAll()
        {
            lock (gate)
            {
                if (shown.Count == 0) return;
                foreach (Shown s in shown.Values) { QcfDirector.Close(s.Key); QcfDiagnostics.Count(ref QcfDiagnostics.StatusClosed); }
                shown.Clear();
            }
        }

        // The creatures to mark, best first: the player, then creatures whose brain targets the player, then the
        // nearest (Chebyshev distance to the player), then by cell for a stable order. Public for the offline test.
        public static List<StatusPick> Select(Zone zone, GameObject player, QcfTable table, int cap)
        {
            var all = new List<StatusPick>();
            Cell pc = player == null ? null : player.CurrentCell;
            int px = pc == null ? 40 : pc.X, py = pc == null ? 12 : pc.Y;
            int w = Math.Min(zone.Width, zone.Map == null ? 0 : zone.Map.Length);
            for (int x = 0; x < w; x++)
            {
                Cell[] column = zone.Map[x];
                if (column == null) continue;
                for (int y = 0; y < zone.Height && y < column.Length; y++)
                {
                    if (!zone.GetVisibility(x, y)) continue;
                    Cell cell = column[y];
                    if (cell == null || cell.Objects == null) continue;
                    for (int i = 0; i < cell.Objects.Count; i++)
                    {
                        GameObject o = cell.Objects[i];
                        StatusPick p;
                        if (o == null || !Marked(o, table, out p)) continue;
                        p.Body = o; p.X = x; p.Y = y; p.Player = ReferenceEquals(o, player);
                        p.Hostile = !p.Player && Targets(o, player);
                        p.Distance = Math.Max(Math.Abs(x - px), Math.Abs(y - py));
                        all.Add(p);
                    }
                }
            }
            all.Sort(Order);
            if (all.Count > cap) all.RemoveRange(cap, all.Count - cap);
            return all;
        }
        public static int Order(StatusPick a, StatusPick b)
        {
            if (a.Player != b.Player) return a.Player ? -1 : 1;
            if (a.Hostile != b.Hostile) return a.Hostile ? -1 : 1;
            if (a.Distance != b.Distance) return a.Distance.CompareTo(b.Distance);
            if (a.Y != b.Y) return a.Y.CompareTo(b.Y);
            return a.X.CompareTo(b.X);
        }

        // The first status of the object (rack order) whose class has an indicator style; Count = how many it has.
        static bool Marked(GameObject o, QcfTable table, out StatusPick p)
        {
            p = new StatusPick();
            EffectRack rack = o._Effects;
            if (rack == null || rack.Count == 0) return false;
            for (int i = 0; i < rack.Count; i++)
            {
                Effect e = rack[i];
                if (e == null) continue;
                string name = e.GetType().Name;
                int style = (int)table.Id("StStyle", name, 0f);
                if (style <= 0) continue;
                if (p.Count == 0) { p.Effect = name; p.Style = style; }
                p.Count++;
            }
            return p.Count > 0;
        }

        // The creature's brain has a Kill goal on the player (fields only).
        static bool Targets(GameObject o, GameObject player)
        {
            if (player == null) return false;
            XRL.World.Parts.Brain b = o.Brain;
#if VERSION_1_0
            if (b == null || b.Goals == null || b.Goals.Items == null) return false;
            List<XRL.World.AI.GoalHandler> items = b.Goals.Items;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var k = items[i] as Kill;
                if (k != null && ReferenceEquals(k._Target, player)) return true;
            }
            return false;
#else
            // v0.6.1.5 (game 2.0.213): Brain.Goals is an XRL.World.AI.GoalStack (a Container<GoalHandler>: public Count
            // and indexer; Items is now the stack itself), no longer a List<GoalHandler>.
            if (b == null || b.Goals == null) return false;
            XRL.World.AI.GoalStack items = b.Goals;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var k = items[i] as Kill;
                if (k != null && ReferenceEquals(k._Target, player)) return true;
            }
            return false;
#endif
        }

        // ------------------------------------------------------------------------------ summon dispersal
        // The bus thread, from the adapter, for a SpawnCreated it built a cue for. Remembers an announced, visible,
        // not silent creature spawn of the active zone with its body (found at its cell by blueprint).
        public static void SpawnCreated(QebFxSpawn s, QcfCue cue)
        {
            try { Track(s, cue, The.ActiveZone); }
            catch (Exception x) { QcfDiagnostics.Fault("spawn watch", x); }
        }
        internal static void Track(QebFxSpawn s, QcfCue cue, Zone zone)
        {
            try
            {
                if (s == null || cue == null || !s.Visible || s.Silent || s.X < 0 || s.Y < 0 || !s.ZoneActive || string.IsNullOrEmpty(s.Blueprint)) return;
                if (zone == null || zone.ZoneID != s.Zone) return;
                GameObject body = Find(zone, s.X, s.Y, s.Blueprint);
                QcfCue template = cue.Describe();
                lock (gate)
                {
                    for (int i = spawns.Count - 1; i >= 0; i--) if (spawns[i].Spawn == s.Spawn) spawns.RemoveAt(i);
                    if (spawns.Count >= SpawnMax) spawns.RemoveAt(0);
                    spawns.Add(new Spawned { Spawn = s.Spawn, Body = body, BaseId = body == null ? 0 : body._BaseID, Blueprint = s.Blueprint, Zone = s.Zone, X = s.X, Y = s.Y, Cue = template });
                }
                QcfDiagnostics.Count(ref QcfDiagnostics.SpawnsTracked);
            }
            catch (Exception x) { QcfDiagnostics.Fault("spawn watch", x); }
        }
        // Its SpawnExpired came: the gameplay mod announced the end itself.
        public static void SpawnExpired(QebFxSpawn s)
        {
            if (s == null) return;
            lock (gate) for (int i = spawns.Count - 1; i >= 0; i--) if (spawns[i].Spawn == s.Spawn) spawns.RemoveAt(i);
        }

        static GameObject Find(Zone zone, int x, int y, string blueprint)
        {
            Cell cell = zone.GetCell(x, y);
            if (cell == null || cell.Objects == null) return null;
            for (int i = cell.Objects.Count - 1; i >= 0; i--)
            {
                GameObject o = cell.Objects[i];
                if (o != null && o.Blueprint == blueprint) return o;
            }
            return null;
        }

        internal static void Spawns(Zone zone)
        {
            List<QcfCue> out_ = null;
            lock (gate)
            {
                if (spawns.Count == 0) return;
                string zoneId = zone == null ? null : zone.ZoneID;
                for (int i = spawns.Count - 1; i >= 0; i--)
                {
                    Spawned s = spawns[i];
                    if (zone == null || s.Zone != zoneId) { spawns.RemoveAt(i); continue; }
                    if (s.Body == null)
                    {
                        // created before it was placed: one more look at its cell, then forgotten
                        s.Body = Find(zone, s.X, s.Y, s.Blueprint);
                        if (s.Body != null) s.BaseId = s.Body._BaseID;
                        if (s.Body == null && ++s.Tries > 1) { spawns.RemoveAt(i); QcfDiagnostics.Count(ref QcfDiagnostics.SpawnsUntracked); }
                        continue;
                    }
                    // The game pools dead objects (Graveyard.ReleaseObjects -> GameObject.Pool, reused by GameObject.Get): a
                    // reference kept across turns may now be another object. Same blueprint and, once the game gave it one,
                    // the same _BaseID (the field, never the BaseID getter, which assigns): else the summon is gone.
                    bool same = s.Body.Blueprint == s.Blueprint && (s.BaseId == 0 || s.Body._BaseID == s.BaseId);
                    Cell c = same && s.Body.IsValid() ? s.Body.CurrentCell : null;
                    if (c != null && ReferenceEquals(c.ParentZone, zone))
                    {
                        if (zone.GetVisibility(c.X, c.Y)) { s.X = c.X; s.Y = c.Y; }
                        continue;
                    }
                    // gone without its SpawnExpired: disperse at the last cell where it was seen, if that cell is seen now
                    spawns.RemoveAt(i);
                    QcfCue d = s.Cue.Describe();
                    d.Class = QcfClass.SpawnOut; d.TargetX = s.X; d.TargetY = s.Y; d.TargetSeen = zone.GetVisibility(s.X, s.Y);
                    d.Seq = 0; d.RaisedMS = QcfDirector.NowMS; d.Recipe = "dispersal"; d.Turn = -1;
                    if (d.TargetSeen) (out_ ?? (out_ = new List<QcfCue>())).Add(d);
                }
            }
            if (out_ == null) return;
            QcfConfig cfg = QcfState.Config; QcfTable table = QcfState.Table;
            for (int i = 0; i < out_.Count; i++)
            {
                if (cfg == null || table == null || !table.HasRows(QcfClass.SpawnOut) || !cfg.Allows(QcfClasses.Group(QcfClass.SpawnOut))) continue;
                QcfDiagnostics.Count(ref QcfDiagnostics.Dispersals);
                QcfDirector.Offer(out_[i]);
            }
        }
    }
}
