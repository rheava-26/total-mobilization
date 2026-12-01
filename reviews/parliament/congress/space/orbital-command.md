# Orbital Command: filed paper (Space Congress)

**Opening.** Orbital Command reporting. The President says space "feels limited", and the code agrees. Space is a flat lift budget with nothing to build on. `orbCap()` (line 4442) just sums `orbcap` from two buildings (Space Center 5, Space Station 8), and every space unit spends `lift` 2-6 out of that pool. So a bigger space force means more of the same two buildings and a bigger rocket-part stockpile. Eleven space hulls exist (`satlaser`, `missilesat`, `rods`, `spacefrigate`, `ogunboat`, `opicket`, `ostrikefighter`, `dreadnought`, and so on), and all of them are single-purpose guns parked at one altitude: satellites sit at `SPACE_STATION_Y` (line 10180) and mobile hulls share one band (line 10208). There is no orbital logistics, no orbital economy, no combined arms and nothing in space that gets stronger with volume. On the enemy side, the only space-specific answer is the Orbital Siege Station (line 7118), and it only taxes income by x0.85. Our high ground has no depth, so here are five ways to give it some.

---

## 1. Orbital Shipyard Ring ("the Cradle")
*A buildable ring that turns orbital lift from a budget into a fleet-wide multiplier.*

**Player sees and does:** A new Space Station add-on, built by clicking a button. A visible ring forms in the exosphere, one segment per build. Every space hull you own spawns from the ring, and the ring grows a docking cradle that keeps visibly repairing and rearming your ships.

**Mechanic and numbers:**
- Cost 600 IC + 3 rocket parts per segment, 30s build, 300 HP, armor 12.
- Each segment adds +6 lift, and each segment connected to a neighbour adds +1% to all space-unit fire rate and +1% repair.
- Ships within 400 px of any segment heal 4% max HP/s and rearm. Bonuses stack linearly with segments and have no cap.
- Every 10 segments (a "Spoke") also adds a free garrison picket.

**Enemy answer:** The fleet's "Ring Cutter" corvette (new Fear axis "orbit") hunts anchored segments. A broken segment splits the connected bonus, so you defend the chain, not one building.

**Research gate:** Orbital Command, then Space Age. Attaches to the existing Space Station.

**Science:** Real: rotating station architectures and on-orbit assembly. The ring is SCI-FI at scale.

**Code hooks:** `orbCap()` (line 4442), the `spacestation` building def (line 4075), `drawOrbitalStation` (line 11501).

**Size:** M. **TM1.**

**Why it's fun:** You physically grow a wall of steel across the sky, and every segment makes the whole fleet better.

---

## 2. Orbital Depot Tenders (the "Gas Station" line)
*Autonomous refuel-and-resupply ships that give space units ammo, so space hulls fight longer and harder with volume.*

**Player sees and does:** A new cheap unit, the Tender, built once per ~20 hulls. Tenders trail the fleet and beam resupply to nearby space hulls. You add Tenders as your fleet grows and watch them top up ammo and range.

**Mechanic and numbers:**
- 180 IC, 1 rocket part, lift 2, 90 HP.
- Each Tender supplies up to 20 hulls in a 500 px aura. Supplied hulls get +25% sustained fire rate, and the pool of hulls a Tender can serve grows with each Tender.
- Unsupplied hulls fire normally (no penalty), so this is a pure bonus. Gunboats and strike fighters also regain "ordnance" mid-fight instead of retreating.

**Enemy answer:** Tenders are soft. The Autofleet's "Hunter Frigate" (a new orbital investment at Fear 2) targets support ships first, which forces you to escort them with Gunboats.

**Research gate:** Space Age plus Automation. Attaches to Space Station production.

**Science:** Real: on-orbit refuelling and propellant depots. The beamed resupply is SCI-FI.

**Code hooks:** `ogunboat`/`ostrikefighter` defs (lines 3834-3836), the carrier ordnance code (v2.6.0), `fighterAI` and the band clamp (line 10208).

**Size:** M. **TM1.**

**Why it's fun:** A fleet that flies with its supply train feels like real orbital doctrine, and a bigger fleet is a better one.

---

## 3. Constellation Net ("Starlink Grid")
*Mass-produced cheap satellites that only work as a mesh, so more of them make each one stronger.*

**Player sees and does:** A new tiny satellite, the "Relay Mote", built in batches of 20 by a single click. The motes link into a visible lattice across the sky. The more motes in range of each other, the harder every satellite and picket inside the lattice hits.

