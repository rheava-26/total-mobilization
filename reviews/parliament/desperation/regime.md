# The Regime: Paper of the Minister of Total Mobilization

## Opening

Citizens of the Republic, please sit. You are frightened. Good. Fear is the cheapest fuel we have, and it is already in the building. Your freedoms are not sacred. They are inventory. The market owns your factories, and your factories do not love you. The command state owns your factories, and your factories at least answer when called. I do not ask you to be brave. I ask you to be useful. Every right you hold is a resource that has not yet been mobilized. When the fleet is overhead, I will make you an offer. You will say yes or no. Either way, the planet will remember what you chose.

## Part One: The Ladder

### What the code does today

- Stability lives in `G.stab`, 0 to 100, starting at 65. The ceiling is `G.stabCap`, built at line 6997 from Comms, Propaganda and Radar, minus 3 per Superhuman Cadre.
- `effStab()` is what the economy actually uses. It subtracts research unrest and city losses.
- Influence income is `(2.0 + infBonus) × effStab/100 × infMomentum`. Fear already starves research. That is a real cost, and it stays.
- At effective stability 0.5 or less, `CRISIS_TRIGGER` fires a capitulation crisis. `queueUnit` returns "production frozen". 30, 45, then 60 percent of your army mutinies. Stability is forced back up at 8 points a second, then you get a grace window.
- The event engine `EVENTS_LIVE` is false. The popup modal exists and is dormant. The ally hire `hireAllies` permanently shaves `INF_CAP()` by the influence price. That is intended, per the President.
- `society()` only repaints the sky and tints the screen. Dystopia, verdant and machine are cosmetic.
- There is no market or command mode in the code today. I design as if the President will add them, and I name each decree's twin.

### The ladder I propose

The ladder keeps the existing numbers and adds rungs above and below them. Ranges are effective stability.

- **Above 70: Stability Armour.** Positive stability pays. Every point above 60 gives 0.3 percent less damage to your buildings and cities. The ceiling is 12 percent at 100. It is a modifier on incoming damage, not a cap on anything. It makes Comms Towers a real defensive buy.
- **60 to 70: Calm.** No offers. The Regime is quiet.
- **Below 60: First Murmur.** Tier 1 offers become possible. They are mild and mostly cost money.
- **Below 40: Alarm.** Tier 2 offers: rights traded for power.
- **Below 25: Terror.** Tier 3 offers: planet-scale gambits. Your people are afraid enough to permit them.
- **Below 10: Last Days.** Tier 4 offers: the ones the loss screens are written for.
- **At 0.5: no capitulation.** The crisis ends. Total War replaces it, below.

### How offers appear

- A single timer, `G.offerClock`, counts down. Its mean length is 90 seconds. Each tick, dice decide whether an offer is drawn.
- Each tier below Calm shortens the mean time. Tier 1 is 90 seconds, tier 2 is 60, tier 3 is 40, tier 4 is 25.
- **Scaring your own people speeds it up.** Every point of stability you lose to enemy action, such as a city falling or housing destroyed, adds to a fear meter. A fear meter above zero cuts the clock by up to half. It drains slowly. A catastrophe makes the Regime impatient.
- **The President's rule: you cannot lower stability with your own weapons to farm offers.** The fear meter only fills from enemy damage, destroyed buildings and units, other decrees, and psionic terror buildings. Firing your own nukes into your own country does nothing.
- Offers draw only from decrees whose research or building gates you own. No research means one or two plain offers. A deep tree means many.
- The yes or no flow: a modal appears, paused game, one paragraph, two buttons. YES takes effect and bills you. NO costs nothing but closes that offer for a while. There is no sub-menu. No sliders.

### What is new in code

- A new `OFFERS` table next to `EVENTS`, and a draw function inside `checkEvents` or beside it.
- `G.fear` and `G.offerClock`.
- A `G.decrees` flag set. Decrees stay on until their duration ends or forever.
- A replacement of the capitulation branch (line 7301) with Total War.

