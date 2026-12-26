# Caves of Cultivation

A fan-made cultivation overhaul for Caves of Qud: play a **Monster** that evolves through branching forms, or a **Human Cultivator** who
absorbs Qi and breaks through seven realms.

<p align="center"><img src="mods/QudEvolutionBenchmark/Title/QebTitleCavesOfCultivation.png" alt="Caves of Cultivation title art" width="720"></p>

> **Unofficial fan mod.** Caves of Cultivation is not made, endorsed or supported by Freehold Games or the game's publisher, and it is
> not a Freehold Games product. You need your own copy of **Caves of Qud**. No file of the game is included here.

**Download:** [the latest release](../../releases/latest) (version 1.2.0). **Install:** [INSTALL.md](INSTALL.md).
Back up your saves first. It is tested by programs and scripted runs of the real game on Windows; nobody has played it from beginning to end yet.

## What it is

You play one of two kinds of character, and both grow far beyond what the base game allows.

- **Monster.** Begin as one of 22 weak creatures (Slime, Goblin, Kobold, Skeleton, Snake, Lesser Water Elemental, Lesser Wind Elemental, Lesser Fire Elemental, Lesser Earth Elemental, Lesser Ice Elemental, Lesser Gravity Elemental, Angel, Devil, Taotie, Unlaid Shade, Knotjewel Brood, Lesser Void Elemental, Lesser Time Elemental, Lesser Space Elemental, Lesser Soul Elemental, Kirin Hatchling, Draconic Hatchling) and evolve, five times, through 958 forms along
  72 branches and Holy or Demonic ascensions. Every evolution is a permanent choice. Monsters never buy ordinary mutations; their body is
  their power. [Your first hour as a Monster](docs/FIRST_HOUR_MONSTER.md)
- **Human Cultivator.** Begin as a human of one of sixteen origins, gather Qi (the power in all things), and break through **28 stages** in seven realms, from Early Mortal to Peak Mahayana. Each realm
  multiplies your damage by 12 against lower realms; equals fight as the base game does. [Your first hour as a Human Cultivator](docs/FIRST_HOUR_HUMAN.md)

A short tour with pictures: **[Showcase](docs/SHOWCASE.md)**.

## What is in it

| | |
|---|---|
| [Monster evolution](docs/GAMEPLAY_GUIDE.md) | branching forms with their own bodies, natural weapons, organs, techniques, Dao Domains and ultimates |
| [Cultivation](docs/HUMAN_CULTIVATION.md) | seven realms, four spiritual talents, breakthroughs that can fail |
| [Scriptures](docs/SCRIPTURES.md) | 96 original scriptures in four grades (Mortal, Earth, Sky, Heaven), 56 of them taught by the sects; learned from real manuals, mastered by practice |
| [Martial arts](docs/MARTIAL_ARTS.md) | 192 original techniques (112 taught by the sects, 80 independent) in fifteen elements: strikes, guards, sidesteps, leaps |
| [Body cultivation](docs/BODY_CULTIVATION.md) | a second path beside or instead of the first, with methods, medicine and body arts |
| [Spiritual arsenal](docs/SPIRITUAL_ARSENAL.md) | 162 spiritual artifacts and talismans that a cultivator binds to themselves and whose powers they can use |
| [Sects](docs/SECTS.md) | fourteen sects with compounds, ranks, assignments, territories and eight hidden realms |
| [Ancient inheritances](docs/ANCIENT_INHERITANCES.md) | sixteen hidden realms that no sect keeps, each with a legacy that exists nowhere else |
| [A living world](docs/WORLD_SPAWNING.md) | wild Monsters with [techniques of their own](docs/CULTIVATION_COMBAT.md), human cultivators of every realm, [twelve factions](docs/FACTIONS.md) of wild creatures |
| [Hunting](docs/SPIRITUAL_HUNTING.md) and [economy](docs/CULTIVATION_ECONOMY.md) | remains, herbs, pills, medicine, forging, refinement, trade |
| Names and pictures | Xuanhuan names for [items](docs/GLOSSARY_ITEMS.md), [creatures](docs/GLOSSARY_CREATURES.md) and [places](docs/GLOSSARY_PLACES.md), original art throughout |
| Comfort | equipment comparison, quest helper, explanations; [nearly every part has its own switch](docs/OPTIONS.md), and switching off deletes nothing |

