# Caves of Cultivation — Development Roadmap

Caves of Cultivation is being developed into a comprehensive Xuanhuan cultivation experience: after the Monster
evolution, Dao Domains and living cultivation world of the current releases, the next versions add spiritual hunting,
cultivation combat for wild monsters, cultivation societies, a Xuanhuan world identity, a cultivation economy and,
finally, cultivation sects.

> **This roadmap describes planned development.** Individual features may change, be adjusted or be rebalanced while
> they are implemented, and **no release dates are promised**. A checked box means the feature has shipped in a
> release. Released versions are on the [Releases page](../../releases).

Current release: **0.8.1** (Cultivation Sects, the last milestone of this roadmap; 0.7.1 and 0.6.3.1 were intermediate corrective releases). 0.6.1.5 and its hotfix 0.6.1.6 were compatibility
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
