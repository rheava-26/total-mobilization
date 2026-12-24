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

# movepass2 (from 3.1.26, be125a6): go_to that travels like a player

Goal (Eve): get agent pathfinding working. The previous pass made the walk sound; what still stalled real runs was that
`go_to` only walked: when no walk existed it refused with a hint ("the goal is 24 tiles up ... climb with body_build_up")
and the agent had to chain dig, build and bridge calls by hand. Measured the same way as above (`AL_ONLY_MOVE=1`, the
same course, the same seeds), but with the client's default of a fresh course per trial (no `--move-keep`), so the
baseline was run again on be125a6 (`base`, 175 trials) and the after run (`after`) on this branch's final build.

## What changed (all agent-only)

Every change is in agent code (`Common/Agents`), behind `MovementAbilities.AgentNav` / an agent controller, or inside
`PathSearch.ExpandAgent` (agent profile only). Each has a `LEVY_*=0` switch for A/B in one build.

1. **go_to travels** (`Body/AgentWayfinder.cs`, `Body/AgentTravelGo.cs`; `LEVY_TRAVELWORK=0` = walk only). One A* over
   tiles: the agent walk model (walk, step, jump, fall to the safe fall, gaps, swim, ropes, a body two columns wide) plus
   work edges: a tunnel (the next column's three body cells mined), stairs up and down, a shaft (both body columns, then
   the fall to the next floor), a climb (one rope, platform or block a row; rope alone only under something it can hang
   from, and the body then steps off sideways) and a bridge piece (a platform or block under the next column). Costs are
   tiles of walking: a mined block costs the bag pickaxe's real hits (vanilla's `GetPickaxeDamage` at its pick power)
   times its use time over the body's run speed, plus the whole column of sand or silt that falls in when it opens; a
   climbed row or bridge piece about 3.5 tiles; work is weighted 1.2 so a walk wins when it is about as quick. A wide jump
   over a drop that kills costs as much as a bridge when the bag can bridge. Never mined: furniture (the agent's own too)
   and the block it stands on or hangs from, chests, doors, traps, pressure plates, explosives, tiles of a housed town
   NPC's room (vanilla's room check from each home), blocks within two tiles of lava, blocks beside a tile that hurts on
   touch, blocks the pickaxe cannot break. Platforms are never mined (a dig only takes solid blocks). The plan respects
   the agent's bounds (box, max_drop, the path cap).
   - Walking first: the route planner's own walk to the goal is asked for at the same time; when it exists, fits the path
     cap and is no longer than 1.15 x the plan's cost + 6 tiles, the body just walks it (exactly the old go_to). Otherwise
     the plan's legs run one at a time: walk (the route planner), dig (`DigToAction`, aimed a step past the leg's end),
     climb (`BuildUpAction` with platforms, `PillarUpAction` with blocks, else rope), bridge (`BridgeAction`), and the way
     is planned again after every work leg. A walk that gets stuck hands over to a plan from where it stopped, with the
     stuck steps closed to walking; a leg that makes no headway for 8 s fails and its target is closed to that kind of
     work; a trip ends after 40 plans, 4 failed legs in a row, or 10 minutes.
   - `walk_only: true` keeps the plain walk. Scripts that only walk (explore, gather, guard, build, loot, the
     mining-claim workers, the C# labs) pass it; the go_to / return_home scripts and `queue` steps travel.
   - The answer names the work: "arrived at (x,y); on the way it dug 12 blocks, built up 6 tiles, bridged 11 tiles (bag:
     +12 Stone Block, -11 Wood Platform)". A goal level with or lower than the body digs as readily as one above it.
   - Planning cost: about 2000 nodes a tick (a few ms), a trip's plans 5-15 ms each on the course, up to ~40 ms on long
     real trips (`travel` / `planMs` in each trial record).
2. **dig_to**: where the step up is open air (the dig came out into a cave under its goal) a block from the bag is placed
   there and stepped onto (`LEVY_STAIRBLOCKS=0`); where the step down opens onto a drop the body takes unhurt (and not
   onto anything that hurts) it walks off into it instead of stopping (`LEVY_DIGDROP=0`); a step short of a ledge is
   walked even though the look-ahead sees the drop beyond it (`LEVY_SHORTSTEP=0`).
3. **Hazards**: agent routes do not stand on or beside tiles that hurt on touch (vanilla's touch-damage sets: spikes,
   thorns, cactus, hot tiles) or on a pressure plate (`LEVY_AGENTHAZARD=0`); travel digs keep two tiles from lava.
4. **Ropes**: a step off a rope a row up needs the rope's own column clear at the new head row (the body rises in it
   before it moves over). The rope run holds the body on the rope's centre, off a shaft wall it would overlap
   (`LEVY_ROPECENTRE=0`).
5. **Slimes on the road**: a walking agent body (not fighting) jumps a hostile standing in the next ~2.5 tiles on its own
   rows with a player's full jump (`LEVY_AGENTHOP=0`); three hits within 8 s on a go_to / return_home trip give the road
   to the fight AI for 5 s (`LEVY_ROADFIGHT=0`).
6. **A body perched on a hole's edge** where its route falls straight down the hole steps off the edge into it
   (`LEVY_HOLENUDGE=0`).
7. **explore** checks a frontier target with the agent walk model (ropes, water, gaps, two columns wide) over the trip's
   box with 20000 nodes, instead of the 3000-node centred short search without ropes (`LEVY_WAYREACH=0`).

