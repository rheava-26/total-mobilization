# Parliament judgement: Wall of Flesh speed plan (Calamity 2.2.2, Master + Death, 10 Levy bodies)

Judge: adversarial review of plan_A_ranger.md, plan_B_summon_mage.md, plan_C_calamity.md, plan_E_eve.md (+ verify_E.md), settled against code.

Path keys used below:
- `CAL` = /home/user/tml-save-2026.10/ModSources/CalamityMod (Calamity 2.2.2 source)
- `VAN` = scratchpad/calcode/vanilla (tML 1.4.4 decompile); `DEC` = scratchpad/decomp (vanilla NPC.cs / Main.cs / Projectile.cs)
- `LEVY` = levy-mod/Levy (the bodies)
- Recipes for vanilla items were pulled with scratchpad/agents/parliament/tools/rec.py; Calamity item stats with scratchpad/planB/info.py.

**The verdict in one paragraph.** No plan is safe to run as written. Each one has at least one load-bearing fact that the code contradicts. The best skeleton is, uncomfortably, the designer's own half-joke (Plan E): one early Calamity evil boss → Aerialite → an Aerialite pickaxe for hellstone → a tank-led Wall fight. Its weapons are wrong, though, and its tank works differently from how she pictured it. The synthesized plan below keeps that skeleton. It adds B's Cauldron and summoner-as-worker idea, C's crafted Life Crystals and crafted mobility, and A's operations discipline. It drops every vanilla boss.

---

## 1. Disputed facts, settled

Legend: **TRUE / FALSE / PARTLY / UNSETTLED**. "Who" says which plan claimed it.

### 1a. Progression and loot

| # | Claim | Who | Verdict | Evidence |
|---|---|---|---|---|
| 1 | Smashing Shadow Orbs / Crimson Hearts makes a meteorite land | A (core), B, C ("smash 1 orb, meteor chance") | **FALSE** | Orb smash only sets `shadowOrbSmashed` / `shadowOrbCount` and summons EoW/BoC at the 3rd (VAN/Terraria.WorldGen.cs:48870-48896). `spawnMeteor` is set only by (a) the EoW/BoC kill, guaranteed on the first kill, 50% after (DEC/NPC.cs:85615-85627), and (b) 1/50 each dusk once `downedBoss2` (DEC/Main.cs:83504-83507). An orb smash *does* enable the Goblin Army: 1/3 per dawn until it is beaten (DEC/Main.cs:83768-83774). **So the Space Gun, Meteor armor and Star Cannon all require killing EoW/BoC.** Plan A's damage core does not exist on its route. |
| 2 | EoW segments / BoC Creepers drop Shadow Scales / Tissue even without bags (Master) | B (core of its pickaxe plan) | **FALSE** | Calamity blocks Demonite Ore, Shadow Scale, Crimtane Ore and Tissue Sample from segments and Creepers in Rev+ (CAL/NPCs/CalamityGlobalNPCLoot.cs:1873-1874). In Master that loot is in the single treasure bag. C had this right ("segments drop nothing"). |
| 3 | Bosses give one bag, not one per body | A, C | **TRUE**, plus worse | Expert/Master bags are instanced per *player*. Levy bodies are NPCs, so at most one bag drops per kill. Bodies treat bags as "pickups" and never haul them (LEVY/Content/NPCs/SoldierNPC.Brain.cs:2437), and nothing in Levy opens a bag. That makes the Shield of Cthulhu, Worm Scarf / Brain of Confusion, Demon Heart, EoW/BoC scales and all Hive Mind / Perforator weapons and bars unreachable for bodies. |
| 4 | Aerialite is gated by the first Hive Mind or Perforators kill | all | **TRUE** | Enchant on kill: CAL/NPCs/HiveMind/HiveMind.cs:1309-1313, CAL/NPCs/Perforator/PerforatorHive.cs:645-649. Aero Slimes spawn only after that (CAL/NPCs/NormalNPCs/AeroSlime.cs:57) and drop 10-26 Aerialite Ore (:86). **The enchant does not depend on the bag.** |
| 5 | Calamity evil boss summonable without Aerialite | B, C, E (via verify_E) | **TRUE** | Natural Hive Tumor / Perforator Cyst (2,000 HP) on evil ground; their death summons the boss (CAL/NPCs/HiveMind/HiveTumor.cs:93-107; verify_E a3). Teratoma / Bloody Worm Food need 7 Aerialite Bars (circular). Spawning is player-centric (`spawnInfo.Player`); see Gap G2. |
| 6 | Hellstone needs pick power 65; which pickaxes qualify | B, C, E | **TRUE** | Platinum Pickaxe → 55, Nightmare → 66 (CAL/Items/CalamityGlobalItemTweaks.cs:348, :334). **Skyfringe Pickaxe = 15 Aerialite Bars @ Anvil, pick 105** (CAL Items/Tools/SkyfringePickaxe.cs; verify_E h1). E named this route. C dismissed it ("needs a Calamity evil-boss kill") although B and C fight that boss anyway. **The Aerialite pickaxe makes EoW/BoC unnecessary for hellstone.** |
| 7 | Life Crystal is craftable | C only | **TRUE** | 5 any stone + 2 Ruby + 1 Healing Potion @ Anvil (CAL/Systems/Mechanic/RecipeSystem.cs:486-492). A Healing Potion is 2 Lesser + 1 Glowing Mushroom (rec.py). A and B treated crystals as a hard world-supply cap; they are not. Rubies are the real cap. |
| 8 | Calamity mobility recipes | B, C | **TRUE** | Hermes Boots: 10 Silk + 5 Swiftness @ Loom. Aglet: 5 Copper/Tin Bar. Anklet of the Wind: 15 Spores + 5 Cloud + 5 Pink Gel. Cloud in a Bottle: Bottle + 30 Cloud + 2 Feather. Sandstorm / Blizzard: Bottle + 15 Cloud + 40 sand / 30 snow + 3 Feather. Lucky Horseshoe: 8 Gold/Platinum Bar. Lava Charm: 3 Lava Bucket + 5 Obsidian + 5 Gold Bar. Frog Leg: 6 Frog. Ice Skates: 3 Flinx Fur + 5 Iron Bar. Wooden Boomerang: 7 wood. Wand of Sparking: 5 wood + 3 Torch + Fallen Star. Slime Staff: 6 wood + 40 Gel. Finch Staff: Bird + 8 wood (all RecipeSystem.cs:1386-1590). **Shiny Red Balloon needs a Solidifier** (:1567-1571), which is a King Slime item, so it is out. Starfury = 7 Aerialite + 10 Fallen Star; Muramasa = 7 Aerialite + 10 Bone (:1427-1440). Water Bolt is craftable but needs a Spell Tome (hardmode) (:1443-1449). |
| 9 | Abyss chests are an optional pre-Skeletron loot source | A (optional raid) | **FALSE** | They are placed locked (`PlaceChest(..., style 1)`, CAL/World/Abyss.cs:1108) and unlock only on `NPC.downedBoss3` (CAL/Tiles/Abyss/AbyssTreasureChest.cs:28-33). C was right. |
| 10 | Zerg Potion is available after the Perforators | E | **FALSE** | It needs Purified Gel, which only the Slime God drops (verify_E d2). Feathers needed are only ~50-60 anyway. |
| 11 | Acid Rain trigger | C | **PARTLY** | It cannot start before EoC (`downedBoss1`) unless hardmode (CAL/Events/AcidRainEvent.cs:184). After EoC it is forced when a *player* enters the Sulphurous Sea (:372-381). C missed that it also has a 1/3 roll each 4:29 AM until the EoC-tier rain is beaten (:352-367). Irrelevant if we skip EoC. |
| 12 | Searing Lava / Brimstone Crag | E (wants the Crag side) | **TRUE (avoid the Crag)** | The Crag is the outer fifth of the Underworld on the **dungeon side** (CAL/World/BrimstoneCrag.cs:33). Its lava applies Searing Lava, which ignores lava immunity without a Flame-Licked Shell, and it adds Crag enemies (verify_E j1). **Build the Wall bridge on the side away from the dungeon.** |
| 13 | Underworld has a Bookcase / Hellforge to loot | nobody (B assumed a Hellforge) | **TRUE** | `AddHellHouses` places Bookcases (tile 101) and Hellforges (VAN/Terraria.WorldGen.cs:25272, :25670). Tradewinds, Frost Bolt and Flare Bolt all need a Bookcase, and a crafted Bookcase needs 10 dungeon Books. **The Underworld scout must mine a hell-house Bookcase.** |
| 14 | Demon Bow in a Crimson world; Hellwing Bow | E | **FALSE / gated** | Demon Bow needs Demonite. Hellwing Bow sits in a locked Shadow Chest that needs a dungeon Shadow Key (verify_E h3, h5). |

