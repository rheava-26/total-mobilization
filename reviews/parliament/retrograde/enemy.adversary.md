# The Enemy: Adversary's paper (seat 12)

*Adversary of the `enemy` seat, Retrograde Parliament. Every line number below is in `/home/user/total-mobilization/title.html` (14,804 lines) and was re-read for this paper. Nothing in the game was edited.*

## Opening

The Keeper's paper is careful and mostly true. About 80 percent of its line numbers are exact, and its best finds (the glass landings, the dead fields, the 6-game-second first forecast, the unit mix-up in the panel) all check out. I fight it on three things. First, its headline idea, "answers scale with the axis", is the one change in the paper that most clearly breaks the design rule, and the Keeper does not test it. Second, two of its "fixes" are really enemy nerfs or unmeasured buffs with a fix label on them. Third, it makes a few claims about the code that are false, and one of them (who writes stability) will mislead the v4.18 work.

**The rule I test everything against.** The source says it in plain words at line 7512: Fear "NEVER changes G.fleetMax or a wave's size: Fear buys the fleet SMARTER, not bigger." The President's rules add: every player buff names the enemy's answer, and an enemy buff never makes the player's existing army worthless. A change passes only if the fleet gets smarter, tougher or better placed. It fails if the fleet gets more hulls, or more damage on the player's units, with no answer the existing army owns.

---

## 1. Fact-check

Marked TRUE, FALSE or PARTLY. Only the claims that matter are listed. Everything not listed I also checked and it holds.

