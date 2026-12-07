# Installing Caves of Cultivation

Caves of Cultivation is an unofficial fan mod. You need your own copy of Caves of Qud (tested build
**2.0.211.58**, Windows). Nothing here replaces or patches a game file.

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

For 0.5.5: `CavesOfCultivation-0.5.5.zip`, `QebCelestialFx-0.5.4.zip` and `QebXuanhuanVisual-0.5.0.zip`. The two
companion ZIPs are byte for byte the archives published with 0.5.4 under the names `QebCelestialFx-0.5.4-UNVERIFIED.zip`
and `QebXuanhuanVisual-0.5.0-UNVERIFIED.zip` (same SHA-256); only the file name is new.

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
3. Open the **Mods** list from the main menu and enable *Caves of Cultivation* (the gameplay mod, version 0.5.5), and
   if you want them *QEB Celestial Effects* (0.5.4), *Qud Shader Library* and *QEB Xuanhuan Visual Overhaul* (0.5.0).
4. Restart the game. If a mod shows a compile error, see "Troubleshooting".
5. **New Game → Monster**, then choose a species.

## 6. Options

- Gameplay mod: Options → category *Evolution Benchmark* (the gameplay mod's option category keeps its internal
  name):
  - **Caves of Cultivation: title screen art** (on by default): shows the Caves of Cultivation title on the main
    menu; turn it off to bring back the original title at once. Disabling the mod also restores the original.
  - *Evolution Benchmark: techniques spend Auspice, Portent and other reserves for their boons* (on by default).
  - Options → Accessibility: *Evolution Benchmark: reduced motion for evolution sequences* (off by default).
- Celestial Effects: Options → *QEB Celestial Effects* (master switch, mode Full / Reduced motion / Off, intensity,
  quality, flash limiter (on by default), one switch per effect group).
- Xuanhuan Visual Overhaul: Options → Display (five checkboxes: high-resolution tiles, smooth tiles, overhauled walls,
  themed interface frames, brush titles and Chinese glyph support).

## 7. Updating

Quit the game, back up your saves, delete the old `Mods/QudEvolutionBenchmark` folder (and the optional folders
you update), and extract the new ZIPs. Never merge old and new files. Read the [CHANGELOG](CHANGELOG.md) for save
notes before loading an existing Monster character.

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
