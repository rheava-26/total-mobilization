# MINISTRY OF THE EXCHANGE: Question Time, Round Five (`market`)

## 1. Floor speech

Madam Speaker. The President says: tons of units, really fast. The Exchange says: yes, and what does it cost? Honourable members, a market is never too strong, only too exposed, so we bring a bill with one price on it. You choose an ideology once, at the start of prep. Choose MARKET and your factories build faster, step by step. Choose COMMAND and you keep the Decrees. You cannot have both in one match. And the fleet reads your order book, so it will send a siege station to price your speed. It is not a button. It is one bet, placed once, and lived with.

## 2. Question Time

Charges are numbered as the Inspector put them. Concessions give the fix.

**Standing Plan (D5), co-sponsored by Market**
1. "Ends the 212k hoard": **CONCEDE.** Exchange outflow is `surplus x mkt x 0.08`, about 56 IC/s at full market-ness. It cannot absorb 850 IC/s. The Plan's sink claim comes out.
2. Auto-placement resets influence momentum: **CONCEDE.** Exempt auto-placement from `infSpent` (L3903), so it does not reset the L7025 momentum.
3. Exchange is winner-take-all: **CONCEDE.** Outflow spreads across the top types by share of kills-per-IC.
4. Exchange fills the army cap, so the player cannot queue a capital ship: **CONCEDE.** Accept the 20% reserved cap slice for hand-queued units. Exchange spends only into headroom above it.
5. No default line: **CONCEDE.** One default line, "Replace losses of what I field", ships when a Bureau stands.
6. The 6% tax runs through upkeep: **CONCEDE.** Bill it to the bank per tick.
7. The Exchange gain of 0.08/s went missing with the Flash Crash: **CONCEDE.** Restore it to D5 as the damper on the kills-per-IC loop.
8. Command and Market question: pay on enemy variety, not raw kills-per-IC: **CONCEDE.** Weight each kill by the share of its enemy kind in the fleet, so a neglected kind pays more.

**Market bills**
9. MARKET-2 Standing Posture: losses burn influence, wins pay IC, stakes reset momentum: **CONCEDE.** Winnings pay in influence. Posture stakes are exempt from `infSpent`.
10. MARKET-3 War Bonds: free second tranche, no repayment, no cap: **CONCEDE.** Principal is repaid from the bank per tick. A 20-second shortfall still defaults. This answers the Bonds question (Q6) as well.
11. MARKET-4 Underwriter: 60% payout stacked with the 70% Reconstruction Corps rebuild: **CONCEDE.** One rebuild credit, the larger of the two, never both (see motion 2).
12. MARKET-4 premiums are inert upkeep: **DEFEND.** The President's third Address says "upkeep lowers income and never drains the bank... intended," and struck this charge as a design choice.
13. MARKET-7 Bourse civic stability written as `+0.3` (really +9 cap points under `mult.stab` x30, L6338): **CONCEDE.** Civic lines write through `econ.stab`, as the Comms Tower does.
14. THE RUN's +4 lasts about 8 seconds, because `stabOffset` decays at `0.5 + 0.1 x mult.stab` per second (L7028). **CONCEDE.** THE RUN freezes outflow and drains 1% per second of banked IC and influence for 40 seconds, unless a Sinking Fund stands. This answers the Bourse question (Q3) too.
15. Bourse influence pays for unlimited Long Gun sections: **DEFEND.** The third Address says "you have so much influence late game... it's only limited by your money," and Bourse sections cost 600 IC each. The Long Gun's heat fix is DOCKET-10's to make, not ours.
16. MARKET-5 Letters of Marque, MARKET-6 cached sats, MARKET-8 Free Port: no charge against these as amended.

**Tally: 13 CONCEDE, 2 DEFEND, 0 WITHDRAW.**

## 3. Ballot

