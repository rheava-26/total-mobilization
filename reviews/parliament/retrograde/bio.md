# Seat 5: BIO. The Keeper's paper

*Domain: Biotechnology, Transhumanism, Cloning Vats, Superhumans, Living Titans; the units Shock Troopers, Cybernetic Legion, Clone Battalion, Superhuman Cadre, Titan; the buildings Gene Facility and Cloning Facility; the Verdant society; the stability and cap hooks these nodes use. All line numbers are `title.html` on this branch (14,804 lines).*

## Opening

The Keeper of Bio speaks. This branch is the "people" half of the tree: cheap bodies, a bigger manpower pool, and two demigod payoffs at the end (flying cadres and the Titan). It is the branch that most plainly says YES to mass, and it is in uneven shape. The economy half works (Biotech and Cloning really do grow manpower and the cap). The payoff half is thin: Transhumanism is still only a unit unlock, Verdant is only a sky colour, the Clone has no reason to exist next to Shock Troopers, and several descriptions are wrong in the player's face. Nothing here is blatantly overpowered, so I propose no nerf. I propose buffs only where I can name the enemy's answer.

Facts the whole paper rests on:
- Costs are multiplied by 1.6 on load (`4167`). Real influence costs: Biotech 96, Transhumanism 288, Cloning 240, Titans 512, Superhumans 512.
- The army cap is a weight budget. `armyCap()` returns `round((12 + floor(MP/25) + mult.capb + bmod.capb + housing) * 6)` (`4433`, `ARMY_WEIGHT_MULT = 6` at `4416`). Every unit eats `defWeight(d)` (`4423-4431`): 1 for under 180 HP, 1.5 for 180-299, 2 for 300+, 0.35 for drones, or an explicit `wt`.
- Damage "rate" in unit defs is seconds between shots (`cd` set from `d.rate`, line `5748`), so damage per second is `dmg / rate`.
- Friendly spawn HP is `0.66 x def HP` (`4896`), then times `(1 + bioQual)` for bio-family units.

---

## The audit

### Research nodes

**Biotechnology** (`4143`): +30% manpower income, +0.2 `mult.stab`, unlocks Shock Troopers and the Gene Facility; cost 96.
- **Verdict: KEEP.**
- **Why:** it is the cheap root of the branch and it pays at once. `mult.stab` of 0.2 becomes +6 to the stability cap (`8128`: `max(0, mult.stab) * 30`), which is a real, silent benefit.
- **Change (text only):** the `eff` string says "+stability". Write "+6% max stability" so the number is visible, in the house style.

**Transhumanism** (`4144`): `mult.armor += .2` and `mult.dmg += .2`, unlocks the Cybernetic Legion; needs Biotech and Robotics; cost 288.
- **Verdict: REWORK.**
- **Why:** this is the exact failure the President named: a combo that only unlocks a unit. Worse, the unit is not the point. The node quietly gives +20% damage and +20% armor to the entire army (`5748` for damage, `5843` for armor), the biggest flat global buff in the tree for 288 influence, and the player is told "Unlocks the Cybernetic Legion". The only world-facing hook is one choice in one event, "Free data-link bionics" (`1148`, costs 260 IC, -3 stability, -0.4 influence income).
- **Concrete change:** keep the +20/+20 (no nerf), and make completing the node open ONE standing choice (one choice, no per-unit attention, in line with the One-Button Law). Three options, picked once:
  1. **Volunteer Program.** Cybernetic Legion costs -25% IC and manpower. Society stays as it is. No penalty.
  2. **Mandatory Augmentation.** Every new Shock Trooper, Infantry squad and Clone is fielded with +40% HP (the same hook Gene Facility uses at `4896`) and the society becomes `machine` (`society('machine')`, `4171`). Cost: -10 to the stability cap, like the dystopia cap hit (`EVT1.dystopiaCapLoss = 15` at `1132`).
  3. **Decline.** Nothing changes. Keeps the +20/+20.
