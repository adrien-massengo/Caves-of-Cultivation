using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using XRL;
using XRL.World;
using XRL.World.Effects;

// v0.4.0 Celestial and Demonic Ascension: shared law data, geometry and adjudication.
// One data-driven kernel serves the 115 new law profiles (9 new primary branches, 84
// Holy/Demonic ascensions, 22 opt-in heritage organs). Each profile is a distinct
// combination authored in EvolutionCatalog.xml <laws>: geometry primitive, alignment
// law (Holy judgment / Demonic debt / Primary branch law), law verbs, damage family,
// native save attribute and DC, flight policy, ward family and per-stage envelopes.
// The 11 historical Apex laws (QebApexLaws.cs) are NOT routed through this file.
// Nothing here owns world state: geometry is a capped, LOS-clear, non-solid cell set
// rebuilt per cast; every effect resolves through native damage, saves and movement.
namespace QudEvolutionBenchmark
{
    public sealed class LawTechnique
    {
        public string Id, Name, Slot, Damage, Icon, Effect, Counterplay;
        public int Unlock, Energy, Cooldown, AssistCooldown;
        public int[] Stages = new int[0], Low = new int[0], High = new int[0], Reach = new int[0], Caps = new int[0], Pool = new int[0], Step = new int[0], DomainCooldown = new int[0];
        // v0.5.0 M4b (K-5): a catalog row with a Mechanic attribute (new lineages only) dispatches to QebMechanics.
        // Mech is the parsed row (null for every historical row); MechError is the load error that disabled it.
        public string Mechanic = "", MechError;
        public QebMechTech Mech;
        // Signature rows are keyed by form stage; support rows by stage 2..5.
        public int ByStage(int[] values, int stage)
        {
            if (values == null || values.Length == 0) return 0;
            if (Stages.Length == values.Length) { int i = Array.IndexOf(Stages, stage); if (i >= 0) return values[i]; return stage < Stages[0] ? values[0] : values[values.Length - 1]; }
            return values[Math.Max(0, Math.Min(values.Length - 1, stage - 2))];
        }
    }

    public sealed class LawProfile
    {
        public string Id, Key, Kind, Organ, Lineage, Primary, Alignment, Primitive, Damage, Save, Ward, Name, UltName;
        public string Law, Defense, Stage4, Enhanced, PassiveText, Ancestry, Counterplay, Awakening, UltSolo, UltAssist;
        public bool Grounded;
        public HashSet<string> Verbs = new HashSet<string>(), AncestryVerbs = new HashSet<string>();
        public int[] DC, Reach, Cells, Caps, Beats, Low, High, Cooldown;
        public int PassiveReach, PassiveInterval, PassiveCap, PassiveLow, PassiveHigh;
        public int UltReach, UltCap, UltCells, UltLow, UltHigh, AssistReach, AssistCap, AssistCells, AssistLow, AssistHigh;
        public LawTechnique[] Techniques = new LawTechnique[5];
        public string PassiveKey;   // cached per-organ passive preference key (v0.5.0)
        // v0.5.0 world policy per slot (s, p, d, u, passive) and Domain profile (DL-05, DL-07). Catalog attributes
        // Policy/Terrain/Pierce/Anchor on <law> (Domain; UltPolicy/UltTerrain for the ultimate; PassivePolicy) and
        // Policy/Terrain on each <ability> override the defaults in QebDomain.
        public QebPolicy[] Policy = new QebPolicy[5]; public int[] Terrain = new int[5];
        public bool Pierce, Follow;
        public string[] Commands = new string[5];
        public bool Holy { get { return Alignment == "Holy"; } }
        public bool Demonic { get { return Alignment == "Demonic"; } }
        public bool Has(string verb) { return Verbs.Contains(verb); }
        public int Tier(int[] values, int stage) { return values[Math.Max(0, Math.Min(values.Length - 1, stage - 3))]; }
        public int SaveDC(int stage) { return DC[Math.Max(0, Math.Min(DC.Length - 1, stage - 3))]; }
        public string Command(int slot) { return Commands[slot]; }   // cached at load (R8 H13)
    }

