// _QebCast v0.5.3 geometry and timeline by motion (original work of this project; owner: combat family artist).
// Every motion fills the matter slots (CxSlots, ../common/QebCombat3.cginc) for THIS pixel and paints its own marks into
// `pre` (under the matter) and `post` (over it). The matter is drawn once per component by cx_paintMatter.
// Common timeline (E3, contract section 8): anticipation (gather at the caster, 15-25 %) -> release -> travel -> impact
// on the TRUE cells of the mask (<= 0.1 s window) -> secondary -> residue / dissipation (1.5-3x the expansion).
//
// Round 2 (SLICE_REVIEW.md 3.2 / 4.2): the anticipation is the matter's OWN gathering motion (fire: embers sucked in over
// heat shimmer; ice / crystal: frost creeping inward and needles converging; liquids: droplets coalescing inside
// contracting ripples; airy matters: streaks spiralling in; earth / bone / gold / nature: grit rising round a cracking
// floor; void / gravity / shadow / maw: light bending into a pinhole; lightning: crackling arcs), requested by every motion
// and painted ONCE by cs_gatherPaint; eruption sites are scattered off the mask rows and staggered in a radial wave,
// the outer ones leaning outward, over radial fractures (earth: lit stone pillars rising and sinking, debris, rolling
// dust); the front starts at the caster's side and travels with a foam crest, spray and caustics; the beam's stream has
// turbulent edges and stepped flow; the cone's front breaks into tongues over black smoke volumes.
//
// Fix round (CATALOGUE_REVIEW.md 3.1 / 4.1): no disc over the caster of a beam / link (the stream starts at the edge of
// the sprite and the matter's own body flares there for the first 0.1 of the stream, throwing its fragments); braided
// filaments in a light / holy core; a swarm is a flock of 3 broad streams with a collective turning shape and time's
// vortex is stepped sand arms with afterimages (no dial over the area); a soul burst haunts only the struck cells;
// space's law pattern fills the area with its sliding strips (no lattice of law lines); the cone's alignment ornament
// lives in the jet's frame (no outline diamond, nothing behind the caster) and its far rim has a few long tongues;
// compound breaths / novas with a faceted matter2 show it as its own crust and prisms; fire / intense novas carry a
// white-yellow core band; the descend column is a bundle of ragged shafts with falling motes; claw = three rakes.
#ifndef QEB_CAST3_INCLUDED
#define QEB_CAST3_INCLUDED

struct CsIn
{
    float2 p;       // iso position around the caster (O)
    float2 pt;      // iso position around the aim (T)
    float2 ot;      // iso vector O -> T
    float L;        // its length
    float2 dir;     // its direction
    float u;        // event progress
    float imp;      // importance 0..1
    float S;        // size factor (stage, power)
    float Rm;       // area radius at the aim (centre to outline of the mask, iso)
    float RmO;      // area radius at the caster (self novas)
    float dm;       // signed distance to the area's outline (inside > 0); -8 without a mask
    float area;     // soft coverage of the area (the mask, or a disc of Rm round the aim)
    float order;    // mask a: order in which the area is reached (0..1)
    float lines;    // mask g: pattern lines of the area
    float seed;
    float lab;      // lab-only concept switch (_QLab.x); 0 in the game
};

// stepped shape time (rule 2.14): 12 Hz, frozen in reduced motion
float cs_ts() { return Q_CALM > 0.5 ? 0.0 : qm_stepTime(_T, 12.0); }

// radial fractures from a centre (eruptions, the earth gather): n jagged cracks out to len (each jittered), grown to
// `reach`; returns the distance to the nearest crack line (iso units) and its id
float cs_fractures(float2 q, float n, float len, float reach, float seed, out float id)
{
    float ga = atan2(q.y, q.x), gr = length(q);
    float a0 = q_hash1(seed * 0.7) * 6.2832;
    float k = floor((ga - a0) / 6.2832 * n + 0.5);
    float h = q_hash1(k * 5.1 + seed);
    float ca = (k + (h - 0.5) * 0.5) / n * 6.2832 + a0;
    // the crack wanders: its angle drifts with the radius (two octaves), so it is a jagged line, never a spoke
    float wob = 0.22 * (q_noise(float2(gr * 2.3, k * 7.7 + seed)) - 0.5) + 0.09 * (q_noise(float2(gr * 7.1, k * 3.3)) - 0.5);
    float da = ga - ca - wob;
    da = da - 6.2832 * floor(da / 6.2832 + 0.5);
    float L = len * lerp(0.6, 1.0, q_hash1(k * 9.3 + seed * 0.3));
    id = k;
    return max(abs(sin(da)) * gr, max(gr - min(L, reach), -gr + 0.05));
}

// ------------------------------------------------------------------------------------------------ anticipation
// Every motion REQUESTS its gather (where, when, how wide); cs_gatherPaint draws it once per pixel after the motion.
static float2 csGq; static float csGu0, csGu1, csGR, csGon;
void cs_gather(float2 g, float u0, float u1, float R) { csGq = g; csGu0 = u0; csGu1 = u1; csGR = R; csGon = 1.0; }
// how a matter gathers (see the file header)
int cs_gatherKind(int m)
{
    if (m == QM_FIRE) return 1;
    if (m == QM_ICE || m == QM_CRYSTAL) return 2;
    if (m == QM_WATER || m == QM_GEL || m == QM_ACID || m == QM_POISON) return 3;
    if (m == QM_WIND || m == QM_SOUL || m == QM_MIND || m == QM_SPACE || m == QM_TIME || m == QM_FORCE || m == QM_LIGHT) return 4;
    if (m == QM_EARTH || m == QM_BONE || m == QM_GOLD || m == QM_NATURE || m == QM_SWARM) return 5;
    if (m == QM_VOID || m == QM_GRAVITY || m == QM_SHADOW || m == QM_MAW || m == QM_DISINT) return 6;
    return 7;
}
// spiral arms (airy gathers, the light bent into a pinhole): distance to the nearest of n arms of a log spiral
float cs_spiral(float2 g, float n, float twist, float spin)
{
    float r = max(length(g), 1e-3);
    float ph = atan2(g.y, g.x) + twist * log(r) + spin;
    float seg = 6.2832 / n;
    return abs(frac(ph / seg) - 0.5) * seg * r;
}
void cs_gatherPaint(inout CxSlots s, inout QmPaint pre, inout QmPaint post, inout float2 warp, float u, float seed, int m)
{
    [branch] if (csGon < 0.5) return;
    float x = qm_win(u, csGu0, csGu1);
    float on = step(csGu0, u) * (1.0 - qm_win(u, csGu1, csGu1 + 0.06));
    float2 g = csGq; float R = csGR;
    float r = length(g);
    [branch] if (on <= 0.0 || r > R + 0.8) return;
    int k = cs_gatherKind(m);
    float tq = cs_ts();
    float ang = atan2(g.y, g.x);
    float reg = on * qm_soft(r - R, 0.4);
    // the matter condenses at the core: its OWN body (a flame knot, a water globe, a crystal seed, a dust knot, a dark
    // pinhole), wobbling for liquids; it takes the body slot only where the motion's own body is weaker
    float rc = 0.1 + 0.26 * qm_gather(x);
    float rcw = rc * (1.0 + (k == 3 ? 0.18 * sin(ang * 3.0 + u * 40.0 * (1.0 - Q_CALM)) : 0.0));
    float core = qm_soft(r - rcw, 0.1) * on * (0.35 + 0.65 * x);
    if (core > s.bDens * s.bW)
    {
        s.bP = g; s.bDir = float2(0.0, -1.0); s.bDens = core; s.bScale = 0.3 + 0.2 * x; s.bAge = 0.12 + 0.3 * x; s.bW = 1.0;
    }
    // the matter's own particle species converge / swirl / rise (dark matters bend light instead: no mote lattice)
    [branch] if (k != 6)
    {
        s.aP = g; s.aReg = max(s.aReg, reg * (0.35 + 0.65 * x));
        s.aMo = k == 4 ? 2.0 : (k == 5 ? 0.0 : 3.0);
    }
    [branch] if (k == 1)
    {
        // fire: heat shimmer over a warm under-glow, embers sucked inward (the accent field above)
        float sh = 0.014 * x * on * qm_soft(r - 0.9 * R, 0.4);
        warp += float2(sin(g.y * 17.0 - tq * 47.0), cos(g.x * 13.0 + tq * 39.0)) * sh;
        qm_emit(pre, cx_col(0.5), 0.2 * x * on * qm_soft(r - (0.45 + 0.35 * x), 0.45));
    }
    else [branch] if (k == 2)
    {
        // ice / crystal: frost creeps inward from the rim of the gather (the matter's ground layer, an annulus whose inner
        // edge closes on the core) and faceted needles converge on it
        float inner = lerp(0.85 * R, rc + 0.08, qm_gather(x));
        float gi = on * qm_soft(r - 0.85 * R, 0.25) * (1.0 - qm_soft(r - inner, 0.12));
        if (gi > s.gIn * s.gW) { s.gP = g; s.gIn = gi; s.gScale = R; s.gW = 0.85; }
        float n = 7.0, a0 = q_hash1(seed) * 6.2832;
        float kk = floor((ang - a0) / 6.2832 * n + 0.5);
        float ac = kk / n * 6.2832 + a0;
        float2 d = float2(cos(ac), sin(ac));
        float2 l = float2(dot(g, d), dot(g, float2(-d.y, d.x)));
        float rn = lerp(0.8 * R, rc + 0.04, qm_gather(x)), hl = 0.28 + 0.1 * q_hash1(kk + seed);
        float dN = qm_sdTriangle(float2(rn + hl - l.x, l.y), 0.05, hl);
        cx_facet(post, dN, l.y < 0.0 ? -1.0 : 1.0, kk, on * saturate(x * 3.0), m == QM_CRYSTAL ? 1.0 : 0.2, 0.1);
    }
    else [branch] if (k == 3)
    {
        // liquids: two ripple rings contract onto the core, droplets coalesce (accent field, inward)
        [unroll] for (int i = 0; i < 2; i++)
        {
            float ph = frac(x * 1.6 + i * 0.5);
            float rr = R * (1.0 - ph) + rc;
            float dR = abs(length(g * float2(1.0, 1.25)) - rr) - 0.012;
            float a = on * sin(ph * 3.1416) * 0.6;
            qm_underStroke(pre, dR, 0.012, 0.3 * a, float3(0.04, 0.06, 0.08));
            qm_over(post, cx_col(0.78), qm_fill(dR) * a);
        }
    }
    else [branch] if (k == 4)
    {
        // airy: three arms of translucent streaks spiral in, broken into dashes, faster near the core
        float dS = cs_spiral(g, 3.0, 2.2, -tq * 9.0 - x * 5.0);
        float gap = smoothstep(0.35, 0.6, q_noise(float2(r * 4.0 - tq * 6.0, ang * 2.0 + seed)));
        float a = on * x * 0.6 * gap * saturate((r - rc) / 0.3) * qm_soft(r - R, 0.3);
        qm_underStroke(pre, dS, 0.012, 0.25 * a, float3(0.05, 0.06, 0.07));
        qm_over(post, cx_col(0.72), q_strokeA(dS, 0.9 * q_px() + 0.008) * a);
    }
    else [branch] if (k == 5)
    {
        // earth-like: the floor cracks radially round the caster, grit rises (accent field, rising)
        float id;
        float dC = cs_fractures(g * float2(1.0, 1.3), 6.0, R, R * saturate(x * 1.4), seed + 3.0, id);
        qm_shadeMap(pre, on * 0.8 * q_strokeA(dC, 0.7 * q_px()), float3(0.05, 0.035, 0.03));
        qm_over(pre, cx_col(0.75), on * 0.45 * q_strokeA(dC - 1.5 * q_px(), 0.5 * q_px()));
        qm_shadeMap(pre, on * 0.18 * x * cx_vignette(g, R, seed, u), float3(0.06, 0.04, 0.04));
    }
    else [branch] if (k == 6)
    {
        // dark matters: the light round the caster bends into a pinhole: the map lenses inward, a dark point grows,
        // thin arcs of the matter's rim light spiral into it (no motes)
        warp += -(r > 1e-3 ? g / r : 0.0) * 0.2 * x * on * exp(-r / max(0.45 * R, 0.2)) * saturate(r / 0.15);
        qm_shadeMap(pre, on * (0.45 + 0.5 * x) * qm_soft(r - (0.06 + 0.2 * x), 0.1), cx_col(0.0));
        qm_shadeMap(pre, on * 0.3 * x * qm_soft(r - 0.9 * R, 0.5) * saturate(1.0 - r / R), cx_col(0.02));
        float dS = cs_spiral(g, 2.0, -3.0, tq * 7.0 + x * 6.0);
        float a = on * x * saturate((r - 0.12 - 0.2 * x) / 0.25) * qm_soft(r - 0.9 * R, 0.3) * smoothstep(0.3, 0.6, q_noise(float2(r * 3.0 + tq * 4.0, seed)));
        qm_emit(post, cx_col(0.85), q_strokeA(dS, 0.6 * q_px() + 0.004) * a * 0.9);
    }
    else
    {
        // lightning: crackling arcs leap from the rim to the core and flicker (re-struck at 15 Hz)
        float n = 5.0, a0 = q_hash1(seed) * 6.2832;
        float kk = floor((ang - a0) / 6.2832 * n + 0.5);
        float fl = floor(_T * 15.0);
        float vis = step(q_hash1(kk * 3.1 + fl * 1.7 + seed), 0.55) * (1.0 - Q_CALM * 0.6);
        float ac = kk / n * 6.2832 + a0 + 0.35 * (q_hash1(kk + fl) - 0.5);
        float2 d = float2(cos(ac), sin(ac));
        float2 l = float2(dot(g, d), dot(g, float2(-d.y, d.x)));
        float jag = 0.09 * (q_noise(float2(l.x * 9.0, kk * 5.0 + fl * 3.3)) - 0.5) * l.x;
        float dA = max(abs(l.y - jag) - 0.01, max(rc - l.x, l.x - lerp(R, 0.6 * R, x)));
        float a = on * x * vis;
        qm_underStroke(pre, dA, 0.012, 0.4 * a, float3(0.04, 0.04, 0.08));
        qm_emit(post, cx_col(0.9), q_strokeA(dA, 0.6 * q_px()) * a);
    }
}

