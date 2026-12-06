// QEB v0.5.3 Dao Domain helpers (original work of this project). Included by QebDomain.shader only (its generated
// variants include it too) after QebFx.cginc, QebLook.cginc, QebMatter.cginc and QebOrnament.cginc.
// Contract: docs/v053_elemental_animation/ART_TECH_CONTRACT.md (rules 2.19, sections 7a, 8, 10); art target:
// ART_DIRECTION.md E4 / E5; notes: docs/v053_elemental_animation/FAMILY_DOMAIN.md.
//
// What lives here (family geometry only; every material is the matter library's):
//   QD_MAT         per-matter BEHAVIOUR of the Domain's law channels (flow speed and sense, glow, fill style, how tall the
//                  manifestations stand). A family choice, not matter code: colours are qm_color ramps, the matter's
//                  micro-structure comes from the qm_* components the shader calls.
//   QD_NODE        the law primitive's NODES (where manifestations rise, where vents / basins / wells open) as a table:
//                  N nodes on a ring, evenly or fan-spaced, alternating or graded radii. Picked ANALYTICALLY (the three
//                  nodes nearest in angle), never by a loop over every node: compile time (round 2, FAMILY_DOMAIN.md 8).
//   qd_channels    the 13 law primitives as CHANNELS of matter in the floor (basins vents ramparts circuit fork aisles
//                  orbits wave fans spokes plates vanes wells): signed distance, across, flow direction, along, length
//   qd_fillChannel the painted channel fill (molten crust / still facets / airy streaks / negative lanes)
//   qd_band        the rotating band (law script, clock ticks, trigram bars, holy feathers, demonic thorns)
#ifndef QEB_DOMAINLIB_INCLUDED
#define QEB_DOMAINLIB_INCLUDED

// Concept switch (lab bake-off only, FAMILY_DOMAIN.md section 2): 1 = "living realm" (shipped), 2 = "inscribed formation".
#ifndef QD_CONCEPT
#define QD_CONCEPT 1
#endif

// x flow speed of the channel fill (iso units / s; < 0 runs towards the anchor), y glow of the fill 0..1,
// z fill style (0 liquid / molten, 1 still / faceted, 2 airy streaks, 3 negative / dark), w height of manifestations 0..1
static const float4 QD_MAT[26] = {
    float4( 0.30, 0.20, 0.0, 0.6),   //  0 none
    float4( 0.40, 0.85, 0.0, 1.0),   //  1 fire: molten rivers under a drifting cooled crust
    float4( 0.00, 0.20, 1.0, 0.8),   //  2 ice: frozen, faceted, still
    float4( 0.80, 0.10, 0.0, 0.6),   //  3 water: running
    float4( 1.80, 0.00, 2.0, 0.8),   //  4 wind: streaming streaks
    float4( 0.10, 0.00, 1.0, 1.0),   //  5 earth: split stone
    float4( 2.60, 1.00, 2.0, 0.9),   //  6 lightning: crackling
    float4(-0.50, 0.10, 3.0, 0.4),   //  7 gravity: dark lanes pulling in
    float4(-0.35, 0.35, 3.0, 0.5),   //  8 void
    float4( 0.00, 0.55, 1.0, 0.6),   //  9 space
    float4( 0.30, 0.40, 1.0, 0.5),   // 10 time
    float4( 0.45, 0.60, 2.0, 0.9),   // 11 soul
    float4( 0.20, 0.15, 2.0, 0.4),   // 12 poison
    float4( 0.35, 0.45, 0.0, 0.5),   // 13 acid
    float4( 0.50, 0.50, 2.0, 0.6),   // 14 mind
    float4( 0.60, 1.00, 2.0, 1.0),   // 15 light
    float4( 0.20, 0.00, 3.0, 0.6),   // 16 shadow
    float4( 0.08, 0.00, 1.0, 0.9),   // 17 nature
    float4( 0.30, 0.40, 3.0, 0.6),   // 18 disintegration
    float4( 0.00, 0.00, 1.0, 0.9),   // 19 bone
    float4( 0.30, 0.10, 0.0, 0.6),   // 20 gel
    float4( 0.90, 0.00, 2.0, 0.6),   // 21 swarm
    float4(-0.55, 0.25, 3.0, 0.5),   // 22 maw
    float4( 0.30, 0.55, 0.0, 0.7),   // 23 gold
    float4( 0.80, 0.20, 2.0, 0.6),   // 24 force
    float4( 0.00, 0.40, 1.0, 0.9)    // 25 crystal
};
float4 qd_mat(int m) { return QD_MAT[clamp(m, 0, 25)]; }

