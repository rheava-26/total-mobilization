# Enemy register (seat 12)

The enemy seat covers every hostile kind, the bosses, the Walls, Fear and its investments, the intents, the skyfall, the drop forecast and the Alarm Panel. The Keeper audited about 85 items. The Keeper proposed 15 changes other than KEEP. The Adversary prosecuted one more KEEP (the low-weight hulls), so this register has 16 change entries, plus one housekeeping bundle and six missed items. The three changes that matter most: first, make the fleet's answers stronger in toughness and reach, never in hull count or tax, which both papers now agree on for the Ifrigate and the Flak Belt; second, put the fleet's reading on the Alarm Panel and merge the old adaptation reads into Fear, so there is one voice; third, make the words match the code for glass, decap, custom scenarios and the first forecast. The Adversary rejects the Siege Station return and the annihilator-in-the-pool as written.

## Register

- [ ] **Flak Belt: UPGRADE** (touches held: the Quiet Air, Burn the Thermosphere)
  - Fear adds flak pods as air pressure grows, so a big air force meets a wider kill band.
  - Keeper change: pod count becomes `6 * ceil(ax.norm.air)`, up to 24, each pod 40 HP (7641).
  - **CONTESTED.** Adversary: at 6 pods each burst (34+6t) already kills small aircraft in a 350 px column (7645, 7681). 24 pods widen the kill band from about 800 px to about 2,100 px and make a big air army worthless. Alternative: keep 6 pods and scale pod HP and hold altitude with `ax.norm.air`.

- [ ] **Orbital Siege Station: UPGRADE**
  - The station returns after each kill, stronger, with a heavier tax on your economy.
  - Keeper change: each return +30% HP and one more stability cap penalty (-8, then -12, up to -20), with income at x0.85, x0.75, x0.65. Reward doubles each time.
  - **CONTESTED.** Adversary: this is a cap and a tax on the player, which tenet #1 forbids. A player with no space reach has no answer. Doubling the reward makes a farm loop. Band 4 is also first in line at invTime 20 for a prep boomer (7566). Alternative: keep the debuff at x0.85 and -8. Make any second station tougher (HP, shield, PD budget, escort), not costlier. Name the answer in the banner.

- [ ] **Fleet adaptation reads (scanEnemyIntel, counterBias): MERGE into Fear**
  - The six fleet reads that shift the air and ground mix move onto the Fear panel as one system.
  - Keeper change: keep the six reads, show them as the weights Fear uses, and let each dominant element name its small answer.
  - **CONTESTED.** Adversary: the reads fire at any army size, while Fear needs a band first (7227). Folding them into Fear nerfs the enemy against small players. Re-label as UPGRADE: show the reads on the panel and keep the timing. The dead fields are a clean CUT. The reads already raise their own banners (7276-7283) and the manual explains them (816).

- [ ] **Alarm Panel: UPGRADE**
  - The panel shows the fleet's reading, names the next answer's axis, and counts in real seconds.
  - Keeper change: add a THE FLEET READS block (up to 3 rows: top damage family and share, biggest aura cluster, air count). Name the next answer's axis. Convert "Next answer in N s" (7803) to real seconds. Open the panel in prep too.
  - **CONTESTED IN PART.** Adversary accepts the number in prep and the unit fix. But in prep the family row is empty, because dmgByFam is zero until combat and fearAxes needs tot > 400 (7552). Show family and share, never the exact threshold, or the plan becomes a number to game. Better: a named answer and a countdown the moment the fleet picks it.

- [ ] **Glass intent (ORBITAL ANNIHILATION): REWORK**
  - The glass intent stops landing ground troops, so it matches its "no landing" text.
  - Keeper change: `phase3Skyfall` returns after the interceptor screen when `it.glass`, dropping the 3 landing zones and 3 Shield Generators. Add orbital cadence x1.5 and a second annihilator. Set glass `fleetMax` to 0.
  - **FALSE CLAIM** on the second annihilator. Glass already schedules annihilators at t 3 and t 30, and a bombarder at t 18 (6585). There is nothing to add.
  - **CONTESTED** on the cadence buff. Adversary agrees on dropping the landings and shield generators and keeping the interceptor screen (it is air, and the tip says "no landing", not "no fleet"). It rejects the x1.5 cadence until glass wins are measured. Check `withdrawThreshold` (7480) and the `fleetMax || 1e9` clamp (7496) before setting fleetMax to 0.

- [ ] **Orbital Flagship "Fleet Flagship Sovereign": REWORK timing**
  - The flagship arrives when your fleet pool is low or at invTime 150, with its own warning.
  - Keeper change: hold the flagship until the pool is at 60% of fleetMax or invTime 150. Give it a banner and an 8 game-second forecast mark on the ground and minimap.
  - **CONTESTED.** Adversary: moving the climax to about invTime 110-150 softens the mid-game, which is a nerf labelled as timing. The pool drains on spawn, not on death, so the flagship follows the wave clock, not the player's play. The kill takes 25% of fleetMax (8830), so a late flagship can end the invasion. Alternative: keep arrival at about invTime 57 (32 + 25, 6872), add the 8 game-second tell, and a banner at about invTime 49.

