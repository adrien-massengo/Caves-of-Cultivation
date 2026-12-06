using System;
using System.Collections.Generic;
using UnityEngine;

// v0.5.3 integration pass 2: which shader the director really plays.
//   * per-matter variants (docs/v053_elemental_animation/ART_TECH_CONTRACT.md section 7a): a family shader "<Shader>" is
//     played as "<Shader>_<matter>" when the loaded bundle holds that variant, else as "<Shader>" (the base shader, which
//     draws every matter with the cheap accents). matter = matter1 of the event, exactly as the base shader's qm_matter1()
//     computes it (QebLook.cginc): round(_QR.x) when 1..25, else the matter of the damage element _QC.x (qm_elementMatter).
//   * motif overlay names (section 7b): "_QebMotif_<motif>" for the recipe's motif id _QO.y (1..20); nothing when the
//     bundle lacks that variant.
// The names below MUST equal scripts/v053/gen_variants.py MATTERS and MOTIFS (index = id); tests/v053/offline/FxTest53.cs
// parses that file and compares (static check). The element -> matter map must equal qm_elementMatter of
// fx/shaders/qeb/look/QebLook.cginc and ELEMENT_MATTER of scripts/v053/fxspec.py (also compared by FxTest53).
// The lookup is a cached table built once after the library probe (Rebuild): choosing a shader at the start of an effect
// builds no string and allocates nothing. Immutable snapshots: any thread may read.
namespace QebCelestialFx
{
    public static class QcfVariants
    {
        public const string MotifShader = "_QebMotif";
        public static readonly string[] Matters =
        {
            "", "fire", "ice", "water", "wind", "earth", "lightning", "gravity", "void", "space", "time", "soul", "poison",
            "acid", "mind", "light", "shadow", "nature", "disintegration", "bone", "gel", "swarm", "maw", "gold", "force", "crystal"
        };
        public static readonly string[] Motifs =
        {
            "", "dragon", "kirin", "taotie", "bone", "gel", "swarm", "ghost", "feather", "chain", "coin", "scale", "serpent",
            "talisman", "clockwork", "root", "star", "eye", "horn", "flame-crown", "lotus"
        };
        public const int Force = 24;

        // qm_elementMatter (QebLook.cginc): element id of the table's Element set (_QC.x) -> matter id; anything else force.
        public static int ElementMatter(int element)
        {
            switch (element)
            {
                case 1: return 1;       // Heat -> fire
                case 2: return 2;       // Cold -> ice
                case 3: return 6;       // Electric -> lightning
                case 4: return 13;      // Acid -> acid
                case 5: return 12;      // Poison -> poison
                case 6: return 14;      // Mental -> mind
                case 7: return 11;      // Soul -> soul
                case 8: return 15;      // Radiant -> light
                case 9: return 18;      // Disintegration -> disintegration
                default: return Force;  // Physical (0) and anything unknown
            }
        }
        // qm_matter1() of a base shader: (int)floor(_QR.x + 0.5), or the element's matter when that is not 1..25.
        public static int Matter1(Vector4 qr, Vector4 qc)
        {
            int m = (int)Math.Floor(qr.x + 0.5f);
            return m <= 0 || m >= Matters.Length ? ElementMatter((int)Math.Floor(qc.x + 0.5f)) : m;
        }

        sealed class Snapshot
        {
            public readonly Dictionary<string, string[]> ByBase = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            public readonly string[] MotifNames = new string[Motifs.Length];
            public int Variants, MotifVariants;
        }
        static volatile Snapshot snap = new Snapshot();

        // Unity main thread after QcfLibrary.Probe (or an offline test): one row per own family shader of the table, one
        // entry per matter (the variant when QcfLibrary.Has it, else the base), and the loaded motif variants.
        public static void Rebuild(IEnumerable<string> bases)
        {
            var s = new Snapshot();
            if (bases != null)
                foreach (string b in bases)
                {
                    if (string.IsNullOrEmpty(b) || IsVariant(b) || s.ByBase.ContainsKey(b) || string.Equals(b, MotifShader, StringComparison.OrdinalIgnoreCase)) continue;
                    var row = new string[Matters.Length];
                    row[0] = b;
                    for (int m = 1; m < Matters.Length; m++)
                    {
                        string v = b + Sep + Matters[m];
                        if (QcfLibrary.Has(v)) { row[m] = v; s.Variants++; } else row[m] = b;
                    }
                    s.ByBase[b] = row;
                }
            for (int k = 1; k < Motifs.Length; k++)
            {
                string v = MotifShader + Sep + Motifs[k];
                if (QcfLibrary.Has(v)) { s.MotifNames[k] = v; s.MotifVariants++; }
            }
            snap = s;
        }

        // The shader to play for this family shader and matter: its variant when loaded, else the shader itself.
        public static string Choose(string shader, int matter)
        {
            Snapshot s = snap; string[] row;
            if (shader == null || matter <= 0 || matter >= Matters.Length || !s.ByBase.TryGetValue(shader, out row)) return shader;
            return row[matter];
        }
        // "_QebMotif_<motif>" when loaded, else null (nothing is drawn).
        public static string Motif(int motif)
        {
            return motif <= 0 || motif >= Motifs.Length ? null : snap.MotifNames[motif];
        }
        // v0.5.3 leaf names (coordinator, 2026-12-05): a variant is "<base>_<matter>" / "_QebMotif_<motif>" (shader path
        // "Hidden/Qeb/<base>_<matter>"), because Qud Shader Library 1.2.0 registers a bundle shader under the text after the
        // LAST '/' of its path (ShaderRegistry.cs line 126, VERIFIED_LOCAL): the leaf must be unique. Base names ("_QebStrike")
        // have no '_' after the first character; a legacy "<base>/<x>" name also counts as a variant.
        public const string Sep = "_";
        public static bool IsVariant(string name) { return name != null && (name.IndexOf('/') >= 0 || name.IndexOf('_', 1) > 0); }
        public static int VariantCount { get { return snap.Variants; } }
        public static int MotifCount { get { return snap.MotifVariants; } }
        public static string Note { get { Snapshot s = snap; return s.Variants + " matter variants of " + s.ByBase.Count + " family shaders, " + s.MotifVariants + " motif variants"; } }

        // ---- warm-up scope (INTEGRATION.md section 14): the variants likely for the current player. The lineage's own
        // matters (matter1 and matter2 of its Lineage recipe, LM1 / LM2 of RecipeFx.xml) in every family shader that has
        // them, plus its motif (LMf). Nothing else: the other ~200 variants are created by the driver on first use.
        public static List<string> ForLineage(QcfTable t, string lineage)
        {
            var list = new List<string>();
            if (t == null || string.IsNullOrEmpty(lineage)) return list;
            Snapshot s = snap;
            int m1 = (int)Math.Floor(t.Id("LM1", lineage, 0f) + 0.5f), m2 = (int)Math.Floor(t.Id("LM2", lineage, 0f) + 0.5f);
            foreach (KeyValuePair<string, string[]> k in s.ByBase)
            {
                if (m1 > 0 && m1 < Matters.Length && IsVariant(k.Value[m1])) list.Add(k.Value[m1]);
                if (m2 > 0 && m2 != m1 && m2 < Matters.Length && IsVariant(k.Value[m2])) list.Add(k.Value[m2]);
            }
            string motif = Motif((int)Math.Floor(t.Id("LMf", lineage, 0f) + 0.5f));
            if (motif != null) list.Add(motif);
            return list;
        }
    }
}
