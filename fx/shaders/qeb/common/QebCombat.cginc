// QEB combat families (_QebStrike, _QebCast, _QebSpawn): shared helpers (original work of this project).
// Include after ../../QebFx.cginc. Everything is measured in iso units (one cell width), y grows DOWN the screen.
// Composition model of the three families: an effect builds a CbFx (light added with roll-off, paint laid over the
// map, shade that darkens it) and cb_apply() combines it with the map once, scaled by the effect envelope.
#ifndef QEB_COMBAT_INCLUDED
#define QEB_COMBAT_INCLUDED

struct CbFx
{
    float3 L;      // painted light (added with roll-off; behind the tile art when cb_apply keeps the ink)
    float3 A;      // light in the air (over the tile art)
    float4 P;      // paint over the map: rgb colour, a coverage
    float D;       // darkness 0..1 (void, smoke, pits)
};
CbFx cb_zero() { CbFx f; f.L = 0.0; f.A = 0.0; f.P = 0.0; f.D = 0.0; return f; }
void cb_paint(inout CbFx f, float3 c, float a) { a = saturate(a); f.P.rgb = lerp(f.P.rgb, c, a / max(f.P.a + a - f.P.a * a, 1e-4)); f.P.a = f.P.a + a - f.P.a * a; }
void cb_dark(inout CbFx f, float a) { f.D = 1.0 - (1.0 - f.D) * (1.0 - saturate(a)); }

// Final mix: shade, then paint, then light. env = saturate(_Amt) x the effect's own envelope.
// Returns the map untouched when nothing is drawn (bit-identical).
float3 cb_apply(float3 base, CbFx f, float env, float keep)
{
    float drawn = max(max(f.L.r, max(f.L.g, f.L.b)), max(max(f.A.r, max(f.A.g, f.A.b)), max(f.P.a, f.D)));
    float3 c = base;
    [branch] if (drawn * env >= 1e-4)
    {
        c = q_shade(c, float3(0.10, 0.07, 0.16), f.D * env);
        c = lerp(c, f.P.rgb, saturate(f.P.a * env));
        c = q_groundLight(c, f.L * env, keep);
        c = q_addLight(c, f.A * env);
    }
    return c;
}

// ---- palette: the director's colours, a neutral fallback when a colour is not set
struct CbPal { float3 p, s, a, hot, deep; };
CbPal cb_pal()
{
    CbPal c;
    c.p = lerp(float3(0.85, 0.85, 0.88), _C1.rgb, step(0.5, _C1.a));
    c.s = lerp(float3(0.45, 0.48, 0.55), _C2.rgb, step(0.5, _C2.a));
    c.a = lerp(float3(1.00, 1.00, 1.00), _C3.rgb, step(0.5, _C3.a));
    c.hot = c.a * 0.45 + 0.55;                   // near-white core, still tinted
    c.deep = c.p * (0.30 + 0.70 * c.p);          // the primary, more saturated: for halos
    return c;
}
// how coloured a colour is (0 grey .. 1 pure)
float cb_sat(float3 c) { return max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b)); }

// ---- alignment flags
float cb_holy() { return step(0.5, Q_ALIGN) * step(Q_ALIGN, 1.5); }
float cb_demon() { return step(1.5, Q_ALIGN); }

