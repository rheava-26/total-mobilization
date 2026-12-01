# Seat 3: ENERGY. The Keeper's paper

*Retrograde Parliament, 2026-12-01. Domain: Directed Energy, Plasma Weapons, Antimatter, Particle Beams, and the buildings and units that hang off them. All line numbers are `title.html` on this branch (v4.16.0).*

## Opening

Energy is the line that tells the President's army what kind of damage it deals. Lasers, plasma and kinetic particle bolts are three different damage families in the v4.15 matrix, and the Fleet's Walls (Prism, Aurora, Basalt) are built to answer each one. The bones are good and the family triangle is the best idea in the tree. But the player is never told about it. Every description still talks like v3: altitude bands and unit unlocks. Four descriptions say things the code does not do, one enemy targeting key is spelled wrong, and the line's one resource sink (antimatter) is still a small side economy that feeds three things. This domain needs honest text, two bug fixes, and one real chain, not a rewrite.

---

## The audit

### A. Research nodes

**1. Directed Energy** (`RESEARCH.directedenergy`, L4133). Cost 55 x 1.6 = 88 influence (L4167). +10% global damage. Unlocks Laser Tower, Warden, Solaris, Superconductor Facility.
- **Verdict: UPGRADE.**
- **Why:** It is the cheapest tier-1 root and the gateway for Plasma, Antimatter, Particle Beams and Deflector Shields (L4134, L4157). That is right. But the +10% is the same dull global number every line gives, and laser's real strength (heat, x1.5 against soft targets and shields, L5786, L5791) is nowhere in the text.
- **Change:** Keep +10% global. Add +20% damage to the *laser family only* (Laser Tower, Warden, Solaris, Halo, Orbital Frigate: every `weapon: 'beam'`). Write the text: "Lasers heat their target. Heated armour takes up to 3x from kinetic fire." The player needs to read that on the node.
- **Enemy's answer:** the Prism Frigate (L7743). It already triggers when lasers are 45% or more of your damage (L7553), and its mirror hull cuts lasers to x0.35 (L5788). No new enemy needed.

**2. Plasma Weapons** (L4134). 150 x 1.6 = 240 influence. +18% damage, +10% range. "Re-arms your whole conventional line with plasma." Unlocks Plasma Turret and Plasma Bastion Works.
- **Verdict: UPGRADE.**
- **Why:** The text overstates. Only 8 unit keys are re-armed (`UPGRADES` era `plasma`: inf, tank, heavytank, aa, arty L3930-3937; destroyer, skypatrol, skydestroyer L3956-3958), plus the Bunker (L10554). The Mammoth, the heaviest gun on the ground, is left on shells (L3806, L3941). The toast says "ground & air units" (L5343) but no fixed-wing aircraft is re-armed.
- **Change:** Add a Plasma Mammoth rung: `weapon plasball`, dmg 48 to 84, rate 3.0, range 360 to 520, hp 340 to 400, same style as Goliath (L3936). Reword the node: "Re-arms infantry, tanks, Goliaths, Mammoths, flak, artillery and gun ships with plasma." Fix the toast to "ground and sea units."
- **Enemy's answer:** the Aurora Ship (L7749). It triggers on a dominant plasma share and has a 900-point shield that plasma hits at x0.35 (L5787).

**3. Antimatter** (L4135). 300 x 1.6 = 480 influence, `dang`, sc 10, needs a Rare Earth deposit. +40% damage, +10% range. Unlocks the Antimatter Dreadnought and Antimatter Extractor.
- **Verdict: REWORK.**
- **Why:** It is the costliest node in the line and the only one with a hidden price. The hover preview shows only "-10 unrest" (L13358). The code also removes 10 points from the stability ceiling *for good* (`dangCap`, L5340, L8128). The unrest part heals at 0.5/s (L8159); the cap loss never heals. For that price the player gets one 820 IC unit, a 360 IC building and +40% damage, the biggest global damage jump in the line. The antimatter itself is used by three things only.
- **Change (the chain the President listed as missing):** Make antimatter a *second ammunition* for the energy buildings, automatic and volume-scaled. While the bank holds 20 or more antimatter, each Laser Tower, Plasma Turret and Particle Cannon within 400 px of an Antimatter Extractor "overcharges" one shot in six for x2.5 damage. Each overcharge draws 1 antimatter. Nothing to click. More extractors means more bank and more overcharges. Also show the permanent cap loss on the hover: "-10 stability cap (permanent)".
- **Enemy's answer:** none exists today. `fearAxes` can flag a dominant antimatter share (L7553, `'fam:' + topF`) but no Wall is registered for it (L7741-7749). Seat 12 should add a sixth Wall for it. The plain version: a hulk whose hull takes antimatter at x0.5 inside 600 px. Without it the overcharge is power creep.

