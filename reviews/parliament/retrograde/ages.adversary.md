# Seat 1: AGES. The Adversary's paper

*I re-grepped every code claim in the Keeper's paper against `title.html` (14,804 lines, read-only). Where I say FALSE I give the real line. Where I could not prove a claim by reading code, I say UNVERIFIED. I did not run the game, so anything about feel or screen size is flagged as reasoning, not measurement.*

## Summary

The Keeper's text fixes are good and I back them. The Fusion card does lie, the chip is weak, and the dead flags are real. My fight is with the three new mechanics the Keeper adds. The SAM rung does not do what the Keeper says it does. The Hornet damage buff pushes the unit class the President called overpowered. The TEL buff hits the strike seat's turf and the enemy answer is a stretch. I also found five wrong or stale line claims and three things the Keeper never audited.

---

## 1. Fact-check

| # | Keeper's claim | Result |
|---|---|---|
| 1 | Fusion card says "Aircraft gain a higher ceiling" and no code gives it (line 4127, `airTopY` 1725) | TRUE. `airTopY()` returns `MESO_TOP()` (1725). `G.unlocked.fusion` is read only at 1734, 4170, 5287, 5313, 13367. |
| 2 | "`airspd` / `navalrng` are read in five places, never raised" (4877, 9965, 10342, 10363, 12337-12338) | TRUE. Also read at 13237 (`MULT_LABELS`), so it is six sites. Nothing in `RESEARCH` raises either. |
| 3 | "I found no aircraft code that reads `curEra()`" (neon section, comment at 1734) | **FALSE.** Line 11516 draws an engine glow on every non-low aircraft when `curEra() > 0`: teal at Fusion, blue at Space Age (`glow(px, u.y, d.s * 2.3, curEra() > 1 ? 'rgba(120,200,255,1)' : 'rgba(120,255,210,1)', .22)`). It is cosmetic, but it is the only visible Age change on aircraft. The Keeper's "stale comment" verdict is half right: the comment says "sleeker", the code gives a glow. |
| 4 | "The CUT comment at line 4165 says `hivemind` was a bare stat combo" | **FALSE line.** Line 4165 is `};`. The comment is at **4152**. The sibling comment for `massdrivers` / `voidengine` is at 4131 and says "invisible stat-stick leaves that never touched the world". |
| 5 | `applyEraUpgrades` "is called from `finishResearch` (line 5343)" | **FALSE line.** The call is at **5342**. Line 5343 is the plasma toast. |
| 6 | Fusion "gates 8 of the 10 tier-2 nodes (`resLocked`, lines 5287-5288)" | **FALSE count.** `resLocked` at 5287 gates every tier-2 node, all ten. The Keeper's own list of tier-2 nodes has ten names, and the gate is by tier, not by node. "8 of 10" has no source. |
| 7 | `AMPH_DS` "runs two sentences" (line 3926) | **FALSE.** It is one sentence with two em-dash asides. It still breaks the text rule (all caps, "Past the", a long run-on). The verdict stands, the count is wrong. |
| 8 | Hornet fix "dmg 31, rate 2.2 (a real +17% damage per second)" | **FALSE number.** 31 / 2.2 = 14.09. Base is 26 / 2.2 = 11.82. That is **+19.2%**. The +17% is the range gain (540 / 460 = +17.4%). The Keeper's own `ds` rewrite says "+17% range", so the card and the buff would disagree. |
| 9 | Hornet today is 11.8 vs 11.7 dps (3928, 3863) | TRUE. 26/2.2 = 11.82. 31/2.64 = 11.74. |
| 10 | `kamikaze: false` on the Hornet is a no-op | TRUE. The base `cdrone` (3863) has no such key. |
| 11 | Seven always-true flags at 4210, with user counts orbital 5, kinetics 4, rocketry 2, navalpwr 2, metals 1, mobilize 0, avionics 0 | TRUE. I counted `req: '<flag>'`: 5, 4, 2, 2, 1, 0, 0. |
| 12 | "The unit text still says '(req Heavy Alloys)' and '(req Kinetic Weapons)' (3798, 3803)" | TRUE for those two lines, but **under-counted.** The dead tails are far more than two. `(req Kinetic Weapons)` appears 3 times, `(req Naval Power)` 3, `(req Rocketry)` 2, `(req Orbital Ops)` 2, `(req Orbital Operations)` 1, `(req Heavy Alloys)` 1. About a dozen strings. |
| 13 | `G.res`, `resR`, `mult.res`, `econ.res` are an unread currency (4207, 4217, 8102-8108, 8125) | TRUE. `G.res` is written once (8125) and read nowhere. No building sets `econ.res`. `mult.res` is raised by nothing. Also `MULT_LABELS` has a `res: 'Research'` entry (13237), which the Keeper did not list. |
| 14 | `.cell.res` and `hRes` belong to the chip, not the currency (80, 872) | TRUE. `hRes` appears at 868, 872, 13521 only. Renaming ids is churn with no player gain. I would leave the ids and delete only the accrual. |
| 15 | Influence is `(2.0 + infBonus) × effStab/100 × momentum` (8157) and Fusion makes it x3.5 | TRUE. `infBonus` is added at 5339. 5 / 65% = 3.25 at start stability. |
| 16 | `em` raises manpower too (8108) | TRUE. `mpR *= (1 + G.mult.mp) * em`. |
| 17 | `ARMY_WEIGHT_MULT = 6` makes "+10 army cap" read as +60 (4416, 4433) | TRUE. But about five RESEARCH cards say "army cap" (grep of 4124-4165). Fixing only the Space Age card makes the others look wrong. The fix has to be global or none. |
| 18 | Rail launch: `railLaunch` set only with Space Age (4901), climb 560 vs 150 (10164) | TRUE. `noLaunch` (4897, 4075) TRUE. |
| 19 | Nothing reads `G.society === 'machine'`; the state only repaints (4171-4175) | TRUE. `society()` sets sky, tint and `G.society` and does nothing else. The event system could read it (`req.society`, 1123, comment 1111) but no event does. |
| 20 | Fear: industry axis is `0.33 x log2(gross / (24 x diff))`, Fusion +0.18, Space Age total +0.36 (7529) | TRUE for the formula (7517 `K_I .33`, `BASE_I 24`, 7529). Maths: .33 x log2(1.45) = .177, .33 x log2(2.15) = .364. But the axis is capped (`CAP_I 1.5`) and the input is smoothed, so the card number is a target nudge, not a guaranteed +0.2. UNVERIFIED how fast the smoothing moves it. |
| 21 | Amphibious code lets units ride `landY` over water (10281-10292), transport rules (5466-5468, 10061-10066), drowning (10302) | TRUE. |
| 22 | "Enemy gtank/gmech already ride the sea surface (line 10964)" | TRUE for the line (`e.y = landY(e.x) - e.s` for landed ground enemies). The Keeper's "sea hunters (the Walls)" have no line. UNVERIFIED. |
| 23 | SAM `ceil .60` (3802), Hailstorm `.64` (3799), Plasma Rotator `.60` (3937) | TRUE. Smaller ceil means higher reach, so the Rotator really out-reaches the Hailstorm. |
| 24 | Space Age "unlocks all nine tier-3 nodes" | TRUE. Nine nodes have `tier: 3`. |
| 25 | `info` is a prerequisite of six nodes | TRUE. |
| 26 | Ten minishield hulls with the listed shield values | TRUE. I checked destroyer 90, battlecruiser 150, cruiser 130, battleship 160, carrier 170, skypatrol 330, skydestroyer 450, skycruiser 610, skyrailgun 750, nanoforge 950. |
| 27 | Microrocket rung "I cannot verify the per-submunition count" | I can. `fire()` makes a `microrkt` carrier with `n: 6` (5534). The base Warthog is 48/3.52 = 13.6 dps. The rung is 35 per 4.4s per submunition and 6 submunitions, so about 47.7 if each carries `dmg`. UNVERIFIED that each submunition carries the full `dmg`, but the Keeper's "hidden nerf" worry is likely wrong, and the AirSea seat should confirm. |