### 1b. Weapons, armor and the Wall

| # | Claim | Who | Verdict | Evidence |
|---|---|---|---|---|
| 15 | Calamity numbers on vanilla weapons | A, B, C | **TRUE** | CalamityGlobalItemTweaks.cs: Minishark 4 (:155), Space Gun 23 (:220), Emerald 27 (:102), Sapphire 25 (:205), Amethyst/Topaz mana 2 (:48, :246), Demon Scythe 28 (:99), Water Bolt 23 (:259), Magic Missile 23 / use time 10 (:149), Flamelash 36 (:112), Molten Fury use time 28 (:156), Phoenix Blaster use time 20 (:183), Star Cannon use time 18 (:225), Musket 22, Undertaker 15, Red Ryder 24, Blowgun 40, Bee Gun 11, Demon Bow 12, Tendon Bow 17, Silver/Tungsten bullets 8. **Imp Staff is unchanged (vanilla 21).** |
| 16 | The Cauldron exists | B only | **TRUE** | 56 damage, 30 mana, use time 60, channelled holdout (CAL/Items/Weapons/Magic/TheCauldron.cs:30-44). Mana ×0.2 when `lavaWet \|\| ZoneUnderworldHeight` (:49-53). Recipe: Lava Bucket + 8 Hellstone Bar + 20 Obsidian + 20 Ash @ Anvil. Levy routes it as a held holdout (LEVY/Common/Weapons/ModShotKinds.cs:62). The mana discount reads the *dummy's* zone; see Gap G4. |
| 17 | Free summon staves vs Imp Staff | A, B | **TRUE** | Sun Spirit 22 (5 Amber + 3 Mandible + 10 Palm Wood), Belladonna 22 (4 Vine + 5 Spores + 8 Stinger + 25 Mahogany), Wulfrum Controller 19 (10 scrap), Frost Blossom 15, Cinder Blossom 16 (info.py). Imp Staff (21, 17 Hellstone Bars) is a waste of hellstone. B's "Imp Staff ×4" quota is wrong. |
| 18 | Tradewinds / Frost Bolt / Hellwing / Flare Bolt | B, C | **TRUE** | Tradewinds: 23 damage, 6 mana, use time 15, 10 Aerialite @ Bookcase. Frost Bolt: 25 / 8 / 30, Bookcase. Hellwing Staff: 21 / 18 / 30. Flare Bolt: 40 / 40 / 80 (info.py). **Tradewinds is the best cheap mage weapon on the Aerialite route**: about 2× a gem staff's rate, for 30 ore. |
| 19 | Calamity summoner cross-class penalty (×0.75 holding a non-summon weapon; tools exempt) | B | **TRUE** | CAL/CalPlayer/CalamityPlayerHitHurt.cs:671-677; CAL/Utilities/PlayerUtils.cs:1005-1030 (tool exemption at :1024; whips are summon-class). Whether the dummy's `HeldItem` mirrors what a body holds is UNSETTLED. A pure summoner holding its staff or a tool is safe either way. |
| 20 | Meteor armor makes the Space Gun free | C | **FALSE** | Calamity clears vanilla `spaceGun` and applies mana ×0.33 to "magic guns" (CAL/CalPlayer/CalamityPlayer.cs:5676-5681, :6074-6075). A was right. Moot anyway (row 1). |
| 21 | Platinum set +10% DR in Calamity | A | **TRUE** | CAL/Items/VanillaArmorChanges/PlatinumArmorSetChange.cs:16,25. |
| 22 | Armor bar bill | all (unbudgeted) | **cost** | Platinum = 20 + 30 + 25 = 75 bars per set (rec.py), Gold the same. "All 10 in Platinum/Gold" (A Gate 2) is 750 bars, about 3,000 ore. Nobody budgeted it. |
| 23 | Wall distance rules (Death) | A, B, C | **TRUE** | Distance is the **horizontal distance from the Wall's centre** to its target (CAL/NPCs/VanillaNPCAIOverrides/Bosses/WallOfFleshAI.cs:222-230). Beyond 960 px the speed multiplier rises and the enrage counter fills; beyond 150-130·(1-life) ticks (Death) the Wall enrages at ×3.25 until the target is within 640 px (:232-282). Inside 640 px the multiplier is `1+(d-640)·0.002`, floored at **0.4 at d ≤ 340 px ≈ 21 tiles** (:258-266). The Death boost is up to +4 px/tick beyond 640 px (:286-294). Base is `(2+4·(1-life))·1.1` (:299-304). |
| 24 | A tank can stop / block the Wall | E | **FALSE**, but the useful truth is better | Velocity is set directly and the Wall has noTileCollide (verify_E i2). **What a tank can do:** the Wall targets the nearest *Horrified* player by distance minus `aggro` (DEC/NPC.cs:83723-83745) and only retargets when that target dies or loses Horrified (WallOfFleshAI.cs:356-357). A tank held at ≤21 tiles therefore pins the Wall at the 0.4× floor for the whole fight, and nobody else's distance drives the enrage. The Aerospec melee set adds +300 aggro (CAL/Items/Armor/Aerospec/AerospecHeadMelee.cs:21,44). This is the strongest Wall idea in any plan. |
| 25 | Wall spawn side and despawn | A, B | **TRUE** | `SpawnWOF` walks the spawn point toward the doll's half's world edge until no *player* is within 1,200 px (75 tiles); it clamps 20 tiles from the edge (DEC/NPC.cs:91694-91719). The Wall dies off 180 ticks after its target is dead and no Horrified player remains (WallOfFleshAI.cs:356-371). **Consequence:** the target starts >60 tiles away, so the enrage counter runs from second 0. The tank must walk *toward* the Wall at spawn, not kite. |
| 26 | Wall HP | A, B | **PARTLY / UNSETTLED** | ×2 in Rev/Death (CAL/NPCs/CalamityGlobalNPC.cs:1206-1209), 15% DR (:1056). The Master total is ~28k by vanilla scaling (not re-derived). Levy adds army-strength HP scaling (LEVY/Common/Boss/BossRule.cs:213-242; LevyConfig.cs:42 `BossHpArmyStrength` = 1). |
| 27 | Wall elemental weakness | A, C | **TRUE (DoT only)** | Demons: +Cold, +Sickness, −Heat (CalamityGlobalNPC.cs:1880-1890). The multipliers apply only to debuff DoT (:894-905). Direct hits from fire weapons (Cauldron lava bombs) are not reduced. |
| 28 | Dynamite vs the Wall | E | **TRUE (unnerfed)** | Calamity's ×0.33 explosive resist covers worms and Creepers only, not the Wall (verify_E f1). Levy bodies throw Dynamite as a weapon (LEVY/Common/LevyConstants.Thrown.cs:25), and their blasts do not break tiles (LEVY/Common/Weapons/ThrownBlastGuard.cs). **UNSETTLED:** whether a 5-second-fuse stick lands inside the Wall's small mouth/eye hitboxes, whose vertical position comes from the Underworld's open span, not from the deck. Treat dynamite as an optional bonus only after a frozen-frame check. |

