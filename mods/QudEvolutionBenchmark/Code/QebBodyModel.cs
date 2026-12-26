// v0.9.4 Body Cultivation - the data model and the parser of BodyCultivation.xml (root qebBody, SchemaVersion 1; section 12 of the design). BCL types only, like QebCvModel.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Xml;

namespace QudEvolutionBenchmark
{
    /// <summary>Tunables. The defaults are the start values of the design; an attribute of &lt;rules&gt; with the same name replaces one, an unknown name is an error.</summary>
    public sealed class QebBodyRules
    {
        public double TrainBase = 1.5, TrainGrowth = 1.15, DryFrac = 0.35, EssenceCapFrac = 0.8;
        public double VigorBase = 400, VigorStep = 20;
        public double ToughnessBase = 16, ConstitutionStep = 0.03, ConstitutionMin = 0.7, ConstitutionMax = 1.3, ChanceStep = 1.5, ChanceMax = 18;
        public double PlaceFactor = 1.5; public int PlaceInfluence = 50;
        public double BreakCostMinor = 0.50, BreakCostMajor = 0.80, FailTemperLoss = 0.25, FailInjuryFrac = 0.30;
        public int FailLockoutTurns = 200, SettleTurns = 60; public double SettleFactor = 0.5;
        public double DefenceMult = 1.05, HarmonyBase = 0.40, HarmonyRise = 0.12; public int HarmonyFree = 2, HarmonyFade = 6, HarmonyBegin = 4;
        public double RegenFrac = 0.0004, BareTemper = 0.5; public int BareCeiling = 1;
        public double MasteryGain = 1, ScaldFrac = 0.10, DoseFit = 0.5;
        public int[] StudyTurns = { 40, 90, 180, 360 }, StudyMinRealm = { 0, 0, 1, 2 }, HallMerit = { 20, 40, 80, 160 };
        public int StatPerRealm = 1, AvPerTwoRealmsMax = 3, ResistPerRealm = 3, ResistMax = 18;
        public int PropAvMax = 3, PropDvMax = 3, PropResistMax = 15, PropMoveMax = 15;
    }

    public sealed class QebBodyRealm { public int Index; public string Id, Name, Glyph, Color; }
    public sealed class QebBodyGrade { public int Index; public string Id, Name; public double Temper = 1; public int Chance, Ceiling = 6; }
    public sealed class QebBodySpec { public string Id, Label, Stat, Art, ArtText; public double Durability = 1, Offense = 1, Regen = 1, Temper = 1; public Dictionary<string, double> Props = new Dictionary<string, double>(); }
    /// <summary>Kind: how the art works; empty = as the specialisation of the method that teaches it.</summary>
    public sealed class QebBodyArtDef { public string Id, Name, Text, Kind = ""; public int Vigor, Cooldown, Turns; }
    public sealed class QebBodyMethod
    {
        public string Id, Name, Spec, Element, Sect = "", Req = "", Blueprint, Tile, Text = "", Art = ""; public int Grade;
        public Dictionary<string, double> Props = new Dictionary<string, double>();
    }
    public sealed class QebBodyAcqDef { public string Method, Type, Realm; public double Chance; }
    /// <summary>Essence: absolute amount of one dose. Vigor: percent of the Vigor cap. Turns: length of a soak. Scald: percent of the current hit points.</summary>
    public sealed class QebBodyDose { public string Blueprint = "", Kind; public int Grade, Turns; public double Essence, Vigor, Scald, Mend, Tire; }      // v1.2.0: Mend = percent of the greatest health, Tire = percent of the Vigor cap that it takes
    public sealed class QebBodyNpc { public string Sect, Role; public int Offset; }

    public sealed class QebBodyModel
    {
        public static readonly string[] PropIds = { "av", "dv", "move", "heat", "cold", "electric", "acid" };
        public QebBodyRules Rules = new QebBodyRules();
        public List<QebBodyRealm> Realms = new List<QebBodyRealm>();
        public List<string> Steps = new List<string>();
        public List<QebBodyGrade> Grades = new List<QebBodyGrade>();
        public Dictionary<string, QebBodySpec> Specs = new Dictionary<string, QebBodySpec>();
        public Dictionary<string, QebBodyArtDef> Arts = new Dictionary<string, QebBodyArtDef>();
        public List<QebBodyMethod> Methods = new List<QebBodyMethod>();
        public List<QebBodyAcqDef> Acq = new List<QebBodyAcqDef>();
        public List<QebBodyDose> Doses = new List<QebBodyDose>();
        public List<QebBodyNpc> Npcs = new List<QebBodyNpc>();
        Dictionary<string, QebBodyMethod> byId = new Dictionary<string, QebBodyMethod>(); Dictionary<string, QebBodyDose> byBlueprint = new Dictionary<string, QebBodyDose>();

