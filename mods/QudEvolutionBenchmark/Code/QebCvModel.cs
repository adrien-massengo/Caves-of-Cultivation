// v0.9.1 Cultivation Scriptures - the data model and the XML parser (schema 2). BCL types only (no game types), so tests/v091/unit
// compiles this file with QebCvMath.cs and parses the shipped Cultivation.xml with exactly the code the game runs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Xml;

namespace QudEvolutionBenchmark
{
    public sealed class QebCvRealm { public int Index; public string Id, Name, Short, Glyph, Color; public int Level; public int ResistPct; }
    public sealed class QebCvTalent { public int Index; public string Id, Name, Text; public double Absorb = 1, Capacity = 1; public int Chance, Weight; }
    public sealed class QebCvGrade { public int Index; public string Id, Name; public double Absorb = 1, Refine = 1, Capacity = 1; public int Chance, Ceiling; }
    public sealed class QebCvQuality { public int Index; public string Name; public double Mult = 1; }
    public sealed class QebCvSpec { public string Id, Label; public double Absorb = 1, Refine = 1, Offense = 1, Durability = 1; }
    public sealed class QebCvElement { public string Id, Stat, Label; }
    /// <summary>A reusable scripture property (explicit effect definition). Cls F: counts toward the grade comparison (capped per grade); S: passive, bounded.</summary>
    public sealed class QebCvProp { public string Id, Cls, Dim, Unit, Label, Text, Stat; public string Describe(double v) { return Text.Replace("{v}", v.ToString("0.##", CultureInfo.InvariantCulture)); } }
    public sealed class QebCvMastery { public int Index; public string Id, Name; public double Pts, Absorb = 1, Refine = 1, Capacity = 1; public int Chance; }
    public sealed class QebCvAcq { public string Scripture, Type, Realm; public double Chance; }
    public sealed class QebCvScripture
    {
        public string Id, Name, Element, Spec, Sect, Source, Text, Blueprint, Tile, Tags, Req; public int Grade;
        public bool Kept;        // v0.9.6: the legacy of an ancient inheritance; nothing draws it by chance
        public bool Starter;     // introductory scripture of its sect (grade 0) or an independent starter wanderers may choose
        public Dictionary<string, double> Props = new Dictionary<string, double>();
        public double Prop(string id) { double v; return Props.TryGetValue(id, out v) ? v : 0.0; }
    }
    public sealed class QebCvOrigin { public string Id, Name, Sect, Subtype, Text, Tile; public int Stage; }

    /// <summary>The fundamental capabilities of a scripture under stated conditions: what the grade comparison is about.</summary>
    public struct QebCvFund { public double Absorb, Refine, Capacity; public int Chance, Ceiling; public double Overall { get { return Absorb * Refine * Capacity; } } }

    public sealed class QebCvModel
    {
        public int Schema;
        public QebCvRules Rules = new QebCvRules();
        public List<QebCvRealm> Realms = new List<QebCvRealm>();
        public List<QebCvTalent> Talents = new List<QebCvTalent>();
        public List<QebCvGrade> Grades = new List<QebCvGrade>();
        public List<QebCvQuality> Qualities = new List<QebCvQuality>();
        public Dictionary<string, QebCvSpec> Specs = new Dictionary<string, QebCvSpec>();
        public Dictionary<string, QebCvElement> Elements = new Dictionary<string, QebCvElement>();
        public Dictionary<string, QebCvProp> Props = new Dictionary<string, QebCvProp>();
        public List<QebCvMastery> Mastery = new List<QebCvMastery>();
        public List<QebCvScripture> Scriptures = new List<QebCvScripture>();
        public List<QebCvOrigin> Origins = new List<QebCvOrigin>();
        public List<QebCvAcq> Acq = new List<QebCvAcq>();
        public Dictionary<string, double[]> Caps = new Dictionary<string, double[]>();      // absorb, refine, capacity, chance: max total per grade
        public Dictionary<string, double> Bounds = new Dictionary<string, double>();         // absolute ceilings of the passive properties
        public double[] GradeFactor = { 1, 1, 1, 1 }, InsightPts = { 10, 30, 80, 200, 500, 1200 };
        public double[] StudyTurns = { 40, 90, 180, 360 }, StudyTalent = { 1, 1, 1, 1 }; public int[] StudyMinMajor = { 0, 0, 1, 2 }, StudyRecMajor = { 0, 1, 2, 3 };

