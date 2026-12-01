# Seat 10: ECONOMY. The Adversary's paper

*I re-grepped every code claim in `title.html` (14,804 lines, v4.16.0). I also read the President's words of today, `CLAUDE.md`, and the ROADMAP lines the Keeper did not cite (lines 450, 501, 702, 747). The Keeper's paper is careful and mostly right on the code. My fight is about what to do with it.*

## Verdict in four lines

1. The code facts are about 90% sound. I found nine real errors (below). None of them changes the main picture.
2. The Keeper's Option A (Enrichment as an 8-plant feeder) is a bigger nerf than the President asked for. It also breaks two of the President's rules. I reject it as written.
3. The Keeper's "ammo grade" drain does not give the President what the President asked for: a place to put the bank. It is also an unanswered +25% damage buff.
4. Three small "fixes" are really buffs or nerfs with no proof: momentum, Comms refill, and the capital-hull upkeep ladder.

---

## PART 1. Fact-check

### Confirmed (I read the line and it is right)

- Income from plants is `7 x PP x (1 + .4k)`: `gmod ppBonus .4` (4069), summed by `recalcBuildings` (4393-4394), read as `ppB` (8101), applied to `b.key === 'powerplant'` only (8104), then times `em` (8107-8108). The table is correct arithmetic, row by row. It leaves out the base 6, other income and `em`, so real numbers are higher.
- `recalcBuildings` runs every tick (8100) and only skips `done === false` (4394). So captured buildings still count. Right.
- No cap on Enrichments. `bldLocked` needs only `G.owned.uranium` to be truthy (4513). Right. `munCensus` rewrites `G.owned.uranium` once a second from live Extractors (8919). So a dead uranium Extractor also blocks NEW Enrichments, but old ones keep the +40%. Right.
- `G.owned.steel/oil/rare` only go up (4559). `n.used` is never reset (grep finds the only write at 4559). Right. Bunker busters rank Extractors 84 (9492), so a dead deposit is a real case.
- Fear: `CAP_I 1.5`, `K_I .33`, `BASE_I 24` (7517, 7527) put the industry clamp at about 562 x diff IC/s. Right. `FLEET_INVEST` has no `industry` axis (7678-7759). Right. Siege Station is `minBand: 4` (7693). Right.
- Wrong keys in `busterScoreBase` (9492): `ugairwing`, `amextractor` and `spacecenter` are wrong. Real keys are `airwing` (4083), `antimatterex` (4072), `spaceport` (4014). Right. Good catch.
- `G.res` / `resR` are dead: `e.res` is set by no building. Only 8102, 8104, 8108, 8125 touch them. Right. `resR` is also a live HUD id (872, 13521).
- Psionic Relay `econ.inf -2` is read nowhere (4065; no `e.inf` anywhere). Right.
- Deep-Ore says "70% faster" but the code does `spawnEvery * .3` (8231). That is 3.3x the rate. Right.
- Ally support buildings do nothing until a battalion exists (`if (!G.allyBattalions.length) return`, near 9383). Right. The Allies panel does show "SUPPORT IN EFFECT", but the build card does not warn you.
- The tips at 12644 and 12662 and the manual at 799 are stale on strikes. Right (`stratStab`, 8853, only charges taboo strikes).

### FALSE or wrong (with the real line)

