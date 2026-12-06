// QEB v0.5.3 matter library: the API every family calls (original work of this project). Include after
// ../../QebFx.cginc and QebLook.cginc. Contract: docs/v053_elemental_animation/ART_TECH_CONTRACT.md sections 4 and 7;
// art targets: docs/v053_elemental_animation/ART_DIRECTION.md.
//
// FILE OWNERSHIP: this dispatcher and the QmCtx / function signatures belong to the coordinator (change only via the
// contract). Group A matters (fire ice water wind earth lightning nature poison acid force crystal gel) are implemented
// in QebMatterA.cginc; group B (gravity void space time soul mind light shadow disintegration bone swarm maw gold) in
// QebMatterB.cginc. Each group implements the qmA_* / qmB_* functions below and returns false for matters it does not
// own. Ornaments (holy, demonic) and motifs live in QebOrnament.cginc.
//
// A FAMILY (strike, cast, Domain, ...) decides WHERE and WHEN (geometry from the mask and motion, timeline); the
// MATTER decides WHAT it looks like (material, micro-structure, motion of the substance, colour by density and age).
// Every component paints into the caller's QmPaint; w is the component's weight (1 for matter1, _QO.w for matter2).
#ifndef QEB_MATTER_INCLUDED
#define QEB_MATTER_INCLUDED

struct QmCtx
{
    float2 p;        // iso position relative to the component's origin (cell widths; y grows DOWN the screen)
    float2 dir;      // unit direction of travel / flow in iso space ((0,-1) = "up the screen", used for rising matter)
    float  t;        // seconds since the component started (smooth)
    float  ts;       // stepped time for shape seeds and noise phase (qm_stepT-style; frozen in reduced motion)
    float  age;      // 0..1 through the component's life (for colour by age and dissipation)
    float  energy;   // 0..1 strength (stage, power, importance as the family decides)
    float  scale;    // characteristic size in cells (radius of a burst, width of a beam, radius of a Domain)
    float  seed;     // 0..1000
    int    variant;  // palette variant 0..7 (ART_TECH_CONTRACT 4.2)
};

QmCtx qm_ctx(float2 p, float2 dir, float t, float age, float energy, float scale, float seed, int variant)
{
    QmCtx c;
    c.p = p; c.dir = dir; c.t = t; c.ts = lerp(qm_stepTime(t, 12.0), 0.0, Q_CALM); c.age = age; c.energy = energy;
    c.scale = max(scale, 0.05); c.seed = seed; c.variant = variant;
    return c;
}
// rotate a context into the frame of its direction: x along dir, y across (left of travel negative)
float2 qm_local(QmCtx c) { float2 d = normalize(c.dir + float2(1e-5, 0)); return float2(dot(c.p, d), dot(c.p, float2(-d.y, d.x))); }


#include "QebMatterA.cginc"
#include "QebMatterB.cginc"

