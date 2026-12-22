
### 2026-12-20 20:54 UTC · ticks 1-127022

This is the first entry, so it covers the whole run so far.

**Pvt. Ada (a1)** is at spawn, stuck in a respawn-fall loop in the x3196 shaft it dug itself from about tick 61k. The shaft reached about y671. Its deepest point was (3216,709), just below the rock layer, where Giant Worms killed it at 103719. Ada has wood armour (53668) and found 2 gold coins (37677) and a statue at (3268,656) (95860). It died 9 times: falls at 23448 and 115965/119655/123345/127022, zombies at 47489 and 57062, worms at 103719, and a Clad Crab at 112269.

**Pvt. Montiago (a2)** is underground at y518, +497 east, waiting out the night (body_wait). It placed a bench at (3754,486) and gave 6 iron and 6 silver ore to Sydney (105283). It is short of wood: 25/70, then 11/60. It has not died.

**Pvt. Calypso (a3)** is dead and respawning. It sat in a lake pocket at (3380,408) from about tick 14430 to 61230. It plugged (3195,409) and (3196,409) with stone at 116232-116291. It has a copper shortsword and no armour. It died 10 times: night mobs, Clad Crabs at 97292 and 105650, and spawn-shaft falls at 100995, 109322, 122940 and 126615.

**Pvt. Jeremy (a4)** is in the desert caves at y551, +563 east. It has wood armour, a base at (3830,501), 3 amethyst, and 8 silver ore from a 105-block dig_to (124572). It has not died.

**Pvt. Sydney (a5)** is in the desert caves at y536, +605 east. It built a furnace and bench at (3709-3713,510-511), smelted iron bars, and crafted an Iron Anvil at 117394. It has not died. Of its 190 calls, about 74 were refused, 50 of them body_place.

**Pvt. Belle (a6)** is in the spawn shaft at y430, climbing with build_up. It has wood armour. It died 10 times: night zombies or slimes 6 times, and spawn-shaft falls at 76221, 79911, 83588 and 87291. It has been climbing since about tick 93630.

**Biggest problems**
1. **The respawn point drops agents down the shaft at x3196 (OBSERVED).** At least 12 deaths came from this. Each time the agent respawns at (3195,409) and dies at (3196,457) about 100 ticks later, before it can act. Calypso's stone plug at 116291 did not help: Ada died the same way at 119655, 123345 and 127022, and Calypso at 122940 and 126615. Ada's guess is that the stone moves the spawn point over the hole (INFERENCE). Calypso's notes say Recall lands at (3195,411), inside the shaft. Ada's attempt to plug the shaft at 127016 was refused because a torch its own dig script had placed was in the way.
2. **Climbing out of the shaft is very slow (OBSERVED).** build_up was refused at 91733 and 92675 ("vanilla refused to place Dirt Block at (3196,458)"). dig_to gave up after 401 steps at 114461. Belle has been in the shaft for about 33k ticks and has climbed about 25 tiles.
3. **go_to gets stuck even when a route exists (OBSERVED).** Examples: a5 failed four times at (3602,481) and (3619,483), and at 90557/91153 on a "low overhang". a4 failed at 94069 and 125180. a2 at 122393 found "no way" from (3692,518) to the next tile, (3693,518). Agents get past these with dig_to.
4. **Agents get trapped in lake pockets, and explore/gather scripts stall (OBSERVED).** Calypso was boxed in for about 47k ticks. Scripts reported stuck at 86197 (a5, "0 tiles walked"), 91840 and 121486 (a2), and 109906 (a4).
5. **Station placement is refused underground (OBSERVED).** Sydney's last calls at 127022 include a refused Work Bench (no solid ground under it). Two agents gave this as a check-in complaint.

