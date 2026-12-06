// QEB v0.5.3 combat helpers (original work of this project; owner: combat family artist). Shared by _QebStrike and
// _QebCast. Include after ../look/QebMatter.cginc (and QebOrnament.cginc when the family draws alignment ornaments).
// Contract: docs/v053_elemental_animation/ART_TECH_CONTRACT.md (rules 2.1-2.21, motions section 5, timelines section 8,
// compile architecture 7a). Notes and evidence: docs/v053_elemental_animation/FAMILY_COMBAT.md.
//
// The v0.5.2 helpers (QebCombat.cginc, cb_*) stay untouched: QebSpawn.shader still includes them.
//
// HOW A COMBAT FAMILY DRAWS MATTER (compile architecture, contract 7a):
//   the family decides WHERE and WHEN (geometry from _QD, the mask and the motion; the timeline) and fills one CxSlots per
//   pixel: one context per matter component. cx_paintMatter() then makes exactly ONE call per component of matter1
//   (qm_body, qm_trail, qm_impact, qm_particles, qm_ground and, with CX_WITH_RIM, qm_rim) and draws matter2 with the
//   table-driven accents (qm_accent*) DIRECTLY. Calling qm_body(matter2, ...) would be wrong here: in a per-matter
//   variant the dispatcher cannot prove matter2 != QEB_ONLY_MATTER, so every such call site carries the whole code of
//   matter1 a second time (fxc time and instruction count double). Several bodies, trails or impacts in one effect
//   (rakes, crossing slashes, eruption sites, rain drops) are resolved per pixel by choosing the nearest one, never by
//   calling the component in a loop.
#ifndef QEB_COMBAT3_INCLUDED
#define QEB_COMBAT3_INCLUDED

// ------------------------------------------------------------------------------------------------ frames
float2 cx_iso(float2 cellVec) { return float2(cellVec.x, cellVec.y * q_cellAspect()); }
// unit iso direction from cell A to cell B; when they coincide a fixed oblique blow seeded per event
float2 cx_dir(float2 A, float2 B, float seed)
{
    float2 v = cx_iso(B - A); float l = length(v);
    float a = (q_hash1(seed * 0.37 + 1.3) - 0.5) * 1.2;
    return l > 1e-3 ? v / l : normalize(float2(cos(a), 0.45 + 0.4 * sin(a)));
}
// local frame: x along d, y across (to the left of d on screen with y down)
float2 cx_loc(float2 p, float2 d) { return float2(dot(p, d), dot(p, float2(-d.y, d.x))); }
float2 cx_wld(float2 l, float2 d) { return d * l.x + float2(-d.y, d.x) * l.y; }
// density field of a shape for qm_body: 1 inside, edge (0.5) on the outline, 0 at `soft` outside (gallery soft = 0.3)
float cx_dens(float d, float soft) { return saturate(0.5 - d / max(2.0 * soft, q_px())); }

// ------------------------------------------------------------------------------------------------ motion
// matter impact age for a family timeline: the matter's own impact lands at age `aC` (the libraries put their impact
// window near 0.12-0.2 of the component's life); before the contact the gather runs from u0, after it the remaining
// life is stretched to the end of the event (0.92 at u = 1, so the erosion of the matter is still visible)
float cx_impAge(float u, float u0, float ui, float aC)
{
    return u < ui ? aC * saturate((u - u0) / max(ui - u0, 1e-3)) : aC + (0.92 - aC) * pow(saturate((u - ui) / max(1.0 - ui, 1e-3)), 0.8);
}
// energy of a matter context: importance and stage (0..1); techniques have more than hits
float cx_energy(float imp, float stage01, float extra) { return saturate(0.42 + 0.45 * imp + 0.13 * stage01 + extra); }

