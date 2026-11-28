# The Realist: Desperation Committee paper

## Opening

I have read every civil-defence plan the Cold War produced. Mr. President, here is the honest truth about them. A planet is hard to hurt and easy to wreck. Most of what you want to do to the Autofleet will not work. A few things will, and they are all ugly. A reactor does not explode like a bomb. A dam does not stop a spacecraft. But a flooded plain, a smoke-dark sky and a burning refinery are real, and they cost a nation its farmland, its cities and its sanity. I will tell you what each one truly does. Anything beyond science I mark SCI-FI. You will pay in land and in people.

## The ladder

**What exists in the code.** The ingredients are already there. `G.stab` is current stability, and `G.stabCap` is the ceiling, built each tick from Comms, Propaganda and Radar. `effStab()` is stability minus research unrest minus city losses. A capitulation crisis already exists (`G.crisis`, `CRISIS_SAFE_FLOOR`). The event engine, `checkEvents()` and `EVENTS_LIVE`, is built but switched off. `society(kind)` already repaints the sky for dystopia, verdant and machine. `igniteFirestorm(x)` and `charAdd` already burn and scorch ground. Buildings with `fallout: true` already breach when destroyed. Today only Uranium Enrichment has that flag.

**What is new.**
1. A **Desperation roll**, once a second. Define stress as `1 - effStab()/G.stabCap`, plus a Terror term. Below 55% of cap the roll begins. Below 35% it doubles. Offers are never made above 55%.
2. **Terror** is a new meter, 0 to 100. It rises when buildings or cities are destroyed. It also rises when you choose to scare your people: a Propaganda Bureau setting, or any earlier gambit. It decays slowly. Terror multiplies the roll chance and unlocks the darker tier of offers. This is how "more terrified, more bad things" works.
3. **Tiers.** Tier 1 is available at any low stability. Tier 2 needs Terror 30 or more. Tier 3 needs Terror 60 or more, plus a standing prep.
4. **The pool** is every gambit whose gate you hold: research done, or building standing. No research means a short pool, as the President wanted.
5. **The flow.** The offer is a popup using the dormant event engine. It names the gambit, the gate that made it possible, the cost, and the window. Two buttons: YES or NO. NO costs nothing but a cooldown of about 90 seconds on that gambit. YES starts the prep. The player never aims or steers.
6. **Total War.** Below 35% of cap, with no gambit taken, a free passive applies: units build faster at ten times the cost, or need less manpower. This is the "work harder" rule.

**Rule I would add.** Stability only falls from enemy action, never from your own weapons. A gambit may cost you stability only after the fact, as a consequence the player accepted.

## The gambits

Each gambit lists: gate, window, enemy effect, cost, ending screen, build size.

### 1. Reactor Overload (Tier 1)
- **What:** Order a Power Plant to run past its safety limits. It burns out and spills a firestorm. Choose it on a plant standing near a landing.
- **Science:** Real, but small. A reactor cannot become a nuclear bomb. A power reactor lacks the enrichment and geometry. Chernobyl was a steam explosion and a graphite fire. It killed a lot, spread contamination, and wrecked a district for decades. Good for denying ground, not for killing a fleet.
- **Gate:** a standing `powerplant`. Needs `uranenrich` standing for the "hot" version, which uses the existing `fallout` flag.
- **Window:** 20 seconds of visible warning, glow and alarms.
- **Enemy:** Ground units near it take heavy burn damage. Landings in that district are denied for a long time. Air units are untouched.
- **Cost:** The plant and the city block around it. Fallout leaves ground scorched. The hot version costs 6 stability, as the code already does for a fallout breach.
- **Ending screen:** none.
- **Build size:** tiny. Reuse `igniteFirestorm` with a larger radius and a duration.

### 2. Dam Breach (Tier 1)
- **What:** Blow a dam so a flood runs across a landing plain.
- **Science:** Real. Operation Chastise flooded the Ruhr. Water kills infantry and bogs down vehicles. It does nothing to flyers or to anything already in orbit.
- **Gate:** a **new** building, the Dam Charge, with no research. It must be built on a river or lake tile. The map already has water and a terrain tool, so a dam is a sunken basin.
- **Window:** a flood front moves downhill at visible speed. Your own low buildings are in its path too.
- **Enemy:** Ground landings in the low plain are swept and stalled. Harvesters that anchor there lose their footing.
- **Cost:** Your own farmland and any building below sea level. Your terrain code already drowns buildings that flood, which is free machinery for this.
- **Ending screen:** none.
- **Build size:** small. Needs a flood-fill along `groundY`.

