# Caves of Cultivation

A fan-made cultivation and monster-evolution overhaul for Caves of Qud, featuring branching transformations,
supernatural abilities, Dao Domains and elemental shader animations.

> **Unofficial fan mod.** Caves of Cultivation is not made, endorsed or supported by Freehold Games or the game's
> publisher. It is not a Freehold Games product. You need your own copy of **Caves of Qud** to use it. No file of the game is
> included in this repository.

<p align="center"><img src="mods/QudEvolutionBenchmark/Title/QebTitleCavesOfCultivation.png" alt="Caves of Cultivation title art" width="720"></p>

> **Status: release 0.5.7.** It passed automated engine checks and scripted in-game checks on Windows.
> Back up your saves before installing.

## What it is

Caves of Cultivation adds a playable **Monster** genotype to Caves of Qud. You start as a weak creature and grow by
**evolving**: every evolution is a permanent choice between branches, in the spirit of xianxia / xuanhuan cultivation
stories.

- **22 starting species**: Slime, Goblin, Kobold, Skeleton, Snake, Lesser Water Elemental, Lesser Wind Elemental, Lesser Fire Elemental, Lesser Earth Elemental, Lesser Ice Elemental, Lesser Gravity Elemental, Angel, Devil, Taotie, Unlaid Shade, Knotjewel Brood, Lesser Void Elemental, Lesser Time Elemental, Lesser Space Elemental, Lesser Soul Elemental, Kirin Hatchling, Draconic Hatchling.
- **72 primary branches** and **144 Holy and Demonic ascension
  routes** (72 Holy, 72 Demonic), for **958 forms** joined by
  **936 evolutions**, each with its own evolution animation.
- **Branching evolution.** Evolution is gated by level, attributes, organ ranks and, on later stages, skills. After
  an evolution your character level and the ranks of your organs return to 1; trained strength is kept as mastery.
  The first evolution of every branch is available from character level 5.
