# Inspector's report: the Training Congress

*All line numbers are `title.html` unless marked ROADMAP. I read the brief and all four papers in full, then checked each claim against the file.*

## 1. Fact check

### Pinned: the two guesses in `gene-vaults`

- **Spawn hook (paper says 5053).** Line 5053 is real, but it only runs for units that skip the squad path. `spawnUnit` (5042) returns at line 5045 for any key in `SQUAD_LOADOUT` (4742). That table holds three keys: `inf` (4746), `cdrone` (4747) and `fighter` (4748). So:
  - Clone, Cybernetic Legion and Superhuman take the plain path. Their unit object is built and pushed at 5059 (`G.units.push(_uNew)`). The lineage hook goes there, next to the `bioQual` line at 5053.
  - Militia are `inf`. They go `cityRecruit` (4522) to `spawnGarrison` (5362) to `spawnUnit` to `spawnSquad` (4880). The squad object is built at 4955-4956 and pushed at 4957. A lineage tag set only at 5053 never reaches militia. It needs a second hook at 4956.
  - Note the side effect: Gene Facility `bioQual` (5053) never touches `inf` squads today.
- **Swarm-merge reference (paper says 4887).** Wrong in substance. The merge block is 4886-4895, and it runs only when `cfg.swarm` is true. Only `cdrone` has `swarm: true` (4747). Clone is not in `SQUAD_LOADOUT`, so clones do not merge. They are 10 separate `G.units` entries per order (`grp: 10`, 3947). The paper's perf argument ("clone swarms already merge") is false. The correct reference for what merges is 4747 and 4886-4895.

### Wrong or unverified, by paper

**drill-hall**
- `ARMY_WEIGHT_MULT` is at 4572, not 4573 (4573 is the next comment header).
- `mpEach` is at 5418, not 5420 (5420 is the dreadnought antimatter gate).
- `swarmBodies` is at 4862, not 4588. Line 4588 is `unitWeight`.
- "Drone bodies at 0.35" is wrong. 0.35 is the weight of one drone order (`deriveWeight`, 4581). Per body it is 0.35/3 = 0.117 (`unitWeight`, 4588).
- "Changelog lines 547-548 say a 5,000-unit battle runs roughly real-time and battalions would be needed." Those lines are the v3.91 and v3.90 entries and say nothing like it. The real source is ROADMAP 414 and 422 (the "Lever B" battalion idea).
- "900 recruits at 4/s is a hard natural ceiling on crewed hulls" is wrong. 900 caps the stock (8428). Income keeps flowing at 4/s plus cities (0.5 MP/s each, 4513) plus buildings. A flow has no ceiling, only a rate.
- "~300 existing defs" is unverified. A rough count of `name:` entries in the def tables gives about 190, units and buildings together.
- No per-unit kill counter exists. A grep for `u.kills` finds none. The "1 / 3 / 8 kills" ladder needs shooter attribution on every projectile kill. The paper lists this as a one-multiply job. It is not.
- The `queueUnit` hook is internally inconsistent. Section 3 swaps the cap check at 5414 for a crew check, which is a refusal. Hard problem 1 says "crews never block a purchase".

**gene-vaults**
- The 5053 and 4887 claims are above.
- `cityRecruit` starts at 4522, not 4520 (4520-4521 are comments). Rates are correct (28 s at 4516, 18 s at 4517).
- "Clone and mech `isMechanical` exemptions are dead code (5330)" is correct. The comment says do not rewire it without the designer.
- "Garrison budget is a throughput limit, not a head-count cap." It is a hard weight cap by its own comment (4590-4592). Gene-vaults is right that it is bounded by Stockpile count, but it is still a wall.
- "The 3% cost" for Cadres is garbled. The cost is -3 points of stability cap per Cadre (8431). CLAUDE.md says -1, which is stale.
- "`d.clone` already set on the def (4034)" is true, set by the family loop at 4036. It is not set at 4034 itself.
- The Levy lever and the Blight are not in the file (the Blight is new, the Levy is v4.18; grep finds neither).

