// _QebStrike v0.5.3 geometry and timeline (original work of this project; owner: combat family artist).
// Every function fills the matter slots (CxSlots, ../common/QebCombat3.cginc) for THIS pixel and paints the weapon's own
// silhouette into two paints: `pre` (under the matter: pressure, gashes, maw interior, under-strokes) and `post` (over
// the matter: teeth, fangs, the gnomon, the blade's lit edge). The matter itself is drawn once, by cx_paintMatter.
//
// Event timeline (contract 2.18, E1): wind-up 0-0.14, strike 0.14-0.28, impact window 0.28-0.36, hold 0.36-0.43,
// secondary 0.43-1. A technique's damage packet (E2) lands at 0.06 with no wind-up.
// p = iso position around the defender (y down); l = cx_loc(p, dir) (x along the blow, y across); S = size factor.
//
// Round 2 (slice review, SLICE_REVIEW.md 3.1 / 4.1): no cell box anywhere (a soft contact shadow instead), the jab's
// trail is soft-gated, the critical has a crossing stroke and a 1.3x hotter bloom with a ragged dark beat, every bite
// has its own head (snake fangs, taotie bronze mask-jaw, swarm mandibles, pearl-tooth jaws), blunt blows let the
// matter make the silhouette (gel splat, prismatic shards, stone chips) under 3-5 short impact lines, the horn dissolves
// after the gore, the ghost hand is a hand with a dark palm and wisp tails, soul wisps replace the bubble cluster.
#ifndef QEB_STRIKE3_INCLUDED
#define QEB_STRIKE3_INCLUDED

#define SK_UI 0.28          // contact
#define SK_AC 0.14          // matter impact age at the contact

// how a matter breaks under a blow: 0 stone / dust (chips, crater cracks), 1 liquid (splat, no cracks), 2 faceted
// (prismatic / crystal / ice / gold shards), 3 airy (a gust, no crater)
int sk_breakKind(int m)
{
    if (m == QM_GEL || m == QM_WATER || m == QM_ACID || m == QM_POISON) return 1;
    if (m == QM_CRYSTAL || m == QM_ICE || m == QM_GOLD || m == QM_BONE) return 2;
    if (cx_airy(m) > 0.5 || m == QM_LIGHT || m == QM_SOUL || m == QM_LIGHTNING || m == QM_FIRE) return 3;
    return 0;
}

// the matter's own impact on the defender, its residue and its fragments (shared by every weapon)
void sk_landing(inout CxSlots s, float2 p, float S, float u, float ui, float u0, float iScale, float iW)
{
    s.iP = p - float2(0.0, 0.35 * S);                      // anchored low on the tile: rising matter engulfs the creature
    s.iAge = cx_impAge(u, u0, ui, SK_AC);
    s.iScale = iScale; s.iW = iW * step(u0, u);
    float after = qm_win(u, ui, ui + 0.06);
    s.gP = p - float2(0.0, 0.45 * S); s.gScale = S;
    s.gIn = after * qm_soft(length(s.gP * float2(1.0, 1.35)) - 0.75 * S, 0.35) * (1.0 - qm_win(u, 0.8, 1.0) * 0.5);
    s.gW = 0.85;
    s.pP = p; s.pScale = 0.75 * S; s.pDir = float2(0.0, -1.0);
    s.pReg = qm_win(u, ui, ui + 0.05) * (1.0 - qm_win(u, 0.82, 1.0)) * qm_soft(length(p) - 1.6 * S, 0.5);
}
// a short dark beat right after the contact (rule 2.11) and the pressure under the blow; the shape is a ragged
// vignette, never a disc
void sk_pressure(inout QmPaint pre, float2 p, float S, float u, float ui, float strength, float seed)
{
    float k = qm_win(u, ui - 0.02, ui) * (1.0 - qm_win(u, ui + 0.03, ui + 0.11));
    [branch] if (k <= 0.0) return;
    qm_shadeMap(pre, strength * k * cx_vignette(p, 0.95 * S, seed, u), float3(0.05, 0.035, 0.05));
}
// the critical's second stroke: a crescent of the matter crossing the defender at right angles to the blow, one beat
// after the contact (E1 critical: "a second crossing stroke"); it uses the trail slot once the jab's own trail is gone
void sk_crossStroke(inout CxSlots s, inout QmPaint pre, float2 p, float2 dir, float S, float u, float ui, float seed, int m)
{
    float2 d2 = normalize(float2(-dir.y, dir.x) * 0.9 + dir * 0.45);
    float2 l = cx_loc(p, d2);
    float sg = q_hash1(seed * 0.29) > 0.5 ? 1.0 : -1.0;
    float rev = q_easeOut(qm_win(u, ui - 0.01, ui + 0.07));
    CxArc a = cx_slashArc(l, 0.17 * S, rev, q_easeIn(qm_win(u, ui + 0.12, ui + 0.4)), sg, 1.15 * S, 1.05);
    float alive = step(ui - 0.01, u) * (1.0 - qm_win(u, ui + 0.34, ui + 0.46));
    float hot = (m == QM_FIRE || m == QM_LIGHTNING || m == QM_LIGHT) ? 1.0 : 0.3;
    cx_bladeArc(pre, a, alive * (1.0 - 0.4 * a.along), hot, -a.across, cx_airy(m));
    float2 tg = cx_wld(float2(a.tang.x, a.tang.y * sg), d2);
    float wT = alive * (1.0 - qm_win(u, ui + 0.2, ui + 0.4)) * step(a.d, 0.7 * S) * step(ui + 0.04, u);
    if (wT > s.tW * 0.6)
    {
        s.tP = -tg * a.sBack + float2(-tg.y, tg.x) * a.across; s.tDir = tg;
        s.tAlong = a.along; s.tAcross = a.across; s.tScale = 0.36 * S; s.tAge = qm_win(u, ui, 0.9); s.tW = wT;
    }
}

// ------------------------------------------------------------------------------------------------ 1 burst / contact
// The matter's projectile form lunges from the attacker's side into the defender (a flame jab, an ice javelin, a water
// fist, a tumbling stone), then the matter's own impact blooms on the cell.
void sk_contact(inout CxSlots s, inout QmPaint pre, inout QmPaint post, float2 p, float2 dir, float S, float u, float ui,
                float packet, float crit, float seed, int m, int v)
{
    float L = 1.7 * S;
    float go = qm_accel(qm_win(u, ui - 0.18, ui));
    float2 head = -dir * L * (1.0 - go) - float2(0.0, 0.2 * S);
    float2 tp = p - head;
    float2 tl = cx_loc(tp, dir);
    float trav = max(L * go, 0.35);
    s.tP = tp; s.tDir = dir; s.tAlong = -tl.x / trav; s.tAcross = tl.y; s.tScale = 0.55 * S; s.tAge = go;
    // the jab's trail lives from its gathering to just after the contact and fades (no hard cut in time or space)
    s.tW = (1.0 - packet) * qm_win(u, ui - 0.2, ui - 0.15) * (1.0 - qm_win(u, ui, ui + 0.06));
    // critical: the bloom is 1.3x larger and hotter (cx_energy +0.2 in the frag) and a crossing stroke follows
    float big = packet > 0.5 ? 0.85 : (1.25 + 0.4 * crit);
    sk_landing(s, p, S, u, ui, packet > 0.5 ? 0.0 : ui - 0.14, big * S, 1.0);
    [branch] if (crit > 0.5) sk_crossStroke(s, pre, p, dir, S, u, ui, seed, m);
    sk_pressure(pre, p, S, u, ui, packet > 0.5 ? 0.35 : 0.55, seed);
}

