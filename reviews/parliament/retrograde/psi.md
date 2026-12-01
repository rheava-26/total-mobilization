# Seat 6: `psi` — Keeper's paper

*Keeper of the Psionics seat. All line numbers are `title.html` on this branch (14,804 lines).*

I keep the branch that is meant to be the strangest and most frightening thing the player can build. Four research nodes remain (Hive Mind was cut, line 4152), one support building, two units, one superweapon, and a Tractor Beam that lives under Telekinesis. The state of it is split. The tree is sparse and mostly stat sticks. The units are plain plasma with a purple coat of paint. Yet the one dangerous lever, Shapeshifters plus the Mind-Forge, is where the President's old precedent ("you literally could not lose with them") still lives. My recommendation is to keep the power, make the branch look and play like psionics, and give it the enemy answers that the roadmap already asked for and nobody built.

Key fact I verified first: **the "psionic" damage family barely exists on the player side.** `DMG_MATRIX` (5785) has no `psionic` row; it is x1 (comment at 5785, alias at 5793). Psi-Troopers, the Pylon and Shapeshifters all fire `weapon: 'plasma'` (3908-3910), and `KB_FAM.plasma = 'plasma'` (5792). Only the Mind-Forge column (8186) and the Tractor Beam (10531) deal `'psionic'` damage. So the three "psi" units are matrix-plasma: x0.35 against shields, x1.8 against armour and mirror hulls. They are psionic in art and name only.

---

## THE AUDIT

### Research nodes

**1. Psionic Studies (`psistudies`, line 4149)** — Cost 70, 14s, unrest/permanent cap hit `sc 5`. Gives `mult.stab +.15`, `mult.rof +.08`, `inf +4`, and unlocks the Psionic Relay.
- **Verdict: REWORK.**
- **Why:** The description promises "+stability", but it is a net loss. `+.15` stab mult is `.15 × 30 = +4.5` cap (8128), and `sc 5` is a permanent `G.dangCap` of 5 (5340). Net cap: -0.5 before you build a single Relay, which then costs 2 more each (4065, `stab -0.143 × 14`, 13289). The +4 influence is the real prize, and it is the same +4 for every player who touches the branch.
- **Change:** Make the first node the entry to a real mechanic, not a stat sheet. Keep +4 influence and +8% fire rate. Replace the stability plus with a visible psionic identity: unlock the **Psionic Network** (see Missed chains): every Relay within 280 px of another links, and a linked chain shares the best fire-rate aura along it. Keep `sc 5`. Fix the text so it no longer claims +stability (the cap is a wash).
- **Enemy answer:** The fleet already has EMP blackout (7392 `empMul`). Relays resist it. Make the answer a "Static Storm" decoy wave that jams un-linked Relays. Details in Missed chains.

**2. Telekinesis (`telekinesis`, line 4150)** — Cost 170, 22s, `sc 8`, needs a standing Psionic Relay (`bReq`). Gives +25% range, +15% fire rate, +60% construction speed, +10 army cap. Unlocks the Pylon and the Tractor Beam.
- **Verdict: KEEP, with a text fix.**
- **Why:** This is the real middle of the tree and it is generous. +60% build speed is large and unusual. The Relay `bReq` gate is the only place the Relay is mandatory, so the building is not dead weight. It also is a half of the Mind-Forge gate (8848).
- **Note:** The roadmap flagged this node (and Applied Psionics) swapping places (line 511 changelog). Cost 170 at tier 2, 300 at tier 3 is consistent now.

**3. Applied Psionics (`psionics`, line 4151)** — Cost 300, 30s, `sc 10`. +15% fire rate, +12% range, unlocks Psi-Troopers.
- **Verdict: UPGRADE.**
- **Why:** Ten points of permanent stability cap, 300 influence, for a stat bump and one squad unit. That is the worst price-for-payoff in the branch, and it sits under the Shapeshifters node.
- **Change:** Add the **Dangersense** rule: every Psi-Trooper and Pylon is immune to "surprise" damage. Concretely, the first hit of each enemy volley on a psi unit does 0 damage once every 6 seconds per unit (a standing, automatic dodge, no clicks). Numbers: 6s cooldown, applies to direct fire only, not area, not strikes.
- **Enemy answer:** Area weapons and the Earthbreaker seismic press ignore it; so does the whole bombardment plan. That is the specialised counter the tenet asks for.

