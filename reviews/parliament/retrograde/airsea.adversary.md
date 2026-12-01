# Seat 9: `airsea` — the Adversary's paper

*I re-grepped every code claim in the Keeper's paper against `title.html` (14,804 lines, v4.16.0). Line numbers below are what I read today. Where the Keeper is right, I say so briefly and move on. Where the Keeper is wrong, I mark it FALSE with the real line.*

**Overall:** the Keeper's paper is careful about text defects and dead hooks, and most of those are real. But its top-ranked change rests on a wrong picture of how buildings are stored, its research branch repeats a mistake the code already corrected on purpose, and three of its "free" fixes are quiet buffs. The Keeper also proposes no CUTs at all, so there is nothing to defend; I spend my effort on facts, tenet tests, and gaps.

---

## 1. Fact-check

### 1a. The air discount math (the headline item)

- **`facsFor(dom)` is at L12163 and counts every building with `d.prod === dom`.** TRUE. Only the Airbase (L4012) and the Heli-Depot (L4013) carry `prod: 'air'`. The Underground Airwing (L4083) and the Aero Works (L4054) do **not**, so they never discount aircraft. The Keeper did not say this. The Airbase text ("More airbases mean cheaper aircraft") is true only for Airbases and Heli-Depots.
- **`unitCost` is at L4465-4466, not L4462.** FALSE line. L4462 is the component-check line. The discount is `Math.max(.22, 1 - .09 * Math.max(0, n - 1))` (L4466).
- **The math: ten air facilities cut a Falcon from 270 to about 59 IC.** TRUE. At n = 10, `1 - .09 * 9 = .19`, floored to `.22`. 270 x .22 = 59.4. With an Oil node owned, `srMult` (L4440) adds x .82, so the player really pays about 49 IC. The floor is reached at 10 facilities exactly (n = 9 gives .28).
- **"`facsFor` counts buildings under construction."** FALSE. Construction lives in `G.sites` (`G.sites.push` at L4540), a separate list. A building enters `G.buildings` only in `finishSite`, which sets `b.done = true` (L4557). `mkBuilding` (L4292) never sets `done: false`, and I found no write of `done = false` to a building anywhere in the file. So the `done !== false` filter the Keeper wants to add is a **no-op**. The only real gap is `captured` (set at L4345 while a city is occupied), which is a small edge case.
- **"Fixing it is a bug fix, not a nerf."** FALSE. With the `done` filter doing nothing and `captured` rare, the only change that would move the Falcon price is the Keeper's second half: "count Airbases and Heli-Depots separately." That is a design change to a documented, advertised mechanic (the Airbase card promises it). It is a **nerf**, and the tenet says a nerf needs proof that the thing is blatantly overpowered. The Keeper offers no run, no report, only the President's old complaint (CLAUDE.md: "dirt cheap once you had many airbases"). The ROADMAP (L716) already records that the only item called "blatantly OP" was the **capital** version, and that was fixed with `facsForUnit`.
- **What the Keeper missed in the same math.** The discount hits more than Falcons. The Nanofortress Airship (700 IC) falls to about 154 (126 with Oil). The Superhuman Cadre (70 IC) falls to about 15 (floor of 8 IC at L4470). The Combat Drone Squadron (230) falls to about 51. These are the units the Keeper wants to free from hangar slots in section C. The Keeper never put the two facts side by side.

### 1b. Other code claims