## Part Two: Total War replaces capitulation

Germany's arms output rose until 1944. A state does not stop. It gets uglier. So the crisis is deleted, and a continuous Total War curve replaces it.

Let `t = clamp((40 - effStab) / 40, 0, 1)`. At stab 40 or above, t is 0. At stab 0, t is 1.

- **Print speed:** build time is multiplied by `1 - 0.6t`. At t = 1, units print 2.5 times faster.
- **Resource cost:** `unitCost` is multiplied by `1 + 9t`. At t = 1 that is the President's 10 times. The same hook is also where the fast-print discount sits.
- **Manpower:** `mpEach` in `queueUnit` is multiplied by `1 - 0.7t`. The people are already in the factory. This is the "needs less manpower" option.
- **Influence:** you may also pay with influence. Influence income is multiplied by `1 + 1.5t`. A frightened state squeezes harder.
- **Mutiny becomes smaller and never frozen.** Units no longer go inert in bulk. At stab 0, a standing one percent of units per ten seconds desert. It is a bleed, not a cliff.

The tenet says the answer is a real cost, not a cap. This is a real cost. The player who loves volume can still print thousands. The price is that thousand units cost ten times the metal. Whoever has stockpiled wins the ugly end game.

I ask the President whether the three levers should be one standing choice or all on. I say all three on by default and a single toggle, "Standing Total War: yes or no", that the player may refuse. Refusing means the old frozen-economy feel returns. That is a yes or no, and it respects the One-Button Law.

## Part Three: The Gambits

Each is a decree offered at a tier. I give the market version and the command version where they differ. "Market" means the corporations hold the levers. "Command" means the state does.

### 1. The Corporate Charter (Tier 2)

- **What:** The state hands the war to the corporations. They run production and take a cut.
- **Science:** Real wartime contracting, and the Dutch East India Company model.
- **Gate:** Research Automation.
- **Prep:** Takes effect in 20 seconds.
- **Enemy effect:** None directly. Your IC rises 35 percent and unit cost falls 15 percent.
- **Costs:** Stability cap drops 15 for the rest of the game. A share of IC, 10 percent, is skimmed away. Market play: easy and natural. Command play: costs double the cap, because the state is giving up control.
- **Screen:** If you end the game with this on, the epilogue calls you "The Shareholders' Republic".
- **Build size:** Small. A flag and three multipliers.

### 2. Universal Conscription (Tier 2)

- **What:** Every adult is a soldier. Manpower pool doubles. Army cap rises by half.
- **Science:** Levée en masse, 1793.
- **Gate:** None. Anyone can offer it. That is the point.
- **Prep:** Instant.
- **Enemy effect:** Your volume rises hugely.
- **Costs:** IC income falls 25 percent, because the workers are in the trenches. Housing blocks lost cost double stability.
- **Screen:** Epilogue: "The Nation in Arms".
- **Build size:** Small.

### 3. Arm the Population (Tier 3)

- **What:** Housing blocks spawn free militia infantry that fight when the fleet lands, and housing is a weapon. Throw whole housing blocks at the enemy.
- **Science:** Real. Switzerland, Finland, the Warsaw Uprising.
- **Gate:** Housing Block standing. Biotech doubles the militia.
- **Prep:** One housing-block cycle, 30 seconds.
- **Enemy effect:** Each block releases a swarm of weak infantry. A thousand blocks release a flood.
- **Costs:** The militia do not leave. When housing is hit, the armed civilians die with it. Cities that lose housing take a double stability hit. Casualty counts go on the report.
- **Screen:** If the nation falls with this on: "THE PEOPLE FOUGHT UNTIL THERE WERE NO PEOPLE."
- **Build size:** Medium. A garrison hook on `housing`.

### 4. The Compliance Field (Tier 2, Psionic Studies)

