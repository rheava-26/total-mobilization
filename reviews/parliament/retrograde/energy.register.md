# Seat 3: ENERGY. The Clerk's register

*Retrograde Parliament, 2026-12-01. Sources: `brief.md`, `energy.md` (Keeper), `energy.adversary.md` (Adversary). Line numbers are `title.html` on this branch (v4.16.0), as the papers give them.*

This seat covers the energy line: the Directed Energy, Plasma, Antimatter and Particle Beam nodes, their buildings and units, and the damage-family rules that decide which enemy answers which weapon. The Keeper audited 25 items. The register holds 16 of them: 11 where the Keeper proposed a non-KEEP verdict, and 5 KEEP verdicts the Adversary prosecuted. It also holds one housekeeping bundle (2 cleanup items) and 5 missed items. The three changes that matter most are: reshape the antimatter rework into a global overcharge with no range, no new Wall and the bank kept at 300 (entry 3); fix the particle bolt that skips descending enemies, and say aloud that it is a buff against skyfall (entry 11); and fix the Antimatter Extractor's targeting key so the Fleet hunts it (entry 9). No entry touches a HELD item.

---

## Register

- [ ] **Antimatter: REWORK**
  Antimatter becomes a second ammunition for the energy buildings, and the node text states the permanent stability cost.
  - Change: While the bank holds 20 or more, each Laser Tower, Plasma Turret and Particle Cannon within 400 px of an Antimatter Extractor fires an overcharged shot one in six, at x2.5 damage, drawing 1 antimatter per shot. Show "-10 stability cap (permanent)" on the node. The Keeper proposed a sixth Wall for the antimatter family as the answer. No such Wall exists (L7741-7749).
  - Adversary: **CONTESTED.** Reject the overcharge as written. It drains the bank to its 20 floor, so Dreadnoughts (40), the Antimatter Strike (30) and Mind-Forge (200) can rarely be bought during a fight. The 400 px rule is per-building attention, which breaks the One-Button Law. An antimatter-family shot is x1 against everything (L5785), which cancels the Walls' x.35. Alternative: a global overcharge scaled by extractor count, with no range, keeping the shot's own family, and no sixth Wall. **FALSE CLAIM** on the hover: the permanent cost is already shown. `showResDetail` prints "PERMANENT: -10% max stability" for every `dang` node (L13384). Add that line to the node text (`eff`, L4135) only.

- [ ] **Particle bolt skips re-entering enemies: REWORK (bug)**
  Particle Cannon, Tempest-Pb and Sky Particle Ship stop firing at descending enemies and missing them.
  - Change: Delete `if (fr && t.reentry) continue` in `particleHit` (L5618). `acquireEnemy` (L5006) still locks a descending enemy, so the shot is wasted today.
  - Adversary: **CONTESTED** on the framing. The bug is TRUE, but the fix is a buff. `particleHit` pierces every target on its segment, so a cannon aimed at a skyfall column hits every re-entering body on the line, and the Sky Particle Ship pierces the same way. Alternative: ship the fix and call it a buff in the changelog. Keep the drop window, since bodies thicken as they fall (L10749). The ROADMAP already lists this bug (L519).

- [ ] **Antimatter Extractor: UPGRADE**
  The Fleet starts hunting Antimatter Extractors, and each one gets more hit points and clearer text.
  - Change: In `busterScoreBase` (L9492), change the key `amextractor` to `antimatterex`. The Extractor then scores 92, not the default 12. Raise hp from 110 to 220. Text: "Fragile. Makes 1.2 antimatter per second. Fuels Dreadnoughts, the Antimatter Strike and Mind-Forge, and overcharges nearby energy buildings." The Fleet's answer is the buster hunt itself.
  - Adversary: **CONTESTED** on the hp only. The key fix is TRUE and should ship. The hp doubling may do nothing, because bunker-buster damage was not checked (the spawn at L9531 was not read to its damage field). Check buster damage before raising hp. Drop "overcharges nearby" from the text unless entry 3 is kept.

- [ ] **Plasma Weapons: UPGRADE**
  The node names the unit types that really re-arm, and a Plasma Mammoth is added.
  - Change: Add a Plasma Mammoth rung: `weapon plasball`, dmg 48 to 84, rate 3.0, range 360 to 520, hp 340 to 400. Node text: "Re-arms infantry, tanks, Goliaths, Mammoths, flak, artillery and gun ships with plasma." Enemy's answer: the Aurora Ship (L7749), with a 900-point shield that plasma hits at x0.35 (L5787).
  - Adversary: **CONTESTED.** Cut the Mammoth rung. The Mammoth's shell carries triple damage against domes, fields and Walls (`br`, L5519, L10335, L11051-11052). The rung strips that and puts the Mammoth into plasma's x0.35 against the Aurora. That is a nerf labelled as an upgrade. Alternative: make a new plasma heavy as its own unit. **FALSE CLAIM** on the toast: Sky Patrol and Sky Destroyer are air-domain hulls (L3869-3870), so "ground & air" (L5343) is nearly right. The real gap is that no fixed-wing aircraft is re-armed. Use "infantry, tanks, flak, artillery, destroyers and sky-ships."