// ------------------------------------------------------------------------------------------------ shapes
// A sweep stroke along an arc (slashes, claw rakes, edges, gnomon trails): radius R about centre C, visible from angle
// phT (tail) to phH (head), the angle increasing in the sweep direction. Width wH at the leading head tapering to wT at
// the tail (E1: a thick leading head tapering to a hair tail; a round cap at the head).
struct CxArc { float d; float along; float across; float sBack; float w; float2 tang; float2 head; float len; };
CxArc cx_arc(float2 q, float2 C, float R, float phT, float phH, float wH, float wT)
{
    float2 v = q - C;
    float r = length(v), ph = atan2(v.y, v.x);
    float mid = 0.5 * (phT + phH);
    ph = mid + atan2(sin(ph - mid), cos(ph - mid));
    float span = max(phH - phT, 1e-4);
    float pc = clamp(ph, phT, phH);
    float sN = (pc - phT) / span;                                           // 0 tail .. 1 head
    CxArc a;
    a.w = lerp(wT, wH, smoothstep(0.0, 0.9, sN)) * lerp(1.0, 0.55, smoothstep(0.93, 1.0, sN));
    float2 on = C + R * float2(cos(pc), sin(pc));
    a.d = length(q - on) - a.w;
    a.along = 1.0 - sN;
    a.across = r - R;
    a.sBack = (phH - pc) * R;
    a.len = span * R;
    a.tang = float2(-sin(phH), cos(phH));                                   // sweep direction at the head
    a.head = C + R * float2(cos(phH), sin(phH));
    return a;
}
// a slash crescent in a blow's frame l (x along the blow, y across): centre behind the target, sweeping across it.
// rev 0..1 = how far the head has swept, fade 0..1 = how far the tail has followed (it fades from the tail), sg mirrors.
CxArc cx_slashArc(float2 l, float wHead, float rev, float fade, float sg, float R, float half)
{
    float2 q = float2(l.x, l.y * sg);
    float phH = -half + 2.0 * half * rev;
    float phT = -half + (phH + half) * fade;
    return cx_arc(q, float2(-0.62 * R, 0.0), R, phT, phH, wHead, 0.06 * wHead);
}
// tapered segment from a (radius ra) to b (radius rb): signed distance
float cx_taper(float2 p, float2 a, float2 b, float ra, float rb)
{
    float2 pa = p - a, ba = b - a; float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h) - lerp(ra, rb, h);
}

// ------------------------------------------------------------------------------------------------ palette
// matter1's 4-stop ramp, read ONCE per pixel (cx_palInit in the family's frag): qm_color costs ~80-100 instructions
// (table lookups and the map-hue guard of both matter groups), and fxc inlines every call; the family's own paint
// (blades, jaws, rings, the gnomon) therefore reads this cached ramp through cx_col instead.
static float3 cxS, cxB, cxH, cxC;
// matter2's ramp (compound recipes), read once per pixel too: cx_paintMatter paints matter2 with it, and since the fix
// round the families also draw matter2's own marks with it (frost crust on a fire + ice breath, crystal shards in a
// fire + crystal nova: a compound element must read both, CATALOGUE_REVIEW 4.1)
static float3 cx2S, cx2B, cx2H, cx2C; static float cx2Dark, cx2Em;
void cx_pal2Init(int m, int v)
{
    cx2S = qm_color(m, v, 0.05); cx2B = qm_color(m, v, 0.45); cx2H = qm_color(m, v, 0.72); cx2C = qm_color(m, v, 0.9);
    float4 T = QM_ACC[clamp(m, 0, 25)];
    cx2Dark = (int)T.x == 6 ? 1.0 : 0.0; cx2Em = T.w;
}
float3 cx_col2(float t) { return qm_ramp4(saturate((t - 0.05) / 0.85), cx2S, cx2B, cx2H, cx2C); }
// both ramps, once per pixel, at the top of the family's frag (the only call site of qm_color for matter2)
void cx_palInit(int m, int v)
{
    cxS = qm_color(m, v, 0.0); cxB = qm_color(m, v, 0.4); cxH = qm_color(m, v, 0.75); cxC = qm_color(m, v, 1.0);
    cx2S = 0.0; cx2B = 0.0; cx2H = 0.0; cx2C = 0.0; cx2Dark = 0.0; cx2Em = 0.0;
    [branch] if (qm_weight2() > 0.0) cx_pal2Init(qm_matter2(), qm_variant2());
}
float3 cx_col(float t) { return qm_ramp4(t, cxS, cxB, cxH, cxC); }

