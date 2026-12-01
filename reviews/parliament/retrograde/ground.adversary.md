# Seat 8: GROUND. The Adversary's paper

*I attacked the Keeper's paper (`ground.md`) against `title.html` (14,804 lines, v4.16.0), `ROADMAP.md` and the brief. Every line number below is what I found by grep today. Read-only. Nothing else was edited.*

The Keeper's paper is careful and mostly right about the small things. It is wrong about the two things it ranks highest. The garrison budget is not 0 in a real game. The armour change is not a clean fix. Several "broken" items (pin has no visual, `breachTarget` is dead) are already working. Several of the Keeper's buffs are power creep with no enemy answer, and one answer the Keeper gives is false.

---

## 1. Fact-check

Marks: TRUE, FALSE, PARTLY. Line numbers in the Keeper's paper drift by 1-4 lines in many places; I list the real line when it matters.

### The two claims the President asked me to test

**A. "The armour cliff at L5841-5842." TRUE in substance, wrong lines.**
The code is at **L5845-5846**:
`const eff = Math.max(1, dmg * (fragile ? HIT_BUFF * (rawArmor < 4 ? 2.7 : 1.9) : 1) - armor)`, with `HIT_BUFF = 1.3`, and `armor = rawArmor x (1 + G.mult.armor) x 0.55` (L5842-5844).
Numbers (no armour research, so `G.mult.armor` = 0), damage taken per hit:

| Hit damage | Armour 2 | Armour 3 | Armour 4 | Armour 8 |
|---|---|---|---|---|
| 10 | 34.0 | 33.5 | 22.5 | 20.3 |
| 20 | 69.1 | 68.6 | 47.2 | 45.0 |
| 40 | 139.3 | 138.8 | 96.6 | 94.4 |

So armour 3 to armour 4 is a step of 30% to 33% less damage. The Keeper's "42%" is the raw multiplier ratio (3.51 / 2.47 = 1.42). After armour is subtracted the jump in damage taken is 44% to 49%. The cliff is real.

The claim is true. What the Keeper does with it is not (see section 4, item 1).

