# The Enemy: Keeper's paper (seat 12)

*Keeper of the `enemy` seat, Retrograde Parliament. All line numbers are in `/home/user/total-mobilization/title.html` (14,804 lines) and were read in this audit.*

## Opening

The enemy exists to make the President's power fantasy mean something. It has to arrive as a scale the player can see coming, fall from orbit where it can be shot, and then be buried by volume. It is in good shape at the top and loose at the bottom. The scripted opening (screening, suppression, the wall of five, the skyfall, the flagship) is strong theatre. Fear and its investments are the right idea, but they are timid and mostly invisible. Underneath sit three layers of old adaptation logic that overlap each other, a few kinds nobody will ever see, and several places where the words on screen say one thing and the code does another. I recommend very little cutting. I recommend a lot of making the fleet's answers *scale with the thing they answer*, and of telling the player what the fleet is reading.

**Time units, because they matter below.** The sim step is `updateGame(SIM_STEP * 0.45 * G.speed)` (12576). One real second at 1x is 0.45 game-units. The HUD divides by `0.45 * G.speed` to show "seconds" (13527, 7006, 11388). Every constant in this domain (FEAR.GAP 90, FEAR.WIN 60, DF.LEAD 10, SB.LEAD_PER 6, aura bombing 240) is in game-units. At 1x, 90 game-units is about 200 real seconds.

---

## The audit

### A. Line units (the 17 hulls a wave draws from)

**drone** (`spawnEnemy` 7060). 16 HP times `t`, armor 1, tracer, dives, holds the troposphere. Weight 5 of ~111 in `waveAirBaseWeights` (6968); also what the ECM Hijacker turns your drones into. **KEEP.** It is the cheap fodder the President's volume fantasy needs, and it is the target the hijacker mechanic leans on.

**bombpod** (7061). 10+4t HP, fast plunge (vy 200), bursts for 95 on a friendly near the ground. Spawned by the bombardment timer (`G.bombard`, 8309) and by every Bombarder every 22 game-s (`BOMBARDER_POD_CD` 10630). **KEEP.** It is the thing that gives AA a job.

**decoy** (7062). 6t HP, dmg 0, falls slower to draw fire. Four spawn in phase 1 (7199). Its hits feed `G.decoyHitX`, which biases `busterTarget` +30 (9508). **KEEP.** It is a good piece of "the fleet scouts you" and it is cheap.

**empburst** (7063). 90t HP, falls to STRATO_Y and detonates `detonateEmpBurst` (7355). Radius 700, scaled by how high it dies (`.35` floor). Opens the invasion in phase 1 (7197). Count: 1 on recon/decap/diff<=.7, 2 invasion, 3 glass/extinction. **KEEP.** The altitude-scaled blackout is a real "shoot it high" lesson. The Psionic Relay and Data Center resist it (`empMul` 7378).

**shockwave** (7064). 12t HP bombpod variant. Six times diff of them in phase 2 (7406). On burst it shoves air units within 220 px and does 24 damage (`shockwaveBurst` 7407). **KEEP, low priority.** It only exists in a 14-game-second window, but it is the only enemy that specifically bullies aircraft in the opening. Note the "air was overpowered" complaint is partly answered here.

**interceptor** (7065). 22t HP, spd 306, rocket. Weight 20. Also 24 times diff of them parked at STRATO_Y by `phase3Skyfall` (7455), and the hive's and flagship's escort. **KEEP.** The missile fighter is the clean "air duel" unit.

**bomber** (7066). 52t HP, armor 5, holds `STRATO_Y()-30`, bomb weapon. Weight 12. **KEEP.** The classic "needs a ceiling answer" target.

**gunship** (7067). 30t HP, low-altitude tracer. Weight 12 (x2.5 against an infantry-heavy read, `counterBias` 6988). **KEEP.**

**strikewing** (7068). 26t HP, shield 34t, rail, spd 275. Weight 18 after invTime 30 (6970). Counter to laser-heavy grids (x3, 6985). **KEEP.** It is one of the few places the matrix (shield: lasers x1.5, missiles overload) has a living enemy example.

**raider** (7074). 26t HP, spd 340, twin rail. Weight 30, the backbone of air waves (6969). **KEEP.** It overlaps in role with `escortfighter` and `strikewing` (three rail dogfighters at the same altitude band). I do not merge them; the shield and the PD routine are different jobs. But see "Dead weight" for the art/label duplication.

**frigate** (7069). 70t HP, armor 6, slow, rocket, holds `MESO_Y()-12`. Weight 2. Is the space "picket": `tickFleetStance` keeps `2+round(diff)` pickets alive (7502-7508) and the flagship brings six. **KEEP.** The wave-weight use is almost invisible, but the picket use is real.

**whistler** (7070). 30t HP, 6 antimatter rounds, then dives for `dmg*3` plus 80 px splash and -1.5 stability (10908-10915). Weight 3 after invTime 45; x2.5 against a navy read. **KEEP.** The finite-magazine suicide harasser is a good, readable enemy. Its stability hit will need to route through Stability Armour when v4.18 lands (see Missed chains).