### 1c. Levy body capabilities

| # | Claim | Who | Verdict | Evidence |
|---|---|---|---|---|
| 29 | Calamity dashes do nothing on Levy bodies | A, C | **FALSE** | Levy reads Calamity's `dashID` backing field and dash speed by reflection (LEVY/Common/Compat/Calamity/CalamityDashes.cs:8-57; MovementAbilities.cs:124-142). The Counter Scarf works as a dash, but it is Clothier stock (CAL/NPCs/CalamityGlobalTownNPC.cs:1414-1416), so it needs Skeletron. |
| 30 | Levy has no rogue / stealth support | C | **FALSE** | There is a full stealth-bar policy, stealth strikes and an ambush cycle (LEVY/Common/Weapons/StealthPolicy.cs; SoldierNPC.Ambush.cs; SoldierNPC.Rippers.cs). Rogue is viable. It is still not needed here. |
| 31 | Levy summons are generic proxies | A | **FALSE** | They are the staff's real minion projectiles, driven with the body's dummy as owner. Modded minions are included (LEVY/Common/Weapons/SoldierMinions.cs:6-44). Minion count = `maxMinions` ÷ slot cost (SoldierNPC.Summon.cs:17-23). |
| 32 | Life / Mana Crystals raise body HP / mana | A [?] | **TRUE** | BaseHp 100 + 20 per crystal, capped at 15 crystals and 500 HP (LEVY/Common/LevyConstants.cs:80-87; SoldierRecord.cs:101; RosterSystem.cs:545-565). |
| 33 | Which potions bodies honour | A, B [?] | **PARTLY** | Only Ironskin, Swiftness, Wrath, Rage, Endurance, Regeneration, Magic Power, Mana Regeneration, Ammo Reservation, Archery, Summoning, Well Fed tiers and Thorns are mapped (LEVY/Content/NPCs/SoldierNPC.Damage.cs:330-345). **Obsidian Skin, Heartreach, Featherfall, Gravitation, Spelunker, Shine, Hunter, Battle, Titan, Inferno and Lifeforce do nothing on a body.** |
| 34 | Lava protection on bodies | all assume Obsidian Skin / Lava Charm | **FALSE today** | A body is lava-immune only with Levy's own LavaShot buff (LEVY/Content/Buffs/ProvisionBuffs.cs:73-79). |
| 35 | Accessory slots | A (5), B (6-7?) | **TRUE: 5** | `DummyAccessorySlots = 5` (LEVY/Content/NPCs/SoldierNPC.cs:259). A Master player has 6 pre-Demon Heart. |
| 36 | Wall / bosses target bodies | B (risk 1), C (open question) | **FALSE today** | The first kill of every boss is solo: bodies are never targeted by an undowned boss (LEVY/Common/Targeting/EnemyTargeting.cs:255-259). The Wall additionally needs the Horrified (`gross`) flag, which only real players get. The labs (28 bodies, Wall 4/4) ran with the boss already "downed". This is the #1 builder gap. |