// ------------------------------------------------------------------------------------------------ paint helpers
// paint a matter-coloured blade / stroke from a signed distance: dark under-stroke (rule 2.9), body in the matter's
// ramp, a 1 px bright inner edge on the leading side, a small hue-true emission for emissive matters
void cx_blade(inout QmPaint P, float d, float wHalf, float a, float hot, float edgeSide)
{
    [branch] if (a <= 0.002 || d > wHalf + 4.0 * q_px()) return;
    qm_underStroke(P, d + wHalf, wHalf, 0.5 * a, float3(0.06, 0.04, 0.07));
    float cov = qm_fill(d) * a;
    qm_over(P, cx_col(lerp(0.42, 0.62, saturate(-d / max(wHalf, q_px())))), cov);
    float edge = q_strokeA(d + 1.0 * q_px(), 0.55 * q_px()) * step(0.0, edgeSide) * a;
    qm_over(P, cx_col(0.86), edge * 0.85);
    qm_emit(P, cx_col(0.8), hot * cov * 0.35);
}
// airy matters cut with streaks of moving air / light / spirit, never with an opaque slab
float cx_airy(int m)
{
    return (m == QM_WIND || m == QM_SOUL || m == QM_MIND || m == QM_SPACE || m == QM_TIME || m == QM_GRAVITY || m == QM_FORCE) ? 1.0 : 0.0;
}
// a blade along an arc stroke: solid for dense matters, broken into speed streaks along the stroke for airy ones
void cx_bladeArc(inout QmPaint P, CxArc a, float alpha, float hot, float edgeSide, float airy)
{
    float wHalf = a.w;
    [branch] if (alpha <= 0.002 || a.d > wHalf + 4.0 * q_px()) return;
    float st = 1.0;
    [branch] if (airy > 0.5)
    {
        float n = q_noise(float2(a.sBack * 1.4, a.across * 5.0 / max(wHalf, 0.02)));
        st = 0.15 + 0.85 * saturate((n - 0.42) * 4.0);
    }
    qm_underStroke(P, a.d + wHalf, wHalf, 0.5 * alpha * (1.0 - 0.6 * airy), float3(0.06, 0.04, 0.07));
    float cov = qm_fill(a.d) * alpha * st * (1.0 - 0.3 * airy);
    qm_over(P, cx_col(lerp(0.42, 0.62, saturate(-a.d / max(wHalf, q_px()))) + 0.15 * airy), cov);
    float edge = q_strokeA(a.d + 1.0 * q_px(), 0.55 * q_px()) * step(0.0, edgeSide) * alpha;
    qm_over(P, cx_col(0.86), edge * 0.85);
    qm_emit(P, cx_col(0.8), hot * cov * 0.35);
}
// a soft contact shadow under the struck creature's feet (E1 readability without a cell box: the v0.5.3 slice drew a
// 1.5 px dark outline of the tile here, the "framed square" the slice review rejected; DIAGNOSIS finding 9). An ellipse
// with a ragged noise edge, darkest at the feet, never the cell's square.
void cx_contactShadow(inout QmPaint P, float2 p, float S, float a, float seed)
{
    float2 q = (p - float2(0.0, 0.36 * S)) * float2(1.0, 2.6);
    float n = q_noise(float2(atan2(q.y, q.x) * 1.3 + seed, 0.7));
    qm_shadeMap(P, a * 0.45 * qm_soft(length(q) - (0.42 + 0.08 * n) * S, 0.22 * S), float3(0.05, 0.04, 0.06));
}
// a ragged vignette for the dark beat (E0 frame 2 / rule 2.11): dark towards the rim, the centre (the creature) kept
// lighter, the edge broken by noise into licks so it never reads as a perfect disc. 0..1
float cx_vignette(float2 p, float R, float seed, float t)
{
    float r = length(p * float2(1.0, 1.25));
    float a = atan2(p.y, p.x);
    float n = q_noise(float2(a * 1.6 + seed, t * 6.0)) * 0.65 + q_noise(float2(a * 4.1 - seed, 2.0 + t * 9.0)) * 0.35;
    float edge = R * (0.72 + 0.5 * n);
    return qm_soft(r - edge, 0.35 * R) * lerp(0.45, 1.0, smoothstep(0.15 * R, 0.75 * R, r));
}
// A burst of faceted shards (crystal / ice / gold / bone impacts, the horn's puncture, earth chips): n wedges radiating
// from r0 to tips at r1 (each length jittered), half-width wid at the base. Returns the distance to the nearest shard;
// side = -1 / +1 for the shard's two faces (one lit, one in shadow: a faceted solid, not a flat star), id = its index
float cx_shards(float2 p, float n, float r0, float r1, float wid, float seed, out float side, out float id)
{
    float a0 = q_hash1(seed * 0.31) * 6.2832;
    float ang = atan2(p.y, p.x) - a0;
    float k = floor(ang / 6.2832 * n + 0.5);
    float h = q_hash1(k * 3.7 + seed * 0.11);
    float ac = (k + (h - 0.5) * 0.45) / n * 6.2832 + a0;
    float2 d = float2(cos(ac), sin(ac));
    float2 l = float2(dot(p, d), dot(p, float2(-d.y, d.x)));
    float len = (r1 - r0) * lerp(0.55, 1.0, q_hash1(k * 7.1 + seed));
    side = l.y < 0.0 ? -1.0 : 1.0; id = k;
    return qm_sdTriangle(l - float2(r0, 0.0), wid * lerp(0.7, 1.15, h), len);
}
// the same, as an upward fan (a crystal cluster bursting up from the contact, not a radial star): n prisms spread over
// `fan` radians round the screen-up direction
float cx_shardFan(float2 p, float n, float fan, float r0, float r1, float wid, float seed, out float side, out float id)
{
    float ang = atan2(p.x, -p.y);                                   // 0 = up, positive to the right
    float k = clamp(floor((ang / fan + 0.5) * n), 0.0, n - 1.0);
    float h = q_hash1(k * 3.7 + seed * 0.11);
    float ac = ((k + 0.5) / n - 0.5) * fan + (h - 0.5) * 0.25;
    float2 d = float2(sin(ac), -cos(ac));
    float2 l = float2(dot(p, d), dot(p, float2(-d.y, d.x)));
    float len = (r1 - r0) * lerp(0.55, 1.0, q_hash1(k * 7.1 + seed)) * lerp(0.7, 1.0, 1.0 - abs((k + 0.5) / n - 0.5));
    side = l.y < 0.0 ? -1.0 : 1.0; id = k;
    return qm_sdTriangle(l - float2(r0, 0.0), wid * lerp(0.7, 1.15, h), len);
}
// paint a faceted solid from its distance and face side: dark under-stroke, two-tone faces from the matter's ramp, a
// lit ridge, an optional prismatic tint (crystal: each facet takes a neighbouring hue)
void cx_facet(inout QmPaint P, float d, float side, float id, float a, float prism, float hot)
{
    [branch] if (a <= 0.002 || d > 4.0 * q_px()) return;
    qm_underStroke(P, d, 0.015, 0.5 * a, float3(0.06, 0.04, 0.06));
    float3 lit = cx_col(0.78), shd = cx_col(0.3);
    float3 tint = 0.55 + 0.45 * cos(6.2832 * (q_hash1(id * 1.7 + 0.3) + float3(0.0, 0.33, 0.67)));
    lit = lerp(lit, lit * tint * 1.25, 0.35 * prism); shd = lerp(shd, shd * tint * 1.2, 0.3 * prism);
    float cov = qm_fill(d) * a;
    qm_over(P, side > 0.0 ? lit : shd, cov);
    // the ridge between the two faces and the lit outer edge
    qm_over(P, cx_col(0.9), q_strokeA(d + 1.2 * q_px(), 0.5 * q_px()) * a * (side > 0.0 ? 0.7 : 0.25));
    qm_emit(P, cx_col(0.85), hot * cov * 0.25);
}

