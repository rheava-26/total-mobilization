# Seat 11: STRIKES. Register

The strikes seat covers ten strike types, four launchers (Silo, TEL, Ballistic Submarine, and the Arsenal Ship, which is a gun ship and not a launcher), six munitions, warhead and cost items, seven control items (AUTO, ARM ALL, aiming, panels, hotkeys) and four systems that touch strikes. That is 31 audited items. The Keeper proposed 14 changes: 12 verdicts other than KEEP and 2 new items (a tactical nuke with a ground carrier, and a nuclear upkeep tag). The Adversary prosecuted 5 KEEPs and found 7 missed items. The three changes that matter most: (1) Combat Drop must pay for its units, because 55 IC currently buys 400 to 560 IC of units with no manpower and no cap; (2) one standing fire order for AUTO, with a friendly-fire guard, a value gate and an IC reserve, so the One-Button Law holds; (3) Nuclear Strike and Cluster MIRV re-gate on the Warhead Plant instead of Uranium Enrichment.

## Register

- [ ] **Combat Drop: REWORK** (touches held: army cap)
  - Player sees: the drop costs what its units cost, and AUTO and ARM ALL no longer drop troops on enemies.
  - Change: charge each dropped unit its real IC and MP (`airdrop` branch L9006-9012 calls `spawnUnit` at L4885, which charges nothing). Count the drop against the army cap. Remove the enemy-cluster aim from AUTO and ARM ALL. Aim AUTO drops at the least-defended flank or most-damaged district. Keep the manual drop.
  - Adversary: **CONTESTED** on removing it from AUTO. Fix the aim and keep the toggle. **FALSE CLAIM** on cost: the Keeper priced the Aegis Infantry at 30 IC, but infantry costs 100 IC and 28 MP (L3796). The exploit is real: 55 IC buys 400 to 560 IC of units, a 7x to 10x discount.

- [ ] **Automatic fire (AUTO): REWORK**
  - Player sees: one standing fire order sets which strikes each launcher fires and at what targets. New launchers join it on their own.
  - Change: a standing order on the strike panel, one row per strike with OFF or AUTO and one target mode. The per-site toggle stays as an override (`tickAutoStrikes` L9773, `toggleAutoStrike` L13437). The friendly-fire guard uses the 2D burst point and a value test: skip a target only when friendly IC in the blast circle outweighs the enemy HP or IC inside it. Add a minimum target value and an IC reserve. EMP defaults to OFF because it burns a warhead.
  - Adversary: **CONTESTED** on the guard. A "blast radius + 40 px from anything of mine" rule silences AUTO in real fights, and the cluster list is only 8 deep (L9774-9775). Default the order to Heavy Guided Missile on AUTO, not OFF, because the One-Button Law says automatic by default. The Adversary agrees with the standing order itself.

- [ ] **Nuclear Strike: UPGRADE**
  - Player sees: Nuclear Strike needs a Warhead Plant, not a uranium deposit. Uranium stays the fast route.
  - Change: the gate moves from `uranenrich` to `warheadplant` (L8842, L4077). Cost, cooldown, radius (230) and damage (720) stay.
  - Adversary: **CONTESTED** on the enemy answer. The Warhead Plant already has buster priority 92 and fallout (L9492, L8367), so the answer adds nothing new. Name a new cost: plutonium warheads should compete for the same 12 MP staffing per warhead (`WH_MP`, L8914). The Adversary agrees with the gate change.

- [ ] **Fear, strike axis: UPGRADE**
  - Player sees: heavy strikes draw more fleet attention than light ones.
  - Change: weight each push to `_strikeLog` (L8992) by class: HE, Micromissile and Kinetic 1; MIRV, Nuke, EMP and Firestorm 2; Antimatter 4; Mind-Forge 6. The Fear strike term is `0.25 x log2(1 + n)`, capped at 1.0 (L7517, L7529), so weights only reach the cap sooner.
  - Adversary: **CONTESTED**. This is not an enemy answer. The only answer on this axis is the Interceptor Frigate, capped at one per band (L7687, L7689). Either raise `CAP_S` and scale the answer with weighted strikes, or call this a tooltip. Do not present it as the replacement for the stability brake. The Keeper's "2 missiles a second" figure holds for ordinary missiles only. A strategic round has 90 HP, so one Frigate stops about 0.67 strike rounds a second (L5401, L10635).