**B. "Garrison budget of 0 at L4437." FALSE for any normal game.**
- `garrisonCap()` is at **L4438** (L4437 is the upkeep constant). It sums `garrisonCap` over buildings: only `garrstock` (+20, L4041) and `fortresshq` (+12, L4096) have the field.
- A new game calls `seedInheritedNation()` (defined L4188, called **L4265**, unconditional). It pre-places `START_STOCKPILES_PER_CITY = 2` Garrison Stockpiles per city, +1 for a megacity (L4185, L4194-4195). `newGame` seeds `nCity = 7` (L4248).
- So the opening cap is at least 7 x 2 x 20 = **280 weight**, not 0. The HUD cell reads `0/0` only after the player has lost every Stockpile (they sit in city footprints).
- Opening demand is tiny. About 8 Factories (one per city plus the capital's) at 3 garrisoners of weight 1, plus 2 Bunkers, is roughly 26 weight. The cap is about 10x slack.
- `preBuild` makes buildings with `done` undefined, which `garrisonCap()` counts (`b.done !== false`).

The Keeper's first top-5 item and the whole "garrison economy" rework are built on a false premise. The Barracks text and the "GARRISON IS FREE" tip (L14154, TRUE as quoted) are not lying to a normal player.

### Other claims, checked

| Claim | Verdict | Real answer |
|---|---|---|
| "Six are static: Hailstorm, Aegis-AA, Lance, the Pylon" | FALSE | Four. `speed: 0` on `aa`, `sam`, `railgun`, `psibeam` only (L3799, L3802, L3803, L3909). |
| "Infantry... the most expensive MP unit on the field" | FALSE | Mammoth 30 and Titan 30 are higher; capitals are 45-70. Infantry is 28. Real MP spent per unit is `d.mp x 1.7` (`queueUnit`, L5266), so Infantry is about 48. |
| MBT/Goliath/other "needs research" framing: "the Tempest... a researched unit"; "Goliath is the research-only path" | FALSE | `rocketry`, `metals`, `kinetics`, `avionics`, `navalpwr`, `orbital` are all **pre-unlocked** in `newGame` (L4210). The Tempest, SAM, Goliath and Lance need no research at all. |
| "Tempest is strictly beaten by the Hydra in every column" | FALSE | Tempest is cheaper (190 IC / 12 MP vs 210 IC / 14 MP). It loses on hp (50 vs 70), armour (2 vs 3), range (720 vs 820) and dps (12 vs 17.8). Not "every column". |
| "Mammoth: hp 340 vs 230 per about the same IC" | FALSE | 340 IC vs 230 IC. Per IC they are equal (about 1.0 hp/IC, about 0.048 dps/IC each). |
| "`breachTarget()` (L7613) is never called... the shell's breach hit on anchored bosses and Fear Walls is described but never used" | FALSE | It is called at **L11279**: `hurt(t, p.dmg ... * (p.br && t.kind && breachTarget(t) ? LN.BREACH_MUL : 1) ...)` on every direct hit. The breach works on anchored breachers, harvesters, bosses, Walls and domes. The Mammoth ds is accurate. |
| "Pin: grep finds no draw code for `_pinT`" | FALSE | **L11525** draws "a steady pin bar and arrow under a pinned ground enemy" in amber `#ffb454`. Pin is already visible. |
| "`G._ln` is never created" | TRUE | `_ln` appears only at L5807, L7612, L7652, all behind `if (G._ln)`. Never assigned. The counters never run. |
| "`forecastLZ.n` is stored and never read" | TRUE | Only written at L7006. |
| "Hammer... enemy answer: the +25% damage lasts only while it marches" | FALSE | Damage is keyed to `u.hamT > 0` (L10331), not `u.hamGo`. Contact clears `hamGo` (L9986) but `hamT` keeps counting. The +25% runs the full 45 game-seconds after contact. |
| Hammer reach numbers (MBT 1,030, Goliath 560, Mammoth 470, Colossus 655, Titan 1,120, capitals 280) | TRUE | Speed x 1.3 x 1.6 x 45 matches. Omitted: Shapeshifter research sets `G.infFast`, x1.6 ground speed (L12332), so reach can be 1.6x higher. |
| `HAM_KEYS` lacks Titan, Veteran, Shapeshifter | TRUE | L7003. |
| "TEL: nothing in the movement code excludes launchers" | TRUE | `launcher` is not read in the movement loop; idle advance is gated at **L10249** (not 10251) by `d.speed > 0 && d.weapon && d.weapon !== 'none'`. TEL has speed 4 and a tracer gun (L3812). |
| "Per-building top-up counts every garrisoner of the same key within 220 px" | TRUE | L8238 (Keeper says 8237). Also the same pool at L8276 (mobile garrison) and a 120 px version for Works (L8258). |
| "Factory tank counts weight 1, Garrison Factory tank counts 3" | TRUE | L4008 has no `weight` (so 1); L4042 has `weight: 3`. |
| "Set the Factory's garrison weight per key (tank 2, inf 1, aa 1) via the `keys` weights" | FALSE | The code reads one `g.weight` for the whole building (`gw = g.weight || 1`, L8234, L4560). There are no per-key weights. This is not a one-number change. |
| Emplacement spawn gated by `G.buildings.length < 170` | TRUE | L10300. Emplacements are pushed into `G.buildings` (`deployEmplacement`, L5196-5200), so they count against the gate. |
| "x0.5 x0.5... no evidence recorded" | PARTLY | The nerf is a recorded designer decision: ROADMAP "v3.36.0... halved the FREE auto-emplacement rate+damage" and "RESOLVED (emplacement question): nerf the FREE auto-emplacements only". The comment at L5183-5187 states the reason (an unbeatable wall). It is not numeric proof, but it is not "no evidence". |
| "Entrenchment tip says 'up to 60%'... only bunkers and economic blocks give 60" | PARTLY | The tip (L12654) says "up to", which is literally true. The numbers 40/50/60 are right (L5849 area, `fortBonusAt` L5174). It is a text gap, not a bug. |
| Rail redeploy: "idle ground units with two or more hubs in range" | PARTLY | The unit must be within **150 px** of a hub, two hubs must exist anywhere, and the front hub must be within 700 px of an enemy and more than 500 px away (L10323-10325). Much narrower than described. |
| "Idle advance... 1.3x at L10251-10279", retreat consts, Ranged Hold consts | TRUE | Consts at L5417-5445 match. Idle advance starts L10249. |
| `isMechanical` "not dead" | TRUE | L5271 reads it. (Dead-weight item 3 is not dead weight; remove it from that list.) |
| Garrison upkeep `0.12` per weight | TRUE | L4437, L8110. |
| 24 ground defs | TRUE | Counted. |
| Curtain Wall numbers, `BREAKER_WALLS` 8, upkeep 0.5 IC per minute | TRUE | L4037, L7597, L7679. |
| Veteran Guard "missing from the Hammer list" | TRUE | But the Hammer is "idle heavy armour" (L7002). Veteran (hp 140, armour 12) is line infantry. See section 4. |
| Cellars Infantry-only | TRUE | `u.key !== 'inf'` at L7620 (`cellarEnter` L7619). The Keeper's optional "hp<100 infantry" rule would not include Veteran (hp 140) although the Keeper lists it. |
| "Upkeep of ground capitals comes from income (L8110)" | TRUE | |
| ROADMAP "L454-463 records the designer rejecting the abstract ceiling" | TRUE | And it says more than the Keeper used; see section 4, item 2. |

### Things the Keeper never counted

- `G.regVolleys` is incremented (L5752) and never read. Dead counter, same family as `_ln`.
- City militia (`cityRecruit`, L4364-4378) spends the same `G.garrCap` budget. The Keeper never mentions it.

---

## 2. Defend: what the Keeper CUTs

The Keeper cuts one thing.

### Mobilization Hub: agree with the cut, for a better reason.
The Keeper's reason ("a Garrison Factory aura without the tanks") is weak. The real reason is in ROADMAP (v3.85 WORKS-AS-AURA entry): the designer called the `garrSpd` aura "+80% garrison reinforce rate means nothing", and the GARRISON REWORK spec (L454-463) says retire the `garrSpd` auras. The fill timer is 22 s per building (L8235), so +80% saves 10 seconds on a free trickle. That stat helps nobody.

Two corrections to the Cut notes:
- `mobhub` has exactly **one** reference in the file (L4043). The build bar builds from `BUILD_DEFS`. The cut is trivial.
- "Keep the key as an alias for old saves": ROADMAP (SIEGE A SAVED DEFENSE entry) states the game "is currently session-only" with no save system. There are no old saves. Drop the alias.
- But I do not accept the Keeper's "merge into Garrison Factory with radius 340". That keeps a dead stat alive. Cut the Hub, and cut the `garrSpd` effect on the Factory too, unless the ROADMAP spec is built (see section 4, item 2).

### Nothing else is cut. That is itself a finding.
The Keeper KEEPs 17 of 24 units. I think two earn a hard look (Tempest, TEL) and the Keeper's REWORKs for them are wrong (section 4).

---

## 3. Prosecute: KEEPs that are stale, invisible or break a law

### Railgun "Lance": KEEP is wrong in spirit.
The Keeper praises it as "the one place a strategic resource is a hard gate that the player feels". The brief (rule 6) and the President's own list say the opposite: *strategic resources barely used... intended fix: make them grant bonuses rather than act as requirements.* The Lance needs a Steel deposit (`srReq: 'steel'`, L3803). A hard gate that the President has already called the wrong design is not a virtue. Verdict: REWORK. Keep Steel's -18% ground cost (`srMult`, L4440) as the bonus. Make the Lance buildable without a deposit, with Steel giving it a real edge (for example +15% damage while a Steel Extractor stands). That is a bonus, not a gate.

### Hailstorm and Aegis-AA: the weight problem is real and unaddressed.
Both are static turrets that cost 1 army weight each (hp 65 and 55, under the 180 threshold in `deriveWeight`, L4423-4431). A Bunker costs 0 cap and has a gun. The Keeper notes this in a sentence and gives no verdict. The Line is one-dimensional, and a static ground gun is a building that bills the army cap. Verdict: REWORK. Give the static ground defs `wt: 0.5`, or let them count against the garrison track. This is not a nerf and no enemy answer is needed (it is a cost cut for a cheap unit).

### Registered Targets: KEEP is fine, but the Keeper's "invisible" claim is half wrong.
`regVolleys` (L5752) exists and nothing reads it. The fix is one line, the same one-line fix as `_ln`. Agree with adding the "REGISTERED" float text.

### Auto-emplacements (spawn gate) and the TEL: the Keeper found real defects. See section 4 for the fixes.

### Shock Troopers: the Keeper KEEPs the unit, then nerfs it.
See section 4, item 5.

### The Hammer: UPGRADE is the wrong verb.
The Hammer is a +60% speed and +25% damage buff for 45 game-seconds, handed out every wave to any idle armour. Reading `dfDispatch` (L7007), it also skips any unit with `fort > 0` (any unit standing in a building footprint, which is most of a built-up line). So the buff mostly goes to the field units, which is where the Keeper wants it. It is a good system with a real flaw (reach). It is not a system that needs to be bigger.

---

## 4. Test the tenet: power creep and nerfs in disguise

### 1. The armour "ramp" (Keeper's top-5 item 2). Do not ship it as written.

The Keeper's claim: "This is not a power buff, it removes a cliff." Tested:

- **It is a global durability change, to both sides.** `_hurtCore` serves every non-building, non-city target (`fragile`, L5845), including every enemy. ROADMAP records the designer's ruling on exactly this: the "Lethality: most units die in 1-2 hits" item was **REVERSED, "do NOT build"**, because *fast deaths favor the side with MORE guns = the PLAYER*, and ends with "Leave `hurt()` durability AS-IS". The ramp makes light units tougher on both sides. That reverses a recorded designer decision without saying so.
- **It nerfs the player's guns against the enemy's bulk.** Enemy kinds under armour 4 (L7060-7110): drone 1, interceptor 1, whistler 1, lasersat 1, gunship 2, strikewing 2, raider 2, jammer 2, railsat 2, hijacker 3, escortfighter 3. With `K = max(1.9, 2.7 - 0.2a)`:
  - armour 1: x2.5 vs x2.7, **7% less** damage taken;
  - armour 2: x2.3, **15% less**;
  - armour 3: x2.1, **22% less**.
  Armour 0 (bombpod, decoy, shockwave) is unchanged. That is a hidden nerf to the player's firepower against the main enemy line, with no enemy answer named. The Keeper admits "the fleet's own light units get a little tougher" and moves on.
- **It does not do what the Keeper wants for the units the Keeper names.** Infantry is one squad of 30 hp (`d.hp x 0.66`, L4727) over 3 bodies (about 10 hp each, L4753 `mhp`). A 10-damage hit does 34.0 to armour 2 today and 28.8 with the ramp. Both kill a body. A Clone is one body of 22 hp (34 x 0.66), so any hit of 7 or more kills it today and under the ramp. Hydra (hp 46) is one-shot by a 14-damage hit today (47.5) and survives it with the ramp (36.6), but dies to a 17.6-damage hit either way. The change moves a threshold by a few points of damage on a few units, and moves every enemy drone by 7-22%.
- **The Keeper's own Infantry entry contradicts itself.** "Raise infantry armour 2 to 4 only through the smoothing... not a stat bump." The smoothing does not raise armour; it changes a multiplier. Armour stays 2.
- **The numbers need a sim, not an argument.** Verdict: **HOLD.** If the President wants it, ask for an A/B headless run on identical seeds (kills per minute, losses at wave 10) before it ships, and hand it to the `systems` seat as the Keeper said. Do not list it as a ground "fix".

### 2. "Turn garrison on by default" (Keeper's top-5 item 1). Wrong target, and it fights the designer's spec.

- The cap is not 0 (section 1B). The proposed "base 12" is **lower** than the 280 a real game starts with. Read literally it is a regression in the new-game cap.
- The designer's recorded spec (ROADMAP, "GARRISON REWORK — CORRECTED SPEC", L454-463): *"build garrison factories WITH UPKEEP, and they automatically fill nearby garrisons, THEN they fill storages... The anti-spam lever is UPKEEP on the factories, NOT a weight cap... Likely retire/repurpose the `garrisonCap` weight-budget ceiling, the `garrSpd` fill-rate auras."* The Keeper cites this, then proposes to **keep** the ceiling, **keep** Garrison Factory with its fill-speed aura, and **keep** Stockpiles as a "bonus". That is the thing the designer said was built wrong. `garrfactory` today has no upkeep field (L4042).
- Per the tenet, a hard global weight cap is a stacking cap. The tenet says to replace caps with a real cost. The real cost already exists: 0.12 IC/s per weight (L4437). The cap on top of it is the extra.
- What survives from the Keeper's item: the **shared 220 px count is a real bug** (section 1). Fix it with `garrHome === b`. Its reach is wider than the Keeper says: Barracks, Bunker, Ammunition Depot (`inf`, `aa`, n 2), War Academy (`inf`, n 1) and Fortress HQ all share one pool per key within 220 px, so in a fortress cluster a Bunker never gets its rifleman once a Barracks has filled three. That is the strong version of the finding, and the Keeper missed three of the five buildings.
- Hook, do not rebuild: the HELD "Arm the Population" and the Corporate Charter touch city militia and garrisons. City militia (L4378) spends this budget. Any change must name that hook and leave the design to the President.

### 3. The Hammer changes (Keeper's top-5 item 3).

- Change (a) `hamT = min(HAM_MAX x 2, ...)` **doubles the length of the +25% damage buff** (damage reads `hamT`, L10331), up to 90 game-seconds. The Keeper's answer ("the +25% damage lasts only while it marches") is false (section 1). So this is a buff with no enemy answer, applied to every idle heavy unit every wave. Fix: split the two timers. Use a separate march timer for the rush, and cap the damage window at the current 45 s, ending at first contact plus a short tail (for example 10 s).
- Change (c) adds the Titan: a 1,300-hp, 210-damage plasma siege cannon (L3907) at +25% damage and +60% speed. "Enemy answer: none needed" fails the brief's own rule (every buff names the enemy's answer). Name one, for example that a marching Titan has no dig-in (L10296 already drains `entr` at 0.6/s) and the drop zone is announced 10 s ahead (`DF.LEAD`). Without that, drop the Titan from this change and ship only the visibility.
- Change "let garrisoned heavies within 900 px join": units with `fort > 0` are the ones standing in your fortified line. Pulling them off it is exactly the "leave the Line" that the Keeper's Entrenchment entry warns about. Reject.
- Visibility (toast "N heavy units marching", a trail): agree. This is the good part of the item. `forecastLZ.n` is already computed (L7006).