// FIX ROUND (catalogue review 4.2): per-matter realm shape beyond the channels.
// x ground patchiness 0..1 (light falls in pools and shafts instead of one even wash: angel.mandate was "a uniform gold
//   wash"), y rim silhouette (0 the library rim alone, 1 breaking wave lip, 2 wisp curtain, 3 arcs hopping along the
//   rim, 4 gust streamers, 5 ragged shafts of light): "the water, ice, ghost and draconic Domains are all blue ellipses",
//   z silhouette height (iso), w spare
static const float4 QD_MAT2[26] = {
    float4(0.0, 0.0, 0.0, 0.0),   //  0 none
    float4(0.0, 0.0, 0.0, 0.0),   //  1 fire: the library's tongues
    float4(0.0, 0.0, 0.0, 0.0),   //  2 ice: the library's spikes
    float4(0.0, 1.0, 0.75, 0.0),  //  3 water: a breaking wave lip
    float4(0.0, 4.0, 0.9, 0.0),   //  4 wind: gust streamers round the rim
    float4(0.0, 0.0, 0.0, 0.0),   //  5 earth
    float4(0.0, 3.0, 0.9, 0.0),   //  6 lightning: arcs hopping along the rim
    float4(0.0, 0.0, 0.0, 0.0),   //  7 gravity
    float4(0.0, 0.0, 0.0, 0.0),   //  8 void
    float4(0.0, 0.0, 0.0, 0.0),   //  9 space
    float4(0.0, 0.0, 0.0, 0.0),   // 10 time
    float4(0.0, 2.0, 1.7, 0.0),   // 11 soul: a curtain of wisps
    float4(0.0, 0.0, 0.0, 0.0),   // 12 poison
    float4(0.0, 0.0, 0.0, 0.0),   // 13 acid
    float4(0.0, 2.0, 1.2, 0.0),   // 14 mind: a lower curtain of wisps
    float4(0.75, 5.0, 2.0, 0.0),  // 15 light: pools of light, ragged shafts on the rim
    float4(0.0, 0.0, 0.0, 0.0),   // 16 shadow
    float4(0.0, 0.0, 0.0, 0.0),   // 17 nature
    float4(0.0, 0.0, 0.0, 0.0),   // 18 disintegration
    float4(0.0, 0.0, 0.0, 0.0),   // 19 bone
    float4(0.0, 1.0, 0.55, 0.0),  // 20 gel: a slow heavy lip
    float4(0.0, 0.0, 0.0, 0.0),   // 21 swarm
    float4(0.0, 0.0, 0.0, 0.0),   // 22 maw
    float4(0.35, 0.0, 0.0, 0.0),  // 23 gold
    float4(0.0, 0.0, 0.0, 0.0),   // 24 force
    float4(0.0, 0.0, 0.0, 0.0)    // 25 crystal
};
float4 qd_mat2(int m) { return QD_MAT2[clamp(m, 0, 25)]; }
// FIX ROUND (law primitives "basins / vents, spokes / fork / fans, plates / vanes hard to tell apart"): the
// manifestation standing at a node, per primitive: x height factor, y width factor. Basins: low wide mounds in the
// pools; vents: tall thin plumes out of the mouths; the rest unchanged.
static const float2 QD_PRIMH[13] = {
    float2(0.3, 1.5), float2(1.75, 0.55), float2(1.0, 1.0), float2(1.0, 1.0), float2(1.0, 1.0), float2(1.0, 1.0), float2(1.0, 1.0),
    float2(1.0, 1.0), float2(1.0, 1.0), float2(1.0, 1.0), float2(1.0, 1.0), float2(1.0, 1.0), float2(1.0, 1.0)
};

// band content: 0 law script, 1 clock ticks, 2 trigram bars, 3 holy feathers + script, 4 demonic thorns + sigils
int qd_bandKind(int m, float align)
{
    if (align > 1.5) return 4;
    if (align > 0.5) return 3;
    if (m == QM_TIME || m == QM_SPACE) return 1;
    if (m == QM_EARTH || m == QM_FORCE || m == QM_GOLD || m == QM_CRYSTAL || m == QM_BONE) return 2;
    return 0;
}

// ------------------------------------------------------------------------------------------------ geometry
// iso position of the point at normalised radius rho (1 = the disc's edge) and cell-space angle a
float2 qd_at(float rho, float a, float R, float asp) { return rho * R * float2(cos(a), asp * sin(a)); }
float qd_wrapA(float a) { return a - Q_TAU * floor(a / Q_TAU + 0.5); }
float2 qd_isoN(float2 v, float asp) { float2 w = float2(v.x, v.y * asp); return w / max(length(w), 1e-5); }
// signed iso distance (inside > 0) to the edge of a disc of R cells (Euclidean on cell indices, as the game measures)
float qd_discDist(float2 Pc, float R, float asp)
{
    float rc = length(Pc);
    float k = rc > 1e-4 ? length(float2(Pc.x, Pc.y * asp)) / rc : 1.0;
    return (R - rc) * k;
}

