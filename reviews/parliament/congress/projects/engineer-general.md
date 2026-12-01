# Engineer-General: Paper to the Projects Congress

I have poured concrete under shellfire, and I will tell you what I learned. A nation is not defined by its army. It is defined by what it built that will still be standing in a hundred years. The President says "we just need more projects", and the President is right. A project is a promise that you expect to be alive when it is finished. Here are five. Each one is commissioned once, fed section by section across the map, and each one changes what the civilization is. They are big enough to see from the other end of the Line.

A note on grounding. In the checkout I was given, `title.html` has no `registerProject`, `PROJECTS`, `PFX` or `projReq`. A grep finds none of them, so the Ledger has not landed in this tree. I tie every proposal to what does exist: `registerInvestment(key, def)` (line 7519) for the Fear term, `society(kind)` (line 4171) for the society tag, `effStab()` (line 5180) and the stability cap for the cap change, `placeBuilding(key, wx)` (line 4516) for sections, `UG_DEPTH` (line 4473) for buried works, and `FIRST_SIGHT` (line 12490) for the cinematic. Where I write "Ledger entry", I mean the registration shape the brief describes. Every project below fits one shape: `{ id, sections, perSection, tag, capDelta, fearAxis }`.

**Rule I am obeying throughout.** Upkeep lowers income and never drains the bank. Every cap change below is a cap, never a drain. Every project has an enemy answer, so none of them is power creep.

---

## 1. The Grand Canal

*A channel cut across the whole Line, so the sea comes inland and the navy sails to the front.*

**What the player sees and does.** The player commissions it once, then lays Lock Sections along the ground. Each finished section is a long flooded cut in the terrain, lined in stone, with water in it and a lock gate at each end. When the chain is complete, your fleet can sail from the sea to your capital and beyond.

**Mechanic and numbers.**
- 12 Lock Sections, 90 px each, which is 1,080 px of canal.
- Each section costs 260 IC and 40 MP and takes 18 s to build, with 600 HP. It uses the existing terrain SINK mode to dig.
- A finished canal makes the cut count as water for Shipyards and naval units (they need water today). The canal also carries a +0.4 IC/s freight bonus per section, a tax-free barge economy.
- On completion: society tag **MARITIME**. The stability cap rises +6, because trade makes a calm people. The Fear term is a sea-reach investment: the fleet reads a navy that can now reach inland.

**Enemy answer.** The fleet registers a **Sluice Breaker** (new): a ground-hugging hull that drains one section's water and leaves ships stranded. It spawns once per section lost. If the canal is whole, the fleet sends Trench Landers and Hunters (already live) to the lock gates instead.

**Research gate and attachment.** Gated on the Space Age spine node (`spaceage`), because cutting terrain at this scale needs heavy lift. Attaches to the Shipyard.

**Science.** Real. The Suez Canal is 193 km and the Panama locks lift ships 26 m. Locks are what keep a canal from draining.

**Code hooks.** `TERRAIN_MODES` (SINK), `placeBuilding` (a new section type), `society()` (the tag).

**Size / tier.** M, TM1.

**Why it's fun.** You carve an inland sea and then watch the battle fleet steam through your own cities.

---

## 2. The Mantle Arcology (Spire City)

*One vertical city: a tower on the surface, roots through four underground levels, and a crown in the stratosphere.*

**What the player sees and does.** The player commissions it, then stacks Floor Sections on one spot. Each floor is a visible ring added to a tower that climbs through the altitude bands. The roots go down through the underground levels, and the crown reaches the stratosphere.

**Mechanic and numbers.**
- 20 stages. Floors 1 to 8 are underground (using `UG_DEPTH` steps), floors 9 to 14 are surface, and floors 15 to 20 climb through troposphere and stratosphere.
- Each floor costs 340 IC and 90 MP, takes 20 s, has 900 HP and houses 6 MP of cap.
- Each finished floor raises the army cap +2 and gives +0.6 influence/s. The completed tower is an auto-garrison: it spawns one free defending unit every 25 s.
- On completion: society tag **VERTICAL**. The stability cap rises +10, because the people live inside the fortress. Fear term: the fleet reads a single concentrated target and invests in orbital strikes.

**Enemy answer.** The fleet registers a **Spire Breaker** (new): a heavy hull that hits the tower at the weakest floor. It costs 1 HP per 1 stage, so the lower the tower is hit, the more floors fall. Burrowers (live) attack the roots.

**Research gate and attachment.** Gated on Housing and Space Station (existing buildings). Attaches to the Housing Block.

**Science.** Real. Arcologies were proposed by Soleri, and the Burj Khalifa is 828 m with 163 floors. The concept is practical.

**Code hooks.** `placeBuilding` (floor sections), `UG_DEPTH` (below-ground floors), the `bDef` city-defence tiers.

**Size / tier.** L, TM1.

**Why it's fun.** A tower the size of a mountain that your whole economy leans on, and one you will personally defend.

---

## 3. The Meridian Rail (Continental Line)

