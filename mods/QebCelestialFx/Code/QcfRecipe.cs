using System;
using UnityEngine;

// v0.5.3 visual identity recipe of one effect: the uniforms _QR and _QO of docs/v053_elemental_animation/ART_TECH_CONTRACT.md
// sections 3 and 11, from the generated id sets of RecipeFx.xml and EvolutionRecipe.xml (scripts/v053/gen_recipes.py).
//   _QR = (matter1, matter2, motion, palette variant of matter1)
//   _QO = (palette variant of matter2, motif, importance 0..1, weight of matter2 0..1)
// 0 always means "derive / none": the shader derives matter1 from the element (_QC.x) and the motion from the shape (_QC.y).
// Pure data, no Unity object, no game object: any thread (the table is immutable after Load). scripts/v053/fxspec.py
// implements the same rules for the lab; the offline test (tests/v053/offline/FxTest53.cs) checks both agree.
namespace QebCelestialFx
{
    public struct QcfRecipeValue
    {
        public Vector4 QR, QO;
        public string Source;       // ability | law | lineage | spawn | evolution | status | none (+ ":key")
    }

    public static class QcfRecipe
    {
        // A key RESOLVES in a family when the FIRST set of the family has a row for it (RecipeFx.xml header); the family's
        // other sets then give 0 when they have no row. A family whose matter2 is set but which has no weight set at all for
        // the key (the spawn family writes no SpW2) shows matter2 at this weight instead of hiding it (reported as a data gap).
        public const float MissingWeight2 = 0.3f;

        // Importance by event class when no Im row resolves (contract section 3): 0 basic hit, 0.35 technique,
        // 0.6 signature / support / passive, 0.8 Domain, 1 ultimate / evolution. Statuses: 0.6 (passive), proposed.
        public static float DefaultImportance(QcfCue c)
        {
            switch (c.Class)
            {
                case QcfClass.InnateHit: case QcfClass.Strike: case QcfClass.WorldChanged: return 0f;
                case QcfClass.Technique: return c.Slot == "s" || c.Slot == "p" ? 0.6f : 0.35f;
                case QcfClass.DomainOpen: case QcfClass.DomainBeat: return 0.8f;
                case QcfClass.UltimateWindup: case QcfClass.UltimateFront: case QcfClass.Evolution: return 1f;
                case QcfClass.PassiveRim: case QcfClass.PassivePulse: case QcfClass.Status: return 0.6f;
                default: return 0.35f;      // spawns, relocations, tempering
            }
        }

        public static QcfRecipeValue Resolve(QcfTable t, QcfCue c)
        {
            var r = new QcfRecipeValue();
            float im = DefaultImportance(c);
            switch (c.Class)
            {
                case QcfClass.Evolution:
                    // key = the edge id (the event's Type); importance 1; motion 0 (the evolution shaders have their own)
                    if (t.HasId("EvM1", c.Type))
                    {
                        Family(t, c.Type, "EvM1", "EvM2", null, "EvP1", "EvP2", "EvMf", null, "EvW2", im, out r.QR, out r.QO);
                        r.Source = "evolution"; return r;
                    }
                    break;
                case QcfClass.SpawnIn: case QcfClass.SpawnOut:
                    // key = the spawn kind (Type). The spawn's Law holds its group and its Ability the technique: not used.
                    if (t.HasId("SpM1", c.Type))
                    {
                        Family(t, c.Type, "SpM1", "SpM2", "SpMo", null, null, "SpMf", null, "SpW2", im, out r.QR, out r.QO);
                        r.Source = "spawn"; return r;
                    }
                    r.QO.z = im; r.Source = "none"; return r;
                case QcfClass.Status:
                    // key = the effect class name (Type); the indicator style goes to _QG.x (table)
                    if (t.HasId("StM1", c.Type))
                    {
                        Family(t, c.Type, "StM1", null, null, null, null, null, null, null, im, out r.QR, out r.QO);
                        r.Source = "status"; return r;
                    }
                    r.QO.z = im; r.Source = "none"; return r;
            }
            // Ability -> Law -> Lineage -> 0 (element). A technique damage packet carries the Ability, Law and Lineage it
            // inherited from its actor's last technique (QcfBusAdapter), else the actor's lineage, else nothing.
            if (t.HasId("M1", c.Ability))
            {
                Family(t, c.Ability, "M1", "M2", "Mo", "P1", "P2", "Mf", "Im", "W2", im, out r.QR, out r.QO);
                r.Source = "ability"; return r;
            }
            if (t.HasId("LawM1", c.Law))
            {
                // LawMo is the Domain motion of the law: used for the Domain itself and its beats only; any other event
                // that falls back to its law keeps motion 0 (the shader derives it from the shape id).
                bool domain = c.Class == QcfClass.DomainOpen || c.Class == QcfClass.DomainBeat;
                Family(t, c.Law, "LawM1", "LawM2", domain ? "LawMo" : null, "LawP1", "LawP2", "LawMf", null, "LawW2", im, out r.QR, out r.QO);
                r.Source = "law"; return r;
            }
            if (t.HasId("LM1", c.Lineage))
            {
                Family(t, c.Lineage, "LM1", "LM2", null, "LP1", "LP2", "LMf", null, "LW2", im, out r.QR, out r.QO);
                r.Source = "lineage";
            }
            else { r.QO.z = im; r.Source = "none"; }
            // a natural-weapon hit moves as its weapon (WMo by blueprint = the event's Type), whatever its lineage
            if (c.Class == QcfClass.InnateHit || c.Class == QcfClass.Tempered) r.QR.z = t.Id("WMo", c.Type, r.QR.z);
            return r;
        }

        static void Family(QcfTable t, string key, string m1, string m2, string mo, string p1, string p2, string mf, string imSet, string w2, float im,
            out Vector4 qr, out Vector4 qo)
        {
            float matter2 = Get(t, m2, key);
            float weight = w2 == null ? 0f : t.Id(w2, key, -1f);
            if (weight < 0f) weight = matter2 != 0f && t.SetSize(w2) == 0 ? MissingWeight2 : 0f;
            qr = new Vector4(Get(t, m1, key), matter2, Get(t, mo, key), Get(t, p1, key));
            qo = new Vector4(Get(t, p2, key), Get(t, mf, key), imSet == null ? im : t.Id(imSet, key, im), weight);
        }
        static float Get(QcfTable t, string set, string key) { return set == null ? 0f : t.Id(set, key, 0f); }

        public static string Text(QcfRecipeValue r)
        {
            return "_QR=(" + N(r.QR.x) + "," + N(r.QR.y) + "," + N(r.QR.z) + "," + N(r.QR.w) + ") _QO=(" + N(r.QO.x) + "," + N(r.QO.y) + "," + N(r.QO.z) + "," + N(r.QO.w) + ") from " + r.Source;
        }
        static string N(float v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
    }
}