### 4. Auto-emplacements (Keeper's top-5 item 5): a double buff on the thing the designer called the real problem.

- The Keeper finds a genuine defect: the 170 gate silently stops the feature. Count the start: cities seed about 7 x (2 Stockpiles + 1 Factory) + 3 Silos + capital buildings + 6 SAM + 6 Housing + 2 Bunkers, about **45-55 buildings**, plus emplacements. Mass Radars and Depots (the intended stacking) pass 170 in a normal game. The gate is a silent cap. I agree with that diagnosis.
- But the Keeper's fix removes the cap **and** raises damage 0.5 to 0.7 (+40%) together. The ROADMAP ruling: "The real problem was never durability, it was the free auto-emplacement wall." Lifting the cap makes the wall infinite; +40% damage makes it harder. Two buffs, no enemy answer beyond "splash", on the one system the designer wrote "unbeatable" about. Split it: lift the gate (replace with a separate emplacement count; 300-400 with oldest-first cull is reasonable), **keep damage at 0.5/0.5**, and only revisit the multiplier after a headless playtest shows the wall losing.
- The 400 figure is called "the real perf limit" with no measurement. State it as a guess.
- Also: an emplacement counts as a fortification for the unit that raised it (it is in `G.buildings`, `fortBonusAt` L5174-5181). So uncapped emplacements also raise dig-in speed (0.26/s vs 0.11/s) and cover (50% vs 40%) for every unit near one. That compounds. Name it.