// ---- colour: 4-stop ramp of a matter and variant, t 0 shadow .. 1 core
float3 qm_color(int m, int v, float t)
{
    float3 c;
    if (qmA_color(m, v, t, c)) return c;
    if (qmB_color(m, v, t, c)) return c;
    return qm_ramp4(t, float3(0.10, 0.10, 0.12), float3(0.45, 0.45, 0.50), float3(0.75, 0.74, 0.70), float3(0.95, 0.92, 0.84));
}
// ------------------------------------------------------------------------------------------------ accents (contract 7a)
// A compact, TABLE-DRIVEN rendition of any matter (coordinator-owned). Used for every matter other than the variant's own
// (matter2 of a compound recipe, a family's extra matter) and for everything in the base shader (QEB_ONLY_MATTER -1).
// Deliberately secondary but still matter, not light: the matter's own ramp (qm_color), ONE characteristic particle
// species with its characteristic motion, painted (dark under-stroke, body, a small core light only for emissive matter).
//   species 0 ember 1 shard 2 droplet 3 gust 4 grit 5 spark 6 dark-mote 7 star 8 tick 9 wisp 10 bubble 11 leaf 12 cube
//           13 splinter 14 mite 15 coin 16 chevron
//   motion  0 rise 1 fall 2 swirl 3 inward 4 outward 5 jitter 6 drift
// QM_ACC[matter] = (species, motion, size in iso units, emissive 0..1)
static const float4 QM_ACC[26] = {
    float4( 4, 6, 0.22, 0.00),   //  0 none
    float4( 0, 0, 0.24, 0.90),   //  1 fire: rising embers
    float4( 1, 1, 0.24, 0.25),   //  2 ice: falling shards
    float4( 2, 1, 0.22, 0.15),   //  3 water: falling droplets
    float4( 3, 2, 0.34, 0.00),   //  4 wind: swirling gust streaks
    float4( 4, 1, 0.24, 0.00),   //  5 earth: falling grit
    float4( 5, 5, 0.30, 1.00),   //  6 lightning: jittering sparks
    float4( 6, 3, 0.22, 0.20),   //  7 gravity: motes pulled inward
    float4( 6, 3, 0.24, 0.35),   //  8 void: rimmed dark motes inward
    float4( 7, 6, 0.20, 0.80),   //  9 space: drifting stars
    float4( 8, 2, 0.26, 0.50),   // 10 time: orbiting ticks
    float4( 9, 0, 0.26, 0.70),   // 11 soul: rising wisps
    float4(10, 0, 0.22, 0.20),   // 12 poison: rising bubbles
    float4(10, 0, 0.20, 0.45),   // 13 acid: rising glowing bubbles
    float4( 9, 2, 0.24, 0.60),   // 14 mind: swirling wisps
    float4( 7, 4, 0.22, 1.00),   // 15 light: outward star points
    float4( 6, 6, 0.30, 0.00),   // 16 shadow: drifting dark motes
    float4(11, 6, 0.26, 0.00),   // 17 nature: drifting leaves
    float4(12, 4, 0.20, 0.50),   // 18 disintegration: cube fragments flying out
    float4(13, 1, 0.26, 0.00),   // 19 bone: falling splinters
    float4( 2, 1, 0.30, 0.15),   // 20 gel: heavy droplets
    float4(14, 5, 0.16, 0.00),   // 21 swarm: jittering mites
    float4( 6, 3, 0.26, 0.25),   // 22 maw: dark motes sucked in
    float4(15, 1, 0.24, 0.50),   // 23 gold: falling coins
    float4(16, 4, 0.28, 0.30),   // 24 force: outward chevrons
    float4( 1, 0, 0.24, 0.40)    // 25 crystal: rising shards
};
// QEB-CX C1: one ramp fetch per accent function (matter -> group table index without if-chains)
static const int QM_AIDX[26] = { -1, 0, 1, 2, 3, 4, 5, -1, -1, -1, -1, -1, 7, 8, -1, -1, -1, 6, -1, -1, 11, -1, -1, -1, 9, 10 };
static const int QM_BIDX[26] = { -1, -1, -1, -1, -1, -1, -1, 0, 1, 2, 3, 4, -1, -1, 5, 6, 7, -1, 8, 9, -1, 10, 11, 12, -1, -1 };
struct QmAR { float3 s; float3 b; float3 h; float3 c; float g; };
QmAR qm_accRamp(int m, int v)
{
    m = clamp(m, 0, 25); v = clamp(v, 0, 7);
    int ai = QM_AIDX[m], bi = QM_BIDX[m];
    QmAR r;
    r.s = float3(0.10, 0.10, 0.12); r.b = float3(0.45, 0.45, 0.50); r.h = float3(0.75, 0.74, 0.70); r.c = float3(0.95, 0.92, 0.84); r.g = 0.0;
    [branch] if (ai >= 0) { int k = (ai * 8 + v) * 4; r.s = QA_RAMP[k]; r.b = QA_RAMP[k + 1]; r.h = QA_RAMP[k + 2]; r.c = QA_RAMP[k + 3]; r.g = qa_guardOn(ai) ? 1.0 : 0.0; }
    else [branch] if (bi >= 0) { int k = (bi * 8 + v) * 4; r.s = qb_hex(QB_RAMP[k]); r.b = qb_hex(QB_RAMP[k + 1]); r.h = qb_hex(QB_RAMP[k + 2]); r.c = qb_hex(QB_RAMP[k + 3]); }
    return r;
}
float3 qm_arCol(QmAR r, float t) { float3 c = qm_ramp4(t, r.s, r.b, r.h, r.c); [branch] if (r.g > 0.5) c = qa_guard(c); return c; }
// one particle of a species in its own frame: x = direction of travel (head at the origin, tail towards -x); s = size
float qm_accSpecies(int sp, float2 q, float s)
{
    float d;
    if (sp == 0)       d = qm_smin(length(q) - 0.42 * s, qm_sdVesica(q + float2(0.55 * s, 0.0), 0.75 * s, 0.26 * s), 0.12 * s);
    else if (sp == 1)  d = qm_sdRhombus(q, float2(0.85 * s, 0.30 * s));
    else if (sp == 2)  d = qm_smin(length(q) - 0.42 * s, qm_sdVesica(q + float2(0.45 * s, 0.0), 0.55 * s, 0.22 * s), 0.10 * s);
    else if (sp == 3)  d = max(abs(q.y - 0.28 * s * sin(q.x / s * 2.6)) - 0.10 * s, abs(q.x) - 1.5 * s);
    else if (sp == 4)  d = qm_sdRhombus(q_rot(q, 0.5), float2(0.48 * s, 0.36 * s));
    else if (sp == 5)  { float z = 0.30 * s * (abs(frac(q.x / (0.62 * s)) - 0.5) * 4.0 - 1.0); d = max(abs(q.y - z) - 0.09 * s, abs(q.x) - 1.1 * s); }
    else if (sp == 6)  d = length(q) - 0.45 * s;
    else if (sp == 7)  d = min(qm_sdRhombus(q, float2(0.90 * s, 0.16 * s)), qm_sdRhombus(q, float2(0.16 * s, 0.90 * s)));
    else if (sp == 8)  d = q_sdBox(q, float2(0.55 * s, 0.11 * s));
    else if (sp == 9)  d = qm_smin(length(q) - 0.34 * s, qm_sdVesica(q + float2(0.95 * s, 0.0), 1.1 * s, 0.20 * s), 0.10 * s);
    else if (sp == 10) d = abs(length(q) - 0.40 * s) - 0.09 * s;
    else if (sp == 11) d = qm_sdVesica(q, 0.70 * s, 0.30 * s);
    else if (sp == 12) d = q_sdBox(q_rot(q, 0.4), float2(0.34 * s, 0.34 * s));
    else if (sp == 13) d = qm_sdVesica(q, 0.90 * s, 0.14 * s);
    else if (sp == 14) d = length(q) - 0.30 * s;
    else if (sp == 15) d = qm_sdEllipse(q, float2(0.46 * s, 0.32 * s));
    else               { float2 a = float2(q.x, abs(q.y)); d = max(abs(a.x + 0.9 * a.y) - 0.13 * s, a.y - 0.6 * s); }
    return d;
}
// the particle field of matter m inside region (0..1), with an explicit motion (mo < 0: the table's own motion).
// Evaluated ONCE per shader, from qm_accentFlush (called by qm_resolve below); every other accent only REQUESTS it.
void qm_accentDraw(int m, QmCtx c, float region, float w, int mo, inout QmPaint P)
{
    QmAR qAR = qm_accRamp(m, c.variant);   // QEB-CX C1
    [branch] if (w <= 0.0 || region <= 0.002) return;
    m = clamp(m, 0, 25);
    float4 T = QM_ACC[m];
    int sp = (int)T.x; if (mo < 0) mo = (int)T.y;
    float s = T.z * lerp(0.9, 1.3, saturate(c.energy)), em = T.w;
    float tm = c.t * lerp(1.0, 0.25, Q_CALM);
    float cell = s * 3.4;
    float3 dark = float3(0.07, 0.05, 0.09);
    [unroll] for (int k = 0; k < 2; k++)   // QEB-CX A1: was [loop]
    {
        float2 p = c.p, vel = 0.0, fwd = float2(1.0, 0.0);
        float zoomFade = 1.0;
        if (mo == 0)      { vel = float2(0.12, -1.0); }
        else if (mo == 1) { vel = float2(-0.08, 0.9); }
        else if (mo == 6) { vel = float2(0.85, -0.12); }
        else if (mo == 5) { p += (q_hash2(floor(tm * 12.0) + k * 3.0) - 0.5) * 0.25 * s * (1.0 - Q_CALM); }
        else if (mo == 2) { float r = length(p); float a = tm * 1.1 / (0.7 + 0.22 * r); p = q_rot(p, a); fwd = normalize(float2(-c.p.y, c.p.x) + 1e-4); }
        else              // 3 inward / 4 outward: a looping zoom of the lattice, two layers half a period apart
        {
            float ph = frac(tm * 0.35 + k * 0.5);
            float z = exp2(mo == 3 ? ph : -ph);
            p *= z; zoomFade = sin(ph * Q_PI);
            fwd = normalize(c.p + 1e-4) * (mo == 3 ? -1.0 : 1.0);
        }
        if (dot(vel, vel) > 0.0) { p -= vel * tm * 1.6; fwd = normalize(vel); }
        float2 g = p / cell + float2(k * 0.5, k * 0.37) + c.seed * 0.0131;
        float2 id = floor(g), f = frac(g) - 0.5;
        float2 h = q_hash2(id + k * 17.0);
        if (h.x > 0.62) continue;                                           // sparse: about 60 % of the cells
        float life = frac(h.y * 5.3 + tm * 0.7);
        float sz = s * lerp(0.75, 1.2, h.y) * lerp(1.0, smoothstep(0.0, 0.15, life) * (1.0 - smoothstep(0.8, 1.0, life)), 1.0 - Q_CALM * 0.7);
        float2 q = (f - (h - 0.5) * 0.4) * cell;
        float2 fw = (sp == 4 || sp == 12 || sp == 14 || sp == 15) ? q_rot(float2(1.0, 0.0), h.y * 6.2832) : fwd;
        float2 ql = float2(dot(q, fw), dot(q, float2(-fw.y, fw.x)));
        float d = qm_accSpecies(sp, ql, sz);
        float a = qm_fill(d) * region * w * zoomFade;
        [branch] if (a <= 0.002 && d > 0.3 * s) continue;
        qm_underStroke(P, d, 0.06 * s, 0.55 * region * w * zoomFade, dark);
        float3 body = qm_arCol(qAR, sp == 6 ? 0.08 : lerp(0.5, 0.78, h.x / 0.62));
        float fillA = sp == 10 ? max(a, 0.3 * qm_fill(length(ql) - 0.4 * sz) * region * w * zoomFade) : a;
        qm_over(P, body, fillA);
        if (sp == 6) qm_emit(P, qm_arCol(qAR, 0.72), (0.25 + em) * qm_stroke(d, 0.05 * s) * region * w * zoomFade);
        else         qm_emit(P, qm_arCol(qAR, 0.92), em * 0.55 * a * saturate(-d / max(0.25 * sz, q_px())));
    }
}
// request the particle field (the strongest request of the pixel wins; drawn at resolve)
void qm_accentField(int m, QmCtx c, float region, float w, int mo, inout QmPaint P)
{
    float k = saturate(region) * saturate(w);
    [flatten] if (k > 0.002 && k > P.accA.x * P.accA.w)
    {
        P.accA = float4(saturate(region), m, mo, saturate(w)); P.accB = float4(c.p, c.t, c.seed); P.accC = float3(c.energy, c.variant, c.scale);
    }
}
void qm_accentFlush(inout QmPaint P)
{
    [branch] if (P.accA.x * P.accA.w > 0.002)
    {
        QmCtx c = qm_ctx(P.accB.xy, float2(0.0, -1.0), P.accB.z, 0.5, P.accC.x, P.accC.z, P.accB.w, (int)(P.accC.y + 0.5));
        qm_accentDraw((int)(P.accA.y + 0.5), c, P.accA.x, P.accA.w, (int)floor(P.accA.z + 0.5), P);
    }
    P.accA = 0.0;
}
void qm_accentParticles(int m, QmCtx c, float region, float w, inout QmPaint P) { qm_accentField(m, c, region, w, -1, P); }
// a body of matter m filling dens (0..1): mottled colour (or darkness for dark matter) plus its particles
void qm_accentBody(int m, QmCtx c, float dens, float w, inout QmPaint P)
{
    QmAR qAR = qm_accRamp(m, c.variant);   // QEB-CX C1
    [branch] if (w <= 0.0 || dens <= 0.002) return;
    float4 T = QM_ACC[clamp(m, 0, 25)];
    float n = qn_fbm(c.p * 0.21 + c.seed * 0.0173 + float2(0.0, -0.05) * c.t * (1.0 - Q_CALM));
    float k = saturate(dens * (0.25 + 0.55 * n)) * w;
    if ((int)T.x == 6) qm_shadeMap(P, k * 0.85, qm_arCol(qAR, 0.05));
    else               qm_over(P, qm_arCol(qAR, lerp(0.32, 0.66, n)), k * 0.75);
    qm_emit(P, qm_arCol(qAR, 0.85), T.w * 0.22 * k * smoothstep(0.55, 0.85, n));
    qm_accentField(m, c, dens, w, -1, P);
}
// an impact of matter m at c.p = 0: a short core, an expanding shell of particles flying out, then residue
void qm_accentImpact(int m, QmCtx c, float w, inout QmPaint P)
{
    QmAR qAR = qm_accRamp(m, c.variant);   // QEB-CX C1
    [branch] if (w <= 0.0) return;
    float4 T = QM_ACC[clamp(m, 0, 25)];
    float a = saturate(c.age), r = length(c.p), R = c.scale * (0.25 + 0.85 * sqrt(a));
    float shell = saturate(1.0 - abs(r - R) / max(0.4 * c.scale, 0.3)) * (1.0 - a);
    float core = qm_soft(r - c.scale * 0.45 * (1.0 - a), 0.25) * (1.0 - smoothstep(0.1, 0.45, a));
    if ((int)T.x == 6) qm_shadeMap(P, core * w * 0.8, qm_arCol(qAR, 0.05));
    else               qm_over(P, qm_arCol(qAR, 0.6), core * w * 0.65);
    qm_emit(P, qm_arCol(qAR, 0.9), (0.2 + T.w) * 0.6 * core * w * (1.0 - smoothstep(0.0, 0.25, a)));
    qm_accentField(m, c, max(shell, core * 0.6), w, 4, P);
}
// matter m as a floor: patches of its colour (or darkness) and sparse particles
void qm_accentGround(int m, QmCtx c, float inside, float w, inout QmPaint P)
{
    QmAR qAR = qm_accRamp(m, c.variant);   // QEB-CX C1
    [branch] if (w <= 0.0 || inside <= 0.002) return;
    float4 T = QM_ACC[clamp(m, 0, 25)];
    float n = qn_fbm(c.p * 0.16 + c.seed * 0.011 + float2(0.02, -0.01) * c.t * (1.0 - Q_CALM));
    float k = inside * smoothstep(0.42, 0.68, n) * w;
    if ((int)T.x == 6) qm_shadeMap(P, k * 0.7, qm_arCol(qAR, 0.05));
    else               qm_over(P, qm_arCol(qAR, lerp(0.3, 0.6, n)), k * 0.5);
    qm_accentField(m, c, inside * 0.7, w, -1, P);
}
// a border of matter m: d = signed distance (inside > 0); a painted band with particles riding on it
void qm_accentRim(int m, QmCtx c, float d, float w, inout QmPaint P)
{
    QmAR qAR = qm_accRamp(m, c.variant);   // QEB-CX C1
    [branch] if (w <= 0.0) return;
    float band = saturate(1.0 - abs(d) / max(0.55, c.scale * 0.07));
    [branch] if (band <= 0.002) return;
    float n = qn_fbm(c.p * 0.3 + c.seed * 0.007);
    qm_underStroke(P, d, 0.10, 0.5 * w, float3(0.07, 0.05, 0.09));
    qm_over(P, qm_arCol(qAR, lerp(0.45, 0.7, n)), qm_stroke(d, lerp(0.06, 0.13, n)) * w * 0.85);
    qm_accentField(m, c, band, w, -1, P);
}
// a trail of matter m behind a head at c.p = 0 (along 0 head .. 1 tail end, across = signed distance from the path)
void qm_accentTrail(int m, QmCtx c, float along, float across, float w, inout QmPaint P)
{
    QmAR qAR = qm_accRamp(m, c.variant);   // QEB-CX C1
    [branch] if (w <= 0.0 || along < 0.0 || along > 1.0) return;
    float width = 0.35 + 0.5 * along;
    float reg = saturate(1.0 - abs(across) / width) * (1.0 - along);
    [branch] if (reg <= 0.002) return;
    float4 T = QM_ACC[clamp(m, 0, 25)];
    if ((int)T.x == 6) qm_shadeMap(P, reg * 0.5 * w, qm_arCol(qAR, 0.05));
    else               qm_over(P, qm_arCol(qAR, 0.55), reg * reg * 0.35 * w);
    qm_accentField(m, c, reg, w, -1, P);
}

