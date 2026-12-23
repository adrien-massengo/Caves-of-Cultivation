# Compatibility

## Game versions

| Caves of Qud | Steam branch | Caves of Cultivation code | Tested |
|---|---|---|---|
| **2.0.213.26** (game version 1.2) | `diaspora` (opt-in) | 2.0.213 code path | yes: Diaspora DLC enabled (0.9.5 to 0.9.7); earlier versions also with the DLC disabled and without the companions |
| 2.0.211.58 (game version 1.0) | default | the 0.6.1 code for everything game-specific; the Spiritual Hunting code (0.6.2) has no version-specific branch; the Cultivation Combat AI (0.6.3) is compiled out there (inert stub) | **Not supported.** 0.9.0 to 0.9.3 do not compile there (found and corrected in 0.9.3.1). No version since 0.6.1 has been compiled against or run on this build. Sects, societies, cultivators in the world and the combat AI of wild Monsters are not part of the mod there; the options and the compatibility report say so |
| anything else | — | — | untested |

The game compiles mods itself and tells them its version through compiler symbols. Every game-specific change sits
behind that switch, so game version 1.0 gets the 0.6.1 code; a few engine-neutral changes (a helper, a DLC check that
is always off on 1.0) are shared. Platform: Windows 10, Direct3D 11 (the shader
animations are Windows-only).

## The Diaspora DLC

*0.9.1:* extends the 0.9.0 data files and adds one data file (the scripture stock tables), three code files and 18 tiles. Saves: the saved layout of the 0.9.0 cultivation part is unchanged and the new state sits in a companion part, so 0.9.0 saves load and migrate (verified with real 0.9.0 saves, including an old Monster save); saves made with 0.9.1 are not meant for 0.9.0. The negative-effect resistance of higher realms uses the game's effect-type test and was observed working. Game 2.0.213.26 only; compiles with the DLC on and off.

*0.9.0:* adds a second genotype (Human Cultivator), new data files (stage and scripture catalogue, items, skills, populations) and a damage hook on the player's creature damage events, all additive; nothing of the base game, the DLC or the Monster genotype is overridden. The game version 1.2 code path is the tested one; game version 1.0 (2.0.211) is not compiled or run. Compiles with the DLC on and off; run with the DLC on, with the gameplay mod alone, and with both optional companions. Mods that change the player's damage, experience or the genotype list may conflict.

*0.8.2:* the Diaspora feature patch of 17 December 2026 (game 2.0.213.26, Steam build 27485304) added playable spiders, presets and mutation changes. No change to Caves of Cultivation was needed: it compiles with the DLC on and off, every game member it calls still exists, and the spider genotype (a native Diaspora genotype) is left as the game ships it, with its own player art. Checked in the real game with a Monster character, a spider character, and with the DLC disabled.

*0.8.1:* two data files changed. The patrol slot is now also merged into six surface population tables (hills and desert canyon sectors, salt desert sector, flower fields, jungle and salt marsh zone globals), all in the base game and not in the DLC; the sect people's blueprints now inherit the base game's own "exclude from dynamic encounters" tag. A complete run (new game, sect services, realm, save, restart) was made with the Diaspora DLC switched off in a disposable profile; the ordinary profile was not used for tests.

*0.8.0:* the Cultivation Sects add only new objects, a plain-state sect record and one invisible slot object merged into five base-game creature population tables that exist without the DLC (hills, flower fields, jungle, watervine, desert canyon). Seats are placed on surface zones of the base Joppa world map and each hidden realm replaces the first underground level (z = 11) of the parasang that holds its seat, a generic level (a seat is never chosen where that zone is already built or has a builder of its own); no DLC creature, region, faction, merchant, quest or population is read or changed. Native world generation and settlements are not replaced. Compiled with the DLC on and off; the native runs had the DLC on.

*0.7.1:* only value and stock data and two code fixes changed; the same population tables are merged as in 0.7.0, no DLC definition is read or changed.

*0.7.0:* the Cultivation Economy merges new entries only into base-game population tables that exist without the DLC, uses no DLC merchant, region, creature or item, and refines only the player's own item instances, so DLC items can be refined without any DLC definition being read or changed. Tested with the DLC enabled; the DLC-off configuration is covered by the compile check only.

*0.6.5:* the Diaspora adds no world-map terrain of its own (it only merges a tag into five terrain blueprints), so the world-map art and place names cannot touch DLC content; the redirected art is active only while the world map is open.

- **Optional.** Everything works with the DLC disabled or not owned.
- **Left as the DLC made it.** Caves of Cultivation does not rename, re-draw, dress or spawn into DLC content: DLC
  creatures, items, genotypes, regions and art keep their own names and look; DLC genotypes keep their own level-ups
  and rules; no wild cultivation monster is added to DLC areas or tables. DLC content is recognised from the DLC's own
  data files at start-up; when in doubt the native presentation is kept.
