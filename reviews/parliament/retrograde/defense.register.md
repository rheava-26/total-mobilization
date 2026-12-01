# Seat 7: DEFENSE. The Clerk's register

The defense seat covers the answer to the sky: the Defense research branch, every DEF building, Fire Control, and the city self-defense layer. The Keeper audited 27 entries (4 research nodes, 20 buildings, the three auto-emplacements as one entry, the populace self-defense system, and Fire Control). The Keeper proposed 10 changes (9 verdicts plus one move of the DEF drawer), and the Adversary prosecuted 5 KEEPs and found 5 missed items. The three changes that matter most: (1) stop the Anti-Missile Interceptor wasting its magazine on passing drones; (2) fix the buried Curtain Wall, which the game lets the player build and then ignores; (3) decide the Shield Generator rework together with Aegis of Earth, not before it.

## Register

- [ ] **Fire Control: CUT** The old hand-directed gun system is removed. Nothing changes for the player, since it already does nothing.
  - Change: delete `pickDesignated` (10564-10570) and `G.designated`. The three call sites (10426, 10431, 10434) fall through to their existing `acqBody` or `sharedTgt` fallbacks. Delete the comment block at 10561-10563. Nothing else live depends on it. The changelog lines 626, 632 and 638 stay as history.
  - Adversary: agrees. Adds the 10561-10563 comment block to the removal list.

- [ ] **Shield Generator: REWORK** The small dome grows, shares its health with overlapping domes, and stops enemy beams.
  - Change (Keeper): `shieldR` from 130 to 260. Overlapping domes share one pool, spent from the strongest first (`shieldBlocks`, 11014-11016). Upkeep stays at 2 IC/s. Enemy answer named by the Keeper: Autodrone Shieldgen carriers, Nanite turrets, and psionic bursts. The Adversary says none of these is a counter to the player's dome.
  - Adversary: **FALSE CLAIM** on the beam mechanism. Line 11037 skips friendly visual beams. The Annihilator beam is hostile and lives in `G.beams` (`fireHostileColumn`, 6933), so any beam absorb belongs in `G.beams` handling, not in `updProj`. **CONTESTED** on the rework: hold `shieldR` at 130 until Aegis of Earth (v4.17, in flight) lands, because the Keeper asks for both a bigger dome and a small one. Radius doubling is four times the area for the same 320 IC. Playtest reports (ROADMAP 747 and 755) show losing games with 0 shields built, so the problem may be price, gate or visibility rather than radius.

- [ ] **Anti-Missile Interceptor: UPGRADE** The battery stops wasting its four rounds on drones and keeps them for missiles that matter.
  - Change: remove the `acquireEnemy` fallback at 10544, so rounds are only spent on ordnance. Keep a reserve: the last round is held for rods and busters, because `acquireAmiTarget` (10475-10489) also spends on any small missile. Point Defense adds +1 magazine to each battery, once.
  - Adversary: **FALSE CLAIM** that a magazine of 4 can never scale with volume. Each battery has its own magazine, and ROADMAP 809 records about 20 batteries built. **CONTESTED** on the battery link (+1 magazine per 4 batteries within 600 px): it needs a neighbour count recomputed on every build or loss, and the player cannot see which batteries are linked. Use the flat +1 magazine instead. The fallback removal at 10544 is agreed.

- [ ] **Auto-emplacements (MG Nest, Flak Nest, Field Gun): REWORK** The free forts go to full strength, and each one draws a small upkeep so the player decides how many to keep.
  - Change (Keeper): set `EMPLACE_DMG_MUL` and `EMPLACE_FIRERATE_MUL` (5188-5189) from 0.5 to 1.0, and charge 0.05 IC/s upkeep per nest. Enemy answer: Pelters and Earthbreakers kill nests in volume.
  - Adversary: **CONTESTED.** Keep as is. The 0.5 multipliers are tagged `AUTO-EMPLACEMENT NERF` (5182-5187), and ROADMAP 1136 is headed RESOLVED: nerf the free nests only. A 0.05 IC/s upkeep is no brake (300 nests cost 15 IC/s), and restoring x1 quadruples shots per nest, which is a perf risk (ROADMAP 1099). If the President wants more strength, raise the constants toward 1.0 with no upkeep system. **FALSE CLAIM** on lines: the constants are 5188-5189 and the bake loop is 5195. Lines 5185-5186 are comment lines.

