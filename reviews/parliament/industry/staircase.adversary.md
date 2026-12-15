# Adversary paper: staircase

**Verdict.** The stage label on the pace chip is the right idea and should ship. Hiding currencies behind a five-step state machine is the wrong delivery: it is gated on thresholds the first playtester can never reach, it hides stability and defence while the opening bombardment is the thing that kills them, and it leans on a "new player" switch that does not exist.

## Fact-check

- `PACE.target` at L7380 and `paceNow()` at L7382: **correct**. Targets are recon 120, decap 200, invasion 300, glass 400.
- Pace chip HUD at L945 and its colour rule at L8854: **correct**.
- HUD cells at L923-L927, L942-L946: **correct**. The cells are static markup with no hide hook.
- `tutRevealTick` at L16409: **correct**, the function is at L16410. `tutAdvTick` "around L16470": **wrong**, it is at L16490. L16470 is a tip body.
- `lock()`/`unlock()` and `tut-hidden` at L16158-L16159: **correct**. `lock()` takes a selector and only hides if `hideUnimportant` is on, so it can hide a cell. Nothing calls it on a HUD cell today.
- Reveal tick gates build categories (L16420-L16424): **correct**, but it is gated by `G.tut.hideUnimportant` (L16411). That flag is `false` in the default settings (L1157) and `true` only in the STREAMLINED preset (L1151). So a staircase of build tabs already exists as an opt-in mode. The paper never says so.
- "Stage 2 begins at 40% of target, about 20 IC/s": **wrong**. 40% of the recon target is 48, and of invasion 120. The example chip `21 / 60` matches no target in the code.
- "`tm_matches` under 3 makes it the default for new players": **wrong in effect**. L4970 only counts matches and fires one toast for the first three. Nothing reads it to choose a guidance preset, and `pendingDiff = 'recruit'` (L14184) is a difficulty, not a guidance mode.
- `noBombardDefense` at L16033 "walks `G.buildings` per city": **unverifiable as stated**. The row's text says "no anti-missile interceptors", a global test. A per-city "covered" check is new code, not a reuse.
- `STABLE FOOTING` at L16511-L16512 is a pausing spotlight: **correct**. `armyCap()` at L5166, `mpCap()` at L1277, `INF_CAP()` at L10200, `combatWeight()` at L5933: **correct**.
- Rewind: `rwClone` clones all of `G` (L7388, L7400), so `G.stage` rewinds. **Correct.** The DOM class that hides a cell is not in `G`, and `rewind()` only calls `buildBuildBar` and `syncHUD`. Hidden cells must be re-derived on rewind. The paper says only "rewind safety".
- `TUNE` at L15965-L15966: **correct**.

## Attacks, in order of severity

**1. The stage-1 gate is out of the first playtester's reach.** Their peak income across three matches was 21-29 IC/s. Stage 1 is done at 40% of target and six ECON buildings: 120 IC/s on the default invasion intent, 48 on recon. That is two to five times what they ever reached. The overlap rule reveals stage 2 at "40% of stage 1", but the paper never defines that mark, and any reading of it still needs income they never had. Their match: five buildings, one cell, a red chip, and Manpower, Influence and DEF still hidden when the bombardment lands in 13 s. The design reaches them with a number and a verb, then strands them on step 1 with no path to defence.

**2. It hides the thing that kills them.** Stage 4 is the first time defence is revealed, and the stage list puts it after Power, Hands and Mind. But the existing tick reveals DEF at 19.5 IC/s (L16421), and `noBombardDefense` is the single most predictive loss reason in the evidence: all 7 cities fell. A gate that moves DEF later makes the failure the playtest recorded more likely, not less. Stability is also hidden until stage 3, though it is the source of influence and the "stability collapse" loss condition. Hiding a loss condition is the opposite of the playtest's "the game's text disagrees about how you lose".

**3. It is a withholding mechanic, and the paper's own defence is thin.** "Nothing is capped" is true, but the tenet is the game saying yes. The first playtester's manpower sat at 900 because they did not know what to spend it on. Hiding the cell fixes that by removing the question, not by teaching the answer. They reach stage 2 holding an unspent 900 manpower they never saw.

**4. The veteran switch does not exist.** Staircase "rides the guidance presets" (L1142-L1157) and defaults on for new players. But there is no new-player detection, only a toast counter. Building it means a settings flag, a first-run default and a migration for `tm_tut`. That is not free and not "M".

**5. It overlaps work already shipped.** `thinEconomy` (L16031), the three pace warnings (L9361), the T-20 s check and STREAMLINED reveal already cover stages 1, 2 and 4 as text. The paper's "reuse" claim is honest, but it means the new content is the stage label, the HUD hiding, and the stage 3-5 chips. Most of the cost buys the hiding, which is the contested part.

**6. Size is understated.** "M" covers a stage machine, HUD hiding, five chips with different units, copy for five stages and three intents, rewind re-derivation, and a per-city coverage scan. The chip units are the hard part: `0.8 / 3 factories-worth` and `cities covered / cities` have no formula in the paper.

## What to keep

- **The stage label on the chip.** One line saying which number matters now is the cheapest fix in the Parliament, and the Keeper is right to call it the one thing to ship.
- **The chip following the active stage**, with a tooltip naming the next one.
- **The 3-second beat, no pause.** It answers the pausing-popup complaint.
- **Stage skips are free.** Never a gate, only a spotlight.
- **The mapping to the President's own order**, which gives the veteran nothing to unlearn.

## Amended design

1. Keep all HUD cells visible. Do not hide currencies or tabs.
2. Add `G.stage` (1-5) derived each second in `tutAdvTick`, forward-only, as the paper has it.
3. Relabel the pace chip with the stage and its number. Thresholds are fractions of the *existing* pace curve at the current time (`paceNow()`), not of the end target, so a 25 IC/s player is amber on stage 1 and can advance.
4. Pulse, not hide: the cell for the active stage gets a glow and a one-line tooltip. Cells for later stages dim slightly with the existing `tut-locked` look, but stay clickable.
5. Stage 4 reads the existing `noBombardDefense` test (global) and adds a per-city count only for the chip text.
6. The stage-change beat is a toast and a chip flash. No pause.
7. Guidance default: set `tm_tut` to a new "STAIRCASE" preset on the first run only (no stored `tm_tut`), and leave existing players untouched.
8. The 40% overlap rule is dropped. The chip shows the lowest unfinished stage.
9. Re-derive the dim and pulse classes after `rewind()`.
10. Ship it as S, behind one setting, and leave hiding to the existing STREAMLINED preset.