| Bill ID | Votes | One-line reason |
|---|---|---|
| DOCKET-3 | 2 | The Fleet Reads You is the enemy's side of the order book; continuous thresholds fix the cliffs. |
| DOCKET-2 | 2 | The Nerve's published fear slope is what sets the size of the siege station. |
| SCIENCE-6 | 2 | The Fork's one standing choice is the model MARKET-9 copies; its primary-family exploit needs fixing. |
| DOCKET-12 | 1 | The Charter's dial is clean and gives one visible choice per dangerous tech. |
| DOCKET-6 | 1 | Dead Sky Protocol answers the orbital station, once its two EMP definitions merge. |
| PACING-6 | 1 | The Fear Ledger printed on the panel shows the player the growth rule the station follows. |
| INDUSTRY-6 | 1 | Reserve and Repair Depots are a clean volume sink and a repair answer to attrition. (Own bloc: 1 of 5.) |

Total: 10 votes. Own-bloc votes: 1. None to MARKET-9.

## 4. Motions

**(a) Caucus motions (Economy Bloc)**

1. **To:** Command Council (COMMAND-3, and the Command side of Direction 4).
   **Bills merged:** MARKET-9 with the Command ideology side (Command's ID, not yet on the paper) and COMMAND-3 Shock Posture.
   **Joint text:** At the start of prep the player chooses MARKET or COMMAND once. The choice locks when prep ends and shuts the other line's research for the match. Assembly Speed (Market) and Shock Posture (Command) draw on one build-time multiplier, the faster one applying, so they never stack.

2. **To:** Industry Council (DOCKET-8, Reconstruction Corps).
   **Bills merged:** MARKET-4 ghost credit into DOCKET-8.
   **Joint text:** A destroyed building pays one rebuild credit: the larger of the Underwriter's 60% payout or the Corps' 70% ghost rebuild, never both. The credit is spent on the same building type within 90 seconds, and is consumed before any second refund.

**(b) Coalition motions**

3. **To:** Armour Council (ARMOUR-4) and Fortifications Council (FORT-4).
   **Bills merged:** Overlap 1 (auto-rebuilders): ARMOUR-4, FORT-4, and the MARKET-4 credit as the insurance class.
   **Joint text:** One standing rebuild rule for tanks, defence buildings and insured structures. Each class rebuilds at its own rate, 40% to 70% of IC, paid once per loss.

## 5. The one bill to sign

**MARKET-9**, because it is the first bill that answers ideology-shaped research (Direction 4, which no bill answered), it is one choice made once, and it hands the fleet a named, scaling counter (the siege station) instead of a cap.

## 6. MARKET-9 (the Market side of ideology research)

| Field | Entry |
|---|---|
| Bill | MARKET-9, The Open Order Book (ideology choice) |
| The one choice | At the start of prep the player picks MARKET or COMMAND. It locks when prep ends. |
| Line unlocked | Assembly Speed I to IV: a new research branch of four steps, none dangerous |
| Effect | Units from Factory, Barracks and Airbase build 15% faster per step. Four steps give about 1.9 times the output. IC cost and army cap are unchanged. |
| Cost to you | The other ideology's research is shut for the match. Steps cost 96, 144, 208 and 288 influence (raw 60, 90, 130, 180, times 1.6). |
| Enemy answer | Orbital Siege Station (PROPOSED). The fleet reads your order book. Its pressure rises continuously with units fielded above baseline. While it stands it drains income and the stability cap. Only weapons that reach the space band can hit it. |
| Tenet | A buff with a named answer. Nothing is capped. |
| One-Button | The choice is made once. Steps research through the existing queue. The station answer is automatic. |

**Annex (Clerk's notes)**
- **Honest pushback on "tons of units":** under the army cap, speed buys turnover and refills, not a bigger army. That is the right fantasy for attrition: report 7 lost 81% of its units, and refill speed is what answers that.
- **Code grounding:** `queueUnit` L4619 (build-time multiplier; Space Centres excluded, since `orbCapUsed` binds them); `armyCap` L3803; `SPACE_Y` L1542 (22% of world height, the station's band); `stabOffset` decay L7028 (the station uses `econ.stab`, not `stabOffset`).
- **Numbers to tune (PROPOSED):** station drain of 0.5% of IC income per 10% of output above baseline; it is continuous, with no threshold.
- **Research:** four non-dangerous steps, 14 seconds each. Combo with Command's line is the caucus motion's job.
- **Size:** M, about 180 lines. **TM1.**
- **Interactions:** Command side (motion 1), COMMAND-3 (shared build-time stack), DOCKET-2 (the station's size rides the fear slope), DOCKET-3 (the fleet reads your order book).
