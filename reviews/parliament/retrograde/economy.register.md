# Seat 10: ECONOMY. Clerk's register

This seat covers IC, manpower, influence and its momentum, every ECON, PROD and SPEC building, the production lines, strategic resources, components, munitions and warheads, and salvage. The Keeper audited about 70 items, counting grouped lines as one each, and proposed changes to 14 of them. The Adversary prosecuted three KEEPs, found nine errors in the Keeper's paper and found one missed bug. The three changes that matter most are: (1) repair the strategic resource layer so a destroyed Extractor frees its deposit (both papers agree); (2) rework Uranium Enrichment from a global multiplier into a local bonus that needs the deposit (contested, and the Adversary wants a smaller version); and (3) show the real unit price and its floor on the build card (both agree; the air price curve is the President's call). The register has 17 entries. Entries 1 to 9 cover the top five of both papers.

## The register

- [ ] **Uranium Enrichment: REWORK** Each Enrichment boosts nearby Power Plants instead of every plant in the game, and the boost stops when the uranium deposit is lost.
  - Keeper's change (Option A, with Option C): each live Enrichment fuels the 8 nearest Power Plants within 450 px. Each fuelled plant gets +50 percent, and assignment is automatic. This replaces `ppBonus .4` (line 4069). Raise `enrich` from .05 to .25. Add Grid Raid, a new `industry` investment that makes penetrators target Power Plant and Enrichment clusters, at band 2 and up (pattern of `fearAuraBonus`, line 7583).
  - Adversary (**CONTESTED**): Reject Option A. It cuts late income by 56 to 70 percent, the 8-plant limit is a hidden cap, and no run in the file shows the bonus is blatantly overpowered. Use the President's own 20 percent instead: keep +20 percent per copy within 450 px with no plant cap, fix the deposit bug, and raise IC and MP cost about 30 percent for each Enrichment already owned. Keep a small Grid Raid, but raise its divisor so it does not fire at about 12 plants. Raising `enrich` does nothing until about 30 Warhead Plants exist (`rn = min(fiss, asm)`, line 8920). FALSE CLAIM: "the only economy with no scary answer." Partial answers exist at lines 7527, 7693, 7759 and 8367. FALSE CLAIM: "Option A revives OTEC." A fuelled plant makes 10.5 IC/s for 120 IC, and OTEC makes 9 for 170.

- [ ] **Strategic resources and Extractor: REWORK** A destroyed Extractor frees its deposit and loses its discount, so steel, oil, rare and uranium follow the Extractors that are still alive.
  - Keeper's change: recompute steel, oil and rare from live Extractors, the same way `munCensus` recomputes uranium (line 8919). Free the node when its Extractor dies (lines 4501, 4559). Then give each held deposit a second job that a second copy doubles: Steel doubles alloy from Foundries and Plate Mills; Oil halves Airbase rearm time (line 5165); Rare Earth adds 25 percent lift; Uranium feeds Enrichment.
  - Adversary (**CONTESTED** on the second jobs; bug fix agreed): The bugs are real and the fix is right. The four new jobs are all buffs with no named enemy answer, and two depend on components, which the Adversary wants cut. Ship the bug fix now, and name an enemy answer for each new job before it ships.

- [ ] **Unit price stack: REWORK** The build card shows each unit's real factory discount and the floor it reaches, and air units may cost more (the President's call).
  - Keeper's change: (1) add a factory row and a "floor reached" marker to the build card, using the `pd` rows (lines 12345-12347), for example "-63% from 8 Factories (floor at 10)". (2) Air only: slope .09 down to .05, and floor .22 up to .45 (`unitCost`, line 4465). (3) Keep the 0.1 floor. Ground and naval keep today's curve. The same marker covers the Research Lab floor (line 5296) and the Hydrophone 40 s cap (line 7704).
  - Adversary (**CONTESTED** on the air curve; card agreed): The file has no proof that air is too strong now. Flak Belt (line 7680) and Thornback (line 7747) already answer air, and slope .05 with floor .45 is a 2.5x price rise at ten bases. Ship the card only, and mark the air curve as the President's call. FALSE CLAIM: ground units are not at 37 percent of price at turn one. The map has 7 cities, each with a pre-built Factory (lines 4248, 4196), so n = 7 and the discount is .46. The 37 percent needs a megacity. Also, `facsFor` (line 12163) counts every `prod === 'ground'` building, including Battle-Droid Foundry and Veterans' Hall.

- [ ] **Components: REWORK or CUT** Alloy and rocket parts either grow with their producers and feed Megaprojects, or they are removed from the game.
  - Keeper's change (preferred): replace the 60 cap with per-producer storage of 60 plus 20 per producer, with no hard cap, like munitions (`MUN_STORE_BASE` and `MUN_STORE_PER`, line 8913). Megaprojects (v4.17) then consume alloy and parts. Keeper's cut alternative: remove `comp` from the unit definitions, `makes` from the producing buildings, `G.comp`, the HUD line (line 12211), `unitReqUnmet` (line 4462), `queueUnit` (line 5267) and the AAR's `componentsMade`.
  - Adversary (**CONTESTED**; prefers CUT): Per-producer storage has no ceiling, so it never binds either. A project that waits on stock is the supply chain the President wants to avoid. Heavy Foundry and Armor Plate Mill keep their real job through `garrAura` (lines 4053, 4055). Mammoth's gate is `bReq: 'heavyfoundry'`, not alloy. FALSE CLAIM on the Keeper's counts: `comp` appears in 10 unit definitions, not 11, and `makes` appears on 8 buildings, not 6.

