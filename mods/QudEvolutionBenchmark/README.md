# Caves of Cultivation 0.9.7

**Caves of Cultivation** is an unofficial, fan-made cultivation and monster-evolution overhaul for
Caves of Qud. It is not a Freehold Games product and needs a copy of Caves of Qud. The mod's
internal ID (`qeb.mod.evolutionbenchmark`), folder name (`QudEvolutionBenchmark`) and save data
keep their historical "Qud Evolution Benchmark" names so that existing installations and saves
keep working.

**Status: 0.6.1.6 compatibility hotfix (Diaspora).** 0.6.1.6 fixes a compile error of 0.6.1.5 on the 1.0 game
(2.0.211, the default Steam branch). Like 0.6.1.5 it makes Caves of Cultivation work on Caves of Qud 2.0.213
(the 'diaspora' Steam branch), with or without the Diaspora DLC, and adds no content. The DLC is left as it is: its
genotypes, creatures, items, art and spawn tables stay native, and Monster rules apply only to the Monster genotype,
which now appears as its own entry on the game's genotype screen. On the 1.0 game (2.0.211) the mod runs the 0.6.1
rules (checked against that build's code; not run in game). Saves of 0.6.1 and earlier load; see INSTALL / KNOWN_LIMITATIONS of the release for upgrade and rollback notes.

**0.6.1 release — Xuanhuan Arsenal and World Identity.** 0.6.1 gives the items of the base game
cultivation-world names and descriptions, the creatures of the base game cultivation-world names, and (with the
Xuanhuan companion) original item art and visible equipment on the player, NPCs and humanoid Monster forms, each with
its own switch; game mechanics, quests and saves are unchanged. 0.6.0 made the
Monsters and their evolved forms wild inhabitants of the world, with their own factions, gives all 958 forms new
original art and makes the sprites sharp in character creation, menus and on the map; 0.5.7 added Equipment
comparison and the Quest helper; 0.5.6 added the presentation and quality-of-life features and the "Caves of
Cultivation" options section. It passed automated engine checks and scripted in-game checks on Windows 10, Caves of
Qud **2.0.211.58**, Direct3D 11. Nobody has play-tested it by hand yet. Other game versions and arbitrary mod
combinations are not tested.

## 0.9.7 - The Great Cultivation Overhaul
The systems of the mod are balanced against each other.
- **Monsters and cultivators meet as equals:** each evolution stage of a Monster, yours or a wild one, counts as a realm against cultivators. A Monster character gains hit points by Toughness again (1 to 4 plus the modifier for each level).
- **Cultivators in the world** have fewer hit points and weaker techniques at the low realms, so a fight against an equal is open. Dangerous regions hold more opponents for high realms; early regions are unchanged.
- **Spirit stones** are of use in every realm. In the villages of the later regions tinkers and apothecaries also sell scriptures and technique manuals.
- **A new Monster is told how it evolves** and when it is ready. "Cultivate" has a picture; menus say what to do next.
- **Ancient inheritances** let a Monster in by its evolution stage or its level, whichever is enough.
- Saves of 0.9.6.1 and older load unchanged.

## 0.9.6.1 - Pictures repaired (maintenance)
No new content and no changed balance value. The game shows a picture in two colours only. 543 pictures of sects, cultivators, scriptures, techniques, body methods and artifacts had been drawn in many colours and
lost most of their lines on the screen; some manuals were plain white.
- They are now made for the two colours of the game. Every sect wears its own colour; manuals and scriptures are brown, green, blue or gold by grade.
- Icons in the menus and on the ability bar have the colours of their subject instead of one grey and gold for all.
- Saves of 0.9.6 and older load unchanged. Things and people that already exist in a save keep their old two colours and show the new drawing; the ability bar takes the new colours when you load. A flask of beast blood from an older save does not stack with a new one.

## 0.9.6 - Ancient Inheritances
Eight hidden realms that no sect keeps: a drowned tomb, two elemental sanctuaries, two ruined sects, two forbidden lands and one last seat.
- **Finding them:** each has one gate in the wilderness, in a place you have never visited. You find it by sight, by a stone rubbing from ruins and caves, or from the keeper of an easier realm.
- **Entering:** a gate asks a Human Cultivator for a realm (Qi Gathering to Mahayana) and anybody else for a level. The last seat also asks for the seals of three keepers; they are shown, not spent.
- **Inside:** guardians, coffers and one keeper. The keeper carries a treasure and a teaching that exist nowhere else: four new scriptures and four new techniques.
- **Leaving:** the golden gate always leads back, also with the option turned off. No gate can be destroyed, pushed or swallowed; the gates of the sects are now as safe.
- Each realm is built once and never refilled. Original walls, floors, landmarks, gates and keepers for all eight.
- One option turns it off: **Ancient inheritances**. Saves of 0.9.5 and older load unchanged.

## 0.9.5 - Spiritual Arsenal

81 spiritual artifacts and talismans in four grades (Mortal, Earth, Sky, Heaven): swords, sabres, spears, flying swords, shields, armour,
robes, guardian relics, tools and worn pieces. Anyone can use them as ordinary equipment. For a Human Cultivator of the asked realm an
artifact wakes: it gives its gifts and lends its art as an ability, paid with spiritual energy. Three to six answer at once, depending on
your realm; a higher realm raises the gifts and lowers cost and recovery, never the damage a second time. Talismans are burnt once, from
the inventory. The Cultivation Economy menu forges artifacts and writes talismans, seven jade slips teach the higher grades, and Vein
Opening refines the art itself. Four new spiritual techniques, the orbit methods, give one place more (Mortal) to four more (Heaven) for things
that float around you; only the best one counts. Tinkers, stewards, ruins and hidden realms hold some. The Cultivation screen (Alt+C) has a page for what
you wear. Saves of 0.9.4 and older load unchanged. One option turns the arsenal off without deleting anything.

## 0.9.4 - Body Cultivation

A second path for Human Cultivators: seven realms of the body, training, 21 body methods with manuals, five body arts, beast blood,
medicinal baths and pills. Cultivate body, spirit or both; dual cultivators are distinctly stronger. The Iron Mountain Body Temple is the
centre. Ability descriptions of Monsters now say what the abilities do, and abilities whose main effect was missing work again. Saves of
0.9.3.2 and older load unchanged. One option turns Body Cultivation off without deleting anything.

## 0.9.3.2 - Maintenance release

Corrections and internal order only; no new content and no change of balance values. Saves of 0.9.3.1 and older load unchanged.
A part that breaks no longer takes others with it. A part of the display that breaks three times is switched off alone, and the game says so. A technique that breaks off
costs its turn and cooldown exactly once. Overlays, the visual companions and delayed damage keep working after the game
reloads its configuration. The evolution catalogue is read once instead of five times.
Names of techniques and other texts over the map no longer show colour codes.

## 0.9.3.1 - Maintenance release

Corrections only; no new content and no change of balance values. Saves of 0.9.3 and older load unchanged.
Payments take exactly the price, shared damage is never lost, wounds outlast their author, effects never pass to another
creature, and the start, sect and option rules of Human Cultivators keep their word when something interrupts them. On the
game's default branch (2.0.211) the mod has no known compile error of its own any more, but it was not compiled with that build; sects, societies,
cultivators in the world and the combat AI of wild Monsters are not part of it there.

## 0.9.3 - Living Cultivator World

The world is now inhabited by human cultivators who follow the same rules as the Human Cultivator player. Monsters and every other genotype are untouched. New options (all in the "Caves of Cultivation" section): "Human Cultivator population" (on by default; new zones get cultivators, existing ones are never rebuilt), "Cultivator density" (Rare / Standard / Abundant) and "Cultivator combat AI" (on by default). Turning them off deletes nothing.

- **78 role profiles**: nine in each of the seven sects (outer disciple, disciple, core disciple, gate warden, steward, a specialist of the house, travelling envoy, elder, sect master) and fifteen independents (wanderer, apprentice, seeker, martialist, healer, alchemist, artisan, ascetic, talisman bearer, sword hermit, rogue blade, rogue adept, rogue lord, hermit, ancient). All seven realms and 28 stages occur.
- **Same rules as the player**: realm and minor stage, talent, scripture, mastery, spiritual energy with the player's capacity formula, learned and equipped techniques with their own cooldowns. Realm power is applied exactly once. No hidden hit-point multiplier, no infinite energy.
- **A steep pyramid** that depends on the region's tier: mostly Mortals and Qi Gatherers, very few Nascent Soul or higher. Hostile rogue cultivators are capped by tier (none above Mortal in the first regions). Nothing scales to your level.
- **Placement**: roads and wilds on the surface, underground, sect territory (in proportion to a house's influence), the sect compounds (outer, inner, core and specialist members stand beside the wardens, stewards, elders and masters). Existing sect members of an older save keep their identity and inventory and gain their cultivation on their next turn.
- **Combat**: cultivators use their techniques through the game's own AI, spend their own spiritual energy, respect cooldowns, spare bystanders and fall back to the game's normal fighting when they have nothing to cast. Independent cultivators are not all hostile; rogue cultivators are, and start no faction wars.
- **No free manuals**: cultivators carry weapons, armour and a few spirit stones. A hermit, ancient or rogue lord of Nascent Soul or higher may rarely carry one of four Heaven techniques as an inheritance, and each hidden realm's coffer now has a small chance of holding one of the four (v0.9.2 correction).
- **v0.9.2 corrections**: the game says once why a technique study was interrupted by an injury; blink needs a clear line like leap; only equipped techniques of a cultivator can run.
- 43 original sprites for the new roles. Saves of 0.9.2 load unchanged; all new state lives in a new companion part.

## 0.9.2 - Spiritual Martial Arts

Spiritual techniques become a system for the Human Cultivator (Monsters and every other genotype are untouched; the new option "Spiritual Martial Arts", on by default, turns it off without deleting anything).

- 88 original techniques: 56 taught by the seven sects (eight each) and 32 independent, in four categories (Offensive, Defensive, Evasive, Movement) and four grades (Mortal, Earth, Sky, Heaven). Every sect library and the independent set contain all four categories and all four grades.
- Techniques spend the same spiritual energy as cultivation; each has its own mastery, cooldown, targeting and realm scaling (realm power is applied once, by the game's existing hook).
- Technique manuals are items of their own; they are taught by a house, sold, found, or won in the four hidden realms, and are studied as a real, interruptible action. Press Alt+C, then Spiritual martial arts, for the loadout (eight slots), the known techniques, the manuals and the catalogue.
- Saves of 0.9.1 load unchanged; all new state lives in new companion parts.
- The Celestial Effects companion (unchanged) animates techniques from the data in `MartialFx.xml`; without it a plain fallback is drawn.

## 0.9.1 - Cultivation Scriptures

Scriptures become a real system for the Human Cultivator (Monsters and every other genotype are untouched; the option "Human cultivation" still turns it all off).

- **44 scriptures** in four grades (Mortal, Earth, Sky, Heaven): 28 taught by the seven sects (every sect now has all four) and 16 independent ones. Each has its own element, specialisation, bounded **properties** and its own physical manual item with original art.
- **A higher grade is always better** in the fundamentals (absorption, refinement, capacity, breakthrough support, suited realm) at equal mastery, whatever the quality of the copy or the place; no grade is forbidden at any realm.
- **Study** a manual over real turns (it stops if an enemy comes near or you are hurt, and keeps what you understood), **learn** it, **take it up** (one turn). Your Progress is kept, spiritual energy can only fall, each scripture keeps its own **mastery** (Initiated to Perfected, earned only by practice), and a newly taken-up scripture needs 60 turns of cultivation to settle.
- **Finding scriptures**: sect libraries and tutelage (ask your house elder), book merchants, village apothecaries and tinkers, caves and ruins, and the four hidden realms. Heaven-grade scriptures are never ordinary stock. Still Water Hermitage keeps its two ranks and teaches its Sky and Heaven scriptures by mastery, assignments, standing and a discovery instead.
- **Alt+C > Scripture**: your scripture and mastery, learned scriptures, the manuals you carry, and a catalogue of all 44 with learned / held / discovered / unknown states, filters and side-by-side comparison. Spiritual cores can be drawn on for a bounded amount of insight.
- Realm resistance to harmful effects now depends on the source: full against lower-realm creatures, half against equals, none against higher realms, a quarter against the environment.
- Saves from 0.9.0 migrate automatically (your scripture becomes your first learned scripture, with no free mastery).

## 0.9.0 - Human Cultivation Foundations

A second playable kind of character: the **Human Cultivator** genotype. It is an ordinary human (normal body, equipment, skills, experience and skill points; no mutations, no cybernetics) who walks the cultivation path.

- **Nine origins**: *Mortal with Inheritance* (starts Early Mortal with a family scripture and keepsake), *Wandering Cultivator* (starts Early Qi Gathering with an independent scripture) and an *Outer Disciple* of each of the seven sects (starts Early Qi Gathering as a real member: rank, merit, token and services are the sect's own).
- **Four spiritual talents** (Mortal, Earth, Sky, Heaven; choose or leave it to fate): each is strictly better than the one below in absorption, capacity and breakthrough chance, and none limits how far you can go.
- **33 original scriptures** in four grades; sect scriptures are entrusted to members at rank 2, 3 and 4; independent ones are chosen at the start or found.
- **Cultivate** is a real action that spends turns absorbing Qi into spiritual energy and refining it into Progress. A breakthrough needs Progress for the stage *and* spiritual energy to pay for it; between realms it also needs a character level and can fail.
- **28 stages** (seven realms x Early/Middle/High/Peak, Mortal to Mahayana). Power is exponential: each realm multiplies your blows by 12 against lower-realm creatures; equal realms fight exactly as the base game does.
- **Alt+C** (or the inventory screen's "Cultivation" entry) opens the Cultivation screen.
- Option "Human cultivation" turns all of it off without deleting anything; Monsters and every other genotype are unchanged.

Not in this release (planned): techniques, body cultivation, cultivator NPCs, artifacts, hidden realms, further art for companions. See the project roadmap.

## 0.8.2 - Compatibility with Caves of Qud 2.0.213.26

A compatibility release for the Diaspora feature patch of 17 December 2026 (Steam build 27485304, game 2.0.213.26, which adds playable spiders, new preset characters and mutation changes). It adds and changes no content and no rule: the native spider genotype, its subtypes and art, the new presets and the new items stay exactly as the game ships them, every native genotype stays available, and the Diaspora DLC remains optional. The mod compiled against the new game without a source change; this release records that result, and the new build was checked in the real game (Monster and Diaspora spider characters, DLC on and off). Saves of 0.8.1 and earlier load unchanged.

## 0.8.1 - Final integration and reliability

A corrective release for 0.8.0. Two data defects found while verifying the sects in the real game are fixed, nothing new is added:

* **Patrols now walk the wilderness.** In 0.8.0 the sect patrol slot was only merged into tables the game reaches below ground, so no patrol could appear on the surface. The slot is now also part of the ordinary surface creature tables around each house. A patrol is still only a few disciples or an elder near their own house, only inside its territory, and still switched off by the Cultivation Sects option.
* **Sect people are no longer picked as random strangers.** The sect people's blueprint tag that keeps them out of the game's random-encounter and pariah generators was not inherited by the individual people; it is now.

## 0.8.0 - Cultivation Sects

Seven original sects now keep compounds in the wilderness, each with its own philosophy, colours and people: three orthodox houses (Azure Cloud Sword Pavilion, Jade Spring Medicine Hall, Iron Mountain Body Temple), two demonic ones (Blood Lotus Hall, Nine Springs Ghost Court) and two independent ones (Myriad Forge Guild, Still Water Hermitage). Each seat is a walled compound on its own stretch of open country, with a gate warden, disciples, a steward, an elder and a master. A sect's territory reaches about eight parasangs around its seat; its disciples sometimes patrol the wilds there.

* **Nothing is required.** You can walk past every sect, talk to any warden without joining, decline, or stay independent for the whole game. Joining is a choice made with the gate warden: you apply, bring the entrance goods (a few of the house's own kind of pill or herb), and are admitted at the lowest rank. You can leave at any time (it costs standing with that house, and your rank and merit with it).
* **One house at a time.** A member of one sect cannot apply to another. Orthodox houses will not take in a character whose Monster form has turned to the pit, and demonic houses will not take a radiant one; independents take anyone. Changing your path later never throws you out: it only closes advancement and the hall until you walk back.
* **Merit and rank.** The elder gives one assignment at a time: deliver goods, or hunt a lineage (kills of wild cultivation creatures count once each, and only for the assignment you carry). Assignments pay merit and standing. Each house has four ranks; the next one needs enough merit, enough standing and a larger trial assignment. Gifts to the hall give a little merit, capped per stretch of time, so wealth cannot buy rank.
* **Services.** Stewards trade like ordinary merchants (a different stock for each house), and a member can draw finite stock from the hall with merit (formula slips, treasures, pills), at a rank the house sets. Some houses have an infirmary that tends wounds for a little merit once in a while. Your standing with each house appears in the reputation list once you have found it, and a member's token shows the standing in its description.
* **Hidden realms.** Four realms lie behind gates in the sect compounds: the Azure Sword Tomb, the Nine Springs Hollow and the Jade Spirit Garden (for members of the houses that keep them, at the rank each sets) and the Frozen Star Sanctum (for anyone who has learned the way: members of Still Water at the second rank, or an outsider who leaves an offering with its master). Each realm is a separate underground level with guardians, a few spirit coffers with finite loot, a stronger guardian that carries a rare relic, and a golden gate near where you arrive that always takes you back. A relic is a temporary boon like any pill's, with a long cooldown; it grants no ability and changes no mutation.
* **Safe.** The sects never touch the game's own settlements, quests or world generation: compounds are added only to unvisited, plain wilderness, and only once. Saves made before 0.8.0 load; the compounds appear when you first visit their regions. Turning the **Cultivation sects** option off hides the factions and stops patrols, assignments, services and realm entry; compounds already built stay as scenery, and your rank and merit return when you turn it on again.
* Monster evolution, mutation purchases, the starting forms and all earlier systems work exactly as before. No Diaspora DLC content is changed or required.

## 0.7.1 - Cultivation Professions and Economic Rebalancing

0.7.0 priced every product at a fraction of its ingredients, so no craft could be sold for more than it cost. 0.7.1 removes that rule. Alchemy, treasure forging and equipment refinement now add value, so a peaceful artisan can make a living: buy herbs and minerals from apothecaries and tinkers, gather them in the wild, turn spiritual remains from hunting into products, and sell pills, medicine and treasures to merchants. Refined equipment sells for more, with a bigger gain for each layer.

* Prices follow the game's own trade rules: a merchant pays you a share of an item's value that depends on your Ego, your reputation and your skills. A starting Monster with a low Ego earns little from buying and selling; a better bargainer, a gatherer or a hunter earns more. Nothing is guaranteed, and every price comes from the base game's own trade formula.
* Apothecaries and tinkers stock a little more of the basic herbs and minerals, and apothecaries sometimes carry beast cores, essences and remnants of the lowest grades. Formula slips appear in the stock of apothecaries from tier 2.
* Fixes: refining and then reverting a weapon now keeps any other change to its damage; replacing a boon no longer leaves you without one if the new boon is refused.
* Safety is unchanged: every operation is confirmed and all-or-nothing, products still cannot be used as ingredients, refinement stays limited to one path and three layers, boons stay temporary and limited, and nothing grants mutations, skills, experience or permanent statistics.
* Items you already carry from 0.7.0 are repriced to the new values when you load; items stored elsewhere keep their old price until you pick them up and reload.

## 0.7.0 - Cultivation Economy

The materials from Spiritual Hunting (beast cores, lineage fragments, elemental essences, remnants, alignment residues) now have uses, and so do 26 new spiritual
herbs, minerals and fungi found in the world and sold by apothecaries and tinkers. One menu (**Alt+A**, the key at the A position of a QWERTY keyboard; rebindable
in the game's key settings) offers alchemy for cultivation pills, spiritual medicine, treasure forging, equipment and artifact refinement, and recipe information.
Formulae are learned from jade slips found in ruins and caves or bought; stronger formulae need more cultivation standing (character level / 6, or your Monster stage).

* 74 new items with original art: 26 ingredients, 16 pills, 7 medicines, 7 spiritual treasures, 4 rare pieces of equipment, 14 jade slips.
* Pills and treasures give **temporary** boons only: at most two stat boons at once, one per kind; restorative items share a 15-turn residue. Nothing gives a
  mutation, a skill, experience or a permanent statistic.
* Refinement improves the armour, weapon or treasure you already own, in place; one path per item, up to three layers; natural weapons and quest items are excluded.
* Every operation shows what it will use and asks for confirmation; a failure undoes the whole operation. Nothing you make can be used as an ingredient. (0.7.0 priced products below their inputs; 0.7.1 removed that rule, see above.)
* Option: **Cultivation economy** (Options > Caves of Cultivation, default Yes; part of the Integrated preset). Turning it off stops new goods from being generated and
  closes the menu; items, formulae and refinements you already have keep working. The economy touches no Diaspora content.
* Existing saves load unchanged; nothing is granted on load. Tested on Caves of Qud 2.0.213.22 with automated and scripted in-game checks; nobody has play-tested it
  by hand, so balance is provisional.

## 0.6.5 - Xuanhuan World Identity

The world map now has a cultivation-world identity. Look at a world-map cell and the region, river, ruin or landmark has a
thematic name and an original description; famous places keep their own name first (`Joppa (Salt-Farm Hamlet)`), ordinary
regions put the thematic name first and the original in brackets (`Ivory Salt Sea (salt dunes)`). With the optional
QEB Xuanhuan Visual 0.6.5, the world map is drawn with original terrain and landmark artwork. Three options under
Options > Caves of Cultivation > Xuanhuan World Identity switch the artwork, the names and the descriptions
separately; with them off the game's own presentation returns. Names and descriptions are display-only: nothing is saved,
and quests, zone names, the journal, travel, world generation and Diaspora content are unchanged. See `docs/` in the
public release for the glossary and limitations.

## 0.6.3 - Cultivation Combat AI

Wild cultivation Monsters (22 lineages, 958 forms) now fight like cultivators. Through the game's own turn-based AI a
wild creature may use its lineage techniques, elemental powers, Dao Domain and, at stage 5, a telegraphed ultimate. It
chooses by distance, line of sight, its own health and who stands near the target, and it never uses a technique that
would catch its allies or a bystander. Higher stages use more techniques and use them more often; Holy and Demonic
ascension forms use their own distinct techniques. Look at a creature to see the techniques it can use.

- New option **Cultivation combat AI** (Options > Caves of Cultivation, default Yes, part of the Integrated preset). Off: wild
  creatures fight as in 0.6.2 and anything they had running ends cleanly.
- No new save data, no change to spawn rates, player progression, hunting rewards or the DLC. Native creatures, DLC
  creatures, companions and summons are never given the new techniques.
- Balance is provisional until human play testing; see docs/CULTIVATION_COMBAT.md in the release.

## 0.6.2 - Spiritual Hunting

Wild cultivation Monsters (the 22 lineages, 958 forms) now leave something behind when they die:

- **Spiritual remains** (66 kinds, by lineage and stage). They are native corpse-type items: inert and not food. The
  vanilla Butchery skill turns them into a lineage remnant material.
- **Cores** (72 kinds: 12 families x 6 grades, mortal to sovereign), plus lineage signature materials, affinity
  essences (19 affinities) and, for Holy and Demonic forms, alignment residues.
- Higher stages drop more, better and more reliably; stage-5 forms always leave a sovereign-grade core (when the kill is eligible: creatures generated before 0.6.2, summons, clones and controlled creatures give nothing).
- 287 new items with original art (16x24 native, 32x48 in the Xuanhuan companion). They stack, can be carried, looked at
  and traded.
- The option **Spiritual hunting rewards** (default on, included in the Integrated preset) turns the rewards off. Items
  already collected stay. Summons, temporary creatures, clones, your own body and evolution bodies never yield rewards.
- Nothing consumes these items yet (no alchemy, pills, shops or refinement); the descriptions claim no use. Spawn frequency,
  monster stats, XP and difficulty are unchanged. Values and drop rates are provisional until human play testing.

## Install and launch

Quit Qud. Back up your profile (at least `Saves/`) before changing mods. Extract
`CavesOfCultivation-0.6.0.zip` into your profile's `Mods` folder so that its single
root becomes `Mods/QudEvolutionBenchmark/manifest.json` (on Windows the profile is
`%USERPROFILE%/AppData/LocalLow/Freehold Games/CavesOfQud`). Do not add a second wrapper
directory and keep only one copy of mod ID `qeb.mod.evolutionbenchmark`. When updating, delete
the old `Mods/QudEvolutionBenchmark` folder first; never merge old and new files. In the game's
mod manager enable mods, **Caves of Cultivation**, and C# scripting mods, then restart. No
external library or compiled DLL is needed. The archive's SHA-256 is in the `.sha256` file and in
the release's `SHA256SUMS.txt`.

Choose New Game, Monster, then a species. Mutated Human and True Kin remain available and are not
affected by this mod's progression rules.

### Optional companions

- **QEB Celestial Effects** (`qeb.fx.celestial`, version 0.5.4, `QebCelestialFx-0.5.4.zip`): shader
  animations for attacks, techniques, Dao Domains, ultimates and evolutions. It requires the
  Workshop mod **Qud Shader Library**
  (https://steamcommunity.com/sharedfiles/filedetails/?id=3822020203), which is not included.
- **QEB Xuanhuan Visual Overhaul** (`qeb.visual.xuanhuan`, version 0.6.1, `QebXuanhuanVisual-0.6.1.zip`):
  original tile art for the items (redrawn in 0.6.1), people and creatures (0.6.0) of the base game, walls,
  interface frames, a glyph sheet, two open-licence fonts, the high-resolution layer, animated tiles and visible
  equipment on the player, NPCs and humanoid Monster forms. Extract it so that
  `Mods/QebXuanhuanVisual/manifest.json` sits next to, not inside, this mod's folder. It changes no
  gameplay rule and stores no save data; its settings are under Options > Caves of Cultivation.

Without the companions the game keeps its native art and interface; this mod uses no file of
either companion.

## What is new in 0.6.1

### Xuanhuan world identity (this mod; no companion needed)

- **Item names and descriptions.** 1,056 of the 1,179 items you can obtain get a cultivation-world name in a
  consistent scheme (material grade + family noun: a *bronze jian*, a *steel crescent axe*, a *high explosive
  array-bomb mk I*, a *stamped jade slip*, a *water flask*), and 834 new description texts
  (used by 1,164 items) are written in the same spirit. Every number, dice roll, colour, warning and requirement word of a description is kept. Proper names
  (uniques, relics, books, named weapons), names the game builds when it creates an object, and furniture, signs and
  chests keep their names. Where quest, cooking or tinkering text still uses the old word, the description ends with a
  dim line *Formerly known as: …*.
- **Creature names.** 454 creatures of the base game get a thematic name (a *snapjaw* is a *hyena-kin*, a golem a
  *war-puppet*, a cherub a *guardian*); proper names, generated names, the peoples and the roles of villages and sects
  keep theirs.
- **Nothing is stored.** Names and descriptions are shown, not written: every object keeps its own name in the save,
  so switching an option off (Options > Caves of Cultivation > *Xuanhuan World Identity*: **Xuanhuan item names and
  descriptions**, **Xuanhuan creature names**; both default Yes) brings the original names back within one turn, and
  removing the mod leaves the save as it was. Unidentified items keep their generic names. The *Integrated Xuanhuan
  Experience* preset turns both on.
- **Limits.** An object created during a turn (a split stack, a laid mine, a deployed turret) shows its original name
  until the next turn begins; a few screens build names from blueprints (deployed turrets, the cybernetics terminal's
  'already installed' line, cooking recipes, tinkering) and show the original word.

### With QEB Xuanhuan Visual 0.6.1

- **Item art.** Original 16x24 tiles and 32x48 high-resolution twins for 609 item texture keys (every weapon,
  armour, shield, ammunition, tool, vessel, food, book, device, implant and curio family, and generic art for
  unidentified artifacts), shown in the inventory, equipment, trade, Look, pick-up lists and on the ground. Switch:
  **Xuanhuan item artwork** (default Yes).
- **Visible equipment.** Worn armour and held weapons are drawn on humans, humanoid NPCs and the 200 humanoid
  Monster forms (39 overlay classes, 11 drawing layers); other forms show a small floating relic. New switch
  **Player equipment** (default No) dresses your own character; **NPC equipment** (default No) as before. The
  *Integrated Xuanhuan Experience* preset turns both on.

## What is new in 0.6.0

### Living cultivation world

Options > Caves of Cultivation > **Living Cultivation World**: *Cultivation monsters in the world*
(`OptionQebWorldMonsters`, default Yes) and *Cultivation monster frequency* (`OptionQebWorldMonsterDensity`,
Rare / **Standard** / Abundant).

- **Wild Monsters.** Every one of the 958 forms has its own wild creature (`QEB_Wild_<form>`, for example
  `QEB_Wild_slime_root`), generated from the evolution catalogue. Your own Monster, its evolution catalogue, the
  936 evolutions and every player rule are unchanged.
- **How they appear.** Only when the game generates a new area: one invisible slot is added to 38 of the game's own
  creature lists (wilderness of every biome, caves and deep strata, ruins, Palladium Reef, Lake Hinnom, the Moon
  Stair, crypts), and the area builder replaces it with a cultivation monster. No native creature is removed.
  Settlements, lairs and story locations get none; Joppa is untouched. Areas already generated are never changed or
  repopulated, and nothing is spawned per turn.
- **Which one.** Lineage by habitat (water elementals by rivers and marshes, fire elementals in canyons and salt
  deserts, ice and earth in the mountains, skeletons and ghosts in ruins and crypts, kobolds and earth spirits in
  caves, void, time, space and soul spirits on the reef, the Moon Stair and in the deep strata, and so on; all 22
  lineages have homes), then the **evolution stage by the region's own difficulty tier** (never your level), then the
  branch (each branch equally likely, so lineages with more branches are not more common), then, from stage 2, Holy or
  Demonic. In the starting regions 97 % are unevolved and the rest stage 1; stage 3 appears from tier 3, stage 4
  from tier 4 and stage 5 only from tier 5 (deep strata or late-game regions), where it is about 1 in 5,000.
- **How many.** At Standard about 5–8 % of the creatures from the merged lists; because areas also hold lairs, set
  pieces and other lists, about 2–3 % of all creatures in a generated area (roughly one cultivation monster every
  two areas near Joppa). Rare halves and Abundant doubles this; the stage mix never changes.
- **Factions.** Twelve hidden factions: spirit beasts, elemental spirits, flame spirits, frost spirits, the restless
  dead, dragonkin, the celestial host, the infernal host, the hive-knot, monster tribes, the devourers and anomalous
  spirits. Their default feeling toward everyone is neutral (no faction wars, no attacks on settlements); specific
  rivalries and kinships exist (flame and frost spirits are hostile, slimes and water spirits allied, monster tribes
  dislike snapjaws, ...). Holy forms also lean toward the celestial host and Demonic forms toward the infernal host,
  through the game's own weighted allegiance: Holy does not mean friendly and Demonic does not mean hostile. Your
  starting reputation: most are hostile (like wild beasts), elemental spirits, anomalous spirits and dragonkin are
  neutral, the celestial host is neutral. Reputation rises and falls by the game's normal rules; evolving does not
  change it.
- **As enemies.** Wild Monsters fight with a natural weapon and native mutations their AI can use (for example
  pyrokinesis or slime spit); higher stages are clearly stronger. They do not evolve, never use the evolution screen,
  organs, Dao Domains, laws or any player system, carry no random loot and leave no corpse, and give the game's normal
  experience (Always Award XP applies to them as to any creature).
- **Saves.** Existing saves work: areas generated from now on can hold cultivation monsters, and the new factions are
  added with their starting reputation when the save loads. Turning the option off stops new ones from being
  generated but does not remove existing ones. **A save that contains wild cultivation monsters needs this mod to
  stay installed.**

### Xuanhuan creature overhaul and sharper sprites

- **New art for all 958 forms** (2,648 frames, keys unchanged): each lineage has its own anatomy and grows through
  stages 0–5 by silhouette, markings, ornaments and elemental features (stage 4–5 crowns and rings); Holy forms add
  halo, cloud and pearl, Demonic forms horns, tatters and spikes, on the same creature; branches carry their own
  marks. The 936 evolution animations were regenerated from the new art with the unchanged generator.
- **Sharper sprites.** Character creation shows every species in its own colours with readable names (the dim,
  grey presentation was the game drawing every species in one grey; fixed here); the build summary icon and your
  Monster on the map keep their form colours at full health instead of turning white (the game's "HP colour"
  repaints the player white at full health; damage colours still show). With the Xuanhuan companion, tile images in
  menus and portraits are enlarged with nearest-neighbour steps instead of being blurred, and the high-resolution
  layer is point-sampled when shown at full size or larger.
- The companion's new creature and NPC art (556 creature tiles) is described in its own README; the new option
  *Xuanhuan creature and NPC artwork* (`OptionQebXuanhuanCreatureArt`, default Yes, in World and Tile Presentation)
  switches only that art. No Harmony patch is used; no existing option ID or value changed.

## What is new in 0.5.7

Two independent options under Options > Caves of Cultivation > **Interface and Information** (both
default on; the "Integrated Xuanhuan Experience" preset also switches them on). No gameplay rule,
quest, reward or item changes, and no Harmony patch is used.

- **Equipment comparison**: the inventory, pick-up and trade lists show a short tag after
  wearable or wieldable items, for example `[AV +2 DV -1 Wt -3#]`, `[Dmg +1 PV +1]`,
  `[free slot]` or `[same]`: green is better for you, red worse, grey neutral, and every entry
  keeps its sign and name. Looking at the item adds a fuller comparison. Only identified items are
  compared, only in a slot your current body can use, and only with statistics the item itself
  shows. Natural weapons are labelled as such. Nothing is equipped or changed to compute it.
- **Quest helper**: track up to 3 active quests and see their objectives in a small panel on the
  map. **Ctrl+O** (gamepad LT + left stick press) opens the tracker list (track, stop tracking,
  switch); **Ctrl+I** or a click on the panel header switches between the compact view and all
  objectives; on the Quests page, **Ctrl+O** (gamepad right stick press) tracks the highlighted
  quest. The panel shows only what your quest log shows: no hidden steps, locations or markers.
  The list of tracked quests is kept with your game (a small text value in the game's state), so
  each character and save has its own; removing the mod leaves it harmlessly unused.
- If Bright Qud is enabled with its own item comparison or quest banner, the matching helper steps
  aside.

## What is new in 0.5.6

Everything new is **optional**: after updating, the game looks and plays exactly as in 0.5.5 until
you switch something on (Options > Caves of Cultivation, or the "Integrated Xuanhuan Experience"
preset button). 0.5.6 stores nothing new in saves, and no Harmony patch is used.

- **Options category "Caves of Cultivation"** (formerly "Evolution Benchmark"), with `=== … ===` heading rows for
  Progression, World and Tile Presentation, Creature Indicators, Interface and Information, and
  Existing Visual Settings. Option IDs and your stored values are unchanged.
- **Always Award XP** (Progression, default off): a positive kill award that the game's tier
  scaling would round down to 0 gives 1 XP instead, for you and your companions. No other award
  changes, nothing is doubled, and level thresholds, skill points and evolution are unchanged.
- **World and Tile Presentation**: coloured ground instead of black, clearer remembered areas,
  drawn flames on burning things, and (with the Xuanhuan companion) a switch between the Xuanhuan
  tiles and the game's own tiles, animated tiles and visible NPC equipment. Caves and unlit areas
  stay dark; unexplored cells are never revealed.
- **Creature Indicators**: speech bubbles on merchants and named characters, health bars over hurt
  creatures, red and green rings under enemies and allies. Shown only for creatures you can see.
- **Interface and Information**: an Amber interface theme, explanations of abilities when pointed
  at or selected, mutation and skill explanations when looking, and key stats on Look/hover
  (With scanning / Always / Off).
- **Compatibility**: if Bright Qud or Always Award XP is also enabled, the matching Caves of
  Cultivation feature steps aside so nothing is drawn or awarded twice ("Show compatibility status"
  button). Neither mod is needed.

## What is new in 0.5.5

- **Skill points follow Intelligence.** A Monster now gains the same number of skill points on a
  level-up as the game itself gives: the Monster base of 25, plus 4 for each point of **base**
  Intelligence above 10 (minus 4 for each point below 10). Up to 0.5.4 every Monster got a flat
  25, whatever its Intelligence. See "Skill points" below.
- **Every cultivation cycle pays skill points.** After an evolution your level returns to 1. In
  0.5.4, climbing again through levels you had already reached gave no skill points. Now every
  level you gain gives skill points, in every cycle. Hit points and attribute points still come
  only once per lifetime level, as before.
- Nothing else changes: evolution requirements, the level-5 first evolution, the attribute gains
  (+2 main / +1 other), mutation and organ progression, skill costs, combat, cooldowns and enemies
  are the same as in 0.5.4. Saves of 0.5.4 load unchanged: your skill points, learned skills and
  attributes stay as they are, and the new rule applies from your next level-up. Nothing is
  awarded or taken away for earlier levels. No saved field was added.

## Skill points

Each time a Monster gains a character level it receives

    skill points = 25 + 4 x (base Intelligence - 10)

This is the game's own calculation (`Leveler.RollSP` in build 2.0.211.58) with the Monster base of
25 (Mutated Humans use 50 and True Kin 70). It counts every point of base Intelligence, not the
attribute modifier. Temporary bonuses and penalties (effects, equipment) do not count, as in the
base game. There is no minimum or maximum. A base Intelligence below 4 would cost skill points,
but no starting Monster has less than 10 and evolutions only raise attributes. Skills that add
skill points per level (for example the Tenfold Path's Yis, +30) add to this amount.

| Base Intelligence | Modifier | Skill points per level |
|---:|---:|---:|
| 10 | -3 | 25 |
| 12 | -2 | 33 |
| 14 | -1 | 41 |
| 16 | 0 | 49 |
| 18 | +1 | 57 |
| 20 | +2 | 65 |
| 24 | +4 | 81 |
| 30 | +7 | 105 |

- **Evolution raises later rewards.** Every evolution raises Intelligence by at least 1 (by at least 2
  when Intelligence is the main attribute of the branch). That gain counts from the next level-up:
  for example a Soul Elemental (Intelligence 15, 45 points per level) on an Intelligence branch has
  Intelligence 17 after its first evolution and gets 53 points per level after that.
- **The evolution itself gives no skill points.** Your skill points and learned skills are kept
  exactly; the level reset grants nothing, and a refused or cancelled evolution changes nothing.
- **Other permanent Intelligence increases** follow the base game. When base Intelligence rises
  above its highest value so far (for example by spending an attribute point on it), the game
  also pays the difference for the levels already gained in the current cycle: 4 x (levels
  above 1) for each new point.
- Each level gained gives its reward once, also when one experience award gains several levels.
  Saving and loading give nothing.

## What is new in 0.5.4

- **First evolution at character level 5.** All 72 first-tier evolutions (every primary branch of
  all 22 starters) now require level 5. Before 0.5.4 the two historical branches of the eleven
  original starters required level 4 and every other first evolution level 9. Every later
  evolution keeps its level (5/6/7/8 or 10/11/12/13 after the level reset); branches, forms and
  rewards are unchanged. A level-4 character that has not evolved yet on one of those 22
  historical branches now needs one more level; a level 5-8 character on any other branch becomes
  eligible at once.
- **Permanent attribute gains.** Every successful evolution, from the first transformation to the
  final ascension, permanently raises all six attributes: the destination form's main attribute
  by at least +2 and each of the other five by at least +1 (never less than the form's own
  authored gain). The main attribute is the branch's specialisation (the attribute its evolutions
  require). Gains go to base values, survive the level and mutation resets and saving and
  loading, are applied once per evolution, and a cancelled evolution grants nothing. They grant
  no attribute or mutation points. Existing saves keep their attributes; the rule applies to
  every evolution made from 0.5.4 on (nothing is awarded retroactively).
- **Evolution screens.** The preview, the confirmation and the Evolution page show the required
  character level (met, or how many levels remain), the remaining requirements, the main
  attribute and every permanent gain, with the main attribute highlighted.
- **Caves of Cultivation title screen.** Original title art replaces the "Caves of Qud" logo on
  the main menu while the mod is enabled; the layout and buttons are unchanged. Turn it off with
  Options > Caves of Cultivation, section Existing Visual Settings > "Title screen art", or disable the mod.

## What is new in 0.5.3

0.5.3 changes nothing in this mod except this README and the version in `manifest.json`: every file under `Code/`,
every XML file, every texture and the effect bus `QebFxBus` are byte-identical to 0.5.2, so rules, costs, formulas,
cooldowns, AI, evolution requirements and save fields are those of 0.5.2. The release is the optional effects mod
**QEB Celestial Effects 0.5.3** (`QebCelestialFx-0.5.3-UNVERIFIED.zip`), which redraws every effect of the bus with
one visual identity per element (25 matters, each its own shape, motion, colour ramp and residue), a motif layer for
signatures, Domains, ultimates and ascensions, status indicators, and a recipe for each of the 936 evolution
transitions. It reads the evolution lineage of the player through the public method
`XRL.World.Parts.QebInnateWeapon.Lineage` of this mod (present since 0.5.2; a read, nothing is changed). The visual
companion `qeb.visual.xuanhuan` stays 0.5.0. Rollback: extract the two 0.5.2 archives in place of the 0.5.3 ones.

## What is new in 0.5.2

0.5.2 adds `Code/QebFxBus.cs`, a small event bus: when an attack lands, a technique resolves, a Dao Domain
opens, beats and closes, an ultimate gathers and strikes, a passive aura shows, a summon appears or vanishes, or a
form evolves, the mod announces it as plain data. The optional mod **QEB Celestial Effects**
(`QebCelestialFx-0.5.2-UNVERIFIED.zip`, mod ID `qeb.fx.celestial`) listens and draws these moments as
resolution-independent shader effects through the Workshop mod Qud Shader Library. While it draws an event, the
matching pixel effect of this mod is not drawn; for everything it does not draw, and whenever it is absent,
disabled or cannot draw, this mod's own effects play exactly as in 0.5.1. The bus changes no rule, consumes no
random number and stores nothing in saves: a character can be played with or without the effects mod and saves
load either way. 37 of the 50 code files of 0.5.1 are unchanged; 13 got guarded calls to the bus.

### With the celestial effects (optional)

Subscribe to or install **Qud Shader Library** (Workshop item 3822020203, by realmt; not part of this package and not
redistributed here), then extract `QebCelestialFx-0.5.4.zip` so that
`Mods/QebCelestialFx/manifest.json` sits next to this mod's folder, enable all three mods and restart. Options
under "QEB Celestial Effects": master switch, Full / Reduced / Off, intensity, quality tier, flash limiter, and a
switch per effect group. See that mod's README.

## What is new in 0.5.1

In 0.5.0 organ training could be reached on the Evolution page only through its list view
(Ctrl+T), and innate weapon tempering only through Inventory, then Ctrl+E. Both were easy to
miss. The Evolution page (character sheet, last tab) now has three sections under its header,
as clickable tabs and as keys:

- **Evolution** (Ctrl+1): the evolution tree and its list view, as in 0.5.0.
- **Natural Weapons** (Ctrl+2): every innate weapon of your body with its icon, realm and tier
  (0 to 10), the tier you can reach at your stage (twice the stage), refinement held and the
  cost of the next tier, current damage, penetration and to-hit, the element rider, a table of
  the real values of the next tier, the requirements still unmet, how refinement is earned, and
  the action **Temper**. All innate weapons share one tier and are tempered together. At stage 0
  the cap is 0, so the section says that the first evolution opens tempering.
- **Organs** (Ctrl+3): every organ you own with its icon, base rank and effective mastery as two
  separate bars (evolution returns the base rank to 1; trained strength is kept as mastery),
  the rank you can train to at your level, OMP held, the cost (1 OMP and one action), the next
  rank's values, techniques unlocked and upcoming, the requirements still unmet, and the action
  **Train**. Organs you do not own are never listed.

Select a row, then select again (or click the action button) to act. The header shows OMP and
the innate weapon tier at all times, and a tab says when something is ready ("N OMP to spend",
"ready to temper"). Both actions call the 0.5.0 operations unchanged: same costs, same limits,
same refusals. Key hints follow your keyboard layout (on AZERTY the digit row shows as & é ").
No gamepad binding is provided for the three sections; the tabs can be clicked. Inventory, then
Ctrl+E, still offers the same two actions. Saves of 0.5.0 load unchanged; nothing new is stored.

## What is new in 0.5.0

The eleven parts of the 0.5.0 work (A to K), as built. Nothing below has been tried in ordinary
play by a person; what the automated tests covered is listed at the end.

**A. Natural weapon progression.** Penetrating hits with your own natural weapon earn
refinement (at most 2 per game turn, at most 40 per visit to a zone; hits on followers earn
nothing). Inventory, then Ctrl+E, offers "Refine innate weapon". Tempering costs 10 + 10 x the
tier in refinement and one action. Tiers run 0 to 10, capped at twice your stage, so a starter
cannot temper. Tiers raise damage die, penetration and hit bonus; from tier 2 fire and devil
forms add Heat, ice forms Cold and wind forms Electric damage; handless forms gain extra
damage and penetration. The weapon keeps its tier through evolution and is never created or
duplicated as an item.

**B. Eight new lineages.** Ghost, Hivemind, Lesser Void, Time, Space and Soul Elemental, Kirin
Hatchling and Draconic Hatchling bring the starters to 22, each with its own body, fixed
starting abilities and natural attack. Ghost, Hivemind and the four elementals have three
primary branches; Kirin seven (Flame, Tide, Loam, Verdant, Aurous, Thunder, Frost); Draconic
five (Flood Jiao, Torch Dragon, Winged Rain Dragon, Coiled Earthbound Dragon, Abyssal Sea
Sovereign). Each branch has five transformations and Holy and Demonic ascensions.

**C. Stronger abilities, permanent mastery.** See "Evolution and organs". Cooldowns are
unchanged, and mental attacks go through the game's psionic contest, so mental armour counts.

**D. Collateral damage, E. extreme temperatures.** Techniques declare whom and what they can
affect; evolved Fire and Ice forms climb hotter and colder ladders. See "Domains, collateral
and heat".

**F. One animation per transition.** Each of the 936 transitions has its own sequence, drawn
from origin, destination, stage, affinity and alignment. It plays after a successful evolution
only and can be skipped.

**G. Visual overhaul.** Provided by the optional companion mod, not by this mod.

**H. Text.** The 372 historical Holy and Demonic forms (and the primary lanes of Angel, Devil
and Taotie) have new descriptions of what the creature is like, with no rules in them.
Technique, organ and Domain texts keep their rule wording; base-game object text is unchanged.

**I. Area previews, J. evolution tree, K. circular Domains.** See the sections below.

## Evolution and organs

The 22 starters are Slime, Goblin, Kobold, Skeleton, Snake, Lesser Water, Wind, Fire, Earth, Ice
and Gravity Elemental, Angel, Devil, Taotie and (new) Ghost, Hivemind, Lesser Void, Time, Space
and Soul Elemental, Kirin Hatchling and Draconic Hatchling. Together they have 72 primary
branches, 144 Holy and Demonic ascension paths, 958 forms and 936 transitions.

Press **Tab**, navigate the native status pages and select **Evolution**. The page shows a
tree of the lineage. Each form is an icon in a lane: primary ("-"), Holy ("^") or Demonic
("v"), so colour is never the only cue. States are current (@), completed (+), available (>),
locked (#) and sealed (x: branches your permanent route has left). A boxed "!" on an edge marks
an irreversible ascension. With more than three first-rank branches (Kirin 7, Draconic 5) only
the selected branch is open; the others fold to a head labelled "(+N)" that unfolds on selection.

Arrow keys move between forms and pan; dragging pans; the mouse wheel and the + and - keys zoom
in steps of 1, 1.5, 2 and 3. **Ctrl+T** toggles tree and list views, **Ctrl+G** fits the whole
tree, **Ctrl+R** returns to your current form and **Ctrl+B** plays the evolution leading into
the selected form without changing anything. The detail pane shows requirements, stat and HP
changes, anatomy change, organs and techniques gained, the Domain and retained mastery.
Inspection never commits. To evolve, select an available form, choose the action, then "Review
evolution", then "Become"; a click within half a second of the review opening is ignored. Organ
training has its own section since 0.5.1 (Ctrl+3) and, with heritage attunement, also stays in
the list view. Gamepad operation is not verified.
Inventory (I), then Ctrl+E, still opens the classic recovery menu with the same rules.

Monster starting organs and abilities are fixed. Normal leveling awards organ mutation points
(**OMP**); native mutation points (**MP**) cannot buy new Monster mutations. OMP trains an
already owned eligible organ, one point per rank, subject to native caps. Ordinary Mutated Human
purchasing retains its native behavior. Evolution rechecks live requirements at confirmation.
Inspection and cancellation are free; evolution is permanent and commits the branch.

**What resets and what is kept.** After evolution the displayed character level is **1**, XP
**0**, mutation ranks **1**, and unused OMP is forfeited, as before. New in 0.5.0: each organ
also keeps a recorded retained mastery M, and its power uses effective mastery
E = min(10 + 2 x stage, M + rank - 1). Evolving never lowers E, and the stage cap bounds it, so
evolving repeatedly does not farm power. The game limits the working rank of a mutation by
character level, so right after an evolution (level 1) a newly bought rank does not yet raise
E; it is not lost, and is added to M at the next evolution. The organ description reads, for
example, "Rank 1 | Effective mastery 7 (6 retained)". Characters from older versions
get their mastery credited once, from their evolution history, for organs they already own.
Identity, skills, possessions, compatible equipment and world state remain. Wounds remain
proportional. Retained abilities keep their identities; new grants start on cooldown. Lifetime
reward records prevent repeated HP and AP rewards; skill points are
awarded on every level-up of every cycle (since 0.5.5, see "Skill points"). Unsupported anatomy is rejected.
Recovery journal errors block further evolution; preserve the save and log and report it.

**Scaling.** Each ability family has its own curve; there is no global multiplier. Signatures and
supports grow with stage and mastery; Domains, ultimates and passive auras with mastery; status
strength, penetration, targets and reach have bounded terms of their own. A stage-5 signature
does about 3.6 to 3.8 times a stage-1 signature's damage per target at typical mastery. These
are design targets, not measured balance. Mental attacks roll the game's psionic contest with
attack bonus max(Ego modifier, min(E, 2 + 2 x stage)) + stage/2 against native mental armour.

## Holy and Demonic ascension

At every Stage-1 form the menu offers **Continue** (the primary branch), **HOLY** or **DEMONIC**
ascension. Ascension is permanent: later primary forms of that branch become unavailable and
the review shows an IRREVERSIBLE warning. Your Stage-1 organ is kept but frozen at Stage 1.
Each ascension grants a **law organ** whose Stage 2 adds a signature and a support technique,
Stage 3 its Domain, Stage 4 develops the Domain, and Stage 5 adds the ultimate, the Enhanced
Domain and a passive toggle. Gates: level 5/10/11/12/13 for stages 1-5 (stage 1 was level 9 before 0.5.4), rising core-organ and
branch-organ ranks, a rising primary stat, and Tactics at stages 2 and 4. **Holy** laws place
judgment marks that later Domain beats sentence; **Demonic** laws sign debts that later beats
rupture. Marks, debts and tokens are transient and never saved. Taotie laws turn incoming damage
into typed tokens (at most one per beat, three held). The 22 historical non-Apex branches offer
an opt-in **Attune heritage organ** entry at rank 3 or later (one turn, no OMP, no reset).

## Apex cultivation branches

The third branch of the eleven original starters is an Apex cultivation path (for example Snake
to Floodwyrm Apotheosis), with level 5/10/11/12/13 gates (stage 1 was level 9 before 0.5.4), rising organ ranks and Tactics at
transformations 2 and 4. It grants a cultivation organ and signature technique (1), a support
(2), the Dao Domain (3), its development (4), and the ultimate, Enhanced Domain and **Dao Domain
- Passive** toggle (5). Cancelling a picker is free. An ultimate is telegraphed and resolves
after your next action; cast inside your own Domain it consumes the Domain once.

## Domains, collateral and heat

**Domains (changed from 0.4.0).** Every Domain is a disc centred on you. The picker only chooses
the facing of the pattern drawn inside it. The 0.4.0 escape gaps and safe cells are gone: the
whole disc is Domain ground. Radius by stage: 6 (Stage 3), 8 (4), 10 (5), 13 (Enhanced Stage 5).
Targets per beat: 32 / 48 / 72 / 96; beats: 6 / 8 / 10 / 12. Pattern cells take full or
heightened damage; plain Domain ground takes less (75 percent for law Domains, 50 for Apex).
Each beat strikes a creature once, plus at most one lineage-law consequence. Zones are 25 rows
high, so the largest discs are clipped. Anchored Domains lie dormant when you are more than max(8, radius + 2)
cells away; Time, Space, Soul and Gravity Domains follow you. A Domain ends on death, zone
change or load, and evolution is refused while one is active. The passive toggle is OFF by
default, saved with the character, shows `[ON]`, `[OFF]` or `[SUSPENDED]`, and follows you as a
radius-5 aura (base cap 4 targets, rising with mastery). Standalone ultimates reach 9 cells,
Domain-assisted ones 15. Gamepad operation of the toggle is not verified. All of these are
design values awaiting balance testing.

**Collateral.** Each technique declares a policy: Indiscriminate (everyone but you),
Discriminating (not allies), Precise (only what you chose) or Protective (allies), and the
terrain it may damage (none, plants and furniture, ordinary walls, natural rock). Large
Domains and heat auras are Indiscriminate by default, so followers, neutrals and owned
property in range can be hurt; the picker marks them and asks a second time (default No) before
you strike a friendly or neutral creature. Creatures that are important to the world (quest
characters and the like), engine objects, zone-edge walls and named heritage structures are
protected from destructive effects; walls are never deleted, only damaged natively.

**Heat.** Starting Fire and Ice forms still rest at 100T and -100T. Evolved Fire forms follow a
ladder of effective temperature in kelvin (3,500 K at the end of a primary path, 6,000 K for the
Holy and 8,000 K for the Demonic ascension, above the surface of the sun at 5,772 K). Ice
ladders end at 40 K, 2 K and 0 K. Kirin Flame and Frost and the Torch Dragon (day and night)
have their own ladders. The owner is protected from their own temperature, but opposing attacks
still push the body back and weaken the aura. Nearby creatures, plants, liquids and ignitable
objects react by native rules, in steps and within per-turn budgets. The aura reaches 1, 2, 3, 4
and 6 cells at stages 1 to 5 and falls off steeply with distance: in the test a creature two
cells from a 6,000 K body burned, while a plant five cells away warmed without catching fire.
Cold wounds only what stands beside you; farther creatures are chilled and slowed.

From Stage 1 the form has a toggle, **Contain Heat** (Fire) or **Still the Cold** (Ice). While
it is on the body returns to about 100T or -100T and the aura stops. **Use it in settlements:**
the aura is Indiscriminate, and in the test an uncontained Stage-1 Fire form burned a village
warden, who turned hostile at once. Liquid cannot stay on an evolved, uncontained body: blood,
water and the like boil, burn or freeze off within a turn (the log says so), and deep liquid
cools or warms it less than it would an ordinary creature. Contained forms and starters get wet
and are cooled as any creature is.

**Area previews.** The picker marks each cell with a glyph and colour: guaranteed (square),
secondary risk (bullet), collateral (!), obstructed (#), invalid (x). Keys: arrows or numpad
move, Tab jumps to the next visible hostile, Enter, Space or F confirm, Esc, NumPad5 or right
click cancel; the mouse moves the cursor. Previewing and cancelling cost no energy or
cooldown. With reduced motion nothing blinks. Gamepad operation is not verified.

## Reserves

Auspice and Portent (Kirin, up to 5 each), Pearl (Dragon, up to 10), Brood (Hivemind) and the
Charge, Drops, Edge, Hoard and Years of particular techniques are reserves. Gains as built: a
Primary or Holy Kirin gains 1 Auspice at the end of every 8th turn (6th for Holy) in which it
harmed no creature that is not hostile to it, loses 2 for such harm, and gains 1 per kill of a
hostile, non-trifling creature; helping an ally with a technique gives Auspice (at most 3 per
cast). A Demonic Kirin from rank 2 turns held Auspice into Portent, gains it by harming and
killing, and loses 1 per 6 quiet turns. A Dragon gains 1 Pearl per natural-weapon hit (one per
turn) and per kill. Hivemind Brood grows from folded corpses and the comb. Loading or evolving
no longer grants reserves.

Techniques that state a boon bought with a reserve ("Spend 1 Auspice for 2 more cells") pay for
it when the cast commits, only when you hold enough; a refused cast costs nothing, and the
message log says what was spent. Of 51 such boons on 49 techniques, 32 are active, 3 are
partly active and 16 are NOT active: those say so at the end of the technique text and are
never charged. The option **OptionQebSpendReserves** turns spending off for your character.
Not built: Auspice loss for destroying plants, the "hunger event", Ravenous, stage-based caps.

## Elemental movement and physiology

Fire, Ice, Wind and Gravity use **Fly (elemental hover)** through native flight, with the native
surface, underground, landing and shaft restrictions; do not assume unrestricted flight or
immunity to falling. Water swimming is not general drowning immunity. Elementals have handless
bodies; use only anatomy-compatible equipment. Slime digestion keeps native food and illness
risks. Earth Burrow attacks an adjacent visible natural rock wall (Shale, Sandstone, Limestone,
Marl, Halite, Gypsum, Black Shale, Coral Rag, Basalt, Granite; harder rock may resist) with
native melee rules and now uses the area picker; cancelling is free. Owned, important, quest
or indestructible walls, zone boundaries, creatures, doors and vertical passages are rejected.

## Options

Since 0.5.6 every option is under Options > **Caves of Cultivation** (sections Progression, World and
Tile Presentation, Xuanhuan World Identity (0.6.1), Living Cultivation World (0.6.0), Creature Indicators, Interface and Information, Existing Visual Settings), except
reduced motion, which stays under Accessibility. The companion's five checkboxes (high-resolution
tiles, smooth tiles, overhauled walls, themed frames, brush titles) are in Existing Visual Settings.
QEB Celestial Effects 0.5.4 keeps its own category. The full list with defaults is in the 0.5.6
release's OPTIONS_CATALOGUE.

- **OptionQebReducedMotion** ("reduced motion for evolution sequences"; Accessibility; default
  No): replaces the animated evolution sequence with one still frame and a message-log summary.
  The game's "Disable most tile-based flashing effects" and "Disable all idle tile-based
  animations" options have the same effect.
- **OptionQebSpendReserves** ("techniques spend Auspice, Portent and other reserves for their
  boons"; section Progression; default Yes): when on, a technique pays for its boon
  whenever you hold enough. Turn it off to keep your reserves, and on again before the technique
  you saved them for. Other creatures always spend. The options screen was not inspected.

- **OptionQebWorldMonsters** ("Cultivation monsters in the world"; section Living Cultivation World; default Yes)
  and **OptionQebWorldMonsterDensity** ("Cultivation monster frequency"; Rare / Standard / Abundant; default
  Standard): see "What is new in 0.6.0". Both act on areas generated from then on.
- **OptionQebXuanhuanCreatureArt** ("Xuanhuan creature and NPC artwork"; section World and Tile Presentation;
  default Yes; needs the Xuanhuan companion and its tiles option): the companion's art for people and creatures.
- **OptionQebXuanhuanItemArt** ("Xuanhuan item artwork"; 0.6.1; section World and Tile Presentation; default Yes;
  needs the Xuanhuan companion and its tiles option): the companion's art for items. **OptionQebPlayerEquipment**
  ("Player equipment"; 0.6.1; default No): your own worn armour and held weapons drawn on your character.
- **OptionQebXuanhuanItemNames** and **OptionQebXuanhuanCreatureNames** (0.6.1; section Xuanhuan World Identity;
  default Yes): see "What is new in 0.6.1"; they take effect within one turn and are never saved with a game.

- **OptionQebTitleScreen** ("Title screen art"; section Existing Visual Settings; default Yes): shows the Caves of Cultivation title on the main menu. Turn it off to
  see the original Caves of Qud title again; disabling the mod has the same effect.

## Save, backup, rollback and removal

Use **Escape → Save and Quit**, acknowledge the saved message, fully exit Qud, restart with the
identical savepath and Continue. Before replacement or disabling, close Qud and copy the
**entire profile** to a new backup folder. Keep the matching mod ZIP and checksum with it. A
mod-directory backup alone does not back up saves.

Monster saves, and since 0.6.0 any save that contains wild cultivation monsters or the new factions, depend
on these C# types and definitions. Disabling or removing the mod does not
convert a Monster into an ordinary genotype. Missing-mod warnings or load failure are possible.
Do not force-load and overwrite the only dependent save. Cancel loading, close Qud, restore or
re-enable the exact matching version and restart; if needed restore the complete profile backup
to a separate path and launch that. Removing the mod can leave innate-weapon marks on weapons.

For manual replacement, move only the existing `Mods/QudEvolutionBenchmark` folder to a unique
backup location, install the verified replacement, then verify hashes. For rollback restore that
entire mod folder while Qud is closed. Never merge old and new files. For uninstall disable this
mod, close Qud and remove only its mod folder after backing up. Archive dependent saves with
the exact version or retire that profile. Keep unrelated mods and saves untouched. Steam Workshop
publication is not part of this release.

**Older saves.** No saved class changed its fields; new state is kept as extra properties and
new parts, and the design expects 0.4.0 saves to load. Loading a 0.4.0 or older save has NOT
been tested in 0.5.0. Saves made with 0.5.0 should not be loaded under older versions. By
design an active Domain, marks and pending time-technique packets are not saved, so a blow held
back by a time technique is cancelled by saving and loading. No migration from v0.1 or
pre-OMP v0.2 saves.

## Compatibility, evidence and known limits

New characters on build 2.0.211.58 are the supported target (0.5.0-0.5.3 were prepared on 2.0.211.57). Some status-screen or mutation
mods may conflict. No future-build or broad third-party guarantee.

**Evidence, all automated.** (1) An engine probe on game objects: 3,215 checks pass, 0 fail,
including that all 958 forms survive serialization and all 936 transitions are distinct. (2) A
native sweep of all 205 law profiles in the running game on synthetic arenas, with diagnostic
setup (evolutions forced, fixtures spawned by the test): 1,973 pass, 1 fail, 101 not run. The
log of that run has one error line, raised by the game when a dying test creature dropped a
base-game item that destroys itself on unequip. (3) Trials of natural weapons, retained mastery
and heat on a real character with test fixtures: tiers 0 to 2 with their costs, the stage cap,
the element rider, mastery kept through five evolutions, Fire at 1,300 K and 6,000 K, Ice at 0
K, containment. They found and led to the repair of a pop-up interrupting play and of liquid
quenching a fire form. (4) Save and reload across two game processes, six runs: four came back
identical line for line (among them reserves in flight, and a tempered weapon with heat
contained), one differed in one line by one hit point, and one found reserves growing on every
load, which was repaired and re-run clean. (5) Interface tours at 800x600, 1280x720 and
1920x1080. (6) Both release archives started in empty profiles (see `PACKAGING.md` in the review
documents). None of this is ordinary play, and no human or controller testing has been done.

**Known limits and NOT VERIFIED.**
- Performance: the sweep failure is one full memory collection of about 890 ms inside a
  measured Domain beat (target maximum 50 ms). It fell into one of four measured fights in the
  last run and into all four in the run before; a collection forced with no mod code running
  takes the same 880 ms in that process. Beats without a collection: 95th percentile 1.2 to
  4.0 ms, maximum 7.5 ms with 24 hostiles. The pause in an ordinary session is not known; no
  comparison with 0.4.0 yet. Start-up to the main menu took about 121 s with this mod alone,
  131 to 158 s with the companion.
- Not active: 16 reserve boons (above). Still open: some techniques whose text may not match
  behaviour (the Ghost veil barrier cell count, one Hivemind mother strike, Draconic rain push
  on open ground, derived heals of two techniques); 101 sweep techniques with no legal target
  in the arena; several healing, reflection, armour-eating and burning paths never observed.
- Not tested: natural-weapon tiers 3 to 10 and the pace of earning them; the "Refine innate
  weapon" menu entry itself (the same rule was run through a test call); heat in water, lava or
  a crowded zone; plants igniting; the Demonic fire ladder; ordinary play of collateral and
  Domain fights; the options screen; the file browser; any controller; loading with the mod
  disabled.
- Cold wounds only creatures beside the owner, even at 0 K; farther ones are slowed. Whether
  that is enough is a balance question left open.
- Gravity Orbit Shield can show an earlier unmitigated damage number before the correct
  absorption message. Status-root recreation, original-body replacement and mid-transaction
  crash recovery have incomplete evidence; Inventory/Ctrl+E remains the recovery route. At
  800x600 form names in the tree are cut with an ellipsis; zoom in.
- Art not finished: Moon Stair tiles, some glyph cells, fence pieces, Holy-lane polish.
  Balance of Domains, scaling, reserves and heat was not play-tested.

Report bugs with game build, mod version and ZIP SHA-256, species and form, input device,
steps, expected and actual behavior and screenshot or log references. Remove private
information; do not share personal saves without consent.

## License and attribution

Code/data/docs: MIT. Original artwork: CC0 1.0. See LICENSE.md. All runtime art is original
project work; no proprietary game assemblies, vanilla graphics, personal saves, controllers,
third-party assets or external dependencies are distributed. The companion's two fonts, and
its map glyph sheet drawn from one of them, are under the SIL Open Font License 1.1. Title and author attribution remain Qud Evolution Benchmark
contributors.

## Changes

0.6.1 Xuanhuan Arsenal and World Identity: cultivation-world names for 1,056 items and 454 creatures and 834
rewritten item descriptions (shown only, never saved; two options); with the companion, original art for 609 item
texture keys and visible equipment on the player, NPCs and humanoid Monster forms; four new options in the Integrated
preset. No blueprint, population, faction or catalogue file changed.

0.6.0 Living Cultivation World and Xuanhuan Creature Overhaul: wild cultivation monsters for all 958 forms
through native population tables, with habitat, stage-by-region-tier, branch and alignment selection, twelve hidden
factions and two options; new art for all 958 forms and regenerated evolution animations; species colours and
readable names in character creation; the player Monster keeps its colours at full health; player and summon
blueprints excluded from the game's dynamic encounter tables.

0.5.7 Equipment Comparison and Quest Tracking: equipment comparison tags and Look block; quest helper.

0.5.6 Visual Integration and Quality of Life: Caves of Cultivation options section, presentation features, Always
Award XP option, Amber theme.

0.5.5 Intelligence-based skill points.

0.5.4 Caves of Cultivation: first evolution of all 72 primary branches at character level 5
(later levels unchanged); every evolution permanently raises all six attributes (main attribute at
least +2, the others at least +1); requirement and gain display on the evolution screens; original
Caves of Cultivation title screen with an option to turn it off; public name Caves of Cultivation
(internal IDs unchanged).

0.5.3 Elemental Animation: README and manifest version only; the code and data of this mod are
those of 0.5.2. The visual overhaul is in the optional effects mod QEB Celestial Effects 0.5.3.

0.5.2 Celestial Shader Effects: effect bus (`QebFxBus`) for the optional effects mod; guarded
calls in 13 files; no rule, cost, formula or save field changed.

0.5.1 Cultivation Training Interface: sections Evolution, Natural Weapons and Organs on the
Evolution page; innate weapon tempering and organ training reachable there with full
information; seven original weapon icons; no rule, cost or formula changed.

0.5.0 Transcendent Evolution: eight new starters (22 in all; 72 primary branches, 144 ascension
paths, 958 forms, 936 transitions); natural weapon tempering; retained mastery and per-family
ability scaling; collateral policies; temperature ladders; 936 unique evolution animations;
icon evolution tree; area-preview picker; circular player-origin Domains; reserve spending and
the option `OptionQebSpendReserves`; rewritten text for 372 forms; optional companion visual
mod `qeb.visual.xuanhuan`. Safe cells removed from Domains.
0.4.0 Celestial and Demonic Ascension: Angel, Devil and Taotie starters (three primary
branches each); Holy and Demonic Stage-2 forks on all 42 primary branches (84 ascensions,
560 forms, 546 transitions); law organs with signature, support, player-origin Domain with
lineage governing laws, Stage-5 ultimate, Enhanced Domain and passive toggle; opt-in
heritage attunement for the 22 historical non-Apex branches; additive save migration;
5,909 new original PNGs, all earlier PNGs unchanged.
0.3.1 Dao Domain Modes: all Dao Domains originate from the player's tile (facing-only
picker); new Enhanced Domain and enhanced Domain-assisted ultimate at transformation 5;
new `Dao Domain - Passive` native toggle at transformation 5 (default OFF, saved
preference, suspended during Domain/ultimate). No catalog, branch, form, transition,
technique GUID, cooldown or PNG changes.
0.3.0 Apex Cultivation Expansion: third (Apex) branch per starter with cultivation
organs, four techniques, Dao Domains and ultimates.
