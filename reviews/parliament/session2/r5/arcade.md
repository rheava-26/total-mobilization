# Question Time, Round Five: the Member for the Arcade (arcade)

## Floor speech

Honourable members, I play these games for the moment the factory stops asking me to click. Today every infantry squad and every tank is a separate prayer, and the war waits while I pray. ARC-1 gives each factory one standing order above an IC reserve, so a nation mobilises the way a nation does: you build the factory once. ARC-2 pays the dead, and ARC-X turns the enemy's own drones against them. I have conceded five points tonight, because the Inspector is right about them. I will defend the price of a flipped drone, not a cap on how many. Sign the order, and I will stop clicking.

## Question Time

**ARC-3 Deep Seams (Extractor underground)**
- FALSE (Inspector question 4, "where does the code allow it?"): **CONCEDE.** Nowhere. `ugAllowed` (L4127) refuses any resource-node Extractor. Fix: an explicit carve-out letting an Extractor on a node dig to depth one or two.
- OP (×3 yield on +4 IC): **CONCEDE.** Yield becomes ×1 / ×1.4 / ×2, so a depth-two Extractor makes 8 IC/s, not 12. The Earthbreaker (a heavy seismic-press enemy that exists today; its quakes hit buried buildings, L9197) stays the counter.

**ARC-5 The Decoy City (Lure Beacon, scale)**
- Scale (−5 is noise against +1 per unit): **CONCEDE.** A Lure Beacon (a proposed cheap building) now multiplies the landing score by 0.5 within 250 px. Merged into LANCH-1 below.

**ARC-X Turn the Fleet (Subversion Array)**
- FALSE ("free" conversion): **CONCEDE.** `isMechanical` is no longer called for the army cap (L4806), so every flipped unit counts by weight. Fix: each flip costs 15 IC and takes an ally slot (L4573).
- OP (runaway chain): **DEFEND.** I refuse the one-flip-per-2-seconds rate cap. A rate is a cap, and the Tenet says make the enemy scarier or the cost real, never cap the toy. The cost is the 15 IC flip; the enemy answer is Warden hulls (proposed armoured enemies that carry a conversion shield). Evidence: CLAUDE.md, design tenet.

**ARC-4 Drop Forecast (hook)**
- Needs a new rail hook: **CONCEDE.** The rail redeploy keys on enemy x (L8913), so the bill adds a hook that reads the forecast point.

ARC-1, ARC-2 and ARC-6 carry no charge. Counts: CONCEDE 5, DEFEND 1, WITHDRAW 0.

## Ballot

| Bill ID | Votes | One-line reason |
|---|---|---|
| MISSILES-5 | 3 | Warhead Stockpile: the President's favourite, clean, and a pure yes. |
| DOCKET-5 | 2 | The Standing Plan: the auto-queue I want, with its 6% tax billed to the bank. |
| ARTILLERY-2 | 2 | Registered Targets: guns auto-fire at a lander's predicted point; clean tower-defence joy. |
| DOCKET-7 | 2 | Ammunition and the One Locker: rounds as an upgrade, the President's Direction 2. |
| DOCKET-9 | 1 | Deep Deposits: the deep-tier partner for my Deep Seams. |

Total 10. None to my own bills. Crossbench votes 0 of 5.

## Motions

**(a) CAUCUS (within the Crossbench)**

| To | Bills merged (IDs) | Joint text |
|---|---|---|
| Lanchester | ARC-2 + LANCH-5 | Every kill banks 3 + 6% of its max HP in IC, capped at 400, the moment it dies, and leaves a wreck. A Salvage Yard (a proposed building that claims wrecks) within 500 px claims them at two per second for a further 30% of their value, and unclaimed wrecks decay after 40 seconds. |
| Lanchester | ARC-5 + LANCH-1 | Landing and defence scores weight a unit by its value, not its headcount. A Lure Beacon halves the landing score within 250 px, so the fleet walks into a kill zone you drew. |
| Laboratory | ARC-4 + LAB-3 | A radar and an infrared station forecast the next landing zone about ten seconds ahead and draw its impact ellipse. Anti-air batteries within reach gain +15% range against re-entry, and rail troops pre-route to the forecast. |

**(b) COALITION (other councils)**

| To | Bills merged (IDs) | Joint text |
|---|---|---|
| Economy bloc (DOCKET-5, The Standing Plan) | ARC-1 | The Standing Plan takes the per-building standing order as its front end, with a 200 IC reserve floor as its default. The 6% tax bills the bank, not the income line, so a standing order never waits behind it. |
| Deep bloc (DOCKET-9, Deep Deposits) | ARC-3 | Deposit grade and depth become one tier: a source built at depth one or two yields ×1.4 or ×2 for a surcharge. Same-type sources still stack by count, and an Extractor's death clears its node. |

## The one bill I want signed

ARC-1, The Standing Order, because it removes the most tedious click in the game, costs a single standing choice, and nothing about it can be overpowered.