**4. Particle Beams** (L4158). 340 x 1.6 = 544 influence. +25% damage. Unlocks the Particle Cannon. Also upgrades two hulls (L3960-3961).
- **Verdict: UPGRADE.**
- **Why:** It is a fine capstone that sits off Plasma (`pre: ['plasma']`), but the player gets one building and two hull upgrades. The "Lance" railgun (L3803) sits at the same tier and never climbs.
- **Change:** Add a ladder rung for the ground Lance: `weapon particle`, dmg 70 to 105, rate 4.5, range 1000 to 1300, name "Lance-Pb". Same rung style as the Battlecruiser (L3960). Fix the reentry bug in entry 11 below.
- **Enemy's answer:** the Basalt Crawler (L7741). Particle damage is kinetic (L5792), so it feeds the kinetic Wall, and heated armour is what cracks Basalt.

---

### B. Buildings

**5. Laser Tower** (`BUILD_DEFS.lasertower`, L4060). 150 IC, 30 MP, 240 hp. `beam`, range 560, dmg 18, one shot per 1.9 s (about 9.5 DPS), ceil .67.
- **Verdict: UPGRADE.**
- **Why:** It is the weakest defence building: Bunker does 18 / .66 s, about 27 DPS, for 110 IC (L4023). Its real job is to heat enemies (`HEAT_C.laser` 2.5, L5791), which is invisible. The description says "reaches only up to the mesosphere" but `ceil: .67` is the top of the stratosphere (MESO_Y), the same as a gun (L5124). The generic beam class is .62 (L5126). The tower reaches *lower* than its own class.
- **Change:** dmg 18 to 24, rate 1.9 to 1.2 (about 20 DPS), ceil .67 to .62. New text: "Piercing laser, 560 reach, up to the mesosphere. Heats what it hits, so kinetic fire lands harder."
- **Enemy's answer:** Prism Frigate (see node 1).

**6. Plasma Turret** (L4062). 220 IC, 50 MP, 260 hp. `plasball`, range 640, dmg 75, rate 1.32 (about 57 DPS), ceil .56.
- **Verdict: KEEP, fix the text.**
- **Why:** Best DPS per IC on the DEF list and a clean role. But "self-steering bolts" is false. The bolt flies dead straight and bursts on a proximity fuse (L5528, L11200). Its ceiling (.56, thermosphere) is higher than the manual's "plasma reaches the mesosphere" (L789).
- **Change:** Text: "Fast plasma bolts that burst near their target. 640 reach, up to the thermosphere. Strong against armour." Add one line to the manual: the Turret reaches higher than other plasma.

**7. Plasma Bastion Works** (L4080). 360 IC, 95 MP. Sets `bDef: 2`: every city gets plasma defenders (BDEF tier 2, L10457: plasma bolt, range 640, dmg 30, rate .7, ceil .58, point defence).
- **Verdict: KEEP.**
- **Why:** City self-defence is the one place energy protects the thing you lose on. It chains to Rotary Cannon Works (tier 1). Cost is fair. Nothing to touch beyond one added line telling the player the tier is per city, not per building.