// the matter's landing on the true cells: impact at the aim, residue over the area, the area's outline in the matter's
// own border (frost crust, ember bed, foam, stones...), fragments over the area
void cs_land(inout CxSlots s, CsIn I, float uI, float iScale, float iW)
{
    // airy matters stay mostly translucent: their impact (a vortex of streamlines) is drawn lighter
    float airy = cx_airy(qm_matter1());
    s.iP = I.pt - float2(0.0, 0.4 * iScale);
    s.iAge = cx_impAge(I.u, uI - 0.04, uI, 0.14);                  // a short charge on the true cells, then the hit
    s.iScale = iScale; s.iW = iW * step(uI - 0.04, I.u) * (1.0 - 0.35 * airy);
    float after = qm_win(I.u, uI, uI + 0.12);
    s.gP = I.pt; s.gScale = max(I.Rm + 0.6, 1.2);
    s.gIn = after * I.area * (1.0 - 0.6 * qm_win(I.u, 0.82, 1.0)); s.gW = 0.9 * (1.0 - 0.5 * airy);
    s.rP = I.pt; s.rScale = max(I.Rm, 1.0);
    s.rD = I.dm; s.rW = 0.75 * qm_win(I.u, uI + 0.02, uI + 0.12) * (1.0 - qm_win(I.u, 0.6, 0.85)) * step(-7.0, I.dm);
    s.pP = I.pt; s.pScale = max(I.Rm, 1.0); s.pDir = float2(0.0, -1.0);
    s.pReg = qm_win(I.u, uI, uI + 0.08) * (1.0 - qm_win(I.u, 0.8, 1.0)) * max(I.area, qm_soft(length(I.pt) - 1.4, 0.5));
}
// flow direction of a matter's body in a moving shape: rising matters keep rising, the others follow the motion
float2 cs_flow(int m, float2 motionDir)
{
    bool rises = m == QM_FIRE || m == QM_SOUL || m == QM_LIGHT || m == QM_SHADOW || m == QM_POISON;
    return rises ? float2(0.0, -1.0) : motionDir;
}
// the landing's core is filled with the matter's body for its first frames (a large impact otherwise starts as a hollow
// ring for 2-3 frames: slice review, fire projectile)
void cs_coreFill(inout CxSlots s, CsIn I, float uI, float rad)
{
    float k = qm_win(I.u, uI - 0.01, uI + 0.03) * (1.0 - qm_win(I.u, uI + 0.1, uI + 0.3));
    float d = qm_soft(length((I.pt - float2(0.0, -0.15)) * float2(1.0, 1.35)) - rad * (0.5 + 0.5 * qm_win(I.u, uI, uI + 0.08)), 0.3) * k;
    if (d > s.bDens * s.bW) { s.bP = I.pt; s.bDir = float2(0.0, -1.0); s.bDens = d; s.bScale = rad; s.bAge = 0.2 + qm_win(I.u, uI, 1.0) * 0.5; s.bW = 0.9; }
}

// ------------------------------------------------------------------------------------------------ flock / sand vortex
// (fix round, CATALOGUE_REVIEW 4.1 hivemind / time.p) a swarm is a FLOCK with a collective shape: 3 broad streams of the
// matter spiralling round a drifting, breathing envelope that turns as one (converge = 1: the streams wind inward onto
// the aim and the envelope tightens, a bite; 0: the cloud circles over the area). Time's vortex is falling SAND in 4
// thin arms that turn in 8 Hz steps, its last two positions left as fading afterimages (no dial over the area). The body
// slot takes the streams (the matter texture turns with them); the ground, rim and loose fragments are thinned.
void cs_flock(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, int m, float uI, float converge)
{
    bool sand = m == QM_TIME;
    float mv = 1.0 - 0.9 * Q_CALM;
    float x = qm_win(I.u, 0.06, 0.9);
    float spin = mv * (sand ? 5.5 : 4.0) * x;
    if (sand && Q_CALM < 0.5) spin = floor(spin * 2.2) / 2.2;            // 8 Hz-like steps (time holds between)
    float Rf = I.Rm + 0.5;
    float tight = lerp(1.0, 0.45, converge * q_easeIn(qm_win(I.u, 0.1, uI + 0.1)));
    float2 off = (sand ? 0.0 : 0.3) * Rf * float2(cos(I.u * 3.0 + I.seed), 0.6 * sin(I.u * 2.3 + I.seed)) * (1.0 - converge * 0.7);
    float2 q = I.pt - off;
    float r = length(q * float2(1.0, 1.25));
    float env = qm_soft(r - Rf * tight * (0.85 + 0.15 * sin(I.u * 9.0 * mv + atan2(q.y, q.x) * 2.0)), 0.45);
    float n = sand ? 4.0 : 3.0, tw = sand ? 2.4 : (1.3 + 1.2 * converge), wid = sand ? 0.22 : 0.42 * max(Rf * tight, 0.8) * 0.7;
    float arms = cx_arms(q * float2(1.0, 1.25), n, tw, -spin, wid, I.seed);
    float live = qm_win(I.u, 0.04, 0.14) * (1.0 - qm_win(I.u, 0.78, 0.98));
    float dens = arms * env * live;
    // the matter's texture turns with the streams (rotated coordinates), so the mites / grains flow round the centre
    float sp = 0.6 * spin;                                                // rigid: a differential turn sheared the mites into stripes
    s.bP = q_rot(I.pt, sp); s.bDir = float2(0.0, -1.0); s.bScale = max(0.4 * Rf, 0.6); s.bDens = dens; s.bAge = x; s.bW = 1.0;
    // a dark under-shade along each stream (its volume), so a stream reads as a mass on any map
    qm_shadeMap(pre, 0.22 * dens, float3(0.05, 0.04, 0.03));
    [branch] if (sand)
    {
        // the two last positions of the arms, fainter each (afterimages), and a short partial dial only at the impact
        float a1 = cx_arms(q * float2(1.0, 1.25), n, tw, -(spin - 0.45), wid, I.seed);
        float a2 = cx_arms(q * float2(1.0, 1.25), n, tw, -(spin - 0.9), wid, I.seed);
        float ek = env * live * (1.0 - Q_CALM) * (1.0 - arms);
        qm_over(pre, cx_col(0.62), ek * (0.32 * a1 + 0.14 * a2 * (1.0 - a1)));
        s.gW = 0.0; s.rW = 0.0; s.iScale *= 0.55; s.iW *= 0.8;
    }
    else { s.gW *= 0.3; s.rW = 0.0; s.pReg *= 0.3; }
}

