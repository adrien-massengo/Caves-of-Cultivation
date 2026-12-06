// QEB Celestial Effects v0.5.3: the ultimate technique, play name "_QebUltimate" (original work of this project).
// Contracts: docs/post_v051_training_and_shader/SHADER_CONTRACT.md section 4 (row _QebUltimate: variant 0 wind-up,
// 1 front; _QG = (fronts, index, last, assisted); _Front stamp; mask a = front order) and
// docs/v053_elemental_animation/ART_TECH_CONTRACT.md (draft 4; rules 2.1-2.21, phase fractions 2.18, sections 7a-7d).
// Brief: ART_DIRECTION.md E6. Notes and evidence: docs/v053_elemental_animation/FAMILY_ULTIMATE.md.
//
// Language "Heavenly Beast Descent" (concept A, chosen by the slice review), round 2: the strongest event class.
//   WIND-UP (variant 0, sustained, anchored on the aimed cell _QD.zw): the heaven over the whole area darkens (a storm
//   dusk of the variant's E0 cloud palette, several cells round the area), a tribulation-cloud CEILING condenses over
//   every cell of the area (the area lifted into the sky) and round the aim, with internal flashes of matter1's colour;
//   matter1's heart knot churns in it, short strikes of matter1 crackle down onto the next front's cells, matter1 rises
//   from the true cells, the cells are inscribed with matter1's floor in front order, a ring of matter1 draws itself
//   round the aim. _Front marks the spent fronts (residue; the next front's cells pulse).
//   FRONT (variant 1, one-shot 1.0 s, last 1.5 s, anchored on the front's middle cell), rule 2.18 fractions:
//     charge 0-0.30         a knot of matter1 gathers in the ceiling over the front, particles converge, the front's
//                           cells and their surround darken
//     silence 0.30-0.35     shape time held (one beat), the knot contracts
//     manifestation 0.35-0.6 the BEAST, made of matter1: a body whose silhouette is broken by the matter's own texture
//                           (lightning: jagged and flickering on the 12 Hz clock, a jagged white-blue core line, crackling
//                           filaments leaving its edge; fire: licking; solids: plated, still), horns and eyes, pours out
//                           of the knot and dives, accelerating, onto the front; its silhouette is itself a broken
//                           discharge for crackling matters. LAST front of a sky motion: the beast pours out of the
//                           lineage apparition (director's motif layer, proposed window 0.06-0.42) straight above the front
//     impact 0.60-0.68      the GIANT STRIKE: a multi-branch strike of matter1 from the sky into the front's centre
//                           (wider on the last front) and matter1's own impact there; then every true cell of the front
//                           gets its own small strike from the sky and its own matter1 impact in ripple order, with arcs
//                           of matter1 running from cell to cell outwards (slice graft from concept B); E0 flood (2
//                           frames) over the area, then the dark beat (only the dark beat under the flash limiter); a
//                           pressure ring
//     aftermath 0.68-1      the beast dissolves tail-first into particles, the strikes leave an afterglow, residue erodes
// Motion (_QR.z) shapes the beast's path: from the sky (descend, rain, chain, pattern, default), rising from the ground
// and slamming back (eruption, nova, shockwave, disc, burst, blunt), coiling (vortex, orbit, implosion), sweeping in from
// the caster's side (front, slash, cone, beam, projectile, link, bite, claw). Concept B (blade rain) was rejected by the
// slice review; its source is kept outside the repository (<private build cache>).
// Truth: the struck cells are the mask's cells of this front (a = (front + order) / fronts). Reduced motion: no warp,
// no flood, no dive (the beast fades in along its path), no flicker, stepped seeds frozen. Flash limit: dark beat only.
// Quality 0: no particles, no rim, no warp, no cell arcs. Pixels beyond the reach return the map untouched.
Shader "Hidden/Qeb/_QebUltimate"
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
            #include "QebUltimateLib.cginc"

            sampler2D _QAtlas;   // reserved by the contract (section 3); not sampled

            float4 frag(v2f_img i) : SV_Target
            {
                float2 vuv = q_vuv(i.uv);
                float4 src = q_map(vuv);
                float amt = saturate(_Amt);
                float dE = q_mapEdgeDist(vuv);
                [branch] if (amt <= 0.0 || dE < -0.5) return src;

                float asp = q_cellAspect(), px = q_px();
                float2 c = q_cell(vuv);
                float4 mk = q_mask(vuv);
                float dA = min(q_maskDist(mk), dE);                                 // iso distance to the area (inside > 0)
                float S = clamp(Q_STAGE, 1.0, 5.0), s01 = saturate((S - 1.0) / 4.0);
                float N = max(_QG.x, 1.0);
                float wind = step(Q_VARIANT, 0.5);
                float calm = Q_CALM;
                float hiq = step(0.5, Q_QUALITY);
                int m1 = qm_matter1(), v1 = qm_variant1();
                float dark1 = ut_darkMatter(m1);
                float4 sty = ut_style(m1);                                          // jag, energy, flicker, crackle
                float solidS = ut_solidStyle(sty);                                  // strikes are falling masses (catalogue round)
                int skin = ut_skin(m1);                                             // fix round: the beast's shape language (constant in a variant)
                float2 aim = _QD.zw;
                float2 P = ut_iso(c - aim, asp);                                    // iso from the aimed cell (y down)
                float Hc = 3.0 + 0.32 * S;                                          // cloud height over the ground (iso)
                float2 cloudR = float2(2.3 + 0.56 * S, 1.0 + 0.16 * S);
                float2 Cc = float2(0.0, -Hc);
                float seed = frac(Q_SEED * 0.0137) * 61.0;
                float side = q_hash1(seed + 3.7) < 0.5 ? -1.0 : 1.0;
                float3 c1S = qm_color(m1, v1, 0.04), c1B = qm_color(m1, v1, 0.42), c1H = qm_color(m1, v1, 0.75);
                float3 c1C = qm_color(m1, v1, 0.95);
                float3 dusk = lerp(ut_cloudCol(v1, 0.0), ut_cloudCol(v1, 0.62), 0.6);   // the storm light of the variant

                UtSlots sl = ut_slots0();
                QmPaint Pt = qm_zero();
                float energy = saturate(0.7 + 0.06 * S);
                float tPaint = _T;
                float3 base = src.rgb;
                float floodK = 0.0, darkK = 0.0;
                float3 fDk, fHu; ut_floodCols(v1, c1S, c1B, c1H, fDk, fHu);
                float ts = lerp(qm_stepTime(_T, 12.0), 0.0, calm);
                float tick = floor(ts * 12.0 + 0.5);                                // the 12 Hz clock (re-strikes, flicker)

                [branch] if (wind > 0.5)
                {
                    // ======================================================================== WIND-UP (sustained)
                    float T = _T;
                    float g = q_easeOut(T / 1.4);                                   // gathering
                    float breathe = 0.5 + 0.5 * sin(T * 2.3) * (1.0 - calm);
                    float reachV = min(4.5 + 0.6 * S, 7.5);                         // the darkened heaven round the area (mask range 8)
                    // the ceiling: the area itself lifted Hc into the sky (one bilinear read of the mask)
                    float dUp = q_maskDist(ut_tap(c + float2(0.0, Hc / asp)));
                    float rArea = 0.66 - 0.24 * dUp;
                    float rRing = 1.2 + 0.28 * S;
                    float rad = length(P);
                    float dCloud = min(length((P - Cc) / (cloudR * 1.5)), rArea / 1.5);
                    [branch] if (dA < -reachV && dCloud > 1.0 && rad > rRing + 1.2) return src;

                    // _Front (x, y, moment, index): set once a front has struck (all zeros = none yet; never cell 0,0)
                    float frontSet = step(0.5, abs(_Front.x) + abs(_Front.y)) * step(_Front.z, T);
                    float since = T - _Front.z;
                    float2 cc = floor(c + 0.5);
                    float4 own = ut_tap(cc);
                    float inOwn = step(0.5, own.r) * ut_onMap(cc);
                    float fr = ut_front(own, N), ord = ut_order(own, N);
                    float spent = frontSet * step(fr, _Front.w + 0.5) * step(0.0, fr);
                    float nextF = frontSet > 0.5 ? _Front.w + 1.0 : 0.0;
                    float isNext = step(abs(fr - nextF), 0.5) * inOwn;
                    float inA = qm_fill(-dA);

                    // 1. the heaven darkens round the whole area: a storm dusk of the variant (the map's hue gives way)
                    float vig = (1.0 - pow(saturate((max(-dA, 0.0) - 0.6) / (reachV - 0.6)), 1.8)) * g;
                    qm_shadeMap(Pt, (0.36 + 0.08 * s01) * vig * (1.0 - 0.3 * inA), dusk * 0.8);
                    qm_over(Pt, dusk, (0.36 + 0.10 * s01) * vig * (1.0 - 0.4 * inA));
                    // 2. the true cells inscribed with matter1's floor, in front order; spent fronts keep residue
                    float appear = saturate((g * (N + 0.6) - max(fr, 0.0) - ord * 0.6) * 3.0) * inOwn;
                    float resid = spent * saturate(1.0 - max(since - 1.0, 0.0) / 6.0);
                    float pulse = (0.5 + 0.5 * sin(Q_TAU * (ord * 0.8 - T * 0.9))) * (1.0 - calm);
                    sl.gP = P; sl.gScale = 2.0 + 0.5 * S;
                    sl.gIn = saturate(inA + 0.15 * (1.0 - smoothstep(0.0, 0.6, -dA))) * max(appear, resid);
                    sl.gW = lerp(0.42 + 0.22 * isNext * pulse, 0.9, resid) * (spent > 0.5 && since < 1.0 ? 0.3 : 1.0);
                    qm_shadeMap(Pt, 0.18 * isNext * pulse * inA, c1S);
                    //    assisted (_QG.w): the caster's own Domain is CONSUMED: its floor of matter1 lies round the area to the
                    //    reach at first and is dragged inward onto the struck cells, a lit boundary contracting with it
                    float asst = step(0.5, _QG.w);
                    float rDom = lerp(reachV, 0.0, q_easeInOut((T - 0.15) / 1.5));
                    float outA = max(-dA, 0.0);
                    sl.gIn = max(sl.gIn, asst * (1.0 - inA) * qm_soft(outA - rDom, 0.5) * 0.85);
                    qm_over(Pt, lerp(c1H, c1S, dark1), asst * step(0.05, rDom) * 0.8 * q_strokeA(outA - rDom, max(0.05, 0.6 * px)));
                    // 3. a ring of matter1 round the aim, drawn round from the top (formation ring)
                    float ang = frac(atan2(P.x, -P.y) / Q_TAU + 1.0);
                    float drawn = saturate((g * 1.25 - ang) * 8.0);
                    sl.rP = P; sl.rD = rRing - rad; sl.rScale = rRing; sl.rW = drawn * (0.75 + 0.25 * breathe) * hiq * (1.0 - step(0.5, sty.w));
                    //    crackling matters (lightning): the ring is short branching discharges crawling round, never a rope
                    [branch] if (step(0.5, sty.w) * drawn * step(abs(rad - rRing), 0.6) > 0.001)
                    {
                        float onA;
                        float dRing = ut_arcRing(P, rRing, 9.0, tick, seed, sty.x * 0.8, onA);
                        qm_shadeMap(Pt, 0.35 * drawn * qm_stroke(rad - rRing, 0.05), c1S * 0.3);
                        ut_paintBolt(Pt, dRing, 0.022, onA * drawn * (0.6 + 0.4 * breathe), sty.y, dark1, c1S, c1B, c1H, c1C);
                    }
                    // 4. the tribulation ceiling (event material, E0) with matter1's flashes; they dim for a moment after
                    //    each front (the charge was spent)
                    float flash = g * (0.25 + 0.6 * breathe) * (1.0 - 0.7 * dark1) * (1.0 - 0.6 * saturate(1.0 - since / 0.4) * frontSet);
                    float cd = ut_cloud(P - Cc, cloudR, rArea, 0.25 + 0.75 * g, q_time(), ts, seed, v1, c1H, flash, Pt);
                    // 5. matter1's heart knot inside the cloud (the charge of the whole ultimate)
                    float2 kq = P - Cc;
                    float kr = (0.45 + 0.09 * S) * g * (0.9 + 0.12 * breathe) * (1.0 - 0.35 * saturate(1.0 - since / 0.5) * frontSet);
                    float kn = qn_fbm(kq * 0.9 + float2(0.0, -q_time() * 0.2) + seed);
                    float knot = saturate(0.5 - (length(kq * float2(0.8, 1.15)) - kr * (0.8 + 0.45 * kn)) / 0.24);
                    sl.bP = kq; sl.bDir = float2(0.0, -1.0); sl.bDens = knot; sl.bAge = 0.4; sl.bScale = max(kr, 0.3) * 2.0; sl.bW = 1.0;
                    qm_emit(Pt, c1H, (1.0 - dark1) * 0.30 * g * exp(-length(kq) / max(kr * 1.6, 0.2)));
                    // 6. sky crackle: short strikes of matter1 drop onto the next front's cells, a few cells at a time on
                    //    the 12 Hz clock (energetic matters only)
                    [branch] if (isNext * g * step(0.05, sty.y) * (1.0 - calm) > 0.5)
                    {
                        float pick = step(0.84, q_hash(cc + tick * 0.73 + seed));
                        float al;
                        float2 lq = ut_iso(c - cc, asp);
                        float db = ut_bolt(lq, float2((q_hash(cc + tick) - 0.5) * 0.5, -1.4), float2(0.0, 0.2), tick * 1.3 + q_hash(cc) * 17.0, sty.x, al);
                        ut_paintBolt(Pt, db, 0.035, pick * 0.8 * sty.y, sty.y, dark1, c1S, c1B, c1H, c1C);
                    }
                    // 7. matter1 rising from the true cells into the cloud
                    float column = saturate(1.0 - abs(P.x) / (cloudR.x * 0.75)) * step(-Hc, P.y) * step(P.y, 0.4) * 0.6;
                    sl.pP = P; sl.pDir = float2(0.0, -1.0); sl.pScale = 1.0;
                    sl.pReg = g * saturate(max(inA * isNext * 0.25, column * 0.6 * (1.0 - cd)));
                    // 8. the alignment ornament round the ring (holy / demonic only)
                    sl.alP = P; sl.alD = rRing + 0.4 - rad; sl.al = g * 0.8;
                }
                else
                {
                    // ======================================================================== ONE FRONT (one-shot)
                    float last = step(0.5, _QG.z), idx = _QG.y;
                    float D = lerp(1.0, 1.5, last);
                    float s = _T;
                    [branch] if (s > D + 0.05) return src;
                    float u = saturate(s / D);
                    float sh0 = 0.30 * D, sh1 = 0.35 * D;
                    tPaint = s < sh0 ? s : (s < sh1 ? sh0 : s - (sh1 - sh0));      // one held beat in the silence
                    float2 Ec = floor(q_cell(_Focus.xy) + 0.5);                     // the front's middle cell (director anchor)
                    float2 Q = ut_iso(c - Ec, asp);
                    float2 Fi = ut_iso(Ec - aim, asp);
                    float big = 1.0 + 0.6 * last;
                    float R0 = (0.28 + 0.06 * S) * (1.0 + 0.3 * last);                // the beast's girth (iso)
                    float2 Sk = float2(-Fi.x * 0.55 + side * 0.5, -Hc - Fi.y + 0.25);   // in the wind-up's ceiling
                    int mo = (int)floor(_QR.z + 0.5);
                    float2 K = float2(Sk.x + side * (2.6 + 0.35 * S), Sk.y * 0.30);
                    float amp = 0.42 * big;
                    float skyM = 1.0, coil = 0.0;                                   // the beast comes from the sky
                    [flatten] if (mo == QMO_ERUPTION || mo == QMO_NOVA || mo == QMO_SHOCKWAVE || mo == QMO_DISC || mo == QMO_BURST || mo == QMO_BLUNT)
                    { Sk = float2(side * 0.7, 0.2); K = float2(side * 2.2, -Hc * 1.7); amp = 0.25 * big; skyM = 0.0; }
                    else if (mo == QMO_VORTEX || mo == QMO_ORBIT || mo == QMO_IMPLOSION)
                    { Sk = float2(-side * 2.6, -0.6); K = float2(side * 3.4, -2.8); amp = 0.45 * big; skyM = 0.0; coil = 1.0; }
                    else if (mo == QMO_FRONT || mo == QMO_SLASH || mo == QMO_CONE || mo == QMO_BEAM || mo == QMO_PROJECTILE || mo == QMO_LINK || mo == QMO_BITE || mo == QMO_CLAW)
                    {
                        float2 Oi = ut_iso(_QD.xy - Ec, asp);
                        Oi = Oi / max(length(Oi), 1e-3) * max(length(Oi), 3.0 + 2.5 * last);   // fix round: never a stub on the last front
                        Sk = Oi + float2(0.0, -1.6); K = Oi * 0.45 + float2(0.0, -2.6 - 0.2 * S); amp = 0.35 * big; skyM = 0.0;
                    }
                    // the LAST front of a sky motion: the beast pours out of the lineage apparition (the director's motif
                    // layer, class 3, centred 4.5 iso cells straight above the front) and dives in one S-curve onto it
                    // fix round: the last beast is a colossus (CATALOGUE_REVIEW 4.3: 4-6 cells of body during the dive): from the
                    // apparition it swings far out and high, then dives (a long crescent, not a curl); the rising and coiling
                    // paths are stretched round the front
                    [flatten] if (last * skyM > 0.5) { Sk = float2(side * 0.5, -4.5); K = float2(side * (5.5 + 0.4 * S), -7.6); amp = 0.3 * big; }   // a clean crescent, less coil
                    else if (last > 0.5) { K *= lerp(1.6, 1.3, coil); Sk *= lerp(1.0, 1.3, coil); }
                    // the giant strike always comes from the sky over the front
                    float2 Gs = float2(0.35 * side, -Hc - 0.4);

                    float hull = min(min(q_sdSeg(Q, Sk, K), q_sdSeg(Q, K, 0.0)), q_sdSeg(Q, Sk, 0.0));
                    float reachF = 2.2 + 0.3 * S + 1.6 * last;
                    float dGs = q_sdSeg(Q, Gs, 0.0);
                    float reachL = max(reachF, min(4.5 + 0.6 * S, 7.5) * last);
                    float ceilL = last * step(-1.8, q_maskDist(ut_tap(c + float2(0.0, Hc / asp))));
                    [branch] if (dA < -reachL && ceilL < 0.5 && hull > R0 * 2.6 + 1.6 && length(Q - Sk) > 2.8 && dGs > 1.6) return src;

                    float flick = lerp(1.0, 0.45 + 0.55 * q_hash1(tick * 1.37 + seed), sty.z * (1.0 - calm));
                    // ---- timeline
                    float chg = qm_win(u, 0.0, 0.30);
                    float sil = qm_win(u, 0.30, 0.35);
                    float man = qm_win(u, 0.35, 0.60);
                    float aft = qm_win(u, 0.68, 1.0);
                    float preHit = 1.0 - step(0.60, u);

                    // ---- this front's true cells round the pixel (3 x 3): the nearest one, its hit time, and the arc
                    //      that carries the strike into each of them from the neighbour one step nearer the centre
                    float2 cc = floor(c + 0.5);
                    float dS = 1e3, dR = 1e3; float2 nC = cc;
                    float dArc = 1e3, arcAge = 0.0;
                    [unroll] for (int j = -1; j <= 1; j++)
                    [unroll] for (int k = -1; k <= 1; k++)
                    {
                        float2 cn = cc + float2(k, j);
                        float4 mn = ut_tap(cn);
                        float on = step(0.5, mn.r) * ut_onMap(cn) * step(abs(ut_front(mn, N) - idx), 0.5);
                        float2 lq = ut_iso(c - cn, asp);
                        float b = lerp(1e3, length(lq * float2(1.0, 0.8)) - 0.62, on);
                        [flatten] if (b < dS) { dS = b; nC = cn; }
                        dR = qm_smin(dR, b, 0.35);
                        float2 dv = cn - Ec;
                        float hu = 0.60 + min(0.05 * length(ut_iso(dv, asp)), 0.16);
                        float2 stp = abs(dv.x) >= abs(dv.y) ? float2(sign(dv.x), 0.0) : float2(0.0, sign(dv.y));
                        float act = on * step(0.5, dot(abs(dv), 1.0.xx)) * step(hu - 0.035, u) * step(u, hu + 0.07) * hiq;
                        float da = ut_bolt3(Q, ut_iso(dv - stp, asp) + float2(0.0, 0.1), ut_iso(dv, asp) + float2(0.0, 0.1), q_hash(cn) * 31.0 + tick * 1.7, sty.x);
                        da = lerp(1e3, da, act);
                        [flatten] if (da < dArc) { dArc = da; arcAge = saturate((u - hu + 0.035) / 0.105); }
                    }
                    float rough = 0.22 * (qn_fbm(ut_iso(c, asp) * 0.7 + seed) - 0.5);
                    dR += rough;
                    float struck = qm_soft(dR, 0.18);
                    float near = 1.0 - smoothstep(-0.2, 1.3, dR);
                    float hitU = 0.60 + min(0.05 * length(ut_iso(nC - Ec, asp)), 0.16);
                    float cellHit = step(hitU, u);
                    float cellAge = saturate((u - hitU) / max(1.0 - hitU, 0.05));

                    // 0. the last front carries the ceiling and the dusk itself: the director ends the wind-up layer while
                    //    it plays; after the giant strike the ceiling breaks up and the sky clears (aftermath)
                    [branch] if (last > 0.5)
                    {
                        float2 Pa = ut_iso(c - aim, asp);
                        float dUp = q_maskDist(ut_tap(c + float2(0.0, Hc / asp)));
                        float clear = qm_win(u, 0.66, 0.95);
                        float vigL = (1.0 - pow(saturate((max(-dA, 0.0) - 0.6) / (min(4.5 + 0.6 * S, 7.5) - 0.6)), 1.8)) * (1.0 - clear) * (1.0 - 0.6 * calm);
                        qm_shadeMap(Pt, (0.40 + 0.08 * s01) * vigL, dusk * 0.8);
                        qm_over(Pt, dusk, (0.38 + 0.10 * s01) * vigL * (1.0 - 0.4 * qm_fill(-dA)));
                        ut_cloud(Pa - Cc, cloudR, 0.66 - 0.24 * dUp, 1.0 - clear, q_time(), ts, seed, v1, c1H, 0.3 * flick * (1.0 - qm_win(u, 0.45, 0.6)) * (1.0 - 0.7 * dark1), Pt);
                    }
                    // 1. charge: the front's cells and their surround darken (storm dusk); the silence darker still
                    float anti = qm_gather(chg) * preHit;
                    float around = 1.0 - smoothstep(0.0, reachF, max(-dA, 0.0));
                    qm_shadeMap(Pt, (0.22 + 0.18 * sil) * anti * saturate(near + 0.6 * around), dusk * 0.7);
                    // 2. the sky knot of matter1 over the front (gathers, holds, is drawn out by the beast)
                    float2 kq = Q - Sk;
                    float kr = R0 * (0.5 + 1.0 * qm_gather(chg)) * (1.0 - 0.25 * sil) * (1.0 - 0.85 * man) * preHit;
                    float kn = qn_fbm(kq * 0.9 + float2(0.0, -tPaint * 0.3) + seed);
                    float knot = saturate(0.5 - (length(kq) - kr * (0.75 + 0.5 * kn)) / 0.2) * step(0.001, kr);
                    float conv = qm_win(u, 0.04, 0.30) * (1.0 - sil) * saturate(1.0 - abs(length(kq) - kr - 0.9 * (1.0 - chg) - 0.3) / 0.9);

                    float bodyD = 0.0; float2 bodyP = kq; float2 bodyDir = float2(0.0, -1.0); float bodyAge = 0.3; float bodyScale = max(kr * 2.0, 0.4);
                    float partBody = 0.0;
                    // ---- the beast, made of matter1, swoops out of the knot and dives onto the front
                    {
                        // fix round: the last beast leaves the apparition fast (head speed man^0.75), so 4-6 cells of its
                        // body stand in the sky through the dive
                        float hp = calm > 0.5 ? 1.0 : lerp(pow(man, 1.6), lerp(0.12, 1.0, pow(man, 0.65)), last);
                        hp = max(hp, step(0.6, u));
                        float L = 0.78;
                        float uT = max(hp - L * (1.0 - qm_win(u, 0.62, 0.86)), 0.0);
                        float wph = tPaint * 7.0 * (1.0 - calm);
                        float vis = calm > 0.5 ? man * (1.0 - aft) : step(0.35, u) * (1.0 - qm_win(u, 0.70, 0.90));
                        float tB = tPaint * (1.0 - calm);
                        float Lb = max(max(hp, uT + 0.02) - uT, 0.05) * (length(K - Sk) + length(K));   // the body's length (iso)
                        [branch] if (vis * step(hull, R0 * 3.0 + 1.4) > 0.001)
                        {
                            UtTube tb = ut_tube(Q, Sk, K, uT, max(hp, uT + 0.02), amp, wph, R0);
                            float2 head = ut_path(Sk, K, hp, amp, wph);
                            float2 hd = normalize(ut_path(Sk, K, min(hp + 0.02, 1.0), amp, wph) - ut_path(Sk, K, max(hp - 0.02, 0.0), amp, wph) + 1e-5);
                            float2 hq = Q - head;
                            float2 hl = float2(dot(hq, hd), dot(hq, float2(-hd.y, hd.x)));
                            float hr = R0 * 1.15;
                            float dh = qm_sdVesica(hl - float2(hr * 0.25, 0.0), hr * 1.25, hr * 0.62);
                            float hornA = q_sdSeg(hl, float2(-hr * 0.2, hr * 0.45), float2(-hr * 1.7, hr * 1.3)) - hr * 0.09;
                            float hornB = q_sdSeg(hl, float2(-hr * 0.2, -hr * 0.45), float2(-hr * 1.6, -hr * 1.25)) - hr * 0.09;
                            float dAll = qm_smin(tb.d, dh, 0.12 * hr);
                            dAll = min(dAll, min(hornA, hornB));
                            // the silhouette is broken by the matter's own texture, redrawn on the 12 Hz clock
                            float jn = qn_ridge(Q * 2.4 + float2(tick * 0.37, -tick * 0.11) * step(0.01, sty.z) + seed);
                            float jh = qn_ridge(Q * 6.5 + float2(tick * 0.61, tick * 0.23) + seed * 0.7);
                            dAll += (jn - 0.5) * (0.12 + 0.5 * sty.x) * R0 + (jh - 0.5) * 0.7 * R0 * sty.z * (1.0 - calm);
                            // fix round, skins (geometry): soul and shadow stream back into TAILS (noise stretched along the
                            // body, longer towards the tail); mind's silhouette WARPS in slow waves
                            [branch] if (skin == 6 || skin == 9)
                            {
                                float wn = qn_fbm(float2(tb.across * 2.4 + seed, tb.along * 2.2 - tB * 1.4));
                                dAll -= R0 * (0.3 + 1.6 * tb.along) * smoothstep(0.38, 0.75, wn) * step(tb.d, R0 * 2.0);
                            }
                            [flatten] if (skin == 4) dAll += 0.16 * R0 * sin(tb.along * 12.0 - tB * 4.0 + tb.across * 1.5);
                            float bd = saturate(0.5 - dAll / 0.10) * vis;
                            // space: the body is a column of PANES that slide across it (their own outline, not the tube's)
                            float paneE = 1e3, pi = 0.0;
                            [branch] if (skin == 5)
                            {
                                float pa = tb.along * 6.0, pf = frac(pa);
                                pi = floor(pa);
                                float po = 0.6 * sin(tB * 1.3 + pi * 2.1 + seed) * (q_hash1(pi + seed) - 0.25);
                                paneE = max((abs(tb.across - po) - 1.0) * tb.r, (abs(pf - 0.5) - 0.43) * Lb / 6.0);
                                paneE = min(paneE, dh);                                     // the head pane
                                bd = saturate(0.5 - paneE / 0.06) * vis * step(tb.d, R0 * 1.2);
                            }
                            // wind: the body is four streamline RIBBONS across it, dashed by gusts running along
                            float ribD = 1e3;
                            [branch] if (skin == 3)
                            {
                                float rib = tb.across * 2.0 + 0.4 * sin(tb.along * 9.0 - tB * 6.0) + 2.0;
                                float fr = abs(frac(rib) - 0.5);
                                float gust = smoothstep(0.05, 0.3, frac(tb.along * 4.0 + q_hash1(floor(rib) + seed) - tB * 2.2));
                                ribD = (fr - 0.21) * tb.r * 0.5;
                                bd *= (1.0 - smoothstep(0.15, 0.27, fr)) * lerp(0.3, 1.0, gust);
                                // the streamlines run on past the body (the gust's wake), thinning out
                                float wake = qm_stroke(fr * tb.r * 0.5, 0.012) * saturate(1.0 - max(dAll, 0.0) / (0.9 * R0)) * step(0.0, dAll) * gust;
                                qm_over(Pt, lerp(c1H, c1C, 0.5), 0.65 * wake * vis);
                            }
                            float vf = vis * flick;
                            float hollow = skin == 3 ? 0.25 : 1.0;                        // wind is mostly air
                            float deep = (skin >= 7) ? 1.0 : 0.0;                         // void, gravity, shadow: filled with matter
                            qm_underStroke(Pt, dAll + 0.03, 0.05, 0.6 * vis * step(dAll, 0.3) * hollow, c1S * 0.3);
                            // a dark interior: the matter fills it (body slot), so the beast reads on any ground
                            qm_shadeMap(Pt, (0.5 + 0.3 * dark1 + 0.2 * sty.z + 0.15 * deep) * bd * hollow, c1S * 0.35);
                            qm_over(Pt, lerp(c1S, c1B, 0.15), (0.45 + 0.15 * step(0.9, sty.z)) * bd * sty.z);    // a storm-dark body the bolts live in
                            // plates / scale crescents for the solid matters
                            float scl = abs(frac(tb.along * 9.0 * (1.0 + last) - tb.across * 0.35) - 0.5);
                            float crescent = (1.0 - step(0.12, abs(scl - 0.32))) * step(tb.d, -0.04) * step(0.08, tb.along) * vis * (1.0 - sty.y);
                            qm_shadeMap(Pt, 0.35 * crescent, c1S);
                            // the spine: a jagged core line of matter1 along the body (energetic matters)
                            //    (crackling matters: a braid of bolts that re-strike on the clock, the body made of lightning)
                            float xs = tb.along * 8.0, i0 = floor(xs), fx = frac(xs);
                            float off = lerp(q_hash1(i0 + tick * 3.1 + seed), q_hash1(i0 + 1.0 + tick * 3.1 + seed), fx) - 0.5;
                            float dSp = abs(tb.across - off * 1.4 * saturate(sty.x * 3.0)) * tb.r;
                            float xb = tb.along * 11.0, i1 = floor(xb), fb = frac(xb);
                            float o2 = lerp(q_hash1(i1 + tick * 1.7 + 41.0), q_hash1(i1 + 1.0 + tick * 1.7 + 41.0), fb) - 0.5;
                            float o3 = lerp(q_hash1(i1 + tick * 2.3 + 83.0), q_hash1(i1 + 1.0 + tick * 2.3 + 83.0), fb) - 0.5;
                            float dBr = min(abs(tb.across - 0.55 - o2 * 0.8), abs(tb.across + 0.55 - o3 * 0.8)) * tb.r;
                            // fix round, lightning: two more strands (the body is a bundle of strands with storm dark between)
                            float o4 = lerp(q_hash1(i1 + tick * 2.9 + 127.0), q_hash1(i1 + 1.0 + tick * 2.9 + 127.0), fb) - 0.5;
                            [flatten] if (skin == 1) dBr = min(dBr, min(abs(tb.across - 0.2 - o4 * 1.3), abs(tb.across + 0.85 - o2 * 0.5)) * tb.r);
                            float spK = sty.y * vf * step(tb.d, 0.05) * (1.0 - 0.6 * aft) * (skin == 5 ? 0.0 : 1.0);
                            float eSp = skin == 1 ? 0.7 : sty.y;                          // lightning: less halo, bluer core,
                            float wSp = skin == 1 ? 0.6 : 1.0;                            // thinner strands with storm dark between
                            ut_paintBolt(Pt, dSp, (0.03 + 0.012 * S * big) * wSp, spK, eSp, dark1, c1S, c1B, c1H, c1C);
                            ut_paintBolt(Pt, dBr, (0.022 + 0.006 * S * big) * wSp, spK * sty.z * step(0.3, q_hash1(i1 + tick * 0.9)), sty.y * 0.45, dark1, c1S, c1B, c1H, c1C);
                            // crackling matters: the silhouette itself is a discharge, broken into runs that are re-struck on
                            // the 12 Hz clock (the body is MADE of lightning, not a lit tube)
                            float run = step(0.45, q_hash1(floor(tb.along * 14.0 + step(0.0, tb.across) * 31.0) + tick * 2.7 + seed));
                            ut_paintBolt(Pt, abs(dAll + 0.012), 0.014 + 0.004 * S * big, sty.w * vf * run * (1.0 - 0.7 * aft), eSp, dark1, c1S, c1B, c1H, c1C);
                            // crackle: filaments leaving the edge, re-struck on the clock
                            float outD = max(dAll, 0.0);
                            float cr = qn_ridge(float2(tb.along * 5.0 + tick * 0.53, outD * 2.6 + seed));
                            float fil = smoothstep(0.84, 0.95, cr) * saturate(1.0 - outD / (0.6 * R0 + 0.25)) * step(0.0, dAll);
                            qm_emit(Pt, c1H, fil * sty.w * vf * (1.0 - dark1) * 1.1);
                            qm_over(Pt, c1C, fil * sty.w * vf * (1.0 - dark1) * 0.6 * step(0.93, cr));
                            // ---- fix round, skins (paint)
                            [branch] if (skin == 7 && bd > 0.001)
                            {
                                // void: the body is torn by RIPS, lens slits that open and close on a 6 Hz step; the nothing
                                // shows through them and their lips burn, a curled dark lip outside
                                float ra = tb.along * 4.5, ri = floor(ra), rf = frac(ra);
                                float ro = (q_hash1(ri * 3.1 + seed) - 0.5) * 0.9;
                                float op = 0.35 + 0.65 * q_hash1(ri * 5.7 + floor(tB * 6.0) * 0.37);
                                float hw = 0.42 * op * sin(3.14159 * saturate((rf - 0.08) / 0.84));
                                float dRip = (abs(tb.across - ro) - hw) * tb.r;
                                qm_shadeMap(Pt, 0.6 * qm_stroke(dRip - 0.05, 0.025) * bd, c1S * 0.1);
                                qm_over(Pt, lerp(c1H, c1C, 0.45), 0.85 * qm_fill(dRip) * bd);
                                qm_emit(Pt, c1H, 0.35 * qm_fill(dRip + 0.02) * bd);
                                qm_over(Pt, c1H, 0.95 * qm_stroke(dRip - 0.012, 0.016) * bd);
                            }
                            [branch] if (skin == 8 && vis * step(dAll, 0.45 * R0) > 0.001)
                            {
                                // gravity: a lens of dark full of DEBRIS streaming down the body to its tail, tumbling
                                float2 g = float2(tb.along * 9.0 - tB * 2.0, tb.across * 1.6 + 3.0);
                                float2 gi = floor(g), gf = frac(g) - 0.5;
                                float h = q_hash1(dot(gi, float2(7.1, 31.7)) + seed);
                                float2 o = (float2(q_hash1(h * 13.1), q_hash1(h * 71.3)) - 0.5) * 0.4;
                                float2 lq = (gf - o) * float2(Lb / 9.0, tb.r / 0.8);
                                float dDeb = qm_sdRhombus(q_rot(lq, h * 6.28 + tB * (h - 0.5) * 4.0), float2(0.34, 0.21) * (0.6 + 0.6 * h));
                                float on = step(0.2, h) * vis * (1.0 - aft);
                                qm_shadeMap(Pt, 0.6 * on * qm_fill(dDeb - 0.025), c1S * 0.2);
                                qm_over(Pt, lerp(c1B, c1H, 0.35 + 0.4 * h), 0.95 * on * qm_fill(dDeb));
                                qm_over(Pt, lerp(c1H, c1C, 0.5), 0.85 * on * qm_stroke(dDeb + 0.012, 0.012) * (0.5 + 0.5 * step(lq.y, 0.0)));
                            }
                            [branch] if (skin == 9 && bd > 0.001)
                            {
                                // shadow: ink with EMBER CRACKS running through it
                                float crk = smoothstep(0.78, 0.92, qn_ridge(float2(tb.along * 6.0 - tB * 0.6, tb.across * 1.4) + seed)) * bd;
                                qm_over(Pt, lerp(c1H, c1C, 0.3), 0.95 * crk);
                                qm_emit(Pt, c1H, 0.7 * crk);
                            }
                            [branch] if (skin == 4 && vis * step(dAll, 0.4 * R0) > 0.001)
                            {
                                // mind: PRISMATIC LAYERS, nested contours of the silhouette in three hues sliding inward, bands
                                // of shifted hue inside
                                float ph = frac(tB * 0.7);
                                float3 pc = saturate(lerp(q_luma(c1H).xxx, c1H, 3.0));          // the prism: matter1's bright stop, saturated
                                [unroll] for (int li = 0; li < 3; li++)
                                    qm_over(Pt, ut_hue(pc, (li - 1.0) * 2.1), 0.9 * vis * (1.0 - 0.2 * li) * qm_stroke(dAll + (li + ph) * 0.16 * R0, 0.028));
                                float band = frac(-dAll / (0.26 * R0) + tB * 0.6);
                                qm_over(Pt, ut_hue(pc * 0.8, (band - 0.5) * 4.2), 0.55 * bd * step(0.45, band));
                            }
                            [branch] if (skin == 6 && bd > 0.001)
                            {
                                // soul: a pale wisp mass, streaks running down its tails, a lit fringe
                                float st = qn_fbm(float2(tb.across * 5.0 + seed, tb.along * 3.0 - tB * 2.0));
                                qm_shadeMap(Pt, 0.45 * bd * (1.0 - smoothstep(0.3, 0.6, st)), c1S * 0.4);   // hollows between the wisps
                                qm_over(Pt, lerp(c1B, c1C, st), 0.75 * bd * smoothstep(0.45, 0.8, st));
                                qm_over(Pt, c1C, 0.7 * qm_stroke(dAll + 0.02, 0.016) * vis * (1.0 - aft));
                            }
                            [branch] if (skin == 5 && bd > 0.001)
                            {
                                // space: each pane a facet of the night with its own stars, lit cut edges
                                qm_shadeMap(Pt, 0.65 * bd, c1S * 0.3);
                                float2 sg = Q * 5.0 + pi * 3.7;
                                float2 sgi = floor(sg), sgf = frac(sg) - 0.5;
                                float hs = q_hash1(dot(sgi, float2(3.1, 17.3)) + pi);
                                qm_over(Pt, c1C, step(0.78, hs) * qm_fill(length(sgf) * 0.2 - 0.016) * bd);
                                qm_over(Pt, c1H, 0.95 * qm_stroke(paneE + 0.015, 0.014) * vis * step(tb.d, R0 * 1.2));
                            }
                            [branch] if (skin == 3 && bd > 0.001)
                                qm_over(Pt, c1C, 0.7 * qm_stroke(ribD + 0.01, 0.012) * bd);   // wind: the ribbons' lit leading edge
                            // lit upper edge (solids) and the head: blazing bright stop, eye glints
                            float edge = qm_stroke(dAll + 0.025, 0.022) * step(tb.across, 0.1) * vis * (1.0 - aft);
                            qm_over(Pt, c1H, edge * 0.8 * (1.0 - dark1) * (1.0 - 0.5 * sty.y) * hollow);
                            // catalogue round: dark matters (void, gravity, shadow, maw) occlude, so on a dark dusk (demonic,
                            // abyssal) their beast vanished: a burning rim round the whole silhouette and a thin halo outside it
                            // (fix round: an ACCENT on void and gravity, whose bodies are now filled with rips / debris)
                            float rimK = (skin == 7 || skin == 8) ? 0.5 : 0.9;
                            qm_over(Pt, lerp(c1H, c1C, 0.6), dark1 * rimK * qm_stroke(dAll + 0.02, 0.022) * vis * (1.0 - aft));
                            qm_emit(Pt, lerp(c1H, c1C, 0.4), dark1 * 0.35 * rimK * vis * (1.0 - aft) * step(0.0, dAll) * exp(-dAll / 0.09));
                            float2 eq = float2(hl.x - hr * 0.55, abs(hl.y) - hr * 0.28);
                            float eye = qm_fill(length(eq) - max((skin == 6 ? 0.13 : 0.06) * hr, 1.2 * px));
                            float headK = exp(-max(dh, 0.0) / (0.10 * hr)) * vis * (1.0 - dark1 * 0.6);
                            qm_emit(Pt, c1H, headK * (skin == 1 ? 0.25 : 0.4) * flick * (1.0 - 0.6 * aft));
                            qm_over(Pt, skin == 6 ? c1S * 0.15 : c1C, eye * vis * (1.0 - aft));   // soul: dark hollow eyes
                            bodyD = bd * lerp(1.0, flick, 0.5 * sty.z); bodyP = Q; bodyDir = tb.tang;
                            bodyAge = lerp(0.25, 0.85, tb.along * 0.5 + aft * 0.5); bodyScale = R0 * 2.2;
                            partBody = saturate(0.5 - tb.d / 0.4) * qm_win(u, 0.62, 0.9) * (1.0 - aft * 0.6);
                        }
                    }

                    // ---- 3. the GIANT STRIKE: a multi-branch strike of matter1 from the sky into the centre
                    float gOn = qm_win(u, 0.575, 0.60) * (1.0 - qm_win(u, 0.66, 0.76)) * (calm > 0.5 ? 0.6 : 1.0);
                    float wG = (0.06 + 0.025 * S) * big;
                    [branch] if (gOn * step(dGs, 1.2 + 0.4 * big + sty.x * 2.0) > 0.001)
                    {
                        float reachG = qm_win(u, 0.575, 0.60);                      // the strike runs down from the sky
                        float2 Ge = lerp(Gs, float2(0.0, 0.1), reachG);
                        float al1, al2, al3;
                        float dG = ut_forked(Q, Gs, Ge, seed + tick * 2.1, sty.x, al1);
                        float dG2 = ut_forked(Q, Gs + float2(-0.8 * side, 0.3), Ge + float2(0.25 * side, -0.05), seed + 5.0 + tick * 1.3, sty.x * 1.2, al2);
                        float dG3 = ut_bolt(Q, Gs + float2(0.9 * side, 0.5), Ge + float2(-0.3 * side, 0.0), seed + 9.0 + tick * 0.7, sty.x * 1.3, al3);
                        float k1 = gOn * lerp(1.0, flick, 0.4);
                        float k2 = gOn * (0.55 + 0.45 * last) * lerp(1.0, 1.0 - flick, 0.5 * sty.z);
                        // catalogue round: solid / liquid / living matters strike with a COLOSSAL SPEAR of the matter falling
                        // from the ceiling (its body below), a light seam only along it; the energetic ones with the forked bolts
                        float2 gDir = normalize(float2(0.0, 0.1) - Gs);
                        float dSpG = ut_spear(Q, lerp(Gs, float2(0.0, 0.1), q_easeIn(reachG)), gDir, 2.4 * big, (0.30 + 0.05 * S) * big);
                        ut_paintBolt(Pt, dG, wG, k1 * (1.0 - 0.8 * solidS), max(sty.y, 0.5), dark1, c1S, c1B, c1H, c1C);
                        // the giant strike's own light: a broad column of the bright stop round the main channel
                        qm_emit(Pt, c1H, k1 * (1.0 - dark1) * (0.25 + 0.25 * last) * sty.y * exp(-dG / (0.35 * big)) * (1.0 - qm_win(u, 0.62, 0.7)));
                        ut_paintBolt(Pt, min(dG2, dG3), wG * 0.6, k2 * (1.0 - solidS), max(sty.y, 0.5), dark1, c1S, c1B, c1H, c1C);
                        qm_underStroke(Pt, dSpG + 0.02, 0.06, 0.7 * gOn * solidS, c1S * 0.3);
                        qm_over(Pt, c1H, 0.75 * gOn * solidS * qm_stroke(dSpG + 0.025, 0.022) * (1.0 - dark1));
                        // solid matters: the strike is the matter itself (body slot below)
                        float colD = lerp(qm_soft(dG - wG * 1.8, 0.08) * (1.0 - sty.y), qm_fill(dSpG), solidS) * gOn;
                        [flatten] if (colD > bodyD) { bodyD = colD; bodyP = Q; bodyDir = float2(0.0, 1.0); bodyAge = 0.4 + 0.4 * aft; bodyScale = 1.0 + 0.5 * last; }
                    }
                    // ---- 4. per-cell strikes (slice graft: every true cell of the front gets its own small strike of
                    //      matter1 from the sky, in ripple order from the centre) and the arcs running cell to cell
                    {
                        float dStk = 1e3, stkK = 0.0, dSpr = 1e3;
                        [unroll] for (int k3 = 0; k3 <= 2; k3++)
                        {
                            float2 cn = float2(cc.x, cc.y + k3);
                            float4 mn = ut_tap(cn);
                            float on = step(0.5, mn.r) * ut_onMap(cn) * step(abs(ut_front(mn, N) - idx), 0.5);
                            float2 dv = cn - Ec;
                            float hu = 0.60 + min(0.05 * length(ut_iso(dv, asp)), 0.16);
                            float act = on * step(0.5, dot(abs(dv), 1.0.xx)) * step(hu - 0.02, u) * step(u, hu + 0.07);
                            float2 bot = ut_iso(dv, asp) + float2(0.0, 0.15);
                            float2 top = bot + float2((q_hash(cn + 1.7) - 0.5) * 0.7, -2.5 - 0.6 * q_hash(cn + 2.3));
                            float al;
                            float dd = ut_bolt(Q, top, lerp(top, bot, qm_win(u, hu - 0.02, hu)), q_hash(cn) * 17.0 + tick * 2.3, sty.x, al);
                            dd = lerp(1e3, dd, act);
                            [flatten] if (dd < dStk) { dStk = dd; stkK = 1.0 - qm_win(u, hu + 0.01, hu + 0.07); }
                            // solid matters: a spear of the matter falls (accelerating) into the cell, sticks, then shatters
                            float actS = on * step(0.5, dot(abs(dv), 1.0.xx)) * step(hu - 0.06, u) * step(u, hu + 0.08) * solidS;
                            float2 sTip = lerp(top, bot, q_easeIn(qm_win(u, hu - 0.06, hu)));
                            float dsp = ut_spear(Q, sTip, normalize(bot - top), 0.9 + 0.08 * S, 0.12 + 0.02 * S);
                            dSpr = min(dSpr, lerp(1e3, dsp, actS));
                        }
                        ut_paintBolt(Pt, dStk, 0.035 + 0.008 * S, stkK * lerp(1.0, flick, 0.5) * (1.0 - solidS), max(sty.y, 0.4), dark1, c1S, c1B, c1H, c1C);
                        // the arcs cell to cell: discharges for the energetic matters, CRACKS (dark stroke, hot lips) for the solids
                        ut_paintBolt(Pt, dArc, 0.028 + 0.006 * S, (1.0 - arcAge * arcAge) * lerp(1.0, flick, 0.5), sty.y * (1.0 - solidS), max(dark1, solidS), c1S, c1B, c1H, c1C);
                        // the spears: the matter's own body (body slot), a dark under-stroke and a lit edge
                        float spD = qm_fill(dSpr);
                        qm_underStroke(Pt, dSpr + 0.02, 0.04, 0.6 * step(dSpr, 0.3), c1S * 0.3);
                        qm_over(Pt, c1H, 0.7 * qm_stroke(dSpr + 0.02, 0.016) * (1.0 - dark1));
                        [flatten] if (spD > bodyD) { bodyD = spD; bodyP = Q; bodyDir = float2(0.0, 1.0); bodyAge = 0.45; bodyScale = 0.6 + 0.1 * S; }
                    }
                    // ---- 4b. fix round: the beast LANDS OVER THE WHOLE FRONT: at each true cell's hit time its matter
                    //      erupts out of that cell (a mound / column of matter1's body, taller on the last front, joined to
                    //      its neighbours over the struck cells) and slumps back while the residue takes over
                    {
                        float land = cellHit * (1.0 - qm_win(u, hitU + 0.10, hitU + 0.34)) * step(dS, 0.9);
                        float colH = (0.45 + 0.07 * S) * (1.0 + 0.6 * last) * q_easeOut(saturate((u - hitU) / 0.05)) * (1.0 - 0.55 * qm_win(u, hitU + 0.06, hitU + 0.30));
                        float2 lq = ut_iso(c - nC, asp) - float2(0.0, 0.15);
                        float rn = qn_fbm(lq * 3.0 + nC * 0.7 + seed) - 0.5;
                        float dCol = (length((lq - float2(0.0, -colH * 0.5)) / float2(0.46 + 0.1 * last, colH * 0.5 + 0.26)) - 1.0) * 0.42 + 0.12 * rn;
                        float dLand = min(dCol, dR + 0.1);
                        float landD = saturate(0.5 - dLand / 0.07) * land;
                        qm_underStroke(Pt, dLand + 0.02, 0.04, 0.6 * land * step(dLand, 0.25), c1S * 0.3);
                        qm_shadeMap(Pt, 0.4 * landD * (0.5 + 0.5 * dark1), c1S * 0.4);
                        qm_over(Pt, c1H, 0.6 * land * qm_stroke(dLand + 0.02, 0.016) * step(lq.y, -0.05) * (1.0 - 0.5 * dark1));
                        [flatten] if (landD > bodyD) { bodyD = landD; bodyP = Q; bodyDir = float2(0.0, -1.0); bodyAge = 0.35 + 0.5 * cellAge; bodyScale = 0.9 + 0.15 * S; }
                    }
                    // body slot: the beast / column, or the knot where it is denser
                    [flatten] if (knot * (1.0 - man * 0.6) > bodyD)
                    { sl.bP = kq; sl.bDir = float2(0.0, -1.0); sl.bDens = knot; sl.bAge = 0.3; sl.bScale = max(kr * 2.0, 0.4); }
                    else
                    { sl.bP = bodyP; sl.bDir = bodyDir; sl.bDens = bodyD; sl.bAge = bodyAge; sl.bScale = bodyScale; }
                    sl.bW = lerp(1.0, 0.22, sty.z * step(knot * (1.0 - man * 0.6), bodyD));
                    sl.bW *= (skin == 4 || skin == 6) ? 0.45 : 1.0;                    // fix round: mind / soul bodies are layers / wisps, not a pale fill
                    qm_emit(Pt, c1H, (1.0 - dark1) * 0.35 * qm_gather(chg) * (1.0 - man) * exp(-length(kq) / max(kr * 1.4, 0.15)));

                    // 5. impacts: matter1's own impact at the centre (its window at 0.60), and at every other true cell
                    //    at that cell's own hit time (one call site; the nearest cell decides)
                    float Si = (1.8 + 0.25 * S) * lerp(1.0, 1.55, last);
                    float aC = UT_IMPACT_AT[clamp(m1, 0, 25)];
                    float useCell = step(Si * 0.75, length(Q)) * step(dS, 0.9) * step(0.5, dot(abs(nC - Ec), 1.0.xx));
                    sl.iP = lerp(Q, ut_iso(c - nC, asp) - float2(0.0, 0.15), useCell);
                    sl.iScale = lerp(Si, (1.1 + 0.12 * S) * (1.0 + 0.35 * last), useCell);
                    sl.iAge = lerp(ut_impAge(u, 0.40, 0.60, aC), ut_impAge(u, hitU - 0.04, hitU, aC), useCell);
                    sl.iW = lerp(step(0.40, u) * step(length(Q), Si * 2.6 + 1.0), step(hitU - 0.04, u), useCell);
                    // 6. the true cells flare in ripple order, then keep matter1's residue
                    float flare = cellHit * exp(-(u - hitU) * D * 7.0);
                    sl.gP = Q; sl.gScale = 1.5 + 0.4 * S;
                    sl.gIn = saturate(struck + 0.3 * near * cellHit) * max(qm_gather(chg) * 0.5, cellHit);
                    sl.gW = lerp(0.35, 1.0, cellHit) * (1.0 - qm_win(cellAge, 0.75, 1.0) * 0.6);
                    float2 lcq = ut_iso(c - nC, asp) - float2(0.0, 0.15);
                    float contact = exp(-length(lcq * float2(1.0, 1.5)) / 0.3) * step(dS, 0.6);
                    qm_emit(Pt, c1H, (1.0 - dark1) * flare * 0.8 * contact);
                    qm_shadeMap(Pt, dark1 * flare * 0.7 * contact, c1S);
                    // 7. E0 flood (2 frames) then the dark beat, over the struck cells, the centre and the area (the
                    //    whole area and beyond on the last front); never the full screen
                    float fl0 = 0.600, fl1 = 0.600 + 0.05 / D, db1 = 0.70;
                    float areaM = 1.0 - smoothstep(0.0, 1.0 + 2.0 * last + 0.2 * S, max(-dA, 0.0));
                    float floodMask = saturate(max(max(near, 1.0 - smoothstep(Si * 0.6, Si * 1.6, length(Q))), (0.5 + 0.5 * last) * areaM));
                    floodK = q_flash(1.0) * step(fl0, u) * step(u, fl1) * floodMask * (1.0 - calm);
                    darkK = 0.9 * step(fl1, u) * step(u, db1) * floodMask * saturate(1.0 - (u - fl1) / (db1 - fl1) * 0.6) * (1.0 - calm);
                    // 8. a pressure ring runs out from the centre (painted crease + lit lip; the map bends under it)
                    float ringR = max(u - 0.6, 0.0) * D * (6.5 + 3.0 * last);
                    float rd = length(Q) - ringR;
                    float ringOn = step(0.6, u) * saturate(1.0 - ringR / (3.5 + 1.5 * last)) * (1.0 - calm);
                    qm_shadeMap(Pt, 0.45 * ringOn * saturate(1.0 - abs(rd + 0.12) / 0.14), c1S * 0.5);
                    qm_emit(Pt, c1H, (1.0 - dark1) * 0.45 * ringOn * qm_stroke(rd - 0.05, 0.03) * (1.0 - step(0.5, sty.w)));
                    //    crackling matters: the running ring is a ring of discharges, not a line
                    [branch] if (step(0.5, sty.w) * ringOn * step(abs(rd), 0.5) > 0.001)
                    {
                        float onR;
                        float dRr = ut_arcRing(Q, max(ringR, 0.05), 11.0, tick, seed + 7.0, sty.x * 0.7, onR);
                        ut_paintBolt(Pt, dRr, 0.024, onR * ringOn, sty.y, dark1, c1S, c1B, c1H, c1C);
                    }
                    float2 warp = normalize(Q + 1e-4) * 0.16 * amt * ringOn * saturate(1.0 - abs(rd) / 0.3) * big * hiq;
                    [branch] if (dot(warp, warp) > 1e-8) base = q_mapLod(vuv - qm_warpVuv(warp)).rgb;
                    // 9. particles: converging round the knot, then the dissolving beast and the struck cells
                    sl.pP = Q; sl.pDir = float2(0.0, -1.0); sl.pScale = 1.0;
                    sl.pReg = saturate(max(max(conv, partBody), struck * cellHit * 0.6 * (1.0 - aft)));
                    // 10. alignment ornament round the struck centre after the hit
                    sl.alP = Q; sl.alD = Si * 0.9 - length(Q); sl.al = step(0.6, u) * (1.0 - aft) * 0.9;
                    energy = saturate(energy + 0.15 * last);
                }

                // matter (one call site per component), the flood on the map, then one resolve
                ut_paintMatter(sl, tPaint, energy, Q_SEED, Pt);
                base = ut_flood(base, fDk, fHu, floodK * amt, darkK * amt);
                return float4(qm_resolve(base, Pt, amt, 0.45), src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