**8. Superconductor Facility** (L4081). 260 IC, 90 MP. `gmod {costElec .3, resCost .1}`. The text says "radars, lasers, railguns, satellites, dreadnoughts cost -30% IC, and research costs -10% influence."
- **Verdict: REWORK (make the text true).**
- **Why:** `costElec` only touches *units* flagged `elec` (`unitCost`, L4464-4470). Those are Tempest, Lance, Halo, Volley, Zeus, Frigate, Corsair, Picket and the Dreadnought (L3989-3990). Radar and Laser Tower are buildings and are never discounted: building costs read `d.ic` only (L4523). Warden and Solaris are not `elec` either. The research discount stacks without a visible limit, but `resCostOf` floors at 30% of base (L5296) and `unitCost` floors at 10% (L4470), so the 8th facility does nothing and the player is never told.
- **Change:** (a) Add `elec: true` to Warden and Solaris (one line each in `UNIT_FAM`, L3989). (b) Add a building discount: DEF buildings tagged `elec` (Radar, Laser Tower, Particle Cannon, Shield Generator) cost `ic x (1 - costElec)`. (c) Show "at maximum discount" in the tooltip when the floor is reached.
- **Enemy's answer:** this is an economy discount. The Fear index reads gross IC and army value (L7522-7526), so cheaper electronics raise Fear and the Fleet grows. That is the answer already in place.

