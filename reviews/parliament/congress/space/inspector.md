# Inspector's report: the Space Congress

Four seats, 20 proposals. I checked every code claim I challenge against `title.html` (v4.16, 14,804 lines). Line numbers below are from that file. Nothing is faulted for lacking the v4.17 Ledger API.

## Facts that decide several verdicts

- **Space units have no ammo or fuel.** `fuel` is built only when `d.domain === 'air'` (4899). The space defs (3830-3836, 3911) carry no `ammo` or `fuel`. Any proposal that "refuels" or "rearms" space hulls needs new state.
- **Fear investments are extra bodies outside `G.fleet`.** `fearSpawn` (7557) never touches `G.fleet`. The grant gate (`fearSchedule`, 7560) is one per 90 s, capped per kind per band. The Fear header (7509) says Fear "NEVER changes `G.fleetMax` or a wave's size". Scaling a hull count by the player's spend breaks that spirit.
- **Only the axes in `fearAxes` can trigger an investment.** The norm keys are `air`, `skyNavy`, `strikes`, `aura`, `buried` and `fam:*` (7553). Axes named `spaceFleet` and `orbit` do not exist. `spaceReach` lives in the separate fleet-intel function (7228-7254), not in Fear.
- **`b.captured` (4345) is the city-fall flip of buildings** (`setCityCaptured`), not an ownership change for units. No enemy-to-friendly conversion exists anywhere.
- **The Flagship is one-per-match and immobile.** It is gated by `G._carrierSpawned` (6871) and has `spd: 0` (7107). Its death already deletes a quarter of the fleet (8829).
- **Strikes already reach altitude.** `strikeAimPoint` (8858) snaps to airborne enemies. AUTO silos have a "strongest target" mode. Conventional strikes already cost no stability (`stratStab`, 8853, applies only to `taboo` strikes).

---

## Astronautics Bureau

**A1. Reusable Boosters: FIX.**
- *Charge:* the paper's own stated effect is to "replace much of the static lift cap" with a cadence. A cadence of 8 s per pad does not bind when builds already take 9-15 s (3830-3836). So it is either cosmetic or, if it binds, a cap by another name. The per-pad booster pool, with its 4% loss chance, is also bookkeeping the player never asked for (One-Button Law).
- *Fix:* leave `orbCap()` alone. Make reuse one standing toggle on the Space Center that refunds most of the rocket part and plays the booster landing. Cadence is just production time.

**A2. Debris Fields (Kessler): FIX.**
- *Charge:* duplicate of F2's debris cloud, and of O3's "flak cloud" enemy answer. Three seats proposed three debris systems. Separately, as written it taxes the player for winning, because killing the enemy grid hurts your own satellites.
- *Fix:* one shared debris grid (40 px cells, 150 cells, so cheap). By default it hurts enemy hulls first, and the player's own sats take half. Sweepers or Tenders clear it automatically.

**A3. ASAT Direct-Ascent Hunters: FIX.**
- *Charge:* partly FALSE and a duplicate. The paper says "silos and strikes cannot touch" the grid. But strikes snap to airborne enemies and burst at altitude (8858). The Heavy Guided Missile costs 35 IC, while the KKV costs 70. Rods and the Orbital Gun already reach the grid.
- *Fix:* do not add a warhead. Add an "ORBIT" option to the existing AUTO silo target mode, and give the grid a new Decoy Sat answer. Check missile reach to `MESO_TOP+40..120` before building.

**A4. The Launch Loop: FIX.**
- *Charge:* the unit is invalid on its own. "+20 lift per minute" mixes a cap (`orbCap`) with a rate that exists only if A1 lands. It also partly duplicates the Space Station, which already skips launches (`noLaunch`, 4075).
- *Fix:* merge with A1 as the late-tier cadence project, or make each section a flat `orbLift` multiplier step. The Loop Breaker answer is good, so keep it.

**A5. Station-Keeping and Delta-v: FIX.**
- *Charge:* duplicate of O2 (Tenders). It also adds a silent failure state. A dry 50 HP Halo burning at 6 HP/s is dead in about 8 s from neglect, which is hidden attention work. The paper's own claim that "air has fuel, space does not" is TRUE, which means new state on every space unit.
- *Fix:* merge into the Tender. A dry satellite stops firing and does not die. Stations refuel in range for free.

---

## Deep Space Directorate

**D1. The Orbital Carrier "Bastion-Deck": KEEP.**
- *Charge:* none that sticks. 12 Darts per deck, free refill, an uncapped +10% fire-rate aura and "10 carriers is 120 fighters on a lift bill of 100" are exactly the intended stacking (aura stacking, "limited only by money"). The named answers are Flak Lattice hulls and Hunter-Killer Wasps.
- *Note:* the Dart is nearly the Orbital Strike Fighter (`ostrikefighter`, 3836) under another name. Reuse that def as the Dart body so there is one space-fighter roster. Rail 18 against the Flagship's armour 30 will whiff, so Darts are a grid-killer, which is correct specialisation.