// ------------------------------------------------------------------------------------------------ 10 slash / 6 edge
// one slash arc in the blow's frame: centre behind the defender, sweeping across it; sg mirrors the sweep
CxArc sk_slashArc(float2 l, float S, float u, float ui, float sg, float delay, float R, float half)
{
    // l is already offset by the caller for a second slash; the tail appears in the wind-up (0.02-0.14)
    float rev = 0.1 * qm_win(u, 0.02, 0.14) + 0.9 * q_easeOut(qm_win(u, 0.14 + delay, ui - 0.01 + delay));
    return cx_slashArc(l, 0.2 * S, rev, q_easeIn(qm_win(u, 0.43 + delay, 0.86 + delay)), sg, R, half);
}
// edgeMode 0 slash, 1 erasing / crease edge (void, space): a negative crescent that folds the map shut
void sk_slash(inout CxSlots s, inout QmPaint pre, inout QmPaint post, inout float2 warp, float2 p, float2 dir, float S,
              float u, float ui, float crit, float seed, int m, int v, float edgeMode)
{
    float2 l = cx_loc(p, dir);
    float sg = q_hash1(seed * 0.71) > 0.5 ? 1.0 : -1.0;
    float R = 1.25 * S, half = 1.15;
    CxArc a = sk_slashArc(l, S, u, ui, sg, 0.0, R, half);
    float sgU = sg, offU = 0.0, RU = R;
    [branch] if (crit > 0.5)
    {   // a second, crossing slash one beat later
        CxArc b = sk_slashArc(l + float2(0.1 * S, 0.0), S * 0.92, u, ui, -sg, 0.07, R * 0.92, half);
        if (b.d < a.d) { a = b; sgU = -sg; offU = 0.1 * S; RU = R * 0.92; }
    }
    float alive = step(0.02, u) * (1.0 - qm_win(u, 0.86, 0.97));
    float hot = (m == QM_FIRE || m == QM_LIGHTNING || m == QM_LIGHT) ? 1.0 : 0.3;
    // the blade: under-stroke, matter body, lit inner edge (rule 2.9); an erasing edge is a dark tear with hot lips
    [branch] if (edgeMode < 0.5) cx_bladeArc(pre, a, alive * (1.0 - 0.35 * a.along), hot, -a.across, cx_airy(m));
    else
    {
        float open = qm_win(u, 0.14, ui) * (1.0 - q_easeIn(qm_win(u, 0.5, 0.8)));
        // the tear's lips are ragged (noise along the cut) and it crumbles into flakes from the tail
        float rag = 0.025 * S * (q_noise(float2(a.sBack * 6.0, seed + floor(u * 14.0))) - 0.5);
        float dTear = a.d + 0.02 + rag;
        qm_shadeMap(pre, alive * open * qm_fill(dTear), cx_col(0.02));
        float lip = q_strokeA(dTear, 0.6 * q_px()) * alive * open;
        qm_emit(pre, cx_col(0.85), lip * 0.9);
        // flakes peel off the lips along the cut (small dark-cored chips with hot rims, drifting off the edge), never
        // bars: each flake is a rotated rhombus in a cell of the arc's own (along, across) frame
        float fl = qm_win(u, ui, ui + 0.05) * (1.0 - qm_win(u, 0.62, 0.9));
        [branch] if (fl > 0.0 && abs(a.across) < 0.6 * S && a.along < 1.0)
        {
            float drift = 0.25 * S * qm_win(u, ui, 0.9);
            float2 g = float2(a.sBack / (0.16 * S), (abs(a.across) - drift) / (0.13 * S));
            float2 id = floor(g); float2 f = frac(g) - 0.5;
            float h = q_hash(id + seed);
            float2 fq = q_rot(f - (q_hash2(id * 1.3 + seed) - 0.5) * 0.4, h * 6.2832 + u * 8.0 * (1.0 - Q_CALM));
            float dF = qm_sdRhombus(fq, float2(0.3, 0.2) * lerp(0.6, 1.0, h)) * 0.14 * S;
            float aF = fl * step(h, 0.45) * step(0.5, g.y) * step(g.y, 3.5) * (1.0 - qm_win(u, 0.5 + 0.3 * h, 0.9));
            qm_over(post, cx_col(0.06), qm_fill(dF) * aF);
            qm_emit(post, cx_col(0.8), q_strokeA(dF, 0.5 * q_px()) * aF * 0.7);
        }
        // the crease: the map on both sides is drawn towards the cut and snaps back (off in reduced motion)
        float fold = 0.22 * S * q_pulse(u, ui - 0.04, ui + 0.04, 0.5, 0.75) * exp(-abs(a.across) / (0.5 * S)) * step(abs(a.across), 1.2 * S) * (1.0 - a.along);
        float2 n = normalize(p - cx_wld(float2(-0.62 * RU - offU, 0.0), dir) + 1e-4);
        warp += -n * sign(a.across) * fold;
    }
    // the matter rides the stroke: its trail along the arc (head = the blade's leading end), bent around the arc
    float2 tg = cx_wld(float2(a.tang.x, a.tang.y * sgU), dir);
    float2 nm = float2(-tg.y, tg.x);
    s.tP = -tg * a.sBack + nm * a.across; s.tDir = tg;
    s.tAlong = a.along; s.tAcross = a.across; s.tScale = 0.42 * S;
    s.tAge = qm_win(u, 0.14, 0.8); s.tW = alive * (1.0 - qm_win(u, 0.6, 0.9)) * step(a.d, 0.9 * S) * (1.0 - 0.45 * edgeMode);
    // fragments thrown off the far end, the matter's impact on the defender, residue
    // edge: the matter's own impact (a level almond tear) read as horizontal bars under the cut; the cut's tear and
    // flakes carry the event, the matter impact is only a trace
    sk_landing(s, p, S, u, ui, ui - 0.12, 0.95 * S, edgeMode > 0.5 ? 0.12 : 0.75);
    s.gW *= 1.0 - 0.65 * edgeMode; s.pReg *= 1.0 - 0.7 * edgeMode;
    float2 endP = cx_wld(float2(a.head.x - offU, a.head.y * sgU), dir);
    s.pP = p - endP; s.pDir = tg;
    s.pReg = max(s.pReg, qm_win(u, ui - 0.04, ui + 0.04) * (1.0 - qm_win(u, 0.7, 0.95)) * qm_soft(length(p - endP) - 0.9 * S, 0.4));
    sk_pressure(pre, p, S, u, ui, 0.45, seed);
}

// ------------------------------------------------------------------------------------------------ 11 claw
// 3 (critical 4) parallel rakes, slightly fanned, staggered by one frame each; each rake is a tapered talon stroke (thin
// at both ends, thickest a third from its head) filled with the matter's own body (demonic fire: flame texture along the
// rake); dark gashes persist
void sk_claw(inout CxSlots s, inout QmPaint pre, inout QmPaint post, float2 p, float2 dir, float S, float u, float ui,
             float crit, float seed, int m, int v)
{
    float sg = q_hash1(seed * 0.53) > 0.5 ? 1.0 : -1.0;
    // the rake comes down diagonally across the blow
    float2 rd = normalize(cx_wld(float2(0.55, 0.9 * sg), dir) + float2(0.0, 0.25));
    float2 l = cx_loc(p, rd);
    int n = crit > 0.5 ? 4 : 3;
    float best = 1e5, bestW = 0.0; CxArc ab = (CxArc)0; float fanB = 0.0;
    [loop] for (int k = 0; k < 4; k++)
    {
        if (k >= n) break;
        float off = (k - 0.5 * (n - 1)) * 0.3 * S;
        float fan = (k - 0.5 * (n - 1)) * 0.06;
        float2 q = q_rot(float2(l.x, l.y - off), fan);
        float del = k * 0.035;
        float rev = q_easeOut(qm_win(u, 0.13 + del, 0.26 + del));
        float R = 2.6 * S, half = 0.42;
        float phH = -half + 2.0 * half * rev;
        float phT = -half + (phH + half) * q_easeIn(qm_win(u, 0.45 + del, 0.8 + del));
        CxArc a = cx_arc(float2(q.y, q.x), float2(-R, 0.0), R, phT, phH, 0.085 * S, 0.01 * S);
        // talon profile over the VISIBLE span: pointed at the tail and at the head, thickest near the head
        float sv = 1.0 - a.along;
        float wk = 0.075 * S * pow(saturate(sin(3.1416 * pow(saturate(sv), 1.6))), 0.75) + 0.006;
        float dk = a.d + a.w - wk;
        // gash: a dark persistent stroke where the rake has passed (on the creature's tile and around it)
        CxArc g = cx_arc(float2(q.y, q.x), float2(-R, 0.0), R, -half, phH, 0.03 * S, 0.015 * S);
        qm_shadeMap(pre, qm_fill(g.d) * qm_win(u, 0.2 + del, 0.3 + del) * (1.0 - qm_win(u, 0.75, 0.95)) * 0.8, float3(0.16, 0.03, 0.04));
        float alive = step(0.13 + del, u) * (1.0 - qm_win(u, 0.8, 0.95));
        // under-stroke and a lit leading edge only: the matter body fills the talon (below)
        qm_underStroke(pre, dk + wk, wk, 0.5 * alive, float3(0.06, 0.03, 0.04));
        qm_over(post, cx_col(0.86), q_strokeA(dk + 1.0 * q_px(), 0.5 * q_px()) * alive * 0.7);
        if (dk < best) { best = dk; ab = a; fanB = fan; bestW = alive; }
    }
    // the matter's body inside the talons (one call: the nearest rake); a thin painted core keeps the stroke readable
    // where the matter is sparse
    s.bP = p; s.bDir = (m == QM_FIRE || m == QM_SHADOW) ? float2(0.0, -1.0) : rd; s.bDens = cx_dens(best, 0.04) * bestW;
    s.bScale = 0.35 * S; s.bAge = qm_win(u, 0.13, 0.9); s.bW = 1.0;
    qm_over(pre, cx_col(0.55), qm_fill(best + 0.012 * S) * bestW * 0.55);
    float2 tw = cx_wld(q_rot(float2(ab.tang.y, ab.tang.x), -fanB), rd);
    s.tP = -tw * ab.sBack + float2(-tw.y, tw.x) * ab.across; s.tDir = tw;
    s.tAlong = ab.along; s.tAcross = ab.across; s.tScale = 0.3 * S; s.tAge = qm_win(u, 0.15, 0.8);
    s.tW = (1.0 - qm_win(u, 0.5, 0.85)) * step(best, 0.6 * S) * 0.7 * bestW;   // no trail before the rakes (wind-up slab)
    sk_landing(s, p, S, u, ui, ui - 0.1, 0.85 * S, 0.65);
    sk_pressure(pre, p, S, u, ui, 0.35, seed);
}

