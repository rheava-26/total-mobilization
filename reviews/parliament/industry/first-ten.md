# first-ten: one coherent first-run flow

*Keeper's paper for the first-ten seat. The first playtester lost three rounds in 13 to 34 seconds of combat, and the game was not unfair. It was loud. Popups stopped the clock, Esc stopped the clock, three screens gave three rules for losing, and the one hint that mattered pointed at the wrong building. Most of what they needed was already in the file. It was spread over six systems that do not talk to each other. My design merges them into one thing, the Opening, which has one owner, one pause rule and one source of truth for text. It also gives the T-20 s check and the rewind a single teaching job.*

## The design: the Opening

### 1. One pause rule: only you pause the game, except for three things

Today at least six systems freeze the clock on their own: the event popup (L1737), lesson cards (L16143), the T-20 s diagnosis (L16375), the drop check (L7407), the research tree (L14272) and the Esc fallthrough (L15719). A new player cannot tell which stop they caused. The first playtester said "the advisor kept pausing us with tips".

- **What the player sees.** Nothing pauses on its own except the three things that decide the match: the research tree they opened themselves, the T-20 s check, and a desperate-measure offer (the L1737 event, because it asks for a choice). Lesson cards and advisor tips never stop the clock. They appear as a docked card top-centre with a visible 12-second drain bar. Any click or Esc dismisses the card, and it is logged in a "Lessons" strip in the manual.
- **Numbers.** `LESSON_GAP_S` stays at 25 game-seconds (L15982). Cards queue, never stack, and a card that expires unseen is re-offered once.
- **Why this is safe.** In `fireLesson` the pause is one line, `if (!G.turnMode && !G.paused) {...}` (L16143). Removing it and driving `resume` from a timer keeps the rest of the function. The spotlight overlay already carries `onComplete`/`onSkip`.
- **Enemy answer.** Not applicable. This is a UX fix, so there is no balance risk and no enemy change.
- **Cost / size.** Negligible performance cost. Size S.
- **Tenet check.** It denies the player nothing and removes per-event attention, which is the One-Button Law applied to reading.

### 2. Esc backs out before it pauses

`hkEscape` (L15692) already backs out in the right order: targeting, placement, terrain, strike, produce, modals, allies, drawer, selection. The first playtester still saw the pause menu "many times", so the cases that fall through to L15719 need finding. Two stand out:

- While the tutorial overlay is in `tut-action` mode, the first guard (L15693) returns early only when the overlay is not in action mode. The spotlight's own Esc handler (L16254) calls `skipSteps` and swallows the key, so a stray Esc kills a step the player wanted.
- Right after a research or toast sequence, nothing is selected and nothing is open, so a second Esc lands on `openModal('pauseMenuModal')`.

**Fix.** Esc never opens pause on its first press after anything closes. The pause menu needs Esc held for half a second, or P, or the on-screen button. The tutorial Esc becomes "hide this step" with the step restored from a corner chip. Size S.

### 3. Guidance modes become a ladder with one default

`TUT_MODES` (L1143–1157) offers six modes, and the default is `TUT_DEFAULT` with every flag off (L1157). A stranger who clicks past the prompt gets no help. The prompt can also be suppressed forever by `tm_noTutPrompt` (L1166).

- **What the player sees.** First launch picks GUIDED automatically, with the prompt as an opt-out, not an opt-in. "Watch a video" is removed, because it is a stub that does something else (L1144). Seven rows become four: Guided (default), Streamlined, Oversight, Off.
- **The ladder.** Guided runs the light hand-hold (L16100 steps), lessons docked as in section 1, and the T-20 s check. Streamlined hides unbuilt categories with `tut-hidden` (L15888). Streamlined is the currency-at-a-time answer: IC first, then Manpower when the first Factory lands, then Influence when the first Lab lands. That reveals the cells in the order the President plays them, and the staircase seat owns the exact order.
- **Tenet check.** Anything hidden reveals itself and nothing is capped. This is optional and automatic by default.

### 4. "How to Play" is a first minute, not a manual

The menu button `data-act="tutorial"` (L494) opens the 9-section Field Manual. The first playtester called it "a long list".

- **What the player sees.** How to Play opens a 5-card carousel, each card one sentence plus one picture: build Power Plants; open Produce; queue units; watch the countdown; hold the cities. It ends with a "Start a Recruit match" button. The Field Manual moves to a second button, "Reference".
- **Quick Start (L836–845)** stays as the reference's top block but is rewritten from the same five strings, so the carousel and the manual cannot drift apart. Size S.

### 5. Text that agrees with itself: one `LOSS_RULE`

Three screens give three rules:

| Place | Line | Says |
|---|---|---|
| Quick Start step 5 | 845 | "Lose them all — or hit 0 stability — and it's over." |
| Stability tooltip | 926 | "At 0 soldiers begin to desert. Stability never ends the game." |
| Advisor `stabLow` | 16461 | "if it hits zero your own people finish you." |
| The code | 9469, 9481 | Cities only; stability below 30 is Total War, and at 0 soldiers desert. |

