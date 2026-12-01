# Gene Vaults: the biology of crews

*Seat: `gene-vaults`. Domain: cloning, the Gene Facility, Transhumanism, the Superhuman Cadre, militia.*

The President wants cloning to mean something, and the answer is simple: training is slow because people are slow, and biology is how you cheat that. I hold the shortcuts. A clone is a crew that skips the school, a gene-selected recruit is a crew that learns faster, a cyborg is a crew with the lessons loaded in, a Superhuman is a crew that needs no lessons, and a militiaman is a crew you got for free because the town was attacked. Each shortcut has to cost something real, or the Drill Hall's whole pipeline becomes decoration. I will not cap any of them. Each one gets a price and an enemy answer, and the stacking stays "limited only by your money".

## Where the game stands today (verified)

- **Cloning Vats** (research, `title.html:4190`): +60% manpower, +10 cap, unlocks `clone` and the Cloning Facility. It is marked dangerous (`sc: 8`).
- **Clone Battalion** (`3947`): 28 IC, 2 MP, 34 HP, 10 bodies per order. It is just a cheap weak infantryman. Nothing about it says "grown". The only clone perk is `bt *= .5` build time at `5426`.
- **Cloning Facility** (`4110`): −50% clone IC, −10% manpower on all units, **+8 army cap** (`capb: 8`), 2 MP/s.
- **Gene Facility** (`4112`): bio units +35% HP (applied at `5053`), −15% IC, and it stacks.
- **Transhumanism** (`4189`): +20% armor and damage globally, and it unlocks the Cybernetic Legion (`3946`, 230 HP, 200 IC).
- **Superhuman Cadre** (`3948`): 70 IC, 4 MP, 220 HP, flying, eye-beams. Upkeep is −3 stability cap each (`8430-8431`).
- **Militia** (`cityRecruit`, `4520-4535`): a healthy city makes 0.5 MP/s and one free garrison infantryman every 28 s (18 s for a megacity). It is paid from the garrison weight budget (`garrisonCap`, `4594`).
- **The cap** (`armyCap`, `4589`): 12 + MP/25 + bonuses, times `ARMY_WEIGHT_MULT = 6` (`4572`). It is checked when you queue a unit (`5414`). Clone and mech `isMechanical` exemptions are dead code (`5330`).

So today manpower is the crew. Cloning only discounts it, and the army cap is the real limit. Nothing here needs rewriting. It needs one new idea: **a crew has a lineage**.

## The design: LINEAGE

Every recruit that enters the Drill Hall's pipeline carries a **lineage tag**: `conscript`, `selected`, `clone`, `augmented`, `cadre` or `militia`. The tag is set when the crew is made and never changed. It sets three things: the crew's proficiency on arrival, its ceiling, and its weakness. This is one data field on a unit (`u.lin`) plus one table. The Drill Hall seat owns the proficiency ladder (Green, Regular, Veteran, Elite). I own what each lineage does on that ladder.

| Lineage | Source | Arrives as | Learns | Ceiling | Weakness |
|---|---|---|---|---|---|
| Conscript | plain Barracks / Academy | Green | normal | Elite | none |
| Selected | Gene Facility stock | Green | fast | Elite | none |
| Clone | Cloning Facility | Regular | slow | Veteran | monoculture |
| Augmented | Transhumanism | Veteran | normal | Elite | EMP / hacking |
| Cadre | Superhumans | Elite | none needed | Elite | stability |
| Militia | city, free | Green | when it survives | Regular | none |

### 1. Vat Crews (Cloning Vats and the Cloning Facility). Size M

**What the player sees and does.** The Cloning Facility gets a recruit line next to the normal pipeline. A queue entry says "CLONE BATCH". It takes **no school time** and the units roll off the line already **Regular**. This is the answer to "why is cloning useful". It is the fast road to a big army, not a strong one.

