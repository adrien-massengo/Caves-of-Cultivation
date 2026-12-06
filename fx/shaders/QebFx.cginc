// QEB Celestial Effects: shared foundation of every effect program (original work of this project).
//
// Each effect is one full-screen pass over the game's map image, played through the Qud Shader Library
// (external dependency). The library sets the first block of values; the QEB director sets the second block.
// Conventions:
//   vuv    screen position, 0..1, origin TOP-left (q_vuv(i.uv))
//   cell   continuous map-cell coordinates; integers sit on cell centres; (0,0) top-left cell, 80 x 25 cells
//   iso    isotropic space around a cell: one unit = one cell WIDTH on screen in both directions, so circles
//          are round. A cell is q_cellAspect() units tall (1.5 with 16x24 tiles).
// An effect must scale everything it adds by _Amt (the library's strength x fade envelope) and return alpha 1.
#ifndef QEBFX_INCLUDED
#define QEBFX_INCLUDED
#include "UnityCG.cginc"

// ---- set by the library on every pass
sampler2D _MainTex;
float4 _MainTex_TexelSize;   // 1/w, 1/h, w, h
float _Amt;                  // strength x fades
float _T;                    // seconds since the effect started
float _Prog;                 // 0..1 through a timed effect
float _Aspect;               // width / height
float4 _Focus;               // xy: anchor on screen (vuv)
float4 _Click;               // xy: anchor, z: seconds since the last (re)fire
float4 _Cells;               // 80, 25
float4 _Player;              // xy: the player's cell
float4 _CellMap;             // xy: vuv of cell (0,0)'s centre; zw: vuv step per cell

// ---- set by the QEB director on every effect
float4 _QA;                  // x: cultivation stage 0..5   y: power 0..1 (mastery / weapon tier)   z: seed   w: quality 0 low, 1 normal, 2 high
float4 _QB;                  // x: reduced motion 0/1       y: readability 0..1 (how strongly effects yield to tiles)   z: flash limit 0..1   w: spare
float4 _C1, _C2, _C3;        // palette: primary, secondary, accent (rgb; a = 1 when set)
float4 _QC;                  // x: element id (Q_EL_*)   y: shape / Domain primitive id   z: alignment 0 primary, 1 holy, 2 demonic   w: variant 0..1
float4 _QD;                  // xy: origin cell (the caster)   zw: aim cell (target, or origin + facing)
sampler2D _QMask;            // cell data of the effect's area, 80 x 25, bilinear, clamp (see q_mask)

#define RES (_MainTex_TexelSize.zw)
#define Q_PI 3.14159265
#define Q_TAU 6.28318531
#define Q_STAGE (_QA.x)
#define Q_POWER (_QA.y)
#define Q_SEED (_QA.z)
#define Q_QUALITY (_QA.w)
#define Q_CALM (_QB.x)
#define Q_ELEMENT (_QC.x)
#define Q_ALIGN (_QC.z)
#define Q_VARIANT (_QC.w)
// element ids (the ten damage elements of the catalog)
#define Q_EL_PHYSICAL 0.0
#define Q_EL_HEAT 1.0
#define Q_EL_COLD 2.0
#define Q_EL_ELECTRIC 3.0
#define Q_EL_ACID 4.0
#define Q_EL_POISON 5.0
#define Q_EL_MENTAL 6.0
#define Q_EL_SOUL 7.0
#define Q_EL_RADIANT 8.0
#define Q_EL_DISINTEGRATION 9.0