// ------------------------------------------------------------------------------------------------ nodes
// QD_NODE[prim]  = (N nodes, angular spacing (0 = a full ring, 2 pi / N), radius a, radius b)
// QD_NODE2[prim] = (first angle relative to the facing, radius mode (0 alternate a / b by parity, 1 graded a -> b),
//                   spin (rad / s), size of the manifestation)
static const float4 QD_NODE[13] = {
    float4(4.0, 0.0,  0.55, 0.55),   //  0 basins: four pools
    float4(7.0, 0.0,  0.38, 0.72),   //  1 vents: seven mouths, two radii
    float4(8.0, 0.0,  0.42, 0.74),   //  2 ramparts: gate towers of the inner / outer wall
    float4(4.0, 0.0,  0.713, 0.713), //  3 circuit: the four corners of the loop
    float4(3.0, 0.75, 0.86, 0.86),   //  4 fork: the three branch tips
    float4(6.0, 0.0,  0.60, 0.60),   //  5 aisles: lane ends
    float4(3.0, 0.0,  0.30, 0.80),   //  6 orbits: one body per ring
    float4(5.0, 0.0,  0.50, 0.50),   //  7 wave
    float4(5.0, 0.5,  0.80, 0.80),   //  8 fans: blade tips
    float4(8.0, 0.0,  0.80, 0.55),   //  9 spokes: tips and mid-spokes
    float4(6.0, 0.0,  0.53, 0.53),   // 10 plates
    float4(4.0, 0.0,  0.66, 0.66),   // 11 vanes: on the arms
    float4(3.0, 0.0,  0.46, 0.46)    // 12 wells
};
static const float4 QD_NODE2[13] = {
    float4( 0.785, 0.0, 0.00, 1.15),
    float4( 0.300, 0.0, 0.00, 0.95),
    float4( 0.200, 0.0, 0.00, 0.80),
    float4( 0.000, 0.0, 0.00, 1.00),
    float4(-0.750, 0.0, 0.00, 1.00),
    float4( 0.000, 0.0, 0.00, 0.90),
    float4( 0.000, 1.0, 0.22, 0.90),
    float4( 0.300, 0.0, 0.00, 0.90),
    float4(-1.000, 0.0, 0.00, 1.00),
    float4( 0.000, 0.0, 0.00, 1.00),
    float4( 0.524, 0.0, 0.00, 1.00),
    float4(-0.706, 0.0, 0.05, 0.90),
    float4( 0.500, 0.0, 0.00, 1.20)
};
struct QdNode
{
    float2 st;    // the node's iso position (from the anchor)
    float  id;    // node index 0..N-1
    float  sz;    // relative size
    float  m;     // the metric that chose it (iso)
};
// The node nearest to P among the three nearest in angle to aref (cell-space angle). H > 0: the metric is the distance to
// a column standing H * size above the node (manifestations); H = 0: the plain distance (pools, vent mouths, wells).
QdNode qd_pick(int prim, float2 P, float aref, float R, float asp, float fa, float tw, float H)
{
    float4 A = QD_NODE[prim], B = QD_NODE2[prim];
    float N = A.x, ring = step(A.y, 0.0);
    float sp = ring > 0.5 ? Q_TAU / N : A.y;
    float a0 = fa + B.x + B.z * tw;
    float half0 = (1.0 - ring) * (N - 1.0) * sp * 0.5;                 // a fan is centred on its middle node
    float kc = floor((qd_wrapA(aref - a0 - half0) + half0) / sp + 0.5);
    QdNode o; o.st = 0.0; o.id = 0.0; o.sz = B.w; o.m = 1e3;
    [unroll] for (int j = -1; j <= 1; j++)
    {
        float k = kc + j;
        k = ring > 0.5 ? k - N * floor(k / N) : clamp(k, 0.0, N - 1.0);
        float r = B.y > 0.5 ? lerp(A.z, A.w, k / max(N - 1.0, 1.0)) : lerp(A.z, A.w, fmod(k, 2.0));
        float2 st = qd_at(r, a0 + k * sp, R, asp);
        float2 dx = P - st;
        float m = H > 0.0 ? q_sdSeg(dx, float2(0.0, 0.0), float2(0.0, -H * B.w)) : length(dx);
        [flatten] if (m < o.m) { o.m = m; o.st = st; o.id = k; }
    }
    return o;
}

// ------------------------------------------------------------------------------------------------ channels
struct QdCh
{
    float d;      // signed distance to the channel's edge (iso, < 0 inside the channel)
    float x;      // signed distance across the channel's centre line (iso)
    float2 fl;    // unit flow direction (iso)
    float s;      // along the channel in the flow sense (iso units)
    float L;      // channel length (iso units)
    float id;     // channel index
};
void qd_take(inout QdCh c, float d, float x, float2 fl, float s, float L, float id)
{
    [flatten] if (d < c.d) { c.d = d; c.x = x; c.fl = fl; c.s = s; c.L = L; c.id = id; }
}
void qd_seg(inout QdCh c, float2 P, float2 a, float2 b, float w, float s0, float id)
{
    float2 ba = b - a; float L = max(length(ba), 1e-3); float2 t = ba / L;
    float2 pa = P - a;
    float h = clamp(dot(pa, t), 0.0, L);
    float x = dot(pa, float2(-t.y, t.x));
    qd_take(c, length(pa - t * h) - w, x, t, s0 + h, s0 + L, id);
}

