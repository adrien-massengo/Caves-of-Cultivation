// QEB Celestial Effects v0.5.3: passive aura, play name "_QebAura" (original work of this project).
// Contract: docs/v053_elemental_animation/ART_TECH_CONTRACT.md (sections 7a, 10), family values
// docs/post_v051_training_and_shader/SHADER_CONTRACT.md 4 / 4a (row _QebAura); art target ART_DIRECTION.md E11;
// notes docs/v053_elemental_animation/FAMILY_DOMAIN.md section 5.
// Round 3 (slice review must-fix: "pulse as a crest of flame tongues, not a smooth ellipse line; rim as crawling ember
// clots / licks, not dashes; keep ground licks off non-owner creatures"):
//   variant 0  PassiveRim: sustained, follows its owner (the library anchor _Focus), radius _QF.x cells. Worn for hours,
//              so it is restrained: a broken ring of CLOTS of matter1's own body (fire: small licking flames; ice: little
//              crystal clusters; water: beads ...) standing on the radius, each waxing and waning on its own slow cycle
//              while the whole ring CRAWLS round (one turn in ~30 s); a slow drift of matter1's particles over it; a faint
//              shadow of the matter's darkest stop under the ring (no line is ever drawn); matter2 as its motes.
//   variant 1  PassivePulse: one-shot, a CREST of matter1's body runs from the owner to the radius in 0.4 s as a front of
//              tongues of uneven height licking outwards (never a smooth ring), a scorch of the shadow stop behind it,
//              particles thrown off its tips. Fix round: tongues of rising matters lick UP, lean, curl over and flicker;
//              dark matters (soul, swarm, gravity, shadow ...) get a rim light of their highlight stop.
// Other creatures: no matter is painted on or next to tile art that is not the owner's (qd_presence, 7 taps), so the aura
// never seems to burn / freeze a bystander. No white, no flash, no warp, no ground layer (the floor stays the map's).
// Reduced motion: still (no crawl, the pulse is a swell in place). Quality 0: no particles or motes.
// Budget <= 0.25 ms (contract 10); pixels beyond the radius + 1.6 cells return at once.
// COMPILE: base shader; scripts/v053/gen_variants.py writes variants/QebAura.<matter>.shader (contract 7a): TWO matter1
// call sites (one qm_body shared by the rim clots and the pulse crest, one qm_particles); matter2 painted by the family
// (no qm_accent* call: the accent flush compiles away).
Shader "Hidden/Qeb/_QebAura"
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
            #include "../domain/QebDomainMotes.cginc"

            float4 _QF;          // x radius (cells), z follows
            // fix round: matters whose body is dark OR translucent in the library (gravity void space time soul mind light
            // shadow disintegration swarm maw) are lifted on the dark Qud floor: a core of their body tone, a rim light of
            // their highlight stop and a faint halo. 0 = unchanged (fire, ice, water ... read already)
            static const float QA_LIFT[26] = { 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 1.0, 1.0, 1.0, 0.8, 1.0, 0.0, 0.0, 0.8, 1.0, 1.0,
                                               0.0, 0.8, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0, 0.0 };
            sampler2D _QAtlas;   // reserved (contract 3), not sampled

            float4 frag(v2f_img i) : SV_Target
            {
                float2 vuv = q_vuv(i.uv);
                float4 src = q_map(vuv);
                float amt = saturate(_Amt), T = _T;
                float dE = q_mapEdgeDist(vuv);
                [branch] if (amt <= 0.0 || dE < 0.0) return src;
                float asp = q_cellAspect(), px = q_px();
                float2 Pc = q_cell(vuv) - q_cell(_Focus.xy);               // the library moves the anchor with the owner
                float Rr = max(_QF.x, 0.5) + 0.5;                           // the rim, in cells (the cells' own ellipse)
                float rc = length(Pc);
                [branch] if (rc > Rr + 1.6) return src;                     // licks stand up to ~1.5 cells above the rim

                float pulse = step(0.5, Q_VARIANT);
                float2 P = float2(Pc.x, Pc.y * asp);
                float lP = length(P);
                float k = rc > 1e-4 ? lP / rc : 1.0;
                float d = (Rr - rc) * k;                                    // iso distance inside the rim (> 0 inside)
                float calm = step(0.5, Q_CALM);
                float tw = T * (1.0 - calm);
                int m1 = qm_matter1(), m2 = qm_matter2(), v1 = qm_variant1(), v2 = qm_variant2();
                float w2 = qm_weight2();
                float em = QM_ACC[clamp(m1, 0, 25)].w;
                float seed = Q_SEED;
                float energy = saturate(0.35 + 0.1 * Q_STAGE + 0.15 * Q_POWER);
                float3 rmp[3];                                              // the ramp: ONE call site (compile time)
                [loop] for (int r = 0; r < 3; r++) rmp[r] = qm_color(m1, v1, r == 0 ? 0.02 : (r == 1 ? 0.45 : 0.8));
                float3 cS = rmp[0], cB = rmp[1], cH = rmp[2];
                float3 c2 = w2 > 0.0 ? qm_color(m2, v2, 0.6) : cB;
                // bystanders: keep every layer off tile art that is not the owner's (the owner's own cell is exempt)
                float keep = 1.0 - 0.92 * qd_presence(vuv) * smoothstep(0.75, 1.15, rc);
                float an = atan2(Pc.y, Pc.x);
                QmPaint Pt = qm_zero();

                // ---------------------------------------------------------------- shape of the body (ONE qm_body call)
                float dens = 0.0, bsc = 0.25, bseed = seed;
                float2 bp = 0.0, bdir = float2(0.0, -1.0);
                float region = 0.0;
                float dlS = 1e3, shapeK = 0.0;                              // the clot / tongue outline (rim light of dark matters)
                float u = saturate(T / 0.5);
                [branch] if (pulse < 0.5)
                {   // PassiveRim: clots of matter on the radius, crawling, each with its own slow life
                    float N = max(floor(Rr * 3.8), 10.0);
                    float crawl = tw * 0.033;                               // turns of the whole ring (one per ~30 s)
                    float us = (an / Q_TAU + 0.5 + crawl) * N;
                    float js = floor(us);
                    float jn = js - N * floor(js / N);                      // slot 0..N-1, stable across the seam
                    float h1 = q_hash1(jn * 3.17 + seed * 0.013), h2 = q_hash1(jn * 7.31 + 2.1), h3 = q_hash1(jn * 1.93 + 5.7);
                    float life = 0.5 + 0.5 * sin(tw * (0.45 + 0.5 * h2) + h1 * Q_TAU);
                    float pres = lerp(smoothstep(0.15, 0.55, life), 0.75, calm) * step(0.14, h3);   // gaps: some slots stay bare
                    float ac = ((js + 0.5 + (h1 - 0.5) * 0.3) / N - 0.5 - crawl) * Q_TAU;
                    float rr0 = Rr - 0.15 - 0.3 * (h2 - 0.5);
                    float2 C = float2(cos(ac), sin(ac) * asp) * rr0;        // the clot's foot (iso)
                    float sz = (0.34 + 0.2 * h3) * lerp(0.7, 1.15, life);
                    float2 q = P - C;
                    float Hc = sz * 1.7;
                    float dl = q_sdSeg(q, float2(0.0, 0.05), float2(0.0, -Hc)) - sz * 0.62 * (1.0 - 0.5 * saturate(-q.y / Hc));
                    dens = smoothstep(0.12, -0.16, dl) * pres * 0.85;
                    dlS = dl; shapeK = pres;
                    bp = q + float2(0.0, Hc * 0.5); bsc = Hc / 3.6; bseed = seed + 11.0 + jn * 7.0;
                    region = 0.6 * qm_soft(abs(d) - 0.45, 0.4);
                    // a faint shadow of the matter under the ring (broken by the same slots: never a line)
                    qm_shadeMap(Pt, 0.18 * pres * qm_soft(length(q * float2(0.8, 1.6)) - 0.6, 0.35) * keep, cS);
                }
                else
                {   // PassivePulse: a crest of matter runs out to the radius as a front of separate TONGUES (slots on the
                    // ring, each its own height and lean), licking outwards; gaps between them; never a smooth ring
                    float g = q_easeOut(saturate(T / 0.4));
                    float fr = (Rr + 0.3) * g;                              // the front, in cells (the cells' ellipse)
                    float N = max(floor(Rr * 9.0), 24.0);
                    float us = (an / Q_TAU + 0.5) * N;
                    float js = floor(us);
                    float h1 = q_hash1(js * 5.11 + seed * 0.017), h2 = q_hash1(js * 2.39 + 9.3);
                    float ac = ((js + 0.5 + (h1 - 0.5) * 0.4) / N - 0.5) * Q_TAU;
                    float2 Bc = float2(cos(ac), sin(ac) * asp) * fr;        // the tongue's foot on the front (iso)
                    float2 nc = normalize(float2(cos(ac), sin(ac) / asp) + 1e-5);   // outward normal of the ellipse (iso)
                    float2 tc = float2(-nc.y, nc.x);
                    float fade = 1.0 - smoothstep(0.5, 1.0, u);
                    // fix round (catalogue review: "fire pulse tongues read as a ring of small triangles: give them curl and
                    // lean"): a rising matter's tongues lick UP (the ellipse normal bent towards screen-up), each leans its own
                    // way, CURLS over at the tip (the axis bends with the square of the height), flickers in height and
                    // wavers along its length; the base is broad and rounded, the tip a thin hooked point
                    float rise = QM_ACC[clamp(m1, 0, 25)].y < 0.5 ? 1.0 : 0.0;
                    float2 nu = normalize(lerp(nc, normalize(nc + float2(0.0, -1.6)), rise));
                    float2 tu = float2(-nu.y, nu.x);
                    float flick = lerp(1.0, 0.82 + 0.18 * sin(tw * (11.0 + 5.0 * h2) + h1 * 9.0), 1.0 - calm);
                    float Ht = (0.5 + 1.0 * h1 * h1) * lerp(0.7, 1.0, saturate(Rr / 5.0)) * lerp(1.0, 0.55, u) * step(0.2, h2) * flick;
                    float2 q = P - Bc;
                    float al = dot(q, nu);
                    float hn = saturate(al / max(Ht, 0.1));
                    float lean = 0.55 * (h2 - 0.5) + 0.2 * (h1 - 0.5);
                    float curl = (h1 > 0.5 ? 1.0 : -1.0) * (0.25 + 0.35 * h2) * Ht;
                    float ax = dot(q, tu) - lean * al - curl * hn * hn * hn - 0.06 * sin(al * 9.0 - tw * 8.0 + h1 * 6.0) * hn * (1.0 - calm);
                    float dl = q_sdSeg(float2(ax, al), float2(0.0, -0.1), float2(0.0, Ht)) - 0.3 * (1.0 - 0.8 * hn) * (1.0 - 0.3 * hn);
                    float swell = qm_bell(u, 0.0, 1.0) * qm_soft(abs(d) - 0.3, 0.4);   // reduced motion: no travel
                    dens = lerp(smoothstep(0.1, -0.14, dl) * fade * step(0.08, g), swell * 0.7, calm);
                    dlS = lerp(dl, 1e3, calm); shapeK = fade * step(0.08, g);
                    bsc = max(Ht, 0.3) / 3.6;
                    bp = q - nu * (Ht * 0.5); bdir = nu;
                    bseed = seed + 41.0 + js * 3.0;
                    float x = length(P) - (Rr + 0.3) * g * k;               // > 0 ahead of the front
                    region = (smoothstep(-0.6, 0.0, x) * (1.0 - smoothstep(0.2, 1.2, x)) + 0.2 * smoothstep(-1.5, -0.2, x) * step(x, 0.0)) * fade;
                    // behind the front: the floor scorched by the matter's shadow, broken by noise, fading
                    float sc = smoothstep(-1.1, -0.15, x) * (1.0 - step(-0.05, x)) * smoothstep(0.4, 0.65, qn_fbm(P * 0.6 + seed * 0.02));
                    qm_shadeMap(Pt, 0.28 * sc * fade * (1.0 - calm) * keep, cS);
                }
                dens *= keep;
                [branch] if (dens > 0.01)
                {
                    QmCtx cb = qm_ctx(bp, bdir, tw, 0.5, energy, bsc, bseed, v1);
                    qm_body(m1, cb, dens, 1.0, Pt);
                }
                // fix round (catalogue review: "dark matters faint: soul, swarm, gravity, shadow"): a matter whose body is dark
                // gets a RIM LIGHT of its own highlight stop round every clot / tongue and a faint halo of it, so it reads on
                // the dark Qud floor; bright matters are unchanged
                float darkK = max(1.0 - smoothstep(0.24, 0.5, qd_lum(cB)), QA_LIFT[clamp(m1, 0, 25)]);
                [branch] if (darkK > 0.01 && dlS < 0.5)
                {
                    float sk = darkK * shapeK * keep;
                    // broken by noise so the lift never traces one clean family silhouette (the matter's own body leads)
                    float brk = smoothstep(0.38, 0.62, qn_fbm(P * 2.6 + seed * 0.03 + float2(0.0, -0.2) * tw));
                    qm_over(Pt, lerp(cB, cH, 0.35), sk * 0.2 * brk * qm_fill(dlS + 0.02));
                    qm_over(Pt, cH, sk * 0.6 * brk * q_strokeA(dlS + 0.01, max(0.03, 0.8 * px)));
                    qm_emit(Pt, cH, sk * (0.12 * qm_soft(dlS - 0.1, 0.3) + 0.25 * q_strokeA(dlS + 0.01, max(0.03, 0.8 * px))));
                }

                // ---------------------------------------------------------------- particles over the ring / thrown by the crest
                region *= keep * (1.0 + 0.6 * darkK);
                QmCtx cp = qm_ctx(P, float2(0.0, -1.0), tw * 0.6, 0.5, energy, max(Rr * k * 0.5, 0.6), seed + 7.0, v1);
                qm_particles(m1, cp, region, 1.0, Pt);
                qd_motes2(m2, c2, cp.p, tw * 0.6, seed + 29.0, region * 0.6, w2, Pt);

                return float4(qm_resolve(src.rgb, Pt, amt, 0.6), src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