// faceted matters (crystal, ice, gold, bone): they break and crust as prisms
float cx_faceted(int m) { return (m == QM_CRYSTAL || m == QM_ICE || m == QM_GOLD || m == QM_BONE) ? 1.0 : 0.0; }
// density of n spiral STREAMS (a flock, a sand vortex): log-spiral arms of half-width `wid` round q, their width
// broken by noise along the arm and thinning towards the centre, turned by `spin` (radians). 0..1
float cx_arms(float2 q, float n, float twist, float spin, float wid, float seed)
{
    float r = max(length(q), 1e-3);
    float ph = atan2(q.y, q.x) + twist * log(r + 0.3) + spin;
    float seg = 6.2832 / n;
    float k = floor(ph / seg);
    float d = abs(frac(ph / seg) - 0.5) * seg * r;                       // across the arm (iso units)
    float wn = wid * (0.55 + 0.75 * q_noise(float2(r * 1.3 - spin * 0.2, k * 3.7 + seed))) * saturate(r / 0.6 + 0.25);
    return qm_soft(d - wn, 0.12 + 0.25 * wn);
}
// matter2's OWN mark along an edge (compound recipes): at local (along, ov) where ov = signed distance outward from
// the edge, a crust of matter2 on the inner side and, for a faceted matter2, prisms growing out of it (frost crust and
// ice spikes on a fire breath, crystal points on a fire nova); other matters2 leave a lumpy mottled crust. Painted in
// matter2's ramp (cx_col2), with the dark under-stroke of rule 2.9.
void cx_crust2(inout QmPaint P, float along, float ov, float a, float faceted, float seed)
{
    [branch] if (a <= 0.002 || ov > 0.6 || ov < -0.4) return;
    float n = q_noise(float2(along * 3.1 + seed, 0.4));
    float band = qm_soft(abs(ov + 0.06) - (0.05 + 0.07 * n), 0.03) * smoothstep(0.3, 0.5, q_noise(float2(along * 1.2, seed + 3.0)));
    qm_underStroke(P, abs(ov + 0.06) - (0.05 + 0.07 * n), 0.02, 0.4 * a * band, float3(0.04, 0.04, 0.06));
    qm_over(P, cx_col2(lerp(0.45, 0.8, n)), band * a * 0.85);
    [branch] if (faceted > 0.5)
    {
        // a prism per slot along the edge (some slots bare), pointing ov of the edge, two-tone faces, lit ridge
        float sl = 0.3, k = floor(along / sl);
        float h = q_hash1(k * 4.3 + seed), h2 = q_hash1(k * 7.9 + seed * 0.3);
        float2 l = float2(ov + 0.04, along - (k + 0.5) * sl - (h2 - 0.5) * 0.12);
        float2 lq = q_rot(l, (h - 0.5) * 0.7);
        float dP = qm_sdTriangle(lq, 0.06 + 0.04 * h2, 0.16 + 0.3 * h);
        float on = step(0.3, h) * a;
        qm_underStroke(P, dP, 0.015, 0.5 * on, float3(0.04, 0.04, 0.06));
        qm_over(P, lq.y < 0.0 ? cx_col2(0.82) : cx_col2(0.42), qm_fill(dP) * on);
        qm_over(P, cx_col2(0.95), q_strokeA(dP + 1.2 * q_px(), 0.5 * q_px()) * on * 0.7);
    }
    else
    {
        float2 g = float2(along / 0.22, (ov + 0.05) / 0.22);
        float2 id = floor(g); float2 f = frac(g) - 0.5;
        float h = q_hash(id + seed);
        float dL = (length(f - (q_hash2(id * 1.3 + seed) - 0.5) * 0.4) - 0.22 * lerp(0.6, 1.0, h)) * 0.22;
        float on = step(h, 0.4) * step(abs(id.y), 1.5) * a;
        qm_over(P, cx_col2(lerp(0.5, 0.85, h)), qm_fill(dL) * on);
    }
}

