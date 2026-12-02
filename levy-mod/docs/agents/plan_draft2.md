# Claude agents in Calamity: run to the Wall of Flesh (draft 2)

Draft 1 → an adversarial review (Haiku) → a code audit of what Levy can already do → this.
Discussion only. Nothing here is being built.

## What changed from draft 1, and why
- **Architecture flipped from "agents are players" to "agents are levies".**
  - The code audit found no path where Levy's brain drives a Player body. The stand-in player in the tests is only a target proxy with no inventory.
  - Levy already does most player-only jobs centrally, through the Armory: crafting from nearby chests and stations, buying from shopkeepers, selling, hauling loot home, potions from the Armory, and following through pylons and mirrors.
  - So the levy route reuses far more. The missing pieces are the body jobs: mining, building, chests and carried items.
- **Route is now gates, not a clock.** Minute targets were fiction. Each phase ends when its checklist is met.
- **Route splits by world evil** (Corruption: Eater of Worlds, Shadow Scales; Crimson: Brain of Cthulhu, Tissue Samples). Hellforge, the way down and keeping the Guide alive are now explicit steps.
- **Job board has claims and leases.** It lives in a durable store, not in the quartermaster's head.

Review points I rejected:
- "Master Death is not a real mode" is wrong: it means Master difficulty with Calamity's Death mode on.
- "Hive Mind/Perforators may be the Crimson route" is wrong: they are optional Calamity bosses. The evil-world gate is still Eater of Worlds or Brain of Cthulhu.

## 1. Setup
- One headless world, Revengeance first. A stand-in commander player stays at base and owns the barracks, Armory and treasury. The 10 agents are named levies under that commander.
- Boss health: one real player, so bosses are not multiplied by 10. Levy's own "+2% per soldier" setting is a variable we choose on purpose.
- Wages and mutiny on: paying the army becomes part of the economy they must run. Turn off only if it swamps everything.
- Agents may recruit plain levies. Houses bring townspeople, townspeople bring manpower, manpower brings more soldiers. This is the economy loop I most want to see whether they discover.

## 2. Route as gates
**Gate A, settled.**
- Shelter, Guide and Nurse housed (real rooms, no prisons).
- Every agent at 200+ HP.
- Hook and boots for at least half the team.

**Gate B, ores and mobility.**
- Gold- or platinum-tier gear.
- 300+ HP.
- A dash or double jump for every Wall fighter.
- The Eye of Cthulhu is fought when it comes, or summoned once Gate B is half done. Its dash shield (Expert) is the reason.

**Gate C, the evil boss.** Required: its drops make the 65-power pickaxe, and nothing hellstone-tier exists without it. Branch on the world's evil.

**Gate D, Skeletron (optional, judged on the day).**
- Worth it if the dungeon is close and the Wall team lacks knockback immunity or a Handgun.
- Skipped otherwise.

**Gate E, Underworld base.**
- A shaft down.
- Obsidian Skin potions or a Lava Charm.
- A Hellforge.
- Hellstone mined into a class weapon per agent.

**Gate F, the bridge.**
- A long flat bridge with campfires and heart lanterns.
- Potions brewed (Regeneration, Ironskin, Swiftness, Endurance, class damage).
- Guide alive.
- A Voodoo Demon killed.

**Wall attempt only when the gate checklist passes.** After a wipe: respawn, check what killed them, fix one thing, retry.

Skipped unless they fall in the team's lap: King Slime, Desert Scourge, Crabulon, Hive Mind/Perforators, Queen Bee, Deerclops, The Slime God.

## 3. Team
- **No fixed builders.** A job board with dependencies:
  - "bridge segment 3" needs segments 1-2 and enough planks.
  - Jobs have claims and leases, so a dead or stalled agent releases its job.
  - "Done" is checked against world state, not taken on the agent's word.
- **A quartermaster keeps the board,** but the board lives in a file and a game-side store, so a crashed or compacted session loses nothing.
- **Pairs below the surface.** If one partner dies, the other retreats to a safe point and waits or comes home. They do not push on alone.
- **Idle rule:** an agent with no fitting job mines, lights tunnels, or guards base at night. It never sits waiting.
- **Class mix is not dictated.** We record what they pick and why. A dictated mix wouldn't tell us much.
- **Team chat has a simple protocol:** short status lines, plus @name for asks. Anything longer goes on the board.

## 4. What Levy has vs what it needs (from the code audit)
| Ability | Now | Needed | Rough size |
|---|---|---|---|
| Combat, dodging, aiming, hooks, wings, platforms, doors, long travel, follow through pylons | Exists | — | — |
| Crafting, buying, selling, hauling, potions, from the Armory | Exists, centrally | Agents queue crafts and buys through it | Small |
| Mining with a pickaxe | Missing. Soldiers refuse tools on purpose (WorldAlter) | Agent-mode permit, a dig target planner, pick power and speed through the dummy, digging out when stuck | Medium-large |
| Placing blocks, platforms, walls, furniture; building a room | Missing | Place tool, room builder, the vanilla housing check | Medium-large |
| Opening a world chest by walking to it | Missing (the Armory reads chests within 25 tiles) | Walk-to-chest take/put | Small |
| Carrying potions and items away from the Armory | Missing (potions only within Armory radius) | A personal bag for the Underworld | Small-medium |
| Wormhole to a teammate, boss summons, throwing the Voodoo Doll | Missing | Item-use actions | Small each |
| Per-agent tactics: kite distance, dodge style | Hard constants | Per-record parameters | Small |
| Wall of Flesh: running with the Wall | Missing (targeting only) | A real Wall behaviour. **Worth building for normal Levy play regardless.** | Medium |
| Perception: light, sound, biome | Light and sound missing; biome only for chatter | Lit-screen tile report, sound cues as text, biome | Medium |
| Agent notes that survive death | Only small integer fields | A string notes field on the soldier record | Tiny |
| Outside control | None: no socket, HTTP or live feed | A local server inside the mod, an event bus, wait_for_event | Medium |
| Pausing the world while agents think | The test harness can step ticks | Pause on event as a run option | Medium |
| Watching it | Recorder + replay page + frame renderer exist | Live map snapshots, all agents on one page | Small-medium |

**Biggest single piece:** mining plus building, the body for changing the world. Everything else is wiring.

## 5. Things neither of us had raised
1. **Cheating.** A Claude Code agent has a shell. It could read Levy's source, the logs or the world file, or edit the world. Agents must get only the game tools, with no shell or files. **This must be settled before any run.**
2. **Wiki and outside knowledge.** Real players use the wiki. Do agents get it? That is a major variable, and probably two separate runs.
3. **Time model.** Real time (thinking is slow and costs them) vs paused on events (pure judgement). Pick one per run and record which.
4. **Usage limits mid-run.** Your plan's 5-hour limit already stopped one of my builders mid-task. If the agents get rate-limited, the world must pause, not let them die frozen.
5. **Fair comparisons.** Same seed, same scripted events (or none), same starting kit. Otherwise model A vs model B is world-gen luck.
6. **Memory across compaction.** Each agent keeps a notes file plus the record's notes field, re-read on wake.
7. **The Guide and Nurse can die** to Blood Moons and invasions. Base defence at night is a real job on the board.

## 6. The first real step if this ever goes ahead
A spike, before any team design:
- One agent and one levy, with a local server and five tools: status, go_to, run_script(mine), chest, say.
- Goal: dig down 200 tiles, loot what it finds, come home, report.

It answers: does the body work, does the agent loop work, what does an hour of play cost on your plan, and does it get stuck. Everything above is guesswork until that runs.
