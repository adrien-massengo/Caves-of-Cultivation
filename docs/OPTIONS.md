# Options

All options of the gameplay mod are under **Options → Caves of Cultivation**, grouped under `=== … ===` headings,
except reduced motion, which is under Accessibility. Every option can be changed during play. Option IDs are given for
reference (they are what the game stores). The button *Integrated Xuanhuan Experience* at the top switches everything of the cultivation world on at
once; *Show compatibility status* tells what the mod found of Bright Qud, Always Award XP and the two companions.

## Progression

| Option | ID | Default |
|---|---|---|
| Always Award XP | `OptionQebAlwaysAwardXP` | No |
| Techniques spend Auspice, Portent and other reserves for their boons | `OptionQebSpendReserves` | Yes |

## World and Tile Presentation

| Option | ID | Default |
|---|---|---|
| Xuanhuan replacement tiles (needs QEB Xuanhuan Visual) | `OptionQebXuanhuanTiles` | Yes |
| **Xuanhuan creature and NPC artwork** (new in 0.6.0; needs QEB Xuanhuan Visual and its tiles option) | `OptionQebXuanhuanCreatureArt` | Yes |
| **Xuanhuan item artwork** (new in 0.6.1; needs QEB Xuanhuan Visual and its tiles option) | `OptionQebXuanhuanItemArt` | Yes |
| Visible NPC equipment (needs QEB Xuanhuan Visual) | `OptionQebNpcEquipment` | No |
| **Player equipment** (new in 0.6.1; needs QEB Xuanhuan Visual) | `OptionQebPlayerEquipment` | No |
| Coloured ground instead of black | `OptionQebColouredGround` | No |
| Clearer remembered areas | `OptionQebClearMemory` | No |
| Animated tiles (needs QEB Xuanhuan Visual) | `OptionQebAnimatedTiles` | No |
| Draw flames on burning things | `OptionQebBurningFlames` | No |

*Xuanhuan creature and NPC artwork* switches only the companion's art for the people and creatures of the base game:
with it off they show the game's own art, while the companion's terrain, plants, items and walls stay. The Monster
forms (yours and the wild ones) always keep their own art.

*Xuanhuan item artwork* does the same for the companion's item art (the `Items/` tiles), on the map and in menus.
*Visible NPC equipment* draws worn armour and held weapons on humans, humanoid NPCs and the humanoid Monster forms
(other forms show a small floating relic); *Player equipment* does it for your own character.

## Xuanhuan World Identity (new in 0.6.1)

| Option | ID | Default |
|---|---|---|
| Xuanhuan item names and descriptions | `OptionQebXuanhuanItemNames` | Yes |
| Xuanhuan creature names | `OptionQebXuanhuanCreatureNames` | Yes |

No companion is needed. The names and descriptions are applied when the game shows an object and are never written
into a save: switched off, the original names come back within one turn. See the glossaries
([items](GLOSSARY_ITEMS.md), [creatures](GLOSSARY_CREATURES.md)). The *Integrated Xuanhuan Experience* preset turns on
both, the item art and the player and NPC equipment.

## Cultivation Economy (new in 0.7.0)

| Option | ID | Values | Default |
|---|---|---|---|
| Cultivation economy | `OptionQebCultivationEconomy` | Yes / No | Yes (in the Integrated preset) |

Turning it off stops herbs, formula slips and other economy goods from being generated in zones, containers and shops created afterwards, and closes the **Alt+A** menu. Items, learned formulae and refinements you already have keep working; the option never deletes or grants anything. See [CULTIVATION_ECONOMY.md](CULTIVATION_ECONOMY.md).

## Human cultivation (new in 0.9.0)

| Option | ID | Values | Default |
|---|---|---|---|
| Human cultivation (realms, Qi absorption, breakthroughs and realm power) | `OptionQebHumanCultivation` | Yes / No | Yes |
| Body cultivation (tempering the body beside the spirit; new in 0.9.4) | `OptionQebBodyCultivation` | Yes / No | Yes |
| Spiritual arsenal (artifacts and talismans that wake for a cultivator; new in 0.9.5) | `OptionQebArsenal` | Yes / No | Yes |
| Ancient inheritances (eight hidden realms; ways out work also when it is off; new in 0.9.6) | `OptionQebInheritances` | Yes / No | Yes |

Turned off, a Human Cultivator plays as an ordinary human: nothing is multiplied, Cultivate and breakthroughs refuse, and the Cultivation screen only explains that the feature is off. Every saved value (stage, progress, spiritual energy, scripture, talent) is kept and works again when the option is turned on. The option never changes characters that are not Human Cultivators. See [HUMAN_CULTIVATION.md](HUMAN_CULTIVATION.md).

## Human cultivators in the world (new in 0.9.3)

| Option | ID | Values | Default |
|---|---|---|---|
| Human cultivators in the world (wanderers, sect members and rogues) | `OptionQebHumanCultivatorWorld` | Yes / No | Yes |
| Human cultivator frequency | `OptionQebHumanCultivatorDensity` | Rare / Standard / Abundant | Standard |
| Human cultivator combat AI | `OptionQebHumanCultivatorAI` | Yes / No | Yes |

The population option needs *Human cultivation*; the other two need the population option. Turning the population off creates no new cultivators; existing ones stay, stop recovering spiritual energy and fight only with their weapons. The frequency applies to areas created afterwards and does not change the share of each realm. Nothing is deleted.

## Spiritual martial arts (new in 0.9.2)

| Option | ID | Values | Default |
|---|---|---|---|
| Spiritual Martial Arts (techniques, manuals, the martial arts screen) | `OptionQebSpiritualMartialArts` | Yes / No | Yes |

