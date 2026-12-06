// _QebAscend: stage-5 evolution, "Heaven-Piercing Ascension" (v0.5.3, original work of this project; replaces the v0.5.2
// "Formation Mandala", backed up in <private build cache>). Played by the director for 8.0 s.
// The final breakthrough is a different order of event from the tribulations of stages 1-4: the whole land darkens,
// a formation OF THE MATTER raises its pillars around the creature, the cloud ceiling tears open, a pillar of the matter
// joins the creature to the heavens, the new form rises in it as a colossus of the matter, and a world-scale burst and
// shockwave of the matter close it. Everything is matter1 (_QR.x; this file is the base of the per-matter variants,
// contract 7a), the lineage beast is the separate _QebMotif layer (class 5, sky scale; FAMILY_EVOLUTION.md section 5).
//   formation        0-0.25    land darkens strongly; the matter's ground spreads ring by ring; 8 formation pillars rise
//                              one after another on a ring around the creature; a carved band turns slowly
//   clouds part      0.25-0.375  a dark cloud ceiling gathers and tears open above the creature (matter rim on the tear)
//   shaft            0.375-0.44  a pillar of the matter descends from the tear onto the creature (leader bolts)
//   transfiguration  0.44-0.6875 the pillar widens, the formation streams into it, the NEW FORM (_Form) rises 0.3 cell as a
//                              colossus of the matter (5-7 cells), its tile detail burning
//   burst            0.6875-0.70 impact window: local flood, dark beat, the matter's burst at scale and a shockwave of
//                              matter that crosses the screen
//   aftermath        0.70-1    the pillar lifts away, matter rains over the land, the formation shrinks to a breathing
//                              ring of matter, the cloud closes and fades, the colossus condenses into the creature
// Concept B (lab only, QEB_ASC_CONCEPT 2): instead of the pillar the formation blooms into a world-scale lotus of matter
// petals with the new form at its centre (bake-off in FAMILY_EVOLUTION.md section 3).
Shader "Hidden/Qeb/_QebAscend"
{
    Properties
    {
        _MainTex ("Screen", 2D) = "white" {}
        _Form ("Form tile", 2D) = "black" {}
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
            #ifndef QEB_ASC_CONCEPT
            #define QEB_ASC_CONCEPT 1
            #endif
            #include "../../QebFx.cginc"
            #include "../look/QebLook.cginc"
            #include "../look/QebMatter.cginc"
            #include "../look/QebOrnament.cginc"
            #include "../evolve/QebEvolveTribulation.cginc"

            float4 frag(v2f_img i) : SV_Target
            {
                float2 vuv = q_vuv(i.uv);
                float3 base = q_map(vuv).rgb;
                float u = saturate(_Prog);
                float amt = saturate(_Amt);
                [branch] if (amt <= 0.0 || u >= 0.999) return float4(base, 1.0);

                // ------------------------------------------------------------------ identity
                float calm = step(0.5, Q_CALM);
                float seed = Q_SEED, sd = frac(seed * 0.0137) * 61.0;
                float spin = _QE.y < 0.0 ? -1.0 : 1.0;
                int m1 = qm_matter1(), m2 = qm_matter2(), v1 = qm_variant1(), v2 = qm_variant2();
                float w2 = qm_weight2();
                float darkM = (m1 == QM_VOID || m1 == QM_SHADOW || m1 == QM_GRAVITY || m1 == QM_MAW || v1 == QV_DEMONIC) ? 1.0 : 0.0;
                float energy = 1.0;
                TrRamp RM = tr_ramp(m1, v1);
                float dur = _T / max(u, 1e-3);
                float tq = q_time();

                // ------------------------------------------------------------------ space (iso units, y down)
                float2 p = q_iso(vuv, q_cell(_Focus.xy));
                float2 g = float2(p.x, p.y / TR_GF);
                float gr = length(g), ga = atan2(g.y, g.x);
                float topIso = _Focus.y / (_CellMap.z * _Aspect);
                float RF = 6.0;                                               // formation radius (ground)
                float Hc = clamp(topIso * 0.72, 4.0, 16.0);                   // cloud ceiling height above the creature
                float2 C = float2(0.0, -Hc);
                float Rc = 12.5;                                              // cloud ceiling radius (round 2: 17 -> 12.5, cost)
                QmPaint P = qm_zero();

                // ------------------------------------------------------------------ 1. the land darkens (wide: it claims the screen)
                // round 3: the land takes the storm's dusk (graded at the composition) inside an outline edged like a cloud
                // shadow (ground round the formation joined to the ceiling's footprint), deeper than the tribulations
                float gloomT = smoothstep(0.0, 0.2, u) * (1.0 - smoothstep(0.86, 0.99, u));
                float duskD = tr_duskD(p, C, lerp(4.0, 9.5, smoothstep(0.0, 0.22, u)), Rc * 0.9 * smoothstep(0.17, 0.32, u), tq, sd);
                float dusk = tr_duskA(duskD, gloomT);
                float gloom = dusk * lerp(0.30, 0.42, darkM) * (0.6 + 0.4 * saturate(-duskD / 3.0));
                gloom *= 1.0 - 0.35 * q_pulse(u, 0.44, 0.5, 0.68, 0.72) * tr_gauss(length(p - float2(0.0, -2.5)) / 5.0);   // the pillar's light pushes it back
                qm_shadeMap(P, gloom, lerp(float3(0.08, 0.07, 0.12), RM.s, 0.55));
                float beat = q_pulse(u, 0.700, 0.703, 0.712, 0.72) * (1.0 - calm);
                qm_shadeMap(P, beat * 0.6 * (1.0 - smoothstep(8.0, 14.0, gr)), RM.s * 0.6);

                // ------------------------------------------------------------------ 2. the formation on the ground
                // the matter's ground spreads ring by ring (stepped), then shrinks to a breathing ring around the creature
                float rings = lerp(floor(tr_ph(0.02, 0.18, u) * 6.0 + 0.999) / 6.0, tr_ph(0.02, 0.18, u), calm);
                float shrink = q_easeInOut(tr_ph(0.74, 0.92, u));
                float gR = RF * lerp(rings, 0.25, shrink);
                float gIn = saturate(0.5 + (gR - gr) / 0.5) * (1.0 - smoothstep(0.9, 0.995, u));
                [branch] if (gIn > 0.002)
                {
                    QmCtx cg = qm_ctx(g, float2(0.0, -1.0), _T, saturate(u * 1.3), energy, RF, seed, v1);
                    qm_ground(m1, cg, gIn, 1.0, P);
                }
                // a carved band of the formation: dark grooves with trigram bars, lit by the matter (geometry kept as an
                // accent; the formation is the matter's own floor and pillars)
                float bandA = smoothstep(0.12, 0.22, u) * (1.0 - smoothstep(0.70, 0.80, u));
                [branch] if (bandA > 0.002 && abs(gr - 0.9 * RF) < 0.7)
                {
                    float rb = gr - 0.9 * RF;
                    float rot = spin * tq * 0.12 + sd;
                    float seg = (ga + rot) / Q_TAU * 24.0;
                    float bar = abs(frac(seg) - 0.5) - 0.32;
                    float tri = step(0.5, q_hash1(floor(seg) + 3.0)) * step(abs(rb), 0.12) + step(abs(abs(rb) - 0.3), 0.06);
                    float cut = q_strokeA(rb - 0.3, 0.035) + q_strokeA(rb + 0.3, 0.035) + tri * saturate(-bar * 12.0) * q_strokeA(rb, 0.09);
                    qm_shadeMap(P, saturate(cut) * bandA * 0.6, RM.s * 0.5);
                    qm_emit(P, tr_col(RM, 0.72), saturate(cut) * bandA * (0.10 + 0.25 * q_pulse(u, 0.44, 0.5, 0.66, 0.7)));   // round 3: carved, not a lit diagram
                }

                // ------------------------------------------------------------------ 3. the cloud ceiling, torn open above the creature
                float cloudAmt = smoothstep(0.18, 0.32, u) * (1.0 - smoothstep(0.84, 0.97, u));
                float tear = lerp(0.0, 0.13, q_easeOut(tr_ph(0.26, 0.37, u)));
                tear = lerp(tear, 0.22, smoothstep(0.44, 0.6875, u));
                tear = lerp(tear, 0.0, q_easeInOut(tr_ph(0.76, 0.9, u)));
                float tearLit = 0.15 + 0.55 * q_pulse(u, 0.36, 0.40, 0.70, 0.78);     // round 3: a storm ceiling, not a lit terracotta vault
                TrSky sky = tr_sky(p, C, Rc, max(tear, 0.001), cloudAmt, _T, spin, seed, v1, tearLit, darkM, RM, P);

                // ------------------------------------------------------------------ 4. rim of matter: the tear, the shockwave, the last ring
                float shockU = tr_ph(0.6875, 0.84, u);
                // round 4: the world ring dies at ~14 cells while it is still a wall of flame (at 18 cells it had thinned
                // into a pale geometric ellipse line); the ember rain carries the aftermath
                float shockR = lerp(1.0, 15.0, lerp(q_easeOut(shockU), shockU, calm));
                {
                    float dR, sc, wR; float2 cp;
                    if (u >= 0.6875 && u < 0.84)
                    {
                        dR = (shockR - gr) * TR_GF; cp = g; sc = shockR;
                        wR = smoothstep(0.6875, 0.695, u) * tr_ringKeep(ga, tr_ph(0.735, 0.80, u), sd);   // round 4: dies arc by arc
                    }
                    else if (u >= 0.84)
                    {
                        float br = 1.1 + 0.08 * sin(tq * 3.0);
                        dR = (br - gr) * TR_GF; cp = g; sc = br;
                        wR = step(0.84, u) * step(u, 0.99) * tr_ringKeep(ga + 1.3, max(1.0 - tr_ph(0.84, 0.88, u), tr_ph(0.93, 0.99, u)), sd + 9.0);
                    }
                    else
                    {
                        dR = 1e3; cp = p; sc = 1.0; wR = 0.0;                 // round 2: no ring on the tear (geometric, pale)
                    }
                    [branch] if (wR > 0.002 && abs(dR) < 2.5)
                    {
                        QmCtx cr = qm_ctx(cp, float2(0.0, -1.0), _T, u, energy, sc, seed + 3.0, v1);
                        qm_rim(m1, cr, dR, wR, P);
                    }
                }

                // ------------------------------------------------------------------ 5. claimants of the ONE body call
                float bestD = 0.0; float2 bestP = 0.0; float bestS = 1.0; float bestAge = 0.5; float bestSeed = 0.0;
                // (a) the 8 formation pillars rising in turn on the ring, leaning into the pillar of heaven later (holy: petals, below)
                float holyR = (qm_holy() > 0.5 || v1 == QV_HOLY) ? 1.0 : 0.0;
                [branch] if (holyR < 0.5)
                {
                    float k = floor((ga / Q_TAU) * 8.0 + 0.5);
                    float a = k / 8.0 * Q_TAU;
                    float2 base8 = float2(cos(a), sin(a) * TR_GF) * 0.8 * RF;
                    float order = frac((k + 8.0) / 8.0 + 0.0);
                    float up = q_easeOut(tr_ph(0.06 + 0.12 * order, 0.12 + 0.12 * order, u));
                    float down = 1.0 - q_easeInOut(tr_ph(0.70, 0.82, u));
                    // round 5: tall tapering spires (2.3-3.3 cells, a pointed tip) instead of stubby blocks that read as braziers
                    float hP = (2.3 + 1.0 * q_hash1(k + sd)) * up * down;
                    float2 q = p - base8;
                    float lean = 0.18 * q_pulse(u, 0.44, 0.55, 0.66, 0.7) * sign(-base8.x);
                    q.x -= lean * (-q.y);
                    // fix round: on the DEMONIC route the spires are hooked thorns curling inward over the creature (the
                    // stages 1-4 claw, at formation scale)
                    float demA = step(1.5, Q_ALIGN);
                    q.x += demA * sign(base8.x) * 0.30 * q.y * q.y / max(hP, 0.4);
                    float wP = (0.36 + 0.10 * demA) * (1.0 - 0.85 * saturate(-q.y / max(hP, 0.1))) + 0.03;
                    float dP = saturate(0.5 + (wP - abs(q.x)) / 0.12) * step(-hP, q.y) * step(q.y, 0.25) * step(0.01, hP);
                    if (dP > bestD) { bestD = dP; bestP = q - float2(0.0, -0.5 * max(hP, 0.4)); bestS = max(hP, 0.4) * 0.25; bestAge = 0.3; bestSeed = 20.0 + k; }
                }
                // (a') HOLY (slice graft from concept B): a ring of matter petals opens on the formation ring instead of the
                // spires (lotus, motif 20): low, outward-leaning petals that stay separate at game scale, folding after the burst
                [branch] if (holyR > 0.5 && gr > RF * 0.45 && gr < RF * 1.25)
                {
                    float openP = q_easeOut(tr_ph(0.06, 0.24, u)) * (1.0 - q_easeInOut(tr_ph(0.72, 0.86, u)));
                    float kk = floor((ga / Q_TAU) * 10.0 + 0.5);
                    [unroll] for (int e = -1; e <= 1; e++)
                    {
                        float a = (kk + e) / 10.0 * Q_TAU + 0.04 * sin(tq * 0.7 + kk) * (1.0 - calm);
                        float2 dirG = float2(cos(a), sin(a));
                        float L = (1.0 + 1.5 * openP) * (0.85 + 0.15 * q_hash1(kk + e + sd));
                        float tilt = lerp(0.15, 0.55, openP);
                        float2 b0 = float2(dirG.x, dirG.y * TR_GF) * 0.78 * RF;
                        float2 tip = b0 + float2(dirG.x, dirG.y * TR_GF) * L * (1.0 - 0.5 * tilt) + float2(0.0, -L * tilt);
                        float2 ax = tip - b0; float al = max(length(ax), 1e-3); ax /= al;
                        float2 q = p - (b0 + tip) * 0.5;
                        float2 ql = float2(dot(q, ax), dot(q, float2(-ax.y, ax.x)));
                        float dv = qm_sdVesica(ql, 0.5 * al, 0.20 * al);
                        float dp = saturate(0.5 - dv / 0.12) * openP * step(0.01, openP);
                        if (dp > bestD) { bestD = dp; bestP = ql; bestS = al * 0.25; bestAge = 0.3; bestSeed = 40.0 + kk + e; }
                    }
                }
                // (b) the pillar of heaven (concept A) / the lotus of matter petals (concept B)
                float colA = 0.0;
                {
                    float hcol = saturate(-p.y / Hc);
                    float down = q_easeOut(tr_ph(0.375, 0.43, u));
                    float lift = q_easeIn(tr_ph(0.72, 0.86, u));                 // aftermath: the pillar lifts away
                    float reveal = smoothstep(1.0 - down - 0.04, 1.0 - down + 0.04, 1.0 - hcol) * smoothstep(lift - 0.04, lift + 0.04, hcol);
#if QEB_ASC_CONCEPT == 2
                    float wC = 0.45 * (1.0 - smoothstep(0.44, 0.52, u));
#else
                    // fix round (catalogue review): the column is about twice as wide (half width 1.15 -> 1.85 cells, was
                    // 0.7 -> 1.5) and takes a SHAPE per matter class (tr_heavenColumn: spout, funnel, stack, rip, helix,
                    // vine, geyser, shafts, braid); classes that rise grow from the creature into the tear instead of
                    // descending
                    float wC = lerp(1.15, 1.85, smoothstep(0.44, 0.62, u)) * lerp(1.0, 0.62, smoothstep(0.70, 0.8, u));
                    // slice graft from concept B (form legibility): while the new form is revealed, the pillar narrows and
                    // dims BEHIND it (below the form's head), so the form reads against the dark, not against fire
                    // (fix round: narrows to 75 %, not 42 %: at catalogue scale the 42 % pillar was a thin bright line)
                    float formTop = min(7.5, max(topIso - 1.0, 2.5)) * 1.05;
                    float behind = q_pulse(u, 0.46, 0.52, 0.66, 0.70) * smoothstep(-formTop - 0.6, -formTop + 0.4, p.y) * (1.0 - calm);
                    float wCol = wC * lerp(1.0, 0.75, behind);
                    wC *= lerp(1.0, 0.42, behind);
#endif
                    float xc = tr_pathX(hcol, 0.0, sd, 0.06 * Hc * (1.0 - smoothstep(0.44, 0.5, u)), 0.5, 4.0);
                    colA = saturate(0.5 + (wC - abs(p.x - xc)) / max(0.3 * wC, q_px())) * reveal * step(p.y, 0.3) * step(-Hc - 0.5, p.y) * (1.0 - calm * 0.3);
#if QEB_ASC_CONCEPT != 2
                    {
                        int cls = tr_colClass(m1);
                        float rises = tr_colRises(cls);
                        // rising classes: the matter climbs from the creature to the tear over 0.375-0.47, then lifts away
                        float grow = lerp(q_easeOut(tr_ph(0.375, 0.47, u)), 1.0, calm * step(0.375, u));
                        float gateR = smoothstep(lift - 0.04, lift + 0.04, hcol) * step(0.375, u);
                        float gateD = reveal * saturate((0.45 - p.y) / 0.25);
                        float gateC = lerp(gateD, gateR, rises) * step(-Hc - 0.5, p.y);
                        float kC = gateC * (1.0 - calm * 0.3) * (1.0 - 0.8 * sky.cover * smoothstep(0.75, 1.0, hcol)) * lerp(1.0, 0.55, behind);
                        // the rip opens with the descent (its lens widens), the others use `grow` for their build-up
                        float grw = lerp(down, grow, rises);
                        colA = tr_heavenColumn(cls, m1, p, xc, Hc, wCol, kC, grw, tq, sd, darkM, tr_flowDir(m1), RM, P);
                    }
#endif
                    if (colA > bestD) { bestD = colA; bestP = p - float2(xc, -Hc * 0.5); bestS = Hc * 0.25; bestAge = 0.3; bestSeed = 3.0; }
#if QEB_ASC_CONCEPT == 2
                    // ten petals around the creature, opening from the ground (their tips swing out and up), folding after
                    float open = q_easeOut(tr_ph(0.44, 0.6875, u)) * (1.0 - q_easeInOut(tr_ph(0.74, 0.88, u)));
                    [branch] if (open > 0.002 && gr < 8.5)
                    {
                        float kk = floor((ga / Q_TAU) * 10.0 + 0.5);
                        [unroll] for (int e = -1; e <= 1; e++)
                        {
                            float a = (kk + e) / 10.0 * Q_TAU + 0.05 * sin(tq * 0.7 + kk);
                            float2 dirG = float2(cos(a), sin(a));
                            float L = (2.2 + 2.8 * open) * (0.85 + 0.15 * q_hash1(kk + e + sd));
                            float tilt = lerp(0.2, 0.85, open);                       // how far the tip rises off the ground
                            float2 b0 = float2(dirG.x, dirG.y * TR_GF) * 0.6;
                            float2 tip = float2(dirG.x, dirG.y * TR_GF) * (0.6 + L * (1.0 - 0.45 * tilt)) + float2(0.0, -L * tilt * 0.9);
                            float2 ax = tip - b0; float al = length(ax); ax /= max(al, 1e-3);
                            float2 q = p - (b0 + tip) * 0.5;
                            float2 ql = float2(dot(q, ax), dot(q, float2(-ax.y, ax.x)));
                            float dv = qm_sdVesica(ql, 0.5 * al, 0.22 * al);
                            float dp = saturate(0.5 - dv / 0.15) * open;
                            if (dp > bestD) { bestD = dp; bestP = ql; bestS = al * 0.25; bestAge = 0.3; bestSeed = 40.0 + kk + e; }
                        }
                    }
#endif
                }
                // (c) the new form: a colossus of the matter rising in the pillar
                float idA = smoothstep(0.46, 0.52, u) * (1.0 - smoothstep(lerp(0.90, 0.88, calm), lerp(0.95, 0.96, calm), u));
                float kSet = q_easeInOut(tr_ph(0.80, 0.92, u)) * (1.0 - calm);
                float idH = min(7.5, max(topIso - 1.0, 2.5)) * lerp(1.0, 0.25, kSet);   // round 4: 6 -> 7.5 cells (> stage 4's 6.1)
                float4 fo = float4(1e3, 0.0, 0.0, 0.0);
                float formD = 0.0;
                [branch] if (idA > 0.002 && abs(p.x) < idH && p.y < 0.8 && p.y > -idH * 1.3)
                {
                    float rise = 0.3 * q_easeOut(tr_ph(0.5, 0.66, u)) * (1.0 - kSet) * (1.0 - calm);
                    float2 foot = float2(0.0, 0.35 - rise);
                    float2 fh;
                    fo = tr_colossus(p, foot, idH, tq, sd, fh);
                    float rev = lerp(q_easeOut(tr_ph(0.46, 0.60, u)) * 1.25, 1.2, calm);
                    float shown = smoothstep(rev, rev - 0.12, 1.0 - fo.w) * idA;
                    formD = tr_paintForm(fo, fh, shown, tq, sd, RM, P);
                    if (formD > 0.002 && (formD >= bestD * 0.5 || fo.x < 0.0)) { bestD = formD; bestP = p - (foot + float2(0.0, -0.5 * idH)); bestS = idH * 0.22; bestAge = tr_ph(0.46, 0.92, u); bestSeed = 11.0; }
                }
                // leaders crawl down the pillar as it descends, and around it while it burns
#ifndef EV_NO_LEADER
                {
                    float lk = q_pulse(u, 0.365, 0.372, 0.43, 0.44) + 0.8 * q_pulse(u, 0.6875, 0.689, 0.695, 0.70);
                    float ph = floor(_T * 8.0 * (1.0 - calm));
                    [branch] if (lk > 0.002)
                        tr_leader(p, C + float2((q_hash1(ph + sd) - 0.5) * 2.0, 0.3), sd + ph * 3.1, lk, 0.07, 0.8, RM, P);
                }
#endif
                [branch] if (bestD > 0.004)
                {
                    QmCtx cb = qm_ctx(bestP, float2(0.0, -1.0), _T, bestAge, energy, bestS, seed + bestSeed, v1);
                    qm_body(m1, cb, bestD, 1.0, P);
                }
                
                // ------------------------------------------------------------------ 6. the burst
                {
                    float age = (u - 0.6875) * dur;
                    float L = 2.0;
                    [branch] if (age >= 0.0 && age < L && length(p) < 9.0)
                    {
                        QmCtx ci = qm_ctx(p, float2(0.0, -1.0), age, age / L, energy, 3.6, seed + 5.0, v1);
                        qm_impact(m1, ci, tr_impW(m1), P);                  // round 7: nature at 0.998 (library bloom box, 9.2)
                    }
                    // the shaft's landing: the matter's light pools at the creature while the pillar burns
                    qm_emit(P, tr_col(RM, 0.72), tr_gauss(gr / 1.6) * q_pulse(u, 0.4, 0.44, 0.70, 0.78) * (0.35 - 0.2 * darkM));
                }

                // ------------------------------------------------------------------ 7. particles: streams into the pillar, then matter rain
                {
                    float2 cp; float region;
                    if (u < 0.70)
                    {
                        float a = spin * (1.1 * log(gr + 0.3) + tq * 0.6);
                        cp = q_rot(g, a);
                        region = q_pulse(u, 0.10, 0.2, 0.62, 0.70) * smoothstep(0.8, 2.0, gr) * (1.0 - smoothstep(RF * 0.95, RF * 1.3, gr));
                    }
                    else
                    {
                        cp = p;
                        region = q_pulse(u, 0.70, 0.74, 0.88, 0.99) * (1.0 - smoothstep(6.0, 10.0, length(p)));
                    }
                    [branch] if (region > 0.002)
                    {
                        QmCtx cq = qm_ctx(cp, float2(0.0, -1.0), _T, u, energy, 6.0, seed + 7.0, v1);
                        qm_particles(m1, cq, region, 1.0, P);
                        tr_motes2(m2, v2, cp, _T, region * 0.8, w2, seed, P);
                    }
                }

                // ------------------------------------------------------------------ 8. alignment ornament around the colossus
#ifndef EV_NO_ALIGN
                [branch] if (idA > 0.002 && fo.x < 2.6)
                {
                    QmCtx co = qm_ctx(p - float2(0.0, -idH * 0.5), float2(0.0, -1.0), _T, u, energy, idH * 0.5, seed, v1);
                    qo_alignment(Q_ALIGN, co, -fo.x, idA * (1.0 - kSet), P);
                }
#endif

                // ------------------------------------------------------------------ composition
                float2 warp = 0.0;
#ifndef EV_NO_REFRACT
                [branch] if (max(colA, formD) > 0.01)
                {
                    QmCtx cw = qm_ctx(p, float2(0.0, -1.0), _T, 0.5, energy, 2.0, seed, v1);
                    // fix round: the density is > 0.01 here; the max() lets fxc drop the library's impact branch (dens < 0,
                    // contract 7f) whose early return raised X4000 "potentially uninitialized" in 5 variants (QebMatterA
                    // qmA_refract, FAMILY_EVOLUTION.md 9.2); the value passed is unchanged
                    warp = qm_refract(m1, cw, max(max(colA, formD), 0.011));
                }
#endif
                float3 mapc = (abs(warp.x) + abs(warp.y) > 1e-5) ? q_map(vuv + qm_warpVuv(warp)).rgb : base;
                {
                    float3 ds, db, dh;
                    tr_duskRamp(v1, RM, ds, db, dh);
                    mapc = qm_grade(mapc, ds, db, dh, dusk * amt * 0.92);
                }
                float fl = q_pulse(u, 0.6865, 0.688, 0.697, 0.70) * (1.0 - calm) * (1.0 - smoothstep(5.0, 10.0, gr));
                mapc = qm_flood(mapc, tr_col(RM, 0.55), fl * 0.85);
                return float4(qm_resolve(mapc, P, amt, 0.35), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
