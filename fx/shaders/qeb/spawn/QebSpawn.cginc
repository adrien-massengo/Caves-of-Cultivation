// QebSpawn helpers, v0.5.3 (original work of this project; owner: ultimate family artist, who also owns the summons).
// The kinds of research/v052/effect_catalog.json spawn_kinds (CelestialFxTable.xml Spawn ids, _QG.x) as a table of
// HOW the summon arrives / leaves; WHAT it is made of comes from the recipe (_QR: SpM1 matter, SpM2, SpMo motion).
#ifndef QEB_SPAWN_LIB_INCLUDED
#define QEB_SPAWN_LIB_INCLUDED

// arrival class: 0 rise (grows / erupts out of the ground), 1 descend (condenses above and lowers), 2 inward (collapses
// to the cell), 3 spread (spreads over the floor). x = class, y = body height (iso, above the feet), z = body half-width,
// w = flags: 1 rift slit, 2 storm cloud, 3 never a slit (fix round: the kind's own arrival wins over a rift matter)
static const float4 SP_KIND[18] = {
    float4(0, 1.25, 0.48, 0),   //  0 drone          swarm buds out of the knot
    float4(0, 1.45, 0.42, 1),   //  1 shade          a shade rises from the floor through a rift
    float4(3, 1.10, 0.62, 3),   //  2 haunt-anchor   a grudge radiates from a knot (fix round: no slit, a knot + rays)
    float4(0, 1.35, 0.40, 1),   //  3 time-echo      an afterimage steps out of a rift
    float4(0, 2.10, 0.52, 0),   //  4 plant (round 2: larger, the wilt must read)          a sprout grows from the ground
    float4(0, 1.90, 0.50, 0),   //  5 shade-tree     a sheltering tree grows
    float4(0, 0.95, 0.42, 0),   //  6 ball-lightning crackles into being
    float4(2, 0.60, 0.70, 0),   //  7 sinkhole       the ground caves inward
    float4(1, 1.30, 0.55, 2),   //  8 stormcloud     a cloud gathers and lowers overhead
    float4(0, 0.95, 0.46, 0),   //  9 spring         a spring wells up
    float4(3, 0.55, 0.95, 0),   // 10 floodwater     floodwater spreads (fix round: a travelling front, wider)
    float4(0, 1.70, 0.40, 0),   // 11 spire          a stone spire rises
    float4(3, 0.80, 0.70, 0),   // 12 darkness       ink spreads over the cell
    float4(2, 1.30, 0.50, 1),   // 13 fold-gate      a gate folds open
    float4(3, 1.10, 0.60, 0),   // 14 forcefield     a kinetic barrier rings out
    float4(3, 1.10, 0.55, 3),   // 15 stasisfield    time freezes the cell (fix round: no slit, frozen motes in a shell)
    float4(1, 1.80, 0.38, 0),   // 16 light          a shaft of light descends
    float4(0, 0.55, 0.50, 0)    // 17 hoofprint      a kindled hoofprint is stamped
};
// matters that arrive through a slit in the world (soul, void, space, time, shadow, mind)
float sp_riftMatter(int m) { return (m == QM_SOUL || m == QM_VOID || m == QM_SPACE || m == QM_TIME || m == QM_SHADOW || m == QM_MIND) ? 1.0 : 0.0; }
// matters whose remains fall when a summon dissolves (leaves, grit, drops, shards); the others rise or drift up
float sp_falls(int m) { return (m == QM_NATURE || m == QM_EARTH || m == QM_WATER || m == QM_ICE || m == QM_BONE || m == QM_GOLD || m == QM_CRYSTAL || m == QM_GEL || m == QM_ACID || m == QM_POISON || m == QM_GRAVITY || m == QM_MAW) ? 1.0 : 0.0; }
// the kinds that GROW into shape (a sprout, a tree, a spire, a spring); the others are revealed by erosion
float sp_grows(int k) { return (k == 4 || k == 5 || k == 9 || k == 11 || k == 17) ? 1.0 : 0.0; }

