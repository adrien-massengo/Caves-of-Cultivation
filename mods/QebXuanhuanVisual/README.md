# QEB Xuanhuan Visual Overhaul 0.8.1 (optional companion mod)


**0.8.1**: the 81 artifacts and talismans of Caves of Cultivation 1.2.0 are drawn when you wear them, with the sprites of their kind (sashes and talismans have none), and its 74 new goods have their 32x48 high-definition twins. No code changed.
**0.8.0**: visible equipment for the spiritual artifacts of Caves of Cultivation 0.9.5: 14 new overlays with 32x48 twins (swords, spears, shields, armour, robes and worn pieces), and player characters who are Human Cultivators are dressed as well: until now their own figures were taken for Monster forms and stayed bare. The people of the sects and the wandering cultivators keep their own look. Your own character is dressed when the option "Visible player equipment" is on (off by default). Nothing else changed from 0.7.1.
**0.7.1**: animated tiles and visible equipment keep working after the game reloads its configuration, and the interface artwork searches for new objects much less often on the map and rarely more than once in a frame, which reduces a regular small stutter. No new art.
**0.7.0**: adds the 32x48 high-definition twins of the 74 Cultivation Economy items (herbs, pills, medicines, treasures, equipment, jade slips) of Caves of Cultivation 0.7.0. Nothing else changed from 0.6.5.
**0.6.5**: adds original world-map artwork (87 terrain and landmark tiles with 32x48 twins) that is drawn only while the world map is shown, under its own texture keys, with the option "Xuanhuan world-map artwork" in Caves of Cultivation 0.6.5. Nothing else changed.
**0.6.2**: adds the 32x48 high-definition twins of the 287 Spiritual Hunting items of Caves of Cultivation 0.6.2. Nothing else changed from 0.6.1.5.
**0.6.1.5**, released with Caves of Cultivation 0.6.1.5: a compatibility release for Caves of Qud 2.0.213 (the 'diaspora'
Steam branch) with no new art. Figures and items defined by the Diaspora DLC are never dressed or overlaid, its art
folder is never replaced, and the Diaspora title logo and store card stay visible (the title overlay appears only over
the Modern logo). Tested on Caves of Qud 2.0.213.22 (Windows, Direct3D 11); on 2.0.211.58 it behaves exactly as 0.6.1.

**0.6.1**, released with Caves of Cultivation 0.6.1. Tested on Caves of Qud 2.0.211.58 (Windows, Direct3D 11).

Optional companion to the Caves of Cultivation gameplay mod. It replaces base-game tile art, connected walls, the map glyph sheet and
interface frames with original Xuanhuan artwork drawn procedurally, adds a high-resolution layer
for the map and for the tile icons of the interface, and two open-licence typefaces. It adds no blueprints, saves no state and changes no game rules:
removing it, or turning its options off, restores the base presentation.

New in 0.6.1 (Xuanhuan Arsenal):
- **New art for the items of the base game**: 609 item texture keys redrawn (16x24 tile and 32x48 twin each):
  straight jian and curved dao, axes, maces and hammers, polearms, bows and crossbows, firearms and energy weapons as
  fire-lances and hand-cannons, grenades as array-bombs, robes, lamellar and plate, hoods and helms, masks, boots,
  gloves, shields, jewellery, ammunition, tools, vessels, food, books and jade slips, devices, implants and curios,
  and generic art for unidentified artifacts that reveals nothing. Items keep the game's colours (material and rarity
  stay readable); the art shows in the inventory, equipment, trade, Look, pick-up lists and on the ground.
- **Item art switch**: "Xuanhuan item artwork" (gameplay options, World and Tile Presentation) turns this pack's item
  art off on the map and in menus while the other Xuanhuan tiles stay.
- **Visible equipment for everyone**: 42 overlay sprites in 39 classes (jian, dao, axes, maces, spears, staves,
  bows, crossbows, guns, shields, robes, lamellar, plate, cloaks, hoods, helms, masks, boots, gloves, bracers and
  more), drawn in 11 layers from back to front; the 200 humanoid Monster forms wear and wield them too, other forms show a small
  floating relic. New option "Player equipment" (default No) dresses your own character.