- [ ] **Enemy targeting keys (busterScoreBase): REWORK** Bunker busters rank the Underground Airwing, Antimatter Extractor and Space Center at the priority the code intends.
  - Keeper's change: at line 9492, rename `ugairwing` to `airwing`, `amextractor` to `antimatterex`, and `spacecenter` to `spaceport`. Their ranks become 100, 92 and 72, instead of the default 12.
  - Adversary (agrees): The three real keys are confirmed. The Space Station key is not in this list; see its entry below.

- [ ] **Ammunition chain: REJECT THE CHAIN; grade is the President's call** No ammunition production chain. The only option is one global grade that changes how all guns fire.
  - Keeper's change, only if the President wants a sink: one standing "Ammunition grade" with Standard (free), High-Velocity and Exotic. The cost is an income drain of 0.01 IC/s per point of damage dealt over the last 10 seconds, subtracted from `icR` before the floor (line 8120). At 10,000 damage/s that is 100 IC/s. High-Velocity adds +25 percent damage.
  - Adversary (**CONTESTED**): The drain is about 5 percent of Report 13's income (1,917 IC/s) and does not touch its 367k bank. It hides under the IC floor. The +25 percent has no enemy answer. The Walls trigger on a damage family share of 45 percent or more (lines 7551-7552), and `fearArmyValue` sums IC (line 7522), so neither sees a damage grade. Alternative: a standing order paid from the bank per shot, falling back to Standard when the bank is empty, plus a new `rounds` input to Fear so Exotic rounds draw a doctrine. Or wait for the supply design, which the President has not yet decided.
  - (touches held: Market/Command, as a hook only. The Keeper names the IC-to-manpower conversion there and changes nothing.)

- [ ] **Influence momentum: REWORK** Placing a building stops resetting influence momentum, so momentum resets only on research and ally hires.
  - Keeper's change: building placement (line 4535) no longer resets momentum. The building's influence price (`infCostOf`, `0.035 x IC + 2`, line 4509) stays the brake on coverage. Fallback: keep the reset, but snap back to 1.5 instead of 1.0.
  - Adversary (**CONTESTED**): Reject. Base income is 2.0 x stability (line 8157), about 1.3/s at 65 percent stability and up to about 13.7/s at the 3x cap. A building costs 6 to 11 influence, so the change removes the one thing that punishes mass placement. The President called influence stale, meaning it does not bite enough, so this makes it bite less. Accept only the 1.5 fallback, or make momentum visible instead. Line cites to fix: the stability-cap clamp is line 8128, and the research draw is line 8150.

- [ ] **Comms Tower: REWORK** The stability reserve refills faster as more towers stand.
  - Keeper's change: refill `0.02 x resMax` per second (line 8141), instead of a flat 0.15 per second. Ten towers then refill in about 50 seconds, not 8 minutes.
  - Adversary (**CONTESTED**): Not a bug fix. The reserve is an absorbing shield that holds stability at 100 while it has charge (comment at line 8137). It is not a refill-rate card. Ten towers refill about 9 times faster, which is a large stability buff with no enemy answer, in the middle of the v4.18 Stability Armour work. Send it to the systems seat and do not call it a fix.

