// QEB Celestial Effects v0.5.3: a summon appears or vanishes, play name "_QebSpawn" (original work of this project).
// Contracts: SHADER_CONTRACT.md section 4 (row _QebSpawn: variant 0 appear 0.9 s, 1 vanish 0.7 s, _QG.x spawn kind,
// _QR = (SpM1, SpM2, SpMo, 0)) and ART_TECH_CONTRACT.md draft 4. Brief: ART_DIRECTION.md E9.
// Notes and evidence: docs/v053_elemental_animation/FAMILY_ULTIMATE.md (the ultimate family artist owns the summons).
//
// WHAT the summon is made of is the recipe's matter (_QR.x, its matter2 veins); HOW it arrives is the kind (_QG.x,
// table SP_KIND in QebSpawn.cginc): grown (sprout, tree, spire, spring, hoofprint), revealed by erosion from the
// floor up (shade, echo, orb, gate), condensed from above (stormcloud, shaft of light) or spread over the floor.
// APPEAR (variant 0), fractions of the 0.9 s (the director fades it out from 0.78: SpawnIn FadeOut 0.2 s, integration
// pass 2), close to E9:
//   0-0.28    a summoning circle of matter1 draws itself round the cell from the top (crackling matters: a ring of short
//             branching discharges); matter1's floor inks in inside it; matter1's particles converge on the cell
//   0.28-0.44 the world opens: a slit of dark (rift matters / kinds) or a pit in the floor, rimmed by matter1's hot stop
//   0.42-0.52 burst: matter1's own impact at the feet (its window at 0.46); descending energetic kinds (stormcloud) strike
//             a forked bolt from the cloud
//   0.44-0.70 the body: a grower grows (stalk first, leaves unfurling one by one, bud / canopy last); the others are
//             revealed by an eroding edge from the floor up; descending kinds condense out of a cloud that lowers
//   0.50-0.85 the circle breaks into matter1's own particles (leaves, sparks, grit...), never a breathing ellipse;
//   0.68-0.85 the body thins over the cell so that the summoned creature's own sprite takes over (contract 2.6)
// VANISH (variant 1; also the director's dispersal of passive summons), fractions of the 0.7 s:
//   0-0.15   shiver: the body jitters (map warp under it), its edge flickers
//   0.15-0.6 dissolution: an eroding edge eats the body from the top; growers wilt (they bend over and sink) and shed
//            bright falling leaves / pieces; remains fall (leaves, grit, drops) or rise (embers, motes) by matter; rift
//            kinds are drawn back into a closing slit; a stormcloud thins, its last discharges flicker out
//   0.6-0.7  residue: matter1's floor and a dark scar at the feet; 0.7-1 it fades
// Reduced motion: no shiver, no warp, the reveal is a cross-fade of the same shapes. Quality 0: no particles, no circle,
// no warp. Flash limit: the burst is matter1's impact under q_flash (in QebMatter). Pixels beyond the reach return the
// map untouched. The summon motif (class 7, 0-0.6) is the director's separate layer (_QebMotif).
Shader "Hidden/Qeb/_QebSpawn"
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
            #include "../ultimate/QebUltimateLib.cginc"
            #include "QebSpawn.cginc"
            sampler2D _QAtlas;   // reserved by the contract (section 3); not sampled

            float4 frag(v2f_img i) : SV_Target
            {
                float2 vuv = q_vuv(i.uv);
                float4 src = q_map(vuv);
                float amt = saturate(_Amt);
                float dE = q_mapEdgeDist(vuv);
                [branch] if (amt <= 0.0 || dE < -0.5) return src;

                float asp = q_cellAspect();
                float2 c = q_cell(vuv);
                float2 C = _QD.zw;
                [flatten] if (dot(abs(_QD), 1.0.xxxx) < 1e-3) C = floor(q_cell(_Focus.xy) + 0.5);
                int k = (int)clamp(floor(_QG.x + 0.5), 0.0, 17.0);
                float4 K = SP_KIND[k];
                float H = K.y, W = K.z;
                float descend = step(0.5, K.x) * step(K.x, 1.5);
                // feet a little below the cell's centre; up is negative y (iso)
                float2 P = ut_iso(c - C, asp) - float2(0.0, 0.22 * asp);
                float reach = max(H * (descend > 0.5 ? 2.0 : 1.0) + 0.9, W * 2.2 + 0.7) + 0.6;
                [branch] if (length(P + float2(0.0, H * 0.45)) > reach) return src;

                float u = saturate(_Prog);
                float va = step(0.5, Q_VARIANT);
                float calm = Q_CALM;
                int m1 = qm_matter1(), v1 = qm_variant1();
                float dark1 = ut_darkMatter(m1);
                float seed = frac(Q_SEED * 0.0137) * 61.0 + C.x * 0.37 + C.y * 0.71;
                float rift = saturate(step(0.5, K.w) * step(K.w, 1.5) + sp_riftMatter(m1)) * (1.0 - descend) * (1.0 - step(2.5, K.w));
                float grows = sp_grows(k);
                float falls = sp_falls(m1);
                float hiq = step(0.5, Q_QUALITY);
                float3 c1S = qm_color(m1, v1, 0.04), c1B = qm_color(m1, v1, 0.42), c1H = qm_color(m1, v1, 0.78), c1C = qm_color(m1, v1, 0.95);
                float4 sty = ut_style(m1);
                float crack = step(0.5, sty.w);                                    // crackling matters (lightning)
                float tick = floor(lerp(qm_stepTime(_T, 12.0), 0.0, calm) * 12.0 + 0.5);
                float t = q_time();
                float r = length(P * float2(1.0, 1.35));                            // floor distance (the floor is foreshortened)
                float Rr = W * 1.45 + 0.42;                                        // the summoning circle

                UtSlots sl = ut_slots0();
                QmPaint Pt = qm_zero();
                float3 base = src.rgb;
                float grow = 0.0, reveal = 0.0, sway = 0.0, edgeY = 0.0, edgeOn = 0.0, open = 0.0;
                float2 Bp = P;                                                      // where the body is drawn (shiver offset)
                float cloudGrow = 0.0, cloudDrop = 0.0;
                float ringK = 0.0, boltK = 0.0, yieldK = 0.0, diss = 0.0;

                [branch] if (va < 0.5)
                {
                    // ======================================================================== APPEAR
                    float g0 = saturate(u / 0.28);
                    // 1. the circle draws itself round from the top, then breaks into matter1's particles (0.5-0.66)
                    float ang = frac(atan2(P.x, -P.y * 1.35) / Q_TAU + 1.0);
                    float drawn = calm > 0.5 ? g0 : saturate((g0 * 1.15 - ang) * 9.0);
                    float breakUp = qm_win(u, 0.50, 0.66);
                    sl.rP = P; sl.rD = Rr - r; sl.rScale = Rr; sl.rW = drawn * (1.0 - breakUp) * hiq * (1.0 - crack);
                    ringK = drawn * (1.0 - breakUp) * crack;
                    // 2. matter1's floor inks in inside the circle, strongest at the feet
                    float inC = qm_soft(r - Rr * 0.95, 0.12);
                    sl.gP = P; sl.gScale = 1.4 + W; sl.gIn = inC * saturate(u / 0.4);
                    // the floor flares to matter1's primary rendition (weight 1) at the burst, otherwise the lighter secondary one
                    sl.gW = lerp(0.55 * (1.0 - 0.4 * qm_win(u, 0.6, 0.85)), 1.0, saturate(1.0 - abs(u - 0.47) / 0.07));
                    // 3. the world opens (0.28-0.44) and closes again behind the summon (0.5-0.72)
                    open = q_easeOut(qm_win(u, 0.28, 0.42)) * (1.0 - q_easeIn(qm_win(u, 0.50, 0.72)));
                    // 4. burst: matter1's own impact at the feet, its window at 0.46
                    sl.iP = P; sl.iScale = 0.8 + W * 0.9;
                    sl.iAge = ut_impAge(u, 0.30, 0.46, UT_IMPACT_AT[m1]);
                    sl.iW = step(0.30, u) * step(r, 1.6 + W * 2.0);
                    // fix round: the fields and barriers (anchor, flood, forcefield, stasis) show their own signature after the
                    // burst, so matter1's impact there is smaller and over by 0.62 (it was the same dial / splash / puffs
                    // for two kinds of one matter)
                    float sig = (k == 2 || k == 10 || k == 14 || k == 15) ? 1.0 : 0.0;
                    sl.iScale *= lerp(1.0, 0.55, sig);
                    sl.iW *= 1.0 - sig * step(0.62, u);
                    boltK = descend * step(0.05, sty.y) * qm_win(u, 0.40, 0.44) * (1.0 - qm_win(u, 0.50, 0.60));
                    // 5. the body
                    float b = qm_win(u, 0.44, 0.70);
                    grow = q_easeOut(b);
                    reveal = calm > 0.5 ? b : 1.0;
                    sway = 0.12 * sin(t * 1.7 + seed) * (1.0 - calm);
                    edgeY = lerp(0.35, -H * 1.25, q_easeOut(b));                     // erosion edge, rising from the floor
                    edgeOn = (1.0 - grows) * (1.0 - calm);
                    cloudGrow = q_easeOut(qm_win(u, 0.04, 0.44));
                    cloudDrop = 1.0 - q_easeOut(qm_win(u, 0.2, 0.6));
                    yieldK = qm_win(u, 0.68, 0.85);                                 // the summoned creature's sprite takes over
                    // 6. particles: converging on the cell while the circle draws, thrown up by the burst, then the
                    //    circle breaking into them
                    float conv = saturate(1.0 - u / 0.42);
                    float ringP = qm_win(u, 0.48, 0.56) * (1.0 - qm_win(u, 0.72, 0.9)) * qm_soft(abs(r - Rr * lerp(1.0, 1.25, breakUp)) - 0.22, 0.15);
                    sl.pP = P; sl.pScale = 0.8 + 0.3 * W;
                    sl.pDir = conv > 0.0 ? -normalize(P + float2(0.0, 1e-3)) : normalize(P * float2(1.0, 1.35) + float2(0.0, -0.6));
                    sl.pReg = hiq * (conv * qm_soft(r - Rr, 0.3) * (1.0 - qm_soft(r - 0.3, 0.2)) * 0.8
                                     + qm_win(u, 0.44, 0.5) * (1.0 - qm_win(u, 0.6, 0.85)) * qm_soft(length(P + float2(0.0, H * 0.4)) - H * 0.8, 0.4) * 0.7
                                     + ringP * 1.2);
                    // 7. alignment just outside the circle
                    sl.alP = P; sl.alD = Rr + 0.22 - r; sl.al = drawn * 0.8 * (1.0 - breakUp);
                }
                else
                {
                    // ======================================================================== VANISH (and dispersal)
                    float shiver = saturate(1.0 - u / 0.15) * (1.0 - calm);
                    diss = q_easeIn(qm_win(u, 0.12, 0.60));
                    float jit = (q_hash1(floor(t * 24.0) + seed) - 0.5) * 0.08 * shiver;
                    Bp = P - float2(jit, 0.0);
                    float wdir = q_hash1(seed) < 0.5 ? -1.0 : 1.0;
                    grow = 1.0 - 0.5 * diss * grows;                                 // growers sink as they wilt ...
                    sway = (0.12 * sin(t * 1.7 + seed) + 1.5 * q_easeOut(qm_win(u, 0.08, 0.55)) * grows * wdir) * (1.0 - calm);    // ... and bend over (catalogue: deeper)
                    reveal = calm > 0.5 ? 1.0 - qm_win(u, 0.1, 0.6) : 1.0;
                    edgeY = lerp(-H * 1.35 - W, 0.4, q_easeIn(qm_win(u, 0.30, 0.68)));   // erosion edge, descending from the top
                    edgeOn = (1.0 - calm);
                    open = rift * q_easeOut(qm_win(u, 0.1, 0.25)) * (1.0 - qm_win(u, 0.55, 0.7));
                    cloudGrow = 1.0 - q_easeIn(qm_win(u, 0.1, 0.65));
                    cloudDrop = 0.0;
                    // the circle's last trace breaks up (crackling matters: the last discharges flicker out)
                    float ang = frac(atan2(P.x, -P.y * 1.35) / Q_TAU + 1.0);
                    float Rn = Rr * 0.8;
                    sl.rP = P; sl.rD = Rn - r; sl.rScale = Rn;
                    sl.rW = 0.5 * hiq * saturate(1.0 - u / 0.3) * step(frac(ang * 5.0 + u * 2.0), 0.6) * (1.0 - crack);
                    ringK = crack * (1.0 - qm_win(u, 0.0, 0.55)) * step(0.45, q_hash1(tick * 0.77 + seed));
                    // residue at the feet (0.6-0.7 and fading)
                    sl.gP = P; sl.gScale = 1.4 + W;
                    sl.gIn = qm_soft(r - Rr * 0.7, 0.15) * (0.4 + 0.6 * diss);
                    sl.gW = 0.55 * (1.0 - qm_win(u, 0.7, 1.0));
                    qm_shadeMap(Pt, 0.30 * qm_win(u, 0.45, 0.65) * (1.0 - qm_win(u, 0.75, 1.0)) * qm_soft(r - W * 0.9, 0.2), c1S * 0.5);
                    // remains: fall or rise from the eroding edge
                    sl.pP = P; sl.pScale = 0.8 + 0.3 * W;
                    sl.pDir = lerp(float2(0.0, -1.0), float2(0.0, 1.0), falls);
                    float band = qm_soft(abs(P.y - edgeY) - 0.35, 0.3);
                    sl.pReg = hiq * qm_win(u, 0.1, 0.2) * saturate((0.85 - u) / 0.25) * (band + falls * 0.6 * step(edgeY, P.y) * step(P.y, 0.3))
                              * qm_soft(abs(P.x) - W * 1.6, 0.3) * 1.5;
                    // the shiver moves the map under the body (no warp in reduced motion / quality 0)
                    [branch] if (shiver * hiq * step(length(P + float2(0.0, H * 0.5)), H) > 0.001)
                        base = q_mapLod(vuv - qm_warpVuv(float2(jit * 0.6, 0.0))).rgb;
                }

                // ---- crackling matters: the summoning circle is a ring of short branching discharges (never a rope)
                [branch] if (ringK * step(abs(r - Rr), 0.6) > 0.002)
                {
                    float onA;
                    float dRing = ut_arcRing(P * float2(1.0, 1.35), Rr, 7.0, tick, seed, sty.x * 1.1, onA);
                    qm_shadeMap(Pt, 0.25 * ringK * qm_stroke(r - Rr, 0.04), c1S * 0.3);
                    ut_paintBolt(Pt, dRing, 0.014, onA * ringK, 0.35 * sty.y, dark1, c1S, c1B, c1H, c1C);
                }

                // ---- the opening: a slit of dark standing on the cell, or a pit in the floor, rimmed by matter1's hot stop
                [branch] if (open > 0.002)
                {
                    float slitH = H * (0.55 + 0.45 * open);
                    float dSlit = sp_leaf(P, float2(0.0, 0.15), float2(0.0, -1.0), slitH, W * 0.32 * open + 0.01);
                    float dPit = length(P * float2(1.0, 1.9)) - (W * 0.95 + 0.1) * open;
                    float dO = lerp(dPit, dSlit, rift);
                    float wob = 0.05 * (qn_fbm(P * 2.3 + seed + float2(0.0, t * 0.6)) - 0.5);
                    qm_shadeMap(Pt, 0.88 * open * qm_fill(dO + wob), c1S * 0.25);
                    float torn = smoothstep(0.42, 0.62, qn_fbm(float2(atan2(P.x, P.y) * 1.3, 0.0) + seed * 0.1 + float2(0.0, t * 0.2)));
                    qm_over(Pt, lerp(c1S, c1B, 0.6), (1.0 - dark1) * 0.6 * open * qm_stroke(dO + wob + 0.02, 0.04) * (0.4 + 0.6 * torn));
                    qm_emit(Pt, c1H, (1.0 - dark1) * 0.45 * open * qm_stroke(dO + wob, 0.022) * torn);
                    qm_over(Pt, c1B, dark1 * 0.6 * open * qm_stroke(dO + wob, 0.05));
                }

                // ---- descending kinds: a cloud condenses over the cell and lowers onto it (event material, E0)
                [branch] if (descend * cloudGrow > 0.002)
                {
                    float2 cR = float2(W * 2.4 + 0.3, W * 1.0 + 0.2);
                    float2 cC = float2(0.0, -H - 0.5 - 1.1 * cloudDrop);
                    float fl = (0.35 + 0.5 * step(0.5, frac(t * 3.1 + seed))) * (1.0 - 0.7 * dark1) * (1.0 - calm * 0.6);
                    [branch] if (K.w > 1.5)
                        ut_cloud(P - cC, cR, 9.0, cloudGrow, t, lerp(qm_stepTime(_T, 12.0), 0.0, calm), seed, v1, c1H, fl * cloudGrow, Pt);
                    else
                    {
                        // fix round: holy light needs no storm: a radiant APERTURE opens in the sky (a lit ring, a glowing
                        // disc and rays fanning out of it) and the shaft descends from it
                        float2 aq = (P - cC) / cR;
                        float ar = length(aq), ag = atan2(aq.y, aq.x);
                        float dAp = (ar - cloudGrow) * cR.y;
                        float rays = pow(abs(sin(ag * 6.0 + t * 0.4 * (1.0 - calm))), 6.0) * saturate(1.0 - (ar - cloudGrow) / 0.9) * step(cloudGrow * 0.7, ar);
                        qm_emit(Pt, c1H, (0.35 * qm_soft(dAp, 0.06) + 0.45 * rays) * cloudGrow);
                        qm_over(Pt, lerp(c1H, c1C, 0.5), 0.5 * qm_soft(dAp, 0.06) * cloudGrow);
                        qm_over(Pt, c1C, 0.9 * qm_stroke(dAp, 0.03) * cloudGrow);
                    }
                    edgeY = lerp(cC.y + 0.4, 0.35, saturate((u - lerp(0.44, 0.1, va)) / lerp(0.26, 0.5, va)));  // the curtain falls from the cloud
                    edgeOn = 1.0 - calm;
                    grow = 1.0;
                }

                // ---- descending energetic kinds: the burst is a forked strike from the cloud onto the feet
                [branch] if (boltK * step(abs(P.x), 1.6) > 0.002)
                {
                    float al;
                    float2 top = float2(0.25 * (q_hash1(seed) - 0.5), -H - 0.5);
                    float dB = ut_forked(P, top, lerp(top, float2(0.0, 0.05), qm_win(u, 0.40, 0.44)), seed + tick * 1.9, sty.x, al);
                    ut_paintBolt(Pt, dB, 0.04, boltK, sty.y, dark1, c1S, c1B, c1H, c1C);
                }
                // ---- growers shed bright falling leaves / pieces as they wilt (vanish)
                [branch] if (va * grows * diss * hiq * step(abs(P.x), W * 3.0 + 0.6) > 0.002)
                {
                    float dL = 1e3;
                    [unroll] for (int li = 0; li < 8; li++)
                    {
                        float h1 = q_hash1(li * 3.7 + seed), h2 = q_hash1(li * 5.3 + seed * 1.3);
                        float tl = saturate(diss * 1.7 + 0.15 - li * 0.09);
                        float2 st = float2((h1 - 0.5) * W * 1.8 + sway * H * (0.35 + 0.5 * h2) * (0.35 + 0.5 * h2), -H * grow * (0.35 + 0.5 * h2));
                        float2 lp = st + float2(0.35 * sin(tl * 5.0 + li) * (1.0 - calm), (H * (0.9 - 0.35 * h2) + 0.3) * tl * tl);
                        float ra = tl * 4.0 + li;
                        float2 ld = float2(cos(ra), sin(ra));
                        float dd = m1 == QM_NATURE ? sp_leaf(P, lp - ld * W * 0.36, ld, W * 0.72, W * 0.24)
                                                   : qm_sdRhombus(q_rot(P - lp, ra), float2(W * 0.24, W * 0.14));
                        dL = min(dL, lerp(1e3, dd, step(0.001, tl) * (1.0 - qm_win(tl, 0.8, 1.0))));
                    }
                    qm_shadeMap(Pt, 0.5 * qm_fill(dL - 0.03), c1S * 0.4);
                    // living matter dries as it goes: the falling leaves turn from the bright stop to a dry ochre
                    float3 leafC = lerp(c1H, c1B, 0.15 + 0.4 * diss);
                    leafC = lerp(leafC, float3(0.78, 0.62, 0.24), (m1 == QM_NATURE ? 0.65 : 0.0) * saturate(diss * 1.4));
                    qm_over(Pt, leafC, qm_fill(dL) * 0.95);
                    qm_emit(Pt, c1H, qm_fill(dL) * 0.3 * (1.0 - dark1));
                    qm_over(Pt, c1C, qm_stroke(dL + 0.02, 0.015) * 0.5);   // a lit edge on each piece
                }

                // ---- the body: the kind's silhouette in the recipe's matter
                float hTop;
                // catalogue round: a spread field (pool, ink, grudge, barrier) DRAINS to the feet as it goes instead of
                // being eaten from the top like a standing body
                float spread = step(2.5, K.x);
                float gShape = lerp(lerp(1.0, grow, grows), 1.0 - 0.85 * diss, spread * va);
                float burst = (k == 0 ? 1.0 : 0.0) * va;                            // fix round: the drone's knot bursts into mites
                gShape = lerp(gShape, 1.0 - 0.9 * diss, burst);
                float dB = sp_shape(k, Bp, H, W, gShape, sway, seed, hTop);
                float ero = qn_fbm(Bp * 1.6 + seed * 0.03) - 0.5;
                // erosion edge: appear keeps what is below edgeY (floor up), vanish keeps what is below it (top eaten);
                // descend kinds (rain / shaft) keep what is between the cloud and edgeY
                float keepUp = saturate((Bp.y - edgeY) / 0.10 + ero * 2.4);
                float keepDn = saturate((edgeY - Bp.y) / 0.10 + ero * 2.4);
                float keep = lerp(1.0, va > 0.5 ? keepUp : lerp(keepUp, keepDn, descend), edgeOn * (1.0 - spread * va) * (1.0 - burst));
                float present = va > 0.5 ? 1.0 : saturate((u - 0.42) * 20.0);
                float bd = qm_fill(dB) * keep * reveal * present;
                // a descending kind's curtain is streaks (rain, falling light), never a block: falling dashes per column,
                // the curtain's sides soft
                float colI = floor(Bp.x * 7.0);
                float hC = q_hash1(colI * 1.37 + seed);
                float fall = frac(Bp.y * 0.9 - t * (2.6 + 1.2 * hC) * (1.0 - calm) + hC * 7.0);
                float streak = step(0.35, hC) * qm_soft(abs(frac(Bp.x * 7.0) - 0.5) - 0.10, 0.06) * smoothstep(0.0, 0.08, fall) * (1.0 - smoothstep(0.30, 0.45, fall));
                bd *= lerp(1.0, streak * (1.0 - smoothstep(0.55, 1.0, abs(Bp.x) / (W * 1.2))), descend);
                // the summoned creature's own sprite takes over its cell at the end of the appear (contract 2.6)
                // (catalogue round: the body never fully covers the sprite's core while it stands on the cell: the
                //  creature reads through it, contract 2.6; standing kinds only)
                float core = qm_soft(length((P + float2(0.0, 0.38)) * float2(1.25, 0.85)) - 0.40, 0.2) * (1.0 - descend);
                bd *= 1.0 - max(0.7 * yieldK * qm_soft(length((P + float2(0.0, 0.35)) * float2(1.0, 0.8)) - 0.6, 0.3), (0.65 + 0.3 * yieldK) * core * (1.0 - va));
                // a lit edge on the eroding front (the summon burning into / out of being)
                float front = qm_soft(abs(Bp.y - edgeY + ero * 0.24) - 0.035, 0.04) * qm_fill(dB) * edgeOn * (1.0 - spread * va) * step(0.001, reveal) * present * lerp(1.0, streak, descend);
                [branch] if (bd + front > 0.002)
                {
                    float shadeSide = saturate(0.5 + 0.5 * Bp.x / max(W, 0.2));
                    qm_shadeMap(Pt, 0.35 * bd, c1S * 0.5);
                    sl.bP = Bp; sl.bDir = float2(0.0, -1.0); sl.bDens = bd; sl.bAge = va > 0.5 ? 0.45 + 0.45 * u : 0.35 + 0.2 * u;
                    sl.bScale = max(H, W * 2.0); sl.bW = (1.0 - descend * crack) * (k == 14 ? 0.3 : 1.0);   // the forcefield is a lattice, not puffs
                    // the vanishing body is solid and lit: it must read before it goes
                    float3 bodyC = lerp(lerp(c1B, c1S, 0.25 + 0.35 * shadeSide), lerp(c1B, c1H, 0.45 - 0.3 * shadeSide), va);
                    bodyC = lerp(bodyC, float3(0.62, 0.50, 0.22), va * grows * (m1 == QM_NATURE ? 0.55 : 0.0) * saturate(diss * 1.6));   // wilting: it dries
                    qm_over(Pt, bodyC, lerp(0.30, 0.85 - 0.4 * spread, va) * bd * (1.0 - dark1) * (1.0 - 0.5 * descend * crack));
                    float rimL = qm_stroke(dB + 0.03, 0.025) * step(Bp.x, 0.1 * W) * bd;
                    qm_over(Pt, c1H, rimL * lerp(0.75, 1.0, va) * (1.0 - dark1));
                    qm_emit(Pt, c1H, front * (1.0 - dark1) * 0.8 * amt);
                    qm_emit(Pt, c1H, va * bd * (1.0 - diss) * (1.0 - dark1) * 0.4 * (1.0 - shadeSide));   // the summon still lives as it goes
                    qm_over(Pt, c1B, front * dark1 * 0.7);
                }

                // ---- fix round (CATALOGUE_REVIEW 4.3): each kind's own signature, so no two kinds arrive alike
                float stand = va > 0.5 ? 1.0 - diss : present * reveal * saturate(grow * 1.5);   // how much of the summon stands
                float2 pf = P * float2(1.0, 1.7);                                   // the floor, foreshortened
                // haunt-anchor: a pulsing KNOT at the feet and rings of grudge running out over the floor from it
                [branch] if (k == 2 && stand > 0.002)
                {
                    float R = W * 1.9 * gShape, rings = 0.0;
                    [unroll] for (int ri = 0; ri < 3; ri++)
                    {
                        float ph = frac(t * 0.55 * (1.0 - calm) + ri / 3.0);
                        rings += qm_stroke(length(pf) - ph * R, 0.03) * (1.0 - ph) * hiq;
                    }
                    qm_over(Pt, c1H, 0.6 * rings * stand);
                    qm_emit(Pt, c1H, 0.25 * rings * stand * (1.0 - dark1));
                    float kn = length(pf) - 0.30 * (0.9 + 0.1 * sin(t * 5.0 * (1.0 - calm)));
                    qm_shadeMap(Pt, 0.75 * qm_fill(kn) * stand, c1S * 0.2);
                    qm_over(Pt, c1C, 0.9 * qm_stroke(kn, 0.03) * stand);
                }
                // floodwater: a foaming CREST at the travelling front and ripple bands behind it
                [branch] if (k == 10 && stand > 0.002)
                {
                    float2 wd = normalize(float2(frac(seed * 0.173) < 0.5 ? -1.0 : 1.0, 0.45));
                    float al = dot(pf, wd), pe = dot(pf, float2(-wd.y, wd.x));
                    float R = W * 2.0;
                    float xf = lerp(-R * 1.05, R * 1.05, saturate(gShape)) + 0.12 * sin(pe * 7.0 + sway * 11.0);
                    float inF = qm_soft(length(pf) - R, 0.05);
                    float crest = qm_stroke(al - xf + 0.05, 0.07) * inF;
                    float rip = step(al, xf) * inF * smoothstep(0.82, 0.97, 0.5 + 0.5 * sin((al - xf) * 14.0 + t * 7.0 * (1.0 - calm)));
                    qm_over(Pt, c1C, 0.85 * crest * stand);
                    qm_emit(Pt, c1H, 0.25 * crest * stand);
                    qm_over(Pt, c1H, 0.45 * rip * stand);
                }
                // forcefield: a HEX LATTICE dome (brighter at its rim), a lit rim, a shock ring as it forms; it shatters
                // cell by cell as it goes
                [branch] if (k == 14 && stand > 0.002)
                {
                    float Rd = H * 0.85 * gShape;
                    float2 pd = P - float2(0.0, 0.1);
                    float rr = length(pd);
                    float inD = qm_soft(rr - Rd, 0.04) * step(pd.y, 0.15);
                    float fres = smoothstep(0.3, 1.0, rr / max(Rd, 1e-3));
                    float2 hq = pd / 0.26, hs = float2(1.0, 1.7320508);
                    float2 ha = (frac(hq / hs) - 0.5) * hs, hb = (frac((hq - 0.5 * hs) / hs) - 0.5) * hs;
                    float2 gv = dot(ha, ha) < dot(hb, hb) ? ha : hb;
                    float2 ap = abs(gv);
                    float he = (0.5 - max(dot(ap, float2(0.5, 0.8660254)), ap.x)) * 0.26;
                    float alive = step(diss * 1.2, q_hash(floor((hq - gv) * 2.0 + 0.5) + seed));
                    qm_over(Pt, c1B, 0.18 * inD * fres * alive * stand);
                    qm_over(Pt, c1H, 0.9 * qm_stroke(he, 0.018) * inD * (0.35 + 0.65 * fres) * alive * stand);
                    qm_over(Pt, c1C, 0.9 * qm_stroke(rr - Rd, 0.025) * step(pd.y, 0.15) * stand);
                    float sr = qm_win(u, 0.42, 0.62) * (1.0 - va);
                    qm_emit(Pt, c1H, 0.6 * (1.0 - sr) * step(0.001, sr) * qm_stroke(length(P * float2(1.0, 2.4)) - H * 0.85 * (0.3 + 1.1 * sr), 0.04));
                }
                // stasisfield: inside the shell, motes drift... and STOP when time freezes, each in its own bubble; released
                // and jittering again as it goes
                [branch] if (k == 15 && stand > 0.002)
                {
                    float freeze = va > 0.5 ? 1.0 - qm_win(u, 0.15, 0.45) : qm_win(u, 0.46, 0.62);
                    float Rd = H * 0.85 * gShape;
                    float2 pd = P - float2(0.0, 0.1);
                    float inD = qm_soft(length(pd) - Rd * 0.92, 0.05) * step(pd.y, 0.1);
                    float2 g = pd * 3.2, gi = floor(g), gf = frac(g) - 0.5;
                    float h = q_hash1(dot(gi, float2(5.3, 19.1)) + seed);
                    float2 o = (float2(q_hash1(h * 3.7), q_hash1(h * 8.1)) - 0.5) * 0.45
                             + float2(sin(t * 2.3 + h * 20.0), cos(t * 1.9 + h * 13.0)) * 0.22 * (1.0 - freeze) * (1.0 - calm);
                    float2 mq = (gf - o) / 3.2;
                    float on = step(0.4, h) * inD * stand;
                    qm_over(Pt, c1B, 0.14 * inD * freeze * stand);                  // the frozen air, faintly tinted
                    qm_over(Pt, c1H, 0.95 * on * qm_fill(qm_sdRhombus(mq, float2(0.07, 0.11))));
                    qm_over(Pt, c1C, 0.8 * on * freeze * qm_stroke(length(mq) - 0.14, 0.012));
                    qm_over(Pt, c1C, 0.85 * qm_stroke(length(pd) - Rd, 0.022) * step(pd.y, 0.12) * stand);   // the shell's lit edge
                }
                // time-echo: the figure steps out of its own ECHOES (two offset afterimages converge into it; they drift
                // apart again as it goes)
                [branch] if (k == 3 && hiq * step(abs(P.x), W * 3.0 + 1.2) > 0.002)
                {
                    float es = q_hash1(seed + 1.3) < 0.5 ? -1.0 : 1.0;
                    float off = va > 0.5 ? 0.5 * diss : 0.55 * (1.0 - qm_win(u, 0.5, 0.82)) * step(0.44, u);
                    float ht;
                    float e1 = sp_shape(3, Bp - float2(es * off, 0.0), H, W, 1.0, sway, seed, ht);
                    float e2 = sp_shape(3, Bp - float2(es * off * 2.0, 0.0), H, W, 1.0, sway, seed, ht);
                    float eA = step(0.001, off) * saturate(off * 4.0) * (va > 0.5 ? 1.0 - qm_win(u, 0.5, 0.7) : 1.0);
                    qm_over(Pt, c1H, eA * (0.3 * qm_fill(e1) + 0.9 * qm_stroke(e1, 0.018)));
                    qm_over(Pt, c1B, eA * (0.15 * qm_fill(e2) + 0.6 * qm_stroke(e2, 0.016)));
                }
                // drone dispersal: the knot BURSTS into a swarm of mites that scatter outward and drop away
                [branch] if (burst * diss * hiq > 0.001)
                {
                    float2 oc = float2(0.0, -H * 0.62);
                    float dM = 1e3;
                    [unroll] for (int mi = 0; mi < 12; mi++)
                    {
                        float h1 = q_hash1(mi * 3.1 + seed), h2 = q_hash1(mi * 7.7 + seed * 1.3);
                        float a = (mi + h1 * 0.8) / 12.0 * Q_TAU;
                        float2 mp = oc + float2(cos(a), sin(a) * 0.7) * (W * 0.5 + (0.6 + 1.4 * h2) * diss * 1.6)
                                  + float2(sin(t * 17.0 + mi), cos(t * 13.0 + mi)) * 0.05 * (1.0 - calm) + float2(0.0, 0.35 * diss * diss);
                        dM = min(dM, length(P - mp) - 0.075 * (1.0 - 0.4 * diss));
                    }
                    float alive = 1.0 - qm_win(u, 0.55, 0.9);
                    qm_shadeMap(Pt, 0.6 * qm_fill(dM - 0.03) * alive, c1S * 0.3);
                    qm_over(Pt, c1B, 0.95 * qm_fill(dM) * alive);
                    qm_over(Pt, c1C, 0.8 * qm_stroke(dM + 0.015, 0.01) * alive);
                }

                // the forcefield's summoning circle and floor are its own lattice ring, not the force matter's puffs
                [flatten] if (k == 14) { sl.rW *= 0.3; sl.gW *= 0.35; }
                ut_paintMatter(sl, t, 0.8, seed, Pt);
                return float4(qm_resolve(base, Pt, amt, 0.45), src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
