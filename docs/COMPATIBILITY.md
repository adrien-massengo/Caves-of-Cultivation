# Compatibility

## Game versions

| Caves of Qud | Steam branch | Caves of Cultivation code | Tested |
|---|---|---|---|
| **2.0.213.22** (game version 1.2) | `diaspora` (opt-in) | 2.0.213 code path | yes, release 0.6.1.5: Diaspora DLC enabled, DLC disabled, companions absent |
| 2.0.211.58 (game version 1.0) | default | the unchanged 0.6.1 code | with 0.6.1 (same code) |
| anything else | — | — | untested |

The game compiles mods itself and tells them its version through compiler symbols. Every change of 0.6.1.5 sits
behind that switch: on game version 1.0 the mods are exactly 0.6.1. Platform: Windows 10, Direct3D 11 (the shader
animations are Windows-only).

## The Diaspora DLC

- **Optional.** Everything works with the DLC disabled or not owned.
- **Left as the DLC made it.** Caves of Cultivation does not rename, re-draw, dress or spawn into DLC content: DLC
  creatures, items, genotypes, regions and art keep their own names and look; DLC genotypes keep their own level-ups
  and rules; no wild cultivation monster is added to DLC areas or tables. DLC content is recognised from the DLC's own
  data files at start-up; when in doubt the native presentation is kept.
- The Monster genotype appears in character creation as its own category card, next to the game's categories.
- The title screen keeps the Diaspora logo and store card; the Caves of Cultivation title is drawn only over the
  game's Modern logo.
- Exceptions: 34 base-game icons that DLC objects reuse keep the Xuanhuan art (the art belongs to the base game);
  shrunken figures (new in 2.0.213) keep the Xuanhuan art with the art options off.

## Saves

- 0.6.1.5 adds nothing to saves.
- New Monster characters on 2.0.213: create, level, evolve, save and load normally.
- **Pre-Diaspora saves (2.0.211) loaded on 2.0.213:** the game asks before upgrading such a save (back it up first).
  The upgrade then misreads every saved mutation, native and modded alike — the game reports it as "There were N
  errors while loading this save". For a Monster this empties its organs: their names are blank and evolution refuses
  with an error (the character is not changed). This comes from the game's save upgrade, not from the mod. Keep such
  saves on the default branch, where 0.6.1.5 runs the 0.6.1 code, or start a new character on 2.0.213.
- Rolling back to 0.6.1 works on the default branch only; 0.6.1 does not run on 2.0.213.

## After a game update

The maintainers keep a read-only checker that compares a new game build with the last verified one (game data, our
dependencies, and every game function the mods call) and lists the in-game tests to repeat. A game update is never
assumed compatible because a version number matches.
