// QEB v0.5.3 Domain family: matter2's motes (original work of this project). Included by QebDomain.shader (through
// QebDomainLib.cginc) and QebAura.shader, after QebMatter.cginc. Notes: docs/v053_elemental_animation/FAMILY_DOMAIN.md 8.
//
// Why: the coordinator's accent particles are deferred to ONE evaluation per shader (qm_accentFlush in qm_resolve), but
// that evaluation (all 17 species, dynamic ramp) measured ~40 % of a family variant's compile time (fire Domain
// 352 -> 205 CPU s, fire aura 159 -> 67 CPU s without it). The Domain family therefore paints matter2 itself: its ramp
// colour (one qm_color of matter2, taken by the caller), its MOTION (QM_ACC table: rise, fall, swirl, inward, outward,
// jitter, drift) and its emissivity, as one sparse lattice of small bodies with a dark under-stroke. Matter2 stays an
// accent (contract 7a.4); no qm_accent* call remains in these shaders, so the flush compiles away.
#ifndef QEB_DOMAINMOTES_INCLUDED
#define QEB_DOMAINMOTES_INCLUDED

// p iso position (caller's frame), t drift seconds (0 in reduced motion), region 0..1, w weight of matter2
void qd_motes2(int m2, float3 c2, float2 p, float t, float seed, float region, float w, inout QmPaint Pt)
{
    [branch] if (w <= 0.0 || region <= 0.002 || Q_QUALITY < 0.5) return;
    float4 A = QM_ACC[clamp(m2, 0, 25)];
    int mo = (int)A.y;
    float s = A.z * 1.1, em = A.w;
    float2 vel = mo == 0 ? float2(0.12, -1.0) : (mo == 1 ? float2(-0.08, 0.9) : (mo == 6 ? float2(0.85, -0.12) : float2(0.0, 0.0)));
    float rot = (mo == 2 ? 0.35 : (mo == 3 ? 0.2 : (mo == 4 ? -0.2 : 0.0))) * t;   // swirl / inward / outward: a slow turn
    float zoom = mo == 3 ? exp2(frac(t * 0.3)) : (mo == 4 ? exp2(-frac(t * 0.3)) : 1.0);
    float2 q = q_rot(p, rot) * zoom - vel * t * 1.4;
    q += mo == 5 ? (q_hash2(floor(t * 12.0) + 3.0) - 0.5) * 0.25 * s : 0.0;
    float cell = s * 4.2;
    float2 g = q / cell + seed * 0.0131;
    float2 id = floor(g), f = frac(g) - 0.5;
    float2 h = q_hash2(id + 7.0);
    float2 dir = dot(vel, vel) > 0.0 ? normalize(vel) : normalize(float2(-p.y, p.x) + 1e-4);
    float2 o = (f - (h - 0.5) * 0.45) * cell;
    float2 ql = float2(dot(o, dir), dot(o, float2(-dir.y, dir.x)));
    float d = length(ql * float2(0.62, 1.0)) - 0.42 * s * lerp(0.7, 1.2, h.y);
    float life = frac(h.y * 5.3 + t * 0.6);
    float k = step(h.x, 0.5) * saturate(region) * w * lerp(smoothstep(0.0, 0.15, life) * (1.0 - smoothstep(0.8, 1.0, life)), 1.0, Q_CALM);
    float a = qm_fill(d) * k;
    qm_underStroke(Pt, d, 0.05 * s, 0.5 * k, c2 * 0.18);
    qm_over(Pt, c2, a);
    qm_emit(Pt, c2, em * 0.5 * a);
}