// ------------------------------------------------------------------------------------------------ 1 burst / 12 bite
void cs_burst(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, int m)
{
    float uI = 0.24;
    // airy matters gather in a tight knot at the aim (a law-sized spiral of streaks read as concentric pale rings)
    cs_gather(I.pt, 0.02, uI, cx_airy(m) > 0.5 ? min(I.Rm + 1.0, 1.6) : I.Rm + 1.0);
    cs_land(s, I, uI, (1.5 + 0.35 * I.Rm) * I.S, 1.0);
    cs_coreFill(s, I, uI, 0.5 + 0.2 * I.Rm);
    [branch] if (m == QM_SOUL)
    {
        // (fix round, CATALOGUE_REVIEW 4.1 ghost.p) a soul burst haunts the STRUCK cells: wisps rise from them, the
        // ghost-fire flares at the aim; no mist wash, no border ring, no fill of the whole area
        s.gW = 0.0; s.rW = 0.0;
        s.pReg = 0.6 * min(s.pReg, I.area * qm_win(I.u, uI, uI + 0.08) * (1.0 - qm_win(I.u, 0.82, 1.0)));
        s.iScale = min(s.iScale, 1.4 * I.S);
        s.bDens *= 0.6;
    }
    [branch] if (m == QM_SWARM) cs_flock(s, pre, post, I, m, uI, 1.0);
}

// ------------------------------------------------------------------------------------------------ 2 projectile / 3 lob
// Concept A (default, chosen): a COMET - the matter's projectile head (fireball, javelin, water ball, boulder...) with
// its trail streaming behind and a wake of the matter's particles along the path.
// Concept B (lab only, _QLab.x = 1): a SERPENT BOLT - the head swims on a sinuous path that decays into the target,
// its body a tapering tube of the matter braided by a second strand (no soot slab behind it: the tube's under-stroke is
// a thin line along the strand, never a band).
void cs_projectile(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, int m, float lob)
{
    float u0 = 0.16, uI = 0.5;
    cs_gather(I.p, 0.0, u0, 1.3);
    float go = qm_accel(qm_win(I.u, u0, uI));
    float L = max(I.L, 0.5);
    float xh = L * go;
    float2 l = cx_loc(I.p, I.dir);                         // x along O->T, y across
    float serp = step(0.5, I.lab) * (1.0 - lob);
    float A = 0.55 * serp, lam = L / 1.6;
    // path y(x): the serpent's sine decaying into the target; the lob's apex (screen-up, applied below in world)
    float yx = A * sin(6.2832 * l.x / lam) * sin(3.1416 * saturate(l.x / L));
    float slope = A * 6.2832 / lam * cos(6.2832 * l.x / lam) * sin(3.1416 * saturate(l.x / L));
    float yh = A * sin(6.2832 * xh / lam) * sin(3.1416 * saturate(xh / L));
    float sh = A * 6.2832 / lam * cos(6.2832 * xh / lam) * sin(3.1416 * saturate(xh / L));
    float lift = 1.6 * lob * 4.0 * go * (1.0 - go);        // lob: apex 1.6 cells above the line
    float2 head = cx_wld(float2(xh, yh), I.dir) - float2(0.0, lift);
    float2 tgL = normalize(float2(1.0, sh));
    float2 tg = normalize(cx_wld(tgL, I.dir) - float2(0.0, lob * 1.6 * 4.0 * (1.0 - 2.0 * go) / L));
    float2 nm = float2(-tg.y, tg.x);
    float flying = step(u0, I.u) * (1.0 - qm_win(I.u, uI, uI + 0.03));
    // trail coordinates bent along the path (exact for the comet and the lob, along the sine for the serpent)
    float2 rel = I.p - head;
    float back = serp > 0.5 ? (xh - l.x) * sqrt(1.0 + slope * slope) : -dot(rel, tg);
    float across = serp > 0.5 ? (l.y - yx) / sqrt(1.0 + slope * slope) : dot(rel, nm);
    float tl = max(min(xh, 3.2), 0.4);
    s.tP = -tg * back + nm * across; s.tDir = tg;
    s.tAlong = back / tl; s.tAcross = across; s.tScale = (0.55 + 0.2 * I.imp) * I.S; s.tAge = go;
    s.tW = flying;
    // the head: a hot core of the matter, stretched along the flight, under-stroked (it reads whatever the variant)
    float2 hq = float2(dot(rel, tg), dot(rel, nm));
    float dH = length(hq * float2(hq.x < 0.0 ? 0.55 : 1.0, 1.0)) - (0.17 + 0.05 * I.imp) * I.S;
    qm_underStroke(pre, dH, 0.05, 0.5 * flying, float3(0.06, 0.03, 0.03));
    qm_over(post, cx_col(0.72), flying * qm_fill(dH));
    qm_over(post, cx_col(0.9), flying * qm_fill(dH + 0.07 * I.S));
    qm_emit(post, cx_col(0.85), flying * 0.5 * qm_soft(dH, 0.12));
    // the serpent's body: a tube along the path behind the head, braided by a second strand (phase-shifted)
    [branch] if (serp > 0.5)
    {
        float y2 = -0.6 * yx;
        float bk = saturate(back / 3.0);
        float rad = lerp(0.3, 0.06, bk) * I.S;
        float dT = min(abs(l.y - yx), abs(l.y - y2) + 0.08) - rad;
        dT = max(dT, max(-back, back - 3.0));
        s.bP = I.p - head; s.bDir = -tg; s.bDens = cx_dens(dT, 0.12) * flying; s.bScale = 0.6 * I.S; s.bAge = go; s.bW = 0.9;
        float dU = abs(l.y - yx) - rad;
        qm_underStroke(pre, max(dU, max(-back, back - 3.0)), 0.015, 0.35 * flying * (1.0 - bk), float3(0.06, 0.04, 0.05));
    }
    // the lob's shadow on the ground, growing as the head falls
    [branch] if (lob > 0.5)
    {
        float2 gpos = cx_wld(float2(xh, 0.0), I.dir) + float2(0.0, 0.3);
        float dS = length((I.p - gpos) * float2(1.0, 2.2)) - (0.2 + 0.25 * go);
        qm_shadeMap(pre, flying * 0.5 * qm_soft(dS, 0.15), float3(0.04, 0.03, 0.04));
    }
    // a wake of the matter's particles along the travelled path (comet), fading behind
    float tube = qm_soft(abs(across) - 0.45, 0.3) * step(0.0, back) * saturate(1.0 - back / 4.0);
    s.pP = I.p - head; s.pDir = -tg; s.pScale = 0.6 * I.S;
    s.pReg = tube * step(u0, I.u) * (1.0 - qm_win(I.u, uI + 0.05, uI + 0.25));
    CxSlots keep = s;
    cs_land(s, I, uI, (1.35 + 0.3 * I.Rm) * I.S, 1.0);
    // keep the wake where the landing's fragments are not stronger
    if (keep.pReg > s.pReg) { s.pP = keep.pP; s.pDir = keep.pDir; s.pScale = keep.pScale; s.pReg = keep.pReg; }
    cs_coreFill(s, I, uI, 0.45 + 0.2 * I.Rm);
}

// ------------------------------------------------------------------------------------------------ 4 beam / 8 link / 21 chain
// beam: the stream strikes from the caster to the aim, sustains with surface flow and thins from the caster's end;
// link: matter flows from the caster to the aim (departure burst -> flow -> arrival bloom -> the path erodes).
// The stream is never a smooth tube: its two edges are licked independently by stepped noise (tongues), its density is
// streaked by a stepped flow along the axis, the edges are darker than the core (and rose-tinted on the holy variant)
void cs_beam(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, int m, float link)
{
    float u0 = lerp(0.2, 0.15, link), uS = lerp(0.25, 0.7, link), uE = lerp(0.75, 0.8, link);
    // the gather sits just ahead of the caster's sprite (it never covers the caster: contract 2.6)
    cs_gather(I.p - I.dir * 0.72, 0.0, u0, 1.2);
    float L = max(I.L, 0.6);
    float xf = L * (link > 0.5 ? q_easeInOut(qm_win(I.u, u0, uS)) : q_easeOut(qm_win(I.u, u0, uS)));
    float xs = L * q_easeIn(qm_win(I.u, uE, 1.0));
    float2 l = cx_loc(I.p, I.dir);
    float tq = cs_ts();
    float wob = 0.05 * sin(l.x * 3.1 - I.u * 25.0 * (1.0 - Q_CALM));
    float rb = (0.3 + 0.12 * I.imp + 0.05 * I.S) * lerp(1.0, 0.75, link) * (1.0 - 0.6 * qm_win(I.u, uE, 1.0));
    // licked edges: each side has its own stepped noise (tongues streaming along the flow)
    float side = l.y + wob > 0.0 ? 1.0 : -1.0;
    float lick = q_noise(float2(l.x * 2.4 - tq * 10.0, side * 4.3 + I.seed));
    float rbe = rb * (0.62 + 0.62 * lick);
    // (fix round, CATALOGUE_REVIEW 3.1) no disc over the caster: the stream starts at the edge of the caster's sprite
    // (mouth 0.42 cells out) and its OWN matter flares there for the first 0.1 of the stream (fire tongues, a water spray
    // crown, a wind curl, soul wisps: the matter's licked edges at up to 2.3x the stream's width), then narrows
    float mouthX = 0.42;
    float flare = qm_win(I.u, u0, u0 + 0.03) * (1.0 - qm_win(I.u, u0 + 0.05, u0 + 0.12));
    float fw = 1.0 + 1.3 * flare * saturate(1.0 - (l.x - mouthX) / 1.2);
    float d = max(abs(l.y + wob) - rbe * fw * (0.75 + 0.25 * saturate(l.x / 1.5)), max(max(xs, mouthX) - l.x, l.x - xf));
    float on = step(u0, I.u);
    float mid = 0.5 * (xs + xf);
    s.bP = I.p - I.dir * mid; s.bDir = cs_flow(m, I.dir); s.bScale = max(0.5 * (xf - xs), 0.3);
    if (m == QM_FIRE || m == QM_LIGHT) s.bDir = I.dir;      // a jet: the tongues stream along the beam
    // stepped flow: density streaks travelling along the stream
    float flow = q_noise(float2(l.x * 1.6 - tq * 12.0, l.y * 4.0 + I.seed));
    s.bDens = cx_dens(d, 0.16) * on * (0.55 + 0.45 * smoothstep(0.3, 0.7, flow)) * smoothstep(0.3, 0.5, length(I.p)); s.bAge = qm_win(I.u, u0, 1.0); s.bW = 1.0;
    // a dark under-stroke along the stream (rule 2.9), darker edges, the muzzle at the caster
    float live = on * (1.0 - qm_win(I.u, 0.85, 1.0));
    qm_underStroke(pre, d, 0.05, 0.4 * live, float3(0.06, 0.04, 0.06));
    qm_shadeMap(pre, 0.35 * live * q_strokeA(d + 0.03, 0.035), cx_col(0.05));
    float holy = (qm_variant1() == QV_HOLY) ? 1.0 : 0.0;
    qm_over(post, lerp(cx_col(0.35), float3(0.86, 0.42, 0.44), 0.55 * holy), live * 0.5 * q_strokeA(d + 0.045, 0.025) * (0.5 + 0.5 * holy));
    // a light / holy core is never smooth cream: three braided filaments of a deeper tone (rose on holy) wind through it
    // and beads of brighter light travel along them in steps (fix round, CATALOGUE_REVIEW tech-holy-beam)
    [branch] if ((m == QM_LIGHT || holy > 0.5) && live > 0.0 && d < 0.02)
    {
        float dF = 1e5, bead = 0.0;
        [unroll] for (int k = 0; k < 3; k++)
        {
            float yk = rbe * 0.55 * sin(l.x * 2.6 - tq * 14.0 + k * 2.1);
            float dk = abs(l.y + wob - yk) - 0.012;
            dF = min(dF, dk);
            bead = max(bead, qm_fill(length(float2(frac((l.x - tq * 1.6 + k * 0.37) / 0.7) - 0.5, (l.y + wob - yk) / 0.7)) * 0.7 - 0.035));
        }
        float inS = qm_fill(d + 0.03);
        qm_over(post, lerp(cx_col(0.38), float3(0.72, 0.3, 0.34), 0.55 * holy), live * inS * 0.6 * q_strokeA(dF, 0.7 * q_px()));
        qm_over(post, cx_col(0.5), live * inS * 0.22 * smoothstep(0.55, 0.8, flow));
        qm_emit(post, cx_col(0.95), live * inS * bead * 0.55);
    }
    // the landing belongs to the STREAM, not to the law's whole pattern of cells: a beam's mask can span the whole path
    // (its outline radius at the aim reaches 6 cells), which drew a pale field of the matter round everything; the impact,
    // residue and fragments are sized from the stream and kept to a disc round the aim
    CsIn J = I;
    J.Rm = min(I.Rm, 1.0);
    J.area = min(I.area, 1.0) * qm_soft(length(I.pt * float2(1.0, 1.2)) - 1.1, 0.4);
    cs_land(s, J, uS, (1.15 + 0.25 * I.imp) * I.S, 1.0);
    // scorch / wet / frost residue along the stream too
    s.rW = 0.0;
    s.gIn = max(s.gIn, qm_win(I.u, uS, uS + 0.1) * (1.0 - qm_win(I.u, 0.85, 1.0)) * cx_dens(d - 0.15, 0.2) * 0.8);
    s.pReg *= qm_soft(length(I.pt) - 1.6, 0.5);
    s.gP = I.pt;
    // the muzzle throws the matter's own fragments forward while it flares (embers, spray, grit, wisps)
    float2 mzc = I.p - I.dir * 0.95;
    float mzP = flare * qm_soft(length(mzc) - 0.55, 0.3) * step(mouthX, l.x);
    if (mzP > s.pReg) { s.pP = mzc; s.pDir = I.dir; s.pScale = 0.6; s.pReg = mzP; }
}