        Dictionary<string, QebCvScripture> byId;
        public QebCvScripture Scripture(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (byId == null) { var all = new Dictionary<string, QebCvScripture>(); foreach (var s in Scriptures) all[s.Id] = s; byId = all; }   // complete before another thread sees it
            QebCvScripture r; return byId.TryGetValue(id, out r) ? r : null;
        }
        public QebCvOrigin Origin(string id) { foreach (var o in Origins) if (o.Id == id) return o; return null; }
        public QebCvOrigin OriginBySubtype(string subtype) { foreach (var o in Origins) if (o.Subtype == subtype) return o; return null; }
        public QebCvTalent Talent(string id) { foreach (var t in Talents) if (t.Id == id) return t; return null; }

        static double D(XmlElement e, string a, double d) { string v = e.GetAttribute(a); return v.Length == 0 ? d : double.Parse(v, CultureInfo.InvariantCulture); }
        static int I(XmlElement e, string a, int d) { string v = e.GetAttribute(a); return v.Length == 0 ? d : int.Parse(v, CultureInfo.InvariantCulture); }
        static double[] DL(string s) { var p = s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries); var v = new double[p.Length]; for (int i = 0; i < p.Length; i++) v[i] = double.Parse(p[i].Trim(), CultureInfo.InvariantCulture); return v; }
        static int[] IL(string s) { var d = DL(s); var v = new int[d.Length]; for (int i = 0; i < d.Length; i++) v[i] = (int)d[i]; return v; }

