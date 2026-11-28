# Pacing Secretariat, Round Five (`pacing`)

*The War Cabinet Secretariat. We keep the clock.*

## Floor speech

Honourable members. The Inspector has timed our arithmetic and it stands: about 1.8 to 1 per doubling, against the Autofleet's 11 to 1. We confess two errors. Our square-law figure was 3.1 to 1, and the corrected figure is 3.6 to 1. The Return also ran on a clock that never resets, and we have put it right. The President has written that fear forces earlier decisions, not an invasion. We accept that, and every bill below makes the enemy scarier without touching a single toy.

## Question Time

Shorthand: CONCEDE means we accept the charge and give the fix. WITHDRAW means we drop the claim. DEFEND means we keep it and cite evidence. No open charge against these bills is struck by address3, so we have no DEFEND.

**PACING-3 Gambits.** No open charge. The FOBS and Wedge rewrites stand.

**PACING-2 The Long Dark (inside DOCKET-4).**
- ETA band "±35%" and "exact only from T-60": WITHDRAW. The countdown, intent label and tier-0 fleet count stay exact. Bands cover fleet composition and gambit only.
- Observer PERF rider: CONCEDE. The ±5% floor at 63 observers stands, and each Radar remains a target for the proposed Weasel hunter.

**PACING-6 The Fear Ledger.**
- "Both hp and damage scale with t": CONCEDE. Line `dmg` is a literal (17, 28, 55). Only HP carries t.
- "1.09 per doubling": CONCEDE. The count term is ×1.038 per doubling (0.5 × 0.1 / 1.3). Linear is 1.85 to 1, and Lanchester is 3.6 to 1, because our 3.1 used the wrong count. The panel prints the live figures.
- Upward drift of 1% a minute: CONCEDE, self-initiated. Fear moves symmetrically with 60 s smoothing, and the peak becomes a HUD tick only.

**PACING-7 The Siege Clock.**
- HP "derived from measured throughput": CONCEDE. HP is a fixed table per intent, calibrated once by headless run and never read live from `G.stats`.
- Anchor timer: CONCEDE. It scales with `playerDefStrength` (L4586).
- Timings "3:22" and "2:06": CONCEDE. All timings are restated in real seconds at 1×.

**DOCKET-17 The Fleet Will Return (my PACING-1).**
- `invTime` and `t` never reset: CONCEDE. Yes, to the President's question. Each cycle restarts at `diff × (1 + 0.25 × cycle)`.
- Counter-doctrine reads "kills by domain", which does not exist: CONCEDE. It reads the scan axes of what you fielded (`scanEnemyIntel`), which needs DOCKET-3's air and sky-navy axes. No attribution is needed.
- ETA "±40 s without a Tracking Array": CONCEDE. The countdown is always exact. The Tracking Array draws the return arc instead.
- Bombarder stacking (5+2c plus Fear's floor(F)): CONCEDE. Take the maximum, capped at 9.
- Cycle count: satisfied. Two at General, three at Apocalypse.

**DOCKET-2 The Nerve (my PACING-5, co-sponsored).**
- Resolve falls `v/fleetMax` per kill: CONCEDE. The ×100 was missing. Each kill costs 100·v/fleetMax points, so reaching the 60 band takes about 197 line-unit kills at General (fleetMax 491).
- Orbital Denial gate: CONCEDE. Denial also requires `G.fleet` at 50% of fleetMax or less, and Resolve under 60.
- Decisive Strike: CONCEDE. It stays a 14-second blackout (`detonateEmpBurst`, L5871) with no damage.

**Questions addressed to Pacing.** `invTime` resets: yes, see DOCKET-17. Siege Clock HP is a fixed table per intent, not live. The HUD's exact `T-Ns` is not hidden, so this is not a denial. Resolve ×100: yes, see DOCKET-2.

**Count:** 14 CONCEDE, 1 WITHDRAW, 0 DEFEND.

## Ballot

| Bill ID | Votes | One-line reason |
|---|---|---|
| MISSILES-5 | 3 | The President loved warhead stockpiles. CLEAN, and magazine depth is bought, not commanded. |
| DOCKET-1 | 2 | Heat is the President's first direction. The Walls wait on it, so its FALSE and CREEP charges must close first. |
| MEGA-8 | 2 | A megaproject the President asked for. CLEAN, and its shield dome is built from pylons. |
| MISCH-1 | 2 | Address3's "fear invests" in code: heavy strikes earn the fleet an answer (PROPOSED armed escort ships). CLEAN. |
| ARC-4 | 1 | Address3 wants the landing seen so the player builds around it. CLEAN, once it has a rail hook. |

Total: 10 votes. Maximum 3 per bill. No votes to our own bills. No votes to the Clock bloc.

## Motions

**(a) Caucus (bloc-mates)**

| To | Bills merged | Joint text |
|---|---|---|
| New Player, Game Feel | NEW-PLAYER-3, NEW-PLAYER-7, GAME-FEEL-6 | Every Fear readout is printed from the Alarm Panel's live formula, never typed in. The receipt, the lesson card and the banner then show the same numbers, so no caption can drift from the meter. |
| Game Feel | GAME-FEEL-3, GAME-FEEL-H | One standing Cinematics dial (Full, Short, Off) governs every slow-motion cam. The Warhead Cam defaults to the first three strikes or any strike above 40 stability, and never runs while another strike is airborne. |

**(b) Coalition (other councils)**

| To | Bills merged | Joint text |
|---|---|---|
| Autofleet | AUTOFLEET-6, PACING-6 (Fear panels) | The Alarm Panel hosts Pacing's formula: log terms clamped at zero, symmetric 60 s smoothing, a hard stop at 4, and a dev check that the ratio never falls below 1.5. Fear touches only hostile count and hit points, never damage, and the live readout sits beside the needle. |
| Autofleet | AUTOFLEET-7, PACING-7 | The heavy Walls (Basalt, Prism, Bastion, Thornback; PROPOSED) ship only after DOCKET-1 and arrive one hull at a time from invTime 110 of each cycle, every 60 s at Fear 0 and never faster than 30 s. Each Wall's HP comes from a fixed table per intent, and an unanswered Wall anchors after 90 real seconds on a timer scaled to the player's defence strength. |
| Autofleet, Bookshelf | DOCKET-17, AUTOFLEET-X, BOOK-X (second siege) | The Return is the only second fleet: two cycles at General and three at Apocalypse, with `t` restarting each cycle. Its echoes copy the kind with the most army weight, at flat ×0.8 damage and at most a quarter of your own count, so no killer is needed, and BOOK-X's Elder fleet is retired into it. |

## The one bill

DOCKET-17, The Fleet Will Return. It now resets its clock, runs two cycles at General, and makes the enemy scarier on a clock the player can read.

*Respectfully filed, the Secretariat. Time is not on anyone's side.*