// The law primitive as channels in the floor. P iso from the anchor (already meandered by the caller), R radius (cells),
// fa facing angle (cell space), tw drift seconds (0 in reduced motion), w0 channel half-width (iso), nd the nearest node
// (qd_pick with H = 0) for the node primitives (basins, vents, wells).
// plates: the distance to the nearest seam (iso, > 0 on a slab) and the slab's id. Used by the shader to paint the
// slabs themselves (fix round: "plates = slabs with lit tops and dark seams", not a network of glowing lines).
float2 qd_plates(float2 P, float R, float asp, float fa, float w0)
{
    float2 u = float2(P.x, P.y / asp) / R;
    float rho = length(u), a = atan2(u.y, u.x);
    float2 er = float2(cos(a), asp * sin(a)), et = float2(-sin(a), asp * cos(a));
    float kr = R * length(er), kt = R * length(et);
    float ar = qd_wrapA(a - fa);
    float ring = rho < 0.36 ? 0.0 : (rho < 0.7 ? 1.0 : 2.0);
    float dr = min(abs(rho - 0.36), abs(rho - 0.7)) * kr;
    float n = ring < 0.5 ? 1.0 : (ring < 1.5 ? 6.0 : 10.0);
    float sec = Q_TAU / n;
    float off = n > 7.0 ? 0.5 * sec : 0.0;
    float la = (frac((ar + off) / sec + 0.5) - 0.5) * sec;
    float ds = abs(la) * rho * kt + step(n, 1.5) * 1e3;
    float id = ring * 16.0 + floor((ar + off) / sec + 0.5);
    return float2(min(dr, ds) - w0 * 0.3, id);
}