### 1d. Unsettled

- Natural Life Crystal count in a large world (A, B guessed 60-150).
- Ruby supply (it caps crafted crystals and competes with Ruby Hooks).
- The Hungry leash length.
- Exact Wall HP after Master scaling.
- Dynamite fuse versus mouth height.
- Whether a solid-block deck shifts the Wall's mouth Y.
- Guide respawn delay.
- Fledgling Wings source.
- Whether Calamity Adrenaline/Rage tick on bodies.

---

## 2. Scores (1-10; harsh)

| Plan | Survivability (M+D) | Speed | Robust to worldgen | Agent-executability | Fact correctness | Total /50 |
|---|---|---|---|---|---|---|
| **A** 5 mage / 3 summ / 2 rng, no bosses | 5 | 5 | 5 | 6 | 5 | **26** |
| **B** 6 mage / 4 summ, Calamity evil boss + EoW/BoC | 7 | 5 | 5 | 4 | 6 | **27** |
| **C** 2 mel / 3 rng / 3 mage / 2 summ, EoC + EoW/BoC | 5 | 5 | 5 | 3 | 6 | **24** |
| **E** designer: Perforators → Aerialite → hellstone, tank | 5 | 7 | 4 | 5 | 3 | **24** |

### Plan A

- **Fatal flaw:** its headline damage is the Space Gun, which needs a meteorite. In 1.4.4 a meteorite only comes from killing EoW/BoC, and A explicitly skips that boss (row 1).
  - So A's "fallback" (gem staves, free summons, bows) is in fact its only plan, against a ~28k-HP Wall with no wings.
- **Other errors:** it says Levy summons are proxies, that Calamity dashes are dead, and plans an Abyss raid into chests that are locked (rows 9, 29, 31). It also budgets Platinum armor for everyone without counting 750 bars.
- **Credit:** the most executable operations layer of the four (gates, scripts, watchdog, coin banking, Voodoo-over-solid-ground rule). Correct Calamity weapon numbers. Correct Meteor ×0.33.

### Plan B

