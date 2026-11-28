# The Doomsday Scientist: the drawer

## Opening

I keep a drawer in the special weapons lab. Everything in it is a drawing that works. That is the problem with the drawer. Each page was killed in committee, not because the physics failed, but because the physics held. You are going to ask me to open it. You will ask on the worst night of the war, when the sky is full of their hulls and your cities are burning. I will open it, I will say yes, and I will be right to. The cost will not be a number on a bar. The cost will be the planet. Read each page before you sign it.

## The ladder: how the drawer opens

**What already exists in the code.** `G.stab` is raw stability. `effStab()` subtracts research unrest and city losses. `G.stabCap` is the ceiling that Comms Towers, Propaganda Bureaus and Radar raise. There is already a capitulation crisis (`G.crisis`) with a recovery ramp. The event engine (`checkEvents`, `fireEvent`, `EVENTS_LIVE`) is built and dormant. `society(kind)` repaints the sky and tints the screen with dystopia, verdant and machine looks.

**What is new.** A Desperation scan, run once a second beside `checkEvents`. It only runs while `EVENTS_LIVE` is true. I propose the Desperation layer be the first batch of events that justifies flipping that flag.

1. **Dread.** A single number, 0 to 100, that measures how scared your own people are. Dread rises when buildings, units and cities are destroyed, and when the fleet lands somewhere new. It rises further if you use psionic terror or the Mind-Forge. Dread falls slowly when nothing is dying. It is the only input the player cannot buy. It is not stability. Stability can be rebuilt. Dread is memory.
2. **Offer chance.** Every ten seconds, each unlocked gambit rolls. The base chance is small. Three things multiply it: how far effective stability is below the cap, how much of the Dread bar is full, and how much of the fleet is still alive. If all three are bad, the offers come fast. If you are winning, none ever come.
3. **Tier gates.** Dread decides which pages open. Below 30, only the mild pages. From 30 to 60, the planetary pages. Above 60, the pages that end the world. Scaring your own population, by any cause, opens the heavy pages sooner.
4. **The offer.** A modal pops with a plain headline, one honest line about what it does to them, and one honest line about what it does to us. The buttons are YES and NO. Under the buttons sits a cooldown. A refused offer does not return for about two minutes. If you say NO three times in a row, Dread cools a little. Refusing is a choice with a payoff, so it does not feel like a missed turn.
5. **The One-Button Law.** Yes starts the gambit. Nothing is aimed. No building is picked. No unit is steered. Where a gambit needs a place, the game chooses the sensible place and shows it on the offer.
6. **Gates.** An offer only exists if you own the listed research. A player who skipped the research never sees the page.

**Things that stay the same.** Strikes still cost what they cost. Stability is still lost only by what is destroyed, plus decisions. No gambit takes stability from your own weapons. The cost is paid after the choice, in the world.

## The gambits

Rough build size is in lines of code, small meaning under 150, medium 150 to 400, large over 400.

### 1. Grey Goo Seed
- **What it is.** A swarm of self-copying nanites is released at the enemy's densest landing zone. It eats everything made of metal in the area, theirs and yours, and it spreads.
- **Basis.** Real. Von Neumann self-replicators are a standard thought experiment. Eric Drexler's grey goo scenario is the classic. The limit is energy and raw material, not cleverness. A real swarm stalls when it runs out of the right atoms.
- **Gate.** Research Nanotechnology and Sky Fortresses. Needs the Nanite Foundry standing.
- **Window.** Prep. The seed takes about 60 seconds to cook. It can be shot down in its launch canister, which is slow and visible.
- **Effect on the enemy.** A moving patch that dissolves enemy hulls, ground units and landers inside it. It does little to flying units. It slows the invasion on the ground for several minutes.
- **Cost to the planet and society.** The patch does not stop. It crawls along the line, eating cities, factories and your own army. Each minute it grows. It is only halted by burning it out with a nuke on its edge, which costs a city. After the fleet is dead, the goo still moves. Society shifts to machine, permanently.
- **Loss screen.** If you win but the goo is not contained: *THE GOO WON. IT ATE THE FLEET, THEN THE CONTINENT.* If the goo reaches the capital: *THE SEED ATE US ALL. THE FLEET LEFT. NOTHING ELSE DID.*
- **Size.** Medium.