- [ ] **Earthbreaker: REWORK**
  - Each quake gets a warning ring, and its stability loss goes through one shared function.
  - Keeper change: add a 1.5 game-second telegraph ring before each quake (10901-10902). Route the stability loss through a shared function. Scale quake damage to buried buildings by tier.
  - **FALSE CLAIM** that the earthbreaker is the only unit that writes `G.stab` directly. Dive impacts also write it: bombpod and shockwave pods -2.5, drones -1.2, even with no friendly near (10971). Whistler dives -1.5 (10913). City damage bleeds it (5847, 8182, 9598) and a dead city costs -12 (8373). There are 11 raw writes, and no shared loss function exists on this branch. Stability Armour means rewriting 11 sites, not re-routing one.
  - **CONTESTED** on tier scaling. Buried buildings already take `max(55, 50% max HP)` per quake (10904), so two quakes kill anything buried. More scaling buffs a unit that already guts the abyssal layer. The telegraph is fine.

- [ ] **Fear army term: REWORK** (touches held: drone pilots)
  - A drone swarm counts for its live bodies, so Fear sees the army the player builds.
  - Keeper change: value a swarm as `d.ic * swarmBodies(u) / d.n` in `fearArmyValue` (7522). A 48-body swarm then counts about 3,680 IC, not 230.
  - **CONCUR** on the swarm fix, with a re-baseline. Adversary: check `BASE_A` 1500 (7517) against a 9,000-body army before shipping, or every drone player hits the cap of 1.5 within a minute.
  - **FALSE CLAIM** that the air axis is capped at 6 per swarm, as a blind spot. `fearAxes` already counts bodies: `air += min(6, swarmBodies/8)` (7548). With `nMax 48` the cap never binds. Only the army term is blind.

- [ ] **Fear scheduler: REWORK** (touches held: the Fleet Will Return)
  - Fear grants come faster as Fear rises, and the family read forgets old damage.
  - Keeper change: `GAP = 90 / (1 + 0.5*(F-1))`, so 90 at F 1, 60 at F 3, 45 at F 4. Keep a 60 game-second rolling ring of family damage and read that, not the whole-match `dmgByFam` (5815, 7551).
  - **CONCUR** on the rolling window and the faster pace. Adversary adds: owed bands are granted once per upward crossing (7536), so a faster gap only delivers the same four bands sooner. Sell it as pacing, not as the fix for "no tail".

- [ ] **Drop forecast: UPGRADE**
  - The forecast shows real seconds, reaches the skyfall, and gives the first landing a fair lead.
  - Keeper change: convert forecast timers to real seconds (11388 label, 7006 text). Let `LEAD_PER` extend the skyfall corridor warning (`G._skyfallDelayT = 8`, 7432), capped at 40. Set the first `G.waveT = max(6, dfLead())` (7455).
  - **CONCUR** in full. Adversary confirms the 10+6x4 = 34 lead overruns the 32 wave gap (8339), the first wave gets 6 game-seconds (7455), and the game-unit seconds are wrong on the screen (12576).

- [ ] **Decap intent (DECAPITATION STRIKE): REWORK**
  - The three ground landings sit around the capital, so the word matches the map.
  - Keeper change: when `it.capital`, centre the three zones on the capital at +-340 px in `phase3Skyfall` (7437-7439).
  - **CONCUR.** Adversary confirms `pickLeastDamagedZones(3, 600)` ignores the capital.

- [ ] **Custom scenario: REWORK**
  - A custom scenario gets the wall of five and the flagship only when the player asks for them.
  - Keeper change: test `it.bombard > 0 || it.orbital > 0` for the wall, and `it.fleetMul >= 1` for the flagship (7429, 6872).
  - **CONTESTED** on the flagship. Adversary: the fleet slider defaults to 1.0 (line 750), so keying the flagship on fleetMul gives every default custom game a 9,000 HP, 3,000 shield flagship. Alternative: add a "Fleet flagship" toggle. The wall of five on bombard or orbital is fine.

- [ ] **Orbital Annihilator (boss): UPGRADE**
  - The annihilator joins the boss pool after invTime 150, so General players meet the anti-orbital boss.
  - Keeper change: add it to the `doWave` pool after invTime 150 at weight 0.5, and use it as the answer to a space-reach read in place of holding space bosses back (7269, 8332).
  - **CONTESTED. REJECT as written.** Adversary: at weight 0.5 it is about 12.5% of boss picks, so roughly one landing in four after invTime 150 brings one. The `bMul` guard (7041) exists so the space tier does not show before the player has an anti-orbital answer. A ground-only or air-only army has no answer to a boss at `SPACE_Y()*.5`. It also contradicts the Keeper's own spaceReach read in section J. Alternative: gate the pick on `G.enemyIntel.norm.spaceReach >= .8` (7254), and update manual line 816.

