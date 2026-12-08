# Known limitations

Tested setup: Caves of Qud **2.0.211.58**, Windows 10, the game's Direct3D 11 renderer, mods installed in a
separate test profile. Testing was mostly automated (scripted game runs, still-frame captures, log checks); no long
human play-through has been done. Please report what you find (see the README).

## Version 0.6.1

- **Not play-tested by a person.** Names, descriptions, item art and equipment passed static checks (catalogue
  coverage, markup and number preservation, art and overlay validators, structural proof that no gameplay data
  changed) and scripted in-game sessions (a scene of items, NPCs and Monster forms; option switches; restart; the
  packaged release).
- **Same-turn gap.** An object created during a turn (a split stack, a laid mine, a deployed turret, a butchered part)
  shows its original name until the next turn begins.
- **Screens that build names themselves** keep the original word: deployed turrets (named from their weapon), the
  cybernetics terminal's 'already installed' line, cooking recipes and the tinkering screen and data slips. Items named
  there carry a *Formerly known as* line in their description.
- **Kept names.** Proper names, names generated when an object is created (figurines, books, cookbooks,
  jewel-encrusted items), furniture, signs and chests, the peoples and village and sect roles keep their names.
- **Item art.** Five item tiles that the game also uses for world objects keep their 0.5.0 art, and items drawn with
  creature, terrain or furniture tiles keep that art; the item art switch covers the `Items/` tiles only.
- **Equipment overlays** are drawn on the map only (not on conversation portraits), in visible, lit cells; they fit
  seated, robotic and many-legged figures less well, and non-humanoid Monster forms show only a floating relic.

## Version 0.6.0

- **Not play-tested by a person.** The living world and the new art passed static checks, engine checks of the
  population mechanism and one scripted in-game session (natural areas in several biomes and depths, deliberate test
  encounters, save and reload, option off), plus the project's full automated regression. Balance of the wild
  Monsters is a design target, not the result of play.
- **Only new areas.** Areas generated before installing 0.6.0 (or while the option was off) never get cultivation
  monsters; turning the option off does not remove those already in the world. This is intended.
- **Frequency is low overall.** About 2–3 % of all creatures in a generated area are cultivation monsters at Standard
  (5–8 % of the creatures of the lists they are added to). Many areas have none; Abundant doubles it.
- **Wild Monsters are simple creatures.** They do not evolve and use no cultivation technique, Domain or ultimate;
  the game's AI uses only their native mutations. Evolved forms are rare by design and stage 5 appears only in tier 5
  regions and deeper.
- **Hidden factions** do not appear on the reputation screen and are not offered in water rituals; reputation still
  changes by the game's rules.
- **A save holding wild cultivation monsters needs the gameplay mod.** Rolling back to 0.5.7 means restoring the save
  backup made before updating.
- **Art.** The art is procedural pixel art at 16x24 (and 32x48 twins); some small or thin forms read mainly by colour
  and silhouette. Visible NPC equipment fits seated, robotic and many-legged figures less well. When a 32x48 twin is
  drawn smaller than its size (small windows), it is still filtered smoothly.
- **Creature art switch** affects the Xuanhuan companion's creature and NPC tiles only; Monster forms always keep
  their art, and the companion's terrain, items and walls follow the general Xuanhuan tiles option.
- **Your Monster stays in its colours at full health** instead of the game's white full-health colour; the game's HP
  colour returns as soon as you are hurt.

## Version 0.5.7

- **Not play-tested by a person.** Equipment comparison and the quest helper passed scripted in-game checks with the
  release archives, in a separate test profile with one test character in Joppa (and a Monster body for comparison),
  at 1280x720, 1920x1080 and 2560x1440, in both interface themes and at UI scale 1.5. Keys were sent as the game's
  commands, not pressed on a keyboard; **gamepad buttons and mouse clicks were not tested with real devices**.
- **Equipment comparison compares listed statistics only.** Effects described only in an item's text (special
  attacks, charges, mods that trigger on hit) are not compared. Missile damage is not compared (accuracy, projectiles
  and ammunition per shot are). The comparison uses the slot the game itself compares with; when an item fits
  other slots too (for example two pairs of feet), Look lists them and the averaged "On you" value.
- **Unidentified items are not compared**, on purpose. Items you are not able to understand show no tag.
- **The quest helper never gives locations, directions or map markers**, and shows only what the quest log shows. It
  tracks up to 3 quests. A change made on the Quests page is kept with the game at the next turn.
- **Gamepad binding overlap.** The quest tracker list uses LT + left stick press, the same button combination as Bright
  Qud's quest list. While Bright Qud's quest banner is on, the quest helper steps aside and does nothing.

## Version 0.5.6

- **Not play-tested by a person.** The 0.5.6 features passed automated and scripted in-game checks with the release
  archives, in a separate test profile and one test character in Joppa. Each feature was checked on, off and after a
  restart, and the map overlays, animated tiles, NPC equipment and theme were also compared on screenshots. No person
  has played it.
- **One screen setup.** The overlays and the theme were checked at 1920x1080, UI scale 1 only.
- **With Bright Qud enabled**, the animated tiles do not show: Bright Qud redraws the cells itself. The Xuanhuan tiles
  can also be hidden under its art.
- **Bright Qud is not fully reproduced.** Its replacement sprite sets and its other interface tweaks are not part of
  Caves of Cultivation. Disabling Bright Qud removes them.
- **Key stats "With scanning"** was checked without a scanner (companions shown, others not). With actual bio, tech
  or structure scanning it has not been checked in game.
