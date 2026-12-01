# Seat 10: ECONOMY. The Keeper's paper

*IC, manpower, influence and momentum. Every ECON, PROD and SPEC building. Production lines, strategic resources, components, power, uranium, warheads, munitions, salvage. All line numbers are `title.html` on this branch (v4.16.0).*

## Opening

I keep the money. IC pays for buildings and units. Manpower is the real throttle on both. Influence is the slow brake on research and on how fast you can cover the ground. The domain is healthy in shape: a Power Plant pays back in about 17 seconds, and that exponential is the thing the President loves. It is sick in three places. One building (Uranium Enrichment) multiplies a count by a count. The unit price stack bottoms out at a floor, so IC piles up with nothing to buy. And the "strategic resource" layer is half broken: a dead Extractor kills its deposit for the whole match. I cut little here. I mostly fix, link and make things visible.

---

## PART 1. The President's two questions

### 1A. Uranium Enrichment and `ppBonus` (audited)

**What the code does.**
- The building carries `gmod: { ppBonus: .4 }` (line 4069).
- `recalcBuildings()` adds every finished building's `gmod` into one total, so each Enrichment adds another .4 (lines 4392-4396). It does not check for captured or deposit-held.
- `updateGame` reads the total as `ppB = 1 + bmod().ppBonus` (line 8101). It multiplies only Power Plants: `(e.ic || 0) * (b.key === 'powerplant' ? ppB : 1)` (line 8104).
- Then everything is multiplied again by `em = 1 + G.mult.econ` (lines 8107-8108). Fusion gives +.45, Space Age +.7.
- There is no cap on Enrichments. Placement only needs a uranium deposit to be owned (`bldLocked`, line 4513). One deposit unlocks unlimited copies.

**The maths.** Income from plants = `7 x PP x (1 + .4 x k)` for PP plants and k Enrichments.

| Power Plants | none | k=1 | k=3 | k=5 | k=8 |
|---|---|---|---|---|---|
| 10 | 70 | 98 | 154 | 210 | 294 |
| 30 | 210 | 294 | 462 | 630 | 882 |
| 60 | 420 | 588 | 924 | 1,260 | 1,764 |

The marginal Enrichment adds `2.8 x PP` IC/s. It costs 260 IC, 90 MP and about 11 influence (`infCostOf`, line 4509). At 30 plants it pays back in 3 seconds. At 60 plants it pays back in 1.5 seconds. A Power Plant pays back in 17. The growth is quadratic: add plants AND add Enrichments and the two multiply. Every other stacking building in the game is linear (a radar adds range to the units near it). This is the one place where a count multiplies a count.

**It also breaks its own text.**
- The card says "from a held uranium deposit" and the warhead feed does check the deposit (`munCensus`, line 8919, `held ? enr : 0`). The Power Plant bonus does not. If the Extractor dies, you keep every +40%.
- It makes the new seabed economy pointless. OTEC (+9) and Current Turbine (+3) are not Power Plants, so they never get `ppB` (line 8104). A land plant with three Enrichments makes 15.4. OTEC is outrun the moment Enrichment lands.
- The in-game tip at line 12662 calls it "a great way to get early-game income". With one or two plants it is a poor buy. It only turns great at about 10+ plants.

**Why the enemy does not answer it.** Fear's industry term is `K_I x log2(gross / (24 x diff))`, clamped to `CAP_I = 1.5` (lines 7517, 7527). That clamp is reached at about 560 x diff IC/s. Past it, the fleet gains nothing from your extra income. No investment in `FLEET_INVEST` answers an industry axis: the axes are air, skyNavy, strikes, aura, buried, walls, navy and damage families (lines 7678-7759). The only economic answer is the Siege Station, and it needs Fear band 4 (line 7693: `minBand: 4`). Bunker busters rank a Power Plant at only 26 (`busterScoreBase`, line 9492). Enrichment is already 92 because it has `fallout`. So the economy snowball is the only thing in the game with no scary answer.

**Options.**

