// QEB v0.5.3 matter group B: gravity void space time soul mind light shadow disintegration bone swarm maw gold
// (original procedural work of this project; principles from docs/v053_elemental_animation/ARTISTIC_RESEARCH.md,
// targets from ART_DIRECTION.md sheets 7-11, 14-16, 18, 19, 21-23; contract ART_TECH_CONTRACT.md draft 3).
// Owner: group-B matter artist. Included by QebMatter.cginc after QebLook.cginc; every qmB_* returns false for a matter
// this group does not own. Private helpers use the prefix qb_.
//
// Conventions of this file (see docs/v053_elemental_animation/MATTER_B.md):
//  - iso units (one cell width), y grows DOWN the screen; px = q_px() = one screen pixel; line widths floored at 1.5 px
//    through qb_stroke / q_strokeA(d, 0.75 px) (q_strokeA takes a HALF-width; qm_stroke's 1.5 px half-width floor made
//    round-0 hairlines 3-4 px wide, so this file no longer calls qm_stroke).
//  - every non-void function has a single return at its end (the dispatchers compute `ok` first).
//  - body(dens): dens is the family's shape field, 1 inside, 0 outside, edge at 0.5. Where a body needs a distance to
//    its own border it uses the estimate e = (dens - 0.5) * 0.6 iso (the soft edge of the lab gallery, 0.6 iso wide);
//    families that build dens with another softness get proportionally thicker or thinner rims, never broken ones.
//  - centric matters (gravity, void, maw, mind, time) organise their body around the component origin c.p = 0.
//  - impact(age): the timeline of the sheet, in fractions of the component's life (c.age 0..1).
//  - motion speeds follow qb_spd(variant) x qb_mo() (reduced motion: slow drift, no warping, no strobing; shape seeds
//    frozen through c.ts which QebMatter.cginc freezes in reduced motion).
//  - quality 0 drops the secondary species (particles inside bodies, motes, fog detail).
#ifndef QEB_MATTER_B_INCLUDED
#define QEB_MATTER_B_INCLUDED
// Compile modes (ART_TECH_CONTRACT 7a, defined in QebLook.cginc): QEB_ONLY_MATTER n > 0 = per-matter variant (only
// matter n's dispatch is live here), -1 = base shader (no group-B dispatch: accents only), 0 = every matter (lab
// galleries only). QB_ON uses == comparisons only (fxc evaluates "-1 > 0" as true). The fallback define below only
// matters if this file is ever included without QebLook.cginc.
#ifndef QEB_ONLY_MATTER
#define QEB_ONLY_MATTER 0
#endif
#define QB_ON(id) (QEB_ONLY_MATTER == 0 || QEB_ONLY_MATTER == (id))

// ------------------------------------------------------------------------------------------------ ramps
// 13 matters x 8 variants x 4 stops (shadow, body, bright, core), from ART_DIRECTION.md (validated by scripts/v053/ramps.py)
static const uint QB_RAMP[416] = {
    // 7 gravity (natural: bruise-violet / umber, MATTER_REVIEW_R0 round 1; ART_DIRECTION had 0a0610 3a1a4a 7a3a8a d6a0ee)
    0x0e080a, 0x40223a, 0x86584c, 0xd8b090,
    0x0c0804, 0x4a3414, 0xa8782a, 0xf0c870,
    0x160a26, 0x4a1680, 0x9e2bcd, 0xe384f5,
    0x04060e, 0x1a2450, 0x3a5aa8, 0xa0c0f0,
    0x0a0204, 0x3a0a12, 0x8a1a24, 0xe06048,
    0x120c06, 0x4a3a1a, 0xb08a40, 0xf4dca0,
    0x040c0a, 0x12382e, 0x2a8a6a, 0xa0e8c8,
    0x06020e, 0x2a0e4a, 0x6a2aa8, 0xc890f0,
    // 8 void
    0x06030b, 0x23103d, 0x8a2a96, 0xe47ae0,
    0x050404, 0x1a1208, 0xb98626, 0xf8d628,
    0x08020c, 0x3a0c4a, 0xc02ab0, 0xff8ae8,
    0x02040a, 0x0e1a3a, 0x2a5ab0, 0x7ab8f0,
    0x060204, 0x2a0408, 0xc4202a, 0xff8a5a,
    0x060406, 0x1e1418, 0xc8a050, 0xf8e4a0,
    0x040a04, 0x143a14, 0x3aa848, 0xa8f0a0,   // round 4: jade moved off the teal ground bin (was 0a2a24 2aa088)
    0x06030b, 0x1e0e44, 0x6a3ad0, 0x9d7bff,
    // 9 space
    0x0b1020, 0x2c3d63, 0x7f9cc8, 0xdff0ff,
    0x14100a, 0x4a3c22, 0xb8a070, 0xf4e8c8,
    0x041420, 0x0e5a78, 0x2cd8e8, 0xb8fcfc,
    0x060c22, 0x1c3270, 0x4a78d0, 0xc0d8ff,
    0x100406, 0x3a1018, 0xa02a3a, 0xf0a0a8,
    0x141008, 0x4e4028, 0xc8b078, 0xfbf0d4,
    0x06140f, 0x1a4a3c, 0x5ab89a, 0xd0f4e8,
    0x0a0618, 0x2a1e5a, 0x7a62c8, 0xdcd0ff,
    // 10 time
    0x1d140b, 0x7a5a2e, 0xc9a350, 0xf1dc8a,
    0x241808, 0x8a6420, 0xd8a840, 0xf8e090,
    0x2a1a08, 0x9a6a1a, 0xe8b84a, 0xfbe8a0,
    0x0e1a2e, 0x1f3f78, 0x4f84d8, 0xc4dcf8,   // round 4: azure moved off the teal ground bin (was 1f5f5c 4fb7aa)
    0x140806, 0x5a2a18, 0xb8502a, 0xf0b080,
    0x2a2010, 0x9a7e40, 0xe0c070, 0xfbefc4,
    0x0c201a, 0x2a6a50, 0x6abf98, 0xd0f0d8,
    0x120e1e, 0x4a3a5a, 0x9a80b8, 0xe0d4f0,
    // 11 soul (natural: cold cyan-blue off the map teal, MATTER_REVIEW_R0 round 1; ART_DIRECTION had 0d1f22 2c6a60 4fb7a6 b6fff0)
    0x0c1a28, 0x2a5c80, 0x5cb8ec, 0xc8ecff,
    0x2a2010, 0x8a7440, 0xd8c070, 0xf8f0c0,
    0x081a30, 0x1a6ad0, 0x58b8ff, 0xd8f4ff,   // hot (round 3: off the map teal, R2 cross-cutting 7)
    0x0a1830, 0x2a5a9a, 0x6aa8e8, 0xcce4ff,
    0x12060a, 0x5a1a2a, 0xb84a6a, 0xf4a8c0,
    0x2e2a20, 0x8a7a5a, 0xe6d8a0, 0xfcf2d0,
    0x0a2018, 0x1e7050, 0x50c890, 0xc8fadc,
    0x1e0a28, 0x542069, 0xa24aa8, 0xef97eb,
    // 14 mind
    0x1a0f2a, 0x6a3a9a, 0xc070d8, 0xffd0f4,
    0x2a1e10, 0x8a6a3a, 0xe0b060, 0xfbe8b0,
    0x200a30, 0x8a2ab8, 0xe060f0, 0xffc8f8,
    0x0e1430, 0x3a4a9a, 0x7a90e8, 0xd0dcff,
    0x1a0410, 0x6a1a4a, 0xc83a7a, 0xffa8c8,
    0x3a2a40, 0xa48ac8, 0xf0d090, 0xfcf0d8,
    0x0c2420, 0x2a7a6a, 0x6ad0c0, 0xd0f8f0,
    0x10082a, 0x4a2a8a, 0x8a60e0, 0xe0d0ff,
    // 15 light
    0x4a3a1e, 0xb8924a, 0xf0d27a, 0xfffdf0,
    0x4a3010, 0xb8862a, 0xf4c850, 0xfff4c0,
    0x5a4418, 0xe0b040, 0xfff0a0, 0xfffef6,
    0x1e2a40, 0x6a8ab8, 0xb8d0ec, 0xf4f8ff,
    0x2a0a08, 0xa02a1a, 0xf07a3a, 0xffd0a0,
    0x4a3416, 0xa8823f, 0xe8c56a, 0xfff3c8,
    0x1a3a2a, 0x4a9a6a, 0xa0e0b0, 0xf0fff0,
    0x1e1430, 0x6a4aa8, 0xb8a0f0, 0xf4eeff,
    // 16 shadow
    0x050408, 0x1a1420, 0x3a2a44, 0xb02a3a,
    0x060504, 0x1e1810, 0x4a3a20, 0xd8a840,
    0x08040a, 0x24142e, 0x5a2a6a, 0xff4a6a,
    0x030408, 0x10141e, 0x2a3448, 0x6aa0e0,
    0x080203, 0x1e0608, 0x4a0e14, 0xe0302a,
    0x060504, 0x201a14, 0x4a3a28, 0xf0c870,
    0x030605, 0x0e1a16, 0x24443a, 0x4ae0a8,
    0x050310, 0x140c2a, 0x34206a, 0xa070ff,
    // 18 disintegration (natural: violet-magenta unstable edge, MATTER_REVIEW_R0 round 1; ART_DIRECTION had 2a2020 6a2a3a e0602a f8b070)
    0x201624, 0x52204e, 0xc83cae, 0xf4a6e4,
    0x2a2010, 0x6a4a20, 0xe0a030, 0xf8e090,
    0x2a1010, 0x8a2020, 0xff5a2a, 0xffc890,
    0x10141e, 0x2a3a5a, 0x5a9ae0, 0xc0e0ff,
    0x100404, 0x3a0a0a, 0xc0202a, 0xff8a5a,
    0x2a2418, 0x6a5a3a, 0xe0c070, 0xfbefc0,
    0x0c1a16, 0x1e4a3a, 0x3ac89a, 0xb8f8e0,
    0x140e20, 0x3a2050, 0x9a6cf0, 0xe0c8ff,
    // 19 bone
    0x3a3226, 0x8a7a5e, 0xd8c8a0, 0xf2e8cc,
    0x3a2a14, 0x9a7a3a, 0xe0c070, 0xf8e8b0,
    0x2a1a14, 0x8a6a50, 0xe8c890, 0xffe0a0,
    0x2a3440, 0x6a86a0, 0xa8c4e0, 0xdce8f4,
    0x1a0a08, 0x5a3a2e, 0xb0806a, 0xe8c0a0,
    0x4a3e2a, 0xb09a6a, 0xf0dca0, 0xfff4d4,
    0x1a2a22, 0x5a8a70, 0xa8d8b8, 0xe0f8e8,
    0x1a1420, 0x5a4a6a, 0xa490c4, 0xe8e0f4,
    // 21 swarm (natural: darker amber-black, MATTER_REVIEW_R0 round 1; ART_DIRECTION had 1e1a10 6a5a2a c8a040 f4e090)
    0x140e06, 0x5a3e14, 0xc8902c, 0xf4d080,
    0x2a1e08, 0x8a6a1a, 0xe0b030, 0xfbe890,
    0x2a1a08, 0xb0701a, 0xffb030, 0xffe8a0,
    0x0a1430, 0x1a3c90, 0x4a7ee8, 0xc0d8ff,   // round 4: azure moved off the teal ground bin (was 1a6a8a 4ac0e0)
    0x140606, 0x5a1a14, 0xb04020, 0xf0a060,
    0x2a2414, 0x8a7a4a, 0xe0c870, 0xfbf0c8,
    0x0a2014, 0x2a7040, 0x6ac878, 0xd0f8c8,
    0x120a1e, 0x3a2a5a, 0x7a5ac0, 0xd8c8ff,
    // 22 maw
    0x100606, 0x5a1a14, 0xa8502a, 0xe8a060,
    0x140c04, 0x6a4a1a, 0xc09040, 0xf0d890,
    0x1a0604, 0x8a2010, 0xe0602a, 0xffc080,
    0x0e1612, 0x2b4a3e, 0x6fae96, 0xc9e0c0,
    0x0a0203, 0x4a0a10, 0xa01a20, 0xf06a40,
    0x1a1408, 0x6a5a30, 0xc8a860, 0xf8e8b8,
    0x081410, 0x1e4a38, 0x4aa080, 0xb8e8d0,
    0x0a0410, 0x3a1240, 0x8a2a80, 0xe090d0,
    // 23 gold
    0x3a2408, 0x9a6a1a, 0xe8b440, 0xfff0b0,
    0x3a1a08, 0xa85a1a, 0xf0a040, 0xffe0a0,
    0x4a2008, 0xd07a10, 0xffc830, 0xfff4b8,
    0x1e2a3a, 0x5a7a9a, 0x90b4e4, 0xe4eef8,
    0x1e0806, 0x7a2a10, 0xd0702a, 0xffc070,
    0x4a3416, 0xb8902e, 0xf4d060, 0xfff4c8,
    0x102a1a, 0x4a7a3a, 0xc0c060, 0xf4f0b0,
    0x1a0e20, 0x5a3a40, 0xc09050, 0xf0d8a0
};

int qb_index(int m)
{
    int r = -1;
    if (m >= 7 && m <= 11) r = m - 7;
    else if (m >= 14 && m <= 16) r = m - 9;
    else if (m == 18 || m == 19) r = m - 10;
    else if (m >= 21 && m <= 23) r = m - 11;
    return r;
}
float3 qb_hex(uint x) { return float3((float)((x >> 16) & 255u), (float)((x >> 8) & 255u), (float)(x & 255u)) / 255.0; }
struct QbR { float3 s; float3 b; float3 h; float3 c; };
QbR qb_ramp(int m, int v)
{
    int i = (max(qb_index(m), 0) * 8 + clamp(v, 0, 7)) * 4;
    QbR r;
    r.s = qb_hex(QB_RAMP[i]); r.b = qb_hex(QB_RAMP[i + 1]); r.h = qb_hex(QB_RAMP[i + 2]); r.c = qb_hex(QB_RAMP[i + 3]);
    return r;
}
float3 qb_col(QbR r, float t) { return qm_ramp4(t, r.s, r.b, r.h, r.c); }

// ------------------------------------------------------------------------------------------------ shared helpers
// variant behaviour (ART_DIRECTION 0.3): speed, amount, darkness
float qb_spd(int v) { return v == QV_AZURE ? 0.7 : (v == QV_HOLY ? 0.8 : (v == QV_JADE ? 0.75 : (v == QV_HOT ? 1.2 : 1.0))); }
float qb_more(int v) { return v == QV_HOT ? 1.25 : (v == QV_JADE ? 0.8 : 1.0); }
float qb_dark(int v) { return v == QV_DEMONIC ? 1.25 : (v == QV_ABYSS ? 1.15 : 1.0); }
// reduced motion keeps a slow drift; q_time-like stepped time at hz, frozen in reduced motion
float qb_mo() { return lerp(1.0, 0.25, Q_CALM); }
float qb_step(float t, float hz) { return lerp(floor(t * hz) / hz, 0.0, Q_CALM); }
float qb_wrap(float x, float n) { return x - n * floor(x / n); }
float qb_ang(float2 p) { return atan2(p.y, p.x); }
// demonic variant: black hooked inner strokes inside a body (ART_DIRECTION 0.3)
void qb_demonInk(inout QmPaint P, int v, float2 p, float ts, float a)
{
    [branch] if (v != QV_DEMONIC || a <= 0.0) return;
    // black inner strokes: broken iso-lines of a slow noise (1.5-2 px), each segment ending in a darker hooked blot
    float r = qn_tex(p * 0.09 + float2(0.0, ts * 0.04) + 0.31).g;
    float seg = smoothstep(0.45, 0.6, qn_tex(p * 0.21 + 0.77).r);
    float ln = 1.0 - smoothstep(0.018, 0.04, abs(r - 0.5));
    qm_over(P, float3(0.035, 0.01, 0.015), a * ln * seg * 0.9);
    qm_over(P, float3(0.035, 0.01, 0.015), a * smoothstep(0.8, 0.86, r) * 0.6);
}
// a stroke of half-width w around d, floored at 0.75 px (a 1.5 px line; qm_stroke floors the HALF-width at 1.5 px,
// which made every v0.5.3 round-0 hairline 3-4 px wide)
float qb_stroke(float d, float w) { return q_strokeA(d, max(w, 0.75 * q_px())); }
// 4-point glint (stroke half-width 0.75 px = 1.5 px wide)
float qb_glint(float2 p, float r)
{
    float px = q_px();
    float d = min(q_sdBox(p, float2(max(r, px), 0.75 * px)), q_sdBox(p, float2(0.75 * px, max(r, px))));
    return max(qm_fill(d), qm_fill(length(p) - 1.0 * px));
}
// one particle per grid cell of size cs (iso); returns the offset from the particle centre (kept inside the cell margin)
float2 qb_grid(float2 p, float cs, float seed, out float4 h)
{
    float2 g = floor(p / cs);
    float2 h2 = q_hash2(g + seed * 0.731);
    h = float4(h2, q_hash(g + seed + 17.3), q_hash(g.yx + seed * 1.37 + 5.1));
    return p - (g + 0.25 + 0.5 * h2) * cs;
}
// polar lattice falling inward (log r) and turning (angular speed ~ 1/r): returns (radial offset, tangential offset)
// from the nearest lattice particle in iso units, and its hash in zw. inflow in lattice rings per second.
float4 qb_inflow(float2 p, float nRing, float nAround, float inflow, float spin, float s, float seed)
{
    float r = max(length(p), 1e-3), th = qb_ang(p);
    float a = log(r) * nRing + s * inflow;
    float b = (th + s * spin / max(r, 0.3)) / Q_TAU * nAround;
    float2 g = floor(float2(a, b)); float2 f = frac(float2(a, b));
    g.y = qb_wrap(g.y, nAround);
    float2 h = q_hash2(g + seed);
    float2 o = f - (0.3 + 0.4 * h);
    return float4(o.x * r / nRing, o.y * r * Q_TAU / nAround, h);
}
// round 4 (R3 3.3): rims are never perfect circles. qb_rimGaps: 1 on the band, 0 in 3 real gaps (unequal, 10-25 deg),
// slowly drifting; qb_rimW: a band-width factor varying >= 2:1 round the border
float qb_rimGaps(float th, float seed, float s)
{
    float g = sin(3.0 * th + 1.3 + seed * 1.7 + s * 0.05) + 0.55 * sin(5.0 * th + 0.4 + seed * 2.3);
    return smoothstep(-1.05, -0.8, g);
}
float qb_rimW(float th, float seed) { return 0.6 + 0.8 * qn_tex(float2(cos(th), sin(th)) * 0.13 + seed * 0.011 + 0.61).r; }
// the hexagonal tiling: distance to the nearest hex edge (iso) for hexes of circumradius s; id in zw
float4 qb_hexTile(float2 p, float s)
{
    float2 k = float2(1.0, 1.7320508) * s;
    float2 a = p - k * floor(p / k + 0.5) * float2(1.0, 1.0);
    float2 b = p - k * (floor((p - k * 0.5) / k + 0.5) + 0.5);
    float2 g = dot(a, a) < dot(b, b) ? a : b;
    float2 id = p - g;
    float2 q = abs(g);
    float edge = s * 0.8660254 - max(q.x * 0.8660254 + q.y * 0.5, q.y);   // > 0 inside
    return float4(edge, length(g), id);
}

