// QebUltimate / QebSpawn helpers, v0.5.3 (original work of this project; owner: ultimate family artist).
// Include after ../look/QebMatter.cginc. Contract: docs/v053_elemental_animation/ART_TECH_CONTRACT.md (rules 2.1-2.21,
// timelines 8, compile architecture 7a / 7b / 7c); notes: docs/v053_elemental_animation/FAMILY_ULTIMATE.md.
//
// What lives here: the mask readers (true cells and front order), the event palettes of ART_DIRECTION E0 (tribulation
// cloud, impact flood) as tables, the tribulation cloud painter (event material: dark, churning, internal flashes in
// matter1's colour; never pale), the "beast" spine (a tapered tube along a swooping path, evaluated in one loop of
// segments, no matter call inside), the per-matter impact timing table, and the slot record through which a family
// fills ONE context per matter component per pixel (one call site per component, contract 7a).
// Analytic anti-aliasing only (q_px); no screen derivatives.
#ifndef QEB_ULTIMATE_LIB_INCLUDED
#define QEB_ULTIMATE_LIB_INCLUDED

float4 _QG;          // ultimate: x fronts total, y this front's index, z last 0/1, w assisted 0/1 | spawn: x kind id
float4 _Front;       // ultimate wind-up only: (x, y, moment, index) of the front that struck last; zeros when unset

// ------------------------------------------------------------------------------------------------ the mask
float4 ut_tap(float2 cell) { return tex2Dlod(_QMask, float4((cell.x + 0.5) / _Cells.x, 1.0 - (cell.y + 0.5) / _Cells.y, 0, 0)); }
float ut_onMap(float2 cell) { return step(-0.5, cell.x) * step(cell.x, _Cells.x - 0.5) * step(-0.5, cell.y) * step(cell.y, _Cells.y - 0.5); }
// the front a cell belongs to (mask a = (front + order) / fronts); -1 outside the area
float ut_front(float4 m, float n) { return m.r >= 0.5 ? min(floor(m.a * n + 0.002), n - 1.0) : -1.0; }
// order of a cell inside its own front, 0..1
float ut_order(float4 m, float n) { return saturate(m.a * n - max(ut_front(m, n), 0.0)); }
// signed iso distance from continuous cell position c to the rectangle of cell cn (inside < 0)
float ut_box(float2 c, float2 cn, float asp) { return q_sdBox(float2(c.x - cn.x, (c.y - cn.y) * asp), float2(0.5, 0.5 * asp)); }
float2 ut_iso(float2 cellVec, float asp) { return float2(cellVec.x, cellVec.y * asp); }

