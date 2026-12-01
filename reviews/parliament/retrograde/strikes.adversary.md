# Seat 11: STRIKES. The Adversary's paper

*I re-read every code claim in the Keeper's paper against `title.html` (14,804 lines, this branch). Line numbers below are the real ones. "FALSE" means the Keeper's claim does not match the code. "DRIFT" means the claim is right but the line number is off. I also audited the sub-bomb and micromissile numbers the Keeper skipped.*

**Verdict in one paragraph.** The Keeper's map of the domain is good and most of the code facts hold. But five things are wrong enough to change decisions: the EMP "knocks out your buildings" story is overstated, the Combat Drop exploit is worse than the Keeper priced it, the AUTO "guard" would silence AUTO in exactly the fights where it is needed, the Fear weighting is not an enemy answer at all, and the tactical-nuke "enemy answer" is false. The Keeper also missed a real bug in ARM ALL, a real flaw in AUTO targeting, and the actual numbers on MIRV and the Micromissile Barrage.

---

## 1. Fact-check

### FALSE (the claim does not match the code)

| # | Keeper's claim | What the code says |
|---|---|---|
| F1 | Silo entry: "buster missiles hunt `fallout` buildings first (`busterScoreBase`, L9492)" as the enemy's answer to silos. | `busterScoreBase` (L9492) scores airbase / aeroworks / ugairwing 100, `fallout` or antimatter extractor 92, extractor / deepore 84, then `d.strat` (the Silo) **72**, DEF 52, Munition Factory and Warhead Plant by key **26** (the Warhead Plant only reaches 92 because it carries `fallout: true`). So the Silo is hunted well below airbases, extractors and the nuclear plants. The conventional stockpile (Munition Factory) has no answer at all. |
| F2 | A1 and the EMP entry: AUTO EMP "knocks out your own buildings", "power plants and turrets". | `_empUntil` is read in exactly three places: L10558 (a turret's range x0.5), L11384 and L11497 (the dark overlay). Nothing touches income, production or Power Plants. The player EMP zone is flagged `pl:true` and `empMul` (L7395) skips it. Real self-harm: your unburied turrets in R 850 fire at half range for 10 s. The `ds` at L8849 ("go offline") is the false line, and the Keeper missed it in "Broken or invisible". |
| F3 | Tactical nuke "enemy answer": "the Earthbreaker and the Land Leviathan out-range it" (700 px). | Earthbreaker is `weapon: 'none', dmg: 0, spd: 4` (L7077). It has no range to out-range anything. The Leviathan has a gun (L7094), but one boss is not an answer to a whole class. |
| F4 | Strike entry for Combat Drop: "the Aegis Infantry costs 30 IC alone". | `inf` is **100 IC, 28 MP** (L3796). There is no "Aegis Infantry"; Aegis is the MBT, 120 IC (L3797). The drop is cheaper than the Keeper priced it (see section 4). |
| F5 | MIRV: "the only strike that paints a 384 px strip". | Six sub-bombs at 64 px spacing, R 74 each (L11148, L11169): 5 x 64 + 2 x 74 = **468 px**. It is not the only wide strike: Firestorm is 680 px (L9640), Antimatter 600 px, EMP 1,700 px. |
| F6 | Nuclear doctrine 5: "A Warhead Plant on 125 Power Plants gives one warhead per second of fissile". | Flow is `min(fissile, assembly)` (L8920) and one Warhead Plant assembles **0.06/s** (L4077). One plant caps at one warhead per 16.7 s whatever the fissile. A 1/s flow needs 17 plants and 12 MP/s of staffing (`WH_MP`, L8914), three times base manpower income. |
| F7 | Missed chains: "HA-EMP and Deadman Charge compete for the same warheads" (v4.18). | ROADMAP L713 says HA-EMP is "now the v4.13 player EMP strike". It is not a future item; it already exists in `STRAT.emp`. The Keeper should have named only the Deadman Charge. |
| F8 | Fear entry: the Frigate "swats about 2 of your missiles a second". | True for ordinary missiles. A strategic round has 90 hp and a lance does 30 (L5401, L10635), so a Frigate (`pdSweep(e, 500, 1)` every 0.5 s, L7655) stops **0.67 strategic rounds/s**. Two or three frigates stop 1.3 to 2 per second. |
| F9 | Dispersed launchers entry: asks whether "submerged really means unhittable". | It does not. `submerged` only multiplies damage taken by 0.4 (L5841). The sub is still targetable. Answer for the Air/Sea seat. |
| F10 | ROADMAP cite "(L707)" for the Kinetic Lance as "the one to watch". | L707 is a designer quote about the team. The Kinetic Lance line is **ROADMAP L725**, and it says "an exploit only if docket bill 7 removes the silo cooldown". The Keeper should have said that: it is a cooldown guard, not a general warning. |

### DRIFT (right fact, wrong line)

- Airburst on the first enemy within 46 px: Keeper says L11144, real **L11137** (L11144 is the MIRV deploy).
- Tutorial body "every strike costs Stability": Keeper says L14543, real **L14545**.
- AUTO excludes re-entry enemies: Keeper says L9755/L9760, real **L9744** (`bestClusterTargets`) and **L9770** (`strongestTargets`).
- `armSiloAll` low-stability toast: Keeper says L9726, real **L9728**. `stratStab` call in `launchStrike`: real **L8986**.
- "Hotkeys only for the first 10 (L9062)": the code is at L9061 and it is true, but there are exactly 10 strikes, so no strike is missing a key today. It only matters if the Keeper's 11th strike (tactical) is added.

### Confirmed (spot-checked and correct)

`STRAT` table and costs (L8840-8851); `stratCost` / `stratStab` (L8852-8853); `STRIKE_STAB_FLOOR` (L8855); `launchStrike` order (L8982-9019); Combat Drop spawns with `spawnUnit` and charges no manpower and no cap check (L9006-9012, L4885); AUTO can be set to any strike including `airdrop` (L13437 has no exclusion); `kbReadySilo` ignores TELs and subs (L13718); `taboo` is true only for firestorm, antimatter, psilance; nuke / MIRV / EMP carry `stab: 0`; munition numbers (L8911-8914); Warhead Plant `fallout: true` (L4077) and the fallout firestorm on death (L8367); Firestorm 120 / 70 hp/s (L8169-8170, L9640); the Arsenal Ship is not a launcher (L3824; v3.25.0 changelog L620); the v4.18 "own-nuke stability leak" line exists (ROADMAP L529).

---

## 2. The sub-bomb and micromissile audit the Keeper skipped

### MIRV sub-bombs (`subbomb`, L11148, L11169)
- The carrier has `dmg: 0` and `hp 90`. At apex it releases 6 sub-bombs, each with **no hp**. Each one falls to the ground at `groundY(xi)` and calls `areaDamage(x, ground, 74, 210, 'bomb')`.
- `areaDamage` gives full damage inside 42% of the radius (31 px), then linear falloff (L9585). Family is `explosive` (soft x1.5, armor x1, shield x0.5).
- Real damage to one enemy standing in the strip: about **300 to 430** (two bombs overlap at 32 px; one directly under a bomb takes about 210 plus about 50 from each neighbour). Against soft targets, about 450 to 650.
- Compare: Heavy Guided Missile 360 over R 150 for 35 IC and a **cheap conventional round**. Nuke 720 (x1 against everything, no matrix) over R 230. MIRV spends a **scarce warhead** (12 MP, L8914) to deliver about the damage of a conventional round in a strip 56% wider, **ground only** (the sub-bombs detonate at ground level and ignore `ty`/`air`).
- Weaknesses: enemy point defence deletes a hp-less strategic round in one lance (`pdLanceHit`, L10648: `p.strat && p.hp != null` fails, so `life = 0`), so each sub-bomb is a one-shot target for 1.8 s or more of fall. Shield domes eat 50 each (L11050).
- **Finding:** the Keeper's KEEP is too kind. MIRV spends the rarest round in the game to do less per target than a conventional missile. It needs an UPGRADE (see top-5 item 5), not a gate swap alone.

### Micromissile Barrage (`micromis`, L11151-11168, L9016)
- 3 carriers (each `hp 90`, fanned 90 px apart), each bursting into 6 homing missiles of `dmg 16`, life 4.5 s, turn 4.6, locked to the 6 nearest atmospheric enemies (`kNearest`, L11156). 18 missiles per round.
- These are `hurt()` direct hits, so they use the armour formula (L5842-5846): unarmoured target, 16 x 1.3 x 2.7 = **56 per missile**; armour 8, about **35**; explosive family multiplies soft targets by 1.5. A full barrage is about 630 to 1,500 damage **spread over up to 6 targets per carrier**, so roughly 100 to 250 per target.
- It never locks anything above `SPACE_Y` (L11156 comment). It can hit re-entry targets once they descend. The submunitions have no hp and no `strat` flag, so they die to one lance, but they are born next to the target, so the lance has almost no time.
- **Finding:** the Keeper's KEEP is right. It is the best damage per IC against swarms, it is the only strike that picks its own targets, and it has a real counter (the exosphere line, and it is weak against single armoured bosses). One note for the text rule: the `ds` says "Devastates dispersed aircraft & swarms", which is a verdict, not a number. Say "18 homing missiles, 6 per carrier".

---

## 3. Defend: things the Keeper deletes that the President may love

**D1. Combat Drop in AUTO (Keeper: "remove `airdrop` from AUTO").** CLAUDE.md says "a flaw in a loved mechanic is a fix, not a deletion." The flaw is the aim, not the idea. An AUTO orbital drop that lands troops on your weakest flank when a city is under pressure is exactly the "watch it work without micromanaging" fantasy. The code already tracks where you are being hurt: `addDmgTaken` (L5846) feeds the "damage-taken map" that PHASE 3 uses. Aim AUTO drops at the least-defended flank or the most-damaged district, never at an enemy cluster. Verdict: **fix the aim, keep the toggle.**

**D2. AUTO EMP in the opening barrage.** The ROADMAP's own scene is "the big wave of projectiles landing down... you can detonate as many EMPs as you want but it doesn't really feel like it's doing a whole lot" (ROADMAP L700-L705). A one-standing-order AUTO EMP during the opening is the answer to that scene. Do not gate it on 30 drones (the Keeper's N). The EMP's value is also the 0.35 fire rate on every non-drone enemy for 10 s, not just the drone fall.

