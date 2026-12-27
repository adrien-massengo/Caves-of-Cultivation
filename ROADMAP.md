# Caves of Cultivation — Development Roadmap

Caves of Cultivation is being developed into a comprehensive Xuanhuan cultivation experience: after the Monster
evolution, Dao Domains and living cultivation world of the current releases, the next versions add spiritual hunting,
cultivation combat for wild monsters, cultivation societies, a Xuanhuan world identity, a cultivation economy and,
finally, cultivation sects.

> **This roadmap describes planned development.** Individual features may change, be adjusted or be rebalanced while
> they are implemented, and **no release dates are promised**. A checked box means the feature has shipped in a
> release. Released versions are on the [Releases page](../../releases).

Current release: **1.2.1** (Body Cultivation; 0.7.1 and 0.6.3.1 were intermediate corrective releases). 0.6.1.5 and its hotfix 0.6.1.6 were compatibility
releases for the game's Diaspora update; they added no roadmap feature.

| Version | Release | Status |
|---|---|---|
| 0.6.2 | Spiritual Hunting | **Released** |
| 0.6.3 | Cultivation Combat AI | **Released** |
| 0.6.3.1 | Combat Safety and Reliability | **Released** (intermediate corrective release) |
| 0.6.4 | Cultivation Societies | **Released** |
| 0.6.5 | Xuanhuan World Identity | **Released** |
| 0.7.0 | Cultivation Economy | **Released** |
| 0.7.1 | Cultivation Professions and Economic Rebalancing | **Released** (intermediate release) |
| 0.8.0 | Cultivation Sects | **Released** |
| 0.8.1 | Final Integration and Reliability | **Released** (intermediate release; no new objectives) |

## 0.6.2 — Spiritual Hunting

Status: **Released** · Builds on: 0.6.1

- [x] Corpses or remains for wild cultivation monsters.
- [x] Beast cores and equivalent spiritual cores.
- [x] Lineage-specific spiritual materials.
- [x] Hunting rewards that depend on the monster's affinity and evolution stage.
- [x] Hunting increasingly evolved monsters becomes progressively more rewarding.
- [x] Balanced drop chances and rarity (provisional until the release has been play tested by people).
- [x] New materials work with the existing inventory, trade and item displays.
- [x] Original Xuanhuan-themed icons, names and descriptions for the new materials.
- [x] Wild monsters stay as rare as before; no reward duplication or farming exploits.
- [x] The material foundation for the future cultivation economy.

See [docs/SPIRITUAL_HUNTING.md](docs/SPIRITUAL_HUNTING.md). Nothing consumes the new items yet.

## 0.6.3 — Cultivation Combat AI

Status: **Released** · Builds on: 0.6.2

- [x] Wild cultivation monsters use lineage-specific combat techniques.
- [x] Suitable elemental and supernatural abilities.
- [x] Natural-weapon and organ abilities where the game supports them.
- [x] Intelligent ability selection, targeting and cooldowns.
- [x] Evolved monsters that can raise Dao Domains.
- [x] Sufficiently advanced monsters that can use ultimate techniques.
- [x] Celestial Effects animations for monster cultivation abilities.
- [x] Higher-stage encounters become increasingly dangerous and distinctive.
- [x] Monsters never use player-only screens or progression.
- [x] Fair counterplay, good performance and balance (balance provisional until human play testing).

See [docs/CULTIVATION_COMBAT.md](docs/CULTIVATION_COMBAT.md).

## 0.6.3.1 — Combat Safety and Reliability

Status: **Released** · Builds on: 0.6.3 · An intermediate corrective release; it does not change the milestones below.

- [x] A visual-effect failure after a committed technique no longer lets the creature take another action.
- [x] Wild casters harm only creatures hostile to them, re-checked at every point of harm (direct, area, Domain, ultimate, lingering effects).
- [x] Hardened automated game-test harness.

## 0.6.4 — Cultivation Societies

Status: **Released** · Builds on: 0.6.3

- [x] Cultivation factions become visible and discoverable.
- [x] Richer relationships between cultivation factions and the factions of the base game.
- [x] Cultivation factions in the game's reputation screen.
- [x] Reputation gains and losses with cultivation factions.
- [x] Water rituals and other faction interactions where suitable.
- [x] Faction-specific dialogue and social interactions.
- [x] Relationships between Monster players and cultivation factions.
- [x] Meaningful Holy and Demonic faction interactions.
- [x] Settlements stay stable; no uncontrolled faction warfare.
- [x] The social foundation for future cultivation sects.

