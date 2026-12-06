// QEB v0.5.3 matter group A: fire ice water wind earth lightning nature poison acid force crystal gel (original work of
// this project, group-A matter artist). Included by QebMatter.cginc after QebFx.cginc and QebLook.cginc.
// Art targets: docs/v053_elemental_animation/ART_DIRECTION.md sheets 1-6, 12, 13, 17, 20, 24, 25; contract
// ART_TECH_CONTRACT.md; what was built, measured and why: docs/v053_elemental_animation/MATTER_A.md.
//
// Conventions of every component (QmCtx, QebMatter.cginc):
//   c.p iso position relative to the component origin (1 = one cell width, y DOWN the screen); c.dir flow / travel
//   direction ((0,-1) = up). Local frame qa_up(c): x across the flow, y along it ("up" for rising matter).
//   c.t smooth seconds (drift is slowed 4x in reduced motion), c.ts 12 Hz stepped seconds for shape seeds (frozen in
//   reduced motion), c.age 0..1 for colour by age and dissipation, c.scale the characteristic size in cells.
//   w: weight. w >= 1 draws the matter as matter1; 0 < w < 1 draws its SECONDARY rendition (contract 2.5): the matter
//   clings to the edge band of the shape (dens 0..0.6) and to the rim, sparser, so that matter1 stays readable.
//   body: dens 0..1 with a soft edge of ~0.3-0.6 cells; flames, licks, spikes and lobes live in that band.
//   rim: the border's outward normal is taken as normalize(c.p): put the origin at the area's centre.
// Paint order inside each component is back to front (occlusion, body, emission); widths floored at 1.5 px (qm_w).
#ifndef QEB_MATTER_A_INCLUDED
#define QEB_MATTER_A_INCLUDED

// ------------------------------------------------------------------------------------------------ ramps
// 12 matters x 8 variants x 4 stops (shadow, body, bright, core); data of ART_DIRECTION.md (scripts/v053/ramps.py).
// Order: fire ice water wind earth lightning nature poison acid force crystal gel.
static const float3 QA_RAMP[384] = {
    float3(0.290, 0.110, 0.102), float3(0.698, 0.235, 0.118), float3(0.953, 0.576, 0.263), float3(0.992, 0.890, 0.627),  // fire 0 natural
    float3(0.329, 0.220, 0.106), float3(0.651, 0.427, 0.173), float3(0.910, 0.698, 0.290), float3(0.988, 0.941, 0.627),  // fire 1 golden
    float3(0.416, 0.165, 0.063), float3(0.878, 0.439, 0.165), float3(0.984, 0.769, 0.341), float3(1.000, 0.953, 0.784),  // fire 2 intense
    float3(0.063, 0.141, 0.353), float3(0.118, 0.322, 0.784), float3(0.247, 0.557, 0.949), float3(0.659, 0.847, 1.000),  // fire 3 azure (round 1: more saturated)
    float3(0.071, 0.016, 0.024), float3(0.494, 0.063, 0.094), float3(0.816, 0.157, 0.165), float3(0.941, 0.478, 0.267),  // fire 4 demonic
    float3(0.420, 0.200, 0.230), float3(0.900, 0.700, 0.360), float3(0.980, 0.860, 0.520), float3(1.000, 0.960, 0.780),  // fire 5 holy (round 2: gold-ivory body, rose shadow)
    float3(0.035, 0.160, 0.070), float3(0.100, 0.520, 0.200), float3(0.290, 0.800, 0.330), float3(0.700, 0.960, 0.560),  // fire 6 jade (round 2: 135 deg green ghost-fire, off the map teal; 2c: deeper bright / core, less mint)
    float3(0.078, 0.031, 0.122), float3(0.353, 0.122, 0.561), float3(0.643, 0.302, 0.878), float3(0.902, 0.722, 1.000),  // fire 7 abyssal
    float3(0.133, 0.208, 0.494), float3(0.235, 0.541, 0.847), float3(0.525, 0.863, 0.965), float3(0.839, 0.965, 0.988),  // ice 0 natural
    float3(0.141, 0.200, 0.416), float3(0.300, 0.480, 0.780), float3(0.949, 0.824, 0.478), float3(0.992, 0.949, 0.769),  // ice 1 golden (round 2: body 215 deg)
    float3(0.102, 0.250, 0.560), float3(0.160, 0.520, 0.930), float3(0.460, 0.820, 1.000), float3(0.847, 0.960, 1.000),  // ice 2 intense (round 2: 210 deg)
    float3(0.055, 0.110, 0.322), float3(0.141, 0.275, 0.659), float3(0.353, 0.557, 0.902), float3(0.737, 0.839, 0.984),  // ice 3 azure
    float3(0.102, 0.020, 0.031), float3(0.416, 0.063, 0.125), float3(0.784, 0.220, 0.290), float3(0.957, 0.690, 0.706),  // ice 4 demonic
    float3(0.180, 0.240, 0.420), float3(0.420, 0.600, 0.860), float3(0.941, 0.847, 0.565), float3(1.000, 0.957, 0.839),  // ice 5 holy (round 2: a deeper 215 deg body, opaque over teal)
    float3(0.040, 0.210, 0.140), float3(0.150, 0.540, 0.360), float3(0.480, 0.860, 0.660), float3(0.820, 0.980, 0.900),  // ice 6 jade (round 2: 150 deg, off the map teal)
    float3(0.071, 0.047, 0.180), float3(0.227, 0.165, 0.541), float3(0.541, 0.478, 0.902), float3(0.847, 0.816, 1.000),  // ice 7 abyssal
    float3(0.051, 0.247, 0.369), float3(0.122, 0.498, 0.651), float3(0.345, 0.831, 0.918), float3(0.784, 0.973, 0.980),  // water 0 natural
    float3(0.243, 0.165, 0.055), float3(0.635, 0.439, 0.118), float3(0.910, 0.706, 0.314), float3(0.984, 0.902, 0.659),  // water 1 golden
    float3(0.031, 0.192, 0.451), float3(0.040, 0.500, 0.900), float3(0.300, 0.800, 1.000), float3(0.780, 0.950, 1.000),  // water 2 intense (round 1: 205 deg, off the map teal)
    float3(0.031, 0.102, 0.275), float3(0.086, 0.243, 0.549), float3(0.235, 0.478, 0.816), float3(0.659, 0.804, 0.961),  // water 3 azure
    float3(0.047, 0.012, 0.024), float3(0.290, 0.039, 0.078), float3(0.604, 0.102, 0.157), float3(0.878, 0.439, 0.353),  // water 4 demonic
    float3(0.110, 0.180, 0.300), float3(0.300, 0.550, 0.800), float3(0.886, 0.784, 0.416), float3(0.984, 0.941, 0.753),  // water 5 holy (round 1: blue 210 body, gold glints)
    float3(0.031, 0.188, 0.118), float3(0.100, 0.502, 0.322), float3(0.345, 0.831, 0.588), float3(0.784, 0.965, 0.871),  // water 6 jade (round 1: 153 deg, off the map teal)
    float3(0.039, 0.039, 0.165), float3(0.165, 0.165, 0.478), float3(0.353, 0.353, 0.816), float3(0.722, 0.722, 0.973),  // water 7 abyssal
    float3(0.478, 0.416, 0.282), float3(0.290, 0.640, 0.480), float3(0.560, 0.890, 0.700), float3(0.878, 0.973, 0.941),  // wind 0 natural (round 2: a deeper jade body stop, less pale mint) (round 1: brighter, more saturated bright stop; warmer dust)
    float3(0.416, 0.329, 0.188), float3(0.784, 0.635, 0.314), float3(0.925, 0.839, 0.565), float3(0.980, 0.941, 0.784),  // wind 1 golden
    float3(0.140, 0.220, 0.380), float3(0.180, 0.520, 0.820), float3(0.480, 0.800, 1.000), float3(0.831, 0.940, 0.990),  // wind 2 intense (round 2: 207 deg, off the map teal)
    float3(0.165, 0.227, 0.353), float3(0.353, 0.541, 0.816), float3(0.565, 0.722, 0.941), float3(0.863, 0.918, 0.973),  // wind 3 azure
    float3(0.102, 0.039, 0.039), float3(0.620, 0.130, 0.110), float3(0.860, 0.330, 0.240), float3(0.960, 0.660, 0.520),  // wind 4 demonic (round 4: a hotter body stop, 0.416,0.125,0.141 -> 0.62,0.13,0.11: a translucent gust over the teal floor kept the floor's hue)
    float3(0.243, 0.290, 0.227), float3(0.549, 0.753, 0.627), float3(0.941, 0.863, 0.627), float3(1.000, 0.957, 0.847),  // wind 5 holy
    float3(0.118, 0.290, 0.227), float3(0.298, 0.690, 0.541), float3(0.525, 0.886, 0.706), float3(0.847, 0.973, 0.910),  // wind 6 jade
    float3(0.102, 0.078, 0.188), float3(0.290, 0.227, 0.541), float3(0.541, 0.478, 0.816), float3(0.816, 0.784, 0.957),  // wind 7 abyssal
    float3(0.184, 0.141, 0.110), float3(0.420, 0.322, 0.252), float3(0.639, 0.531, 0.402), float3(0.839, 0.757, 0.610),  // earth 0 natural (round 1: grey-brown stone, S 0.40 / 0.40 / 0.37 / 0.27)
    float3(0.227, 0.165, 0.078), float3(0.541, 0.400, 0.188), float3(0.784, 0.627, 0.314), float3(0.925, 0.816, 0.541),  // earth 1 golden
    float3(0.165, 0.102, 0.078), float3(0.416, 0.227, 0.165), float3(0.878, 0.416, 0.165), float3(0.984, 0.753, 0.439),  // earth 2 intense
    float3(0.118, 0.141, 0.188), float3(0.243, 0.306, 0.392), float3(0.373, 0.502, 0.643), float3(0.659, 0.737, 0.800),  // earth 3 azure
    float3(0.047, 0.031, 0.031), float3(0.165, 0.102, 0.102), float3(0.541, 0.102, 0.102), float3(0.910, 0.314, 0.165),  // earth 4 demonic
    float3(0.243, 0.204, 0.157), float3(0.604, 0.525, 0.439), float3(0.910, 0.753, 0.376), float3(0.973, 0.925, 0.769),  // earth 5 holy
    float3(0.063, 0.165, 0.133), float3(0.180, 0.416, 0.322), float3(0.353, 0.659, 0.533), float3(0.659, 0.863, 0.769),  // earth 6 jade
    float3(0.078, 0.055, 0.118), float3(0.227, 0.165, 0.290), float3(0.416, 0.290, 0.541), float3(0.690, 0.565, 0.816),  // earth 7 abyssal
    float3(0.145, 0.227, 0.431), float3(0.361, 0.525, 0.925), float3(0.580, 0.769, 1.000), float3(0.957, 0.976, 1.000),  // lightning 0 natural
    float3(0.290, 0.204, 0.063), float3(0.784, 0.604, 0.165), float3(1.000, 0.847, 0.376), float3(1.000, 0.973, 0.863),  // lightning 1 golden
    float3(0.165, 0.165, 0.478), float3(0.478, 0.478, 1.000), float3(0.627, 0.659, 1.000), float3(0.973, 0.980, 1.000),  // lightning 2 intense
    float3(0.055, 0.200, 0.353), float3(0.160, 0.520, 0.860), float3(0.500, 0.800, 1.000), float3(0.941, 0.988, 1.000),  // lightning 3 azure (round 3: off the map teal)
    float3(0.102, 0.016, 0.031), float3(0.627, 0.078, 0.165), float3(1.000, 0.290, 0.353), float3(1.000, 0.878, 0.894),  // lightning 4 demonic
    float3(0.353, 0.267, 0.094), float3(0.878, 0.690, 0.251), float3(1.000, 0.941, 0.627), float3(1.000, 0.984, 0.910),  // lightning 5 holy
    float3(0.040, 0.220, 0.120), float3(0.110, 0.690, 0.360), float3(0.500, 0.940, 0.620), float3(0.910, 1.000, 0.957),  // lightning 6 jade (round 3: off the map teal)
    float3(0.118, 0.039, 0.227), float3(0.478, 0.165, 0.847), float3(0.769, 0.478, 1.000), float3(0.957, 0.894, 1.000),  // lightning 7 abyssal
    float3(0.114, 0.212, 0.133), float3(0.298, 0.478, 0.180), float3(0.549, 0.761, 0.235), float3(0.902, 0.957, 0.659),  // nature 0 natural
    float3(0.227, 0.141, 0.063), float3(0.604, 0.416, 0.118), float3(0.878, 0.659, 0.227), float3(0.973, 0.878, 0.541),  // nature 1 golden
    float3(0.063, 0.188, 0.102), float3(0.227, 0.604, 0.165), float3(0.604, 0.878, 0.251), float3(0.941, 1.000, 0.690),  // nature 2 intense
    float3(0.055, 0.165, 0.180), float3(0.165, 0.416, 0.416), float3(0.353, 0.690, 0.627), float3(0.784, 0.941, 0.878),  // nature 3 azure
    float3(0.078, 0.031, 0.031), float3(0.227, 0.102, 0.063), float3(0.478, 0.165, 0.102), float3(0.816, 0.314, 0.227),  // nature 4 demonic
    float3(0.165, 0.227, 0.118), float3(0.416, 0.604, 0.290), float3(0.784, 0.847, 0.565), float3(0.984, 0.957, 0.816),  // nature 5 holy
    float3(0.039, 0.165, 0.102), float3(0.165, 0.478, 0.290), float3(0.353, 0.753, 0.502), float3(0.816, 0.957, 0.847),  // nature 6 jade
    float3(0.071, 0.039, 0.118), float3(0.227, 0.165, 0.353), float3(0.416, 0.290, 0.627), float3(0.816, 0.690, 0.941),  // nature 7 abyssal
    float3(0.300, 0.130, 0.400), float3(0.361, 0.553, 0.161), float3(0.580, 0.800, 0.302), float3(0.800, 0.929, 0.580),  // poison 0 natural (round 1: violet low 279, chartreuse 89 / 86)
    float3(0.165, 0.141, 0.063), float3(0.416, 0.439, 0.125), float3(0.722, 0.690, 0.188), float3(0.910, 0.878, 0.502),  // poison 1 golden
    float3(0.102, 0.165, 0.063), float3(0.227, 0.541, 0.165), float3(0.478, 0.878, 0.227), float3(0.784, 0.973, 0.502),  // poison 2 intense
    float3(0.063, 0.165, 0.188), float3(0.102, 0.416, 0.416), float3(0.227, 0.722, 0.659), float3(0.627, 0.925, 0.847),  // poison 3 azure
    float3(0.078, 0.031, 0.063), float3(0.227, 0.102, 0.165), float3(0.478, 0.165, 0.227), float3(0.784, 0.416, 0.478),  // poison 4 demonic
    float3(0.165, 0.165, 0.078), float3(0.416, 0.541, 0.227), float3(0.784, 0.784, 0.376), float3(0.941, 0.925, 0.659),  // poison 5 holy
    float3(0.031, 0.149, 0.102), float3(0.102, 0.416, 0.259), float3(0.227, 0.722, 0.471), float3(0.659, 0.925, 0.753),  // poison 6 jade
    float3(0.102, 0.055, 0.165), float3(0.290, 0.165, 0.416), float3(0.541, 0.290, 0.690), float3(0.816, 0.627, 0.941),  // poison 7 abyssal
    float3(0.180, 0.227, 0.031), float3(0.549, 0.722, 0.102), float3(0.831, 0.933, 0.204), float3(0.957, 1.000, 0.612),  // acid 0 natural
    float3(0.227, 0.173, 0.031), float3(0.659, 0.541, 0.102), float3(0.910, 0.784, 0.188), float3(0.988, 0.941, 0.565),  // acid 1 golden
    float3(0.165, 0.227, 0.016), float3(0.627, 0.816, 0.063), float3(0.910, 1.000, 0.188), float3(0.973, 1.000, 0.690),  // acid 2 intense
    float3(0.039, 0.188, 0.188), float3(0.102, 0.627, 0.627), float3(0.251, 0.910, 0.816), float3(0.690, 1.000, 0.941),  // acid 3 azure
    float3(0.165, 0.039, 0.016), float3(0.627, 0.165, 0.039), float3(0.941, 0.416, 0.102), float3(1.000, 0.753, 0.439),  // acid 4 demonic
    float3(0.227, 0.204, 0.063), float3(0.627, 0.604, 0.188), float3(0.910, 0.863, 0.376), float3(0.988, 0.957, 0.690),  // acid 5 holy
    float3(0.039, 0.188, 0.094), float3(0.165, 0.627, 0.314), float3(0.416, 0.910, 0.471), float3(0.784, 1.000, 0.753),  // acid 6 jade
    float3(0.125, 0.039, 0.188), float3(0.478, 0.165, 0.627), float3(0.753, 0.314, 0.878), float3(0.941, 0.690, 1.000),  // acid 7 abyssal
    float3(0.165, 0.140, 0.215), float3(0.450, 0.400, 0.570), float3(0.690, 0.650, 0.810), float3(0.860, 0.855, 0.800),  // force 0 natural (R4 min: cool slate / grey-taupe dust, hue ~258: off earth's 25-39 deg ochre and off the map teal; core a pale warm grey, min channel 0.80 < 0.92)
    float3(0.150, 0.145, 0.160), float3(0.560, 0.490, 0.300), float3(0.830, 0.750, 0.500), float3(0.910, 0.880, 0.760),  // force 1 golden (R4 min: greyed gold dust, slate shadow)
    float3(0.170, 0.130, 0.130), float3(0.660, 0.380, 0.250), float3(0.900, 0.600, 0.410), float3(0.950, 0.840, 0.740),  // force 2 intense (R4 min: greyed hot dust, cool shadow)
    float3(0.102, 0.133, 0.188), float3(0.290, 0.376, 0.502), float3(0.541, 0.659, 0.800), float3(0.816, 0.878, 0.941),  // force 3 azure
    float3(0.086, 0.024, 0.024), float3(0.353, 0.102, 0.078), float3(0.690, 0.251, 0.165), float3(0.941, 0.565, 0.376),  // force 4 demonic
    float3(0.200, 0.190, 0.170), float3(0.600, 0.540, 0.390), float3(0.880, 0.810, 0.600), float3(0.910, 0.890, 0.800),  // force 5 holy (R4 min: greyed ivory-gold dust)
    float3(0.063, 0.141, 0.102), float3(0.227, 0.416, 0.314), float3(0.478, 0.722, 0.565), float3(0.800, 0.933, 0.847),  // force 6 jade
    float3(0.078, 0.055, 0.118), float3(0.290, 0.227, 0.416), float3(0.541, 0.463, 0.722), float3(0.847, 0.800, 0.941),  // force 7 abyssal
    float3(0.227, 0.102, 0.227), float3(0.690, 0.290, 0.541), float3(0.941, 0.588, 0.769), float3(0.992, 0.894, 0.941),  // crystal 0 natural
    float3(0.227, 0.141, 0.031), float3(0.753, 0.478, 0.102), float3(0.973, 0.753, 0.314), float3(1.000, 0.941, 0.753),  // crystal 1 golden
    float3(0.165, 0.063, 0.188), float3(0.816, 0.290, 0.627), float3(1.000, 0.627, 0.816), float3(1.000, 0.910, 0.957),  // crystal 2 intense
    float3(0.039, 0.078, 0.251), float3(0.165, 0.290, 0.753), float3(0.478, 0.627, 1.000), float3(0.863, 0.902, 1.000),  // crystal 3 azure
    float3(0.102, 0.016, 0.031), float3(0.541, 0.039, 0.141), float3(0.878, 0.188, 0.290), float3(1.000, 0.690, 0.722),  // crystal 4 demonic
    float3(0.227, 0.165, 0.094), float3(0.690, 0.541, 0.290), float3(0.957, 0.831, 0.565), float3(1.000, 0.941, 0.831),  // crystal 5 holy
    float3(0.016, 0.125, 0.102), float3(0.039, 0.541, 0.353), float3(0.290, 0.878, 0.627), float3(0.784, 1.000, 0.910),  // crystal 6 jade
    float3(0.102, 0.039, 0.188), float3(0.416, 0.165, 0.690), float3(0.690, 0.478, 0.941), float3(0.933, 0.863, 1.000),  // crystal 7 abyssal
    float3(0.040, 0.200, 0.090), float3(0.120, 0.620, 0.300), float3(0.400, 0.920, 0.560), float3(0.820, 1.000, 0.860),  // gel 0 natural (r2: emerald ~140 deg, off nature's 110-120)
    float3(0.227, 0.125, 0.031), float3(0.659, 0.376, 0.102), float3(0.941, 0.690, 0.251), float3(1.000, 0.941, 0.627),  // gel 1 golden
    float3(0.063, 0.227, 0.063), float3(0.227, 0.753, 0.165), float3(0.627, 1.000, 0.376), float3(0.941, 1.000, 0.784),  // gel 2 intense
    float3(0.039, 0.125, 0.251), float3(0.165, 0.416, 0.753), float3(0.416, 0.722, 0.941), float3(0.816, 0.941, 1.000),  // gel 3 azure
    float3(0.102, 0.016, 0.024), float3(0.416, 0.039, 0.078), float3(0.753, 0.125, 0.188), float3(1.000, 0.541, 0.541),  // gel 4 demonic
    float3(0.227, 0.204, 0.094), float3(0.659, 0.604, 0.290), float3(0.925, 0.863, 0.541), float3(1.000, 0.965, 0.816),  // gel 5 holy
    float3(0.031, 0.188, 0.165), float3(0.102, 0.541, 0.439), float3(0.353, 0.878, 0.753), float3(0.816, 1.000, 0.941),  // gel 6 jade
    float3(0.102, 0.039, 0.165), float3(0.353, 0.165, 0.541), float3(0.627, 0.376, 0.878), float3(0.941, 0.816, 1.000)     // gel 7 abyssal
};
int qa_index(int m)
{
    if (m == QM_FIRE) return 0;
    if (m == QM_ICE) return 1;
    if (m == QM_WATER) return 2;
    if (m == QM_WIND) return 3;
    if (m == QM_EARTH) return 4;
    if (m == QM_LIGHTNING) return 5;
    if (m == QM_NATURE) return 6;
    if (m == QM_POISON) return 7;
    if (m == QM_ACID) return 8;
    if (m == QM_FORCE) return 9;
    if (m == QM_CRYSTAL) return 10;
    if (m == QM_GEL) return 11;
    return -1;
}
float3 qa_stop(int mi, int v, int s) { return QA_RAMP[(mi * 8 + clamp(v, 0, 7)) * 4 + s]; }
// map-hue guard (round 1): the floor of the reference maps is teal (180 deg); a ramp colour whose hue lies within 20 deg
// of it is turned out to the nearest edge (160 / 200 deg), in proportion to its saturation, so no variant dissolves
// into the floor
float3 qa_guard(float3 c)
{
    float h = degrees(atan2(1.7320508 * (c.g - c.b), 2.0 * c.r - c.g - c.b));
    h = h < 0.0 ? h + 360.0 : h;
    float dd = h - 180.0;
    float sat = max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b));
    float rot = abs(dd) < 20.0 ? ((dd >= 0.0 ? 20.0 : -20.0) - dd) * saturate(sat * 4.0) : 0.0;
    return saturate(q_hue(c, radians(rot)));
}
// QEB-CX P3: indices (qa_index) of the matters whose ramps the guard can change by more than 0.55/255 in some variant
// (ice water lightning nature poison acid crystal gel; tools/guardcheck.py). Re-run the check when a ramp changes.
bool qa_guardOn(int mi) { return mi == 1 || mi == 2 || mi == 5 || mi == 6 || mi == 7 || mi == 8 || mi == 10 || mi == 11; }
float3 qa_ramp(int mi, int v, float x)
{
    int b = (mi * 8 + clamp(v, 0, 7)) * 4;
    float3 c = qm_ramp4(x, QA_RAMP[b], QA_RAMP[b + 1], QA_RAMP[b + 2], QA_RAMP[b + 3]);
    [flatten] if (qa_guardOn(mi)) c = qa_guard(c);
    return c;
}

// ------------------------------------------------------------------------------------------------ helpers
#define QA_LIGHT float2(-0.7071, -0.7071)          // light from the upper left (iso, y down)
float qa_n(float2 q) { return qn_fbm(q * 0.125); }  // value noise, ~1 iso-unit features
float qa_r(float2 q) { return qn_ridge(q * 0.125); } // ridged noise (cracks, veins, ferns)
float2 qa_fl(float2 q) { return qn_flow(q * 0.25); } // curl flow -1..1
float qa_sec(float w) { return step(w, 0.999); }     // 1 = secondary rendition
float qa_tm(QmCtx c) { return c.t * lerp(1.0, 0.25, Q_CALM); }   // drift time: slow in reduced motion
float2 qa_up(QmCtx c) { float2 d = normalize(c.dir + float2(1e-5, 0.0)); return float2(dot(c.p, float2(-d.y, d.x)), dot(c.p, d)); }
float2 qa_frame(float2 p, float2 dir) { float2 d = normalize(dir + float2(1e-5, 0.0)); return float2(dot(p, float2(-d.y, d.x)), dot(p, d)); }
// iso vector of a local (across, along) offset
float2 qa_world(float2 l, float2 dir) { float2 d = normalize(dir + float2(1e-5, 0.0)); return float2(-d.y, d.x) * l.x + d * l.y; }
// secondary rendition (matter2, w < 1): INTERLEAVED with matter1 in drifting-free noise patches (~1.5 iso) through the whole shape
float qa_band(float dens, float sec, float2 p) { return sec > 0.5 ? dens * smoothstep(0.5, 0.58, qa_n(p * 1.1 + 7.3)) : dens; }
// matter-owned silhouette for the filled bodies (round 2b, R1 cross-cutting 1): a slow, large swell / bite field
// (features ~2 iso, drifting with the matter's own motion) added to the density, so a column's long straight sides bulge,
// notch and pinch within the density ramp instead of tracing the family's box; amp ~1 moves the edge across the whole ramp
float qa_sil(float2 q, float seed, float2 drift, float amp)
{
    float big = qa_n(q * 0.45 + drift + seed * 0.13);
    float mid = qa_n(q * 1.2 + drift * 1.6 + 5.1);
    return ((big - 0.5) * 2.4 + (mid - 0.5) * 0.9) * amp;
}
// 1 px dark outline under a filled distance (contract 2.9)
void qa_outline(inout QmPaint P, float d, float a, float3 tint) { qm_shadeMap(P, a * q_fillA(d - 1.5 * q_px()) * (1.0 - q_fillA(d)), tint); }
// round 4 (R3 3.3, rims): broken rims. Returns 1 on the band and 0 in 3 REAL GAPS (unevenly spaced, ~24 deg each, from
// the seed), and in wm a width factor 0.25-1.15 (>= 2:1 everywhere: the band tapers into each gap and swells between)
float qa_rimGap(float ang, float seed, out float wm)
{
    float sd = frac(seed * 0.137) * Q_TAU;
    float g = cos(3.0 * ang + sd + 0.8 * sin(2.0 * ang + sd * 1.7));
    wm = lerp(0.3, 1.0, smoothstep(0.85, 0.1, g)) * (0.85 + 0.3 * qa_n(float2(ang * 3.0, sd)));
    return smoothstep(0.86, 0.76, g);
}
// nearest point of a jittered grid (Voronoi F1 with its vector) and the F2 - F1 border proxy; g in grid units
float4 qa_vor(float2 g, float seed)
{
    float2 n = floor(g), f = frac(g);
    float d1 = 8.0, d2 = 8.0; float2 v1 = 0.0; float id = 0.0;
    [unroll] for (int j = -1; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 o = float2(i, j);
        float2 r = o + 0.15 + 0.7 * q_hash2(n + o + seed) - f;
        float d = dot(r, r);
        if (d < d1) { d2 = d1; d1 = d; v1 = r; id = q_hash(n + o + seed * 1.3); }
        else if (d < d2) d2 = d;
    }
    return float4(-v1, (sqrt(d2) - sqrt(d1)) * 0.5, id);       // xy: position relative to the cell's point
}

// ================================================================================================ 1 FIRE
// Silhouette: braided strands of flame (3-5 per cluster, varying height, dark gaps between them, S-curved, tips that
// pinch off into wisps on the 12 Hz stepped clock) and teardrop tongues with hooked tips; embers; smoke caps.
// The winner of the fire bake-off (approach B "layered", MATTER_A.md section 1); round 1 ports its braided column.
float3 qa_fireCol(int v, float x, float age)
{
    if (v == QV_HOLY) x = x * 0.9 + 0.06;                                     // gold-ivory: holy fire burns lighter
    float3 c = qa_ramp(0, v, x);
    if (v == QV_AZURE) c = lerp(c, float3(0.62, 0.36, 0.86), 0.22 * (1.0 - saturate(age * 4.0)));   // blue fire, a violet hint at birth
    if (v == QV_HOLY) c = lerp(c, float3(0.91, 0.62, 0.60), 0.45 * smoothstep(0.75, 1.0, age) * step(x, 0.6));   // rose late
    return c;
}
// one tongue in its own frame (q.x across, q.y height above its base, up positive): approx. signed distance
float qaF_tongue(float2 q, float H, float W, float ph, float hk, float tt)
{
    float s = saturate(q.y / max(H, 1e-3));
    float xc = W * (0.5 * sin(ph + 4.2 * s - 8.0 * tt) * s + hk * 1.2 * s * s * s);
    float wd = W * pow(1.0 - s, 0.8) * (1.0 + 0.3 * sin(Q_PI * s));
    float d = max((abs(q.x - xc) - wd) * 0.8, q.y - H);
    float cap = length(float2(q.x, q.y * 1.2)) - W;
    return q.y < 0.0 ? cap : d;
}
// a cluster of n (<= 7) tongues on a base line of half-width BW; e = size envelope; calm = slower, straighter
float qaF_cluster(float2 q, float n, float BW, float Hm, float Wm, float t, float tt, float seed, float e, float calm,
                  out float dIn, out float dCore, out float dWisp)
{
    float dO = 1e3; dIn = 1e3; dCore = 1e3; dWisp = 1e3;
    int nI = (int)clamp(n, 0.0, 7.0);   // coordinator patch 2026-12-05: a constant-folded n made fxc report X4029 with `break`
    [loop] for (int i = 0; i < nI; i++)
    {
        float fi = i;
        float per = (0.55 + 0.3 * q_hash1(fi + seed)) * (1.0 + calm);
        float cyc = t / per + q_hash1(fi * 3.7 + seed);
        float k = floor(cyc), u = frac(cyc);
        float hh = q_hash1(k * 1.31 + fi * 7.1 + seed);
        float side = (fi - (n - 1.0) * 0.5) / max((n - 1.0) * 0.5, 1.0);
        float x0 = side * BW + (hh - 0.5) * 0.2 * BW;
        float H = Hm * (1.0 - 0.45 * side * side) * (0.75 + 0.35 * hh);
        H *= smoothstep(0.0, 0.3, u) * (1.0 - 0.45 * smoothstep(0.55, 1.0, u)) * e;
        float W = Wm * (0.8 + 0.3 * q_hash1(fi + 9.0)) * (1.0 - 0.3 * smoothstep(0.6, 1.0, u)) * saturate(e * 1.5);
        float hk = ((q_hash1(k + fi * 2.3 + seed * 1.7) - 0.5) * 2.0 - side * 0.4) * (1.0 - 0.6 * calm);
        float2 lq = q - float2(x0, 0.0);
        float nz = qa_n(float2(lq.x * 2.5 + fi * 3.3, lq.y * 1.6 - tt * 3.0)) - 0.5;
        float d = qaF_tongue(lq, H, W, fi * 1.9 + hh * 6.0, hk, tt) + nz * W * 0.45 * saturate(lq.y / max(H, 0.1));
        dO = qm_smin(dO, d, 0.12);
        dIn = min(dIn, qaF_tongue(lq - float2(0.0, -0.05), H * 0.62, W * 0.52, fi * 1.9 + hh * 6.0, hk * 0.6, tt) + nz * W * 0.3);
        dCore = min(dCore, length(float2(lq.x, (lq.y - W * 0.1) * 0.9)) - W * 0.55);
        float uw = saturate((u - 0.5) / 0.5);
        float2 wc = float2(x0 + hk * W * 0.8, Hm * (0.75 + 0.35 * hh) * (0.9 + 0.9 * uw) * e);
        float wr = W * 0.42 * (1.0 - uw) * step(0.5, u);
        dWisp = min(dWisp, qaF_tongue(q - wc + float2(0.0, wr), wr * 3.0, wr, fi, hk, tt));
    }
    return dO;
}
// BRAIDED STRANDS (port of the bake-off column): flame strands on a lattice of spacing S across q.x, rising from the
// base line q.y = 0. Each strand has its own height (Hmin..Hmax, re-drawn every life cycle), an S-curved centre line
// that twists against its neighbours (braid), a hooked tip, and in the second half of its cycle its tip PINCHES OFF
// into a wisp that rises and shrinks. Life cycles run on the stepped clock tt, so pinches land on 12 Hz steps.
// BW < 99: only strands with |x| <= BW exist and the outer ones are shorter by sf * side^2 (a cluster).
// Outputs: outer, inner, base-core, wisp and an inner dark line (ink: demonic black strokes, natural dark braid).
float qaF_strands(float2 q, float S, float Hmin, float Hmax, float BW, float sf, float tm, float tt, float seed, float calm,
                  out float dIn, out float dCore, out float dWisp, out float dInk)
{
    float dO = 1e3; dIn = 1e3; dCore = 1e3; dWisp = 1e3; dInk = 1e3;
    float k0 = floor(q.x / S + 0.5);
    [loop] for (int j = -1; j <= 1; j++)   // QEB-CX P1: was [unroll]
    {
        float k = k0 + j;
        float xk = k * S;
        float side = BW < 99.0 ? xk / max(BW, 0.01) : 0.0;
        float live = step(abs(side), 1.02);
        float h0 = q_hash1(k * 1.73 + seed);
        float per = (0.42 + 0.3 * h0) * (1.0 + 1.3 * calm);
        float cyc = tt / per + h0 * 3.1;
        float kk = floor(cyc), u = frac(cyc);
        float hh = q_hash1(kk * 1.31 + k * 7.1 + seed);
        float H = lerp(Hmin, Hmax, hh) * (1.0 - sf * side * side) * live;
        float Ht = H * (0.6 + 0.4 * smoothstep(0.0, 0.35, u));
        float pinch = step(0.56, u) * (1.0 - 0.5 * calm);
        float uw = saturate((u - 0.56) / 0.44);
        float Hm = Ht * (1.0 - 0.32 * pinch);
        float W = S * (0.42 + 0.26 * h0);
        float ph = h0 * 6.28 + k * 2.1;
        float hk = (q_hash1(kk + k * 2.3 + seed * 1.7) - 0.5) * 2.0 * (1.0 - 0.75 * calm);
        float y = q.y;
        float s = saturate(y / max(Hm, 1e-3));
        float sw = (1.0 - 0.7 * calm) * S * (0.2 + 0.95 * s) * sin(1.6 * y - 4.2 * tm + ph) * saturate(y / 0.8);
        float xc = xk + (h0 - 0.5) * 0.4 * S + sw + hk * W * 1.3 * s * s * s;
        float nz = qa_n(float2(q.x * 2.4 + k * 3.3, y * 1.5 - tt * 3.5)) - 0.5;
        float wd = W * (1.2 * exp(-3.0 * s) + 0.78 * pow(1.0 - s, 0.6));      // merged base mass, separate tongues above
        float d = max(abs(q.x - xc) - wd, y - Hm) * 0.8 + nz * W * 0.4 * s;
        d = y < 0.0 ? length(float2(q.x - xk, y * 1.6)) - W * 1.4 : d;
        d = live > 0.5 && H > 0.02 ? d : 1e3;
        dO = qm_smin(dO, d, 0.12 * S);
        float si = saturate(y / max(Hm * 0.55, 1e-3));
        float di = (abs(q.x - xc) - W * 1.05 * pow(1.0 - si, 0.8) * (0.6 + 0.4 * h0)) * 0.8 + nz * W * 0.3;
        di = y < 0.0 ? d + 0.05 : max(di, (y - Hm * 0.55) * 0.8);
        dIn = min(dIn, live > 0.5 && H > 0.02 ? di : 1e3);
        dCore = min(dCore, live > 0.5 && H > 0.02 ? length(float2(q.x - xk, (y - 0.08 * Hm) * 0.5)) - W * 0.62 : 1e3);
        float dk = max(abs(q.x - xc - W * 0.3 * sin(3.0 * y + ph - 3.0 * tm)) - 0.24 * W * (1.0 - 0.6 * s), abs(s - 0.5) - 0.38);
        dInk = min(dInk, live > 0.5 && H > 0.02 ? dk : 1e3);
        // the pinched tip: a small tongue that lifts off the strand and shrinks
        float wy = Hm + 0.08 * H + uw * 0.45 * H;
        float wr = W * 0.5 * (1.0 - uw) * pinch;
        float2 wc = float2(xk + (h0 - 0.5) * 0.25 * S + sw + hk * W * 1.5, wy);
        float dw = qaF_tongue(q - wc, max(wr * 3.2, 1e-3), max(wr, 1e-4), ph, hk, tt);
        dWisp = min(dWisp, live > 0.5 && wr > 0.003 ? dw : 1e3);
    }
    return dO;
}
// paint nested flame distances (outer body, wisps, inner bright, base core, ink) with a warm halo; sg = height fraction
void qaF_paintX(float2 q, float Hc, float dO, float dIn, float dCore, float dWisp, float dInk, int v, float a, float age, inout QmPaint P)
{
    float sg = saturate(q.y / max(Hc, 0.2));
    float aO = q_fillA(dO) * a, aW = q_fillA(dWisp) * a, aI = q_fillA(dIn) * a, aC = q_fillA(dCore) * a;
    qm_emit(P, qa_fireCol(v, 0.6, age), 0.24 * a * exp(-max(dO, 0.0) / 0.28) * (1.0 - 0.6 * sg));
    qa_outline(P, dO, 0.3 * a, float3(0.2, 0.08, 0.06));
    float rim = saturate(1.0 + dO / (2.0 * q_px()));
    float3 co = qa_fireCol(v, lerp(0.52, 0.27, pow(sg, 1.3)) - 0.12 * rim - 0.25 * age, age);
    float tip = smoothstep(0.62, 1.0, sg);
    if (v == QV_HOLY) co = lerp(co, float3(0.93, 0.47, 0.56), 0.8 * smoothstep(0.42, 0.9, sg));  // rose tips (round 2: stronger, from mid-height)
    else if (v == QV_DEMONIC) co = lerp(co, float3(0.06, 0.02, 0.02), 0.75 * tip);              // smoke-black tips
    else co = lerp(co, qa_fireCol(v, 0.04, age), 0.3 * tip);                                     // tips cool towards smoke
    qm_over(P, co, aO);
    qm_over(P, qa_fireCol(v, 0.3 - 0.2 * age, age) * (v == QV_DEMONIC ? 0.45 : 1.0), aW * 0.9);
    float3 ci = qa_fireCol(v, lerp(0.8, 0.6, sg) - 0.2 * age, age);
    qm_over(P, ci, aI); qm_emit(P, ci, 0.35 * aI);
    float3 cc = qa_fireCol(v, 0.97 - 0.3 * age, age);
    qm_over(P, cc, aC * aI); qm_emit(P, cc, 0.25 * aC * aI);
    // black inner strokes of demonic flame; a faint dark braid in the others (hand-painted fire)
    float ink = q_fillA(dInk) * aO * (1.0 - aC);
    qm_over(P, v == QV_DEMONIC ? float3(0.03, 0.008, 0.01) : qa_fireCol(v, 0.12, age), ink * (v == QV_DEMONIC ? 0.92 : 0.35));
}
void qaF_paint(float2 q, float Hc, float dO, float dIn, float dCore, float dWisp, int v, float a, float age, inout QmPaint P)
{
    qaF_paintX(q, Hc, dO, dIn, dCore, dWisp, 1e3, v, a, age, P);
}
// embers rising in the local frame (q.x across, q.y up) inside |x| < hw, 0 < y < top; 1.5-2.5 px dashes, spiralling
void qaF_embers(float2 q, float t, float hw, float top, float dens, float seed, int v, float amt, inout QmPaint P)
{
    [branch] if (amt <= 0.0 || Q_QUALITY < 0.5 || abs(q.x) > hw + 0.3 || q.y < -0.3 || q.y > top + 0.3) return;
    float cs = 0.4, V = 1.5;
    [loop] for (int j = 0; j < 2; j++)
    {
        float2 g = float2(q.x, q.y - V * t) / cs;
        float2 id = floor(g) - float2(0.0, j);
        float h = q_hash(id + seed);
        float2 o = q_hash2(id + seed * 1.3);
        float2 pos = (id + 0.2 + 0.6 * o) * cs + float2(0.0, V * t);
        float sp = 2.5 + 3.0 * o.x;
        pos.x += 0.13 * sin(t * sp + o.y * 6.28);
        float y = pos.y / max(top, 0.1);
        float life = saturate(y * 6.0) * saturate(1.0 - y) * step(abs(pos.x), hw) * step(h, dens);
        float r = qm_w(0.018 + 0.018 * o.y);
        float2 vel = float2(0.13 * sp * cos(t * sp + o.y * 6.28), V);
        float d = q_sdSeg(q, pos, pos - normalize(vel) * 0.07) - r;
        float a = q_fillA(d) * life * amt;
        float3 col = qa_fireCol(v, lerp(0.8, 0.5, y), 0.0);
        qm_over(P, col, a);
        qm_emit(P, col, a * 0.9 + life * amt * 0.35 * exp(-max(d, 0.0) / 0.05));
    }
}
// smoke caps: broken dark wisps rising slower than the flame, above `base` (q.y up)
void qaF_smoke(float2 q, float t, float hw, float base, float topH, float amt, int v, inout QmPaint P)
{
    [branch] if (amt <= 0.0 || q.y < base - 0.4 || q.y > base + topH || abs(q.x) > hw + 0.8) return;
    float y = (q.y - base) / topH;
    float2 sq = float2(q.x + 0.25 * sin(q.y * 1.7 - t * 0.8), q.y - t * 0.7);
    float n = qa_n(float2(sq.x * 2.2, sq.y * 1.1)) * 0.75 + 0.25 * qa_n(sq * 4.5 + 7.0);
    float m = smoothstep(0.0, 0.2, y) * (1.0 - smoothstep(0.4, 1.0, y)) * saturate(1.0 - abs(q.x) / (hw + 0.5));
    float a = smoothstep(0.5, 0.72, n * (0.4 + 0.6 * m) + 0.3 * m) * m * amt * (v == QV_DEMONIC ? 0.85 : 0.45);
    qm_shadeMap(P, a, v == QV_DEMONIC ? float3(0.05, 0.03, 0.03) : float3(0.16, 0.11, 0.10));
}
// BODY (round 2): a DENSE burning mass filling the shape with braided strands over it.
//   1 a soft char skirt round the lower edge band (the shape's bottom is not cut flat: it smoulders and is licked);
//   2 the flame mass: the shape's density licked by upward-advected stretched noise, deep orange, brighter and hotter
//     low and deep inside, with darker red channels between the braids (no empty core);
//   3 braided strands (own heights per life cycle, pinching tips) on top of the mass, alone in the upper third.
// Holy: calmer, straighter, taller, slower. Hot: denser, more core.
void qa_fire_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w), holy = c.variant == QV_HOLY ? 1.0 : 0.0, calm = max(Q_CALM, 0.7 * holy);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.01) return;
    float tm = qa_tm(c) * (1.0 - 0.4 * holy), tt = c.ts * (1.0 - 0.4 * holy);
    float a = w > 1.0 ? 1.0 : (sec > 0.5 ? saturate(w * 1.6) : w);
    float sc = max(c.scale, 0.3);
    float yb = q.y + 2.0 * sc;                                       // height above the assumed base line
    float lowH = saturate(yb / (2.0 * sc * 1.4));
    float age = max(saturate(c.age - 0.3), 0.3);
    // 1 char skirt: the outer edge band darkened, ragged, strongest low (the burning base sits on scorched ground)
    float nS = qa_n(float2(q.x * 3.0, q.y * 2.0) + 4.0);
    // round 2c: the skirt's outer border is eaten by a coarse noise (gaps, tongues of soot), so the box's straight
    // bottom never shows as a dark bar; it is softer and only partly covers the edge band
    float nR = qa_n(float2(q.x * 1.9, q.y * 2.6) + 9.0 + c.seed * 0.01);
    float skirt = smoothstep(0.04 + 0.3 * nR, 0.26 + 0.3 * nR, D) * (1.0 - smoothstep(0.3, 0.7, D + 0.35 * (nS - 0.5)))
                * (1.0 - smoothstep(0.02, 0.22 + 0.12 * nS, lowH)) * smoothstep(0.3, 0.55, nR + 0.25 * nS);
    qm_shadeMap(P, skirt * a * 0.35, float3(0.2, 0.1, 0.06));
    // 2 the flame mass
    float2 mq = float2(q.x * 2.3, (q.y - tm * 2.6) * 0.8);
    float nA = qa_n(mq + c.seed * 0.01), nB = qa_n(mq * 2.1 + 17.0);
    float nM = 0.7 * nA + 0.3 * nB;
    float silF = qa_sil(q, c.seed, float2(0.0, -0.2 * tm), 1.05);  // the flame owns its sides (no box); round 4: 0.7 -> 1.05
    // round 2c: near the shape's edge a rising noise displaces the outline strongly, so the bottom and sides break into
    // licks that climb (no straight cut where the family's box ends)
    float nEd = qa_n(float2(q.x * 2.2, q.y * 0.9 - tm * 1.2) + 31.0);
    float mD = D + 1.0 * (nM - 0.5) - 0.62 * smoothstep(0.3, 0.95, lowH) + silF + 1.0 * (nEd - 0.55) * (1.0 - smoothstep(0.5, 0.95, D));   // round 4: side licks 0.7 -> 1.0
    // scalloped burning base, not a cut; round 2c: a coarse noise lifts parts of the base by up to ~0.3 iso, so the
    // foot of the column is uneven, with bare gaps and licks between them
    float bot = yb - 0.22 - 0.16 * sin(q.x * 5.3 + 3.0 * nM + tm * 1.3) - 0.45 * saturate(qa_n(float2(q.x * 1.3 + 3.0, tm * 0.5 + c.seed * 0.01)) - 0.38);
    float mass = smoothstep(0.42, 0.5, mD) * smoothstep(-0.04, 0.04, bot) * a;
    float deep = smoothstep(0.62, 0.95, mD) * (1.0 - 0.7 * lowH);
    float chan = smoothstep(0.5, 0.72, qa_r(float2(q.x * 1.6, q.y * 0.55 - tm * 1.6) * 1.5 + 3.0));   // darker channels
    qa_outline(P, (0.46 - mD) * 0.6, 0.3 * a, float3(0.2, 0.08, 0.06));
    float3 cm = qa_fireCol(c.variant, lerp(0.3, 0.6, deep) - 0.2 * chan * (1.0 - deep) - 0.08 * lowH, age);
    qm_over(P, cm, mass * 0.9);
    float3 cd = qa_fireCol(c.variant, 0.9 - 0.25 * lowH, age);
    qm_over(P, cd, mass * deep * 0.85); qm_emit(P, cd, mass * deep * 0.3);
    qm_emit(P, qa_fireCol(c.variant, 0.6, age), mass * 0.1);
    // 3 braided strands over the mass
    float S = (sec > 0.5 ? 0.75 : 0.56) * (c.variant == QV_HOT ? 0.85 : 1.0);
    float Hmin = 2.0 * sc * 0.95, Hmax = 2.0 * sc * (holy > 0.5 ? 2.0 : 1.85);
    float dI, dC, dW, dK;
    float dO = qaF_strands(float2(q.x, yb), S, Hmin, Hmax, 1e3, 0.0, tm, tt, c.seed, calm, dI, dC, dW, dK);
    // the shape's edge: strands taper to tips where the density thins (top of a blob, edge band of matter2)
    float edge = (0.4 - D - 0.6 * silF) * 0.9 + 0.12 * (nM - 0.5);
    dO = max(dO, edge); dI = max(dI, edge + 0.12); dK = max(dK, edge + 0.1);
    float botS = 0.8 * (0.05 - bot - 0.1 * sin(q.x * 9.1 + tm * 2.0));         // the strands' feet share the scalloped base
    dO = max(dO, botS); dI = max(dI, botS + 0.1); dC = max(dC, botS + 0.12);
    qaF_paintX(float2(q.x, yb), 2.0 * sc * 1.45, dO, dI, dC, dW, dK, c.variant, a, age, P);
}
// PARTICLES: embers (and, at the top of the region, smoke wisps)
void qa_fire_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float tm = qa_tm(c);
    float dens = (sec > 0.5 ? 0.12 : 0.22) * (c.variant == QV_HOT ? 1.3 : 1.0);
    float top = c.scale * 2.0;
    qaF_embers(q + float2(0.0, c.scale), tm, c.scale * 1.2, top, dens, c.seed, c.variant, saturate(region * 2.0) * min(w, 1.0), P);
    qaF_smoke(q, tm, c.scale * 0.6, c.scale * 0.35, c.scale * 0.8, (1.0 - sec) * saturate(region * 2.0) * 0.6, c.variant, P);
}
// IMPACT (technique scale 2.5 -> ~4 cells tall): licks converge (0-0.13) -> a ROUND ivory-yellow bloom at the anchor
// (0.12-0.18, impact window) that births the strands -> a short dark beat under the base -> 5 braided strands shoot
// screen-up (0.14-0.24, ease-out) with a 12 % overshoot -> sustain, tips pinching at 12 Hz -> the outer strands
// collapse (0.72-0.88) -> erode from the tips; smoke caps, embers and a scorch decal outlive the flame
void qa_fire_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = float2(c.p.x, -c.p.y);                   // fire always rises screen-up, whatever the travel direction
    q /= k;
    [branch] if (abs(q.x) > 3.0 || q.y < -1.5 || q.y > 7.0) return;
    float a = c.age, tt = c.ts, tm = qa_tm(c);
    float calm = max(Q_CALM, c.variant == QV_HOLY ? 0.7 : 0.0);
    float sec = qa_sec(w), wa = min(w, 1.0);
    float gather = qm_win(a, 0.0, 0.13);
    [branch] if (a < 0.14 && sec < 0.5)
    {
        [loop] for (int g = 0; g < 3; g++)
        {
            float ang = g * 2.094 + gather * 2.5;
            float2 c0 = float2(cos(ang), sin(ang) * 0.6) * 1.4 * (1.0 - gather);
            float d = qaF_tongue(q - c0, 0.5 + 0.3 * gather, 0.16, g * 2.0, 0.5, tt);
            qm_over(P, qa_fireCol(c.variant, 0.6, 0.0), q_fillA(d * k) * wa);
            qm_emit(P, qa_fireCol(c.variant, 0.7, 0.0), 0.4 * q_fillA(d * k) * wa);
        }
        qm_emit(P, qa_fireCol(c.variant, 0.45, 0.0), 0.5 * gather * wa * exp(-length(q * float2(1.0, 2.0)) / 0.5));
    }
    // the bloom: a round ivory-yellow ball swelling at the anchor; the strands grow out of its top
    float bl = qm_win(a, 0.115, 0.13) * (1.0 - qm_win(a, 0.16, 0.19)) * (1.0 - sec);
    [branch] if (bl > 0.0)
    {
        float rb = 0.45 + 0.55 * q_easeOut(qm_win(a, 0.115, 0.17));
        float db = length((q - float2(0.0, 0.55)) * float2(1.0, 1.1)) - rb;
        float cb = qm_soft(db * k, 0.12);
        qm_over(P, qa_fireCol(c.variant, 0.97, 0.0), cb * bl * wa);
        qm_emit(P, qa_fireCol(c.variant, 0.9, 0.0), q_flash(0.9 * bl) * wa * (0.6 * cb + 0.45 * exp(-max(db, 0.0) / 0.45)));
    }
    float dark = qm_win(a, 0.185, 0.19) * (1.0 - qm_win(a, 0.21, 0.23)) * (1.0 - Q_CALM) * (1.0 - sec);
    qm_shadeMap(P, dark * 0.75 * q_fillA((length((q - float2(0.0, 0.2)) * float2(1.0, 1.6)) - 1.3) * k), float3(0.05, 0.03, 0.03));
    float up = Q_CALM > 0.5 ? qm_win(a, 0.14, 0.34) : q_easeOut(qm_win(a, 0.14, 0.24));
    float e = up * (1.0 + 0.12 * (1.0 - Q_CALM) * sin(Q_PI * qm_win(a, 0.2, 0.38))) * (1.0 - qm_win(a, 0.86, 1.0));
    float thin = qm_win(a, 0.72, 0.88);
    float age = qm_win(a, 0.4, 1.0);
    [branch] if (e > 0.01)
    {
        float hs = (c.variant == QV_HOLY ? 1.1 : 1.0) * (c.variant == QV_HOT ? 1.08 : 1.0) * (sec > 0.5 ? 0.55 : 1.0);
        float Hm = 4.6 * hs * e;
        float dI, dC, dW, dK;
        float BW = sec > 0.5 ? 0.6 : 1.16;
        float dO = qaF_strands(q, 0.58, Hm * 0.6, Hm, BW, 0.35 + 0.6 * thin, tm, tt, c.seed + floor(c.t / 1.6) * 13.0, calm, dI, dC, dW, dK);
        // low licks round the base: the mass the strands rise from
        float dI2, dC2, dW2;
        float dB = qaF_cluster(q, 4.0, 0.95, 1.15 * e, 0.3, tm, tt, c.seed + 5.0, 1.0, calm, dI2, dC2, dW2);
        dO = qm_smin(dO, dB, 0.12); dI = min(dI, dI2); dW = min(dW, dW2);
        float ero = qm_win(a, 0.82, 1.0);
        float hole = qa_n(q * 3.0 + 5.0) - 1.1 + ero * 1.2 + saturate(q.y / 3.0) * ero;
        dO = max(dO, hole); dI = max(dI, hole + 0.1);
        qaF_paintX(q, Hm, dO * k, dI * k, dC * k, dW * k, dK * k, c.variant, wa, age, P);
    }
    qaF_smoke(q, tm, 1.1, 3.0 * max(e, 0.4), 2.6, qm_win(a, 0.3, 0.45) * (1.0 - qm_win(a, 0.85, 1.0)) * wa, c.variant, P);
    qaF_embers(q, tm, 1.4, 5.2, sec > 0.5 ? 0.15 : 0.32, c.seed, c.variant, qm_win(a, 0.2, 0.28) * (1.0 - qm_win(a, 0.9, 1.0)) * wa, P);
    float sc = qm_win(a, 0.2, 0.3) * (1.0 - qm_win(a, 0.9, 1.0) * 0.6) * wa;
    float2 gq = float2(q.x, q.y * 2.0);
    float sr = length(gq);
    float cr2 = smoothstep(0.62, 0.78, qa_r(gq * 4.0)) * saturate(1.0 - sr / 1.6);
    qm_shadeMap(P, sc * (0.35 * saturate(1.0 - sr / 1.4) + 0.5 * cr2), float3(0.25, 0.18, 0.15));
    qm_emit(P, qa_fireCol(c.variant, 0.5, 0.5), sc * 0.6 * cr2 * step(0.5, frac(c.ts * 3.0 + q_hash(floor(gq * 6.0)))));
}
// QEB-CX P2: site of tongue cluster k of the burning floor (was stored in a local array)
float2 qaF_site(int k, float seed, float sc)
{
    float hs = q_hash1(k * 3.71 + seed * 0.37), hr = q_hash1(k * 5.13 + 1.7 + seed * 0.11);
    float an = k * 2.39996 + hs * 1.2;
    return float2(cos(an), sin(an) * 0.9) * sc * (0.12 + 0.58 * sqrt(hr));
}
// GROUND (round 2): a burning floor that is NOT a disc.
//   char: burnt patches (low-frequency noise, pulled in towards the border so the outer edge is ragged and recedes),
//   bare floor between them; a glowing ragged EMBER EDGE along every char boundary; glowing cracks inside the char;
//   3-6 tongue CLUSTERS at hashed sites of varied height (0.6-2.2 iso) that grow, burn and die out on their own
//   cycles, each standing on its own char; ember dots flickering out.
void qa_fire_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float2 p = c.p;
    float tm = qa_tm(c), tt = c.ts;
    float sec = qa_sec(w), a = inside * min(w, 1.0);
    float sc = max(c.scale, 1.0);
    float2 gq = float2(p.x, p.y * 1.5);
    float rr = length(p) / sc;
    float nB = qa_n(gq * 0.5 + c.seed * 0.013), nE = qa_n(gq * 2.4 + 11.0);
    int nS = sec > 0.5 ? 3 : (int)clamp(floor(2.0 + 3.0 * c.energy + 0.5), 3.0, 6.0);
    // cluster sites: hashed angle and radius in the inner 70 % of the area
    float burn = nB + 0.16 * (nE - 0.5) + 0.3 * (0.55 - rr) - 0.02;
    // QEB-CX P2: no local arrays (site[]/sh[] were dynamically indexed in the [loop] below -> indexable temps x0[]);
    // the site of cluster k is recomputed from its hash where it is needed (same values)
    [unroll] for (int s0 = 0; s0 < 6; s0++)
    {
        float2 st = qaF_site(s0, c.seed, sc);
        float on = s0 < nS ? 1.0 : 0.0;
        float2 dq = (p - st) * float2(1.0, 1.4);
        burn += on * 0.3 * exp(-dot(dq, dq) / 1.4);
    }
    float charA = smoothstep(0.5, 0.53, burn) * a;
    float ash = qa_n(gq * 1.3 + 31.0);
    qm_shadeMap(P, charA * (0.52 + 0.18 * smoothstep(0.4, 0.7, ash)), lerp(float3(0.26, 0.16, 0.11), float3(0.16, 0.09, 0.06), ash));   // char: burnt, warm-dark, ashy
    // ragged ember edge (outside the char line) and glowing cracks (inside the char)
    float flick = 0.55 + 0.45 * qa_n(gq * 1.7 + float2(0.0, tt * 2.0));
    float eb = (1.0 - smoothstep(0.0, 0.035, abs(burn - 0.505))) * a;
    qm_over(P, qa_fireCol(c.variant, 0.3, 0.3), eb * 0.85);
    qm_emit(P, qa_fireCol(c.variant, 0.62, 0.2), eb * flick * 0.7 * (1.0 - 0.5 * sec));
    float cr = smoothstep(0.8, 0.9, qa_r(gq * 1.2 + 3.0)) * smoothstep(0.55, 0.6, burn) * a;
    qm_over(P, qa_fireCol(c.variant, 0.38, 0.3), cr * 0.7);
    qm_emit(P, qa_fireCol(c.variant, 0.6, 0.3), cr * flick * 0.75 * (1.0 - 0.5 * sec));
    // tongue clusters
    [loop] for (int k = 0; k < nS; k++)                     // QEB-CX P2: int bound, no break (X4029-safe, cf. receipt 6)
    {
        float hs = q_hash1(k * 3.71 + c.seed * 0.37);
        float2 st = qaF_site(k, c.seed, sc);
        float Hc = lerp(0.8, 2.6, frac(hs * 7.31 + k * 0.37)) * (sec > 0.5 ? 0.6 : 1.0);
        float2 lq = float2(p.x - st.x, st.y + 0.25 - p.y);
        [branch] if (abs(lq.x) > 1.6 || lq.y < -1.2 || lq.y > Hc * 1.35 + 1.0) continue;
        float win = (1.0 - smoothstep(1.0, 1.6, abs(lq.x))) * (1.0 - smoothstep(-0.6, -1.2, lq.y)) * (1.0 - smoothstep(Hc * 1.35 + 0.4, Hc * 1.35 + 1.0, lq.y));
        float life = 0.25 + 0.75 * sin(Q_PI * frac(tm * (0.18 + 0.1 * hs) + hs * 3.0));
        float nT = 3.0 + floor(frac(hs * 13.7) * 2.99);
        float dI, dC, dW;
        float dO = qaF_cluster(lq, nT, 0.14 + 0.12 * Hc, Hc * life, 0.12 + 0.05 * Hc, tm, tt, c.seed + hs * 50.0, saturate(life * 1.3), 0.0, dI, dC, dW);
        qm_emit(P, qa_fireCol(c.variant, 0.55, 0.2), 0.3 * a * win * life * exp(-length(float2(lq.x, lq.y * 0.6)) / 0.45));
        qaF_paint(lq, Hc * life, dO, dI, dC, dW, c.variant, a * win, 0.2, P);
    }
    // ember dots flickering out on the char
    float2 eg = floor(gq * 5.0);
    float ed = length(frac(gq * 5.0) - 0.5) / 5.0 - qm_w(0.03);
    float eh = q_hash(eg + 3.3);
    qm_emit(P, qa_fireCol(c.variant, 0.62, 0.0), charA * q_fillA(ed) * step(0.985, eh) * step(0.4, frac(tt * 2.0 + eh * 5.0)));
}
// RIM: a burning ring. A smouldering ember bed along the border and braided strands licking OUTWARD from it, tall
// where the border faces screen-up, short where it faces down (fire rises); embers above
void qa_fire_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -1.5 || d > 0.5) return;
    float sec = qa_sec(w), wa = min(w, 1.0);
    float tm = qa_tm(c), tt = c.ts;
    float r = length(c.p), R = max(r + d, 0.3);
    float2 n = c.p / max(r, 1e-4);
    float ang = atan2(n.x, -n.y);
    float cnt = max(floor(Q_TAU * R / (sec > 0.5 ? 0.8 : 0.55)), 6.0);
    float S = Q_TAU * R / cnt;
    float2 q = float2(ang * R, 0.12 - d);
    float lean = clamp(-n.x / max(-n.y, 0.35), -1.4, 1.4);          // tangent share of screen-up: strands lean upwards
    q.x -= lean * max(q.y, 0.0) * 0.8;
    float wmG;
    float gmG = qa_rimGap(atan2(c.p.y, c.p.x), c.seed, wmG);        // round 4: 3 burnt-out gaps, flames 0.3-1.15 tall
    wa *= gmG;
    float upF = lerp(0.45, 1.0, saturate(0.5 - 0.5 * n.y)) * wmG;
    float calm = max(Q_CALM, c.variant == QV_HOLY ? 0.7 : 0.0);
    float dI, dC, dW, dK;
    float dO = qaF_strands(q, S, 0.35 * upF, 1.3 * upF, 1e3, 0.0, tm, tt, c.seed, calm, dI, dC, dW, dK);
    float bed = q_fillA(abs(d - 0.1) - 0.15 * (0.4 + 0.6 * wmG));
    qm_underStroke(P, abs(d - 0.1) - 0.15 * (0.4 + 0.6 * wmG), 0.02, 0.5 * wa, float3(0.16, 0.05, 0.03));
    qm_shadeMap(P, bed * 0.6 * wa, float3(0.22, 0.08, 0.05));
    qm_emit(P, qa_fireCol(c.variant, 0.45, 0.2), bed * wa * 0.35 * (0.6 + 0.4 * qa_n(q * 2.0 + float2(0.0, -tm * 2.0))));
    qaF_paintX(q, 1.2 * upF, dO, dI, dC, dW, dK, c.variant, wa, 0.0, P);
    // embers keep rising over the gaps too (matter leaving the band)
    qaF_embers(float2(frac(q.x / 2.4) * 2.4 - 1.2, q.y), tm, 1.2, 1.9, 0.25, c.seed + floor(q.x / 2.4), c.variant, saturate(1.0 + d) * min(w, 1.0) * (0.5 + 0.5 * gmG), P);
}
// TRAIL: a fireball head with tongues streaming backwards (flame inherits the velocity), embers and smoke left behind
void qa_fire_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);                                 // x across, y along travel (head at 0)
    float2 q = float2(lq.x, -lq.y);                       // y backwards = the flame's "up"
    [branch] if (abs(q.x) > 1.5 || q.y < -1.0) return;
    float tm = qa_tm(c), tt = c.ts;
    float sec = qa_sec(w), wa = min(w, 1.0);
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float2 qs = q / sz;
    float dI, dC, dW;
    float dO = qaF_cluster(qs - float2(0.0, -0.15), sec > 0.5 ? 2.0 : 4.0, 0.22, 2.4, 0.36, tm * 1.8, tt, c.seed + 11.0, 1.0, 0.0, dI, dC, dW);
    float head = length(qs - float2(0.0, 0.1)) - 0.42;
    dO = qm_smin(dO, head, 0.15); dI = min(dI, head + 0.12);
    qaF_paint(qs, 2.4, dO * sz, dI * sz, min(dC, head + 0.2) * sz, dW * sz, c.variant, wa, 0.0, P);
    // residue along the path: drifting embers and smoke puffs fading with distance
    float back = q.y;
    float tr = saturate(1.0 - back / 6.0) * step(1.0, back) * (1.0 - along * 0.5);
    float2 wq = float2(c.p.x * 3.0, c.p.y * 3.0 + tm * 1.2);
    float2 id = floor(wq);
    float2 o = q_hash2(id + 3.1);
    float dE = length(frac(wq) - 0.25 - 0.5 * o) / 3.0 - qm_w(0.022);
    float keep = step(0.75, q_hash(id + 9.0)) * step(abs(q.x), 0.7) * tr;
    float3 ec = qa_fireCol(c.variant, lerp(0.9, 0.35, saturate(back / 5.0)), 0.0);
    qm_over(P, ec, q_fillA(dE) * keep * wa); qm_emit(P, ec, 0.6 * q_fillA(dE) * keep * wa);
    float sm = smoothstep(0.5, 0.75, qa_n(float2(c.p.x * 1.5 + tm * 0.3, c.p.y * 2.0 - tm * 0.5) * 1.4) + 0.2 - abs(q.x) * 0.5);
    qm_shadeMap(P, 0.4 * sm * tr * smoothstep(1.5, 2.5, back) * wa * (1.0 - sec), float3(0.16, 0.11, 0.1));
}
// REFRACT: heat shimmer, strongest just above / at the edge of the flame
float2 qa_fire_refract(QmCtx c, float dens)
{
    float2 q = qa_up(c);
    float n = qa_n(float2(q.x * 3.0, q.y * 3.0 - c.t * 2.5)) - 0.5;
    // round 2c: weaker (0.045) and patchy, so the shimmer never outlines the family's box on the map
    return float2(0.0, n * 0.045 * smoothstep(0.0, 0.25, dens) * (1.0 - 0.6 * smoothstep(0.5, 1.0, dens)) * smoothstep(0.35, 0.6, qa_n(q * 0.8 + 41.0)));
}

// ================================================================================================ 2 ICE
// Silhouette: straight-edged prisms (thin kites) with a lit and a dark face, a 1 px specular on the lit edge, glints;
// frost ferns and low mist on the floor; snow motes. Grows staggered with overshoot, then absolute stillness.
// natural ice is pushed 15 degrees towards blue (away from the teal of the Qud map floor, contract own-hue test)
float3 qa_iceCol(int v, float x) { float3 c = qa_ramp(1, v, x); return v == QV_NATURAL ? q_hue(c, 0.26 * (1.0 - smoothstep(0.85, 1.0, x))) : c; }
// prism in its frame (q.x across, q.y along the axis from the base): flat base, straight edges to the tip
float qaI_prism(float2 q, float L, float W) { return qm_sdTriangle(float2(q.y, q.x), W, L); }
// paint one prism: lit face left of a slightly off-centre ridge, dark face right; 1 px dark outline; lit-edge specular
void qaI_paint(float2 lq, float L, float W, int v, float a, float glint, inout QmPaint P)
{
    [branch] if (L <= 0.02 || a <= 0.0) return;
    float d = qaI_prism(lq, L, W);
    [branch] if (d > 3.0 * q_px()) return;
    float s = saturate(lq.y / L);
    float ridge = 0.18 * W * (1.0 - s);
    float lit = step(lq.x, ridge);
    float cov = q_fillA(d) * a;
    qa_outline(P, d, 0.55 * a, float3(0.12, 0.16, 0.3));
    float x = lit > 0.5 ? 0.66 + 0.16 * s : 0.26 + 0.16 * s;
    qm_over(P, qa_iceCol(v, x), cov);
    // ridge line (the prism's edge between the faces), slightly darker
    qm_over(P, qa_iceCol(v, 0.45), q_strokeA(lq.x - ridge, 0.4 * q_px()) * cov * 0.6);
    // specular: 1 px on the lit (left) edge, near-white only along a travelling highlight
    float edge = q_strokeA(d + 0.6 * q_px(), 0.5 * q_px()) * step(lq.x, 0.0) * a;
    float hl = exp(-abs(s - glint) * 9.0);
    qm_over(P, qa_iceCol(v, 0.9 + 0.1 * hl), edge * (0.55 + 0.45 * hl));
    // frosted tip
    float fr = step(0.62, qa_n(lq * 14.0 + L * 9.0)) * smoothstep(0.75, 0.95, s);
    qm_over(P, qa_iceCol(v, 0.82), cov * fr * 0.7);
}
// BODY (round 2): a bundle of DOUBLE-TERMINATED PRISMS. Columns on a 0.4-cell lattice across the flow, two stacked
// prisms per column with pointed ends (an elongated hexagon in silhouette), each with its own top (55-100 % of the shape
// height), bottom and split height, a slight tilt, a lit left face and a dark right face split by an off-centre ridge, a
// bright top facet and a dark bottom facet, a 1 px dark outline and a 1 px specular on the lit edge. The silhouette is
// therefore a skyline of prism tips at the top and bottom, with the map showing between the tips. Still (ice).
void qa_ice_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.03) return;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    int v = c.variant;
    float sc = max(c.scale, 0.3);
    float yb = q.y + 2.0 * sc;
    float S = sec > 0.5 ? 0.55 : 0.4;
    float k0 = floor(q.x / S + 0.5);
    float dB = 1e3, fx = 0.0, fy = 0.0, fW = 1.0, fL = 1.0, fh = 0.0;
    [unroll] for (int j = -1; j <= 1; j++)
    {
        float k = k0 + j;
        float h1 = q_hash1(k * 1.37 + floor(c.seed)), h2 = q_hash1(k * 5.11 + 2.0), h3 = q_hash1(k * 9.7 + 4.0);
        float W = S * (0.4 + 0.2 * h2);
        float yTop = sc * (1.5 + 2.3 * h1 * h1), yBot = sc * (0.06 + 0.5 * h3 * h3);   // round 4: heights 1.5-3.8 sc (no pipe row)
        float ySp = lerp(yBot, yTop, 0.3 + 0.35 * h2);
        float xc = k * S + (h3 - 0.5) * 0.14 * S;
        float tilt = clamp(xc * 0.3, -0.2, 0.2) + (h1 - 0.5) * 0.14;   // round 4: the cluster splays out from its base
        float m = 1.6;                                               // tip slope: tip length = 1.6 W
        [unroll] for (int s2 = 0; s2 < 2; s2++)
        {
            float y0 = s2 == 0 ? yBot : ySp + 0.04, y1 = s2 == 0 ? ySp - 0.04 : yTop;
            float Lh = max(0.5 * (y1 - y0), 0.05), yc = 0.5 * (y0 + y1);
            float Wk = W * (s2 == 0 ? 1.0 : 0.82);
            float2 lq = q_rot(float2(q.x - xc, yb - yc), tilt);
            float d = max(abs(lq.x) - Wk, (abs(lq.y) - Lh + abs(lq.x) * m) * 0.53);
            if (d < dB) { dB = d; fx = lq.x; fy = lq.y; fW = Wk; fL = Lh; fh = h1 + s2 * 0.37; }
        }
    }
    float thr = 0.1 + 0.5 * frac(fh * 3.71 + 0.13);                  // each prism stops at its own depth: no traced circle / box
    float clip = smoothstep(thr, thr + 0.1, D);
    float cov = q_fillA(dB) * a * clip;
    qa_outline(P, dB, 0.6 * a * clip, float3(0.08, 0.11, 0.25));
    [branch] if (cov <= 0.0) return;
    float ridge = 0.18 * fW;
    float lit = step(fx, ridge);
    float tipY = fL - fW * 1.6 + abs(fx) * 1.6;                      // where the pointed end starts at this x
    float top = step(tipY, fy), bot = step(tipY, -fy);
    float hs = saturate(fy / max(fL, 0.1) * 0.5 + 0.5);
    float x = lit > 0.5 ? 0.6 + 0.14 * hs + 0.06 * frac(fh * 7.0) : 0.22 + 0.1 * hs + 0.06 * frac(fh * 5.0);
    x = top > 0.5 ? (lit > 0.5 ? 0.86 : 0.5) : (bot > 0.5 ? (lit > 0.5 ? 0.4 : 0.12) : x);
    qm_over(P, qa_iceCol(v, x), cov);
    qm_over(P, qa_iceCol(v, 0.4), q_strokeA(fx - ridge, 0.4 * q_px()) * cov * 0.6 * (1.0 - top - bot));
    qm_over(P, qa_iceCol(v, 0.1), q_strokeA(abs(fy) - tipY, 0.4 * q_px()) * cov * 0.5);   // facet seams at the tips
    // inner fracture veil (faint ridged lines) and a 1 px specular on the lit edge with a travelling highlight
    float fr = smoothstep(0.86, 0.95, qa_r(float2(fx * 5.0 + fh * 9.0, fy * 2.0)));
    qm_over(P, qa_iceCol(v, lit > 0.5 ? 0.88 : 0.55), fr * cov * 0.45);
    float edge = q_strokeA(dB + 0.6 * q_px(), 0.5 * q_px()) * step(fx, 0.0) * a * clip;
    float hl = exp(-abs(hs - frac(qa_tm(c) * 0.35 + fh)) * 8.0);
    qm_over(P, qa_iceCol(v, 0.88 + 0.12 * hl), edge * (0.5 + 0.5 * hl));
}
// PARTICLES (round 2): FEW, LARGE six-point snow flakes (6-8 px across: three crossing arms with side twigs and a hex
// heart) and two-tone ice shards, falling slowly and turning; body colours with a dark under-stroke, so the pale share
// stays low
void qa_ice_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w);
    int v = c.variant;
    float cs = 0.95;
    [unroll] for (int L = 0; L < 2; L++)
    {
        float vy = 0.32 + 0.12 * L;
        float2 g = float2(c.p.x + L * 0.47, c.p.y - vy * tm + L * 0.31) / cs;
        float2 id = floor(g);
        float h = q_hash(id + c.seed + L * 13.0);
        float2 o = q_hash2(id + 4.2 + L * 7.0);
        float on = step(h, sec > 0.5 ? 0.12 : 0.22) * saturate(region * 2.0) * min(w, 1.0);
        [branch] if (on <= 0.0) continue;
        float2 pos = (id + 0.25 + 0.5 * o) * cs + float2(0.12 * sin(tm * 1.1 + h * 6.28) - L * 0.47, vy * tm - L * 0.31);
        float2 rq = q_rot(c.p - pos, tm * (0.6 + o.x) * (h > 0.17 ? 1.0 : -1.0) * (1.0 - Q_CALM) + h * 6.0);
        float d;
        float r = 0.24 + 0.1 * o.y;
        if (o.x < 0.62)
        {
            float wA = max(0.018, 0.75 * q_px());
            d = 1e3;
            [unroll] for (int k = 0; k < 3; k++)
            {
                float2 ar = q_rot(rq, k * 1.0472);
                float dArm = q_sdBox(ar, float2(r, wA));
                float2 tw = float2(abs(ar.x) - 0.58 * r, abs(ar.y));          // a V of twigs on each arm
                float dTw = max(abs(tw.y - tw.x * 0.9) - wA * 0.8, max(-tw.x, tw.x - 0.3 * r));
                d = min(d, min(dArm, dTw));
            }
            d = min(d, length(rq) - 0.16 * r);
        }
        else d = qm_sdRhombus(rq, float2(0.9 * r, 0.32 * r));
        float al = q_fillA(d) * on;
        qm_underStroke(P, d, 0.02, 0.4 * on, float3(0.05, 0.08, 0.2));
        float lit = step(rq.x + rq.y, 0.0);
        qm_over(P, qa_iceCol(v, o.x < 0.62 ? 0.62 + 0.12 * o.y : (lit > 0.5 ? 0.7 : 0.3)), al);
        float tw2 = step(0.75, o.y) * saturate(sin(Q_TAU * (c.ts * 0.5 + h)));
        qm_over(P, qa_iceCol(v, 0.93), q_fillA(length(rq) - qm_w(0.02)) * on * tw2);
    }
}
// IMPACT: converging frost commas -> 4-point star (impact window) -> a crown of 9 prisms grows staggered left to right
// with a 15 % overshoot -> absolute stillness while glints travel the edges and mist creeps -> the crown shatters into
// angular fragments; the frost decal stays
void qa_ice_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = float2(c.p.x, -c.p.y) / k;
    [branch] if (abs(q.x) > 4.2 || q.y < -1.7 || q.y > 5.6) return;
    float a = c.age, calm = Q_CALM, tm = qa_tm(c);
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    // floor: cold darkening, frost ferns spreading, low mist
    float R = 3.1 * q_easeOut(qm_win(a, 0.24, 0.55)) * (1.0 - 0.3 * qm_win(a, 0.9, 1.0));
    float2 gq = float2(q.x, q.y * 2.4);
    float gr = length(gq);
    float ins = q_fillA((gr - R * (0.8 + 0.35 * qa_n(float2(atan2(gq.y, gq.x) * 2.0, 7.0)))) * k) * wa;
    float fern = smoothstep(0.7, 0.84, qa_r(gq * 3.2 + qa_fl(gq * 0.8) * 0.6));
    qm_over(P, qa_iceCol(v, 0.15), 0.35 * ins);
    qm_over(P, qa_iceCol(v, 0.78), fern * ins * 0.8 * saturate(1.2 - gr / max(R, 0.1)));
    float mist = qa_n(float2(q.x * 1.3 - tm * 0.25, q.y * 2.5)) * smoothstep(0.9, 0.0, abs(q.y - 0.1)) * saturate(1.0 - abs(q.x) / (R + 0.6));
    qm_over(P, lerp(qa_iceCol(v, 0.7), float3(0.61, 0.78, 0.88), 0.4), smoothstep(0.35, 0.7, mist) * 0.3 * qm_win(a, 0.1, 0.4) * wa);
    // anticipation (round 2): FROST FERNS and rime creeping outward over the ground from the point of impact
    // (0.0-0.24): 7 dendrite spines of their own length with herringbone twigs, a granular rime front, cold body colour
    [branch] if (a < 0.3 && sec < 0.5)
    {
        float g = q_easeOut(qm_win(a, 0.0, 0.22)) * (1.0 - qm_win(a, 0.26, 0.3) * 0.5);
        float Rg = 2.8 * g;
        float2 fq = float2(q.x, q.y * 2.2);
        float fr = length(fq), fa = atan2(fq.y, fq.x);
        float sector = floor(fa / 0.8976 + 0.5);                 // 7 spines
        float hs = q_hash1(sector * 3.3 + floor(c.seed));
        float sa = sector * 0.8976 + (hs - 0.5) * 0.35;
        float Ls = Rg * (0.55 + 0.45 * hs);
        float2 sd = float2(cos(sa), sin(sa));
        float u = dot(fq, sd), vv = dot(fq, float2(-sd.y, sd.x));
        vv -= 0.12 * sin(u * 3.1 + hs * 6.0) * saturate(u);      // dendrites wander
        float fk = u - Ls * 0.45;                                // a fork at 45 % of the spine
        float vf = abs(vv) - fk * 0.55 * step(0.0, fk);
        vv = fk > 0.0 && hs > 0.35 ? (abs(vv) < 0.5 * fk * 0.55 ? vv : vf) : vv;
        float onS = step(0.0, u) * (1.0 - smoothstep(Ls - 0.1, Ls, u));
        float spine = q_fillA((abs(vv) - qm_w(0.035) * (1.3 - u / max(Ls, 0.1)) * 1.4) * k) * onS;
        float br = abs(frac(u * 3.4 - abs(vv) * 2.6) - 0.5) * 2.0;
        float twig = smoothstep(0.84, 0.96, 1.0 - br * 0.9) * step(abs(vv), 0.36 * (1.0 - u / max(Ls, 0.1))) * onS * smoothstep(0.05, 0.1, abs(vv));
        float fern = max(spine, twig * 0.9) * wa;
        float frR = fr - Rg * (0.75 + 0.3 * qa_n(float2(fa * 2.0, 3.0)));
        qm_over(P, qa_iceCol(v, 0.15), 0.4 * q_fillA(frR * k) * smoothstep(0.0, 0.05, a) * wa);
        qm_underStroke(P, abs(vv) - 0.06, 0.04, 0.35 * onS * wa, float3(0.05, 0.08, 0.2));
        qm_over(P, qa_iceCol(v, 0.62), fern);
        float rime = step(0.62, qa_n(fq * 7.0 + 3.0)) * (1.0 - smoothstep(0.0, 0.35, abs(fr - Rg * 0.92))) * step(fr, Rg);
        qm_over(P, qa_iceCol(v, 0.72), rime * 0.8 * wa);
    }
    // round 3 (R2 ice): the pale "+" lens flare and its streak are gone: a short SHATTER of six facets flies off the
    // crown point (two-tone, dark under-edge, no emission)
    float fl = qm_win(a, 0.22, 0.23) * (1.0 - qm_win(a, 0.27, 0.33)) * (1.0 - sec);
    [branch] if (fl > 0.0)
    {
        float2 sq = q - float2(0.0, 0.8);
        float fx = q_easeOut(qm_win(a, 0.22, 0.33));
        float dS = 1e3, sS = 0.0;
        [unroll] for (int j = 0; j < 6; j++)
        {
            float2 hh = q_hash2(float2(j * 2.9, floor(c.seed) + 13.0));
            float an = (j + 0.6 * hh.x) / 6.0 * Q_TAU;
            float2 pos = float2(cos(an), sin(an) * 0.8) * (0.25 + (0.7 + 0.6 * hh.y) * fx);
            float2 lq = q_rot(sq - pos, an + fx * 4.0 * (hh.y - 0.5));
            float dj = qm_sdRhombus(lq, float2(0.2 + 0.1 * hh.y, 0.085));
            if (dj < dS) { dS = dj; sS = lq.y; }
        }
        qm_underStroke(P, dS * k, 0.02, 0.5 * fl * wa, float3(0.05, 0.1, 0.18));
        qm_over(P, qa_iceCol(v, sS < 0.0 ? 0.9 : 0.45), q_fillA(dS * k) * fl * wa);
    }
    // the crown, painted back to front (outer prisms first, the hero last)
    float shat = qm_win(a, 0.84, 0.86);
    float n = sec > 0.5 ? 5.0 : 9.0;
    int nI = (int)n;   // QEB-CX I1
    [loop] for (int j = 0; j < nI; j++)   // int bound, no break
    {
        float fj = j;
        float o = (fmod(fj, 2.0) < 0.5) ? fj * 0.5 : (n - 1.0) - floor(fj * 0.5);
        float side = (o - (n - 1.0) * 0.5) / ((n - 1.0) * 0.5);
        float h = q_hash1(o * 3.1 + floor(c.seed));
        float ang = side * 0.95 + (h - 0.5) * 0.2;
        float L = 2.3 * (0.85 + 0.45 * h) * (1.0 - 0.45 * abs(side)) * (abs(side) < 0.01 ? 1.5 : 1.0) * (sec > 0.5 ? 0.6 : 1.0);
        float W = L * (0.15 + 0.07 * h);
        float t0 = 0.26 + 0.02 * o;
        float gr2 = calm > 0.5 ? qm_win(a, 0.26, 0.5) : q_easeOut(qm_win(a, t0, t0 + 0.12));
        float ov = 1.0 + 0.15 * (1.0 - calm) * sin(Q_PI * qm_win(a, t0, t0 + 0.24));
        float Lt = L * gr2 * ov * (1.0 - (calm > 0.5 ? qm_win(a, 0.8, 1.0) : shat));
        float2 base = float2(side * 0.8, -0.08);
        float2 qq = q - base;
        float2 lq = float2(dot(qq, float2(cos(ang), -sin(ang))), dot(qq, float2(sin(ang), cos(ang))));
        float glint = frac(tm * 0.6 + h);
        qaI_paint(lq * k, Lt * k, W * k, v, wa, glint, P);
    }
    // shatter: angular fragments thrown outward with gravity
    [branch] if (a > 0.84 && calm < 0.5)
    {
        float tau = (a - 0.84) * 1.6;
        [loop] for (int f = 0; f < 8; f++)
        {
            float2 hh = q_hash2(float2(f, floor(c.seed)));
            float side = hh.x * 2.0 - 1.0;
            float2 p0 = float2(side * 1.2, 0.5 + 2.0 * hh.y);
            float2 vel = float2(side * 2.2, 1.2 + hh.y);
            float2 pos = p0 + vel * tau - float2(0.0, 4.0 * tau * tau);
            float2 fq = q_rot(q - pos, tau * 9.0 * (hh.x - 0.5));
            float d = qm_sdTriangle(fq, 0.09 + 0.06 * hh.y, 0.3);
            float al = q_fillA(d * k) * wa * (1.0 - qm_win(a, 0.92, 1.0));
            qm_over(P, qa_iceCol(v, fmod(f, 2.0) < 0.5 ? 0.75 : 0.35), al);
        }
    }
}
// QEB-CX I1: cluster site k of the frozen floor (was stored in site[]/sz[])
float2 qaI_site(int s0, float seed, float sc, out float szo)
{
    float hs = q_hash1(s0 * 4.71 + floor(seed) * 0.37 + 0.5), hr = q_hash1(s0 * 6.13 + 2.7);
    float an = s0 * 2.39996 + 0.6 + hs;
    szo = lerp(0.6, 2.4, frac(hs * 5.3 + s0 * 0.29));
    return float2(cos(an), sin(an) * 0.9) * sc * (0.1 + 0.62 * sqrt(hr));
}
// GROUND (round 2): 3-5 prism CLUSTERS at hashed sites, of very different size (0.6-2.4 cells) and lean, each a fan of
// 3-5 prisms (longest in the middle) standing on its own patch of rime: dark cold floor, dendritic frost ferns and a
// granular RAGGED rime edge; bare map floor between the patches; low mist only at the cluster feet. Still.
void qa_ice_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = inside * min(w, 1.0);
    int v = c.variant;
    float sc = max(c.scale, 1.0);
    float2 p = c.p, gq = float2(p.x, p.y * 1.5);
    int nS = sec > 0.5 ? 2 : (int)clamp(floor(2.5 + 2.5 * c.energy), 3.0, 5.0);
    float2 site[5]; float sz[5];   // QEB-CX I1c: written and read with constant indices only (no indexable temps)
    float patch = 0.0;
    [unroll] for (int s0 = 0; s0 < 5; s0++)
    {
        site[s0] = qaI_site(s0, c.seed, sc, sz[s0]);
        float2 dq = (p - site[s0] - float2(0.0, -0.2)) * float2(1.0, 1.5) / (0.8 + 0.55 * sz[s0]);
        patch = max(patch, (s0 < nS ? 1.0 : 0.0) * exp(-dot(dq, dq)));
    }
    float pn = patch + 0.32 * (qa_n(gq * 1.4 + 9.0) - 0.5) + 0.12 * (qa_n(gq * 4.5) - 0.5);
    float rimeA = smoothstep(0.3, 0.34, pn) * a;
    qm_over(P, qa_iceCol(v, 0.16), rimeA * 0.55);                             // cold dark floor (opaque, own hue)
    float f1 = smoothstep(0.72, 0.85, qa_r(gq * 2.6 + qa_fl(gq * 0.6) * 0.7));
    float f2 = smoothstep(0.74, 0.88, qa_r(gq * 6.5 + 4.0)) * 0.6;
    qm_over(P, qa_iceCol(v, 0.6), rimeA * max(f1, f2) * (sec > 0.5 ? 0.5 : 0.9));
    float edge = (1.0 - smoothstep(0.0, 0.06, abs(pn - 0.33))) * step(0.5, qa_n(gq * 9.0 + 1.0)) * a;
    qm_over(P, qa_iceCol(v, 0.74), edge * 0.9);                               // granular rime edge
    // clusters, back (top of the screen) to front
    [loop] for (int k2 = 0; k2 < nS; k2++)   // QEB-CX I1: int bound, no break
    {
        float2 stk = site[0]; float szk = sz[0];   // QEB-CX I1c: constant-index pick instead of site[k2] / sz[k2]
        [unroll] for (int q2 = 1; q2 < 5; q2++) { [flatten] if (k2 == q2) { stk = site[q2]; szk = sz[q2]; } }
        float L0 = szk * (sec > 0.5 ? 0.6 : 1.0);
        float2 qq = float2(p.x - stk.x, stk.y - p.y);
        [branch] if (abs(qq.x) > L0 * 0.9 + 0.3 || qq.y < -0.4 || qq.y > L0 * 1.1 + 0.2) continue;
        float hs = q_hash1(k2 * 8.3 + floor(c.seed) + 1.0);
        float lean = (hs - 0.5) * 0.9;
        float nP = 3.0 + floor(frac(hs * 11.0) * 2.99);
        int nPI = (int)nP;   // QEB-CX I1
        // mist at the feet
        float mist = qa_n(float2(qq.x * 1.6 - tm * 0.2, qq.y * 3.0)) * (1.0 - smoothstep(0.0, 0.5, abs(qq.y - 0.05))) * (1.0 - smoothstep(0.3, 0.9 + 0.3 * L0, abs(qq.x)));
        qm_over(P, qa_iceCol(v, 0.55), smoothstep(0.4, 0.7, mist) * 0.3 * a);
        [loop] for (int i2 = 0; i2 < nPI; i2++)   // QEB-CX I1: int bound, no break
        {
            float o = (fmod((float)i2, 2.0) < 0.5) ? i2 * 0.5 : (nP - 1.0) - floor(i2 * 0.5);   // outer first, centre last
            float side = (o - (nP - 1.0) * 0.5) / max((nP - 1.0) * 0.5, 1.0);
            float hp = q_hash1(o * 3.1 + hs * 17.0);
            float an = lean + side * 0.62 + (hp - 0.5) * 0.25;
            float Lk = L0 * (1.0 - 0.5 * abs(side)) * (0.75 + 0.35 * hp);
            float2 b0 = float2(side * L0 * 0.16, 0.0);
            float2 lq = float2(dot(qq - b0, float2(cos(an), -sin(an))), dot(qq - b0, float2(sin(an), cos(an))));
            qaI_paint(lq, Lk, Lk * (0.16 + 0.05 * hp) + 0.04, v, a, frac(tm * 0.4 + hp), P);
        }
    }
}
// RIM: a frost crust 4-6 px wide along the border: faceted two-tone ice (each facet split into a lit and a dark face,
// lit facets towards the upper-left light, dark seams), with prisms of varied length (0.2-1 cell) pushing outward
// and leaning, 1 px specular on the lit edges, mist outside
void qa_ice_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -1.3 || d > 0.5) return;
    float r = length(c.p), R = r + d;
    float2 n = c.p / max(r, 1e-4);
    float an = atan2(n.y, n.x);
    float sec = qa_sec(w), a = min(w, 1.0);
    int v = c.variant;
    float facing = saturate(dot(n, QA_LIGHT) * 0.5 + 0.5);
    // prisms pushing outward (back layer), 3 candidates on a polar lattice of ~0.34 cell
    float nseg = max(floor(Q_TAU * R / 0.34), 8.0);
    float seg = Q_TAU / nseg;
    float idx = floor(an / seg);
    [loop] for (int j = -1; j <= 1; j++)
    {
        float ii = idx + j;
        float h = q_hash1(ii * 1.37 + floor(c.seed));
        if (sec > 0.5 && h > 0.4) continue;
        float h2 = q_hash1(ii * 7.9 + 3.0);
        float ang = (ii + 0.5 + (h - 0.5) * 0.5) * seg;
        float2 nrm = float2(cos(ang), sin(ang));
        float2 ax = q_rot(nrm, (h2 - 0.5) * 0.9);
        float2 qq = c.p - nrm * (R + 0.04);
        float2 lq = float2(dot(qq, float2(ax.y, -ax.x)), dot(qq, ax));
        float wmP;
        float L = (0.14 + 0.85 * h * h) * step(0.18, h2) * qa_rimGap(ang, c.seed, wmP);    // round 4b: no prism in a gap
        qaI_paint(lq, L, L * 0.2 + 0.05, v, a, frac(c.t * 0.5 + h), P);
    }
    // the crust band itself: facets ~0.2 cell along the border, thickness 0.27-0.4 cell
    float fs = 0.21;
    float nf = max(floor(Q_TAU * R / fs), 8.0);
    float fa = (an / Q_TAU + 0.5) * nf;
    float fid = floor(fa), ff = frac(fa);
    float hf = q_hash1(fid * 3.7 + floor(c.seed));
    // round 2c: the crust thickens and thins ~4:1 along the border and opens in 2-4 bare gaps (no clean circle band)
    float nbI = qa_n(float2(an * R * 0.45, 7.0 + floor(c.seed) * 0.13));
    // round 4b (R3 ice rim): plus the shared broken-rim profile: 3 real gaps where the crust melts away, and the crust
    // swells and thins between them (>= 2:1 along every span)
    float wmG;
    float gmG = qa_rimGap(an, c.seed, wmG);
    float th = (0.27 + 0.13 * hf) * (0.3 + 1.05 * smoothstep(0.25, 0.75, nbI)) * lerp(1.0, wmG, 0.75);
    float dc = d - 0.02 - 0.05 * (hf - 0.5) - 0.5 * (th - 0.33) * 0.5;
    float db = abs(dc) - th * 0.5 + 1e3 * step(nbI, 0.36) + 1e3 * step(gmG, 0.5);
    float cov = q_fillA(db) * a * (sec > 0.5 ? step(0.35, hf) : 1.0);
    qa_outline(P, db, 0.55 * a, float3(0.12, 0.16, 0.3));
    float slant = (ff - 0.5) * fs + dc * (hf - 0.5) * 1.6;
    float lit = step(slant, 0.0);
    float x = lit > 0.5 ? 0.56 + 0.26 * facing : 0.2 + 0.12 * hf;
    qm_over(P, qa_iceCol(v, x), cov);
    float seam = min(ff, 1.0 - ff) * fs;
    qm_over(P, qa_iceCol(v, 0.08), q_fillA(seam - 0.45 * q_px()) * cov * 0.8);
    // specular: 1 px on the outer edge of lit facets that face the light
    float sp = q_strokeA(dc - th * 0.5 + 0.6 * q_px(), 0.5 * q_px()) * lit * step(0.55, facing);
    qm_over(P, qa_iceCol(v, 0.97), sp * cov * 0.9);
    // freezing mist outside the border
    qm_over(P, lerp(qa_iceCol(v, 0.7), float3(0.61, 0.78, 0.88), 0.4), smoothstep(0.4, 0.75, qa_n(c.p * 1.5 + c.t * 0.1)) * saturate(1.0 + d / 0.8) * step(d, -0.2) * 0.25 * a);
}
// TRAIL: a faceted ice JAVELIN (a long kite: short faceted point, long tapering shaft; lit upper faces, dark lower faces,
// a ridge and oblique facet seams; 1 px specular on the lit leading edge) leaving a FROST-FERN wake (a dendritic
// herringbone of frost lines on a cold darkened path) and tumbling shards; glints only 1-2 px
void qa_ice_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);                         // x across, y along travel (head at 0)
    [branch] if (abs(lq.x) > 1.2 || lq.y > 1.0) return;
    float sec = qa_sec(w), a = min(w, 1.0);
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float tm = qa_tm(c);
    int v = c.variant;
    float back = -lq.y / sz;
    // frost-fern wake: cold darkening and a branching herringbone that fades with distance
    float fade = saturate(1.0 - (back - 1.8) / 3.2) * step(1.6, back);
    [branch] if (fade > 0.0)
    {
        float ax = abs(lq.x) / sz;
        float wid = 0.45 * fade;
        qm_shadeMap(P, 0.3 * a * fade * q_fillA(ax - wid), float3(0.55, 0.68, 0.85));
        float spine = q_strokeA(lq.x + 0.03 * sin(back * 5.0) * sz, qm_w(0.012));
        float br = abs(frac(back * 3.2 + ax * 2.6) - 0.5) * 2.0;          // side branches slanting back
        float twig = smoothstep(0.86, 0.97, 1.0 - br * 0.9) * step(ax, wid) * smoothstep(0.0, 0.06, ax);
        float rid = smoothstep(0.7, 0.85, qa_r(float2(lq.x * 6.0, lq.y * 3.0) / sz + 2.0)) * step(ax, wid);
        float fr = max(max(spine, twig), rid * 0.8) * fade;
        qm_over(P, qa_iceCol(v, 0.8), fr * a);
        float2 sg = c.p * 5.0;
        float gl = q_fillA(length(frac(sg) - 0.5) / 5.0 - qm_w(0.014)) * step(0.93, q_hash(floor(sg) + 1.7)) * step(ax, wid) * fade;
        qm_over(P, qa_iceCol(v, 0.95), gl * a);
    }
    // shed frost shards drifting back from the head and tumbling (head-relative: the trail API has no world anchor)
    [branch] if (sec < 0.5)
    {
        [loop] for (int j = 0; j < 4; j++)
        {
            float ph = frac(tm * 1.5 + j * 0.25);
            float2 hh = q_hash2(float2(j, floor(tm * 1.5 + j * 0.25)));
            float2 pos = float2((hh.x - 0.5) * 0.7 * sz, -(1.4 + 2.0 * ph) * sz);
            float2 fq = q_rot(lq - pos, ph * 6.0 * (hh.y - 0.5));
            float df = qm_sdTriangle(fq, 0.05 * sz, 0.16 * sz);
            qm_over(P, qa_iceCol(v, hh.y > 0.5 ? 0.75 : 0.35), q_fillA(df) * (1.0 - ph) * a);
        }
    }
    // the javelin: point (y 0.1 .. 0.55) and shaft (y 0.1 .. -1.5), half-width 0.17 at the shoulder
    float2 hq = lq / sz;
    float dPt = qm_sdTriangle(float2(hq.y - 0.1, hq.x), 0.23, 0.55);
    float dSh = qm_sdTriangle(float2(0.1 - hq.y, hq.x), 0.23, 2.0);
    float d = min(dPt, dSh) * sz;
    float lit = step(hq.x, 0.012 * sin(hq.y * 9.0));
    float facet = frac(hq.y * 2.2 - abs(hq.x) * 3.0);                      // oblique facet bands along the shaft
    float x = lit > 0.5 ? (hq.y > 0.1 ? 0.84 : 0.62 + 0.14 * step(0.5, facet)) : (hq.y > 0.1 ? 0.4 : 0.22 + 0.1 * step(0.5, facet));
    qa_outline(P, d, 0.6 * a, float3(0.1, 0.14, 0.3));
    qm_over(P, qa_iceCol(v, x), q_fillA(d) * a);
    qm_over(P, qa_iceCol(v, 0.1), q_fillA(abs(hq.y - 0.1) * sz - 0.45 * q_px()) * q_fillA(d) * a * 0.7);   // shoulder seam
    float seam = abs(facet - 0.5) * sz / 2.2;
    qm_over(P, qa_iceCol(v, lit > 0.5 ? 0.45 : 0.08), q_fillA(seam - 0.4 * q_px()) * step(hq.y, 0.08) * q_fillA(d) * a * 0.6);
    float spec = q_strokeA(d + 0.6 * q_px(), 0.5 * q_px()) * step(hq.x, 0.0) * step(-0.4, hq.y);
    qm_over(P, qa_iceCol(v, 0.97), spec * a);
    qm_emit(P, qa_iceCol(v, 0.7), 0.15 * a * exp(-max(d, 0.0) / 0.12));
}
// REFRACT: inside ice the map shifts along the prism axis (about 2 px)
float2 qa_ice_refract(QmCtx c, float dens) { return normalize(c.dir + float2(1e-5, 0.0)) * 0.03 * smoothstep(0.4, 0.8, dens); }

// ================================================================================================ 3 WATER
// Silhouette: rounded heads, capsule streams, splash crowns, teardrop drops. Body colour you can see through, a lit and
// a dark side, foam on the crest, droplets on ballistic arcs that hang before they fall, caustics and ripples below.
// natural water is pushed 15 degrees towards blue (away from the teal of the Qud map floor, contract own-hue test)
float3 qa_waterCol(int v, float x) { float3 c = qa_ramp(2, v, x); return v == QV_NATURAL ? q_hue(c, 0.26 * (1.0 - smoothstep(0.8, 1.0, x))) : c; }
float qa_waterAlpha(int v) { return v == QV_DEMONIC ? 0.85 : (v == QV_JADE ? 0.5 : 0.68); }
// a droplet: round head, short tail against the velocity; 1 px highlight to the upper left
void qaW_drop(float2 p, float2 pos, float2 vel, float r, int v, float a, inout QmPaint P)
{
    float2 tl = pos - normalize(vel + float2(0.0, 1e-4)) * r * 2.2;
    float d = min(length(p - pos) - r, q_sdSeg(p, pos, tl) - r * 0.35);
    float cov = q_fillA(d) * a;
    qa_outline(P, d, 0.3 * a, float3(0.2, 0.35, 0.45));
    qm_over(P, qa_waterCol(v, 0.55), cov);
    qm_over(P, qa_waterCol(v, 0.97), q_fillA(length(p - pos - QA_LIGHT * r * 0.45) - max(r * 0.3, 0.6 * q_px())) * cov);
}
// one stream lane of a flowing body: capsule "water snakes" travelling along the flow (y), each with a fat rounded
// head that curls sideways and a tapering tail; returns the distance, u (0 tail .. 1 head) and the head distance
float qaW_lane(float2 q, float xc, float r0, float Ls, float V, float tm, float ph, out float u, out float dHead)
{
    float g = (q.y - V * tm) / Ls + ph;
    float n = floor(g); u = frac(g);
    float hc = q_hash1(n * 3.1 + ph * 17.0);
    float curl = (hc - 0.5) * 2.0 * r0 * 1.6 * u * u;                    // the head hooks sideways (wave curl)
    float x = q.x - xc - curl;
    float r = r0 * (0.35 + 0.65 * smoothstep(0.0, 0.75, u)) * (0.8 + 0.4 * hc);
    float yh = (n + 0.88 - ph) * Ls + V * tm;                              // head centre along y
    dHead = length(float2(q.x - xc - (hc - 0.5) * 2.0 * r0 * 1.6 * 0.77, (q.y - yh) * 0.85)) - r0 * (0.8 + 0.4 * hc) * 1.05;
    float dBody = max(abs(x) - r, -(u - 0.04) * Ls);
    dBody = u > 0.88 ? 1e3 : dBody;
    return min(dBody, dHead);
}
// BODY (round 2): a flowing liquid mass. A blue body (opaque enough to own its hue) whose surface is a set of
// CONTINUOUS CURRENTS: contour bands of two noise fields advected along the flow at different speeds, so currents of
// varied width merge, split and slide (no repeated capsule); each current has a lit crest side, a mid body and a dark
// TROUGH; a FOAM CREST (a broken wave front) travels along the flow across the whole body with a dark trough behind it;
// a faint caustic web in the deep part; broken foam on the leading edge of the shape.
void qa_water_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.02) return;
    float tm = qa_tm(c), calm = Q_CALM;
    int v = c.variant;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    float V = lerp(1.0, 0.25, calm);
    float lob = qa_n(float2(q.x * 1.4, q.y * 1.1 - tm * 0.9 * V) + c.seed * 0.1) - 0.5;
    float F = D + lob * 0.4 + qa_sil(q, c.seed, float2(0.0, -0.12 * tm * V), 1.0);
    float dd = (0.45 - F) * 0.7;
    float cov = q_fillA(dd) * a;
    [branch] if (cov <= 0.0 && dd > 0.2) return;
    float depth = smoothstep(0.45, 1.0, F);
    qa_outline(P, dd, 0.4 * a, float3(0.08, 0.16, 0.3));
    qm_over(P, qa_waterCol(v, 0.28 - 0.06 * depth), cov * (qa_waterAlpha(v) + 0.2));
    // currents: contour bands of a flow-advected field (stretched along the flow, warped across it)
    float sw = 0.25 * sin(q.y * 0.9 - tm * 1.3 * V);
    float n1 = qa_n(float2((q.x + sw) * 1.25, (q.y - 1.9 * tm * V) * 0.32) + c.seed * 0.01);
    float n2 = qa_n(float2((q.x - sw) * 2.2 + 5.0, (q.y - 2.8 * tm * V) * 0.5));
    float f = n1 * 0.7 + n2 * 0.3;
    float b = frac(f * 3.6);
    float crest = smoothstep(0.0, 0.08, b) * (1.0 - smoothstep(0.3, 0.42, b));       // a current's lit body
    float trough = smoothstep(0.55, 0.68, b) * (1.0 - smoothstep(0.9, 1.0, b));      // the dark trough between currents
    qm_over(P, qa_waterCol(v, 0.1), trough * cov * 0.55);
    qm_over(P, qa_waterCol(v, 0.5 + 0.1 * depth), crest * cov * 0.8);
    float lip = (1.0 - smoothstep(0.0, 0.05, abs(b - 0.06))) * cov;                   // the current's lit leading edge
    qm_over(P, qa_waterCol(v, 0.78), lip * 0.8);
    // travelling foam crest (a broken wave front) and the trough behind it
    float fc = frac((q.y - 1.25 * tm * V) / 2.4 + 0.35 * (n1 - 0.5) + c.seed * 0.01);
    float br = step(0.4, qa_n(float2(q.x * 3.2, q.y * 3.2 - tm * 4.0 * V)));
    float foam = smoothstep(0.84, 0.87, fc + 0.04 * sin(q.x * 3.0)) * (1.0 - smoothstep(0.95, 0.99, fc));
    qm_over(P, qa_waterCol(v, 0.08), smoothstep(0.66, 0.8, fc) * (1.0 - smoothstep(0.84, 0.88, fc)) * cov * 0.4);
    qm_over(P, qa_waterCol(v, 0.95), foam * br * cov * 0.9);
    // caustic web in the deep body
    float cw = abs(sin(Q_TAU * qn_warp(q * 0.3, float2(0.0, -tm * 0.08 * V), 0.6)));
    qm_over(P, qa_waterCol(v, 0.72), smoothstep(0.08, 0.0, cw) * cov * 0.25 * depth * (1.0 - crest));
    // broken foam on the leading edge of the whole body
    float front = saturate(0.5 + 0.7 * dot(normalize(c.p + float2(1e-4, 0.0)), normalize(c.dir + float2(1e-5, 0.0))));
    float rimF = q_fillA(dd) * (1.0 - q_fillA(dd + qm_w(0.04)));
    float brk = step(0.45, qa_n(float2(q.x * 5.0, q.y * 5.0 - tm * 2.0 * V)));
    qm_over(P, qa_waterCol(v, 0.95), rimF * brk * front * a * 0.8);
}
// PARTICLES: droplets on ballistic arcs (launched up and out, hanging at the top, falling) and ripple rings below them
void qa_water_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    // round 4b (R2 water: "the particles panel is empty"): each drop is also looked up from the cell BELOW (a drop rises
    // out of its own cell, and was clipped there), drifts less sideways so it stays in its column, is larger (2-3 px
    // radius) and lives exactly one flight; its landing ripple is drawn in its own cell
    float cs = 1.2;
    float2 idc = floor(c.p / cs);
    [unroll] for (int j = 0; j < 2; j++)
    {
        float2 id = idc + float2(0.0, j);
        float h = q_hash(id + c.seed);
        float on = step(h, sec > 0.5 ? 0.35 : 0.7);
        float2 o = q_hash2(id + 7.3);
        float2 v0 = float2((o.y - 0.5) * 0.5, -2.6 - o.x);
        float g = 5.5;
        float tl = -2.0 * v0.y / g;                     // flight time back to the launch height
        float per = tl + 0.3 + 0.3 * o.x;               // the flight, then the ripple
        float tau = frac(tm / per + h) * per;
        float2 p0 = (id + float2(0.5, 0.85)) * cs;
        float tf = min(tau, tl);
        float2 pos = p0 + v0 * tf + float2(0.0, 0.5 * g * tf * tf);
        float2 vel = v0 + float2(0.0, g * tf);
        float life = on * smoothstep(0.0, 0.06, tau) * step(tau, tl);
        qaW_drop(c.p, pos, vel, qm_w(0.075 + 0.04 * o.y), c.variant, a * life, P);
        float land = saturate((tau - tl) / max(per - tl, 1e-3));
        float2 rq = (c.p - p0) * float2(1.0, 2.4);
        float rr = q_strokeA(length(rq) - 0.1 - 0.45 * land, qm_w(0.012));
        qm_over(P, qa_waterCol(c.variant, 0.85), rr * (1.0 - land) * step(tl, tau) * on * (1.0 - j) * a * 0.8);
    }
}
// IMPACT: ripples tighten -> crown of petals and ripples in one frame, the column shoots up -> hold with wobble ->
// strands break into droplets that hang and fall -> the wet patch and its caustics fade last
void qa_water_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = float2(c.p.x, -c.p.y) / k;
    [branch] if (abs(q.x) > 3.5 || q.y < -1.6 || q.y > 4.5) return;
    float a = c.age, calm = Q_CALM, tm = qa_tm(c);
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float2 gq = float2(q.x, q.y * 2.4);
    float gr = length(gq);
    // wet patch and caustics
    float wet = qm_win(a, 0.0, 0.2) * (1.0 - qm_win(a, 0.75, 1.0));
    float pin = q_fillA((gr - 1.7) * k) * wet * wa;
    qm_shadeMap(P, 0.35 * pin, float3(0.5, 0.66, 0.78));
    float cw = abs(sin(Q_TAU * qn_warp(gq * 0.35, float2(tm * 0.05, 0.0), 0.6)));
    qm_over(P, qa_waterCol(v, 0.8), smoothstep(0.1, 0.0, cw) * pin * 0.35);
    // ripple rings: tightening before, expanding after
    [loop] for (int r = 0; r < 3; r++)
    {
        float rr = a < 0.15 ? 1.6 * (1.0 - qm_win(a, 0.0, 0.15)) * (0.6 + 0.25 * r) : 0.3 + 2.6 * q_easeOut(qm_win(a, 0.15 + 0.07 * r, 0.75 + 0.07 * r));
        float ra = a < 0.15 ? 0.5 * qm_win(a, 0.0, 0.1) : 1.0 - qm_win(a, 0.3 + 0.07 * r, 0.8 + 0.07 * r);
        // round 2c: each ripple wobbles (radius +-12 %), varies in width and breaks in places, and its crest is the
        // bright stop (not near-white), so the rings never read as clean pale ellipses
        float angR = atan2(gq.y, gq.x);
        float nwR = qa_n(float2(angR * 2.5 + r * 4.0, tm * 0.3 + r));
        float bandD = (gr - rr * (1.0 + 0.24 * (nwR - 0.5))) * k;
        float gapR = smoothstep(0.32, 0.46, qa_n(float2(angR * 1.6 + r * 7.0, 3.0)));
        ra *= gapR;
        float wv = (0.04 + 0.07 * nwR) * (1.0 - 0.5 * qm_win(a, 0.3, 1.0));
        qm_shadeMap(P, q_fillA(abs(bandD) - wv - q_px()) * ra * wa * 0.25, float3(0.4, 0.55, 0.7));
        qm_over(P, qa_waterCol(v, 0.5), q_fillA(abs(bandD) - wv) * ra * wa * 0.75);
        float fbr = step(0.4, qa_n(gq * 3.0 + r * 5.0));
        qm_over(P, qa_waterCol(v, 0.78), q_strokeA(bandD - wv * 0.6, qm_w(0.012)) * fbr * ra * wa * 0.8);
    }
    // crown petals and column
    float up = calm > 0.5 ? qm_win(a, 0.15, 0.4) : q_easeOut(qm_win(a, 0.15, 0.3));
    float fall = qm_win(a, 0.55, 0.85);
    float H = 2.3 * up * (1.0 - 0.75 * fall) * (sec > 0.5 ? 0.55 : 1.0);
    float wob = 1.0 + 0.06 * (1.0 - calm) * sin(tm * Q_TAU * 5.0) * qm_win(a, 0.2, 0.3) * (1.0 - fall);
    [branch] if (up > 0.0 && a < 0.9)
    {
        float dB = 1e3;
        [loop] for (int i = 0; i < 5; i++)
        {
            float s = (i - 2.0) / 2.0;
            float2 b0 = float2(s * 0.55, 0.0);
            float lean = s * 0.55;
            float L = (0.75 + 0.2 * q_hash1(i + floor(c.seed))) * up * (1.0 - fall) * (1.0 - 0.2 * abs(s));
            float2 tip = b0 + float2(sin(lean), cos(lean)) * L;
            float dp = qm_smin(q_sdSeg(q, b0, tip) - 0.07 * wob, length(q - tip) - 0.12 * wob, 0.08);
            dB = qm_smin(dB, dp, 0.1);
        }
        float colTop = H;
        // the jet (round 2): a column >= 4 px wide (0.3 -> 0.2 iso half-width), wobbling, with a CROWN at its top: a
        // cup of 5 short petals that splay out and break into drops
        float sy = saturate(q.y / max(colTop, 0.1));
        float dc = abs(q.x - 0.05 * sin(q.y * 4.0 - tm * 9.0) * (1.0 - calm)) - (0.3 - 0.1 * sy) * wob;
        dc = max(dc, max(-q.y - 0.1, q.y - colTop));
        float pinch = qm_win(a, 0.45, 0.6);
        float2 headC = float2(0.0, colTop + 0.1 + 0.5 * pinch);
        float dh = length((q - headC) * float2(1.0, 0.9)) - 0.27 * wob * (1.0 - 0.5 * fall);
        dc = qm_smin(dc, dh, 0.12 * (1.0 - pinch) + 0.001);
        float cr = up * (1.0 - qm_win(a, 0.4, 0.55)) * (1.0 - sec);
        [unroll] for (int ci = 0; ci < 5; ci++)
        {
            float s5 = (ci - 2.0) / 2.0;
            float la = s5 * (0.5 + 0.5 * cr);
            float2 cb = float2(s5 * 0.12, colTop - 0.05);
            float2 ct = cb + float2(sin(la), cos(la)) * 0.55 * cr;
            dc = qm_smin(dc, min(q_sdSeg(q, cb, ct) - 0.07, length(q - ct) - 0.09), 0.06);
        }
        float bowl = qm_sdEllipse(q - float2(0.0, 0.02), float2(1.25, 0.22));
        float d = qm_smin(qm_smin(dB, dc, 0.12), bowl, 0.12) * k;
        float cov = q_fillA(d) * wa;
        float lit = step(q.x + 0.15 * q.y, 0.0);
        qa_outline(P, d, 0.35 * wa, float3(0.15, 0.3, 0.42));
        qm_over(P, qa_waterCol(v, lit > 0.5 ? 0.6 : 0.36), cov * (qa_waterAlpha(v) + 0.15));
        // foam crest on the upper-left of every head and the column
        float foam = q_fillA(d) * (1.0 - q_fillA(d + qm_w(0.035))) * step(0.0, -dot(normalize(q - float2(0.0, 0.2 * H) + 1e-4), QA_LIGHT) * -1.0 + 0.3);
        qm_over(P, qa_waterCol(v, 0.97), foam * wa * 0.9);
        qm_over(P, qa_waterCol(v, 0.8), q_strokeA(q.x + 0.06, qm_w(0.012)) * cov * step(0.1, q.y) * step(q.y, colTop) * 0.5);
    }
    // droplets thrown from the crown and the column top: ballistic, hanging, falling
    [branch] if (a > 0.15 && calm < 0.5)
    {
        float tau = (a - 0.17) * 1.4;
        [loop] for (int j = 0; j < 10; j++)
        {
            float2 hh = q_hash2(float2(j * 1.7, floor(c.seed) + 3.0));
            float s = hh.x * 2.0 - 1.0;
            float2 p0 = float2(s * 0.9, 0.5 + 0.8 * hh.y);
            float2 v0 = float2(s * 2.4, 2.8 + 1.5 * hh.y);
            float hang = 1.0 - 0.3 * exp(-pow((tau - 0.45) * 5.0, 2.0));
            float2 pos = p0 + v0 * tau * hang - float2(0.0, 4.8 * tau * tau);
            float2 vel = v0 - float2(0.0, 9.6 * tau);
            float life = step(0.0, tau) * (1.0 - qm_win(a, 0.85, 1.0)) * step(-0.8, pos.y);
            qaW_drop(q * k, pos * k, float2(vel.x, -vel.y), qm_w(0.045 * k + 0.02 * hh.y * k), v, life * wa, P);
        }
    }
}
// GROUND (round 2): a PUDDLE that owns its edge: a lobed main pool plus satellite puddles (a low-frequency field
// pulled in towards the border, so the outer edge is irregular with dry gaps); a bright raised MENISCUS line just inside
// the waterline and a dark wet halo just outside it; a body you can see into, a caustic web, a few irregular ripples
// born at hashed times and places.
void qa_water_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = inside * min(w, 1.0);
    int v = c.variant;
    float sc = max(c.scale, 1.0);
    float2 gq = float2(c.p.x, c.p.y * 1.5);
    float rr = length(c.p) / sc;
    float pf = qa_n(gq * 0.45 + c.seed * 0.017) + 0.12 * (qa_n(gq * 1.6 + 4.0) - 0.5) + 0.6 * (0.6 - rr);
    float pool = smoothstep(0.5, 0.52, pf) * a;
    float wetH = smoothstep(0.44, 0.5, pf) * (1.0 - pool) * a;                 // damp halo outside the waterline
    qm_shadeMap(P, wetH * 0.45, float3(0.1, 0.18, 0.26));
    qm_over(P, qa_waterCol(v, 0.3 + 0.1 * qa_n(gq * 0.8 + tm * 0.1)), pool * (qa_waterAlpha(v) + 0.1) * (1.0 - 0.4 * sec));
    float cw = abs(sin(Q_TAU * qn_warp(gq * 0.3, float2(tm * 0.06, tm * 0.03), 0.7)));
    float cw2 = abs(sin(Q_TAU * qn_warp(gq * 0.47 + 3.0, float2(-tm * 0.05, tm * 0.04), 0.5)));
    qm_over(P, qa_waterCol(v, 0.72), max(smoothstep(0.09, 0.0, cw), 0.7 * smoothstep(0.07, 0.0, cw2)) * pool * 0.45);
    // meniscus: a bright raised line just inside the waterline, darker just below it
    float men = (1.0 - smoothstep(0.0, 0.012, abs(pf - 0.527))) * a;
    qm_over(P, qa_waterCol(v, 0.12), (1.0 - smoothstep(0.0, 0.012, abs(pf - 0.512))) * a * 0.7);
    qm_over(P, qa_waterCol(v, 0.86), men * (0.6 + 0.4 * step(0.4, qa_n(gq * 5.0 + tm * 0.4))));
    // sparse ripples (inside the pool only): each cell fires at its own hashed moments, at a new jittered spot every time
    float2 cell = float2(2.6, 2.6);
    [unroll] for (int k = 0; k < 2; k++)
    {
        float2 g = gq / cell + (k == 1 ? float2(0.5, 0.5) : float2(0.0, 0.0));
        float2 id = floor(g);
        float h = q_hash(id + c.seed + k * 9.0);
        float per = 2.0 + 1.6 * h;
        float cyc = tm / per + h * 5.0;
        float n = floor(cyc), ph = frac(cyc) / 0.45;                  // active for 45 % of the cycle
        float fire = step(q_hash(id + n * 1.7 + k), sec > 0.5 ? 0.25 : 0.55) * step(ph, 1.0);
        float2 rc = (id + 0.25 + 0.5 * q_hash2(id + n * 3.1 + k)) * cell - (k == 1 ? cell * 0.5 : float2(0.0, 0.0));
        float2 rv = gq - rc;
        float wob = 1.0 + 0.12 * (qa_n(normalize(rv + 1e-4) * 2.0 + n) - 0.5);
        float rr2 = length(rv * float2(1.0, 1.15)) * wob;
        float R0 = 0.12 + 1.0 * q_easeOut(saturate(ph));
        float ring = q_strokeA(rr2 - R0, qm_w(0.018)) + 0.6 * q_strokeA(rr2 - R0 * 0.62, qm_w(0.014));
        qm_over(P, qa_waterCol(v, 0.8), ring * fire * (1.0 - saturate(ph)) * pool * 0.85);
    }
}
// RIM (round 2): a BREAKING-WAVE band round the border. The body band varies 2:1 and more in width and thins to gaps at
// 2-4 places; a dark under-stroke; wave CRESTS travel along it, each rising outward as a lip that leans forward, curls,
// carries foam on its tip and throws spray drops out beyond the band as it breaks; a dark trough on the inner side.
void qa_water_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -1.1 || d > 0.7) return;
    float tm = qa_tm(c) * lerp(1.0, 0.5, Q_CALM), a = min(w, 1.0);
    int v = c.variant;
    float2 pl = q_polar(c.p);
    float R = max(pl.x + d, 0.5);
    float u = pl.y * R;
    float o = -d;                                                   // outward distance from the border
    float gap = smoothstep(0.25, 0.55, qa_n(float2(pl.y * 2.2 + 3.0, c.seed * 0.01)));   // thin spans / gaps
    float wmG;
    float gmG = qa_rimGap(pl.y, c.seed, wmG);                       // round 4: 3 real gaps, width >= 2:1
    float hw = (0.07 + 0.17 * gap) * (0.85 + 0.3 * qa_n(float2(u * 1.2 - tm * 0.8, 1.0))) * wmG - 0.12 * (1.0 - gmG);
    a *= saturate(gmG * 3.0);
    // travelling crests: period 1.5 iso along the border, speed 1.1 iso/s
    float Lc = 2.1;
    float cyc = (u - 1.1 * tm) / Lc;
    float ci = floor(cyc), ph = frac(cyc);
    float hc = q_hash1(ci * 3.7 + floor(c.seed));
    float Hc = (0.22 + 0.32 * hc) * gap;
    float lean = 1.2 * smoothstep(0.35, 0.85, ph);                  // the lip leans forward (along +u) as it rises
    float phs = frac(cyc + lean * max(o - hw, 0.0) * max(o - hw, 0.0) * 4.0 / Lc);
    float lipS = Hc * pow(saturate(sin(Q_PI * smoothstep(0.08, 0.92, phs))), 0.6) * smoothstep(0.0, 0.3, ph + 0.2);
    float top = hw + lipS;
    float bd = max(abs(o - 0.5 * (top - hw)) - 0.5 * (top + hw), -1e3);
    float cov = q_fillA(bd) * a;
    qm_underStroke(P, bd, 0.06, 0.55 * a, float3(0.03, 0.08, 0.16));
    qm_over(P, qa_waterCol(v, 0.12), (1.0 - smoothstep(0.0, 0.25, -o - hw)) * step(o, -hw) * 0.35 * a);   // inner trough
    float lit = step(0.0, o);
    qm_over(P, qa_waterCol(v, lit > 0.5 ? 0.55 : 0.32), cov * (qa_waterAlpha(v) + 0.2));
    qm_over(P, qa_waterCol(v, 0.75), q_strokeA(o - hw * 0.3, qm_w(0.012)) * cov * 0.6);    // current line
    // foam on the lip tip and along the outer edge of tall spans
    float foamTip = q_fillA(bd) * (1.0 - q_fillA(bd + qm_w(0.05))) * step(hw * 0.5, o) * step(0.35, qa_n(float2(u * 5.0 - tm * 3.0, o * 4.0)));
    qm_over(P, qa_waterCol(v, 0.96), foamTip * a * (0.4 + 0.6 * smoothstep(0.3, 0.7, ph)));
    // spray: 3 drops thrown off each breaking crest
    [branch] if (ph > 0.7 && Q_CALM < 0.5)
    {
        float sp = (ph - 0.7) / 0.3;
        [unroll] for (int k = 0; k < 3; k++)
        {
            float2 hk = q_hash2(float2(ci * 1.3 + k, 5.0));
            float du = u - (ci + 0.75) * Lc - 1.1 * tm - (0.15 + 0.4 * hk.x) * sp;
            float dn = o - (hw + Hc * (0.8 + 0.6 * hk.y * sp) - 0.6 * sp * sp);
            float dd = length(float2(du, dn)) - qm_w(0.04 + 0.02 * hk.y);
            float al = q_fillA(dd) * a * (1.0 - sp);
            qm_over(P, qa_waterCol(v, 0.7), al);
        }
    }
}
// TRAIL: a stream of water >= 4 px wide: a fat rounded head and a long body that tapers slowly, sways, two-tone
// (lit upper side), current dashes flowing back, a broken foam crest along the upper edge and at the head, droplets
// shed behind
void qa_water_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.2 || lq.y > 0.8) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    float sec = qa_sec(w);
    int v = c.variant;
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float back = -lq.y;
    float r = sz * (0.16 + 0.17 * exp(-max(back, 0.0) * 1.2)) * (0.45 + 0.55 * saturate(1.0 - back / (5.0 * sz)));
    r = max(r, 0.15 * sz * saturate(1.0 - back / (5.5 * sz)) + 0.02);
    float sway = 0.14 * sz * sin(back * 2.2 - tm * 7.0) * saturate(back);
    float d = back > 0.0 ? abs(lq.x - sway) - r : 1e3;
    d = back > 5.5 * sz ? 1e3 : d;
    d = min(d, length(lq * float2(1.0, 0.9)) - 0.36 * sz);
    float cov = q_fillA(d) * a;
    qa_outline(P, d, 0.4 * a, float3(0.14, 0.28, 0.42));
    float lit = step(lq.x - sway, -0.03 * sz);
    qm_over(P, qa_waterCol(v, lit > 0.5 ? 0.6 : 0.36), cov * (qa_waterAlpha(v) + 0.15));
    qm_over(P, qa_waterCol(v, 0.82), q_strokeA(lq.x - sway + r * 0.4, qm_w(0.014)) * step(0.5, frac(back * 1.3 - tm * 3.0)) * cov * 0.7);
    // foam: broken crest along the upper (lit) edge and a cap on the head
    float edgeBand = q_fillA(d) * (1.0 - q_fillA(d + qm_w(0.05)));
    float upper = step(lq.x - sway, 0.0);
    float br = step(0.38, qa_n(float2(back * 4.0 + tm * 3.0, lq.x * 3.0)));
    float headCap = step(-0.1 * sz, lq.y);
    qm_over(P, qa_waterCol(v, 0.96), edgeBand * max(upper * br, headCap) * a);
    // shed droplets
    [branch] if (sec < 0.5)
    {
        [loop] for (int j = 0; j < 5; j++)
        {
            float age = frac(tm * 1.2 + j * 0.2);
            float2 hh = q_hash2(float2(j, floor(tm * 1.2 + j * 0.2)));
            float2 pos = float2((hh.x - 0.5) * 0.9 * sz + (hh.x - 0.5) * age * 1.4, -0.6 * sz - age * 2.2 * sz);
            float2 pw = qa_world(pos, c.dir) + float2(0.0, 2.0 * age * age);
            qaW_drop(c.p, pw, float2(0.0, 1.0), qm_w(0.05 * sz), v, a * (1.0 - age), P);
        }
    }
}
// REFRACT: the floor bends under the liquid body (strongest where it is thick)
float2 qa_water_refract(QmCtx c, float dens)
{
    float2 f = qa_fl(c.p * 0.8 + c.t * 0.15);
    return f * 0.045 * smoothstep(0.2, 0.8, dens);
}

// ================================================================================================ 4 WIND
// Silhouette: combed curved streamlines of unequal length, pointed at both ends, at three speeds (parallax); crescent
// blades; spiralling dust and leaf debris; cloud-scroll curls. Mostly translucent; read by motion.
// natural wind is pushed 15 degrees towards jade (away from the teal of the Qud map floor)
float3 qa_windCol(int v, float x) { float3 c = qa_ramp(3, v, x); return v == QV_NATURAL ? q_hue(c, -0.26) : c; }
// dust colour: the ramp mixed with ochre grit; the other variants keep more of their own ramp (round 2: own hue, not teal)
// round 4b (shared variant-hue method): off the natural variant the dust sits 0.18 higher on the ramp, so a translucent
// gust over the teal floor carries the variant's hue instead of a darkened teal
float3 qaWi_dust(int v, float x, float k) { return lerp(qa_windCol(v, v == QV_NATURAL ? x : min(x + 0.18, 0.75)), float3(0.64, 0.52, 0.33), v == QV_NATURAL ? k : k * 0.35); }
// streak field in a flow frame (q.x across, q.y along the flow): three parallax bands of lens-shaped dashes
void qaWi_streaks(float2 q, float t, float D, int v, float a, float seed, inout QmPaint P)
{
    [loop] for (int b = 0; b < 3; b++)
    {
        float fb = b;
        float sp = 0.36 - 0.07 * fb, spd = 3.0 * (1.0 + 0.6 * fb) * lerp(1.0, 0.4, Q_CALM), L = 1.7 - 0.4 * fb;
        float al = (0.5 - 0.13 * fb) * a;
        float xx = q.x + 0.3 * sin(q.y * 0.7 + fb * 1.3 + t * 0.4) + 0.12 * fb;
        float row = floor(xx / sp);
        float vx = (frac(xx / sp) - 0.5) * sp;
        float u = (q.y - spd * t) / L + q_hash1(row * 3.7 + fb * 11.0 + seed) * 7.0;
        float seg = floor(u);
        float f = frac(u);
        float duty = 0.62;
        float s = saturate(f / duty);
        float on = step(f, duty) * step(q_hash(float2(row, seg) + fb * 5.0 + seed), 0.55 * saturate(D * 1.6));
        float hw = qm_w(0.03 - 0.006 * fb) * (1.0 - (2.0 * s - 1.0) * (2.0 * s - 1.0));
        float d = abs(vx) - hw;
        float cov = q_fillA(d) * on * al;
        qm_over(P, qa_windCol(v, 0.42 + 0.18 * fb), cov);
        if (b == 0) qm_over(P, qa_windCol(v, 0.78), cov * step(0.6, s) * step(vx, 0.0));
    }
}
// a leaf (almond with a midrib), local frame, tumbling
void qaWi_leaf(float2 p, float2 pos, float ang, float len, float3 col, float a, inout QmPaint P)
{
    float2 lq = q_rot(p - pos, -ang);
    float fl = 0.55 + 0.45 * abs(cos(ang * 1.7));                       // tumbling: the leaf foreshortens as it turns
    float d = qm_sdVesica(float2(lq.y / fl, lq.x), len, len * 0.4) * fl;
    float cov = q_fillA(d) * a;
    qa_outline(P, d, 0.55 * a, float3(0.12, 0.11, 0.07));      // round 4b: a 1.5 px outer edge (the under-stroke was a 6 px dark sleeve)
    qm_over(P, col * (lq.y > 0.0 ? 1.08 : 0.62), cov);                   // two-tone: lit and shaded half
    qm_over(P, col * 0.45, q_strokeA(lq.y, 0.4 * q_px()) * step(abs(lq.x), len * 0.8) * cov * 0.8);   // midrib
}
// a grit grain >= 3 px: an angular two-tone pebble, tumbling
void qaWi_grit(float2 p, float2 pos, float ang, float r, int v, float a, inout QmPaint P)
{
    float2 lq = q_rot(p - pos, ang);
    float d = qm_sdRhombus(lq, float2(r * 1.2, r * 0.85));
    float cov = q_fillA(d) * a;
    // round 4b: a thinner, lighter under-edge (it was wider than the grain: a dark teal halo), and the grain keeps its
    // variant's hue off the natural variant (ochre 30 %, was 65 %)
    qa_outline(P, d, 0.5 * a, float3(0.12, 0.1, 0.07));
    float3 g = lerp(qa_windCol(v, v == QV_NATURAL ? 0.15 : 0.4), float3(0.62, 0.5, 0.3), v == QV_NATURAL ? 0.65 : 0.3);
    qm_over(P, g * (lq.x + lq.y < 0.0 ? 1.25 : 0.7), cov);
}
// SPARSE streamlines in a flow frame (q.x across, q.y along the flow, flowing towards +y): two parallax bands of lanes
// `sp0` apart; each lane is a chain of long lens strokes (2.6-3.8 cells) separated by long gaps, only half of them
// present, bent by a slow sine; the strokes ride the flow; a leaf or a grit grain rides the leading end of many strokes.
// Reduced motion: the stroke phase is frozen (static combed lines), only the debris drifts slowly.
void qaWi_lines(float2 q, float t, float D, int v, float a, float seed, float sp0, inout QmPaint P)
{
    float ts = t * (1.0 - Q_CALM);
    float3 leaf = v == QV_HOLY ? float3(0.95, 0.86, 0.6) : (v == QV_DEMONIC ? float3(0.45, 0.08, 0.06) : float3(0.8, 0.55, 0.2));
    [unroll] for (int b = 0; b < 2; b++)
    {
        float fb = b;
        float sp = sp0 * (1.0 + 0.4 * fb);
        float spd = 3.0 + 2.4 * fb;
        float L = 5.2 + 2.0 * fb;
        float xx = q.x + 0.5 * sin(q.y * 0.38 + fb * 2.0 + ts * 0.3) + 0.2 * sin(q.y * 0.9 + fb) + fb * sp * 0.5;
        float row = floor(xx / sp);
        float hr = q_hash1(row * 3.7 + fb * 11.0 + seed);
        float vx = (frac(xx / sp) - 0.5) * sp;
        float u = (q.y - spd * ts) / L + hr * 7.0;
        float seg = floor(u), f = frac(u);
        float duty = 0.58;
        float s = saturate(f / duty);
        float on = step(f, duty) * step(q_hash(float2(row, seg) + fb * 5.0 + seed), 0.6 * saturate(D * 1.6));
        // a tapered body 2-3 px wide (thickest just behind the leading end), in the body stop; the bright stop only on the
        // leading third; a dark under-stroke so the stroke reads on any ground
        float prof = pow(saturate(sin(Q_PI * pow(s, 1.6))), 0.6);
        float hw = max(0.055 - 0.012 * fb, (1.25 - 0.25 * fb) * q_px()) * prof;
        float d = abs(vx) - hw;
        float cov = q_fillA(d) * on * a * (0.92 - 0.2 * fb);
        qa_outline(P, d, 0.4 * on * a * prof, float3(0.1, 0.12, 0.1));    // round 4b: a 1.5 px outer edge, not a 6 px sleeve
        // round 4 (R3 wind): the strokes are DUST-GREY air, not green blades (the jade only tints them; 60 % grey-beige
        // in the natural variant, 20 % in the others)
        float gk = v == QV_NATURAL ? 0.6 : 0.2;
        qm_over(P, lerp(qa_windCol(v, 0.42 + 0.1 * fb), float3(0.56, 0.54, 0.48), gk), cov);
        qm_over(P, lerp(qa_windCol(v, 0.72), float3(0.74, 0.71, 0.63), gk), cov * smoothstep(0.66, 0.72, s) * step(vx, 0.25 * hw));
        // debris on the leading end of the stroke
        float yd = (seg - hr * 7.0 + duty * 0.9) * L + spd * ts;
        float2 dq = float2(vx, q.y - yd);
        float hd = q_hash(float2(row * 1.3, seg) + fb * 2.0 + seed);
        float don = step(q_hash(float2(row, seg) + fb * 5.0 + seed), 0.55 * saturate(D * 1.6)) * step(hd, 0.75);
        [branch] if (don > 0.0 && abs(dq.y) < 0.4)
        {
            float tum = (t * (5.0 + 4.0 * hd) + hd * 9.0) * (1.0 - Q_CALM);
            [branch] if (hd < 0.1) qaWi_leaf(dq, float2(0.0, 0.0), tum, 0.26, leaf, a * don, P);   // round 4: leaves ~13 % of the debris (was 53 %)
            else qaWi_grit(dq, float2(0.0, 0.0), tum, 0.075, v, a * don, P);
        }
    }
}
// BODY (round 2): a DUST-LADEN GUST BAND. A streaky dust mass advected along the flow (stretched noise, ochre-grey with
// the wind's hue, lit on its leading side, darker in its lower layers; opaque enough to give the gust mass), torn into
// sheets with gaps; over it the sparse long tapered streamlines with leaves and grit riding their leading ends.
// Reduced motion: the dust and the stroke phase are frozen (a static combed gust).
void qa_wind_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.02) return;
    float tm = qa_tm(c), tf = tm * (1.0 - Q_CALM);
    int v = c.variant;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    // round 2c: the gust owns its outline: streaks elongated along the flow fray the box's top and bottom into ragged
    // streak ends, and a slow swell / bite field moves its sides (frozen in reduced motion)
    float strE = qa_n(float2(q.x * 2.2, (q.y - tf * 3.2) * 0.22) + 21.0);
    D = saturate(D + 0.45 * qa_sil(q, c.seed, float2(0.0, -0.3 * tf), 1.0)) * smoothstep(0.3, 0.55, strE + 0.55 * (D - 0.5));
    [branch] if (D <= 0.02) return;
    float2 dq = float2(q.x * 1.5 + 0.4 * sin(q.y * 0.6 - tf * 1.1), (q.y - tf * 3.2) * 0.3);
    float n1 = qa_n(dq + c.seed * 0.01), n2 = qa_n(dq * 2.3 + 9.0);
    float sheet = smoothstep(0.5, 0.62, n1 * 0.75 + n2 * 0.25 + 0.15 * (D - 0.5));
    float3 dust = qaWi_dust(v, 0.3, 0.45);
    float lit = smoothstep(0.5, 0.75, n2);
    qm_shadeMap(P, sheet * D * a * 0.12, float3(0.3, 0.28, 0.22));
    qm_over(P, dust * lerp(0.72, 1.15, lit), sheet * D * a * 0.8);
    qm_over(P, qa_windCol(v, 0.45), smoothstep(0.66, 0.8, n1) * D * a * 0.6);
    qaWi_lines(q, tm, D, v, a, c.seed, sec > 0.5 ? 1.0 : 0.62, P);
}
// PARTICLES: leaves and grit spiralling around the region centre (angular speed grows inward), tumbling
void qa_wind_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c) * (1.0 - Q_CALM);   // round 3 (R2 cross-cutting 10): orbit and tumble frozen in reduced motion
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    float2 pl = q_polar(c.p);
    float ring = floor(pl.x / 0.55);
    float om = 2.4 / (0.6 + ring * 0.35);
    float th = pl.y - om * tm;
    float n = max(floor(Q_TAU * (ring + 0.5) * 0.55 / 0.9), 3.0);
    float seg = Q_TAU / n;
    float idx = floor(th / seg);
    float h = q_hash1(idx * 1.3 + ring * 17.0 + c.seed);
    [branch] if (h > (sec > 0.5 ? 0.3 : 0.6)) return;
    float ang = (idx + 0.5) * seg + om * tm;
    float rr = (ring + 0.5) * 0.55 + 0.1 * sin(tm * 3.0 + h * 6.0);
    float2 pos = rr * float2(cos(ang), sin(ang));
    float3 leaf = c.variant == QV_HOLY ? float3(0.95, 0.86, 0.6) : (c.variant == QV_DEMONIC ? float3(0.45, 0.08, 0.06) : float3(0.8, 0.55, 0.2));
    [branch] if (h < 0.08) qaWi_leaf(c.p, pos, tm * (4.0 + 4.0 * h) + h * 6.0, 0.26, leaf, a, P);   // round 4: leaves ~13 %
    else qaWi_grit(c.p, pos, tm * (3.0 + 5.0 * h), 0.07, c.variant, a, P);
    // streaks orbiting with the debris
    float sd = abs(frac(pl.x / 0.55) - 0.5) * 0.55 - qm_w(0.012);
    float arc = step(0.55, frac(th / Q_TAU * 3.0 + ring * 0.37));
    qm_over(P, lerp(qa_windCol(c.variant, 0.5), float3(0.56, 0.54, 0.48), c.variant == QV_NATURAL ? 0.6 : 0.2), q_fillA(sd) * arc * a * 0.7);
}
// a cloud-scroll curl (xiangyun): a spiral hook and a smaller counter-hook
float qaWi_curl(float2 p, float r)
{
    float d1 = q_sdArc(p, r, 1.2, 2.2);
    float d2 = q_sdArc(p - float2(r * 0.9, -r * 0.4), r * 0.55, -2.0, 1.9);
    float d3 = length(p - float2(r * 0.25, r * 0.05)) - r * 0.28;
    return min(min(d1, d2), d3);
}
// IMPACT: two knots spin at the anchor (dust lifts) -> a whirl and its pressure ring appear in one frame -> streaks sweep
// round the vortex at three speeds, debris and leaves spiral out, cloud-scroll curls ride the ring -> the bands thin and
// lag apart, dust settles last
void qa_wind_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = c.p / k;
    [branch] if (abs(q.x) > 3.8 || abs(q.y) > 3.8) return;
    float a = c.age, calm = Q_CALM, tm = qa_tm(c);
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float2 eq = float2(q.x, q.y * 1.6);
    float2 pl = q_polar(eq);
    // dust skirt
    float dust = qm_win(a, 0.05, 0.3) * (1.0 - qm_win(a, 0.75, 1.0));
    float dn = qa_n(float2(pl.y * 2.0 + tm * 2.0, pl.x * 2.0));
    float sk = smoothstep(0.45, 0.7, dn) * smoothstep(2.8, 1.6, pl.x) * smoothstep(0.6, 1.4, pl.x) * dust;   // a ring of dust, the centre stays open
    qm_over(P, qaWi_dust(v, 0.2, 0.6), sk * 0.65 * wa);
    // knots before the release
    [branch] if (a < 0.22 && sec < 0.5)
    {
        float g = qm_win(a, 0.0, 0.2);
        [loop] for (int i = 0; i < 2; i++)
        {
            float2 kc = float2(i == 0 ? -0.5 : 0.5, 0.0) * (1.0 - g);
            float2 kp = q_polar(q - kc);
            float sp = abs(frac((kp.y + kp.x * 6.0 - tm * 14.0) / Q_TAU * 2.0) - 0.5) * kp.x * 3.0 - qm_w(0.03);
            qm_underStroke(P, sp * k, 0.03, 0.4 * step(kp.x, 0.45) * wa, float3(0.1, 0.12, 0.1));
            qm_over(P, qa_windCol(v, 0.42), q_fillA(sp * k) * step(kp.x, 0.45) * wa * 0.85);
        }
    }
    float on = qm_win(a, 0.2, 0.22);
    float fade = 1.0 - qm_win(a, 0.68, 1.0);
    [branch] if (on > 0.0)
    {
        // vortex streaks: log-spiral bands at three speeds (parallax); each band fades at its own time
        [loop] for (int b = 0; b < 3; b++)
        {
            float fb = b;
            float om = (2.4 + 1.6 * fb) * (1.0 - 0.7 * calm);
            float N = 2.0 + fb;
            float th = pl.y + om * tm + log(max(pl.x, 0.05)) * 1.6;
            float u = frac(th / Q_TAU * N + fb * 0.31);
            float arm = floor(th / Q_TAU * N + fb * 0.31);
            float alen = 1.2 + 1.4 * q_hash1(arm * 3.1 + fb);              // each ribbon ends: an OPEN spiral
            float band = abs(u - 0.5);
            float s = smoothstep(0.32, 0.0, band) * smoothstep(0.3, 0.7, pl.x) * smoothstep(alen + 0.3 * fb + 0.4, alen, pl.x);
            float sr = saturate((pl.x - 0.3) / max(alen + 0.3 * fb + 0.2, 0.1));   // 0 inner end .. 1 outer (leading) end
            float prof = pow(saturate(sin(Q_PI * pow(sr, 0.7))), 0.6);
            float wd = abs(u - 0.5) * Q_TAU / N * pl.x - max(0.075 - 0.015 * fb, 1.2 * q_px()) * prof * s;
            float fb2 = 1.0 - qm_win(a, 0.68 + 0.08 * fb, 0.9 + 0.05 * fb);
            float cov = q_fillA(wd * k) * on * fb2 * wa * (0.92 - 0.18 * fb) * step(0.02, s);
            qm_underStroke(P, wd * k, 0.03, 0.45 * on * fb2 * wa * step(0.02, s) * prof, float3(0.1, 0.12, 0.1));
            qm_over(P, qa_windCol(v, 0.4 + 0.1 * fb), cov);
            qm_over(P, qa_windCol(v, 0.72), cov * smoothstep(0.62, 0.7, sr) * step(u, 0.52));
        }
        // pressure ring with cloud-scroll curls riding it
        float R = 0.5 + 2.2 * q_easeOut(qm_win(a, 0.2, 0.6));
        float rd = abs(pl.x - R) - 0.05 * (1.0 - qm_win(a, 0.2, 0.7));
        float ra = (1.0 - qm_win(a, 0.35, 0.75)) * wa;
        float brk = smoothstep(0.4, 0.6, qa_n(float2(pl.y * 3.0, R * 2.0)));
        float3 dustC = qaWi_dust(v, 0.3, 0.5);
        qm_shadeMap(P, q_fillA(rd * k - 1.5 * q_px() - 0.03) * 0.3 * ra * brk, float3(0.3, 0.3, 0.25));
        qm_over(P, dustC, q_fillA(rd * k - 0.03) * ra * 0.7 * brk);
        [branch] if (sec < 0.5 && Q_QUALITY > 0.5)
        {
            float nc = 5.0;
            float ca = pl.y + tm * 1.5;
            float ci = floor(ca / Q_TAU * nc);
            float cang = (ci + 0.5) / nc * Q_TAU - tm * 1.5;
            float2 cp = R * float2(cos(cang), sin(cang) / 1.6);
            float dcu = qaWi_curl(q_rot(q - cp, cang + 1.57), 0.22) - max(0.035, 1.1 * q_px());
            qm_underStroke(P, dcu * k, 0.03, 0.45 * ra, float3(0.1, 0.12, 0.1));
            qm_over(P, lerp(qa_windCol(v, 0.4), float3(0.62, 0.5, 0.32), 0.35), q_fillA(dcu * k) * ra * 0.85);
        }
        // leaves and grit spiralling outward and rising
        [loop] for (int j = 0; j < 10; j++)
        {
            float2 hh = q_hash2(float2(j * 2.3, floor(c.seed)));
            float tau = (a - 0.2) * 1.5;
            float rr = 0.3 + tau * (1.4 + hh.x * 1.5);
            float ang = hh.y * Q_TAU + tm * (3.0 + hh.x * 2.0);
            float2 pos = rr * float2(cos(ang), sin(ang) / 1.6) - float2(0.0, tau * (0.8 + hh.y));   // outward AND up
            float3 leaf = v == QV_HOLY ? float3(0.95, 0.86, 0.6) : (v == QV_DEMONIC ? float3(0.45, 0.08, 0.06) : float3(0.8, 0.55, 0.2));
            float al = wa * fade * step(rr, 3.2) * step(-3.6, pos.y);
            [branch] if (j < 5) qaWi_leaf(q * k, pos * k, tm * 7.0 + hh.x * 6.0, 0.28 * k, leaf, al, P);
            else qaWi_grit(q * k, pos * k, tm * (4.0 + 3.0 * hh.y), 0.08 * k, v, al, P);
        }
    }
}
// GROUND: low gusts combing across the floor: sparse long streamlines running sideways with skittering leaves and
// grit on them, drifting dust sheets (ochre)
void qa_wind_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float tm = qa_tm(c);
    // round 2c: a streaky, ragged patch edge (static gust mask elongated along the wind), not a round disc
    float rrW = length(c.p) / max(c.scale, 1.0);
    float gm = smoothstep(0.25, 0.5, qa_n(float2(c.p.x * 0.3, c.p.y * 1.1) + 13.0 + c.seed * 0.01) + 1.3 * (0.78 - rrW));
    float sec = qa_sec(w), a = inside * gm * min(w, 1.0);
    [branch] if (a <= 0.0) return;
    float dn = qa_n(float2(c.p.x * 0.6 - tm * 1.5 * (1.0 - Q_CALM), c.p.y * 1.6));
    float sk = smoothstep(0.56, 0.72, dn);
    qm_shadeMap(P, sk * 0.1 * a, float3(0.55, 0.5, 0.4));
    qm_over(P, qaWi_dust(c.variant, 0.25, 0.6), sk * 0.6 * a);
    qaWi_lines(float2(-c.p.y * 1.5, c.p.x), tm, 0.9, c.variant, a * (sec > 0.5 ? 0.5 : 1.0), c.seed, 0.8, P);
}
// RIM: streamlines orbiting along the border and crescent blades riding it
void qa_wind_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (abs(d) > 0.95) return;
    float tm = qa_tm(c) * (1.0 - Q_CALM), a = min(w, 1.0);   // round 3: frozen in reduced motion (R2 cross-cutting 10)
    int v = c.variant;
    float2 pl = q_polar(c.p);
    float R = pl.x + d;
    float u = pl.y * R;
    // round 4 (R3 wind): no pale hairline streamlines on the rim any more; only the dust bands, which CROSS the border
    // round 3 (R2 wind, cross-cutting 4): DUST-LADEN GUST BANDS (3-5 px thick in the middle, tapered, 0.8-2.2 cells
    // long, a quarter of the slots empty) racing round the border at varied radial offsets, a dark under-edge and a lit
    // outer side; a leaf or a grit grain rides the head of each. Replaces the pale "C" crescent marks.
    float gs = 2.6;
    float uu = u - tm * 3.0;
    float gi = floor(uu / gs);
    float hg = q_hash1(gi * 1.71 + floor(c.seed));
    float L = gs * (0.3 + 0.55 * frac(hg * 7.3));
    float x0 = frac(uu / gs) * gs - (gs - L) * frac(hg * 3.1);
    float tb = saturate(x0 / L);
    float hw = max((0.07 + 0.05 * frac(hg * 5.9)) * sin(Q_PI * tb), 0.5 * q_px());
    float off = 0.05 + 0.3 * (frac(hg * 2.3) - 0.5) + 0.08 * sin(tb * 3.0 + hg * 6.0)
              + (frac(hg * 4.7) < 0.5 ? -0.75 : 0.75) * (tb - 0.5);           // round 4: each band runs in across / out across the border
    float dr = d - off;
    float dbd = abs(dr) - hw;
    float on = step(0.0, x0) * step(x0, L) * step(hg, 0.75) * a;
    qa_outline(P, dbd, 0.5 * on, float3(0.12, 0.1, 0.07));                       // round 4b: a 1.5 px outer edge
    qm_over(P, qaWi_dust(v, dr < 0.0 ? 0.72 : 0.46, 0.6), q_fillA(dbd) * on * 0.85);   // round 4: lighter dust
    float3 leaf = v == QV_HOLY ? float3(0.95, 0.86, 0.6) : (v == QV_DEMONIC ? float3(0.45, 0.08, 0.06) : float3(0.8, 0.55, 0.2));
    float2 hq = float2(x0 - L - 0.05, dr);
    [branch] if (hg < 0.1) qaWi_leaf(hq, float2(0.0, 0.0), tm * 6.0 + hg * 9.0, 0.24, leaf, on, P);   // round 4: mostly grit
    else qaWi_grit(hq, float2(0.0, 0.0), tm * 5.0 + hg * 7.0, 0.075, v, on, P);
}
// TRAIL: a crescent blade (two-circle lens, convex side forward) with a dark under-stroke and a bright edge; wake
// streamlines and grit behind it
void qa_wind_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.6 || lq.y > 0.8) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float back = -lq.y;
    float wake = saturate(1.0 - back / (5.0 * sz)) * step(0.0, back) * smoothstep(1.2 * sz, 0.2 * sz, abs(lq.x));
    qaWi_streaks(float2(lq.x, lq.y), tm * 0.5, wake, c.variant, a, c.seed + 3.0, P);
    // round 3 (R2 wind): a DUSTY GUST HEAD (the pale "C" crescent read as a jellyfish): a lumpy, churning knot of dust
    // drawn out backwards, dark under-edge, lit top, three grit grains tumbling round it
    float tmA = tm * (1.0 - Q_CALM);
    float2 hq = lq / sz;
    float hn = qa_n(float2(hq.x * 4.0 + tmA * 1.5, hq.y * 3.0 + tmA * 2.0));
    float dh = (length(float2(hq.x, (hq.y + 0.3) * lerp(0.55, 0.9, saturate(hq.y + 0.9)))) - 0.36 * (0.75 + 0.6 * hn)) * sz;
    qm_underStroke(P, dh, 0.03, 0.5 * a, float3(0.12, 0.1, 0.07));
    qm_over(P, qaWi_dust(c.variant, 0.3 + 0.4 * saturate(0.5 - hq.x * 0.8 + (hn - 0.5)), 0.6), q_fillA(dh) * a * 0.88);
    [unroll] for (int j = 0; j < 3; j++)
    {
        float ang = tmA * 5.0 + j * 2.1;
        float2 pos = float2(cos(ang) * 0.5, -0.3 + sin(ang) * 0.4) * sz;
        qaWi_grit(lq, pos, tmA * 7.0 + j, 0.07 * sz, c.variant, a, P);
    }
}
// REFRACT: the map is pushed along the flow, more on the streaks
float2 qa_wind_refract(QmCtx c, float dens)
{
    float2 q = qa_up(c);
    float s = qa_n(float2(q.x * 3.0, q.y * 0.6 - c.t * 3.0));
    return normalize(c.dir + float2(1e-5, 0.0)) * 0.035 * smoothstep(0.5, 0.8, s) * smoothstep(0.1, 0.5, dens);
}

// ================================================================================================ 5 EARTH
// Silhouette: opaque wedge slabs and stone blocks with a lit top, a body face and a dark side; dark cracks between
// them; angular chips on arcs; billowing dust. Up very fast, hard stop, slow dust. Never glowing (except molten cracks
// of the intense and demonic variants).
float3 qa_earthCol(int v, float x) { return qa_ramp(4, v, x); }
float qa_molten(int v) { return (v == QV_HOT || v == QV_DEMONIC) ? 1.0 : 0.0; }
// a stone block: rotated box with a lit top band, a dark right side, grain; d returned for outlines
float qaE_block(float2 lq, float2 hs, float h, int v, float a, inout QmPaint P)
{
    float d = q_sdBox(lq, hs);
    float cov = q_fillA(d) * a;
    [branch] if (cov > 0.0)
    {
        float top = step(hs.y - min(0.12, hs.y * 0.45), lq.y);
        float side = step(hs.x - min(0.1, hs.x * 0.35), lq.x);
        float grain = (qa_n(lq * 9.0 + h * 17.0) - 0.5) * 0.12;
        float x = top > 0.5 ? 0.78 : (side > 0.5 ? 0.18 : 0.42 + 0.12 * h);
        qm_over(P, qa_earthCol(v, x + grain), cov);
        qm_over(P, qa_earthCol(v, 0.96), q_strokeA(lq.y - hs.y + 0.5 * q_px(), 0.5 * q_px()) * cov * 0.8);
    }
    return d;
}
// an angular stone WEDGE in its frame (x across, y up from the base): sides tapering by 30-55 %, a BROKEN top made of
// two cut planes of different slopes meeting at an off-centre peak, a chipped shoulder on half of them.
// face: 0 lit front face, 1 dark side face, 2 lit top facet, 3 second top facet
float qaE_wedge(float2 lq, float W, float H, float h, out float face)
{
    float y = lq.y;
    float tap = 0.3 + 0.25 * h;
    float hw = W * (1.0 - tap * saturate(y / max(H, 1e-3)));
    float dS = (abs(lq.x) - hw) * 0.95;
    float px = (h - 0.5) * 0.9 * W;
    float sL = 0.45 + 1.0 * frac(h * 7.31), sR = 0.8 + 1.3 * frac(h * 3.17);
    float d1 = ((y - H) - sL * (lq.x - px)) / sqrt(1.0 + sL * sL);
    float d2 = ((y - H) + sR * (lq.x - px)) / sqrt(1.0 + sR * sR);
    float chip = step(0.5, frac(h * 5.7));
    float d3 = ((y - H * 0.72) + 1.1 * (lq.x - W * 0.25)) / 1.49 * chip - (1.0 - chip) * 9.0;
    float d = max(max(max(dS, -y), max(d1, d2)), d3);
    float tb = 0.09 + 0.05 * h;
    float xr = lerp(W * 0.15, px, saturate(y / max(H, 1e-3)));
    face = lq.x < xr ? 0.0 : 1.0;
    face = d1 > -tb && d1 >= d2 - 0.02 ? 2.0 : face;
    face = d2 > -tb && d2 > d1 + 0.02 ? 3.0 : face;
    face = d3 > -tb ? 3.0 : face;
    return d;
}
void qaE_paintSlab(float2 lq, float W, float H, float tilt, int v, float a, float molten, inout QmPaint P)
{
    [branch] if (H <= 0.02 || a <= 0.0) return;
    float h = frac(abs(tilt) * 3.7 + W * 13.1);
    float face;
    float d = qaE_wedge(lq, W, H, h, face);
    [branch] if (d > 3.0 * q_px()) return;
    float cov = q_fillA(d) * a;
    qa_outline(P, d, 0.65 * a, float3(0.08, 0.06, 0.05));
    float grain = (qa_n(lq * 8.0 + W * 31.0) - 0.5) * 0.12;
    float x = face == 0.0 ? 0.6 : (face == 1.0 ? 0.16 : (face == 2.0 ? 0.92 : 0.72));
    qm_over(P, qa_earthCol(v, x + grain), cov);
    // the edge between faces, strata on the front face, a crack
    float strata = q_strokeA(frac(lq.y * 2.0 + W * 5.0) - 0.5, 0.05) * 0.3 * step(face, 1.5);
    qm_over(P, qa_earthCol(v, 0.06), cov * strata);
    float ck = abs(lq.x + 0.2 * W - 0.15 * W * sin(lq.y * 7.0 + W * 9.0)) - qm_w(0.012);
    float crack = q_fillA(ck) * cov * step(0.2 * H, lq.y) * step(lq.y, 0.7 * H) * step(0.4, h);
    qm_over(P, qa_earthCol(v, 0.0), crack);
    qm_emit(P, qa_earthCol(v, 0.9), crack * molten * 0.9);
}
// BODY (round 2): a HEAP of big irregular boulders that owns its edge. 5-7-sided squashed polygons (radius 0.42-0.66) on a
// jittered lattice; each boulder has its OWN reach into the shape's soft edge band (some stand proud of the edge, some
// stop short), the heap's top is ragged (a boulder exists only below its column's heap height), faceted shading against
// the upper-left light, a lit crown, cracks, dark seams; a RUBBLE SKIRT of pebbles and dust at the foot. Molten seams
// for intense / demonic.
void qa_earth_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.02) return;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    int v = c.variant;
    float sc = max(c.scale, 0.3);
    float yb = q.y + 2.0 * sc;
    float2 cs = float2(0.95, 0.8);
    float2 g = q / cs;
    float2 b0 = floor(g - 0.5);
    // round 2c: a slow swell / bite field decides which boulders exist near the edge, so whole boulders are missing
    // from the sides (notches) while others stand proud: the heap's outline is its own, not the box's
    float Dk = saturate(D + 0.55 * qa_sil(q, c.seed, 0.0, 1.0));
    float d1 = 1e3, d2 = 1e3, hb = 0.0, nb = 5.0, rb = 0.3, kb = 0.0;
    float2 lb = 0.0;
    [unroll] for (int j = 0; j <= 1; j++)
    [unroll] for (int i = 0; i <= 1; i++)
    {
        float2 id = b0 + float2(i, j);
        float h = q_hash(id + floor(c.seed));
        float2 cc = (id + 0.5 + (q_hash2(id + 3.0) - 0.5) * 0.5) * cs;
        float reach = 0.04 + 0.5 * q_hash(id + 11.0);                       // how far into the edge band it may stand
        float heap = sc * (2.4 + 1.3 * q_hash1(id.x * 3.3 + floor(c.seed)));   // ragged heap top
        float keep = step(reach, Dk) * step(cc.y + 2.0 * sc, heap) * step(0.07, q_hash(id + 23.0));   // ~7 % holes
        float r = 0.34 + 0.34 * h * h + 0.06 * h;                            // 0.34-0.74: big boulders among small
        float n = 5.0 + floor(q_hash(id + 7.0) * 2.99);
        float2 lp = q_rot(q - cc, h * 6.28);
        float dd = q_sdNgon(lp * float2(1.0, 1.15 + 0.25 * h), r, n);
        dd = keep > 0.5 ? dd : 1e3;
        if (dd < d1) { d2 = d1; d1 = dd; hb = h; nb = n; rb = r; lb = lp; kb = h * 6.28; }
        else d2 = min(d2, dd);
    }
    float lowH = saturate(yb / (2.0 * sc));
    float gapA = smoothstep(0.3, 0.6, Dk) * a * step(d1, 0.2);
    qm_shadeMap(P, gapA * 0.45, float3(0.2, 0.16, 0.13));
    // rubble skirt at the foot: pebbles and dust spilling out of the shape's lower band
    [branch] if (lowH < 0.2 && sec < 0.5)
    {
        float2 rg = q * 3.2;
        float2 rid = floor(rg);
        float rh = q_hash(rid + 5.0 + floor(c.seed));
        float2 rp = (frac(rg) - 0.5 - (q_hash2(rid + 2.0) - 0.5) * 0.4) / 3.2;
        float pr = 0.07 + 0.05 * q_hash(rid + 1.0);
        float dpb = q_sdNgon(q_rot(rp, rh * 9.0) * float2(1.0, 1.3), pr, 5.0);
        float on = step(rh, 0.55) * (1.0 - smoothstep(0.0, 0.2, lowH)) * a;
        float dust = smoothstep(0.45, 0.7, qa_n(q * 2.0 + 4.0)) * (1.0 - smoothstep(0.0, 0.25, lowH)) * smoothstep(0.0, 0.2, D) * a;
        qm_over(P, qa_earthCol(v, 0.55), dust * 0.55 * (1.0 - q_fillA(d1)));
        qa_outline(P, dpb, 0.6 * on, float3(0.08, 0.06, 0.05));
        qm_over(P, qa_earthCol(v, 0.3 + 0.45 * step(rp.x + rp.y, -0.02)), q_fillA(dpb) * on * (1.0 - q_fillA(d1)));
    }
    float cov = q_fillA(d1) * a;
    [branch] if (cov > 0.0 || d1 < 3.0 * q_px())
    {
        qa_outline(P, d1, 0.7 * a, float3(0.07, 0.05, 0.04));
        float an = atan2(lb.x, lb.y);
        float sector = floor((an + Q_PI / nb) / (Q_TAU / nb));
        float2 fn = q_rot(float2(sin(sector * Q_TAU / nb), cos(sector * Q_TAU / nb)), -kb);   // facet normal in iso
        float lit = dot(fn, QA_LIGHT);
        float crown = step(length(lb), rb * 0.42);
        float x = crown > 0.5 ? 0.76 : 0.28 + 0.44 * lit;
        float grain = (qa_n(lb * 9.0 + hb * 17.0) - 0.5) * 0.1;
        qm_over(P, qa_earthCol(v, x + grain), cov);
        float ck = smoothstep(0.78, 0.86, qa_r(lb * 5.0 + hb * 31.0)) * step(0.35, hb);
        qm_over(P, qa_earthCol(v, 0.02), ck * cov * 0.9);
        qm_over(P, qa_earthCol(v, 0.04), q_fillA(abs(d2 - d1) - 0.6 * q_px()) * cov * step(d2, 0.03));   // seam where two overlap
        qm_emit(P, qa_earthCol(v, 0.88), ck * cov * qa_molten(v) * (0.6 + 0.4 * sin(c.t * 3.0 + hb * 6.0)));
    }
    float seam = q_fillA(abs(d1) - 0.04) * (1.0 - cov) * gapA;
    qm_emit(P, qa_earthCol(v, 0.85), seam * qa_molten(v) * 0.7);
}
// PARTICLES: angular chips thrown on arcs with spin, small dust puffs where they land
void qa_earth_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    float cs = 1.1;
    float2 id = floor(c.p / cs);
    float h = q_hash(id + c.seed + 5.0);
    [branch] if (h > (sec > 0.5 ? 0.35 : 0.65)) return;
    float2 o = q_hash2(id + 2.7);
    float per = 1.2 + 0.5 * o.x;
    float tau = frac(tm / per + h) * per;
    float2 p0 = (id + float2(0.5, 0.8)) * cs;
    float2 pos = p0 + float2((o.y - 0.5) * 1.4, -2.4) * tau + float2(0.0, 3.4 * tau * tau);
    float2 lq = q_rot(c.p - pos, tau * (6.0 + 6.0 * o.x));
    float s = qm_w(0.045 + 0.03 * o.y);
    float d = q_sdBox(lq, float2(s, s * 0.8));
    float life = (1.0 - smoothstep(per * 0.7, per, tau));
    qa_outline(P, d, 0.5 * a * life, float3(0.1, 0.07, 0.05));
    qm_over(P, qa_earthCol(c.variant, lq.y < 0.0 ? 0.7 : 0.35), q_fillA(d) * a * life);
    float land = saturate((tau - per * 0.65) / (per * 0.35));
    float2 dq = (c.p - p0) * float2(1.0, 2.2);
    float puff = smoothstep(0.55, 0.75, qa_n(dq * 4.0 + h * 9.0)) * saturate(1.0 - length(dq) / (0.15 + 0.35 * land));
    qm_over(P, qa_earthCol(c.variant, 0.62), puff * (1.0 - land) * step(0.01, land) * a * 0.7);
}
// IMPACT: the floor trembles and cracks propagate -> slabs burst up in 0.2 s (1-(1-x)^4) and stop hard, dust puffs
// out and chips fly -> slabs hold still, dust clears slowly -> slabs sink and crumble; cracks remain
void qa_earth_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = float2(c.p.x, -c.p.y) / k;
    [branch] if (abs(q.x) > 3.6 || q.y < -1.8 || q.y > 3.8) return;
    float a = c.age, calm = Q_CALM, tm = qa_tm(c);
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float2 gq = float2(q.x, q.y * 2.3);
    float2 gpl = q_polar(gq);
    float jit = (1.0 - calm) * step(a, 0.16) * 0.03 * sin(c.ts * 90.0);
    // radial cracks + a crater ring, dark (molten for variants 2 / 4)
    float Rk = 2.8 * q_easeOut(qm_win(a, 0.02, 0.25));
    float nCr = 6.0;
    float ca = gpl.y + 0.25 * (qa_n(gq * 2.0) - 0.5) + jit;
    float cd = abs(frac(ca / Q_TAU * nCr + q_hash1(floor(c.seed)) ) - 0.5) * Q_TAU / nCr * gpl.x - qm_w(0.018) * (1.0 + 0.8 * saturate(1.0 - gpl.x / 2.0));
    float crack = q_fillA(cd * k) * step(gpl.x, Rk) * step(0.25, gpl.x) * (1.0 - 0.6 * qm_win(a, 0.85, 1.0)) * wa;
    float fine = smoothstep(0.8, 0.9, qa_r(gq * 4.0)) * step(gpl.x, Rk * 0.8) * wa;
    qm_shadeMap(P, 0.2 * q_fillA((gpl.x - Rk * 0.7) * k) * wa * (1.0 - qm_win(a, 0.85, 1.0)), float3(0.45, 0.38, 0.32));
    qm_shadeMap(P, max(crack, fine * 0.6) * 0.75, float3(0.08, 0.05, 0.04));
    qm_emit(P, qa_earthCol(v, 0.85), crack * qa_molten(v) * 0.8 * (1.0 - qm_win(a, 0.4, 1.0)));
    // slabs (back to front: tall middle last)
    float n = sec > 0.5 ? 3.0 : 5.0;
    float sink = calm > 0.5 ? qm_win(a, 0.8, 1.0) : q_easeIn(qm_win(a, 0.8, 0.98));
    [loop] for (int i = 0; i < 5; i++)
    {
        if (i >= n) break;
        float fi = i;
        float o = (fmod(fi, 2.0) < 0.5) ? fi * 0.5 : (n - 1.0) - floor(fi * 0.5);
        float s = (o - (n - 1.0) * 0.5) / max((n - 1.0) * 0.5, 1.0);
        float h = q_hash1(o * 5.3 + floor(c.seed));
        float t0 = 0.15 + 0.025 * abs(s) * 2.0;
        float up = calm > 0.5 ? qm_win(a, 0.15, 0.4) : 1.0 - pow(1.0 - qm_win(a, t0, t0 + 0.13), 4.0);
        float H = (2.0 + 1.5 * q_hash1(o * 7.7 + floor(c.seed) * 0.37)) * (1.0 - 0.3 * abs(s)) * up * (1.0 - sink) * (sec > 0.5 ? 0.6 : 1.0);
        float W = 0.27 + 0.16 * q_hash1(o * 2.9 + 1.0);
        float2 base = float2(s * 1.4, -0.12 - 0.1 * abs(s));
        float lean = s * 0.3 + (h - 0.5) * 0.35;
        float2 lq = q_rot(q - base, lean);
        qaE_paintSlab(lq * k, W * k, H * k, (h - 0.5) * 2.0, v, wa, qa_molten(v), P);
    }
    // dust: a ring billowing low around the base, occluding, clearing over 0.6 s
    float du = qm_win(a, 0.17, 0.3) * (1.0 - qm_win(a, 0.45, 0.95));
    float R = 0.5 + 1.9 * (1.0 - pow(1.0 - qm_win(a, 0.17, 0.6), 3.0));
    float dn = qa_n(float2(gpl.y * 2.5, gpl.x * 2.5 - tm * 0.6) + 3.0);
    float ring = smoothstep(0.9, 0.0, abs(gpl.x - R) / (0.45 + 0.35 * dn)) * step(-0.3, q.y + 0.6) * smoothstep(0.42, 0.62, dn + 0.2);
    qm_shadeMap(P, ring * du * 0.35 * wa, float3(0.4, 0.33, 0.25));
    qm_over(P, lerp(qa_earthCol(v, 0.66), qa_earthCol(v, 0.4), dn), ring * du * 0.65 * wa);
    // chips on arcs
    [branch] if (a > 0.15 && calm < 0.5 && sec < 0.5)
    {
        float tau = (a - 0.16) * 1.3;
        [loop] for (int j = 0; j < 8; j++)
        {
            float2 hh = q_hash2(float2(j * 3.1, floor(c.seed) + 1.0));
            float s = hh.x * 2.0 - 1.0;
            float2 pos = float2(s * 0.6, 0.6) + float2(s * 2.6, 3.0 + hh.y) * tau - float2(0.0, 7.0 * tau * tau);
            float2 lq = q_rot(q - pos, tau * 14.0 * (hh.y - 0.5));
            float d = q_sdBox(lq, float2(0.07, 0.055) * (0.7 + 0.6 * hh.y)) * k;
            float al = wa * step(-0.6, pos.y) * (1.0 - qm_win(a, 0.7, 0.9));
            qm_over(P, qa_earthCol(v, lq.y > 0.0 ? 0.72 : 0.32), q_fillA(d) * al);
        }
    }
}
// GROUND (round 2): BROKEN EARTH that owns its edge. A ragged patch (a low-frequency field pulled in towards the
// border, so the outer edge is irregular, with outlying fragments); inside it fractured PLATES (Voronoi slabs, each
// shaded by its own tilt, a lit upper-left lip) separated by dark cracks >= 2 px; 5-7 main RADIAL cracks >= 3 px that
// branch, from the centre; angular PEBBLES >= 3 px with lit tops and shadows; low dust drifting along the edge.
void qa_earth_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = inside * min(w, 1.0);
    int v = c.variant;
    float sc = max(c.scale, 1.0);
    float2 gq = float2(c.p.x, c.p.y * 1.5);
    float rr = length(c.p) / sc;
    float pf = qa_n(gq * 0.5 + c.seed * 0.013) + 0.1 * (qa_n(gq * 2.0 + 3.0) - 0.5) + 0.55 * (0.68 - rr);
    float cover = smoothstep(0.5, 0.53, pf) * a;
    float edgeD = smoothstep(0.44, 0.5, pf) * (1.0 - cover) * a;           // dust and grit just outside the edge
    // plates
    float4 vo = qa_vor(gq * 1.05, floor(c.seed));
    float tilt = vo.w;
    float bd = vo.z / 1.05;                                                 // distance to the plate border (iso)
    float lip = smoothstep(0.0, 0.1, -dot(normalize(vo.xy + 1e-4), QA_LIGHT)) * (1.0 - smoothstep(0.03, 0.09, bd));
    qm_over(P, qa_earthCol(v, 0.24 + 0.24 * tilt + 0.06 * qa_n(gq * 5.0)), cover * 0.92 * (1.0 - 0.5 * sec));
    qm_over(P, qa_earthCol(v, 0.7), cover * lip * 0.7);
    float crk = (1.0 - q_fillA(bd - max(0.03, 0.75 * q_px()))) ;
    qm_over(P, qa_earthCol(v, 0.0), cover * (1.0 - crk) * 0.9);
    // radial cracks with branches
    float2 pl = q_polar(gq);
    float nC = 6.0;
    float ca = pl.y + 0.22 * (qa_n(gq * 1.8) - 0.5);
    float ci = floor(ca / Q_TAU * nC + 0.5);
    float hc = q_hash1(ci * 2.7 + floor(c.seed));
    float lenC = sc * (0.55 + 0.4 * hc);
    float dc = abs(frac(ca / Q_TAU * nC + 0.5) - 0.5) * Q_TAU / nC * pl.x;
    float wC = max(0.06, 1.5 * q_px()) * (1.0 - 0.6 * saturate(pl.x / max(lenC, 0.1)));
    float main = q_fillA(dc - wC) * step(pl.x, lenC) * step(0.15, pl.x);
    float bra = abs(frac(ca / Q_TAU * nC * 2.0 + 0.5 + pl.x * 0.35) - 0.5) * Q_TAU / (nC * 2.0) * pl.x;
    float branch = q_fillA(bra - wC * 0.7) * step(lenC * 0.35, pl.x) * step(pl.x, lenC * 0.85) * step(0.5, hc);
    float cr = max(main, branch) * cover;
    qm_shadeMap(P, cr * 0.9, float3(0.05, 0.035, 0.03));
    qm_emit(P, qa_earthCol(v, 0.85), cr * qa_molten(v) * (0.5 + 0.3 * sin(tm * 2.0 + gq.x)));
    // pebbles: angular, >= 3 px, lit top, a shadow to the lower right
    float2 g = gq * 1.2;
    float2 id = floor(g);
    float h = q_hash(id + 9.0 + floor(c.seed));
    [branch] if (h < 0.4)
    {
        float2 lp = (frac(g) - 0.5 - (q_hash2(id + 4.0) - 0.5) * 0.4) / 1.2;
        float r = 0.11 + 0.08 * q_hash(id + 1.0);
        float2 rp = q_rot(lp, h * 9.0);
        float dpb = q_sdNgon(rp * float2(1.0, 1.3), r, 5.0);
        float on = max(cover, edgeD * 0.8);
        qm_shadeMap(P, q_fillA(q_sdNgon(q_rot(lp - float2(0.04, 0.045), h * 9.0) * float2(1.0, 1.3), r, 5.0)) * on * 0.6, float3(0.12, 0.1, 0.08));
        qa_outline(P, dpb, 0.6 * on, float3(0.07, 0.05, 0.04));
        float lit = dot(normalize(lp + 1e-4), QA_LIGHT);
        qm_over(P, qa_earthCol(v, 0.38 + 0.32 * lit + 0.22 * step(length(lp + float2(0.03, 0.03)), r * 0.45)), q_fillA(dpb) * on);
    }
    float dn = qa_n(float2(gq.x * 0.9 - tm * 0.4, gq.y * 1.6));
    qm_over(P, qa_earthCol(v, 0.6), (edgeD + 0.25 * cover) * smoothstep(0.55, 0.8, dn) * 0.55);
}
// RIM (round 2): a jagged ring of BIG UNEVEN stones (width 0.2-0.36, height 0.35-1.45) rising from the border, each
// first darkening a band ~2 px wider than itself (dark under-stroke, so the ring survives a busy map), on a dark rubble
// band of pebbles along the border; dust at the foot. Gaps where a stone is missing.
void qa_earth_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -1.6 || d > 0.5) return;
    float a = min(w, 1.0);
    float sec = qa_sec(w);
    int v = c.variant;
    float2 pl = q_polar(c.p);
    float R = pl.x + d;
    // rubble band (under the stones)
    float rb = abs(d - 0.02) - 0.13 - 0.06 * qa_n(float2(pl.y * R * 2.0, 1.0));
    qm_shadeMap(P, q_fillA(rb - 1.5 * q_px()) * 0.6 * a, float3(0.08, 0.06, 0.05));
    float2 rg = float2(pl.y * R * 4.0, d * 4.0 + 7.0);
    float2 rid = floor(rg);
    float2 rp = (frac(rg) - 0.5) / 4.0;
    float pr = 0.06 + 0.04 * q_hash(rid + 2.0);
    float dpb = q_sdNgon(q_rot(rp, q_hash(rid) * 6.0), pr, 5.0);
    float pon = q_fillA(rb) * step(q_hash(rid + 9.0), 0.7) * a;
    qm_over(P, qa_earthCol(v, 0.3 + 0.4 * step(rp.x + rp.y, 0.0)), q_fillA(dpb) * pon);
    float n = max(floor(Q_TAU * R / 0.75), 6.0);
    float seg = Q_TAU / n;
    float sh = frac(pl.y / seg) < 0.5 ? 1.0 : 0.0;
    [loop] for (int j = 0; j < 2; j++)
    {
        float ii = floor(pl.y / seg) + j - sh;
        float h = q_hash1(ii * 2.17 + floor(c.seed));
        if ((sec > 0.5 && h > 0.45) || q_hash1(ii * 5.9 + 1.0) < 0.12) continue;      // gaps
        float ang = (ii + 0.5 + (q_hash1(ii * 3.3) - 0.5) * 0.35) * seg;
        float2 nrm = float2(cos(ang), sin(ang));
        float2 ax = q_rot(nrm, (h - 0.5) * 0.5);
        float2 qq = c.p - nrm * (R - 0.12);
        float2 lq = float2(dot(qq, float2(ax.y, -ax.x)), dot(qq, ax));
        float W = 0.2 + 0.16 * q_hash1(ii * 4.1);
        float H = 0.35 + 1.1 * h * h;
        float face;
        float dw = qaE_wedge(lq, W, H, frac(abs((h - 0.5) * 2.0) * 3.7 + W * 13.1), face);
        qm_shadeMap(P, q_fillA(dw - 2.2 * q_px()) * 0.55 * a, float3(0.06, 0.045, 0.04));     // dark under-stroke
        qaE_paintSlab(lq, W, H, (h - 0.5) * 2.0, v, a, qa_molten(v), P);
    }
    float du = smoothstep(0.5, 0.75, qa_n(c.p * 2.5 + c.t * 0.2 * (1.0 - Q_CALM))) * saturate(1.0 - abs(d + 0.05) / 0.35);
    qm_over(P, qa_earthCol(v, 0.6), du * 0.6 * a);
}
// TRAIL: a TUMBLING BOULDER (a 6-sided rock, >= 10 px, faceted: facets facing the light lit, a flat crown, a crack)
// with a billowing dust wake that hangs behind it and grit falling out of it
void qa_earth_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.4 || lq.y > 0.9) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float back = -lq.y;
    float wake = saturate(1.0 - back / (4.0 * sz)) * step(0.1, back);
    float dn = qa_n(float2(lq.x * 2.2, lq.y * 1.3 + tm * 1.2));
    float wid = (0.25 + 0.18 * back / sz) * sz;
    float sk = smoothstep(0.5, 0.68, dn) * wake * smoothstep(wid, wid * 0.4, abs(lq.x));     // separate dust puffs
    float lp = smoothstep(0.6, 0.8, qa_n(float2(lq.x * 2.2 + 0.1, lq.y * 1.3 + tm * 1.2 + 0.1)));
    qm_shadeMap(P, sk * 0.3 * a, float3(0.3, 0.25, 0.2));
    qm_over(P, qa_earthCol(v, 0.45 + 0.25 * lp), sk * 0.7 * a);
    // grit falling out of the wake
    float2 gg = float2(lq.x * 5.0, (lq.y - tm * 0.8) * 4.0);
    float gr = q_fillA(length((frac(gg) - 0.5) / float2(5.0, 4.0)) - qm_w(0.02)) * step(0.9, q_hash(floor(gg) + 3.0)) * wake;
    qm_over(P, qa_earthCol(v, 0.3), gr * a);
    // the boulder
    float rot = tm * 5.0;
    float2 bq = q_rot(lq, rot) / sz;
    float d = q_sdNgon(bq * float2(1.0, 1.12), 0.42, 6.0) * sz;
    float cov = q_fillA(d) * a;
    qm_shadeMap(P, q_fillA(d - 2.0 * q_px()) * 0.6 * a, float3(0.06, 0.045, 0.04));
    float an = atan2(bq.x, bq.y);
    float sector = floor((an + Q_PI / 6.0) / (Q_TAU / 6.0));
    float2 fn = q_rot(float2(sin(sector * Q_TAU / 6.0), cos(sector * Q_TAU / 6.0)), -rot);
    float lit = dot(fn, QA_LIGHT);
    float crown = step(length(bq), 0.15);
    qm_over(P, qa_earthCol(v, crown > 0.5 ? 0.78 : 0.26 + 0.5 * lit + (qa_n(bq * 8.0) - 0.5) * 0.1), cov);
    float ck = abs(bq.x - 0.05 * sin(bq.y * 12.0)) - qm_w(0.01) / sz;
    qm_over(P, qa_earthCol(v, 0.02), q_fillA(ck * sz) * step(0.0, bq.y) * cov);
}
float2 qa_earth_refract(QmCtx c, float dens) { return 0.0; }

// ================================================================================================ 6 LIGHTNING
// Silhouette: jagged forking polylines with a white-hued core line in a coloured halo over a dark under-stroke;
// re-strikes in new shapes (never scrolls); corona hooks; the area darkens while it strikes.
float3 qa_boltCol(int v, float x) { return qa_ramp(5, v, x); }
// round 3 (R2 cross-cutting 7): the broad soft navy shades darken the teal map into dark TEAL pixels, which made 180 deg
// the dominant hue of the golden / azure / demonic / holy / jade variants; they are scaled to 0.2 off the blue variants
// (natural, hot, abyss keep them); the azure and jade ramps were also moved off the map teal (azure 201 -> 209 deg body,
// jade 156 -> 146 / 136 deg)
// round 4 (R3 3.5, shared hue method): the broad navy shades are dropped (0) off the blue variants: any multiplied shade
// keeps the teal floor's hue, so it only added teal pixels to the golden / azure / demonic / holy / jade variants
float qaL_kv(int v) { return (v == QV_NATURAL || v == QV_HOT || v == QV_ABYSS) ? 1.0 : 0.0; }
// distance to a jagged polyline from A to B: n segments, perpendicular jitter (largest mid-way), shape id sid
float qaL_bolt(float2 p, float2 A, float2 B, float n, float amp, float sid)
{
    float2 ab = B - A;
    float2 nr = normalize(float2(-ab.y, ab.x) + 1e-5);
    float d = 1e3;
    float2 prev = A;
    [loop] for (int j = 1; j <= 12; j++)
    {
        if (j > n) break;
        float u = j / n;
        float off = j >= n ? 0.0 : (q_hash1(j * 1.731 + sid * 31.7) - 0.5) * 2.0 * amp * (1.0 - abs(2.0 * u - 1.0) * 0.8);
        float2 cur = A + ab * u + nr * off;
        d = min(d, q_sdSeg(p, prev, cur));
        prev = cur;
    }
    return d;
}
// paint a bolt distance: a dark under-stroke (~4 px each side), a painted COLOURED HALO (>= 3 px total width beyond the
// core, body / bright stops), soft emission, and the core line (near-white only in the strike frames)
void qaL_paint(float d, float hot, int v, float a, inout QmPaint P)
{
    [branch] if (a <= 0.0 || d > 0.6) return;
    float px = q_px();
    qm_shadeMap(P, q_fillA(d - lerp(2.0, 3.2, qaL_kv(v)) * px) * 0.5 * a, float3(0.07, 0.08, 0.2));   // round 4: 2 px off the blue variants
    float halo = q_fillA(d - 1.6 * px);
    qm_over(P, qa_boltCol(v, 0.55), halo * a * 0.7);
    // round 4: off the blue variants the wide halo is a PAINTED colour wash (an over-paint carries the variant's hue onto
    // the teal floor; a faint additive glow there stays teal), and it ends ~0.15 iso out instead of trailing off
    float kv = qaL_kv(v);
    qm_emit(P, qa_boltCol(v, 0.55), a * 0.7 * exp(-d / 0.09) * kv);
    qm_over(P, qa_boltCol(v, 0.6), a * 0.55 * exp(-d / 0.05) * (1.0 - kv));
    qm_emit(P, qa_boltCol(v, 0.8), a * 0.5 * exp(-d / 0.035));
    float core = q_fillA(d - 0.45 * q_px()) * a;
    qm_over(P, qa_boltCol(v, lerp(0.82, 1.0, hot)), core);
}
// thin bolt paint for small crawlers and sparks: a 2 px dark under-stroke, a 1 px coloured halo, a hairline core; little
// bloom, so short sparks do not swell into blobs
void qaL_paintThin(float d, int v, float a, inout QmPaint P)
{
    [branch] if (a <= 0.0 || d > 0.3) return;
    float px = q_px();
    qm_shadeMap(P, q_fillA(d - 2.0 * px) * 0.5 * a, float3(0.07, 0.08, 0.2));
    qm_over(P, qa_boltCol(v, 0.5), q_fillA(d - 0.9 * px) * a * 0.75);
    qm_emit(P, qa_boltCol(v, 0.6), a * 0.35 * exp(-d / 0.04) * qaL_kv(v));
    qm_over(P, qa_boltCol(v, 0.6), a * 0.4 * exp(-d / 0.03) * (1.0 - qaL_kv(v)));   // round 4: painted halo off the blue variants
    qm_over(P, qa_boltCol(v, 0.85), q_fillA(d - 0.35 * px) * a);
}
// BODY: arcs crackling over the shape: each lattice cell holds an arc between two random points, re-struck at 12 Hz,
// visible where the shape is; a navy darkening of the area while it crackles
void qa_lightning_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.05) return;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    float sid = floor(c.ts * 12.0 + 0.5) + floor(c.seed);
    float cs = 1.1;
    float2 b = floor(c.p / cs - 0.5);
    float dm = 1e3;
    [loop] for (int j = 0; j < 4; j++)
    {
        float2 id = b + float2(fmod((float)j, 2.0), floor(j * 0.5));
        float h = q_hash(id + sid * 0.73);
        if (h > (sec > 0.5 ? 0.35 : 0.7)) continue;
        float2 A = (id + 0.5 + (q_hash2(id + sid) - 0.5) * 1.2) * cs;
        float2 B = A + (q_hash2(id * 1.7 + sid + 3.0) - 0.5) * 2.6 * cs;
        // round 4b (R3 lightning body): longer, straighter segments with sharp kinks (4 segments) and a FORK leaving the arc at
        // a shallow angle, so each arc is a jagged spark jumping between two points, not a rounded worm
        dm = min(dm, qaL_bolt(c.p, A, B, 4.0, 0.15, h * 97.0 + sid));
        float2 Fk = lerp(A, B, 0.35 + 0.3 * frac(h * 13.0));
        dm = min(dm, qaL_bolt(c.p, Fk, Fk + q_rot(B - A, frac(h * 5.0) > 0.5 ? 0.6 : -0.6) * 0.4, 2.0, 0.08, h * 41.0 + sid));
    }
    // round 3 (R2 lightning body, cross-cutting 3): no box tint: the darkening and the glow hug the arcs only, so the
    // shape is made by the arcs themselves (round 2: a pale-blue emission and a navy shade filled the whole rectangle)
    float near = saturate(1.0 - dm / 0.7) * smoothstep(0.15, 0.5, D);
    qm_shadeMap(P, 0.3 * near * a * qaL_kv(c.variant), float3(0.38, 0.4, 1.0));
    qaL_paint(dm, 0.0, c.variant, a * smoothstep(0.15, 0.5, D), P);
    qm_emit(P, qa_boltCol(c.variant, 0.45), 0.14 * near * near * a * qaL_kv(c.variant));   // round 4: see the ground wash
}
// PARTICLES (round 2): SPARKS AND FORKS, not motes: short jagged zigzags (0.25-0.45 cell, 3 segments) each with one
// small fork, re-struck at 12 Hz in a new place and direction (reduced motion: frozen), painted bolt-style
void qa_lightning_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    float cs = 0.95;
    float sid = floor(c.ts * 12.0 + 0.5);
    float2 id = floor(c.p / cs);
    float h = q_hash(id + sid * 0.37 + c.seed);
    [branch] if (h > (sec > 0.5 ? 0.14 : 0.28)) return;
    float2 pos = (id + 0.2 + 0.6 * q_hash2(id + sid)) * cs;
    float2 dir = normalize(q_hash2(id + sid + 9.0) - 0.5 + 1e-4);
    // round 2c: longer zigzags whose single fork leaves FORWARD from the middle at a shallow angle (a branching spark,
    // not a symmetric 'V' that reads as a bird)
    float L = 0.5 + 0.35 * q_hash(id + sid + 4.0);
    float dz = qaL_bolt(c.p, pos - dir * L * 0.5, pos + dir * L * 0.5, 5.0, 0.11, h * 50.0 + sid);
    float2 F = pos + dir * L * (0.05 + 0.2 * frac(h * 11.0));
    float df = qaL_bolt(c.p, F, F + q_rot(dir, (frac(h * 5.0) > 0.5 ? 0.45 : -0.45)) * L * 0.35, 2.0, 0.05, h * 30.0 + sid + 5.0);
    qaL_paintThin(min(dz, df), c.variant, a * (0.75 + 0.25 * frac(h * 7.0)), P);
}
// IMPACT: two-hue micro-arcs crackle round a growing core -> the core contracts to a point -> the strike from above
// (trunk + 2 branches) in the impact window, area darkened -> re-strikes every 2-4 frames in new shapes, dimmer, ground
// crawlers -> the last channel glows body-blue and fades; a scorch star remains
void qa_lightning_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = c.p / k;
    [branch] if (abs(q.x) > 3.5 || q.y < -6.0 || q.y > 2.0) return;
    float a = c.age, calm = Q_CALM;
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float px = q_px() / k;
    float2 gq = float2(q.x, q.y * 2.3);
    // scorch star
    float sc = qm_win(a, 0.32, 0.36) * (1.0 - 0.7 * qm_win(a, 0.7, 1.0));
    float2 gp = q_polar(gq);
    float star = abs(frac(gp.y / Q_TAU * 7.0 + 0.1) - 0.5) * gp.x * 0.9 - 0.03 * (1.0 - gp.x / 1.1);
    qm_shadeMap(P, sc * wa * (0.45 * q_fillA((gp.x - 0.5) * k) + 0.6 * q_fillA(star * k) * step(gp.x, 1.1)), float3(0.1, 0.1, 0.16));
    // anticipation (round 4b, R3 lightning): STREAMERS crawl up from the ground round the contact, jagged, re-drawn at
    // 15 Hz (frozen in reduced motion), growing taller and leaning in towards the strike column until the bolt lands;
    // no glowing orb, no ring
    [branch] if (a < 0.32 && sec < 0.5)
    {
        float x = qm_win(a, 0.0, 0.3);
        float sid = calm > 0.5 ? 0.0 : floor(c.ts * 15.0);
        float dm = 1e3, dm2 = 1e3;
        [loop] for (int i = 0; i < 4; i++)
        {
            float hb = q_hash1(i * 3.3 + floor(c.seed));
            float hf = q_hash1(sid * 1.3 + i * 2.9);
            float2 A = float2((i - 1.5) * 0.55 + 0.5 * (hf - 0.5), 0.25 * (hb - 0.5));
            float hgt = (0.2 + 1.15 * x) * (0.35 + 0.65 * frac(hb * 7.0 + hf * 0.5));
            float2 B = A + float2(-A.x * 0.4 * x + 0.3 * (frac(hf * 5.3) - 0.5), -hgt);
            // jagged (5 kinks), and each streamer flickers out in about one redraw of four
            float d = qaL_bolt(q, A, B, 5.0, 0.2, sid + i * 7.0) + 1e3 * step(hf, 0.25);
            if (fmod((float)i, 2.0) < 0.5) dm = min(dm, d); else dm2 = min(dm2, d);
        }
        qaL_paint(dm * k, 0.0, v, wa * 0.8, P);
        qaL_paint(dm2 * k, 0.0, v, wa * 0.6, P);
        float3 acc = (v == QV_DEMONIC || v == QV_ABYSS) ? float3(1.0, 0.31, 0.56) : float3(0.35, 0.88, 1.0);
        qm_emit(P, acc, wa * 0.45 * exp(-dm2 * k / 0.03));
    }
    // strikes (round 2): three flashes on three NEW paths. Strike 0 in the impact window (a 0.32-0.37, ~3 frames), a navy
    // DARK BEAT (a 0.372-0.41, ~2 frames, e.g. the gallery frame at t = 0.625 s), re-strike 1 (a 0.42-0.45) and 2
    // (a 0.5-0.525), dimmer. Each flash leaves only a short emissive afterglow (gone within ~0.13 s); no line lingers.
    [branch] if (a >= 0.32 && a < 0.62)
    {
        float k0 = a < 0.41 ? 0.0 : (a < 0.49 ? 1.0 : 2.0);
        float t0 = k0 < 0.5 ? 0.32 : (k0 < 1.5 ? 0.42 : 0.5);
        float t1 = k0 < 0.5 ? 0.37 : (k0 < 1.5 ? 0.45 : 0.525);
        float sid = (calm > 0.5 ? 0.0 : k0 * 7.0) + floor(c.seed);
        float on = step(t0, a) * step(a, t1);
        float glow = calm > 0.5 ? (1.0 - qm_win(a, 0.37, 0.6)) : (1.0 - qm_win(a, t1, t1 + 0.08)) * step(t1, a);
        float bright = calm > 0.5 ? 0.8 : 1.0 - 0.18 * k0;
        float2 top = float2((q_hash1(sid * 1.7 + 3.0) - 0.5) * 2.2, -5.5);
        float2 hitP = float2((q_hash1(sid * 2.3 + 1.0) - 0.5) * 0.5, 0.0);
        float d = qaL_bolt(q, top, hitP, 11.0, 0.45, sid);
        float2 bA = lerp(top, hitP, 0.4 + 0.15 * q_hash1(sid + 3.0));
        float db = qaL_bolt(q, bA, bA + float2((q_hash1(sid + 5.0) - 0.5) * 3.0, 1.8), 5.0, 0.2, sid + 11.0);
        float2 bB = lerp(top, hitP, 0.2 + 0.1 * q_hash1(sid + 6.0));
        float db2 = qaL_bolt(q, bB, bB + float2((q_hash1(sid + 8.0) - 0.5) * 2.5, 1.2), 4.0, 0.15, sid + 17.0);
        float hot = k0 < 0.5 ? 1.0 - qm_win(a, 0.32, 0.37) : 0.0;
        float beat = step(0.372, a) * step(a, 0.41) * (1.0 - calm) * (1.0 - sec);
        // round 3 (R2 lightning): the dark beat follows the bolt's path (a soft vertical darkening around the strike
        // and a light panel-wide dip), never a round disc
        qm_shadeMap(P, beat * wa * (0.72 * saturate(1.0 - d * k / 1.3) + 0.22 * saturate(1.0 - abs(q.x) / 3.5)), float3(0.07, 0.09, 0.3));
        qm_shadeMap(P, 0.3 * on * wa * (1.0 - sec) * saturate(1.0 - length(gq) / 4.0) * qaL_kv(v), float3(0.45, 0.5, 0.95));
        qaL_paint(d * k, hot * (1.0 - sec), v, wa * bright * on, P);
        qaL_paint(min(db, db2) * k * 1.3, 0.0, v, wa * bright * 0.75 * on, P);
        float ag = glow * (1.0 - on) * (1.0 - beat);
        qm_emit(P, qa_boltCol(v, 0.45), ag * wa * 0.8 * exp(-min(d, min(db, db2)) * k / 0.05));
        // ground crawlers at the foot of each flash
        float dc = qaL_bolt(gq, hitP * float2(1.0, 2.3), float2((q_hash1(sid + 21.0) - 0.5) * 4.0, (q_hash1(sid + 23.0) - 0.5) * 2.0), 5.0, 0.18, sid + 29.0);
        qaL_paint(dc * k * 0.8, 0.0, v, wa * bright * 0.7 * on, P);
        qm_emit(P, qa_boltCol(v, 0.7), q_flash(0.7 * hot) * wa * exp(-length(gq) / 0.8));
    }
}
// GROUND (round 2): an electrified floor. CRAWLERS of very different length (0.5-1.5 cells) with 2-3 forks of their own
// angle and length, born at hashed places (anywhere in a 2.4-cell cell) and hashed moments, growing over their 3 frames of
// the 12 Hz clock and re-seeded elsewhere; persistent irregular SCORCH STARS; a patchy navy shade (no disc).
void qa_lightning_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float sec = qa_sec(w), a = inside * min(w, 1.0);
    float2 gq = float2(c.p.x, c.p.y * 1.5);
    float sh = smoothstep(0.42, 0.62, qa_n(gq * 0.6 + c.seed * 0.01));
    qm_shadeMap(P, a * 0.38 * sh * qaL_kv(c.variant), float3(0.12, 0.14, 0.42));   // round 3: x0.2 off the blue variants
    // scorch stars (persistent)
    float2 sg = gq / 1.9 + 0.37;
    float2 sid0 = floor(sg);
    [branch] if (q_hash(sid0 + 31.0 + floor(c.seed)) < 0.42)
    {
        float2 sp = (frac(sg) - 0.5 - (q_hash2(sid0 + 2.0) - 0.5) * 0.6) * 1.9;
        float2 pl = q_polar(sp);
        float nr = 5.0 + floor(q_hash(sid0 + 5.0) * 3.0);
        float ri = floor(pl.y / Q_TAU * nr + q_hash(sid0));
        float rl = (0.3 + 0.35 * q_hash(sid0 + 6.0)) * (0.6 + 0.6 * q_hash1(ri * 3.1 + sid0.x));
        float ray = abs(frac(pl.y / Q_TAU * nr + q_hash(sid0)) - 0.5) * pl.x * Q_TAU / nr - 0.05 * saturate(1.0 - pl.x / rl);
        qm_shadeMap(P, a * (0.65 * q_fillA(ray) * step(pl.x, rl) + 0.55 * q_fillA(pl.x - 0.1 - 0.04 * qa_n(sp * 9.0))), float3(0.06, 0.06, 0.1));
    }
    float sid = floor(c.ts * 12.0 + 0.5);
    float cs = 2.4;
    [unroll] for (int L2 = 0; L2 < 2; L2++)
    {
        float2 gg = gq / cs + L2 * float2(0.5, 0.37);
        float2 id = floor(gg) + L2 * 17.0;
        float ph = sid + q_hash(id + 3.0) * 7.0;
        float slot = floor(ph / 3.0), fr = frac(ph / 3.0);
        float h = q_hash(id + slot * 0.21 + c.seed);
        [branch] if (h < (sec > 0.5 ? 0.13 : 0.22))
        {
            float an = q_hash(id + slot * 1.3 + 7.0) * Q_TAU;
            float2 dir = float2(cos(an), sin(an));
            float L = 1.0 + 1.6 * q_hash(id + slot + 1.0);            // round 2c: 1.0-2.6 (0.7-1.7 cells on screen)
            float2 A = (floor(gg) + 0.15 + 0.7 * q_hash2(id + slot * 2.1)) * cs - L2 * float2(0.5, 0.37) * cs - dir * L * 0.5;
            float grow = Q_CALM > 0.5 ? 1.0 : 0.45 + 0.55 * saturate(fr * 1.6);
            float2 B = A + dir * L * grow;
            float d = qaL_bolt(gq, A, B, 9.0, 0.14 + 0.06 * L, slot + h * 40.0);
            float nf = 2.0 + step(0.5, q_hash(id + slot + 9.0));
            [unroll] for (int f = 0; f < 3; f++)
            {
                float hf = q_hash1(slot * 3.7 + f * 5.1 + h * 13.0);
                // forks leave FORWARD at shallow, unequal angles from spread points, so a crawler is a branching
                // channel and never a symmetric 'Y' (round 2c)
                float2 Fp = lerp(A, B, 0.15 + 0.25 * f + 0.15 * hf);
                float fa = (frac(hf * 7.3 + f * 0.5) > 0.5 ? -1.0 : 1.0) * (0.3 + 0.45 * q_hash1(hf * 9.0 + f));
                float df = qaL_bolt(gq, Fp, Fp + q_rot(dir, fa) * L * grow * (0.2 + 0.3 * hf), 4.0, 0.06, slot + f * 7.0);
                d = f < nf ? min(d, df) : d;
            }
            qaL_paintThin(d, c.variant, a * (1.0 - 0.35 * fr), P);
        }
    }
    qm_emit(P, qa_boltCol(c.variant, 0.4), a * 0.05 * sh * qaL_kv(c.variant));   // round 4: no faint wash off the blue variants (it stays teal)
}
// RIM (round 2): an ARCING band, not a circle line. A dark navy under-band of varying width along the border; 2-4 arcs at
// a time jump between hashed points of the ring (0.8-2.6 cells apart), bowing outward through a jagged midpoint, each
// re-struck at 12 Hz in a new place; corona hooks at the arc ends. Reduced motion: frozen arcs.
void qa_lightning_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -1.0 || d > 0.6) return;
    float a = min(w, 1.0);
    float sec = qa_sec(w);
    int v = c.variant;
    float2 pl = q_polar(c.p);
    float R = max(pl.x + d, 0.5);
    // round 2c: the navy under-band varies 4:1 in width and breaks into 2-4 gaps (no clean circle)
    float nb = qa_n(float2(pl.y * R * 0.9, 3.0));
    float wb = 0.04 + 0.26 * nb * nb;
    float gapB = smoothstep(0.3, 0.42, qa_n(float2(pl.y * R * 0.35, 11.0 + floor(c.seed))));
    float sid = floor(c.ts * 12.0 + 0.5) + floor(c.seed);
    float nA = sec > 0.5 ? 2.0 : 2.0 + floor(q_hash1(sid * 0.37) * 2.99);
    float dm = 1e3;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float hk = q_hash1(sid * 1.31 + k * 7.7);
        float a0 = (k + hk * 0.8) * (Q_TAU / 4.0);
        float span = (0.8 + 1.8 * q_hash1(sid * 2.9 + k * 3.1)) / R;
        float a1 = a0 + span;
        float rel = pl.y - a0; rel -= Q_TAU * floor(rel / Q_TAU);
        [branch] if (k >= nA || rel > span + 0.5 / R) continue;
        float2 A = R * float2(cos(a0), sin(a0)), B = R * float2(cos(a1), sin(a1));
        float am = 0.5 * (a0 + a1);
        float2 M = (R + (hk > 0.45 ? 1.0 : -0.8) * (0.25 + 0.35 * hk)) * float2(cos(am), sin(am));   // round 3: some arcs jump inward across the ring
        dm = min(dm, min(qaL_bolt(c.p, A, M, 4.0, 0.12, sid + k * 13.0), qaL_bolt(c.p, M, B, 4.0, 0.12, sid + k * 13.0 + 5.0)));
        float2 hd = normalize(A + 1e-4);
        dm = min(dm, qaL_bolt(c.p, A, A + q_rot(hd, 0.7) * 0.3, 2.0, 0.05, sid + k * 3.0));
    }
    // round 3 (R2 lightning rim): the navy under-band exists only in segments under the current arcs (round 2: a
    // continuous dark circle with gaps, "a thin dark circle" to the blind tester)
    float near = saturate(1.0 - dm / 0.8);
    qm_shadeMap(P, q_fillA(abs(d + 0.05 + 0.08 * (nb - 0.5)) - wb) * 0.65 * a * gapB * near * lerp(0.4, 1.0, qaL_kv(c.variant)), float3(0.05, 0.06, 0.2));
    qaL_paint(dm, 0.0, v, a, P);
}
// TRAIL: ball lightning: a crackling orb head and a jagged channel trailing back along the path, re-struck at 15 Hz
void qa_lightning_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.2 || lq.y > 0.8) return;
    float a = min(w, 1.0);
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float sid = floor(c.ts * 15.0 + 0.5);
    float L = 3.5 * sz;
    float d = qaL_bolt(lq, float2(0.0, 0.0), float2((q_hash1(sid) - 0.5) * 0.6, -L), 9.0, 0.25 * sz, sid + floor(c.seed));
    float fade = saturate(1.0 + lq.y / L);
    qaL_paint(d, 0.0, c.variant, a * fade, P);
    float od = length(lq) - 0.17 * sz;
    qm_underStroke(P, od, 0.0, 0.5 * a, float3(0.08, 0.09, 0.2));
    qm_over(P, qa_boltCol(c.variant, 0.9), q_fillA(od) * a);
    qm_emit(P, qa_boltCol(c.variant, 0.6), a * exp(-max(od, 0.0) / 0.12));
    float2 dir = float2(cos(sid * 2.3), sin(sid * 2.3));
    float hk = qaL_bolt(lq, dir * 0.15 * sz, dir * 0.55 * sz, 3.0, 0.08, sid + 3.0);
    qaL_paint(hk, 0.0, c.variant, a * 0.8, P);
}
float2 qa_lightning_refract(QmCtx c, float dens) { return 0.0; }

// ================================================================================================ 17 NATURE
// Silhouette: tapering vines and roots that grow tip-first, almond leaves with a midrib, rounded petals, a grass carpet;
// pollen. Grows, curls, tumbles. Never rings of green light.
float3 qa_natCol(int v, float x) { return qa_ramp(6, v, x); }
float3 qa_petalCol(int v)
{
    if (v == QV_GOLDEN) return float3(0.96, 0.72, 0.38);
    if (v == QV_AZURE) return float3(0.54, 0.69, 0.94);
    if (v == QV_DEMONIC) return float3(0.63, 0.06, 0.16);
    if (v == QV_HOLY) return float3(0.97, 0.86, 0.89);
    if (v == QV_ABYSS) return float3(0.75, 0.44, 0.88);
    return float3(0.95, 0.65, 0.75);
}
// a leaf: almond (vesica) along its own axis with a darker midrib and a lit half; ang = direction of the tip
void qaN_leaf(float2 p, float2 pos, float ang, float len, int v, float tone, float a, inout QmPaint P)
{
    float2 lq = q_rot(p - pos, -ang);                    // x along the leaf
    lq.x -= len;
    float d = qm_sdVesica(float2(lq.y, lq.x), len, len * 0.36);
    [branch] if (d > 2.0 * q_px()) return;
    float cov = q_fillA(d) * a;
    qa_outline(P, d, 0.65 * a, float3(0.05, 0.1, 0.04));
    qm_over(P, qa_natCol(v, tone + (lq.y < 0.0 ? 0.14 : 0.0)), cov);
    qm_over(P, qa_natCol(v, tone - 0.2), q_strokeA(lq.y, 0.4 * q_px()) * cov * step(lq.x, len * 0.8));
}
// a vine growing along a circular arc from `base` (start angle a0 of the tangent, curvature radius R, signed turn sgn),
// drawn up to length len; width tapers to the tip; returns the distance; `u` = 0..1 along the vine
float qaN_vine(float2 p, float2 base, float a0, float R, float sgn, float len, float w0, out float u)
{
    float2 t0 = float2(cos(a0), sin(a0));
    float2 nr = float2(-t0.y, t0.x) * sgn;
    float2 cen = base + nr * R;
    float2 rp = p - cen;
    float ang0 = atan2(base.y - cen.y, base.x - cen.x);
    float ap = atan2(rp.y, rp.x);
    float da = (ap - ang0) * (-sgn);                      // angle travelled from the base, positive along the vine
    da = da - Q_TAU * floor(da / Q_TAU);
    float span = len / R;
    float s = clamp(da, 0.0, span);
    u = s / max(span, 1e-3);
    float wv = max(qm_w(w0 * (1.0 - 0.6 * u)), 1.5 * q_px());
    float2 onArc = cen + R * float2(cos(ang0 - sgn * s), sin(ang0 - sgn * s));
    return length(p - onArc) - wv;
}
// the signed offset across a vine of qaN_vine (radial: + outside the curl), for two-tone shading
float qaN_vineSide(float2 p, float2 base, float a0, float R, float sgn)
{
    float2 t0 = float2(cos(a0), sin(a0));
    float2 cen = base + float2(-t0.y, t0.x) * sgn * R;
    return length(p - cen) - R;
}
// GRASS TUFTS on a jittered lattice (p: x across, y down the screen; blades rise screen-up from the cell bottom):
// an occupied cell holds 3 tapering blades of varied height and lean that sway; k = iso-per-unit scale for the AA.
// Returns the coverage; tone = 0 at the base .. 1 at the tip (+ a lit left edge)
float qaN_grass(float2 p, float cs, float Hmax, float occ, float tm, float sway, float seed, float k, out float tone)
{
    tone = 0.0;
    float cov = 0.0;
    float2 b0 = floor(p / cs);
    [unroll] for (int j = 0; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 id = b0 + float2(i, j);
        float h = q_hash(id + seed);
        [branch] if (h < occ)
        {
            float2 base = (id + float2(0.5, 1.0) + (q_hash2(id + 7.0) - 0.5) * float2(0.6, 0.3)) * cs;
            [unroll] for (int b = 0; b < 3; b++)
            {
                float hk = q_hash1(h * 17.0 + b * 3.1);
                float H = Hmax * (0.45 + 0.55 * hk);
                float t = (base.y - p.y) / H;
                float lean = ((b - 1.0) * 0.32 + (hk - 0.5) * 0.35 + sway * sin(tm * 1.6 + id.x * 0.7 + b)) * H;
                float xo = p.x - (base.x + (b - 1.0) * cs * 0.16 + lean * t * t);
                float hw = cs * 0.1 * (1.0 - t);
                float d = max(abs(xo) - hw, max(-t, t - 1.0) * H) * k;
                float cv = q_fillA(d);
                if (cv > cov) { cov = cv; tone = saturate(t * 0.85 + 0.1 * hk + (xo < 0.0 ? 0.12 : 0.0)); }
            }
        }
    }
    return cov;
}
// BODY: a mass of foliage: leaves on a lattice (two per pixel neighbourhood) kept or dropped by density, swaying, over a
// dark leafy shadow; a few branches through it
void qa_nature_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.03) return;
    float tm = qa_tm(c);
    int v = c.variant;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    // round 4 (R3 3.4): the foliage owns its outline (swell / bite field) and grows in CLUMPS with the map showing
    // between them, so neither the column nor the blob reads as a box / disc of leaves
    float clump = smoothstep(0.3, 0.55, qa_n(q * 1.25 + floor(c.seed) * 0.37));
    D = saturate(D + 0.6 * qa_sil(q, c.seed, float2(0.0, -0.05 * tm), 1.0)) * (0.62 + 0.38 * clump);
    qm_over(P, qa_natCol(v, 0.12), smoothstep(0.55, 0.75, D) * a * (1.0 - sec) * 0.9);
    float cs = 0.34;
    float2 b = floor(q / cs - 0.5);
    [loop] for (int j = 0; j < 4; j++)
    {
        float2 id = b + float2(fmod((float)j, 2.0), floor(j * 0.5));
        float h = q_hash(id + floor(c.seed));
        float2 pos = (id + 0.5 + (q_hash2(id + 5.0) - 0.5) * 0.6) * cs;
        float keep = step(0.0, D + (h - 0.5) * 0.5 - 0.42);
        if (keep <= 0.0) continue;
        float ang = 1.5708 + (h - 0.5) * 2.6 + 0.15 * sin(tm * 2.0 + h * 6.0);
        qaN_leaf(q, pos, ang, 0.17 + 0.06 * h, v, 0.4 + 0.3 * q_hash(id + 1.0), a, P);
    }
    float u;
    float dv = qaN_vine(q, float2(0.0, -c.scale), 1.5708, 1.8, 1.0, c.scale * 2.0, 0.05, u);
    qm_over(P, qa_natCol(v, 0.05), q_fillA(dv) * smoothstep(0.4, 0.7, D) * a * (1.0 - sec));
}
// PARTICLES: leaves and petals tumbling down on curling paths, pollen motes drifting with a warm glow
void qa_nature_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    int v = c.variant;
    float cs = 0.9;
    float2 g = float2(c.p.x, c.p.y - 0.45 * tm) / cs;
    float2 id = floor(g);
    float h = q_hash(id + c.seed);
    float2 pos = (id + 0.5) * cs + float2(0.25 * sin(tm * 1.7 + h * 6.28), 0.45 * tm);
    [branch] if (h < (sec > 0.5 ? 0.2 : 0.45))
    {
        float ang = tm * (2.0 + 3.0 * h) + h * 9.0;
        [branch] if (h < 0.15)
        {
            float d = length((q_rot(c.p - pos, ang)) * float2(1.0, 1.6)) - qm_w(0.07);
            qa_outline(P, d, 0.3 * a, float3(0.3, 0.15, 0.2));
            qm_over(P, qa_petalCol(v), q_fillA(d) * a);
        }
        else qaN_leaf(c.p, pos, ang, 0.2, v, 0.5 + 0.2 * h, a, P);
    }
    float2 pg = float2(c.p.x - 0.2 * tm, c.p.y + 0.15 * tm) * 2.6;
    float2 pid = floor(pg);
    float pd = length(frac(pg) - 0.5) / 2.6 - qm_w(0.015);
    float pon = step(0.88, q_hash(pid + 3.0)) * (0.5 + 0.5 * sin(tm * 3.0 + q_hash(pid) * 6.0));
    qm_over(P, float3(0.96, 0.86, 0.44), q_fillA(pd) * pon * a);
    qm_emit(P, float3(0.96, 0.86, 0.44), q_fillA(pd) * pon * a * 0.5);
}
// IMPACT: the carpet spreads (grass blades rise) -> a ring of leaves pops outward (impact window) -> 5 vines grow
// tip-first, curling, leaves sprout at their nodes, a bloom opens -> leaves drift away, the carpet erodes from the rim
void qa_nature_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = float2(c.p.x, -c.p.y) / k;
    [branch] if (abs(q.x) > 3.6 || q.y < -1.8 || q.y > 3.8) return;
    float a = c.age, calm = Q_CALM, tm = qa_tm(c);
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float2 gq = float2(q.x, q.y * 2.3);
    float gr = length(gq);
    // carpet with blades
    float R = 1.5 * q_easeOut(qm_win(a, 0.0, 0.22)) * (1.0 - qm_win(a, 0.75, 1.0));
    float edge = R - gr + 0.55 * (qa_n(gq * 2.0) - 0.5);
    float ins = q_fillA(-edge * k) * wa;
    qm_over(P, qa_natCol(v, 0.14 + 0.1 * qa_n(gq * 4.0)), ins * 0.8);
    qm_over(P, qa_natCol(v, 0.08), q_fillA(-edge * k) * (1.0 - q_fillA((-edge + 0.12) * k)) * wa * 0.8);
    float gtone;
    float grass = qaN_grass(c.p, 0.36 * k, 0.6 * k * saturate(R / 1.2), sec > 0.5 ? 0.45 : 0.8, tm, 0.12, floor(c.seed), 1.0, gtone);
    qm_over(P, qa_natCol(v, 0.22 + 0.55 * gtone), grass * ins);
    // CLIMBING VINES (round 2): 4 stems rise tip-first and coil UPWARD to 2.4-3.9 iso (1.6-2.6 cells): a sinuous path
    // x(y) whose sway grows with height, a lean, a width tapering 0.13 -> 0.05 iso, two-tone (lit left side), a dark
    // outline so the stems read on any map; alternate leaves at the nodes; a curled tendril at each growing tip
    float grow = calm > 0.5 ? qm_win(a, 0.2, 0.5) : q_easeOut(qm_win(a, 0.2, 0.6));
    float wither = qm_win(a, 0.8, 1.0);
    float topY = 0.0, topX = 0.0;
    [loop] for (int i = 0; i < 4; i++)
    {
        if (sec > 0.5 && i > 1) break;
        float fi = i;
        float h = q_hash1(fi * 3.7 + floor(c.seed));
        float x0 = (fi - 1.5) * 0.42 + (h - 0.5) * 0.2;
        float Hv = (2.4 + 1.5 * frac(h * 5.3 + fi * 0.31)) * (i == 1 ? 1.15 : 1.0);
        float Hg = Hv * grow;
        float lean = (fi - 1.5) * 0.22;
        float f = 2.1 + 0.8 * h, ph = h * 6.28 + fi;
        float yy = clamp(q.y, 0.0, Hg);
        float amp = 0.18 + 0.12 * (yy / max(Hv, 0.1));
        float xs = x0 + lean * yy + amp * sin(yy * f + ph + 0.6 * tm * (1.0 - calm));
        float dxs = lean + amp * f * cos(yy * f + ph);
        float wv = max(0.13 - 0.08 * yy / max(Hv, 0.1), 1.1 * q_px() / k);
        float dvn = (abs(q.x - xs) / sqrt(1.0 + dxs * dxs) - wv);
        dvn = q.y < 0.0 ? length(q - float2(x0, 0.0)) - wv : (q.y > Hg ? length(q - float2(xs, Hg)) - wv * 0.7 : dvn);
        // tendril: a small coil at the growing tip
        float2 tc = float2(xs + 0.12 * (fmod(fi, 2.0) < 0.5 ? 1.0 : -1.0), Hg + 0.08);
        float dt = q_sdArc(q - tc, 0.13 * saturate(grow * 1.5), fi * 1.7, 2.4) - 0.6 * wv;
        float dV = min(dvn, dt);
        float al = wa * (1.0 - wither * saturate(q.y / max(Hv, 0.1)));
        qm_shadeMap(P, q_fillA(dV * k - 1.6 * q_px()) * 0.65 * al, float3(0.05, 0.08, 0.03));
        float sideL = q.x < xs - wv * 0.2 ? 1.0 : 0.0;
        qm_over(P, qa_natCol(v, (sideL > 0.5 ? 0.6 : 0.26) + 0.12 * saturate(q.y / max(Hv, 0.1))), q_fillA(dV * k) * al);
        // leaves at the nodes once the tip has passed them
        [loop] for (int nl = 1; nl <= 4; nl++)
        {
            float yn = nl * 0.62 + 0.15 * h;
            if (yn > Hv * 0.92) break;
            float xn = x0 + lean * yn + (0.18 + 0.12 * yn / Hv) * sin(yn * f + ph + 0.6 * tm * (1.0 - calm));
            float sd = fmod(float(nl) + fi, 2.0) < 0.5 ? 1.0 : -1.0;
            float ls = 0.34 * smoothstep(yn, yn + 0.5, Hg);
            [branch] if (ls > 0.01) qaN_leaf(float2(q.x, -q.y) * k, float2(xn, -yn) * k, (sd > 0.0 ? -0.5 : -2.64) + 0.15 * sin(tm * 2.0 + nl), ls * k, v, 0.5, al, P);
        }
        if (i == 1) { topY = Hg; topX = x0 + lean * Hg + amp * sin(Hg * f + ph + 0.6 * tm * (1.0 - calm)); }
    }
    // thorns for the demonic briar replace nothing: the variant colours do the rest
    // the leaf ring popping outward
    float pop = qm_win(a, 0.2, 0.24);
    [branch] if (pop > 0.0 && a < 0.9)
    {
        float tau = a - 0.2;
        [loop] for (int j = 0; j < 8; j++)
        {
            float ang = j * 0.785 + q_hash1(j + floor(c.seed)) * 0.4;
            float rr = 0.4 + 2.2 * q_easeOut(saturate(tau * 3.0)) + 0.4 * tau;
            float2 pos = rr * float2(cos(ang), sin(ang) / 2.3) + float2(0.0, 0.3 * sin(tm * 3.0 + j)) - float2(0.0, 1.2 * tau * tau);
            qaN_leaf(q * k, pos * k, ang + tm * 3.0, 0.15 * k, v, 0.5, wa * pop * (1.0 - qm_win(a, 0.6, 0.9)), P);
        }
    }
    // bloom: rounded petals opening at the centre
    float bo = q_easeOut(qm_win(a, 0.45, 0.62)) * (1.0 - qm_win(a, 0.82, 0.95));
    [branch] if (bo > 0.0 && sec < 0.5)
    {
        // R4 minimal fix (bloom box): ONE clamped scale bs for the petal space and its distances. Before, bq divided by
        // max(bo, 0.05) but d multiplied by the raw bo, so for a tiny bo (fxc can leave ~1e-8 at the window edges) every
        // distance collapsed to ~0 and q_fillA(0) = 0.5 painted the whole early-out box beige. ba fades the sub-0.05 bud
        // in; for bo >= 0.05, bs = bo and ba = wa: unchanged.
        float bs = max(bo, 0.05), ba = wa * saturate(bo * 20.0);
        float2 bq = (q - float2(topX, topY + 0.1)) / bs;
        float2 bp = q_polar(bq * float2(1.0, 1.3));
        float pr = 0.42 * (0.55 + 0.45 * pow(abs(cos(bp.y * 2.5)), 0.6));
        float d = (bp.x - pr) * bs * k;
        qa_outline(P, d, 0.4 * ba, float3(0.3, 0.12, 0.18));
        qm_over(P, qa_petalCol(v) * (0.8 + 0.2 * saturate(1.0 - bp.x / pr)), q_fillA(d) * ba);
        qm_over(P, float3(0.96, 0.82, 0.4), q_fillA((length(bq) - 0.08) * bs * k) * ba);
    }
}
// GROUND: a living carpet in CLUMPS: tufts of 3 big tapering blades (up to ~8 px) on a jittered lattice, dense inside
// noise clumps and absent in the gaps where dark soil shows; small flowers in the clumps; a feathered rim
void qa_nature_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = inside * min(w, 1.0);
    int v = c.variant;
    float2 gq = float2(c.p.x, c.p.y * 1.5);
    float cn = qa_n(gq * 0.7 + 3.0 + c.seed * 0.01);
    float clump = smoothstep(0.5, 0.6, cn);                                  // clumps; bare map soil between them
    float soil = smoothstep(0.42, 0.5, cn) * (1.0 - clump);                  // a dark soil halo round each clump
    qm_over(P, float3(0.16, 0.12, 0.08), a * soil * 0.55);
    qm_over(P, qa_natCol(v, 0.12), a * clump * (sec > 0.5 ? 0.45 : 0.85));
    float gtone;
    float grass = qaN_grass(c.p, 0.4, 0.62, (sec > 0.5 ? 0.45 : 0.9) * clump, tm, 0.1, 5.0, 1.0, gtone);
    qm_over(P, qa_natCol(v, 0.22 + 0.55 * gtone), grass * a);
    float2 fg = gq * 1.3;
    float2 fid = floor(fg);
    float fh = q_hash(fid + 4.0);
    float2 fl = (frac(fg) - 0.5) / 1.3;
    float2 fp = q_polar(fl);
    float fd = fp.x - 0.08 * (0.6 + 0.4 * abs(cos(fp.y * 2.5)));
    [branch] if (fh < 0.14 * clump && sec < 0.5)
    {
        qa_outline(P, fd, 0.4 * a, float3(0.3, 0.12, 0.18));
        qm_over(P, qa_petalCol(v), q_fillA(fd) * a);
        qm_over(P, float3(0.96, 0.82, 0.4), q_fillA(length(fl) - qm_w(0.022)) * a);
    }
}
// RIM: a vine HEDGE along the border: a twisting two-tone stem (~4 px) with big leaves alternating on both sides,
// pointing forward along the stem, two tones; thorns when demonic
void qa_nature_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (abs(d) > 1.0) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float2 pl = q_polar(c.p);
    float R = pl.x + d;
    float u = pl.y * R;
    // round 2b: a growth envelope along the border (sampled on the circle: no seam) makes the hedge swell into leafy
    // clumps (leaves x1.5, stem 5 px) and thin to a bare stem with gaps of leafless runs (stem 2 px), so the band width
    // varies well over 2:1 and the big leaves push out past the band
    float2 dir0 = c.p / max(pl.x, 1e-3);
    float wmG;
    float gmG = qa_rimGap(pl.y, c.seed, wmG);                       // round 4 (R3 3.3): 3 real gaps in the hedge
    a *= saturate(gmG * 3.0);
    float env = smoothstep(0.35, 0.65, qa_n(dir0 * R * 0.3 + floor(c.seed) * 0.29 + 3.0)) * min(wmG, 1.0);
    float yy = d - (0.05 + 0.08 * env) * sin(u * 2.6 + 0.5 * sin(tm));
    float cs = 0.38;
    float li = floor(u / cs);
    float side = fmod(li + 64.0, 2.0) < 0.5 ? 1.0 : -1.0;
    float2 lq = float2((frac(u / cs) - 0.5) * cs, yy);
    float lsz = lerp(0.45, 1.55, env);
    float keep = step(0.12, env);
    qm_shadeMap(P, q_fillA(abs(yy) - 0.12 - 0.22 * env) * 0.3 * a, float3(0.05, 0.07, 0.03));
    [branch] if (v == QV_DEMONIC)
    {
        float th = qm_sdTriangle(float2(lq.y * side, lq.x), 0.06, 0.22);
        qm_over(P, qa_natCol(v, 0.1), q_fillA(th) * a);
    }
    else
    {
        float hl = q_hash1(li * 1.7);
        qaN_leaf(lq, float2(-0.06, 0.0), side * (1.5708 - 0.55) + 0.25 * side * sin(tm * 1.5 + li), (0.2 + 0.06 * hl) * lsz, v, 0.42 + 0.22 * hl, a * keep, P);
        // the neighbour's leaf reaching into this slot (keeps the hedge continuous)
        float2 lq2 = lq + float2(cs, 0.0);
        qaN_leaf(lq2, float2(-0.06, 0.0), -side * (1.5708 - 0.55) + 0.25 * -side * sin(tm * 1.5 + li - 1.0), (0.2 + 0.06 * q_hash1((li - 1.0) * 1.7)) * lsz, v, 0.42 + 0.22 * q_hash1((li - 1.0) * 1.7), a * keep, P);
    }
    float st = abs(yy) - qm_w(lerp(0.035, 0.07, env));
    qm_shadeMap(P, q_fillA(abs(yy) - 0.08 - 0.14 * env) * 0.45 * a, float3(0.05, 0.07, 0.03));            // dark under-band
    qa_outline(P, st, 0.8 * a, float3(0.04, 0.07, 0.03));
    qm_over(P, qa_natCol(v, yy < 0.0 ? 0.42 : 0.16), q_fillA(st) * a);
}
// TRAIL: a whirl of three leaves around a seed, a vine growing behind it along the path, leaves shed
void qa_nature_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.2 || lq.y > 0.8) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float back = -lq.y;
    float vx = 0.18 * sz * sin(back * 3.0 - tm * 2.0);
    float vf = saturate(1.0 - back / (2.6 * sz));
    float vw = qm_w(0.06 * sz) * (0.4 + 0.6 * vf);
    float dv = (abs(lq.x - vx) - vw) + step(back, 0.0) * 1e3 + step(vf, 0.0) * 1e3;
    qa_outline(P, dv, 0.4 * a * vf, float3(0.08, 0.12, 0.05));
    qm_over(P, qa_natCol(v, 0.45), q_fillA(dv) * a * vf);
    float cs = 0.5 * sz;
    float li = floor(back / cs);
    float side = fmod(li + 64.0, 2.0) < 0.5 ? 1.0 : -1.0;
    float2 lp = float2(vx, -(li + 0.5) * cs);
    [branch] if (back > 0.2 && back < 2.6 * sz) qaN_leaf(lq, lp, 1.5708 - side * 0.9, 0.24 * sz * vf, v, 0.6, a, P);
    [loop] for (int j = 0; j < 3; j++)
    {
        float ang = j * 2.094 + tm * 9.0;
        qaN_leaf(lq, float2(0.0, 0.0), ang, 0.3 * sz, v, 0.5 + 0.1 * j, a, P);
    }
    qm_over(P, qa_natCol(v, 0.7), q_fillA(length(lq) - 0.07 * sz) * a);
}
float2 qa_nature_refract(QmCtx c, float dens) { return 0.0; }

// ================================================================================================ 12 POISON
// Silhouette: low, lumpy, rolling miasma that hugs the ground and creeps; streaked curtains; bubbling droplets; spores.
// Slow and clinging. Never a cell network (acid), never rising like smoke, never glowing.
float3 qa_poisCol(int v, float x) { return qa_ramp(7, v, x); }
float3 qa_spore(int v) { return v == QV_DEMONIC ? float3(0.55, 0.16, 0.2) : (v == QV_HOLY ? float3(0.85, 0.8, 0.45) : float3(0.69, 0.44, 0.82)); }
// a cloud at q (x across, y up), round 2: built from discrete PUFFS (a jittered lattice of soft spheres, radius 0.45-0.7
// cell, 4 nearest), each shaded as a lump: chartreuse LIT TOP, violet DARK BOTTOM, a soft rim that thins to nothing.
// Each puff ROLLS: its inner texture turns round its centre (alternating senses, ~0.5 rad/s; frozen in reduced motion),
// and the puffs drift and bob slowly. Opaque (~0.85) in the core so the gas owns its hue, transparent at the edges.
void qaP_cloud(float2 q, float t, float D, float low, int v, float a, inout QmPaint P)
{
    float cs = 0.95;
    float tr = t * (1.0 - Q_CALM);
    float2 qd = q - float2(t * 0.12, 0.0);
    float2 g = qd / cs;
    float2 b0 = floor(g);
    float rho = 0.0, shade = 0.0, tex = 0.0;
    [unroll] for (int j = -1; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 id = b0 + float2(i, j);
        float2 h2 = q_hash2(id + 4.0);
        float2 cc = (id + 0.5 + (h2 - 0.5) * 0.5) * cs + float2(0.0, 0.08 * sin(t * 0.8 + h2.x * 6.0));
        float r = cs * (0.78 + 0.3 * h2.y);
        float2 rel = (qd - cc) / r;
        float dd = dot(rel, rel);
        float rk = saturate(1.0 - dd); rk *= rk;
        float sn = (h2.x > 0.5 ? 1.0 : -1.0) * (0.45 + 0.3 * h2.y);
        float2 rr = q_rot(rel, sn * tr);
        float nk = qa_n(rr * 2.6 + id * 7.13);
        rho += rk * (0.75 + 0.5 * nk);
        shade += rk * (0.5 + 0.5 * dot(rel, float2(-0.45, 0.89)) * sqrt(max(1.0 - dd, 0.0)) + 0.25 * (nk - 0.5));
        tex += rk * nk;
    }
    float sh = shade / max(rho, 1e-3);
    float m = rho * smoothstep(0.02, 0.5, D) * (0.65 + 0.3 * low);
    float cov = smoothstep(0.08, 0.55, m) * a;
    [branch] if (cov <= 0.0) return;
    float core = smoothstep(0.5, 1.1, m);
    float3 col = lerp(qa_poisCol(v, 0.04), qa_poisCol(v, 0.42 + 0.28 * saturate(sh)), smoothstep(0.3, 0.62, sh));
    qm_over(P, col, cov * (0.45 + 0.42 * core));
    qm_over(P, qa_poisCol(v, 0.74), cov * smoothstep(0.7, 0.95, sh) * 0.45);           // lit crowns of the lumps
}
// a bubble field: bubbles (3-5 px) swell, then POP: the bubble vanishes and a thin ring expands and fades
void qaP_bubbles(float2 p, float cs, float tm, float occ, float seed, int v, float a, inout QmPaint P)
{
    float2 id = floor(p / cs);
    float h = q_hash(id + seed);
    [branch] if (h < occ && a > 0.0)
    {
        float2 pos = (id + 0.3 + 0.4 * q_hash2(id + 1.0)) * cs;
        float ph = frac(tm / (1.6 + 2.0 * h) + h * 7.0);
        float alive = step(ph, 0.86);
        float pr = saturate((ph - 0.86) / 0.12);
        float r = (0.1 + 0.08 * ph) * smoothstep(0.0, 0.12, ph);
        float2 o = p - pos;
        float d = length(o) - r;
        qa_outline(P, d, 0.5 * a * alive, float3(0.16, 0.08, 0.22));
        qm_over(P, qa_poisCol(v, o.y > 0.0 ? 0.12 : 0.45), q_fillA(d) * a * alive * 0.9);
        qm_over(P, qa_poisCol(v, 0.62), q_strokeA(d + 0.6 * q_px(), 0.4 * q_px()) * a * alive * 0.7);
        qm_over(P, qa_poisCol(v, 0.95), q_fillA(length(o - QA_LIGHT * r * 0.45) - max(r * 0.22, 0.6 * q_px())) * a * alive);
        float rd = length(o) - 0.18 * (1.0 + 1.1 * pr);
        qm_over(P, qa_poisCol(v, 0.8), q_strokeA(rd, 0.45 * q_px()) * step(0.86, ph) * (1.0 - pr) * a);
    }
}
// BODY: translucent miasma filling the shape, thicker and greener at the bottom (relative to the flow), lumps rolling
// and curling slowly, bubbles in the dense part
void qa_poison_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.03) return;
    float tm = qa_tm(c);
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    float low = saturate(0.6 - q.y / max(c.scale, 0.5) * 0.5);
    // round 2c: the gas owns its edge: a slow swell / bite field and puff-scale erosion push the outline in and out,
    // so the family's box never shows as a straight side; the edge thins to nothing
    float Dg = saturate(D + 0.45 * qa_sil(q, c.seed, float2(tm * 0.05, 0.0), 1.0) - 0.25 * (1.0 - D) * qa_n(q * 1.7 + 6.0));
    qaP_cloud(q, tm, Dg * (0.75 + 0.35 * low), low, c.variant, a, P);
    qaP_bubbles(c.p, 0.55, tm, (sec > 0.5 ? 0.0 : 0.2) * smoothstep(0.5, 0.8, D), floor(c.seed) + 3.0, c.variant, a, P);
}
// PARTICLES: bubbles that swell and pop with a ring, and spores in a slow random walk
void qa_poison_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    int v = c.variant;
    qaP_bubbles(c.p, 0.6, tm, sec > 0.5 ? 0.12 : 0.24, c.seed, v, a, P);
    float2 sg = c.p * 2.2;
    float2 sid = floor(sg);
    float sh = q_hash(sid + 7.0);
    float2 sp = (sid + 0.5 + 0.3 * float2(sin(tm * 0.7 + sh * 6.0), cos(tm * 0.6 + sh * 9.0))) / 2.2;
    float sd = length(c.p - sp) - qm_w(0.02);
    qm_over(P, qa_spore(v), q_fillA(sd) * step(0.9, sh) * a);
}
// IMPACT: the cloud seeps out of the ground -> a soft puff (no flash) -> creeps outward low and slowly, rolling at the
// base, spores drift, bubbles pop -> it thins by erosion, the lumps break apart; a stained floor remains
void qa_poison_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = float2(c.p.x, -c.p.y) / k;
    [branch] if (abs(q.x) > 3.8 || q.y < -1.8 || q.y > 3.0) return;
    float a = c.age, tm = qa_tm(c), calm = Q_CALM;
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float2 gq = float2(q.x, q.y * 2.0);
    float R = 0.4 + (calm > 0.5 ? 1.8 : 2.0 * q_easeOut(qm_win(a, 0.1, 0.8))) + 0.15 * qm_win(a, 0.2, 0.25);
    float H = 0.6 + 0.9 * qm_win(a, 0.15, 0.35) * (1.0 - 0.4 * qm_win(a, 0.6, 1.0));
    // stain
    float st = q_fillA((length(gq) - R * 0.85) * k) * qm_win(a, 0.2, 0.5) * wa;
    qm_shadeMap(P, st * 0.12, float3(0.75, 0.6, 0.8));
    qm_over(P, qa_poisCol(v, 0.02), st * 0.25);
    // cloud: an ellipse of fuel flattened against the ground, eroding at the end
    float shape = 1.0 - length(float2(q.x / R, (q.y - 0.25) / H));
    float ero = qm_win(a, 0.75, 1.0);
    float D = saturate(shape * 1.6 + 0.35) * qm_win(a, 0.02, 0.2) - ero * (0.6 + 0.4 * qa_n(q * 2.0));
    [branch] if (D > 0.0) qaP_cloud(q * k, tm, D, saturate(0.8 - q.y * 0.5), v, wa, P);
    // bubbles and spores
    QmCtx c2 = c; c2.p = c.p; c2.scale = R * k;
    qa_poison_particles(c2, saturate(D * 2.0) * (1.0 - sec), wa, P);
}
// GROUND (round 2): a low clinging fog that SPILLS: the gas creeps up to ~20 % past the area's border in noise tongues
// (estimated from c.scale as the radius), so there is no circular edge; a patchy stain under the dense parts; rolling
// puffs; bubbles.
void qa_poison_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    float sc = max(c.scale, 1.0);
    float rr = length(c.p) / sc;
    float tm = qa_tm(c);
    float2 gq = float2(c.p.x, c.p.y * 1.5);
    float ang = atan2(c.p.y, c.p.x);
    float tongue = qa_n(float2(cos(ang), sin(ang)) * 1.8 + float2(tm * 0.04, c.seed * 0.013));
    float lobe = qa_n(c.p * 0.9 + 3.0);
    float edgeR = 0.62 + 0.55 * tongue + 0.15 * (lobe - 0.5);                 // 0.62-1.17 of the radius: tongues spill out
    float spill = (1.0 - smoothstep(edgeR - 0.12, edgeR + 0.04, rr)) * step(1.5, c.scale);
    float ins = c.scale >= 1.5 ? spill : inside;
    [branch] if (ins <= 0.0) return;
    float sec = qa_sec(w), a = ins * min(w, 1.0);
    float stain = smoothstep(0.45, 0.65, qa_n(gq * 0.6 + 5.0)) * inside;
    qm_over(P, qa_poisCol(c.variant, 0.03), stain * 0.35 * min(w, 1.0));
    qaP_cloud(gq * 0.8, tm * 0.7, 0.35 + 0.4 * ins * smoothstep(0.3, 0.6, qa_n(gq * 0.4 + 2.0) + 0.2), 0.8, c.variant, a * (sec > 0.5 ? 0.5 : 1.0), P);
    qaP_bubbles(c.p, 0.7, tm, sec > 0.5 ? 0.0 : 0.12, 11.0, c.variant, a * inside, P);
}
// RIM (round 2): CURTAINS. Wavy VERTICAL bands of gas rise screen-up from the border points (from the upper arc outward,
// from the lower arc into the area), each with its own width (0.3-0.55), height (0.5-1.7) and sway that grows as it
// rises; lump shading (lit tops, violet feet) and gaps between them; a low dense gas foot hugging the border.
void qa_poison_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -2.0 || d > 1.9) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float r0 = length(c.p), R = max(r0 + d, 0.5);
    float bw = 0.5;
    float dn = 0.0, hl = 0.0;
    [unroll] for (int s2 = 0; s2 < 2; s2++)
    {
        float sgn = s2 == 0 ? -1.0 : 1.0;                          // upper / lower arc base
        [unroll] for (int j = -1; j <= 1; j++)
        {
            float bi = floor(c.p.x / bw) + j;
            float xc = (bi + 0.5) * bw;
            [branch] if (abs(xc) >= R * 0.98) continue;
            float yb = sgn * sqrt(R * R - xc * xc);
            float hb = q_hash1(bi * 1.37 + s2 * 7.1 + floor(c.seed));
            float H = 1.1 + 1.3 * hb;                                 // round 2c: taller, very varied (1.1-2.4)
            float hgt = yb - c.p.y;                                   // height above the base, screen-up positive
            float sway = (0.06 + 0.14 * saturate(hgt / H)) * sin(hgt * 2.4 - tm * 1.0 + hb * 6.0);
            float wd = (0.15 + 0.1 * frac(hb * 5.3)) * (1.0 + 0.35 * saturate(hgt / H));       // narrow bands that widen as they rise
            float x = abs(c.p.x - xc - sway) / wd;
            // the band stays dense up to ~60 % of its height, then frays into the air (no bulb top)
            float env = smoothstep(-0.2, 0.1, hgt) * (1.0 - smoothstep(H * 0.55, H, hgt + 0.25 * (qa_n(float2(bi, hgt * 2.0 - tm * 0.4)) - 0.5)));
            // vertical STREAKS inside each curtain (noise stretched along the band) so it reads as hanging gas
            float strk = qa_n(float2((c.p.x - xc - sway) * 9.0 + bi * 3.1, hgt * 0.7 - tm * 0.25 * (1.0 - Q_CALM)));
            float k = saturate(1.0 - x * x) * env * step(0.2, hb) * (0.55 + 0.75 * strk);
            if (k > dn) { dn = k; hl = saturate(hgt / H); }
        }
    }
    float fn = qa_n(float2(atan2(c.p.y, c.p.x) * 3.0 * R / 3.8, tm * 0.2));
    float foot = (1.0 - smoothstep(0.0, 0.1 + 0.35 * fn, abs(d + 0.05))) * smoothstep(0.3, 0.5, fn);
    float m = max(dn, foot * 0.9);
    hl = dn > foot * 0.9 ? hl : 0.5 + 0.5 * saturate(-d / 0.3);
    float cov = smoothstep(0.03, 0.75, m) * a;                       // round 2c: soft gas edges, not solid blades
    float lump = qa_n(float2(c.p.x * 3.0, c.p.y * 2.5 + tm * 0.35 * (1.0 - Q_CALM)));
    float3 col = lerp(qa_poisCol(v, 0.05), qa_poisCol(v, 0.42 + 0.25 * lump), smoothstep(0.2, 0.7, hl + 0.3 * (lump - 0.5)));
    qm_over(P, col, cov * (0.45 + 0.4 * smoothstep(0.4, 0.9, m)));
    qm_over(P, qa_poisCol(v, 0.72), cov * smoothstep(0.75, 0.95, hl) * 0.4);
}
// TRAIL: a DRIPPING GLOB (round head with a hanging drip, violet underside, highlight), drops shed behind it falling
// screen-down, and a lingering LOW cloud that sinks and spreads behind it
void qa_poison_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.8 || lq.y > 0.9) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float2 dL = normalize(c.dir + float2(1e-5, 0.0));          // screen-down (0, 1) expressed in the (across, along) frame
    float back = -lq.y;
    float sink = 0.14 * min(back, 3.0 * sz);
    float xc = dL.x * sink;
    float wid = (0.22 + 0.3 * saturate(back / (3.0 * sz))) * sz * saturate(1.0 - back / (5.0 * sz));
    float D = saturate(1.0 - abs(lq.x - xc) / max(wid, 0.05)) * step(0.0, back);
    [branch] if (D > 0.0) qaP_cloud(float2(lq.x, lq.y + tm * 0.3), tm, D * 1.25, saturate(0.5 + dL.x * (lq.x - xc) / max(wid, 0.05)), v, a * (1.0 - along * 0.6), P);
    // shed drops falling
    float cs = 0.55 * sz;
    float di = floor(back / cs);
    [branch] if (back > 0.3 && back < 2.0 * sz && q_hash1(di * 3.7 + floor(c.seed)) < 0.6)
    {
        float tb = (di + 0.3 + 0.4 * q_hash1(di * 1.3)) * cs;
        float fall = 0.35 * tb * tb / sz;
        float2 dp = float2(0.0, -tb) + dL * fall;
        float2 o = lq - dp;
        float dd = length(float2(dot(o, float2(-dL.y, dL.x)), dot(o, dL) * 0.75)) - 0.08 * sz;
        float fa = saturate(1.4 - tb / (1.4 * sz));
        qa_outline(P, dd, 0.4 * a * fa, float3(0.16, 0.08, 0.22));
        qm_over(P, qa_poisCol(v, 0.48), q_fillA(dd) * a * fa);
    }
    // the glob with its hanging drip
    float dg = length(lq) - 0.21 * sz;
    float sw = 0.6 + 0.4 * sin(tm * 5.0);
    float dd2 = q_sdSeg(lq, float2(0.0, 0.0), dL * 0.34 * sz * sw) - 0.075 * sz;
    float kk = 0.08 * sz;
    float hh = saturate(0.5 + 0.5 * (dd2 - dg) / kk);
    float dgl = lerp(dd2, dg, hh) - kk * hh * (1.0 - hh);
    qa_outline(P, dgl, 0.55 * a, float3(0.16, 0.08, 0.22));
    qm_over(P, qa_poisCol(v, dot(lq, dL) > 0.05 * sz ? 0.12 : 0.42), q_fillA(dgl) * a);
    qm_over(P, qa_poisCol(v, 0.95), q_fillA(length(lq + dL * 0.09 * sz) - max(0.045 * sz, 0.7 * q_px())) * a);
}
float2 qa_poison_refract(QmCtx c, float dens) { return 0.0; }

// ================================================================================================ 13 ACID
// Silhouette: spatter blobs with satellite drops and a bright meniscus rim; sizzling bubbles that pop; eaten pits that
// smoke. Fast spatter, then sizzle; yellow-green drying to olive.
float3 qa_acidCol(int v, float x) { return qa_ramp(8, v, x); }
float3 qa_acidDry(int v, float x, float dry) { return lerp(qa_acidCol(v, x), float3(0.42, 0.42, 0.17) * (0.6 + 0.6 * x), dry * 0.6); }
// bubbles inside an acid body (>= 2.5 px): swell with a bright rim and a glint, then pop: a ring and two spit drops
void qaA_bubbles(float2 p, float t, float on, int v, float a, inout QmPaint P, float occ = 0.32)
{
    float cs = 0.36;
    float2 id = floor(p / cs);
    float h = q_hash(id + 3.3);
    float al = on * a;
    [branch] if (h < occ && al > 0.0)
    {
        float ph = frac(t / (0.35 + 0.3 * h) + h * 5.0);
        float2 pos = (id + 0.3 + 0.4 * q_hash2(id)) * cs;
        float r = (0.085 + 0.06 * ph) * smoothstep(0.0, 0.15, ph);
        float pop = step(0.86, ph);
        float2 o = p - pos;
        float d = length(o) - r;
        qm_over(P, qa_acidCol(v, 0.5), q_fillA(d) * al * (1.0 - pop) * 0.85);
        qm_over(P, qa_acidCol(v, 0.9), q_strokeA(d + 0.5 * q_px(), 0.5 * q_px()) * al * (1.0 - pop));
        qm_over(P, qa_acidCol(v, 0.99), q_fillA(length(o - QA_LIGHT * r * 0.45) - 0.7 * q_px()) * al * (1.0 - pop));
        float pr = saturate((ph - 0.86) / 0.14);
        qm_over(P, qa_acidCol(v, 0.88), q_strokeA(length(o) - 0.14 * (1.0 + pr), 0.5 * q_px()) * pop * al * (1.0 - pr));
        float2 s1 = float2(-0.1, 0.12) * (1.0 + 2.0 * pr), s2 = float2(0.12, 0.09) * (1.0 + 2.0 * pr);
        qm_over(P, qa_acidCol(v, 0.8), max(q_fillA(length(o - s1) - 0.8 * q_px()), q_fillA(length(o - s2) - 0.8 * q_px())) * pop * al);
    }
}
// acrid SMOKE rising above x0 (q.y up): a dark grey-green plume that widens (0.1 -> 0.38 cell) and sways as it rises,
// lumpy, fading by ~1 cell (round 2: visible, not a hairline)
void qaA_smoke(float2 q, float t, float x0, float a, inout QmPaint P)
{
    float y = q.y;
    [branch] if (a <= 0.0 || y < -0.05 || y > 1.1) return;
    float sway = 0.09 * sin(y * 5.0 - t * 3.0) * saturate(y * 2.0);
    float wd = 0.08 + 0.18 * saturate(y);
    float x = (q.x - x0 - sway) / wd;
    float n = qa_n(float2(q.x * 5.0, y * 4.0 - t * 2.5));
    float m = saturate(1.0 - x * x) * smoothstep(0.0, 0.12, y) * (1.0 - smoothstep(0.45, 1.05, y)) * (0.5 + 0.7 * n);
    float cov = smoothstep(0.15, 0.5, m) * a;
    qm_shadeMap(P, cov * 0.55, float3(0.2, 0.22, 0.15));
    qm_over(P, float3(0.24, 0.28, 0.18), cov * 0.6);
    qm_over(P, float3(0.38, 0.42, 0.28), cov * smoothstep(0.5, 0.9, n) * 0.35);
}
// BODY: spatter filling the shape with a lobed, irregular edge, satellite drops beyond it, a bright meniscus, bubbles,
// dark eaten spots; dries towards olive from the edge as it ages
void qa_acid_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.01) return;
    float tm = qa_tm(c);
    int v = c.variant;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    float lob = qa_n(q * 2.6 + c.seed * 0.1) - 0.5;
    float F = D + lob * 0.55 + qa_sil(q, c.seed, 0.0, 1.0);
    float dd = (0.5 - F) * 0.55;
    float cov = q_fillA(dd) * a;
    // satellites: dots along the edge band outside the body
    float2 sg = q * 4.0;
    float2 sid = floor(sg);
    float sd = length(frac(sg) - 0.3 - 0.4 * q_hash2(sid)) / 4.0 - qm_w(0.02 + 0.015 * q_hash(sid + 1.0));
    float sat = q_fillA(sd) * step(0.62, q_hash(sid + 2.0)) * step(0.05, D) * (1.0 - q_fillA(dd)) * step(F, 0.5) * step(0.22, F) * a;
    qm_over(P, qa_acidCol(v, 0.6), sat);
    [branch] if (cov <= 0.0) return;
    float dry = saturate(c.age * 1.4 - 0.3) * (1.0 - smoothstep(0.5, 0.9, F));
    qm_shadeMap(P, cov * 0.3, float3(0.3, 0.32, 0.2));
    float tone = smoothstep(0.3, 0.7, qa_n(q * 1.7 + 3.0));
    qm_over(P, qa_acidDry(v, 0.18 + 0.5 * tone, dry), cov * 0.88);
    qm_over(P, qa_acidCol(v, 0.75), q_strokeA(frac(tone * 5.0) - 0.5, 0.06) * cov * 0.35);
    float men = q_fillA(dd) * (1.0 - q_fillA(dd + qm_w(0.022)));
    qm_over(P, qa_acidDry(v, 0.8, dry), men * a);
    float pit = smoothstep(0.7, 0.82, qa_r(q * 2.2 + 11.0));
    qm_over(P, qa_acidCol(v, 0.02), pit * cov * 0.85);
    qaA_smoke(float2(frac(q.x / 0.9) * 0.9 - 0.45, q.y - floor(q.y / 1.2) * 1.2), tm + floor(q.x / 0.9), 0.0, cov * 0.6, P);
    qaA_bubbles(q, tm, cov * step(0.0, -dd - 0.05) * (1.0 - Q_CALM * 0.0), v, 1.0 - sec * 0.5, P);
}
// PARTICLES: popping bubbles, thin acrid smoke rising from pits, fast satellite drops spattering out
void qa_acid_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    int v = c.variant;
    float cs = 1.0;
    float2 id = floor(c.p / cs);
    float h = q_hash(id + c.seed + 1.0);
    float2 base = (id + 0.5) * cs;
    float2 lq = float2(c.p.x - base.x, base.y - c.p.y);
    [branch] if (h < (sec > 0.5 ? 0.25 : 0.5))
    {
        float pd = length(lq * float2(1.0, 2.2)) - 0.12;
        qm_over(P, qa_acidCol(v, 0.05), q_fillA(pd) * a * 0.7);
        qaA_smoke(lq, tm + h * 3.0, 0.0, a, P);
        float ph = frac(tm * 1.6 + h);
        float2 dp = float2((h - 0.25) * 2.0, 0.0) * ph * 1.2 + float2(0.0, 1.6 * ph - 3.0 * ph * ph);
        float sd = q_sdSeg(lq, dp, dp - float2((h - 0.25) * 2.0, 1.6 - 6.0 * ph) * 0.03) - qm_w(0.02);
        qm_over(P, qa_acidCol(v, 0.7), q_fillA(sd) * a * (1.0 - ph));
    }
    qaA_bubbles(c.p, tm, step(0.5, region), v, a * 0.8, P, sec > 0.5 ? 0.05 : 0.1);
}
// IMPACT: a drop arcs in -> spatter (impact window, no white): 7 blobs flung radially fast with satellites -> sizzle:
// bubbles pop at 6-10 Hz, pits darken and widen, smoke wisps rise -> the body dries from the edges to olive
void qa_acid_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = float2(c.p.x, -c.p.y) / k;
    [branch] if (abs(q.x) > 3.5 || q.y < -1.8 || q.y > 3.0) return;
    float a = c.age, tm = qa_tm(c), calm = Q_CALM;
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float2 gq = float2(q.x, q.y * 2.0);
    // the falling drop
    [branch] if (a < 0.12)
    {
        float y = 2.5 * (1.0 - qm_win(a, 0.0, 0.11));
        float dd = length((q - float2(0.0, y)) * float2(1.0, 0.75)) - 0.14;
        qm_over(P, qa_acidCol(v, 0.55), q_fillA(dd * k) * wa);
    }
    float sp = calm > 0.5 ? qm_win(a, 0.1, 0.3) : q_easeOut(qm_win(a, 0.1, 0.17));
    float fl = calm > 0.5 ? qm_win(a, 0.1, 0.35) : q_easeOut(qm_win(a, 0.1, 0.23));    // flung blobs travel out
    float land = qm_win(a, 0.2, 0.26);
    [branch] if (sp > 0.0)
    {
        float dS = length(gq) - 0.45 * sp;
        [loop] for (int i = 0; i < 6; i++)
        {
            float2 hh = q_hash2(float2(i * 1.9, floor(c.seed) + 4.0));
            float ang = (i + hh.x * 0.6) * 1.0472;
            float2 bc = (0.45 + 0.5 * hh.y) * sp * float2(cos(ang), sin(ang));
            dS = qm_smin(dS, length(gq - bc) - (0.3 - 0.1 * hh.y) * sp, 0.18);
        }
        // blobs FLUNG radially to a 4-5 cell span: stretched with a tail while flying, round splats once landed,
        // each with satellite drops beyond it
        [loop] for (int f = 0; f < 6; f++)
        {
            float2 hh = q_hash2(float2(f * 2.7, floor(c.seed) + 9.0));
            float ang = (f + 0.5 + (hh.x - 0.5) * 0.7) * 1.0472;
            float2 dir = float2(cos(ang), sin(ang));
            float dist = (1.3 + 0.95 * hh.y) * fl;
            float2 bc = dist * dir;
            float rb = 0.11 + 0.1 * hh.x;
            float2 lb = float2(dot(gq - bc, dir), dot(gq - bc, float2(-dir.y, dir.x)));
            float str = 1.0 + 0.35 * (1.0 - land);
            float db = length(lb / float2(str, 1.0 / str * 1.4)) - rb * 1.1;
            // a tapering TAIL behind the flying drop (teardrop), shrinking as it lands
            float tl = 0.55 * (1.0 - land) * fl;
            float tu = saturate(-lb.x / max(tl, 1e-3));
            float tail = tl > 0.01 && lb.x < 0.0 ? max(length(float2(lb.x + tu * tl, lb.y)) , 0.0) - rb * 0.95 * (1.0 - tu) : 1e3;
            tail = lb.x < -tl ? 1e3 : tail;
            dS = min(dS, min(db, tail));
            dS = min(dS, length(gq - bc * (1.15 + 0.08 * hh.y) - float2(-dir.y, dir.x) * 0.12 * (hh.x - 0.5)) - 0.045 * land);
            dS = min(dS, length(gq - bc * 1.3) - 0.03 * land);
        }
        dS += (qa_n(gq * 6.0) - 0.5) * 0.05;
        float d = dS * k / 1.4;
        float dry = qm_win(a, 0.65, 1.0) * saturate(1.0 + dS * 2.0);
        float cov = q_fillA(d) * wa;
        qm_shadeMap(P, cov * 0.3, float3(0.3, 0.32, 0.2));
        qa_outline(P, d, 0.4 * wa, float3(0.18, 0.2, 0.06));
        qm_over(P, qa_acidDry(v, 0.45, dry), cov * 0.9);
        // SIZZLE: the meniscus flickers at 12 Hz (frozen in reduced motion) and spits tiny drops above the edge
        float sid = calm > 0.5 ? 0.0 : floor(c.ts * 12.0);
        float fz = qa_n(gq * 7.0 + sid * 3.17);
        float sizz = qm_win(a, 0.22, 0.3) * (1.0 - qm_win(a, 0.8, 1.0));
        float men = q_fillA(d) * (1.0 - q_fillA(d + qm_w(0.022)));
        qm_over(P, qa_acidDry(v, 0.84, dry), men * wa * lerp(1.0, 0.45 + 0.9 * fz, sizz));
        float2 spg = gq * 3.0 + float2(0.0, sid * 0.37);
        float2 spi = floor(spg);
        float spd = length((frac(spg) - 0.5) / 3.0) - 0.7 * q_px() / k;
        float spit = step(0.82, q_hash(spi + sid)) * step(0.0, dS + 0.04) * step(dS, 0.18) * sizz;
        qm_over(P, qa_acidCol(v, 0.85), q_fillA(spd * k) * spit * wa);
        // pits darkening and widening
        float th = 0.86 - 0.12 * qm_win(a, 0.2, 0.8);
        float pit = smoothstep(th, th + 0.04, qa_r(gq * 3.0 + 7.0)) * cov;
        qm_over(P, qa_acidCol(v, 0.03), pit * 0.85);
        qaA_bubbles(gq * k, tm * 1.5, step(a, 0.85) * cov * step(0.2, a), v, 1.0, P);
    }
    [branch] if (a > 0.2 && sec < 0.5)
    {
        [loop] for (int j = 0; j < 3; j++)
        {
            float x0 = (j - 1.0) * 0.55 + 0.1 * q_hash1(j);
            qaA_smoke((q - float2(x0, 0.05)) * 0.6, tm + j, 0.0, wa * qm_win(a, 0.25, 0.4) * (1.0 - qm_win(a, 0.8, 1.0)), P);
        }
    }
}
// GROUND (round 2): a corroded floor that owns its edge. A patchy olive EATEN STAIN with a ragged border, PITTED with
// small craters (dark hole, lit lower lip); 3-4 POOLS of very different sizes (one large, the others ever smaller, two
// of them merging) with a lobed outline, a dark inner ring, a bright raised MENISCUS and bubbles; large SMOKING pits
// with dark grey-green smoke rising.
void qa_acid_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = inside * min(w, 1.0);
    int v = c.variant;
    float sc = max(c.scale, 1.0);
    float2 gq = float2(c.p.x, c.p.y * 1.5);
    float rr = length(c.p) / sc;
    float pf = qa_n(gq * 0.5 + c.seed * 0.017) + 0.12 * (qa_n(gq * 2.0) - 0.5) + 0.5 * (0.62 - rr);
    float stain = smoothstep(0.5, 0.53, pf) * a;
    qm_over(P, qa_acidDry(v, 0.12, 1.0), stain * 0.6);
    qm_over(P, qa_acidDry(v, 0.55, 0.8), (1.0 - smoothstep(0.0, 0.015, abs(pf - 0.515))) * a * 0.7);   // eaten edge
    // pitted floor
    float2 pg = gq * 3.2;
    float2 pid = floor(pg);
    float ph = q_hash(pid + 21.0);
    [branch] if (ph < 0.45 && stain > 0.0)
    {
        float2 pp = (frac(pg) - 0.5 - (q_hash2(pid + 2.0) - 0.5) * 0.3) / 3.2;
        float pr = (0.05 + 0.06 * ph / 0.45);
        float dp = length(pp * float2(1.0, 1.3)) - pr;
        float dl = length((pp - float2(0.0, 0.025)) * float2(1.0, 1.3)) - pr;
        qm_over(P, qa_acidDry(v, 0.55, 0.5), q_fillA(dl) * (1.0 - q_fillA(dp)) * stain * 0.8);
        qm_over(P, qa_acidCol(v, 0.02), q_fillA(dp) * stain * 0.85);
    }
    // pools of very different sizes
    float hs = q_hash1(floor(c.seed) * 0.37 + 1.3);
    float an0 = hs * Q_TAU;
    float2 s0 = float2(cos(an0), sin(an0)) * sc * 0.18;
    float R0 = sc * 0.27;
    float an1 = an0 + 2.2 + hs;
    float R1 = sc * 0.13;
    float2 s1 = s0 + float2(cos(an1), sin(an1)) * (R0 + R1 * 0.7);          // merges with the big pool
    float an2 = an0 + 3.6;
    float R2 = sc * 0.075;
    float2 s2 = float2(cos(an2), sin(an2)) * sc * 0.55;
    float an3 = an0 + 5.0;
    float R3 = sc * 0.045;
    float2 s3 = float2(cos(an3), sin(an3)) * sc * 0.62;
    float2 gp = c.p * float2(1.0, 1.25);
    float lob = (qa_n(c.p * 2.4 + 7.0) - 0.5) * 0.22;
    float dpl = qm_smin(length(gp - s0 * float2(1.0, 1.25)) - R0, length(gp - s1 * float2(1.0, 1.25)) - R1, 0.35);
    dpl = min(dpl, length(gp - s2 * float2(1.0, 1.25)) - R2);
    dpl = sec > 0.5 ? dpl : min(dpl, length(gp - s3 * float2(1.0, 1.25)) - R3);
    dpl += lob;
    float d = dpl / 1.15;
    float cov = q_fillA(d) * a;
    qa_outline(P, d, 0.5 * a, float3(0.16, 0.18, 0.05));
    qm_over(P, qa_acidCol(v, 0.4 + 0.12 * smoothstep(0.0, -0.4, dpl)), cov * 0.94);
    qm_over(P, qa_acidCol(v, 0.12), q_strokeA(d + max(0.07, 1.6 * q_px()), 0.7 * q_px()) * cov * 0.75);
    qm_over(P, qa_acidCol(v, 0.86), q_fillA(d) * (1.0 - q_fillA(d + qm_w(0.028))) * a);
    qaA_bubbles(c.p, tm, cov * step(dpl, -0.08), v, 1.0, P);
    // large smoking pits on the stain
    float2 sg = gq / 1.9 + 0.37;
    float2 sid = floor(sg);
    [branch] if (q_hash(sid + 6.0) < (sec > 0.5 ? 0.15 : 0.3) && d > 0.05)
    {
        float2 b = (sid + 0.5) * 1.9 - 0.37 * 1.9;
        float2 lq = float2(gq.x - b.x, b.y - gq.y);
        float dp = length(lq * float2(1.0, 1.6)) - 0.13;
        qm_over(P, qa_acidDry(v, 0.5, 0.6), q_fillA(length((lq + float2(0.0, 0.03)) * float2(1.0, 1.6)) - 0.13) * (1.0 - q_fillA(dp)) * a);
        qm_over(P, qa_acidCol(v, 0.02), q_fillA(dp) * a * 0.9);
        qaA_smoke(float2(lq.x, lq.y / 1.5), tm + q_hash(sid) * 5.0, 0.0, a, P);
    }
}
// RIM (round 2): a corrosive SEEP band 2-6 px wide (its width varies along the border), lumpy, with a bright meniscus and
// bubbles, over a dark under-stroke; DRIPS run DOWN the screen from it (from the upper arc into the area, from the lower
// arc out of it), each growing, necking into a bulb and falling on its own cycle; SMOKING PITS on the band.
void qa_acid_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -1.0 || d > 0.9) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float2 pl = q_polar(c.p);
    float R = max(pl.x + d, 0.5);
    float u = pl.y * R;
    // round 2c: the seep varies ~5:1 (1-7 px), wanders in and out of the border and breaks in 2-4 places (eaten
    // through), so the band never reads as a clean circle
    float nw = qa_n(float2(u * 0.6, 2.0 + c.seed * 0.01));
    float hw = 0.035 + 0.2 * smoothstep(0.25, 0.75, nw) * smoothstep(0.25, 0.75, nw);
    float brk = smoothstep(0.3, 0.4, qa_n(float2(u * 0.3, 17.0 + c.seed * 0.01)));
    hw = lerp(-0.02, hw, brk);
    float wmG;
    float gmG = qa_rimGap(pl.y, c.seed, wmG);                       // round 4: 3 eaten-through gaps, width >= 2:1
    hw = hw * wmG * 1.25 - 0.1 * (1.0 - gmG);
    a *= saturate(gmG * 3.0);
    float bd = abs(d - 0.04 - 0.12 * (qa_n(float2(u * 1.2, 5.0)) - 0.5)) - hw;
    // drips running down-screen
    float cs = 0.3;
    float bx = floor(c.p.x / cs);
    float xc = (bx + 0.5) * cs;
    [unroll] for (int s2 = 0; s2 < 2; s2++)
    {
        float sgn = s2 == 0 ? -1.0 : 1.0;
        float hb = q_hash1(bx * 1.37 + s2 * 5.1 + floor(c.seed));
        [branch] if (abs(xc) < R * 0.97 && hb < 0.42)
        {
            float y0 = sgn * sqrt(R * R - xc * xc);
            float cyc = frac(tm * (0.35 + 0.3 * hb) + hb * 7.0);
            float L = (0.2 + 0.55 * frac(hb * 9.1)) * (Q_CALM > 0.5 ? 0.7 : cyc);
            float2 dq = c.p - float2(xc + 0.04 * (hb - 0.2), y0);
            float tu = saturate(dq.y / max(L, 1e-3));
            float dr = length(float2(dq.x, dq.y - tu * L)) - max(lerp(0.075, 0.045, tu), 0.75 * q_px());
            float bulb = length(dq - float2(0.0, L + 0.03)) - 0.085 * (0.65 + 0.35 * cyc);
            bd = qm_smin(bd, min(dr, bulb), 0.05);
        }
    }
    float cov = q_fillA(bd) * a;
    qm_underStroke(P, bd, 0.05, 0.5 * a, float3(0.08, 0.09, 0.03));
    qm_over(P, qa_acidCol(v, 0.42 + 0.1 * qa_n(float2(u * 2.0, d * 4.0))), cov * 0.92);
    qm_over(P, qa_acidCol(v, 0.84), q_fillA(bd) * (1.0 - q_fillA(bd + qm_w(0.022))) * a);
    qaA_bubbles(float2(u, d), tm, cov, v, 1.0, P);
    // smoking pits on the band
    float pc = 1.3;
    float pi = floor(u / pc);
    float hp = q_hash1(pi * 2.3 + floor(c.seed));
    [branch] if (hp < 0.6)
    {
        float pa = ((pi + 0.5 + (hp - 0.3) * 0.6) * pc) / R;
        float2 pp = (R - 0.04) * float2(cos(pa), sin(pa));
        float2 lq = float2(c.p.x - pp.x, pp.y - c.p.y);
        float dp = length(lq * float2(1.0, 1.5)) - 0.075;
        qm_over(P, qa_acidCol(v, 0.02), q_fillA(dp) * a * 0.9);
        qaA_smoke(lq, tm + hp * 6.0, 0.0, a * 0.9, P);
    }
}
// TRAIL: a glob that wobbles in flight, shedding drips that fall and spatter
void qa_acid_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.2 || lq.y > 0.8) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float dg = (length(lq * float2(1.0, 0.75 + 0.1 * sin(tm * 25.0))) - 0.2 * sz);
    dg = qm_smin(dg, length(lq - float2(0.0, -0.3 * sz)) - 0.09 * sz, 0.1 * sz);
    qa_outline(P, dg, 0.45 * a, float3(0.18, 0.2, 0.06));
    qm_over(P, qa_acidCol(v, 0.5), q_fillA(dg) * a);
    qm_over(P, qa_acidCol(v, 0.85), q_fillA(dg) * (1.0 - q_fillA(dg + qm_w(0.022))) * a);
    qm_over(P, qa_acidCol(v, 0.98), q_fillA(length(lq - QA_LIGHT * 0.09 * sz) - qm_w(0.012)) * a);
    [loop] for (int j = 0; j < 4; j++)
    {
        float ph = frac(tm * 2.0 + j * 0.25);
        float2 hh = q_hash2(float2(j, floor(tm * 2.0 + j * 0.25)));
        float2 pos = float2((hh.x - 0.5) * 0.3 * sz, -(0.3 + 1.6 * ph) * sz);
        float2 pw = qa_world(pos, c.dir) + float2(0.0, 1.6 * ph * ph * sz);
        float dd = q_sdSeg(c.p, pw, pw - float2(0.0, 0.08 * sz)) - qm_w(0.025 * sz);
        qm_over(P, qa_acidCol(v, 0.6), q_fillA(dd) * (1.0 - ph) * a);
    }
}
float2 qa_acid_refract(QmCtx c, float dens) { return 0.0; }

// ================================================================================================ 24 FORCE
// Silhouette (round 3, MATTER_REVIEW_R2 force): KINETIC SHOCK carried by matter, not by lines or rings. A blow lands:
// a 2-frame impact frame (dark radial wedges of uneven length and a few short converging focus wedges), then a
// DIRECTIONAL BLAST along the strike: lumpy dust puffs smeared back towards the contact (motion smear, fast then slow),
// displaced chips on ballistic arcs with short smears that land and skid, scuffs gouged into the floor in the blast fan,
// a pounded hollow; the dust settles and thins. Pressure is shown on matter only: puffs, chips, scuffs and a soft
// pressed-dark wedge of map behind the front; no shock ring, no hairline, no concentric ellipse. Warm ochre and bronze
// (ART_DIRECTION sheet 24), never beige-white. (qm_refract has no impact context, request 1: the displacement is painted.)
float3 qa_forceCol(int v, float x) { return qa_ramp(9, v, x); }
// a tapered stroke from A (root half-width hw) to B (point); returns the distance and the position along it in t
float qaF2_taper(float2 q, float2 A, float2 B, float hw, out float t)
{
    float2 ba = B - A;
    t = saturate(dot(q - A, ba) / max(dot(ba, ba), 1e-5));
    return length(q - A - ba * t) - hw * (1.0 - t * 0.92);
}
// one lumpy DUST PUFF (cauliflower) at pc of radius r, with a dust smear of length sm dragged back along -tv (where it
// came from); returns its distance; lit 0..1: lit upper-left lumps, shaded underside, the smear darker
float qaF3_puff(float2 q, float2 pc, float r, float2 tv, float sm, float sd, out float lit)
{
    float2 l = q - pc;
    float rr = max(r, 0.03);
    float n = qa_n(l / rr * 1.9 + sd * 7.31);
    float n2 = qa_n(l / rr * 4.6 - sd * 3.1);
    float tt;
    float ds = qaF2_taper(q, pc, pc - tv * sm, rr * 0.8, tt) - rr * 0.44 * tt + rr * 0.3 * (n - 0.5);   // round 4b: blunt smear (no leaf tip)
    float d = min(length(l) - rr * (0.7 + 0.55 * n), ds) + rr * 0.3 * (n2 - 0.5);   // wispy, cauliflower edge
    lit = saturate(0.5 + 0.7 * dot(l / rr, QA_LIGHT) + 0.7 * (n - 0.5) - 0.35 * tt * step(ds, length(l) - rr * 0.7));
    return d;
}
// paint a dust mass: a soft pressed shadow on the map under it, a 1 px dark under-edge (contrast floor) and the dust
// round 3: dust, not stone: a thin, soft, translucent edge thickening inwards, low internal contrast, a light under-edge
void qaF3_dust(float d, float lit, float al, int v, inout QmPaint P)
{
    // round 3b: a crisp 1.5 px dark under-edge (contrast floor on busy maps, R2 cross-cutting 6) and only a faint cast
    // shadow; 3a's wide soft halo darkened many map pixels into dark teal (own hue 0.44 in the first 3a production)
    // round 3c: denser dust (a translucent ochre edge over the teal map mixes to olive / green, 90-150 deg)
    // round 4b: the under-edge is the dust's own darkest stop painted over the map (a multiplied shade of the teal floor
    // stays teal), and the faint cast shadow is fainter still
    qm_over(P, qa_forceCol(v, 0.0) * 0.8, 0.72 * al * q_fillA(d - 1.5 * q_px()) * (1.0 - q_fillA(d)));
    qm_shadeMap(P, qm_soft(d - 0.05, 0.12) * al * 0.07, float3(0.22, 0.17, 0.12));
    float body = saturate(-d / 0.22);                        // a soft rim, a dense core (~3 px in)
    // round 4: a darker underside (0.3 stop, was 0.4) under a lit crown, so each mass has weight; not so dark that the
    // dust turns to stone
    qm_over(P, qa_forceCol(v, 0.3 + 0.52 * lit), qm_soft(d, 0.06) * al * (0.74 + 0.24 * body));
}
// round 4: stretch a point about pc along the unit axis ax by st (> 1 elongates a puff st:1 along the push)
float2 qaF4_str(float2 q, float2 pc, float2 ax, float st) { float2 l = q - pc; return pc + l - ax * dot(l, ax) * (1.0 - 1.0 / st); }
// round 4 (contract 7f): the travelling PRESSURE FRONT of a blow, shared by the impact painting and the impact lens.
// Floor-plane radius of the front at age a in direction cosine cs (to the blast): it races out (ease-out) from 0.10 and
// reaches 2.1 floor units downstream but only 0.8 upstream, so it is a bow wave, never a concentric ring
float qaF4_front(float a, float cs, float jit) { return 0.2 + lerp(0.6, 1.95, smoothstep(-0.6, 0.9, cs)) * (0.85 + 0.3 * jit) * q_easeOut(qm_win(a, 0.08, 0.34)); }
// BODY: compressed air pushing dust: crests of dust travel through the shape from its lower left towards its upper
// right (one blast direction), each a lumpy wave with a sharp, lit, pressed leading edge and a smeared tail that thins
// and breaks into clumps, chips tumbling just ahead of each crest; a thin churned haze between. The outline is the
// dust's own (swell / bite field), never the family's box.
void qa_force_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.03) return;
    float tm = qa_tm(c);
    int v = c.variant;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    float Ds = saturate(D + 0.5 * qa_sil(q, c.seed, float2(0.0, -0.25 * tm), 1.0));
    float2 B = float2(0.5, 0.866);
    float s = dot(q, B), u = dot(q, float2(B.y, -B.x));
    float per = 1.9;
    float ph = s - tm * 1.7 + 0.2 * u * u + 0.6 * qa_n(float2(u * 0.45, 2.0 + floor(c.seed) * 0.1));   // round 3b: crests are ARCS bowed forward (3a: 0.1, nearly straight bands that read as sand strata)
    float id = floor(ph / per);
    float db = per - frac(ph / per) * per;              // distance behind the next crest (0 at its leading edge)
    float e = 0.5 * (qa_n(float2(u * 2.6, (id + 1.0) * 3.7)) - 0.5) + 0.25 * (qa_n(float2(u * 6.0, s * 4.0 + id)) - 0.5);
    float dbe = max(db + e, 0.0);
    float cl = qa_n(float2(u * 1.5 + id * 5.1, db * 1.1 + id * 2.3));
    float tail = exp(-dbe / 0.6);
    float brk = smoothstep(0.38, 0.55, qa_n(float2(u * 0.8 + id * 7.7, id * 1.3)));     // each crest breaks into 2-3 clumps
    float cov = saturate(tail * 1.35 - 0.2) * smoothstep(0.3, 0.55, cl + 0.35 * tail) * smoothstep(0.25, 0.55, Ds) * brk;
    // round 4b: the haze comes in denser tufts with crisper edges (a faint haze over the teal floor stayed teal)
    float haze = smoothstep(0.35, 0.8, Ds) * smoothstep(0.56, 0.68, qa_n(q * 1.5 + float2(0.0, -tm * 0.6))) * 0.4;
    float lit = saturate(0.5 * exp(-dbe / 0.35) + 0.6 * (cl - 0.5) + 0.3);
    qm_over(P, qa_forceCol(v, 0.32), haze * a);
    qm_shadeMap(P, cov * a * 0.25, float3(0.32, 0.26, 0.2));
    qm_over(P, qa_forceCol(v, 0.3 + 0.48 * lit), cov * a * (0.78 + 0.2 * tail));
    // chips thrown just ahead of the crest that is passing (one slot of 0.8 along the crest)
    [branch] if (sec < 0.5)
    {
        float ui = floor(u / 0.8);
        float hc = q_hash(float2(ui, id) + floor(c.seed) * 0.37);
        float2 cq = float2(u - (ui + 0.25 + 0.5 * hc) * 0.8, frac(ph / per) * per - (0.18 + 0.3 * frac(hc * 7.3)));
        cq = q_rot(cq, tm * (5.0 + 6.0 * hc) + hc * 6.0);
        float dc = q_sdNgon(cq, 0.075 + 0.05 * frac(hc * 3.1), 5.0) + 1e3 * step(0.55, hc);
        float ca = a * smoothstep(0.2, 0.5, Ds);
        qa_outline(P, dc, 0.7 * ca, float3(0.1, 0.07, 0.05));
        qm_over(P, qa_forceCol(v, cq.y < 0.0 ? 0.7 : 0.3), q_fillA(dc) * ca);
    }
}
// PARTICLES: dust puffs kicked up and settling (lit tops, dark under-edge), chips (3-5 px) hopping on ballistic arcs
// with a short motion smear, landing and resting before they fade
void qa_force_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    int v = c.variant;
    float cs = 1.3;
    float2 id = floor(c.p / cs);
    float h = q_hash(id + c.seed + 2.0);
    [branch] if (h > (sec > 0.5 ? 0.3 : 0.62)) return;
    float ph = frac(tm * 0.6 + h);
    float2 pc = (id + 0.5) * cs + (q_hash2(id + 9.0) - 0.5) * 0.4;
    // the puff: swells and rises a little, thins out
    float lit;
    float2 pp = pc + float2(0.0, -0.25 * ph);
    float dp = qaF3_puff(c.p, pp, 0.16 + 0.3 * q_easeOut(ph), float2(0.0, -1.0), 0.0, h * 9.0, lit);
    qaF3_dust(dp, lit, (1.0 - smoothstep(0.45, 1.0, ph)) * smoothstep(0.0, 0.08, ph) * a * 0.9, v, P);
    // the chip: kicked out of the puff, flies, lands at y = 0 of its arc and rests
    float fl = saturate(ph / 0.55);
    float sx = (h / 0.62 - 0.5) * 1.6;
    float2 cp = pc + float2(sx * fl, -1.5 * fl * (1.0 - fl) * 4.0 * 0.45 + 0.3 * fl);
    float2 vel = float2(sx, -1.5 * (1.0 - 2.0 * fl) * 4.0 * 0.45 + 0.3) * step(fl, 0.999);
    float tt;
    float dsm = qaF2_taper(c.p, cp, cp - vel * 0.12, 0.06, tt);
    float ca = a * smoothstep(0.02, 0.06, ph) * (1.0 - smoothstep(0.8, 1.0, ph));
    qm_over(P, qa_forceCol(v, 0.42), q_fillA(dsm) * ca * 0.55 * step(fl, 0.999));
    float2 lq = q_rot(c.p - cp, fl * 11.0 * (h - 0.3));
    float cd = q_sdNgon(lq, 0.1 + 0.06 * frac(h * 5.3), 4.0 + floor(frac(h * 3.7) * 2.0));
    qa_outline(P, cd, 0.7 * ca, float3(0.1, 0.07, 0.05));
    qm_over(P, qa_forceCol(v, lq.y < 0.0 ? 0.72 : 0.3), q_fillA(cd) * ca);
}
// IMPACT (age 0..1 of the panel's 1.6 s): 0-0.10 a few short focus wedges converge on the contact and the floor is
// pressed dark; 0.10-0.15 the IMPACT FRAME (2 frames): dark radial wedges of uneven length, a bright ochre contact
// splash; 0.10-0.6 the BLAST along c.dir: 6 lumpy dust puffs (plus 2 back-splash) racing out with ease-out, smeared back
// to the contact while fast; 9 chips on ballistic arcs with smears, landing and skidding; 5 scuffs gouged into the floor
// in the blast fan; a soft pressed-dark wedge of map behind the front; 0.6-1.0 the dust rises a little, swells, thins.
void qa_force_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = c.p / k;
    [branch] if (abs(q.x) > 4.2 || abs(q.y) > 3.6) return;
    float a = c.age, calm = Q_CALM, tm = qa_tm(c);
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float sd = floor(c.seed);
    float2 d0 = normalize(c.dir + float2(1e-5, 0.0));
    float2 gd = normalize(float2(d0.x, d0.y * 1.8));     // blast direction on the floor plane
    float dA = atan2(gd.y, gd.x);
    float2 gq = float2(q.x, q.y * 1.8);                   // floor plane (a floor circle is a flat ellipse on screen)
    float gr = length(gq);
    float3 dark = float3(0.1, 0.07, 0.05);
    // pounded hollow at the contact: pressed in from 0.04, stays, fades with the dust
    float hol = (1.0 - smoothstep(0.35, 0.62 + 0.15 * qa_n(gq * 2.0 + sd), gr)) * qm_win(a, 0.04, 0.12) * (1.0 - qm_win(a, 0.7, 1.0));
    qm_shadeMap(P, hol * 0.45 * wa, float3(0.28, 0.22, 0.17));
    // focus wedges converging on the contact (0.05-0.15) and the impact frame (0.10-0.15): never in reduced motion
    float fx = qm_win(a, 0.05, 0.08) * (1.0 - qm_win(a, 0.145, 0.155)) * (1.0 - calm) * (1.0 - sec);
    [branch] if (fx > 0.0)
    {
        float dL = 1e3;
        float inw = 0.55 * qm_win(a, 0.05, 0.15);
        [unroll] for (int i = 0; i < 5; i++)
        {
            float2 hh = q_hash2(float2(i * 3.1, sd + 5.0));
            float an = dA + Q_PI + (i - 2.0 + 0.6 * (hh.x - 0.5)) * 0.42;       // round 4: a 100 deg fan behind the blow
            float2 dr = float2(cos(an), sin(an) * 0.62);
            float L = 0.35 + 1.0 * hh.y * hh.y;                 // 0.35-1.35: few, short, ratio > 3:1
            float r1 = 1.3 + 1.0 * frac(hh.y * 5.7) - inw;
            float tt;
            dL = min(dL, qaF2_taper(q, dr * r1, dr * max(r1 - L, 0.5), max(0.1, 1.5 * q_px() / k), tt));
        }
        float dl = dL * k;
        qm_shadeMap(P, q_fillA(dl) * 0.6 * fx * wa, dark);            // round 4: dark wedges only (no ochre fill)
        // impact frame: dark wedges of uneven length radiating from the contact (half the sectors), 2 frames
        float fr = qm_win(a, 0.1, 0.105) * (1.0 - qm_win(a, 0.145, 0.155));
        float2 pl = q_polar(float2(q.x, q.y * 1.6));
        float uu = pl.y / Q_TAU * 13.0 + sd * 0.37;
        float si = floor(uu);
        float hw = q_hash1(si + sd * 3.0);
        // round 4: lengths 0.45-1.9 (ratio >= 3:1), only in the forward fan (+-75 deg of the blast), no pale core
        float Rw = 0.45 + 1.45 * frac(hw * 7.1) * frac(hw * 7.1);
        float fwd = smoothstep(0.2, 0.35, dot(normalize(float2(q.x, q.y * 1.6) + 1e-4), normalize(float2(gd.x, gd.y / 1.8 * 1.6))));
        float wedge = step(hw, 0.62) * fwd * step(abs(frac(uu) - 0.5), 0.5 * (1.0 - pl.x / Rw)) * step(0.3, pl.x);
        qm_shadeMap(P, wedge * fr * 0.62 * wa, dark);
    }
    // the pressed wedge of map behind the blast front (soft, no edge line)
    float csF = dot(gq / max(gr, 1e-3), gd);
    float Rf = qaF4_front(a, csF, qa_n(float2(atan2(gq.y, gq.x) * 1.3, sd)));
    float cone = smoothstep(-0.5, 0.4, csF);
    // round 4: a darker COMPRESSED band just behind the front (the lens shoves the map there), no edge line
    // round 4b: stronger while the front travels, gone by 0.58 (the floor recovers), and a DUST LIP riding the leading
    // face of the front downstream (<= 2 px, mid ochre, broken): matter kicked up by the pressure, never a pale line
    float fl = step(0.1, a) * (1.0 - qm_win(a, 0.36, 0.58)) * wa;
    float pw = smoothstep(Rf - 0.75, Rf - 0.12, gr) * (1.0 - smoothstep(Rf - 0.1, Rf + 0.06, gr)) * cone;
    qm_shadeMap(P, pw * 0.5 * fl, float3(0.26, 0.21, 0.17));
    float lipN = smoothstep(0.4, 0.56, qa_n(float2(atan2(gq.y, gq.x) * 5.0, sd + 3.0)));
    float lip = q_strokeA((gr - Rf + 0.06) * k / 1.4, 0.9 * q_px()) * lipN * smoothstep(0.05, 0.6, csF) * fl * smoothstep(0.7, 1.1, gr);
    qm_over(P, qa_forceCol(v, 0.5), lip * 0.75);
    // SCUFFS gouged into the floor in the blast fan (grow 0.12-0.22, stay, fade 0.75-1.0)
    float sg = q_easeOut(qm_win(a, 0.12, 0.22)) * (1.0 - qm_win(a, 0.75, 1.0));
    [branch] if (sg > 0.0)
    {
        float dg = 1e3, dlp = 1e3;
        // round 3b: 4 BROAD drag marks (root 0.2-0.3 floor units = 5-8 px), broken by noise, a wide lit lip: never a
        // dark hairline across the blast
        [unroll] for (int s = 0; s < 4; s++)
        {
            float2 hs = q_hash2(float2(s * 2.3, sd + 7.0));
            float an = dA + (s - 1.5 + 0.7 * (hs.x - 0.5)) * 0.42;
            float2 dr = float2(cos(an), sin(an));
            float r0 = 0.45 + 0.3 * hs.y;
            float L = 0.35 + 1.1 * frac(hs.y * 5.3) * frac(hs.y * 5.3);
            float tt;
            float2 E = dr * (r0 + L * sg);
            dg = min(dg, qaF2_taper(gq, E, dr * r0, 0.2 + 0.1 * hs.x, tt));
            dlp = min(dlp, qaF2_taper(gq - float2(0.0, 0.2), E, dr * r0, 0.15, tt));
        }
        float brk = smoothstep(0.34, 0.5, qa_n(gq * 1.6 + sd));
        qm_shadeMap(P, q_fillA(dg * k / 1.8) * brk * 0.3 * wa, float3(0.2, 0.15, 0.11));
        qm_over(P, qa_forceCol(v, 0.58), q_fillA(dlp * k / 1.8) * (1.0 - q_fillA(dg * k / 1.8)) * brk * 0.7 * wa);
    }
    // DUST BLAST: puffs race out along the blast fan (6) and back-splash (2), smeared back while fast
    float pa = qm_win(a, 0.1, 0.14) * (1.0 - qm_win(a, 0.62, 1.0));
    [branch] if (pa > 0.0)
    {
        float dB = 1e3, lB = 0.5;
        int nP = sec > 0.5 ? 2 : 4;
        [loop] for (int i = 0; i < nP; i++)
        {
            float2 h = q_hash2(float2(i * 3.7, sd + 11.0));
            // round 4: every puff downstream of the line through the contact (+-50 deg), fewer and larger; they race
            // out (>= 1 cell in the first 0.2 s), then decelerate and stall
            float an = dA + ((i + 0.5) / 4.0 - 0.5 + 0.12 * (h.x - 0.5)) * 2.1;
            float2 gdir = float2(cos(an), sin(an));
            float reach = 2.0 + 1.0 * h.y;
            float x = qm_win(a, 0.1 + 0.02 * h.x, 0.5);
            float e = 1.0 - (1.0 - x) * (1.0 - x);
            float2 gp = gdir * (0.25 + reach * e);
            float lift = (0.1 + 0.2 * h.y) * x + 0.22 * qm_win(a, 0.55, 1.0);
            float2 pc = float2(gp.x, gp.y / 1.8 - lift);
            float2 tv = normalize(float2(gdir.x, gdir.y / 1.8));
            float r = 0.2 + 0.22 * e * (0.6 + 0.4 * h.y) + 0.14 * qm_win(a, 0.55, 1.0);
            float sm = min(0.3 * reach * (1.0 - e), length(gp) * 0.3);      // round 4b: a short smear (long ones read as fish tails)
            float st = lerp(2.0, 1.25, qm_win(a, 0.35, 0.9));         // stretched 2:1 along the push while fast
            float lt;
            float dp = qaF3_puff(qaF4_str(q, pc, tv, st), pc, r, tv, sm, h.x * 13.0 + i, lt);
            // round 4b: the puffs MERGE into one billowing fan of dust (smooth union), not a bunch of separate blobs
            lB = dp < dB ? lt : lB;
            dB = qm_smin(dB, dp, 0.3);
        }
        qaF3_dust(dB * k, lB, pa * wa * 0.85, v, P);
    }
    // CHIPS: displaced debris on ballistic arcs (decelerating), a short smear while airborne, land, skid, rest
    float ca = step(0.11, a) * (1.0 - qm_win(a, 0.8, 1.0)) * (1.0 - sec) * (1.0 - calm);
    [branch] if (ca > 0.0)
    {
        float dc = 1e3, dsm = 1e3, lc = 0.0;
        [unroll] for (int j = 0; j < 9; j++)
        {
            float2 hh = q_hash2(float2(j * 4.1, sd + 2.0));
            float an = dA + (hh.x - 0.5) * (j < 7 ? 1.9 : 2.7);     // round 4: all chips downstream
            float2 gdir = float2(cos(an), sin(an));
            float spd = 1.3 + 2.0 * hh.y;
            float tau = qm_win(a, 0.11, 0.42 + 0.12 * hh.x);
            float tau0 = qm_win(a - 0.03, 0.11, 0.42 + 0.12 * hh.x);
            float Hm = 0.35 + 0.65 * frac(hh.y * 7.0);
            float skid = 0.12 * qm_win(a, 0.45, 0.6);
            float g1 = 0.2 + spd * (1.0 - (1.0 - tau) * (1.0 - tau)) + skid, g0 = 0.2 + spd * (1.0 - (1.0 - tau0) * (1.0 - tau0));
            float2 p1 = float2(gdir.x * g1, gdir.y * g1 / 1.8 - 4.0 * Hm * tau * (1.0 - tau));
            float2 p0 = float2(gdir.x * g0, gdir.y * g0 / 1.8 - 4.0 * Hm * tau0 * (1.0 - tau0));
            float tt;
            dsm = min(dsm, qaF2_taper(q, p1, p1 + (p0 - p1) * 1.6, 0.07, tt) + 1e3 * step(0.999, tau));
            float2 lq = q_rot(q - p1, tau * 14.0 * (hh.y - 0.5));
            float dj = q_sdNgon(lq, 0.1 + 0.07 * hh.x, 4.0 + floor(hh.x * 2.0));
            if (dj < dc) { dc = dj; lc = lq.y < 0.0 ? 0.7 : 0.3; }
        }
        qm_over(P, qa_forceCol(v, 0.42), q_fillA(dsm * k) * ca * wa * 0.6);
        qa_outline(P, dc * k, 0.7 * ca * wa, dark);
        qm_over(P, qa_forceCol(v, lc), q_fillA(dc * k) * ca * wa);
    }
}
// GROUND: the floor after a directional blast, on the map's OWN floor (no fill, no ring). One dominant blast direction
// (from the seed): a pounded hollow upstream, SCUFFS gouged downstream in a fan of +-43 deg (9 slots, ~3/4 used, lengths
// 4:1, widening downstream, dark groove and lit lip), DEBRIS piled at their ends, grit scattered down the fan, and dust
// puffs that rise at the scuff ends and drift downstream, settling on staggered 4 s cycles (frozen in reduced motion).
void qa_force_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = min(w, 1.0);
    int v = c.variant;
    float sd = floor(c.seed);
    float sc = max(c.scale, 1.0);
    float2 gq = float2(c.p.x, c.p.y * 1.5);
    float ga = 0.35 + 5.6 * q_hash1(sd * 0.71 + 3.0);
    float2 gB = float2(cos(ga), sin(ga));
    float2 S = -gB * sc * 0.55;
    float2 rl = gq - S;
    float2 lf = float2(dot(rl, gB), dot(rl, float2(-gB.y, gB.x)));   // x downstream, y across
    float lr = length(rl), la = atan2(lf.y, lf.x);
    float rag = inside * smoothstep(0.25, 0.5, qa_n(gq * 0.9 + 4.0) + 0.6 - 0.4 * length(gq) / sc);
    // pounded hollow
    // round 3b: a CRATER, not a dark blot: a pressed hollow plus a broken lip of soil heaped on its downstream side
    float rh = (0.1 + 0.05 * qa_n(gq * 1.6 + sd)) * sc;
    float hol = 1.0 - smoothstep(rh * 0.55, rh, lr);
    qm_shadeMap(P, hol * a * 0.3 * inside, float3(0.28, 0.22, 0.17));
    float lipW = smoothstep(-0.2, 0.6, lf.x / max(lr, 1e-3)) * smoothstep(0.35, 0.55, qa_n(gq * 2.6 + sd * 1.3));
    float dlh = abs(lr - rh * 1.15) - 0.07 * sc * lipW;
    qa_outline(P, dlh, 0.6 * a * inside * lipW, float3(0.1, 0.07, 0.05));
    qm_over(P, qa_forceCol(v, gq.y < S.y ? 0.62 : 0.42), q_fillA(dlh) * a * inside * lipW * 0.9);
    float nS = 11.0, fan = 1.7;
    float2 lipO = float2(0.16 * gB.y, 0.16 * gB.x);                    // the lit lip sits 0.16 below the groove on screen
    float u = (la + fan * 0.5) / fan * nS;
    float dg = 1e3, dlp = 1e3, dc = 1e3, lc = 0.0, dP = 1e3, lP = 0.5, aP = 0.0;
    [unroll] for (int k2 = 0; k2 < 2; k2++)
    {
        float si = floor(u) + (k2 == 0 ? 0.0 : (frac(u) < 0.5 ? -1.0 : 1.0));
        float hs = q_hash1(si * 1.31 + sd) + 2.0 * step(si, -0.5) + 2.0 * step(nS - 0.5, si);
        float use = step(hs, 0.62);
        float a0 = ((si + 0.5 + (frac(hs * 23.7) - 0.5) * 0.6) / nS * fan - fan * 0.5);
        float2 dr = float2(cos(a0), sin(a0));
        // round 3b: short BROAD skid marks starting away from the crater (round 3a: 0.3-1.15 sc long rays from the
        // hollow read as a rake / comb): start 0.2-0.45 sc, length 0.1-0.42 sc (4:1), half-width 0.2-0.34 at the end
        float r0 = sc * (0.15 + 0.55 * frac(hs * 5.7));
        float L = sc * (0.1 + 0.32 * frac(hs * 9.1) * frac(hs * 9.1));
        float tt;
        float2 E = dr * (r0 + L);
        float rg = 0.08 * (qa_n(lf * 3.0 + hs * 11.0) - 0.5);                       // ragged gouge edges
        dg = min(dg, qaF2_taper(lf, E, dr * r0, max(0.2 + 0.14 * frac(hs * 4.3), 2.5 * q_px()), tt) + rg + 1e3 * (1.0 - use));
        dlp = min(dlp, qaF2_taper(lf - lipO, E, dr * r0, max(0.16, 1.6 * q_px()), tt) + rg + 1e3 * (1.0 - use));
        // debris at the end
        float2 ep = E + dr * (0.14 + 0.1 * hs);
        float2 lq = q_rot(lf - ep, hs * 9.0);
        float dj = q_sdNgon(lq, 0.09 + 0.1 * frac(hs * 3.3), 5.0) + 1e3 * (1.0 - use * step(hs, 0.5));
        if (dj < dc) { dc = dj; lc = lq.y < 0.0 ? 0.66 : 0.28; }
        // a dust puff rising at the end and drifting downstream, settling (staggered 4 s cycles)
        float cyc = Q_CALM > 0.5 ? 0.4 : frac(tm * 0.25 + hs * 3.7);
        float lt;
        float2 pc = E + float2(0.25 + 0.6 * cyc, 0.0) * sc * 0.4;
        float dp = qaF3_puff(lf, pc, (0.25 + 0.45 * cyc) * min(sc / 3.0, 1.6), float2(1.0, 0.0), 0.5 * (1.0 - cyc), hs * 17.0, lt) + 1e3 * (1.0 - use);
        float ap = smoothstep(0.0, 0.12, cyc) * (1.0 - smoothstep(0.45, 1.0, cyc));
        if (dp < dP) { dP = dp; lP = lt; aP = ap; }
    }
    float brk = smoothstep(0.3, 0.42, qa_n(gq * 1.7 + sd));
    qm_over(P, qa_forceCol(v, 0.06), q_fillA(dg) * a * rag * 0.5 * brk);        // round 4b: gouged soil (a painted dark stop, not a darkened teal)
    qm_over(P, qa_forceCol(v, 0.6), q_fillA(dlp) * (1.0 - q_fillA(dg)) * a * rag * 0.7 * brk);
    qa_outline(P, dc, 0.65 * a * inside, float3(0.1, 0.07, 0.05));
    qm_over(P, qa_forceCol(v, lc), q_fillA(dc) * a * inside);
    // grit scattered down the fan (2-3 px, lit tops), denser near the fan's axis
    float2 gg = lf / 0.42;
    float2 gi = floor(gg);
    float hg = q_hash(gi + sd * 1.7);
    float fanW = smoothstep(0.8, 0.35, abs(la)) * step(0.15 * sc, lr) * (1.0 - smoothstep(0.9 * sc, 1.45 * sc, lr));
    float2 gl = (frac(gg) - 0.5 - (q_hash2(gi + 3.0) - 0.5) * 0.5) * 0.42;
    float dgr = q_sdNgon(q_rot(gl, hg * 6.0), 0.05 + 0.03 * hg, 4.0) + 1e3 * step(0.45 * fanW, hg);
    qa_outline(P, dgr, 0.5 * a * inside, float3(0.1, 0.07, 0.05));
    qm_over(P, qa_forceCol(v, gl.y < 0.0 ? 0.64 : 0.3), q_fillA(dgr) * a * inside);
    qaF3_dust(dP, lP, aP * a * inside * (sec > 0.5 ? 0.5 : 0.85), v, P);
}
// RIM: a dust skirt of very varied width along the border (dark under-edge, lit top) and, every ~1.1 s, a KICK: at 3-5
// places along the border dust puffs burst outward with a smear back to the border and chips are thrown out, the map
// just outside them pressed darker; between kicks the skirt settles (no shock band, no hairline, no full ring).
void qa_force_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -1.6 || d > 0.7) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float2 pl = q_polar(c.p);
    float R = max(pl.x + d, 0.5);
    float u = pl.y * R;
    float pulse = Q_CALM > 0.5 ? 0.35 : frac(tm * 0.9);
    float pn = floor(tm * 0.9);
    // round 3b: the skirt is a chain of lumpy DUST PUFFS (cauliflower, translucent edge) sitting on the border in 3-5
    // clusters with bare spans between them, drifting slowly along it, swelling after each kick (round 3a's solid
    // band read as logs or earth ridges)
    float sl = 0.45;
    float uu = u - tm * 0.12;
    float dP = 1e3, lP = 0.5;
    [unroll] for (int k2 = 0; k2 < 2; k2++)
    {
        float si = floor(uu / sl) + (k2 == 0 ? 0.0 : (frac(uu / sl) < 0.5 ? -1.0 : 1.0));
        float hs = q_hash1(si * 1.97 + floor(c.seed) * 0.31);
        float cl = smoothstep(0.44, 0.62, qa_n(float2(si * sl * 0.45, 9.0 + floor(c.seed))));   // clusters and bare spans
        float r = (0.14 + 0.22 * hs) * (0.4 + 0.9 * cl) * (1.0 + 0.35 * (1.0 - pulse) * step(0.5, frac(hs * 7.1)));
        float2 pc = float2((si + 0.5 + (frac(hs * 5.3) - 0.5) * 0.5) * sl, -0.02 - 0.12 * frac(hs * 3.7));
        float lt;
        float dp = qaF3_puff(float2(uu, d), pc, r, float2(0.0, -1.0), 0.0, hs * 19.0, lt) + 1e3 * step(cl, 0.05) + 1e3 * step(0.8, hs);
        if (dp < dP) { dP = dp; lP = lt; }
    }
    qaF3_dust(dP, lP, a * 0.95, v, P);
    // the kick: one slot of 1.5 along the border; ~40 % of the slots kick each pulse
    float cs = 1.5;
    float ci = floor(u / cs);
    float hc = q_hash1(ci * 2.17 + pn * 1.3 + floor(c.seed));
    float kick = step(hc, 0.42) * (1.0 - smoothstep(0.55, 1.0, pulse)) * smoothstep(0.0, 0.06, pulse);
    [branch] if (kick > 0.0)
    {
        float uc = (ci + 0.5 + (hc - 0.21) * 0.8) * cs;
        float e = q_easeOut(saturate(pulse * 1.4));
        float2 lq = float2(u - uc, d);                       // along the border, inward positive
        float out0 = 0.1 + 0.75 * e;
        float lt;
        float dp = qaF3_puff(lq, float2(0.0, -out0), 0.16 + 0.26 * e, float2(0.0, -1.0), out0 * 0.8 * (1.0 - e), hc * 31.0, lt);
        qm_shadeMap(P, qm_soft(abs(lq.x) - 0.6, 0.5) * qm_soft(-d - 0.1, 0.8) * step(d, 0.0) * kick * 0.25 * a, float3(0.3, 0.25, 0.2));
        qaF3_dust(dp, lt, kick * a * 0.95, v, P);
        // chip thrown out of the kick
        [branch] if (Q_CALM < 0.5)
        {
            float tr = (0.35 + 0.9 * frac(hc * 7.7)) * e;
            float2 cq = q_rot(lq - float2((frac(hc * 3.3) - 0.5) * 0.8, -tr), pulse * (6.0 + 8.0 * hc));
            float dc = q_sdNgon(cq, 0.085 + 0.05 * frac(hc * 3.1), 5.0);
            qa_outline(P, dc, 0.65 * kick * a, float3(0.1, 0.07, 0.05));
            qm_over(P, qa_forceCol(v, cq.y < 0.0 ? 0.68 : 0.28), q_fillA(dc) * kick * a);
        }
    }
}
// TRAIL: a projectile pushing air. A soft cone of pressed-darker map behind the head (no edge band), dust PEELING off
// both edges of the cone in lumps that drift outward and thin with distance, a churned wake down the middle, and a
// dense bronze slug (lit facet, dark outline) with a short motion smear. No chevrons, no lines.
void qa_force_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.9 || lq.y > 0.8) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float back = -lq.y;
    float bc = back + 0.12 * sz;
    float cw = sqrt(max(bc, 0.0) * 0.5 * sz);
    float fade = saturate(1.0 - bc / (3.0 * sz)) * step(0.0, bc);
    // the pressed cone (soft)
    qm_shadeMap(P, (1.0 - smoothstep(cw * 0.5, cw * 1.05 + 0.05, abs(lq.x))) * fade * 0.3 * a, float3(0.3, 0.25, 0.2));
    // churned wake down the middle
    float wb = back - 0.2 * sz;
    float ww = (0.22 + 0.5 * saturate(wb / (2.0 * sz))) * sz;
    float dn = qa_n(float2(lq.x * 3.0 / sz, back * 1.8 / sz - tm * 1.2));
    float wake = saturate(1.0 - abs(lq.x) / max(ww, 0.05)) * step(0.0, wb) * saturate(1.0 - wb / (2.6 * sz));
    float wc = smoothstep(0.25, 0.6, wake * (0.55 + 0.8 * dn)) * a;
    qm_shadeMap(P, wc * 0.15, float3(0.3, 0.25, 0.2));
    qm_over(P, qa_forceCol(v, 0.3 + 0.4 * saturate(0.5 + (dn - 0.5) * 2.0)), wc * 0.85);
    // dust peeling off the cone's edges: lumps in slots of 0.34 sz along the path on each side, drifting outward
    float side = lq.x < 0.0 ? -1.0 : 1.0;
    float sl = 0.3 * sz;
    float dP = 1e3, lP = 0.5, aP = 0.0;
    [unroll] for (int k2 = 0; k2 < 2; k2++)
    {
        float bi = floor(back / sl) + (k2 == 0 ? 0.0 : (frac(back / sl) < 0.5 ? -1.0 : 1.0));
        float hb = q_hash1(bi * 1.73 + side * 3.1 + floor(c.seed));
        float bcn = (bi + 0.5 + (hb - 0.5) * 0.5) * sl;
        float cwn = sqrt(max(bcn + 0.12 * sz, 0.0) * 0.5 * sz);
        float ag = saturate(bcn / (2.6 * sz));
        // round 3b: lumps sit anywhere from the axis to the cone edge and drift outward as they age (a filled plume,
        // never a dotted chevron)
        float2 pc = float2(side * (cwn * (0.25 + 0.75 * frac(hb * 7.9)) + 0.5 * sz * ag), -bcn);
        float lt;
        // round 3b: bigger, overlapping lumps (3a's sparse dots read as a dotted chevron)
        float dp = qaF3_puff(lq, pc, (0.2 + 0.32 * ag) * sz * (0.75 + 0.5 * hb), float2(side, 0.4), 0.25 * sz * ag, hb * 23.0 + tm * 0.3, lt)
                 + 1e3 * step(0.86, hb) + 1e3 * step(bcn, 0.1 * sz);
        float ap = (1.0 - smoothstep(0.3, 1.0, ag)) * (0.6 + 0.4 * frac(hb * 3.3));
        if (dp < dP) { dP = dp; lP = lt; aP = ap; }
    }
    qaF3_dust(dP, lP, aP * a * 0.9, v, P);
    // the slug and its short motion smear
    float tt;
    float dsm = qaF2_taper(lq, float2(0.0, -0.05 * sz), float2(0.0, -0.55 * sz), 0.1 * sz, tt);
    qm_over(P, qa_forceCol(v, 0.4), q_fillA(dsm) * a * 0.5 * (1.0 - tt));
    float ds = length(lq * float2(1.0, 0.8)) - 0.16 * sz;
    qa_outline(P, ds, 0.8 * a, float3(0.08, 0.06, 0.04));
    qm_over(P, qa_forceCol(v, 0.3), q_fillA(ds) * a);
    qm_over(P, qa_forceCol(v, 0.66), q_fillA(length(lq - float2(-0.04, 0.05) * sz) - max(0.05 * sz, 0.9 * q_px())) * a);
}
// round 4 BODY lens: the map is SHOVED along the blast under each passing crest (up to 0.22 iso, ~3.5 px at 1x), then
// slides back behind it: the pressure wave is read on the map's own pixels, not on painted lines
float2 qa_force_refract(QmCtx c, float dens)
{
    float2 q = qa_up(c);
    float tm = qa_tm(c);
    float2 B = float2(0.5, 0.866);
    float s = dot(q, B), u = dot(q, float2(B.y, -B.x));
    float per = 1.9;
    float ph = s - tm * 1.7 + 0.2 * u * u;
    float db = per - frac(ph / per) * per;              // distance behind the next crest
    float push = exp(-db / 0.35) - 0.35 * exp(-abs(db - 0.9) / 0.3);
    return -qa_world(B, c.dir) * 0.22 * push * smoothstep(0.15, 0.5, dens);
}
// round 4 IMPACT lens (contract 7f, dens < 0): offset (iso) added to the map lookup. A PRESSURE FRONT (qaF4_front: a bow
// wave racing downstream, short upstream) shoves the map outward as it passes, the band behind it stays compressed, and
// the whole downstream cone is SHOVED along the blast (0.10-0.25) and springs back past rest (0.25-0.45) before it
// settles. |o| <= 0.6 iso (9.6 px at 1x, 16 px per cell); 0 in reduced motion and at quality 0 (arithmetic weights);
// faded to 0 between 0.8 and 1.0 of c.scale, so the panel / slot edge never shows a seam.
float2 qa_force_impactRefract(QmCtx c, float wgt)
{
    float on = wgt * (1.0 - step(0.5, Q_CALM)) * step(0.5, Q_QUALITY);
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 d0 = normalize(c.dir + float2(1e-5, 0.0));
    // a mildly squashed plane (1.25, not the floor's 1.8) so the push also reaches walls and figures above / below
    float2 gd = normalize(float2(d0.x, d0.y * 1.25));
    float2 gq = float2(c.p.x, c.p.y * 1.25) / k;
    float gr = length(gq);
    float2 rd = gq / max(gr, 1e-3);
    float cs = dot(rd, gd);
    float a = c.age;
    float Rf = qaF4_front(a, cs, qa_n(float2(atan2(gq.y, gq.x) * 1.3, floor(c.seed))));
    float x = qm_win(a, 0.08, 0.34);
    // front: outward displacement peaking just behind the front, nothing ahead of it, a long compressed tail behind
    float sF = gr - Rf;
    float prof = sF > 0.0 ? exp(-sF * sF / 0.02) : exp(sF / 0.45);
    float fA = 0.62 * step(0.08, a) * (1.0 - 0.5 * x) * (1.0 - qm_win(a, 0.4, 0.6)) * lerp(0.35, 1.0, smoothstep(-0.6, 0.6, cs));
    float2 o = rd * fA * prof * smoothstep(0.05, 0.3, gr);
    // directional shove of the downstream cone, with one rebound past rest
    float ts = a - 0.1;
    float sh = step(0.0, ts) * exp(-ts * 5.0) * sin(saturate(ts / 0.36) * Q_TAU * 0.75);
    float cone = smoothstep(-0.3, 0.5, cs) * (1.0 - smoothstep(0.5, 1.0, gr / 2.3));
    o += gd * 0.75 * sh * cone;
    // back to screen (the floor plane is squashed 1.8x vertically), map content moves WITH the push: lookup = -push
    float2 so = -float2(o.x, o.y / 1.25) * k;
    float L = length(so);
    so *= min(1.0, 0.6 / max(L, 1e-4));
    float fade = 1.0 - smoothstep(0.8 * c.scale, c.scale, length(c.p));
    return so * fade * on;
}

// ================================================================================================ 25 CRYSTAL
// Silhouette: stubby hexagonal gems with prismatic facets (each facet hue-shifted), dark facet edges, travelling
// glints; warm and prismatic, no frost, no mist. Grows in clusters in steps.
float3 qa_crysCol(int v, float x) { return qa_ramp(10, v, x); }
// a gem in its frame (q.x across, q.y along its axis from the base): hexagon stretched along the axis, facets as
// sectors around an off-centre apex, each with its own hue shift and value; returns its distance
// a gem in its frame (q.x across, q.y along its axis from the base): a hexagonal prism seen from the side, half-width
// r, shaft length 1.7 r, pointed by two tip facets; five facets (left, centre, right shaft faces, two tip faces) each
// with its own value and a hue shift (prismatic), dark facet edges, a glint running up the lit edge; returns its distance
float qaC_gem(float2 q, float r, int v, float a, float glint, inout QmPaint P)
{
    float L = 2.3 * r, T = 1.1 * r;
    float ax = abs(q.x);
    float d = max(ax - r, max(-q.y, (q.y - L - T + ax * T / r) * r / sqrt(r * r + T * T)));
    [branch] if (d > 2.0 * q_px() || a <= 0.0) return d;
    float tip = step(L, q.y);
    float face = q.x < -0.4 * r ? 0.0 : (q.x > 0.4 * r ? 2.0 : 1.0);
    float fid = tip > 0.5 ? 3.0 + step(0.0, q.x) : face;
    float val = fid == 0.0 ? 0.78 : (fid == 1.0 ? 0.55 : (fid == 2.0 ? 0.28 : (fid == 3.0 ? 0.92 : 0.45)));
    float3 col = qa_guard(q_hue(qa_crysCol(v, val), (fid - 2.0) * 0.3));          // prismatic but own-hue, never teal
    col = lerp(qa_crysCol(v, val), col, 0.7);
    float cov = q_fillA(d) * a;
    qa_outline(P, d, 0.6 * a, float3(0.15, 0.06, 0.14));
    qm_over(P, col, cov);
    // facet edges: the two shaft ridges and the shoulder line
    float e1 = abs(ax - 0.4 * r) - 0.45 * q_px();
    float e2 = abs(q.y - L) - 0.45 * q_px();
    float e3 = abs(q.x) - 0.45 * q_px() + step(q.y, L) * 1e3;
    qm_over(P, qa_crysCol(v, 0.06), q_fillA(min(min(e1, e3), e2 + step(r * 0.98, ax) * 1e3)) * cov * 0.75);
    // glint running up the lit (left) ridge, a fixed sparkle on the upper-left tip facet
    float gy = frac(glint) * (L + T);
    float gl = q_fillA(length(float2(q.x + 0.4 * r, q.y - gy)) - 1.2 * q_px()) * step(q.y, L);
    qm_over(P, qa_crysCol(v, 1.0), gl * cov);
    qm_emit(P, qa_crysCol(v, 0.9), 0.4 * gl * cov);
    return d;
}
// BODY: a cluster of gems on a lattice filling the shape, size and presence by density, tilted, prismatic
void qa_crystal_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.05) return;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    float tm = qa_tm(c);
    float2 cs = float2(0.85, 1.0);
    float2 b = floor(q / cs - 0.5);
    [loop] for (int j = 0; j < 4; j++)
    {
        float2 id = b + float2(fmod((float)j, 2.0), floor(j * 0.5));
        float h = q_hash(id + floor(c.seed) + 0.5);
        float keep = D + (h - 0.5) * 0.6 - 0.35;
        if (keep <= 0.0) continue;
        float2 base = (id + float2(0.5, 0.1) + (q_hash2(id + 2.0) - 0.5) * float2(0.5, 0.2)) * cs;
        float ang = (h - 0.5) * 0.9;
        float2 lq = q_rot(q - base, ang);
        qaC_gem(lq, max((0.22 + 0.13 * h) * saturate(keep * 4.0), 0.14), c.variant, a, frac(tm * 0.4 + h), P);   // >= 4 px wide
    }
}
// PARTICLES: prismatic flecks: 2 px diamonds floating slowly, each flashing through hues
void qa_crystal_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    float cs = 0.55;
    float2 g = float2(c.p.x, c.p.y + 0.2 * tm) / cs;
    float2 id = floor(g);
    float h = q_hash(id + c.seed);
    float2 pos = (id + 0.25 + 0.5 * q_hash2(id + 3.0)) * cs - float2(0.0, 0.2 * tm);
    float d = qm_sdRhombus(c.p - pos, float2(qm_w(0.05), qm_w(0.075)));
    float on = step(h, sec > 0.5 ? 0.15 : 0.35) * a;
    float3 col = q_hue(qa_crysCol(c.variant, 0.75), (frac(tm * 0.5 + h) - 0.5) * 2.0);
    qm_over(P, col, q_fillA(d) * on);
    qm_emit(P, col, q_fillA(d) * on * 0.4 * step(0.7, frac(c.ts * 1.5 + h)));
}
// IMPACT: a seed gem forms and spins -> (impact window) -> the cluster grows in 2-frame steps, each gem snapping on ->
// hold while glints travel -> the gems crack along their facets and fade
void qa_crystal_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = float2(c.p.x, -c.p.y) / k;
    [branch] if (abs(q.x) > 3.0 || q.y < -1.0 || q.y > 3.6) return;
    float a = c.age, tm = qa_tm(c), calm = Q_CALM;
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float2 gq = float2(q.x, q.y * 2.3);
    qm_shadeMap(P, q_fillA((length(gq) - 1.4) * k) * qm_win(a, 0.24, 0.4) * (1.0 - qm_win(a, 0.85, 1.0)) * 0.35 * wa, float3(0.35, 0.25, 0.35));
    [branch] if (a < 0.26 && sec < 0.5)
    {
        float s = 0.12 + 0.12 * qm_win(a, 0.0, 0.2);
        float2 sq = q_rot(q - float2(0.0, 0.9), tm * 6.0 * (1.0 - calm));
        qaC_gem(sq * k + float2(0.0, s * 1.2 * k), s * k, v, wa, frac(tm), P);
        qm_emit(P, qa_crysCol(v, 0.7), 0.3 * wa * exp(-length(q - float2(0.0, 0.9)) / 0.4));
    }
    float n = sec > 0.5 ? 3.0 : 6.0;
    float crack = qm_win(a, 0.82, 1.0);
    [loop] for (int i = 0; i < 6; i++)
    {
        if (i >= n) break;
        float fi = i;
        float o = (fmod(fi, 2.0) < 0.5) ? fi * 0.5 : (n - 1.0) - floor(fi * 0.5);
        float s = (o - (n - 1.0) * 0.5) / max((n - 1.0) * 0.5, 1.0);
        float h = q_hash1(o * 2.9 + floor(c.seed));
        float t0 = 0.24 + 0.03 * abs(s) * 3.0;
        float gr = floor(qm_win(a, t0, t0 + 0.14) * 4.0) / 4.0;
        float r = (0.42 - 0.17 * abs(s) + 0.08 * h) * gr * (1.0 - crack);
        float2 base = float2(s * 1.25, -0.05);
        float2 lq = q_rot(q - base, s * 0.45 + (h - 0.5) * 0.2);
        [branch] if (r > 0.01) qaC_gem(lq * k, r * k, v, wa * (1.0 - crack * 0.3), frac(tm * 0.7 + h), P);
    }
    [branch] if (crack > 0.0 && calm < 0.5)
    {
        [loop] for (int j = 0; j < 6; j++)
        {
            float2 hh = q_hash2(float2(j * 5.1, floor(c.seed)));
            float2 pos = float2((hh.x - 0.5) * 1.6, 0.4 + hh.y) + float2((hh.x - 0.5) * 2.0, 1.0) * crack * 0.6 - float2(0.0, 2.5 * crack * crack);
            float d = qm_sdRhombus(q_rot(q - pos, crack * 8.0), float2(0.06, 0.1)) * k;
            qm_over(P, q_hue(qa_crysCol(v, 0.7), hh.x * 2.0 - 1.0), q_fillA(d) * wa * (1.0 - crack));
        }
    }
}
// GROUND (round 2): 3-5 gem CLUSTERS of very different size (0.5-1.6 cell spread) on bare map floor: each a fan of 3-6
// gems of falling size leaning out from its centre, a soft violet facet shadow at its foot, a few loose chips round it.
void qa_crystal_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = min(w, 1.0) * saturate(inside * 3.0);
    int v = c.variant;
    float sc = max(c.scale, 1.0);
    float2 gq = float2(c.p.x, c.p.y * 1.5);
    float sd = floor(c.seed);
    int nS = sec > 0.5 ? 2 : 3 + (int)(q_hash1(sd * 0.71) * 2.99);
    [loop] for (int s0 = 0; s0 < 5; s0++)
    {
        if (s0 >= nS) break;
        float hs = q_hash1(s0 * 3.17 + sd);
        float an = s0 * 2.39996 + hs * 1.3 + sd;
        float2 cen = float2(cos(an), sin(an)) * sc * (0.1 + 0.55 * sqrt(frac(hs * 7.3 + s0 * 0.21)));
        float S = 0.55 + 1.15 * frac(hs * 4.1 + s0 * 0.37);                        // cluster size
        float2 rel = float2(c.p.x - cen.x, cen.y - c.p.y);
        [branch] if (abs(rel.x) > S * 0.9 + 0.3 || rel.y < -0.45 || rel.y > S * 1.3 + 0.3) continue;
        // shadow at the foot
        qm_shadeMap(P, q_fillA(length(rel * float2(1.0, 2.2)) - S * 0.6) * a * 0.45, float3(0.22, 0.13, 0.22));
        int nG = 3 + (int)(frac(hs * 9.7) * 3.99);
        [loop] for (int g = 0; g < 6; g++)
        {
            if (g >= nG) break;
            float hg = q_hash1(g * 1.7 + s0 * 5.3 + sd);
            float side = (g == 0) ? 0.0 : ((fmod(float(g), 2.0) < 0.5) ? 1.0 : -1.0) * (0.35 + 0.25 * floor((g + 1) * 0.5));
            float r = max(S * (0.26 - 0.03 * g) * (0.8 + 0.4 * hg), 0.14);
            float2 base = float2(side * S * 0.32, -0.04 * abs(side));
            float2 lq = q_rot(rel - base, side * 0.45 + (hg - 0.5) * 0.25);
            qaC_gem(lq, r, v, a, frac(tm * 0.5 + hg), P);
        }
    }
    // loose chips
    float2 cg = gq * 1.6;
    float2 cid = floor(cg);
    float ch = q_hash(cid + sd + 3.0);
    [branch] if (ch < (sec > 0.5 ? 0.015 : 0.03))
    {
        float2 cp = q_rot((frac(cg) - 0.5) / 1.6, ch * 60.0);
        float dc = qm_sdRhombus(cp, float2(0.07, 0.1));
        qa_outline(P, dc, 0.6 * a, float3(0.15, 0.06, 0.14));
        qm_over(P, qa_crysCol(v, cp.x < 0.0 ? 0.75 : 0.4), q_fillA(dc) * a);
    }
}
// RIM (round 2b): DRUSE CLUSTERS on the border, not an even bead ring. A slow cluster envelope along the circle (sampled
// on the circle, so it has no seam) gathers the gems into ~4-6 clumps with bare gaps between them; inside a clump the
// gems grow larger toward its heart (half-width 0.1 -> 0.32, i.e. 3-10 px) and lean outward, a second inner row of small
// gems points inward, and a violet foot shadow (the under-stroke) sits under each clump only
void qa_crystal_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -1.5 || d > 0.6) return;
    float a = min(w, 1.0);
    float sec = qa_sec(w);
    int v = c.variant;
    float2 pl = q_polar(c.p);
    float R = pl.x + d;
    float sd = floor(c.seed) * 0.37;
    float2 dir0 = c.p / max(pl.x, 1e-3);
    float envH = smoothstep(0.44, 0.62, qa_n(dir0 * R * 0.26 + sd));
    // foot shadow under the clumps (dark violet, ragged), the rim's under-stroke
    float foot = q_fillA(abs(d + 0.08) - 0.1 - 0.12 * envH) * smoothstep(0.05, 0.3, envH);
    qm_shadeMap(P, foot * 0.55 * a, float3(0.12, 0.05, 0.12));
    float n = max(floor(Q_TAU * R / 0.62), 6.0);
    float seg = Q_TAU / n;
    float sh = frac(pl.y / seg) < 0.5 ? 1.0 : 0.0;
    [loop] for (int j = 0; j < 4; j++)
    {
        float row = j >= 2 ? 1.0 : 0.0;                               // 0: outer row (outward), 1: inner row (inward)
        float ii = floor(pl.y / seg - 0.5 * row) + fmod((float)j, 2.0) - sh;
        float ang = (ii + 0.5 + 0.5 * row) * seg;
        float2 nrm = float2(cos(ang), sin(ang));
        float e = smoothstep(0.44, 0.62, qa_n(nrm * R * 0.26 + sd));  // the clump envelope at this gem
        float h = q_hash1(ii * 1.91 + row * 7.3 + floor(c.seed));
        if (e < 0.08 || (row > 0.5 && (e < 0.45 || h > 0.6)) || (sec > 0.5 && h > 0.45)) continue;
        float r = row > 0.5 ? (0.09 + 0.06 * h) : (0.1 + 0.22 * e * (0.75 + 0.25 * h));
        float lean = (h - 0.5) * (0.4 + 0.5 * (1.0 - e)) + (row > 0.5 ? 3.14159 : 0.0);
        float2 ax = q_rot(nrm, lean);
        float2 qq = c.p - nrm * (R - 0.08 - 0.1 * row);
        float2 lq = float2(dot(qq, float2(ax.y, -ax.x)), dot(qq, ax));
        qaC_gem(lq, r, v, a, frac(c.t * 0.4 + h), P);
    }
}
// TRAIL (round 2): a SPINNING GEM (it turns about its long axis: the width foreshortens with |cos| and the lit facet
// swaps sides each half turn) with a PRISMATIC WAKE: a ribbon behind it split across its width into 3 hue bands (the
// crystal ramp turned -/0/+), widening and fading, with glints travelling down it and a few shed flecks.
void qa_crystal_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.2 || lq.y > 0.9) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float back = -lq.y;
    // wake ribbon
    float wl = 2.6 * sz;
    float ww = (0.18 + 0.26 * saturate(back / wl)) * sz;      // round 4b (R2 crystal: "tiny trail"): a wider wake
    float sway = 0.05 * sz * sin(back * 3.0 / sz - tm * 4.0 * (1.0 - Q_CALM));
    float xr = (lq.x - sway) / max(ww, 0.01);
    float fade = saturate(1.0 - back / wl) * step(0.0, back);
    float rib = step(abs(xr), 1.0) * fade;
    [branch] if (rib > 0.0)
    {
        float band = floor((xr + 1.0) * 1.5);                                    // 0, 1, 2 across the ribbon
        float3 col = qa_guard(q_hue(qa_crysCol(v, 0.62), (band - 1.0) * 0.55));
        float cov = q_fillA((abs(xr) - 1.0) * ww) * fade;
        qm_underStroke(P, (abs(xr) - 1.0) * ww, 0.03, 0.4 * a * fade, float3(0.15, 0.06, 0.14));
        qm_over(P, col, cov * a * (0.55 + 0.35 * fade));
        float gl = step(0.88, frac(back * 1.4 / sz - tm * 2.0 + band * 0.3));
        qm_over(P, qa_crysCol(v, 0.9), gl * cov * a * 0.7);
    }
    // shed flecks
    float2 fg = float2(lq.x * 4.0 / sz, (back - tm * 1.0) * 4.0 / sz);
    float2 fid = floor(fg);
    float fd = qm_sdRhombus((frac(fg) - 0.5) / 4.0 * sz, float2(qm_w(0.045), qm_w(0.065)));
    float fon = step(0.86, q_hash(fid + 1.0)) * fade * step(0.3, back) * step(abs(lq.x), 0.6 * sz);
    qm_over(P, qa_guard(q_hue(qa_crysCol(v, 0.75), q_hash(fid) * 1.2 - 0.6)), q_fillA(fd) * fon * a);
    // the spinning gem: foreshortened across its width, the lit side swapping each half turn
    float sp = Q_CALM > 0.5 ? 0.6 : tm * 5.0;
    float cw = 0.3 + 0.7 * abs(cos(sp));
    float2 gq = float2(lq.x / cw * (cos(sp) < 0.0 ? -1.0 : 1.0), lq.y + 0.46 * sz);
    qaC_gem(gq, 0.36 * sz, v, a, frac(tm), P);                // round 4b: a gem 1.5x larger
}
float2 qa_crystal_refract(QmCtx c, float dens)
{
    float2 id = floor(c.p * 3.0);
    return (q_hash2(id) - 0.5) * 0.05 * smoothstep(0.4, 0.8, dens);
}

// ================================================================================================ 20 GEL
// Silhouette: glossy blobs (smooth unions) that wobble and stretch, strands that neck and snap, splats; a crisp
// specular dot per lump, a lit and a dark side, translucent. Glossy -> dull with age.
float3 qa_gelCol(int v, float x) { return qa_ramp(11, v, x); }
// paint a gel mass given its distance d (iso), the centre of its nearest lump lc and radius lr, gloss 0..1:
// strong dark-to-light lump shading (dark core-shadow stop on the side away from the light, a bounce-lit lower edge),
// a BIG soft-edged specular (an ellipse ~ 1/4 of the lump) with a crisp hot centre, and a small second glint
void qaG_paint(float2 p, float d, float2 lc, float lr, float gloss, int v, float a, inout QmPaint P)
{
    float cov = q_fillA(d) * a;
    [branch] if (cov <= 0.0) return;
    float2 n = (p - lc) / max(lr, 0.05);
    float ln = dot(n, QA_LIGHT);
    float lit = saturate(0.5 + 0.8 * ln);
    qa_outline(P, d, 0.5 * a, float3(0.1, 0.16, 0.1));
    qm_shadeMap(P, cov * 0.3, float3(0.3, 0.4, 0.3));
    qm_over(P, qa_gelCol(v, 0.14 + 0.62 * lit * lit), cov * 0.85);
    qm_over(P, qa_gelCol(v, 0.04), cov * smoothstep(0.35, 1.0, length(n)) * smoothstep(0.1, -0.5, ln) * 0.75);
    qm_over(P, qa_gelCol(v, 0.5), cov * smoothstep(0.75, 1.0, length(n)) * smoothstep(0.3, 0.8, -ln) * 0.5);   // bounce light
    float rim = q_fillA(d) * (1.0 - q_fillA(d + qm_w(0.02)));
    qm_over(P, qa_gelCol(v, 0.78), rim * a * 0.5 * lit);
    float2 sq = q_rot(p - lc - QA_LIGHT * lr * 0.42, 0.785);
    float spA = max(lr * 0.22, 1.2 * q_px());
    float sd = length(sq / float2(1.0, 0.6)) - spA;
    qm_over(P, qa_gelCol(v, 0.88), q_fillA(sd - spA * 0.5) * cov * gloss * 0.45);
    qm_over(P, qa_gelCol(v, 1.0), q_fillA(sd) * cov * gloss);
    qm_emit(P, qa_gelCol(v, 0.9), 0.3 * q_fillA(sd) * cov * gloss);
    float g2 = length(p - lc + QA_LIGHT * lr * 0.55 - float2(lr * 0.25, 0.0)) - max(lr * 0.07, 0.7 * q_px());
    qm_over(P, qa_gelCol(v, 0.9), q_fillA(g2) * cov * gloss * 0.7);
}
// BODY: lumps on a lattice, smooth-unioned and gated by density, wobbling; trapped bubbles inside
void qa_gel_body(QmCtx c, float dens, float w, inout QmPaint P)
{
    float2 q = qa_up(c);
    float sec = qa_sec(w);
    float D = qa_band(dens, sec, c.p);
    [branch] if (D <= 0.03) return;
    float tm = qa_tm(c), calm = Q_CALM;
    float a = sec > 0.5 ? saturate(w * 1.6) : min(w, 1.0);
    float cs = 0.85;                                                // round 4: larger, more varied lobes (no bubble wrap)
    float2 b = floor(q / cs - 0.5);
    float d = 1e3; float2 lc = 0.0; float lr = 0.3; float best = 1e3;
    [loop] for (int j = 0; j < 4; j++)
    {
        float2 id = b + float2(fmod((float)j, 2.0), floor(j * 0.5));
        float h = q_hash(id + floor(c.seed));
        float2 cc = (id + 0.5 + (q_hash2(id + 1.0) - 0.5) * 0.5) * cs;
        float r = (0.26 + 0.3 * h) * (1.0 + 0.08 * (1.0 - calm) * sin(tm * Q_TAU * 3.5 + h * 6.0));
        float di = length(q - cc) - r;
        if (di < best) { best = di; lc = cc; lr = r; }
        d = qm_smin(d, di, 0.18);
    }
    float F = D + (-d) * 0.9 + qa_sil(q, c.seed, float2(0.0, 0.03 * sin(tm * 1.3) * (1.0 - calm)), 1.4);
    float dd = (0.62 - F) * 0.5;
    qaG_paint(q, dd, lc, lr, 1.0 - 0.7 * c.age, c.variant, a, P);
    float2 bg = q * 4.0;
    float2 bid = floor(bg);
    float bd = length(frac(bg) - 0.5) / 4.0 - qm_w(0.025 + 0.02 * q_hash(bid));
    qm_over(P, qa_gelCol(c.variant, 0.85), q_strokeA(bd, 0.5 * q_px()) * step(0.95, q_hash(bid + 3.0)) * q_fillA(dd + 0.05) * a * 0.7);
}
// PARTICLES: glossy droplets bobbing, some joined to a neighbour by a strand that necks and snaps
void qa_gel_particles(QmCtx c, float region, float w, inout QmPaint P)
{
    [branch] if (region <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = saturate(region * 2.0) * min(w, 1.0);
    float cs = 1.0;
    float2 id = floor(c.p / cs);
    float h = q_hash(id + c.seed + 4.0);
    [branch] if (h > (sec > 0.5 ? 0.25 : 0.55)) return;
    float ph = frac(tm * 0.5 + h);
    float2 c1 = (id + float2(0.12, 0.2) + float2(0.25, 0.6) * q_hash2(id + 9.0)) * cs + float2(0.0, 0.08 * sin(tm * 3.0 + h * 6.0));
    float2 c2 = c1 + float2(0.25 + 0.25 * ph, 0.1 * sin(tm * 2.0));
    float r1 = 0.15 + 0.05 * h, r2 = 0.095;          // round 4b: larger globs (the panel read as specks at 1/2 scale)
    float neck = 0.05 * (1.0 - ph) * (1.0 - ph);
    float d = min(length(c.p - c1) - r1, length(c.p - c2) - r2);
    d = ph < 0.75 ? qm_smin(d, q_sdSeg(c.p, c1, c2) - max(neck, 0.0), 0.05) : d;
    float2 lc = length(c.p - c1) < length(c.p - c2) ? c1 : c2;
    qaG_paint(c.p, d, lc, lc.x == c1.x ? r1 : r2, 1.0, c.variant, a, P);
}
// a strand between A and B that NECKS (thins in the middle as nk -> 1) then SNAPS (nk >= 1: two tails retracting);
// w0 is the half-width at the ends (>= 1 px, so the strand is >= 2 px wide until it necks)
float qaG_strand(float2 p, float2 A, float2 B, float w0, float nk)
{
    float2 ab = B - A;
    float u = saturate(dot(p - A, ab) / max(dot(ab, ab), 1e-5));
    float dl = length(p - A - ab * u);
    float pinch = 1.0 - min(nk, 1.0) * 0.85 * sin(Q_PI * u);
    float d = dl - max(w0 * pinch, 0.0);
    float rt = saturate(nk - 1.0);                                 // after the snap: two tails retracting to the ends
    float e = min(u, 1.0 - u);
    float tl = 0.3 * (1.0 - rt) + 0.02;
    float dt = e < tl ? dl - w0 * (1.0 - 0.8 * e / tl) : 1e3;
    return nk >= 1.0 ? dt : d;
}
// IMPACT: a glob falls stretched -> SQUASHES on contact (0.12-0.15) -> SPLATS (impact window): flattens into a puddle
// with THREE distinct humps (each lump with its own specular) -> a decaying WOBBLE (squash / stretch, preserving
// volume, about 3.5 Hz, visible for > 8 frames) -> satellites fly out on STRANDS (>= 2 px) that neck and snap ->
// the humps slump and melt into a stain
void qa_gel_impact(QmCtx c, float w, inout QmPaint P)
{
    float k = clamp(c.scale / 2.5, 0.35, 2.5);
    float2 q = float2(c.p.x, -c.p.y) / k;
    [branch] if (abs(q.x) > 3.4 || q.y < -1.6 || q.y > 3.4) return;
    float a = c.age, tm = qa_tm(c), calm = Q_CALM;
    float sec = qa_sec(w), wa = min(w, 1.0);
    int v = c.variant;
    float px = q_px() / k;
    float fall = qm_win(a, 0.0, 0.12);
    float squash = qm_win(a, 0.11, 0.14) * (1.0 - qm_win(a, 0.14, 0.17));
    float splat = calm > 0.5 ? qm_win(a, 0.15, 0.35) : q_easeOut(qm_win(a, 0.14, 0.21));
    float melt = qm_win(a, 0.7, 1.0);
    float wt = max(a - 0.17, 0.0) * 1.6;                                     // seconds since the splat (approx.)
    float wob = (1.0 - calm) * 0.3 * sin(wt * Q_TAU * 3.0) * exp(-wt * 1.6) * step(0.17, a);    // visible ~1 s (> 8 frames)
    // stain
    float2 gq = float2(q.x, q.y * 2.2);
    float st = q_fillA((length(gq) - 1.7 * splat) * k) * splat * wa;
    qm_shadeMap(P, st * 0.3 * (0.5 + melt), float3(0.3, 0.42, 0.28));
    qm_over(P, qa_gelCol(v, 0.1), st * 0.3 * melt);
    float d, lr;
    float2 lc;
    [branch] if (a < 0.14)
    {
        // the falling glob, stretched along its fall, then squashed flat on contact
        float y = 2.6 * (1.0 - fall * fall) + 0.3;
        float sy = lerp(1.35, 0.55, squash), sx = 1.0 / sqrt(sy);
        float2 bc = float2(0.0, lerp(y, 0.2, squash));
        float r0 = 0.42;
        d = (length((q - bc) / float2(r0 * sx, r0 * sy)) - 1.0) * r0 * min(sx, sy);
        lc = bc; lr = r0;
    }
    else
    {
        // the puddle: a flat lobed base and three humps, wobbling (volume-preserving squash and stretch)
        float sy = (1.0 + wob), sx = 1.0 / sqrt(max(sy, 0.3));
        float bh = (0.32 - 0.12 * splat) * (1.0 - 0.6 * melt) * sy;
        float bw = (0.65 + 0.85 * splat) * sx;
        d = (length((q - float2(0.0, bh * 0.6)) / float2(bw, bh)) - 1.0) * bh;
        d += 0.04 * sin(atan2(gq.y, gq.x) * 7.0 + floor(c.seed)) * splat;
        lc = float2(0.0, bh * 0.6); lr = bh;
        float bestH = 1e3;
        [unroll] for (int i = 0; i < 3; i++)
        {
            float s = i - 1.0;
            float hw = (1.0 + wob * (abs(s) > 0.5 ? -0.8 : 1.0) * (0.6 + 0.4 * s * s));   // humps wobble out of phase
            float hr = (abs(s) > 0.5 ? 0.46 : 0.7) * splat * (1.0 - 0.55 * melt) * (0.9 + 0.2 * q_hash1(i + floor(c.seed)));
            float2 hc = float2(s * 0.9 * splat * sx, (0.28 + (abs(s) > 0.5 ? 0.0 : 0.55)) * (1.0 - 0.7 * melt) * hw);   // centre hump peaks at ~1.5 iso = 1 cell (24 px)
            float di = (length((q - hc) / float2(1.0 / sqrt(hw), hw)) - hr) * min(hw, 1.0);
            if (di < bestH) { bestH = di; lc = hc; lr = hr; }
            d = qm_smin(d, di, 0.05);
        }
    }
    qaG_paint(q * k, d * k, lc * k, lr * k, 1.0 - 0.8 * melt, v, wa, P);
    // satellites flying out on strands that neck and snap
    [branch] if (a > 0.15 && melt < 1.0 && sec < 0.5)
    {
        float tau = (a - 0.15) * 1.3;
        [loop] for (int j = 0; j < 4; j++)
        {
            float2 hh = q_hash2(float2(j * 3.3, floor(c.seed) + 6.0));
            float s = (j < 2 ? -1.0 : 1.0) * (0.3 + 0.6 * hh.x);
            float up = (j == 1 || j == 2) ? 1.0 : 0.0;                              // two strands shoot UP off the humps
            float2 root = up > 0.5 ? float2(s * 0.5, 1.0 * (1.0 - 0.7 * melt)) : float2(s * 1.15, 0.3);
            float2 pos = root + (up > 0.5 ? float2(s * 0.7, 3.4 + hh.y) : float2(s * 2.6, 2.6 + hh.y)) * tau - float2(0.0, 6.0 * tau * tau);
            pos.y = max(pos.y, 0.08);
            float r = 0.1 + 0.05 * hh.y;
            float dd = length(q - pos) - r;
            float nk = saturate(tau / (0.16 + 0.08 * hh.y)) + saturate((tau - 0.16 - 0.08 * hh.y) * 6.0);
            float ds = qaG_strand(q, root, pos, max(0.075, 1.1 * px), nk);
            dd = qm_smin(dd, ds, 0.04);
            qaG_paint(q * k, dd * k, pos * k, r * k, 1.0 - melt, v, wa * (1.0 - melt), P);
        }
    }
}
// GROUND (round 2): a GLOSSY PUDDLE with a lobed, ragged outline (no disc): a dark outline, a RAISED MENISCUS (a dark
// inner groove and a bright lip just inside the edge), a slow-moving SHEEN band across it (the gloss is the identity),
// 2-3 glossy LUMPS that wobble, each with its specular, and TRAPPED BUBBLES (ring + glint) drifting very slowly.
void qa_gel_ground(QmCtx c, float inside, float w, inout QmPaint P)
{
    [branch] if (inside <= 0.0) return;
    float tm = qa_tm(c);
    float sec = qa_sec(w), a = min(w, 1.0);
    int v = c.variant;
    float sc = max(c.scale, 1.0);
    float2 gq = float2(c.p.x, c.p.y * 1.5);
    float rr = length(c.p) / sc;
    float pf = qa_n(gq * 0.45 + c.seed * 0.011) + 0.05 * (qa_n(gq * 1.6) - 0.5) + 0.75 * (0.66 - rr);
    float dP = (0.5 - pf) * 1.4;                                      // ~ iso distance to the puddle edge
    float cov = q_fillA(dP) * a * saturate(inside * 4.0);
    [branch] if (cov <= 0.0 && dP > 0.2) return;
    qa_outline(P, dP, 0.6 * a, float3(0.04, 0.12, 0.06));
    qm_shadeMap(P, cov * 0.35, float3(0.3, 0.42, 0.32));
    float depth = saturate(-dP / 0.8);
    qm_over(P, qa_gelCol(v, 0.2 + 0.18 * depth), cov * (0.72 + 0.18 * depth));
    // raised meniscus
    qm_over(P, qa_gelCol(v, 0.05), q_fillA(abs(dP + 0.2) - max(0.04, 0.8 * q_px())) * cov * 0.6);
    qm_over(P, qa_gelCol(v, 0.72), q_fillA(abs(dP + 0.09) - max(0.035, 0.7 * q_px())) * cov * 0.9);
    // sheen: a soft diagonal band of light drifting across
    float sh = frac((gq.x * 0.35 - gq.y * 0.5) / sc * 1.2 - tm * 0.03);
    float sheen = smoothstep(0.0, 0.08, sh) * (1.0 - smoothstep(0.08, 0.22, sh)) * smoothstep(0.35, 0.65, qa_n(gq * 0.8 + 2.0));
    qm_over(P, qa_gelCol(v, 0.8), sheen * cov * 0.45 * (1.0 - sec * 0.5));
    // trapped bubbles
    float2 bg = (gq + float2(0.0, tm * 0.05)) * 2.2;
    float2 bid = floor(bg);
    float bh = q_hash(bid + 31.0);
    [branch] if (bh < 0.14 && depth > 0.15)
    {
        float2 bo = (frac(bg) - 0.5 - (q_hash2(bid) - 0.5) * 0.4) / 2.2;
        float br = 0.05 + 0.06 * frac(bh * 13.0);
        float db = length(bo) - br;
        qm_over(P, qa_gelCol(v, 0.12), q_fillA(db) * cov * 0.5);
        qm_over(P, qa_gelCol(v, 0.7), q_strokeA(db, 0.5 * q_px()) * cov * 0.8);
        qm_over(P, qa_gelCol(v, 1.0), q_fillA(length(bo - QA_LIGHT * br * 0.45) - max(br * 0.25, 0.7 * q_px())) * cov);
    }
    // lumps
    int nL = sec > 0.5 ? 1 : 2 + (int)(q_hash1(floor(c.seed) * 0.37) * 1.99);
    float sd = floor(c.seed);
    [unroll] for (int l = 0; l < 3; l++)   // unrolled: nL folds to 1 in secondary-only variants (fxc X3557)
    {
        if (l >= nL) break;
        float hl = q_hash1(l * 2.71 + sd + 5.0);
        float an = l * 2.39996 + hl * 2.0 + sd;
        float2 lcen = float2(cos(an), sin(an) * 0.67) * sc * (0.08 + 0.3 * hl);
        float lr = sc * (0.09 + 0.06 * frac(hl * 7.1)) * (1.0 + 0.06 * sin(tm * 4.0 + hl * 6.0) * (1.0 - Q_CALM));
        float2 rel = (c.p - lcen) / float2(1.0, 0.8);
        float dl = length(rel) - lr;
        [branch] if (dl < 0.1) { qm_shadeMap(P, q_fillA(length(c.p - lcen - float2(0.0, lr * 0.45)) - lr * 1.05) * a * 0.3, float3(0.1, 0.2, 0.12)); qaG_paint(c.p, dl * 0.9, lcen, lr, 1.0, v, a, P); }
    }
}
// RIM (round 2): a GEL BAND whose thickness varies (2-7 px) along the border, swelling into LUMPS (each with its own
// specular via qaG_paint), SAGGING DRIPS hanging down-screen from it that grow, neck into a bulb and let go on their own
// cycles, a dark under-stroke so it reads on any map. Gloss, not leaves: no stems, no alternating beads.
void qa_gel_rim(QmCtx c, float d, float w, inout QmPaint P)
{
    [branch] if (d < -1.0 || d > 1.0) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    int v = c.variant;
    float2 pl = q_polar(c.p);
    float R = max(pl.x + d, 0.5);
    float u = pl.y * R;
    float wmG;
    float gmG = qa_rimGap(pl.y, c.seed, wmG);                       // round 4: 3 real gaps, width >= 2:1
    float hw = (0.07 + 0.16 * smoothstep(0.25, 0.75, qa_n(float2(u * 0.8, 3.0 + c.seed * 0.01)))) * wmG * 1.15 - 0.15 * (1.0 - gmG);
    a *= saturate(gmG * 3.0);
    float db = abs(d - 0.05) - hw;
    float2 lc = c.p * (R - 0.05) / max(pl.x, 1e-3);
    float lr = max(hw, 0.12);
    // lumps
    float cs = 0.75;
    float li = floor(u / cs);
    [unroll] for (int j = -1; j <= 1; j++)
    {
        float id = li + j;
        float h = q_hash1(id * 1.37 + floor(c.seed));
        [branch] if (h < 0.7)
        {
            float ang = (id + 0.5 + (h - 0.35) * 0.5) * cs / R;
            float r = 0.12 + 0.13 * frac(h * 7.7) + 0.02 * sin(tm * 3.5 + h * 6.0) * (1.0 - Q_CALM);
            float2 cc = (R - 0.06) * float2(cos(ang), sin(ang));
            float dl = length(c.p - cc) - r;
            if (dl < db + 0.05) { lc = cc; lr = r; }
            db = qm_smin(db, dl, 0.1);
        }
    }
    // sagging drips, down-screen
    float dcs = 0.38;
    float bx = floor(c.p.x / dcs);
    float xc = (bx + 0.5) * dcs;
    [unroll] for (int s2 = 0; s2 < 2; s2++)
    {
        float sgn = s2 == 0 ? -1.0 : 1.0;
        float hb = q_hash1(bx * 2.13 + s2 * 4.7 + floor(c.seed));
        [branch] if (abs(xc) < R * 0.95 && hb < 0.38)
        {
            float y0 = sgn * sqrt(R * R - xc * xc);
            float cyc = Q_CALM > 0.5 ? 0.6 : frac(tm * (0.25 + 0.2 * hb) + hb * 5.0);
            float L = (0.25 + 0.45 * frac(hb * 9.1)) * smoothstep(0.0, 0.8, cyc);
            float fallen = smoothstep(0.85, 1.0, cyc);
            float2 dq = c.p - float2(xc + 0.03 * (hb - 0.2), y0);
            float tu = saturate(dq.y / max(L, 1e-3));
            float neck = 1.0 - 0.55 * smoothstep(0.5, 0.85, cyc) * sin(Q_PI * tu);
            float dr = length(float2(dq.x, dq.y - tu * L)) - max(0.075 * (1.0 - 0.4 * tu) * neck, 0.75 * q_px());
            float2 bc = float2(0.0, L + 0.06 + 0.8 * fallen);
            float rb = 0.1 * (0.6 + 0.4 * cyc);
            float bulb = length(dq - bc) - rb;
            dr = fallen > 0.0 ? max(dr, -(dq.y - L * 0.6)) : dr;
            float dd = min(dr, bulb);
            if (bulb < db) { lc = c.p - dq + bc; lr = rb; }
            db = qm_smin(db, dd, 0.06);
        }
    }
    qm_underStroke(P, db, 0.06, 0.55 * a, float3(0.03, 0.09, 0.05));
    qaG_paint(c.p, db, lc, lr, 1.0, v, a, P);
}
// TRAIL: a glob stretched along its flight (squash and stretch), a strand tail and shed droplets
void qa_gel_trail(QmCtx c, float along, float across, float w, inout QmPaint P)
{
    float2 lq = qa_up(c);
    [branch] if (abs(lq.x) > 1.2 || lq.y > 0.8) return;
    float tm = qa_tm(c), a = min(w, 1.0);
    float sz = clamp(c.scale / 0.8, 0.5, 2.0);
    float st = 1.0 + 0.25 * sin(tm * 12.0);
    float d = (length(lq / float2(0.25 * sz / st, 0.3 * sz * st)) - 1.0) * 0.25 * sz;
    float back = -lq.y;
    float tail = abs(lq.x - 0.06 * sz * sin(back * 4.0 - tm * 6.0)) - max(0.11 * sz * saturate(1.0 - back / (1.6 * sz)) * (1.0 - 0.45 * sin(Q_PI * saturate(back / (1.6 * sz)))), 0.9 * q_px());
    tail = (back > 0.0 && back < 1.6 * sz) ? tail : 1e3;
    float dd = qm_smin(d, tail, 0.08 * sz);
    float ph = frac(tm * 1.5);
    float2 dp = float2(0.04 * sz, -(1.7 + 0.8 * ph) * sz);
    dd = min(dd, length(lq - dp) - 0.06 * sz * (1.0 - ph));
    qaG_paint(lq, dd, float2(0.0, 0.0), 0.28 * sz, 1.0, c.variant, a, P);
}
float2 qa_gel_refract(QmCtx c, float dens) { return qa_fl(c.p * 1.2) * 0.02 * smoothstep(0.4, 0.8, dens); }

// ================================================================================================ dispatch (QebMatter.cginc API)
bool qmA_color(int m, int v, float t, out float3 c)
{
    int mi = qa_index(m);
    c = mi >= 0 ? qa_ramp(max(mi, 0), v, t) : float3(0.0, 0.0, 0.0);
    return mi >= 0;
}
bool qmA_body(int m, QmCtx c, float dens, float w, inout QmPaint P)
{
    bool ok = false;
    [branch] if (m == QM_FIRE) { qa_fire_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_ICE) { qa_ice_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_WATER) { qa_water_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_WIND) { qa_wind_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_EARTH) { qa_earth_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_LIGHTNING) { qa_lightning_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_NATURE) { qa_nature_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_POISON) { qa_poison_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_ACID) { qa_acid_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_FORCE) { qa_force_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_CRYSTAL) { qa_crystal_body(c, dens, w, P); ok = true; }
    else [branch] if (m == QM_GEL) { qa_gel_body(c, dens, w, P); ok = true; }
    return ok;
}
bool qmA_particles(int m, QmCtx c, float region, float w, inout QmPaint P)
{
    bool ok = false;
    [branch] if (m == QM_FIRE) { qa_fire_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_ICE) { qa_ice_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_WATER) { qa_water_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_WIND) { qa_wind_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_EARTH) { qa_earth_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_LIGHTNING) { qa_lightning_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_NATURE) { qa_nature_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_POISON) { qa_poison_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_ACID) { qa_acid_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_FORCE) { qa_force_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_CRYSTAL) { qa_crystal_particles(c, region, w, P); ok = true; }
    else [branch] if (m == QM_GEL) { qa_gel_particles(c, region, w, P); ok = true; }
    return ok;
}
bool qmA_impact(int m, QmCtx c, float w, inout QmPaint P)
{
    bool ok = false;
    [branch] if (m == QM_FIRE) { qa_fire_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_ICE) { qa_ice_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_WATER) { qa_water_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_WIND) { qa_wind_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_EARTH) { qa_earth_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_LIGHTNING) { qa_lightning_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_NATURE) { qa_nature_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_POISON) { qa_poison_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_ACID) { qa_acid_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_FORCE) { qa_force_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_CRYSTAL) { qa_crystal_impact(c, w, P); ok = true; }
    else [branch] if (m == QM_GEL) { qa_gel_impact(c, w, P); ok = true; }
    return ok;
}
bool qmA_ground(int m, QmCtx c, float inside, float w, inout QmPaint P)
{
    bool ok = false;
    [branch] if (m == QM_FIRE) { qa_fire_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_ICE) { qa_ice_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_WATER) { qa_water_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_WIND) { qa_wind_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_EARTH) { qa_earth_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_LIGHTNING) { qa_lightning_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_NATURE) { qa_nature_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_POISON) { qa_poison_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_ACID) { qa_acid_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_FORCE) { qa_force_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_CRYSTAL) { qa_crystal_ground(c, inside, w, P); ok = true; }
    else [branch] if (m == QM_GEL) { qa_gel_ground(c, inside, w, P); ok = true; }
    return ok;
}
bool qmA_rim(int m, QmCtx c, float d, float w, inout QmPaint P)
{
    bool ok = false;
    [branch] if (m == QM_FIRE) { qa_fire_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_ICE) { qa_ice_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_WATER) { qa_water_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_WIND) { qa_wind_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_EARTH) { qa_earth_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_LIGHTNING) { qa_lightning_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_NATURE) { qa_nature_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_POISON) { qa_poison_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_ACID) { qa_acid_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_FORCE) { qa_force_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_CRYSTAL) { qa_crystal_rim(c, d, w, P); ok = true; }
    else [branch] if (m == QM_GEL) { qa_gel_rim(c, d, w, P); ok = true; }
    return ok;
}
bool qmA_trail(int m, QmCtx c, float along, float across, float w, inout QmPaint P)
{
    bool ok = false;
    [branch] if (m == QM_FIRE) { qa_fire_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_ICE) { qa_ice_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_WATER) { qa_water_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_WIND) { qa_wind_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_EARTH) { qa_earth_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_LIGHTNING) { qa_lightning_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_NATURE) { qa_nature_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_POISON) { qa_poison_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_ACID) { qa_acid_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_FORCE) { qa_force_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_CRYSTAL) { qa_crystal_trail(c, along, across, w, P); ok = true; }
    else [branch] if (m == QM_GEL) { qa_gel_trail(c, along, across, w, P); ok = true; }
    return ok;
}
bool qmA_refract(int m, QmCtx c, float dens, out float2 o)
{
    o = 0.0;
    // contract 7f: dens < 0 = an IMPACT context (|dens| = weight, c.age drives it). Only force displaces the map at impact
    // (round 4, its pressure front and shove); every other group-A matter returns 0, and the body functions never see
    // dens < 0. Two nested single-value branches, no compound condition (7c).
    [branch] if (dens < 0.0)
    {
        [branch] if (m == QM_FORCE) o = qa_force_impactRefract(c, -dens);
        return qa_index(m) >= 0;
    }
    [branch] if (m == QM_FIRE) o = qa_fire_refract(c, dens);
    else [branch] if (m == QM_ICE) o = qa_ice_refract(c, dens);
    else [branch] if (m == QM_WATER) o = qa_water_refract(c, dens);
    else [branch] if (m == QM_WIND) o = qa_wind_refract(c, dens);
    else [branch] if (m == QM_EARTH) o = qa_earth_refract(c, dens);
    else [branch] if (m == QM_LIGHTNING) o = qa_lightning_refract(c, dens);
    else [branch] if (m == QM_NATURE) o = qa_nature_refract(c, dens);
    else [branch] if (m == QM_POISON) o = qa_poison_refract(c, dens);
    else [branch] if (m == QM_ACID) o = qa_acid_refract(c, dens);
    else [branch] if (m == QM_FORCE) o = qa_force_refract(c, dens);
    else [branch] if (m == QM_CRYSTAL) o = qa_crystal_refract(c, dens);
    else [branch] if (m == QM_GEL) o = qa_gel_refract(c, dens);
    return qa_index(m) >= 0;
}
#endif