### 3. Refinery Inferno (Tier 1)
- **What:** Set a fuel store or refinery alight. Oil burns for days.
- **Science:** Real. A big tank fire is nearly impossible to put out. A boilover throws burning oil far. It makes a thick black plume.
- **Gate:** an `extractor` standing on an Oil node.
- **Window:** 15 seconds of fire growth before the plume rises.
- **Enemy:** Ground fire zone, and the plume lowers visibility for the fleet's targeting a little.
- **Cost:** The Oil resource is lost for the rest of the game, along with its IC.
- **Ending screen:** none.
- **Build size:** tiny. Reuse fire zones.

### 4. The Smog Screen (Tier 2)
- **What:** Burn the oil, the forests and the cities on purpose. Fill the lower sky with soot so the fleet cannot see what you are building.
- **Science:** Real, and Cold War studies made the case. Soot in the stratosphere cuts sunlight. It does hide ground detail from visible-light and optical sensors. It does **not** hide anything from radar or infrared. Be honest about that. In the game, it blinds only optical targeting.
- **Gate:** Refinery Inferno done once, plus a standing `propaganda` bureau to make the case to the public.
- **Window:** soot takes about 60 seconds to spread.
- **Enemy:** For about 3 minutes the fleet's long-range orbital fire misses more and its landing intents cannot see your new buildings. The Autofleet's new counters stop updating.
- **Cost:** Solar income and farm yield fall. IC drops. Stability cap falls 10 points. The sky recolours dark through `society()`.
- **Ending screen:** none.
- **Build size:** medium. A sky tint, a global accuracy debuff on enemy fire, and an IC debuff.

### 5. High-Altitude EMP (Tier 2)
- **What:** Burst a nuclear warhead high over the battlefield. Everything electronic beneath fails.
- **Science:** Real. Starfish Prime in 1962 broke lights and phone links over a thousand kilometres away. A real burst fries unshielded electronics, including drones, satellites and guidance. **Be honest:** it fries yours too. Hardened military gear and buried gear survive. Autodrone shells, if built like ours, are not hardened.
- **Gate:** `uranenrich` standing, and a silo or launcher. The existing Nuclear strike already airbursts, so this is an altitude setting.
- **Window:** the missile flight time. It can be intercepted.
- **Enemy:** All drone-family enemies in range are dead or stunned. This is the President's EMP fix. Armoured ground units and non-electronic hulls are not.
- **Cost:** Your own drones, androids, satellites and un-buried electronics in range also die. Buried buildings are protected.
- **Ending screen:** none.
- **Build size:** small. Reuse the strike, add a drone-kill flag.

### 6. Salted Earth (Tier 2)
- **What:** Bury warheads under your own cities and ports to deny them if captured. Seed the ground with fallout.
- **Science:** Real. A cobalt or salted bomb makes a long-lived radiation zone. Cheap in principle, nasty in practice.
- **Gate:** `uranenrich` standing. A new buildable, the Demolition Charge, one warhead, sits under a city and takes one slot.
- **Window:** you arm it. It fires only if the city is about to be held, which the code already measures as `ct.capture` reaching 100.
- **Enemy:** The city is destroyed, and anything the enemy has captured in it dies. Their stolen production is gone. The zone is lethal to ground units for minutes.
- **Cost:** The whole city and everything standing in it. A city loss costs 12 stability by the existing rule.
- **Ending screen:** If you lose your capital this way, show "A BURNT CROWN": the city is dark, your name is on nothing.
- **Build size:** small. Hook into `ct.capture`.

### 7. Scorched Earth (Tier 2)
- **What:** Burn crops, bridges, rails and depots in the enemy's path.
- **Science:** Real. Russia used it in 1812 and 1941. The invader starves and stalls.
- **Gate:** none beyond Tier 2.
- **Window:** 30 seconds.
- **Enemy:** Ground units slow, and harvesters make less.
- **Cost:** Your own income from the burnt strip drops, and the land stays scorched for the rest of the game.
- **Ending screen:** none.
- **Build size:** small. Mark a strip with `charAdd`.

### 8. Fuel-Air Firestorm (Tier 2)
- **What:** Ignite a city on purpose. A mass fire sucks air in and burns everything.
- **Science:** Real. Hamburg and Dresden. A firestorm needs dense old buildings and calm air. It kills by heat and carbon monoxide.
- **Gate:** none beyond a standing city, plus `directedenergy` or a missile to light it.
- **Window:** about 25 seconds from lighting to full burn.
- **Enemy:** Anything inside the city footprint burns, including enemy landings.
- **Cost:** The city's districts are destroyed. You lose the city's contribution.
- **Ending screen:** none.
- **Build size:** small. Reuse `igniteFirestorm` at city scale.

