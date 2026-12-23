// v0.9.3 Living Cultivator World - the pure model of the human cultivator NPCs. NO game types are used in this file (BCL only), so the same source is compiled by the unit tests
// (tests/v093/unit) and by the game. It holds: the data rows (CultivatorNpcs.xml), a deterministic random generator, the realm pyramid (which profile and realm a population slot
// produces) and the profile's identity roll (talent, scripture, mastery, technique loadout, level, equipment). Nothing here reads a player, a zone or the clock: the same seed always
// gives the same cultivator, and what is rolled is then SAVED on the creature (QebCvNpc), so a loaded game never rerolls it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml;

namespace QudEvolutionBenchmark
{
    public struct QebNpcRng
    {
        ulong s;
        public QebNpcRng(ulong seed) { s = seed == 0 ? 0x9E3779B97F4A7C15UL : seed; }
        public ulong NextU() { s = QebCvMath.Mix(s); return s; }
        /// <summary>Uniform integer in [0, n).</summary>
        public int Next(int n) { return n <= 1 ? 0 : (int)(NextU() % (ulong)n); }
        /// <summary>Uniform integer in [lo, hi].</summary>
        public int Range(int lo, int hi) { return hi <= lo ? lo : lo + Next(hi - lo + 1); }
        public double Unit() { return (NextU() >> 11) / (double)(1UL << 53); }
        public bool Chance(int pct) { return pct >= 100 || (pct > 0 && Next(100) < pct); }
        public int Weighted(double[] w)
        {
            double tot = 0; for (int i = 0; i < w.Length; i++) tot += Math.Max(0, w[i]);
            if (tot <= 0) return -1;
            double r = Unit() * tot;
            for (int i = 0; i < w.Length; i++) { double x = Math.Max(0, w[i]); if (r < x) return i; r -= x; }
            return w.Length - 1;
        }
    }

    public sealed class QebNpcProfile
    {
        public string Id, Blueprint, Sect = "", Role, Title, RankName = "", Faction, Style, Merchant = "", Tile, Conv, Desc = "";
        public int Min, Max, SlotsMin, SlotsMax, Tb, Senior, ScriptureChance = 100;
        public double Weight, Hp = 1.0;
        public bool Hostile, Existing;
        public string[] Ctx = new string[0], Hab = new string[0];
        public int[] Authored = new int[7];
        public bool IsSect { get { return Sect.Length > 0; } }
        public bool InCtx(string c) { for (int i = 0; i < Ctx.Length; i++) if (Ctx[i] == c) return true; return false; }
        public bool InHab(string h) { if (Hab.Length == 0) return true; for (int i = 0; i < Hab.Length; i++) if (Hab[i] == h) return true; return false; }
    }
    public sealed class QebNpcTier { public int N, HostileMax; public int[] W = new int[7]; }
    public sealed class QebNpcStyle { public string Id, Must, Text; public double[] Cat = new double[4]; }

    public sealed class QebNpcRules
    {
        public double SeStart = 0.9, SeStartVar = 0.1, RegenIdle = 0.003, RegenCombat = 0.0002, RegenTalentCap = 2.0, ReserveFrac = 0.12, HpBase = 40, HpPerLevel = 9;
        public int AiGap = 2, MoveGap = 4, RetreatHp = 35, GuardHp = 85, MendHp = 70, LoadoutMax = 8, WardRange = 6, EvadeRange = 3, ApproachMin = 3, HighRealmGap = 2, HideRealmGap = 2;
        public int[] StoneChance = { 30, 50, 60, 70, 80, 90, 100 };
        public int[] MinorWeights = { 35, 30, 22, 13 };
        public int[] LevelByMajor = { 3, 7, 12, 18, 24, 30, 36 };
        public int[] WeaponTier = { 1, 2, 3, 4, 5, 6, 7 };
        public string[] Armor = { "Cloth Robe", "Leather Armor", "Chain Mail", "Chain Mail", "Carbide Plate Armor", "Carbide Plate Armor", "Carbide Plate Armor" };
        public int[][] ScriptureGrade = new int[7][];
        public int[] TechMaxGrade = { 0, 1, 2, 2, 3, 3, 3 };
        public int[] HeavenTechChance = { 0, 0, 0, 0, 22, 45, 70 };
        public int[] MasteryByMinor = { 0, 1, 1, 2 };
        public int TerritoryBoost = 3;
        public double[] CastPower = { 1, 1, 1, 1, 1, 1, 1 };      // v0.9.7: damage of the techniques cast by a cultivator creature, by its major realm
    }