**gtank** (7071) and **gmech** (7072). 70t and 100t HP, armor 6 and 8, ground, amphibious, crawl on the Line. 0.45 and 0.30 of ground rolls (6950). **KEEP.** They are the Line's attackers; Curtain Walls halt them (`curtainClamp` 7604).

**shieldgen** (7073). 220t HP, anchored, projects the beachhead dome (`spawnShieldDome` 7046, dome HP `(520+5*invTime)*diff`). Dies and the dome collapses. **KEEP.** "Kill the generator" is a great, one-button-friendly answer. Every landing with ground units gets a Breacher or a Shield Generator (7039).

**shieldcarrier** (7075). 260t HP, flying, domes the densest AA cluster. Spawned on any air wave of 8+ air units (7038). **KEEP.**

**pelter** (7076). 55t HP, plasma arc artillery, dmg 76. 0.18 of ground rolls. **KEEP.** It is the enemy's artillery and the answer to a bio-heavy army (x2 pelter weight, 6988).

**earthbreaker** (7077). 620t HP, armor 20, spd 4, dmg 0. Quake every 4-7 game-s: 20 damage to ground units within 280 px, 16 (or max(55, 50% max HP) if buried) to buildings within 320 px, and a flat `G.stab -= 3` (10901-10902). 7% of ground rolls, x2 against a space-reach read. **REWORK.** Why: it is the only enemy that touches stability by writing `G.stab` directly, so v4.18 Stability Armour and the Measures panel will not see it unless it is rerouted. It also has no tell: the quake fires with a screen shake and no windup. *Change:* route the loss through the shared stability-loss function; add a 1.5 game-second ring telegraph before each quake; let quake damage to buried buildings scale with the building's tier (the abyssal layer is meant to survive everything but this unit, per the v4.16 changelog). Enemy answer is built in: it is the unit that exists *because* you dug in.

**jammer** (7078). 44t HP, no weapon, `jamR 360` blinds homing missiles. Weight 3 after invTime 40; x2 against a robotic read. **KEEP.** Guns and lasers answer it, which is the correct lesson.

**hijacker** (7091). 40t HP, shield 20t, field `hijackR 820`, steals drone bodies after 6 s. Gated by `playerDroneWeight() >= 12` (6996); 5% (10% at 40+) per air pick, doubled by a robotic read. **KEEP.** It is the best example of an enemy that answers a *named* player strength (drone swarms) without capping the player. It should be reachable through Fear too (see Missed chains).

**bulwark** (7108). 360t HP, armor 20, holds `SPACE_Y()*.92`, plasarc dmg 83 every 5.5 s at the ground. Weight 5 after invTime 85; x2.5 against an AA read. **KEEP.** It is the "AA cannot touch this" answer and gives anti-orbital weapons a job.