    public static class LawData
    {
        public static readonly string[] Slots = { "s", "p", "d", "u", "toggle" };
        static Dictionary<string, LawProfile> profiles;
        static Dictionary<string, LawProfile> byOrgan;
        static int[] Ints(XmlElement e, string name)
        {
            string raw = e.GetAttribute(name);
            return raw == "" ? new int[0] : raw.Split(',').Select(s => int.Parse(s.Trim())).ToArray();
        }
        static int Int(XmlElement e, string name) { return int.Parse(e.GetAttribute(name)); }
        public static IEnumerable<LawProfile> All { get { Load(); return profiles.Values; } }
        public static LawProfile Profile(string id) { Load(); LawProfile p; return id != null && profiles.TryGetValue(id, out p) ? p : null; }
        public static LawProfile ForOrgan(string organId) { Load(); LawProfile p; return organId != null && byOrgan.TryGetValue(organId, out p) ? p : null; }
        public static int Count { get { Load(); return profiles.Count; } }
        static void Load()
        {
            if (profiles != null) return;
            var map = new Dictionary<string, LawProfile>(); var organs = new Dictionary<string, LawProfile>();
            var files = DataManager.GetXMLFilesWithRoot("qebEvolution");
            if (files.Count != 1) throw new InvalidOperationException("Exactly one QEB catalog required.");
            var doc = new XmlDocument(); doc.Load(files[0].Path);
            var abilities = new Dictionary<string, XmlElement>();
            foreach (XmlElement a in doc.SelectNodes("/qebEvolution/abilities/ability")) abilities[a.GetAttribute("Id")] = a;
            var mutations = new Dictionary<string, XmlElement>();
            foreach (XmlElement m in doc.SelectNodes("/qebEvolution/mutations/mutation")) mutations[m.GetAttribute("Id")] = m;
            foreach (XmlElement e in doc.SelectNodes("/qebEvolution/laws/law"))
            {
                var p = new LawProfile
                {
                    Id = e.GetAttribute("Id"), Kind = e.GetAttribute("Kind"), Organ = e.GetAttribute("Organ"), Lineage = e.GetAttribute("Lineage"), Primary = e.GetAttribute("Primary"),
                    Alignment = e.GetAttribute("Alignment"), Primitive = e.GetAttribute("Primitive"), Damage = e.GetAttribute("Damage"), Save = e.GetAttribute("Save"), Ward = e.GetAttribute("Ward"),
                    Name = e.GetAttribute("Name"), UltName = e.GetAttribute("UltName"), Law = e.GetAttribute("Law"), Defense = e.GetAttribute("Defense"), Stage4 = e.GetAttribute("Stage4"),
                    Enhanced = e.GetAttribute("Enhanced"), PassiveText = e.GetAttribute("Passive"), Ancestry = e.GetAttribute("Ancestry"), Counterplay = e.GetAttribute("Counterplay"),
                    Awakening = e.GetAttribute("Awakening"), UltSolo = e.GetAttribute("UltSolo"), UltAssist = e.GetAttribute("UltAssist"), Grounded = e.GetAttribute("Grounded") == "1",
                    DC = Ints(e, "DC"), Reach = Ints(e, "Reach"), Cells = Ints(e, "Cells"), Caps = Ints(e, "Caps"), Beats = Ints(e, "Beats"), Low = Ints(e, "Low"), High = Ints(e, "High"), Cooldown = Ints(e, "Cooldown"),
                    PassiveReach = Int(e, "PassiveReach"), PassiveInterval = Int(e, "PassiveInterval"), PassiveCap = Int(e, "PassiveCap"), PassiveLow = Int(e, "PassiveLow"), PassiveHigh = Int(e, "PassiveHigh"),
                    UltReach = Int(e, "UltReach"), UltCap = Int(e, "UltCap"), UltCells = Int(e, "UltCells"), UltLow = Int(e, "UltLow"), UltHigh = Int(e, "UltHigh"),
                    AssistReach = Int(e, "AssistReach"), AssistCap = Int(e, "AssistCap"), AssistCells = Int(e, "AssistCells"), AssistLow = Int(e, "AssistLow"), AssistHigh = Int(e, "AssistHigh")
                };
                p.Key = p.Id.Substring("qeb.p.".Length);
                // M4b K-1: a damage string outside the type table (only new-lineage rows: "Holy", "Heat/Cold", ...) is
                // normalized once here with a logged catalog warning; table strings (every historical row) are untouched.
                if (!QebWorld.KnownType(p.Damage)) p.Damage = QebMechanics.NormalizeType(p.Damage, p.Id);
                foreach (var v in e.GetAttribute("Verbs").Split(',')) if (v != "") p.Verbs.Add(v);
                foreach (var v in e.GetAttribute("AncestryVerbs").Split(',')) if (v != "") p.AncestryVerbs.Add(v);
                if (p.Reach.Length != 3 || p.Cells.Length != 3 || p.Caps.Length != 3 || p.Beats.Length != 3 || p.Low.Length != 3 || p.High.Length != 3 || p.Cooldown.Length != 3 || p.DC.Length != 3)
                    throw new InvalidOperationException("Law stage envelope incomplete: " + p.Id);
                if (!ApexShapes.Known(p.Primitive)) throw new InvalidOperationException("Unknown law primitive " + p.Primitive + " for " + p.Id);
                XmlElement organ;
                if (!mutations.TryGetValue(p.Organ, out organ) || organ.GetAttribute("Kind") != "law" || organ.GetAttribute("Profile") != p.Id) throw new InvalidOperationException("Law organ ownership mismatch: " + p.Id);
                var ids = organ.GetAttribute("Techniques").Split(',');
                if (ids.Length != 5) throw new InvalidOperationException("Law organ needs five actions: " + p.Organ);
                for (int i = 0; i < 5; i++)
                {
                    XmlElement a;
                    if (!abilities.TryGetValue(ids[i], out a) || a.GetAttribute("Owner") != p.Organ || a.GetAttribute("Slot") != Slots[i]) throw new InvalidOperationException("Law action ownership mismatch: " + ids[i]);
                    var t = new LawTechnique
                    {
                        Id = ids[i], Name = a.GetAttribute("Name"), Slot = Slots[i], Damage = a.GetAttribute("Damage"), Icon = a.GetAttribute("Icon"), Effect = a.GetAttribute("Effect"), Counterplay = a.GetAttribute("Counterplay"),
                        Unlock = Int(a, "Unlock"), Energy = Int(a, "Energy"), Stages = Ints(a, "Stages"), Low = Ints(a, "Low"), High = Ints(a, "High"), Reach = Ints(a, "Reach"), Caps = Ints(a, "Caps"),
                        Pool = Ints(a, "Pool"), Step = Ints(a, "Step")
                    };
                    if (i == 2) { t.DomainCooldown = Ints(a, "Cooldown"); t.Cooldown = t.DomainCooldown[0]; } else t.Cooldown = Int(a, "Cooldown");
                    t.AssistCooldown = a.HasAttribute("AssistCooldown") ? Int(a, "AssistCooldown") : t.Cooldown;
                    if (i < 4 && (t.Energy <= 0 || t.Cooldown <= 0)) throw new InvalidOperationException("Law action cost missing: " + t.Id);
                    // M4b K-5: only rows that carry Mechanic (none of the historical rows do). A bad row disables its own
                    // technique (MechError, refused at cast with the reason) instead of failing every law profile.
                    t.Mechanic = a.GetAttribute("Mechanic").Trim();
                    if (t.Mechanic != "")
                    {
                        try { t.Mech = QebMechTech.FromXml(a, i < 4); t.Mech.Law = true; QebMechCatalog.Remember(t.Mech); }
                        catch (Exception x) { t.Mech = null; t.MechError = x.Message; MetricsManager.LogWarning("QEB law mechanic row " + t.Id + " disabled: " + x.Message); }
                    }
                    p.Techniques[i] = t;
                    p.Commands[i] = "qeb.cmd.law." + p.Key + "." + Slots[i];
                    var row = i == 2 || i == 3 ? e : null;
                    p.Policy[i] = QebDomain.ReadPolicy(a, "Policy", QebDomain.ReadPolicy(row, i == 3 ? "UltPolicy" : "Policy", QebDomain.ReadPolicy(row, "Policy", QebDomain.DefaultPolicy(i, p.Damage))));
                    p.Terrain[i] = QebDomain.ReadInt(a, "Terrain", QebDomain.ReadInt(row, i == 3 ? "UltTerrain" : "Terrain", QebDomain.ReadInt(row, "Terrain", QebDomain.DefaultTerrain(i, p.Damage))));
                }
                p.Policy[4] = QebDomain.ReadPolicy(e, "PassivePolicy", p.Policy[4]);
                p.Pierce = QebDomain.ReadFlag(e, "Pierce", QebDomain.DefaultPierce(p.Lineage, p.Damage));
                p.Follow = QebDomain.ReadFollow(e, QebDomain.DefaultFollow(p.Lineage));
                map.Add(p.Id, p); organs.Add(p.Organ, p);
            }
            profiles = map; byOrgan = organs;
        }
    }