// ------------------------------------------------------------------------------------------------ 12 bite
// Four heads, chosen by the matter (the weapon blueprints that bite: QEB_Bite snake / poison, QEB_TaotieMaw maw,
// QEB_KnotMandibles swarm, QEB_PearlToothBite draconic water):
//   0 jaws   : two arched jaws with pearl-round teeth (dragon's pearl-tooth bite; any other biting matter)
//   1 fangs  : a narrow serpent jaw with TWO LONG CURVED FANGS that strike down into the prey, venom at their tips
//   2 mask   : the taotie's bronze mask-jaw: two heavy plates with SQUARE teeth, a groove border, curled brows and eyes
//   3 pincers: two curved, serrated mandibles closing sideways like shears
int sk_biteStyle(int m)
{
    if (m == QM_MAW) return 2;
    if (m == QM_SWARM) return 3;
    if (m == QM_POISON || m == QM_NATURE || m == QM_SHADOW || m == QM_ACID) return 1;
    return 0;
}
// a long fang: a tapered horn of length len pointing down (+y), curling inward (towards -sx)
float sk_fang(float2 q, float len, float wb, float sx)
{
    float t = saturate(q.y / len);
    float cx = -sx * 0.2 * len * t * t;
    float d = (abs(q.x - cx) - wb * (1.0 - t) * (1.0 - 0.25 * t)) * 0.8;
    d = max(d, -q.y);
    return q.y > len ? length(q - float2(-sx * 0.2 * len, len)) : d;
}
void sk_bite(inout CxSlots s, inout QmPaint pre, inout QmPaint post, float2 p, float2 dir, float S, float u, float ui,
             float crit, float seed, int m, int v)
{
    int style = sk_biteStyle(m);
    float appear = qm_win(u, 0.0, 0.12);
    float snap = q_easeIn(qm_win(u, 0.16, ui));
    float rel = q_easeOut(qm_win(u, 0.5, 0.9));
    float alive = appear * (1.0 - qm_win(u, 0.72, 0.95));
    float gap = lerp(0.95, -0.06, snap) * S + 0.32 * S * rel;              // half opening between the jaw lines
    float2 q = p;
    float hot = m == QM_FIRE ? 1.0 : 0.2;
    float3 ivory = lerp(float3(0.93, 0.89, 0.78), cx_col(0.95), 0.25);
    float dJ = 1e5, dT = 1e5;                                               // jaw (matter-filled), teeth / fangs (ivory)
    float mouthW = 0.85;
    [branch] if (style == 1)
    {
        // FANGS: the serpent's head strikes in from above: an arched upper jaw (a narrow U upside down), two LONG fangs
        // hanging from its ends and curling inward, which sink into the prey on the snap; a small lower jaw rises
        float cy = lerp(-1.05, -0.38, snap) * S - 0.3 * S * rel;
        float2 uq = q - float2(0.0, cy);
        float Ru = 0.55 * S, hu = 1.05;
        float phU = atan2(uq.x, -uq.y), pcU = clamp(phU, -hu, hu);
        float2 onU = Ru * float2(sin(pcU), -cos(pcU));
        dJ = length(uq - onU) - 0.13 * S * (1.0 - 0.6 * smoothstep(0.6, 1.0, abs(pcU) / hu));
        float ly = lerp(0.95, 0.32, snap) * S + 0.3 * S * rel;
        float2 lq = q - float2(0.0, ly);
        float phL = atan2(lq.x, lq.y), pcL = clamp(phL, -0.85, 0.85);
        dJ = min(dJ, length(lq - 0.42 * S * float2(sin(pcL), cos(pcL))) - 0.06 * S * (1.0 - 0.5 * abs(pcL) / 0.85));
        float len = (0.9 + 0.2 * crit) * S;
        [unroll] for (int f = 0; f < 2; f++)
        {
            float sx = f == 0 ? -1.0 : 1.0;
            float2 root = Ru * float2(sx * sin(0.78), -cos(0.78));
            dT = min(dT, sk_fang(uq - root, len, 0.11 * S, sx));
        }
        // venom drips from the fang tips after the bite (the matter's colour), falling
        float dr = qm_win(u, ui, 0.85);
        [unroll] for (int k = 0; k < 2; k++)
        {
            float sx = k == 0 ? -1.0 : 1.0;
            float2 tip = float2(sx * (Ru * sin(0.78) - 0.2 * len), cy - Ru * cos(0.78) + len) + float2(0.0, 0.9 * S * dr * dr);
            float dD = qm_sdVesica(float2(q.y - tip.y, q.x - tip.x), 0.09 * S, 0.045 * S);
            qm_over(post, cx_col(0.62), qm_fill(dD) * step(ui, u) * (1.0 - qm_win(u, 0.7, 0.9)) * 0.9);
        }
        mouthW = 0.6;
    }
    else [branch] if (style == 2)
    {
        // MASK-JAW: the taotie's bronze plates, wide and heavy, with square teeth and a groove border, curled brows and
        // round eyes on the upper plate (a mask, not an animal jaw)
        float W = 0.95 * S, H = 0.24 * S;
        float tw = 0.11 * S, pitch = 0.27 * S;
        [unroll] for (int j = 0; j < 2; j++)
        {
            float sy = j == 0 ? -1.0 : 1.0;                                    // upper, lower
            float2 c = float2(0.0, sy * (gap + H));
            float2 jq = q - c;
            float dP = max(q_sdBox(jq, float2(W, H)) - 0.1 * S, qm_sdEllipse(jq - float2(0.0, -sy * 0.25 * S), float2(1.12 * W, 2.2 * H)));
            dJ = min(dJ, dP);
            // square teeth along the inner edge, the lower set offset half a pitch
            float sh = j == 0 ? 0.0 : 0.5;
            float tx = (frac(jq.x / pitch + 0.5 + sh) - 0.5) * pitch;
            float2 tq = float2(tx, jq.y + sy * (H + 0.09 * S));
            float dTq = q_sdBox(tq, float2(tw * 0.5, 0.1 * S * (1.0 + 0.25 * crit))) - 0.008 * S;
            dTq = max(dTq, abs(jq.x) - (W - 0.12 * S));
            dT = min(dT, dTq);
            // the groove border cut into the plate (a darker inset outline) and the brow curls / eyes on the upper plate
            float groove = q_strokeA(q_sdBox(jq, float2(W - 0.08 * S, H - 0.07 * S)), 0.6 * q_px());
            qm_shadeMap(post, groove * alive * 0.55 * step(dP, 0.0), cx_col(0.05));
            [branch] if (j == 0)
            {
                [unroll] for (int e = 0; e < 2; e++)
                {
                    float ex = e == 0 ? -1.0 : 1.0;
                    float2 eq = jq - float2(ex * 0.46 * S, -0.02 * S);
                    float re = length(eq);
                    float dEye = re - 0.11 * S;
                    float curl = abs(length(eq - float2(ex * 0.16 * S, -0.05 * S)) - 0.17 * S) - 0.025 * S;
                    curl = max(curl, -(eq.y + 0.02 * S));                    // a brow arc curling over the eye
                    qm_over(post, cx_col(0.04), qm_fill(dEye) * alive);
                    qm_emit(post, cx_col(0.9), qm_fill(re - 0.045 * S) * alive * 0.9);
                    qm_over(post, cx_col(0.8), qm_fill(curl) * alive * 0.85 * step(dP, 0.0));
                }
            }
        }
        mouthW = 0.8;
    }
    else [branch] if (style == 3)
    {
        // PINCERS: two curved mandibles hinge at the sides and close across the prey like shears, serrated inside
        float close = lerp(0.95, -0.05, snap) - 0.6 * rel;
        [unroll] for (int j = 0; j < 2; j++)
        {
            float sx = j == 0 ? -1.0 : 1.0;
            float2 hinge = float2(sx * 0.95 * S, -0.15 * S);
            float ang = -(0.05 + 0.55 * close) * sx;                          // opening angle: tips swing out, then shut
            float2 mq = q_rot(q - hinge, -ang);
            // a sickle: arc of radius R about a centre beside the hinge, tapering to the tip
            float R = 0.82 * S;
            float2 cc = float2(-sx * R, 0.0);
            float2 v2 = mq - cc;
            float ph = atan2(v2.y, -sx * v2.x);
            float tP = saturate(ph / 1.45);
            float dS = abs(length(v2) - R) - 0.09 * S * (1.0 - tP) - 0.01 * S;
            dS = max(dS, max(-ph, ph - 1.5));
            // serrations on the inner edge
            float ser = 0.025 * S * abs(frac(ph * 5.0) - 0.5) * 2.0;
            dS -= ser * step(length(v2), R);
            dJ = min(dJ, dS);
        }
        dT = 1e5;
        mouthW = 0.55;
    }
    else
    {
        // JAWS (pearl-tooth): two arches with round pearl teeth, the lower set offset half a tooth
        float Rj = 1.15 * S, half = 0.95, th = 0.15 * S;
        [unroll] for (int j = 0; j < 2; j++)
        {
            float sy = j == 0 ? -1.0 : 1.0;
            float2 c = float2(0.0, -sy * 0.55 * Rj + sy * gap);
            float2 jq = q - c;
            float ph = atan2(jq.x, sy * jq.y);
            float pc = clamp(ph, -half, half);
            float2 on = c + Rj * float2(sin(pc), sy * cos(pc));
            float wJ = th * (1.0 - 0.55 * smoothstep(0.55, 1.0, abs(pc) / half));
            dJ = min(dJ, length(q - on) - wJ);
            float nT = 6.0, seg = 2.0 * half / nT, sh = j == 0 ? 0.0 : 0.5;
            float idx = clamp(floor((ph + half) / seg - sh), 0.0, nT - 1.0 - sh * 2.0);
            float pt = -half + (idx + 0.5 + sh) * seg;
            float2 base = c + (Rj - wJ * 0.9) * float2(sin(pt), sy * cos(pt));
            dT = min(dT, length(q - base) - 0.075 * S * (crit > 0.5 ? 1.2 : 1.0));
        }
    }
    // the maw interior (negative space, rule 2.16 for maw)
    float mouth = qm_sdEllipse(q, float2(mouthW * S, max(gap, 0.0) + 0.14 * S));
    qm_shadeMap(pre, alive * (style == 2 ? 0.75 : 0.55) * qm_soft(mouth, 0.3 * S) * (1.0 - rel), cx_col(0.0));
    // jaws: body in the matter's ramp with the matter's own texture (qm_body); teeth / fangs ivory warmed by the core
    cx_blade(pre, dJ, 0.1 * S, alive, hot, 1.0);
    s.bP = p; s.bDir = float2(0.0, -1.0); s.bDens = cx_dens(dJ, 0.1) * alive; s.bScale = 0.6 * S; s.bAge = qm_win(u, 0.0, 1.0); s.bW = style == 2 ? 0.6 : 0.85;
    float3 tc = style == 2 ? cx_col(0.82) : ivory;
    qm_underStroke(post, dT, 0.02, 0.55 * alive, float3(0.06, 0.03, 0.03));
    qm_over(post, lerp(tc * 0.62, tc, saturate(-dT / (0.05 * S))), qm_fill(dT) * alive);
    // a pearl / enamel glint on round teeth and fangs
    qm_emit(post, cx_col(0.95), q_strokeA(dT + 2.0 * q_px(), 0.5 * q_px()) * alive * 0.35 * step(style, 1.5));
    // the snap: the matter bursts where the teeth meet, droplets / shards spray outward
    sk_landing(s, p, S, u, ui, ui - 0.1, 0.9 * S, style == 2 ? 0.65 : 0.8);
    sk_pressure(pre, p, S, u, ui, 0.5, seed);
}