### 2. Burn the Thermosphere
- **What it is.** Detonate a chain of high-altitude fusion warheads to heat the thermosphere and the layer below. Any hull in orbit that is held there by drag, or that re-enters through it, burns.
- **Basis.** Real. Starfish Prime in 1962 showed that a megaton burst in space lights the sky and kills satellites. Heating the upper atmosphere also raises drag on everything in low orbit. A chain of bursts could do it for weeks.
- **Gate.** Research Space Age and Orbital Command. Needs Uranium Enrichment and a Space Center for the lift.
- **Window.** Prep. The chain needs about 40 seconds to arm and cannot be steered. It is visible to the fleet, which will try to intercept the launches.
- **Effect on the enemy.** Everything in orbit and the upper sky takes steady damage for several minutes. Their drop pods lose accuracy and burn up more often.
- **Cost.** Every satellite you own is lost. Every unit with an orbital role is lost. The sky glows red for the rest of the game, and your radar range falls by half. Your own space units cannot be built again. The aurora is the first sign. The long-term sign is the cancer rate.
- **Loss screen.** If the fleet survives the burn: *WE SET THE SKY ON FIRE. THEY WALKED THROUGH IT.* If you win: *THE SKY BURNED. SO DID EVERYTHING THAT USED IT.*
- **Size.** Medium.

### 3. Ignite the Atmosphere
- **What it is.** The cheap, final version of gambit 2. It sets off a runaway reaction in the lower air.
- **Basis.** Real as a fear, false as physics. In 1942 Teller worried that a fission bomb might ignite nitrogen and burn the world. Bethe's calculation said no. In our game I make Bethe wrong, and the lab says so on the offer. That is the honest hook. The scientist knows it is probably impossible and offers it anyway.
- **Gate.** Research Antimatter and Particle Beams. Needs an Antimatter Extractor with a full tank.
- **Window.** Prep. The chain takes two minutes to charge. It cannot be intercepted once it fires. It can be stopped before, by killing the extractor.
- **Effect on the enemy.** Everything in the air line burns. The fleet loses most of its flying hulls and orbital units at once.
- **Cost.** A random 40 percent of all your cities are also in the burn. The rest of the game is a ground war in a burned sky. Dread goes to maximum.
- **Loss screen.** The page offers two endings. If the whole fleet dies: *THE AIR BURNED. THEY BURNED WITH IT. WE ARE THE ONLY ONES LEFT, AND WE ARE ASH.* If the chain fizzles: *IT WAS NEVER GOING TO WORK. WE STILL PAID FOR IT.*
- **Size.** Small. A screen flash, an area damage tick, and the loss text.

### 4. The Spinning Ring
- **What it is.** A plasma ring that circles the planet at the equator, kept alive by your own power plants. It does damage to everything it crosses, and it grows hotter every minute you keep it running.
- **Basis.** Sci-fi with a logic. A ring of ionized gas held by magnetic fields is a tokamak bent around the planet. It needs power, and the power draw grows with its radius and temperature. Plasma is hard to hold. Every minute it runs, it leaks a little more.
- **Gate.** Research Plasma Weapons, Particle Beams and Directed Energy. Needs a Superconductor Facility and three Power Plants.
- **Window.** Prep. It takes 90 seconds to build the first loop. During that time, its first segment is a single fragile node that can be bombed.
- **Effect on the enemy.** Every enemy that crosses the ring takes damage per second. At first the damage is small. It doubles every minute. After five minutes it kills anything.
- **Cost.** It burns your power. Income falls per minute. The ring also hits your own cities when it spins past. There is a standing choice, one button: SPIN DOWN. If you refuse, the ring keeps growing. At full spin the planet is cut in two.
- **Loss screen.** If you never spin it down: *THE RING WON THE WAR AND KEPT GOING. NOBODY CAME BACK FROM THE EQUATOR.* If it takes the capital: *WE BUILT A SUN AROUND OUR OWN HOUSE.*
- **Size.** Large.

### 5. Capture an Asteroid
- **What it is.** Tow a rock into orbit during prep, then drop it where the fleet lands.
- **Basis.** Real. A small asteroid can be moved by a tug with a long burn, or by a slow gravity pull from a heavy spacecraft. The energy is the only problem. A 500-metre rock at orbital speed carries as much energy as thousands of nukes. The tricky part is the aim. The fix is patience.
- **Gate.** Research Space Age, Orbital Command and Telekinesis. Needs a Space Station and a Tractor Beam.
- **Window.** Prep only. The rock takes the whole prep to catch. The fleet can see it coming and may kill the tug.
- **Effect on the enemy.** One enormous impact. It kills the landing zone, the nearest hulls, and raises a dust cloud that blinds everyone for three minutes.
- **Cost.** An impact winter. Income falls and stays down. A third of the cities near the impact are lost. A tidal wave follows if it lands near water.
- **Loss screen.** If the rock hits your own cities: *THE ROCK CAME HOME. WE WERE UNDER IT.* If it works: *WE THREW A MOUNTAIN. THE WINTER IS LONG.*
- **Size.** Medium.

