# Real-move benchmark

Can agent bodies get around on real terrain? The movement course (`AL_ONLY_MOVE=1`, MOVEMENT_AUDIT.md) tests one feature per
sealed cell. This benchmark replays the movement calls agents actually made in real runs, on the worlds those runs played in,
with the bag each agent carried at that moment. It measures; it changes no movement code.

## What is in it

- **Source runs** (read-only, `/home/user/long`): `seg1`, `seg2`, `seg3` (Pvt. Ada, Opus, solo, three 100-minute segments
  of one long run in world AdaCmp, Levy 3.1.20) and `squad` (Ada plus four Haiku agents, Levy 3.1.22). Each has
  `out/run-*/run.jsonl` (decisions, body samples every 30 ticks, events), `out/run-*/view.jsonl` (the bag and worn gear
  over time, the tiles around each body every 60 ticks) and `world/AdaCmp.wld` (+`.twld`), the world saved at the end.
- **Extractor** `tools/agents/realmoves_extract.py`: every movement call (`body_go_to`, `body_go_near`, `body_dig_to`,
  `body_build_up`, `body_bridge_to`, `body_walk`, `body_hold`, `body_jump`, the `go_to`, `return_home`, `climb_out`,
  `explore`, `mine_until` and `gather` scripts, and the movement steps of `queue`) with its start (the last body sample
  before the call), goal, kit (bag and worn gear from the view record), and the real outcome read off the samples and
  events. Writes:
  - `realmoves/calls.jsonl.gz`: all 660 calls before folding.
  - `realmoves/cases.jsonl`: 447 replayable cases. Near-identical repeats (same run and call kind, start and goal both
    within 3 tiles) are folded into one case with a `count` and the list of their real outcomes. Not replayed: nudges
    (`walk`, `hold`, `jump`: sub-tile pushes whose effect depends on the exact pose), `gather`, and calls refused because
    the body was busy.
  - `realmoves/terrain.jsonl.gz`: per case, the tiles around start and goal as the view record knew them at the moment
    of the call.
- **Lab** `Levy/Common/Agents/Link/AgentRealMoveLab.cs` (registered in `AgentLinkLab.OnWorldLoad`, lab only) and the
  `--only-realmove` section of `agentlink_test.py`. Per case:
  1. snapshot the tiles of a box around start and goal (restored after the trial, drops in the box cleared);
  2. **rewind**: every cell whose class (open, liquid, solid, platform, rope) differs between the view record at the call
     and the world now is put back (`lab_rm_rewind`); solids get the material the record names (else dirt above the rock
     layer, stone below); furniture, doors and chests are never touched;
  3. probe the start: if the body does not fit there, move it to the nearest standable cell within 4 tiles
     (`start_moved`), else skip the case (`skipped`);
  4. oracle label (`lab_rm_label`, below);
  5. teleport the lab body (`m1`) to the start, give the bag of that moment (modded items are swapped for a vanilla item of
     the same use, e.g. Wulfrum Platform -> Wood Platform) and wear its accessories, wings, boots and hook;
  6. run the same call with the same arguments and track it with the movement lab's tracker (`lab_move_track`): reached,
     wall time, path length, falls and fall damage, stuck spells (busy and within a tile for 2 s or more) and their
     reasons, deaths, the end text.
- **Hostiles**: pure movement only. Hostiles are cleared at the start and every ~3 s, day is set, life is full,
  `pauseOn` is none. The as-is variant (hostiles left alone) was not run.
- **Time limits** per trial: go_to / go_near / bridge_to 20 s + 0.6 s per tile (max 60), dig_to 25 s + 1.5 s per tile
  (max 90), build_up 30 s, the go_to script 30 s + 1 s per tile (max 90), return_home 75 s, climb_out 60 s, explore and
  mine_until 45 s.

### Success
- body moves: the feet end within 2 tiles of the goal (go_near: its reach + 1), no death; build_up: the body rose at
  least `tiles - 1` rows.
- the go_to script: within 4 tiles; climb_out: the feet reached the asked row (or, with none, it ended done before its
  time ran out); return_home: ended done before its time ran out.
- explore and mine_until: they run to their time limit; success is ending done (not stuck, not dead). Their stuck
  spells are the interesting number.
- the real-run outcome of each case uses the same rules on the run's own samples; body actions in those builds
  announced no end, so their real end text is not recorded (`message` null), except refusals at the call and script
  events.

