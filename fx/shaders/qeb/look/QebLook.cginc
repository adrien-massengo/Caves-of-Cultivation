// QEB v0.5.3 "look" foundation: composition, noise, timelines and sizes shared by every family (original work of this
// project). Include after ../../QebFx.cginc. Binding rules: docs/v053_elemental_animation/ART_TECH_CONTRACT.md.
//
// Why this file exists: v0.5.2 composed nearly everything as light through q_addLight, whose per-channel roll-off
// 1 - (1 - b) * exp(-L) pushes any strong light of any hue towards white. v0.5.3 PAINTS MATTER:
//   1. occlusion  (smoke, ash, void darkness)           -> qm_shadeMap   darkens the map, protects tile art
//   2. body       (flame body, water, stone, slime)     -> qm_over       premultiplied alpha-over of the matter colour
//   3. emission   (glow, hot cores, sparks, rims)       -> qm_glow       added light, compressed by the MAX channel
//                                                                         (hue and saturation are kept)
//   4. refraction (heat shimmer, lensing, water)        -> qm_warp       offset at which the map itself is sampled
// A family builds one QmPaint per pixel and resolves it once with qm_resolve().
#ifndef QEB_LOOK_INCLUDED
#define QEB_LOOK_INCLUDED

// ---- compile architecture (ART_TECH_CONTRACT section 7a). fxc cannot compile the whole matter library at several call
// sites in usable time, so every SHIPPED family shader is generated per matter1 by scripts/v053/gen_variants.py:
//    QEB_ONLY_MATTER  n > 0  variant "<Shader>/<matter>": matter1 is the compile-time constant n (every matter component
//                            folds to that one matter); any OTHER matter (matter2, a family's extra matter) is drawn by the
//                            table-driven accent (qm_accent* in QebMatter.cginc)
//                     -1     base shader "<Shader>": accents only (the fallback the director plays when no variant exists)
//                      0     default, lab galleries only: every matter, dynamic dispatch (impractical with many call sites)
#ifndef QEB_ONLY_MATTER
#define QEB_ONLY_MATTER 0
#endif
// NOTE: fxc's preprocessor evaluates "-1 > 0" as TRUE (unsigned arithmetic, observed 2026-12-05): test modes ONLY through
// these flags, never with a signed comparison of QEB_ONLY_MATTER.
#if QEB_ONLY_MATTER == 0
#define QEB_MODE_FULL 1
#elif QEB_ONLY_MATTER >= 1 && QEB_ONLY_MATTER <= 25
#define QEB_MODE_VARIANT 1
#else
#define QEB_MODE_BASE 1
#endif

// ---- v0.5.3 contract values (set by the director on every own effect)
float4 _QR;            // x matter1 (0 = from element), y matter2 (0 none), z motion (0 = from shape), w palette variant 1
float4 _QO;            // x palette variant 2, y motif, z importance 0..1, w weight of matter2
sampler2D _QNoise;     // 256x256 RGBA tileable, repeat + bilinear: r fbm, g ridged, ba curl flow (0.5 = 0)

// matter ids (ART_TECH_CONTRACT section 4.1)
#define QM_FIRE 1
#define QM_ICE 2
#define QM_WATER 3
#define QM_WIND 4
#define QM_EARTH 5
#define QM_LIGHTNING 6
#define QM_GRAVITY 7
#define QM_VOID 8
#define QM_SPACE 9
#define QM_TIME 10
#define QM_SOUL 11
#define QM_POISON 12
#define QM_ACID 13
#define QM_MIND 14
#define QM_LIGHT 15
#define QM_SHADOW 16
#define QM_NATURE 17
#define QM_DISINT 18
#define QM_BONE 19
#define QM_GEL 20
#define QM_SWARM 21
#define QM_MAW 22
#define QM_GOLD 23
#define QM_FORCE 24
#define QM_CRYSTAL 25
#define QM_COUNT 26
// palette variants (section 4.2)
#define QV_NATURAL 0
#define QV_GOLDEN 1
#define QV_HOT 2
#define QV_AZURE 3
#define QV_DEMONIC 4
#define QV_HOLY 5
#define QV_JADE 6
#define QV_ABYSS 7
// motion ids (section 5)
#define QMO_BURST 1
#define QMO_PROJECTILE 2
#define QMO_LOB 3
#define QMO_BEAM 4
#define QMO_CONE 5
#define QMO_DISC 6
#define QMO_NOVA 7
#define QMO_LINK 8
#define QMO_PATTERN 9
#define QMO_SLASH 10
#define QMO_CLAW 11
#define QMO_BITE 12
#define QMO_BLUNT 13
#define QMO_SHOCKWAVE 14
#define QMO_ERUPTION 15
#define QMO_IMPLOSION 16
#define QMO_VORTEX 17
#define QMO_DESCEND 18
#define QMO_RAIN 19
#define QMO_FRONT 20
#define QMO_CHAIN 21
#define QMO_ORBIT 22