### 5. Tempest rework (Keeper's top-5 item 4).

- The premise is false: the Tempest is cheaper and needs no research (section 1).
- The new numbers: 8 rockets x 9 = 72 per 4.5 s = dps 16, range 900, at 190 IC / 12 MP. The Hydra is 210 IC / 14 MP, dps 17.8, range 820. The reworked Tempest has **more range, almost the same dps, lower cost**. Only hp (50 vs 70) and armour (2 vs 3) are worse. It becomes the better unit, not a different one. That is +33% dps and +25% range on a unit that is already the cheapest artillery (and can be built from the first second).
- "Enemy answer: the fleet's pelter ground artillery already out-ranges nothing here" is not an answer. The enemy Pelter is hp 55t, armour 4, speed 6 (L7069 area). It is a target, not an answer.
- What the President actually has is an artillery family where the three units differ by price and building. Differentiate by **role**, not by raw stats: Tempest = anti-ground saturation (current), Hydra = anti-air-capable cheap ripple. Or leave the Tempest alone and fix its text. Verdict: **KEEP, fix text.** If the President wants a rework, ask for the enemy answer first (a real one: for example "the enemy's armoured landers shrug it off because armour 2 rockets bounce", which is not in the code).

### 6. Shock Troopers: a nerf in disguise.
"Do not nerf Shock... IC 60 to 80" is a **33% cost increase**. That is a nerf. The Keeper's rule is "nerf only when blatantly overpowered with proof". The proof here is a table (Shock beats Infantry in cost, hp, speed, MP), which shows Infantry is weak, not that Shock is blatant. The "dig-in is theirs" sentence means nothing: every ground unit digs in (L10293-10301). Verdict: **leave Shock at 60 IC.** Fix Infantry instead. Real numbers: Infantry is one 30-hp unit for 100 IC and about 48 MP. A Shock is 46 hp for 60 IC and about 15 MP, in groups of 6. Infantry has pin, AT/AA and the cellar; it needs to be worth ~100 IC. Options that are buffs with an enemy answer: Infantry body hp up (they die to splash, which the fleet has), or the squad grows from 3 to 4 bodies (L4585; the perf comment at L4577 says 3 was chosen for performance, so that needs a perf check).