**D3. The stability brake.** The President signed "strikes cost no stability" (ROADMAP L529, L713), so I do not fight the CUT. But the Keeper cites "the only brake on firestorm/antimatter/Mind-Forge spam" and then replaces it with a number on a Fear log (section 5). If the brake goes, say plainly that the "unthinkable" button is now a pure IC-and-antimatter decision, and keep the spectacle: the screen flash, the toast and the WW3 joke stay.

**D4. The Firestorm.** The Keeper's REWORK is about friendly fire. Do not touch the numbers. 120 hp/s for 15 s is 1,800 damage per ground enemy (x1.8 against armour through the plasma row, x0.35 against shields, because `thermal` aliases to the plasma matrix row at L5786), stacking if fires overlap, for 50 IC and a cheap round. That is the best ground-denial value in the game and it is the whole point of the Line. It only touches ground and low targets (`e.y > gy - 40`, L8169). That limit is its enemy answer. Specialisation, not power creep.

---

## 4. Prosecute: Keeper KEEPs and REWORKs that are wrong or stale

**P1. Combat Drop: "Not shown yet" is wrong. The proof is in the code.**
- Cost: 55 IC, 7 s cooldown, **no round** (no `mun`), launched from any site (L8849, L9006-9012).
- Payload by era (L9006): era 0 is 4 x `inf` = **400 IC and 112 MP**; era 1 is 2 x `shock` + 1 x `tank` = 240 IC; era 2 is 2 x `android` + 1 x `cyborg` = **560 IC**. Each unit that is not unlocked falls back to `inf` (100 IC).
- `spawnUnit` (L4885) deducts nothing and checks no army cap (`armyCap` only gates the build UI, L4433).
- So 55 IC buys 400 to 560 IC of units with zero manpower and no cap, every 7 s per launcher, with no stockpile limit. That is a 7x to 10x discount on the whole production economy. It is the cleanest "blatantly overpowered" case in this seat, and it satisfies the nerf rule in CLAUDE.md.
- The fix: charge the units' real IC and MP (plus a premium for instant delivery). It becomes "build my army where I need it", which is fine and fun.
- **The Keeper's AUTO fix does not close it.** Manual **ARM ALL** also sends every drop to enemy clusters (see M1 below), and the manual button stays unlimited.