    // ------------------------------------------------------------------------------
    // Geometry: the DOMAIN_GEOMETRY_CONTRACT primitives in a local frame O + xE + yF,
    // E the facing octant, F its clockwise perpendicular.
    // Legacy shapes (part 1 signature, part 2 ultimate fronts): every cell is in-zone, non-solid and LOS-clear
    // from O. Territory shapes (part 0, v0.5.0 Domain discs, DL-07): the primitive is an internal role pattern
    // inside the disc (cells inside the disc, solid or not; lines do not stop at walls because creature effects
    // test LOS per cell later), then every other disc cell gets the Body role. v0.4 Safe escape reservation,
    // Safe refuge cells and the HasEscape trimming are removed; former Safe cells keep the Body role.
    // ------------------------------------------------------------------------------
    public sealed class LawFrame
    {
        public Cell O; public int Ex, Ey, Fx, Fy; public int R;
        public LawFrame(Cell origin, double facing, int reach) { Set(origin, facing, reach); }
        // Re-aim in place (caster-following discs rebuild every beat without allocating a frame).
        public LawFrame Set(Cell origin, double facing, int reach)
        {
            O = origin; R = Math.Max(2, reach);
            int oct = (int)Math.Round(facing / (Math.PI / 4));
            Ex = Math.Sign((int)Math.Round(Math.Cos(oct * Math.PI / 4) * 2)); Ey = Math.Sign((int)Math.Round(Math.Sin(oct * Math.PI / 4) * 2));
            if (Ex == 0 && Ey == 0) Ex = 1;
            Fx = -Ey; Fy = Ex;
            return this;
        }
        public Cell At(int x, int y)
        {
            int cx = O.X + x * Ex + y * Fx, cy = O.Y + x * Ey + y * Fy;
            var c = ApexGeo.At(O.ParentZone, cx, cy);
            if (c == null || ApexGeo.Dist(c, O) > R + 1) return null;
            return c;
        }
    }