// ---- geometry
float2 cb_isoVec(float2 dcell) { return float2(dcell.x, dcell.y * q_cellAspect()); }
// unit direction from cell a to cell b in iso space, a seeded direction when they coincide
float2 cb_dir(float2 a, float2 b, float seed)
{
    float2 v = cb_isoVec(b - a);
    float l = length(v);
    float an = q_hash1(seed * 0.173 + 2.1) * Q_TAU;
    return l > 1e-3 ? v / l : float2(cos(an), sin(an));
}
// local frame: x along dir, y to its right (screen y down)
float2 cb_frame(float2 p, float2 dir) { return float2(dot(p, dir), dot(p, float2(-dir.y, dir.x))); }
float cb_lin(float a, float b, float x) { return saturate((x - a) / (b - a)); }
float cb_wrap(float a) { return atan2(sin(a), cos(a)); }
float cb_tri(float x) { return 1.0 - abs(frac(x) * 2.0 - 1.0); }           // 0 at integers, 1 at halves
// signed distance to a rhombus (half-diagonals b), iq
float cb_sdRhombus(float2 p, float2 b)
{
    p = abs(p);
    float2 q = b - 2.0 * p;
    float h = clamp((q.x * b.x - q.y * b.y) / dot(b, b), -1.0, 1.0);
    float d = length(p - 0.5 * b * float2(1.0 - h, 1.0 + h));
    return d * sign(p.x * b.y + p.y * b.x - b.x * b.y);
}
// signed distance to an isosceles triangle pointing along +x: base half-width w at x = 0, tip at x = l
float cb_sdSpike(float2 p, float w, float l)
{
    p.y = abs(p.y);
    float2 e = float2(l, -w);
    float2 q = p - float2(0.0, w);
    float h = saturate(dot(q, e) / dot(e, e));
    float d = length(q - e * h);
    float inside = step(0.0, p.x) * step(p.x, l) * step(p.y, w * (1.0 - p.x / l));
    return inside > 0.5 ? -min(d, p.x) : d;
}
// a vesica / leaf: two circle arcs meeting at (+-l, 0), half-thickness w in the middle
float cb_sdLeaf(float2 p, float l, float w)
{
    float r = (l * l + w * w) / (2.0 * w);
    p = abs(p);
    return length(p - float2(0.0, w - r)) - r;
}
// a jagged polyline from a to b with n kinks, seeded; distance in iso units
float cb_bolt(float2 p, float2 a, float2 b, float amp, float seed)
{
    float2 ab = b - a; float L = max(length(ab), 1e-4); float2 n = float2(-ab.y, ab.x) / L;
    float d = 1e5; float2 prev = a;
    [unroll] for (int k = 1; k <= 7; k++)
    {
        float t = k / 7.0 + (k == 7 ? 0.0 : (q_hash1(seed + k * 3.71) - 0.5) * 0.08);
        float off = k == 7 ? 0.0 : (q_hash1(seed + k * 7.13) - 0.5) * 2.0 * amp * L * (k % 2 == 0 ? 1.0 : 0.6);
        float2 cur = a + ab * t + n * off;
        d = min(d, q_sdSeg(p, prev, cur));
        prev = cur;
    }
    return d;
}
// radial particles: n particles on rays from the centre, each at radius rad(t) with its own jitter.
// Returns (glow-ready distance to the nearest particle, its id). The polar cell trick: one particle per sector.
float2 cb_radialDots(float2 p, float n, float r0, float r1, float t, float seed, float spin)
{
    float2 pl = q_polar(p);
    float seg = Q_TAU / n;
    float a = pl.y + spin;
    float k = floor(a / seg);
    float h = q_hash1(k * 3.7 + seed), h2 = q_hash1(k * 9.1 + seed * 1.3);
    float ak = (k + 0.5 + (h - 0.5) * 0.6) * seg - spin;
    float rk = lerp(r0, r1, saturate(t * (0.75 + 0.5 * h2)));
    float2 c = rk * float2(cos(ak), sin(ak));
    return float2(length(p - c), h);
}
// soft round motes on a jittered grid that drift: returns brightness 0..1 (motes of radius rad in cell units)
float cb_motes(float2 p, float scale, float rad, float density, float2 drift, float seed)
{
    float2 q = p * scale + drift;
    float2 i = floor(q), f = frac(q);
    float2 o = q_hash2(i + seed);
    float on = step(q_hash(i + seed * 1.7 + 3.1), density);
    float d = length(f - (0.2 + 0.6 * o)) / scale;
    return on * q_glow2(d - rad * 0.3, rad);
}
// eased local progress of a phase [a, b] of the one-shot
float cb_ph(float a, float b, float u) { return saturate((u - a) / (b - a)); }