See [docs/FACTIONS.md](docs/FACTIONS.md). Interpretation: "settlements stay stable" means no society has any feeling about a settlement faction and nothing in this release touches a settlement; the sect foundation is data only (`Societies.xml`).

## 0.6.5 — Xuanhuan World Identity

Status: **Released** · Builds on: 0.6.4

- [x] Thematic Xuanhuan names for locations and regions.
- [x] Thematic settlement names and titles where appropriate.
- [x] Rewritten environmental descriptions.
- [x] Redesigned world-map artwork with a coherent cultivation-fantasy identity.
- [x] Better thematic presentation of significant landmarks and environments.
- [x] Consistent with the existing creature and item names.
- [x] Important proper names and quest references kept where needed.
- [x] World generation and save compatibility unchanged.
- [x] Options to keep the original presentation.
- [x] Consistent with the existing Xuanhuan artwork and interface themes.

## 0.7.0 — Cultivation Economy

Status: **Released** · Builds on: 0.6.2, 0.6.4 and 0.6.5

- [x] A meaningful spiritual-resource economy.
- [x] Practical uses for beast cores and lineage-specific materials.
- [x] Spiritual herbs and alchemical ingredients.
- [x] Alchemy and pill refinement.
- [x] Cultivation elixirs and spiritual medicines.
- [x] Cultivation treasures and rare spiritual artifacts.
- [x] Artifact and equipment refinement.
- [x] Meaningful links between material rarity, refinement and power.
- [x] Cultivation resources in merchants, trade and exploration.
- [x] Resource sinks and progression requirements.
- [x] Original Xuanhuan-themed artwork, names and descriptions for the new content.
- [x] Existing progression preserved; no exploitable economic loops.

## 0.7.1 — Cultivation Professions and Economic Rebalancing

Status: **Released** (intermediate corrective release of 0.7.0; it adds no milestone of its own)

- [x] The 0.7.0 rule that kept every craft unprofitable is removed.
- [x] Alchemists, artifact makers, equipment refiners and independent artisans can earn within the game's own trade rules.
- [x] A profitability ledger classifies every formula and refinement layer (commercially viable, conditionally viable, primarily personal-use).
- [x] Merchant stock adjusted; duplication, rollback, cap and save protections kept and re-tested on the real game.
- [x] Two 0.7.0 edge cases fixed (weapon damage on refinement revert; boon replacement order).

## 0.8.1 — Final Integration and Reliability (intermediate release)

Status: **Released** · A corrective and verification release for 0.8.0; it adds no objective and no feature (see [CHANGELOG](CHANGELOG.md)).

## 0.8.0 — Cultivation Sects

Status: **Released** · Builds on: 0.6.3, 0.6.4, 0.6.5 and 0.7.0

A checked box means the feature has shipped. Checked boxes marked *(partly observed)* shipped, but a part of them has been compiled and reviewed and not yet seen in play; [KNOWN_LIMITATIONS](docs/KNOWN_LIMITATIONS.md) lists exactly which.

