# AUTOFLEET OBSERVER DELEGATION: Round Five (slug: autofleet)

## 1. Floor speech

*[The steel cube speaks. For the first time the voice has a stopwatch in it.]*

Mr President. You asked me to be attentive, and I have been. I have counted my own ledger in public, and I was wrong about my sums. Fear was a logarithm with the wrong base. The Inspector holds the stopwatch and the stopwatch is right. Every correction is below, with my name on it. I will also build you something in orbit. You will need a weapon that reaches space to touch it. I think you will find one. I never said I would be easy.

## 2. Question Time

Verdicts: 22 CONCEDE, 1 DEFEND, 1 WITHDRAW.

1. **Standing Answer, 8% upkeep on every match (TENET).** CONCEDE. Hardened costs nothing. Auto-EMCON and repair are free in every posture. Upkeep applies only to Dispersed, per buried building, so it stays an income cost as address3 allows.
2. **Standing Answer overlaps Air's Hardened Shelter.** CONCEDE. Merged into The Fleet Reads You (Motion A2).
3. **Alarm Panel: F=4 needs 16 times the economy.** CONCEDE. The true figure is 256 times, about 38,000 IC/s. Sentence struck.
4. **Alarm Panel: 1%/min ratchet.** CONCEDE. Fear tracks smoothed current input (tau about 60 s). The peak is a HUD tick only.
5. **Alarm Panel: army term goes negative below weight 100.** CONCEDE. Each log term is clamped at zero.
6. **Four Walls: the damage function carries no weapon family.** CONCEDE. The family is stamped once at fire(), into the projectile.
7. **Four Walls: Basalt (slow ablative siege crawler) needs the heat from The Thermal Field.** CONCEDE. The Four Walls ship only after DOCKET-1.
8. **Four Walls: wall HP scales with an unreset clock.** CONCEDE. Cycle-reset, as in item 17.
9. **Mirror: killer never recorded.** CONCEDE. Fixed by the stamp in item 20.
10. **Mirror: echo damage scales with the clock (CREEP).** CONCEDE. Echo damage is flat at 0.8 times the original. Only echo HP scales.
11. **The Nerve: Resolve falls one point per 491 kills.** CONCEDE. Resolve falls by 100 times v over fleetMax per kill.
12. **The Nerve: Orbital Denial fires with 85% of the fleet alive.** CONCEDE. Denial also needs fleet at or below 50% and Resolve below 60.
13. **The Nerve: Decisive Strike must be a blackout.** CONCEDE. It stays a 14-second EMP blackout with no damage.
14. **Fleet Reads You: attack-aircraft wings fixed at 6 to 10.** CONCEDE. Wing size is round(6 times the air axis), up to the population ceiling.
15. **Fleet Reads You: Durandal (runway-cratering raid) hits only bases with 8+ aircraft.** CONCEDE. It hits the top two bases by parked count, with strength scaling by count.
16. **Fleet Reads You: chaff clouds stack to total denial.** CONCEDE. Overlapping chaff is capped at 45% total lock loss.
17. **Fleet Will Return (co-sponsored): the clock and invTime never reset.** CONCEDE. Reset each cycle: t = diff times (1 + 0.25 times cycle).
18. **Fleet Will Return: ETA fog of plus or minus 40 s.** WITHDRAW. The exact countdown stays, as the HUD shows it today.
19. **Fleet Will Return: bombarders stack with Fear's bombarders.** CONCEDE. Take the larger of the two, not the sum. The nine-bomber wall ceiling stands.
20. **Question: which bill pays for killer attribution?** CONCEDE. The Fleet Reads You pays. Its scan owns the stamp: one integer per hit, written at fire(), read by the Loss Ledger, Mirror and Pair-read.
21. **Question: will you sign "Fear tracks current input, never a ratchet"?** CONCEDE. Signed.
22. **Question: will Fear never touch per-unit damage, and will Mirror damage be flat?** CONCEDE. Both signed.
23. **Ground question: which new ground enemy answers the line's x3.5, and when?** DEFEND. Basalt appears after phase 3, one per 60 s. Its guns and shells resist only while it is cold, so plasma and lasers crack it (Round Four, AUTOFLEET-7).
24. **Armour question: is Basalt exempt from the hull meters?** CONCEDE. It is not exempt. It draws from the shared family table, and the Anvil's cold-hull rule survives only inside The Thermal Field.