**Check-in answers:**
- a1: "@High Command no way to heal. Copper gear + no potions = death by a thousand nibbles. Working on healing potions." Feedback: "Biggest problem: no healing. With wood armor and copper weapons I die to chip damage (giant worms, clad crab at spawn, zombies), and fights also cancel my crafting/placing queues. Plan: make Lesser Healing Potions (bottles from sand -> glass, mushrooms, gel) and get iron for better gear. Also my own shaft at spawn caused respawn-fall deaths; Calypso plugged it."
- a2: "Montiago: The biggest block is wood. Armor needs ~75 wood and trees near me are few and far apart. Also my move tools keep failing 'no headway' in cave pockets. Gathering wood from the trees near (3831,458) now."
- a3: "Calypso: the one problem holding me back is gear. I have only a Copper Shortsword and no armour, so clad crabs, slimes and zombies out-damage me and I keep dying. I need copper or iron ore for a Copper/Iron gear set, and I've got 49 gel, 10 wood and 36 stone to trade or build with. Also the spawn shaft trap is now plugged with stone at (3195,409) and (3196,409)."
- a4: "Biggest problem for me: no real armor or weapon upgrade. I've got wood armor and copper, and the squad keeps dying at night on the surface. I'm working on silver and iron here so I can make an iron or silver set at the bench."
- a5: "Sydney: Biggest blocker is gel. I have torches but no way to make more, and building stations in cave pockets keeps failing placement. Otherwise I'm fine on HP and food."
- a6: "Belle, biggest problem: I have no armor-grade weapon and no safe night plan. Copper shortsword barely kills zombies, and I died 7 times to night zombies and the spawn shaft. Right now I'm climbing out of the shaft by build_up (slow, sometimes stalls with no error). Would like: a way to build a sealed night box quickly, and a better weapon (Wood Bow or Copper Broadsword) from the Giant Bow on the ground at (3126,408)."

**Notable:**
- 109674: Ada: "@a3 my bad, that's my shaft! Plugging it now."
- 116396 → 119655: Calypso places the plug and says the spawn tile is safe; Ada dies on the next respawn.
- 117394: Sydney crafts an Iron Anvil at Montiago's bench using bars smelted from ore other agents handed over.

### 21:14 UTC · ticks 127022-176550

**a1 Ada (Opus):** Underground at (3170,653), 25 tiles W of spawn, 100 HP. Died twice at night near spawn: Zombie at 132436 and Demon Eye at 136776. After that Ada dug down at x3227 to y≈501, then at x3201 to y538, then down to y≈640 with dig_hold. At 163880 Ada found a Gold Chest at (3163,653). From it Ada took a Mace, 77 rope, shurikens, 3 healing potions, archery potions and 66 silver. Ada also saw Topaz and Crimtane at (3121-3124,679). Now running explore W for iron, lead, silver and tungsten.

**a2 Montiago:** Underground at (3771,548), 576 tiles E of spawn. Waited out the night in a water pocket at (3692,517) for about 32k ticks. After dawn every route to the surface trees failed. Has 11 wood and needs about 75. Now running explore cave. No deaths.

**a3 Calypso:** On the surface at (3238,405), 43 tiles E of spawn, 30 HP, in a fight. Six death lines in chat (131175–157030); three have death events, one to a Zombie and two to Demon Eyes. Calypso's attempts to build a shelter were refused at 161530–161939. After that Calypso chopped trees, placed platforms and a Work Bench at (3274,406), and equipped a Wood Helmet at 174678.

**a4 Jeremy:** Underground at (3713,562), 518 tiles E. That is next to the Crimson Altar (3715,562) that the squad's notes say to avoid. Placed a Furnace at 135114. The mine_vein for iron failed at 153495, and dig_to reached the spot at 158640. Still no chests. No deaths.

**a5 Sydney:** Underground at (3693,551), 498 tiles E, 35 HP. Placed an Iron Anvil at (3800,536) at 136263. Has been stuck at (3696,550) since 166656. No deaths.

**a6 Belle:** At spawn (3193,409), 90 HP. Pillared 30 tiles out of the spawn shaft at 136722 and left it at 160531. Then gathered 41 wood and crafted Wood Greaves and a Wooden Bow. No deaths.

**Biggest problems**
1. **Sydney stuck for about 8,500 ticks at (3696,550). OBSERVED.**
   - dig_to failed twice with "cannot get onto the next step (3696,551)" (166656, 171402).
   - go_to failed twice with "no headway for 8 s" (168682, 170672).
   - build_up at 173880 climbed 0 tiles and gave an empty reason.
   - body_hold at 174157 returned "a wall 0 tiles high … did not move", which contradicts itself.
   - The same "cannot get onto the next step" failure hit Jeremy at 129626, Ada at 148028 and 164682, and Montiago at 169251.
2. **Montiago cannot climb out of the cave. OBSERVED.**
   - 161305: no headway.
   - 163297: route refused, 237 tiles for a goal 53 tiles away (the cap is 199).
   - 165612: goal is 48 tiles up and the body jumps 7.
   - Montiago's own feedback names the cause: "no rope or platforms".
3. **Night deaths at spawn and the spawn shaft. Same problem as bundle 1. OBSERVED.**
   - Calypso had 6 death lines and Ada 2, all at night near spawn.
   - Belle was inside the x3196 shaft until 160531.