// ------------------------------------------------------------------------------------------------ 13 blunt / horn gore
// compression -> a dark blob for two frames -> the MATTER's own break-up makes the silhouette (gel: a splat with strands;
// crystal / ice / gold / bone: faceted prismatic shards; stone / force: chips and crater cracks) with only 3-5 short
// impact lines under it -> the map dents under the weight. A horn gore (kind 3) first drives a curved horn spike in
// along the blow, which then breaks into the matter and dissolves (never left floating).
void sk_blunt(inout CxSlots s, inout QmPaint pre, inout QmPaint post, inout float2 warp, float2 p, float2 dir, float S,
              float u, float ui, float crit, float horn, float seed, int m, int v)
{
    float r = length(p);
    int bk = sk_breakKind(m);
    float comp = qm_win(u, 0.05, ui - 0.02) * (1.0 - qm_win(u, ui, ui + 0.02));
    // compression: the map is drawn towards the contact, then springs out (weight; off in reduced motion)
    float dent = 0.12 * S * (comp - 1.2 * q_pulse(u, ui, ui + 0.02, ui + 0.06, ui + 0.14));
    warp += (r > 1e-3 ? p / r : 0.0) * dent * exp(-r * r / (1.2 * S * S));
    // the dark contact blob (two frames), ragged
    qm_shadeMap(pre, q_pulse(u, ui - 0.03, ui - 0.01, ui + 0.03, ui + 0.06) * cx_vignette(p * 1.6, 0.9 * S, seed, u) * 0.7, float3(0.04, 0.03, 0.04));
    // impact lines: 3-5 short tapering wedges UNDER the matter (none for a liquid slap or a goring horn)
    float hold = qm_win(u, ui, ui + 0.02) * (1.0 - qm_win(u, 0.43, 0.56));
    float nL = (bk == 1 || horn > 0.5) ? 0.0 : (crit > 0.5 ? 5.0 : 4.0);
    [branch] if (hold > 0.0 && nL > 0.0)
    {
        float ang = atan2(p.y, p.x) + q_hash1(seed) * 6.2832;
        float id = floor(ang / 6.2832 * nL + 0.5);
        float aC = id / nL * 6.2832 + (q_hash1(id + seed) - 0.5) * 0.6;
        float h = q_hash1(id * 3.1 + seed * 0.7);
        float2 lq = q_rot(p, -(aC - q_hash1(seed) * 6.2832));
        float r0 = (0.62 + 0.12 * h) * S + 0.35 * S * qm_win(u, 0.43, 0.56), r1 = (1.0 + 0.25 * h) * S;
        float d = cx_taper(lq, float2(r0, 0.0), float2(r1, 0.0), 0.045 * S, 0.006);
        cx_blade(pre, d, 0.04 * S, hold * 0.75, 0.15, 1.0);
    }
    // the matter's break-up: faceted shards (bk 2, and the horn's puncture) burst out of the contact and fall
    float sh = qm_win(u, ui - 0.01, ui + 0.03) * (1.0 - qm_win(u, 0.62, 0.86));
    [branch] if (sh > 0.0 && (bk == 2 || horn > 0.5) && r < 1.6 * S)
    {
        float grow = q_easeOut(qm_win(u, ui - 0.01, ui + 0.05));
        float fallY = 0.5 * S * qm_accel(qm_win(u, 0.45, 0.86));
        float2 sp = (p - float2(0.0, 0.1 * S + fallY));
        float side, id;
        float dS = cx_shardFan(sp, crit > 0.5 ? 6.0 : 5.0, 2.4, 0.08 * S, (0.6 + 0.65 * grow) * S, 0.16 * S, seed, side, id);
        cx_facet(post, dS, side, id, sh, m == QM_CRYSTAL || m == QM_GOLD ? 1.0 : 0.25, m == QM_GOLD ? 0.4 : 0.15);
    }
    // crater cracks: short jagged radial cracks on the ground for solid matter (stone, force, bone, crystal)
    float cr = qm_win(u, ui, ui + 0.03) * (1.0 - qm_win(u, 0.75, 0.98));
    [branch] if (cr > 0.0 && r < 1.3 * S && bk != 1 && bk != 3)
    {
        float2 gq = float2(p.x, (p.y - 0.25 * S) * 1.6);
        float ga = atan2(gq.y, gq.x), gr = length(gq);
        float k = 7.0, cid = floor(ga / 6.2832 * k + 0.5);
        float ca = cid / k * 6.2832 + (q_hash1(cid + seed * 2.0) - 0.5) * 0.5 + 0.08 * sin(gr * 9.0 + cid);
        float dc = abs(sin(ga - ca)) * gr - 0.012 * S;
        float len = (0.55 + 0.45 * q_hash1(cid * 7.0 + seed)) * S;
        float crk = q_strokeA(dc, 0.6 * q_px()) * step(gr, len) * step(0.15 * S, gr);
        qm_shadeMap(pre, crk * cr * 0.85, float3(0.05, 0.035, 0.03));
        qm_over(pre, cx_col(0.7), q_strokeA(dc - 1.6 * q_px(), 0.5 * q_px()) * step(gr, len) * step(0.15 * S, gr) * cr * 0.5);
    }
    // horn gore: a curved, tapering horn spike thrusts in along the blow, holds, then breaks into the matter's shards
    // and dissolves in place (a noise threshold eats it from the base) instead of flying back as a floating wedge
    [branch] if (horn > 0.5)
    {
        float2 l = cx_loc(p, dir);
        float go = q_easeIn(qm_win(u, 0.1, ui));
        float tipX = lerp(-1.9, 0.25, go) * S;
        float2 hq = float2(l.x - tipX, l.y);
        float bend = 0.14 * S * (hq.x / S) * (hq.x / S);
        float dH = qm_sdTriangle(float2(-hq.x, hq.y - bend), 0.17 * S, 1.6 * S);
        float dis = qm_win(u, ui + 0.06, ui + 0.2);
        float nz = q_noise(float2(hq.x * 4.0 / S, hq.y * 4.0 / S) + seed);
        float eat = step(nz + 0.15, 1.2 * dis + 0.25 * saturate(-hq.x / (1.6 * S)) * dis);
        // the root fades out (the horn grows out of the blow, never a flat-cut wedge)
        float aH = step(0.1, u) * (1.0 - eat) * (1.0 - qm_win(u, ui + 0.16, ui + 0.24)) * (1.0 - smoothstep(0.7 * S, 1.5 * S, -hq.x));
        cx_blade(post, dH, 0.12 * S, aH, 0.2, -l.y);
        s.bP = p; s.bDir = -dir; s.bDens = cx_dens(dH, 0.1) * aH; s.bScale = 0.5 * S; s.bAge = u; s.bW = 0.8;
    }
    // liquid: the matter's splat is the silhouette, larger; airy: a gust; solid: chips (the matter's impact)
    sk_landing(s, p, S, u, ui, ui - 0.08, (bk == 1 ? 1.45 : 1.15) * S, 1.0);
    // faceted matter: the shards above ARE the silhouette; the matter's own impact settles into lumps, so it leaves early
    s.iW *= bk == 2 ? (0.45 * (1.0 - qm_win(u, 0.45, 0.65))) : 1.0;
    // the splat's strands and droplets need their whole reach: no extra fragments over them for liquids
    s.pReg *= bk == 1 ? 0.5 : 1.0;
}