// ------------------------------------------------------------------------------------------------ 5 cone / breath
// inhale (the matter drawn into the mouth), exhale (a jet of the matter advancing to the cone's edge, density falling
// with distance; its front broken into tongues of the matter's rim, rolling smoke volumes inside), linger (residue)
void cs_cone(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, int m)
{
    float u0 = 0.2, u1 = 0.62;
    cs_gather(I.p - I.dir * 0.4, 0.0, u0, 1.6);
    float r = length(I.p);
    float Rc = clamp(I.L, 3.0, 7.0);
    float tq = cs_ts();
    float rf = Rc * q_easeOut(qm_win(I.u, u0, u1)) + 0.3;
    float ang = acos(clamp(dot(I.p / max(r, 1e-3), I.dir), -1.0, 1.0));
    float cone = I.dm > -7.0 ? I.area : qm_soft((ang - 0.55) * r, 0.25);
    // the front is not an arc: tongues of different lengths lick ahead of it (stepped noise along the arc)
    float sa = atan2(I.p.y, I.p.x);
    // fix round (CATALOGUE_REVIEW tech-demonic-cone: the far rim read as a comb): a few long tongues of very different
    // lengths (low angular frequency), most of the rim bare
    float tn = q_noise(float2(sa * 3.2 + I.seed, tq * 4.0));
    float tongue = 1.7 * (tn - 0.42) * saturate(rf / 2.0);
    // the front exists only as separate tongues (gaps between them), never as one continuous band
    float tGap = smoothstep(0.5, 0.62, q_noise(float2(sa * 2.2 - I.seed, 1.7 + tq * 1.5)));
    float rfT = rf + tongue;
    float front = qm_soft(r - rfT, 0.3);
    float life = 1.0 - qm_win(I.u, 0.72, 1.0);
    s.bP = I.p - I.dir * (0.5 * Rc); s.bDir = cs_flow(m, I.dir); if (m == QM_FIRE) s.bDir = I.dir;
    // a breath is a JET, not a filled sector: dense along the axis near the mouth, billowing wider and thinner towards
    // the cone's edges and its far end (the cone's cells still all receive the matter, at lower density)
    float2 la = cx_loc(I.p, I.dir);
    float spread = 0.22 + 0.55 * max(la.x, 0.0) * (0.85 + 0.3 * q_noise(float2(la.x * 0.9 - I.u * 3.0, la.y * 0.7 + I.seed)));
    float jet = lerp(0.35, 1.0, exp(-(la.y * la.y) / (spread * spread)));
    // round 3: the body's own features at ~2 cells (tongues and licks readable), not one 3.5-cell mass
    s.bScale = 0.34 * Rc; s.bDens = cone * front * jet * (1.0 - 0.45 * saturate(r / Rc)) * life * step(u0, I.u);
    s.bAge = qm_win(I.u, u0, 1.0); s.bW = 1.0;
    // the advancing front, made of the matter's border, broken into tongues and thinner than before
    s.rP = I.p; s.rD = rfT - r; s.rScale = min(rf, 1.6); s.rW = 0.6 * cone * step(u0, I.u) * (1.0 - qm_win(I.u, u1, u1 + 0.1)) * smoothstep(0.15, 0.55, tongue) * tGap;
    // residue on the true cells after the front passed
    s.gP = I.pt; s.gScale = Rc * 0.5; s.gIn = I.area * step(r, rf) * qm_win(I.u, u0 + 0.1, u1) * (1.0 - 0.6 * qm_win(I.u, 0.85, 1.0)); s.gW = 0.9;
    s.pP = I.p - I.dir * (0.5 * Rc); s.pDir = I.dir; s.pScale = Rc * 0.4;
    // round 3: fewer fragments, carried by the jet (a lattice of embers over the whole sector read as dots)
    s.pReg = 0.3 * cone * front * jet * qm_win(I.u, u0, u0 + 0.1) * (1.0 - qm_win(I.u, 0.8, 1.0));
    // value range: rolling volumes of black smoke inside the jet (heavier for demonic and shadowed breaths)
    float dark = (qm_variant1() == QV_DEMONIC || m == QM_SHADOW) ? 1.0 : 0.55;
    float sm = qn_fbm(float2(la.x * 0.45 - I.u * 1.6 * (1.0 - 0.8 * Q_CALM), la.y * 0.55 + I.seed * 0.01));
    float smoke = smoothstep(0.5, 0.72, sm) * cone * qm_soft(r - rf + 0.4, 0.5) * step(u0 + 0.05, I.u) * saturate(r / 1.2);
    qm_shadeMap(pre, 0.25 * cone * front * life * step(u0, I.u), float3(0.08, 0.05, 0.06));
    qm_shadeMap(pre, 0.55 * dark * smoke * life, float3(0.03, 0.02, 0.025));
    qm_over(post, cx_col(0.02), 0.4 * dark * smoke * life * smoothstep(0.62, 0.8, sm));
    // a compound breath shows its second element as its own matter (fix round, CATALOGUE_REVIEW draconic.torch.s: the
    // ice of fire + ice 0.5 read as pale flecks): a crust with prisms along the cone's edges where the jet has passed, and
    // prisms of matter2 carried in the smoke over ~30 % of the jet (faceted matters2: ice, crystal, gold, bone)
    float w2 = qm_weight2();
    [branch] if (w2 >= 0.25 && cx_faceted(qm_matter2()) > 0.5 && I.u > u0)
    {
        float k2 = saturate(w2 * 2.0) * life;
        float outE = I.dm > -7.0 ? -I.dm : (ang - 0.55) * r;
        cx_crust2(post, r + sa * Rc, outE, k2 * step(r, rf) * step(0.6, r), 1.0, I.seed + 5.0);
        float2 gq = la / 0.5;
        float2 id = floor(gq);
        float h = q_hash(id + I.seed * 0.37);
        float2 f = (frac(gq) - 0.5) * 0.5;
        float2 fq = q_rot(f + float2(0.12, 0.0), (h - 0.5) * 1.2 + 0.6 * I.u * (1.0 - Q_CALM));
        float dS = qm_sdTriangle(fq, 0.045 + 0.03 * h, 0.16 + 0.12 * h);
        float onS = k2 * step(h, 0.32) * cone * front * step(0.8, r);
        qm_underStroke(post, dS, 0.012, 0.5 * onS, float3(0.04, 0.04, 0.06));
        qm_over(post, fq.y < 0.0 ? cx_col2(0.85) : cx_col2(0.45), qm_fill(dS) * onS);
    }
}