- The Monster genotype appears in character creation as its own category card, next to the game's categories.
- The title screen keeps the Diaspora logo and store card; the Caves of Cultivation title is drawn only over the
  game's Modern logo.
- Exceptions: 48 base-game tiles and icons that DLC content reuses (terrain, creature bodies, projectiles, item icons) keep the
  Xuanhuan art (the art belongs to the base game);
  shrunken figures (new in 2.0.213) keep the Xuanhuan art with the art options off.

## Saves

- 0.9.2 adds a companion part (`QebMartial`) for the techniques a character knows, its loadout, mastery and study progress, a part on each technique manual, and small effect classes for active guards and the like. No saved field of an existing part changed (compared with the released 0.9.1 archive by an automated check); a 0.9.1 save has no martial part and receives one on its first turn. Going back to 0.9.1 with a 0.9.2 save is not supported.
- 0.6.4 stores the list of discovered societies (one string), up to twelve small gain counters and one flag on each creature that has been counted; faction visibility is the game's own saved field. Older saves load with the societies hidden and the reputation values untouched (an idempotent migration runs on load). Going back to 0.6.3.1 leaves discovered societies listed in the reputation screen with their standing; nothing else remains.
- 0.6.3.1 adds nothing to saves (it changes only how combat actions are executed and who may be harmed).
- 0.6.3 adds no save field of its own: the only new stored data is one int property (`QebNpcAtt`) on a wild creature that has joined a fight; the techniques it uses are ordinary mutation parts of this mod. Wild creatures from older saves attach them on their first fight. Switching the option off or removing the mod leaves nothing else behind.
- 0.6.2 adds no save field of its own: reward items are ordinary game items and each wild creature carries two small properties (a provenance mark and a done flag). Wild creatures created before 0.6.2 have no mark and leave no rewards. Switching the option off does not remove items you already own.
- 0.6.1.5 adds nothing to saves.
- New Monster characters on 2.0.213: create, level, evolve, save and load normally.
- **Pre-Diaspora saves (2.0.211) loaded on 2.0.213:** the game asks before upgrading such a save (back it up first).
  The upgrade then misreads every saved mutation, native and modded alike — the game reports it as "There were N
  errors while loading this save". For a Monster this empties its organs: their names are blank and evolution stops
  with an error before changing anything. This comes from the game's save upgrade, not from the mod. Keep such
  saves on the default branch with the mod version that made them, or start a new character on 2.0.213.
- Rolling back to 0.6.1 works on the default branch only; 0.6.1 does not run on 2.0.213.

## After a game update

The maintainers keep a read-only checker that compares a new game build with the last verified one (game data, our
dependencies, and every game function the mods call) and lists the in-game tests to repeat. A game update is never
assumed compatible because a version number matches.

## 0.9.7

- No saved field, identifier or option was added, changed or removed; one new game state (the first window of a new Monster was shown). No Harmony patch. The companions 0.8.0 and 0.5.4.2 are unchanged.

## 0.9.6.1

- Pictures, their colours and the colours of menu icons only. No saved field, identifier, option or data file was added, changed or removed. No Harmony patch. The companions 0.8.0 and 0.5.4.2 are unchanged.

## 0.9.6

- New saved data only in new parts and new game states; no saved field, identifier or data file of an older version was changed or removed. One new option (`OptionQebInheritances`). No Harmony patch. The companions 0.8.0 and 0.5.4.2 work with 0.9.6.
- Tested on Caves of Qud 2.0.213.26. Not tried on the default 2.0.211 branch.

## 0.9.5

- New saved data only in new parts; no saved field, identifier or data file of an older version was removed. One new option (`OptionQebArsenal`). No Harmony patch. The visual companion 0.8.0 draws the new pieces; an older one does not know them (not tried with 0.9.5). Celestial Effects 0.5.4.2 works with 0.9.5.
- Tested on Caves of Qud 2.0.213.26. Not tried on the default 2.0.211 branch.

## 0.9.4

- New saved data only in new parts; no saved field, identifier or data file of an older version was changed or removed. One new option (`OptionQebBodyCultivation`). No Harmony patch. The companions 0.7.1 and 0.5.4.2 work with 0.9.4.
- Tested on Caves of Qud 2.0.213.26. Not tried on the default 2.0.211 branch.

## 0.9.3.2

- Corrections and internal order only. No saved field, identifier, option or data file name was added, removed or changed. No Harmony patch. The companions 0.7.1 and 0.5.4.2 work with 0.9.3.2; their older versions do too, without the corrections.

## 0.9.3.1

- Corrections only. No saved field, identifier, option or data file name was added, removed or changed. No Harmony patch.

## 0.9.3

- Adds human cultivator NPCs through new population, faction, blueprint and conversation data, one companion part per cultivator and 43 tiles. Existing sect blueprints only gain that part (a merge). No saved field of an existing part changed. No Harmony patch.
- Fills in the missing frozen appearance of blood, salt and algae in memory at start and on load.