// ------------------------------------------------------------------------------------------------ 5 spectral touch
// a ghost hand glides in from the attacker's side: a dark, translucent palm with luminous outline and three wisp tails
// streaming behind the wrist; its fingers close on the defender and it withdraws, drawing the defender's essence (the
// matter's trail) back with it; soul wisps with tails rise from the touch (no bubble cluster)
float sk_handSdf(float2 l, float S, float curl)
{
    // l: x along the reach (fingers towards +x), y across
    float d = qm_sdEllipse(l - float2(-0.05 * S, 0.0), float2(0.3 * S, 0.27 * S));
    [unroll] for (int f = 0; f < 4; f++)
    {
        float y = (f - 1.5) * 0.15 * S;
        float len = (0.52 - 0.08 * abs(f - 1.5)) * S * (1.0 - 0.45 * curl);
        float2 a = float2(0.18 * S, y * 1.05);
        float2 b = a + float2(len, y * 0.45 * (1.0 - curl) + 0.1 * S * curl);
        d = qm_smin(d, cx_taper(l, a, b, 0.07 * S, 0.035 * S), 0.04 * S);
    }
    d = qm_smin(d, cx_taper(l, float2(0.0, 0.26 * S), float2(0.32 * S * (1.0 - 0.3 * curl), 0.5 * S), 0.07 * S, 0.04 * S), 0.04 * S);
    return d;
}
// wisp tails: three wavy tapering strands streaming back from the wrist (x < 0), distance
float sk_wispTails(float2 l, float S, float t)
{
    float d = 1e5;
    [unroll] for (int k = 0; k < 3; k++)
    {
        float y0 = (k - 1.0) * 0.12 * S;
        float x = -l.x - 0.18 * S;                                          // distance behind the wrist
        float len = (0.95 + 0.25 * k) * S;
        float tt = saturate(x / len);
        float yc = y0 * (1.0 + 1.6 * tt) + 0.09 * S * sin(x * 7.0 / S - t * 9.0 + k * 2.1) * tt;
        float dk = abs(l.y - yc) - 0.06 * S * (1.0 - tt) - 0.004;
        d = min(d, max(dk, max(-x, x - len)));
    }
    return d;
}
void sk_spectral(inout CxSlots s, inout QmPaint pre, inout QmPaint post, float2 p, float2 dir, float S, float u, float ui,
                 float seed, int m, int v)
{
    float H = 1.35 * S;                                                    // the hand is larger than the cell (reads at 1x)
    float reach = q_easeOut(qm_win(u, 0.03, ui));
    float back = q_easeInOut(qm_win(u, 0.42, 0.95));
    float2 hand = -dir * lerp(1.9, 0.45, reach) * S - dir * 1.2 * S * back + float2(0.0, -0.15 * S);
    float curl = qm_win(u, ui - 0.04, ui + 0.06);
    float2 l = cx_loc(p - hand, dir);
    float dH = sk_handSdf(l, H, curl);
    float dW = sk_wispTails(l, H, u * 2.0);
    float aH = qm_win(u, 0.02, 0.12) * (1.0 - qm_win(u, 0.75, 0.98));
    // a dark translucent palm (the ghost occludes), a cold body tone round it, a luminous outline; wisp tails
    qm_shadeMap(pre, 0.3 * aH * qm_soft(min(dH, dW) - 0.05 * S, 0.2), cx_col(0.02));
    qm_over(pre, cx_col(0.12), 0.55 * aH * qm_fill(dH + 0.035 * S));
    qm_over(pre, cx_col(0.5), 0.4 * aH * qm_fill(dH) * (1.0 - qm_fill(dH + 0.035 * S)));
    qm_emit(pre, cx_col(0.85), 0.6 * aH * q_strokeA(dH, 0.6 * q_px()));
    qm_over(pre, cx_col(0.55), 0.45 * aH * qm_fill(dW));
    qm_emit(pre, cx_col(0.8), 0.25 * aH * qm_fill(dW));
    s.bP = p - hand; s.bDir = -dir; s.bDens = cx_dens(dW, 0.08) * aH * 0.7; s.bScale = 0.45 * S; s.bAge = u; s.bW = 0.8;
    // the essence drawn out: a stream from the defender to the withdrawing hand (head at the hand)
    float2 tp = p - hand;
    float2 tl = cx_loc(tp, -dir);
    float len = max(length(hand), 0.4);
    s.tP = tp; s.tDir = -dir; s.tAlong = -tl.x / len; s.tAcross = tl.y; s.tScale = 0.4 * S; s.tAge = back;
    s.tW = qm_win(u, ui, ui + 0.08) * (1.0 - qm_win(u, 0.8, 0.98));
    sk_landing(s, p, S, u, ui, ui - 0.1, 0.8 * S, 0.2);
    s.pReg = 0.0;                                                          // the soul motes read as bubbles here
    // soul wisps: comet-headed flames with long wavy tails rising from the touch, each on its own drifting path
    float ww = qm_win(u, ui - 0.02, ui + 0.06) * (1.0 - qm_win(u, 0.7, 0.95));
    [branch] if (ww > 0.0 && length(p) < 1.8 * S)
    {
        float dBest = 1e5, hBest = 0.0;
        [unroll] for (int k = 0; k < 4; k++)
        {
            float h = q_hash1(k * 5.3 + seed);
            float tk = saturate((u - ui + 0.02 - 0.04 * k) / 0.6);
            float2 c = float2((h - 0.5) * 1.1 * S + 0.25 * S * sin(tk * 5.0 + k), 0.2 * S - 1.4 * S * tk);
            float2 wq = p - c;
            // head at c, tail below it, waving
            float x = wq.y;
            float tail = saturate(x / (0.6 * S));
            float wx = wq.x - 0.09 * S * sin(x * 9.0 / S - u * 14.0 + k) * tail;
            float dk = min(length(wq) - 0.09 * S, max(abs(wx) - 0.075 * S * (1.0 - tail), max(-x, x - 0.6 * S)));
            dk = qm_smin(length(wq) - 0.09 * S, dk, 0.03 * S);
            if (tk <= 0.0 || tk >= 1.0) dk = 1e5;
            if (dk < dBest) { dBest = dk; hBest = 1.0 - tk; }
        }
        qm_underStroke(post, dBest, 0.02 * S, 0.15 * ww, float3(0.04, 0.05, 0.07));
        qm_over(post, cx_col(0.68), qm_fill(dBest) * ww * 0.6 * hBest);
        qm_emit(post, cx_col(0.9), qm_fill(dBest + 0.015 * S) * ww * 0.7 * hBest);
    }
    sk_pressure(pre, p, S, u, ui, 0.3, seed);
}