### 9. Nuclear Winter (Tier 3)
- **What:** Fire many warheads onto burnable targets so soot reaches the stratosphere.
- **Science:** Real, and debated. Studies show smoke from burning cities could cool the whole planet for years and ruin harvests. It would hurt every nation, including you.
- **Gate:** `uranenrich` standing, a silo, and Smog Screen done once.
- **Window:** a long prep: you must build up a stockpile of warheads, about 90 seconds.
- **Enemy:** Weak and real. Solar-powered or surface-dependent enemies suffer. Plain armour does not care. Do not expect it to win the war.
- **Cost:** Permanent IC and manpower loss, and a stability cap loss. Terror rises.
- **Ending screen:** "THE LONG WINTER": a pale sky and a quiet map.
- **Build size:** medium.

### 10. Dust the Sky (Tier 3)
- **What:** Deliberately seed the stratosphere with sulphate aerosols to cool the world and dim the sky.
- **Science:** Real as a proposal. It is called solar geoengineering. It is cheap, it works, and it has side effects: ozone loss and ruined monsoons. It is a gambit for "min-maxing global warming."
- **Gate:** `spaceage` (to lift it), plus a Space Center.
- **Window:** takes 2 minutes to spread.
- **Enemy:** Lowers optical visibility for the fleet, as in Smog Screen, but milder and longer.
- **Cost:** Farms fail and income falls, slowly and for a long time.
- **Ending screen:** none.
- **Build size:** small.

### 11. Orbital Debris Cloud (Tier 3)
- **What:** Deliberately smash your own satellites to fill low orbit with fragments. This is the Kessler effect.
- **Science:** Real. A 2007 anti-satellite test made thousands of pieces. Debris is indiscriminate and lasts years.
- **Gate:** `spaceage` and satellites in orbit.
- **Window:** a few seconds.
- **Enemy:** Anything in low orbit takes continuous damage, including their re-entry drops. Cheap drop pods are shredded. Heavy bulwarks survive.
- **Cost:** All your own satellites and space units die. Your orbital lift is useless afterward.
- **Ending screen:** none.
- **Build size:** small.

### 12. Thermosphere Burn (Tier 3, SCI-FI)
- **What:** Set the upper air alight in a chain reaction.
- **Science:** **SCI-FI.** Real physicists checked in 1942 whether a bomb could ignite the atmosphere. It cannot. In the game, the internal logic is a special fuel that the Autofleet's ships dumped. Needs Antimatter and Void Engine.
- **Gate:** `antimatter` and `voidengine`.
- **Window:** a charge builds for 45 seconds, and a shock ring crosses the sky.
- **Enemy:** Everything above the stratosphere burns, including their parked heavy platforms.
- **Cost:** The sky goes dark for a long time. Orbital and aerial units of yours die too. Terror and stability cap fall hard.
- **Ending screen:** "THE SKY WAS ON FIRE."
- **Build size:** medium.

### 13. Cobalt Mantle (Tier 3, SCI-FI)
- **What:** A deep charge in the Mantle Forge shaft ruptures the crust to make a volcano under the landing zone.
- **Science:** **SCI-FI.** No bomb can reliably cause an eruption. The internal logic: the Forge already taps a lava layer, and a runaway cut opens a vent.
- **Gate:** a standing `mantleforge` (needs `automation`).
- **Window:** 30 seconds of tremors.
- **Enemy:** Lava and ash on a wide stretch. Ground and low air die. Ash lowers visibility.
- **Cost:** The Forge is lost, and so is the land around it.
- **Ending screen:** none.
- **Build size:** medium.

### 14. Gene Plague (Tier 3, SCI-FI)
- **What:** Fill the air with an agent that only superhumans survive.
- **Science:** **SCI-FI.** In the real world, bioweapons would hit the Autofleet's machines not at all. The internal logic: a nanite-bio agent that eats ordinary flesh. It kills your own people.
- **Gate:** `superhumans` and `biotech`, plus a standing `cloningfac`.
- **Window:** 60 seconds as it spreads.
- **Enemy:** Biological enemies, if any, die. Machines do not care. Honest use: it only helps if the fleet has a living part.
- **Cost:** Your manpower collapses. Only Superhuman Cadres remain.
- **Ending screen:** "THE LAST CHOSEN."
- **Build size:** medium.

## Honest ranking, by what really works

Reactor Overload, Dam Breach, Refinery Inferno, EMP and Salted Earth are real, small and local. Smog Screen is real but only blinds optical sensors. Nuclear Winter is real but hurts you most. Gambits 12 to 14 are SCI-FI and need the deepest research, as befits a last resort.

## Hot take

The best desperate measure is the cheapest and most boring one: the Demolition Charge under every city. It is real, small, and fits the One-Button Law, because it fires on its own at the moment of capture. It turns every lost city into a trap and tells the Autofleet "you may take it, but not keep it." It scares the enemy more than any fantasy superweapon, and it costs only what the President already said he wants to charge for: the planet itself. The glamorous gambits are theatre. This one wins wars.