Net: 5 wrong line or number claims (3, 4, 5, 6, 8), 2 under-counts (12, 17), and 1 prose miscount (7). None of them overturn a verdict except 3 and 8.

---

## 2. Prosecute: the new mechanics

### 2a. The Space Age SAM rung. REJECT as written.

The Keeper proposes `sam: { era: 'spaceage', ceil: .40, range: 700 }` and says SAMs then reach the thermosphere. Five problems.

1. **The ceiling is mostly decorative.** A shot needs both the ceiling and the range. The world is `H x 1.9` tall (1708-1709). The ground baseline is `worldH - H x .14` = 1.76 H (1711). The `.40` line sits at .76 H. So a SAM on the ground is **1.0 H** below that line. At a 900 px viewport that is 900 px of vertical distance against a range of 700. At 1080 px it is worse. The ceiling does not matter when range stops the rocket first. Today's `.60` line is already near the edge of range on large screens (.60 x 1.9 H = 1.14 H, so 0.62 H of climb against 620 range). So the real effect of the rung is "+80 px of range", which the Keeper separately labels a 13% reach buff. The text "Reaches the thermosphere" would be false on most screens. This is reasoning from lines 1708-1711 and 3802, not a measurement.
2. **It undoes a deliberate rule.** The comment at `weaponCeil` (5115-5130) says the thermosphere and exosphere "belong to railguns, satellites and other unlimited-reach hardware". The only things that live in the thermosphere are re-entry droppers on the way down. Line holds for every line enemy are at or below `MESO_Y` (7040-7100: drone, interceptor, bomber, strikewing, hive all hold at or below STRATO). The only enemies that hold above the thermosphere are the exosphere bosses and the bulwark (`SPACE_Y x .5` to `.92`). So the rung's only new targets are falling re-entry units, the very window the Space and Defense seats guard for railguns and orbital hardware. That is a power move against another seat's niche.
3. **It misses the SAM Battery.** The Keeper says "every SAM in the field" gets the new job. The DEF building `samsite` (4025, `ceil .60`, range 620) is in `BUILDINGS`, not `UPGRADES`, so `effDef` never touches it. Only the speed-0 ground unit `sam` changes. The player will see two SAMs with different reach and no reason.
4. **The enemy answer is not an answer.** The Keeper's answer is "exosphere platforms stay out of reach". They are out of reach today, with or without the rung. A buff must name what the enemy does *about the buff*. The real hook is in the code: the fleet reads the player's anti-orbital firepower as `spaceReach` (7238, 7254), and when that is dominant it holds space bosses back and lands more on the ground (6990, 7267). That fires only for `ceil === 0`, rail, or rod. A SAM at `.40` would not register as `spaceReach`, so the fleet would never respond to it. That is the opposite of an answer.
5. **The label would lie.** `ceilLabel` (12372) prints "up to stratosphere" for any ceil below .6 and "up to mesosphere" otherwise. A `.40` SAM would read "up to stratosphere". The label already misreads the bands (a `.56` Microrocket Battery is a thermosphere reach, not stratosphere). The Keeper never audited it.