Lab additions: five stations (`wall_thick`; `pocket_low`; `cliff_up` with wood, rope, a pickaxe, platforms; `bridge_gap`
with platforms, wood, nothing; `walk_round`), `walk_only` trials on the dig stations, `--move-part freeze`
(`lab_move_freeze`: Ada's freeze candidates), `lab_move_hazards` and the death event's cause in each trial record, the
last plans per trial (`plans`), and return_home pairs a player walks both ways (`real-home2-*`).

## Numbers (base = be125a6, final = this branch's last commit; same course, seeds and client)

`AL_ONLY_MOVE=1 AL_MOVE_ARGS="--move-part course,walk,real,freeze"`, one run each. Pass rule = `mvreport.py`'s, each
run judged by its own expectation (three dig stations expect a refusal from go_to in base and an arrival after:
`tunnel2`, `hell1`, `sand_tunnel` go; `hell2_dry` script expects either). A go trial is cut at 45 s (scripts 60-90 s),
as before; a trip still digging then counts as a timeout, which the pass rule counts as a failure.

The same 142 trials as the first audit (base2):

| part | trials | passed base -> final | reached | deaths | stuck spells | timeouts | trial time |
|---|---|---|---|---|---|---|---|
| course | 87 | 81 -> 78 | 66 -> **71** | 0 -> 0 | 84 -> 133 | 0 -> 5 | 701 s -> 996 s |
| real `go` (random pairs) | 36 | 33 -> 21 | 7 -> **11** | 3 -> 3 | 36 -> 135 | 0 -> 12 | 407 s -> 1201 s |
| real scripts | 19 | 11 -> **16** | 6 -> **9** | 3 -> **1** | 79 -> 99 | 1 -> 0 | 828 s -> 857 s |
| all 142 | 142 | 125 -> 115 | 79 -> **91** | 6 -> **4** | 199 -> 367 | 1 -> 17 | 1936 s -> 3053 s |

All 175 trials both runs share: passed 153 -> 145, reached 100 -> **114**, deaths 7 -> **4**, timeouts 1 -> 18.
Walkable pairs (the oracle walks them): reached 14/18 -> **16/18**, deaths 1 -> **0** (walk10 and walk07's script
arrive; walk02 is refused-or-worked-round instead of dying on spikes; walk05's script ran out of time once).
New trials (25: the five stations, the walk_only trials, the return_home pairs): **24 pass**; the one failure is
vinerope_shaft walk_only (expected to reach; the exit is closed, see below).

Reading them honestly:
- **Reached goes up everywhere; "passed" goes down on real go** because 12 of those trials used to pass by refusing in
  2-5 s and now dig or build for the whole 45 s. In the final run 11 of the 18 timeouts had cut the distance to the goal
  by a third or more when the trial was cut (hell1 21 -> 1, real13 45 -> 10, real20 93 -> 29, real19 80 -> 31, the two
  45-deep shafts 45 -> 4 and 45 -> 13); 6 made no headway (real01, real02, real08, real17, real18, real23).
- **Deaths**: the four left are two Rolling Cactus deaths at the start tile of a real pair (real03 at (845,640), real05
  at (827,382): the lab put the body down touching it), the go_to script of real02 (in the cave with 57 Rolling Cactus;
  a script trial does not capture the death event, cause not recorded) and one explore death at a cave start. No fall
  or lava death in any run; no spike death on a planned route in the final run (walk02 and real14 died on spikes in base).
- **Stuck spells and time** go up because the body now works where it used to give up (mining is a "stuck spell" to the
  tracker: it stays within a tile for 2 s).
- Course stations that now arrive: `tunnel2`, `hell1` (go digs), `ledge_high` script with a pickaxe, `hell2_dry` and
  `fall_lethal` scripts (dig down beside the drop), and on the new stations `wall_thick` (12 blocks, 13 s),
  `pocket_low` (43 blocks, 42-50 s), `cliff_up` with wood (6 tiles built up, 8 s), platforms (12 s), a pickaxe or rope
  (stairs, 47 s), `bridge_gap` with platforms or wood (11 pieces, 12 s). `walk_round` walks round (no digging) and
  every `walk_only` and empty-bag trial is refused with the old reason.
- Real pairs that now arrive by work: real04 (bridged 4 + built up 1), real09 (dug 41), real11 (built up 33, first
  after-run), real16 / real18 / real22 scripts; the two old return_home pairs whose home sat across a 17-wide gap and on
  a ledge arrive (they bridge); the new return_home pairs (walkable both ways) arrive 4/4.

Slimes on the road (`AL_ONLY_AGENTFIX=1 AL_TRAVEL_ONLY=3`, the agentfix strip: 150 tiles, five slimes, travel mode),
three trips each:

| | ticks | polls suspended for a fight | HP at the end | westward drift | slimes left |
|---|---|---|---|---|---|
| hop and road fight off (`LEVY_AGENTHOP=0 LEVY_ROADFIGHT=0`) | 3080, 1988, 2516 | 26, 11, 20 | 43, 47, 73 | 21, 6, 21 | 1, 1, 0 |
| on | **768, 847, 761** | **0, 0, 0** | **92, 93, 100** | 0, 2, 0 | 5, 5, 5 |

Ordinary levies (CombatHarness `LEVY_HARNESS_SCENARIO=travel`, the 960-tile walk course carved into a ShipWorld copy,
15 levies: none, boots, wings, hooks; `LEVY_TRAVEL_FROM=20 TO=920 CMDFAR=20 NOHOP=1`):

| run | arrived | mean / max arrival | route nodes | planner routes | pathfinder calls | stuck | exceptions |
|---|---|---|---|---|---|---|---|
| be125a6 run 1 | 15/15 | 77.4 / 93.4 s | 84218 | 105 found | 83 | 0 | 0 |
| be125a6 run 2 | 15/15 | 77.2 / 93.2 s | 84121 | 105 found | 84 | 0 | 0 |
| mid-pass build | 15/15 | 77.5 / 93.0 s | 84362 | 105 found | 80 | 0 | 0 |
| final | 15/15 | 77.2 / 93.3 s | 83699 | 105 found | 84 | 0 | 0 |

The final build sits inside the baseline's run-to-run spread (spawn positions jitter). (The world this scenario used to
run on, LevyTest.wld, is not on this machine; `harness.sh` in the lab dir ran it on a ShipWorld copy, so these numbers
are not comparable with the first audit's 5810-tick table, only with each other.)

Agent-only by construction: the shared files changed are `Pathfinder.cs` (inside `ExpandAgent` and its `AStand`, used
only by the agent profile) and `SoldierNPC.Movement.cs` (three lines, each behind `Abilities.AgentNav`); the rest is in
`Common/Agents`.

## What the earlier open cases turned out to be

- **walk02 deaths** (OBSERVED): spikes. The hazard scan finds 13 spike tiles around the pair and the death event says
  "died of a hazardous tile (spikes, a trap or similar) at (3750,857)". The oracle and the route search both treated
  spikes as floor. `real14` is the same (36 spike tiles; it was booked as a hostile kill before). `real02`, `real03` and
  the desert digs die on Rolling Cactus (tile 484, 26-66 of them around those starts). Agent routes now keep off every
  tile that hurts on touch; a pair whose only walk crosses spikes is refused or worked round.
- **walk10** (OBSERVED, fixed): the route falls straight down the column under the body (`p0=(0,8)`), the body rests on
  the hole's edge (`dropWhy=solid-under-edge`, no platform, so the platform nudge does not apply) and stands still. The
  agent nudge off the edge fixes it (walk10 arrives in both after runs).
- **vinerope_shaft** (OBSERVED): not a rope-run bug. The stone cap over the vine sits at head height for the step off the
  rope onto the ledge: from the rope's top (feet a row below the ledge) the body has to rise a row, and in the rope's
  column that row is the cap. The route planned the exit because the rope's row-up exit only checked the destination
  column; the hop off hit the cap and the body fell back down the shaft every time (the "stall, ban, replan" loop; the
  rope run itself climbs fine). `climb_out` and `climb_rope` end the same way ("the hop off ... fell short"). The exit
  rule now checks the rope column too; the route is then partial, which is the truth. With a pickaxe a player mines the
  cap (one block): the trip planner does not plan that yet (rope cells have no dig edges), so `vinerope_shaft` go still
  fails (it now tries stairs up the shaft wall and runs out of time). The centring of the rope run off the shaft wall is
  kept (INFERRED harmless; it is not what blocked the climb).
- **desert-cave digs** (`real-dig1`, `real-dig3`, OBSERVED from the traces): hypothesis (b) holds: the dig opens into a
  cave and the body drops below its goal row (real-dig1 ended 11-13 rows under it); then the "up" step has no block to
  step onto in open air, so the stairs go level and the body walks back and forth under the goal (the 300-450 tiles of
  "wandering"). Hypothesis (a) (sand refilling) adds to it (sand columns over the dig), (c) was not seen. Fixed in
  `dig_to`: a block is placed for the step, and a step that opens onto a safe drop is walked off. real-dig1 is now
  no longer wander (real-dig1 path 398 -> 0 tiles, 90 s -> 7 s; real-dig3 441 -> 27 tiles in the last after-run) but
  they still do not arrive: both end "gave up after 401 steps" (see below).
- **return_home pairs**: the old pairs put home on a sky island and behind cliffs (the world spawn the lab sets). With the
  travel planner two of the four old pairs now arrive (one by bridging a 17-wide gap). The new pairs (`real-home2-*`, on
  the surface, walkable both ways by the oracle): 4/4 after the first after-run, 3/4 in the second (home2-1 failed on a
  desert surface with cacti: the hazard rule then counted cactus, which does not hurt in a normal world), 4/4 in the
  final run.
- **Slimes on the road** (OBSERVED, `AL_ONLY_AGENTFIX=1 AL_TRAVEL_ONLY=3`, the 150-tile strip with 5 slimes, travel
  mode): with the hop and the road fight off (`LEVY_AGENTHOP=0 LEVY_ROADFIGHT=0`) the three trips took 3080, 1988 and
  2516 ticks, 11-26 polls suspended for a fight, HP at the end 43, 47, 73, westward drift up to 21 tiles. With them on:
  768, 847 and 761 ticks, no fight at all, HP 92, 93, 100, drift 0-2 tiles, the five slimes left alive. All agentfix
  travel checks pass both ways.
- **Ada's freezes** (lab `--move-part freeze`, two runs): none of the candidates freezes the body. A stone block in the
  body's head row or feet row (the box overlaps a solid tile), three sand blocks dropped on its head, the body put over
  a 2-wide hole resting 3 px on the edge, and a sloped floor: in each, hold right walks 8-15 tiles, jump lands, go_to
  arrives. So the remaining candidates are the ones not reproduced here: a latched grappling hook (not attempted: needs
  a hook in the agent's slot and a cast), and states the lab cannot set up by hand (a body inside a tile after a
  world event, a held-key state left over from a cancelled action). INFERRED: the slope fix of the last pass was the
  likely cause of run 5.

## What still fails (hypotheses)

- **Long trips through rock take longer than the lab's 45 s go trial** (real go: 12 timeouts in the final run).
  Half are productive (real06 56 -> 28 tiles from the goal, real13 45 -> 10, real16 65 -> 44, real19 80 -> 31, real20
  93 -> 29, real22 42 -> 17 when cut); half sit (real01, real02, real08, real17, real18, real23). Hypotheses for the
  ones that sit: (a) a dig leg's step the body cannot get onto in a cave (the desert-dig failure below); (b) build-up
  legs in open caves wobble (paths of 260-400 tiles while climbing a few rows); (c) the plan is redone after each leg and
  can alternate between two ways round (no hysteresis yet). The no-headway rule (8 s, 15 s while mining in place) keeps
  each stall short but they add up.
- **vinerope_shaft with a pickaxe**: needs dig edges from rope cells (climb the rope, mine the cap, step off).
- **A deep dry shaft with rope** (`hell2_dry` / `fall_lethal` with the rope kit): a player hangs rope down a shaft; the
  planner has no "rope down" edge, so it digs a shaft beside it (it reaches the bottom at about 45 s, the trial's
  limit). Proposal: a rope-down edge (rope from the edge to the floor, as `dig_hold` already hangs rope behind it).
- **sand_tunnel go**: digs under the sand plug and loses time to sand falling into the steps; reaches within 11 tiles in
  40 s. The falling-column cost makes the planner avoid the plug; DigTo's own steps still open the sand above.
- **The desert digs** (real-dig1, real-dig3) end "gave up after 401 steps" within 7-28 s with the body barely moving:
  the step plan repeats without a step being made. Hypotheses: (a) the stair block's placement fails (the step tile
  overlaps the body's own box by 2 px, or nothing beside it to place against) and the fallback plans the same level step
  again; (b) the safe-drop landing is refused (a Rolling Cactus beside it) and the step is planned again; (c) sand from
  above refills the step every plan. INFERRED; the trace to tell them apart is the dig's own steps, not logged yet.
- **Planning cost on long real trips**: up to a few hundred ms in total for a trip (spread at 2000 nodes a tick); the
  plan is made again after every work leg (5-15 a trip).

## Proposals that touch ordinary levies (not applied)

1. **Touch-damage tiles in `PathSearch`**: levies plan over spikes, thorns and Rolling Cactus the same way (the
   `SoldiersTakeTileHazards` config is on by default, so they bleed on them). The agent rule (`PathSearch.AHazard`) is
   ready to share.
2. **A body perched on a hole's edge** where the route falls down the hole: the agent nudge (`AgentHoleNudge`) applies
   to any route-following body; the platform-only nudge leaves levies standing there too.
3. **Rope row-up exit**: only agent routes have rope edges; nothing to change for levies.
4. **Hop over a hostile on the road**: levies fight what they meet, so it matters less; for a levy under a Hold-fire or
   a travel order the same rule would stop the walk-into-a-slime knockback loop.

## The agentlink lab (movepass2)

Full run with `-b`, `AL_TIMEOUT=6000`:
- first run (build of 800a19c): 504 pass / 10 fail. Seven were checks that asked go_to to refuse what it now does (dig
  down a 45-tile pit with hp kept, build out of a nine-deep pit, climb out of a sealed cell to the nearest ground) or the
  loot detours, whose reach check did not snap a chest or ore target to the ground beside it (fixed: `QuickReach` snaps it
  as the short search did; `AL_ONLY_COMPANION=1` 52 / 0 after). The three refusal checks now ask a `walk_only` go_to (the
  45-tile pit check also accepts a safe dig down).
- final run (build of bb3d825): **512 pass / 2 fail**, 74 exception lines (the lab's own refused arguments and thrown
  recipe hooks; 72 in the first audit's run):
  - `companion 3: join takes the agent to the human ... (running, near them)`: the body is 48 tiles from the stand-in
    human 8 s after join starts. It passes when the companion section runs alone (52 / 0) and failed in both full runs:
    INFERRED order-dependent (the join's first move is a walk-only go_near; the explore reach check it runs between moves
    is the one changed here). Open.
  - `agentfix: go_to from the bottom of the shaft with a pickaxe and no Wood digs stairs out and arrives`: it passes when
    the agentfix section runs alone (25 / 0). In the full run the bag held blocks from earlier sections, the plan built up
    the 2-wide shaft, and every climb leg made no headway for 8 s (four of them, then the script's 40 s no-progress stop).
    Fixed after the run: two failed climbs (or bridges) and the rest of the trip plans without them, so it digs stairs.
    Not re-run in a full lab.

## Real moves (merged from `realmoves`, 361 cases of Ada's and the squad's own movement calls on their own worlds)

`tools/agents/realmoves/run_bench.sh` on this branch at d1033f0, the same 361 cases, worlds, rewind and report script
as the benchmark's base (3.1.25) and head (3.1.26) runs. squad ran in two boots (the bench's shell was stopped after
110 of its 173 cases by a 2-hour tool limit; the other 63 ran with `--rm-only` on the same build and world). Data:
`docs/agents/realmoves/movepass2.jsonl.gz`;
`python3 tools/agents/realmoves_report.py docs/agents/realmoves/head.jsonl.gz docs/agents/realmoves/movepass2.jsonl.gz`.

| | cases | real run | base 3.1.25 | head 3.1.26 | movepass2 |
|---|---|---|---|---|---|
| **all** | 361 | 70 | 102 (calls 118/418) | 107 (calls 125/418) | **138 (calls 163/418)** |
| dig_to | 123 | 29 | 20 | 25 | **41** |
| go_to | 108 | 10 | 33 | 35 | **46** |
| go_to script | 25 | 2 | 9 | 10 | **12** |
| build_up | 28 | 11 | 9 | 9 | 10 |
| go_near (walks only) | 23 | 6 | 9 | 6 | 6 |
| bridge_to | 15 | 4 | 4 | 4 | 4 |
| explore (ends done) | 14 | 2 | 10 | 9 | 9 |
| return_home | 13 | 2 | 1 | 0 | 1 |
| mine_until (ends done) | 7 | 1 | 4 | 6 | 6 |
| climb_out | 5 | 3 | 3 | 3 | 3 |
| oracle **foot** (a player walks it) | 149 | 32 | 57 | 63 | **72** |
| oracle **dig** | 138 | 29 | 28 | 26 | **40** |
| oracle **build** | 32 | 2 | 2 | 2 | **9** |

- Against head: 31 cases fail on head and reach here, **none** reach on head and fail here. Against base: 49 gained, 13
  lost, and all 13 are cases head already lost ( seg2-026/027 go_near to a flooded floor, which walks only;
  seg2-042 / seg1-059 / seg2-021 explore; seg3-030 and seg2-010 digs; squad-029/030 / squad-058 / seg1-018 in and by
  Ada's house; seg2-039 return_home; squad-158 the go_to script); of head's 15 losses two are won back here (seg1-073 dig, seg2-020).
- End classes (head -> movepass2): "stuck at ... a way exists, but the body could not get past" 40 -> 26, "no path"
  34 -> 11, dig "cannot get onto the next step" 37 -> 32, dig "gave up after 401 steps" 31 -> 36, still busy at the
  limit 16 -> 32 (long digs and builds; the bench's go_to limit is 20 s + 0.6 s a tile), deaths 1 -> 3.
- The three deaths (seg1-037/038/039: go_to from a pond shaft 40-50 rows down) were planned falls into water that was
  still running down the shaft (the rewind puts water back as full tiles; it drains while the body falls): the body met
  the floor before the water. Fixed after the bench (78ddc49): a fall past the safe fall needs a settled pool (deep at
  the landing and the row over it, deep down to its floor), in the trip planner and the agent route search. Re-run of
  those three on the fixed build: no death, all three arrive at (3200,603) by digging 15-51 blocks and bridging 2 (the
  bench counts them as not reached: its goal row is 601, the stand the go_to picked is 603).
- Ada's house and the pit east of it (squad-005/026/062/084/100/108/204/210, seg1-018, squad-058): still mostly failing,
  and not consistently between runs (on the fixed build, nine of them re-run twice: squad-029/030/062 reached in one or
  both, squad-100 lost the bridge it made in the bench). OBSERVED: the route planner finds a walk the walker cannot
  carry out at (3215,403) ("a gap ahead with no floor in reach") and at (3198,404); the travel planner's own walk model
  agrees with the route there, so the stuck walk is planned again on foot until its bans run out. Two changes after the
  bench (8cd9ca8, measured only on those nine): a walk leg the path cap refuses (squad-030/062: "181 tiles for a goal
  10 away") is planned again with work instead of ending, and a climb that returns without raising the body fails
  instead of looping the plan (squad-068: 40 plans in 3 s). Hypotheses for the gap at (3215,403): (a) the gap-jump
  executor needs a run-up the house wall does not leave; (b) the body's 2-column width at a 1-wide floor gap under a
  platform; (c) a door frame or furniture tile the route counts as passable. INFERRED.
- seg3-030 / seg2-010 (dig "cannot get onto the next step" straight down): the straight-down dig now mines a platform
  under the feet (d1033f0, measured in the bench: seg3-030 still fails, so a platform was not (only) the cause there;
  INFERRED next candidates: the rope ladder in that shaft, or the step's column 2 wide with one side a wall the body
  overlaps).
- go_near is unchanged (it walks only, as the scripts' loot detours and joins need); its cases stay at 6/23.

# movepass3 (from c412095: movepass2 + realmoves merged)

Goal: agent movement on real terrain (Ada's house and the pit east of it first). Every number below is re-measured on c412095 (the baseline) and on the
final commit; one run each unless it says otherwise. Data: `docs/agents/realmoves/{c412095,movepass3}.jsonl.gz`;
`python3 tools/agents/realmoves_report.py docs/agents/realmoves/c412095.jsonl.gz docs/agents/realmoves/movepass3.jsonl.gz`.

## What changed (all agent-only; each has a `LEVY_*=0` switch)

1. **A body wedged where the planner says it cannot stand** (`Wayfinder`, OBSERVED): after a trip placed a block beside the shaft's floor the body stood in a
   one-tile gap, `AStand` was false for the start cell, the search expanded one node and returned "Failed". The start cell now counts as a stand when the body
   is in it and a floor holds it, so the plan mines the block (a player does).
2. **One climb method, counted the way the leg will use it** (`Wayfinder.ClimbPlan`, `TravelAction.StartLeg`; `LEVY_WOODCRAFT=0`): platforms (those in the bag,
   about 3 rows each, and platforms made by hand from Wood, a row each), else blocks, else rope. The plan used to add rope, platforms and blocks together while
   the leg picked one (rope 40 and 2 blocks planned a 24-row climb that ran as a 2-block pillar). A leg with Wood and no platforms now makes them
   (`CraftAction.Start` directly: `body.Craft` replaces the running trip). Not counted where spikes lie in the plan window (OBSERVED, see Numbers).
3. **The climb script stops a climb that does not rise** (`Climber`, `LEVY_CLIMBWATCH=0`): a rope or platform climb with no new row in 8 s is cancelled and the
   stairs are dug (a rope in an open shaft hangs from nothing; the climb sat 40 s at 2 rows).
4. **go_near travels** (`GoNear(tile, reach, walkOnly)`): same plan as go_to; done when the walk cannot finish at its stand tile but the body is within reach.
   The scripts (explore, gather, loot detours, follow, join, build) and the work system pass `walkOnly: true` and are unchanged.
5. **Executor (SoldierNPC.Movement, AgentNav only)**: a gap jump lands on a floor up to 4 rows lower or a ledge up to the jump height higher
   (`LEVY_LOWLANDING=0`), not on a spike-touching cell; a body perched a row above the ground steps down under an overhang where its planned route goes
   (`LEVY_STEPDOWN=0`).
6. The path-cap refusal says "route" again ("refused: the route to (x,y) is 87 tiles long for a goal 86 tiles away (cap 26)"); it is made at plan time,
   before any digging.
7. Lab: `--rm-probe`, `--rm-probe-box`, `--e2e-stop-after`, `--fix-bag`, `--shaft-probe`; the real-move lab clears the agent's memory of placed furniture
   per trial; the companion "follow ends" check waits for the script's end event (human_left arrives just before it).

## Priority 0 (OBSERVED)

- `agentfix: go_to from the bottom of the shaft with a pickaxe and no Wood digs stairs out`: reproduced with `AL_ONLY_E2E=1`. Two causes: (1) the earlier
  return_home had left a block in the 2-wide shaft; the body stood in a 1-wide gap and the plan failed at its first node (point 1); (2) the bag held rope
  from earlier sections, the plan counted it for a climb the leg ran with 2 blocks, and the script's rope climb sat without headway (points 2, 3). After the
  fix return_home climbs on platforms made from the Wood (about 30 s; it took 170 s of digging) and the no-Wood go_to arrives (32-56 s).
- The path-cap check passes (point 6).

## Numbers

Real-move benchmark, 361 cases (reached):

| | 3.1.25 base | 3.1.26 head | movepass2 d1033f0 | **c412095** | **movepass3** |
|---|---|---|---|---|---|
| all | 102 | 107 | 138 | **139** | **155** |
| dig_to (123) | 20 | 25 | 41 | 40 | 40 |
| go_to (108) | 33 | 35 | 46 | 50 | **56** |
| go_to script (25) | 9 | 10 | 12 | 11 | 10 |
| go_near (23) | 9 | 6 | 6 | 5 | **14** |
| build_up (28) | 9 | 9 | 10 | 10 | 10 |
| explore / mine_until / return_home / climb_out / bridge_to | 10/4/1/3/4 | 9/6/0/3/4 | 9/6/1/3/4 | 9/6/1/3/4 | 10/6/2/3/4 |
| oracle foot (149) | 57 | 63 | 72 | 72 | **84** |
| oracle dig (138) | 28 | 26 | 40 | 41 | 41 |
| oracle build (32) | 2 | 2 | 9 | 9 | 11 |
| no goal (41) | 15 | 16 | - | 17 | 19 |

Flips against c412095: 23 gained (seg1-004/014/018, seg2-009/016/018/026/027/054, seg3-001/015, squad-000/005/026/058/084/085/092/093/136/156/221/223) and 7
lost (squad-017, 029, 076, 099, 123, 143, 192). End classes (c412095 -> movepass3): "stuck ... a way exists" 25 -> 14, dig "cannot get onto the next step"
31 -> 30, dig "gave up" 37 -> 37, still busy 37 -> 39, no path 11 -> 3, deaths 0 -> 1 (squad-159, a go_to script).
An earlier run of the code before the spike rule (Wood counted everywhere) also reached 155 but killed the body on spikes in walk02-cavern, real14 (go and
script), real18 and real03 of the movement course; `LEVY_WOODCRAFT=0` removed all of them (OBSERVED, A/B on the course); the rule now leaves Wood out of the
plan where spikes lie in the plan window.

Movement lab (`AL_ONLY_MOVE=1`, course, walk, real, freeze): 200 trials, **170 pass, 122 reached, 2 deaths** (both Rolling Cactus at the start tile:
real05, explore2), 0 falls. course 107/117 ok (89 reached), walkable pairs 15/20 (15 reached, 0 deaths), real go 24/36, real scripts 24/27.

Full agentlink lab (`-b`, AL_TIMEOUT=6000), final commit: **513 pass / 1 fail**, 74 exception lines. The fail is `companion 3: join` (below). The run of the
commit before the spike rule: 514 / 0 (first run before the climb fixes had the shaft and path-cap checks failing).

Ordinary levies (CombatHarness travel, 15 levies on the 960-tile course, ShipWorld copy, same env as movepass2): c412095 15/15, 5689 ticks, planner
84453 nodes, 105 routes found, 81 pathfinder calls; final 15/15, 5689 ticks, 84186 nodes, 105 found, 81 calls. No ordinary-levy code changed: the shared
files touched are `SoldierNPC.Movement.cs` (each change behind `Abilities.AgentNav`) and `IAgentBody` / `WorkSystem` (the work system passes `walkOnly`).

## Ada's house and the pit east of it (OBSERVED unless marked)

Baseline c412095 on the 46 house cases of the sample: 20 reached; after the changes 25 (squad-005/026/084/085/093/156/058 gained, 017 lost).
- "a gap ahead with no floor in reach" at (3215,403): the route jumps from the 2-tile bump into the 3-wide shaft (x 3212-3214) and lands on the porch two rows
  lower; the executor only jumped gaps whose far side was level. Fixed by the lower/higher landing (point 5). The same hole between an agent-built platform
  ladder and a wall (seg2-016, 018) was the dig's "cannot get onto the next step (x+2, y-1)": a gap whose far side is a row higher.
- "a low overhang" at the east door (squad-108): the door is 3 tall at x 3197 (y 403-405); the body stood on the platforms (feet row 404, one above the grass)
  and the look-ahead refused the wall over the door although stepping down one row clears it. Fixed (point 5).
- "181 tiles for a goal 10 away" (squad-062/066/202/204/210): the body is in the pocket under the west end of the house; the only walk is round the roof.
  With work the plan climbs 1-2 rows at (3185,406); those climb legs fail ("did not raise the body": a 1-row climb is a step the body cannot take with the
  platform it holds) and the plan is made again 8-12 times until the bench's 25 s run out. Still failing; INFERRED: the 1-row climb edge should be a jump
  edge (the planner's jump loop starts at 2 rows) or the leg should hop.
- Stuck at (3225,406) (squad-034/110/111): the body falls into the notch beside the mound at x 3226-3227 (open to the sky) and the next waypoint is straight
  up 5 rows past a grass block at (3225,402) that overlaps the 20 px body. INFERRED: the executor should step to the clear side of the ledge before a jump up.
- Variation between runs (OBSERVED): squad-029/030 (go_to 125 tiles east from (3224,401)) pass alone and in most sequences, and fail ("stuck at (3217,403)
  on the way to (3217,407)") when squad-021 (a go_to cancelled at the time limit in the pit) runs before them, in 3 of 4 runs; with a route probe added to the
  trial they passed. The agent's memory of placed furniture is not the cause (cleared per trial, still fails). Not found; INFERRED: state a cancelled trip
  leaves in the body (route or ban state); the lab's class map of the box is identical in the passing and failing runs, so not the terrain.
- A table or work bench in the house comes into the bag on 6 arrivals at (3193,404) (squad-084/093/094/100/116, "bag: +1 Work Bench"): a leg mines or
  replaces furniture standing on the goal cell. OBSERVED, not fixed; it breaks the rule that furniture is never dug.
- The bench counts arrivals at (3193,404) for goals at (3193,402) (squad-108/129) as not reached by its own two-row rule.

## Stuck "a way exists" and dig "cannot get onto the next step"

- The 38 movepass2 stuck cases by the executor's words: gap with no floor 8, step higher than jump 5, low overhang 3, wall 1, unspecified 11. The gap and
  overhang ones are fixed in this pass (25 -> 14 stuck in all).
- Dig steps (33 in movepass2) by shape: (0,+1) straight down 11 (5 start wet), (+-2,0) 9 (a one-wide hole or a ledge between the body and the step; fixed
  for the platform-ladder cases), the rest diagonals into caves. 30 remain.
- The remaining "gave up after 401 steps" (37) and "still busy" (39) were not re-classified here; the earlier tracker numbers (tiles and blocks over time) stand.

## go_near, deaths, companion 3

- go_near: 5 -> 14 cases; seg2-026/027 (flooded floor) arrive within reach.
- The deaths in caves (walk02, real14, real18) are spikes; they come back whenever Wood-made platforms are planned near spikes (above); none in the final
  course run. The two remaining are the lab putting the body down on a Rolling Cactus.
- `companion 3`: two checks flake in the full run. (1) "follow ends when the human leaves": a test race (the wait ended on human_left, which arrives just
  before the script's end event); fixed in the test, passes in both final runs. (2) "join takes the agent to the human": 8 s after the join starts the body is
  39-48 tiles from Eve and its status says "go to chest #179", "looted 2 chests, 1 crystal, 3 ore tiles, walked 130 tiles": INFERRED, the join script's loot
  detours take the body away from the human. It passes in some full runs and alone. Not movement; not fixed. The chest check `player 4: a chest that stays in
  use` failed once in a loaded run (a 75 s wait, empty events) and passed in the others.

## What still fails (biggest first; INFERRED unless marked)

1. Long digs and builds past the bench's limits (39 still busy, 37 dig "gave up after 401 steps"): not re-classified here.
2. Dig steps (30): into caves, onto a drop or over a one-wide hole; wet starts.
3. 1-row climb legs that never raise the body (every pocket and ledge of the house, the top of the agentfix shaft): the planner offers a 3.5-tile climb where a
   hop or a step is right.
4. The house pocket and the mound notch (above); furniture removed on arrival; the squad-021 -> 029 order effect.
5. squad-076 (script go_to, lost: "stuck at (3296,485)"), squad-017 (a 4-row go_to in the pit, lost), squad-159 (a death in a go_to script).

## Proposals for ordinary levies (not applied)

- The gap jump to a lower or higher landing and the step-down under an overhang are agent-only; levies reach `TryGapJump` with the same level-only rule and
  refuse the same gaps.
- Touch-damage tiles in `PathSearch` (earlier proposal) remain the cause of every spike death seen here.

# movepass4r (from 3.1.27: agent pathfinding on real terrain)

Goal: the agent body gets where it is sent. Everything below is agent-only (`Abilities.AgentNav`, the agent profile of the route planner, or the agent's
own body actions); ordinary levies, WorkSystem and the scripts (`walkOnly`) are unchanged. The baseline is **regen327** (3.1.27 code on the regenerated
AdaCmp worlds, all four runs; `docs/agents/realmoves/regen327.jsonl.gz` on worktree-levy-stardust): 163 of 361. OBSERVED = seen in a trace or a bench
line; INFERRED = read from code or numbers, not seen.

How the failures were found: each failing case was replayed alone (`--rm-only`) with a trace of what the body did. `dig_trace`: every dig plan, walk, mine
and placement with the body's position and speed (`LEVY_DIGTRACETICKS=1` adds every tick of a placement). `LEVY_MOVETRACE=N`: every N ticks the body's box,
speed, ground, still reason, the executor's branch (`acc(dir,max)` / `blocked`), jump, block reason, goal, next waypoint and the tiles round the body.
Per trial, `switch_hits` counts where each switch acted. Most of the failures were a few pixels: the 20 px body over 16 px tiles overlaps a neighbouring
column by 2 px when it stands on a tile's centre, and the executor, the dig and the two planners each assumed something different about that.

## What changed (each has a `LEVY_*=0` switch)

Dig (`DigToAction`):
- `DIGEMBED` a block the body's own box reaches into is mined before the step (not the slope or half block it stands on). seg1-053/058/060/044: a body set
  down on its start tile's centre was 2 px into the wall beside it; every step assumed the body's own columns clear, mined only the columns past it, and the
  body never moved (OBSERVED, dig trace). `DIGEDGE` counts the body's columns as the tile collision counts them (seg1-003: 0.8 px into a third column).
- `DIGHOLD` a slope or tile corner that holds the body above a step down is mined after half a second without movement (seg1-025/026: hung 2-4 px over a
  cleared step in a flooded cave, "the step is under water"). `DIGLIP` a body held on the lip of the hole under its step by its 2 px over a solid block
  steps off that side (seg1-003; not off a table or an anvil: seg1-042). `DIGFEET` the feet on the step itself count as the step reached (seg1-036: 150
  ticks a step against a wall 1 px away).
- `DIGBRIDGE` (inherited) a step over a gap gets a block laid under it; `DIGBRIDGEFIRST` before the step's blocks are mined; `DIGANCHOR` from the floor's
  edge out when the piece has nothing beside it, or an open tile lies between (seg1-060/066/080, seg3-055/062: "a block needs a block next to it";
  seg2-035). `DIGSTOP` the body plants its feet on a step and `SINKGUARD` (executor) puts a body that sank a few px into a full block back on top (seg2-006
  slid off its bridge and sank through its own bridge blocks during a placement, OBSERVED per tick). `DIGDROPCAP` toward a level goal a step drops 3 rows
  at most.
- `DIGTREE` a block under a tree or clutter is cleared first (an axe fells the tree; without one the step goes straight down or steps aside, into a hole
  that leads down to a goal below, never across one). `DIGAROUND` furniture in a later step's way is dug round; furniture the body stands in is refused as
  before. `DIGBESIDE`, `DIGSTEP` (one step's "beside the hole", a floorless step walked down), `DIGSPIN` (inherited: an arrival that moved nothing counts).

Climbs and bridges: `PILLARTORCH` (a torch where the next block goes is knocked out: Belle's pillar), `PILLARALIGN` (in a 2-wide shaft slide the 2 px off
the wall instead of mining it every row: sq1220-108 28 -> 35 rows in 30 s), `PILLARWATER` (a block under the feet in deep water; a stop always says why:
Sydney's pillar stopped with an empty reason), `ROPELAND` (step off the rope's top only onto a floor above the start row: seg3-045), `CLIMBHAZARD` (no
build_up step beside a tile that hurts on touch; a climb stops before it rises into one), `BRIDGEMINE` (a block on the bridge's row is mined),
`BRIDGEREFILL` (other platforms or blocks when the bridge's own pick runs out: seg1-081). Inherited: `ROPEHOLD`, `ROPESTALL` (its stall mark started
unset, so every climbing tick counted and a rope climb was handed to blocks after about 7 tiles: fixed here, see Coordinator findings), `BUSTEP`,
`PILLARROOM`, `PILLARCLEAR`, `PILLARROPE`, `SWIMUP`, `CLIMB1`.

Travel, the executor and the planners:
- `DROPLIP` a body held on the lip of a drop steps off the floor's side. The aim past a drop waypoint took its side from the next waypoint, which in a
  shaft is straight down the same column: the side flipped each time the centre crossed it and the body jittered at +-0.08 px/tick for 40 s (seg1-024,
  seg1-037, seg1-039, seg3-017; OBSERVED, fine trace).
- `FALLFIT` both planners plan a fall only where the rigid body keeps a side it can lean to from row to row (seg1-037/039: a shaft that bends from the right
  of the column to the left under a lip). `LEDGEFIT` a walk off a ledge into a one-tile hole only where the body can lean away from the ledge (seg1-048: 4 px
  on the ledge, a block at head height past the hole). `HALFJUMP` one row less of jump from a half block (seg1-063: 6.5 rows from the real feet, refused as
  "goal above" for the whole trip). `JUMPFIT` a jump only up a hole the body fits through.
- `CAPREPLAN` a plan longer than the path cap is made again with work cheap before the trip is refused (seg3-010; Montiago's "237 tiles for a goal 53
  away"). `SWIMJUMP` / `SWIMTAKEOFF` out of a lake onto a ledge (seg3-041 34 s -> 4 s). `REACHSTOP` mine and place stop walking once in reach;
  `WALKNEAR` a walk's last three tiles count a few px as headway. Inherited: `HOPONE`, `JUMPLEAN`, `ROUTESTAMP`, `DROPPOOL`, `CAREFULMINE`.

Lab: `switch_hits`, the dig and fine traces above, and a second course row (`--move-part course2`: lake_ledge, lake_gap, lake_lip, place_pocket,
pillar_torch, dig_tree, bridge_bump; with the new switches off the lake, pillar_torch and bridge_bump stations fail, OBSERVED on 9fbdd3b).

## Numbers (real-move bench, 361 cases; regen327 vs this branch at b18bc9f, one run each)

| | regen327 | movepass4r b18bc9f |
|---|---|---|
| all | 163 | **252** |
| dig_to (123) | 39 | **88** |
| go_to (108) | 64 | **80** |
| build_up (28) | 6 | **17** |
| bridge_to (15) | 3 | **12** |
| go_near (23) / script go_to (25) | 17 / 9 | 19 / 10 |
| explore (14) / return_home (13) / mine_until (7) / climb_out (5) | 13 / 3 / 7 / 2 | 14 / 3 / 7 / 2 |
| seg1 / seg2 / seg3 / squad | 34 / 20 / 31 / 78 | 55 / 35 / 48 / 114 |
| oracle dig (195) / foot (93) / build (25) | 69 / 61 / 9 | 131 / 82 / 14 |
| deaths, falls | 0, 1 | 0, 0 |

Flips: 92 gained, 3 lost. The losses: seg1-035 (a 29-tile dig through a cave at the 90 s limit; regen327 also timed out, but ended within the bench's two
rows of the goal), squad-084 (go_to across the house, 10 s on regen327, timed out here after a bridge-and-dig plan), squad-208 ("arrived at (3188,410)" for a
goal in the air, one column past the bench's tolerance). End classes, regen327 -> this branch: dig "gave up after 401 steps" 34 -> 0, dig "cannot get onto
the next step" 31 -> 2, stuck "a way exists" 12 -> 5, blocked by a tile 11 -> 5, failed other 19 -> 6, timeouts (still busy) 35 -> 35, time limit 26 -> 24.

Re-check on the final code (dd241f3) of the 158 cases where a switch changed after b18bc9f had acted (rope, pillar, build_up, climb_out, DIGLIP, DIGAROUND):
regen327 50, b18bc9f 92, dd241f3 90 (3 gained: seg3-056, squad-165, squad-180; 5 lost: seg1-056, seg2-009, seg2-037, squad-166, squad-186; deaths 0). With
the other 203 cases as on b18bc9f, the final code reaches about **250 of 361** (regen327 163). seg1-056 (a 2-row climb that dropped back to its start
once the rope climb ended done without ground) reaches again on 055d200 (the lip rule): on the 33 build_up / climb_out / rope cases 055d200 reaches 19
(regen327 8, b18bc9f 19, dd241f3 18), no deaths, so the final code is at about **251 of 361**; seg2-009, seg2-037, squad-166, squad-186 lose at or near the time
limit or on a "no way" for a 1-2 row move (one run each). The three regen327 losses (seg1-035, squad-084, squad-208) still fail on dd241f3.

Gates on the final code (60b8257):
- Movement lab (`AL_ONLY_MOVE`, course + walk + real + course2): 219 trials. Against 3.1.27 (44332dff) on the 200 trials both have: reached 121 -> 137
  (17 gained, 1 lost), deaths 2 -> 1, falls 0 -> 0. The two deaths of 3.1.27 (real05, real-explore2, a Rolling Cactus at the start tile) are gone; the new
  one is real-dig2 (below). The 19 stations new on this branch: 17 pass as expected, and the two that expect a refusal refuse (dig_gap with no blocks,
  pillar_furniture).
- CombatHarness travel course (15 ordinary levies, 960 tiles, the ShipWorld copy), two runs: 15/15 arrived, 5720 and 5726 ticks, planner 105 routes found
  of 105, 84144 and 84118 nodes, pathfinder 86 and 84 calls; 3.1.27: 15/15, 5708 and 5714 ticks, 83621 and 84445 nodes, 84 and 86 calls (five runs span
  5689-5726 ticks). No ordinary-levy code path changed (every executor change is behind `Abilities.AgentNav`; the planner changes are in `ExpandAgent`).
- Full agent lab (`-b`, 60b8257): 512 pass / 2 fail, 74 exception lines (the lab's own injected faults, as in movepass3). The fails: "explore: a hostile
  the body cannot see (inside rock) does not suspend the script" (it fails on the base in the moveplan builder's lab too; not movement), and "craft:
  build_up climbs the shaft by rope", whose cause is fixed after this run (dd241f3, see Coordinator findings); the craft section alone on dd241f3: 22 pass / 0 fail (all four rope checks pass).

## Coordinator findings handled

- `agentfix: dig_to still refuses to dig out from under furniture it did not place` failed on b18bc9f (found by the moveplan builder): `DIGAROUND` stepped
  aside and dug down beside the world's Work Bench the body stood in. Furniture in the body's own columns and rows is now refused as before (d83ecdd); the
  agentfix section alone passes 25/0 (OBSERVED). seg1-042 (Ada's anvil under the body) is refused again, as on regen327.
- The two craft rope checks (build_up climbs a 15-tile shaft by rope; climb_out by rope) failed on this branch, both from the inherited `ROPESTALL`:
  (1) its stall mark started as NaN, so every climbing tick counted and the climb was handed to blocks after 40 ticks, about 7 tiles up, and the pillar took
  the rope down (fixed in 60b8257); (2) at the goal, "no ground to step onto from the rope within 4 tiles" also handed the climb to blocks: at a shaft's
  mouth the feet are level with the ground's top row, so no step-off qualifies at that row, every time (the full lab on 60b8257 and the integrator's 21/1 on
  60d66cd4 fail with this message). Not timing and not terrain: the rule is deterministic there. dd241f3 ends the climb at its goal as 3.1.27 did.
  `ROPELAND` only refuses step-offs onto a floor lower than the start row and is not involved. Reproduced with `AL_ONLY_CRAFT=1`: d83ecdd 20 / 2; with
  `LEVY_ROPESTALL=0` 22 / 0; dd241f3 22 / 0 in each of three runs, the rope climb the same each time (15 tiles by rope, 16 pieces). 055d200 keeps the
  handover where no ledge is at the lip (seg1-056) and ends done at a shaft's mouth: craft 22 / 0 in each of two runs.
- Deaths in the movement lab on this branch alone (d83ecdd, the real part): real-climb2 died "of a hazardous tile" at the desert's top after a faster climb
  than regen327's (57 rows against 37), and real-dig2, from the same start 3 s later at 9 life; real18-cavern did not die (two runs). `CLIMBHAZARD` stops a
  climb before it rises into a tile that hurts on touch (23bb414): on 60b8257 real-climb2 lived, but real-dig2 still died 0.9 s in, at the start, "of a
  hazardous tile" (OBSERVED: `DIGEMBED` found five blocks inside the body's own box at the start and mined two before the death). The real part runs
  climb_out, then dig_to, from the same start without restoring the ground: the climb had been handed to a pillar (the rope rule fixed in dd241f3) and left
  blocks in the start's column. On dd241f3, real-dig2 alone and real-climb2 then real-dig2 both reach, no death (OBSERVED, `--move-only` now picks single
  real trials). The tile that hurts there was not identified.
- Respawn spread (rc328, 2 distinct columns): `AStand`, `AFit` and `AHazard` are unchanged on this branch (diff from 44332dff); `SINKGUARD` moves a held
  body up only, never sideways. INFERRED: not this branch. AgentSafeRespawn is not on this branch, so it was not run here.
- The moveplan builder found that the one-tile "no way" and the 13-minute lake pocket of the squad run were the combat AI holding an unreachable target;
  their AGENTMARCH fix is on their branch. My own reading of the one-tile case (a queued place whose walk failed "no way") is consistent with it.

## What still fails (biggest first)

1. Long digs and trips past the bench's limits (35 still busy, 24 time limits): a 60-70 tile dig with a copper pickaxe needs 3 rows of blocks a tile at
   30-45 ticks a block (a player's own pace, OBSERVED in the dig traces); return_home scripts (10 of 13 fail at 75 s).
2. Goals in the air: go_to arrives at the nearest standable tile 3-4 rows under the goal and the bench's two-row rule counts it as not reached (seg1-036,
   seg1-038, seg1-063, squad-016/021/111; INFERRED a bench rule, not movement). A dig past a goal in the open (seg2-010, seg1-054) cannot stand there.
3. Ada's house: seg1-018 plans a jump through the roof. The view record names the roof's tiles "Trees" (palette 1), and the bench rebuilds the roof from it
   (INFERRED: the record's palette, not the planner).
4. Furniture the dig must not break: Ada's water droppers under the next row (seg2-024, seg1-007); refused by design.
5. The squad run's explore that circled one pocket or drifted 200 tiles: explore marks a frontier tile bad only when QuickReach says no, and its walk is
   walkOnly; not measured here (INFERRED from Builtins.PlanExplore).
6. Variance: cases near the time limit flip between runs (seg1-025, seg1-037, seg1-080, seg2-037 each reached and timed out on different runs of nearly the
   same code); one run per build is not enough to call a single flip.

## Proposals for ordinary levies (not applied)

- The lip: `ResolveLocalGoal`'s aim past a drop waypoint takes the same coin toss for every levy; a levy routed down a shaft can jitter on the lip the same
  way (INFERRED; the CombatHarness course has no shafts). `DROPLIP`'s side test would apply as is.
- A body set on a tile's centre is 2 px into a wall beside it (Regroup, Leisure, Sit set `NPC.Bottom`; INFERRED).
- `FALLFIT` and `LEDGEFIT` are planner rules of the agent profile; the levy profile has the same AFit-per-row gap for its own (narrower) body checks.

# moveplan (from movepass4r e178866): the planners and the walk executor against the 12-20 squad run

Goal: the five movement failures the six-agent squad run reported on Levy 3.1.27 (levy-squad-01). The planners (agent profile of
`Pathfinder.cs`, `AgentWayfinder.cs`, `AgentTravelGo.cs`) and the route follower / walk executor (`SoldierNPC.Route.cs`,
`SoldierNPC.Movement.cs` behind `Abilities.AgentNav`) are this pass's; dig, climb, pillar, swim and place belong to movepass4r. Every change
is agent-only and has a `LEVY_*=0` switch.

## The case set

- `realmoves/sq1220/`: `realmoves_extract.py --root /home/user/moveplan-lab/runs --runs sq1,sq2` over the run's two stretches
  (`sq1` = run-20261220-200352 on the 21:15 autosave, `sq2` = run-20261221-020517 on the end world): 368 cases (516 calls).
  The bench takes all but explore (8 per run): 308 cases.
- `realmoves/extra_cases.py` + `sq1220/extra_spec.json`: cases the extractor does not make (a place step's walk, the reported spots),
  with the kit and terrain of that tick. A case may name `hostiles` ([type, x, y]): the lab spawns them after the rewind and does not
  clear hostiles during that trial (`agentlink_test.py`, real-move lab).

## The five failures (OBSERVED unless marked)

1. **"no way" for a one-tile move** ((3692,518) -> (3693,518), a2, tick 122393). It was a `place` step's walk, not a go_to. The text
   "the route planner found no way" is `WhyNoPath`'s last fallback, given whenever a walk made no headway for 8 s with no route in hand.
   The body did not move at all: for the whole minute before, and the 8 s of the walk, its sample shows state Engage with target NPC 12, a
   Blue Slime 20 rows down through rock (view record `en`, x 3692.9 y 537.6). An agent action's goal is only read in `ThinkOrder`, which
   runs after the fight checks: while the combat AI held a target, it held the body. In the lab the walk passes on base with hostiles
   cleared (as the real-move lab always ran); with the slime spawned where it was, base walks a 4-tile go_to in 14.3 s over 65 tiles
   (`x1-go4-h`; 1.4 s without it).
2. **Calypso boxed in at (3380,408) for ~47,000 ticks.** Same cause. Her sample shows Engage with target NPC 15 from tick 14,000 on,
   two enemies 21-24 tiles west (types 333 and 878) on the ground below her mound; every go_to failed after exactly 8 s ("the route planner
   found no way", "a gap 23 tiles wide": `WhyNoPath` measured from a body in mid-hop), and her explore ran 0 moves ("suspended for fights
   77 s of 77 s"). There was no lake in the view record or the pristine world at that spot (INFERRED: the agent read the mound's drops
   as water). In the lab with hostiles cleared every one of her calls passes on base.
3. **"no headway for 8 s" / "a way exists, but the body could not get past".** Several causes; the ones found and fixed:
   - the route follower handed the movement code its path only when the leg's end moved; on a short route that end is the goal and
     never moves, so a waypoint the body had jumped past stayed at the head of the path and the body turned back for it (sq2-000);
   - a jump's takeoff waypoint counted as passed from 36 px off, a row lower and two columns over, and the body stood under the landing
     with a block over its head (sq2-054);
   - a body resting 2 px on the block beside its centre column (over a hole) had no floor under its centre cell: the plan failed at its
     first node and the trip fell back to a plain walk that stuck (sq2-055).
4. **"route refused, 237 tiles for a goal 53 tiles away".** OBSERVED in the run: a walk leg of a trip to (3830,458) (from (3692,518));
   the route planner's way to the leg's end went 62 tiles back west, as far as (3695,519). That one was a real detour, and the cap did
   what it is for. On base a walk leg refused by the cap is already planned again with work (movepass4r, LEVY_CAPREPLAN). The second
   call (a go_to to the trees 48 rows up with the cap off, "no path: the goal is 48 tiles up") still fails on base and on this branch: the
   plan's climbs are refused by build_up twice (a Magic Water Dropper hangs over the column, "build_up made no headway") and after two
   failed climbs the trip plans without climbing (zigzag digs, 60 s limit). The cap itself now counts across plus up (below).
5. **explore drifting or circling.** Its targets were tiles in view checked one at a time with the short search (three tries, then
   walked anyway); a cave run near the surface scored per tile across like per tile down, and the view is wider than tall, so the far
   side won (sq1-054: 586 tiles walked, +475 x in 45 s). The targets now come from the planner (below). The surface drift is unchanged
   in the replays: no frontier tile below the surface was in view (INFERRED: a cave run that finds none should say so or dig down; a
   design question, not changed).

## What changed (agent-only, each with a `LEVY_*=0` switch)

- **AGENTMARCH** (`SoldierNPC.Brain.cs`, `SoldierNPC.Agent.cs`): while an action walks the body somewhere (a go_to, a trip's leg, the walk
  to a tile it mines or places) the combat AI's footwork gives way to the walk, the way a regular's map order already does
  (`MarchWhileEngaged`): the weapon still fires at the held target, the body goes where the action asks. A target the walking body
  cannot see is let go, so a script never waits on a fight behind rock. No action running, or a wait or a hold: the combat AI fights
  as before.
- **REFEED** (`SoldierNPC.Route.cs`): the path handed to the movement code starts again at the route's next waypoint once the route has
  passed its head.
- **TAKEOFF** (`SoldierNPC.Route.cs`): a jump's takeoff waypoint is passed only at it or above it, unless the body's own column is open up
  to the landing.
- **STARTEDGE** (`AgentWayfinder.cs`): a body resting on the block beside its centre column starts the plan on that column.
- **CLIMBHEAD** (`AgentWayfinder.cs`): a platform climb is not planned under a block build_up will not mine (rows 4-6 over the feet:
  furniture on or under it, no pickaxe), the check build_up makes before it rises.
- **CAPCLIMB** (`Walker.CapBase`, `TravelAction.Decide`): the path cap is a multiple of the tiles across plus the tiles up or down, not of
  the straight line ("cap 244 = 3 x (53 across + 3 up) + 40 tiles"). A body moves on the tile grid, so a climb 48 up and 20 across is
  at least 68 tiles long however straight it goes; a way round several times that is still refused.
- **EXPLOREPLAN** (`Builtins.cs`, `Wayfinder.BeginReach`): explore's targets come from a walk-only flood of the planner from where the
  body stands: a tile it cannot walk to is no target, a detour counts against a target, and `down` takes only tiles at least two rows
  below the feet (else it digs down, as it did when nothing open was left). **EXPLOREDEPTH**: a cave run counts a tile down as the
  view's width over its height tiles across.
- Lab: `realmoves/extra_cases.py`, case `hostiles`, `sq1220/` cases.
- Tried and taken out after an A/B (each lost a case base reached and reached none base missed): walking a trip's walk legs on the
  plan's own cells instead of the route planner's (LEGROUTE: sq1-057), a swimming body ducking under an overhang (SWIMDUCK: sq1-094),
  closing a failed climb's whole column to the next plan (CLIMBBAN: sq2-055 reached only with it off).

## Numbers

Real-move bench (308 cases of sq1220, tML 08, hostiles cleared, one run each). base = e178866 (movepass4r at the branch point),
head = c8ea368 (this pass's first set alone, before the merges), tip = 644b11b (this pass plus movepass4r up to b18bc9f; CLIMBBAN
taken out after it):

| | base | head | tip |
|---|---|---|---|
| all | 163 | 163 | **173** |
| go_to (172) | 84 | 81 | 86 |
| go_near (42) | 32 | 34 | 34 |
| dig_to (45) | 17 | 17 | 22 |
| oracle foot (136) | 110 | 110 | 111 |
| oracle dig / build | 33 / 4 | - | 39 / 6 |
| deaths | 0 | 0 | 0 |

Flips base -> tip: gained sq2-000, sq2-054 (REFEED, TAKEOFF), sq1-127, sq2-031, sq2-068, sq2-084, sq2-087, sq2-138 (go_to / go_near;
REFEED and CAPCLIMB acted, the merged movepass4r executor changes too), sq1-036, sq1-202, sq2-062, sq2-076, sq2-081 (digs: movepass4r's,
no switch of this pass acted), sq2-074 (explore); lost sq1-087 (go_near, deterministic: passes with every switch of this pass off and
with only the climb switches on; fails with REFEED and TAKEOFF on and in each single-switch A/B), sq2-055 (go_to, 48 s limit: lost to
CLIMBBAN; with it taken out, the pushed tip, it arrives in 17.5 s, as do sq2-000 and sq2-054 in 4.0 and 4.5 s), sq2-155 (a dig), sq1-205 and sq2-121 (arrived, counted short by a row).

A/B on the tip build (the switch off against the tip bench, the cases where it acted, at most 12 per run):

| switch | cases | reached on / off | flips |
|---|---|---|---|
| AGENTMARCH (hostile cases) | 4 | 3 / 3 | none; x1-go4-h 1.4 s and 3.5 tiles vs 14.3 s and 45 tiles, x2-far-h 15.4 s vs 27.7 s |
| REFEED | 24 | 15 / 15 | none; sq2-000 4.0 s vs 8.2 s |
| TAKEOFF | 24 | 15 / 14 | sq2-054 only with it on |
| CLIMBHEAD | 16 | 3 / 3 | none |
| CAPCLIMB | 24 | 20 / 20 | none |
| EXPLOREPLAN | 17 | 15 / 15 | none |
| CLIMBBAN | 15 | 1 / 2 | sq2-055 only with it off (taken out) |

Movement lab (`AL_ONLY_MOVE=1`, 219 trials, one run each): base 191 pass, 151 reached, 4 deaths -> tip 191 pass, 154 reached,
3 deaths; stuck spells 459 -> 400. Lost: vinerope_shaft go / script (40 s and 60 s limits; also lost with ROPELAND off and with REFEED,
TAKEOFF and STARTEDGE off), walk07 script, real07; gained walk09 (both), real06 (both), real16, real17, real-home1. Deaths: base
real-explore1, real-explore2, real05; tip real-dig2 (a dig), real18-cavern (go_to script).

Ordinary levies (CombatHarness travel, 15 levies, 900 tiles, ShipWorld copy, four runs each): base 15/15, mean arrival 77.1-77.4 s,
max 92.8-93.4 s, 12 falls, 0 stuck; tip 15/15, 76.9-77.3 s, 92.8-93.2 s, 12 falls, 0 stuck; planner nodes base 83536-84748, tip
81292-84013 (105 routes found in all eight).

Full agent lab (`-t 08`, AL_TIMEOUT=6000) on the tip: 510 pass / 4 fail, 74 exception lines. The four: "explore: a hostile the body
cannot see ... does not suspend the script" (fails on base e178866 and on movepass4r b18bc9f in the same section run), the two craft
rope checks (fail on base too), "agentfix: dig_to still refuses to dig out from under furniture it did not place" (passes on base,
fails on movepass4r b18bc9f without this pass: its dig-round-furniture commits).

## What still fails (INFERRED unless marked)

- Calypso's and Montiago's enemies were held as targets for thousands of ticks; with AGENTMARCH a walk goes on, but a script still
  suspends for a fight it can see and never wins (InFight), and the combat AI never writes such a target off (OBSERVED: target 15 held
  from tick 14,000 to past 36,000). Not changed here: combat and the script engine.
- The trees 48 rows up (x4-up48, Montiago): build_up drifts the body off the planned column under a Magic Water Dropper twice
  (OBSERVED in the trace), then the trip plans without climbing and zigzags. build_up is movepass4r's.
- Walk legs the planner plans as a jump of the full jump height (6 rows on the lab body) that the executor misses (x4-up48's first leg,
  sq2-055); both planners plan them.
- explore cave runs near the surface run far along the grass when no frontier below is in view (sq1-054).
- sq1-087 (above): not found.

# combatleash (from moveplan 0c71e59): the combat AI's hold on agent bodies, scripts waiting on fights, and three deaths

Goal: the stalls moveplan traced to the combat AI (Calypso's 47,000 ticks on the mound, Montiago's slime 20 rows down), scripts that
suspend for fights the body never takes part in, the two new move-lab deaths, sq1-087, Ada's 42-tile fall in solo c3, and (added by the
orchestrator) the agent lab's hidden-zombie explore check and an idle body that chased a slime into a shaft. Every change is agent-only
and has a `LEVY_*=0` switch. Lab dir `/home/user/combatleash-lab/`.

## What the stalls were (OBSERVED unless marked)

- **Calypso (a3, sq1 ticks 12,300-61,000).** Her target 15 was a Wulfrum Gyrator (Calamity) 20 tiles west that kept 25/25 HP for
  22,000 ticks and bounced in place at x 3359.5. Replayed with the real enemy (`x2-*-r` cases, tML 10 with the run's mod list,
  `CalamityMod/WulfrumGyrator` spawned by name): `explore` from her spot timed out with 0 moves in 3 of 3 runs with this pass's switches
  off, the body in Engage the whole time, approaching and backing off the Gyrator and landing nothing ("landed never").
  Her "boxed in" itself is not combat: she stood among tree trunks at (3380-3382,408) (view record) and "Grass at (3380,409) can't be
  broken" was a tree on it. The real-move rewind leaves non-solid tiles alone, so the lab world (the 21:15 autosave, after she felled
  those trees) has none; `trees: true` cases now put the view's trunks back. With trees her go_to's still arrive in the lab
  (INFERRED: the trunk tiles alone did not make the planner fail; not found).
- **Montiago (a2).** In the lab his slime 20 rows down never held the body in a wait (Idle, all variants), and moveplan's AGENTMARCH
  already lets his walks go. With this pass the body lets the slime go 1 s after taking it up (UNSEEN, below).

## What changed (agent-only, each with a `LEVY_*=0` switch)

- **COMBATLEASH** (`SoldierNPC.Leash.cs`, called from `TryEngage`): a target the body has neither hurt (its own `LastLandedTick`) nor
  closed 2 tiles on is written off after 12 s when there is no line of fire or it is out of reach, or 24 s when it is in reach with a
  clear line, and remembered (60 s, doubling per repeat to 4 min) so the body goes back to its action. Bosses are never written off.
  A written-off target that hits the body is a fight again; one written off for want of a line is a fight again once it is in reach with
  a clear line. N from the data: in the full agent lab and the hostile real-move cases with the switch off, every stall (no hit, no ground
  closed) that ended in a hit was 5.7 s or shorter, except one 28.8 s stall on a Gyrator that the body then hit once without killing it.
  The run data cannot attribute hits (the view record has no NPC index), so the lab's own `LastLandedTick` is the evidence.
- **UNSEEN** (same file): a target the body has never seen since it took it up (no `CanHitLine` from the body, not within 5 tiles) is let
  go after 1 s for 10 s, or until it shows itself. This is the agent lab's hidden zombie: the combat AI took up a zombie held inside the
  rock face, walked the body west to it and suspended explore.
- **FIGHTREAL** (`ScriptEngine.InFight`): a script waits only for its body's held target (not written off), or for seen hostiles in range
  while the combat AI takes one up within 3 s. Hostiles the combat AI leaves alone (chase bounds, hold fire, written off) no longer
  suspend a script for good.
- **SUSPENDLAND** (`ScriptEngine.Tick`): a body in the air finishes its jump or drop before a fight suspends its script (which cancels
  the action), and after a fight it lands before the script plans its next move. Solo c3 (OBSERVED in the run): "Enemy on screen: Giant
  Worm" at tick 269,760, the same tick the explore walk's jump peaked at (3009.3,542.2); the script logged a suspension ("0 s of 4 s
  over 1 fight") and a second move, and the body fell from 542 to 582 by 269,832, moving 17 tiles west while falling. INFERRED: the
  cancel at the apex (and a move planned from mid-air) left the body carried over the chasm by its Hermes Boots speed. Not reproduced as a
  death: 13 lab replays of the c3 spot (explore, go_to down the chasm, a hostile spawned the moment the body is over a drop) never fell.
- **AGENTLEDGE** (`SoldierNPC.Movement.cs` ledge check, `AgentDropSafe` split out of `AgentRouteDropOk`): Levy's own footwork (no agent
  action walking the body) neither steps off nor gap-jumps a drop the agent's route search would refuse (deeper than `AgentSafeFall` onto
  ground, onto lava, or into water that is not a pool), and an action's walk off its route does not step off one. An action's walk on its
  route is left to the route search (cl8 held sq2-153's trip at a ledge its route took; cl9 does not).
- **CLIMBALIGN** (`AgentTravelGo`), **off by default** (`LEVY_CLIMBALIGN=1` opts in): the walk to a climb's foot ends on the climb's own
  column. It fixed sq1-087, but in the move lab it looped real04-surface's climb (each climb from the exact column stepped east) and
  real02-cavern script_go_to died with it on; with it off, both behave as on base (single-case reruns, OBSERVED). WAYCANKILL alone fixes sq1-087.
- **WAYCANKILL** (`AgentWayfinder.BlockRaw`): the trip planner does not dig or climb through a block vanilla will not break
  (`WorldGen.CanKillTile` false: grass a tree stands on, altars).
- Lab: hostiles by name (`lab_spawn_enemy type:"Mod/Name"`), `trees` cases, the combat AI's trace (`fight_trace`, `fight`), a hostile
  that comes close the moment the body is over a drop (`lab_spawn_when_airborne`, case `hostile_on_air`), the opt-in move part `air`
  (stations `gap_deep`, `idle_shaft`, `gap_deep_up` on a row of their own), `--move-only-real`, `--e2e-stop-after explore`,
  `realmoves/solo1220/` (solo c3 cases), new `sq1220` extra cases (`x2-*-r`, `x2-*-t`, `x2-wait-*`, `x1-wait-h`, `x1-gather-h`).

## The two move-lab deaths moveplan saw (real-dig2, real18-cavern)

Both are Rolling Cactus (tile 484) in a desert cave on ShipWorld: "died of a hazardous tile" at (827,382), "touch_damage:484" in the
trial's hazard list. They are not moveplan's or movepass4r's changes as such (OBSERVED): run alone on the tip, real-dig2 and real18-cavern
pass with no death with every combination of LEVY_DIGEMBED and LEVY_DIGLIP; base 0c71e59's own full move lab died at the same spots
(real05-underground, real-explore2, real-climb2, real18-cavern); and the cactus tiles were already somewhere else when the dying trial
started (real-dig2 tip: first 484 tile at (828,382), next to the start; base: (831,396)). The move lab does not put the real-terrain
pairs back between trials, so an earlier trial on the same cave start (real-explore2, real-climb2) knocks cacti loose and the later trial
digs or walks into them. Dig code mining a Rolling Cactus, or the block one rests on, is movepass4r's (the deaths came on dig steps:
DIGEMBED mined the Wood under one; the trip's dig mined "Rolling Cactus" itself). INFERRED fix for movepass4r: never mine a Rolling
Cactus or a block that holds one up, as the planners already refuse a block next to spikes.

## sq1-087 (OBSERVED)

With LEVY_TAKEOFF on, the walk to the climb's foot stopped 5 px further west (px 58818 vs 58823), so the climb leg began from feet
column 3674 or 3676 instead of the planned 3675-3677, and build_up stopped at once: "the way overhead at (3674,442) cannot be cleared:
Grass ... something rests on it" (a tree). After two failed climbs the trip planned digs, and each dig failed on grass under the next
tree east ("vanilla does not break a block under a tree"), so the body dug east away from the goal for 30 s. TAKEOFF only changed the
timing; the faults are that a climb leg starts wherever the walk stopped, and that the planner priced grass under a tree as diggable.
CLIMBALIGN alone, or WAYCANKILL alone, makes it arrive in 8 s with TAKEOFF on; the tip keeps WAYCANKILL only (8.2 s on e259274).

## Numbers

Real-move bench (308 cases of sq1220, tML 08, hostiles cleared, one run each). base = 0c71e59 (moveplan's tip; 174, moveplan's 173 on
644b11b plus one). mine = the full bench on cl8 (d1b7a50), with every case where a later change acts rerun on the tip build e259274: the
10 cases AGENTLEDGE acted on and the 39 cases CLIMBALIGN acted on.

| | base | mine |
|---|---|---|
| all | 174 | **176** |
| go_to (172) | 87 | 88 |
| go_near (42) | 34 | 35 |
| dig_to (45) | 22 | 22 |
| deaths | 0 | 0 |

The tip gains sq1-087 (WAYCANKILL; 8.2 s) and sq2-055 (39.4 s on the tip; base timed out at 48 s). It loses nothing. On cl8, sq2-153 was
lost: AGENTLEDGE held the trip's route walk at a ledge 828 times. The tip leaves an action's walk on its route to the route search, and
sq2-153 arrives in 10 s. COMBATLEASH, UNSEEN, FIGHTREAL and SUSPENDLAND never acted on the bench, because hostiles are cleared every 3 s.

Hostile real-move cases (tML 10, the run's mod list, the run's enemies kept, cl7). x2-explore-r is Calypso's explore with the real
Wulfrum Gyrator. With COMBATLEASH, FIGHTREAL and UNSEEN all off, 3 of 3 timed out with 0 moves, suspended the whole time. With them on,
3 of 4 ran to their end with 1-5 moves, and one died fighting several Gyrators. With LEVY_COMBATLEASH=0 alone, all 4 explore variants (r,
h, rt, ht) timed out. With FIGHTREAL=0 alone (leash on), all 4 completed. So the leash is what unsticks the script. FIGHTREAL never acted
in these cases; it acted once in the full lab. UNSEEN acted on Montiago's slime (x1-place-h, x1-wait-h): "let go of Blue Slime: not seen
in 1.0 s (19 tiles, no line from the body)".

Air and ledge (move part `air`, 3 runs each):
- idle_shaft: with LEVY_AGENTLEDGE=0, 1 of 3 idle bodies chased the slime into the 44-deep shaft and died (max feet 775). With it on, 3
  of 3 lived on cl8 and 3 of 3 on cl9, AGENTLEDGE acting in each.
- gap_deep with a slime coming close mid-jump: no deaths with SUSPENDLAND on or off. It acted on every run with it on.

A/B on the bench cases where each switch acted (at most 12 per run, the switch off): WAYCANKILL 24 cases, 18 reached on and 18 off, no
flips. CLIMBALIGN: 24 cases, 8 and 8, no flips; the whole 39 on the tip (off) match cl8 (on) except sq1-087's switch now being WAYCANKILL.

Movement lab (`AL_ONLY_MOVE=1`, 219 trials, one run each), base 0c71e59 -> tip e259274:
- reached: 153 -> 153, with no flips.
- stuck spells: 404 -> 405.
- deaths: base real-climb2, real-explore2, real05-underground and real18-cavern; tip the first three. All of them are at Rolling Cactus
  spots (above).

On cl9 (CLIMBALIGN on), the movement lab lost real04-surface and died in real02-cavern. That is why CLIMBALIGN is now off.

Ordinary levies (CombatHarness travel, 15 levies, 900 tiles, ShipWorld copy, four runs each):
- base: 15/15, mean arrival 77.2-77.4 s, max 93.3 s, 12 falls, 0 stuck.
- mine (cl8): 15/15, 77.0-77.5 s, 92.8-93.3 s, 12 falls, 0 stuck.
- The planner found 105/105 routes in all eight.
- This pass's changes are all behind agent-mode or AgentNav checks.

Full agent lab (`-t 08`, AL_TIMEOUT=6000), pass/fail:
- tip e259274: 510/4.
- cl9: 509/5.
- cl8: 509/5, then 511/3.
- cl7: 511/3.
- with the switches off (cl5, LEVY_COMBATLEASH=0): 509/5, failing both explore hidden-hostile checks.
- 74 exception lines in every run, as on moveplan.

The explore hidden-hostile checks pass in every run with this pass on. Three failures are the ones moveplan also saw: the two craft rope
checks and agentfix's furniture dig. The others came singly and passed when their sections were rerun:
- companion 3 join (52/0 three times, AGENTLEDGE on and off);
- player 4 chest wait (47/0 twice);
- agentfix2 rebind (passed in a full E2E run).

mine_vein ("bag 0 -> 5", needs 6) failed in the full lab on cl9 and on the tip, and passed on cl7 and on cl8 twice. It passes alone
(AL_ONLY_MINE 44/0 three times, AGENTLEDGE on and off). Open: see below.

## What still fails (INFERRED unless marked)

- Calypso's "boxed in": the lab with her trees put back still walks out, so the cause is not found. Candidates are a tile class the view
  record does not keep (actuated or half blocks under the trunks), a body standing inside a trunk's base tiles, or a planner start-cell
  rule for a body on a tree's root.
- Ada's 42-tile fall is not reproduced. SUSPENDLAND covers the sequence the run shows (a suspension at the jump's apex), but no lab
  replay has dropped a body that way.
- A fight that is real but hopeless (copper kit against several Gyrators that keep landing hits) still suspends a script, because the
  body is being hit. One x2-explore-r replay died that way. A player would run. Retreating is a design call, not changed here.
- Rolling Cactus deaths in desert caves: dig code (movepass4r).
- The move lab leaves real terrain changed between trials, so deaths and losses there depend on which trials ran before.
- mine_vein in the full lab on cl9 and the tip (2 of 2) against cl7/cl8 (3 of 3 passing). cl9's only change from cl8 is that AGENTLEDGE no
  longer holds an action's route walk; INFERRED candidates: the body now walks a route off a ledge near the vein and some ore drops land
  out of reach, a sequence effect of earlier sections, or chance. Not found.

# climbhome (from rc328 6b49071; merged movepass4r dbeb601, rc328 e0eac597 and worktree-levy-stardust 03bf2e4f): getting home from deep underground, and long climbs

Goal: an agent body gets home from deep underground and climbs long distances at a player's pace, with only what its bag holds, by a
player's rules. Everything below is agent-only (the agent profile, an agent body's own actions and scripts); each change has its own
`LEVY_*=0` switch. OBSERVED = seen in a trace, a bench line or a lab run; INFERRED = read from code or numbers.

## Parity with the player's rules (the coordinator's check)

Levy's rule is that a body moves by a player's rules and never faster. Sources: the tML 2026.08 decompile of `Terraria.Player`,
`Terraria.Item` and `Terraria.WorldGen` (ilspycmd 9.1); the pace model is `analysis/player_pace.py` (lab notes, not in the repo; its
numbers are below).

The player, from the code:
- **Jump.** `JumpMovement` sets `velocity.Y = -jumpSpeed` (5.01) on the press tick and for `jumpHeight` (15) more ticks; `Player.Update`
  adds gravity (0.4) after it every tick, then moves. The body rises 4.61 px a tick for 16 ticks (73.76 px), then coasts 24.31 px: the
  apex is **98.07 px (6.13 rows) after 27 ticks**.
- **Rope.** With up held, the body climbs while the tile 16 px over its head is rope (`(int)(position.Y - 16) / 16`): `vy -= 0.2` while
  `vy > -3`, then `-= 0.02`, capped at -8; no gravity on a rope; `vy = 0` when the tile over the head is not rope. Jump on a rope is a full
  jump off it.
- **Placing.** `PlaceThing_Tiles` places only when `ItemTimeIsZero && itemAnimation > 0 && controlUseItem`, then `ApplyItemTime(item,
  tileSpeed)`: blocks and platforms every 10 ticks (useAnimation 15, autoReuse), Rope every 8 (tileBoost +3). Reach is
  `tileRangeX` 5 / `tileRangeY` 4 plus the item's `tileBoost` and `blockRange` from the box's edges: up to 4 rows over the box's top, and
  down to `bottom / 16 + 4 - 2`, i.e. **only 2 rows under the feet**. A solid tile is never placed over a body (`Collision.EmptyTile`), and
  a block, platform or rope needs a tile beside, over or under it, or a wall behind it (`PlaceThing_Tiles_BlockPlacementForAssortedThings`;
  rope on rope counts, so a rope can be hung upward from the floor).
- **Mining.** `PickTile`: a Copper Pickaxe (pick 35, useTime 15) does 35 a hit to dirt or stone, 100 breaks it: 3 hits, 45 ticks a block.
- **Recall** (`Player.ItemCheck_Inner`, `Player.Spawn`, `Player.Shellphone_Spawn`, `Item.SetDefaults`). Magic Mirror (50), Cell Phone
  (3124), Ice Mirror (3199), Shellphone in home mode (5358): useTime and useAnimation 90; at `itemTime == itemTimeMax / 2` (45 ticks in)
  `RemoveAllGrapplingHooks()` and `Spawn(PlayerSpawnContext.RecallFromItem)`, which puts the player at its bed spawn when
  `CheckSpawn(SpawnX, SpawnY)` holds and at the world spawn otherwise; not used up. Shellphone in spawn mode (5359): the same moment,
  `Shellphone_Spawn()`, the world spawn. Recall Potion (2350): useTime and useAnimation 30; at `itemTime == 20` (10 ticks in) the same
  `Spawn`, immunity kept, then `ItemLoader.ConsumeItem` and one off the stack. No use starts while the player is cursed (`noItems`,
  `ItemCheck_CheckCanUse`); frozen, webbed or stoned (`CCed`) ends a use (`itemAnimation = 0`); a hit does not. The Potion of Return
  (4870) does the same `Spawn` and leaves a portal back (`DoPotionOfReturnTeleportationAndSetTheComebackPoint`).

A player's pace with exactly these kits (ticks from the code above):

| technique | per cycle | rows/s |
|---|---|---|
| platform ladder, a platform every 6 rows (reach: 6 rows over the feet; the 98.07 px jump clears a 96 px step by 2.07 px, lands at tick 31, the next press at 32; the next platform can go up at the top of the jump, 12 rows of reach) | 6 rows / 32 ticks | **11.2** |
| the same every 5 rows (the model's first version) | 5 rows / 38 ticks | 7.9 |
| wall steps: blocks in a 2-wide walled shaft, one block at the top of each jump in the row just under the feet (its top 2.07 px under them: in reach, not over the body, held by the wall), landing on it | 6 rows / 32 ticks, 1 block | **11.2** |
| a filled pillar, a block in every row (each row placed once the feet clear it, every 10 ticks, and only rows within 2 under the feet) | 2 rows / 47 ticks | 2.6 |
| rope hung while climbing (a piece every 8 ticks within 7 rows over the head; the climb as above) | 60 / 120 / 200 rows in 511 / 992 / 1633 ticks | **7.05 / 7.26 / 7.35** |
| digging up a 2-wide shaft with a Copper Pickaxe | 2 blocks / 90 ticks a row | 0.67 |

So the first model was conservative where it used a 15-tick hold (93.5 px: 5 rows a platform, 8.1 rows/s) and generous for the filled
pillar (it ignored the reach under the feet: 5.9 rows/s).

What the body did, checked against it:
- **(a) Placements.** Every piece the climbs put down goes through vanilla `Player.ItemCheck` on the body's dummy, which stands at the
  body's position with the body's 20x42 box (`SoldierOwner.Enter` copies `NPC.position` every frame): `TilePlacer` (one use, the hands
  emptied first), `PlaceAction` and the new `HeldPlacer` (the button held, the cursor moved each tick). So the use time and animation
  (with `tileSpeed`), the reach with the item's own `tileBoost`, the no-block-over-a-body rule and the attach rule are vanilla's own, one
  `ItemCheck` a tick. While a held use is not placing, `HeldPlacer.Release` runs `ItemCheck` with the button up, so its timers count down
  as a player's do; a timer that is not run only delays. A gap that is not new and not used by the climbs: `AgentBody.Begin` gives every
  new body action fresh hands, so the first use of an action can come up to one animation (15 ticks) early, once per action; each climb is
  one action.
- **(b) Jump and rise.** OBSERVED (fine trace, the climb lab's pillar): the body's full jump rose **101.9 px**, 4 px over a player's.
  Levy's `PlayerRisePx` was `jumpHeight x jumpSpeed + jumpSpeed^2 / 2g` = 106.5 px, which leaves out the gravity Player.Update adds during
  the hold, and the body's own tick (speed += gravity, then the move) peaks at 102.2 px for that launch. **Fixed (LEVY_JUMPPARITY):** the
  rise is the held jump's (`HeldApexPx`, 98.07 px with any mod's jump speed and hold) and the launch speed is the one whose arc under the
  body's tick peaks there (`NpcV0ForApex`, 9.058 px a tick); OBSERVED 97.8-98.1 px (sampled every 3 ticks), 27 ticks in the air on a
  6-row step. `JumpTiles` stays 6. The rope climb (`LEVY_ROPEPACE`) went on until the feet reached the rope's top, 2 to 3 rows past where a
  player stops (the old rope_up did the same); it now climbs only while rope is over the head, and hangs the rope three rows over the goal
  row so the feet reach it (OBSERVED: 65 pieces for 61 rows, a player's 64). No placement gives lift; every jump starts from the ground
  (`AgentJump` requires it); `BUALIGN` and `PILLARALIGN` slide the body at most 2 px a tick sideways, and only off a wall a teleport set it
  2 px into.
- **The arc's shape.** With the top fixed, the body's arc still reached it in 22 ticks against a player's 27 (one push, then gravity;
  a player's speed is held for 16 ticks): the same height, less time in the air. In the open-air pillar that made the body 1.5% faster
  than a player could (2.64 rows/s against 2.6, the climb lab's `open60` station). **Fixed for the climbs (LEVY_HELDJUMP):** a pillar's
  or a platform climb's full jump holds the player's jump speed (`Player.jumpSpeed` after the gear) for the player's hold
  (`Player.jumpHeight` + the press tick), gravity after it, then coasts, as `JumpMovement` and `Player.Update` do. OBSERVED: 97.2-98.1 px,
  the top at 27-30 ticks (sampled every 3), 30-36 ticks in the air on a 6-row step. With a hold of only 15 it rose 93.3 px (the climb's
  jump is set after that tick's move, so the press tick's rise comes a tick late; the hold is one tick longer to match). The walk's own
  jumps (ledges, gaps) keep the one-push arc with the player's top: changing their shape changes every jump the route planner and the
  walk executor are tuned for, so it is a proposal for the movement owner, not done here.
- **(c) The pace.** After the fixes (climb lab, one run each): blocks in a walled shaft (wall steps) **7.6-7.8 rows/s** (11 blocks for 61
  rows), platforms **8.7**, go_to with platforms 7.5, a filled pillar in open air (blocks) **2.2** and (platforms) **2.3**, rope **6.85** for 60
  rows and **7.28** for 200 (205 pieces, as many as the player model): all under the player's numbers above (11.2, 11.2, 2.6, 2.6, 7.05,
  7.35). A wall-step cycle is 39-42 ticks against the player's 32 (the body settles 4 ticks and empties its hands after landing).
- **PILLARSTEP's 11 blocks for 61 rows** are the wall steps above: one block at the top of each 6-row jump, held by the shaft's wall (a
  background wall or the block beside), the rows between left open, as a platform ladder leaves them. No block is reused or taken: the
  climbs mine only overhead, with the bag's pickaxe through `ItemCheck` (`MineAction`), and what they mine drops as items.
- **Recall** (pre-existing, found in this check): `UseItemAction` moved the body home on the press. **Fixed (LEVY_RECALLTIME):** the
  body goes home at the item's own moment (a mirror 45 ticks into its 90, a Recall Potion 10 into its 30, used up then through
  `ItemLoader.ConsumeItem`), its hands stay busy to the end of the use, a cursed body cannot start it and frozen, webbed or stoned
  ends it; the Shellphone's spawn mode goes to the world spawn (the old path sent it to the bed). It reuses the use_item path, so the
  body lands where it respawns (its bed, else its barracks, else the world spawn), beside the spot on safe floor (`AgentSafeRespawn`).

## Where the time went (OBSERVED)

- **The real-move bench's climb cases** (40: return_home 13, climb_out 5, and every case with a rise of 20 rows or more; base rc328 on
  this machine reaches 7, b18bc9f reached 8). Summing the running action's own progress words per 15 ticks over the 40 trials: dig 778 s,
  walk 429 s, mining overhead in a climb 197 s, platforms 87 s, steps 64 s, planning 44 s, jumps 43 s, blocks 35 s, rope 30 s, pillar jumps
  26 s. Most real return_home cases are 100-250 rows down with rock between the body and home, so the trip is a long dig with a Copper
  Pickaxe (45 ticks a block, a player's pace: the bench's 75 s limit cannot be met by anyone there) or a climb.
- **Climbs that left an open way** (traces): seg2-039, 17 tiles from home at 75 s: the climb leg walked onto a "step" three columns to
  the side, a vine nook beside the open 4-wide spawn shaft, and from there dug up through dirt at x 3202-3203, two blocks a row, a row
  per pillar jump, re-planned every row. seg2-032: climb_out went straight up into the rock beside a cave that leads up. squad-122: the
  rope was tried for 4.25 s under solid rock (three refused pieces) before every pillar.
- **The climb lab** (`--move-part climb`, new: shafts 60, 120 and 200 rows deep, 2 wide and 1 wide; two winding caves; a 90-row detour;
  kits blocks, platforms, rope, mixed, each with a Copper Pickaxe and torches) on the base build with only the lab added (28aaf55e):
  - blocks: climb_out **0.23 rows/s**: the climb counted only rope and platforms, so with blocks it dug 45-degree stairs into the rock
    beside the open shaft. build_up (the pillar) 1.06 rows/s, one block a jump.
  - platforms: **0.99 rows/s** for climb_out, build_up and go_to alike: the body, set down on a tile's centre, overlapped the shaft's
    wall by 2 px, so every cycle mined the wall over its head, and the wall rows out of the arm's reach turned every cycle into a
    one-row pillar jump (55 platforms for 60 rows).
  - rope: **3.0 rows/s**: the body stopped on the rope for every piece and emptied its hands before the next (16 ticks a piece), and
    a piece went up only within the plain 4-row reach (the rope's own reach is 7).
  - mixed (60 rope, platforms, blocks): the rope ran out two rows under the top of the 60-row shaft, the climb let go of the rope,
    and the body **fell 60 rows and died**; the same in the 120- and 200-row shafts (4 deaths in 23 trials).

## What changed (agent-only; each has a `LEVY_*=0` switch)

Climbing:
- **ROPEPACE** (`RopeUpAction.PaceTick`): rope is hung while climbing: the use button stays held (`HeldPlacer`), a piece goes up over the
  rope's top each time the rope's own use time allows and within the rope's own reach (tileBoost 3), and the body climbs with a player's
  rope climb (0.2 px a tick faster each tick up to 3, then 0.02 up to 8) while rope is over its head. 3.0 -> 6.85-7.3 rows/s.
- **ROPEHANG** (`RopeUpAction.Tick`): a rope climb that cannot go on in mid-air (out of rope, a block over it, no ground at the top)
  keeps hold of the rope, puts a platform or block from the bag under its feet beside the rope (in the first row whose top is at or under
  the feet: a platform in a row the feet reach into by 0.9 px let the body fall through it), stands on it and hands the climb on. The
  mixed kit's four deaths in the shafts are gone. The final movepass4r rule (055d200: done at a shaft's mouth, handed to blocks
  elsewhere) is kept; the handover now starts from a piece the body stands on.
- **ROPEROOF** (`ClimbUpAction.StartRope`): no rope climb starts under a block within two rows over the head; the platforms or blocks
  start at once (squad-122's 4.25 s of refused pieces).
- **ROPEMOUTH** (`RopeUpAction`): at a shaft's mouth, with the ground one row up and nothing level with the feet, the climb goes one row
  further up the rope and steps off onto the ground. The rope climb stops the feet at the goal row (a player's rule, above), which at a
  mouth is level with the lip, and letting go there dropped the body back down: the full lab's "build_up climbs the shaft by rope ...
  and ends on the ground" failed on the merged tip (OBSERVED: the body 4 rows down the shaft) and passes with it (the craft section
  24 / 0).
- **ROPELEDGE** (`RopeUpAction`): at the goal, a ledge level with the feet within four columns is stepped onto before any lower floor.
  seg1-006 (build_up 3 rows by rope) stepped off toward a floor two rows down beside its ledge and ended a row short; it now stands on the
  ledge.
- **PILLARMULTI** (`PillarUpAction`): the use button is held through a pillar jump, so a block goes into every row the feet clear while
  it is in reach (2 rows under the feet at most), not one a jump.
- **PILLARSTEP** (`PillarUpAction`): where a wall or block beside the column holds a block (a walled shaft), one block goes in at the top
  of the jump in the row just under the feet and the body lands on it: the wall steps of the parity table, 6 rows a jump, a block for
  them. Climbs of a row or two fill under the feet as before (a 1-row climb leg of a trip looped jump after jump without a block until
  this was added).
- **PLATSTEP** (`BuildUpAction`): with open air seven rows over the head and the full 6-row jump, the platform goes five rows over the
  feet (six over the floor), not three.
- **PLATMULTI** (`BuildUpAction`): the platform pillar (no wall or ledge to build from, four rows open over the head) holds the use
  button through a full jump and puts a platform into every row the feet clear while it is in reach, as the blocks pillar does; it put
  one platform a jump before (seg2-029 spent 43 s placing platforms in an open cave).
- **BUALIGN** (`BuildUpAction`): a body a few px into the shaft's wall slides off it (at most 2 px a tick, 20 ticks), as the pillar's
  PILLARALIGN does, instead of mining the wall at every row. With PLATSTEP: 0.99 -> 9.8 rows/s. Both measure the box by its true right
  edge (a body 0.6 px into the next column bumps a block there as the collision sees it; seg3-064's pillar jumps hit one seven times).
- **CLIMBSTAY** (`BuildUpAction`): a ledge to the side is no step when the body's own column is open higher than the ledge's (seg2-039's
  vine nook).
- **CLIMBNODROP** (`BuildUpAction`): the walk onto a step is called off when its route, or the body, goes more than a row under the row
  the walk started from; the climb goes on from where it stands. seg2-032 (OBSERVED, traced): a step 3 tiles to the side was walked to by
  a route down to the cave floor 7 rows lower, where the walk stood 5 s under a jump it could not make, and the climb never got back.
- **CLIMBBLOCKS** (`Climber`): blocks in the bag climb too (pillar), before stairs are dug; 0.23 -> 9.0 rows/s in the 60-row shaft.
- **CLIMBWALK** (`Climber.WalkUp`), **off by default** (`LEVY_CLIMBWALK=1` turns it on): climb_out (and the climb of go_to and
  return_home) first walks the open way up that gains the most height for the walk (a walk-only flood of the planner, 60 tiles each side;
  a row counts as 4 tiles of walking, 12 when rock is over the body). It lost more than it gained where it acted (OBSERVED, on vs off on
  the same build): seg1-083 497 vs 493 (the row reached), seg3-061 505 vs 479, squad-027 4.0 vs 2.8 s, squad-090 16.5 vs 7.0 s. The walks
  stood "path-blocked" under a jump the walk-only flood had counted on (seg2-032, traced), or went down before going up (seg3-061). It
  waits for the walk to follow every jump the flood plans.
- **LEGROPE** (`TravelAction.StartLeg`): a trip's climb leg uses rope when the bag holds rope for the whole climb, the column is open over
  it and there is ground to step onto at the top (rope is the quickest climb, 7 rows a second).
- **JUMPPARITY** (`MovementAbilities.ApplyPlayerJump`, `SoldierNPC.JumpSpeedFor`): see the parity check.
- **HELDJUMP** (`SoldierNPC.TryJump`, `AgentJumpHoldTick`; set by `PillarUpAction` and `BuildUpAction` for their own jumps): see the parity
  check.

Getting home:
- **GOTOCLIMB** (`GoToScript`): a go_to or return_home trip that has neither risen two rows nor come three tiles nearer for 15 s, with
  the goal more than four rows up, is called off and the climb takes over, as when the trip is refused. The full lab's "go_to from the
  bottom of the shaft with a pickaxe and no Wood digs stairs out and arrives" failed on the merged tip (OBSERVED, three runs): the trip
  planner took the platform ladder that the return_home check had left in the 2-wide shaft for a walk, the walk stood under it ("no
  headway for 8 s"), and the planner sent the same walk again until the script's 40 s stop. Bisected (one run each, the go_to check
  alone with the bag a full run leaves): every climbhome switch off passes; JUMPPARITY and HELDJUMP off fails; PLATSTEP off fails;
  BUALIGN, PLATSTEP, PLATMULTI, CLIMBSTAY and CLIMBNODROP off passes; **BUALIGN off alone passes**. With BUALIGN the platform climb no
  longer mines the shaft's wall at every row, and the walk cannot climb a clean 2-wide shaft's ladder (with the wall mined it could).
  The walk's limit is the movement owner's; GOTOCLIMB is the climb side's answer.
- **BREADCRUMB** (`Trail`, `GoToScript.CrumbStep`): the body records where it stood (a point every 3 tiles walking, swimming or on a
  rope; a loop is cut out when it comes back near where it stood; a teleport or a death starts it again). return_home with home 12 rows
  or more above goes back along the trail a stretch at a time (36 tiles of trail, at most 28 tiles away, each a go_to of its own, so a
  drop it fell down is climbed), when the trail starts within 20 tiles of home, passes within 8 tiles of the body, is at most 8 times
  the straight way plus 80 tiles, and the straight way is 30% rock or more; three stretches failing in a row, or home no longer deep, and
  it plans straight for home. The bench cannot show it (a bench case starts from a teleport, with no trail); the climb lab's detour can.
- **RECALL** (`GoToScript`; Eve, 12-22: "Levy should use their magic mirror if they have a magic mirror"): return_home uses a recall
  item from the body's own bag before any walking or climbing: one that is not used up first (Magic Mirror, Ice Mirror, Cell Phone,
  Shellphone in home mode, or a mod's item whose own code calls `Player.Spawn(PlayerSpawnContext.RecallFromItem)`, found by reading
  its IL once per type), else a Recall Potion; the Shellphone in spawn mode only when home is the world spawn. Before this work it used
  the first vanilla one in bag order (a Recall Potion before a mirror). Off, return_home walks and climbs whatever the bag holds. The
  run_script text says it in one sentence. No real-move case's kit holds a recall item (0 of the 361, so 0 of the 13 return_home
  cases): the bench is the same with it on or off. The climb lab's detour (90 rows down) has `mirror`, `potion` and `phone` kits
  (OBSERVED on the tip): the Magic Mirror takes the body home in its 90-tick use and stays in the bag; one of two Recall Potions is
  used up and the body is home 10 ticks in; the Shellphone's spawn mode takes it to the world spawn (the detour's home) and stays.
- **RECALLTIME** (`UseItemAction`): see the parity check.
- **TRIPSAYS** (`GoToScript.Progress`, `Climber.Describe`): the result says how far the trip got (rows up and tiles across left, the
  distance at the start) and what the bag still holds to climb with, or what is missing ("nothing left to climb with: no rope,
  platforms, Wood or blocks, and no pickaxe").

Tool texts: run_script (return_home's recall rule; climb_out climbs with blocks too), build_up and rope_up
(the rope hung while climbing, the hand-over to a platform or block beside the rope, blocks as wall steps).

Lab: `AgentClimbLab.cs` (`lab_climb_course`: shafts 60, 120 and 200 rows deep, 2 and 1 wide; two winding caves; a 90-row detour; a
60-row climb in open air, `open60`), `agentlink_test.py --move-part climb` (`--climb-trials station/call/kit`, `--climb-kits`,
`--climb-limit`; `climb_results.jsonl` with rows, rows per second, the time to the goal row and where the time went), `HeldPlacer`
(`AgentTorch.cs`), `--rm-limit-scale` (a separate, labelled measure with every real-move limit multiplied; the bench itself runs at 1).

## Numbers (OBSERVED, one run each, tML 08, this machine)

**The climb lab** (one run per trial; base = rc328 6b49071 with the lab added, 28aaf55e; this branch = the climb code of the tip, runs
nd1, held2, rec1 and parity1; a player's pace with the same kit: wall steps and the platform ladder 11.2 rows/s, a filled pillar 2.6,
rope 7.05 for 60 rows and 7.35 for 200):

| station / call / kit | base 28aaf55e | this branch |
|---|---|---|
| sh60_w2/climb_out/blocks | 26 rows, 112.4 s, **0.23**/s (not reached) | 65 rows, 8.3 s, **7.83**/s |
| sh60_w2/build_up/blocks | 66 rows, 62.1 s, **1.06**/s | 65 rows, 8.6 s, **7.56**/s |
| sh60_w2/climb_out/platforms | 60 rows, 60.4 s, **0.99**/s | 60 rows, 6.9 s, **8.70**/s |
| sh60_w2/build_up/platforms | 60 rows, 60.6 s, **0.99**/s | 60 rows, 7.1 s, **8.45**/s |
| sh60_w2/go_to/platforms | 65 rows, 68.9 s, **0.94**/s | 61 rows, 8.1 s, **7.53**/s |
| sh60_w2/climb_out/rope | 61 rows, 19.8 s, **3.08**/s | 61 rows, 8.9 s, **6.85**/s |
| sh60_w2/build_up/rope | 61 rows, 20.1 s, **3.03**/s | 61 rows, 9.2 s, **6.63**/s |
| sh60_w2/climb_out/mixed | **died** (fell) | 60 rows, 9.4 s, **6.38**/s |
| sh60_w2/build_up/mixed | **died** (fell) | 60 rows, 9.7 s, **6.19**/s |
| sh120_w2/climb_out/platforms | 120 rows, 123.4 s, **0.97**/s | 120 rows, 12.3 s, 9.76/s (before HELDJUMP, which took sh60 from 9.84 to 8.70) |
| sh120_w2/climb_out/mixed | **died** (fell) | 120 rows, 16.4 s, **7.32**/s |
| sh200_w2/climb_out/rope | 201 rows, 65.0 s, **3.09**/s | 201 rows, 27.6 s, **7.28**/s |
| open60/climb_out/blocks | the station is new | 59 rows, 27.1 s, **2.18**/s |
| open60/climb_out/platforms | the station is new | 58 rows, 23.5 s, **2.47**/s |
| cave_steep/go_to/mixed | 78 rows, 39.8 s, **1.96**/s | 78 rows, 49.2 s, **1.59**/s |
| detour/return_home/mixed (90 rows up, 130 across) | the station is new | home in 107.6 s (before HELDJUMP) |
| detour/return_home/mirror | the station is new | home in 0.8 s (the move at 45 ticks) |
| detour/return_home/potion | the station is new | home in 0.2 s (the move at 10 ticks) |

**The real-move bench** (361 cases, the bench's own limits, hostiles cleared; `realmoves_report.py`). This branch = 29eef55f (the tip
differs from it in the recall code, which no bench case reaches: no case's kit holds a recall item, 0 of 361, 0 of the 13 return_home
cases; and in tool texts). base = rc328 e0eac597 (the merge base), run by the coordinator on the same worlds.

| | regen327 | b18bc9f | base e0eac597 | this branch |
|---|---|---|---|---|
| all | 163 | 252 | 249 | **257** |
| build_up (28) | 6 | 17 | 17 | **21** |
| go_to (108) | 64 | 80 | 79 | **82** |
| go_near (23) | 17 | 19 | 18 | 19 |
| dig_to (123) | 39 | 88 | 87 | 87 |
| script:go_to (25) | 9 | 10 | 11 | 11 |
| return_home (13) / climb_out (5) | 3 / 2 | 3 / 2 | 3 / 2 | 3 / 2 |
| the 40 climb cases | 6 | 8 | 7 | **13** |

Deaths 0 and falls 0 in both; stuck spells 1114 -> 1094, timeouts 39 -> 32. Against the base: 11 gained (seg1-055, seg3-034, seg3-063,
squad-049, -064, -070, -107, -113, -127, -170, and squad-166 where no switch of this branch acted), 3 lost: seg2-045 (below),
squad-164 (a dig_to where no switch of this branch acted) and squad-165 (a 90 s script go_to, BUALIGN acted once). return_home within
its 75 s: 3 of 13 in both; summed over the 13, the bodies ended 914 tiles nearer home than they started, the base 902 (seg1-083 9 tiles
nearer, seg2-039 11, seg3-061 10, squad-056 8; seg2-028 27 tiles further than the base's end, seg2-029 7). climb_out in its 60 s:
squad-122 climbed 54 rows (the base 25), seg2-032 47 (46), squad-090 got out in 7.1 s (8.9), squad-027 in 2.9 s (2.9); squad-128 is
skipped by the bench in both.

**A/B per switch** (each switch off alone on the tip build b2452dfe; "on" = the tip's climb code, the runs of the climb table):

| switch | climb lab trial | on | off |
|---|---|---|---|
| ROPEPACE | sh60_w2 climb_out rope | 6.85 rows/s | 3.08 |
| ROPEPACE | sh200_w2 climb_out rope | 7.28 | 3.09 |
| ROPEHANG | sh60_w2 climb_out mixed (60 rope) | 6.38 | the body fell down the shaft and died |
| PILLARSTEP | sh60_w2 climb_out blocks | 7.83 (11 blocks) | 2.17 (61 blocks) |
| PILLARSTEP | sh60_w2 build_up blocks | 7.56 | 2.17 |
| PILLARMULTI | sh60_w2 build_up blocks | 7.56 | 7.56 (the walled shaft is PILLARSTEP's; PILLARMULTI acts in open air, the base's pillar there was 1.06) |
| PLATSTEP | sh60_w2 climb_out platforms | 8.70 (10 platforms) | 5.70 (15) |
| PLATSTEP | sh60_w2 go_to platforms | 7.53 | 5.45 |
| BUALIGN | sh60_w2 climb_out platforms | 8.70 | 0.99 (56 platforms) |
| BUALIGN | sh60_w2 go_to platforms | 7.53 | 0.96 |
| PLATMULTI | open60 climb_out platforms | 2.47 | 2.18 |
| CLIMBBLOCKS | sh60_w2 climb_out blocks | 7.83 | 0.23 (stairs dug beside the shaft, not reached in 112 s) |
| HELDJUMP | sh60_w2 climb_out platforms | 8.70 | 9.84 (the parity fix: off is faster than a player can) |
| HELDJUMP | open60 climb_out blocks | 2.18 | 2.35 |
| JUMPPARITY | sh60_w2 climb_out platforms, build_up blocks | 8.70, 7.56 | the same: a climb's jump is HELDJUMP's; JUMPPARITY sets the walk's jumps (seg1-037 on the bench) |
| BREADCRUMB | detour return_home mixed | home in 107.6 s | not home in 148.2 s |
| RECALL | detour return_home, a Magic Mirror in the bag | home in 2.5 s (the 90-tick use, then a short walk) | home in 97.0 s (walked and climbed) |
| RECALLTIME | the same | 2.5 s | 0.8 s (home on the press) |

On the bench, each switch off on the cases where it acted: ROPEROOF (on / off) seg1-061 reached 14.4 / 7.6 s, seg1-064 1.4 / 2.4 s,
seg1-082 2.9 / 2.4 s, seg2-039 ended 13 / 34 tiles from home, seg2-045 failed / reached 2.4 s, seg2-057 and seg3-063 the same;
CLIMBWALK (now off by default, on / off) seg1-083 497 / 493 (the row reached), seg3-061 505 / 479, squad-027 4.0 / 2.8 s, squad-090
16.5 / 7.0 s; CLIMBNODROP's case seg2-032 (single switches off before it existed: ROPEPACE 50 rows, ROPEHANG 47, BUALIGN 47, PLATSTEP 39,
CLIMBSTAY 16, HELDJUMP 16, all on 5; with CLIMBNODROP 47, the base 46); ROPELEDGE seg1-006 failed before it, reached with it; ROPEMOUTH
and GOTOCLIMB the full lab's two checks (Gates, below: failed before, pass with them). LEGROPE and TRIPSAYS (text) were not A/B'd on their own.

## Gates (on the tip b2452dfe, after the merge of worktree-levy-stardust; OBSERVED)

- **Full agent lab** (`AL_TIMEOUT=6000 agentlink_lab.sh -b -t 08`, ports 9686/9687): **648 pass / 1 fail, 74 exception lines** (the
  lab's own fault tests; parity2's run on stardust had 649 / 0 and 72, rc328's 74). The fail: "respawn: a saved body put back at world
  load over a 40-tile shaft appears on the floor beside it": one of the four loads stood at y 327, a row over the floor's 328 (the
  others at 328, all alive and unhurt). The respawn section alone (`AL_ONLY_RESPAWN=1`): the tip 21 / 0 twice; the base
  (stardust 03bf2e4f) 20 / 1, failing a sibling world-load check ("with the spread and safe switches off ... the commander's spot"). So
  the world-load placement checks vary run to run on both builds; no switch of this branch acts there (no climb, no trip).
  A first full run on the merge (85003f0f) had two fails of this branch's: the craft rope check (fixed by ROPEMOUTH) and the agentfix
  shaft go_to (fixed by GOTOCLIMB); both pass on the tip, in the full run and in their sections alone (craft 24 / 0, agentfix 25 / 0).
- **Ordinary levies, CombatHarness travel** (`LEVY_HARNESS_SCENARIO=travel`, 15 levies, `LEVY_TRAVEL_FROM=20 TO=920 CMDFAR=20 NOHOP=1`,
  the command in OVERLAP_AUDIT.md "Gates"), alternating builds, 0 exception lines in every run:

  | build | run | arrived | ticks | routes found | route nodes |
  |---|---|---|---|---|---|
  | base worktree-levy-stardust 03bf2e4f | 1 / 2 | 15/15 x2 | 5720 / 5721 | 105 x2 | 84,257 / 84,373 |
  | this branch b2452dfe | 1 / 2 | 15/15 x2 | 5715 / 5683 | 105 x2 | 84,463 / 84,436 |

  Inside the base's own spread (parity2's runs: 5652-5714 ticks, 81,906-84,372 nodes). Every change of this branch in a shared file is
  behind an agent check (`IsAgent`, `AgentCtl`, the agent profile's own fields), so an ordinary levy takes the old path.
- **Movement course** (`AL_ONLY_MOVE=1`, 219 trials, one run each, ports 9680/9681): the tip b2452dfe **151 reached, 2 deaths, 0
  falls, 400 stuck spells, 0 exception lines**; the pre-merge tip f9151464 (this branch on rc328 e0eac597) 152, 2, 0, 411. Three trials
  differ: vinerope_shaft script_go_to now arrives; real-climb2 climb_out and real-dig2 dig_to died, both on a Rolling Cactus
  (`touch_damage:484`, first at (828,382)), the spot combatleash traced: the course does not put the cave's terrain back between trials, an
  earlier trial knocks cacti loose, and which later trial meets them varies (f9151464's two deaths were real18-cavern and real-explore2 at
  the same cave; moveplan's base died at real05-underground, real-explore2, real-climb2 and real18-cavern). For reference on this
  course: 4398646 156 reached / 3 deaths, moveplan's tip 154 / 3, its base 151 / 4 (OVERLAP_AUDIT.md). The base (rc328 or stardust)
  was not run again here, for time.

## The two notes from parity2 (weighed; not changed here)

- **Knockback and the climbs.** `Player.Hurt(HurtInfo)` sets `velocity.X = Knockback x dir`, `velocity.Y = Knockback x -7/9` and
  `fallStart` to the hit's row, and nothing else; a player on a rope lets go when `velocity.X != 0` (`pulley = false` in
  `Player.Update`'s rope block) and grabs it again by holding up over a rope tile. Levy's `Knock_Hold` (`SoldierNPC.PlayerHit.cs`, all
  soldiers) skips `Agent_Hold` for up to 12 ticks after a hit, so a body on a rope or in a pillar jump loses its hold as a player does,
  but cannot grab the rope again during those ticks as a player holding up can (INFERRED from the code; no case in these runs: the
  real-move bench and the climb lab clear hostiles). realgoto owns the d3 death (its notes: the knock-back deaths came at the shaft's
  lip), and its branch does not touch `Knock_Hold`; the agent-side change would end the hold at the first tick the body overlaps rope
  while a climb wants it. Left for realgoto and the movement owner.
- **A long dive and drowning.** With parity2's AGENTDROWN a body drowns as a player does (`Player.CheckDrowning`: breath 200, one a
  step, then 2 life a step). The trip planners price water like any walk, and a dig goes on under water ("the dig goes through water;
  you swim where it is deep"); nothing limits a dive to the breath, and nothing surfaces for air. Evidence (OBSERVED): the ten bench
  cases that spent longest in water on 29eef55f (no drowning then; 1,000 to 5,400 wet ticks each), run on the merged tip: **6 died**
  (seg1-025, seg1-026, seg1-035 and squad-123 digging, seg3-031 and squad-045 exploring), each 27 to 36 s in, after 1,600 to 2,000 wet
  ticks (the 1,400 ticks of a player's breath and then the drowning damage); 4 of the 6 had arrived or finished on 29eef55f. The same tip
  with `LEVY_AGENTDROWN=0`: seg1-025 no death (time limit, as before), seg1-026 arrived in 70.4 s (as before). So the evidence supports a
  fix, and it is not in this branch: a player surfaces for air when the breath runs low, and the body's actions do not. The fix would be
  a breath guard on the agent body (under water with a third of the breath left: stop the action, swim up to the nearest air, wait for
  the breath, go on) and a dive limit in the trip planners (no route stays under water longer than the breath allows). It touches the
  dig, the trip and every script's step, so it needs its own bench and full lab; it is left to the coordinator to hand out (parity2 made
  the rule, moveplan owns the planners).

## What still fails, and why it was left

- **Long digs.** Most return_home cases start 100 to 250 rows down with rock between the body and home. The way up is a dig with a
  Copper Pickaxe at a player's pace (45 ticks a block, two blocks a row straight up: 0.67 rows a second), so no player gets home from
  there inside the bench's 75 s (OBSERVED: seg1-084 and seg1-085 spend 73-75 s of the 75 digging). The bench's limits are unchanged.
- **The trail is not in the bench.** A bench case starts from a teleport, so BREADCRUMB never acts there; the climb lab's detour is its
  only measure. The real runs it is for look like squad-048: an explore 215 rows down and 120 across before the return.
- **The walk's own jumps** (ledges and gaps, not the climbs) keep a one-push arc to the player's top: it gets there in 22 ticks where a
  player takes 27, so a ledge jump is up to 5 ticks quicker than a player's (INFERRED; it rises no higher). Giving them the held profile
  changes how every jump the route planner and the walk executor plan behaves from the first tick (the held arc is lower for the first
  ten ticks, so a jump taken close to a ledge meets its side). That is for the movement owner.
- **6-row steps now have 2 px to spare** (98.07 px over 96) instead of 6: JUMPPARITY moved seg1-037's trip into a pool (it ends bobbing
  a row under its goal, 34.6 s instead of 44.0 s with the switch off; the rc328 base fails it too). INFERRED: a planned 6-row step from
  a half block or a slope can now come up short where it did not; no such case was seen.
- **The walk executor does not follow every jump the walk-only flood plans** ("path-blocked: goal-above" under a jump the flood counted
  on; OBSERVED in seg2-032, traced). That is why CLIMBWALK is off; it is the movement owner's.
- **Goals in the air**: go_to ends on the floor under such a goal and says so; building up to stand at a point in the air is the
  agent's call (build_up). Not changed.
- **The winding caves**: the trip planner climbs through `cave_zig`'s thin ledges (a 6-row climb and two blocks mined) rather than
  walking the 30-tile zigzag; the planner's costs are moveplan's. Not changed.
- **Fresh hands at each body action** (`AgentBody.Begin`, before this work): a new action can use its item up to one animation early,
  once per action. The climbs run as one action each, so no climb uses it. Not changed.
- **seg2-045** (build_up of 2 rows, lost against the base; OBSERVED, twice): ROPEROOF skipped the rope under the dirt two rows over the
  head; build_up stepped onto a block one row up, called the climb done there (its goal row plus one, its own tolerance), and the body
  stood back on its start row once the action ended. On the base the rope lifted it a row and platforms took it three rows up. The
  body was not in water (a first reading said so; the fix made for that was taken out again). Where a step's edge leaves the body is
  build_up's older rule; not changed.
- **Potion of Return** is not used as a recall item: its portal back is not emulated.

# realgoto (from rc328 ea0a741): go_to in the real games against the bench

The puzzle: on the real-move bench (old runs' calls, regen327 worlds) rc328's go_to reaches 80 of 108; in the 12-22 solo games d1-d3 on the same
code go_to "reached" 17 of 58, "stuck" endings doubled (7 -> 14) and go_to deaths went 2 -> 4. Everything here is agent-only and every change has a
`LEVY_*=0` switch. Lab dir `/home/user/realgoto-lab/`. OBSERVED = read from the recorder (`brain`/`move` fields, events, decisions), a lab trace or a
bench line; INFERRED = reasoning or code reading.

## Why the bench and the games disagree (OBSERVED unless marked)

Short answer: the real tally undercounts, the real calls are much harder trips than the bench's, and a quarter of the real failures need live enemies,
the agent's own rules or the agent's own choice. Read from the runs' own end events (`realmoves_truth.py`), d1-d3's go_to calls were **done 25 of 58**
(43%), against c1-c3's **37 of 81** (46%); failed or stuck 16 of 58 (28%) against 30 of 81 (37%). By kind, d1-d3 against c1-c3: body go_to done 8 of 17
(18 of 48), failed 2 (20); queue steps done 9 of 17 (15 of 23), failed 6 (7); go_to script done 8 of 24 (4 of 10), stuck 8 (3). "Stuck doubled"
is the script's word for failing, and Ada ran the script 24 times instead of 10: its share of the go_to calls went from 12% to 41%, and its failure
rate stayed at about a third. The body go_to's failure rate fell from 42% to 12%.

Five things, in order of weight:

1. **The tally counts calls that did not fail.** `realmoves_extract.py` reads a call's end off the samples and the next event, and a queue's go_to
   step off the samples between queue events. 12 of the 41 "failed" go_to calls did not fail: 4 body go_to's that arrived (`action_done arrived`)
   but were followed by a script whose own go_to walks kept the sample's action name `go_to`, so the call looked "replaced" or "short" (d1 27301,
   231640, 310994; d3 327843 failed "stuck" 33 s before a death the tally gave it); 6 queue steps whose queue ran on past them or finished (d1 219865,
   222385, d2 69131, 342491, d3 240488) or whose "stuck" text is the previous queue's (d2 334631: that queue's craft refusal, logged the same tick;
   d3 229928); 2 refusals (busy with explore; dead). One call it counted done was a death (d3 329871, below).
2. **The d calls are much harder trips.** Median straight distance 55 tiles against 18 on the regen327 go_to cases; 19 of 53 cases over 100 tiles
   (16 of 133); 27 of 53 more than 20 rows up or down (21 of 133); 24 of 53 are go_to scripts (25 of 133). On the bench, rc328 reaches 27 of the 53 d
   cases (body go_to 17 of 29, script 10 of 24), against 80 of 108 body go_to's on regen327.
3. **Live play: fights, night and the agent's own rules.** 3 deaths in fights, a go_to cancelled by the agent at hp_low mid-fight, 3 queue steps
   given up after fight cancels, a go_to cancelled 15 ticks after its start for 25 s by heal_below, a knock-back into a shaft. None of these exist on
   the bench (hostiles cleared every 3 s, day, no tactics).
4. **The agent's own choices.** 4 calls cancelled or replaced on purpose (a chest or a Life Crystal came into view), one of them 6 tiles short.
5. **Movement failures that also fail on the bench**: 11 executor stucks and 5 climbs or trips with no way (below), most in two places (a flooded
   pocket under obsidian at (2886,1209), the house east of spawn).

## The 41 failed go_to calls by cause

"Tally" is the extractor's outcome; "lab" is rc328 on the bench with hostiles cleared (the d cases, `realmoves/solo1222/go_cases.jsonl`,
each run's 100-minute world with the view record's tiles put back); "-" means no bench case (a refusal or a queue step folded into another case).

| cause | calls (run tick, tally) | lab on rc328 | evidence (OBSERVED unless marked) |
|---|---|---|---|
| not a failure (accounting) | d1 27301 repl, 231640 repl, 310994 repl, 219865 short, 222385 short, 35334 busy; d2 69131 short, 342491 short, 334631 stuck, 304604 refused (dead); d3 229928 stuck, 240488 short | reached where replayed | `action_done arrived`, `queue done` or the queue went on past the step; the stuck texts belong to the previous queue |
| agent's choice | d1 198313 (6 tiles short, a Gold Chest), 338549 (a chest); d3 340958 (a Life Crystal), 348308 (a chest) | d1-019 reached; the others long trips | `cancel_script` / a new queue right after a find |
| combat: death | d2 269662 (Sapphire Crawlers), d3 9733 (Jungle Bats, HP 23 at the call), d3 324000 (Zombie, spawn, night) | reached (d2-023, d3-050); d3-001 start inside blocks | brain `engage` / `march`, `death` by a creature |
| combat: the agent cancelled at hp_low | d2 148677 | fails (d2-009, 37 s, its own climb) | `hp_low` then `cancel_action` in the same tick |
| combat hold: queue step given up after 7 fight cancels | d3 188648, 189638 (no target ever held), d1 329351 (target held) | d3-031 reached in 23 s | samples `fighting; step 1 of 5` every 4 s with target -1, brain `order`; `REFUSED: go_to cancelled` |
| heal_below cancels | d1 215228 | reached (d1-022) | `tactic:heal FAIL: potion sickness` every 15 ticks, the body never moved, no action end event |
| knock-back into a shaft (death, tallied done) | d3 329871 | reached without the Zombie | below |
| goal inside blocks, script loops at the stand | d2 233811 (8 tiles short for 112 s, zombies, shelter at 22 HP) | fails the same way (d2-019, d2-020: 6 tiles off for 90 s) | the body's go_to ends "arrived" at the resolved stand, the script sends it again |
| executor stuck (route found) | d1 35402 (91 s bobbing in a 2-wide water hole at (3715,384), 976 tiles walked); d1 307452, 313186, 316095 (q), 329351 (s) in the flooded pocket at (2886,1209); d1 343091 (stuck at (2965,1056), cave bats, water); d3 239048 (house east wall), 229448 (q, house, walk_only); d3 26489 (script oscillated 45 s, a body go_to from the same spot arrived in 31 s); d3 64354 (40 s without moving a pixel at (3200,653), night); d3 327843 ((3210,409)) | d1-009, -038, -041, -042, -047, -053 fail; d3-042, d3-039 fail; d3-005, d3-012, d3-051 reach | `a way exists, but the body could not get past`, `no headway`; samples |
| no route / climb failed | d1 316095 (479 rows up from the pocket), 320777 (Minecart Track blocks the climb's dig); d2 205978 (235 up, a Magic Water Dropper), 290322 (209 up, 10 climbs); d3 227955 (476 down, "no way on foot") | all fail (d1-043, -045; d2-017, -024; d3-038) | the stuck texts |

## The d3 death (1:32:10, x 3066)

What happened (OBSERVED, samples every 30 ticks, the inventory and tile records):
- `go_to (3064,478)` (the script) walked 150 tiles west along the surface to (3065,406), then went down at 1 row per 30 ticks with x fixed at 3065.7.
  It was **digging, not climbing down**: Dirt Block +1-3 and a torch every 10 rows in the bag record, and the tile record shows the old shaft at
  x 3066-3067 open from row 407 to 463 *before* the body got there. The trip planner's shaft step pairs the body's column with the cheaper column
  beside it, and an open column costs nothing, so the plan dug down x 3065 with the body's box 5 px over the old shaft (INFERRED from the code,
  `AgentWayfinder` shaft step; the lab replay digs down x 3064-3065 beside it, OBSERVED).
- A Zombie came down the old shaft (view record: type 332 at (3066.3,425.6) at tick 331673, the body at row 430). Two hits from above, both with
  `move knock`; after the second the body's x was 3066.6, over the open shaft, and it fell from row 437 to 474 in one second. The fall was measured
  from row 431 (the first hit): 47 tiles, 22 past the free 25 at 10 a tile, 220 > 100 HP.
- 8 ticks before the death, at row 473.9 and falling, the script ended "arrived at (3064,478). 4 tiles from": its arrival test was a distance from
  the body's centre, with no check that the body stood anywhere. Ada's bug report ("said arrived while the body was at the top/side of my old
  shaft") read the order of events from that message.
- She wore Shoe Spikes and carried 409 Rope.

What a player does (decompiled `Terraria.Player`, tML 2026.08, ilspycmd 9.1):
- `Hurt`: knock-back sets `velocity.X = kb * hitDirection`, `velocity.Y = -kb * 7/9` and `fallStart` to the current row. Being knocked about is player
  behaviour, and is kept.
- On a rope (`pulley`): `if (velocity.X != 0f) pulley = false;` a hit's knock-back **does** take a player off a rope. `FindPulley` grabs it again only
  with up or down held and the body's centre over the rope column, so in a 2-wide shaft a knock toward the far wall can leave the player falling.
  A rope is no protection against this.
- `WallslideMovement` with `spikedBoots` 1 (Shoe Spikes, Climbing Claws): holding toward a wall that is solid at the feet row and the row under them,
  while falling faster than 0.5 px a tick, the speed is set to 0.5 (4 with down held) and **`fallStart` is reset every tick**. `spikedBoots` 2 holds the
  player still. A player falling in a shaft in Shoe Spikes who holds toward either wall slides to the bottom and takes no fall damage, however deep.
  That is what a careful player in Ada's boots does, both to go down the old shaft in the first place and to catch the knock-back.

Reproduced (`realmoves/solo1222/knock/`, OBSERVED): three cases from the run's tick, the bag and gear of that moment and the tiles the view
record had (x3-knock-far: the whole script from (3212,412); x3-knock-top: body go_to from the shaft's lip; x3-knock-s: the script from the lip), with a
Zombie spawned 6 rows over the body and a column west of it the first moment the body is in the air over a 30-row drop under any column of its box
(`hostile_on_air` with `any_col`). The lab's tracker now waits 2 s after a trial ends (`--rm-settle`): without it the script's mid-fall "arrived"
ended the trial before the body landed, and the bench counted the death as a reach, as the run's tally did.

| build (2 runs x 3 cases) | deaths | reached |
|---|---|---|
| this branch with WALLCATCH, SPIKESLIDE, DIGDROPWALL and ARRIVEGROUND off (rc328's behaviour) | **3 of 6** (x3-knock-top twice; x3-knock-s once: "arrived at (3064,478). 4 tiles from" 3.3 s in, then the death, Ada's sequence) | 3 |
| this branch (WALLCATCH and SPIKESLIDE on) | **0 of 6** | 3 (the others alive, fighting the Zombie at the shaft's foot when the trial ended) |
| WALLCATCH off alone (no slide planned, DIGDROPWALL on) | 2 of 3 | 0 |
| SPIKESLIDE off alone (the dig beside the shaft, WALLCATCH catches the knock) | 0 of 3 | 2 |
| DIGDROPWALL off alone (the default now) | 0 of 3 | 3 |

Without the Zombie (x3-shaft cases, rc328 against this branch): the same trip digs 93 blocks down beside the old shaft in 37-52 s on rc328; on this
branch the plan is `walk>(3064,477)`, a slide down the open shaft, arriving in 4-12 s with no fall damage.

Without wall-climb gear (the same cases with Shoe Spikes taken off, `realmoves/solo1222/knockns/`, 2 runs each) the knock at the lip kills
4 of 6 on this branch's default and 5 of 6 with DIGDROPWALL on: the Zombie in these cases comes the first moment the body is over the hole, at the
lip, where no dig choice acts, and DIGDROPWALL's detour stuck once more (x3-ns-far). A careful player without spikes has no catch either: a rope does
not hold against a knock-back (above). What would help is a descent in survivable stages (a platform every 20 rows down a shaft a body has to go down)
or not standing at a deep lip with a hostile over it; neither is built here (below).

## What changed (agent-only, each with a `LEVY_*=0` switch)

- **WALLCATCH** (`SoldierNPC.AgentWallCatch.cs`, run from `PostAI`): an agent body with wall-climb gear (`Abilities.SpikedBoots`) that is falling where
  the landing would hurt (rows fallen since the fall start plus the deepest drop under any column of its box past the free 25 + extra, or lava) presses toward a wall beside it
  (the player's contact test: solid at the feet row and the row under, 1 px past the hitbox) and slides down it at 4 px a tick, its fall start reset
  every tick, as `Player.WallslideMovement` with the direction and down keys held. With no wall in contact but one within 18 px, it steers toward it at
  the player's run slowdown and acceleration. A fall whose landing does not hurt is left alone (a player just lands). Ordinary levies are unchanged.
- **SPIKESLIDE** (`PathSearch.SlideSafe`; the agent profile of `Pathfinder.AFall`, `AgentWayfinder.Fall`, `SoldierNPC.AgentDropSafe`): for a body with
  wall-climb gear and no wings, a drop deeper than the safe fall is planned (and the ledge check walks off it) when a wall the body can press
  against (two rows high, in the column beside the falling one) runs beside the drop to within the safe fall of the landing. Not past an agent's
  own `max_drop` bound, and only while WALLCATCH is on (with it off the slide is not planned: an early build planned it anyway, and 2 of 4 shaft
  cases fell to their death with WALLCATCH alone off).
- **DIGDROPWALL**, **off by default** (`LEVY_DIGDROPWALL=1` opts in; `AgentWayfinder` shaft step): a shaft step with an open drop that kills right beside the body (the paired column is the hole, or the
  column next to the pair is) costs 8 more, so a dig down keeps a column of rock between the body and the hole. A drop the body can slide down
  (SPIKESLIDE) does not count. Taken off after the A/B: on x3-shaft and x3-knock-far it sent the trip 120 tiles past the goal to a climb that stuck (4 of 4 runs), and on the cases without spikes it did not stop a death (5 of 6 died with it, 4 of 6 without).
- **ARRIVEGROUND** (`GoToScript.Settled`): the go_to script calls a trip done only with the body on the ground, in a liquid, or still on a rope.
- **GOTOSTAND** (`GoToScript.Step`): a walk that ended "arrived" or "already at" the stand the body's go_to resolved (the goal inside blocks or in the
  air), within 12 tiles of the goal, ends the script; it no longer sends the same walk again until its time or the agent runs out.
- **FIGHTPICKUP** (`ScriptRun.Tick`, `InFight`): while a script waits on seen hostiles the combat AI has not taken up (FIGHTREAL's 3 s pickup window),
  the body's action goes on; it is cancelled when the combat AI holds a target. OBSERVED in d1-d3: 368 of 598 suspensions never had a target or an
  engage sample, all 4 s or shorter, and 307 of them came while an action was under way (explore 219, queue 56, mine_until 23, go_to 5), each one
  cancelling it; in d3 such suspensions recurred every ~4 s while the body bobbed in a shaft (a hostile coming in and out of sight restarts the window). Steps and walks a fight cancelled are counted by the cancels
  (`FightCancels`), not by the suspensions, so the queue's 6 retries and go_to's resend count real interruptions only.
- **TACTICSICK** (`TacticsRunner`): `heal_below` reads the body's own potion sickness (`SoldierNPC.PotionSickness`, which `UseItem` refuses on), so it
  no longer cancels the body's action every 15 ticks for a drink that cannot happen.
- Tooling: `tools/agents/realmoves_truth.py` (outcomes from end events); the real-move lab's `hostile_on_air` may measure the drop under any column the
  body covers (`any_col`).

## What still fails (INFERRED unless marked)

- **The flooded pocket at (2886,1209)** (d1, 6 calls over 30 game minutes, OBSERVED; fails on the bench with and without this pass): a pool under an
  obsidian roof. The executor stops "a way exists, but the body could not get past" at (2886,1209) and (2893,1204), the climbs out are refused by a
  Minecart Track and by the planner's own climb heads. Candidates: swimming edges the planner takes that the swim executor cannot (a 2-wide gap over
  water), the obsidian the Iron Pickaxe cannot mine closing the dig legs, the track (furniture) closing the climb column. Not traced to one cause.
- **A 2-wide water hole at (3715,384)** (d1 35402, OBSERVED in the run and on the bench): the body bobs in it for 80 s; its script counts the bobbing
  (more than 3 tiles from its anchor) as progress, so it never ends "stuck" by itself (the agent cancelled it after 91 s, 976 tiles walked).
- **The house east of spawn** (d3 229448, 239048; d3-042 on the bench): from inside the house the walk to the hill east of it stops at the house's
  inner wall or at the door. Not traced here.
- **Long climbs** (200+ rows) and the 476-row trip down: climbs blocked by placed objects (a Magic Water Dropper, a Minecart Track); the go_to script's
  climber gives up after 8-10 tries.
- **A queue gives a step up after 6 fight cancels** even with a held target (d1 329351): the go_to script resends without a cap. Left as is: the queue's
  cap is its own design, and with FIGHTPICKUP only real fights count against it.
- **Lab-only failures** (d1-007, d1-027: real arrived in 3 and 6 s): both start next to the house the run built later; the rewind never removes
  furniture or doors, so the lab's start has a house the call never saw.

- **The go_to script's loot detours** (OBSERVED): the same 22-tile trip took the body go_to 6 s and the go_to script 47 s in the lab (x3-s31 / x3-q31,
  4 runs), the script spending most of it on a `go_near` detour to loot it then reached; in the run, the script's trip at d3 190383 spent 25 of 44 s in
  `go_near`. A detour has no time limit of its own beyond the walk's no-headway clock. Not changed (a detour cap is a design choice).
- **Without wall-climb gear, a knock at a deep lip** still kills (above).
## Numbers

**The d cases** (53 cases from d1-d3's 58 go_to calls, tML 08, hostiles cleared, one run each; rc328 = ea0a741, this branch = the final build):

| | rc328 | this branch |
|---|---|---|
| all (53) | 27 | **28** |
| body go_to (29) | 17 | 18 |
| go_to script (24) | 10 | 10 |
| deaths / falls / fall damage | 0 / 0 / 0 | 0 / 0 / 0 |
| bench seconds, all 53 | 2103 | 1968 |

Gained d3-054 (the go_to to the shaft's foot from spawn: 60 s timeout -> 11.8 s, a slide). Lost none. Where a switch acted: d3-052 (the death's own
trip, without the Zombie) 36.7 s -> 12.7 s; d2-019 and d2-020 end "arrived as near (3645,420) as the body can stand" at 70 s and 61 s instead of looping
6 tiles off to the 90 s limit (the bench still counts them short: the stand is 5 rows from the goal); d2-023 75 s -> 56 s. An earlier build's slide
(walls two columns off) took a 27-row fall on d3-056 (19 damage); the final build plans walls beside the falling column only and has no fall there.
Cases where no switch acted vary between runs by up to 20 s (d1-015 32.6 s and 41.0 s, d1-035 69 s and 90 s), with the same outcome.

**The regen327 set** (worlds per run_bench.sh: the regenerated AdaCmp, `/home/user/solo3128/pristine/AdaCmp.wld`, whose rewind edits match
regen327's case for case; 325 of the 361 cases: the 36 dig_to, build_up and bridge_to cases without wall-climb gear were left out, since no switch
of this pass can act on them; one run each):

| | regen327 (3.1.27) | this branch |
|---|---|---|
| all (325) | 157 | **233** |
| body go_to (108) | 64 | **81** (movepass4r's b18bc9f: 80) |
| go_to script (25) | 9 | 11 |
| dig_to (101) / build_up (18) / bridge_to (11) / go_near (23) | 36 / 4 / 2 / 17 | 77 / 12 / 8 / 18 |
| explore / mine_until / return_home / climb_out | 13 / 7 / 3 / 2 | 14 / 7 / 3 / 2 |
| deaths / fall damage | 0 / 19 | 0 / 0 |

Lost against regen327: seg1-035, seg2-009, seg3-034, squad-084, squad-208 (seg1-035, squad-084 and squad-208 are movepass4r's known three; seg2-009 is
one of movepass4r's dd241f3 losses; seg3-034 none of this pass's switches acted on).

**A/B: every case where a switch of this pass acted, with all of them off** (rc328's behaviour; the other cases are unchanged code paths):

| | cases | reached off / on | flips | seconds off / on |
|---|---|---|---|---|
| regen327 set | 31 (SPIKESLIDE 24, WALLCATCH 5, ARRIVEGROUND 4, GOTOSTAND 2) | 14 / 14 | none | 1596 / 1447 |
| d cases | 10 | 4 / 5 | gained d3-054 | |

Times where a switch acted: seg1-024 37.7 -> 7.1 s (a slide), seg3-056 81.0 -> 19.7 s and squad-186 67.6 -> 41.6 s (ARRIVEGROUND: the script no
longer ended on a mid-air pass, then went round again), seg2-002 90.5 -> 64.0 s and seg3-029 86.4 -> 52.5 s (GOTOSTAND). Single-switch A/B on the
cases where each acted (at most 12 a run): SPIKESLIDE 24 cases 9 / 9, GOTOSTAND 2 cases 0 / 0, ARRIVEGROUND 4 cases 4 / 4; no flips, no deaths.
FIGHTPICKUP and TACTICSICK never acted on the bench (hostiles cleared, no tactics set).

## Which failures need live play (OBSERVED, the bench above against the run)

Reproduce on the bench with hostiles cleared (rc328 and this branch alike): the flooded pocket (d1-038, -041, -042, -043, -045, -047), the water
hole (d1-009), the house exit (d3-042, d3-039), the long climbs and trips (d1-051, -053, d2-017, -024, d3-038, -056, -058, at the bench's 60-90 s
limits), the goal-inside-blocks loop (d2-019, -020; ended by GOTOSTAND).
Fail only live (reach on the bench): the three fight deaths' trips (d2-023, d3-050), the queue steps given up after fight cancels (d3-031 in 23 s),
the heal_below cancel (d1-022), d3-051 ((3210,409)) and d3-012 (40 s without moving a pixel at (3200,653) at night, no hits, brain `order`; not
found), the knock-back death (d3-052 without the Zombie). The fight-cancel replay (x3-q31: the queue with the run's piranhas, jellyfish, bat and
shelly spawned) did not reproduce the suspensions in the lab (2 runs each, FIGHTPICKUP on and off, all reached in 6-23 s): FIGHTPICKUP's effect on
those three calls is INFERRED from the run's samples and the code, not measured.
## Proposals for ordinary levies (not applied)

- WALLCATCH for an ordinary levy wearing wall-climb gear when fall damage is on for it (`SoldiersTakeFallDamage`): it is what a player does with the
  same accessory. With the default (no fall damage) it changes nothing.
- SPIKESLIDE in the ordinary profile of the route planner: a levy with spikes could take a shaft down instead of walking round. Changes routes, so
  Eve's call.

## Gates (the final build, tML 08)

- **Full agent lab** (`AL_TIMEOUT=6000 agentlink_lab.sh -b -t 08`, lab dir `realgoto-lab/labC`): **607 pass / 2 fail**, 74 exception lines (the lab's own
  injected faults, as in every pass since movepass3). The two:
  - the respawn world-load check ("a saved body put back at world load over a 40-tile shaft appears on the floor beside it"). It flakes on rc328 too,
    in its own section (`AL_ONLY_RESPAWN=1`): rc328 fails it 2 of 2, this branch 1 of 3, this branch with WALLCATCH and SPIKESLIDE off 1 of 2. In every
    failure the body is alive and unhurt but sampled 2 rows over the floor (mid-hop) 5 s after placement; a 5th run on this branch was cut by a restart.
  - the shared-scan perf check, 1.12 ms per tick against the 1.0 ms bar (0.48-0.76 in earlier passes' full labs). The scan is perception code
    this pass does not touch; not rerun (another job was waiting for the cores), so load noise is INFERRED, not shown.
- **Movement lab** (`AL_ONLY_MOVE=1`, 219 trials, one run each): rc328 153 reached, 2 deaths (real05-underground, real-explore2); this branch 152, 1 death
  (real-dig2); stuck spells 411 -> 412. Gained real-explore0; lost real-dig2 and real-dighold2. Both of those died or stopped on the Rolling Cactus at
  (828,382), the start-tile cactus that earlier trials knock loose (combatleash); no switch of this pass acted on them. ARRIVEGROUND acted on 15 script
  trials and FIGHTPICKUP on real-explore2, none of them flipped.
- **CombatHarness travel, ordinary levies** (15 levies, 900 tiles, ShipWorld copy, two runs each): rc328 15/15 arrived, 5713 and 5693 ticks, 105 of 105
  routes; this branch 15/15, 5689 and 5689 ticks, 105 of 105 routes. Every change is behind an agent check (`AgentParity.IsAgent`, the agent profile
  of the planners, the scripts).
- Section checks: `AL_ONLY_SYS=1` 65/0.

# levymove (from worktree-levy-stardust fbc9ea7e): ordinary-levy movement, Eve's 12-23 approvals

Eve approved three of the ordinary-levy proposals on 12-23 (pending since 12-09): keep off spikes when a safe way exists, step off a
hole's edge instead of stalling, and no jitter on a shaft's lip. Each has its own switch, default on; `=0` gives the old behaviour
back. Agent bodies keep their own rules: their two helpers (`AgentHoleNudge`, `AgentLipSide`) now call the shared geometry
(`SoldierNPC.HoleEdgeSide`, `LipSide`), the same code, behind their own switches. OBSERVED = seen in a lab run or trace.

## The lab: the levymove course

`LEVY_HARNESS_SCENARIO=travel LEVY_TRAVEL_COURSE=levymove` (`Common/Testing/CombatHarness.TravelLevyMove.cs`), ordinary levies of
mixed gear (none, Hermes Boots, Angel Wings, a Grappling Hook) by map order, camps every 150 tiles:
- **spikes** (80..95): the road's top row is spikes, with a platform bridge three rows up from 72 to 103 (a safe way exists);
- **hot** (230..245): the same with meteorite (a hot tile: On Fire!);
- **hole2x6** (380), **shaft2x18** (530), **shaft3x18** (680): a hole or shaft as the only way on, under a 40-high wall, a 4-row tunnel
  at the bottom and a ramp up the far side;
- **uturn** (830): a 2-wide hole 10 deep in the road whose way on goes back under the road it was reached by (the goal in that tunnel:
  `LEVY_TRAVEL_TO=820 LEVY_TRAVEL_GOALDY=10`).
Per levy (levies.csv): hazard strikes and their damage, seconds of On Fire!, seconds grounded on a lip (one column of the box over a
floor, the other over a drop of 3 rows or more) and the turn-rounds there; a 3-second lip spell is logged with the body's state. The
lip measure also runs on the world course. New harness knobs: `LEVY_TRAVEL_DX` (px added to the spawn x), `LEVY_TRAVEL_GOALDY`
(rows under the course surface), a DBG trace before the order; the RESULT line carries the switches and how often each acted.

## Reproduced first (switches off, OBSERVED)

- **Spikes**: on the full course every levy took 2 or 3 spike strikes (91-158 damage; 38 strikes and 1925 damage over 15 levies) and
  3.7-4.5 s of On Fire! (62.4 s in all), though the bridges were there. Two causes, both seen in traces: the route search treated
  spikes as floor, and an unequipped levy that did take the bridge dropped through it onto the spikes (`dropWhy=ok`: the brain's drop
  request, its leg goal lying lower, armed the platform drop).
- **Hole edges and the shaft lip**: on the clean hole and shafts, whose way on leads on, no levy stalled (lip 0.1-0.5 s: the walk's
  momentum carries the box the last 2 px). The failure needs the way on to point back over the floor the body stands on:
  - on real ShipWorld terrain (world course, goal `cave:120`), three winged levies stood on a lip at about x 2380, 205 rows down,
    for 55 s with 645-693 turn-rounds. The trace (`LEVY_TRAVEL_DBG`): the drop waypoint 0.4 tiles right and 6 rows down, the next
    one a tile left; the aim past the drop takes its side from that next point, so it pulled the body back onto the floor every tick
    (±0.02 px/tick for half a second at a time, then wider swings);
  - on the uturn hole: levies stood on the lip 20-52 s turning round 224-534 times; 8 of 15 arrived within 60 s.

## What changed (ordinary levies only; agent bodies unchanged)

- `LEVY_LEVYSPIKES` (`Pathfinder.cs`, `RoutePlanner.cs`, `SoldierNPC.Movement.cs`): the route search (the planner's and the short
  local search) runs first with every cell under, beside or over a tile that hurts on touch closed (`PathSearch.LHazard`: the agent
  rule `AHazard` without its pressure plates, which a levy never trips; a hot tile does not count for a body with fireWalk, as
  `Collision.HurtTiles` skips it then: `MovementAbilities.HotSafe`, part of the route key). Only when that search does not reach the
  goal, having closed such a cell, is it run again the old way, over them (no hazard in the window: one search, as before). A route
  that walks a platform over spikes is not left by a brain drop request whose landing touches one (`PlatformDropOntoHazard`); the
  route still drops where it goes down, and the dodge and charge-lane drops are untouched.
- `LEVY_LEVYLIP` (`ResolveLocalGoal`): movepass4r's DROPLIP for ordinary levies: a body held on a drop's lip by the edge of its box
  aims to the floor's far side (`LipSide`), not toward the route's onward point.
- `LEVY_LEVYHOLE` (the executor's hole nudge): movepass2's HOLENUDGE for ordinary levies on a route: a body perched on a hole's edge,
  its route falling down the hole and nothing moving it sideways, steps off the edge.

## Numbers (OBSERVED, tML 2026.08, this machine; one run per row unless it says)

| run | arrived | spike strikes / damage | On Fire! s | lip s (max) | turn-rounds | rule acted |
|---|---|---|---|---|---|---|
| full levymove course, all off | 11/15 | 38 / 1925 | 62.4 | 3.5 (0.3) | 0 | - |
| full levymove course, all on | 11/15 | 0 / 0 | 0.0 | 3.7 (0.3) | 0 | safe routes 105 of 105, drops refused 279, lip 188 |
| uturn, from 770, all off | 8/15 | - | - | 343.7 (51.9) | 3720 | - |
| uturn, LEVYHOLE only | 7/15 | - | - | 337.9 (40.3) | 4054 | hole 0 |
| uturn, LEVYLIP only | 13/15 | - | - | 3.9 (0.3) | 0 | lip 174 |
| uturn, all on | 13/15 | - | - | 3.9 (0.3) | 0 | lip 175 |
| uturn, all on, the final build | 12/15 | - | - | - | - | lip 161, every one turning the body toward the hole |
| uturn, from 800 (a local path, no route), off / on | 8/15 / 13/15 | - | - | 20-52 a levy / 0.2-0.3 | 224-534 a levy / 0 | lip 168 |

- On the full course the 3 winged levies stop at the hole2x6 tunnel's exit in both arms (their planned arc out of the tunnel is not
  flown; not one of these cases), and one unequipped levy ends 15 tiles short in both.
- The 2 levies of 15 that miss the uturn goal in every arm stand on the road right above it and jump in place: the trip is short
  enough (24 tiles, 10 rows) to skip the planner and the short search finds no way (not one of these cases).
- **LEVYHOLE never acted** in any run: with the drop aim on, a perched levy on a drop waypoint is always given a side (the aim), and
  the nudge only acts when nothing moves the body sideways (both sides read as walls, or no aim). The stall Eve approved fixing is the
  lip turn-round above, which LEVYLIP removes; LEVYHOLE is the agent rule for the case that is left, kept for parity with agent
  bodies and measured as a no-op here.

## Ordinary levies elsewhere (the CombatHarness travel gate)

The standard 960-tile walk course (`LEVY_HARNESS_SCENARIO=travel`, 15 levies, `FROM=20 TO=920 CMDFAR=20 NOHOP=1`, a ShipWorld copy),
base fbc9ea7e against the tip:

| build | run | arrived | ticks | routes found | route nodes | mean / max arrival s | falls |
|---|---|---|---|---|---|---|---|
| base fbc9ea7e | 1 / 2 / 3 | 15/15 x3 | 5715 / 5689 / 5683 | 105 x3 | 80,480 / 82,932 / 84,513 | 77.2-77.3 / 92.7-93.3 | 12 x3 |
| tip (3 runs, then 1 on the final build) | 1 / 2 / 3 / 4 | 15/15 x4 | 5708 / 5701 / 5708 / 5720 | 105 x4 | 82,789 / 82,922 / 83,447 / 81,334 | 77.1-77.4 / 93.0-93.3 | 12 x4 |

Inside the base's own spread, per gear class too. The course has no tile that hurts (no second search, no drop refused). LEVYLIP
acts 361-370 times a run there (bodies held on the lips of chasm A and the ledges) and changes no decision (lipTurned 0: the floor's
far side is where the route goes on), so nothing differs.

After merging the integration branch (realgoto, cb3694e) into levymove (d8e1d256), the same gate against the new base:

| build | run | arrived | ticks | routes found | route nodes | mean / max arrival s | falls |
|---|---|---|---|---|---|---|---|
| base cb17dcea (code cb3694e) | 1 / 2 / 3 | 15/15 x3 | 5725 / 5720 / 5720 | 105 x3 | 80,802 / 83,808 / 82,246 | 77.1-77.4 / 93.3-93.4 | 12 x3 |
| tip d8e1d256 | 1 / 2 / 3 | 15/15 x3 | 5713 / 5683 / 5708 | 105 x3 | 84,207 / 83,479 / 80,969 | 77.1-77.4 / 92.7-93.2 | 12 x3 |

LEVYLIP acted 365-371 times a run and changed no decision; no second search, no drop refused. Two exception traces in six runs,
both outside Levy: the AmbienceServer race this harness is known for, and tML's own MemoryTracking reading `/proc/<pid>/stat` of a
process that had just exited (another builder's processes on the machine).
The levymove course on d8e1d256: all off 10/15 arrived, 37 spike strikes, 1813 damage, 63.0 s of On Fire!; all on 11/15, none
(105 routes hazard-free, 274 drops refused). The uturn hole: off 9/15, 276.9 s on the lip (one levy 37.7 s), 3108 turn-rounds; on
14/15, 4.2 s (at most 0.3 s a levy), none (190 lip sides, all of them turning the body toward the hole).

## The ship gates on the merged tip (d8e1d256; the docs-only 50eedea9 for the suites)

- **Full agent lab** (`AL_TIMEOUT=6000 agentlink_lab.sh -b -t 08`, private dirs, ports 9670/9671): 660 pass, 0 fail (74 exception
  lines, the lab's own fault tests). The levydodge group inside it 11/11; parity2's AGENTDODGE checks pass. (The run on 34f85bf7, before
  the merge, was 659/1: `coop: ... the stand-in stops self-stepping` saw no tick at all in its 1.5 s window, self and natural both
  flat; the coop section alone on the tip then passed 63/0.)
- **Boot suite A** (`SHIPMS=1 SHIPWOTG=1 shipboth.sh --no-world`): vanilla exc 0, every self-check fail=0 but the known summon-staff
  pick (2); Calamity exc 0 failN 0; WotG exc 0, only the known Apathanull tier; Magic Storage boot ok, world craft 36/0.
- **Shipworld B** (`SHIPWORLD_SERIAL=1 SHIPWORLD_TIMEOUT=5400`, ports 9675-9678, 4134 s): the vanilla half all PASS (the known
  summon-staff pick only, exc 7). The Calamity half (exc 87): SetAbility 37/1 (the known slime contact) and three more, each run
  again alone with Calamity on the tip and on the base (integration cb17dcea built for tML 2026.10), one server at a time:

| check (ship verdict) | alone: tip d8e1d256 | alone: base cb17dcea |
|---|---|---|
| PerfBoss, an army taking a flood: ratio 0.66, must be under 0.65 | 0.53, 0.47 (23/0 x2); with `LEVY_LEVYDODGE=0` 0.58, 0.55 (23/0 x2) | 0.48, 0.60 (23/0 x2) |
| CombatFix, the bullet hell's flights cross 5 of 8 levies, needs 6 | 8, 8, 8 of 8 (6/0 x3) | 7, 8, 8 of 8 (6/0 x3) |
| Bodyguard, a two-second hunt's growth 6.98 -> 3.63 tiles, needs +1 | 6.88 -> 12.74, 0.87 -> 12.74 (8/0 x2) | -0.30 -> 8.11, 0.71 -> 12.83 (8/0 x2) |

  The PerfBoss army wears the Brain of Confusion (4 of its 6 proc accessories rotate through each levy), so LEVYDODGE does act there:
  the cost with the fixes on is the same with the switch on, off and on the base (tip 47.5 / 32.0, switch off 47.9 / 32.3, base
  44.5 / 32.2 ms a tick), and the ratio moves as much between two runs of one build as between builds (ROADMAP: "PerfBoss flood
  ratio noisy denominator"). The CombatFix levies cannot be hurt in that scene (`dontTakeDamage` every tick, so no dodge rolls), on a Gray Brick floor; the
  Bodyguard levies carry a Handgun and nothing else, on a flat floor (the ROADMAP lists its hunt check as a flicker in earlier ship runs).

# breath (from worktree-levy-stardust 64da0c0, with climbhome and realgoto merged in): an agent body manages its breath

Goal: parity2's AGENTDROWN (on by default) made agent bodies drown as players do, but nothing in the movement managed breath. A player
manages it: dives only as far as one breath carries, and comes up for air when the bubbles run low. Every change is agent-only, with a
`LEVY_*=0` switch. Code: `Common/Agents/Body/BreathGuard.cs`, the seams in `AgentBody.cs`, `AgentWayfinder.cs`, `Pathfinder.cs`
(agent profile), `RoutePlanner.cs` (route key), `AgentTravelGo.cs`, `AgentActions*.cs` (`Resume`, `HeadedTo`, `BackToFace`),
`StatusBuilder.cs`. Lab dir `/home/user/breath-lab/` (ports 9740-9742).

## What Terraria does to a player (INFERRED from the code: tModLoader 2026.08.3.0 decompiled with ilspycmd)

- `Player.CheckDrowning` (called each tick from `Player.Update`): the head is under liquid when `Collision.DrownCollision(position,
  width, height, gravDir)` is true: a 10 x 12 px box at the top of the hitbox against any liquid tile that is not lava and not shimmer
  (so water and honey drown; lava and shimmer never do, whatever the lava immunity). A Fish Bowl or Gold Goldfish Bowl helmet
  (`armor[0].type` 250 / 4275) forces the flag on (the wearer drowns in air). A Breathing Reed held and not swinging turns it off when
  the tile 44 px over the head is not liquid (a snorkel). `gills` (the Gills buff, `UpdateBuffs` type 4) flips it: `flag = getGoodWorld
  && !flag` (For the Worthy: gills drown in air). `shimmering` and the Turtle mount (`MountID.Turtle` = 4) turn it off. For the local
  player `accMerman` (Neptune's Shell 497, Moon Shell 861, Celestial Shell 3110) turns it off (and makes the player a merfolk).
- Under: `breathCD++`; at `breathCDMax` the meter `breath` drops one; at 0 the player loses 2 life per step (no defense), and dies
  `KillMe(ByOther(1))` at 0 life. In air: `breath += 3` a tick up to `breathMax`.
- `breathMax` = 200 (`ResetEffects`). `breathCDMax` (property) = `breathEffectiveness` applied to 7, +1 while a Breathing Reed is held
  and not animating, x6 with `accDivingHelm` (Diving Helmet 268 as armor; Diving Gear 394, Jellyfish Diving Gear 1860, Arctic Diving
  Gear 1861 as accessories). So a bare breath lasts 200 x 7 = 1,400 ticks (23 s), 8,400 with diving gear, 2,800 with a reed; from empty
  the meter is full again in 67 ticks of air. Mods change `breathMax` and `breathEffectiveness`.
- The body's dummy runs exactly this (`SoldierNPC.Drown`, AGENTDROWN), so the guard reads the dummy's own `breath`, `breathMax`,
  `breathCDMax`, `gills`, `accMerman`, `shimmering` and mount: whatever gear, buff or mod sets them counts.

## What changed (agent-only; each switch on unless 0)

- **BREATHPLAN**: the route search (`PathSearch`, agent profile only; `_dv` per cell, like the wing tank's `_fl`) and the trip planner
  (`Wayfinder`, which explore's reach flood also uses) carry the ticks the head has been under water on the best way to each cell. A
  step with the head under water (water two rows over the feet) adds its time (the edge cost x the walk's ticks per tile, x1.5 for the
  water; a dig's own mining time); a step in air gives back 21 ticks of breath per tick. A step past 60% of the body's full breath is
  not planned. A dig into ground with water beside or over the head counts as under water (the hole floods). Winged bodies, bodies
  that breathe water and bodies that do not drown have no limit. Agent routes with a limit get their own route-cache key.
- **BREATH**: the reflex, run by `AgentBody.Tick` ahead of the action, for hand calls, scripts' steps and idle bodies. Every 6 ticks
  with the head under water and less than 80% of the breath left, `WayToAir` (Dijkstra through open water and air, 40 tiles round,
  swim ticks by direction measured on the bench: 13 a row up, 14 across, 10 down) finds the nearest place the head is out and the body
  can stay (a floor, or the water's top). When what is left is no more than that way's ticks x1.25 at the body's own measured pace plus
  2 s (and never later than a quarter of the meter), the body swims there (the 20 px body leans to the clear side of its way, nudged the
  last px, as the dig's lip step is), breathes until the meter is full, and hands back. The action's clock stops meanwhile; it goes on
  through `Resume`: a dig (also a trip's dig leg) first swims back down the way it came to its face, a trip plans again from where the
  body is, a walk gets a fresh headway clock. An air it could not swim to is not tried again. Three dives in a row that turn back no
  nearer the action's goal end the action with the reason. A trip whose plan from deep in a dive does not reach the goal asks for air
  first and plans again with a full breath. `hold` and `jump` (the agent's own keys) are left alone.
- **BREATHLOW**: the `breath_low` event: under water with a third of the breath or less, once a dive and at most every 10 s: the
  breath, the seconds left, the nearest air (where, how far, ground or the water's top), and whether the body is swimming up. `status`
  shows the surfacing next to the breath. Information only.
- Lab: `lab_breath` (switches at run time, counters, the guard's log); move part `breath`, opt-in; the move and real-move records carry
  `min_breath`, `head_wet_ticks`, `max_dive_ticks`, `drown_hits`, `drown_damage`, `drown_deaths`, `surfacings`, `breath_log`.

## The bug (OBSERVED)

The ten wettest bench cases (the most wet ticks on rc328: seg1-025, seg1-026, seg1-035, seg3-029, seg3-031, squad-045, squad-099,
squad-123, squad-159, squad-160; climbhome's lab was on another machine, so its ten were picked again the same way and hold its six
drowned cases), on the integration tip 64da0c0 with this branch's telemetry only (`base10`): **7 drowned, 0 reached**. Each died 27-36 s
in, after 966-1,743 ticks with the head under water: five digs down into flooded caves and two explores. The same build with
`LEVY_AGENTDROWN=0` (`ctl10m`, after the climbhome merge): 0 deaths, 6 reached. Nothing in the body's movement looked at the meter.

What the first cuts of the guard ran into, each seen in the lab's breath log and the move trace (`LEVY_MOVETRACE=5`), not guessed:
- The swim up stopped a row under the air: `SwimAssist` only pushes while the goal is more than 16 px over the feet, and the air was one
  row up (seg1-025 bobbed at rows 476/477 for 600 ticks and drowned). The way up now aims over each step and over the water's top.
- The swim up was slower than estimated: 18-20 rows in 250-270 ticks, about 13 ticks a row (a wet NPC moves at half its velocity), not
  the 5 that `SwimMaxUp` suggests; three bodies reached air with 19-41 breath left of 200. The step ticks are now the measured ones, and
  each body's own pace (the last way up's ticks against its estimate) scales the next turn.
- The body was pinned under a block of the column beside its shaft (squad-123: top at exactly row 702 for 7 s, the 20 px box 2 px into
  the solid column 3347). It now leans to the clear side (`PathSearch.ALean`), nudged the last px.
- After the breath a dig went back down its own flooded shaft one dig step at a time, 150 ticks a row (seg1-026: four steps, 0 blocks
  mined, 600 ticks). A dig now swims back to its face first.
- An air the body could not swim to was chosen again on every replan (seg3-031, 6 s at a dry cell beside it). It is not tried again.
- A trip that asked for air before every plan took squad-074 off a 9-row dive it could finish and planned it from the water's top, where
  the walk found no way. It now asks only when its plan from deep in a dive does not reach the goal.

## Numbers (real-move bench, tML 08, one run each; OBSERVED)

The ten wettest cases (above), runs as the code grew; reached / drowned:

| run | build | reached | drowned |
|---|---|---|---|
| base10 | tip + telemetry, AGENTDROWN on | 0 | 7 |
| ctl10m | climbhome merged, `LEVY_AGENTDROWN=0` | 6 | 0 |
| fix10a | first guard | (stopped after seg1) | 3 of 3 |
| fix10b | aim over the step | - | 4 (squad) |
| fix10c | lean | 2 | 0 |
| fix10d | back to the face | 5 | 0 |
| fix10e | own pace | 4 | 0 |

The wet set: every case whose start or goal is in water or whose rc328 run had wet ticks, 139 cases (`/home/user/breath-lab/wet_ids.txt`,
the same picks as the full bench). Reached / deaths / drowned:

| run | build | reached | deaths | drowned |
|---|---|---|---|---|
| rc328 (e0eac59, no drowning then) | | 93 | 0 | 0 |
| control, `LEVY_AGENTDROWN=0` | c5e9a92 | 95 | 0 | 0 |
| this branch, in the full bench | 3ea9225 | 89 | 0 | 0 |
| this branch | 5906fa8+realgoto (c5e9a92) | 91 | 0 | 0 |
| this branch, final | 8e5780b (parity3 and levymove merged) | 88 | 0 | 0 |

So drowning on these cases is gone (0 in 3 x 139 runs; the lowest meter seen was 0 once, seg1-027: 7 drowning steps, 14 life, no
death), and the body reaches 4-7 fewer than the control. The losses that repeat are time limits after surfacing: seg1-026, squad-037,
squad-123 and squad-220 end at the bench's limit (76 / 37 / 57 / 49 s) with 1-4 surfacings, where the control (no breath) arrived in
70 / 28 / 52 / 43 s. Those digs go down flooded shafts; a player with the same pickaxe would also spend the swims up and back
(INFERRED: the bench's limit comes from the original call's time, made when bodies did not drown). The others flip between runs in
both directions (seg3-029, seg3-043, squad-071, squad-074, squad-115, squad-166). seg2-026, lost once, reached in a single rerun on
the final build in 11.2 s with BREATHPLAN on and 5.5 s with it off: the dive limit makes the route search work harder there.

Full bench (`run_bench.sh`, 361 cases, the four regen327 worlds) on 3ea9225 against `rc328_e0eac59.jsonl.gz`: **251 vs 249 reached,
0 deaths on both** (regen327 itself: 163). By call: dig_to 83 / 87, build_up 21 / 17, script:go_to 12 / 11, go_near 19 / 18, the rest
equal. 13 gained, 11 lost; 26 cases surfaced. Data: `docs/agents/realmoves/breath_3ea9225.jsonl.gz`; the final wet run and its control
`breath_wet_8e5780b.jsonl.gz`, `breath_wetctl_c5e9a92.jsonl.gz`. The full bench was not run again after the parity3 / levymove merge
(the wet set was).

## Gates (OBSERVED; where they stand at the pause)

- **Full agent lab** (`AL_TIMEOUT=6000 agentlink_lab.sh -b -t 08`, ports 9740/9741) on 8e5780b (parity3 and levymove merged):
  **683 pass / 1 fail, 74 exception lines**. The fail is the world-load placement check climbhome also saw ("respawn: a saved body put
  back at world load over a 40-tile shaft appears on the floor beside it": one load at y 330 for a floor at 328, all alive and unhurt);
  the respawn section alone on the same build: 21 / 0. parity2's two AGENTDROWN checks pass (the body is pinned in them).
- **Ordinary levies, CombatHarness travel** (`LEVY_HARNESS_SCENARIO=travel`, 15 levies, `LEVY_TRAVEL_FROM=20 TO=920 CMDFAR=20
  NOHOP=1`, port 9742), alternating builds, 0 exception lines: base (integration 795f52e) 15/15, 5726 / 5708 ticks, 105 routes found,
  84,146 / 84,768 nodes; this branch (8e5780b) 15/15, 5702 / 5720 ticks, 105 found, 84,058 / 84,370 nodes. Unchanged: every breath
  seam reads the agent profile (`_dvMax` is 0 unless `AgentNav`) or `AgentBodyOn`.
- **Movement course** (`AL_ONLY_MOVE=1`, 219 trials, one run each): on the final build 12a5436 (= 8e5780b's code, parity3 and levymove
  merged) **152 reached, 2 deaths, 0 drowned, 393 stuck spells, 0 exception lines**; on 7a2d4de (realgoto merged) 151, 2, 0, 392;
  climbhome's tip 151, 2, 400. The deaths are Rolling Cactus (`touch_damage:484`): real18-cavern and real-dig2 on the final build
  (real02-cavern and real-dig2 on 7a2d4de), the spots combatleash traced, where which trial meets the loosened cacti varies.
- **Move part `breath`** (opt-in, `AL_MOVE_ARGS="--move-part breath"`, 7a2d4de): 11 pass / 2 fail. Pass: no drowning in all seven
  trials; Diving Gear carries the body through the sealed 150-tile tunnel the bare body's plan refuses (the planner reads the gear);
  the idle body at the bottom of the pool comes up (2 surfacings, 3 breath_low events); the dig under the pool arrives (2 surfacings);
  the reflex alone (plan off) turns back and the breath_low event comes. Fail: "pocket" and "pocket_script" do not arrive through the
  tunnel with an air bell: the walk sticks on the tunnel floor 18 tiles in ("a way exists, but the body could not get past"), at the
  same place in the sealed tunnel with the guard and the plan both off (the control), so it is the walk under water, not breath
  (INFERRED from that; the cause is not traced). It stays opt-in until that is found.

## What still fails (INFERRED unless marked)

- Digs down flooded shafts reach the bench's time limit more often than with drowning off (above): the swims are a player's cost.
  A side trench to drain the shaft (the dig's own note) would be the player's answer; not built.
- The underwater walk stall in the `pocket` station (above).
- A Partial walk route may still go well into water (the dive limit keeps it within 60% of a breath) and stop there; the reflex then
  brings the body up (OBSERVED once in the sealed station: breath down to 70 of 200).
- Not handled: the Fish Bowl helmets (they drown the wearer in air; the guard only looks under water), Calamity's Abyss breath loss
  (the guard reads the live meter, so it reacts, but the planner's budget does not know the Abyss drains faster).

## Proposals for ordinary levies (not applied)

- With the `SoldiersCanDrown` setting on, ordinary levies drown too and have no reflex. The same guard could run for them behind that
  setting; Eve decides.

# dighold (from worktree-levy-stardust 72622eda): dig_hold over a cavern lip, and the rope that held nothing

The e2 death (46:09, HP 140/140, Levy 3.1.28 ea0a741d; `docs/agents/runs/2026-12-23-solo-ada-guide.md` on run-1223-solo): explore stopped at "the next
row down opens a drop of 50 tiles" and its own advice said "Hang rope as you dig (body_dig_hold down puts rope behind you)". Ada called
`body_dig_hold down`; it ended 0.6 s later with "mined 1 block ... hung 1 rope ... Stopped: an open drop of 14+ tiles is under you", and she fell 48
tiles. Everything below is agent-only and each change has a `LEVY_*=0` switch. Lab dir `/home/user/dighold-lab/`. OBSERVED = a lab record or the
run's own recorder; INFERRED = code reading or reasoning.

## What happened (OBSERVED unless marked)

The recorder (body samples every 30 ticks, the view record's tiles at tick 166027) puts the body at (3284.7, 903.7) with its 20 px box over columns
3284 and 3285: a one-block ledge at the left wall of a cavern 47 rows deep (floor at row 952-955), 3285 open from row 896 down. The case was rebuilt
with `realmoves/extra_cases.py` from that tick (bag, worn gear: Aglet, Shoe Spikes, Cloud in a Bottle, Rover Drive, 541 Rope) on e2's 100-minute
world, the view record's tiles put back (`realmoves/solo1223/dighold/`, `x2-dighold`; the case also removes the platforms Ada placed there later,
`rewind_platforms`, new). On the integration branch (72622eda, WALLCATCH and SPIKESLIDE in) the replay dies the same way: 3 Stone Blocks mined,
2 rope hung, a 47-row fall, dead, 1 of 1 (and 5 of 5 with this branch's switches all off, including the variants below).

Three things in the code, each confirmed in the lab trace (`dig_trace`, lab only):
1. **The drop check came after the swing.** `DigHoldAction.Tick` swings at the block Smart Cursor picks in the rows under the feet, then, on a later
   tick with nothing left in reach, `DeepDrop` stops it with "the way down is open". The body stood on 2 px of (3283,906) after the first two blocks
   went; the third swing took that block, the box had no floor in any column, and it fell. Nothing looked at the drop before a block went.
2. **The rope it hung held nothing.** `RopeTrail` puts a piece on the tile over the feet each row the body goes down, so a dug shaft can be climbed
   back. A body is held on a rope only by an action that holds it (climb_rope, rope_up, a route's rope run); a falling body passes its own rope.
   The dig_to refusal named it as the way down anyway.
3. **WALLCATCH skipped the slide for a falling body with rope in its centre column**, as if the rope held it (`SoldierNPC.AgentWallCatch`). Not
   reached in e2 (no wall within reach of the box), but the same rope trail sits in every shaft a dig_hold digs.

INFERRED, not the cause here: in e2's real game the body had no WALLCATCH (3.1.28); on the integration branch the replay still dies, so WALLCATCH
does not save this geometry. My first version of the new drop check let it through for the same reason: `PathSearch.SlideSafe` judged the drop
slideable from the box's edge column, beside which a four-row step stands at the foot of the cavern, 14 px off the box. The body does not press
against that; the fall check now asks SlideSafe about the body's centre column.

## What a player does (decompiled tML 2026.08 `Terraria.Player`, ilspycmd 9.1)

- **Mining the block under its own feet.** `PickTile` refuses only what `WorldGen.CanKillTile` refuses (something resting on the block). A player
  can mine the last floor over a 50-tile drop, and then falls: `Update` hurts by `(rows - 25 - extraFall) * 10` from `fallStart`.
- **A rope placed, then a fall past it.** A player is on a rope only in the `pulley` state. `FindPulley` runs each tick a player is not on one
  (not frozen, webbed, stoned, jumping, hooked, mounted), and grabs only with **up or down held** and rope in the centre column at the grip row
  `(position.Y - 8) / 16`; it then sets the player on the rope's centre (or 6 px to a side when the centre collides). On the rope `fallStart` follows
  the player every tick, so the fall counts from where it lets go. A player holding nothing falls past a rope. A hit's knock-back takes a player off
  a rope (`velocity.X != 0` ends `pulley`). So a rope behind a dig is a way back up, not a catch, unless the player holds up or down as it falls.
- **On a rope with no key held** the speed decays to 0 (`velocity.Y *= 0.7`) and there is no gravity: the player hangs. With down held: +0.2 a
  tick to 3, then +0.1, to the fall speed cap; off the rope's end the player lets go.
- **Lowering a rope.** With rope held and the cursor on a rope tile in reach, `PlaceThing_Tiles_CheckRopeUsability` moves the target to the first
  empty cell under the bottom of that rope, any depth (not under lava); the reach test is on the clicked tile. A plant, vine or web is not an
  empty cell for that; `PlaceThing_Tiles` places over `Main.tileCut` (not 484) and `BreakableWhenPlacing` tiles when they are the target.
- What a careful player does at a cavern lip with rope, then: from the ledge, a rope in the open column beside the block it stands on (rope stays
  on a block beside it), clicked down to the cavern floor, then down it with down held. Without rope it does not mine that block.

## What changed (agent-only, each with a `LEVY_*=0` switch)

- **DIGHOLDDROP** (`DigHoldAction.Tick`, `DigDrop.FallIfGone`, `AgentDigDrop.cs`): before each swing, the fall the body would take if that block
  were gone: none while a column of its box keeps a floor; otherwise the open rows to where the first column lands, judged by the player's rules
  (past the agent's safe fall, not into a settled pool as the route search plans it, not down a wall its spikes slide on, and lava always). Such a
  block is not mined. With rope the body goes down by ROPEDESCEND; without enough it stops, still on the ledge: "Stone Block at (3283,906) is the
  last floor under you, and under it is a drop of 50 tiles (a fall that far costs about 260 life ...); the dig stopped before mining it (no rope in
  the bag to climb down on) ...". This is the player's safe choice, not the player's rule (a player can mine it); it applies to dig_hold, which is
  a held input the agent cannot watch tick by tick.
- **ROPEDESCEND** (`RopeDescent`): at such a block, with rope for the whole drop plus three: a rope in the open column of the box beside the block
  (the body's centre column first; never the block's own), lowered from the ledge to the ground with the button held and the cursor on the rope
  (vanilla's own retarget puts each piece at the bottom; a vine, plant or web under the bottom is placed over directly), a piece or two over the
  rope's top up to the body's grip, then the climb down with the player's down-held speed, held on the rope's centre (moved off a wall as climb_rope
  does), the fall start reset every tick. It ends standing at the bottom: "the next block down was the last floor over a drop; hung 52 rope down the
  open column beside it (3284) and climbed down 50 tiles to (3284,954)". The body stays on the ledge until the rope is down, so a refusal or a
  short rope leaves it there. The dig's own time does not cut a descent short. The tool text now says dig_hold does this, that the rope it hangs
  behind it does not catch a fall, and dig_to's refusal points to it (with the switches off the old text stands).
- **ROPEIDLE** (`SoldierNPC.AgentRopeIdle.cs`): a descent cut short (the agent cancels it, or replaces it with a script, as Ada did with go_to when
  the Life Crystal came into view mid-fall) leaves the body hanging on the rope, as a player with no key held, until a new action moves it (a walk,
  a climb, a route's rope run) or the rope under its grip is gone. With it off the body lets go and falls from there.
- **MINEDROP** (`MineAction.Tick`, careful mines only): the mining a movement does on its way (a dig_to's steps, vein mining, a climb's overhead
  mining) never breaks the last floor under the body over a fall that hurts. `body_mine` is not careful and breaks what it is told to, as before.
- **WALLROPE** (`SoldierNPC.AgentWallCatch`): the slide is no longer skipped for a falling body whose centre column has rope; a body actually held
  on a rope has gravity off or a rope run under way, which the check already leaves alone.
- Lab: a real-move case may name a second call fired once the body is N rows down (`then`), and may ask the rewind to remove platforms placed later
  (`rewind_platforms`); a new craft check (3b) digs down at a one-block ledge over a 44-row pit, with 60 rope and with none.

## Numbers (OBSERVED, tML 08)

**The e2 case** (`realmoves/solo1223/dighold/dig_cases.jsonl`, e2's world; deaths of runs):

| case | integration 72622eda | this branch, switches off | this branch |
|---|---|---|---|
| x2-dighold (Ada's bag, 541 rope) | dead (1 of 1) | dead | **at the floor (3284,954) in 10.7 s, no fall, no damage** (3 of 3) |
| x2-dighold-norope | dead | dead | stops before the last block, on the ledge, unhurt |
| x2-dighold-short (20 rope) | dead | dead | stops ("needs about 53 pieces and the bag holds 19"), unhurt |
| x2-dighold-then (run_script go_to (3285,952) once 15 rows down, Ada's call) | - | dead | the go_to takes the rope on down and arrives, no fall |
| x2-dighold-cancel (cancel_action 15 rows down) | - | dead | hangs at row 920; with ROPEIDLE off alone: dead |

**The e1 case of the same bug** (h1-311538: e1 311538, `body_dig_hold down` at (3186,1012) mined into a 32-row cave full of cobwebs; in the run
the body fell to row 1044 among Wall Creepers and lived). On the integration build the replay falls the same 31 rows and takes no fall damage
(the webs break the fall). This branch's bench build stopped before the block ("Cobweb ... is in the way of the rope", then, with webs allowed,
"the rope would not hang lower": a web under the rope's bottom); the final build places the rope over the webs and climbs down 25 rows, no fall,
no damage, 9.7 s.

**The dig-down bench** (one run per build, then the flips re-run twice on both): integration 72622eda against this branch (the bench build
0f311b80's predecessor 2e97fa84; the two later changes act only once DIGHOLDDROP has fired), hostiles cleared, the d/e cases on each run's
100-minute world, regen327's dig_to cases on the regenerated AdaCmp (`realmoves/solo1223/bench/`):

| group | cases | reached base / branch | deaths base / branch | fall damage |
|---|---|---|---|---|
| regen327 dig_to | 123 | 84 / 82 | 8 / 9 | 0 / 0 |
| d dig_to down | 24 | 6 / 6 | 9 / 9 | 0 / 0 |
| d explore down | 14 | 11 / 10 | 2 / 3 | 0 / 0 |
| d dig_hold down (the runs' own calls) | 5 | - | 0 / 0 | 0 / 0 |
| e dig_to down | 7 | 3 / 3 | 2 / 2 | 0 / 0 |
| e explore down | 32 | 27 / 26 | 5 / 6 | 0 / 0 |
| e dig_hold down | 4 | - | 0 / 0 | 0 / 0 |
| all | 209 | 131 / 127 | 26 / 29 | 0 / 0 |

A switch of this pass acted on one bench case (h1-311538, above). The six flips (d1-056, d2-030, d3-035, e2-052, seg2-010, seg3-030) are all cases
no switch touched, re-run twice on each build: deaths 7 of 12 on both (d1-056 2/2 both, seg3-030 2/2 both, d2-030 base 1/2 branch 2/2, d3-035 base
2/2 branch 1/2), reached seg2-010 base 2/2, branch 1/2, e2-052 2/2 both. Every bench death is drowning (wet 1,600-2,300 ticks, no fall damage):
flooded shafts and the flooded pocket under d1's obsidian (realgoto's list), the same on both builds. Not this pass's.

## Gates

Run on the final build unless marked (tML 08, `/home/user/dighold-lab/gates/`):
- **Full agent lab** (`AL_TIMEOUT=6000 agentlink_lab.sh -b -t 08`, on c6 build ce26dc80): **673 pass / 2 fail**, 74 exception lines (the lab's own
  injected faults, as in every pass since movepass3). The two failures:
  - the new craft check 3b with rope. Its first scene left a one-wide gap between the ledge block and the pit wall. The 20 px body cannot pass that
    gap, and the descent answered "climbed down 0 tiles" while still standing on the ledge (safe, but the words were wrong). Fixed: a column whose
    way down is that narrow is not taken ("too narrow for the body"), and the scene is now a two-block ledge open on both sides, as at e2.
    `AL_ONLY_CRAFT=1 -b` on the final build: **26/0**, the check reached the bottom (45 rows, 50 rope, no fall hit, life kept), and the no-rope check
    stopped on the ledge.
  - parity2 AGENTMELEEHIT "with it on ... armor penetration adds about 2.5 a hit": the on/off means differed by 1.29 against the check's bar. This
    branch does not touch melee. `--p2-only meleehit` reruns: this branch failed 1 of 2 (the same numbers as the full lab's, 25.46/26.75; the other
    run gave 24.87/26.76 and passed), integration passed 1 of 1 (25.08/27.0). INFERRED: a sampling flake in that check, not this pass's.
- **Movement lab** (`AL_ONLY_MOVE=1`, 219 trials, one run each): integration 151 reached, 2 deaths, 0 falls; this branch (ba158334) **152**, 2 deaths,
  0 falls. Flips: real-explore0 reached on this branch only. One death moved, real02-cavern (integration) to real18-cavern (this branch). No switch of
  this pass acted on any trial.
- **CombatHarness travel, ordinary levies** (15 levies, 900 tiles, ShipWorld copy, two runs each): integration 15/15, 5683 and 5702 ticks; this branch
  15/15, 5726 and 5721 ticks; 105 of 105 routes found on every run. Every change sits behind an agent check (`AgentParity.IsAgent`, an agent body's
  own action or partial).

## Not done, and proposals (INFERRED)

- **A falling body does not grab a rope it passes.** A player holding up or down does (`FindPulley`), as WALLCATCH assumes a player holds toward a
  wall. Such a grab would make the rope a dig hangs behind it a real catch. It is not built: the hang would have to outlast the walk that a script
  starts next, and the walk's goal ends a hang today (ROPEIDLE releases on a new goal).
- **A hit's knock-back does not take the body off a rope**, here or in climb_rope, rope_up and route rope runs. A player's does
  (`velocity.X != 0` ends `pulley`). The descent is therefore safer than a player's. Matching it is a parity change for every rope hold at once.
- **body_mine of the block under the body** is unchanged (the agent asked for that block). dig_to already refused a drop opened by its next step
  down (OpenDrop); MINEDROP covers its other mining.
- **A diagonal dig down** (down_left, down_right) mines the stair column beside the body, not its floor, so the check rarely fires there. Walking
  onto a stair step over a drop is the walk's ledge rule, which this pass did not change.
- Ordinary levies: no change proposed (they take no fall damage by default).
