using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Effects;

// v0.3.0 Apex cultivation: shared catalog records, bounded geometry and native
// combat adjudication. All tuning comes from EvolutionCatalog.xml; this file owns
// no world state. Every effect resolves through native damage, resistance, movement
// and effect application.
// v0.5.0 (K2, ARCHITECTURE 2.3/2.5, DL-05/DL-07): Domain territory is a disc centred on the caster
// (QebDomain); the old primitives/lineage geometries are internal role patterns inside it; Safe escape
// cells are gone (Safe is a legacy value mapped to Body). Targeting goes through QebWorld.Affects(policy),
// creatures are found by Brain (not the Combat part), and every Domain packet passes one per-caster
// QebDomainLedger so passive and active Domains never double-hit a target in the same beat.
namespace QudEvolutionBenchmark
{
    public sealed class ApexTechnique
    {
        public string Id, Name, Slot, Owner, Damage, Icon, Type;
        public int Unlock, Energy, SoloCap, FieldCap, FieldCells;
        public int[] Cooldown, Low, High, Caps, Beats, CellCap, Pool;
        // v0.5.0 world policy (catalog Policy/Terrain on the ability row, defaults from QebDomain). Element is
        // the resolved damage type (Damage, else the lineage element) used by Domain base packets and terrain.
        public QebPolicy Policy; public int Terrain; public string Element;
        static int Pick(int[] values, int index) { return values == null || values.Length == 0 ? 0 : values[Math.Max(0, Math.Min(values.Length - 1, index))]; }
        // Signature/support arrays are indexed by form rank 1..5; Domain arrays by tier 3..5.
        public int ByStage(int[] values, int stage) { return Pick(values, stage - 1); }
        public int ByTier(int[] values, int tier) { return Pick(values, tier - 3); }
        public int CooldownAt(int stage) { return Slot == "d" ? ByTier(Cooldown, stage) : Cooldown[0]; }
    }

    public sealed class ApexLineage
    {
        public string Key, OrganId, OrganClass, OrganName, Branch, Command0, Command1, Command2, Command3, PassiveCommand;
        public bool Pierce, Follow;   // Domain profile: creature effects through walls; disc follows the caster
        public ApexTechnique[] Techniques = new ApexTechnique[4];
        public ApexTechnique Signature { get { return Techniques[0]; } }
        public ApexTechnique Support { get { return Techniques[1]; } }
        public ApexTechnique Domain { get { return Techniques[2]; } }
        public ApexTechnique Ultimate { get { return Techniques[3]; } }
        public string Command(int slot) { return slot == 0 ? Command0 : slot == 1 ? Command1 : slot == 2 ? Command2 : Command3; }
    }

    public static class QebApexData
    {
        static Dictionary<string, ApexLineage> lineages;
        static readonly string[] Slots = { "s", "p", "d", "u" };
        static int[] Ints(XmlElement e, string name)
        {
            string raw = e.GetAttribute(name);
            return raw == "" ? new int[0] : raw.Split(',').Select(s => int.Parse(s.Trim())).ToArray();
        }
        static readonly Dictionary<string, string> element = new Dictionary<string, string>
        { { "slime", "Acid" }, { "goblin", "Mental" }, { "kobold", "Heat" }, { "skeleton", "Mental" }, { "snake", "Physical" }, { "water", "Physical" },
          { "wind", "Physical" }, { "fire", "Heat" }, { "earth", "Physical" }, { "ice", "Cold" }, { "gravity", "Physical" } };
        public static IEnumerable<ApexLineage> All { get { Load(); return lineages.Values; } }
        public static ApexLineage Lineage(string key) { Load(); ApexLineage l; return key != null && lineages.TryGetValue(key, out l) ? l : null; }
        static void Load()
        {
            if (lineages != null) return;
            var map = new Dictionary<string, ApexLineage>();
            var doc = QebXml.Evolution;
            var abilities = new Dictionary<string, XmlElement>();
            foreach (XmlElement a in doc.SelectNodes("/qebEvolution/abilities/ability")) abilities[a.GetAttribute("Id")] = a;
            foreach (XmlElement m in doc.SelectNodes("/qebEvolution/mutations/mutation"))
            {
                if (m.GetAttribute("Kind") != "cultivation") continue;
                var l = new ApexLineage { Key = m.GetAttribute("Lineage"), OrganId = m.GetAttribute("Id"), OrganClass = m.GetAttribute("Class"), OrganName = m.GetAttribute("Name") };
                var ids = m.GetAttribute("Techniques").Split(',');
                if (ids.Length != 4) throw new InvalidOperationException("Cultivation organ needs four techniques: " + l.OrganId);
                string fallback; if (!element.TryGetValue(l.Key, out fallback)) fallback = "Physical";
                for (int i = 0; i < 4; i++)
                {
                    XmlElement a;
                    if (!abilities.TryGetValue(ids[i], out a) || a.GetAttribute("Owner") != l.OrganId || a.GetAttribute("Slot") != Slots[i])
                        throw new InvalidOperationException("Cultivation technique ownership mismatch: " + ids[i]);
                    var t = l.Techniques[i] = new ApexTechnique
                    {
                        Id = ids[i], Name = a.GetAttribute("Name"), Slot = Slots[i], Owner = l.OrganId, Type = a.GetAttribute("Type"),
                        Damage = a.GetAttribute("Damage"), Icon = a.GetAttribute("Icon"), Unlock = QebXml.Int(a, "Unlock"),
                        Energy = QebXml.Int(a, "Energy"), Cooldown = Ints(a, "Cooldown"), Low = Ints(a, "Low"), High = Ints(a, "High"),
                        Caps = Ints(a, "Caps"), Beats = Ints(a, "Beats"), CellCap = Ints(a, "CellCap"), Pool = Ints(a, "Pool"),
                        SoloCap = QebXml.Int(a, "SoloCap", 0),
                        FieldCap = QebXml.Int(a, "FieldCap", 0),
                        FieldCells = QebXml.Int(a, "FieldCells", 0)
                    };
                    if (t.Cooldown.Length == 0 || t.Energy <= 0) throw new InvalidOperationException("Technique cost missing: " + ids[i]);
                    string type = t.Damage != "" ? t.Damage : fallback;
                    t.Element = type;
                    t.Policy = QebDomain.ReadPolicy(a, "Policy", QebDomain.ReadPolicy(i >= 2 ? m : null, "Policy", QebDomain.DefaultPolicy(i, type)));
                    t.Terrain = QebDomain.ReadInt(a, "Terrain", QebDomain.ReadInt(i >= 2 ? m : null, "Terrain", QebDomain.DefaultTerrain(i, type)));
                }
                if (l.Techniques.Select(t => t.Unlock).ToArray().SequenceEqual(new[] { 1, 2, 3, 5 }) == false) throw new InvalidOperationException("Unexpected technique unlock ladder: " + l.OrganId);
                l.Pierce = QebDomain.ReadFlag(m, "Pierce", QebDomain.DefaultPierce(l.Key, l.Domain.Damage));
                l.Follow = QebDomain.ReadFollow(m, QebDomain.DefaultFollow(l.Key));
                // Native command strings cached once (R8 H13): no per-event string building.
                for (int i = 0; i < 4; i++)
                {
                    string cmd = "qeb.cmd.apex." + ids[i].Split('.')[2] + "." + Slots[i];
                    if (i == 0) l.Command0 = cmd; else if (i == 1) l.Command1 = cmd; else if (i == 2) l.Command2 = cmd; else l.Command3 = cmd;
                }
                l.PassiveCommand = ApexModes.PassiveCommand(l.Key);
                map.Add(l.Key, l);
            }
            foreach (XmlElement p in doc.SelectNodes("/qebEvolution/forms/form"))
            {
                string id = p.GetAttribute("Path"), key = id.Split('.').Length == 4 && id.EndsWith(".apex", StringComparison.Ordinal) ? id.Split('.')[2] : null;
                ApexLineage l;
                if (key != null && map.TryGetValue(key, out l) && l.Branch == null) l.Branch = id;
            }
            if (map.Values.Any(l => l.Branch == null)) throw new InvalidOperationException("Cultivation organ without an Apex branch.");
            lineages = map;
        }
    }