1. **FALSE: "Space Station ... the key in `busterScoreBase` is wrong."** (Part E, Space Station.) The key `spacestation` is correct and is in the 72-rank list (9492). Only `spaceport`, `airwing` and `antimatterex` are wrong. The Broken section lists the right three. The entry contradicts it.
2. **FALSE: Salvage Yard "still capped at 400 per kill."** `salvageRefund` clamps to 400 first, then multiplies by 1.5 (8790-8791). One yard already pays up to 600. The Keeper's additive stacking has no cap at all: three yards pay up to 1,000.
3. **FALSE: "`makes` on 6 buildings"** (Components, CUT dependencies). It is 8: Factory 4008, Space Center 4014, Sky Dock 4015, Grand Arsenal 4021, Heavy Foundry 4053, Armor Plate Mill 4055, Space Station 4075, Logistics Hub 4094.
4. **FALSE: "`comp` in 11 unit defs."** It is 10: 3798, 3806, 3830-3836 (seven), 3911. The 11th grep hit is the `G.comp` initialiser at 4207.
5. **WRONG: "ground units are already 37% of price at turn 1."** The map has 7 cities (4248) and one pre-built Factory each (4196). That is `n = 7`, so `disc = .46`. You reach .37 only with a megacity (+1). Also `facsFor` counts every building with `prod === 'ground'` (12163): Factory, Battle-Droid Foundry, Veterans' Hall. Barracks has no `prod` key, so it does not count.
6. **MISSED, and worse than the Keeper said:** `facsFor` (12163) does not check `done` or `captured`. An unfinished or captured production building already cuts your unit prices. `facsForUnit` (12165) does check both. The two disagree.
7. **FALSE: "the economy snowball is the only thing in the game with no scary answer."** Four partial answers exist. (a) Industry is the first input to Fear (7527), so your income raises F and wakes every investment. (b) The Siege Station cuts IC x0.85 (7693, 7581). (c) Burrowers answer the buried share of income (7759). (d) An Enrichment already ranks 92 for busters and its death is a firestorm plus -6 stability (8367). What is true: no hull is *tailored* to an industry axis.
8. **WRONG: Option A "revives" OTEC.** A fuelled plant makes 7 x 1.5 = 10.5 IC/s for 120 IC. OTEC makes 9 for 170. The plant still wins on raw IC. Only an Enrichment park that also fuels seabed plants would help OTEC.
9. **WRONG line cites.** The stability-cap clamp is 8128, not 8149. The research draw is 8150, not 8147. Minor, but the Clerk will copy them.

### Misleading, though the arithmetic is right

