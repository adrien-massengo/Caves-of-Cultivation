# Cultivation societies

Since 0.6.4 the twelve wild cultivation factions are **societies** you can discover, meet and win or lose standing with.
Their ids, their starting reputation and their lineages are those of 0.6.0; what is new is that they appear in the game's own
reputation screen, speak, and move with your actions. No native faction and no Diaspora faction was changed. Switch the whole feature off with the
option **Cultivation societies** ([OPTIONS.md](OPTIONS.md)).

## Discovering a society

A society is hidden until you
* **see** one of its wild members (it takes a turn while you can see it), or
* **look at** one (the look text then also names its society; this also works on a sleeping creature), or
* **defeat** one.

You are told once ("You have learned of ..."); from then on the society is listed in the reputation screen with your standing. Nothing is lost by
turning the option off: the societies hide again and come back, with your standing, when you turn it on.

| Society | Lineages | Starting reputation | Attitude at start | Water ritual |
|---|---|---:|---|---|
| spirit beasts | slime, snake, kirin | -300 | hostile | kirin |
| elemental spirits | water, wind, earth, gravity | -100 | neutral | no |
| flame spirits | fire | -300 | hostile | no |
| frost spirits | ice | -300 | hostile | no |
| the restless dead | skeleton, ghost | -500 | hostile | no |
| dragonkin | draconic | -200 | neutral | yes |
| the celestial host | angel | 0 | neutral | yes |
| the infernal host | devil | -500 | hostile | yes |
| the hive-knot | hive-mind | -400 | hostile | no |
| monster tribes | goblin, kobold | -300 | hostile | yes |
| the devourers | taotie | -600 | hostile | no |
| anomalous spirits | void, time, space, soul | -100 | neutral | no |

The start is the same for every genotype, including the Monster.

## Reputation

* **Defeating a wild member** (once per creature, never from clones, copies, summons, temporary or dominated creatures): its own society loses standing (less if it was
  already hostile to you); the societies that hate it gain, the ones that love it lose a little. A **Holy** form displeases the celestial host and pleases the infernal host (Demonic: the reverse).
  The amounts grow with the creature's stage; gains from kills are **capped at 250 per society**, losses are not. The sentient members (goblin, kobold, angel, devil, kirin, dragonkin)
  use the game's own legendary-kill reputation instead, once per creature.
* **Hunting the devourers is the way to friends.** The devourers are everyone's enemy, so slaying them raises your standing with the other eleven societies, up to the cap.
* All changes use the game's own reputation system and messages, so hostility follows your reputation as everywhere else.
* The full tables are in the data files `Societies.xml` and `WildFactions.xml` of the mod and can be edited.

## Talking and the water ritual

Wild members speak a short conversation of their society (plain text in `Conversations.xml`): a greeting that depends on your reputation (a *liked* player is greeted warmly) and on your
**stance**, and an "About" topic. Stance is worked out from your current form every time and is never saved: you are **kin** of the society of your starting species,
**aspect** (a Holy cultivator with the celestial host, a Demonic one with the infernal host) or **opposed** (the reverse).

Sentient members (goblins and kobolds, angels, devils, kirin, dragonkin) offer the game's **water ritual** when you are close, not hostile and carry water: it costs a dram, rewards reputation with their society and its
friends, and can be adjusted by your stance (kin +25 %, aspect +15 %, opposed -25 % of the reward). **The ritual of these societies never sells a mutation, skill or recipe and never recruits followers** - the
Monster genotype cannot buy ordinary mutations. Beasts, spirits, undead, swarms, anomalies and devourers cannot hold a ritual.

## Between the societies

* **No universal war, no settlement war.** Every unlisted feeling is neutral; **no society has any feeling about a settlement faction** (Joppa, Kyakukya, Ezra, ...) and wild creatures never spawn in settlements.
* **Everyone against the devourers** (-50; the hive-knot -100), and the hive-knot against the monster tribes.
* **Opposed:** flame against frost spirits (-100); the celestial against the infernal host (-100) and the restless dead (-50).
* **Friendly:** spirit beasts with elemental spirits and dragonkin (+50); elemental spirits with flame and frost spirits; flame spirits with dragonkin; anomalous spirits with the celestial host; the infernal host with the restless dead.
* **Toward native creature factions:** monster tribes dislike snapjaws; the celestial host likes the cherubim; the hive-knot likes insects and arachnids; dragonkin like reptiles; spirit beasts like beasts and oozes.
  Native predators keep their own feelings: a crocodile may still attack a slime.
* The matrix is in `WildFactions.xml` of the mod (plain, editable text).

## For the future

`Societies.xml` also records, for every society, a sect orientation and territory metadata. Since 0.8.0 the [sects](SECTS.md) use their own seven factions, independent of these societies; the societies' Holy and Demonic relations are unchanged.
