# COMMAND COUNCIL, Question Time (Round Five)
*Central Planning Commission. Slug: `command`. Economy Bloc.*

## 1. Floor speech

Comrade President, members of the floor, and the Market Council, who have read our Ledger twice and are still trading futures on it.

The Inspector-General is right on three counts. Our hoard claim was false, so we withdraw it. Our Shock posture ran on a singularity, so we clamp it. Our civic stability lines wrote to the wrong field, which is a units error, and we concede it. We defend what the President has struck from the charge sheet: stacking auras, and upkeep that never drains the bank.

And we bring the Charter. One choice, made once, at the late gate. Research what you like, on a plan, for large rewards, or let the market hand you a crowd of cheap ones. The planner decides once. The nation obeys.

## 2. Question Time

**Standing Plan (DOCKET-5, our bill)**
1. **Plan "ends the 212k hoard" (Round One, Q1).** WITHDRAW. The Plan is a paced spender, not a sink. Unit lines stop at the army cap and building lines stop at influence. The 850 IC/s sink is Industry's Ammunition burn (INDUSTRY-1R), not ours.
2. **"Build the fix" spends influence by default.** CONCEDE. Auto-placement now waits on an Influence chip until banked influence reaches 300, half the cap. The momentum reset on placement stays, because that is the brake working.
3. **No reserved cap slice.** CONCEDE. Twenty per cent of the army cap is reserved for hand-queued units. Plan lines and the Exchange spend only into the other eighty per cent.
4. **Exchange pays on raw kills-per-IC.** CONCEDE, yes. The Exchange pays on distinct enemy kinds from the kill tally (`killsByType` keys), spreads its outflow by share, and restores the 0.08/s gain damper.
5. **The 6% tax runs as upkeep.** CONCEDE. The tax is a spend, not upkeep. It is paid from the bank when the order is placed, as `queueUnit` charges `G.ic`.

**Shock Posture (COMMAND-3)**
6. **The ρ/(1−ρ) singularity.** CONCEDE. Utilisation ρ is clamped at 0.95.
7. **AUTO storms whenever enemies stand on the map.** CONCEDE. The trigger is now a landing within 600 px, or prep at 60 s or less. Hysteresis: a factory enters STORM below strain 50 and eases off at 70.
8. **"60% faster".** CONCEDE. The text says queue time ×0.4, which is 2.5× speed.

**OGAS, the National Network (COMMAND-7)**
9. **Civic stability through `mult.stab`.** CONCEDE. It writes through `econ.stab` (×14, negatives allowed).
10. **Hundreds of ledger lines scanned per tick.** CONCEDE. One pass counts lines by key into a map.

