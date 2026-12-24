# Compatibility

As of 1.0.0. What was said for earlier versions is in [VERSION_NOTES.md](VERSION_NOTES.md#compatibility-by-version).

## Game versions and systems

| | |
|---|---|
| Caves of Qud **2.0.213.26** (game version 1.2), Steam branch `diaspora` | **supported and tested**, with the DLC on. With the DLC off it compiles; the last run was with 0.8.2 |
| 2.0.211 (game version 1.0), the default branch | **not supported.** 0.9.0 to 0.9.3 do not compile there; later versions have not been tried. Sects, societies, cultivators in the world and the fighting of wild Monsters are not in the mod there |
| any other build | not tried. After a game update wait for word from us, or keep a backup |
| Windows 10, Direct3D 11 | tested |
| macOS, Linux, Steam Deck | not verified. The shader animations cannot work there |

## The Diaspora DLC

You do not need it, and the mod leaves it alone: its creatures, items, regions, peoples and pictures keep their names and looks, its ways to play keep
their own rules, and no creature of the mod is added to its areas. Exceptions: 48 pictures of the base game that the DLC uses too are redrawn by the
visual companion, and refinement works on any item you own, also one from the DLC.

## Other mods

The mod adds things and changes little: it has no Harmony patch, and it adds its entries to the game's tables without removing any. Conflicts are
possible with mods that change

- the choice of character (genotypes), the character sheet or the main menu,
- damage, experience or harmful effects of the player,
- the same pictures (the mod loaded last wins).

**Bright Qud** and **Always Award XP** can stay enabled; the matching features here step aside. (Tried with 0.5.6, not again since.) The options screen has a button *Compatibility status*
that says what was found.

## Saves

- **Saves of older versions** load: nothing that an older version stored was changed or removed. New systems begin for an old character on its next turn.
  Characters are never converted.
- **Going back** to an older version with a newer save is not supported.
- **Monsters made on game version 2.0.211:** when the game upgrades such a save it misreads every mutation, its own as well as ours, and says "There were N
  errors while loading this save". A Monster's organs are then empty and it cannot evolve. Keep such a save on the old branch with the mod version that
  made it, or start a new Monster.
- **A save needs the mod** as soon as it holds a Monster, a Human Cultivator or creatures and items of the mod. The two optional mods store nothing.

## After a game update

We compare a new game build with the last tested one by program (data, every game function the mods call) and repeat the tests in the game. A build is never
called compatible because its number looks similar.
