using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using XRL;

// REM-022: how the mod reads its data files.
// Native facts (2.0.213.26 decompile): DataManager.GetXMLFilesWithRoot lists the XML files of the game and of every active mod by their root element, the mod's own from
// ModInfo.Files (CheckXMLInitialize). It reads a file only up to that element, so a fault further down shows first in Read.
namespace QudEvolutionBenchmark
{
    /// <summary>Finds, reads and checks a data file. Every error names the file and, where there is one, the line. A loader builds its tables from the document and assigns
    /// them when all are complete, so a broken file leaves nothing behind.</summary>
    internal static class QebXml
    {
        static volatile XmlDocument evolution;
        /// <summary>The game thread and the drawing thread may both be the first to need a table. Whoever fills something shared holds this one lock: one, so that no two wait for each other.</summary>
        public static readonly object Gate = new object();
        /// <summary>The evolution catalogue, read once for the five tables that come from it. They keep its nodes: read them, never change them.</summary>
        public static XmlDocument Evolution
        {
            get
            {
                if (evolution != null) return evolution;
                lock (Gate)
                {
                    if (evolution != null) return evolution;
                    var doc = Load("qebEvolution"); var root = doc.DocumentElement;
                    foreach (var s in new[] { "forms/form/Starter/Path/Rank", "edges/edge/From/To/Stat", "mutations/mutation/Class", "abilities/ability/Owner", "laws/law/Organ", "lineages/lineage" })
                    { var p = s.Split('/'); var need = new string[p.Length - 2]; Array.Copy(p, 2, need, 0, need.Length); foreach (XmlElement part in root.SelectNodes(p[0])) Check(part, p[1], "Id", need); }
                    return evolution = doc;
                }
            }
        }

        /// <summary>The one file with this root element. schema: the only SchemaVersion the caller can read; null when it looks itself.</summary>
        public static XmlDocument Load(string root, string schema = null)
        {
            var files = DataManager.GetXMLFilesWithRoot(root);
            if (files.Count != 1) throw new InvalidOperationException("Exactly one " + root + " file required, found " + files.Count);
            return Read(files[0].Path, schema);
        }
        public static XmlDocument Read(string path, string schema = null)
        {
            var doc = new XmlDocument();
            try { doc.Load(path); }
            catch (XmlException x) { throw new InvalidOperationException(Path.GetFileName(path) + " line " + x.LineNumber + ": " + x.Message, x); }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { throw new InvalidOperationException(Path.GetFileName(path) + " cannot be read: " + x.Message, x); }
            if (schema != null && doc.DocumentElement.GetAttribute("SchemaVersion") != schema) throw Error(doc.DocumentElement, "has an unknown SchemaVersion, " + schema + " is expected");
            return doc;
        }

        /// <summary>Every record of this name below parent has its own id and the needed attributes.</summary>
        public static void Check(XmlElement parent, string record, string id = "Id", params string[] need)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (XmlNode n in parent.ChildNodes)
            {
                var e = n as XmlElement; if (e == null || e.Name != record) continue;
                string v = e.GetAttribute(id); if (v == "") throw Error(e, "has no " + id); if (!seen.Add(v)) throw Error(e, "repeats the " + id + " " + v);
                foreach (var a in need) if (e.GetAttribute(a) == "") throw Error(e, "(" + v + ") has no " + a);
            }
        }
        public static int Int(XmlElement e, string name)
        {
            int v; if (int.TryParse(e.GetAttribute(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            throw Error(e, e.HasAttribute(name) ? "has " + name + "='" + e.GetAttribute(name) + "', not a whole number" : "has no " + name);
        }
        public static int Int(XmlElement e, string name, int none) { return e.GetAttribute(name).Length == 0 ? none : Int(e, name); }

        /// <summary>An XmlDocument does not know its lines, so the file is read a second time, only for the message.</summary>
        public static Exception Error(XmlElement e, string what)
        {
            string file = "", line = "";
            try
            {
                string path = new Uri(e.OwnerDocument.BaseURI).LocalPath; file = Path.GetFileName(path); int n = 1; foreach (XmlNode x in e.OwnerDocument.SelectNodes("//*")) { if (x == e) break; n++; }
                using (var r = new XmlTextReader(path)) while (n > 0 && r.Read()) if (r.NodeType == XmlNodeType.Element && --n == 0) line = " line " + r.LineNumber;
            }
            catch (Exception) { }   // the message is still useful without the place
            return new InvalidOperationException(file + line + ": <" + e.Name + "> " + what);
        }
    }
}
