// QEB v0.5.3 evolution helpers, shared by _QebEvolve (stages 1-4, "Heavenly Tribulation") and _QebAscend (stage 5)
// (original work of this project; rewritten for v0.5.3 by the evolution family artist; v0.5.2 version backed up in
// <private build cache>). Include after QebFx.cginc, QebLook.cginc and QebMatter.cginc.
// Everything here is free of screen-space derivatives: edges are anti-aliased with the analytic pixel size q_px().
// The family decides WHERE and WHEN (sky, strikes, colossus, formation); the matter library decides WHAT it looks like.
// Family-owned painting here is limited to the tribulation cloud (contract E0 "tribulation / formation cloud": dark,
// with internal flashes, never pale) and the matter-coloured strike leaders; both take their colours from matter1's ramp.
#ifndef QEB_TRIBULATION_INCLUDED
#define QEB_TRIBULATION_INCLUDED

float4 _QE;                  // x: affinity id 0..18   y: spin -1 / +1
float4 _QM1, _QM2;           // v0.5.2 motif tokens (still sent by the director; v0.5.3 draws lineage motifs in the _QebMotif layer)
sampler2D _Form;             // the new form's tile, 16 x 24, bilinear (black when the director has no tile)
float4 _Form_TexelSize;

#define TR_GF 0.52           // the ground is seen obliquely: a ground circle is an ellipse this flat
#define TR_SF 0.34           // the cloud disc is nearer to eye level: flatter

float tr_ph(float a, float b, float x) { return saturate((x - a) / (b - a)); }
float tr_gauss(float x) { return exp(-x * x); }
// matter1's motion class from the accent table (QM_ACC.y: 0 rise, 1 fall, ...): rising matters (fire, soul, acid,
// poison, crystal) stream UP a column, everything else streams DOWN from the sky
float tr_flowDir(int m) { return QM_ACC[clamp(m, 0, 25)].y < 0.5 ? -1.0 : 1.0; }
// Fix round 2 (round 7), workaround for a matter-library defect (FAMILY_EVOLUTION.md 9.2 item 6): qa_nature_impact's
// bloom divides its coordinates by max(bo, 0.05) but scales the distance by bo. Whenever bo is a tiny positive number
// the distance collapses to ~0 and q_fillA paints ~50 % petal colour over the impact's whole bounding box: a beige
// RECTANGLE. Measured (D3D lab, qeb.e.goblin.raider.5): with the plain age it flashes for one frame at normalized age
// 0.4505 (t = 6.40 s); any change of the expression passed as the age (a remap that returns the same values) changes
// fxc's rounding so that bo is ~1e-8 instead of 0 and the box covers ages 0-0.45 and 0.95-1 (0.9 s). An age remap
// therefore cannot avoid it. The family plays the nature impact at weight 0.998: the library's SECONDARY rendition, whose
// bloom is removed at compile time (qa_sec), with 2 of its 4 climbing vines; every other matter keeps weight 1.
float tr_impW(int m) { return m == QM_NATURE ? 0.998 : 1.0; }

// 1D noise, -0.5..0.5, with its derivative. sharp 1: straight kinks (lightning, crystal); 0: smooth (flame, liquid)
float2 tr_zig(float x, float sharp)
{
    float i = floor(x), f = x - i;
    float a = q_hash1(i), b = q_hash1(i + 1.0);
    float s = f * f * (3.0 - 2.0 * f), ds = 6.0 * f * (1.0 - f);
    return float2(lerp(a, b, lerp(s, f, sharp)) - 0.5, (b - a) * lerp(ds, 1.0, sharp));
}
// x of a wandering path from the sky (h = 1) that LANDS EXACTLY on x = 0 at the ground (h = 0)
float tr_pathX(float h, float Tx, float seed, float amp, float sharp, float f1)
{
    float hc = saturate(h);
    float e = smoothstep(0.0, 0.25, hc);
    float off = (tr_zig(hc * f1 + seed * 13.1, sharp).x + 0.42 * tr_zig(hc * f1 * 2.9 + seed * 29.3 + 7.0, sharp).x
               + 0.16 * tr_zig(hc * f1 * 7.3 + seed * 47.9 + 3.0, sharp).x) * amp * e;
    return Tx * hc + off;
}

// ---------------------------------------------------------------------------------------------- the new form
// Smoothed field of the form tile at tile coordinates q (0..1, y down): x body 0..1, y detail 0..1, zw gradient of the
// body per tile unit. Nine bilinear taps (a 3 x 3 binomial) turn the 16 x 24 pixels into a soft scalar field whose
// contours are painted, never the pixels.
// Fix round (catalogue review: angel.choir's form "stands in a rectangular gold frame with two eyes"): the tile's WHITE
// pixels are its detail colour. Where they lie next to the dark body pixels (face, chest, markings) they stay body;
// where they float free of it (a halo, a nimbus, flames over the head: the angel halo is a 6 x 4 box with two 2 x 2
// holes) they are no longer an opaque piece of the colossus but LIGHT: `halo` returns them as a soft field from nine
// wider taps (1.5 texels), which also closes their holes. Measured offline on the 22 ascension tiles (evidence
// tools/formfield.py): only angel, devil.pyre and taotie.famine change; every other silhouette is identical.
// Fix round 2 (round 7): the angel's WINGS are 1-px outline arcs (two concentric arcs a side); the smoothed field merges
// them into two solid bars that, with the dark contour, still read as a bracket frame round the figure. A stroke whose
// wide-tap MASS (all alpha within 1.5 texels) stays low is line art, not body: hm.y = filigree 0..1 (mass 0.40 -> 0.30),
// painted by tr_paintForm as LIGHT of the matter (no opaque fill, no dark contour). Offline on the 22 ascension tiles
// (tools/formfield.py, filigree mode): angel wings, devil.pyre horns, taotie.famine crown arc and tines, the demonic
// skeleton's strokes; solid silhouettes keep >= 97 % of their body (1-3 % edge pixels of a few tiles).
float4 tr_form(float2 q, out float2 hm)
{
    float2 ts = _Form_TexelSize.xy;
    float fb = 0.0, fw = 0.0, bW = 0.0, wW = 0.0; float2 gr = 0.0;
    [unroll] for (int j = -1; j <= 1; j++) [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 o = float2(i, j);
        float2 wv = 2.0 - abs(o);
        float wt = wv.x * wv.y;
        float2 uv = q + o * ts * 0.60;                     // round 3: tighter taps, the legs and horn stay separate
        float2 ins = saturate((0.5 - abs(uv - 0.5)) / ts + 0.5);
        float4 c = tex2Dlod(_Form, float4(uv.x, 1.0 - uv.y, 0.0, 0.0));
        // white share of the tap, robust to BOTH ways a tile's transparent pixels arrive: (0, 0, 0, 0) in the PNG (the
        // d3dlab: bilinear rgb is then alpha-weighted, and a * luma would count the grey fringe of every white area
        // against transparency as dark body) and colour-dilated by Unity's import (transparent rgb = the nearest opaque
        // colour, often white: luma alone would fill the whole tile with "white"). luma / a, clamped, then times a, is
        // right in both cases; the dark share is the rest of the alpha
        float ki = ins.x * ins.y, a = c.a * ki, l = saturate(q_luma(c.rgb) / max(c.a, 1e-3)) * a;
        fb += wt * saturate(a - l); fw += wt * l;
        gr += o * a * wv.yx;
        float2 uw = q + o * ts * 1.5;                      // fix round: wide taps (is there dark body nearby?)
        float2 iw = saturate((0.5 - abs(uw - 0.5)) / ts + 0.5);
        float4 cw = tex2Dlod(_Form, float4(uw.x, 1.0 - uw.y, 0.0, 0.0));
        float aw = cw.a * iw.x * iw.y, lw = saturate(q_luma(cw.rgb) / max(cw.a, 1e-3)) * aw;
        bW += wt * saturate(aw - lw); wW += wt * lw;
    }
    float near = saturate(bW / 16.0 * 6.0);
    hm = float2(wW / 16.0 * (1.0 - near), saturate((0.40 - (bW + wW) / 16.0) / 0.10));
    return float4((fb + fw * near) / 16.0, fw * near / 16.0, gr / (6.4 * ts));
}
// stand-in when no tile is given: an upright mandorla
float4 tr_formNone(float2 q)
{
    float2 c = (q - 0.5) * float2(2.3, 1.55);
    float l = max(length(c), 1e-3);
    float f = saturate(0.5 + (0.5 - l) * 3.0);
    return float4(f, tr_gauss(length(q - float2(0.5, 0.36)) * 9.0), -3.0 * c / l * float2(2.3, 1.55));
}
// The new form as a standing colossus: feet at `foot` (iso), height H (iso). Returns (signed distance to its outline,
// negative inside, iso units; detail 0..1; lighting 0..1 from the field's relief; tile y 0 top .. 1 feet)
float4 tr_colossus(float2 p, float2 foot, float H, float t, float seed, out float2 halo)
{
    float W = H * (2.0 / 3.0);
    float2 tc = (p - foot) / float2(W, H) + float2(0.5, 1.0);
    float4 o = float4(1e3, 0.0, 0.0, tc.y);
    halo = 0.0;
    [branch] if (abs(tc.x - 0.5) <= 0.75 && tc.y >= -0.25 && tc.y <= 1.2)
    {
    float2 wob = (float2(q_noise(tc * 5.0 + float2(seed, t * 0.7)), q_noise(tc * 5.0 + float2(7.3 - t * 0.6, seed))) - 0.5) * 0.014;
    float4 F;
    float2 hl = 0.0;
    [branch] if (_Form_TexelSize.z > 7.5) F = tr_form(tc + wob, hl); else F = tr_formNone(tc + wob);
    halo = hl;
    float gm = max(length(F.zw / float2(W, H)), 0.25 / H);
    float dd = (0.36 - F.x) / gm;
    float3 nrm = normalize(float3(-F.z / 16.0 * 3.0, -F.w / 24.0 * 3.0, 1.0));
    float diff = saturate(dot(nrm, normalize(float3(-0.45, -0.70, 0.55))));
    o = float4(dd, F.y, diff, tc.y);
    }
    return o;
}