// ------------------------------------------------------------------------------------------------ identity
// matter of the damage element when the recipe gives none (section 3)
int qm_elementMatter(float element)
{
    int e = (int)floor(element + 0.5);
    if (e == 1) return QM_FIRE;
    if (e == 2) return QM_ICE;
    if (e == 3) return QM_LIGHTNING;
    if (e == 4) return QM_ACID;
    if (e == 5) return QM_POISON;
    if (e == 6) return QM_MIND;
    if (e == 7) return QM_SOUL;
    if (e == 8) return QM_LIGHT;
    if (e == 9) return QM_DISINT;
    return QM_FORCE;
}
#if defined(QEB_MODE_VARIANT)
int qm_matter1() { return QEB_ONLY_MATTER; }   // per-matter variant: the director chose this shader for this matter
#else
int qm_matter1() { int m = (int)floor(_QR.x + 0.5); return (m <= 0 || m >= QM_COUNT) ? qm_elementMatter(Q_ELEMENT) : m; }
#endif
int qm_matter2() { int m = (int)floor(_QR.y + 0.5); return (m <= 0 || m >= QM_COUNT) ? 0 : m; }
int qm_variant1()
{
    int v = (int)floor(_QR.w + 0.5);
    // an unset variant follows the alignment, so that Holy / Demonic recolour the matter instead of bleaching it
    if (v <= 0) v = Q_ALIGN > 1.5 ? QV_DEMONIC : (Q_ALIGN > 0.5 ? QV_HOLY : QV_NATURAL);
    return clamp(v, 0, 7);
}
int qm_variant2() { int v = (int)floor(_QO.x + 0.5); if (v <= 0) v = qm_variant1(); return clamp(v, 0, 7); }
int qm_motif() { return (int)floor(_QO.y + 0.5); }
float qm_importance() { return saturate(_QO.z); }
float qm_weight2() { return qm_matter2() > 0 ? (_QO.w > 0.0 ? saturate(_QO.w) : 0.5) : 0.0; }
float qm_holy() { return step(0.5, Q_ALIGN) * step(Q_ALIGN, 1.5); }
float qm_demon() { return step(1.5, Q_ALIGN); }

// ------------------------------------------------------------------------------------------------ noise
// p in "noise tiles" (one tile = 256 texels). Two decorrelated lookups hide the tiling. Falls back gracefully: an
// unbound texture reads mid-grey, which flattens detail but breaks nothing.
float4 qn_tex(float2 p) { return tex2Dlod(_QNoise, float4(p, 0, 0)); }
float qn_fbm(float2 p) { return qn_tex(p).r * 0.62 + qn_tex(q_rot(p, 1.1) * 1.93 + 0.37).r * 0.38; }
float qn_ridge(float2 p) { return qn_tex(p).g * 0.6 + qn_tex(q_rot(p, -0.7) * 2.07 + 0.61).g * 0.4; }
float2 qn_flow(float2 p) { return qn_tex(p).ba * 2.0 - 1.0; }
// domain-warped value: flowing smoke / flame bodies / liquids, t in seconds (scroll speed is the caller's)
float qn_warp(float2 p, float2 scroll, float amount)
{
    float2 w = qn_flow(p * 0.5 + scroll * 0.37);
    return qn_fbm(p + w * amount + scroll);
}
// procedural alternatives from QebFx.cginc stay available (q_fbm, q_ridge, q_voronoi) for small areas