**Numbers.**
- A Facility converts IC straight into recruits at **1 recruit per 6 IC, 3 recruits/s per Facility**. Build more Facilities for more throughput.
- Clones cap at **Veteran**, not Elite. A clone has no history to learn from. A conscript who earns the Academy's Elite course beats it.
- Clone level-up needs 1.5x the kills a conscript needs.
- The +8 army cap and the −10% manpower on `cloningfac` (`4110`) go away with the cap. The Facility keeps −50% clone IC, which is now the upkeep story: a clone army is cheap to feed.
- Clone upkeep stays low, from income only, never the bank.

**The enemy's answer: THE BLIGHT (SCI-FI).** Real science: a population with one genome is exposed to one pathogen (the banana problem). Late in the invasion the fleet starts seeding a **Blight drop**. It is a cloud that deals damage over time **only to units tagged `clone`** inside it. It does nothing to humans. Its strength scales with the share of your army that is cloned. A nation that is 90% clones is hit hard. A nation that is 30% clones barely notices. That is specialisation: a huge bonus (cheap, Regular on day one) against a huge, specific counter.

**Gene diversity answers the Blight.** Each Gene Facility within the Facility's reach adds a **lineage branch**. Each branch cuts Blight damage by 12% (diminishing, not capped, and never more than a cost-limited stack). More vaults, more money, more safety. It also gives the Gene Facility a job beyond a flat HP bonus.

**Code hooks.**
- `queueUnit` at `5410-5430`: the clone path sets `u.lin = 'clone'` and the starting proficiency. The same lines (`5426`) already special-case clone speed.
- Spawn: `spawnUnit` near `5053` already branches on `d.bio`. Add a lineage and proficiency set there.
- Blight: a new enemy drop beside the existing skyfall code. It filters `u.d.clone` (already set on the def, `4034`).
- `armyCap` and `combatWeight` (`4589`, `5361`) are the quartermaster's job. I only need the cap to leave `capb` alone.

**Performance cost.** Near zero. One small integer per unit, set once. The Blight is one area test per tick against an existing unit list, and only while a cloud exists. Clone swarms already merge (`4887`).

### 2. Selected Stock (Gene Facility). Size S

**What the player sees and does.** Nothing new to click. A Gene Facility makes every **bio** recruit from a Barracks or Academy learn faster. Build more and the effect stacks.

**Numbers.** Each Facility: **−12% training time** for bio units and **+10% proficiency gain**. The existing +35% HP and −15% IC (`4112`) stay. It stacks without a cap, as long as you pay for the buildings.

**Enemy's answer.** Selected stock is a long-game buff, not a spike, so it needs no new enemy. It is also the answer to the Blight (see above), which gives the enemy a reason to hit Gene Facilities first. Killing them cuts your crew quality **and** your Blight cover.

**Code hooks.** `gmod` already holds `bioQual` and `costBio` (`4112`, applied at `5053`, `4625`). Add `bioLearn`. The Drill Hall seat's training-time function reads `bmod().bioLearn`.

**Performance cost.** Zero. A multiplier on a number already being read.

### 3. Loaded Minds (Transhumanism and the Cybernetic Legion). Size S

**What the player sees and does.** Research Transhumanism and Cybernetic Legions leave the line **Veteran**. The skills come installed. This replaces "+20% armor and damage" (`4189`), which is a global stat and not a crew story.

**Numbers.** Cyborgs arrive Veteran. They cost +40% IC for the implants (`3946` is already 200 IC, so roughly 280). They can reach Elite.

**Enemy's answer (SCI-FI).** Implants can be jammed. The enemy ECM hijacker already steals drone swarms. I ask the drone-wing seat for one extension: a **neural jammer** that drops cyborgs a proficiency tier while it is alive. It is a target for your air defense and it dies in a fight. It does not steal units.

**Code hooks.** `cyborg` already has `['mech','bio']` families (`4034`). Add a Veteran start and the IC multiplier on the def.