// ------------------------------------------------------------------------------------------------ coordinates
float2 q_vuv(float2 uv) { return float2(uv.x, 1.0 - uv.y); }
float4 q_map(float2 vuv) { vuv = saturate(vuv); return tex2D(_MainTex, float2(vuv.x, 1.0 - vuv.y)); }
float4 q_mapLod(float2 vuv) { vuv = saturate(vuv); return tex2Dlod(_MainTex, float4(vuv.x, 1.0 - vuv.y, 0, 0)); }
float2 q_cell(float2 vuv) { return (vuv - _CellMap.xy) / _CellMap.zw; }
float2 q_screen(float2 cell) { return _CellMap.xy + cell * _CellMap.zw; }
float q_cellAspect() { return (_CellMap.w / _CellMap.z) / _Aspect; }                  // cell height / width in pixels
float2 q_iso(float2 vuv, float2 centreCell) { float2 d = q_cell(vuv) - centreCell; return float2(d.x, d.y * q_cellAspect()); }
float2 q_isoToVuv(float2 iso, float2 centreCell) { return q_screen(centreCell + float2(iso.x, iso.y / q_cellAspect())); }
float q_px() { return 1.0 / (_CellMap.z * RES.x); }                                    // one screen pixel in iso units
// distance in cells the way the game measures a disc (Euclidean on cell indices): for cell-true edges
float q_cellDist(float2 vuv, float2 centreCell) { return length(q_cell(vuv) - centreCell); }
float2 q_rot(float2 p, float a) { float c = cos(a), s = sin(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }
float2 q_polar(float2 p) { return float2(length(p), atan2(p.y, p.x)); }
// ---- the cell mask: what the game really affects, so that an effect follows the true cells of a technique or Domain.
// Texel (x, y) is map cell (x, y); the director (and scripts/v052/fxmask.py in the lab) writes:
//   r  signed distance to the edge of the area, in iso units (cell widths), stored as 0.5 + d / 16, inside positive
//   g  pattern lines of the area (Main 1.0, Cross 0.75, Second 0.5; 0 elsewhere)
//   b  landmarks (Node 1.0, Safe 0.5; 0 elsewhere)
//   a  order 0..1 in which the area is reached from the origin (for fronts and sweeps)
// Sampled bilinearly, so r gives smooth, resolution-independent contours and g / b / a soft cell-sized blobs.
float4 q_mask(float2 vuv) { float2 c = q_cell(vuv); return tex2D(_QMask, float2((c.x + 0.5) / _Cells.x, 1.0 - (c.y + 0.5) / _Cells.y)); }
float4 q_maskCell(float2 cell) { cell = floor(cell + 0.5); return tex2Dlod(_QMask, float4((cell.x + 0.5) / _Cells.x, 1.0 - (cell.y + 0.5) / _Cells.y, 0, 0)); }   // the cell's own value
float q_maskDist(float4 m) { return (m.r - 0.5) * 16.0; }                             // iso units, > 0 inside the area
float q_maskInside(float4 m) { float d = q_maskDist(m); return saturate(0.5 + d / max(fwidth(d), 1e-4)); }
// The mask texture is clamped, so an area cut by the map border would run on through the screen margin: every effect
// that reads the mask ends at the map border with these.
float q_mapEdgeDist(float2 vuv) { float2 c = q_cell(vuv); float2 e = min(c + 0.5, _Cells.xy - 0.5 - c); return min(e.x, e.y * q_cellAspect()); }   // iso units, > 0 on the map
float q_areaDist(float4 m, float2 vuv) { return min(q_maskDist(m), q_mapEdgeDist(vuv)); }
// time that stops flowing in reduced-motion mode (use for drifting / pulsing, not for one-shot progress)
float q_time() { return lerp(_T, 0.0, Q_CALM); }

// ------------------------------------------------------------------------------------------------ noise
float q_hash(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
float2 q_hash2(float2 p) { float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973)); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.xx + p3.yz) * p3.zy); }
float q_hash1(float n) { return frac(sin(n * 127.1 + 311.7) * 43758.5453); }
float q_noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    return lerp(lerp(q_hash(i), q_hash(i + float2(1, 0)), u.x), lerp(q_hash(i + float2(0, 1)), q_hash(i + float2(1, 1)), u.x), u.y);
}
float q_fbm(float2 p)
{
    float v = 0.0, a = 0.5;
    [unroll] for (int i = 0; i < 5; i++) { v += a * q_noise(p); p = q_rot(p, 0.5) * 2.02 + 11.7; a *= 0.5; }
    return v;
}
float q_fbm3(float2 p)
{
    float v = 0.0, a = 0.5;
    [unroll] for (int i = 0; i < 3; i++) { v += a * q_noise(p); p = q_rot(p, 0.5) * 2.02 + 11.7; a *= 0.5; }
    return v;
}
// ridged noise: bright filaments (lightning, cracks, veins)
float q_ridge(float2 p)
{
    float v = 0.0, a = 0.5;
    [unroll] for (int i = 0; i < 4; i++) { float n = 1.0 - abs(q_noise(p) * 2.0 - 1.0); v += a * n * n; p = q_rot(p, 0.7) * 2.1 + 5.3; a *= 0.5; }
    return v;
}
// domain-warped fbm: smoke, flame bodies, nebulae
float q_warp(float2 p, float t)
{
    float2 q = float2(q_fbm3(p + float2(0.0, t * 0.6)), q_fbm3(p + float2(5.2, 1.3 - t * 0.4)));
    return q_fbm(p + 2.2 * q + float2(1.7 - t * 0.2, 9.2));
}
// cellular noise: x = distance to the nearest point, y = distance to the border, z = id of the nearest point
float3 q_voronoi(float2 p)
{
    float2 n = floor(p), f = frac(p);
    float2 mg = 0.0, mr = 0.0; float md = 8.0;
    [unroll] for (int j = -1; j <= 1; j++) [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 g = float2(i, j), o = q_hash2(n + g), r = g + o - f; float d = dot(r, r);
        if (d < md) { md = d; mr = r; mg = g; }
    }
    float mb = 8.0;
    [unroll] for (int j2 = -1; j2 <= 1; j2++) [unroll] for (int i2 = -1; i2 <= 1; i2++)
    {
        float2 g = mg + float2(i2, j2), o = q_hash2(n + g), r = g + o - f;
        if (dot(mr - r, mr - r) > 0.00001) mb = min(mb, dot(0.5 * (mr + r), normalize(r - mr)));
    }
    return float3(sqrt(md), mb, q_hash(n + mg));
}