**P2. AUTO guard "skip a target if the nearest own unit or building is within blast radius + 40 px" is a nerf in disguise.**
- Your buildings and units sit under, around and behind every fight. With a 6,000 px strip and a wall of buildings, "within 270 px of anything of mine" excludes most enemy clusters during a real assault, which is the only time AUTO matters. The Keeper says "the strike still fires at the next cluster." The cluster list is only 8 deep (L9774-9775). It will often have no safe candidate and AUTO will just stop.
- The distance test is also the wrong shape. `areaDamage` is a 2D circle (L9584), so an airburst at 700 px altitude over your base hurts nothing below it. A distance rule must use the burst point, not the cluster's x.
- Better: a **value test** done once per launch: skip a target only if (friendly IC inside the blast circle) is more than (enemy HP or IC inside it). One standing choice, no cap on volume. Coordinate with the v4.18 change to `areaDamage` (ROADMAP L529: "the own-nuke stability leak fixed (`areaDamage` hit your own housing and fallout buildings)"), because the premise of A3 is being rewritten there.
- The Keeper called this "not a nerf" but did not check what fraction of clusters it would delete. It needs that evidence first.

**P3. The Standing Fire Order is a good idea but is not yet One-Button.** The Keeper's default is `OFF`. The One-Button Law says "automatic by default." Make the national default `Heavy Guided Missile: AUTO / biggest cluster` for every launcher, including new ones, and let the player turn rows off. Add two more standing choices: a **minimum target value** and an **IC reserve** (see M2 and M3). Without them, a standing order lets 100 silos burn the bank on one drone.