## Pictures

| Cultivation screen | Choosing a spiritual talent |
|---|---|
| ![The Cultivation screen of a Human Cultivator](docs/screenshots/cultivation-screen.png) | ![Spiritual talent choice at the start](docs/screenshots/cultivation-talent.png) |

| Choosing an origin | A breakthrough |
|---|---|
| ![The nine Human Cultivator origins at character creation](docs/screenshots/cultivation-origins.png) | ![A successful breakthrough](docs/screenshots/cultivation-breakthrough.png) |

Pictures show Caves of Qud (c) Freehold Games running with this mod (see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md#screenshots)).

## Installation

1. Quit the game and **back up your saves**. Then choose the branch `diaspora` for Caves of Qud in Steam (*Properties* → *Betas*).
2. Download `CavesOfCultivation-<version>.zip` from the [Releases page](../../releases) and extract it into the `Mods` folder of the game's user folder,
   `%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud\`, so that you have `Mods/QudEvolutionBenchmark/manifest.json`.
3. Start the game. *Options* → *Mods*: tick **Enable mods** and **Allow scripting mods**. Then enable *Caves of Cultivation* under *Mods* in the main menu and restart.
4. Choose **New Game**, then **Monster** or **Human Cultivator**.

Details, the optional companions and troubleshooting: [INSTALL.md](INSTALL.md).

## Dependencies

- **Required:** Caves of Qud on the Steam branch `diaspora`. The gameplay mod needs nothing else.
- **Optional:** *QEB Xuanhuan Visual Overhaul* 0.8.1 (original tiles, themed interface, visible equipment) and
  *QEB Celestial Effects* 0.5.4.2 (elemental shader animations; needs the separate Steam Workshop mod *Qud Shader Library*).
  Without them everything works; the mod's own creatures and items keep their pictures, and only the things of the base game look as they always did.
- The **Diaspora DLC** is optional, and the mod leaves its content as it is.

## Compatibility

Tested on **Caves of Qud 2.0.213.26** (game version 1.2, the `diaspora` Steam branch), Windows 10, Direct3D 11, with the DLC on. The default branch (2.0.211) is
not supported. macOS, Linux and gamepads are not verified. Existing characters keep loading and are never converted. Every game played on with the mod needs it from then on.
Mods that change genotypes, mutations or the character sheet may conflict. Details: [Compatibility](docs/COMPATIBILITY.md) and [Known limitations](docs/KNOWN_LIMITATIONS.md).

## Roadmap

1.2.0 is the last step of the road planned since 0.5.4; each step is in the [CHANGELOG](CHANGELOG.md) and the [ROADMAP](ROADMAP.md). Nothing further is promised.

## Documentation and links

Start here: [Installing](INSTALL.md) | [First hour as a Monster](docs/FIRST_HOUR_MONSTER.md) | [First hour as a Human Cultivator](docs/FIRST_HOUR_HUMAN.md) | [Showcase](docs/SHOWCASE.md)
The guides are linked in the table above. For the curious: [Options](docs/OPTIONS.md) | [Known limitations](docs/KNOWN_LIMITATIONS.md) | [Notes of earlier versions](docs/VERSION_NOTES.md) | [Building](docs/BUILDING.md) | [Releases](../../releases) | [Issues](../../issues)

Repository layout: `mods/` holds the gameplay mod and the two optional companions, `fx/` and `tools/` are for building only, `docs/` holds the guides.

## Credits and licences

Created by the Caves of Cultivation contributors. All code is MIT; all artwork is CC0; the two typefaces of the Xuanhuan Visual Overhaul
are SIL OFL 1.1 ([LICENSE.md](LICENSE.md), [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)). The Celestial Effects shaders draw through *Qud
Shader Library* by realmt, a separate mod that is not part of this project. Caves of Qud and its names belong to their owners. This
repository's internal names (`QudEvolutionBenchmark`, `qeb.*`) are historical and kept so existing saves keep working.

Found a bug? Open an [issue](../../issues) with your game version, mod versions and the relevant part of `Player.log`, with anything
personal removed.
