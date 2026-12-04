# Plan C: a fast, verified route to the Wall of Flesh (Calamity 2.2.2, Master + Death, 10 bodies)

This plan was written independently; it no longer follows the leaning it was first assigned.

**How claims are tagged:**
- **[code]** — checked in Calamity 2.2.2 source (`ModSources/CalamityMod`, the same version as the `CalamityMod.tmod` in `shipcal/save/Mods`).
- **[Levy src]** — checked in `levy-mod/Levy`.
- **[lab]** — from the earlier Levy boss-lab tables in the scratchpad (`prehm_tab.md`, `hm_tab.md`). Those armies' gear is unknown, so treat the numbers as direction, not fact.
- **[?]** — unverified. That's mostly vanilla numbers I didn't decompile.

## The plan in one paragraph

Most of the speed comes from Calamity's **added vanilla recipes**, not its bosses. With them, every agent gets crafted mobility (Hermes Boots, Cloud in a Bottle, Lucky Horseshoe, Aglet, Anklet) and crafted **Life Crystals** in the first hour, without luck. We kill only two bosses:
- the **Eye of Cthulhu**, for its dash and to switch on Blood Orb drops;
- the **vanilla evil boss**, for the 65%+ pickaxe that opens hellstone, and to start meteorites.

Then we build a short, well-buffed bridge and fight the Wall inside the 40-tile band where Calamity's Wall slows down. We do **not** do Desert Scourge, Crabulon, Slime God, Giant Clam, the Abyss or Acid Rain. We do **not** field rogues. Skeletron and the Calamity evil boss (for pre-hardmode wings) are optional branches with explicit triggers.

---

## 0. Facts that shape the plan (verified)

**The Calamity Wall (Death)** [code, `WallOfFleshAI.cs`]
- HP ×2 in Rev+, plus 15% damage reduction. It resists heat DoT (On Fire, Hellfire), and **Frostburn and Poison/Venom DoT do extra damage to it**. These multipliers apply to debuff damage, not direct hits.
- **Speed is tied to how far its target is ahead:**
  - Within 640 px (**40 tiles**) it slows, down to 0.4× its base speed.
  - Past 40 tiles, Death mode adds up to +4 px/frame.
  - If the target stays past 960 px (**60 tiles**) for **2.5 s at full HP (about 0.3 s near death)**, it **enrages**: 3.25× speed and a different laser pattern, until the target is back within 40 tiles.
  - Base speed is 2 + 4×(1 − HP%) px/frame, ×1.1 in Death.
- Death mode raises the cap to 14 Hungry and spawns Leeches from the start.

**What Levy bodies can and can't use** [Levy src]
- Movement comes from a dummy Player's equips: walk speed, extra jumps, **wings (wingTimeMax)**, noFallDmg.
- **Dashes only count when they set vanilla `dashType`.** Shield of Cthulhu works. **Calamity's Counter Scarf sets `dashType = 0` and uses its own dash, so Levy won't use it as a dash.**
- There is **no rogue or stealth code at all**. A rogue weapon would fire as a plain throw, with no stealth strikes. **So no rogues.**
- Summons are supported (`SoldierNPC.Summon.cs`). Potions/buffs are supported.

**Calamity recipes for vanilla items we'll lean on** [code, `RecipeSystem.cs`]

| Item | Recipe |
|---|---|
| **Life Crystal** | 5 any stone + 2 Ruby + 1 Healing Potion @ Anvil |
| **Hermes Boots** | 10 Silk + 5 Swiftness Potion @ Loom |
| **Cloud in a Bottle** | Bottle + 30 Cloud + 2 Feather @ Anvil |
| Sandstorm in a Bottle | Bottle + 15 Cloud + 40 Sand + 3 Feather |
| Blizzard in a Bottle | Bottle + 15 Cloud + 30 snow + 3 Feather |
| **Lucky Horseshoe** | 8 Gold/Platinum Bar @ Anvil |
| **Aglet** | 5 Copper/Tin Bar |
| **Anklet of the Wind** | 15 Jungle Spores + 5 Cloud + 5 Pink Gel |
| Frog Leg | 6 Frog |
| Lava Charm | 3 Lava Bucket + 5 Obsidian + 5 Gold Bar |
| Flame Waker Boots | 8 Silk + 5 Hellstone Bar + 4 Obsidian |
| **Wooden Boomerang** | 7 wood @ Work Bench |
| **Wand of Sparking** | 5 wood + 3 Torch + 1 Fallen Star |
| **Slime Staff** | 6 wood + 40 Gel |
| **Muramasa** | 7 Aerialite Bar + 10 Bone |
| **Starfury** | 7 Aerialite Bar + 10 Fallen Star |
| Enchanted Sword | 10 Pearl Shard + 12 Gold Bar + Diamond + Ruby |
| Blood Moon Starter | 10 Blood Orb + 3 Copper Bar |

