# Treasury: the Overflow Law

I keep the treasury seat, and I read the first playtester's ledger as a leak, not a failure. Manpower sat at 900, influence piled up, and income that could have been something simply evaporated. The President's own play shows the same shape in the other direction: by mid-game IC "refreshes almost immediately" and influence "gets wonky", so the President added a vent. My position is that every currency should have a standing job for exactly the part that would otherwise be wasted, and that the job should reward the player, never tax. One rule runs the whole paper: **only overflow is converted, and converting it never costs the hoarder anything.**

One honest note first. I searched the file for the influence vent button and found no single dedicated control. The nearest live pieces are the Total War influence-pays-IC path (L5992), the ally hire sink (L10360, L10200) and project commits (L4899). I treat the vent as a concept the President wants kept, and design around it.

## The system: three overflow channels, one standing choice each

Each currency gets a **Standing Order**: a one-time pick, automatic by default, changeable any time. That satisfies the One-Button Law. A small meter on the currency cell shows the overflow filling toward the next reward, so a stranger sees what the surplus is doing.

### 1. Manpower at cap: the Drill (M)
- **What the player sees.** Manpower is clamped at `mpCap()` = 900 (L1277, L9193) and the city trickle is clamped the same way (L9355). Everything above the clamp is thrown away today. The new rule banks that discarded flow as **Drill**. Each 300 Drill grants one rank, and each rank gives all ground units +4% damage and +4% hit points. There is no rank limit and no diminishing returns.
- **What the player does.** Nothing. The meter reads "Manpower overflowing: Drill 140/300". If no ground factory exists, the tooltip says "Build a Factory to put drilled troops in the field", which is the nudge the first playtester never got.
- **Numbers.** Base manpower is 4/s, so a capped player earns a rank about every 75 seconds of full overflow. Housing and Cloning raise the flow, so volume scales the reward.
- **Enemy answer.** Drill touches ground units only. The fleet answers with altitude (bombers, strikewings, orbital platforms above ground reach) and with bunker busters. Orbital bombardment ignores drilled infantry entirely. This is specialisation, not creep: air and space armies get nothing.
- **Hooks.** One multiplier in `bmod()` (L5130), read where damage and hit points are already derived. A counter beside the clamp at L9193. No per-unit state.
- **Perf.** One float add per tick. Zero.
- **Size.** S.
- **Tenet check.** Nothing is capped or taken. The wasted resource becomes power. No per-unit attention.

**The army cap interplay.** `armyCap()` includes `floor(G.mp/25)` (L5166), so banked manpower is itself army cap, and spending it shrinks the cap. That is why capped manpower matters at the cap. The rule that falls out is automatic:
- **Cap has room:** the existing Auto Manpower governor (`mgTick`, L13636; threshold defaults to 800 in `mgLoad`, L13620s) turns surplus into units. I propose it defaults **on** once any ground factory stands. Today it is an off-by-default button the first playtester never found.
- **Cap is full** (`combatWeight() + queuedWeight() >= armyCap()`, the test used at L5985): the governor has nothing to queue, so overflow flows to Drill instead. Quantity first, quality when quantity is blocked, no player decision.

### 2. Banked influence: the Mandate (M)
- **The conflict to avoid.** Influence momentum ramps to 3x only while you do not spend (L9225–9227), and any spend snaps it to 1.0 (L9220, L9226). A vent that sweeps the bank would punish exactly the patience the game rewards. So the Mandate triggers only when influence reaches `INF_CAP()` (600, less ally penalties; L10200), where income is being clamped away anyway (L9227). Hoarding up to the cap stays free and keeps its 3x.
- **What happens at cap.** Each time influence would overflow, 100 of it fires a **Decree** automatically: for 60 seconds, production speed and IC income gain +20%. Overlapping Decrees refresh their timers and stack their strength, bounded only by how much influence you generate. A standing choice swaps the Decree type: **Industry** (IC income and build speed), **Levy** (manpower regen and unit build speed), or **Doctrine** (research draw-down funding, using the existing paid-in-full model).
- **Not a tax.** The spend is overflow that would be lost, so the net cost is zero. The momentum snap is waived for Decree spends, which is a one-line exemption beside `infSpentThisFrame`.
- **Numbers.** At full momentum income is about 6 influence/s at high stability, so a capped bank fires a Decree about every 17 seconds. Industry Decrees alone then hold roughly +60–80% IC. They stack with Power Plants but are not the main engine, so veterans lose nothing by ignoring them.
- **Enemy answer.** Decrees are temporary. A bombardment that kills your power base mid-Decree wastes the surge, and the fleet's pressure scales with elapsed time (`1 + invTime/70`) regardless of your Decrees. The Mandate buys tempo, not immunity.
- **Hooks.** `INF_CAP` (L10200), the influence tick (L9225–9228), and the research funding block (L9220). The vent concept the President already built folds in here as the manual "fire a Decree now" press.
- **Perf.** One timer pair on `G`. Zero.
- **Size.** M.
- **Tenet check.** Gives, never denies. Allies still shave the cap (L10200) as the intended late sink, and the Mandate sits on top of that cap rather than competing with it.