- **Enemy answer:** Mandatory Augmentation makes the army hardier, not deadlier at range, and its cost lands on stability and on influence income, which the autofleet's Fear and capitulation systems already pressure. The enemy's explosive and area weapons (bombpods, pelters, the Hive's bombs) ignore the extra HP on fragile bodies.

**Cloning Vats** (`4145`): +60% manpower, +10 `capb`, unlocks Clone Battalions and the Cloning Facility; `dang: true`, `sc: 8`; cost 240.
- **Verdict: UPGRADE (text and the clone unit; the node itself stays).**
- **Why:** the node is strong (+60% MP, and +10 `capb` is really +60 on the displayed cap because of the x6, see Broken or invisible). It carries a real price: a permanent -8 to the stability cap (`5340`) plus a recoverable unrest of 8 (`5326`). That is fair and the research popup says so (`13384`). The problem is what it unlocks: the Clone Battalion is a worse unit than the Shock Trooper you already own (see Clone below).
- **Change:** fix the clone (below) and rewrite `eff` to the real numbers: "+60% manpower income. +60 army cap. Permanently lowers max stability by 8%."

**Superhumans** (`4146`): needs Biotech and Miniaturized Shielding, `dang`, `sc: 8`, `mult.stab += .15`, calls `society('verdant')`; unlocks the Superhuman Cadre; cost 512.
- **Verdict: REWORK.**
- **Why:** the whole prerequisite chain costs about 2,360 influence (Biotech 96, Point Defense 176, Directed Energy 88, Deflector Shields 384, Fusion 176, Space Age 448, Miniaturized Shielding 480, Superhumans 512). For that the player gets one unit and a sky tint. `society('verdant')` (`4174`) changes the sky gradient and a screen tint and nothing else; no code anywhere reads `G.society === 'verdant'` (the only readers are the dystopia achievement `1032`, the event gate `1123`, and the after-action report `12968`). The `eff` line promises "Society -> Verdant" as if it were a feature.
- **Concrete change, "Verdant" gets a body:** while the society is Verdant, each Housing Block gives +1 manpower/s extra (a Housing Block is `+3 MP/s`, `3997`) and bio-family units regenerate 1.5% of max HP per second out of the fight (the `d.regen` hook at `9952` already heals 3%/s; give bio units a half rate). The stability cap gain `mult.stab += .15` (+4.5) stays.
- **Enemy answer:** Housing Blocks are already the autofleet's declared bunker-buster target (the arrival event, `1140` onward), so the bonus is only as safe as the blocks; regen is useless against burst damage, shield-breaking explosives, and orbital strikes.

**Living Titans** (`4147`): needs Cloning only, `mult.mp += .4`, `capb += 8`, unlocks the Titan; cost 512.
- **Verdict: KEEP.**
- **Why:** the node pays for itself. +8 `capb` is +48 weight, enough for eight Titans' weight of 6 each (`wt: 6`, `3907`). It is not dangerous research, so it adds no stability cost, which is generous but fine for a three-tier payoff.
- **Change (text only):** the `eff` says "+8 army cap"; the real gain is +48 on the displayed cap. Fix the number.

### Units

**Shock Troopers** (`3900`): 60 IC, 9 MP, HP 70, armor 4, tracer 20 dmg every 0.92s (about 22 dps), speed 20, a squad of 6 per order; needs Biotech; family `bio` (`3991`).
- **Verdict: KEEP.**
- **Why:** the best value in the early game. Infantry costs 100 IC and 28 MP for 46 HP and 11 dmg every 0.99s (`3796`); the Shock Trooper is cheaper, tougher and about twice the damage per body. That is exactly what a tech pick should feel like. It is the gate for Gene Facility garrisons (`4068`), the ally upgrade rung `inf -> shock` (`9169`), and the Combat Drop era-1 set (`9007`).
- **Note:** `UPGRADES` (`3927-3966`) has no entry for Shock. It never re-arms with Plasma while Infantry does, but Plasma Infantry (`3930`) is 20 dmg / 0.92s, the same dps, so the gap is small. Leave it.

**Cybernetic Legion** (`3903`): 200 IC, 8 MP, HP 230, armor 16, tracer 66 every 3.3s (20 dps), a squad of 2 per order; needs Transhumanism; family `mech` + `bio`; weight 1.5.
- **Verdict: KEEP.**
- **Why:** it beats Combat Androids (180 IC, HP 150, armor 12, 15 dps, `3865`) by about 50% HP and 33% damage for 11% more IC. A clear, honest step up. It is also buildable at the Battle-Droid Foundry (`4074`, `prodList`) and a normal Factory, which is fine.
- **Change (text):** the `ds` says only "Elite ground infantry." Give the numbers (see Text pass).

**Clone Battalion** (`3904`): 28 IC, 2 MP, HP 34 (22 after the x0.66), armor 2, tracer 9 every 1.1s (8 dps), 10 per order; needs Cloning; family `bio` + `clone`; weight 1 per body.
- **Verdict: REWORK.**
- **Why:** against a Shock Trooper the clone loses on every axis except manpower. Per IC it gives about 0.29 dps against Shock's 0.36. Per army-cap weight it gives 8 dps against Shock's 22, and each clone is its own `G.units` entry. The one thing the clone is "for", mass, is exactly what the weight cap punishes: ten clones eat 10 weight, a drone body eats 0.35 (`4426`). The fantasy line "Endless expendable clones" is not true in play. With a Cloning Facility (-50% IC, `4066`) a clone reaches about 0.58 dps per IC, which is why the unit only works late.
- **Concrete change:** set an explicit `wt: .35` on `clone`, so a ten-clone order weighs 3.5 instead of 10, the same as the drone family. Per weight a clone is then about 23 dps, level with Shock Troopers, and far cheaper in IC and MP, so mass is the clone's job. Light bodies already battle-group for performance (`bgEligible` includes `d.clone`, `4832`).
- **Enemy answer:** a clone body has 22 HP and armor 2, so any hit takes it in one blow (`_hurtCore`, armor under 4 takes 2.7x, `5845`). Area damage from bombpods, pelters, earthbreakers, the Hive's bombs and orbital bombardment is the answer, and the enemy has plenty of it. This is not a nerf-proof buff; it is a swarm unit that counters well.

**Superhuman Cadre** (`3905`): 70 IC, 4 MP, HP 220, armor 8, shield 110, beam 40 every 1.0s (40 dps), range 600, speed 460, 2 per order; domain air; needs Superhumans.
- **Verdict: REWORK (the cost shape and the honesty of the text; the unit itself stays).**
- **Why:** this is the cheapest, toughest, most self-sufficient aircraft in the game. A Falcon is 270 IC for 55 HP and about 16 dps of rocket (`3827`); a cadre is 70 IC for 145 HP plus a 110-point shield that recharges 8 per second (`9951`), twice the dps, with no fuel, no ammo and no return to base (`4899` explicitly excludes it). Its brakes are real but small:
  1. Each cadre takes one hangar slot, because `airUsed()` counts every non-drone, non-rotor, non-capital air unit (`4450`); an Airbase gives 6 (`4448`). The `ds` never says so.
  2. Each cadre lowers the stability cap by 3 (`8128`, `- 3 * G.superN`). But the cap is clamped to at least 20, so once about 15 to 20 cadres are out the cost vanishes. Cadre number 21 and cadre number 200 cost the same: nothing. That breaks the One-Button principle that costs scale with volume.
- **Proposal:** add `upkeep: 0.5` IC per second per cadre. The unit-upkeep path already exists (`8110`, `u.d.upkeep`). Forty cadres cost 20 IC/s, which scales forever. Keep the -3% cap shave (it is the designer's intended sink). Upkeep drains income, never the bank, as the rules require.
- **Enemy answer:** the shield is overloaded by the `explosive` damage family (`5838`), which covers the enemy's interceptor and frigate rockets, bomber and Hive bombs. Everything else (rail, tracer, plasma, beam) only drains it. Note the shield also swallows a hit of any size whole, with no overflow into HP (`5839` returns right after the subtraction), so a single huge rail shot is wasted on it.
- **Change (text):** see Text pass; the `ds` says "reflecting" and nothing reflects (see Broken or invisible).

**Titan** (`3907`): 760 IC, 30 MP (51 after the x1.7), HP 1,300, armor 26, plasma lob 210 every 3.6s (58 dps, splash), range 720, speed 12, weight 6; needs Living Titans; family `mech` + `bio`.
- **Verdict: UPGRADE.**
- **Why:** it is the right size of fantasy: a living colossus. Next to the Colossus Walker (900 HP, 90 dmg per 3.0s, 620 IC, `3866`) it has more HP and nearly double the damage for a moderate price rise. But it is only a bigger gun. The "living" part does nothing: it has no regeneration, no link to the Gene Facility beyond the shared bio tag, and its description gives no numbers (`3907`).
- **Concrete change:** give the Titan `regen: true` (3% max HP per second, the existing `d.regen` hook at `9952`, 39 HP/s). It makes Gene Facility stacking (`bioQual`, applied to Titan HP at `4896`) feel like a real doctrine, since a Titan is tagged bio.
- **Enemy answer:** regeneration ticks only help between fights. The enemy kills a Titan with concentrated burst: the Land Leviathan (1,700 HP, `plasarc`), the Bulwark's nukes, earthbreakers, orbital rods, and anything that can pin it at 12 speed. At 760 IC and weight 6 a Titan is still the enemy's most tempting target.

### Buildings

**Gene Facility** (`4068`): 200 IC, 90 MP, HP 220; `bioQual +0.35`, `costBio +0.15`; garrison of 1 Shock Trooper; needs Biotech.
- **Verdict: KEEP.**
- **Why:** it does what its text says. Each facility gives bio units +35% HP at spawn (`4896`) and -15% IC (`4469`). Stacking is intended ("only limited by your money"). Bio-family units are Shock, Clone, Cadre, Psi-Trooper, Cyborg, Shapeshifter and Titan (`3991`), so it also helps the Psionics seat.
- **Note (see Broken or invisible):** the bonus is applied only when a unit spawns. Units built before the facility finishes never get it, and the player cannot see the effect anywhere.

**Cloning Facility** (`4066`): 220 IC, 80 MP, HP 200; +2 MP/s, `costClone .5`, `mpAll .1`, `cloneFast 1`, `capb 8`; garrison of 2 clones; needs Cloning.
- **Verdict: KEEP.**
- **Why:** its numbers are honest. +8 `capb` is +48 weight, about double a Housing Block's +24 for 220 IC against 100 IC, so it is no cap exploit. Its -10% manpower per unit (`5261`) stacks until the 10% floor, which is intended stacking. The one limp part is `cloneFast`: `d.clone && bm.cloneFast` halves build time once (`5269`), and a second facility adds nothing because the flag is a boolean test.
- **Change (small):** make clone build time `bt *= max(.3, 1 - .5 * bm.cloneFast)`, so each facility speeds clones further to a floor of 30% (the same shape as `droneFast` at `5270`). More facilities should mean more volume.

### Systems that belong to this seat

**Superhuman stability shave** (`8127-8128`): `G.superN` counts cadres; the cap loses 3 each; the cap never goes below 20.
- **Verdict: REWORK.** See the Cadre entry: add the IC upkeep so the cost scales past the floor, and show the running total in the HUD (see Broken or invisible).

**Dangerous research cap shave** (`5340`, `dangCap`): Cloning and Superhumans each lower the cap by 8, permanently; the unrest part (`5326`) decays.
- **Verdict: KEEP.**
- **Why:** this is the Faustian price of the branch and it is shown clearly in the research popup (`13384`). It does not conflict with "upkeep from income": it is a one-off price, and it can be recovered with Comms, Propaganda and Radar.

**Verdant society** (`4174`): sky gradient and a tint, set by `society('verdant')`.
- **Verdict: REWORK.** See Superhumans: give it the Housing and regen bonuses, or the claim in the node text must go.

**Bio family tag** (`UNIT_FAM`, `3991`; `costBio`/`bioQual`): the tag means a cost discount and an HP bonus from one building.
- **Verdict: KEEP.** It is a clean, specialist mechanic. The only gap is that no screen lists which units are bio (see Missed chains).

**Transhuman event choice** (`1148`).
- **Verdict: MERGE** into the standing choice proposed under Transhumanism. A one-time pop-up buried in the arrival event should become the permanent doctrine choice.

**Achievements `lore_super` and `starwars`** (`1026`, `1034`).
- **Verdict: KEEP both.** `lore_super` counts queued cadres and Shapeshifters (`12179`, counted at queue time, not when built), which is fine for a joke medal. Note that 40 cadres sits well below the point where the 3% shave stops mattering, which supports the upkeep change.

---

## Dead weight

- **`isMechanical()`** (`5173`) says in its own comment it is "NO LONGER CALLED for cap purposes", yet it still decides `mechFast` build speed for clones (`5271`) and carries `d.clone` in its test. The clone line is the only reason `d.clone` appears there. Delete the clone clause or the whole helper when the Automation seat decides.
- **Tip text** at `12645`: "Mechanical units (drones, walkers, titans) do not count against your army cap. When manpower is tight, go robotic." This has been false since the weighted cap (`4417`); Titans weigh 6. It is also in the Bio seat's face, since it names the Titan. Remove the tip or rewrite it as "Drones weigh 0.35 of a unit on your army cap."
- **`G.synOn: {}`** (`4217`) is initialised and never read anywhere in the file. (Systems seat should confirm.)
- **Veteran Guard reuses the `shock` art** (`3902`). Not wrong, but a Veteran and a gene-boosted trooper look identical on the field.
- **The Shock Trooper is spawned for free by the Autonomous Plant** (`4061`, `autospawn: 'shock'`, requires only Nanotechnology). The spawn code (`8231`) never checks the unit's `req`, so a player with no Biotech gets bio troops. Probably harmless, but it bypasses the research gate on purpose or by accident. The Automation seat should decide.

## Broken or invisible

1. **Army-cap numbers are six times too small in text.** `armyCap()` multiplies the sum by 6 (`4433`), but the research `eff` strings were never updated. Cloning says "+10 cap" (`4145`) and really gives +60; Titans say "+8 army cap" and give +48; the Cloning Facility says "+8 army cap" (`4066`) and gives +48; Housing says "+4 army cap" (`3997`) and gives +24. The HUD and the stat card show weight units (`12400`), so the player sees the big numbers and the text contradicts them. Rewrite to the displayed numbers, or show "x6" nowhere and just state the real figure.
2. **The Superhuman shield does not reflect anything.** The `ds` (`3905`) says "reflecting shield" and the comment at `5837` says it "reflects energy/gun fire". The code (`5838-5840`) only subtracts damage from the shield and returns; nothing is bounced back at the attacker. The honest text is "A 110-point shield absorbs any non-explosive hit and recharges 8 points a second."
3. **The Superhuman `ds` omits two costs:** it says "Each cadre lowers max stability by 3%" (accurate) but never says each cadre uses an air-command hangar slot (`4450`, and a production order of 2 uses 2 slots). A player who has no Airbase gets a refusal toast only when they try to build.
4. **Superhuman "swats bunker-busters"** is true only in the generic sense: any armed aircraft runs the jet laser CIWS (`9988`, `canIntercept` at `5096`), which kills missiles within 95 px at 0.6s intervals. Nothing is special to cadres. Fine, but the `ds` presents it as a cadre feature.
5. **Verdant has no effect** (see Superhumans) while the node text lists it as a result.
6. **Gene Facility's bonus is invisible.** The HP bonus is written once at spawn (`4896`); no stat row, no buff chip and no tooltip shows "+35% HP" on a unit, and a unit built before the facility completed never gets it. Compare the Shapeshifter regen, which does get a buff row (`12331`). Add a row for bio-quality, and consider applying `bioQual` to already-fielded bio units when a facility completes (the same way `applyEraUpgrades` rewrites fielded units at `4919`).
7. **The cadre cap shave has no readout.** The HUD cap shows the final number (`13520`) but nothing says "N cadres: -3N%". After the 20-floor it is silent.
8. **`ds` text breaks the house style.** `shock` ends "(req Biotech)", `cyborg` "(req Transhumanism)", `clone` "(req Cloning)", and Titan ends "(Superweapon)"; the Titan and clone lines carry fluff ("Endless expendable clones", "A living colossus of flesh and steel") and no reach or numbers. See the Text pass below.

## Missed chains

- **Strategic resources and components.** The President says resources barely mattered. Not one bio unit uses an SR or a component (`comp`/`srReq`): the Titan, a 760 IC superweapon, needs no Heavy Alloy while Goliath and Mammoth do (`3798`, `3806`). Do not add a requirement. Grant a bonus instead: a Titan fielded within a standing Heavy Foundry's reach gets +20% HP (the foundry already makes alloy, `4064` area), or a Uranium node makes cadres' beams +15% damage. Name the answer: both bonuses disappear when the supporting building is bunker-busted (`busterScoreBase` rates factories at 26 and SPEC buildings at 72, `9492`).
- **Housing and population.** Cloning, Titans and Verdant all raise manpower and cap, but nothing ties them to Housing Blocks or to cities. The HELD "Arm the Population" is the natural home; bio is the seat that should feed it. Hook only.
- **Gene Facility and Psionics.** Psi-Troopers and Shapeshifters are bio-family (`3991`), so a Gene Facility already improves them. No text anywhere says so, and the Psionics seat's research never mentions it.
- **Nanite Foundry and bio units.** The foundry heals nearby units (`auraHeal`). Bio units have no extra link to it. With Titan regen and Verdant regen both added, make the foundry's heal also repair gene-quality losses? Not needed; mention only so the Automation seat does not double-buff.
- **Fear and stability.** `fearCapPen` (`8128`) already subtracts from the same cap that cadres and Cloning shave, so a late-game bio build stacks four cap reducers. The Systems seat should check the floor of 20 does not become the permanent state of a superhuman player.
- **Combat Drop** (`9007`) fields Shock Troopers at era 1 and Cyborgs at era 2 as hard-coded keys. If Shock or Cyborg are cut or renamed, the strike falls back to Infantry. No dependency problem today, but the Strikes seat should know.
- **The one event choice.** Only the Transhumanism node has an event hook (`1148`). Cloning, Superhumans and Titans have none, though the President asked for "decision chains and news popups". After the v4.18 Measures panel lands, each of the three should add a standing measure (for example "Clone Conscription": clones weigh 0.35 but each Clone Battalion lowers the stability cap by 0.25%).

## Text pass (house style, for the builder)

Rewrite these as 1 to 4 short declarative sentences with numbers and no history:

- **Shock Troopers:** "Gene-boosted assault infantry in squads of six. 70 HP, armor 4, 20 damage a shot at 280 range. Moves at speed 20."
- **Cybernetic Legion:** "Human minds in machine bodies. 230 HP, armor 16, 66 damage a shot at 400 range. Weighs 1.5 on the army cap."
- **Clone Battalion:** "Cheap clones in squads of ten. 34 HP, 9 damage a shot at 230 range. Each clone weighs 0.35 on the army cap. Costs and grow time fall with each Cloning Facility."
- **Superhuman Cadre:** "Flying demigods in pairs. 220 HP and a 110-point shield that recharges 8 a second. Eye-beams hit 40 damage a shot at 600 range, ground and air, up to the mesosphere. Explosive hits break the shield. Uses one hangar slot, costs 0.5 IC a second, and lowers max stability by 3% each."
- **Titan:** "Living siege colossus. 1,300 HP, armor 26, regenerates 3% of its health a second. Its plasma lob does 210 splash damage at 720 range. Weighs 6 on the army cap."
- **Biotechnology `eff`:** "+30% manpower income. +6% max stability. Unlocks Shock Troopers and the Gene Facility."
- **Cloning `eff`:** "+60% manpower income. +60 army cap. Permanently lowers max stability by 8%. Unlocks Clone Battalions and the Cloning Facility."
- **Titans `eff`:** "+40% manpower income. +48 army cap. Unlocks the Titan."
- **Cloning Facility:** "Clones cost 50% less IC and build twice as fast. All units use 10% less manpower. Adds 2 manpower a second and 48 army cap. Keeps two clones on guard."

## The Keeper's top 5

1. **REWORK Transhumanism into a standing, world-changing choice.** It hides the strongest global buff in the tree (+20% damage, +20% armor, `4144`) behind a one-unit unlock. Three doctrines (Volunteer, Mandatory with the `machine` society and -10 stability cap, Decline) finally make a combo change the world, which is the President's own complaint about v1.
2. **REWORK the Clone to weigh 0.35.** Right now the Clone is strictly worse than the Shock Trooper you got earlier, because the weighted cap (`4423`) makes ten clones cost ten weight. One `wt: .35` line gives the branch its mass unit and keeps "9,000 units fighting" alive; the enemy's splash weapons answer it.
3. **REWORK the Superhuman cost shape.** The -3% cap shave disappears at the floor of 20 (`8128`), so the 21st cadre is free forever, and the hangar slot is unmentioned. Add 0.5 IC/s upkeep (existing path `8110`) so the cost scales with volume, and expose both costs on the card and in the HUD.
4. **Give Verdant and the Titan a living body.** Verdant is only a sky tint (`4174`); make it +1 manpower/s per Housing Block and half-rate bio regeneration, and give the Titan `regen: true` (3%/s). This fixes "society states are a sky-colour change" and makes Gene Facility stacking matter on the Titan.
5. **Fix every false number and claim in the branch text.** The cap numbers are six times too small (`4145`, `4147`, `4066`, `3997`), the shield "reflects" nothing (`3905`, `5837`), the tip at `12645` says Titans are off the cap, and the Superhuman card omits its hangar slot. Players cannot trust a branch whose own cards disagree with the HUD.
