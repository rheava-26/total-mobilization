# Everything a Terraria player can do: the target for agent bodies

The goal is not "add the actions someone mentioned". An agent body should be able to do whatever a player can,
so the agent is free to invent its own strategy. Each line is marked by whoever builds it:
**B** = agentbody (body actions), **L** = agentlink (perception, scripts, tools), **B+L** = both.

## Movement
- **B:** walk, run, jump, double jump (Cloud in a Bottle etc.), wings and rocket boots, dashes, grappling hooks.
- **B:** climb rope and chains, use platforms (drop through), open and close doors, swim (breath), lava handling.
- **B:** minecarts on rails, teleporters (wired), pylons, Magic Mirror, Recall, Wormhole to a teammate.
- **B:** avoid fall damage (Lucky Horseshoe, water), Gravitation Potion.
- **B:** get unstuck by mining or placing.
- **B+L:** go_to with clear reasons when there's no path.

## Inventory
- **B:** 50 slots plus coins and ammo.
- **B:** favourite, trash, quick stack to nearby chests, deposit all, sort.
- **B:** equip armor, accessories, vanity and dyes.
- **B:** the three equipment loadouts (1.4).
- **B:** Piggy Bank, Safe, Defender's Forge, Void Bag.
- **B:** coin handling, coins dropped on softcore death and recovered.

## Using items
- **B:** any weapon the agent picks, with ammo choice: guns, bows, magic, summons, sentries, whips, thrown and rogue weapons, flails, yoyos, spears.
- **B:** tools: pickaxe, axe, hammer, drill, chainsaw.
- **B:** wands (Living Wood, Leaf), buckets and sponges (moving liquids).
- **B:** explosives: thrown dynamite, bombs and grenades, placed Explosives, boulders.
- **B:** consumables: every potion incl. buffs, food, Life Crystals, Mana Crystals, Life Fruit.
- **B:** boss and event summons, the Guide Voodoo Doll into lava.
- **B:** buff stations: Crystal Ball, Ammo Box, Sharpening Station, Bewitching Table, campfire, heart lantern.
- **B:** fishing: rod, bait, crates, quest fish.

## The world
- **B:** mine blocks and walls with real pick power.
- **B:** smash pots, Shadow Orbs and Crimson Hearts, and altars with a hammer.
- **B:** shake trees, cut grass for seeds, plant acorns and herbs, planter boxes, harvest.
- **B:** place blocks, walls, platforms, furniture, crafting stations, chests, beds (sets the spawn point — matters for respawn), torches, campfires, heart lanterns, a Hellforge.
- **B+L:** build an arena or bridge to a template.
- **B:** wiring basics (switch, teleporter, trap). Later, nice to have.

## NPCs and the town
- **B+L:** build valid houses, use the housing query, assign rooms.
- **B:** talk to NPCs: the Guide's recipe help, the Nurse's heal (paid), Goblin Tinkerer reforges and combining accessories, Angler quests, all shops (buy and sell).
- **B:** buy pylons, use the Tax Collector, Party Girl events.
- **L:** NPC arrival conditions known through the wiki or the agent's own knowledge, not hard-coded hints.

## Information (what a player sees)
- **L:** the screen around the body: lit tiles, enemies, health bars on damaged enemies, dropped items, other players.
- **L:** sound cues as text: worms, enemies, bosses, the Voodoo Demon.
- **L:** the map the team has explored, and the minimap.
- **L:** info accessories when worn: radar, Lifeform Analyzer, depth meter, compass, Metal Detector, watch.
- **L:** the agent's own stats, buffs, defense, damage reduction, inventory and coins; time, moon phase, events, biome, depth.
- **L:** a look tool: a picture of its screen or inventory.

## Combat (the AI fights; the agent commands)
- **B+L:** Levy's combat AI aims and dodges.
- **B+L:** the agent sets tactics:
  - range to keep, kite direction, focus target, flee HP
  - weapon and ammo choice
  - when to drink potions
  - when to throw explosives, place sentries or summon
- **L:** optional freeze-frame when hit hard or a boss appears.

## Rules for real runs (no cheating)
- **L:** only the game tools; no shell, no commands, no world edits from outside, no live server state beyond the agent's tools.
- **L:** reading the wiki and a read-only copy of mod code is allowed.
- **L:** a separate "cheats allowed" run can hand them more.