// ================================================================================================ 7 GRAVITY
// Identity (round 3; MATTER_REVIEW_R2 cross-cutting 1): MASS AND INFALL. Gravity owns, and the rest of the dark family
// may not use: debris streaking INWARD on tightening spiral paths and ACCELERATING (the lattice coordinate is
// (r/rad)^1.6, so a chip's speed grows as it falls), broad umber dust arms wound round the well (the only spiral of the
// dark family), compression FOLDS of the floor (radial creases converging on the centre: a dark trough and a 1 px lit
// ridge, tapering outward; never concentric arcs), the map pressed darker toward the centre (and lensed toward it in a
// body), and a CORE OF COMPACTED RUBBLE (lumpy, chunked, lit from above, cracked) that squeezes in pulses. Never: tiled
// wells, concentric thin arcs, a dark lens or disc with a lit edge.
#define QB_DUST float3(0.353, 0.251, 0.188)
// lensing (bodies only, through qm_refract): the map is pulled toward the well; offset capped at 10 px
float2 qb_gravLens(float2 p, float rad, float k)
{
    float r = length(p) + 1e-4;
    float f = rad * rad / (r * r + 0.2 * rad * rad);
    return p / r * min(f * 4.0 * q_px(), 10.0 * q_px()) * k * smoothstep(0.0, 0.2 * rad, r) * smoothstep(rad * 1.5, rad * 0.7, r);
}
// spiral infall lattice. A chip keeps its lattice cell (a, b): a = (r/rad)^1.6 nR + s fall shrinks r ever faster;
// b = (th + tw log(r/rad)) / TAU nA keeps it on the spiral th = C - tw log r (it turns as it falls). Returns the chip
// offset in its own frame (x along its motion, y across) and its hash in zw; near = 1 - r/rad; cl = the smaller cell
// size (iso), so that a stretched chip is never cut by its cell.
float4 qb_gravLat(float2 p, float rad, float nR, float nA, float fall, float tw, float s, float seed, out float near, out float cl)
{
    float r = max(length(p), 1e-3), th = qb_ang(p);
    float x = r / rad;
    float A = 1.6 * nR * pow(x, 0.6) / rad;                                 // da/dr
    float a = pow(x, 1.6) * nR + s * fall;
    float b = (th + tw * log(x)) / Q_TAU * nA;
    float2 g = floor(float2(a, b)); float2 f = frac(float2(a, b));
    g.y = qb_wrap(g.y, nA);
    float2 h = q_hash2(g + seed);
    float2 o = f - (0.3 + 0.4 * h);
    float orad = o.x / A;
    float otan = o.y * r * Q_TAU / nA - tw * orad;
    float2 m = normalize(float2(-1.0, tw));                                 // motion in (radial, tangential)
    near = saturate(1.0 - x);
    cl = min(1.0 / A, r * Q_TAU / nA / sqrt(1.0 + tw * tw));
    return float4(dot(float2(orad, otan), m), dot(float2(orad, otan), float2(-m.y, m.x)), h);
}
// one rock chip in its motion frame: a 1 px dark under-stroke, an umber / bruise body, a lit leading cap (>= 35 luma
// above the map: the ramp's top stops), and a fading streak behind it whose length grows with the speed
void qb_gravChip(QbR R, float4 q, float rr, float stretch, float k, float tone, inout QmPaint P)
{
    float px = q_px();
    float2 sh = q_rot(float2(q.x / stretch, q.y), tone * 3.0);             // an angular fragment (rotated rhombus)
    float dd = qm_sdRhombus(sh, float2(rr * 1.25, rr * 0.85));
    float tl = rr * stretch * 2.2;                                          // streak length behind the chip
    float u = saturate(-q.x / max(tl, 1e-4));
    float st = qm_fill(abs(q.y) - rr * 0.7 * (1.0 - u)) * step(q.x, 0.0) * (1.0 - u);
    qm_shadeMap(P, k * max(qm_fill(dd - 1.0 * px), st * 0.6) * 0.8, float3(0.0, 0.0, 0.0));
    qm_over(P, lerp(QB_DUST, R.b, 0.4), k * st * 0.55);
    qm_over(P, lerp(QB_DUST * 0.8, R.b, tone), k * qm_fill(dd));
    qm_over(P, lerp(R.h, R.c, 0.6 + 0.3 * tone), k * qm_fill(dd) * step(0.0, q.x * 0.8 - q.y * 0.6 + rr * 0.15) * 0.9);   // lit leading facet
}
// spiral debris: two decorrelated lattices (small chips and fewer 4-6 px rocks), swallowed before the core
void qb_gravChips(QbR R, float2 p, float rad, float k, float s, float spd, float seed, float keepP, inout QmPaint P)
{
    [branch] if (k <= 0.0 || length(p) > rad * 1.05) return;
    float px = q_px(); float near, cl;
    float r = length(p);
    float fade = smoothstep(rad, rad * 0.8, r) * smoothstep(0.12 * rad, 0.3 * rad, r);
    float4 q = qb_gravLat(p, rad, 3.2, 11.0, 0.55 * spd, 1.25, s, seed, near, cl);
    float rr = (1.4 + 0.7 * q.w) * px;
    float stretch = min(1.6 + 3.5 * near * near, 0.3 * cl / rr);
    qb_gravChip(R, q, rr, max(stretch, 1.0), k * fade * step(q.z, keepP), q.w, P);
    [branch] if (Q_QUALITY >= 0.5)
    {
        float4 q2 = qb_gravLat(q_rot(p, 1.3), rad, 1.6, 6.0, 0.38 * spd, 1.25, s, seed + 31.0, near, cl);
        float rr2 = (2.0 + 1.1 * q2.w) * px;
        float stretch2 = min(1.2 + 1.8 * near * near, 0.3 * cl / rr2);
        qb_gravChip(R, q2, rr2, max(stretch2, 1.0), k * fade * step(q2.z, keepP * 0.75), q2.w, P);
    }
}
// broad umber dust arms wound round the well (log spiral, the same twist as the debris paths) and scrolling inward
void qb_gravDust(QbR R, float2 p, float rad, float tw, float k, float s, float spd, float seed, inout QmPaint P)
{
    float r = max(length(p), 1e-3), th = qb_ang(p), x = r / rad;
    [branch] if (k <= 0.0 || x > 1.3) return;
    float sp = th + tw * log(x);
    float arms = qn_fbm(float2(cos(sp), sin(sp)) * 0.16 + float2(log(x) * 0.22 + s * 0.05 * spd, seed * 0.011));
    float m = smoothstep(0.46, 0.7, arms) * smoothstep(1.2, 0.55, x) * smoothstep(0.08, 0.3, x);
    qm_over(P, lerp(QB_DUST, R.b, 0.35 + 0.4 * (1.0 - x)), k * m * 0.5);
    qm_over(P, lerp(R.h, QB_DUST, 0.35), k * m * smoothstep(0.62, 0.78, arms) * 0.35);
}
// compression folds: n radial creases converging on the centre (a gentle spiral, half the debris twist), of different
// lengths, a dark trough 1-3 px wide tapering outward with a soft pinch shade and a 1 px lit ridge on one side
void qb_gravFolds(QbR R, float2 p, float rad, float r0, float tw, float k, float s, float seed, float n, inout QmPaint P)
{
    float px = q_px(); float r = max(length(p), 1e-3), th = qb_ang(p);
    float x = r / rad;
    [branch] if (k <= 0.0 || x > 1.05 || r < r0 * 0.7) return;
    float a = th + 0.5 * tw * log(x) + (qn_tex(float2(r * 0.12, seed * 0.013)).r - 0.5) * 0.6;
    float sec = Q_TAU / n;
    float idx = floor(a / sec + 0.5);
    float hh = q_hash(float2(qb_wrap(idx, n), seed));
    float la = (a - idx * sec - (hh - 0.5) * sec * 0.5) * r;
    float len = rad * (0.45 + 0.55 * frac(hh * 7.31));
    float u = saturate((r - r0) / max(len - r0, 1e-3));
    float hw = lerp(1.5 * px, 0.5 * px, u) * (0.8 + 0.4 * sin(s * 2.2 + hh * 9.0) * (1.0 - Q_CALM));
    float on = step(0.18, hh) * (1.0 - smoothstep(0.7, 1.0, u)) * smoothstep(0.0, 0.06, u);
    qm_shadeMap(P, k * on * exp(-abs(la) / (5.0 * px)) * 0.3, R.s);
    qm_shadeMap(P, k * on * qm_fill(abs(la) - hw) * 0.8, float3(0.0, 0.0, 0.0));
    qm_over(P, lerp(R.b, R.h, 0.6), k * on * q_strokeA(la - hw - 1.0 * px, 0.5 * px) * 0.7);
}
// the core: a lump of compacted rubble (5 slowly turning sectors split into an inner and an outer chunk, dark cracks
// between chunks, faces lit from the upper left) with a contact shade around it; rc is its mean radius
void qb_gravCore(QbR R, float2 p, float rc, float k, float s, float seed, inout QmPaint P)
{
    float px = q_px(); float r = length(p);
    [branch] if (k <= 0.0 || rc <= 0.5 * px || r > rc * 1.8 + 6.0 * px) return;
    float th = qb_ang(p);
    float lump = qn_tex(float2(cos(th), sin(th)) * 0.11 + seed * 0.013 + float2(s * 0.006, 0.0)).r - 0.5;
    float d = r - rc * (1.0 + 0.6 * lump);
    qm_shadeMap(P, k * qm_soft(d - 2.0 * px, 3.0 * px) * 0.3, QB_DUST * 0.6);   // round 4: no black dot under the knot
    float sec = Q_TAU / 5.0;
    float a = th + s * 0.3 + (qn_tex(p * 0.3 + seed * 0.02).r - 0.5) * 0.8;
    float ai = floor(a / sec); float hA = q_hash(float2(qb_wrap(ai, 5.0), seed));
    float rs = rc * (0.42 + 0.25 * hA);
    float crack = min((0.5 - abs(frac(a / sec) - 0.5)) * sec * r, abs(r - rs));
    float tone = frac(hA * 7.7 + step(r, rs) * 0.37);
    float up = saturate(0.55 - dot(p / max(rc, 1e-3), float2(0.5, 0.7)) * 0.6);
    float3 col = lerp(lerp(QB_DUST, R.b, 0.5) * 1.15, R.h * 0.85, tone * 0.6);   // a bright compressed knot of umber
    col = lerp(col, lerp(R.h, R.c, 0.5), (0.3 + up * 0.6) * smoothstep(0.8 * px, 2.5 * px, crack));
    qm_over(P, col, k * qm_fill(d));
    qm_over(P, QB_DUST * 0.5, k * qm_fill(d) * (1.0 - smoothstep(0.5 * px, 1.2 * px, crack)) * 0.8);
}
float2 qb_gravRefr(QmCtx c, float dens)
{
    return qb_gravLens(c.p, c.scale * 2.4, saturate(dens * 1.6) * (0.7 + 0.3 * c.energy));
}
// body: ONE well for the whole shape (the component origin; never tiled): the shape is floor pulled toward it, pressed
// darker by density, folds converging on the origin, dust arms and spiral debris streaking in; lensed by qb_gravRefr
void qb_gravBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GRAVITY, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * (0.75 + 0.25 * c.energy) * qb_more(c.variant);
    float rad = c.scale * 2.6, r = length(c.p), s = c.t * qb_mo();
    // no flat fill: the shape's edge is eaten by dust lanes dragged toward the well (the lanes, not dens, make the edge)
    float sp = qb_ang(c.p) + 1.25 * log(max(r, 1e-3) / rad);
    float lane = qn_fbm(float2(cos(sp), sin(sp)) * 0.3 + float2(log(max(r, 1e-3) / rad) * 0.5 + s * 0.06 * spd, c.seed * 0.01));
    float m = smoothstep(0.25, 0.7, dens + (lane - 0.5) * 1.3);
    [branch] if (k * m <= 0.0) return;
    qm_shadeMap(P, k * m * (0.2 + 0.4 * smoothstep(0.4, 0.7, lane)), R.s + float3(0.08, 0.05, 0.07));
    qb_gravFolds(R, c.p, rad, c.scale * 0.2, 1.25, k * m, s, c.seed, 13.0, P);
    qb_gravDust(R, c.p, rad, 1.25, k * m, s, spd, c.seed, P);
    qb_gravChips(R, c.p, rad * 1.1, k * m, s, spd, c.seed, 0.85, P);
    qb_gravCore(R, c.p, c.scale * 0.16, k * m, s, c.seed, P);
    qb_demonInk(P, c.variant, c.p, c.ts, k * m);
}
void qb_gravImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GRAVITY, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, px = q_px(), rad = c.scale * 1.15, r = length(c.p), s = c.t * qb_mo();
    // timeline (fractions of the 1.6 s life): 0-0.2 gather: debris starts streaming in from 1.4 rad, the floor presses
    // darker and folds begin; 0.17-0.3 IMPLOSION: a broad broken dust front contracts into the centre and the rubble core
    // slams together (2-frame hold); 0.3-0.82 sustain: accelerating spiral debris, dust arms, deepening folds, the core
    // squeezing twice; 0.82-1 release: the core crumbles and its rubble DROPS (it is heavy), the dust settles
    float gat = q_easeIn(qm_win(t, 0.0, 0.2));
    float sus = qm_win(t, 0.22, 0.3) * (1.0 - qm_win(t, 0.82, 0.9));
    float rel = qm_win(t, 0.82, 1.0);
    float press = max(gat * 0.65, sus) * (1.0 - rel);
    qm_shadeMap(P, w * press * pow(saturate(1.0 - r / (rad * 1.25)), 0.8) * 0.45, R.s + float3(0.12, 0.07, 0.06));
    qb_gravFolds(R, c.p, rad * 1.15, c.scale * 0.14, 1.25, w * press, s, c.seed, 9.0, P);
    qb_gravDust(R, c.p, rad * 1.1, 1.25, w * max(gat * 0.6, sus) * (1.0 - rel), s, spd, c.seed, P);
    qb_gravChips(R, c.p, min(rad * 1.4, c.scale * 1.25), w * max(gat, sus) * (1.0 - rel), s, spd * 2.4, c.seed, 0.75, P);
    // the implosion front: a broad (5-8 px) broken dust band contracting from 1.3 rad into the core, accelerating
    float fr = qm_win(t, 0.15, 0.27) * 0.0;   // round 4: the contracting dust front read as a huge faint arc: removed
    [branch] if (fr > 0.0 && fr < 1.0)
    {
        float rf = rad * 1.3 * (1.0 - q_easeIn(fr)) + c.scale * 0.14;
        float bw = (5.0 + 3.0 * (1.0 - fr)) * px;
        float th = qb_ang(c.p);
        float brk = smoothstep(0.38, 0.55, qn_tex(float2(cos(th), sin(th)) * 0.12 + c.seed * 0.01).r);
        float band = qm_soft(abs(r - rf) - bw, 2.0 * px) * brk;
        qm_shadeMap(P, w * band * 0.55, R.s);
        qm_over(P, lerp(QB_DUST, R.b, 0.5), w * band * 0.6 * smoothstep(0.35, 0.65, qn_tex(c.p * 0.5 + c.seed * 0.02).r));
        qm_over(P, lerp(R.h, R.c, 0.2), w * brk * q_strokeA(r - rf + bw, 0.6 * px) * 0.5);   // lit outer lip of the dust
    }
    // the core: slams together at 0.27, squeezes at 0.5 and 0.68 (a quick 15 % contraction), crumbles at 0.82
    float form = q_easeOut(qm_win(qm_hold(t * 1.6, 0.43, 2.0) / 1.6, 0.25, 0.29));
    float sq = 1.0 - 0.15 * (qm_bell(t, 0.48, 0.56) + qm_bell(t, 0.66, 0.74));
    float rc = c.scale * 0.2 * form * sq * (1.0 - 0.6 * rel);
    qb_gravCore(R, c.p, rc, w * (1.0 - smoothstep(0.85, 0.95, t)), s, c.seed, P);
    // slam puff: low dust thrown sideways along the floor at the slam (flattened, 2-3 lumps)
    float pf = qm_win(t, 0.27, 0.45);
    [branch] if (pf > 0.0 && pf < 1.0)
    {
        float2 q = c.p * float2(0.6, 1.6);
        float pr = length(q) - c.scale * (0.15 + 0.4 * q_easeOut(pf));
        float pn = qn_tex(q * 0.4 + c.seed * 0.03).r;
        qm_over(P, lerp(QB_DUST, R.h, 0.25), w * qm_soft(pr, 0.25) * smoothstep(0.45, 0.7, pn) * (1.0 - pf) * 0.6);
    }
    // release: 7 pieces of the crumbling core drop with gravity (y = g tau^2), tumbling, then hit and stop
    [branch] if (rel > 0.0)
    {
        float tau = (t - 0.82) * 1.6;
        [loop] for (int i = 0; i < 7; i++)
        {
            float2 h = q_hash2(float2(i, c.seed + 5.0));
            float2 o = float2((h.x - 0.5) * c.scale * 0.5 + (h.x - 0.5) * tau * 0.8, min(3.2 * tau * tau, c.scale * 0.5 + h.y * 0.2) - h.y * c.scale * 0.15);
            float rr = (1.6 + 1.6 * h.y) * px;
            float2 lq = c.p - o;
            float dd = length(lq * float2(1.0, 1.0 + 0.4 * h.x)) - rr;
            qm_shadeMap(P, w * qm_fill(dd - px) * 0.8 * (1.0 - smoothstep(0.85, 1.0, t)), float3(0.0, 0.0, 0.0));
            qm_over(P, lerp(QB_DUST * 0.7, R.b, h.x), w * qm_fill(dd) * (1.0 - smoothstep(0.88, 1.0, t)));
            qm_over(P, lerp(R.h, R.c, 0.4), w * qm_fill(length(lq - float2(-0.3, -0.4) * rr) - rr * 0.5) * (1.0 - smoothstep(0.88, 1.0, t)) * 0.8);
        }
    }
}
void qb_gravGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GRAVITY, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float r = length(c.p) + 1e-4, th = qb_ang(c.p), s = c.t * qb_mo();
    // one well in the floor (the only spiral of the dark family): no disc edge (the pressure fades out raggedly), broad
    // dust arms, folds converging, spiral debris accelerating in, a rubble core squeezing every 1.4 s
    float rag = qn_fbm(float2(cos(th), sin(th)) * 0.12 + c.seed * 0.01) - 0.5;
    float rad = c.scale * 0.95;
    float k = w * inside * smoothstep(rad * (1.05 + 0.3 * rag), rad * 0.5, r);
    [branch] if (k <= 0.0) return;
    qm_shadeMap(P, k * pow(saturate(1.0 - r / rad), 0.7) * 0.35 * smoothstep(0.05 * rad, 0.25 * rad, r), R.s + float3(0.12, 0.07, 0.06));
    qb_gravFolds(R, c.p, rad, c.scale * 0.08, 1.3, k, s, c.seed, 11.0, P);
    qb_gravDust(R, c.p, rad, 1.3, k, s, spd * 0.8, c.seed, P);
    qb_gravChips(R, c.p, rad * 1.1, k, s, spd * 0.9, c.seed + 9.0, 0.55, P);
    float sq = 1.0 - 0.14 * qm_bell(frac(s / 1.4), 0.0, 0.2);
    qb_gravCore(R, c.p, c.scale * 0.075 * sq, k, s, c.seed, P);
    qb_demonInk(P, c.variant, c.p, c.ts, k * 0.6);
}
void qb_gravRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GRAVITY, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float r = length(c.p), th = qb_ang(c.p), s = c.t * qb_mo();
    // a pressed band inside the border (width 2:1, 2-4 real gaps) that rubble falls INTO from outside: chips cross it
    // radially toward the centre, accelerating, with streaks; short folds point inward; a 1 px under-stroke outside
    float2 cs2 = float2(cos(th), sin(th));
    float nw = qn_tex(cs2 * 0.1 + c.seed * 0.01 + 0.37).r;
    float gap = smoothstep(-1.0, -0.72, sin(3.0 * th + 1.7 + c.seed) + 0.45 * sin(5.0 * th + 0.6 + 2.0 * c.seed));   // 3 real gaps
    float bw = 0.35 + 0.55 * smoothstep(0.3, 0.7, nw);
    float band = smoothstep(-0.06, 0.08, d) * smoothstep(bw + 0.15, bw * 0.3, d) * gap;
    qm_shadeMap(P, w * band * (0.35 + 0.35 * saturate(d / bw)), R.s + float3(0.06, 0.04, 0.05));
    float dust = qn_fbm(float2(th * 1.3, d * 0.5 - s * 0.12 * spd) + c.seed * 0.01);
    qm_over(P, lerp(QB_DUST, R.b, 0.4), w * band * smoothstep(0.45, 0.72, dust) * 0.5);
    qm_underStroke(P, d + 0.02, 0.5 * px, 0.45 * w * gap, R.s);
    // chips: lanes around the border, each chip falling inward (d grows) on an accelerating path u^2
    float rb = max(r + d, 0.5);
    float N = floor(rb * Q_TAU / 0.42);
    float lane = th / Q_TAU * N; float li = floor(lane); float hl = q_hash(float2(qb_wrap(li, N), c.seed + 2.0));
    float ph = frac(s * (0.55 + 0.4 * hl) * spd + hl * 5.3);
    float u = ph * ph;                                                      // accelerating
    float dc = lerp(-0.45, bw + 0.1, u);                                    // the chip's depth
    float2 q = float2(d - dc, (frac(lane) - 0.5 - (hl - 0.5) * 0.4) * rb * Q_TAU / N);
    float rr = (1.2 + 0.6 * frac(hl * 7.0)) * px;
    float stretch = 1.2 + 2.5 * u;
    float on = step(0.35, hl) * smoothstep(0.0, 0.1, ph) * (1.0 - smoothstep(0.85, 1.0, ph)) * lerp(1.0, gap, 0.7);
    qb_gravChip(R, float4(q, hl, frac(hl * 3.7)), rr, stretch, w * on, frac(hl * 3.7), P);
    // short folds pointing inward from the band's outer edge
    float fN = floor(rb * Q_TAU / 0.9);
    float fl = th / Q_TAU * fN; float fi = floor(fl); float hf = q_hash(float2(qb_wrap(fi, fN), c.seed + 8.0));
    float la = (frac(fl) - 0.5 - (hf - 0.5) * 0.5) * rb * Q_TAU / fN;
    float uf = saturate(d / max(bw * (0.6 + 0.6 * hf), 0.05));
    float hw = lerp(1.4 * px, 0.4 * px, uf);
    float fo = step(0.4, hf) * band * (1.0 - smoothstep(0.7, 1.0, uf));
    qm_shadeMap(P, w * fo * qm_fill(abs(la) - hw) * 0.75, float3(0.0, 0.0, 0.0));
    qm_over(P, lerp(R.b, R.h, 0.6), w * fo * q_strokeA(la - hw - 1.0 * px, 0.5 * px) * 0.6);
}
void qb_gravTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GRAVITY, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(), s = c.t * qb_mo();
    // the head is a rubble core dragging the world after it: a pressed wake narrowing toward the head, chips streaming
    // FORWARD along converging lanes (faster than the wake: they are being pulled), spiral debris falling into the head
    float hw = c.scale * (0.3 + 1.0 * along);
    float wake = smoothstep(hw, hw * 0.2, abs(across)) * smoothstep(1.0, 0.5, along) * step(1e-4, along);
    qm_shadeMap(P, w * wake * 0.5, R.s + float3(0.06, 0.04, 0.05));
    float2 u = float2(along * 14.0 - s * 4.0 * spd, across / (0.15 + along * 0.9) * 3.0);
    float2 g = floor(u); float2 h = q_hash2(g + c.seed);
    float2 o = (frac(u) - (0.3 + 0.4 * h)) * float2(6.0 / 14.0, (0.15 + along * 0.9) / 3.0);
    float rr = (1.1 + 0.5 * h.y) * px;
    qb_gravChip(R, float4(-o.x, o.y, h), rr, 1.5 + 2.5 * (1.0 - along), w * wake * step(h.x, 0.45), h.y, P);
    qb_gravDust(R, c.p, c.scale * 1.8, 1.25, w, s, spd, c.seed, P);
    qb_gravChips(R, c.p, c.scale * 1.9, w, s, spd * 1.3, c.seed + 4.0, 0.6, P);
    qb_gravCore(R, c.p, c.scale * 0.28, w, s * 2.0, c.seed, P);
}
void qb_gravPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GRAVITY, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * region * qb_more(c.variant), s = c.t * qb_mo();
    // debris only (no disc, no ring): small chips and rocks spiralling in and swallowed by a small rubble knot
    qb_gravDust(R, c.p, c.scale * 0.9, 1.25, k * 0.3, s, spd, c.seed, P);
    qb_gravChips(R, c.p, c.scale * 1.05, k, s, spd * 1.6, c.seed, 0.7, P);
    qb_gravCore(R, c.p, c.scale * 0.05, k, s, c.seed, P);
}
// ================================================================================================ 8 VOID
// Identity (round 3; MATTER_REVIEW_R2 cross-cutting 1): AN OPENING IN THE WORLD. The primitive is a RIP, not an almond:
// a jagged zigzag crack that propagates along its length, then tears apart into an opening with ASYMMETRIC torn lips
// (two bulges, sawtooth notches, dark fibres still bridging the gap until they snap). Inside: near-black (<= #0a0610)
// with 1 px stars FIXED IN THE COMPONENT FRAME (they do not move with the tear: a window into depth). The lips are dark
// and burn only in short broken ember dashes (about 20 % of the edge, crawling); the map at the lips is eaten (a ragged
// darkened margin that creeps outward). Black-violet fog SPILLS DOWN from the lower lip; thin dark tendrils reach out of
// the lips and wave; specks of the world are pulled straight in and erased. Tears share ONE orientation per panel (cuts
// in a fabric) and open and shut out of phase. Never: a floating rotated almond, a glossy continuous highlight, a spiral.
#define QB_VOIDK float3(0.016, 0.010, 0.028)
// lp: position in the rip frame (x along, y across, +y = down the screen when the rip is level); wp: the component
// frame (for the stars); a: half-length; b: maximum half-width of the opening (0 = a closed crack); seam 0..1: how much
// of the crack (beyond the opening) is drawn; out: x = distance to the hole (< 0 inside), y = centre line, z = upper
// lip, w = lower lip (all in rip y)
float4 qb_ripShape(float2 lp, float a, float b, float seam, float seed)
{
    float px = q_px();
    float u = lp.x / max(a, 1e-4);
    // the centre line: a low wander plus a piecewise-linear zigzag (2-4 px) so that even the closed crack is jagged
    float zz = (qn_tex(float2(lp.x * 0.3 + seed * 0.071, seed * 0.013)).r - 0.5) * a * 0.35;
    float sg = 0.16 + 0.08 * frac(seed * 0.37);
    float sx = lp.x / sg; float si = floor(sx);
    float zg = lerp(q_hash(float2(si, seed)) - 0.5, q_hash(float2(si + 1.0, seed)) - 0.5, frac(sx)) * 5.0 * px;
    float yc = zz + zg;
    // the opening: two bulges, a different noise per lip, sawtooth notches (torn fabric)
    float prof = pow(saturate(1.0 - u * u), 0.55);
    float bul = 0.6 + 0.6 * qn_tex(float2(u * 0.35 + seed * 0.019, 0.31)).r;
    float hw = b * prof * bul;
    float nT = qn_tex(float2(lp.x * 0.3 + seed * 0.023, 0.57)).r, nB = qn_tex(float2(lp.x * 0.3 + seed * 0.029, 0.83)).r;
    float tT = abs(frac(lp.x / (3.5 * px) + q_hash(float2(floor(lp.x / (3.5 * px)), seed + 1.0)) * 0.3) - 0.5) * 2.0;
    float tB = abs(frac(lp.x / (4.5 * px) + 0.3) - 0.5) * 2.0;
    float ntch = saturate(b / (4.0 * px));
    float yt = yc - hw * (0.65 + 0.6 * nT) - tT * 0.9 * px * ntch;
    float yb = yc + hw * (0.65 + 0.6 * nB) + tB * 0.9 * px * ntch;
    float dh = max(max(yt - lp.y, lp.y - yb), abs(lp.x) - a);
    // where the opening is thinner than a pixel, the crack is a 1-1.5 px black seam, longer than the opening by `seam`
    float ds = max(abs(lp.y - yc) - 0.7 * px, abs(lp.x) - a * (1.0 + 0.25 * seam));
    return float4(min(dh, ds), yc, yt, yb);
}
void qb_rip(QbR R, float2 lp, float2 wp, float a, float b, float seam, float k, float s, float ts, float seed, inout QmPaint P)
{
    float px = q_px();
    [branch] if (k <= 0.0 || abs(lp.x) > a * 1.3 + 8.0 * px || abs(lp.y) > b * 1.5 + a * 0.2 + 10.0 * px) return;
    float4 sh = qb_ripShape(lp, a, b, seam, seed);
    float dh = sh.x;
    float hole = qm_fill(dh);
    float open = saturate(b / (3.0 * px));
    // the eaten world: a ragged darkened margin (2-6 px) hugging the lips and creeping outward with time
    float eat = (2.0 + 4.0 * qn_tex(float2(lp.x * 0.7 + seed * 0.03, s * 0.05)).r) * px * (0.4 + 0.6 * open);
    qm_shadeMap(P, k * (1.0 - smoothstep(0.0, eat, dh)) * step(0.0, dh) * 0.4, float3(0.08, 0.04, 0.1));
    // the opening: near-black, with 1 px stars fixed in the component frame (seed-independent), slowly twinkling
    qm_shadeMap(P, k * hole, float3(0.0, 0.0, 0.0));
    // round 4 DEPTH: the inner faces of the lips (2-4 px, dim violet) fall away into the near-black interior; the stars
    // are cold white / blue-white 1 px points FIXED in the component frame (they hold still while the lips move),
    // denser toward the middle of the opening, never magenta
    qm_over(P, lerp(R.s * 0.9 + float3(0.02, 0.0, 0.04), QB_VOIDK, smoothstep(0.5 * px, 4.0 * px, -dh)), k * hole * 0.97);
    float st = q_hash(floor(wp / px) + 0.5);
    float mid = saturate(1.0 - abs(lp.y - sh.y) / max(0.5 * (sh.w - sh.z), px));
    float tw = lerp(0.8 + 0.2 * sin(s * 2.0 + st * 60.0), 0.9, Q_CALM);
    qm_emit(P, lerp(float3(0.62, 0.7, 0.95), float3(0.8, 0.84, 0.95), frac(st * 37.0)), k * hole * step(lerp(0.985, 0.94, mid), st) * smoothstep(-1.0 * px, -3.0 * px, dh) * tw * 1.0);
    // fibres of the torn fabric still bridging the gap (dim violet threads); they snap as the rip widens
    float fs = 0.21; float fi = floor(lp.x / fs); float2 hf = q_hash2(float2(fi, seed + 3.0));
    float fx = (fi + 0.2 + 0.6 * hf.x) * fs + (lp.y - sh.y) * (hf.y - 0.5) * 0.8;
    float snapped = step(hf.y, 0.75 - 0.6 * open) ;
    float brk = step(0.45, hf.x) * step(abs(lp.y - sh.y), 0.6 * px + (sh.w - sh.z) * 0.12) ;   // some hang broken in the middle
    qm_over(P, lerp(R.s, R.b, 0.8), k * hole * snapped * (1.0 - brk) * q_strokeA(lp.x - fx, 0.45 * px) * 0.85);
    // dark lips, burning only in short broken ember dashes that crawl (12 Hz stepped): ~20 % of each lip
    float lipT = lp.y - sh.z, lipB = lp.y - sh.w;
    float onLip = step(abs(lp.x), a);
    qm_shadeMap(P, k * onLip * open * (q_strokeA(lipT + 1.0 * px, 0.6 * px) + q_strokeA(lipB - 1.0 * px, 0.6 * px)) * 0.7, float3(0.0, 0.0, 0.0));
    float dl = 0.55;
    float xT = lp.x + ts * 0.11, xB = lp.x - ts * 0.09;
    float iT = floor(xT / dl), iB = floor(xB / dl);
    float hT = q_hash(float2(iT, seed + 7.0)), hB = q_hash(float2(iB, seed + 9.0));
    float dT = step(hT, 0.45) * step(abs(frac(xT / dl) - 0.5), 0.25 + 0.15 * hT);
    float dB = step(hB, 0.45) * step(abs(frac(xB / dl) - 0.5), 0.25 + 0.15 * hB);
    float ember = (dT * q_strokeA(lipT + 0.2 * px, 1.0 * px) + dB * q_strokeA(lipB - 0.2 * px, 1.0 * px)) * onLip * open;
    float fl = lerp(0.75 + 0.25 * sin(s * 23.0 + lp.x * 9.0), 1.0, Q_CALM);
    float3 emb = lerp(R.h, float3(1.0, 0.42, 0.2), 0.8);                   // burning: a fixed warm ember, a trace of the variant's hot stop (R4)
    qm_over(P, emb, k * ember * 0.85);
    qm_emit(P, lerp(emb, R.c, 0.3), k * ember * fl * 1.1);
    // embers peeling off a burning dash, drifting up a few px
    float4 hg; float2 og = qb_grid(lp + float2(0.0, s * 0.25), 0.18, seed + 6.0, hg);
    float pe = step(0.82, hg.x) * max(dT * smoothstep(-6.0 * px, -1.0 * px, lipT) * step(lipT, -1.0 * px), dB * smoothstep(6.0 * px, 1.0 * px, lipB) * step(1.0 * px, lipB)) * onLip * open;
    qm_emit(P, lerp(R.h, R.c, hg.y), k * pe * qm_fill(length(og) - 0.7 * px) * 0.8);
}
// black-violet fog SPILLING from the lower lip: lp in the world frame relative to the lip (y down), flowing down and
// outward, wispy, hugging the floor; spread grows with depth
void qb_voidSpill(float2 lp, float y0, float wd, float depth, float k, float s, float seed, inout QmPaint P)
{
    float y = lp.y - y0;
    [branch] if (k <= 0.0 || y < -0.3 || y > depth + 0.6) return;
    float spread = wd * (1.0 + 1.3 * saturate(y / depth));
    float ax = abs(lp.x);
    float f = qn_fbm(float2(lp.x * 0.22 - sign(lp.x) * s * 0.035, y * 0.3 - s * 0.06) + seed * 0.019);
    float f2 = qn_tex(float2(lp.x * 0.6 - sign(lp.x) * s * 0.08, y * 0.8 - s * 0.12) + seed * 0.031).r;
    float m = smoothstep(-0.25, 0.1, y) * smoothstep(depth, depth * 0.3, y) * smoothstep(spread, spread * 0.4, ax);
    float fog = smoothstep(0.34, 0.6, f * 0.75 + f2 * 0.35) * m;
    qm_shadeMap(P, k * fog * 0.85, float3(0.025, 0.012, 0.045));
    qm_over(P, float3(0.035, 0.016, 0.06), k * fog * smoothstep(0.5, 0.75, f) * 0.65);
}
// thin dark tendrils reaching out of a lip: lp in the rip frame, yl = the lip's y, sgn = -1 (up from the upper lip) or
// +1 (down), n tendrils of length len, waving; black with a faint violet sheen on one side
void qb_voidTendrils(QbR R, float2 lp, float a, float yl, float sgn, float len, float n, float k, float s, float seed, inout QmPaint P)
{
    float px = q_px();
    float v = (lp.y - yl) * sgn;                                            // distance out of the lip
    [branch] if (k <= 0.0 || len <= 0.0 || v < -2.0 * px || v > len * 1.1) return;
    float sec = 2.0 * a / n;
    float ti = floor((lp.x + a) / sec);
    float h = q_hash(float2(ti, seed));
    float L = len * (0.5 + 0.5 * frac(h * 7.7));
    float uu = saturate(v / max(L, 1e-4));
    float x0 = -a + (ti + 0.3 + 0.4 * h) * sec;
    float wv = sin(v * 6.0 - s * 3.0 + h * 20.0) * 0.12 * uu * (1.0 - Q_CALM * 0.8) + (h - 0.5) * 0.4 * uu * uu;
    float hw = lerp(1.6 * px, 0.4 * px, uu);
    float d = max(abs(lp.x - x0 - wv) - hw, max(-v, v - L));
    float on = step(0.3, h) * step(abs(x0), a * 0.8);
    qm_shadeMap(P, k * on * qm_fill(d - 1.0 * px) * 0.45, float3(0.05, 0.02, 0.08));
    qm_over(P, QB_VOIDK, k * on * qm_fill(d) * 0.55);
    qm_over(P, R.b, k * on * q_strokeA(d + 0.3 * px, 0.4 * px) * step(0.0, lp.x - x0 - wv) * 0.7);
}
// specks of the world pulled STRAIGHT into a rip (perpendicular to it, accelerating) and erased: pale map-grey specks
// turning black as they reach the lip
void qb_voidPull(float2 lp, float a, float b, float k, float s, float spd, float seed, inout QmPaint P)
{
    [branch] if (k <= 0.0 || Q_QUALITY < 0.5 || Q_CALM > 0.5) return;
    float px = q_px();
    float v = abs(lp.y) - b;                                                // distance outside the opening
    [branch] if (v < 0.0 || v > 0.9 || abs(lp.x) > a * 0.9) return;
    float uu = sqrt(v / 0.9);                                               // accelerating toward the lip
    float2 q = float2(lp.x / 0.22, uu * 3.0 + s * 1.2 * spd + step(0.0, lp.y) * 0.5);
    float2 g = floor(q); float2 h = q_hash2(g + seed);
    float2 o = (frac(q) - 0.5 - (h - 0.5) * 0.4) * float2(0.22, 0.3);
    float md = length(o * float2(1.0, 0.6)) - px * (0.6 + 0.8 * uu);
    float keep = step(h.x, 0.25);
    qm_shadeMap(P, k * keep * qm_fill(md - px) * 0.5, float3(0.0, 0.0, 0.0));
    qm_over(P, QB_VOIDK, k * keep * qm_fill(md) * 0.0);
}
// a field of rips sharing ONE orientation (ang): cells cs (x along the rips, y across), each rip opening and shutting on
// its own cycle; shrink (0..1) pinches rips near a shape edge so none is cut by it
void qb_ripField(QbR R, float2 p, float ang, float2 cs, float aMax, float k, float s, float ts, float seed, float spd, float shrink, float keepP, float spill, inout QmPaint P)
{
    float2 rp = q_rot(p, -ang);
    float row = floor(rp.y / cs.y);
    rp.x += frac(row * 0.618) * cs.x;
    float2 g = float2(floor(rp.x / cs.x), row);
    float2 h = q_hash2(g + seed * 0.37);
    float2 cen = (g + 0.5 + float2((h.x - 0.5) * 0.2, (h.y - 0.5) * 0.3)) * cs;
    float2 lp = rp - cen;
    float ph = frac(s * 0.2 * spd + h.x * 3.7);
    float open = (Q_CALM > 0.5) ? 0.75 : saturate(qm_bell(ph, 0.0, 0.85) * 1.5);
    float grow = q_easeOut(saturate(open * 2.0)), widen = q_easeOut(saturate(open * 2.0 - 0.7));
    float a = aMax * (0.7 + 0.3 * h.y) * (0.2 + 0.8 * grow) * (1.0 - 0.6 * shrink);
    float b = a * 0.2 * widen * (1.0 - 0.6 * shrink);
    float on = step(h.x, keepP) * smoothstep(0.02, 0.1, open);
    qb_voidSpill(q_rot(lp, ang) * float2(1.0, 1.0), b * 0.8, a * 0.5, aMax * 0.9, k * on * spill * widen, s, seed + g.x * 3.1, P);
    qb_rip(R, lp, p, a, b, 1.0, k * on, s, ts, seed + g.x * 7.3 + g.y * 1.9, P);
}
void qb_voidBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_VOID, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * (0.8 + 0.2 * c.energy);
    float s = c.t * qb_mo();
    // the shape is torn world: dimmed in ragged patches, split by long rips running ALONG the flow (one orientation),
    // fog spilling from its bottom
    float rg = qn_fbm(c.p * 0.35 + float2(0.0, -s * 0.04) + c.seed * 0.01) - 0.5;
    float m = smoothstep(0.25, 0.75, dens + rg * 0.9);
    qm_shadeMap(P, k * m * (0.3 + 0.25 * smoothstep(0.4, 0.7, qn_fbm(c.p * 0.5 + s * 0.03))), float3(0.05, 0.03, 0.08));
    float2 d = normalize(c.dir + float2(1e-5, 0.0));
    float ang = atan2(d.y, d.x) + 0.12;
    qb_ripField(R, c.p, ang, float2(2.4, 1.3), 1.05, k * smoothstep(0.45, 0.85, dens), s, c.ts, c.seed, spd, 1.0 - smoothstep(0.55, 1.0, dens), 0.9, 0.0, P);
    qb_voidSpill(c.p - float2(0.0, c.scale * 0.6), 0.0, c.scale * 1.2, c.scale * 0.9, k * 0.6 * smoothstep(0.0, 0.5, dens + 0.35), s, c.seed, P);
}
float2 qb_voidRefr(QmCtx c, float dens)
{
    // the map around the torn region is pulled toward the shape's interior (a slight inward wrap at the edge)
    float e = (dens - 0.5) * 0.6;
    float f = exp(-abs(e + 0.1) / 0.22) * step(e, 0.15);
    float n = qn_fbm(c.p * 0.4 + c.seed * 0.01) - 0.5;
    return -normalize(c.p + 1e-4) * f * (3.0 + 4.0 * n) * q_px() * (0.6 + 0.4 * c.energy);
}
// impact refraction (contract 7f; round 4): the map at the lips is PULLED INTO the opening (pixels near a lip show the
// map from a few px farther out, up to 7 px at the lip, decaying over ~10 px), inside 0.8 of the burst radius
float2 qb_voidImpRefr(QmCtx c)
{
    float t = c.age, px = q_px();
    float ang = (q_hash(float2(c.seed, 3.7)) - 0.5) * 0.6;
    float2 lp = q_rot(c.p, -ang);
    float grow = q_easeOut(qm_win(t, 0.06, 0.28)), widen = q_easeOut(qm_win(t, 0.24, 0.42));
    float shut = q_easeIn(qm_win(t, 0.76, 0.81));
    float a = c.scale * 0.85 * (0.03 + 0.97 * grow) + 0.6 * px;
    float b = c.scale * 0.2 * widen * (1.0 - shut);
    float4 sh = qb_ripShape(lp, a, b, 0.0, c.seed);
    float dh = max(sh.x, 0.0);
    float side = (lp.y > sh.y) ? 1.0 : -1.0;
    float along = saturate(1.0 - abs(lp.x) / max(a, 1e-3));
    float pull = 7.0 * px * exp(-dh / (5.0 * px)) * step(0.0, sh.x) * sqrt(along) * saturate(b / (3.0 * px));
    return q_rot(float2(0.0, side * pull), ang) * smoothstep(c.scale, c.scale * 0.8, length(c.p));
}
void qb_voidImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_VOID, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, px = q_px(), r = length(c.p), s = c.t * qb_mo();
    float ang = (q_hash(float2(c.seed, 3.7)) - 0.5) * 0.6;
    float2 lp = q_rot(c.p, -ang);
    // timeline (fractions of the 1.6 s life): 0-0.08 the map dims, a pinprick seam; 0.06-0.28 the crack PROPAGATES
    // along its length (black, jagged, no light); 0.24-0.42 the lips tear apart (fibres snap, ember dashes catch); 0.42-0.76
    // the opening eats the map, tendrils wave out of both lips, fog spills down, specks are pulled in; 0.76-0.82 it
    // SNAPS shut (width first), 0.82-0.95 the seam heals; the fog lingers and erodes
    float grow = q_easeOut(qm_win(t, 0.06, 0.28)), widen = q_easeOut(qm_win(t, 0.24, 0.42));
    float shut = q_easeIn(qm_win(t, 0.76, 0.81)), heal = qm_win(t, 0.82, 0.95);
    if (Q_CALM > 0.5) { grow = qm_win(t, 0.02, 0.2); widen = grow; shut = qm_win(t, 0.7, 0.9); heal = shut; }
    float a = c.scale * 0.85 * (0.03 + 0.97 * grow) + 0.6 * px;
    float b = c.scale * 0.2 * widen * (1.0 - shut) * (1.0 + 0.08 * sin(s * 2.5) * (1.0 - Q_CALM));
    float alive = step(0.01, t) * (1.0 - heal);
    qm_shadeMap(P, w * qm_bell(t, 0.0, 0.3) * 0.35 * smoothstep(c.scale * 1.2, 0.0, r), float3(0.06, 0.035, 0.08));
    float fog = q_easeOut(qm_win(t, 0.3, 0.55)) * (1.0 - qm_win(t, 0.84, 1.0));
    qb_voidSpill(c.p, b * 0.7 + 2.0 * px, a * 0.55, c.scale * 0.8, w * fog, s, c.seed, P);
    float sus = qm_win(t, 0.36, 0.48) * (1.0 - shut);
    qb_voidPull(lp, a, b, w * sus, s, spd, c.seed + 1.0, P);
    float tl = c.scale * (0.35 + 0.35 * smoothstep(0.6, 0.9, c.energy)) * q_easeOut(qm_win(t, 0.38, 0.55)) * (1.0 - shut);
    [branch] if (tl > 0.0)
    {
        float4 sh = qb_ripShape(lp, a, b, 0.0, c.seed);
        qb_voidTendrils(R, lp, a, sh.z, -1.0, tl * 0.7, 3.0, w, s, c.seed + 2.0, P);
        qb_voidTendrils(R, lp, a, sh.w, 1.0, tl * 0.5, 3.0, w, s, c.seed + 5.0, P);
    }
    qb_rip(R, lp, c.p, a, b, 1.0 - heal, w * alive, s, c.ts, c.seed, P);
    // the pinprick: one ember point before the crack runs
    qm_emit(P, R.h, w * qm_bell(t, 0.0, 0.1) * qm_fill(r - 1.2 * px) * 0.9);
}
void qb_voidGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_VOID, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    [branch] if (w * inside <= 0.0) return;
    float s = c.t * qb_mo();
    // the floor is mostly the map, dimmed in ragged patches and torn by 2-3 LONG rips sharing one orientation, each
    // opening and shutting on its own cycle, fog creeping out of them
    float f = qn_warp(c.p * 0.14, float2(s * 0.02, s * 0.03), 0.7);
    float k = w * saturate(inside * 1.6 - 0.6 + (f - 0.5) * 1.2);
    qm_shadeMap(P, k * 0.2 * smoothstep(0.55, 0.8, f), float3(0.05, 0.03, 0.07));
    qb_ripField(R, c.p, -0.18, float2(4.6, 2.3), 1.9, w * inside, s, c.ts, c.seed + 11.0, spd * 0.8, 0.0, 0.8, 1.0, P);
}
void qb_voidRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_VOID, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float th = qb_ang(c.p); float s = c.t * qb_mo();
    // 4 STRAIGHT rips lying along the border as chords (cuts in a fabric, not a ring), each about 1/7 of the
    // circumference, opening and shutting out of phase; long bare spans between them with only low dark fog
    float rb = max(length(c.p) + d, 0.5);
    float N = 4.0;
    float x = (th / Q_TAU + 0.06) * N; float idx = floor(x); float hh = q_hash(float2(qb_wrap(idx, N), c.seed + 4.0));
    float ac = ((idx + 0.5) / N - 0.06) * Q_TAU + (hh - 0.5) * 0.35;
    float2 nr = float2(cos(ac), sin(ac)), tg = float2(-nr.y, nr.x);
    float2 o = nr * (rb - 0.25 - 0.15 * hh);
    float2 tp = float2(dot(c.p - o, tg), dot(c.p - o, nr));
    float L = rb * Q_TAU / N;
    float ph = frac(s * 0.22 * spd + hh * 3.1);
    float open = (Q_CALM > 0.5) ? 0.75 : saturate(qm_bell(ph, 0.0, 0.85) * 1.5);
    float a = L * (0.2 + 0.07 * hh) * (0.35 + 0.65 * q_easeOut(saturate(open * 2.0)));
    float b = a * 0.24 * q_easeOut(saturate(open * 2.0 - 0.7));
    qb_rip(R, tp, c.p, a, b, 0.5, w * smoothstep(0.02, 0.12, open) * step(0.12, hh), s, c.ts, c.seed + idx * 5.1, P);
    // tendrils reaching out of the open rip toward the inside of the area
    qb_voidTendrils(R, tp, a, b * 0.5, -1.0, 0.7 * open, 3.0, w * smoothstep(0.4, 0.8, open) * step(0.12, hh), s, c.seed + idx, P);
    // low dark fog in patches along the border
    // (round 4: the low fog band along the border is gone: at 1x it read as a hairline circle under the rips)
}
void qb_voidTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_VOID, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float s = c.t * qb_mo();
    // the projectile rips the world behind it: the crack runs from the head, tears open behind it and seals from the tail
    float L = 3.4;
    float x = -c.p.x;
    float u = saturate(x / L);
    float a = L * 0.5;
    float2 tp = float2(c.p.x + L * 0.5, across);
    float m = step(-2.0 * px, x) * step(x, L + 0.3);
    qb_voidSpill(float2(c.p.x + L * 0.45, across), 0.12, L * 0.35, 1.0, w * m * 0.8, s, c.seed, P);
    // the opening's width is evaluated per column: build it from u instead of a fixed b
    float4 sh = qb_ripShape(tp, a, 0.24 * c.scale, 1.0, c.seed);
    qb_rip(R, tp, tp, a, 0.24 * c.scale * smoothstep(0.0, 0.2, u) * (1.0 - smoothstep(0.6, 1.0, u)), 1.0, w * m, s, c.ts, c.seed, P);
    qb_voidTendrils(R, tp, a, sh.z, -1.0, 0.35 * (1.0 - u), 5.0, w * m * step(0.2, u) * step(u, 0.7), s, c.seed + 2.0, P);
    // the head: a pinprick of void with an ember point
    float rh = length(c.p);
    qm_shadeMap(P, w * qm_fill(rh - 3.0 * px), float3(0.0, 0.0, 0.0));
    qm_emit(P, lerp(R.h, R.c, 0.4), w * qm_fill(length(c.p - float2(-1.5 * px, 0.0)) - 1.0 * px) * 0.9);
}
void qb_voidPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_VOID, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * region; float s = c.t * qb_mo();
    // small rips (0.3-0.6 cell) sharing one orientation, opening and shutting in place, each eating its margin
    qb_ripField(R, c.p, 0.25, float2(1.6, 1.1), 0.4, k, s, c.ts, c.seed + 5.0, spd * 1.4, 0.0, 0.45, 0.6, P);
}
// ================================================================================================ 9 SPACE
// Identity (round 4; MATTER_REVIEW_R3 3.1): THE IMAGE DISPLACED. Space owns straight, parallel cuts that slice the
// world into PANES, and every pane holds the map ITSELF slid 3-6 px along the cuts (qm_refract: bodies, and impacts
// through contract 7f), so walls and floor visibly break across each cut. Between the panes: 1-2 px star gaps
// (near-black with still, cold 1 px stars). A pane carries no tint and no sheen (round 3's slate stripes are gone),
// only a 1 px lit bevel on its upper cut edge. Timeline: cuts appear one after another with a 1-frame seam flash, the
// panes slide with overshoot, keep drifting by different amounts (no hold), then slide back and seal in order.
// Where nothing can move the map (ground, rim, trail, particles), space paints only cuts: long straight star slits
// with a lit lip on one side and a cast shadow on the other, opening and sealing. Never: tinted stripes, capsules,
// triangles, octagons, asterisks, hairlines beyond the ends of a cut.
float qb_backOut(float x) { x = saturate(x) - 1.0; return 1.0 + 2.7 * x * x * x + 1.7 * x * x; }
// the star field seen through a gap: navy-black, 1 px stars fixed in the component frame (wp), cold white-blue
void qb_starGap(QbR R, float2 wp, float a, float s, inout QmPaint P)
{
    [branch] if (a <= 0.0) return;
    float px = q_px();
    qm_shadeMap(P, a, float3(0.01, 0.015, 0.04));
    qm_over(P, lerp(float3(0.008, 0.01, 0.03), R.s * 0.8, smoothstep(0.5, 0.85, qn_fbm(wp * 0.25 + 0.37))), a * 0.95);
    float sh = q_hash(floor(wp / px) + 0.25);
    float tw = lerp(0.75 + 0.25 * sin(s * 3.0 + sh * 50.0), 0.9, Q_CALM);
    qm_emit(P, lerp(R.h, R.c, 0.45 + 0.3 * frac(sh * 31.0)), a * step(0.9, sh) * tw * 1.2);
}
// opening of cut m: impact timeline tl >= 0 (cut m opens at t0 + m dt, seals at 0.6 + 0.035 m), or cycling (tl < 0)
float qb_sliceOpen(float m, float tl, float t0, float dt, float s, float seed)
{
    float o;
    [flatten] if (tl >= 0.0)
    {
        float ti = t0 + dt * m;
        o = qb_backOut(qm_win(tl, ti, ti + 0.1)) * (1.0 - q_easeIn(qm_win(tl, 0.58 + 0.035 * m, 0.7 + 0.035 * m)));
    }
    else
    {
        float c = frac(s * 0.2 + q_hash(float2(m, seed + 5.0)) * 0.45);
        o = (Q_CALM > 0.5) ? 0.8 : qb_backOut(qm_win(c, 0.0, 0.12)) * (1.0 - q_easeIn(qm_win(c, 0.7, 0.9)));
    }
    return o;
}
// the strip of p: its index m, the position across it u (-sp/2..sp/2), its hash
float3 qb_strip(float2 p, float2 tg, float sp, float seed)
{
    float acr = dot(p, float2(-tg.y, tg.x)) + sp * (0.5 + 0.23 * frac(seed * 0.37));   // cuts never pass the centre
    float m = floor(acr / sp);
    return float3(m, acr - (m + 0.5) * sp, q_hash(float2(m, seed)));
}
// the slide of strip m (iso, along tg): 3-6 px, alternating sides, drifting while open (no static hold)
float qb_stripSlide(float m, float hj, float opn, float s, float tl)
{
    float px = q_px();
    float drift = 1.0 + 0.25 * sin(s * (1.7 + 1.3 * frac(hj * 5.7)) + hj * 20.0) * (1.0 - Q_CALM);
    return ((hj > 0.5) ? 1.0 : -1.0) * (3.0 + 3.0 * frac(hj * 7.1)) * px * opn * drift;
}
// the offset of the map in the strip at p (iso): pixel p shows the map at p + o (consistent with the painted gaps)
float2 qb_sliceDisp(float2 p, float2 tg, float sp, float tl, float t0, float dt, float s, float seed)
{
    float3 st = qb_strip(p, tg, sp, seed);
    float opn = min(qb_sliceOpen(st.x + 4.0, tl, t0, dt, s, seed), qb_sliceOpen(st.x + 5.0, tl, t0, dt, s, seed));
    return -tg * qb_stripSlide(st.x, st.z, opn, s, tl);
}
// the cuts between the strips, painted: 2-3 px star gaps, a 1 px lit bevel on the upper edge, a 1 px dark bevel on the
// lower edge, a seam flash as each cut first appears (impact), inside the area d0 < 0 only. Panes are left untinted:
// the displaced map is the pane.
void qb_spaceCuts(QbR R, float2 p, float d0, float2 tg, float sp, float tl, float t0, float dt, float k, float s, float seed, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float px = q_px();
    float3 st = qb_strip(p, tg, sp, seed);
    float oLo = qb_sliceOpen(st.x + 4.0, tl, t0, dt, s, seed), oHi = qb_sliceOpen(st.x + 5.0, tl, t0, dt, s, seed);
    float e = sp * 0.5 - abs(st.y);                                          // distance to the nearest cut
    float g = (1.0 + 0.5 * frac(st.z * 3.7)) * px * ((st.y < 0.0) ? oLo : oHi);    // half-gap: 2-3 px gaps (R4)
    float inA = qm_fill(d0);
    qb_starGap(R, p, k * inA * qm_fill(e - g) * step(0.25 * px, g), s, P);
    qm_over(P, lerp(R.h, R.c, 0.3), k * inA * q_strokeA(e - g - 0.6 * px, 0.5 * px) * step(0.0, st.y) * step(0.25 * px, g) * 0.75);
    qm_shadeMap(P, k * inA * q_strokeA(e - g - 0.6 * px, 0.5 * px) * step(st.y, 0.0) * step(0.25 * px, g) * 0.55, R.s);
    // the ragged end of the area: where the panes stop, a broken 1 px dark seam (the step between moved and still map)
    qm_shadeMap(P, k * q_strokeA(d0, 0.5 * px) * step(0.4, qn_tex(p * 0.9 + seed * 0.01).r) * 0.5 * max(oLo, oHi), float3(0.0, 0.0, 0.03));
    [branch] if (tl >= 0.0)
    {
        float mc = (st.y < 0.0) ? st.x + 4.0 : st.x + 5.0;
        float fl = qm_bell(tl, t0 + dt * mc - 0.01, t0 + dt * mc + 0.03);
        qm_over(P, lerp(R.h, R.c, 0.45), k * inA * fl * q_strokeA(e, 0.5 * px) * 0.9);
    }
}
float2 qb_spaceTg(float seed, float base) { float a = base + (frac(seed * 0.131) - 0.5) * 0.5; return float2(cos(a), sin(a)); }
// the impact area: a ragged ellipse inside 0.8 of the burst radius
float qb_spaceArea(float2 p, float sc, float seed) { return qm_sdEllipse(p, float2(sc * 0.78, sc * 0.62)) + (qn_tex(p * 0.18 + seed * 0.01).r - 0.5) * sc * 0.2; }
// a straight slit (cut) of half-length L through o along tg, opening to half-gap g: stars inside, lit lip on the +n
// side, a soft cast shadow on the -n side (that side reads as lifted and shifted)
void qb_slit(QbR R, float2 q, float2 wp, float2 tg, float L, float g, float k, float s, inout QmPaint P)
{
    float px = q_px();
    float al = dot(q, tg), sd = dot(q, float2(-tg.y, tg.x));
    [branch] if (k > 0.0 && abs(al) < L + 2.0 * px && abs(sd) < g + 7.0 * px)
    {
        float taper = saturate(1.0 - pow(abs(al) / max(L, 1e-4), 4.0));
        float gg = g * taper;
        float on = step(0.25 * px, gg);
        qb_starGap(R, wp, k * qm_fill(abs(sd) - gg) * on, s, P);
        qm_over(P, lerp(R.h, R.c, 0.3), k * q_strokeA(sd - gg - 0.6 * px, 0.5 * px) * on * 0.8);
        qm_shadeMap(P, k * on * smoothstep(-gg - 5.0 * px, -gg, sd) * step(sd, -gg) * 0.35, float3(0.0, 0.01, 0.04));
    }
}
void qb_spaceBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SPACE, c.variant); float s = c.t * qb_spd(c.variant) * qb_mo();
    // the map inside the shape is cut into panes that really slide 3-6 px (qb_spaceRefr), star gaps between them; the
    // shape is the region of displaced panes, its border a broken dark step; a faint cold cast keeps it on busy ground
    float rg = qn_fbm(c.p * 0.4 + c.seed * 0.01) - 0.5;
    float m = smoothstep(0.35, 0.75, dens + rg * 0.4);
    [branch] if (w * m <= 0.0) return;
    float d0 = (0.55 - (dens + rg * 0.4)) * 0.6;
    qm_shadeMap(P, w * m * 0.12, lerp(R.s * 1.5, R.b, 0.6));
    qb_spaceCuts(R, c.p, d0, qb_spaceTg(c.seed, -0.35), 0.95, -1.0, 0.0, 0.0, w, s, c.seed, P);
    qb_demonInk(P, c.variant, c.p, c.ts, w * m * 0.5);
}
float2 qb_spaceRefr(QmCtx c, float dens)
{
    float s = c.t * qb_spd(c.variant) * qb_mo();
    float rg = qn_fbm(c.p * 0.4 + c.seed * 0.01) - 0.5;
    return qb_sliceDisp(c.p, qb_spaceTg(c.seed, -0.35), 0.95, -1.0, 0.0, 0.0, s, c.seed) * smoothstep(0.45, 0.6, dens + rg * 0.4);
}
// impact refraction (contract 7f): the struck panes slide with the impact timeline; zero outside the ragged area,
// which itself lies inside 0.8 of the burst radius (the radial fade 0.8-1.0 is kept as the contract's guard)
float2 qb_spaceImpRefr(QmCtx c)
{
    float d0 = qb_spaceArea(c.p, c.scale, c.seed);
    return qb_sliceDisp(c.p, qb_spaceTg(c.seed, 0.45), c.scale * 0.36, c.age, -0.05, 0.03, c.t, c.seed)
           * qm_fill(d0) * smoothstep(c.scale, c.scale * 0.8, length(c.p));
}
void qb_spaceImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SPACE, c.variant);
    float t = c.age, px = q_px(), r = length(c.p);
    // 0-0.04 a pin-point seam at the target; then the parallel cuts appear one after another (cut m at -0.05 + 0.03 m),
    // each with a 1-frame seam flash; the panes (the map itself) slide 3-6 px with overshoot and keep drifting; 0.58-0.85
    // they slide back and seal in order; nothing remains at 0.9
    qm_over(P, lerp(R.h, R.c, 0.4), w * qm_bell(t, 0.0, 0.05) * qm_fill(r - 1.0 * px));
    float d0 = qb_spaceArea(c.p, c.scale, c.seed);
    qm_shadeMap(P, w * qm_fill(d0) * 0.1 * qm_win(t, 0.02, 0.1) * (1.0 - qm_win(t, 0.7, 0.9)), lerp(R.s * 1.5, R.b, 0.6));
    qb_spaceCuts(R, c.p, d0, qb_spaceTg(c.seed, 0.45), c.scale * 0.36, t, -0.05, 0.03, w * (1.0 - qm_win(t, 0.86, 0.95)), c.t, c.seed, P);
}
void qb_spaceGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SPACE, c.variant); float s = c.t * qb_spd(c.variant) * qb_mo();
    float k = w * inside; float px = q_px();
    [branch] if (k <= 0.0) return;
    // 3 long straight cuts across the floor (one family of near-parallel directions, each crossing most of the area),
    // opening into star slits with a lit lip and a shadowed lower side, sealing and re-opening on their own cycles
    [loop] for (int j = 0; j < 3; j++)
    {
        float hj = q_hash(float2(j, c.seed + 11.0));
        float a = -0.4 + (hj - 0.5) * 0.35 + (j - 1) * 0.12;
        float2 tg = float2(cos(a), sin(a));
        float2 o = float2(-tg.y, tg.x) * ((j - 1) * c.scale * 0.42 + (hj - 0.5) * 0.4);
        float cyc = frac(s * 0.22 + hj);
        float opn = (Q_CALM > 0.5) ? 0.8 : qb_backOut(qm_win(cyc, 0.0, 0.1)) * (1.0 - q_easeIn(qm_win(cyc, 0.7, 0.9)));
        qb_slit(R, c.p - o, c.p, tg, c.scale * (0.62 + 0.25 * hj), (1.0 + 0.6 * hj) * px * opn, k, s, P);
    }
}
void qb_spaceRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SPACE, c.variant); float s = c.t * qb_spd(c.variant) * qb_mo();
    float px = q_px(); float r = length(c.p); float th = qb_ang(c.p);
    // the border is cut by short straight CHORD slits (tangent to the border, unequal lengths, staggered just inside
    // and outside it), each a star slit with a lit lip, opening and sealing in turn; bare spans between them
    float n = 9.0;
    float id = floor(th / Q_TAU * n + 0.5);
    float a0 = id / n * Q_TAU;
    float hj = q_hash(float2(id, c.seed + 3.0));
    float2 rd = float2(cos(a0), sin(a0));
    float rb = r + d;                                                       // border radius
    float2 o = rd * (rb - 0.12 + (hj - 0.5) * 0.3);
    float2 tg = float2(-rd.y, rd.x);
    float cyc = frac(s * 0.25 + hj * 0.7);
    float opn = (Q_CALM > 0.5) ? 0.8 : qb_backOut(qm_win(cyc, 0.0, 0.1)) * (1.0 - q_easeIn(qm_win(cyc, 0.72, 0.92)));
    float keep = step(0.22, frac(hj * 3.3));
    qb_slit(R, c.p - o, c.p, tg, rb * (0.18 + 0.12 * frac(hj * 5.1)), (1.0 + 0.8 * frac(hj * 9.1)) * px * opn, w * keep, s, P);
}
void qb_spaceTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SPACE, c.variant); float s = c.t * qb_mo();
    float px = q_px();
    // ONE straight cut runs behind the head: it opens just behind the head point (a 1 px seam flash), widens to a
    // 2 px star slit with a lit upper lip and a shadowed lower side, and seals 2.5-3 cells back; no head body
    float x = -c.p.x;
    float g = 1.1 * px * smoothstep(0.0, 0.5, x) * (1.0 - smoothstep(2.2, 3.0, x));
    float seg = step(0.0, x) * step(x, 3.0);
    float on = step(0.25 * px, g) * seg;
    qb_starGap(R, float2(c.p.x * 0.3, across), w * qm_fill(abs(across) - g) * on, s, P);
    qm_over(P, lerp(R.h, R.c, 0.3), w * q_strokeA(across + g + 0.6 * px, 0.5 * px) * on * 0.8);
    qm_shadeMap(P, w * on * smoothstep(g + 5.0 * px, g, across) * step(g, across) * 0.35, float3(0.0, 0.01, 0.04));
    qm_over(P, lerp(R.h, R.c, 0.5), w * seg * (1.0 - smoothstep(0.0, 0.5, x)) * q_strokeA(across, 0.5 * px) * 0.9);   // the seam opening at the head
    qm_over(P, lerp(R.b, R.h, 0.5), w * step(2.6, x) * (1.0 - smoothstep(2.6, 3.6, x)) * q_strokeA(across, 0.5 * px) * 0.5);   // sealing
}
void qb_spacePart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SPACE, c.variant); float s = c.t * qb_mo();
    float k = w * region;
    // short straight star slits of one direction family, scattered, each opening and sealing on its own cycle
    float4 h; float2 o = qb_grid(c.p + float2(s * 0.04, 0.0), 1.1, c.seed, h);
    float a = -0.45 + (h.z - 0.5) * 0.3;
    float cyc = frac(s * 0.3 + h.w);
    float opn = (Q_CALM > 0.5) ? 0.8 : qb_backOut(qm_win(cyc, 0.0, 0.1)) * (1.0 - q_easeIn(qm_win(cyc, 0.55, 0.8)));
    qb_slit(R, o, c.p, float2(cos(a), sin(a)), 0.25 + 0.2 * h.y, (1.0 + 0.6 * h.x) * q_px() * opn, k * step(h.x, 0.55), s, P);
}
// ================================================================================================ 10 TIME
// hand of a dial: ang 0 = up, clockwise on screen; returns a distance
float qb_hand(float2 p, float ang, float len, float wd)
{
    float2 d = float2(sin(ang), -cos(ang));
    return q_sdSeg(p, -d * len * 0.14, d * len) - wd;
}
// a dial of radius rad: drawn fraction (12 sectors), outer band with 12 major / 60 minor ticks, gear teeth, inner band,
// sepia re-grade inside. spin = rotation of the tick ring (stepped by the caller).
void qb_dial(QbR R, float2 p, float rad, float k, float drawn, float spin, float gear, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float px = q_px(); float r = length(p), th = qb_ang(p);
    float ang = frac((th + Q_PI * 0.5) / Q_TAU);
    float dm = step(ang, floor(drawn * 12.0 + 0.999) / 12.0) * step(0.001, drawn);
    float kk = k * dm;
    float inD = qm_fill(r - rad);
    qm_shadeMap(P, k * inD * 0.16 * saturate(drawn * 3.0), float3(0.78, 0.6, 0.38));
    qm_over(P, R.b, k * inD * 0.05 * saturate(drawn * 3.0));
    float bw = max(rad * 0.075, 1.5 * px);
    float band = qm_fill(abs(r - rad * 0.9) - bw);
    qm_shadeMap(P, kk * qm_fill(abs(r - rad * 0.9) - bw - px) * 0.7, R.s * 0.5);
    qm_over(P, R.b, kk * band * 0.8);
    float tM = qm_fill(qm_ticks(p, rad * 0.9, 12.0, bw * 0.95, 0.75 * px, spin));
    float tm = qm_fill(qm_ticks(p, rad * 0.9, 60.0, bw * 0.45, 0.6 * px, spin));
    qm_over(P, R.h, kk * max(tM, tm * 0.7));
    [branch] if (gear > 0.0)
    {
        float teeth = step(0.5, frac((th + spin) * 36.0 / Q_TAU));
        float g = qm_fill(r - rad - 2.0 * px * teeth) * qm_fill(rad * 0.985 - r + 0.0) * 0.0 + qm_fill(r - rad - (1.0 + 2.0 * teeth) * px) * (1.0 - qm_fill(r - rad + px));
        qm_over(P, lerp(R.b, R.h, 0.4), kk * g * gear);
    }
    // abstract numerals (1-3 short bars) just inside the band at the 12 hour marks; the face stays clear
    float sec = Q_TAU / 12.0; float idx = floor((th + Q_PI * 0.5 + spin) / sec + 0.5);
    float la = (th + Q_PI * 0.5 + spin) - idx * sec;
    float2 lp = float2(la * rad * 0.72, r - rad * 0.72);
    float nb = 1.0 + floor(q_hash(float2(qb_wrap(idx, 12.0), 2.0)) * 3.0);
    float bars = qm_fill(q_sdBox(float2(abs(frac(lp.x / (1.8 * px) + 0.5 * (nb - 1.0)) - 0.5) * 1.8 * px, lp.y), float2(0.6 * px, rad * 0.045)));
    bars *= step(abs(lp.x), nb * 0.9 * px);
    qm_over(P, R.h, kk * bars * 0.85);
    qm_over(P, R.h, kk * qm_fill(r - max(rad * 0.04, 1.5 * px)));
}
// the hand ticking at 4 jumps / s with 3 discrete echoes (equally sharp copies, alpha 0.45^k)
void qb_handEchoes(QbR R, float2 p, float rad, float k, float s, inout QmPaint P)
{
    float px = q_px();
    float tick = floor(s * 4.0);
    float over = exp(-frac(s * 4.0) * 20.0) * 0.12 * (1.0 - Q_CALM);
    [loop] for (int j = 3; j >= 0; j--)
    {
        float a = (tick - j) * Q_TAU / 12.0 + (j == 0 ? over : 0.0);
        float hd = qb_hand(p, a, rad * 0.78, 0.75 * px);
        float al = pow(0.45, (float)j) * (j == 0 ? 1.0 : (1.0 - Q_CALM));
        qm_underStroke(P, hd + 0.75 * px, 0.75 * px, 0.5 * k * al, R.s);
        qm_over(P, j == 0 ? R.h : lerp(R.b, float3(0.31, 0.72, 0.67), 0.35), k * al * qm_fill(hd));
    }
}
// sand grains falling in 8 Hz steps, each leaving two discrete echoes above it; frozen grains glint teal
void qb_sand(QbR R, float2 p, float s8, float k, float seed, float freeze, float dens, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float px = q_px(); float cs = 0.6;
    float col = floor(p.x / cs); float hc = q_hash(float2(col, seed));
    float spd = (0.6 + 0.7 * hc) * (1.0 - freeze);
    float u = p.y - s8 * spd + hc * 7.0;
    float gy = floor(u / cs);
    float2 h = q_hash2(float2(col, gy) + seed);
    float keep = step(h.x, 0.42 * dens);
    float2 lp = float2(p.x - (col + 0.25 + 0.5 * h.y) * cs, u - (gy + 0.78) * cs);
    float gr = qm_fill(length(lp) - 0.8 * px);
    float step8 = 2.6 * px;
    float e1 = qm_fill(length(lp + float2(0.0, step8)) - 0.8 * px), e2 = qm_fill(length(lp + float2(0.0, 2.0 * step8)) - 0.8 * px);
    qm_shadeMap(P, k * keep * qm_fill(length(lp) - 1.8 * px) * 0.45, R.s);
    qm_over(P, lerp(R.h, R.c, h.y * 0.5), k * keep * gr);
    qm_over(P, R.b, k * keep * (e1 * 0.45 + e2 * 0.2) * (1.0 - freeze));
    qm_emit(P, float3(0.31, 0.72, 0.67), k * keep * gr * freeze * 0.8);
}
void qb_timeBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_TIME, c.variant);
    float k = w * smoothstep(0.05, 0.5, dens);
    float s8 = qb_step(c.t, 8.0);
    float px = q_px();
    // the time-stopped world inside: a sepia re-grade that fades out raggedly toward the edge (no outline)
    float soft = smoothstep(0.25, 0.85, dens + (qn_fbm(c.p * 0.2 + 0.3) - 0.5) * 0.5);
    qm_shadeMap(P, w * soft * 0.35, float3(0.8, 0.62, 0.38));
    qm_over(P, R.b, w * soft * 0.14);
    // (no dial in a body: a dial cut by an arbitrary shape reads as a clipped arc) the matter is FALLING SAND that
    // moves in 8 Hz steps and freezes, with stepped echoes, plus minute bars that tick round and stop
    float4 h; float2 o = qb_grid(c.p, 0.75, c.seed + 4.0, h);
    float tick = floor(s8 * 2.0 + h.z * 8.0) * 0.5236 * step(0.4, h.y);
    o = q_rot(o, tick);
    float bar = q_sdBox(o, float2(0.75 * px, 3.0 * px));
    qm_underStroke(P, bar + 0.75 * px, 0.75 * px, 0.45 * k * step(h.x, 0.35), R.s);
    qm_over(P, lerp(R.h, R.c, 0.2), k * qm_fill(bar) * step(h.x, 0.35));
    qm_emit(P, float3(0.31, 0.72, 0.67), k * qm_fill(length(o - float2(0.0, -3.0 * px)) - 1.0 * px) * step(h.x, 0.35) * step(h.y, 0.4) * 0.6);
    if (Q_QUALITY >= 0.5) qb_sand(R, c.p, s8, k, c.seed, step(0.6, frac(c.t * 0.4)) * (1.0 - Q_CALM), 2.0, P);
    qb_demonInk(P, c.variant, c.p, c.ts, k * 0.6);
}
void qb_timeImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_TIME, c.variant);
    float t = c.age, px = q_px(); float s8 = qb_step(c.t, 8.0); float r = length(c.p);
    float rad = c.scale * 1.15;
    // 0-0.2 the dial draws arc by arc; 0.78-1 it retracts tick by tick
    float drawn = qm_win(t, 0.0, 0.2) * (1.0 - qm_win(t, 0.8, 1.0));
    drawn = floor(drawn * 12.0) / 12.0 + step(0.999, drawn) * 0.0;
    qb_dial(R, c.p, rad, w, drawn, 0.0, 1.0, P);
    // 0.2-0.24 tick: the hand jumps, colour drains to sepia
    float drain = qm_bell(t, 0.18, 0.3);
    qm_shadeMap(P, w * drain * 0.3 * qm_fill(r - rad * 1.3), float3(0.6, 0.48, 0.32));
    // 2-4 sepia afterimages of the struck actor (a figure silhouette: head, shoulders, body) left at its stepped past
    // positions, each fainter; the matter API has no map access, so the echo is a silhouette, not a copy of the sprite
    float nE = 2.0 + floor(saturate(c.energy) * 2.0 + 0.5);
    float eK = w * qm_win(t, 0.2, 0.3) * (1.0 - qm_win(t, 0.65, 0.85));
    [loop] for (int e = 1; e <= 4; e++)
    {
        float ek = eK * step((float)e, nE) * pow(0.72, (float)e - 1.0);
        float2 q = c.p - float2(-(float)e * 0.42 * (1.0 - 0.6 * Q_CALM), 0.0) * c.scale;
        q = q / max(c.scale * 0.6, 0.2) * 0.5;
        float2 qa = float2(abs(q.x), q.y);
        float fig = length(q - float2(0.0, -0.3)) - 0.085;
        fig = min(fig, q_sdBox(q - float2(0.0, -0.07), float2(0.075, 0.12)) - 0.03);
        fig = min(fig, q_sdSeg(qa, float2(0.05, 0.06), float2(0.08, 0.32)) - 0.035);
        fig = min(fig, q_sdSeg(qa, float2(0.1, -0.15), float2(0.17, 0.06)) - 0.03);
        fig *= max(c.scale * 0.6, 0.2) * 2.0;
        qm_shadeMap(P, ek * qm_fill(fig + px) * 0.35, float3(0.7, 0.55, 0.36));
        qm_over(P, lerp(R.b, R.h, 0.45), ek * qm_fill(fig) * 0.5);
        qm_over(P, lerp(R.b, R.h, 0.8), ek * q_strokeA(fig + 0.5 * px, 0.5 * px) * 0.9);
    }
    float live = step(0.2, t) * (1.0 - qm_win(t, 0.8, 0.9));
    qb_handEchoes(R, c.p, rad, w * live, max(c.t - 0.0, 0.0), P);
    // 0.24-0.7 sand freezes mid-fall; 0.7-0.78 time resumes with a teal ripple
    float frz = step(0.22, t) * (1.0 - step(0.7, t));
    float sandK = w * qm_win(t, 0.05, 0.2) * (1.0 - qm_win(t, 0.85, 1.0)) * smoothstep(rad * 1.6, rad * 1.1, length(c.p * float2(1.0, 0.8)));
    if (Q_QUALITY >= 0.5) qb_sand(R, c.p, s8, sandK, c.seed, frz * (1.0 - Q_CALM), 1.2, P);
    float rp = qm_win(t, 0.7, 0.8);
    qm_emit(P, float3(0.31, 0.72, 0.67), w * qb_stroke(r - rad * (0.3 + 1.1 * rp), 0.9 * px) * qm_bell(t, 0.7, 0.82) * 0.8);
}
void qb_timeGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_TIME, c.variant);
    float k = w * inside; float px = q_px(); float s8 = qb_step(c.t, 8.0);
    [branch] if (k <= 0.0) return;
    float rad = c.scale * 0.9; float r = length(c.p), th = qb_ang(c.p);
    qb_dial(R, c.p, rad, k, 1.0, floor(s8 * 2.0) * 0.02, 1.0, P);
    // abstract numerals: 1-3 short bars at the 12 hour marks (no digits)
    float sec = Q_TAU / 12.0; float idx = floor((th + Q_PI * 0.5) / sec + 0.5);
    float la = (th + Q_PI * 0.5) - idx * sec;
    float2 lp = float2(la * rad * 0.74, r - rad * 0.74);
    float nb = 1.0 + floor(q_hash(float2(qb_wrap(idx, 12.0), 2.0)) * 3.0);
    float bars = qm_fill(q_sdBox(float2(abs(lp.x) - (nb - 1.0) * 1.6 * px * step(1.5, nb) * 0.5 - 0.0, lp.y), float2(0.75 * px, rad * 0.05)));
    bars *= step(abs(lp.x), nb * 1.8 * px);
    qm_over(P, R.h, k * bars * 0.85);
    // an inner counter-turning gear
    float gr = rad * 0.38; float teeth = step(0.5, frac((th - s8 * 0.4) * 16.0 / Q_TAU));
    float gg = qm_fill(abs(r - gr) - (1.2 + 1.2 * teeth) * px);
    qm_over(P, lerp(R.b, R.h, 0.3), k * gg * 0.85);
    // two hands with echoes
    qb_handEchoes(R, c.p, rad * 0.95, k, s8, P);
    float hh = qb_hand(c.p, floor(s8 * 0.5) * Q_TAU / 60.0, rad * 0.5, 1.1 * px);
    qm_over(P, R.h, k * qm_fill(hh));
    if (Q_QUALITY >= 0.5) qb_sand(R, c.p, s8, k * 0.8, c.seed, step(0.55, frac(c.t * 0.3)) * (1.0 - Q_CALM), 0.6, P);
}
// a dial band 5-7 px wide: dark bronze band with 1 px dark halo, major / minor ticks inside, square gear teeth outward,
// turning in 8 Hz steps; a teal glint stepping around it
void qb_timeRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_TIME, c.variant);
    float px = q_px(); float r = length(c.p), th = qb_ang(c.p); float s8 = qb_step(c.t, 8.0);
    float rb = max(r + d, 0.4);
    float N = floor(rb * Q_TAU / 0.22);
    float spin = floor(s8 * 8.0) / 8.0 * 0.12;
    float x = (th + spin) / Q_TAU * N;
    float xd = (frac(x) - 0.5) * rb * Q_TAU / N;
    float bw = max(3.0 * px, 0.08) * qb_rimW(th, c.seed);                 // round 4: width 2:1
    float band = abs(d - bw) - bw;
    float tooth = q_sdBox(float2(abs(xd), d + 1.6 * px), float2(0.055, 1.8 * px));
    float body = min(band, tooth);
    float gp = frac((th + Q_PI) / Q_TAU * 3.0 + floor(s8 * 2.0) * 0.02);   // 3 gaps stepping round at 2 Hz
    body = lerp(body, 1.0, step(abs(gp - 0.5), 0.09));                    // round 4: real gaps (~20 deg)
    qm_shadeMap(P, w * qm_fill(body - px) * 0.75, R.s * 0.5);
    qm_over(P, lerp(R.s, R.b, 0.75), w * qm_fill(body));
    qm_over(P, lerp(R.b, R.h, 0.5), w * q_strokeA(d - 0.5 * px, 0.5 * px) * 0.8);
    float N2 = N * 2.0; float x2 = (th + spin) / Q_TAU * N2;
    float xd2 = (frac(x2) - 0.5) * rb * Q_TAU / N2;
    float major = step(0.5, frac(floor(x2) / 6.0 + 0.01)) * 0.0 + step(frac(floor(x2) / 6.0), 0.01);
    float tl = lerp(bw * 0.55, bw * 1.3, major);
    float tk = qm_fill(max(abs(xd2) - 0.6 * px, abs(d - bw * 2.0 + tl * 0.5 + px) - tl * 0.5));
    qm_over(P, R.h, w * tk * qm_fill(band) * step(0.09, abs(gp - 0.5)));
    qm_shadeMap(P, w * smoothstep(0.7, 0.1, d) * step(2.0 * bw, d) * 0.25, float3(0.8, 0.62, 0.38));
    qm_shadeMap(P, w * smoothstep(-0.22, -0.02, d) * step(d, 0.0) * 0.55, R.s * 0.6);   // dark halo outside the band
    float gi = frac(s8 * 0.25); float gx = abs(frac(th / Q_TAU - gi + 0.5) - 0.5) * rb * Q_TAU;
    qm_emit(P, float3(0.31, 0.72, 0.67), w * qm_fill(length(float2(gx, d - bw)) - 1.5 * px) * 0.8);
    // the second hand: ticks forward once a second, overshoots and SLIPS back half a tick now and then (stutter)
    float sec = floor(s8);
    float slip = step(0.7, q_hash(float2(sec, c.seed))) * (1.0 - smoothstep(0.0, 0.375, frac(s8))) * 0.5;
    float over = exp(-frac(s8) * 18.0) * 0.25 * (1.0 - Q_CALM);
    float ha = (sec + over - slip) * Q_TAU / 60.0 * 5.0 - Q_PI * 0.5;
    float2 hd = float2(cos(ha), sin(ha));
    float hx = dot(c.p, float2(-hd.y, hd.x)), hy = dot(c.p, hd);
    float hand = max(abs(hx) - 0.75 * px * (1.0 + saturate((rb - hy) / 1.2)), max(rb + 0.15 - hy, hy - rb - 1.4)) ;
    hand = max(abs(hx) - lerp(1.6, 0.7, saturate((hy - (rb - 1.4)) / 1.5)) * px, max(hy - (rb + 0.12), (rb - 1.45) - hy));
    qm_underStroke(P, hand + 0.75 * px, 0.75 * px, 0.55 * w, R.s);
    qm_over(P, lerp(R.h, R.c, 0.3), w * qm_fill(hand));
}
// a small hourglass token (two triangles meeting at a waist) of half-height hh: distance (< 0 inside)
float qb_hourglass(float2 q, float hh)
{
    float2 a = float2(abs(q.x), abs(q.y));
    float tri = max(a.y - hh, a.x - (0.12 * hh + 0.62 * a.y));
    return max(tri, a.y - hh);
}
void qb_timeTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_TIME, c.variant);
    float px = q_px(); float s8 = qb_step(c.t, 8.0);
    float2 lp = qm_local(c);
    // the head (an hourglass token) and 4 stepped sepia afterimages of it: equally sharp copies left where the head
    // was at the previous 8 Hz steps, each fainter and more sepia; the head itself moves on stepped positions
    float stepLen = c.scale * 0.95;
    float jitter = frac(c.t * 8.0) * stepLen * 0.0;
    [loop] for (int k = 4; k >= 0; k--)
    {
        float2 q = lp + float2(k * stepLen + jitter, 0.0);
        float tilt = (k == 0 ? 0.0 : 0.12 * k);
        q = q_rot(q, tilt);
        float dd = qb_hourglass(q, c.scale * 0.42);
        float al = pow(0.55, (float)k) * (k == 0 ? 1.0 : (1.0 - Q_CALM * 0.5));
        float3 col = k == 0 ? lerp(R.b, R.h, 0.55) : lerp(float3(0.42, 0.33, 0.22), R.b, 0.4);
        qm_shadeMap(P, w * al * qm_fill(dd - 1.0 * px) * 0.5, float3(0.6, 0.47, 0.3));
        qm_over(P, col, w * al * qm_fill(dd) * 0.85);
        qm_over(P, lerp(R.h, R.c, 0.4), w * al * q_strokeA(abs(q.y) - c.scale * 0.42, 0.6 * px) * step(abs(q.x), c.scale * 0.32) * 0.9);   // caps
        float sandIn = qm_fill(dd + 1.5 * px) * step(0.0, q.y) * step(c.scale * 0.42 * (0.4 + 0.3 * frac(s8 * 0.5)), q.y);
        qm_over(P, lerp(R.h, R.c, 0.2), w * al * sandIn);
    }
    // sand falling from the path behind the head in 8 Hz steps, frozen now and then (teal glint)
    float live = step(1e-4, along) * (1.0 - along);
    float m = live * smoothstep(0.0, 0.35, across) * smoothstep(1.4, 0.4, across);
    if (Q_QUALITY >= 0.5) qb_sand(R, c.p, s8, w * m, c.seed, step(0.6, frac(c.t * 0.5)) * (1.0 - Q_CALM), 1.4, P);
}
void qb_timePart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_TIME, c.variant);
    float s8 = qb_step(c.t, 8.0);
    float fr = step(0.6, frac(c.t * 0.35 + 0.2)) * (1.0 - Q_CALM);
    qb_sand(R, c.p, s8, w * region, c.seed, fr, 1.3 * qb_more(c.variant), P);
    // a few drifting tick-marks (minute bars)
    float4 h; float2 o = qb_grid(c.p - float2(0.0, s8 * 0.2), 1.1, c.seed + 4.0, h);
    o = q_rot(o, floor(s8 * 2.0 + h.z * 8.0) * 0.5236);
    float bar = qm_fill(q_sdBox(o, float2(0.75 * q_px(), 2.5 * q_px())));
    qm_over(P, R.h, w * region * bar * step(h.x, 0.3));
}