- [ ] **Logistics Hub: REWORK** Each hub keeps cutting upkeep past today's 40% floor, through a curve that never reaches zero.
  - Change (Keeper): remove the `Math.min(.6, ...)` floor at 8119. Use `1 / (1 + 0.18 x hubs)`. Move the entry out of DEF into the economy seat's list.
  - Adversary: **CONTESTED.** The Keeper's curve is worse than today at every count from 1 to 8 hubs, and only beats it from 9 hubs. Use multiplicative `0.82^n` instead: remaining upkeep 0.82, 0.67, 0.55, 0.45, 0.37, 0.30 at six hubs, never zero. Upkeep comes from income, so no enemy answer is needed; drop the `registerInvestment` citation, since line 7678 is `rampbreaker`, an answer to walls. **FALSE CLAIM:** the Keeper says the 4th hub does nothing. The cut is `min(.6, .18n)`, so the 4th hub lifts it from .54 to .60, and only the 5th hub does nothing.

- [ ] **Deflector Shields: REWORK** The node gets a real payoff: friendly buildings gain 10% max HP.
  - Change (Keeper): every friendly building gains +10% max HP. Enemy answer named: armour-piercing busters, which the Keeper says ignore armour per `detonateBuster` (9541). The dead `g.shields` flag goes in Housekeeping.
  - Adversary: **CONTESTED.** +10% HP on every building is a blanket buff with no cost and no specialisation. Tie the payoff to the dome instead. **FALSE CLAIM** on the answer: `detonateBuster` (9541) is a pinpoint blast with no armour logic, so the busters do not ignore armour there.

- [ ] **DEF drawer: five support buildings move out: REWORK** The Defense build list keeps only guns and shields, and the aura buildings move out of it.
  - Change (Keeper): remove War Academy (4092), Field Hospital (4093), Ammunition Depot (4073), Nanite Foundry (4085) and Logistics Hub (4094) from `cat: 'DEF'`.
  - Adversary: **CONTESTED.** ROADMAP 857 (v3.85.0) records the designer placing these five in DEF on purpose, after a first placement was rejected: "Moved to DEF (radius-aura support, like Radar)". Keep them in DEF. If the bar is hard to scan, add a sub-header inside DEF, which is the frontend seat's call. **FALSE CLAIM:** the Keeper's opening says eight of 19 DEF buildings are not defenses. Counting the list gives seven (Radar, Silo, Ammunition Depot, Nanite Foundry, War Academy, Field Hospital, Logistics Hub).

- [ ] **Curtain Wall: KEEP** The wall stays, and the buried-wall bug gets fixed. Today a player can dig a wall in, where it stops nothing.
  - Change: block `curtain` in `ugAllowed` (4493), so no wall goes underground. Or make `curtainWalls` (7603) respect buried walls. The "8 walls call a breaker" rule (`LN.BREAKER_WALLS = 8`, 7597) stays.
  - Adversary: **FALSE CLAIM.** The Keeper says no wall can go underground. `ugAllowed` (4493) allows any def with no `weapon`, `needWater`, `onNode` or `seabed`, and `curtain` has none of those. In dig mode (`digLevel`, 4494) a player can bury a wall at 1.5x cost. `curtainWalls` (7603) skips `b.ug`, so a buried wall stops nobody. KEEP stands only after this fix.

- [ ] **Microrockets: UPGRADE** Microrocket Batteries fire 40% faster while ten or more small enemies are in range.
  - Change (Keeper): keep the aircraft re-arm (lines 3946-3948) and the Micromissile Barrage (8845). Add +40% rate to the Microrocket Battery and the Aegis Battery against swarms. Armoured, slow targets (Leviathan, Bulwark) ignore the bonus.
  - Adversary: **CONTESTED.** Apply the bonus to the Microrocket Battery only. The Aegis Battery fires one guided round per threat at rate 0.99, so a rate bonus does little for it. The node text "re-arms strike aircraft" should be checked with the air seat.