// merge a paint laid OVER another (family overlays painted after the matter)
void cx_merge(inout QmPaint P, QmPaint O)
{
    qm_shadeMap(P, O.shade, O.shadeTint);
    P.body = O.body + P.body * (1.0 - O.cover); P.cover = O.cover + P.cover * (1.0 - O.cover);
    P.glow += O.glow;
}
// E0 impact flood colours by palette variant (dark, hue); natural / intense use matter1's own stops
void cx_floodCols(int v, out float3 dark, out float3 hue)
{
    dark = cxS; hue = v == QV_HOT ? cxH : cxB;
    if (v == QV_GOLDEN)  { dark = float3(0.227, 0.141, 0.031); hue = float3(0.910, 0.706, 0.251); }
    if (v == QV_AZURE)   { dark = float3(0.043, 0.102, 0.227); hue = float3(0.235, 0.541, 0.847); }
    if (v == QV_DEMONIC) { dark = float3(0.039, 0.020, 0.024); hue = float3(0.769, 0.125, 0.165); }
    if (v == QV_HOLY)    { dark = float3(0.290, 0.204, 0.086); hue = float3(0.910, 0.773, 0.416); }
    if (v == QV_JADE)    { dark = float3(0.031, 0.188, 0.165); hue = float3(0.310, 0.831, 0.690); }
    if (v == QV_ABYSS)   { dark = float3(0.063, 0.031, 0.165); hue = float3(0.541, 0.376, 0.878); }
}
// E0 flood on the map inside `mask`: frame 1 a two-tone flood (dark -> hue by the map's luminance), frame 2 inverted
// to dark, then released. Under the flash limiter only the dark frame (rule 2.11 / q_flash).
float3 cx_flood(float3 base, int v, float kFlood, float kDark)
{
    float3 dk, hu; cx_floodCols(v, dk, hu);
    float lim = step(0.5, _QB.z);
    float l = sqrt(saturate(q_luma(base)));
    float3 fl = lerp(dk, hu, l);
    base = lerp(base, fl, saturate(kFlood) * (1.0 - lim));
    return lerp(base, base * 0.3 + dk * 0.25, saturate(max(kDark, kFlood * lim)));
}