// ------------------------------------------------------------------------------------------------ sizes
// widths in iso units that never fall below 1.5 screen pixels (readable at 1280x720)
float qm_w(float wIso) { return max(wIso, 1.5 * q_px()); }
float qm_fill(float d) { return q_fillA(d); }
float qm_stroke(float d, float wIso) { return q_strokeA(d, qm_w(wIso)); }
// soft blob coverage: 1 inside, falls to 0 over `soft` iso units
float qm_soft(float d, float soft) { return saturate(0.5 - d / max(soft, q_px())); }

// ------------------------------------------------------------------------------------------------ timeline
// fraction of a window [a, b] reached at t (0 before, 1 after)
float qm_win(float t, float a, float b) { return saturate((t - a) / max(b - a, 1e-4)); }
// anticipation: rises slowly then snaps (energy gathering)
float qm_gather(float x) { x = saturate(x); return x * x * (1.5 - 0.5 * x); }
// release / travel with acceleration
float qm_accel(float x) { x = saturate(x); return x * x; }
// impact: a sharp attack and an exponential decay; peak at t = a, k = decay per second-fraction
float qm_impact(float t, float a, float k) { return t < a ? 0.0 : exp(-(t - a) * k); }
// dissipation: 1 until a, then eases to 0 at b
float qm_fade(float t, float a, float b) { return 1.0 - q_easeInOut(qm_win(t, a, b)); }
// 0 -> 1 -> 0 over [a, b] with a soft top
float qm_bell(float t, float a, float b) { float x = qm_win(t, a, b); return sin(x * Q_PI); }
// stepped ("on twos") time for SHAPE seeds and noise phase, so procedural matter reads as painted animation;
// positions and fades stay smooth. 12 Hz by default. In reduced motion it freezes like q_time().
float qm_stepTime(float t, float hz) { return floor(t * hz) / hz; }
float qm_stepT() { return qm_stepTime(q_time(), 12.0); }
// time that keeps flowing for one-shot choreography but freezes drift in reduced motion
float qm_drift() { return q_time(); }

// fake hit-stop: time that freezes for n frames (at 30 fps) after t0, then continues (shape positions only)
float qm_hold(float t, float t0, float n) { float h = n / 30.0; return t < t0 ? t : (t < t0 + h ? t0 : t - h); }

// ------------------------------------------------------------------------------------------------ extra shapes (iso units)
float qm_smin(float a, float b, float k) { float h = saturate(0.5 + 0.5 * (b - a) / k); return lerp(b, a, h) - k * h * (1.0 - h); }
float qm_smax(float a, float b, float k) { return -qm_smin(-a, -b, k); }
// ellipse with half-axes ab (approximation good enough for soft matter)
float qm_sdEllipse(float2 p, float2 ab) { float k0 = length(p / ab); float k1 = length(p / (ab * ab)); return k0 * (k0 - 1.0) / max(k1, 1e-5); }
// isosceles triangle pointing along +x: base half-width w at x = 0, tip at x = h (exact signed distance)
float qm_sdTriangle(float2 p, float w, float h)
{
    float2 q = float2(w, h);
    p = float2(abs(p.y), h - p.x);                   // tip at the origin, base at y' = h
    float2 a = p - q * saturate(dot(p, q) / dot(q, q));
    float2 b = p - q * float2(saturate(p.x / q.x), 1.0);
    float s = -sign(q.y);
    float2 d = min(float2(dot(a, a), s * (p.x * q.y - p.y * q.x)), float2(dot(b, b), s * (p.y - q.y)));
    return -sqrt(d.x) * sign(d.y);
}
// vesica (lens / leaf / eye) along x: half-length a, half-width w (exact signed distance)
float qm_sdVesica(float2 p, float a, float w)
{
    float r = (a * a + w * w) / (2.0 * w), d = r - w;
    p = abs(float2(p.y, p.x));                       // vertical form of the classic construction
    return ((p.y - a) * d > p.x * a) ? length(p - float2(0.0, a)) : length(p - float2(-d, 0.0)) - r;
}
// rhombus with half-diagonals b
float qm_sdRhombus(float2 p, float2 b) { p = abs(p); float2 n = normalize(float2(b.y, b.x)); return dot(p - float2(b.x, 0.0), n); }
// polar bands: ticks around a circle (n ticks, half-length len radially, half-width w), returns distance
float qm_ticks(float2 p, float r, float n, float len, float w, float spin)
{
    float2 pl = q_polar(p); float seg = Q_TAU / n;
    float a = pl.y + spin; float la = (frac(a / seg + 0.5) - 0.5) * seg;
    float2 lp = float2(la * pl.x, pl.x - r);
    return q_sdBox(lp, float2(w, len));
}
// dashed ring: n dashes with duty 0..1
float qm_dashRing(float2 p, float r, float w, float n, float duty, float spin)
{
    float2 pl = q_polar(p); float a = (pl.y + spin) / Q_TAU * n;
    float gap = abs(frac(a) - 0.5) * 2.0;           // 0 middle of a dash
    float along = (gap - duty) * Q_PI * r / n;      // > 0 outside a dash
    return max(abs(pl.x - r) - w, along);
}