// ------------------------------------------------------------------------------------------------ shapes (signed distances, iso units)
float q_sdCircle(float2 p, float r) { return length(p) - r; }
float q_sdRing(float2 p, float r, float w) { return abs(length(p) - r) - w; }
float q_sdSeg(float2 p, float2 a, float2 b) { float2 pa = p - a, ba = b - a; float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6)); return length(pa - ba * h); }
float q_sdBox(float2 p, float2 b) { float2 d = abs(p) - b; return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0); }
// regular polygon with n sides, circumradius r
float q_sdNgon(float2 p, float r, float n)
{
    float an = Q_PI / n, a = atan2(p.x, p.y);
    a = fmod(a + Q_TAU * 4.0 + an, 2.0 * an) - an;
    return length(p) * cos(a) - r * cos(an);
}
// star polygon {n/m}: the outline made of the n chords joining every m-th vertex (pentagram: n 5, m 2)
float q_sdStarLines(float2 p, float r, float n, float m)
{
    float d = 1e5;
    [loop] for (int i = 0; i < 12; i++)
    {
        if (i >= n) break;
        float a0 = Q_TAU * i / n - Q_PI * 0.5, a1 = Q_TAU * (i + m) / n - Q_PI * 0.5;
        d = min(d, q_sdSeg(p, r * float2(cos(a0), sin(a0)), r * float2(cos(a1), sin(a1))));
    }
    return d;
}
// arc of a circle of radius r centred on angle a0, half-width da (radians)
float q_sdArc(float2 p, float r, float a0, float da)
{
    float a = atan2(p.y, p.x) - a0; a = atan2(sin(a), cos(a));
    float ca = clamp(a, -da, da) + a0;
    return length(p - r * float2(cos(ca), sin(ca)));
}
// anti-aliased coverage of a signed distance (inside = 1), and of a stroke of half-width w around distance 0
float q_fill(float d) { float w = max(fwidth(d), 1e-5); return saturate(0.5 - d / w); }
float q_stroke(float d, float w) { float aa = max(fwidth(d), 1e-5); return saturate(0.5 - (abs(d) - w) / aa); }
// soft light falling off from a shape: 1 on the shape, about 0.5 at distance w
// Analytic anti-aliasing for distances measured in iso units (gradient length 1): no screen derivatives. Prefer these:
// in the game window derivative-based edges of very small shapes and at seams came out differently from the lab
// (docs/post_v051_training_and_shader/NATIVE_SHADER_PROOF.md).
float q_fillA(float d) { return saturate(0.5 - d / q_px()); }
float q_strokeA(float d, float w) { return saturate(0.5 - (abs(d) - w) / q_px()); }
float q_glow(float d, float w) { return w / (max(d, 0.0) + w); }
float q_glow2(float d, float w) { float g = w / (max(d, 0.0) + w); return g * g; }

