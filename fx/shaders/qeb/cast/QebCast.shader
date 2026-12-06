// _QebCast v0.5.3: a technique (TechniqueResolved, 0.9-1.4 s) from the caster to the cells it really affects (original
// work of this project; owner: combat family artist). Contract: docs/v053_elemental_animation/ART_TECH_CONTRACT.md;
// design and evidence: docs/v053_elemental_animation/FAMILY_COMBAT.md. Geometry and timeline by motion: QebCast.cginc;
// matter: ../look/QebMatter.cginc through ../common/QebCombat3.cginc (one call site per component, contract 7a).
//
// Timeline (E3): anticipation at the caster (the matter's own particles converge, the map contracts and darkens round a
// core of the matter) -> release -> travel -> impact on the TRUE cells of _QMask -> secondary -> residue that erodes.
//   motion _QR.z: 1 burst, 2 projectile, 3 lob, 4 beam, 5 cone / breath, 6 disc eruption, 7 self nova, 8 link,
//                 9 law pattern, 10 slash, 11 claw (as slash), 12 bite (as burst), 13 blunt (as shockwave), 14 shockwave,
//                 15 ground eruption, 16 implosion, 17 vortex, 18 descend, 19 rain, 20 sweeping front, 21 chain (as
//                 link), 22 orbit; 0 = from the v0.5.2 shape _QC.y (0 burst, 1 projectile, 2 beam, 3 cone, 4 disc,
//                 5 aura, 6 link, 7 pattern)
//   _QR.x/_QR.w matter1 + palette variant (holy / demonic recolour the matter and add the ornament, never replace it),
//   _QR.y/_QO.w matter2 drawn as accents beside it (contract 2.5 / 7a.4), _QO.z importance (size, 2 blades, ornaments),
//   _QC.z alignment: qo_alignment round the impact. Motifs are NOT drawn here (contract 7b: the director plays the
//   _QebMotif layer next to this effect; class and window per motion in FAMILY_COMBAT.md).
//   _QD.xy caster cell, _QD.zw aim cell, _QMask the technique's cells, _QA stage / power / seed / quality.
//   _QLab: lab-only concept switch (x: projectile concept, 0 comet = the game, 1 serpent bolt); never sent by the game.
// Reduced motion: no lensing / shock distortion (qm_warpVuv), matter drifts slowly; quality 0: no particles, ornaments.
// Far pixels return the map untouched.
Shader "Hidden/Qeb/_QebCast"
{
    Properties
    {
        _MainTex ("Screen", 2D) = "white" {}
        _QMask ("mask", 2D) = "black" {}
        _QNoise ("noise", 2D) = "gray" {}
        _QAtlas ("atlas", 2D) = "black" {}
    }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 4.5   // ps_5_0 on D3D11 = the profile validated offline (d3dlab, stack gate); ps_4_0 fails X4007 (contract 7e)
            #define QEB_ONLY_MATTER -1   // QEB_VARIANTS
            #define CX_WITH_RIM 1
            #include "../../QebFx.cginc"
            #include "../look/QebLook.cginc"
            #include "../look/QebMatter.cginc"
            #include "../look/QebOrnament.cginc"
            #include "../common/QebCombat3.cginc"
            #include "QebCast.cginc"

            sampler2D _QAtlas;  // reserved by the contract (section 3); unused
            float4 _QLab;       // lab only (see above); 0 in the game

            float4 frag(v2f_img i) : SV_Target
            {
                float2 vuv = q_vuv(i.uv);
                float3 src = q_map(vuv).rgb;
                float env = saturate(_Amt);
                [branch] if (env <= 0.0) return float4(src, 1.0);

                float2 O = _QD.xy, T = _QD.zw;
                if (dot(abs(_QD), 1.0.xxxx) < 1e-3) { T = q_cell(_Focus.xy); O = T; }
                float seed = Q_SEED + floor(O.x) * 3.0 + floor(T.y) * 7.0;
                CsIn I;
                I.p = q_iso(vuv, O); I.pt = q_iso(vuv, T);
                I.ot = cx_iso(T - O); I.L = length(I.ot); I.dir = cx_dir(O, T, seed);
                I.u = saturate(_Prog); I.imp = qm_importance(); I.seed = seed; I.lab = _QLab.x;
                I.S = (0.85 + 0.06 * clamp(Q_STAGE, 0.0, 5.0)) * (1.0 + 0.1 * saturate(Q_POWER));
                // motion: the recipe's, else from the v0.5.2 shape
                int mo = (int)floor(_QR.z + 0.5);
                if (mo <= 0)
                {
                    int sh = (int)floor(_QC.y + 0.5);
                    mo = sh == 1 ? QMO_PROJECTILE : (sh == 2 ? QMO_BEAM : (sh == 3 ? QMO_CONE : (sh == 4 ? QMO_DISC : (sh == 5 ? QMO_NOVA : (sh == 6 ? QMO_LINK : (sh == 7 ? QMO_PATTERN : QMO_BURST))))));
                }
#if defined(CX_LAB_MO)
                mo = CX_LAB_MO;        // lab only (tools/lab.py): fold the dispatch to one motion for fast iteration
#endif
                // ---- the mask: the cells the technique really affects (seen cells only); a black mask = no area
                float4 mk = q_mask(vuv);
                float4 mT = q_maskCell(T);
                float probe = max(max(mT.r, q_maskCell(O).r), q_maskCell(lerp(O, T, 0.5)).r);
                probe = max(probe, max(q_maskCell(O + float2(I.dir.x, I.dir.y / q_cellAspect()) * 1.5).r, q_maskCell(O + float2(I.dir.x, I.dir.y / q_cellAspect()) * 3.0).r));
                float hasMask = step(0.51, probe);
                I.Rm = hasMask > 0.5 ? clamp(q_maskDist(mT), 0.8, 6.0) : 1.2;
                // the area's outline: the true cells, corners rounded towards an ellipse round the aim and roughened by
                // noise, so the matter's border never draws the mask's square (it stays inside the cells + 0.25)
                // (only for an area round the aim; cones, beams and lines keep their cells, roughened)
                float rough = 0.35 * (q_noise(I.pt * 1.7 + seed) - 0.5);
                float dmC = mT.r > 0.5 ? (I.Rm + 0.45) - length(I.pt * float2(1.0, 1.12)) + rough : 1e5;
                I.dm = hasMask > 0.5 ? min(q_areaDist(mk, vuv) + 0.25 + 0.6 * rough, dmC) : -8.0;
                I.RmO = hasMask > 0.5 ? clamp(q_maskDist(q_maskCell(O)), 1.2, 6.0) : 1.8;
                I.area = hasMask > 0.5 ? cx_dens(-I.dm, 0.3) : qm_soft(length(I.pt) - I.Rm, 0.4);
                I.order = mk.a; I.lines = mk.g;

                // ---- reach: pixels beyond every part of this motion return the map untouched
                float sP = saturate(dot(I.p, I.ot) / max(I.L * I.L, 1e-4));
                float dSeg = length(I.p - I.ot * sP);
                float near = length(I.p) - 2.0;
                near = min(near, length(I.pt * float2(1.0, I.pt.y < 0.0 ? 0.42 : 1.0)) - (I.Rm + 2.8));
                near = min(near, hasMask > 0.5 ? -I.dm - 1.6 : 1e5);
                near = min(near, (mo == QMO_PROJECTILE || mo == QMO_LOB || mo == QMO_BEAM || mo == QMO_LINK || mo == QMO_CHAIN) ? dSeg - (mo == QMO_LOB ? 2.8 : 1.6) : 1e5);
                near = min(near, (mo == QMO_RAIN || mo == QMO_DESCEND) ? max(abs(I.pt.x) - I.Rm - 2.0, max(-I.pt.y - 9.5, I.pt.y - I.Rm - 1.5)) : 1e5);
                near = min(near, (mo == QMO_NOVA) ? length(I.p) - I.RmO - 2.0 : 1e5);
                [branch] if (near > 0.0) return float4(src, 1.0);

                int m = qm_matter1(), v = qm_variant1();
                cx_palInit(m, v);
                CxSlots s = cx_slots0();
                QmPaint pre = qm_zero(), post = qm_zero();
                post.glowAir = 1.0;
                float2 warp = 0.0;
                csGon = 0.0;
                [branch] if (mo == QMO_PROJECTILE || mo == QMO_LOB)      cs_projectile(s, pre, post, I, m, mo == QMO_LOB ? 1.0 : 0.0);
                else [branch] if (mo == QMO_BEAM || mo == QMO_LINK || mo == QMO_CHAIN) cs_beam(s, pre, post, I, m, mo == QMO_BEAM ? 0.0 : 1.0);
                else [branch] if (mo == QMO_CONE)                         cs_cone(s, pre, post, I, m);
                else [branch] if (mo == QMO_DISC || mo == QMO_PATTERN || mo == QMO_VORTEX) cs_area(s, pre, post, I, m, mo == QMO_DISC ? 0 : (mo == QMO_PATTERN ? 1 : 2));
                else [branch] if (mo == QMO_NOVA || mo == QMO_SHOCKWAVE || mo == QMO_BLUNT) cs_wave(s, pre, post, warp, I, m, mo == QMO_NOVA ? 0.0 : 1.0);
                else [branch] if (mo == QMO_SLASH || mo == QMO_CLAW)     cs_slash(s, pre, post, I, m, mo == QMO_CLAW ? 1.0 : 0.0);
                else [branch] if (mo == QMO_ERUPTION)                     cs_eruption(s, pre, post, I, vuv, m);
                else [branch] if (mo == QMO_IMPLOSION)                    cs_implosion(s, pre, post, warp, I, m);
                else [branch] if (mo == QMO_RAIN || mo == QMO_DESCEND)    cs_rain(s, pre, post, I, vuv, m, mo == QMO_DESCEND ? 1.0 : 0.0);
                else [branch] if (mo == QMO_FRONT)                        cs_front(s, pre, post, I, m);
                else [branch] if (mo == QMO_ORBIT)                        cs_orbit(s, pre, post, I, m);
                else                                                      cs_burst(s, pre, post, I, m);

                // the anticipation requested by the motion, in the matter's own gathering motion (drawn once)
                cs_gatherPaint(s, pre, post, warp, I.u, seed, m);
                float e = cx_energy(I.imp, q_grand(), 0.0);
                warp += cx_impactWarp(s, _T, e, seed);                                   // contract 7f: impact displacement
                float3 base = src;
                [branch] if (abs(warp.x) + abs(warp.y) > 1e-5) base = q_mapLod(vuv + qm_warpVuv(warp)).rgb;
                QmPaint Pt = pre;
                cx_paintMatter(s, _T, e, seed, Pt);
                // alignment ornament round the matter's landing (holy: rays, partial haloes, feathers; demonic: smoke,
                // hooked thorns, chains), from the impact to the residue
                // quality 0 drops the ornament through its weight (rule 7c.2: no compound quality gate round a library call;
                // measured: "Q_ALIGN > 0.5 && Q_QUALITY >= 0.5" here overflows fxc in every variant, stack gate 2026-12-06)
                [branch] if (Q_ALIGN > 0.5)
                {
                    float wa = step(0.5, Q_QUALITY) * qm_win(I.u, 0.25, 0.4) * (1.0 - qm_win(I.u, 0.78, 0.98));
                    // round the landing: the aim's area, or the middle of a cone's cells (its aim may lie beyond them)
                    float Rc = clamp(I.L, 3.0, 7.0);
                    float2 oq = mo == QMO_CONE ? I.p - I.dir * (0.55 * Rc) : I.pt;
                    bool stream = mo == QMO_BEAM || mo == QMO_LINK || mo == QMO_CHAIN;
                    // sized so the ornament reads (feathers / script, thorns / chains): a cone's ornament spans half the
                    // jet, a stream's sits round its landing at 1.6 cells
                    float Ro = mo == QMO_CONE ? 0.45 * Rc : (stream ? 1.6 : I.Rm + 0.4);
                    // a cone's ornament lives in the JET's own frame (fix round, CATALOGUE_REVIEW tech-demonic-cone: on the
                    // cells' outline it drew a dashed crimson diamond round the whole cone and behind the caster): its
                    // distance is the jet's two flanks, cut by the advancing front and by the mouth, so thorns hook out of
                    // the jet's sides only; the frame is turned so that the ornament's chain lane runs ALONG the jet axis
                    float2 la = cx_loc(I.p, I.dir);
                    float2 oc0 = mo == QMO_CONE ? (la.x - 0.55 * Rc) * float2(0.8, -0.6) + la.y * float2(0.6, 0.8) : oq + float2(0.0, 0.3);
                    // a cone's ornament stays below the rune-arc importance of qo_demon (its circles of runes round the
                    // cone's middle read as dashed arcs round the whole cone) and keeps the chains (importance 0.48)
                    QmCtx oc = qm_ctx(oc0, float2(0.0, -1.0), _T, I.u, mo == QMO_CONE ? min(0.5 + 0.5 * I.imp, 0.74) : 0.5 + 0.5 * I.imp, Ro + 0.2, seed, v);
                    float dO = Ro - length(oq * float2(1.0, 1.2));
                    float dJet = min(0.25 + 0.42 * max(la.x, 0.0) - abs(la.y), la.x - 0.75);
                    if (mo == QMO_CONE) { dO = min(dJet, Rc * q_easeOut(qm_win(I.u, 0.2, 0.62)) + 0.3 - length(I.p)); wa *= smoothstep(0.3, 0.9, la.x); }
                    qo_alignment(Q_ALIGN, oc, dO, wa, Pt);
                }
                cx_merge(Pt, post);
                return float4(qm_resolve(base, Pt, env, 0.4), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
