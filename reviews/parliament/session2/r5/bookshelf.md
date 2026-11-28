# Question Time, Round Five: The Member for the Bookshelf (`bookshelf`)

## Floor speech

Honourable Members, a war without a narrator is only arithmetic. I have read the code, and it contains an enemy that reads our defences, withdraws when it is beaten, and never says a word about it. Its flagship, the carrier (the enemy's mothership, which exists today), is the one true set piece, and it ends in silence. I have put six bills and one madness before you. I now cut them to fewer and bolder ones: the radio the war needs, the events the state must answer for, and a second fleet that returns once the first has retreated. That return is my madness. I ask the House to let the enemy come back.

## Question Time

- **BOOK-3 The Breaking Point (charge FALSE): CONCEDE.** The `wallGrid` clause goes. The grid is on the opening five bombarders only (`wallGrid` at l.5956 and l.5983), so there is nothing to drop. Fix: the carrier's death adds a 45 s wave delay and a 20 s bombarder hold, and the +20% becomes a global multiplier read where `fleetMul` is read (l.6221), since there is no ESC strength constant.
- **BOOK-X The Second Fleet (charge FALSE): CONCEDE.** `G.fleet` falls at spawn (l.6227), so "30% left" counts arrivals, not kills. Fix: the trigger is the first fleet's withdrawal to orbit (`G.fleetStance = 'orbital'`, l.6481).
- **Q6, which hook does BOOK-X use: CONCEDE.** The hook is the withdrawal flip at l.6481. The Elder fleet is a second, older enemy force with new kinds, PROPOSED (not in the code today).
- **BOOK-5 The Regime (timer note): CONCEDE.** The 20 s default must run on real time, because the event modal pauses the game and `EVENTS_LIVE` is still false (l.1100).
- **BOOK-5 against DOCKET-12 (overlap): DEFEND.** A decree is a standing dial set once per dangerous tech. A regime event is a single question that asks for an answer and takes a default. They are different mechanisms.
- **BOOK-5 against STREET-5 (overlap): CONCEDE.** The two merge under the caucus motion below.
- **BOOK-6 The Long Dark (note: `waveClears` missing): CONCEDE.** The counter does not exist. Fix: add a cleared-landings count in `doWave`, with the trigger at 6.
- **BOOK-6 title collision with PACING-2: CONCEDE.** Retitled The Held Breath.
- **BOOK-7 The Witnesses (note: damage source): CONCEDE.** `damageDistrict` (l.3967) receives no source today. Fix: each caller passes the killer's kind.
- **BOOK-2 against AUTOFLEET-6 (overlap): CONCEDE.** BOOK-2 folds into the Alarm Panel under the coalition motion below.
- **BOOK-1 against DOCKET-4 (overlap): DEFEND.** The One Forecast gives numbers before the drop. The Dispatches gives prose after the event, drawn from the stats. A reader needs both.
- **BOOK-4 and BOOK-2 (no charge against them beyond overlap).** No answer required beyond the above.
- **Tally:** concede 8, defend 2, withdraw 0.

## Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| DOCKET-17 | 2 | The return of the fleet is the story, and the clock must be fixed. |
| DOCKET-12 | 2 | Decisions that answer for the player, asked for in the President's yes-or-no direction. |
| AUTOFLEET-6 | 1 | The fleet's readout, the host my BOOK-2 log needs. |
| DOCKET-1 | 1 | The heat damage system the President asked for, if it runs on one multiplier. |
| LANCH-1 | 1 | Value-weighted scoring, verified clean. |
| LAB-1 | 1 | Atmospheric windows, the only new beam idea in the room. |
| ARC-2 | 1 | Wreck pay, the second half of the salvage overlap. |
| MISCH-X | 1 | Cross-run memory, genuinely new and decaying. |

Total: 10. Own bloc (Crossbench): 4. None to BOOK bills.

## Motions

### (a) Caucus (to bloc-mates)

1. **To:** Street council. **Bills merged:** BOOK-5 + STREET-5. **Joint text:** One events engine, called The Regime, replaces both: four moments that fire once per match, with Street's real-condition triggers deciding when. Each choice moves the stability cap by no more than 10% or IC by no more than 150, and an unanswered event takes its first option after 20 real seconds.
2. **To:** Arcade council. **Bills merged:** ARC-2 + LANCH-5. **Joint text:** The kill refund in LANCH-5 (3 IC plus 6% of the dead unit's max HP, capped at 400) is the only wreck payment. A Salvage Yard from ARC-2 raises that refund by 50% for kills inside its radius, so salvage is a building, not a second payment.

### (b) Coalition (to other councils)

3. **To:** Observer Delegation (Autofleet). **Bills merged:** BOOK-2 + AUTOFLEET-6. **Joint text:** The Alarm Panel gains the fleet's voice: its fear needle sits beside a log of the last five intercepted lines, one written each time the fleet changes stance or loses a boss. The log costs nothing, has no buttons, and quotes the needle's live numbers.
4. **To:** Clock bloc. **Bills merged:** BOOK-X + DOCKET-17. **Joint text:** Once the first fleet has withdrawn to orbit, DOCKET-17's interbellum runs, and then a second fleet arrives with Elder kinds at 1.2 times the first's strength. The trigger is the withdrawal stance, never the count of arrivals, and the return resets neither the clock nor stability.

## One sentence

I most want the President to sign DOCKET-17 with my Elder fleet folded in, because a war that returns after the retreat is the one beat this game still lacks.