// ------------------------------------------------------------------------------------------------ E0 event palettes
// tribulation / formation cloud, 4 stops (shadow, body, bright = internal flash, core = vein) per palette variant
static const float3 UT_CLOUD[32] = {
    float3(0.078, 0.063, 0.094), float3(0.180, 0.149, 0.212), float3(0.353, 0.290, 0.431), float3(0.722, 0.659, 0.910),   // 0 natural
    float3(0.102, 0.078, 0.039), float3(0.227, 0.180, 0.102), float3(0.541, 0.416, 0.165), float3(0.941, 0.784, 0.376),   // 1 golden
    float3(0.071, 0.063, 0.118), float3(0.165, 0.141, 0.251), float3(0.416, 0.353, 0.753), float3(0.784, 0.753, 1.000),   // 2 intense
    float3(0.039, 0.071, 0.125), float3(0.102, 0.165, 0.251), float3(0.227, 0.353, 0.541), float3(0.604, 0.753, 0.941),   // 3 azure
    float3(0.055, 0.016, 0.024), float3(0.165, 0.039, 0.063), float3(0.416, 0.078, 0.125), float3(0.878, 0.251, 0.165),   // 4 demonic
    float3(0.118, 0.102, 0.078), float3(0.290, 0.251, 0.188), float3(0.690, 0.565, 0.290), float3(1.000, 0.941, 0.690),   // 5 holy
    float3(0.031, 0.078, 0.059), float3(0.102, 0.188, 0.157), float3(0.165, 0.478, 0.353), float3(0.604, 0.941, 0.784),   // 6 jade
    float3(0.039, 0.024, 0.078), float3(0.118, 0.063, 0.196), float3(0.290, 0.165, 0.541), float3(0.690, 0.565, 1.000)    // 7 abyssal
};
float3 ut_cloudCol(int v, float x) { int b = clamp(v, 0, 7) * 4; return qm_ramp4(x, UT_CLOUD[b], UT_CLOUD[b + 1], UT_CLOUD[b + 2], UT_CLOUD[b + 3]); }
// impact flood (dark, hue) per variant; natural and intense take matter1's own stops (passed in)
static const float3 UT_FLOOD[16] = {
    float3(0.0, 0.0, 0.0),       float3(0.0, 0.0, 0.0),         // 0 natural: matter1 shadow / body
    float3(0.227, 0.141, 0.031), float3(0.910, 0.706, 0.251),   // 1 golden
    float3(0.0, 0.0, 0.0),       float3(0.0, 0.0, 0.0),         // 2 intense: matter1 shadow / bright
    float3(0.043, 0.102, 0.227), float3(0.235, 0.541, 0.847),   // 3 azure
    float3(0.039, 0.020, 0.024), float3(0.769, 0.125, 0.165),   // 4 demonic
    float3(0.290, 0.204, 0.086), float3(0.910, 0.773, 0.416),   // 5 holy
    float3(0.031, 0.188, 0.165), float3(0.310, 0.831, 0.690),   // 6 jade
    float3(0.063, 0.031, 0.165), float3(0.541, 0.376, 0.878)    // 7 abyssal
};
void ut_floodCols(int v, float3 sh, float3 body, float3 bright, out float3 dk, out float3 hu)
{
    v = clamp(v, 0, 7);
    dk = UT_FLOOD[v * 2]; hu = UT_FLOOD[v * 2 + 1];
    if (v == 0) { dk = sh; hu = body; }
    if (v == 2) { dk = sh; hu = bright; }
}
// E0 flood on the MAP (before the paint): frame 1 two-tone flood (dark .. hue by the map's own luminance), frame 2 the
// dark beat (the map pushed towards the dark stop). Under the flash limiter only the dark beat remains (rule 2.11).
float3 ut_flood(float3 base, float3 dk, float3 hu, float kFlood, float kDark)
{
    float lim = step(0.5, _QB.z) + step(0.5, Q_CALM);
    float l = sqrt(saturate(q_luma(base)));
    float3 fl = lerp(dk, hu, l);
    base = lerp(base, fl, saturate(kFlood) * (1.0 - saturate(lim)));
    return lerp(base, base * 0.28 + dk * 0.3, saturate(max(kDark, kFlood * saturate(lim) * 0.7)));
}

// ------------------------------------------------------------------------------------------------ matter timing
// age (0..1 of qm_impact) at which each matter's own impact window starts (read from QebMatterA/B.cginc comments and
// MATTER_A.md: lightning strikes at 0.32, fire blooms at 0.12-0.18, the others near 0.12-0.2)
static const float UT_IMPACT_AT[26] = { 0.15,
    0.13, 0.15, 0.15, 0.15, 0.15, 0.32, 0.15, 0.15, 0.15, 0.15, 0.15, 0.15, 0.15,
    0.15, 0.15, 0.15, 0.15, 0.15, 0.15, 0.13, 0.15, 0.15, 0.15, 0.15, 0.15 };
// impact age for a family timeline: the gather runs from u0, the matter's impact lands at ui; after it the rest of the
// matter's life is stretched to the end of the event (0.92 at u = 1, so its erosion stays visible)
float ut_impAge(float u, float u0, float ui, float aC)
{
    return u < ui ? aC * saturate((u - u0) / max(ui - u0, 1e-3)) : aC + (0.92 - aC) * pow(saturate((u - ui) / max(1.0 - ui, 1e-3)), 0.8);
}
// dark matters occlude instead of glowing (rule 2.8): void, gravity, shadow, maw
float ut_darkMatter(int m) { return (m == QM_VOID || m == QM_GRAVITY || m == QM_SHADOW || m == QM_MAW) ? 1.0 : 0.0; }