// ------------------------------------------------------------------------------------------------ 6 disc / 9 pattern / 17 vortex
// the area's cells: a telegraph on the floor (cracks, frost, ripples), then the matter erupts from the ground layer
// (disc), fills the law's pattern lines (pattern), or turns as a vortex (vortex)
void cs_area(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, int m, int mode)
{
    float uI = mode == 1 ? 0.3 : 0.24;
    cs_gather(I.p, 0.0, 0.16, 1.2);
    cs_land(s, I, uI, (1.2 + 0.25 * I.Rm) * I.S, mode == 2 ? 0.6 : 0.85);
    // telegraph: the floor layer grows from the centre outward before the eruption
    float reach = qm_win(I.u, 0.05, uI) * (I.Rm + 0.8);
    s.gIn = max(s.gIn, I.area * qm_soft(length(I.pt) - reach, 0.4) * (1.0 - qm_win(I.u, 0.85, 1.0)));
    float rise = q_easeOut(qm_win(I.u, uI - 0.02, uI + 0.08)) * (1.0 - qm_win(I.u, 0.68, 0.98));
    float dens = I.area;
    // a law pattern fills its lines, in the law's order; space fills the whole area instead (fix round, CATALOGUE_REVIEW
    // space.s: the law's lines drawn in space read as a lattice of crease lines; the space body slides strips along
    // parallel cuts over the area)
    if (mode == 1 && m != QM_SPACE) dens = saturate(I.lines * 1.4) * step(I.order, qm_win(I.u, 0.05, 0.3) * 1.05 + 0.02) * I.area;
    float2 bp = I.pt;
    [branch] if (mode == 2 && m != QM_TIME && m != QM_SWARM)
    {   // vortex: the matter's texture is sampled on rotated coordinates (inner rings turn faster)
        float r = length(I.pt);
        float sp = (1.0 - 0.9 * Q_CALM) * (I.u * 1.4 * 6.2832) / (0.6 + 0.35 * r);
        bp = q_rot(I.pt, sp);
        s.aP = I.pt; s.aReg = max(s.aReg, I.area * rise); s.aMo = 2.0;
        // a funnel of spiral streaks over the area (carried debris shows the rotation)
        float dS = cs_spiral(I.pt * float2(1.0, 1.3), 4.0, 1.6, -I.u * 9.0 * (1.0 - 0.9 * Q_CALM));
        float a = rise * I.area * 0.45 * smoothstep(0.4, 0.65, q_noise(float2(r * 3.0 - I.u * 8.0, I.seed)));
        qm_underStroke(pre, dS, 0.015, 0.25 * a, float3(0.05, 0.05, 0.07));
        qm_over(post, cx_col(0.7), q_strokeA(dS, 0.012) * a);
    }
    s.bP = bp; s.bDir = float2(0.0, -1.0); s.bScale = max(0.5 * I.Rm, 0.6); s.bDens = dens * rise * (mode == 2 ? 0.6 : 0.9); s.bAge = qm_win(I.u, uI, 1.0); s.bW = 1.0;
    [branch] if (m == QM_SWARM || (m == QM_TIME && mode == 2)) cs_flock(s, pre, post, I, m, uI, 0.0);
    // space: ONE family of parallel cuts at a time (the ground telegraph's strips hand over to the body's, the impact's
    // own cuts stay a trace; any two at once crossed into a lattice), and no border
    [branch] if (m == QM_SPACE) { s.gIn *= 1.0 - rise; s.rW = 0.0; s.iW *= 0.15; }
}

// ------------------------------------------------------------------------------------------------ 7 nova / 14 shockwave / 13 blunt
// a front of the matter expanding from the caster (nova) or the aim (shockwave): the front is the matter's rim (a ring of
// tongues, prisms, a wave crown, dust...), broken by noise, the matter's body just behind it, residue across the area
void cs_wave(inout CxSlots s, inout QmPaint pre, inout QmPaint post, inout float2 warp, CsIn I, int m, float atAim)
{
    float2 c = atAim > 0.5 ? I.pt : I.p;
    float u0 = 0.2, u1 = 0.6;
    cs_gather(c, 0.0, u0, 1.2);
    float r = length(c);
    float Rx = max((atAim > 0.5 ? I.Rm : I.RmO) + 0.5, 2.0);
    float R = Rx * q_easeOut(qm_win(I.u, u0, u1)) + 0.2;
    float on = step(u0, I.u) * (1.0 - qm_win(I.u, u1, u1 + 0.2));
    float brk = 0.35 * (q_noise(float2(atan2(c.y, c.x) * 5.0 + I.seed, cs_ts() * 4.0)) - 0.4) * saturate(R / 1.5);
    s.rP = c; s.rD = R + brk - r; s.rScale = R; s.rW = on * smoothstep(-0.25, 0.15, brk);
    s.bP = c; s.bDir = float2(0.0, -1.0); s.bScale = 0.6; s.bAge = qm_win(I.u, u0, 1.0); s.bW = 0.9;
    s.bDens = on * qm_soft(r - R - brk, 0.2) * (1.0 - qm_soft(r - (R - 0.9), 0.4)) * 0.85;
    // distortion band riding the front (off in reduced motion through qm_warpVuv)
    warp += (r > 1e-3 ? c / r : 0.0) * 0.08 * on * exp(-abs(r - R) / 0.25);
    float a = atAim > 0.5 ? 1.0 : 0.0;
    s.gP = c; s.gScale = Rx; s.gW = 0.85;
    s.gIn = step(r, R) * qm_win(I.u, u0 + 0.05, u1) * (1.0 - 0.6 * qm_win(I.u, 0.85, 1.0)) * max(I.area, qm_soft(r - Rx, 0.4));
    s.pP = c; s.pScale = Rx; s.pDir = float2(0.0, -1.0);
    s.pReg = qm_soft(abs(r - R) - 0.6, 0.3) * on;
    // fire / intense: a white-yellow core band rides just behind the front and the heat bends the map round it (fix round,
    // CATALOGUE_REVIEW kobold.p vs fire.p: the intense nova read as the plain one)
    [branch] if (m == QM_FIRE && qm_variant1() == QV_HOT && on > 0.0)
    {
        float hb = qm_soft(abs(r - (R - 0.4)) - 0.1 - 0.08 * q_noise(float2(atan2(c.y, c.x) * 4.0, cs_ts() * 3.0)), 0.12) * on * step(0.3, r);
        qm_over(post, lerp(cx_col(1.0), float3(1.0, 0.94, 0.72), 0.6), hb * 0.5);
        qm_emit(post, float3(1.0, 0.9, 0.62), hb * 0.55);
        warp += float2(sin(c.y * 15.0 - cs_ts() * 40.0), 0.0) * 0.012 * hb;
    }
    // a compound nova with a faceted matter2 (fire + crystal): crystal points grow out of the advancing front
    float w2 = qm_weight2();
    [branch] if (w2 >= 0.25 && cx_faceted(qm_matter2()) > 0.5 && on > 0.0)
        cx_crust2(post, atan2(c.y, c.x) * max(R, 1.0), r - (R + brk), saturate(w2 * 2.2) * on * smoothstep(-0.25, 0.1, brk), 1.0, I.seed + 9.0);
    // the aim of a shockwave also takes the matter's impact
    [branch] if (a > 0.5) { s.iP = I.pt - float2(0.0, 0.4); s.iAge = cx_impAge(I.u, u0 - 0.04, u0, 0.14); s.iScale = 1.3 * I.S; s.iW = 0.8 * step(u0 - 0.04, I.u); }
}

// ------------------------------------------------------------------------------------------------ 10 slash / 11 claw (technique)
// E1 at technique scale: a large crescent (two crossing blades from signature importance) sweeps across the aim; the
// matter rides it as a trail; the matter's impact, fragments and residue on the true cells
void cs_slash(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, int m, float claw)
{
    float u0 = 0.2, uI = 0.34;
    cs_gather(I.p, 0.0, u0, 1.4);
    float2 l = cx_loc(I.pt, I.dir);
    float sg = q_hash1(I.seed * 0.71) > 0.5 ? 1.0 : -1.0;
    float airy = cx_airy(m);
    float R = (1.5 + 0.35 * I.Rm) * I.S, half = 1.2, wH = (0.3 + 0.08 * I.imp) * I.S;
    float two = step(0.5, I.imp);
    float alive = step(u0, I.u) * (1.0 - qm_win(I.u, 0.66, 0.78));
    float hot = (m == QM_FIRE || m == QM_LIGHTNING || m == QM_LIGHT) ? 1.0 : 0.3;
    // dense matters: one solid crescent (a second, crossing one from signature importance). Airy matters (wind, soul,
    // mind, space, time, gravity, force): a FAN of three thin crescents of compressed air, staggered by a frame, each
    // broken into streaks, so the cut reads as moving air and never as one glassy band (diagnosis finding 22)
    // claw (fix round, CATALOGUE_REVIEW m11): THREE parallel rakes, offset across the blow, staggered by a frame each
    int n = (airy > 0.5 || claw > 0.5) ? 3 : (two > 0.5 ? 2 : 1);
    CxArc a = (CxArc)0; a.d = 1e5; float sgU = sg; float2 qa = 0.0;
    [loop] for (int k = 0; k < 3; k++)
    {
        if (k >= n) break;
        float sk = (airy < 0.5 && claw < 0.5 && k == 1) ? -sg : sg;         // a dense second blade crosses
        float fr = claw > 0.5 ? 1.0 - 0.05 * k : (airy > 0.5 ? (k == 0 ? 1.0 : (k == 1 ? 0.8 : 1.18)) : (k == 0 ? 1.0 : 0.9));
        float wk = claw > 0.5 ? 0.38 : (airy > 0.5 ? (k == 0 ? 0.42 : 0.26) : (k == 0 ? 1.0 : 0.85));
        float dl = claw > 0.5 ? 0.03 * k : (airy > 0.5 ? 0.035 * k : 0.08 * k);
        float2 q = l + (claw > 0.5 ? float2(0.0, (k - 1.0) * 0.36 * I.S) : (airy > 0.5 ? float2(0.12 * k * I.S, 0.0) : 0.0));
        CxArc b = cx_slashArc(q, wH * wk, q_easeOut(qm_win(I.u, u0 + dl, uI + dl)), q_easeOut(qm_win(I.u, 0.4 + dl, 0.66 + dl)), sk, R * fr, half * (1.0 - 0.12 * k));
        cx_bladeArc(pre, b, alive * (1.0 - 0.4 * b.along), hot, -b.across, airy);
        if (b.d < a.d) { a = b; sgU = sk; qa = float2(q.x, q.y * sk); }
    }
    float2 tg = cx_wld(float2(a.tang.x, a.tang.y * sgU), I.dir);
    s.tP = -tg * a.sBack + float2(-tg.y, tg.x) * a.across; s.tDir = tg;
    s.tAlong = a.along; s.tAcross = a.across; s.tScale = (0.7 - 0.35 * airy) * I.S; s.tAge = qm_win(I.u, u0, 0.9);
    // the trail dies out before the crescent's tail (along -> 1) and AHEAD of the head (cx_arc clamps the angle there)
    float ahead = dot(qa - a.head, a.tang);
    s.tW = step(u0, I.u) * (1.0 - qm_win(I.u, 0.7, 0.92)) * step(a.d, 1.2 * I.S) * (1.0 - 0.3 * airy) * (1.0 - smoothstep(0.55, 0.95, a.along))
         * (1.0 - smoothstep(-0.04, 0.08, ahead));
    cs_land(s, I, uI, (1.3 + 0.3 * I.Rm) * I.S, 0.85);
    [branch] if (airy > 0.5)
    {
        // airy landing: the swept area turns as a gust of streaks over the visible map (negative space), not a filled
        // disc; the matter's impact stays light (cs_land) and the residue is a few streaks
        float r = length(I.pt);
        float kL = qm_win(I.u, uI, uI + 0.08) * (1.0 - qm_win(I.u, 0.7, 0.95)) * qm_soft(r - (I.Rm + 0.6), 0.4);
        float dS = cs_spiral(I.pt * float2(1.0, 1.3), 5.0, 1.2, -I.u * 10.0 * (1.0 - 0.9 * Q_CALM));
        float a2 = kL * 0.6 * smoothstep(0.35, 0.6, q_noise(float2(r * 3.5 - I.u * 9.0, I.seed + 2.0))) * saturate(r / 0.4);
        qm_underStroke(pre, dS, 0.012, 0.2 * a2, float3(0.05, 0.06, 0.07));
        qm_over(post, cx_col(0.74), q_strokeA(dS, 0.6 * q_px() + 0.008) * a2);
        s.gW *= 0.4;
    }
}