- [ ] **Radar: UPGRADE** The text states the real stability number, and the stacking has its real enemy answer named.
  - Change (Keeper): change the text from "slightly raises your stability cap" to "+4 stability cap each". The code gives `es * 14` at 8104, so 0.3 becomes 4.2 per radar. The cap clamps at 100 (8128), so about nine radars fill the range from 65.
  - Adversary: **FALSE CLAIM** that Radar is the cheapest cap source. It gives 0.042 cap per IC, against 0.054 for Comms Tower (3998) and 0.11 for Propaganda Bureau (3999). **FALSE CLAIM** that Burrowers react to radar range: line 7623 is a brace, and Burrowers (7631-7635) path to buried buildings. **CONTESTED** on the reveal-cloaked idea: drop it, since no cloaked enemy exists (grep for `cloak` finds nothing). The real counter to radar and ammunition stacking is `aurabomb` (7690), which sends Penetrators at "Radar and Ammunition Depot clusters for the next 4 minutes". The text fix stands.

- [ ] **Field Hospital: UPGRADE** Every hospital in range adds its heal, instead of only the strongest one counting.
  - Change (Keeper): `auraHeal` (4410-4413) sums instead of taking the maximum, giving +4 HP/s per hospital in range. Enemy answer named: Whistler and Pelter volleys, which outpace heal.
  - Adversary: **CONTESTED.** The additive change fits the tenet, but "Burrowers kill buildings, not units" does not answer unit healing. Name `aurabomb` as the real answer. Test ten hospitals before shipping: they give +40 HP/s to every unit within 270 px, which is a lot for 46 HP infantry.

- [ ] **Bunker: KEEP** The cheap base gun stays as it is.
  - Adversary: **FALSE CLAIM** that the Bunker is the only DEF gun that hits ground. Laser Tower (4060), Plasma Turret (4062), Nanite Turret (4063), Particle Cannon (4033) and Orbital Gun (4034) also lack `noGround`. Only CIWS, SAM, Aegis and the Interceptor carry it. The verdict stays KEEP.

- [ ] **CIWS "Sentry": KEEP** The cheap flak gun stays at 130 IC.
  - Adversary: **CONTESTED.** The ceiling of 0.4 reaches higher than SAM and Aegis (0.60), which breaks the altitude ladder the Keeper praises. Either make the ceiling deliberate and say so in its text, or change it to 0.6 like the SAM.

- [ ] **Nanite Foundry: KEEP** The repair and smart-round building stays as it is.
  - Adversary: **CONTESTED.** The Foundry (7 HP/s) and the Field Hospital (4 HP/s) feed the same `max` in `auraHeal` (4413), so a hospital beside a foundry adds nothing. The Keeper names only the Nanite Turret overlap. Making the Field Hospital additive removes this overlap.

- [ ] **Particle Cannon: KEEP** The hitscan cannon stays as it is.
  - Adversary: **FALSE CLAIM** on the citation. `PD_UNINTERCEPTABLE` (10634) lists only `rail` and `shell`. The Particle Cannon is true hitscan (5533), so nothing is in flight to intercept. The verdict stands.

## Housekeeping

- [ ] **Housekeeping bundle: dead flags and stale comments (defense seat)** Approve all of these with one tick.
  - `manual: true` on the Bunker, Microrocket Battery, Particle Cannon, Orbital Gun, Laser Tower and Mass-Driver Railway (lines 4023, 4029, 4033, 4034, 4060, 4076). No code reads it.
  - `g.shields = true` (line 4157). It is set and never read.
  - Stale Fire Control comments at lines 4604, 4671, 9794, 9980, 10026, 10377 and 10433. The changelog lines 626, 632 and 638 stay.

## Missed items

- [ ] Tractor Beam (4084): swats hostile ordnance off its path (10525-10529) and draws down a charge meter. A defense the audit never mentions.
- [ ] Siren Net (4001, ECON): part of the city-defense layer. Not audited.
- [ ] Rotary Cannon Works and Plasma Bastion Works (INFRA, `bDef`): the city tier upgrades. The Keeper gives them one sentence inside the BDEF entry.
- [ ] Mass-Driver Railway (4076): a 360 IC railgun with ceiling 0 and a neighbour bonus. A DEF gun with no entry.
- [ ] Enemy domes: `enemyDome` and `enemyField` (11051-11052) already let enemy domes block friendly shots. The Keeper's "friendly dome cancels enemy dome" hook is a new mechanic that needs its own cost and answer.

## Notes

- No entry touches a HELD item.
- The Shield Generator and Deflector Shields entries touch in-flight Aegis of Earth (v4.17).