        public QebBodyMethod Method(string id) { QebBodyMethod m; return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out m) ? m : null; }
        public QebBodyDose Dose(string blueprint) { QebBodyDose d; return blueprint != null && byBlueprint.TryGetValue(blueprint, out d) ? d : null; }
        public QebBodyDose Dose(string kind, int grade) { foreach (var d in Doses) if (d.Kind == kind && d.Grade == grade) return d; return null; }
        public QebBodyNpc Npc(string sect, string role) { foreach (var n in Npcs) if (n.Sect == sect && n.Role == role) return n; return null; }
        public string StageName(int stage) { return Steps.Count == 0 || Realms.Count == 0 ? "stage " + stage : Steps[QebCvMath.Minor(stage)] + " " + Realms[QebCvMath.Major(stage)].Name; }

        static string A(XmlElement e, string a) { return e.GetAttribute(a); }
        static string Need(XmlElement e, string a) { string v = e.GetAttribute(a); if (v.Length == 0) throw new InvalidOperationException("<" + e.Name + "> has no " + a + "."); return v; }
        static double D(XmlElement e, string a, double d) { string v = e.GetAttribute(a); return v.Length == 0 ? d : double.Parse(v, CultureInfo.InvariantCulture); }
        static int I(XmlElement e, string a, int d) { string v = e.GetAttribute(a); return v.Length == 0 ? d : int.Parse(v, CultureInfo.InvariantCulture); }

        static Dictionary<string, double> Props(XmlElement e)
        {
            var p = QebCvModel.ParseProps(A(e, "Props"));
            foreach (var k in p.Keys) if (Array.IndexOf(PropIds, k) < 0) throw new InvalidOperationException("<" + e.Name + " Id='" + A(e, "Id") + "'> has an unknown property " + k + ".");
            return p;
        }

        static void ParseRules(QebBodyRules r, XmlElement e)
        {
            foreach (XmlAttribute a in e.Attributes)
            {
                var f = typeof(QebBodyRules).GetField(a.Name, BindingFlags.Public | BindingFlags.Instance);
                if (f == null) throw new InvalidOperationException("Unknown body rule '" + a.Name + "'.");
                if (f.FieldType == typeof(double)) f.SetValue(r, double.Parse(a.Value, CultureInfo.InvariantCulture));
                else if (f.FieldType == typeof(int)) f.SetValue(r, int.Parse(a.Value, CultureInfo.InvariantCulture));
                else
                {
                    var p = a.Value.Split(','); var v = new int[p.Length]; for (int i = 0; i < p.Length; i++) v[i] = int.Parse(p[i].Trim(), CultureInfo.InvariantCulture);
                    if (v.Length != ((int[])f.GetValue(r)).Length) throw new InvalidOperationException("Body rule " + a.Name + " needs " + ((int[])f.GetValue(r)).Length + " numbers.");
                    f.SetValue(r, v);
                }
            }
        }

