# Orbit and Projects: the Adversary's paper

**Verdict.** Layer A (names in the Ledger and research tab, a "Pays" line) is the best idea in the paper and the only part that reaches the first playtester; it should ship alone and first. The orbital stations, the exosphere extension and the satellite move are large, mostly invisible to a player who has 4 buildings, and the satellite move breaks tenet 1 while claiming not to.

## Fact-check
- **Six projects pay projCap(3): correct.** Lines 4835, 4840, 8717, 11868, 14448, 14497 all carry `PFX.projCap(3)`. Line 4806 is a doc-comment example (+2), not a project.
- **`projFog` hides by research (L4868-4871): correct.** The `'hidden'` return is at L4870.
- **"N undiscovered project(s)": correct, but the text is at L15037**, not L15030/15038. L15030 is the tally loop.
- **`buildResearch` L15045, `registerProject` L4830, `registerInvestment` L8297, `orbCap` L5175: correct.**
- **Hoover Spillway pays 6 IC per Dam Section (L4694), Space Station orbcap 8 (L4691): correct.**
- **`PFX` has `econ`, `mod`, `rule`, `spawn` (L4817-4821): not verified**, and I found no `perSection` helper, as the paper admits.
- **`SPACE_STATION_Y` is `.48` (L2307), satellites hold it (L11231): correct.**
- **Siege station (L7888, L8481): partly wrong.** The paper says it "cuts your income by 15%". L8481 says income x0.85 AND the stability cap is 8 lower. It is a boss hull holding at `SPACE_Y * .6`, not a line unit.
- **`notSpaceStationed` excludes `y >= .50` (L5864): correct, but it also admits parked boss hulls.**
- **"`.30` is well inside the exosphere": wrong.** `SPACE_Y` is `.22` (L2297). The exosphere is y below .22. A satellite at .30 is still thermosphere, just lower.
- **Reach arithmetic: correct.** At a 900 px viewport, .48 gives 760 px above ground and about 930 px of horizontal reach. At .30 it gives 1,070 px and about 550 px of horizontal reach. That is a 41% cut.
- **Gradient "black to .40" (L2408): the comment says the top half, so unverified.**
- **Station hp 4,000 and a station battle line: do not exist.** The shipped station has hp 520 (L4691). The paper proposes a 7.7x hp jump and calls it a "station" without sizing it.

## Attacks, by severity

**1. The satellite move is a nerf with a fake receipt (tenet 1).**
Dropping satellites from .48 to .30 cuts Laser Halo ground-side reach 41%, for every satellite the player owns, with no station required. The +450 px "wider horizon" is paid only by satellites docked at a new L-sized system the player may never build. The President's rule is that a nerf needs blatant overpower and evidence; none is offered. Also, the stated reason ("inside the exosphere") is wrong, because .30 is not in it. **Cut Section 4. Keep `.48`.** If the goal is contested orbit, make enemies come down to the satellites, which the siege station already does.

**2. The core question: the first playtester never reaches orbit.**
That playtester had 3 to 5 buildings, 9k IC banked, and died in 13 s to the bombardment. Space Age (the gate for the Skyhook, Solar Array and every station) was reached at 1:47 in round 3, but a Skyhook needs four Space Stations (440 IC, 150 MP each), then an anchor chain. That is the opposite of a first-minutes goal. Layer A reaches them. Layers B and C and Sections 2 and 3 do not. The paper's own "first slice" (Layer A plus the satellite move) is right on Layer A and wrong on the satellite move.

**3. Station Breaker answers a toy the player barely owns (tenet 2 inverted).**
It triggers on "station count crossing a fear threshold", so the enemy punishes the first playtester's first station more than it ever pressures the President's 300 buildings. It also shreds docked units first, which makes cheap mass fine but makes the 4,000 hp station a one-shot liability that takes the whole battle line with it. There is already a named answer to orbital presence, the siege station. Extend that; do not add a second exosphere boss with its own investment axis.

**4. Negative-Y headroom is a sweep with no owner.**
The paper admits "a long tail of code that assumes `y >= 0`". Camera clamp, minimap `altY` (L13500), spawn height (L7576 draws from `SPACE_Y` to `MESO_Y`), projectiles culled by `y < 0`, particles, and weapon ceilings all touch it. M is dishonest; this is L, and it buys a visual with no mechanical consumer until stations exist. Cut it from this Parliament.

**5. Volume scaling is uncapped but mostly flat in play.**
Solar Array at 4 IC/s per section, 50 sections, is +200 IC/s. The President earns over 1,000 IC/s and mid-game IC "refreshes almost immediately". A +200 IC/s project is rounding error to them and a fantasy to the first playtester (21-29 IC/s peak). The veteran will ignore it; the newcomer cannot afford 50 sections. Scale the payoff to the economy (a percentage of IC income per section band), or it serves neither player.

**6. Information power is the wrong prize.**
The Listening Net (twelve Radars, names the wave) duplicates the T-20 s check the playtest report praised, and gates it behind a project. A player who most needs the check, the beginner, is the one who will not have twelve Radars. Keep the check free and unlocked.

**7. Hidden projects by deed: the "no city lost" reveal is unreachable.**
The Hollow Sky requires surviving the opening bombardment with no city lost. All seven cities fell in all three playtests, and the President's own win rate there is unstated. It is a reveal nobody will see. Pick a deed the first playtester can hit, such as "own 25 buildings".

## What to keep
- **Names in the Ledger and research tab, with a "Pays" line** (Layer A). This is the exact answer to "include project names in the research tab". It costs almost nothing and the veteran sees it too.
- **Making projects pay in proportion to sections laid.** The Spillway already proves it.
- **Solar Array as space-based solar power and the Lunar Foundry labelled SCI-FI.** Honest labelling is the right house style.
- **Sealed cards for hidden projects**, with a milestone toast on reveal.

## Amended design
1. Ship Layer A only: locked cards show name, teaser, one gate line, and a "Pays" line from the existing `effect`. Research nodes get a "toward project" tag.
2. Change `projFog` so research-gated projects return a new `'named'` state instead of `'hidden'`; only sealed-by-deed stays anonymous.
3. Add `perSection` payoffs to the existing six projects first (each pays per section or stage, scaled as a percentage of IC, not flat).
4. Keep satellites at `.48`. Cancel Section 4.
5. Add one new known project, the Skyhook, gated on 2 Space Stations (not 4), paying orbital lift and a station flag.
6. Make Space Stations targetable only if a siege-station counter ships with it; reuse the siege hull, no new investment.
7. Hold Sections 3 (negative-Y sky) and the Station Breaker until a builder estimates the `y < 0` sweep honestly.
8. Change the Hollow Sky reveal to a deed the first playtester reaches.
9. Free the T-20 s composition check from any project.