### The oracle label (`lab_rm_label`)
Breadth-first search over feet cells (the movement lab's oracle, with the body two columns wide):
- **foot**: a player walks, jumps (the body's jump height), falls 24 rows dry (any depth into water), swims, climbs a
  hanging rope, crosses a 5-wide gap;
- **build**: not on foot, but with the kit's blocks, platforms or rope (6 or more): a pillar or ladder up to 30 rows, any
  drop on a rope (10+ rope), a bridge of up to 12;
- **dig**: neither, but a straight two-wide tunnel from start to goal is open or minable with the kit's pickaxe (pick
  power from the item; no lava on the line);
- **none**: none of these with that kit.
It is an approximation: build and dig ignore how much material the route really needs, and dig ignores sand falling.

## How to run

```
# the cases (once; reads /home/user/long)
python3 tools/agents/realmoves_extract.py
# this checkout's build, every run's world in turn (always builds first)
AL_LAB=/home/user/realmoves-lab AL_TML_PORT=9600 AL_PORT=9601 bash tools/agents/realmoves/run_bench.sh head
# an older build: export it with this lab laid over it, then run that tree
bash tools/agents/realmoves/export_build.sh 9a66d03 /home/user/realmoves-lab/base
bash tools/agents/realmoves/run_bench.sh base /home/user/realmoves-lab/base/levy-mod
# the report (A vs B)
python3 tools/agents/realmoves_report.py /home/user/realmoves-lab/results/base /home/user/realmoves-lab/results/head
```
One world: `AL_ONLY_REALMOVE=1 AL_WORLD=<copy of the run's AdaCmp.wld, its .twld beside it> AL_MOVE_ARGS="--rm-run seg1"
agentlink_lab.sh -b -t 08`; `--rm-only id,id`, `--rm-cap call=n,...` (evenly spaced picks), `--rm-max n`,
`--rm-no-rewind`. Results: `run08/realmove_results.jsonl`, one JSON line per trial (the movement lab's fields plus
`orig`, `oracle`, `rewind`, `start_probe`, `goal_probe`, `kit_given`).
The sample run_bench.sh takes per run: every case except explore (3/3/3/5), mine_until (2/2/-/3), return_home (3/3/3/4)
and squad's dig_to (50 of 81), picked evenly in call order.

## Results: 3.1.25 vs 3.1.26 (pure movement, one run each, 2026-12-09)

Builds: **base** = 9a66d03 (Levy 3.1.25 plus the movement lab; no game code differs from the `levy-3.1.25` tag), exported
with this lab laid over it; **head** = be125a6 (Levy 3.1.26) plus this lab. Same 361 cases (of 447; the sample above),
same worlds, same rewind, tML 2026.08 without Calamity. Data: `docs/agents/realmoves/{base,head}.jsonl.gz`;
`python3 tools/agents/realmoves_report.py docs/agents/realmoves/base.jsonl.gz docs/agents/realmoves/head.jsonl.gz`
prints every table below, the end classes and the flip lists.

"Reached" counts cases; "calls" weights each case by the real calls it folds (418 real calls in the 361 cases).
"Real run" is the same case's outcome in the run, by the same rules, read off the run's samples.

| | cases | real run | base 3.1.25 | head 3.1.26 |
|---|---|---|---|---|
| **all** | 361 | 70 | **102** (calls 118/418) | **107** (calls 125/418) |
| dig_to | 123 | 29 | 20 | 25 |
| go_to | 108 | 10 | 33 | 35 |
| build_up | 28 | 11 | 9 | 9 |
| go_to script | 25 | 2 | 9 | 10 |
| go_near | 23 | 6 | 9 | 6 |
| bridge_to | 15 | 4 | 4 | 4 |
| explore (ends done, not stuck or dead) | 14 | 2 | 10 | 9 |
| return_home | 13 | 2 | 1 | 0 |
| mine_until (ends done, not stuck) | 7 | 1 | 4 | 6 |
| climb_out | 5 | 3 | 3 | 3 |

| oracle label | cases | real run | base | head |
|---|---|---|---|---|
| foot (a player walks it) | 149 | 32 | 57 | 63 |
| build (blocks, platforms, rope) | 32 | 2 | 2 | 2 |
| dig (a straight tunnel with the pickaxe) | 138 | 29 | 28 | 26 |
| no goal (explore, mine_until, return_home, the go_to script home) | 41 | 7 | 15 | 16 |

The oracle never answered "none": every goal was reachable on foot, by building, or by a straight dig with the kit of
that moment. So no failure here is an impossible ask in the oracle's terms; 86 of the 149 on-foot cases still fail on
3.1.26.

Other totals (base -> head): stuck spells 654 -> 749; timeouts (still busy at the limit) 54 -> 16; deaths 0 -> 1; falls
0 -> 1 (49 damage); trial time 7429 s -> 6300 s. Failures end fast on both: 143 of 258 (base) and 123 of 253 (head)
failures end within 10 s with a refusal or a "stuck" answer. Median successful trial 8.6 s -> 6.6 s.

End classes (base -> head): ok 102 -> 107; "no path" 78 -> 34; "stuck at (x,y) ... a way exists, but the body could not
get past this spot" 0 -> 40; dig "cannot get onto the next step" 0 -> 37; dig "gave up after 401 steps" 45 -> 31; still
busy at the limit 53 -> 16; dig stopped at water 10 -> 0 (3.1.26 digs in water); blocked by a tile (furniture, a block in
a bridge's way) 13 -> 15; script "no progress for 40 s" 10 -> 12; return_home or the go_to script at its time limit
17 -> 16.

**Flips** (OBSERVED, and re-run once on both builds: `docs/agents/realmoves/{base2,head2}.jsonl.gz`): 20 cases fail on
base and reach on head; 15 reach on base and fail on head. 33 of the 35 repeat exactly on the re-run (seg1-074 reached
on one of two head runs, seg2-010 on one of two base runs). 3.1.26 is not a uniform gain on real ground: it gains 20 and
loses about 14.
- gained: digs that finish (seg2-046 through water, seg2-053, squad-123 and squad-214 into water, squad-157/189/195/199),
  go_to from the pond shaft at (3200,465) (seg1-009, seg1-010), out of Ada's house to the west (seg1-017), to her door
  (squad-197), seg3-011; the go_to script over long trips (squad-031 home, squad-186 110 rows down); explore and
  mine_until that no longer stall in the first 40 s (seg1-001, seg1-008, seg1-049, seg2-000).
- lost: squad-029 and squad-030 (go_to 125 tiles east along the surface from (3224,401): base arrives in 12 s, head
  answers "stuck at (3223,402) ... a way exists, but the body could not get past this spot" after 8 s, both runs);
  seg1-018 and squad-058 (go_to / go_near from beside Ada's door: stuck at (3195,405) / (3197,400)); seg1-073 and
  seg3-030 (short digs down: "cannot get onto the next step"); seg2-020 (a level dig, still busy at its limit);
  seg2-026 and seg2-027 (go_near a flooded floor: base stops at the nearest dry tile, head refuses "no way on foot
  reaches (3308,647); the nearest the body can walk to is (3308,646), 1 tiles from it"); seg2-042 (explore from
  (2945,402) walks into the 40-deep shaft at x 3103-3105 and dies after 17.5 s, both runs, no lava or water; base stops
  at its edge); seg2-039 and squad-158 (return_home and the go_to script, which arrive on base, run out of time on head);
  seg1-059 and seg2-021 (explore stalls 40 s on head).

### The 15 worst real cases (3.1.26)

Ranked by: not reached, and the oracle says the kit gets there (on foot ranks highest), weighted by how many real
calls the case folds. OBSERVED = the replay's own end text, tracker and stuck reasons.

1. `squad-100` go_to (3219,411) -> (3193,404), x4 (a2), foot. OBSERVED: stands at the bottom of the pit east of Ada's
   house for 8 s, "stuck at (3218,411) ... a gap ahead with no floor in reach"; base: "no path".
2. `squad-062` go_to (3185,408) -> (3194,404), x4 (a2, a5), foot. OBSERVED: refused at once, "the planned route ... is
   181 tiles long for a goal 10 tiles away (cap 69)": the way in is round the house to the east door; base: "no path".
3. `squad-084` go_to (3225,405) -> (3193,404), x3, foot. OBSERVED: drops into the same pit, then "stuck at (3224,410) ...
   the next step is higher than its jump".
4. `squad-005` go_near (3220,408) -> (3190,404), x3 (a2, a3, a5), foot. OBSERVED: as squad-100, "a gap ahead with no
   floor in reach", 0 tiles walked.
5. `squad-026` go_to (3221,408) -> (3222,404), x2, foot. OBSERVED: "stuck at (3221,407)", 4 rows up out of the same pit.
6. `seg1-056` build_up 2 at (3349,539), x2 (real: done in 6 s both times). OBSERVED: still busy at 30 s on both builds,
   ends at its start row; stuck reason no-goal.
7. `squad-092` go_near (3317,618) -> (3291,631), x2, foot. OBSERVED: walks 64 tiles, then "stuck at (3296,633) ... the
   next step is higher than its jump".
8. `seg2-006` dig_to (3193,548) -> (3210,550), x2, foot. OBSERVED: "dig stuck at (3196,550): the body cannot get onto
   the next step (3198,550)" after 14 s; base: still busy at its limit.
9. `seg1-004` dig_to (3206,469) -> (3202,465), x3 (Ada stopped it three times in the run), build. OBSERVED: "dig stuck
   at (3206,469): cannot get onto the next step (3204,469)", 4 steps; base: still busy at its limit.
10. `squad-007` dig_to (3389,448) -> (3391,480), x2, foot. OBSERVED: "dig stuck at (3391,451) ... next step (3391,452)"
    after 6 steps; base: "gave up after 401 steps".
11. `seg1-063` go_to (3334,525) -> (3315,502), x2, foot. OBSERVED: "stuck at (3321,527) ... the next step is higher than
    its jump"; base: "the goal is 22 tiles up and the body jumps 6".
12. `seg1-066` dig_to (3314,507) -> (3312,502), x2, foot. OBSERVED: "gave up after 401 steps; still 2 across and 5
    up/down" in 9 s on both builds, 0 tiles moved.
13. `squad-074` go_to (3308,650) -> (3324,645), x2, foot. OBSERVED: "stuck at (3309,649)" after one tile; base: "no
    path: a wall of Dirt Block ... is 3 tiles high and the body jumps 6".
14. `squad-210` go_near (3186,408) -> (3191,410), x2, foot. OBSERVED: "stuck at (3186,408) ... a low overhang ahead",
    0 tiles walked (under Ada's house floor).
15. `squad-017` go_to (3221,408) -> (3221,412), x3, dig. OBSERVED: "no way on foot reaches (3221,410); the nearest ...
    (3221,409), 1 tiles from it": the goal is inside the floor (the agent asked go_to for a dig).

Six of the fifteen (1-5, 14) plus squad-062 are at Ada's house and the pit beside it (x 3185-3226, y 403-412): the
doorway and shaft Ada and the squad kept failing at. INFERRED: the way into the house is round the roof to the east
door (long against the straight distance), and the pit's exits are single steps of 4-7 rows; both builds fail these,
3.1.26 with a different answer.

## Caveats

- **Terrain drift**: the worlds are the end-of-segment saves. The rewind put back 30,175 cells in 353 of 361 cases
  (median 51 per case; 15,500 solids, 8,650 liquid cells, 5,216 opened cells); 219 cases had edits within 3 tiles of
  the start and 164 near the goal. The record knows a cell's class and its map name, not its slope, half block or exact
  type: rewound solids are flat, of the named block (else dirt / stone), and rewound liquid settles during the trial.
  Cells no view crop had seen before the call stay as the end world has them.
- **Starts**: 93 of 361 starts did not hold the body (the sample's centre column over an edge, mid-jump, or drift): 62
  moved one column, 31 one to three tiles to the nearest standable cell (`start_moved`); one case skipped (start in
  blocks). **Goals**: 138 of 320 goals are cells the body does not fit in (71 of them dig_to, where that is the point;
  the rest mostly the body's centre tile given as the goal, or a block to mine); reached allows 2 tiles.
- **Kit**: exact from the view record (bag and worn gear at the call). Modded items absent on tML 08 were swapped
  (Wulfrum Platform -> Wood Platform, 7 trials). Armor, the weapon, buffs and mana are not set; life is full.
- **Game version**: the runs used Levy 3.1.20 (segments) and 3.1.22 (squad) on tML 2026.10 with Calamity; the lab runs
  tML 2026.08 without Calamity (Calamity tiles load as unloaded tiles, which keep their solidity). Arguments are
  replayed as given.
- **Real outcome**: body actions in 3.1.20 / 3.1.22 announced no end, so the real end text of a body move is not
  recorded; the outcome is read from the 30-tick samples (ended at the goal, ended short, cancelled or replaced by the
  agent's next call, died). Real runs had hostiles, night and impatient agents: 66 cases failed in the run and reach on
  3.1.26; 29 reached in the run and fail on 3.1.26.
- **One run per build**, apart from the 35 flips re-run once (33 repeat).
- **Oracle**: an approximation (see above). Build and dig ignore how much material a route needs; dig ignores falling
  sand and treats any straight line of minable tiles as reachable, so "dig" is generous. The tracker counts no fall on
  a fall that kills (seg2-042).
- **Not run**: hostiles as-is; the cmp runs (`/home/user/cmp`: no view record, so no kit or rewind, and their end
  worlds are gone); nudges (walk, hold, jump) and gather; the 86 cases outside the sample.

## The rest of the lab

The full agentlink lab on this branch (3.1.26 plus this lab, `agentlink_lab.sh -b -t 08`, AL_TIMEOUT=6000, 2026-12-09):
**514 pass / 0 fail**, 74 exception lines (the lab's own thrown recipe hooks and refused arguments, as before). The real-move
lab adds commands only; nothing outside `--only-realmove` calls them. Three `run_agent.sh` supervisor loops outlived the
run again (MOVEMENT_AUDIT.md, process notes) and were stopped by PID.