// ---- body: the matter filling a shape. dens = the family's shape field (1 deep inside, 0 outside, soft edge);
//      the matter displaces and textures that edge in its own way (flames lick up, water curls and foams, stone breaks)
void qm_body(int m, QmCtx c, float dens, float w, inout QmPaint P)
{
    [branch] if (w <= 0.0) return;
#if defined(QEB_MODE_FULL)
    if (qmA_body(m, c, dens, w, P)) return;
    qmB_body(m, c, dens, w, P);
#elif defined(QEB_MODE_VARIANT)
    [branch] if (m == QEB_ONLY_MATTER)
    {
        if (qmA_body(QEB_ONLY_MATTER, c, dens, w, P)) return;
        qmB_body(QEB_ONLY_MATTER, c, dens, w, P);
    }
    else qm_accentBody(m, c, dens, w, P);
#else
    qm_accentBody(m, c, dens, w, P);
#endif
}
// ---- free particles of the matter (embers, droplets, shards, motes, flakes, spores) within `region` (0..1 field)
void qm_particles(int m, QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (w <= 0.0 || Q_QUALITY < 0.5) return;
#if defined(QEB_MODE_FULL)
    if (qmA_particles(m, c, region, w, P)) return;
    qmB_particles(m, c, region, w, P);
#elif defined(QEB_MODE_VARIANT)
    [branch] if (m == QEB_ONLY_MATTER)
    {
        if (qmA_particles(QEB_ONLY_MATTER, c, region, w, P)) return;
        qmB_particles(QEB_ONLY_MATTER, c, region, w, P);
    }
    else qm_accentParticles(m, c, region, w, P);
#else
    qm_accentParticles(m, c, region, w, P);
#endif
}
// ---- the matter's own impact burst at c.p = 0, driven by c.age (0 = contact)
void qm_impact(int m, QmCtx c, float w, inout QmPaint P)
{
    [branch] if (w <= 0.0) return;
#if defined(QEB_MODE_FULL)
    if (qmA_impact(m, c, w, P)) return;
    qmB_impact(m, c, w, P);
#elif defined(QEB_MODE_VARIANT)
    [branch] if (m == QEB_ONLY_MATTER)
    {
        if (qmA_impact(QEB_ONLY_MATTER, c, w, P)) return;
        qmB_impact(QEB_ONLY_MATTER, c, w, P);
    }
    else qm_accentImpact(m, c, w, P);
#else
    qm_accentImpact(m, c, w, P);
#endif
}
// ---- the matter as a floor layer (Domains, residue, auras): inside = 0..1 coverage of the floor
void qm_ground(int m, QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (w <= 0.0) return;
#if defined(QEB_MODE_FULL)
    if (qmA_ground(m, c, inside, w, P)) return;
    qmB_ground(m, c, inside, w, P);
#elif defined(QEB_MODE_VARIANT)
    [branch] if (m == QEB_ONLY_MATTER)
    {
        if (qmA_ground(QEB_ONLY_MATTER, c, inside, w, P)) return;
        qmB_ground(QEB_ONLY_MATTER, c, inside, w, P);
    }
    else qm_accentGround(m, c, inside, w, P);
#else
    qm_accentGround(m, c, inside, w, P);
#endif
}
// ---- a matter-specific border: d = signed distance to the border in iso units (inside > 0)
void qm_rim(int m, QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (w <= 0.0) return;
#if defined(QEB_MODE_FULL)
    if (qmA_rim(m, c, d, w, P)) return;
    qmB_rim(m, c, d, w, P);
#elif defined(QEB_MODE_VARIANT)
    [branch] if (m == QEB_ONLY_MATTER)
    {
        if (qmA_rim(QEB_ONLY_MATTER, c, d, w, P)) return;
        qmB_rim(QEB_ONLY_MATTER, c, d, w, P);
    }
    else qm_accentRim(m, c, d, w, P);
#else
    qm_accentRim(m, c, d, w, P);
#endif
}
// ---- a travelling trail: along = 0 at the head .. 1 at the tail end, across = signed iso distance from the path
void qm_trail(int m, QmCtx c, float along, float across, float w, inout QmPaint P)
{
    [branch] if (w <= 0.0) return;
#if defined(QEB_MODE_FULL)
    if (qmA_trail(m, c, along, across, w, P)) return;
    qmB_trail(m, c, along, across, w, P);
#elif defined(QEB_MODE_VARIANT)
    [branch] if (m == QEB_ONLY_MATTER)
    {
        if (qmA_trail(QEB_ONLY_MATTER, c, along, across, w, P)) return;
        qmB_trail(QEB_ONLY_MATTER, c, along, across, w, P);
    }
    else qm_accentTrail(m, c, along, across, w, P);
#else
    qm_accentTrail(m, c, along, across, w, P);
#endif
}
// ---- refraction / lensing offset (iso units) the matter applies to the map under it; families pass it to qm_warpVuv
float2 qm_refract(int m, QmCtx c, float dens)
{
    float2 o = 0.0;
#if defined(QEB_MODE_FULL)
    if (qmA_refract(m, c, dens, o)) return o;
    if (qmB_refract(m, c, dens, o)) return o;
#elif defined(QEB_MODE_VARIANT)
    [branch] if (m == QEB_ONLY_MATTER)
    {
        if (qmA_refract(QEB_ONLY_MATTER, c, dens, o)) return o;
        if (qmB_refract(QEB_ONLY_MATTER, c, dens, o)) return o;
    }
#endif
    return 0.0;   // accents never refract
}
// every family resolves through this: the deferred accent particles are drawn first (one evaluation per shader)
float3 qm_resolveAcc(float3 base, QmPaint p, float env, float keep) { qm_accentFlush(p); return qm_resolve(base, p, env, keep); }
#define qm_resolve qm_resolveAcc
#endif