// ------------------------------------------------------------------------------------------------ the cloud (E0)
// A churning tribulation cloud painted as MATTER of the event (occlusion + body), never as light: q = iso position from
// its centre, rad = half-axes, grow 0..1 (it condenses from the heart outwards), t = smooth seconds, ts = stepped
// seconds (internal flashes jump on 12 Hz), flashCol = matter1's bright stop, flash = 0..1. Returns the density.
// rArea: an extra normalised radius (< 1 inside) that unites the ellipse with another shape (the ultimate's ceiling over
// its whole area); 9 = none.
float ut_cloud(float2 q, float2 rad, float rArea, float grow, float t, float ts, float seed, int v, float3 flashCol, float flash, inout QmPaint P)
{
    float dens = 0.0;
    float r0 = min(length(q / rad), rArea);
    [branch] if (grow * step(r0, 1.55) > 0.001)   // one value per dynamic branch (contract 7c)
    {
        float sw = 0.22 * t / (0.45 + r0);                                 // a slow vortex, faster at the heart
        float2 qs = q_rot(q, sw);
        float n = qn_warp(qs * 0.30 + seed * 0.013, float2(t * 0.035, -t * 0.02), 1.5);
        float n2 = qn_fbm(qs * 0.80 + 3.1 + seed * 0.007 + float2(t * 0.05, 0.0));
        float e = r0 - 0.46 * (n - 0.5) - 0.26 * (n2 - 0.5);               // billowed outline
        dens = saturate((grow - e) * 3.2);
        float top = saturate(-q.y / rad.y), under = saturate(q.y / rad.y);
        float x = 0.04 + 0.46 * n + 0.28 * top * n2 - 0.14 * under;        // lit billow tops, dark underside
        qm_shadeMap(P, dens * 0.55, ut_cloudCol(v, 0.0));
        qm_over(P, ut_cloudCol(v, saturate(x)), dens * 0.9);
        // the billows' upper rims catch the flashes (1-2 px lit edge on the lumps)
        float rim = saturate(1.0 - abs(e - grow + 0.06) / 0.05) * top;
        qm_emit(P, ut_cloudCol(v, 0.62), rim * 0.25 * grow);
        // internal flashes: patches that jump on the 12 Hz clock, coloured by matter1 (identity), and core veins
        float fp = smoothstep(0.56, 0.80, qn_fbm(qs * 0.22 + floor(ts * 12.0) * 0.371 + seed * 0.003));
        float vein = smoothstep(0.84, 0.95, qn_ridge(qs * 0.55 + floor(ts * 12.0) * 0.193 + 7.0)) * fp;
        qm_emit(P, flashCol, flash * dens * fp * 0.55);
        qm_over(P, ut_cloudCol(v, 0.97), flash * dens * vein * 0.75);
    }
    return dens;
}

// ------------------------------------------------------------------------------------------------ matter style
// How the beast, the strikes and the ground arcs are drawn for matter1 (a constant in a variant, so this folds away):
// x jag (bolt / seam jaggedness, fraction of length), y energy (bright core line + emission, 0 = solid matter),
// z flicker (stepped visibility of the silhouette), w crackle (filaments leaving the body's edge)
float4 ut_style(int m)
{
    if (m == QM_LIGHTNING) return float4(0.34, 1.0, 1.0, 1.0);
    if (m == QM_FIRE)      return float4(0.16, 0.85, 0.35, 0.25);
    if (m == QM_LIGHT)     return float4(0.05, 1.0, 0.15, 0.0);
    if (m == QM_SOUL || m == QM_MIND) return float4(0.12, 0.7, 0.3, 0.35);
    if (m == QM_SPACE)     return float4(0.02, 0.6, 0.5, 0.0);
    if (m == QM_TIME)      return float4(0.05, 0.6, 0.6, 0.0);
    if (m == QM_WIND)      return float4(0.14, 0.35, 0.0, 0.2);
    if (m == QM_DISINT)    return float4(0.20, 0.45, 0.6, 0.5);
    if (m == QM_VOID || m == QM_GRAVITY || m == QM_SHADOW || m == QM_MAW) return float4(0.14, 0.0, 0.25, 0.45);
    return float4(0.08, 0.25, 0.0, 0.0);                     // solid / liquid / living matters
}