    /// <summary>What a creature of one profile is made of. Pure data; QebCvNpcInit applies it to a creature.</summary>
    public sealed class QebNpcSpec
    {
        public string ProfileId, ScriptureId = "", Name = "", WeaponBp, ArmorBp; public int Stage, Talent, Quality, MasteryIdx, Level, Hp; public double MasteryPts, SeFrac;
        public readonly List<string> Techs = new List<string>(); public readonly List<double> TechPts = new List<double>();
    }
    public sealed class QebNpcPick { public QebNpcProfile Profile; public int Stage; }

    public sealed class QebCvNpcModel
    {
        /// <summary>Share of population slots that become a cultivator for each density option value (the slot keeps the slot when Stat.Random(1,100) is at most this). Pure: unit-tested exhaustively.</summary>
        public static int DensityPctOf(string level) { return level == "Rare" ? 25 : level == "Abundant" ? 100 : 50; }

        public readonly QebNpcRules Rules = new QebNpcRules();
        public readonly Dictionary<int, QebNpcTier> Tiers = new Dictionary<int, QebNpcTier>();
        public readonly Dictionary<string, QebNpcStyle> Styles = new Dictionary<string, QebNpcStyle>(StringComparer.Ordinal);
        public readonly List<QebNpcProfile> Profiles = new List<QebNpcProfile>();
        readonly Dictionary<string, QebNpcProfile> byId = new Dictionary<string, QebNpcProfile>(StringComparer.Ordinal);
        readonly Dictionary<string, QebNpcProfile> byBp = new Dictionary<string, QebNpcProfile>(StringComparer.Ordinal);
        public string[] FirstNames = new string[0], Surnames = new string[0];
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public QebNpcProfile Profile(string id) { QebNpcProfile p; return id != null && byId.TryGetValue(id, out p) ? p : null; }
        public QebNpcProfile ByBlueprint(string bp) { QebNpcProfile p; return bp != null && byBp.TryGetValue(bp, out p) ? p : null; }
        public QebNpcTier Tier(int n) { QebNpcTier t; return Tiers.TryGetValue(Math.Max(1, Math.Min(8, n)), out t) ? t : null; }

        static int[] Ints(string s) { var p = (s ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries); var r = new int[p.Length]; for (int i = 0; i < p.Length; i++) r[i] = int.Parse(p[i].Trim(), CI); return r; }
        static double D(XmlElement e, string a, double d) { string v = e.GetAttribute(a); return v.Length == 0 ? d : double.Parse(v, CI); }
        static int I(XmlElement e, string a, int d) { string v = e.GetAttribute(a); return v.Length == 0 ? d : int.Parse(v, CI); }
        static string[] Strs(string s) { return (s ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries); }