**4. Shapeshifters (`shapeshifter`, line 4153)** — Cost 360, 36s, `sc 12`. Needs Applied Psionics + Biotech + Nanotech. +15% armour, +15% damage, `allRegen` and `infFast` for ALL units.
- **Verdict: REWORK (split the global buffs off the unit).**
- **Why:** This node is the strongest single lever in the game. `G.allRegen` (9952) heals every unit 4.5% max HP per second; the ROADMAP calls it "OP today" (line 699). `infFast` makes every ground unit 1.6x faster (4877, 9965). The unit is gated behind three branches, but the buffs hit the whole army, including units from other trees. Roadmap line 824 records the old playtest: Shapeshifters were 77% of the army, zero lost, 213:1 damage ratio. They are now on the army cap (v3.91.1 and `crewed:true`, 3910, 5173), which is good, but the global regen still removes the whole attrition game for every tree.
- **Change:** Keep +15% armour and damage. Move regen to a cost: `allRegen` heals 4.5%/s ONLY for units standing inside a Relay aura (r 280) or Nanite Foundry aura. Everyone else gets 1.5%/s. Keep `infFast` for ground units, but make it 1.3x outside aura. That keeps the fantasy ("my army heals itself") and demands an actual Relay carpet, which is volume, not micromanagement.
- **Enemy answer:** The enemy's plasma Pelter and Earthbreaker already out-damage 1.5%/s regen; add heat-spall (matrix `HEAT_SPALL_AT`, 5791) to the autofleet so that plasma-armoured shifters take burst damage. No new unit needed.

### Units

**5. Psi-Troopers (`psitrooper`, line 3908)** — 150 IC, 10 MP, 90 HP, armour 5, range 520, 44 dmg / 2.2s, hitscan plasma, squad of 3, `ceil: 0`, point defence.
- **Verdict: REWORK.**
- **Why:** They are described as "Mind-warriors hurling psychic plasma at any altitude" (3908). Code agrees: `ceil: 0` means unlimited reach (`weaponCeil`, 5120-5122 returns the explicit value). That means a 150 IC infantry squad out-reaches every other ground gun in the game and shoots orbital re-entries. The roadmap flagged this exact thing: "psi units reach orbit cheap, 73% of kills were ground, altitude puzzle switched OFF" (824). It remains unbuilt. Interception is also inherited from them (`canIntercept`, roadmap 787-789).
- **Change:** Give them a real psi identity and a real altitude answer. Set `ceil: .62` (mesosphere, the same as every other plasma weapon, 5126) and add a standing **Psi Lash**: one bolt per 8s at any altitude, 3x damage (132). Everything else stays at mesosphere. Keep the point-defence role (they should still catch busters and rods that fall through the mesosphere). Keep cost.
- **Enemy answer:** The orbital fleet keeps its exosphere privacy from them. The player keeps spaceborne kills through the Lash and railguns. This restores the altitude puzzle without a cap or a nerf to the number you can field.
- **Tenet check:** It removes one reach, adds one burst. That is a nerf in the sense of reach, and I flag it honestly. The proof is roadmap line 824 (report_6) and the Matrix: with `ceil 0` plus plasma x1.8 against armour, these squads out-range and out-damage the unit type that was built to do it.