| Keeper claim | Result |
|---|---|
| `isMechanical` at L5204 is "dead code" | **FALSE.** The function is at **L5173**. L5204 is `combatWeight`. It is not dead: L5271 still calls it for `bm.mechFast` (recruit speed), and the comment at L4421 says it is "UNCHANGED and still used for cost-economy discounts / targeting / crewed". Only its *cap* use is gone. |
| Hydrophone cap bites "after 7 arrays" (`LEAD_MAX 40`) | **FALSE.** `dfLead` (L7005) is `min(40, DF.LEAD + 6n)` and `DF.LEAD = 10` (L7003). The cap is reached at **5** arrays (10 + 30). The 6th does nothing. The Keeper's soft-cap formula is built on n = 7 and is wrong from the start. |
| A longer warning than 40 s would help | **FALSE in effect.** The forecast fires when `G.waveT <= dfLead()` (L8339), and after every wave `G.waveT` is reset to `22 + random * 10` (also L8339), so 22 to 32 s. Any lead of 32 s or more already shows every forecast the moment the previous wave lands. Four arrays (10 + 24 = 34) already saturate it. The Keeper's "up to ~60 s" does nothing at all. The "up to 40 seconds" in the card text is itself slightly untrue (the usable ceiling is 32). |
| The Hydrophone has "no readout" | **Half FALSE.** `dfForecast` (L7006) already toasts "N hydrophone arrays add X seconds of warning." What is missing is a standing readout, not any readout. |
| Warden is "the most fragile unit in the game (38 HP)" | **FALSE.** Kamikaze Drones are 22 HP (L3864) and Combat Drones 30 HP (L3863). |
| Warden fix: add `climb: 1.8` at "L10150, `u.vy += (dy - u.y) * 2.8 * dt`" | **Wrong line, wrong premise.** The line is **L10156**. More importantly the changelog (v3.38.1, L603) records a President-era decision: "AIRCRAFT FIRE UP, DON'T FLY UP — aircraft physically cruise no higher than the mesosphere." The same line clamps `u.y` to `airTopY()` (L10158). A faster climb only changes how quickly a jet reaches a ceiling every jet shares. It cannot make the Warden "first to the high bomber." The right fix is to delete the claim from the card text. (The ages paper already found the same kind of false ceiling claim on the Fusion card.) |
| Underground Airwing is "half price per slot" | **FALSE.** 115 IC / 3 slots = 38 IC per slot. Airbase is 180 / 6 = 30 per slot. The Airwing is cheaper in total (64%) but dearer per slot. Its card says "about half a surface airbase", which is also off. |
| OTEC is the "best IC per building for its price" | **FALSE.** OTEC returns 9 / 170 = .053 IC/s per IC (and costs 60 MP). Power Plant returns 7 / 120 = .058 (55 MP). Current Turbine is 3 / 55 = .055. OTEC wins only per building slot and on survivability (x.4 damage). It is not the best deal. |
| Chinook "ferries a Mammoth by accident of HP" | **Weak.** The constant comment (L5464) says the test is on the **base** def HP and exists to exclude the 900 and 1,300 HP superweapons. The cited "plasma Goliath 300 HP, L3935" does not match: L3935 is the Fusion amphibious entry. The Mammoth is ordinary armor. Capital hulls are already excluded at L10045. A `noFerry` flag adds a field and fixes nothing. |
| Ghost flags: "six" at L4210 | **Off by one.** The line sets seven true: `mobilize, metals, rocketry, navalpwr, avionics, orbital, kinetics` (plus `info`). The Keeper dropped `mobilize`. The ages paper counts seven. |
| `avionics` flag leaves Avionics Works "with no tree" | **Moot.** The Avionics Works (L4056) has no `req`, and nothing reads `unlocked.avionics`. It is the one flag that is safe to delete outright. |
| Sub fix: the depth gate "only checks `sd.domain === 'naval'` (L5006)" | **TRUE.** But the conclusion is thin. Every naval hull already passes that gate, so a 200 IC Destroyer already hits Hunters. A Hunter has 150 x t HP and armor 8 (L7121). The sub is not needed as "the Hunter answer." Also: **no torpedo weapon exists** (grep `torpedo` finds nothing). The Keeper's `weapon2: 'torpedo'` is a new projectile, art and sound, not a number change. |
| Carrier "free wing of 2 fighters" with capH = 1 (L9954) | **TRUE.** But see 3b: "2 fighters" is two Falcon *flights*. |

### 1c. Claims I confirmed (no action)