Included in the Integrated preset. Turned off, techniques refuse to be used (the abilities stay on the bar with the reason), the Spiritual martial arts screen only explains that the option is off, and manuals cannot be studied; learned techniques, mastery and manuals in your pack are kept and work again when the option is turned back on. It needs *Human cultivation* to be on. Details: [MARTIAL_ARTS.md](MARTIAL_ARTS.md).

## Cultivation Sects (new in 0.8.0; behaviour confirmed in 0.8.1)

Verified on the real game: switching it off hides services and stops patrols without deleting anything (membership, rank, merit, compounds stay), the way back from a realm stays open, and switching it on restores everything without duplicates.


| Option | ID | Values | Default |
|---|---|---|---|
| Cultivation sects | `OptionQebCultivationSects` | Yes / No | Yes (in the Integrated preset) |

Turning it off stops sect compounds from being built in zones you have not visited yet (such a zone then stays without its compound in that save), closes the entry gates of the hidden realms and stops new patrols, applications, assignments and services. It never deletes or grants anything: membership, merit, items and the compounds already built stay as they are, turning it back on restores everything, and the golden return gate of a hidden realm keeps working with the option off so the way back is never closed.

## Xuanhuan World Identity: places (new in 0.6.5)

| Option | ID | Default |
|---|---|---|
| Xuanhuan place names | `OptionQebXuanhuanGeoNames` | Yes |
| Xuanhuan place descriptions | `OptionQebXuanhuanGeoDescriptions` | Yes |
| Xuanhuan world-map art (needs QEB Xuanhuan Visual and its tiles option) | `OptionQebXuanhuanWorldMapArt` | Yes |

Names and descriptions are shown when you Look at a place on the world map; they are never stored in a save, and each option can be switched independently. The world-map art is drawn only on the world map; switched off, the base game's own world-map tiles are shown. See [GLOSSARY_PLACES.md](GLOSSARY_PLACES.md).

## Cultivation Societies (new in 0.6.4)

| Option | ID | Values | Default |
|---|---|---|---|
| Cultivation societies | `OptionQebCultivationSocieties` | Yes / No | Yes |

Yes: the twelve wild societies can be discovered, are listed in the reputation screen, speak, offer water rituals (sentient ones) and move your reputation as described in
[FACTIONS.md](FACTIONS.md). No: they hide again (your standing is kept), new wild creatures carry no society conversation or ritual, and kills change no reputation with them.
Included in the *Integrated Xuanhuan Experience* preset.

## Cultivation Combat AI (new in 0.6.3)

| Option | ID | Values | Default |
|---|---|---|---|
| Cultivation combat AI | `OptionQebCultivationCombatAI` | Yes / No | Yes |

Wild cultivation Monsters use their lineage techniques, Domains and ultimates. No: they fight as in 0.6.2 and running
effects end. Included in the *Integrated Xuanhuan Experience* preset. See [CULTIVATION_COMBAT.md](CULTIVATION_COMBAT.md).

## Spiritual Hunting (new in 0.6.2)

| Option | ID | Values | Default |
|---|---|---|---|
| Spiritual hunting rewards | `OptionQebSpiritualHunting` | Yes / No | Yes |

- **No** stops new remains and materials from wild cultivation Monsters; items you already own stay.
- Part of the *Integrated Xuanhuan Experience* preset. See [SPIRITUAL_HUNTING.md](SPIRITUAL_HUNTING.md).

## Living Cultivation World (new in 0.6.0)

| Option | ID | Values | Default |
|---|---|---|---|
| Cultivation monsters in the world | `OptionQebWorldMonsters` | Yes / No | Yes |
| Cultivation monster frequency | `OptionQebWorldMonsterDensity` | Rare / Standard / Abundant | Standard |

- Both act on **areas generated from then on**. Areas that already exist are never changed.
- **No** stops future areas from getting cultivation monsters; it does **not** remove the ones already in your world.
- **Rare** halves and **Abundant** doubles the expected number of cultivation monsters. The mix of stages (how many
  are evolved) and of lineages never changes with the frequency.
- The frequency option is shown only while the world option is on.

See [WORLD_SPAWNING.md](WORLD_SPAWNING.md).

## Creature Indicators, Interface and Information, Existing Visual Settings

| Option | ID | Default |
|---|---|---|
| Speech bubbles on merchants and named characters | `OptionQebTalkMarkers` | No |
| Health bars over hurt creatures | `OptionQebHealthBars` | No |
| Red and green rings under enemies and allies | `OptionQebThreatRings` | No |
| Interface theme (Game default / Amber) | `OptionQebInterfaceTheme` | Game default |
| Explain abilities when pointed at or selected | `OptionQebAbilityHelp` | Yes |
| Explain mutations and skills when looking | `OptionQebExplainPowers` | Yes |
| Key stats on look / hover (With scanning / Always / Off) | `OptionQebLookStats` | With scanning |
| Equipment comparison | `OptionQebEquipmentComparison` | Yes |
| Quest helper | `OptionQebQuestHelper` | Yes |
| Title screen art | `OptionQebTitleScreen` | Yes |

Quest helper keys: Ctrl+O opens the tracker list (gamepad: LT + left stick press), Ctrl+I switches between the next objective and all of them, and on
the Quests page Ctrl+O (gamepad: right stick press) tracks the highlighted quest. The visual companion adds five checkboxes of its own (high-resolution tiles,
smooth tiles, overhauled walls, themed frames, brush titles), and *QEB Celestial Effects* has its own page (master switch, Full / Reduced motion / Off, intensity,
quality, flash limiter, one switch for each group of effects).

If Bright Qud or Always Award XP is enabled, the matching feature here steps aside, so that nothing is drawn or awarded twice.

## Accessibility

*Caves of Cultivation: reduced motion for evolution sequences and map animations* (`OptionQebReducedMotion`, No).