// Round 4: a ring of matter (qm_rim) must keep its weight at 1: any w < 1 makes the library draw its SECONDARY rendition
// (a thin edge band), which read as a pale geometric ellipse while a ring faded. Rings therefore appear and die ARC BY
// ARC: tr_ringKeep returns 1 where the arc at ground angle ga still stands when a fraction `dis` (0..1) of the ring is
// gone (noise on the unit circle: no seam at +-pi).
float tr_ringKeep(float ga, float dis, float seed)
{
    float n = qn_fbm(float2(cos(ga), sin(ga)) * 1.6 + float2(seed * 0.013, 0.7));
    return step(dis * 1.3 - 0.12, n);
}

// matter1's 4-stop ramp, fetched ONCE per pixel (qm_color is a dispatch over 25 matters in the base shader)
struct TrRamp { float3 s, b, h, c; };
TrRamp tr_ramp(int m, int v) { TrRamp r; r.s = qm_color(m, v, 0.0); r.b = qm_color(m, v, 0.4); r.h = qm_color(m, v, 0.75); r.c = qm_color(m, v, 1.0); return r; }
float3 tr_col(TrRamp r, float t) { return qm_ramp4(t, r.s, r.b, r.h, r.c); }

// ---------------------------------------------------------------------------------------------- the land under the weather
// Round 3 (slice review: "the dimming reads as a dark pill", own hue 38 % teal). The land under the tribulation is not
// dimmed by a smooth capsule any more: it takes the DUSK of the storm (qm_grade of the map's own luminance through a
// dark ramp of the weather and matter1's shadow, so the ground's hue is replaced, its tiles stay readable), inside an
// outline that is the union of a ground ellipse round the creature and the cloud's own footprint, pushed in and out by
// slow drifting noise like the edge of a cloud shadow. The edge is short (most of the land is either in the dusk or
// untouched). Returns the signed distance (iso, < 0 inside).
float tr_duskD(float2 p, float2 C, float Rg, float Rc, float t, float seed)
{
    float dG = length(float2(p.x, p.y / TR_GF)) - Rg;
    float2 dc = p - C;
    float dC = length(float2(dc.x, dc.y / 0.62)) - Rc + 12.0 * saturate(1.0 - Rc / 1.5);   // no cloud yet: no footprint
    float dd = qm_smin(dG, dC, 0.45 * min(Rg, Rc));
    float tm = t * (1.0 - Q_CALM);
    float n1 = qn_fbm(p * 0.085 + float2(seed * 0.013 + tm * 0.010, seed * 0.007)) - 0.5;
    float n2 = qn_fbm(p * 0.30 + float2(3.1 - tm * 0.020, seed * 0.011)) - 0.5;
    return dd + n1 * (1.6 + 0.30 * min(Rg, Rc)) + n2 * 0.7;
}
// mask 0..1 of the dusk from tr_duskD: deep inside, a short soft edge (0.5 iso), a little lighter near the very edge
float tr_duskA(float dd, float env) { return saturate(0.5 - dd / 0.55) * env; }
// the dusk ramp (shadow, body, bright) the map's luminance is graded through: weather shadow, matter1's shadow,
// a dim warm/cold light of the matter. Light / holy matters keep their ramp darker so the dusk stays a dusk.
// Round 5: COLOURED SHADOWS. Low-chroma matters (earth, bone, wind, swarm, gravity ...) made a grey-brown storm over a
// grey-brown dusk (catalogue: peak saturation 0.18-0.31, under the floor of contract 2.3). A storm and its dusk are
// painted with a minimum chroma in the matter's own hue (from its mid ramp, which carries hue where the shadow stop is
// near neutral): the colour is pulled, at its own value, towards that hue until it reaches minSat. Colours already above
// minSat (fire, water, void ...) are unchanged; a hue within 25 deg of the map teal (180) is not pushed (own hue 2.13).
float3 tr_chroma(float3 c, float3 hueSrc, float minSat)
{
    float sc = qm_sat(c), sh = qm_sat(hueSrc);
    float hd = degrees(atan2(1.7320508 * (hueSrc.g - hueSrc.b), 2.0 * hueSrc.r - hueSrc.g - hueSrc.b));
    hd = hd < 0.0 ? hd + 360.0 : hd;
    float teal = 1.0 - smoothstep(18.0, 30.0, abs(hd - 180.0));
    // the matter's hue rebuilt at exactly minSat (a pale hue source is not a limit: gravity, wind); its value is c's
    float3 n = hueSrc / max(qm_max3(hueSrc), 1e-4);
    float3 t = (1.0 - (1.0 - n) * (minSat / max(sh, 0.08))) * qm_max3(c);
    float k = step(sc, minSat) * smoothstep(0.06, 0.14, sh) * (1.0 - teal);   // no hue to take from a neutral source
    return lerp(c, t, k);
}
// fix round: extra chroma floor for the low-chroma matter that stayed under the 0.35 floor (gravity, 0.34 in the
// catalogue); a compile-time constant in a per-matter variant
float tr_lowChroma() { return qm_matter1() == QM_GRAVITY ? 0.10 : 0.0; }
void tr_duskRamp(int v, TrRamp rm, out float3 s, out float3 b, out float3 h)
{
    float3 cs = float3(0.078, 0.063, 0.094), cb = float3(0.180, 0.149, 0.212);
    s = lerp(cs, rm.s, 0.35) * 0.55;
    b = lerp(cb, rm.s, 0.70) * 0.85;
    h = lerp(rm.s, rm.b, 0.45) * 0.80;
    float lum = max(qm_max3(b), 1e-3);
    b *= min(1.0, 0.22 / lum); h *= min(1.0, 0.42 / max(qm_max3(h), 1e-3));
    float3 hs = tr_col(rm, 0.5);                                        // round 5: coloured shadows
    // fix round: gravity's ramp is the one low-chroma matter left under the 0.35 floor (catalogue 0.34): +0.10 for it
    float gb = tr_lowChroma();
    s = tr_chroma(s, hs, 0.45 + gb); b = tr_chroma(b, hs, 0.50 + gb); h = tr_chroma(h, hs, 0.50 + gb);
}

// ---------------------------------------------------------------------------------------------- the tribulation cloud
// E0 cloud ramp per palette variant (ART_DIRECTION E0): shadow, body, bright (internal flash)
void tr_cloudRamp(int v, out float3 s, out float3 b, out float3 h)
{
    s = float3(0.078, 0.063, 0.094); b = float3(0.180, 0.149, 0.212); h = float3(0.353, 0.290, 0.431);
    if (v == 1)      { s = float3(0.102, 0.078, 0.039); b = float3(0.227, 0.180, 0.102); h = float3(0.541, 0.416, 0.165); }
    else if (v == 2) { s = float3(0.071, 0.063, 0.118); b = float3(0.165, 0.141, 0.251); h = float3(0.416, 0.353, 0.753); }
    else if (v == 3) { s = float3(0.039, 0.071, 0.125); b = float3(0.102, 0.165, 0.251); h = float3(0.227, 0.353, 0.541); }
    else if (v == 4) { s = float3(0.055, 0.016, 0.024); b = float3(0.165, 0.039, 0.063); h = float3(0.416, 0.078, 0.125); }
    else if (v == 5) { s = float3(0.118, 0.102, 0.078); b = float3(0.290, 0.251, 0.188); h = float3(0.690, 0.565, 0.290); }
    else if (v == 6) { s = float3(0.031, 0.078, 0.059); b = float3(0.102, 0.188, 0.157); h = float3(0.165, 0.478, 0.353); }
    else if (v == 7) { s = float3(0.039, 0.024, 0.078); b = float3(0.118, 0.063, 0.196); h = float3(0.290, 0.165, 0.541); }
}

struct TrSky
{
    float cover;   // 0..1 coverage of the cloud at this pixel
    float eyeD;    // signed iso distance to the edge of the eye (> 0 inside the eye)
    float wall;    // 0..1 nearness to the eye wall (where it is lit from below)
    float sr;      // normalised radius in the cloud disc
};

