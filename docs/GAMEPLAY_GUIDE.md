# Gameplay guide

New here? Read [your first hour as a Monster](FIRST_HOUR_MONSTER.md) first. This guide describes the gameplay mod as a player meets it. Numbers marked "design value" are the mod's settings,
not the result of long play-testing. The in-game Evolution page always shows the real requirements of your build.

## Starting as a monster

Choose **New Game → Monster**. The genotype offers 22 species:
Slime, Goblin, Kobold, Skeleton, Snake, Lesser Water Elemental, Lesser Wind Elemental, Lesser Fire Elemental, Lesser Earth Elemental, Lesser Ice Elemental, Lesser Gravity Elemental, Angel, Devil, Taotie, Unlaid Shade, Knotjewel Brood, Lesser Void Elemental, Lesser Time Elemental, Lesser Space Elemental, Lesser Soul Elemental, Kirin Hatchling, Draconic Hatchling.

Each species has a fixed body, fixed starting organs (its mutations) and fixed starting abilities. Monsters **cannot
buy ordinary mutations** with mutation points; instead, levelling up gives **organ mutation points (OMP)**, which
train organs you already own (one point and one action per rank, within the game's usual caps). Mutated Human and
True Kin are unchanged.

## Skill points

Monsters gain skill points by the game's own rule: on every level-up,
**25 + 4 x (base Intelligence - 10)** skill points (Mutated Humans start from 50 and True Kin from 70 in the base game;
the Monster base is 25). Every point of *base* Intelligence counts, not the attribute modifier; temporary bonuses
and penalties do not count, as in the base game. Skills that add skill points per level (for example Yis of the
Tenfold Path, +30) add to this amount.

| Base Intelligence | 10 | 12 | 14 | 16 | 18 | 20 | 24 | 30 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Skill points per level | 25 | 33 | 41 | 49 | 57 | 65 | 81 | 105 |

- Starting species have base Intelligence 10 to 18 (for example Snake 10, Fire Elemental 12, Soul Elemental 15,
  Goblin 18), so they gain 25 to 57 skill points per level.
- Every evolution raises Intelligence by at least 1 (at least 2 on branches whose main attribute is Intelligence), and
  that gain counts from the next level-up. Example: a Soul Elemental (Intelligence 15, 45 per level) evolving into an
  Intelligence branch has Intelligence 17 and gains 53 per level afterwards.
- After an evolution your level returns to 1, and **every level you gain again pays skill points** in each
  cultivation cycle. The evolution itself grants none; your skill points and learned skills are kept.
- Raising base Intelligence above its highest value so far in another permanent way (for example with an attribute
  point) follows the base game: it also pays 4 points for each level above 1 already gained in the current cycle.
- Since 0.9.7 hit points follow the base game too: every level-up, also one gained again after an evolution, gives 1 to 4 plus the
  Toughness modifier, at least 1 (before: always 2, and only once per lifetime level).
- Attribute points (every third level) are still awarded only once per lifetime level, and Monsters still receive no ordinary mutation points.

## Evolving

Open the character sheet (**Tab**) and select the **Evolution** page. It has three sections:

- **Evolution** (Ctrl+1): your lineage as a tree of icons. Lanes are marked primary ("-"), Holy ("^") and Demonic
  ("v"), so colour is never the only cue. Forms are current (@), completed (+), available (>), locked (#) or sealed
  (x). **Ctrl+T** switches tree and list view, **Ctrl+G** fits the tree, **Ctrl+R** returns to your form, **Ctrl+B**
  previews the evolution animation. Selecting a form shows its requirements, attribute and HP changes, anatomy, organs
  and techniques. Inspection never commits.
- **Natural Weapons** (Ctrl+2): temper your innate weapons (claws, fangs, horns, tails...).
- **Organs** (Ctrl+3): train your organs with OMP.

To evolve, select an available form, choose the action, then **Review evolution**, then **Become**. Evolution is
permanent and commits the branch.

**Requirements.** An evolution asks for a character level, a minimum in one attribute (the branch's main
attribute), ranks in your core and branch organs and, on later stages of some branches, a skill. The catalogue's
level gates are: L5 x 94, L6 x 22, L7 x 22, L8 x 22, L10 x 194, L11 x 194, L12 x 194, L13 x 194 (number of evolutions per level). The first evolution of every species is
available from level 5.

**What resets.** After an evolution your character level returns to **1** and XP to 0, and your organ ranks return
to **1**; unused OMP is lost. What you trained is not lost: each organ keeps a *retained mastery*, and its power uses
an effective mastery that never drops when you evolve. Identity, skills, items, compatible equipment and the world
are kept.

**Attributes.** Every evolution permanently raises all six attributes. Each branch has a **main attribute** (the
attribute its evolutions ask for; Holy and Demonic routes have their own). The main attribute rises by at least +2,
each of the other five by at least +1, never less than the destination form's own authored gain, and the main
attribute always rises the most. With the default settings that is +2 / +1 / +1 / +1 / +1 / +1, 7 points per
evolution and 35 over a five-stage branch. The gains go to base values, so they survive the level and organ-rank
resets and saving and loading; they are applied once per evolution, a cancelled evolution grants nothing, and they
give no attribute or mutation points. The review popup and the Evolution page show "Required character level: N"
(met, or how many levels remain), the remaining requirements, the main attribute and a **Permanent attribute gains**
list with the main row highlighted. Characters from earlier versions keep their attributes; the rule applies from
their next evolution.

## Branches

Every species has at least two **primary branches** (72 in all), each five transformations
long. The eleven original species also have an **Apex** cultivation branch with a cultivation organ, signature and
support techniques, a Dao Domain and an ultimate.

### Holy and Demonic ascension

At the first stage of a branch the menu offers **Continue** (the primary branch), **Holy** or **Demonic** ascension.
Ascension is irreversible: the review shows an IRREVERSIBLE warning, and the primary forms you left become sealed.
There are 144 ascension routes. Each grants a **law organ** that adds, stage by stage, a
signature and a support technique, a Dao Domain and its development, then an ultimate, an Enhanced Domain and a
passive toggle. Holy laws place judgement marks that later Domain beats sentence; Demonic laws sign debts that later
beats rupture.

## Natural weapons

Hitting with your own natural weapon earns *refinement*. On the Natural Weapons page you **temper** it: tiers run
from 0 to 10, capped at twice your stage, so a starter cannot temper yet. Tiers raise the damage die, penetration and
to-hit; some lineages add an element (Heat, Cold, Electric) from tier 2. All innate weapons share one tier and keep it
through evolution.

## Organs

Organs are your mutations. Training raises an organ's rank; evolving returns ranks to 1 but keeps mastery. Each
organ's page shows the next rank's values, the techniques it unlocks and what is still missing.

## Techniques, Dao Domains and ultimates

- Every targeted technique opens an **area preview** that marks each cell: guaranteed (square), secondary risk
  (bullet), collateral (!), obstructed (#), invalid (x). Previewing and cancelling are free.
- Techniques declare a **collateral policy** (Indiscriminate, Discriminating, Precise, Protective) and what terrain
  they may damage. Before an Indiscriminate effect would hit a friendly or neutral creature, the game asks again.
  Important world characters and engine objects are protected.
- **Dao Domains** are discs centred on you (design values: radius 6, 8, 10 and 13 for the Enhanced Stage 5). Each
  beat strikes every creature inside that its policy admits, without a limit of targets; the pattern cells hit hardest.
  A Domain ends on death, zone change or load.
  The **Dao Domain – Passive** toggle (off by default) keeps a small aura around you.
- **Ultimates** are telegraphed and come in three waves after your next actions. Together they strike the whole circle of
  9 cells around you, everyone in it once; cast inside your own Domain they consume it and take its ground too.

## Heat and cold

Evolved Fire and Ice forms climb temperature ladders and radiate an aura that is Indiscriminate. Use the **Contain
Heat** / **Still the Cold** toggle in settlements: an uncontained Fire form can burn villagers and turn them hostile.

## Comparing equipment and tracking quests

- **Equipment comparison** (on by default): wearable and wieldable items in the inventory, pick-up and trade lists get
  a short tag comparing them with what you have in that slot, for example `[AV +2 DV -1 Wt +5#]` (green better, red
  worse, grey neutral; the sign and name are always written out), `[free slot]` or `[same]`. Look at the item for the
  full comparison. As a Monster, the comparison follows your current body: an item your body has no slot for gets no
  tag. Unidentified items are not compared.
- **Quest helper** (on by default, shows nothing until you track a quest): Ctrl+O opens the tracker list, where you
  track up to 3 quests, stop tracking or switch; Ctrl+I (or a click on the panel header) switches between each quest's
  next objective and all its objectives. On the Quests page of the character sheet, Ctrl+O tracks the highlighted quest.
  The panel shows only what the quest log shows, without locations or map markers.

## Wild cultivation monsters

Since 0.6.0 you will meet Monsters in the world: slimes in the salt marsh, water spirits by rivers, fire spirits in
canyons and salt deserts, skeletons and ghosts in ruins, kobolds and earth spirits in caves, void and time spirits on
the reef and in the deep strata. Near Joppa almost all are unevolved; evolved forms, and from the second stage Holy or
Demonic ones, become possible as regions get more dangerous, and the strongest appear only in the deepest or most
anomalous places, and very rarely. They are ordinary creatures of the world: they fight with their natural weapons
and a few native mutations, do not evolve, never use your cultivation systems, and give the game's normal experience.
Each lineage belongs to one of twelve **cultivation societies** (spirit beasts, elemental spirits, flame and frost spirits, the
restless dead, dragonkin, the celestial and infernal hosts, the hive-knot, monster tribes, the devourers, anomalous
spirits); some are neutral to you, most are hostile at first. Since 0.6.4 a society appears in your reputation screen once you have seen, looked at or defeated one of its
members; killing members, water rituals with the sentient ones and your Holy or Demonic form move your standing, and hunting the devourers wins you friends among the rest. Details:
[WORLD_SPAWNING.md](WORLD_SPAWNING.md) and [FACTIONS.md](FACTIONS.md).

## Cultivation combat (0.6.3)

Wild Monsters now fight with their lineage techniques; from stage 3 they can raise a Dao Domain and at stage 5 they
gather a telegraphed ultimate (marked ground, announced: it fills a circle of 9 cells; leave it, find a wall, or strike first). They only ever target creatures hostile to
them. Look at a creature to read its techniques. See [CULTIVATION_COMBAT.md](CULTIVATION_COMBAT.md).

## Spiritual hunting (0.6.2)

Wild Monsters now leave spiritual remains and, by lineage, stage and affinity, cores and materials. Higher-stage kills
reward more; the sovereign-grade cores come from fifth-stage forms only. Butcher remains with the game's Butchery
skill for the lineage's remnant material. Since 0.7.0 the items are ingredients and materials of the cultivation economy ([CULTIVATION_ECONOMY.md](CULTIVATION_ECONOMY.md)). See [SPIRITUAL_HUNTING.md](SPIRITUAL_HUNTING.md).

## Scriptures (0.9.1)

A Human Cultivator knows scriptures, not just one: find or earn a manual (sect library, merchant, hidden realm, inheritance), *study* it (it takes real turns, stops when a hostile appears or you are hurt, and resumes with the progress kept), then take it up from the Cultivation screen (Alt+C, *Scripture*) or from the manual's inventory action. Switching takes one turn and the new scripture settles for 60 turns of cultivation. Mastery (five stages) is earned only by cultivating with the scripture. See [SCRIPTURES.md](SCRIPTURES.md).

## Spiritual martial arts (0.9.2)

A Human Cultivator also learns techniques: strikes, guards, sidesteps and leaps that spend spiritual energy and appear on the ability bar. Find a technique manual (sect library, merchant, exploration, hidden realm), study it (real turns, interrupted by enemies or injury), then equip it from Alt+C, *Spiritual martial arts*, *Loadout*. Higher grades are stronger and need a higher realm; every technique grows with your realm. Read the [Martial Arts guide](MARTIAL_ARTS.md).

## Options

See [OPTIONS.md](OPTIONS.md).

## Optional visual mods

- **QEB Celestial Effects** draws attacks, techniques, Domains, ultimates, auras, summons and evolutions as
  full-map shader effects (25 elemental matters, Holy and Demonic ornaments, motifs). It needs Qud Shader Library and
  Windows. It has a master switch, a reduced-motion mode, intensity and quality settings and a flash limiter that is
  on by default; it honours the game's "Disable fullscreen color effects" and "Disable fullscreen screen-warping
  effects" options.
- **QEB Xuanhuan Visual Overhaul** replaces the base game's tiles, connected walls, the map glyph sheet and the
  interface frames with original cultivation-fantasy artwork, adds a high-resolution tile layer and two open-licence
  typefaces. Since 0.6.0 it also gives the people and creatures of the base game new art (professions, peoples,
  animals, machines, plants and the unusual beings of Qud), with a separate switch for that art. Since 0.6.1 it also
  redraws the items of the base game (weapons as jian, dao and polearms, lamellar armour and robes, pills, elixirs,
  jade slips and spirit stones) and can draw the equipment a character wears and wields on the player, on NPCs and on
  the Monster forms whose body can hold it. It changes no rules and stores nothing in saves.

### Xuanhuan world identity (0.6.1)

With the gameplay mod alone, the items and creatures of the base game can carry cultivation-world names, and items get
rewritten descriptions: a long sword becomes a *jian*, a snapjaw becomes *hyena-kin*. The names are shown, not stored:
internal names, quests, trade, crafting and saves are untouched, numbers and statistics stay exact, and proper names of
characters, peoples' own names and sect and settlement titles keep their original form. Unidentified artifacts stay
unidentified. Both switches are in *Options > Xuanhuan World Identity*; see the item and creature glossaries
([GLOSSARY_ITEMS.md](GLOSSARY_ITEMS.md), [GLOSSARY_CREATURES.md](GLOSSARY_CREATURES.md)).

### Xuanhuan world identity: places (0.6.5)

The world map has new art, and the regions and landmarks you Look at carry Xuanhuan names and descriptions: *Ivory Salt Sea (salt dunes)*, *Joppa (Salt-Farm Hamlet)*. The original name is always part of the text, so you can still follow quests and travel advice. Zone titles, the journal and the quest log keep the game's own words. Three options in *Options > Xuanhuan World Identity* switch the names, the descriptions and the art independently; see [GLOSSARY_PLACES.md](GLOSSARY_PLACES.md).

### Cultivation Sects (0.8.0, corrected in 0.8.1)

Since 0.8.1 a patrol disciple or elder of the house that owns the land can be met on the surface (rarely, only inside its territory); a patrol elder gives assignments like the one at the compound.


Fourteen houses keep walled compounds on the overland map; see the [sect guide](SECTS.md). Walk into one, talk to the warden (*status*, *apply*), and nothing is forced: you may join, refuse, or stay independent forever.

### Cultivation Economy (0.7.0; professions 0.7.1)

Press **Alt+A** (the key at the A position of a QWERTY keyboard) to open the cultivation menu: alchemy, spiritual medicine, treasure forging, equipment and artifact refinement, and recipe information. Study jade slips to learn formulae, gather herbs, minerals and fungi in the wild and from apothecaries and tinkers, and spend beast cores, lineage materials and essences from hunting. Pills and treasures give temporary boons (two at a time at most); refinement improves an item you own in place. Since 0.7.1 what you make is worth more than what it cost to make, so alchemy, treasure forging and refinement can be a trade (merchants pay `value x P` and sell at `value / P`; P grows with Ego, reputation and Persuasion). Everything is explained in [CULTIVATION_ECONOMY.md](CULTIVATION_ECONOMY.md).

## Living Cultivator World (0.9.3)

Human cultivators now walk the world. Look at one to read their title and their realm compared with yours. Most are not hostile: wanderers and independent specialists keep to themselves, and sect members treat you according to your standing with their house. Rogue cultivators attack on sight, and stronger ones live only in more dangerous regions. A cultivator of a much higher realm is a mortal threat, so look before you fight. They use their techniques when they have the spiritual energy and a clear shot, and guard, evade or retreat when hurt.