### 6. The Mantle Lance
- **What it is.** A drilled shaft to the mantle, packed with a warhead, fired to open a volcano under the enemy landing zone.
- **Basis.** Real in principle. Large underground bursts can fracture rock and pressure magma. The Mantle Forge already buries itself. This is the same hole, used as a weapon.
- **Gate.** Research Automation and Nuclear access via Uranium Enrichment. Needs a Mantle Forge built underground.
- **Window.** Prep. The shaft is dug over about 60 seconds. It cannot be intercepted. It can be hit by a counter-nuke.
- **Effect on the enemy.** A lava flow and ash fall across the zone. Ground landers die, and the lava blocks that part of the line for a long while. Hulls in the ash take damage.
- **Cost.** Ash blots out the sun. Income falls. Part of the line becomes lava for the rest of the game, and your own units on that part die.
- **Loss screen.** If it erupts too wide: *THE MOUNTAIN WOKE UP. IT DID NOT STOP AT THE FLEET.*
- **Size.** Medium.

### 7. The Quiet Air
- **What it is.** A toxin is released into the whole atmosphere. It is harmless to the Superhuman Cadre and bad for everyone else, yours and theirs.
- **Basis.** Real chemistry, bleak logic. Chlorine and nerve agents are heavier than air, and they settle in low places. A modified protein that only a modified body can break down is plausible for engineered humans. The enemy is probably biological in its crews, so the gas works on them too.
- **Gate.** Research Superhumans and Cloning Vats. Needs a Gene Facility. You must own at least a few Superhuman Cadre.
- **Window.** Prep. The release needs 60 seconds and cannot be intercepted. The enemy cannot see it until it works.
- **Effect on the enemy.** Slow damage to every living crew inside the cloud. Ground and low-air hulls with living crews fall first.
- **Cost.** Almost everyone who is not a Superhuman dies. Manpower collapses to a tiny trickle. Your cities empty out. The stability cap falls because the society becomes the Cadre and nobody else. Society shifts to verdant, and the sky goes green.
- **Loss screen.** If you win: *THE FLEET IS DEAD. SO IS EVERYONE WHO WAS NOT BUILT TO LIVE.* If the Cadre die too: *WE BUILT THE ONES WHO COULD SURVIVE IT. IT TURNED OUT THEY COULD NOT.*
- **Size.** Medium.

### 8. Antimatter Seeding
- **What it is.** An antimatter charge is lowered into the enemy's drop corridor and set to detonate on contact with matter.
- **Basis.** Real. Antimatter annihilation releases about a hundred times the energy of fission per kilogram. The real problem is storing it. A trap that keeps itself alive is hard to build. The Extractor already makes small amounts.
- **Gate.** Research Antimatter. Needs an Antimatter Extractor with 150 stored antimatter.
- **Window.** Prep. The charge takes about 40 seconds to prepare. It can be hit in transit, and it is tiny, so intercepting it is hard.
- **Effect on the enemy.** A huge blast in the corridor. It destroys the first wave at the landing point. The gamma burst fries any electronics in the zone.
- **Cost.** The extractor is empty for the rest of the game. A radiation belt hangs in the sky. The blast also takes the nearest city.
- **Loss screen.** If it detonates early: *THE BOTTLE BROKE. THE LAB WENT FIRST.*
- **Size.** Small.

### 9. The Terror Broadcast
- **What it is.** A psionic broadcast that terrifies every mind in range, theirs and yours. It makes the enemy hesitate. It makes your own people comply.
- **Basis.** Sci-fi with a logic. If the fleet contains minds, a mind-affecting field works on them. It also works on you, because you are standing in it. The lever is that compliance is forced. The President wanted psionics to buy order with fear.
- **Gate.** Research Psionic Studies, Telekinesis and Applied Psionics. Needs a Psionic Relay.
- **Window.** None. It is instant, and cannot be intercepted. It is visible only as a pulse in the sky.
- **Effect on the enemy.** Enemy units in range stop firing for a short time. Some turn on each other.
- **Cost.** Dread goes up sharply. Stability rises for a while because everyone obeys, then the cap falls, because terrorised people do not rebuild. Production runs faster, at the price of the cap.
- **Loss screen.** If you use it too many times: *THE PEOPLE STOPPED BEING AFRAID. THEY STOPPED BEING ANYTHING.*
- **Size.** Small.