    public static class ApexShapes
    {
        static readonly HashSet<string> known = new HashSet<string> { "basins", "vents", "ramparts", "circuit", "fork", "aisles", "orbits", "wave", "fans", "vanes", "spokes", "plates", "wells" };
        public static bool Known(string p) { return known.Contains(p); }
        // Constant tables and one scratch buffer: Build allocates nothing (caster-following discs rebuild per beat;
        // the game is single-threaded and Build is never re-entered).
        static readonly int[] RampartGaps = { 0, 1, -1 }, VaneDirs = { 1, 0, 0, 1, -1, 0, 0, -1 };
        static readonly int[] Scratch = new int[12];

        // v0.5.0 (K3, DL-08): the same acceptance as before; a preview shape (Rejected sink) also learns why a
        // legacy cell was refused (solid, or no clear line from O). Territory cells outside the disc are not reasons.
        static bool Ok(ApexShape s, LawFrame f, Cell c)
        {
            if (c == null) return false;
            if (s.Territory) return QebDomain.InDisc(c.X - f.O.X, c.Y - f.O.Y, f.R);
            if (c == f.O) return false;
            if (c.IsSolid()) { s.Reject(c, ApexShape.RejSolid); return false; }
            if (!ApexGeo.Clear(f.O, c)) { s.Reject(c, ApexShape.RejSight); return false; }
            return true;
        }
        static void Put(ApexShape s, LawFrame f, int x, int y, byte role) { var c = f.At(x, y); if (Ok(s, f, c)) s.Add(c, role); }
        static void Line(ApexShape s, LawFrame f, int x0, int y0, int x1, int y1, byte role)
        {
            int n = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            for (int i = 0; i <= n; i++)
            {
                int x = n == 0 ? x0 : (int)Math.Round(x0 + (x1 - x0) * (double)i / n), y = n == 0 ? y0 : (int)Math.Round(y0 + (y1 - y0) * (double)i / n);
                var c = f.At(x, y);
                if (c == null || (!s.Territory && c.IsSolid()))   // legacy shapes never trace through walls
                {
                    if (c != null && s.Rejected != null)   // preview: the wall, then the rest of the line behind it
                        for (int k = i; k <= n; k++) { var r = f.At(n == 0 ? x0 : (int)Math.Round(x0 + (x1 - x0) * (double)k / n), n == 0 ? y0 : (int)Math.Round(y0 + (y1 - y0) * (double)k / n)); if (r != null) s.Reject(r, k == i ? ApexShape.RejSolid : ApexShape.RejBehind); }
                    return;
                }
                if (Ok(s, f, c)) s.Add(c, role);
            }
        }
        static void Blob(ApexShape s, LawFrame f, int x, int y, int r, byte role) { for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) Put(s, f, x + dx, y + dy, role); }