// ================================================================================================ 11 SOUL
// Identity (round 3; MATTER_REVIEW_R2): PAINTED SPECTRAL MATTER, not glowing dots. TADPOLE WISPS: a solid translucent
// teardrop head (egg, taller than wide) lit on its LEADING edge only (a gradient across the head, never a ring and
// never a dark core), merging smoothly into a torn tail 2.5-4x the head's length, >= 5 px wide at the root, fraying
// into holes toward its end and flickering as the tear noise scrolls along it; a soft 1.5 px dark halo for contrast.
// GHOST-FIRE: cold translucent tongues (vertically stretched noise rising) that make the column, burn in patches out
// of the ground mist and flare at the impact anchor. MIST: low, thinning out irregularly toward its edge (no disc).
// A spectral hand with jointed, tapered fingers at technique importance. Cold cyan-blue (bin 195-225, off the teal map).
// one wisp: (distance to the head, distance to the tail, tail parameter 0 head .. 1 end, leading-edge light 0..1)
float4 qb_wisp(float2 p, float2 b, float s, float v, float A, float wv, float ph, float L, float hr)
{
    float2 hp = b + float2(A * sin(wv * s + ph), -v * s);
    float2 q = p - hp;
    float dh = length(float2(q.x * (1.0 + 1.4 * saturate(q.y / (1.6 * hr))), q.y * 0.72)) - hr;   // round 4: a teardrop pointing down the tail
    float tn = q.y / max(L, 1e-3);
    float tau = q.y / max(v, 1e-3);
    float xc = b.x + A * sin(wv * (s - max(tau, 0.0)) + ph);
    float tw = hr * 0.85 * pow(saturate(1.0 - tn), 0.7);
    float dt = max(abs(p.x - xc) - tw, max(-tn, tn - 1.0) * L);
    return float4(dh, dt, saturate(tn), saturate(0.5 - q.y / (2.4 * hr)));
}
// paint one wisp: torn translucent tail (fades FIRST), solid head lit on its leading edge, dark halo
void qb_wispPaint(QbR R, float2 p, float4 wd, float k, float life, float2 tearUV, float s, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float px = q_px();
    float tailK = 1.0 - smoothstep(0.6, 0.9, life);
    float headK = (1.0 - smoothstep(0.86, 1.0, life)) * smoothstep(0.0, 0.08, life);
    float tn = wd.z;
    float tear = qn_tex(float2(tearUV.x * 0.35, tearUV.y * 0.22 - s * 0.35)).r;
    float fray = smoothstep(0.15 + 0.4 * tn, 0.4 + 0.35 * tn, tear);          // more holes toward the end of the tail
    float dt = wd.y + (1.0 - fray) * 2.2 * px;
    float tail = qm_soft(dt, 1.0 * px) * tailK * (1.0 - tn * tn);
    float head = qm_soft(wd.x, 0.9 * px);
    float dAll = qm_smin(wd.x, dt, 2.0 * px);
    qm_shadeMap(P, k * qm_soft(dAll - 1.5 * px, 1.2 * px) * 0.42 * headK * max(head, saturate(1.0 - tn * 1.4)), R.s);
    qm_over(P, lerp(R.b, lerp(R.b, R.h, 0.85), saturate(1.0 - tn * 1.3)), k * tail * lerp(0.92, 0.35, tn) * headK);
    qm_over(P, lerp(R.h, R.c, 0.15), k * qm_soft(dt + 1.6 * px, 0.8 * px) * tailK * (1.0 - smoothstep(0.0, 0.55, tn)) * 0.6 * headK);   // lit spine near the head
    qm_over(P, lerp(lerp(R.b, R.h, 0.55), lerp(R.h, R.c, 0.3), wd.w * wd.w), k * head * 0.92 * headK);
    qm_over(P, lerp(float3(0.78, 0.82, 0.85), R.c, 0.25), k * qm_soft(wd.x + 1.6 * px, 0.8 * px) * 0.8 * headK);   // the pale spirit core
    qm_emit(P, R.h, k * exp(-max(wd.x, 0.0) / (3.0 * px)) * 0.08 * headK);
}
// a field of wisps rising in columns (cell width cs, period H along the rise): one candidate per pixel, cheap
void qb_wispField(QbR R, float2 p, float cs, float H, float v, float L, float hr, float dens, float k, float s, float seed, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float col = floor(p.x / cs); float hc = q_hash(float2(col, seed));
    float vv = v * (0.7 + 0.6 * hc);
    float u = p.y + s * vv + hc * H;
    float gy = floor(u / H); float3 h = float3(q_hash2(float2(col, gy) + seed), q_hash(float2(gy, col) + seed * 1.3));
    float2 b = float2((col + 0.5 + (h.y - 0.5) * 0.3) * cs, (gy + 0.2) * H - s * vv - hc * H);
    float A = cs * 0.18 * (1.0 - Q_CALM);
    float4 wd = qb_wisp(p, b + float2(0.0, s * vv), s, vv, A, 2.5 + 2.0 * h.z, h.y * 6.28, L * (0.7 + 0.4 * h.z), hr * (0.85 + 0.3 * h.z));
    float life = frac(s * 0.3 * (0.8 + 0.4 * h.z) + h.x * 3.7);
    qb_wispPaint(R, p, wd, k * step(h.x, dens), life, float2(p.x - b.x, p.y - b.y) * 2.0 + h.z * 7.0, s, P);
}
// low mist; cov 1 = dense, 0 = only its thickest wisps survive (so a patch thins out irregularly, never a disc)
void qb_soulMist(QbR R, float2 p, float k, float cov, float s, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float f = qn_warp(p * float2(0.05, 0.17), float2(s * 0.03, 0.0), 0.8);   // low: stretched sideways
    float m = smoothstep(0.64 - 0.3 * cov, 0.8 - 0.28 * cov, f);
    qm_shadeMap(P, saturate(k) * m * 0.32, float3(0.08, 0.12, 0.2));
    qm_over(P, lerp(R.s, R.b, 0.55), saturate(k) * m * 0.3);
    qm_over(P, lerp(R.b, R.h, 0.4), saturate(k) * smoothstep(0.7, 0.85, f + 0.1 * cov) * 0.25);
}
// cold ghost-fire: tongues of vertically stretched noise rising; bias > 0 = inside the burning area
void qb_ghostFire(QbR R, float2 p, float bias, float k, float s, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float2 fl = qn_flow(p * 0.05 + float2(0.0, s * 0.05)) * (1.0 - Q_CALM);
    float2 q = p + fl * 0.35;
    float n1 = qn_fbm(float2(q.x * 0.1, q.y * 0.05 + s * 0.12));            // the translucent veil
    float r1 = qn_ridge(float2(q.x * 0.2 + 0.3, q.y * 0.045 + s * 0.22));   // tongues: ridges stretched upward
    float T = r1 * 0.7 + n1 * 0.3 + bias;
    float veil = smoothstep(0.54, 0.64, n1 + bias);
    float tongue = smoothstep(0.62, 0.68, T);
    float hot = smoothstep(0.72, 0.82, T);
    qm_shadeMap(P, k * max(veil * 0.6, smoothstep(0.56, 0.66, T)) * 0.45, R.s);
    qm_over(P, lerp(R.s, R.b, 0.5), k * veil * 0.32);
    qm_over(P, lerp(R.b, R.h, 0.45), k * tongue * 0.6);
    qm_over(P, lerp(R.h, R.c, 0.2), k * hot * 0.5);
    qm_emit(P, R.h, k * tongue * 0.05);
}
void qb_soulBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SOUL, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float k = w * (c.variant == QV_JADE ? 0.8 : 1.0);
    float e = (dens - 0.5) * 0.6;                                            // inside distance estimate, -0.3..0.3
    qb_ghostFire(R, c.p, e * 0.5 - 0.02, k, c.t * spd, P);
    qb_wispField(R, c.p, 1.1, 2.9, 0.9 * spd, 1.6, 3.2 * px, 0.6, k * smoothstep(0.1, 0.5, dens), c.t * spd, c.seed, P);
    qb_demonInk(P, c.variant, c.p, c.ts, k * smoothstep(0.3, 0.7, dens) * 0.5);
}
void qb_soulImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SOUL, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, px = q_px(); float s = c.t * spd;
    float rr = length(c.p * float2(0.65, 1.5)) / c.scale;
    // 0-0.12 cold mist gathers low and small wisps stream IN toward the anchor (visible from 0.03)
    qb_soulMist(R, c.p - float2(0.0, c.scale * 0.2), w * 1.6 * qm_win(t, 0.0, 0.1) * (1.0 - qm_win(t, 0.8, 1.0)), 1.0 - smoothstep(0.2, 1.5, rr), s, P);
    float gk = qm_win(t, 0.02, 0.06) * (1.0 - qm_win(t, 0.12, 0.16));
    [branch] if (gk > 0.0)
    {
        float th = qb_ang(c.p), r2 = length(c.p * float2(1.0, 1.3));
        float idx = floor(th / Q_TAU * 7.0 + 0.5); float hi = q_hash(float2(idx, c.seed + 1.0));
        float rc = c.scale * (1.4 - 1.1 * qm_win(t, 0.02, 0.14)) * (0.8 + 0.3 * hi);
        float la = (th / Q_TAU * 7.0 - idx) * r2 * Q_TAU / 7.0;
        float2 q = float2(r2 - rc, la);
        float dh = length(q * float2(0.8, 1.0)) - 3.0 * px, dt = max(abs(la) - 2.4 * px * saturate(1.0 - q.x / 0.7), max(-q.x, q.x - 0.7));
        qb_wispPaint(R, c.p, float4(dh, dt, saturate(q.x / 0.7), saturate(0.5 - q.x / (6.0 * px))), w * gk, 0.3, float2(la, q.x) * 3.0, s, P);
    }
    // 0.1-0.55 ghost-fire flares at the anchor and burns down (no ring, no pale ellipse)
    float fk = qm_win(t, 0.08, 0.16) * (1.0 - qm_win(t, 0.45, 0.7));
    qb_ghostFire(R, c.p, (0.24 - 0.5 * length(c.p * float2(1.0, 0.55) - float2(0.0, -0.3 * c.scale)) / c.scale) * fk + (fk - 1.0) * 0.6, w * step(0.08, t) * (1.0 - 0.6 * qm_win(t, 0.18, 0.26) * (1.0 - qm_win(t, 0.55, 0.7))), s, P);
    // spectral hand reaching up (importance >= 0.35): jointed, tapered fingers that curl as it grasps, dissolving from the tips
    float hk = w * smoothstep(0.55, 0.65, c.energy) * qm_win(t, 0.14, 0.24) * (1.0 - qm_win(t, 0.62, 0.82));
    [branch] if (hk > 0.0)
    {
        float2 palm = float2(0.0, c.scale * 0.12);
        float er = qm_win(t, 0.52, 0.8);
        float curl = 0.1 + 0.35 * qm_win(t, 0.3, 0.55);                      // the fingers close as it grasps
        float S = c.scale;
        float2 q = c.p - palm;
        float hd = q_sdBox(q, S * float2(0.16, 0.15)) - S * 0.07;           // palm
        hd = qm_smin(hd, q_sdSeg(q, float2(0.0, 0.1 * S), float2(0.06 * S, 0.95 * S)) - S * 0.12 * (1.0 - 0.25 * saturate(q.y / S)), 0.05 * S);   // wrist and forearm rising out of the mist
        [loop] for (int f = 0; f < 5; f++)
        {
            float2 a = (f == 0) ? S * float2(-0.21, 0.02) : S * float2(-0.16 + (f - 1) * 0.105, -0.19);
            float ang = (f == 0) ? -1.0 : (-0.2 + (f - 1) * 0.13);
            float fl = S * ((f == 0) ? 0.3 : (f == 2 ? 0.48 : (f == 4 ? 0.34 : 0.43)));
            float rw = S * ((f == 0) ? 0.07 : 0.055);
            [unroll] for (int j = 0; j < 3; j++)
            {
                float sl = fl * (j == 0 ? 0.45 : (j == 1 ? 0.32 : 0.23)) * (1.0 - curl * 0.45 * j);   // foreshortened as they curl
                float2 b = a + sl * float2(sin(ang), -cos(ang));
                hd = qm_smin(hd, q_sdSeg(q, a, b) - rw * (1.0 - 0.2 * j), 0.02 * S);
                a = b; ang += ((f == 0) ? 0.45 : -sign(a.x + 1e-3) * 0.25) * curl * (j + 1);
            }
        }
        float cut = smoothstep(-c.scale * 0.8 * (1.0 - er) - 0.12, -c.scale * 0.8 * (1.0 - er), q.y) * (1.0 - smoothstep(0.5 * S, 0.95 * S, q.y));
        float lit = saturate(0.5 - q.y / c.scale);
        float hv = qm_soft(hd, 1.2 * px) * cut * (0.7 + 0.3 * qn_tex(c.p * 0.3 + float2(0.0, s * 0.1)).r);
        qm_shadeMap(P, hk * qm_soft(hd - 1.5 * px, 1.0 * px) * cut * 0.6, R.s);
        qm_over(P, lerp(R.b, R.h, 0.35 + 0.4 * lit), hk * hv * 0.85);
        qm_over(P, lerp(float3(0.78, 0.82, 0.85), R.c, 0.3), hk * qm_soft(hd + 3.0 * px, 1.0 * px) * cut * lit * 0.55);   // pale spirit core of the hand
        qm_shadeMap(P, hk * q_strokeA(hd, 0.5 * px) * cut * 0.7, R.s * 0.5);   // a 1 px dark contour so the fingers separate
        qm_over(P, lerp(R.h, R.c, 0.25), hk * qm_soft(abs(hd + 1.0 * px) - 0.6 * px, 0.6 * px) * cut * lit * 0.5);   // lit leading edge
    }
    // 0.16-0.8 six wisps spawn one by one from the anchor and rise, swaying; tails fade first
    [loop] for (int i = 0; i < 6; i++)
    {
        float hi = q_hash(float2(i * 2.3, c.seed + 5.0));
        float tb = 0.16 + i * 0.07;
        float sl = max(t - tb, 0.0) * 1.3;
        float2 b = float2((hi - 0.5) * c.scale * 1.3, c.scale * 0.25);
        float v = (1.0 + 0.6 * hi) * c.scale * 0.5 * spd;
        float4 wd = qb_wisp(c.p, b, sl, v, 0.09 * c.scale * (1.0 - Q_CALM), 4.0 + hi * 2.0, hi * 6.28, max(min(sl * v, c.scale * 0.6), 0.05), 3.3 * px);
        qb_wispPaint(R, c.p, wd, w * step(tb, t), saturate((t - tb) / (1.0 - tb)) * 0.9, (c.p - b) * 2.0 + hi * 5.0, s, P);
    }
}
void qb_soulGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SOUL, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * inside; float px = q_px();
    [branch] if (k <= 0.0) return;
    float rr = length(c.p / (c.scale * float2(1.0, 1.1)));
    float cov = 1.0 - smoothstep(0.1, 0.95, rr);
    qb_soulMist(R, c.p, k * 1.6, cov, c.t * spd, P);
    // ghost-fire burning in a few patches out of the mist
    float patch = qn_fbm(c.p * 0.07 + 3.1);
    qb_ghostFire(R, c.p, (patch - 0.58) * 1.2 + 0.1 * cov - 0.06, k, c.t * spd, P);
    qb_wispField(R, c.p, 1.4, 3.2, 0.8 * spd, 1.8, 3.2 * px, 0.55 * (0.4 + 0.6 * cov), k, c.t * spd, c.seed + 3.0, P);
}
void qb_soulRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SOUL, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float r = length(c.p), th = qb_ang(c.p);
    // a cold ghost-fire band: translucent tongues of varied height (2:1 and more) licking outward and up, a darker
    // root inside, gaps between tongue groups; tongues travel slowly round and flicker at a low rate
    float rb = max(r + d, 0.4);
    float al = th * rb;
    float n = qn_fbm(float2(cos(th), sin(th)) * 0.35 + float2(c.t * 0.03 * spd, c.ts * 0.02 + 0.3));
    float lick = qn_tex(float2(al * 0.32 - c.t * 0.05 * spd, -d * 0.12 + c.t * 0.1 * spd)).r;
    float up = saturate(0.55 - c.p.y / max(r, 0.1) * 0.45);
    float hgt = (0.14 + 0.85 * smoothstep(0.4, 0.8, lick) * up) * smoothstep(0.25, 0.4, n);
    float gapR = smoothstep(-0.75, -0.45, sin(3.0 * th + 1.1 + c.seed) + 0.5 * sin(5.0 * th + 2.0 * c.seed));   // round 4: 3 real gaps
    hgt *= gapR;
    float e = max(-d - (0.06 + 0.16 * smoothstep(0.3, 0.7, n)), d - 0.06);            // width 2:1 and more
    float tongue = qm_soft(max(d - 0.06, -d - hgt), 0.05) * step(0.0, -d + 0.06) * gapR;
    float root = qm_soft(e, 0.05) * smoothstep(0.25, 0.4, n) * gapR;
    float tip = saturate(-d / max(hgt, 0.05));
    qm_shadeMap(P, w * max(root, tongue * 0.6) * 0.45, R.s);
    qm_underStroke(P, d - 0.06, 0.5 * px, 0.4 * w * smoothstep(0.25, 0.4, n) * gapR, R.s);
    qm_over(P, lerp(R.s, R.b, 0.7), w * root * 0.55);
    qm_over(P, lerp(R.b, lerp(R.h, R.c, 0.25), tip), w * tongue * lerp(0.6, 0.3, tip));
    qm_emit(P, R.h, w * tongue * tip * 0.1);
    // wisps detaching from the band and rising
    float N = floor(rb * Q_TAU / 1.2);
    float x = th / Q_TAU * N; float idx = floor(x); float hh = q_hash(float2(qb_wrap(idx, N), c.seed + 7.0));
    float ac = (idx + 0.5) / N * Q_TAU;
    float2 b = (rb - 0.15) * float2(cos(ac), sin(ac));
    float T = 1.8 + hh;
    float sl = frac(c.t * spd / T + hh) * T;
    float4 wd = qb_wisp(c.p, b, sl, 0.6, 0.12 * (1.0 - Q_CALM), 4.0, hh * 6.0, max(min(sl * 0.6, 0.9), 0.05), 3.0 * px);
    qb_wispPaint(R, c.p, wd, w * step(0.25, hh), sl / T, (c.p - b) * 2.0 + hh * 5.0, c.t * spd, P);
}
void qb_soulTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SOUL, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px();
    // one big tadpole: a teardrop head lit on its leading (front) edge, a long torn tail swaying behind
    float sway = sin(along * 9.0 - c.t * 6.0 * spd) * c.scale * 0.25 * along * (1.0 - Q_CALM);
    float hr = c.scale * 0.3;
    float hw = hr * 0.85 * pow(saturate(1.0 - along), 1.1);
    float dt = max(abs(across - sway) - hw, c.p.x);
    float dh = length(c.p * float2(0.75, 1.0)) - hr;
    float4 wd = float4(dh, along > 1e-4 ? dt : 1.0, along, saturate(0.5 + c.p.x / (2.0 * hr)));
    qb_wispPaint(R, c.p, wd, w, 0.3, float2(along * 30.0, across * 4.0), c.t * spd * 2.0, P);
    // small wisps peeling off the tail and rising
    qb_wispField(R, c.p, 0.9, 1.8, 0.7 * spd, 0.8, 2.4 * px, 0.55, w * step(1e-4, along) * smoothstep(0.1, 0.3, along) * smoothstep(1.6, 0.4, abs(across)) * (1.0 - along), c.t * spd, c.seed + 9.0, P);
}
void qb_soulPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SOUL, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float k = w * region;
    qb_soulMist(R, c.p * 1.3, k * 0.5, 0.4, c.t * spd, P);
    qb_wispField(R, c.p, 1.3, 3.0, 1.0 * spd, 1.8, 3.2 * px, 0.5 * qb_more(c.variant), k, c.t * spd, c.seed, P);
}
// ================================================================================================ 14 MIND
// Identity: PERCEPTION BENDS. Ripples are lens bumps of the image (refraction in bodies; elsewhere a shaded inner slope,
// a lifted outer slope and a 1 px pink / cyan fringe split, never a stroked circle) travelling outward at constant
// speed, rings of THOUGHT GLYPHS (small arc-and-dot squiggles) counter-rotating, the almond eye at the source.
// Reduced motion: ripples freeze into still fringe arcs, glyph rings turn slowly.
float qb_wrapAng(float a) { return a - Q_TAU * floor(a / Q_TAU + 0.5); }
float3 qb_pink(int v) { return v == QV_DEMONIC ? float3(1.0, 0.25, 0.38) : float3(1.0, 0.435, 0.69); }
float3 qb_cyan(int v) { return v == QV_DEMONIC ? float3(0.63, 0.25, 1.0) : float3(0.435, 0.847, 1.0); }
// one lens ripple across distance x (iso, 0 = crest): inner slope pressed dark, outer slope lifted, fringe split
void qb_lensBand(QbR R, int v, float x, float a, float broken, inout QmPaint P)
{
    float px = q_px();
    float u = x / (3.0 * px);
    float g = -u * exp(-u * u) * 1.6;
    qm_shadeMap(P, a * saturate(-g) * 0.55, R.s);
    qm_over(P, lerp(R.h, R.c, 0.3), a * saturate(g) * 0.3);
    qm_emit(P, qb_pink(v), a * broken * q_strokeA(x - 3.2 * px, 0.5 * px) * 0.45);
    qm_emit(P, qb_cyan(v), a * broken * q_strokeA(x + 3.2 * px, 0.5 * px) * 0.4);
}
void qb_mindRipples(QbR R, int v, float2 p, float rad, float k, float s, float per, float spd, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float r = length(p), th = qb_ang(p);
    [loop] for (int i = 0; i < 3; i++)
    {
        float ph = lerp(frac(s * spd / per / 3.0 + i / 3.0), (i + 0.6) / 3.2, Q_CALM);
        float rr = rad * ph;
        float wob = (qn_tex(float2(th / Q_TAU * 4.0 + i * 0.37, ph * 0.5)).r - 0.5) * 0.18 * rr;
        float brk = smoothstep(0.35, 0.55, qn_tex(float2(th / Q_TAU * 3.0 - i * 0.21, 0.6 + ph * 0.3)).g);
        float a = k * (1.0 - ph) * smoothstep(0.0, 0.1, ph) * lerp(1.0, 0.55, Q_CALM);
        qb_lensBand(R, v, r - rr - wob, a, lerp(brk, 1.0, 0.3), P);
    }
}
float2 qb_mindWarp(float2 p, float rad, float s, float per, float spd)
{
    float r = length(p) + 1e-4; float o = 0.0;
    [loop] for (int i = 0; i < 3; i++)
    {
        float ph = frac(s * spd / per / 3.0 + i / 3.0);
        float x = (r - rad * ph) / 0.25;
        o += -x * exp(-x * x) * (1.0 - ph);
    }
    return p / r * o * 6.0 * q_px();
}
// a thought glyph in the unit box (round 2): FIVE distinct procedural families picked by id, each varied by hashes:
// 0 hooked spiral with a dot, 1 three dots on a bent stalk, 2 crossed arcs (a little knot), 3 an open eye-dot (ring +
// pupil), 4 a zigzag tick with a cap. Distance in unit-box units (< 0 inside the stroke centre line).
float qb_thought(float2 p, float id)
{
    float h1 = q_hash(float2(id, 1.3)), h2 = q_hash(float2(id, 7.7)), h3 = q_hash(float2(id, 3.1));
    float fam = floor(q_hash(float2(id, 11.9)) * 5.0);
    float d = 1.0;
    if (fam < 1.0)
    {
        d = q_sdArc(p - float2(0.1, 0.1), 0.6, h1 * Q_TAU, 1.3 + 0.6 * h2);
        d = min(d, q_sdArc(p - float2(0.1, 0.1), 0.28, h1 * Q_TAU + 2.0, 1.0));
        d = min(d, length(p - float2(-0.6, -0.65)) - 0.14);
    }
    else if (fam < 2.0)
    {
        d = q_sdArc(p - float2(0.0, 0.9), 1.0, Q_PI + (h1 - 0.5) * 0.6, 0.55);
        d = min(d, length(p - float2(-0.55, -0.55)) - 0.15);
        d = min(d, length(p - float2(0.0, -0.75 + 0.2 * h2)) - 0.15);
        d = min(d, length(p - float2(0.55, -0.55)) - 0.15);
    }
    else if (fam < 3.0)
    {
        d = q_sdArc(p - float2(-0.25, 0.0), 0.55, h1 * 2.0, 1.1);
        d = min(d, q_sdArc(p - float2(0.25, 0.0), 0.55, h1 * 2.0 + Q_PI, 1.1));
    }
    else if (fam < 4.0)
    {
        d = abs(length(p * float2(1.0, 1.5)) - 0.7) * 0.8;
        d = min(d, length(p - float2(0.15 * (h2 - 0.5), 0.0)) - 0.2);
    }
    else
    {
        float2 a0 = float2(-0.8, 0.4), a1 = float2(-0.25, -0.45), a2 = float2(0.25, 0.45), a3 = float2(0.8, -0.4 + 0.3 * h3);
        d = min(min(q_sdSeg(p, a0, a1), q_sdSeg(p, a1, a2)), q_sdSeg(p, a2, a3));
        d = min(d, length(p - float2(0.8, -0.75)) - 0.13);
    }
    return d;
}
// thought glyphs carried along DRIFTING ARCS (not rings): each arc spans 90-170 degrees of a circle whose radius and
// start angle drift with time; glyphs ride along it with gaps; arcs fade in at one end and out at the other
void qb_glyphRing(QbR R, float2 p, float rr, float k, float spin, float seed, float bright, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float px = q_px(); float r = length(p), th = qb_ang(p);
    float sz = max(4.5 * px, rr * 0.075);
    float n = max(floor(rr * Q_TAU / (sz * 3.2)), 4.0);
    float a = th + spin;
    float idx = floor(a / Q_TAU * n);
    float la = (a / Q_TAU * n - idx - 0.5) * Q_TAU / n;
    float id = qb_wrap(idx, n) + seed;
    // two arcs on this ring: centre angle c0 / c1, half-span 0.8-1.5 rad; the rest of the ring is empty
    float h = q_hash(float2(seed, 4.1));
    float aa = a - spin * 0.3;
    float w0 = 1.0 - smoothstep(0.75 + 0.6 * h, 0.95 + 0.6 * h, abs(qb_wrapAng(aa - h * Q_TAU)));
    float w1 = 1.0 - smoothstep(0.55 + 0.4 * h, 0.75 + 0.4 * h, abs(qb_wrapAng(aa - h * Q_TAU - 3.3)));
    float arcW = max(w0, w1);
    float drift = (q_hash(float2(id, 2.2)) - 0.5) * sz * 1.4;                 // glyphs sit off the line, not on a rail
    float2 lp = float2(la * rr, r - rr - drift) / sz;
    float vis = step(0.2, q_hash(float2(id, 9.0))) * arcW;
    float tilt = (q_hash(float2(id, 5.5)) - 0.5) * 1.2;
    lp = q_rot(lp, tilt);
    float d = (abs(lp.x) < 1.4 && abs(lp.y) < 1.4) ? qb_thought(lp, id) * sz : 1.0;
    qm_shadeMap(P, k * vis * q_strokeA(d, 1.6 * px) * 0.45, R.s);
    qm_over(P, lerp(lerp(R.b, R.h, 0.6), R.h, bright), k * vis * q_strokeA(d, 0.8 * px) * 0.95);
}
// two arcs of thought glyphs drifting in opposite senses at different radii
void qb_mindGlyphs(QbR R, float2 p, float rad, float k, float s, float spd, inout QmPaint P)
{
    float br = 0.06 * sin(s * 0.7) * (1.0 - Q_CALM);
    qb_glyphRing(R, p, rad * (0.52 + br), k, s * spd * 0.22, 0.0, 0.0, P);
    qb_glyphRing(R, p, rad * (0.88 - br), k, -s * spd * 0.3, 31.0, 1.0, P);
}
// the almond eye (motif 17 grammar): lids part with `open`, iris ring, dark pupil (slit when demonic)
void qb_eye(QbR R, int v, float2 p, float size, float open, float look, float k, inout QmPaint P)
{
    [branch] if (k <= 0.0 || open <= 0.0) return;
    float px = q_px();
    float hgt = max(size * 0.42 * open, 0.75 * px);
    float lid = qm_sdVesica(p, size, hgt);
    float2 ip = p - float2(look * size * 0.2, 0.0);
    qm_shadeMap(P, k * qm_fill(lid - 1.5 * px) * 0.8, R.s * 0.5);
    qm_over(P, lerp(R.c, R.h, 0.5), k * qm_fill(lid) * 0.8);
    float iris = length(ip) - size * 0.34;
    qm_over(P, R.b, k * qm_fill(lid) * qm_fill(iris));
    qm_over(P, R.h, k * qm_fill(lid) * q_strokeA(iris + 0.8 * px, 0.6 * px));
    float pup = v == QV_DEMONIC ? q_sdBox(ip, float2(size * 0.04 + 0.6 * px, size * 0.28)) : length(ip) - size * 0.14;
    qm_over(P, R.s * 0.4, k * qm_fill(lid) * qm_fill(pup));
    qm_over(P, R.s, k * q_strokeA(lid, 0.75 * px));
}
void qb_mindBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MIND, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px();
    // a violet haze of thought in drifting clouds (eroded by noise, no box tint), the map bending through qb_mindRefr,
    // and small glyph clusters drifting upward inside, each fading before it meets the border
    float hz = qn_fbm(c.p * 0.16 + float2(c.t * 0.03, -c.t * 0.02));
    float e = (dens - 0.5) * 0.7 + (hz - 0.5) * 0.8;
    float m = smoothstep(-0.05, 0.25, e);
    qm_shadeMap(P, w * m * 0.28, lerp(R.s, R.b, 0.6));
    qm_over(P, R.b, w * m * 0.12 * hz);
    qm_emit(P, qb_pink(c.variant), w * q_strokeA(e - 0.02, 0.6 * px) * 0.25);
    qm_emit(P, qb_cyan(c.variant), w * q_strokeA(e + 0.06, 0.6 * px) * 0.2);
    float4 h; float2 o = qb_grid(c.p + float2(0.0, c.t * 0.3 * spd), 0.95, c.seed, h);
    float ph = frac(c.t * 0.3 * spd + h.z);
    float vis = qm_bell(ph, 0.0, 0.9) * step(h.x, 0.5) * smoothstep(0.55, 0.85, dens);
    float sz = (4.0 + 1.5 * h.w) * px;
    float d = (abs(o.x) < sz * 1.4 && abs(o.y) < sz * 1.4) ? qb_thought(q_rot(o, (h.y - 0.5) * 1.2) / sz, floor(h.y * 97.0)) * sz : 1.0;
    qm_shadeMap(P, w * vis * q_strokeA(d, 1.6 * px) * 0.5, R.s);
    qm_over(P, lerp(R.b, R.h, 0.7), w * vis * q_strokeA(d, 0.8 * px));
    qb_demonInk(P, c.variant, c.p, c.ts, w * m * 0.5);
}
float2 qb_mindRefr(QmCtx c, float dens)
{
    return qb_mindWarp(c.p, c.scale * 2.4, c.t, 0.35, qb_spd(c.variant)) * smoothstep(0.05, 0.5, dens);
}
void qb_mindImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MIND, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, px = q_px(); float r = length(c.p);
    float rad = c.scale * 1.6;
    // 0-0.2 pressure: the area pinches darker, glyph rings fade in; 0.85-1 they dissolve
    float pre = qm_win(t, 0.0, 0.2) * (1.0 - qm_win(t, 0.85, 1.0));
    qm_shadeMap(P, w * pre * 0.3 * smoothstep(rad, 0.0, r), lerp(R.s, R.b, 0.5));
    qb_mindGlyphs(R, c.p, rad * 0.95, w * pre, c.t, spd, P);
    // 0.2 the eye opens; lens ripples expand at constant speed
    float open = q_easeOut(qm_win(t, 0.18, 0.26)) * (1.0 - q_easeIn(qm_win(t, 0.8, 0.88)));
    float rip = step(0.2, t) * (1.0 - qm_win(t, 0.85, 1.0));
    qb_mindRipples(R, c.variant, c.p, rad * 1.4, w * rip, max(c.t - 0.22, 0.0), 0.3, spd, P);
    qb_eye(R, c.variant, c.p, c.scale * 0.55, open, sin(c.t * 2.0) * 0.5 * (1.0 - Q_CALM), w * smoothstep(0.3, 0.55, c.energy + 0.2), P);
    // overload: mirror shards of the image burst out on strong casts
    float ov = qm_win(t, 0.22, 0.6) * smoothstep(0.7, 0.9, c.energy);
    [branch] if (ov > 0.0 && Q_QUALITY >= 0.5)
    {
        float th = qb_ang(c.p); float N = 11.0; float x = th / Q_TAU * N; float idx = floor(x);
        float hh = q_hash(float2(qb_wrap(idx, N), c.seed + 2.0));
        float rr = c.scale * (0.5 + q_easeOut(ov) * (0.8 + 0.6 * hh));
        float ac = (idx + 0.5) / N * Q_TAU;
        float2 o = q_rot(c.p - rr * float2(cos(ac), sin(ac)), ac + ov * 4.0 * qb_mo());
        float d = qm_sdTriangle(o, (2.0 + 2.0 * hh) * px, (4.0 + 3.0 * hh) * px);
        float a = w * (1.0 - ov) * step(0.3, hh);
        qm_shadeMap(P, a * qm_fill(d) * 0.2, R.s);
        qm_over(P, lerp(R.c, R.h, 0.5), a * q_strokeA(d + 0.6 * px, 0.5 * px) * step(o.y, 0.0) * 0.8);
        qm_emit(P, qb_cyan(c.variant), a * q_strokeA(d + 0.6 * px, 0.5 * px) * step(0.0, o.y) * 0.4);
    }
}
void qb_mindGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MIND, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * inside; float px = q_px();
    [branch] if (k <= 0.0) return;
    // haze in drifting clouds; where a cloud edge passes, the floor splits into a pink / cyan fringe (perception slips)
    float hz = qn_fbm(c.p * 0.07 + float2(c.t * 0.01, 0.0));
    float m = smoothstep(0.4, 0.65, hz);
    qm_shadeMap(P, k * (0.12 + 0.25 * m), lerp(R.s, R.b, 0.5));
    float e = hz - 0.52;
    qm_emit(P, qb_pink(c.variant), k * q_strokeA(e - 0.008, 0.5 * px) * 0.22);
    qm_emit(P, qb_cyan(c.variant), k * q_strokeA(e + 0.008, 0.5 * px) * 0.18);
    qb_mindGlyphs(R, c.p, c.scale * 1.0, k, c.t, spd, P);
    // eyes opening at hashed places of the floor
    float4 h; float2 o = qb_grid(c.p, 2.2, c.seed + 1.0, h);
    float ph = frac(c.t * 0.2 * spd + h.z);
    float op = qm_bell(ph, 0.1, 0.5);
    qb_eye(R, c.variant, o, 0.32, op, sin(c.t + h.w * 6.0) * (1.0 - Q_CALM), k * step(h.x, 0.35), P);
}
void qb_mindRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MIND, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float r = length(c.p), th = qb_ang(c.p);
    // a warped band: lens ripples leaving the border outward, broken by crawling gaps
    float brk = smoothstep(0.35, 0.55, qn_tex(float2(th / Q_TAU * 4.0 + c.t * 0.05 * spd, 0.3)).g);
    w *= qb_rimGaps(th, c.seed, c.t * spd);                                 // round 4: 3 real gaps
    [loop] for (int i = 0; i < 2; i++)
    {
        float ph = lerp(frac(c.t * 0.7 * spd + i * 0.5), 0.3 + 0.4 * i, Q_CALM);
        qb_lensBand(R, c.variant, d + ph * 0.7, w * (1.0 - ph) * smoothstep(0.0, 0.1, ph), brk, P);
    }
    qb_lensBand(R, c.variant, d * qb_rimW(th, c.seed), w * 0.45, lerp(brk, 1.0, 0.4), P);   // round 4: dimmer, varying width (no pale double hairline)
    // a ring of thought glyphs just inside
    float rb = max(r + d, 0.4);
    qb_glyphRing(R, c.p, max(rb - 0.35, 0.3), w, c.t * spd * 0.2, 7.0, 1.0, P);
}
void qb_mindTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MIND, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float2 lp = qm_local(c);
    // lens ripples left at past positions of the head (a chevron wake)
    float sp = c.scale * 0.9;
    float fr = frac(c.t * 2.0 * spd);
    float kx = floor(-lp.x / sp + fr);
    [loop] for (int j = 0; j < 2; j++)
    {
        float kk = max(kx + j, 0.0);
        float x0 = -(kk - fr) * sp;
        float age = (kk + 1.0 - fr) * 0.25;
        float dd = length(lp - float2(x0, 0.0)) - age * c.scale * 1.6;
        qb_lensBand(R, c.variant, dd, w * saturate(1.0 - age * 0.9) * step(lp.x, 0.2) * step(1e-4, along), 0.8, P);
    }
    // thought glyphs streaming along the path
    float sz = 4.0 * px;
    float u = (lp.x + c.t * 0.5 * spd) / (sz * 2.8);
    float idx = floor(u);
    float2 gp = float2((frac(u) - 0.5) * 2.8, across / sz);
    float gd = abs(gp.y) < 1.3 ? qb_thought(gp, idx) * sz : 1.0;
    float gv = w * step(1e-4, along) * (1.0 - along) * step(0.3, q_hash(float2(idx, 5.0)));
    qm_shadeMap(P, gv * q_strokeA(gd, 1.6 * px) * 0.45, R.s);
    qm_over(P, R.h, gv * q_strokeA(gd, 0.75 * px));
    qm_shadeMap(P, w * smoothstep(c.scale * 0.8, 0.0, abs(across)) * (1.0 - along) * step(1e-4, along) * 0.25, lerp(R.s, R.b, 0.5));
    qb_eye(R, c.variant, c.p, c.scale * 0.45, 1.0, 0.5, w, P);
}
void qb_mindPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MIND, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float k = w * region;
    // thought glyphs drifting upward, appearing and dissolving; a prismatic fringe on some
    float4 h; float2 o = qb_grid(c.p + float2(0.0, c.t * 0.25 * spd), 0.75, c.seed, h);
    float ph = frac(c.t * 0.35 * spd + h.z);
    float vis = qm_bell(ph, 0.0, 0.9) * step(h.x, 0.55 * qb_more(c.variant));
    float sz = (3.5 + 1.5 * h.w) * px;
    float d = (abs(o.x) < sz * 1.3 && abs(o.y) < sz * 1.3) ? qb_thought(o / sz, floor(h.y * 97.0)) * sz : 1.0;
    qm_shadeMap(P, k * vis * q_strokeA(d, 1.6 * px) * 0.5, R.s);
    qm_over(P, h.z > 0.5 ? R.h : lerp(R.b, R.h, 0.5), k * vis * q_strokeA(d, 0.75 * px));
    qm_emit(P, h.w > 0.5 ? qb_pink(c.variant) : qb_cyan(c.variant), k * vis * q_strokeA(d - 1.5 * px, 0.5 * px) * 0.3);
    // one eye blinking at the centre of the region
    float op = qm_bell(frac(c.t * 0.3 * spd), 0.1, 0.6);
    qb_eye(R, c.variant, c.p, c.scale * 0.15, op, sin(c.t * 1.5) * (1.0 - Q_CALM), k, P);
}