// ------------------------------------------------------------------------------------------------ colour
float qm_max3(float3 c) { return max(c.r, max(c.g, c.b)); }
float qm_sat(float3 c) { float m = qm_max3(c); return m <= 1e-5 ? 0.0 : (m - min(c.r, min(c.g, c.b))) / m; }
// four-stop ramp: 0 shadow, 0.4 body, 0.75 bright, 1 core
float3 qm_ramp4(float t, float3 s, float3 b, float3 h, float3 c)
{
    t = saturate(t);
    float3 x = lerp(s, b, saturate(t / 0.4));
    x = lerp(x, h, saturate((t - 0.4) / 0.35));
    return lerp(x, c, saturate((t - 0.75) / 0.25));
}
// hue-preserving compression: values above `knee` (max channel) are scaled down together, never towards white
float3 qm_compress(float3 c, float knee)
{
    c = max(c, 0.0);
    float m = qm_max3(c);
    float r = 1.0 - knee;
    float mm = knee + r * (1.0 - exp(-max(m - knee, 0.0) / r));
    return m > knee ? c * (mm / m) : c;
}

// ------------------------------------------------------------------------------------------------ the paint stack
struct QmPaint
{
    float  shade;      // 0..1 darkening of the map under the effect (occlusion)
    float3 shadeTint;  // multiplier of the fully darkened map (dark, tinted: 0.18 keeps 18 % of the map)
    float3 body;       // premultiplied body colour (already multiplied by its coverage)
    float  cover;      // body coverage 0..1
    float3 glow;       // added light (linear sum; compressed at resolve)
    float  glowAir;    // 0: glow sits behind tile art (ground light), 1: in the air over the art
    // deferred accent particles (contract 7a; QebMatter.cginc): the strongest request of the pixel, drawn ONCE when the
    // paint is resolved (fxc compile time grows superlinearly with inlined particle loops)
    float4 accA;       // x region 0..1, y matter, z motion (-1 = the matter's own), w weight
    float4 accB;       // xy iso position in the requester's frame, z its time, w its seed
    float3 accC;       // x energy, y palette variant, z scale
};
QmPaint qm_zero() { QmPaint p; p.shade = 0.0; p.shadeTint = float3(0.18, 0.14, 0.22); p.body = 0.0; p.cover = 0.0; p.glow = 0.0; p.glowAir = 0.5; p.accA = 0.0; p.accB = 0.0; p.accC = 0.0; return p; }
// a layer of matter laid OVER what was painted before (back-to-front)
void qm_over(inout QmPaint p, float3 col, float a) { a = saturate(a); p.body = col * a + p.body * (1.0 - a); p.cover = a + p.cover * (1.0 - a); }
// a layer slipped UNDER what was painted before (for back layers added late)
void qm_under(inout QmPaint p, float3 col, float a) { a = saturate(a) * (1.0 - p.cover); p.body += col * a; p.cover += a; }
void qm_shadeMap(inout QmPaint p, float a, float3 tint) { a = saturate(a); p.shadeTint = lerp(p.shadeTint, tint, a / max(p.shade + a, 1e-4)); p.shade = 1.0 - (1.0 - p.shade) * (1.0 - a); }
void qm_glow(inout QmPaint p, float3 light) { p.glow += max(light, 0.0); }
// emission of a coloured light with intensity k; its colour stays saturated however strong it is
void qm_emit(inout QmPaint p, float3 col, float k) { p.glow += max(col, 0.0) * max(k, 0.0); }
// dark under-stroke: before a bright stroke / bolt / blade, darken a slightly wider band under it (alpha 0.35-0.6)
// so that the bright shape reads against any ground (ART_TECH_CONTRACT 2.9). d = distance to the stroke's centre line.
void qm_underStroke(inout QmPaint p, float d, float halfWidth, float alpha, float3 tint)
{
    float w = qm_w(halfWidth) + 1.5 * q_px();
    qm_shadeMap(p, saturate(0.5 - (abs(d) - w) / q_px()) * alpha, tint);
}
float qm_drawn(QmPaint p) { return max(max(p.shade, p.cover), qm_max3(p.glow)); }