// ------------------------------------------------------------------------------------------------ 15 eruption
// radial fractures run out from the centre (the matter's ground layer follows the fractures, so the footprint is a
// star of cracks and never a disc), then the matter erupts per true cell in a RADIAL WAVE from the centre; the sites
// are scattered off the mask's rows (jitter across the whole cell, a third of the outer ones stay cracks only) and the
// outer columns lean outward. Earth: each site is a stone pillar (lit top, a lit and a shadowed side, strata) that rises
// hard, holds and sinks; debris is thrown on arcs and a dust cloud rolls outward from the footprint.
void cs_eruption(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, float2 vuv, int m)
{
    float uI = 0.26;
    cs_gather(I.p, 0.0, 0.16, 1.2);
    cs_land(s, I, uI, 1.0, 0.0);
    bool stone = m == QM_EARTH;
    int v = qm_variant1();
    // fractures
    float fid;
    float2 fq = I.pt * float2(1.0, 1.25);
    float reach = (I.Rm + 0.9) * q_easeOut(qm_win(I.u, 0.03, uI + 0.12));
    float dF = cs_fractures(fq, 9.0, I.Rm + 0.9, reach, I.seed, fid);
    float fl = qm_win(I.u, 0.03, 0.08) * (1.0 - qm_win(I.u, 0.86, 1.0));
    qm_shadeMap(pre, fl * 0.85 * q_strokeA(dF, 0.9 * q_px() + 0.006), float3(0.04, 0.03, 0.025));
    float3 litC = cx_col(0.78);
    if (v == QV_NATURAL && stone) litC = lerp(litC, float3(0.92, 0.62, 0.28), 0.5);     // warm ochre light in the cracks
    qm_over(pre, litC, fl * 0.55 * q_strokeA(dF + 0.004, 0.5 * q_px()) * smoothstep(0.0, 0.3, length(fq)));
    // the matter's floor layer follows the fractures (a star of cracks); stone draws no polygon floor at all
    float near = qm_soft(dF - 0.2 - 0.25 * qm_win(I.u, uI, 0.6), 0.25) * qm_soft(length(fq) - (I.Rm + 0.4), 0.4);
    s.gP = I.pt; s.gScale = I.Rm + 0.6; s.gW = stone ? 0.0 : 0.9;
    s.gIn = near * qm_win(I.u, 0.04, uI + 0.1) * (1.0 - 0.6 * qm_win(I.u, 0.86, 1.0));
    // the sites
    float2 pc = q_cell(vuv);
    float2 c0 = floor(pc + 0.5);
    float best = 1e5; float2 bAnc = 0.0; float bK = 0.0, bH = 0.0, bLean = 0.0;
    [loop] for (int k = 0; k < 9; k++)
    {
        float2 cc = c0 + float2(fmod((float)k, 3.0) - 1.0, floor(k / 3.0));
        float4 mc = q_maskCell(cc);
        float h2 = q_hash(cc * 1.31 + 7.7 + I.seed * 0.017);
        float h3 = q_hash(cc * 2.17 + 1.9 + I.seed * 0.031);
        // the site's foot: anywhere in its cell (rows broken), low in the cell on average
        float2 anc = cx_iso(cc - c0) + float2(0.0, 0.3) + (float2(h2, h3) - 0.5) * float2(0.85, 0.6);
        float2 rel = cx_iso(pc - c0) - anc;
        float2 sPos = I.pt - rel;                                          // the site's position from the aim
        float kk = saturate(length(sPos * float2(1.0, 1.2)) / max(I.Rm + 0.2, 0.8));
        float inside = step(0.5, mc.r) * step(0.33 * smoothstep(0.5, 0.9, kk), h2 * 0.999);
        // lean outward (outer columns): shear the column so its top moves away from the centre
        float lean = (0.18 + 0.45 * h3) * kk * sign(sPos.x + 1e-4) * (q_hash(cc * 3.3 + I.seed) > 0.25 ? 1.0 : -0.4);
        float2 relL = float2(rel.x + lean * rel.y, rel.y);
        float dd = length(relL * float2(1.0, relL.y < 0.0 ? 0.42 : 1.6));
        if (inside > 0.5 && dd < best) { best = dd; bAnc = relL; bK = kk; bH = q_hash(cc + I.seed * 0.013); bLean = lean; }
    }
    // a radial wave: the centre first, the outline last, never in mask rows
    float del = uI + 0.24 * bK + 0.035 * bH;
    float size = (lerp(1.25, 0.6, bK) + 0.3 * bH + 0.15 * I.imp) * I.S;
    s.iP = bAnc; s.iAge = cx_impAge(I.u, del - 0.12, del, 0.14);
    s.iScale = size * (stone ? 0.7 : 1.0); s.iW = step(best, 3.0) * step(del - 0.12, I.u) * (stone ? 0.55 : 1.0);
    // debris thrown from the erupting site on ballistic arcs, and the matter's fragments
    s.pP = bAnc; s.pDir = float2(bLean, -1.0); s.pScale = size;
    s.pReg = step(best, 2.0) * qm_win(I.u, del, del + 0.05) * (1.0 - qm_win(I.u, 0.75, 0.95));
    [branch] if (stone && best < 3.0)
    {
        // a stone pillar: hexagonal prism seen from 3/4, rising hard (1-(1-x)^4), holding, sinking and crumbling
        float rise = 1.0 - pow(1.0 - qm_win(I.u, del - 0.01, del + 0.06), 4.0);
        float sink = q_easeIn(qm_win(I.u, 0.74 + 0.08 * bH, 0.97));
        float Hc = (0.6 + 0.55 * (1.0 - bK) + 0.55 * bH) * size * rise * (1.0 - sink);
        float wc = (0.2 + 0.06 * bH) * size;
        float2 q = bAnc;
        float t = saturate(-q.y / max(Hc, 1e-3));
        float wy = wc * (1.0 - 0.3 * t);                                   // tapering to the top
        float dSide = max(abs(q.x) - wy, max(q.y, -q.y - Hc));
        float2 tq = float2(q.x, (q.y + Hc) / 0.42);
        float dTop = length(tq) - wc * 0.7;
        float dBot = length(float2(q.x, q.y / 0.42)) - wc;
        float dP = min(min(dSide, dTop), dBot);
        float aP = step(0.001, Hc) * (1.0 - qm_win(I.u, 0.93, 1.0));
        // faces: left lit, front mid, right in shadow; strata lines; the top cap the brightest (warm)
        float face = q.x / max(wy, 1e-3);
        float3 cL = cx_col(0.62), cM = cx_col(0.46), cR = cx_col(0.22), cT = cx_col(0.84);
        if (v == QV_NATURAL) { cL = lerp(cL, float3(0.78, 0.55, 0.3), 0.45); cT = lerp(cT, float3(0.95, 0.72, 0.4), 0.5); cM = lerp(cM, float3(0.55, 0.38, 0.22), 0.35); }
        float3 col = face < -0.33 ? cL : (face < 0.33 ? cM : cR);
        float strata = q_strokeA(abs(frac((q.y - 0.07 * q.x) / (0.16 * size) + bH * 3.0) - 0.5) * 0.16 * size - 0.003, 0.5 * q_px());
        col *= 1.0 - 0.35 * strata;
        col = dTop < 0.0 ? cT : col;
        qm_underStroke(pre, dP, 0.01, 0.6 * aP, float3(0.05, 0.035, 0.03));
        qm_over(post, col, qm_fill(dP) * aP);
        qm_over(post, cx_col(0.08), q_strokeA(abs(face) - 0.33, 0.6 * q_px() / max(wy, 1e-3)) * step(dSide, 0.0) * step(0.0, -dTop) * aP * 0.45);
        // a shadow cast on the floor behind the pillar
        qm_shadeMap(pre, aP * 0.45 * qm_soft(length((q - float2(0.35 * Hc, 0.05)) * float2(1.0, 3.0)) - 0.5 * Hc - wc, 0.15), float3(0.04, 0.03, 0.03));
    }
    [branch] if (stone)
    {
        // rolling dust: puffs of the stone's dust colour roll outward from the footprint and thin out
        float x = qm_win(I.u, uI + 0.05, 1.0);
        float rr = length(fq);
        float Rd = I.Rm * 0.6 + (0.6 + 1.4 * x);
        float puff = smoothstep(0.45, 0.75, qn_fbm(fq * 0.5 + float2(-x * 0.8, I.seed * 0.01)));
        float band = qm_soft(abs(rr - Rd) - 0.55 * (0.4 + x), 0.4);
        float3 dust = cx_col(0.5);
        if (v == QV_NATURAL) dust = lerp(dust, float3(0.7, 0.52, 0.32), 0.45);
        qm_over(pre, dust, band * puff * 0.5 * (1.0 - x) * step(uI, I.u));
        qm_shadeMap(pre, band * puff * 0.2 * (1.0 - x), float3(0.08, 0.06, 0.05));
    }
}

