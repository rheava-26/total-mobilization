# Staircase: the President's prep as the game's own structure

*Keeper of the `staircase` seat.*

The President's prep is a staircase: money, then bodies, then influence, then cap, then print. The first playtester stood at the bottom with all five currencies in their face and no sign of which to climb first, so they climbed none. Right now the HUD shows everything at once (L923-L927, L942-L946), and the pace chip measures only the first step (L7380-L7383, L8854). My design makes the five stages a real state machine. Each stage reveals one currency, points the pace chip at that stage's number, and ends with a clear "done, next" moment. A veteran is not asked to follow it, and the game pays a veteran for the same order anyway.

## The system: `G.stage`, one number from 1 to 5

`G.stage` lives on `G` (so rewind snapshots it for free, L7384). It advances only forward and only on a condition the game can see, never on a click. It runs in the 1 s advisor tick (`tutAdvTick`, around L16470), beside the existing reveal tick (`tutRevealTick`, L16409), which already does the same trick for build categories.

| Stage | Name | Revealed | Pace chip shows | Done when |
|---|---|---|---|---|
| 1 | Power | IC cell, ECON tab | `IC/s now / target` | income at 40% of target and 6+ ECON buildings |
| 2 | Hands | Manpower cell, PROD tab | `ground weight / manpower-funded cap` | 2 Factories running, MP at 60% of cap |
| 3 | Mind | Influence + Stability cells, TECH tab | `influence spent / what banked` | first research paid in full |
| 4 | Shield | Army cell, DEF tab | `cities covered / cities` and `cap used` | every city has interceptor cover and Housing count rose |
| 5 | Print | all, Strikes | `army weight / cap` | cap is 90% full, or influence runs dry |

Targets scale by intent, as `PACE.target` does now (L7380). Stage-1 uses the existing `paceNow()` curve. The others reuse `armyCap()` (L5166), `combatWeight()`, `mpCap()` (L1277), `INF_CAP()` (L10200) and the `noBombardDefense` check (L16033).

### What the player sees

**Currencies one at a time.** In Staircase mode the topbar starts as the IC cell alone, plus the countdown. The other cells carry a `tut-hidden` class, the same hook `lock()` and `unlock()` already use (L16158-L16159). Each stage's reveal is a toast and a pulse on the new cell, like the existing "PRODUCTION available" line (L16420). The existing reveal tick gates build tabs (L16420-L16424); this extends it to HUD cells, so the build bar and the HUD open in lockstep.

**The pace chip follows the stage.** It is one chip with a stage label, `1 POWER  21 / 60 IC/s`, then `2 HANDS  0.8 / 3 factories-worth`, and so on. The colour rule stays green/amber/red (L8854). A tooltip names the next stage so the first playtester can see the road. Today's three prep warnings (L9361) keep their timing but speak about the active stage: "Income is 21. The fleet needs about 300. Each Power Plant pays for the next one" in stage 1, and "You have 900 manpower and 0 Factories" in stage 2.

**"You're done, next."** When a stage's condition clears, play a 3-second beat, not a pause. The chip flashes, a short toast says what changed and what comes next ("Power is online. Manpower is your next number: Factories turn it into an army"), and the next cell fades in. No spotlight and no pause. The playtest flagged pausing popups, and one of the five beats already existed as a pausing card (`STABLE FOOTING`, L16511).

**Stage skips are free.** If a player researches at 0:30, nothing locks. Stage 3 simply reveals early if influence reaches 30 and the player opens the tab; the chip shows the lowest unfinished stage, and a toast says "Power is still your bottleneck". A stage is never a gate, only a spotlight. This keeps the One-Button Law: you can ignore it all and the game still plays.

## Per-stage detail

**Stage 1, Power (S).** Done is the existing `READY_REASONS.thinEconomy` inverse (L16031). The player sees 13 IC/s become about 60 with six buildings. The enemy's answer: nothing yet, since stage 1 is prep. The tenet check: no cap and no tax, only a number to chase. Cost: one comparison per second.

