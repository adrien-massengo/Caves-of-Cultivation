# Caves of Cultivation

A fan-made cultivation and monster-evolution overhaul for Caves of Qud, featuring branching transformations,
supernatural abilities, Dao Domains and elemental shader animations.

> **Unofficial fan mod.** Caves of Cultivation is not made, endorsed or supported by Freehold Games or the game's
> publisher. It is not a Freehold Games product. You need your own copy of **Caves of Qud** to use it. No file of the game is
> included in this repository.

<p align="center"><img src="mods/QudEvolutionBenchmark/Title/QebTitleCavesOfCultivation.png" alt="Caves of Cultivation title art" width="720"></p>

> **Status: release 0.8.2.** It passed automated engine checks and scripted in-game checks on Windows.
> Back up your saves before installing.
>
> **0.8.2 is a compatibility release** for the Diaspora feature patch of 17 December 2026 (Caves of Qud 2.0.213.26, playable spiders). It changes no content; saves load unchanged.
>
> **0.8.1 is a corrective release for 0.8.0**: sect patrols now really appear on the surface inside their territory, sect people can no longer be drawn as random strangers by the game's own encounter generators, and the remaining 0.8.0 checks (the Azure Sword Tomb and the Nine Springs Hollow entered and left through their gates, a save made inside a realm and loaded again after a full restart, regional influence, a profitable sect trade, the legendary windup, the option switched off and on, a Diaspora-off run) were completed on the real game. Nothing new was added. See the [CHANGELOG](CHANGELOG.md).
>
> **0.8.0 added Cultivation Sects**: seven houses (three orthodox, two demonic, two independent) keep walled compounds in the wilderness. Discover one, join it by passing its entrance trial (or stay independent forever), take assignments, earn merit and rank, use its hall, infirmary and tutelage, and enter the hidden realms the houses guard through golden gates, where guardians, caches and rare relics wait and the way back always stays open. The new option *Cultivation sects* is on by default. Sects add places, people and optional services only; no mutation, ability or evolution rule changes. See the [sect guide](docs/SECTS.md) and the [known limitations](docs/KNOWN_LIMITATIONS.md) (no human play-test; some parts compiled and reviewed but not yet seen in play).
>
> **0.7.1 turns crafting into a trade** (Cultivation Professions and Economic Rebalancing): products are now worth more than their materials, refined equipment resells for more, and apothecaries and tinkers stock a little more of the basic ingredients, so alchemists, artifact makers, refiners and independent artisans can earn. Prices still follow the game's own trade formula, so a low-Ego character earns little by trading alone; all safety rules and the exploit protections of 0.7.0 are unchanged. Two small 0.7.0 bugs are fixed. See the [CHANGELOG](CHANGELOG.md).
>
> **0.7.0 added the Cultivation Economy**: the materials you hunt now have uses. Learn formulae from jade slips and, with the new **Alt+A** menu, refine cultivation pills and spiritual medicine, forge talismans and seals, and refine the armour, weapons and treasures you own (74 new items with original art, 26 new herbs, minerals and fungi, merchants that stock the low and middle grades). Boons are temporary, every operation is confirmed and all-or-nothing, nothing grants mutations, skills or permanent statistics (see [docs/CULTIVATION_ECONOMY.md](docs/CULTIVATION_ECONOMY.md)). Option *Cultivation economy*, default on. Balance is provisional: nobody has play-tested it by hand.
>
> **0.6.5 gave the world a Xuanhuan identity**: new original world-map art for terrain, ruins, landmarks and historic sites (Xuanhuan Visual Overhaul 0.7.0), Xuanhuan names and rewritten descriptions for the regions and
> landmarks you Look at (the original name always stays in the text), three separate options, and nothing in world generation, quests or saves changed (see [docs/GLOSSARY_PLACES.md](docs/GLOSSARY_PLACES.md)).
>
> **0.6.4 adds Cultivation Societies**: the twelve wild factions can be discovered and appear in the reputation screen, speak, offer the water ritual (sentient ones) and move with your kills,
> your Holy or Demonic form and your stance (see [docs/FACTIONS.md](docs/FACTIONS.md)). Option *Cultivation societies*, default on.
>
> **0.6.3.1 was a combat safety and reliability fix of 0.6.3**: a visual-effect failure can no longer make a creature that already cast a technique take a second action, and wild
> cultivation creatures only harm creatures that are hostile to them (never neutral or allied ones, bystanders included). It adds no content.
>
> **0.6.3 added Cultivation Combat AI**: wild cultivation Monsters now fight with their lineage techniques, Dao Domains
> and telegraphed ultimates (see [docs/CULTIVATION_COMBAT.md](docs/CULTIVATION_COMBAT.md)). 0.6.2 added Spiritual
> Hunting (remains, cores and materials; [docs/SPIRITUAL_HUNTING.md](docs/SPIRITUAL_HUNTING.md)). Since 0.6.1.5 Caves of Cultivation runs
> on Caves of Qud 2.0.213 (the opt-in `diaspora` Steam branch), with or without the **Diaspora** DLC; the default
> 2.0.211 branch is only statically checked, not run in game (see [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md)).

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
- **Permanent attribute gains.** Every evolution raises the destination form's main attribute by at least +2 and
  each of the other five attributes by at least +1: 7 points per evolution with the default table. The gains go to base values, survive the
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
  tile layer, a themed interface, original item art (0.6.1), and (optional) animated tiles and visible equipment on
  NPCs, humanoid Monster forms and your own character.