// ------------------------------------------------------------------------------------------------ 5b essence touch
// (fix round, CATALOGUE_REVIEW 4.1 weapon 1: the soul's EssenceTouch drew the ghost's hand.) The soul does not grasp: a
// paper LANTERN of cold soul-light floats in from the attacker's side (ribbed body, dark cap and foot, the light inside
// breathing), touches the defender and flares; then a long torn wisp, the defender's essence, is DRAWN OUT of it and
// streams back into the retreating lantern (the matter's trail, head at the lantern). No hand, no fingers.
float sk_lanternSdf(float2 q, float S, out float rib, out float caps)
{
    // q: lantern frame (y down), body an egg 0.26 x 0.34 S, caps above and below, a hanging loop on top
    float2 bq = q * float2(1.0, 0.78);
    float dB = length(bq) - 0.26 * S;
    float dCapT = q_sdBox(q - float2(0.0, -0.3 * S), float2(0.13 * S, 0.035 * S)) - 0.01 * S;
    float dCapB = q_sdBox(q - float2(0.0, 0.3 * S), float2(0.11 * S, 0.03 * S)) - 0.01 * S;
    float dLoop = abs(length(q - float2(0.0, -0.4 * S)) - 0.06 * S) - 0.012 * S;
    caps = min(min(dCapT, dCapB), dLoop);
    // ribs: three vertical bands bowing with the body
    float xr = q.x / max(0.26 * S * sqrt(saturate(1.0 - (q.y / (0.34 * S)) * (q.y / (0.34 * S)))), 1e-3);
    rib = abs(frac(xr * 1.5 + 0.5) - 0.5) * 2.0;
    return dB;
}
void sk_essence(inout CxSlots s, inout QmPaint pre, inout QmPaint post, float2 p, float2 dir, float S, float u, float ui,
                float seed, int m, int v)
{
    float go = q_easeInOut(qm_win(u, 0.02, ui - 0.02));
    float back = q_easeInOut(qm_win(u, 0.4, 0.95));
    float bob = 0.05 * S * sin(u * 18.0 * (1.0 - Q_CALM));
    float2 lan = -dir * lerp(1.8, 0.55, go) * S - dir * 1.25 * S * back + float2(0.0, -0.55 * S + bob);
    float2 q = p - lan;
    float rib, caps;
    float dL = sk_lanternSdf(q, S, rib, caps);
    float aL = qm_win(u, 0.0, 0.1) * (1.0 - qm_win(u, 0.8, 0.98));
    float flare = q_pulse(u, ui - 0.03, ui, ui + 0.04, ui + 0.14);
    float breathe = 0.75 + 0.25 * sin(u * 30.0 * (1.0 - Q_CALM));
    // the paper body: dark-edged, lit from inside (light strongest in the middle, ribs dark), caps dark lacquer
    float inside = qm_fill(dL);
    float glow = saturate(1.0 - length(q * float2(1.2, 0.95)) / (0.3 * S));
    qm_underStroke(pre, min(dL, caps), 0.025, 0.55 * aL, float3(0.03, 0.04, 0.06));
    qm_over(post, lerp(cx_col(0.45), cx_col(0.92), glow * breathe), inside * aL * 0.92);
    qm_over(post, cx_col(0.18), inside * aL * smoothstep(0.75, 0.95, rib) * 0.55);
    qm_over(post, float3(0.08, 0.06, 0.07), qm_fill(caps) * aL);
    // the flare on the touch: the light swells inside the paper and spills out of its foot (no disc round it)
    qm_emit(post, cx_col(0.9), aL * (0.35 + 0.5 * flare) * inside * glow * breathe);
    qm_emit(post, cx_col(0.85), aL * 0.5 * flare * qm_soft(length((q - float2(0.0, 0.42 * S)) * float2(1.6, 0.8)) - 0.14 * S, 0.1 * S));
    // the light it throws on the ground under it
    qm_emit(pre, cx_col(0.7), aL * 0.18 * qm_soft(length((q - float2(0.0, 0.75 * S)) * float2(1.0, 2.4)) - 0.35 * S, 0.25 * S));
    // the essence drawn out: one long torn wisp from the defender to the lantern (trail head at the lantern's foot)
    float2 foot = lan + float2(0.0, 0.32 * S);
    float2 tp = p - foot;
    float2 td = normalize(-foot + 1e-4);                                   // from the lantern back towards the defender
    float2 tl = cx_loc(tp, -td);
    float len = max(length(foot), 0.4);
    float sway = 0.12 * S * sin(tl.x * 3.5 / S + u * 12.0 * (1.0 - Q_CALM)) * saturate(-tl.x / len);
    s.tP = tp; s.tDir = -td; s.tAlong = -tl.x / len; s.tAcross = tl.y - sway; s.tScale = 0.32 * S; s.tAge = back;
    s.tW = qm_win(u, ui + 0.02, ui + 0.1) * (1.0 - qm_win(u, 0.8, 0.98)) * 0.6;
    // the wisp itself, painted: a torn ribbon from the defender (wide) to the lantern's foot (thin), drawn out over
    // 0.2 of the event, swaying, with holes torn along it; lit spine, dark under-stroke
    float fa = saturate(-tl.x / len);                                      // 0 at the lantern's foot, 1 at the defender
    float reveal = qm_win(u, ui + 0.02, ui + 0.22);
    float wW = lerp(0.03, 0.13, fa) * S;
    float dWs = max(abs(tl.y - sway) - wW, max(tl.x, -tl.x - len));
    float tear = smoothstep(0.3, 0.45, q_noise(float2(tl.x * 4.0 / S - u * 10.0 * (1.0 - Q_CALM), seed)));
    float aW = s.tW / 0.6 * step(1.0 - reveal, fa) * (0.35 + 0.65 * tear);
    qm_underStroke(pre, dWs, 0.02 * S, 0.35 * aW, float3(0.03, 0.04, 0.06));
    qm_over(post, cx_col(lerp(0.55, 0.8, fa)), qm_fill(dWs) * aW * 0.8);
    qm_emit(post, cx_col(0.92), q_strokeA(abs(tl.y - sway) - 0.2 * wW, 0.6 * q_px()) * step(0.0, -dWs) * aW * 0.5);
    // the defender's essence leaves its body: the matter's impact at a low weight (a cold flare), no fragments
    sk_landing(s, p, S, u, ui, ui - 0.08, 0.7 * S, 0.45);
    s.pReg = 0.0;
    s.gW *= 0.5;
    sk_pressure(pre, p, S, u, ui, 0.25, seed);
}

