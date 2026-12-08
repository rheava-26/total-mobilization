# Agent movement audit (movepass, from 3.1.25)

What stops agent bodies from getting around a world, measured first and then fixed. Every number here comes from the
movement lab (`AL_ONLY_MOVE=1 agentlink_lab.sh`, client `agentlink_test.py --only-move`, lab commands in
`Levy/Common/Agents/Link/AgentMoveLab.cs`). OBSERVED means reproduced in the lab or read off a trace of a run; INFERRED
means read from the code (or one sighting) and not reproduced.

## How it was measured

- **Obstacle course**: 40 stations, each carved into its own sealed stone cell (x 3000-3940, two rows at y 470 and 600 in
  the ShipWorld), one terrain feature each: a platform bridge over a pit (walk across, drop through on purpose), the same
  with the far floor three rows lower, a platform ladder, platform stairs, a rope down a 30-deep shaft and up out of it,
  a vine rope out of a 2-wide shaft, a 2-wide hellevator (dry, and with water at the bottom), a 1-wide shaft, solid
  stairs, half blocks, 3-tall and 2-tall tunnels, a step under a low ceiling, a 5-wide gap, an 8-high ledge, shallow
  water, a deep pool, a water-filled shaft, a waterfall, a lava gap, lava beside the way, honey, a house with doors, a
  tree, vines, sand over a tunnel, a minecart track, thin ice, cobwebs, a 45-deep fall with platforms and without,
  a pit to climb out of, standing in shallow water and digging down, a 20-deep shaft, a floor of 1-wide cracks,
  standing over a 1-wide hole, a 2-wide notch, a sloped pit, a flat control.
- **Tools per station**: `body_go_to`, the `go_to` script, `body_hold` (with and without jump), `body_jump`,
  `body_dig_to`, `body_dig_hold`, `body_climb_rope`, `body_build_up`, `climb_out`, with kits: nothing; pickaxe and
  torches; plus 40 Wood; plus 60 Rope; plus 40 Wood Platforms.
- **Real terrain** (ShipWorld, outside the course and the lab arenas): 24 random start/goal pairs 20-90 tiles apart
  (surface, underground, cavern, chasm), `body_go_to` on all and the `go_to` script on half; 12 "walkable" pairs whose
  goal an independent oracle reaches on foot from the start (walk, step, jump, gap jump, a fall of 24 rows or into water,
  swim, rope; a body two columns wide); `explore`, `climb_out`, `dig_to`, `dig_hold`, `return_home` and `join`
  (a stand-in human) from cave starts.
- **Per trial**: reached or not (feet within 2 tiles, 4 for scripts, the goal row for climb_out), wall time, route
  length against the straight line, falls and fall damage, deaths, stuck spells (a busy body within a tile for 2 s or
  more) and the movement's own reason for each, the end text, and whether the oracle could walk it.
- Trials ran one after another on one body; hostiles were cleared every 3 s and the body healed between trials. The
  runs below keep the course as earlier trials left it (`--move-keep`, as the baseline did); the client also rebuilds the
  course before every trial by default.

## Baseline (3.1.25 plus the lab, `base2`: 142 trials; walkable pairs and notch from `base3`)

| part | trials | passed | reached | deaths | stuck spells | timeouts |
|---|---|---|---|---|---|---|
| course (35 stations) | 87 | 59 | 46 | 0 | 99 | 1 |
| real `go` (random pairs) | 36 | 31 judged right | 5 | 3 | 48 | 2 |
| real scripts (explore, climb_out, dig_to, return_home, join) | 19 | 14 | 8 | 0 | 92 | 3 |
| walkable pairs (oracle walks them) | 18 | 13 | 13 | 0 | 15 | 0 |

All 142 base2 trials: 52 reached, 3 deaths (two to hostiles in a cavern, one a 44-row walk-off fall), 6 timeouts, 239
stuck spells. Four of the six timeouts are lab artifacts: an `hp_low` freeze-frame stopped the world mid-trial (the
movement lab now sets `pauseOn` none).