// How much foreground tile art (creatures, items, walls) stands at or right next to this pixel, 0..1 (round 3, slice
// review: "keep ground licks off non-owner creatures"). The map floor of Qud is dark (max channel ~0.25 on the slice map),
// tile art is bright (0.55-0.95); seven taps dilate the test over about half a cell so a creature's whole tile is covered,
// not only its bright pixels. Families multiply their matter by (1 - k * presence) away from the owner.
float qd_lum(float3 c) { return max(c.r, max(c.g, c.b)); }
float qd_presence(float2 vuv)
{
    float2 o1 = float2(0.34, 0.42) * _CellMap.zw, o2 = float2(0.34, -0.42) * _CellMap.zw, o3 = float2(0.0, 0.62) * _CellMap.zw;
    float m = qd_lum(q_mapLod(vuv).rgb);
    m = max(m, max(qd_lum(q_mapLod(vuv + o1).rgb), qd_lum(q_mapLod(vuv - o1).rgb)));
    m = max(m, max(qd_lum(q_mapLod(vuv + o2).rgb), qd_lum(q_mapLod(vuv - o2).rgb)));
    m = max(m, max(qd_lum(q_mapLod(vuv + o3).rgb), qd_lum(q_mapLod(vuv - o3).rgb)));
    return smoothstep(0.36, 0.58, m);
}

// ------------------------------------------------------------------------------------------------ brush script (fix round)
// Catalogue review 3.2 ("the band is a ring of square slots"): the family no longer uses q_rune (a 3 x 3 lattice glyph,
// 40 % of them framed by a square) anywhere. Instead: brush strokes of varying width hanging from a continuous headline.
// A tapered segment: distance to the stroke a -> b whose half width runs w0 -> w1 (a brush stroke, pointed or swelling).
float qd_seg2(float2 p, float2 a, float2 b, float w0, float w1)
{
    float2 pa = p - a, ba = b - a;
    float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h) - lerp(w0, w1, h);
}
// One character of a running brush script. q: x along the line (character box -W/2..W/2), y downwards from the headline
// (0) to the character's foot (H). The headline runs over the whole box width (+ overlap) so neighbours JOIN into one
// line of script; under it hang 2-3 strokes: a long stroke curving (or, angular = 1, kinked) to a hook, a diagonal or a
// dot. Returns the signed distance to the inked shape (< 0 inside), in the units of q.
float qd_script(float2 q, float id, float W, float H, float angular)
{
    float h1 = q_hash1(id * 1.731 + 0.3), h2 = q_hash1(id * 4.117 + 1.9), h3 = q_hash1(id * 2.293 + 7.1), h4 = q_hash1(id * 6.71 + 3.3);
    float wS = 0.085 * H;
    float d = qd_seg2(q, float2(-0.62 * W, 0.0), float2(0.62 * W, 0.0), wS * 0.8, wS * 0.8);      // the headline
    // the long stroke: curved (brush) or kinked (angular), ending in a hook
    float xa = lerp(-0.3, 0.3, h1) * W, La = H * (0.62 + 0.38 * h2), bend = (h4 - 0.5) * 0.55 * W;
    float2 qa = q; qa.x -= (1.0 - angular) * bend * (q.y / H) * (q.y / H);
    float2 ea = float2(xa + angular * bend * 0.6, La);
    d = min(d, qd_seg2(qa, float2(xa, 0.0), ea, wS * 1.15, wS * 0.45));
    float2 eh = float2(xa + bend * (1.0 - angular) + (h3 > 0.5 ? 0.24 : -0.24) * W, La - 0.16 * H);
    d = min(d, qd_seg2(q, float2(ea.x + bend * (1.0 - angular), ea.y), eh, wS * 0.5, wS * 0.12));
    // a diagonal sweep, or a dot (a seal point)
    float xb = xa + (h1 > 0.5 ? -0.34 : 0.34) * W;
    float dB = qd_seg2(q, float2(xb, 0.12 * H), float2(xb + (h4 > 0.5 ? 0.3 : -0.3) * W, 0.7 * H), wS * 0.95, wS * 0.2);
    float dD = length(q - float2(xb, 0.5 * H)) - wS * 1.25;
    d = min(d, h3 > 0.3 ? dB : dD);
    return d;
}
#endif