// ------------------------------------------------------------------------------------------------ bolts and seams
// distance to a jagged polyline from a to b: 5 segments, interior points offset across by hashed amounts (jag x length);
// sd changes the shape (pass a stepped time for re-striking bolts). along = 0 at a .. 1 at b.
float ut_bolt(float2 p, float2 a, float2 b, float sd, float jag, out float along)
{
    float2 ab = b - a; float L = max(length(ab), 1e-4); float2 n = float2(-ab.y, ab.x) / L;
    float d = 1e3; along = 0.0;
    float2 prev = a;
    [unroll] for (int i = 1; i <= 5; i++)
    {
        float f = i / 5.0;
        float off = i < 5 ? (q_hash1(sd + i * 7.31) - 0.5) * jag * L * (1.0 - 0.5 * f) : 0.0;
        float2 cur = a + ab * f + n * off;
        float2 pa = p - prev, ba = cur - prev;
        float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
        float dd = length(pa - ba * h);
        [flatten] if (dd < d) { d = dd; along = (i - 1.0 + h) / 5.0; }
        prev = cur;
    }
    return d;
}
// the same with 3 segments (short arcs from cell to cell)
float ut_bolt3(float2 p, float2 a, float2 b, float sd, float jag)
{
    float2 ab = b - a; float L = max(length(ab), 1e-4); float2 n = float2(-ab.y, ab.x) / L;
    float2 p1 = a + ab * 0.333 + n * (q_hash1(sd + 1.7) - 0.5) * jag * L * 1.4;
    float2 p2 = a + ab * 0.667 + n * (q_hash1(sd + 4.1) - 0.5) * jag * L * 1.4;
    return min(min(q_sdSeg(p, a, p1), q_sdSeg(p, p1, p2)), q_sdSeg(p, p2, b));
}
// a bolt with one fork: the main line a -> b and a branch from 40 % of the way, swung by the hash
float ut_forked(float2 p, float2 a, float2 b, float sd, float jag, out float along)
{
    float d = ut_bolt(p, a, b, sd, jag, along);
    float2 m = lerp(a, b, 0.4);
    float sw = (q_hash1(sd + 3.3) < 0.5 ? -1.0 : 1.0) * (0.45 + 0.35 * q_hash1(sd + 5.9));
    float2 e = m + q_rot((b - a) * 0.42, sw);
    float al2;
    float d2 = ut_bolt(p, m, e, sd + 11.0, jag * 1.2, al2) + 0.35 * jag * al2 * length(b - a) * 0.1;
    [flatten] if (d2 < d) { d = d2; along = 0.4 + 0.42 * al2; }
    return d;
}
// paint a strike / arc / seam of matter1 at distance d, half-width w, strength k: a dark under-stroke, a halo of the
// bright stop (energetic matters), the core (the core stop for energetic matters, the bright stop otherwise); dark
// matters draw a black stroke with a burning rim instead (rule 2.8).
void ut_paintBolt(inout QmPaint P, float d, float w, float k, float energy, float dark, float3 cS, float3 cB, float3 cH, float3 cC)
{
    [branch] if (k * step(d, w * 6.0 + 0.05) > 0.002)
    {
        // thin bolts stay thin at game scale: the core's half-width floor is 0.6 px (a 1.5-2 px line with its AA),
        // the dark under-band 1.2 px (rule 2.9), the halo carries the colour
        float px = q_px();
        qm_shadeMap(P, 0.55 * k * saturate(0.5 - (abs(d) - max(w * 1.8, 1.2 * px)) / px), cS * 0.35);
        qm_emit(P, cH, k * (1.0 - dark) * (0.25 + 0.4 * energy) * exp(-d / max(w * 1.8, 1.5 * px)));
        qm_over(P, lerp(cH, cC, energy), k * (1.0 - dark) * q_strokeA(d, max(w * lerp(0.6, 0.32, energy), 0.6 * px)));
        qm_shadeMap(P, k * dark * qm_stroke(d, w * 1.1), cS * 0.2);
        qm_over(P, cH, k * dark * 0.8 * qm_stroke(abs(d - w * 1.3), w * 0.25));
    }
}
// catalogue round: a falling SPEAR of a solid matter (rock, ice, bone, gel...): tip ahead along dir, length len, widest
// (half-width w) a third of the way back, a blunt tail; signed distance (< 0 inside). Drawn as the matter's own body.
float ut_spear(float2 p, float2 tip, float2 dir, float len, float w)
{
    float2 q = p - tip;
    float x = -dot(q, dir), y = dot(q, float2(-dir.y, dir.x));
    float t = saturate(x / max(len, 1e-3));
    float r = w * smoothstep(0.0, 0.32, t) * (1.0 - 0.5 * t) + 1e-3;
    return max(abs(y) - r, max(-x, x - len)) * 0.8;
}
// solid / liquid / living matters (ut_style's default row): their strikes are falling masses, not lines of light
float ut_solidStyle(float4 sty) { return step(sty.y, 0.3) * step(sty.w, 0.1); }
// fix round (CATALOGUE_REVIEW 4.3): the beast's SKIN, the shape language of matter1 (a constant in a variant, so every
// `if (skin == ...)` folds away there): 0 plated / liquid / living (default), 1 lightning strands, 2 fire, 3 wind
// streamline ribbons, 4 mind prismatic layers, 5 space sliding panes, 6 soul wisp mass with tails, 7 void rips with lips,
// 8 gravity streaming debris, 9 shadow ink with ember cracks and smoke tails
static const int UT_SKIN[26] = { 0, 2, 0, 0, 3, 0, 1, 8, 7, 5, 0, 6, 0, 0, 4, 0, 9, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
int ut_skin(int m) { return UT_SKIN[clamp(m, 0, 25)]; }
// rotate a colour's hue round the grey axis by a radians (Rodrigues; the mind beast's prismatic layers)
float3 ut_hue(float3 c, float a)
{
    float3 k = float3(0.57735, 0.57735, 0.57735);
    float ca = cos(a);
    return saturate(c * ca + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - ca));
}
// a ring of short jagged arcs crawling round a circle (discharges), re-struck on the 12 Hz clock: distance to the arc of
// the pixel's sector; on = 1 when that sector carries an arc this tick. p is already foreshortened by the caller.
float ut_arcRing(float2 p, float R, float n, float tick, float sd, float jag, out float on)
{
    float a01 = frac(atan2(p.y, p.x) / Q_TAU + 1.0);
    float sec = floor(a01 * n);
    float h = q_hash1(sec * 7.1 + tick * 1.31 + sd);
    on = step(0.5, h);
    float len = 0.35 + 0.55 * q_hash1(h * 9.1);                              // arcs of uneven length, never a dashed ring
    float st = (1.0 - len) * q_hash1(h * 4.7);
    float a0 = (sec + st) / n * Q_TAU, a1 = (sec + st + len) / n * Q_TAU;
    float r0 = R * (0.9 + 0.2 * q_hash1(h * 3.3)), r1 = R * (0.9 + 0.2 * q_hash1(h * 5.7));
    float al;
    return ut_forked(p, r0 * float2(cos(a0), sin(a0)), r1 * float2(cos(a1), sin(a1)), sec * 3.7 + tick * 2.9 + sd, jag, al);
}