// leaf / petal: a pointed vesica from a (base) along direction dir, length L, half-width w (signed distance, < 0 inside)
float sp_leaf(float2 p, float2 a, float2 dir, float L, float w)
{
    float2 q = p - a;
    float x = dot(q, dir), y = dot(q, float2(-dir.y, dir.x));
    float h = saturate(x / max(L, 1e-3));
    float hw = w * sin(3.14159 * h) * (1.0 - 0.25 * h) + 1e-3;
    return max(abs(y) - hw, max(-x, x - L)) * 0.8;
}
// The kind's silhouette (iso, origin at the feet, y down so up is negative). grow 0..1 (growers), H height, W half-width,
// sway lateral bend (wind, wilting). Returns the signed distance (< 0 inside); hTop = the top of the shape (iso, < 0).
float sp_shape(int k, float2 p, float H, float W, float grow, float sway, float sd, out float hTop)
{
    float d = 1e3;
    hTop = -H;
    float yn = saturate(-p.y / max(H, 1e-3));
    if (k == 4 || k == 5)
    {
        // a stalk (or trunk) that bends, leaves that unfurl one after the other, a bud (or canopy) on top
        float Hs = H * max(grow, 0.02);
        hTop = -Hs;
        float yt = saturate(-p.y / Hs);
        float bend = sway * yt * yt * Hs;
        float tw = (k == 5 ? 0.30 : 0.13) * W * (1.0 - 0.55 * yt) + 0.03;
        d = max(abs(p.x - bend) - tw, max(p.y, -p.y - Hs));
        if (k == 4)
        {
            [unroll] for (int i = 0; i < 4; i++)
            {
                float hy = (0.30 + 0.19 * i), sd = (i % 2 == 0) ? 1.0 : -1.0;
                float lg = saturate(grow * 4.0 - 1.0 - i * 0.7);               // each leaf unfurls after the stalk passes it
                float2 a = float2(sway * hy * hy * Hs, -hy * Hs);
                float2 dir = normalize(float2(sd * 0.85, -0.55 - 0.25 * i * 0.3));
                d = min(d, sp_leaf(p, a, dir, W * (1.35 - 0.2 * i) * lg, W * 0.42 * lg));
            }
            float2 tip = float2(sway * Hs, -Hs);
            d = qm_smin(d, length((p - tip) * float2(1.0, 0.8)) - W * 0.22 * saturate(grow * 2.0 - 1.0), 0.06);
        }
        else
        {
            float cg = saturate(grow * 1.6 - 0.45);
            float2 top = float2(sway * Hs, -Hs);
            float can = length(p - top - float2(0.0, 0.10)) - W * 1.05 * cg;
            can = qm_smin(can, length(p - top - float2(-W * 0.85, 0.35)) - W * 0.75 * cg, 0.2);
            can = qm_smin(can, length(p - top - float2(W * 0.85, 0.35)) - W * 0.75 * cg, 0.2);
            d = min(d, can);
            hTop = -Hs - W * 1.05 * cg;
        }
    }
    else if (k == 11)
    {
        // a stone spire: a faceted spike, wide at the floor
        float Hs = H * max(grow, 0.02); hTop = -Hs;
        float yt = saturate(-p.y / Hs);
        d = max(abs(p.x - sway * yt * 0.2) - W * (1.0 - yt) * (0.9 + 0.12 * step(0.5, frac(yt * 3.0))), max(p.y, -p.y - Hs));
    }
    else if (k == 9)
    {
        // a spring: a column wells up and opens into a crown
        float Hs = H * max(grow, 0.02); hTop = -Hs;
        float col = max(abs(p.x) - W * 0.22, max(p.y, -p.y - Hs * 0.85));
        float crown = length((p - float2(0.0, -Hs * 0.85)) * float2(0.8, 1.4)) - W * 0.6 * saturate(grow * 2.0 - 0.6);
        d = qm_smin(col, crown, 0.12);
        d = min(d, length((p - float2(0.0, 0.08)) * float2(0.7, 1.6)) - W * 1.2 * grow);
    }
    else if (k == 17)
    {
        // a cloven hoofprint pressed into the floor
        float2 q = p - float2(0.0, -0.05);
        float g2 = max(grow, 0.02);
        float l1 = length((q - float2(-0.15, 0.0)) * float2(1.6, 1.0)) - 0.26 * g2;
        float l2 = length((q - float2(0.15, 0.0)) * float2(1.6, 1.0)) - 0.26 * g2;
        d = max(min(l1, l2), -(abs(q.x) - 0.03));
        hTop = -0.4;
    }
    else if (k == 0 || k == 6)
    {
        // a floating orb (a drone's knot, a ball of lightning)
        float2 c = float2(sway * 0.3, -H * 0.62);
        d = length(p - c) - W * 0.72 * (k == 0 ? max(grow, 0.05) : 1.0);
        hTop = c.y - W * 0.72;
    }
    else if (k == 1 || k == 3)
    {
        // a hooded figure: a tapering body, a head, a frayed hem
        float yt = saturate(-p.y / (H * 0.7));
        float body = max(abs(p.x - sway * yt * yt * 0.3) - W * (1.0 - 0.45 * yt), max(p.y - 0.05, -p.y - H * 0.7));
        float head = length(p - float2(sway * 0.3, -H * 0.82)) - W * 0.48;
        d = qm_smin(body, head, 0.1);
        hTop = -H * 0.82 - W * 0.48;
    }
    else if (k == 13)
    {
        // a fold-gate: a tall vesica standing on the cell
        d = sp_leaf(float2(p.x, p.y), float2(0.0, 0.05), float2(0.0, -1.0), H, W * 0.75);
    }
    else if (k == 7)
    {
        // a sinkhole: a pit in the floor
        d = length(p * float2(1.0, 1.8)) - W * 1.25 * max(grow, 0.02);
        hTop = -0.3;
    }
    else if (k == 16)
    {
        // a shaft of light from above onto the cell, and its pool
        d = max(abs(p.x) - W * (0.55 + 0.45 * yn), max(p.y - 0.05, -p.y - H * 1.6));
        d = min(d, length(p * float2(1.0, 1.9)) - W * 1.4);
        hTop = -H * 1.6;
    }
    else if (k == 8)
    {
        // a stormcloud's rain curtain (the cloud itself is ut_cloud)
        d = max(abs(p.x) - W * 1.2, max(p.y - 0.05, -p.y - H));
    }
    else if (k == 2)
    {
        // fix round: a haunt-anchor is a KNOT at the feet with a grudge radiating from it over the floor: seven wavering
        // rays (foreshortened), tapering, their length growing with the field
        float2 pf = p * float2(1.0, 1.7);
        float rr = length(pf), R = W * 1.9 * max(grow, 0.02);
        float a = atan2(pf.y, pf.x) + sd;
        float sec = 7.0 / Q_TAU;
        float ai = floor(a * sec + 0.5);
        float da = (a * sec - ai) / sec;                                           // angle off the nearest ray (radians)
        float wav = 0.10 * sin(rr * 6.0 - sway * 9.0 + ai * 1.7);
        float len = R * (0.6 + 0.4 * frac(sin(ai * 12.9898 + sd) * 43758.5));
        float ray = max(abs((da + wav) * rr) - 0.07 * (1.0 - 0.7 * saturate(rr / max(len, 1e-3))), rr - len);
        d = min(length(pf) - 0.30 * saturate(grow * 3.0), ray);
        hTop = -0.4;
    }
    else if (k == 10)
    {
        // fix round: floodwater comes in as a TRAVELLING FRONT across the floor from one side (a wavering crest), not a
        // ring; the sheet behind it, the floor ellipse its bound
        float2 wd = normalize(float2(frac(sd * 0.173) < 0.5 ? -1.0 : 1.0, 0.45));
        float R = W * 2.0;
        float along = dot(p * float2(1.0, 1.7), wd);
        float perp = dot(p * float2(1.0, 1.7), float2(-wd.y, wd.x));
        float xf = lerp(-R * 1.05, R * 1.05, saturate(grow)) + 0.12 * sin(perp * 7.0 + sway * 11.0);
        d = max(length(p * float2(1.0, 1.7)) - R, along - xf);
        hTop = -0.4;
    }
    else
    {
        // spreading fields (darkness, forcefield, stasisfield): a disc over the floor, the barriers add a dome
        float R = W * 1.7 * max(grow, 0.02);
        d = length(p * float2(1.0, 1.7)) - R;
        hTop = -0.4;
        if (k == 14 || k == 15)
        {
            // catalogue round: a barrier is a SHELL (dome + its floor ring), never a filled hemisphere: the creature
            // and the map read through it
            float Rd = H * 0.85 * max(grow, 0.02);
            float dome = abs(length(p - float2(0.0, 0.1)) - Rd) - 0.05;
            float ring = abs(length((p - float2(0.0, 0.1)) * float2(1.0, 2.4)) - Rd) - 0.045;
            d = min(max(dome, p.y - 0.15), ring);
            hTop = -H * 0.85;
        }
    }
    return d;
}
#endif
