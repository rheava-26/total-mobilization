# Drill Hall: the training pipeline

*Seat: `drill-hall`. Filed for the Training Congress, 2026-12-01.*

The President wants a crew behind every gun, and I agree, but only if the crew is invisible. Nobody should ever stand in a queue of recruits. The game already has a one-button loop (click a factory, a unit appears), and the President loves it. So my pipeline is a pipe you fill by building, not a task you do. A recruit is a unit of manpower that has been through a school. Schools are buildings. Crews flow into units on their own. The only thing the player ever picks is one standing doctrine.

## What exists today (verified in `title.html`)

- The cap is `armyCap()` at line 4589: `12 + floor(G.mp/25) + capb + building econ.cap`, times `ARMY_WEIGHT_MULT = 6` (line 4573). `queueUnit` (5408) refuses with "ARMY CAP REACHED" at line 5414 when `combatWeight() + queuedWeight() + grp*defWeight(d) > armyCap()`.
- Manpower is a stock: `G.mp = Math.min(900, ...)` at lines 8428 and 8588. `queueUnit` spends it at once (`mpEach = round(d.mp * 1.7 ...)`, line 5420). Data Centers zero it for drones via `droneNoMp` (line 5420 and `datacenter`, line 4115).
- A queue entry is `{key, t, total}` and `spawnUnit` runs when `q.t <= 0` (line 8590). There is no crew object. A unit is a def plus a position.
- Veterancy is already faked with buildings. The War Academy (line 4137) is a +15% damage aura in a 300 radius. The Veterans' Hall (line 4140) sells a fixed "Veteran Guard" unit (line 3945). Barracks (4053) is only a garrison spawner.
- Cloning is a cost discount: `clone` costs 2 MP (line 3947), and the Cloning Facility (4110) adds `costClone`, `mpAll`, `cloneFast` and `capb: 8`.
- Upkeep already comes off income only: `icR -= upkeep` and then a floor at `IC_FLOOR` (line 8423). The bank is never touched. That is the exact rail I want to ride.

## The design: Crews

**Core idea.** Manpower stops being a spend-it-now price tag and becomes a flow. Unit defs gain `crew: N` (people aboard). A unit is built when a factory finishes it AND a trained crew is waiting in the pool. Crews come from schools. The army cap is deleted; the throttle is the crew pool plus upkeep.

### 1. Recruits and the Muster (S)
- **Player sees:** the manpower number on the HUD splits into `RECRUITS` (raw) and `CREWS` (trained, waiting). Same bar, two colours.
- **Numbers:** manpower income is unchanged (4/s base). Recruits stay capped at 900 (the Desperation doubling still applies). Raw recruits cost nothing to hold.
- **Enemy's answer:** every raid on a city drains recruits (cities make manpower, lines 8588 area). Bombing your cities starves the pipe.
- **Hooks:** `G.mp` at 8428/8588; add `G.crews` beside it.
- **Perf:** one number. Zero.
- **Size:** S.

### 2. Schools (M)
- **Player sees:** three buildings, one click each, no menus. The Barracks gets a second job: it also trains. The War Academy becomes the advanced school. A new Pilot School (air) and Naval Academy (sea) are the same building with a different `trains` tag.
- **Numbers (starting):** each school converts recruits into crews at a rate per second. Barracks 1.0 crews/s per building, Academy 1.5/s, Pilot School 0.8/s, Naval Academy 0.8/s. Each crew eats 1 recruit and 3 IC of tuition, paid as it trains. Training is continuous and automatic; a school with no recruits idles. Build ten, train ten times faster. That is "scale with volume."
- **Enemy's answer:** schools are soft, visible targets. The fleet already scores buildings for bombing (`busterScoreBase`, line 9795); add schools at 90. Lose the Academy and your Elite pipeline stops until rebuilt.
- **Hooks:** Barracks def line 4053 (add `trains:'ground'`, `rate`); new tick next to the queue loop at 8590; the school pulls from `G.mp` and pushes `G.crews[domain]`.
- **Perf:** O(schools) per tick. Trivial.
- **Size:** M.

### 3. Crews fill units (M)
- **Player sees:** nothing new to do. Queueing a tank still takes one click. The queue entry waits on the progress bar if the pool is empty ("WAITING FOR CREWS" in place of the cap toast).
- **Numbers:** `crew` by def: infantry squad 3, tank 3, heavy 4, jet 1, bomber 2, destroyer 12, capital hull 40 to 120. A swarm body costs 0 crew (see Drones, owned by `drone-wing`). The 900 recruit cap and 4/s income mean a capital hull is an event: it eats a real slice of the pool, which gives capitals their weight without an army cap.
- **Enemy's answer:** killing a unit kills its crew. The loss rate is the real tax on a fed army. The fleet's kill rate must outpace the school rate for the siege to bite, which is how difficulty scales without a cap.
- **Hooks:** `queueUnit` line 5414 swaps the cap check for a crew check; `defWeight` (4587) is reused as the crew-cost default so the 300 existing defs need no new data.
- **Perf:** one integer subtraction per queue entry. Zero.
- **Size:** M.

