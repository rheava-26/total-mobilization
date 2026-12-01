# Seat 3: ENERGY. The Adversary's paper

*Retrograde Parliament, 2026-12-01. I attack the Keeper's paper (`energy.md`). Every line number below is `title.html` on this branch, and I re-read each one. Where the Keeper is right I say so in one line and move on.*

## Verdict in brief

The Keeper's two certain bugs are real: the Particle Cannon blank-fire and the `amextractor` key. But the paper has four false facts, two of them load-bearing. It also proposes three buffs with no working enemy answer, and one rung (the Plasma Mammoth) that would wreck the unit it touches. It missed the beam altitude fade, which changes every laser number in the paper.

---

## 1. Fact-check

### Confirmed true (checked, no change needed)

- **Particle Cannon blank-fire.** `particleHit` (L5618) opens its loop with `if (fr && t.reentry) continue`. `acquireEnemy` (L5006) has no re-entry filter, and the building fire path (L10558) passes none. So the cannon locks a descending enemy and the bolt skips it. `beamHit` (L5617) has no such skip, and the re-entry comment (L10749) says railguns and lasers are meant to whittle the plunge. **TRUE.** Two caveats below, under "Test the tenet".
- **`amextractor` key.** `busterScoreBase` (L9492) tests `k === 'amextractor'`. The real key is `antimatterex` (L4072, and the art key at L3745). Nothing else in the file uses `amextractor`. The extractor falls through to the default 12. **TRUE.** The Keeper missed that the same function has two more dead keys (see section 5).
- `manual: true` is read by nothing (a grep of `.manual` finds no reader; six defs carry it). **TRUE.**
- The Dreadnought's 40 antimatter is typed in three places (L5263, L5265, L12280). **TRUE.**
- Laser Tower `ceil .67` against the beam class `.62` (L4060, L5126). **TRUE.** The comment at L5126 even says lasers go "through the mesosphere."
- Plasma bolt is dead straight with a proximity fuse (L5528, L11200). **TRUE.** "Self-steering" is false text.
- Plasma DPS gains: tank +51%, flak +122% (L3797, L3799, L3933, L3937). **TRUE.**
- Research costs after the 1.6 multiplier (L4167): 88 / 240 / 480 / 544. **TRUE.**
- Antimatter cap 300 and per-extractor 1.2/s (L8106, L4072). **TRUE.**

### FALSE, with the real line

1. **"Antimatter's price is hidden; the hover shows only '-10 unrest' (L13358)." FALSE.** The hover chip is only the unrest preview. The same hover opens `showResDetail` after 280 ms, and it prints `⚠ PERMANENT: −10% max stability` for every `dang` node (L13384). The comment there says the Faustian cost is "shown separately from the recoverable Unrest stat." The permanent cap loss is already on screen. This removes item 6 of "Broken or invisible" and the "show the permanent cap loss" half of the Keeper's node 3 change. The node text (`eff`, L4135) does not mention it, so one line in `eff` is fair. That is a small tweak, not a rework driver.
2. **Entry 6: Plasma Turret has the "best DPS per IC on the DEF list." FALSE.** The plasma-armed Bunker (L10554-10558: damage x1.6, range x1.5) does 18 x 1.6 / .66 = 43.6 DPS for 110 IC, which is 0.40 per IC. The Turret does 75 / 1.32 = 56.8 DPS for 220 IC, which is 0.26 per IC. Once Plasma Weapons is researched the Bunker beats the Turret on cost efficiency. The Turret's real niche is reach: `ceil .56` (thermosphere) against the plasma Bunker's `.62`, plus 260 hp. The text should sell that and drop the "out-hit guns" line.
3. **Entry 24: Mind-Forge is "the only place the uranium resource is a hard gate." FALSE.** Uranium Enrichment carries `srReq: 'uranium'` (L4069), and that building gates nukes and MIRV. The chain claim still holds, but it is not unique.
4. **Entry 7: Bastion tier is "per city, not per building." FALSE.** `bDef = Math.max(bDef, b.d.bDef)` (L8103) makes it one global tier, stored as `G.bDefTier`. One Plasma Bastion Works upgrades every city. A second one does nothing. See the prosecution in section 3.
5. **Entry 2: change the toast to "ground and sea units." FALSE as written.** The Keeper's own entry 16 lists Sky Patrol and Sky Destroyer as re-armed. Those are `domain: 'air'` hulls (L3869, L3870). So "ground & air" (L5343) is nearly right. What is wrong is that no fixed-wing aircraft is re-armed. Correct text: "infantry, tanks, flak, artillery, destroyers and sky-ships."
6. **Entry 8: "the 8th facility does nothing."** Wrong count. A facility gives -30% on elec units, and `unitCost` floors the multiplier at 10% (L4469-4470, `Math.max(.1, cm)`). So the 4th facility is already dead, and a Space Station or Mantle Forge brings the floor in sooner. Research floors at 30% of base (L5296), so about 7 facilities, fewer with Research Labs.
7. **Entry 12: Warden is used in "two Allied packages."** Three: the air wing, the interceptor screen and the bomber wing (L9126-9139). Minor.
8. **Entry 14: "~579 per shot."** Ignores the altitude fade in `beamHit` (L5617): `fade = max(.5, 1 - ((TROPO_Y - y) / TROPO_Y) x .5)`. Against the Annihilator, which holds at `SPACE_Y x .5` (L7095), fade is about .56, so the Dreadnought lands about 327 per shot, not 579. See section 5.
9. **Opening and Missed chains: "three Walls (Prism, Aurora, Basalt)."** Five are registered (L7741-7749): Basalt, Prism, Bastion, Thornback, Aurora. The Keeper's "sixth Wall" count is right, the opening is not.
10. **Entry 20: heat is invisible and needs a HEAT bar.** There is already a four-step glow on every hot enemy (`heatStep` thresholds 15 / 35 / 60 / 85, `heatStamp`, drawn at L11525). Only re-entering enemies and extreme LOD skip it. The real gap is the text, not a bar.
11. **Line slips (no change of fact).** Laser is row L5787, plasma L5788 (the Keeper cites L5786-5788 shifted by one). The Annihilator's "own sprite" claim: the enemy tint branch at L11525 only applies `ENEMY_INK` to ground enemies, so an orbital Annihilator is drawn in default ink. The Keeper's "did not confirm" is fair.