- **"Pays back in about 3 s at 30 plants."** True as a ratio: 260 / (2.8 x 30) = 3.1 s before `em`. It leaves out 90 MP, 13 s of build time, and the 3,600 IC and 1,650 MP you spent on the 30 plants first. In MP terms, Enrichment is 84 IC/s for 90 MP. A plant is 7 IC/s for 55 MP. So the real finding is that Enrichment is about 7x better per MP. That is a sharper fact than "3 seconds".
- **"Quadratic."** It is bilinear (`PP x k`). It is only quadratic if both grow together. In practice the brake is MP, not IC (the Keeper's own point in Part 1B).
- **"Every other stacking building is linear."** Nearly. But `unitCost` (4465-4471) is a product of three things: factory discount x deposit multiplier x building discounts. And one Deep-Ore flag multiplies every Autonomous Plant by 3.3x. The Keeper keeps both.

---

## PART 2. Weighing the Keeper against the President's words

### Uranium Enrichment

The President said four things: it "steamrolls all of your money" and that "is fine"; the explosion on a hit "is fine"; "80% is a lot of bonus"; and the fixes could be "drop it down to 20%" or "have it cost more ... something more material."

What "80%" is: two copies. `ppBonus .4` stacks (ROADMAP line 501: "2 = +80%"). So the President's complaint is the **size of each copy**. The President offered two dials: the percentage and the price. The President did not ask for a new mechanic.

The Keeper rejected the price dial without testing it. Option B was an upkeep drain, which is not "cost more". And the Keeper's Option A is not the percentage dial either. It is a new rule. Compare the numbers (excluding base income and `em`):

| Plants, copies | Today (+40% each) | President's 20% | Keeper's A |
|---|---|---|---|
| 30, k=5 | 630 | 420 | **315** |
| 60, k=5 | 1,260 | 840 | **560** |
| 60, k=8 | 1,764 | 1,092 | **630** |
| 80, k=10 | 2,800 | 1,680 | **840** |

A cuts late income by 56 to 70%. The President's own 20% cuts it by about 38%. The Keeper called A "a structural fix, not a tuning nerf". The table says it is a nerf, and a harsher one than the President suggested. The Keeper also admitted this "clears the bar" only by the Keeper's own reading.

Why I reject A as written:

- **It fails the nerf test.** The tenet needs "blatantly overpowered" plus proof. The proof in the ROADMAP points the other way. Report 13 (ROADMAP 702) was a victory with 27 Enrichments, but with min stability 25% and 491 fleet on arrival. Reports 7 and 11 were a pyrrhic win and a defeat. This is not "you literally could not lose".
- **The 8-plant limit is a stacking cap.** `CLAUDE.md`: stacking "is meant to be only limited by your money." A is limited by a number you cannot buy past. Ten Enrichments over 80 plants is the same as eight over 64.
- **It breaks the One-Button Law in a quiet way.** "Fuels 6/8" invites you to micro-place each Enrichment near plants. The plants sit in 7 cities about 800 px apart. Good play becomes layout work.
- **It lowers income, while the ROADMAP (450) says the root problem is excess IC with nothing to buy,** and the fix is "more toys to spend on, NOT a cap".
- **The fissile bump (`enrich .05` to `.25`) does nothing.** `rn = min(fiss, asm)` (8920). Warhead Plants make .06/s each. Fissile is already in surplus: 27 Enrichments feed 1.35/s. Raising it changes nothing until you own 30 Warhead Plants. If it did bite, it would be an unanswered strike buff (Fear's `fearArmyValue` counts IC of units and weapon-buildings only, 7522).

**My counter (call it A-prime), in the President's own dials:**

1. **Fix the deposit bug.** `ppBonus` counts only while a live uranium Extractor stands. Same rule as the warhead feed (8919). This is a bug fix, not a nerf, because the card already says so.
2. **Drop the bonus to +20% per copy.** This is the President's own number. It is the President's call, flagged as such.
3. **Make it local, with no 8-plant cap.** Each Enrichment boosts every Power Plant within 450 px by +20%, additive. This is the ROADMAP's own earlier plan (line 501, "400 px boost so reactor clusters get rich and risky"). Land and city space cap how dense a park can be. The world is the cap, not a rule.
4. **Price it harder.** The President said "cost more". Raise IC and MP by about 30% for each Enrichment you already own. The MP part is the real brake, and it is the "something more material".
5. **Answer: it already exists.** A dense park is one firestorm: `igniteFirestorm` and -6 stability on death (8367). The v4.18 Reactor Overload is built on the same idea (ROADMAP 530). A local bonus makes the clump real. A global one lets the player hide Enrichments in the safest corner, which is the opposite of "rich and risky".

**Grid Raid (Option C): yes, but small.** It is the one half of the Keeper's plan that obeys the tenet. But check the trigger: `(PP + 3 x Enr) / 40 >= .6` fires at about 12 plants and 4 Enrichments, at band 2. That is a tiny base. It should not fire in every game. Raise the divisor, or score only on *clustered* income, as `fearAuraBonus` does for radars (7583).

### Ammunition

The President said: "I kind of hate this, but I also like this idea ... we really need somewhere to put all this IC ... we want to avoid ... V2." The ROADMAP (747) adds the President's earlier line: "Ammunition is an upgrade, never a requirement ... IC on rounds makes them better/faster (the honest sink)." And ROADMAP 450: the root driver is excess IC; Report 13 ended with **367k IC banked** at 1,917 IC/s.

So the need is a place for the **bank**. Test the Keeper's drain against that:

- `0.01 IC/s per point of damage dealt` at a heavy 10,000 damage/s is 100 IC/s. That is 5% of Report 13's income and does not touch a 367k bank. It is a tax, not a sink.
- It is taken from `icR` before `IC_FLOOR` (8120). The code comment on that very line says the floor "hides a deep deficit". The sink would disappear into the floor, as upkeep already does.
- **FALSE: "the Walls and Fear's army term answer it."** The Walls trigger on a damage *family* share of 45% or more (7551-7552). A global +25% moves no family share. `fearArmyValue` sums `d.ic` (7522) and cannot see a damage grade. So the +25% has no enemy answer. By the tenet it is power creep.

What I would put on the table instead, still one standing choice and no chain:

- **Standing Ammunition Order:** Standard (free) / Heavy / Exotic. Set once. Units never run dry and never stop. A better grade fires better and faster, paid **from the bank, per shot**. If the bank is empty, the grade falls back to Standard (no gate, no death spiral). Price it so a full war costs a real share of income, not 5%. Numbers are for tuning.
- **The buff names its answer.** Make Exotic rounds feed a Fear axis (a new `rounds` input to F), so the fleet answers a rounds-rich army with a doctrine. Without that, it is the same hole the Keeper complains about in Enrichment.
- Whether this should wait for the HELD "supply as a bonus" design (ROADMAP big designs: "IC → Munition Works → depot stock per family") is the President's call. I say it should wait, and the Keeper's flow tax should not ship in the meantime.

---

## PART 3. Prosecution (KEEPs and reworks I reject or reshape)

**Influence momentum (REWORK).** I reject it. The Keeper's change stops building from resetting momentum. Check the numbers: base income is `2.0 x stab` (8157), so 1.3/s at 65% stability, or 4.55/s with Fusion. At the 3x cap that is up to 13.7/s. A building costs `0.035 x IC + 2` (4509): 6 to 11 influence. So building stops costing you anything that matters. The only reset left is research (draw-down every frame, 8150) and allies. That is not "mild". It removes the one thing that punishes mass placement, which `CLAUDE.md` calls the point: "rewards saving, punishes influence-spam". The President's complaint was that influence feels **stale**, meaning it does not bite enough. This makes it bite less. Keep the rule. If the President wants momentum felt, make it visible, not weaker. The Keeper's fallback (snap to 1.5) is the only version I could accept.

**Comms refill (REWORK).** Not a bug fix. The reserve is an *absorbing shield*: stability is held at 100 while reserve exists (8137 comment). Moving refill from a flat `.15/s` to `.02 x resMax` per second is 9x faster at ten towers (1.4/s vs .15/s). That is a large buff to stability, with no enemy answer, in the middle of the v4.18 Stability Armour work. The card never promised a refill rate. Send it to the `systems` seat, and do not call it a fix.

**Unit price stack: the air nerf (REWORK).** I would not ship it on this evidence.
- The proof is the v1 complaint in `CLAUDE.md`. The same file says air was "partially addressed in later versions" (hangar slots, fuel, ammo, RTB). The Keeper cites no run of this build.
- The tenet says the answer is a scarier enemy. That answer exists for air: Flak Belt (7680, axis `air`) and Thornback (7747, triple flak on aircraft). These fire on the air share. They are the enemy's answer already.
- Slope .05 and floor .45 is a 2.5x price rise at ten bases (.22 to .55 at n=10). That is a large nerf to a class that is already count-capped by hangar slots (4448).
- Accept only: show the real price and the floor on the card. That part is correct and visible. Mark the air curve as the President's call, and say there is no proof in the file.

**Capital-hull upkeep ladder (UPGRADE).** Nerf in disguise, and the same "count x count" sin the Keeper charged against Enrichment. Each extra hull raising every hull's upkeep by 10% makes 50 hulls cost about 5.9x each. That is a soft cap. The tenet allows a "real cost", but not a cost that grows with your own volume until you stop. The President said stack as far as the money goes. If upkeep must rise, make it flat and linear (raise `upkeep` per hull, 3826-4037). There is no run showing capital hulls are too strong.

**Autonomous Plant (KEEP, "best idea in the domain").** I agree it is good, but the Keeper stopped too early. With Deep-Ore, each plant makes a Combat Android (180 IC, 5 MP) every 4.8 s (8231, 3865). That is 37.5 IC/s of free army per plant, against 6 IC/s of cash. It is the strongest income-per-plant in the game and it skips both IC and MP. The weight cap is the only brake. The Keeper holds it up as "the model". It needs a line in the audit: "nothing to buy, nothing to micro, capped by weight". Also fix the card text: "3.3x as fast", not "70% faster".

**Components (REWORK, "make them bind").** Wrong direction. This is the Keeper's own argument against ammo, turned around:
- A project that waits on alloy and parts is a raw-to-refined-to-component chain. `CLAUDE.md` names exactly that as the rebuild's failure: "a deep supply chain that makes growth slow and conditional instead of exponential".
- The Keeper's per-producer storage (60 + 20 each, no cap) removes the stock ceiling. So it would never bind either.
- The Keeper rejects an ammo chain because "a sink must be a place where IC alone buys something", then proposes a project sink gated on stocks. That contradicts Part 1B point 4.
- **I back the Keeper's other option: CUT components.** Dependencies: 10 unit defs, 8 `makes` buildings, `G.comp`, `unitReqUnmet` (4462), `queueUnit` (5267), the HUD line, AAR. Heavy Foundry and Armor Plate Mill keep their real job (`garrAura`, 4053, 4055). Mammoth's gate is `bReq: 'heavyfoundry'`, not alloy. Nothing the President loves is lost.

**Ally decay (Missed chain 7).** Reject. `CLAUDE.md` says plainly: "each ally hire permanently shaving the influence cap is the intended late-game influence sink ... these are NOT bugs". The Keeper proposes to make the price decay. That undoes a stated design.

**Strategic resources "second job" (Missed chain 1).** The bugs are real and the fix is right. The four new jobs are all buffs: alloy x2, rearm time, +25% lift. None names the enemy's answer. They also lean on components, which I want cut. Keep the grant idea but make each one pay for itself in a visible way, and name the answer for each. I would start with the bug fix only (live recompute, free the node on death).

**Power Plant "Needs a workforce."** The Keeper says it describes nothing. Right. But the text is the only hint that MP is the build brake. Replace it with the real fact ("55 MP") rather than just cutting it.

---

## PART 4. Defend: what the President might love

- **Enrichment as a monster.** The President liked the steamroll. Any version that leaves late income at 36% of today (Option A) kills the thing the President called fine. The local +20% keeps the spectacle and moves the fun to protecting a reactor park.
- **The Mantle Tap and seabed economy.** The Keeper wants to bolt the Enrichment fuel onto Mantle Taps. That is a buff to buster-proof income with no answer (Burrowers fire only above a 30% buried share, 7759). Leave it. Let the deep economy stay the quiet, safe one.
- **The air discount.** The President called it "dirt cheap" in v1. But air is the player's fun, and the enemy has Flak Belt and Thornback. Do not touch it without a run that shows a problem now.

---

## PART 5. What the Keeper missed

1. **Rail Hub** (4036, INFRA). Not audited. It is the underground troop node. It belongs to `ground`, but the Keeper claims "every ECON, PROD and SPEC building" and lists INFRA (Garrison, Veterans' Hall). Note it.
2. **Demolition** (`demolishSelected`, near 10570). 40% refund and -10 stability. It is a real IC mechanic and a One-Button question (per-building attention, a stability tax on a free action). Not audited.
3. **`facsFor` ignores `done` and `captured`** (see Part 1, item 6).
4. **`stabilityReserve` is a shield, not a "reserve".** The Keeper describes it as a refill rate. The code makes it an absorber (8137). That changes what a tower is worth.
5. **The era multiplier on manpower.** The Keeper notes it and proposes a text fix. The ROADMAP (450) records the designer's standing rule: do not change manpower, "it's perfect where it is." Nobody has said that `x em` on manpower is wanted. A text fix makes an accident canon. Ask the President first.
6. **`CLAUDE.md` is stale** where it says Superhumans cost influence (`- 2 x superhumanCount`). The code at 8156-8157 says their cost is the stability cap only. Not the Keeper's file, but it feeds wrong audits.
7. **Report 13 is the best evidence in the file** (27 Enrichments, 1,917 IC/s, 367k bank) and the Keeper never cites it. It cuts both ways: it proves the glut, and it proves a close, winnable game.
8. **The Keeper never ranks its changes by who must decide.** Three of the five top items are the President's call (Enrichment, air curve, momentum). The paper should say so up front.

---

## PART 6. My top 5 disagreements with the Keeper

1. **Option A (Enrichment as an 8-plant feeder). Verdict: REJECT, use A-prime.** It is a 56 to 70% nerf, harsher than the President's own 20%, with a hidden cap, and the proof bar is not met. Do the deposit fix, +20% per copy, local, with escalating IC and MP cost, and add a small Grid Raid.
2. **Ammunition grade as a damage-based drain. Verdict: REWORK.** It is a 5% tax that does not touch a 367k bank, hides under the IC floor, and is a +25% buff with no enemy answer (Fear cannot see it). Use a bank-paid standing order with fallback to Standard, plus a Fear input, or hold it for the supply design.
3. **Components that bind, tied to Megaprojects. Verdict: CUT components instead.** Making projects wait on stock rebuilds the supply chain the President wants to avoid. Eight buildings and ten units depend on it, and none of it is loved.
4. **Influence momentum and the Comms refill. Verdict: both are buffs sold as fixes.** Momentum becomes about 3x influence for builders. Comms refill becomes about 9x faster at ten towers. Reject momentum (or take the 1.5 fallback), and send Comms to `systems`.
5. **Air price curve and the capital-hull upkeep ladder. Verdict: no proof, no change.** Both are nerfs on the President's toys with no run from this build. The enemy already has Flak Belt and Thornback. Show the real discount on the card and stop there.

Honourable mention, where I side **with** the Keeper: fix the dead-Extractor bugs, fix `busterScoreBase` keys, delete `G.res` and the Psionic influence claim, and fix the stale tips. Those are clean and cost the player nothing.
