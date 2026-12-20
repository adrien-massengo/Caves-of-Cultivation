# Spiritual hunting (new in 0.6.2)

Wild cultivation Monsters (the creatures of the [Living Cultivation World](WORLD_SPAWNING.md)) now leave spiritual
remains and materials when they die. This is the foundation of the cultivation economy. Since 0.7.0 these items are the ingredients and
materials of alchemy, spiritual medicine, treasure forging and equipment refinement (see
[CULTIVATION_ECONOMY.md](CULTIVATION_ECONOMY.md)); they can also be carried, looked at and traded. In 0.6.2, when they
were introduced, nothing consumed them yet.

## What you can find

| Kind | Items | What decides it |
|---|---|---|
| **Cores** | 72: 12 families (beast, undead, elemental, draconic, celestial, demonic, ...) x 6 grades | the creature's lineage decides the family, its stage the grade: mortal, yellow, mystic, earth, heaven, sovereign |
| **Signature materials** | 66: three per lineage (lesser, refined, peerless) | the lineage, by stage band |
| **Affinity essences** | 57: 19 affinities (flame, frost, void, bolt, venom, ...) x 3 bands | the affinity of the branch the creature belongs to |
| **Alignment residues** | 4: Holy (sanctified) and Demonic (tainted), refined and peerless | only Holy and Demonic forms |
| **Spiritual remains** | 66: one per lineage and stage band | the lineage |
| **Remnant materials** | 22: one per lineage | made only by butchering remains |

Remains are native corpse-type items: inert, **not food**, heavy. The game's own **Butchery** skill turns remains into
the lineage's remnant material (there is no custom butchery screen). A creature that dies in fire or to a vaporising
attack may leave no remains; fire-resistant bone lineages keep theirs, slimes and similar leave ashes, and a vaporised
creature leaves only its core, if the roll succeeds.

## How much you find

Higher stages leave more, better and more reliably. Provisional chances per kill, by stage of the dead creature
(root = 0 ... fifth evolution = 5):

| Stage | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| Core | 6% | 12% | 25% | 45% | 70% | always |
| Signature material | 25% | 35% | 45% | 60% | 75% | always |
| Affinity essence | 8% | 15% | 25% | 35% | 50% | always |
| Holy / Demonic residue | - | - | 20% | 30% | 45% | always |
| Spiritual remains | 60% | 70% | 80% | 90% | always | always |

There is a small chance (4%) that a core is one grade better. On an eligible kill, stage-5 forms always leave a sovereign-grade core.
Values and chances are **provisional** until the release has been play tested by people; they may change.

## What never rewards

Rewards come only from wild cultivation Monsters killed once. Nothing is produced for summons, temporary creatures,
clones, your own body, your evolution bodies, training objects, or creatures made before 0.6.2 (they carry no
provenance mark, and they leave no remains either). Killing is never needed to keep a reward: nothing is placed in a living creature's inventory, and
nothing is duplicated by loading a save, by a second death event or by cloning. Spawn frequency, monster stats, XP and
difficulty are unchanged.

## Option

Options -> Caves of Cultivation -> **Spiritual hunting rewards** (`OptionQebSpiritualHunting`, default Yes; part of the
Integrated preset). Off: wild Monsters leave no rewards and no remains; items you already own stay in your inventory.

## Art

All 287 items have original 16x24 art; the Xuanhuan Visual companion adds 32x48 high-definition twins. The items are
fully usable without the companion.
