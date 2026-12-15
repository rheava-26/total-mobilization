# Adversary paper: retooling

**Verdict.** The instinct is right and the opening is strong: a pulsing button that turns idle influence into income in one click is the on-ramp the first playtester lacked, and districts need no placement. But the paper's numbers make Power Plants obsolete rather than the graduation, and its enemy answer cannot fire until after the bombardment that killed all seven cities.

## Fact-check

- **Correct:** `buildCity` L5035 and the landmark districts (`powerplant`, `factory`, `airbase` at L5040). `damageDistrict` L5063. `cityStabPenalty` L5908 (it penalises held cities and unreplaced lost structures, so "permanent" is loose). `cityRecruit` L5099 and `CITY_RECRUIT_MP = 0.5` L5090. `armyCap` L5166. `paceNow` L7382. `registerInvestment` L8297. `_icGross` L9176 as Fear's industry input. `em = 1 + G.mult.econ` L9175. `infCostOf` L5237, `rotaryworks` L4698, Power Plant L4611 (120 IC, 55 MP, +7 IC), `depot` L4615, `otec` and `tidalturb` L4619–4620, `READY_REASONS` L16030.
- **Wrong or misleading:**
  - `registerInvestment` "adds an answer with no other wiring" (header L8293–8295) covers granting a hull group, doctrine or station through `grant(band, ax)`. Nothing in the registry changes where bombardment lands. Retargeting needs new code in the shell picker. The nearest precedent is `aurabomb` (L8478), a four-minute preference for Radar and Ammunition Depot clusters.
  - `fearSchedule` (L8340) refuses grants while `G.invTime < FEAR.MIN_INV_T` (20 s), then waits `FEAR.GAP` (90 s) between grants. Interdiction therefore cannot shape the opening bombardment, which is the thing that killed the first playtester. At the first playtester's 21–29 IC/s against `BASE_I = 24`, Industry Fear barely registers. Retooling raises it, which is a real feedback loop, but one that arrives late.
  - "Influence from `infBonus` is multiplied by stability and momentum" is correct (L9227). But districts at +0.10/s each is 3.4 influence/s from 34 districts against a base of 2.0. That is nearly tripling the research currency from one press, which the paper never mentions.
- **Unverifiable:** "34 districts" and "Tier III about 260 IC/s". District count is `max(3, round(w/42))` per city, so it depends on seeded widths, and the first playtester's seven cities are not a fixed number. The 350 px plant radius has no hook in the code and is new.

## Attacks, in order of severity

1. **The numbers erase the hand-off.** A Tier I district returns 1.2 IC/s for 18 IC, about 0.067 per IC. A Power Plant returns 7 for 120 IC plus 55 MP, about 0.058 per IC, and also needs manpower. The first playtester's best move is to retool and never touch a plant. Gating Tier II on a nearby plant is a contrivance bolted over a strictly better purchase. Worse, 34 districts take the economy from 6 IC/s to about 47 in one press: a sevenfold jump that makes the President's "early industrialization feels like it matters" read as "a free button matters".
2. **It misses the actual loss.** The cities fall in the opening bombardment in about 13 s. The retool dies with them, the depot rebuilds the district but not the retool, and `cityStabPenalty` taxes the loss. The first playtester presses the button, watches +41 IC/s appear, then watches it vanish. The paper's answer, buy Rotary Cannon Works, is an anti-air city gun (`bDef`) and does not stop orbital shells. The honest framing is that retooling is a prep-phase boom that the bombardment cashes in, which teaches "do not invest in cities" unless the loss is made recoverable.
3. **Interdiction punishes the intended behaviour.** Shells weighted 2:1 toward retooled districts is a design that makes the tutorial feature the first target. For a new player that is a second wipe of the same investment. Tenet check: it is not a buff on the player's army, so it passes, but it needs a gentler start (below).
4. **One-Button Law drift.** The mandate plus Auto plus tiers plus plant feeding is four decisions. Tier II and III "each the same single button" still needs the player to learn the 350 px rule and a six-district feed ratio per plant, which is a per-building attention cost. A veteran with 250 buildings will not hand-place plants within 350 px of cities.
5. **Veteran condescension.** Tier III at 260 IC/s is real but against 485–1,917 IC/s it is a rounding error, so the veteran presses once and ignores it. That is acceptable only if the press is truly free. It spends about 100 of banked influence at second zero, which resets `infMomentum` (L9217–9226) and costs the veteran's 3× ramp at the exact moment prep influence is most precious. A hidden tax on the veteran's opening.
6. **Cost honesty.** "M to L, mostly UI" understates it. The shell-picker weighting, payment queue, retool persistence through the depot, a per-district state migrated into saves and rewind snapshots, and the readiness reason are each separate touches.

## What to keep

- The single pulsing button with a concrete IC figure on its face. That is the first-minute lesson, and the label is the tutorial.
- Districts as the civilian tier. No new placement class, zero clicks.
- Yields through `em` so research scales them, and no upkeep, so the bank is never drained.
- The sentence "Build a Power Plant near this city" as the bridge. Keep the bridge, change the economics behind it.
- The idea that Fear gives the fleet a reason to hunt industry, if it can be seen coming.

## Amended design

1. Tier I districts yield 0.4 IC/s for 18 IC, below a plant's per-IC return, so plants are the next obvious purchase.
2. Tier II needs no radius: it needs "any standing Power Plant", with each plant feeding all districts. One yes/no, no geometry.
3. Retool cost is influence only, reduced from 3 to 2 per district, and the press does not reset momentum until the player actually draws a second time.
4. Retool survives district loss. The depot restores the district at its prior tier, paying only the original IC. The enemy cost is the lost income window, not a re-paid lecture.
5. Interdiction uses the `aurabomb` pattern: a visible four-minute shell preference, announced on the Fear panel, only after `MIN_INV_T`, never in the opening bombardment.
6. Auto mandate reads `paceNow` and fills the lowest of IC, manpower and influence. The standing choice is that one setting.
7. Add a prep checklist line, "retool before T-30", to the thin-economy readiness reason so the button explains itself.
8. Veterans: one tap, auto-applied at prep start by a toggle remembered per profile.
9. Test: first playtester scenario, 5 buildings, 9k IC banked, press at T-300, confirm income peak above 40 IC/s and a second Power Plant built before the drop.