// ------------------------------------------------------------------------------------------------ the beast's spine
// A swooping path from S (in the sky) through the control point K to E (0, the struck centre), with a travelling
// undulation of amplitude amp. The visible tube runs from path parameter uT (tail) to uH (head).
float2 ut_path(float2 S, float2 K, float u, float amp, float wph)
{
    float2 b = (1.0 - u) * (1.0 - u) * S + 2.0 * (1.0 - u) * u * K;       // E = 0
    float2 tg = 2.0 * (1.0 - u) * (K - S) + 2.0 * u * (-K);
    float2 nr = normalize(float2(-tg.y, tg.x) + 1e-5);
    return b + nr * amp * sin(u * 7.5 - wph) * saturate(u * (1.0 - u) * 4.0);
}
// distance to the tapered tube: returns (signed distance, along 0 head .. 1 tail, across / radius), tangent (head-wards)
struct UtTube { float d; float along; float across; float2 tang; float r; };
UtTube ut_tube(float2 p, float2 S, float2 K, float uT, float uH, float amp, float wph, float R0)
{
    UtTube o; o.d = 1e3; o.along = 1.0; o.across = 0.0; o.tang = float2(0.0, 1.0); o.r = R0;
    float span = max(uH - uT, 1e-3);
    float2 prev = ut_path(S, K, uH, amp, wph);
    [loop] for (int i = 1; i <= 10; i++)
    {
        float al = i / 10.0;
        float2 cur = ut_path(S, K, uH - span * al, amp, wph);
        float2 pa = p - prev, ba = cur - prev;
        float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
        float a = (i - 1.0 + h) / 10.0;                                     // 0 head .. 1 tail
        float r = R0 * (0.34 + 0.66 * pow(saturate(1.0 - a), 0.42)) * (1.0 + 0.25 * exp(-a * 22.0));   // fix round: fuller body
        float dd = length(pa - ba * h) - r;
        if (dd < o.d) { o.d = dd; o.along = a; o.r = r; o.across = (ba.x * pa.y - ba.y * pa.x) / max(length(ba), 1e-5) / max(r, 1e-4); o.tang = -normalize(ba + 1e-5); }
        prev = cur;
    }
    return o;
}