*A rail line from edge to edge of the map, with armoured trains running on it at speed.*

**What the player sees and does.** The player commissions it, then lays Track Sections across the 6,000 px of the world. Finished track shows as a black ribbon with a glowing signal lamp every few hundred pixels. Once the track is closed, armoured trains run the whole length on their own.

**Mechanic and numbers.**
- 30 Track Sections, 200 px each. Each costs 150 IC and 20 MP and takes 10 s. Track can be laid at the surface or buried at `UG_DEPTH`, and buried track takes 40% less damage.
- Every 60 s a Rail Train runs end to end. It carries 120 IC of goods, restocks every Ammunition Depot it passes, and repairs any damaged building within 120 px of its path.
- On completion: society tag **MERIDIAN**. The stability cap rises +4. Fear term: the fleet reads a long thin target and invests in cutters.

**Enemy answer.** A **Rail Cutter** (new): a drone that cuts one section at a time and stops the train. The player's garrisons near the track respond on their own, so no micro is needed.

**Research gate and attachment.** Gated on the Rail Hub (existing building). The Hub is already the underground-rail anchor.

**Science.** Real. The Trans-Siberian is 9,289 km, and in wartime, rail moved whole armies.

**Code hooks.** the Rail Hub building, `UG_DEPTH`, `registerInvestment` (cutter).

**Size / tier.** M, TM1.

**Why it's fun.** A train is a unit you watch cross the whole map, and every section you lay is a section the enemy wants cut.

---

## 4. The Hoover Spillway (Mountain Dam)

*A dam that fills a valley, a lake that did not exist, and a power plant big enough to run the nation.*

**What the player sees and does.** The player commissions it, then places Dam Sections side by side along a valley. Each section is a concrete wall with a spillway. When the wall closes, a lake slowly fills behind it, drawn in the terrain, and turbines light up.

**Mechanic and numbers.**
- 10 Dam Sections, 70 px each, 520 IC and 60 MP each, 24 s build time, 1,400 HP each.
- Each section adds +6 IC/s, making the finished dam worth +60 IC/s. That is large, but it is one fixed site and one point of failure.
- Breach rule: if two or more adjacent sections fall, the lake releases a flood wave. The wave damages everything in the valley, friend and foe alike. The player decides where to place it, and a breach is a real threat.
- On completion: society tag **HYDRAULIC**. The stability cap rises +8. Fear term: the fleet reads a high-value, single-point target and invests in bunker-busters.

**Enemy answer.** A **Dam Buster** (new): a drop-pod hull that aims for the lowest section. This is the fleet's answer to the player's economy being concentrated.

**Research gate and attachment.** Gated on the Power Plant and `directedenergy`. Attaches to the Power Plant.

**Science.** Real. The Hoover Dam is 221 m high and produces about 2 GW. A breach releases the stored head, which is why dams get anti-aircraft cover.

**Code hooks.** `placeBuilding` (sections), `TERRAIN_MODES` (the lake basin), `fallout` (the existing catastrophic-explosion mechanism, as the template for the flood).

**Size / tier.** M, TM1 (the flood wave is the only new system).

**Why it's fun.** You build a lake, and then you hold your breath for the one wave that could break it.

---

## 5. The Great Sea Wall

*A rampart along the whole coast, so the sea cannot be a landing road.*

**What the player sees and does.** The player commissions it, then lays Wall Sections along the shoreline at both edges of the map. Each section is a sloped stone and concrete barrier with a promenade on top. A completed wall shows as a pale line from horizon to horizon.

**Mechanic and numbers.**
- 16 Wall Sections, 120 px each, 300 IC and 50 MP, 16 s build time, 2,000 HP and armour 14.
- Every finished section gives all units behind it a damage reduction of 25% against sea-launched weapons. The completed wall gives each flank a free standing battery (an `autospawn` garrison) that fires at ships.
- On completion: society tag **BULWARK**. The stability cap rises +6, because people feel safe. Fear term: the fleet reads a defended coast and invests in air and orbital landings.

**Enemy answer.** Trench Landers and Hunters (live) go under the wall. The Dome Breaker and Rampart Breaker (live) hit it hard. The fleet shifts its Fear investment from the sea to the air, so building the wall moves the fight, and does not end it.

**Research gate and attachment.** Gated on `pointdefense`, attaches to the Bunker and the Aegis Battery.

**Science.** Real. The Netherlands' Delta Works and the Thames Barrier hold back the sea. Walls fail where they are thin.

**Code hooks.** `placeBuilding` (sections), `registerInvestment` (landing shift), the Curtain Wall system (live).

**Size / tier.** S, TM1.

**Why it's fun.** A line of white wall from one end of the world to the other, and every gap in it is a story.

---

## Hot take

The first thing a civilization builds with surplus is not a weapon, it is a utility. I would make the first Ledger project cheap, boring and enormous, such as the canal or the rail line, and let the player feel the Fear term arrive in response. A project that the enemy answers by changing its own plan is a project that changes the war, and that is worth more than any unit.
