# Retooling: the cities are the first factory

*Keeper of the retooling seat.*

The President is right that a stranger never learns buildings are what you spend on. The first playtester sat on 3.9k–5.1k influence earned and 0.4k–1.1k spent, with seven cities standing idle under the sky. The cities are already on the map, already have districts, and already die in the first bombardment. So the first factory should be the thing the player is already standing next to. I propose one system: **Retooling**, a single button that turns city districts into the early economy, then hands the player to Power Plants because the retool itself needs them to grow.

## What a civilian building is: both, but the tier is the city

I choose city districts as the civilian tier, with no new building class. Every district already exists (`buildCity`, L5035–5046; ordinary blocks, plus decorative `powerplant`/`factory`/`airbase` landmarks at L5040). Each already has `hp`, `dead`, and a loss penalty (`damageDistrict` L5063–5070; permanent stability cost via `cityStabPenalty` L5908). A new civilian tier would be a second thing to place, and the first playtester placed three to five things. Districts need no placement at all. They are the zero-click on-ramp.

Today a district contributes only a trickle of manpower (`cityRecruit`, L5099–5112, 0.5 MP/s per healthy city, constant at L5090). Retooling gives districts a job.

## The mechanic: one button, one standing choice

**The RETOOL button** sits in the HUD from second zero, pulsing until pressed. It reads, for example, "Retool 7 cities: 34 districts, +41 IC/s, 102 influence". One press queues every living district for conversion, cheapest first, and pays for each as influence arrives. That follows the One-Button Law: no per-district clicks. The player may also pick a standing **mandate** (default Auto):

- **Workshops** (IC): +1.2 IC/s per living district.
- **Offices** (influence): +0.10 influence/s per district, added to `infBonus` so stability and momentum multiply it (L9227).
- **Billets** (manpower): +0.35 MP/s and +0.4 army cap per district (`armyCap`, L5166).
- **Auto** reads the pace chip (`paceNow` L7382) and the lowest of IC, manpower and influence gets the next districts. This matches the President's own prep order: IC first, then manpower, then influence.

**Cost.** A district costs 18 IC and 3 influence, far below a Power Plant's 120 IC, 55 MP and about 6 influence (`BUILD_DEFS` L4611, `infCostOf` L5237). Starting influence is 50 and banks to 600, so about 17 districts convert immediately and the rest as it accrues. Income reaches roughly +40 IC/s within the first minute, against the first playtester's 21–29 peak. A card shows payback: 18 IC returns in 15 seconds. That is the "you build, boom, big bonus" moment.

**Repeat retooling, by influence only.** The President's "keep retooling by paying influence" becomes **tiers**. Tier II ("Industrial") costs 9 influence and 40 IC per district and yields 3.0 IC/s (or the equivalent in the chosen mandate). Tier III ("Combine") costs 24 influence and 120 IC and yields 6.5. Each tier is the same single button. Influence spent on retooling snaps momentum to 1.0 like any spend (L9217, L9226), which is the honest price. This also gives banked mid-game influence a scaling job the `treasury` seat can reference.

**Why a veteran does not ignore it.** Yields pass through `em` (L9175: `1 + G.mult.econ`), so Fusion Age and Space Age multiply them. Tier III districts in a mega city (`mega`, L5035) are worth more than a Power Plant each. A 40-district map at Tier III is about 260 IC/s before multipliers, a meaningful block in a 485–1,917 IC/s economy. It is a bigger, faster opener, not a rival second economy. Power Plants still win on raw ceiling, as below.

## The hand-off to Power Plants: the grid

A retooled district is a customer and a Power Plant is the supply. **Tier II and III require a standing Power Plant within 350 px of the city**, and each plant "feeds" six districts. A city with no plant caps at Tier I, and the button says so in one plain sentence: "Build a Power Plant near this city to retool beyond Tier I." That sentence is also the answer to "why a stranger's second instinct is more Power Plants" for the `compounding` seat. The player who builds three plants early sees districts jump tiers and the income readout jump with them.

