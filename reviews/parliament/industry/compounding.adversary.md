# Adversary paper: `compounding`

**Verdict.** The Ledger is honest, cheap and the President would not resent it, but it is aimed at a player who is already building and short of manpower, and the first playtester was neither. The Grid is the right instinct (volume pays) that currently has no enemy answer and rewards the veteran far more than the newcomer.

## Fact-check

- Power Plant 120 IC / 55 MP / +7, L4611: **correct**. Housing L4612, Extractor L4618, Turbine L4620, Dam Section L4694 (520/60/+6), Combine L4716: **correct** (cost and income as listed).
- Start 320 IC / 180 MP, L4937: **correct**. Base 6 IC/s and 4 MP/s, L9170: **correct**.
- Fusion cost 176 after the x1.6 markup (L4786 is the markup loop, 110 x 1.6): **correct**. Fusion +45% applies to all gross income via `em` at L9175: **correct**, so 12 s payback is right.
- "The building loop at L9171 special-cases `powerplant` and applies `ppB` (L9168)": **wrong lines, right behaviour.** The special case is L9172 and `ppB` is defined at L9169. L9168 is `recalcBuildings()`.
- `ppB` already exists as Uranium Enrichment's `ppBonus: .4` (L4685). The paper presents "fold the Grid into `ppB`" as a clean slot but never mentions it is already occupied. Grid and Uranium would stack additively unless stated.
- `paceBelow()` L7383, `PACE` L7380 (invasion target 300), `floatText` L7310, `sampleHist` L8980, `G.hist.ic` L4956, `#icR` L15273, `econCount` L16444, `fearIcMul` L8364, card template L14959, `placeBuilding` L5245: **correct**.
- `econCount` counts only plant, housing, extractor and factory. The paper's "fewer than 12 economy buildings" gate therefore ignores OTEC, Combine, Turbine and Dam. **Partly wrong** as a veteran switch-off.
- "The card shows no return": **correct** per L14959.
- "Bunker busters and Fear's siege multiplier all strike industry": **wrong in part.** `fearIcMul` is a flat multiplier on IC income (L8364, applied after `_icGross` in L9175), not a strike on buildings. In `busterScoreBase` (L10544) a Power Plant scores 26, which is near the bottom; only Extractor, Deep-Ore and Dam score 84. Enemy targeting does not currently want plants.
- "Payback needs only IC" for the first playtester: **unverifiable** and doubtful (see below).

## Attacks, by severity

**1. The core question is answered for the wrong player.** The first playtester finished with 9k IC unspent and manpower pinned at its 900 cap. They were not manpower-gated; they were not spending. The paper's first and hardest problem ("manpower is a silent second gate") describes a wall the first playtester never reached, because they never placed a fifth plant. A payback line on a card helps only someone already reading the build bar with intent. A glow helps, but it is gated on `paceBelow()`, and the first playtester was below pace the whole match, so the glow works only if they open the ECON tab at all. The paper has no answer for "the coach said research, and research visibly fills." Section 5 (research in plant-equivalents) is the one piece that reaches that decision, and it is buried as item 5.

**2. The Grid has no enemy answer and favours the veteran.** The paper claims "a player buff names the enemy's answer" but the answer it names is not in the code (see fact-check). At 100 producers a plant is x2, which is a 100% buff to the President's economy on top of Fusion, Uranium and the Combine. The first playtester's 5 buildings get +5%. The mechanic widens the gap the Parliament exists to close, and the claim that the peak of 1,917 IC/s "sits far above" the pace target is exactly the argument that the Grid is irrelevant to the target audience. If it ships, the enemy needs a stated answer: for example, Fear's siege multiplier scales with the Grid bonus, or buster scoring raises plants when the Grid is high. Without that it breaks tenet 2.

**3. Counting rule is undefined and exploitable.** "Each IC-producing building" includes a 55 IC Current Turbine (+3). Spamming cheap turbines buys +1% on every plant per 55 IC. That is probably fine under the tenets (volume is the point), but it makes the Turbine the best building in the game, and the paper does not say it has considered this.

**4. Floating text, sparkline and doubling toasts add noise at the moment the game has too much already.** The brief's UX list says every currency appears at once and popups interrupt. Four new surfaces (float, ratio, sparkline, toasts) land on a HUD that already has the pace chip and checkpoint toasts (L9361). Doubling toasts at 12/24/48/96 also fire for the veteran in the opening seconds of every match.

**5. Build a row (item 6) is the One-Button Law's best friend and the paper's weakest spec.** Shift is already bound to camera scroll on wheel (L15210) and to `armSiloAll` (L10112). Which "flat stretch", which slot spacing, and what happens to terrain and `canPlace` are not specified. "Size M" is optimistic. It is also the one item that would actually change the President's 250-330 building matches.

**6. The glow's ranking is hand-waved.** "Rank by payback, add the MP wait" is fine for plants versus housing, but the Dam Section (87 s) and Combine (38 s) will rank below plants forever, which is true, and the glow will never suggest anything else. That is acceptable early but is an unstated policy.

## What to keep

- **Payback seconds on the card** (item 1). It is the cheapest truthful fix in the Parliament, one arithmetic line at L14959. The President will not notice it, and the first playtester will.
- **The amber "Short 14 MP: 4 s" line.** "CANNOT BUILD HERE" has the same failure, and this is the right shape of fix.
- **Research in plant-equivalents** (item 5): "= 1.7 Power Plants" at 27 IC/s turns a coaching bias into a visible comparison without forbidding anything.
- The framing: the economy was mute, not generous.

## Amended design

1. Ship the payback line, with MP shortfall line, on every ECON card (S).
2. Ship the plant-equivalent line on IC-multiplier research cards, and show it first (S).
3. Glow the next buy only until the first 8 ECON buildings stand, counted with a corrected `econCount`; never for the veteran (S).
4. Cut the sparkline and float; keep one `+N/s` flash on the IND.CAP cell and a single first-doubling toast (S).
5. Hold the Grid until the enemy answer is written down; if kept, make it a gmod on the Industrial Combine or a count of plants only, so Turbine spam is not the optimum, and decide how it stacks with `ppBonus`.
6. Spec Build-a-row separately, with its own key (not Shift), as its own M item.
7. Add the one thing missing: when ECON tab has not been opened by T-60% of prep, the existing readiness line says "You have X IC unspent. Plants return 7/s each."