// One row of cloud heads along the far / upper (side -1) or near / lower (side +1) edge of the cloud disc (half axes R,
// R * TR_SF): a smooth union of circles sitting on the edge, sunk into it by `sink` of their radius, smaller towards the
// sides, sliding sideways as the disc turns (`slide`) and breathing at stepped time (`boil`). Returns (signed distance,
// iso, < 0 inside; normal y blended over the near heads, -1 crown .. +1 belly; the nearest head's hash; 0..1 depth
// inside the nearest head, 0 at the seams between heads).
float4 tr_heads(float2 d, float R, float side, float cwF, float rLo, float rHi, float sink, float slide, float boil, float tb, float seed)
{
    float cw = R * cwF;
    float i0 = floor((d.x - slide) / cw);
    float dd = 1e3, nyw = 0.0, ws = 0.0, hid = 0.0, best = 1e3, inner = 0.0;
    [unroll] for (int k = -1; k <= 1; k++)
    {
        float i = i0 + (float)k;
        float h1 = q_hash1(i * 1.37 + seed), h2 = q_hash1(i * 2.71 + seed + 3.0);
        float xc = (i + 0.5 + 0.4 * (h1 - 0.5)) * cw + slide;
        float xn = xc / R;
        float edge = sqrt(saturate(1.0 - xn * xn));
        float r = cw * lerp(rLo, rHi, h2) * (side < 0.0 ? (0.30 + 0.70 * edge) : edge) * (1.0 + boil * sin(tb * 2.3 + h1 * 6.28));
        float2 cc = float2(xc, side * (R * TR_SF * edge - r * sink));
        float di = r > 0.03 ? length(d - cc) - r : 1e3;
        if (di < best) { best = di; hid = h1; inner = saturate(-di / max(0.35 * r, 1e-3)); }
        // the shading normal is blended between neighbouring heads (no hard seam where the nearest head changes)
        float wk = exp(-clamp(di, -cw, 3.0 * cw) / (0.10 * cw));
        nyw += wk * clamp((d.y - cc.y) / max(r, 1e-3), -1.0, 1.0); ws += wk;
        dd = qm_smin(dd, di, 0.22 * cw);
    }
    return float4(dd, nyw / max(ws, 1e-6), hid, inner);
}

// The tribulation cloud (round 3; slice review: "a flat painted disc in perspective: billow its silhouette in height,
// darker underside"). A storm cell over the creature, three parts back to front:
//   1 HEADS: cumulus towers rising over the far rim (two rows of heads, the small ones on top: the silhouette has
//     height), lit from above in the weather's own ramp, their bellies in shadow; in-cloud flashes light single heads
//     from within at the strikes (stepped);
//   2 the DISC, the cloud's base seen from below: dark billows turning slowly round the eye (mild twist), darker towards
//     the near edge; only the eye wall is lit from below by what burns (matter1's bright stop), and the eye holds the
//     matter's light; ridged veins of the matter's core flicker inside the billows at 12 Hz;
//   3 the UNDERSIDE: heavy dark lumps hanging from the near edge, a thin rim of the matter's light on their bellies only
//     while a strike burns.
// dark 0..1 (void, shadow, gravity, maw, demonic): the light becomes a rim of the matter round blackness. Colours: the E0
// cloud ramp of the variant pulled ~22 % towards matter1, so the cloud is weather first and the matter confirms it.
TrSky tr_sky(float2 p, float2 C, float R, float eyeR, float amt, float t, float spin, float seed, int v,
             float flash, float dark, TrRamp rm, inout QmPaint P)
{
    TrSky s; s.cover = 0.0; s.eyeD = 1e3; s.wall = 0.0; s.sr = 1e3;
    float2 d = p - C;
    float2 sc = float2(d.x, d.y / TR_SF) / R;
    float sr = length(sc); s.sr = sr;
    s.eyeD = (eyeR - sr) * R * lerp(1.0, TR_SF, abs(sc.y) / max(sr, 1e-3));
    [branch] if (amt > 0.002 && abs(d.x) < R * 1.3 && d.y > -R * (TR_SF + 0.36) && d.y < R * (TR_SF * 1.3 + 0.12))
    {
    float tm = t * (1.0 - Q_CALM);
    float tb = floor(t * 12.0) / 12.0 * (1.0 - Q_CALM);
    float lim = lerp(1.0, 0.45, _QB.z);
    float3 cs, cb, ch;
    tr_cloudRamp(v, cs, cb, ch);
    float3 ms = tr_col(rm, 0.02), mb = tr_col(rm, 0.24), mh = tr_col(rm, 0.74), mc = tr_col(rm, 0.95);
    cs = lerp(cs, ms, 0.22); cb = lerp(cb, mb, 0.22) * lerp(1.0, 0.6, dark); ch = lerp(ch, mb, 0.15) * lerp(1.0, 0.55, dark);
    float3 hs = tr_col(rm, 0.5);                                        // round 5: coloured shadows (tr_chroma)
    float gb = tr_lowChroma();                                          // fix round: gravity +0.10
    cs = tr_chroma(cs, hs, 0.35 + gb); cb = tr_chroma(cb, hs, 0.42 + gb); ch = tr_chroma(ch, hs, 0.42 + gb);
    float2 so = float2(seed * 0.0137, seed * 0.0071);
    float slide = spin * tm * 0.05 * R;

    // ---- 1 heads over the far rim
    float4 hA = tr_heads(d, R, -1.0, 0.30, 0.62, 1.00, 0.30, slide, 0.05, tb, seed);
    float4 hB = tr_heads(d + float2(0.0, R * TR_SF * 0.18), R, -1.0, 0.17, 0.55, 0.95, 0.10, slide * 1.3 + R * 0.08, 0.08, tb, seed + 17.0);
    float nH = qn_fbm(d / R * 2.6 + so + float2(tb * 0.015, 0.0)) - 0.5;
    float dH = qm_smin(hA.x, hB.x, 0.06 * R) + nH * 0.09 * R;
    float covH = saturate(0.5 - dH / max(0.05 * R, q_px())) * amt;
    float bw = saturate(0.5 + (hB.x - hA.x) / max(0.08 * R, 1e-3));
    float nyH = lerp(hB.y, hA.y, bw);
    float hidH = hA.x < hB.x ? hA.z : hB.z;
    float innH = hA.x < hB.x ? hA.w : hB.w;
    float litH = saturate(0.45 - 0.75 * nyH + 0.6 * nH);

    // ---- 2 the disc
    float th = spin * (0.30 * log(sr + 0.08) - tm * 0.20 / (0.30 + sr));
    float2 q = q_rot(sc, th);
    float n1 = qn_fbm(q * 0.70 + so);
    float n2 = qn_fbm(q * 1.80 + so + 0.37 + float2(0.0, tm * 0.015));
    float n = n1 * 0.66 + n2 * 0.34;
    float rim = smoothstep(0.50, 1.05, sr + 0.42 * (n1 - 0.5) + 0.12 * (n2 - 0.5));
    float eye = smoothstep(eyeR - 0.02, eyeR + 0.12, sr + 0.14 * (n - 0.5));
    float dens = n - 0.26 + 0.45 * (1.0 - rim) - 0.62 * rim;
    float cov = saturate(dens * 3.4) * eye * amt;
    s.wall = exp(-max(sr - eyeR, 0.0) * 5.0) * eye;
    float2 toL = -sc / max(sr, 1e-3) * 0.06;
    float nb = qn_fbm(q_rot(sc + toL, th) * 0.70 + so) * 0.66 + n2 * 0.34;
    float lit = saturate(0.5 + (n - nb) * 7.0);
    float farE = saturate(0.55 - 0.65 * sc.y);                    // 1 at the far rim .. 0 at the near edge

    // ---- 3 the hanging underside
    float4 hU = tr_heads(d, R, 1.0, 0.24, 0.45, 0.75, 0.55, -slide, 0.06, tb, seed + 41.0);
    float dU = hU.x + (qn_fbm(d / R * 3.1 + so + 1.7) - 0.5) * 0.07 * R;
    float covU = saturate(0.5 - dU / max(0.04 * R, q_px())) * amt * step(0.0, d.y + R * TR_SF * 0.2);

    s.cover = max(max(covH, cov), covU);
    // occlusion first: the whole storm is a dark body in the sky
    qm_shadeMap(P, s.cover * 0.9, cs * 0.8);
    // heads: crowns lit from above in the weather's light, bellies in shadow, billow texture
    float3 headC = lerp(cs * 0.85, lerp(cb, ch, 0.55), litH) * (0.88 + 0.24 * n2);
    qm_over(P, headC, covH * 0.96);
    // in-cloud flashes: single heads lit from within at the strikes (stepped, dimmed under the flash limiter)
    float on = step(0.80 - 0.30 * flash, q_hash1(hidH * 91.0 + floor(t * 9.0) * 3.7)) * (1.0 - Q_CALM);
    qm_emit(P, lerp(ch, mh, 0.55), covH * on * innH * (0.10 + 0.55 * flash) * saturate(0.3 + 0.7 * litH) * lim * (1.0 - 0.5 * dark));
    // disc: dark billows, darker towards the near edge, billow cores darker than their crowns
    float crown = saturate((dens - 0.05) * 2.2);
    float3 body = lerp(cs, cb, 0.25 + 0.55 * farE);
    body = lerp(body, cs * 0.8, crown * 0.45);
    body = lerp(body, lerp(cb, mb, 0.6) * 1.2, lit * 0.40 * s.wall);
    qm_over(P, body, cov * 0.95);
    // only the eye wall is lit from below (more at the strikes)
    float edgeL = saturate(cov * (1.0 - saturate(dens * 3.4 - 0.6)) * 2.2);
    float uk = (edgeL * 0.8 + 0.45 * lit * cov) * s.wall * (0.25 + 0.85 * flash) * lerp(1.0, 0.55, dark);
    qm_emit(P, mh, uk);
    float inEye = saturate(1.0 - sr / max(eyeR, 1e-3)) * amt;
    qm_shadeMap(P, inEye * dark * 0.8, cs * 0.5);
    qm_emit(P, lerp(mh, mc, 0.35), inEye * inEye * (0.18 + 0.7 * flash) * (1.0 - 0.7 * dark) + s.wall * eye * amt * dark * 0.35 * (0.4 + flash));
    // underside lumps: darkest part of the storm; a thin rim of the matter on their bellies while a strike burns
    qm_over(P, lerp(cs * 0.7, cs, saturate(-hU.y)), covU * 0.97);
    float belly = saturate(hU.y) * saturate(1.0 - abs(dU) / max(0.05 * R, 2.0 * q_px())) * amt;
    qm_emit(P, mh, belly * (0.04 + 0.55 * flash) * lerp(1.0, 0.6, dark));
    // veins: ridged lines of the matter's core stop that flicker inside the billows, stepped at 12 Hz
    [branch] if (Q_QUALITY >= 0.5 && cov > 0.05)
    {
        float rg = qn_ridge(q * 1.5 + so * 3.0 + float2(tb * 0.031, 0.0));
        float2 fc = q * 2.4 + so * 31.0, fi = floor(fc);
        float onV = step(0.82 - 0.15 * flash, q_hash(fi + tb * 7.31)) * (1.0 - Q_CALM) * lim;
        float vein = smoothstep(0.80, 0.93, rg) * cov * crown;
        qm_emit(P, mc, vein * (onV * (0.30 + 0.50 * flash) + 0.08 * s.wall));
    }
    }
    return s;
}