| # | Keeper's claim | Verdict | Real code |
|---|---|---|---|
| 1 | Earthbreaker "is the only enemy that touches stability by writing `G.stab` directly" (A, Broken #12) | **FALSE** | Every diving hull writes it on impact: line 10971, bombpod and shockwave pod -2.5, drone -1.2, even if no friendly is near. Whistler dive -1.5 at 10913 (the Keeper lists this itself in section A, so the paper contradicts itself). City damage bleeds it at 5847, 8182 and 9598, and a dead city costs -12 at 8373. There are 11 `G.stab = Math.max(0, G.stab -` sites in the file. The bombardment pods are the biggest drain by far: glass spawns one every 0.38 game-seconds for 55 game-seconds (8309). |
| 2 | "route the loss through the shared stability-loss function" (A, earthbreaker) | **FALSE** | No such function exists on this branch. I grepped `loseStab`, `stabHit`, `addStab`, `stabLoss`, `hitStab`: nothing. v4.18 will add one. Until then this is a rewrite of 11 raw writes, not a re-route. |
| 3 | "`air` axis capped at 6 per swarm"; Fear is "nearly invisible" to drones (Missed chains) | **FALSE on the air axis, TRUE on the army term** | `fearAxes` already counts swarm bodies: `air += u.swarm ? Math.min(6, swarmBodies(u)/8) : 1` (7548). The swarm limit is `nMax 48` (4590), and 48/8 is exactly 6, so the "cap" never binds. Only the army term is blind (item 4). |
| 4 | `fearArmyValue` adds `u.d.ic` once per `G.units` entry (F) | **PARTLY** | True for units (7522). It also adds `b.d.ic` for every armed building, which the Keeper does not mention. Bunker spam already scares the fleet. The swarm blind spot is real: 48 bodies = one 230-IC entry (3863, 4590). |
| 5 | Glass fix: "a second annihilator on the first schedule" (I, glass) | **FALSE** | Glass already schedules annihilators at t 3 and t 30, plus a bombarder at t 18 (6585). There is nothing to add. |
| 6 | Breacher fabricates "10909-10912" (C) | **FALSE line** | The Breacher block is 10823-10826. Lines 10909-10912 are the whistler and shield-regen code. |
| 7 | `EKIND_LABEL` "lists 45 kinds" (A, harvester) | **FALSE count** | It lists 44 (12854). Harvester is missing, as the Keeper says. |
| 8 | Raider overlaps `escortfighter`/`strikewing`: "see Dead weight for the art/label duplication" (A) | **FALSE** | Dead weight has no such entry. The arts are distinct (`eraider` 7074, `escortfighter` 7102, `estrike` 7068) and the three labels are distinct (12854). Nothing is duplicated. |
| 9 | Harvester is "unreachable in practice" (A) | **FALSE** | Weight 1 of 111 per air pick after invTime 70 (6974). A late wave is about 100 hulls with about 40 air picks (7030), so roughly 0.4 harvesters per wave. Over a long match that is about 5 anchored producers. It is rare, not unreachable. |
| 10 | "Dead field: `wallMul: 4`", `G.enemyIntel.fx`, `delaySpaceSupers`, `G.skyfallN/T` (Dead weight) | **TRUE** | One reference each, all dead (7128, 7264, 6983/6990, 8293/8325). `G.skyfallT` is set to -1 and the check needs `>= 0`, so the timed drop can never fire. |
| 11 | Flagship lands at about invTime 57 (B) | **TRUE** | Phase 3 opens at invTime 32 and the same tick sets `invPhase = 4` (updateInvPhases). `_carrierT` starts at 25 (6872). 32 + 25 = 57. |
| 12 | Glass lands troops against its own tip; Decap's landings ignore the capital (I) | **TRUE** | `phase3AllOut` always arms the skyfall (7432). `phase3Skyfall` never tests `it.glass` or `it.capital` and calls `pickLeastDamagedZones(3, 600)` (7437). Glass at diff 2.0 gets 3 zones, 3 shield generators and `round(24*2)` = 48 interceptors. |
| 13 | Custom scenario never gets the wall of five or the flagship (I) | **TRUE** | Both gates test the string `G.intent` (7429, 6872). The wall's own inner check uses fields (6776), so only the outer gate is wrong. |
| 14 | Hydrophone cap is dead past 4 arrays; first forecast is 6 game-seconds (J) | **TRUE** | 10 + 6x4 = 34, above the longest wave gap of 32 (8339). `G.waveT = 6` (7455). |
| 15 | Game-units shown as seconds (panel 7803, forecast 7006, aura text) | **TRUE** | `updateGame(SIM_STEP * 0.45 * G.speed)` (12576). The panel prints `ceil(FEAR.GAP - (G.time - f.lastGrant))` raw. |
| 16 | "Fear never adds hostiles" is wrong in plain terms (G, Broken #1) | **TRUE** | `fearSpawn` skips `G.fleet` and `POP_CEIL` (7557). But the code comment at 7512 only claims "never changes fleetMax or a wave's size", and that is true. Only the chip and panel text overreach. |

**Thornback against swarms (the Keeper's open question), settled from the code.** The pulse calls `dealDamage(u, base*3, 'explosive', 'area', ...)` (7666). In `dealDamage`, the `'area'` branch routes a squad to `hitSquadMember` (5805 onward). That function eats bodies nearest-first with the leftover damage. At invTime 100, diff 1, `t` = 2.43, so `base` = 12 + 2.5t = 18.1 and the pulse is 54 damage. A Hornet swarm body has `round(60 * .66 / 3)` = 13 HP (4706, 3928). One pulse removes about 4 bodies from each swarm within 500 px, all swarms at once, every 1.2 game-seconds. A basic cdrone body is about 7 HP, so about 7 bodies. So the Thornback does not "do nothing" to swarms: a full 48-body swarm dies in about 11 pulses, and it can regrow for IC. What is true is the *ratio*: 48 fighters take 48 hits and die, 48 drone bodies take one hit. **That ratio is the tenet working** ("mass wins"). Do not "fix" it to per-body damage. Verdict: KEEP as it stands, no headless test needed.

---

## 2. Test the tenet: the Keeper's UPGRADEs

### 2.1 "Make the answers scale with the axis" (top-5 #1). **REJECT as written.**

This is the central change and it fails the rule in three places.

**Flak Belt, 6 pods to 24 (`6 * ceil(ax.norm.air)`, G).** A pod bursts `34 + 6t` straight off HP on every aircraft within 230 px (7645). It does not use armor or shields. At invTime 100 that is 49 per pod per pulse. Six pods already stand in a 350 px column (`(i-2.5)*70`, 7681), so a unit in the middle takes about 290 per pulse. Look at the air roster: Falcon 55 HP, Warhog 70, Warden 38, Lancer 90, Solaris 80, Kite 95, Chinook 160 (3827-3861). Only the Mastodon (380) and the Sky Ships (800+) survive one pulse. **The belt at 6 pods already deletes any small-aircraft formation it reaches.** Going to 24 pods widens the kill band from about 800 px to about 2,100 px. A big air force is now inside it. The Keeper's justification, "specialisation, not creep", misreads the President's clarification. That sentence is about a *player* bonus that applies only against the right target. The enemy rule is: an enemy buff never makes the existing army worthless. A wide belt does exactly that to a 9,000-body air force whose answer (ground AA that outranges the pods) the air player may not own.

*Counter-proposal:* let the answer scale in **toughness and reach, never in per-unit damage or hull count**. Concretely: keep 6 pods, and scale pod HP and the pod's hold altitude with `ax.norm.air` (a stronger air force meets sturdier pods, which AA must work to kill). Add the 8-game-second arrival tell the Keeper wants for the Siege Station, so the player can see them fall.

**Siege Station that returns, IC x0.85/0.75/0.65, cap -8/-12/-20 (G, top-5 #1).** This is the worst of the set.
1. It is a cap and a nerf on the player, which tenet #1 forbids. The player rule says upkeep lowers income and never the bank. A station that cuts gross income by 35 percent and the stability ceiling by 20 points is a tax on the exact player the President loves: the one with exponential growth. It hits harder the more you grow.
2. The answer is not owned by every player. The station holds at `SPACE_Y()*.6` (7118). Only space-reach weapons hit it, and those come from research (Space branch, rods, rails). A player who reached F 3.5 on industry and ground mass, with no space reach, has no answer at all today. The Keeper makes that permanent and worse.
3. It is a positive feedback loop the Keeper calls a reward. Each kill pays `300 + .5*maxHp` IC and +10 stability (`boss:true`, 8825). Doubling the pay and re-sending a tougher station means a strong economy farms the station, which raises gross IC, which holds F at 3.5, which re-sends it.
4. It stacks with the stability cap floor at 20 (8128) and with the v4.18 Dread work. Do not stack a new permanent cap penalty on a design that is still being rebuilt.

*Counter-proposal:* leave the debuff at x0.85 and -8. If the station needs a tail, make the second one **tougher** (HP, shield, a PD budget, an escort), never a bigger tax. Name the answer in the banner ("only space-reach weapons can hit it").

**Cataphract, Burrower, `GAP`.** Cataphract already scales with band and I accept that. The `GAP = 90/(1+.5(F-1))` change is nearly free but also nearly empty. The real limiter is not the gap, it is `f.owed`: `fearBands` pushes each band once per upward crossing (7536), so a steady F gives at most four grants in a whole match. A faster gap only delivers those four sooner. Accept it as pacing, but do not sell it as the fix for "no tail". Note also that band 4 is picked first (highest owed band wins, 7566) and the station scores 2 against 0.6 to 1.4 for everything else (`score: b>=4 ? 2 : 0`). So a player who booms through prep (Fear is sampled in prep, tickFear 8097, and owed bands accrue) can get the Siege Station as the very first answer at invTime 20, before any fight. The Keeper never says this. It is the real reason band 4 "feels" like a wall.

**Verdict on top-5 #1: split it.** ACCEPT the Ifrigate budget (2.2 below). ACCEPT the swarm-aware army term (2.3). REJECT pod count scaling and Siege Station escalation. Replace with "answers scale in toughness, never in count or tax".

### 2.2 Interceptor Frigate gets a magazine. **CONCUR, with one fix.**

The Keeper is right that the frigate has no budget: it calls `pdSweep(e, 500, 1)` every 0.5 game-seconds (7658) and is not in `PD_SAT` (10645), so a thousand silo launches meet an endless 2-per-second wall per frigate (and 4 to 6 per second across 2-3 frigates, which the tip at 7691, "about 2 of your missiles per second", under-states). That is the "denial" the tenet forbids, and the v4.4 comment (10636) says so in its own words. The simplest edit is one line in the `PD_SAT` table, not a new pattern: `ifrigate: { rate: 1.3, max: 4 }`. This is a nerf to an enemy, and it is allowed because the evidence is in the code comment. Do it before v4.18 free strikes land, or AUTO silos will meet an unbeatable frigate wall.

### 2.3 Swarm-aware army value. **CONCUR, with a re-baseline note.**

Valuing a swarm by its live bodies is right: bodies are what the player pays IC to regrow (11007). But the term is a log, so a swarm army jumps up the scale and the whole F shifts for drone players. Re-check `BASE_A 1500` (7517) against a full 9,000-body army before shipping, or every drone player hits the cap of 1.5 within a minute. This is a tuning step the Keeper skipped.

### 2.4 Flagship timing (B). **REWORK the rework: it is a nerf in disguise.**

The Keeper holds the flagship until the pool is at 60 percent or invTime 150. Three problems.
1. Moving the climax from invTime 57 to about 110-150 makes the opening easier. That is a nerf, labelled as timing.
2. "Fleet pool at 60 percent" is not a measure of how the player is doing. `G.fleet` drains when hulls *spawn* (`doWave`, `doSkyfall`), not when they die. So the flagship arrives on the wave clock, not on the player's performance. At General (fleetMax 491) after a 98-body skyfall the pool is about 393, so 60 percent (295) falls in 2-3 waves, about invTime 110.
3. The kill takes `round(fleetMax * .25)` from the pool (8830). If the pool is already low, that shortcut ends the invasion. A late flagship turns into a victory button.

*What I accept from the Keeper:* the flagship does arrive before the fight has a shape, and a forecast mark is a good idea. *Counter-proposal:* keep the arrival at about 57, add the Keeper's 8-game-second ground and minimap tell and a banner at about invTime 49, and let the flagship's escort arrive on the existing clock. That delivers the tension the President loves (the countdown) without softening the mid-game.

### 2.5 Glass rework (I). **REWORK the rework: remove the buffs with no evidence.**

Glass really does land troops against its tip. I agree the fix is real. But the Keeper's package is:
- Remove the landings, the 3 shield generators and the 48-interceptor screen. That is a **nerf to Apocalypse**, the hardest standard difficulty.
- Then buy it back with "orbital cadence x1.5" and "a second annihilator". The second annihilator already exists (fact-check #5). The 1.5x cadence has no measurement behind it. Glass already runs a faster cadence than invasion (`orbT` 0.1 against 0.14, 8311).

*Counter-proposal:* in `phase3Skyfall`, when `it.glass`, skip the ground zones and the shield generators but **keep the interceptor screen** (it is air, and the tip says "no landing", not "no fleet"). Do not add the cadence buff until someone has measured glass wins. Also set `fleetMax` to 0 only after checking `withdrawThreshold` (7480) and the `fleetMax || 1e9` clamp at 7496. Both work with 0, but the Keeper did not check them.

### 2.6 Annihilator in the wave pool and as the answer to space reach (B, top-5 implicit). **REJECT as written.**

At weight 0.5 against leviathan 1, hive 1, bombarder 1 (7041), the Annihilator is 12.5 percent of boss picks. A wave brings 2 or 3 bosses, so about one landing in four after invTime 150 brings one. The Keeper names the answer as "the player's rods and rails". But the whole point of the existing `bMul` guard (7041 comment) is that the space-tier boss does not show before the player has any anti-orbital answer. The Keeper drops that guard for the one boss that glasses a city (-12 stability a city, 8373). A ground-only or air-only army has no answer to a boss that hangs at `SPACE_Y()*.5`.

It also contradicts the Keeper's own section J. There the paper says merge `counterBias` and keep "the same effects", and the `spaceReach` read there is "hold space bosses back" (6990, 7269, and the in-game manual at line 816). Section B says replace holding back with a test. Both cannot be true.

*Counter-proposal:* gate an annihilator pick on `G.enemyIntel.norm.spaceReach >= .8` (the read already exists, 7254). That is the "answer to a named strength" the President wants, and it only comes for players who built the thing it tests. Update the manual line.

---

## 3. Defend what the Keeper cuts or trims

- **`harvester`: concede the cut, fix the plan.** It is a duplicate of the Breacher, the label is missing, and the silent `else` fallback (7130) is a real trap. But the Keeper's "MERGE into breacher" is not a merge: there is nothing to carry over. And the reference list is incomplete. It misses line 10768 (`e.boss || e.harvester` arrival banner and the `'AUTODRONE HARVESTER'` name) and the producer comment at 10817. Since it appears about 5 times a match (fact-check #9), removing it quietly lowers anchored-producer pressure. Replace its air-pick weight with a Breacher share, so the cut is not a nerf. Make the `else` throw a loud `console.warn` and fall back to `drone`.
- **Earthbreaker: do not add tier scaling.** The Keeper wants quake damage to buried buildings to "scale with the building's tier". It already does: `b.ug ? Math.max(55, b.maxHp * .5) : 16` (10904). Every quake takes half the max HP of every buried building within 320 px, every 4-7 game-seconds. That is two quakes to kill anything buried. Adding tier scaling is a buff on top of a unit that already guts the abyssal layer. The telegraph ring is fine and costs the player nothing. The stability fix waits on v4.18.
- **Annihilator reach.** I agree it is the boss General players never see. I defend giving it a role, but through the read (2.6), not a flat weight.

---

## 4. Prosecute the KEEPs

- **`counterBias` / `scanEnemyIntel`: the Keeper calls it MERGE, but it is a UI change.** The six reads fire with any army size, at any strength, every 45 game-seconds (7227). Fear needs a band to fire at all. If the merge puts adaptation behind Fear's bands and its 90-game-second gap, a small player stops being read, and that is an enemy nerf on the weakest players. The Keeper's own text says "keep the six reads, same effects", so the merge is just "show them on the panel". Re-label it UPGRADE (surface it). The dead fields (`.fx`, `delaySpaceSupers`) are a clean CUT. And the Keeper's claim that the reads are never shown is only half right: each read already raises its own banner naming the answer (`LINES`, 7276-7283) and the manual explains them (816).
- **Low-weight hulls listed as KEEP: frigate (2), jammer (3), whistler (3), harvester (1) of 111.** The Keeper praises the lessons they teach ("guns and lasers answer it"). A lesson that appears 2.7 percent of picks is not a lesson. Either give the `counterBias` read real teeth (the `robotic` read doubles jammers, but 3 x 2 is still 5 percent), or accept they are flavour. The Keeper should have asked.
- **Alarm Panel in prep (H).** Fear is sampled in prep and owed bands do accrue, so I agree a number belongs there. But the new "THE FLEET READS" block would be empty in prep: `dmgByFam` is zero until there is combat, and `fearAxes` needs `tot > 400` (7552) before it names a family. What prep *can* show is air count, aura clusters and the buried share. Also be careful about naming the exact threshold ("within 15 percent of its threshold"). That turns the plan into a number to game: keep kinetic at 44 percent and the Basalt never comes. Show the family and share, not the line. The better explanation of the plan is a **named answer and a countdown the moment the fleet picks it**, which the code has (`f.inv`, banner at `fearSchedule` end) but not early enough to act.
- **Fear chip and panel text.** Keeper is right. Also check line 871 and 7780 say the same sentence: both need a rewrite.
- **Intent text lives in three places.** `INTENT.tip` (6576-6599), `DIFF_DESC` (13136) and the scenario summary (14306-14314) all describe the same intents, and all three say "no landing" for glass (14308 even prints `NO LANDING — pure orbital glassing`). Extinction's `DIFF_DESC` is also all-caps with a warning glyph. The Keeper fixes the `INTENT.tip` only. One source of intent text would fix all three.
- **Custom scenario fix (I).** The Keeper's rule, flagship when `it.fleetMul >= 1`, would give every default custom scenario a 9,000 HP, 3,000-shield flagship. The editor's fleet slider defaults to 1.0 (line 750) and has no flagship toggle. Add a toggle ("Fleet flagship") instead. The wall of five is fine on `it.bombard > 0 || it.orbital > 0`.

---

## 5. What the Keeper missed

1. **The scaling spine is never audited.** `t = G.diff * (1 + invTime/70)` (spawnEnemy, 7055) drives every hull's HP and Fear grant (`tt`, 7557). It is linear and unbounded: at invTime 700 every hull is 11x diff. The President wants the enemy overwhelming, so this is the dial that delivers it, and it deserves an audit line: is linear right, and does it interact with the flank snowball (`ESC.SNOWBALL_MAX_MULT 2.5`, a hard cap on the enemy side)?
2. **The stability channels are broader than the Keeper says** (fact-check #1). The dive impact at 10971 is the largest one and it works with no hit. v4.18 Stability Armour has to reach it. Add the dives to the Keeper's list of "separate channels".
3. **No intent gate on Fear.** `fearSchedule` and `tickFear` have no check on `G.intent` or the baby-fleet tutorial (`curIntent`, 6645). A recon probe player ("no orbital bombardment", tip 6576) can still draw a Siege Station at band 4. This needs a decision: Fear on recon, or no.
4. **The Walls only ever read the top family.** `norm['fam:' + topF]` is set for one family only, and only at share 45 percent or more (7552). Two near-equal families give no Wall for either. A split army is immune. That is a specialisation reward and fits the tenet, but it should be a stated rule and shown on the panel.
5. **`fearOnKill` and `firstSight('wall:...')` (7589-7591).** The cinematic first-sight beat for each Wall is real player-facing theatre and is not in the audit.
6. **The Keeper's header says "17 hulls".** Section A lists 22 hull entries.
7. **Intent text, again:** the in-game manual (line 816 region) documents the `counterBias` reads and the "hold off" behaviour. Any change to adaptation needs a manual edit. The Keeper lists no text edits for it.

---

## 6. Adversary's top 5

1. **"Answers scale with the axis" breaks the rule. REJECT pod count and tax scaling.** At 6 pods the Flak Belt already one-pulses every small aircraft in a 350 px column (49 per pod at invTime 100 against 38-95 HP). Four times the pods widens the kill band from about 800 to about 2,100 px, and a bigger belt for a bigger air force makes the existing air army worthless. Scale toughness and reach, never hull count or per-unit damage.
2. **The returning Siege Station with IC x0.65 and cap -20 is a tax on growth.** It is a nerf and a cap on the player, it has no answer for a player with no space reach, and its doubled reward is a farm loop. Leave the debuff at x0.85 and -8. Make any second station tougher, not costlier to you. Also note band 4 is already first in line at invTime 20 for a prep boomer.
3. **The flagship move and the glass rework are nerfs and unmeasured buffs.** Hold-until-60-percent is on the spawn clock, not on the player, so it softens the mid-game and turns a late flagship kill into a victory shortcut. Glass's "second annihilator" already exists (6585), and the cadence buff has no evidence. Keep the arrival at about 57 and add the tell. Drop the landings and shield gens from glass, keep its interceptor screen.
4. **"MERGE counterBias into Fear" is mislabelled and risky.** The reads work at any army size and Fear does not. A real merge nerfs the enemy against small players; the harmless version is just "show it on the panel". It also contradicts the Keeper's own annihilator change, which scraps the `spaceReach` hold-back that the manual (816) promises.
5. **The stability claim is false, and v4.18 will build on it.** Earthbreaker is not the only direct writer: bombardment pods and drone dives subtract 2.5 and 1.2 on impact (10971), whistlers 1.5 (10913), cities more. There is no shared loss function to route through. Scope Stability Armour from the 11 raw writes, and do not "reroute" the earthbreaker alone.

*What I concede in full:* the glass-lands-troops bug, Decap's ignored capital (centre the three zones on the capital), the 6-game-second first forecast, the game-unit seconds everywhere, the dead fields, the harvester cut (with the fuller reference list), the Ifrigate magazine (one `PD_SAT` line), swarm-aware army value (with a `BASE_A` re-check), and the rolling family window. The Thornback is fine as it is.
