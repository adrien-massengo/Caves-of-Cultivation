// QEB v0.5.3 ornaments: holy and demonic alignment layers (ART_TECH_CONTRACT 2.4; ART_DIRECTION Part II) and lineage
// motifs (contract 6; ART_DIRECTION Part III). Original procedural work of this project; owner: group-B matter artist.
// Include after QebMatter.cginc (uses qm_color and the qb_ helpers of QebMatterB.cginc).
//
// Rules kept here: an ornament ENHANCES the matter and never replaces it: holy light sits mostly OUTSIDE the matter's
// silhouette (d < 0), on a darkened surround, in saturated gold, and covers at most ~25 % of the matter; demonic is
// crimson AND black, hooked, jerky (2-frame holds), never pink or white. Motifs are matter-filled silhouettes (the
// ramp of matter m at the current variant, its own texture, a dark under-stroke and a bright rim), >= 3 cells at
// technique scale (c.scale >= 1.5), static in reduced motion, dropped at quality 0. Unimplemented motifs draw nothing.
// Motifs deliberately do NOT call qm_body: one more call site of the whole matter dispatch multiplies the fxc
// compile time of every family (MATTER_B.md, "compile time").
#ifndef QEB_ORNAMENT_INCLUDED
#define QEB_ORNAMENT_INCLUDED

// holy style (bake-off, MATTER_B.md): 1 = halo arcs, rays and falling feathers (chosen), 2 = descending sacred-script columns
#ifndef QO_HOLY_STYLE
#define QO_HOLY_STYLE 1
#endif
// lab-only compile filter, as QEB_ONLY_MATTER: 0 = every motif
#ifndef QEB_ONLY_MOTIF
#define QEB_ONLY_MOTIF 0
#endif
#define QO_ON(id) (QEB_ONLY_MOTIF == 0 || QEB_ONLY_MOTIF == (id))

static const float3 QO_GOLD_S = float3(0.290, 0.204, 0.086);   // #4a3416
static const float3 QO_GOLD_B = float3(0.659, 0.510, 0.247);   // #a8823f
static const float3 QO_GOLD_H = float3(0.910, 0.773, 0.416);   // #e8c56a
static const float3 QO_GOLD_C = float3(1.000, 0.953, 0.784);   // #fff3c8
static const float3 QO_IVORY = float3(0.957, 0.918, 0.816);    // #f4ead0
static const float3 QO_ROSE = float3(0.910, 0.659, 0.627);     // #e8a8a0
static const float3 QO_RED_S = float3(0.071, 0.016, 0.024);    // #120406
static const float3 QO_RED_B = float3(0.353, 0.059, 0.078);    // #5a0f14
static const float3 QO_RED_H = float3(0.769, 0.125, 0.165);    // #c4202a
static const float3 QO_EMBER = float3(1.0, 0.541, 0.353);      // #ff8a5a
static const float3 QO_BLACK = float3(0.039, 0.020, 0.024);    // #0a0506

// a feather: vesica with a central quill and barbs angled toward the tip; p in the feather's frame (x along the shaft,
// tip at +x). len = half-length (>= 4 px long at every scale). Round 3: wider vane, a gold edge, a darker quill line,
// barbs as soft stripes, a dark under-stroke so it reads on any map
void qo_feather(float2 p, float len, float k, float3 edge, inout QmPaint P, float turn = 1.0)
{
    [branch] if (k <= 0.0) return;
    float px = q_px();
    len = max(len, 3.0 * px);
    float2 q = p - float2(0.0, (p.x / len) * (p.x / len) * len * 0.08);      // a slight curve of the shaft
    float vw = max(abs(turn), 0.18);                                         // round 4: seen edge-on while it turns
    float d = qm_sdVesica(float2(q.x, q.y / vw), len, len * 0.34) * vw;
    float f = qm_fill(d);
    qm_shadeMap(P, k * qm_fill(d - 1.2 * px) * 0.4, QO_GOLD_S);
    qm_over(P, lerp(QO_IVORY, edge, smoothstep(-0.9 * px, 0.0, d) * 0.7), k * f);
    qm_emit(P, QO_GOLD_H, k * f * 0.12);
    float barb = smoothstep(0.3, 0.7, frac(q.x / (len * 0.2) - abs(q.y) / (len * 0.12 * vw)));
    qm_over(P, lerp(QO_GOLD_B, QO_IVORY, 0.35), k * f * barb * step(1.0 * px, abs(q.y)) * 0.45);   // barbs: darker stripes on the pale vane
    qm_over(P, QO_GOLD_S * 0.8, k * qm_fill(max(abs(q.y) - 0.75 * px, abs(q.x + len * 0.15) - len * 1.15)));   // the dark quill line (1.5 px)
}

// ------------------------------------------------------------------------------------------------ holy
// Holy (style 1, bake-off winner; round 3 rework, MATTER_REVIEW_R2 section 5): ENHANCES the matter, never bleaches it
// (the matter keeps its own variant-5 ramp; nothing is laid over its interior): a darkened warm surround; a warm GOLD
// BACKLIGHT on the matter's own edge (a thin inner band, added light, so fire and water keep their colour and gain a gold
// rim); 4-6 SOFT UNEQUAL RAYS behind the silhouette (outside only); a HALO of 3 partial gold arcs of different radii
// centred ABOVE the subject (the component origin), 2 px wide with soft glow and dark under-strokes, the middle one
// carrying sacred script; IVORY FEATHERS 0.45-0.65 cell long with a quill and a gold edge, swaying as they fall; gold
// glints; rose at the end of life; a ground ring of script at signature importance.
void qo_holy(QmCtx c, float d, float w, inout QmPaint P)
{
    float px = q_px(); float imp = saturate((c.energy - 0.5) * 2.0);
    float r = length(c.p), th = qb_ang(c.p);
    float spd = qb_mo();
    float outside = step(d, 0.0);
    float rb = max(r + d, 0.3);
    float rose = smoothstep(0.6, 1.0, c.age);
    // 1. a darkened, warm surround so the gold reads by saturation, not by white
    qm_shadeMap(P, w * smoothstep(-1.6, -0.2, d) * smoothstep(0.1, -0.3, d) * 0.3, QO_GOLD_S);
    // (no continuous edge light: an even band would read as an outline)
#if QO_HOLY_STYLE == 2
    // 2b. descending columns of sacred script, with a soft shaft behind each column
    float cw = 0.62;
    float col = floor(c.p.x / cw + 0.5); float hc = q_hash(float2(col, c.seed + 3.0));
    float lx = c.p.x - col * cw;
    float fall = c.t * (0.45 + 0.25 * hc) * spd;
    float gy = c.p.y + fall + hc * 5.0;
    float gs = 0.2;
    float gi = floor(gy / (gs * 2.4));
    float2 gl = float2(lx, gy - (gi + 0.5) * gs * 2.4) / gs;
    float colOn = step(0.3, hc) * smoothstep(-1.6, -0.2, d) * (1.0 - 0.6 * step(0.0, d));
    float rd = q_rune(gl, gi * 3.0 + col * 17.0 + c.seed) * gs;
    float inCell = step(abs(gl.x), 1.1) * step(abs(gl.y), 1.1);
    qm_emit(P, QO_GOLD_B, w * colOn * exp(-abs(lx) / 0.12) * 0.12);
    qm_underStroke(P, rd, 0.7 * px, 0.55 * w * colOn * inCell, QO_GOLD_S);
    qm_over(P, QO_GOLD_H, w * colOn * inCell * qm_fill(rd - 0.75 * px) * (0.55 + 0.45 * q_hash(float2(gi, col))));
#else
    // 2a. 4-6 unequal soft rays behind the matter (outside only), slowly breathing; gold laid over + a little glow
    float nr = 4.0 + floor(2.0 * imp + 0.5);
    float ry = qb_thickRays(c.p, nr, rb + 2.2 + 1.2 * imp, 0.4 + 0.18 * imp, c.seed + 2.0, lerp(c.t * 0.5, 0.0, Q_CALM));
    float rk = w * ry * outside * smoothstep(0.0, -0.15, d) * smoothstep(-3.3, -1.2, d) * smoothstep(0.9, 1.8, r);   // round 4: rays never meet at the origin
    qm_over(P, lerp(QO_GOLD_B, QO_GOLD_H, 0.6), rk * 0.55);
    qm_emit(P, lerp(QO_GOLD_B, QO_GOLD_H, smoothstep(-1.5, 0.0, d)), rk * 0.7);
    // 3. the HALO: 3 partial arcs of different radii on an iso ellipse CENTRED ABOVE THE SUBJECT, turning slowly in
    //    alternate senses, 2 px gold with a soft glow and a dark under-stroke; hidden where they would cross the matter.
    //    The middle arc carries a line of sacred script.
    float2 hc = float2(0.0, -(1.0 * c.scale + 0.45));
    float2 hp = (c.p - hc) * float2(1.0, 1.25);
    float hr = length(hp), hth = qb_ang(hp);
    [loop] for (int i = 0; i < 3; i++)
    {
        float on = step(i, 1.0 + imp * 1.5);
        float rad = 0.55 + 0.5 * i + 0.05 * i * i;
        float half_ = (0.75 + 0.35 * i) * (1.0 + 0.25 * imp);              // inner arc short, outer long
        float ctr = -Q_PI * 0.5 + (i == 1 ? -1.0 : 1.0) * (0.35 * sin(c.t * 0.25 * spd + i * 2.1)) + (i - 1.0) * 0.35;
        float da = abs(qb_wrapAng(hth - ctr));
        float arc = smoothstep(half_, half_ - 0.25, da);
        float dd = (hr - rad) / 1.25;
        float ak = w * arc * on * (1.0 - 0.85 * smoothstep(-0.1, 0.1, d));
        qm_shadeMap(P, ak * q_strokeA(dd, 1.7 * px) * 0.35, QO_GOLD_S);         // a thin dark seat (no thick glow: round 4)
        qm_over(P, lerp(i == 1 ? lerp(QO_IVORY, QO_GOLD_H, 0.4) : QO_GOLD_H, QO_ROSE, rose * 0.4), ak * q_strokeA(dd, 1.0 * px));
        qm_emit(P, QO_GOLD_H, ak * exp(-abs(dd) / (1.2 * px)) * 0.12);
        // sacred script riding the outer arc (glyphs >= 4 px, gold on a dark seat)
        [branch] if (i == 2)
        {
            float al = (hth - ctr) * rad;
            float gs = 0.13; float gi = floor(al / (gs * 2.6));
            float2 gl = float2(al - (gi + 0.5) * gs * 2.6, dd + 0.2) / gs;
            float rd = q_rune(gl, gi + c.seed * 3.0) * gs;
            float inC = step(abs(gl.x), 1.1) * step(abs(gl.y), 1.1);
            qm_underStroke(P, rd, 0.8 * px, 0.6 * ak * inC, QO_GOLD_S);
            qm_over(P, QO_GOLD_H, ak * inC * q_strokeA(rd, 0.75 * px) * 0.95);
        }
    }
#endif
    // 4. ivory feathers 0.45-0.65 cell long falling with sway around (and sparsely over) the matter, in every frame
    [loop] for (int j = 0; j < 2; j++)
    {
        float2 fp = c.p + float2(j * 0.47, c.t * (0.45 + 0.15 * j) * spd + j * 0.31);
        float4 h; float2 o = qb_grid(fp, 1.15, c.seed + 6.0 + j * 3.0, h);
        float sw = sin(c.t * Q_TAU * 0.7 * spd + h.y * 6.0) * (1.0 - Q_CALM);
        o -= float2(sw * 0.14, 0.0);
        o = q_rot(o, 1.1 + sw * 0.6 + (h.z - 0.5) * 0.8);
        float fk = step(h.x, 0.2 + 0.1 * imp) * smoothstep(-2.6, -0.5, d) * (1.0 - 0.7 * step(0.15, d));
        qo_feather(o, 0.23 + 0.09 * h.w, w * fk, lerp(QO_GOLD_H, QO_ROSE, rose), P, cos(c.t * 1.7 * spd + h.z * 6.0) * (1.0 - Q_CALM) + Q_CALM);
    }
    // 5. glints (1-2 px points) turning rose at the end of life
    float4 h2; float2 o2 = qb_grid(c.p + float2(0.0, c.t * 0.15 * spd), 0.5, c.seed + 8.0, h2);
    float tw = step(h2.x, 0.16) * lerp(saturate(sin(c.t * 6.0 * spd + h2.y * 30.0)), 0.7, Q_CALM) * smoothstep(-1.4, -0.1, d);
    qm_emit(P, lerp(QO_GOLD_C, QO_ROSE, rose), w * tw * qm_fill(length(o2) - 0.75 * px) * 1.1);
    // 6. at signature scale and above: a ground ring of script around the matter
    float sig = smoothstep(0.5, 0.65, imp);
    [branch] if (sig > 0.0)
    {
        float rr = 0.9 * c.scale + 0.4;
        float rd = q_runeRing((c.p - float2(0.0, 0.35 * c.scale)) * float2(1.0, 2.2), rr, floor(rr * 8.0), 0.11, c.t * 0.08 * spd, c.seed);
        float vis = 1.0 - 0.8 * smoothstep(-0.1, 0.1, d);
        qm_underStroke(P, rd, 0.6 * px, 0.45 * w * sig * vis, QO_GOLD_S);
        qm_over(P, QO_GOLD_H, w * sig * vis * q_strokeA(rd, 0.75 * px) * 0.9);
    }
}