**My counter-proposal.** Give Space Age its face on a unit that already reaches orbit, where the fleet already has a response. Re-arm the railgun "Lance" (`ceil` 0, range 1000, 3803): range 1000 to 1200 at Space Age, text "Mass-driver rails. Reaches any altitude." The enemy answer is real and in code: rail damage per second feeds `spaceReach` (7238), and the fleet delays its space-tier bosses and shifts to mass ground landings (6990). That also makes the Space Age rail launch story hang together (Space Age is the railgun age). I flag this as a proposal for the Space seat to confirm, not a tested number.

### 2b. The Hornet damage buff. REJECT the buff, KEEP the text fix.

- The President listed "air units overpowered, dirt cheap" as wrong. The Hornet is an air unit, and a `cdrone` swarm grows to 48 bodies (`nMax`, 4590), counts as weight .35 each (4425), and the Keeper's own text says the fleet's flak "already hunts" it. The Keeper buys +19% dps on top of **doubled hull HP** (30 to 60) for free. No cost rises.
- The Hornet already is a free upgrade: same IC, same MP, same weight, twice the hull, +17% range, applied to every fielded squad at the moment of research (4916-4934). That is a big power step. The honest fix is to say so on the card, not stack more.
- **Range is load-bearing.** The enemy `hijacker` (7087-7091, 10922) stands off at 560, chosen to be above `cdrone` 460 and Hornet 540. The comment says so. Any further Hornet range raise breaks the hijacker's design. The Keeper's rewrite keeps 540, so no break today, but the Keeper never named this coupling and the Ages seat owns the rung.
- The Keeper's own reading of the rate (rate 2.64 = 2.2 x 1.2) shows it was set on purpose: HP doubled, dps held. Changing it is a re-balance, not a "fix".