New in 0.6.0 (Xuanhuan Creature Overhaul):
- **New art for the people and creatures of the base game**: all 556 creature tile keys used by the game's 845
  creature definitions were redrawn (16x24 tile and 32x48 twin each). People differ by profession (merchant, farmer,
  guard, scholar, priest, artisan, hunter, alchemist and others: hats, props, cut and pack, not just robe colour) and
  keep the heads of their peoples; robots and machines keep their mechanical look; animals, reptiles, insects, birds,
  aquatic creatures, oozes, plants, undead and the unusual beings of Qud each have their own designs.
- **High-detail twins**: the 32x48 twins of creatures and of the gameplay mod's 958 Monster forms are now drawn at
  that size (a four-step tone ramp between the creature's two colours) instead of being smoothed enlargements.
- **Sharp sprites**: interface tile images (portraits, character sheet, menus) are enlarged in whole-pixel steps
  instead of being blurred, and map twins are point-sampled at full size or larger (they are still filtered while
  drawn smaller, where that looks better). Fonts, shaders and interface art are unchanged.
- **Creature art switch**: "Xuanhuan creature and NPC artwork" (gameplay options, World and Tile Presentation) turns
  this pack's creature and NPC art off while keeping its terrain, plants, items and walls. Monster forms keep theirs.
- **Visible NPC equipment**: hoods and helms are open-faced so they no longer hide faces, and overlays follow the
  figure's head and feet.

Since 0.5.6: a switch between the Xuanhuan tiles and the game's own tiles (no restart), subtle animated tiles and
visible equipment on human NPCs.

## Install, switch off, remove

Quit Qud. Extract `QebXuanhuanVisual-0.6.0.zip` so that its single root becomes
`YOUR-PROFILE/Mods/QebXuanhuanVisual/manifest.json`, beside (not inside) the gameplay mod's folder
`Mods/QudEvolutionBenchmark`. Start the game with the same `-savepath`, and enable the mod and C#
scripting mods in the native mod manager. Use a separate profile first.

- The companion has its own mod ID, `qeb.visual.xuanhuan`. The gameplay mod
  (`qeb.mod.evolutionbenchmark`) does not need it and works identically without it.
- It can also run without the gameplay mod: it then only re-skins the base game.
- To switch it off without removing it, untick its options (Options > Caves of Cultivation, section Existing Visual Settings, and
  "Xuanhuan replacement tiles" under World and Tile Presentation) or disable the
  mod in the mod manager. To remove it, quit Qud and delete only the `Mods/QebXuanhuanVisual`
  folder. Saves are not affected either way: the mod stores nothing in them.

## What is in the folder

| Path | Content | How it takes effect |
|---|---|---|
| `Textures/<Folder>/…png` | 16x24 three-value tiles at the base game's own texture keys | Loaded by the game's sprite index; no code needed |
| `Textures/QebHD/…png` | 32x48 twins of those tiles (and of the gameplay mod's form art); creature and form twins are drawn at 32x48 since 0.6.0 (tone ramp, binary alpha) | `Code/QxvHiRes.cs` swaps them into map cells when a cell is at least 1.3x its 16x24 size; `Code/QxvUiTiles.cs` gives them to the tile icons of the interface |
| `Textures/QebKit/Walls*/…png` | One five-tile kit per connected wall or liquid family (80x24 and 160x48) | `Code/QxvHiRes.cs` assembles the neighbour variants of each family on demand |
| `UiTheme/Sprites/*.png`, `UiTheme/theme.txt` | Interface frames, borders, icons, main-menu backdrop; tint palette; display-font rules | `Code/QxvUiTheme.cs` writes the pixels into the game's own UI sprites and restores them when switched off |
| `Fonts/*.ttf` (+ licence texts) | Ma Shan Zheng (brush titles), ZCOOL XiaoWei (Chinese glyph fallback), both SIL OFL 1.1 | `Code/QxvUiTheme.cs` builds TextMeshPro fonts at run time |
| `Options.xml` | Five checkboxes under Caves of Cultivation, section Existing Visual Settings, all default Yes | See below |
| `Textures/QebAnim/…png`, `Textures/QebHD/QebAnim/…png`, `Textures/QebAnim/anim_index.txt` | 366 animation frames (and HD twins) for 189 tiles, derived only from this pack's own tiles | `Code/QxvAnimate.cs` (option "Animated tiles") |
| `Textures/QebGear/…png`, `Textures/QebHD/QebGear/…png`, `Textures/QebGear/gear_index.txt` | 42 original equipment overlays (39 classes, 0.6.1) and the index of item blueprint classes and Monster form body plans | `Code/QxvGear.cs`, `Code/QxvGearData.cs` (options "NPC equipment", "Player equipment") |
| `Textures/Text/<n>.png` | 256-glyph sheet for the map console (code page 437): letters rasterised from ZCOOL XiaoWei (OFL 1.1), box and symbol glyphs drawn by code | Loaded by the game's sprite index |
| `Code/*.cs` | Six components, no Harmony, no patches, no saved data | Compiled by the game's mod loader |

## Options (Options > Caves of Cultivation)

Existing Visual Settings:
- High-resolution tiles (map and interface icons); smooth high-resolution tiles.
- Overhauled walls (the run-time wall composer).
- Themed interface frames; brush titles and Chinese glyph support.

World and Tile Presentation (declared by the gameplay mod; without it the companion uses the defaults):
- Xuanhuan replacement tiles (default Yes): No shows the game's own tile art on the map and, since 0.6.0, in menus, without a restart.
- Xuanhuan creature and NPC artwork (0.6.0, default Yes): No shows the game's own creature art while the other
  Xuanhuan tiles stay.
- Xuanhuan item artwork (0.6.1, default Yes): No shows the game's own item art on the map and in menus while the
  other Xuanhuan tiles stay.
- Animated tiles (default No): subtle frames on plants, water, flames, glows, crystals and machines in visible, lit
  cells. Off whenever reduced motion or either of the game's animation-reduction options is on.
- Visible NPC equipment (default No): worn armour and held weapons drawn over human and humanoid NPCs and humanoid
  Monster forms in visible, lit cells (other forms: a floating relic).
- Player equipment (0.6.1, default No): the same for your own character.

Every option can be changed during play; the native art comes back immediately.

## Status of the 0.5.0 content (2026-12-03)

| Part | State | Evidence |
|---|---|---|
| Creatures 594, items 611, furniture 405 tiles with HD twins | Built, all automatic checks pass | STATIC; creature art with HD seen in game at 2560x1440 and 1920x1080 (NATIVE) |
| World map 249, icons 403, misc 309, terrain 249, puddles 4, liquid edge pieces 16 | Built, all automatic checks pass | STATIC; world map, ability icons and terrain seen in game (NATIVE, `ui_tour`) |
| Map glyph sheet: 256 code-page-437 glyphs | Built, 256/256 pass | STATIC; installed in the NATIVE tour runs without errors, cells not yet examined one by one |
| Connected walls and liquids: 89 families as kits (73 walls, 16 liquids) | Built, 89/89 pass | NATIVE: composed in game in HD and 16x24, option off restores native walls |
| Fences, pipes, wires, tents: 443 connected pieces in 13 families | Built, 443/443 pass | STATIC |
| Template tiles (Moon Stair and mountain world-map pieces, brick trail floor): 20 | Built, 20/20 pass | STATIC |
| Coverage of the base game's tile keys | 2,846 of 2,849 single keys (3 have no base asset), 117 of 117 variant families | STATIC (`post_benchmark/v050/transcendent_overhaul/visual/coverage_report.md`) |
| HD twins of the gameplay mod's 2,672 form and spawn sprites | Redrawn at 32x48 in 0.6.0 for the 2,648 form frames (the 24 spawn icons keep their 0.5.0 twins) | STATIC; NATIVE in the 0.6.0 acceptance |
| Interface theme: 117 sprites (8 of them the ending emblems, `scripts/v050/visual/ui_emblems.py`), palette, fonts | Built | NATIVE: the screens from the main menu to the world map, trade, container, save list, death popup and game summary with its seven ending marks (`post_benchmark/v050/transcendent_overhaul/visual/UI_SCREEN_MATRIX.md`); checked at 1920x1080, 1280x720 and 800x600; endings other than death were shown through a test verb only, the file browser is not yet opened |
| High-resolution tile icons in the interface | Built | NATIVE: inventory list, category filters and ability bar; option off restores the 16x24 icons |

## Known limits

- With scripting mods disabled only the plain 16x24 tiles apply: no HD layer, no composed walls
  (connected walls then show the native art except for the isolated wall piece), no interface theme.
- The wall composer acts on the map view only. Interface icons get the 32x48 twin when the icon is
  drawn by the game's standard tile image; any other consumer uses the 16x24 file at that key.
- The interface icons rely on reading one private field of the game (`SpriteManager.SpriteMap`,
  read only). If a game update renames it, the icons fall back to 16x24 and one warning is logged.
- Interface sprites the game keeps in packed atlases, the title logo and the edition badge are left
  as they are. Legacy (non-TextMeshPro) labels keep the game's face except the main-menu entries,
  which get the brush face through an overlay label.
- Body text keeps the game's own typeface; only large titles use the brush face.
- The glyph sheet has no high-resolution twin.
- Item art: five item keys that the game also uses for world objects (`sw_ammo`, `sw_mannequin`, `sw_orrery`,
  `sw_mushroom`, `sw_scanningmodule`) keep their 0.5.0 art; corpses and items drawn with creature, terrain or furniture
  keys keep that art. The item switch covers the `Items/` keys only.
- Equipment overlays are drawn on the map only (not on conversation portraits) and only in visible, lit cells.

## How the tile keys work

`Kobold.SpriteManager` indexes every `.png` below a `textures` path segment of an active mod by
its normalised key: lower-case, `_` and `\` become `/`, cut at the first `.`; the last active mod
wins (`Kobold/SpriteManager.cs`, VERIFIED_LOCAL, game 2.0.211.57). File naming:
`Textures/<Folder>/<rest of key with / replaced by _>.png`, e.g. key `creatures/sw/snapjaw` is
`Textures/Creatures/sw_snapjaw.png`. Tiles use exactly three values (transparent, black =
foreground, white = detail); the game tints them with each blueprint's own colours, which this
pack does not change. `LoadAfter: ["qebmodevolutionbenchmark"]` is a soft ordering hint, not a
dependency.

## Do not edit generated files by hand

(The scripts and reports named in this section and in the status table belong to the development
tree; they are not part of this package.)

Everything under `Textures/` and `UiTheme/` is generated by scripts in `scripts/v050/visual/` (and, for 0.5.6,
`scripts/v056/art/anim_frames.py` and `gear_art.py`)
(`build_visual.py` with the `cat_*.py` recipes, `wall_kit.py`, `fence_kit.py`, `liquid_singles.py`,
`template_singles.py`, `glyph_sheet.py`, `hd_upscale.py`, `ui_menu.py`, `ui_chrome.py`, `ui_theme_cfg.py`); each has a `--check` mode that fails on any drift. Provenance
per file is recorded under `post_benchmark/v050/transcendent_overhaul/visual/`.

No base-game pixels were read or copied into any shipped file.

## Licences

Code and data: MIT. Original artwork: CC0 1.0. Fonts: SIL Open Font License 1.1, unmodified
(`Fonts/MaShanZheng-OFL.txt`, `Fonts/ZCOOLXiaoWei-OFL.txt`). The map glyph sheet (`Textures/Text/`)
is rasterised from ZCOOL XiaoWei and is distributed under the OFL 1.1 as well, not under CC0.
Full texts: `LICENSE.md`.