### 7. TEL: the Keeper's fix removes the unit's identity.
The TEL is a "transporter erector launcher" with `speed: 4` (L3812). "Mobile" is the point of it. Freezing it with `!d.launcher` (Keeper) makes it a worse Silo. The defect is real (it walks toward the enemy to within 168 px, L10249 `stop = rng * .7`) but the cure is the opposite direction: idle TELs should **fall back** from the nearest threat (reuse the retreat branch, `RETREAT_SPEED_FRAC`, L10262-10277) or space themselves from other launchers. That also makes the Keeper's own ROADMAP-backed idea (dispersal) real. Verdict: REWORK as "retreat from enemies", not "stay put".

### 8. Smaller power-creep items the Keeper called free
- **Cellars for every infantry key** (Keeper "optional upgrade"): Clone Battalions (28 IC) hide from the enemy's bunker-buster, the enemy's main answer to massed ground. "A hub is a building" is the answer the Keeper gives, but cellars only exist because there is a hub, so the Keeper's own answer is already the cost. It is acceptable only if the shelter set stays `inf` plus `shock`. Do not list Veteran (hp 140, armour 12), which does not need the shelter.
- **Uranium "AP slug" x1.25 vs armour on Mammoth and Goliath** (Keeper, missed chains 1): this is a buff to the two armoured line units against armoured targets, and the Matrix already gives kinetic only x0.5 vs armour class (`DMG_MATRIX.kinetic.armor`, L5788). It is a real specialisation, and the answer is "light targets". Accept as a bonus, but state the numbers (x1.25 on armour class only) and tie it to a building the enemy can hit (the Enrichment plant).
- **+25% pin boost for any enemy halted at a Curtain Wall** (missed chains 5): the pin already gives x1.25 from shell/rail/bomb/rocket. A wall plus pin stacks to x1.56 (they multiply in `dealDamage`, L5807, then the latch mark x1.15). Name the stack. The Rampart Breaker is the answer already, but it only spawns at 8 or more walls, so a player with 7 walls has no answer. Say so.

