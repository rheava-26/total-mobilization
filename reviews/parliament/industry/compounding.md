# Compounding: make the first minute pay you back where you can see it

*Keeper of the `compounding` seat.*

The Power Plant is already a great deal. It costs 120 IC and 55 MP and returns 7 IC/s, so it pays back in 17 seconds (L4611). The first playtester never found out, because nothing in the game says so. The card shows `120 IC · 55 MP · 6 INF` (L14959) and no return. The tooltip says "Needs a workforce", which hides that the 55 MP is the real gate. The HUD shows one `+N/s` figure (L15273) that changes by 7 and looks like nothing. Compounding exists in the numbers and is invisible on screen. I propose three small pieces of UI and one volume mechanic, so that mass building is what the screen is asking for.

## What the numbers already say

Starting state is 320 IC, 180 MP, +6 IC/s, +4 MP/s (L4937, L9170). A building adds income only once `done` (L9171), so each buy has an 8 s dead window.

| Building | Cost (IC / MP) | Return | Payback |
|---|---|---|---|
| Power Plant (L4611) | 120 / 55 | +7 IC/s | 17 s |
| Housing Block (L4612) | 100 / 26 | +3 MP/s, +4 cap | 9 s of its own MP |
| Extractor (L4618) | 90 / 65 | +4 IC/s | 23 s |
| OTEC Plant (L4619) | 170 / 60 | +9 IC/s | 19 s |
| Current Turbine (L4620) | 55 / 20 | +3 IC/s | 18 s |
| Industrial Combine (L4716) | 300 / 120 | +8 IC/s, +25% build speed | 38 s |
| Dam Section (L4694) | 520 / 60 | +6 IC/s | 87 s |

Fusion Age cuts the Power Plant's payback to 12 s, because the +45% applies to the whole gross income (L4746, L9175). Fusion costs 176 influence after the x1.6 research markup (L4786).

**The first loop has two currencies, not one.** After about the fourth plant, IC income of about 30/s outruns the 4 MP/s that each 55 MP plant needs. A plants-only player is manpower-bound at roughly one plant every 14 s. Housing is the multiplier on the multiplier: it pays back its own MP in 9 s and lifts the plant rate. The playtester's peak of 21–29 IC/s is exactly 6 + three plants. They built the obvious thing a few times, hit a wall they could not see, and moved on to research.

## The design: the Payback Ledger

One idea runs through everything: **every economic choice is shown in the same unit, seconds to pay back, and the game says which currency is the bottleneck.**

### 1. The payback line on the card (S)

- **Player sees:** on ECON cards the third line reads `+7 IC/s · pays back in 17 s`. Housing reads `+3 MP/s · pays back in 9 s`. When manpower is the limit, a second line in amber reads `Short 14 MP: 4 s`.
- **Numbers:** payback is `d.ic / (d.econ.ic × em × ppB)`, using the live multipliers from L9168 and L9175. The card tightens as research lands (17 s becomes 12 s after Fusion). Cards with no return, such as the Dam Section's 87 s, show their number plainly.
- **Enemy answer:** none needed. This is information.
- **Hooks:** the card template at L14959 (`card.innerHTML`), next to the existing `stabLine` and `upkLine`. Reword the Power Plant `ds` at L4611 to "+7 Industrial Capacity per second. Costs 55 manpower."
- **Performance:** arithmetic once per card on the build-bar rebuild, which is not per frame.
- **Tenet check:** it adds information and removes nothing. It is not a cap, and it asks for no per-building attention.

### 2. The buy-next glow (S)

- **Player sees:** during prep, while income is below pace (`paceBelow()`, L7383) and fewer than 12 economy buildings stand, the card with the best affordable payback gets a slow gold pulse. Early on that is a Power Plant. When manpower is the bottleneck it is a Housing Block, with the amber line explaining why. The glow turns itself off above pace.
- **First five buys:** Power Plant, Power Plant, Housing, Power Plant, Housing. The player can follow the glow and win without reading anything.
- **Numbers:** rank by payback in seconds. A manpower shortfall adds its wait time to the plant's effective payback, so the ranking flips naturally.
- **Enemy answer:** none. It is a pointer, not power.
- **Hooks:** `buildBuildBar` (L14948) and `econCount` (L16444), which already counts plants, housing, extractors and factories. Piggyback on the 1 Hz Advisor tick (L9162).
- **Performance:** one ranking of about 8 cards per second.
- **Size and tenet check:** S. It is optional, automatic and off for veterans, which fits the One-Button Law.

### 3. Income you can see grow (S)

- **Player sees:**
  - When a plant finishes, a green `+7/s` floats up from it (`floatText`, L7310) and the IND.CAP cell flashes.
  - The cell shows the doubling count: `+53/s  ×8.8 since start`.
  - A thin income sparkline sits under the figure.
  - A milestone toast fires the first time income doubles (12, 24, 48, 96). Each toast is checked against pace and says `Pace 300: you are at 24. Next doubling in about 40 s at this rate.`
