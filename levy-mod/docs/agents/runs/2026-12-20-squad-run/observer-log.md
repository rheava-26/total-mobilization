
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