**Performance cost.** Zero.

### 4. The Cadre (Superhumans). Size S

**What the player sees and does.** Superhuman Cadres need **no school**. They are born Elite. The brake is what it already is: **−3 stability cap each** (`8430-8431`), shown live on the stability bar. That is the right brake. It is a real cost that scales with volume and does not touch the bank.

**Numbers.** No change to HP, damage or the 3% cost. The cost is already the design. I would add one more: a Cadre needs a **Gene Facility within reach to be grown** (one per 10 Cadres standing, not a cap, just the real building the unit needs).

**Enemy's answer.** Already in the game: Superhumans overload on missiles (`3948`, `ds`). Keep it. A nation of Cadres has fewer than ten stability points of slack, and that fear is the enemy's other weapon.

**Code hooks.** `3948`, `8430`. Mostly no change.

**Performance cost.** Zero. Cadres are individual flyers, so there is a practical ceiling (the stability floor of 20 at `8431`) and no extra code.

### 5. Militia (the Citizen Corps hook). Size S

**What the player sees and does.** Cities already muster a free militiaman every 28 s (`4535`). Today it is a plain `inf`. Under Lineage it is a **militia** crew: Green, free, and it learns **only by surviving**. A militiaman who lives through a fight becomes Regular and stays there.

**Numbers.** Ceiling Regular. Free means paid for by the garrison budget (`garrisonCap`, `4594`), upkeep `0.12` IC/s per weight (`4593`).

**Hook for the Home Front.** "Arm the Population" and the Citizen Corps (`home-front.md`, section 4) are still held. I name them only as a hook. If the President approves them, their militia would simply enter this table with a larger rate. The Levy lever in Total War also fits: it turns manpower into more recruits, and all of them arrive as the lowest lineage.

**Enemy's answer.** The Citizen Corps already names one: a Pacifier hull that shuts a city's militia down.

**Code hooks.** `cityRecruit` (`4520-4535`). `spawnGarrison('inf', ...)` takes one more argument for lineage.

**Performance cost.** The only real risk in my domain. Free units are the ones that flood a map. See hard problem 3.

## The three hardest problems

**1. If clones skip training, why would anyone train?** A free skip that is also cheap makes the Drill Hall pointless.
The fix is that the clone's shortcut is real but **bounded**. Regular on day one beats Green. It does not beat an Elite conscript, and the ceiling is Veteran. The player picks one standing mix and the One-Button Law holds: no per-unit choice, just which building you queue from. Clones win on speed and cost. Conscripts and cyborgs win on quality. The Blight punishes an all-clone nation. That is a real choice, not a trap.

**2. How do we keep the Blight from being a nerf in disguise?** It must not read as "the game says no to clones".
The Blight targets only the share of clones you chose to build, and its answer (Gene Facilities, which you want anyway) is a thing you spend money on, not a thing you are denied. A player who mixes clones with conscripts takes light damage. A player who goes all clones takes heavy damage and is told why on the HUD. If testing shows it is too harsh, tune the damage down. Do not cap clone count.

**3. How do we keep free crews (militia, clones) from drowning the frame rate once the cap is gone?**
Units are the cost, not crews. Today the cap is what keeps the unit count playable, and removing it moves that job elsewhere. My domain's contribution is small and safe: clones already merge into swarms (`4887`) and militia are bounded by `garrisonCap` (`4594`). I recommend keeping the garrison budget exactly as it is, since it is a **throughput** limit (how many Stockpiles you built), not a head-count cap. The quartermaster owns the larger question. The bio stack stays within it as long as clones always merge into swarms and the lineage tag stays one integer.

## Hot take

Cloning should be the cheap, fast, slightly fragile way to build a huge army, with a pathogen as the enemy's answer, and never the best army. A nation that mixes lineages should always beat one that bets everything on a single vat. The Gene Facility is the quiet star: it makes the crews better and it is the thing the enemy hunts when it wants your clones.