- **Amber theme.** It recolours the game's teal interface chrome. Interface parts of other mods drawn with their own
  shaders, and tile icons, keep their colours. Some rarely opened screens were not inspected.
- **Animated tiles and NPC equipment** need QEB Xuanhuan Visual Overhaul. NPC equipment is drawn on human NPCs only.
- **Options headings.** The `=== … ===` rows in the options list are headings; they can be selected but do nothing.

## Version 0.5.5

- **Not play-tested by a person.** 0.5.5 is published as a standard release (a distribution status). Its skill point
  change passed static checks, automated engine checks (all 22 species, an Intelligence sweep from 1 to 50, evolutions,
  several cultivation cycles, save and reload in a fresh process, non-Monster controls) and scripted in-game runs with
  the release archives. No person has played it.
- **Prospective change.** Characters keep the skill points they have; nothing is awarded or removed for levels gained
  before 0.5.5. Upgrading a real 0.5.4 save of a person was not tested (the tests used disposable characters and saved
  test objects).
- **More skill points than 0.5.4.** Most species gain more than the old flat 25 per level (up to 57 at start, more
  after evolutions), and levels climbed again after an evolution now pay skill points too. The total is still bounded
  by the five evolutions of a lineage. This is the game's own rule; it has not been balance-tested in long play.
- **Very low Intelligence.** As in the base game there is no minimum: a base Intelligence below 4 would give a
  negative amount. No Monster starts below 10 and evolutions only raise attributes.
- **Companion file names.** `QebCelestialFx-0.5.4.zip` and `QebXuanhuanVisual-0.5.0.zip` are byte-identical copies of the
  archives published with 0.5.4; their READMEs inside still carry the older status wording (see 0.5.4 below).

## Version 0.5.4 (first public release, preview)

- **UNVERIFIED preview.** The 0.5.4 changes passed static checks, automated engine checks over all 936 evolutions and
  scripted in-game runs (five routes from level 4 to level 5 with save and reload; the title screen at four
  resolutions, several interface scales, the Classic background and with the Xuanhuan companion). No person has
  reviewed them in ordinary play. It stays a preview until the maintainer's review.
- **First evolution moved to level 5.** A character that has not evolved yet and is level 4 on one of the 22
  historical branches of the eleven original species (they used to open at level 4) needs one more level. Characters
  on the other 50 branches become eligible at level 5 instead of 9. Later evolution levels are unchanged.
- **Attribute progression is prospective.** Existing characters keep their attributes; nothing is awarded for
  evolutions made before 0.5.4. The rule applies from the next evolution. The +2 / +1 table is a design value, not the
  result of long play-testing.
- **Title screen.** The title's position is measured for the main-menu logo of Caves of Qud 2.0.211.58. If a game
  update changes that logo, the title may sit higher or lower (it stays inside the logo's box) and the option still
  brings back the original. The small subtitle line is barely readable at 800x600. Not tested: fullscreen mode,
  aspect ratios other than 16:9 and 4:3, controllers and Steam Deck, returning to the main menu after a real game
  session, and switching the option through the Options screen itself (the tests set the same stored option).
- **Evolution page check.** The new requirement and attribute lines were checked on page screenshots of four of the
  five scripted routes and in the review popup of all five.
- **Companion versions.** QEB Celestial Effects is 0.5.4 only by number (identical shader bundle and effects to
  0.5.3). QEB Xuanhuan Visual Overhaul is the unchanged 0.5.0: its README and manifest still use the project's
  development name and status wording and mention build 2.0.211.57; on 2.0.211.58 it was loaded in the title-screen
  tests only.

## General

- **Windows only for the shader animations.** Qud Shader Library ships Windows shaders only; on macOS and Linux the
  effects mod stays idle and the gameplay mod draws its own tile effects. The gameplay mod itself has not been tested
  on macOS or Linux.
- **Other game versions are untested.** The mods use the game's public types and data formats of the tested build; a
  game update can break them.
- **C# scripting mods must be allowed.** Without them only the plain 16x24 tiles of the Xuanhuan Visual Overhaul
  apply, and the gameplay mod does nothing.
- **Gamepad** operation of the Evolution page, the area previews and the Domain toggle has not been verified.
- **Balance**: damage curves, Domain sizes and gate values are design targets.
- Mod compatibility: mods that change genotypes, mutations, the character sheet, the main menu or tile art may
  conflict. The Xuanhuan Visual Overhaul replaces tiles by texture key, so the last loaded tile mod wins.

## Shader animations (QEB Celestial Effects)

- **One-time stall after installing.** The first time some effects play after the mod is installed (and possibly
  after a graphics-driver update), the game can stall for up to about a second while the driver compiles shaders.
  Later launches are smooth; first uses on warm launches still cost a few tens of milliseconds.
- On quick repeated casts the technique layer of a cast can be dropped by the effect budget.
- After switching the mode from Off back to Full, a passive aura's rim reappears a few turns later, not at once.
- Some elements read less distinctly than others at normal zoom (force can look like earth dust, space like
  kinetic force, void like shadow; acid and gravity are weaker); a few ultimates are hard to read at 1x (for example
  the Devil "sepulchre" ultimate: dark red on dark red).
- The "targeting decoration" option is reserved; this version draws nothing while aiming.
- The effects mod has not been tested without the gameplay mod (the game should skip it by its manifest dependency).

## Xuanhuan Visual Overhaul

- The wall composer acts on the map view only; some interface sprites kept in packed atlases, the title logo and the
  edition badge are not replaced. Body text keeps the game's typeface.
- Interface tile icons rely on reading one private field of the game; if a game update renames it, the icons fall
  back to 16x24 and one warning is logged.
- The map glyph sheet has no high-resolution version.