---

## 5. What the Keeper missed

### Items in the domain never audited
1. **City militia** (`cityRecruit`, L4364-4378): free `inf` garrisoners from cities every 28 s (18 s for a megacity), gated by the same `G.garrCap`. It is a free ground unit source. Not mentioned.
2. **Five garrison buildings left out:** Cloning Facility (`clone` x2), Gene Facility (`shock` x1), Ammunition Depot (`inf`, `aa` x2), Battle-Droid Foundry (`android` x1), War Academy (`inf` x1), all with `garrison` blocks (L3990-4140 scan). Also **Avionics Works** (`garrAura` of `sam` on Airbases, a ground unit on an air building) was dropped from the Keeper's "Garrison Aura Works" entry. All five share the 220 px pool.
3. **Battlegroups:** `battlegroupFollowMove` (L4875-4880) moves followers at `max(30, d.speed)` x 1.4, so a battlegroup follower travels faster than its own unit def says (a speed-4 artillery follower moves at 42). It also skips the rail hop (`!u.bgLeader`, L10323). The Keeper's Hammer reach math and the "Ranged Hold" glass logic never mention that the grouped units on the field do not use the same movement rule. I could not confirm whether followers skip the Hammer (`dfDispatch` reads each unit, L7007); flag for the `systems` seat.
4. **Allied hire path for ground:** `ALLY_UPGRADE arty -> mlrs` is mentioned in passing; `resolveAllyKey` (L9179) means a change to a unit def silently changes what allies deliver. The Tempest rework would change every allied artillery contingent.
5. **Ground-unit weight** (`deriveWeight`, L4423-4431): hp thresholds produce Goliath 1.5 and Mammoth 2.0 but Shock 1.0 for a unit that outruns both. The cap, not IC, is what decides a mass army. The Keeper never ties weight to any verdict. In particular, an MBT (hp 110) and a Combat Android (hp 150) both weigh 1, a Goliath (230) weighs 1.5, and a Mammoth (340) weighs 2. The ground family has an unexamined cost axis.
6. **Manpower and the cap:** `armyCap()` reads `G.mp` (L4433). Spending MP to build a unit lowers `floor(mp / 25)` and so lowers the cap for a while. The Keeper's Infantry MP cut (28 to 20) is right for the wrong reason: it is not that "the cap starves" Infantry, it is that each Infantry order (about 48 MP) pulls the cap down by roughly 11 weight until MP regrows. This belongs to the HELD army-cap design; name it as a hook, do not touch it.
7. **Dead counters:** `G.regVolleys` (section 1) and `LN.RAM_CD`'s sibling `rams` in `_ln`.
8. **The HELD hooks the Keeper did not name:** Arm the Population (city militia and garrison), the Corporate Charter, the Nerve (retreat and morale, touching "Retreat when outgunned"), the army cap / training (ground weights above). v4.18 Deadman Charge, Overload and Scorch orders will all act on idle ground units; none of the Keeper's entrenchment, Hammer or retreat verdicts say how they meet those orders.

