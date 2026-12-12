// QEB Xuanhuan Visual Overhaul - DLC content protection (v0.6.1.5, Diaspora compatibility, Workstream B).
//
// Rule (docs/v0615_diaspora_compatibility/CONTRACTS.md, "DLC protection principle"): content defined or overridden by
// an official DLC keeps its native presentation. This helper answers "is this blueprint / tile DLC content?" for the
// companion's object-level layers (today: the visible-equipment overlay, QxvGear). Texture keys are not object-level:
// the companion ships no file under the DLC art folder (Expansions/), so DLC art is never shadowed (static audit:
// scripts/v0615/visual/dlc_protection_audit.py -> research/v0615/visual/dlc_protection.json).
//
// Provenance (VERIFIED_LOCAL, game 2.0.213.22 decompile): the running game keeps no per-blueprint mod source
// (XRL.World.Loaders.ObjectBlueprintLoader.ObjectBlueprintXMLData.Mod exists only while loading;
// GameObjectFactory.LoadBakedXML does not copy it to GameObjectBlueprint). DLCs are embedded mods loaded from the DLC
// folder (XRL.ModManager: RefreshModDirectory(DataManager.DLCPath(), ..., ModSource.Embedded); GameManager checks
// ModManager.GetMod("Diaspora").Source == ModSource.Embedded). So the DLC's own object files are read once:
// every <object Name=...> it defines (a Load="Merge" entry only adds to a base identity, which stays base) is DLC
// content. A tile under "Expansions/" (the game's DLC art folder; 248 of the 339 texture keys the Diaspora files name)
// is DLC content too. Unknown provenance never enables anything: this only ever switches an overlay OFF.
// ModInfo.ID / Source / Active / Path / Files, ModFile.RelativeName / OriginalName and ModSource.Embedded exist in
// 2.0.211.58 as well (decompile kept outside the repository); on 1.0 builds the check is compiled out (VERSION_1_0),
// so the 1.0 behaviour stays exactly v0.6.1.
using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using XRL;

namespace QebXuanhuanVisual
{
    internal static class QxvDlc
    {
        public const string ExpansionFolder = "expansions/";      // normalised key prefix of DLC art
        static readonly object gate = new object();
        static HashSet<string> owned;                             // blueprint names defined by an active DLC

        // Diagnostics (read by tests; never saved).
        public static int Blueprints, Files, Skipped;
        public static string Note = "not loaded";

        public static void Reset()
        {
            lock (gate) { owned = null; Blueprints = 0; Files = 0; Skipped = 0; Note = "not loaded"; }
        }

        // True when the blueprint was defined by an active DLC or the tile lies in the DLC art folder.
        public static bool Owns(string blueprint, string tile)
        {
#if VERSION_1_0
            return false;
#else
            bool dlc = (tile != null && QxvHiRes.NormKey(tile).StartsWith(ExpansionFolder, StringComparison.Ordinal))
                       || (blueprint != null && Set().Contains(blueprint));
            if (dlc) Skipped++;
            return dlc;
#endif
        }

        static HashSet<string> Set()
        {
            HashSet<string> s = owned;
            if (s != null) return s;
            lock (gate)
            {
                if (owned != null) return owned;
                s = new HashSet<string>(StringComparer.Ordinal);
                int files = 0, mods = 0;
                try
                {
                    foreach (ModInfo m in ModManager.ActiveMods)
                    {
                        if (!IsDlc(m)) continue;
                        mods++;
                        foreach (ModFile f in m.Files)
                        {
                            string rel = f?.RelativeName;
                            if (rel == null || !rel.EndsWith(".xml", StringComparison.Ordinal) || f.OriginalName == null) continue;
                            if (!(rel.StartsWith("objects", StringComparison.Ordinal) || rel.Contains("objectblueprints"))) continue;
                            if (Read(f.OriginalName, s)) files++;
                        }
                    }
                    Note = mods + " DLC mod(s), " + files + " object file(s), " + s.Count + " blueprints";
                }
                catch (Exception x) { Note = "DLC object list unreadable (" + x.Message + "): DLC art folder rule only"; }
                Blueprints = s.Count; Files = files;
                owned = s;
                MetricsManager.LogInfo("QXV DLC protection: " + Note + ".");
                return s;
            }
        }

        // An official DLC: an embedded mod loaded from the game's DLC folder (or the Diaspora ID itself).
        static bool IsDlc(ModInfo m)
        {
            if (m == null || !m.Active || m.Source != ModSource.Embedded) return false;
            if (string.Equals(m.ID, "Diaspora", StringComparison.OrdinalIgnoreCase)) return true;
            string p = m.Path;
            if (string.IsNullOrEmpty(p)) return false;
            p = p.Replace('\\', '/');
            return p.IndexOf("/DLC/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static bool Read(string path, HashSet<string> into)
        {
            if (!File.Exists(path)) return false;
            XmlReaderSettings rs = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, IgnoreComments = true, XmlResolver = null };
            using (XmlReader r = XmlReader.Create(path, rs))
            {
                while (r.Read())
                {
                    if (r.NodeType != XmlNodeType.Element || r.Name != "object") continue;
                    string name = r.GetAttribute("Name");
                    if (string.IsNullOrEmpty(name)) continue;
                    if (string.Equals(r.GetAttribute("Load"), "Merge", StringComparison.OrdinalIgnoreCase)) continue;
                    into.Add(name);
                }
            }
            return true;
        }
    }
}