// ------------------------------------------------------------------------------------------------ demonic
// Demonic (round 3 rework, MATTER_REVIEW_R2 section 5): the matter stays visible (nothing over its interior beyond a
// thin edge): black smoke in PATCHES outside the silhouette; hooked crimson thorns in 3-5 CLUSTERS with bare spans
// between them (no thorn stubs or dots elsewhere: the dotted contour is gone); two dark HORNS above the subject; at
// signature importance 2-4 ARCS OF RUNES on black smoke on circles round the subject (not following its contour), runes
// >= 4 px drawn one by one in jerks; chains at technique importance; corrupted embers. Jerky motion: 7.5 steps / s.
float qo_horn(float2 q, float R0, float a0, float span, float w0)
{
    float a = qb_ang(q);
    float u = saturate(qb_wrapAng(a - a0) / span);
    float rr = R0 * (1.0 - 0.25 * u);
    return max(abs(length(q) - rr) - w0 * (1.0 - u) - 0.4 * q_px(), -min(qb_wrapAng(a - a0), span - qb_wrapAng(a - a0)) * R0);
}
void qo_demon(QmCtx c, float d, float w, inout QmPaint P)
{
    float px = q_px(); float imp = saturate((c.energy - 0.5) * 2.0);
    float r = length(c.p), th = qb_ang(c.p);
    float tj = qb_step(c.t, 7.5);
    float rb = max(r + d, 0.3);
    // 1. black smoke in patches outside the silhouette (never over its interior)
    float sm = qn_fbm(c.p * 0.22 + float2(0.0, -c.t * 0.08 * qb_mo()));
    qm_shadeMap(P, w * smoothstep(-1.0, -0.15, d) * step(d, 0.0) * smoothstep(0.5, 0.68, sm) * 0.65, QO_BLACK);
    // a thin corrupted edge on the matter (dark red-black inner band, 1-2 px)
    qm_shadeMap(P, w * smoothstep(0.0, 0.03, d) * smoothstep(0.12, 0.04, d) * 0.5, QO_RED_S);
    // 2. hooked thorns in 3-5 clusters (bare spans between), lengths re-seeded in jerks
    float cl = smoothstep(0.6, 0.66, qn_tex(float2(cos(th), sin(th)) * 0.28 + c.seed * 0.013 + 0.2).r);
    [branch] if (cl > 0.0 && d > -1.4 && d < 0.1)
    {
        float N = max(floor(rb * Q_TAU / 0.42), 5.0);
        float x = th / Q_TAU * N; float idx = floor(x); float hh = q_hash(float2(qb_wrap(idx, N), c.seed + 1.0));
        float hl = q_hash(float2(qb_wrap(idx, N), tj * 3.1 + c.seed));
        float L = (0.3 + 0.5 * hl) * (0.7 + 0.5 * imp) * cl;
        float2 lp = float2(-d + 0.05, (frac(x) - 0.5) * rb * Q_TAU / N);
        float u = saturate(lp.x / max(L, 1e-3));
        lp.y -= (hh - 0.5) * 0.6 * u * u * L;
        float td = qm_sdTriangle(lp, 0.08 + 0.03 * hh, max(L, 1e-3)) + (1.0 - step(0.15, L)) * 1.0;
        qm_shadeMap(P, w * qm_fill(td - 1.5 * px) * 0.8, QO_BLACK);
        qm_over(P, lerp(QO_BLACK, QO_RED_B, 0.35 + 0.4 * u), w * qm_fill(td));
        qm_over(P, QO_RED_H, w * qb_stroke(td, 0.6 * px) * 0.85 * step(lp.y, 0.0));
    }
    // 3. two dark horns curving up and out above the subject, a crimson lit edge
    {
        float S = c.scale;
        float R0 = 0.32 * S;
        float2 C = float2(0.28 * S + R0, -(1.02 * S + 0.05));                       // arc centre of the right horn (mirrored left)
        float hd = min(qo_horn(c.p - C, R0, Q_PI, 1.65, 0.14 * S), qo_horn(float2(-c.p.x, c.p.y) - C, R0, Q_PI, 1.65, 0.14 * S));
        float hv = w * smoothstep(0.35, 0.5, imp + 0.3) * (1.0 - 0.9 * smoothstep(-0.05, 0.1, d));
        qm_shadeMap(P, hv * qm_fill(hd - 1.5 * px) * 0.85, QO_BLACK);
        qm_over(P, lerp(QO_BLACK, QO_RED_S, 0.6), hv * qm_fill(hd));
        qm_over(P, QO_RED_H, hv * q_strokeA(hd + 1.2 * px, 1.0 * px) * 0.9 * step(c.p.y, -1.05 * S));   // 2 px lit edge (round 4)
        qm_emit(P, QO_EMBER, hv * q_strokeA(hd + 1.2 * px, 1.0 * px) * 0.25 * step(c.p.y, -1.05 * S));
    }
    // 4. signature: 2-4 arcs of runes on black smoke, on CIRCLES round the subject (not its contour), with gaps
    float sig = smoothstep(0.5, 0.65, imp);
    [branch] if (sig > 0.0 && d < -0.25)
    {
        // round 4: two arcs only, each spanning <= 200 deg, on circles of different centres and tilts (no target)
        float2 epA = q_rot(c.p - float2(0.25 * c.scale, -0.1 * c.scale), 0.35) * float2(1.0, 1.6);
        float2 epB = q_rot(c.p - float2(-0.3 * c.scale, 0.15 * c.scale), -0.4) * float2(1.0, 1.6);
        float rA = c.scale * 1.5, rB = c.scale * 1.5 + 0.75;
        float useB = step(abs(length(epB) - rB), abs(length(epA) - rA));
        float2 ep = lerp(epA, epB, useB);
        float ring = useB;
        float rr = lerp(rA, rB, useB);
        float er = length(ep), eth = qb_ang(ep);
        float ac = er - rr;
        float cA = lerp(-2.2, 0.9, useB) + c.seed * 0.37;
        float arcM = smoothstep(1.75, 1.55, abs(qb_wrapAng(eth - cA))) * step(abs(ac), 0.3)
                   * smoothstep(0.3, 0.4, qn_tex(float2(cos(eth), sin(eth)) * 0.12 + rr * 0.3 + c.seed * 0.01).r);
        float smk = qn_fbm(c.p * 0.3 + float2(0.0, -c.t * 0.05 * qb_mo()));
        qm_shadeMap(P, w * sig * arcM * smoothstep(0.26, 0.08, abs(ac)) * (0.5 + 0.3 * smk), QO_BLACK);
        float al = eth * rr;
        float rs = 0.42; float ri = floor(al / rs);
        float2 hr = q_hash2(float2(ri + ring * 41.0, c.seed + 11.0));
        float twitch = (q_hash(float2(ri, tj)) - 0.5) * 2.0 * px * (1.0 - Q_CALM);
        float2 o = float2(al - (ri + 0.5) * rs, ac + twitch) / 0.15;
        float rn = q_rune(o, ri + ring * 17.0 + c.seed) * 0.15;
        float drawP = saturate(qb_step(c.t, 7.5) * 0.9) + Q_CALM;
        float on = step(frac(hr.x * 7.3 + hr.y), drawP) * arcM * step(abs(o.x), 1.1) * step(abs(o.y), 1.1) * step(0.2, hr.y);
        qm_underStroke(P, rn + (1.0 - on) * 1e3, 0.8 * px, 0.6 * w * sig, QO_BLACK);
        qm_over(P, QO_RED_H, w * sig * q_strokeA(rn, 0.8 * px) * on);
        qm_emit(P, QO_EMBER, w * sig * q_strokeA(rn, 0.8 * px) * on * step(0.8, q_hash(float2(ri, floor(c.ts * 3.0)))) * 0.6);
    }
    // 5. chains at technique importance (>= 0.35): two diagonal chains crossing the shape, dark iron, lit upper edge
    float ch = smoothstep(0.35, 0.5, imp);
    [branch] if (ch > 0.0 && d > -0.7)
    {
        float2 n = normalize(float2(0.8, -0.6));
        float al = dot(c.p, n), ac0 = dot(c.p, float2(-n.y, n.x));
        float lane = sign(ac0);                                            // round 4: one chain each side, outer third only
        float ac = abs(ac0) - 0.8 * c.scale + (q_hash(float2(tj, 7.0 + lane)) - 0.5) * px * 2.0 * (1.0 - Q_CALM);
        al += q_hash(float2(lane, 3.0)) * 0.26;
        float ll = 0.26; float li = floor(al / ll); float lx = al - (li + 0.5) * ll;
        float odd = frac(li * 0.5) * 2.0;
        float ring2 = abs(length(float2(lx / 0.13, ac / 0.075)) - 1.0) * 0.075 - 0.022;
        float bar = q_sdBox(float2(lx, ac), float2(0.14, 0.024));
        float cd = lerp(ring2, bar, odd);
        float on = ch * smoothstep(-0.7, -0.3, d);
        qm_shadeMap(P, w * on * qm_fill(cd - 1.5 * px) * 0.7, QO_BLACK);
        qm_over(P, lerp(float3(0.12, 0.1, 0.11), float3(0.36, 0.32, 0.33), saturate(-ac / 0.07 + 0.5)), w * on * qm_fill(cd));
        qm_emit(P, QO_RED_H, w * on * qm_fill(cd) * step(0.88, q_hash(float2(li + lane * 31.0, tj))) * 0.6);
    }
    // 6. corrupted embers rising in jerks, only outside the matter
    float4 h; float2 o = qb_grid(c.p + float2(0.0, tj * 0.6), 0.5, c.seed + 4.0, h);
    float ek = step(h.x, 0.16) * smoothstep(-1.3, -0.15, d) * step(d, 0.0);
    qm_emit(P, lerp(QO_RED_H, QO_EMBER, h.y), w * ek * qm_fill(length(o * float2(1.0, 0.6)) - 1.0 * px) * 0.9);
}

