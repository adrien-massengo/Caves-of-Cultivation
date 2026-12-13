# Cultivation combat (new in 0.6.3)

Wild cultivation Monsters (the 22 lineages, 958 forms) now fight like cultivators. This page explains what to expect and
how to turn it off. Balance is provisional: nobody has play tested it by hand yet.

## What a wild creature does
When a wild creature is fighting something hostile to it, the game's own turn-based AI now also offers it the creature's
**lineage techniques**. Each turn it may use one, otherwise it fights as before (melee, native abilities, moving).

| Stage | Techniques known | Domain | Ultimate | Pace |
|---|---|---|---|---|
| 0-1 | at most 1-2 | no | no | slow |
| 2 | up to 3 | no | no | slower than you |
| 3-4 | up to 4 | **yes** (Dao Domain) | no | faster |
| 5 | up to 5 | yes | **yes**, telegraphed | as the lineage itself |

No creature has every technique of its lineage. Each lineage has its own style (for example, skeleton guards favour
wards and patience; wind and draconic creatures strike from range; devils rush in; angels shield and judge) and Holy and
Demonic forms use their own ascension techniques. Alignment alone never makes someone your enemy: who fights whom
is still decided by the game's factions.

## What it will not do
* It only attacks creatures hostile to it. Techniques are held back when an ally or bystander would be caught, and an AI
  caster never harms neutrals, allies or its own party, whatever the technique's own rule says. A creature that is
  hostile to you (or your followers) can of course include you in its techniques; that is what makes it dangerous.
* It does not see through walls or act on targets it cannot see.
* Ultimates **mark the ground and announce themselves** ("... gathers X: leave the marked ground!") and resolve a few
  turns later; step out of the marked cells. A creature below 40% health does not start one.
* Domains last a fixed number of beats and end when the caster dies, leaves the zone or the option is turned off.
* It gives creatures no experience, mutations, training or screens, and it never changes who spawns where. Native and
  Diaspora creatures, companions, summons and clones are not given these techniques.

## Look
Point at a wild creature (Look) to read the names of the techniques it can use (when *Explain mutations and skills when
looking* is on).

## Option
*Cultivation combat AI* (Options → Caves of Cultivation, default **Yes**, part of the *Integrated Xuanhuan Experience*
preset). **No** returns wild creatures to the 0.6.2 behaviour at once and ends anything they had running.

## Good to know
* 0.6.3.1: casts stay committed when only an animation fails, and creatures only harm creatures hostile to them (see the changelog).
* Creatures also keep their **own native abilities** (for example Stunning Force or Pyrokinesis); these work as in the
  base game and can still affect bystanders.
* Hunting rewards are unchanged: a creature that dies leaves its spiritual remains exactly once.
* On the default 2.0.211 Steam branch this feature is compiled out and wild creatures behave as in 0.6.2.
* Eleven stage-0 starter forms have no techniques yet (their starter techniques are not implemented for the player
  either); they fight natively.