**harvester** (the trailing `else` at 7130). 200t HP, anchored, producer, calls one support squad after 28 s (`reinforceBoss` 7153). Weight 1 of ~111 after invTime 70 (6974). **MERGE into `breacher`, then CUT.** *Why:* it is the same job as the Breacher (land, anchor, fabricate ground units) with no field, no dome, no wave tie-in. It has no `EKIND_LABEL` (12854 lists 45 kinds; harvester is missing, so the after-action report prints a raw `harvester`). It is also the **silent fallback**: any misspelled kind passed to `spawnEnemy` becomes a harvester because the last `else` has no condition. *What is lost:* roughly a 1% per-pick air-wave variety. *References to remove (grep'd):* weight line 6974, comment 6964, the `else` at 7130 (replace with a loud `console.warn` and a `drone`), `reinforceBoss` branch 7153, `breachTarget` test 7613, dev button 13207, art `eharvester` 3347, the "(hive, leviathan, bombarder, harvester)" comment 7137.

### B. Boss tier (the autodrone superweapons)

Every landing brings 2 (sometimes 3 from wave 4) bosses: `doWave` calls `spawnSuper(weightedPick(pool), false, 2 + ..., lz)` (7042). Pool is leviathan 1, hive 1, bombarder 1 x `bMul` (0 for the first 60 invTime, 0.5 until 120). Annihilators never appear in waves.

**hive "Skyfortress"** (7093). 1100t HP, armor 14, strato, births squads every 3-5 game-s, 6 interceptors and a shield generator as escort (6715). Calls a wing after 28 s. **KEEP.** The producer boss gives "kill it fast" a clock.

**leviathan "Land Leviathan"** (7094). 1700t HP, armor 22, ground, plasarc, rotary vs air, three air-support calls, an armour column after 28 s. **KEEP.** The Line's boss. On a fleet pull-back, un-fired leviathans in the plan are rewritten to bombarders (7315), which is permanent for the match.

**annihilator "Orbital Annihilator"** (7095). 950t HP, spd 0, `chargeT 6`, glassing column on a city. Scheduled only by `glass` and `extinction` (6584, 6599) and the scenario editor. **KEEP, UPGRADE reach.** *Why:* the only boss that the invasion intent never shows. A player who only plays General never meets the anti-orbital boss. *Change:* add it to `doWave`'s pool after invTime 150 at weight 0.5, and add it as the "answer" for a space-reach read in place of the current behaviour (which holds space bosses back by +40 and lands them clear, 7269 and 8332). Enemy answer for the buff: it is the answer to an anti-orbital gun grid, so the player's rods and rails are the counter.

**bombarder "Autodrone Bombarder"** (7096). 1500t HP, armor 16, anchored in space, orbital barrage every 5-9 game-s, a cluster pod per 22 game-s, four escort fighters. Only the five opening bombarders (`e.wallGrid`) carry the 8+8+mender grid (6775-6786, 10839). **KEEP.** The wall of five is the signature opening.

**carrier "Fleet Flagship Sovereign"** (7107, `tickCarrierArrival` 6870). 9000t HP, armor 30, shield 3000 x min(2,t), 8 fighters, a 10+10 sat grid, flak field, 3-lance ripple, plus 2 bombarders, 6 pickets, 4 shield carriers. Invasion/glass/extinction only. Its death takes 25% of the fleet pool and gives +15 stability. **REWORK timing.** *Why:* `updateInvPhases` sets `G.invPhase` to 4 on the same tick phase 3 opens (the `if (G.invPhase === 3) G.invPhase = 4` line), so `tickCarrierArrival`'s 25 game-second timer starts at invTime 32 and the flagship lands at about invTime 57. That is 17 game-seconds after the skyfall (40) and 11 after the first landing (46). The climax of the fleet arrives before the fight has a shape. *Change:* hold the flagship until the fleet pool has dropped to 60% of `fleetMax` or invTime 150, whichever comes first, and give it its own banner and 8 game-second forecast mark on the ground and minimap like the skyfall corridors. Decap and recon already skip it. *Also:* the scenario editor's custom intent never gets it (see Intents).

**siegestation "Orbital Siege Station"** (7118). 1500t HP, armor 14, `SPACE_Y()*.6`, boss. While alive: IC x0.85 (`fearIcMul` 7581, applied at 8108) and stability cap -8 (`fearCapPen` 7582, applied at 8128). Killing it pays `300 + 0.5*maxHp` IC, +10 stability (it is `boss:true`). **UPGRADE.** See the Fear section: it is the single top-of-ramp answer and it never returns.

### C. Escorts, grid and support

**escortfighter** (7102). 34t HP, rail, dmg 31t, runs its own orbit and PD around its parent (`e.escortOf`). Table at 6715. **KEEP.**

**railsat** (7111), **lasersat** (7112), **mender** (7113). Grid hulls (20t / 15t / 110t HP) that sit at `MESO_TOP()+40..120` after the v4.4 change. **KEEP.** The mender's heal (`healRate 12`, `healR 320`) is the "kill the support first" lesson.

**breacher** (7109). 300t HP, deflector field `fieldR 190`, `fieldHp (360+4*invTime)*diff`, fabricates a ground unit every 5-8 game-s (10909-10912). 60% of waves from wave 2 (7039). **KEEP.** Absorbs the harvester.

### D. Opening-plan weapons (not `spawnEnemy` kinds but the enemy's hand)

**Bunker-buster penetrators** (`spawnBuster` 9531, `busterTarget` 9508). A budget (`it.buster` x diff) in ranging shots then a saturation burst of up to 12. **KEEP.** The 8-game-second lock-on telegraph (8294) is exactly the "tension" the President loves.

**Orbital barrage** (`orbitalBarrage` 9436). A `krod` with `hp 16*diff`, interceptable. **KEEP.**

**Micromissile opening barrage** (`openingMicroBarrage` 6902, ~400*diff/1.4 bomblets across phases 1-2) and **AA micromissile salvo** (`openingAAsalvo` 6797, ~300*diff/1.4 over 30 game-s aimed at your densest air). **KEEP.** The AA salvo is the enemy's direct answer to the "air was overpowered" complaint and it targets where your planes *are*, which is excellent. See Missed chains for how it ignores the Fear axis.

**Allied reinforcements** (`maybeReinforce` 5223, once, max 22 units). **KEEP.** A "you are not alone" beat, sized by how underprepared you are. It rewards no one for being unprepared beyond a token; fine.

### E. The Walls (v4.15 WL, one live at a time each)

All five are `fearSpawn`ed (7557), at `wallSpawnX` (7697) 500-800 px from your strongest column of that type, with `hp` x `t` scaling. The matrix that makes them work is `DMG_MATRIX` (5785): kinetic armor x0.5 (to x3 hot), laser armor x0.6 / mirror x0.35, plasma shield x0.35, explosive shield x0.5.

**basalt** (7124). 2600t HP, armor 20, ground crawler, shells your line. Axis `fam:kinetic`. **KEEP.** Kinetic is the most common family (tracer, rotary, shell, rail, rod, flak all map to it, `KB_FAM` 5792), so this is the one most players will meet. The description matches the matrix.

**prism** (7125). 1800t HP, mirror, strato frigate. Axis `fam:laser`. **KEEP.** Matches the matrix (laser x0.35, plasma x1.8).

**bastion** (7126). 2000t HP, `pdBudget` of 6 rounds per 4 game-s, missiles and rockets only (`pdExpl`, 10672). Axis `fam:explosive`. **KEEP.** 1.5 interceptions per game-second is a speed bump against volume, which is exactly the tenet.

**thornback** (7127). 1500t HP. Flak x3 on every aircraft within 500 px every 1.2 game-s (`fearEnemyTick`, 7666). Axis `air`, min band 2. **KEEP, VERIFY SWARMS.** The pulse calls `dealDamage(u, ..., 'area')` once per *unit*. I read that it goes through `hitSquadMember` for squads in the flakpod branch (7641) but did not trace what a 48-body drone swarm loses per pulse. If it is one body per pulse the Thornback does nothing to the unit type the President loves most. Needs a headless test.

**aurora** (7129). 1800t HP, shield `900t`, `noOverload`, regen +5/s after 5 s quiet (`fearEnemyTick` 7674). Axis `fam:plasma`. **KEEP.** The "Plasma Weapons re-arms the whole conventional line" era upgrade makes plasma share the likeliest second axis, so this one earns its place.

**rampbreaker** (7128, not in `WALL_NAME`). 1100t HP, hunts Curtain Walls at x4 damage per 1.4 s. Triggered when you have 8+ walls (`LN.BREAKER_WALLS`). **KEEP.** Dead field: `wallMul: 4` on the def is never read (grep: only 7128). The real multiplier is `LN.WALL_MUL` (7597).

### F. Fear: the meter

**Industry term** (`fearSample` 7524). `K_I .33 * log2(gross / (24*diff))`, clamped 0-1.5. Reads `G._icGross`, deliberately before the siege multiplier (8108). **KEEP.** Hits the cap at ~23x the baseline.

**Army term.** `K_A .30 * log2(army / (1500*diff))`, clamped 0-1.5. `fearArmyValue` (7522) adds `u.d.ic` once per `G.units` entry. **REWORK.** *Why:* a drone swarm is one `G.units` entry (cdrone `swarm:true, nMax 48`, 4590; `cdrone.ic 230` is the cost of a 3-body batch, 3863). A full swarm of 48 bodies counts as 230 IC, not about 3,680. The army that the President most loves (9,000 units) is exactly the one Fear cannot see. *Change:* value a swarm unit as `d.ic * swarmBodies(u) / d.n`. Because the term is log2 and capped, the Fear impact is at most +0.3 per doubling, which is mild. Enemy answer: Flak Belt and Thornback already exist for air mass.

**Strikes term.** `K_S .25 * log2(1 + launches in the last 60 game-s)`, clamped 0-1. **KEEP, flag.** v4.18 makes strikes free and adds AUTO silos; 15 launches in 60 game-s saturates the term. A strike build will sit at +1.0 permanently. That is fine as a fact but means this term stops carrying information. *Change:* weight each launch by its munition class (a nuke counts 3, a conventional ballistic 1), so the meter keeps discriminating.

**Window.** `FEAR.WIN 60` samples at 1 Hz of game time, a plain average (7530). **KEEP.** No ratchet, tracks the current player.

**Bands** `[1, 2, 3, 3.5]` (7517, `fearBands` 7536). **KEEP.** Crossing a band adds it to `owed`; it is granted later.

**Scheduler** (`fearSchedule` 7560). One grant per `FEAR.GAP 90` game-s, only after invTime 20, picks the highest owed band first, ranks candidates by axis score, caps one per kind per band, skips a kind that is alive. **REWORK.** Three problems, with numbers:
1. **Pace is flat.** At 1x, 90 game-s is about 200 real seconds. A player at F=4.0 gets the same trickle as one at F=1.0. *Change:* `GAP = 90 / (1 + 0.5*(F-1))`, so 90 at F=1, 60 at F=3, 45 at F=4.
2. **Family axis is cumulative, not current.** `fearAxes` reads `G.stats.dmgByFam`, which `dealDamage` adds to for the whole match (5815, 7551). A player who switches from kinetic to plasma at minute 10 keeps getting the Basalt until plasma *overtakes the lifetime total*. *Change:* keep a 60-game-second rolling ring of family damage beside the cumulative one and read that.
3. **No tail.** After band 4 is spent and the Siege Station is killed, `cnt['siegestation:4']` is at its cap of 1 and nothing new ever comes (7560-7570). Fear can sit at 4.0 and the fleet does nothing. *Change:* see the Siege Station UPGRADE below.

### G. Fear: the investments (`registerInvestment`, 7565 onward)

Rule for every entry: it spawns hulls with `fearSpawn` which does **not** draw from `G.fleet` and does **not** check `POP_CEIL` (7557). So the claim "never adds hostiles" is false in plain terms; "never adds to the landing waves" is true. Text to fix is in the chip tip (871), the panel foot (7780) and the v4.15 changelog.

**rampbreaker** (axis `walls`, 8+ Curtain Walls). **KEEP.**
**flakbelt** (axis `air`, need .6). Six pods at 40t HP, burst 34+6t on air units within 230 px (7641). **UPGRADE.** Six pods is a speed bump against any serious air force and it never grows. *Change:* count = `6 * ceil(ax.norm.air)`, up to 24; hold 40t HP. Enemy-side buff scaled to the very axis it answers, so it is specialisation, not creep. The player's answer: standoff missiles, rails, artillery (they already pass over flak).
**cataphract** (axis `skyNavy`). `1 + band` frigates (max 4), 4 salvos of 3 rockets for 90 at ships. **KEEP.** Already scales with band.
**ifrigate** (axis `strikes`). 2 or 3 frigates, `pdSweep(e, 500, 1)` twice per game-second each, no ammo budget (7655). **UPGRADE.** Unlike the Bastion it has no `pdBudget`, so it never saturates. A mass of silo launches (the whole point of AUTO silos) should overwhelm it, per the tenet. *Change:* give it `pdBudget` 4 per 3 game-s like the Bastion pattern (`SATURABLE PD`, 10676). That is a *nerf to an enemy*, but it is the right call: today the answer to "I fire a lot of missiles" is an unbeatable wall, which is the denial the tenet forbids.
**aurabomb** (axis `aura`, need .5 meaning four same-key aura buildings within 1000 px). Grants `auraT = G.time + 240` and `fearAuraBonus` adds up to +52 busterScore (7583, 9491). **KEEP, fix text.** The tip says "for the next 4 minutes"; 240 game-seconds is about 9 real minutes at 1x. It is the correct answer to "stack 33 radars", the design's own intended stacking.
**siegestation** (axis `siege`, band 4 only, cap 1). **UPGRADE.** Today: one station, ever. *Change:* after it dies, the next band-4 owed (needs F still >= 3.5 and 90 game-s) sends it back at +30% HP and +1 more `SIEGE_CAP` stability (-8, then -12, up to -20), with income x0.85, x0.75, x0.65. Reward doubles each time (300+0.5*maxHp). Enemy answer for the debuffs: it sits in the exosphere (`SPACE_Y()*.6`), only space-reach weapons hit it, so the answer is "build the anti-orbital grid". It is a real cost (upkeep-style), not a cap.
**tlander** (axis `navy`, 5 seabed buildings or 3 ships, cap 2). 700t HP floats, seeds a Hunter every 14 game-s, up to 4 each (`sbLanderTick` 7713). **KEEP.** Gives the sea-floor update a pulse.
**thunter** (via lander). 150t HP, crawls the sea bed, bites for 40t every 1.2 game-s, deep-hit only by ships and subs until it surfaces for 1.8 game-s (`sbHunterTick` 7721, `acquireEnemy` 5006). **KEEP.**
**burrower** (axis `buried`, share > 30%, `burrowCount` 1 or 3). 240t HP, 60 dmg x t per second to a buried building (`fearEnemyTick`, 7631). **KEEP.** It is the single best "your specialisation attracts its answer" example, and its gate (30% of income buried) is easy to read.
**basalt / prism / bastion / thornback / aurora** are the Walls in section E, registered at 7721-7745.

### H. Fear: the surfaces

**Fear chip** (871, `fearHud` 7786). Shows F and band, click toggles the panel. **KEEP.**
**Alarm Panel** (7776 `alarmNode`, `fearHud` 7786, CSS 13928). Right slot, invasion only. INDUSTRY / ARMY / STRIKES (/ BURIED) bars, a sentence from `fearSay` (7764), the list of investments and a next-answer countdown. Hide state saved in `localStorage 'tm_alarmPanel'`. **UPGRADE.** *Why:* the panel hides the very thing that drives the fleet's choice. The Walls pick by damage-family share (`fam:` axes), the Flak Belt by air count, Aura Bombing by aura clusters, none of which appear in any bar. The player cannot plan, only react. The President's own list says "the invasion plan was never explained". *Change:*
- Add a **THE FLEET READS** block of up to 3 rows, from `fearAxes`: your top damage family and its share ("Kinetic 62%"), the biggest aura cluster, air count. Each row shows the Wall or answer it feeds, by name, once it is within 15% of its threshold.
- The next-answer row names the **axis**, not the hull ("It is preparing for your air").
- Fix the unit: `Next answer in N s` (7803) prints raw game-units; wrap it in `/ (0.45 * G.speed)` like every other timer.
- Keep the dismiss button; add the panel to prep too (it is drawn only when `G.phase === 'invasion'`, 7790), because that is when Fear is being built and the President's loved "tension of the countdown" is a good place for a number that is climbing.

**After-action Fear chart and commitments** (12839-12842). **KEEP.** It records `inv` (invTime when committed, game-seconds) and labels them "Ns in"; same unit issue, convert.

### I. Intents (`INTENT` 6575)

**recon** "PROBING ATTACK". fleetMul .45, no bombard/orbital/buster/skyfall, ground .15, no supers. Skips phases 2/3, jumps to phase 4 at invTime 18 (7819). **KEEP.**

**decap** "DECAPITATION STRIKE". fleetMul .85, buster 26, skyfall 12, flank 2, `capital:true`, one leviathan at the capital (t 16, pushed to 66). **REWORK.** *Why:* the corridors (`pickSkyCorridors` 6663) and `pickLandingZone` (6699) aim at the capital, but `phase3Skyfall` (7439) calls `pickLeastDamagedZones(3, 600)` with no intent check. So the "three real ground landings" ignore the word "capital". *Change:* when `it.capital`, centre the three zones on the capital at +-340 px. That makes the label true and makes the fleet scarier in the place the label promises.

**invasion** "FULL INVASION". fleetMul 1.3, bombard 12, orbital 7, buster 52, skyfall 24, flank 8, supers hive 34 / bombarder 60 / leviathan 90 (pushed by `buildSupersPlan` 6625 to 64 / 60 / 90). **KEEP.**

**glass** "ORBITAL ANNIHILATION". fleetMul .5, bombard 55, orbital 55, buster 60, skyfall 0, glass:true. The tip says "No landing". **REWORK.** *Why:* `phase3AllOut` (7428) arms `phase3Skyfall` for every intent except recon, and `phase3Skyfall` does not test `it.glass`. So a "no landing" scenario still lands 3 zones of 2 ground units each, 3 Shield Generators (each a dome) and 24 x diff interceptors = 48 (7439-7456). `doSkyfall` with `it.skyfall 0` also prints "THE WHOLE SKY IS DROPPING" (6670) with n=0. `G.fleet` for glass is 270, never drained (waves are gated `!it.glass`, 8339). *Change:* in `phase3Skyfall` return after the interceptor screen when `it.glass`; give the saved budget to the sky: first-minute orbital cadence x1.5 and a second annihilator on the first schedule. Fleet pool: set `fleetMax` to 0 for glass and show the objective "HOLD" only. Enemy buff is the scarier orbital, not more ground.

**extinction** "DO NOT ATTEMPT". fleetMul 13.5, diff 4, bosses in swarms of 10-30 every 26 game-s (`extinctionSupers` 6605). **KEEP.** It is the tenet taken to the end. *Fix text:* the tip (6599) uses ALL CAPS and "This is a mistake", which breaks the player-facing text rule. Suggest: "The whole fleet at once. Bombardment, orbital rain, skyfall and landings on every flank. Boss hulls arrive in swarms every 26 seconds."

**custom** (scenario editor, `launchCustomScenario` 12631). Builds `INTENT.custom`. **REWORK.** *Why:* every opening-set-piece check tests the string `G.intent`, not the intent's fields: `phase3AllOut` (7429), `tickCarrierArrival` (6872), the warhead count map (7197, 7379). So a custom scenario with bombard on never gets the wall of five or the flagship. *Change:* test `it.bombard > 0 || it.orbital > 0` for the wall and `it.fleetMul >= 1` for the flagship.

**Baby fleet** (`curIntent` 6646). Tutorial copy with fleetMul x0.2, no supers/bombard. **KEEP.**

### J. The plan: phases, waves, skyfall

**Phase 1 Screening** (`phase1Screening` 7191). Warheads, 400-bomblet carpet armed, 4 decoys, buster probe, small micromissile salvo. Enters at invTime 0. **KEEP.**

**Phase 2 Suppression** (7375). Entered at 18. Micromissile salvos on your densest defence, shockwave pods, busters x1.6 faster. **KEEP.**

**Phase 3 All-out** (`phase3AllOut` 7428, entered at 32). Wall of five at once, corridors marked, skyfall in 8 game-s (`G._skyfallDelayT`), then `phase3Skyfall`. **KEEP.** It is the best-paced beat: bombarders, then the corridor warning, then the fall.

**Phase 4 Reinforce/Morale** (`tickPhase4` 7461). Attrition bombing if all phase-3 zones stay dead for 60 game-s. **KEEP.**

**Mass skyfall** (`doSkyfall` 6670). `skyfall + 15% fleetMax` units, capped at 450, drawn from the fleet pool, down 3-5 narrow corridors marked 8 game-s ahead (`pickSkyCorridors`), plus a super group. **KEEP.** Dead path: `G.skyfallN`/`G.skyfallT` (8293, 8325). `G.skyfallT` is set to -1 and never raised, so the old timed drop at 8325 can never fire. Also: Hydrophones do not extend the corridor warning (see Missed chains).

**Landing waves** (`doWave` 7008). Size `(6 + 1.4*waveN + invTime/28) * fleetMul * 3 * escMul`, every 22-32 game-s, on a zone shown ahead (below). **KEEP.**

**Flank snowball** (`ESC` 6616, `doWave` 7015). An unanswered flank grows by +0.5 (+invTime/200) up to x2.5; answered, it shrinks. **KEEP.** It is the cleanest "difficulty comes from the enemy" rule in the code. It punishes ignoring a flank, never the army that answers it.

**Fleet adapts / counterBias** (`scanEnemyIntel` 7227 every 45 game-s, `counterBias` 6982). Six-way "dominant element" read (AA, lasers, infantry, robotic, navy, spaceReach) that shifts the weights of air kinds and ground kinds. **MERGE into Fear.** *Why:* it is a second, parallel "the fleet answers your strongest thing" system, fed by different axes (`norm` at 7253) from Fear's, with its own banner (`AUTOFLEET ADAPTING`), never shown in the Alarm Panel. `G.enemyIntel.fx = fearAxes()` (7264) is written and **never read** (grep: one reference). `counterBias.delaySpaceSupers` is also dead (defined 6983/6990, never read; the `+40` is hard-coded at 7269). *Change:* keep the six reads, but present them as the "weights" Fear uses; show them in the panel under THE FLEET READS, and let each dominant element name its small answer (lasers: shielded strike wings, AA: bulwarks and frigates, robotic: jammers and hijackers, infantry: gunships and pelters, navy: whistlers, spaceReach: hold back space bosses and land ground). Same effects, one voice, one place to look.

**Fleet stance / withdrawal to orbit** (`scanEnemyIntel` 7292, `tickFleetStance` 7491). Two bad scans (loss >70%) pull the ground assault up; two good (<35%) or a spaceReach read send it back. **KEEP.** The banner is honest, the troops are refunded.

**Fleet withdrawal on defeat** (`startWithdraw` 7482, `WITHDRAW_BREAK_FRAC .15`, `WITHDRAW_NONFORCE` 4489). **KEEP.** `WITHDRAW_NONFORCE` should also list `tlander`-style Fear hulls: it does, correctly.

**Drop forecast** (`dfForecast` 7006, `dfLead` 7005, `drawForecastLZ` 11388, minimap 12092). Zone picked `DF.LEAD 10` game-s ahead, +6 per Hydrophone up to 40, drawn as a static ellipse with a countdown. **UPGRADE.** Three problems:
1. **The unit.** `DF.LEAD` and `SB.LEAD_PER` are game-units. The countdown label converts to real seconds (11388); the text that promises "ten seconds" and "6 seconds per array" does not. At 1x, 10 game-s is about 22 real seconds, 6 is about 13. The tooltip and changelog are wrong in the player's favour.
2. **The cap is dead.** Waves repeat every 22-32 game-s (8339). `dfLead` is 10 + 6n; the forecast already shows for the whole gap at n=4 (34 > 32). The 5th to 7th Hydrophone (cap 40) add nothing. *Change:* let `LEAD_PER` also extend the skyfall corridor warning (`G._skyfallDelayT = 8`, 7432), which is where warning actually matters; cap at 40.
3. **The first wave gets six.** `phase3Skyfall` sets `G.waveT = 6` (7455), and the forecast starts when `waveT <= dfLead()`, so the first landing is always announced with 6 game-s notice whatever you built.
*Change for 3:* set the first `G.waveT = max(6, dfLead())`.

**The Hammer** (`dfDispatch` 7007, `DF.HAM_*`). Idle heavy armour within 2400 px rushes the zone at x1.6 speed, x1.25 damage for up to 45 game-s. **KEEP**, belongs to the ground seat.

**Landing-zone choice** (`pickLandingZone` 6699, `defenseScoreAt` 6692). Picks the least-defended of city-adjacent and 4 random candidates. **KEEP.** Unaffected by the forecast: the zone is fixed once shown, which is what makes the Hammer feel fair.

### K. Escort and reinforcement helpers

**ESCORT_TABLE / attachEscorts** (6715, 6722). Bombarder 4 fighters, hive 6 interceptors + 1 shield gen, leviathan 2 tanks + 1 shield gen + 2 gunships, annihilator 4 fighters + 2 frigates, carrier 8 fighters. **KEEP.** Shield-gen escorts each spawn their own dome, so a group of three leviathans can raise three domes; that is intended pressure.

**reinforceBoss** (7140). One support group per anchored boss after `BOSS_REINFORCE_T 28` game-s. **KEEP.** Remove the harvester branch with the harvester.

**spawnSuper** (6738). Group of 2-3 (up to 30 in extinction). **KEEP.**

---

## Dead weight

1. **`harvester`**, as above. Unreachable in practice, labelless, and the silent fallback for typos.
2. **`G.skyfallN` / `G.skyfallT`** timer (8293, 8325). Never fires.
3. **`G.enemyIntel.fx`** (7264). Written, never read.
4. **`counterBias.delaySpaceSupers`** (6983, 6990). Never read.
5. **`wallMul: 4`** on the rampbreaker def (7128). Never read.
6. **Cap soup.** Spawn gates are 210, 222, 234, 270, 280 (`POP_CEIL`), 300, 500, 600, 700 and an absolute 900 (grep: producer 10817, reinforceBoss 7147, doWave 7040, doSkyfall 6676, flagship 10856-10875, `tickCarrierArrival` 6882). They do the same job (protect the frame budget) with ten different numbers. One named constant per tier (line, boss, grid, absolute) would let the President tune scale in one place.
7. **Banner counts disagree.** `tickCarrierArrival` says "20 satellites" (6890) and the grid banner in the carrier block says "10 railgun sats, 10 laser sats, 2 support ships" (10860). Fine numerically (22 hulls) but one is reported as 20.
8. **Old comment fragments** in `spawnEnemy` (7060-7110) are long history ("v4.0 C, up from 24") that violate the repo's own comment style; harmless but they hide the numbers.

## Broken or invisible

1. **"Fear never adds hostiles"** (chip tip 871, panel foot 7780). It adds up to six pods (Flak Belt), 4 frigates, 2-3 frigates, a station, 2 landers plus hunters, burrowers, five Walls. It never adds to the landing *waves*; reword.
2. **Seconds that are not seconds.** The panel "Next answer in N s" (7803), the Hydrophone "6 seconds" (7006 text and changelog), "ten seconds before the drop" (changelog), and aura bombing "4 minutes" (grant text) are all game-units. At 1x, ~2.2 real seconds each.
3. **Army term blind to swarms.** `fearArmyValue` (7522). A 48-body drone swarm counts as one 230-IC unit.
4. **Family axis never forgets.** `dmgByFam` (5815) is whole-match.
5. **Glass lands troops** against its own tip (7439).
6. **Decap's landings ignore the capital** (7439).
7. **Custom scenario gets no wall of five and no flagship** (7429, 6872).
8. **The first wave's forecast is 6 game-s** whatever you build (7455).
9. **Walls and the aura/air/buried axes are invisible** in the panel. The player cannot see why a Basalt arrived.
10. **Thornback vs swarms** may do almost nothing (see section E).
11. **`doSkyfall` toast with n=0** says "THE WHOLE SKY IS DROPPING" when nothing falls (6670).
12. **Earthbreaker** writes `G.stab` directly (10901).

## Missed chains

- **Fear and drones.** The unit the President most wants to see win (9,000-body swarms) is nearly invisible to Fear (army term, `air` axis capped at 6 per swarm, 7548). The fleet has the Hijacker and Jammer to answer drones, but they come from the old `counterBias` read, not from Fear. Fix both and the chain closes.
- **Fear and the Hammer/forecast.** The fleet picks the least-defended zone (`pickLandingZone`), the forecast shows it, the Hammer pulls tanks there. None of these reads Fear. A Fear investment of "Counter-Landing" (the fleet drops a shielded group *at the Hammer's staging point* rather than the empty flank) would make the Hammer a decision.
- **Fear and v4.18 free strikes.** The Strikes term will saturate; Interceptor Frigates have no saturation. Together those erase the "fire many missiles" fantasy.
- **Fear and Stability Armour / Dread.** Earthbreaker, Whistler dives, Siege Station cap penalty, and bosses' `+10` stability on kill (10 points per boss, 2-3 bosses per wave, 8820 area) are separate stability channels. v4.18 will want one funnel.
- **Hydrophones and the corridors.** The sea-floor sensor adds warning to landings only; the mass skyfall (the biggest single drop) gets a fixed 8 game-s.
- **Annihilator and anti-orbital builds.** Today a space-reach read makes the fleet *hold space bosses back*. The enemy should answer a rod-and-rail grid with a thing that tests it (an Annihilator), not by hiding.
- **Intents and the HELD hooks.** "The Fleet Will Return" (HELD) naturally wants the Fear investment list as its input; and "Quiet Air" / "Burn the Thermosphere" will change what Thornback and Flak Belt face. Nothing in this paper blocks them; do not re-propose them.
- **Fear and prep.** Fear is sampled in prep (`tickFear` 8097) and surfaced only in the chip; the panel opens only in invasion.

## The Keeper's top 5

1. **Make the fleet's answers scale with the thing they answer.** Count of Flak Belt pods, Cataphracts, Burrowers and the Thornback tied to `ax.norm`; Ifrigate gets a saturable magazine; the Siege Station comes back stronger each time it dies (section G).
2. **Put the fleet's reading on the Alarm Panel.** Add THE FLEET READS (top damage family and share, aura cluster, air count, each naming the answer it feeds), name the next answer's axis, fix the game-unit seconds, open it in prep (section H).
3. **Merge `scanEnemyIntel`/`counterBias` into Fear** and delete the dead fields (`enemyIntel.fx`, `delaySpaceSupers`). One system, one voice, one panel (section J).
4. **Fix the places where words and code disagree:** Glass lands troops, Decap ignores the capital, Custom gets no wall or flagship, "Fear never adds hostiles", game-seconds shown as seconds, the first forecast is 6 game-s (Intents, Dead weight, Broken).
5. **Fix what Fear measures and when the flagship lands.** Swarm-aware army value, rolling damage-family window, `GAP` that shrinks with F, and move the flagship from invTime 57 to "fleet at 60% or invTime 150" with its own forecast mark (sections B, F).
