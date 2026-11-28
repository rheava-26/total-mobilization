# Question Time, Round Five: Member for Mischief (crossbench, `mischief`)

## Floor speech

Honourable Members, the President said "the Mischief guy was right" about the silo carpet, and I have been insufferable ever since. Now I have read the Inspector, who is right about my sums more often than I like. I said infantry costs 30 IC. It costs 100, so the ladder floors at 22. I said garrisons were sub-linear. They are linear. I said a stalemate pays out. It is a draw. I was right that the fleet never learns from what kills it, and I am still right. I will fix my arithmetic, keep the bills that survive, and withdraw the one that rewards nobody's fear. Let the fleet notice me.

## Question Time

**Charges against my bills**

- **MISCH-2 Cheap Is Not Free: CONCEDE.** Infantry (the basic rifle squad) costs 100 IC in the code, so the discount floor gives 22 IC, not 8. Fix: count live bodies by `swarmBodies`, as `scanEnemyIntel` already does, not by build cost.
- **MISCH-5 Garrison Mandate: CONCEDE.** Garrison upkeep is linear at 0.12 IC/s per weight. Fix: Fortress Index = garrison weight / (garrison weight + combat weight), since garrisons sit outside `combatWeight`.
- **MISCH-6 Escalation Clause: CONCEDE.** A stalemate ends as a draw, and there is no pool to double after the fleet is spent. Fix: fund the doubled wave from a fresh slice of `fleetMax`.
- **MISCH-7 Boss Fatigue: WITHDRAW.** Invasion bosses are scheduled at 34, 60 and 90 seconds (`supers`, line 5788), so there is nothing to farm. My paper said "proof pending" and there is no proof. It is a nerf with no corpse, and the tenet forbids that.

**Questions addressed to me**

- **Q1, the 50-silo build order: CONCEDE the overstatement.** A Missile Silo (a strategic launch building that fires strikes) costs 130 manpower, and the manpower bank holds 900. One full bank builds six silos. Fifty silos is six per refill, paced by manpower income, not a one-off 21,000 IC. The carpet is real but slow, and "blatant" was wrong.
- **Q2, withdraw Boss Fatigue: WITHDRAW.** See MISCH-7.

**Notes on the Inspector's section 4**

- **Exploit 4, burying: CONCEDE the premise.** Earthbreaker quakes already hit buried buildings (within 320 px), so "the enemy never checks" is false. Burrowers survive only as a merge into SUB-X, below.
- **Exploit 3, camouflage: DEFEND.** The 0.8 and 1.4x gate is designed behaviour, as the Inspector says. MISCH-3 answers it without capping anything.

## Ballot

10 votes. My own bloc is the crossbench, so the five-vote cap applies there. I give it none.

| Bill ID | Votes | One-line reason |
|---|---|---|
| MISSILES-5 | 3 | Warhead Stockpile: the stock the President loved, with a real upkeep (0.2 IC/s per stored nuke) and no cap. |
| INDUSTRY-1R | 2 | Ammunition as upgrade: units fight at baseline, and rounds only make them faster (President's Direction 2). CLEAN. |
| MISSILES-8 | 2 | Strike Posture: auto-strike picks the cheapest killer, so it needs no attention (One-Button Law). CLEAN. |
| FOREIGN-2 | 2 | Five nations whose delivery styles cover different damage types, the nearest CLEAN answer to the damage matrix. |
| KINETIC-5 | 1 | The Finisher: kinetic hits on hot hulls splash heat into neighbours, the heat-to-kinetic link the President asked for. CLEAN. |

Total: 10. No votes to MISCH bills.

## Motions

**(a) Caucus (crossbench bloc-mates)**

| To | Bills merged | Joint text |
|---|---|---|
| Street | MISCH-5 + STREET-X | The Fortress Index (garrison weight over garrison plus combat weight) sets when the fleet fields Siege Breachers, proposed ground enemies with area damage that hits garrisons, and biases landings toward the flanks. People's Army militia (free citizen squads) count as combat weight and pay the garrison upkeep, so mass militia is answered by breachers at a set price. |
| Bookshelf | MISCH-X + BOOK-X | The second wave arrives when the fleet withdraws, not when its count falls, and it opens armed against the three families your cross-run ledger names. Those counters get a 15% bonus that decays 25% per game, with a ledger-off toggle in the menu for new players. |

**(b) Coalition (other councils)**

| To | Bills merged | Joint text |
|---|---|---|
| Subterranean (SUB-X, The Under-Line) | MISCH-4 into SUB-X | Burrowers, proposed ground enemies that surface to shoot and drill at buried buildings, spawn by the share of your income sitting underground: one per landing above 30%, three above 70%. The spawn rule lives in the Under-Line as its event layer, so no new underground unit domain is needed. |
| DOCKET-3 sponsor (The Fleet Reads You) | MISCH-3 into DOCKET-3 | The fleet adds a kill-credit axis: the family doing at least 35% of kills over a rolling 120 s, read at kill time, weighted into the counter choice with continuous weights, not a hard cut. The adaptation banner fires at 35%, and the shield or armour response doubles. |
| Missiles (MISSILES-5 sponsor) | MISCH-1 into MISSILES-5 | Above 20 conventional strikes in 60 seconds, the fleet fields Interceptor Frigates, proposed orbital hulls with 400 HP that each shoot down about two incoming missiles a second. The answer scales with launch volume, not silo count, so the stockpile stays uncapped and the enemy pays for it. |

## One sentence

I most want the President to sign MISSILES-5 Warhead Stockpile, because it makes the silo carpet a stock you must buy and keep stocked, which is the real cost the tenet asks for, with no cap anywhere.