- [x] Cultivation sects with distinct identities and philosophies (seven houses, each with its own people, trial, hall and art).
- [x] Orthodox, demonic and independent cultivation organizations (three, two and two).
- [x] Sect territories and regional influence *(confirmed in 0.8.1: patrols and influence away from the seat were seen in play)*.
- [x] Sect disciples, elders, masters and other roles (warden, disciples, steward, elder, master per house).
- [x] Sect membership and reputation (one house at a time; leaving costs standing; rivals react once).
- [x] Sect ranks and advancement (four ranks, two for the hermitage; merit, standing and a trial assignment).
- [x] Sect-specific interactions, services and progression (assignments, hall purchases, tutelage, infirmary, trade).
- [x] Hidden realms and spiritual sanctuaries (four, entered through golden gates; the way back is always open) *(0.8.1: the Azure Sword Tomb and the Nine Springs Hollow were entered, left, and one was reloaded after a full restart)*.
- [x] Rare cultivation treasures and opportunities in hidden realms (four relics, finite caches).
- [x] Legendary cultivation encounters *(0.8.1: the Mother of Nine Springs' telegraphed technique was seen in play)*.
- [x] Sects tied into factions, combat, hunting and the economy.
- [x] Player freedom and Monster evolution preserved (joining is optional, nothing grants or removes a mutation).
- [x] An interconnected cultivation world without compromising game stability *(no native world generation is replaced; see the limitations)*.

<!-- BEGIN CYCLE-HC -->
## Human Cultivation roadmap (planned)

Next: a playable Human Cultivator path beside the Monster evolution, built up over the milestones below. Only the milestones marked Released have shipped; the rest is planned and may change.

| Version | Release | Status |
|---|---|---|
| 0.8.2 | Latest Game Update Compatibility | **Released** |
| 0.9.0 | Human Cultivation Foundations | **Released** |
| 0.9.1 | Cultivation Scriptures | **Released** |
| 0.9.2 | Spiritual Martial Arts | **Released** |
| 0.9.3 | Living Cultivator World | **Released** |
| 0.9.3.1 | Maintenance (corrections, no new content) | **Released** |
| 0.9.3.2 | Maintenance (corrections, no new content) | **Released** |
| 0.9.4 | Body Cultivation | **Released** |
| 0.9.5 | Spiritual Arsenal | **Released** |
| 0.9.6 | Ancient Inheritances | **Released** |
| 0.9.6.1 | Maintenance (pictures repaired, no new content) | **Released** |
| 0.9.7 | The Great Cultivation Overhaul | **Released** |
| 1.0.0 | Caves of Cultivation | **Released** |
| 1.1.0 | Fourteen Houses | **Released** |
| 1.2.0 | Eight Quiet Doors | **Released** |
| 1.2.1 | Full Circle (ultimates and Domains repaired, no new content) | **Released** |

### 0.8.2 - Latest Game Update Compatibility

Status: **Released** · Builds on: 0.8.1

- [x] Verify the current Steam branch, build, game version, Unity version and DLC state.
- [x] Correct mod compilation, runtime and integration incompatibilities.
- [x] Protect newly introduced native content.
- [x] Maintain optional Diaspora support.
- [x] Update version compatibility documentation.

### 0.9.0 - Human Cultivation Foundations

Status: **Released** · Builds on: 0.8.2

- [x] Add a distinct playable Human Cultivator character type.
- [x] Implement mortal inheritance, wandering cultivator and outer disciple origins.
- [x] Integrate all seven existing cultivation sects into disciple character creation.
- [x] Implement four spiritual talent grades.
- [x] Implement the Cultivation skill and active spiritual energy absorption.
- [x] Establish cultivation scripture data structures and basic starter scriptures.
- [x] Implement all seven major cultivation realms and their four minor realms.
- [x] Implement exponential realm-based power progression.
- [x] Provide a dedicated cultivation interface.
- [x] Implement save-safe progression.
- [x] Produce original art for all new content.
- [x] Redesign the public README.

### 0.9.1 - Cultivation Scriptures

Status: **Released** · Builds on: 0.9.0

- [x] Complete the cultivation scripture catalogue.
- [x] Provide at least one scripture of each grade for every existing cultivation sect.
- [x] Provide at least sixteen independent scriptures covering different elements, specialisations and grades.
- [x] Give scriptures meaningful identities, benefits, requirements and progression.
- [x] Implement learning, changing and mastering scriptures.
- [x] Integrate scripture acquisition into sect libraries, merchants, exploration, inheritances and hidden realms.
- [x] Connect appropriate existing pills, spiritual cores, herbs and cultivation resources to advancement.
- [x] Ensure higher-grade scriptures possess objectively superior cultivation capabilities.
- [x] Provide original manual icons, illustrations and descriptions.

### 0.9.2 - Spiritual Martial Arts

Status: **Released** · Builds on: 0.9.1

- [x] Implement offensive, defensive, evasive and movement spiritual techniques, each with an elemental or conceptual affinity that influences its mechanics.
- [x] At least eight techniques per existing cultivation sect, every category and grade represented in each sect library.
- [x] At least thirty-two additional techniques obtainable independently throughout the world.
- [x] Mortal, Earth, Sky and Heaven quality grades; higher grades categorically superior; strength grows substantially with realm.
- [x] Spiritual energy costs, mastery, cooldowns, acquisition, appropriate targeting and counterplay.
- [x] Reuse the Celestial Effects architecture; distinctive animations where needed.

### 0.9.3 - Living Cultivator World

Status: **Released** · Builds on: 0.9.2

- [x] Add wild and civilised human cultivator NPCs: wandering cultivators, outer and inner disciples, elders, sect masters, rogue cultivators and independent specialists.
- [x] Integrate them into territories, settlements, wilderness encounters and sect populations; population rarity decreases steeply with realm.
- [x] Use the player cultivation rules for NPC combat; realm-aware combat decisions and technique AI.
- [x] Suitable scriptures, techniques, equipment, talents and faction relations; no high-realm concentrations in early regions.
- [x] Original NPC sprites, portraits and equipment artwork.

### 0.9.3.1 - Maintenance

Status: **Released** · Builds on: 0.9.3

- [x] Corrections to payments, shared damage, wounds, the Human Cultivator start, sects and options found in a full review of the code. No new content; the milestones below are unchanged.

### 0.9.3.2 - Maintenance

Status: **Released** · Builds on: 0.9.3.1

- [x] Faults stay with the feature that caused them, data files are read once and completely, less stutter, shared rules for creatures that fight. No new content; the milestones below are unchanged.

### 0.9.4 - Body Cultivation

Status: **Released** · Builds on: 0.9.3

- [x] A parallel physical cultivation system: spiritual, body and dual cultivators.
- [x] Graded body refinement methods, body tempering stages and materials; strength, toughness, regeneration, stamina and resistance.
- [x] Integrate beast blood, medicinal baths, pills and existing hunting materials.
- [x] The Iron Mountain Body Temple becomes a major centre of body cultivation; dual cultivation balanced by investment, not prohibition.
- [x] Visual effects and interface panels.
- [x] Descriptions of Monster abilities agree with what the abilities do.

See [docs/BODY_CULTIVATION.md](docs/BODY_CULTIVATION.md).

### 0.9.5 - Spiritual Arsenal

Status: **Released** · Builds on: 0.9.4

- [x] At least sixty spiritual weapons, artifacts and treasures (swords, spears, sabres, defensive treasures, talismans, flying swords, specialised tools).
- [x] Quality grades and realm-dependent effectiveness; activation, spiritual energy use and requirements.
- [x] Expand forging and refinement and the cultivation economy while preserving profitability for alchemists, refiners and artifact makers.
- [x] Original inventory icons, equipped sprites, descriptions and animations.

See [docs/SPIRITUAL_ARSENAL.md](docs/SPIRITUAL_ARSENAL.md).

### 0.9.6 - Ancient Inheritances

Status: **Released** · Builds on: 0.9.5

- [x] At least eight original hidden realms (tombs, elemental sanctuaries, ruined sects, forbidden lands, legendary inheritances) across difficulty ranges; all existing realms preserved.
- [x] Guardians, rare scriptures, techniques, treasures and unique rewards; realm requirements, discovery mechanisms and safe return paths.
- [x] The most valuable inheritances are challenging and rare.
- [x] Original environmental artwork, guardians and visual identities.

See [docs/ANCIENT_INHERITANCES.md](docs/ANCIENT_INHERITANCES.md).

### 0.9.6.1 - Maintenance

Status: **Released** · Builds on: 0.9.6

- [x] 543 pictures of sects, cultivators, scriptures, techniques, body methods and artifacts redone for the two colours in which the game shows a picture. No new content; the milestones below are unchanged.

### 0.9.7 - The Great Cultivation Overhaul

Status: **Released** · Builds on: 0.9.6

- [x] Integrate human cultivation, monster evolution, body cultivation, techniques, sects, hunting, artifacts and the economy.
- [x] Review relative human and monster power, rarity, accessibility, advancement speed and resource consumption; improve high-realm combat and visual integration.
- [x] Resolve cross-system defects; improve interface readability and onboarding; carefully scoped integration verification.

### 1.0.0 - Caves of Cultivation

Status: **Released** · Builds on: 0.9.7

- [x] Final release preparation; resolve release-blocking defects; review game-update compatibility.
- [x] Complete public player guides and installation documentation.
- [x] Professional showcase and feature presentation.
- [x] Publish a reproducible release with accurate compatibility and testing claims.

### 1.1.0 - Fourteen Houses

Status: **Released** · Builds on: 1.0.0

- [x] Seven new sects with their people, libraries, body methods and origins, in new games and in older saves.
- [x] Four new hidden realms, and six elements that scriptures did not have.

### 1.2.0 - Eight Quiet Doors

Status: **Released** · Builds on: 1.1.0

- [x] Eight new ancient inheritances, each with a rule of its own.
- [x] Twice as many artifacts, goods, formulae and jade slips; free techniques, scriptures, body methods and body arts.

### 1.2.1 - Full Circle

Status: **Released** · Builds on: 1.2.0

- [x] Every ultimate and every Dao Domain strikes the whole circle, without a limit of targets.
- [x] Ultimates heal, hold, shield, push and summon as their texts say; plain texts for the first starts.

<!-- END CYCLE-HC -->