    // A capped, ordered and deduplicated cell set with role tags.
    // Legacy shapes (signatures, ultimates, auras built with Disk/Ray/Cone) keep only non-solid, LOS-clear
    // cells. Territory shapes (Domain discs) admit solid cells inside the disc; creature effects then ask
    // Sees(cell): line of sight from Center unless Pierce. Terrain uses the same test for visible faces.
    public sealed class ApexShape
    {
        // Pattern roles Main/Second/Node/Cross; Body is the base role every other disc cell carries.
        // Safe (3) is a legacy value: nothing assigns it since v0.5.0 and Add maps it to Body (DL-07).
        public const byte Main = 1, Second = 2, Safe = 3, Node = 4, Cross = 5, Body = 6;
        public const int AnyRole = 0x7E, PatternRoles = (1 << Main) | (1 << Second) | (1 << Node) | (1 << Cross);
        public static int Bit(byte role) { return 1 << role; }
        public readonly Zone Zone;
        public int Cap;
        public readonly List<Cell> Cells;
        public readonly Dictionary<Cell, byte> Roles;
        public int Clipped;
        public bool Territory, Pierce;
        public Cell Center; public int Radius;
        public ApexShape Joined;   // the ground of a Domain drawn into an ultimate: part of a second circle
        Dictionary<Cell, bool> sight;
        // v0.5.0 (K3, DL-08): optional per-cell rejection sink for the AoE preview (QebAreaPicker). Recording is
        // raised only around a preview Build, so resolution shapes keep Rejected == null and pay one null test.
        // Recording never changes which cells Add accepts: rejected cells are only remembered with a reason.
        public const byte RejSolid = 1, RejSight = 2, RejBehind = 3, RejCap = 4;
        public static bool Recording;
        public Dictionary<Cell, byte> Rejected;
        public ApexShape(Zone zone, int cap)
        {
            Zone = zone; Cap = Math.Max(1, cap);
            Cells = new List<Cell>(Math.Min(Cap, 256)); Roles = new Dictionary<Cell, byte>(Math.Min(Cap, 256));
            if (Recording) Rejected = new Dictionary<Cell, byte>(64);
        }
        // First reason wins; cells that are (or later become) members are ignored by the classifier.
        public void Reject(Cell c, byte reason)
        {
            if (Rejected == null || c == null || c.ParentZone != Zone || Roles.ContainsKey(c) || Rejected.ContainsKey(c)) return;
            Rejected[c] = reason;
        }
        // An empty Domain territory: callers add pattern roles, then QebDomain.Fill gives every other disc cell Body.
        public static ApexShape Disc(Cell center, int radius, bool pierce)
        {
            var s = new ApexShape(center.ParentZone, QebDomain.DiscArea(radius) + 8) { Territory = true, Pierce = pierce, Center = center, Radius = radius };
            return s;
        }
        // Reuse for a moved centre (caster-following discs, passive auras): no allocation once warm.
        public void Reset(Cell center, int radius)
        {
            Cells.Clear(); Roles.Clear(); if (sight != null) sight.Clear(); if (Rejected != null) Rejected.Clear(); Clipped = 0; Center = center; Radius = radius;
            Cap = Math.Max(Cap, QebDomain.DiscArea(radius) + 8);
        }
        public bool Contains(Cell c) { return c != null && Roles.ContainsKey(c); }
        public byte Role(Cell c) { byte r; return c != null && Roles.TryGetValue(c, out r) ? r : (byte)0; }
        public bool Is(Cell c, int mask) { byte r = Role(c); return r != 0 && (mask & (1 << r)) != 0; }
        public bool Add(int x, int y, byte role) { return Add(ApexGeo.At(Zone, x, y), role); }
        public bool Add(Cell c, byte role)
        {
            if (c == null || c.ParentZone != Zone) return false;
            if (Territory) { if (Center != null && !QebDomain.InDisc(c.X - Center.X, c.Y - Center.Y, Radius) && (Joined == null || !Joined.Contains(c))) return false; }
            else if (c.IsSolid()) { Reject(c, RejSolid); return false; }
            if (role == Safe) role = Body;
            byte old;
            if (Roles.TryGetValue(c, out old))
            {
                if (role == old || role == Body) return true;
                if (old == Body || role == Cross) Roles[c] = role;
                else if (role != Node && old != Node) Roles[c] = Cross;
                return true;
            }
            if (Cells.Count >= Cap) { Clipped++; Reject(c, RejCap); return false; }
            Cells.Add(c); Roles[c] = role; return true;
        }
        public void Remove(Cell c) { if (c != null && Roles.Remove(c)) { Cells.Remove(c); if (sight != null) sight.Remove(c); } }
        // Legacy enumerator (tests, cast-time callers). Hot paths use Collect / Is.
        public IEnumerable<Cell> WithRole(byte role) { for (int i = 0; i < Cells.Count; i++) if (Roles[Cells[i]] == role) yield return Cells[i]; }
        public int Collect(int mask, List<Cell> into)
        {
            into.Clear();
            for (int i = 0; i < Cells.Count; i++) if ((mask & (1 << Roles[Cells[i]])) != 0) into.Add(Cells[i]);
            return into.Count;
        }
        // Creature/terrain visibility from the centre. Legacy shapes are LOS-clear by construction.
        public bool Sees(Cell c)
        {
            if (c == null || !Roles.ContainsKey(c)) return false;
            if (!Territory || Pierce || Center == null || c == Center) return true;
            bool v;
            if (sight == null) sight = new Dictionary<Cell, bool>(Math.Min(Cap, 512));
            else if (sight.TryGetValue(c, out v)) return v;
            v = QebDomain.InDisc(c.X - Center.X, c.Y - Center.Y, Radius) && ApexGeo.Reach(Center, c) || Joined != null && Joined.Sees(c); sight[c] = v; return v;
        }
    }

