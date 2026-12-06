// _QebEvolve: evolution effect for stages 1-4, "Heavenly Tribulation" (v0.5.3, original work of this project; the v0.5.2
// picture is backed up in <private build cache>). Played by the director for 6.2 s.
// The heavens test the creature and it comes out of the trial changed, all of it painted in the MATTER of the new form
// (matter1 = _QR.x; this file is the base of the per-matter variants, contract 7a):
//   gathering  0-0.26   the land dims; a dark tribulation cloud gathers above the creature and turns around an eye
//                       (E0 cloud ramp pulled to the matter), lit from below by the matter; matter drifts in on spirals
//   strikes    0.27-0.57  2 + stage strikes land EXACTLY on the creature's cell: a matter-coloured leader (1-3 frames)
//                       then a pillar of the matter itself (flame pillar, ice lance, water spout, stone column, void tear
//                       ...) that follows the leader's path; the matter's own impact at the cell; residue spreads
//   absorption 0.58-0.77  matter spirals into the creature; the NEW FORM (_Form) rises as a colossus made of the matter,
//                       revealed from the feet up, its own tile detail burning in it
//   emergence  0.79-0.82  impact window: a local flood (1-2 frames, darkening only under the flash limiter), a dark
//                       beat, then a shockwave of matter crosses the ground and the matter bursts at the cell
//   aftermath  0.84-1   the cloud tears open from the eye and dissolves, the colossus condenses into the creature, the
//                       residue erodes; the lineage motif is the separate _QebMotif layer (class 4, FAMILY_EVOLUTION.md)
// Stage 1 -> 4: cloud radius 4.6 -> 8.8 cells, 3 -> 6 strikes, wider pillars, more residue, colossus 3.4 -> 6.1 cells (round 4).
//   _QA stage, power, seed, quality   _QB reduced motion, readability, flash limit   _QC.z alignment
//   _QE affinity, spin   _QR/_QO recipe (matter, variant, motif)   _Form new tile   (_C1.._C3 only a tint hint, unused)
Shader "Hidden/Qeb/_QebEvolve"
{
    Properties
    {
        _MainTex ("Screen", 2D) = "white" {}
        _Form ("New form tile", 2D) = "black" {}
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
            #include "QebEvolveTribulation.cginc"


            float4 frag(v2f_img i) : SV_Target
            {
                float2 vuv = q_vuv(i.uv);
                float3 base = q_map(vuv).rgb;
                float u = saturate(_Prog);
                float amt = saturate(_Amt);
                [branch] if (amt <= 0.0 || u >= 0.999) return float4(base, 1.0);

                // ------------------------------------------------------------------ identity
                float S = clamp(floor(Q_STAGE + 0.5), 1.0, 4.0), sg = S - 1.0;
                float calm = step(0.5, Q_CALM);
                float seed = Q_SEED, sd = frac(seed * 0.0137) * 61.0;
                float spin = _QE.y < 0.0 ? -1.0 : 1.0;
                int m1 = qm_matter1(), m2 = qm_matter2(), v1 = qm_variant1(), v2 = qm_variant2();
                float w2 = qm_weight2();
                float darkM = (m1 == QM_VOID || m1 == QM_SHADOW || m1 == QM_GRAVITY || m1 == QM_MAW || v1 == QV_DEMONIC) ? 1.0 : 0.0;
                float energy = lerp(0.6, 1.0, sg / 3.0);
                TrRamp RM = tr_ramp(m1, v1);
                float dur = _T / max(u, 1e-3);

                // ------------------------------------------------------------------ space (iso units, y down)
                float2 p = q_iso(vuv, q_cell(_Focus.xy));
                float2 g = float2(p.x, p.y / TR_GF);
                float gr = length(g);
                float R = 4.6 + 1.4 * sg;                                    // cloud radius
                float topIso = _Focus.y / (_CellMap.z * _Aspect);             // room above the creature (iso)
                float H = clamp(4.2 + 0.9 * sg, 2.6, max(topIso - R * TR_SF * 0.7, 2.6));
                float2 C = float2(0.0, -H);
                float reach = max(R * 1.35, 3.0 + 1.2 * R);
                float far = length(float2(p.x, p.y + clamp(-p.y, 0.0, H)));
                [branch] if (far > reach * 1.25) return float4(base, 1.0);

                QmPaint P = qm_zero();
                float tq = q_time();

                // ------------------------------------------------------------------ strikes (timing and geometry only)
                // n = 2 + stage strikes between 0.27 and 0.57; the last is the heaviest. Reduced motion: one slow strike.
                float n = 2.0 + S;
                float colD = 0.0;            // pillar density (max over strikes)
                float colK = 0.0;            // strength of the strike whose pillar wins here
                float colX = 0.0;            // its leader's x at this height
                float colW = 0.0;            // its half width at this height
                float colG = 0.0;            // its reveal x bounds gate
                float lead = 0.0, leadSeed = 0.0, leadTx = 0.0;
                float impAge = -1.0, impK = 0.0, flash = 0.0;
                float landed = 0.0;
                float hcol = saturate(-p.y / H);
                float PW = 0.85 + 0.18 * sg;
                [loop] for (int j = 0; j < 6; j++)
                {
                    if ((float)j >= n) break;
                    float last = step(n - 1.5, (float)j);
                    float tu = lerp(0.27 + 0.30 * (j + 0.5) / n, 0.50, calm);
                    if (calm > 0.5 && last < 0.5) continue;
                    float dt = (u - tu) * dur;
                    float sj = sd + j * 7.13;
                    float Tx = (q_hash1(sj) - 0.5) * 0.9 * R * 0.18;
                    float k = lerp(0.8, 1.2, last);
                    // the leader: 0.07 s before landing until 0.05 s after (calm: a slow fade)
                    float lk = lerp(step(-0.07, dt) * (1.0 - smoothstep(0.03, 0.07, dt)), q_pulse(dt, -0.5, -0.2, 0.2, 0.6) * 0.6, calm);
                    if (lk > lead) { lead = lk; leadSeed = sj; leadTx = Tx; }
                    // the pillar: grows down the leader in 0.05 s, burns 0.35 s (last 0.55 s), thins and goes
                    float life = lerp(0.35, 0.55, last);
                    float down = lerp(saturate((dt + 0.02) / 0.06), 1.0, calm);
                    float pk = lerp(step(0.0, dt + 0.02) * (1.0 - smoothstep(life * 0.5, life, dt)), q_pulse(dt, -0.4, 0.0, 0.5, 1.2), calm);
                    [branch] if (pk > 0.002)
                    {
                        float xc = tr_pathX(hcol, Tx, sj, 0.10 * H, 0.6, 3.0 + 0.45 * H);
                        float wdt = PW * k * (0.50 + 0.30 * (1.0 - hcol) + 0.45 * pow(1.0 - hcol, 6.0)) * (0.70 + 0.30 * saturate(1.0 - dt / life)) * lerp(1.0, 0.6, calm);
                        float reveal = smoothstep(1.0 - down - 0.05, 1.0 - down + 0.05, 1.0 - hcol);   // from the cloud down
                        float gate = reveal * saturate((0.55 - p.y) / 0.25) * step(-H - 0.3, p.y);
                        float dcol = saturate(0.5 + (wdt - abs(p.x - xc)) / max(0.35 * wdt, q_px())) * gate * pk;
                        if (dcol > colD || (colD <= 0.0 && abs(p.x - xc) < 3.0 * wdt + 0.4 && gate > 0.5)) { colD = dcol; colK = k * pk; colX = xc; colW = wdt; colG = gate; }
                    }
                    float land = step(0.0, dt);
                    landed += land;
                    if (land > 0.5) { impAge = dt; impK = k; }
                    flash = max(flash, land * exp(-max(dt, 0.0) / 0.08) * k * (1.0 - calm));
                }
                float flashG = q_flash(flash);

                // ------------------------------------------------------------------ 1. dusk: the land under the weather (round 3)
                // the map's own luminance is graded into the storm's dusk (composition, below) inside an organic outline (the
                // union of the ground round the creature and the cloud's footprint, edged like a cloud shadow); a light extra
                // shade deepens it towards the creature
                float duskT = smoothstep(0.0, 0.2, u) * (1.0 - smoothstep(0.84, 0.97, u));
                float Rg = 3.2 + 1.0 * sg + 0.5 * smoothstep(0.05, 0.3, u);
                float duskD = tr_duskD(p, C, Rg, R * 0.95 * smoothstep(0.02, 0.2, u), tq, sd);
                float dusk = tr_duskA(duskD, duskT);
                qm_shadeMap(P, dusk * (0.20 + 0.06 * sg + 0.12 * darkM) * (0.6 + 0.4 * saturate(-duskD / 2.5)), lerp(float3(0.10, 0.09, 0.14), RM.s, 0.5));
                // dark beat (contract 2.11) after the emergence flood
                float beat = q_pulse(u, 0.803, 0.807, 0.817, 0.826) * (1.0 - smoothstep(4.0, 7.0, gr)) * (1.0 - calm);
                qm_shadeMap(P, beat * 0.55, tr_col(RM, 0.0) * 0.6);

                float shockU = tr_ph(0.79, 0.93, u);
                float shockR = lerp(0.6, 3.6 + 1.3 * sg, lerp(q_easeOut(shockU), shockU, calm));
#ifndef EV_NO_GROUND
                // ------------------------------------------------------------------ 2. residue on the ground
                float resR = (0.7 + 0.42 * landed * (0.8 + 0.2 * sg)) * step(0.5, landed);
                resR = max(resR, step(0.79, u) * shockR * 0.85);
                float resA = (1.0 - smoothstep(0.88, 0.995, u));
                {
                    float inside = saturate(0.5 + (resR - gr) / 0.6) * resA;
                    [branch] if (inside > 0.002)
                    {
                        // round 4: energy is a CONSTANT here. A stage-dependent energy makes the fire ground's cluster
                        // loop count dynamic, which ps_4_0 (Unity's D3D11 compile of target 3.5) rejects with X4007
                        // "array index out of bounds" (FAMILY_EVOLUTION.md 9.2); the stage scales the residue by resR
                        QmCtx cg = qm_ctx(g, float2(0.0, -1.0), _T, saturate(u * 1.2), 1.0, max(resR, 0.8), seed, v1);
                        qm_ground(m1, cg, inside, 1.0, P);
                    }
                }
#endif
                // ------------------------------------------------------------------ 2b. stage 4 only: the ground breaks (round 3)
                // radial cracks run out from the cell with the later strikes, a ring crack opens under the last one, the
                // matter's light wells up in the seams; at the emergence the ring erupts as a broken wall of the matter
                float wallD = 0.0; float2 wallP = 0.0; float wallS = 1.0;
                [branch] if (S > 3.5)
                {
                    float Rk = 3.1;
                    float fadeK = 1.0 - smoothstep(0.90, 0.99, u);
                    float lenF = lerp(q_easeOut(tr_ph(0.33, 0.55, u)), tr_ph(0.3, 0.6, u), calm);
                    float ringA = lerp(tr_ph(0.535, 0.575, u), tr_ph(0.5, 0.65, u), calm);
                    float glowK = (0.30 + 0.70 * flashG + 0.55 * q_pulse(u, 0.775, 0.79, 0.84, 0.92)) * fadeK;
                    tr_cracks(g, Rk, lenF * fadeK, ringA * fadeK, glowK, sd, darkM, RM, P);
                    float er = q_pulse(u, 0.785, 0.80, 0.85, 0.93) * lerp(1.0, 0.5, calm);
                    [branch] if (er > 0.002 && abs(p.x) < Rk * 1.12 && p.y > -Rk * TR_GF - 3.2 && p.y < Rk * TR_GF + 0.4)
                    {
                        float xr = p.x / Rk;
                        float yR = Rk * TR_GF * sqrt(saturate(1.0 - xr * xr));
                        float nW = qn_fbm(float2(p.x * 0.42 + sd * 0.013, floor(tq * 12.0) * 0.021 * (1.0 - calm)));
                        float hW = (0.7 + 1.1 * nW) * er;
                        float hBk = hW * 1.35, hFr = min(hW, max(yR - 0.6, 0.0));
                        float xs = saturate((Rk * 1.04 - abs(p.x)) / 0.25);
                        float dB = saturate((p.y + yR + hBk) / 0.35) * saturate((-yR + 0.12 - p.y) / 0.15) * xs;
                        float dF = saturate((p.y - yR + hFr) / 0.35) * saturate((yR + 0.12 - p.y) / 0.15) * xs * step(0.05, hFr);
                        wallD = max(dB, dF) * (0.55 + 0.45 * nW);
                        float yb = dF > dB ? yR : -yR, hh = dF > dB ? hFr : hBk;
                        wallP = p - float2(0.0, yb - 0.5 * max(hh, 0.3)); wallS = max(hh, 0.3) * 0.25;
                    }
                }
                // the matter's light pooled on the ground under the strikes
                qm_emit(P, tr_col(RM, 0.7), tr_gauss(gr / (0.9 + 0.3 * sg)) * (0.12 * step(0.27, u) * (1.0 - smoothstep(0.6, 0.8, u)) + 0.5 * flashG) * (1.0 - 0.6 * darkM));

                // ------------------------------------------------------------------ 3. the tribulation cloud
                float cloudAmt = smoothstep(0.03, 0.24, u) * (1.0 - smoothstep(0.86, 0.97, u));
                float eyeR = lerp(0.55, 0.15, smoothstep(0.03, 0.26, u));
                eyeR = lerp(eyeR, 0.34, smoothstep(0.58, 0.70, u));             // the colossus pushes it open
                eyeR = lerp(eyeR, 1.45, q_easeInOut(tr_ph(0.82, 0.96, u)));       // the weather clears from the eye
                float strikeLit = max(flashG, 0.25 * smoothstep(0.08, 0.24, u) + 0.25 * smoothstep(0.24, 0.3, u) * (1.0 - smoothstep(0.56, 0.62, u)) - 0.3 * smoothstep(0.62, 0.8, u));
                TrSky sky = tr_sky(p, C, R, eyeR, cloudAmt, _T, spin, seed, v1, strikeLit, darkM, RM, P);

#ifndef EV_NO_RIM
                // ------------------------------------------------------------------ 4. the emergence shockwave: a rim of matter crossing the ground
                {
                    // round 4: full weight, the wall of matter breaks up arc by arc (no pale secondary band while it fades)
                    float wR = smoothstep(0.785, 0.795, u) * step(u, 0.93) * tr_ringKeep(atan2(g.y, g.x), tr_ph(0.835, 0.925, u), sd);
                    float dR = (shockR - gr) * TR_GF;
                    [branch] if (wR > 0.002 && abs(dR) < 2.5)
                    {
                        QmCtx cr = qm_ctx(g, float2(0.0, -1.0), _T, u, energy, shockR, seed + 3.0, v1);
                        qm_rim(m1, cr, dR, wR, P);
                    }
                }
#endif
                // ------------------------------------------------------------------ 5. the new form: a colossus of the matter
                float idA = smoothstep(0.60, 0.65, u) * (1.0 - smoothstep(lerp(0.93, 0.91, calm), lerp(0.965, 0.975, calm), u));
                float kSet = q_easeInOut(tr_ph(0.86, 0.95, u)) * (1.0 - calm);
                float idH = min(3.4 + 0.9 * sg, max(topIso - 1.0, 2.0)) * lerp(1.0, 0.3, kSet);   // round 4: 2.8 -> 3.4 (+0.9 / stage)
                float4 fo = float4(1e3, 0.0, 0.0, 0.0);
                float formD = 0.0;
                float2 foot = float2(0.0, 0.35);
                [branch] if (idA > 0.002 && abs(p.x) < idH && p.y < 0.8 && p.y > -idH * 1.3)
                {
                    float rise = (1.0 - q_easeOut(tr_ph(0.60, 0.70, u))) * 0.5 * (1.0 - calm);
                    foot = float2(0.0, 0.35 + rise - 0.1 * kSet);
                    float2 fh;
                    fo = tr_colossus(p, foot, idH, tq, sd, fh);
                    float rev = lerp(q_easeOut(tr_ph(0.60, 0.72, u)) * 1.25, 1.2, calm);
                    float shown = smoothstep(rev, rev - 0.12, 1.0 - fo.w) * idA;
                    formD = tr_paintForm(fo, fh, shown, tq, sd, RM, P);
                }

                // ------------------------------------------------------------------ 5b. the ROUTE as a shape (fix round)
                // catalogue review: "the holy and demonic routes differ mostly by hue at stage 2". From stage 1 on, the
                // route now builds its own structure of matter1 round the creature while the new form rises:
                //   HOLY     a lotus of 8 matter petals opens on the ground round the creature (as the stage-5 holy
                //            formation, smaller), their tips lifting; they fold back into the ground after the emergence
                //   DEMONIC  7 hooked thorns of the matter burst from the ground on a ring and curl INWARD over the
                //            creature like a closing claw (black body, the matter's hot inner edge), then crumble
                // Both are claimants of the ONE body call (no new qm_* call site); the family paints the silhouette.
                float routeD = 0.0; float2 routeP = 0.0; float routeS = 1.0;
                {
                    float al = Q_ALIGN;
                    float holyE = step(0.5, al) * step(al, 1.5), demE = step(1.5, al);
                    float Rr = 1.55 + 0.45 * sg;
                    float openR = lerp(q_easeOut(tr_ph(0.55, 0.66, u)), tr_ph(0.5, 0.66, u), calm) * (1.0 - q_easeInOut(tr_ph(0.88, 0.97, u)));
                    float reachR = Rr + 1.6 + 0.6 * sg;
                    [branch] if (holyE > 0.5 && openR > 0.002 && length(float2(p.x, p.y / TR_GF)) < reachR * 1.15 && p.y > -reachR)
                    {
                        float L0 = 1.05 + 0.35 * sg;
                        [loop] for (int e = 0; e < 8; e++)
                        {
                            float a = (e + 0.5) / 8.0 * Q_TAU + 0.05 * sin(tq * 0.8 + e) * (1.0 - calm);
                            float2 dirG = float2(cos(a), sin(a));
                            float L = L0 * (0.55 + 0.45 * openR) * (0.88 + 0.12 * q_hash1(e + sd));
                            float tilt = lerp(0.15, 0.62, openR);
                            float2 b0 = float2(dirG.x, dirG.y * TR_GF) * Rr * 0.72;
                            float2 tip = b0 + float2(dirG.x, dirG.y * TR_GF) * L * (1.0 - 0.5 * tilt) + float2(0.0, -L * tilt);
                            float2 ax = tip - b0; float aL = max(length(ax), 1e-3); ax /= aL;
                            float2 q = p - (b0 + tip) * 0.5;
                            float2 ql = float2(dot(q, ax), dot(q, float2(-ax.y, ax.x)));
                            float dv = qm_sdVesica(ql, 0.5 * aL, 0.21 * aL);
                            float dp = saturate(0.5 - dv / 0.10) * openR;
                            // the petal is painted: dark seat, a two-tone body (deeper at the base), a lit rim and a
                            // vein of the matter's light along its middle
                            qm_underStroke(P, dv, 0.05, 0.5 * openR, RM.s * 0.4);
                            float along = saturate(ql.x / aL + 0.5);
                            qm_over(P, tr_col(RM, lerp(0.40, 0.78, along)), saturate(0.5 - dv / q_px()) * openR * 0.92);
                            qm_emit(P, tr_col(RM, 0.90), q_strokeA(dv + 0.035, qm_w(0.025)) * openR * 0.55 * along);
                            qm_emit(P, tr_col(RM, 0.86), q_strokeA(ql.y, qm_w(0.022)) * step(dv, 0.0) * openR * 0.35 * along);
                            if (dp > routeD) { routeD = dp; routeP = ql; routeS = aL * 0.3; }
                        }
                    }
                    [branch] if (demE > 0.5 && openR > 0.002 && abs(p.x) < reachR * 1.1 && p.y < Rr * TR_GF + 0.5 && p.y > -(Rr * TR_GF + 2.2 + 0.6 * sg))
                    {
                        float jerk = floor(tq * 7.5) * (1.0 - calm);                // demonic motion: jerks
                        [loop] for (int e = 0; e < 7; e++)
                        {
                            float a = (e + 0.25) / 7.0 * Q_TAU;
                            float2 b0 = float2(cos(a), sin(a) * TR_GF) * Rr;
                            float hT = (1.25 + 0.45 * sg) * (0.75 + 0.25 * q_hash1(e * 3.1 + sd)) * saturate(openR * 1.3 - 0.06 * q_hash1(e + jerk));
                            float s0 = saturate((b0.y - p.y) / max(hT, 0.05));
                            float xc = b0.x * (1.0 - 0.55 * s0 * s0) + 0.04 * sin(e * 5.0 + s0 * 6.0);
                            float wT = (0.20 + 0.04 * sg) * pow(1.0 - s0, 0.85) + 0.012;
                            float dT = max(abs(p.x - xc) - wT, max(p.y - b0.y - 0.05, b0.y - hT - p.y));
                            qm_underStroke(P, dT, 0.06, 0.6 * openR, RM.s * 0.25);
                            float fillT = saturate(0.5 - dT / q_px()) * openR;
                            qm_over(P, tr_col(RM, 0.04 + 0.10 * s0), fillT * 0.96);
                            // the hot inner edge (towards the creature) and a burning tip
                            float inner = step(0.0, (xc - p.x) * sign(b0.x));
                            qm_emit(P, tr_col(RM, 0.86), q_strokeA(dT + 0.03, qm_w(0.022)) * inner * openR * 0.7);
                            qm_emit(P, tr_col(RM, 0.95), saturate(0.5 - dT / q_px()) * smoothstep(0.75, 1.0, s0) * openR * 0.6);
                            float dp = saturate(0.5 - dT / 0.10) * openR * 0.8;
                            if (dp > routeD) { routeD = dp; routeP = p - float2(xc, b0.y - 0.5 * hT); routeS = max(hT, 0.4) * 0.25; }
                        }
                    }
                }

                // ------------------------------------------------------------------ 6. leader and pillar
#ifndef EV_NO_LEADER
                [branch] if (lead > 0.002)
                    tr_leader(p, C + float2(leadTx, sky.eyeD * 0.0 + 0.2), leadSeed, lead * (1.0 - 0.3 * calm), 0.115 + 0.02 * sg, 0.8, RM, P);   // round 5: thicker leaders at stages 1-2 (0.08 + 0.025 sg)
#endif
                // the strike column itself (family-painted in matter1's ramp; the library's body is laid over it)
                [branch] if (colK > 0.002)
                    colD = tr_column(p.x - colX, p.y, colW, colK * colG * (1.0 - 0.3 * calm) * (1.0 - 0.8 * sky.cover * smoothstep(0.7, 1.0, hcol)), tq, sd, darkM, tr_flowDir(m1), RM, P);
#ifndef EV_NO_BODY
                {
                    // ONE body call: the densest claimant of this pixel (strike column, colossus, the stage-4 ring wall or,
                    // fix round, the route's petals / thorns)
                    float useForm = step(colD, formD) * step(wallD, formD) * step(routeD, formD);
                    float useRoute = (1.0 - useForm) * step(colD, routeD) * step(wallD, routeD);
                    float useWall = (1.0 - useForm) * (1.0 - useRoute) * step(colD, wallD);
                    float dens = max(max(colD, formD), max(wallD, routeD));
                    [branch] if (dens > 0.004)
                    {
                        float2 cp; float sc; float age;
                        if (useForm > 0.5) { cp = p - (foot + float2(0.0, -idH * 0.5)); sc = idH * 0.22; age = tr_ph(0.6, 0.95, u); }
                        else if (useRoute > 0.5) { cp = routeP; sc = routeS; age = tr_ph(0.55, 0.97, u); }
                        else if (useWall > 0.5) { cp = wallP; sc = wallS; age = tr_ph(0.78, 0.95, u); }
                        else { cp = p - float2(colX, -H * 0.5); sc = H * 0.25; age = 0.3; }
                        QmCtx cb = qm_ctx(cp, float2(0.0, -1.0), _T, age, energy, sc, seed + 11.0 * useForm + 23.0 * useWall + 31.0 * useRoute, v1);
                        qm_body(m1, cb, dens, 1.0, P);
                    }
                }
#endif

#ifndef EV_NO_IMPACT
                // ------------------------------------------------------------------ 7. the matter's impact at the cell
                {
                    float bigAge = (u - 0.79) * dur;
                    float useBig = step(0.0, bigAge);
                    float age = useBig > 0.5 ? bigAge : impAge;
                    float L = useBig > 0.5 ? 1.5 : 1.0;
                    float sc = useBig > 0.5 ? 1.8 + 0.5 * sg : (0.9 + 0.25 * sg) * impK;
                    [branch] if (age >= 0.0 && age < L && length(p) < sc * 3.0 + 1.0)
                    {
                        QmCtx ci = qm_ctx(p, float2(0.0, -1.0), age, age / L, energy, sc, seed + 5.0, v1);
                        qm_impact(m1, ci, tr_impW(m1), P);                  // round 7: nature at 0.998 (library bloom box, 9.2)
                    }
                }

#endif
#ifndef EV_NO_PART
                // ------------------------------------------------------------------ 8. particles of the matter (and matter2)
                {
                    float gath = q_pulse(u, 0.02, 0.10, 0.40, 0.48) + q_pulse(u, 0.57, 0.62, 0.74, 0.79);
                    float swirl = step(u, 0.5) + step(0.55, u) * step(u, 0.8);
                    float2 cp = g;
                    float region;
                    if (swirl > 0.5)
                    {
                        // a lattice that turns and contracts towards the creature: matter drifts in on log spirals
                        float ph = frac(tq * 0.35);
                        float a = spin * (0.9 * log(gr + 0.3) + tq * 0.5);
                        cp = q_rot(g, a) * (1.0 + 0.6 * ph * 0.0);
                        float band = smoothstep(0.8, 1.8, gr) * (1.0 - smoothstep(2.2 + 1.0 * sg, 3.8 + 1.5 * sg, gr));
                        region = gath * band * 0.75;
                    }
                    else
                    {
                        // aftermath: the residue throws up its particles; under the clearing cloud matter falls
                        float after = q_pulse(u, 0.80, 0.84, 0.90, 0.99);
                        region = after * (1.0 - smoothstep(1.5 + 0.8 * sg, 3.5 + 1.2 * sg, gr));
                        region = max(region, 0.6 * smoothstep(0.27, 0.31, u) * (1.0 - smoothstep(0.55, 0.6, u)) * saturate(sky.cover * 2.0 + 0.5) * step(sky.sr, 1.0) * step(p.y, -0.5));
                        cp = p;
                    }
                    [branch] if (region > 0.002)
                    {
                        QmCtx cq = qm_ctx(cp, float2(0.0, -1.0), _T, u, energy, 3.0 + sg, seed + 7.0, v1);
                        qm_particles(m1, cq, region, 1.0, P);
                        tr_motes2(m2, v2, cp, _T, region * 0.8, w2, seed, P);
                    }
                }

#endif
#ifndef EV_NO_ALIGN
                // ------------------------------------------------------------------ 9. alignment ornament around the colossus
                [branch] if (idA > 0.002 && fo.x < 2.6)
                {
                    QmCtx co = qm_ctx(p - float2(0.0, -idH * 0.5), float2(0.0, -1.0), _T, u, energy, idH * 0.5, seed, v1);
                    qo_alignment(Q_ALIGN, co, -fo.x, idA * (1.0 - kSet), P);
                }

#endif
                // ------------------------------------------------------------------ composition
                // refraction of the map by the pillar / colossus matter (heat shimmer, lensing ...; off in calm / quality 0)
#ifndef EV_NO_REFRACT
                float2 warp = 0.0;
                [branch] if (max(max(colD, formD), max(wallD, routeD)) > 0.01)
                {
                    QmCtx cw = qm_ctx(p, float2(0.0, -1.0), _T, 0.5, energy, 1.0, seed, v1);
                    warp = qm_refract(m1, cw, max(max(colD, formD), max(wallD, routeD)));
                }
#endif
#ifdef EV_NO_REFRACT
                float2 warp = 0.0;
#endif
                float3 mapc = (abs(warp.x) + abs(warp.y) > 1e-5) ? q_map(vuv + qm_warpVuv(warp)).rgb : base;
                // the dusk: the map's luminance graded through the storm's dark ramp (replaces the ground's own hue; tiles
                // keep their value structure); amount through _Amt like the paint
                {
                    float3 ds, db, dh;
                    tr_duskRamp(v1, RM, ds, db, dh);
                    mapc = qm_grade(mapc, ds, db, dh, dusk * amt * 0.92);
                }
                // the emergence flood: 1-2 frames, local, darkening only under the flash limiter (qm_flood)
                float fl = q_pulse(u, 0.789, 0.791, 0.800, 0.804) * (1.0 - calm) * (1.0 - smoothstep(2.5 + sg, 4.5 + 1.5 * sg, gr));
                mapc = qm_flood(mapc, tr_col(RM, 0.55), fl * 0.8);
                float3 col = qm_resolve(mapc, P, amt, 0.35);
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