The code is right and the text is stale. **Fix:** define one `const LOSS_RULE` string and one `STAB_RULE` string, built once and interpolated into L845, L926, L14214 (the tip), L16130 (lesson) and L16461 (advisor). A headless test greps the built page for the retired phrases "hit 0 stability" and "finish you". The defeat banner at L9469 stays "ALL CITIES LOST OR OCCUPIED", and the first playtester's confusion goes away once the manual says the same. Size S.

### 6. Unlock hints name the building that makes the unit

`showResPopup` (L6076–6085) picks one of two stock lines: "build it now from the PRODUCE menu" for units, "place it now from your build bar" for buildings. Space Age (L4747) unlocks only two buildings, `spacestation` and `deepore`, so the hint was true and useless. The units come from the Space Center (`spaceport`, L4629, `prod: 'space'`), which needs the `orbital` research, and nobody told the first playtester.

- **What the player sees.** The popup's second line is built from data: for each unlocked unit, the `prod` building that makes it, whether that building is standing, and whether it is missing a prerequisite. For Space Age: "Space Station and Deep-Ore Excavator are on your build bar. Orbital units launch from a Space Center, in Produce." If the player owns no Space Center, the line ends with a pulsing build-bar card. With one, it says "Space Center ready. Queue satellites in Produce."
- **Same data feeds** the disabled build-button tooltip, using `bldLocked` (L5240). The CANNOT BUILD HERE toast (L5249) gains a reason, which needs `canPlace` (L5223) to return a string instead of `false`, for example "needs a resource node", "needs deep water", "overlaps a building" or "the Dam Section must touch the chain". Cost: one extra string per failed placement, no per-frame work. Size M, because `canPlace` has many callers.

### 7. The T-20 s check teaches; the rewind makes the lesson stick

The first playtester called the T-20 s check "one of the best ideas in the game". It is also where the loss becomes a plan. Today it fires once (`T.readyShown`, L16396), only when `T.diagnosis` is on, which means only in Guided (L1149). It is also the one pause that is earned.

- **Make it first-class.** The check runs in every mode except Off. Its gap list is the same `READY_REASONS` (L16030) the HUD readiness pill uses, so the check is the pill's summary, not a second opinion.
- **Teach the cause.** Each gap gains a "why it matters" half-line and a link, for example `noSpaceReach` (L16037) says "Orbital units launch from a Space Center. Build one in PROD", which is the sentence missing from round 3.
- **Rewind as the teacher.** The drop check (L7405) and `rwPick` (L7397) already hold snapshots every 13.5 game-seconds, 11 deep, and a Rewind 300 s target. I would make the check say, in the first match only: "If this goes badly, you can rewind to T-300 s and build differently." After the first defeat, the end screen shows one line from the check ("Income 21 IC/s against a pace of 300") above the Rewind button. The player learns that prep is a place you can go back to, and the check becomes the first thing they read next round.
- **Cost.** Snapshots exist already; the work is text and one flag. Size M.

## The three hardest problems

**1. A lesson that no longer pauses might never be read.** Docked cards can be missed, and some lessons, such as Momentum and Snap-Back, are only worth reading at the moment they fire. *Solution:* separate "explains the rule" cards (cycle, army cap, stability), which dock and expire, from "you just did a thing" cards (momentum reset), which attach to the HUD cell they name and pulse it. Neither pauses. Both are logged in the manual's Lessons strip, so a missed card is findable. The research tree remains the one place the game stops on purpose.

**2. Text that agrees with itself is a maintenance problem, not a writing problem.** The contradiction exists because the same rule is typed in six places (L845, L926, L14214, L16130, L16461, and the changelog). Rewriting them once fixes today only. *Solution:* single-source strings plus a headless text lint in the existing boot check. It fails on retired phrases and on any currency name used in a lesson that the player has not yet been shown. The lint is the real deliverable.

**3. Revealing currencies one at a time clashes with veterans and with the President's own prep.** The President plays all five stages at speed. A hidden Influence cell would annoy them, and a revealed one would overwhelm a stranger. *Solution:* reveal is a Guided and Streamlined behaviour keyed to first purchase, not a global one. A returning player is detected by the `tm_noTutPrompt` flag, or by one finished match in local storage, and gets the full HUD at once. Hidden cells still tick in the background, so nothing is capped or delayed, and the staircase seat owns the order.

## Would the first playtester have built more, and understood why?

Yes, in three ways. They would have been left alone for the first minute, because nothing would have frozen the clock. They would have read the same rule about losing everywhere, so they would not have felt that the game was lying. And Space Age would have told them what to build next, so round 3 would have fielded a Space Center before T-20 s. But I would not claim this alone fixes the economy complaint. It teaches where to spend, and the retooling, compounding and staircase seats make spending the obvious thing. My seat stops the game from talking over them while they learn it.

## Hot take

Every popup that freezes the clock for a new player tells them the game is more fragile than it is. The cheapest first-ten-minutes fix is to stop pausing, say one true thing once in one place, and let the T-20 s check and the rewind carry the weight of "here is how you lose". If the President ticks one box from this paper, it should be the single-source loss text, because a player who cannot trust the manual will not trust the advisor either.