### 3. Mid-game IC: Capital Works and the Standing Order (M)
IC has no cap (L9193), so its "refreshing" problem is a shortage of worthwhile things to buy, not waste. Two jobs, both automatic:
- **Capital Works.** When banked IC exceeds 120 seconds of net income, any committed project keeps its stage payment topped up at full draw rather than waiting. The payment loop at L4886 already spends `min(G.ic, rate*dt, remaining)`, so this removes the player's reason to hold back. Projects then become the long-term IC reason to industrialise, which meets the `orbit-projects` seat.
- **Foundry Standing Order.** Generalise `mgTick` so the same governor can be keyed to IC-seconds as well as manpower: "keep IC under 90 seconds of income, spend the rest on this unit mix". It uses the identical gates (`queueUnit`, L5985; `unitCost`, L5198; the weighted cap), so it cannot bypass anything. Stable, one tick per second.
- **Upkeep note.** Upkeep lowers income and never drains the bank (L9190–9193, `IC_FLOOR` at L9106). That keeps the standing order safe: big armies cannot trap the player in a death spiral.
- **Size.** M. **Perf:** the governor already loops at most 12 times a second.
- **Enemy answer.** Mass spending feeds the army cap and the garrison upkeep (`GARRISON_UPKEEP_PER_WEIGHT`, L5170). Beyond those, the answer is the same overwhelming fleet, scaled by time.

## How retooling fits (S to the treasury, M overall)
The `retooling` seat owns the civilian-tier mechanics; I only fix the sink. A retool costs **influence**, and the cost scales with how many buildings you retool. That makes retooling the **early** influence job: the first playtester earned 3.9k–5.1k influence and spent 0.4k–1.1k, and buildings alone cost almost none (`infCostOf` = 3.5% of IC plus 2, L5237). Two rules keep it from becoming a tax:
1. **Payback is stated on the card:** "Retool 6 Power Plants for 84 influence: +18 IC/s, repaid in 41 seconds."
2. **Retool is buyable in bulk with one press**, never per building (One-Button Law).

At mid-game the Mandate takes over from retooling: retool is the early sink, the Decree is the late overflow, and the two never fight for the same influence because Decrees only fire at cap.

## Would the first playtester have built more, and understood why?
Yes. Their manpower hit 900 and sat there, so the new meter would have shown "overflowing" within the first few minutes, with a fix attached ("Build a Factory"). Their influence piled up unspent, so retool would have given the first sink and a visible payback. They would also have read the Mandate as a reward for banking rather than a punishment. They still need to learn what buildings are for, but the economy now teaches it through the numbers on screen.

## The three hardest problems

**1. A sink that feels like a tax.** Any automatic spend risks feeling like the game taking things. The fix is the Overflow Law: only the clamped remainder is converted (manpower at 900, influence at 600), and the spend is zero net cost. I also exempt Decrees from the momentum snap, because a vent that resets the 3x ramp is a tax in disguise. The player must be able to say "I lost nothing". A quick headless check can prove it: with the Mandate on and off, the player's banked influence and momentum must read identically up to the cap.

**2. Reward scaling without power creep.** Drill and Decree are linear with no cap, because the tenet forbids caps. The guard is **specialisation plus a named answer**, not a ceiling. Drill buffs ground only (the fleet's altitude and bunker busters answer it), and Decrees expire (a bombed power base wastes them). Neither buff makes an existing army worthless, and neither touches the enemy's growth. If playtests show Drill runaway, the response is a scarier ground-targeting enemy (heavier artillery, seismic pressers), never a rank cap.

**3. Teaching it to a stranger without a popup.** The first playtester's report complained about popups that pause and about every currency appearing at once. So the meters stay hidden until overflow first occurs, then appear once, one currency at a time (this meets the `staircase` seat). No pause, no modal. Each meter has a one-line tooltip in the house style: "Manpower above the cap becomes Drill. Every 300 Drill adds 4% ground damage and hit points."

## Code map (all verified in `title.html`)
| Job | Hook |
|---|---|
| Manpower cap | `mpCap` L1277; clamps L9193, L9355 |
| Army cap and weight test | `armyCap` L5166; `queueUnit` L5985 |
| Governor | `mgLoad`/`mgTick`/`mgRender` around L13620–13660 |
| Influence income, momentum | L9220, L9225–9228 |
| Influence cap and ally sink | `INF_CAP` L10200; `hireAllies` L10360 |
| Project payment | L4886; `commitProject` L4899 |
| IC upkeep and floor | L9106, L9177–9193 |
| Influence-pays-IC precedent | L5992–5995 |
| Modifier plumbing | `bmod` L5130 |

## Hot take
The best way to make surplus feel good is to catch it right where it would have vanished, and to never touch the hoard. If the first playtester's wasted manpower and banked influence had each turned into visible power, they would have asked "what else can I pour into this?" within a minute, and that is the question that sends a stranger to the build bar. The vent was the right instinct, and the Overflow Law is the same instinct applied to every currency.