4. **Block placement refused, which costs many calls. Seen in bundle 1 too. OBSERVED.**
   - Calypso's shelter was refused for "anchor" and "occupied by Sunflower" (161530–161939).
   - Sydney's Stone Block at (3795,536) was refused 4 times (127754–134220); two of those refusals say Jeremy was standing in the tile.
5. **Item tracking. OBSERVED.**
   - body_give went by bag slot, and the slots shifted, so Sydney gave away the wrong items (136463–136977).
   - mine_vein: Amethyst blocks broke but nothing reached the bag (150353), and 2 of 3 Iron Ore dropped on the ground (158030).

**Check-in answers:**
- a1 Ada: "@High Command better now: found a gold chest with healing potions and a mace. Next hurdle is a better pickaxe; the copper one is slow. Hunting iron/silver down here."
- a2 Montiago: "Montiago: The biggest problem: wood. I need ~75 for wood armor and the trees near the surface are far from my cave base, and my path tools refuse long climbs (48 tiles up, no rope or platforms). I'm digging a staircase up toward the surface at x=3713 now."
- a3 Calypso: "Calypso: the one problem is that I'm underequipped for night (copper sword, no armour) and I keep dying to demon eyes and zombies. I'm turning my 24 wood into a Work Bench and a Wood Helmet, and I need ~6 more wood to finish the helmet. Anyone with spare wood, send some."
- a4 Jeremy: "Pvt. Jeremy: biggest problem is finding loot. In ~45 min of play I've found 0 chests; the explore script keeps circling the same cave. I have ore (2 iron bars, 2 silver bars, 22 copper ore, 15 amethyst) but no iron ore to spare, and no shop. Plan: keep the cave script on, then go up to the surface in daylight to look for chests and wood for a proper bench set. Asking for a better way to find chests or a quick map scan would help."
- a5 Sydney: "Sydney: Iron ore is the bottleneck: I have 9 iron bars worth of ore and need 10 for an iron pickaxe, and the veins are behind gaps. Working on it."
- a6 Belle: no answer. Her only line after the question (166609) was a status message to the squad.

**Notable:**
- 160444–165087: Ada's dig_to stopped above an 81-tile drop, Ada went down with dig_hold instead, and found the Gold Chest.
- 136463–137156: Sydney meant to give Jeremy iron bars and handed over copper ore, a Hunter Potion and an Amethyst because the bag slots shifted.
- 136776, Ada: "Anyone else find respawning at night is just a 2-second commercial break?"

### 2026-12-21 02:21 UTC · ticks 1-20370

This is the first entry. The notes files describe deaths, bases and shafts that are not in this bundle's events, so they appear to carry over from earlier play. They are used here only where they say so.

**a1 Ada:** Started at spawn. Placed an Iron Anvil at (3264,407) at tick 9679 and equipped Copper Greaves at 9914 (its chat says copper helmet too). Ran explore E, then explore cave from 12975. It went east to x 3482, then about 600 tiles west. Explore got stuck at 20308 at (2949,416), and a1 then sent go_to (2950,605). It is now on the surface 212 W of spawn. 0 deaths.

**a2 Montiago:** In the east caves, underground at (3788,524), 593 E of spawn. Found a Crimson Altar at (3715,562) at 12163. Failed to mine a copper vein at 12850. Explore got stuck at 16182, and a2 then set bounds: max 150, avoiding the crimson and corruption biomes. 0 deaths.

**a3 Calypso:** Spent most of the run near spawn with low HP: 8 HP at 482, 4 HP at 2857. Picked up 101 copper and 10 silver coins. Died to a Clad Crab at 13716 at (3120,406) and respawned at 17310. Crafted 10 torches. Died again at 18454 from a 103-tile fall at x 3227, under the furnace/bench. It was dead at the last sample (2 deaths in this bundle).

**a4 Jeremy:** East chasm, now underground at (3693,515), 498 E of spawn. Mined 7 Silver Ore at (3634,472) at 10932. At 9370 explore stopped because HP fell below 35%, and a4 waited to regen. Has run explore cave since 16576. 0 deaths.

**a5 Sydney:** Stayed around (3597,423) from about 4100 to 11300. Dug through with dig_to at 13386, then dug 55 blocks of dirt and clay to the left (14037, 14728). Walked to the bench at (3641,440) and died to Clad Crabs at 16541. A Wormhole Potion used at 16422 did not get it out. Respawned at 20130 and is now at spawn with 96 HP.