// ================================================================================================ 15 LIGHT
// Identity (round 3; MATTER_REVIEW_R2): PAINTED WARM LIGHT, not glowing geometry. Warm gold god-rays: 3-5 soft slanted
// shafts per shape (light from the upper left), each of its own width and brightness, fading at BOTH ends, breathing and
// sweeping slowly, with faint striations; DUST MOTES (1.5-3 px gold specks, a few soft out-of-focus discs) drifting down
// through them and lit only inside the light; warm amber BLOOM (gold over the map, never white: the core stop is used
// at <= 30 %); dapple POOLS on the floor where shafts land, fading at their edges and leaving most of the floor alone.
// The gold is laid down with qm_over (not only added) so that over the teal map it stays gold instead of turning green.
// No bars, no hairline arcs, no ticks, no rings.
// one soft slanted shaft: centre cx at height `top`, half-width hw, from top to bottom (iso y), fading at both ends
float qb_beam(float2 p, float cx, float hw, float top, float bottom, float slant, float s)
{
    float x = p.x - cx - (p.y - top) * slant;
    float prof = exp(-x * x / max(hw * hw * 0.55, 1e-4));
    float len = max(bottom - top, 0.1);
    float v = smoothstep(top, top + len * 0.3, p.y) * smoothstep(bottom, bottom - len * 0.25, p.y);
    float stri = 0.72 + 0.28 * qn_tex(float2(x / max(hw, 0.05) * 0.18 + s * 0.01, 0.37)).r;
    return prof * v * stri;
}
// kept for QebOrnament.cginc (holy rays): a few thick tapered rays of unequal length (n <= 8); returns intensity
float qb_thickRays(float2 p, float n, float L, float bw, float seed, float ts)
{
    float r = length(p), th = qb_ang(p);
    float x = th / Q_TAU * n + q_hash(float2(seed, 2.0)); float idx = floor(x);
    float h = q_hash(float2(qb_wrap(idx, n), seed));
    float h2 = q_hash(float2(qb_wrap(idx, n), seed + floor(ts * 6.0) * 0.31));
    float Li = L * (0.35 + 0.65 * h) * (0.9 + 0.1 * h2);
    float off = (frac(x) - 0.5 + (h - 0.5) * 0.3) * Q_TAU / n * r;
    float u = saturate(r / max(Li, 1e-3));
    float hw = bw * (1.0 - u) * (0.6 + 0.4 * h);
    return exp(-off * off / max(hw * hw, 1e-6)) * (1.0 - u) * smoothstep(0.0, 0.25, r) * step(r, Li);
}
// paint light of intensity I (0..~1.5): warm gold laid over the map, a little added glow, never white
void qb_lightPaint(QbR R, float I, float k, inout QmPaint P)
{
    float a = saturate(I);
    // the variant's own light colour, pushed away from grey (+70 % chroma) so over a cold map it reads as GOLD, not beige
    float3 col = lerp(R.b, R.h, a * 0.7);
    col = saturate(col + (col - dot(col, float3(0.299, 0.587, 0.114))) * 0.7);
    qm_shadeMap(P, k * a * 0.45, saturate(R.s * 2.2 + float3(0.25, 0.12, 0.0)));   // round 4: a warm seat under the light (the teal map no longer mixes gold into green)
    qm_over(P, col, k * a * 0.58);
    qm_emit(P, col, k * I * 0.2);
    qm_emit(P, lerp(R.h, R.c, 0.3), k * smoothstep(0.75, 1.3, I) * 0.12);
}
// dust motes drifting down through the light; lit only where the light is (lightK), a few soft larger discs
void qb_motes(QbR R, float2 p, float lightK, float k, float s, float seed, float dens, inout QmPaint P)
{
    [branch] if (k * lightK <= 0.002) return;
    float px = q_px();
    float2 q = p + float2(-s * 0.05, -s * 0.16);
    float4 h; float2 o = qb_grid(q + float2(sin(s * 0.7 + q.y * 1.7) * 0.06 * (1.0 - Q_CALM), 0.0), 0.42, seed + 3.0, h);
    float big = step(0.82, h.w);
    float rad = lerp((0.75 + 0.6 * h.z) * px, 1.6 * px, big);
    float tw = lerp(0.65 + 0.35 * sin(s * 3.0 + h.y * 30.0), 0.8, Q_CALM);
    float keep = step(h.x, dens * 0.55);
    float m = qm_soft(length(o) - rad, lerp(0.8, 1.6, big) * px) * keep * saturate(lightK * 1.5);
    qm_shadeMap(P, k * qm_soft(length(o) - rad - 1.0 * px, 0.8 * px) * keep * saturate(lightK) * 0.25 * (1.0 - big), R.s);
    qm_over(P, lerp(R.h, R.c, 0.2 * (1.0 - big)), k * m * lerp(0.9, 0.45, big) * tw);
    qm_emit(P, R.h, k * m * 0.25 * tw);
}
// a soft dapple pool on the floor (iso ellipse squashed), centred c0, radius rr
float qb_pool(float2 p, float2 c0, float rr, float seed)
{
    float2 q = (p - c0) * float2(1.0, 1.9);
    float n = qn_tex(q * 0.25 + seed).r;
    return smoothstep(rr, rr * 0.35, length(q) + (n - 0.5) * rr * 0.5);
}
void qb_lightBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_LIGHT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * smoothstep(0.05, 0.75, dens);
    // 4 shafts of different width and brightness crossing the shape, each fading at both ends, breathing and swaying
    float I = 0.0;
    [unroll] for (int i = 0; i < 4; i++)
    {
        float hi = q_hash(float2(i * 1.7, c.seed + 11.0));
        float cx = -3.0 + i * 1.55 + (hi - 0.5) * 0.6 + sin(c.t * 0.25 * spd + hi * 6.0) * 0.15;
        float hw = 0.22 + 0.32 * hi;
        float top = -3.4 + hi * 1.6, bot = 2.6 + q_hash(float2(i, c.seed + 2.0)) * 1.6;
        I += qb_beam(c.p, cx, hw, top, bot, 0.32, c.t * spd + i * 5.0) * (0.55 + 0.45 * hi) * (0.8 + 0.2 * sin(c.t * 0.9 * spd + hi * 9.0));
    }
    float haze = smoothstep(0.2, 0.9, dens) * 0.12;
    qb_lightPaint(R, I * 1.35 + haze, k, P);
    if (Q_QUALITY >= 0.5) qb_motes(R, c.p, I * 1.6, k, c.t * spd, c.seed, 0.8, P);
    qb_demonInk(P, c.variant, c.p, c.ts, k * 0.6);
}
void qb_lightImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_LIGHT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, px = q_px(); float r = length(c.p); float s = c.t * spd;
    P.glowAir = max(P.glowAir, 0.6);
    // 0-0.08 warm glow gathers on the target and motes converge; the surround dims (radially) for the whole life
    qm_shadeMap(P, w * qm_win(t, 0.0, 0.08) * (1.0 - qm_win(t, 0.75, 1.0)) * smoothstep(c.scale * 0.5, c.scale * 1.2, r) * smoothstep(c.scale * 2.6, c.scale * 1.6, r) * 0.3, R.s);
    float gat = q_easeIn(qm_win(t, 0.0, 0.08)) * (1.0 - qm_win(t, 0.08, 0.16));
    qb_lightPaint(R, gat * exp(-r / (c.scale * 0.3)) * 1.1, w, P);
    // 0.04-0.12 three shafts descend from above onto the target, then stand, BREATHE and SWEEP (their slant swings),
    // 0.7-0.95 they thin and fade from the top down
    float sd = q_easeIn(qm_win(t, 0.04, 0.12));
    float fadeT = q_easeInOut(qm_win(t, 0.68, 0.95));
    float shK = w * step(0.04, t);
    float top = -c.scale * 3.4 + fadeT * c.scale * 3.0, bot = lerp(-c.scale * 3.4, c.scale * 0.35, sd);
    float sw = sin(c.t * 1.1 * spd) * 0.06 * (1.0 - Q_CALM);
    float br = 0.85 + 0.15 * sin(c.t * 2.3 * spd);
    float I = qb_beam(c.p, -c.scale * 0.95, c.scale * 0.3 * br, -c.scale * 3.4, bot, 0.3 + sw, s)
            + 0.65 * qb_beam(c.p, -c.scale * 1.7, c.scale * 0.17, -c.scale * 3.4 + 0.5, bot - 0.25, 0.3 + sw * 1.4, s + 3.0)
            + 0.5 * qb_beam(c.p, -c.scale * 0.2, c.scale * 0.13, -c.scale * 3.4 + 0.8, bot - 0.4, 0.3 - sw, s + 7.0);
    I *= smoothstep(top, top + c.scale * 0.8, c.p.y) * (1.0 - fadeT * 0.6);
    qb_lightPaint(R, I, shK, P);
    // the floor pool where the light lands
    float pk = qm_win(t, 0.1, 0.18) * (1.0 - qm_win(t, 0.75, 1.0));
    qb_lightPaint(R, qb_pool(c.p, float2(0.0, c.scale * 0.3), c.scale * 0.9, c.seed) * 0.55 * pk, w, P);
    // 0.12-0.5 the hit: a warm amber bloom and a few thick soft rays, then they FADE (gone by 0.55)
    float bx = q_easeOut(qm_win(t, 0.11, 0.26));
    float rk = w * step(0.11, t) * (1.0 - q_easeIn(qm_win(t, 0.3, 0.55)));
    float ry = qb_thickRays(c.p, 5.0, c.scale * (0.4 + 1.1 * bx), c.scale * 0.22, c.seed, lerp(c.ts, 0.0, Q_CALM));
    qb_lightPaint(R, ry * 0.4 + exp(-r / (c.scale * 0.6)) * (0.4 + 0.6 * q_flash(qm_bell(t, 0.11, 0.24))) * 0.85, rk, P);   // round 4: a soft bloom, no starburst
    // motes fall through the shafts for the whole life and drift down slowly after the shafts are gone
    if (Q_QUALITY >= 0.5) qb_motes(R, c.p, I * 1.3 + 0.35 * pk * smoothstep(c.scale * 1.8, c.scale * 0.5, r), w * (1.0 - qm_win(t, 0.85, 1.0)), s, c.seed, 0.75, P);
}
void qb_lightGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_LIGHT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * inside; float px = q_px();
    [branch] if (k <= 0.0) return;
    P.glowAir = min(P.glowAir, 0.3);
    // 4 shafts slanting down onto the floor, each landing in a soft dapple pool; most of the floor untouched
    float I = 0.0, pool = 0.0;
    [unroll] for (int i = 0; i < 4; i++)
    {
        float hi = q_hash(float2(i, c.seed + 1.0)), h2 = q_hash(float2(i, c.seed + 4.0));
        float2 land = float2((i - 1.5) * c.scale * 0.42 + (hi - 0.5) * 0.8, (h2 - 0.45) * c.scale * 0.9);
        float hw = 0.2 + 0.25 * hi;
        float br = (0.6 + 0.4 * hi) * (0.75 + 0.25 * sin(c.t * 0.7 * spd + hi * 6.0));
        float top = land.y - 3.5;
        I += qb_beam(c.p, land.x - (land.y - top) * 0.3, hw, top, land.y + 0.1, 0.3, c.t * spd + i * 3.0) * br;
        pool = max(pool, qb_pool(c.p, land, hw * 2.6, hi * 5.0) * br);
    }
    float edge = smoothstep(0.0, 0.8, inside);
    qb_lightPaint(R, (I * 0.85 + pool * 0.8) * edge, k, P);
    if (Q_QUALITY >= 0.5) qb_motes(R, c.p, I * 1.4 + pool * 0.6, k, c.t * spd, c.seed, 0.7, P);
}
void qb_lightRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_LIGHT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float r = length(c.p), th = qb_ang(c.p);
    // 6 soft light POOLS lying on the border (gaps between them), each lit by a short shaft falling onto it from the
    // upper left; pools breathe; motes drift in the shafts. No line along the border.
    float N = 6.0;
    float x = th / Q_TAU * N + 0.13; float idx = floor(x); float hi = q_hash(float2(qb_wrap(idx, N), c.seed + 3.0));
    float ac = (idx + 0.5 - 0.13 + (hi - 0.5) * 0.3) / N * Q_TAU;
    float rb = max(r + d, 0.4);
    float2 land = rb * float2(cos(ac), sin(ac));
    float br = (0.55 + 0.45 * hi) * (0.75 + 0.25 * sin(c.t * 0.9 * spd + hi * 7.0)) * step(0.15, hi);
    float pr = 0.5 + 0.35 * hi;
    float pool = qb_pool(c.p, land, pr, hi * 9.0);
    float top = land.y - 1.4 - hi * 0.8;
    float I = qb_beam(c.p, land.x - (land.y - top) * 0.3, 0.14 + 0.1 * hi, top, land.y + 0.05, 0.3, c.t * spd + idx * 2.0);
    qm_shadeMap(P, w * pool * 0.12 * br, R.s);
    qb_lightPaint(R, (pool * 1.0 + I * 0.9) * br, w, P);
    if (Q_QUALITY >= 0.5) qb_motes(R, c.p, (I * 1.4 + pool * 0.5) * br, w, c.t * spd, c.seed + 2.0, 0.8, P);
}
void qb_lightTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_LIGHT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float2 lp = qm_local(c);
    float on = step(1e-4, along) * (1.0 - along);
    // a thick warm head (amber bloom, gold core, never white) with 4 short soft rays turning slowly
    float hd = length(lp);
    float head = exp(-hd / (c.scale * 0.32)) * 1.1 + qm_soft(hd - c.scale * 0.2, c.scale * 0.12) * 0.5;
    float ry = qb_thickRays(q_rot(lp, c.t * 0.8 * spd), 4.0, c.scale * 1.1, c.scale * 0.22, c.seed, 0.0);
    qm_shadeMap(P, w * qm_soft(hd - c.scale * 0.45, c.scale * 0.2) * 0.25, R.s);
    qb_lightPaint(R, head + ry * 0.6, w, P);
    // a soft wide wake that widens and fades (not a line), with motes left behind drifting down
    float hw = c.scale * (0.22 + 0.45 * along);
    float wake = exp(-across * across / max(hw * hw, 1e-4)) * on * (1.0 - along) * 0.55;
    qb_lightPaint(R, wake, w, P);
    if (Q_QUALITY >= 0.5) qb_motes(R, c.p + float2(0.0, -along * 0.6), wake * 2.0 + on * 0.5 * smoothstep(1.2, 0.2, abs(across)), w, c.t * spd, c.seed, 0.8, P);
}
void qb_lightPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_LIGHT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * region;
    // two broad faint shafts and dust motes drifting down through them (the motes are the particles)
    float I = qb_beam(c.p, -1.2, 0.9, -5.0, 4.0, 0.3, c.t * spd) * 0.45 + qb_beam(c.p, 1.6, 0.6, -4.5, 3.5, 0.3, c.t * spd + 4.0) * 0.35;
    qb_lightPaint(R, I, k, P);
    qb_motes(R, c.p, I * 1.5 + 0.3, k, c.t * spd, c.seed + 5.0, 0.6 * qb_more(c.variant), P);
}
// ================================================================================================ 16 SHADOW
// Identity (round 2): FLAT CREEPING INK. Shadow hugs the floor: irregular ink pools whose fingered edges advance across
// frames along the direction of travel, soft smoke fingers rising and curling out of the pool (never radial bristles),
// and at most a few crimson glints per cell. It occludes and spreads; it has no opening and no lit lips (that is void).
// ink pool density at p (iso, y down): an ellipse flattened along the floor, stretched forward along dir, its border
// broken into fingers that creep outward with time. R0 = radius (iso), grow = 0..1 front. Returns signed distance
// (< 0 inside) and in y the finger coordinate (0 at the body, 1 at a finger tip).
float2 qb_inkPool(float2 p, float2 dir, float R0, float grow, float s, float seed)
{
    float2 d = normalize(dir + float2(1e-5, 0.0));
    float2 lp = float2(dot(p, d), dot(p, float2(-d.y, d.x)));
    lp.x -= R0 * 0.3 * grow;                                                // the pool creeps forward
    float2 q = lp / float2(1.2, 0.85);
    float r = length(q) + 1e-4, th = atan2(q.y, q.x);
    // lobed body: a low-frequency wobble of the radius (spilled liquid), slowly breathing
    float lob = qn_tex(float2(th / Q_TAU * 0.12 + seed * 0.013, seed * 0.011 + s * 0.004)).r - 0.5;
    float Rb = R0 * grow * (1.0 + 0.55 * lob);
    // 3-5 rivulets (fingers) with rounded tips creeping out of the lobes, longer as the front advances
    float sec = Q_TAU / 7.0;
    float idx = floor(th / sec);
    float hh = q_hash(float2(qb_wrap(idx, 7.0), seed));
    float ca = (idx + 0.3 + 0.4 * frac(hh * 9.1)) * sec;
    float da = abs(th - ca) * r;
    float L = R0 * (0.35 + 0.55 * frac(hh * 5.3)) * saturate(grow * 1.3 - 0.2) * step(0.45, hh) * (0.85 + 0.15 * sin(s * 0.8 + hh * 7.0));
    float fw = R0 * 0.12 * (0.7 + 0.6 * frac(hh * 3.7));
    float ext = L * exp(-(da / fw) * (da / fw));
    float edge = r - Rb - ext;
    edge = min(edge, length(q - float2(cos(ca), sin(ca)) * (Rb + L + fw * 0.6)) - fw * 0.55 * step(0.45, hh) * saturate(grow * 1.3 - 0.2));   // a droplet ahead of each finger
    float u = saturate((r - Rb * 0.8) / max(L + 0.2 * Rb, 1e-3));
    return float2(edge, u);
}
void qb_inkPaint(QbR R, int v, float2 p, float e, float u, float k, float s, inout QmPaint P)
{
    float px = q_px();
    [branch] if (k <= 0.0 || e > 0.35) return;
    float mott = qn_fbm(p * 0.45 + float2(s * 0.02, 0.0));
    float core = smoothstep(0.0, 0.6, -e);
    // occlusion first: the floor goes dark under the ink, fingertips thinner
    qm_shadeMap(P, k * qm_soft(e, 3.0 * px) * lerp(0.55, 0.85, core), R.s * 1.2);
    // the ink's own colour: violet-black, flat 2-tone, a slightly lighter body where it is thin
    qm_over(P, lerp(R.b, R.s, core * (0.5 + 0.5 * mott)), k * qm_soft(e + 1.0 * px, 2.5 * px) * lerp(0.35, 0.75, core));
    qm_over(P, lerp(R.b, R.h, 0.35), k * q_strokeA(e + 2.0 * px, 0.75 * px) * 0.35 * (1.0 - u));   // wet sheen of the edge
    qb_demonInk(P, v, p, s, k * core);
}
// soft smoke fingers rising and curling from a base line y0 (iso), n fingers across [-wd, wd]
void qb_shadowSmoke(QbR R, float2 p, float y0, float wd, float H, float n, float k, float s, float seed, inout QmPaint P)
{
    float px = q_px();
    float y = y0 - p.y;                                                     // height above the base (up = +)
    [branch] if (k <= 0.0 || y < -0.2 || y > H * 1.2 || abs(p.x) > wd + 0.8) return;
    float cw = 2.0 * wd / n;
    float idx = floor((p.x + wd) / cw);
    float hh = q_hash(float2(idx, seed));
    float h2 = frac(hh * 7.31);
    float u = saturate(y / (H * (0.55 + 0.45 * h2)));
    float cx = -wd + (idx + 0.5) * cw + (hh - 0.5) * cw * 0.4;
    // curl: the finger bends sideways more and more with height, swaying slowly
    float bend = (h2 - 0.5) * 1.2 * u * u + 0.18 * sin(u * 4.0 + s * 1.3 * qb_mo() + hh * 6.0) * u;
    float hw = cw * 0.32 * (1.0 - 0.75 * u) * (0.7 + 0.3 * hh);
    float dx = abs(p.x - cx - bend) - hw;
    float fog = qn_fbm(float2(p.x * 0.6, y * 0.5 - s * 0.06) + seed * 0.01);
    float m = qm_soft(dx + (fog - 0.5) * 0.25, 2.5 * px) * smoothstep(1.0, 0.7, u) * step(0.15, hh) * step(0.0, y + 0.1);
    qm_shadeMap(P, k * m * 0.35, R.s);
    qm_over(P, lerp(R.h, R.c, 0.12) * lerp(1.15, 0.9, u), k * m * lerp(0.6, 0.2, u));
}
// glints: at most a few per cell, crimson (core stop), 1-2 px, blinking slowly (frozen in reduced motion)
void qb_shadowGlints(QbR R, float2 p, float k, float s, float seed, inout QmPaint P)
{
    [branch] if (k <= 0.0 || Q_QUALITY < 0.5) return;
    float px = q_px();
    float4 h; float2 o = qb_grid(p, 0.55, seed + 2.0, h);
    float blink = Q_CALM > 0.5 ? 0.6 : qm_bell(frac(s * 0.6 + h.y * 3.0), 0.0, 0.35);
    float g = step(0.86, h.x) * blink;
    qm_emit(P, R.c, k * g * qm_fill(length(o) - 0.8 * px) * 0.9);
}
void qb_shadowBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SHADOW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float s = c.t * qb_mo(), px = q_px();
    float k = w * (0.8 + 0.2 * c.energy);
    // the shape is a smoky ink mass: eaten from its edge by curling smoke (up to ~0.8 cell), a lumpy translucent inside
    float2 fl = qn_flow(c.p * 0.05 + float2(0.0, s * 0.01));
    float n = qn_fbm(c.p * 0.16 + fl * 0.25 + float2(0.0, s * 0.025) + c.seed * 0.01);
    float n2 = qn_fbm(c.p * 0.4 + fl * 0.4 + float2(0.0, s * 0.05));
    float e = -(dens - 0.5) * 0.6 + max(n - 0.45, 0.0) * 2.0 + (n2 - 0.5) * 0.12;
    float m = qm_soft(e, 2.5 * px);
    float core = smoothstep(0.0, 0.5, -e);
    qm_shadeMap(P, k * m * lerp(0.45, 0.85, core * smoothstep(0.3, 0.65, n2)), R.s * 1.2);
    qm_over(P, lerp(R.b, R.s, core * n2), k * m * lerp(0.3, 0.7, core * n2));
    qm_over(P, lerp(R.b, R.h, 0.5), k * qm_soft(abs(e + 2.5 * px) - 1.0 * px, 1.5 * px) * 0.3 * smoothstep(0.4, 0.6, n2));
    qb_demonInk(P, c.variant, c.p, c.ts, k * core);
    // smoke lifting off the eaten edge, up the screen
    float wisp = qn_fbm(float2(c.p.x * 0.25, c.p.y * 0.08 + s * 0.04) + c.seed * 0.01);
    float band = smoothstep(-0.1, 0.12, e) * smoothstep(0.55, 0.15, e) * step(dens, 0.98);
    qm_over(P, lerp(R.b, R.h, 0.35), k * band * smoothstep(0.5, 0.72, wisp) * 0.5);
    qb_shadowGlints(R, c.p, k * smoothstep(0.25, 0.5, -e), s, c.seed, P);
}
void qb_shadowImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SHADOW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, px = q_px(), s = c.t * qb_mo();
    // 0-0.2 ink seeps out from under the target (fingers creeping); 0.2-0.26 the pool blooms (a darkening beat);
    // 0.26-0.75 smoke fingers rise and curl; 0.75-1 the pool recedes toward its source by erosion
    float grow = q_easeOut(qm_win(t, 0.0, 0.22)) * 0.6 + 0.2 * q_easeOut(qm_win(t, 0.2, 0.3)) + 0.3 * qm_win(t, 0.3, 0.75);   // round 4: keeps CREEPING (no static blot)
    float recede = q_easeIn(qm_win(t, 0.75, 1.0));
    float2 pp = c.p - float2(0.0, 0.35);
    float2 ip = qb_inkPool(pp, c.dir, c.scale * 0.6, grow * (1.0 - 0.85 * recede) + 0.02, s, c.seed);
    qm_shadeMap(P, w * qm_bell(t, 0.18, 0.32) * 0.45 * smoothstep(c.scale * 1.4, 0.0, length(pp)), R.s);
    qb_inkPaint(R, c.variant, c.p, ip.x, ip.y, w * step(0.005, t), s, P);
    float sm = q_easeOut(qm_win(t, 0.25, 0.45)) * (1.0 - qm_win(t, 0.7, 0.95));
    qb_shadowSmoke(R, c.p, -0.95, c.scale * 0.5, c.scale * 0.8 * (0.4 + 0.6 * sm), 4.0, w * sm, s, c.seed, P);
    qb_shadowGlints(R, c.p, w * qm_win(t, 0.3, 0.4) * (1.0 - recede) * step(ip.x, -0.1), s, c.seed, P);
}
void qb_shadowGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SHADOW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    [branch] if (w * inside <= 0.0) return;
    float s = c.t * qb_mo();
    // two or three pools that creep and merge, fingers advancing; the floor between them stays visible
    float cyc = frac(s / 4.5);                                              // round 4: the pools CREEP out (~1.5 px / 0.3 s), then recede
    float grow = lerp(0.5, 1.05, saturate(cyc / 0.82)) - 0.55 * q_easeIn(saturate((cyc - 0.82) / 0.18));
    grow = lerp(grow, 0.85, Q_CALM);
    float2 a = qb_inkPool(c.p - float2(-1.2, 0.6), float2(1.0, 0.25), c.scale * 0.5, grow, s, c.seed);
    float2 b = qb_inkPool(c.p - float2(1.6, -1.1), float2(-0.6, 1.0), c.scale * 0.36, grow, s + 3.0, c.seed + 7.0);
    float2 cc = qb_inkPool(c.p - float2(0.4, 2.2), float2(1.0, -0.2), c.scale * 0.28, grow, s + 6.0, c.seed + 13.0);
    float e = qm_smin(qm_smin(a.x, b.x, 0.35), cc.x, 0.35);
    float u = min(a.y, min(b.y, cc.y));
    qb_inkPaint(R, c.variant, c.p, e + (1.0 - inside) * 0.8, u, w, s, P);
    qb_shadowSmoke(R, c.p - float2(-1.0, 0.0), -1.3, 1.4, 2.2, 4.0, w * inside, s, c.seed + 2.0, P);
    qb_shadowGlints(R, c.p, w * inside * step(e, -0.15), s, c.seed + 4.0, P);
}
void qb_shadowRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SHADOW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(), th = qb_ang(c.p), s = c.t * qb_mo();
    float rb = max(length(c.p) + d, 0.5);
    // ink seeping along the border: a band of varying width (2:1 and more), with gaps, fingers creeping inward
    float n = qn_tex(float2(th / Q_TAU * 0.9 + c.seed * 0.01, s * 0.01)).r;
    float bw = 0.12 + 0.4 * smoothstep(0.3, 0.7, n);
    float fa = qn_tex(float2(th / Q_TAU * 1.1 + c.seed * 0.02, 0.4 + s * 0.008)).g;
    float reach = bw + 0.7 * smoothstep(0.55, 0.8, fa) * (0.8 + 0.2 * sin(s * 0.7 + fa * 9.0));
    float fw = lerp(1.0, 0.25, smoothstep(bw, reach, d));                   // fingers narrow toward their tips
    float e = max(-d - 0.05, d - reach) + (1.0 - fw) * 0.0;
    float fcore = smoothstep(0.62, 0.82, fa);
    e = lerp(max(-d - 0.05, d - bw), e, step(0.55, fa) * lerp(0.6, 1.0, fcore));
    e += smoothstep(0.3, 0.26, n) * 0.4;                                    // 2-4 gaps
    qb_inkPaint(R, c.variant, c.p, e, saturate(d / max(reach, 0.1)), w, s, P);
    // a little smoke lifting off the outer edge of the band, up the screen
    float up = saturate(-c.p.y / rb);
    float f = qn_fbm(float2(th / Q_TAU * 6.0, -d * 0.8 - s * 0.06) + c.seed * 0.02);
    qm_over(P, lerp(R.b, R.h, 0.3), w * smoothstep(0.55, 0.75, f) * smoothstep(-0.6, 0.0, d) * step(d, 0.05) * 0.4 * (0.4 + 0.6 * up) * step(0.22, n));
}
void qb_shadowTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SHADOW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(), s = c.t * qb_mo();
    // an ink smear dragged along the floor behind a dark head, with 3 darker stepped afterimages of the head
    float x = -c.p.x;
    float L = 4.5;
    float u = saturate(x / L);
    float hw = c.scale * (0.35 + 0.25 * u) * (1.0 - smoothstep(0.6, 1.0, u));
    float n = qn_fbm(float2(c.p.x * 0.3 + c.t * 0.3, across * 0.9) + c.seed * 0.01);
    float e = abs(across - 0.15 * u) - hw * (0.6 + 0.6 * n);
    e = max(e, -x - 0.05);
    qb_inkPaint(R, c.variant, c.p, e + u * 0.08, u, w * step(-0.3, x) * step(x, L), s, P);
    [loop] for (int i = 1; i <= 3; i++)
    {
        float lag = i * 0.45 + frac(c.t * 2.0) * 0.0;
        float rr = length((c.p + float2(lag, 0.0)) * float2(0.8, 1.0)) - c.scale * 0.42 * (1.0 - 0.15 * i);
        qm_shadeMap(P, w * qm_soft(rr, 2.0 * px) * (0.5 - 0.12 * i), R.s);
    }
    float rh = length(c.p * float2(0.8, 1.0)) - c.scale * 0.45;
    qb_inkPaint(R, c.variant, c.p, rh, 0.0, w, s, P);
    qm_emit(P, R.c, w * qm_fill(length(c.p - float2(0.05, -0.08)) - 0.9 * px) * 0.8);
}
void qb_shadowPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SHADOW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(), k = w * region, s = c.t * qb_mo();
    // soft drifting smoke puffs (two merged soft lobes, 5-10 px) sinking and creeping sideways; rare glints
    float4 h; float2 o = qb_grid(c.p + float2(-s * 0.12, -s * 0.04), 1.0, c.seed + 5.0, h);
    float sz = (2.5 + 3.0 * h.w) * px;
    float2 q = q_rot(o, h.z * 6.0);
    float dd = qm_smin(length(q) - sz, length(q - float2(sz * 1.2, sz * 0.3)) - sz * 0.7, sz * 0.6);
    dd += (qn_tex(q / px * 0.01 + h.zw).r - 0.5) * sz * 0.5;
    float m = qm_soft(dd, 2.0 * px) * step(h.x, 0.4);
    qm_shadeMap(P, k * m * 0.6, R.s);
    qm_over(P, lerp(R.b, R.h, 0.25), k * m * 0.55);
    qb_shadowGlints(R, c.p, k * 0.6, s, c.seed, P);
}
// ================================================================================================ 18 DISINTEGRATION
// Identity (round 3; MATTER_REVIEW_R2): MATTER PEELING AWAY AS ASH. The source keeps ITS OWN colours: in a body the
// flakes that break off are the map itself (refracted), elsewhere they are warm grey ASH (light tops, dark undersides),
// a minority tinted by the source's body colour; only ~12 % carry the crackling magenta-ember edge of the unstable
// matter. Flakes break off a crumbling EDGE (a staircase front that eats across the area), drift SIDEWAYS downwind and
// shear into horizontal streaks (>= 3:1 by mid-life, up to 5:1), shrinking as they dissolve. Behind the front: an ash
// layer with small piles, warm-dark holes and grey smoke. No plum squares as the main read, no glow-only pieces.
static const float3 QB_ASH0_D = float3(0.188, 0.149, 0.125);  // #302620 warm ash underside / hole
static const float3 QB_ASH0_M = float3(0.447, 0.365, 0.298);  // #725d4c
static const float3 QB_ASH0_L = float3(0.706, 0.604, 0.502);  // #b49a80 lit ash (never near-white)
// the ash takes 22 % of the variant's own ramp colour at the ash's luminance, so every palette variant keeps its own hue
// while the flakes still read as ash (round 3: fixed grey ash made all 8 variants the same 30-degree bin)
float3 qb_ashTint(float3 ash, float3 rc)
{
    float la = dot(ash, float3(0.299, 0.587, 0.114)); float lr = max(dot(rc, float3(0.299, 0.587, 0.114)), 1e-3);
    return lerp(ash, saturate(rc * (la / lr)), 0.07);
}
#define QB_ASH_D qb_ashTint(QB_ASH0_D, R.s)
#define QB_ASH_M qb_ashTint(QB_ASH0_M, R.b)
#define QB_ASH_L qb_ashTint(QB_ASH0_L, R.h)
struct QbFlake { float2 off; float cover; float hole; float edge; float age; };
float qb_disBreak(float2 g, float seed) { return q_hash(g * 0.37 + seed); }
QbFlake qb_disFlakes(float2 p, float s, float unstable, float seed)
{
    QbFlake F; F.off = 0.0; F.cover = 0.0; F.hole = 0.0; F.edge = 0.0; F.age = 0.0;
    float q = 3.5 * q_px();
    float2 u = p / q;
    float T = 1.5;
    float best = -1.0;
    // the own cell: has its flake left?
    float2 g0 = floor(u);
    float h0 = qb_disBreak(g0, seed);
    float ph0 = frac(s / T + h0);
    float on0 = step(h0, unstable);
    F.hole = on0 * step(0.12, ph0);
    F.edge = on0 * qm_bell(ph0, 0.0, 0.16);
    // flakes from cells below / left that drifted here
    [loop] for (int j = 0; j < 3; j++)
    {
        [loop] for (int i = 0; i < 3; i++)
        {
            float2 g = g0 + float2(-i, j);
            float h = qb_disBreak(g, seed);
            float ph = frac(s / T + h);
            float tau = max(ph - 0.12, 0.0) * T;
            float2 D = float2(0.55 + 0.6 * q_hash(g + 3.0), -0.9 - 0.5 * q_hash(g + 5.0)) * tau * 1.6;
            float st = 1.0 + 2.5 * smoothstep(0.25, 0.9, tau);
            float2 loc = u - g - D;
            loc.x = (loc.x - 0.5) / st + 0.5;
            float sz = 1.0 - smoothstep(0.6, 1.2, tau) * 0.6;
            float inside = step(abs(loc.x - 0.5), 0.5 * sz) * step(abs(loc.y - 0.5), 0.5 * sz);
            float ok = step(h, unstable) * step(0.12, ph) * inside * step(tau, 1.25);
            if (ok > 0.0 && tau > best) { best = tau; F.off = -(D + (loc - (u - g - D)) * float2(1.0, 0.0)) * q; F.cover = 1.0; F.age = tau / 1.25; }
        }
    }
    return F;
}
// grey smoke puffs drifting downwind over the holes; static in reduced motion
void qb_disSmoke(float2 p, float k, float s, float spd, inout QmPaint P, QbR R)
{
    [branch] if (k <= 0.0) return;
    s *= (1.0 - Q_CALM);
    float f = qn_warp(p * float2(0.09, 0.14) + float2(-s * 0.06 * spd, s * 0.03 * spd), float2(0.0, -s * 0.03 * spd), 0.5);
    float m = smoothstep(0.52, 0.66, f);
    qm_shadeMap(P, k * m * 0.5, QB_ASH_D);
    qm_over(P, lerp(QB_ASH_D, QB_ASH_M, smoothstep(0.6, 0.8, f)), k * m * 0.6);
}
// ash flakes for components that cannot move the map: FILLED flakes of warm grey ash (a minority in the source's body
// colour) drifting SIDEWAYS (+x, slightly up), tumbling, then shearing into horizontal streaks and shrinking. The grid is
// 3x wider than tall so a sheared streak (up to 5:1) is never clipped by its cell.
void qb_disChars(QbR R, float2 p, float k, float s, float spd, float seed, float dens, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float px = q_px();
    float mv = 1.0 - Q_CALM;                                                // reduced motion: flakes fade in place
    float2 q = p + float2(-s * 0.6, s * 0.12) * spd * mv;
    float4 h; float2 o = qb_grid(q * float2(0.34, 1.0), 0.4, seed, h);
    o.x /= 0.34;
    float life = lerp(frac(s * 0.4 * spd + h.z), 0.35, Q_CALM);
    o = q_rot(o, (h.z - 0.5) * 0.6 * (1.0 - smoothstep(0.1, 0.4, life)) * mv);   // tumbling, then lying flat as it shears
    float sz = (1.6 + 1.6 * h.w) * px * (1.0 - 0.45 * smoothstep(0.4, 1.0, life));
    float stretch = 1.0 + 4.0 * smoothstep(0.15, 0.7, life) * mv;          // >= 3:1 by mid-life
    float2 hb = float2(sz * stretch, sz / (1.0 + 0.25 * (stretch - 1.0)));
    float d = q_sdBox(o, hb);
    float keep = step(h.x, 0.6 * dens) * (1.0 - smoothstep(0.7, 1.0, life));
    // the streak's tail dissolves into a few grains (its left end breaks up first)
    float tailCut = smoothstep(-hb.x, hb.x * 0.2, o.x + (q_hash(floor(o / (1.5 * px)) + h.zw) - 0.5) * hb.x * smoothstep(0.3, 0.9, life) * 2.0);
    float fill = qm_fill(d) * lerp(1.0, tailCut, smoothstep(0.3, 0.6, life));
    qm_shadeMap(P, k * keep * qm_fill(q_sdBox(o - float2(-0.8, 1.0) * px, hb)) * 0.45, QB_ASH_D);
    // round 4: ~65 % of the flakes are the SOURCE itself (the map under them, lifted: a multiplicative tint keeps its own
    // hue), the rest warm grey ash; both get darker undersides and grey toward ash as they age
    float src = step(frac(h.w * 7.3), 0.65) * (1.0 - smoothstep(0.55, 0.95, life));
    float3 ash = lerp(QB_ASH_M, QB_ASH_L, smoothstep(0.2, 0.9, h.y));
    ash = lerp(ash, QB_ASH_D, smoothstep(-0.2, 1.0, o.y / max(hb.y, 1e-4)) * 0.45);   // dark underside
    float under = smoothstep(-0.2, 1.0, o.y / max(hb.y, 1e-4));
    qm_shadeMap(P, k * keep * fill * src, lerp(float3(1.7, 1.65, 1.6), float3(0.55, 0.5, 0.48), under));
    qm_over(P, ash * (1.0 - 0.25 * life), k * keep * fill * (1.0 - src));
    float hot = step(0.9, frac(h.w * 13.1 + h.y * 3.7)) * (1.0 - smoothstep(0.2, 0.6, life));
    float crack = Q_CALM > 0.5 ? 0.8 : 0.5 + 0.5 * q_hash(h.zw + floor(s * 12.0));
    qm_emit(P, lerp(R.h, R.c, 0.2), k * keep * hot * crack * q_strokeA(d + 0.5 * px, 0.5 * px) * 0.9);
}
void qb_disBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_DISINT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px();
    float n = qn_fbm(c.p * 0.35 + c.seed * 0.01);
    // an erosion front sweeping across the shape (left to right, 4 s): unstable at the front, holes and ash behind it
    float fx = lerp(-c.scale * 2.6, c.scale * 2.6, frac(c.t * 0.25 * spd + 0.3));
    float xf = c.p.x + (n - 0.5) * 1.2 - fx;
    float band = exp(-abs(xf) / 0.45);
    float behind = smoothstep(0.2, -0.4, xf) * smoothstep(-3.5, -1.5, xf);
    float unstable = saturate(smoothstep(0.1, 0.5, dens) * (0.15 + 0.95 * band + 0.3 * behind) * qb_more(c.variant));
    float live = (1.0 - Q_CALM) * step(0.5, Q_QUALITY);
    float inS = smoothstep(0.1, 0.5, dens);
    qm_shadeMap(P, w * inS * behind * 0.3, QB_ASH_D);
    // the front itself: a thin crackling ember seam on the flake grid (a minority of cells)
    qm_emit(P, lerp(R.h, R.c, 0.2), w * inS * exp(-abs(xf) / 0.07) * step(0.55, q_hash(floor(c.p / (3.5 * px)) + floor(c.ts * 12.0))) * 0.6);
    [branch] if (live > 0.0)
    {
        QbFlake F = qb_disFlakes(c.p, c.t * spd, unstable, c.seed);
        float hole = F.hole * (1.0 - F.cover);
        qm_shadeMap(P, w * hole * 0.7, QB_ASH_D);
        qm_over(P, lerp(QB_ASH_D, QB_ASH_M, 0.3), w * hole * 0.45);
        qm_emit(P, lerp(R.h, R.c, 0.3), w * F.edge * (1.0 - F.cover) * step(0.6, q_hash(floor(c.p / (3.5 * px)) + 2.0)) * 0.8);
        // the moving flake IS the map (refracted): a dark lower edge, and it greys into ash as it ages
        float2 fl = frac((c.p - F.off) / (3.5 * px));
        qm_shadeMap(P, w * F.cover * step(0.72, fl.y) * 0.5, QB_ASH_D);
        qm_over(P, lerp(QB_ASH_M, QB_ASH_L, step(fl.y, 0.3)), w * F.cover * smoothstep(0.5, 0.95, F.age) * 0.4);
    }
    else
    {
        qm_shadeMap(P, w * unstable * 0.4, QB_ASH_D);
        qb_disChars(R, c.p, w * smoothstep(0.05, 0.4, dens), c.t, 0.25, c.seed, 1.0, P);
    }
    // ash flakes peeling off the front and streaming sideways out of the shape
    if (Q_QUALITY >= 0.5) qb_disChars(R, c.p, w * inS * saturate(band * 1.4 + behind * 0.4), c.t, spd, c.seed + 4.0, 0.9, P);
    if (Q_QUALITY >= 0.5) qb_disSmoke(c.p, w * inS * behind * 0.7, c.t, spd, P, R);
}
float2 qb_disRefr(QmCtx c, float dens)
{
    float n = qn_fbm(c.p * 0.35 + c.seed * 0.01);
    float fx = lerp(-c.scale * 2.6, c.scale * 2.6, frac(c.t * 0.25 * qb_spd(c.variant) + 0.3));
    float xf = c.p.x + (n - 0.5) * 1.2 - fx;
    float unstable = saturate(smoothstep(0.1, 0.5, dens) * (0.15 + 0.95 * exp(-abs(xf) / 0.45) + 0.3 * smoothstep(0.2, -0.4, xf) * smoothstep(-3.5, -1.5, xf)) * qb_more(c.variant));
    QbFlake F = qb_disFlakes(c.p, c.t * qb_spd(c.variant), unstable, c.seed);
    // a 1 px shiver of the whole shape at 12 Hz
    float2 sh = (q_hash2(float2(floor(c.t * 12.0), c.seed)) - 0.5) * q_px() * step(0.3, dens);
    return F.off * F.cover + sh;
}
// impact refraction (contract 7f; round 4): in a band just behind the erosion front ~65 % of the flake cells shear
// SIDEWAYS downwind by 2-9 px, so the flakes that peel off are the struck source itself (its own colours); inside 0.8 of
// the burst radius only
float2 qb_disImpRefr(QmCtx c)
{
    float px = q_px(), q = 3.5 * px;
    float2 dir = normalize(c.dir + float2(1e-5, 0.0));
    float2 g = floor(c.p / q), gc = (g + 0.5) * q;
    float area = smoothstep(c.scale * 0.8, c.scale * 0.62, length(c.p * float2(0.9, 1.2)));
    float n = qn_fbm(gc * 0.3 + c.seed * 0.01) * 0.5 + 0.6 * dot(gc, dir) / c.scale;
    float since = lerp(-0.9, 1.1, qm_win(c.age, 0.1, 0.4)) - n;            // > 0 behind the front
    float lift = smoothstep(0.0, 0.05, since) * (1.0 - smoothstep(0.3, 0.42, since));
    float D = (2.0 + 7.0 * smoothstep(0.0, 0.3, since) * (0.6 + 0.4 * q_hash(g + 13.0))) * px;
    return -(dir * D + float2(0.0, -1.0) * D * 0.2) * lift * step(0.35, q_hash(g + 11.0)) * area * (1.0 - qm_win(c.age, 0.85, 1.0));
}
void qb_disImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_DISINT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, px = q_px(), q = 3.5 * px;
    float2 dir = normalize(c.dir + float2(1e-5, 0.0));
    float r = length(c.p);
    float area = smoothstep(c.scale * 1.2, c.scale * 0.8, length(c.p * float2(0.9, 1.2)));
    // the erosion front crosses the struck area FROM THE IMPACT SIDE (-dir) in 0.16-0.64 s, on the flake grid
    float2 g = floor(c.p / q), gc = (g + 0.5) * q;
    float n = qn_fbm(gc * 0.3 + c.seed * 0.01) * 0.5 + 0.6 * dot(gc, dir) / c.scale;
    float th = lerp(-0.9, 1.1, qm_win(t, 0.1, 0.4));
    float gone = step(n, th) * area;
    float edge = step(n, th) * step(th - 0.07, n) * area;                   // the 1-cell staircase edge of the front
    float fin = 1.0 - qm_win(t, 0.85, 1.0);
    // shiver before (0-0.12): the struck tile darkens a little at 12 Hz
    qm_shadeMap(P, w * area * qm_win(t, 0.0, 0.12) * (1.0 - qm_win(t, 0.12, 0.2)) * 0.3 * (0.6 + 0.4 * q_hash(float2(floor(c.ts * 12.0), 1.0))), QB_ASH_D);
    // behind the front: an ash layer (mottled warm grey, darker holes), not a black or plum square
    // round 4: behind the front the floor is bare and darkened (the subject stays readable), with scattered ash grains
    qm_shadeMap(P, w * gone * fin * 0.42, QB_ASH_D);
    qm_over(P, lerp(QB_ASH_M, QB_ASH_L, q_hash(g + 3.0)), w * gone * fin * step(0.86, q_hash(g + 7.0)) * 0.8);
    // the crackling edge: a minority of cells ember-magenta, re-seeded at 12 Hz (frozen in reduced motion); the rest ash
    float ck = step(0.8, q_hash(g + floor(c.ts * 12.0)));
    qm_over(P, QB_ASH_L, w * edge * (1.0 - ck) * (1.0 - qm_win(t, 0.4, 0.5)) * 0.8);
    qm_emit(P, lerp(R.h, R.c, 0.25), w * edge * ck * (1.0 - qm_win(t, 0.4, 0.5)) * 0.9);
    // flakes break off along the front and stream SIDEWAYS downwind (+dir), shearing into streaks
    float fk = qm_win(t, 0.12, 0.2) * (1.0 - qm_win(t, 0.75, 0.97));
    qb_disChars(R, c.p - dir * c.scale * 0.1, w * fk * smoothstep(c.scale * 2.4, c.scale * 0.5, length((c.p - dir * c.scale * 0.6) * float2(0.6, 1.0))), c.t, spd * 1.3, c.seed, 1.1, P);
    // grey smoke rolls over the hole (0.6-0.85 s), then clears
    float sm = qm_win(t, 0.36, 0.5) * (1.0 - qm_win(t, 0.82, 1.0));
    qb_disSmoke(c.p, w * sm * gone, c.t, spd, P, R);
}
void qb_disGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_DISINT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * inside; float px = q_px();
    [branch] if (k <= 0.0) return;
    // an EROSION FRONT eats across the floor (left to right, one pass every 6 s): ahead of it the floor is intact, at it
    // the floor crumbles on a staircase edge (a few ember cells) and flakes lift and stream sideways, behind it lies an
    // ash layer with small piles and darker holes that slowly settles and fades before the next pass
    float q = 3.5 * px;
    float2 g = floor(c.p / q), gc = (g + 0.5) * q;
    float ph = frac(c.t * spd / 2.6 + 0.35);
    float fx = lerp(-c.scale * 1.3, c.scale * 1.3, ph);
    float n = (qn_fbm(gc * float2(0.07, 0.16) + c.seed * 0.01) - 0.5) * 1.1 + (q_hash(g) - 0.5) * 0.25;
    float xf = gc.x + n - fx;                                               // < 0 behind the front
    float behind = step(xf, 0.0);
    float edge = behind * step(-q * 1.5, xf);
    float age = saturate(-xf / (c.scale * 1.6));
    float settle = 1.0 - smoothstep(0.85, 1.0, ph);                         // the ash fades before the next pass
    float ashK = k * behind * settle * (1.0 - age * 0.5);
    // round 4: no mottled field (the R3 'maze'): bare darkened floor, scattered ash grains, a few low heaps
    qm_shadeMap(P, ashK * 0.38, QB_ASH_D);
    qm_over(P, lerp(QB_ASH_M, QB_ASH_L, q_hash(g + 5.0)), ashK * step(0.9, q_hash(g + 3.0)) * 0.75);
    float ck = step(0.82, q_hash(g + floor(c.ts * 12.0)));
    qm_shadeMap(P, k * edge * 0.5, QB_ASH_D);
    qm_over(P, QB_ASH_L, k * edge * (1.0 - ck) * 0.7);
    qm_emit(P, lerp(R.h, R.c, 0.2), k * edge * ck * 0.6);
    if (Q_QUALITY >= 0.5)
    {
        qb_disChars(R, c.p, k * smoothstep(-1.6, 0.0, xf) * smoothstep(1.2, 0.0, xf), c.t, spd, c.seed, 1.5, P);
        qb_disSmoke(c.p, k * 0.5 * behind * settle * (1.0 - age), c.t, spd, P, R);
    }
}
void qb_disRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_DISINT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float q = 3.5 * px; float th = qb_ang(c.p);
    // a CRUMBLING border: the band is quantised to the flake grid with a ragged inner edge and missing chunks, a few
    // ember cells crackling on it, and ash flakes shedding OUTWARD and sideways from it; three spans are already gone
    float2 g = floor(c.p / q);
    float alive = smoothstep(0.32, 0.42, qn_tex(float2(cos(th), sin(th)) * 0.45 + 1.7).r);
    float rag = (q_hash(g + 1.3) - 0.5) * q * 2.5 + (qn_tex(float2(cos(th), sin(th)) * 1.2 + 0.4).r - 0.5) * 0.4;
    float dq = d + rag;
    float band = step(0.0, dq) * step(dq, 0.16) * alive;
    float ck = step(0.82, q_hash(g + floor(c.ts * 12.0) * 0.5));
    qm_shadeMap(P, w * band * 0.5, QB_ASH_D);
    qm_underStroke(P, d - 0.2, 0.75 * px, 0.4 * w * alive, QB_ASH_D);
    qm_over(P, lerp(QB_ASH_M, QB_ASH_L, step(dq, 0.05) * 0.7), w * band * (1.0 - ck) * 0.85);
    qm_emit(P, lerp(R.h, R.c, 0.2), w * band * ck * 0.85);
    // flakes peeling outward (polar frame: +y = outward) and drifting round the border
    float2 rp = float2(th * max(length(c.p) + d, 0.4), d);
    qb_disChars(R, rp, w * smoothstep(-1.4, 0.0, d) * smoothstep(0.25, 0.0, d) * (0.4 + 0.6 * alive), c.t, spd, c.seed, 0.9, P);
}
void qb_disTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_DISINT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px();
    float live = step(1e-4, along) * (1.0 - smoothstep(0.75, 1.0, along));
    float hw = c.scale * 0.5 * (1.0 - 0.4 * along);
    float n = qn_fbm(c.p * 0.6 + c.seed * 0.01);
    float wid = hw * (0.7 + 0.6 * n);
    float inb = step(abs(across), wid) * live;
    // the head: a crumbling ember-cored chunk; the path behind it is an ash smear breaking into streaks
    float hd = q_sdBox(c.p, float2(c.scale * 0.35, c.scale * 0.28)) + (q_hash(floor(c.p / (3.5 * px))) - 0.5) * 3.5 * px;
    qm_shadeMap(P, w * qm_fill(hd - 1.5 * px) * 0.5, QB_ASH_D);
    qm_over(P, lerp(QB_ASH_M, QB_ASH_L, step(c.p.y, 0.0)), w * qm_fill(hd) * 0.9);
    qm_emit(P, lerp(R.h, R.c, 0.2), w * qm_fill(hd + 2.0 * px) * step(0.7, q_hash(floor(c.p / (3.5 * px)) + floor(c.ts * 12.0))) * 0.8);
    qm_shadeMap(P, w * inb * (1.0 - along) * 0.35, QB_ASH_D);
    qm_over(P, lerp(QB_ASH_D, QB_ASH_M, n), w * inb * (1.0 - along) * 0.4);
    qb_disChars(R, c.p, w * live * smoothstep(wid * 2.4, wid * 0.4, abs(across)) * (1.0 - along * 0.4), c.t, spd, c.seed + 7.0, 1.1 - 0.4 * along, P);
    qb_disSmoke(c.p, w * smoothstep(0.3, 0.7, along) * (1.0 - along) * smoothstep(c.scale, 0.0, abs(across)), c.t, spd, P, R);
}
void qb_disPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_DISINT, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    qb_disChars(R, c.p, w * region, c.t, spd, c.seed, 1.0 * qb_more(c.variant), P);
    qb_disSmoke(c.p * 1.2, w * region * 0.4, c.t, spd, P, R);
}
// ================================================================================================ 19 BONE
// a curved tapered spike (horn) growing up from base b: height H, base half-width w0, bend; returns distance and the
// signed across offset (> 0 = shadow side)
float2 qb_spike(float2 p, float2 b, float H, float w0, float bend)
{
    float2 q = p - b;
    float u = -q.y / max(H, 1e-3);
    float uc = saturate(u);
    float cx = bend * uc * uc * H;
    float wd = w0 * pow(1.0 - uc, 1.3);
    float d = abs(q.x - cx) - wd;
    d = max(d, max(-q.y - H, q.y) * 0.8);
    return float2(d, (q.x - cx) / max(wd, 1e-4));
}
// paint bone: two-tone IVORY (core / bright stops lit, the body stop only on the far shadow side), a thin dark
// outline, a dark drop under it, ridged cracks after `crack`
void qb_bonePaint(QbR R, float2 p, float d, float side, float k, float crack, inout QmPaint P)
{
    [branch] if (k <= 0.0 || d > 2.5 * q_px()) return;
    float px = q_px();
    float f = qm_fill(d);
    qm_shadeMap(P, k * qm_fill(d - 1.5 * px) * 0.6, R.s);
    float3 col = lerp(lerp(R.c, R.h, 0.35), R.h, smoothstep(-0.3, 0.3, side));
    col = lerp(col, lerp(R.b, R.h, 0.4), smoothstep(0.45, 0.95, side));
    qm_over(P, col, k * f);
    qm_over(P, R.s, k * q_strokeA(d + 0.5 * px, 0.5 * px) * smoothstep(-0.2, 0.6, side) * 0.6);
    float cr = qn_tex(p * 0.6 + 0.17).g;
    qm_over(P, lerp(R.s, R.b, 0.3), k * f * smoothstep(0.84, 0.9, cr) * (0.35 + 0.65 * crack));
}
void qb_graveMist(float2 p, float k, float s, inout QmPaint P)
{
    float f = qn_warp(p * float2(0.12, 0.22), float2(s * 0.025, 0.0), 0.7);
    float m = smoothstep(0.45, 0.75, f);
    qm_shadeMap(P, k * m * 0.3, float3(0.4, 0.45, 0.44));
    qm_over(P, float3(0.353, 0.416, 0.4), k * m * 0.3);
}
// a ribcage: a vertebra spine with curved ribs arching down and out to both sides, dark gaps between them; the cage
// repeats every 2 cells across (one cage per 2-cell column of the shape)
void qb_boneBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_BONE, c.variant);
    float px = q_px();
    float e = (dens - 0.5) * 0.6;
    float in0 = qm_fill(-e + 0.02);
    float tw = 2.0;
    float x = c.p.x - 0.2 - tw * floor((c.p.x - 0.2) / tw + 0.5);
    float ax = abs(x);
    // ribs: parabolic arcs falling away from the spine, tapering toward their tips
    float v = (c.p.y - 0.55 * ax * ax - 0.1 * ax) / 0.36;
    float rf = frac(v);
    float tip = saturate(ax / 0.85);
    float th = 0.17 * (1.0 - 0.55 * tip);
    float ribD = (abs(rf - 0.5) - th) * 0.36;
    ribD = max(ribD, ax - 0.85);
    ribD = max(ribD, -e);
    // the spine: rounded vertebra blocks with processes
    float vy = (frac(c.p.y / 0.3) - 0.5) * 0.3;
    float sp = min(q_sdBox(float2(x, vy), float2(0.1, 0.1)) - 0.03, q_sdBox(float2(x, vy - 0.1), float2(0.16, 0.025)));
    sp = max(sp, -e);
    // dark gaps inside the cage, grave mist around it
    // (round 2) no dark disc: only the hollow of each cage (between spine and rib tips) darkens, raggedly; mist elsewhere
    float hollow = in0 * smoothstep(0.9, 0.6, ax) * smoothstep(0.3, 0.6, qn_tex(c.p * 0.25 + 0.4).r + 0.25);
    qm_shadeMap(P, w * hollow * 0.4, R.s);
    qb_graveMist(c.p, w * smoothstep(-0.6, 0.1, e) * 0.8, c.t * qb_mo(), P);
    qb_bonePaint(R, c.p, ribD, (rf - 0.5) / th * 0.5 + tip * 0.4, w, 0.3, P);
    qb_bonePaint(R, c.p, sp, x / 0.12, w, 0.2, P);
    qb_demonInk(P, c.variant, c.p, c.ts, w * qm_fill(min(ribD, sp)) * 0.6);
}
void qb_boneImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_BONE, c.variant);
    float t = c.age, px = q_px();
    // 0-0.15 mist gathers and the ground cracks
    qb_graveMist(c.p, w * qm_win(t, 0.0, 0.15) * (1.0 - qm_win(t, 0.85, 1.0)) * smoothstep(c.scale * 1.6, c.scale * 0.5, length(c.p * float2(0.7, 1.5))), c.t * qb_mo(), P);
    float gc = qn_tex(float2(qb_ang(c.p) / Q_TAU * 5.0, length(c.p) * 0.1)).g;
    qm_shadeMap(P, w * qm_win(t, 0.05, 0.15) * (1.0 - qm_win(t, 0.8, 1.0)) * smoothstep(0.86, 0.95, gc) * smoothstep(c.scale * 1.4, 0.0, length(c.p)), R.s);
    // 0.15-0.3 spikes punch up (staggered, hard stop) in a ring; 0.3-0.45 rattle; 0.7-0.85 crack; 0.85-1 crumble
    float rattle = (q_hash(float2(floor(c.t * 12.0), 1.0)) - 0.5) * 2.0 * px * qm_bell(t, 0.3, 0.45) * (1.0 - Q_CALM);
    float crack = qm_win(t, 0.7, 0.8);
    float crumble = qm_win(t, 0.85, 1.0);
    float dmin = 1e3; float sd = 0.0;
    [loop] for (int i = 0; i < 7; i++)
    {
        float hi = q_hash(float2(i * 1.9, c.seed + 4.0));
        float ang = (i / 7.0) * Q_TAU + hi * 0.4;
        float2 b = c.scale * float2(cos(ang) * 0.9, sin(ang) * 0.45 + 0.25);
        float tb = 0.15 + i * 0.02;
        float gr = q_easeOut(qm_win(t, tb, tb + 0.06)) * (1.0 + 0.0);
        gr = lerp(gr, qm_win(t, 0.15, 0.4), Q_CALM);
        float H = c.scale * (0.7 + 0.6 * hi) * gr * (1.0 - crumble * 0.9);
        float2 sp = qb_spike(c.p + float2(rattle, crumble * crumble * c.scale * 0.6), b, H, c.scale * (0.13 + 0.05 * hi), (cos(ang) > 0.0 ? 0.35 : -0.35));
        if (sp.x < dmin) { dmin = sp.x; sd = sp.y; }
    }
    float alive = step(0.15, t) * (1.0 - crumble);
    qb_bonePaint(R, c.p, dmin, sd, w * alive, crack, P);
    // splinters falling from the crumble
    [branch] if (crumble > 0.0 && Q_QUALITY >= 0.5)
    {
        float4 h; float2 o = qb_grid(c.p - float2(0.0, crumble * c.scale * 0.8), 0.35, c.seed + 1.0, h);
        o = q_rot(o, h.z * 6.0 + crumble * 5.0);
        float sdd = q_sdBox(o, float2((1.0 + 1.5 * h.w) * px, 0.9 * px));
        float keep = step(h.x, 0.45) * smoothstep(c.scale * 1.4, c.scale * 0.3, length(c.p * float2(0.8, 1.2)));
        qm_over(P, lerp(R.b, R.h, h.y), w * keep * qm_fill(sdd) * (1.0 - crumble));
    }
}
void qb_boneGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_BONE, c.variant);
    float k = w * inside; float px = q_px();
    [branch] if (k <= 0.0) return;
    qm_shadeMap(P, k * 0.3, float3(0.6, 0.62, 0.58));
    qb_graveMist(c.p, k * 1.2, c.t * qb_mo(), P);
    // ivory splinters scattered on the floor, at random angles
    float4 h; float2 o = qb_grid(c.p, 0.8, c.seed, h);
    o = q_rot(o, h.z * 6.28);
    float spl = qm_sdVesica(o, 0.15 + 0.08 * h.w, 0.055);
    qb_bonePaint(R, c.p, spl, o.y / 0.055, k * step(h.x, 0.5), 0.3, P);
    // half-buried ribs: arcs rising out of the floor, their feet in the mist
    float4 h3; float2 o3 = qb_grid(c.p + float2(0.3, 1.1), 2.1, c.seed + 5.0, h3);
    float rd = 1e3; float rs = 0.0;
    [loop] for (int i = 0; i < 3; i++)
    {
        float di = q_sdArc(o3 - float2(0.0, 0.3), 0.32 + i * 0.13, -Q_PI * 0.5, 1.05) - 0.038 * (1.0 - 0.2 * i);
        if (di < rd) { rd = di; rs = i; }
    }
    rd = max(rd, o3.y - 0.25);
    qb_bonePaint(R, c.p, rd, 0.0, k * step(h3.x, 0.5), 0.3, P);
    // small skulls: an ivory dome with two dark sockets, a nasal notch and a jaw
    float4 h2; float2 o2 = qb_grid(c.p + 0.6, 1.7, c.seed + 2.0, h2);
    o2 = q_rot(o2, (h2.z - 0.5) * 0.6);
    float sk = min(qm_sdEllipse(o2, float2(0.17, 0.15)), q_sdBox(o2 - float2(0.0, 0.12), float2(0.1, 0.05)) - 0.015);
    float sa = k * step(h2.x, 0.4);
    qb_bonePaint(R, c.p, sk, o2.x / 0.17, sa, 0.0, P);
    float sock = min(length(o2 - float2(-0.065, 0.0)), length(o2 - float2(0.065, 0.0))) - 0.045;
    qm_over(P, R.s * 0.6, sa * qm_fill(sock) * qm_fill(sk));
    qm_over(P, R.s * 0.6, sa * qm_fill(qm_sdTriangle(q_rot(o2 - float2(0.0, 0.085), -Q_PI * 0.5), 0.02, 0.04)) * qm_fill(sk));
    qm_over(P, R.s, sa * q_strokeA(o2.y - 0.12, 0.4 * px) * step(abs(o2.x), 0.09) * 0.8);
}
void qb_boneRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_BONE, c.variant);
    float px = q_px(); float r = length(c.p), th = qb_ang(c.p);
    // (round 2) a PALISADE: a dark root band on the border, spikes >= 4 px wide at the base of clearly varied heights
    // (stubs, mid, tall, every few a broken one) leaning a little, two-tone ivory with a dark base
    float rb = max(r + d, 0.4);
    float N = floor(rb * Q_TAU / 0.42);
    float x = th / Q_TAU * N; float idx = floor(x); float hh = q_hash(float2(qb_wrap(idx, N), c.seed));
    float h2 = q_hash(float2(qb_wrap(idx, N), c.seed + 3.0));
    float2 lp = float2((frac(x) - 0.5 + (h2 - 0.5) * 0.25) * rb * Q_TAU / N, d);
    float H = 0.22 + 0.9 * hh * hh;
    float2 sp = qb_spike(lp, float2(0.0, 0.1), H, max(0.15, 2.2 * px), (h2 - 0.5) * 0.7);
    sp.x = h2 > 0.85 ? max(sp.x, -lp.y - H * 0.45) : sp.x;                      // a few snapped short
    float band = abs(d - 0.06) - max(0.06, 2.0 * px);
    qm_shadeMap(P, w * qm_fill(band - 1.5 * px) * 0.65, R.s);
    qm_over(P, lerp(R.s, R.b, 0.35), w * qm_fill(band));
    qb_bonePaint(R, c.p, sp.x, sp.y, w, 0.0, P);
    qm_shadeMap(P, w * qm_fill(sp.x) * smoothstep(-0.18, 0.05, lp.y) * 0.55, R.s);   // dark base of each spike
    qb_graveMist(c.p, w * smoothstep(0.8, 0.0, abs(d)) * 0.6, c.t * qb_mo(), P);
}
void qb_boneTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_BONE, c.variant);
    float px = q_px();
    float live = step(1e-4, along) * (1.0 - smoothstep(0.8, 1.0, along));
    // (round 2) a BONE SPEAR dragging a VERTEBRA CHAIN: each vertebra a two-tone ivory block (>= 6 px) with upper and
    // lower processes, DARK JOINT gaps between them, shrinking toward the tail
    float sc = 1.0 - 0.55 * along;
    float sp = 0.5 * c.scale * 0.5 + 0.22;
    float2 lp = qm_local(c);
    float vx = (frac(lp.x / sp) - 0.5) * sp;
    float body = q_sdBox(float2(vx, across), float2(sp * 0.32 * sc, 0.17 * sc)) - 0.03;
    float proc = q_sdBox(float2(vx + abs(across) * 0.35, abs(across) - 0.28 * sc), float2(0.04 * sc, 0.1 * sc));
    float vd = max(min(body, proc), lp.x + c.scale * 0.35);
    float joint = qm_fill(max(abs(abs(vx) - sp * 0.5) - 1.5 * px, abs(across) - 0.12 * sc)) * live * step(lp.x, -c.scale * 0.35);
    qm_shadeMap(P, w * joint * 0.8, R.s);
    qb_bonePaint(R, c.p, vd, across / (0.17 * sc), w * live, along, P);
    // the spear head: a long tapered blade of bone pointing forward, ridge line, dark underside
    float tip = c.scale * 0.55, base = -c.scale * 0.4, hw = c.scale * 0.2;
    float u = saturate((tip - lp.x) / (tip - base));
    float hd = max(max(abs(lp.y) - hw * u, lp.x - tip), base - lp.x);
    qb_bonePaint(R, c.p, hd, lp.y / max(hw * u, 1e-3), w, 0.0, P);
    qm_over(P, R.h, w * qm_fill(hd) * q_strokeA(lp.y + 0.5 * px, 0.5 * px) * 0.8);
    qb_graveMist(c.p, w * live * smoothstep(c.scale * 1.2, 0.0, abs(across)) * 0.6, c.t * qb_mo(), P);
}
void qb_bonePart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_BONE, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float k = w * region;
    // splinters: angular chips tumbling and falling
    float4 h; float2 o = qb_grid(c.p - float2(0.0, c.t * 0.5 * spd), 0.42, c.seed, h);
    o = q_rot(o, h.z * 6.28 + c.t * (h.w - 0.5) * 6.0 * qb_mo());
    float d = qm_sdTriangle(o, (1.0 + 0.8 * h.w) * px, (3.0 + 2.0 * h.w) * px);
    qm_shadeMap(P, k * step(h.x, 0.4) * qm_fill(d - px) * 0.5, R.s);
    qm_over(P, lerp(R.b, R.h, h.y), k * step(h.x, 0.4 * qb_more(c.variant)) * qm_fill(d));
    // a few larger fragments (vertebra-like knobs)
    float4 h2; float2 o2 = qb_grid(c.p - float2(0.0, c.t * 0.3 * spd), 1.1, c.seed + 3.0, h2);
    o2 = q_rot(o2, h2.z * 6.0 + c.t * 1.5 * qb_mo());
    float fd = min(q_sdSeg(o2, float2(-0.12, 0.0), float2(0.12, 0.0)) - 0.03, min(length(o2 - float2(-0.13, 0.0)), length(o2 - float2(0.13, 0.0))) - 0.05);
    qb_bonePaint(R, c.p, fd, o2.y / 0.05, k * step(h2.x, 0.35), 0.0, P);
}