---

## 2. Defend: things the Keeper would cut or hurt that the President may love

The Keeper CUTs nothing, so I defend three things the proposals would damage.

- **The Mammoth is the Walls' breaker, and "Plasma Mammoth" removes that (entry 2).** The Mammoth's shell carries `br` (L5519, L10335, L11051-11052): triple damage against domes, fields and Walls. Its text says so (L3806). A `plasball` rung drops `br`, and plasma does x.35 against the Aurora's shield (L5788). The player who researches Plasma Weapons would find the Mammoth worse at its one job. That is a nerf wearing an UPGRADE label. **Verdict: CUT the rung.** If the President wants a plasma heavy, make a new unit, not a re-arm of the breaker. The proposed +75% damage and +44% range would also be the largest rung in the ladder.
- **`antimissile` (the Antimatter Strike key).** The Keeper hints at a rename "when seat 11 touches strikes." The key appears in four places (L8847, L8883, L9017, plus the comment at L5401). It is safe, but there is no gain. **Leave it, comment is already there.**
- **The Plasma Turret.** Not the item, the niche. It is the only plasma emplacement that reaches the thermosphere and it is one of the few that can burst on a re-entering target (L11205 comment). Keep it, and write that.

---

## 3. Prosecute: KEEPs that are stale, invisible or break the One-Button Law

- **Entry 7, Plasma Bastion Works: KEEP is wrong. REWORK.** It is a one-and-done purchase: the second works adds nothing (L8103). The One-Button Law says everything scales with volume. Change: each Bastion beyond the first adds one plasma battery to every city (BDEF tier 2 fire rate x(1 + .25 per extra works), L10457). City defence only holds a line, and it answers skyfall, so no new enemy is needed.
- **Entry 17, Particle re-arms: KEEP is wrong for the Sky Railgun Ship.** The base rail does 320 / 3.0 = 106.7 DPS (L3872). The "Sky Particle Ship" rung does 405 / 4.5 = 90 DPS (L3961). That is a **-16% DPS** "upgrade." The Battlecruiser is fine (90 / 4.5 = 20, to 115 / 4.5 = 25.6). Fix: Sky Particle Ship `dmg 480` for parity. That restores, it does not add.
- **Entry 21, global damage: KEEP stands, but the Keeper's own plan adds a second layer.** The line already gives +93% (L4133-4158). Adding "+20% laser only" and "x2.5 overcharge" on top is the thing the tenet warns about. See section 4.
- **Entry 22, antimatter bank to 600: oppose.** A storage cap is not the "stacking cap" the tenet bans (manpower caps at 900, influence at 600, parts at 60). The real effect of 600: three banked Mind-Forges (200 each, 12 s cooldown, L8848). Its own text says "Can't be spammed." The cap of 300 holds one Forge plus a Dreadnought. That is a buff to the apex strike with no answer. **Keep 300**; show a "bank full" chip if wanted.
- **Entry 19 and 20, "surface it":** agreed, but as text and one manual page. Skip the enemy HEAT bar: it is per-enemy clutter on a screen that holds hundreds, and the glow already exists.
- **Entry 10 / 17, particle weapons on the Line.** The Keeper never counts what `particleHit` does on a one-dimensional ground: it pierces everything on the segment. Ground enemies are nearly collinear. See the Lance rung below.

