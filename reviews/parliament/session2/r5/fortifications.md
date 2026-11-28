# FORTIFICATIONS CORPS (Chief Engineer), Round Five, Question Time (`fortifications`)

## Floor speech

Honourable members, the Inspector has counted my walls. A hundred of them, 2,500 IC, halting every landing. He is right to count. A wall that costs nothing to hold and nothing to upkeep is a gift to the enemy, not a fortress. So the walls now carry upkeep, a named breaker, and a grid where the buildings used to be. I have also withdrawn one claim that was simply false: that ten domes were jealous. They were never jealous. They were slow to be counted. The President asks for bolder. A bold wall is one the enemy must answer. Dig.

## Question Time

**FORT-1 The Curtain Wall**
- **LINE** (the Gatehouse "closes a flank", and there is no rear): **CONCEDE.** There is no flank. The Gatehouse extends the wall along the line, up to six segments per side, toward the nearest city. This is the rear rule the Ground Staff gave GROUND-2.
- **PERF** (walls are buildings, so they break the 170-building cap at `G.buildings.length < 170`): **CONCEDE.** A wall is a cell, not a building. Walls sit in a plain array of 40 px segments with their own HP, and they never enter the building list. The Gatehouse stays a building, one per side. The answer to the Clerk's question is: a wall is a cell.
- **EXPLOIT** (600 HP for 25 IC; 100 walls halt all landings): **CONCEDE, with three fixes.** (1) Each wall cell carries upkeep of 0.5 IC per minute, about a seventh of base income at 100 cells. Upkeep lowers income and never drains the bank, as Address 3 allows. (2) Walls halt only enemies in contact. Pelters (plasma artillery) and Bombarder strikes ignore them, and skyfall lands on both sides. (3) The Wall Breacher (PROPOSED: a landed squad that deals triple damage to walls) ships in the same patch. A held tank then falls in about 30 seconds, not 90. The existing Beachhead Breacher is a deflector anchor and not a wall-breaker, so the name is new.

**FORT-2 The Sapper Works** (Inspector: CLEAN)
- **Question: does a halted enemy re-trigger a mine each tick?** **CONCEDE.** No. A mine fires once, on entry, and is spent. My paper's line that walls "multiply" mine damage is struck. A wall buys time in the belt, not extra hits.

**FORT-3 The Dome Lattice**
- **FALSE and CREEP, and the question on what changes and the Disruptor's spawn rule:** **WITHDRAW** the pooling clause. Each dome already absorbs its own hit in sequence, so ten domes are 9,000 HP, and the Inspector is right. The only real change left was pooled regen, and it goes. The Disruptor (PROPOSED: a landed dome-breaker that deals triple damage to shield domes) stays as the fleet's answer to volume. Spawn rule: from wave 3, the fleet's scan (DOCKET-3) drops one Disruptor per wave on any point where three or more domes overlap.

**FORT-4 The Engineer's Yard** (Inspector: duplicate, FALSE)
- **Duplicate of ARMOUR-4, and the +25% heat bonus for Bunkers:** **CONCEDE.** One Yard, as the Ground Staff ruled. It repairs Defence buildings at 6 HP/s, rebuilds their ghosts at 60% IC with no click, and recovers hulks at the unit's normal manpower cost. The +25% heat bonus is struck. Bunkers read the heat value from the Thermal Field (DOCKET-1).
- **Question: one Yard or two?** **CONCEDE.** One.

**FORT-X The Star Fort** (Inspector: LINE, CREEP)
- **LINE** ("a ring of four walls" on a line): **CONCEDE.** On a line it is two walls and a gate.
- **CREEP** (landing tempo slows while the siege builds): **CONCEDE.** The tempo effect is struck. The siege line stays, and it is offered to the Nerve as a fleet investment (motion b2).

**Emplacement cap at 170** (question from the Inspector, Round One)
- **DEFEND.** The cap stays. It governs the free emplacements that dug-in infantry produce. Walls are cells, so they never touch it.

**Counts: CONCEDE 7, DEFEND 1, WITHDRAW 1.**

## Ballot

| Bill ID | Votes | One-line reason |
|---|---|---|
| DOCKET-3 | 3 | The Fleet Reads You names the Wall Breacher and the Disruptor, so both enemy answers need it. |
| DOCKET-1 | 2 | The Thermal Field is the heat value that Bunkers, the Yard and the Anvil all read. |
| MEGA-8 | 2 | The Aegis of Earth is a megaproject the President wants, and its domes are the first test of the Disruptor. |
| MISSILES-5 | 2 | Warhead Stockpile is clean and pays for the late-game sink Direction 2 asks for. |
| CIVIL-1 | 1 | The Reconstruction Depot revives city districts, the work the Yard does for buildings. |

Total 10. None to my own bills. None to the Ground Bloc.

## Motions

**(a) Caucus motions to bloc-mates**

| To | Bills merged | Joint text |
|---|---|---|
| Armour Corps | ARMOUR-4, FORT-4 (Yard clause only) | One Yard repairs Defence buildings at 6 HP/s and rebuilds their ghosts at 60% IC, with no click. It recovers a dead tank's hulk at the tank's normal manpower cost, so no hull returns for free. |
| Artillery Corps | FORT-4 (heat clause), ARTILLERY-4 | Bunkers and guns read one heat value from the Thermal Field, and no bill carries a private heat multiplier. Siege Round's +40% after a beam hit reads that same heat state, so a Laser Tower spots and the guns finish. |

**(b) Coalition motions to other councils**

| To | Bills merged | Joint text |
|---|---|---|
| Autofleet | FORT-1 (Wall Breacher clause), GROUND-5, DOCKET-3 | The Breakthrough Column carries the Wall Breacher as its wall-breaking role, so one heavy ground escalation answers the walls and the Kill Zone together. The fleet fields it after minute 15, and only when its scan reads the ground axis as high. |
| Autofleet (The Nerve) | FORT-X (siege clause), DOCKET-2 | A Star Fort's siege line is a fleet investment shown on the Nerve's fear panel, raised only against a Star Fort. It never slows the player's landings. |

## One sentence

I most want the President to sign **FORT-2, The Sapper Works**, because it is the one ground bill the Inspector rated clean that makes the Line a decision with no click, and its enemy answer, the Sweeper (a flail tank that clears a 300 px stretch), is named.
