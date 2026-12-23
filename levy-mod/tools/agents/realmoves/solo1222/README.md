# solo1222: the d1-d3 runs' movement calls (Levy rc328, 12-22 solo Ada)

- `cases.jsonl`, `calls.jsonl.gz`, `terrain.jsonl.gz`: `realmoves_extract.py --root <merged d1-d3 runs> --runs d1,d2,d3` (150 cases, 179 calls).
  `go_cases.jsonl`: the 53 go_to cases (body and script). Worlds: each run's world at 100 game minutes (`AL_WORLD=<dK>/world/AdaCmp.wld`).
- `knock/`: the d3 1:32:10 shaft. `shaft_cases.jsonl` (+ terrain) the trip without a hostile; `extra_cases.jsonl` the same with a Zombie spawned
  6 rows over the body the first moment it is over a 30-row drop under any column of its box (`hostile_on_air` with `any_col`). `knockns/`: those
  with the Shoe Spikes taken off.
- `fight/`: the d3 3:08 queue step with the run's piranhas, jellyfish, bat and shelly spawned (did not reproduce the fight cancels in the lab).
- Run: `AL_ONLY_REALMOVE=1 AL_WORLD=... AL_MOVE_ARGS="--rm-run d3 --rm-cases <file> --rm-terrain <file>" agentlink_lab.sh -t 08`. MOVEMENT_AUDIT.md, realgoto.
