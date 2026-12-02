# Claude agents in Calamity: run to the Wall of Flesh (draft 1)

Difficulty: Revengeance (Expert) first, Master Death later. Normal respawn timers. Teleporting to a teammate needs a Wormhole Potion.
Goal: kill the Wall of Flesh as fast as possible without wiping. 10 agents, each one Claude session.

## 0. The architecture question nobody has answered yet
Levies are NPCs. Many things this run needs are player-only:
- Wormhole Potions, NPC shops, pylons, crafting at a station, opening chests, housing checks.
- Multiplayer boss health scaling counts players, not NPCs.

Two options:
- **A) Agents drive levy bodies.**
  - Gets: Levy's full combat AI for free.
  - Misses: everything above.
  - Breaks: the commander assumption (Follow, wages, the Armory all assume a human commander). And who pays their wages? Wage mutiny is on.
- **B) Agents drive stand-in PLAYERS** (the test harness already has PlayerStandIn), with Levy's combat AI driving the player body in fights.
  - Gets: real player mechanics.
  - Needs: Levy's brain moved onto a player body. That is the biggest single piece of work.

My lean: B. It is the honest version of "Claude plays Terraria", and wormholes, shops and pylons all just work. A plain levy army can still be recruited by the agents as their commander, which keeps Levy's strength in the experiment.

## 1. Route (what I would aim for)
Bosses are taken only when they unlock something the Wall fight needs.
- **Eater of Worlds / Brain of Cthulhu: required.** Shadow Scale / Tissue Sample → Nightmare/Deathbringer pickaxe (65 power) → Hellstone. No hellstone means no Molten armor, Phoenix Blaster or Imp Staff. Also gives the Worm Scarf / Brain of Confusion.
- **Eye of Cthulhu: probably.** The Shield of Cthulhu dash is the cheapest life-saver for the Wall. Usually comes up anyway on night 1-3.
- **Skeletron: probably.** Dungeon loot (Cobalt Shield against knockback on the bridge, Handgun → Phoenix Blaster, Water Bolt, Muramasa) and the Old Man. Fought at night near the dungeon.
- **Skip unless it falls in their lap:** King Slime, Desert Scourge, Crabulon, Hive Mind/Perforators, Queen Bee, Deerclops, The Slime God. Each costs 10-20 minutes for gear the Wall fight does not strictly need.
- **Wall fight requirements:** 400+ HP, dash + double jump + Hermes-tier boots, hellstone-tier weapon per class, potions (Regeneration, Ironskin, Swiftness, Endurance, Obsidian Skin, class damage), and a long flat bridge with campfires and heart lanterns.

## 2. Team (10)
No fixed builder slots. Everyone fights; jobs come from a job board.
- **Quartermaster (1):** keeps the job board, the shared chests and the crafting queue. Fights the Wall like everyone else.
- **Everyone else picks the next job that fits their gear.** Example jobs:
  - explore cave to depth X in a pair
  - house the Nurse
  - farm 20 Fireblossom
  - mine 60 hellstone
  - bridge segment 3
  - kill Voodoo Demon
- **Class mix:** 3 ranger, 2 summoner, 2 rogue, 2 mage, 1 melee.
  - Each agent picks its own class from what it finds.
  - The mix is a target, not an order.
- **Pairs, never solos, below the surface.**

## 3. Phases (rough clock, Revengeance)
1. **Minutes 0-15:** shelter, Nurse/Guide/Merchant housing (no prisons: rooms meet the housing rules, and an agent checks with the housing query), first cave pairs for life crystals, pots, chests, hooks, boots.
2. **15-45:** life crystals to 300+, ores to gold/platinum gear, Arms Dealer + Demolitionist, Eye of Cthulhu when it shows up or is summoned; meteorite if one lands.
3. **45-75:** evil boss (summoned from evil altars' items or by breaking orbs/hearts), Nightmare/Deathbringer pickaxes, Skeletron.
4. **75-110:** Underworld: hellstone, Underworld chests, bridge, potion farm results, Voodoo Demon.
5. **About 110+:** Wall attempt. A wipe means regroup, fix the failure, try again.

## 4. Tools the agents get
| Tool | What it does |
|---|---|
| status | Text report. Screen-sized lit area: tiles, ores, chests, pots, enemies with health bars where visible. Sound cues as text. Inventory, buffs, HP. |
| go_to | Move to coordinates or a named place, with real failure reasons. |
| run_script | mine / explore / loot / build, with stop conditions and a report every N minutes. |
| set_tactics | Per-agent combat parameters for Levy's AI (range, kite direction, dodge priority, focus). |
| use_item, craft, buy, sell, chest_put, chest_take | Item actions. |
| place, build_room | Placing blocks and building rooms. |
| check_housing | Housing check. |
| say | Team chat. |
| wait_for_event | Sleep until something happens. |
| look | Rendered frame from the recorder (rare, boss fights). |

## 5. Measurement
- Milestones timestamped.
- Each agent's decisions logged.
- The whole run recorded with the fight recorder.
- Replays rendered so a human can watch without opening Terraria.