### 4. Proficiency (M)
- **Player sees:** a small pip on the unit (none, one, two, star) and a number in the unit panel. Nothing to click.
- **Numbers:** Green (fresh crew) x1.0 fire rate and accuracy, Regular x1.10, Veteran x1.22, Elite x1.38 on fire rate; accuracy tightens in the same ratio. A crew levels at 1 / 3 / 8 enemy kills, or by time under fire. A school stamps the grade a unit starts at: Barracks Green, Academy Regular, a built Elite Academy Veteran. A crew dies with its unit; it does not return to the pool. Veterancy is earned by living.
- **Enemy's answer:** counter-battery and bombardment hit your best crews first. Elites sit in forward positions and are the first thing artillery chews. The fleet's `counterBias` (lines 7144, 7153) already re-tasks against your heaviest element; give it a "target veterans" weight.
- **Hooks:** the existing `auraAt(x,'rof')` multiplier at line 10722 is the one place fire rate is applied. Multiply there by `u.prof`. War Academy's `aura: { dmg: 1.15 }` (line 4137) is retired in favour of school grade.
- **Perf:** one extra float multiply on a hot line already doing aura lookups. Under 1% of frame.
- **Size:** M.

### 5. Standing doctrine, one per arm (S)
- **Player sees:** one toggle per arm in a Doctrine panel: FAST (crews in half the time, start Green) or SLOW (double the time, start Veteran). Default FAST. That is the only choice.
- **Numbers:** FAST x2.0 school rate, Green. SLOW x0.5 rate, Veteran. A slow crew costs the same recruits; the price is time.
- **Enemy's answer:** none directly. The choice is a bet on the first minutes. The fleet lands in waves that scale with `t = G.diff * (1 + G.invTime/70)`, so a slow-and-elite doctrine is punished if you picked it too late.
- **Hooks:** a new `G.doctrine = {ground, air, naval}` read by the school tick.
- **Perf:** none.
- **Size:** S.

### 6. Upkeep, not a cap (S)
- **Player sees:** the existing income readout shows `CREW UPKEEP -x/s`. Nothing else changes. The "ARMY CAP" HUD cell (line 14079) becomes "CREWS FIELDED".
- **Numbers:** 0.04 IC/s per crew-point fielded, higher for Veterans (x1.5) and Elite (x2.5), taken from income by the same code as `garrUpkeep` (8423). Mass of Green infantry is cheap; an Elite capital navy is a real drain.
- **Enemy's answer:** economy raids. Bomb your power plants and the upkeep still has to be paid, so the floor at `IC_FLOOR` stops you collapsing but leaves you unable to build.
- **Hooks:** the `upkeep` accumulator immediately above line 8423.
- **Perf:** one running sum updated on spawn and death, not a per-tick scan.
- **Size:** S.

## Cloning, the way it fits (shared with `gene-vaults`)
Clone Vats do not skip training; they are a school with no recruit cost. A Cloning Facility (4110) is a `trains` building that turns IC straight into Regular crews at 3 IC each and no manpower. This keeps cloning "useful" exactly as the President said: you swap the recruit bottleneck for an IC bottleneck. Clones are a little worse in the field only where `gene-vaults` says so.

## Performance: what the cap really does
The cap today is a quiet frame-time guard. The weights are deliberate: drone bodies at 0.35, a swarm scaling with `swarmBodies(u)` (line 4588), `ARMY_WEIGHT_MULT = 6` "tuned so pure drone-spam walls out around ~1,500-2,000" (line 4573 comment). The changelog says a 5,000-unit battle runs "roughly real-time" and that going further "would mean grouping identical units into battalions" (lines 547-548). The squad bodies are a rendered multiplier (line 4737 comment). If the cap vanishes with no replacement, a rich player can build 20,000 bodies and the game stops being playable.

My answer is that crews are the new throttle, and the crew pool is a hard natural ceiling: 900 recruits at 4/s means a few hundred crewed hulls in steady state. Drones skip crews (that is the point of the Data Center), so swarm bodies need their own rule: `drone-wing` owns it, and `quartermaster` owns the final budget. I will say one thing: a hidden perf ceiling must not silently reappear. If a perf governor is needed, it should sit on rendering (cull, batch, LOD) first and never refuse a purchase.

## The three hardest problems

**1. A crew pool that feels like a cap.** If recruits run dry, the player will see "WAITING FOR CREWS" and feel the old cap with a new name. That breaks the tenet. Solution: crews never block a purchase; they gate completion, and the school rate scales with buildings the player can always add. The waiting queue is visible and shortens with every school. Money converts to throughput: build ten more Barracks and the wait vanishes. There is no ceiling on how many schools you can build.

**2. Proficiency as hidden micro.** Veteran pips invite "protect my veterans" play, which breaks the One-Button Law. Solution: veterancy is a passive buff only, never a command. No unit is ever worth saving by hand, because the pool refills grades automatically from the school stamp. The enemy hunting vets is the cost, and it is handled by the fleet AI, not the player.

**3. Converting 300 existing defs and a balanced economy at once.** Every def has an `mp` field today (for example `clone` mp 2, line 3947) and balance was tuned across 30+ passes. Solution: derive `crew` from `defWeight()` (line 4587) and `mp` already on each def, so day one equals today's economy; then tune per unit. Ship Recruits, Schools, and crew-gated production first with proficiency off. Turn proficiency on in the second pass.

## Hot take
The training system should be a flow, not a stock: schools turn recruits into crews at a rate you raise by building more schools, and that rate (not a cap) is the throttle. Proficiency is a passive stamp from the school plus a level-up from living, with one doctrine switch per arm as the whole interface. If any part of it ever needs a click after the first, we got it wrong.
