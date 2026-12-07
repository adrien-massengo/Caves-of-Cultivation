# Cultivation factions

New in 0.6.0. Each wild cultivation monster ([WORLD_SPAWNING.md](WORLD_SPAWNING.md)) belongs to a faction of its
lineage. The twelve factions are hidden (like the game's own Beasts): they do not appear in the reputation screen, in
village histories or in water rituals, but reputation with them works by the game's normal rules (killing members
lowers it, and so on). No native faction was changed.

| Faction | Lineages | Your starting reputation | Attitude at start |
|---|---|---:|---|
| spirit beasts | slime, snake, kirin | -300 | hostile |
| elemental spirits | water, wind, earth, gravity | -100 | neutral |
| flame spirits | fire | -300 | hostile |
| frost spirits | ice | -300 | hostile |
| the restless dead | skeleton, ghost | -500 | hostile |
| dragonkin | draconic | -200 | neutral |
| the celestial host | angel | 0 | neutral |
| the infernal host | devil | -500 | hostile |
| the hive-knot | hive-mind | -400 | hostile |
| monster tribes | goblin, kobold | -300 | hostile |
| the devourers | taotie | -600 | hostile |
| anomalous spirits | void, time, space, soul | -100 | neutral |

The start is the same for every genotype, including the Monster. Evolving does not change your reputation with a
faction, even with the faction of your own lineage.

## Holy and Demonic

Holy forms (stage 2 and above) also belong partly to the celestial host, and Demonic forms partly to the infernal
host, through the game's own weighted allegiance. A Holy flame spirit is still a flame spirit, hostile to frost
spirits, and now also leans against the infernal host. **Holy does not mean friendly and Demonic does not mean
hostile**: how they treat you depends on your reputation with the factions involved.

## Between the factions

- **No universal war.** Every faction's default feeling toward any other faction, native or new, is neutral. They do
  not attack settlements.
- **Allies:** spirit beasts with elemental spirits and with dragonkin.
- **Friendly:** elemental spirits with flame and frost spirits; flame spirits with dragonkin; anomalous spirits with
  the celestial host; the infernal host with the restless dead.
- **Hostile:** flame against frost spirits; the celestial against the infernal host; the celestial host against the
  restless dead; monster tribes against the hive-knot; the devourers against every other cultivation faction.
- **One-sided:** monster tribes look down on spirit beasts (not enough for a fight); the infernal host tolerates the
  devourers, who still hunt it.
- **Toward native factions:** monster tribes dislike snapjaws; the celestial host likes the cherubim; the hive-knot
  likes insects; dragonkin like reptiles. Native predators keep their own feelings: a crocodile may still attack a
  slime.