// ------------------------------------------------------------------------------------------------ the matter slots
// One context per component, filled by the family's geometry for THIS pixel (weights 0 = not drawn here).
struct CxSlots
{
    float2 bP; float2 bDir; float bDens; float bAge; float bScale; float bW;                  // body
    float2 tP; float2 tDir; float tAlong; float tAcross; float tScale; float tAge; float tW;  // trail (tP head-relative)
    float2 iP; float iAge; float iScale; float iW;                                           // impact (iP anchor-relative)
    float2 gP; float gIn; float gScale; float gW;                                            // ground residue / telegraph
    float2 pP; float2 pDir; float pReg; float pScale;                                        // particles / fragments
    float2 rP; float rD; float rScale; float rW;                                             // rim (CX_WITH_RIM)
    float2 aP; float aReg; float aMo;                                                         // gather (accent of matter1, motion aMo)
};
CxSlots cx_slots0()
{
    CxSlots s;
    s.bP = 0.0; s.bDir = float2(0.0, -1.0); s.bDens = 0.0; s.bAge = 0.5; s.bScale = 1.0; s.bW = 0.0;
    s.tP = 0.0; s.tDir = float2(1.0, 0.0); s.tAlong = 2.0; s.tAcross = 0.0; s.tScale = 0.5; s.tAge = 0.5; s.tW = 0.0;
    s.iP = 0.0; s.iAge = 0.0; s.iScale = 1.0; s.iW = 0.0;
    s.gP = 0.0; s.gIn = 0.0; s.gScale = 1.0; s.gW = 0.0;
    s.pP = 0.0; s.pDir = float2(0.0, -1.0); s.pReg = 0.0; s.pScale = 1.0;
    s.rP = 0.0; s.rD = -9.0; s.rScale = 1.0; s.rW = 0.0;
    s.aP = 0.0; s.aReg = 0.0; s.aMo = 3.0;
    return s;
}
// ------------------------------------------------------------------------------------------------ matter2 (compound)
// Matter2 of a compound recipe is drawn beside matter1 (contract 2.5 / 7a.4) in the manner of the coordinator's accents
// (mottled body, trail wash, impact core + flying shell, its characteristic particle species through the deferred
// qm_accentField request), but from matter2's 4-stop ramp read ONCE per pixel. Measured (void cast variant, 5 parallel
// fxc): the four qm_accentBody / Trail / Impact / Particles call sites cost ~100 s of compile time and ~1,700
// instructions, mostly the ~10 inlined qm_color evaluations they carry (see FAMILY_COMBAT.md section 8).
// (matter2's ramp: cx_pal2Init / cx_col2 above, read once in cx_palInit)
// body (dens), trail wash (reg) and impact core (core): one mottled paint of matter2; dark matters (void, shadow,
// gravity...) occlude instead of painting a colour (rule 2.8)
void cx_paint2(float2 p, float t, float sd, float dens, float trail, float core, float w, inout QmPaint P)
{
    float n = qn_fbm(p * 0.21 + sd * 0.0173 + float2(0.0, -0.05) * t * (1.0 - Q_CALM));
    float k = saturate(dens * (0.25 + 0.55 * n)) * w;
    float kt = trail * trail * 0.35 * w, kc = core * 0.65 * w;
    [flatten] if (cx2Dark > 0.5) qm_shadeMap(P, saturate(k * 0.85 + kt * 1.4 + kc * 1.2), cx2S);
    else
    {
        qm_over(P, cx_col2(lerp(0.32, 0.66, n)), k * 0.75);
        qm_over(P, cx_col2(0.55), kt);
        qm_over(P, cx_col2(0.6), kc);
    }
    qm_emit(P, cx_col2(0.85), cx2Em * (0.22 * k * smoothstep(0.55, 0.85, n) + 0.36 * kc));
}