void qo_alignment(float align, QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (w <= 0.0 || align < 0.5 || Q_QUALITY < 0.5 || d < -3.4) return;
    [branch] if (align < 1.5) qo_holy(c, d, w, P);
    else qo_demon(c, d, w, P);
}

// ================================================================================================ motifs
// Motif fix round (2026-12-06, motif artist; CATALOGUE_REVIEW 3.3, MATTER_REVIEW_R3 section 5; MATTER_B.md "Motif fix
// round"). Every motif is a PAINTED emblem in matter1's ramp (qm_color of matter1 at its variant, read once into QoK):
//   occlusion  a soft dark halo round the silhouette and a 1 px dark under-stroke (rule 2.9), then
//   body       shaded as a volume: rounded by depth, lit from the upper left (the light side and the shadow side come
//              from the silhouette's own iso gradient, qo_paint), mottled by the shared noise, then
//   emission   only small accents in the ramp's bright stop (eyes, flame tips, glints); never white line geometry.
// No box / hex / disc frames, no constellation lines. Life (c.age = the class window): the silhouette paints in from its
// thick parts (0..0.22), holds with a small living motion and dissolves as matter (noise erosion, darker, 0.72..1); the
// layer's own envelope (QebMotif.shader) still fades it. The struck / summoned / evolving creature stays readable: inside
// a soft window round the layer's anchor cell (qo_anchor) the whole motif drops to 45 %.
// Motif-only helpers: QoK, QoL, qo_over, qo_shade, qo_glow, qo_flush, qo_paint, qo_ink, qo_taper, qo_limb, qo_tube, qo_sdStar, qo_bevel, qo_anchor.
struct QoK
{
    float S, px, t, n;   // motif scale (iso), one screen pixel (iso), motif time (0 in reduced motion), noise 0..1
    float er, ds;        // erosion added to every silhouette (grow-in + dissolve), dissolve amount 0..1
};
// The motif's own paint layer. Parts paint RAMP POSITIONS (0 shadow .. 1 core of matter1's ramp), not colours, and the
// layer is resolved once per pixel by qo_flush with ONE qm_color call (qm_color walks the matter table: ~145
// instructions and most of the fxc time per call; the round-3 motifs called it 3-12 times).
struct QoL { float x; float a; float e; float sh; };   // premultiplied ramp position, coverage, emission, occlusion
void qo_over(inout QoL L, float x, float a) { a = saturate(a); L.x = x * a + L.x * (1.0 - a); L.a = a + L.a * (1.0 - a); }
void qo_shade(inout QoL L, float a) { L.sh = 1.0 - (1.0 - L.sh) * (1.0 - saturate(a)); }
void qo_glow(inout QoL L, float e) { L.e += max(e, 0.0); }
// occlusion -> body -> emission into the family paint. The occlusion tint is the looked-up colour darkened (the shadow
// stop where there is no body); emission is the hue of that colour at full value (own hue, never white)
void qo_flush(int m, int v, QoL L, float keep, inout QmPaint P)
{
    L.a *= keep; L.sh *= keep; L.e *= keep;
    float3 col = qm_color(m, v, L.a > 1e-4 ? saturate(L.x / L.a) : 0.0);
    qm_shadeMap(P, L.sh, col * 0.35);
    qm_over(P, col, L.a);
    qm_emit(P, col / max(max(col.r, col.g), max(col.b, 0.05)) * 0.8, L.e);
}

// paint one silhouette (d < 0 inside, iso units) as a lit volume. tone shifts the ramp (- in shade / behind, + forward)
void qo_paint(QoK K, inout QoL L, float2 p, float d, float k, float tone)
{
    d += K.er;
    // iso gradient of the silhouette from screen derivatives; multiplied by the signs of ddx(p.x) / ddy(p.y) so that it
    // does not depend on the row order of the target (QebLook / d3dlab conventions: never trust the sign of ddy alone)
    float2 g = float2(ddx(d) * sign(ddx(p.x)), ddy(d) * sign(ddy(p.y)));
    [branch] if (k <= 0.0 || d > 0.2 * K.S + K.px) return;
    float px = K.px;
    float lit = dot(g * rsqrt(dot(g, g) + 1e-12), float2(-0.55, -0.83));
    float depth = saturate(-d / (0.2 * K.S + 2.0 * px));
    // occlusion: a soft dark halo behind and a 1 px dark under-stroke, as one darkening
    qo_shade(L, k * max(0.3 * qm_soft(d - 0.06 * K.S, 0.16 * K.S), 0.62 * qm_fill(d - 1.25 * px)));
    // body: rounded (depth), lit from the upper left, mottled; then the 1 px edge: bright stop on the lit side, shadow
    // stop on the far side
    float x = 0.34 + 0.16 * depth + 0.3 * lit * (1.0 - 0.6 * depth) + 0.18 * (K.n - 0.5) + tone - 0.22 * K.ds;
    qo_over(L, x, k * 0.94 * qm_fill(d));
    float band = q_strokeA(d + 0.9 * px, 0.6 * px);
    qo_over(L, lit > 0.0 ? 0.8 + 0.5 * tone : 0.0, k * band * (lit > 0.0 ? saturate(lit * 1.6 - 0.25) * 0.85 : saturate(-lit * 1.4 - 0.15) * 0.55));
}
// engraved line inside a motif (shadow stop, 1 px)
void qo_ink(QoK K, inout QoL L, float d, float k) { qo_over(L, 0.0, k * q_strokeA(d, 0.5 * K.px)); }
// a tapered segment from a (radius ra) to b (radius rb): distance
float qo_taper(float2 p, float2 a, float2 b, float ra, float rb)
{
    float2 pa = p - a, ba = b - a;
    float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h) - lerp(ra, rb, h);
}
// a two-segment limb a -> b -> c
float qo_limb(float2 p, float2 a, float2 b, float2 c, float ra, float rb, float rc) { return min(qo_taper(p, a, b, ra, rb), qo_taper(p, b, c, rb, rc)); }
// a tapered tube along a polyline of 10 points c(u): returns (distance, u, signed across / radius)
float3 qo_tube(float2 p, float S, float t, float amp, float r0, float headR)
{
    float best = 1e3; float bu = 0.0; float bs = 0.0;
    float2 prev = float2(-1.5 * S, amp * S * sin(-t * 2.0));
    [loop] for (int i = 1; i <= 10; i++)
    {
        float u = i / 10.0;
        float2 q = float2(lerp(-1.5, 1.5, u) * S, amp * S * sin(u * 7.0 - t * 2.0) * (0.6 + 0.4 * u));
        float2 pa = p - prev, ba = q - prev;
        float hh = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
        float2 dv = pa - ba * hh;
        float uu = (i - 1.0 + hh) / 10.0;
        float rad = S * r0 * lerp(0.25, 1.0, smoothstep(0.0, 0.55, uu)) * lerp(1.0, headR, smoothstep(0.85, 1.0, uu));
        float dd = length(dv) - rad;
        if (dd < best) { best = dd; bu = uu; bs = (ba.x * pa.y - ba.y * pa.x) / max(length(ba), 1e-5) / max(rad, 1e-4); }
        prev = q;
    }
    return float3(best, bu, bs);
}
// n-pointed star of outer radius r; m (2..n) sets how sharp the points are
float qo_sdStar(float2 p, float r, float n, float m)
{
    float an = Q_PI / n, en = Q_PI / m;
    float2 acs = float2(cos(an), sin(an)), ecs = float2(cos(en), sin(en));
    float a = atan2(p.x, p.y);
    float bn = a - 2.0 * an * floor(a / (2.0 * an)) - an;
    p = length(p) * float2(cos(bn), abs(sin(bn)));
    p -= r * acs;
    p += ecs * clamp(-dot(p, ecs), 0.0, r * acs.y / ecs.y);
    return length(p) * sign(p.x);
}
// bevel tone of a star facet: each ray is split along its axis into a lit and a shaded facet
float qo_bevel(float2 p, float n, float rot)
{
    float th = atan2(p.y, p.x) - rot, sw = Q_TAU / n;
    float k = floor(th / sw + 0.5); float ray = k * sw + rot;
    float side = sin(th + rot - ray) >= 0.0 ? 1.0 : -1.0;
    float fa = ray + side * 1.1;
    return dot(float2(cos(fa), sin(fa)), float2(-0.55, -0.83));
}
// where the layer's anchor cell (the struck / summoned / evolving creature) sits in motif space. The layer rises by the
// class default (QebMotif.shader qmo_class), which this include cannot read (_QG is declared after it): the class is
// recognised from the scale and importance: strike stamps (scale 0.8) and Domain emblems (importance 0.8) sit ON the
// cell; summons (scale 1) rise 0.75 scale; techniques, evolutions, ultimates and ascensions about 1.2 scale.
float2 qo_anchor(float S)
{
    float imp = qm_importance();
    float y = (S < 0.95 || abs(imp - 0.8) < 0.05) ? 0.0 : (S < 1.25 ? 0.75 : 1.2) * S;
    return float2(0.0, y);
}