// ------------------------------------------------------------------------------------------------ 16 implosion
// matter pulled from the edge to the centre (accelerating, the map lensed inward), collapse to a point, a dark beat,
// the matter's own burst and residue at the centre. Dark matters: thin arcs of light spiral in with the ring (no motes)
void cs_implosion(inout CxSlots s, inout QmPaint pre, inout QmPaint post, inout float2 warp, CsIn I, int m)
{
    float uC = 0.52;
    float R0 = I.Rm + 1.4;
    float x = qm_win(I.u, 0.04, uC);
    float r = length(I.pt);
    float rr = R0 * pow(1.0 - x, 1.5);
    float on = step(0.04, I.u) * (1.0 - qm_win(I.u, uC, uC + 0.03));
    bool darkM = cs_gatherKind(m) == 6;
    // the inflow: a ring of the matter closing in, its texture turning as it falls (rotated coordinates)
    float spin = (1.0 - 0.9 * Q_CALM) * 2.5 * x * x;
    s.bP = q_rot(I.pt, spin / (0.4 + 0.3 * r)); s.bDir = float2(0.0, -1.0); s.bScale = max(rr * 0.5, 0.4);
    s.bDens = on * qm_soft(abs(r - rr) - 0.35 - 0.3 * (1.0 - x), 0.3) * 0.9; s.bAge = x; s.bW = 1.0;
    [branch] if (!darkM) { s.aP = I.pt; s.aReg = on * qm_soft(r - R0, 0.5) * 0.55 * (1.0 - qm_soft(r - rr * 0.8, 0.3)); s.aMo = 3.0; }
    else
    {
        float dS = cs_spiral(I.pt, 3.0, -2.6, I.u * 12.0 * (1.0 - 0.9 * Q_CALM));
        float a = on * x * qm_soft(r - R0, 0.4) * saturate((r - 0.25) / 0.4) * smoothstep(0.35, 0.6, q_noise(float2(r * 2.5 + I.u * 6.0, I.seed)));
        qm_emit(post, cx_col(0.85), q_strokeA(dS, 0.6 * q_px() + 0.005) * a * 0.8);
    }
    // lensing towards the centre and the negative space it opens (rule 2.8): the ground the ring has swept is ERASED
    // (it dims behind the closing ring), and a dark core grows at the point of collapse
    warp += (r > 1e-3 ? I.pt / r : 0.0) * 0.35 * x * x * on * exp(-r / max(rr + 0.3, 0.3)) * saturate(r / 0.3);
    float swept = qm_soft(r - R0, 0.5) * (1.0 - qm_soft(r - rr, 0.35));
    qm_shadeMap(pre, on * x * 0.45 * swept, float3(0.05, 0.03, 0.06));
    qm_shadeMap(pre, on * (0.3 + 0.55 * x) * qm_soft(r - (0.2 + 0.45 * x), 0.25), float3(0.03, 0.02, 0.05));
    // the dark beat after the collapse (a ragged vignette)
    qm_shadeMap(pre, q_pulse(I.u, uC, uC + 0.01, uC + 0.04, uC + 0.07) * 0.8 * cx_vignette(I.pt, 1.4, I.seed, I.u), float3(0.03, 0.02, 0.04));
    cs_land(s, I, uC + 0.02, (1.2 + 0.25 * I.Rm) * I.S, 1.0);
    s.iP = I.pt;                                       // the burst sits at the point of collapse
    // dark matters: the burst throws dark shards with hot rims (no pale fragments)
    [branch] if (darkM)
    {
        float k = qm_win(I.u, uC + 0.01, uC + 0.05) * (1.0 - qm_win(I.u, 0.7, 0.92));
        float grow = q_easeOut(qm_win(I.u, uC, uC + 0.25));
        float side, id;
        float dSh = cx_shards(I.pt, 7.0, 0.15 + 0.9 * grow, 0.45 + 1.6 * grow, 0.09, I.seed, side, id);
        qm_underStroke(pre, dSh, 0.015, 0.5 * k, float3(0.02, 0.01, 0.03));
        qm_over(post, cx_col(side > 0.0 ? 0.1 : 0.03), qm_fill(dSh) * k);
        qm_emit(post, cx_col(0.82), q_strokeA(dSh, 0.5 * q_px()) * k * 0.8);
        s.pReg *= 0.3;
    }
}

// ------------------------------------------------------------------------------------------------ 18 descend / 19 rain
// rain: the sky darkens over the area, drops of the matter fall at hashed times (each a small descend) on the true cells
// and burst; descend: one large drop from high above, its mark on the ground first
void cs_rain(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, float2 vuv, int m, float single)
{
    float2 pc = q_cell(vuv);
    float H = lerp(3.4, 6.0, single);
    float2 fall = normalize(float2(lerp(0.22, 0.1, single), 1.0));
    // the cloud / sky darkening over the area (rule: dark, never pale), and the matter gathering in it
    float2 sky = I.pt + float2(0.0, H * 0.9);
    // round 3: a cloud-edged ellipse that ends INSIDE the rain column's reach box (|x| < Rm + 2, -9.5 < y): with a large
    // area (a descend over a law's whole pattern, Rm 6) the old ellipse ran past the box and was cut into a dark slab
    float2 cax = float2(I.Rm + 1.5, min((I.Rm + 0.6) / 1.6, (9.3 - 0.9 * H) / 1.07));
    float cr = length(sky / cax) * (1.0 + 0.12 * (q_noise(sky * 0.9 + I.seed) - 0.5));
    float cloud = smoothstep(1.0, 0.72, cr) * qm_win(I.u, 0.0, 0.18) * (1.0 - qm_win(I.u, 0.75, 0.95));
    qm_shadeMap(pre, cloud * 0.55, float3(0.06, 0.05, 0.08));
    s.aP = sky; s.aReg = cloud * 0.8; s.aMo = single > 0.5 ? 3.0 : 1.0;
    // the drops: the pixel's own column, landing cells at and below it; two drops per true cell (one for descend)
    float bestT = 1e5, bestI = 1e5; float2 tRel = 0.0, iRel = 0.0; float tProg = 0.0, iU = 0.0, iH = 0.0;
    float2 c0 = floor(pc + 0.5);
    float rows = single > 0.5 ? 5.0 : 4.0;
    [loop] for (int k = 0; k < 10; k++)
    {
        float row = floor(k * 0.5);
        if (row >= rows) break;
        float2 cc = c0 + float2(0.0, row);
        float4 mc = q_maskCell(cc);
        float isT = step(length(cc - floor(q_cell(_Focus.xy) + 0.5)), 0.5);
        float inside = single > 0.5 ? isT : step(0.5, mc.r);
        if (inside < 0.5) continue;
        float j = 2.0 * frac(k * 0.5);
        if (single > 0.5 && j > 0.5) continue;
        float h = q_hash(cc * 1.7 + j * 13.1 + I.seed * 0.01);
        float tl = single > 0.5 ? 0.3 : 0.24 + 0.5 * h;                     // landing moment
        float dur = single > 0.5 ? 0.06 : 0.1;
        float2 land = cx_iso(cc - pc) + float2((q_hash(cc + j) - 0.5) * 0.4, 0.3);   // relative to the pixel
        float pr = qm_win(I.u, tl - dur, tl);
        float2 headRel = -(land - fall * H * (1.0 - pr));                    // pixel - head
        float dT = dot(headRel, headRel);
        if (I.u > tl - dur && I.u < tl && dT < bestT) { bestT = dT; tRel = headRel; tProg = pr; }
        float2 lr = -land;
        float dI = length(lr * float2(1.0, lr.y < 0.0 ? 0.5 : 1.4));
        if (I.u >= tl - 0.03 && dI < bestI) { bestI = dI; iRel = lr; iU = tl; iH = h; }
    }
    s.tP = tRel; s.tDir = fall; s.tAlong = -dot(tRel, fall) / 1.8; s.tAcross = dot(tRel, float2(-fall.y, fall.x));
    s.tScale = lerp(0.42, 0.9, single) * I.S; s.tAge = tProg; s.tW = step(bestT, 40.0);
    // descend: the column is a bundle of ragged SHAFTS of different widths with dark gaps (fix round, CATALOGUE_REVIEW
    // m18: a smooth cream bar), their edges torn along the fall
    float shafts = 1.0;
    [branch] if (single > 0.5)
    {
        float ac = s.tAcross / max(s.tScale, 0.1);
        float rag = q_noise(float2(ac * 9.0 + I.seed, s.tAlong * 5.0 - I.u * 7.0 * (1.0 - Q_CALM)));
        shafts = smoothstep(0.46, 0.58, q_noise(float2(ac * 7.0 + I.seed * 0.1, 0.5)) + 0.3 * (rag - 0.5));
        s.tW *= 0.1 + 0.9 * shafts;
    }
    float span = single > 0.5 ? 0.7 : 0.35;
    s.iP = iRel; s.iAge = I.u < iU ? 0.14 * saturate((I.u - iU + 0.03) / 0.03) : 0.14 + 0.78 * saturate((I.u - iU) / span);
    s.iScale = lerp(0.75, 1.15 + 0.2 * I.Rm, single) * I.S; s.iW = step(bestI, 4.0) * (1.0 - step(1.0, (I.u - iU) / span));
    // descend: the matter's landing column (light: its standing shafts) is torn into ragged shafts of different widths by
    // dark gaps running down it, so it never reads as one smooth bar (fix round, CATALOGUE_REVIEW m18)
    [branch] if (single > 0.5)
    {
        float colA = qm_win(I.u, 0.28, 0.33) * (1.0 - qm_win(I.u, 0.72, 0.9));
        // only over the main shaft (outside it the gaps darkened the bare map into dark bars)
        float env = qm_soft(abs(I.pt.x) - s.iScale * 0.32, 0.1) * step(-H - 0.5, I.pt.y) * step(I.pt.y, 0.45);
        float gn = q_noise(float2(I.pt.x * 3.6 + I.seed, I.pt.y * 0.9 - I.u * 2.5 * (1.0 - Q_CALM)))
                 + 0.35 * (q_noise(float2(I.pt.x * 12.0, I.pt.y * 2.6 + I.seed)) - 0.5);
        qm_over(post, cx_col(0.22), env * colA * (1.0 - smoothstep(0.4, 0.52, gn)) * 0.5);
    }
    // the ground mark of a descend before the fall, then residue and fragments over the area
    float mark = qm_soft(length(I.pt * float2(1.0, 2.0)) - 0.6 * qm_win(I.u, 0.05, 0.3), 0.2) * single * (1.0 - qm_win(I.u, 0.3, 0.35));
    qm_shadeMap(pre, mark * 0.5, float3(0.05, 0.03, 0.04));
    qm_over(post, cx_col(0.55), mark * 0.25 * q_strokeA(length(I.pt * float2(1.0, 2.0)) - 0.6 * qm_win(I.u, 0.05, 0.3), 0.02));
    float uL = 0.3;
    s.gP = I.pt; s.gScale = max(I.Rm + 0.6, 1.2); s.gW = 0.9;
    s.gIn = qm_win(I.u, uL, uL + 0.2) * I.area * (1.0 - 0.6 * qm_win(I.u, 0.85, 1.0));
    s.rP = I.pt; s.rScale = max(I.Rm, 1.0); s.rD = I.dm; s.rW = qm_win(I.u, 0.4, 0.55) * (1.0 - qm_win(I.u, 0.75, 0.95)) * step(-7.0, I.dm);
    s.pP = I.pt; s.pScale = max(I.Rm, 1.0); s.pDir = float2(0.0, -1.0);
    s.pReg = qm_win(I.u, uL, uL + 0.1) * (1.0 - qm_win(I.u, 0.85, 1.0)) * max(I.area, qm_soft(length(I.pt) - 1.4, 0.5));
    // descend: motes of the matter fall down the column's line before and after the strike
    [branch] if (single > 0.5)
    {
        float colR = qm_soft(abs(I.pt.x) - 0.7, 0.3) * step(-H - 0.5, I.pt.y) * step(I.pt.y, 0.4) * qm_win(I.u, 0.12, 0.26) * (1.0 - qm_win(I.u, 0.45, 0.7));
        if (colR > s.pReg) { s.pP = I.pt + float2(0.0, 2.0 * I.u); s.pDir = float2(0.0, 1.0); s.pScale = 1.0; s.pReg = colR * 0.8; }
    }
}