A fed plant also gains a **grid bonus**: +1 IC/s for each Tier II/III district it feeds (+6 per plant at full load, nearly doubling the plant's own +7, L4611). So retooling does not replace Power Plants. It makes early plants pay back about 1.9 times faster and ties the cities to the industrial map. Once the player owns twenty plants, the Tier I district trickle is a rounding error and the plants are the economy. That is the intended graduation.

## The enemy's answer: the fleet shoots what pays

Everything the enemy needs is already in the Fear system. `_icGross` is Fear's industry input (L9176), and `registerInvestment` (L8297) adds an answer with no other wiring. I register one investment, **Industrial Interdiction**, granted at Fear band 1 or higher when the player's gross IC exceeds the fleet's measured threat. Two behaviours:

1. **Bombardment retargeting.** Opening skyfall and orbital strikes weight retooled districts roughly 2:1 over plain blocks when picking where shells land (damage still routes through `damageDistrict`, L5063). The fleet "shoots what pays".
2. **A destroyed retooled district loses its retool.** The Reconstruction Depot (`depot`, L4615) rebuilds the district but not the retool, so re-paying influence is the recovery cost. A fleet kill on a Tier III block really hurts.

No enemy buff touches the player's existing army (tenet clarification). The fleet gets smarter, not bigger, matching the Fear design comment at L8290–8295. It also gives retooling a reason to coexist with the `deep` seat: seabed industry (`otec`, L4619; `tidalturb`, L4620) is the retreat from interdiction.

## Numbers, code hooks, cost, size

| Mechanic | Hook | Perf | Size |
|---|---|---|---|
| Retool state per district (`tier`, `mandate`) | `buildCity` districts (L5042) | one int per district | S |
| Income | econ tick (L9170–9176): sum living-district yields into `icR`, `mpR`, `infBonus` | about 40 districts, cache a `G.retoolIc` once per second | S |
| Button and payment queue | draw-down pattern of research (L9217–9220) | trivial | M |
| Grid feed and bonus | plant scan once per second, 350 px radius | small loop | S |
| Interdiction | `registerInvestment` (L8297), weight in bombard target picker | fits Fear tick | M |
| Pace chip and mandate Auto | `paceNow` (L7382) | none | S |

Total: M to L, mostly UI. The economy side is a few dozen lines.

## Tenet check

- **Power fantasy:** yes. Nothing is capped. Districts are finite, but that finite on-ramp ends at the Power Plant fantasy, where volume has no ceiling.
- **One-Button Law:** one button, one standing mandate, Auto default.
- **Upkeep:** none. Retooling only costs a purchase, so income never drains the bank.
- **No power creep:** a faster start is answered by Interdiction, and a player who ignores retooling loses nothing they have now.

## Would the first playtester have built more, and understood why?

Yes. They had influence to burn and no idea what it bought. A pulsing button labelled with a concrete IC figure turns idle influence into income in one click. The grid sentence then sends them to build their first Power Plant, and the Interdiction warning on the Fear panel (`FLEET_INVEST` label) teaches why the cities are worth defending.

## The three hardest problems

1. **A slower second economy.** The risk is a veteran treating retool as chores. Solution: one press, Auto mandate, and yields run through `em`, so research scales it. A veteran's one press at second zero costs about 100 influence of the 3.9k the playtester banked.
2. **Fighting the bombardment.** All seven cities fell to the opening strike, so retooled cities die with the retool. Solution: retooling is the reason to buy the Rotary Cannon Works (`rotaryworks`, L4698; `bDef`, L9173), and the readiness panel (`READY_REASONS`, L16030) already flags undefended cities. Retooling plus bombardment readiness becomes one prep plan.
3. **Teaching without a lecture.** Solution: the button's own label is the tutorial, and no popup pauses the game. Costs and payback show on the card, and the grid sentence is the only unlock hint required.

## Hot take

The cities are the best tutorial the game has and it throws them away: they die in a cutscene instead of being the first thing you industrialize. A button that turns each into a small power plant makes the first minute about building, and makes losing them hurt for the right reason. If the first playtester saw +41 IC/s appear after a single click, they would never again ask what to do with their influence.