        // v0.4 diagnostic kept for old harnesses only: true when an adjacent open cell lies outside the shape or on
        // Body ground. v0.5.0 never trims shapes with it (DL-07: no mandatory artificial escape gaps).
        public static bool HasEscape(ApexShape s, Cell o)
        {
            foreach (var c in o.GetLocalAdjacentCells())
                if (c != null && !c.IsSolid() && (!s.Contains(c) || s.Role(c) == ApexShape.Body)) return true;
            return false;
        }

        // A v0.5.0 Domain disc: pattern roles of the primitive (oriented by the frame) inside a territory of
        // radius f.R centred on f.O, then Body on every remaining disc cell.
        public static void BuildDisc(ApexShape s, string primitive, LawFrame f, int stage)
        {
            Build(s, primitive, f, stage, 0);
            QebDomain.Fill(s);
        }

        // part: 0 = full Domain pattern, 1 = signature (first two roles only), 2 = ultimate fronts.
        public static void Build(ApexShape s, string primitive, LawFrame f, int stage, int part)
        {
            int R = f.R, h = Math.Max(2, R / 2);
            bool s4 = stage >= 4 && part == 0, s5 = stage >= 5 && part == 0;
            switch (primitive)
            {
                case "basins":
                    Put(s, f, h, 0, ApexShape.Node); Blob(s, f, h, 0, 1, ApexShape.Main);
                    Line(s, f, 1, 0, h - 1, 0, ApexShape.Main);
                    if (part == 1) break;
                    Put(s, f, h, 2, ApexShape.Node); Put(s, f, h, -2, ApexShape.Node); Blob(s, f, h, 2, 1, ApexShape.Main); Blob(s, f, h, -2, 1, ApexShape.Main);
                    if (s4) { Line(s, f, h + 1, 0, R, 0, ApexShape.Second); Put(s, f, R, 0, ApexShape.Node); }
                    if (s5) { Line(s, f, h + 1, 2, R, 3, ApexShape.Second); Line(s, f, h + 1, -2, R, -3, ApexShape.Second); }
                    break;
                case "vents":
                    Line(s, f, 1, 1, R, 1, ApexShape.Main); Line(s, f, 1, -1, R, -1, ApexShape.Main);
                    for (int x = 2; x <= R; x += 2) { Put(s, f, x, 1, ApexShape.Node); if (part != 1) Put(s, f, x, -1, ApexShape.Node); }
                    if (part == 1) break;
                    if (s4) { Line(s, f, h, 3, R, 3, ApexShape.Second); Put(s, f, R, 3, ApexShape.Node); }
                    if (s5) { Line(s, f, h, -3, R, -3, ApexShape.Second); Line(s, f, R, -3, R, 3, ApexShape.Cross); }
                    break;
                case "ramparts":
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            if (part == 1 && i == 2) break;
                            int xw = i == 0 ? 2 : i == 1 ? h + 1 : R, gap = RampartGaps[i];
                            for (int y = -2; y <= 2; y++) if (y != gap) Put(s, f, xw, y, ApexShape.Main);   // the gap keeps Body
                            Put(s, f, xw, gap == 0 ? 2 : -gap * 2, ApexShape.Node);
                        }
                        if (part == 1) break;
                        if (s4) for (int y = -2; y <= 2; y++) if (y != 0) Put(s, f, -2, y, ApexShape.Second);
                        if (s5) { Line(s, f, 2, 3, R, 3, ApexShape.Cross); Line(s, f, 2, -3, R - 2, -3, ApexShape.Second); }
                    }
                    break;
                case "circuit":
                    {
                        var pts = Scratch; pts[0] = 1; pts[1] = 0; pts[2] = 2; pts[3] = 2; pts[4] = R - 1; pts[5] = 1; pts[6] = R; pts[7] = -1; pts[8] = R - 2; pts[9] = -2; pts[10] = 2; pts[11] = -1;
                        int segs = part == 1 ? 2 : 5;
                        for (int i = 0; i < segs; i++) Line(s, f, pts[2 * i], pts[2 * i + 1], pts[2 * i + 2], pts[2 * i + 3], ApexShape.Main);
                        for (int i = 0, n = part == 1 ? 3 : 6; i < n; i++) Put(s, f, pts[2 * i], pts[2 * i + 1], ApexShape.Node);
                        if (part == 1) break;
                        if (s4) Line(s, f, 2, 2, R - 2, -2, ApexShape.Second);
                        if (s5) Line(s, f, R + 1, -3, R + 1, 3, ApexShape.Cross);
                    }
                    break;
                case "fork":
                    Line(s, f, 1, 0, h, 0, ApexShape.Main); Put(s, f, h, 0, ApexShape.Node);
                    Line(s, f, h, 0, R, 2, ApexShape.Main); Put(s, f, R, 2, ApexShape.Node);
                    if (part == 1) break;
                    Line(s, f, h, 0, R, -2, ApexShape.Main); Put(s, f, R, -2, ApexShape.Node);
                    if (s4) { Line(s, f, h, 0, 2, 3, ApexShape.Second); Line(s, f, h, 0, 2, -3, ApexShape.Second); }
                    if (s5) Line(s, f, R, 2, R, -2, ApexShape.Cross);
                    break;
                case "aisles":
                    Line(s, f, 2, 2, R - 1, 2, ApexShape.Main); Put(s, f, 2, 2, ApexShape.Node); Put(s, f, R - 1, 2, ApexShape.Node);
                    if (part == 1) break;
                    Line(s, f, 2, -2, R - 1, -2, ApexShape.Main); Put(s, f, 2, -2, ApexShape.Node); Put(s, f, R - 1, -2, ApexShape.Node);
                    // v0.4 centre-aisle refuge removed: the aisle keeps the Body role.
                    if (s4) { Put(s, f, h, 2, ApexShape.Node); Put(s, f, h, -2, ApexShape.Node); Line(s, f, 2, 3, R - 1, 3, ApexShape.Second); }
                    if (s5) { Line(s, f, 2, -3, R - 1, -3, ApexShape.Second); Put(s, f, R + 1, 0, ApexShape.Node); }
                    break;
                case "orbits":
                    {
                        double a0 = Math.Atan2(f.Ey, f.Ex);
                        ApexGeo.ArcGap(s, f.O, h, a0 - 1.9, 3.8, ApexShape.Main, a0, 0.22);   // the gate keeps Body (v0.4: Safe)
                        if (part == 1) break;
                        ApexGeo.ArcGap(s, f.O, R, a0 - 1.7, 3.4, ApexShape.Main, a0, 0.22);
                        Put(s, f, 0, h, ApexShape.Node); Put(s, f, 0, -h, ApexShape.Node);
                        if (s4) ApexGeo.Arc(s, f.O, Math.Max(2, h - 1), a0 + 0.6, 2.6, ApexShape.Second);
                        if (s5) Line(s, f, h + 1, 1, R - 1, 1, ApexShape.Cross);
                    }
                    break;
                case "wave":
                    Line(s, f, 1, 0, h, 1, ApexShape.Main); Line(s, f, h, 1, R, -1, ApexShape.Main);
                    if (part == 1) break;
                    Put(s, f, h, 1, ApexShape.Node); Put(s, f, R, -1, ApexShape.Node);
                    if (s4) { Line(s, f, R, 1, h, -1, ApexShape.Second); Line(s, f, h, -1, 1, -2, ApexShape.Second); }
                    if (s5) { Line(s, f, 1, -3, R, -3, ApexShape.Cross); }
                    break;
                case "fans":
                    for (int x = 1; x <= R; x++)
                        for (int y = 1; y <= 3; y++)
                            if (y * R <= 3 * x + R / 2 && y * R >= x)
                            { Put(s, f, x, y, ApexShape.Main); if (part != 1) Put(s, f, x, -y, ApexShape.Main); }
                    Put(s, f, R, 2, ApexShape.Node);
                    if (part == 1) break;
                    Put(s, f, R, -2, ApexShape.Node);
                    if (s4) for (int x = h; x <= R; x++) Put(s, f, x, 4, ApexShape.Second);
                    if (s5) for (int x = h; x <= R; x++) Put(s, f, x, -4, ApexShape.Cross);
                    break;
                case "vanes":
                    {
                        int arms = part == 1 ? 2 : 4;
                        for (int i = 0; i < arms; i++)
                        {
                            int dx = VaneDirs[2 * i], dy = VaneDirs[2 * i + 1], len = i == 2 ? Math.Max(2, h) : R;
                            Line(s, f, dx, dy, dx * len, dy * len, i == 3 && part != 1 ? ApexShape.Second : ApexShape.Main);   // v0.4 refuge arm -> Second
                            Put(s, f, 2 * dx - dy, 2 * dy + dx, ApexShape.Node); Put(s, f, 2 * dx + dy, 2 * dy - dx, ApexShape.Main);
                        }
                        if (part == 1) break;
                        if (s4) { Put(s, f, 2, 2, ApexShape.Second); Put(s, f, -2, 2, ApexShape.Second); Put(s, f, 2, -2, ApexShape.Second); }
                        if (s5) { Line(s, f, 3, 3, h + 2, h + 2, ApexShape.Cross); Line(s, f, 3, -3, h + 2, -h - 2, ApexShape.Cross); }
                    }
                    break;
                case "spokes":
                    Line(s, f, 1, 0, R, 0, ApexShape.Main); Line(s, f, 1, 1, R, 2, ApexShape.Main);
                    Put(s, f, h, 0, ApexShape.Node);
                    if (part == 1) break;
                    Line(s, f, 1, -1, R, -2, ApexShape.Main); Put(s, f, h, 1, ApexShape.Node); Put(s, f, h, -1, ApexShape.Node);
                    if (s4) Line(s, f, h, 1, 2, -2, ApexShape.Second);
                    if (s5) { Line(s, f, -1, 1, -2, 2, ApexShape.Second); Put(s, f, R + 1, 0, ApexShape.Node); Line(s, f, h, 3, R, 3, ApexShape.Cross); }
                    break;
                case "plates":
                    {
                        var c3 = Scratch; c3[0] = 2; c3[1] = -2; c3[2] = h; c3[3] = 0; c3[4] = R - 1; c3[5] = 2;
                        for (int i = 0; i < (part == 1 ? 2 : 3); i++)
                        {
                            for (int dx = 0; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) Put(s, f, c3[2 * i] + dx, c3[2 * i + 1] + dy, ApexShape.Main);
                            Put(s, f, c3[2 * i], c3[2 * i + 1], ApexShape.Node);
                        }
                        if (part == 1) break;
                        if (s4) Line(s, f, h, 1, R - 1, 3, ApexShape.Second);
                        if (s5) { Line(s, f, 3, -2, h, -1, ApexShape.Cross); Put(s, f, R, -2, ApexShape.Node); }
                    }
                    break;
                case "wells":
                    {
                        var c3 = Scratch; c3[0] = 2; c3[1] = 0; c3[2] = h; c3[3] = -2; c3[4] = R - 1; c3[5] = 2;
                        for (int i = 0; i < (part == 1 ? 2 : 3); i++) { Blob(s, f, c3[2 * i], c3[2 * i + 1], i == 0 ? 1 : 2, ApexShape.Main); Put(s, f, c3[2 * i], c3[2 * i + 1], ApexShape.Node); }
                        if (part == 1) break;
                        if (s4) Line(s, f, R - 1, 2, R + 1, 4, ApexShape.Second);   // v0.4 Safe spillway -> Second
                        if (s5) { Line(s, f, 2, 0, h, -2, ApexShape.Second); Line(s, f, h, -2, R - 1, 2, ApexShape.Cross); }
                    }
                    break;
            }
        }
    }

    // ------------------------------------------------------------------------------
    // Native adjudication shared by every law. Damage uses ApexCombat.Strike (native
    // penetration/mental armor/resistance, attribution Owner=Attacker=Source=caster).
    // Control uses the installed native saving throw GameObject.MakeSave(stat, DC,
    // attacker) (XRL.World.GameObject.MakeSave, decompiled build 2.0.211.57); a passed
    // save negates control. Control is a finite one-turn QebApexHinder, never a stun.
    // ------------------------------------------------------------------------------
    public static class LawCombat
    {
        public static bool Save(GameObject actor, GameObject target, string stat, int dc, string vs)
        {
            try { return target.MakeSave(stat, dc, actor, null, vs, Source: actor); }
            catch (Exception e) { MetricsManager.LogInfo("QEB law save fallback: " + e.Message); return XRL.Rules.Stat.Random(1, 20) + (target.Stat(stat) - 16) / 2 >= dc; }
        }
        // Rider by the law's save attribute and alignment. Returns true when control applied.
        public static bool Control(GameObject actor, GameObject target, LawProfile p, int stage, string label, int bonusDC = 0)
        {
            if (!ApexCombat.Alive(target) || target.IsImportant() || QebWorld.NpcSpares(actor, target)) return false;   // v0.6.3.1: re-validated when the rider resolves
            if (Save(actor, target, p.Save, p.SaveDC(Math.Max(3, stage)) + bonusDC, p.Name)) return false;
            string kind = (p.Holy ? "Sealed by " : p.Demonic ? "Indebted to " : "Bound by ") + label;
            bool seal = p.Has("seal");
            switch (p.Save)
            {
                case "Agility": return ApexCombat.Hinder(actor, target, kind, 1, move: seal ? 35 : 25);
                case "Strength": return ApexCombat.Hinder(actor, target, kind, 1, av: -2, move: 10);
                case "Toughness": return ApexCombat.Hinder(actor, target, kind, 1, av: -2, dv: seal ? -1 : 0);
                case "Willpower": return ApexCombat.Hinder(actor, target, kind, 1, ma: -2, dv: seal ? -1 : 0);
                default: return ApexCombat.Hinder(actor, target, kind, 1, dv: -2);
            }
        }
        // Flight policy: grounded laws never touch airborne actors; directed laws may damage
        // visible airborne hostiles but never displace them.
        public static bool Eligible(LawProfile p, GameObject t, bool movement)
        {
            if (!ApexCombat.Alive(t)) return false;
            if (t.IsFlying && (p.Grounded || movement)) return false;
            return true;
        }
        // v0.5.0 (K3): the checked path alone (pure: no movement), for the AoE preview of starter steps.
        public static bool PathExists(GameObject actor, Cell target, int range) { return FindPath(actor, target, range) != null; }
        static List<Cell> FindPath(GameObject actor, Cell target, int range)
        {
            if (target == null || actor.CurrentCell == null || target.ParentZone != actor.CurrentCell.ParentZone || !target.IsEmptyFor(actor) || !actor.HasLOSTo(target)) return null;
            var queue = new Queue<Cell>(); var previous = new Dictionary<Cell, Cell>(); var depth = new Dictionary<Cell, int>();
            var start = actor.CurrentCell; queue.Enqueue(start); previous[start] = null; depth[start] = 0;
            while (queue.Count > 0 && !previous.ContainsKey(target))
            {
                var c = queue.Dequeue(); if (depth[c] >= range) continue;
                foreach (var next in c.GetLocalAdjacentCells())
                {
                    if (next.ParentZone != start.ParentZone || previous.ContainsKey(next) || !next.IsEmptyFor(actor) || next.IsSolidFor(actor) || !actor.HasLOSTo(next)) continue;
                    previous[next] = c; depth[next] = depth[c] + 1; queue.Enqueue(next);
                }
            }
            if (!previous.ContainsKey(target)) return null;
            var steps = new List<Cell>(); for (var c = target; c != start; c = previous[c]) steps.Add(c); steps.Reverse();
            return steps;
        }
        public static bool SafePath(GameObject actor, Cell target, int range)
        {
            var steps = FindPath(actor, target, range); if (steps == null) return false;
            bool moved = false;
            foreach (var step in steps)
            {
                if (!step.IsEmptyFor(actor)) break;
                string direction = actor.CurrentCell.GetDirectionFromCell(step);
                if (!actor.Move(direction, Forced: false, System: false, IgnoreGravity: false, NoStack: true, AllowDashing: false, DoConfirmations: true, EnergyCost: 0)) break;
                moved = true;
                if (actor.CurrentCell != step) break;
            }
            return moved;
        }
        public static string TokenFamily(Damage d)
        {
            if (d == null) return null;
            if (d.IsHeatDamage()) return "Heat"; if (d.IsColdDamage()) return "Cold"; if (d.IsAcidDamage()) return "Acid"; if (d.IsElectricDamage()) return "Electric";
            if (d.HasAttribute("Mental")) return "Mental"; if (d.HasAttribute("Poison")) return "Poison";
            return "Physical";
        }
    }
}
