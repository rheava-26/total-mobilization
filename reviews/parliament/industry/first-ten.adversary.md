# first-ten: Adversary

**Verdict.** The paper's code reading is mostly sound, and once v4.20.5 lands what is left is a sensible tidy-up of the first minute. It still misses the first playtester's real loss: they built 3 to 5 buildings because nothing told them buildings are the spend, and a quieter, truer tutorial does not do that. The strongest additions are the single-source rule strings with a lint, and making the T-20 s check run outside Guided.

## Fact-check

- **Correct:** L494 (How to Play button), L845 ("hit 0 stability"), L926 and L14214 ("Stability never ends the game"), L16461 ("your own people finish you"), L9469 (cities only), L9481 (comment "Stability never ends the game"), L1737 (event pause), L16143 (lesson pause, exact line quoted), L16254 (spotlight Esc calls `skipSteps` and swallows the key), L15719 (`openModal('pauseMenuModal')` as the last fall-through), L15693 (tutorial guard), L1157 (`TUT_DEFAULT`, mode 0, all flags off), L1166 (`tm_noTutPrompt`), L15982 (`LESSON_GAP_S` 25), L4629 (spaceport, `prod: 'space'`), L4747 (Space Age unlocks `spacestation` and `deepore` only), L5249, L7407 (drop check pauses), L14272 (tree auto-pause), L16375 (T-20 s pause), L16030/16037 (`READY_REASONS`, `noSpaceReach`), L7397 (`rwPick`).
- **Wrong or off:** `T.readyShown` is set at L16399-16400, not L16396 (that is a `gaps.sort`). The showResPopup hint branches are at L6082-6083; L6076 is the end of an unrelated function. Rewind is not "about 300 s back": `RW.TARGET` is 135 and `STEP` 13.5, `MAXN` 11 (L7385). L1737 is an event popup with choices; calling it a "desperate-measure offer" is a gloss.
- **Internally inconsistent:** the paper lists the drop check (L7407) among six clock-stoppers, then leaves it off the three allowed pauses while building section 7 on it. It also says "stability never ends the game" is the true rule, yet the Quick Start (L845) and `stabLow` (L16461) text is exactly what v4.20.5's stale-tip fix touches.
- **Unverifiable:** the "one finished match in local storage" signal names no key that exists.

## What v4.20.5 already did

Loss text, Esc backing out, Space Center naming in unlock hints, toast clearing, disabled-button reasons, stale tips, and non-guided advisories that pause: that is sections 2, 5 and 6, and half of section 1. Section 5's contribution beyond the patch is the single-source constants and the lint. Section 6 adds only the `canPlace` reason strings. Section 2 adds only the hold-to-pause rule. Judged on the remainder, the paper is smaller than it looks.

## Attacks, in order of severity

1. **It does not touch the first playtester's actual failure.** They had 21 to 29 IC/s, manpower at cap, and 5k to 11k IC earned against 2.4k to 7.4k spent. The paper says so itself ("This alone does not fix the economy complaint") and then calls it a first-ten-minutes design. The Opening needs one sentence that fires when IC banked is high: "You have 9,000 IC unspent. Buildings are how you spend it." The thin-economy warning (v4.20.2) and the pace chip (v4.20.3) already say income is low, but nothing says what to do. The carousel's cards 1 and 2 ("build Power Plants; open Produce") are the only content that does, and it sits behind a menu button the first playtester complained about.

2. **Un-pausing lessons trades an annoyance for a miss.** The first playtester lost in 13 s. A docked 12-second card during a match that already lasts 13 s will be read by nobody, and the paper's own hardest problem 1 admits it. The pause did one useful thing: it taught while nothing was lost. The risk is real for the first prep, where there is no time pressure and a pause costs nothing. Fix below.

3. **Guided as the silent default is the one change that adds a gate.** The Guided preset (L1151-1152 region) sets `diagnosis: true`, `lessons: true`, `tips: true`. Making it automatic puts a hand-hold and a T-20 s pause in front of every new match, including the President's test matches and any returning player on a fresh browser. The paper's detection (`tm_noTutPrompt`, "one finished match") is the only protection, and the second signal has no named key. A veteran on a cleared profile gets slowed down.

4. **Removing "Watch a video" is true but trivial; collapsing six modes to four loses presets.** `heavy` (L1146-1147) is the only mode with `babyFleet: true`. The paper deletes it without saying where the baby fleet goes, and Recruit is already the new-player default per v4.20.2. That is a tenet-adjacent cost: it quietly removes a difficulty softener.

5. **Currency-at-a-time reveal duplicates what exists.** `hideUnimportant` and `G.tut.revealed` (L4944, L14925) are already a progressive reveal keyed to categories. The paper adds a second reveal, per currency, and hands the order to another seat. Two reveal rules is the same disease the paper diagnoses in the loss text.

6. **The `canPlace` change is sized M but touches every caller.** Returning a string from a function whose truthy result means success invites a bug where a reason string is read as `true`. `canPlace` is also called in the placement preview each frame. The disabled-button reasons in v4.20.5 may already cover the common cases.


## The veteran

The President builds 250 to 330 buildings and never meets the Opening if detection works. The risk is the T-20 s check running in every non-Off mode (section 7): the President plays with tips and readiness panels, and a modal at T-20 s is exactly the pause that interrupts the final spend. It must be one non-pausing line when no high-severity gap exists.

## What to keep

- **One source for rule text, with a headless lint** for retired phrases. This is the only thing that stops the next contradiction, and it costs nothing at run time.
- **The T-20 s check as the pill's summary**, built from `READY_REASONS`, so the game has one opinion about readiness. The first playtester praised it.
- **"Why it matters" half-lines** on each gap, especially the Space Center sentence.
- **The cause-versus-one-time split** in hard problem 1: cards that explain a rule versus cards that react to an action.

## Amended design

1. Keep section 5 whole (constants plus lint) and section 7's gap sentences; drop sections 2 and 6 to what v4.20.5 left over.
2. Lessons stay as they are during PREP, where a pause is free, and dock without pausing once the invasion timer starts or the clock is below T-30 s.
3. Add one "unspent" line: when banked IC exceeds twice the cost of the cheapest buildable item for 20 s in PREP, show a single non-pausing toast naming Power Plant and Factory.
4. Fold How to Play into five cards, but link the final card to a live Recruit match, and keep the Field Manual one click away.
5. Do not auto-select Guided for anyone with `tm_noTutPrompt` or a completed match; name the exact storage key before building.
6. The T-20 s check pauses only when a high-severity gap exists; otherwise it is a toast.
7. Keep `heavy` and `babyFleet` and merge only the video stub away.
8. Reuse `G.tut.revealed` for currencies and do not add a second reveal rule.
9. Return `canPlace` reasons through a separate `placeWhy(key, wx, ug)` and leave `canPlace` boolean.
10. Correct its line numbers and the 135 s rewind target.
