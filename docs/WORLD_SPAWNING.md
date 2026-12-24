# Wild cultivation monsters (world spawning)

New in 0.6.0. The Monsters you can play, and all their evolved forms, also live in the world of Caves of Qud as wild
creatures. This page explains where they appear, how often, and how evolved they are. Options:
[OPTIONS.md](OPTIONS.md#living-cultivation-world-new-in-060).

## How they enter the world

- Every one of the 958 forms has its own wild creature (blueprint `QEB_Wild_<form>`, for example
  `QEB_Wild_slime_root`), generated from the same evolution catalogue as the playable forms. It uses the form's art,
  body, description and name.
- The mod adds one small invisible entry ("slot") to 38 of the game's own creature lists: the wilderness of each
  biome, rivers and marshes, caves and the deep strata, ruins, Palladium Reef, Lake Hinnom, the Moon Stair and the
  crypts. When the game's area builder rolls that slot while it **generates a new area**, the slot becomes one
  cultivation monster. Nothing is spawned while you play, per turn or around you.
- No native creature is removed or replaced, and the lists' own rules (chances, group sizes) are unchanged.
- **Settlements get none.** Villages and the game's story locations do not use these lists, and the mod refuses
  slots while a settlement builder runs. Joppa is untouched.
- An area is generated once and then saved: revisiting or reloading never adds new ones.
- They never appear in the game's "dynamic" encounter tables (used by some ruins, lairs and quests), and neither do
  the playable Monster bodies.

## Which one: habitat, stage, branch, alignment

Each cultivation monster is chosen in four steps:

1. **Lineage by habitat.** Water elementals, snakes and slimes in marshes and by rivers; snakes, kirin, hive-minds
   and taotie in the jungles; wind and earth spirits, goblins and kobolds in the hills; ice and earth in the
   mountains; fire spirits, skeletons and snakes in canyons and salt deserts; kobolds, earth spirits and slimes in the
   caves; skeletons and ghosts in ruins and crypts; void, time, space and soul spirits on Palladium Reef, the Moon
   Stair and in the deep strata; angels and devils in the anomalous and holy places. All 22 lineages have homes.
2. **Evolution stage by the region's difficulty tier** (the game's own zone tier; below ground, the depth). It never
   depends on your level or your evolution, so the world does not change when you evolve.
3. **Branch:** each of the lineage's branches is equally likely, so a lineage with more branches is not more common.
4. **Holy or Demonic** (from stage 2): usually the primary form, sometimes Holy or Demonic; ruins, tombs, the reef,
   Lake Hinnom, the Moon Stair and the deep strata lean toward Holy or Demonic.

### Stages by tier (chance among cultivation monsters, %)

| Region tier | unevolved | stage 1 | stage 2 | stage 3 | stage 4 | stage 5 |
|---:|---:|---:|---:|---:|---:|---:|
| 1 (around Joppa) | 97 | 3 | – | – | – | – |
| 2 | 93 | 6 | 1 | – | – | – |
| 3 | 90 | 7 | 2.2 | 0.8 | – | – |
| 4 | 89 | 7.5 | 2.4 | 0.9 | 0.2 | – |
| 5 | 88 | 8 | 2.6 | 1 | 0.38 | 0.02 |
| 6 | 83 | 9 | 3.8 | 2.8 | 1.2 | 0.2 |
| 7 | 79 | 9.5 | 4.5 | 3.9 | 2.4 | 0.7 |
| 8 | 74 | 10 | 5.5 | 5 | 3.8 | 1.7 |

Stage 3 needs tier 3, stage 4 tier 4 and stage 5 tier 5 or deeper (for example the strata from depth 31 or the
late-game regions). Since 0.9.7 the hard regions (tiers 6 to 8) hold clearly more evolved ones than before.

## How many

- At **Standard** the slot is sized to about 5–8 % of the individual creatures a merged list produces (5–6 % in the
  starting marsh and ruins, 7 % in ordinary biomes and caves, 8 % in wilderness sectors and crypts).
- A generated area also holds lairs, set pieces and creatures from lists that are not merged, so of **all** creatures
  in an area about 2–3 % are cultivation monsters (measured in game: 17 of 623 creatures in 37 new areas around the
  starting regions). Expect one every two areas or so; many areas have none.
- **Rare** halves and **Abundant** doubles the number. The stage and lineage mix stay the same.

## What they are like

- Ordinary creatures of the world, scaled by stage: level 3 (unevolved) up to 33 (stage 5), with matching hit points,
  armour, a natural weapon of their lineage (claws, fangs, slime, elemental core, …) and a few native mutations that
  the game's AI can use (for example pyrokinesis for fire spirits).
- They **do not evolve**. They fight with techniques of their lineage, from stage 3 with Dao Domains and at stage 5 with an
  ultimate ([CULTIVATION_COMBAT.md](CULTIVATION_COMBAT.md)), and leave spiritual remains and materials ([SPIRITUAL_HUNTING.md](SPIRITUAL_HUNTING.md)).
- Killing one gives the game's normal experience for its level; tier scaling and the optional Always Award XP rule
  apply as to any creature.
- Each belongs to a lineage faction: see [FACTIONS.md](FACTIONS.md).

## Saves

- Existing saves work. Areas generated after installing 0.6.0 can hold cultivation monsters; areas already generated
  are not changed. The twelve new factions are added to the save, with their starting reputation, when it loads.
- Turning the option off stops new ones from being generated; the ones already in the world stay (they are ordinary
  saved creatures).
- **A save that contains wild cultivation monsters needs the gameplay mod**, like a Monster save.