- [ ] **Capital hull upkeep: UPGRADE** Each extra capital hull raises the upkeep of every capital hull. (The Keeper's verdict line says KEEP, but its body proposes UPGRADE.)
  - Keeper's change: each additional capital hull adds 10 percent to every capital's upkeep. Upkeep is flat today (lines 3826-4037).
  - Adversary (**CONTESTED**): This is a nerf in disguise, and the count-times-count pattern the Keeper charged against Enrichment. At 50 hulls, each one costs about 5.9x. If upkeep must rise, raise each hull's upkeep value linearly instead. No run in the file shows capital hulls are too strong.

- [ ] **Captured economy buildings: REWORK** A captured Gene Facility or Cloning Facility stops giving its empire-wide bonus.
  - Keeper's change: `recalcBuildings` (line 4394) skips only unfinished buildings. Add `captured || hp <= 0`. Captured garrisoned buildings are seized by `setCityCaptured` (line 4343).
  - Adversary (agrees): Line 4394 confirmed. The same gap exists in `facsFor`; see Missed items.

- [ ] **Salvage Yard: UPGRADE** Each Salvage Yard in range adds to the kill refund, instead of only the first yard counting.
  - Keeper's change: each yard within 700 px adds +50 percent, additively, so two yards give x2.0. Remove the `break` at line 8791.
  - Adversary (**FALSE CLAIM** on the cap; change agreed): The Keeper says the refund is "still capped at 400 per kill." `salvageRefund` clamps to 400 first and then multiplies by 1.5 (lines 8790-8791), so one yard pays up to 600. Three additive yards pay up to 1,000, and the stacking has no cap at all.

- [ ] **Factory: UPGRADE** The Factory card describes its own production queue, not a discount.
  - Keeper's change: rewrite the card line "More factories mean cheaper units" as throughput ("each Factory has its own queue"). Show the discount as a number, as in Unit price stack.
  - Adversary (no challenge): The discount count depends on the FALSE CLAIM in Unit price stack. At turn one n = 7, not 8.

- [ ] **Ally support buildings: REWORK** The build card shows that an ally support building is idle until an ally is hired, and Military Base copies keep adding value.
  - Keeper's change: the card and the SPEC strip show "idle: no ally hired" for Heavy Port, Military Base, Allied Air Foundry, Allied AA Depot and Allied Armory. Each Military Base copy multiplies the clump interval by .85, with the 30-second floor kept. The Keeper's Missed chain 7 also proposes that a hire's influence price decays over time.
  - Adversary (**CONTESTED** on the price decay; idle fact confirmed): Reject the decay. `CLAUDE.md` calls the permanent influence-cap shave the intended late-game sink, and says it is not a bug.

- [ ] **Psionic Relay: REWORK** The card stops claiming the Relay trickles influence away. Its stability-cap cost stays.
  - Keeper's change: delete `econ.inf: -2` (line 4065) and the influence line on the card.
  - Adversary (agrees): `e.inf` is read nowhere. The psi seat may decide otherwise.

- [ ] **Era IC multipliers: KEEP (card text change proposed)** The Fusion, Space Age and Sky Fortress cards say they boost Industrial Capacity only, but the multiplier also boosts manpower.
  - Keeper's change: the three card texts (lines 4127, 4128, 4141) say "Industrial Capacity and Manpower."
  - Adversary (**CONTESTED**): The standing rule recorded in ROADMAP (line 450) says manpower stays as it is ("it's perfect where it is"). Nobody has said the manpower boost is wanted. Ask the President first. A text fix would make an accident canon.

- [ ] **Mantle Tap: KEEP (fuel bonus extension rejected)** The Mantle Tap keeps its current output and is not added to the Enrichment fuel bonus.
  - Keeper's proposal (Missed chain 5): let the fuelled Enrichment bonus also cover Mantle Taps.
  - Adversary (**CONTESTED**): That is a buff to buster-proof income with no enemy answer. Burrowers fire only above a 30 percent buried share (line 7759). Leave the deep economy as the quiet, safe one.

- [ ] **Space Station: KEEP (key claim rejected)** Space Station keeps its current bunker-buster rank.
  - Keeper's claim: its key in `busterScoreBase` is wrong.
  - Adversary (**FALSE CLAIM**): The key `spacestation` is correct and sits in the rank-72 list (line 9492). Only `spaceport`, `airwing` and `antimatterex` are wrong.

## Housekeeping

- [ ] **Housekeeping bundle: pure cleanup (dead code, dead flags, false text)** Approve all ten lines together.
  - `G.res`, `resR`, `mult.res` are a dead accumulator (lines 8102, 8104, 8108, 8125). The HUD id `resR` (line 13521) shows the era name, so rename that HUD id when the accumulator goes.
  - `costGround`, `costAir`, `costNaval`, `costDrone` in `recalcBuildings` (line 4393) are set by no building.
  - `econ.inf: -2` on Psionic Relay (line 4065) is never read. See its entry.
  - The comment at line 5261 says Munition cuts manpower. It does not.
  - The comment at line 8131 says the reserve is "capped hard at 100." No such cap exists.
  - The tip at line 12644 says strikes cost stability and Enrichment cuts that. Only taboo strikes cost stability.
  - The manual at line 799 says strategic resources decide everything late-game. They do not yet.
  - The tip at line 12662 calls Enrichment "a great way to get early-game income." Rewrite it with the Enrichment change.
  - The Deep-Ore card says "70% faster," but the code gives about 3.3x (line 8231). Change the card to "3.3x as fast."
  - The Power Plant card says "Needs a workforce," which describes nothing (line 3996). Replace it with the real cost, "55 MP," rather than deleting it.

## Missed items

- [ ] **Rail Hub (line 4036, INFRA):** Not audited by the Keeper. It is the underground troop node and belongs to the ground seat. This seat only notes it.
- [ ] **Demolition (`demolishSelected`, near line 10570):** Refunds 40 percent and costs 10 stability per building. A per-building action with a stability tax needs a One-Button review.
- [ ] **`facsFor` ignores `done` and `captured` (line 12163):** Unfinished or captured production buildings already cut unit prices, while `facsForUnit` (line 12165) checks both. Make them agree.
- [ ] **CLAUDE.md on Superhumans:** It says each Superhuman costs influence (`- 2 x superhumanCount`). Lines 8156-8157 show the cost is the stability cap only. This is outside this domain; the President may want it fixed.