// ================================================================================================ 21 SWARM
// Identity (round 3): INDIVIDUAL INSECTS IN A FLOCK. Each insect: an amber back lit from above, a dark head, a 1 px
// dark halo and two translucent wing-blur lobes beating at ~20 Hz (<= 10 % glint); each wanders on its own small loop
// while the flock travels one shared flow. Impact: one stream pours in and wraps round the target as a turning collar.
// Round-2 notes: MANY TINY COORDINATED MITES. Fewer, clearly separate individuals in the outer cloud (one
// candidate per 6.5 px cell: a 3 x 2.5 px dark amber body with a 1 px dark halo and a 1 px wing flickering to the
// bright stop at 15 Hz, >= 2 px of map between neighbours), a second denser layer only in the core, and ONE shared
// flow that carries the whole mass >= 0.5 cell in 0.3 s; clumps (noise clouds advected by the flow) give density
// waves with gaps, never bands. Buzz jitter and wing flicker are frozen in reduced motion; the mass only drifts.
void qb_mites(QbR R, float2 p, float2 stream, float mask, float k, float s, float seed, inout QmPaint P)
{
    [branch] if (k <= 0.0 || mask <= 0.02) return;
    float px = q_px();
    float mv = 1.0 - Q_CALM;
    float2 head = normalize(stream + float2(1e-4, 0.0));                    // the shared heading of the flock
    [loop] for (int L = 0; L < 2; L++)
    {
        // the dense layer (L = 1) keeps nothing below mask 0.7 (no early break: fxc X3557 when mask is constant)
        float cs = (L == 0 ? 7.5 : 6.0) * px;
        float2 q = p - stream * (1.0 + 0.15 * L) + L * float2(0.37, 0.61) * cs;
        float2 g = floor(q / cs);
        float4 h = float4(q_hash2(g + seed + L * 13.0), q_hash2(g.yx + seed * 1.7 + L * 5.0));
        // each insect wanders on its own small loop round its place in the flock (individual motion, shared flow)
        float wph = s * (5.0 + 3.0 * h.z) * mv + h.w * 6.28;
        float2 wan = float2(cos(wph), sin(wph * 1.3)) * 0.13 * cs * mv;
        float2 jit = (q_hash2(g + seed + floor(s * 15.0) * 0.71) - 0.5) * 1.0 * px * mv;
        float2 o = q - (g + 0.3 + 0.4 * h.xy) * cs - wan - jit;
        float keep = step(h.x, L == 0 ? mask : (mask - 0.7) * 2.5);
        float2 hd = normalize(head + float2(-sin(wph), cos(wph * 1.3)) * 0.45 * mv + (h.zw - 0.5) * 0.4);
        float2 lo = float2(dot(o, hd), dot(o, float2(-hd.y, hd.x)));      // x along the insect's heading
        float abd = length((lo + float2(0.7 * px, 0.0)) * float2(0.62, 1.0)) - 1.05 * px;
        float hdd = length(lo - float2(1.3 * px, 0.0)) - 0.75 * px;
        float bd = min(abd, hdd);
        // wing blur: two pale translucent lobes either side, beating (alpha flicker) at ~20 Hz
        float beat = mv > 0.5 ? 0.5 + 0.5 * sin(s * 125.0 + h.z * 6.28) : 0.5;
        float2 wl = float2(lo.x + 0.2 * px, abs(lo.y) - 1.5 * px);
        float wd = length(wl * float2(0.6, 1.0 + 0.5 * beat)) - 1.1 * px;
        float glint = step(0.9, h.w) * beat;                                // <= 10 % catch the light
        qm_shadeMap(P, k * keep * qm_fill(min(bd, wd) - 1.0 * px) * 0.6, R.s * 0.4);
        qm_over(P, lerp(lerp(R.h, R.c, 0.45), R.c, 0.4 * glint), k * keep * qm_fill(wd) * (0.32 + 0.2 * beat + 0.35 * glint));
        float lit = saturate(0.65 - o.y / (1.6 * px));                        // amber back lit from above
        qm_over(P, lerp(R.b, lerp(R.h, R.c, 0.15), lit), k * keep * qm_fill(abd));
        qm_over(P, R.s, k * keep * qm_fill(hdd));
    }
}
// clumps of the mass: noise clouds advected by the shared flow (sharp front along dir, soft back), with gaps
float qb_swarmClump(float2 p, float2 dir, float s)
{
    float2 q = p - dir * s * (1.0 - Q_CALM * 0.85);
    float along = dot(q, dir);
    float n = qn_fbm(float2(along * 0.09, dot(q, float2(-dir.y, dir.x)) * 0.14) + 0.37);
    float n2 = qn_fbm(q * 0.2 + 1.3);
    float c = smoothstep(0.46, 0.66, n * 0.75 + n2 * 0.35);
    return c;
}
void qb_swarmBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SWARM, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float2 dir = normalize(c.dir + float2(1e-5, 0.0));
    float2 fl = qn_flow(c.p * 0.06 + c.t * 0.05) * 0.35 * (1.0 - Q_CALM);
    float v = 1.9 * spd;                                                    // cells per second along the flow
    float clump = qb_swarmClump(c.p + fl, dir, c.t * v);
    float mask = smoothstep(0.15, 0.6, dens) * (0.04 + 0.75 * clump) * qb_more(c.variant);
    qm_shadeMap(P, w * smoothstep(0.3, 0.8, dens) * clump * 0.18, R.s);
    qb_mites(R, c.p + fl, dir * c.t * v, mask, w, c.t, c.seed, P);
    qb_demonInk(P, c.variant, c.p, c.ts, w * smoothstep(0.3, 0.7, dens) * clump * 0.4);
}
void qb_swarmImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SWARM, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, r = length(c.p), th = qb_ang(c.p);
    // 0-0.3 ONE stream pours in from the upper left (dense head, sinuous thinner tail); 0.22-0.72 the mass WRAPS
    // round the target as a thick turning collar of clumps (the flock orbits, visible over many frames); 0.72-1 it
    // breaks up and disperses outward
    float a0 = 3.6 + (q_hash(float2(c.seed, 1.0)) - 0.5) * 0.6;
    float2 from = c.scale * 2.6 * float2(cos(a0), sin(a0));
    float2 dv = normalize(-from);
    float hp = q_easeOut(qm_win(t, 0.0, 0.3));
    float2 hpos = lerp(from, dv * c.scale * 0.5, hp);
    float2 lp = c.p - hpos;
    float along = dot(lp, dv), acr = dot(lp, float2(-dv.y, dv.x));
    float wob = sin(along * 2.2 - c.t * 6.0 * spd) * c.scale * 0.12 * (1.0 - Q_CALM) * saturate(-along / c.scale);
    float tailL = c.scale * (0.6 + 1.6 * hp);
    float wid = c.scale * (0.34 - 0.18 * saturate(-along / tailL));
    float stream = smoothstep(wid, wid * 0.35, abs(acr - wob)) * smoothstep(c.scale * 0.25, 0.0, along) * smoothstep(-tailL, -tailL * 0.6, along)
                 * (1.0 - qm_win(t, 0.3, 0.45)) * lerp(0.45, 1.0, smoothstep(-c.scale * 0.8, 0.0, along));
    // the collar round the target: clumps travelling round at 2.2 rad/s, its width breathing
    float wrap = qm_win(t, 0.22, 0.34) * (1.0 - qm_win(t, 0.72, 0.8));
    float disp = qm_win(t, 0.72, 1.0);
    float rc = c.scale * (0.62 + 1.5 * q_easeOut(disp));
    float ang = th - c.t * 2.2 * spd;
    float cl = qn_fbm(float2(cos(ang), sin(ang)) * 0.6 + float2(0.0, disp * 0.5));
    float band = smoothstep(c.scale * (0.42 + 0.3 * disp), c.scale * 0.08, abs(r - rc)) * smoothstep(0.32, 0.55, cl);
    float collar = band * max(wrap, (1.0 - disp) * step(0.72, t)) * (1.0 - 0.6 * disp);
    float mask = max(stream * 1.2, collar * 1.15);
    float2 flow = (step(0.3, t) > 0.5) ? (q_rot(c.p, c.t * 2.2 * spd) - c.p) : dv * c.t * 2.5 * spd;
    qm_shadeMap(P, w * mask * 0.2, R.s);
    qb_mites(R, c.p, flow, mask * qb_more(c.variant), w, c.t, c.seed, P);
}
void qb_swarmGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SWARM, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * inside; float px = q_px();
    [branch] if (k <= 0.0) return;
    // ONE waxy comb fragment (an irregular cluster of hex cells, some capped, some dark open), mites pouring out of it
    float2 cp = c.p - float2(-1.2, 0.8);
    float4 hx = qb_hexTile(cp, 0.42);
    float hh = q_hash(hx.zw * 3.1 + c.seed);
    float frag = smoothstep(1.95, 1.6, length(hx.zw * float2(1.0, 1.25)) + (hh - 0.5) * 0.8);   // ragged outline, cell-wise
    float wax = frag * qm_fill(-hx.x + 1.0 * px);
    qm_shadeMap(P, k * frag * 0.45, R.s);
    qm_over(P, lerp(R.b, R.h, 0.45 + 0.35 * hh * saturate(0.6 - hx.y * 2.0 + 0.5)), k * wax * 0.92);   // waxy amber
    qm_over(P, lerp(R.s, R.b, 0.3), k * wax * step(hh, 0.45) * qm_fill(hx.y - 0.2) * 0.9);   // open cells: dark wells
    qm_over(P, lerp(R.h, R.c, 0.25), k * wax * step(0.75, hh) * qm_fill(hx.y - 0.12) * 0.55); // capped cells: a glint
    qm_shadeMap(P, k * frag * q_strokeA(hx.x, 0.9 * px) * 0.6, R.s);
    // the stream pouring out of the comb, fanning over the floor along one shared flow
    float2 dir = normalize(float2(1.0, -0.45));
    float2 sp = c.p - float2(-1.2, 0.8);
    float along = dot(sp, dir), acr = dot(sp, float2(-dir.y, dir.x));
    float wob = sin(along * 0.9 - c.t * 1.5 * spd) * 0.35 * saturate(along / 2.0) * (1.0 - Q_CALM);
    float band = smoothstep(0.4 + 0.35 * max(along, 0.0), 0.1, abs(acr - wob)) * step(-0.3, along) * smoothstep(c.scale * 1.5, c.scale * 0.6, along);
    float v = 1.8 * spd;
    float mask = band * (0.15 + 0.85 * qb_swarmClump(c.p, dir, c.t * v));
    qb_mites(R, c.p, dir * c.t * v, max(mask, frag * 0.25), k, c.t, c.seed, P);
}
void qb_swarmRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SWARM, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float r = length(c.p), th = qb_ang(c.p);
    float rb = max(r + d, 0.4);
    // clouds of mites circling the border (sharp front, soft tail): the band breathes in width and has gaps
    float2 lp = float2(th * rb, d);
    float v = 1.6 * spd;
    float clump = qb_swarmClump(lp, float2(1.0, 0.0), c.t * v);
    float mask = smoothstep(0.45, 0.05, abs(d - 0.1)) * (0.04 + 0.95 * clump);
    qm_shadeMap(P, w * mask * 0.2, R.s);
    qb_mites(R, lp, float2(c.t * v, 0.0), mask, w, c.t, c.seed, P);
}
void qb_swarmTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SWARM, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float2 dir = normalize(c.dir + float2(1e-5, 0.0));
    float hw = c.scale * (0.45 + 0.6 * along);
    float front = smoothstep(-0.05, 0.02, along);
    float mask = front * smoothstep(hw, hw * 0.3, abs(across + sin(along * 8.0 - c.t * 3.0) * 0.15 * (1.0 - Q_CALM))) * (1.0 - along) * (1.0 - along) * 1.3;
    mask *= 0.3 + 0.7 * qb_swarmClump(c.p, dir, c.t * 2.0 * spd);
    qb_mites(R, c.p, dir * c.t * 2.0 * spd, mask, w, c.t, c.seed, P);
    qm_shadeMap(P, w * mask * 0.18, R.s);
}
void qb_swarmPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_SWARM, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    // one shared flow path (a slow S curve) carrying clouds of mites with gaps between them
    float2 dir = normalize(float2(1.0, 0.25));
    float2 fl = float2(0.0, sin(c.p.x * 0.8 + c.t * 0.6 * spd) * 0.45) * (1.0 - Q_CALM);
    float band = smoothstep(1.9, 0.6, abs(dot(c.p + fl, float2(-dir.y, dir.x))));
    float v = 1.8 * spd;
    float mask = band * (0.05 + 0.9 * qb_swarmClump(c.p + fl, dir, c.t * v)) * qb_more(c.variant);
    qm_shadeMap(P, w * region * mask * 0.12, R.s);
    qb_mites(R, c.p + fl, dir * c.t * v, mask, w * region, c.t, c.seed, P);
}
// ================================================================================================ 22 MAW
// a tooth: triangle pointing from base (on the jaw) toward `tip` direction; returns the distance
float qb_toothRow(float2 lp, float spacing, float len, float wd)
{
    // lp.x along the jaw, lp.y = depth from the jaw line toward the gullet (> 0)
    float x = (frac(lp.x / spacing) - 0.5) * spacing;
    return qm_sdTriangle(float2(lp.y, x), wd * spacing * 0.5, len);
}
void qb_toothPaint(QbR R, float d, float k, inout QmPaint P)
{
    float px = q_px();
    qm_shadeMap(P, k * qm_fill(d - 1.0 * px) * 0.7, float3(0.06, 0.02, 0.02));
    qm_over(P, float3(0.91, 0.863, 0.753), k * qm_fill(d));
    qm_over(P, R.s, k * q_strokeA(d + 0.4 * px, 0.4 * px) * 0.55);
}
// the gullet: a dark red-black spiral drawing inward
void qb_gullet(QbR R, float2 p, float rad, float k, float s, float spd, inout QmPaint P)
{
    float r = length(p) + 1e-4, th = qb_ang(p);
    float sp = frac(th / Q_TAU * 2.0 + log(r) * 1.5 - s * 0.8 * spd);
    float lane = smoothstep(0.0, 0.2, sp) * smoothstep(1.0, 0.6, sp);
    float in0 = qm_soft(r - rad, 0.15);
    qm_shadeMap(P, k * in0 * (0.75 + 0.2 * (1.0 - lane)), float3(0.08, 0.02, 0.02));
    qm_over(P, lerp(R.s, R.b, lane * smoothstep(0.0, rad, r)), k * in0 * 0.75);
}
// (round 2) an IRREGULAR GULLET: a dark throat whose mouth is a lumpy, slightly asymmetric opening (radius warped by
// low-frequency noise around the perimeter), 2-3 ridged FOLDS of flesh inside it that follow the same lumpy outline,
// each lit on its outer lip and sliding slowly inward (swallowing), and ONE ring of teeth of uneven size pointing
// inward from the mouth's lip with gaps (a missing tooth here and there). Returns nothing; rad in iso.
void qb_gulletMouth(QbR R, float2 p, float rad, float k, float s, float spd, float seed, inout QmPaint P)
{
    [branch] if (k <= 0.0 || rad < 0.12) return;
    float px = q_px();
    float r = length(p * float2(1.0, 1.2)) + 1e-4, th = qb_ang(p);
    float2 cr = float2(cos(th), sin(th));                                // seamless around the perimeter
    float lump = (qn_tex(cr * 0.06 + seed * 0.13).r - 0.5) * 0.5 + (qn_tex(cr * 0.15 + seed * 0.07 + 0.5).g - 0.5) * 0.15;
    float u = r / (rad * (1.0 + lump));                                   // 1 = the mouth lip
    float lipD = (u - 1.0) * rad;
    float inM = qm_fill(lipD);
    // flesh around the mouth (outside, a puckered lip 2-4 px), dark inside
    qm_shadeMap(P, k * qm_soft(lipD - 3.0 * px, 3.0 * px) * 0.55, float3(0.1, 0.03, 0.03));
    qm_over(P, lerp(R.s, R.b, 0.55), k * qm_fill(abs(lipD + 0.5 * px) - 2.5 * px));
    qm_over(P, lerp(R.b, R.h, 0.45), k * q_strokeA(lipD - 2.5 * px, 0.6 * px) * 0.8);
    // folds: iso-lines of u sliding inward (log so they bunch toward the dark centre)
    float fu = frac(-log(max(u, 0.02)) * 1.6 + s * 0.25 * spd);
    float deep = smoothstep(0.75, 0.1, u);
    float3 flesh = lerp(R.s, R.b, 0.2 + 0.5 * smoothstep(0.55, 0.85, fu) * (1.0 - deep));
    qm_shadeMap(P, k * inM * (0.55 + 0.4 * deep), float3(0.08, 0.02, 0.02));
    qm_over(P, flesh, k * inM * (0.7 - 0.5 * deep));
    qm_over(P, lerp(R.b, R.h, 0.5), k * inM * smoothstep(0.82, 0.88, fu) * smoothstep(0.98, 0.9, fu) * (1.0 - deep) * 0.7);
    qm_shadeMap(P, k * qm_soft(u - 0.28, 0.1), float3(0.01, 0.0, 0.0));
    // teeth: uneven ivory fangs pointing inward from the lip, some missing
    float n = max(floor(rad * Q_TAU / 0.4), 7.0);
    float x = th / Q_TAU * n; float idx = floor(x); float hh = q_hash(float2(qb_wrap(idx, n), seed));
    float len = min(rad * (0.14 + 0.14 * hh), 0.22 + 0.16 * hh);
    float2 lp = float2((frac(x) - 0.5) * rad * Q_TAU / n, (1.0 - u) * rad);
    float td = qm_sdTriangle(float2(lp.y + 1.0 * px, lp.x), (0.62 + 0.2 * hh) * rad * Q_TAU / n * 0.5, len);
    td = hh < 0.15 ? 1.0 : td;
    qb_toothPaint(R, td, k, P);
}
// two opposing jaws (upper / lower) of radius rad with teeth pointing inward; gap = half the vertical opening
void qb_jaws(QbR R, float2 p, float rad, float gap, float k, float erode, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float px = q_px();
    float thick = rad * 0.22;
    [loop] for (int j = 0; j < 2; j++)
    {
        float sg = j == 0 ? -1.0 : 1.0;
        float2 q = p - float2(0.0, sg * gap);
        float r = length(q), th = qb_ang(q);
        // the half-plane of this jaw
        float half_ = step(0.0, q.y * sg + rad * 0.12);
        float band = abs(r - rad - thick * 0.5) - thick * 0.5;
        band = max(band, -(q.y * sg + rad * 0.12));
        float er = step(erode, qn_tex(p * 0.5 + j * 0.3).r + 0.0) ;
        qm_shadeMap(P, k * qm_fill(band - 1.5 * px) * 0.6 * er, float3(0.06, 0.02, 0.02));
        float3 jc = lerp(R.b, float3(0.541, 0.416, 0.227), 0.35);
        qm_over(P, jc, k * qm_fill(band) * er);
        qm_over(P, R.h, k * qb_stroke(r - rad - 0.5 * px, 0.75 * px) * half_ * er);
        float2 lp = float2(th * rad, rad - r);
        float td = qb_toothRow(lp, rad * 0.36, rad * 0.32, 0.8);
        td = max(td, -(q.y * sg + rad * 0.05));
        qb_toothPaint(R, td, k * er, P);
    }
}
void qb_mawBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MAW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px();
    // (round 2) a fleshy mass with a ragged, lumpy edge and folds that follow the shape's own contours, studded with
    // small gullets (one per 2 x 2.4 cell tile, staggered, sized by the local density so none is cut by the border)
    float n = qn_fbm(c.p * 0.2 + 0.7);
    float e = (dens - 0.5) * 0.6 + (n - 0.5) * 0.5;
    float k = w * smoothstep(-0.05, 0.12, e);
    float fold = frac(e * 6.0 - c.t * 0.2 * spd);
    qm_shadeMap(P, k * 0.6, float3(0.12, 0.03, 0.03));
    qm_over(P, lerp(R.s, R.b, 0.25 + 0.4 * smoothstep(0.5, 0.85, fold)), k * 0.7);
    qm_over(P, lerp(R.b, R.h, 0.4), k * smoothstep(0.85, 0.9, fold) * smoothstep(0.98, 0.92, fold) * 0.5);
    float2 cs = float2(2.0, 2.4);
    float2 q = c.p; float col = floor(q.x / cs.x); q.y += frac(col * 0.5) * cs.y;
    float2 g = float2(col, floor(q.y / cs.y));
    float2 h = q_hash2(g + c.seed);
    float2 lp = q - (g + 0.5) * cs - (h - 0.5) * 0.25;
    float rad = 0.75 * smoothstep(0.6, 1.0, dens) * (0.8 + 0.2 * h.y);
    qb_gulletMouth(R, lp, rad, k * step(0.2, h.x), c.t, spd, h.x * 17.0, P);
    qb_demonInk(P, c.variant, c.p, c.ts, k * 0.5);
}
float2 qb_mawRefr(QmCtx c, float dens)
{
    float r = length(c.p) + 1e-4;
    float2 rad = c.p / r;
    float2 tg = float2(-rad.y, rad.x);
    float f = saturate(dens * 1.5) * smoothstep(0.0, c.scale * 0.4, r) * (0.6 + 0.4 * c.energy);
    return (rad * 3.0 + tg * 1.5) * q_px() * f;
}
void qb_mawImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MAW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, px = q_px(); float r = length(c.p);
    float rad = c.scale * 0.72;
    // 0-0.14 the jaws open wide, the gullet darkens; 0.2-0.24 SNAP; 0.24-0.45 hold shut and chew; 0.45-1 release into dust
    float open = q_easeOut(qm_win(t, 0.0, 0.14)) * (1.0 - q_easeIn(qm_win(t, 0.2, 0.24)));
    float chew = (q_hash(float2(floor(c.t * 12.0), 2.0)) - 0.5) * 2.0 * px * qm_bell(t, 0.31, 0.45) * (1.0 - Q_CALM);
    float gap = rad * 0.75 * open;
    float erode = qm_win(t, 0.5, 0.95);
    float2 p = c.p + float2(chew, 0.0);
    qb_gullet(R, p, rad * (0.25 + 0.4 * open) + 0.05, w * 0.7 * qm_win(t, 0.02, 0.15) * (1.0 - qm_win(t, 0.4, 0.55)), c.t, spd, P);
    // matter streams in while the jaws are open
    float sk = qm_win(t, 0.06, 0.14) * (1.0 - step(0.24, t));
    [branch] if (sk > 0.0 && Q_QUALITY >= 0.5)
    {
        float4 q = qb_inflow(c.p, 3.0, 18.0, 5.0 * qb_mo(), 0.8, c.t, c.seed + 2.0);
        float keep = step(q.z, 0.45) * smoothstep(c.scale * 2.0, c.scale * 1.0, r) * smoothstep(0.1, 0.4, r);
        float sd = length(float2(q.x * 0.3, q.y)) - 1.0 * px;
        qm_over(P, q.w > 0.5 ? R.h : R.b, w * sk * keep * qm_fill(sd));
    }
    qb_jaws(R, p, rad, gap, w * step(0.0, t) * (1.0 - step(0.98, t)), erode, P);
    // spray of dark red droplets on the snap
    float spr = qm_win(t, 0.23, 0.55);
    [branch] if (spr > 0.0 && spr < 1.0 && Q_QUALITY >= 0.5)
    {
        float th = qb_ang(c.p); float N = 16.0; float x = th / Q_TAU * N; float idx = floor(x);
        float hh = q_hash(float2(qb_wrap(idx, N), c.seed + 6.0));
        float ac = (idx + 0.5) / N * Q_TAU;
        float2 v0 = float2(cos(ac), sin(ac) - 0.6) * c.scale * (1.2 + hh);
        float2 dp = v0 * spr + float2(0.0, 2.5 * spr * spr) * c.scale;
        float dd = length(c.p - dp * float2(1.0, 1.0) - float2(0.0, 0.0)) - (1.0 + hh) * px;
        qm_over(P, float3(0.4, 0.03, 0.05), w * step(0.4, hh) * qm_fill(dd) * (1.0 - spr));
    }
    // a dark stain remains
    qm_shadeMap(P, w * qm_win(t, 0.4, 0.55) * (1.0 - qm_win(t, 0.8, 1.0)) * smoothstep(rad, rad * 0.3, length(c.p * float2(0.8, 1.5))) * 0.55, float3(0.2, 0.06, 0.05));
    // bronze dust as the jaws dissolve
    [branch] if (erode > 0.0 && Q_QUALITY >= 0.5)
    {
        float4 h; float2 o = qb_grid(c.p + float2(0.0, erode * 0.5), 0.3, c.seed, h);
        float keep = step(h.x, 0.35) * smoothstep(rad * 1.5, rad * 0.6, abs(r - rad));
        qm_over(P, float3(0.541, 0.416, 0.227), w * keep * (1.0 - erode) * qm_fill(length(o) - 0.9 * px));
    }
}
void qb_mawGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MAW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * inside; float px = q_px();
    [branch] if (k <= 0.0) return;
    // (round 2) the floor opens into ONE irregular gullet (off-centre, lumpy, ridged folds sliding inward, a ring of
    // uneven teeth) surrounded by bruised wet flesh that fades raggedly into the floor; no spiral, no dotted circle
    float n = qn_fbm(c.p * 0.18 + 0.3);
    float fl = smoothstep(0.25, 0.55, inside + (n - 0.5) * 0.6);
    qm_shadeMap(P, k * fl * 0.45, float3(0.2, 0.06, 0.06));
    qm_over(P, lerp(R.s, R.b, 0.3 + 0.3 * n), k * fl * 0.45);
    qm_over(P, lerp(R.b, R.h, 0.6), k * fl * smoothstep(0.72, 0.78, qn_tex(c.p * 0.15 + 0.2).r) * 0.4);   // wet glints
    qb_gulletMouth(R, c.p - float2(0.15, 0.1), c.scale * 0.95, k, c.t, spd, c.seed, P);
}
void qb_mawRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MAW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float r = length(c.p), th = qb_ang(c.p);
    float rb = max(r + d, 0.4);
    // a tooth band: a dark gum band with two staggered rows of ivory teeth (pointing in and out) that chomp
    float chomp = 0.7 + 0.3 * sin(c.t * 5.0 * spd);
    w *= qb_rimGaps(th, c.seed, c.t * spd);                                 // round 4: 3 real gaps, width 2:1
    float gum = abs(d - 0.15) - max(0.14 * qb_rimW(th, c.seed), 2.2 * px);
    qm_shadeMap(P, w * qm_fill(gum - 2.0 * px) * 0.65, float3(0.06, 0.02, 0.02));
    qm_over(P, lerp(R.s, R.b, 0.5 + 0.35 * qn_tex(float2(th * rb * 0.25, d * 0.5)).r), w * qm_fill(gum));
    qm_over(P, lerp(R.b, R.h, 0.4), w * q_strokeA(d - 0.15 + max(0.14, 2.2 * px), 0.6 * px) * 0.6);
    float2 lp = float2(th * rb, d - 0.29);
    qb_toothPaint(R, qb_toothRow(lp, 0.3, 0.24 * chomp, 0.85), w, P);
    float2 lo = float2(th * rb + 0.15, 0.02 - d);
    qb_toothPaint(R, qb_toothRow(lo, 0.3, 0.2 * chomp, 0.8), w, P);
}
void qb_mawTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MAW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px();
    float live = step(1e-4, along) * (1.0 - smoothstep(0.75, 1.0, along));
    // gashes: two rows of tooth marks along the path, pointing to its centre line
    float2 lp = float2(along * 12.0, 0.0);
    float gw = c.scale * 0.35;
    float sideD = abs(across) - gw;
    float td = qb_toothRow(float2(along * 10.0, -sideD), 0.32, 0.2, 0.7);
    qm_shadeMap(P, w * live * qm_fill(td) * 0.85, float3(0.2, 0.03, 0.04));
    qm_over(P, lerp(R.s, R.b, 0.4), w * live * qm_fill(td) * 0.7);
    qm_shadeMap(P, w * live * smoothstep(gw * 1.3, gw * 0.2, abs(across)) * 0.45, float3(0.2, 0.05, 0.05));
    // matter sucked toward the head
    float2 u = float2(along * 14.0 + c.t * 6.0 * spd, across / (0.15 + along) * 3.0);
    float2 g = floor(u); float2 h = q_hash2(g + c.seed);
    float2 o = (frac(u) - (0.3 + 0.4 * h)) * float2(0.4, 0.3);
    qm_over(P, h.y > 0.5 ? float3(0.4, 0.03, 0.05) : R.h, w * live * step(h.x, 0.35) * smoothstep(gw * 2.2, gw * 0.8, abs(across)) * qm_fill(length(float2(o.x * 0.3, o.y)) - 0.9 * px));
    // the head: jaws snapping every 0.5 s
    float sn = frac(c.t * 2.0 * spd);
    float open = qm_bell(sn, 0.0, 0.8);
    qb_gullet(R, qm_local(c), c.scale * 0.35 * (0.4 + 0.6 * open) + 0.03, w, c.t, spd, P);
    qb_jaws(R, qm_local(c), c.scale * 0.6, c.scale * 0.45 * open, w, 0.0, P);
}
void qb_mawPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_MAW, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float k = w * region; float r = length(c.p);
    // bits sucked inward fast, long streaks, red droplets and bronze shards
    float4 q = qb_inflow(c.p, 3.0, 18.0, 3.5 * spd, 0.6 * spd, c.t, c.seed);
    float keep = step(q.z, 0.4 * qb_more(c.variant)) * smoothstep(0.15, 0.5, r);
    float sd = length(float2(q.x * 0.28, q.y)) - 1.0 * px;
    qm_shadeMap(P, k * keep * qm_fill(sd - px) * 0.5, float3(0.1, 0.02, 0.02));
    float3 col = q.w > 0.66 ? float3(0.541, 0.416, 0.227) : (q.w > 0.33 ? float3(0.45, 0.04, 0.06) : R.h);
    qm_over(P, col, k * keep * qm_fill(sd));
    qb_gullet(R, c.p, c.scale * 0.22, k, c.t, spd, P);
}

