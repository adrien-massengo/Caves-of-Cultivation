// v0.9.0 Human Cultivation Foundations - the data model and the XML parser. BCL types only (no game types), so tests/v090/unit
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
    public sealed class QebCvScripture
    {
        public string Id, Name, Element, Spec, Sect, Source, Text, Blueprint, Tile; public int Grade;
        public bool Starter;     // introductory scripture of its sect (grade 0) or an independent starter wanderers may choose
    }
    public sealed class QebCvOrigin { public string Id, Name, Sect, Subtype, Text, Tile; public int Stage; }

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
        public List<QebCvScripture> Scriptures = new List<QebCvScripture>();
        public List<QebCvOrigin> Origins = new List<QebCvOrigin>();

        public QebCvScripture Scripture(string id) { foreach (var s in Scriptures) if (s.Id == id) return s; return null; }
        public QebCvOrigin Origin(string id) { foreach (var o in Origins) if (o.Id == id) return o; return null; }
        public QebCvOrigin OriginBySubtype(string subtype) { foreach (var o in Origins) if (o.Subtype == subtype) return o; return null; }
        public QebCvTalent Talent(string id) { foreach (var t in Talents) if (t.Id == id) return t; return null; }

        static double D(XmlElement e, string a, double d) { string v = e.GetAttribute(a); return v.Length == 0 ? d : double.Parse(v, CultureInfo.InvariantCulture); }
        static int I(XmlElement e, string a, int d) { string v = e.GetAttribute(a); return v.Length == 0 ? d : int.Parse(v, CultureInfo.InvariantCulture); }

        public static QebCvModel Parse(XmlDocument doc)
        {
            var m = new QebCvModel();
            var root = doc.DocumentElement;
            if (root == null || root.Name != "qebCultivation") throw new InvalidOperationException("Not a qebCultivation file.");
            m.Schema = I(root, "SchemaVersion", 0);
            if (m.Schema != 1) throw new InvalidOperationException("Unknown qebCultivation schema " + m.Schema + ".");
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
                    case "scripture":
                        m.Scriptures.Add(new QebCvScripture { Id = e.GetAttribute("Id"), Name = e.GetAttribute("Name"), Grade = I(e, "Grade", 0), Element = e.GetAttribute("Element"), Spec = e.GetAttribute("Spec"),
                            Sect = e.GetAttribute("Sect"), Source = e.GetAttribute("Source"), Text = e.GetAttribute("Text"), Blueprint = e.GetAttribute("Blueprint"), Tile = e.GetAttribute("Tile"),
                            Starter = e.GetAttribute("Starter") == "true" });
                        break;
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
            var seen = new HashSet<string>();
            foreach (var s in Scriptures)
            {
                if (!seen.Add(s.Id)) throw new InvalidOperationException("Duplicate scripture " + s.Id);
                if (s.Grade < 0 || s.Grade >= Grades.Count) throw new InvalidOperationException("Scripture " + s.Id + " has an unknown grade.");
                if (!Specs.ContainsKey(s.Spec)) throw new InvalidOperationException("Scripture " + s.Id + " has an unknown specialisation " + s.Spec + ".");
                if (!Elements.ContainsKey(s.Element)) throw new InvalidOperationException("Scripture " + s.Id + " has an unknown element " + s.Element + ".");
            }
            foreach (var o in Origins) if (o.Stage < 0 || o.Stage >= QebCvMath.Stages) throw new InvalidOperationException("Origin " + o.Id + " has a bad stage.");
        }
    }
}