- **Presentation and information options** (since 0.5.6, all optional): coloured ground, clearer remembered areas,
  drawn flames on burning things, speech bubbles, health bars, red and green rings, an Amber interface theme, ability,
  mutation and skill explanations, key stats on Look, an optional Always Award XP rule, and an "Integrated Xuanhuan
  Experience" preset. They are under Options → Caves of Cultivation; no other mod is needed.
- **Equipment comparison and quest helper** (since 0.5.7, each optional): short comparison tags such as
  `[AV +2 DV -1]` in the inventory, pick-up and trade lists, with a fuller comparison when you look at an item; and a
  small tracker panel for up to 3 quests and their objectives (Ctrl+O to choose quests, Ctrl+I to switch views).
- **Living cultivation world** (new in 0.6.0, optional, on by default): the Monsters and their evolved forms also
  live in the world as wild creatures, generated by the game's own area builder in wilderness, caves, ruins and
  late-game regions, by habitat (water spirits by rivers, fire spirits in deserts, the restless dead in ruins, ...).
  Almost all are unevolved; evolved and Holy or Demonic forms are rarer and appear only in more dangerous regions;
  settlements get none. They belong to twelve hidden factions with their own rivalries. Options → Caves of Cultivation
  → Living Cultivation World: on/off and Rare / Standard / Abundant. See [docs/WORLD_SPAWNING.md](docs/WORLD_SPAWNING.md)
  and [docs/FACTIONS.md](docs/FACTIONS.md).
- **New creature art** (0.6.0): all 958 forms redrawn with lineage anatomy, stage progression and
  Holy / Demonic variants, evolution animations regenerated, and, in the Xuanhuan companion, new art for the people and
  creatures of the base game. Sprites are now sharp in character creation, menus and portraits, and the species list
  of character creation shows each species in its own colours.
- **Cultivation combat AI** (new in 0.6.3, optional, on by default): wild Monsters choose and cast their own lineage
  techniques, Domains (stage 3+) and telegraphed ultimates (stage 5) through the game's turn-based AI, harming
  only creatures hostile to them (never neutrals or their own party by accident). Option *Cultivation combat AI*. See
  [docs/CULTIVATION_COMBAT.md](docs/CULTIVATION_COMBAT.md).
