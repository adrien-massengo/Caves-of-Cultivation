# Cultivation Economy (0.7.0, professions in 0.7.1, enlarged in 1.2.0)

Open the menu with **Alt+A** (the key at the A position of a QWERTY keyboard; on other layouts the game shows its own letter, e.g. Alt+Q on AZERTY; rebind it in the game's key settings, command *Cultivation economy*). Option: *Cultivation economy* (default Yes).

## What is new

Everything you hunt (beast cores, lineage signatures and remnants, elemental essences, alignment residues; see [SPIRITUAL_HUNTING.md](SPIRITUAL_HUNTING.md)) has a use. So have 52 new herbs, minerals and fungi, found in the wild and sold by apothecaries and tinkers.
The menu has these sections:

1. **Alchemy**: cultivation pills (temporary boons, or instant recovery).
2. **Spiritual medicine**: cures and slow regeneration.
3. **Treasure forging**: talismans, seals, a spirit gourd, an amulet and rare equipment.
4. **Equipment and artifact refinement**: improve a piece of armour, a weapon or a reusable treasure you carry, in place.
5. **Artifact forging** and **Talisman writing**: the pieces of the [Spiritual Arsenal](SPIRITUAL_ARSENAL.md) (while that option is on).
6. **Recipe information**: every formula you know, what it needs, and why it is unavailable.

Each operation lists the exact items it will use, and nothing happens until you confirm. If anything fails, the whole operation is undone.

**Since 1.2.0** there are twice as many ingredients, pills, medicines and treasures. New kinds of boon: agility, toughness, willpower, intelligence, ego, dodging, walking speed, a stronger back, resistance to all four elements at once, and one pill that makes you quicker and easier to hit. New medicines end blindness, a hobbled or crippled leg, lovesickness and shame, a sick stomach, shaking, and the first signs of glotrot, ironshank and monochrome. Fourteen new jade slips teach the formulae. There are more kinds, not more finds: the new things share the places of the old ones, so you find as much as before.

## Rules you can rely on

* **Formulae** are learned by studying **jade slips** (found in ruins, caves and tombs, and a few sold by apothecaries). Studying consumes the slip; you cannot learn a formula twice. Basic formulae are known from the start.
* **Standing** (your level / 6, or your Monster stage if higher; 0 to 5) gates the stronger formulae and refinement layers. It is never spent.
* **Ingredients** come from your own pack only (not from worn items or containers). Ingredient slots ask for a *kind* and a minimum *grade* (for example "a beast core of the body group, grade 1 or better") and use the **lowest qualifying grade first**.
* **Nothing is permanent.** Pills and treasures give temporary boons: at most **two** stat boons at once, one per kind, a stronger one replaces a weaker one, and restorative items share a 15-turn residue. Nothing grants a mutation, a skill, experience, a level or a permanent statistic. Mutation purchase for the Monster genotype stays disabled.
* **Crafting can pay, exploits cannot.** (0.7.0 priced every product below its ingredients; 0.7.1 removed that rule.) A product is worth more than its materials, and trading follows the game's own formula: a merchant sells to you at `value / P` and buys from you at `value x P`, where P = 0.35 + 0.07 x (Ego modifier + reputation + Persuasion), at least 0.05 and at most 0.95. Buying and selling the same good straight back keeps only P squared of its value, nothing you make can be an ingredient, there is no way to dismantle or convert items, and every operation consumes exactly what it lists or nothing at all.
* **Refinement** has one path per item and up to three layers (two for treasures); a new layer **replaces** the previous layer's bonus rather than adding to it. Natural weapons and quest items cannot be refined. Refinement edits only the item you own, never the game's item definitions, so it also works on items from the Diaspora DLC.
* **Merchants** sell low and middle grades only. Advanced ingredients, relics and rare equipment are never sold. Apothecaries and tinkers sell the basic herbs and powders; apothecaries sometimes carry a few low-grade beast cores, essences and remnants; slips of the talisman formula appear from apothecary tier 2.
* Turning the option off stops new economy goods from being generated and closes the menu; what you already have keeps working.

## Making a living (0.7.1)

Your trade performance decides what kind of artisan you can be. The eleven starting Monster species have P between 0.14 and 0.49 (median 0.28); you can check yours by comparing a merchant's price to an item's value.

| Career | What it needs | What to expect (simulation, not play) |
|---|---|---|
| Alchemist | buy herbs and powders from apothecaries and tinkers, brew the four tier-1 pills, antidote and powder, sell the products to merchants | P 0.28: about +16 % per cycle on what you spent; P 0.35: about +80 %; P 0.21 or below: no profit from merchant-bought materials |
| Artifact maker | the talisman jade slip, grade-1 cores (apothecaries stock them rarely) | a jade ward talisman is worth 617: it sold for 216 drams at P 0.35 in the native check |
| Equipment refiner | armour or weapons you found, plus hunted or gathered materials | layer 1 roughly adds 1.5 x its materials' value to the item; with bought materials you need P of about 0.8 to profit |
| Independent artisan | gather herbs in the wild, buy only what you cannot find | slow but steady; supplements trading |

Native check on the real game (packaged 0.7.1, P = 0.35): two jade-vein grass (23 drams) and one cinnabar powder (17) became three jade-pulse pills that sold for 72: +32 drams, three times in a row; found Chain Mail and a found sword rose in value by refinement (sword: 15 to 69; a merchant paid 24 drams against 5 for the plain one). A sale larger than the drams your water containers can hold is cut short by the game: carry more waterskins.

Balance is provisional: it was checked by simulation and scripted game runs, and nobody has play-tested it by hand.

| The alchemy list | A formula in detail | Trading with an apothecary |
|---|---|---|
| ![Alchemy list](screenshots/eco-menu-alchemy.png) | ![Formula detail](screenshots/eco-pill-detail.png) | ![Trade](screenshots/eco-trade.png) |

Original item art (contact sheets, native 16x24 icons enlarged): [ingredients](screenshots/eco-art-ingredient.png), [pills](screenshots/eco-art-pill.png), [treasures](screenshots/eco-art-treasure.png).

Screenshots show Caves of Qud (c) Freehold Games running with this mod.

## Ingredients

Where an ingredient is listed for a ruins tier, the game's own tables also pass it to the neighbouring deeper ruins table (Tier 5 ruins include the Tier 4 table), so it can turn up one step deeper too.


| Item | Class | Grade | Found in | Merchant |
|---|---|---|---|---|
| jade-vein grass | herb-restorative | 1 | flowerfield, hills, jungle | apothecary>=0 |
| mending lotus | herb-restorative | 2 | marsh, river, lake | apothecary>=2 |
| soul-mending orchid | herb-restorative | 3 | deepjungle, ruins4, moonstair | apothecary>=5 |
| blood ginseng | herb-vitality | 1 | hills, canyon, caves | apothecary>=0 |
| crimson-vein root | herb-vitality | 2 | caves, jungle, ruins1 | apothecary>=2 |
| dragonblood fruit | herb-vitality | 3 | deepcaves, ruins4 | apothecary>=5 |
| qi-gathering moss | herb-spirit | 1 | caves, jungle, marsh | apothecary>=0 |
| spirit-dew leaf | herb-spirit | 2 | jungle, river, mountains | apothecary>=2 |
| nine-dawn blossom | herb-spirit | 3 | moonstair, ruins4, mountains | apothecary>=5 |
| clear-heart reed | purifier | 1 | river, marsh, lake | apothecary>=0 |
| white-crane salt | purifier | 2 | saltdesert, lake, reef | |
| lustral dew-pearl | purifier | 3 | reef, lake, ruins4 | |
| ember bloom | elemental-plant | 2 | canyon, saltdesert, ruins1 | |
| rime orchid | elemental-plant | 2 | mountains, caves, lake | |
| stone-marrow fern | elemental-plant | 2 | hills, mountains, caves | |
| thunder vine | elemental-plant | 2 | jungle, ruins1, canyon | |
| tidal lily | elemental-plant | 2 | river, lake, marsh | |
| white-crane salt | purifier | 2 | saltdesert, lake, reef | never |
| lustral dew-pearl | purifier | 3 | reef, lake, ruins4 | never |
| ember bloom | elemental-plant | 2 | canyon, saltdesert, ruins1 | never |
| rime orchid | elemental-plant | 2 | mountains, caves, lake | never |
| stone-marrow fern | elemental-plant | 2 | hills, mountains, caves | never |
| thunder vine | elemental-plant | 2 | jungle, ruins1, canyon | never |
| tidal lily | elemental-plant | 2 | river, lake, marsh | never |
| cinnabar powder | mineral | 1 | caves, ruins1, canyon | tinker>=1 |
| spirit-jade shard | mineral | 2 | mountains, caves, ruins1 | tinker>=3 |
| star-iron filings | mineral | 3 | deepcaves, ruins4 | tinker>=5 |
| gloom lingzhi | fungus | 1 | caves, marsh, tomb | apothecary>=0 |
| moonvault cap | fungus | 2 | caves, deepcaves, jungle | apothecary>=2 |
| grave-bloom cap | fungus | 2 | tomb, ruins1, deepcaves | |
| tribulation ash | advanced | 4 | ruins4 | |
| primordial dew | advanced | 4 | moonstair, ruins4 | |
| phoenix-ember resin | advanced | 4 | deepcaves, ruins4 | |
| wayside plantain | herb-restorative | 1 | hills, canyon, ruins1 | apothecary>=0 |
| hare-ear mallow | herb-restorative | 2 | hills, canyon | apothecary>=2 |
| seven-knot vine | herb-restorative | 3 | deepjungle, deepcaves | apothecary>=5 |
| ox-tongue dock | herb-vitality | 1 | marsh, river, flowerfield | apothecary>=0 |
| ember-ant pepper | herb-vitality | 2 | canyon, saltdesert | apothecary>=2 |
| tiger-milk bulb | herb-vitality | 3 | mountains, moonstair | apothecary>=5 |
| lantern clover | herb-spirit | 1 | flowerfield, hills, tomb | apothecary>=0 |
| whispering ivy | herb-spirit | 2 | ruins1, tomb | apothecary>=2 |
| hermit's beard | herb-spirit | 3 | deepjungle, deepcaves | apothecary>=5 |
| soapnut pods | purifier | 1 | jungle, canyon, hills | apothecary>=0 |
| bamboo charcoal | purifier | 2 | jungle, ruins1 | |
| clear-tear gum | purifier | 3 | moonstair, reef | |
| cinder thistle | elemental-plant | 2 | hills, caves | |
| glass snowdrop | elemental-plant | 2 | mountains, tomb | |
| pebble cactus | elemental-plant | 2 | canyon, saltdesert | |
| spark-needle grass | elemental-plant | 2 | saltdesert, mountains | |
| rain-keeper pitcher | elemental-plant | 2 | jungle, reef | |
| kite-seed dandelion | elemental-plant | 2 | mountains, canyon | |
| potter's blue clay | mineral | 1 | river, marsh | tinker>=1 |
| tiger-eye pebble | mineral | 2 | canyon, saltdesert | tinker>=3 |
| drowned coral-jade | mineral | 3 | reef, lake | tinker>=5 |
| listening wood-ear | fungus | 1 | jungle, ruins1 | apothecary>=0 |
| noonday puffball | fungus | 2 | caves, tomb | apothecary>=2 |
| caterpillar-king fungus | fungus | 3 | deepcaves, deepjungle | |
| splinter of frozen noon | advanced | 4 | moonstair, ruins4 | |
| shed dragon whisker | advanced | 4 | deepcaves, moonstair | |
| grave-bloom cap | fungus | 2 | tomb, ruins1, deepcaves | never |
| tribulation ash | advanced | 4 | ruins4 | never |
| primordial dew | advanced | 4 | moonstair, ruins4 | never |
| phoenix-ember resin | advanced | 4 | deepcaves, ruins4 | never |

## Formulae

"Standing" is the minimum standing; "Learned from" is `basic` (known at the start) or a jade slip.

| Formula | Kind | Standing | Learned from | Makes | Needs |
|---|---|---|---|---|---|
| jade-pulse pill | pill | 0 | basic | PillHeal1 x3 | `2x[kind=herb-restorative;grade>=1]; 1x[kind=mineral;grade>=1]` |
| mending-lotus pill | pill | 1 | SlipRestore | PillHeal2 x3 | `2x[kind=herb-restorative;grade>=2]; 1x[kind=core;grade>=1]; 1x[kind=essence;affinity=leaf; grain; wisp; feather]` |
| soul-mending pill | pill | 2 | SlipRestore3 | PillHeal3 x2 | `2x[kind=herb-restorative;grade>=3]; 1x[kind=herb-vitality;grade>=2]; 1x[kind=core;group=spirit;grade>=3]; 1x[kind=essence;affinity=leaf; grain; wisp; feather;grade>=1]` |
| iron-bone pill | pill | 0 | SlipBody | PillIron1 x3 | `2x[kind=herb-vitality;grade>=1]; 1x[kind=core;group=body;grade>=0]` |
| tempered-bone pill | pill | 1 | SlipBody | PillIron2 x3 | `2x[kind=herb-vitality;grade>=2]; 1x[kind=core;group=body;grade>=2]; 1x[kind=signature;theme=vital; draconic; might;grade>=1]; 1x[kind=essence;affinity=bone; scale; rock; chain; shard]` |
| clear-mind pill | pill | 0 | SlipMind | PillSpirit1 x3 | `2x[kind=herb-spirit;grade>=1]; 1x[kind=core;group=spirit;grade>=0]` |
| lucid-heart pill | pill | 1 | SlipMind | PillSpirit2 x3 | `2x[kind=herb-spirit;grade>=2]; 1x[kind=core;group=spirit;grade>=2]; 1x[kind=signature;theme=spirit; pure;grade>=1]` |
| ember-ward pill | pill | 1 | SlipWards | PillWardFlame x2 | `2x[kind=elemental-plant;affinity=flame]; 1x[kind=essence;affinity=flame;grade>=1]; 1x[kind=core;group=wonder;grade>=1]` |
| rime-ward pill | pill | 1 | SlipWards | PillWardFrost x2 | `2x[kind=elemental-plant;affinity=frost]; 1x[kind=essence;affinity=frost;grade>=1]; 1x[kind=core;group=wonder;grade>=1]` |
| thunder-ward pill | pill | 1 | SlipWards | PillWardBolt x2 | `2x[kind=elemental-plant;affinity=bolt]; 1x[kind=essence;affinity=bolt;grade>=1]; 1x[kind=core;group=wonder;grade>=1]` |
| vitriol-ward pill | pill | 1 | SlipWards | PillWardAcid x2 | `2x[kind=fungus;grade>=2]; 1x[kind=essence;affinity=acid;grade>=1]; 1x[kind=core;group=wonder;grade>=1]` |
| tiger-sinew pill | pill | 0 | SlipBody | PillMight1 x3 | `1x[kind=herb-vitality;grade>=1]; 1x[kind=herb-spirit;grade>=1]; 1x[kind=core;group=body;grade>=1]` |
| dragon-sinew pill | pill | 2 | SlipBody | PillMight2 x2 | `2x[kind=herb-vitality;grade>=2]; 1x[kind=core;group=body;grade>=3]; 1x[kind=signature;theme=might;grade>=1]` |
| wind-step pill | pill | 1 | SlipTalisman | PillSwift1 x2 | `1x[kind=herb-spirit;grade>=2]; 1x[kind=essence;affinity=feather; wisp; ray; void; coin;grade>=0]; 1x[kind=core;group=wonder;grade>=0]` |
| earth-seal fortifying pill | pill | 2 | SlipFortify | PillFortify3 x1 | `1x[kind=herb-spirit;grade>=3]; 1x[kind=herb-vitality;grade>=3]; 1x[kind=advanced;grade>=4]; 1x[kind=core;grade>=3]; 1x[kind=signature;theme=draconic;grade>=2]` |
| heaven-seal fortifying pill | pill | 3 | SlipFortify | PillFortify4 x1 | `2x[kind=advanced;grade>=4]; 1x[kind=core;grade>=4]; 1x[kind=herb-restorative;grade>=3]; 1x[kind=essence;grade>=2]` |
| verdant-spring elixir | medicine | 1 | SlipRestore | ElixirRegen2 x2 | `2x[kind=herb-restorative;grade>=2]; 1x[kind=purifier;grade>=1]; 1x[kind=core;group=spirit; body;grade>=1]` |
| ninefold-spring elixir | medicine | 2 | SlipRestore3 | ElixirRegen3 x2 | `2x[kind=herb-restorative;grade>=3]; 1x[kind=purifier;grade>=2]; 1x[kind=herb-spirit;grade>=2]; 1x[kind=core;grade>=3]` |
| clear-heart antidote | medicine | 0 | basic | Antidote1 x3 | `2x[kind=purifier;grade>=1]; 1x[kind=essence;affinity=venom; drop; acid; leaf; mite]` |
| still-mind draught | medicine | 1 | SlipMind | Draught2 x2 | `1x[kind=purifier;grade>=2]; 1x[kind=herb-spirit;grade>=1]; 1x[kind=signature;theme=spirit;grade>=0]` |
| frost-and-flame tonic | medicine | 1 | SlipRestore | Tonic2 x2 | `1x[kind=purifier;grade>=1]; 1x[kind=elemental-plant;affinity=flame; frost]; 1x[kind=essence;affinity=flame; frost]` |
| vein-stanching powder | medicine | 0 | basic | Powder1 x3 | `1x[kind=herb-vitality;grade>=1]; 1x[kind=herb-restorative;grade>=1]; 1x[kind=remnant]` |
| steadfast-heart draught | medicine | 1 | SlipMind | Calm2 x2 | `1x[kind=herb-spirit;grade>=1]; 1x[kind=purifier;grade>=2]; 1x[kind=signature;theme=pure; spirit;grade>=0]` |
| mortal-grade refined beast blood | medicine | 0 | basic | Blood1 x2 | `1x[kind=core;group=body;grade>=0]; 2x[kind=remains; remnant]` |
| mortal-grade medicinal bath | medicine | 0 | basic | Bath1 x2 | `2x[kind=herb-vitality;grade>=1]; 1x[kind=mineral;grade>=1]; 1x[kind=core;group=body;grade>=0]; 1x[kind=remains; remnant]` |
| mortal-grade tendon-tempering pill | pill | 0 | basic | Pill1 x3 | `1x[kind=herb-vitality;grade>=1]; 1x[kind=core;group=body;grade>=0]` |
| earth-grade refined beast blood | medicine | 1 | basic | Blood2 x1 | `1x[kind=core;group=body;grade>=2]; 2x[kind=remains;grade>=1]` |
| earth-grade medicinal bath | medicine | 1 | basic | Bath2 x1 | `2x[kind=herb-vitality;grade>=2]; 1x[kind=mineral;grade>=2]; 1x[kind=core;group=body;grade>=2]; 2x[kind=remains;grade>=1]` |
| earth-grade tendon-tempering pill | pill | 1 | basic | Pill2 x3 | `2x[kind=herb-vitality;grade>=2]; 1x[kind=core;group=body;grade>=1]` |
| sky-grade refined beast blood | medicine | 2 | basic | Blood3 x1 | `1x[kind=core;group=body;grade>=3]; 2x[kind=remains;grade>=2]` |
| sky-grade medicinal bath | medicine | 2 | basic | Bath3 x1 | `2x[kind=herb-vitality;grade>=3]; 1x[kind=mineral;grade>=3]; 1x[kind=core;group=body;grade>=3]; 2x[kind=remains;grade>=2]` |
| sky-grade tendon-tempering pill | pill | 2 | basic | Pill3 x3 | `2x[kind=herb-vitality;grade>=3]; 1x[kind=core;group=body;grade>=3]` |
| heaven-grade refined beast blood | medicine | 3 | basic | Blood4 x1 | `1x[kind=core;group=body;grade>=4]; 3x[kind=remains;grade>=2]` |
| heaven-grade medicinal bath | medicine | 3 | basic | Bath4 x1 | `3x[kind=herb-vitality;grade>=3]; 2x[kind=mineral;grade>=3]; 1x[kind=core;group=body;grade>=4]; 2x[kind=remains;grade>=2]` |
| heaven-grade tendon-tempering pill | pill | 3 | basic | Pill4 x3 | `3x[kind=herb-vitality;grade>=3]; 1x[kind=core;group=body;grade>=4]` |
| heaven-mending pill | pill | 3 | SlipHeal4 | PillHeal4 x1 | `2x[kind=herb-restorative;grade>=3]; 1x[kind=advanced;grade>=4]; 1x[kind=core;group=spirit; body;grade>=4]; 1x[kind=essence;affinity=leaf; grain; wisp; feather;grade>=2]` |
| mountain-bone pill | pill | 2 | SlipHeart | PillIron3 x2 | `1x[kind=herb-vitality;grade>=3]; 1x[kind=mineral;grade>=3]; 1x[kind=core;group=body;grade>=3]; 1x[kind=signature;theme=draconic; vital;grade>=1]` |
| still-lake pill | pill | 2 | SlipLamp | PillSpirit3 x2 | `1x[kind=herb-spirit;grade>=3]; 1x[kind=purifier;grade>=3]; 1x[kind=core;group=spirit;grade>=3]; 1x[kind=signature;theme=spirit; pure;grade>=1]` |
| gale-step pill | pill | 2 | SlipGale | PillSwift2 x2 | `2x[kind=elemental-plant;affinity=feather]; 1x[kind=herb-spirit;grade>=3]; 1x[kind=core;group=wonder;grade>=3]; 1x[kind=essence;affinity=feather; wisp;grade>=1]` |
| willow-body pill | pill | 0 | SlipWillow | PillWillow1 x3 | `1x[kind=herb-spirit;grade>=1]; 1x[kind=herb-restorative;grade>=1]; 1x[kind=essence;affinity=leaf; grain; feather;grade>=0]` |
| reed-in-the-storm pill | pill | 1 | SlipWillow | PillWillow2 x2 | `1x[kind=herb-spirit;grade>=2]; 1x[kind=elemental-plant;affinity=feather]; 1x[kind=essence;affinity=leaf; feather;grade>=1]; 1x[kind=core;group=wonder;grade>=1]` |
| monkey-limb pill | pill | 0 | SlipWillow | PillMonkey1 x3 | `1x[kind=herb-vitality;grade>=1]; 1x[kind=fungus;grade>=1]; 1x[kind=core;group=body;grade>=0]` |
| gibbon-limb pill | pill | 1 | SlipWillow | PillMonkey2 x2 | `1x[kind=herb-vitality;grade>=2]; 1x[kind=fungus;grade>=2]; 1x[kind=core;group=body;grade>=2]; 1x[kind=signature;theme=wonder; venom;grade>=0]` |
| ox-marrow pill | pill | 0 | SlipHeart | PillOx1 x3 | `2x[kind=herb-vitality;grade>=1]; 1x[kind=mineral;grade>=1]; 1x[kind=remnant]` |
| mountain-heart pill | pill | 1 | SlipHeart | PillHeart2 x2 | `1x[kind=mineral;grade>=2]; 1x[kind=herb-spirit;grade>=2]; 1x[kind=core;group=spirit;grade>=1]` |
| lamp-oil pill | pill | 1 | SlipLamp | PillLamp2 x2 | `1x[kind=fungus;grade>=2]; 1x[kind=herb-spirit;grade>=2]; 1x[kind=essence;affinity=flame; ray;grade>=0]` |
| silver-tongue pill | pill | 1 | SlipLamp | PillTongue2 x2 | `1x[kind=purifier;grade>=2]; 1x[kind=herb-restorative;grade>=2]; 1x[kind=signature;theme=pure; wonder;grade>=0]` |
| cloud-sandal pill | pill | 0 | SlipRoad | PillCloud1 x3 | `1x[kind=fungus;grade>=1]; 1x[kind=herb-spirit;grade>=1]; 1x[kind=essence;affinity=feather; wisp;grade>=0]` |
| porter's pill | pill | 0 | SlipRoad | PillPorter1 x3 | `2x[kind=herb-vitality;grade>=1]; 1x[kind=essence;affinity=rock; chain;grade>=0]` |
| four-walls pill | pill | 2 | SlipWalls | PillWalls3 x2 | `1x[kind=elemental-plant;affinity=flame]; 1x[kind=elemental-plant;affinity=frost]; 1x[kind=elemental-plant;affinity=bolt]; 1x[kind=essence;affinity=flame; frost; bolt; acid;grade>=1]; 1x[kind=core;group=wonder;grade>=2]` |
| two-ended candle pill | pill | 2 | SlipGale | PillCandle3 x2 | `1x[kind=elemental-plant;affinity=flame]; 1x[kind=herb-vitality;grade>=3]; 1x[kind=core;group=wonder;grade>=3]; 1x[kind=signature;theme=infernal;grade>=1]` |
| spring-without-end elixir | medicine | 3 | SlipHeal4 | ElixirRegen4 x1 | `2x[kind=herb-restorative;grade>=3]; 1x[kind=advanced;grade>=4]; 1x[kind=purifier;grade>=3]; 1x[kind=core;grade>=4]` |
| morning-eye wash | medicine | 0 | SlipEyes | Eyewash1 x3 | `1x[kind=purifier;grade>=1]; 1x[kind=herb-restorative;grade>=1]; 1x[kind=essence;affinity=drop; ray; wisp;grade>=0]` |
| long-road liniment | medicine | 1 | SlipEyes | Liniment2 x2 | `1x[kind=herb-vitality;grade>=2]; 1x[kind=fungus;grade>=1]; 1x[kind=essence;affinity=bone; scale; rock; chain; shard]` |
| nine-boilings decoction | medicine | 2 | SlipBitter | Decoction3 x2 | `1x[kind=purifier;grade>=3]; 1x[kind=fungus;grade>=3]; 1x[kind=herb-restorative;grade>=2]; 1x[kind=signature;theme=vital; venom;grade>=1]` |
| cold tea for lovers | medicine | 1 | SlipCalm | ColdTea2 x2 | `1x[kind=purifier;grade>=1]; 1x[kind=elemental-plant;affinity=frost]; 1x[kind=signature;theme=spirit; wonder;grade>=0]` |
| settled-stomach powder | medicine | 0 | SlipBitter | Stomach1 x3 | `1x[kind=purifier;grade>=1]; 1x[kind=fungus;grade>=1]; 1x[kind=remnant]` |
| steady-hand drops | medicine | 0 | SlipCalm | Steady1 x3 | `1x[kind=herb-restorative;grade>=1]; 1x[kind=herb-spirit;grade>=1]; 1x[kind=remnant]` |
| willow-leaf charm | treasure | 1 | SlipCharms | TalismanWillow x1 | `1x[kind=herb-spirit;grade>=1]; 1x[kind=herb-restorative;grade>=1]; 1x[kind=core;group=wonder;grade>=1]; 1x[kind=essence;affinity=leaf; feather;grade>=0]` |
| cloud-sandal charm | treasure | 1 | SlipRoad | CharmCloud x1 | `1x[kind=elemental-plant;affinity=feather]; 1x[kind=mineral;grade>=1]; 1x[kind=core;group=wonder;grade>=1]; 1x[kind=signature;theme=wonder;grade>=0]` |
| vitriol-seal relic | treasure | 2 | SlipCharms | SealVitriol x1 | `2x[kind=fungus;grade>=2]; 1x[kind=essence;affinity=acid;grade>=2]; 1x[kind=core;group=wonder;grade>=3]; 1x[kind=signature;theme=venom;grade>=1]` |
| bell of the still pond | treasure | 2 | SlipCalm | BellStill x1 | `1x[kind=mineral;grade>=3]; 2x[kind=purifier;grade>=2]; 1x[kind=core;group=spirit;grade>=3]; 1x[kind=signature;theme=pure;grade>=1]` |
| gale drum | treasure | 2 | SlipGale | DrumGale x1 | `2x[kind=elemental-plant;affinity=feather]; 1x[kind=essence;affinity=feather; bolt;grade>=2]; 1x[kind=core;group=body;grade>=3]; 1x[kind=signature;theme=wonder;grade>=1]` |
| nine-springs ewer | treasure | 3 | SlipEwer | EwerSprings x1 | `2x[kind=mineral;grade>=3]; 2x[kind=purifier;grade>=3]; 1x[kind=core;group=spirit;grade>=4]; 1x[kind=signature;theme=pure; vital;grade>=2]` |
| refill a nine-springs ewer (+1 charge) | refill | 2 | SlipEwer | EwerSprings x0 | `1x[kind=herb-restorative;grade>=2]; 2x[kind=purifier;grade>=2]` |
| mirror of the four walls | treasure | 3 | SlipWalls | MirrorWalls x1 | `2x[kind=advanced;grade>=4]; 1x[kind=mineral;grade>=3]; 1x[kind=core;group=wonder;grade>=5]; 1x[kind=signature;theme=wonder;grade>=2]` |
| needle-grass dagger | treasure | 2 | SlipForge2 | DaggerNeedle x1 | `1x[kind=mineral;grade>=2]; 1x[kind=elemental-plant;affinity=bolt]; 1x[kind=core;group=body;grade>=2]; 1x[kind=signature;theme=venom; might;grade>=1]` |
| moonwood axe | treasure | 3 | SlipForge2 | AxeMoonwood x1 | `1x[kind=mineral;grade>=3]; 1x[kind=herb-spirit;grade>=3]; 1x[kind=advanced;grade>=4]; 1x[kind=core;group=body;grade>=4]; 1x[kind=signature;theme=vital; spirit;grade>=2]` |
| mist-straw sandals | treasure | 1 | SlipForge2 | SandalsCloud x1 | `1x[kind=elemental-plant;affinity=feather]; 1x[kind=herb-vitality;grade>=2]; 1x[kind=core;group=wonder;grade>=1]; 1x[kind=signature;theme=wonder; vital;grade>=0]` |
| ferryman's bamboo hat | treasure | 1 | SlipForge2 | HatBamboo x1 | `1x[kind=purifier;grade>=2]; 1x[kind=herb-spirit;grade>=1]; 1x[kind=core;group=spirit;grade>=1]; 1x[kind=signature;theme=venom; spirit;grade>=0]` |
| mortal-grade bone-setter's salve | medicine | 0 | SlipMarrow | Salve1 x3 | `1x[kind=herb-restorative;grade>=1]; 1x[kind=fungus;grade>=1]; 1x[kind=core;group=body;grade>=0]` |
| mortal-grade marrow broth | medicine | 0 | SlipMarrow | Broth1 x2 | `1x[kind=herb-restorative;grade>=1]; 1x[kind=herb-vitality;grade>=1]; 1x[kind=core;group=body;grade>=0]; 1x[kind=remains; remnant]` |
| mortal-grade tiger-bone wine | medicine | 0 | SlipMarrow | Wine1 x1 | `1x[kind=purifier;grade>=1]; 1x[kind=herb-vitality;grade>=1]; 1x[kind=core;group=body;grade>=0]; 2x[kind=remains; remnant]` |
| earth-grade bone-setter's salve | medicine | 1 | SlipMarrow | Salve2 x3 | `1x[kind=herb-restorative;grade>=2]; 1x[kind=fungus;grade>=2]; 1x[kind=core;group=body;grade>=1]` |
| earth-grade marrow broth | medicine | 1 | SlipMarrow | Broth2 x2 | `1x[kind=herb-restorative;grade>=2]; 1x[kind=herb-vitality;grade>=2]; 1x[kind=core;group=body;grade>=2]; 1x[kind=remains;grade>=1]` |
| earth-grade tiger-bone wine | medicine | 1 | SlipMarrow | Wine2 x1 | `1x[kind=purifier;grade>=2]; 1x[kind=herb-vitality;grade>=2]; 1x[kind=core;group=body;grade>=2]; 2x[kind=remains;grade>=1]` |
| sky-grade bone-setter's salve | medicine | 2 | SlipMarrow | Salve3 x3 | `1x[kind=herb-restorative;grade>=3]; 1x[kind=fungus;grade>=3]; 1x[kind=core;group=body;grade>=3]` |
| sky-grade marrow broth | medicine | 2 | SlipMarrow | Broth3 x2 | `1x[kind=herb-restorative;grade>=3]; 1x[kind=herb-vitality;grade>=3]; 1x[kind=core;group=body;grade>=3]; 1x[kind=remains;grade>=2]` |
| sky-grade tiger-bone wine | medicine | 2 | SlipMarrow | Wine3 x1 | `1x[kind=purifier;grade>=3]; 1x[kind=herb-vitality;grade>=3]; 1x[kind=core;group=body;grade>=3]; 2x[kind=remains;grade>=2]` |
| heaven-grade bone-setter's salve | medicine | 3 | SlipMarrow | Salve4 x3 | `1x[kind=herb-restorative;grade>=3]; 1x[kind=fungus;grade>=3]; 1x[kind=core;group=body;grade>=4]` |
| heaven-grade marrow broth | medicine | 3 | SlipMarrow | Broth4 x2 | `1x[kind=herb-restorative;grade>=3]; 1x[kind=herb-vitality;grade>=3]; 1x[kind=core;group=body;grade>=4]; 1x[kind=remains;grade>=2]` |
| heaven-grade tiger-bone wine | medicine | 3 | SlipMarrow | Wine4 x1 | `1x[kind=purifier;grade>=3]; 1x[kind=herb-vitality;grade>=3]; 1x[kind=core;group=body;grade>=4]; 2x[kind=remains;grade>=2]` |
| Vein Opening 1 | refinement | 0 | basic | refines spiritual artifact | `1x[kind=core;group=wonder;grade>=1]; 1x[kind=essence;grade>=1]; 1x[kind=herb-spirit;grade>=2]` |
| Vein Opening 2 | refinement | 1 | SlipArsWorn | refines spiritual artifact | `1x[kind=core;group=wonder;grade>=2]; 1x[kind=essence;grade>=2]; 1x[kind=herb-spirit;grade>=3]` |
| Vein Opening 3 | refinement | 2 | SlipArsHeaven | refines spiritual artifact | `1x[kind=core;group=wonder;grade>=3]; 1x[kind=essence;grade>=2]; 1x[kind=signature;grade>=2]` |
| jade ward talisman | treasure | 1 | SlipTalisman | TalismanWard x1 | `2x[kind=herb-spirit;grade>=1]; 1x[kind=mineral;grade>=1]; 1x[kind=core;group=spirit;grade>=1]; 1x[kind=essence;grade>=0]` |
| ironbark guardian talisman | treasure | 1 | SlipTalisman | TalismanIron x1 | `1x[kind=herb-vitality;grade>=1]; 1x[kind=mineral;grade>=1]; 1x[kind=core;group=body;grade>=1]; 1x[kind=signature;theme=draconic; vital;grade>=0]` |
| ember-seal relic | treasure | 2 | SlipSeals | SealEmber x1 | `2x[kind=elemental-plant;affinity=flame]; 1x[kind=essence;affinity=flame;grade>=2]; 1x[kind=core;group=wonder;grade>=3]; 1x[kind=signature;theme=infernal;grade>=1]` |
| rime-seal relic | treasure | 2 | SlipSeals | SealRime x1 | `2x[kind=elemental-plant;affinity=frost]; 1x[kind=essence;affinity=frost;grade>=2]; 1x[kind=core;group=wonder;grade>=3]; 1x[kind=signature;theme=spirit;grade>=1]` |
| thunder-seal relic | treasure | 2 | SlipSeals | SealThunder x1 | `2x[kind=elemental-plant;affinity=bolt]; 1x[kind=essence;affinity=bolt;grade>=2]; 1x[kind=core;group=wonder;grade>=3]; 1x[kind=signature;theme=wonder;grade>=1]` |
| spirit-mending gourd | treasure | 2 | SlipVessel | GourdMending x1 | `3x[kind=herb-restorative;grade>=2]; 1x[kind=mineral;grade>=2]; 1x[kind=core;group=body;grade>=3]; 1x[kind=signature;theme=vital;grade>=2]` |
| refill a spirit-mending gourd (+1 charge) | refill | 1 | SlipVessel | GourdMending x0 | `2x[kind=herb-restorative;grade>=2]; 1x[kind=purifier;grade>=1]` |
| heaven-gazing amulet | treasure | 3 | SlipAmulet | AmuletHeaven x1 | `2x[kind=advanced;grade>=4]; 2x[kind=herb-spirit;grade>=3]; 1x[kind=core;group=spirit;grade>=5]; 1x[kind=alignment;align=Holy;grade>=2]` |
| qi-tempered jian | treasure | 3 | SlipForge | JianQiTempered x1 | `2x[kind=mineral;grade>=3]; 1x[kind=advanced;grade>=4]; 1x[kind=core;group=body;grade>=4]; 1x[kind=signature;theme=might; infernal;grade>=2]` |
| spirit-grain staff | treasure | 2 | SlipForge | StaffSpirit x1 | `2x[kind=mineral;grade>=2]; 1x[kind=herb-restorative;grade>=2]; 1x[kind=core;group=body;grade>=2]; 1x[kind=signature;theme=vital; might;grade>=1]` |
| cloud-silk robe | treasure | 2 | SlipForge | RobeCloud x1 | `2x[kind=herb-spirit;grade>=2]; 1x[kind=mineral;grade>=2]; 1x[kind=core;group=spirit;grade>=3]; 1x[kind=signature;theme=wonder; pure;grade>=2]` |
| jade-scale vest | treasure | 2 | SlipForge | VestJadeScale x1 | `2x[kind=herb-vitality;grade>=2]; 2x[kind=mineral;grade>=2]; 1x[kind=core;group=body;grade>=2]; 1x[kind=signature;theme=draconic; vital;grade>=1]` |
| Bastion 1 | refinement | 0 | basic | refines armour | `1x[kind=core;group=body;grade>=1]; 1x[kind=signature;theme=vital; draconic;grade>=0]; 1x[kind=mineral;grade>=1]` |
| Bastion 2 | refinement | 1 | SlipRefine2 | refines armour | `1x[kind=core;group=body;grade>=2]; 1x[kind=signature;theme=vital; draconic;grade>=1]; 2x[kind=mineral;grade>=2]` |
| Bastion 3 | refinement | 2 | SlipRefine3 | refines armour | `1x[kind=core;group=body;grade>=3]; 1x[kind=signature;theme=vital; draconic;grade>=2]; 2x[kind=mineral;grade>=3]` |
| Spirit Ward 1 | refinement | 0 | basic | refines armour | `1x[kind=core;group=spirit;grade>=1]; 1x[kind=signature;theme=spirit; pure;grade>=0]; 1x[kind=herb-spirit;grade>=1]` |
| Spirit Ward 2 | refinement | 1 | SlipRefine2 | refines armour | `1x[kind=core;group=spirit;grade>=2]; 1x[kind=signature;theme=spirit; pure;grade>=1]; 2x[kind=herb-spirit;grade>=2]` |
| Spirit Ward 3 | refinement | 2 | SlipRefine3 | refines armour | `1x[kind=core;group=spirit;grade>=3]; 1x[kind=signature;theme=spirit; pure;grade>=2]; 1x[kind=herb-spirit;grade>=3]` |
| Elemental Attunement 1 | refinement | 0 | basic | refines armour | `1x[kind=core;group=wonder;grade>=1]; 1x[kind=essence;affinity=flame; frost; bolt; acid;grade>=0]; 1x[kind=mineral;grade>=1]` |
| Elemental Attunement 2 | refinement | 1 | SlipRefine2 | refines armour | `1x[kind=core;group=wonder;grade>=2]; 1x[kind=essence;affinity=flame; frost; bolt; acid;grade>=1]; 1x[kind=mineral;grade>=2]` |
| Elemental Attunement 3 | refinement | 2 | SlipRefine3 | refines armour | `1x[kind=core;group=wonder;grade>=3]; 1x[kind=essence;affinity=flame; frost; bolt; acid;grade>=2]; 2x[kind=mineral;grade>=2]` |
| Sanctified Ward 1 | refinement | 0 | SlipSanctify | refines armour | `1x[kind=alignment;align=Holy;grade>=1]; 1x[kind=core;group=spirit;grade>=2]; 1x[kind=signature;theme=pure;grade>=1]` |
| Sanctified Ward 2 | refinement | 1 | SlipSanctify | refines armour | `1x[kind=alignment;align=Holy;grade>=2]; 1x[kind=core;group=spirit;grade>=3]; 1x[kind=signature;theme=pure;grade>=2]` |
| Keen Edge 1 | refinement | 0 | basic | refines weapon | `1x[kind=core;group=body;grade>=1]; 1x[kind=signature;theme=might; infernal;grade>=0]; 1x[kind=mineral;grade>=1]` |
| Keen Edge 2 | refinement | 1 | SlipRefine2 | refines weapon | `1x[kind=core;group=body;grade>=2]; 1x[kind=signature;theme=might; infernal;grade>=1]; 2x[kind=mineral;grade>=2]` |
| Keen Edge 3 | refinement | 2 | SlipRefine3 | refines weapon | `1x[kind=core;group=body;grade>=3]; 1x[kind=signature;theme=might; infernal;grade>=2]; 2x[kind=mineral;grade>=3]` |
| Piercing Focus 1 | refinement | 0 | basic | refines weapon | `1x[kind=core;group=wonder;grade>=1]; 1x[kind=signature;theme=wonder; venom;grade>=0]; 1x[kind=herb-spirit;grade>=1]` |
| Piercing Focus 2 | refinement | 1 | SlipRefine2 | refines weapon | `1x[kind=core;group=wonder;grade>=2]; 1x[kind=signature;theme=wonder; venom;grade>=1]; 2x[kind=herb-spirit;grade>=2]` |
| Piercing Focus 3 | refinement | 2 | SlipRefine3 | refines weapon | `1x[kind=core;group=wonder;grade>=3]; 1x[kind=signature;theme=wonder; venom;grade>=2]; 1x[kind=herb-spirit;grade>=3]` |
| Baneful Edge 1 | refinement | 0 | SlipSanctify | refines weapon | `1x[kind=alignment;align=Demonic;grade>=1]; 1x[kind=core;group=spirit;grade>=2]; 1x[kind=signature;theme=infernal;grade>=1]` |
| Baneful Edge 2 | refinement | 1 | SlipSanctify | refines weapon | `1x[kind=alignment;align=Demonic;grade>=2]; 1x[kind=core;group=spirit;grade>=3]; 1x[kind=signature;theme=infernal;grade>=2]` |
| Cooldown Tempering 1 | refinement | 0 | basic | refines artifact | `1x[kind=core;grade>=2]; 1x[kind=signature;grade>=1]; 2x[kind=herb-spirit;grade>=2]` |
| Cooldown Tempering 2 | refinement | 1 | SlipRefine2 | refines artifact | `1x[kind=core;grade>=3]; 1x[kind=signature;grade>=2]; 1x[kind=advanced;grade>=4]` |

Ingredient pattern keys: `kind` (core, signature, remnant, essence, alignment, herb-*, mineral, fungus, purifier, elemental-plant, advanced), `grade>=N`, `group` (body, spirit, wonder cores), `theme` (lineage signature theme), `affinity` (element or the listed elements).

## Spiritual treasures

| Item | Type | Boon | Magnitude | Duration | Cooldown | Charges |
|---|---|---|---|---|---|---|
| jade ward talisman | activated | spiritward | 6 | 20 | 150 | 0 |
| ironbark guardian talisman | activated | ironbone | 3 | 20 | 150 | 0 |
| ember-seal relic | activated | ward_flame | 40 | 40 | 250 | 0 |
| rime-seal relic | activated | ward_frost | 40 | 40 | 250 | 0 |
| thunder-seal relic | activated | ward_bolt | 40 | 40 | 250 | 0 |
| spirit-mending gourd | activated | heal | 30 | 0 | 20 | 3 |
| heaven-gazing amulet | activated | fortify | 3 | 30 | 500 | 0 |
| willow-leaf charm | activated | willow | 4 | 20 | 150 | 0 |
| cloud-sandal charm | activated | stride | 40 | 20 | 150 | 0 |
| vitriol-seal relic | activated | ward_acid | 40 | 40 | 250 | 0 |
| bell of the still pond | activated | cleanse | 0 | 0 | 200 | 0 |
| gale drum | activated | swift | 12 | 20 | 250 | 0 |
| nine-springs ewer | activated | regen | 6 | 10 | 30 | 3 |
| mirror of the four walls | activated | walls | 30 | 30 | 500 | 0 |
| qi-tempered jian | equipment:weapon |  |  |  |  |  |
| spirit-grain staff | equipment:weapon |  |  |  |  |  |
| cloud-silk robe | equipment:armor |  |  |  |  |  |
| jade-scale vest | equipment:armor |  |  |  |  |  |

Activate a treasure from its inventory actions. A refused activation (cooldown, boon rules) never uses a charge.

## Known limits

See [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md). The exact design and exploit analysis are summarised in the [CHANGELOG](../CHANGELOG.md).