// A strike COLUMN / heaven PILLAR of the matter (round 3; the slice review found the ascension pillar "a smooth orange
// tube"). dx = signed iso distance from the column's wandering centre line, py = screen y (iso, down), w = half width,
// k = strength, flow = -1 (the matter streams up: fire, soul, acid ...) or +1 (it streams down from the sky). Painted by
// the family in matter1's ramp:
//   ragged edges whose tongues are re-seeded at 12 Hz, each side its own; bands that stream along the flow in steps;
//   darker channels (smoke, silt, shadow) between them; two braided core strands that wander; a short halo;
//   dark matters keep a near-black body with a hot rim.
// Returns the density for the caller's ONE qm_body call: structured (bands and channels), never flat, so the library's
// flames lick, ice facets and water foams along its inner edges, not only on its outline.
float tr_column(float dx, float py, float w, float k, float t, float seed, float dark, float flow, TrRamp rm, inout QmPaint P)
{
    float dens = 0.0;
    float d = abs(dx);
    [branch] if (k > 0.002 && d < w * 2.4 + 0.4)
    {
        float tm = t * (1.0 - Q_CALM);
        float tb = floor(t * 12.0) / 12.0 * (1.0 - Q_CALM);
        float side = dx < 0.0 ? 0.0 : 1.0;
        float wi = max(w, 0.15);
        float sd = seed * 0.013;
        // ragged edges: coarse lobes and fine tongues, stepped, streaming with the flow
        float nE = qn_fbm(float2(side * 0.37 + sd, py * 0.20 - tb * 0.55 * flow));
        float nF = qn_fbm(float2(side * 0.61 + sd + 0.5, py * 0.62 - tb * 1.30 * flow));
        float wb = w * (0.74 + 0.60 * (nE - 0.5) + 0.46 * (nF - 0.5));
        // streaming bands and darker channels (elongated along the column)
        float fl = qn_ridge(float2(dx * 0.10 + sd * 2.0, py * 0.16 - tb * 0.90 * flow));
        float chn = smoothstep(0.55, 0.85, qn_ridge(float2(dx * 0.30 + 0.31 + sd, py * 0.05 - tb * 0.40 * flow)));
        qm_underStroke(P, d - wb, 0.07, 0.55 * k, rm.s * 0.5);
        float body = qm_soft(d - wb, 0.05 + 0.04 * wi);
        float3 bc = tr_col(rm, saturate(lerp(0.36, 0.74, fl) - 0.26 * chn)) * (1.0 - 0.55 * dark);
        qm_over(P, bc, body * k * 0.92);
        // braided strands: two wandering core lines crossing; the front one brighter
        float ph = py * 1.25 / wi - tm * 3.2 * flow + sd * 40.0;
        float xs = w * (0.30 * sin(ph) + 0.14 * (nF - 0.5));
        float ws = qm_w(0.10 * wi);
        float fr = 0.5 + 0.5 * cos(ph);
        float s1 = q_strokeA(abs(dx - xs), ws) * lerp(0.45, 1.0, fr);
        float s2 = q_strokeA(abs(dx + xs), ws) * lerp(1.0, 0.45, fr);
        float core = max(max(s1, s2), 0.45 * qm_soft(d - w * 0.14, 0.05)) * body;
        qm_emit(P, tr_col(rm, 0.93), core * k * (0.85 - 0.45 * dark) * (0.65 + 0.35 * fl));
        qm_emit(P, tr_col(rm, 0.72), exp(-max(d - wb, 0.0) / (0.45 * wi + 0.12)) * k * 0.20 * (1.0 - body));
        qm_emit(P, tr_col(rm, 0.80), qm_stroke(d - wb, 0.04) * k * 0.6 * dark);
        dens = body * k * (0.50 + 0.50 * fl) * (1.0 - 0.35 * chn);
    }
    return dens;
}
// ---------------------------------------------------------------------------------------------- stage-5 heaven columns
// Fix round (catalogue review, ascension must-fix 1): "every lineage uses an identical silhouette ... at catalogue scale
// the column is a thin bright line for acid, nature, poison, water and wind, and only the hue changes. Vary the column by
// matter and widen it." The ascension's column now has a SHAPE per matter class (constant in a per-matter variant, so a
// variant compiles one class only) and is about twice as wide (half width 1.15 -> 1.85 cells, instead of 0.7 -> 1.5
// narrowed to 42 % behind the form):
//   0 BRAID   fire, lightning, soul, mind, gold, maw, force: the braided pillar of round 3 (tr_column), wider
//   1 SPOUT   water: a waterspout that sways like a rope and TWISTS (helical bands climbing round it), a waist, a funnel
//             into the cloud and a splash skirt at the creature's feet; foam on its rims
//   2 FUNNEL  wind: a tornado, a narrow rope at the ground flaring into the cloud, horizontal gust streaks sliding round it
//   3 STACK   earth, bone, ice, crystal: the column RISES from the ground block by block (rock slabs, vertebrae with side
//             processes, pointed ice / crystal prisms), the matter's light welling in the seams
//   4 RIP     void, shadow, space, disintegration: a vertical RIP in the world, a jagged lens of near-black between burning
//             lips, flakes peeling off the lips
//   5 HELIX   swarm, gravity, time: a rising helix of discrete motes (mites, debris chunks round a dark lens core, grains)
//   6 VINE    nature: three trunks winding round each other, growing from the ground into the cloud
//   7 GEYSER  acid, poison, gel: a geyser of rising globules (a lumpy, merging silhouette), bubbles climbing inside
//   8 SHAFTS  light: five ragged shafts fanning down from the tear, flickering in steps, motes falling through them
// Each returns the density for the caller's ONE qm_body call (the library adds the matter's texture over the shape).
#define TRC_BRAID 0
#define TRC_SPOUT 1
#define TRC_FUNNEL 2
#define TRC_STACK 3
#define TRC_RIP 4
#define TRC_HELIX 5
#define TRC_VINE 6
#define TRC_GEYSER 7
#define TRC_SHAFTS 8
int tr_colClass(int m)
{
    if (m == QM_WATER) return TRC_SPOUT;
    if (m == QM_WIND) return TRC_FUNNEL;
    if (m == QM_EARTH || m == QM_BONE || m == QM_ICE || m == QM_CRYSTAL) return TRC_STACK;
    if (m == QM_VOID || m == QM_SHADOW || m == QM_SPACE || m == QM_DISINT) return TRC_RIP;
    if (m == QM_SWARM || m == QM_GRAVITY || m == QM_TIME) return TRC_HELIX;
    if (m == QM_NATURE) return TRC_VINE;
    if (m == QM_ACID || m == QM_POISON || m == QM_GEL) return TRC_GEYSER;
    if (m == QM_LIGHT) return TRC_SHAFTS;
    return TRC_BRAID;
}
// classes that grow from the ground up (the others descend from the tear)
float tr_colRises(int c) { return (c == TRC_STACK || c == TRC_HELIX || c == TRC_VINE || c == TRC_GEYSER) ? 1.0 : 0.0; }
// a column silhouette (e: signed iso distance, < 0 inside) in matter1's ramp: dark seat (2.9), a body of ramp position
// `tone`, an emissive core share `glow` (core stop, 2.10), a short halo of the matter outside, a hot rim for dark matters
float tr_cPaint(float e, float tone, float glow, float k, float dark, TrRamp rm, inout QmPaint P)
{
    qm_underStroke(P, e, 0.07, 0.55 * k, rm.s * 0.5);
    float body = qm_soft(e, 0.06);
    qm_over(P, tr_col(rm, saturate(tone)) * (1.0 - 0.5 * dark), body * k * 0.92);
    qm_emit(P, tr_col(rm, 0.92), glow * body * k * (0.85 - 0.45 * dark));
    qm_emit(P, tr_col(rm, 0.72), exp(-max(e, 0.0) / 0.35) * step(0.0, e) * k * 0.14);
    qm_emit(P, tr_col(rm, 0.80), qm_stroke(e, 0.04) * k * 0.6 * dark);
    return body;
}
float trc_spout(float2 p, float Hc, float w, float k, float t, float seed, float dark, TrRamp rm, inout QmPaint P)
{
    float y = -p.y, h = saturate(y / Hc), tm = t * (1.0 - Q_CALM);
    float xc = (0.10 + 0.95 * h * h) * w * sin(h * 2.6 + tm * 0.9 + seed);
    float ws = w * (0.48 + 1.15 * h * h * h + 0.95 * exp(-max(y, 0.0) / 0.55));
    float dx = p.x - xc;
    float dens = 0.0;
    [branch] if (abs(dx) < ws * 1.3 + 0.5)
    {
        float n = qn_fbm(float2(dx * 0.6 + seed * 0.01 + step(0.0, dx) * 0.37, y * 0.55 - tm * 0.8));
        float e = abs(dx) - ws * (0.90 + 0.22 * (n - 0.5));
        float ang = asin(clamp(dx / max(ws, 0.05), -1.0, 1.0));
        float sp = frac(ang / Q_PI * 1.5 + y * 0.42 - tm * 1.3);
        float band = smoothstep(0.0, 0.16, sp) * (1.0 - smoothstep(0.40, 0.62, sp));
        float shade = 0.5 + 0.5 * cos(ang + 0.6);
        float body = tr_cPaint(e, 0.26 + 0.30 * shade + 0.30 * band, 0.0, k, dark, rm, P);
        qm_emit(P, tr_col(rm, 0.88), (q_strokeA(e + 0.06, qm_w(0.035)) * 0.55 + band * 0.22 * shade) * body * k);
        dens = body * (0.55 + 0.45 * band);
    }
    return dens;
}
float trc_funnel(float2 p, float Hc, float w, float k, float t, float seed, float dark, TrRamp rm, inout QmPaint P)
{
    float y = -p.y, h = saturate(y / Hc), tm = t * (1.0 - Q_CALM);
    float ws = w * (0.30 + 2.0 * pow(h, 1.5));
    float xc = 0.85 * w * sin(tm * 1.1 + h * 3.0 + seed) * (1.0 - h) * (1.0 - h) * smoothstep(0.0, 0.12, h);
    float dx = p.x - xc;
    float dens = 0.0;
    [branch] if (abs(dx) < ws * 1.3 + 0.5)
    {
        float nE = qn_fbm(float2(seed * 0.013 + step(0.0, dx) * 0.53, y * 0.35 - tm * 0.6));
        float e = abs(dx) - ws * (0.86 + 0.32 * (nE - 0.5));
        float ang = asin(clamp(dx / max(ws, 0.05), -1.0, 1.0));
        float st = qn_ridge(float2(ang * 0.9 + tm * 2.2, y * 1.6 + seed));
        float streak = smoothstep(0.60, 0.90, st);
        float body = tr_cPaint(e, 0.28 + 0.22 * (0.5 + 0.5 * cos(ang)) + 0.38 * streak, 0.0, k * 0.85, dark, rm, P);
        qm_emit(P, tr_col(rm, 0.86), streak * body * k * 0.30);
        // dust and debris carried round the funnel (stepped)
        float2 dq = float2(ang * ws * 1.2 + tm * 1.6, y * 1.0);
        float2 di = floor(dq / 0.55); float2 df = frac(dq / 0.55) - 0.5;
        float2 dh = q_hash2(di + seed);
        float dd = length((df - (dh - 0.5) * 0.5) * 0.55) - 0.05 - 0.04 * dh.y;
        qm_over(P, tr_col(rm, 0.12), q_fillA(dd) * step(dh.x, 0.25) * k * saturate(1.0 - abs(dx) / (ws + 0.3)));
        dens = body * (0.40 + 0.60 * streak);
    }
    return dens;
}
float trc_stack(float2 p, float Hc, float w, float k, float grow, float seed, float dark, int m, TrRamp rm, inout QmPaint P)
{
    float y = -p.y;
    float isB = (m == QM_BONE) ? 1.0 : 0.0, isI = (m == QM_ICE || m == QM_CRYSTAL) ? 1.0 : 0.0;
    float shh = lerp(lerp(1.05, 1.30, isI), 0.62, isB);
    float top = grow * (Hc + 0.6);
    float dens = 0.0;
    [branch] if (abs(p.x) < w * 2.2 + 0.4 && y > -0.3 && y < top + 0.3)
    {
        float id = floor(max(y, 0.0) / shh);
        float hA = q_hash1(id * 1.7 + seed), hB = q_hash1(id * 3.3 + seed + 5.0);
        float rise = saturate((top - id * shh) / shh);
        float yl = y - (id + 0.5) * shh + (1.0 - q_easeOut(rise)) * shh * 0.8;
        float bw = w * (0.72 + 0.38 * hA) * lerp(1.0, 0.60, isB);
        float2 q = float2(p.x - (hB - 0.5) * 0.35 * w * (1.0 - isB), yl);
        q = q_rot(q, (hA - 0.5) * 0.14 * (1.0 - isB) * (1.0 - isI));
        float hh = shh * 0.43;
        float e;
        if (isI > 0.5)        // a prism seen from the side: pointed top and bottom
            e = max(abs(q.x) - bw, abs(q.y) - hh + (abs(q.x) / max(bw, 0.1)) * 0.30 * shh);
        else if (isB > 0.5)   // a vertebra: rounded body and two tapering side processes
        {
            float vb = q_sdBox(q, float2(bw, hh * 0.80)) - 0.07;
            float pl = 1.9 * bw, ux = saturate(abs(q.x) / pl);
            float pr = max(abs(q.y + hh * 0.15) - 0.09 * (1.0 - ux) - 0.02, abs(q.x) - pl);
            e = min(vb, pr);
        }
        else                  // a rough rock slab, its edges broken
            e = q_sdBox(q, float2(bw, hh)) + (qn_fbm(q * 2.3 + id * 1.3 + seed * 0.01) - 0.5) * 0.16;
        e += step(rise, 0.001) * 10.0;
        float lit = saturate(0.5 - 0.30 * q.x / max(bw, 0.1) - 0.28 * q.y / max(hh, 0.1));
        float body = tr_cPaint(e, 0.20 + 0.42 * lit, 0.0, k, dark, rm, P);
        // the matter's light wells up in the seams between the blocks, strongest at the axis
        float seam = 1.0 - smoothstep(0.0, 0.14, abs(abs(yl) - shh * 0.5));
        qm_emit(P, tr_col(rm, 0.90), seam * exp(-abs(p.x) / (0.45 * w)) * step(y, top) * k * 0.75 * (1.0 - 0.6 * body) * (1.0 - 0.5 * dark));
        dens = body * 0.9;
    }
    return dens;
}
float trc_rip(float2 p, float Hc, float w, float k, float open, float t, float seed, float dark, TrRamp rm, inout QmPaint P)
{
    float y = -p.y, h = saturate(y / Hc), tm = t * (1.0 - Q_CALM);
    float tb = floor(t * 6.0) * (1.0 - Q_CALM);
    float xc = (tr_zig(y * 0.55 + seed, 1.0).x * 0.9 + 0.35 * tr_zig(y * 1.7 + seed * 2.0, 1.0).x) * w * 0.45 * smoothstep(0.0, 0.08, h);
    float lens = pow(saturate(sin(Q_PI * saturate(h * 0.94 + 0.04))), 0.5);
    float wr = w * 1.25 * lens * open + 0.05;
    float dx = p.x - xc;
    float dens = 0.0;
    [branch] if (abs(dx) < wr * 1.6 + 1.2)
    {
        float side = step(0.0, dx);
        float jag = tr_zig(y * 1.7 + side * 17.0 + seed + 0.37 * floor(tb * 0.5), 1.0).x + 0.35 * tr_zig(y * 5.0 + side * 5.0 + seed, 1.0).x;
        float e = abs(dx) - wr * (0.86 + 0.50 * jag);
        // the LIPS: a thick ragged band of the matter's own body round the tear (not a line), burning on its inner edge
        float lipW = (0.24 + 0.20 * w * lens) * open;
        float nL = qn_fbm(float2(y * 1.4 + side * 3.1, seed * 0.01 + 0.03 * tb));
        float eL = abs(e - 0.5 * lipW) - lipW * (0.55 + 0.7 * (nL - 0.5));
        qm_underStroke(P, eL, 0.06, 0.65 * k, rm.s * 0.3);
        float lipA = qm_soft(eL, 0.05);
        qm_over(P, tr_col(rm, 0.38 + 0.32 * nL), lipA * k * 0.95);
        // inside: the world is CUT, near-black, with slow streams of the matter's deep colours (the other side)
        float inside = qm_soft(e, 0.05);
        qm_shadeMap(P, inside * k * 0.95, rm.s * 0.1);
        float st = qn_ridge(float2(dx / max(wr, 0.2) * 0.9 + seed * 0.01, y * 0.32 - tm * 0.22));
        qm_over(P, lerp(tr_col(rm, 0.01), tr_col(rm, 0.28), smoothstep(0.55, 0.92, st)), inside * k * 0.92);
        qm_emit(P, tr_col(rm, 0.72), inside * exp(e / (0.30 * w + 0.05)) * k * 0.55);
        qm_emit(P, tr_col(rm, 0.92), q_strokeA(e, qm_w(0.045)) * k * 0.85);
        // flakes peeling off the lips and drifting outward
        float2 fq = float2(abs(dx) - wr - lipW - tm * 0.35, y + tm * 0.08);
        float2 fi = floor(fq / 0.42); float2 ff = frac(fq / 0.42) - 0.5;
        float2 fh = q_hash2(fi + float2(side * 13.0, seed));
        float2 fo = q_rot((ff - (fh - 0.5) * 0.4) * 0.42, fh.y * 6.28 + tm * 1.5);
        float fd = qm_sdTriangle(fo, 0.06, 0.18);
        float fk = step(fh.x, 0.30) * step(0.0, abs(dx) - wr - lipW) * (1.0 - smoothstep(0.2, 1.2, abs(dx) - wr - lipW)) * open;
        qm_over(P, tr_col(rm, 0.06), q_fillA(fd) * fk * k);
        qm_emit(P, tr_col(rm, 0.85), q_strokeA(fd, qm_w(0.012)) * fk * k * 0.8);
        dens = inside * 0.40 + lipA * 0.85;
    }
    return dens;
}
float trc_helix(float2 p, float Hc, float w, float k, float grow, float t, float seed, float dark, int m, TrRamp rm, inout QmPaint P)
{
    float y = -p.y, tm = t * (1.0 - Q_CALM);
    float top = grow * (Hc + 0.6);
    float dens = 0.0;
    float rH = w * (1.00 + 0.18 * sin(y * 0.7 + seed));
    [branch] if (abs(p.x) < rH + 0.8 && y > -0.4 && y < top + 0.4)
    {
        float isS = (m == QM_SWARM) ? 1.0 : 0.0, isG = (m == QM_GRAVITY) ? 1.0 : 0.0;
        float ds = lerp(lerp(0.34, 0.20, isS), 0.46, isG);
        float rad = lerp(lerp(0.13, 0.085, isS), 0.20, isG);
        float spd = 1.3;
        float vis = step(y, top);
        // a haze of the matter between the strands (gravity: a dark lens core that bends the light)
        float haze = qm_soft(abs(p.x) - rH * 0.95, 0.35) * vis;
        qm_shadeMap(P, haze * k * lerp(0.25, 0.55, isG), rm.s * 0.3);
        qm_over(P, tr_col(rm, 0.30), haze * k * lerp(0.30, 0.0, isG));
        qm_emit(P, tr_col(rm, 0.62), haze * k * 0.10);
        float core = exp(-(p.x * p.x) / (0.12 * w * w + 0.01)) * vis;
        qm_shadeMap(P, core * k * 0.6 * isG, rm.s * 0.1);
        float yy = (y - tm * spd) / ds - 0.5;
        float j0 = floor(yy);
        [unroll] for (int s = 0; s < 4; s++)
        {
            float ph0 = s * (Q_TAU / 4.0) + seed + (s > 1 ? 0.6 : 0.0);
            float rS = rH * (s > 1 ? 0.62 : 1.0);                       // an inner and an outer pair of strands
            [unroll] for (int o = 0; o < 2; o++)
            {
                float jj = j0 + o;
                float2 hj = q_hash2(float2(jj, s + seed));
                float yj = (jj + 0.5) * ds + tm * spd + (hj.x - 0.5) * ds * 0.3;
                float th = ph0 + yj * 0.75 + tm * 0.8;
                float xj = rS * sin(th), z = cos(th);
                float r = rad * (0.75 + 0.35 * z) * (0.75 + 0.5 * hj.y);
                float2 dq = float2(p.x - xj, y - yj);
                float d = isG > 0.5 ? q_sdBox(q_rot(dq, hj.x * 6.28 + tm * 1.7), float2(r, r * 0.7)) : length(dq * float2(1.0, 1.25)) - r;
                float keep = step(hj.y, 0.90) * step(yj, top) * step(0.0, yj);
                float a = q_fillA(d) * keep * (0.65 + 0.35 * (0.5 + 0.5 * z));
                qm_shadeMap(P, q_fillA(d - 1.5 * q_px()) * keep * 0.6 * k, rm.s * 0.4);
                qm_over(P, tr_col(rm, lerp(0.18, 0.72, 0.5 + 0.5 * z)), a * k);
                qm_emit(P, tr_col(rm, 0.90), a * k * (0.25 + 0.35 * saturate(z)) * (0.35 + 0.65 * QM_ACC[clamp(m, 0, 25)].w));
                qm_emit(P, tr_col(rm, 0.84), q_strokeA(d + 0.02, qm_w(0.015)) * keep * k * 0.5 * saturate(z + 0.3));
                dens = max(dens, a * (0.5 + 0.5 * z));
            }
        }
        dens = max(dens, haze * 0.25);
    }
    return dens;
}
float trc_vine(float2 p, float Hc, float w, float k, float grow, float t, float seed, float dark, TrRamp rm, inout QmPaint P)
{
    float y = -p.y, tm = t * (1.0 - Q_CALM);
    float top = grow * (Hc + 0.6);
    float dens = 0.0;
    [branch] if (abs(p.x) < w * 1.4 + 0.4 && y > -0.3 && y < top + 0.3)
    {
        float rV = w * 0.62, tw = w * 0.40;
        float zB = -2.0, eB = 1e3, aB = 0.0, eMin = 1e3;
        [unroll] for (int s = 0; s < 3; s++)
        {
            float th = s * (Q_TAU / 3.0) + y * 0.55 - tm * 0.25 + seed;
            float xs = rV * sin(th), z = cos(th);
            float ts = tw * (0.85 + 0.15 * z) * (1.0 - 0.6 * smoothstep(top - 1.6, top, y));
            float e = abs(p.x - xs) - ts;
            eMin = min(eMin, e);
            if (e < 0.0 && z > zB) { zB = z; eB = e; aB = (p.x - xs) / max(ts, 0.05); }
        }
        float e = (zB > -1.5 ? eB : eMin) + step(top, y) * 10.0;
        float bark = qn_ridge(float2(aB * 1.6 + y * 0.3, y * 2.4 + seed));
        float tone = 0.16 + 0.28 * (0.5 + 0.5 * zB) + 0.16 * (1.0 - aB * aB) + 0.12 * bark;
        float body = tr_cPaint(e, tone, 0.0, k, dark, rm, P);
        // the grooves between the trunks: sap light of the matter
        qm_emit(P, tr_col(rm, 0.86), q_strokeA(e, qm_w(0.03)) * step(-1.5, zB) * smoothstep(0.65, 0.95, bark) * k * 0.5);
        dens = body * 0.85;
    }
    return dens;
}
float trc_geyser(float2 p, float Hc, float w, float k, float grow, float t, float seed, float dark, TrRamp rm, inout QmPaint P)
{
    float y = -p.y, tm = t * (1.0 - Q_CALM);
    float top = grow * (Hc + 0.6);
    float dens = 0.0;
    [branch] if (abs(p.x) < w * 1.7 + 0.5 && y > -0.4 && y < top + 0.6)
    {
        float gs = 0.80 * w, spd = 1.1;
        float yy = (y - tm * spd) / gs, j0 = floor(yy);
        float e = 1e3;
        [unroll] for (int o = -1; o <= 1; o++)
        {
            float jj = j0 + o;
            float hj = q_hash1(jj * 1.3 + seed), hk = q_hash1(jj * 2.3 + seed + 4.0);
            float yc = (jj + 0.5) * gs + tm * spd;
            float xc = (hj - 0.5) * 0.50 * w;
            float r = w * (0.58 + 0.36 * hk) * (1.0 + 0.06 * sin(tm * 3.0 + jj));
            e = qm_smin(e, length(float2(p.x - xc, y - yc)) - r, 0.35 * w);
        }
        e = qm_smax(e, y - top, 0.4);
        e = max(e, -0.2 - y);
        float inner = saturate(-e / (0.6 * w));
        float body = tr_cPaint(e, 0.26 + 0.40 * inner, 0.22 * inner, k, dark, rm, P);
        // bubbles climbing inside: rings of the matter's bright stop
        float2 bq = float2(p.x, y - tm * 2.0);
        float2 bi = floor(bq / 0.42); float2 bf = frac(bq / 0.42) - 0.5;
        float2 bh = q_hash2(bi + seed);
        float rb = 0.06 + 0.07 * bh.y;
        float ring = q_strokeA(length((bf - (bh - 0.5) * 0.4) * 0.42) - rb, qm_w(0.02)) * step(bh.x, 0.30);
        qm_emit(P, tr_col(rm, 0.90), ring * body * k * 0.7);
        dens = body * 0.85;
    }
    return dens;
}
float trc_shafts(float2 p, float Hc, float w, float k, float t, float seed, float dark, TrRamp rm, inout QmPaint P)
{
    float y = -p.y, h = saturate(y / Hc), tm = t * (1.0 - Q_CALM);
    float dens = 0.0;
    float fan = w * 0.62 * (0.45 + 0.75 * h);
    [branch] if (abs(p.x) < fan * 2.6 + w)
    {
        [unroll] for (int i = 0; i < 5; i++)
        {
            float hi = q_hash1(i * 7.7 + seed);
            float xi = (i - 2.0) * fan + (hi - 0.5) * 0.3 * w;
            float wi = w * (0.20 + 0.18 * hi) * (0.7 + 0.5 * h);
            float fl = lerp(0.55 + 0.45 * step(0.3, q_hash1(i + floor(t * 6.0) * 1.7 + seed)), 0.85, Q_CALM);
            float dx = p.x - xi;
            float nE = qn_fbm(float2(i * 3.1 + step(0.0, dx) * 0.41, y * 0.8 - tm * 0.3));
            float e = abs(dx) - wi * (0.80 + 0.6 * (nE - 0.5));
            float a = qm_soft(e, 0.12) * fl;
            qm_underStroke(P, e, 0.05, 0.3 * k * fl, rm.s * 0.5);
            qm_over(P, tr_col(rm, 0.50 + 0.22 * hi), a * k * 0.50);
            qm_emit(P, tr_col(rm, 0.84), a * k * 0.40 * (0.6 + 0.4 * h));
            dens = max(dens, a);
        }
        // motes falling through the shafts
        float2 mq = float2(p.x, y + tm * 1.5);
        float2 mi = floor(mq / 0.38); float2 mf = frac(mq / 0.38) - 0.5;
        float2 mh = q_hash2(mi + seed);
        float md = length((mf - (mh - 0.5) * 0.5) * 0.38) - 0.035;
        qm_emit(P, tr_col(rm, 0.92), q_fillA(md) * step(mh.x, 0.22) * dens * k * 0.9);
        dens *= 0.6;
    }
    return dens;
}
// dispatch (cls is a compile-time constant in a per-matter variant)
float tr_heavenColumn(int cls, int m, float2 p, float xc, float Hc, float w, float k, float grow, float t, float seed, float dark,
                      float flow, TrRamp rm, inout QmPaint P)
{
    float d = 0.0;
    [branch] if (k > 0.002)
    {
        if (cls == TRC_SPOUT) d = trc_spout(p, Hc, w, k, t, seed, dark, rm, P);
        else if (cls == TRC_FUNNEL) d = trc_funnel(p, Hc, w, k, t, seed, dark, rm, P);
        else if (cls == TRC_STACK) d = trc_stack(p, Hc, w, k, grow, seed, dark, m, rm, P);
        else if (cls == TRC_RIP) d = trc_rip(p, Hc, w, k, saturate(grow), t, seed, dark, rm, P);
        else if (cls == TRC_HELIX) d = trc_helix(p, Hc, w, k, grow, t, seed, dark, m, rm, P);
        else if (cls == TRC_VINE) d = trc_vine(p, Hc, w, k, grow, t, seed, dark, rm, P);
        else if (cls == TRC_GEYSER) d = trc_geyser(p, Hc, w, k, grow, t, seed, dark, rm, P);
        else if (cls == TRC_SHAFTS) d = trc_shafts(p, Hc, w, k, t, seed, dark, rm, P);
        else d = tr_column(p.x - xc, p.y, w, k, t, seed, dark, flow, rm, P);
    }
    return d;
}
// A matter-coloured strike leader (the 1-3 frame bolt that announces a strike): a jagged path from T (sky) to the
// ground at the origin. Dark under-stroke first, then the matter's body and core (contract 2.9 / 2.10); k = strength.
void tr_leader(float2 p, float2 T, float seed, float k, float width, float sharp, TrRamp rm, inout QmPaint P)
{
    float len = max(-T.y, 0.5);
    float h = -p.y / len;
    [branch] if (k > 0.002 && h >= -0.05 && h <= 1.05)
    {
    float amp = 0.10 * len, f1 = 3.0 + 0.45 * len;
    float xc = tr_pathX(h, T.x, seed, amp, sharp, f1);
    float d = abs(p.x - xc) * 0.85;
    // one fork, leaving the trunk at 35-75 % of the height
    float hf = 0.35 + 0.4 * q_hash1(seed * 3.7), bl = 0.22;
    float tb = (hf - h) / bl;
    float side = q_hash1(seed * 7.9) > 0.5 ? 1.0 : -1.0;
    float xf = tr_pathX(hf, T.x, seed, amp, sharp, f1) + side * tb * bl * len * 0.6 + tr_zig(tb * 4.0 + seed, sharp).x * amp * 0.6;
    float dB = (tb > 0.0 && tb < 1.0) ? abs(p.x - xf) * 0.8 : 1e3;
    float wT = qm_w(width * (0.55 + 0.45 * saturate(1.0 - h)));
    float wB = qm_w(width * 0.55 * saturate(1.0 - tb));
    qm_underStroke(P, d, wT * 1.6, 0.55 * k, tr_col(rm, 0.0) * 0.5);
    qm_underStroke(P, dB, wB * 1.4, 0.45 * k, tr_col(rm, 0.0) * 0.5);
    float body = max(q_strokeA(d, wT * 1.5), q_strokeA(dB, wB * 1.3));
    float core = max(q_strokeA(d, wT * 0.5), q_strokeA(dB, wB * 0.4));
    qm_over(P, tr_col(rm, 0.62), body * k * 0.9);
    qm_emit(P, tr_col(rm, 0.96), core * k * 0.9);
    qm_emit(P, tr_col(rm, 0.7), exp(-max(min(d - wT, dB - wB), 0.0) / (3.0 * wT + 0.05)) * k * 0.18);
    }
}
// Paint the colossus (fo from tr_colossus) so that the NEW FORM reads first and the matter second: a dark outline, an
// opaque two-tone body of the matter lit by the tile's relief, a lit upper edge, and the tile's own detail (eyes, mane,
// markings) burning in the matter's core stop. Returns the density the caller hands to its ONE qm_body call: a skin
// along the outline (the matter licks, frosts, drips ... off the silhouette) and a thin presence inside.
float tr_paintForm(float4 fo, float2 hx, float shown, float t, float seed, TrRamp rm, inout QmPaint P)
{
    float dens = 0.0;
    float halo = hx.x, fil = hx.y;
    // fix round: the tile's free-floating white (a halo, a nimbus) is light of the matter round the form, not a piece of
    // its body: a soft glow in the matter's bright stop with a brighter core, no contour (so no "frame" and no "eyes")
#ifndef EV_NO_HALO
    [branch] if (shown > 0.002 && halo > 0.01 && fo.x > -0.05)
    {
        float hk = smoothstep(0.03, 0.30, halo) * shown;
        qm_emit(P, tr_col(rm, 0.80), hk * 0.55);
        qm_emit(P, tr_col(rm, 0.94), smoothstep(0.22, 0.45, halo) * shown * 0.45);
    }
#endif
    [branch] if (shown > 0.002 && fo.x < 1.0)
    {
        float px = q_px();
        float fill = saturate(0.5 - fo.x / px) * shown;
        // round 4: a soft dark aura round the silhouette (the matter behind it is pushed back), so the new form reads
        // against its own pillar / flames instead of as matter on matter
        qm_shadeMap(P, exp(-max(fo.x, 0.0) / 0.30) * step(0.0, fo.x) * shown * 0.50, rm.s * 0.30);
        // a dark contour 1-2 px wider than the body: the silhouette reads on the fire, the cloud and the map alike
        qm_underStroke(P, fo.x, 0.07, 0.8 * shown * (1.0 - fil), rm.s * 0.35);
        float n = qn_fbm(float2(fo.w * 3.0, fo.x * 2.0) + float2(seed * 0.01, -t * 0.05));
        // body: the matter's shadow at the feet to its body stop at the head, modelled by the tile's relief
        float lv = 0.14 + 0.30 * fo.z + 0.16 * (1.0 - fo.w) + 0.10 * (n - 0.5);
        qm_over(P, tr_col(rm, lv), fill * 0.95 * (1.0 - fil));
        // fix round 2: line-art strokes (wings, horns, crowns: fil) are LIGHT of the matter, not opaque body: a soft
        // emissive stroke in the bright stop, barbed across its length like feathers (stepped shimmer, 2.14)
        [branch] if (fil > 0.01)
        {
            float soft = saturate(0.5 - fo.x / 0.10) * shown * fil;
            float barb = 0.72 + 0.28 * step(0.5, frac(fo.w * 26.0 + floor(t * 8.0 * (1.0 - Q_CALM)) * 0.37));
            qm_over(P, tr_col(rm, 0.66), soft * 0.30);
            qm_emit(P, tr_col(rm, 0.88), soft * 0.80 * barb);
        }
        // lit upper contour and the tile's own detail (eyes, mane, markings) burning in the core stop
        qm_over(P, tr_col(rm, 0.84), q_strokeA(fo.x + 0.05, qm_w(0.035)) * shown * saturate(fo.z * 1.8 + 0.2) * 0.9 * (1.0 - fil));
        qm_emit(P, tr_col(rm, 0.96), saturate(fo.y * 2.6 - 0.25) * fill * 0.85);
        // the matter's skin: OUTSIDE the outline only (flames lick off it, frost grows off it ...), thin presence inside
        dens = (saturate(1.0 - abs(fo.x - 0.10) / 0.22) * 0.7 * step(-0.02, fo.x) + 0.12 * fill) * shown;
    }
    return dens;
}
// matter2 as a light secondary component (contract 2.5, compound recipes), painted by the family instead of the deferred
// accent field (whose flush is the largest single compile cost of a variant: FAMILY_DOMAIN.md 9.1): one hash-grid of
// motes in matter2's ramp, moving as QM_ACC says the matter moves (rise, fall, swirl, inward, outward, jitter, drift),
// emissive matters with a small core light. p in iso units; region 0..1; w = weight of matter2.
void tr_motes2(int m, int v, float2 p, float t, float region, float w, float seed, inout QmPaint P)
{
    [branch] if (m > 0 && w > 0.0 && region > 0.002 && Q_QUALITY >= 0.5)
    {
        float4 T = QM_ACC[clamp(m, 0, 25)];
        int mo = (int)T.y;
        float tm = t * lerp(1.0, 0.25, Q_CALM);
        float2 vel = mo == 0 ? float2(0.1, -0.9) : (mo == 1 ? float2(-0.06, 0.8) : (mo == 6 ? float2(0.7, -0.1) : float2(0.0, 0.0)));
        float2 q = p - vel * tm * 1.4;
        if (mo == 2) q = q_rot(p, tm * 0.6 / (0.8 + 0.15 * length(p)));
        if (mo == 3 || mo == 4) q = p * exp2((mo == 3 ? 1.0 : -1.0) * frac(tm * 0.3));
        float cell = 0.9;
        float2 g = q / cell + seed * 0.0131, id = floor(g), f = frac(g) - 0.5;
        float2 h = q_hash2(id + 31.0);
        float keep = step(h.x, 0.45);
        float2 o = (f - (h - 0.5) * 0.5) * cell;
        if (mo == 5) o += (q_hash2(id + floor(tm * 12.0)) - 0.5) * 0.08 * (1.0 - Q_CALM);
        float r = max(T.z * 0.45 * lerp(0.8, 1.2, h.y), 1.6 * q_px());
        float d = length(o * float2(1.0, 0.8)) - r;
        float a = q_fillA(d) * keep * region * w;
        float3 s = qm_color(m, v, 0.05), b = qm_color(m, v, 0.62);
        qm_shadeMap(P, q_fillA(d - 1.2 * q_px()) * keep * region * w * 0.5, s);
        qm_over(P, b, a * 0.9);
        qm_emit(P, b, a * T.w * 0.45);
    }
}
// ---------------------------------------------------------------------------------------------- stage-4 beat: the ground breaks
// Round 3 (slice review: "stages 1-4 differ only by scale"). At stage 4 the last strikes crack the land open round the
// creature: N jagged radial cracks grow from the cell (lenF 0..1 of Rk) and a ring crack opens at Rk; the matter's light
// wells up in each seam between dark lips, and the ring later erupts (the caller's body claimant). g = ground
// coordinates (circle metric), Rk in cells, glow 0..1. Widths are converted to the screen by the ground's tilt (TR_GF).
// Returns (distance to the ring crack, ground units; 1 on a radial crack).
float2 tr_cracks(float2 g, float Rk, float lenF, float ringA, float glow, float seed, float dark, TrRamp rm, inout QmPaint P)
{
    float2 o = float2(1e3, 0.0);
    float gr = length(g);
    [branch] if (gr < Rk * 1.3 + 0.4 && max(lenF, ringA) > 0.002)
    {
        float ga = atan2(g.y, g.x);
        float sa = sin(ga), ca = cos(ga);
        // radial cracks
        float N = 7.0, sec = Q_TAU / N;
        float kk = floor(ga / sec + 0.5);
        float ak = kk * sec + (q_hash1(kk + seed) - 0.5) * sec * 0.45;
        float wig = (tr_zig(gr * 2.4 + kk * 7.1 + seed, 0.9).x + 0.45 * tr_zig(gr * 6.1 + kk * 3.3, 0.9).x) * 0.42 / max(gr, 0.7);
        float da = ga - ak - wig;
        da -= Q_TAU * floor(da / Q_TAU + 0.5);
        float L = Rk * lenF * (0.78 + 0.22 * q_hash1(kk * 3.3 + seed));
        float onR = smoothstep(0.30, 0.55, gr) * (1.0 - smoothstep(L - 0.35, L, gr)) * step(0.002, lenF);
        float dRad = abs(da) * gr * sqrt(sa * sa + TR_GF * TR_GF * ca * ca);         // across a radial crack, on screen
        float nW = qn_fbm(float2(gr * 0.9 + kk * 0.37, ga * 1.3) + seed * 0.011);
        float wR = lerp(0.11, 0.03, saturate(gr / max(L, 0.1))) * (0.55 + 0.9 * nW);
        // the ring crack, jagged
        float rj = Rk + tr_zig(ga * 8.0 + seed, 0.9).x * 0.26 + 0.09 * tr_zig(ga * 23.0 + seed * 3.0, 1.0).x;
        float dK = abs(gr - rj);
        float dRing = dK * sqrt(ca * ca + TR_GF * TR_GF * sa * sa);
        float rv = smoothstep(0.0, 1.0, ringA * 1.4 - 0.4 * q_hash1(floor(ga * 3.0) + seed));   // the ring opens in pieces
        float nK = qn_fbm(float2(ga * 1.7, 0.5) + seed * 0.017);
        rv *= smoothstep(0.30, 0.42, nK + 0.12);                                    // the ring is broken into pieces
        float wK = (0.05 + 0.13 * nK) * rv;
        // lips (dark), seam (the matter), light welling up (core stop), dark matters: black seam with a hot rim
        float lipR = q_strokeA(dRad, qm_w(wR * 2.6)) * onR, lipK = q_strokeA(dRing, qm_w(wK * 2.4 + 0.02)) * rv;
        qm_shadeMap(P, max(lipR, lipK) * 0.75, rm.s * 0.35);
        float seamR = q_strokeA(dRad, qm_w(wR)) * onR, seamK = q_strokeA(dRing, qm_w(wK)) * rv;
        float seam = max(seamR, seamK);
        qm_over(P, tr_col(rm, lerp(0.55, 0.05, dark)), seam * 0.95);
        qm_emit(P, tr_col(rm, lerp(0.92, 0.75, dark)), seam * glow * lerp(0.9, 0.35, dark) + max(lipR, lipK) * glow * 0.10);
        // the light spills over the lips onto the plates (a glow ON the ground, so the seam reads as a fissure, not a line)
        float spill = max(exp(-dRad / 0.22) * onR, exp(-dRing / 0.28) * rv);
        qm_emit(P, tr_col(rm, 0.62), spill * glow * 0.32 * (1.0 - 0.6 * dark));
        // the plates between the cracks tilt: alternate sectors catch a little light / sink into shade
        float tilt = (q_hash1(kk * 5.7 + floor(saturate(gr / max(Rk, 0.1)) * 2.0) + seed) - 0.5) * saturate(lenF * 2.0) * step(gr, Rk * 1.02);
        qm_shadeMap(P, max(-tilt, 0.0) * 0.45, rm.s * 0.4);
        o = float2(dK, onR);
    }
    return o;
}
#endif
