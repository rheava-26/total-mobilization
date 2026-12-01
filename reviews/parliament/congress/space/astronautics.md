# Astronautics Bureau: paper to the Space Congress

Mass to orbit is the whole of spaceflight. Today the game charges the player for mass to orbit once, at the pad, and then forgets it. No rocket is ever reused, no stage falls back, and no wreck stays in orbit. The President says space "feels limited". The code agrees, and the reasons are structural, not numeric. Below is the audit, then five proposals that turn the sky above the Line into a place with traffic, wreckage and a logistics tail, all of which grow with volume.

## Audit: why space feels limited

- **Lift is a flat headroom number.** `orbCap()` (title.html:4442) sums `orbcap` from buildings: Space Center 5, Space Station 8. `orbCapUsed()` (4443) sums each unit's `lift`. A Halo costs 3 lift, so one Space Center holds one Halo and a bit. This is a population cap with a rocket painted on it. Nothing happens over time, so there is no cadence and no volume to scale.
- **Launch is a cosmetic.** `launching` (4897) only makes the unit climb at 150 px/s, or 560 px/s once `spaceage` is researched (10164). The cost is a single `rocketpart` (`comp`, capped at 60). The Space Station sets `noLaunch` and skips even that. Launching has no failure, no cooldown, no booster and no pad.
- **The roster is eight thin hulls.** There are six satellites and escorts of 40 to 110 HP, a strike fighter and the Dreadnought (all `domain: 'space'`, 3830-3911). Most are `airOnly`. They hold "above the Space Center that launched it". They have no orbit, no station-keeping and no fuel. Air units have `fuel` and `AIR_FUEL_BURN`, but space units do not.
- **Space has no memory.** I grepped for Kessler and debris. The only hits are visual: `xDrawSpace` (6109) draws "an expanding glittering debris shell" that vanishes. A killed railsat or lasersat (7111-7112, anchored at `MESO_TOP()+40..120`) leaves nothing behind. The bands `SPACE_Y` (22%) and `THERMO_Y` (56%) only matter as target ceilings.
- **Re-entry is one-way.** `e.reentry` and `e.hold` (7148) describe the enemy's descent. The player has no mirror of it: no heat, no deorbit, no controlled return.
- **The player has no anti-satellite tool.** The enemy's satellite grid (railsat, lasersat, mender) can only be killed by your own space units, plus the Orbital Gun and AA that reaches that high. Silos and strikes cannot touch it.

The result is that space is a bucket of eight unit types behind a building cap. Volume does nothing, because 100 Space Centers just give a bigger bucket. These five proposals add a flow where the game has a stock.

---

## 1. Reusable Boosters

*Every launch spends a booster, and the booster flies home to be launched again.*

**What the player sees and does.** The player builds Space Centers and queues satellites as before. Each launch shows the rocket climbing, staging, and the first stage arcing back to land at its pad. It is a standing choice on the Space Center: EXPENDABLE (cheap) or REUSABLE (recovery).

**Mechanic and numbers.**
- Each pad has a booster pool. A launch needs one booster, so 1 booster per 3 lift flown.
- Expendable boosters are free but burn 1 extra rocket part each.
- A Reusable booster costs 60 IC to add to the pool and returns after 20 s with a 4% loss chance per flight, so about 25 flights per booster.
- The pad turnaround (the cadence) is 8 s per pad. A Space Center fills 8 s slots, so ten pads launch ten times as fast.
- The cadence replaces much of the static lift cap. Orbital lift becomes lift per minute across all pads.

**Enemy answer.** The Autofleet already invests in answers (Fear). It adds a **Pad Scourge** raid: single hulls that dive on a launching rocket, because a rocket at max-Q is at its most vulnerable. A booster killed on the pad costs 5 s of cadence.

**Research gate.** Space Age plus Kinetic Weapons (the booster is a landing-leg and reuse module). It attaches to the Space Center building, not a new building.

**Science.** Real. Reuse is a delta-v and mass-fraction trade: landing fuel costs payload, and reuse repays it over many flights.

**Code hooks.** `orbCap()` and `orbCapUsed()` (4442-4443); the `launching` and `railLaunch` fields (4897, 10164); `COMP` (3791) for the part sink.

**Size.** M. **TM1.**

**Why it's fun.** You watch your launch rate climb from one rocket a minute to a thundering ladder of rockets.

---

## 2. Debris Fields (Kessler)

*Every satellite kill leaves a cloud, and clouds chew up satellites in the same band.*

**What the player sees and does.** When a satellite or orbital hull dies, a glittering debris belt appears on the strip at its altitude, drawn as a faint band. Any satellite in the belt takes slow, steady damage. The player does nothing; it simply happens. A new building, the **Debris Sweeper**, cleans it up.

**Mechanic and numbers.**
- Debris is a per-column density, at 40 px resolution, in the SPACE band only.
- A satellite kill adds 1 unit of density. An Orbital Annihilator kill adds 8. Density decays at 1% per second.
- Units and enemies in a cell take 0.15% max HP per second per density point, with a cap of 6 points.
- It cuts both ways, by design. You win the sky by killing the enemy grid, and your own sats then bathe in the wreckage.
- This turns the Orbital Gun's one-shots into a choice. You can intentionally shatter a Bombarder to **seed a minefield** over a landing.
- Sweepers (180 IC, 1 per 600 px) pull density down 4 points per minute each, so they scale with volume.

**Enemy answer.** The fleet's **Debris Hulks** (a Fear-1 investment) fly in to seed fields over your Space Centers, and **Salvage Sweepers** clear their own grid.