// ------------------------------------------------------------------------------------------------ glyphs
// A procedural seal character in the unit box (-1..1): strokes joining points of a 3 x 3 lattice, chosen by id.
// Returns the distance to the nearest stroke. Different ids give different characters; the same id is stable.
float q_rune(float2 p, float id)
{
    float d = 1e5;
    [unroll] for (int i = 0; i < 5; i++)
    {
        float h = q_hash(float2(id * 7.31 + i * 3.17, id * 1.93 - i * 5.71));
        float k = q_hash(float2(id * 2.71 - i * 1.37, id * 9.13 + i * 2.23));
        float2 a = float2(floor(h * 3.0), floor(frac(h * 3.0) * 3.0)) - 1.0;
        float2 b = float2(floor(k * 3.0), floor(frac(k * 3.0) * 3.0)) - 1.0;
        d = min(d, q_sdSeg(p, a * 0.72, b * 0.72));      // a == b gives a dot, which reads as a seal point
    }
    // a frame stroke on some characters makes the set read as one script
    float fr = q_hash(float2(id, 4.4));
    if (fr > 0.6) d = min(d, abs(q_sdBox(p, float2(0.86, 0.86))));
    return d;
}
// n characters set around a circle of radius r; size = character half-height. Returns stroke distance in iso units.
float q_runeRing(float2 p, float r, float n, float size, float spin, float seed)
{
    float2 pl = q_polar(p);
    float a = pl.y + spin; float seg = Q_TAU / n;
    float idx = floor(a / seg);
    float la = a - (idx + 0.5) * seg;
    float2 lp = float2(la * r, pl.x - r) / size;         // x along the ring, y outward
    float id = fmod(idx + 64.0 * n, n) + seed * 17.0;
    if (abs(lp.x) > 1.2 || abs(lp.y) > 1.2) return 1e5;
    return q_rune(lp, id) * size;
}

// ------------------------------------------------------------------------------------------------ colour
float q_luma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }
float3 q_pal(float t, float3 a, float3 b, float3 c, float3 d) { return a + b * cos(Q_TAU * (c * t + d)); }
float3 q_hue(float3 c, float a) { float3 k = 0.57735; float ca = cos(a); return c * ca + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - ca); }
// black-body style ramp 0..1: ember red -> orange -> white-gold -> blue-white
float3 q_heat(float t)
{
    t = saturate(t);
    float3 c = float3(1.0, 0.0, 0.0) * smoothstep(0.0, 0.35, t);
    c += float3(0.0, 0.62, 0.0) * smoothstep(0.2, 0.7, t);
    c += float3(0.0, 0.25, 0.85) * smoothstep(0.6, 1.0, t);
    return c * (0.35 + 0.65 * t);
}
// three-stop gradient through the effect palette: 0 = secondary (deep), 0.5 = primary, 1 = accent (hot core)
float3 q_ramp(float t) { t = saturate(t); return t < 0.5 ? lerp(_C2.rgb, _C1.rgb, t * 2.0) : lerp(_C1.rgb, _C3.rgb, t * 2.0 - 1.0); }

// ------------------------------------------------------------------------------------------------ composition
// How much of the map at this pixel is foreground art (creatures, walls, items) rather than dark ground.
float q_ink(float3 mapCol) { return smoothstep(0.16, 0.55, max(mapCol.r, max(mapCol.g, mapCol.b))); }
// Light added to the map without clipping: bright values roll off towards white instead of saturating.
float3 q_addLight(float3 base, float3 light) { return 1.0 - (1.0 - saturate(base)) * exp(-max(light, 0.0)); }
// Light that sits BEHIND the tile art: ground takes all of it, foreground art only a part, so creatures, walls and
// items stay readable. keep = 0 behaves like q_addLight; _QB.y raises the protection globally.
float3 q_groundLight(float3 base, float3 light, float keep)
{
    float k = saturate(keep + _QB.y * 0.5) * q_ink(base);
    return q_addLight(base, light * (1.0 - 0.85 * k));
}
// Darken / tint the map (shadow, void, night) while leaving a floor of visibility for foreground art.
float3 q_shade(float3 base, float3 tint, float amount)
{
    float k = q_ink(base) * (0.45 + 0.5 * _QB.y);
    return lerp(base, base * tint, saturate(amount) * (1.0 - k));
}
// Screen-wide flashes are limited by the flash setting (photosensitivity): returns the allowed strength.
float q_flash(float x) { return min(x, lerp(1.0, 0.25, _QB.z)); }
// 0..1 ease curves for one-shot choreography
float q_easeOut(float x) { x = saturate(x); return 1.0 - (1.0 - x) * (1.0 - x) * (1.0 - x); }
float q_easeIn(float x) { x = saturate(x); return x * x * x; }
float q_easeInOut(float x) { x = saturate(x); return x * x * (3.0 - 2.0 * x); }
float q_pulse(float x, float a, float b, float c, float d) { return smoothstep(a, b, x) * (1.0 - smoothstep(c, d, x)); }
// stage scaling: 0 at stage 0, 1 at stage 5
float q_grand() { return saturate(Q_STAGE / 5.0); }
#endif
