// QEB Celestial Effects v0.5.3: the Dao Domain, play name "_QebDomain" (original work of this project).
// Contract: docs/v053_elemental_animation/ART_TECH_CONTRACT.md (rules 2.19, 7a, 8, 10), family values
// docs/post_v051_training_and_shader/SHADER_CONTRACT.md 4 / 4a; art target ART_DIRECTION.md E4 / E5;
// notes and evidence: docs/v053_elemental_animation/FAMILY_DOMAIN.md.
//
// Concept "living realm" (chosen in the bake-off, FAMILY_DOMAIN.md section 2): the caster's world laid over the true
// cells of the Domain. Back to front:
//   surround   the map just outside the rim darkens, so the realm stands out (no glow ring)
//   re-grade   the map inside, its luminance through matter1's ramp (25-40 %), tile art protected; matter1's refraction
//   floor      matter1's ground (qm_ground) over the whole area: a LIVING floor; matter2 as accent patches
//   channels   the law primitive (_QC.y: basins vents ramparts circuit fork aisles orbits wave fans spokes plates vanes
//              wells) carved into the floor as meandering rivers of matter whose width breathes, FLOWING along the law
//              (QD_MAT: molten crust / still facets / airy streaks / negative lanes); the beat runs down them
//   band       one rotating band inside the rim (law script, clock ticks, trigram bars, holy feathers, demonic thorns)
//   rim        matter1's own rim (qm_rim), inscribed by three styluses of matter, eroded on the close
//   bodies     ONE qm_body call shared per pixel by: the manifestations rising at the primitive's nodes (breathing,
//              flaring as the beat passes), the struck creatures' flares (_Hit0..3), the styluses' heads (opening) and,
//              Enhanced / stage 5, four rim pillars and the boundary CURTAIN (the Firmament reinterpreted as matter)
//   particles  matter1's particles in a slowly ORBITING frame (the realm turns), denser on channels, the beat front,
//              the hits; matter2 as a second accent species
//   alignment  holy: the band carries feathers and gold script; demonic: hooked thorns and sigils, crimson re-grade
//              (ART_DIRECTION E4; qo_alignment is not called: the band is the Domain's ornament, and compile time)
//   Enhanced / stage 5 (big): a second counter-rotating band, a GREAT RING of seals floating above the realm (sky
//              scale), curtain and pillars, a torn shockwave of matter on beats (strength 1.3)
// Timeline: opening 1.6 s (1.8 s big) on _T: 0-0.15 surround dims, styluses inscribe the rim; 0.12-0.55 the floor
//   spreads from the anchor behind a noisy crest; 0.48-0.72 the band is drawn, then turns (1 rev / 16 s); 0.62-0.95
//   manifestations rise one after another, particles start; big: great ring 0.7-0.95, curtain and pillars rise in the
//   last 0.4 s. Beat (_Beat): a pulse of matter runs out from the anchor along the channels in 0.5 s, manifestations
//   flare as it passes, struck creatures flare. Close (_Close, 1.2 s): band retracts slot by slot, manifestations sink,
//   the floor recedes to the anchor, the rim erodes, a last broken ring of matter fades.
// Reduced motion (_QB.x): no warp, band still, no orbit, no travelling fronts (fades instead), beats swell gently.
// Flash limit: nothing flashes (beats are matter pulses). Quality 0: no particles, refraction, second band, great ring,
// curtain.
// FIX ROUND (CATALOGUE_REVIEW.md 3.2 / 4.2): the band is one continuous carved script (no square slots, no q_rune);
//   the rim carries a matter silhouette (QD_MAT2.y: water / gel breaking waves, soul / mind wisp curtain, lightning arcs,
//   wind streamers, light ragged shafts); light falls in pools (QD_MAT2.x); the plates are slabs with lit lips and dark
//   front faces over dark seams; basins / vents and fork / fans / spokes and plates / vanes have one distinguishing
//   structure each (QebDomainLib.cginc); a holy realm is re-graded ivory-gold with a gold inscription; the Enhanced
//   curtain and pillars are never taller than the map above them (no clip at the screen edge).
// COMPILE: base shader; scripts/v053/gen_variants.py writes variants/QebDomain.<matter>.shader (contract 7a).
// ONE call site per matter1 component (ground rim body particles refract); matter2 painted by the family with its ramp
// colour and motion (QebDomainMotes.cginc), no qm_accent* call (the accent flush compiles away); no node loop, no
// alignment ornament call (measured, FAMILY_DOMAIN.md section 8).
Shader "Hidden/Qeb/_QebDomain"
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
            #include "QebDomainMotes.cginc"
            #include "QebDomainLib.cginc"

            float4 _QF;                         // x radius (cells), y Enhanced 0/1, z follows 0/1
            float4 _Beat;                       // beat: x, y, moment (s), strength (1, Enhanced 1.3)
            float4 _Hit0, _Hit1, _Hit2, _Hit3;  // struck creatures of the last beat: x, y, moment, 1 (unused: w 0)
            float4 _Close;                      // (0, 0, moment, 1) once closing: the pass has 1.2 s
            sampler2D _QAtlas;                  // reserved (contract 3), not sampled

            static const float QD_B = QD_CONCEPT == 2 ? 1.0 : 0.0;   // concept B weight (lab bake-off only)

            float4 frag(v2f_img i) : SV_Target
            {
                float2 vuv = q_vuv(i.uv);
                float4 src = q_map(vuv);
                float amt = saturate(_Amt), T = _T;
                float closing = step(0.5, _Close.w) * step(_Close.z, T);
                float tc = closing * saturate((T - _Close.z) / 1.2);
                float dE = q_mapEdgeDist(vuv);
                [branch] if (amt <= 0.0 || tc >= 1.0 || dE < 0.0) return src;

                // ------------------------------------------------------------------ the area
                float asp = q_cellAspect(), px = q_px();
                float S = clamp(Q_STAGE, 3.0, 5.0), sg = (S - 3.0) * 0.5;
                float enh = saturate(_QF.y);
                float big = saturate(step(4.5, S) + enh);                   // stage 5 or Enhanced: a higher order of power
                float R = max(_QF.x, 1.0);
                float2 c = q_cell(vuv), Pc = c - _QD.xy;
                float2 P = float2(Pc.x, Pc.y * asp);                         // iso from the anchor (y down)
                float dM = q_maskDist(q_mask(vuv));
                float dDom = min(qd_discDist(Pc, R + 0.5, asp), dM + 0.35);  // true circle, cut by the mask (unseen cells)
                float d = min(dDom, dE);                                     // > 0 inside
                int m1c = qm_matter1();
                float4 MB2 = qd_mat2(m1c);                                    // fix round: ground patchiness, rim silhouette
                float reach = max(1.8, MB2.z + 0.3) + big * 3.4;             // pillars / curtain / rim silhouette above the far rim
                [branch] if (d < -reach) return src;
                float realRim = saturate((dE - dDom) * 3.0 + 0.6);           // 0 where the outline is only the map border

                float calm = step(0.5, Q_CALM), qual = Q_QUALITY;
                float tw = T * (1.0 - calm);                                 // drift time, frozen in reduced motion
                float Topen = lerp(1.6, 1.8, big);
                float uo = T / Topen;
                int m1 = qm_matter1(), m2 = qm_matter2(), v1 = qm_variant1(), v2 = qm_variant2();
                float w2 = qm_weight2();
                float4 MB = qd_mat(m1);
                QdRamp Rm = qd_ramp(m1, v1);
                int sp1 = (int)QM_ACC[clamp(m1, 0, 25)].x;                   // matter1's particle species (band beads)
                float holy = qm_holy();
                float seed = Q_SEED, sh = frac(seed * 0.0137) * 61.0;
                float fa = atan2(_QD.w, _QD.z);                              // facing (cell space)
                float energy = saturate(0.55 + 0.15 * sg + 0.2 * big + 0.1 * Q_POWER);
                float2 u = Pc / R;
                float rho = length(u), ang = atan2(u.y, u.x);
                float kr = R * length(float2(cos(ang), asp * sin(ang)));    // iso per unit rho here
                float inside = qm_fill(-d);
                int prim = clamp((int)floor(_QC.y + 0.5), 0, 12);
                float3 base = src.rgb;
                float ink = q_ink(base);

                // ------------------------------------------------------------------ timeline
                float jit = (qn_fbm(P * 0.18 + sh) - 0.5) * 0.18;
                float rj = rho + jit;
                float Fo = 1.2 * q_easeOut(qm_win(uo, 0.12, 0.55));
                float fillO = lerp(smoothstep(0.0, 0.05, Fo - rj), qm_win(uo, 0.1, 0.6), calm);
                float crestO = exp(-pow((Fo - rj - 0.03) / 0.045, 2.0)) * (1.0 - qm_win(uo, 0.45, 0.6)) * (1.0 - calm);
                float Fc = 1.2 * (1.0 - q_easeInOut(qm_win(tc, 0.05, 0.8)));
                float fillC = lerp(smoothstep(0.0, 0.05, Fc - rj), 1.0 - qm_win(tc, 0.05, 0.8), calm);
                float crestC = exp(-pow((Fc - rj - 0.03) / 0.05, 2.0)) * step(0.001, tc) * (1.0 - qm_win(tc, 0.7, 0.85)) * (1.0 - calm);
                float fill = fillO * fillC;
                float floorK = inside * fill;
                // the beat: a pulse of matter from the anchor to the edge in 0.5 s
                float tb = T - _Beat.z;
                float bstr = max(_Beat.w, 0.0);
                float beatOn = step(0.0, tb) * step(tb, 2.5) * step(0.001, bstr) * (1.0 - closing);
                float rB = tb / 0.5;
                float pulseF = beatOn * exp(-pow((rho - rB) / 0.09, 2.0)) * (1.0 - calm);
                float swell = beatOn * calm * qm_bell(tb, 0.0, 1.4);
                float afterB = beatOn * (1.0 - calm) * step(rho, rB) * exp(-max(tb - rho * 0.5, 0.0) / 0.6);
                float pulse = saturate((pulseF + 0.6 * swell) * bstr + 0.35 * afterB);

                QmPaint Pt = qm_zero();
                float pres = qd_presence(vuv);                               // tile art at / next to this pixel
                float quiet = qd_quiet(pres, _QB.y);

                // ------------------------------------------------------------------ refraction and re-grade of the map
                QmCtx cg = qm_ctx(P, float2(0.0, -1.0), tw, 0.5, energy, R, seed, v1);
                // unconditional (gated by multiplication): a refract inside an `if` followed by the warped map sample
                // crashed fxc with a stack overflow in round 1 (fire / water variants)
                float rg = floorK * step(0.5, qual) * (1.0 - calm) * step(0.3, uo);
                float2 warp = qm_warpVuv(qm_refract(m1, cg, rg * 0.6) * amt);
                base = q_mapLod(vuv + warp).rgb;
                float gradeK = floorK * (0.3 + 0.08 * big + 0.12 * QD_B) * (1.0 - 0.9 * ink) * amt;
                // fix round: light falls in POOLS (angel.mandate was "a uniform gold wash"): the floor, the re-grade and the
                // ground are modulated by a slow pattern of pools; between them the floor lies in the matter's shadow
                float pool = smoothstep(0.42, 0.6, qn_fbm(P * 0.19 + sh * 0.021 + float2(0.015, 0.01) * tw));
                float poolK = lerp(1.0, 0.12 + 0.88 * pool, MB2.x);
                base = qm_grade(base, Rm.s, qd_col(Rm, 0.35), qd_col(Rm, 0.7), gradeK * poolK);
                base = qm_grade(base, float3(0.07, 0.01, 0.02), float3(0.42, 0.05, 0.07), float3(0.8, 0.2, 0.14), gradeK * 0.6 * step(1.5, Q_ALIGN));
                // fix round (gravity.apex.holy "too dark to read holy"): a holy realm is re-graded towards ivory and gold
                // (as a demonic one towards crimson), so even a dark matter's realm reads consecrated
                base = qm_grade(base, float3(0.14, 0.1, 0.05), float3(0.6, 0.47, 0.22), float3(0.98, 0.9, 0.66), gradeK * 0.75 * holy);

                // ------------------------------------------------------------------ surround
                float outK = (1.0 - inside) * smoothstep(-1.6, -0.1, d) * realRim;
                qm_shadeMap(Pt, outK * 0.32 * qm_win(uo, 0.0, 0.15) * (1.0 - qm_win(tc, 0.15, 0.6)), Rm.s);
                qm_shadeMap(Pt, floorK * 0.45 * QD_B, qd_col(Rm, 0.02));     // concept B: the array lies in shadow

                // ------------------------------------------------------------------ the living floor and the law channels
                // round 3 graft from concept B: wider, crisper channels at stage 3 so the law reads at R 6
                float w0 = clamp(0.29 + 0.007 * R, 0.3, 0.4) * lerp(1.0, 1.3, QD_B);
                float2 Pw = P + qn_flow(P * 0.07 + sh * 0.1) * (0.3 + 0.035 * R);    // the channels meander
                QdNode nd = qd_pick(prim, Pw, atan2(Pw.y / asp, Pw.x), R, asp, fa, tw, 0.0);
                QdCh ch = qd_channels(prim, Pw, R, asp, fa, tw, w0, nd);
                ch.d += w0 * 0.75 * (0.5 - qn_tex(float2(ch.s * 0.09, ch.id * 0.37 + sh * 0.01)).r);   // width breathes
                float chSoft = qm_soft(ch.d, 0.35);
                float gIn = floorK * quiet * lerp(1.0, saturate(0.15 + 1.1 * chSoft), QD_B) * poolK;
                qm_ground(m1, cg, gIn, 1.0, Pt);
                qm_shadeMap(Pt, floorK * (1.0 - pool) * 0.3 * MB2.x, Rm.s);    // the floor between the pools
                // round 3 graft from concept B: the floor lies in shadow ROUND creatures (not on them), so a sprite stands
                // on a dark pool inside the living realm (stronger with the readability option _QB.y)
                float onArt = smoothstep(0.36, 0.58, qd_lum(base));
                qm_shadeMap(Pt, floorK * pres * (1.0 - onArt) * (0.2 + 0.4 * _QB.y), Rm.s);
                // matter2 (an accent, contract 7a.4, ART_DIRECTION E4): patches of its own ramp in the floor, a second
                // colour in the band, a second particle species. Painted here with ONE qm_color of matter2 instead of
                // the accent ground / rim calls (each accent call site re-inlines the dynamic ramp table: compile time).
                float3 c2 = w2 > 0.0 ? qm_color(m2, v2, 0.6) : Rm.b;
                float n2f = qn_fbm(P * 0.16 + sh * 0.011 + float2(0.02, -0.01) * tw);
                qm_over(Pt, c2 * lerp(0.75, 1.1, n2f), gIn * w2 * 0.45 * smoothstep(0.56, 0.74, n2f));
                float chPulse = saturate(crestO + 0.5 * crestC + pulse);
                // the beat also runs DOWN the channel as a head of brighter matter (no trail call: compile budget)
                float runK = beatOn * (1.0 - calm) * exp(-pow((ch.s - tb * ch.L / 0.55) / 0.6, 2.0)) * step(ch.d, 0.0);
                float4 MBc = MB;
                [flatten] if (prim == 10) MBc.z = 3.0;                       // plates: the seams are dark cuts, the slabs carry the matter
                qd_fillChannel(MBc, Rm, ch, floorK * lerp(0.55 + 0.45 * quiet, 1.0, QD_B), saturate(chPulse + runK), tw, px, Pt);
                [branch] if (prim == 10 && floorK > 0.0)
                {   // fix round (ice.glacier "a pale-blue polygon line network"): the plates are SLABS: a top of the matter's
                    // body (each its own tone), a lit upper lip where the seam lies above, a dark front face where it lies
                    // below (the slab stands up out of its seam), a crack across some of them
                    float2 pl = qd_plates(Pw, R, asp, fa, w0);
                    float2 plU = qd_plates(Pw + float2(0.0, -0.22), R, asp, fa, w0);
                    float2 plD = qd_plates(Pw + float2(0.0, 0.26), R, asp, fa, w0);
                    float slab = floorK * (1.0 - qm_fill(pl.x)) * lerp(0.7, 1.0, quiet);
                    float hs = q_hash1(pl.y * 1.37 + sh);
                    float tone = 0.3 + 0.24 * hs + 0.1 * (qn_fbm(P * 0.5 + pl.y) - 0.5);
                    qm_over(Pt, qd_col(Rm, tone), slab * 0.55);
                    qm_over(Pt, qd_col(Rm, 0.78), slab * qm_fill(plU.x) * 0.7);
                    qm_over(Pt, qd_col(Rm, 0.08), slab * qm_fill(plD.x) * 0.75);
                    float2 cq = q_rot(P, hs * 6.0);
                    float crack = q_strokeA(cq.y - 0.18 * sin(cq.x * 2.3 + hs * 9.0) + (hs - 0.5) * 2.0, 0.6 * px) * step(0.55, hs);
                    qm_over(Pt, qd_col(Rm, 0.05), slab * crack * 0.7);
                }
                // the opening / closing front: a crest of matter running over the floor
                float crest = saturate(crestO + crestC) * inside;
                qm_over(Pt, qd_col(Rm, 0.5), crest * 0.45);
                qm_emit(Pt, qd_col(Rm, 0.75), crest * (0.12 + 0.45 * MB.y));

                // ------------------------------------------------------------------ bands (one band call per pixel)
                float Pm = Q_PI * (R + 0.5) * (1.0 + asp);
                int bk = qd_bandKind(m1, Q_ALIGN);
                float tStop = closing > 0.5 ? _Close.z : T;
                float spin = max(tStop - 0.72 * Topen, 0.0) * (1.0 - calm) * Q_TAU / 16.0;
                float relF = frac((ang - fa) / Q_TAU + 1.0);
                float b0 = 0.42 + 0.1 * sg, bw = 0.62 + 0.12 * sg + 0.1 * big;
                float more = qual > 0.5 && (big > 0.5 || QD_B > 0.5) ? 1.0 : 0.0;
                float b1 = b0 + bw + 0.45, bw1 = 0.44 + 0.08 * big;
                // the great ring of seals: floating ABOVE the realm (Enhanced), or the inner script ring of the formation
                // (concept B, on the floor). An ellipse seen from the side, high over the anchor.
                float2 sc = float2(0.0, -lerp(0.36, 0.0, QD_B) * R * asp);
                float2 sr = float2(0.6, lerp(0.6 * 0.42, 0.6, QD_B) * asp) * R;
                float2 sq = (P - sc) / sr;
                float sth = atan2(sq.y, sq.x);
                float dv = (1.0 - length(sq)) * length(sr * float2(cos(sth), sin(sth))) + 0.3;
                int bKind = bk; float bD = d, bB0 = b0, bW = bw, bPm = Pm, bSpin = spin, bSlot = 1.0 - qm_win(tc, 0.0, 0.45), bSeed = sh;
                float bA = ang;
                float bOn = lerp(smoothstep(0.0, 0.03, q_easeOut(qm_win(uo, 0.48, 0.72)) - relF), qm_win(uo, 0.48, 0.72), calm) * realRim;
                [flatten] if (more > 0.5 && d > b1 - 0.2 && d < b1 + bw1 + 0.2)
                {   // the second band, counter-rotating (ticks, or trigram bars when the first band is ticks)
                    bKind = bk == 1 ? 2 : 1; bB0 = b1; bW = bw1; bPm = Pm * 0.94; bSpin = -1.4 * spin; bSeed = sh + 9.0;
                    bOn = lerp(smoothstep(0.0, 0.03, q_easeOut(qm_win(uo, 0.58, 0.8)) - (1.0 - relF)), qm_win(uo, 0.58, 0.8), calm) * realRim;
                }
                else [flatten] if (more > 0.5 && dv > -0.2 && dv < 0.95)
                {
                    float arcs = smoothstep(0.0, 0.04, 0.64 - frac((sth + 0.35) / (Q_TAU / 3.0) + 0.5));
                    // round 3 (slice review: "interior heavy and busy: drop the inner seal ring's opacity or turn it with the
                    // beat only"): the great ring is quieter (seals 0.55, slab 0.16) and turns ONLY with the beat (one
                    // twelfth of a turn, eased, per beat), so the sustain inside the realm is calmer
                    float ringSpin = step(0.0, tb) * step(0.001, bstr) * q_easeInOut(qm_win(tb, 0.0, 0.8)) * Q_TAU / 12.0 * (1.0 - calm);
                    bKind = bk == 2 ? 0 : bk; bD = dv; bB0 = 0.0; bW = 0.66; bPm = Q_PI * (sr.x + sr.y); bSpin = ringSpin; bSlot = 1.0; bSeed = sh + 23.0;
                    bA = sth;
                    bOn = lerp(arcs, 1.0, QD_B) * q_easeOut(qm_win(uo, 0.7, 0.95)) * (1.0 - qm_win(tc, 0.0, 0.4)) * lerp(0.55, 1.0, QD_B);
                    // the floating ring is an object: a translucent slab of the matter's shadow behind its seals
                    qm_shadeMap(Pt, bOn * 0.3 * (1.0 - QD_B) * qm_soft(abs(dv - 0.33) - 0.3, 2.0 * px), Rm.s);
                }
                [branch] if (more > 0.5 && QD_B < 0.5)
                {   // the great ring floats: its soft shadow lies on the realm's floor 1.4 cells below it
                    float2 sqS = (P - sc - float2(0.0, 1.4)) / sr;
                    float thS = atan2(sqS.y, sqS.x);
                    float dS = (1.0 - length(sqS)) * length(sr * float2(cos(thS), sin(thS))) + 0.3;
                    float onS = q_easeOut(qm_win(uo, 0.7, 0.95)) * (1.0 - qm_win(tc, 0.0, 0.4));
                    qm_shadeMap(Pt, onS * 0.32 * floorK * saturate(1.0 - abs(dS - 0.33) / 0.55), Rm.s);
                }
                bOn *= 1.0 - qm_win(tc, 0.2, 0.55);                              // the close takes the band away whole
                QdRamp RmB = Rm;                                             // holy: the inscription is gold-ivory whatever the matter
                RmB.b = lerp(Rm.b, float3(0.62, 0.46, 0.18), 0.65 * holy); RmB.h = lerp(Rm.h, float3(0.92, 0.78, 0.42), 0.65 * holy);
                RmB.c = lerp(Rm.c, float3(1.0, 0.93, 0.72), 0.65 * holy);
                qd_band(bKind, RmB, c2, w2, bD, bA, bB0, bW, bPm, bSpin, bOn, bSlot, bSeed, max(MB.y, 0.5 * holy), px, sp1, Pt);

                // ------------------------------------------------------------------ rim (matter1's own border)
                float relS = frac((ang - fa) / (Q_TAU / 3.0) + 1.0);           // three styluses, 120 degrees each
                float pr = q_easeInOut(qm_win(uo, 0.02, 0.34));
                float rimOn = calm > 0.5 ? step(q_hash(floor(float2(ang * 8.0, 0.0))), qm_win(uo, 0.0, 0.3)) : step(relS, pr);
                // the close erodes the rim by noise; round 3: the erosion front follows a 2D noise of the floor (ragged,
                // burnt-away edges, never a radial cut that leaves square slabs) and the border sinks a little before it
                // goes (a pushed-out border stretched fire's tongues into needles: measured, removed)
                float eN = 0.55 * qn_fbm(float2(ang * 2.2, 0.37) + sh * 0.1) + 0.45 * qn_fbm(P * 0.9 + sh * 0.07);
                float eT = qm_win(tc, 0.2, 0.8) * 1.15 - eN;
                float ero = smoothstep(-0.15, 0.0, eT);
                [branch] if (d > -1.8 && d < 1.8)
                {
                    QmCtx cr = qm_ctx(P, float2(0.0, -1.0), tw, 0.5, energy, R, seed + 3.0, v1);
                    float dr = d + (1.0 - rimOn * step(0.5, realRim) * step(eT, 0.0)) * 50.0 - ero * 0.35;
                    qm_rim(m1, cr, dr, 1.0, Pt);
                }
                // fix round (catalogue review 4.2: "every Domain uses the same ellipse + rim + band template ... give the rim a
                // matter silhouette"): a silhouette of matter1 standing on its rim, family geometry painted with its ramp
                int rk = (int)(MB2.y + 0.5);
                float silK = realRim * q_easeOut(qm_win(uo, 0.22, 0.6)) * (1.0 - qm_win(tc, 0.05, 0.45)) * amt;
                [branch] if (rk > 0 && silK > 0.0 && d > -(MB2.z + 0.4) && d < 1.4)
                {
                    float Z = MB2.z;
                    float sR = (ang / Q_TAU + 0.5) * Pm;                       // along the rim (iso)
                    float yo = -d;                                             // outwards from the rim (iso)
                    float dS = 1e3, uS = 0.5, aS = 0.85, eS = 0.2, foam = 0.0;
                    [branch] if (rk == 1)
                    {   // water / gel: a train of BREAKING WAVES running round the rim, a steep curling front, a hollow under
                        // the lip, foam on the crest
                        float Lw = 1.9, x0 = sR - tw * 0.55;
                        float kw = floor(x0 / Lw), hk = q_hash1(kw * 3.7 + sh);
                        float x = (frac(x0 / Lw) - 0.5) * Lw;
                        float A = Z * (0.6 + 0.55 * hk) * (0.9 + 0.1 * sin(tw * 1.3 + hk * 6.0));
                        float xc = 0.14 * Lw;
                        float sx = x < xc ? 0.34 * Lw : 0.09 * Lw;
                        float yc = A * exp(-((x - xc) / sx) * ((x - xc) / sx));
                        float dW = max(yo - yc, -(yo + 0.3));
                        float dLip = length(float2(x - xc - 0.1 * Lw, yo - 0.74 * A)) - 0.2 * A;
                        float dHol = length(float2(x - xc - 0.06 * Lw, yo - 0.42 * A)) - 0.12 * A;
                        dS = max(min(dW, dLip), -dHol);
                        uS = 0.42 + 0.28 * saturate(yo / max(A, 0.1));
                        foam = (q_strokeA(yo - yc, 0.05) * step(-0.1, yo) + q_strokeA(dLip, 0.045)) * step(0.15, A);
                        qm_shadeMap(Pt, silK * 0.5 * qm_fill(dHol), Rm.s);
                    }
                    else [branch] if (rk == 2 || rk == 5)
                    {   // soul / mind: a CURTAIN of wisps rising from the rim (swaying, tapering, uneven); light: ragged SHAFTS
                        float Rx = R + 0.5, Ry = (R + 0.5) * asp;
                        float xr = saturate(abs(P.x) / Rx), yr = Ry * sqrt(1.0 - xr * xr);
                        float hF = -yr - P.y, hN = yr - P.y;
                        float h = hF > -0.2 ? hF : hN;
                        float wisp = rk == 2 ? 1.0 : 0.0;
                        float Lc = lerp(0.85, 0.62, wisp);
                        float xw = P.x + wisp * 0.2 * sin(h * 2.4 - tw * 1.6 + floor(P.x / Lc) * 1.7) * saturate(h / Z + 0.2);
                        float ci = floor(xw / Lc), hc = q_hash1(ci * 5.3 + sh), hc2 = q_hash1(ci * 2.9 + 4.1 + sh);
                        // shafts (light): uneven widths and places in their column, sparse, fading upwards (no picket fence)
                        float f = (frac(xw / Lc) - 0.5) * Lc - (1.0 - wisp) * (hc2 - 0.5) * 0.45 * Lc;
                        float Hw = Z * lerp(0.25 + 0.75 * hc2, 0.4 + 0.6 * hc, wisp) * (0.85 + 0.15 * sin(tw * 1.1 + hc * 6.0));
                        float rag = (1.0 - wisp) * 0.06 * (qn_fbm(float2(ci * 0.7, h * 1.6 - tw * 0.4)) - 0.5);
                        float wv = Lc * lerp(0.05 + 0.17 * hc2, 0.3, wisp) * (1.0 - lerp(0.35, 0.75, wisp) * saturate(h / Hw)) + rag;
                        dS = max(abs(f) - wv, max(-0.15 - h, -0.15));
                        float hk = step(lerp(0.5, 0.35, wisp), hc) * (1.0 - smoothstep(lerp(0.1, 0.45, wisp) * Hw, Hw, h)) * (1.0 - smoothstep(0.86, 1.0, xr));
                        dS = hk > 0.01 ? dS : 1e3;
                        aS = hk * lerp(0.45, 0.55, wisp); uS = lerp(0.55, 0.85, saturate(1.0 - h / Hw)); eS = lerp(0.45, 0.25, wisp);
                    }
                    else [branch] if (rk == 3)
                    {   // lightning: ARCS hopping along the rim, re-struck a few times a second (4 Hz under the flash limiter)
                        float hz = lerp(9.0, 3.0, saturate(_QB.z));
                        float ts = floor(tw * hz);
                        float La = 2.3, ka = floor(sR / La), ua = frac(sR / La);
                        float onA = step(0.5, q_hash1(ka * 1.9 + ts * 0.37 + sh));
                        float j0 = q_hash1(floor(ua * 7.0) + ka * 13.0 + ts * 3.1), j1 = q_hash1(floor(ua * 7.0) + 1.0 + ka * 13.0 + ts * 3.1);
                        float ya = Z * (0.35 + 0.5 * q_hash1(ka + ts)) * sin(Q_PI * ua) + 0.28 * Z * (lerp(j0, j1, frac(ua * 7.0)) - 0.5) * sin(Q_PI * ua);
                        dS = onA > 0.5 ? abs(yo - ya) - 0.04 * (0.6 + sin(Q_PI * ua)) : 1e3;
                        uS = 0.85; eS = 0.7 * (1.0 - 0.5 * saturate(_QB.z));
                    }
                    else
                    {   // wind: gust STREAMERS racing round the outside of the rim, tapered, two lanes
                        float best = 1e3;
                        [unroll] for (int l = 0; l < 2; l++)
                        {
                            float s2 = sR - tw * (2.4 + 0.8 * l);
                            float yl = (0.2 + 0.5 * l) * Z + 0.1 * sin(s2 * 0.8 + l * 2.0);
                            float Ls = 2.1, fs = frac(s2 / Ls + 0.5 * l), hs2 = q_hash1(floor(s2 / Ls + 0.5 * l) * 2.3 + l);
                            float ws = 0.055 * sin(Q_PI * saturate(fs / 0.7)) * step(fs, 0.7) * step(0.3, hs2);
                            best = min(best, abs(yo - yl) - ws + step(ws, 0.002) * 1e3);
                        }
                        dS = best; uS = 0.72; aS = 0.6; eS = 0.1;
                    }
                    float fS = qm_fill(dS) * silK;
                    qm_underStroke(Pt, dS, 0.04, 0.45 * silK * step(dS, 0.6) * (rk == 2 || rk == 5 ? 0.4 : 1.0), Rm.s);
                    qm_over(Pt, qd_col(Rm, uS), fS * aS);
                    qm_over(Pt, qd_col(Rm, 0.95), saturate(foam) * silK * 0.85);
                    qm_emit(Pt, qd_col(Rm, 0.85), fS * eS * (0.3 + MB.y));
                }
                // the close (round 3, slice review: "the close remnant reads as a dashed ellipse: break it into clots that
                // fall and fade"): the eroded rim sheds separate CLOTS of matter, each from its own place on the rim at its
                // own moment, which drop (gravity, screen-down), shrink and fade; uneven sizes and gaps, no ring left
                float ringK = step(0.001, tc) * (1.0 - step(0.98, tc)) * realRim * (1.0 - calm);
                [branch] if (ringK > 0.0 && d > -2.0 && d < 1.2)
                {
                    float Nc = max(floor(R * 4.2), 18.0);
                    float uc = (atan2(Pc.y - 0.6 * tc * tc, Pc.x) / Q_TAU + 0.5) * Nc;    // look a little above (clots fall)
                    float best = 1e3, kc = 0.0, lc = 0.0, hA = 0.0, rcl = 0.1;
                    [unroll] for (int s = -1; s <= 1; s++)
                    {   // the three nearest clots (geometry only): a falling clot may leave its own angular slot
                        float jc = floor(uc) + s;
                        jc -= Nc * floor(jc / Nc);
                        float hA0 = q_hash1(jc * 3.91 + sh), hB = q_hash1(jc * 1.37 + 4.2 + sh), hC = q_hash1(jc * 6.11 + 0.7);
                        float t0 = 0.22 + 0.5 * hA0;                             // when this clot breaks off
                        float l0 = saturate((tc - t0) / (0.25 + 0.2 * hC));     // its own life 0..1
                        float ac = ((jc + 0.5 + (hB - 0.5) * 0.5) / Nc - 0.5) * Q_TAU;
                        float2 Cc = qd_at((R + 0.5 - 0.9 * (hC - 0.3)) / R, ac, R, asp) + float2((hB - 0.5) * 0.9 * l0, (1.4 + 2.6 * hA0) * l0 * l0 + 0.15 * l0);
                        float r0 = (0.12 + 0.22 * hC * hC) * (1.0 - 0.7 * l0) * step(0.62, hB) * step(0.0, tc - t0);
                        float dd = length((P - Cc) * float2(1.0, 0.8)) - r0;
                        [flatten] if (dd < best) { best = dd; lc = l0; hA = hA0; rcl = r0; kc = 1.0 - smoothstep(0.6, 1.0, l0); }
                    }
                    float dcl = best + 0.04 * (qn_fbm(P * 3.0 + sh) - 0.5);
                    kc *= ringK * step(0.01, rcl);
                    qm_underStroke(Pt, dcl, 0.03, 0.5 * kc, Rm.s);
                    qm_over(Pt, qd_col(Rm, lerp(0.35, 0.6, hA) - 0.25 * lc), kc * qm_fill(dcl));
                    qm_emit(Pt, qd_col(Rm, 0.8), kc * (0.1 + 0.6 * MB.y) * (1.0 - lc) * qm_fill(dcl + rcl * 0.45));
                }
                // Enhanced beat: one torn ring of the matter crossing the realm
                float waveK = step(1.15, bstr) * beatOn * (1.0 - calm) * inside * (1.0 - smoothstep(0.85, 1.1, rB));
                [branch] if (waveK > 0.0)
                {
                    float rn = qn_fbm(float2(ang * R * 0.7, tb * 2.0) + sh);
                    float rd = (rho - rB) * kr + 0.12 * (rn - 0.5);
                    float th = lerp(0.3, 0.1, saturate(rB)) * (0.5 + rn);
                    float k = waveK * smoothstep(0.3, 0.5, rn);
                    qm_underStroke(Pt, rd, th, 0.5 * k, Rm.s);
                    qm_over(Pt, qd_col(Rm, lerp(0.38, 0.72, rn)), k * 0.85 * qm_stroke(rd, th));
                    qm_emit(Pt, qd_col(Rm, 0.82), k * (0.15 + 0.5 * MB.y) * qm_stroke(rd, th * 0.7));
                }

                // ------------------------------------------------------------------ bodies (ONE qm_body call per pixel)
                // (a) the manifestation rising at the nearest node (looked for below the pixel: columns stand upwards)
                float2 PH = QD_PRIMH[prim];
                float Hb = (0.9 + 1.6 * MB.w) * (1.0 + 0.6 * big) * PH.x;
                float2 Pd = P + float2(0.0, 0.5 * Hb);
                QdNode nc = qd_pick(prim, P, atan2(Pd.y / asp, Pd.x), R, asp, fa, tw, Hb);
                float2 dx = P - nc.st;
                float hk = q_hash1(nc.id * 3.3 + sh);
                float ph = frac(tw / (4.0 + 2.5 * hk) + hk);
                float life = lerp(0.5 + 0.5 * smoothstep(0.0, 0.2, ph) * (1.0 - smoothstep(0.72, 1.0, ph)), 0.8, calm);
                float rhoS = length(nc.st / float2(1.0, asp)) / R;
                float flare = beatOn * qm_bell(tb - rhoS * 0.5, 0.0, 0.7) * bstr;
                float lev = q_easeOut(qm_win(uo, 0.62 + 0.04 * nc.id, 0.9 + 0.04 * nc.id)) * (1.0 - q_easeInOut(qm_win(tc, 0.0, 0.5))) * (life + 0.6 * flare);
                float Hm = Hb * nc.sz * (0.35 + 0.65 * saturate(lev));
                float Wm = 0.44 * nc.sz * (1.0 + 0.3 * big) * PH.y;
                float dcol = q_sdSeg(dx, float2(0.0, 0.1), float2(0.0, -Hm)) - Wm * (1.0 - 0.5 * saturate(-dx.y / max(Hm, 0.1)));
                float nodeIn = step(-0.3, q_maskDist(q_maskCell(_QD.xy + float2(nc.st.x, nc.st.y / asp))));
                float dens = smoothstep(0.25, -0.25, dcol) * saturate(lev * 3.0) * lerp(quiet, 1.0, 0.5) * lerp(1.0, 0.6, QD_B) * nodeIn;
                float2 bp = dx + float2(0.0, Hm * 0.5); float bsc = max(Hm / 3.6, 0.25), bseed = 50.0 + nc.id * 7.0, bage = 0.5;
                // (b) Enhanced / stage 5: four pillars of matter on the rim at 45 degrees
                float upB = q_easeOut(qm_win(T, Topen - 0.4, Topen)) * (1.0 - q_easeInOut(qm_win(tc, 0.1, 0.6))) * big * step(0.5, qual);
                [branch] if (upB > 0.0)
                {
                    float2 Pp = P + float2(0.0, 1.6);
                    float kp = floor(qd_wrapA(atan2(Pp.y / asp, Pp.x) - fa - 0.785) / 1.5708 + 0.5);
                    float2 stp = qd_at((R + 0.5) / R, fa + 0.785 + kp * 1.5708, R, asp);
                    float2 dxp = P - stp;
                    float2 fcP = _QD.xy + float2(stp.x, stp.y / asp);
                    float Hp = min(3.2 * upB, max((fcP.y + 0.5) * asp - 0.35, 0.0));   // fix round: never taller than the map above it
                    float dp = q_sdSeg(dxp, float2(0.0, 0.1), float2(0.0, -Hp)) - 0.48 * (1.0 - 0.4 * saturate(-dxp.y / max(Hp, 0.1)));
                    float2 fc = _QD.xy + float2(stp.x, stp.y / asp);
                    float pOk = step(0.0, q_mapEdgeDist(q_screen(fc))) * step(-0.6, q_maskDist(q_maskCell(fc)));
                    float densP = smoothstep(0.25, -0.25, dp) * pOk;
                    [flatten] if (densP > dens) { dens = densP; bp = dxp + float2(0.0, Hp * 0.5); bsc = max(Hp / 4.0, 0.3); bseed = 90.0 + kp * 5.0; }
                    // the curtain: a sheet of matter1 standing on the rim (far rim: above the area; near rim: over it)
                    float Hc = upB * (1.2 + 1.0 * enh);
                    float Rx = R + 0.5, Ry = (R + 0.5) * asp;
                    float xr = saturate(abs(P.x) / Rx);
                    float yr = Ry * sqrt(1.0 - xr * xr);
                    float hF = -yr - P.y, hN = yr - P.y;
                    float far = step(-0.25, hF);
                    float hC = far > 0.5 ? hF : hN;
                    float2 bc = _QD.xy + float2(P.x, (far > 0.5 ? -yr : yr) / asp);   // the rim cell under the sheet
                    // fix round (director note "Enhanced curtain clipped by the map edge"): the far sheet is never taller than
                    // the map above its rim cell, so it ends in its own soft top instead of a hard cut at the screen edge
                    Hc = far > 0.5 ? min(Hc, max((bc.y + 0.5) * asp - 0.3, 0.0)) : Hc;
                    float ok = step(0.0, q_mapEdgeDist(q_screen(bc))) * step(-0.6, q_maskDist(q_maskCell(bc)));
                    ok *= step(0.08, Hc); Hc = max(Hc, 0.08);
                    float rip = 0.85 + 0.15 * sin(P.x * 1.7 + tw * 0.9);
                    float densC = smoothstep(-0.2, 0.05, hC) * (1.0 - smoothstep(0.55 * Hc * rip, Hc * rip, hC)) * ok * lerp(1.0, 0.5, 1.0 - far);
                    [flatten] if (densC > dens) { dens = densC; bp = float2(P.x, 0.5 * Hc - hC); bsc = max(Hc / 3.7, 0.3); bseed = 130.0; }
                }
                // (c) the struck creatures of the beat: a flare of matter rising from each (nearest of four)
                float bestH = 1e3, thH = -1.0; float2 hpos = 0.0;
                [unroll] for (int j = 0; j < 4; j++)
                {
                    float4 Hs = j == 0 ? _Hit0 : (j == 1 ? _Hit1 : (j == 2 ? _Hit2 : _Hit3));
                    float tj = T - Hs.z;
                    float2 hd2 = float2(c.x - Hs.x, (c.y - Hs.y) * asp);
                    float dist = length(float2(hd2.x, hd2.y > 0.0 ? hd2.y * 1.6 : hd2.y * 0.55));
                    [flatten] if (Hs.w > 0.5 && tj >= 0.0 && tj < 0.95 && dist < bestH) { bestH = dist; thH = tj; hpos = hd2; }
                }
                float hitK = thH >= 0.0 ? (1.0 - smoothstep(0.4, 0.95, thH)) : 0.0;
                float rH = 0.25 + 0.6 * q_easeOut(saturate(thH / 0.22));
                float densH = smoothstep(0.15, -0.15, bestH - rH) * hitK;
                [flatten] if (densH > dens) { dens = densH; bp = hpos + float2(0.0, 0.35); bsc = 0.45; bseed = 170.0; bage = saturate(thH / 0.95); }
                // (d) the three styluses inscribing the rim during the opening: a head of matter on the rim
                float kS = floor((ang - fa) / (Q_TAU / 3.0) + 3.0);
                float2 Hd = qd_at((R + 0.5) / R, fa + (kS - 3.0 + pr) * (Q_TAU / 3.0), R, asp);
                float densS = (1.0 - calm) * step(0.001, pr) * step(pr, 0.999) * smoothstep(0.1, -0.15, length((P - Hd) * float2(1.0, 0.75)) - 0.55);
                [flatten] if (densS > dens) { dens = densS; bp = P - Hd + float2(0.0, 0.2); bsc = 0.4; bseed = 210.0 + kS; }
                [branch] if (dens > 0.01)
                {
                    QmCtx cb = qm_ctx(bp, float2(0.0, -1.0), tw, bage, energy, bsc, seed + bseed, v1);
                    qm_body(m1, cb, dens, 1.0, Pt);
                }

                // ------------------------------------------------------------------ particles: the realm turns slowly
                float om = (frac(sh * 0.37) > 0.5 ? 1.0 : -1.0) * 0.12 * tw;
                float belt = exp(-pow((rho - 0.82) / 0.07, 2.0)) * (0.35 + 0.4 * big);   // an orbiting belt inside the band
                float region = floorK * (0.2 + 0.45 * chSoft + 0.6 * pulseF + belt) * qm_win(uo, 0.5, 0.9) + 0.5 * crest
                             + saturate(1.0 - bestH / 1.4) * hitK;
                QmCtx cp = qm_ctx(q_rot(P, om), float2(0.0, -1.0), tw, 0.5, energy, R * 0.8, seed + 7.0, v1);
                qm_particles(m1, cp, region, 1.0, Pt);
                qd_motes2(m2, c2, cp.p, tw, seed + 29.0, region * (0.5 + 0.5 * big), w2 > 0.0 ? max(w2, 0.6 * holy) : 0.0, Pt);

                float3 col = qm_resolve(base, Pt, amt, 0.55);
                return float4(col, src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