- **Fatal flaw:** the third leg of its campaign, EoW/BoC for Nightmare/Deathbringer pickaxes, rests on segment drops that Calamity deletes in Rev+ (row 2). The real loot is one bag no body can open (row 3).
  - The leg is also redundant: B's own first boss (Hive Mind / Perforators) already unlocks the Skyfringe Pickaxe (pick 105) through Aerialite (row 6).
  - Result: ~20-30 min and a 50%-lab-win BoC fight spent for nothing.
- **Other errors:** it also believes orbs trigger meteors. It wastes 68 hellstone bars on Imp Staves (21 dmg) when free 22-dmg staves exist.
- **Credit:**
  - The Cauldron (the best pre-Wall Underworld weapon).
  - The summoner cross-class rule with tool exemption, so summoners can be the workers.
  - The Calamity-evil-boss → Aerialite → wings idea.
  - The SpawnWOF side logic and the 3-second despawn.

### Plan C

- **Fatal flaw:** both of its bosses are bought for loot that only exists in a bag:
  - EoC for the Shield of Cthulhu (Expert/Master bag item);
  - EoW/BoC for scales/tissue (row 2) and for the Protolith/Batholith bangles (15 Boss2Material).
  - With one unopenable bag per kill, the bodies get nothing but the flags (Blood Orbs on, meteorite on).
  - EoC is pinned to a night and won 60% in the Death lab.
- **Other errors:** "no rogue/stealth code" and "Counter Scarf no dash" are false. "Meteor makes Space Gun free" is false. The dungeon furniture "grab" relies on the Guardian ignoring bodies, which is a bug, not a strategy.
- **Credit:**
  - **The crafted Life Crystal recipe** (the single most valuable fact in any plan).
  - Crafted mobility for all 10.
  - The Abyss lock.
  - The segment-drop block.
  - "Never two agents in the same 50-tile area".

### Plan E

- **Fatal flaw:** the damage model.
  - Minishark is 4 damage.
  - Demon Bow is impossible in Crimson.
  - The Hellwing Bow is behind a dungeon Shadow Key.
  - Molten Fury is nerfed.
  - The Zerg Potion is gated behind the Slime God.
  - The "tank blocks the Wall" idea is false as stated, and the Crag side is the worse side.
- **Credit:** it has the right skeleton, and is the only plan that names it:
  - early natural-spawn Calamity evil boss → Aerialite (Aerospec, Skyline Wings);
  - an Aerialite pickaxe for hellstone;
  - skip Skeletron;
  - a single front tank.
  - The tank, corrected by code (row 24), is the best Wall tactic in the parliament.
  - Dynamite against the Wall is genuinely unnerfed (row 28).

---

## 3. Synthesized plan

### 3.0 Shape