Verdict: change `ds` only ("Twice the hull, +17% range, missile-armed") and drop `kamikaze: false`. If the President wants the Hornet to hit harder, that is a separate decision with a named enemy answer.

### 2c. The amphibious TEL. SEND to the Strikes seat.

- The tracked-armor comment (3915-3924) names the scope: "tracked, already-mobile armor" and says the change is "purely additive". A launcher is not armor. The TEL's job is dispersal (the strike seat's rule).
- Over-water launch is a survivability buff for a strike platform. The Keeper's answer ("skyfall drops land on the coast anyway") is not an answer: landed enemy armor also rides `landY` (10964) and can shoot a unit on the sea surface the same as on land, so the buff gives no new safety and no new risk. If it gives no safety, it is worthless. If it gives safety, it is a free buff with no answer.
- Desperation v4.18 is in flight and rewrites strike costs and launchers. Do not touch the TEL from this seat now.

### 2d. The chip's Fear note. KEEP, but soften.

The idea is good: the first big buy tells the player the enemy will notice. But the Fear number is a log, smoothed, and capped (7517, 7529). "Raises Fear by about 0.2" is accurate for the target, not for the bar the player sees move. Say "raises Fear" without a number, or the first Fusion buyer waits for a bar that does not jump.

---

## 3. Defend: what the Keeper cut or demoted

The Keeper cuts little in this domain, so there is little to defend. Three things the President might love that the Keeper wrongly squeezes.

1. **The `machine` society (4174).** The Keeper calls it a dead state. It is the only visible expression of "what your civilization became" (CLAUDE.md names this as a gap). Do not delete the repaint. Do *upgrade* it: wire Space Age to a real event or policy with `req.society: 'machine'` (the hook already exists at 1123). The Keeper's Missed Chains list never reaches this.
2. **The engine glow on aircraft (11516).** Keep. It is the one era signal on aircraft. The Keeper called the "sleeker aircraft" comment stale and did not see the glow. A cut would remove it.
3. **`curTier` vs `curEra`.** The MERGE is fine. But keep the names `info / fusion / space` stable for `starwars` (1034) and the After-Action rows (12967, 13249). Do the merge by adding `ERA_NAMES`, not by renaming the flags.

---

## 4. Test the tenet

- **SAM rung (Section 2a):** a buff whose named answer is not an answer. Fails the power-creep rule.
- **Hornet dps (Section 2b):** a buff on the class the President called overpowered, no named answer, no new cost. Fails.
- **TEL speed (Section 2c):** a buff on a strike platform, answer not real. Fails.
- **Keeper's Fusion text fix:** no change. Passes.
- **Chip rework:** information only. Passes.
- **Dead-gate purge:** not a nerf. It removes text and flags the player cannot lose. Passes, with the scope fix in Section 5.
- **Nerf in disguise:** none of the Keeper's changes nerf the player. But deleting `airspd` / `navalrng` is the one I want named: those two fields are a free hook for a future Age bonus. The Keeper says "I vote delete, because air was called overpowered", which reads as pre-emptive nerfing of a lever nobody pulled. Deleting an unused lever is harmless, so I do not object, but I would not write that reason down. The tenet says to fix bugs, not to pre-nerf.

---

## 5. What the Keeper missed