- **Spiritual hunting** (new in 0.6.2, optional, on by default): wild Monsters leave spiritual remains (butchered with
  the game's own Butchery skill) and, by lineage, stage and affinity, beast cores, signature materials, affinity
  essences and Holy or Demonic residues, with original art. They stack, can be traded and, for now, are collected only:
  nothing consumes them yet. Option *Spiritual hunting rewards*. See [docs/SPIRITUAL_HUNTING.md](docs/SPIRITUAL_HUNTING.md).
- **Xuanhuan arsenal and world identity** (new in 0.6.1, optional, on by default): the items of the base game get
  cultivation-world names and descriptions and its creatures thematic names, shown only (saves keep the original
  names); with the Xuanhuan companion, original art for the items and visible equipment on NPCs, humanoid Monster forms
  and (option *Player equipment*) your own character. Glossaries: [items](docs/GLOSSARY_ITEMS.md),
  [creatures](docs/GLOSSARY_CREATURES.md).
- **Title screen**: original Caves of Cultivation title art on the main menu; the option "Title screen art" (Options →
  Caves of Cultivation, section Existing Visual Settings) turns it off and brings back the original title at once.

A longer introduction is in [docs/GAMEPLAY_GUIDE.md](docs/GAMEPLAY_GUIDE.md).

## Screenshots

| Main menu with the title art | Evolution page (level requirement and permanent attribute gains) |
|---|---|
| ![Main menu with the Caves of Cultivation title](docs/screenshots/title-screen.png) | ![Evolution page of a Lesser Fire Elemental at level 5](docs/screenshots/evolution-page.png) |

| World map with the 0.6.5 art (1920x1080, in game) | Look at Joppa: Xuanhuan title and description (1280x720) |
|---|---|
| ![World map with the Xuanhuan art](docs/screenshots/world-map.png) | ![Look screen for Joppa (Salt-Farm Hamlet)](docs/screenshots/look-joppa.png) |

Screenshots show Caves of Qud (c) Freehold Games running with this mod (see
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md#screenshots)).

## Development Roadmap

Caves of Cultivation is being developed into a comprehensive Xuanhuan cultivation experience. Released
so far: 0.6.2 Spiritual Hunting, 0.6.3 Cultivation Combat AI and its corrective release 0.6.3.1, 0.6.4 Cultivation Societies, 0.6.5 Xuanhuan World Identity, 0.7.0 Cultivation Economy, its intermediate release 0.7.1 Cultivation Professions, and 0.8.0 Cultivation Sects, the last milestone of this roadmap (0.6.1.5 and 0.6.1.6 were compatibility
releases for the game's Diaspora update and did not change this plan):

| Version | Release | Principal planned features | Status |
|---|---|---|---|
| 0.6.2 | Spiritual Hunting | remains, beast cores and lineage materials from wild cultivation monsters; richer rewards from more evolved prey | **Released** |
| 0.6.3 | Cultivation Combat AI | wild monsters use lineage techniques, elemental abilities, Dao Domains and ultimates, with Celestial Effects animations | **Released** |
| 0.6.3.1 | Combat Safety and Reliability | corrective release: combat actions stay committed when only a visual fails; fixed hostile-only targeting for wild casters | **Released** |
| 0.6.4 | Cultivation Societies | discoverable cultivation factions in the reputation screen, dialogue, water rituals, reputation, Holy and Demonic relations, sect data groundwork | **Released** |
| 0.6.5 | Xuanhuan World Identity | Xuanhuan names for regions and settlements, new world-map art and descriptions, with an option to keep the original | **Released** |
| 0.7.0 | Cultivation Economy | spiritual herbs, alchemy and pill refinement, elixirs, treasures, artifact refinement and trade | **Released** |
| 0.7.1 | Cultivation Professions and Economic Rebalancing | profitable alchemy, artifact making and refinement within the native trade rules (intermediate release) | **Released** |
| 0.8.0 | Cultivation Sects | orthodox, demonic and independent sects with territories, ranks and services; hidden realms and legendary encounters | **Released** |
| 0.8.1 | Final Integration and Reliability | corrective release: surface patrols, sect people excluded from random encounters, remaining native verification (no new features) | **Released** (intermediate release) |
| 0.8.2 | Latest Game Update Compatibility | compatibility with Caves of Qud 2.0.213.26 (no new features) | **Released** (intermediate release) |

The full feature checklist of each milestone is in [ROADMAP.md](ROADMAP.md).

> The roadmap describes planned development. Individual features may change while they are implemented, and no
> release dates are promised. Released versions are on the
> [Releases page](../../releases).

## What is in this repository

| Folder | Mod (install folder name) | Required? |
|---|---|---|
| `mods/QudEvolutionBenchmark/` | the gameplay mod, version 0.8.2 (mod ID `qeb.mod.evolutionbenchmark`) | **yes** |
| `mods/QebCelestialFx/` | Celestial Effects, the elemental shader animations, version 0.5.4.1 (`qeb.fx.celestial`) | optional; needs Qud Shader Library |
| `mods/QebXuanhuanVisual/` | Xuanhuan Visual Overhaul, version 0.7.0 (`qeb.visual.xuanhuan`) | optional |
| `fx/` | shader sources of the effects mod and the Unity editor script that builds its shader bundle | for building only |
| `tools/` | `validate_mods.py` (static checks) and `build_release.py` (builds the install ZIPs) | for building only |
| `docs/` | gameplay guide, world spawning, factions, options, building notes, known limitations | |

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

- Tested with **Caves of Qud 2.0.213.26** (game version 1.2, the opt-in `diaspora` Steam branch) on **Windows
  10**, with the game's **Direct3D 11** renderer, with the Diaspora DLC enabled and disabled. On the default branch
  (game version 1.0, 2.0.211.58) the mods run the 0.6.1 rules for everything game-specific; the code was reviewed
  against that build's decompiled sources, but **0.6.1.6, 0.6.2, 0.6.3, 0.6.3.1, 0.6.4 and 0.6.5 were not compiled or run there** (on that branch the 0.6.3 combat AI and the 0.6.4 societies are compiled out and wild creatures behave as in 0.6.2).
  Other game versions, macOS and Linux are untested; the shader animations are Windows-only. Details:
  [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md).
- **Diaspora DLC**: optional, never required. Its creatures, items, genotypes, regions and art stay as the DLC made
  them (no cultivation names or art, no Monster rules, no wild cultivation monsters added to its areas).
- C# scripting mods must be allowed. Without C#, nothing of the gameplay mod works.
- The Monster genotype is the mod's own; Mutated Human and True Kin are unchanged. Other mods that change
  genotypes, mutations, the character sheet or the main menu may conflict.
- On the first launch after installing the shader animations, the first uses of some effects can stall the game
  for up to about a second while the graphics driver compiles shaders; later launches are smooth.
- **Wild cultivation monsters** appear only in areas generated after the mod is installed (or after the option is
  turned on); areas you have already visited are never changed. Turning the option off stops new ones but does not
  remove existing ones. They are ordinary creatures for now: they do not evolve and use none of the player's cultivation
  systems.
- **Title screen**: the title's placement is measured for the logo of Caves of Qud 2.0.211.58; a game update that
  changes the main-menu logo can shift it (the option still restores the original). On 2.0.213 the title is drawn
  only over the game's Modern logo; the Diaspora logo and store card are never covered.
- **Pre-Diaspora saves on 2.0.213**: the game's own save upgrade loses the data of every mutation in the save (it also
  hits native mutations), including a Monster's organs, so such a Monster cannot evolve. Keep those saves on the
  default branch or start a new character on 2.0.213. See [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md#saves).

Full list: [docs/KNOWN_LIMITATIONS.md](docs/KNOWN_LIMITATIONS.md).

## Existing saves

- Internal IDs are unchanged, so characters made with earlier versions of the gameplay mod load as before, with the
  attributes, skill points and skills they had. The Intelligence-based skill points apply from the next level-up and
  the attribute rule of 0.5.4 from the next evolution; no saved field was added.
- **0.6.1.5 / 0.6.1.6**: nothing is added to saves. Saves of 0.6.1 load on the default branch. On 2.0.213, start new Monster
  characters (see the pre-Diaspora note above).
- **0.6.1**: nothing is added to saves; item and creature names are only shown, so a save keeps its original names
  and loads without 0.6.1.
- **0.6.0**: existing saves load; areas generated from then on can hold wild cultivation monsters, and the twelve
  new factions are added to the save with their starting reputation when it is loaded. **A save that contains wild
  cultivation monsters needs the gameplay mod**, like a Monster save.
- The title screen, the 0.5.6 presentation and information options, equipment comparison, Celestial Effects and
  Xuanhuan Visual Overhaul store nothing in saves. The quest helper keeps only the list of quests you track (and its
  view), as a small text value in the game's own state; a save without the mod simply ignores it.

## Updating, uninstalling and rolling back

- **Update:** quit the game, back up your saves, delete the old mod folder(s), extract the new ZIP(s). Read the
  [CHANGELOG](CHANGELOG.md) first.
- **Uninstall:** quit the game and delete `Mods/QudEvolutionBenchmark` (and the optional folders). The two optional
  mods store nothing in saves and can be removed at any time. **Monster characters, and since 0.6.0 any save that
  contains wild cultivation monsters, need the gameplay mod**: do not load such a save without it.
- **Roll back:** quit, restore the save backup you made before installing or updating, delete the mod folders and
  extract the previous release's ZIPs (for 0.6.1.6: the 0.6.1.5 gameplay ZIP on 2.0.213 only — on the default branch
  0.6.1.5 does not compile, use the 0.6.1 ZIPs; for 0.6.1.5: the 0.6.1 gameplay and Xuanhuan ZIPs and Celestial Effects
  0.5.4 — on the default branch only, because 0.6.1 does not run on 2.0.213; for 0.6.1: the 0.6.0 gameplay and Xuanhuan ZIPs; for 0.6.0: the 0.5.7
  gameplay ZIP and the Xuanhuan 0.5.6 ZIP; Celestial Effects is unchanged). A save made with 0.6.0 that already holds wild cultivation monsters should not be loaded under
  0.5.7: restore the save backup instead. Rolling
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
