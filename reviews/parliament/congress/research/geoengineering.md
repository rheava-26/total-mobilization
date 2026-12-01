# Geoengineering Office: paper to the Research Congress

I spent a career modelling how a planet's weather tips from stable to ruinous, and now the President asks me to push it on purpose. Fine. Every tool in this paper is real physics run past the point where a sane agency would stop: cloud seeding, ridge-building, marine brightening, prescribed burns, soil liquefaction. Every one has a bill that the planet, not the bank, pays. The game already has a terrain brush (`doTerrain`, line 4543, 35 IC per click), a permanent scar layer (`charAdd`, 1691), a ground-fire system (`G.fires`, 8166, fed by `igniteFirestorm`, 9634) and a sky that repaints itself (`society`, 4171). What it lacks is a branch that makes those tools weather, geography and chemistry at national scale, without anyone clicking a thousand times.

**The branch: ENVIRONMENTAL WARFARE** (`branch: 'geo'`). It is a chain of five nodes. Seeding is the root; the other four hang off it. Each is **SCI-FI at the top end, real at the base**. The shared rule is that every node adds to a **Planet Scar** reading, the sum of the permanent costs below. Scar paints the sky through `soc.sky`, feeds the verdict screens, and is the Fear answer's trigger. It is never a cap on your toys. It is a bill that comes due.

---

## 1. Cloud Seeding ("The Front")
*Pitch: a standing storm belt over your cities that hurls lightning at everything low and flying.*

**Player sees and does:** you research it, build **Seeding Arrays** (one button, any number), and a thunderhead forms over the coverage zone. Lightning arcs out of it into enemies in the troposphere and stratosphere, and rain turns the ground under enemy landings to slop. You pick one standing setting, **Front: Home or Frontier**, and never touch it again.

**Mechanic and numbers:**
- Array: 90 IC, 600 HP, 4 IC/s upkeep (taken from income, never the bank).
- Each array carries a 500 px storm cell. A cell strikes every 2.5 s: 60 electrical damage with 120 px chain splash, on a random enemy in the tropo/strato bands inside it.
- Strike rate scales with the number of arrays stacked in a zone: strikes/s = 0.4 × arrays^0.8.
- Rain: enemy ground units inside the zone move at 80% speed. Rain extinguishes every fire in the zone (it fights Proposal 4).
- Planet cost: each array adds +0.05 to Planet Scar (drought elsewhere). Manpower income is lowered 1% per array, capped by upkeep only.

**Enemy answer:** **Earthed Hulls** (Fear 1): frigates trailing grounding tethers that take 0.4× lightning. At Fear 3 a **Storm Eater** (a mast-hulled cruiser) absorbs strikes in a 400 px radius and recharges the fleet's shields from them. It registers as a Fear investment against electrical chains. It never touches the rest of your army's damage.

**Gate:** Directed Energy and Point Defense. **SCI-FI:** a real storm cell is ~10⁹ W, so a surrogate "lightning rod" cloud-to-hull channel is hand-waved. Seeding itself is real (silver iodide).
**Code hooks:** `emitArc` (5933) already draws EMP lightning; `G.fires` (8166) for the rain-extinguish rule; `society()` for the storm tint.
**Size:** M, **TM1**. **Why it's fun:** you watch the sky itself shoot the invaders, and it scales to 40 arrays.

---

## 2. Ridgeworks ("The Great Heave")
*Pitch: tectonic engines that raise mountain ranges and moats along a line you choose, with no clicking.*

**Player sees and does:** you build **Ridge Engines** and set one standing **Plan** per engine group: *Rampart* (ridge up), *Moat* (trench down toward the sea) or *Plateau* (flat building land). Over the next minutes the land rises or sinks along the front, in bands the size of a city. No more hand-brushing 35 IC at a time.

**Mechanic and numbers:**
- Engine: 220 IC, 450 HP, buried (autoBury), 6 IC/s upkeep.
- Each engine works a 700 px span and applies one `pushLevel`-style step every 8 s (raise +0.2 / sink −0.25 elevation), up to a target of +0.45 or −0.55. This is the same math as `doTerrain` (4543), run on a timer.
- A Rampart above elevation 0.7 stops enemy ground units cold (they shoal and queue) and blocks line of sight for ground weapons. A Moat below sea level floods and becomes a **Trench Sea** (seabed buildings now allowed, Trench Landers get new targets).
- Planet cost: every 0.1 elevation moved adds 0.03 Scar (quakes). A **Quake** event rolls once a minute per 4 active engines: buildings within 200 px of the line take 80 HP of damage.

**Enemy answer:** **Earthbreaker Wings** (Fear 2, heavy seismic press already in the roster) are re-tasked to level your ridges. At Fear 3, **Graders**, ground hulls that flatten 0.15 elevation per second and make the Rampart temporary. The enemy has to *spend* to undo it.

**Gate:** Robotics and Mantle Forge. **Science:** real (large-scale earth moving, induced-seismicity engineering); the speed is SCI-FI.
**Code hooks:** `doTerrain` / `capLevels` (4543, 1686), where the 220-level cap is the real constraint (merge or raise it); `buildTerrainCache` (1681); `waterBounds` (4390) for the flood.
**Size:** L, **TM1** (the level cap needs a bump to ~600 entries). **Why it's fun:** you terraform a continent, and the whole map looks different at the end.

---

## 3. Marine Brightening ("Fog Banks")
*Pitch: you seed sea fog along your coast; lasers lose bite and landings lose their eyes.*