**Stage 2, Hands (M).** Manpower reaches the cap and sits there (the playtester's report). The pace chip counts Factories and queued ground weight, so manpower at 900 with an idle army reads red: "Manpower is full. Print ground units." A one-line unlock hint on each Factory card says "Builds ground units. Costs manpower, no influence" (the `unlock hints` gap in the report). Hook: `tutCountB('factory')` (L16086) and `combatWeight()`. Enemy answer: the opening orbital drop punishes an empty field, so nothing needs inventing; that is the point of staging it second. Cost: trivial.

**Stage 3, Mind (M).** The influence cell appears with its ×N.N momentum (L15280), then the research button unlocks (L16511 already does). Done is "one research fully paid", which kills the "coach steers to Fusion at 1:00" trap: Fusion is fine at stage 3, not stage 1. The chip shows banked influence against the 1.6× cost of the cheapest useful node. It teaches saving, because the snap-back (L9226) is visible. The President's rhythm is explicit: spend on Labs and research, plus some Airbases, Factories or Shipyards, then wait for influence to build. The chip reads "Influence ×2.4, 140 banked" and turns green when a node is affordable. Tenet: influence is not capped or taxed here, only revealed late.

**Stage 4, Shield (M).** The Army cell appears, with weight over cap. The chip shows covered cities (reusing the `noBombardDefense` test, L16033) and cap headroom. The done moment is when the last city has an interceptor or CIWS and Housing has raised the cap. This replaces "all 7 cities fell to the opening bombardment" with a visible checklist. It reuses `READY_REASONS` instead of duplicating it. Enemy answer: it is the answer to the bombardment, and stage 4's whole job is to make the player the one who answers.

**Stage 5, Print (S).** Everything is revealed, the chip is the army fill, and spending the last influence ends prep thinking. At 90% cap the chip says "Full. Housing raises the cap, and more manpower fills it." Strikes unlock (they already unlock at 60 s, L16421). This stage is where the T-20 s check (L16397) and the rewind (L7404) live; they keep their jobs.

## Staging for a veteran

Staircase is a guidance mode, not the game. It rides the existing guidance presets (L1142-L1157), and it is the default only for new players (`tm_matches` under 3, the counter already written at L4970). Operators see every cell and the original pace chip. Their stage is still tracked silently, so the after-action report can say "stage 3 reached at 1:10" and the one-line chip can be switched on in settings. The President's own prep order happens to equal the stage order, so the veteran just plays it.

## The three hardest problems

**1. Locking currencies must never feel like withholding.** The risk is a hidden cell that reads as "the game denies my toys". The fix: a cell appears the moment it matters, not on a timer, and the first reveal comes within 10 seconds of starting (stage 2 begins at 40% of target income, about 20 IC/s). A hidden cell has a visible lock hint on its tab (`tut-locked`, L15885), so the player knows the thing exists. Nothing is capped or nerfed; this is only a reveal order, and a veteran skips it.

**2. The five stages share one countdown, but each needs its own time.** A 135 s decap prep leaves 27 s per stage, which is too little to climb one. The fix: stages overlap. Stage N+1 reveals on stage N's 40% mark, not its completion, and the chip tracks the lowest unfinished stage. Prep length then sets the pace, not the stage count. Recruit (450 s) gets room; Officer and General get the compressed version, where stages 1-2 happen in parallel. The pace targets (L7380) stay, so no new tuning surface beyond five thresholds in `TUNE` (L15965).

**3. Done conditions must be measurable and cheap.** Every check I named reads a value the frame already computes (`icR`, `mp`, `inf`, `armyCap()`, `tutCountB`), so there is no new scan. The risky one is "cities covered", which walks `G.buildings` per city. `noBombardDefense` already does it (L16033), and I would cache its result in the 1 s tick it already runs in. Total cost: five integer comparisons and one existing loop per second, with no new allocation. Rewind safety: `G.stage` and `G.tut.revealed` sit inside `G`, so a rewind to 300 s re-reveals correctly.

## Would the first playtester have built more, and understood why?

Yes, because the playtester's failure was a menu of everything and no verb. Stage 1 gives a single number and a single verb, "build Power Plants", and the chip shows it climbing. That playtester had 21-29 IC/s after three matches and 3-5 buildings; a chip reading `21 / 300` in red from the first minute explains why. The coach's research-first steer is also fixed at the source: research is not revealed until stage 3, and influence at that point is something the player has watched accumulate. The 16-22k manpower earned and 0.8-1.3k spent becomes the stage-2 chip going red at the cap. Each lesson the playtester missed is now one beat long.

## Size and risk

Total size: **M**. The state machine and chip relabel are S, HUD-cell hiding is S (hooks exist), five stage thresholds and toast copy are S, and tying warnings to the active stage is S-M. Copy follows the style rule: short declarative lines, no history words, no capitals for emphasis. This paper claims no enemy changes, because it adds no player power; it only orders what the player sees. The design tenet is untouched: nothing is capped, nerfed or taxed.

## Hot take

The pace chip was the right idea measuring the wrong thing: it tells a stranger how far behind they are on one number and never what the next number is. A staircase turns "you're losing" into "you're on step 2", which is a game, and it costs almost nothing because every reveal hook already exists. If we ship only one thing from this Parliament, ship the stage label on the chip.