## After (`after2`, the final build 4026a3c, same course, same seeds, same `--move-keep` method; 175 trials)

The same 142 trials as base2:

| part | trials | passed (base -> after) | reached | deaths | stuck spells | timeouts | trial time |
|---|---|---|---|---|---|---|---|
| course (35 stations) | 87 | 59 -> **82** | 46 -> **68** | 0 -> 0 | 99 -> 68 | 1 -> 0 | 1097 s -> 605 s |
| real `go` (random pairs) | 36 | 31 -> 33 | 5 -> 7 | 3 -> 3 | 48 -> 37 | 2 -> 0 | 669 s -> 369 s |
| real scripts | 19 | 14 -> 10 | 8 -> 5 | 0 -> 4 | 92 -> 74 | 3 -> 1 | 994 s -> 819 s |
| all 142 | 142 | 104 -> **125** | 52 -> **79** (raw flag) | 3 -> 7 | 239 -> 179 | 6 -> 1 | 2760 s -> 1793 s |

New trials (no base2 counterpart): walkable pairs 13/18 -> **15/18** reached (base3 vs after2), the `notch` station 5/6
in both, the `slope_pit` station 5/5 after (it was added after the 3.1.25 baseline build; not measured on it). An earlier
after-run on 937db3d (`after1`) gave 123 / 78 / 7 deaths on the same 142.

Reading the numbers honestly:
- **Deaths**: none of the after-deaths is a fall, lava or drowning (each lost 60-99 life to hits, no fall damage
  recorded): the cave starts (827,383), (845,641) and (958,791) sit next to hostiles that kill the body within seconds,
  and `real14` is a hostile kill in both runs. In base2 the same starts did not die because the lab's `hp_low`
  freeze-frame stopped the world (they show as timeouts there). The one movement death in base2 (`real19`, a 44-row
  walk-off) is a clean refusal after. `walk02` died on its new, shorter route in every after-run: no fall damage, life
  fell to about 35 first; a trap or a hostile on that route, not identified.
- **Real scripts read worse** for the same reason (four hostile deaths, no movement death) and one dig (below).
- **Digs**: tunnel2 dig 80 s -> 27 s (21 stalls -> 0), sand tunnel 25 s -> 14 s, 1-wide shaft dig 90 s timeout -> 36 s,
  `shaft20` climb_out with only a pickaxe 0 of 20 -> 19 of 20, real cave digs that finish 59-76 s -> 39-41 s. The two
  desert-cave digs do not settle: one run `real-dig3` stops in 41 s with "dig stuck at (960,800): the body cannot get
  onto the next step", the next it wanders 457 tiles in 90 s; `real-dig1` wandered 284-357 tiles in two runs and in the
  last was killed by a hostile after 15 s (below).
- Course stations fixed: platform ladder (2), platform stairs, rope down, rope up, rope script, climb_rope up (steps off),
  climb_rope down (no fall damage), vine rope via climb_out, water-bottom hellevator, deep pool (2), waterfall, gap (2),
  ledge with rope / with a pickaxe, 1-wide shaft dig, dig in water, pit under a platform bridge, floor of cracks, shaft
  climbs with rope and with a pickaxe.
