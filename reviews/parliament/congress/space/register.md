# Space Congress: register

*Clerk's register for the President's tick. Built from the four seat papers and the Inspector's report. Not committed.*

This Congress asks for a space force with a job. Today orbit is a lift budget over eight single-purpose guns, and nothing up there grows with volume. The 20 proposals become 14 register entries: the Inspector's merges fold three posture ideas into one, two tanker ideas into one, two cadence ideas into one, two L-point ideas into one, and three debris ideas into one shared grid. Lagrange Citadels is cut. The three strongest ideas are the **Space Posture** (one standing choice that gives orbit a job against the drop), the **Orbital Carrier** (a volume play that reuses the swarm and strike-fighter code) and the **L-Point Anchorage** with its Blockade (a stats-only base and a killable enemy hull).

## The register

- [ ] **Space Posture**: One standing choice on the Space tab sets what orbit does: GUARD, INTERDICT, COVER THE LINE or FLAGSHIP.
  - Numbers: INTERDICT gives re-entry hulls x2 damage and ignores armour for 12 s of the fall. Three Pickets in range form a +30% net. COVER THE LINE aims satellites at the enemy ground column nearest your cities. FLAGSHIP sends carriers and Dreadnoughts at the Sovereign, +4% damage per paint source up to +200%. Enemy answer: Decoy Falls, a Decoy Flagship, and the Flak Belt investment against COVER THE LINE. Gate: Orbital Command; INTERDICT needs Point Defense, COVER THE LINE needs Kinetic Weapons, FLAGSHIP needs Antimatter. Size M. TM1.
  - Inspector: KEEP, the top idea. Fixes applied: D3, O4 and D5 merged into one posture. Pickets cannot move (`speed: 0`), so only mobile hulls reposition. Shade Cloud cut, since no line-of-fire system exists. The +40% hit-tally bonus left out, since it needs per-frame tallies. "Falls back" dropped. "No cap" wording struck.

- [ ] **Orbital Carrier "Bastion-Deck"**: A space carrier parks in the exosphere with 12 Darts that hunt above the stratosphere, refill and return to the deck by themselves.
  - Numbers: 900 IC, 20 MP, 30 s build, 1,400 HP, armour 14, lift 10. Darts: 20 HP, 18 rail damage, speed 45, refill 3 IC each, one every 2 s. The carrier gives +10% fire rate to orbital hulls within 600 px, stacking with money. Enemy answer: Flak Lattice escorts, and Hunter-Killer Wasps that go for carrier decks. Gate: Orbital Command plus Particle Beams. Size L. TM1.
  - Inspector: KEEP, no fix needed. Note: the Dart should reuse the Orbital Strike Fighter definition, so there is one space-fighter roster. Darts are a grid-killer, not a Flagship-killer, which is the right specialisation.

- [ ] **L-Point Anchorage and Blockade**: An ANCHORAGE chip appears on the HUD, and a killable Blockade hull sits at the Lagrange point as the enemy's answer.
  - Numbers: Three sections. Moon Quarry (+15 IC/s, +6 rocket parts/min). L1 Dock (+40 lift, carrier refill twice as fast). L2 Citadel (reserve hulls that refit instantly). Costs 3,000, 9,000 and 24,000 IC. The Blockade is one anchored hull at `SPACE_Y()*.5`, 3,000 x t HP, armour 18, cap 1. Killing it restores the base's stats. Enemy answer: the Blockade. Gate: Space Age plus Orbital Command, as a Megaproject Ledger entry. Size M. TM1.
  - Inspector: FIX, the best of the L-point ideas. Fixes applied: the Blockade is a real hull the player can kill, and the Staging Point merged in as that same hull. The 50% free reinforcement dropped, with a cheap fast rebuild as the Inspector's replacement. The 40 s grid respawn dropped, since it needs a new respawn system. "Nothing exists on the map" struck. Treated as requested, since the President's merge list names this L-point.