void qo_motif(int motif, int m, QmCtx c, float w, inout QmPaint P)
{
    [branch] if (motif <= 0 || w <= 0.0 || Q_QUALITY < 0.5) return;
    float S = max(c.scale, 0.5); float2 p = c.p; float px = q_px();
    [branch] if (length(p) > S * 2.4) return;
    int v = c.variant; float t = lerp(c.t, 0.0, Q_CALM);
    float ts8 = qb_step(c.t, 8.0);
    QoK K; QoL L; L.x = 0.0; L.a = 0.0; L.e = 0.0; L.sh = 0.0;
    K.S = S; K.px = px; K.t = t;
    K.n = qn_fbm(p * 0.12 / S + float2(c.seed * 0.013, 0.31));
    // grow in: a ragged front spreads from the heart of the motif (thin parts appear whole when it passes them);
    // dissolve: the matter crumbles into noise patches and darkens
    float ap = smoothstep(0.0, 0.22, c.age);
    K.ds = smoothstep(0.78, 1.0, c.age);
    K.er = S * (0.8 * saturate(length(p) / S + 0.6 * K.n - 2.8 * ap) + K.ds * (0.03 + 0.4 * K.n));
    // keep the creature under the anchor readable (a soft ellipse about one cell)
    // (applied to the motif layer in qo_flush; bone and talisman, which paint directly, multiply it into w)
    float2 wa = (p - qo_anchor(S)) * float2(1.5, 1.05);
    float keep = 1.0 - 0.55 * saturate(1.0 - dot(wa, wa));
    [branch] if (motif == 1 && QO_ON(1))
    {
        // dragon: an S-curved scaled body with a dorsal crest of flame tongues, one clawed foreleg, a large head in profile
        // (snout, open jaw, eye, two swept-back horns, a mane behind the jaw)
        float3 tb = qo_tube(p - float2(-0.25 * S, 0.15 * S), S * 0.8, t * 0.6, 0.45, 0.2, 1.0);
        float2 hp = float2(0.95 * S, 0.45 * S * 0.8 * sin(7.0 - t * 1.2)) + float2(-0.25 * S, 0.15 * S) + float2(0.12 * S, -0.22 * S);
        float2 q = p - hp;
        float head = qm_smin(qm_sdEllipse(q, float2(0.3, 0.22) * S), q_sdBox(q - float2(0.38, 0.04) * S, float2(0.2, 0.08) * S) - 0.04 * S, 0.08 * S);
        float jaw = q_sdBox(q_rot(q - float2(0.28, 0.2) * S, -0.25 - 0.1 * sin(t * 1.5)), float2(0.22, 0.04) * S) - 0.02 * S;
        float neck = q_sdSeg(p, hp + float2(-0.15, 0.1) * S, float2(0.5, 0.0) * S + float2(-0.25 * S, 0.15 * S + 0.45 * 0.8 * S * sin(6.3 - t * 1.2) * 0.9)) - 0.15 * S;
        float horn = min(qo_taper(q, float2(-0.05, -0.15) * S, float2(-0.45, -0.5) * S, 0.07 * S, 0.012 * S),
                         qo_taper(q, float2(0.08, -0.18) * S, float2(-0.25, -0.62) * S, 0.06 * S, 0.01 * S));
        float mane = 1e3;
        [loop] for (int i = 0; i < 5; i++)
        {
            float a = Q_PI * (0.8 + 0.12 * i);
            float2 b0 = float2(-0.15, 0.0) * S + 0.18 * S * float2(cos(a + 0.6), sin(a + 0.6));
            float L = (0.35 + 0.12 * sin(i * 2.3 + t * 5.0)) * S;
            mane = min(mane, qo_taper(q, b0, b0 + L * float2(cos(a), sin(a)), 0.07 * S, 0.0));
        }
        float2 sh = float2(0.35, 0.3) * S;
        float leg = qo_limb(p, sh, sh + float2(0.12, 0.45) * S, sh + float2(0.3, 0.55) * S, 0.1 * S, 0.06 * S, 0.05 * S);
        float tal = 1e3;
        [loop] for (int k = 0; k < 3; k++)
        {
            float2 fb = sh + float2(0.3, 0.55) * S;
            float a = -0.3 + 0.45 * k;
            tal = min(tal, qo_taper(p, fb, fb + 0.2 * S * float2(cos(a), sin(a) + 0.2), 0.035 * S, 0.004 * S));
        }
        float tt = abs(frac(tb.y * 16.0) - 0.5) * 2.0;
        float crest = max(-(tb.z + 1.0 + 0.9 * (1.0 - tt) * smoothstep(0.08, 0.2, tb.y) * smoothstep(0.95, 0.8, tb.y)) * 0.06 * S, tb.x - 0.12 * S);
        qo_paint(K, L, p, min(mane, crest), w, 0.22);
        qo_paint(K, L, p, min(min(min(leg, tb.x), min(neck, head)), min(jaw, horn)), w, 0.0);
        qo_paint(K, L, p, tal, w, 0.3);
        // belly bands (lit) and back scales (dark crescents), eye, nostril, mouth line
        float body = qm_fill(tb.x + K.er);
        qo_over(L, 0.75, w * body * step(abs(frac(tb.y * 26.0) - 0.5), 0.16) * smoothstep(0.1, 0.4, tb.z) * 0.45);
        qo_over(L, 0.0, w * body * step(abs(frac(tb.y * 34.0 - tb.z * 0.5) - 0.5), 0.1) * step(tb.z, 0.1) * 0.45);
        qo_over(L, 0.0, w * qm_fill(qm_sdEllipse(q - float2(0.05, -0.07) * S, float2(0.08, 0.05) * S)));
        qo_glow(L, w * qm_fill(length(q - float2(0.07, -0.08) * S) - 0.028 * S) * 0.8);
        qo_over(L, 0.0, w * qm_fill(length(q - float2(0.52, -0.02) * S) - 0.025 * S));
        qo_ink(K, L, q_sdSeg(q, float2(0.1, 0.12) * S, float2(0.55, 0.1) * S), w);
    }
    else if (motif == 12 && QO_ON(12))
    {
        // serpent: a coiling scaled tube, banded belly, a wedge head with an eye, two fangs and a flicking forked tongue
        float3 tb = qo_tube(p, S, t, 0.28, 0.13, 1.15);
        float2 hp = float2(1.5 * S, 0.28 * S * sin(7.0 - t * 2.0));
        float2 q = p - hp;
        float head = min(qm_sdEllipse(q - float2(0.08 * S, 0.0), float2(0.3 * S, 0.17 * S)), qm_sdRhombus(q - float2(0.22 * S, 0.02 * S), float2(0.2 * S, 0.12 * S)));
        qo_paint(K, L, p, min(tb.x, head), w, 0.0);
        float body = qm_fill(tb.x + K.er);
        float bands = smoothstep(0.08, 0.02, abs(frac(tb.y * 11.0) - 0.5) - 0.38);
        qo_over(L, 0.0, w * body * bands * 0.5);
        qo_over(L, 0.75, w * qm_fill(tb.x + 0.02 * S + K.er) * smoothstep(0.3, 0.9, tb.z) * 0.3);
        qo_over(L, 0.0, w * body * step(abs(frac(tb.y * 34.0 - tb.z * 0.35) - 0.5), 0.12) * step(abs(tb.z), 0.85) * 0.4);
        float fang = min(qm_sdTriangle(float2(q.y - 0.08 * S, q.x - 0.3 * S), 0.025 * S, 0.12 * S), qm_sdTriangle(float2(q.y - 0.08 * S, q.x - 0.2 * S), 0.022 * S, 0.1 * S));
        qo_over(L, 0.85, w * qm_fill(fang + K.er));
        qo_over(L, 0.0, w * q_strokeA(fang + K.er, 0.4 * px) * 0.7);
        float fk = 0.5 + 0.5 * sin(t * 6.0);
        float2 tq = q - float2(0.42 * S, 0.03 * S);
        float tng = min(q_sdSeg(tq, 0.0, float2(0.2 * S * fk, 0.0)), min(q_sdSeg(tq, float2(0.2 * S * fk, 0.0), float2(0.28 * S * fk, -0.05 * S)), q_sdSeg(tq, float2(0.2 * S * fk, 0.0), float2(0.28 * S * fk, 0.05 * S))));
        qm_over(P, float3(0.6, 0.1, 0.14), w * q_strokeA(tng, 0.6 * px) * step(0.05, fk) * (1.0 - K.ds));
        qo_over(L, 0.0, w * qm_fill(length(q - float2(0.15 * S, -0.06 * S)) - 0.045 * S));
        qo_glow(L, w * qm_fill(length(q - float2(0.16 * S, -0.07 * S)) - 0.02 * S) * 0.7);
    }
    else if (motif == 2 && QO_ON(2))
    {
        // kirin in a leap, in profile facing right: a deep-chested body, arched neck, a long head with one swept antler-horn
        // and a beard tuft, near legs in front and far legs behind (swinging in a gallop), a curling tail with a flame tip,
        // flame tufts along the spine, ruyi cloud scrolls under the hooves drifting back
        float bob = 0.06 * S * sin(t * 3.0);
        float2 q = p + float2(0.0, bob);
        float sw = 0.22 * sin(t * 3.0 + 0.6);
        float body = qo_taper(q, float2(-0.52, 0.02) * S, float2(0.4, -0.06) * S, 0.18 * S, 0.24 * S);
        body = qm_smin(body, qo_taper(q, float2(0.34, -0.12) * S, float2(0.66, -0.5) * S, 0.13 * S, 0.085 * S), 0.06 * S);
        float2 hq = q - float2(0.82, -0.6) * S;
        body = qm_smin(body, qm_smin(qm_sdEllipse(hq, float2(0.17, 0.1) * S), qo_taper(hq, float2(0.05, 0.0) * S, float2(0.3, 0.08) * S, 0.08 * S, 0.045 * S), 0.04 * S), 0.04 * S);
        float2 hs = qb_spike(q, float2(0.76, -0.68) * S, 0.42 * S, 0.04 * S, -0.7);
        body = min(body, hs.x);
        body = min(body, qo_taper(q, float2(0.86, -0.53) * S, float2(0.8, -0.36) * S, 0.035 * S, 0.01 * S));      // beard tuft
        // near legs: fore reaching forward, hind pushing back
        float2 fs = float2(0.3, 0.08) * S, hs0 = float2(-0.42, 0.08) * S;
        float2 fk = fs + q_rot(float2(0.26, 0.2) * S, -sw), hk = hs0 + q_rot(float2(-0.24, 0.24) * S, sw);
        float near = min(qo_limb(q, fs, fk, fk + q_rot(float2(0.28, -0.06) * S, -sw * 1.5), 0.075 * S, 0.05 * S, 0.04 * S),
                         qo_limb(q, hs0, hk, hk + q_rot(float2(-0.32, 0.06) * S, sw * 1.5), 0.09 * S, 0.05 * S, 0.04 * S));
        float2 fs2 = float2(0.18, 0.1) * S, hs2 = float2(-0.3, 0.1) * S;
        float2 fk2 = fs2 + q_rot(float2(0.18, 0.26) * S, sw), hk2 = hs2 + q_rot(float2(-0.12, 0.3) * S, -sw);
        float far = min(qo_limb(q, fs2, fk2, fk2 + float2(0.12, 0.14) * S, 0.065 * S, 0.045 * S, 0.035 * S),
                        qo_limb(q, hs2, hk2, hk2 + float2(-0.06, 0.16) * S, 0.075 * S, 0.045 * S, 0.035 * S));
        float tail = q_sdArc(q - float2(-0.74, -0.3) * S, 0.24 * S, Q_PI * 0.6 + 0.15 * sin(t * 2.0), 1.15) - 0.05 * S;
        // flame tufts: tongues along the spine, at the elbows and the tail tip, flickering at 12 Hz
        float fl = q_hash(float2(floor(c.ts * 12.0), 1.0));
        float tuf = 1e3;
        [loop] for (int i = 0; i < 3; i++)
        {
            // flame tufts streaming back from the shoulder, the hip and the elbow, curling with the leap
            float2 b0 = (i == 0 ? float2(0.34, -0.2) : (i == 1 ? float2(-0.42, -0.14) : float2(0.5, 0.12))) * S;
            float ang = (i == 2 ? -2.6 : -2.75) + 0.3 * (q_hash(float2(i, floor(c.ts * 12.0))) - 0.5);
            float L = (0.26 + 0.07 * fl) * S;
            float2 dir = float2(cos(ang), sin(ang));
            float2 lq = float2(dot(q - b0, dir), dot(q - b0, float2(-dir.y, dir.x)));
            lq.y += 0.6 * lq.x * lq.x / S;
            tuf = min(tuf, qm_sdVesica(float2(lq.x - L * 0.45, lq.y), L * 0.5, 0.07 * S));
        }
        float2 tq = q - float2(-0.98, -0.5) * S;
        tuf = min(tuf, qm_sdVesica(float2(-tq.y - 0.1 * S, tq.x + 0.03 * S), 0.12 * S, 0.06 * S));
        // ruyi cloud scrolls under the hooves, drifting back
        float dr = frac(t * 0.15) * 0.3 * S;
        float cl = min(qb_scroll(q - float2(-0.35 - dr / S, 0.78) * S, 0.24 * S, 0.25), qb_scroll(float2(-1.0, 1.0) * (q - float2(0.38 - dr / S, 0.72) * S), 0.2 * S, 0.25));
        cl = min(cl, length((q - float2(0.0 - dr / S, 0.86) * S) * float2(0.55, 1.0)) - 0.11 * S) - 0.02 * S;
        qo_paint(K, L, p, cl - 0.02 * S, w * 0.9, 0.16);
        qo_paint(K, L, p, far, w, -0.16);
        qo_paint(K, L, p, min(body, min(near, tail)), w, 0.02);
        qo_paint(K, L, p, tuf, w, 0.3);
        qo_glow(L, w * qm_fill(tuf + K.er + 0.03 * S) * 0.35);
        // hooves, scale crescents on the barrel, mane line, eye
        float hoof = min(min(length(q - (fk + q_rot(float2(0.28, -0.06) * S, -sw * 1.5))), length(q - (hk + q_rot(float2(-0.32, 0.06) * S, sw * 1.5)))),
                         min(length(q - (fk2 + float2(0.12, 0.14) * S)), length(q - (hk2 + float2(-0.06, 0.16) * S)))) - 0.05 * S;
        qo_over(L, 0.0, w * qm_fill(hoof + K.er) * 0.9);
        float barrel = qm_fill(qo_taper(q, float2(-0.45, 0.02) * S, float2(0.3, -0.04) * S, 0.12 * S, 0.17 * S) + K.er);
        float2 sg = q / (0.11 * S); float2 sc = float2(frac(sg.x + 0.5 * floor(sg.y)) - 0.5, frac(sg.y) - 0.5);
        qo_over(L, 0.0, w * barrel * q_strokeA((length(sc + float2(0.0, 0.5)) - 0.55) * 0.11 * S, 0.4 * px) * 0.45);
        qo_over(L, 0.0, w * qm_fill(length(hq - float2(0.03, -0.03) * S) - 0.028 * S));
        qo_glow(L, w * qm_fill(length(hq - float2(0.04, -0.04) * S) - 0.012 * S - 0.3 * px) * 0.8);
    }
    else if (motif == 3 && QO_ON(3))
    {
        // taotie: the bronze mask as SEPARATE relief plates on open ground (no box): C-scroll horns, hooked brows, big eyes
        // with pupils, side jaw hooks, a notched central flange, snout scrolls, square teeth and two fangs over an OPEN maw
        // (the struck creature shows through). The halves slide together as it appears; the pupils glance; the jaw works.
        float2 q = float2(abs(p.x) - (1.0 - ap) * 0.35 * S, p.y);
        float2 Q = q / S;
        float horn = q_sdArc(Q - float2(0.64, -0.6), 0.22, -Q_PI * 0.5 + 0.2, 2.2) - 0.06 * smoothstep(-0.9, -0.4, Q.y) - 0.05;
        float brow = q_sdArc(Q - float2(0.38, -0.02), 0.28, -Q_PI * 0.5 - 0.25, 1.05) - 0.075;
        float cheek = qo_limb(Q, float2(0.76, -0.28), float2(0.86, 0.12), float2(0.62, 0.38), 0.09, 0.095, 0.04);
        float notch = step(0.5, frac((Q.y + 0.7) / 0.14));
        float flange = q_sdBox(Q - float2(0.0, -0.3), float2(0.05 + 0.03 * notch, 0.42));
        float snout = q_sdArc(Q - float2(0.17, 0.17), 0.08, Q_PI * 0.15, 2.3) - 0.04;
        float jaw = 0.04 * S * sin(t * 2.4);
        float lip = q_sdBox(Q - float2(0.33, 0.33 + jaw / S), float2(0.26, 0.04)) - 0.015;
        float plates = min(min(min(horn, brow), min(cheek, flange)), min(snout, lip)) * S;
        float eye = qm_sdEllipse(q - float2(0.4, -0.05) * S, float2(0.18, 0.12) * S);
        float teeth = min(q_sdBox(Q - float2(0.12, 0.42 + jaw / S), float2(0.045, 0.055)), q_sdBox(Q - float2(0.25, 0.42 + jaw / S), float2(0.045, 0.055))) - 0.01;
        teeth = min(teeth, qm_sdTriangle(float2(Q.x - 0.4, -(Q.y - 0.37 - jaw / S)), 0.05, 0.2)) * S;
        qo_paint(K, L, p, plates, w, 0.0);
        qo_paint(K, L, p, eye, w, 0.18);
        qo_paint(K, L, p, teeth, w, 0.32);
        // leiwen: engraved square spirals in the plates (shadow lines), a patina tint on the lit relief
        float2 g = frac(Q / 0.11) - 0.5;
        float lw = (abs(max(abs(g.x), abs(g.y)) - 0.3) - 0.05) * 0.11 * S;
        qo_ink(K, L, lw, w * qm_fill(plates + K.er + 0.05 * S) * 0.3);
        float look = 0.04 * S * sin(t * 1.3);
        qo_over(L, 0.0, w * qm_fill(qm_sdEllipse(q - float2(0.4 * S + look * sign(p.x), -0.05 * S), float2(0.06, 0.075) * S) + K.er));
        qo_glow(L, w * qm_fill(length(q - float2(0.37 * S + look * sign(p.x), -0.085 * S)) - 0.018 * S - 0.3 * px) * 0.9);
    }
    else if (motif == 4 && QO_ON(4))
    {
        // bone: a ribcage with a spine and a skull at the top (group-B bone paint: ivory, dark outline and drop)
        w *= keep;
        QbR R = qb_ramp(QM_BONE, v);
        float2 q = float2(abs(p.x), p.y);
        float spine = q_sdBox(float2(p.x, (frac(p.y / (0.16 * S)) - 0.5) * 0.16 * S), float2(0.07, 0.05) * S) - 0.015 * S;
        spine = max(spine, abs(p.y - 0.2 * S) - 0.85 * S);
        float rib = 1e3;
        [loop] for (int i = 0; i < 4; i++)
        {
            float y0 = (-0.35 + i * 0.26) * S;
            rib = min(rib, q_sdArc(q - float2(0.0, y0 + 0.35 * S), 0.55 * S * (1.0 - 0.1 * i), -Q_PI * 0.15, 0.85) - 0.035 * S);
        }
        // spine and ribs in one bone paint (the nearer part decides the shading side)
        qb_bonePaint(R, p, min(spine, rib), spine < rib ? p.x / (0.07 * S) : (q.y) * 3.0 - floor(q.y * 3.0) - 0.5, w, 0.0, P);
        float skull = min(length((p - float2(0.0, -0.78 * S)) * float2(1.0, 1.1)) - 0.32 * S, q_sdBox(p - float2(0.0, -0.52 * S), float2(0.18, 0.1) * S));
        qb_bonePaint(R, p, skull, p.x / (0.3 * S), w * smoothstep(0.55, 0.8, c.energy), 0.0, P);
        qm_shadeMap(P, w * smoothstep(0.55, 0.8, c.energy) * qm_fill(length(q - float2(0.12, -0.78) * S) - 0.075 * S), float3(0.03, 0.02, 0.02));
    }
    else if (motif == 5 && QO_ON(5))
    {
        // gel: an amorphous glossy blob (noise-warped outline, slow wobble) with drips stretching off its lower edge, a soft
        // gloss crescent, a 1-2 px specular glint (rule 2.15) and a few trapped bubbles
        float2 wq = p + (float2(qn_fbm(p * 0.25 / S + t * 0.08), qn_fbm(p * 0.25 / S + 3.1 - t * 0.07)) - 0.5) * 0.45 * S;
        float d = qm_sdEllipse(wq - float2(0.0, -0.05 * S), float2(0.95, 0.6) * S);
        [loop] for (int i = 0; i < 3; i++)
        {
            float x = (-0.5 + 0.45 * i + 0.1 * q_hash(float2(i, c.seed))) * S;
            float ph = frac(t * 0.3 + i * 0.37);
            float L = (0.25 + 0.55 * ph) * S;
            float dr = qo_taper(p, float2(x, 0.4 * S), float2(x, 0.4 * S + L), 0.11 * S, 0.035 * S);
            dr = min(dr, length(p - float2(x, 0.4 * S + L + 0.05 * S)) - 0.08 * S * (0.7 + 0.3 * ph));
            d = qm_smin(d, dr, 0.1 * S);
        }
        qo_paint(K, L, p, d, w, 0.05);
        float inside = qm_fill(d + K.er);
        float cr = max(qm_sdEllipse(p - float2(-0.35, -0.3) * S, float2(0.38, 0.16) * S), -qm_sdEllipse(p - float2(-0.3, -0.24) * S, float2(0.4, 0.16) * S));
        qo_over(L, 0.75, w * qm_soft(cr, 1.5 * px) * inside * 0.7);
        qo_glow(L, w * qm_fill(length(p - float2(-0.55, -0.32) * S) - 1.0 * px) * inside * 0.7);
        [loop] for (int b = 0; b < 4; b++)
        {
            float2 bc = (q_hash2(float2(b * 1.7, c.seed + 3.0)) - 0.5) * float2(1.2, 0.6) * S + float2(0.0, -0.4 * S * frac(t * 0.1 + b * 0.25));
            float bd = length(p - bc) - (0.05 + 0.04 * b) * S;
            qo_over(L, 0.75, w * qm_fill(d + 0.05 * S) * q_strokeA(bd, 0.5 * px) * 0.6);
            qo_over(L, 0.0, w * qm_fill(d + 0.05 * S) * qm_fill(bd) * 0.25);
        }
    }
    else if (motif == 6 && QO_ON(6))
    {
        // swarm: a turning swarm CLOUD with two spiral arms and a dense core, made of individual painted mites flying with
        // the flow (inner rings faster), each with a dark under-stroke and a wing glint; the cloud itself darkens the map
        float r = length(p) / S, th = atan2(p.y, p.x);
        float arm = 0.5 + 0.5 * cos(2.0 * th - 3.2 * log(max(r, 0.08)) - t * 1.6);
        float dens = saturate(smoothstep(0.25, 0.85, arm) * smoothstep(1.45, 0.55, r) + smoothstep(0.5, 0.05, r) * 0.9);
        dens *= saturate(ap * 1.3 - K.ds * 0.2) * (1.0 - smoothstep(0.75, 1.0, c.age) * smoothstep(0.3, 1.0, r));
        qo_shade(L, w * 0.45 * smoothstep(0.1, 0.8, dens));
        qo_over(L, 0.14, w * 0.3 * smoothstep(0.35, 1.0, dens));
        float ring = floor(r / 0.2);
        float2 pr = q_rot(p, t * (1.9 - 0.25 * ring) + ring * 1.3);
        float cs = 0.15 * S; float2 ci = floor(pr / cs); float2 h = q_hash2(ci + ring * 17.0 + c.seed);
        float2 mp = (ci + 0.3 + 0.4 * h) * cs;
        float2 td = normalize(float2(-mp.y, mp.x) + 1e-4);
        float2 dq = pr - mp; float2 lq = float2(dot(dq, td), dot(dq, float2(-td.y, td.x)));
        float sz = lerp(0.8, 1.2, h.y);
        float mite = qm_sdEllipse(lq, float2(max(0.05 * S, 1.8 * px), max(0.03 * S, 1.1 * px)) * sz);
        float mk = step(h.x * 0.9, dens);
        mite = mk > 0.5 ? mite : 1e3;
        qo_paint(K, L, p, mite - K.er * 0.5, w, 0.1 * h.y);
        float flap = step(0.5, q_hash(float2(floor(c.ts * 12.0), h.x * 31.0)));
        float wing = qm_sdEllipse(lq - float2(-0.01 * S, -0.035 * S * sz), float2(max(0.035 * S, 1.3 * px), max(0.018 * S, 0.8 * px)));
        qo_glow(L, w * mk * qm_fill(wing) * flap * 0.45);
    }
    else if (motif == 7 && QO_ON(7))
    {
        // ghost. Two gestures so that a shade and a haunting do not look the same:
        //   shade (matter2 = shadow): a hooded wraith LEANING into a lunge, one long arm reaching forward, veil streaming back;
        //   haunting (any other recipe, e.g. the haunt anchor, soul + ice): an upright veiled figure, arms raised, with
        //   six wisp tails RADIATING from it and turning slowly (the anchor's field).
        float shade = qm_matter2() == 16 ? 1.0 : 0.0;
        float2 q = p + float2(0.05 * S * sin(t * 1.3), 0.04 * S * sin(t * 2.1) * (1.0 - shade));
        q.x -= shade * 0.35 * (q.y + 0.45 * S);                                 // lean forward (to the right) when lunging
        float torn = (qn_tex(float2(q.x * 0.35 / S, t * 0.05)).r - 0.5) * 0.5 * S;
        float flare = 0.3 + 0.45 * saturate((q.y + 0.3 * S) / (1.2 * S));
        float veil = qm_smin(length(q - float2(0.0, -0.45) * S) - 0.42 * S, max(abs(q.x + shade * 0.25 * (q.y - 0.2 * S)) - flare * S, max(-q.y - 0.4 * S, q.y - (0.95 * S + torn))), 0.15 * S);
        float arms = 1e3;
        [loop] for (int s = 0; s < 2; s++)
        {
            float sg = s == 0 ? -1.0 : 1.0;
            float2 sh = float2(sg * 0.3, -0.15) * S;
            float2 hand = shade > 0.5 ? (s == 0 ? float2(-0.5, 0.15) : float2(1.05, -0.25)) * S : float2(sg * 0.78, -0.75 + 0.06 * sin(t * 1.7 + s)) * S;
            float2 elb = lerp(sh, hand, 0.5) + float2(0.0, 0.12 * S);
            arms = min(arms, qo_limb(q, sh, elb, hand, 0.07 * S, 0.05 * S, 0.035 * S));
            float2 dir = normalize(hand - elb);
            float2 fd = float2(dir.x * 0.92 - dir.y * 0.39, dir.x * 0.39 + dir.y * 0.92);
            arms = min(arms, min(qo_taper(q, hand, hand + dir * 0.17 * S, 0.028 * S, 0.008 * S), qo_taper(q, hand, hand + fd * 0.15 * S, 0.025 * S, 0.008 * S)));
        }
        // the haunting's field: five wisp tails curling OUT of the veil, tapering to points, turning slowly
        float tails = 1e3;
        [branch] if (shade < 0.5)
        {
            [loop] for (int i = 0; i < 5; i++)
            {
                float a = i * 1.2566 + t * 0.35;
                float2 dir = float2(cos(a), sin(a) * 0.75);
                float2 lq = float2(dot(q, dir), dot(q, float2(-dir.y, dir.x)));
                lq.y -= 0.16 * S * sin(lq.x / S * 3.0 - t * 2.0 + i) * saturate(lq.x / S - 0.4);
                tails = min(tails, max(abs(lq.y) - 0.13 * S * saturate((1.9 * S - lq.x) / (1.2 * S)) * saturate((lq.x - 0.4 * S) / (0.3 * S)), max(0.45 * S - lq.x, lq.x - 1.9 * S)));
            }
        }
        qo_shade(L, w * qm_soft(veil + K.er, 0.12 * S) * 0.7);
        float wisp = qm_soft(tails + K.er, 0.07 * S) * w;
        qo_shade(L, wisp * 0.3);
        qo_over(L, 0.5 + 0.2 * K.n, wisp * 0.42);
        qo_glow(L, wisp * 0.12);
        qo_paint(K, L, p, min(veil, arms), w * 0.88, -0.18 - 0.1 * shade);
        float face = qm_sdEllipse(q - float2(0.03 * shade, -0.47) * S, float2(0.19, 0.25) * S);
        qo_over(L, 0.62 - 0.15 * shade + 0.1 * K.n, w * qm_fill(face + K.er));
        qo_ink(K, L, face + K.er, w * 0.8);
        float2 fq = float2(abs(q.x - 0.03 * shade * S), q.y);
        float holes = min(qm_sdEllipse(fq - float2(0.08, -0.52) * S, float2(0.05, 0.07) * S), qm_sdEllipse(q - float2(0.03 * shade, -0.33) * S, float2(0.06, 0.04 + 0.03 * (1.0 - shade)) * S));
        qo_over(L, 0.0, w * qm_fill(holes + K.er));
        qo_glow(L, w * shade * qm_fill(length(fq - float2(0.08, -0.53) * S) - 0.02 * S - 0.3 * px) * 0.8);
    }
    else if (motif == 8 && QO_ON(8))
    {
        // feather: one large quill laid diagonally: a shaft (bare calamus at the base), an asymmetric vane of barbs angled
        // toward the tip with a few splits, the lower vane in shade, a gentle sway
        float sw = 0.05 * sin(t * 1.2);
        float2 b0 = float2(-0.95, 0.85) * S, b1 = float2(0.95, -0.95) * S;
        float2 ax = normalize(b1 - b0); float FL = length(b1 - b0);
        float2 q = q_rot(p - b0, sw);
        float2 lq = float2(dot(q, ax), dot(q, float2(-ax.y, ax.x)));
        float u = lq.x / FL;
        lq.y -= 0.06 * S * sin(u * Q_PI);
        float side = lq.y > 0.0 ? 1.0 : 0.72;
        float hw = 0.3 * S * side * pow(saturate(sin(Q_PI * saturate((u - 0.14) / 0.86))), 0.6) * smoothstep(0.12, 0.2, u);
        float bx = lq.x - abs(lq.y) * 1.2;
        float slit = step(0.93, q_hash(float2(floor(bx / (0.22 * S)), lq.y > 0.0 ? 1.0 : 2.0))) * step(abs(frac(bx / (0.22 * S)) - 0.5), 0.08);
        float vane = max(max(abs(lq.y) - hw, max(-lq.x + 0.14 * FL, lq.x - FL)), slit * 2.0 * px);
        float vt = lq.y > 0.0 ? 0.08 : -0.1;
        qo_paint(K, L, p, vane, w, vt);
        float barb = abs(frac(bx / (0.045 * S)) - 0.5);
        qo_over(L, 0.0, w * qm_fill(vane + K.er) * smoothstep(0.12, 0.04, barb) * 0.35 * smoothstep(0.0, 0.3, abs(lq.y) / max(hw, 1e-4)));
        float shaft = max(abs(lq.y) - lerp(1.6 * px, 0.6 * px, saturate(u)), max(-lq.x, lq.x - FL));
        qo_over(L, 0.82, w * qm_fill(shaft + K.er));
        qo_over(L, 0.0, w * q_strokeA(shaft - 0.8 * px + K.er, 0.4 * px) * step(lq.y, 0.0) * 0.7);
    }
    else if (motif == 9 && QO_ON(9))
    {
        // chain: two chains wrapped ROUND the subject on tilted ellipses (outer third only, never across the centre), the
        // back half in shade, links alternating face-on rings and edge-on bars; they tighten as they appear, then hold with
        // a 1 px jerk (7.5 steps / s) and links creeping round
        float jerk = (q_hash(float2(floor(c.t * 7.5), 3.0)) - 0.5) * px * 2.0 * (1.0 - Q_CALM);
        float tight = lerp(1.35, 1.0, q_easeOut(ap)) + jerk / S;
        float best = 1e3; float tone = 0.0;
        [loop] for (int s = 0; s < 2; s++)
        {
            float tilt = s == 0 ? 0.32 : -0.32;
            float2 ab = float2(1.12, 0.62) * S * tight * (s == 0 ? 1.0 : 0.92);
            float2 pp = q_rot(p, -tilt);
            float th = atan2(pp.y / ab.y, pp.x / ab.x);
            float2 on = ab * float2(cos(th), sin(th));
            float rr = length(on);
            float ac = (length(pp / ab) - 1.0) * rr;
            float sl = th * 0.5 * (ab.x + ab.y) + t * 0.08 * S * (s == 0 ? 1.0 : -1.0);
            float ll = 0.26 * S; float li = floor(sl / ll); float lx = sl - (li + 0.5) * ll;
            float odd = frac(li * 0.5) * 2.0;
            float ringd = abs(length(float2(lx / (0.15 * S), ac / (0.085 * S))) - 1.0) * 0.085 * S - 0.022 * S;
            float bar = q_sdBox(float2(lx, ac), float2(0.15, 0.026) * S);
            float cd = lerp(ringd, bar, odd);
            float gap = abs(atan2(sin(th - (s == 0 ? 2.4 : -0.7)), cos(th - (s == 0 ? 2.4 : -0.7))));
            cd = max(cd, (0.38 - gap) * rr);
            float tn = (pp.y < 0.0 ? -0.24 : 0.06) + (odd > 0.5 ? -0.06 : 0.04);
            if (cd < best) { best = cd; tone = tn; }
        }
        qo_paint(K, L, p, best, w, tone);
    }
    else if (motif == 10 && QO_ON(10))
    {
        // coin: cash coins with square holes TUMBLING in a fountain (each spinning about its vertical axis, so it narrows to
        // its edge and turns its lit and shaded faces), a large one in the middle; raised rims, engraved characters
        float best = 1e3; float tone = 0.0; float2 bq = 0.0; float br = 1.0; float bsx = 1.0;
        [loop] for (int i = 0; i < 5; i++)
        {
            float ph = frac(t * 0.35 + i * 0.2);
            float2 cp = i == 0 ? float2(0.0, -0.1) * S : float2((i - 2.5) * 0.55 * S, (0.6 - 1.6 * ph * (1.0 - ph) * 2.0) * S);
            float R = i == 0 ? 0.55 * S : 0.24 * S;
            float spin = t * (i == 0 ? 1.1 : 3.0) + i * 1.7;
            float sx = max(abs(cos(spin)), 0.14);
            float2 q = p - cp;
            float d = qm_sdEllipse(q, float2(R * sx, R));
            d = max(d, -q_sdBox(q, float2(0.22 * R * sx, 0.22 * R)));
            if (d < best) { best = d; tone = 0.2 * cos(spin) * sign(sin(spin)) - 0.18 * (1.0 - sx); bq = q; br = R; bsx = sx; }
        }
        qo_paint(K, L, p, best, w, tone);
        float rim = qm_sdEllipse(bq, float2(br * bsx, br) * 0.8);
        float face = qm_fill(best + K.er) * smoothstep(0.25, 0.5, bsx);
        qo_ink(K, L, rim, w * face * 0.7);
        float2 gq = float2(bq.x / max(bsx, 0.2), bq.y) / br;
        float glyph = min(min(abs(gq.y + 0.5) - 0.05, abs(gq.y - 0.5) - 0.05), min(abs(gq.x + 0.5) - 0.05, abs(gq.x - 0.5) - 0.05));
        glyph = max(glyph, max(abs(gq.x), abs(gq.y)) - 0.62) * br;
        glyph = max(glyph, -(max(abs(gq.x), abs(gq.y)) - 0.3) * br);
        qo_over(L, 0.0, w * face * qm_fill(glyph) * 0.5);
    }
    else if (motif == 11 && QO_ON(11))
    {
        // scale: an ARCH of large overlapping dragon scales (two rows) fanning open ABOVE the subject like a crest or
        // mantle; each almond scale has a ridge, the row in front casts a shadow on the one behind, a glint travels from
        // scale to scale and the rows breathe
        float open = 0.45 + 0.55 * q_easeOut(saturate(c.age / 0.3));
        float best = 1e3; float tone = 0.0; float2 blq = 0.0;
        float dInner = 1e3;
        [unroll] for (int row = 1; row >= 0; row--)
        {
            float n = row == 0 ? 9.0 : 7.0;
            float R = (row == 0 ? 1.0 : 0.66) * S;
            float span = (row == 0 ? 2.6 : 2.3) * open;
            float a0 = -Q_PI * 0.5 - span * 0.5, da = span / (n - 1.0);
            float th = atan2(p.y, p.x);
            float x = (th - a0) / da;
            float i0 = clamp(floor(x), 0.0, n - 1.0), i1 = clamp(i0 + 1.0, 0.0, n - 1.0);
            float dA = 1e3, dB = 1e3; float2 lA = 0.0, lB = 0.0;
            [unroll] for (int j = 0; j < 2; j++)
            {
                float idx = j == 0 ? i0 : i1;
                float a = a0 + idx * da;
                float Rr = R + 0.03 * S * sin(t * 2.0 + idx);
                float2 dir = float2(cos(a), sin(a));
                float2 lq = float2(dot(p, dir) - Rr, dot(p, float2(-dir.y, dir.x)));
                // a rounded scale with a short point at its free (outer) end
                float W = (row == 0 ? 0.2 : 0.18) * S;
                float d = qm_smin(length(lq) - W, qm_sdVesica(lq - float2(0.1 * S, 0.0), W * 1.2, W * 0.7), 0.06 * S);
                if (j == 0) { dA = d; lA = lq; } else { dB = d; lB = lq; }
            }
            float d = dB < 0.0 ? dB : min(dA, dB);
            float2 lq = dB < 0.0 ? lB : (dA < dB ? lA : lB);
            float idx = dB < 0.0 ? i1 : (dA < dB ? i0 : i1);
            float glint = 0.3 * smoothstep(0.6, 0.0, abs(frac(t * 0.35) * (n + 2.0) - 1.0 - idx));
            float tn = (row == 0 ? -0.08 : 0.06) + glint - 0.25 * (dB >= 0.0 ? smoothstep(0.1 * S, 0.0, dB) : 0.0) * step(dA, 0.0);
            if (row == 0) tn -= 0.25 * smoothstep(0.12 * S, 0.0, dInner);
            qo_paint(K, L, p, d, w, tn);
            qo_ink(K, L, max(abs(lq.y), -lq.x - 0.05 * S), w * qm_fill(d + K.er + 0.05 * S) * 0.5 * smoothstep(0.35 * S, 0.0, lq.x));
            dInner = d;
        }
    }
    else if (motif == 13 && QO_ON(13))
    {
        // talisman: three paper seal strips with a column of red script, burning away from the bottom up late in life
        w *= keep;
        [loop] for (int i = 0; i < 3; i++)
        {
            float a = (i - 1.0) * 0.28 + 0.03 * sin(t * 2.0 + i);
            float2 q = q_rot(p - float2((i - 1.0) * 0.55 * S, 0.0), -a);
            float unf = lerp(-0.6 * S, 0.6 * S, saturate(c.age * 4.5));                        // unrolls downward
            float burn = lerp(0.6 * S, -0.7 * S, qm_win(c.age, 0.55, 0.95)) + (qn_tex(q * 0.6).r - 0.5) * 0.12 * S;
            float d = max(q_sdBox(q, float2(0.17, 0.58) * S), q.y - min(burn, unf));
            float fray = step(0.6 * S - 0.05 * S, q.y) * step(0.5, frac(q.x / (0.03 * S)));
            float paper = qm_fill(d) * (1.0 - fray);
            qm_shadeMap(P, w * qm_fill(d - 1.5 * px) * 0.55, float3(0.2, 0.15, 0.1));
            qm_over(P, lerp(float3(0.78, 0.71, 0.55), float3(0.88, 0.83, 0.69), q.x / (0.34 * S) + 0.5), w * paper * 0.92);
            qm_over(P, qm_color(m, v, 0.4), w * qm_fill(abs(q_sdBox(q, float2(0.17, 0.58) * S) + 0.025 * S) - 0.6 * px) * paper);
            float gy = (q.y + 0.5 * S) / (0.22 * S); float gi = floor(gy);
            float2 gl = float2(q.x / (0.09 * S), (frac(gy) - 0.5) * 2.0);
            float rd = q_rune(gl, gi + i * 7.0 + 3.0) * 0.09 * S;
            qm_over(P, float3(0.627, 0.078, 0.165), w * paper * step(gi, 3.5) * step(-0.5, gi) * qm_fill(rd - 0.9 * px));
            float edge = qb_stroke(q.y - burn, 1.2 * px) * step(abs(q.x), 0.17 * S) * step(c.age, 0.97);
            qm_emit(P, float3(1.0, 0.55, 0.18), w * edge * step(0.55, c.age) * (0.85 + 0.15 * sin(c.ts * 75.0 + i * 2.0)));
        }
    }
    else if (motif == 14 && QO_ON(14))
    {
        // clockwork: a big spoked gear and a meshing small gear turning in 8 Hz steps, engraved ticks, a painted hand
        float r = length(p), th = qb_ang(p);
        float a1 = ts8 * 0.25;
        float g1 = r - 0.9 * S - 0.12 * S * step(0.5, frac((th + a1) * 18.0 / Q_TAU));
        float ring1 = max(g1, 0.6 * S - r);
        float spokes = max(abs(dot(q_rot(p, a1), float2(0.0, 1.0))) - 0.05 * S, r - 0.65 * S);
        spokes = min(spokes, max(abs(dot(q_rot(p, a1 + 1.047), float2(0.0, 1.0))) - 0.05 * S, r - 0.65 * S));
        spokes = min(spokes, max(abs(dot(q_rot(p, a1 + 2.094), float2(0.0, 1.0))) - 0.05 * S, r - 0.65 * S));
        float hub = r - 0.15 * S;
        float2 q2 = p - float2(1.35, -0.75) * S; float r2 = length(q2), th2 = qb_ang(q2);
        float g2 = r2 - 0.42 * S - 0.1 * S * step(0.5, frac((th2 - a1 * 2.0) * 9.0 / Q_TAU));
        float ring2 = max(g2, 0.25 * S - r2);
        qo_paint(K, L, p, ring2, w, -0.12);
        qo_paint(K, L, p, min(ring1, min(spokes, hub)), w, 0.0);
        qo_ink(K, L, qm_ticks(p, 0.75 * S, 12.0, 0.05 * S, 0.5 * px, 0.0), w * step(r, 0.82 * S) * qm_fill(ring1 + K.er) * 0.8);
        float ha = floor(ts8 * 4.0) * Q_TAU / 12.0 - Q_PI * 0.5;
        float hand = qo_taper(p, 0.0, 0.62 * S * float2(cos(ha), sin(ha)), 0.06 * S, 0.012 * S);
        qo_paint(K, L, p, hand, w, 0.28);
    }
    else if (motif == 15 && QO_ON(15))
    {
        // root: a tapered taproot GROWING down from a short stem, side roots branching off it (tapering, curving down) and
        // fine rootlets off every branch (dark, never pale lines); no ground bar
        float d = 1e3; float hair = 1e3;
        float2 a0 = float2(0.0, -0.95) * S;
        [loop] for (int i = 0; i < 5; i++)
        {
            float y0 = (-0.95 + 0.4 * i) * S, y1 = y0 + 0.4 * S;
            float2 pa = float2(0.12 * S * sin(i * 1.7 + 0.5), y0), pb = float2(0.12 * S * sin(i * 1.7 + 2.2), y1);
            if (i == 0) pa = a0;
            d = min(d, qo_taper(p, pa, pb, (0.16 - 0.03 * i) * S, (0.13 - 0.03 * i) * S));
            [branch] if (i >= 1 && i <= 3)
            {
                [loop] for (int sgi = 0; sgi < 2; sgi++)
                {
                    float sg = sgi == 0 ? -1.0 : 1.0;
                    float hb = q_hash(float2(i * 3.0 + sgi, 5.0));
                    float2 bs = pa + float2(0.0, 0.1 * S * hb);
                    float bl = (0.75 - 0.12 * i) * S * (0.8 + 0.4 * hb);
                    float2 bm = bs + float2(sg * bl * 0.55, bl * 0.2 + 0.03 * S * sin(t * 1.5 + i));
                    float2 be = bs + float2(sg * bl, bl * 0.6);
                    d = min(d, min(qo_taper(p, bs, bm, 0.07 * S, 0.045 * S), qo_taper(p, bm, be, 0.045 * S, 0.008 * S)));
                    [loop] for (int k = 0; k < 3; k++)
                    {
                        float2 hp = lerp(bs, be, 0.3 + 0.25 * k) + float2(0.0, 0.02 * S);
                        float ha = (k & 1) == 0 ? 1.9 : 1.2;
                        hair = min(hair, q_sdSeg(p, hp, hp + 0.22 * S * float2(sg * cos(ha), sin(ha))));
                    }
                }
            }
        }
        float front = lerp(-1.0 * S, 1.4 * S, q_easeOut(saturate(c.age / 0.35)));
        d = max(d, p.y - front); hair = max(hair, p.y - front);
        qo_shade(L, w * q_strokeA(hair + K.er, 1.0 * px) * 0.45);
        qo_over(L, 0.24, w * q_strokeA(hair + K.er, 0.5 * px) * 0.8);
        qo_paint(K, L, p, d, w, 0.0);
    }
    else if (motif == 16 && QO_ON(16))
    {
        // star: a PAINTED star emblem (no white points, no lines): a large five-pointed star with bevelled rays (each ray
        // split into a lit and a shaded facet) turning slowly, four small four-pointed stars of the same matter twinkling
        // round it on a dark nebula patch; only a small core glow in the ramp's bright stop
        float neb = smoothstep(0.35, 0.75, qn_fbm(p * 0.35 / S + 0.2)) * smoothstep(1.0, 0.45, length(p * float2(0.75, 1.0)) / (2.0 * S) + (K.n - 0.5) * 0.4);
        qo_shade(L, w * neb * 0.55 * (1.0 - K.ds));
        float rot = 0.12 * t + 0.6 * (1.0 - ap);
        float2 q = q_rot(p, -rot);
        float pul = 1.0 + 0.04 * sin(t * 2.5);
        float big = qo_sdStar(q, 0.78 * S * pul, 5.0, 2.6);
        float best = big; float tone = 0.32 * qo_bevel(p, 5.0, rot - Q_PI * 0.5);
        [loop] for (int i = 0; i < 4; i++)
        {
            float2 h = q_hash2(float2(i * 3.7, c.seed));
            float a = -2.6 + i * 1.25 + (h.x - 0.5) * 0.5;
            float2 sp = float2(cos(a), sin(a) * 0.8) * (1.2 + 0.25 * h.y) * S;
            float tw = 0.75 + 0.25 * sin(t * 3.0 + i * 2.0);
            float sr = (0.2 + 0.08 * h.y) * S * tw;
            float2 sq = p - sp;
            float ds = min(qm_sdRhombus(sq, float2(sr, 0.28 * sr)), qm_sdRhombus(sq, float2(0.28 * sr, sr)));   // four-pointed
            if (ds < best) { best = ds; tone = 0.05 + 0.26 * (sq.x * sq.y > 0.0 ? 1.0 : -1.0) * sign(-sq.y - 0.3 * sq.x); }
        }
        qo_paint(K, L, p, best, w, tone);
        qo_glow(L, w * qm_soft(length(p) - 0.12 * S, 0.12 * S) * 0.3 * (1.0 - K.ds));
    }
    else if (motif == 17 && QO_ON(17))
    {
        // eye: one large almond eye (motif layer, painted): lids as a lit fold round the opening, the eyeball in the ramp's
        // bright stops shaded under the upper lid, an iris with radial striations and a dark slit pupil that looks
        // around, one small glint; it opens early in life and closes at the end
        float op = q_easeOut(qm_win(c.age, 0.0, 0.15)) * (1.0 - q_easeIn(qm_win(c.age, 0.9, 1.0)));
        float o = max(op, 0.06);
        float inner = qm_sdVesica(p, 1.0 * S, 0.42 * S * o);
        float lid = max(qm_sdVesica(p, 1.18 * S, (0.42 * o + 0.14) * S), -inner + 0.5 * px);
        qo_paint(K, L, p, lid, w, -0.04);
        float ball = qm_fill(inner + K.er);
        qo_over(L, 0.6 + 0.12 * K.n - 0.3 * saturate((p.y / (0.42 * S * o) + 1.0) * 0.6), w * ball);
        float2 iq = p - float2(0.35 * S * sin(t * 0.9), 0.0);
        float ir = length(iq) / (0.34 * S);
        float stri = 0.5 + 0.5 * sin(atan2(iq.y, iq.x) * 14.0);
        qo_over(L, 0.18 + 0.32 * saturate(1.0 - ir) + 0.12 * stri * ir, w * ball * qm_fill(ir * 0.34 * S - 0.34 * S));
        qo_over(L, 0.0, w * ball * qm_fill(qm_sdEllipse(iq, float2(0.07, 0.25) * S)));
        qo_ink(K, L, ir * 0.34 * S - 0.34 * S, w * ball * 0.8);
        qo_glow(L, w * ball * qm_fill(length(iq + float2(0.12, 0.12) * S) - 0.035 * S - 0.3 * px) * 0.9);
    }
    else if (motif == 18 && QO_ON(18))
    {
        // horn / antler: two curved tapered horns with growth rings, rising as they appear
        float rise = (1.0 - q_easeOut(ap)) * 0.4 * S;
        float2 a = qb_spike(float2(-p.x, p.y - rise), float2(0.35, 0.6) * S, 1.3 * S, 0.17 * S, 0.45);
        float2 b = qb_spike(float2(p.x, p.y - rise), float2(0.35, 0.6) * S, 1.3 * S, 0.17 * S, 0.45);
        float d = min(a.x, b.x);
        qo_paint(K, L, p, d, w, 0.0);
        float rings = abs(frac(p.y / (0.12 * S)) - 0.5) - 0.38;
        qo_ink(K, L, rings * 0.12 * S, w * qm_fill(d + K.er + 0.03 * S) * 0.6);
    }
    else if (motif == 19 && QO_ON(19))
    {
        // flame-crown: a phoenix head in profile facing right (neck rising from the lower left, hooked beak, bright eye),
        // crowned by 5 FLAME TONGUES licking up and back from the skull (wide at the root, curling, flickering at 12 Hz),
        // and one raised wing of 5 flame feathers fanning up behind the neck
        float fl = qb_step(c.t, 12.0);
        float2 hc = float2(0.15, -0.05) * S;
        float2 q = p - hc;
        float head = qm_sdEllipse(q, float2(0.32, 0.25) * S);
        float neck = min(qo_taper(p, hc + float2(-0.1, 0.15) * S, float2(-0.18, 0.6) * S, 0.13 * S, 0.12 * S), qo_taper(p, float2(-0.18, 0.6) * S, float2(-0.45, 1.05) * S, 0.12 * S, 0.17 * S));
        float beak = qm_sdTriangle(q_rot(q - float2(0.26, 0.02) * S, 0.3), 0.1 * S, 0.4 * S);
        beak = max(beak, -qm_sdEllipse(q - float2(0.55, 0.22) * S, float2(0.2, 0.1) * S));
        float crest = 1e3; float wing = 1e3;
        [loop] for (int i = 0; i < 5; i++)
        {
            float h = q_hash(float2(i, floor(fl * 12.0)));
            // crown tongue
            float a = -1.45 - 0.33 * i;
            float2 dir = float2(cos(a), sin(a));
            float2 b0 = 0.14 * S * dir;
            float hgt = (0.62 + 0.16 * (i == 1 || i == 2) + 0.08 * h) * S;
            float2 lq = float2(dot(q - b0, dir), dot(q - b0, float2(-dir.y, dir.x)));
            float u = saturate(lq.x / hgt);
            lq.y -= (sin(lq.x * 5.0 / S - t * 6.0 + i) * 0.05 * S + 0.22 * S * u) * u;                     // licks and curls back
            crest = min(crest, qm_sdVesica(float2(lq.x - hgt * 0.5, lq.y), hgt * 0.5, 0.15 * S));
            // wing feather
            float wa = -2.5 + 0.28 * i + 0.04 * sin(t * 2.0 + i);
            float2 wd = float2(cos(wa), sin(wa));
            float2 w0 = float2(-0.4, 0.62) * S;
            float wl = (1.0 - 0.08 * abs(i - 1.0)) * S;
            float2 wq = float2(dot(p - w0, wd), dot(p - w0, float2(-wd.y, wd.x)));
            float wu = saturate(wq.x / wl);
            wq.y -= (0.12 * S * wu * wu + 0.03 * S * sin(wq.x * 6.0 / S - t * 5.0 + i)) * wu;
            wing = min(wing, max(abs(wq.y) - 0.15 * S * sin(Q_PI * min(0.2 + wu * 1.1, 1.0)) - 0.015 * S, max(-wq.x, wq.x - wl)));
        }
        qo_paint(K, L, p, wing, w, -0.06);
        qo_paint(K, L, p, crest, w, 0.22);
        qo_glow(L, w * qm_fill(crest + K.er + 0.04 * S) * 0.45);
        qo_paint(K, L, p, min(head, neck), w, 0.0);
        float fe = abs(frac((p.y - 0.4 * p.x) / (0.14 * S)) - 0.5);
        qo_over(L, 0.0, w * qm_fill(neck + K.er + 0.03 * S) * (1.0 - qm_fill(head)) * smoothstep(0.1, 0.03, fe) * 0.45);
        qo_paint(K, L, p, beak, w, 0.32);
        qo_over(L, 0.0, w * qm_fill(length(q - float2(0.08, -0.06) * S) - 0.065 * S + K.er));
        qo_glow(L, w * qm_fill(length(q - float2(0.09, -0.07) * S) - 0.028 * S + K.er));
    }
    else if (motif == 20 && QO_ON(20))
    {
        // lotus: a lotus bloom seen from the side, rising from a cupped receptacle: four back petals in shade, then the
        // outer, side and centre petals overlapping in front, each pointed, veined, darker at the base and lighter at the
        // tip; the petals open from a bud as it appears and sway with a slow breath; a seed pod glows at the heart
        float open = 0.25 + 0.75 * q_easeOut(saturate(c.age / 0.3));
        float br = 0.04 * sin(t * 1.8);
        float2 B = float2(0.0, 0.42) * S;
        float dBack = 1e3, dOut = 1e3, dSide = 1e3, dMid = 1e3; float uB = 0.0, uO = 0.0, uS = 0.0, uM = 0.0; float vM = 1e3;
        [loop] for (int i = 0; i < 9; i++)
        {
            // 0..3 back, 4..5 outer, 6..7 side, 8 centre
            float sgn = (i & 1) == 0 ? -1.0 : 1.0;
            float spread = i < 4 ? (i < 2 ? 0.3 : 0.85) : (i < 6 ? 1.2 : (i < 8 ? 0.6 : 0.0));
            float L = (i < 4 ? 0.92 : (i < 6 ? 0.66 : (i < 8 ? 0.86 : 0.98))) * S;
            float W = (i < 4 ? 0.2 : (i < 6 ? 0.19 : (i < 8 ? 0.23 : 0.25))) * S;
            float a = sgn * spread * open + br * sgn;
            float2 dir = float2(sin(a), -cos(a));
            float2 lq = float2(dot(p - B, dir), dot(p - B, float2(-dir.y, dir.x)));
            lq.y -= 0.12 * sgn * spread * lq.x * lq.x / S;                        // tips curl outward
            float d = qm_sdVesica(float2(lq.x - L * 0.5, lq.y), L * 0.5, W);
            float u = saturate(lq.x / L);
            if (i < 4) { if (d < dBack) { dBack = d; uB = u; } }
            else if (i < 6) { if (d < dOut) { dOut = d; uO = u; } }
            else if (i < 8) { if (d < dSide) { dSide = d; uS = u; } }
            else { dMid = d; uM = u; vM = lq.y; }
        }
        float rec = qm_sdEllipse(p - B - float2(0.0, 0.04 * S), float2(0.34, 0.12) * S);
        qo_paint(K, L, p, dBack, w, -0.22 + 0.25 * uB);
        qo_paint(K, L, p, min(dOut, rec), w, -0.1 + 0.3 * uO);
        qo_paint(K, L, p, dSide, w, -0.02 + 0.3 * uS);
        qo_paint(K, L, p, dMid, w, 0.04 + 0.3 * uM);
        qo_ink(K, L, vM, w * qm_fill(dMid + K.er + 0.04 * S) * smoothstep(0.85, 0.2, uM) * 0.5);
        qo_glow(L, w * qm_soft(length(p - B + float2(0.0, 0.18 * S)) - 0.06 * S, 0.14 * S) * 0.35 * open * (1.0 - K.ds));
    }
    [branch] if (L.a + L.sh + L.e > 0.0) qo_flush(m, v, L, keep, P);
}
#endif