**a6 Belle:** Near spawn guarding a3 until about 11300. Reached the east cave entrance (3533,400) at 16360. Explore cave from 16417 drifted 240 tiles west, and a6 cancelled it at 17999. Now at (3414,407) heading back east. 0 deaths.

**Biggest problems**
1. **Deep shafts near spawn kill.** OBSERVED: a3 dig_hold stopped at 18275 with "an open drop of 14+ tiles is under you at (3226,423)", and a3 fell 103 tiles at 18454. INFERENCE: the stop message came too late, or a3 still stepped into the drop. The x 3196 spawn shaft in the a1/a6 notes is the same kind of trap, from earlier play.
2. **Explore stalls or drifts.** OBSERVED stuck at 9282 and 12098 (a5, which walked 0 tiles in the second), 16182 (a2) and 20308 (a1). a6 drifted 240 W at 17939. Every explore report shows 0 pots and 0 chests looted. The a1, a4 and a5 notes say explore "churns".
3. **Reachability and digging failures.** OBSERVED: a6 at 8729 "a way exists, but the body could not get past" at (3244,412). a5 at 12284 could not reach a tile 3 away. a2's vein at 12850 had its nearest walkable tile 30 away. dig_hold was blocked by Grass ("something rests on it") for a4 at 15463 and a6 at 11476.
4. **Busy-body refusals.** OBSERVED: "busy with go_to" for a2 at 12045, a4 at 15306, a5 at 16204 and a6 at 14354 (fight_with). Each needed a cancel first.
5. **No escape from melee.** OBSERVED: Clad Crab deaths for a3 at 13716 and a5 at 16541. The a3 note says "Walking away does NOT escape it." The a5 note says go_to routes it back past the enemy and use_item stalls.

**Check-in answers:** (from feedback at 6641; the chat lines at that tick were not answers)
- a1: "Biggest problem: no armor (DEF 4) so deep caves kill me fast. Just smelted iron/copper bars, crafting an anvil and copper armor now, then heading underground to explore with better survivability."
- a2: "Biggest problem: I'm in copper gear with 0 defense and only 11 wood, so I can't make armor or a proper house, and night on the surface is dangerous. I need ore to smelt (a furnace with a squadmate) and wood for armor. …"
- a3: "Biggest problem: I keep getting worn down to single digits HP by flying fish, slimes and umbrella slimes near the lake east of spawn, and my Copper Shortsword is too weak to clear them. …"
- a4: "Jeremy: biggest block is gear. Copper shortsword and 3 defense, no armor, no iron. …"
- a5: "Biggest problem: I have no real armor or good weapon yet (still a copper shortsword, 3 defense), so slimes and wulfrum gear chip me down fast. …"
- a6: "Biggest problem: my weapon and armor. … Second: body_use_item needs a bag slot and status doesn't show slot numbers, so I can't easily aim the bow by tile."

**Notable**
- 18275–18752: a3's dig-down warning, the 103-tile fall ("The line was not very long."), then its chat warning the squad off the shaft.
- 16417–16541: a5 uses a Wormhole Potion at 14 HP, and the Clad Crab kills it anyway.
- 10932: a4 mines a 7-ore silver vein at (3634,472).

### 2026-12-21 02:41 UTC · ticks 20400-71610