**drone-wing**
- The 4571 comment is at 4572. The "1,500-2,500" figure matches.
- Hijacker numbers check out: `SWARM_JAM_HIJACK_T = 6` (11416), up to 6 bodies or 15% (11430), hostile `drone` spawn (11434), Data Center resist 0.7 (7561).
- `playerDroneWeight` (7095), the 12 gate and the 5% / 10% odds (7153), and `hijackMul` doubling (7144) all check out.
- "Colossus weight 2 to 6" is unverified. By `deriveWeight` (4579-4586) a 900 HP Colossus is weight 2. Only `capital` hulls reach 4-6.
- `cyborg` and `shifter` carry the `mech` family (4034). Code Load would count them as machines, but Gene-vaults treats them as people. See the seams.
- "EMP halves swarm fire rate" is unverified. I did not trace `empMul`.

**quartermaster**
- `garrisonCap` is at 4594, not 4590 (comment).
- `queuedWeight` is at 5435, not 5413 (a `bReq` check).
- The MP spend for a squad is at 5418, not 5422 (the antimatter deduction). "48-MP rifle squad" is unverified; `28 x 1.7` is 47.6 only if `inf` has `mp: 28`.
- The build-time line (`d.build * 1.2`) is at 5425, not 5428 (5428 is `mechFast`).
- `SQUAD_LOADOUT` starts at 4742; 4746 is the `inf` row.
- "Drone body 0.35" has the same error as drill-hall. The paper's own 48-body = 5.6 is right.
- `latchTick` is at 10182, not 9879 (that is `firePsiLance`).
- "Marine Pool" is unverified. I did not find it in this tree.
- ROADMAP 417 (301 ms/tick, ~3.3 FPS) is a baseline. ROADMAP 414 says Pass 2 cut it to 86 ms/tick (~3.5x faster). Citing 301 ms as current is stale. ROADMAP 846 says the sim is about 7% of the frame and render dominates. The sprite-cache fix (#1 there) is still awaiting the President's word. So the real unknown is render cost, not sim cost.
- Correct and verified: the cap formula (4589), `combatWeight` (5361), `IC_FLOOR` (8342, 8423), `upkeepCut` (8422), the MP cap duplicate (`TUNE.MP_CAP`, 14567), the `applyAllyQuality` 0.7 damage (9517-9520), `INF_CAP` (9451), `destroyEnemy` (9097), `salvageRefund` (9092), wrecks as particles (8849), and the Garrison Stockpile start count (4341).

**ROADMAP claims**
- "~9,000 units at ~3 fps" is true (ROADMAP 439). It predates the perf passes in 414.
- AUTO MANPOWER is in ROADMAP 492 and 539 only. It is not in `title.html` (no match for "AUTO MANPOWER"). The Levy lever is also absent. Quartermaster says so honestly. Nobody can cite hook lines for either.

## 2. Attacks

### drill-hall (Crews)
- **One-Button Law:** passes on the surface. It fails on one detail. Crews wait in a queue that stalls behind an empty pool. That is the old cap with a new name, and the paper half admits it. If the queue blocks, the player must watch recruits, which is micro. Fix: crews never gate a purchase. They gate nothing the player sees. See the synthesis.
- **Tenet:**
  - Upkeep that scales by grade (Elite x2.5) makes the best units cost the most. Fine, it is a real cost.
  - "SLOW doctrine starts Veteran" is a choice between speed and quality. That is a legitimate standing choice.
  - The enemy answers are weak. "Raids drain recruits" is not in the file (cities make MP; raids reduce `hpFrac`, which does cut it, 4528). Hunting veterans via `counterBias` is plausible but needs new code.
  - Proficiency is a pure buff (x1.38 fire rate at Elite). It names an answer (hunt vets), but a x1.38 on top of aura and research stacks into power creep. The enemy has no matching rise.
  - Retiring the War Academy's +15% aura (4137) is a nerf to a building the player owns today. No evidence it is overpowered. It should stay.
- **Performance:** weak. It says "a hidden perf ceiling must not silently reappear" and then offers none. Its own ceiling claim (900 recruits) is wrong. The crew pool does not limit unit count; money and build time do. It correctly says drones skip crews, but then defers to drone-wing and quartermaster. It never says how many entities are playable.
- **Good parts to keep:** continuous flow instead of a stock; one doctrine toggle per arm; the school grade stamp; grade-weighted upkeep riding the existing upkeep loop (8423); schools as bomb targets.

### gene-vaults (Lineage)
- **One-Button Law:** passes. Lineage is set by which building you queue from. No per-unit choice.
- **Tenet:**
  - The Blight is a specialist counter to a specialist build. Good. It is also the paper's only real enemy answer, and it is new code in the unrelated skyfall path.
  - "Clone ceiling is Veteran, level-up needs 1.5x kills" is a built-in nerf to the cheap army with no evidence it is blatantly overpowered. The Blight already punishes clone masses. Pick one brake. I would drop the ceiling and keep the Blight.
  - Replacing Transhumanism's +20% armor and damage (4189) with "arrive Veteran" is a nerf to an existing research effect, also with no evidence. Add the Veteran start and keep the stat.
  - "+10% proficiency gain" and "-12% training time" per Gene Facility stack without limit. That is on-tenet ("limited only by money") but gives infinite speed from stacking. Name the enemy answer: hunt Gene Facilities. The paper does.
  - Militia ceiling at Regular is an unprovoked cap on a free unit.
- **Performance:** the paper claims clones merge. They do not (see section 1). Clone orders are `grp: 10` separate entities. A cloning-focused player makes the most entities of any build and this paper makes clones cheaper and faster. With the cap gone, clones are the first thing that breaks the frame rate. It must either put clones into `SQUAD_LOADOUT` with `swarm: true`, or admit this. It also proposes "3 recruits/s per Facility from IC at 1 per 6 IC". That is 18 IC/s per Facility for 3 clone entities per second. Ten Facilities make 30 entities a second.
- **Good parts to keep:** lineage as one integer; the Blight; the Gene Facility as the thing the enemy hunts; the Cadre staying born Elite with stability as its brake; the Home Front hook named but not built.

### drone-wing (Fleet Code)
- **One-Button Law:** passes best of the four. Global, nothing assigned, no radius.
- **Tenet:**
  - All upside, never below today's baseline. Good, on-tenet.
  - It is a ratio. Every machine added lowers coverage for the rest. So each new tier of the fleet needs more Data Centers. That is a real cost that scales with volume, not a cap. But a player at 99% coverage loses the whole +15% when one unit is built, and nothing says so. A cliff on a stat is a surprise. Smooth the bonus by coverage instead of three steps.
  - The enemy answer is the best-designed in the set: more hijackers scaling with drone weight, Data Centers as raid targets, EMP blackout already in. But "hijack becomes a plain kill at Sovereign" removes the one real threat to drones. That is a buff with no matching rise. Keep a smaller steal at Sovereign.
  - "Machines need no crews" contradicts `shifter` (`crewed: true`, 3953, psionic nanoswarm are people) and `cyborg` (`mech` and `bio`). The def flag `crewed` already exists (5330). Use it as the single test.
  - Wingmen inherit the human pilot's grade. Wingmen are bodies of a `fighter` squad (4748-4750), not drones. That is fine but adds a link back to the Drill Hall.
- **Performance:** honest. It says the body-level cost stays and that a headless run at 5,000 and 10,000 bodies must come first, and it proposes a swarm LOD. That is the best treatment in the set. It does not give a number, and it still rests on `cdrone` being the only swarm.
- **Good parts to keep:** Code instead of crews; Fleet Learning as one global meter; hijacker count scaling with fleet weight; Data Center as an upkeep sink and raid target.

### quartermaster (Ledger, Throughput, Host Merge)
- **One-Button Law:** passes. Merge is invisible. The SIM LOAD chip appears only when stressed.
- **Tenet:**
  - Upkeep with no disband and a floor at +8 IC/s (8342, 8423) is exactly on-tenet.
  - The floor means a player can run the economy to +8 and be stuck unable to build. That is "limited by money". It is not a death spiral.
  - Prizes are free to build and pay full upkeep. Good. The Fear answer (`fearArmyValue`, 7682) is real and already wired.
  - The "keep the old cap on a switch until the bench passes" line is a dev scaffold. It must never ship to the President as the final state.
- **Performance:** the structural answer is right (merge entities, degrade cold fidelity). Two problems:
  - It extends `swarm: true` to infantry, tanks, androids and clones in one L step. ROADMAP 422 calls this "Lever B" and says the President is protective of the mass feel and has not decided. It is not approved.
  - Merging cuts entity count only. Per-body cost (`updSquadMembers`, 10695) stays. ROADMAP 846 says render dominates, so merging alone may not reach the target.
- **Good parts to keep:** the three owners for the cap's three jobs; reading upkeep from the existing loop; a single MP-cap constant; the SIM LOAD lever; one door for prizes.

## 3. Seams

1. **Grade ladders overlap.** Drill-hall has Green / Regular / Veteran / Elite. Gene-vaults has a lineage that arrives at a grade and has its own ceiling. Drone-wing has Scripted / Networked / Hardened / Sovereign. Quartermaster prices upkeep by grade. Four ladders, one concept. Use one ladder with one field, `u.grade`, and let lineage move the start and the pace only.
2. **Machines need no crews (drone-wing) versus a crew throughput throttle (drill-hall).** If crews are the throttle and drones skip them, the best way to beat the throttle is all drones. That is a hole the quartermaster must fill, and the hijacker alone does not. Resolution: crews gate nothing; Code and upkeep price machines; the only crew gate is on people-units.
3. **Upkeep versus throughput as the replacement brake.** Quartermaster says upkeep owns "how many can I afford" and throughput owns "how fast". Drill-hall says throughput (the crew pool) is the throttle and also adds its own upkeep (0.04 IC/s per crew point). Two upkeep systems on one unit: drill-hall's per crew-point, quartermaster's per weight times rank. Pick one formula. I take the quartermaster's (per weight, times grade).
4. **Pilot School.** Drill-hall builds one. Drone-wing says "No Pilot School". Both are about aircraft crews. Resolution: no separate Pilot School in step one; a school is a `trains` tag on the Barracks and Academy.
5. **Cloning.** Drill-hall: clones are a school with no recruit cost, 3 IC each, arriving Regular. Gene-vaults: 1 recruit per 6 IC at 3/s, arriving Regular, ceiling Veteran. Different prices, same idea. Use gene-vaults' lineage and drill-hall's "a school with no recruit cost".
6. **Cloning Facility's `capb: 8` (4110).** Gene-vaults drops it. Quartermaster deletes the cap. Drill-hall does not mention it. All agree it goes when the cap goes, but none say what takes its place in the Facility's description (4110 `ds` says "+8 army cap").
7. **Hijack at scale.** Drone-wing scales hijackers with drone weight. Quartermaster says hosts of androids and clones inherit the hijack vulnerability. Gene-vaults wants a neural jammer. Three hijack-adjacent enemy additions and nobody owns the sum. One wave rule: hijacker count by robotic weight (7409-7412), one new jammer.
8. **Garrison budget.** Quartermaster keeps `garrisonCap` as a hard wall. Gene-vaults calls it a throughput limit. It is a cap (4590). That is the only cap left standing after the army cap goes, and nobody argues for it against the tenet. Name it.
9. **Drone weight.** Drill-hall and quartermaster both say "drone body 0.35"; drone-wing's 60-per-Data-Center math (about 500 bodies) uses the correct 0.117. Any shared number must use the per-body figure.
10. **Kill attribution.** Drill-hall needs per-unit kills. Drone-wing explicitly avoids per-unit state for machines. Gene-vaults' level-up rates (1.5x kills) assume the counter exists. Quartermaster ranks by `u.rank`. Nobody has priced the counter.

## 4. The synthesis: THE LEVY AND THE LEDGER

**What the player sees and does.** The player builds. Barracks and War Academies train people in the background. Each unit that needs people takes a crew from the pool when it finishes, and the pool refills from manpower. The HUD shows `STANDING 412 w, -21 IC/s` where the army cap used to be, and a `CODE 140%` chip for machines. The queue never says "cap reached". If crews run short, the unit waits a few seconds longer. The player's answer is the same as always: build more schools.

**The single standing choice.** One doctrine switch per arm: FAST (crews in half the time, start Green) or SLOW (double time, start Veteran). Nothing else is chosen. Lineage, grade and code are all set by which building the unit came from.

**What replaces the army cap.** Three owners, one per old job. Upkeep owns "can I afford it": each fielded unit pays 0.05 IC/s times weight times grade rate, taken from income only, clamped at the +8 floor, never from the bank and never disbanding anyone. Training throughput owns "how fast": schools times seats. Merged hosts own "will it run" (below). The garrison weight budget stays, and it is named as the one remaining wall.

**How performance is protected.** The cap is not removed until a headless run at 5,000 and 10,000 live bodies passes the existing bench (ROADMAP 416). First, put `clone` into `SQUAD_LOADOUT` as a swarm. That is the cheapest big win, because clones are the worst entity-count offender today. Then add SIM LOAD: when the rolling frame time passes 60% of budget, cold entities rescan every 12, then 24 frames (the `LOD_N` lever, 10111). Ground-line hosts come last, behind the bench, and only if the President approves "Lever B". Cut render cost with the sprite cache (ROADMAP 846) before any sim work, because render dominates.

**The enemy's answers.**
- Hijackers scale with robotic weight (7409-7412). A fleet that wins by mass meets more of them.
- The Blight hits `clone`-tagged units only, scaled by clone share. Gene Facilities cut it.
- Schools, Data Centers and Gene Facilities join `busterScoreBase` (9795).
- Fear (`fearArmyValue`, 7682) already scales with fielded value, so a bigger army draws a bigger answer.
- Veterans are hunted through `counterBias`.

**Build order, four shippable steps.**
1. **Merged hosts.** Put `clone` in `SQUAD_LOADOUT` as `swarm: true`, `nMax: 48`. Hook lineage nowhere yet. Ships alone. Verify with the 5,000-clone bench. No design decision is needed beyond "clones merge".
2. **The Ledger.** Delete the cap checks at 5414 and 8534, extend the upkeep loop at 8413, change the HUD at 14079, and make `MP_CAP` one constant. Ships only after step 1 passes the bench. The old cap stays until then.
3. **Schools and one grade ladder.** Barracks and Academy train, `u.grade` set at 4956 and 5059, doctrine toggle, grade upkeep. Kill attribution comes here. Machines are exempt through the `crewed` flag.
4. **Lineage, Code and the enemy.** Cloning Facility as a no-recruit school, the Blight, Fleet Code tiers, hijacker scaling, and the Data Center, school and Gene Facility bomb scores.

## 5. Open questions for the President

1. Do clones merge into one swarm that fights as a mass, even though they are clones and not drones?
2. May the ground line (infantry, tanks) merge into hosts, or is the mass feel of separate bodies off limits? (ROADMAP 422 is still waiting on this.)
3. Is a +8 IC/s floor with a visible `FLOORED` readout the right brake, or do you want upkeep to bite harder?
4. Do you want the War Academy's +15% damage aura to stay as it is, with grade added on top?
5. Should Transhumanism keep its +20% armor and damage, with the Veteran start added?
6. Is the Blight allowed to hit clones for real, or only warn?
7. Do machines like androids ever need people, or is `crewed` (psionic units only) the full list?
8. Should the garrison weight budget remain a hard wall, or follow the same upkeep rule as everything else?
9. Do you accept a SIM LOAD slowdown (half speed with a chip) as the safety net, if the bench fails?
10. Is "Veteran" the right ceiling for clones, or should every lineage reach Elite?