**Research gate.** Orbital Ops, with the Sweeper unlocked by Kinetic Weapons.

**Science.** Real. This is the Kessler cascade, where collisions in orbit make more collisions. A 2007 ASAT test left thousands of trackable fragments for decades.

**Code hooks.** `xDrawSpace` (6109) for the shell visual that today vanishes; `spawnEnemy` kinds at 7111-7113 for the grid hulls; the kill hook near 8506.

**Size.** M. **TM1.**

**Why it's fun.** Killing is no longer free. You wreck the sky and then live in it.

---

## 3. ASAT: Direct-Ascent Hunters

*Silos get an anti-satellite interceptor, so the player can finally shoot the enemy's orbital grid from the ground.*

**What the player sees and does.** A new Silo warhead, the **Kinetic Kill Vehicle (KKV)**, sits in the strike menu. The player sets a standing order: AUTO-ASAT on or off. When on, silos fire at enemy satellites as they park, one KKV per sat, with no aiming.

**Mechanic and numbers.**
- KKV: 70 IC, no stability cost, range to the SPACE band, one-shot kill on any satellite (railsat, lasersat, mender; HP 15 to 110), 40 dmg to Orbital hulls.
- It uses the strike stockpile (Munition Factory). It is a plain kinetic hit with no explosion, which means it makes no Kessler cloud unless the target is large.
- A dedicated **ASAT Battery** (cat DEF) holds 6 KKVs and reloads one per 12 s.
- Mass use scales with silo count.

**Enemy answer.** The fleet jams and decoys. **Decoy Sats** (cheap, 1 HP) eat KKVs, and **Shielded Grid Hulls** need two. The Fear response is a "Sat Screen" mission type.

**Research gate.** Kinetic Weapons plus Point Defense. It attaches to the Missile Silo.

**Science.** Real. It is a direct-ascent ASAT: a hit-to-kill vehicle launched on a ballistic trajectory, as in the 2008 SM-3 shootdown.

**Code hooks.** `armSilo` (strike flow); `acquireEnemy` (5006) and `notSpaceStationed` (5135) for the targeting rule; the strat stockpile.

**Size.** M. **TM1.**

**Why it's fun.** Your silos are no longer idle against the sky, and every enemy grid is a target list.

---

## 4. The Launch Loop

*A megaproject that gives orbital lift in volume, built in sections like the Long Gun.*

**What the player sees and does.** In the PROJECTS tab, the player commits to the Launch Loop and builds it in sections. Each finished section is a rotor arc across the sky. A finished loop launches a continuous stream of satellites with no rocket.

**Mechanic and numbers.**
- Each section: 900 IC, 12 s build, +20 lift per minute.
- A full loop (8 sections) gives +160 lift per minute and removes `rocketpart` from launches.
- It is a vulnerable line. Cut a section and the throughput stalls.
- It costs 40 power per section (Power Plants), paid from income and never drains the bank.

**Enemy answer.** The **Loop Breaker**, a thermosphere hull that fires at the arc. It is a Fear-2 investment, answered by Aegis and AA at height.

**Research gate.** Mass Drivers plus Space Age. It attaches to the Megaproject Ledger and, as a hook for later, the held Spinning Ring.

**Science.** Real, speculative. Launch loops (Lofstrom, 1981) use a rotating magnetic belt to accelerate payloads electromagnetically. Marked SCI-FI at this scale.

**Code hooks.** The Megaproject Ledger and The Long Gun sectioned build; `orbCap()` (4442); `gmod.noLaunch` (4075).

**Size.** L. **TM1** (reusing the Long Gun's section code).

**Why it's fun.** A thin arc across the sky and a sustained flood of hardware overhead.

---

## 5. Station-Keeping and Delta-v

*Satellites burn propellant to hold their orbit, and a tanker crew keeps them up.*

**What the player sees and does.** Every satellite gets a thin fuel bar, like aircraft. Tankers are queued once, and they top up satellites without orders. A satellite that runs dry sinks slowly and burns up in re-entry, shown as a streak.

**Mechanic and numbers.**
- Satellites burn 1 delta-v unit per 4 s while holding, 3 times that when moving to a new band.
- A Halo carries 120 units (about 8 min). An **Orbital Tanker** (160 IC, 2 lift) carries 600 units and refuels in a 400 px radius, automatically.
- It takes one Tanker per 5 satellites.
- This is a running cost: it lowers income and never drains the bank.
- A dry satellite loses altitude and takes re-entry heat damage of 6 per second under the THERMO_Y line.

**Enemy answer.** The fleet adds **Tanker Hunters**. Killing a tanker strands everything that depends on it, which makes it a Fear-1 reply.

**Research gate.** Orbital Ops. It attaches to the Space Station: any station in range refuels for free.

**Science.** Real. Delta-v, station-keeping against drag and the Rocket Equation, with decay and re-entry on failure.

**Code hooks.** Air `fuel` and `AIR_FUEL_BURN` (4899); the `fuel0` unit field; `e.reentry` heating (7148).

**Size.** M. **TM1.**

**Why it's fun.** Space becomes a living fleet with a supply line, so the player has something to protect and the enemy something to hit.

---

## Hot take

The Space Center should stop being a building and become a **pad count**. Lift as a cap is the wrong quantity. Launches per minute is the right one, because it grows with the number of pads and boosters, the way the rest of the game grows. If the President accepts only one proposal, take Reusable Boosters, because every other space idea becomes more fun once there is cadence to spend.