- **What:** The Psionic Relay is turned inward. Everyone is calm, obedient, and productive.
- **Science:** SCI-FI. Its internal logic: the relay broadcasts to the same minds it already reads for the war.
- **Gate:** The Psionic Relay building stands.
- **Prep:** 15 seconds of broadcast.
- **Enemy effect:** None directly. The fear meter is held at zero and stability is pinned to 50 in effect. Influence income rises 40 percent.
- **Costs:** Each unit hits a 20 percent dull penalty on its own initiative: fire rate falls 10 percent. If the relay is destroyed, the whole population wakes at once. Stability drops 40 in one tick.
- **Screen:** Epilogue: "The Quiet Republic. Nobody remembers what they lost."
- **Build size:** Medium.

### 5. The Terror Broadcast (Tier 3)

- **What:** The Regime deliberately releases footage of the invasion. Fear spikes. More offers come. The meter fills.
- **Science:** Real propaganda psychology, from the Blitz to Orson Welles.
- **Gate:** Propaganda Bureau.
- **Prep:** Instant.
- **Enemy effect:** None. It buys the next offers earlier.
- **Costs:** Stability falls by a fixed 12. It is a decree, not a weapon of your own. It is the only way to raise your own terror, and it is a yes or no that cannot be abused: only one every five minutes.
- **Screen:** None.
- **Build size:** Tiny.

### 6. Seize the Allies' Debt (Tier 2)

- **What:** Allies you have invested in pour in money. IC rains for 60 seconds.
- **Science:** Real. Lend-Lease. The more you have hired, the more they send.
- **Gate:** At least one ally hired. The size of the grant is proportional to `G.allyInfPen`.
- **Prep:** 30 seconds, then the cash lands.
- **Enemy effect:** None directly. Your IC jumps by about 40 times your ally-hire penalty.
- **Costs:** Allies now own a slice of your future. For the rest of the run, 5 percent of your income is owed. The epilogue names which ally owns you.
- **Screen:** "A CLIENT STATE OF THE ALLIANCE" if you lose with this on.
- **Build size:** Small. Reads existing `allyInfPen`.

### 7. The Reactor Overload (Tier 3)

- **What:** Overload one reactor-type building, Uranium Enrichment or an Antimatter Extractor, on purpose.
- **Science:** Real. Chernobyl and Fukushima were both accidents. Done deliberately, a core release is a dirty bomb.
- **Gate:** Uranium Enrichment, Antimatter Extractor.
- **Prep:** 20 seconds of visible warning. The enemy can shoot the building down before it blows.
- **Enemy effect:** A large radiation field and heavy damage across a wide radius. Eats landed ground forces.
- **Costs:** The site becomes fallout for the whole run. The nearest city loses a district. Stability falls 6, the existing fallout number.
- **Screen:** None.
- **Build size:** Medium. `fallout` already exists on buildings.

### 8. The Buried Warhead (Tier 3)

- **What:** A cheap buildable. One warhead under a city. If the enemy captures the city, it detonates.
- **Science:** Real. The Cold War atomic demolition munition.
- **Gate:** Uranium Enrichment.
- **Prep:** It sits quietly until captured.
- **Enemy effect:** It deletes a captured city and the enemy stack standing in it.
- **Costs:** You choose to lose the city. Stability falls 12, the existing city-lost number, but never both: the offer bills only once.
- **Screen:** If the capital is the one buried: "THE CAPITAL DETONATED."
- **Build size:** Medium. A new building with `autoBury`.

### 9. Nanite Fire (Tier 4, grey goo)

- **What:** Release a self-replicating swarm. It eats the ground slowly, then the invaders sitting on it.
- **Science:** SCI-FI. Internal logic: molecular assemblers that run out of stop signals.
- **Gate:** Nanotechnology and Nanite Foundry.
- **Prep:** 40 seconds of seeding. The swarm can be shot down while it spreads.
- **Enemy effect:** Slowly consumes everything in a growing zone, enemy and friendly alike.
- **Costs:** The planet. Each minute, a share of buildable ground turns to dust. Terrain editing cannot bring it back. It does not stop on its own.
- **Screen:** If you lose with it running: "THE SWARM INHERITED THE EARTH."
- **Build size:** Large.