// ------------------------------------------------------------------------------------------------ 20 sweeping front
// a wall of the matter rises at the CASTER's side, travels the whole way and crosses the area along the facing,
// collapses at the far edge; residue behind it. Seen from above as a breaking wave: a crescent bowed forward whose
// thickness runs out at both tips, a wobbling crest of the matter's rim, a thinner sheet trailing behind, the wave's
// shadow thrown ahead. Liquids add a foam crest with spray and droplets thrown forward, and caustics in a translucent body.
void cs_front(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, int m)
{
    float u0 = 0.15, u1 = 0.8;
    cs_gather(I.p, 0.0, u0, 1.2);
    float2 l = cx_loc(I.pt, I.dir);
    float E = I.Rm + 0.7;
    float x0 = min(-E, -I.L + 0.7);                                  // the caster's side
    float prog = qm_win(I.u, u0, u1);
    float xf = lerp(x0, E, prog);
    float W = 0.55 + 0.25 * I.S;
    float rise = q_easeOut(qm_win(I.u, 0.05, u0 + 0.05)) * (1.0 - q_easeIn(qm_win(I.u, u1, 1.0)));
    // the wave widens as it leaves the caster and reaches the area's full width when it enters it
    float width = lerp(0.9, I.Rm + 0.9, saturate((xf - x0) / max(-E - x0 + 0.8, 0.8)));
    float tq = cs_ts();
    float yy = saturate(abs(l.y) / width);
    float prof = max(sqrt(saturate(1.0 - yy * yy)), 0.85 * saturate(I.dm * 1.5));   // 1 in the middle, 0 at the tips; full over the true cells
    float ng = q_noise(float2(l.y * 1.4 + I.seed, tq * 2.5 * (1.0 - 0.8 * Q_CALM)));
    float front = xf + 0.7 * prof + 0.25 * (ng - 0.5);
    float back = front - (W * rise * prof + 0.04) - 0.25 * prof * q_noise(float2(l.y * 2.3, l.x * 1.1 + 5.0));
    // the wave covers the technique's TRUE cells as it passes (a law pattern lies across the caster-aim axis: a band of
    // fixed width round the axis missed most of it; I.dm > 0 inside the cells, -8 without a mask)
    float lat = min(abs(l.y) - width, -I.dm);
    float d = max(max(l.x - front, back - l.x), lat);
    float sheetBack = back - 1.4 * prof * rise;
    float dSheet = max(max(l.x - back, sheetBack - l.x), min(abs(l.y) - width * 0.92, -I.dm));
    float sheet = 0.35 * cx_dens(dSheet, 0.3) * saturate((l.x - sheetBack) / max(back - sheetBack, 0.05));
    int gk = cs_gatherKind(m);
    bool liquid = gk == 3;
    s.bP = I.pt - I.dir * (xf - 0.5 * W); s.bDir = cs_flow(m, I.dir); s.bScale = 0.5 * W + 0.3;
    s.bDens = max(cx_dens(d, 0.2), sheet) * rise * step(0.03, I.u); s.bAge = qm_win(I.u, u0, 1.0); s.bW = liquid ? 0.78 : 1.0;
    // the crest: the matter's own border along the leading edge (foam, frost crown, dust lip...), tapering at the tips
    s.rP = I.pt - I.dir * front; s.rD = front - l.x; s.rScale = width;
    s.rW = 0.9 * rise * step(0.03, I.u) * saturate(prof * 2.0) * step(back - 0.2, l.x);
    // height: the trough just behind the crest darkens, and the wave throws its shadow ahead of the crest
    qm_shadeMap(pre, 0.3 * cx_dens(d - 0.2, 0.25) * rise, float3(0.06, 0.05, 0.07));
    float ahead = l.x - front;
    qm_shadeMap(pre, 0.4 * rise * prof * qm_soft(abs(ahead - 0.18) - 0.12, 0.12) * step(abs(l.y), width), float3(0.04, 0.04, 0.06));
    [branch] if (liquid && rise > 0.0)
    {
        // caustics: a net of light lines moving inside the translucent body (ridged noise, stepped)
        float cn = qn_ridge(float2(l.x * 0.55 - tq * 0.6, l.y * 0.55 + tq * 0.25) + I.seed * 0.01);
        float caus = smoothstep(0.72, 0.86, cn) * cx_dens(d + 0.04, 0.12) * rise;
        qm_over(post, cx_col(0.88), caus * 0.45);
        // the foam crest: a broken band of white-cyan foam riding the leading edge, bubbling
        float fn = q_noise(float2(l.y * 5.0 + I.seed, tq * 7.0)) * 0.6 + q_noise(float2(l.y * 13.0, ahead * 9.0 + tq * 11.0)) * 0.4;
        float foam = qm_soft(abs(ahead + 0.07) - 0.07 - 0.06 * fn, 0.035) * smoothstep(0.35, 0.55, fn) * saturate(prof * 2.5) * rise;
        qm_underStroke(pre, abs(ahead + 0.07) - 0.07, 0.02, 0.3 * rise * prof, float3(0.03, 0.06, 0.09));
        qm_over(post, cx_col(0.97), foam * 0.9);
        // spray: droplets thrown forward on short arcs ahead of the crest (a lattice in the wave's frame, hashed)
        float2 sg = float2(ahead / 0.16, l.y / 0.16);
        float2 sid = floor(sg); float2 sf = frac(sg) - 0.5;
        float hs = q_hash(sid + floor(tq * 12.0) * 0.0 + I.seed);
        float2 so = (q_hash2(sid * 1.7 + I.seed) - 0.5) * 0.5;
        float dDrop = (length(sf - so) - 0.18 * lerp(0.6, 1.0, hs)) * 0.16;
        float spray = qm_fill(dDrop) * step(hs, 0.35) * step(0.0, ahead) * qm_soft(ahead - 0.55 * prof, 0.15) * saturate(prof * 2.0) * rise;
        qm_over(post, cx_col(lerp(0.75, 0.95, hs)), spray * 0.9);
    }
    // the crash at the far edge
    float uC = u1;
    s.iP = I.pt - I.dir * E - float2(0.0, 0.3); s.iAge = cx_impAge(I.u, uC - 0.04, uC, 0.14); s.iScale = (1.0 + 0.2 * I.Rm) * I.S;
    s.iW = step(uC - 0.04, I.u);
    s.gP = I.pt; s.gScale = max(I.Rm + 0.6, 1.2); s.gW = 0.9;
    s.gIn = I.area * step(l.x, xf) * qm_win(I.u, u0, u0 + 0.1) * (1.0 - 0.6 * qm_win(I.u, 0.85, 1.0));
    s.pP = I.pt - I.dir * xf; s.pScale = W; s.pDir = I.dir;
    s.pReg = cx_dens(d - 0.4, 0.4) * rise;
}

// ------------------------------------------------------------------------------------------------ 22 orbit
// 3-5 bodies of the matter orbit the aim with trails, then fly outward
void cs_orbit(inout CxSlots s, inout QmPaint pre, inout QmPaint post, CsIn I, int m)
{
    float u0 = 0.18;
    cs_gather(I.pt, 0.0, u0, 1.4);
    float n = 3.0 + floor(2.0 * I.imp + 0.5);
    float Ro = (I.Rm + 0.6) * (1.0 + 1.5 * q_easeIn(qm_win(I.u, 0.88, 1.0)));
    float w = 6.2832 * 0.8 * (1.0 - 0.9 * Q_CALM);
    float best = 1e5; float2 bRel = 0.0; float2 bTg = float2(1.0, 0.0);
    [loop] for (int k = 0; k < 5; k++)
    {
        if (k >= n) break;
        float a = k * 6.2832 / n + w * (I.u * 1.2) + I.seed * 0.01;
        float2 hp = float2(cos(a), sin(a) * 0.75) * Ro;
        float2 rel = I.pt - hp;
        float d = dot(rel, rel);
        if (d < best) { best = d; bRel = rel; bTg = normalize(float2(-sin(a), cos(a) * 0.75)); }
    }
    float on = step(u0, I.u) * (1.0 - qm_win(I.u, 0.9, 1.0));
    s.tP = bRel; s.tDir = bTg; s.tAlong = -dot(bRel, bTg) / 1.5; s.tAcross = dot(bRel, float2(-bTg.y, bTg.x));
    s.tScale = 0.5 * I.S; s.tAge = I.u; s.tW = on * qm_win(I.u, u0, u0 + 0.06);
    // each body is a chunk of the matter (its body texture) heading its trail
    float dB = length(bRel) - 0.22 * I.S;
    s.bP = bRel; s.bDir = -bTg; s.bDens = cx_dens(dB, 0.1) * on; s.bScale = 0.3 * I.S; s.bAge = I.u; s.bW = 0.9;
    qm_underStroke(pre, dB, 0.03, 0.45 * on, float3(0.05, 0.04, 0.05));
    cs_land(s, I, 0.3, (1.0 + 0.2 * I.Rm) * I.S, 0.6);
}
#endif