// ------------------------------------------------------------------------------------------------ 6b crease (space)
// (fix round, CATALOGUE_REVIEW 4.1 weapon 2: the CreaseEdge drew the void's dark crescent.) Space CUTS and DISPLACES the
// image: two straight parallel cuts are drawn across the defender one after the other (a seam flash each), the strip
// between them SLIDES along the cuts (the map inside it really moves: a warp, off in reduced motion), opening a hole onto
// a star field where it left and throwing a drop shadow where it overhangs; it overshoots, slides back and the cuts close
// in order. Each cut has a 1 px lit / dark bevel; the strip is a pane of cool glass with a sheen.
void sk_crease(inout CxSlots s, inout QmPaint pre, inout QmPaint post, inout float2 warp, float2 p, float2 dir, float S,
               float u, float ui, float crit, float seed, int m, int v)
{
    float sg = q_hash1(seed * 0.71) > 0.5 ? 1.0 : -1.0;
    float2 cd = normalize(cx_wld(float2(0.35, sg), dir));                // the cut direction (across the blow, oblique)
    float2 l = cx_loc(p, cd);                                            // x along the cuts, y across them
    float W = (0.4 + 0.06 * crit) * S, Lh = 1.25 * S;                   // strip width, half length of the cuts
    float c0 = -0.5 * W, c1 = 0.5 * W;
    // the cuts draw one after the other (the second a beat later), from one end to the other
    float dr0 = qm_win(u, 0.1, ui - 0.04), dr1 = qm_win(u, 0.16, ui);
    float close = qm_win(u, 0.7, 0.86);
    float slide = W * (1.1 * q_easeOut(qm_win(u, ui, ui + 0.1)) - 0.25 * q_pulse(u, ui + 0.08, ui + 0.12, ui + 0.14, ui + 0.2)) * (1.0 - q_easeInOut(qm_win(u, 0.55, 0.72)));
    slide = Q_CALM > 0.5 ? 0.6 * W * qm_win(u, ui, ui + 0.05) * (1.0 - qm_win(u, 0.55, 0.72)) : slide;
    float inS = step(c0, l.y) * step(l.y, c1);
    float alive = step(0.1, u) * (1.0 - close);
    // the strip's content, shifted along the cuts (map warp, the strip's ends become a staircase)
    float endFar = Lh * 0.82, endNear = -Lh * 0.82;
    float inStrip = inS * step(endNear + slide, l.x) * step(l.x, endFar + slide);
    warp += -cd * slide * inStrip;
    // the hole where the strip has left: the star field (near black, a few 1 px stars fixed in the strip's frame)
    float hole = inS * step(endNear, l.x) * step(l.x, endNear + slide) * alive;
    float2 sgd = float2(l.x, l.y) / (0.07 * S);
    float star = step(0.93, q_hash(floor(sgd) + seed)) * qm_fill(length(frac(sgd) - 0.5) * 0.07 * S - 0.6 * q_px());
    qm_shadeMap(pre, hole * 0.92, float3(0.01, 0.01, 0.025));
    qm_emit(post, lerp(cx_col(0.85), float3(0.85, 0.9, 1.0), 0.5), hole * star * 0.9);
    // the overhang beyond the far end throws a drop shadow; the strip is cool glass with a sheen sliding along it
    float over = inS * step(endFar, l.x) * step(l.x, endFar + slide + 0.06 * S) * alive;
    qm_shadeMap(pre, over * 0.4 * smoothstep(endFar + slide + 0.06 * S, endFar, l.x), float3(0.02, 0.02, 0.04));
    float glass = inStrip * alive * qm_win(u, ui - 0.02, ui + 0.04);
    qm_over(post, cx_col(0.62), glass * 0.16);
    float sheen = qm_soft(abs(l.x - lerp(endNear, endFar, qm_win(u, ui, 0.65)) - 0.4 * (l.y - c0)) - 0.04 * S, 0.03 * S);
    qm_emit(post, cx_col(0.95), glass * sheen * 0.45);
    // the cuts: a 1 px dark seam with a lit lip on one side; a seam flash as each one completes (no white: matter hue)
    [unroll] for (int k = 0; k < 2; k++)
    {
        float yk = k == 0 ? c0 : c1, dk = k == 0 ? dr0 : dr1;
        float xHead = lerp(-Lh, Lh, dk);
        float span = step(-Lh, l.x) * step(l.x, xHead) * (1.0 - smoothstep(Lh * 0.85, Lh, abs(l.x)) * 0.7);
        float dSeam = abs(l.y - yk) - 0.4 * q_px();
        float a = span * alive;
        qm_shadeMap(post, a * q_strokeA(dSeam, 0.6 * q_px()), float3(0.01, 0.01, 0.03));
        qm_over(post, cx_col(0.9), a * q_strokeA(l.y - yk - (k == 0 ? -1.6 : 1.6) * q_px(), 0.5 * q_px()) * 0.85);
        float fl = q_pulse(u, (k == 0 ? ui - 0.04 : ui) - 0.02, k == 0 ? ui - 0.04 : ui, (k == 0 ? ui - 0.04 : ui) + 0.01, (k == 0 ? ui - 0.04 : ui) + 0.04);
        qm_emit(post, cx_col(0.9), fl * span * qm_soft(abs(l.y - yk) - 0.01, 0.05) * 0.8);
    }
    // the matter: its body (glass slices) only as a trace inside the strip, its impact a trace
    sk_landing(s, p, S, u, ui, ui - 0.1, 0.8 * S, 0.12);
    s.gW *= 0.3; s.pReg = 0.0;                                           // (its fragments read as outlined triangles)
    sk_pressure(pre, p, S, u, ui, 0.3, seed);
}

// ------------------------------------------------------------------------------------------------ tier
// (fix round, CATALOGUE_REVIEW 4.1 weapon 4: tier 0 and tier max read the same at 1x.) A high-tier blow is larger
// (S grows with tier^2 in the frag), hotter (energy) and adds a SECOND element: a heavy ground wave of the matter's dust /
// spray rolling out from under the defender (thick, noise-broken, under a dark lip; never a thin ring) and a longer fan
// of fragments.
void sk_tierWave(inout QmPaint pre, float2 p, float S, float u, float ui, float tier, float seed)
{
    float k = smoothstep(0.55, 0.95, tier) * step(ui, u) * (1.0 - qm_win(u, ui + 0.18, ui + 0.42));
    [branch] if (k <= 0.0) return;
    float x = q_easeOut(qm_win(u, ui, ui + 0.3));
    float2 g = (p - float2(0.0, 0.38 * S)) * float2(1.0, 2.3);
    float r = length(g), a = atan2(g.y, g.x);
    float R = S * (0.45 + 1.05 * x);
    float n = q_noise(float2(a * 2.2 + seed, 0.3 + x * 2.0));
    float band = qm_soft(abs(r - R) - 0.13 * S * (0.6 + n), 0.08 * S) * smoothstep(0.38, 0.55, n);
    qm_shadeMap(pre, k * band * 0.4 * (1.0 - x), float3(0.05, 0.04, 0.05));
    qm_over(pre, cx_col(lerp(0.45, 0.8, n)), k * band * 0.75 * (1.0 - 0.6 * x));
    qm_emit(pre, cx_col(0.85), k * band * 0.25 * (1.0 - x));
}