---

## 4. Test the tenet: power creep and nerfs in disguise

1. **Directed Energy +20% to the laser family (node 1) plus Laser Tower x2.1 DPS plus reach to .62.** Together the tower goes from about 9.5 to about 20 DPS, then x1.2 more, and its ceiling rises. The "weapon: 'beam'" set is bigger than the Keeper lists. It also includes the **Colossus Walker** (L3866) and the **Superhuman Cadre** (L3905), both owned by other seats. Any player who takes Superhumans gets +20% beam damage from a 88-influence root node. The named answer, the Prism, only arrives when lasers are at least 43-45% of all damage dealt (L7551-7553, `need .6`). A support-weight laser use never trips it. **Verdict: pick one.** Do the Tower rework (24 dmg / 1.2 s, ceil .62) and the text, and drop the family bonus, or give the bonus to beam *buildings and air units* only and name that.
2. **Antimatter overcharge (node 3). Reject as written.** Four faults:
   - **It starves the chain it claims to build.** The Keeper's rule runs "while the bank holds 20 or more." A hundred energy buildings firing every 1.2-4.5 s would draw the bank to the 20 floor and hold it there. Dreadnoughts need 40, the Antimatter Strike 30, Mind-Forge 200 (L5263, L8847, L8848). During a fight none of them could ever be bought. The only protected "chain" in the line (Mind-Forge) would be dead.
   - **It breaks the Walls.** The Keeper never says what damage family an overcharged shot has. If it is `antimatter`, it is x1 against everything (L5785 comment: "antimatter ... x1"), which cancels the Prism's x.35 and the Aurora's x.35. If it stays laser or plasma, the existing Walls already answer it and no sixth Wall is needed. **Keep the original family and drop the sixth Wall.** It also removes the dependency on seat 12.
   - **The 400 px rule is per-building attention.** It forces the player to cluster energy emplacements around a 110-hp building. That is the One-Button Law failing. Make it global: overcharge chance scales with the extractor count, no range.
   - **The Keeper's own admission** ("none exists today ... without it the overcharge is power creep") is a reason not to ship it, not a reason to ship it plus a favour from another seat.
3. **Particle bolt fix (entry 11) is a buff, not a pure fix.** Deleting the skip is right, but `particleHit` pierces every target on the segment. After the fix a Particle Cannon aimed at a skyfall column hits every re-entering body on the line, and the Sky Particle Ship's 405 pierces the same way. That is a big gain against the Fleet's slowest phase, so it belongs in the changelog as a buff. The enemy's answer is the window itself: bodies drop fast once they thicken (L10749). Accept, but say it out loud. (The ROADMAP already lists this bug at L519, so it is known.)
4. **Lance-Pb rung (node 4): unnamed creep on the Line.** 70 to 105 damage (+50%), range 1000 to 1300 (+30%), and the weapon changes from a first-hit `rail` projectile to a hitscan that pierces everything on a flat line. A mass of ground landers is the best target in the game for that. The Lance also needs a Steel deposit (`srReq: 'steel'`, L3803), which helps. **Verdict:** if kept, 90 dmg and no range change, and state the Basalt answer (kinetic dominance, cold armour x.5, L5786).
5. **Superconductor building discount (entry 8b): creep with no ceiling.** Radar, Laser Tower, Particle Cannon and Shield Generator at -30% per facility floors at 10% after three facilities. Three facilities (780 IC) would turn a 440 IC Particle Cannon into about 44 IC. The Fear index counts `d.ic` list price (L7522-7526, `fearArmyValue`), so Fear still grows, but that is the only answer and it is generic. Also, the Dreadnought is both `mech` and `elec` (L3989): with a Space Station (-30%), one Mantle Forge (-30%) and one Superconductor (-30%), it hits the floor at 82 IC. The Keeper's line "its cost is real" depends on antimatter and lift, not IC. **Verdict:** do (a) (flag Warden and Solaris `elec`) and (c) (show the floor), skip (b). The text fix is enough.
6. **Extractor hp 110 to 220 plus the key fix.** The key fix is right. The hp is a paired buff, but I could not confirm bunker-buster damage (the spawn at L9531 was not read to the damage field), so doubling the hp may do nothing. **Check buster damage before shipping the hp bump.**
7. **Laser Tower ceiling .67 to .62.** It is a reach gain of five points of world height, into the band where menders, jammers and pickets hold (L7078, L10843). It is fine, but it is a buff the Keeper presents as a text fix.