- **Option A (my pick, with C): make Enrichment a feeder, not a multiplier.** Replace `gmod ppBonus` with a local rule. Each live Enrichment fuels the 8 nearest Power Plants within 450 px. Each fuelled plant gets +50% (3.5 IC/s). Assignment is automatic (One-Button Law). The bonus only counts while the uranium deposit is held, like the warhead feed already does. The card shows "fuels 6/8 plants".
  - Result: each Enrichment is worth +28 IC/s at most, for 260 IC. That is still 9 seconds to pay back, still better than a plant. It is linear in Enrichments, no longer quadratic. 60 plants + 5 Enrichments = 560 IC/s, not 1,260. Ten Enrichments with 80 plants still beat anything else you can build. This is a structural fix (a product of two counts), not a tuning nerf, so I think it clears the bar in the tenet clarification. I flag it for the Adversary and the President to overrule.
  - It also revives the strategic resource: lose the Extractor, lose the bonus.
- **Option B: keep the multiplier, add a running cost.** Each Enrichment draws reactor upkeep that grows with the plants it boosts, `0.9 IC/s per boosted plant`. This is a nerf in disguise and punishes the bank-building fantasy. I do not recommend it.
- **Option C (the pure-tenet answer, do it regardless): give the enemy an industry answer.** Register a new investment `gridraid` on a new `industry` axis (`norm.industry = (Power Plants + 3 x Enrichments) / 40`). Grant: for 4 minutes, penetrators score Power Plant and Enrichment clusters up, exactly like the Aura Bombing investment does for radar clusters (`fearAuraBonus`, line 9491). Band 2 and up, cap 1, need .6. An Enrichment hit is already a fallout breach (line 8367: firestorm and -6 stability). A nuclear park under Grid Raid is a real risk. That is the tenet: scale invites a scarier enemy.
- **Option D: change nothing.** If the President wants the glut kept, then C is mandatory, because there is no enemy answer today.

**Verdict on the building: REWORK** (A) **and add C.** Details are in the entry below.

### 1B. The ammunition production chain. My view: no chain.

I have real reasons to push back, not just "no".

1. **It is the wrong shape.** The President also said to avoid a deep supply chain. An ammo chain is the definition of one. Ammo for every gun fails the One-Button Law the moment a unit can be "out of ammo" because of a stock somewhere (per-unit attention at scale).
2. **We already built a small one and it shows the problem.** Components (`COMP`, line 3790) are capped at 60 (line 8103). The start base has 8+ Factories (capital preBuild plus `START_FACTORY_PER_CITY = 1` in 7 cities, lines 4185-4186). Each makes .35 alloy/s, so the 60 cap fills in about 21 seconds. Only two units use alloy at all (Goliath 2, Mammoth 3, lines 3798 and 3806). Eight units use rocket parts. Nothing ever waits on a component. A chain that never binds is invisible.
3. **Ammo already exists where it matters.** The munitions stockpile (`MUN_BASE_CONV`, `munCensus`, `tickLaunchers`, lines 8906-8970) is a real ammo system for strikes. Air units carry ammo and rearm at bases (`rearmAircraft`, line 5154). The Ammunition Depot is a +25% fire-rate aura (line 4073). Adding a fourth ammo thing makes the manual worse.
4. **It does not solve the real problem.** IC piles up because unit prices collapse (see `unitCost` below) and because the real brakes are manpower and weight. A sink has to be a place where IC alone buys something. A chain that needs MP, time and stock is not a sink.

**What I would do instead, in order.**
- **The v4.17 Megaproject Ledger is the sink.** Do not re-propose it. Audit note: price its entries against late income (hundreds to thousands of IC/s, not tens). Let projects also eat alloy and rocket parts so components finally bind (see Missed chains).
- **Allies already are a stated IC sink** (27,000 to 105,000 IC each, line 9119-9146). But each hire permanently shaves the influence cap by its influence price (line 9314), and `INF_CAP` floors at 100 (line 9148). So at most 2 or 3 hires exist. It is a one-time spend, not a sink.
- **If the President still wants ammo as a sink, make it one standing choice, never a chain.** "Ammunition grade": Standard (free), High-Velocity, Exotic. The choice is global, set once. The cost is an income-side drain, never the bank (the upkeep rule, line 8119-8121): `0.01 IC/s per point of damage dealt over the last 10 s`, subtracted from `icR` before the `IC_FLOOR` clamp (line 8120). A war of 10,000 damage/s then costs 100 IC/s. It scales with volume, is automatic, and cannot cause a death spiral because of the floor. A grade buff (say High-Velocity +25% damage) is a player buff, so it needs the enemy's answer. The Walls already answer a dominant damage family (`fam:` axes, line 7741+) and Fear's army term counts `d.ic` (line 7522). That is enough, but note it. Numbers are for tuning, not final.
- **Hook, not a proposal:** a conversion of IC into manpower belongs with the HELD Market/Command and army-cap/training ideas. I only name it. It is the sink that would actually hurt, because manpower is the real throttle.