**Blood Orb potions** [code]: 1 Bottled Water + Blood Orbs **at an Alchemy Table**.
- 5 orbs: Swiftness, Ironskin, Regeneration, Recall, Wormhole, Hunter, Thorns, Titan, Ammo Reservation.
- 10 orbs: Archery, Spelunker, Battle, Magic Power, Obsidian Skin, Mana Regeneration, Warmth.
- 15 orbs: Wrath, Rage, Endurance, Heartreach, Summoning, Inferno.
- Blood Orbs drop **only after the Eye of Cthulhu is dead**: Blood Zombie and Drippler 1/4, Bride/Groom 3–6 each.

**Calamity balance changes to vanilla weapons** [code, `CalamityGlobalItemTweaks.cs`]
- **Space Gun buffed to 23 damage.** Water Bolt buffed to 23. Blowgun buffed to 40. Red Ryder buffed to 24. Cascade buffed to 31.
- **Minishark nerfed to 4 damage.** Phoenix Blaster nerfed to use time 20. Molten Fury nerfed to use time 28. Star Cannon nerfed to use time 18. Demon Scythe nerfed to 28. Musket nerfed to 22. Undertaker nerfed to 15.
- Molten armor set bonus: −3% melee damage, +10% true-melee damage, fire walking, +300 lava immunity frames.

**Lab results** [lab, Levy 2.0.13, gear unknown]
- Desert Scourge (Expert, 11 bodies): **0/10 wins.**
- Eye of Cthulhu (Death, 11 bodies): **6/10 wins, ~70 s.**
- Eater of Worlds (Expert, 13): 10/10, 38 s.
- Brain of Cthulhu (Rev, 13): 5–8/10.
- Skeletron (Expert, 16): 10/10, 35 s.
- Queen Bee (Rev, 15): 8–10/10.
- **Wall of Flesh (Master+Death, 28 bodies, later lab): 4/4, 35–40 s, 0 deaths.**
- The Levy AI handles walls and big targets well and worms badly.

---

## 1. Class split (10 agents)