**Player sees and does:** you build **Fog Ships** (a mass-produced naval unit) and a bank of low white fog hugs the shoreline and the harbour. Enemy beam weapons weaken inside it, and enemy landings in the fog arrive scattered.

**Mechanic and numbers:**
- Fog Ship: 70 IC, 30 s build, mechanical (no army cap), 2 IC/s upkeep. Each ship thickens a 350 px fog bank; banks of 5+ ships overlap into a **Dense Fog**.
- Laser and plasma family damage inside fog: ×(1 − 0.06 × ships up to 6), so ×0.64 at 6 ships. Kinetic and explosive are untouched. This is a *specialisation* gain against the beam families, not a general buff.
- Enemy drop scatter inside fog: +150 px landing spread, so drops hit the water more often.
- Planet cost: fog cools the coast; each ship takes 0.5% off IC (blighted crops). Scar +0.03 per ship.

**Enemy answer:** **Pathfinder Hulls** (Fear 2) project clear-air radar columns that burn fog away in 200 px circles; at Fear 3 **Thermal Lances** boil the banks. Fog Ships are naval, so Hunters (already in the roster) hit them first.

**Gate:** Information Age plus Shipyard, no new research beyond the node. **Science:** real (marine cloud brightening, sea-salt aerosols).
**Code hooks:** the Matrix families (laser, plasma) for the multiplier; `findWater` / `waterBounds` (4388–4390) for ship placement; `doSkyfall` for the scatter.
**Size:** M, **TM1**. **Why it's fun:** a fleet of cheap ships hides a coast in white, and the blinding is visible.

---

## 4. Prescribed Inferno ("Burn Belts")
*Pitch: standing firebreaks you light ahead of the enemy, so the land itself is the weapon.*

**Player sees and does:** you build **Burn Stations** and set one standing **Belt** (a left or right frontier zone). When ground landings hit the belt, the station lights a thermobaric firestorm automatically, with no aiming, and the belt burns for 15 s while the enemy walks through it.

**Mechanic and numbers:**
- Station: 110 IC, 500 HP, 3 IC/s upkeep, holds 4 charges that refill every 12 s.
- Each charge calls `igniteFirestorm` (9634): 340 px radius, 120 HP/s on enemies, 70 HP/s on your own units. Your units are warned by the belt's colour and the AI avoids it.
- Volume scales it: 20 stations means a belt that never goes dark.
- Burning heats enemy hulls, and the Matrix lets kinetic hits do ×3 on hot hulls, so your guns behind the fire become far deadlier.
- Planet cost: each firestorm calls `charAdd`, a permanent scar (the layer has no decay). The sky darkens, and Scar +0.06 per firestorm. The stability cap drops 0.1 per 100 firestorms.

**Enemy answer:** **Quench Frigates** (Fear 2) rain coolant over a 300 px circle; **Salamander Hulls** (Fear 3) are fire-immune and *use* the heat. It registers as Fear against fire and heat, and the Matrix lets you swap to kinetic when they arrive.

**Gate:** Directed Energy plus Missile Works (already produces fire). **Science:** real (prescribed burns, backfire tactics); the thermobaric yield is SCI-FI.
**Code hooks:** `igniteFirestorm` (9634), `G.fires` (8166), `charAdd` (1691).
**Size:** S, **TM1**. **Why it's fun:** you see the whole front catch fire the moment they land.

---

## 5. Quagmire ("Soil Liquefaction")
*Pitch: you turn the ground into slurry and enemy walkers sink into it.*

**Player sees and does:** you research it and build **Slurry Injectors** that saturate a stretch of ground. Enemy ground units that walk in slow to a crawl and then sink out of sight, and your own units stay on the paved *Causeways* you set.

**Mechanic and numbers:**
- Injector: 130 IC, 400 HP, 2 IC/s upkeep. Each covers 450 px as a **Mire** that is invisible to the enemy until entered.
- Enemy ground units in a Mire: speed ×0.4, and heavy hulls (Leviathan class and Goliaths) take 15 HP/s as they sink. Light units simply stall, which is a free kill zone for your artillery.
- Volume scales it: overlapping Mires deepen (4 injectors means a full swamp, and drowned units count as salvage kills).
- Planet cost: Mire ground can't take any building (it blocks the LEVEL tool until drained), and every injector lowers Manpower income by 0.5% (soured farmland). Scar +0.04 per injector.

**Enemy answer:** **Skimmer Walkers** (Fear 2) hover over Mire; at Fear 3 **Bridgelayers** drop pontoon spans that cancel 300 px of Mire. They cost the fleet an investment slot rather than costing you power.

**Gate:** Biotech (engineered microbes) plus Nanotech. **SCI-FI:** the fast-acting slurry; real science is soil liquefaction under shaking.
**Code hooks:** `elevAt` (1704) and `passable` (1718) for the ground test; the ground-unit step (~10283) where the speed multiplier lives; `isWater` (1716) for the sinking rule.
**Size:** M, **TM1**. **Why it's fun:** a hundred enemy tanks disappear into the earth and you did it with one build button.

---

## Hot take
**Make the sky the scoreboard.** Planet Scar should visibly *repaint the world*, so a Scar of 20 gives bruise-coloured dawns, a Scar of 60 gives black rain, and a Scar of 100 leaves a planet you won, but one nobody wants. The verdict screen should show the planet you saved *and* the planet you left. A geoengineering player should face the question "did we win or just survive?", and the answer should be the colour of the sky.