**6. Telekinetic Pylon (`psibeam`, line 3909)** — 560 IC, 14 MP, 300 HP, armour 6, range 1150, 154 dmg / 4.4s (35 dps), hitscan plasma, `ceil: 0`, immobile, `wt: 5`.
- **Verdict: UPGRADE.**
- **Why:** It is called a superweapon ("Tears fleets apart") but is the weakest per-IC damage dealer in the branch. 35 dps for 560 IC; a Psi-Trooper squad of 3 does about 60 dps for 150 IC (3908, grp 3). It needs `ceil: 0` to matter, and that is the very property I would remove from the Troopers. The 26-pylon winning run (roadmap 837) says players do build them, mostly for the range.
- **Change:** Make the Pylon the one psi thing that really reaches the exosphere, so the Trooper can stay in the mesosphere. Three upgrades: damage 154 to 260 (59 dps), a shared **Focus Beam** (every Pylon within 600 px stacks its target's damage taken by +10%, additive, max +60%, not multiplicative), and a "linked" status from the Relay Network. Keep 560 IC.
- **Enemy answer:** It is a fixed, loud, 300 HP tower. The fleet already hunts DEF targets with bunker-busters (Phase 1). A Focus-Beam grid is a prime decoy target: that is the answer, and it is the same one aura-stacking already faces.

**7. Shapeshifter (`shifter`, line 3910)** — 300 IC, 6 MP, 260 HP, armour 14, range 560, 75 dmg / 1.98s, plasma, `latch: true`, crewed.
- **Verdict: KEEP (mechanic) + REWORK (range).**
- **Why:** The latch ("The Undercut", 9877-9892: dive 8x speed, ride 12s, host takes +15% from every source via `_mark`, 5801) is the best-designed piece of the branch. It is automatic, volume-scaling, and it has counterplay (area weapons burn latched shifters off). The problem is the same as above: the Shapeshifter keeps full plasma reach into the mesosphere at 560 px (3910 text). Roadmap canon says they should be short-range ("turn INTO a gun") (824).
- **Change:** Cut range 560 to 320 and give the latch hit a **Meld** bonus: while latched, their dmg is x1.5 on the host. That makes them a close-in armour breaker, which is what armour 14 and `latch` already say they are.
- **Enemy answer:** They must close the distance, so the enemy's fast flankers and the Leviathan's siege range are the answer.

### Buildings

**8. Psionic Relay (`psionicrelay`, line 4065)** — 180 IC, 60 MP, 160 HP. Aura: fire rate x1.18, range x1.08, r 280. Costs 2 stability cap each (`stab -0.143`) and 2 influence/s (`inf -2`). Resists EMP (`empMul`, 7400: floors the blackout multiplier at .85).
- **Verdict: UPGRADE.**
- **Why:** The description says "mind-static lowers your stability cap". That is honest. But the building is a worse radar: an equal Radar already gives range, and a Relay's +18% fire rate is additive with every other aura (v3.90.0: auras ADD, line 529). It is also only truly required for Telekinesis. The "cost" is real, but the reward is small.
- **Change:** Add the Network: Relays within 600 px of each other link into one chain. A chain of N Relays gives each member +5% fire rate and +1 point of aura radius per link (cap none; this is a power-fantasy mass play: 20 Relays = +100% fire rate). Upkeep scales per Relay, so the cost keeps up. Add a visible link line between Relays so the player can see the network.
- **Enemy answer:** The fleet's "Psionic Static" decoys (new, cheap): a decoy that lands inside a chain and breaks the link for 20 seconds. Cheap to counter by volume (build more Relays).

**9. Tractor Beam (`tractorbeam`, line 4084)** — 320 IC, 70 MP, 240 HP, armour 6, range 1400, charge 100. Drags the highest airborne enemy down at 150 px/s and does `psionic` damage once it passes the stratosphere; swats incoming ordnance, spending charge (10522-10540).
- **Verdict: KEEP.**
- **Why:** The designer said it directly: "tractor beams ripping ships from orbit (awesome, keep)" (roadmap 832) and "SO strong" (837). It has a real cost (a charge meter, 18/s per swatted projectile), automatic targeting, and a counter (it is useless against low targets, and it ignores boss-class hulls only because it targets reentry-excluded units). Do not touch.
- **Note:** Its description says it "drags the highest orbital enemies down". Code skips `e.reentry` and targets with `e.y < TROPO_Y()` (10531-ish: `if (e.reentry || e.y >= TROPO_Y()) continue`). Re-entering enemies are not targeted. Fix the text: "highest airborne enemies that have finished re-entry".

### Strike (touches this seat, owned by `strikes`)

**10. Mind-Forge (`psilance`, line 8848, `firePsiLance` 9576)** — 90 IC, 24 stability, 12s cooldown, 200 antimatter and a uranium deposit. Column r 120, 2.5s, 3000 dps psionic, airborne targets get `mfSlam` (8185, 10737).
- **Verdict: KEEP (no number change), but ADD an enemy answer.**
- **Why:** It is the heaviest real thing in the game and it is hard to get. It costs three of the hardest unlocks. v3.90.0 already made it rationed (line 529). I will not nerf it. The roadmap (824, pillar F) noted zero counterplay: the fleet intercepts tungsten rods but not the lance.
- **Change:** An **Orbital Laser Grid** wave (enemy, from the existing orbital phase): when a Mind-Forge fires, any carrier in range of the column gets a 4s reaction and drops a "mirror screen" decoy that cuts the column radius to 70 px at its edge. Rare, telegraphed. That is the enemy answer; the player buff stays.

---

## DEAD WEIGHT

- **Hive Mind and its `hivemind` references.** The node is gone (comment at 4152) but the research tree still carries the cost note in the old design, and `shapeshifter`'s `pre` list is the only place the combo mechanic survives. Grep shows no live `hivemind` key; the comment alone remains. Safe to delete the comment, keep the roadmap record.
- **The "Persuade them to stay" event choice (line 1149).** It lives in `EVENTS`, which is dormant (`EVENTS_LIVE = false`, line ~1170). It will never be shown. Either ship the decision layer or cut psionics' only event hook.
- **`EVT1.psionicsCapLoss: 6` (1134).** Same dormant system. Dead until `EVENTS_LIVE` flips.
- **`FS_SRC.psibeam` and `FIRST_SIGHT sw:psibeam` (12490-12491).** These are live (first-sight card). Not dead; mention only because the card text should be rechecked when the Pylon is reworked.

## BROKEN OR INVISIBLE

- **Psionic Studies says "+stability" but the cap goes down.** `+.15 × 30 = +4.5` against `dangCap 5` (8128, 5340). The player sees "+stability" in the node text (4149) and a "-5% max stability" line in the detail panel (13384). Net -0.5. A player reading the node would expect the opposite.
- **"Psionic" damage is invisible.** The `psionic` family exists in `FAM_ALIAS` (5793) and the Matrix comment (5785), but none of the three psi units use it. They fire `plasma`. Shields stop them (x0.35, 5786-5790) and armour hurts (x1.8). The tree's own name promises damage nothing resists, and it delivers the opposite against shields.
- **Tractor Beam text vs code.** Description: drags the "highest orbital enemies down" (4084). Code skips enemies in `reentry` (10531 area). Fix the text.
- **Relay "resists EMP" is not in its description.** Code floors the blackout multiplier at .85 in a Relay's 280 px aura (7400). The ds string (4065) never says so. A player only discovers it by losing a grid.
- **Shapeshifter text vs reach.** The ds (3910) says "Keeps its plasma's reach into the mesosphere", which is true (weaponCeil, 5126), but the roadmap canon says short-range (824). Text is honest, canon is not honoured.
- **Node text "Unlocks the Tractor Beam" is under Telekinesis only.** The Tractor Beam `req: 'telekinesis'` (4084). Fine.
- **Psi-Troopers "pluck missiles".** The ds (3908) says "Their orbital reach lets them pluck bunker-busters, rods and missiles". True via `canIntercept` plus `ceil 0`. If I move them to mesosphere, the line must change.

## MISSED CHAINS

- **Psi x Uranium.** The only chain is the Mind-Forge's `srReq: 'uranium'` (8848). The roadmap wanted uranium to have an active use (824, pillar E, Electralumikinetics). Still unbuilt. A uranium-fuelled Pylon "charge shot" (store a core, fire one beam to orbit) would give uranium a second job.
- **Psi x Stability.** The branch is the one that pays for power with the stability cap, but nothing returns it. A Relay Network that gives +0.5 cap per linked Relay (beyond the first 3) would turn the cost into a lever. It is an incentive, not a cap.
- **Psi x Bio.** The Shapeshifter needs Biotech and Nanotech, but Superhuman Cadres (bio branch, `superN`, 8127) cost the same stability cap per unit (3 each) and nothing connects them. A Verdant society should boost Relay radius.
- **Psi x Defense.** Relays resist EMP but do nothing for Shield Generators. A Relay inside a dome could keep it up through blackout.
- **Psi x Enemy.** The fleet has no psionic enemy. A "Psi-Null" autofleet unit (a jammer that cuts Relay auras in a radius) would give the branch a real foe to specialise against. Without it, the branch has no counter and no tension.
- **Psi x Projects (v4.17, in flight).** Aegis of Earth pylon shield domes name "pylons"; check that this means the Telekinetic Pylon before the Pylon is reworked.

---

## THE KEEPER'S TOP 5

1. **Split Shapeshifters' global regen (line 4153, 9952).** `allRegen` heals the whole army 4.5%/s; keep it strong inside Relay and Foundry auras, weaker outside. This keeps the fantasy and gives the Relay a job.
2. **Move Psi-Troopers to the mesosphere (3908) and make the Pylon the sole psi unit that reaches orbit (3909).** Restores the altitude puzzle that 73% ground-kill data said was switched off.
3. **Build the Relay Network (4065).** Linked Relays add up, visible lines, mass-scales. Turns the cap cost into a lever and gives the branch a visible spine.
4. **Fix Psionic Studies' false promise (4149).** "+stability" is a net -0.5 cap. Rewrite and attach the Network unlock.
5. **Give the branch an enemy answer.** A Psi-Null jammer unit and an Orbital Laser Grid reaction to the Mind-Forge column (8186). Every buff above names its answer, and this is the missing foe that keeps the power fantasy honest.