- [ ] **Interceptor Frigate: UPGRADE**
  - The frigates run out of point-defense shots, so a mass of missile launches can get through.
  - Keeper change: give `ifrigate` a pdBudget of 4 per 3 game-seconds, like the Bastion pattern (10676).
  - **CONCUR**, with one simpler fix. Adversary: add one line to the `PD_SAT` table (10645), `ifrigate: { rate: 1.3, max: 4 }`. Do it before v4.18 free strikes land. The tip at 7691 understates the rate: 2-3 frigates fire 4 to 6 per second, not about 2.

- [ ] **Harvester: MERGE into breacher, then CUT**
  - The harvester is removed. Its air-pick share goes to the Breacher.
  - Keeper change: remove every reference (weight 6974, comment 6964, `reinforceBoss` branch 7153, `breachTarget` test 7613, dev button 13207, art 3347, label at 12854). Replace the silent last `else` in `spawnEnemy` (7130) with a loud `console.warn` and a drone fallback.
  - **FALSE CLAIM** that it is unreachable. Weight 1 of 111 per air pick after invTime 70 (6974). A late wave has about 40 air picks (7030), so roughly 0.4 harvesters per wave, about 5 per long match. It is rare, not unreachable.
  - **CONTESTED** on the plan. Adversary: nothing carries over in a merge. Replace the air-pick weight with a Breacher share, so the cut is not a nerf. The Keeper also missed the arrival banner at 10768 (`'AUTODRONE HARVESTER'`) and the producer comment at 10817.

- [ ] **Low-weight hulls: frigate, jammer, whistler: KEEP (prosecuted)**
  - These three stay as they are, though each appears in under 3% of air or ground picks.
  - Keeper position: KEEP. Each teaches a counter lesson (guns and lasers answer jammers, navy reads bring whistlers).
  - **CONTESTED.** Adversary: a lesson that appears in 2.7% of picks is not a lesson. Either give `counterBias` real teeth (the robotic read doubles jammers, and 3 x 2 is still about 5%), or accept these as flavour. The Keeper should have asked the President.

## Housekeeping

- [ ] **Housekeeping bundle: dead code, dead fields and false text (approve all)**
  - Dead field: `G.skyfallN` and `G.skyfallT` timer (8293, 8325). `G.skyfallT` is set to -1 and the check needs >= 0, so the timed drop never fires.
  - Dead field: `G.enemyIntel.fx` (7264), written and never read.
  - Dead field: `counterBias.delaySpaceSupers` (6983, 6990), never read.
  - Dead field: `wallMul: 4` on the rampbreaker def (7128). The real multiplier is `LN.WALL_MUL` (7597).
  - False text: "Fear never adds hostiles" in the chip tip (871) and panel foot (7780). Say Fear never adds to the landing waves.
  - False text: the aura bombing grant says "4 minutes". It is 240 game-seconds, about 9 real minutes at 1x. Show the real time.
  - False text: the extinction tip (6599) is all caps and says "This is a mistake". Rewrite in normal case.
  - False text: `doSkyfall` says "THE WHOLE SKY IS DROPPING" when n is 0 (6670). Show nothing when n is 0.
  - False text: the carrier banner says "20 satellites" (6890). The grid is 10 railgun and 10 laser satellites (10860).
  - Unit label: the after-action Fear commitments say "Ns in" in game-seconds (12839-12842). Convert to real seconds.
  - Duplicate text: intent wording lives in `INTENT.tip` (6576-6599), `DIFF_DESC` (13136) and the scenario summary (14306-14314). Keep one source.
  - Naming only: the spawn gates (210, 222, 234, 270, 280, 300, 500, 600, 700, 900) become named constants per tier. No value changes.
  - Comments: old version-history fragments in `spawnEnemy` (7060-7110) are removed.

## Missed items

- [ ] **Scaling spine:** `t = G.diff * (1 + invTime/70)` (spawnEnemy, 7055) is linear and unbounded. Audit whether linear is right, and how it meets the flank snowball cap (`ESC.SNOWBALL_MAX_MULT` 2.5).
- [ ] **No intent gate on Fear:** `fearSchedule` and `tickFear` never check `G.intent` or the baby-fleet tutorial. Decide whether recon draws Fear, since a recon probe player can still draw a Siege Station.
- [ ] **Walls read only the top damage family:** `norm['fam:' + topF]` is set for one family, at 45% share or more (7552). A split army gets no Wall. Write this as a stated rule and show it on the panel.
- [ ] **Dive impacts write stability directly:** bombpod and shockwave -2.5, drone -1.2 (10971), whistler -1.5 (10913). Stability Armour must reach them. Stability Armour is in flight for v4.18, not held.
- [ ] **Cinematic beats not audited:** `fearOnKill` and `firstSight('wall:...')` (7589-7591) are real player-facing theatre. Keep them and list them.
- [ ] **Manual text:** the in-game manual (line 816 region) describes the `counterBias` reads and the hold-off behaviour. Any change to those needs a manual edit.