    public static class ApexGeo
    {
        public static Cell At(Zone z, int x, int y) { return z == null || x < 0 || y < 0 || x >= z.Width || y >= z.Height ? null : z.GetCell(x, y); }
        public static double Angle(Cell from, Cell to) { return Math.Atan2(to.Y - from.Y, to.X - from.X); }
        public static int Dist(Cell a, Cell b) { return Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)); }
        public static string Direction(int dx, int dy)
        {
            dx = Math.Sign(dx); dy = Math.Sign(dy);
            if (dx == 0 && dy == 0) return null;
            return (dy < 0 ? "N" : dy > 0 ? "S" : "") + (dx < 0 ? "W" : dx > 0 ? "E" : "");
        }
        // Clear straight path through non-solid cells (endpoints may hold creatures).
        public static bool Clear(Cell from, Cell to)
        {
            if (from == null || to == null || from.ParentZone != to.ParentZone) return false;
            int x = from.X, y = from.Y, dx = Math.Abs(to.X - x), dy = Math.Abs(to.Y - y), sx = x < to.X ? 1 : -1, sy = y < to.Y ? 1 : -1, err = dx - dy;
            for (int guard = 0; guard < 200; guard++)
            {
                if (x == to.X && y == to.Y) return true;
                int e2 = 2 * err; if (e2 > -dy) { err -= dy; x += sx; } if (e2 < dx) { err += dx; y += sy; }
                var c = At(from.ParentZone, x, y);
                if (c == null) return false;
                if (c.IsSolid()) return false;
            }
            return false;
        }
        // The shortest route of at most `range` steps over cells open to the actor: the cells entered in order, ending on
        // the target, or null. With `sight` the actor must also see each of them. Pure: the preview draws what Walk takes.
        public static List<Cell> Path(GameObject actor, Cell start, Cell target, int range, bool sight)
        {
            if (target == null || start == null || target.ParentZone != start.ParentZone || !target.IsEmptyFor(actor) || (sight && !actor.HasLOSTo(target))) return null;
            var queue = new Queue<Cell>(); var previous = new Dictionary<Cell, Cell>(); var depth = new Dictionary<Cell, int>();
            queue.Enqueue(start); previous[start] = null; depth[start] = 0;
            while (queue.Count > 0 && !previous.ContainsKey(target))
            {
                var c = queue.Dequeue(); if (depth[c] >= range) continue;
                foreach (var next in c.GetLocalAdjacentCells())
                {
                    if (next.ParentZone != start.ParentZone || previous.ContainsKey(next) || !next.IsEmptyFor(actor) || next.IsSolidFor(actor) || (sight && !actor.HasLOSTo(next))) continue;
                    previous[next] = c; depth[next] = depth[c] + 1; queue.Enqueue(next);
                }
            }
            if (!previous.ContainsKey(target)) return null;
            var steps = new List<Cell>(); for (var c = target; c != start; c = previous[c]) steps.Add(c); steps.Reverse();
            return steps;
        }
        // Takes a route with the game's own Move (confirmations and hazard checks included) and returns the steps made. A
        // refused step ends it. So does a callback that moved the actor elsewhere: the rest of the route is stale.
        public static int Walk(GameObject actor, List<Cell> steps, ApexShape trail = null)
        {
            int moved = 0; if (steps == null) return 0;
            foreach (var step in steps)
            {
                if (!step.IsEmptyFor(actor)) break;
                var from = actor.CurrentCell;
                QebCast.Effect(); if (!actor.Move(from.GetDirectionFromCell(step), Forced: false, System: false, IgnoreGravity: false, NoStack: true, AllowDashing: false, DoConfirmations: true, EnergyCost: 0)) break;
                moved++; if (trail != null) trail.Add(from, ApexShape.Second);
                if (actor.CurrentCell != step) break;
            }
            return moved;
        }
        // Sight to a cell, endpoint excluded: a creature on it, or a solid face of it, is visible (ARCH 2.5).
        public static bool Reach(Cell from, Cell to)
        {
            if (from == null || to == null || from.ParentZone != to.ParentZone) return false;
            int x = from.X, y = from.Y, dx = Math.Abs(to.X - x), dy = Math.Abs(to.Y - y), sx = x < to.X ? 1 : -1, sy = y < to.Y ? 1 : -1, err = dx - dy;
            for (int guard = 0; guard < 200; guard++)
            {
                int e2 = 2 * err; if (e2 > -dy) { err -= dy; x += sx; } if (e2 < dx) { err += dx; y += sy; }
                if (x == to.X && y == to.Y) return true;
                var c = At(from.ParentZone, x, y);
                if (c == null || c.IsSolid()) return false;
            }
            return false;
        }
        // Ray along a real-valued heading; stops at walls and zone edges.
        public static void Ray(ApexShape s, Cell origin, double angle, int length, byte role, int skip = 1)
        {
            Cell last = null;
            for (int i = skip; i <= length; i++)
            {
                var c = At(s.Zone, origin.X + (int)Math.Round(Math.Cos(angle) * i), origin.Y + (int)Math.Round(Math.Sin(angle) * i));
                if (c == null || c.IsSolid())
                {
                    // Preview only: the wall and the rest of the ray behind it (never added).
                    if (c != null && s.Rejected != null)
                        for (int k = i; k <= length; k++) { var r = At(s.Zone, origin.X + (int)Math.Round(Math.Cos(angle) * k), origin.Y + (int)Math.Round(Math.Sin(angle) * k)); if (r != null) s.Reject(r, k == i ? ApexShape.RejSolid : ApexShape.RejBehind); }
                    return;
                }
                if (c == last) continue;
                last = c; s.Add(c, role);
            }
        }
        public static void Segment(ApexShape s, Cell a, Cell b, byte role)
        {
            if (a == null || b == null) return;
            int x = a.X, y = a.Y, dx = Math.Abs(b.X - x), dy = Math.Abs(b.Y - y), sx = x < b.X ? 1 : -1, sy = y < b.Y ? 1 : -1, err = dx - dy;
            bool blocked = false;
            for (int guard = 0; guard < 200; guard++)
            {
                var c = At(s.Zone, x, y); if (c == null) return;
                if (blocked || c.IsSolid())
                {
                    if (s.Rejected == null) return;   // resolution: stop at the wall (unchanged)
                    s.Reject(c, blocked ? ApexShape.RejBehind : ApexShape.RejSolid); blocked = true;   // preview: record, never add
                }
                else s.Add(c, role);
                if (x == b.X && y == b.Y) return;
                int e2 = 2 * err; if (e2 > -dy) { err -= dy; x += sx; } if (e2 < dx) { err += dx; y += sy; }
            }
        }
        // LOS-clear disk (legacy; ultimates and patterns). Domain territory uses Disc below.
        public static void Disk(ApexShape s, Cell center, int radius, byte role)
        {
            if (center == null) return;
            for (int r = 0; r <= radius; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) != r || x * x + y * y > radius * radius + radius) continue;
                        var c = At(s.Zone, center.X + x, center.Y + y);
                        if (c != null && Clear(center, c)) s.Add(c, role);
                        else if (c != null && s.Rejected != null) s.Reject(c, c.IsSolid() ? ApexShape.RejSolid : ApexShape.RejSight);
                    }
        }
        // Every cell of the disc dx^2+dy^2 <= R^2+R (solid included when the shape is a territory), in
        // deterministic ring order, then Y, then X. Existing roles are kept (Body never overrides).
        public static void Disc(ApexShape s, Cell center, int radius, byte role)
        {
            if (center == null) return;
            var z = s.Zone;
            for (int r = 0; r <= radius; r++)
                for (int y = -r; y <= r; y++)
                {
                    int cy = center.Y + y; if (cy < 0 || cy >= z.Height) continue;
                    int step = Math.Abs(y) == r ? 1 : 2 * r;   // interior rows of the ring visit only x = -r and x = +r
                    for (int x = -r; x <= r; x += Math.Max(1, step))
                    {
                        if (x * x + y * y > radius * radius + radius) continue;
                        int cx = center.X + x; if (cx < 0 || cx >= z.Width) continue;
                        s.Add(z.GetCell(cx, cy), role);
                    }
                }
        }
        // Arc of a ring: cells whose rounded distance equals radius within an angular window. Cells for which
        // gap(angle) is true are left out of the pattern (inside a Domain they keep the Body role; v0.4 tagged
        // them Safe).
        public static void Arc(ApexShape s, Cell center, int radius, double startAngle, double sweep, byte role, Func<double, bool> gap = null)
        {
            int steps = Math.Max(8, (int)(Math.Abs(sweep) * radius * 2));
            Cell last = null;
            for (int i = 0; i <= steps; i++)
            {
                double a = startAngle + sweep * i / steps;
                var c = At(s.Zone, center.X + (int)Math.Round(Math.Cos(a) * radius), center.Y + (int)Math.Round(Math.Sin(a) * radius));
                if (c == null || c == last) continue; last = c;
                if (!Clear(center, c)) { if (s.Rejected != null) s.Reject(c, c.IsSolid() ? ApexShape.RejSolid : ApexShape.RejSight); continue; }
                if (gap != null && gap(a)) continue;
                s.Add(c, role);
            }
        }
        // Delegate-free arc with one angular gap window |a - gapAt| < gapHalf (rebuilt per beat by caster-following
        // discs; no closure allocation). gapHalf <= 0 means no gap.
        public static void ArcGap(ApexShape s, Cell center, int radius, double startAngle, double sweep, byte role, double gapAt, double gapHalf)
        {
            int steps = Math.Max(8, (int)(Math.Abs(sweep) * radius * 2));
            Cell last = null;
            for (int i = 0; i <= steps; i++)
            {
                double a = startAngle + sweep * i / steps;
                var c = At(s.Zone, center.X + (int)Math.Round(Math.Cos(a) * radius), center.Y + (int)Math.Round(Math.Sin(a) * radius));
                if (c == null || c == last) continue; last = c;
                if (!Clear(center, c)) { if (s.Rejected != null) s.Reject(c, c.IsSolid() ? ApexShape.RejSolid : ApexShape.RejSight); continue; }
                if (gapHalf > 0 && Math.Abs(Math.IEEERemainder(a - gapAt, 2 * Math.PI)) < gapHalf) continue;
                s.Add(c, role);
            }
        }
        public static void Cone(ApexShape s, Cell origin, Cell toward, int length, int angle, byte role)
        {
            if (origin == null || toward == null) return;
            var cells = XRL.Rules.Geometry.GetCone(Genkit.Location2D.Get(origin.X, origin.Y), Genkit.Location2D.Get(toward.X, toward.Y), length, angle);
            foreach (var l in cells.OrderBy(l => Math.Max(Math.Abs(l.X - origin.X), Math.Abs(l.Y - origin.Y))).ThenBy(l => l.Y).ThenBy(l => l.X))
            {
                var c = At(s.Zone, l.X, l.Y);
                if (c != null && c != origin && Clear(origin, c)) s.Add(c, role);
                else if (c != null && c != origin && s.Rejected != null) s.Reject(c, c.IsSolid() ? ApexShape.RejSolid : ApexShape.RejSight);
            }
        }
        public static Cell Step(Cell from, double angle, int distance)
        {
            return At(from.ParentZone, from.X + (int)Math.Round(Math.Cos(angle) * distance), from.Y + (int)Math.Round(Math.Sin(angle) * distance));
        }
    }

    // Native combat adjudication shared by every Apex technique.
    // v0.5.0 C-02 scaling pass (project design note SCALING.md, not shipped). Every power term that was
    // derived from native organ Level now reads the effective mastery E = QebMastery.Effective(organ) (DL-03), and
    // each ability FAMILY has its own bounded curve of stage authority s (the organ's own stage, frozen organs
    // report their frozen stage) and E. No global multiplier: signatures, wards, Domains, ultimates, passives,
    // status riders, penetration, targets, reach, secondary organs and starter organs each have a separate row.
    // Invariants: inputs are clamped (s 0..5, E 1..Cap(5)=20), every percent is >= 100 and every bonus >= 0 so
    // no (s, E) point is weaker than the v0.4 formula it multiplies, and every count/area bonus is a small
    // constant-bounded integer (no unbounded loops or targets). Cooldowns are deliberately unchanged.
    public static class QebScale
    {
        public const int MaxStage = 5;
        public static int MaxRank { get { return QebMastery.CapMax; } }
        static int S(int stage) { return stage < 0 ? 0 : stage > MaxStage ? MaxStage : stage; }
        static int R(int e) { int cap = QebMastery.CapMax; return e < 1 ? 1 : e > cap ? cap : e; }
        static readonly int[] sigStage = { 100, 100, 115, 135, 160, 190 };
        static readonly int[] wardStage = { 100, 100, 110, 125, 145, 170 };
        static readonly int[] starterStage = { 100, 100, 110, 125, 140, 160 };
        public static int Percent(int value, int pct) { return value >= 0 ? (value * pct + 50) / 100 : -((-value * pct + 50) / 100); }
        // 1. Signature damage (Apex and law signatures): stage authority x mastery (+2% per E above 1).
        public static int SignaturePct(int stage, int e) { return sigStage[S(stage)] * (100 + 2 * (R(e) - 1)) / 100; }
        // 2. Support ward pools: a gentler stage curve x the same mastery term.
        public static int WardPct(int stage, int e) { return wardStage[S(stage)] * (100 + 2 * (R(e) - 1)) / 100; }
        // 3. Domain beats: K2 already scales radius/targets/beats by tier, so mastery only and modest (+1.5%/E),
        //    plus at most +3 beats (one per 6 E) and +3 penetration.
        public static int DomainPct(int e) { return 100 + 3 * (R(e) - 1) / 2; }
        public static int DomainBeats(int e) { return (R(e) - 1) / 6; }
        public static int DomainPen(int e) { return (R(e) - 1) / 6; }
        // 4. Ultimates unlock at stage 5 (Enhanced/assisted uplifts are authored): mastery only (+2%/E).
        public static int UltimatePct(int e) { return 100 + 2 * (R(e) - 1); }
        // 5. Penetration for signatures, ultimates and starter strikes: +1 per 4 E (max +4).
        public static int PenBonus(int e) { return (R(e) - 1) / 4; }
        // 6. Signature target caps: +1 per 6 E (max +3). 7. Law signature reach: +1 per 8 E (max +2).
        public static int TargetBonus(int e) { return (R(e) - 1) / 6; }
        public static int ReachBonus(int e) { return (R(e) - 1) / 8; }
        // 8. Status severity inside a technique scope: magnitude percent, extra turns, save DC.
        public static int SeverityPct(int stage, int e) { return 100 + 10 * Math.Max(0, S(stage) - 1) + 2 * (R(e) - 1); }
        public static int SeverityTurns(int stage, int e) { return (S(stage) >= 4 ? 1 : 0) + (R(e) >= 14 ? 1 : 0); }
        public static int DcBonus(int e) { return (R(e) - 1) / 5; }
        // 9. Passive auras: old "+1 target at rank 3" and "+min(2,(rank-1)/2) damage" are the floors.
        public static int PassiveTargets(int e) { int r = R(e); return r >= 3 ? 1 + (r - 3) / 6 : 0; }
        public static int PassiveBonus(int e) { int r = R(e); return Math.Min(2, (r - 1) / 2) + Math.Max(0, r - 5) / 4; }
        // 10. Historical secondary organs: the v0.4 clamp min(k, E) stays and E beyond it counts up to 4 + 2s
        //     (stage 0 adds nothing: an unevolved starter computes exactly as v0.4). Result 0..10.
        public static int SecondaryExtra(int e, int stage) { return Math.Max(0, Math.Min(R(e), 4 + 2 * S(stage)) - 4); }
        public static int SecondaryTurns(int stage) { return S(stage) >= 4 ? 1 : 0; }
        // 11. Fixed starter organs (Angel/Devil/Taotie): bonus cap 2 + 2s (2 at stage 0 = v0.4), modest stage percent.
        public static int StarterBonus(int e, int stage) { return Math.Min(2 + 2 * S(stage), (R(e) - 1) / 2); }
        public static int StarterPct(int stage) { return starterStage[S(stage)]; }

        // ---------- technique scope ----------
        // Native riders (QebApexHinder) and Mental packets routed through QebWorld.Strike carry no organ. An organ
        // opens a scope around one synchronous resolution (cast, beat, ultimate, passive pulse, reactive law) so
        // those shared helpers read its stage and E. Struct frame, restored in finally: no allocation, re-entrant.
        // Outside any scope everything resolves exactly as before (no severity uplift; 2-arg QebMental).
        public struct Frame { internal int Stage, Rank; }
        static int scopeStage = -1, scopeRank = 1;
        public static Frame Enter(int stage, int rank)
        {
            var prev = new Frame { Stage = scopeStage, Rank = scopeRank };
            if (stage < 0) { scopeStage = -1; scopeRank = 1; } else { scopeStage = S(stage); scopeRank = R(rank); }
            return prev;
        }
        public static void Exit(Frame prev) { scopeStage = prev.Stage; scopeRank = prev.Rank; }
        public static bool InScope { get { return scopeStage >= 0; } }
        public static int ScopeStage { get { return scopeStage < 0 ? 0 : scopeStage; } }
        public static int ScopeRank { get { return scopeRank; } }
        // Raw values for deferred packets (QebWorld queue): stage -1 = no scope.
        public static int RawStage { get { return scopeStage; } }
        public static int RawRank { get { return scopeRank; } }
    }

    public static class ApexCombat
    {
        public static bool Alive(GameObject o) { return GameObject.Validate(o) && !o.IsInGraveyard() && o.GetStat("Hitpoints") != null && o.Stat("Hitpoints") > 0 && o.CurrentCell != null; }
        // A creature for v0.5.0 targeting: alive with a Brain (replaces the Combat-part-only scan, DL-05).
        public static bool Creature(GameObject o) { return o != null && o.Brain != null && Alive(o); }
        // The creatures of a cell in its object order, without `except`; none for a null cell. No allocation. For loops that
        // only look: one that harms, moves or charges walks cell.Objects by index, because the list can change under it.
        public static CellCreatures Creatures(Cell cell, GameObject except = null) { return new CellCreatures(cell, except); }
        public struct CellCreatures
        {
            readonly Cell cell; readonly GameObject except; readonly int count; int next;
            public CellCreatures(Cell cell, GameObject except) { this.cell = cell; this.except = except; count = cell == null ? 0 : cell.Objects.Count; next = 0; Current = null; }
            public GameObject Current { get; private set; }
            public CellCreatures GetEnumerator() { return this; }
            public bool MoveNext()
            {
                while (next < count) { var o = cell.Objects[next++]; if (o != except && o.Brain != null && Alive(o)) { Current = o; return true; } }
                return false;
            }
        }
        public static bool Hostile(GameObject actor, GameObject o) { return QebWorld.Hostile(actor, o); }
        // Party policy: the caster, its leader/party, creatures it leads, player followers for the player (QebWorld.Ally).
        public static bool Ally(GameObject actor, GameObject o)
        {
            if (o == actor) return true;
            return Alive(o) && QebWorld.Ally(actor, o);
        }
        // Cast-time snapshot by policy: shape order, unique, capped. Signatures and ultimates (not Domains).
        // beat=true keeps the v0.4 meaning "exclude important actors" (QebWorld.Strike already refuses them).
        public static List<GameObject> Hostiles(GameObject actor, ApexShape shape, int cap, bool beat, Func<Cell, bool> filter = null)
        {
            var list = new List<GameObject>(); Gather(actor, shape, cap, QebPolicy.Discriminating, ApexShape.AnyRole, filter, beat, list); return list;
        }
        public static List<GameObject> Affected(GameObject actor, ApexShape shape, int cap, QebPolicy policy, int mask = ApexShape.AnyRole, bool unseen = false)
        {
            var list = new List<GameObject>(); Gather(actor, shape, cap, policy, mask, null, true, list, unseen); return list;
        }
        // Non-allocating form of Affected for per-turn paths (caller-owned list, cleared here).
        public static void AffectedInto(GameObject actor, ApexShape shape, int cap, QebPolicy policy, List<GameObject> into, int mask = ApexShape.AnyRole, bool unseen = false)
        {
            into.Clear(); Gather(actor, shape, cap, policy, mask, null, true, into, unseen);
        }
        // The caster's cell at the cast is no part of the marked ground; whoever has stepped into it since is found all the same (v1.2.1).
        public static void AtCentre(GameObject actor, ApexShape shape, QebPolicy policy, List<GameObject> into)
        {
            foreach (var o in Creatures(shape.Center, actor)) if (!into.Contains(o) && QebWorld.Affects(actor, o, QebWorld.AreaPolicy(policy)) && !o.IsImportant()) into.Add(o);
        }
        static readonly HashSet<GameObject> gatherSeen = new HashSet<GameObject>();
        // Precise is a single-target policy: an area gather reads it as Discriminating (review-kernel-fix F3), so
        // allies and important creatures inside an area are never admitted through a mis-set technique policy.
        static void Gather(GameObject actor, ApexShape shape, int cap, QebPolicy policy, int mask, Func<Cell, bool> filter, bool noImportant, List<GameObject> into, bool unseen = false)      // unseen: an ultimate finds those too whom the player does not see (v1.2.1)
        {
            policy = QebWorld.AreaPolicy(policy);
            gatherSeen.Clear();
            try
            {
                for (int i = 0; i < shape.Cells.Count && into.Count < cap; i++)
                {
                    var c = shape.Cells[i];
                    if (!shape.Is(c, mask) || (filter != null && !filter(c)) || !shape.Sees(c)) continue;
                    foreach (var o in Creatures(c, actor))
                    {
                        if (into.Count >= cap) break;
                        if (gatherSeen.Add(o) && (unseen || Seen(actor, o)) && QebWorld.Affects(actor, o, policy) && !(noImportant && o.IsImportant())) into.Add(o);
                    }
                }
            }
            finally { gatherSeen.Clear(); }
        }
        public static bool Seen(GameObject actor, GameObject o) { return actor == null || !actor.IsPlayer() || o.IsVisible(); }
        public static List<GameObject> Allies(GameObject actor, IEnumerable<Cell> cells, int cap)
        {
            var list = new List<GameObject>();
            foreach (var c in cells)
            {
                var objs = c.Objects;
                for (int j = 0, n = objs.Count; j < n && list.Count < cap; j++) { var o = objs[j]; if (o.Brain != null && !list.Contains(o) && Ally(actor, o)) list.Add(o); }
            }
            return list;
        }
        public static int Roll(int low, int high) { return XRL.Rules.Stat.Random(Math.Min(low, high), Math.Max(low, high)); }
        // One native packet per target through QebWorld (native penetration, QebMental for Mental, native
        // resistance; Accidental for non-hostile victims). Legacy signature = Discriminating.
        public static int Strike(GameObject actor, GameObject target, string type, int amount, int penetration, string label)
        {
            return QebWorld.Strike(actor, target, type, amount, penetration, label, QebPolicy.Discriminating);
        }
        public static int Strike(GameObject actor, GameObject target, string type, int amount, int penetration, string label, QebPolicy policy, ref QebBudget b)
        {
            return QebWorld.Strike(actor, target, type, amount, penetration, label, policy, ref b);
        }
        public static void Note(GameObject actor, string text) { if (actor != null && actor.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage(text); }
        // One native forced step. Never chains, never into liquid/solid/occupied/zone edge,
        // never moves important or flying actors. Returns true only on actual movement.
        public static bool Shove(GameObject actor, GameObject target, string direction, int force)
        {
            if (direction == null || !Alive(target) || target.IsImportant() || target.IsFlying || QebWorld.Busy) return false;
            var physics = target.GetPart<XRL.World.Parts.Physics>(); var from = target.CurrentCell;
            if (physics == null || from == null) return false;
            var next = from.GetCellFromDirection(direction);
            if (next == null || next.ParentZone != from.ParentZone || !next.IsEmptyFor(target) || next.IsSolidFor(target) || next.HasObjectWithPart("LiquidVolume") || next.HasObjectWithPart("StairsUp") || next.HasObjectWithPart("StairsDown")) return false;
            QebCast.Effect(); bool pushed = physics.Push(direction, force, MaxDistance: 1, IgnoreGravity: false, Involuntary: true, Actor: actor);
            return pushed && target.CurrentCell != from;
        }
        public static string Toward(Cell from, Cell to) { return from == null || to == null ? null : ApexGeo.Direction(to.X - from.X, to.Y - from.Y); }
        // Allocation-free effect probes (replace HasEffect(lambda) closures on per-beat paths).
        public static bool HasHinder(GameObject target, string kind)
        {
            var fx = target.Effects;
            for (int i = 0, n = fx.Count; i < n; i++) { var h = fx[i] as QebApexHinder; if (h != null && h.Kind == kind) return true; }
            return false;
        }
        public static bool Hinder(GameObject actor, GameObject target, string kind, int turns, int move = 0, int dv = 0, int av = 0, int ma = 0)
        {
            if (!Alive(target) || HasHinder(target, kind) || QebWorld.NpcSpares(actor, target)) return false;   // v0.6.3.1: a wild caster's status never lands on a neutral or allied creature
            // C-02 status severity (SCALING.md row 8): inside an organ's technique scope the magnitudes scale by
            // SeverityPct(s, E) and the duration gains SeverityTurns(s, E) (QebApexHinder clamps turns to 1..6).
            if (QebScale.InScope)
            {
                int pct = QebScale.SeverityPct(QebScale.ScopeStage, QebScale.ScopeRank);
                move = QebScale.Percent(move, pct); dv = QebScale.Percent(dv, pct); av = QebScale.Percent(av, pct); ma = QebScale.Percent(ma, pct);
                turns += QebScale.SeverityTurns(QebScale.ScopeStage, QebScale.ScopeRank);
            }
            QebCast.Effect(); return target.ApplyEffect(new QebApexHinder(kind, actor.ID, turns, move, dv, av, ma), actor);
        }
        /// <summary>The ward of an ultimate: where a lesser ward stands (the refuge of the own Domain), it takes that ward's place instead of failing (also of a larger one that is nearly over). Never a sum of both.</summary>
        public static bool WardOver(GameObject actor, GameObject target, string label, string family, int pool, int turns)
        {
            var old = Alive(target) ? target.GetEffect<QebApexWard>() : null; if (old == null) return Ward(actor, target, label, family, pool, turns);
            // What each is still worth: health times the turns it lasts, half for a ward against one kind of harm.
            if ((long)old.Pool * Math.Min(old.Duration, turns) / (old.Family == "All" ? 1 : 2) >= (long)pool * turns) return false;
            target.RemoveEffect(old); return Ward(actor, target, label, family, pool, turns);
        }
        public static bool Ward(GameObject actor, GameObject target, string label, string family, int pool, int turns, int av = 0, int heat = 0, int cold = 0, int move = 0)
        {
            if (!Alive(target) || pool <= 0 || target.HasEffect<QebApexWard>()) return false;
            QebCast.Effect(); return target.ApplyEffect(new QebApexWard(label, family, pool, turns, actor.ID, av, heat, cold, move), actor);
        }
    }

    // One ledger per caster (K-07, ARCHITECTURE 2.5): within one game turn (XRLCore.CurrentTurn, the native
    // EndTurnEvent cadence) a creature claimed by one Domain source (an organ's active Domain or its passive)
    // cannot be struck by another source of the same caster. A source may strike its own claims again (lineage
    // law riders share the beat by design and stay bounded by the Domain's own caps).
    public sealed class QebDomainLedger
    {
        static readonly QebPerCreature<QebDomainLedger> table = new QebPerCreature<QebDomainLedger>();
        static int nextSource;
        public static int NewSource() { return ++nextSource; }
        public static QebDomainLedger For(GameObject caster) { return caster == null ? null : table.Of(caster); }
        long turn = long.MinValue;
        readonly Dictionary<GameObject, int> claims = new Dictionary<GameObject, int>(64);
        public int Granted, Refused;
        void Roll() { long t = XRLCore.CurrentTurn; if (t != turn) { turn = t; claims.Clear(); } }
        public bool Claim(GameObject target, int source)
        {
            if (target == null) return false;
            Roll(); int s;
            if (claims.TryGetValue(target, out s)) { if (s == source) return true; Refused++; return false; }
            claims[target] = source; Granted++; return true;
        }
        public bool Touched(GameObject target) { Roll(); return target != null && claims.ContainsKey(target); }
        public int Count { get { Roll(); return claims.Count; } }
    }

    // Circular sovereign Domains (Objective K; ARCHITECTURE 2.5; DL-07). Numbers are the contract defaults
    // (HYPOTHESIS until measured by P-02) and are recorded in impl/K2-domains.md.
    public static class QebDomain
    {
        static readonly int[] radii = { 6, 8, 10 }, caps = { 32, 48, 72 }, beats = { 6, 8, 10 };
        public const int EnhancedRadius = 13, EnhancedCap = 96, EnhancedBeats = 12, PassiveRadius = 5;
        public const int AssistedUltimateRadius = 15, SoloUltimateRadius = 9, SoloUltimateTargets = 32, AssistedUltimateTargets = 64, EnhancedAssistedExtraTargets = 16;
        public const int TerrainCellsPerBeat = 24, TetherSlack = 2, ScanSlack = 2, TrackCap = 96, BodyPercent = 75, BasePercent = 50, RefugeTurns = 2;
        // A beat's amount on base ground, and at a node or crossing.
        public static int Ground(int amount) { return Math.Max(1, ApexModes.Percent(amount, BodyPercent)); }
        public static int Crossing(int amount) { return amount * 5 / 4; }
        // Passive aura and ultimate target caps (raised from v0.4 2-3 / 14-20; HYPOTHESIS until P-02 measures them).
        public const int PassiveTargets = 4, MarkCap = 96;
        static int T(int tier) { return Math.Max(0, Math.Min(2, tier - 3)); }
        // Anchored discs beat while the caster stands within the disc plus slack (v0.4 fixed tether 8).
        public static int Tether(int radius) { return Math.Max(8, radius + TetherSlack); }
        // Allocation-free once-gate key (replaces v0.4 string keys "ctl."+ID+"."+beat): kind in bits 56-63,
        // native BaseID (int, GameObject.cs:393) in bits 16-47, extra (beat or slot) in bits 0-15.
        public static long Key(int kind, GameObject o, int extra) { return ((long)(kind & 0xFF) << 56) | ((long)(uint)(o == null ? 0 : o.BaseID) << 16) | (long)(uint)(extra & 0xFFFF); }
        // Once-gate kinds (law organ 1-15, Apex laws 16-47).
        public const int KCtl = 1, KMove = 2, KAbsorb = 3, KRefuge = 4, KEcho = 5, KLawWard = 6,
            KShelter = 16, KSeal = 17, KBarrier = 18, KProbe = 19, KSeatGuard = 20, KWake = 21, KStumble = 22, KHold = 23, KWeight = 24,
            KMantle = 25, KAegis = 26, KTemperArmor = 27;
        // v1.2.1 (the user, 2026-12-27): Domains and ultimates are full circles and strike everyone in them. Cap() below is no limit of
        // targets any more, only the measure of the budgets of a beat (terrain, fires, pushes).
        public const int NoLimit = 9999;
        /// <summary>The ground of an ultimate: the whole circle around the caster, and the circle of the Domain drawn into it. The pattern of the law is laid into it as roles; close it with Close.</summary>
        public static ApexShape Ground(Cell origin, int radius, bool pierce, ApexShape drawn)
        {
            var s = ApexShape.Disc(origin, radius, pierce); if (drawn != null) { s.Joined = drawn; s.Cap += drawn.Cells.Count; } return s;
        }
        public static ApexShape Close(ApexShape s)
        {
            if (s.Joined != null) foreach (var c in s.Joined.Cells) if (s.Joined.Sees(c)) s.Add(c, ApexShape.Second);
            Fill(s); s.Remove(s.Center); return s;
        }
        public static int Radius(int tier, bool enhanced) { return enhanced ? EnhancedRadius : radii[T(tier)]; }
        public static int Cap(int tier, bool enhanced) { return enhanced ? EnhancedCap : caps[T(tier)]; }
        public static int Beats(int tier, bool enhanced) { return enhanced ? EnhancedBeats : beats[T(tier)]; }
        public static bool InDisc(int dx, int dy, int r) { return r >= 0 && dx * dx + dy * dy <= r * r + r; }
        public static bool InDisc(Cell center, Cell c, int r) { return center != null && c != null && c.ParentZone == center.ParentZone && InDisc(c.X - center.X, c.Y - center.Y, r); }
        public static bool OnRim(int dx, int dy, int r) { return InDisc(dx, dy, r) && !InDisc(dx, dy, r - 1); }
        static readonly Dictionary<int, int> areas = new Dictionary<int, int>();
        public static int DiscArea(int r)
        {
            int n; if (areas.TryGetValue(r, out n)) return n;
            n = 0; for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++) if (InDisc(x, y, r)) n++;
            areas[r] = n; return n;
        }
        // Per-beat world budget sized so one beat can pay its target cap twice (main strikes + law packets).
        public static QebBudget BeatBudget(int cap) { return QebBudget.Scaled(Math.Max(100, (cap * 200 + 95) / 96)); }
        // Room for one blow and its riders on everyone present; terrain and fires keep the measure of the beat.
        public static void Room(ref QebBudget b, int present) { b.Damage = Math.Max(b.Damage, 3 * present); b.Effects = Math.Max(b.Effects, 6 * present); }

        // ---------------- policy defaults (DL-05; slot 0 signature, 1 support, 2 Domain, 3 ultimate, 4 passive) ----------------
        public static bool Destructive(string type)
        {
            switch (type) { case "Heat": case "Cold": case "Physical": case "Acid": case "Electric": case "Poison": return true; }
            return false;
        }
        public static QebPolicy DefaultPolicy(int slot, string type)
        {
            if (slot == 1) return QebPolicy.Protective;
            if ((slot == 2 || slot == 3) && Destructive(type)) return QebPolicy.Indiscriminate;
            return QebPolicy.Discriminating;
        }
        public static int DefaultTerrain(int slot, string type)
        {
            if (slot != 2 && slot != 3) return 0;
            switch (type) { case "Heat": case "Cold": case "Electric": return 1; case "Physical": case "Acid": return 2; }
            return 0;   // Mental, Soul, Poison: no terrain
        }
        public static bool DefaultPierce(string lineage, string type)
        {
            switch (lineage) { case "space": case "void": case "soul": case "time": case "gravity": return true; }
            return type == "Soul";
        }
        public static bool DefaultFollow(string lineage)
        {
            switch (lineage) { case "time": case "space": case "soul": case "gravity": return true; }
            return false;
        }
        public static QebPolicy ReadPolicy(XmlElement e, string attr, QebPolicy fallback) { return e == null || !e.HasAttribute(attr) ? fallback : QebWorld.ParsePolicy(e.GetAttribute(attr), fallback); }
        public static int ReadInt(XmlElement e, string attr, int fallback) { int v; return e != null && e.HasAttribute(attr) && int.TryParse(e.GetAttribute(attr), out v) ? Math.Max(0, Math.Min(3, v)) : fallback; }
        public static bool ReadFlag(XmlElement e, string attr, bool fallback) { if (e == null || !e.HasAttribute(attr)) return fallback; string v = e.GetAttribute(attr); return v == "1" ? true : v == "0" ? false : fallback; }
        public static bool ReadFollow(XmlElement e, bool fallback) { if (e == null || !e.HasAttribute("Anchor")) return fallback; string v = e.GetAttribute("Anchor"); return v == "caster" ? true : v == "cast" ? false : fallback; }
        public static string PolicyName(QebPolicy p) { return p == QebPolicy.Indiscriminate ? "indiscriminate" : p == QebPolicy.Discriminating ? "discriminating" : p == QebPolicy.Protective ? "protective" : "precise"; }

        // ---------------- territory ----------------
        // Every disc cell without a pattern role becomes Body (ARCH 2.5: no cell without a role, no Safe cells).
        public static void Fill(ApexShape s) { if (s != null && s.Center != null) ApexGeo.Disc(s, s.Center, s.Radius, ApexShape.Body); }

        // Creatures (alive, Brain) in the square of half-width Radius+slack around the centre, nearest first
        // (distance^2, then Y, then X). Fills a caller-owned list; no allocation once the list is warm.
        public static void Census(ApexShape s, int slack, List<GameObject> into)
        {
            into.Clear(); if (s == null || s.Center == null) return;
            var z = s.Zone; var c0 = s.Center; int R = s.Radius + slack;
            int y0 = Math.Max(0, c0.Y - R), y1 = Math.Min(z.Height - 1, c0.Y + R), x0 = Math.Max(0, c0.X - R), x1 = Math.Min(z.Width - 1, c0.X + R);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    foreach (var o in ApexCombat.Creatures(z.GetCell(x, y))) into.Add(o);
            if (into.Count > 1) { byDistance.Center = c0; into.Sort(byDistance); byDistance.Center = null; }
        }
        sealed class ByDistance : IComparer<GameObject>
        {
            public Cell Center;
            public int Compare(GameObject a, GameObject b)
            {
                Cell ca = a.CurrentCell, cb = b.CurrentCell;
                int da = (ca.X - Center.X) * (ca.X - Center.X) + (ca.Y - Center.Y) * (ca.Y - Center.Y), db = (cb.X - Center.X) * (cb.X - Center.X) + (cb.Y - Center.Y) * (cb.Y - Center.Y);
                return da != db ? da.CompareTo(db) : ca.Y != cb.Y ? ca.Y.CompareTo(cb.Y) : ca.X.CompareTo(cb.X);
            }
        }
        static readonly ByDistance byDistance = new ByDistance();

        // A list of its own for every caller (v1.2.1). Before, 16 lists were passed round: a law with an echo borrows one for each creature it
        // strikes, so that after 16 echoes the list a beat was walking was overwritten, and the beat skipped foes and struck others again.
        public static List<GameObject> Lease() { return new List<GameObject>(32); }

        // Domain targets: census creatures on disc cells with a role in mask, visible from the centre unless
        // Pierce, admitted by the policy, not quest-important (destructive packets), claimed in the caster
        // ledger for this source. Capped; census (nearest-first) order.
        // hostileOnly (passive auras, review-kernel-fix F1): only creatures mutually hostile with the caster are
        // admitted, before the ledger claim, so an unaimed aura never strikes neutrals (DL-05: collateral only from
        // a confirmed aim). Precise is a single-target policy: over an area it is read as Discriminating (F3).
        public static List<GameObject> Targets(GameObject actor, ApexShape s, List<GameObject> census, int cap, QebPolicy policy, int mask, QebDomainLedger ledger, int source, bool hostileOnly = false)
        {
            var list = Lease(); policy = QebWorld.AreaPolicy(policy);
            for (int i = 0; i < census.Count && list.Count < cap; i++)
            {
                var o = census[i];
                if (o == actor || !ApexCombat.Alive(o)) continue;
                var c = o.CurrentCell;
                if (!s.Is(c, mask) || !s.Sees(c) || !QebWorld.Affects(actor, o, policy) || o.IsImportant()) continue;
                if (hostileOnly && !QebWorld.Hostile(actor, o)) continue;
                if (ledger != null && !ledger.Claim(o, source)) continue;
                list.Add(o);
            }
            return list;
        }
        // Census creatures within Euclidean radius of center (any role, inside or just outside the disc), visible
        // from the disc centre unless Pierce, admitted by the policy, not quest-important, claimed in the ledger.
        public static List<GameObject> Near(GameObject actor, ApexShape s, List<GameObject> census, Cell center, int radius, int cap, QebPolicy policy, QebDomainLedger ledger, int source)
        {
            var list = Lease(); policy = QebWorld.AreaPolicy(policy);
            for (int i = 0; i < census.Count && list.Count < cap; i++)
            {
                var o = census[i];
                if (o == actor || !ApexCombat.Alive(o)) continue;
                var c = o.CurrentCell;
                if (!InDisc(center, c, radius) || !Visible(s, c) || !QebWorld.Affects(actor, o, policy) || o.IsImportant()) continue;
                if (ledger != null && !ledger.Claim(o, source)) continue;
                list.Add(o);
            }
            return list;
        }
        // Visibility for a cell that may lie just outside the territory (slack ring): disc cells use the cached
        // Sees, outside cells a direct sight test from the centre (Pierce sees everything).
        public static bool Visible(ApexShape s, Cell c)
        {
            if (s == null || c == null || s.Center == null || c.ParentZone != s.Zone) return false;
            if (s.Contains(c)) return s.Sees(c);
            return s.Pierce || c == s.Center || ApexGeo.Reach(s.Center, c);
        }
        // Cast-time probes that replace v0.4 GetObjectsWithPart("Combat") scans: creatures are Brain holders.
        public static GameObject CreatureAt(GameObject actor, Cell cell, QebPolicy policy)
        {
            foreach (var o in ApexCombat.Creatures(cell, actor)) if (QebWorld.Affects(actor, o, policy)) return o;
            return null;
        }
        public static GameObject AllyAt(GameObject actor, Cell cell)
        {
            if (cell == null) return null; var objs = cell.Objects;
            for (int i = 0, n = objs.Count; i < n; i++) { var o = objs[i]; if (o.Brain != null && ApexCombat.Ally(actor, o)) return o; }
            return null;
        }
        public static GameObject AdjacentCreature(GameObject actor, Cell center, QebPolicy policy)
        {
            if (center == null) return null;
            foreach (var c in center.GetLocalAdjacentCells()) { var o = CreatureAt(actor, c, policy); if (o != null) return o; }
            return null;
        }
        // Party members (QebWorld.Ally, never the caster unless self is true) on disc cells with a role in mask.
        public static List<GameObject> Party(GameObject actor, ApexShape s, List<GameObject> census, int cap, int mask, bool self = false)
        {
            var list = Lease();
            for (int i = 0; i < census.Count && list.Count < cap; i++)
            {
                var o = census[i];
                if ((o == actor && !self) || !ApexCombat.Alive(o) || !s.Is(o.CurrentCell, mask) || !s.Sees(o.CurrentCell) || !QebWorld.Ally(actor, o)) continue;
                list.Add(o);
            }
            return list;
        }

        // Terrain candidates: pattern-role disc cells holding terrain of tier 1..tier whose face is visible.
        public static void TerrainCells(ApexShape s, int tier, int mask, List<Cell> into)
        {
            into.Clear(); if (s == null || tier <= 0) return;
            for (int i = 0; i < s.Cells.Count; i++)
            {
                var c = s.Cells[i];
                if (!s.Is(c, mask) || c.Objects.Count == 0 || !s.Sees(c)) continue;
                var objs = c.Objects; bool any = false;
                for (int j = 0, n = objs.Count; j < n && !any; j++) { int t = QebWorld.TerrainTier(objs[j]); any = t >= 1 && t <= tier; }
                if (any) into.Add(c);
            }
        }
        // One bounded terrain pass (Objective D): rotates through the candidates, TerrainCellsPerBeat per beat.
        // Heat and Cold write native temperature (ignition/freezing are native); other destructive types deal
        // native damage to tier 1..tier terrain through QebWorld.Terrain (owned, border and heritage rules there).
        public static int TerrainPass(GameObject actor, List<Cell> cells, ref int cursor, int tier, string type, int amount, QebPolicy policy, ref QebBudget b, Func<GameObject, bool> spares = null)
        {
            if (tier <= 0 || cells.Count == 0 || amount <= 0 || policy == QebPolicy.Protective || QebWorld.Busy) return 0;
            int n = 0, visits = Math.Min(cells.Count, TerrainCellsPerBeat), start = cursor % cells.Count;
            int delta = 150 + 50 * tier; int? max = null;
            if (type == "Heat" && QebThermal.IsThermal(actor) && QebThermal.Hot(actor)) max = Math.Max(150, QebThermal.Native(QebThermal.PowerK(actor)));
            string attribute = type == "Physical" ? "Bludgeoning" : type;
            for (int k = 0; k < visits; k++)
            {
                var c = cells[(start + k) % cells.Count];
                if (spares != null) { bool spared = false; foreach (var x in ApexCombat.Creatures(c, actor)) if (spares(x)) { spared = true; break; } if (spared) continue; }
                // review-kernel-fix F2: the cell heat honours the same owned (X10), zone-edge (X7) and tier gates as
                // QebWorld.Terrain (terrainTier argument), so a thermal Domain never ignites what Physical would spare.
                if (type == "Heat") n += QebWorld.Heat(actor, c, delta, policy, ref b, null, max, false, tier);
                else if (type == "Cold") n += QebWorld.Heat(actor, c, -delta, policy, ref b, null, null, false, tier);
                else n += QebWorld.Terrain(actor, c, tier, attribute, amount, policy, ref b);
                if (b.Temps <= 0 && b.Structural <= 0) break;
            }
            cursor = (start + visits) % cells.Count;
            return n;
        }
    }
}