        public static QebBodyModel Parse(XmlDocument doc)
        {
            var m = new QebBodyModel(); var root = doc.DocumentElement;
            if (root == null || root.Name != "qebBody" || root.GetAttribute("SchemaVersion") != "1") throw new InvalidOperationException("Not a qebBody file of SchemaVersion 1.");
            foreach (XmlNode n in root.ChildNodes)
            {
                var e = n as XmlElement; if (e == null) continue;
                switch (e.Name)
                {
                    case "rules": ParseRules(m.Rules, e); break;
                    case "realm": m.Realms.Add(new QebBodyRealm { Index = I(e, "Index", m.Realms.Count), Id = A(e, "Id"), Name = Need(e, "Name"), Glyph = A(e, "Glyph"), Color = A(e, "Color") }); break;
                    case "step": m.Steps.Add(Need(e, "Name")); break;
                    case "grade": m.Grades.Add(new QebBodyGrade { Index = m.Grades.Count, Id = A(e, "Id"), Name = Need(e, "Name"), Temper = D(e, "Temper", 1), Chance = I(e, "Chance", 0), Ceiling = I(e, "Ceiling", 6) }); break;
                    case "spec":
                        m.Specs.Add(Need(e, "Id"), new QebBodySpec { Id = A(e, "Id"), Label = Need(e, "Label"), Durability = D(e, "Durability", 1), Offense = D(e, "Offense", 1), Regen = D(e, "Regen", 1),
                            Temper = D(e, "Temper", 1), Stat = Need(e, "Stat"), Art = Need(e, "Art"), ArtText = A(e, "ArtText"), Props = Props(e) });
                        break;
                    case "art": m.Arts.Add(Need(e, "Id"), new QebBodyArtDef { Id = A(e, "Id"), Name = Need(e, "Name"), Vigor = I(e, "Vigor", 0), Cooldown = I(e, "Cooldown", 0), Turns = I(e, "Turns", 0), Text = A(e, "Text"), Kind = A(e, "Kind") }); break;
                    case "method":
                        var x = new QebBodyMethod { Id = Need(e, "Id"), Name = Need(e, "Name"), Grade = I(e, "Grade", 0), Spec = Need(e, "Spec"), Element = A(e, "Element"), Sect = A(e, "Sect"), Req = A(e, "Req"),
                            Blueprint = Need(e, "Blueprint"), Tile = A(e, "Tile"), Text = A(e, "Text"), Props = Props(e), Art = A(e, "Art") };
                        m.byId.Add(x.Id, x); m.Methods.Add(x); break;
                    case "acq": m.Acq.Add(new QebBodyAcqDef { Method = Need(e, "Method"), Type = Need(e, "Type"), Realm = Need(e, "Realm"), Chance = D(e, "Chance", 100) }); break;
                    case "medicine":
                        var q = new QebBodyDose { Blueprint = Need(e, "Blueprint"), Kind = Need(e, "Kind"), Grade = I(e, "Grade", 0), Essence = D(e, "Essence", 0), Vigor = D(e, "Vigor", 0), Turns = I(e, "Turns", 0) };
                        q.Scald = D(e, "Scald", q.Kind == "blood" ? m.Rules.ScaldFrac * 100 : 0); q.Mend = D(e, "Mend", 0); q.Tire = D(e, "Tire", 0);
                        m.byBlueprint.Add(q.Blueprint, q); m.Doses.Add(q); break;
                    case "npc": m.Npcs.Add(new QebBodyNpc { Sect = Need(e, "Sect"), Role = Need(e, "Role"), Offset = I(e, "Offset", 0) }); break;
                    default: throw new InvalidOperationException("Unknown element <" + e.Name + "> in qebBody.");
                }
            }
            m.Validate();
            return m;
        }

        public static readonly string[] DoseKinds = { "blood", "bath", "pill", "salve", "broth", "wine" };
        public static readonly string[] ArtKinds = { "bulwark", "titan", "undying", "fleet", "furnace", "tortoise", "stamp", "seal", "eel", "bellows" };
        /// <summary>v1.2.0: the art that a method teaches: its own, else that of its specialisation.</summary>
        public QebBodyArtDef ArtOf(QebBodyMethod m) { return m == null ? null : Arts[m.Art.Length > 0 ? m.Art : Specs[m.Spec].Art]; }
        public string KindOf(QebBodyMethod m) { var a = ArtOf(m); return a == null ? "" : a.Kind.Length > 0 ? a.Kind : m.Spec; }

        public void Validate()
        {
            if (Realms.Count != QebCvMath.Majors || Steps.Count != QebCvMath.MinorsPer) throw new InvalidOperationException("Expected " + QebCvMath.Majors + " body realms and " + QebCvMath.MinorsPer + " steps.");
            if (Grades.Count != 4) throw new InvalidOperationException("Expected 4 body method grades.");
            foreach (var s in Specs.Values) if (!Arts.ContainsKey(s.Art)) throw new InvalidOperationException("Specialisation " + s.Id + " names an unknown art " + s.Art + ".");
            foreach (var x in Methods)
            {
                if (x.Grade < 0 || x.Grade >= Grades.Count) throw new InvalidOperationException("Method " + x.Id + " has an unknown grade.");
                if (!Specs.ContainsKey(x.Spec)) throw new InvalidOperationException("Method " + x.Id + " has an unknown specialisation " + x.Spec + ".");
                if (x.Art.Length > 0 && !Arts.ContainsKey(x.Art)) throw new InvalidOperationException("Method " + x.Id + " names an unknown art " + x.Art + ".");
            }
            foreach (var a in Arts.Values) if (a.Kind.Length > 0 && Array.IndexOf(ArtKinds, a.Kind) < 0) throw new InvalidOperationException("The art " + a.Id + " works in an unknown way, " + a.Kind + ".");
            foreach (var a in Acq) if (Method(a.Method) == null) throw new InvalidOperationException("An acquisition names an unknown method " + a.Method + ".");
            foreach (var d in Doses)
            {
                if (Array.IndexOf(DoseKinds, d.Kind) < 0) throw new InvalidOperationException("Medicine " + d.Blueprint + " has an unknown kind " + d.Kind + ".");
                if (d.Grade < 1 || d.Grade > 4 || !(d.Essence > 0) || d.Kind == "bath" && d.Turns <= 0) throw new InvalidOperationException("Medicine " + d.Blueprint + " is incomplete.");
            }
        }
    }
}
