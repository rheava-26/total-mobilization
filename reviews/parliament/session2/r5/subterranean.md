# Directorate of Subterranean Works: Question Time (Round Five, Deep Bloc)

## Floor Speech

Members. I have listened to the Air Staff describe the weather for two sessions. Weather is a surface problem, and I have no surface. The Inspector has sounded my bills and found the bottom of most of them, which is where I keep my best work. Three things will fix the Deep. One: a single depth law, so cover is a place and not a click. Two: a penetrator keyed to real depth, not to a minute on the clock. Three: a Redoubt that protects the capital by damage, not by a flag. Bring a lamp. Not a bright one.

## Question Time

1. **SUB-1 aura stacking (EXPLOIT): DEFEND.** Address3 strikes aura stacking as intended, "limited only by money". A Deep Foundry (a factory that digs itself down) costs 300 IC and 90 MP, so forty of them cost 12,000 IC.
2. **SUB-1 Abyssal left unanswered for 12 minutes: CONCEDE.** The Deep Penetrator (a bunker-buster variant) is keyed to effective depth, meaning building height below ground level at 100 px or more, with no minute gate. The Earthbreaker quake (its `quake` flag, L6269) already hits every buried building, so the Abyssal is never unanswered.
3. **SUB-2 free Magma Tap and Fissure cascade (CREEP): CONCEDE.** The Magma Tap (a well drilled into magma) costs 420 IC and 80 MP. The Fissure skips other Taps, so each Tap bursts once and a field cannot chain.
4. **SUB-3 Deep Habitat has no cost (FALSE): CONCEDE.** It costs 230 IC and 34 MP, lamp included. A Housing Block is 100 IC and 26 MP for reference.
5. **SUB-3 Lamp ratio (MICRO): CONCEDE.** The Lamp rule goes. Each Habitat builds its own lamp, so the player manages no ratio.
6. **SUB-3 shelter floor reached at five Habitats: CONCEDE.** Shelter becomes multiplicative, 0.88 per Habitat, with no floor, so the tenth Habitat still counts.
7. **SUB-3 "+MP" touches the manpower formula: CONCEDE.** Dropped. The Chthonic Biosphere gives +0.5 influence/s per Habitat instead.
8. **SUB-4 "a buried silo cannot act" (FALSE): CONCEDE.** Confirmed by my own grep: `launchStrike` never reads `ug`. This also answers Question 3: SUB-4 adds only the +25% sortie rate for buried Airwings. The 15% IC discount is withdrawn. Line numbers have drifted since the Inspector's audit (`launchStrike` is now L7622).
9. **SUB-X The Under-Line (FALSE, LINE): WITHDRAW.** No underground unit domain exists, and I will not invent one in a Round Five. The Burrowers move to the Mischief motion below.
10. **Question 5, the Redoubt, Drowned Capital and Overburden: CONCEDE.** The Redoubt survives, changed: the capital takes 60% less damage from decapitation strikes, and no flag moves. The Drowned Capital does not survive. Overburden protects buildings only, so it never protects the capital.

Tally: 1 DEFEND, 8 CONCEDE, 1 WITHDRAW.

## Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| MISSILES-5 | 3 | Warhead Stockpile: the President's favourite, and a magazine that buys depth of fire, not spam. |
| DOCKET-1 | 2 | The Thermal Field delivers the heat matrix the President asked for; two votes, because its charges are open. |
| DOCKET-7 | 2 | Ammunition and the One Locker: a unit fights at baseline and IC buys only speed (Direction 2). |
| MEGA-8 | 1 | The Aegis of Earth: a megaproject shield the Inspector found clean. |
| RIFLE-1 | 1 | The Cellar Clause: infantry shelter underground, and the Inspector found it clean. |
| MISCH-4 | 1 | Burrowers: the one enemy that digs, and the only home for the Under-Line. |

Total: 10 votes. None to Subterranean Works. None to the Deep Bloc.

## Motions

**(a) Caucus, within the Deep Bloc**

| To | Bills merged | Joint text |
|---|---|---|
| Planet | SUB-1, PLANET-6 | One depth law: each building's effective depth (its height below ground level) sets its cover, its Abyssal tier and the Deep Penetrator's damage, and RAISE overburden adds to that same depth. Burial costs one standing surcharge, and nothing in the law waits on a clock. |
| Naval | NAVAL-1, UNDERSEA-5, SUB-4 | One hidden-launch rule: a submerged, buried or pen-based launcher reloads itself at its dock and draws on one shared warhead magazine. Extra sites add positions, not rate, and the buried silo keeps only its sortie boost. |
| Undersea | UNDERSEA-2, SUB-2 | Deep Power: the Heat Engine (OTEC, a sea-heat plant) and the Mantle Tap share one power line. The Tap's heat penalty applies per field, not per building. |

**(b) Coalition, to other councils**

| To | Bills merged | Joint text |
|---|---|---|
| Megaprojects | MEGA-9, SUB-3 | The Continental Redoubt: each Deep Habitat adds shelter to the cities, and a finished Redoubt cuts damage to the capital from decapitation strikes by 60%, with no flag moved. Its shelter is multiplicative, so every Habitat counts. |
| Mischief | MISCH-4, SUB-X | Burrowers: digger drones spawn in proportion to the buried IC share and enter at breach points, where they use the existing tunnel-assault rule. No lanes, rail cuts or new unit domain are added. |

## The One Sentence

I most want the President to sign the Depth Law (SUB-1 merged with PLANET-6), because it is the only bill that makes the underground a place the player builds in, rather than a button the player clicks.

## Reply

Path: `/home/user/total-mobilization/reviews/parliament/session2/r5/subterranean.md`. Concede 8, defend 1, withdraw 1. Top ballot picks: MISSILES-5 (3), DOCKET-1 (2), DOCKET-7 (2).