- [ ] **Tactical nuke and Davy Crockett: NEW** (touches held: army cap)
  - Player sees: a small nuke with a 700 px reach, fired from a ground launcher, backed by a cheaper warhead class.
  - Change: a third round class, `tac`, in the stockpile (`MUN_*` L8911-8914) made from Warhead Plant fissile at a cheaper rate (for example 1 per 0.25 warhead). Strike `tacnuke`: 20 IC, 3 s cooldown, radius 120, 260 damage, no crater, no `taboo`, and the first strike with a `reach` field. The Davy Crockett is a two-man ground launcher with magazine 1, built at the Factory, fired through the standing order. A short fallout patch (radius 60, 6 s) marks a self-inflicted hit.
  - Adversary: **FALSE CLAIM** that the Earthbreaker and Land Leviathan out-range it. The Earthbreaker has no weapon (`weapon: 'none'`, L7077). **FALSE CLAIM** that one Warhead Plant gives 1 warhead per second: one plant assembles 0.06 a second (L4077, L8920), so 17 plants are needed. **FALSE CLAIM** that HA-EMP is a future item: `STRAT.emp` already exists (ROADMAP L713). The Adversary says adopt it, but name a real answer, such as the Interceptor Frigate at the launcher.

- [ ] **EMP Burst: REWORK**
  - Player sees: EMP stays a manual strike with no limit. AUTO no longer fires it by default.
  - Change: AUTO EMP defaults to OFF and is labelled "uses a warhead". Rewrite the `ds` at L8849 to: "Your own unburied turrets in range fire at half range for 10 seconds. Buried ones and those within 400 px of a Data Center are spared." Skip the Keeper's 30-drone gate.
  - Adversary: **FALSE CLAIM** that EMP takes your buildings offline. `_empUntil` only halves turret range (L10558) and darkens the screen (L11384, L11497). The self-harm is real but small. The Adversary agrees on keeping the strike, the `ds` fix and AUTO OFF, and disagrees with the 30-drone gate.

- [ ] **Cluster MIRV: KEEP** (Keeper: gate moves to Warhead Plant)
  - Player sees: no change to the strike's shape.
  - Change: gate moves to `warheadplant`, as in Nuclear Strike (L11144-11148, L11169).
  - Adversary: **CONTESTED**. It should be UPGRADE. Each sub-bomb deals about 300 to 430 to one enemy, ground only, for a scarce warhead. Example: raise sub-bomb damage from 210 to about 400, with the existing answers (shield domes, one-shot point defence, ground-only). **FALSE CLAIM** that it is the only strike with a wide strip. The real strip is 468 px (L11148, L11169), while Firestorm is 680 px (L9640), Antimatter 600 px, and EMP 1,700 px.

- [ ] **ARM ALL: KEEP**
  - Player sees: ARM ALL arms every loaded launcher and fires one spread from one aim.
  - Change: add one summary toast when IC runs out, such as "7 of 12 fired" (L8987).
  - Adversary: **CONTESTED**. `launchTargeting` (L9028-9037) re-aims every armed launcher at the densest cluster on the whole map when more than one is armed. The clicked point is used only when no enemy exists. Alternative: limit the spread to clusters within a window of the click, or drop the aim step and rename it "FIRE ALL". Also exclude Combat Drop from enemy-cluster spreads.

- [ ] **Missile Silo: KEEP**
  - Player sees: no change to the silo's stats.
  - Change: pick one of two fixes. Either lower the silo's manpower (130 MP, L4027), or accept that the TEL is the volume launcher and give it a reason to be tough.
  - Adversary: **FALSE CLAIM** on the buster answer. Buster scoring ranks the Silo at 72 (L9492), below airbases, extractors and nuclear plants. **CONTESTED** on the volume argument. 100 silos need 13,000 MP, about 54 minutes of base manpower income. A TEL costs 14 MP and 300 IC (L3812) for the same lane.