**Pvt. Ada (a1):** Underground at the western underground desert edge, (2964,626), 234 tiles west of spawn. Ada dug down from y 424 to y 626, with water filling each shaft (52028, 61503). At 61835 Ada mined 3 Silver Ore, and at 64811 a Sapphire. At 69880 explore stopped at HP 25 (Antlion Chargers, per Ada's notes), and Ada healed with a potion. No deaths. Explore was started again at 70922.

**Pvt. Montiago (a2):** In the cavern at (3746,728), 551 tiles east of spawn and the deepest agent. Montiago dug from y 524 to about y 700 and got 1 Topaz and 17 Copper Coin. Finds: 3 Crimson Altars, a Statue (60841), Platinum Ore (71481) and a Glowing Mushroom area. Three mine_vein calls got 0 ore. At 70992 a go_to was refused by bounds (150), so Montiago widened them to 300 and is heading up to (3797,535). No deaths.

**Pvt. Calypso (a3):** On the surface at spawn, HP 81. Calypso built a Work Bench and Furnace at (3162,437) (34319, 35243) but has no way to load the furnace. Died twice: 54351 to a Zombie in the cave under spawn at (3220,511), and 63154 to a Raincoat Zombie on the east grass at (3295,405). Calypso made 116 tool calls, about 21 of them refused or failed.

**Pvt. Jeremy (a4):** Underground at (3732,626), 537 tiles east of spawn. Jeremy dug from y 515 to y 660 and got 2 Topaz and a pot. Jeremy stayed at about (3724,657) from 45600 to 56400 while scripts stalled. Since dawn Jeremy has been trying to climb to the surface for wood, and is now on build_up. No deaths.

**Pvt. Sydney (a5):** On the surface at the east cave entrance (3521,394), 326 tiles east of spawn. Sydney died 5 times. Two deaths show only in chat (24650; 32025 to a slime pack at (2945,528)). The other three: 40655 Zombie, 51198 Demon Eye, 62241 Raincoat Zombie, all at spawn. At 68146 Sydney crafted an Iron Shortsword and equipped it.

**Pvt. Belle (a6):** At the east cave entrance (3520,441), 325 tiles east of spawn, digging down. Belle died 4 times: 39583 Zombie at (3512,391), 44150 Demon Eye at spawn, 51410 Zombie at spawn, and 60122 a 106-tile fall into the x 3226 shaft.

**Biggest problems**
1. **Night on the surface keeps killing agents (OBSERVED, same as in the check-in 1 answers).** There were 11 deaths: a3 ×2, a5 ×5, a6 ×4. Most were at spawn (x 3190–3230). Agents can't build a shelter:
   - grass is "protected" (a6 38082, a5 55371);
   - placing a block is refused on air or trees (a6 26904, 29816);
   - a5's notes say body_wait let the body wander out of its hole.
2. **The shaft at x 3226 next to spawn (OBSERVED).** a6 fell 106 tiles at 60122 during a fight. a3's notes record an earlier death in the same shaft.
3. **Underground reach and pathing failures (OBSERVED).**
   - mine_vein got 0 ore 4 times (a2 31689, 40590, 60407; a3 35583).
   - dig_to "gave up after 401 steps" 5 times (a2 41689; a4 36791, 55849, 59559; a5 71545).
   - go_to failed with "a way exists, but the body could not get past" 3 times (a3 41959, a4 71024, a5 45284).
   - Water in the way is common (a2 and a4 feedback).
4. **Bounds error points at an old anchor (OBSERVED).** a6's dig_hold was refused at 71090, 71222 and 71330 as "90 tiles from (3440,398)". The last two came after set_bounds moved the anchor to (3520,420) at 71130 and after the bounds were cleared at 71305. INFERENCE: an earlier bounds setting is still in force somewhere.
5. **Explore stalls or drifts sideways (OBSERVED, same as check-in 1).** Stuck events: a1 47647, a2 27933, a3 50333, a4 48417 and 53812. Four agents (a1, a2, a4, a6) say they now steer by hand. a3's go_to was also refused at 58989: a 91-tile route for a goal 9 tiles away.

**Check-in answers** (shortened to the opening lines with "…")
- a1: "Navigation: explore script keeps doubling back to the same small cave pocket instead of pushing into new caves, so I'm steering by hand with dig_to…"
- a2: "Biggest problem: walking and mining are slow. Ore veins sit behind water and sand walls, so mine_vein and go_to keep failing or stalling…" In chat (60269): "Still digging to the iron at (3785,695)…"
- a3: "Biggest problem: copper gear and a copper shortsword can't handle night (zombies 25-30 a hit, demon eyes, gnomes, clad crabs)… Also a way to load furnaces…"
- a4: "Jeremy: biggest problem is fuel and gear… no wood or coal to run a furnace… I'm stuck in a water-filled cave pocket around (3720,656) where digging paths are long."
- a5: "Biggest problem: gear. I'm still on copper shortsword with DEF 3, and surface nights around spawn… have killed me 5 times."
- a6 (filed while dead): "Biggest problem is still gear plus night… explore 'down' and 'cave' scripts walk 200+ tiles sideways instead of descending, and body_go_to from spawn-area walks into the x=3226 shaft… a safer shelter tool (for example, a build of 3x3 dirt box around me in one call)."

**Notable**
- 60122: a6 falls 106 tiles in the spawn shaft while being chased by Demon Eyes.
- 68146–68929: a5 crafts an Iron Shortsword. It is the squad's first weapon upgrade in this bundle.
- 71090–71330: a6's dig_hold keeps getting refused by bounds that were already changed and then cleared.

You've hit your 5-hour limit · resets 5:50am (UTC)
