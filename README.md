# Caves of Cultivation

A fan-made cultivation overhaul for Caves of Qud: play a **Monster** that evolves through branching forms, or a **Human Cultivator** who
absorbs Qi and breaks through seven realms.

<p align="center"><img src="mods/QudEvolutionBenchmark/Title/QebTitleCavesOfCultivation.png" alt="Caves of Cultivation title art" width="720"></p>

> **Unofficial fan mod.** Caves of Cultivation is not made, endorsed or supported by Freehold Games or the game's publisher, and it is
> not a Freehold Games product. You need your own copy of **Caves of Qud**. No file of the game is included here.

**Download:** [the latest release](../../releases/latest) (version 0.9.6.1). **Install:** [INSTALL.md](INSTALL.md).
Back up your saves first. All checks so far are automated and scripted runs on Windows; nobody has play-tested it by hand yet.

## Overview

Caves of Cultivation adds two ways to play, both inspired by xianxia and xuanhuan stories.

- **Monster.** Start as one of 22 weak creatures (Slime, Goblin, Kobold, Skeleton, Snake, Lesser Water Elemental, Lesser Wind Elemental, Lesser Fire Elemental, Lesser Earth Elemental, Lesser Ice Elemental, Lesser Gravity Elemental, Angel, Devil, Taotie, Unlaid Shade, Knotjewel Brood, Lesser Void Elemental, Lesser Time Elemental, Lesser Space Elemental, Lesser Soul Elemental, Kirin Hatchling, Draconic Hatchling) and evolve through
  958 forms along 72 branches and Holy or Demonic ascension routes. Each evolution is a permanent choice;
  Monsters cannot buy ordinary mutations.
- **Human Cultivator** (0.9.0). An ordinary human with ordinary equipment, skills and experience, who cultivates. Choose one of
  nine origins (an inheritor, a wanderer, or an outer disciple of any of the seven sects), a spiritual talent and a scripture, and learn more
  scriptures from manuals as you play. Use the
  **Cultivate** action to absorb Qi, then break through **28 stages** from Early Mortal to Peak Mahayana. Power multiplies with every
  realm. Press **Alt+C** for the Cultivation screen. See the [Human Cultivator guide](docs/HUMAN_CULTIVATION.md).

The world around you is cultivation-flavoured too: wild cultivation creatures and twelve factions, seven sects with compounds, ranks and
hidden realms, an economy of herbs, pills and forged treasures, Xuanhuan names for places and items, and optional shader animations.

## Features

- **Ancient Inheritances** (0.9.6): eight hidden realms that no sect keeps, from a drowned tomb to the Empty Seat. Find their gates, pass their guardians,
  and bring back treasures, scriptures and techniques that exist nowhere else. See the [Ancient Inheritances guide](docs/ANCIENT_INHERITANCES.md).
- **Spiritual Arsenal** (0.9.5): 81 spiritual artifacts and talismans, from river-pebble swords to the bell of the first morning. They wake for a
  Human Cultivator of the right realm, give their gifts and lend their arts. Forge them, open their veins, burn talismans. See the
  [Spiritual Arsenal guide](docs/SPIRITUAL_ARSENAL.md).
- **Body Cultivation** (0.9.4): a second path for Human Cultivators. Temper your body through seven realms with training, body methods, beast
  blood, medicinal baths and pills, and learn body arts. Cultivate body, spirit or both; dual cultivators are distinctly stronger. The Iron
  Mountain Body Temple is its centre. See the [Body Cultivation guide](docs/BODY_CULTIVATION.md).
- **Living Cultivator World** (0.9.3): the world is inhabited by human cultivators who follow your rules: wanderers, specialists, members of
  all seven sects and hostile rogues, from common Mortals to very rare high realms. They fight with their own spiritual martial techniques.
  Population, frequency and combat AI have their own options.
- **Spiritual Martial Arts** (0.9.2): 88 original techniques (56 taught by the seven sects, 32 independent) in four categories (Offensive, Defensive,
  Evasive, Movement) and four grades (Mortal, Earth, Sky, Heaven). Fifteen elements change what a technique does, higher grades are categorically better,
  and every technique grows with your cultivation realm. Techniques spend the spiritual energy you cultivate, are learned from manuals (study takes real turns),
  have their own mastery and cooldowns, and appear on your ability bar. 0.9.5 adds four *orbit methods*, which let more things float around you, 0.9.6 four legacies.
  See the [Martial Arts guide](docs/MARTIAL_ARTS.md).
- **Cultivation Scriptures** (0.9.1; four more in 0.9.6): 44 original scriptures in four grades (Mortal, Earth, Sky, Heaven), 28 of them taught by the seven sects
  and 16 found or bought independently. Scriptures are real manuals you study (a real, interruptible action), take up and switch; each has its
  own five-stage mastery earned only by practice. Higher grades are strictly better in the fundamentals; realms now also turn aside the
  negative effects of lower-realm creatures. See the [Scripture guide](docs/SCRIPTURES.md).
- **Human Cultivators** (0.9.0): nine origins, four spiritual talents (Mortal, Earth, Sky, Heaven; each strictly better than the last),
  a real Qi absorption action with interruptions, 28 stages with breakthroughs that can fail, and
  exponential power (each realm multiplies your damage by 12 against lower realms; equal realms fight as the base game does).