- [ ] **Stability cost layer: CUT**
  - Player sees: strikes no longer cost stability. The stability brake on Firestorm, Antimatter and Mind-Forge is gone, and Fear weights replace it.
  - Change: remove `taboo`, the `stab` fields, `stratStab` (L8853), `STRIKE_STAB_FLOOR` (L8855), `desperate` (L8990), the low-stability toasts (L9073, L9721, L9728), the stability badge (L8979, L9055), and AUTO's stability skip (L9781). The uranium stability discount goes too (L8853). Stale text goes with it (see Housekeeping).
  - Adversary: agrees, as signed for v4.18. The Adversary adds that the Fear replacement must be real (see the Fear entry).

- [ ] **TEL "Anvil": UPGRADE**
  - Player sees: the TEL becomes the only launcher that fires the tactical round, from a short reach near the front.
  - Change: the TEL is the only carrier of `tac` (see the Tactical nuke entry). Keep the TEL's cost (300 IC, 14 MP) and magazine 2.
  - Adversary: agrees the TEL needs a job. It is already the cheapest lane per manpower, so the volume question is open (see the Missile Silo entry).

- [ ] **Warhead stockpile: UPGRADE**
  - Player sees: warhead production never stops silently. The HUD says why it stalled.
  - Change: when manpower is under 12, the chip reads "WARHEADS STALLED: NEED MANPOWER" (L8957, L13522). The chip also shows "FISSILE: x/s of y/s". Storage stays a building-built ceiling.
  - Adversary: agrees on the stall chip. The "1 per second" claim in the nuclear section is FALSE (see the Tactical nuke entry).

- [ ] **Uranium Enrichment: UPGRADE**
  - Player sees: Enrichment becomes a fast fissile boost, not the only way into the nuclear strikes.
  - Change: keep the 0.05 warheads a second feed (L4069) and the +40% Power Plant bonus (`ppBonus`, L8101). Nuclear and MIRV no longer need it (see those entries).
  - Adversary: agrees.

- [ ] **Firestorm: REWORK**
  - Player sees: Firestorm no longer costs stability, and AUTO keeps it off your own ground units.
  - Change: price it in Fear at weight 2 (see Fear). AUTO fires Firestorm only at ground targets, so it does not light your base under an air fleet (`igniteFirestorm`, L9634).
  - Adversary: **CONTESTED**. Keep the numbers: 120 HP a second for 15 s, radius 340, 70 HP a second on your own units (L9640). The Adversary's only change is the ground-only AUTO filter (see the AUTO target mode entry).

- [ ] **AUTO target mode (Biggest cluster / Strongest target): KEEP**
  - Player sees: no change. One mode choice per site, as now.
  - Change: none to the mode. The standing order (see AUTO) carries the same choice.
  - Adversary: **CONTESTED**. Targeting is type-blind. `tickAutoStrikes` (L9773) picks the densest bin of all enemies, air and ground, for every strike. An AUTO MIRV at an air fleet drops sub-bombs on the ground below. Alternative: each strike picks targets by type. Ground-only strikes pick ground clusters, air-capable strikes pick air clusters.

- [ ] **Strike point defence: KEEP**
  - Player sees: no change. Strike rounds have 90 HP and each enemy point-defence lance does 30 (`STRAT_MSL_HP` L5401, `pdLanceHit` L10648).
  - Change: none proposed by the Keeper.
  - Adversary: **CONTESTED**. The principle holds, but the only answer on this axis is the Interceptor Frigate, capped at one per band (L7689). Alternative: scale the frigate count with weighted strikes, or add a second hull with a larger point-defence pool.