- [ ] **Superconductor Facility: REWORK**
  The Superconductor's text becomes true: Warden and Solaris get the discount, and defence electronics get a building discount.
  - Change: (a) Add `elec: true` to Warden and Solaris (UNIT_FAM, L3989). (b) DEF buildings tagged `elec` (Radar, Laser Tower, Particle Cannon, Shield Generator) cost `ic x (1 - costElec)`. (c) Show "at maximum discount" in the tooltip when the floor is reached. Enemy's answer: the Fear index reads gross IC and army value (L7522-7526), so cheaper electronics raise Fear and the Fleet grows.
  - Adversary: **CONTESTED.** Do (a) and (c). Skip (b). **FALSE CLAIM** on the count: the unit discount floors at 10% (`Math.max(.1, cm)`, L4469-4470), so the fourth facility is already dead, not the eighth. A Space Station, a Mantle Forge and a Superconductor take the Dreadnought (both `mech` and `elec`, L3989) to 82 IC. Its real cost is antimatter and lift, not IC.

- [ ] **Directed Energy: UPGRADE**
  Lasers get a 20% bonus of their own and a line in the node text about heat.
  - Change: Keep the +10% global damage. Add +20% damage to the laser family only (every `weapon: 'beam'` def). Node text: "Lasers heat their target. Heated armour takes up to 3x from kinetic fire." Enemy's answer: the Prism Frigate (L7743), which triggers when lasers are about 45% or more of damage dealt (L7553).
  - Adversary: **CONTESTED.** The beam set is wider than the Keeper lists. It also takes in the Colossus Walker (L3866) and the Superhuman Cadre (L3905), which other seats own. A support-weight laser build stays under the Prism's share and never meets its answer. Alternative: either do the Laser Tower rework (entry 5) and drop the family bonus, or give the bonus to beam buildings and air units only, and name that.

- [ ] **Laser Tower: UPGRADE**
  The Laser Tower hits harder and reaches a little higher, and its text says what its heat does.
  - Change: dmg 18 to 24, rate 1.9 s to 1.2 s (about 9.5 to 20 DPS), ceil .67 to .62. Text: "Piercing laser, 560 reach, up to the mesosphere. Heats what it hits, so kinetic fire lands harder." Enemy's answer: the Prism Frigate, as in entry 1.
  - Adversary: **CONTESTED.** The ceiling change is a buff, not a text fix. It lifts reach into the band where menders, jammers and pickets hold (L7078, L10843). Stacked with the +20% family bonus (entry 1), the tower's DPS gain is about x2.4. Alternative: do the rework and drop the family bonus. Also, beam damage fades by up to half against high targets (missed item below), so the text must say so.

- [ ] **Heat: KEEP, and surface it**
  Heat gets written into the manual, and enemies keep the glow they already show.
  - Change: Add a "Damage families" manual page with the three rows (laser, plasma, kinetic) and the heat rule. Keeper also proposed a HEAT bar on the enemy health bar when heat is 15 or more.
  - Adversary: **CONTESTED** on the bar. Skip it. It is per-enemy clutter on a screen that holds hundreds, and the four-step glow already shows heat (`heatStep` thresholds 15, 35, 60, 85; `heatStamp`; drawn at L11525). Agrees with the manual page, and says it must include that the 25% spall fires only at heat 70 or more (`HEAT_SPALL_AT`, L5791).

- [ ] **Particle Beams: UPGRADE**
  Particle Beams adds a ground rung for the Lance.
  - Change: Add Lance-Pb: `weapon particle`, dmg 70 to 105, rate 4.5, range 1000 to 1300. Enemy's answer: the Basalt Crawler (L7741), since particle damage is kinetic (L5792) and heated armour is what cracks Basalt.
  - Adversary: **CONTESTED.** A hitscan that pierces a flat ground line, with +50% damage and +30% range, is unnamed creep. Alternative: Lance-Pb at 90 damage with no range change. State the Basalt answer: kinetic does x0.5 against cold armour (L5786).

- [ ] **Antimatter Dreadnought: UPGRADE**
  The one super unit in the line gets an honest description and an enemy with its own look.
  - Change: Move its 40 antimatter cost into the def, as in housekeeping. Text: "Orbital antimatter lance. Pierces every ship on its line for 300 damage every 6 seconds. Needs 6 orbital lift, 3 rocket parts and 40 antimatter." Give the enemy Orbital Annihilator its own sprite or a tint, since both use `art: 'dreadnought'` (L7095, L3214). No enemy answer needed; this is text and art.
  - Adversary: **FALSE CLAIM** on "deletes anything in one hit." The shot does about 327 against the Annihilator, not 579. `beamHit` fades beam damage with altitude (L5617: `fade = max(.5, 1 - ((TROPO_Y - y) / TROPO_Y) x .5)`), and the Annihilator holds at `SPACE_Y x .5` (L7095), where the fade is about .56. Drop the one-hit line. The Adversary agrees with the sprite note: the enemy tint branch (L11525) applies `ENEMY_INK` only to ground enemies, so the Annihilator is drawn in default ink.