// Draws the slots back to front: ground, body, trail, impact, rim, particles; matter2 beside it (contract 2.5 / 7a.4).
// t = seconds since start, e = energy, sd = seed. Exactly one call site per component.
// contract 7f: the impact's map displacement (force pressure, space slide, gravity lens) - qm_refract in an IMPACT
// context (dens < 0, |dens| = weight, c.age drives it); one call site, added to the family's warp before the map is read
float2 cx_impactWarp(CxSlots s, float t, float e, float sd)
{
    float2 o = 0.0;
    [branch] if (s.iW > 0.002)
    {
        QmCtx c = qm_ctx(s.iP, float2(0.0, -1.0), t, s.iAge, e, s.iScale, sd + 11.0, qm_variant1());
        o = qm_refract(qm_matter1(), c, -1.0) * s.iW;
    }
    return o;
}
void cx_paintMatter(CxSlots s, float t, float e, float sd, inout QmPaint P)
{
    int m1 = qm_matter1(), m2 = qm_matter2(), v1 = qm_variant1(), v2 = qm_variant2();
    float w2 = qm_weight2();
    // matter2's share of this pixel, gathered from the slots, painted once below
    float d2 = 0.0, t2 = 0.0, c2 = 0.0, r2 = 0.0; float2 p2 = 0.0;
    [branch] if (s.gW * s.gIn > 0.002)
    {
        QmCtx c = qm_ctx(s.gP, float2(0.0, -1.0), t, 0.5, e, s.gScale, sd, v1);
        qm_ground(m1, c, s.gIn, s.gW, P);
    }
    [branch] if (s.bW * s.bDens > 0.002)
    {
        QmCtx c = qm_ctx(s.bP, s.bDir, t, s.bAge, e, s.bScale, sd + 3.0, v1);
        qm_body(m1, c, s.bDens, s.bW, P);
        d2 = s.bDens * s.bW; p2 = s.bP; r2 = d2;
    }
    // the trail is faded out over its last fifth (soft gate): a hard `along <= 1` cut drew a straight edge through a
    // trail whose matter is still dense there (slice review 3.1-2: a 0 -> 251 step in one pixel on the fire jab)
    float tGate = s.tW * (1.0 - smoothstep(0.78, 1.0, s.tAlong));
    [branch] if (tGate > 0.002)
    {
        QmCtx c = qm_ctx(s.tP, s.tDir, t, s.tAge, e, s.tScale, sd + 7.0, v1);
        qm_trail(m1, c, s.tAlong, s.tAcross, tGate, P);
        float along = saturate(s.tAlong);
        float reg = saturate(1.0 - abs(s.tAcross) / ((0.35 + 0.5 * along) * max(s.tScale, 0.2) * 2.0)) * (1.0 - along) * step(0.0, s.tAlong);
        t2 = reg * tGate;
        if (t2 > r2) { p2 = s.tP; r2 = t2; }
    }
    [branch] if (s.iW > 0.002)
    {
        QmCtx c = qm_ctx(s.iP, float2(0.0, -1.0), t, s.iAge, e, s.iScale, sd + 11.0, v1);
        qm_impact(m1, c, s.iW, P);
        float a = saturate(s.iAge), r = length(s.iP), R = s.iScale * (0.25 + 0.85 * sqrt(a));
        float shell = saturate(1.0 - abs(r - R) / max(0.4 * s.iScale, 0.3)) * (1.0 - a);
        // matter2's impact core only from the contact on (before it, a disc of matter2 sat on the target: slice, slime)
        c2 = qm_soft(r - s.iScale * 0.45 * (1.0 - a), 0.25) * smoothstep(0.12, 0.16, a) * (1.0 - smoothstep(0.16, 0.45, a)) * s.iW;
        float ri = max(shell, c2) * s.iW;
        if (ri > r2) { p2 = s.iP; r2 = ri; }
    }
    [branch] if (w2 > 0.0 && max(r2, max(t2, c2)) > 0.002)
    {
        // an airy matter1 (wind, soul...) keeps its translucency: matter2 shows as fragments and a light wash only
        cx_paint2(p2, t, sd + 5.0, d2, t2, c2, w2 * (1.0 - 0.7 * cx_airy(m1)), P);
        QmCtx c = qm_ctx(p2, float2(0.0, -1.0), t, 0.5, e, 1.0, sd + 5.0, v2);
        qm_accentField(m2, c, saturate(r2), w2, -1, P);
    }
#if defined(CX_WITH_RIM)
    [branch] if (s.rW > 0.002 && s.rD > -2.0)
    {
        QmCtx c = qm_ctx(s.rP, float2(0.0, -1.0), t, 0.5, e, s.rScale, sd + 13.0, v1);
        qm_rim(m1, c, s.rD, s.rW, P);
    }
#endif
    [branch] if (s.pReg > 0.002)
    {
        QmCtx c = qm_ctx(s.pP, s.pDir, t, 0.5, e, s.pScale, sd + 17.0, v1);
        qm_particles(m1, c, s.pReg, 1.0, P);
        // matter2 shows as fragments among matter1's (E1 colour rule)
        [branch] if (w2 > 0.0) { c.variant = v2; qm_accentParticles(m2, c, s.pReg, w2, P); }
    }
    // gather: matter1's own particle species converging (deferred accent field, drawn once at resolve)
    [branch] if (s.aReg > 0.002)
    {
        QmCtx c = qm_ctx(s.aP, float2(0.0, -1.0), t, 0.2, e, 1.0, sd + 19.0, v1);
        qm_accentField(m1, c, s.aReg, 1.0, (int)s.aMo, P);
    }
}
#endif
