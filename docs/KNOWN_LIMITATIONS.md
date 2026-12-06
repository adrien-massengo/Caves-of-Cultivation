# Known limitations

Tested setup: Caves of Qud **2.0.211.58**, Windows 10, the game's Direct3D 11 renderer, mods installed in a
separate test profile. Testing was mostly automated (scripted game runs, still-frame captures, log checks); no long
human play-through has been done. Please report what you find (see the README).

## Version 0.5.4 (public preview)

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