        public static QebCvNpcModel Parse(XmlDocument doc)
        {
            var m = new QebCvNpcModel(); var root = doc.DocumentElement;
            if (root == null || root.Name != "qebCultivatorNpcs" || root.GetAttribute("SchemaVersion") != "1") throw new InvalidOperationException("qebCultivatorNpcs schema 1 expected");
            var r = m.Rules; var sg = new List<int[]>();
            foreach (XmlNode n in root.ChildNodes)
            {
                var e = n as XmlElement; if (e == null) continue;
                switch (e.Name)
                {
                    case "rules":
                        r.SeStart = D(e, "SeStart", r.SeStart); r.SeStartVar = D(e, "SeStartVar", r.SeStartVar); r.RegenIdle = D(e, "RegenIdle", r.RegenIdle); r.RegenCombat = D(e, "RegenCombat", r.RegenCombat);
                        r.RegenTalentCap = D(e, "RegenTalentCap", r.RegenTalentCap); r.ReserveFrac = D(e, "ReserveFrac", r.ReserveFrac); r.HpBase = D(e, "HpBase", r.HpBase); r.HpPerLevel = D(e, "HpPerLevel", r.HpPerLevel);
                        r.AiGap = I(e, "AiGap", r.AiGap); r.MoveGap = I(e, "MoveGap", r.MoveGap); r.RetreatHp = I(e, "RetreatHp", r.RetreatHp); r.GuardHp = I(e, "GuardHp", r.GuardHp); r.MendHp = I(e, "MendHp", r.MendHp);
                        r.LoadoutMax = I(e, "LoadoutMax", r.LoadoutMax); r.WardRange = I(e, "WardRange", r.WardRange); r.EvadeRange = I(e, "EvadeRange", r.EvadeRange); r.ApproachMin = I(e, "ApproachMin", r.ApproachMin);
                        r.HighRealmGap = I(e, "HighRealmGap", r.HighRealmGap); r.HideRealmGap = I(e, "HideRealmGap", r.HideRealmGap); r.TerritoryBoost = I(e, "TerritoryBoost", r.TerritoryBoost);
                        if (e.HasAttribute("StoneChance")) r.StoneChance = Ints(e.GetAttribute("StoneChance"));
                        if (e.HasAttribute("MinorWeights")) r.MinorWeights = Ints(e.GetAttribute("MinorWeights"));
                        if (e.HasAttribute("LevelByMajor")) r.LevelByMajor = Ints(e.GetAttribute("LevelByMajor"));
                        if (e.HasAttribute("WeaponTier")) r.WeaponTier = Ints(e.GetAttribute("WeaponTier"));
                        if (e.HasAttribute("Armor")) r.Armor = Strs(e.GetAttribute("Armor"));
                        if (e.HasAttribute("TechMaxGrade")) r.TechMaxGrade = Ints(e.GetAttribute("TechMaxGrade"));
                        if (e.HasAttribute("HeavenTechChance")) r.HeavenTechChance = Ints(e.GetAttribute("HeavenTechChance"));
                        if (e.HasAttribute("MasteryByMinor")) r.MasteryByMinor = Ints(e.GetAttribute("MasteryByMinor"));
                        if (e.HasAttribute("CastPower")) { r.CastPower = Array.ConvertAll(Strs(e.GetAttribute("CastPower")), v => double.Parse(v.Trim(), CI)); if (r.CastPower.Length != 7) throw new InvalidOperationException("CastPower"); }
                        break;
                    case "scriptureGrade": sg.Add(Ints(e.GetAttribute("W"))); break;
                    case "tier": { var t = new QebNpcTier { N = I(e, "N", 0), W = Ints(e.GetAttribute("W")), HostileMax = I(e, "HostileMax", 0) }; if (t.W.Length != 7) throw new InvalidOperationException("tier weights"); m.Tiers[t.N] = t; break; }
                    case "style": { var s = new QebNpcStyle { Id = e.GetAttribute("Id"), Must = e.GetAttribute("Must"), Text = e.GetAttribute("Text") }; var c = Ints(e.GetAttribute("Cat")); for (int i = 0; i < 4; i++) s.Cat[i] = c[i]; m.Styles[s.Id] = s; break; }
                    case "names": m.FirstNames = Strs(e.GetAttribute("First")); m.Surnames = Strs(e.GetAttribute("Sur")); break;
                    case "profile":
                        {
                            var p = new QebNpcProfile
                            {
                                Id = e.GetAttribute("Id"), Blueprint = e.GetAttribute("Blueprint"), Sect = e.GetAttribute("Sect"), Role = e.GetAttribute("Role"), Title = e.GetAttribute("Title"), RankName = e.GetAttribute("Rank"),
                                Faction = e.GetAttribute("Faction"), Style = e.GetAttribute("Style"), Merchant = e.GetAttribute("Merchant"), Tile = e.GetAttribute("Tile"), Conv = e.GetAttribute("Conv"), Desc = e.GetAttribute("Desc"),
                                Min = I(e, "Min", 0), Max = I(e, "Max", 0), SlotsMin = I(e, "SlotsMin", 2), SlotsMax = I(e, "SlotsMax", 4), Tb = I(e, "Tb", 0), Senior = I(e, "Senior", 0), ScriptureChance = I(e, "ScriptureChance", 100),
                                Weight = D(e, "Weight", 0), Hp = D(e, "Hp", 1.0), Hostile = e.GetAttribute("Hostile") == "1", Existing = e.GetAttribute("Existing") == "1",
                                Ctx = Strs(e.GetAttribute("Ctx")), Hab = Strs(e.GetAttribute("Hab")), Authored = Ints(e.GetAttribute("Authored"))
                            };
                            if (p.Authored.Length != 7) throw new InvalidOperationException("authored weights of " + p.Id);
                            m.Profiles.Add(p); m.byId[p.Id] = p; m.byBp[p.Blueprint] = p; break;
                        }
                }
            }
            if (sg.Count != 7) throw new InvalidOperationException("scriptureGrade rows: " + sg.Count);
            for (int i = 0; i < 7; i++) r.ScriptureGrade[i] = sg[i];
            if (m.Tiers.Count != 8 || m.Profiles.Count == 0 || m.Styles.Count == 0 || m.FirstNames.Length == 0 || m.Surnames.Length == 0) throw new InvalidOperationException("incomplete qebCultivatorNpcs data");
            return m;
        }