QdCh qd_channels(int prim, float2 P, float R, float asp, float fa, float tw, float w0, QdNode nd)
{
    QdCh c; c.d = 1e3; c.x = 0.0; c.fl = float2(1.0, 0.0); c.s = 0.0; c.L = 1.0; c.id = 0.0;
    float2 u = float2(P.x, P.y / asp) / R;
    float rho = length(u), a = atan2(u.y, u.x);
    float2 er = float2(cos(a), asp * sin(a)), et = float2(-sin(a), asp * cos(a));
    float kr = R * length(er), kt = R * length(et);              // iso per unit rho (radial) / per radian at rho 1
    float2 radI = er / max(length(er), 1e-5), tanI = et / max(length(et), 1e-5);
    float2 fwd = float2(cos(fa), sin(fa)), side = float2(-fwd.y, fwd.x);
    float kf = R * length(float2(fwd.x, fwd.y * asp)), ks = R * length(float2(side.x, side.y * asp));
    float ar = qd_wrapA(a - fa);
    float2 dp = P - nd.st;
    float dl = length(dp);
    float2 inw = -nd.st / max(length(nd.st), 1e-3);              // from the node towards the anchor
    [branch] if (prim == 0)
    {   // basins: round pools at the nodes fed by runnels from the hub; the matter swirls into each pool
        float rb = 0.17 * R + 0.42;                                  // fix round: wide pools (vents are small mouths)
        qd_take(c, dl - rb, dl - rb, normalize(q_rot(-dp, 1.2) + 1e-4), atan2(dp.y, dp.x) * rb, Q_TAU * rb, nd.id);
        qd_seg(c, P, nd.st * 0.28, nd.st + inw * rb, w0 * 0.55, 0.0, 4.0 + nd.id);
    }
    else [branch] if (prim == 1)
    {   // vents: vent mouths at the nodes, each with a fissure towards the anchor
        float dv = length(dp * float2(1.0, 1.5)) - 0.22 - 0.01 * R;
        qd_take(c, dv, dv, normalize(dp + 1e-4), dl, 1.6, nd.id);
        qd_seg(c, P, nd.st, nd.st + inw * (1.2 + 0.08 * R), w0 * 0.45, 0.0, 8.0 + nd.id);
    }
    else [branch] if (prim == 2)
    {   // ramparts: two concentric walls with four gates each (the gates of the inner and outer wall alternate)
        float k = rho < 0.58 ? 0.0 : 1.0, rk = lerp(0.42, 0.74, k);
        float lg = (frac((a - fa - k * 0.785) / 1.5708 + 0.5) - 0.5) * 1.5708;
        float sg = k > 0.5 ? -1.0 : 1.0;
        qd_take(c, max(abs(rho - rk) * kr - w0 * 1.1, (0.17 - abs(lg)) * rk * kt), (rho - rk) * kr, tanI * sg, sg * a * rk * kt, Q_TAU * rk * kt, k);
    }
    else [branch] if (prim == 3)
    {   // circuit: a rounded-square loop (a superellipse) and a small inner loop, current running round both
        float2 q = q_rot(u, -fa + 0.785);
        float q4 = sqrt(sqrt(q.x * q.x * q.x * q.x + q.y * q.y * q.y * q.y));
        float k = q4 < 0.42 ? 0.0 : 1.0, rk = lerp(0.26, 0.6, k);
        float2 g = float2(q.x * q.x * q.x, q.y * q.y * q.y);
        float2 tq = q_rot(float2(-g.y, g.x) * (k > 0.5 ? 1.0 : -1.0), fa - 0.785);
        qd_take(c, abs(q4 - rk) * kr - w0 * (0.8 + 0.25 * k), (q4 - rk) * kr, qd_isoN(tq + 1e-5, asp), atan2(q.y, q.x) * rk * kr * (k > 0.5 ? 1.0 : -1.0), Q_TAU * rk * kr, k);
    }
    else [branch] if (prim == 4)
    {   // fork: a trunk along the facing that splits into three branches (towards the nodes)
        float2 F = qd_at(0.4, fa, R, asp);
        qd_seg(c, P, float2(0.0, 0.0), F, w0 * 1.7, 0.0, 0.0);          // fix round: a thick trunk, bold branches
        qd_seg(c, P, F, nd.st, w0 * 1.25, length(F), 1.0 + nd.id);
        // fix round: every branch ends in a two-tined fork (a Y), so the fork reads as a branching tree, not spokes
        float2 bd = normalize(nd.st - F + 1e-4);
        float tl = 0.16 * R + 0.4;
        qd_seg(c, P, nd.st, nd.st + q_rot(bd, 0.55) * tl, w0 * 0.85, length(F) + length(nd.st - F), 4.0 + nd.id);
        qd_seg(c, P, nd.st, nd.st + q_rot(bd, -0.55) * tl, w0 * 0.85, length(F) + length(nd.st - F), 7.0 + nd.id);
    }
    else [branch] if (prim == 5)
    {   // aisles: three parallel lanes along the facing
        float xa = dot(u, side);
        float j = clamp(floor(xa / 0.48 + 0.5), -1.0, 1.0);
        float x = (xa - j * 0.48) * ks;
        qd_take(c, abs(x) - w0, x, qd_isoN(fwd, asp), (dot(u, fwd) + 1.0) * kf, 2.0 * kf, j + 1.0);
    }
    else [branch] if (prim == 6)
    {   // orbits: three concentric rings, alternating sense
        float k = clamp(floor((rho - 0.3) / 0.25 + 0.5), 0.0, 2.0), rk = 0.3 + 0.25 * k;
        float sg = k == 1.0 ? -1.0 : 1.0;
        qd_take(c, abs(rho - rk) * kr - w0 * 0.85, (rho - rk) * kr, tanI * sg, sg * a * rk * kt, Q_TAU * rk * kt, k);
    }
    else [branch] if (prim == 7)
    {   // wave: wavefronts across the facing, rolling slowly forward
        float xs = dot(u, side);
        float xf = dot(u, fwd) + 0.05 * sin(xs * 7.0 + tw * 0.6) - tw * 0.03;
        float k = floor(xf / 0.3 + 0.5);
        float x = (xf - k * 0.3) * kf;
        qd_take(c, abs(x) - w0 * 0.9, x, qd_isoN(side, asp) * (frac(k * 0.5) > 0.25 ? -1.0 : 1.0), (xs + 1.0) * ks, 2.0 * ks, k);
    }
    else [branch] if (prim == 8)
    {   // fans: five blades fanning out towards the facing, widening with distance
        // fix round: a FOLDING FAN, five broad straight wedges almost touching (thin dark ribs between), a scalloped
        // outer edge; no meander (meandering blades read like the spokes)
        float k = clamp(floor(ar / 0.5 + 0.5), -2.0, 2.0);
        float la = ar - k * 0.5;
        float x = la * rho * kt;
        float rOut = 0.86 - 0.07 * (1.0 - cos(la * Q_TAU / 0.5)) * 0.5;
        float d = max(abs(x) - (0.205 * rho * kt - 0.6 * w0 * 0.3), (abs(ar) - 1.25) * rho * kt);
        d = max(d, (rho - rOut) * kr);
        qd_take(c, max(d, (0.1 - rho) * kr), x, radI, rho * kr, kr, k + 2.0);
    }
    else [branch] if (prim == 9)
    {   // spokes: eight radial lanes from a hub ring
        // round 3 (slice review: "at a distance the 8 spokes + rim read as a wagon wheel"): every spoke MEANDERS (a slow
        // sine across it, its own phase) and stops at its own length (0.62-0.95), so the law reads as eight rivers
        // leaving the hub, not as the rods of a wheel
        float sec = Q_TAU / 8.0;
        float k = floor(ar / sec + 0.5);
        float la = ar - k * sec;
        float hk = q_hash1(k * 4.7 + 1.3);
        float x = la * rho * kt + (0.28 + 0.025 * R) * sin(rho * kr * 0.8 + hk * 6.0 + tw * 0.15) * smoothstep(0.12, 0.45, rho);
        float lenK = lerp(0.62, 0.95, hk);
        qd_take(c, max(max(abs(x) - w0 * (0.6 + 0.5 * rho), (0.17 - rho) * kr), (rho - lenK) * kr), x, radI, rho * kr, kr, k + 4.0);
        qd_take(c, abs(rho - 0.17) * kr - w0 * 0.8, (rho - 0.17) * kr, tanI, a * 0.17 * kt, Q_TAU * 0.17 * kt, 9.0);
    }
    else [branch] if (prim == 10)
    {   // plates: two rings of seams and radial seams (staggered) cutting the floor into plates
        float rr = rho < 0.36 ? 0.36 : (rho < 0.7 ? 0.53 : 0.85);
        qd_take(c, min(abs(rho - 0.36), abs(rho - 0.7)) * kr - w0 * 0.3, 0.0, tanI, a * rr * kt, Q_TAU * rr * kt, 0.0);
        float n = rho < 0.36 ? 1.0 : (rho < 0.7 ? 6.0 : 10.0);
        float sec = Q_TAU / n;
        float la = (frac((ar + (n > 7.0 ? 0.5 * sec : 0.0)) / sec + 0.5) - 0.5) * sec;
        qd_take(c, abs(la) * rho * kt - w0 * 0.3 + step(n, 1.5) * 1e3, la * rho * kt, radI, rho * kr, kr, n);
    }
    else [branch] if (prim == 11)
    {   // vanes: four logarithmic spiral arms turning slowly
        float as = ar - 1.7 * log(max(rho, 0.02)) - tw * 0.05;
        float sec = Q_TAU / 4.0;
        float k = floor(as / sec + 0.5);
        float la = as - k * sec;
        // fix round: each arm is a curved BLADE (a sickle): it swells from a point at the hub to its widest at mid-length
        // and narrows again to a point before the rim, so vanes read as blades, not as spiral lanes or plates
        float bl = saturate((rho - 0.12) / 0.8);
        float wv = w0 * (0.25 + 2.3 * sin(Q_PI * bl) * (1.0 - 0.35 * bl));
        qd_take(c, max(max(abs(la) * rho * kt - wv, (0.12 - rho) * kr), (rho - 0.92) * kr), la * rho * kt, normalize(radI + 1.7 * tanI), rho * kr * 1.5, kr * 1.5, k);
    }
    else
    {   // wells: pits at the nodes, each with a ring groove, matter swirling down into them
        float rw = 0.12 * R + 0.35;
        float2 fl = normalize(q_rot(-dp, 0.9) + 1e-4);
        qd_take(c, dl - rw, dl - rw, fl, rw * 2.0 - dl, rw * 2.0, nd.id);
        qd_take(c, abs(dl - rw * 1.8) - w0 * 0.6, dl - rw * 1.8, fl, atan2(dp.y, dp.x) * rw * 1.8, Q_TAU * rw * 1.8, 3.0 + nd.id);
    }
    return c;
}