`facsForUnit` fix for capitals (L12165). `airUsed` excludes drones and capitals, counts Airship and Superhuman (L4450). Hangar queue check (L5259). Dead `airspd`, `navalrng` (L4217, L4877, L9965, L10342, L10363, L12337-12338), `costAir`, `costNaval` (L4393, L4468, L12349-12350). `ugairwing` key matches nothing (L9492; real key is `airwing`, L4083). "(req Naval Power)" and "(req Kinetic Weapons)" tails (L3820, L3824, L3825, L3803) over pre-unlocked flags. Grand Arsenal text "No army cap" (L4021) versus `deriveWeight` capital weight 4-6 (L4423-4424). Naval clamp to own water body (L10222-10231). Trench Lander and Hunter numbers (L7120-7121, L7704).

---

## 2. Defend

The Keeper cuts nothing in this domain, so there is nothing to defend from the axe. I defend three things the Keeper handles carelessly:

1. **The hangar cap (Keeper: KEEP, but then removes it for two units).** It is the one brake on mass Superhuman Cadres (220 HP, 460 speed, shielded flyers at 70 IC, about 15 IC after the discount). Their influence upkeep (2 IC/s influence and -1 stability cap each) is the only other brake. Keep the slot.
2. **The 22-32 s wave gap.** It is why a long hydrophone lead is useless. Leave the hydrophone alone and spend the effort elsewhere.
3. **The cheap-air spectacle itself.** The President said air was "dirt cheap", but also loves scale and watching a huge army win. Do not touch the discount without a run that shows it breaks play. See 3a.

## 3. Prosecute and test the tenet

### 3a. Top-1 versus Top-2 contradict each other

The Keeper's top 1 wants to *raise* air prices. Its top 2 adds a node with `costAir -10%` and `costNaval -10%`. `unitCost` (L4468) subtracts `costAir` inside `cm` after the discount, so the research stacks on top of the floor: a Falcon at 10 facilities goes from 59 to about 53 (43 with Oil). The paper fixes a cheapness complaint and then deepens it.

### 3b. Power creep with no new enemy answer

