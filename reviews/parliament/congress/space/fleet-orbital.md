# Fleet Analyst (Orbital Desk): the Autofleet in orbit

I have watched the Autofleet's orbital behaviour for the whole war. It treats space as a parking lot. The hulls arrive, anchor and wait. The flagship (`carrier`, 9,000 HP, hold `SPACE_Y()+40`, line 7107) never moves. A bombarder (`hold SPACE_Y()*.7`, line 7096) never moves. Both are immobile `spd: 0` anchors that fab drones, snipe one ground unit (`bombarderGroundSnipe`, line 9443) and lob a cluster pod every 22 s (`BOMBARDER_POD_CD`). The grid satellites (`railsat`, `lasersat`, `mender`, lines 7111-7113) are 15-110 HP ornaments that sit at `MESO_TOP()+40..120`, which is the reach of ordinary AA. The only fear-driven space unit is the single `siegestation` (line 7693: cap 1, band 4 only), and it works as a tax, not a fight.

This is why space feels limited from the enemy side:
1. **The fleet never contests altitude.** Nothing in orbit moves, flanks, retreats or reorganises. A player with rods and rails (`spaceReach` in `fearAxes`, line 7238) beats a static target. The fleet's only reply is to delay its space supers by 40 s (`delaySpaceSupers`, line 6990).
2. **The fleet has no orbital geometry.** There is no horizon, no ground track and no handover. A bombarder is a fixed dot above one x position.
3. **Space investment is not an enemy axis.** `FLEET_INVEST` has a Wall for every damage family and one siege station for band 4. Nothing answers Space Centres, Space Stations, orbital lift or satellites as such.
4. **Space losses cost the fleet nothing structural.** The flagship dying removes a quarter of the fleet (line 8829), but killing a bombarder or a grid satellite has no consequence in orbit.

Below are five additions. Each one is a Fear investment through `registerInvestment`, so it appears only when the player's space footprint earns it, and none of them draw from `G.fleet`. None of them damages a building on its own. They contest the sky and ask the player to out-build them.

---

## 1. The Orbital Ground Track ("Sweep")

**Pitch:** bombarders stop being fixed dots and drift along an orbit, passing over your cities on a visible schedule.

**What the player sees and does:** a faint arc line runs across the top of the map. A bombarder slides along it, and a marker shows where it will be in 30 s. The player builds orbital guns, rails and sat grids along the sweep and watches the fleet's fire window close and reopen. No clicks are needed. A standing "ground track" overlay is shown for free.

**Mechanic and numbers:**
- Each bombarder gets `trackV`. Speed starts at 40 px/s and scales up with Fear (+25% per band above 2).
- Its snipe and pod timers only run while it is within 1,400 px of a city. Past that it recharges.
- Opposite sweep directions are assigned alternately, so two bombarders cross over a city every ~50 s. The more you invest in space, the more bombarders the fleet sends. Count is `1 + floor(spaceInvest/2000 IC)`, capped by the existing spawn gates.
- Because the bombarder moves, the 40 s `delaySpaceSupers` stalling is replaced by a free handoff. A moving bombarder is harder to hit with rods (see the speed whiff note at line 5590), but a sat grid or orbital gun reaches it automatically.

**Enemy answer:** this is the fleet's baseline reply. Under Fear 3+ it adds a second track at a different altitude.

**Research gate and attachment:** none to build. Counter-tools attach to the Orbital Command node and to `railgun launch` (Space Age).

**Science:** real orbital mechanics. A low orbit passes over a ground point on a predictable schedule. Ground-track plots are standard practice.

**Code hooks:** the `anchored` branch of `updEnemies` (the bombarder block, line 7150), `bombarderGroundSnipe` (line 9443), `tickFleetStance` (line 7813).

**Size:** M, TM1.

**Why it's fun:** the war has a rhythm. You hear "pass in 10 s" and the whole defence lights up.

---

## 2. The Shepherd Ring ("Hunter Satellites")

**Pitch:** the fleet kills your satellites on purpose, in orbit, with its own satellite hunters.

**What the player sees and does:** a swarm of small dark hulls climbs out of the bombarder grid and goes for your Laser Sats, Missile Sats and Orbital Frigates. You see a satellite blink out, a debris cloud, and the hunters turn to the next one. Player response is to build more satellites, the shield tech that is already in the tree, or a Space Station escort. No micromanagement.

**Mechanic and numbers:**
- `satkiller`: 60 HP x t, armour 4, speed 140 px/s, range 700, 30 dmg per shot at 1.2/s. It targets the highest-value space-domain unit within reach (reuse `THREAT_W_GRID`).
- Spawns in packs. Pack size is `floor(your orbital units / 6)`, with a cap of 3 packs alive. The fleet spends nothing from `G.fleet`.
- Each pack grows with your satellite count, so volume of satellites meets volume of hunters.
- Debris cloud: a dead satellite leaves a 300 px hazard for 15 s that nicks any hull passing through, friend or foe. This is counterplay, not punishment, since it hits the hunters equally.

**Enemy answer:** the investment key is `shepherd`, axis `spaceFleet`, minBand 2, need .6. It is the fleet's answer to "you built a satellite wall".

**Research gate and attachment:** none for the enemy. Player counter is Point Defense (`pointdefense`) and Deflector Shields (`shieldtech`).

**Science:** anti-satellite co-orbital interceptors are real (known as "inspector" or "killer" sats). Debris cascades (the Kessler effect) are real.

**Code hooks:** `registerInvestment` (line 7519), `THREAT_W_GRID` (line 4961), the `d.sat` movement clamp (line 10208).