- [ ] **Antimatter bank cap: UPGRADE**
  The bank grows from 300 to 600, and a "bank full" chip shows when it is full.
  - Change: Raise the cap from 300 to 600 (L8106). Add a "bank full" chip to the HUD. The cost is income only. The Keeper named no enemy answer for this buff.
  - Adversary: **CONTESTED.** Keep the cap at 300. At 600 the bank buys three Mind-Forges (200 each, 12 s cooldown, L8848), and its own text says "Can't be spammed." A cap of 300 holds one Forge plus a Dreadnought. Raising it buffs the apex strike with no answer. The "bank full" chip is fine on its own.

- [ ] **Plasma Bastion Works: KEEP**
  Nothing changes for the player, except the tier text is corrected.
  - Change: Add one line that the tier is global, not per city. Keeper's proposed wording: "the tier is per city, not per building."
  - Adversary: **CONTESTED** (REWORK). **FALSE CLAIM** on "per city": `bDef = Math.max(bDef, b.d.bDef)` (L8103) makes the tier global (`G.bDefTier`), so one Bastion upgrades every city and a second adds nothing. Alternative: each Bastion beyond the first adds one plasma battery to every city, and the BDEF tier 2 fire rate rises by x(1 + .25 per extra Bastion) (L10457). City defence holds a line against skyfall, so no new enemy is needed.

- [ ] **Plasma Turret: KEEP**
  The Turret's text is rewritten to say it bursts near targets and reaches the thermosphere.
  - Change: Text: "Fast plasma bolts that burst near their target. 640 reach, up to the thermosphere. Strong against armour." Add one manual line that the Turret reaches higher than other plasma.
  - Adversary: **FALSE CLAIM** on "best DPS per IC on the DEF list." The plasma-armed Bunker (L10554-10558) does 18 x 1.6 / .66 = 43.6 DPS for 110 IC, or 0.40 per IC. The Turret does 75 / 1.32 = 56.8 DPS for 220 IC, or 0.26 per IC. Sell its reach and 260 hp, not its DPS. The Adversary agrees with the text rewrite.

- [ ] **Particle re-arm: Sky Particle Ship: KEEP**
  The Sky Particle Ship's upgrade stops losing DPS to the base ship.
  - Change: Sky Particle Ship dmg 405 to 480. The base ship does 320 / 3.0 = 106.7 DPS (L3872). The upgrade does 405 / 4.5 = 90 DPS (L3961), which is 16% less. The change restores parity and adds nothing. No enemy answer needed.
  - Adversary: **CONTESTED** (the KEEP verdict). The Keeper called the rung a KEEP, but it loses DPS. Alternative: dmg 480, as above. The Adversary calls this a restoration, not a buff.

- [ ] **Mind-Forge: KEEP**
  Nothing changes. Mind-Forge stays the place where the antimatter line and the psi line meet.
  - Change: None. Keep the text "uses 200 of your bank."
  - Adversary: **FALSE CLAIM** on "the only place uranium is a hard gate." Uranium Enrichment carries `srReq: 'uranium'` (L4069) and gates the nukes and the MIRV. The chain claim stands; the word "only" does not.

---

## Housekeeping

- [ ] **Energy cleanup bundle: approve all (no change to play)**
  - Delete the six `manual: true` flags on Laser Tower (L4060), Particle Cannon (L4033), Orbital Gun (L4034), Bunker (L4023), Microrocket Battery (L4029) and Mass-Driver Railway (L4076). Nothing reads them.
  - Move the Dreadnought's 40 antimatter into `amCost: 40` on the def, and read it in place of the three hard-coded 40s at L5263, L5265 and L12280. Agreed by the Adversary.

---

## Missed items

- [ ] Add a line to every laser and beam description that the weapon loses up to half its damage against high targets (`beamHit`, L5617). The Keeper's laser numbers ignore this fade.
- [ ] Fix the dead keys `ugairwing` and `spacecenter` in `busterScoreBase` (L9492). The real keys are `airwing` (L4083) and `spaceport` (L4014). Cross-seat with space and airsea. This changes targeting, so it is not in the cleanup bundle.
- [ ] Note the beam and plasma family spread. Colossus and Superhuman use `weapon: 'beam'` (L3866, L3905). Psi-Troopers, the Telekinetic Pylon and Shapeshifters use `weapon: 'plasma'` (L3908-3910), so the Plasma +18% reaches them. Seats 4 and 6 to confirm.
- [ ] Write the heat spall threshold on the manual page: the 25% splash fires only at heat 70 or more (`HEAT_SPALL_AT`, L5791).
- [ ] Heat does not show on re-entering enemies (`!e.reentry`, L11525). Re-entry is the window the Particle Cannon uses, so the "laser primes, particle finishes" chain cannot be read there.