        public static Dictionary<string, double> ParseProps(string s)
        {
            var r = new Dictionary<string, double>();
            foreach (var part in (s ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int k = part.IndexOf('='); if (k <= 0) throw new InvalidOperationException("Bad property '" + part + "'.");
                r[part.Substring(0, k)] = double.Parse(part.Substring(k + 1), CultureInfo.InvariantCulture);
            }
            return r;
        }

        public static QebCvModel Parse(XmlDocument doc)
        {
            var m = new QebCvModel();
            var root = doc.DocumentElement;
            if (root == null || root.Name != "qebCultivation") throw new InvalidOperationException("Not a qebCultivation file.");
            m.Schema = I(root, "SchemaVersion", 0);
            if (m.Schema != 2) throw new InvalidOperationException("Unknown qebCultivation schema " + m.Schema + ".");
            foreach (XmlNode n in root.ChildNodes)
            {
                var e = n as XmlElement; if (e == null) continue;
                switch (e.Name)
                {
                    case "rules": ParseRules(m.Rules, e); break;
                    case "realm":
                        m.Realms.Add(new QebCvRealm { Index = I(e, "Index", m.Realms.Count), Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Short = e.GetAttribute("Short"),
                            Level = I(e, "Level", 0), Glyph = e.GetAttribute("Glyph"), Color = e.GetAttribute("Color"), ResistPct = I(e, "ResistPct", 0) });
                        break;
                    case "talent":
                        m.Talents.Add(new QebCvTalent { Index = m.Talents.Count, Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Text = e.GetAttribute("Text"), Absorb = D(e, "Absorb", 1),
                            Capacity = D(e, "Capacity", 1), Chance = I(e, "Chance", 0), Weight = I(e, "Weight", 1) });
                        break;
                    case "grade":
                        m.Grades.Add(new QebCvGrade { Index = m.Grades.Count, Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Absorb = D(e, "Absorb", 1), Refine = D(e, "Refine", 1),
                            Capacity = D(e, "Capacity", 1), Chance = I(e, "Chance", 0), Ceiling = I(e, "Ceiling", 6) });
                        break;
                    case "quality": m.Qualities.Add(new QebCvQuality { Index = m.Qualities.Count, Name = e.GetAttribute("Name"), Mult = D(e, "Mult", 1) }); break;
                    case "spec":
                        m.Specs[e.GetAttribute("Id")] = new QebCvSpec { Id = e.GetAttribute("Id"), Label = e.GetAttribute("Label"), Absorb = D(e, "Absorb", 1), Refine = D(e, "Refine", 1),
                            Offense = D(e, "Offense", 1), Durability = D(e, "Durability", 1) };
                        break;
                    case "element": m.Elements[e.GetAttribute("Id")] = new QebCvElement { Id = e.GetAttribute("Id"), Stat = e.GetAttribute("Stat"), Label = e.GetAttribute("Label") }; break;
                    case "prop":
                        m.Props[e.GetAttribute("Id")] = new QebCvProp { Id = e.GetAttribute("Id"), Cls = e.GetAttribute("Cls"), Dim = e.GetAttribute("Dim"), Unit = e.GetAttribute("Unit"),
                            Label = e.GetAttribute("Label"), Text = e.GetAttribute("Text"), Stat = e.GetAttribute("Stat") };
                        break;
                    case "caps":
                        m.Caps["absorb"] = DL(e.GetAttribute("Absorb")); m.Caps["refine"] = DL(e.GetAttribute("Refine")); m.Caps["capacity"] = DL(e.GetAttribute("Capacity")); m.Caps["chance"] = DL(e.GetAttribute("Chance"));
                        foreach (XmlAttribute a in e.Attributes) if (a.Name != "Absorb" && a.Name != "Refine" && a.Name != "Capacity" && a.Name != "Chance") m.Bounds[a.Name.ToLowerInvariant()] = double.Parse(a.Value, CultureInfo.InvariantCulture);
                        break;
                    case "masteryrules": m.GradeFactor = DL(e.GetAttribute("GradeFactor")); m.InsightPts = DL(e.GetAttribute("InsightPts")); break;
                    case "mastery":
                        m.Mastery.Add(new QebCvMastery { Index = m.Mastery.Count, Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Pts = D(e, "Pts", 0), Absorb = D(e, "Absorb", 1),
                            Refine = D(e, "Refine", 1), Capacity = D(e, "Capacity", 1), Chance = I(e, "Chance", 0) });
                        break;
                    case "study":
                        m.StudyTurns = DL(e.GetAttribute("Turns")); m.StudyMinMajor = IL(e.GetAttribute("MinMajor")); m.StudyRecMajor = IL(e.GetAttribute("RecMajor")); m.StudyTalent = DL(e.GetAttribute("Talent"));
                        break;
                    case "scripture":
                        m.Scriptures.Add(new QebCvScripture { Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Grade = I(e, "Grade", 0), Element = e.GetAttribute("Element"), Spec = e.GetAttribute("Spec"),
                            Sect = e.GetAttribute("Sect"), Source = e.GetAttribute("Source"), Text = e.GetAttribute("Text"), Blueprint = e.GetAttribute("Blueprint"), Tile = e.GetAttribute("Tile"),
                            Tags = e.GetAttribute("Tags"), Req = e.GetAttribute("Req"), Props = ParseProps(e.GetAttribute("Props")), Starter = e.GetAttribute("Starter") == "true", Kept = e.GetAttribute("Kept") == "true" });
                        break;
                    case "acq": m.Acq.Add(new QebCvAcq { Scripture = e.GetAttribute("Scripture"), Type = e.GetAttribute("Type"), Realm = e.GetAttribute("Realm"), Chance = D(e, "Chance", 100) }); break;
                    case "origin":
                        m.Origins.Add(new QebCvOrigin { Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Stage = I(e, "Stage", 0), Sect = e.GetAttribute("Sect"), Subtype = e.GetAttribute("Subtype"),
                            Text = e.GetAttribute("Text"), Tile = e.GetAttribute("Tile") });
                        break;
                }
            }
            m.Validate();
            return m;
        }

        static void ParseRules(QebCvRules r, XmlElement e)
        {
            foreach (XmlAttribute a in e.Attributes)
            {
                if (a.Name == "LevelReq") { var p = a.Value.Split(','); var v = new int[p.Length]; for (int i = 0; i < p.Length; i++) v[i] = int.Parse(p[i].Trim(), CultureInfo.InvariantCulture); r.LevelReq = v; continue; }
                FieldInfo f = typeof(QebCvRules).GetField(a.Name, BindingFlags.Public | BindingFlags.Instance);
                if (f == null) throw new InvalidOperationException("Unknown rule '" + a.Name + "'.");
                if (f.FieldType == typeof(double)) f.SetValue(r, double.Parse(a.Value, CultureInfo.InvariantCulture));
                else if (f.FieldType == typeof(int)) f.SetValue(r, int.Parse(a.Value, CultureInfo.InvariantCulture));
                else if (f.FieldType == typeof(long)) f.SetValue(r, long.Parse(a.Value, CultureInfo.InvariantCulture));
            }
        }

        /// <summary>Structural checks shared by the game loader and the unit tests: throws on anything the mod could not run with.</summary>
        public void Validate()
        {
            if (Realms.Count != QebCvMath.Majors) throw new InvalidOperationException("Expected " + QebCvMath.Majors + " realms, found " + Realms.Count + ".");
            if (Talents.Count != 4 || Grades.Count != 4) throw new InvalidOperationException("Expected 4 talents and 4 scripture grades.");
            if (Qualities.Count < 3) throw new InvalidOperationException("Too few scripture qualities.");
            if (Mastery.Count < 2 || GradeFactor.Length != 4 || StudyTurns.Length != 4 || StudyMinMajor.Length != 4 || StudyRecMajor.Length != 4 || StudyTalent.Length != 4) throw new InvalidOperationException("Mastery or study tables are incomplete.");
            var seen = new HashSet<string>();
            foreach (var s in Scriptures)
            {
                if (!seen.Add(s.Id)) throw new InvalidOperationException("Duplicate scripture " + s.Id);
                if (s.Grade < 0 || s.Grade >= Grades.Count) throw new InvalidOperationException("Scripture " + s.Id + " has an unknown grade.");
                if (!Specs.ContainsKey(s.Spec)) throw new InvalidOperationException("Scripture " + s.Id + " has an unknown specialisation " + s.Spec + ".");
                if (!Elements.ContainsKey(s.Element)) throw new InvalidOperationException("Scripture " + s.Id + " has an unknown element " + s.Element + ".");
                foreach (var k in s.Props.Keys) if (!Props.ContainsKey(k)) throw new InvalidOperationException("Scripture " + s.Id + " has an unknown property " + k + ".");
            }
            foreach (var o in Origins) if (o.Stage < 0 || o.Stage >= QebCvMath.Stages) throw new InvalidOperationException("Origin " + o.Id + " has a bad stage.");
        }

        // ------------------------------------------------------------------ mastery
        public double MasteryPoints(int grade, int stage) { var m = Mastery[Math.Max(0, Math.Min(stage, Mastery.Count - 1))]; return Math.Round(m.Pts * GradeFactor[Math.Max(0, Math.Min(grade, 3))]); }
        public int MasteryStage(int grade, double points)
        {
            int st = 0; for (int i = 1; i < Mastery.Count; i++) if (points + 1e-9 >= MasteryPoints(grade, i)) st = i; return st;
        }
        public double InsightCap(int grade) { return Math.Floor(MasteryPoints(grade, Mastery.Count - 1) * Rules.InsightFrac); }

        // ------------------------------------------------------------------ the fundamentals (grade comparison)
        /// <summary>Product of the scripture's absorption properties under the stated place: surface and depth exclude each other; sect land stacks with either.</summary>
        public double EnvProduct(QebCvScripture s, bool surface, bool deep, bool sect)
        {
            double v = 1.0;
            if (surface) v *= 1.0 + s.Prop("env_surface") / 100.0;
            if (deep) v *= 1.0 + s.Prop("env_deep") / 100.0;
            if (sect) v *= 1.0 + s.Prop("env_sect") / 100.0;
            return v;
        }
        public double QualityEff(int quality) { double q = Qualities[Math.Max(0, Math.Min(quality, Qualities.Count - 1))].Mult; return q > Rules.QualityEffMax ? Rules.QualityEffMax : q < Rules.QualityEffMin ? Rules.QualityEffMin : q; }
        /// <summary>The scripture's own contribution (talent excluded: it multiplies every scripture equally) at a quality, a mastery stage and a place.</summary>
        public QebCvFund Fundamentals(QebCvScripture s, int quality, int masteryStage, bool surface, bool deep, bool sect)
        {
            var g = Grades[s.Grade]; var sp = Specs[s.Spec]; var ms = Mastery[Math.Max(0, Math.Min(masteryStage, Mastery.Count - 1))];
            var f = new QebCvFund();
            f.Absorb = g.Absorb * sp.Absorb * QualityEff(quality) * EnvProduct(s, surface, deep, sect) * ms.Absorb;
            f.Refine = g.Refine * sp.Refine * (1.0 + s.Prop("refine") / 100.0) * ms.Refine;
            f.Capacity = g.Capacity * (1.0 + s.Prop("cap") / 100.0) * ms.Capacity;
            f.Chance = g.Chance + (int)Math.Round(s.Prop("steady")) + ms.Chance;
            f.Ceiling = g.Ceiling;
            return f;
        }

        // ------------------------------------------------------------------ study
        public double IntFactor(int intelligence) { double f = 1.0 + (Rules.StudyIntBase - intelligence) * Rules.StudyIntStep; return f < Rules.StudyIntMin ? Rules.StudyIntMin : f > Rules.StudyIntMax ? Rules.StudyIntMax : f; }
        /// <summary>Turns of study a scripture needs: the grade's base, shortened by talent and Intelligence, lengthened for each major realm below the recommended one. Never infinite, never zero.</summary>
        public int StudyNeed(QebCvScripture s, int talent, int intelligence, int major)
        {
            int g = s.Grade; int under = Math.Max(0, StudyRecMajor[g] - major);
            double t = StudyTurns[g] * StudyTalent[Math.Max(0, Math.Min(talent, 3))] * IntFactor(intelligence) * Math.Pow(Rules.StudyUnderRealm, under);
            return Math.Max(10, (int)Math.Round(t));
        }
        public bool StudyBlocked(QebCvScripture s, int major) { return major < StudyMinMajor[s.Grade]; }
    }
}