---

## PART 2. The audit

### A. Core systems

**1. IC income.** Base 6/s plus buildings, times `1 + G.mult.econ` (lines 8102, 8107-8108). Net of upkeep, clamped to `IC_FLOOR = 8` (lines 8041, 8120). IC is not capped.
- **KEEP.** Why: the floor means a bombed nation can always recover, and nothing caps the fantasy. The only caution is the glut, covered above.

**2. Manpower.** Base 4/s plus Housing, Cloning Facility, and a gentle city trickle (`cityRecruit`, line 4366). Hard cap 900 (`Math.min(900, ...)`, lines 8125 and 8285). Army cap = `12 + floor(MP/25) + ...` times 6 (`armyCap`, line 4433).
- **KEEP, with a hook.** Why: manpower is the brake that makes IC matter, and I like that. The 900 hard cap and the `MP/25` link mean spending MP lowers your cap. That belongs to the HELD army-cap and training design, so I name it only as a hook and change nothing.

**3. Influence and momentum.** Income = `(2 + infBonus) x effStab/100 x momentum` (line 8157). Momentum climbs to 3x over about 75 s of not spending, and snaps to 1.0 on any spend (lines 8153-8156). Spends: research draw (line 8148), building placement (line 4535), ally hire (line 9313). Cap 600 minus ally penalty (`INF_CAP`, line 9148). No building makes influence. Research Labs only discount it (`resCostOf`, line 5296).
- **REWORK (small).** Why: this is the "stale" the President named. Every building you place resets momentum (line 4535). Building is exactly what you do in prep, so momentum never gets a chance to matter when it should. The brake that actually bites on mass building is the influence price per building (`infCostOf`: `0.035 x IC + 2`, line 4509), not momentum.
- **Change:** placing a building still costs its influence, but only research spend and ally hire reset momentum. Momentum is then about "do I save for the big research or spend now", which is the choice it was built for. Enemy answer: none needed. Influence buys only buildings and research, and the building price remains the throttle on coverage. It is a mild buff to expansion pace; if the Adversary calls it creep, the fallback is to keep the reset but halve its snap-back (to 1.5 instead of 1.0).

**4. Era IC multipliers (`G.mult.econ`).** Fusion +.45, Space Age +.70, Sky Fortresses +.30 (lines 4127, 4128, 4141).
- **KEEP.** But note **it is invisible**: `em` also multiplies manpower (`mpR *= (1 + G.mult.mp) * em`, line 8108). The tech cards say only "Industrial Capacity". Fix the three card texts to say "Industrial Capacity and Manpower". See Broken or invisible.