**D2. Prize Crews (boarding): FIX.**
- *Charge:* the hook is FALSE. `b.captured` (4345) flips buildings when a city falls. It is not a unit-ownership system. There is no enemy-to-friendly conversion for 25+ enemy kinds, so "M, TM1" is optimistic. As written it is also a snowball: every bombarder kill becomes a free hull, "off the army cap" and "no lift cost". That brushes the HELD abolition of the army cap, and a free engine with no cost at all is the power creep the tenet bans.
- *Fix:* captured hulls become a **turncoat** for 60-90 s (an enemy def with a faction flip), with a Marine Pool cost per hull. Name the Scuttle Charge answer (already given). It is the boldest idea here, so make it a timed one, not a permanent one.

**D3. The Interdiction Net: FIX.**
- *Charge:* a duplicate of O4 (standing space posture), and its numbers are invented ("20% to 60% kill ratio" is not measured). "x2 damage and ignore armor for 12 s" against 450 bodies is huge, but the Decoy Falls and Aerobrake Skiffs answers are named. Its Pickets cannot reposition (they are `sat` units with `speed: 0`), so INTERDICT really means the mobile hulls only.
- *Fix:* merge with O4 into one **Space Posture** standing choice. Say plainly that only mobile hulls reposition.

**D4. The L-Point Anchorage: FIX.** This is the best of the three L-point bases (see "L-point verdict" below).
- *Charge:* L2's "auto-reinforce any orbital loss at 50% IC" is a free-replacement buff whose only answer (the Blockade) is vague about where it sits. "Nothing exists on the map" contradicts a Blockade you must kill.
- *Fix:* the Blockade hulls are real anchored hulls at `SPACE_Y()*.5` (same pattern as the siege station, 7118), so the player can kill them. Keep the Moon Quarry (+15 IC/s against a Power Plant's +7; the Blockade is the answer). Drop the 50% free reinforcement, or turn it into a cheap fast rebuild.

**D5. Decapitation Wing: FIX.**
- *Charge:* mostly a duplicate and internally contradictory. The Flagship's death already costs the fleet 25% (8829), and the withdrawal rule is already live (v4.6.0). "+4% per paint source, up to +200%, no cap" is a cap. "Sovereign jumps behind a Prism Wall" fails because it is `spd: 0` and arrives once per match (6871).
- *Fix:* make FLAGSHIP PRIORITY the fourth value of the Space Posture. Drop the "falls back" idea and keep the Decoy Flagship, which is cheap and fits. Delete the "no cap" wording.

---

## Fleet Analyst (Orbital Desk)

**F1. The Orbital Ground Track: FIX.**
- *Charge:* breaks "Fear never grows the fleet". "Count = 1 + floor(spaceInvest/2000 IC)" scales bombarder count with the player's spend and bypasses the per-band cap (7560).
- *Fix:* keep the wave's existing bombarder count and only add the motion. Escorts must follow the hull, since `wallGrid` grid bodies spawn around it (10841).

**F2. The Shepherd Ring (Hunter Satellites): KEEP.**
- *Charge:* none that sticks. A hunter pack scaled to your satellite count meets volume with volume, and the answer is named (Point Defense, shields). It needs a new Fear axis, because `spaceFleet` is not in `fearAxes` (7553). Cap pack size, not only pack count. Its debris cloud belongs to the shared debris system (A2).

**F3. The Lance Barrage: FIX.**
- *Charge:* micromanagement, and it targets mass. "Shift units, raise a dome" is per-event attention for the player. Choosing the densest 800 px of value punishes the 9,000-unit army the game celebrates. 9 lances at 150 x t in 90 px also one-shot most unbuffed units at high t. That is the enemy power creep the tenet forbids.
- *Fix:* the response is automatic (domes and sirens), and the number of lances is fixed so a bigger army dilutes the strike. Keep the 6 s telegraph.

**F4. The Lagrange Staging Point: KEEP (merge with D4's Blockade).**
- *Charge:* none that sticks. It copies the siege-station pattern (cap 1, salvage `300 + maxHp*.5`, 7592), so it is cheap. Despite the name it sits on the map at `SPACE_Y()*.5`. "Grid respawn after 40 s" is a new respawn system, since the grid is spawned by the bombarder (10841).
- *Merge:* D4's Blockade and this relay are the same hull. One hull gives the space war an objective and the Anchorage an enemy.

**F5. The Hull Descent: KEEP.**
- *Charge:* none. It is a gift: armour drops and a punish window opens. It is skipped when the player cannot respond.

---

## Orbital Command

**O1. Orbital Shipyard Ring: FIX.**
- *Charge:* duplicate. The Space Station is already "+8 lift, no-launch, -30% space cost, rocket parts" (4075). A new "ring" is the same building drawn larger. A connected-neighbour graph is a perf and bookkeeping cost. The uncapped +1% fire rate per segment is intended stacking and fine. The 4% max HP/s heal is strong but answered by the Ring Cutter.
- *Fix:* build segments as a Station upgrade tier using the existing `aura` field, with no new graph. The "orbit" Fear axis must be added (it does not exist today).

**O2. Orbital Depot Tenders: FIX (merge with A5).**
- *Charge:* duplicate of A5, and "regain ordnance" is FALSE for space hulls, since none carry ammo (3830-3911). The pure-bonus design is correct and tenet-friendly.
- *Fix:* one Tender: +fire-rate aura and free refuel (A5), built by the aura grid. Drop the ammo claim.

**O3. Constellation Net: FIX.**
- *Charge:* perf risk. 500 motes each scanning 600 px for friendly sats is O(n^2) and a new entity per mote. 500 motes at +0.3% would stack to +150%, which is intended stacking.
- *Fix:* build the motes as one swarm unit that grows bodies (the v3.103 pattern), and use the aura grid (`AURA_BS`) for the bonus. Lift 0.2 rounds badly, so charge it per batch.

**O4. Standing Fire Orders: FIX (merge with D3).**
- *Charge:* duplicate of D3's posture, and the rods already fire at ground via `notSpaceStationed` (5135). "Shade Cloud blocks line of fire" has no system behind it in a one-dimensional game. "+40% on targets already hit by two others" needs per-enemy hit tallies each frame. Changing airOnly sats (`satlaser`, `missilesat`) to shoot ground is the real new content.
- *Fix:* fold into Space Posture as COVER THE LINE. Drop the Shade Cloud, and use the existing Flak Belt-style investment as the answer.

**O5. Lagrange Citadels: CUT.**
- *Charge:* TM2 by the seat's own admission (new fixed-point map objects and a layer). It duplicates D4. "-10% Fear growth on the orbit axis" is FALSE: Fear has no growth rate to cut (it is a 60 s average, 7509-7527) and no "orbit" axis. "Respawn fallen hulls at half cost" is free reinforcement.

---

## Duplicates and merges

1. **Tankers: A5 + O2.** One Tender, as a pure bonus.
2. **Debris: A2 + F2's cloud + O3's flak answer.** One shared debris grid.
3. **Posture: D3 + O4 + D5.** One Space Posture standing choice: GUARD / INTERDICT / COVER THE LINE / FLAGSHIP.
4. **Cadence: A1 + A4.** Boosters and the Loop as tiers of one launch-rate system.
5. **L-point: D4 + O5 + F4.** See below.

## L-point verdict

Three seats proposed an L-point base. **D4 (Anchorage) is best.**
- It is TM1, with no map layer. O5 is TM2 and needs three new fixed-point objects.
- Its stats have a visible HUD chip and the enemy answer is a killable hull.
- F4 is its natural enemy half, not a rival.
- O5 should be cut, and its "Siege Fleet" answer reused as the Blockade escort.

## Intended designs, not bugs

- **Aura stacking** (O1 segments, O3 motes, D1 deck aura) is limited only by money. Do not cap it.
- **The ally influence shave** is the intended influence sink. None of these papers touches it.
- **Upkeep from income** is correct for A4's power draw and A5's fuel. It never drains the bank.
- **Fear never grows the fleet.** The correct reading is that investments are extra bodies on a cap and a clock, not a bigger wave. F1's count formula is the one real violation.

## The five best proposals

1. **D3 + O4 + D5: the Space Posture.** Space force finally has a job against the drop. It costs one standing choice, uses the real Drop Forecast, and the Decoy Falls answer is named.
2. **D1: the Orbital Carrier.** It is the first volume play in orbit, it reuses the swarm and strike-fighter code, and the stacking aura is intended design.
3. **D4 (with F4): the Anchorage and its Blockade.** It is the best L-point, it is stats only, and the war gets a visible objective.
4. **F2: the Shepherd Ring.** It is a clean investment where volume meets volume. Its payout and counters are already in the game.
5. **O3: the Constellation Net.** "Say yes to a thousand satellites" is the fantasy. It needs the swarm-unit fix to be safe.

**Honourable mentions:** F5 (cheapest to ship) and D2 (boldest, as a timed turncoat).
