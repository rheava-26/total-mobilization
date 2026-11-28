# NEW PLAYER COUNCIL: Question Time, Round Five
*Ministry of Recruitment and Civil Defence Training. File slug: `new-player`.*

## 1. Floor speech

Honourable members, the President asks that every unit be named in plain words, so I begin there. A **Falcon** is our interceptor plane, and it exists today. A **Halo** is a laser satellite, also real. A **Hailstorm** is an anti-aircraft gun on wheels. A **bomber** is an enemy flying bomb-carrier that sits high in the sky. Each is in the game now.

The Inspector-General has audited my bills and found two that promise more than the code gives. I have conceded both. My ministry asks the recruit to understand the war, and a recruit cannot be asked to trust a number that is wrong. We will be corrected and we will be better for it.

## 2. Question Time

| Ref | Charge or question | Ruling | Fix and evidence |
|---|---|---|---|
| 1 | NEW-PLAYER-5 Post-Mortem: `lostByType` is a running total with no timestamps, so "42 of 44 died inside 90 s" cannot be computed. | CONCEDE | Verified: the count only increases (title.html L7495) and stores no time. Add a ring buffer `lossLog` of `{t, key}`, written at each loss. |
| 2 | NEW-PLAYER-5: the heat-strip scrub cannot work, because `heat` is a spatial grid. | CONCEDE | Agreed. The jump button scrubs the existing `G.hist` time series, sampled every 2 seconds, and reads causes from `lossLog`. |
| 3 | NEW-PLAYER-7 Fleet Follows: "+9% ships and about twice the guns" is wrong. Clerk's question: will the text be generated live? | CONCEDE | Yes, and it will be. The figure came from an earlier draft of the Alarm formula. The sentence is generated from the live formula, and I drop "twice the guns" because it assumes power rises in step with income. |
| 4 | NEW-PLAYER-7 lesson card: it carries rationale and an imperative ("Keep building"), against the player-text rule. | CONCEDE | The card becomes one generated statement of the live numbers, with no advice. |
| 5 | DOCKET-4 One Forecast (my bill, co-sponsored, with NEW-PLAYER-1 folded in): bands hide the exact countdown, intent label and tier-0 count that the player sees today (HUD `T-Ns`, `tutIntentBlurb`). | CONCEDE | This reverses my Round Four line. Tier 0 keeps the exact fleet figure and the exact countdown. Bands apply only to composition and gambit. A player is never given less than the game gives today. |
| 6 | NEW-PLAYER-6 The Exercise (withdrawn into LORE-4): seeding the threat weights from `killsByType` punishes the player for killing. | WITHDRAW | My bill is withdrawn, so the charge lapses against it. The fix (key the drill on the player's drilled unit families) passes to LORE-4 and needs killer attribution, which no paper yet supplies. |

- NEW-PLAYER-2 Reach Curtain, NEW-PLAYER-3 Ledger and NEW-PLAYER-8 Sub-Tabs: CLEAN, no charge. I adopt the Inspector's rider on NEW-PLAYER-4 Because Chip: refresh at no more than 4 times a second, never per frame.
- DEFEND: none filed. I have no evidence that outweighs the Inspector's on any of my bills.
- Hotkeys: the Sub-Tabs fit alongside them. The sub-chips take the number keys 1 to 9 within the open tab, as navigation only, and nothing needs holding.

**Totals:** 5 CONCEDE, 0 DEFEND, 1 WITHDRAW.

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| AUTOFLEET-6 The Alarm Panel | 3 | The one fleet-growth gauge my bills read. Its clamp, current-input and live-readout fixes are what the player needs to trust it. |
| BOOK-2 The Enemy Speaks | 2 | Keeps the last five fleet lines on screen, so the enemy's intent is read in plain words. |
| BOOK-7 The Witnesses | 2 | Records each lost city with its time and killer. The killer field waits on the open attribution charge. |
| CIVIL-2 The Siren and the Shelter | 1 | The Siren Net warns each district before a strike lands. |
| UNDERSEA-4 The Listening Floor | 1 | Hydrophones (underwater listening devices) give a warning of six seconds per landing. |
| ARC-4 Drop Forecast | 1 | Marks the landing zone ahead of time, which is the forecast idea my bill also holds. |

Total: 10. None to my own bills. None to the Clock bloc.

## 4. Motions

**(a) CAUCUS** (Clock bloc)

- **M1.** To: Pacing Secretariat; Game Feel council. Bills merged: PACING-6, NEW-PLAYER-7, GAME-FEEL-6. Text: One function computes the fleet-growth sentence, its numbers and its band names from the live Alarm formula. The hover, the lesson card, the Curtain Call banner and the Fear Ledger all read that one string, so no rebalance can make them lie.
- **M2.** To: Pacing Secretariat; Game Feel council. Bills merged: NEW-PLAYER-4, NEW-PLAYER-5. Text: The refusal chips and the after-action cause cards read the same reason strings, refreshed at no more than 4 times a second. Losses go into one ring-buffer log that both read, so a recruit is told why, in the moment and afterwards.

**(b) COALITION**

- **C1.** To: Autofleet council; Crossbench (LANCH-6). Bills merged: AUTOFLEET-6, NEW-PLAYER-3, LANCH-6. Text: The Alarm Panel is the only fleet-growth gauge, with its three input bars and live readout. The Ledger is its itemised receipt, and the Fleet Plot becomes an optional zoom of that same panel, not a second meter.
- **C2.** To: Arcade council; Laboratory council; Undersea council. Bills merged: ARC-4, LAB-3, UNDERSEA-4 (with MISSILES-7 by the same logic). Text: Every warning of an incoming landing, air burst or hydrophone contact shows as one chip, with the time left and the zone. Each council keeps its own detector, and none keeps its own alert screen.

## 5. The one bill I want signed

AUTOFLEET-6 The Alarm Panel. Every number my bills show comes from its single formula, and the Inspectors' fixes (clamp each term at zero, track the current input rather than a ratchet, quote the live numbers) turn it into the honest gauge a recruit can trust.