- **Skill points follow Intelligence.** On every level-up a Monster gains the game's own amount, 25 + 4 per point of
  base Intelligence above 10 (49 at Intelligence 16, 65 at 20), in every cultivation cycle. Intelligence raised by
  evolution counts from the next level-up. See [the gameplay guide](docs/GAMEPLAY_GUIDE.md#skill-points).
- **Permanent attribute gains.** Every evolution raises the destination form's main attribute by at least +2 and
  each of the other five attributes by at least +1 (never less than the form's own authored gain; the main attribute
  always rises the most): 7 points per evolution with the default table. The gains go to base values, survive the
  level and mutation resets and saving and loading, and grant no attribute or mutation points.
- **Natural weapons.** Claws, fangs, horns, tails and other innate weapons that you temper as you evolve.
- **Organs.** Fixed starting organs (the Monster genotype cannot buy ordinary mutations); organ mutation points train
  the organs you own.
- **Dao Domains.** Circular domains that rise around you, with beats, patterns and an optional passive aura.
- **Ultimates and techniques.** Signature and support techniques, telegraphed ultimates, area previews for every
  technique, and a collateral policy that warns before you hit allies or neutrals.
- **Holy and Demonic ascension.** From the first stage, an irreversible choice between continuing the primary branch
  or ascending as Holy (judgement marks) or Demonic (debts that rupture), each with its own law organ.
- **Elemental shader animations** (optional mod): 25 elemental "matters" with their own shapes, motion and colours,
  drawn as full-map effects for attacks, techniques, Domains, ultimates, auras, summons and evolutions.
- **Xuanhuan visual overhaul** (optional mod): original tiles for the base game, connected walls, a high-resolution
  tile layer, a themed interface, and (optional) animated tiles and visible equipment on human NPCs.
- **Presentation and information options** (since 0.5.6, all optional): coloured ground, clearer remembered areas,
  drawn flames on burning things, speech bubbles, health bars, red and green rings, an Amber interface theme, ability,
  mutation and skill explanations, key stats on Look, an optional Always Award XP rule, and an "Integrated Xuanhuan
  Experience" preset. They are under Options → Caves of Cultivation; no other mod is needed.
- **Equipment comparison and quest helper** (since 0.5.7, each optional): short comparison tags such as
  `[AV +2 DV -1]` in the inventory, pick-up and trade lists, with a fuller comparison when you look at an item; and a
  small tracker panel for up to 3 quests and their objectives (Ctrl+O to choose quests, Ctrl+I to switch views).
- **Title screen**: original Caves of Cultivation title art on the main menu; the option "Title screen art" (Options →
  Caves of Cultivation, section Existing Visual Settings) turns it off and brings back the original title at once.

A longer introduction is in [docs/GAMEPLAY_GUIDE.md](docs/GAMEPLAY_GUIDE.md).

## Screenshots

| Main menu with the title art | Evolution page (level requirement and permanent attribute gains) |
|---|---|
| ![Main menu with the Caves of Cultivation title](docs/screenshots/title-screen.png) | ![Evolution page of a Lesser Fire Elemental at level 5](docs/screenshots/evolution-page.png) |

Screenshots show Caves of Qud (c) Freehold Games running with this mod (see
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md#screenshots)).

## What is in this repository

| Folder | Mod (install folder name) | Required? |
|---|---|---|
| `mods/QudEvolutionBenchmark/` | the gameplay mod, version 0.5.7 (mod ID `qeb.mod.evolutionbenchmark`) | **yes** |
| `mods/QebCelestialFx/` | Celestial Effects, the elemental shader animations, version 0.5.4 (`qeb.fx.celestial`) | optional; needs Qud Shader Library |
| `mods/QebXuanhuanVisual/` | Xuanhuan Visual Overhaul, version 0.5.6 (`qeb.visual.xuanhuan`) | optional |
| `fx/` | shader sources of the effects mod and the Unity editor script that builds its shader bundle | for building only |
| `tools/` | `validate_mods.py` (static checks) and `build_release.py` (builds the install ZIPs) | for building only |
| `docs/` | gameplay guide, building notes, known limitations | |

The internal folder names and IDs (`QudEvolutionBenchmark`, `qeb.*`) come from the project's development name and are
kept so that existing saves keep working. "Caves of Cultivation" is the public name.

## Installing

Short version (details and troubleshooting in [INSTALL.md](INSTALL.md)):

1. Quit Caves of Qud and **back up your saves**.
2. Download the release ZIPs from the Releases page (`CavesOfCultivation-<version>.zip` and, if you want them,
   `QebCelestialFx-<version>.zip` and `QebXuanhuanVisual-<version>.zip`), or build them from this repository with
   `python tools/build_release.py`. (Releases up to 0.5.4 were previews whose file names end in `-UNVERIFIED`.)
3. Extract the gameplay ZIP into your Caves of Qud `Mods` folder so that the result is
   `Mods/QudEvolutionBenchmark/manifest.json` (the ZIP already contains that folder). Do the same for the optional
   mods you want.
4. Start the game, open the mod manager, **enable the mods and "Allow C# scripting mods"** (all three mods contain C#
   that the game compiles), then restart the game. The gameplay mod is listed as *Caves of Cultivation*.
5. Choose **New Game → Monster** and pick a species.

### Optional: elemental shader animations

The Celestial Effects mod draws through **Qud Shader Library** by realmt, a separate Steam Workshop mod that is not
part of this project and is not redistributed here:
<https://steamcommunity.com/sharedfiles/filedetails/?id=3822020203>. Subscribe to it on the Workshop (or install it
from there), enable it together with Celestial Effects, and restart. Without it, or on macOS / Linux, Celestial
Effects simply stays idle and the gameplay mod plays its own simpler tile effects.

## Compatibility and limitations

- Tested with **Caves of Qud 2.0.211.58** on **Windows 10**, with the game's **Direct3D 11** renderer.
  Other game versions, macOS and Linux are untested; the shader animations are Windows-only.
- C# scripting mods must be allowed. Without C#, nothing of the gameplay mod works.
- The Monster genotype is the mod's own; Mutated Human and True Kin are unchanged. Other mods that change
  genotypes, mutations, the character sheet or the main menu may conflict.
- On the first launch after installing the shader animations, the first uses of some effects can stall the game
  for up to about a second while the graphics driver compiles shaders; later launches are smooth.
- Balance values are design targets, not the result of long play-testing.
- **Testing of 0.5.7**: automated engine checks and scripted in-game runs only; no human play-testing.
- **Existing characters**: nothing is awarded or taken away retroactively. From 0.5.5 their next level-up pays the
  Intelligence-based skill points; their skill points, skills and attributes are kept as they are. (From 0.5.4: a
  character that has not evolved yet and is level 4 on one of the eleven original species' two historical branches
  needs one more level for its first evolution; on the other branches the first evolution opens at level 5.)
- **Title screen**: the title's placement is measured for the logo of Caves of Qud 2.0.211.58; a game update that
  changes the main-menu logo can shift it (the option still restores the original). The small subtitle is hard to
  read at 800x600.

- **Bright Qud and Always Award XP**: the features of theirs that this release reproduces are built in, so neither
  is needed for them: since 0.5.7 this includes Bright Qud's item comparison and quest banner. Bright Qud's own
  replacement sprite sets and its other interface tweaks are not reproduced, and the quest helper deliberately gives
  no location or direction hints.
  If you keep either enabled, Caves of Cultivation's matching features step aside. Bright Qud redraws many map tiles
  itself, so while it is enabled the Xuanhuan tiles can be hidden under its art and the animated tiles do not show.

Full list: [docs/KNOWN_LIMITATIONS.md](docs/KNOWN_LIMITATIONS.md).

## Existing saves

- Internal IDs are unchanged, so characters made with earlier versions of the gameplay mod load as before, with the
  attributes, skill points and skills they had. The Intelligence-based skill points apply from the next level-up and
  the attribute rule of 0.5.4 from the next evolution; no saved field was added.
- The title screen, the 0.5.6 presentation and information options, equipment comparison, Celestial Effects and
  Xuanhuan Visual Overhaul store nothing in saves. The quest helper keeps only the list of quests you track (and its
  view), as a small text value in the game's own state; a save without the mod simply ignores it.

## Updating, uninstalling and rolling back

- **Update:** quit the game, back up your saves, delete the old mod folder(s), extract the new ZIP(s). Read the
  [CHANGELOG](CHANGELOG.md) first.
- **Uninstall:** quit the game and delete `Mods/QudEvolutionBenchmark` (and the optional folders). The two optional
  mods store nothing in saves and can be removed at any time. **Monster characters need the gameplay mod**: do not
  load a Monster save without it.
- **Roll back:** quit, restore the save backup you made before installing or updating, delete the mod folders and,
  extract the previous release's ZIPs (for 0.5.7: the 0.5.6 release; the companion archives are the same). Rolling
  back to 0.5.4 brings back its flat 25 skill points per level; points already earned stay.

## Reporting bugs

Please open an issue on this repository's [issue tracker](../../issues) using the bug-report template. Include your
game version, the mod versions (Options → Mods, or `manifest.json`), which optional mods are enabled, the steps to
reproduce, and the relevant part of `Player.log` (Windows:
`%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud\Player.log`). Remove anything personal from the log first.

## Licences

Each mod folder carries its own `LICENSE.md`, which is authoritative for that folder:

- original code and data: **MIT**;
- original artwork: **CC0 1.0**;
- the two typefaces of the Xuanhuan Visual Overhaul (Ma Shan Zheng, ZCOOL XiaoWei) and the map glyph sheet rasterised
  from ZCOOL XiaoWei: **SIL Open Font License 1.1**.

See [LICENSE.md](LICENSE.md) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Caves of Qud and its art,
names and trademarks belong to their owners; no right to them is granted here.