### 10. The Mind-Forge Overload
- **What it is.** The existing Mind-Forge strike, offered with its safety off. It hits harder than ever. It also reaches into everyone who is nearby.
- **Basis.** Sci-fi, with the existing strike's own logic. The Mind-Forge is already a psionic plasma lance. Taking the limiter off is a power draw problem. The extra energy comes out through the people near it.
- **Gate.** Research Antimatter, Telekinesis and Applied Psionics. Needs Uranium. This is the same triple gate the strike already uses.
- **Window.** A single volley, charged in prep. The charge can be broken by killing the Relay.
- **Effect on the enemy.** The target zone is erased. It also kills any enemy within a wide ring.
- **Cost.** Everyone within the ring is mind-burned. Cities nearby become empty. Society shifts to dystopia. The stability cap drops for the rest of the game.
- **Loss screen.** *THE FORGE DID NOT CARE WHO WAS STANDING THERE.* If it wins the war: *WE ARE THE ONES WHO FIRED. WE WILL BE THE ONES WHO REMEMBER.*
- **Size.** Small.

### 11. The Long Winter (smog and ash cover)
- **What it is.** Burn the oil fields and the forests to fill the sky with smoke, so the fleet cannot see what you are building.
- **Basis.** Real. Soot from large fires lofts into the stratosphere and cools the surface for years. It also blocks optical sensors. Radar still sees through, so it only works on the fleet's eyes, not its radar.
- **Gate.** Research Fusion Age. Needs an Extractor on an oil node.
- **Window.** Prep. A smoke screen takes about 30 seconds to build. It cannot be intercepted.
- **Effect on the enemy.** The fleet cannot see your new buildings. It stops adapting to them, so its answers fall behind for a few minutes.
- **Cost.** Solar and surface income fall. Stability cap falls a little. Crops fail, so manpower regrows slowly.
- **Loss screen.** *WE HID THE WHOLE WORLD FROM THEM. WE ALSO HID IT FROM OURSELVES.*
- **Size.** Small.

### 12. The Orbital Tungsten Deluge
- **What it is.** A rain of kinetic rods from your orbital line, dropped at once across the whole front.
- **Basis.** Real. Kinetic bombardment needs no explosive, only mass and speed. A rod falling from orbit hits at several kilometres a second. The cost is that every rod burns as it falls, and the debris stays in orbit.
- **Gate.** Research Orbital Command. Needs Tungsten Rods on orbit.
- **Window.** The rods take 20 seconds to fall. The fleet can see them and intercept with orbital guns.
- **Effect on the enemy.** The line they landed on is erased. It kills almost any ground enemy within the corridor.
- **Cost.** Orbital debris. Every satellite you own has a chance of loss each minute afterward. It also hits your own side where your units mix with theirs.
- **Loss screen.** *WE EMPTIED THE SKY ONTO OUR OWN HEADS. THE DEBRIS IS STILL FALLING.*
- **Size.** Small.

### 13. The Deadman Charge
- **What it is.** Every city and nuclear plant you own is armed to go off if it is captured. If the enemy takes a city, the city goes up with them in it.
- **Basis.** Real. Mines and demolition charges are very old. A reactor held to meltdown is a larger version of the same.
- **Gate.** Research Uranium Enrichment as a building, not a research. This is a mid-game page. It needs a Power Plant and a city.
- **Window.** Prep. Arming takes about 30 seconds.
- **Effect on the enemy.** The enemy cannot hold a captured city. Anything in the blast goes with it.
- **Cost.** You lose every city you were going to lose anyway. Anything you did not mean to lose is lost too.
- **Loss screen.** *THEY TOOK THE CITY. THE CITY TOOK THEM. THERE WAS NO CITY AFTER.*
- **Size.** Small.

## The three worst endings, in the game's text style

- **THE GOO WON.** *The fleet is gone. The seed is not. It ate the coast on Tuesday. It ate the capital on Wednesday.*
- **THE RING.** *We kept it spinning because it was winning. It kept winning. The war ended when there was nobody left to win against.*
- **THE QUIET AIR.** *The fleet is dead. Nine in ten of us are dead. The rest of us were built for this. We will be here a long time.*

## Hot take

Do not make the loss screens punishments. Make them verdicts. If the player wins and the screen says they lost the planet, they feel it. If the player loses and the screen says they were right to try, they feel that too. The drawer should end the war in two ways: you win, and you pay, or you lose, and you were brave. Never a plain game over. And never let the ladder open an easy page before the hard ones are earned. Fear is the key. The first page should only open when your own people are afraid.