// ================================================================================================ 23 GOLD
// a metal glint: a 1-2 px point with a short soft bloom (no star cross)
float qb_spark(float2 o) { float px = q_px(); return qm_fill(length(o) - 0.8 * px) + exp(-length(o) / (1.6 * px)) * 0.35; }
// a coin seen at spin phase ph: a thin ellipse (seen slightly from above) whose width follows |cos ph|: edge-on it is a
// 1.5 px bar, face-on a disc. Metallic two-tone (lit upper half, darker lower half), a dark edge, a bright lip on the
// lit side, a point glint when face-on. hole: square hole (cash coin) 0/1.
void qb_coin(QbR R, float2 o, float rad, float ph, float k, float hole, inout QmPaint P)
{
    [branch] if (k <= 0.0) return;
    float px = q_px();
    float cs = cos(ph);
    float ax = max(rad * abs(cs), 0.8 * px);
    float ry = rad * 0.8;
    float d = qm_sdEllipse(o, float2(ax, ry));
    float hd = q_sdBox(o * float2(rad / ax, 1.0), float2(rad * 0.25, rad * 0.25)) * (ax / rad);
    float f = qm_fill(d) * (1.0 - hole * qm_fill(hd) * step(0.4, abs(cs)));
    qm_shadeMap(P, k * qm_fill(d - 1.2 * px) * 0.6, R.s);
    float lit = saturate(0.5 - o.y / max(ry, 1e-4) * 0.8 + 0.3 * o.x / max(ax, 1e-4) * sign(cs));
    float3 face = lerp(lerp(R.s, R.b, 0.8), lerp(R.h, R.c, 0.25), lit * (0.5 + 0.5 * abs(cs)));
    face = abs(cs) < 0.3 ? lerp(R.b, R.h, 0.5) : face;
    qm_over(P, face, k * f);
    qm_over(P, lerp(R.h, R.c, 0.4), k * q_strokeA(d + 0.8 * px, 0.45 * px) * step(o.y, 0.0) * step(0.35, abs(cs)));
    qm_over(P, R.s, k * q_strokeA(d + 0.3 * px, 0.4 * px) * step(0.0, o.y) * 0.7);
    float g = smoothstep(0.88, 1.0, abs(cs));
    qm_emit(P, R.c, k * g * qb_spark(o - float2(-0.35 * ax, -0.4 * ry)) * 0.9);
}
// filigree: a mirrored double scroll (log spirals) in a cell; returns the distance
float qb_scroll(float2 p, float a, float b)
{
    float r = length(p) + 1e-4, th = qb_ang(p);
    float u = (log(r / a) / b - th) / Q_TAU;
    float f = abs(frac(u) - 0.5);
    float dd = (0.5 - f) * Q_TAU * b * r;
    return max(dd, max(r - a * 1.0, a * 0.12 - r));
}
float qb_filigree(float2 p, float cell)
{
    float2 q = float2((frac(p.x / cell) - 0.5) * cell, p.y);
    float sx = q.x >= 0.0 ? 1.0 : -1.0;
    float2 lp = float2(abs(q.x) - cell * 0.25, q.y * sx * (frac(p.x / cell / 2.0) > 0.5 ? 1.0 : -1.0));
    return qb_scroll(lp, cell * 0.24, 0.22);
}
// liquid metal: sharp reflection bands from a noise "normal" (two-tone bands, a bright streak, dark troughs), a bright
// meniscus just inside the edge (no dark outline), point glints sliding on the surface. e > 0 inside.
void qb_molten(QbR R, float2 p, float e, float k, float s, float spd, inout QmPaint P)
{
    [branch] if (k <= 0.0 || e < -0.1) return;
    float px = q_px();
    float f = qm_soft(-e, 1.2 * px);
    float n = qn_fbm(p * float2(0.035, 0.06) + float2(s * 0.01 * spd, -s * 0.006 * spd));
    float band = frac(n * 1.2 + p.y * 0.12 + e * 0.6);                    // broad smooth bands bending with the surface
    float3 col = lerp(lerp(R.s, R.b, 0.75), R.b, smoothstep(0.0, 0.12, band));
    col = lerp(col, R.h, smoothstep(0.35, 0.45, band));
    col = lerp(col, lerp(R.h, R.c, 0.6), smoothstep(0.52, 0.56, band) * smoothstep(0.64, 0.6, band));
    col = lerp(col, lerp(R.s, R.b, 0.6), smoothstep(0.66, 0.8, band));
    qm_shadeMap(P, k * f * 0.5, R.s);
    qm_over(P, col, k * f * 0.94);
    qm_over(P, lerp(R.h, R.c, 0.35), k * f * q_strokeA(e - 1.8 * px, 0.6 * px) * 0.7);
    float4 h; float2 o = qb_grid(p + float2(s * 0.1 * spd, 0.0), 0.5, 7.0, h);
    float tw = step(h.x, 0.15) * qm_bell(frac(s * 1.1 * qb_mo() + h.y), 0.0, 0.2);
    qm_emit(P, R.c, k * f * tw * qb_spark(o) * 0.9);
}
void qb_goldBody(QmCtx c, float dens, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GOLD, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px();
    // (round 2) molten metal: a rounded, slightly lumpy surface (no hard rectangle) with smooth reflection bands, and a
    // DRIP SKIRT on its lower side: teardrop drips of varied length hanging and slowly stretching, each with a meniscus
    float ed = (dens - 0.5) * 0.6;
    float lump = (qn_fbm(c.p * 0.22 + c.t * 0.015) - 0.5) * 0.22 - smoothstep(0.45, 0.75, qn_fbm(c.p * 0.5 + c.seed * 0.01)) * 0.4;   // round 4: melted bites, no slab
    float colx = floor(c.p.x / 0.32); float hc = q_hash(float2(colx, c.seed + 5.0));
    float xr = (frac(c.p.x / 0.32) - 0.5) * 0.32;
    float grow = 0.6 + 0.4 * frac(c.t * 0.15 * spd + hc);
    float drip = step(0.45, hc) * (0.05 + 0.25 * hc * grow) * saturate(1.0 - abs(xr) / (0.06 + 0.05 * hc));
    float lower = smoothstep(-0.2, 0.3, c.p.y - 0.5 * 0.0) * step(0.0, c.p.y);
    float e = ed + lump + drip * lower * smoothstep(-0.32, 0.0, ed) - 0.04;
    qb_molten(R, c.p, e, w, c.t, spd, P);
    qb_demonInk(P, c.variant, c.p, c.ts, w * qm_fill(-e) * 0.6);
}
void qb_goldImp(QmCtx c, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GOLD, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float t = c.age, px = q_px(); float r = length(c.p), th = qb_ang(c.p);
    // 0-0.2 filigree draws itself around the anchor; 0.7-1 it retracts
    float drawn = qm_win(t, 0.12, 0.32) * (1.0 - qm_win(t, 0.7, 1.0));
    float ang = frac((th + Q_PI * 0.5) / Q_TAU);
    float2 lp = float2(th * c.scale * 0.8, r - c.scale * 0.8);
    float fd = qb_filigree(lp, 0.5);
    float fk = w * step(ang, drawn) * step(0.001, drawn) * 0.55 * qb_rimGaps(th, c.seed + 2.0, 0.0);   // round 4: broken, no ring line
    qm_underStroke(P, fd, 0.75 * px, 0.5 * fk, R.s);
    qm_over(P, R.h, fk * qm_fill(fd - 0.75 * px));
    // 0.2-0.24 a coin burst; 0.24-0.7 coins arc and fall, spinning; 0.7-1 they melt into a pool
    float pool = qm_win(t, 0.6, 0.85) * (1.0 - qm_win(t, 0.9, 1.0));
    qb_molten(R, c.p, c.scale * 0.7 * pool - length((c.p - float2(0.0, c.scale * 0.55)) * float2(1.0, 2.2)), w * step(0.01, pool), c.t, spd, P);
    float tau = max(t - 0.04, 0.0) * 1.1;
    [branch] if (t > 0.04 && t < 0.85)
    {
        [loop] for (int i = 0; i < 12; i++)
        {
            float2 hi = q_hash2(float2(i * 2.7, c.seed + 1.0));
            float a = -Q_PI * 0.5 + (hi.x - 0.5) * 2.4;
            float2 v0 = float2(cos(a), sin(a)) * c.scale * (2.0 + 1.5 * hi.y);
            float2 cp = v0 * tau + float2(0.0, 5.5 * tau * tau) * c.scale;
            float2 o = c.p - cp;
            [branch] if (dot(o, o) < 0.25)
                qb_coin(R, o, (4.0 + 2.0 * hi.y) * px, c.t * (8.0 + 6.0 * hi.x) * qb_mo() + hi.y * 6.0, w * (1.0 - qm_win(t, 0.7, 0.85)), 0.0, P);
        }
    }
    // 0.04-0.3 a molten SPLASH: a crown of liquid gold thrown up and out (droplets on ballistic arcs, a short sheet)
    float sk = w * qm_win(t, 0.03, 0.06) * (1.0 - qm_win(t, 0.22, 0.34));
    [branch] if (sk > 0.0)
    {
        float tt = max(t - 0.035, 0.0) * 1.6;
        float sh = c.scale * (0.25 + 0.9 * q_easeOut(saturate(tt * 3.0)));
        float sheet = length((c.p - float2(0.0, c.scale * 0.15)) * float2(1.0, 2.0)) - sh;
        float crown = max(abs(sheet) - c.scale * 0.08 * (1.0 - saturate(tt * 2.5)), c.p.y - c.scale * 0.2);
        crown = max(crown, -(c.p.y + c.scale * (0.1 + 0.5 * qn_tex(float2(qb_ang(c.p) * 0.4, 0.3)).r) * (1.0 - saturate(tt * 2.0))));
        qb_molten(R, c.p, -crown, sk, c.t, spd, P);
        [loop] for (int j = 0; j < 7; j++)
        {
            float2 hj = q_hash2(float2(j * 3.3, c.seed + 9.0));
            float aj = -Q_PI * 0.5 + (hj.x - 0.5) * 2.8;
            float2 dp = c.p - (float2(cos(aj), sin(aj)) * c.scale * (1.6 + 1.2 * hj.y) * tt + float2(0.0, 4.0 * tt * tt) * c.scale);
            float dd = length(dp * float2(1.0, 0.75)) - (1.6 + 1.2 * hj.y) * px;
            qb_molten(R, c.p, -dd, sk, c.t, spd, P);
        }
    }
    // clink sparkles
    float4 h; float2 o2 = qb_grid(c.p, 0.6, c.seed + 4.0, h);
    float sp = step(h.x, 0.2) * qm_bell(frac(c.t * 2.0 + h.y), 0.0, 0.15) * qm_win(t, 0.08, 0.2) * (1.0 - qm_win(t, 0.8, 0.9)) * smoothstep(c.scale * 1.8, c.scale * 0.6, r);
    qm_emit(P, R.c, w * sp * qb_spark(o2) * 0.9);
}
void qb_goldGnd(QmCtx c, float inside, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GOLD, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float k = w * inside; float px = q_px();
    [branch] if (k <= 0.0) return;
    // (round 2) a molten POOL with a bright meniscus (irregular, off-centre) and COIN HEAPS of varied size around it:
    // coins piled in two layers (a heap mask from noise), radii 3-6 px, some face-on, some tilted, some edge-on
    float pe = length((c.p - float2(-0.3, 0.2)) * float2(1.0, 1.5)) - c.scale * 0.5 - (qn_fbm(c.p * 0.25 + c.t * 0.02) - 0.5) * 0.5;
    qm_shadeMap(P, k * qm_soft(pe - 3.0 * px, 3.0 * px) * 0.4, R.s);
    qb_molten(R, c.p, -pe, k, c.t, spd, P);
    float heap = smoothstep(0.52, 0.64, qn_fbm(c.p * 0.16 + c.seed * 0.1)) * step(2.0 * px, pe);
    [loop] for (int L = 0; L < 2; L++)
    {
        float cs = L == 0 ? 0.8 : 0.65;
        float4 h; float2 o = qb_grid(c.p + L * float2(0.21, 0.13), cs, c.seed + 2.0 + L * 7.0, h);
        float keep = step(h.x, heap * (L == 0 ? 0.95 : 0.8) + 0.03);
        float ph = h.z < 0.25 ? Q_PI * 0.5 - 0.15 : (h.z - 0.5) * 1.6;            // a quarter edge-on, the rest tilted
        ph += step(0.92, frac(c.t * 0.4 + h.y)) * (frac(c.t * 0.4 + h.y) - 0.92) * 40.0 * qb_mo() * 0.0;
        qb_coin(R, o, min((2.5 + 2.5 * h.w) * px, cs * 0.36), ph, k * keep * step(0.0, pe), step(0.85, h.y), P);
    }
    float4 hg; float2 og = qb_grid(c.p, 0.5, c.seed + 11.0, hg);
    qm_emit(P, R.c, k * heap * step(hg.x, 0.2) * qm_bell(frac(c.t * 0.9 * qb_mo() + hg.y), 0.0, 0.15) * qb_spark(og) * 0.8);
}
void qb_goldRim(QmCtx c, float d, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GOLD, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float r = length(c.p), th = qb_ang(c.p);
    float rb = max(r + d, 0.4);
    float gp = qb_rimGaps(th, c.seed, c.t * spd); float bw = qb_rimW(th, c.seed);
    w *= gp;                                                                 // round 4: 3 real gaps, width 2:1
    float2 lp = float2(th * rb, (d - 0.18 * bw) / bw);
    float fd = qb_filigree(lp, 0.55) * bw;
    qm_underStroke(P, fd, 0.75 * px, 0.55 * w, R.s);
    qm_over(P, R.h, w * qm_fill(fd - 0.75 * px));
    // two gilded fillets framing the scrolls (two-tone: lit upper, dark lower), a running glint sweeping along them
    qm_underStroke(P, d, 0.75 * px, 0.5 * w, R.s);
    qm_over(P, lerp(R.b, R.h, 0.7), w * qb_stroke(d, 0.9 * px));
    qm_underStroke(P, d - 0.36 * bw, 0.6 * px, 0.4 * w, R.s);
    qm_over(P, R.b, w * qb_stroke(d - 0.36 * bw, 0.75 * px) * 0.9);
    // molten drips (R4 minimal fix): only on the upper arc (within 1 rad of straight up, where inward = down the
    // screen), hanging straight down from the inner fillet; the arc is cut into 3 slots, each keeps a drip when its hash
    // clears 0.45 (the middle slot also when both others are empty), placed at a random point of its slot: 1-3 drips at
    // irregular spacing, never a regular radial row
    float u = (frac((th + 0.5 * Q_PI) / Q_TAU + 0.5) - 0.5) * Q_TAU;       // angle from straight up
    float si = clamp(floor((u + 1.0) * 1.5), 0.0, 2.0);
    float hd = q_hash(float2(si, c.seed + 4.0)), hj = q_hash(float2(si, c.seed + 5.3));
    float hA = q_hash(float2(0.0, c.seed + 4.0)), hC = q_hash(float2(2.0, c.seed + 4.0));
    float don = step(abs(u), 1.0) * max(step(0.45, hd), step(abs(si - 1.0), 0.5) * step(hA, 0.45) * step(hC, 0.45));
    float ac = -0.5 * Q_PI - 1.0 + (si + 0.5 + (hj - 0.5) * 0.6) / 1.5;
    float2 dq = c.p - float2(cos(ac), sin(ac)) * (rb - 0.36 * bw);           // from the drip's root on the inner fillet
    float dl = (0.15 + 0.35 * frac(hd * 7.3)) * (0.7 + 0.3 * sin(c.t * spd + hd * 9.0));
    float dd = max(abs(dq.x) - 1.6 * px * (1.0 - 0.6 * saturate(dq.y / dl)), max(-dq.y - 1.0 * px, dq.y - dl));
    qm_underStroke(P, dd, 0.5 * px, 0.4 * w * don, R.s);
    qm_over(P, lerp(R.b, R.h, 0.6), w * don * qm_fill(min(dd, length(float2(dq.x, dq.y - dl)) - 2.0 * px)));
    float gi = frac(c.t * 0.3 * spd);
    float gx = (frac(th / Q_TAU - gi + 0.5) - 0.5) * rb * Q_TAU;
    float sweep = exp(-abs(gx) / 0.35) * smoothstep(0.5, 0.0, abs(d - 0.18));
    qm_emit(P, lerp(R.h, R.c, 0.5), w * sweep * (qm_fill(fd - 0.75 * px) + qb_stroke(d, 0.9 * px)) * 0.9);
    qm_emit(P, R.c, w * qb_spark(float2(gx, d)) * 0.8);
}
void qb_goldTrail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GOLD, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px();
    float live = step(1e-4, along) * (1.0 - smoothstep(0.8, 1.0, along));
    // a molten ribbon narrowing behind the head, dripping
    float hw = c.scale * 0.32 * (1.0 - along) + 0.01;
    float drip = smoothstep(0.7, 0.95, qn_tex(float2(along * 4.0, 0.3)).g) * along * c.scale * 0.6;
    float e = (abs(across - drip * 0.5 * step(0.0, across)) - hw - drip * step(0.0, across)) ;
    qb_molten(R, c.p, lerp(-1.0, -e, live), w * live, c.t, spd, P);
    // coins tumbling behind
    float2 lp = qm_local(c);
    float4 h; float2 o = qb_grid(lp + float2(c.t * 1.2 * spd, -c.t * 0.0), 0.55, c.seed, h);
    float keep = step(h.x, 0.45) * smoothstep(c.scale * 1.3, 0.0, abs(across)) * live;
    qb_coin(R, o, (3.5 + 1.0 * h.w) * px, c.t * (7.0 + 5.0 * h.y) * qb_mo() + h.z * 6.0, w * keep, 0.0, P);
}
void qb_goldPart(QmCtx c, float region, float w, inout QmPaint P)
{
    QbR R = qb_ramp(QM_GOLD, c.variant); float spd = qb_spd(c.variant) * qb_mo();
    float px = q_px(); float k = w * region;
    float col = floor(c.p.x / 0.6); float hc = q_hash(float2(col, c.seed));
    float2 q = float2(c.p.x, c.p.y - c.t * spd * (0.5 + 0.4 * hc));
    float4 h; float2 o = qb_grid(q, 0.6, c.seed + 1.0, h);
    qb_coin(R, o, (3.5 + 1.5 * h.w) * px, c.t * (5.0 + 4.0 * h.y) * qb_mo() + h.z * 6.0, k * step(h.x, 0.4 * qb_more(c.variant)), step(0.75, h.z), P);
    float4 h2; float2 o2 = qb_grid(c.p, 0.45, c.seed + 9.0, h2);
    float g = step(h2.x, 0.1) * step(frac(c.t * 1.5 * qb_mo() + h2.y), 0.1);
    qm_emit(P, R.c, k * g * qb_spark(o2) * 0.9);
}