// Resolve against the map once. env = saturate(_Amt) x the family's own envelope.
// Order: occlusion, body, emission with hue-preserving compression. Tile art (q_ink) keeps part of its contrast:
// readability _QB.y and `keep` (0..1, per family) decide how much. Returns `base` untouched when nothing is drawn.
float3 qm_resolve(float3 base, QmPaint p, float env, float keep)
{
    float3 c = base;
    [branch] if (qm_drawn(p) * env >= 1e-4)
    {
        float ink = q_ink(base) * saturate(keep + _QB.y * 0.5);
        // occlusion: multiply towards the tint; tile art keeps a floor of visibility
        c = lerp(c, c * p.shadeTint, saturate(p.shade * env) * (1.0 - 0.55 * ink));
        // body: premultiplied over
        float a = saturate(p.cover * env) * (1.0 - 0.45 * ink);
        float3 bodyCol = p.body / max(p.cover, 1e-4);
        c = lerp(c, bodyCol, a);
        // emission: added, then compressed by the max channel (no drift to white)
        float3 g = p.glow * env * (1.0 - 0.6 * ink * (1.0 - p.glowAir));
        c = qm_compress(c + g, 0.78);
    }
    return c;
}

// ------------------------------------------------------------------------------------------------ area grading
// local impact flood: re-tint the map's own luminance towards a hue inside `mask` (the attack's silhouette is drawn
// on top by the caller). Under the flash limiter a flood becomes darkening only (ART_TECH_CONTRACT 2.11).
float3 qm_flood(float3 base, float3 hue, float mask)
{
    float l = q_luma(base);
    float3 tinted = hue * (0.25 + 1.1 * l);
    float3 dark = base * 0.35;
    return lerp(base, lerp(tinted, dark, step(0.5, _QB.z)), saturate(mask));
}
// re-grade the map inside an area: its luminance mapped through a ramp (shadow, body, bright) of the matter
float3 qm_grade(float3 base, float3 s, float3 b, float3 h, float mask)
{
    float l = saturate(q_luma(base) * 1.6);
    float3 g = l < 0.5 ? lerp(s, b, l * 2.0) : lerp(b, h, l * 2.0 - 1.0);
    return lerp(base, g, saturate(mask));
}

// ------------------------------------------------------------------------------------------------ refraction
// Offset (in vuv) at which a family samples the map to refract / lens / shimmer it. `iso` is an offset in iso units.
// Off in reduced motion and at quality 0.
float2 qm_warpVuv(float2 iso)
{
    float on = (1.0 - Q_CALM) * step(0.5, Q_QUALITY);
    return float2(iso.x, iso.y / q_cellAspect()) * _CellMap.zw * on;
}
// contract names (ART_TECH_CONTRACT 2.1 / 7) -> implemented names
#define qm_occlude qm_shadeMap
#define qm_refractVuv qm_warpVuv
#endif