// ---------------------------------------------------------------------------------------------- element matter
// The substance of the ten damage elements, as a field inside an envelope e (0..1): what a technique is MADE of.
//   p     iso position relative to the event centre      flow  unit direction the matter streams to
//   t     seconds-like time (stops in reduced motion)     k     0..1 one-shot progress of the bloom
// Writes light, paint and shade into f. Each element has its own structure, not only its own colour:
//   0 Physical dust and splinters   1 Heat flame tongues   2 Cold crystal facets and needles   3 Electric branching
//   filaments   4 Acid bubbling liquor   5 Poison miasma and spores   6 Mental interference rings
//   7 Soul streaming wisps   8 Radiant shafts and glints   9 Disintegration flaking pixel fragments
void cb_matter(inout CbFx f, float el, float2 p, float2 flow, float t, float k, float e, CbPal c, float hiq, float seed)
{
    [branch] if (e <= 0.002) return;
    float2 side = float2(-flow.y, flow.x);
    float2 q = float2(dot(p, flow), dot(p, side));
    float calm = step(0.5, Q_CALM);
    float sd = frac(seed * 0.0131) * 37.0;
    float r = length(p);
    // a radial flow (bursts, discs, cones) has no side offset: stream across the angle instead
    float radial = step(0.97, abs(dot(p, flow)) / max(r, 1e-4));
    q.y = lerp(q.y, atan2(p.y, p.x) * 1.4, radial);
    [branch] if (el < 0.5)
    {   // Physical: force made visible: pressure streaks racing along the flow, kicked-up dust, splinters
        float sn = q_noise(float2(q.x * 1.3 - t * 5.0, q.y * 6.0) + sd);
        float sn2 = q_noise(float2(q.x * 2.6 - t * 7.0, q.y * 11.0) + sd + 3.0);
        float streak = smoothstep(0.66, 0.92, sn * 0.65 + sn2 * 0.45) * e;
        f.L += c.p * streak * 1.0 + c.s * e * 0.06;
        f.A += c.hot * smoothstep(0.86, 0.98, sn * 0.65 + sn2 * 0.45) * e * 0.6;
        float n = q_fbm3(p * 1.6 + float2(sd, 0.0) - flow * t * 1.0);
        float dust = smoothstep(0.58, 0.88, n + 0.12 * e) * e;
        cb_paint(f, lerp(c.s, c.p, n), dust * 0.25);
        float2 g = q_rot(p, sd) * 3.0 - flow * t * 2.0;
        float2 gi = floor(g), gf = frac(g) - 0.5;
        float hh = q_hash(gi + sd);
        float sp = hh > 0.7 ? cb_sdRhombus(q_rot(gf, hh * 6.28), float2(0.26, 0.09)) : 1.0;
        f.A += c.a * q_fillA(sp / 3.0) * e * 0.8 * hiq;
    }
    else [branch] if (el < 1.5)
    {   // Heat: flame tongues licking up and along the flow, dark between the tongues, sparks above them
        float2 fp = float2(p.x * 2.6, p.y * 0.8 + t * 3.2) + flow * t * 0.9;   // stretched upright: tongues
        float n = q_fbm3(fp + sd);
        float n2 = q_noise(fp * 2.3 - float2(0.0, t * 2.0) + sd);
        float body = e * 0.45 + (n - 0.5) * 1.3 + (n2 - 0.5) * 0.4;
        float flame = smoothstep(0.18, 0.62, body);
        float core = smoothstep(0.55, 0.85, body);
        float3 col = lerp(c.s, c.p, flame);
        cb_dark(f, e * (1.0 - flame) * 0.3);
        cb_paint(f, col, flame * 0.7);                                // the tongues are opaque colour, not a haze
        f.L += c.p * flame * 0.6;
        f.A += lerp(c.p, c.a, core) * core * 0.9;
        float sp = cb_motes(p, 3.2, 0.03, 0.35, float2(0.0, t * 2.5) + flow * t, sd);
        f.A += c.a * sp * e * 0.8 * hiq;
    }
    else [branch] if (el < 2.5)
    {   // Cold: crystal facets with bright edges, needles of rime
        float3 v = q_voronoi(q_rot(p, sd) * 2.4);
        float edge = 1.0 - smoothstep(0.0, 0.06, v.y);
        float facet = 0.35 + 0.65 * v.z;
        float grow = smoothstep(v.z * 0.5, v.z * 0.5 + 0.35, e);
        cb_paint(f, lerp(c.s, c.a, facet * 0.7), grow * 0.42);
        f.L += c.a * edge * grow * 1.1 + c.p * grow * 0.25;
        float an = atan2(p.y, p.x);
        float needles = pow(saturate(1.0 - abs(cb_tri(an * 6.0 / Q_TAU + sd) - 0.5) * 2.0 * max(r, 0.3) * 1.3), 6.0);
        f.A += c.hot * needles * e * 0.35 * hiq;
    }
    else [branch] if (el < 3.5)
    {   // Electric: branching filaments that re-strike in steps
        float st = lerp(floor(t * 14.0), 3.0, calm);
        float2 lp = p * 1.3 + float2(q_hash1(st + sd) * 9.0, q_hash1(st * 1.7 + sd) * 9.0);
        float rr = q_ridge(lp);
        float fil = smoothstep(0.74, 0.86, rr) * e;
        float halo = smoothstep(0.5, 0.86, rr) * e;
        f.L += lerp(c.s, c.p, 0.3) * halo * 1.0 + c.s * e * 0.12;
        f.A += lerp(c.p, c.hot, smoothstep(0.84, 0.94, rr)) * fil * 1.8;
    }
    else [branch] if (el < 4.5)
    {   // Acid: a corrosive liquor with bubbles rising and bursting
        float n = q_fbm3(p * 1.5 + sd + float2(0.0, t * 0.5));
        float pool = smoothstep(0.38, 0.68, n + e * 0.3 - 0.02) * e;
        cb_paint(f, lerp(c.s, c.p, n), pool * 0.45);
        float3 v = q_voronoi(p * 3.0 + float2(sd, -t * 1.6));
        float br = 0.16 + 0.2 * v.z;
        float bub = q_strokeA((v.x - br) / 3.0, 0.012) * step(0.35, v.z) * pool;
        f.L += c.a * bub * 1.3 + c.p * pool * 0.3;
        cb_dark(f, pool * 0.15);
    }
    else [branch] if (el < 5.5)
    {   // Poison: heavy miasma with floating spores
        float n = q_fbm3(p * 1.2 + flow * t * 0.7 + sd);
        float n2 = q_noise(p * 2.7 - flow * t + sd * 2.0);
        float cloud = smoothstep(0.35, 0.8, n * 0.8 + n2 * 0.35 + e * 0.45 - 0.2) * e;
        cb_paint(f, lerp(c.s, c.p, n2 * 0.7 + 0.3), cloud * 0.5);
        float sp = cb_motes(p, 3.0, 0.05, 0.5, -flow * t * 1.5 + float2(0.0, -t * 0.6), sd);
        f.A += c.a * sp * e * 0.9 * hiq;
        f.L += c.p * cloud * 0.35 + c.s * smoothstep(0.5, 0.9, n) * e * 0.3;
    }
    else [branch] if (el < 6.5)
    {   // Mental: thought-waves from two foci beat against each other (a moire), warped by a slow noise
        float wn = q_noise(p * 0.9 + sd) * 0.9;
        float2 fo = float2(cos(sd), sin(sd)) * 0.8;
        float w1 = sin(length(p - fo) * 6.0 + wn - t * 8.0);
        float w2 = sin(length(p + fo) * 6.0 - wn - t * 8.0);
        float beat = w1 * w2;
        float band = smoothstep(0.80, 0.99, beat);
        float thin = smoothstep(0.95, 1.0, w1) * step(0.0, w2);
        f.L += c.p * band * e * 0.75 + c.s * e * 0.15;
        f.A += c.a * thin * e * 0.35;
        cb_dark(f, smoothstep(-0.6, -0.95, beat) * e * 0.2);
    }
    else [branch] if (el < 7.5)
    {   // Soul: streaming wisps along the flow, ghost-flame tips
        float n = q_noise(float2(q.x * 1.1 - t * 2.4, q.y * 4.5) + sd);
        float n2 = q_noise(float2(q.x * 2.3 - t * 3.6, q.y * 9.0) + sd + 4.0);
        float wisp = smoothstep(0.55, 0.85, n * 0.7 + n2 * 0.45) * e;
        f.L += c.p * wisp * 1.2 + c.s * e * 0.15;
        f.A += c.hot * smoothstep(0.8, 0.95, n * 0.7 + n2 * 0.45) * e * 0.6;
        cb_dark(f, e * 0.12);
    }
    else [branch] if (el < 8.5)
    {   // Radiant: shafts of light out of the centre, with sharp glints
        float an = atan2(p.y, p.x);
        float rays = q_noise(float2(an * 5.0 + sd, t * 0.6)) * q_noise(float2(an * 11.0 - sd, 3.0 + t * 0.4));
        float shaft = smoothstep(0.18, 0.5, rays) * e;
        f.L += lerp(c.s, c.p, shaft) * shaft * 0.85 + c.p * e * 0.08;
        float gl = cb_motes(p, 2.2, 0.04, 0.35, float2(0.0, -t * 0.4), sd + 5.0);
        f.A += c.hot * gl * e * 1.2 * hiq;
    }
    else
    {   // Disintegration: the area flakes into square fragments that drift away over a darkened void
        float s = 4.0;
        float2 g = p * s;
        float2 gi = floor(g), gf = frac(g) - 0.5;
        float h = q_hash(gi + sd);
        float life = saturate(e * 1.4 - h * 0.5);
        float2 drift = flow * (1.0 - life) * 0.6;
        float sq = q_sdBox(gf - drift * s * 0.0, (0.40 - 0.25 * (1.0 - life)).xx);
        float frag = q_fillA(sq / s) * step(0.3, h) * life;
        cb_dark(f, e * 0.4);
        f.L += lerp(c.s, c.p, h) * frag * 1.0;
        f.A += c.a * q_strokeA(sq / s, 0.006) * life * step(0.75, h) * 0.9;
    }
}
#endif