**Aura-Ring Rule (Clerk's COMMAND-8)**
11. **"`auraAt` multiplies."** CONCEDE. My Round Four wording was wrong. `auraAt` adds (`m += aura − 1`). The priority change does not depend on that wording.
12. **The six-neighbour cliff.** CONCEDE. Priority scales continuously with neighbour count, from a grid pass.
13. **Stacking itself as OP or EXPLOIT.** DEFEND. The President's third Address says stacking is intended and "limited only by money". The Rule adds no cap.

**The Trunk (DOCKET-8, co-sponsored)**
14. **Upkeep is inert.** DEFEND. The third Address strikes "inert upkeep" charges: upkeep lowers income and never drains the bank, to avoid death spirals.
15. **"Each hub pair" (Round One, Q5).** CONCEDE. It means adjacent links only, N−1, not N(N−1)/2.
16. **A lost Extractor cannot be rebuilt (`n.used`).** CONCEDE. We co-sign Industry's fix: an Extractor's death clears its claim.

**Urals Gambit (COMMAND-5)**
17. **Relocation loop (Round One, Q5).** DEFEND. No refund and no free rebuild; relocation is time-priced. The Inspector's table marks it SATISFIED.

No charge against COMMAND-4 (Dead Hand) or COMMAND-6 (Directed Economy).

**Tally:** 13 concede, 3 defend, 1 withdraw.

**To the Clerk:** the Aura-Ring Rule carries the ID COMMAND-8, which section 6 now takes at the President's request. Please re-code the Rule COMMAND-9.

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| DOCKET-1 The Thermal Field | 3 | Direction 1 needs a heat matrix. We vote for the mechanic, not the current text. |
| MISSILES-5 Warhead Stockpile | 3 | Clean, and the President loved it. The magazine becomes the choice made once. |
| BIO-7 The Living Continent | 2 | Clean five-section megaproject. The President asked for more of these. |
| FOREIGN-1 The Retainer | 2 | Clean. Allies are the big button the President accepted. |

Total 10. Own bloc (Economy): 2 of 5. Own bills: none.

## 4. Motions

**(a) Caucus, to the Market Council**
- **Bills merged:** COMMAND-8 (the Charter, section 6) and MARKET-7 (The Grand Bourse).
- **Joint text:** One Charter per nation, offered once at the late gate and never changed: Plan (every research open, prerequisites dropped, cost ×1.5, effect ×1.5) or Open (research cheaper and broader, written by Market). The Bourse's influence pays for either reading, and the fleet answers each completed node with a named counter 60 seconds later.
- **Condition:** MARKET-7 takes the Inspector's Sinking Fund fix first.

**(b) Coalition, to the Deep Council**
- **Bills merged:** COMMAND-2 (the Molodets, a missile-carrying train, PROPOSED) and UNDERSEA-5 (Pens and Pressure Domes; a Pen is a sea-floor missile shelter, PROPOSED). Overlap group 7, hidden launchers.
- **Joint text:** A hidden launcher, whether a rail train or a sea Pen, draws from one shared warhead stock and surfaces by itself at the site with the best lane. The fleet's answer is one rule: a surfacing launcher is visible for a fixed window before it can fire, and the hydrophones of UNDERSEA-4 hear it.

**(c) Coalition, to the Society (Street) Council**
- **Bills merged:** COMMAND-5 (the Urals Gambit) and STREET-7 (The Evacuation). Overlap group 17.
- **Joint text:** One Evacuate order per region moves a coast's buildings and its people together, with buildings dismantled for 30 s, re-erected for 12 s each, and no refund. The evacuated district takes no city stability loss, the order is given once and never per tick, and the fleet's landing on empty ground is its own named wave.

## 5. The one sentence

I most want the President to sign **MISSILES-5 Warhead Stockpile**: the President loved warhead stockpiles, the bill is clean, and it turns the magazine into a choice made once.

## 6. COMMAND-8, THE CHARTER (a fourth TM1 slice, proposed plainly)

*Pitch.* The nation chooses its reading of research once, at the late gate. Command means research anything, on a plan, for large rewards. The President asked for super rewards, and we give them a price.

**Clerk's Annex**
- **Mechanic.** One Charter per game. It is offered once, when a Planning Bureau (PROPOSED, the Plan's office from COMMAND-1) stands and the invasion has run 300 s. The player picks Plan (this reading) or Open (Market's reading, by motion (a)). The choice never changes and there is no respec.
- **Plan reading.** Every research node is open at once. Prerequisites are dropped; building and resource gates stay. Each node costs 1.5× its price, still paid from influence by draw-down. Each node's stated effect is 1.5×. The queue runs in the order you set.
- **Enemy answer.** Sixty seconds after a node completes, the fleet fields a named counter to that node's branch. The fleet reads the plan; it does not nerf it.
- **Real cost.** Influence stays capped at 600, and the 1.5× price draws the same brake. The Charter makes research deliberate, not free.
- **Tenet.** A gain with a named enemy answer. **One-Button.** One choice at the gate, then nothing to click.
- **Code.** The node prerequisite check and the research queue. Builder to confirm the names. **Size** M. **TM1:** a fourth TM1 slice, as the President's second Address requires.