### 10. The Smog Veil (Tier 3)

- **What:** Burn everything. Smoke fills the air. The Autofleet cannot see what you build.
- **Science:** Real. Nuclear winter research and Kuwaiti oil fires, 1991.
- **Gate:** Factory count above a threshold.
- **Prep:** 30 seconds to take hold.
- **Enemy effect:** The fleet cannot see new buildings. It cannot counter them. The landing pattern becomes random for several minutes.
- **Costs:** Your own sensors go dim. Radar range is cut by a third. Stability falls slowly. Solar and orbital weapons lose precision.
- **Screen:** None.
- **Build size:** Medium.

### 11. The Only Superhumans Survive (Tier 4)

- **What:** A chemical agent in the atmosphere. Ordinary humans die. Only the Superhuman Cadres live.
- **Science:** SCI-FI. Real chemical weapons history for the delivery.
- **Gate:** Superhumans research plus Gene Facility.
- **Prep:** 60 seconds to disperse. It can be intercepted by high-altitude aircraft.
- **Enemy effect:** The fleet's biological units and crewed craft are harmed. Your superhumans become stronger and cheaper.
- **Costs:** Manpower collapses to a tenth. The regular army cap falls to near nothing. Housing is worthless. Only the cadres remain.
- **Screen:** "THE LAST CITIZENS" if the cadres fall: a loss screen that says nobody ordinary was left to lose.
- **Build size:** Large.

### 12. The Silent Archipelago (Tier 4)

- **What:** Seal the borders. Cities become fortresses. Cities never fall, because everyone in them is armed and bound by oath.
- **Science:** SCI-FI politically; real in its model, Sparta and the Warsaw Ghetto.
- **Gate:** Arm the Population has been accepted before.
- **Prep:** Instant.
- **Enemy effect:** City defences triple.
- **Costs:** Trade stops. IC income halves. Allies leave. The epilogue notes who left.
- **Screen:** "THE FORTRESS NATION."
- **Build size:** Small.

### 13. Lights Out (Tier 3, command only)

- **What:** Ration everything. All civilian power goes to the war.
- **Science:** Real. Britain, 1940, and the Soviet evacuation of industry.
- **Gate:** Power Plant count.
- **Prep:** Instant.
- **Enemy effect:** All turrets and factories gain a surge for 90 seconds.
- **Costs:** Housing is dark. Stability falls steadily for the duration. Market play: refused by the corporations, so the offer never appears.
- **Screen:** None.
- **Build size:** Small.

## Part Four: The After-Action Report and Epilogue

The report already exists as a multi-page dossier. I propose one new page, **WHAT YOU BECAME**.

- It reads the list of decrees accepted and refused, in order.
- It names a society type from the combination: Shareholders' Republic, Nation in Arms, Quiet Republic, Fortress Nation, Client State, Last Citizens.
- It lists what the planet lost: districts, ground, cities, species.
- It says plainly whether you won as a state or a husk. "The Regime survived. The Republic did not."
- `society()` becomes more than paint. Each major decree sets a state: shareholder, conscript, compliant, fortress. The sky tint follows.
- The refusals are listed too. The player who said no a hundred times sees that and learns what they could have done.

## Hot Take

The most chilling thing in my plan is not the grey goo. It is the Compliance Field. It looks like a gift. It raises influence, holds stability, and ends the fear that feeds the offers. A player under pressure will take it and be grateful. Only later do they notice that the game has stopped offering them anything. A calm population never asks for desperate measures, and neither does a hollow one. The best loss screen in this paper is the one nobody triggers, because the player said yes and was quietly never asked again.

Minister of Total Mobilization. Your answer is always yes or no. Thank you.