// ================================================================================================ dispatch (API)
bool qmB_color(int m, int v, float t, out float3 c)
{
    c = 0.0;
    bool ok = qb_index(m) >= 0;
    if (ok) c = qb_col(qb_ramp(m, v), t);
    return ok;
}
bool qmB_body(int m, QmCtx c, float dens, float w, inout QmPaint P)
{
    bool ok = qb_index(m) >= 0;
    [branch] if (ok && !(dens <= 0.0))
    {
        [branch] switch (m)
        {
            case QM_GRAVITY: if (QB_ON(QM_GRAVITY)) qb_gravBody(c, dens, w, P); break;
            case QM_VOID: if (QB_ON(QM_VOID)) qb_voidBody(c, dens, w, P); break;
            case QM_SPACE: if (QB_ON(QM_SPACE)) qb_spaceBody(c, dens, w, P); break;
            case QM_TIME: if (QB_ON(QM_TIME)) qb_timeBody(c, dens, w, P); break;
            case QM_SOUL: if (QB_ON(QM_SOUL)) qb_soulBody(c, dens, w, P); break;
            case QM_MIND: if (QB_ON(QM_MIND)) qb_mindBody(c, dens, w, P); break;
            case QM_LIGHT: if (QB_ON(QM_LIGHT)) qb_lightBody(c, dens, w, P); break;
            case QM_SHADOW: if (QB_ON(QM_SHADOW)) qb_shadowBody(c, dens, w, P); break;
            case QM_DISINT: if (QB_ON(QM_DISINT)) qb_disBody(c, dens, w, P); break;
            case QM_BONE: if (QB_ON(QM_BONE)) qb_boneBody(c, dens, w, P); break;
            case QM_SWARM: if (QB_ON(QM_SWARM)) qb_swarmBody(c, dens, w, P); break;
            case QM_MAW: if (QB_ON(QM_MAW)) qb_mawBody(c, dens, w, P); break;
            case QM_GOLD: if (QB_ON(QM_GOLD)) qb_goldBody(c, dens, w, P); break;
            default: break;
        }
    }
    return ok;
}
bool qmB_particles(int m, QmCtx c, float region, float w, inout QmPaint P)
{
    bool ok = qb_index(m) >= 0;
    [branch] if (ok && !(region <= 0.0))
    {
        [branch] switch (m)
        {
            case QM_GRAVITY: if (QB_ON(QM_GRAVITY)) qb_gravPart(c, region, w, P); break;
            case QM_VOID: if (QB_ON(QM_VOID)) qb_voidPart(c, region, w, P); break;
            case QM_SPACE: if (QB_ON(QM_SPACE)) qb_spacePart(c, region, w, P); break;
            case QM_TIME: if (QB_ON(QM_TIME)) qb_timePart(c, region, w, P); break;
            case QM_SOUL: if (QB_ON(QM_SOUL)) qb_soulPart(c, region, w, P); break;
            case QM_MIND: if (QB_ON(QM_MIND)) qb_mindPart(c, region, w, P); break;
            case QM_LIGHT: if (QB_ON(QM_LIGHT)) qb_lightPart(c, region, w, P); break;
            case QM_SHADOW: if (QB_ON(QM_SHADOW)) qb_shadowPart(c, region, w, P); break;
            case QM_DISINT: if (QB_ON(QM_DISINT)) qb_disPart(c, region, w, P); break;
            case QM_BONE: if (QB_ON(QM_BONE)) qb_bonePart(c, region, w, P); break;
            case QM_SWARM: if (QB_ON(QM_SWARM)) qb_swarmPart(c, region, w, P); break;
            case QM_MAW: if (QB_ON(QM_MAW)) qb_mawPart(c, region, w, P); break;
            case QM_GOLD: if (QB_ON(QM_GOLD)) qb_goldPart(c, region, w, P); break;
            default: break;
        }
    }
    return ok;
}
bool qmB_impact(int m, QmCtx c, float w, inout QmPaint P)
{
    bool ok = qb_index(m) >= 0;
    [branch] if (ok && !(length(c.p) > c.scale * 4.0 + 1.0))
    {
        [branch] switch (m)
        {
            case QM_GRAVITY: if (QB_ON(QM_GRAVITY)) qb_gravImp(c, w, P); break;
            case QM_VOID: if (QB_ON(QM_VOID)) qb_voidImp(c, w, P); break;
            case QM_SPACE: if (QB_ON(QM_SPACE)) qb_spaceImp(c, w, P); break;
            case QM_TIME: if (QB_ON(QM_TIME)) qb_timeImp(c, w, P); break;
            case QM_SOUL: if (QB_ON(QM_SOUL)) qb_soulImp(c, w, P); break;
            case QM_MIND: if (QB_ON(QM_MIND)) qb_mindImp(c, w, P); break;
            case QM_LIGHT: if (QB_ON(QM_LIGHT)) qb_lightImp(c, w, P); break;
            case QM_SHADOW: if (QB_ON(QM_SHADOW)) qb_shadowImp(c, w, P); break;
            case QM_DISINT: if (QB_ON(QM_DISINT)) qb_disImp(c, w, P); break;
            case QM_BONE: if (QB_ON(QM_BONE)) qb_boneImp(c, w, P); break;
            case QM_SWARM: if (QB_ON(QM_SWARM)) qb_swarmImp(c, w, P); break;
            case QM_MAW: if (QB_ON(QM_MAW)) qb_mawImp(c, w, P); break;
            case QM_GOLD: if (QB_ON(QM_GOLD)) qb_goldImp(c, w, P); break;
            default: break;
        }
    }
    return ok;
}
bool qmB_ground(int m, QmCtx c, float inside, float w, inout QmPaint P)
{
    bool ok = qb_index(m) >= 0;
    [branch] if (ok && !(inside <= 0.0))
    {
        [branch] switch (m)
        {
            case QM_GRAVITY: if (QB_ON(QM_GRAVITY)) qb_gravGnd(c, inside, w, P); break;
            case QM_VOID: if (QB_ON(QM_VOID)) qb_voidGnd(c, inside, w, P); break;
            case QM_SPACE: if (QB_ON(QM_SPACE)) qb_spaceGnd(c, inside, w, P); break;
            case QM_TIME: if (QB_ON(QM_TIME)) qb_timeGnd(c, inside, w, P); break;
            case QM_SOUL: if (QB_ON(QM_SOUL)) qb_soulGnd(c, inside, w, P); break;
            case QM_MIND: if (QB_ON(QM_MIND)) qb_mindGnd(c, inside, w, P); break;
            case QM_LIGHT: if (QB_ON(QM_LIGHT)) qb_lightGnd(c, inside, w, P); break;
            case QM_SHADOW: if (QB_ON(QM_SHADOW)) qb_shadowGnd(c, inside, w, P); break;
            case QM_DISINT: if (QB_ON(QM_DISINT)) qb_disGnd(c, inside, w, P); break;
            case QM_BONE: if (QB_ON(QM_BONE)) qb_boneGnd(c, inside, w, P); break;
            case QM_SWARM: if (QB_ON(QM_SWARM)) qb_swarmGnd(c, inside, w, P); break;
            case QM_MAW: if (QB_ON(QM_MAW)) qb_mawGnd(c, inside, w, P); break;
            case QM_GOLD: if (QB_ON(QM_GOLD)) qb_goldGnd(c, inside, w, P); break;
            default: break;
        }
    }
    return ok;
}
bool qmB_rim(int m, QmCtx c, float d, float w, inout QmPaint P)
{
    bool ok = qb_index(m) >= 0;
    [branch] if (ok && !(abs(d) > 1.6))
    {
        [branch] switch (m)
        {
            case QM_GRAVITY: if (QB_ON(QM_GRAVITY)) qb_gravRim(c, d, w, P); break;
            case QM_VOID: if (QB_ON(QM_VOID)) qb_voidRim(c, d, w, P); break;
            case QM_SPACE: if (QB_ON(QM_SPACE)) qb_spaceRim(c, d, w, P); break;
            case QM_TIME: if (QB_ON(QM_TIME)) qb_timeRim(c, d, w, P); break;
            case QM_SOUL: if (QB_ON(QM_SOUL)) qb_soulRim(c, d, w, P); break;
            case QM_MIND: if (QB_ON(QM_MIND)) qb_mindRim(c, d, w, P); break;
            case QM_LIGHT: if (QB_ON(QM_LIGHT)) qb_lightRim(c, d, w, P); break;
            case QM_SHADOW: if (QB_ON(QM_SHADOW)) qb_shadowRim(c, d, w, P); break;
            case QM_DISINT: if (QB_ON(QM_DISINT)) qb_disRim(c, d, w, P); break;
            case QM_BONE: if (QB_ON(QM_BONE)) qb_boneRim(c, d, w, P); break;
            case QM_SWARM: if (QB_ON(QM_SWARM)) qb_swarmRim(c, d, w, P); break;
            case QM_MAW: if (QB_ON(QM_MAW)) qb_mawRim(c, d, w, P); break;
            case QM_GOLD: if (QB_ON(QM_GOLD)) qb_goldRim(c, d, w, P); break;
            default: break;
        }
    }
    return ok;
}
bool qmB_trail(int m, QmCtx c, float along, float across, float w, inout QmPaint P)
{
    bool ok = qb_index(m) >= 0;
    [branch] if (ok)
    {
        [branch] switch (m)
        {
            case QM_GRAVITY: if (QB_ON(QM_GRAVITY)) qb_gravTrail(c, along, across, w, P); break;
            case QM_VOID: if (QB_ON(QM_VOID)) qb_voidTrail(c, along, across, w, P); break;
            case QM_SPACE: if (QB_ON(QM_SPACE)) qb_spaceTrail(c, along, across, w, P); break;
            case QM_TIME: if (QB_ON(QM_TIME)) qb_timeTrail(c, along, across, w, P); break;
            case QM_SOUL: if (QB_ON(QM_SOUL)) qb_soulTrail(c, along, across, w, P); break;
            case QM_MIND: if (QB_ON(QM_MIND)) qb_mindTrail(c, along, across, w, P); break;
            case QM_LIGHT: if (QB_ON(QM_LIGHT)) qb_lightTrail(c, along, across, w, P); break;
            case QM_SHADOW: if (QB_ON(QM_SHADOW)) qb_shadowTrail(c, along, across, w, P); break;
            case QM_DISINT: if (QB_ON(QM_DISINT)) qb_disTrail(c, along, across, w, P); break;
            case QM_BONE: if (QB_ON(QM_BONE)) qb_boneTrail(c, along, across, w, P); break;
            case QM_SWARM: if (QB_ON(QM_SWARM)) qb_swarmTrail(c, along, across, w, P); break;
            case QM_MAW: if (QB_ON(QM_MAW)) qb_mawTrail(c, along, across, w, P); break;
            case QM_GOLD: if (QB_ON(QM_GOLD)) qb_goldTrail(c, along, across, w, P); break;
            default: break;
        }
    }
    return ok;
}
bool qmB_refract(int m, QmCtx c, float dens, out float2 o)
{
    // dens > 0: a body (the shape field). dens < 0: an IMPACT context driven by c.age (proposed convention, MATTER_B.md
    // request 1; the gallery calls qm_refract for bodies only, so this branch is exercised by lab copies only).
    o = 0.0;
    bool ok = qb_index(m) >= 0;
    [branch] if (ok && !(dens == 0.0 || Q_CALM > 0.5 || Q_QUALITY < 0.5))
    {
        [branch] if (dens < 0.0)
        {
            if (m == QM_SPACE && QB_ON(QM_SPACE)) o = qb_spaceImpRefr(c);
            else if (m == QM_GRAVITY && QB_ON(QM_GRAVITY)) o = qb_gravLens(c.p, c.scale * 0.9, qm_win(c.age, 0.15, 0.3) * (1.0 - qm_win(c.age, 0.85, 0.95))) * smoothstep(c.scale, c.scale * 0.8, length(c.p));
            else if (m == QM_MIND && QB_ON(QM_MIND)) o = qb_mindWarp(c.p, c.scale * 1.4, c.t, 0.45, 1.0) * qm_bell(c.age, 0.1, 0.9);
            else if (m == QM_DISINT && QB_ON(QM_DISINT)) o = qb_disImpRefr(c);
            else if (m == QM_VOID && QB_ON(QM_VOID)) o = qb_voidImpRefr(c);
        }
        else if (m == QM_GRAVITY && QB_ON(QM_GRAVITY)) o = qb_gravRefr(c, dens);
        else if (m == QM_VOID && QB_ON(QM_VOID)) o = qb_voidRefr(c, dens);
        else if (m == QM_SPACE && QB_ON(QM_SPACE)) o = qb_spaceRefr(c, dens);
        else if (m == QM_MIND && QB_ON(QM_MIND)) o = qb_mindRefr(c, dens);
        else if (m == QM_DISINT && QB_ON(QM_DISINT)) o = qb_disRefr(c, dens);
        else if (m == QM_MAW && QB_ON(QM_MAW)) o = qb_mawRefr(c, dens);
    }
    return ok;
}
#endif