### Things the Keeper rated KEEP that need a number
- Land Dreadnought, War Colossus, Mobile Fortress: the Keeper says "KEEP" three times and gives no cap or IC check. Their upkeep (13, 16, 12 IC/s) is the only brake. With `armyCap` x6 and `wt` 4-6 each they are fine, but the Keeper cites no number for the "rich player scales up" claim.
- Veteran Guard: "the research-free elite... a fair trade for manpower." At 150 IC / 22 MP (about 37 MP real) against a Cyborg at 200 IC / 8 MP (about 14 MP real), the Veteran needs a Veterans' Hall (190 IC / 75 MP) and the Cyborg needs one node. Fine. But it is also **missing from the Hammer** and the cellars and, more importantly, nothing in the Keeper's verdicts gives it a job. State one.

---

## 6. My top 5, where the Keeper and I disagree most

1. **Garrison "cap is 0" (Keeper's #1): I say FALSE and the rework is mostly wrong.** `seedInheritedNation` (L4188, called L4265) gives a real game at least 280 weight from the first second; the budget is not the problem. Keep one fix: the shared 220 px count (L8238, plus L8258 and L8276), which is wider than the Keeper thinks (five buildings share one `inf` pool). Do not add a "base 12". Do not keep the weight ceiling and the `garrSpd` auras that the designer's recorded spec says to retire. Verdict: **REWORK the count only; leave the budget for the designer's own spec.**
2. **Armour ramp (Keeper's #2): I say HOLD.** The cliff at L5845-5846 is real (30-33% less damage from armour 3 to 4). The cure is a global durability change on both sides that makes the enemy's drones, interceptors and gunships 7-22% tougher against the player's guns, reverses the designer's recorded "leave `hurt()` durability AS-IS", and does almost nothing for the infantry it is meant to help (bodies of about 10 hp die to any hit). Needs an A/B sim and the `systems` seat. Verdict: **HOLD, do not list as a ground fix.**
3. **Hammer (Keeper's #3): half good, half power creep.** Visibility (toast, trail, count) is good; do it. Doubling `hamT` doubles the +25% damage window because damage reads `hamT` (L10331), and the Keeper's stated answer ("only while it marches") is false. Titan has no named enemy answer. Garrisoned heavies leaving the Line is the opposite of the Line. Verdict: **UPGRADE visibility only; split the march timer from the damage timer; hold Titan until an answer is named.**
4. **Pin and breach "invisible/dead" (part of Keeper's #5): FALSE.** Pin is drawn at L11525; `breachTarget` is called at L11279. The only real fix is creating `G._ln` and `G.regVolleys` readers for the after-action report. Do not spend a build task on "drawing the pin". **And** the emplacement change pairs a cap removal with a +40% damage buff on the system the designer called the real problem. Split it: lift the silent gate, keep 0.5 x 0.5.
5. **Tempest, Shock, TEL (Keeper's #4 and the Shock entry): three wrong fixes.** Tempest: the premise is false (it is cheaper, and unlocked at start); the new numbers make it the better Hydra, so it is power creep. Shock: IC 60 to 80 is a 33% nerf with no proof; fix Infantry instead. TEL: freezing it deletes the "mobile" in mobile launcher; make it fall back from the front instead. Verdict: **KEEP Tempest (fix text), KEEP Shock at 60 IC, REWORK TEL toward retreat.**

*Where I agree with the Keeper: the armour cliff exists; the TEL does walk to the front; Titan is missing from the Hammer; pin and cellars and the Curtain Wall are good automatic systems; the Tempest and MBT ds lines need numbers; Mobilization Hub should go; the 170-building gate is a real silent cap. These are all true. The disagreement is about what to do about them.*
