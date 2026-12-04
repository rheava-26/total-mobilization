# Plan E, round 2: Eve's corrections, checked against the Calamity 2.2.2 code (2026-12-04)

Source: calcode/src (CalamityMod decompile) and calcode/vanilla. Line refs are decompiled-file lines.

## She was right
- **Aero Slimes drop 10-26 Aerialite Ore, every kill** (AeroSlime.cs:106, `Add(AerialiteOre, 1, 10, 26)`). They spawn in the sky layer once Hive Mind or Perforators is down (SpawnChance: `SpawnCondition.Sky.Chance * 0.2`, 75 HP, 18 contact). This removes the judge's "Aerialite supply = cloud tiles" bottleneck and makes Aerialite a farm, not a dig.
- **Blood Orbs make potions without herb farms** (RecipeSystem.AddBloodOrbPotionRecipes, Bottled Water + orbs at an Alchemy Table):
  - 5 orbs: Wormhole, Teleportation, Swiftness, Featherfall, Shine, Invisibility, Night Owl, Hunter, Trapsight, Thorns, Ironskin, Regeneration, Titan, Ammo Reservation, Gills, Water Walking, Flipper, Builder, Mining, Fishing, Crate, Sonar, Recall, Lesser Luck, and more.
  - 10 orbs: Archery, Gravitation, Spelunker, **Battle**, Calming, Magic Power, Mana Regeneration, Warmth, **Obsidian Skin**, Potion of Return, Luck, Biome Sight.
  - 15 orbs: Wrath, Rage, **Endurance, Lifeforce, Heartreach**, Summoning, Inferno, Greater Luck.
- **Repeatable Blood Moons:** Bloody Tear = 10 Blood Orbs + 3 copper/tin bars at an anvil (RecipeSystem.cs:1009). One Blood Moon's orbs buy the next one. Orbs drop from Blood Moon enemies (CalamityGlobalNPC.cs:7377-7381, e.g. 3-6 per kill from some) and Gorecodile.
- **Trinket of Chi** is in Calamity's surface shrine chest (UndergroundShrines.cs:909, FillSurfaceShrineChest). It gives damage reduction and regen, and teammates near the wearer regenerate too.
- **Demon Bow → Tendon Bow** in a Crimson world (her correction). Calamity: Tendon Bow 17 damage vs Demon Bow 12. Jester's Arrows pierce the Hungry.
- **The Wall tank** (already conceded): in front, nearest Horrified target, within 640 px → the Wall moves at its slowest (0.4x).
- **Times are hours.** The synthesized plan's 1:00-1:35 and ~3:00 were always hours:minutes; the doc now says so.
- **Goblin Tinkerer sells the Grappling Hook** (vanilla shop), so a natural Goblin Army is a hook source too (not yet checked in code).

## Still wrong, or needs a detour
- **Zerg Potion needs 2 Purified Gel in both recipes** (ZergPotion.cs:40-46; the orb recipe is 5 Blood Orbs + 2 Purified Gel). Purified Gel only drops from The Slime God. Without that boss, **Battle Potion (10 orbs)** is the spawn booster.
- **The Affliction** is a late accessory (PureGreen rarity), not pre-Wall.
- **Obsidian and Obsidian Brick are NOT blast-proof**, and nor are platforms or Hellstone Brick. Before Hardmode only raw **Hellstone (58)** and **Meteorite (37)** resist explosions, plus Hellforges in the Underworld, dungeon bricks and chests (Projectile.CanExplodeTile). Both raw blocks burn on touch (TileID.Sets.TouchDamageHot), so the builders need an Obsidian Skull or Obsidian Skin.
- **Minishark is 4 damage** in Calamity (CalamityGlobalItemTweaks.cs:155). The Cauldron (her own alternative) is the better Wall weapon.
- **Lab Turret** needs Mysterious Circuitry 14 + Dubious Plating 20 + Draedon arsenal tier 1 (LabTurret.cs:28-30). Plausible before the Wall, but the schematic chain is not traced.
