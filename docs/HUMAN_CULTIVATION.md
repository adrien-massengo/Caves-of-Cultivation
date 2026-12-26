# Human Cultivator guide

New here? Read [your first hour as a Human Cultivator](FIRST_HOUR_HUMAN.md) first.

The **Human Cultivator** is the second playable kind of character in Caves of Cultivation, beside the Monster. It is an ordinary human
(normal body, equipment, skills, experience and skill points) who cultivates: it absorbs Qi, refines it and breaks through 28 stages from
Early Mortal to Peak Mahayana. Nothing about Monsters or the native genotypes changes, and the option **Human cultivation** (Options,
Caves of Cultivation; default on) turns the whole system off without deleting anything.

## Starting

Pick the genotype **Human Cultivator** on the genotype screen, then one of sixteen origins:

| origin | starts at | what you begin with |
|---|---|---|
| Mortal with Inheritance | Early Mortal | a family scripture of Fine quality, a jade pendant, no sect |
| Wandering Cultivator | Early Qi Gathering | an independent scripture of your choice, modest gear, free to join any sect later |
| Outer Disciple of one of the fourteen sects | Early Qi Gathering | real membership (rank 1, the sect's token, its introductory scripture, standing with the sect), placed at its compound |

On your first turn the game asks for your **spiritual talent** (Mortal, Earth, Sky, Heaven, or let fate decide: 45/35/15/5 percent) and,
for the two independent origins, your **scripture**. The talent decides how fast you absorb Qi, how much you can hold and how often a major
breakthrough succeeds. Heaven is strictly better than Sky, Sky than Earth, Earth than Mortal, and none of them limits how far you can go.

## Cultivating

Use the **Cultivate** ability (or the Cultivation screen) to sit and absorb Qi. Each turn gathers **spiritual energy** (spent by
breakthroughs) and refines some of it into **progress** (never spent except by a failed breakthrough). It is a real action: it takes turns,
is refused when enemies are near, and is interrupted when a hostile comes into view. After 800 unbroken turns you tire and absorb less; rest
resets this. Qi is richer deeper in the world, in the inner half of a sect's territory (twice) and where your scripture's element is strong. **Spirit
stones** double absorption and refine 30% more of it for 120 turns of cultivation, so that they are worth using in every realm. Experience points and cultivation are separate things: neither changes the other.

## Breakthroughs and realms

Seven realms, each with Early, Middle, High and Peak: **Mortal, Qi Gathering, Foundation Establishment, Golden Core, Nascent Soul, Soul
Refinement, Mahayana**. A breakthrough needs enough progress for the stage and spiritual energy to pay for it. Minor breakthroughs (inside a
realm) always succeed. Major ones (into the next realm) also need a character level (5, 10, 16, 22, 28, 34) and can fail: a failure costs a
quarter of your progress, all spiritual energy, 200 turns of lockout and an injury that cannot kill you. The roll is fixed by your saved
state, so reloading does not give another try. Breakthroughs never reset your level, skills or equipment; each realm adds +1 to every
attribute, a bonus from your scripture's element, and resistance to afflictions.

## Power

Power is exponential. Each realm multiplies the damage you deal to creatures of lower realms by 12 (each minor stage by 1.3); the same factor,
with a small durability bonus, reduces what they deal to you. Creatures of the same realm fight you exactly as the base game does. Ordinary
creatures count as Early Mortal, so a Golden Core cultivator is overwhelming against them, and a Mahayana one more so. Only creature damage is
scaled: falls, fire and hunger are not. **Monsters** count as the realm of their evolution stage since 0.9.7, whatever their level: 1 Qi Gathering,
2 Foundation, 3 Golden Core, 4 Nascent Soul, 5 Soul Refinement. That holds for wild ones and for a Monster you play, and only in fights with cultivators. So walk around an evolved Monster while you are below its realm; looking at it tells you. Legendary creatures of the base game carry none.

## Scriptures

96 original scriptures in four grades (Mortal, Earth, Sky, Heaven; higher grades are strictly better), each with an element (which
slightly raises an attribute from Golden Core onward) and a specialisation. 56 belong to the sects (four each, one of every grade), 32 are independent, and eight are legacies of the [Ancient Inheritances](ANCIENT_INHERITANCES.md). You start with one and learn more from
**manuals**: real items you study (a turn-consuming action that stops when you are hurt or a hostile appears, and keeps your progress),
then take up. Each scripture keeps its own five-stage mastery, earned only by practice. Sects teach their own through their elders; the
Still Water Hermitage teaches its Sky and Heaven scriptures too, without any higher rank. Details, grades and rules are in the
[Scripture guide](SCRIPTURES.md).

## The Cultivation screen

Press **Alt+C** (or choose *Cultivation* on the inventory screen). It shows realm, progress, spiritual energy, scripture and talent, and
offers *Cultivate*, *Attempt breakthrough*, the *Realm ladder*, *Scripture* details and a short *How cultivation works*.
Since 0.9.4 it also opens *Body cultivation*, the second path; see the [Body Cultivation guide](BODY_CULTIVATION.md).
Since 0.9.5 it opens *Spiritual arsenal*, the artifacts you wear; see the [Spiritual Arsenal guide](SPIRITUAL_ARSENAL.md).

## Saves

Everything is stored on your character. Existing characters are not converted. Turning the option off keeps the values; turning it on
restores them. Going back to 0.8.2 with a cultivator save is not supported (the character will not exist there).