        // ------------------------------------------------------------------ the population pyramid
        /// <summary>The profile and stage of one cultivator met in the wilderness. kind: surface | cave | ruins. territory: the sect whose lands these are (or null) with its influence 0..100.
        /// Weight of a (profile, major realm) pair = profile weight x the tier's weight of that realm; hostile profiles are cut at the tier's HostileMax. Returns null for no profile.</summary>
        public QebNpcPick PickWild(int tier, string kind, string territorySect, int influence, ref QebNpcRng rng)
        {
            var t = Tier(tier); if (t == null) return null;
            var w = new List<double>(); var who = new List<int>(); var maj = new List<int>();
            for (int pi = 0; pi < Profiles.Count; pi++)
            {
                var p = Profiles[pi]; double bw = p.Weight; if (bw <= 0 || !p.InHab(kind)) continue;
                if (p.IsSect)
                {
                    if (p.InCtx("territory") && territorySect != null && p.Sect == territorySect)
                    {
                        if (p.Role == "elder" && influence < 50) continue;
                        bw *= Rules.TerritoryBoost * Math.Max(0, Math.Min(100, influence)) / 100.0;
                    }
                    else if (!p.InCtx("wild")) continue;          // an envoy travels anywhere; the other roles only inside their own house's lands
                }
                else if (!p.InCtx("wild")) continue;
                for (int m = p.Min; m <= p.Max && m < 7; m++)
                {
                    if (t.W[m] <= 0) continue;
                    if (p.Hostile && m > t.HostileMax) continue;
                    w.Add(bw * t.W[m]); who.Add(pi); maj.Add(m);
                }
            }
            return Choose(w, who, maj, ref rng);
        }

        QebNpcPick Choose(List<double> w, List<int> who, List<int> maj, ref QebNpcRng rng)
        {
            if (w.Count == 0) return null;
            int i = rng.Weighted(w.ToArray()); if (i < 0) return null;
            return new QebNpcPick { Profile = Profiles[who[i]], Stage = 4 * maj[i] + MinorOf(ref rng) };
        }
        public int MinorOf(ref QebNpcRng rng)
        {
            var w = new double[4]; for (int i = 0; i < 4; i++) w[i] = Rules.MinorWeights[i];
            return Math.Max(0, rng.Weighted(w));
        }
        /// <summary>The stage of a cultivator created without a spawn hint (a builder placed it): the profile's own authored distribution.</summary>
        public int AuthoredStage(QebNpcProfile p, ref QebNpcRng rng)
        {
            var w = new double[7]; for (int i = 0; i < 7; i++) w[i] = (i >= p.Min && i <= p.Max) ? p.Authored[i] : 0;
            int m = rng.Weighted(w); if (m < 0) m = p.Min;
            return 4 * m + MinorOf(ref rng);
        }

        // ------------------------------------------------------------------ the identity roll
        static int Major(int stage) { return QebCvMath.Major(stage); }
        static string GroupOf(QebMaTech t)
        {
            switch (t.Family) { case "barrier": case "stance": case "riposte": return "guard"; case "afterimage": case "evade": case "deflect": return "evasion"; case "ward": return "ward"; case "mend": return "mend"; }
            return t.Family;
        }