// ------------------------------------------------------------------------------------------------ 7 time gnomon
// a dial appears round the defender; the gnomon (a clock hand) sweeps across in stepped strokes leaving discrete
// echoes, stops dead on the contact (time holds), then the echoes vanish one by one (dial trimmed to 70 % for a hit)
void sk_gnomon(inout CxSlots s, inout QmPaint pre, inout QmPaint post, float2 p, float2 dir, float S, float u, float ui,
               float seed, int m, int v)
{
    float r = length(p);
    float Rg = 0.92 * S;
    float a0 = atan2(-dir.y, -dir.x) - 1.3;
    float sweep = 2.6;
    // stepped sweep (8 Hz feel at the event's speed): 5 discrete positions, then the hand holds
    float prog = qm_win(u, 0.12, ui);
    float steps = 5.0;
    float ps = Q_CALM > 0.5 ? prog : floor(prog * steps + 1e-3) / steps;
    float dial = qm_win(u, 0.0, 0.12) * (1.0 - qm_win(u, 0.75, 0.97));
    // the dial: ticks and a broken ring under the matter (ground ornament of time)
    float dT = qm_ticks(p * float2(1.0, 1.25), Rg * 0.92, 12.0, 0.07 * S, 0.018 * S, -a0);
    qm_underStroke(pre, dT, 0.02 * S, 0.45 * dial, float3(0.06, 0.05, 0.04));
    qm_over(pre, cx_col(0.7), dial * qm_fill(dT) * 0.9);
    float dR = qm_dashRing(p * float2(1.0, 1.25), Rg * 1.02, 0.012 * S, 24.0, 0.55, 0.0);
    qm_over(pre, cx_col(0.5), dial * qm_fill(dR) * 0.6);
    [loop] for (int e = 0; e < 4; e++)
    {
        // e = 0 the hand, 1..3 its echoes one step behind each
        float pe = ps - e / steps;
        if (pe < -1e-3) break;
        float ang = a0 + sweep * pe;
        float2 hd = float2(cos(ang), sin(ang));
        float2 lq = cx_loc(p, hd);
        float dHand = min(qm_sdTriangle(lq, 0.1 * S, Rg * 1.05), length(lq + float2(0.18 * S, 0.0)) - 0.11 * S);
        float vanish = qm_win(u, 0.45 + 0.08 * (3 - e), 0.55 + 0.08 * (3 - e));
        float ka = (e == 0 ? 1.0 : 0.55 - 0.13 * e) * step(0.12, u) * (1.0 - vanish) * (1.0 - qm_win(u, 0.8, 0.97));
        [branch] if (e == 0) cx_blade(post, dHand, 0.08 * S, ka, 0.35, 1.0);
        else { qm_over(pre, cx_col(0.62), ka * qm_fill(dHand) * 0.7); qm_emit(pre, cx_col(0.85), ka * 0.3 * q_strokeA(dHand, 0.6 * q_px())); }
    }
    // the swept sector fills with the matter (sand, stilled motes) while time holds
    float ang = atan2(p.y, p.x) - a0;
    ang = ang - 6.2832 * floor(ang / 6.2832);
    float sector = step(ang, sweep * ps) * qm_soft(r - Rg, 0.15);
    s.bP = p; s.bDir = float2(0.0, -1.0); s.bDens = sector * 0.8 * qm_win(u, 0.14, ui) * (1.0 - qm_win(u, 0.7, 0.95)); s.bScale = 0.65 * S; s.bAge = u; s.bW = 0.7;
    sk_landing(s, p, S, u, ui, ui - 0.1, 0.8 * S, 0.85);
    sk_pressure(pre, p, S, u, ui, 0.3, seed);
}

// ------------------------------------------------------------------------------------------------ killed
// (fix round, CATALOGUE_REVIEW 4.1 weapon 5: the killed accent read almost as the packet.) A death beat: one beat after
// the blow the defender's silhouette area COLLAPSES (the map is squashed down towards its feet: a warp, off in reduced
// motion), a dark burn eats it from the feet up through a ragged noise front, and large flakes of the matter with hot
// rims break off the front and drift up and away; a wide stain of the matter's dark tone stays on the ground.
void sk_killWarp(inout float2 warp, float2 p, float S, float u, float ui)
{
    float k = q_easeIn(qm_win(u, ui + 0.08, 0.62));
    float2 cellH = float2(0.5, 0.55 * q_cellAspect());
    float inside = qm_soft(length(p / cellH) - 1.0, 0.25);
    // sampling from higher up: the image above the feet slides down and compresses into the ground
    warp += float2(0.0, -0.45 * k * saturate((cellH.y - p.y) / (2.0 * cellH.y))) * inside * S;
}
void sk_killed(inout QmPaint post, float2 p, float S, float u, float ui, float seed, int m, int v)
{
    float k = qm_win(u, ui + 0.06, 0.95);
    [branch] if (k <= 0.0) return;
    float2 cellH = float2(0.5, 0.55 * q_cellAspect());
    // the burn front rises from the feet (y = +cellH.y) to above the head, ragged
    float yb = cellH.y - 2.3 * cellH.y * q_easeInOut(qm_win(u, ui + 0.03, 0.6));
    float nz = q_noise(p * 7.0 + seed) - 0.5;
    float body = qm_soft(length(p / cellH) - 1.0, 0.2);
    float burnt = body * smoothstep(-0.05, 0.05, p.y - yb + 0.18 * nz);
    // a charred silhouette OVER the matter (the death must read through the matter's own impact)
    qm_over(post, lerp(cx_col(0.03), float3(0.03, 0.02, 0.03), 0.5), burnt * 0.85 * (1.0 - qm_win(u, 0.85, 1.0)));
    // the burning edge of the front: the matter's hot tone, 1-2 px
    float edge = body * q_strokeA(p.y - yb + 0.18 * nz, 1.0 * q_px()) * (1.0 - qm_win(u, 0.7, 0.8));
    qm_emit(post, cx_col(0.85), edge * 0.9);
    // flakes breaking off the front and drifting up and away (larger, fewer, hot-rimmed), from the whole silhouette
    float2 fp = p + float2(0.25 * S * sin(p.y * 3.0 + seed), 1.1 * S * k * k);
    float2 fg = fp / (0.2 * S);
    float2 id = floor(fg);
    float h = q_hash(id + seed);
    float2 f = frac(fg) - 0.5;
    float born = step(h * 0.6 + 0.1, k);
    float fin = qm_soft(length((fp - float2(0.0, 0.0)) / (cellH * 1.25)) - 1.0, 0.2);
    float d = q_sdBox(q_rot(f, h * 3.0 + k * 4.0 * (1.0 - Q_CALM)), 0.3 * (1.0 - 0.45 * k)) * 0.2 * S;
    float a = fin * born * step(h, 0.75) * (1.0 - qm_win(k, 0.55 + 0.4 * h, 1.0));
    qm_underStroke(post, d, 0.01, 0.4 * a, float3(0.03, 0.02, 0.03));
    qm_over(post, cx_col(0.08 + 0.25 * h), qm_fill(d) * a);
    qm_emit(post, cx_col(0.85), q_strokeA(d, 0.5 * q_px()) * a * 0.8);
    // the stain: wide, ragged, the matter's darkest tone
    float2 sq = (p - float2(0.0, 0.42 * S)) * float2(1.0, 2.4);
    float stain = qm_soft(length(sq) - 0.62 * S * (1.0 + 0.3 * (q_noise(float2(atan2(sq.y, sq.x) * 1.5, seed)) - 0.5)), 0.12);
    qm_shadeMap(post, stain * qm_win(u, ui + 0.1, 0.5) * 0.65, lerp(cx_col(0.0), float3(0.05, 0.04, 0.05), 0.5));
}
#endif
