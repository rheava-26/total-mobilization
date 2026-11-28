# Round Five, Question Time: the Member for Lanchester (crossbench, `lanchester`)

## 1. Floor speech

Madam Speaker, the Inspector has audited my arithmetic and found three sums wrong. I am grateful. Two of the errors were mine to make and one was a fix I had already half-written. I will be plain about each below.

The hot take has to go. It touches the army-cap formula, and the President's standing decision says that formula is perfect and is not touched. I will not ask this House to override the President on the strength of a spreadsheet. My first bill, Weigh the Ship, stands, and so does my armour bill once its maths is repaired. The Member sits with numbers, and the numbers say yes, but only where the President has already said yes.

## 2. Question Time

- **L3, Armour That Counts (TENET, arithmetic): CONCEDE.** The lerp raises damage on armour 4 and 5 units, from 1.9 to 2.17. My infantry figure was also wrong: it is 2.94 against 3.51, a 16% cut on the cliff term, not 3.2. Fix: `mult = min(current, lerp(...))`, so no value ever rises. This also cuts damage on armour 2 and 3 units with no research, a base buff to cheap bodies, and the enemy answer is the plasma shells already in the fleet.
- **Q3, is the armour lerp a buff or a nerf? CONCEDE.** It is a nerf for armour 4 and 5 units (Railgun, Lancer, Kite, Shock Troopers, Psi-Troopers). The `min` fix in L3 removes it.
- **L4, Square-Law Dividend (CREEP): CONCEDE.** On a one-dimensional strip a blob of a hundred is ordinary, so this is a flat buff to crowded armies. My enemy answer was too thin, since I cited existing area weapons without checking how they read a crowd. Fix, in two parts: drop the `min(.25, ...)` ceiling, because a cap on a player's bonus is the diminishing return Article III forbids; and give the fleet a crowd reader in `scanEnemyIntel` that sends area weapons at the densest stretch in step with neighbour count.
- **L-Hot, Abolish the Army Cap (EXPLOIT, PERF, FALSE): WITHDRAW.** Three reasons. First, it removes the cap and the manpower price, which is the formula Article IV.1 protects. Second, the break-even was false: the net income clamp (`IC_FLOOR`, line 6913, applied at 6989) stops upkeep at +8, so there is no break-even to calibrate. Third, my perf citation was wrong, since `ESC.POP_CEIL` (5851, gate at 7205) caps enemies, not the player. The perf reason itself stands: the weight-budget comment at 4054 and the v3.98.0 note record the lag concern, and I do not ask the House to reopen it.
- **Q2, how does 0.25 per weight of upkeep bite? CONCEDE.** It bites only down to the +8 floor. The President's Third Address makes "upkeep never drains the bank" intended, and I do not contest that design; I concede only my break-even, which assumed upkeep could bite past the floor.

Tally: 4 CONCEDE, 0 DEFEND, 1 WITHDRAW.

## 3. Ballot

| Bill ID | Votes | One-line reason |
|---|---|---|
| ENERGY-H | 2 | Heliostat field fires at the densest cluster on its own, so crowds are rewarded without micro. |
| INDUSTRY-1R | 2 | One national munitions stock with a burn per shot: a real cost and a volume buff. |
| ARTILLERY-1 | 2 | Splash damage is the square law in action: blobs take more hits. |
| MEGA-8 | 1 | A megaproject dome, built on purpose, that scales with pylons and not with clicks. |
| FORT-2 | 1 | Density mines with upkeep: a cheap answer to the fleet's landing blobs. |
| DOCKET-7 | 1 | Armour-piercing rounds against medium and heavy hulls: armour finally matters. |
| ARC-2 | 1 | Wrecks pay IC; the wreck fund is the caucus merge with my salvage bill. |

Total 10. No votes to LANCH bills. 1 vote to the crossbench bloc (limit 5).

## 4. Motions

**(a) Caucus**

| To | Bills merged | Joint text |
|---|---|---|
| arcade | ARC-2 + LANCH-5 (The Salvage Standard) | Every kill drops its wreck as IC worth 3 plus 6% of the unit's max HP, capped at 400 IC, and a Salvage Yard claims 2 IC per second from wrecks at 60%. The baseline refund is the only kill payout, so nothing pays twice. |
| arcade | ARC-5 (The Decoy City) + LANCH-1 (Weigh the Ship) | Landing and defence scores weigh each unit by its damage times its hit points, not by headcount. A Lure Beacon halves a stretch's defence score within 250 px, so decoys work against value as well as numbers. |
| arcade | ARC-4 (Drop Forecast) + LANCH-2 (The Proportional Reserve) | Idle railed troops split between hubs in proportion to enemy hit points near each hub, and the reserve pre-routes to the radar-marked landing zone. Each unit keeps its chosen hub for 20 seconds, so the split holds without flicker. |

**(b) Coalition**

| To | Bills merged | Joint text |
|---|---|---|
| autofleet | AUTOFLEET-6 (The Alarm Panel) + LANCH-6 (The Fleet Plot) | The Alarm Panel shows fleet bodies left, next landing size, time to landing and your damage per second against enemy hit points in flight, read from the live wave formula. It is a readout only and never changes combat, so the separate Fleet Plot building is dropped. |
| autofleet | AUTOFLEET-7 (The Four Walls) + LANCH-3 (Armour That Counts) | Four enemy heavies each take 0.35 times damage from one weapon family, stamped once at fire. Friendly armour uses research multipliers and a smoothed step that never raises damage, so the fleet answers the family you spam and armour counts on your side too. |

LANCH-4 is held back. It merges with nothing until its crowd reader is specified.

## 5. One sentence

I most want LANCH-1, Weigh the Ship, merged with Arcade's Decoy City, signed, because it is small, automatic and checked against the code, and it makes the fleet count what a thing can do instead of how many heads it has.
