# Installing Caves of Cultivation

Caves of Cultivation is an unofficial fan mod. You need your own copy of Caves of Qud (tested build
**2.0.213.26** on the opt-in `diaspora` Steam branch, with or without the Diaspora DLC; the default
branch 2.0.211 is not supported: 0.9.0 to 0.9.3 do not compile there, and later versions have not been tried on that build; Windows). Nothing here replaces or patches a game file.

## 1. Before you start

- Quit Caves of Qud.
- **Back up your saves.** On Windows the game's user folder is
  `%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud\` (saves, `Mods`, `Player.log`). Copy the whole folder
  somewhere safe. If you want to try the mod without touching your main saves, start the game with its own folder:
  `CoQ.exe -savepath "<a new empty folder>"`; everything (mods, saves, options) then lives in that folder.

## 2. Get the mod folders

Either download the release ZIPs (Releases page of this repository), or build them yourself:

```
python tools/validate_mods.py      # optional static check, no game needed
python tools/build_release.py      # writes dist/<Folder>-<Version>.zip and dist/SHA256SUMS.txt
```

| Release ZIP | Folder inside | Mod |
|---|---|---|
| `CavesOfCultivation-<version>.zip` | `QudEvolutionBenchmark/` | gameplay mod (required) |
| `QebCelestialFx-<version>.zip` | `QebCelestialFx/` | elemental shader animations (optional) |
| `QebXuanhuanVisual-<version>.zip` | `QebXuanhuanVisual/` | Xuanhuan visual overhaul (optional) |

For 0.9.7: `CavesOfCultivation-0.9.7.zip`, `QebXuanhuanVisual-0.8.0.zip` and `QebCelestialFx-0.5.4.2.zip`.
The two companion archives are byte for byte the ones published with 0.9.5, 0.9.6 and 0.9.6.1 (same SHA-256).

Each ZIP holds exactly one folder. Check the SHA-256 of a downloaded ZIP against `SHA256SUMS.txt` if you like
(PowerShell: `Get-FileHash <file> -Algorithm SHA256`).

## 3. Put them in the Mods folder

Extract each ZIP into the `Mods` folder of your game user folder (or of your `-savepath` folder), so that you get:

```
Mods/
  QudEvolutionBenchmark/manifest.json     gameplay mod (required)
  QebCelestialFx/manifest.json            elemental shader animations (optional)
  QebXuanhuanVisual/manifest.json         Xuanhuan visual overhaul (optional)
