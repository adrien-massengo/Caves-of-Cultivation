# Third-party notices

## Included in this repository

### Ma Shan Zheng (typeface)

- File: `mods/QebXuanhuanVisual/Fonts/MaShanZheng-Regular.ttf` (unmodified).
- Copyright 2018 The Ma Shan Zheng Project Authors (<https://github.com/googlefonts/mashanzheng>).
- Licence: SIL Open Font License, Version 1.1 — full text in `mods/QebXuanhuanVisual/Fonts/MaShanZheng-OFL.txt`.
- Use: brush-style display titles of the Xuanhuan Visual Overhaul, built into a TextMeshPro font at run time.

### ZCOOL XiaoWei (typeface)

- File: `mods/QebXuanhuanVisual/Fonts/ZCOOLXiaoWei-Regular.ttf` (unmodified).
- Copyright 2018 The ZCOOL XiaoWei Project Authors (<https://github.com/googlefonts/zcool-xiaowei/>).
- Licence: SIL Open Font License, Version 1.1 — full text in `mods/QebXuanhuanVisual/Fonts/ZCOOLXiaoWei-OFL.txt`.
- Use: Chinese glyph fallback of the Xuanhuan Visual Overhaul, and the source of the map glyph sheet
  `mods/QebXuanhuanVisual/Textures/Text/` (256 images, one per code-page-437 glyph: letters, digits and punctuation
  rasterised from ZCOOL XiaoWei by the project's generator, box / block / symbol glyphs drawn by code). The glyph
  sheet is distributed under the SIL Open Font License 1.1, not under CC0.

Neither font declares a Reserved Font Name.

### Cinzel (typeface, used to draw the title art; not shipped)

- The lettering of the title image `mods/QudEvolutionBenchmark/Title/QebTitleCavesOfCultivation.png` was drawn with
  the Cinzel typeface: Copyright 2020 The Cinzel Project Authors (<https://github.com/NDISCOVER/Cinzel>), SIL Open
  Font License 1.1. The font file is a build input of the project's title-art generator and is **not** included in
  this repository or in any mod. The OFL does not restrict artwork made with the font; this note is a courtesy
  attribution. Everything else in the title art (ring, trigram bars, stars, gradients) is original procedural
  drawing.

## Required but not included

### Caves of Qud

The game by Freehold Games. Required to play. No game file (assemblies, executables, data, artwork, sounds, fonts)
is included or modified. Mod code refers to the game's public types by name and is compiled by the game's own mod
loader on the player's machine. Artwork in the mod folders is original; files of the Xuanhuan Visual Overhaul are
named after the game's texture keys so that they can replace those tiles at run time, but contain no pixels of the
game's artwork.

### Qud Shader Library

- By realmt. Steam Workshop item 3822020203: <https://steamcommunity.com/sharedfiles/filedetails/?id=3822020203>.
- Required at run time by `mods/QebCelestialFx` only (declared in its `manifest.json` as a dependency).
- It carries no licence statement, so **no file of it is included here** (no code, shader, shader include, bundle,
  texture or sound), and nothing in this repository grants rights to it. The project's shader sources (`fx/`) do not
  include or copy any of its files: their only include outside this repository is Unity's built-in `UnityCG.cginc`
  (supplied by the Unity Editor, not redistributed here), and they read the per-pass values the library sets
  (`_MainTex` and the like) by name, which is an interface, not copied code. Players install the library themselves from the Steam Workshop.

### Unity

The shader bundle `mods/QebCelestialFx/Bundles/windows/qebfx_windows` was compiled from the project's own shader
sources with the Unity Editor (version recorded in `fx/BUNDLE_PROVENANCE.json`). No Unity Editor file, library or
project cache is included. Rebuilding requires your own Unity installation (see `docs/BUILDING.md`).

### Python

`tools/*.py` need Python 3.8 or later and use only its standard library.

## Studied for behaviour only (not included, not required)

- **Bright Qud** by mverdide (Steam Workshop item 3825185564) and **Always Award XP** (Steam Workshop item
  1526211226). Caves of Cultivation 0.5.6 and 0.5.7 offer their own equivalents of some of their features (map
  indicators, Amber theme, explanations, key stats, an Always Award XP rule, item comparison, quest tracking). Those
  equivalents are original code and art written for this project after observing how the two mods behave in the game;
  **no code, text, image, font or other file of either mod is included or adapted**, and neither mod is a dependency.
  Caves of Cultivation only checks whether they are loaded (by mod ID) so that its matching features can step aside.
  Bright Qud's own licence terms apply to Bright Qud.

## Artwork of 0.6.0

The 0.6.0 art (the 958 Monster forms, their high-resolution twins and evolution animations, and the companion's
creature and NPC tiles and open-face equipment overlays) is original project work drawn by the project's own
procedural generators from geometric primitives and the project's palette. No pixel of the game's art, of another mod
(including Bright Qud's sprite sets) or of any other third-party image was copied, traced or used as input, and no
image-generation model or service was used. It is released under CC0 1.0 like the earlier artwork. The creature tile
*names* are the game's texture keys, which the art must use for the game to show it; they carry no artwork.

## Artwork of 0.6.1

The 0.6.1 art (609 item sprites with their high-resolution twins and animation frames, and 27 new equipment overlays)
is original project work in the same way: drawn by the project's procedural generators from geometric primitives and
the project's palette, deterministic and reproducible. Shapes of Chinese swords, polearms, armour, ritual jades,
talismans, crossbows and gourds were studied in public encyclopaedia and museum collection text for proportions only;
no image was downloaded or kept, and no pixel of the game's art, of another mod or of any other image was copied,
traced or used as input. No image-generation model or service was used. It is released under CC0 1.0. The item tile
*names* are the game's texture keys, which the art must use for the game to show it; they carry no artwork.

The Xuanhuan item and creature names and the rewritten item descriptions (`XuanhuanNames.xml`) are original text written
for this project and released under the repository's licence like the rest of the mod text. They are shown in place
of the game's own names only while the game runs; the game's text is not redistributed beyond the original names
needed to key the replacements.

## Screenshots

Screenshots show Caves of Qud (c) Freehold Games running with this mod.

- `docs/screenshots/title-screen.png`: the main menu with the mod's title art. The background painting, menu frame,
  buttons and version text are the game's; the "Caves of Cultivation" title is the mod's own artwork.
- `docs/screenshots/showcase-*.png` (1.0.0): a Monster evolving, the Evolution page, the Cultivation screen, a sect, a gate and a fight in the running game;
  the world, its creatures, fonts and frames are the game's, the tiles and texts of cultivation are the mod's.
- `docs/screenshots/evolution-page.png`: the mod's Evolution page over the game's character sheet frame and font.
- `docs/screenshots/cultivation-screen.png`, `cultivation-talent.png`, `cultivation-origins.png`, `cultivation-breakthrough.png` (0.9.0): the Human
  Cultivator's Cultivation screen, talent pop-up, origin page and a breakthrough, drawn with the game's own pop-up frames, fonts and
  character-creation screen; the mod's own tiles and text appear inside them. Cropped and scaled; no metadata.

They are included to illustrate the mod and grant no rights to the game's artwork, names or trademarks; they are not
covered by this repository's MIT or CC0 licences.

## Title art

`mods/QudEvolutionBenchmark/Title/QebTitleCavesOfCultivation.png` (also used as the banner of the README) is the
project's original artwork, CC0 1.0, drawn by the project's generator; its lettering uses Cinzel (see above). It
contains no pixel of the game's logo or menu art.
