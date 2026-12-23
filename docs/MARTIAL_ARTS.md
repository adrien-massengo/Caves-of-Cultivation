# Spiritual martial arts (0.9.2)

A technique is something you *do* with the spiritual energy you cultivate: a strike, a guard, a sidestep or a leap. Scriptures decide how you cultivate; techniques decide how you use what you have gathered. This guide explains how the system works. It deliberately does not list where each manual can be found: finding them is part of the game.

The system belongs to Human Cultivators and has its own option, **Spiritual Martial Arts** (Options, Caves of Cultivation; on by default and included in the Integrated preset). Turning it off hides the abilities and the screen and deletes nothing.

## What a technique is

There are **96 techniques**: 56 taught by the seven sects (eight each) and 40 independent. Four of the independent ones are legacies found only with the keepers of the [Ancient Inheritances](ANCIENT_INHERITANCES.md) (0.9.6). Four of the independent ones are the orbit methods of 0.9.5, which work differently and have their own section below. Every other technique has:

- a **category**: Offensive, Defensive, Evasive or Movement;
- a **grade**: Mortal, Earth, Sky or Heaven (a higher grade is stronger and costs more, and asks for a realm: Earth needs Qi Gathering, Sky needs Foundation Establishment, Heaven needs Golden Core);
- an **element** (fire, water, wind, earth, ice, lightning, wood, metal, blood, yin, shadow, light, gravity, space or void) that changes the damage type, a side effect, and small details;
- a **behaviour family** (21 in all, such as a bolt, an arc, a barrier, a stance, an afterimage, a dash or a telegraphed descent) that decides what it does.

Every sect library holds all four categories and all four grades, and so does the independent set. Open **Alt+C**, then **Spiritual martial arts**, and look at the catalogue: techniques you have not met yet show only their grade and kind.

## Spiritual energy and cost

Techniques spend the **same spiritual energy** you gather by cultivating. There is no second pool. A technique costs a share of your capacity, so it stays meaningful as you grow, and a stronger grade costs more. Mastery makes a technique cheaper. A technique that is refused (nothing to hit, out of reach, a busy slot, a cooldown) costs nothing.

## Using techniques

Techniques you have **equipped** (eight slots; open the **Loadout**) become abilities on the ability bar. Aimed techniques ask you where; the picker shows the range and the shape. Each takes one action and has a cooldown. Some rules to know:

- Offence is shaped by line of sight; it never hurts allies.
- **One guard at a time** (barrier, stance or riposte), one ward, one healing, and one evasion; a second one of the same kind is refused rather than wasted.
- **Movement is local.** Dashes, charges, blinks and leaps stay inside the current zone, stop short of creatures, refuse hazards, doors, stairs, realm gates, force fields and the zone edge. They never take you across a locked or hidden place.
- A **descent** marks the ground first and strikes two turns later; foes who step away are spared.
- Realm power is applied by the game once, as it always has been: a technique's damage grows with your realm exactly like your ordinary attacks, and is never multiplied a second time.

## Orbit methods (0.9.5)

A body has one place for things that float around it (*Floating Nearby*): a flying sword, a guardian relic, some tools. An **orbit method** gives you more.

| Method | Grade | Realm | More places |
|---|---|---|---|
| Lone Star Orbit Method | Mortal | Mortal | 1 |
| Twin Moon Orbit Method | Earth | Qi Gathering | 2 |
| Three Lights Orbit Method | Sky | Foundation Establishment | 3 |
| Four Symbols Orbit Canon | Heaven | Golden Core | 4 |

- It is a **sustained** technique: it takes one of the eight loadout places, works by itself, costs no spiritual energy, has no ability and no mastery.
- **They do not add up.** The best one in your loadout counts.
- **Nothing is lost.** When a place goes (you take the method out of the loadout, lose the realm, or turn the option off), empty places go first, and what a filled one held returns to your pack. A thing that would perish when taken off (a symbiotic firefly, a luminous mote) or cannot be taken off keeps its place until it is gone.
- To change to a better method without taking things off, put the better one into the loadout first and then take the old one out.
- The number of artifacts that answer you at once stays as it is; see the [Spiritual Arsenal](SPIRITUAL_ARSENAL.md).
- You learn them from manuals like any other independent technique. Other cultivators of the world do not use them.

## Getting techniques

A technique reaches you as a **manual**: an item distinct from a scripture, an alchemy formula or a jade slip. A manual is not used up.

- You begin knowing **one** technique: an Outer Disciple knows their house's first Mortal technique; the other origins choose one of four independent Mortal techniques.
- The seven **sects** teach their own techniques through the house library when you meet their conditions (rank, merit, realm, assignments, standing, gifts, discoveries).
- **Merchants**, **exploration** and the **four hidden realms** can supply independent manuals; the rarest are with legendary sellers and guardians.

## Studying and mastery

**Study** is a real, interruptible action that takes turns (30 for a Mortal manual, 60 Earth, 120 Sky, 240 Heaven, shortened by Intelligence, longer when you are below the technique's realm). It stops when an enemy comes near or you are hurt, and keeps your progress.

Each technique has its own **mastery**, earned by use and independent of scripture mastery: Initiated, Comprehended, Proficient, Accomplished, Perfected. An effective use earns a point, but not more than once every 12 turns per technique, so repeating a technique in place gains nothing. Practising with nothing to hit pays a quarter point, rarely. Higher mastery makes a technique stronger, cheaper and quicker to recover.

## Saves and options

Techniques use a separate companion record, so your saves from 0.9.1 load unchanged and gain the new record when you play. See [OPTIONS.md](OPTIONS.md) and [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md).

## Screenshots

Captured in the real game by the scripted test runs (no hand-made mock-ups). The first technique of a character who has no sect, the Spiritual martial arts screen (Alt+C), the loadout, the catalogue and a manual's study page:

![Choosing a first technique](screenshots/martial-starter.png)
![The Spiritual martial arts screen](screenshots/martial-screen.png)
![The loadout](screenshots/martial-loadout.png)
![The catalogue](screenshots/martial-catalogue.png)
![A technique manual's study page](screenshots/martial-study.png)

The original art: one 16x24 tile per technique for the four categories (top to bottom: offensive, defensive, evasive, movement) and the four grades (left to right inside each row: Mortal, Earth, Sky, Heaven, shown by the frame):

![Technique tiles](screenshots/martial-art-sheet.png)