// ------------------------------------------------------------------------------------------------ colour
// matter1's 4-stop ramp fetched ONCE per pixel (qm_color runs the library's hue guard each call: compile size)
struct QdRamp { float3 s, b, h, c; };
QdRamp qd_ramp(int m, int v) { QdRamp r; r.s = qm_color(m, v, 0.0); r.b = qm_color(m, v, 0.4); r.h = qm_color(m, v, 0.75); r.c = qm_color(m, v, 1.0); return r; }
float3 qd_col(QdRamp r, float t) { return qm_ramp4(t, r.s, r.b, r.h, r.c); }

// ------------------------------------------------------------------------------------------------ channel fill
// The law channel filled with matter (ramp Rm, behaviour B = qd_mat): a carved bed (dark banks), the fill by style,
// flowing along `s`. k = coverage 0..1 (reveal, close); pulse = 0..1 extra energy (beat front, opening crest).
// Kept DIM by design: the channels are rivers in the floor, the bright accents are only their veins and the beat.
void qd_fillChannel(float4 B, QdRamp Rm, QdCh ch, float k, float pulse, float tw, float px, inout QmPaint Pt)
{
    [branch] if (k <= 0.002 || ch.d > 3.0 * px) return;
    int st = (int)(B.z + 0.5);
    float cov = qm_fill(ch.d) * k;
    float depth = saturate(-ch.d / 0.25);
    // banks: a dark carved edge 1.5-2 px outside the channel, so the fill reads on any ground (rule 2.9)
    qm_shadeMap(Pt, k * 0.55 * saturate(1.0 - abs(ch.d + 0.6 * px) / (2.2 * px)), Rm.s);
    float2 fq = float2(ch.s - tw * B.x, ch.x);                        // flow-advected channel coordinates
    float n1 = qn_fbm(fq * float2(0.2, 0.55) + float2(ch.id * 3.7, 0.0));
    float n2 = qn_ridge(fq * float2(0.33, 0.8) + float2(ch.id * 1.3, 0.37));
    float glow = B.y * (0.45 + 1.1 * pulse);
    [branch] if (st == 0)
    {   // liquid / molten: a current of the body stop under drifting crust plates, bright only in the veins between
        float cr = n1 + 0.12 * (1.0 - depth) - 0.3 * pulse;
        float crust = smoothstep(0.44, 0.52, cr);
        float vein = smoothstep(0.36, 0.44, cr) * (1.0 - crust) + smoothstep(0.72, 0.9, n2) * (1.0 - crust);
        qm_over(Pt, qd_col(Rm, lerp(0.3, 0.55, n2) + 0.15 * pulse), cov * 0.85);
        qm_over(Pt, qd_col(Rm, lerp(0.04, 0.16, n2)), cov * crust * 0.9);
        qm_over(Pt, qd_col(Rm, 0.7), cov * vein * 0.6);
        qm_emit(Pt, qd_col(Rm, 0.72 + 0.12 * pulse), cov * glow * (0.12 * (1.0 - crust) + 0.4 * vein));
    }
    else [branch] if (st == 1)
    {   // still / faceted: the channel filled with the matter's body in angular segments with lit edges
        float sg = floor(ch.s / 0.55 + q_hash1(ch.id) * 3.0);
        float hs = q_hash1(sg * 1.7 + ch.id * 9.1);
        float fs = frac(ch.s / 0.55 + q_hash1(ch.id) * 3.0);
        float seam = q_strokeA((fs - 0.5) * 0.55 - (hs - 0.5) * ch.x * 0.6, 0.6 * px);
        qm_over(Pt, qd_col(Rm, lerp(0.34, 0.62, hs) + 0.1 * saturate(ch.x / 0.25)), cov * 0.85);
        qm_over(Pt, qd_col(Rm, 0.06), cov * seam * 0.8);
        qm_over(Pt, qd_col(Rm, 0.84), cov * q_strokeA(ch.d + 1.2 * px, 0.5 * px) * 0.6);
        qm_emit(Pt, qd_col(Rm, 0.8), cov * glow * (0.12 + 0.5 * pulse) * depth);
    }
    else [branch] if (st == 2)
    {   // airy: translucent streaks running along the channel, gaps between them
        float strk = smoothstep(0.55, 0.75, qn_fbm(float2(ch.s - tw * B.x, ch.x * 4.0) * float2(0.18, 1.0) + ch.id));
        qm_over(Pt, qd_col(Rm, 0.42), cov * 0.3);
        qm_over(Pt, qd_col(Rm, 0.75), cov * strk * 0.65);
        qm_emit(Pt, qd_col(Rm, 0.82), cov * strk * glow * 0.5);
    }
    else
    {   // negative: the channel is a dark lane eating the light, with a thin burning lip of the bright stop
        qm_shadeMap(Pt, cov * (0.7 + 0.2 * n1), qd_col(Rm, 0.02));
        float lip = q_strokeA(ch.d + 1.0 * px, 0.6 * px) * smoothstep(0.35, 0.65, n2);
        qm_over(Pt, qd_col(Rm, 0.7), k * lip * 0.8);
        qm_emit(Pt, qd_col(Rm, 0.8), k * lip * glow);
    }
}