- [ ] **Shepherd Ring**: The fleet sends small hunter packs out of its bombarder grid to kill your satellites, and you answer with more satellites, Point Defense and shields.
  - Numbers: Hunter 60 x t HP, armour 4, speed 140, range 700, 30 damage at 1.2 shots/s. Packs of `floor(orbital units / 6)`, at most 3 alive. Counters: Point Defense and Deflector Shields. Gate: none for the enemy. Size M. TM1.
  - Inspector: KEEP. Fixes applied: cap the pack size, not only the pack count. Its debris cloud moves to the Shared Debris Grid. Needs a new Fear axis, since `spaceFleet` does not exist.

- [ ] **Constellation Net**: Mass-built Relay Motes link into a sky lattice, and every friendly satellite in range hits harder.
  - Numbers: 25 IC per mote, built in batches of 20. Each mote adds +0.3% damage and range to friendly satellites within 600 px. 500 motes stack to +150%, which is intended. Lift is charged once per batch. Enemy answer: the Shared Debris Grid. Gate: Information Age spine to Automation. Size M. TM1.
  - Inspector: FIX. The motes become one swarm unit that grows bodies, the drone-swarm pattern. The bonus comes from the aura grid (`AURA_BS`), not a 600 px scan per mote. Lift is charged per batch.

- [ ] **Hull Descent** (touches held: Thermosphere): From Fear 3, one bombarder at a time dives into the thermosphere, fires for 25 s where your AA can reach it, then climbs back.
  - Numbers: The hold moves from `SPACE_Y()*.7` to `THERMO_Y()-60` for 25 s. Armour drops to 10, snipe rate doubles, and it takes +40% damage from all families. Repeats every 120 s, faster at higher Fear. Skipped if no weapon reaches the thermosphere. Enemy answer: the dive is the attack. Counters: Directed Energy, Plasma, Mass Drivers. Gate: none to build. Size S. TM1.
  - Inspector: KEEP, honourable mention, the cheapest to ship. No fix. The dive uses the thermosphere band, which is held, so the President decides.

- [ ] **Prize Crews as Turncoats** (touches held: army cap): Your Marine Pool boards a crippled enemy hull and turns it against its own fleet for 60 to 90 seconds.
  - Numbers: Hulls below 15% HP in orbit or low air are boarded. Each captured hull costs Marine Pool men. The pool regenerates at 0.5/s per Station, banked to 60 per Station. Wounded hulls with no Boarder Screen escort self-destruct in 4 s (Scuttle Charge). Gate: a new SPACE node, `boarding`, after Orbital Command, with Robotics as a prerequisite. Size M as filed. TM1 as filed.
  - Inspector: FIX, honourable mention, the boldest idea. Fixes applied: the turncoat is timed, not permanent. Captured hulls cost Marine Pool men and are no longer free. The "off the army cap, no lift cost" wording is struck, since it would free the army cap, which is held. Note: the Inspector called TM1 optimistic. There is no enemy-to-friendly flip for 25+ kinds today, so that work is the real cost.

- [ ] **Orbital Tender**: A cheap support ship trails the fleet, gives nearby satellites a fire-rate bonus and refuels them, so a dry satellite stops firing instead of dying.
  - Numbers: 180 IC, 1 rocket part, lift 2, 90 HP. One Tender per roughly 20 hulls. 500 px aura, +25% fire rate for supplied hulls. Stations refuel hulls in range for free. Enemy answer: the Hunter Frigate at Fear 2 targets tenders first. Gate: Space Age plus Automation. Size M. TM1.
  - Inspector: FIX, merged A5 and O2. Fixes applied: one Tender, a pure bonus. "Regains ordnance" dropped, since space hulls carry no ammo. The fuel state on space hulls is new state, and it is the one real build cost. The Hunter Frigate needs a new Fear axis.

- [ ] **Shared Debris Grid**: Destroyed satellites and hulls leave debris in orbit that hurts enemy hulls first, and Sweepers or Tenders clear it.
  - Numbers: 40 px cells, 150 cells. Each satellite kill adds 1 density point, an Annihilator kill adds 8. Density decays 1% per second. Cells deal 0.15% max HP/s per point, capped at 6 points. Sweepers cost 180 IC, one per 600 px, and clear 4 points per minute each. Enemy answer: Debris Hulks (Fear 1) seed fields over your Space Centers, and Salvage Sweepers clear their own. Gate: Orbital Ops, with Sweepers unlocked by Kinetic Weapons. Size M. TM1.
  - Inspector: FIX, merged A2, the F2 cloud and the O3 flak answer. Fixes applied: enemy hulls take the damage first, and your own satellites take half. One grid replaces three debris systems.

