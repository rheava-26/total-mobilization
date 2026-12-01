# Seat 4: AUTOMATION. The Adversary's paper

*Adversary of the automation seat. I re-read every cited line in `title.html` (14,804 lines). Most of the Keeper's line numbers are right. The Keeper's cleanest finds (the false text on the Nanofortress, Colossus, Sky Fortresses and Deep-Ore) stand. The Keeper's two biggest changes do not.*

---

## 1. FACT-CHECK

Marked **FALSE** where the claim is wrong, **WEAK** where the line is right but the conclusion is not, **OK** where I confirmed it.

| # | Keeper's claim | Verdict | What the code says |
|---|---|---|---|
| 1 | Autonomous Plant is "the one place the branch hands out units with no cost... found nowhere else in the game" (item 20, Top 5 #2) | **FALSE** | Free-unit taps are all over the game. Every `garrison` building spawns free units through `spawnGarrison` (4560, 5205). Cloning Facility, Data Center and Assembly Line all do it (4066, 4070, 4071). ROADMAP line 863 calls this out: "THREE overlapping 'a building makes free units' systems." The Plant is one of three, not the only one. |
| 2 | "ROADMAP 845: remove it/rework it?" | **FALSE (line)** | Line 845 is the v3.48 minimap changelog. The Autonomous Factories note is ROADMAP.md line 863. Its text is also not "charge it". The President wrote "clarify more what autonomous factories do? or remove it/rework it? perhaps do stuff with nanofabrication", with a question mark, and the roadmap marks it "genuinely undecided." |
| 3 | "A Deep-Ore plant makes 180 IC of android every 4.8 s, about 37 IC/s of free value" | **WEAK** | The arithmetic is right (8231: `spawnEvery * .3`, 16 x 0.3 = 4.8). But the spawn only fires if `combatWeight() + defWeight(android) <= armyCap()` (8231). Android HP 150 gives weight 1 (4426-4430). The tap shuts off at the army cap, so it is a bounded refill and not an infinite stream. The Keeper never says so. |
| 4 | Robotics mutiny immunity: filter `d.mech \|\| d.drone \|\| d.elec \|\| d.clone` "the same family flags as UNIT_FAM" | **FALSE (scope)** | `UNIT_FAM` (3988) flags Titan `['mech','bio']`, Cyborg `['mech','bio']`, Shapeshifter `['bio','mech']`, Clone `['bio','clone']`, Dreadnought and every orbital sat `['elec']`. That filter makes clone battalions, Living Titans, cyborgs and shapeshifters mutiny-proof. They are not machines. Two of those belong to the `bio` seat. |
| 5 | Robotics immunity's "enemy's answer already exists": the ECM Hijacker | **FALSE** | `updSwarmSupport` (10979-11011) only acts on `u.swarm` units. Androids and Colossi are not swarms. The hijacker is no answer to an immune android line. It only touches the drone swarm. `hijackMul = 2` (6987) is real, but it only ever hits swarms. |
| 6 | Drone regrowth cost is "silent" / "invisible" (item 25, Broken table) | **FALSE** | A green ↻ prints over regrowing swarms in the world (11630, 11678). The stat card prints `swarmTxt` with ` ↻` (12401). The IC amount is not shown, but the state is. Fix: show the per-body price. Do not call it invisible. |
| 7 | "Nanofortress strictly beats every ship the Sky Dock builds" | **FALSE** | The Airship is `weapon: 'rocket'`, `domain: 'air'`, not `capital` (3867). `limitAmmo` is true for exactly that case (4898), and default `ammo0` is 8. It carries 8 rockets at 1.1 s each, then must RTB at speed 22. The Dock ships are `capital` and "fire freely" (4898 comment). The Keeper listed the airship's upsides (HP, shield, no upkeep) and missed its handicap. It also does not match the Sky Railgun Ship: range 1700, ceil 0 (reaches orbit), dmg 320 against the Airship's range 760 (3867 vs 3872). Different roles. |
| 8 | "Make Airship `capital: true`... net: it pays 10 IC/s like its peers" | **WEAK, hides a buff** | `capital: true` also removes the 8-rocket magazine (4898), removes the hangar slot (4450), and adds the free CIWS block (9993). Plus 3%/s regen. That is a large buff sold as a cost. See section 4. |
| 9 | Plasma re-arm "enemy's answer: plasma bolts are stopped by shields and plasma-family armor in the weapon matrix (5792 KB_FAM)" | **WEAK** | 5792 does classify `plasball` as `'plasma'`. But `KB_FAM` is a damage-family label, not an armor rule. Shields stop every weapon family, so it is no plasma-specific answer. I found no enemy line that resists plasma specifically. The cited line proves a label exists and nothing more. |
| 10 | Colossus rotary gun: "rotary range 620 and reaches only `ceil .56`, so the Hive and Annihilator stay out of reach" | **WEAK** | The Colossus beam already has `ceil .67` (3866), a higher reach than the proposed rotary at `.56`. The rotary adds AA damage at the same band. It does not widen reach. The "stays out of reach" line proves nothing, because the Hive hold is `STRATO_Y() - 18` (7093) which is neither gun's problem. |
| 11 | Item 11: "the Dock ships" compared on HP per IC | **OK, incomplete** | Numbers are right (Railgun 820/2600/8; Nanoforge 1050/2400/12; Airship 700/3000/0). Missing: Nanoforge carries 8 + 4 aircraft (3873: `carrierN: 8, carrierNH: 4`). It is not just a bigger hull. |
| 12 | Cap on `d.mech ...` used in 8441 pool | **OK** | `G.units.filter(u => !u.d.builder)` at 8441 is right. |
| 13 | Nanotech `dang` is permanent (5340) | **OK** | `G.dangCap += r.sc`, confirmed. |
| 14 | `UPGRADES` has no `android` key | **OK** | Confirmed. The list near 3928 holds cdrone, inf, tank, heavytank and so on. |
| 15 | Mantle Forge -7 cap "13289" | **OK, wrong line** | The sum is right (`es * 14` at 8104: 0.5 x 14 = 7). Line 13289 is the tooltip, not the economy tick. |
| 16 | Mutiny pool, `mutiny` freeze, `EVENTS_LIVE = false` (1156) | **OK** | All confirmed. But see section 2 item 2 for why this is a dying code path. |
| 17 | Hijack kills 15% every 6 s, `Math.round(alive0*.15)`, clamp 1-6 | **OK** | 10990-10996. |
| 18 | Assembly Line cap refusal at 5257 | **OK** | Refuses the whole batch. The partial-fill fix is sound. |
| 19 | Droid Foundry: "-12% global manpower" is false | **OK** | `mpAll` only touches unit orders (5261, 12263). |
| 20 | Autonomous Plant `shock` without Biotech | **OK, and the Keeper missed the twin** | 8231 sets `key = deep ? 'android' : 'shock'` with no tech check. Deep-Ore only needs Space Age + Automation (4067). So a Plant also spawns **androids without Robotics**. The Keeper caught one half of the bug. |

---

## 2. TEST THE TENET

### Item 20, the Autonomous Plant charge (Keeper's Top 5 #2). **The proof is not there. I reject the 35% tax.**

The rule: nerf only when **blatantly** overpowered and the **evidence proves it**. The precedent is psionics: "you literally could not lose with them." What the Keeper offers:

1. One arithmetic line (180 IC / 4.8 s). That is a rate, not a result. No win-rate, no playthrough, no "the game is trivial with it".
2. The claim "found nowhere else." **FALSE** (row 1). Garrison buildings already hand out free units in the same way, and the roadmap lists them as one family.
3. A bounded tap. Spawns stop at `armyCap()` (8231). Androids weigh 1 (4426-4430). At 900 MP the cap is 6 x 48 = 288 weight (4416, 4433). One Plant needs ~23 minutes to fill that. Five Plants need ~4.6 minutes, and each one cost 260 IC, 40 MP and the Nanotech research with its permanent -5 stability cap (5340). That is a price already, and the Plant only keeps topping up the cap.
4. A buy-in the Keeper skipped: the Plant needs Nanotech (`dang`, permanent cap loss) AND Deep-Ore (360 IC + Space Age) before the android mode exists.
5. The "evidence" line: *"It is blatant: a free infinite unit source."* It is neither infinite nor unique.

Beyond that, the fix breaks the One-Button Law and the "no stacking caps" rule in a quiet way. "Skip the spawn if IC is short" means ten Plants quietly starve the player's own build queue. The player now has to watch IC against hidden Plant draws. It adds a per-building attention tax.

**My verdict: REJECT the charge.** Keep the free tap. Fix the two real bugs: gate `key` on research (shock only with Biotech, android only with Robotics, otherwise a plain default like infantry), and write the real cycle time in the `ds` (see item 18). If the President wants a cost, the clean cost is the Keeper's own cap: Plants already respect it. If it proves OP in play, the answer under tenet 1 is a scarier enemy answer to mass androids (the Earthbreaker, pelter and rod counters the Keeper already names), not a tax.

### Item 11, the Nanofortress as a Dock hull. **A buff dressed as a rebalance.**

Moving `airship` to `capital: true, facKey: 'skydock'` does all of this at once:
- Removes the 8-rocket magazine and the RTB (4898: `!d.capital`). Today it must fly home after 9 seconds of firing.
- Removes the hangar slot (4450).
- Adds the free CIWS block (9993: `d.capital || naval`).
- Adds `regen: true` at 3% max HP/s = **90 HP/s** on a 3,000 HP hull (9952).
- Charges 10 IC/s upkeep.

The Keeper names none of the first three as gains. The "enemy's answer" (Annihilator beam, bulwark platform, Fear `aa` weights 6986) are existing enemies that already exist and do nothing new against this unit. Under the "no power creep: a player buff names the enemy's answer" rule, this fails. The Keeper also flags the `allRegen` stack (Shapeshifters 4.5%/s + 3%) and then says "I do not rule on it." The seat's own paper makes a 3,000 HP, 700-shield, ammo-free, CIWS-guarded regenerating hull and walks away from the question.

I do agree the Dock is under-used and that the `ds` "Self-repairing" is false (3867 has no `regen`, 9952 reads `u.d.regen`). **Verdict: REWORK the text first (drop "Self-repairing"). Move to the Dock only if the President wants the ammo-free hull, and then it needs an enemy answer (a sky-hull hunter) and a higher upkeep (16+). Do not add `regen`.**

### Item 2, Robotics mutiny immunity. **Built on code that v4.18 deletes.**

The brief says v4.18 DESPERATION brings "Total War instead of capitulation." ROADMAP lines 529 and 533 confirm: "Total War replacing the crisis... no crisis or coup." The 8441-8444 mutiny pool is the code being replaced. Shipping a filter for it is work that dies in the next release. Under Total War, the equivalent is a "desertion 1 per 10 s at 0" rule, a different mechanism with its own filter.

The idea is good (ROADMAP 1194 says "machines immune... a robot army ignores morale" and 1196 "Automation → immune robots" is a designed pillar). But:
- The filter is too wide (row 4): it frees Titans, clones and shapeshifters.
- The named answer (hijacker) does not touch androids or Colossi (row 5).
- It is a buff with no cost to Robotics's current +15%/+12% (kept).

**Verdict: DEFER to v4.18 and write it into the Total War desertion rule there, with a filter of `d.mech && !d.bio` plus `d.drone`.** The cheap, safe parts to keep now are `society('machine')` and the Robotics text.

### Other tenet notes

- **Item 9, Plasma Android (+25% damage, +25% HP at 180 IC).** It fits the branch and fixes a real hole, but the Keeper's answer is the weak row 9. I back the upgrade. I want the answer written correctly: the enemy's reply is the Fear laser/robotic axes (6985-6987) and ground counters, not the weapon family label. Also state the plasma damage once, in the `ds`, in the house style.
- **Item 10, Colossus rotary.** Fine as a text-truth fix. Call it a restoration of promised text, not a power change. Keep the numbers small.
- **Item 14, partial-fill on cap.** Clean, no power added. I agree.
- **Missed chain 2, drone rearm at Data Center / Assembly Line.** This is a **buff** (removes the airbase trip) and the Keeper's line "Enemy's answer: none needed, it is a logistics change" breaks the rule. The answer exists and should be named: ECM jam fields and any strike on a surface-level pad. It also touches the HELD drone-pilot design. Flag it, do not ship it.
- **Item 19, Droid Foundry `mechBatch: 2`.** A real buff to android and Colossus orders with no enemy named except existing counters. Note also: `facsFor(dom)` (12163) counts every `prod: 'ground'` building, so the Foundry already adds to the factory-count discount (4466: 9% per extra factory). The Keeper's claim "it does what the Factory does" is nearly true and so the Foundry's niche is already "a Factory with 12% cheaper manpower and a guard." That is a reason to CUT it or MERGE it, not to stack a batch bonus on it. See section 3.

---

## 3. DEFEND AND PROSECUTE

### Defend (Keeper cuts or shrinks something the President may love)

- **Autonomous Plant.** I defend it. The idea of a building that quietly makes an army while you do other things is the One-Button fantasy at its purest. The Keeper's tax turns it from "set and forget" into "watch your IC." Keep the free spawn.
- **Nanofortress as a rare superweapon.** It reads as "a flying fortress you pick up once." Hanging it on the Dock makes it a fifth ship in a list. It is one of the few things in the branch with spectacle (3,000 HP, five turrets). Its 8-rocket limit is a design flaw to fix on its own terms (give it `ammo: 24` or a capital-style free-fire flag), not a reason to rewrite the unit.

### Prosecute (Keeper KEEPs that are stale, invisible or break the Law)

- **Item 17, Mantle Tap (KEEP).** The `ds` ("Gives 12 IC per second", 4009) is true only at depth 3, and `autoBury: 3` gets there. But the player never sees "9 IC" turn into "12". It buries itself and nothing tells them it worked. Keep it, add the number to the placement card.
- **Item 15, Data Center (UPGRADE with text only).** The Keeper treats the research-speed bonus as real. It stacks to +400% at ten (5297), but research is funded by influence draw-down, so a faster timer raises the draw rate, not the throughput. The bonus is **effectively invisible** at normal influence income. Prosecute: either make the Data Center do something the player sees (the Keeper's rearm pad, after the pilots design) or lower its price. Do not just add an EMP sentence.
- **Item 22, Nanite Foundry (KEEP).** The Keeper admits the heal is 7 HP/s flat, 0.3%/s on a 2,400 HP hull. For the big hulls the branch is built around, that aura is invisible. The `conspd .6` is the only real effect. KEEP is generous. UPGRADE to a percentage heal (for example 1% max HP/s) so it scales with the hulls the branch sells. This does not stack with the Airship's proposed regen, which is another reason to stay away from that regen.
- **Item 16, Mantle Forge (KEEP "show the number").** The stability cap loss is -7 per Forge with no limit (8104). Ten Forges is -70 cap. Achievement `mantle5` (1030) shows the game expects five. At that scale it is a stability-for-money trade the player may not feel until too late. KEEP is fine, but the card must show the running total, not only "-7 each."
- **Item 4, War Walkers rename.** The Keeper wants to rename "Super-Heavy Ground Units" (4140) to "War Walkers". The current name is more accurate (it unlocks a ground Arsenal of five hulls). The old name was dropped on purpose. Reverting it is churn. Keep the name and fix the text.
- **Item 19, Battle-Droid Foundry.** The Keeper's REWORK adds `mechBatch`. My prosecution: the better answer is **MERGE into the Factory**. Its prod list is already in the Factory's list (5279), its only unique effect is `mpAll .12`, and its guardian is one android. Fewer near-duplicate buildings is what the President asked for ("get rid of some of the old stuff"). Alternative if the President loves it: keep it and give it the Keeper's `mechBatch`, but then name the enemy answer.

---

## 4. WHAT THE KEEPER MISSED

1. **The Airship's ammo and hangar problem (new).** `weapon: 'rocket'` on a non-capital air unit gives it the 8-rocket magazine and an RTB trip (4898, 5161, 11628). This is likely the real reason nobody builds the Nanofortress. The Keeper blames the Dock instead. A one-line fix (`ammo: 24`, or a free-fire flag) may solve the unit with no Dock change.
2. **Android spawn without Robotics (new, twin of the shock bug).** 8231 swaps to `android` whenever Deep-Ore is up, with no Robotics check.
3. **Garrison drones and androids.** Assembly Line (`garrison cdrone n:2`), Data Center (`n:1`) and Foundry (`android n:1`) hand out free guardian units at placement (4560). The Keeper audited the buildings and never mentioned these as part of the "free units" picture. They undercut item 20.
4. **Plasma Turret (4062) is cited but never audited.** It sits beside the Nanite Turret and is the comparison target for item 21. No verdict.
5. **The Hornet is cap-weighted by body count, not per order.** Fine, but the Keeper never states the effective weight of a full 48-body swarm (5.6, 4432), which is the true "cap slot" text for the `ds`.
6. **Combat Drone `grp: 1` vs "3 bodies".** The Keeper's proposed `ds` says "swarm of 3" but the unit text and the order batch are `grp: 1` plus `droneBatch +3` per Assembly Line (5254). The first order's body count and the batch rule are not explained together.
7. **`society('machine')` has no caller, and neither does anything else for it.** The Keeper wants Robotics to call it. Check the cost: it also repaints the sky for the whole run. The President loved the sense of civilization change. Nobody asked the President whether Robotics, a mid-tier node, should flip the world's art. Mention it as a question, not a given.
8. **The Hornet's `kamikaze: false` (3928).** Dead data, agreed. But so is the `grp: 1` override, which the base already sets.

---

## 5. TOP 5 DISAGREEMENTS

1. **Charge the Autonomous Plant (Keeper's #2): REJECT.** The proof is one rate and a false "found nowhere else." Free garrison units exist in the same game, spawns stop at the weighted cap, and the tax adds hidden IC attention. Fix the two tech-gate bugs only.
2. **Move the Nanofortress to the Dock with `regen` (Keeper's #1): REJECT as written.** It silently removes the 8-rocket magazine, the hangar slot and adds CIWS and 90 HP/s regen. That is power creep with no named answer. The "strictly beats" claim is FALSE (it has the ammo handicap and the Railgun Ship outranges it). Fix the "Self-repairing" text; consider `ammo: 24`.
3. **Robotics mutiny immunity (Keeper's #3): DEFER.** v4.18 Total War removes the crisis code it patches, the filter wrongly frees Titans and clones, and the "hijacker answer" does not touch androids. Keep `society('machine')` and the text for now.
4. **Droid Foundry REWORK (Keeper's #5): MERGE instead.** `facsFor` already counts it as a factory (12163) and its list matches the Factory's (5279). Stacking a new batch bonus on a near-duplicate building adds buffs and keeps the clutter the President wants gone.
5. **Plasma Android and the Colossus rotary (Keeper's #4): ACCEPT, with corrected answers.** Both fix promised-but-missing behaviour and I back them. The Keeper's cited enemy answers (row 9, row 10) do not prove what they claim, so the final text must name the real counters (laser/robotic Fear axes 6985-6987, ground counters), and the Colossus rotary must be called a restoration, not new reach.