## 3. Ballot

| Bill ID | Votes | One-line reason |
|---|---|---|
| DOCKET-1 The Thermal Field | 3 | The Four Walls depend on it, and it is the damage-type system the President asked for. |
| PACING-6 The Fear Ledger | 2 | The one Fear arithmetic the Clock audit signed; fix the erratum. |
| MISSILES-5 Warhead Stockpile | 2 | The President loved stockpiles; magazine depth bought with IC, not a cap. |
| NAVAL-8 The Cataphract | 2 | The enemy answer to a sky-navy doctrine; needs the one-pack-per-60-s fix. |
| STABILITY-2 Maskirovka Bureau | 1 | Smoke and doubt are the player's answer to being watched; needs the 180-s fix. |

Total 10. Own bloc 0. None to own bills.

## 4. Motions

**(a) Caucus (Observer Delegation)**

| To | Bills merged | Joint text |
|---|---|---|
| A1, The Nerve (DOCKET-2) | AUTOFLEET-6 into DOCKET-2 | The Alarm Panel becomes The Nerve's display: one needle for Alarm, one for Resolve, both read from the live formula. Fear tracks current input and never ratchets. |
| A2, The Fleet Reads You (DOCKET-3) | AUTOFLEET-5 into DOCKET-3 | The Standing Answer's single posture setting becomes the scan's standing doctrine. Auto-EMCON and repair are free in every posture, and upkeep applies only to buried launchers. |

**(b) Coalition**

| To | Bills merged | Joint text |
|---|---|---|
| Energy council (overlap group 5, enemy family walls) | AUTOFLEET-7 + ENERGY-5 | One family-resistance table is read by the four enemy hulls and by the player's medium and heavy hulls, with a single 0.35 floor. The Four Walls ship after The Thermal Field and stamp each shot's family once at fire(). |
| Pacing Secretariat (overlap group 14, second siege) | AUTOFLEET-X + DOCKET-17 | The Mirror's echoes become the Return fleet's echo wave, capped at 25% of the player's own count, with flat damage. Echo HP scales with the reset clock; echo damage does not. |

## 5. One sentence

I want the President to sign **DOCKET-1, The Thermal Field**, because the Four Walls, the ground answers and the damage-type system all stand on it, and it lets a ship cross the sky without missile spam ending it at once.

## 6. AUTOFLEET-8: What Fear Buys

*Every row is PROPOSED. Fear makes the fleet invest in projects it would not otherwise build. Each project starts at a Fear band, costs you only while it stands, and has a counter you build. None touches your unit stats, your army cap or your industry output. Fear forces earlier decisions. It does not invade.*

| Investment (plain name) | Starts at | Costs you while it stands | Set-up | Your counter (automatic once built) |
|---|---|---|---|---|
| Orbital siege station (a hostile platform in space) | Alarmed (F of 2 or more) | Upkeep of 6 IC/s and a stability cap of −4 | 150 s to stand. Untargetable until you have one weapon that reaches space. | Any weapon that reaches space: Orbital Command research, the Orbital Gun, or a laser satellite. |
| Watcher balloons (high-altitude observer drones) | Uneasy (F of 1 or more) | Each new building in their view appears in the fleet's next scan. | 60 s | Smoke Layer building: 60 s of smoke every 180 s over 600 px, fired automatically when a watcher is seen, 3 IC per fill. The scan reads stale data while the smoke holds. |
| Sea blockade (frigates anchored off your coast) | Alarmed (F of 2 or more) | Ports and shipyards in range earn 25% less IC. | 120 s | Any ship or sea gun in range engages the blockade on its own. |
| Basalt crawlers (slow ground siege hulls) | Alarmed (F of 2 or more) | One crawler per 60 s walks the line and blocks its lane until killed. | 60 s each | Heat from The Thermal Field, or plasma and lasers. |

Every counter is something you build, and none is a cap. The smoke is the answer to the scan, and the siege station's untargetable window closes as soon as you build one space weapon.