- [ ] **Launch Cadence**: A standing toggle on the Space Center reuses boosters, refunds most of the rocket part and shows the landing, and each late-tier section adds launch rate.
  - Numbers: The toggle refunds most of one rocket part per launch. The 8 s pad turnaround is production time, not a cap. The late tier is a flat lift-rate step per section, not a megaproject. `orbCap()` stays as it is. Enemy answer: Pad Scourge raids dive on launching rockets, and the Loop Breaker (Fear 2) fires at the late tier. Gate: Space Age plus Kinetic Weapons. Size M. TM1.
  - Inspector: FIX, merged A1 and A4. Fixes applied: leave `orbCap()` alone. The booster pool and its 4% loss roll dropped as bookkeeping. The Spinning Ring hook dropped, since that item is held. The late tier is a flat step, so no megaproject is touched.

- [ ] **Orbital Ground Track**: Bombarders drift along a visible orbit, passing over your cities on a schedule you can plan around.
  - Numbers: Speed 40 px/s, +25% per band above Fear 2. Snipe and pod timers run only within 1,400 px of a city. Bombarder count stays as it is. Enemy answer: the track is the fleet's baseline reply, with a second track at another altitude under Fear 3+. Gate: none to build. Counters sit on Orbital Command and the Space Age railguns. Size M. TM1.
  - Inspector: FIX. The count formula is removed, since it scaled bombarders with your spend and bypassed the Fear band cap. Escorts follow the hull, because grid bodies spawn around it.

- [ ] **Orbital Shipyard Ring**: Ring segments grow from the Space Station as upgrade tiers, and each one makes every space hull fire faster and heal.
  - Numbers: 600 IC and 3 rocket parts per segment, 30 s build. +1% fire rate per segment, uncapped, which is intended stacking. Heals 4% max HP/s within 400 px. Enemy answer: the Ring Cutter corvette, which needs the orbit Fear axis (not yet in the game). Gate: Orbital Command, then Space Age. Size M. TM1.
  - Inspector: FIX. A duplicate of the Space Station, so the segments become Station upgrade tiers on the existing aura field, with no neighbour graph. The orbit Fear axis must be added first.

- [ ] **Anti-Satellite Silos**: Your missile silos get an AUTO option that aims at enemy satellites in orbit.
  - Numbers: Uses the existing Heavy Guided Missile (35 IC) in silos, with no new warhead. AUTO target mode gets an ORBIT option. Enemy answer: Decoy Sats (1 HP) soak shots, Shielded Grid Hulls need two, and a Sat Screen mission type. Gate: Kinetic Weapons plus Point Defense. Size S as fixed (filed as M). Check missile reach to `MESO_TOP+40..120` before building.
  - Inspector: FIX. Partly false: strikes already snap to airborne targets. The KKV warhead dropped as a duplicate at 70 IC. Rods and the Orbital Gun already reach the grid.

- [ ] **Lance Barrage**: Every 70 s, the fleet's bombarders and flagship pick the densest 800 px of your value and fire a salvo of lances onto it after a six-second warning.
  - Numbers: The interval drops 8 s per Fear band. Three lances per bombarder, nine for the flagship, each 150 x t damage in a 90 px burst. The lance count is fixed. Enemy answer: the salvo itself. Shield domes and Aegis of Earth absorb lances. Gate: counters are Deflector Shields and Aegis of Earth. Size M. TM1.
  - Inspector: FIX. The response is automatic, with domes and sirens. The lance count is fixed, so a bigger army dilutes the salvo. Open: 150 x t per lance still one-shots most unbuffed units at high t, which is the power creep the tenet forbids. The damage needs pricing before build.

## Cut

- Lagrange Citadels (O5): cut. TM2, duplicates the Anchorage, its "-10% Fear growth" claim is false (no orbit axis), and its half-cost respawn is free reinforcement.

## Held-item check

Checked against the President's held list. Flagged: Hull Descent (Thermosphere) and Prize Crews as Turncoats (army cap). No other held item is touched. The Launch Cadence late tier is a flat step, not a megaproject, so no other megaproject is touched.