| ID | Class | Run job | Wall job |
|---|---|---|---|
| A1 | Melee | Captain; hellevator; first Nightmare/Deathbringer pick → hellstone lead | Front warden: Hungry/Leeches, holds the 20-tile line |
| A2 | Melee | Hellstone + obsidian | Front warden 2 |
| A3 | Ranged | Explorer W → meteorite lead | Mouth DPS (Molten Fury + Hellfire, or Frostburn arrows) |
| A4 | Ranged | Explorer E → silk/cobweb + rubies | Mouth DPS |
| A5 | Ranged | Sky-island lead (clouds + feathers + Aerialite count) | Mouth DPS, upper tier |
| A6 | Mage | Jungle/mushroom → spores, herbs, Glowing Mushrooms | Eyes then mouth (Space Gun) |
| A7 | Mage | Snow + ice → Frost Bolt mats, Flinx Fur; Granite/Marble | Eyes then mouth (Space Gun) |
| A8 | Mage | Desert/caves → rubies/diamonds, gold | Mouth (Water Bolt / Demon Scythe / Space Gun #3) |
| A9 | Summoner | Quartermaster: NPC rooms, potions, crafting, bank, Guide safety | Imps + Cinder Blossom from the back tier; calls the band |
| A10 | Summoner | Underworld scout → bridge foreman → Voodoo hunt | Imps; Leech cleanup at the back |

**Why this mix.**
- **3 mages.** The Calamity-buffed **Space Gun (23)** with a Meteor set costs no mana and is pure ranged pressure the AI aims well. Meteorite only needs a Gold or Platinum pickaxe. Supply (about 3 sets from one or two meteors [?]) caps the class at three.
- **3 ranged.** Molten Fury with Hellfire Arrows is still the most reliable pre-hardmode AoE, even after the use-time nerf. Ranged also gets the extra Frostburn-on-Wall angle (Frostburn arrows, Snow Ruffian).
- **2 summoners.** Minions deal damage while the AI is busy kiting. The Imp Staff only costs hellstone.
- **2 melee.** The Death Wall fields 14 Hungry plus Leeches. Two bodies that live up front stop the DPS from being body-blocked. They also mine.
- **0 rogues.** See section 0: no stealth on Levy bodies.

**Reversal test:** in minute 10, give a body a Wulfrum Knife (10 Wulfrum Metal Scrap [code]) and see whether a stealth meter fills. If it does, A5 switches to rogue. Nothing else changes.

---

## 2. Per-class gear by phase (exact items, sources)

Phases: **P1** = 0:10–0:55 · **P2** = 0:55–1:35 (after EoC and the evil boss) · **P3** = 1:35–2:30 (hellstone/meteorite) · **Wall**.

### Melee (A1, A2)

| | P1 | P2 | P3 / Wall |
|---|---|---|---|
| Weapon | Copper/Tin Broadsword → **Wooden Boomerang** (7 wood [code]) → Gold/Platinum Broadsword (bars), or Enchanted Sword (shrine) | **Teardrop Cleaver** (EoC drop, 33 dmg / 24 UT [code]); Light's Bane / Blood Butcherer (10 evil bars [?]) | **Volcano / Fiery Greatsword** (20 Hellstone Bar [?]); backup **Flamarang** (Enchanted Boomerang + hellstone [?]; 40 dmg [code]). Muramasa if Skeletron or Aerialite happens |
| Armor | Iron/Lead → Gold/Platinum (vanilla bars) | Shadow (Corruption) or Crimson (Crimson) set from evil bars + scales [?]; Crimson's regen is preferred | **Molten** (Helmet/Breastplate/Greaves from Hellstone Bars at the Hellforge [?]; set bonus [code]) |
| Accessories | Lucky Horseshoe (8 Gold Bar [code]), Cloud in a Bottle [code], Hermes Boots (chest or 10 Silk + 5 Swiftness [code]) | **Shield of Cthulhu** (EoC bag; vanilla dash, Levy uses it), Worm Scarf / Brain of Confusion (evil bag) | **Wall:** Shield of Cthulhu · Hermes Boots · Cloud in a Bottle · Worm Scarf/Brain of Confusion · Band of Regeneration (chest) or Obsidian Skull (20 Obsidian [?]). Warding reforges if the Goblin is in |

### Ranged (A3, A4, A5)

| | P1 | P2 | P3 / Wall |
|---|---|---|---|
| Weapon | Wooden Bow → Gold/Platinum Bow + Flaming Arrows → **Red Ryder** (Calamity 24 dmg [code]; Arms Dealer [?]) | **Musket** (Shadow Orb) / Undertaker (Crimson Heart) — both nerfed [code]; **Star Cannon** (Minishark + meteorite + Fallen Stars [?]; UT 18 [code]) using Fallen Stars collected at night | **Molten Fury** (15 Hellstone Bar [?]; UT 28 [code]) with **Hellfire Arrows** (wooden arrows + hellstone bar [?]). A4 runs **Frostburn Arrows** (arrows + Ice Torch [?]) for the Wall's cold weakness. Phoenix Blaster only if Skeletron gave a Handgun. **Never Minishark** (4 dmg [code]). Blowgun (40 dmg [code]) if a jungle drop appears [?] |
| Armor | Iron/Lead → Gold/Platinum, or **Snow Ruffian** (Boreal Wood + Silk + Flinx Fur; 9 def, ranged damage, glide, frostburn on crit [code]) | same | **Molten** for A3/A4. A5 keeps Snow Ruffian if hellstone is short (its Frostburn-on-crit hits the Wall's weakness) |
| Accessories | Horseshoe, Cloud in a Bottle, boots, Aglet (5 Copper Bar [code]) | **Shark Tooth Necklace** (Blood Moon drop [?]), Black Glass Band (8 Gold Bar + 3 Diamond + 35 Obsidian [code]) | **Protolith Bangle** (Black Glass Band + 15 Shadow Scale/Tissue + 45 Marble + 3 Ruby + 5 Lens [code]; Levy proc support [?]) · Hermes Boots · Cloud in a Bottle · Shark Tooth Necklace · Anklet of the Wind [code] |

### Mage (A6, A7, A8)

| | P1 | P2 | P3 / Wall |
|---|---|---|---|
| Weapon | **Wand of Sparking** (5 wood + 3 Torch + Fallen Star [code]) → Amethyst/Topaz Staff → **Frost Bolt** (20 ice + 10 snow + 2 Shiverthorn + Sapphire @ Bookcase, 25 dmg [code]) | Vilethorn / Crimson Rod (orb/heart) | **Space Gun** (meteorite bars [?]; 23 dmg [code]) for A6/A7, and A8 if there's a second meteor. Otherwise A8 uses **Demon Scythe** (28 [code]; Demon drop in the Underworld) or **Water Bolt** (23 [code]; dungeon only) |
| Armor | Iron/Lead → Gold/Platinum | Jungle armor if spores are plentiful [?] | **Meteor Helmet/Suit/Leggings** (meteorite bars [?]); its set bonus makes Space Gun free. Levy mana handling [?] |
| Accessories | Mana Crystals (Fallen Stars; take everyone to 200 mana), horseshoe, bottle, boots | Band of Starpower (evil chests [?]) | **Batholith Bangle** (Black Glass Band + 15 scales/samples + 45 Granite + 3 Amber + 5 Fallen Star [code]) · Hermes Boots · Cloud in a Bottle · Band of Starpower · Anklet |

### Summoner (A9, A10)

| | P1 | P2 | P3 / Wall |
|---|---|---|---|
| Weapon | **Slime Staff** (6 wood + 40 Gel [code]) → **Sun Spirit Staff** (5 Amber + 3 Antlion Mandible + 10 Palm Wood [code]) or **Frost Blossom Staff** (50 ice + 10 Boreal Wood + 5 Shiverthorn [code]) | **Deathstare Rod** (EoC drop [code]); **Vile Feeder** (5 Demonite + 9 Shadow Scale + 20 Ebonwood) or **Scab Ripper** (Crimson equivalent) [code] | **Imp Staff** (hellstone [?]) + **Cinder Blossom Staff** (10 Hellstone Bar + 10 Ash Wood + 5 Fireblossom; a sentry-flower [code]). Whip: Snapthorn (jungle [?]) or Firecracker (hellstone [?]) for tag |
| Armor | Gold/Platinum | — | Obsidian outfit [?] or Bee set if Queen Bee happened. Otherwise Molten for survival |
| Accessories | horseshoe, bottle, boots | **Spirit Glyph** (5 Diamond + 15 Obsidian [code]) | Spirit Glyph · Hermes Boots · Cloud in a Bottle · Band of Regeneration · Anklet. **Bewitching Table** placed at the arena (+1 minion; dungeon only [?]) |

**Mobility kit for everyone by Gate 2:**
- **Hermes Boots + Cloud in a Bottle + Lucky Horseshoe**, plus a grappling hook (15 gems + hook chain [?]).
- Shield of Cthulhu for the two melee first. More shields only if EoC repeats are cheap.
- Wings come only from the optional Aerialite branch (section 3).

---

## 3. Bosses: what we kill, what we skip, and why

| Boss | Decision | Why (vs. the alternatives) |
|---|---|---|
| **Eye of Cthulhu** | **YES, once, on night 3 (~1:03 game-clock night)** | Its **Shield of Cthulhu is the only pre-hardmode dash Levy uses** [Levy src]. Killing it is also what **switches on Blood Orb drops** [code], which makes Blood Moon nights a potion farm. Drops Teardrop Cleaver / Deathstare Rod [code]. Lab: 60% win on Death with 11 bodies, so fight at ≥ 240 HP, boots + double jump, on a 120-tile platform skybridge with campfires. Repeat on later nights for more Shields only if bags are per-kill and a night is idle |
| **Eater of Worlds / Brain of Cthulhu** (vanilla) | **YES (~1:15)** | It is the **cheapest reliable route to a 65%+ pickaxe** (Nightmare/Deathbringer from evil bars + scales [?]). That opens hellstone and Aerialite. The alternatives are worse: the Reaver Shark is a fishing gamble; the Skyfringe Pickaxe (105) needs 15 Aerialite Bars [code], which need a Calamity evil-boss kill first [code]; the Gelpick needs the Slime God [code]. Breaking orbs/hearts on the way also starts meteorites and the Goblin Army. Lab: EoW 100% (Expert), BoC 50–80% (Rev). Summon by smashing the 3rd orb/heart, or with Worm Food / Bloody Spine [?]. Note: in Rev+ the segments and Creepers drop nothing; the loot comes at the end [code] |
| **Skeletron** | **OPTIONAL — only if the dungeon is ≤ 1,500 tiles from spawn and EoC went down with ≤ 3 deaths** | Pays out Cobalt Shield (knockback immunity; Calamity's Cobalt Shield recipe needs hardmode bars [code], so the dungeon chest is the only pre-hardmode source), Water Bolt, Muramasa, Handgun → Phoenix Blaster, Bone Glove, Alchemy and Bewitching Tables, the Clothier, **and unlocks Abyss chests** [code]. The Clothier's **Counter Scarf** [code] is useless to Levy as a dash. Lab: 10/10 on Expert, no Death data. Run it with 5 agents in parallel with hellstone mining (~20 min) |
| **Hive Mind / Perforators** (Calamity evil boss) | **OPTIONAL "wings" branch** | Killing either one **enchants the Aerialite ore** that worldgen leaves disenchanted in sky-island clouds (disenchanted needs pick 110; enchanted needs 65) [code]. It also lets **Aero Slimes** spawn, dropping 10–26 Aerialite ore each [code]. Aerialite unlocks:<br>• **Skyline Wings** (10 Aerialite Bar + 5 Feather, pre-hardmode flight, 80 flight frames, 6.25 speed; Levy flies with wings [code + Levy src])<br>• **Harpy Ring** (5 bars + 5 Feathers: +20% movement speed and flight time)<br>• Aerospec armor (16–20 def, no fall damage)<br>• Skyfringe Pickaxe; Muramasa/Starfury recipes<br>Summoning: kill a **Hive Tumor** (Corruption) / **Perforator Cyst** (Crimson), 2,000 HP, which spawn naturally there (3× more often after EoW/BoC) [code]. The Teratoma/Bloody Worm Food summon items need 7 Aerialite Bars, so they're only for retries [code]. One bag gives 15–20 Demonite/Crimtane Bars + a rogue glove [code].<br>**Trigger:** A5's sky survey counts **≥ 30 visible Aerialite blotches** (≈ 300 ore for 10 wings), the team is at Gate 2 by 1:35, and the Corruption/Crimson is ≤ 1,200 tiles away. **Or** Wall attempt 1 failed to deaths, not DPS. Cost ≈ 40 min. Otherwise skip |
| Desert Scourge | **SKIP** | Lab 0/10 wins with 11 bodies [lab]. Its rewards are one weapon per kill, an Ocean Crest (air recovery — irrelevant), Sand Cloak, and Pearl Shards → Victide (12 def, set bonus works only when submerged) [code]. Also gates the Sea King NPC [code]. Nothing beats Molten or Meteor here |
| Crabulon | **SKIP** | One weapon per kill (Mycelial Claws, Fungicide, Hyphae Rod, Infested Clawmerang, Mycoroot, Puff Shroom) + Fungal Clump [code]. All are side-grades to hellstone gear, and it means another Death fight |
| Slime God | **SKIP** | Statigel / Gelpick [code], but it's a long and dangerous Death fight |
| Queen Bee | **SKIP** unless a jungle agent is standing next to a larva at Gate 2 | Lab says doable (80–100% Rev). The Hornet Staff and Calamity QB loot are nice but not needed |
| King Slime, Deerclops, Giant Clam, Acid Rain | **SKIP** | Giant Clam's weapons are hardmode-only drops [code]. Acid Rain force-starts the first time anyone enters the Sulphurous Sea after EoC [code]; its Sulphurous set/Basher are good but cost a whole event. **Rule: nobody enters the Sulphurous Sea after EoC dies** |
| The Abyss | **SKIP** | Abyss loot chests are **locked until Skeletron is dead** and sit on islands in layer 2+ [code]. The shrine is at the chasm bottom (~2,050 tiles deep on Large) [code]. Not a pre-Wall source |

---

## 4. Gates and realistic times

Day/night timing: a new world starts at 4:30 AM, the first night is ~15–24 min in, and days are about 24 min [?]. Nights: ~0:15, ~0:39, ~1:03, ~1:27, ~1:51, ~2:15.

### Gate 0 (0:10)
- Work Bench, Furnace, Anvil, Loom (12 wood + 3 Silk? [?]), Bottle on a table.
- 4 valid NPC rooms. Every agent has 50 torches, 100 platforms, rope, and a Wooden Boomerang or Wand of Sparking.

### Gate 1 (0:55, before EoC)
- **HP:** ≥ 240 each (≥ 8 crystals; natural plus crafted).
- **Mobility:** **Cloud in a Bottle ×10** and **Lucky Horseshoe ×10** done; ≥ 6 Hermes Boots (crafted or found); hook each.
- **Gear:** gold/platinum armor and a P1 weapon per class.
- **Potions:** 10 Lesser Healing each; Ironskin + Regeneration ×2 each.
- **Base:** 8 rooms (Merchant, Nurse, Demolitionist, Arms Dealer, Dryad, Painter, Guide + spare).
- **Scouting:** an EoC skybridge (120 tiles) built at the base. Locations posted for evil biome, meteorite (if any), jungle, snow, desert, dungeon, nearest Aerialite.

### Gate 2 (1:35, after EoC + evil boss)
- **HP:** ≥ 300 each.
- **Mobility:** Hermes Boots ×10; Shield of Cthulhu on A1.
- **Tools:** ≥ 3 Nightmare/Deathbringer pickaxes.
- **Meteorite:** ≥ 1 Space Gun + Meteor set started.
- **Arena prep:** hellevator reaches the Underworld, with a Hellforge and a stash chest at its foot.
- **Potion stock (team):** 40 Ironskin, 40 Regeneration, 40 Swiftness, 20 Obsidian Skin.
- **Decision point:** wings branch yes/no; Skeletron yes/no.

### Gate 3 (2:25, pre-Wall)
- **HP:** ≥ 360 each, ≥ 400 on A1/A2 (crafted crystals fill the gap: 2 Ruby + 1 Healing Potion + 5 stone each [code]).
- **Gear:** Molten on A1–A4; Meteor + Space Gun on A6/A7; Imp Staff ×2; every Wall-loadout item from section 2.
- **Ammo:** 1,500 Hellfire/Frostburn arrows per archer.
- **Potions, per agent:** 15 Healing, plus Ironskin, Regeneration, Swiftness, Obsidian Skin, Endurance, Wrath or Rage, and the class potion (Archery / Magic Power / Summoning).
- **Bridge:** ≥ 1,200 tiles (target 1,500), campfires every 80 tiles, Heart Lanterns at the first 300 tiles [?: recipe].
- **Summon:** 2 Guide Voodoo Dolls banked; coins banked.

**Phase times:**
- P0 10 min; P1 45 min; P2 40 min (EoC is pinned to a night, so set up the evil boss around it); P3 50 min; Wall 5 min.
- **First Wall attempt ≈ 2:30–2:45.**

---

## 5. Jobs over time, rotation, scripts

### Real NPC rooms (A9 owns them; every room gets a Housing check)
- Enclosed by solid blocks; interior ≥ 60 tiles, ≤ 750.
- Full background wall, no holes. A door or platform entrance.
- A light source, a table or other flat surface, and a chair.
- Build them as stacked 6×10 cells with shared floors.
- **Guide room in the middle of the stack**, doors only to interior corridors (Blood Moon).
- Never accept "almost": one failing room silently blocks an NPC.

### Timeline

| Time | A1 Mel | A2 Mel | A3 Rng | A4 Rng | A5 Rng | A6 Mag | A7 Mag | A8 Mag | A9 Sum | A10 Sum |
|---|---|---|---|---|---|---|---|---|---|---|
| 0:00–0:10 | stations, wood | wood | wood | wood | wood | wood | wood | wood | rooms | wood + Gel |
| 0:10–0:55 | hellevator shaft at spawn | caves under spawn: crystals, ores, cobwebs | W caves + surface chests | E caves; **cobwebs → Silk** | **sky islands: 300 Cloud, 30 Feather, chests, Aerialite count** | jungle: spores, Pink Gel, herbs, Glowing Mushrooms | snow/ice, Flinx Fur, Granite/Marble | desert/caves: **rubies, diamonds, amber**, gold | rooms, crafting queue (bottles, horseshoes, boots), Bottle, potions | caves → first Underworld descent, maps hell, places a stash |
| night ~0:39 | smash 1 orb/heart (meteor chance) | ← | Blood Moon? farm in a sealed box | ← | — | — | — | — | — | — |
| ~1:03 night | **EoC (all 10, skybridge)** | ← | ← | ← | ← | ← | ← | ← | ← | ← |
| 1:12–1:35 | **evil boss (all 10)** → craft picks | ← | ← | ← | ← | ← | ← | ← | ← | ← |
| 1:35–2:10 | hellstone | hellstone + obsidian | meteorite (if fallen) / hellstone | hellstone | wings branch or hellstone | meteorite → Meteor set | crystals: rubies + crafting | Demon Scythe hunt (Underworld) / dungeon grab | potions, crafting, reforges | bridge foreman |
| 2:10–2:25 | Voodoo hunt (solid ground) | bridge | bridge | bridge | bridge | bridge + lanterns | bridge | bridge | stash + buffs at the arena | bridge |

**Rotation rule:** a finished agent posts `DONE <job> + inventory counts` and takes the top open job.
- Queue order: whatever Gate is next blocks first. Usually that means hellstone bars < 250 > HP crystals > bridge > Voodoo dolls > potion herbs > reforges.
- **Never two agents in the same 50-tile mining area.**

### Scripts (all of them: report every 5 min; stop on HP < 40% with no potions, inventory full, or a `RALLY` call)
1. **EXPLORE-W/E:** "Walk the surface toward [W/E] to the world edge (avoid the Sulphurous Sea side's water). Enter every cave mouth and chasm. Loot every chest and pot. Mine Life Crystals, gold/platinum, rubies, diamonds, amber, sapphires. Collect cobwebs and herbs. Torch every 15 tiles, rope on drops. Stop at 10 Life Crystals OR 40 min OR HP < 40%."
2. **SKY (A5):** "Build a platform stair to the nearest island. Loot Skyware chests. Mine 300 Cloud. Kill Harpies until 30 Feathers. Count disenchanted Aerialite blotches. Bridge to the next island if visible. Stop at 300 Cloud + 30 Feathers + all islands within 1,500 tiles surveyed, OR 40 min."
3. **SILK (A4 when back):** "Collect cobwebs in the cavern layer. Craft Silk at the Loom (7 Cobweb each [?]). Stop at 100 Silk OR 25 min."
4. **CRYSTAL CRAFT (A7/A9):**
   - "For each 2 Ruby + 5 stone + 1 Healing Potion, craft a Life Crystal at an Anvil and hand it to the lowest-HP agent."
   - Healing Potion route: vanilla recipe (Lesser Healing Potions + Glowing Mushroom [?]) or from chests.
   - Stop when every agent is at 400 HP OR rubies run out.
5. **HELLEVATOR (A1):** "Dig a 2-wide shaft from spawn x to the Underworld. Rope in one column, torch every 20 tiles, Demolitionist dynamite on thick stone. Stop at the Underworld ceiling OR 45 min."
6. **HELLSTONE:** "Obsidian Skin on. Mine hellstone on the arena half. Make obsidian with a water bucket over lava. Smelt at the hellevator-foot Hellforge. Stop at 60 bars OR 30 min OR no Obsidian Skin left."
7. **BRIDGE (segment k):**
   - "From the summon point x0 + 150·k, build 150 tiles of wood platform toward the world centre, 20–25 tiles above the lava.
   - Clear 14 tiles of ceiling. Campfire every 80 tiles. Kill Fire Imps.
   - **Never kill a Voodoo Demon over lava.**
   - Stop when the segment is done, then walk it and report gaps."
8. **VOODOO (A1):** "Patrol over solid ground. Pull each Voodoo Demon over the bridge or ash before killing it. Stop at 2 dolls OR 20 min."
9. **DUNGEON GRAB (A8, optional, softcore exploit):**
   - "Bank all coins. Enter the dungeon. Pick up the nearest **Alchemy Table**, **Bewitching Table** and any **Water Bolt** on a shelf. The Guardian will kill you; softcore keeps items.
   - One attempt only, before Skeletron, and only if the dungeon is ≤ 1,000 tiles away."
   - [? whether the Guardian lets you mine furniture first.]
10. **POTIONS (A9):**
    - Herb planter at base (Daybloom, Blinkroot, Moonglow, Waterleaf, Deathweed, Fireblossom, Shiverthorn).
    - Brew at a placed Bottle. After EoC, brew **Blood Orb** potions at the Alchemy Table.
    - Checkpoint counts every 10 min.

---

## 6. The Wall fight

### Arena
- Summon from the Underworld about 1,500 tiles from one world edge, so the bridge runs ≥ 1,200 (target 1,500) tiles toward the centre.
- **Main bridge:** wood platform, 20–25 tiles above the lava, ceiling cleared 14 tiles up.
- **Upper tier:** over the first 500 tiles, 9 tiles higher, for A5/A9/A10, so the Hungry and lasers don't pile into one clump.
- **Buffs at the start:** Campfires + Heart Lanterns, Bewitching Table, Ammo Box [?]; campfires every 80 tiles after that.
- Avoid Calamity's Brimstone Crag side of the Underworld [?: which side].

### The band (the core tactic, from code)
- The Death Wall slows when its target is **within 40 tiles**. It speeds up past 40. It **enrages if the target is past 60 tiles for 2.5 s** (near death, ~0.3 s).
- **Everyone stays 18–40 tiles in front of the Wall's face:**
  - A1/A2 at 18–24 tiles
  - ranged/mage at 26–36
  - summoners at 32–40
- **Nobody runs ahead.** If a body is knocked past 50 tiles, it walks back.
- At full HP the Wall then moves ~4–5 tiles/s. Under 30% it moves ~10–12 tiles/s, which is still inside Hermes Boots speed.
- A 1,200-tile bridge covers a ~90 s fight with margin. The 28-body lab killed it in 35–40 s [lab].
- **Open question:** whether the Wall's "target" is a body or a hidden player [?]. Answer it with a frozen-frame look at second 5. If the target is a player standing elsewhere, keep that player inside the band too.

### Stance parameters

| Agent | Keep distance | Kite | Focus | Retreat HP |
|---|---|---|---|---|
| A1, A2 | 18–24 tiles | away from Wall along bridge | Hungry > Leech > mouth | 35% → potion, step back 6 tiles |
| A3, A4, A5 | 26–36 | away | mouth; A5 upper eye | 40% |
| A6, A7, A8 | 26–36 | away | eyes first (laser sources), then mouth | 40% |
| A9, A10 | 32–40 | away, upper tier | minions on mouth; whip tag | 45% |

### Calls
- Potion check at 66% and 33% Wall HP; the Hungry count and speed step up there [code].
- Frozen frame at the start, at 50%, and at 25%.
- Bodies that die mid-fight are out for that attempt: boss-alive respawn timers are long, and they respawn at base.

### Wipe protocol
1. Coins are already banked, so a wipe costs only time.
2. A9 posts cause, Wall HP left, and tiles travelled.
3. Fixes by cause:
   - **Out of DPS** (Wall > 25% at bridge end): +500 tiles of bridge; Wrath/Rage + Archery/Magic Power for everyone; A4/A5 switch to Frostburn arrows.
   - **Deaths:** more crafted crystals, Warding reforges, the upper tier across the whole bridge, and/or the **wings branch**.
   - **Enrage seen:** shorten the band (tanks at 16–20).
4. A retry needs **the Guide alive**; he respawns once his room is valid [? timing]. Re-buff and use the spare doll. Target ≤ 20 min between attempts.

---

## 7. Contingencies

- **Deaths in the Underworld:** softcore drops only (banked) coins. Keep a stash chest at the hellevator foot with Obsidian Skin, healing potions and a spare pickaxe. Never carry more than 10 gold down.
- **Guide dies:**
  - Before the Wall: wait for his respawn and keep working.
  - After a failed Wall: the attempt timer starts when he's back. Meanwhile, gear up.
  - Never let A9 pull NPCs into combat.
- **Nurse dies:** irrelevant. We plan on potions.
- **Blood Moon:**
  - Before EoC: everyone underground keeps working; surface agents seal in.
  - After EoC: A3, A4 and A9 farm **Blood Orbs** from a sealed 3-wide box (Blood Zombie/Drippler 25%, Bride/Groom 3–6 [code]) and the Shark Tooth Necklace.
  - Never stand in the Guide's corridor.
- **Goblin Army:** fight it at base with whoever is on the surface. Underground agents ignore it unless > 5 bodies are at base. Payoff: the Tinkerer for reforges (Warding / Menacing / Arcane) and Tinkerer's Workshop combos (Hermes + Cloud stay separate; no Rocket Boots spend unless gold is spare).
- **Bad world-gen:**
  - **Dungeon far:** no Skeletron, no grab. Ranged stay on Molten Fury, A8 on Demon Scythe.
  - **No meteorite by 1:50:** A6/A7 go **Demon Scythe + Frost Bolt + Hellwing Staff** (10 Hellstone Bar + 10 Ash Wood, 21 dmg [code]) and Molten armor. Smash remaining orbs on the next night.
  - **Crimson world:** Deathbringer pick (70) and Crimson armor (regen). BoC is the weaker lab result, so bring 10 bodies and fight in the open.
  - **Few rubies:** HP gates drop by 40. Compensate with Regeneration + Band of Regeneration.
  - **No sky islands near:** Cloud in a Bottle becomes a jungle/desert Sandstorm in a Bottle (still needs 15 Cloud) [code]. Otherwise accept 6 double jumps.
- **Stuck or idle agent:** no report in 8 min → ping. No answer in 2 more min → nearest teammate uses a Wormhole Potion (Blood Orb or vanilla recipe [code / ?]) or walks to the last coordinates and digs it out. A dead session's job and stash go back into the queue.
- **Accidental Wall summon:** everyone leaves the Underworld. The Wall dies off at the world edge if nobody is there [?]. Treat it as a Guide death.

---

## 8. Honest estimate and the three riskiest assumptions

**Estimate:** first Wall attempt **2:30–2:45**; with one retry **~3:10**.
- Bad case (far evil biome, no meteor, an EoC wipe): **~3:45**.
- The wings branch, if triggered, adds ~40 min before attempt 1 and should cut deaths at the Wall.

**The three riskiest assumptions:**
1. **One treasure bag per kill, and only vanilla-style effects work on bodies.** Levy's source has no stealth and only vanilla `dashType` dashes [Levy src]; the plan already avoids both. Still unverified: whether set bonuses that change mana use (Meteor + Space Gun) and Calamity on-hit accessories (bangles, Spirit Glyph) work on bodies [?]. If Meteor + Space Gun doesn't, A6/A7 fall back to Demon Scythe + Hellwing Staff.
2. **Death-mode EoC and evil boss are winnable with ~250–300 HP gear.** The lab says 60% for EoC on Death (gear unknown) and 50–80% for BoC on Rev. A wipe costs ~10 min and a night. That's why the HP/mobility gate comes first.
3. **Supply:**
   - Rubies for crafted Life Crystals (2 each).
   - Meteorite for 2–3 Meteor sets + Space Guns.
   - ~700 cobwebs for 10 crafted Hermes Boots.
   - Hellstone for ~4 Molten sets + weapons (~300 bars).

   If any one runs short, its gate slips 10–20 min. The mitigation is that each has an assigned owner from minute 10, not after the bosses.