**Mechanic and numbers:**
- 25 IC, 6 HP, lift 0.2 per mote (a batch of 20 costs 4 lift).
- Each mote adds +0.3% to the damage and range of every friendly satellite within 600 px, and +1 overload hit before a nearby mote pops. Linked motes share one shot's targeting, so a lattice of 500 motes behaves like a single orbital radar.
- Real cost: the lattice shrinks when motes die, but that is the cost. It never caps.

**Enemy answer:** "Debris Cloud" shell: the Autofleet detonates a flak cloud in orbit that kills motes in bulk (Fear axis "orbit"). You counter with Picket satellites and Tenders.

**Research gate:** Information Age spine to Automation. Attaches to the existing Orbital Picket.

**Science:** Real: satellite mega-constellations, mesh networking, and Kessler-syndrome debris risk.

**Code hooks:** `opicket` def (line 3835, `pd: true` interception), the satellite hold-altitude clamp (line 10180), `orbCapUsed` (line 4444).

**Size:** M. **TM1.**

**Why it's fun:** You get to say yes to a thousand satellites, and the sky fills with a visible web that really hits harder.

---

## 4. Orbital Bombardment Control ("Standing Fire Orders")
*A one-time standing order that makes your whole constellation shoot ground targets for you.*

**Player sees and does:** In the Space Center menu a single toggle: "Cover the line." When on, every `rods`, `missilesat` and `satlaser` automatically drops fire on the enemy ground column nearest to your cities, with no aiming. A clear orbital strike line draws on the target.

**Mechanic and numbers:**
- Automatic by default; the toggle also offers a second standing choice, "Cover the line / Hold for air / Hold for orbit". It is one choice, set once.
- `rods` already hits ground targets via `notSpaceStationed`. This widens satellites to a priority list so overlapping fire focuses on high-HP landers, with +40% damage vs. targets already hit by two other satellites (the specialisation bonus).
- Volume scales it: 30 satellites focus 30 shots on one victim, and 300 can erase a whole beachhead.

**Enemy answer:** "Shade Cloud" investment: the fleet launches orbital screen pods that block the line of fire to ground targets for 20s, so you need a mix of weapon families.

**Research gate:** Orbital Command plus Kinetic Weapons. Attaches to the Space Center.

**Science:** Real: tungsten-rod kinetic bombardment (the "Rods from God" concept) and satellite fire control.

**Code hooks:** `notSpaceStationed` (line 5135), the `rods` def (line 3832), the Aegis-style one-button auto toggles elsewhere in the game.

**Size:** S. **TM1.**

**Why it's fun:** The sky above your cities gets visibly angry, and you never have to aim a thing.

---

## 5. Lagrange Citadels (high ground you can hold)
*Fortified orbital platforms on fixed points that the enemy must come and take.*

**Player sees and does:** A late build: a Citadel anchors at one of three Lagrange points marked on the minimap. It becomes a hard-to-kill base for your fleet, with a garrison and a cannon. You win those points to control orbit.

**Mechanic and numbers:**
- 1,800 IC, 6 rocket parts, +12 lift, 1,500 HP, armor 20; it hosts the Orbital Gun or Dreadnoughts as a bonus.
- Holding a point gives +15% IC from orbital trade and doubles ring bonuses within 700 px. Each Citadel you hold gives -10% Fear growth on the orbit axis.
- A Citadel also acts as a respawn point for fallen space hulls (half cost).

**Enemy answer:** The Autofleet sends a "Siege Fleet": the existing Orbital Siege Station scaled up, plus escorts, aimed at the nearest Citadel. Fear axis "orbit" ramps to 4 as you hold more points.

**Research gate:** Space Age plus Orbital Command, with a Megaproject Ledger entry. Attaches to the Space Station.

**Science:** Real: Lagrange points are stable gravity wells used for observatories and proposed colonies. The citadel weaponry is SCI-FI.

**Code hooks:** `siegestation` enemy (line 7118), `registerInvestment` (line 7693), the Megaproject Ledger.

**Size:** L. **TM2** (needs new fixed-point map objects and a map layer).

**Why it's fun:** Fighting over actual territory in orbit makes space a front, not a backdrop.

---

## Hot take
Stop treating orbit as a place where weapons sit and make it a place where the economy lives. Give the space belt its own volume-driven loop: segments, motes and tenders all scale with count, and the enemy's only answer is to cut the net. If the fleet has to hunt our infrastructure to win, space becomes a theatre instead of a rack of guns.