// ------------------------------------------------------------------------------------------------ the matter slots
// One context per component, filled by the family's geometry for THIS pixel (weight 0 = not drawn), drawn once by
// ut_paintMatter (exactly one call site per matter1 component; matter2 painted from its ramp + one deferred field).
struct UtSlots
{
    float2 bP; float2 bDir; float bDens; float bAge; float bScale; float bW;   // body (cloud heart, beast, blades, summon)
    float2 iP; float iAge; float iScale; float iW;                            // impact (struck centre / cell)
    float2 gP; float gIn; float gScale; float gW;                             // ground (formation floor, residue)
    float2 rP; float rD; float rScale; float rW;                              // rim (formation ring, summoning circle)
    float2 pP; float2 pDir; float pReg; float pScale;                         // particles
    float al; float alD; float2 alP;                                          // alignment ornament (weight, distance, position)
};
UtSlots ut_slots0()
{
    UtSlots s;
    s.bP = 0.0; s.bDir = float2(0.0, -1.0); s.bDens = 0.0; s.bAge = 0.5; s.bScale = 1.0; s.bW = 0.0;
    s.iP = 0.0; s.iAge = 0.0; s.iScale = 1.0; s.iW = 0.0;
    s.gP = 0.0; s.gIn = 0.0; s.gScale = 1.0; s.gW = 0.0;
    s.rP = 0.0; s.rD = -9.0; s.rScale = 1.0; s.rW = 0.0;
    s.pP = 0.0; s.pDir = float2(0.0, -1.0); s.pReg = 0.0; s.pScale = 1.0;
    s.al = 0.0; s.alD = -9.0; s.alP = 0.0;
    return s;
}
// back to front: ground, rim, body (+ matter2 mottling), impact, particles (+ matter2's species), alignment ornament
// Options (defined by the including shader before this file; also used as compile-cost probes): UT_NO_GROUND, UT_NO_RIM,
// UT_NO_M2, UT_NO_IMPACT, UT_NO_PARTS, UT_NO_ALIGN drop that component's call site.
void ut_paintMatter(UtSlots s, float t, float e, float sd, inout QmPaint P)
{
    int m1 = qm_matter1(), m2 = qm_matter2(), v1 = qm_variant1(), v2 = qm_variant2();
    float w2 = qm_weight2();
#ifndef UT_NO_GROUND
    [branch] if (s.gW * s.gIn > 0.002)
    {
        QmCtx c = qm_ctx(s.gP, float2(0.0, -1.0), t, 0.5, e, s.gScale, sd, v1);
        qm_ground(m1, c, s.gIn, s.gW, P);
    }
#endif
#ifndef UT_NO_RIM
    [branch] if (s.rW * step(-1.5, s.rD) > 0.002)
    {
        QmCtx c = qm_ctx(s.rP, float2(0.0, -1.0), t, 0.5, e, s.rScale, sd + 13.0, v1);
        qm_rim(m1, c, s.rD, s.rW, P);
    }
#endif
    float r2 = 0.0;
    [branch] if (s.bW * s.bDens > 0.002)
    {
        QmCtx c = qm_ctx(s.bP, s.bDir, t, s.bAge, e, s.bScale, sd + 3.0, v1);
        qm_body(m1, c, s.bDens, s.bW, P);
        r2 = s.bDens * s.bW;
    }
    // matter2 (contract 2.5 / 7a.4): ONE read of its ramp per pixel, painted as veins through the body and as motes in
    // the particle region (dark matters occlude instead). qm_accentField(m2, ...) was measured at ~180 CPU s of fxc per
    // variant (all 25 matters' accents inlined for a dynamic m2; FAMILY_ULTIMATE.md section 8), so it is not called.
#ifndef UT_NO_M2
    float drk2 = ut_darkMatter(m2);
    [branch] if (w2 * (r2 + s.pReg) > 1e-4)
    {
        float n = qn_fbm(s.bP * 0.33 + sd * 0.017 + float2(0.0, -0.06) * t * (1.0 - Q_CALM));
        float3 c2 = qm_color(m2, v2, lerp(lerp(0.4, 0.72, n), 0.05, drk2));
        float k = saturate(r2 * smoothstep(0.45, 0.75, n)) * w2 * 0.8;
        float2 g = s.pP * 3.2 - s.pDir * t * 0.9 * (1.0 - Q_CALM);
        float2 id = floor(g), f = frac(g) - 0.5;
        float h = q_hash1(dot(id, float2(17.13, 3.71)) + sd);
        float2 o = (float2(q_hash1(h * 91.7), q_hash1(h * 47.3)) - 0.5) * 0.6;
        float mote = qm_fill(length(f - o) * 0.3125 - 0.03) * step(0.74, h) * saturate(s.pReg) * w2 * step(0.5, Q_QUALITY);
        qm_shadeMap(P, (k + mote) * drk2, c2);
        qm_over(P, c2, k * (1.0 - drk2));
        qm_over(P, saturate(c2 * 1.2 + 0.05), mote * 0.85 * (1.0 - drk2));
    }
#endif
#ifndef UT_NO_IMPACT
    [branch] if (s.iW > 0.002)
    {
        // catalogue round: the families' impact weight is a 0/1 gate (the branch above), so the component gets the
        // constant 1: a dynamic weight made the library's secondary-rendition loop bounds (qa_sec(w)) dynamic and
        // ps_4_0 (Unity D3D11, target 3.5) failed with X4007 "array index out of bounds" at QebMatterA.cginc(22)
        QmCtx c = qm_ctx(s.iP, float2(0.0, -1.0), t, s.iAge, e, s.iScale, sd + 11.0, v1);
        qm_impact(m1, c, 1.0, P);
    }
#endif
#ifndef UT_NO_PARTS
    [branch] if (s.pReg > 0.002)
    {
        QmCtx c = qm_ctx(s.pP, s.pDir, t, 0.5, e, s.pScale, sd + 17.0, v1);
        qm_particles(m1, c, s.pReg, 1.0, P);
    }
#endif
#ifndef UT_NO_ALIGN
    [branch] if (s.al > 0.002)
    {
        QmCtx c = qm_ctx(s.alP, float2(0.0, -1.0), t, 0.5, e, 2.0, sd + 23.0, v1);
        qo_alignment(Q_ALIGN, c, s.alD, s.al, P);
    }
#endif
}
#endif
