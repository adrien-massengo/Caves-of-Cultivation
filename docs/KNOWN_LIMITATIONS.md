# Known limitations

What does not work, is not finished or has not been tried, as of 1.2.1. Notes on earlier versions are kept in [VERSION_NOTES.md](VERSION_NOTES.md).

## How it was tested

- **By programs, not by players.** The mod is checked by scripted runs of the real game and by many thousand checks of its rules outside the game.
  Nobody has played it from beginning to end. Balance is calculated: study times, chances, prices and damage are consistent, not tuned by play.
  Tell us what feels wrong ([issues](../../../issues)).
- **One setup:** Caves of Qud 2.0.213.26, `diaspora` branch, DLC on, Windows 10, Direct3D 11, keyboard, in a window of 1600x900 (earlier versions also 1920x1080).
- **Not tried:** macOS and Linux, gamepad control of the mod's screens, long play-throughs, the DLC switched off since 0.8.2 (it compiles
  without the DLC), and most other mods.

## Playing a Monster

- **Evolved Monsters start again at level 1.** The message "level is enough for your next evolution" speaks of the level only; the Evolution page
  shows what else is asked.
- **An evolution stage counts as a realm only in fights with cultivators.** Against everybody else a Monster fights as the base game has it.
- **Summons of the hive-mind** need free ground beside you.
- **Some small extras named in the texts of ultimates do not happen yet**, for example that the holy flood dragon holds the guilty for 2 turns. The damage,
  the circle, saves, healing, wards and the hold of stopped time are as written.
- **Your Monster keeps its colours at full health** instead of the game's white; the health colours return when you are hurt.

## Playing a Human Cultivator

- **A new human is weak beside an evolved wild Monster.** At the start one of stage 1 usually wins, and one of stage 2 ends the fight in a turn or
  two. They are rare in the first regions, but nothing keeps them out. Look at a creature before you fight it.
- **A breakthrough roll is fixed** by the character. Reloading gives the same result; coming back with a better chance (a better scripture, pills)
  can turn it.
- **Talent and scripture are chosen in windows on the first turn,** not on a page of the character creation. The screens of the mod are built of the
  game's own windows.
- **Outer disciples need the option *Cultivation sects*.** Without it they have the scripture but no membership.
- **Some numbers in ability texts are typical values.** Dice, armour, resistances and realms change each blow.
- **A technique you take out of the loadout has no cooldown** while it is out; put back, it has what was left.
- **An art or talisman that needs a target** refuses a foe you cannot see. A two-handed weapon takes the torch out of your hand.
- **A sold or lost sect book is not given again.** What you have learned stays.
- **Some Heaven techniques and scriptures are very rare.** You may play long without meeting them.

## The world

- **Only new areas change.** Areas you have already visited are never rebuilt: no wild Monsters, wandering cultivators, gates or herbs appear there.
- **Wild Monsters are few:** two or three of a hundred creatures in a new area. High realms among people are very rare.
- **A gate of an inheritance can miss its land** if a world has no free ground there. It then stands in another.
- **Gates of the sects built before 0.9.6** can still be destroyed by heavy damage. Newer ones cannot.
- **A sect's place visited while the option was off** stays empty in that game.
- **Hidden realms of the sects lie under their compounds.** If you dig down there you arrive in the realm outside its gate. The golden way out is always there.
- **Eleven starting species have no techniques as wild creatures of stage 0** (angel, devil, taotie, ghost, hive-mind, void, time, space, soul, kirin,
  draconic). They fight with their bodies. For a player their techniques work.
- **Creatures keep the abilities of the base game,** which can hurt bystanders. Only the mod's own techniques spare them.
- **People do not use the arts of artifacts.** Cultivators recover spiritual energy by themselves, not by the action you use.

## Economy and items

- **Buying ingredients and selling the product** pays only from a fair trade performance on; with low Ego gather and hunt instead. With very high
  Ego it pays a lot. Supply is the limit.
- **A sale is cut short** at the drams your containers can hold. This is the game's rule.
- **Durations are game turns,** not your actions.
- **Natural weapons, quest items and unidentified items** cannot be refined. An item keeps one path of refinement.
- **The key Alt+A** is the key at that place of a QWERTY keyboard; the game shows your own letter and lets you change it.

## Names and pictures

- **Two colours for each picture** is a rule of the game. Things from saves before 0.9.6.1 keep their older colours.
- **Names are shown, not stored.** Something made during a turn shows its original name until the next turn. Screens that build names themselves
  (cooking, tinkering, cybernetics) keep the original word. Zone titles, the journal and quests keep the game's own names.
- **Visible equipment** is drawn on the map only, fits people best, and shows one of several floating things. The visual companion does not dress sect members and
  wandering cultivators.
- **Overhauled walls** act on the map only. Some small pictures of the interface, the letters of the map and the body text keep the game's own look.
- **Icons in the interface** depend on one private field of the game. If an update renames it they fall back to the small version, and the log says so once.
- **Without scripting mods allowed** only the small plain pictures of the visual companion work, and the gameplay mod does nothing.
- **With Bright Qud enabled** the animated tiles do not show, and matching features of this mod step aside.

## Shader animations (QEB Celestial Effects)

- **Windows only,** because Qud Shader Library is. Elsewhere the mod draws its own simpler effects.
- **The first time an effect plays** after installing, the game can stall for up to about a second.
- On quick repeated casts one layer of an effect can be missing. After switching from Off to Full an aura's rim returns a few turns later.
- Some elements look alike at normal zoom (force and earth, space and kinetic force, void and shadow).
- The option for targeting decoration draws nothing yet. A few ultimates are hard to read at normal zoom.
- The effects mod without the gameplay mod has not been tried; the game should skip it.

## Saves

- **Going back is not supported.** A save of this version is not meant for an older one. Keep the backup.
- **Removing the mod** leaves its creatures and items as unknown objects in an old save. A Monster or Human Cultivator cannot be played without it.
- **Monsters made on game version 2.0.211** lose their organs when the game upgrades the save; see [Compatibility](COMPATIBILITY.md#saves).