- **Carrier "Sentinel" wing 2 -> 4, cost 380 -> 480 (UPGRADE).** Each deck launch is a full Falcon flight (one crewed jet plus two wingmen, per the Keeper's own Falcon entry). Four flights is 12 free jets. The Keeper itself calls deck craft "a lot of free force": `garr = true` (L4909-4912) means no IC, no MP, no slot, no weight, free refill, and `CARRIER_RELAUNCH` (L5408) replaces one every 3.5 s. A Super Carrier (1,700 IC) has 8 flights. This change gives a 480 IC hull half a Super Carrier's wing, and with ten shipyards the ship costs about 106 IC (naval uses `facsFor('naval')`, shipyards only). The "answers" the Keeper names (Cataphract L7684, Thornback L7747) are existing Fear investments that fire on any large force, not on carrier count. Verdict: buff with no real enemy answer. Reject, or pair it with a named enemy that hunts carriers.
- **Falcon "Plasma-era variant" with Microrocket pods and +25% HP (Missed chain 2).** The Falcon is the unit the President called overpowered. The change adds a splitting weapon, which is a damage multiplier, plus 25% HP. It also breaks the standing rule at L3969 ("missile-armed units keep their missiles"). No enemy answer is named. Reject. If a fighter era step is wanted, make it cosmetic (new paint, new art) or give it a cost, not power.
- **Airship and Superhuman `noHangar` ("no power change").** FALSE claim. Slots are the brake. Removing the slot from a 3,000 HP flyer (L3867) and from the cheapest strong air unit in the game is a buff. The honest fix is text: say "uses 1 air command" on both cards. Do that, and leave the slot.
- **Sonar Net (+25% sub range).** Small, but another buff with no named answer.
- **Sub torpedo (90 dmg, 320 range, rate 3.0).** Roughly 30 dps against 4.3 dps today for the same 560 IC. The Keeper says the price does not change; that is exactly why it is a buff. And the problem it solves (killing Hunters) is already solved by any ship.

### 3c. A nerf in disguise

"Count Airbases and Heli-Depots separately" (top 1) is a nerf of the discount for any player who mixes both, labelled as a bug fix. See 1a.

### 3d. The research branch repeats a cut the code already made

The "Skyward and Abyssal" branch is four stat sticks: +25% air speed, +30% naval range, -10% air cost, -10% naval cost. The code's own comment at L4131 records that `massdrivers` (+35% damage) and `voidengine` were removed as "invisible stat-stick leaves that never touched the world." The President's own complaint is that research combos only ever unlocked a unit. A flat +25% speed that jets already hide behind the Rally and Spool timers is invisible. If the branch is wanted, each node must **do a thing the player sees**: a unit, a building, a new rule. Also note the `ages` paper (L139) wants Fusion or Space Age to take `airspd` and `navalrng`. Two seats cannot both own the same hooks. The Clerk should give them to one.

### 3e. Hangar fix and the Canal re-proposal

- **Canal (Missed chain 5, Naval AI REWORK).** An earlier parliament paper (`reviews/parliament/r1/naval.md`, lines 74-84) already proposed a Canal Lock with merged `waterBounds` and a research node. The Keeper re-proposes the canal but its actual change for the Naval AI is only a text warning on the Shipyard card. A warning does not fix a stranded fleet. Either adopt the r1 design or leave the AI KEEP and fix only the text.
- **Per-thing attention.** A canal the player must dig is a per-map manual job. Under the One-Button Law the shipyard should pick or report water on its own (for example, a Shipyard refuses to build in a pond under N px, with the reason in the card). Say that, not "a later Canal".

### 3f. Prosecute the KEEPs

- **Massed Air Rally (KEEP, "makes a wing look like a wing").** It makes idle jets wait for five (`AIR_RALLY_COUNT`, L5450), unless a boss or a 16-strong wave forces them. A player with four jets sees them hang back at a staging point. The Keeper praises it without testing a small force. Prosecute: needs a visible "staging" label, or a timer that releases a small group.
- **Evasion (KEEP).** A jet "with no reachable target that took a hit runs for base and dives." The player cannot see why jets leave a fight. Same visibility gap.
- **Command Heli aura (KEEP).** Fine, but the Keeper calls its zero steering a One-Button win and never checks that the player can see the +20% fire rate. The `auraU` filter (L8110) hides it while docked, so the aura vanishes with no message.
- **Oil (KEEP, "a clean effect").** The effect is x.82 on every air and naval price after the discount. It is also a flat discount, which is the pattern the President flagged ("make strategic resources grant bonuses rather than requirements"). It is fine as a bonus, but it makes the air-cost problem in 1a larger, and the paper never connects them.

---

## 4. What the Keeper missed

1. **The discount hits the exact units the Keeper wants to unshackle** (Airship, Superhuman, drones). See 1a.
2. **The Aero Works and Underground Airwing grant slots but no discount.** Players who "build airbases for cheap jets" will notice. The Airbase text says "More airbases mean cheaper aircraft" and the Airwing text says "costs about half a surface airbase". Neither says it does not count.
3. **Heli-Depots discount jets.** A rotor building cheapening fixed-wing is surprising. The Keeper noticed the line but never called it out as the interesting case.
4. **The naval discount.** `facsFor('naval')` counts only Shipyards. Ten Shipyards cut a Carrier to 22% of its price too. The Keeper audited the air side and left the sea untouched.
5. **Fusion card says "Aircraft gain a higher ceiling"** (L4127). FALSE (the ages paper proved `airTopY()` is fixed). That is an air-domain false claim the Keeper should have listed in "Broken or invisible", and it removes a reason for the Warden climb fix.
6. **`mobilize` flag** (seventh ghost; see 1b).
7. **Deleting the ghost flags without removing the `req:` fields would lock units forever.** The Keeper's top 3 says "remove them from L4210". `reqMissing = d.req && !G.unlocked[d.req]` (L12228) would then hide **17 units** (Goliath, MLRS, SAM, Railgun, Cruiser, Battleship, Battlecruiser, the space units) and the Mass-Driver Railway. The order matters: strip every `req:` first, or the flags stay. This is cross-seat with `ages` and must go in the Clerk's checklist.
8. **Wingmen and carrier escorts.** The Falcon is three bodies per slot and per carrier launch (L4591). Nobody states this on any card. The Carrier says "2 fighters" and means 6 bodies.
9. **Hunter targeting order.** `sbHunterTick` (L7721-7735) bites **seabed buildings first** and ships only when none stand. The Keeper's torpedo logic ("sub as the Hunter answer") assumes Hunters chase ships. A fleet far from the seabed plants is never bitten. The real defender of the seabed is anything that can reach a Hunter near the plants, which a Destroyer parked there already does.
10. **Rotor Command baseline.** Seven cities give 21 free rotor slots at the start (`CITY_ROTOR`, L4455). Nothing tells the player when a city is lost that the rotor pool shrinks. Visibility gap.

---

## 5. Where I land on each of the Keeper's top 5

1. **Keeper: "Fix the air cost discount."** *Disagree.* The bug half is a no-op (construction is in `G.sites`); the design half is an unproven nerf. **Verdict: REJECT as stated.** If the President still wants air less cheap, do it on purpose: show the numbers, pick a new floor (for example .40), and name the enemy answer. Do not call it a bug fix. In any case, fix the text so the card says which buildings count.
2. **Keeper: "Give air and sea their own research; wire the dead multipliers."** *Disagree on the design, agree on the aim.* The dead hooks should go, or be wired to something visible. **Verdict: REWORK.** Delete `airspd`, `navalrng`, `costAir`, `costNaval` from the labels and readers unless a node gives them a visible job. A real air or sea branch must unlock a thing (a new unit, a building, a rule), not a percentage. And one seat, not two, owns the hooks (see `ages`).
3. **Keeper: "Delete the ghost unlock flags and their text."** *Agree, with an order of operations.* **Verdict: KEEP, but sequence it.** Strip the `req:` tags and "(req Naval Power)" text from the 17 units and the one building first; delete the seven flags last. The `avionics` flag is safe today; the others are not.
4. **Keeper: "Make the sub and the seabed one system" (torpedo, hydrophone readout, soft cap).** *Disagree.* The soft cap does nothing (waves come every 22-32 s, cap saturates at 4 arrays). The torpedo is a free buff and a new weapon, with the problem already solved by every ship. **Verdict: REJECT the torpedo and the soft cap.** Fix the hydrophone card to say "up to 32 seconds" (or "until it covers the gap between waves"), and consider a standing readout. If the sub needs a real job, give it one that is not damage: for example the Hydrophone-linked "sonar" that reveals Hunters on the map, which is information, not power.
5. **Keeper: "Tell the truth about hangars, decks and harbours."** *Mostly agree.* **Verdict: KEEP the text fixes, REJECT the buffs hidden inside.** Agree: state the Airship and Superhuman hangar use in text, list the Carrier's helicopter, correct "No army cap" (L4021) and "carries standing upkeep" (L4015), add the harbour size. Reject: `noHangar`, and the Carrier wing 2 -> 4 at 480 IC. If the President wants the Carrier closer to the "mobile airbase" fantasy, price that with an enemy that goes after carriers.

---

## 6. Short list for the Clerk

- **Reject:** top-1 "bug fix" framing; the Hydrophone soft cap; the Sub torpedo; `noHangar`; Carrier 2 -> 4; Falcon-P; Warden `climb`; `noFerry`.
- **Keep (fix text only):** Airship and Superhuman hangar text; Carrier heli text; Sky Dock and Grand Arsenal text; Shipyard water reach; Underground Airwing "half price" text; OTEC "best deal" claim (if anyone wrote one); Warden "quickest climber" (delete); Fusion "higher ceiling" (delete); hydrophone "up to 40 s" (change to 32).
- **Reconsider with the President:** whether the cheap-air discount is wanted or not. If wanted: leave it, and document it. If not: pick a number, state the enemy answer.
- **Cross-seat:** `ages` owns `airspd` and `navalrng`; the r1 naval paper already owns the canal; `bio` owns the Cadre's slot.