// ------------------------------------------------------------------------------------------------ the band
// The rotating band. d = iso distance inside the band's outer edge; a = cell-space angle; b0 / bw = band start and
// width (iso, inside the edge); Pm = perimeter (iso); spin (radians); on / slotK: reveal by the caller and the share of
// characters still standing (close retracts them one by one); glowK = the matter's glow; c2 / w2: matter2's colour and
// weight; sp = matter1's particle species (QM_ACC.x), whose silhouette is set into the script as its "seal beads".
// FIX ROUND (catalogue review 3.2 "a ring of square slots in every Domain"): no glyph box, no per-slot outline, no
// q_rune (its 3 x 3 lattice and square frames were the squares). Instead one CONTINUOUS carved line:
//   kind 0 law script   a running brush script: a headline joining every character, brush strokes hanging from it, and
//                       every fourth-ish character a bead in the silhouette of matter1's species (flame tongue, shard,
//                       droplet, leaf, splinter, coin ...) standing on the headline and pointing at the rim
//   kind 1 dial         a continuous dial line with tapered wedge ticks (time, space)
//   kind 2 rails        three carved rails running round the band, broken (yin) at staggered places (earth, force, gold,
//                       crystal, bone): the trigram read without a box per trigram
//   kind 3 holy         feathers lying along the line between script characters
//   kind 4 demonic      angular script with hooked thorns pointing at the rim
void qd_band(int kind, QdRamp Rm, float3 c2, float w2, float d, float a, float b0, float bw, float Pm, float spin, float on, float slotK,
             float seed, float glowK, float px, int sp, inout QmPaint Pt)
{
    [branch] if (on <= 0.002 || d < b0 - 0.12 || d > b0 + bw + 0.12) return;
    float mid = b0 + bw * 0.5;
    // the groove is CUT into the floor, not drawn: a worn dark bed under the line, broken along its length (no edge lines)
    float e1 = d - b0, e2 = d - (b0 + bw);
    float wear = smoothstep(0.32, 0.52, qn_fbm(float2(a * Pm * 0.21, d * 0.7) + seed * 0.13));
    qm_shadeMap(Pt, on * 0.3 * wear * saturate(min(e1, -e2) / (3.0 * px)), Rm.s);
    // characters along the band (variable width: the script is not a grid)
    float NG = max(floor(Pm / (bw * 0.82)), 10.0);
    float ug = (a / Q_TAU + 0.5) * NG + spin / Q_TAU * NG;
    float ig = floor(ug);
    float ign = ig - NG * floor(ig / NG);                                 // character index 0..NG-1 (stable across the seam)
    float slotOn = step(q_hash1(ign * 3.1 + seed), slotK);
    float cw = Pm / NG;
    float2 lp = float2((frac(ug) - 0.5) * cw, d - mid);                   // x along the band, y inwards
    float sAl = ug * cw;                                                  // continuous along the band (iso)
    float y0 = -0.3 * bw, H = 0.66 * bw;                                  // the headline (rim side) and the foot
    float2 q = float2(lp.x, lp.y - y0);
    float hb = q_hash1(ign * 5.3 + seed * 0.1);
    float dd = 1e3;
    float bead = 0.0;
    [branch] if (kind == 1)
    {   // dial: a continuous line, a tapered wedge tick per character, longer every fourth
        float major = step(frac(ign / 4.0), 0.01);
        dd = qd_seg2(q, float2(-0.62 * cw, 0.0), float2(0.62 * cw, 0.0), 0.05 * H, 0.05 * H);
        dd = min(dd, qd_seg2(q, float2(0.0, 0.0), float2(0.0, H * lerp(0.42, 0.95, major)), lerp(0.07, 0.11, major) * H, 0.01 * H));
        dd = min(dd, length(q - float2(0.32 * cw, 0.62 * H)) - 0.07 * H * (1.0 - major));   // a numeral point between
    }
    else [branch] if (kind == 2)
    {   // rails: three rails broken at staggered, uneven places (yin gaps), rounded ends; no box per trigram
        float r3 = 1e3;
        [unroll] for (int r = 0; r < 3; r++)
        {
            float yr = (r - 1.0) * 0.28 * bw;
            float Lp = bw * (0.95 + 0.2 * r);
            float sp0 = sAl / Lp + r * 0.37;
            float pk = floor(sp0), fx = (frac(sp0) - 0.5) * Lp;
            float hp = q_hash1(pk * 2.9 + r * 7.7 + seed * 0.07);
            float half0 = 0.42 * Lp;
            float dr = qd_seg2(float2(fx, lp.y - yr), float2(-half0, 0.0), float2(half0, 0.0), 0.075 * bw, 0.075 * bw);
            dr = max(dr, step(0.5, hp) * (0.09 * Lp - abs(fx)));          // yin: a gap in the middle
            r3 = min(r3, dr);
        }
        dd = r3;
    }
    else
    {   // script (law, holy, demonic): the running brush line
        float ang = kind == 4 ? 1.0 : 0.0;
        dd = qd_script(q, ign + seed * 0.37 + (kind == 4 ? 40.0 : 0.0), cw, H, ang);
        // seal beads in matter1's own silhouette, standing on the headline and pointing at the rim
        bead = (kind == 0 && hb < 0.26) ? 1.0 : 0.0;
        [branch] if (bead > 0.5)
        {
            float2 qb = float2(-(q.y + 0.12 * bw), q.x);                 // travel direction = towards the rim
            float db = qm_accSpecies(sp, qb, 0.42 * bw);
            dd = max(dd, -(db - 0.05 * bw));                             // the script makes room for the bead
            dd = min(dd, db);
        }
        [branch] if (kind == 3 && frac(ign * 0.5) > 0.25)
        {   // holy: a feather lying along the line on every other character (gold script between)
            qo_feather(q_rot(lp, 0.25), bw * 0.42, on * slotOn, qd_col(Rm, 0.8), Pt);
            dd = qd_seg2(q, float2(-0.62 * cw, 0.0), float2(0.62 * cw, 0.0), 0.07 * H, 0.07 * H);
        }
        [branch] if (kind == 4 && frac(ign / 3.0) < 0.3)
        {   // demonic: a hooked thorn pointing at the rim
            float2 tq = float2(-(lp.y - y0 + 0.05 * bw), lp.x);
            float L = bw * (0.55 + 0.25 * q_hash1(ign));
            tq.y -= 0.25 * tq.x * tq.x / max(L, 1e-3);
            dd = min(dd, qm_sdTriangle(tq, 0.07, L));
        }
    }
    // the line wears: a few short breaks along it (a carved inscription, not a printed track)
    float brk = step(0.86, q_hash1(floor(sAl / (bw * 2.3)) * 1.7 + seed));
    float k = on * slotOn * step(abs(lp.y), bw * 0.6) * (1.0 - 0.85 * brk * (1.0 - bead));
    float ink = qm_fill(dd);
    float m2s = step(q_hash1(ign * 7.7 + seed * 0.3), w2 * 0.8);
    qm_underStroke(Pt, dd, 0.035, 0.55 * k, Rm.s);
    qm_over(Pt, lerp(qd_col(Rm, lerp(0.62, 0.82, bead)), c2, m2s * (1.0 - bead)), ink * k);
    qm_emit(Pt, qd_col(Rm, 0.82), ink * k * glowK * (0.35 + 0.35 * bead));
}

// how much foreground art (creatures, walls, items) is around this pixel: the floor keeps a quiet pool there (round 3:
// the same 7-tap presence test as the aura, QebDomainMotes.cginc)
float qd_quiet(float pres, float readability) { return 1.0 - (0.4 + 0.4 * readability) * pres; }
#endif