1. **The "ERA UPGRADE" label is a misnomer (12341).** The `era:` field in `UPGRADES` holds research keys: `plasma`, `microrockets`, `particlebeam`, `minishield`. Only `fusion` is an Age. The selection card prints "ERA UPGRADE" for a plasma tank, which teaches the player the wrong thing about what an Age is. Rename the label to "RE-ARM" and show every active rung. The Keeper asked for the second part, not the first.
2. **Dead-gate purge needs a second step.** Stripping the seven flags (4210) also needs the `req: '<flag>'` fields removed from about 14 defs, or those units show "REQUIRES RESEARCH" with an unlockable flag (4511, 5255, 12168). Also strip the ~12 `(req ...)` tails, not two. And `unitProdUnlocked` (9175) interacts with these flags through the production-line tables (9166-9171 comments). Run one headless boot check after.
3. **The text rule on the other Fusion strings.** `landdread` and `mobilefortress` carry their own `ds` (3943-3944) with history phrases and long runs. The plasma rungs for `tank`, `heavytank` and `arty` append `AMPH_DS` onto their own `ds` (3934-3939), so the plasma tank's text carries the amphibious sentence a second time. Rewriting `AMPH_DS` alone leaves the other two outliers.
4. **The research `info` node text.** It says "full conventional arsenal already mobilized", which is true but reads like history. Under the rule, one short line: "Your starting era."
5. **The hijacker standoff coupling** (Section 2b). The Ages seat owns the Hornet range and never named the enemy that is tuned against it.
6. **`ceilLabel` (12372).** Mislabels bands (Section 2a, point 5).
7. **`starwars` achievement (1034)** reads `unlocked.spaceage`, so the Keeper's "Space Age" achievement rename (1027) should not break it. The rename is safe, but belongs to the Frontend seat.
8. **Stale changelog line 579** (v3.58.0) is the only place the player is ever told about amphibious armor. The Keeper says it is "invisible", but it is in the changelog. Fine to call it hidden, wrong to call it unmentioned.

---

## 6. Where the Keeper is right (so the Clerk can tick these fast)

- Fusion card: remove the false ceiling, add amphibious armor, say manpower, fix the toast (4127, 5344). **Agree.**
- TECH ERA chip: drop the numeral, show the next price, make it a button, show research percent. **Agree.**
- Merge `curTier` into `curEra` with one `ERA_NAMES`. **Agree.**
- Delete the `G.res` accrual and the seven flags (with the Section 5 scope). **Agree.**
- Fix `AMPH_DS` to the text rule. **Agree.**
- Rename the "Space Age" achievement. **Agree.**

---

## 7. My top 5 disagreements

1. **The SAM Space Age rung (Keeper's top 5 #2).** The Keeper says it reaches the thermosphere. On most screens range stops the rocket first, the ceiling is cosmetic, the SAM Battery building is untouched, `ceilLabel` would print the wrong band, and the fleet's `spaceReach` response never fires for it. **Verdict: REJECT. Give Space Age a rung on the Railgun "Lance" instead (range 1000 to 1200), because rail damage feeds `spaceReach` (7238) and the fleet really does answer it.**
2. **The Hornet dps buff (Keeper's top 5 #5).** The number is wrong (+19.2%, not +17%), it stacks on doubled HP, it sits on the class the President called overpowered, and the enemy hijacker is tuned to the current range (7087, 10922). **Verdict: REJECT the buff. Change only the card text and drop `kamikaze: false`.**
3. **The amphibious TEL.** It is outside the "tracked armor" scope the code comment sets (3915-3924), the enemy answer is no answer, and Desperation is rewriting launchers. **Verdict: SEND to the Strikes seat. Do not do it here.**
4. **The "no aircraft code reads `curEra()`" claim.** FALSE: line 11516 draws an era glow on aircraft. **Verdict: KEEP the glow, fix the stale comment to say "engine glow", and do not cut the `machine` society. Wire it to an event instead (the `req.society` hook at 1123 is ready).**
5. **The scope of the dead-gate purge (Keeper's top 5 #4).** It is bigger than the Keeper says: about 14 `req:` fields, about 12 `(req ...)` tails, `MULT_LABELS.res`, and the "ERA UPGRADE" label that teaches the wrong meaning of "era". And two of the Keeper's own line citations are off (4165 should be 4152, 5343 should be 5342). **Verdict: ACCEPT the purge, but require one headless boot and a grep for `REQUIRES RESEARCH: undefined` before it ships. Leave the `hRes` / `resR` element ids alone.**
