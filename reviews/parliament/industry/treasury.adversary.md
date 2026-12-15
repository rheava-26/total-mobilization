# Treasury: Adversary paper

**Verdict.** The Overflow Law is a sound rule for the President's late game, and the Mandate is well aimed at the influence-cap problem. For the first playtester it mostly misses: all three channels pay out in the currency of a player who already has an army, factories and income, and the one piece meant for a stranger (Capital Works) is a no-op in the code.

## Fact-check
- **Correct:** `mpCap()` 900 at L1277; `armyCap()` includes `floor(G.mp/25)` at L5166; `GARRISON_UPKEEP_PER_WEIGHT` L5170; `unitCost` L5198; `infCostOf` L5237; the cap test L5985; Total War influence pay L5992; `IC_FLOOR` L9106 with the clamp at L9190s; the momentum snap L9226 and income clamp L9227; city trickle clamp L9355; `INF_CAP()` L10200; `hireAllies` L10360; `mgTick` L13636 using the same `queueUnit`/weight gates.
- **Wrong, L4886:** the paper says Capital Works "removes the player's reason to hold back". That line already pays `min(G.ic, rate*dt, remaining)` every tick. A project stage never waits on the player holding IC back, so "topping up at full draw" changes nothing. L4899 is a project-reveal check, not a commit.
- **Wrong, L5130:** `bmod()` is only an accessor for `G.bmod`; there is no damage or hit-point multiplier there. Drill needs a new hook wherever unit damage and HP are derived, which the paper never names. That is the real size of the change.
- **Wrong, L9193:** the clamp `G.mp = Math.min(mpCap(), ...)` discards flow, but the line also calls `mgTick`. The paper's "L9193" is right for the clamp, wrong in implying IC has no overflow job; IC is only uncapped here, not unspent.
- **Imprecise, mgLoad:** it is at L13633, not "L13620s" (L13620 is a production-group tab). The default is `on:false, thr:800`, and the settings load from `localStorage` key `tm_mpGov`, so "defaults on" must override saved state.
- **Unverifiable:** the paper's "about 6 influence/s" assumes 100% stability. L9227 multiplies by effective stability, which starts at 65 and carries research unrest, so a typical figure is 3.9/s. The Decree cadence is nearer 26 s than 17 s.
- **Unverifiable:** "no vent button". I found no `vent` control either; the paper is honest about that.

## Attacks, in order of severity

**1. Drill does not reach the first playtester.** Their manpower sat at 900 because they built 3–5 buildings and no army (0.8k–1.3k manpower spent). A +4% bonus on units that do not exist is invisible. The meter text "Build a Factory" is the useful part, and it is a hint, not a reward. The paper's own answer to "would they build more" is a tooltip, which is the warning-shaped fix the President said to avoid.

**2. Capital Works does nothing (L4886).** Remove it from the claim. IC at the first playtester's scale (21–29 IC/s, 5k–11k earned) is not a surplus; they had 2.5k–4k unspent only because they did not know to spend it.

**3. The Decree stacking rule is unbounded and ambiguous.** "Overlapping Decrees refresh their timers and stack their strength" does not say whether strength adds or multiplies. At 100 influence per 26 s with 60 s duration, about 2–3 stack; an influence-rich veteran with Housing and Propaganda could reach far more. Tenet 1 allows scaling, but unbounded stacking of income and build speed is exactly the power creep the clarification forbids unless the enemy has a named answer. "Temporary, so a bombardment wastes it" is not an answer; it is a risk to the player.

**4. The Mandate is a new momentum-snap exemption on a delicate system.** L9217 carries `G.infSpent` forward; a Decree spend must bypass both L9220 and the building-placement path. A bug here either punishes saving or gives free infinite momentum. It also means the Mandate fires at the cap where momentum is at its maximum, so the spend keeps 3x income, then immediately refills. That is a free engine, not a "vent". The paper should say so openly.

**5. Drill on top of the governor gives the veteran a second quality axis only when blocked by cap.** For the President (50–71k manpower spent of 86–151k earned), roughly half is wasted today, so Drill is not trivial: 300 Drill per rank on tens of thousands of overflow is dozens of ranks. Linear with no limit, ground-only, and no named enemy answer beyond "altitude". Without a concrete number for how fast the fleet's ground threat grows, this could make the President's ground armies untouchable by ground enemies.

**6. The Foundry Standing Order duplicates AUTO MANPOWER.** It needs per-currency configuration (IC-seconds, unit mix), which is a second control surface. A veteran will find it redundant with their own 250–330-building setup. It is a tooltip-heavy addition for no gain on a player who already spends.

**7. Meter-per-currency plus "meters hidden until overflow".** Hidden meters appear mid-match; that contradicts the playtest finding that currencies arriving all at once confuse. Staggering helps, but the new cell still adds screen text to a UI that "also lists every currency".

## What to keep
- **The Overflow Law itself**: only the clamped remainder is converted. Perfect for tenets and easy to explain.
- **The Mandate at INF_CAP**, with the momentum exemption. It finally gives the President's wonky late influence a named job.
- **Governor first, Drill second.** Quantity before quality is the right order, and it needs no new decision.
- **Payback stated on the retool card.** The first playtester most needs a visible number.
- **No-bank-drain upkeep** (L9190s): correctly cited and respected.

## Amended design
1. Keep the Overflow Law and the Mandate; fire Decrees from L9227 only when the bank is clamped, as proposed.
2. Fix stacking: Decrees of one type add strength, up to the number of influence-cap fills you produce, and the card shows the live total ("Industry +60%, 3 Decrees").
3. Drop Capital Works; replace with a Standing Order line on the project card showing "Stage paid: x of y IC".
4. Drill: name the hook (unit damage and HP derivation, not `bmod`), and put a named enemy answer on the card: "Fleet ground waves scale with your Drill rank" as a spawn weight, so the answer is an overwhelming enemy, not a cap.
5. Governor: default on only for new saves, with `thr` raised to 850 so there is a visible gap before overflow.
6. Add an early job for the first playtester: when manpower first hits the cap with no ground factory, show a single "Build a Factory" quick-place button, not a tooltip.
7. Skip the IC-seconds Standing Order; reuse AUTO MANPOWER's mix list for both currencies.
8. Keep the headless check: banked influence and momentum identical up to the cap with the Mandate on versus off.