**P4. Silo KEEP: "100 silos each throwing one every 5 s is the fantasy."** A silo costs **130 MP** (L4027). Manpower caps at 900 (CLAUDE.md), so 100 silos is 13,000 MP, about 54 minutes of base manpower income. A TEL costs **14 MP** and 300 IC for the same lane (L3812), so the volume launcher in practice is the TEL, not the silo. The TEL's problem is not "does nothing a silo doesn't" (the Keeper's line); it is that it costs 9x less MP and has 120 hp. Say so and decide on purpose: either lower the silo's MP (it is a building, not an army) or admit the TEL is the volume launcher and give it a reason to be tough.

**P5. Strike point defence KEEP, with a note.** "Mass wins by saturation" is the right principle, and I agree. But the only investment on the `strikes` axis is the Interceptor Frigate (L7687), with `cap: 1` per band. There is no scaling answer to heavy ordnance. See section 5.

---

## 5. Test the tenet

| Keeper change | Verdict |
|---|---|
| Re-gate Nuclear / MIRV on `warheadplant` (UPGRADE). | **Fair buff, answer is thin.** It removes a requirement (good, bad-list item 6). The existing answer (Warhead Plant at buster score 92, fallout on death, L9492, L8367) already applies to the uranium route, so it adds nothing new. Name one new cost: let the plutonium route compete for the same MP staffing (12 MP per warhead) so manpower is the real brake, not a cap. |
| Fear weights by strike class (HE 1, MIRV/Nuke/EMP 2, Firestorm 2, Antimatter 4, Mind-Forge 6), described as "the enemy buff that answers the dropped stability cost". | **Not an answer.** Fear's strike term is `0.25 x log2(1 + n)` capped at 1.0 (L7517, L7529), which saturates at 15 weight units. Weights only make heavy users hit the cap sooner. The one thing the cap buys is an Interceptor Frigate (2 or 3 hulls, L7689), and `cap: 1` per band. A player who fires one Mind-Forge per 12 s is at the cap in under a minute either way. Either raise `CAP_S` and add a heavier answer (frigate count scaling with weighted strikes, or a second hull with a larger PD pool), or admit this is only a tooltip. Do not call it the replacement for the brake. |
| AUTO EMP guard "N = 30 drone-family enemies". | **Nerf of the best use.** See D2. Keep the manual button unlimited. For AUTO, the real risk is the warhead burn (EMP `mun: 'nuke'` pulls from the same stockpile as nukes via `siteWant`, L8943), so the standing order should default EMP to OFF and list it as "uses a warhead". |
| Tactical nuke (20 IC, 3 s, R 120, 260 dmg, 700 px reach). | **Buff with a false answer (F3).** Per lane it beats the Heavy Guided Missile (13 dmg/IC and 3 s cooldown against 10 dmg/IC and 5 s). It is balanced only by the warhead economy and the reach. If you add it, name the real enemy answer (the Fear investments that already hunt launchers, such as the Interceptor Frigate at the silo, L7689) and decide how a launcher moves into reach without per-unit steering (the One-Button Law). |
| "`nuclear: true` tag with upkeep" on carriers, subs, reactors and the Dreadnought, plus a fallout burst on death. | **A nerf with no evidence, on the economy's backbone.** Power Plants are the +7 IC econ staple, and "scale and exponential growth" is on the protect list. Turning reactors into upkeep sinks and into 92-priority buster magnets (L9492) changes the whole bombing doctrine and reduces the very scaling the President loves. The fallout burst also cooks your own line (igniteFirestorm hits units, L8170), which is the Keeper's own A3 complaint. Cut this item or restrict it to the new class only. |
| Combat Drop: charge manpower or count against cap. | **Real nerf, justified by P1's evidence.** Charge the units' IC and MP instead (not only MP). |