- [ ] **Nuclear upkeep tag: NEW**
  - Player sees: carriers, submarines, reactors and the Antimatter Dreadnought carry a nuclear tag. Upkeep comes from income, and a nuclear unit leaves fallout when it dies.
  - Change: add `nuclear: true` to those units, with upkeep paid from income and a fallout burst on death.
  - Adversary: **CONTESTED**. Reject it. It is a nerf with no evidence on the economy's backbone. Power Plants are the +7 IC staple, and turning them into upkeep sinks and buster magnets (L9492) cuts the scaling the President loves. The fallout burst also hits your own ground units (`igniteFirestorm` L8170). Alternative: apply the tag only to the new `tac` class.

- [ ] **Strike panel: UPGRADE**
  - Player sees: the panel shows every strike with a count of sites on AUTO.
  - Change: add "N sites on AUTO" per strike type. Hotkeys cover the first 10 strikes (L9061). A tactical strike would need an eleventh hotkey.
  - Adversary: agrees.

- [ ] **Repeat-last-strike hotkey: UPGRADE (bug)**
  - Player sees: the repeat key works with TELs and submarines, not only silos.
  - Change: `kbReadySilo` (L13718) uses `launchSites()`, not only buildings flagged `strat`. Today it says "NO SILO READY" (L13723) when only TELs or submarines are ready.
  - Adversary: agrees.

## Housekeeping

- [ ] **Dead code and dead flags (one tick for all):**
  - `stab` fields on Heavy Guided Missile, Kinetic Lance, Micromissile and Combat Drop, and the zeros on Nuke, MIRV and EMP. Never read (L8853).
  - The block comment at L8854 that defends a hard block which no longer exists.
  - `desperate` (L8990) and `STRIKE_STAB_FLOOR` (L8855), which clear with the Stability cost CUT.
  - One shared `STRATMIS` constant for the Strike ETA (L8884) and the flight model (L11126).
  - The `launchSites()` mutiny clause (L8920). It clears with v4.18 (ROADMAP L536).

- [ ] **False or stale text (one tick for all):**
  - Heavy Guided Missile `ds`: end at "no fallout". Drop "no special resources needed".
  - Micromissile `ds`: drop "(req Microrockets)". Replace "Devastates dispersed aircraft & swarms" with "18 homing missiles, 6 per carrier".
  - Mind-Forge `ds`: drop "Can't be spammed".
  - EMP `ds` at L8849: rewrite as in the EMP entry.
  - Manual L797: "More plants mean more rounds and more room to store them."
  - Manual L799, HUD tip L859, loading tip L12644 and tutorial L14545: strikes cost stability. These clear with the Stability cost CUT.
  - CLAUDE.md and the brief list the Arsenal Ship as a launcher. It is a gun ship (L3824). Remove the claim.

## Missed items

- [ ] **Missiles burst on the first enemy near their path (L11137), not at the aim point.** Nukes, HE and Firestorm can detonate over your own base. The reticle should draw the likely first intercept. The Keeper called this fine.
- [ ] **Kinetic Lance needs a rods unit that exists (L8856), not one in orbit.** A satellite on the launch pad counts today. Require it to be launched and alive.
- [ ] **Munition Factory is unprotected.** Buster score 26 (L9492). The conventional stockpile is the real limit on the volume fantasy, and nothing in fleet targeting answers it.
- [ ] **Mind-Forge needs its numbers and an exemption.** R 120 column for 2.5 s, 3,000 damage a second (7,500 to one target), kills airborne targets in the column, and does not hurt your forces (L8187). It shares a 300 antimatter pool with the Antimatter Dreadnought (40 each, L5265).
- [ ] **Low-stability warning mismatch.** The strike panel warns on `effStab()` (L9054), but `launchStrike` charges `G.stab` (L8990). Clears with the Stability cost CUT.
- [ ] **Submarine targetability.** `submerged` only cuts damage taken to 40% (L5841). The submarine can still be hit. This answers the Keeper's question to the Air/Sea seat.
- [ ] **Strike ETA does not model the first-enemy burst.** See the first missed item above. The aim label shows a time to impact that the missile does not follow.
