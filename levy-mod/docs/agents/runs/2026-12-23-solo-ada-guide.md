# Solo Pvt. Ada with Eve's common-sense GUIDE lines (e1-e3) vs without (d1-d3), AdaCmp, Opus

Operator: an Opus session on a machine of its own. OBSERVED means read from the run recorder (`run.jsonl`, `view.jsonl`), session streams, supervisor and server logs. INFERRED means reasoning or code reading.

**Status:** final. The runs ran 07:09-09:02 UTC on 12-23. All three reached 100 game minutes (360,197-360,580 kept ticks), each in one session, with no restart and no rollback.

## The short answer

Did the advice change how Ada plays? A little, and not mostly in the ways it asks for. n=3 against 3, so every difference below is an anecdote rather than a measured effect.
- **Night.** Night deaths fell from 7 to 4, but the advice's own tool was not the reason. The `shelter` script was called 4 times in e1-e3 against 10 in d1-d3, which already had it from the mod's tool list. Time on the surface at night did not change consistently (d 27 / 40 / 22%, e 21 / 5 / 58%). e2 spent the nights underground; e3 spent most of them on the surface and died twice to Demon Eyes there.
- **Spawn shafts.** Neither set dug one. d1-d3 had already stopped doing this, compared with the 12-20 squad's Ada. Surface digs within 30 tiles of spawn: d 1 / 0 / 4, at most 24 tiles deep; e 0 / 0 / 1, 4 deep. The advice had nothing left to fix here.
- **Ore.** e1 and e2 found their first ore sooner (10:03 and 8:16 against d's 9:52-17:53), but e3 took 31:30. Ore held at the peak was similar.
- **Gear.** e1 and e2 ended better: max HP 180 / 180 / 100 against 140 / 100 / 140, defence 9 / 11 / 8 against 4 / 3 / 10, and pickaxes Gold / Iron / Copper against Iron / Copper / Silver.
- **Movement.** Calls finished more often in e, by end events. go_to was done 46 / 77 (60%) against 25 / 58 (43%), explore 25 / 70 against 12 / 49, and go_near 19 / 24 against 3 / 5. e also used dig_to far less (9 against 38 calls).
- **Deaths.** The total was about the same: 10 against 11. **One lethal fall at full HP again**, in e2 at 46:09. Explore had warned of a 50-tile drop and stopped. Ada then dug down with `body_dig_hold` herself, the block under her went, and she fell 48 tiles while reaching for a Life Crystal. A go_to call said "arrived" in mid-fall (see Deaths).

INFERRED: the GUIDE lines had small, mixed effects. The movement gains are as likely to come from the confound below as from the advice. **The confound:** d1-d3 were each split into three sessions by two container restarts (rollbacks of up to 1.6 game min, notes carried over, a continuation prompt each time). e1-e3 ran as one session each. A longer unbroken context, and no lost minutes, may change how Ada plans. This design cannot separate that from the GUIDE.


## Setup (d1-d3's recipe; the one intended change is the agent's instructions)
- **Recipe:** exactly d1-d3's, from `2026-12-22-solo-ada-3128rc.md`:
  - the same pristine AdaCmp files (wld `e0c611822e7a…`, twld `745ed004c418…`, checked);
  - the 3.1.19 kit (`spawn_agent` with `start_kit: false`, then the Copper Pickaxe and Copper Axe gives before the first call). All three first `status` calls read "Bag 2/59, no coins: Copper Pickaxe, Copper Axe";
  - the same server env (`PAUSE_ON='*'`, `PAUSE_TIMEOUT=120`, `REPORT_MIN=2`, `MAP_MIN=2`, `PAUSE_UNATTENDED=1`, `CHECKIN_MIN=0`, `RECORD=1`);
  - the `cfull.sh` harness (`SUPERVISE=1 HEADLESS=1 WIKI=1 WALL_S=9000 MAX_RELAUNCH=8 MODEL=claude-opus-5-5`, stop at 360,000 kept ticks, a console save every 5 minutes, restart-resume);
  - three runs in parallel, on ports 9680-9685.
- **Build:** shipped 3.1.28 code **ea0a741d**, built with `build_mod.sh -t 10` into a private tML 2026.10 copy (0 errors). d1-d3 ran e0eac59. The only game-code difference between the two is a `readonly` removed from a lab switch (`SoldierNPC.Agent.cs`, `AgentLedgeOn`), so play is the same; the other changes are lab-only.
- **The one change, the GUIDE.** `run_agent.sh` is `origin/run-1220-solo`'s, what d1-d3 used, plus only commit 6be70f0e's GUIDE change. The GUIDE line is checked byte-identical to 6be70f0e's. These three sentences are inserted after "Underground play is the same by day and night." (exact text):
  > At night on the surface, hide in a small covered pit, 2 wide and a few deep with the top blocked (run_script shelter does it). Ore is found in caves and deeper layers, not by digging under spawn. Do not dig shafts where people spawn.

  The rest of the prompt and the MCP bridge are the same as d1-d3. OBSERVED: the sentences appear in all three live `claude` command lines. The file is `2026-12-23-solo-ada-guide/scripts/run_agent.sh`.
- **First spawn:** e1 at (3194.5, 405.7), e2 at (3200.8, 404.7), e3 at (3204.5, 404.7). d1-d3 all spawned at (3200.8, 404.7). The build's spawn spread places a first spawn within 10 tiles of the spawn point. This is a small difference in the start, not an intended change.

## Operator acts (all of them)
- 07:08:40-07:10:15 UTC: started e1-e3. For each: spawn_agent (`start_kit` false) and the two kit gives before the agent started.
- Console saves every 5 minutes (`saves.log` per segment).
- The stop at 360,000 kept ticks: e3 at 08:57:59, e2 at 08:58:02 and e1 at 09:02:09 UTC.
- No restart, no rollback and no other operator act during play.
- Analysis only, after the runs: the same tools as d1-d3, run on both sides.
  - `analyze.py`, `merge_segments.py` (one segment each here), and rc328's `realmoves_extract.py` and `overlap_measure.py`.
  - realgoto's `realmoves_truth.py` for the outcomes from end events.
  - `guide_measures.py` (new) for night deaths, shelter use, digs near spawn and ore.

## Side by side (OBSERVED; d1-d3 numbers recomputed with the same tools)
| | d1 | d2 | d3 | e1 | e2 | e3 |
|---|---|---|---|---|---|---|
| Sessions (restarts) | 3 (2) | 3 (2) | 3 (2) | 1 (0) | 1 (0) | 1 (0) |
| Deaths (at night) | 2 (2) | 6 (3) | 3 (2)* | 3 (2) | 1 (0) | 6 (2) |
| Lethal falls at full HP | 0 | 0 | 1 (47 tiles, knock-back) | 0 | 1 (48 tiles, own dig) | 0 |
| Time alive at night on the surface (y < 450) | 27% | 40% | 22% | 21% | 5% | 58% |
| `shelter` calls (at night) | 3 (3) | 7 (4) | 0 | 1 (1) | 0 | 3 (2) |
| Surface digs within 30 tiles of spawn (deepest) | 1 (0) | 0 | 4 (24 tiles) | 0 | 0 | 1 (4 tiles) |
| First ore | 0:17:53 tin | 0:13:39 tin | 0:09:52 iron | 0:10:03 iron | 0:08:16 tin | 0:31:30 iron |
| Most ore held (Tin / Iron / Silver / Gold) | 40 / 38 / 32 / 59 | 30 / 38 / 16 / 8 | 48 / 37 / 12 / 31 | 33 / 66 / 35 / 27 | 49 / 44 / 67 / 25 | 14 / 15 / 1 / 0 |
| Deepest y (spawn 404) | 1210 | 860 | 1056 | 1053 | 1090 | 669 |
| Max HP / defence at the end | 140 / 4 | 100 / 3 | 140 / 10 | 180 / 9 | 180 / 11 | 100 / 8 |
| Best pickaxe | Iron | Copper | Silver | Gold | Iron | Copper |
| Weapon at the end | Spear | Iron Bow | Gold Broadsword | Gold Broadsword | Gold Bow | Iron Broadsword |
| Tool calls / error rate | 643 / 5.3% | 489 / 3.7% | 584 / 2.1% | 529 / 2.6% | 581 / 3.8% | 528 / 5.3% |
| Stuck spells / time | 21 / 492 s | 13 / 318 s | 13 / 294 s | 21 / 369 s | 14 / 420 s | 8 / 260 s |
| Cache-read tokens / cost (INFERRED**) | 45.4M / ~$14 | 29.7M / ~$9 | 47.6M / ~$15 | 47.3M / ~$15 | 60.4M / ~$19 | 45.7M / ~$14 |

\* Not counting d3's restart-artifact "death".
\*\* The tick stop cuts each session before its result event, so cost is estimated at $0.31 per million cache-read tokens.
Valid house: not compared, for the same reason as in the d1-d3 doc. e1 and e2 ran `housing_query` at 0:34-0:48.

### Per-call outcomes from the end events (OBSERVED, realgoto's `realmoves_truth.py`)
| Call | d1-d3 done / calls | d1-d3 other ends | e1-e3 done / calls | e1-e3 other ends |
|---|---|---|---|---|
| go_to (hand + script) | 25 / 58 (43%) | failed 8, stuck 8, cancelled 8, replaced 3, died 3 (+1 after), refused 2 | **46 / 77 (60%)** | failed 9, stuck 8, cancelled 6, refused (busy) 4, died 3 (+1 after) |
| dig_to | 11 / 38 | failed 18, cancelled 4, replaced 3, refused 2 | 6 / 9 | failed 1, replaced 1, refused (busy) 1 |
| explore | 12 / 49 | cancelled 30, stuck 5, died 1 (+1 after) | 25 / 70 | cancelled 32, stuck 12 (+1 died after) |
| go_near | 3 / 5 | cancelled 1, failed 1 | 19 / 24 | failed 3, died 1, not run 1 |

### Who held the body (OBSERVED, `overlap_measure.py`)
| | d1-d3 | e1-e3 |
|---|---|---|
| Time in body actions | 13,854 s | 12,825 s |
| Engage during actions | 174 s | 117 s |
| Stuck during actions | 1,262 s | 1,096 s |
| Scripts between actions | 2,087 s | 2,982 s |
| Suspended "fighting" | 1,403 s | 1,645 s |

### Deaths (OBSERVED)
- **e1:**
  - 0:02:42 Crimera on the Crimson edge (3028,400);
  - 0:39:25 Jungle Bat (3640,409);
  - 0:42:08 Zombie (3655,378), night.
- **e2:** 0:46:09, **a fall of 48 tiles at HP 140/140** at (3283,951). In order:
  1. `explore` stopped: "dig toward (3292,911) refused: dig stopped: the next row down opens a drop of 50 tiles under you at (3284,954)".
  2. Ada called `body_dig_hold down` herself. It ended after 0.6 s: "mined 1 block (Dirt Block 1) ... hung 1 rope ... Stopped: an open...".
  3. The body fell anyway: y 904 at 166080, 928 at 166110 (in Engage), 947 at 166140.
  4. Mid-fall, a Life Crystal was seen 19 tiles below. Ada sent `go_to (3285,952)`, and the script reported "arrived ... 4 tiles from" at 166143.
  5. The death came at 166149. Her line: "Ugh, walked right off a 48-tile drop chasing a life crystal. Splat."

  INFERRED: `dig_hold`'s drop check stops the dig only after the block over the void is already mined, and the rope it hung did not hold the body. The false "arrived" in mid-fall is the case realgoto's ARRIVEGROUND fixes; this build does not have it.
- **e3:**
  - 0:12:05 Zombie (3760,404);
  - 0:22:37 Jungle Bat (3761,439);
  - 0:34:06 Giant Worm (3193,636);
  - 0:53:19 Jungle Bat (3596,…);
  - 1:07:35 Demon Eye (3171,…), night;
  - 1:09:30 Demon Eye (3182,…), night.

### Did she take the advice? (OBSERVED from notes and calls)
- **Shelter.** Her notes rarely name it: the word "shelter" appears 0 / 0 / 0 times in e's notes, against 1 / 1 / 0 in d's. She ran the `shelter` script 4 times in e and 10 in d.
- **Spawn.** Neither set dug shafts at spawn.
- **Ore.** No run dug under spawn for ore.
- INFERRED: the d prompt already led her not to dig at spawn, probably through the respawn and dig warnings the mod now gives and through her own notes. So two of the three sentences had nothing left to change. The night sentence did not raise shelter use.

## OBSERVED vs INFERRED, and n
- **OBSERVED:** every number in the tables, the death texts, and the e2 fall sequence.
- **INFERRED:**
  - any causal link from the GUIDE to the differences. The session-split confound and n=3 make this weak.
  - the e2 cause (`dig_hold` mining the floor before its stop);
  - the cost.
