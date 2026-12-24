# Installing Caves of Cultivation

An unofficial fan mod. You need your own copy of Caves of Qud on Windows, on the opt-in Steam branch `diaspora` (tested build
**2.0.213.26**). You do not need the Diaspora DLC. The default branch 2.0.211 is not supported. No file of the game is replaced or patched.

## 1. Back up your saves, then choose the branch

Quit the game. Its user folder is `%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud\` (saves, `Mods`, `Player.log`). Windows
hides `AppData`: paste the path into the address bar of the Explorer. Copy the whole folder somewhere safe.

**Then the branch,** if you play the default one: in the Steam library right-click *Caves of Qud* → *Properties* → *Betas*, and choose `diaspora`. Steam then loads that version; the main menu shows it at the
bottom. A save written there is not meant for the default branch, which is why the backup comes first. Other shops than Steam: not tested.

If you want to try the mod without touching your main saves, start the game with a folder of its own: in Steam *Properties* → *General* →
*Launch options*, write `-savepath "FOLDER"`, with the full path of a new empty folder in place of `FOLDER`. Everything (mods, saves, options) then lives there, so the `Mods` folder of step 3 is the one in that folder. Clear the line to come back.

## 2. Download

From the [Releases page](../../releases):

| File | Holds the folder | What it is |
|---|---|---|
| `CavesOfCultivation-1.1.0.zip` | `QudEvolutionBenchmark` | the mod; **the only one you need** |
| `QebXuanhuanVisual-0.8.0.zip` | `QebXuanhuanVisual` | optional: original pictures, themed interface, visible equipment |
| `QebCelestialFx-0.5.4.2.zip` | `QebCelestialFx` | optional: elemental animations; also needs *Qud Shader Library* (step 5) |

Each release also has the file `SHA256SUMS.txt`. To check a download, compare `Get-FileHash <file> -Algorithm SHA256` (PowerShell) with it.
You can also build the archives yourself: [BUILDING.md](docs/BUILDING.md).

## 3. Extract

Extract each ZIP into the folder `Mods` of the user folder, not of the game's own folder (make it if it is not there), so that you have:

```
Mods/QudEvolutionBenchmark/manifest.json
Mods/QebXuanhuanVisual/manifest.json        (optional)
Mods/QebCelestialFx/manifest.json           (optional)
```

No extra folder around them, one copy of each, and keep the folder names: they are the project's internal names, and saves depend on them.

## 4. Switch on

1. Start the game. **Options → Mods**: tick **Enable mods** and **Allow scripting mods**. The game warns that such mods contain code; these do,
   and the source is in this repository. Restart if asked.
2. Open **Mods** in the main menu and enable *Caves of Cultivation*, and the optional ones if you have them.
3. Restart the game.
4. **New Game**. If the character creation offers **Monster** and **Human Cultivator**, the mod works.

How to begin: [first hour as a Monster](docs/FIRST_HOUR_MONSTER.md), [first hour as a Human Cultivator](docs/FIRST_HOUR_HUMAN.md). All
switches are under **Options → Caves of Cultivation** and explained in [OPTIONS.md](docs/OPTIONS.md); the defaults are a good start.

## 5. Only for the shader animations

*QEB Celestial Effects* draws through **Qud Shader Library** by realmt, a separate mod on the
[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3822020203) (tested with its version 1.2.0). It is not part of this
project and not included, because it has no licence statement. If it is missing, the game skips the effects mod and everything else works.

## 6. Updating

Quit, back up your saves, **delete** the old folder in `Mods`, and extract the new one. Never merge old and new files. Do the same for the
optional mods when they have a new version. Your options and characters stay.

- **From 0.9.7 or any earlier 0.9 or 0.8:** saves load unchanged.
- **From 0.6.1.5 to 0.7:** saves load; read the notes of the versions between, linked below.
- **From before 0.6.1.5, with a Monster made on game version 2.0.211:** start a new Monster. The game's own upgrade of such saves empties
  every mutation; see [Compatibility](docs/COMPATIBILITY.md#saves).
- **Notes for each older version:** [VERSION_NOTES.md](docs/VERSION_NOTES.md).

## 7. Going back, and removing the mod

- **An older version:** quit, put back the save backup from before the update, delete the folder and extract the older ZIP. Do not load a
  save of a newer version in an older one; it may lose what the older one does not know.
- **The two optional mods** store nothing in saves. Disable or delete them whenever you like.
- **The mod itself:** delete its folder from `Mods`. Every Monster and every Human Cultivator needs it, and so does **any other character that has played on with the mod**, because the world around it then
  holds the mod's creatures and items. Finish those games first, or go back to the backup of step 1.

## If something goes wrong

- **No Monster and no Human Cultivator at character creation:** scripting mods are not allowed, or the mod is not enabled.
- **A compile error at the start:** check the game version, that each folder holds its `manifest.json` directly, and that no mod is there twice
  (not in two folders of `Mods` under different names). Then open an [issue](../../issues) with the error text and `Player.log`, without anything personal.
- **No shader animations:** Qud Shader Library is missing or disabled, or the effects are off in *QEB Celestial Effects*. Windows only.
- **A stall the first time an effect plays:** once after installing, while the graphics driver compiles the shaders.