        public QebNpcSpec Make(QebCvModel cm, QebMaModel mm, QebNpcProfile p, int stage, ulong seed)
        {
            var rng = new QebNpcRng(QebCvMath.Mix(seed ^ 0x5EEDC0FFEEUL)); var s = new QebNpcSpec { ProfileId = p.Id, Stage = QebCvMath.Clamp(stage) };
            int major = Major(s.Stage), minor = QebCvMath.Minor(s.Stage);
            // ---- talent: the model's weights, shifted toward the better talents for seniority (never universal: Heaven stays below about 13 percent)
            var tw = new double[cm.Talents.Count];
            for (int i = 0; i < tw.Length; i++)
            {
                double x = Math.Max(1, cm.Talents[i].Weight);
                if (p.Tb == 1) x *= i == 0 ? 0.6 : i == 1 ? 1.0 : i == 2 ? 1.5 : 1.6;
                else if (p.Tb >= 2) x *= i == 0 ? 0.35 : i == 1 ? 0.9 : i == 2 ? 2.0 : 2.4;
                tw[i] = x;
            }
            s.Talent = Math.Max(0, rng.Weighted(tw));
            // ---- scripture
            string style = p.Style; if (string.IsNullOrEmpty(style)) style = "balanced";
            bool has = p.ScriptureChance >= 100 || rng.Chance(p.ScriptureChance);
            QebCvScripture sc = null;
            if (has)
            {
                var gw = new double[4]; for (int g = 0; g < 4; g++) gw[g] = Rules.ScriptureGrade[major][g];
                int grade = Math.Max(0, rng.Weighted(gw));
                while (grade > 0 && cm.StudyBlocked(new QebCvScripture { Grade = grade }, major)) grade--;
                var pool = new List<QebCvScripture>();
                foreach (var c in cm.Scriptures) if (c.Grade == grade && !c.Kept && (p.IsSect ? c.Sect == p.Sect : c.Sect.Length == 0)) pool.Add(c);
                if (pool.Count > 0)
                {
                    var pw = new double[pool.Count];
                    for (int i = 0; i < pw.Length; i++) pw[i] = SpecFits(pool[i].Spec, style) ? 3 : 1;
                    sc = pool[Math.Max(0, rng.Weighted(pw))];
                }
            }
            if (sc != null)
            {
                s.ScriptureId = sc.Id;
                var qw = p.Senior >= 2 ? new double[] { 0, 45, 35, 15, 5 } : p.Senior == 1 ? new double[] { 5, 65, 25, 5, 0 } : new double[] { 10, 80, 10, 0, 0 };
                s.Quality = Math.Min(cm.Qualities.Count - 1, Math.Max(0, rng.Weighted(qw)));
                int ms = Rules.MasteryByMinor[minor] + p.Senior + (rng.Chance(50) ? 1 : 0) - 1; if (ms < 0) ms = 0;
                int cap = major == 0 ? 2 : (p.Senior >= 2 && minor >= 2 ? 4 : 3); if (ms > cap) ms = cap;
                s.MasteryIdx = ms;
                double lo = cm.MasteryPoints(sc.Grade, ms), hi = ms + 1 < cm.Mastery.Count ? cm.MasteryPoints(sc.Grade, ms + 1) : lo;
                s.MasteryPts = Math.Round(lo + (hi - lo) * 0.5 * rng.Unit());
            }
            // ---- technique loadout
            BuildLoadout(mm, p, s, sc, major, minor, style, ref rng);
            s.SeFrac = Math.Max(0.5, Math.Min(1.0, Rules.SeStart - Rules.SeStartVar * rng.Unit()));
            s.Level = Rules.LevelByMajor[major] + minor;
            s.Hp = (int)Math.Round((Rules.HpBase + Rules.HpPerLevel * s.Level) * p.Hp);
            int tier = Rules.WeaponTier[major]; string fam = WeaponFamily(p);
            s.WeaponBp = tier <= 1 ? fam : fam + tier; s.ArmorBp = Rules.Armor[Math.Min(major, Rules.Armor.Length - 1)];
            s.Name = Surnames[rng.Next(Surnames.Length)] + " " + FirstNames[rng.Next(FirstNames.Length)] + FirstNames[rng.Next(FirstNames.Length)].ToLowerInvariant();
            return s;
        }

        static string WeaponFamily(QebNpcProfile p) { return p.Style == "mobile" || p.Style == "afflict" || p.Style == "mender" ? "Dagger" : "Long Sword"; }
        static bool SpecFits(string spec, string style)
        {
            switch (style) { case "offense": case "afflict": return spec == "offense"; case "guard": return spec == "defense"; case "mender": return spec == "refinement" || spec == "defense"; case "mobile": return spec == "absorption"; }
            return spec == "balanced";
        }