**5. Upkeep.** Flat IC/s drains: capital ships (5 to 17), Mastodon 3, Shield Generator 2, Curtain Wall .5/min (lines 3826-4037). Garrison costs 0.12 IC/s per weight (`GARRISON_UPKEEP_PER_WEIGHT`, line 8431 region). Logistics Hub cuts it up to 60% (line 8119). Net income is floored (line 8120). Upkeep never touches the bank. Good.
- **KEEP.** Why: it follows the rule (lowers income, never drains the bank). But it is flat and tiny. A Super Carrier costs 17 IC/s; at 1,000+ IC/s that is nothing. The tenet says the answer to too-strong is a real cost. For capital hulls I would **UPGRADE** upkeep with a gentle multiplier on count (each additional capital hull adds 10% to every capital's upkeep). That is a cost, not a cap, and the player may still field 50. This is a small change, listed for the President.

**6. Unit price stack (`unitCost`, line 4465).** `d.ic x disc x srMult x max(.1, 1 - sum of discounts)`, with `disc = max(.22, 1 - .09 x (n - 1))` and a minimum of 8 IC.
- **REWORK.** Two problems.
  - **The factory-count discount is the original "air was dirt cheap" mechanic.** `n` is the count of buildings with `d.prod === domain` (`facsFor`, line 12163). Ground starts at n >= 8 (capital preBuild plus one per city, lines 4185-4186, 4264), so ground units are already 37% of their listed price at turn 1 and hit the 22% floor at the tenth. Air starts at n = 1 but reaches 22% at ten Airbases. Each Airbase also adds +6 hangar slots (`AIR_SLOTS`, line 4455), so more Airbases means more room AND cheaper planes. That is the President's own complaint ("dirt cheap once you had many airbases"). The floor also means the card text "More factories mean cheaper units" stops being true after the tenth, with no warning.
  - **Flat building discounts hit the 0.1 floor in three or four copies.** Munition Factory -8% (line 4078), Industrial Combine -5%, Superconductor -30% elec, Space Station -30% space, Gene Facility -15% bio, Cloning Facility -50% clone. Four Superconductors take electronics to 90% off. Past that, copies do nothing and nothing says so. IC cost is then trivial and only manpower binds.
- **Change:**
  1. Air only: slope .09 down to .05, floor .22 up to .45. This is a nerf. The evidence is the President's own list (v1 wrong-list item 1) and the double dip with `AIR_SLOTS`. Mark it **the President's call**. Ground and naval keep today's curve (the Line is the point of the game).
  2. For every domain, show the real price and the floor on the build card ("-63% from 8 Factories (floor at 10)"). The card already lists discounts as `pd` rows (lines 12345-12347). Add the factory row and a "floor reached" marker.
  3. Leave the 0.1 floor. A zero-price unit helps nobody.
- Enemy answer for the air change: none needed (it is a cost fix, not a buff).

**7. Strategic resources (SR).** Eight nodes: steel, oil, rare, uranium, twice each (line 4255). An Extractor on a node sets `G.owned[type] += 1` (line 4559). Steel -18% ground IC, oil -18% air/naval, rare -15% space (`srMult`, line 4440), uranium -30% strike IC (`stratCost`, line 8852).
- **REWORK.** Why: it is the "barely used" layer the President named, and it has two real bugs. (a) `G.owned.steel/oil/rare` never go down, so destroying the Extractor keeps the discount forever (no decrement anywhere; only uranium is recomputed, line 8919). (b) The node stays `used = true` forever (lines 4501, 4559; `n.used` is never reset), so a destroyed Extractor can never be rebuilt, and a lost uranium deposit is lost for the match. The enemy ranks Extractors at 84 (`busterScoreBase`, line 9492), so this will happen.
- **Change:** recompute all four from live Extractors (like uranium), free the node when its Extractor dies, and let the second deposit of a type do something (see Missed chains). The text "they decide everything late-game" in the manual (line 799) is not true yet.

**8. Components (`COMP`, line 3790).** Alloy from Factory .35, Heavy Foundry .4, Armor Plate Mill .35, Sky Dock .4, Grand Arsenal .4, Logistics .3. Rocket parts from Space Center .5, Space Station .8, Logistics .3. Stock capped at 60 (line 8103).
- **REWORK (or CUT).** Why: nothing binds. Eight Factories fill 60 alloy in 21 seconds. Two units use alloy. Five buildings exist mainly to make alloy that nobody needs. A resource that cannot bind is dead weight.
- **Change:** raise the stock to per-producer storage like munitions (`MUN_STORE_BASE/PER`, line 8913): base 60 plus 20 per producer, no hard cap. Then make Megaprojects (v4.17) and the big hulls consume them, so volume of production finally matters. If the President will not tie them to Projects, the cleaner answer is CUT components and drop `comp` from Goliath, Mammoth and the satellites. I prefer the tie-in. Dependencies if cut: `comp` in 11 unit defs (lines 3798-3911), `makes` on 6 buildings, `G.comp`, the HUD line (line 12211), `unitReqUnmet` (line 4462), `queueUnit` (line 5267), AAR (`componentsMade`).

**9. Munitions stockpile and warheads.** Conventional rounds: `MUN_BASE_CONV .15/s` plus .3/s per Munition Factory, store 20 per plant (lines 8910-8913). Warheads: fissile feed `0.05` per Enrichment (only while the deposit is held) plus `WH_PP = .008` per Power Plant, assembled at `.06/s` per Warhead Plant for 12 MP each (lines 8914-8921, 8957).
- **KEEP.** Why: it is a real chain that works and scales with volume ("no cap on rounds"). The line "power plants breed plutonium" is the best link in the domain. Strike side belongs to the `strikes` seat. One note: with 100 Power Plants the plutonium feed alone is `.8/s`, so the deposit-fed Enrichment feed (`.05`) is trivial by comparison. After Option A, Enrichment should add real fissile (raise `enrich` to `.25`) so the deposit matters again.

**10. Salvage.** Every enemy kill refunds `3 + 6% maxHp` IC (Nanotech: `5 + 14%`), capped at 400, x1.5 near a Salvage Yard (`salvageRefund`, line 8789).
- **KEEP.** Why: kills pay, and the refund grows as enemy HP grows, which is the exponential feel. It does not count toward Fear's industry input (`_icGross`, line 8108), good.

**11. Reinforce and city trickle (`cityRecruit`, line 4366).** Gentle MP and free militia per healthy city.
- **KEEP.** Why: it rewards holding cities and is explicitly not an engine.

---

### B. ECON buildings

**Power Plant** (line 3996). +7 IC/s for 120 IC / 55 MP. **KEEP.** Why: it is the exponential. The text "Needs a workforce" describes nothing in code (the only workforce is its 55 MP build cost; grep finds no other use). **UPGRADE text only:** "+7 IC/s. Fuelled plants gain more from Uranium Enrichment."

**Housing Block** (3997). +3 MP/s, +4 cap (about 24 weight). **KEEP.** Why: the cheapest manpower. Army-cap interplay is a HELD hook.

**Comms Tower** (3998). +0.5 stability-cap step (x14 = +7) and a 7-point reserve. **REWORK.** Why: reserve max sums per tower (`resMax += stabRes`, line 8104) but the refill is a flat `0.15/s` no matter how many towers stand (line 8141). Ten towers make a 70-point reserve that takes 8 minutes to refill. The card does not say. **Change:** refill `0.02 x resMax` per second (about 50 s to full for any number of towers), so each tower really adds rate and size. No enemy answer needed (it is a bug fix to match the card).

**Propaganda Bureau** (3999). +1.1 cap step (x14 = +15.4). **KEEP.** Why: three of them reach the clamp at 100 (`65 + 46`, line 8149), and later ones do nothing. That is the stability seat's call (cap rules); I note it for them.

**Reconstruction Depot** (4000). Revives a dead district every 20 s for 60 IC (`updCivil`, line 10504). **KEEP.** Why: scales per depot, tied to cities. At late income 60 IC is nothing; Megaprojects will want a bigger sink than this.

**Siren Net** (4001). Evacuation cuts stability loss to 30% (`civMul`, line 10489). **KEEP.** Why: clear, local, scales with coverage.

**Salvage Yard** (4002). x1.5 refund within 700 px. **UPGRADE.** Why: the loop `break`s after the first yard (line 8791), so a second yard does nothing. The designer's rule is "no stacking caps". **Change:** each yard in range adds +50% (additive, so two give x2.0). Enemy answer: none; it is a rebate on kills already made, still capped at 400 per kill.

**Extractor** (4003). +4 IC on a deposit. **REWORK.** See Strategic resources. Fix node release and live recompute. Also give the deposit something the second copy can use (Missed chains).

**OTEC Plant** (4004). +9 IC/s seabed, 60% less damage. **KEEP.** Why: it is the safe, buster-proof economy and a good "depth" lever (the Line). It looks bad next to Option-A-less Enrichment; Option A fixes that.

**Current Turbine** (4005). +3 IC/s, 55 IC / 20 MP. **KEEP.** Why: best IC per manpower in the game (.15 per MP vs Power Plant .127).

**Industrial Combine** (4097). +8 IC, +25% build speed, -5% unit IC (all stack). **KEEP.** Why: no research, volume reward. Build speed has no ceiling (`conspd`, line 8289), which fits the tenet.

**Hydrophone Array** (4006, SPEC). +6 s of landing forecast, hard max 40 s (`SB.LEAD_MAX`, line 7704). **KEEP.** Why: a clean information chain. The 40 s ceiling is reached with 7 arrays; later ones silently do nothing. Say so on the card.

---

### C. PROD buildings

**Factory** (4008). Ground production, garrison, +.35 alloy/s. **UPGRADE.** Why: its card says "More factories mean cheaper units", which is the floored discount in `unitCost`. Rewrite the line as throughput ("each Factory has its own queue") and let the discount be a visible number (see unit price stack). The alloy trickle is covered in Components.

**Mantle Tap** (4009). 9 IC plus 3 abyss = 12 IC/s, self-burying, buster-proof. **KEEP.** Why: the deep economy. It deserves the same Enrichment-style reward as plants. I would let Option A's fuelled bonus also cover Mantle Taps, so the underground path is not left behind.

**Barracks** (4010). Cheap infantry garrison. **KEEP.** Why: `ground` seat owns the units.

**Shipyard** (4011). Naval production. **KEEP.** Why: naval has no discount until you build many; fine.

**Airbase** (4012). Air production, +6 hangar slots, garrison of fighters. **KEEP** (the discount problem lives in `unitCost`, entry 6).

**Heli-Depot** (4013). Rotor production, +6 rotor command. **KEEP.**

**Space Center** (4014). Space production, +5 lift, +.5 rocket parts/s. **KEEP.** Note it is `spaceport` in code but `spacecenter` in `busterScoreBase` (line 9492), so it never gets its 72 rank (see Broken).

**Sky Dock** (4015). Sky warships, makes alloy. **KEEP.** `space` and `airsea` seats own the hulls.

**Grand Arsenal** (4021). Heaviest hulls, makes alloy. **KEEP.**

**Autonomous Plant** (4061). +6 IC/s, and every 16 s it spawns one free Shock Trooper (or an Android every 4.8 s with a Deep-Ore Excavator) that costs no IC and no MP (line 8231). It respects the weight cap. **KEEP.** Why: this is the best idea in the domain. The army grows with building count and costs zero attention. It is also the only IC-free army source, so note it as the model for any new sink or source: capped by weight, free of clicks. Text bug: Deep-Ore says "70% faster" but the code multiplies the interval by .3 (about 3.3x the rate).

---

### D. Production lines and infrastructure with a production role

**Missile Works** (4052), **Heavy Foundry** (4053), **Aero Works** (4054), **Armor Plate Mill** (4055), **Avionics Works** (4056). Each unlocks or arms a unit with no research; stacked copies give more garrison (`garrAura`, lines 8243-8262). **KEEP all five.** Why: this is the research-free path and it scales by count. Two points: the garrison fill walks every building against every building every 22 s (a perf worry, not mine to fix here), and the Heavy Foundry and Armor Plate Mill both make alloy nobody needs.

**Veterans' Hall** (4095). **KEEP.** `ground` owns it.

**Rotary Cannon Works** (4079) and **Plasma Bastion Works** (4080). `bDef` 1 and 2, city self-defence tier (`G.bDefTier`, line 8105). **KEEP.** Why: a one-shot "build it and every city is stronger". They use `Math.max`, so extra copies do nothing, which is right for a tier.

**Research Lab** (4058, TECH). -8% research cost and +14% speed each (floor .3, lines 5296-5297). **KEEP.** Why: a stack that matters. The .3 floor is reached at 9 labs (no warning). Show it.

**Logistics Hub** (4094). -18% upkeep (floor 40%), +.3 alloy and parts. **KEEP.** Why: it is the cure for the upkeep cost, and it works.

**Industrial Combine, Fortress HQ, Garrison Stockpile, Garrison Factory, Mobilization Hub** (4097, 4096, 4041-4043). Garrison and weight budget. **KEEP** (the `systems` seat owns caps).

---

### E. SPEC buildings

**Uranium Enrichment** (4069). 260 IC / 90 MP. `ppBonus .4`, `enrich .05` (only held), nuke gate, fallout on death. **REWORK.** See Part 1A. Concrete change: swap the global `gmod` for the local feeder (8 plants, +50%, 450 px, only while the deposit is held), raise `enrich` to .25, add Grid Raid as the enemy answer. Dependencies on `ppBonus`: `recalcBuildings` (line 4393 initial), `updateGame` line 8101-8104, `BMOD_LABELS` (line 13238), tip at line 12662. Also fix the tip at line 12644, which still says strikes cost stability and Enrichment cuts that; only taboo strikes cost stability and the deposit gives the discount.

**Warhead Plant** (4077). 12 MP per warhead, stores 6. **KEEP.** It already lets plutonium alone feed warheads. The text says "Fed by Uranium Enrichment, or slowly by reactor plutonium", which is accurate.

**Munition Factory** (4078). +.3 rounds/s, +20 storage, -8% unit IC, +1 garrison. **KEEP.** Text bug in the comment at line 5261 (it says Munition cuts manpower; it does not). Dead comment only.

**Psionic Relay** (4065). `econ: { stab: -.143, inf: -2 }`, rof and range aura. **REWORK.** Why: the card says its static "trickles away influence". `econ.inf` is read nowhere (grep finds no `e.inf`), so the influence cost does not exist. The cap penalty is real. **Change:** delete the influence claim from the card (the stability-cap cost is already a real cost). `psi` seat may decide otherwise.

**Cloning Facility** (4066). Clones -50% IC, all units -10% manpower, +8 cap (about 48 weight), +2 MP/s. **KEEP.** Why: huge and specialised, as intended. Stacks hit the manpower floor at 9 copies.

**Deep-Ore Excavator** (4067). +14 IC, `autoFast`, -15% mech. **KEEP.** Why: it makes Autonomous Plants about 3.3x as fast, which is the volume dream.

**Gene Facility** (4068). Bio units +35% HP and -15% IC per copy. **KEEP.** Why: additive and stacking, as the designer wants. `bio` seat checks the HP effect on clones.

**Automated Assembly Line** (4070). +30% build speed, mechanical recruitment x.6 time, +3 drones per batch, drone speed. **KEEP.** Why: strong, stacking, no cap on batch size. Mech speed floors at .3 time (two lines), drone speed at .2.

**Data Center** (4071). Drones cost 0 MP, research +40% speed per copy. **KEEP.**

**Antimatter Extractor** (4072). +1.2 antimatter/s, stock cap 300. **KEEP.** Why: fragile on purpose (110 HP). The 300 cap is a stockpile cap, fine.

**Battle-Droid Foundry** (4074). Builds droids and mechs anywhere, -12% manpower, floors at 9 copies. **KEEP.**

**Space Station** (4075). +8 lift, +.8 rocket parts, no-launch, -30% space IC (floors at 3 copies). **KEEP.** The key in `busterScoreBase` is wrong (see Broken).

**Mass-Driver Railway** (4076). A railgun emplacement. **KEEP.** `defense` and `space` seats own it.

**Superconductor Facility** (4081). Elec -30% IC, research -10% influence (floors at 4 and 7 copies). **KEEP.**

**Mantle Forge** (4082). +10 IC, -7 stability cap, mech -30% IC. **KEEP.** Why: a real trade, hurts the cap. Strictly weaker on IC than the Mantle Tap (12 for 340 vs 10 for 320), so its identity is the mech discount, which is fine.

**Underground Airwing** (4083). +3 air slots, buried, auto-replaces fighters. **KEEP.** Why: 38 IC per slot vs the Airbase 30, plus it is hard to hit. Its name in `busterScoreBase` is wrong (`ugairwing`, see Broken).

**Tractor Beam** (4084). **KEEP.** `psi` seat owns it.

**Heavy Port, Military Base, Allied Air Foundry, Allied AA Depot, Allied Armory** (4086-4090). Extras for the Allies clump. **REWORK (make visible, fix Military Base).**
- They do nothing until an ally battalion has been hired (`tickAllyBattalions` returns at once with `G.allyBattalions` empty, line 9373 area; the extras live in `deliverAllyClumpExtras`, line 9353). The build card does not say. A player can pay 300 to 420 IC for a building that is idle all game.
- **Change:** the card and the SPEC status strip show "idle: no ally hired". Military Base says "extra copies add nothing"; that is the one volume building the game deliberately caps. Make each copy multiply the clump interval by .85 (floor 30 s stays), so copies keep helping. Enemy answer: none; allies cost permanent influence cap.

**Nanite Foundry** (4085, DEF). **KEEP.** `automation` seat owns it; its +60% build speed stacks.

---

## PART 3. The sections

### Dead weight

1. **`G.res` and `resR`.** `resR` is computed from `e.res` (which no building sets) and `G.res += resR * dt` accumulates a number nothing reads (lines 8102, 8104, 8108, 8125). Delete `G.res`, `resR`, `mult.res`. The HUD id `resR` now shows the tech era name (line 13521), so the name is a trap.
2. **`econ.inf: -2` on Psionic Relay.** Never read. Remove it and the card claim.
3. **Comment and stale text.** Line 5261 says Munition cuts manpower; it does not.
4. **Comms/Propaganda comment says the reserve is "capped hard at 100"** (line 8131). The code has no such cap.
5. **Tip at line 12644** says strikes cost stability and Enrichment cheapens that. It does not.
6. **Components as a resource** (see entry 8). They bind nothing.
7. **Costs `costGround`, `costAir`, `costNaval`, `costDrone` in `recalcBuildings`** (line 4393). No building sets them. Harmless, but they are scaffolding.

### Broken or invisible

1. **Dead Extractor never frees the node and never removes the discount** (steel/oil/rare). Lines 4501, 4559, 8919. See entry 7.
2. **`ppBonus` ignores the deposit.** It keeps working after the Extractor dies, though the card says "from a held uranium deposit" (4069, 4392-4396).
3. **`recalcBuildings` counts captured buildings.** It only skips `done === false` (line 4394). A captured Gene Facility or Cloning Facility (they have garrisons, so `setCityCaptured` seizes them, line 4343) still gives its global discount. Add `captured || hp <= 0`.
4. **Wrong keys in `busterScoreBase`** (line 9492). It checks `ugairwing`, `amextractor`, `spacecenter`. The real keys are `airwing`, `antimatterex`, `spaceport`. So the Underground Airwing, Antimatter Extractor and Space Center all fall to the default rank 12 instead of 100, 92 and 72. The enemy under-targets exactly the buildings the code says it prizes.
5. **Era IC bonuses also boost manpower** (line 8108), but the cards say IC only (lines 4127, 4128, 4141).
6. **Comms reserve refill is flat** (line 8141), so stacking towers grows the reserve but not its speed.
7. **Floors with no warning.** Unit price floor at .1 and `disc` floor at .22 (line 4465 to 4471); manpower floor at .1 (line 5261); Research Lab floor at .3 (line 5296); Hydrophone max 40 s (line 7704); Salvage Yard stops after one (line 8791); mechanical and drone speed floors (lines 5272-5275). All silent.
8. **Deep-Ore says "70% faster"** but multiplies the interval by .3, which is about 3.3x the rate (line 8231).
9. **Power Plant "Needs a workforce"** does nothing (line 3996).
10. **Ally support buildings** are idle until an ally is hired and nothing tells you (line 9373).

### Missed chains

1. **Strategic resources should GRANT, not gate** (the President's own fix). Give each held deposit a second job: Steel doubles alloy from every Foundry and Plate Mill; Oil halves Airbase rearm time (`rearmAircraft` base dock timer, line 5165); Rare Earth +25% lift from Space Centers and Stations; Uranium feeds Enrichment (Option A). A second deposit of the same type then adds a second dose instead of nothing.
2. **Uranium after v4.18 "strikes cost no stability".** The deposit's `-40% stability cost` becomes meaningless (`stratStab`, line 8853). Give uranium a new reason: it should be the ingredient for the strongest strikes, and the thing a Scorch order burns. Hook only; `strikes` owns the numbers.
3. **Components and Megaprojects (v4.17).** Let projects consume alloy and rocket parts, and let the stock grow with producers. That turns Heavy Foundries and Space Stations into project suppliers.
4. **Industry has no enemy.** Add Grid Raid on an `industry` axis (Option C). Without it, the strongest economy in the game faces no tailored counter.
5. **Seabed economy and Enrichment.** Under Option A, let fuelled bonuses also cover Mantle Taps, so every deep economy path grows with the Enrichment park.
6. **Overload and Scorch (v4.18).** If Overload multiplies Power Plant output, it will stack with Enrichment. I would let it multiply only the base 7, so the two do not become a product again. If Scorch destroys your own Enrichment, the fallout rule already punishes it, which suits the theme.
7. **Allies and IC.** The influence cap floor at 100 limits hires to 2 or 3, so allies are not a real IC sink. If the President wants allies to absorb IC, let a hire's influence price decay slowly instead of being permanent. That is the `systems` seat's call; I only flag the link.
8. **Held ideas:** army cap and training, Market/Command and the Corporate Charter will decide how IC turns into manpower. I propose nothing there.

### The Keeper's top 5

1. **Rework Uranium Enrichment into a local feeder (Option A) and add Grid Raid (Option C).** It removes the only count-times-count multiplier, brings Enrichment into line with the deposit, and gives the industry snowball a scary answer. Numbers: 8 plants, +50%, 450 px, deposit held, `enrich .25`.
2. **Repair strategic resources.** Free the node when an Extractor dies, recompute steel, oil and rare from live Extractors, and give each deposit a second job that a second copy can double. Without it the "strategic" layer does not work at all.
3. **Fix the unit price stack.** Show the real discount and floors on the card, and flatten the air curve (slope .05, floor .45) as the President's call. This is the actual source of "IC has nowhere to go" and "air is dirt cheap".
4. **Make components bind, or cut them.** Per-producer storage, tied to Megaprojects. Right now nothing in the game ever waits on alloy or parts.
5. **Fix the enemy's economic targeting and the silent bonuses.** Correct the three wrong building keys in `busterScoreBase`, skip captured buildings in `recalcBuildings`, make `G.res` and the Psionic Relay influence claim disappear, and make the era multipliers say they also raise manpower.