---

## 6. What the Keeper missed

**M1. ARM ALL overrides the click.** `launchTargeting` (L9028-9037): when more than one launcher is armed, every one is re-aimed at `bestClusterTargets(list.length)` over the **whole map**, and the point the player clicked is used only if no enemy exists. The comment claims the click "steered the salvo toward this stretch of the map"; it does not, since the cluster list is not filtered by the click. Consequences: aiming an ARM ALL Mind-Forge at a boss or an ARM ALL EMP at the opening drop fires at the densest cluster instead. ARM ALL Combat Drop lands on the enemy (a manual path to the Keeper's A2, not just AUTO). Fix: restrict the spread to clusters within a window of the click (or drop the aim step and rename it "FIRE ALL"), and exclude `airdrop` from enemy-cluster spreading.

**M2. AUTO targeting is type-blind.** `tickAutoStrikes` (L9773) picks the densest 300 px bin of **all** enemies (air and ground) for **every** strike. So:
- AUTO MIRV at an air fleet detonates sub-bombs on the ground beneath it (ground-only, L11169);
- AUTO Firestorm at an air fleet sets the ground under it alight (`igniteFirestorm(p.x)`, L9634), which can be your own base;
- AUTO Micromissile at a cluster of ground units still works, but at a cluster above `SPACE_Y` it locks nothing.
It needs per-strike target filters (ground-only strikes pick ground clusters, air-capable strikes pick air clusters).

**M3. AUTO has no value gate, no "already lethal" accounting and no IC reserve.** A loaded launcher fires "the instant it has a loaded round, ready cooldown and IC" (L9777-9785). The claim ledger (L9757) spreads positions but only per 7 s and 260 px, and the cache returns up to 8 clusters even if one drone is alive. 100 AUTO silos can all fire 35 IC missiles at a single drone and drain the bank, starving construction. Add to the standing order: a minimum enemy HP in the circle, a committed-damage ledger, and an IC floor.

**M4. The missile airbursts on the first enemy it passes (L11137), not at the aim point.** The Keeper noted it as "fine" in A4. It means every nuke, HE and Firestorm detonates over the first airborne enemy within 46 px of its path, possibly over your own base, thousands of px short of the target. `igniteFirestorm` then lights the **ground under that point**. This is both a bug (the aim is advisory) and a spectacle. The strike panel should say so, and the reticle should draw the first likely intercept.

**M5. Mind-Forge numbers are missing.** The Keeper gives no damage for the strongest strike. `G.beams` (L8187-8190): R 120 column for 2.5 s, **3,000 dps** to ground targets (7,500 total single-target), airborne targets are slammed down and killed on impact, it deletes enemy ordnance in the column, and it **does not hurt your own forces or structures** (code comment L8187). That makes it exempt from the friendly-fire guard; the Keeper's guard list should say so. Its cost is 200 antimatter from a pool capped at 300 (L8106) that the Antimatter Dreadnought also spends (40 each, L5265).

**M6. The `ds` text for EMP says "Your own surface buildings in range go offline"** (L8849). The code halves turret range (F2). Rewrite: "Your own unburied turrets in range fire at half range for 10 seconds. Buried ones and those within 400 px of a Data Center are spared."

**M7. Panel and warning mismatches that die with v4.18 anyway.** The strike panel's "low stability" warning uses `effStab()` (L9054) while `launchStrike` charges `G.stab` (L8990): the warning and the cost use different numbers today. Also, `launchSites()` excludes mutinied units (L8920 `!u.mutiny`), a clause that goes dead when v4.18 removes the crisis (ROADMAP L536 "no crisis or coup"). Add both to the cleanup list.

**M8. Kinetic Lance requirement.** `unitReq: 'rods'` (L8856) only checks that a rods unit **exists** in `G.units`, not that it is up, alive or launched. A rods satellite still on its launch pad counts. The `ds` says "in orbit".

**M9. Munition Factory is unprotected.** It scores 26 for busters (L9492), so nothing in the fleet's targeting answers the conventional-round economy. The ammunition economy is the actual limit on the volume fantasy (silos hold 3 rounds). A cheap plant that the enemy never hunts is a gap in "enemy answer", not a gift.

---

## 7. Line-by-line answers to the Keeper's entries

- **Heavy Guided Missile KEEP:** agree. Add: the strongest case for the default AUTO order.
- **Nuclear Strike UPGRADE (re-gate):** agree with the direction. Reject the "enemy answer" as written (section 5).
- **Kinetic Lance KEEP:** agree. Fix F10 and M8.
- **Cluster MIRV KEEP:** **disagree.** UPGRADE (section 2).
- **Micromissile KEEP:** agree. Fix the `ds` to numbers.
- **Firestorm REWORK:** **disagree.** KEEP the numbers; the only change is the AUTO ground-only filter (M2) and the sentence "the inferno spreads to 680 px" is already fine.
- **Antimatter Strike KEEP:** agree. Add the shared antimatter pool (M5).
- **Mind-Forge KEEP:** agree, but the entry must carry the numbers (M5).
- **EMP REWORK:** **disagree on the reason.** The self-harm is half-range turrets for 10 s, not an economy shutdown. Keep the strike. Fix the `ds`. AUTO default OFF.
- **Combat Drop REWORK:** agree on the exploit and **upgrade the evidence** (P1). Disagree on removing AUTO (D1).
- **Silo KEEP:** agree it is the anchor; disagree on the volume argument (P4) and on the buster answer (F1).
- **TEL UPGRADE:** agree it needs a job. The TEL is already the cheapest lane per MP (P4).
- **Submarine KEEP:** agree; answer to the Air/Sea question in F9.
- **Conventional stockpile KEEP:** agree. Also note the AUTO draw-down (M3).
- **Warhead stockpile UPGRADE:** agree on the stall chip. Fix F6.
- **Uranium Enrichment UPGRADE, Uranium KEEP, strike costs KEEP:** agree.
- **Stability cost layer CUT:** agree (signed). The Keeper's line list is right but add the mismatches in M7.
- **AUTO REWORK:** agree it must become a standing order. Disagree with the guard (P2), the default (P3) and the omissions (M2, M3).
- **AUTO target modes KEEP, ARM ALL KEEP:** **disagree on ARM ALL.** It overrides the click (M1).
- **Aiming and confirm KEEP, Strike ETA KEEP:** agree. The ETA is honest, but it does not model the first-enemy airburst (M4).
- **Strike panel UPGRADE, repeat-last-strike bug:** agree.
- **WW3 KEEP, strike achievements KEEP:** agree.
- **Fear's strike axis UPGRADE:** **disagree** it is an answer (section 5).
- **Nuclear doctrine:** adopt only items 1, 2 and 5 (with F3 and F6 fixed). Reject the nuclear upkeep tag (section 5).

---

## 8. My top 5 disagreements, and my verdict on each

1. **Combat Drop.** The Keeper says "no proof it is overpowered" and prices the units at 30 IC. It is 55 IC for 400 to 560 IC of units, no manpower, no round, no cap, on any launcher, every 7 s (L9006-9012, L3796, L4885). **Verdict:** a real exploit with proof. Charge the units' IC and MP; fix the AUTO aim (weakest flank) instead of deleting AUTO; also stop ARM ALL from dropping on enemy clusters (M1).
2. **The AUTO guard by distance.** "Blast radius + 40 px from anything of mine" would silence AUTO in real fights, while the standing order stays OFF by default and still has no value gate, type filter or IC floor. **Verdict:** replace with a value test and a 2D check on the burst point; default the national order to Heavy Guided Missile AUTO; add per-strike ground/air filters, a minimum target value and an IC reserve (M2, M3).
3. **EMP "knocks out your buildings".** It halves turret range for 10 s and nothing else (L10558). **Verdict:** keep the strike, fix the `ds`, drop the 30-drone gate, leave AUTO EMP off by default because it burns warheads.
4. **Fear weights as the answer to a free strike.** Fear's strike term caps at 1.0 and the only answer on that axis is one capped Frigate group (L7517, L7687, L7689). The tactical nuke's own "answer" (Earthbreaker) is false (L7077). **Verdict:** either raise the cap and add a scaling answer, or stop calling it one. Never ship a buff whose named answer does not exist.
5. **MIRV and the nuclear doctrine.** The Keeper keeps MIRV on a false "only strip" claim; the sub-bombs deal about 300 to 430 per target, ground only, one lance each, for a scarce warhead. The nuclear tag with upkeep and fallout on reactors nerfs the econ backbone without evidence. **Verdict:** UPGRADE MIRV (for example sub-bomb damage 210 to about 400, with the existing answers: shield domes, one-shot PD, ground-only), keep the tactical class only if the answer is real, and cut the reactor upkeep.