- **Numbers:** the doubling estimate is `ln 2 / (growth rate)`, with growth measured from `G.hist.ic` (L4956, `sampleHist` at L8980).
- **Enemy answer:** none.
- **Hooks:** completion handling in the building update, `#icR` (L15273), and the existing checkpoint toasts at L9361.
- **Performance:** one particle per finished building and one hist read per second.
- **Size and tenet check:** S. It extends the v4.20.3 pace chip. The chip says where you should be, and this says how fast you are moving.

### 4. The Grid: industrial momentum through volume (M)

This is the one mechanic. The ledger above makes the first ten plants legible, but the plant's return is a flat +7 forever. A fortress of 250 buildings should feel like it is accelerating, not plateauing.

- **Rule:** each standing IC-producing building adds **+1% to every Power Plant's output**, with no cap. Forty plants run at x1.4. A hundred run at x2.
- **Player sees:** `GRID ×1.4` beside the income figure, and the Power Plant card reads `+7 IC/s (+9.8 with the Grid)`. Payback on the card falls as you build, from 17 s to 12 s. The building that just made you richer visibly makes the next one better.
- **Fantasy:** this is the President's cover-the-ground fantasy as a formula. Volume is the lever, so the way to win the economy is to cover the ground.
- **Enemy answer:** the bonus lives on standing buildings. Bombardment, bunker busters and Fear's siege multiplier (`fearIcMul`, L8364) all strike industry, and a gutted grid loses the bonus along with the buildings. Scorch zones already scale local IC through `GA.SC_ECON` (L9172). The Grid makes a flattened industrial district hurt more, which gives the enemy a reason to target it. It does not make the army stronger, so there is no power creep. A player buff names the enemy's answer here.
- **Hooks:** the building loop at L9171 already special-cases `b.key === 'powerplant'` and applies `ppB` (L9168). Count IC-producers in that same pass and fold the Grid into `ppB`. Show it in the stats modal (L14913).
- **Performance:** one integer increment inside an existing loop.
- **Tenet check:** it is a bonus for volume, with no cap, no diminishing returns and no nerf. It touches the early game only through plants, and PACE targets (L7380) sit far below the President's peak of 485–1,917 IC/s. Recalibrate them upward only if the first playtester's 40-plant fortress outruns the 300 target.

### 5. Research in the same unit (S)

The coach steered to research first because influence visibly fills. On IC-multiplier research cards, add `= 1.7 Power Plants right now` (Fusion at 27 IC/s) or `= 19 Power Plants` (Fusion at 300 IC/s). The multiplier is worth little at 27 IC/s and a great deal at 300, so plants come first and nothing is forbidden. Hook: the research card text (`eff` strings, L4746–4747) and the `apply` effect values.

### 6. Build a row (M)

Covering the ground costs a click per building. A shift-drag along a flat stretch lays a row of Power Plants, as many as you can afford, and stops at the first unaffordable slot. Hook: the placement click path (`placeBuilding`, L5245), once per click, with `canPlace` evaluated per slot at drop time only. This serves the One-Button Law directly: one gesture, many buildings.

## The three hardest problems

**1. Manpower is a silent second gate.** The loop is IC for plants, and MP for plants and housing. Solution: the card says which is short, the glow ranks Housing above Plant when MP is the limit, and the Power Plant text names its 55 MP. I do not change any prices. The cost of this fix is words, and the problem was words.

**2. The veteran does not need the Ledger, and a noisy Ledger gets ignored.** The President already prints 250–330 buildings. Solution: the glow and the doubling toasts switch themselves off once income is above pace and ten economy buildings stand. The payback line is a single quiet line on three cards. The Grid is a number, not a decision. Nothing needs per-building attention, so nothing can annoy a veteran.

**3. Flat returns stop feeling like growth.** Plant number 30 is +7 on 220, about 3%. Solution: the Grid, the doubling counter and the sparkline make late plants matter and show it.

## Would the first playtester have built more, and understood why?

Probably, with one honest caveat. They would have seen "17 s" on a card, a green `+7/s` float, and a glow on the next buy, so the first five buys are the glowing ones. They would have seen amber "short MP" instead of a stall, so the Housing detour is explained. And the Fusion card would have said "1.7 plants", so research stops looking like the better buy. I cannot promise the playtester reads any of it, and the game still pauses for advisory popups that the `first-ten` seat owns. The point is that the correct order now shows itself on screen, with no popup needed.

## Hot take

The economy was never too generous. It was mute: seventeen-second paybacks existed and the screen showed none of them. Show the return on the card, glow the next buy, and let the Grid reward covering the ground, and a stranger's instinct becomes "more Power Plants" because the screen says so in numbers. Everything else the Industrialization Parliament proposes sits on top of that instinct.