- **Route:** crafted mobility + crafted crystals [C] → one Calamity evil boss from a natural Tumor/Cyst [B, E] → Aerialite: Skyfringe Pickaxe, Tradewinds, Skyline Wings [E, B] → hellstone for Cauldrons + tank armor [B, E] → a tank-pinned Wall on a 1,200-1,500-tile bridge on the non-dungeon side [E's tank, corrected; A/B/C bridge discipline].
- **Bosses:** only the Hive Mind (Corruption) or the Perforators (Crimson). No EoC, EoW/BoC, Skeletron, Queen Bee, King Slime, Desert Scourge, Crabulon or Slime God.
- **Justification:**
  - Every vanilla pre-Wall boss pays out mainly in bags (row 3) or in flags we don't need.
  - The Calamity evil boss pays out a *world change* (enchanted Aerialite) that bodies can mine without any bag (row 4).

### 3.1 Class split

| ID | Class | Wall role | Prep job |
|---|---|---|---|
| T1 | Melee tank | **The Wall's target**, held at 17-20 tiles | Hellevator lead → hellstone lead |
| T2 | Melee tank | Backup target; Hungry/Leech cleaner | Caves under spawn → hellstone + obsidian |
| M1 "Q" | Mage | DPS, upper deck, calls Wall HP | Quartermaster: base, rooms, herbs, alchemy, crafting, crystal crafting, job board [A, B] |
| M2-M3 | Mage | DPS, upper deck | Deep-cave explore W / E (crystals, rubies, cobwebs, gems, gold) → sky team (Aerialite) |
| M4 | Mage | DPS, lower deck | Surface W + desert (Amber, Mandibles, Palm Wood, cactus) → Voodoo hunter |
| M5 | Mage | DPS, lower deck | Surface E + evil-biome scout (maps orbs, Tumor/Cyst ground) → sky team |
| S1-S2 | Summoner | Minions on Hungry/Leeches; distance spotter (S2) | Hellevator diggers (tools don't trigger the ×0.75 penalty [B]) → bridge |
| S3 | Summoner | Minions; rear upper deck | Jungle (Belladonna ×3 mats, Spores, Pink Gel, Anklet) → Underworld scout (loots a **hell-house Bookcase + Hellforge** to the landing) → bridge |

Why this split:
- 5 mages, because Tradewinds + Cauldron are the two best cheap weapons.
- 3 summoners, because minions keep the Hungry off the casters, and summoners can dig safely.
- 2 tanks, because the target mechanic needs one body always closest, plus a hand-over body.
- No rangers: Minishark 4, Molten Fury nerfed, ammo logistics.
- No rogues: viable in Levy (row 30), but no pre-Wall rogue kit beats Tradewinds/Cauldron without a bag.

### 3.2 Item progression by class and phase

**All times in this plan are hours:minutes of game-run time (1:35 = one hour 35 minutes).**

**P1 (0:00-1:00), no bosses.**
- **Everyone, mobility:**
  - Cloud in a Bottle: 30 Cloud + 2 Feather + Bottle. Quota 330 Cloud + 25 Feather.
  - Aglet: 5 Copper/Tin Bar.
  - Hermes Boots: found, or crafted from 10 Silk (70 cobwebs) + 5 Swiftness. Tanks and mages first.
  - Lucky Horseshoe: 8 Gold Bars, only for the 2 hellevator droppers.
  - One gem hook each, from non-ruby gems.
- **Everyone, HP [C]:** crafted Life Crystals, each 2 Ruby + Healing Potion + 5 stone. Rubies are reserved for crystals; no Ruby Hooks. Crystals go to the lowest-HP body, tanks first.
- **Mages:** Wand of Sparking (craft) → gem staff by ore: Emerald 27 (Tungsten) / Sapphire 25 (Silver) / Ruby or Diamond. Mana Crystals to 100+ from nightly Fallen Stars.
- **Summoners:** Wulfrum Controller (19) / Slime Staff → Sun Spirit or Belladonna (22) → Flinx Fur Coat (+1 minion; 10 Silk + 8 Flinx Fur + 8 Gold) for S1. Snapthorn or Leather Whip as sidearm.
- **Tanks:** Gold/Platinum Broadsword or Wooden Boomerang; Tungsten/Silver → Gold/Platinum armor (Platinum preferred: +10% DR). Armor bar priority: tanks > mages > summoners. Not everyone gets Platinum.

**P2 (1:00-1:35), evil boss.** No new gear. The kill flips Aerialite.

**P3 (1:35-2:45), Aerialite and hellstone.** Aerialite priority list:
1. Skyfringe Pickaxe ×2 (30 bars), for T1/T2.
2. Tradewinds ×5 (50 bars, at the Bookcase).
3. Skyline Wings: T1, T2, then mages (10 bars + 5 Feather each).
4. Starfury ×2 for the tanks (7 bars + 10 stars).
5. Harpy Ring for T1.
6. Aerospec melee set for T1 (45 bars, +300 aggro) only if ore keeps flowing.

Hellstone (Skyfringe, Hellforge at the landing) priority list:
1. Cauldron ×5 (40 bars + 5 Lava Buckets + 100 Obsidian + 100 Ash).
2. Molten set for T1 (45 bars).
3. Fiery Greatsword for T2 (20 bars) if spare.

Totals: about 105 bars, which is 315 Hellstone + 105 Obsidian.

**Wall loadouts:**

| Role | Weapons | Armor | Accessories (5) |
|---|---|---|---|
| Mage | Cauldron first, Tradewinds second | Metal | Wings, boots, Cloud, Band of Regeneration, Aglet/Anklet |
| Summoner | 22-dmg staff; whip sidearm | Flinx Coat + metal | Wings if spare, else boots / Cloud / Aglet / Anklet / Regen |
| T1 | Starfury | Molten (or Platinum) | Wings, Hermes, Cloud, Harpy Ring, Band of Regeneration |

Warding reforges only if a Goblin Army happened.

### 3.3 Bosses

**One boss: Hive Mind (Corruption) or Perforators (Crimson).**
- **Where:** arena of 3 rows × 60 platforms on evil ground [B]; the boss despawns outside its biome.
- **Summon:** wait for a natural Tumor/Cyst. Its spawn chance is 0.5 pre-Hardmode (verify_E a3). Kill it.
- **Lab:** 100% in Master+Death with 22-24 bodies (scratchpad/hm_tab.md). With 10 bodies, expect a longer fight.
- **Perforators specifically:** the Hive has 99.9% DR while ≥2 worms live (verify_E e3), and Levy is weak on worms. So focus the worms, keep 20 tiles' distance, and drink potions at 50%.
- **Rejected alternatives:** EoW/BoC (bag-only scales, and BoC won 50% in the Rev lab), EoC (bag-only Shield, 60% in Death), Skeletron (Counter Scarf works now, row 29, but costs a dungeon night). Skeletron is the one optional add if the dungeon is within ~1,000 tiles and G2 is green early: Counter Scarf ×10 from the Clothier, Cobalt Shield, Abyss unlock.

### 3.4 Gates

**G0 (T+0:20):**
- ≥6 valid NPC rooms (housing query), Merchant in.
- Workbench, Furnace, Anvil, Loom, Sawmill, placed Bottle.
- Every body has a pickaxe, 200 torches, 100 rope.
- Hellevator started.

**G1 (T+1:00, hard cap 1:15): evil-boss go.**
- HP avg ≥220, min 180; tanks ≥260.
- Every mage has a gem staff and ≥80 mana; every summoner has a ≥19-dmg staff.
- Armor ≥ Silver/Tungsten on all, Gold/Platinum on tanks.
- ≥7 Cloud in a Bottle, ≥5 Hermes.
- Per body: 10 Lesser Healing, 2 Ironskin, 2 Regeneration.
- Arena built.

**G2 (T+1:40):**
- Boss dead (the "sky glittering" message).
- ≥1 Skyfringe Pickaxe.
- Hellevator done.
- Bookcase + Hellforge + stash chest at the landing.
- HP avg ≥280.

**G3 (T+2:45): Wall go/no-go.**
- HP: avg ≥320, min 260; T1 ≥380 HP with ≥30 defense after Ironskin.
- Weapons: ≥3 Cauldrons (target 5) + 5 Tradewinds.
- Wings: ≥4 Skyline Wings (T1, T2 first).
- Bridge: ≥1,200 tiles (target 1,500), two decks.
- Dolls: 2 banked; Guide alive.
- Per body: 10 Healing, Ironskin, Regeneration, Swiftness, Endurance (if Armored Cavefish), Wrath/Rage, and the class potion.
- Coins banked (carry <5 gold).
- **Probe rule [B]:** if past T+3:00 and only DPS is short, go anyway.

### 3.5 The Wall fight

**Arena**
- **Side:** the non-dungeon side of the Underworld (the Crag is on the dungeon side, row 12).
- **Bridge:** start ≥150 tiles from the world edge and run toward the centre.
- **Decks:** lower deck of platforms ~15-20 tiles above lava; upper deck 9 tiles higher; ceiling cleared ≥14 tiles above the upper deck.
- **Stations:** campfire every 80 tiles; Heart Lanterns on the first 300 tiles if crystals are spare (station buffs are honoured: LEVY/Common/Systems/StationBuffSystem.cs).
- **Beds:** a bed room at about 50% of the length.

**Summon**
1. Q throws the doll into lava at the outer end.
2. The team waits 40-60 tiles inward. The Wall spawns ≥75 tiles from them, on the edge side (row 25).
3. **At spawn nobody kites.** T1 walks toward the Wall until 18 tiles from its centre. The enrage counter (2.5 s at full HP) runs while T1 is past 60 tiles.

**Positions** (horizontal tiles from the Wall's centre; the Wall slows to its 0.4 floor at ≤21, row 23):

| Body | Distance | Notes |
|---|---|---|
| T1 | 17-20, lower deck | `focus` Hungry > mouth; `retreat_HP` 50% |
| T2 | 22-26, upper deck | Leeches / Hungry |
| M1-M5 | 28-38, split across both decks | `focus` the Wall |
| S1-S3 | 32-40, rear | Minions default (Hungry/Leeches) |

- **Nobody past 40.** If T1 dies, the Wall retargets the nearest body, and that body must already be inside the slow band.
- **Expected speed** at a 0.4× pin: 0.88 px/tick at full HP up to 2.6 px/tick near death (3.3 → 9.9 tiles/s).
- **Expected length:** a 100-140 s fight covers ~650-950 tiles, so 1,200 tiles is about 1.5× margin.

**Calls**
- Q calls Wall HP every 10 s.
- S2 calls distance ("T1 PAST 21", "ANY PAST 40").
- **Hand-over:** when T1 reaches 50% HP, T2 first steps to 19 tiles, then T1 drops back to 26 and drinks.
- **66% / 33%:** potion check.
- **40%:** the eyes detach in Death and fire without line of sight (WallOfFleshAI.cs:709-712, :859). Spread across both decks and take a frozen-frame look.
- **Optional dynamite opener [E]:** only if the frame at second 5 shows the mouth hitbox at deck height. Bodies lob at T1's spot, and the Wall walks onto the fuses.

**Wipe** [A/B/C]
- The Wall despawns 3 s after its target dies with no Horrified player left. Coins are banked.
- Debrief by cause:
  - Enrage seen → T1 tighter (16-18).
  - Laser deaths → spread decks.
  - Out of DPS → more Cauldrons, bridge +500.
- Re-summon when the Guide has respawned.

### 3.6 Contingencies

- **Evil boss fails twice:** fall back to A's no-boss route.
  - Weapons: gem staves + Frost Bolt (Bookcase from hell) + 22-dmg staves. Mobility: crafted.
  - Bridge 2,000; tank pin unchanged. First attempt ≈ T+2:30 as a probe.
- **Aerialite scarce** (few islands): skip wings and the Aerospec set. Priority becomes Skyfringe → Tradewinds ×5 → wings for the tanks only. Aero Slimes in the sky are the top-up source.
- **No sky islands reachable:** Cloud comes only from islands, so Cloud in a Bottle goes to tanks/mages from chest finds. Hermes + Aglet + Anklet carry mobility.
- **Few rubies:** HP gates −40; Regeneration + Band of Regeneration + Heart Lanterns.
- **Goblin Army** (orb smashing is not planned, so only if it happens): Tinkerer → Warding reforges on T1/T2, Lightning Boots.
- **Blood Moon:** sealed rooms; nobody on the surface.
- **Guide dies:** keep a spare valid room.
- **Accidental Wall:** fight if the bridge is ≥800 tiles and G2 is met, else let everyone in the Underworld leave or die cheaply.
- **Deaths in hell:** stash chest at the landing; ≤5 gold carried.
- **Crimson world:** Perforators. Corruption: Hive Mind. Same plan either way.

### 3.7 Time estimate

| Milestone | Median | Bad case |
|---|---|---|
| Evil boss dead | T+1:30 | T+1:50 |
| G3 / first Wall attempt | T+2:45 | T+3:15 |
| Kill | ~T+3:00 | ~T+3:45 (one retry + Guide wait) |

The no-boss fallback gives a first attempt ~T+2:30 with a lower first-try win rate.

---

## 4. Levy body gaps the plans revealed (for the builders)

What a player can do that the code says a body cannot, today.

| # | Gap | Evidence | Who needs it |
|---|---|---|---|
| **G1** | **Undowned bosses never target bodies** ("first kill is always solo"). The Wall's retarget additionally requires the Horrified flag (`gross`), which only real players get in `Player.Update`. The 28-body Wall lab only worked because the boss counted as downed. | LEVY/Common/Targeting/EnemyTargeting.cs:255-259; CAL WallOfFleshAI.cs:356-357; DEC/NPC.cs:83723 | Every plan; the run is impossible without it. |
| **G2** | **Natural enemy spawning is player-centric** (`spawnInfo.Player`). Nothing spawns around a lone body: harpies (feathers), Aero Slimes, Voodoo Demons (dolls), Hive Tumor / Perforator Cyst, Blood Moon mobs. | CAL HiveTumor.cs:95; AeroSlime.cs:57 | All plans. |
| G3 | `SpawnWOF` placement, Horrified / Tongue (leaving the Underworld kills a player), and similar world checks (Dungeon Guardian, Acid Rain sea trigger, Goblin Army HP check, town-NPC move-in conditions read from player inventories / max HP) only see `Main.player`. | DEC/NPC.cs:91706-91714; DEC/Main.cs:83768 | A, B, C bases; Wall parity. |
| G4 | **Body biome flags mirror the commander** (BiomeMirror), not the body's own position. This breaks the Cauldron's ×0.2 mana in the Underworld, the evil-boss despawn check (ZoneCrimson / ZoneCorrupt), Searing Lava and Crag rules. | LEVY/Common/Targeting/BiomeMirror.cs header; CAL TheCauldron.cs:49-53 | B, synthesized. |
| G5 | **Lava protection:** only Levy's LavaShot buff sets `npc.lavaImmune`. Obsidian Skin Potion, Lava Charm, Obsidian Skull / Rose and Molten's 300 lava frames are not mapped. | LEVY/Content/Buffs/ProvisionBuffs.cs:73-79 | All Underworld work. |
| G6 | **Potion coverage:** ~13 buffs are hand-mapped. Missing: Obsidian Skin, Heartreach, Featherfall, Gravitation, Spelunker, Shine, Night Owl, Hunter, Battle, Titan, Inferno, Lifeforce, Gills, Calamity potions. | LEVY/Content/NPCs/SoldierNPC.Damage.cs:330-345 | All. |
| G7 | **Treasure bags:** one drops per kill (vanilla instancing is per player) and bodies cannot open bags. Shield of Cthulhu, Demon Heart, all Hive / Perforator loot and EoW/BoC scales are lost. | LEVY/Content/NPCs/SoldierNPC.Brain.cs:2437 | C (EoC), B (scales). |
| G8 | **Accessory slots capped at 5**; a Master player has 6 (+1 Demon Heart). | LEVY/Content/NPCs/SoldierNPC.cs:259 | All loadouts. |
| G9 | **Levy boss-HP scaling by army strength** (default on) inflates the Wall beyond what a 10-player Master run would face. It needs a "players" mode or vanilla multiplayer scaling. | LEVY/Common/Boss/BossRule.cs:213-242; LevyConfig.cs:42 | Wall DPS math. |
| G10 | **No fishing:** no bobber / pole logic exists. A's potion fisher (Armored Cavefish → Endurance, Lardfish → Summoning, Specular → Wormhole) is impossible. | grep of LEVY: no fishing code | A, B. |
| G11 | **Mana pool ownership** for holdouts: plain holdouts "fire from the commander's mana pool" (comment). Bodies need their own pool for the Cauldron / Tradewinds economy. | LEVY/Common/Weapons/ModShotKinds.cs:51-53 | B, synthesized. |
| G12 | **Aggro:** with bodies outside `Main.player`, `Player.aggro` (Aerospec melee +300) cannot steer the Wall's target choice. Needed for the tank role to be robust. | DEC/NPC.cs:83737 (`num -= aggro`) | E, synthesized. |
| G13 | **Fuse-lead aim:** a thrown slow-fuse explosive aimed at a slowly moving target should be thrown at the predicted point. The blast-tile guard already exists. | LEVY/Common/Weapons/ThrownBlastGuard.cs | E (dynamite). |
| G14 | **Summoner penalty source** (UNSETTLED): Calamity reads `Player.HeldItem` of the minion's owner, i.e. the dummy. Verify it reflects what the body holds (staff / tool / whip) so worker-summoners keep full damage. | CAL PlayerUtils.cs:1005-1030 | B, synthesized. |
| G15 | **Calamity player-side systems** (Adrenaline, Rage, Calamity on-hit procs: bangles, Spirit Glyph, Aerospec feathers): unverified on bodies. | — | B, C, synthesized (Aerospec). |

Gaps that the plans *feared* but Levy already covers:
- Calamity dashes (CalamityDashes.cs).
- Rogue stealth (StealthPolicy.cs).
- Real minions (SoldierMinions.cs).
- Channel holdouts incl. The Cauldron (ModShotKinds.cs:62).
- Life / Mana Crystals (RosterSystem.cs).
- Campfire / Heart Lantern station buffs (StationBuffSystem.cs).
- Dynamite throwing without tile damage (ThrownBlastGuard.cs).