- **Monster evolution**: branching forms, natural weapons, organs, Dao Domains, techniques, ultimates and wild Monsters with their own AI.
- **Sects** (0.8): seven sects (three orthodox, two demonic, two independent) with territories, ranks, assignments, merit, services and
  four hidden realms. Outer-disciple cultivators begin as real members.
- **Economy** (0.7): spiritual hunting, herbs, alchemy, spiritual medicine, treasure forging and trade.
- **World identity** (0.6): Xuanhuan names and original art for creatures, items and places.
- **Quality of life** (optional): equipment comparison, quest helper, presentation options. All have switches under
  Options, Caves of Cultivation; the whole Human Cultivator system has its own switch and turning it off deletes nothing.

## Screenshots

| Cultivation screen | Choosing a spiritual talent |
|---|---|
| ![The Cultivation screen of a Human Cultivator](docs/screenshots/cultivation-screen.png) | ![Spiritual talent choice at the start](docs/screenshots/cultivation-talent.png) |

| Choosing an origin | A breakthrough |
|---|---|
| ![The nine Human Cultivator origins at character creation](docs/screenshots/cultivation-origins.png) | ![A successful breakthrough](docs/screenshots/cultivation-breakthrough.png) |

Screenshots show Caves of Qud (c) Freehold Games running with this mod (see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md#screenshots)).

## Installation

1. Quit the game and **back up your saves**.
2. Download `CavesOfCultivation-<version>.zip` from the [Releases page](../../releases) and extract it into your Caves of Qud `Mods` folder,
   so that you have `Mods/QudEvolutionBenchmark/manifest.json`.
3. Start the game, open the mod manager, enable the mod and **Allow C# scripting mods**, then restart.
4. Choose **New Game**, then **Monster** or **Human Cultivator**.

Details, the optional companions and troubleshooting: [INSTALL.md](INSTALL.md).

## Dependencies

- **Required:** Caves of Qud. The gameplay mod needs nothing else.
- **Optional:** *QEB Xuanhuan Visual Overhaul* 0.8.0 (original tiles, themed interface, visible equipment) and
  *QEB Celestial Effects* 0.5.4.2 (elemental shader animations; needs the separate Steam Workshop mod *Qud Shader Library*).
  Without them everything works and is drawn in plain colour.
- The **Diaspora DLC** is optional and untouched: its content stays native.

## Compatibility

Tested on **Caves of Qud 2.0.213.26** (game version 1.2, the `diaspora` Steam branch), Windows 10, Direct3D 11, with the DLC on
(earlier versions also with it off). The default branch (2.0.211) is not supported: 0.9.0 to 0.9.3 do not compile there, and later versions have not been tried on it. macOS and Linux are untested. Other mods that change
genotypes, mutations or the character sheet may conflict. Existing characters keep loading and are never converted; Monster and Human
Cultivator saves need the gameplay mod. Monster saves made on the default branch lose their mutation data when the game upgrades them on
2.0.213: start a new Monster there. Details: [COMPATIBILITY.md](docs/COMPATIBILITY.md) and [KNOWN_LIMITATIONS.md](docs/KNOWN_LIMITATIONS.md).

## Roadmap

Released: 0.5.4 to 0.8.2 (see [CHANGELOG.md](CHANGELOG.md)), 0.9.0 Human Cultivation Foundations, 0.9.1 Cultivation Scriptures, 0.9.2 Spiritual Martial Arts, 0.9.3 Living Cultivator World with two maintenance releases, 0.9.4 Body Cultivation, 0.9.5 Spiritual Arsenal, and 0.9.6 Ancient Inheritances with one maintenance release. Planned
next: **0.9.7** The Great Cultivation Overhaul, **1.0.0** the complete Caves of Cultivation. No dates are
promised. The full checklist is in [ROADMAP.md](ROADMAP.md).

## Documentation and links

[Human Cultivator guide](docs/HUMAN_CULTIVATION.md) | [Body Cultivation](docs/BODY_CULTIVATION.md) | [Spiritual Arsenal](docs/SPIRITUAL_ARSENAL.md) | [Ancient Inheritances](docs/ANCIENT_INHERITANCES.md) | [Scriptures](docs/SCRIPTURES.md) | [Martial Arts](docs/MARTIAL_ARTS.md) | [Gameplay guide](docs/GAMEPLAY_GUIDE.md) | [Options](docs/OPTIONS.md) | [Sects](docs/SECTS.md) |
[Economy](docs/CULTIVATION_ECONOMY.md) | [Factions](docs/FACTIONS.md) | [Building](docs/BUILDING.md) | [Releases](../../releases) |
[Issues](../../issues)

Repository layout: `mods/` holds the gameplay mod and the two optional companions, `fx/` and `tools/` are for building only, `docs/` holds the guides.

## Credits and licences

Created by the Caves of Cultivation contributors. All code is MIT; all artwork is CC0; the two typefaces of the Xuanhuan Visual Overhaul
are SIL OFL 1.1 ([LICENSE.md](LICENSE.md), [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)). The Celestial Effects shaders draw through *Qud
Shader Library* by realmt, a separate mod that is not part of this project. Caves of Qud and its names belong to their owners. This
repository's internal names (`QudEvolutionBenchmark`, `qeb.*`) are historical and kept so existing saves keep working.

Found a bug? Open an [issue](../../issues) with your game version, mod versions and the relevant part of `Player.log`, with anything
personal removed.