        void BuildLoadout(QebMaModel mm, QebNpcProfile p, QebNpcSpec s, QebCvScripture sc, int major, int minor, string style, ref QebNpcRng rng)
        {
            QebNpcStyle st; if (!Styles.TryGetValue(style, out st)) st = Styles["balanced"];
            int maxGrade = Rules.TechMaxGrade[Math.Min(major, 6)]; int heavenPct = Rules.HeavenTechChance[Math.Min(major, 6)];
            var pool = new List<QebMaTech>();
            foreach (var t in mm.Techs)
            {
                if (t.Sustained || t.Kept) continue;      // the orbit methods (v0.9.5) and the legacies of the inheritances (v0.9.6) are the player's; the draw of every creature stays as it was
                bool own = p.IsSect ? t.Sect == p.Sect : string.IsNullOrEmpty(t.Sect);
                bool borrow = p.IsSect && p.Senior >= 1 && string.IsNullOrEmpty(t.Sect);          // a senior member of a house may carry one independent art
                if (!own && !borrow) continue;
                if (t.Grade > maxGrade || t.G.MinMajor > major) continue;
                if (t.Grade == 3 && heavenPct <= 0) continue;
                pool.Add(t);
            }
            int n = rng.Range(p.SlotsMin, p.SlotsMax) + (major >= 3 ? 1 : 0); n = Math.Max(1, Math.Min(Rules.LoadoutMax, n));
            string el = sc == null ? null : sc.Element;
            var chosen = new List<QebMaTech>(); var groups = new Dictionary<string, int>(StringComparer.Ordinal); int heaven = 0, borrowed = 0;
            bool heavenOk = rng.Chance(heavenPct);      // ONE roll per creature (rolling per candidate made a Heaven technique far likelier than the table says)
            for (int pass = 0; pass < 2; pass++)
            {
                // pass 0: what the style insists on; pass 1: the rest, by the style's category weights
                for (int slot = chosen.Count; slot < n; slot++)
                {
                    if (pass == 0 && slot >= 2) break;
                    var cand = new List<QebMaTech>(); var cw = new List<double>();
                    foreach (var t in pool)
                    {
                        if (chosen.Contains(t)) continue;
                        string grp = GroupOf(t); int have; groups.TryGetValue(grp, out have);
                        if (grp == "guard" || grp == "evasion" || grp == "ward" || grp == "mend") { if (have >= 1) continue; } else if (have >= 2) continue;
                        if (t.Grade == 3) { if (heaven >= (major >= 6 ? 2 : 1) || !heavenOk) continue; }
                        if (string.IsNullOrEmpty(t.Sect) && p.IsSect && borrowed >= 1) continue;
                        double x = st.Cat[CatIndex(t.Cat)];
                        if (pass == 0)
                        {
                            bool need = slot == 0 ? (t.Cat == 'O' || st.Must == "O" && t.Cat == 'O') : MustFits(st.Must, t, chosen);
                            if (slot == 0 && t.Cat != 'O') continue;
                            if (slot == 1 && !need) continue;
                        }
                        if (el != null && t.Element == el) x *= 2.5;
                        x *= 1.0 + 0.45 * t.Grade;
                        cand.Add(t); cw.Add(x);
                    }
                    if (cand.Count == 0) { if (pass == 0) continue; break; }
                    var pick = cand[Math.Max(0, rng.Weighted(cw.ToArray()))];
                    chosen.Add(pick); string g2 = GroupOf(pick); int h2; groups.TryGetValue(g2, out h2); groups[g2] = h2 + 1;
                    if (pick.Grade == 3) heaven++; if (string.IsNullOrEmpty(pick.Sect) && p.IsSect) borrowed++;
                }
            }
            int baseMs = Rules.MasteryByMinor[minor] + p.Senior; if (baseMs > 4) baseMs = 4; if (major == 0 && baseMs > 2) baseMs = 2;
            for (int i = 0; i < chosen.Count; i++)
            {
                var t = chosen[i]; int ms = Math.Max(0, baseMs - (i >= chosen.Count - 2 && chosen.Count > 2 ? 1 : 0) - (t.Grade >= 2 && ms0(major) ? 1 : 0));
                s.Techs.Add(t.Id); s.TechPts.Add(Math.Round(mm.MasteryPoints(t.Grade, ms)));
            }
        }
        static bool ms0(int major) { return major < 3; }
        static int CatIndex(char c) { return c == 'O' ? 0 : c == 'D' ? 1 : c == 'E' ? 2 : 3; }
        static bool MustFits(string must, QebMaTech t, List<QebMaTech> have)
        {
            if (must == "mend") return t.Family == "mend" || t.Cat == 'D';
            if (must == "D") return t.Cat == 'D';
            if (must == "V") return t.Cat == 'V' || t.Cat == 'E';
            return t.Cat == 'O';
        }
    }
}