- Course still failing: `vinerope_shaft` go and script, `gap_runup` hold+jump (a blind bunny-hop into the pit), and
  three hold "failures" that are the lab's pass rule (the body legitimately stepped down a row); on real ground
  `walk02` (death), `walk05` script, `walk10` (a planned drop the body stops at: "a way exists, but the body could not
  get past this spot").

Data: `levy-mod/docs/agents/movepass/{base2,base3,after1,after2}.jsonl.gz` (one line per trial); `python3
tools/agents/mvreport.py base.jsonl after.jsonl` prints the side-by-side and the totals.

## Failure taxonomy

Counts are baseline course/real trials that failed (or passed badly) for that cause; one trial can show more than one.

### 1. Ropes and vines are invisible to walking (11 trials)
`rope_shaft` down 0/1, up 0/2, `vinerope_shaft` 0/3, `ledge_high` with rope 0/1; the refusal even told the body to
"hang a rope" with one hanging beside it.
- OBSERVED: the route search had no rope edges at all (a node was a floor tile; a rope tile is not a floor).
- OBSERVED: `climb_out`, `go_to` and `return_home` climbers only used rope from the bag, never one already hanging.
- OBSERVED: `body_climb_rope` down a 30-tile rope counted as a 30-row fall (40 damage): a kinematic descent never reset
  the fall start (`_fallStartRow`).
- OBSERVED: `body_climb_rope` up ended hanging in the shaft (no step off at the top), so the body let go and fell back.
- OBSERVED: a rope at the top of a 2-wide shaft under a cap: the exit onto the ledge a row up was never planned.
- INFERRED: a rope two columns out from a ledge (centred in a 3-wide shaft) could not be grabbed from the ledge.

### 2. Platforms (5 trials)
`plat_ladder` 0/2, `plat_stairs` 0/1, `plat_pit_low` 0/1 (the body dropped into the pit and was 9 tiles below the goal).
- OBSERVED (Eve's "falls into platform-covered pits"): the brain sets a drop request whenever the goal is more than 2
  rows lower (`SetGoal` -> `WantsToFallThrough`), and the movement code drops through any platform underfoot when that
  request is set, even where the route goes across the bridge. A pit 12 deep counted as "safe" (jump + 6).
- OBSERVED: walking toward platform stairs the body passes under them (a platform does not block from the side) and the
  look-ahead read the next stair as a ledge over a deep drop (`deep-drop`).
- OBSERVED: a platform ladder stalled with the body pressed against the ledge face beside it (`wall`), and the walker's
  answer named a reason that was not the cause.

### 3. Water (4 trials)
`water_deep` 0/2, `waterfall` 0/1, `hell2_water` 0/1.
- OBSERVED: the route search never enters deep water from dry land (`WaterOk`), and the look-ahead blocks deep water at
  head height (`BlockWhy` water) unless the body is already wet: pools, waterfalls and a fall into water were "no path".
- OBSERVED: a fall that ends in water was planned as a fall onto the pool's floor (too deep, refused).
- OBSERVED (after the first fixes): when the walk stood blocked, the wedge rule threw the route's path away and searched a
  local one; the route's allowances (water, deep falls) then no longer applied (`_pathFromRoute` false).

### 4. Gaps (3 trials)
`gap_runup` 0/3. A 5-wide gap was "no path".
- OBSERVED: the gap a run clears is `max(3, run speed x 1.2)` = 3 tiles at a player's run speed of 3; a player's full jump
  at that speed carries about 8.
- OBSERVED: a gap jump used a 4-tile jump, not the full jump.
- OBSERVED: `body_hold` with jump bunny-hops wherever the body lands; the look-ahead's gap jump is not used for a held key.

### 5. Body width (3 trials, plus wandering)
`floor_cracks` 0/1 (221 tiles of wandering in 16 s, then "a gap 18 tiles wide"), `hell1` (a 1-wide shaft).
- OBSERVED: the route search models the body as one tile wide; the body (20 px) is wider than a tile. It planned falls
  into 1-wide cracks and shafts the body cannot enter, and did not count a crack the body stands over as floor.

### 6. Digging (6 trials, and every dig slow)
`hell1` dig_to timed out (90 s), `tunnel2` dig_to 80 s for 33 tiles (21 stalls), real digs 21-90 s for 17 tiles with
14-20 stalls each, `dig_wet` refused, stair climbs with a pickaxe stuck at 0 of 20 / 0 of 8 tiles.
- OBSERVED: a dig step carved one column; the body is 1.25 tiles wide and its look-ahead meets the rock beyond the step
  (`overhang` / `wall`), so it could not finish the step and waited out the 150-tick walker each time.
- OBSERVED: the step walker counted "arrived" a tile early (`Walker(st,0,1)`), before the body dropped: the same row was
  planned twice.
- OBSERVED: a dig toward a goal beside a 1-wide shaft looped (the step's column was the open shaft; no floor; nothing to
  mine) until it timed out.
- OBSERVED: standing in a shallow-water trench, `dig_to` down was refused ("dig stopped on dry ground ... under water").
- OBSERVED: stairs up out of a 2-wide shaft with only a pickaxe still stall (see "What remains").

### 7. Slopes and resting off the tile grid (INFERRED for the freezes; OBSERVED in code)
- OBSERVED in code: `TryJump`, `body_jump`, the hold's re-jump, build_up's jumps and the walker's arrival all asked for a
  vertical speed of exactly 0. World gen slopes cave floors, and a body on a slope keeps a small downward speed, so on a
  slope a jump never starts ("you are in the air") and an arrival never registers. Together these freeze a body: hold,
  jump and build_up all do nothing, and the box spans four rows (Ada's "4-tall box").
- The lab's `slope_pit` station did not freeze the 3.1.25 body on this run (its slope settled); the cause is INFERRED
  for Ada's three freezes in co-op run 5, not reproduced.

### 8. Blind walking (1 death, OBSERVED once)
`real19-chasm`: `body_go_to` walked off a ledge and fell 44 rows to its death in 2.4 s.
- OBSERVED: while the route is still being searched, or when it failed or its end was reached, the brain walks straight
  at the goal (`MapOrder.LegGoal`). The look-ahead's ledge checks stop most drops, but the body keeps its run speed in
  the air and can overshoot a narrow landing into a deeper drop (INFERRED from the trace: 5 tiles across per 30 ticks
  while falling).

### 9. Misleading answers (most refusals)
- OBSERVED: `WhyNoPath` named a wall the body jumps ("a wall ... 2 tiles high and the body jumps 6"), a gap over cracks
  ("a gap 18 tiles wide"), and tiles by the item that places them ("Jungle Grass Seeds", "Living Wood Wand",
  "Rolling Cactus").
- OBSERVED: a route that existed but that the body could not follow was answered "no path".
- OBSERVED: `go_to` says "arrived at (x,y). 4 tiles from (x,y)" (its arrival radius is 4).

### 10. Scripts that stall on reachability (92 stuck spells in 19 script trials)
- OBSERVED: `explore` picks frontier tiles by light and score, not by whether the body can get there; 1-3 stuck spells of
  20-39 s per 40 s run.
- OBSERVED: loot detours in `go_to`, `explore`, `join` walk to pots and gems behind rock; the walk stalls for its
  no-progress clock (`go to Amethyst (975,796)` stuck 40 s).
- OBSERVED: the `go_to` script climbs only when the goal is 5+ rows up; with the goal level or lower it gives up after
  three refusals, with wood and a pickaxe in the bag (real02, real18, real22).
- OBSERVED (lab design): `return_home` pairs whose home was a sky island or across a cliff; not a movement result.

### 11. Contact with hostiles on the road (OBSERVED by the agentsmall builder, not measured here)
A travel-mode `go_to` walks straight into the first slime: each contact hit knocks the body back (vx -4.5), it walks
back in; about 7 hits in 10 s take it under half HP and travel hands the trip to the fight AI. About 1 in 3 on a clean
strip. Causes: the walker has no rule for a hostile standing in its next tiles (it is not a ledge, a wall or a gap to
the look-ahead), and travel mode holds fire while above half HP. Proposal (theirs, agreed, agent-only, not built here):
treat a hostile in the next ~2 tiles of the path like a ledge and use the player's held jump over it; after N contact
hits on the road let the fight AI clear it. Their lab: `AL_TRAVEL_ONLY=N AL_ONLY_AGENTFIX=1` on integration (471c77b).

### 12. Ada's freezes (three in co-op run 5, one in segment 1)
What the traces show and what each candidate predicts:
- Segment 1 (OBSERVED from Ada's tool calls): she dug down into a cave roof and stood at the edge of a 40-row drop; hold
  right met a wall, walk left was refused ("no floor under the goal"), jump landed where it started, the route search
  named a 3-high wall the body jumps. Every move was refused or blocked; build_up 2 put her on a platform and she walked
  off. A real dead end plus wrong reasons, not a frozen body.
- Run 5 ("drop of 2 tiles below but the body never falls"; "4-tall box"; hold, jump, build_up and dig do nothing):
  candidates, in order of how well they fit: (a) resting on a slope or half block, where every jump and arrival waits for
  a vertical speed of exactly 0 (section 7: fits the 4-row box and the dead inputs); (b) held up by one edge of the body
  over a hole (the status reads the centre column; the `notch` station did not freeze); (c) wedged by a block in its box
  (falling sand or silt onto the head) - not reproduced; (d) a hook latched with nothing to reel to - only with a hook
  equipped, not reproduced.

## What was fixed

All agent-only: behind `MovementAbilities.AgentNav` (set only for agent bodies, `ApplyAgentNav` after
`ApplyPlayerJump`), behind agent-only state (`AgentKeyDrop`, `AgentJumpHeld`, `Steer`, the rope run), or in agent
code (`Common/Agents`). `LEVY_AGENTNAV=0` turns the route profile off for A/B in one build.

Route search (agent profile, `PathSearch.ExpandAgent`):
- ropes and vines: up, down, onto one beside a ledge or two columns out over the drop, grabbed on a fall, off it onto
  ground beside it (also a row up); route kind 5.
- water: into it from a bank, across, up, out at the surface; a fall into water of any depth.
- falls to the player's safe fall (24 rows; unlimited with no fall damage) onto dry ground.
- gaps to the player's width (`AgentGapTiles`: run speed x the air time of a full jump x 0.75; 6 at run 3), with more
  head room asked for wider gaps.
- a body two columns wide; a 1-wide crack under it is floor.
- agent routes are keyed apart from ordinary levies' and carry the ban list.

Route following (agent-gated in `SoldierNPC.Route.cs` / `.Movement.cs`, the rest in `SoldierNPC.Agent.cs`):
- every trip is routed; while the route is searched or when there is none the body waits (no blind walking) and the
  walk ends with the planner's reason; a held key (hold, jump to a side, dig_hold) steers straight, unrouted.
- rope runs: a kinematic hold along the rope's column at the climb speed, no fall under way, step or hop off at the end;
  a run that stalls bans its step and replans.
- "off the route" is measured to the route's polyline (a level walk keeps one waypoint at its far end).
- the route's leg replaces a local path searched while the body stood blocked.
- deep water is entered where the route goes; a planned drop to 24 rows or into water is walked off.
- a platform bridge is not dropped through because the goal is lower; platform stairs are hopped onto.
- gap jumps use the full jump; a held key with jump jumps a gap it can clear at the edge.
- a body resting on a slope or standing in water counts as standing (jumps, arrivals, build_up, bridge, pillar).

Actions and scripts:
- `climb_rope`: no fall damage; steps off (or hops off a row up) at the top, or says it let go.
- `climb_out` / `go_to` / `return_home` climbers use a rope already hanging at the body.
- `dig_to`: mines the column after the step, arrives when the feet are in the step's tile, digs beside a shaft it cannot
  enter, digs in water and says "the shaft fills with water from where you stand; a side trench drains it", and stops
  before opening a drop that hurts (it names the depth and the damage).
- `explore`, `join`, `mine_until` and loot detours pass over targets the short search cannot reach (three checks a plan).
- answers: a route that exists is "stuck at (x,y) ... (the movement's reason)"; a partial route names the nearest
  reachable tile; a wall the body jumps is not given as the reason; grass, living wood and cactus have their own names.

## What remains (hypotheses, several each)

- **Vine rope in a 2-wide shaft under a cap** (`vinerope_shaft` go and script still fail; climb_out climbs it).
  The route is found (lab_move_route: 13 rope steps and the exit a row up). The rope run starts, stalls (the body does
  not move for 45 ticks), bans its exit and replans, five times. Hypotheses: (a) the kinematic hold's vertical move is
  blocked by the shaft wall the body's 20 px overlap, where `climb_rope` sets the position directly and shifts the
  body off the wall (the side push was removed; it still stalls); (b) the run begins at the wrong index so the first
  target is below or behind the body; (c) the exit hop is fine but the first ban removes the only exit and every
  later route is partial.
- **A dig that wanders** (`real-dig1` and `real-dig3`, desert caves at x 890 and 958: 284-457 tiles walked in 90 s
  around one spot; not every run).
  Hypotheses: (a) sand and hardened sand fall into the passage as it is dug and refill the step, so the plan never
  holds; (b) the dig opens into a cave below and the body drops past the goal row, then digs up and down around it;
  (c) a step's stand is picked by `NearestDry` within 2 tiles and lies on the other side, so the body walks back and
  forth. INFERRED.
- **Hold with jump into a gap** (`gap_runup`): the held jump bunny-hops wherever the body lands; landing a tile short of
  the edge it walks off. A player does the same; not changed beyond the edge jump.
- **Real-terrain refusals**: with a pickaxe and Wood in the bag, the `go_to` script still gives up when the goal is level
  or lower and the way needs digging (real02, real18, real22): it climbs, it does not dig. Hypotheses: a design gap
  (dig_to exists for the agent to call), and the refusal now names the nearest reachable tile so the agent can stage.
- **`go_to` script on oracle-walkable pairs**: `walk05` stuck once (a route the body walks in 7 s by `body_go_to`);
  candidates: a loot detour that leaves the body where the route search fails, and three refusals ending the script
  before the planner's retry.
- **walk02 deaths** (twice on the new, shorter route; life falls to about 35, no fall or lava): an unmapped hazard on the
  route (spikes, a dart trap) that the route search does not avoid, or a hostile on it. Not identified.
- **Ada's run-5 freeze**: the slope cause (section 7) is fixed for jumps, arrivals, build_up and dig steps but was not
  reproduced; the other candidates (an edge perch, a block wedged in the box, a latched hook) stay open.
- **Contact with hostiles on the road** (section 11): not built here.
- **explore** still has 6-8 stuck spells per 40 s run on real ground (the reachability check is a 3000-node local
  search: a target behind a long detour reads as unreachable, a target reachable only by rope reads as unreachable).
- **return_home** in this lab: the home pairs were poorly chosen (a sky island at (687,62), homes behind cliffs); the
  four trials fail before and after and say why.

## Proposals that touch ordinary levies (not applied)

Each of these was found for agents and would also help ordinary levies; Eve decides.
1. **Drop requests through platform bridges** (section 2): drop only where the path goes down, not whenever the goal is
   2+ rows lower. Levies fall into platform-covered pits the same way.
2. **Body width** in `PathSearch` (section 5): plan a body two columns wide and count a 1-wide crack as floor. Levies
   wander over cracked cave floors and plan into 1-wide shafts.
3. **Gap width** (section 4): `GapTiles` from the jump's air time and the run speed instead of `max(3, run x 1.2)`, and
   the full jump for a gap jump.
4. **Slopes** (section 7): `TryJump` should accept a body resting on a slope (the movement core already computes
   `onSlope` for `grounded`, then `TryJump` asks for exactly 0).
5. **Water** (section 3): let routes enter, cross and leave deep water, and fall into it; drowning is off by default.
6. **Wedge rule vs route** (section 3): the wedge's forced local search throws away the route's path; the route's
   allowances (deep falls on a route, water) then stop applying and the leg is never fed again.
7. **Platform stairs** (section 2): a platform at the feet ahead is a step, not a ledge over a deep drop.
8. **Blind walking** (section 8): a levy whose route is pending or failed walks straight at the goal; it walked off a
   44-row drop here (an agent body, before the fix).
9. **Off-route test** (fixed for agents): a sparse route (one waypoint 30 tiles off on a level walk) reads as "off the
   route" before the first step; levies then walk blind (item 8).

## Ordinary levies unchanged

- By construction: every change in the shared movement code (`Pathfinder.cs`, `RoutePlanner.cs`, `MovementAbilities.cs`,
  `SoldierNPC.Movement.cs`, `SoldierNPC.Route.cs`, `SoldierNPC.cs`) reads `Abilities.AgentNav` (false for every ordinary
  levy: only `ApplyAgentNav`, called only when `AgentParity.IsAgent`, sets it), `AgentKeyDrop` / `AgentJumpHeld` (false
  without an agent controller), or the rope-run state `_arPts` (only set from the agent-gated rope branch).
  `GapTiles` returns the old value when `AgentGapTiles` is 0; agent routes are keyed apart; `RouteReset` calls
  `AgentRopeCancel`, a no-op when no rope run is on. The ordinary `Expand` is untouched (`if (_agent) { ExpandAgent; return; }`).
- Measured: the CombatHarness travel scenario (`LEVY_HARNESS_SCENARIO=travel`, 15 ordinary levies with no gear, boots,
  wings and hooks, 920 tiles of carved course) on the 3.1.25+lab build twice and on the final build once:

  | run | arrived | ticks | route nodes | planner routes | pathfinder calls | exceptions |
  |---|---|---|---|---|---|---|
  | baseline 1 | 15/15 | 5827 | 89467 | 105 found | 87 | 0 |
  | baseline 2 | 15/15 | 5810 | 89147 | 105 found | 80 | 0 |
  | final | 15/15 | 5795 | 89444 | 105 found | 81 | 0 |

  The final build sits inside the baseline's own run-to-run spread (spawn positions jitter a few tiles); per-levy arrival
  times match within a second.
- Not run: `shipboth.sh --no-world` (its ports 7774-7778, 7871-7874 and its shared save and install dirs collide with the
  other builders; the coordinator should run it on the merge), MobWorld/IdentityWorld.

## The agentlink lab

Full run with `-b` on the final build (4026a3c): **488 pass / 0 fail** (3.1.25: 485 / 2). The two known failures pass now:
the stale `climb_out`-with-nothing check, and the Work Bench dig (it was refused as "under water"; digging in water is
allowed now). One regression appeared on the first full run (487 / 1) and was fixed before the second: `mine_vein`
collected 4 of 10 drops because its sweep over the drops was now routed and the route could not enter the 2-row gap the
mining left; the sweep walks straight again (`AL_ONLY_SYS=1`: 65 / 0, bag +8). 72 exception lines in the log, all the
lab's own refused arguments and thrown recipe hooks (the same count on both full runs).

## Process notes

- Started a second lab run while the first was still running (same lab dir and ports): both died on "address already in
  use" and one wiped the other's run folder. Then a background run hit the shell's 30-minute default limit and was
  killed mid-measurement. The first baseline (`base1`) is partial; `base2` is the clean one.
- The first measured build lacked three stations (a stale build), so `plat_pit_low`, `floor_cracks` and `perch` came from
  a second baseline build; `notch` and the walkable pairs from a third (`base3`); `slope_pit` has no 3.1.25 run.
- The lab ran with an `hp_low` freeze-frame (the agentlink lab's default): four baseline trials were frozen worlds, and
  the same spots kill the body in the after run. The movement lab now sets `pauseOn` none.
- Trials on one station share the world: an earlier trial's platforms or rope help a later one (`ledge_high`,
  `shaft20`). Both before and after ran that way (`--move-keep`); the default now rebuilds the course per trial.
- Two of my own regressions were caught by the lab, not by review: "no blind walking" froze held keys (a hold's goal is a
  point 30 tiles away) and every level walk (the off-route test); both fixed (steering, polyline distance).
- A usage-limit stop paused the work for about nine hours.
- Each full agentlink run left `run_agent.sh` supervisor loops behind (six, sleeping 10 s and polling a server that had
  exited); stopped by PID. Worth a look in the lab's own agent-launch checks.