**9. Antimatter Extractor** (L4072). 360 IC, 120 MP, 110 hp, armor 0. `gmod {amR 1.2}`: +1.2 antimatter per second each, bank cap 300 (L8106).
- **Verdict: UPGRADE.**
- **Why:** It is the only source of antimatter and the fragile heart of the line, but the enemy never hunts it. `busterScoreBase` (L9492) gives 92 points to `k === 'amextractor'`, a key that does not exist; the real key is `antimatterex`. It scores 12, the default. The text also leaves out Mind-Forge (needs 200 antimatter, L8848).
- **Change:** Fix the key to `antimatterex` (that is the Fleet's answer: it will now go after it). Text: "Fragile. Makes 1.2 antimatter per second. Fuels Dreadnoughts, the Antimatter Strike and Mind-Forge, and overcharges nearby energy buildings." Raise hp 110 to 220 so the enemy hunting it is a fight, not a one-shot.

**10. Particle Cannon** (L4033). 440 IC, 80 MP, 380 hp, armor 12. `particle` hitscan, range 1600, dmg 130, rate 4.5 (about 29 DPS), ceil 0.
- **Verdict: UPGRADE.**
- **Why:** The best ground answer to orbit, and strictly better than the Orbital Gun at the same tier (460 IC, dmg 72, rate 5.5, about 13 DPS, L4034). But it has two flaws. First, the description says "punches through anything", yet the bolt is `kinetic` and the matrix halves kinetic against armour class 12 or more (L5786) until the target is heated. Second, `manual: true` is dead (see Dead weight).
- **Change:** Text: "Instant bolt, 1600 reach, any altitude, pierces everything on its line. Armoured targets take half until heated." Fix the reentry bug (entry 11). Keep the numbers.

---

### C. Units

**11. Particle bolt vs re-entering enemies** (`particleHit`, L5618). Fits here because it is the one weapon family this seat owns that cannot hurt the Fleet's slowest, most vulnerable phase.
- **Verdict: REWORK (bug).**
- **Why:** The loop skips every target with `t.reentry` (`if (fr && t.reentry) continue`). `acquireEnemy` has no re-entry filter (L5006), so the Particle Cannon, Tempest-Pb and Sky Particle Ship lock a descending enemy, spend their 4.5 s shot and hit nothing. Design intent (CLAUDE.md, "enemy" section) says the drop is a window for high-reaching weapons. The matching `beamHit` (L5617) has no such skip.
- **Change:** Delete `if (fr && t.reentry) continue`. This is not a buff to an existing fantasy; it is the weapon doing what its text says.

**12. Laser Interceptor "Warden"** (L3829). 190 IC, 14 MP, 38 hp, armor 0. `beam` dmg 14, rate 1.4 (10 DPS), range 640, speed 340, fuel 34, no magazine.
- **Verdict: KEEP, fix the text.**
- **Why:** The one air unit with no ammo to run out of; beams never need leading (L5542). Weak DPS is the price. Matrix: lasers do x1.5 to soft targets (L5786), which suits drones and interceptors. "Shoots down nearby missiles" is true for any armed unit (`canIntercept`, L5096), so it is not a feature of this unit. Used in two Allied packages (L9126-9139).
- **Change:** Text: "Fast laser interceptor. Never runs out of ammunition, only fuel. Beams do extra damage to unarmoured aircraft." Add `elec: true` (entry 8).

**13. Laser Plane "Solaris"** (L3839). 240 IC, 16 MP, 80 hp, armor 3. `beam` dmg 30, rate .85 (about 35 DPS), range 720, fuel 34.
- **Verdict: KEEP.**
- **Why:** A sensible cheap line gunship: about 14.6 DPS per 100 IC against 5.8 for the Falcon, and no magazine. An Aero Works also unlocks it without research (L4054), so Directed Energy is a convenience, not a gate. That is fine. Add `elec: true` (entry 8). The text is correct.

**14. Antimatter Dreadnought** (L3911). 820 IC, 12 MP, 600 hp, armor 8, lift 6, wt 5, 3 rocket parts, 40 antimatter. `plasma` lance, dmg 300, rate 6 (about 50 DPS base, about 96 after +93% from the four energy nodes), range 1400. It hits everything on its line (`beamHit`, L5518), family antimatter, x1 vs all classes (L5785).
- **Verdict: UPGRADE.**
- **Why:** It is the one real "super unit" in the line and its tuning (a slow, hard hit; cost is real) is right. It is not overpowered by any evidence I can show, so no nerf: about 0.12 DPS per IC against the Particle Cannon's 0.13. Three problems. (a) "Deletes anything in one hit" is false: it takes about 579 per shot, and a boss has 950 to 1,700 hp times the wave scale (L7095). (b) The 40-antimatter cost is hard-coded in three places (L5263, L5265, L12280) instead of in the unit def. (c) It shares its sprite with the enemy Orbital Annihilator (`art: 'dreadnought'`, L7095 and L3214); I did not confirm the hostile tint in the renderer, so check it.
- **Change:** Add `amCost: 40` to the def and read it in all three places. Text: "Orbital antimatter lance. Pierces every ship on its line for 300 damage every 6 seconds. Needs 6 orbital lift, 3 rocket parts and 40 antimatter." Give the enemy Annihilator its own sprite, or tint it.

**15. Plasma re-arms, ground** (L3930-3937): Plasma Infantry (dmg 20, rate .92, hp 64), Plasma Pelter "Aegis-P" (66 / 5.28, hp 150), Plasma Goliath (114 / 6.16, hp 300), Plasma Rotator (26 / .48, ceil .60, hp 80), Plasma Pelter "Thunder-P" (66 / 4.0 arc, range 860, hp 70).
- **Verdict: KEEP.**
- **Why:** It is the clearest way tech shows on your army, and it is the part the President loves: you research once and 1,000 units change. DPS gains run +51% (tank) to +122% (flak), on top of the +18% damage and +10% range. That is big but not blatant, and the enemy's answer already exists (Aurora). Unit descriptions already carry a "(Plasma Weapons)" tag. One note: infantry keep `pin` (3-second slow) through the re-arm, which is a nice quiet chain.

**16. Plasma re-arms, sea and sky** (L3956-3958): Squall-P (35 / 1.1, range 600), Sky Patrol "Plasma" (92 / 1.1), Sky Destroyer "Plasma" (110 / .92, range 680). Each also gets a shield rung from Miniaturized Shielding.
- **Verdict: KEEP.**
- **Why:** The ladder array (L3951-3973) composes cleanly: plasma, then the shield mod. No conflicts found.

**17. Particle re-arms** (L3960-3961): Tempest-Pb (dmg 90 to 115, range 1500) and Sky Particle Ship (320 to 405, range 1500, pierce).
- **Verdict: KEEP.**
- **Why:** These are the "atmospheric apex" and the comment at L3951-3955 draws the line: no antimatter on ships. Right choice. They are hit by the reentry bug (entry 11) and get the fix with it.

**18. Plasma-armed Bunker** (`plasmaable: true`, L4023; applied at L10554-10558). With Plasma Weapons the Bunker fires `plasball`: damage x1.6, range x1.5, ceiling capped at .62.
- **Verdict: KEEP.**
- **Why:** The cheapest way for a player to feel plasma on the line. Only the Bunker has the flag. Text on the Bunker should say so, which belongs to seat 7.

---

### D. Systems the energy line owns

**19. The damage matrix, laser and plasma rows** (`DMG_MATRIX`, L5785-5790). Laser: shield x1.5, armour x.6, soft x1.5, mirror x.35. Plasma: shield x.35, armour x1.8, mirror x1.8. Antimatter and others: x1. Floor .35.
- **Verdict: KEEP, and surface it.**
- **Why:** This is the best design in the domain: two families that each beat what the other fails at, and a Wall for each. But nothing in the game text or manual says it. The only place a player learns "plasma x.35 against shields" is the Aurora's one-line text after it has landed (L7749).
- **Change:** One manual page, "Damage families", with the three rows in a table, and one line on each energy node and building.

**20. Heat** (`HEAT_C` laser 2.5, plasma 1.8, thermal 3.0, L5791; heat boosts kinetic damage only, L5800). A heated armoured target takes `.5 + 2.5 x heat` from kinetic fire: from x.5 cold to x3 hot. 25% of a hot kinetic hit splashes to neighbours within 40 px (L5817).
- **Verdict: KEEP, and surface it.**
- **Why:** This is the designer's "heat seed" half-built and working. Lasers and plasma prime, kinetic (Particle Cannon, rails) finishes. The player never sees it except as a glowing enemy. Add a "HEAT" bar on the enemy health bar when heat is 15 or more.

**21. The energy line's global damage** (`mult.dmg`: +10% Directed, +18% Plasma, +40% Antimatter, +25% Particle = +93%).
- **Verdict: KEEP.**
- **Why:** It is big and it is mostly a quiet tax, but the President's tenet is to say yes. I am not asking to cut it. I am asking the line to also give *specialised* rewards (laser +20%, antimatter overcharge) so the choice has an identity.

**22. The antimatter bank** (`G.antimatter`, cap 300, L8106; sinks: Dreadnought 40, Antimatter Strike 30, Mind-Forge 200).
- **Verdict: UPGRADE** (with node 3).
- **Why:** The cap of 300 is a stacking cap on a resource the player builds many extractors for (the tenet says no stacking caps). It also silently wastes production at full. Nothing at all shows when the bank is full except the HUD number.
- **Change:** Raise the cap to 600 and add a "bank full" chip. Cost is income only, as the tenet wants.

**23. Antimatter Strike** (`STRAT.antimissile`, L8847; `detonateAntimatter`, L9648). 80 IC, 30 antimatter, still costs 18% stability, 14 s cooldown. Blast 300 px, 1,100 damage vs the nuke's 230 px, 720 (L9612-9625).
- **Verdict: KEEP (hand to seat 11).**
- **Why:** Not audited deeply here. Seat 11 owns it. Two hooks: v4.18 removes strike stability costs, which makes this strike cost antimatter and IC only; the key name `antimissile` is a leftover and the comment at L8847 says so; and it still needs no warhead, unlike the nuke.

**24. Mind-Forge** (`STRAT.psilance`, L8848). 200 antimatter, uranium, Telekinesis. Hand to seat 11 and seat 6.
- **Verdict: KEEP.**
- **Why:** It is the only place the antimatter and psi lines meet, and the only place the uranium resource is a hard gate. It is one of the few "chains" in the game. Protect it. Text should say "uses 200 of your bank" (it does).

**25. "Star Wars" achievement** (L1034). Needs Directed Energy, Superhumans, Deflector Shields and Space Age.
- **Verdict: KEEP.** Costs nothing, reads Directed Energy as a flag only.

---

## Dead weight

- **`manual: true`** on Laser Tower (L4060), Particle Cannon (L4033), Orbital Gun (L4034), Bunker (L4023), Microrocket Battery (L4029) and Mass-Driver Railway (L4076). Nothing reads it. Fire Control was removed (`pickDesignated` is a permanent no-op, L10561-10565, and `G.fireControl` is never set). Delete the six flags.
- **`amextractor`** in `busterScoreBase` (L9492). A key that does not exist (see entry 9).
- **Three hard-coded `40`s** for Dreadnought antimatter (L5263, L5265, L12280).
- **`killBy = 'particle'`** is set in `particleHit` (L5618) but the kill-style table treats `particle` and `rail` alike (L8506). Harmless, noted.
- **`antimissile`** is the strike's internal key (L8847). It reads like an interceptor. Rename to `antimatter` when seat 11 touches strikes.

## Broken or invisible

1. **Particle bolt skips re-entering enemies** (`particleHit`, L5618) while the cannon still targets them (L5006). Fires and misses. Fix: entry 11.
2. **Plasma Turret text "self-steering bolts"** (L4062). The bolt is dead straight with a proximity fuse (L5528, L11200).
3. **Laser Tower text "reaches the mesosphere"** (L4060). Code is `ceil .67`, the stratosphere top, lower than the beam class (L5126, .62).
4. **Superconductor text "radars, lasers"** (L4081). Only `elec` *units* are discounted (L4469). Radar and Laser Tower are buildings; Warden and Solaris are not flagged.
5. **Plasma text "your whole conventional line"** (L4134). Eight unit keys and the Bunker.
6. **Antimatter's hover shows only "-10 unrest"** (L13358). The code also cuts the stability ceiling by 10 for good (`dangCap`, L5340).
7. **The Antimatter Extractor is never hunted** (L9492, wrong key). It scores 12, not 92.
8. **Dreadnought "deletes anything in one hit"** (L3911). About 579 per shot against 950 to 1,700 boss hp.
9. **Particle Cannon "punches through anything"** (L4033). Kinetic is x.5 against armour class cold (L5786).
10. **The damage families and heat are not written anywhere the player reads** (see 19 and 20).
11. **Silent discount floors** on research (30%, L5296) and units (10%, L4470).

## Missed chains

- **Energy to the Walls.** The three Walls (Prism, Aurora, Basalt, L7741-7749) answer laser, plasma and kinetic. The research tree never says "if you mass one, the Fleet sends the counter". Name it on the nodes. That makes the invasion plan legible, one of the President's listed flaws.
- **Heat to the Particle Cannon.** The loop (laser primes, kinetic finishes) is the best chain in the domain and is invisible. A HEAT bar on enemies and one manual page fix it.
- **Antimatter to energy buildings.** Antimatter feeds only the Dreadnought and two strikes. Node 3 above makes it a real sink and meets flaw #6 (strategic resources barely used). Uranium is already a gate on Mind-Forge; Rare Earth is a gate on the research and gives -15% on space units (L4440). Antimatter should reach the ground.
- **Superconductor to Power.** There is no Power Grid. Energy weapons draw no power while the Power Plant only makes IC (+7). Parliament bill 15 (Power Grid) is the hook; I am not re-proposing it.
- **Particle Cannon and the Orbital Gun.** The Particle Cannon beats the Orbital Gun at the same tier today. The in-flight v4.17 monumental Orbital Gun and the Long Gun should be sized against a 29 DPS, 1600-range hitscan, not against the old 13 DPS rail.
- **v4.18 hooks.** Strikes will cost no stability, so the Antimatter Strike becomes IC plus antimatter: one more reason to build extractors. Stability Armour and the Dread meter should say whether `dangCap` still stacks, since Antimatter is the line's only permanent cap cost.
- **Antimatter to the Fleet.** The Whistler and the flagship use antimatter weapons (L10848, L10853). The player's antimatter and the enemy's share a name and a colour; fine for lore, and a Wall for the antimatter family would complete the pair.

---

## The Keeper's top 5

1. **Fix the Particle Cannon blank-fire** (entry 11, L5618). A weapon that targets what it cannot hurt is a bug, and it hits the best anti-orbital building in the game at the Fleet's most vulnerable moment.
2. **Make the damage-family triangle readable.** Add heat and the matrix to the node and building text, a manual page, and a heat bar on enemies; lift Laser Tower to about 20 DPS with a +20% laser-family bonus on Directed Energy. This is the line's identity and it is hidden.
3. **Rework Antimatter into a real chain.** Overcharge for nearby energy buildings from the antimatter bank, a 600 cap, a visible permanent cap cost on the hover, and a sixth Wall for the antimatter family so the buff has an answer.
4. **Fix the Antimatter Extractor's targeting key** (`amextractor` to `antimatterex`, L9492) and move the 40-antimatter cost into the unit def. Cheap, certain, and it gives the Fleet its answer to the whole economy.
5. **Make Superconductor and the Plasma text true.** Flag Warden and Solaris as `elec`, discount `elec` DEF buildings, show the discount floor; add the Plasma Mammoth rung; rewrite the six wrong descriptions (Plasma Turret, Laser Tower, Superconductor, Plasma node, Dreadnought, Particle Cannon).