---

## 5. What the Keeper missed

1. **Beam altitude fade (`beamHit`, L5617).** Every `beam` and `plasma` weapon (Laser Tower, Warden, Solaris, Halo, Orbital Frigate, Colossus, Superhuman, Dreadnought) loses up to half its damage against high targets: `fade = max(.5, 1 - (TROPO_Y - y) / TROPO_Y x .5)`. The Keeper's laser DPS numbers and the "579 per shot" Dreadnought claim ignore it. The in-game text says nothing about it. It is also why "lasers can't punch into orbit" is half true. It needs a line in every laser description or a rethink. The Keeper's changes (Laser Tower +100% DPS) matter less against a high target than the paper says.
2. **Two more dead keys beside `amextractor`** in the same function (L9492): `ugairwing` (real key `airwing`, L4083) and `spacecenter` (real key `spaceport`, L4014). The Airwing's 100 and the Space Center's 72 are never earned. One fix, three keys. This is a cross-seat item (space, airsea) but it sits on the Keeper's own line.
3. **Sky Particle Ship loses DPS** on its "upgrade" (section 3).
4. **The beam family spreads further than the Keeper lists.** Colossus and Superhuman use `weapon: 'beam'` (L3866, L3905). Psi-Troopers, the Telekinetic Pylon and Shapeshifters use `weapon: 'plasma'` (L3908-3910), so the Plasma node's +18% reaches them. Dreadnought alone is tagged antimatter (`FIRE_CTX.am`, L10335).
5. **Plasma Bastion Works is global (L8103).** The Keeper's "KEEP, per city" misreads it.
6. **Heat spall threshold.** The Keeper left out that the 25% splash only fires at heat 70 or more (`HEAT_SPALL_AT`, L5791). The manual page should say so.
7. **Heat does not show on re-entering enemies** (`!e.reentry`, L11525). Fine, but it means the "laser primes, particle finishes" chain cannot be read in the window the Keeper calls the cannon's best use.

---

## 6. Where I agree with the Keeper (so the Clerk can tick quickly)

- Fix `particleHit` re-entry skip (with the buff note).
- Fix `amextractor` (and the two sibling keys).
- Move the Dreadnought's 40 into `amCost` on the def.
- Delete the six `manual: true` flags.
- Rewrite the Laser Tower, Plasma Turret, Superconductor, Plasma node, Dreadnought and Particle Cannon text so it is true. (Plasma Turret: sell the reach, not the DPS. Dreadnought: drop "deletes anything in one hit.")
- Add one manual page, "Damage families," with the three rows and the heat rule.
- Keep entries 13, 15, 16, 18, 24, 25 as they are.

---

## 7. The Adversary's top 5

1. **Antimatter overcharge (Keeper top 3): REJECT as written.** It drains the bank so Dreadnoughts, the strike and Mind-Forge can never be bought in a fight, the 400 px rule is per-building attention, and an antimatter-family shot cancels the Walls. Take the safe parts only: global (no range), keep the shot's original family, no sixth Wall. Keep the cap at 300.
2. **The Plasma Mammoth rung: CUT.** It strips the Mammoth's triple-damage Wall breaking (`br`, L11051-11052) and puts it into plasma's x.35 against the Aurora (L5788). A buff label on a nerf.
3. **"The price of Antimatter is hidden": FALSE.** The node detail already prints `PERMANENT: −10% max stability` (L13384). The Keeper's top-3 change loses half its reason. Add one line to the node `eff` and move on.
4. **Particle fixes need to be called what they are.** The re-entry fix (L5618) is a real buff against skyfall because the bolt pierces the whole column. Ship it, say so, and restore parity on the Sky Railgun Ship (405 / 4.5 is -16% on its "upgrade," L3872 vs L3961). Do not stack the Lance-Pb rung (+50% dmg, hitscan pierce on a flat Line) on top unless the numbers drop to 90.
5. **The Keeper missed the beam altitude fade (L5617).** Every laser and Dreadnought number in the paper is up to half too high against high targets, and no description tells the player. Fix the text, not the damage. Also fix `ugairwing` and `spacecenter` in the same function as `amextractor`.
