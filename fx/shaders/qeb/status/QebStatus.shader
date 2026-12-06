// QEB Celestial Effects v0.5.3: status indicator, play name "_QebStatus" (original work of this project).
// Contract: docs/v053_elemental_animation/INTEGRATION.md section 5 ("_QebStatus" proposal, values kept unchanged);
// art target ART_DIRECTION.md E10; notes docs/v053_elemental_animation/FAMILY_DOMAIN.md section 4.
// Sustained, one per marked creature (at most 6), follows it (the library moves _Focus to the creature every frame).
// Restraint: readable on a 16 x 24 tile WITHOUT hiding it, many may coexist, never a fill over the creature.
//   _QG   x style (StStyle): 1 rim, 2 aura, 3 motes, 4 glyph, 5 ground, 6 tether
//         y marked statuses on the creature (>= 1)   z 1 on the player   w 1 the creature hunts the player
//   _QR   x matter1 (StM1; 0 = neutral)              _QO   z importance (0.6)
// Every style is painted in the status matter's own ramp and particle species (QebMatter.cginc accent table: ember,
// shard, droplet, gust, grit, spark, dark mote, star, tick, wisp, bubble, leaf, cube, splinter, mite, coin, chevron),
// with a dark under-stroke so it reads on any ground; no white, no flash.
//   1 rim     features in the matter's silhouette on a squircle hugging the tile (fix round: flame tongues, a vine with
//             leaves, a thread of beads, frost spikes, a zigzag, wisps; other species: tapered strands with a head)
//   2 aura    3-4 particles of the matter's species living inside the cell (rising, falling or swirling as the matter does)
//   3 motes   2-4 small bodies of the matter orbiting the tile at 0.5 rev/s with tapered trails
//   4 glyph   one brush-script character floating above the tile on a soft round shadow (no box), bobbing 1 px at 0.5 Hz
//   5 ground  a small breathing patch of the matter under the creature's feet, specks of its species in it (burning
//             matter: a char bed, glowing embers, low flame tongues), particles of it rising from it
//   6 tether  a twisted rope of two strands of matter towards its (unseen) source, beads flowing in
// Hostile (w): the under-stroke turns crimson-black and a small chevron points down at the creature.
// Reduced motion: everything still (no crawl, bob or flow). Quality 0: styles 1, 4, 5 only (others draw the rim).
// NOT a variant shader (no QEB_VARIANTS marker): accents only. COMPILE-LEAN by construction (round 2, measured
// 100 s -> see FAMILY_DOMAIN.md section 8): every style only computes GEOMETRY (a line, one particle, a glyph, a patch);
// the painting below is shared, with ONE call of the species table and ONE call site of the matter's ramp (in a loop).
Shader "Hidden/Qeb/_QebStatus"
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
            #define QEB_ONLY_MATTER -1
            #include "../../QebFx.cginc"
            #include "../look/QebLook.cginc"
            #include "../look/QebMatter.cginc"
            #include "../domain/QebDomainMotes.cginc"

            float4 _QG;
            sampler2D _QAtlas;   // reserved (contract 3), not sampled

            float4 frag(v2f_img i) : SV_Target
            {
                float2 vuv = q_vuv(i.uv);
                float4 src = q_map(vuv);
                float env = saturate(_Amt);
                [branch] if (env <= 0.0) return src;
                float2 C = floor(q_cell(_Focus.xy) + 0.5);
                float2 p = q_iso(vuv, C);                                   // iso from the creature's cell centre (y down)
                float asp = q_cellAspect(), px = q_px();
                int style = (int)floor(_QG.x + 0.5);
                if (Q_QUALITY < 0.5 && (style == 2 || style == 3 || style == 6)) style = 1;
                float reach = style == 6 ? 2.3 : 1.45;
                [branch] if (style < 1 || style > 6 || dot(p, p) > reach * reach) return src;

                int m = (int)floor(_QR.x + 0.5);
                m = (m <= 0 || m >= QM_COUNT) ? 0 : m;
                int v = qm_variant1();
                float4 A = QM_ACC[m];
                int sp = (int)A.x, mo = (int)A.y;
                float em = A.w;
                float t = q_time();                                         // frozen in reduced motion
                float calm = step(0.5, Q_CALM);
                float hostile = step(0.5, _QG.w), player = step(0.5, _QG.z);
                float cnt = clamp(_QG.y, 1.0, 4.0);
                float seed = Q_SEED;
                // the matter's ramp: ONE call site (a [loop] keeps the compiler from inlining the ramp table thrice)
                float3 rc[3];
                [loop] for (int r = 0; r < 3; r++) rc[r] = qm_color(m, v, r == 0 ? 0.02 : (r == 1 ? 0.5 : 0.8));
                float3 dark = lerp(rc[0], float3(0.16, 0.02, 0.03), 0.7 * hostile), cB = rc[1], cH = rc[2];
                float k0 = lerp(1.0, 0.8, player);                          // the player's own marks are a little quieter
                float2 hb = float2(0.5, 0.5 * asp);                         // half extents of the tile (iso)

                // ---------------------------------------------------------- geometry of the style (no painting here)
                float dL = 1e3, wL = 0.75 * px, kL = 0.0, uL = 0.5;        // a line of matter: distance, half width, alpha, ramp
                float2 qS = float2(1e3, 1e3); float sS = 0.1, kS = 0.0, hS = 0.5;   // ONE particle of the species
                float dG = 1e3, kG = 0.0;                                   // the glyph (filled brush strokes)
                float dP = 1e3, kP = 0.0, nP = 0.5;                         // the ground patch
                float dF = 1e3, kF = 0.0, uF = 0.5, eF = 1.0;               // fix round: a filled SHAPE of matter (tongues, leaves,
                                                                            // beads, shards, wisps, the rope, low flames)
                float spk = 0.0;                                            // ground: embers / grit specks
                float rising = mo == 0 ? 1.0 : 0.0;
                [branch] if (style == 1)
                {   // rim. FIX ROUND (catalogue review: "the fire and nature rims share one strand shape (and the fire heads are
                    // tadpoles): matter-shaped strands"): the squircle round the tile carries features in the matter's own
                    // silhouette, by its species: ember -> licking flame tongues on a smouldering bed; leaf -> a winding vine
                    // with leaves; droplet / bubble -> a thread of beads; shard -> frost spikes pointing out; spark -> a
                    // jittering zigzag; wisp -> rising wisps; any other -> the tapered strands with a species head (round 3)
                    int rm = sp == 0 ? 1 : (sp == 11 ? 2 : ((sp == 2 || sp == 10) ? 3 : (sp == 1 ? 4 : (sp == 5 ? 5 : (sp == 9 ? 6 : 0)))));
                    float2 H2 = hb + 0.06 + 2.0 * px;
                    float2 e = p / H2;
                    float se = sqrt(sqrt(e.x * e.x * e.x * e.x + e.y * e.y * e.y * e.y));
                    float dPath = (se - 1.0) * min(H2.x, H2.y) * 1.1;         // > 0 outside the squircle
                    float a = atan2(e.y, e.x) / Q_TAU + 0.5;
                    [branch] if (rm == 0)
                    {
                        float wob = (1.0 - calm) * 0.025 * sin(atan2(e.y, e.x) * 7.0 + t * 2.3 + seed);
                        dL = dPath + wob;
                        float N = 2.0 + cnt;
                        float crawl = t * 0.3;
                        float us = a * N - crawl * N;
                        float u = frac(us);
                        float L0 = 0.62;
                        float taper = saturate(u / L0);
                        kL = step(u, L0) * lerp(0.35, 1.0, taper); uL = 0.35 + 0.55 * taper;
                        wL = 0.5 * px + 0.05 * taper * taper;
                        float ah = ((floor(us) + L0 - 0.03 + crawl * N) / N - 0.5) * Q_TAU;
                        float2 ce = float2(cos(ah), sin(ah));
                        float2 hp = ce / sqrt(sqrt(ce.x * ce.x * ce.x * ce.x + ce.y * ce.y * ce.y * ce.y)) * H2;
                        float2 tg = normalize(float2(-sin(ah) * H2.x, cos(ah) * H2.y) + 1e-5);
                        float2 fw = mo == 1 ? normalize(tg + float2(0.0, 1.2)) : tg;
                        float2 q = p - hp;
                        qS = float2(dot(q, fw), dot(q, float2(-fw.y, fw.x))); sS = 0.34; kS = 1.0; hS = 0.9;
                    }
                    else
                    {
                        float N = rm == 1 ? 7.0 + cnt : (rm == 2 ? 9.0 : (rm == 3 ? 11.0 : (rm == 4 ? 10.0 : (rm == 5 ? 6.0 : 8.0))));
                        float crawl = t * (rm == 5 ? 0.0 : (rm == 6 ? 0.06 : 0.035));
                        float us = (a - crawl) * N;
                        float best = 1e3, bu = 0.5, bk = 0.0;
                        [unroll] for (int j = -1; j <= 1; j++)
                        {
                            float js = floor(us) + j;
                            float jn = js - N * floor(js / N);
                            float h1 = q_hash1(jn * 3.17 + seed * 0.013), h2 = q_hash1(jn * 7.31 + 2.1 + seed * 0.003);
                            float ah = ((js + 0.5 + 0.3 * (h1 - 0.5)) / N + crawl - 0.5) * Q_TAU;
                            float2 ce = float2(cos(ah), sin(ah));
                            float2 hp = ce / sqrt(sqrt(ce.x * ce.x * ce.x * ce.x + ce.y * ce.y * ce.y * ce.y)) * H2;
                            float2 nr = normalize(float2(hp.x * hp.x * hp.x / (H2.x * H2.x * H2.x * H2.x), hp.y * hp.y * hp.y / (H2.y * H2.y * H2.y * H2.y)) + 1e-6);
                            float2 tg = float2(-nr.y, nr.x);
                            float2 q = p - hp;
                            float dj = 1e3, uj = 0.5, kj = 1.0;
                            [branch] if (rm == 1 || rm == 6)
                            {   // flame tongues / wisps: rise (bent up from the normal), lean, curl over, flicker
                                float2 up = normalize(nr * 0.45 + float2(0.0, -1.0));
                                float Hf = (rm == 1 ? 0.3 + 0.22 * h1 : 0.26 + 0.2 * h1) * lerp(1.0, 0.75 + 0.25 * sin(t * (9.0 + 4.0 * h2) + h1 * 7.0), 1.0 - calm);
                                float al = dot(q, up), hn = saturate(al / Hf);
                                float ax = dot(q, float2(-up.y, up.x)) - 0.25 * (h2 - 0.5) * al - (h1 > 0.5 ? 1.0 : -1.0) * 0.3 * Hf * hn * hn * hn
                                         - (rm == 6 ? 0.03 * sin(al * 18.0 - t * 4.0 + h1 * 6.0) * hn * (1.0 - calm) : 0.0);
                                float w0f = rm == 1 ? 0.12 : 0.045;
                                dj = q_sdSeg(float2(ax, al), float2(0.0, -0.02), float2(0.0, Hf)) - w0f * (1.0 - 0.72 * hn) * (1.0 - 0.25 * hn);
                                uj = 0.25 + 0.7 * hn; kj = step(0.22, h2);
                            }
                            else [branch] if (rm == 2)
                            {   // leaves budding from the vine, alternate sides, pointing along it
                                float sd = frac(jn * 0.5) > 0.25 ? 1.0 : -1.0;
                                float2 lc = q - nr * sd * 0.07;
                                float2 ld = normalize(tg + nr * sd * 0.9);
                                float2 ql = float2(dot(lc, ld), dot(lc, float2(-ld.y, ld.x)));
                                dj = qm_sdVesica(ql - float2(0.07, 0.0), 0.1 + 0.03 * h1, 0.045);
                                uj = 0.45 + 0.35 * h1; kj = step(0.15, h2);
                            }
                            else [branch] if (rm == 3)
                            {   // beads on the thread, uneven
                                dj = length(q) - (0.035 + 0.035 * h1); uj = 0.55 + 0.35 * h2; kj = step(0.2, h2);
                            }
                            else [branch] if (rm == 4)
                            {   // frost spikes pointing out of the rim
                                float Ls = 0.09 + 0.1 * h1;
                                float2 qs = float2(dot(q - nr * Ls * 0.6, nr), dot(q, tg));
                                dj = qm_sdRhombus(qs, float2(Ls, 0.05 + 0.015 * h2)); uj = 0.62 + 0.35 * h1; kj = step(0.15, h2);
                            }
                            else
                            {   // spark: a short zigzag arc leaving the rim, re-struck a few times a second (slower under the limiter)
                                float ts = floor(t * lerp(8.0, 3.0, saturate(_QB.z)));
                                float2 qz = float2(dot(q, tg), dot(q, nr));
                                float z = 0.04 * (abs(frac(qz.x / 0.07 + q_hash1(jn + ts)) - 0.5) * 4.0 - 1.0);
                                dj = max(abs(qz.y - 0.05 - z) - 0.012, abs(qz.x) - 0.17);
                                uj = 0.85; kj = step(0.45, q_hash1(jn * 1.3 + ts * 0.71));
                            }
                            dj += (1.0 - kj) * 1e3;
                            [flatten] if (dj < best) { best = dj; bu = uj; bk = kj; }
                        }
                        dF = best; kF = 1.0; uF = bu; eF = rm == 6 ? 0.6 : 1.0;
                        // the bed under the features: a smouldering line (fire), the vine, a thin thread, a wavering wisp trail
                        float wv = rm == 2 ? 0.03 * sin(a * N * Q_TAU * 2.0 + seed) : 0.0;
                        dL = dPath - wv;
                        kL = rm == 4 ? 0.0 : (rm == 5 ? 0.0 : (rm == 1 ? 0.35 : (rm == 6 ? 0.3 : 0.9)));
                        wL = rm == 2 ? 0.016 + 0.5 * px : (rm == 1 ? 0.008 + 0.5 * px : 0.5 * px + 0.004);
                        uL = rm == 1 ? 0.25 : (rm == 2 ? 0.3 : 0.45);
                    }
                }
                else [branch] if (style == 2)
                {   // aura: the nearest of up to four particles of the matter's species beside the creature
                    float best = 1e3;
                    [unroll] for (int j = 0; j < 4; j++)
                    {
                        float h = q_hash1(j * 3.71 + seed * 0.013), h2 = q_hash1(j * 7.13 + 1.3 + seed * 0.007);
                        float ph = calm > 0.5 ? h2 : frac(t * 0.3 + h2);
                        float2 c0 = float2(sign(h - 0.5) * (0.3 + 0.5 * abs(h - 0.5)), 0.7 - ph * 1.4), dir = float2(0.0, -1.0);
                        float an = ph * Q_TAU + h * 6.0;
                        [flatten] if (mo == 1) { c0.y = -0.7 + ph * 1.4; dir = float2(0.0, 1.0); }
                        else [flatten] if (mo == 2 || mo == 3) { c0 = float2(cos(an) * 0.5, sin(an) * 0.7); dir = float2(-sin(an), cos(an) * 1.4); }
                        c0.x += 0.08 * sin(ph * 9.0 + h * 5.0) * (1.0 - calm);
                        float2 q = p - c0; float2 fw = normalize(dir);
                        float dq = dot(q, q) + step(max(3.0, 1.0 + cnt), j) * 1e3;
                        float life = smoothstep(0.0, 0.15, ph) * (1.0 - smoothstep(0.8, 1.0, ph));
                        [flatten] if (dq < best) { best = dq; qS = float2(dot(q, fw), dot(q, float2(-fw.y, fw.x))); kS = lerp(life, 0.9, calm); hS = h2; }
                    }
                    sS = max(0.3, 1.5 * px / 0.42);
                }
                else [branch] if (style == 3)
                {   // motes: small bodies orbiting the tile with tapered trails
                    float n = 1.0 + cnt;
                    float2 e = p / float2(0.78, 0.78 * asp * 0.75);
                    float an = atan2(e.y, e.x);
                    float sec = Q_TAU / n;
                    float la = (frac((an - t * 0.5 * Q_TAU) / sec) - 1.0) * sec;
                    float trail = saturate(1.0 + la / 1.1) * (1.0 - calm);
                    dL = abs(length(e) - 1.0) * 0.78 - lerp(0.02, 0.075, trail); wL = 0.0;
                    kL = trail * step(-la, 1.1) * 0.75; uL = 0.35;
                    float2 bp = float2(cos(an - la), sin(an - la) * asp * 0.75) * 0.78;
                    float2 fw = normalize(float2(-sin(an - la), cos(an - la) * asp * 0.75));
                    float2 q = p - bp;
                    qS = float2(dot(q, fw), dot(q, float2(-fw.y, fw.x))); sS = 0.3; kS = 1.0; hS = 1.0;
                }
                else [branch] if (style == 4)
                {   // glyph. FIX ROUND ("the mind glyph sits in a square box"): no box and no framed lattice rune; one character
                    // of the family's brush script (a headline, a curved stroke ending in a hook, a sweep or a dot), filled,
                    // floating above the tile on a soft ROUND blot of shadow, bobbing; a particle of the species circles it
                    float2 gc = float2(0.0, -hb.y - 0.32 + sin(t * Q_PI) * px * (1.0 - calm));
                    float S = 0.3;
                    float2 g = (p - gc) / S + float2(0.0, 0.75);
                    dG = qd_script(g, floor(_QR.x + 0.5) * 3.0 + floor(seed * 0.01) + 0.5, 1.4, 1.5, 0.0) * S - 0.018;
                    kG = 1.0;
                    dP = length((p - gc) * float2(1.0, 1.15)) - S * 1.05; kP = -1.0;
                    float ao = t * 1.2 + seed;
                    float2 q = p - gc - float2(cos(ao) * S * 1.25, sin(ao) * S * 0.6);
                    float2 fw = normalize(float2(-sin(ao), cos(ao) * 0.5) + 1e-5);
                    qS = float2(dot(q, fw), dot(q, float2(-fw.y, fw.x))); sS = 0.16; kS = 0.85; hS = 0.8;
                }
                else [branch] if (style == 5)
                {   // ground: a small breathing patch under the feet. FIX ROUND ("the fire ground patch is a brown smudge: embers
                    // and low flames"): the patch is the matter's ground: specks of its species glinting in it (embers, grit,
                    // frost ...), and for a rising, burning matter a char-dark bed with low flame tongues licking up from it
                    float br = lerp(1.0 + 0.06 * sin(t * 1.3 + seed), 1.0, calm);
                    float2 gp = (p - float2(0.0, hb.y * 0.82)) / float2(0.62 * br, 0.24 * br);
                    nP = qn_fbm(p * 1.3 + seed * 0.01 + float2(0.0, t * 0.02));
                    dP = (length(gp) - 1.0) * 0.24 - 0.05 * (nP - 0.5); kP = 1.0;
                    float2 gs = p * 11.0 + seed * 0.1;
                    float2 gi = floor(gs), gf = frac(gs) - 0.5;
                    float hg = q_hash1(gi.x * 7.1 + gi.y * 3.3);
                    float tw2 = lerp(0.6 + 0.4 * sin(t * (2.0 + 3.0 * hg) + hg * 20.0), 1.0, calm);
                    spk = step(0.7, hg) * qm_fill(length(gf - (q_hash2(gi) - 0.5) * 0.4) / 11.0 - 0.035) * qm_fill(dP) * tw2;
                    [branch] if (rising > 0.5 && em > 0.45)
                    {
                        float best = 1e3, bu = 0.5;
                        [unroll] for (int j = 0; j < 3; j++)
                        {
                            float h1 = q_hash1(j * 2.7 + seed * 0.01), h2 = q_hash1(j * 5.9 + 1.7);
                            float2 fb = float2((j - 1.0) * 0.34 + 0.06 * (h1 - 0.5), hb.y * 0.82 + 0.02);
                            float Hf = (0.24 + 0.18 * h1) * lerp(1.0, 0.7 + 0.3 * sin(t * (10.0 + 5.0 * h2) + h1 * 8.0), 1.0 - calm);
                            float2 q = p - fb;
                            float al = -q.y, hn = saturate(al / Hf);
                            float ax = q.x - 0.2 * (h2 - 0.5) * al - (h1 > 0.5 ? 0.05 : -0.05) * hn * hn * hn;
                            float dj = q_sdSeg(float2(ax, al), float2(0.0, -0.02), float2(0.0, Hf)) - 0.09 * (1.0 - 0.85 * hn);
                            [flatten] if (dj < best) { best = dj; bu = 0.3 + 0.65 * hn; }
                        }
                        dF = best; kF = 1.0; uF = bu; eF = 1.0;
                    }
                    else
                    {
                        float ph = frac(t * 0.35 + q_hash1(seed));
                        float2 c0 = float2(0.25 * sin(seed + floor(t * 0.35) * 2.1), hb.y * 0.75 - ph * 0.9);
                        qS = float2(c0.y - p.y, p.x - c0.x); sS = 0.1;
                        kS = smoothstep(0.0, 0.15, ph) * (1.0 - smoothstep(0.7, 1.0, ph)) * (1.0 - calm); hS = 0.7;
                    }
                }
                else
                {   // tether. FIX ROUND ("the light tether is a pale straight line: draw it as a rope of matter"): two strands of
                    // the matter TWISTED into a rope (front strand lit, back strand in shadow, the twist travelling in), bowed
                    // a little, thinning towards the unseen source; beads of the species flow in along it
                    float sd = q_hash1(seed * 0.1) > 0.5 ? 1.0 : -1.0;
                    float2 a0 = float2(0.0, -0.2), a1 = float2(0.9 * sd, -2.0);
                    float2 ba = a1 - a0; float L = length(ba); float2 tg = ba / L;
                    float h = clamp(dot(p - a0, tg), 0.0, L);
                    float hl = h / L;
                    float x = dot(p - a0, float2(-tg.y, tg.x)) - 0.14 * sd * sin(Q_PI * hl);
                    float fade = 1.0 - smoothstep(0.55 * L, L, h);
                    float ph = h * Q_TAU / 0.3 + t * 5.0;
                    float A = 0.044 * (1.0 - 0.35 * hl);
                    float ws = 0.038 * (1.0 - 0.4 * hl);
                    float d1 = abs(x - A * sin(ph)) - ws, d2 = abs(x + A * sin(ph)) - ws;
                    float front1 = step(0.0, cos(ph));
                    dF = min(d1, d2); kF = fade; eF = 0.6;
                    uF = (d1 < d2 ? lerp(0.15, 0.85, front1) : lerp(0.85, 0.15, front1));
                    float bs = 0.32;
                    qS = float2(-(frac((h + t * 0.6) / bs) - 0.5) * bs, x); sS = 0.1; kS = fade; hS = 1.0;
                }

                // ---------------------------------------------------------- shared painting
                QmPaint Pt = qm_zero();
                // ground patch (or the glyph's soft round backing)
                float patch = qm_soft(dP, 2.0 * px);
                float burn = rising * step(0.45, em) * step(4.5, (float)style) * step((float)style, 5.5);   // a burning ground: char-dark
                qm_shadeMap(Pt, k0 * (kP > 0.0 ? 0.45 * qm_soft(dP - 1.5 * px, 2.5 * px) * (1.0 - patch * 0.5) : 0.4 * qm_soft(dP, 0.12) * -kP), dark);
                qm_over(Pt, lerp(lerp(cB, cH, saturate(nP * 0.8)), rc[0] * 1.3, 0.75 * burn), k0 * max(kP, 0.0) * patch * 0.8);
                qm_emit(Pt, cH, k0 * max(kP, 0.0) * em * 0.25 * patch * smoothstep(0.55, 0.8, nP) * (1.0 - burn));
                qm_over(Pt, lerp(cB, cH, 0.7 + 0.3 * burn), k0 * spk);
                qm_emit(Pt, cH, k0 * spk * em * 0.8);
                // the line (rim bed / vine / thread, motes' trails)
                float lw = max(wL, 1e-4);
                float lineA = wL > 0.0 ? q_strokeA(dL, lw) : qm_fill(dL);
                qm_underStroke(Pt, dL, max(wL, 0.03), 0.6 * kL * k0, dark);
                qm_over(Pt, lerp(rc[0], lerp(cB, cH, saturate(uL * 2.0 - 1.0)), saturate(uL * 2.0)), kL * k0 * lineA);
                qm_emit(Pt, cH, kL * k0 * em * 0.35 * (wL > 0.0 ? q_strokeA(dL, 1.2 * px) : lineA) * step(0.2, uL));
                // the shape of matter (tongues, leaves, beads, shards, wisps, the rope, low flames)
                float fF = qm_fill(dF) * kF * k0;
                qm_underStroke(Pt, dF, 0.025, 0.4 * kF * k0 * eF, dark);
                qm_over(Pt, lerp(cB, cH, uF), fF * lerp(0.7, 1.0, eF));
                qm_emit(Pt, cH, fF * em * 0.45 * uF);
                // one particle of the matter's species (one call of the species table)
                float dS = qm_accSpecies(sp, qS, sS);
                float fS = qm_fill(dS) * kS * k0;
                qm_underStroke(Pt, dS, 0.03, 0.55 * kS * k0, dark);
                qm_over(Pt, sp == 6 ? rc[0] * 1.4 : lerp(cB, cH, hS), fS);
                qm_emit(Pt, cH, fS * em * 0.42);
                // the glyph (filled brush strokes)
                float gS = qm_fill(dG) * kG * k0;
                qm_underStroke(Pt, dG, 0.025, 0.65 * kG * k0, dark);
                qm_over(Pt, cH, gS);
                qm_emit(Pt, cH, gS * em * 0.35);
                // hostile: a small crimson chevron above the tile, pointing down at the creature (not over a glyph)
                float2 cp = p - float2(0.0, -hb.y - 0.2);
                float dc = max(abs(abs(cp.x) * 0.9 + cp.y) - 0.035, abs(cp.x) - 0.16);
                float kc = hostile * step(kG, 0.5);
                qm_underStroke(Pt, dc, 0.03, 0.55 * kc, float3(0.08, 0.02, 0.03));
                qm_over(Pt, float3(0.78, 0.13, 0.16), qm_fill(dc) * kc);
                return float4(qm_resolve(src.rgb, Pt, env, 0.85), src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
