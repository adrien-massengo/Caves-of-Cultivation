// _QebStrike v0.5.3: the blow of a natural weapon (InnateHit, 0.5 s, critical 0.7 s) or a technique's damage packet
// (Strike, 0.4 s) on the defender's cell (original work of this project; owner: combat family artist).
// Contract: docs/v053_elemental_animation/ART_TECH_CONTRACT.md; design and evidence: docs/v053_elemental_animation/
// FAMILY_COMBAT.md. Geometry and timeline: QebStrike.cginc; matter: ../look/QebMatter.cginc through
// ../common/QebCombat3.cginc (one call site per component, contract 7a).
//
// What it draws: the WEAPON's own silhouette (slash crescent, claw rakes, jaws, impact lines and crater, horn, spectral
// hand, gnomon) painted in the matter's ramp, and the MATTER (body, trail, impact, fragments, residue) of the recipe:
//   motion _QR.z: 1 burst (elemental contact: the matter's projectile form lunges in, then its impact blooms),
//                 10 slash, 11 claw rake, 12 bite, 13 blunt crush; 0 = from the weapon kind _QG.x
//   kind _QG.x  : 0 generic (blunt) / technique packet, 1 bite, 2 blunt, 3 horn (blunt + a goring horn; slash when the
//                 motion is 10), 4 elemental contact, 5 spectral touch (a ghost hand), 6 void / space edge (an erasing
//                 crease that folds the map shut), 7 time gnomon (a stepped clock hand with echoes)
//   _QG.y tier 0..1 and _QG.w critical: size (tier: S grows with tier^2, a heavy ground wave of the matter from tier
//   0.55; critical: a crossing second slash, a fourth rake, longer teeth, a local
//   flood E0 that is a dark frame under the flash limiter), _QG.z killed: the defender's tile crumbles into flakes.
//   A damage packet (_QC.w ~ 0.5, kind 0) is E2: a small puff of the technique's matter at 0.06, no wind-up.
//   _QR.x/_QR.w matter1 and its palette variant (holy / demonic recolour the matter, they never replace it),
//   _QR.y/_QO.w matter2 as fragments and accents, _QC.z alignment: a hit-scale ornament (rays / thorns).
// Reduced motion: no map warping (dent, crease), no flood; shapes appear at full sweep and fade from the tail.
// Quality 0: no particles or ornaments. Far pixels return the map untouched.
Shader "Hidden/Qeb/_QebStrike"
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
            #include "../../QebFx.cginc"
            #include "../look/QebLook.cginc"
            #include "../look/QebMatter.cginc"
            #include "../look/QebOrnament.cginc"
            #include "../common/QebCombat3.cginc"
            #include "QebStrike.cginc"

            sampler2D _QAtlas;  // reserved by the contract (section 3); unused
            float4 _QG;         // weapon kind, tier 0..1, killed 0/1, critical 0/1

            float4 frag(v2f_img i) : SV_Target
            {
                float2 vuv = q_vuv(i.uv);
                float3 src = q_map(vuv).rgb;
                float env = saturate(_Amt);
                [branch] if (env <= 0.0) return float4(src, 1.0);

                float kind = floor(_QG.x + 0.5);
                float tier = saturate(_QG.y), killed = step(0.5, _QG.z), crit = step(0.5, _QG.w);
                float packet = step(0.25, Q_VARIANT) * step(Q_VARIANT, 0.75) * step(kind, 0.5);
                float2 D = _QD.zw, A = _QD.xy;
                if (dot(abs(_QD), 1.0.xxxx) < 1e-3) { D = q_cell(_Focus.xy); A = D - float2(1.0, 0.0); }
                // tier grows the blow with tier^2 (fix round: tier max 1.52x tier 0, the default tier 0.5 stays ~1.16x)
                float S = (1.0 + 0.1 * tier + 0.42 * tier * tier + 0.32 * crit) * lerp(1.0, 0.8, packet);
                float2 p = q_iso(vuv, D);
                // reach: rising matter goes higher than it falls; nothing is drawn beyond (map untouched)
                [branch] if (length(p * float2(1.0, p.y < 0.0 ? 0.55 : 1.0)) > 2.9 * S) return float4(src, 1.0);

                float seed = Q_SEED + floor(D.x) * 13.0 + floor(D.y) * 71.0;
                float2 dir = cx_dir(A, D, seed);
                float u = saturate(_Prog);
                float ui = packet > 0.5 ? 0.06 : SK_UI;
                int m = qm_matter1(), v = qm_variant1();
                cx_palInit(m, v);
                // motion: the recipe's, else from the weapon kind
                int mo = (int)floor(_QR.z + 0.5);
                if (mo <= 0) mo = kind == 1.0 ? QMO_BITE : (kind == 3.0 ? QMO_SLASH : (kind == 4.0 || kind == 5.0 ? QMO_BURST : QMO_BLUNT));
                if (packet > 0.5) mo = QMO_BURST;
#if defined(CX_LAB_KIND)
                kind = CX_LAB_KIND;    // lab only (tools/lab.py): fold the dispatch to one weapon for fast iteration
#endif
#if defined(CX_LAB_MO)
                mo = CX_LAB_MO;
#endif
                float horn = step(2.5, kind) * step(kind, 3.5);

                CxSlots s = cx_slots0();
                QmPaint pre = qm_zero(), post = qm_zero();
                post.glowAir = 1.0;
                float2 warp = 0.0;
                // spectral touch: the ghost's grave-chill hand; the soul's essence touch is a lantern that draws a wisp out
                // (both are kind 5 in the director's table: the soul lineage has no matter2 and the spirit palette)
                bool essence = m == QM_SOUL && (v == QV_JADE || qm_weight2() <= 0.0);
                [branch] if (kind == 5.0 && essence)          sk_essence(s, pre, post, p, dir, S, u, ui, seed, m, v);
                else [branch] if (kind == 5.0)                sk_spectral(s, pre, post, p, dir, S, u, ui, seed, m, v);
                else [branch] if (kind == 7.0)                sk_gnomon(s, pre, post, p, dir, S, u, ui, seed, m, v);
                // edge: the void's erasing rim (a tear), space's crease (two cuts, the strip between them slides)
                else [branch] if (kind == 6.0 && m == QM_SPACE) sk_crease(s, pre, post, warp, p, dir, S, u, ui, crit, seed, m, v);
                else [branch] if (kind == 6.0)                sk_slash(s, pre, post, warp, p, dir, S, u, ui, crit, seed, m, v, 1.0);
                else [branch] if (mo == QMO_SLASH)            sk_slash(s, pre, post, warp, p, dir, S, u, ui, crit, seed, m, v, 0.0);
                else [branch] if (mo == QMO_CLAW)             sk_claw(s, pre, post, p, dir, S, u, ui, crit, seed, m, v);
                else [branch] if (mo == QMO_BITE)             sk_bite(s, pre, post, p, dir, S, u, ui, crit, seed, m, v);
                // (gravity: fxc 10 reports X4029 "infinite loop" in QebMatterB qb_gravRings when the blunt path is inlined
                //  with the gravity matter; no blueprint blunts with gravity, so its crush falls back to the contact bloom)
                else [branch] if ((mo == QMO_BLUNT || horn > 0.5) && m != QM_GRAVITY) sk_blunt(s, pre, post, warp, p, dir, S, u, ui, crit, horn, seed, m, v);
                else                                          sk_contact(s, pre, post, p, dir, S, u, ui, packet, crit, seed, m, v);

                // tier: the second element of a high-tier blow and a longer fan of fragments
                float tierK = tier * (1.0 - packet);
                sk_tierWave(pre, p, S, u, ui, tierK, seed);
                s.pScale *= 1.0 + 0.4 * smoothstep(0.55, 0.95, tierK);
                // killed: the silhouette collapses into the ground (warp, off in reduced motion)
                [branch] if (killed > 0.5) sk_killWarp(warp, p, S, u, ui);
                // killed: the matter's own impact gives way to the death beat (the burn and flakes must read)
                s.iW *= 1.0 - 0.85 * killed * qm_win(u, ui + 0.04, 0.3);
                // critical: the local E0 flood (frame 1 flood, frame 2 dark; only the dark frame under the flash limiter),
                // shaped as a ragged vignette (dark towards a broken rim, the creature lighter), never a perfect disc
                float e = cx_energy(qm_importance(), q_grand(), 0.3 * tier + 0.25 * crit);
                warp += cx_impactWarp(s, _T, e, seed);                                   // contract 7f: impact displacement
                float3 base = src;
                [branch] if (abs(warp.x) + abs(warp.y) > 1e-5) base = q_mapLod(vuv + qm_warpVuv(warp)).rgb;
                [branch] if (crit > 0.5 && Q_CALM < 0.5)
                {
                    float fm = cx_vignette(p, 2.2 * S, seed, u);
                    base = cx_flood(base, v, fm * q_pulse(u, ui - 0.005, ui, ui + 0.03, ui + 0.04),
                                    fm * q_pulse(u, ui + 0.03, ui + 0.04, ui + 0.07, ui + 0.09));
                }

                // the matter: one call per component (cx_paintMatter), between the weapon's under- and over-paint
                QmPaint Pt = pre;
                // a soft contact shadow under the defender (readability; no cell box)
                cx_contactShadow(Pt, p, S, qm_win(u, 0.0, 0.1) * (1.0 - qm_win(u, 0.6, 0.9)) * (1.0 - packet), seed);
                cx_paintMatter(s, _T, e, seed, Pt);
                // hit-scale alignment ornament (E1: a few rays / thorns, short)
                // quality 0 drops the ornament through its weight (rule 7c.2: no compound quality gate round a library call;
                // measured: "Q_ALIGN > 0.5 && Q_QUALITY >= 0.5" here overflows fxc in every variant, stack gate 2026-12-06)
                [branch] if (Q_ALIGN > 0.5)
                {
                    float wa = step(0.5, Q_QUALITY) * qm_win(u, ui - 0.04, ui + 0.02) * (1.0 - qm_win(u, 0.55, 0.85));
                    QmCtx oc = qm_ctx(p, float2(0.0, -1.0), _T, u, 0.5, 0.8 * S, seed, v);
                    qo_alignment(Q_ALIGN, oc, 0.75 * S - length(p), wa * 0.6, Pt);
                }
                [branch] if (killed > 0.5) sk_killed(post, p, S, u, ui, seed, m, v);
                cx_merge(Pt, post);
                // everything ends softly before the reach (no visible cut where the pass returns early)
                float rim = 1.0 - smoothstep(2.2 * S, 2.9 * S, length(p * float2(1.0, p.y < 0.0 ? 0.55 : 1.0)));
                return float4(qm_resolve(base, Pt, env * rim, 0.45), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