**Size:** M, TM1.

**Why it's fun:** your pretty satellite shell becomes a front line, and you want more of it.

---

## 3. The Lance Barrage ("Orbital Fire Plan")

**Pitch:** the flagship and a full bombarder rank fire a coordinated, telegraphed barrage on the player's thickest spot.

**What the player sees and does:** a big red cursor sweeps the ground for 6 s and a klaxon starts. Then a salvo of antimatter lances (already in the game for the carrier's 3-lance ripple, line 9472) walks across that patch. The player can shift units, raise a shield dome, or let it land on a decoy rich in cheap units. Sirens work, as they do for bunker busters.

**Mechanic and numbers:**
- Every 70 s (shorter at higher Fear: -8 s per band) all alive bombarders and the flagship vote for the densest 800 px of player value.
- Warning time 6 s. Salvo: 3 lances per bombarder, 9 for the flagship, each 150 x t damage in a 90 px burst.
- A kill of any bombarder in the vote cancels its share of the salvo. A Shield or Aegis dome over the patch absorbs lances at no cost (Aegis of Earth already stretches over the sky).
- This uses the existing aim logic of auto strikes, so there is no per-shot input from the player.

**Enemy answer:** this is the fleet's own scaling tool. The more you cluster value (a deathball), the harder the plan hits.

**Research gate and attachment:** counter is `shieldtech`, `Aegis of Earth`, and `Orbital Gun` kills on a bombarder.

**Science:** real fire-plan doctrine, concentrated on a target area with a time-on-target barrage.

**Code hooks:** the carrier's 3-lance ripple (line 9472), `fireHostileColumn` (line 6933, the telegraph style), `invT` (line 9457).

**Size:** M, TM1.

**Why it's fun:** the whole game pauses for six seconds of "oh no, move" and then a spectacle lands.

---

## 4. The Lagrange Staging Point

**Pitch:** a fleet logistics node sits in orbit and, while alive, reinforces every bombarder and refills every grid satellite. Killing it is the space war's objective.

**What the player sees and does:** a glowing relay appears high above the map with tether beams to each anchored hull. A bar shows its HP and a clock shows "next resupply". The player wins by striking it with space-reach: rods, orbital guns, rail sats and the Long Gun. Doing so makes the grid stop respawning.

**Mechanic and numbers:**
- 3,000 HP x t, armour 18, hold `SPACE_Y()*.5`. Cap 1 alive.
- While alive: grid satellites respawn after 40 s (instead of staying dead), and every bombarder's `prodCd` is 30% shorter.
- On death: a 90 s pause in grid respawns across the whole map, a +8 stability toast, and the salvage IC award used for the siege station (`300 + maxHp*.5`).
- Appears only at band 3+ when the player's space-reach exceeds 40 (`norm.spaceReach >= 1`).

**Enemy answer:** it is the answer to your space investment. Building more rods and rails makes it appear sooner and more often. A kill pays out as salvage, so contesting it is a profit.

**Research gate and attachment:** none for the enemy. Counters are `orbitalcmd`, `massdrivers`, Tungsten Rods.

**Science:** SCI-FI. A stationed logistics hub is a real concept (orbital depots). The Lagrange point is where such a hub could sit.

**Code hooks:** `fearSpawn` and `fearSiegeCount` (lines 7573-7592), the carrier arrival block (line 6881), the `tickCarrierArrival` satellite screen.

**Size:** S, TM1.

**Why it's fun:** it gives the sky war a clear objective, and killing it visibly deflates the grid.

---

## 5. The Hull Descent ("Dive Fleet")

**Pitch:** past Fear 3, the orbital hulls leave station and dive into the thermosphere to meet your guns, then recover to orbit.

**What the player sees and does:** a bombarder detaches from its slot and dives with a long burning trail, a banner and a countdown. It levels off at a low hold where ground AA and interceptors can finally hit it. It fires heavily for 25 s, then climbs back. The player gets a window to punish a hull that has stayed untouchable.

**Mechanic and numbers:**
- At Fear 3 or more, one bombarder at a time can dive. Its hold changes from `SPACE_Y()*.7` to `THERMO_Y()-60` for 25 s. Its armour goes to 10 and its snipe rate doubles.
- It takes +40% damage from all families while descending, and shows a heat shimmer (the Matrix's heat rule already makes lasers and plasma strong against hot hulls).
- The dive repeats every 120 s, shorter at higher Fear. It is skipped if the player has no weapon that can reach `THERMO_Y`, so there is no free damage when nothing can respond.

**Enemy answer:** this is an attack move. It answers a defence stack of sat-only reach by threatening to engage the ground fight directly.

**Research gate and attachment:** none to build. Counter is any ceiling-reaching weapon, such as `directedenergy`, `plasma` and `massdrivers`.

**Science:** real aerobraking and re-entry heating. A hull descending into the thermosphere heats and drags.

**Code hooks:** `hold` retargeting in the supers block of `updEnemies` (line 7150), `SPACE_DESCEND_Y` (line 1733), `heat` matrix handling (damage flow near line 5833).

**Size:** S, TM1.

**Why it's fun:** the unreachable boss comes down to fight, and your AA finally gets a turn.

---

## Hot take

Make space a two-way theatre: the fleet uses the same rules the player does. It tracks your orbital footprint and fields hunters, logistics and a fire plan scaled to it. Every one of these proposals triggers off the Fear register, so a player who never builds a satellite never sees a satellite hunter. A player who builds a thousand sees the fleet answer with something worth shooting at, with a payout if they win. The cost is attention from the enemy, never a tax on the player's toys.