```

Do not add an extra wrapper folder, and install only one copy of each mod. The folder names are the project's
internal names; keep them as they are.

## 4. Optional: Qud Shader Library (for the shader animations)

`QebCelestialFx` draws its effects through **Qud Shader Library** by realmt, a separate Steam Workshop mod
(<https://steamcommunity.com/sharedfiles/filedetails/?id=3822020203>). It is not part of this project and is not
included here; it carries no licence statement, so we link to it instead of copying it. Subscribe to it on the
Steam Workshop; the game then finds it automatically. Tested with library version 1.2.0.

`QebCelestialFx` declares both Qud Shader Library and the gameplay mod as dependencies. If either is missing or
disabled, the game skips `QebCelestialFx` only, and the gameplay mod falls back to its own tile effects.

## 5. Enable the mods

1. Start Caves of Qud.
2. **Options → Mods**: tick **Enable mods** and **Allow scripting mods** (the game warns that scripting mods may
   contain code; all three mods of this project are C# mods that the game compiles at start-up). Restart if asked.
3. Open the **Mods** list from the main menu and enable *Caves of Cultivation* (the gameplay mod, version 0.9.7), and
   if you want them *QEB Celestial Effects* (0.5.4.2), *Qud Shader Library* and *QEB Xuanhuan Visual Overhaul* (0.8.0).
4. Restart the game. If a mod shows a compile error, see "Troubleshooting".
5. **New Game → Monster**, then choose a species.

## 6. Options

- Caves of Cultivation (since 0.5.6; it was *Evolution Benchmark*): Options → *Caves of Cultivation* (preset button
  *Integrated Xuanhuan Experience* and a compatibility status button), then its sections, each under an `=== … ===` heading:
  - *Progression*: Always Award XP (off), techniques spend Auspice, Portent and other reserves (on).
  - *World and Tile Presentation*: Xuanhuan replacement tiles (on), Xuanhuan creature and NPC artwork (on, new in
    0.6.0; needs the Xuanhuan companion), coloured ground, clearer remembered areas, animated
    tiles, drawn flames on burning things, visible NPC equipment (all off).
  - *Living Cultivation World* (new in 0.6.0): Cultivation monsters in the world (on), Cultivation monster frequency
    (Rare / Standard / Abundant, default Standard). See [docs/WORLD_SPAWNING.md](docs/WORLD_SPAWNING.md).
  - *Creature Indicators*: speech bubbles, health bars, red and green rings (all off).
  - *Interface and Information*: interface theme (Game default / Amber), ability explanations (on), mutation and skill
    explanations when looking (on), key stats on Look/hover (With scanning / Always / Off), and since 0.5.7
    *Equipment comparison* (on) and *Quest helper* (on). Quest helper keys: Ctrl+O opens the tracker list (gamepad
    LT + left stick press), Ctrl+I switches compact / all objectives, and on the Quests page Ctrl+O (gamepad right stick
    press) tracks the highlighted quest.
  - *Existing Visual Settings*: title screen art (on) and the Xuanhuan Visual Overhaul's five checkboxes
    (high-resolution tiles, smooth tiles, overhauled walls, themed interface frames, brush titles).
  - Options → Accessibility: *Caves of Cultivation: reduced motion for evolution sequences and map animations* (off).
- Celestial Effects: Options → *QEB Celestial Effects* (master switch, mode Full / Reduced motion / Off, intensity,
  quality, flash limiter (on by default), one switch per effect group).
- Bright Qud and Always Award XP are not needed for any of these features (including, since 0.5.7, item comparison
  and quest tracking). Bright Qud's own replacement sprite sets
  and its other interface tweaks are not reproduced. If you keep either enabled, the matching Caves of Cultivation
  feature steps aside so nothing is drawn or awarded twice. While Bright Qud is enabled, the animated tiles do not
  show.

## 7. Updating

Quit the game, back up your saves, delete the old `Mods/QudEvolutionBenchmark` folder (and the optional folders
you update), and extract the new ZIPs. Never merge old and new files. Read the [CHANGELOG](CHANGELOG.md) for save
notes before loading an existing Monster character.

Updating to 0.9.7: replace `Mods/QudEvolutionBenchmark` with the 0.9.7 folder (the companions 0.8.0 and 0.5.4.2 are unchanged). Saves of
0.9.6.1 and older load unchanged. To go back, restore the older folder and the backup of your saves from before the update.

Updating to 0.9.6.1: replace `Mods/QudEvolutionBenchmark` with the 0.9.6.1 folder (the companions 0.8.0 and 0.5.4.2 are unchanged). Saves of
0.9.6 and older load unchanged. To go back to 0.9.5 or older, restore the older folder and the backup of your saves; a save written by 0.9.6 or
0.9.6.1 is not meant to be opened with 0.9.5.

Updating to 0.9.5: replace `Mods/QudEvolutionBenchmark` with the 0.9.5 folder and, if you use it, `Mods/QebXuanhuanVisual` with the 0.8.0 folder
(`Mods/QebCelestialFx` 0.5.4.2 is unchanged). Saves of 0.9.4 and older load unchanged. To go back, restore the older folders and the backup of your
saves; a save written by 0.9.5 is not meant to be opened with 0.9.4.

Updating to 0.9.4: replace `Mods/QudEvolutionBenchmark` with the 0.9.4 folder (the companions 0.7.1 and 0.5.4.2 are unchanged). Saves of
0.9.3.2 and older load unchanged. To go back, restore the older folder and the backup of your saves; a save written by 0.9.4 is not meant
to be opened with 0.9.3.2.

Updating to 0.9.3.2: replace `Mods/QudEvolutionBenchmark` with the 0.9.3.2 folder and, if you use them, `Mods/QebXuanhuanVisual`
with the 0.7.1 folder and `Mods/QebCelestialFx` with the 0.5.4.2 folder. Saves of 0.9.3.1 and older load unchanged. To go
back, restore the older folders and the backup of your saves (opening a 0.9.3.2 save with 0.9.3.1 is not tested).

Updating to 0.9.3.1: replace `Mods/QudEvolutionBenchmark` with the 0.9.3.1 folder (the companions are unchanged). Saves of
0.9.3 and older load unchanged. To go back, restore the 0.9.3 folder and the backup of your saves (opening a
0.9.3.1 save with 0.9.3 is not tested).

Updating to 0.9.3: replace `Mods/QudEvolutionBenchmark` with the 0.9.3 folder (the companions are unchanged). Saves load unchanged; cultivators appear in areas you have not visited yet. To go back, restore the 0.9.2 folder from the Releases page together with a save backup made before updating.

Updating to 0.9.0: replace `Mods/QudEvolutionBenchmark` with the 0.9.0 folder (the companions are unchanged). Saves load unchanged and existing characters are not converted; the Human Cultivator is a new genotype for new characters. To go back, restore the 0.8.2 folder from the Releases page after backing up saves; a Human Cultivator save needs the gameplay mod.

Updating to 0.8.2: replace `Mods/QudEvolutionBenchmark` with the 0.8.2 folder (the companions are unchanged). Saves load unchanged. To go back, restore the 0.8.1 folder from the Releases page, outside a hidden realm and after backing up saves.

Updating to 0.8.1: replace `Mods/QudEvolutionBenchmark` with the 0.8.1 folder (the companions are unchanged). Saves load unchanged. To go back, restore the 0.8.0 folder from the Releases page, outside a hidden realm and after backing up saves.

Updating to 0.8.0: replace `Mods/QudEvolutionBenchmark` with the 0.8.0 folder; the companions (Xuanhuan Visual 0.7.0, Celestial Effects 0.5.4.1) are unchanged, and the 63 new sect tiles are in the gameplay mod. Saves load unchanged: the seven sect seats are registered on load and built only when you first walk into their zone; nothing is granted. The option *Cultivation sects* is on by default. To go back, restore the 0.7.1 folder from the Releases page (back up saves first); a save made inside a hidden realm or holding sect items would then show unknown objects, so leave the realm and put sect items away before going back.

Updating to 0.7.1: replace `Mods/QudEvolutionBenchmark` with the 0.7.1 folder; the companions (Xuanhuan Visual 0.7.0, Celestial Effects 0.5.4.1) are unchanged. Saves load unchanged; to go back, restore the 0.7.0 folder from the Releases page (back up saves first).

Updating to 0.7.0: replace `Mods/QudEvolutionBenchmark` with the 0.7.0 folder and `Mods/QebXuanhuanVisual` with the 0.7.0 companion (it holds the high-resolution item art of the new items); Celestial Effects 0.5.4.1 is unchanged. The new option *Cultivation economy* is on by default; an existing save loads unchanged and nothing is granted on load. To go back, restore the 0.6.5 folders from the Releases page (back up saves first); economy items you made would then show as unknown objects.

Updating to 0.6.5: replace `Mods/QudEvolutionBenchmark` with the 0.6.5 folder and `Mods/QebXuanhuanVisual` with the 0.6.5 companion (the world-map art lives there); Celestial Effects 0.5.4.1 is unchanged. Three new options are on by default and nothing new is saved. To go back, restore the 0.6.4 and 0.6.2 folders from the Releases page (back up saves first).

Updating to 0.6.4: replace `Mods/QudEvolutionBenchmark` with the 0.6.4 folder; the companions (Xuanhuan Visual 0.6.2,
Celestial Effects 0.5.4.1) are unchanged. The new option Cultivation societies is on by default; older saves load with every society hidden and discover them as you meet them.
To go back, restore the 0.6.3.1 folder from the Releases page (back up saves first).

Updating to 0.6.3.1: replace `Mods/QudEvolutionBenchmark` with the 0.6.3.1 folder; the companions (Xuanhuan Visual 0.6.2,
Celestial Effects 0.5.4.1) are unchanged and no option or save changes. To go back, restore the 0.6.3 folder from the Releases page (back up saves first).

Updating to 0.6.3: replace `Mods/QudEvolutionBenchmark` with the 0.6.3 folder; the companions (Xuanhuan Visual 0.6.2,
Celestial Effects 0.5.4.1) are unchanged. Option values are kept and the new *Cultivation combat AI* option starts as Yes.
To go back, restore the 0.6.2 folder from the Releases page (back up saves first).

Updating to 0.6.1.6: replace `Mods/QudEvolutionBenchmark` with the 0.6.1.6 folder (from 0.6.1.5: nothing else
changes; from 0.6.1 or older: also do the 0.6.1.5 step below). 0.6.1.5 does not compile on the default branch; 0.6.1.6
fixes that.

Updating to 0.6.1.5: replace all three folders (`Mods/QudEvolutionBenchmark`, `Mods/QebXuanhuanVisual`,
`Mods/QebCelestialFx`) with the new ones. Option values and mod enablement are kept; nothing is added to saves. On
the `diaspora` branch start new Monster characters: the game's upgrade of a pre-Diaspora save loses the data of every
mutation in it, including a Monster's organs (see [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md#saves)). On the
default branch nothing changes.

Updating to 0.6.1: replace both `Mods/QudEvolutionBenchmark` and `Mods/QebXuanhuanVisual` (if you use it) with the
0.6.1 folders; Celestial Effects stays as it is. Your option values are kept; the item and creature names (and, with
the companion, the item art) start on, player equipment starts off. Nothing changes in your saves: names are only
shown, and going back to 0.6.0 needs no save backup.

Updating to 0.6.0: replace both `Mods/QudEvolutionBenchmark` and `Mods/QebXuanhuanVisual` (if you use it) with the
0.6.0 folders; Celestial Effects stays as it is. Your option values are kept. The world option starts on (Standard):
from then on, newly generated areas can hold wild cultivation monsters, and the twelve new factions are added to an
existing save when it is loaded. Areas you have already visited do not change. Once a save holds wild cultivation
monsters it needs the gameplay mod; to go back to 0.5.7, restore the save backup made before updating. A full
options reference is in [docs/OPTIONS.md](docs/OPTIONS.md).

Updating to 0.5.7: nothing changes in your saves or characters, and your option values are kept. The two new
options start on (they only add information); switch them off under *Interface and Information* if you prefer.

Updating to 0.5.6: nothing changes in your saves or characters; every new feature is optional and off (or native) by
default. Your option values are kept (the option IDs did not change; only the category name and the layout did).

Updating to 0.5.5: existing characters keep their skill points, learned skills and attributes; from their next
level-up they gain the Intelligence-based skill points (25 + 4 per point of base Intelligence above 10). Nothing is
awarded or removed for earlier levels, and no saved field was added.

Updating to 0.5.4: existing characters load with the attributes they had; the new attribute gains apply from their
next evolution (nothing retroactive). A character that has not evolved yet and is level 4 on one of the eleven
original species' historical branches needs level 5 for its first evolution; on every other branch the first
evolution now opens at level 5 instead of 9.

## 8. Uninstalling and rolling back

- The two optional mods store nothing in saves: switch them off in their options, disable them in the Mods list,
  or delete their folders at any time.
- The gameplay mod is required by every Monster character. Do not load a Monster save with the gameplay mod
  disabled or removed. To remove it, finish or delete those characters first (or keep the backup).
- Rolling back to an older release: quit, restore the save backup made before the update, delete the mod folders,
  extract the older ZIPs.

## Troubleshooting

- **Nothing happens / no Monster genotype**: scripting mods are not allowed, or the gameplay mod is disabled.
- **Compile errors at start-up**: check that the game build matches the tested one, that each mod folder contains
  its `manifest.json` directly, and that no second copy of a mod is installed. Then open an issue with the error text
  and `Player.log` (see the README).
- **No shader animations**: Qud Shader Library is missing or disabled, the platform is not Windows, or the effects
  are switched off in *QEB Celestial Effects* options. The gameplay mod's own effects still play.
- **A long stall the first time an effect plays**: expected once after installing (the graphics driver compiles the
  shaders); see [docs/KNOWN_LIMITATIONS.md](docs/KNOWN_LIMITATIONS.md).
