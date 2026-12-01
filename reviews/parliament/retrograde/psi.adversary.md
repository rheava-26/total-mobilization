# Seat 6: `psi`: Adversary's paper

*Adversary of the Psionics seat. I re-read every line the Keeper cites in `title.html` (14,804 lines) and in `ROADMAP.md`. Where I give a line number it is the one I read.*

The Keeper did good work on the first third of this domain. The Matrix facts, the ceiling facts and the Undercut facts are mostly right. But the plan built on top of them has three weak legs. It leans on a playtest that is three months and thirty releases old. It prices units at sticker cost, which the game never charges. And it counts a Relay influence cost that does not exist in the code. The Keeper then proposes five buffs and three nerfs on the one branch the President has already nerfed once for "you literally could not lose". I judge most of the buffs as power creep and most of the nerfs as unproven. I would ship about a third of this paper.

---

## 1. FACT-CHECK

### 1a. Claims in `title.html` that are WRONG

| Keeper's claim | Verdict | What the code says |
|---|---|---|
| Research costs 70 / 170 / 300 / 360 ("300 influence" for Applied Psionics) | **FALSE** | Line 4167: `if (!r.root) r.cost = Math.round(r.cost * 1.6)`. Real prices are **112 / 272 / 480 / 576**. Influence caps at 600, so Shapeshifters costs almost the whole bank. This changes the "worst price-for-payoff" argument and the whole "cheap to start" picture. |
| Relay costs "2 influence/s (`inf -2`)" and "upkeep scales per Relay" | **FALSE (dead data)** | Line 4065 carries `econ: { stab: -0.143, inf: -2 }`, but the economy tick at 8104 reads only `e.ic`, `e.mp`, `e.res` and `e.stab`. The comment at 8104 says "Buildings NO LONGER grant influence directly". Influence is built at 8157 from `(2.0 + infBonus) x effStab/100 x momentum` and nothing else. Grep for `econ.inf` and `e.inf` finds no reader. **The Relay costs no influence.** The ds at 4065 ("trickles away influence") is false player-facing text. |
| Psi-Trooper squad does "about 60 dps for 150 IC" | **FALSE** | `grp: 3` (3908) is a batch of three separate units. Line 5262: `const cost = unitCost(d) * grp`. The batch costs **450 IC** (and 3 x MP) for 60 dps. Per IC the Trooper is about 2x a Pylon, not 6x. |
| A Psi-Trooper "out-reaches every other ground gun in the game" | **FALSE** | Range 520 (3908). Thunder 780, Tempest 720, Hydra 820, Railgun Lance 1000 with `ceil: 0` (3803 to 3809). Only the *altitude ceiling* is unusual. Even there the Lance (290 IC, `ceil: 0`) is also unlimited. |
| Shapeshifters "are now on the army cap (v3.91.1 and `crewed:true`, 3910, 5173)" | **FALSE (stale)** | The comment at 5173 says `isMechanical` is "NO LONGER CALLED for cap purposes anywhere (v3.98.0)". The cap is a weight budget: `armyCap()` at 4433 and `deriveWeight()` at 4423 (hp 260 gives weight 1.5). `crewed` now only stops the mech build-speed bonus at the queue line (5271, `isMechanical(d) && bm.mechFast`). |
| "Add heat-spall to the autofleet so plasma-armoured shifters take burst damage" (enemy answer to the regen change) | **FALSE mechanism** | Matrix, heat and spall run only on `t.kind` targets, which are enemies (`dealDamage`, 5805 to 5818). `heatSpall` fires only for `fam === 'kinetic'` (5816, 5817). Friendly shifters have no `heat`. This is a new system, not a toggle. |
| `empMul` at "7392" | minor | The function starts at **7393**. The Relay floor is at 7400, as cited. |
| Hive Mind: "the research tree still carries the cost note in the old design" | **FALSE** | The only trace is the single comment at 4152. There is no cost note, no key. (The word also appears in the v3.36 changelog at 606, which is history.) |
| Tractor Beam "ignores boss-class hulls only because it targets reentry-excluded units" | **FALSE / unsupported** | The target loop (10530) excludes `e.reentry` and `e.y >= TROPO_Y()` only. There is no boss check. A boss that is not mid-re-entry is dragged like anything else. |
| "Psi x Bio: nothing connects them" | **FALSE** | `UNIT_FAM` (3991) tags `psitrooper: ['bio']` and `shifter: ['bio','mech']`. `unitCost` (4469) subtracts `costBio` (Gene Facility, -15%) and `costMech` (Mantle Forge -30%, Deep-Ore -15%) from them. A Shapeshifter can cost about 40% of sticker. The link is real and the Keeper never prices it. |
| Mind-Forge "drains 200 antimatter **and a uranium core**" (repeated as fact in the Keeper's Mind-Forge entry) | **FALSE (ds is wrong)** | `srReq: 'uranium'` (8848) only needs a deposit *owned* (`stratAvail`, 8856). `launchStrike` (8985 to 8994) spends IC, stability and `amCost` antimatter. Nothing spends uranium. The ds at 8848 promises a drain that never happens. |

### 1b. Claims that are RIGHT (checked)

3908 to 3910 unit stats; 4065 Relay; 4084 Tractor; 4149 to 4153 nodes; 5120 to 5126 `weaponCeil` (explicit ceil wins; plasma defaults to .62); 5785 to 5793 matrix, alias and `KB_FAM.plasma`; 5801 `_mark` +15%; 8128 cap formula (`max(0, mult.stab) x 30`); 5340 `dangCap`; 8186 Mind-Forge column (3000 dps, 'psionic'); 8185 and 10737 `mfSlam`; 9576 `firePsiLance`; 9877 to 9892 Undercut; 9952 `allRegen` 4.5%/s; 4877 and 9965 `infFast` x1.6; 1134, 1149 event hooks; 12490 and 12491 first-sight; 13289 and 13384 panel text; the Psionic Studies net of -0.5 cap (4.5 gained, 5 lost).

### 1c. The two loose cites, pinned

- **`EVENTS_LIVE`**: defined at **line 1155** (`const EVENTS_LIVE = false;`), consumed at 1156 (`checkEvents`). "About 1170" was 15 lines off.
- **Tractor Beam re-entry skip**: the exact text `if (e.reentry || e.y >= TROPO_Y()) continue` is at **line 10530**. The tractor branch begins at 10522. Line 10531 is the next line (`if (t) { t.y += 150 * dt; ... dealDamage(..., 'psionic', 'area')`).

### 1d. `ROADMAP.md` cites are all shifted by 18 lines

The roadmap gained 18 lines after the Keeper read it (commit `4816f618`, the night orders). The content is right but the numbers are stale. Real lines: report_6 and "73% of kills ground" is **842** (not 824); "tractor beams ripping ships from orbit" is **850** (not 832); the 26-pylon flawless run and "SO strong" is **855** (not 837); Psi-Troopers gain `pd` is **807** (not 787 to 789); allRegen "OP today" is **717** (not 699); v3.90.0 is **844**. The Keeper's `title.html` 511 and 529 cites are correct.

One more stale item: `pd:true` on the Trooper (roadmap 807) is no longer in the def at 3908. Since v3.88.0 any armed unit intercepts (`canIntercept`, 5096, comment at 9979). So the Trooper's missile-plucking is not special. Every armed ground unit does it inside its own ceiling.

---

## 2. ENTRY-BY-ENTRY ATTACK

### Psionic Studies: REWORK. Disagree. KEEP, small fix.
The Keeper calls "+stability" a false promise. It is not false. The node does add 4.5 cap. The detail panel also shows the permanent -5 (13384). The net is a wash, and both numbers are on screen. The real defect is smaller: 112 influence at line 4167, not 70. Attaching a "Psionic Network" unlock (see section 4) to this node is a rework to fit a feature I am arguing against. **Verdict: KEEP, reword the eff to "+4.5% stability cap, -5% permanent".**

### Telekinesis: KEEP. Agree, with a prosecution point.
The node carries the largest hidden payload in the branch: +60% build speed, +10 army cap (that is +60 weight, since `armyCap` multiplies by 6), +25% range, +15% fire rate. All of it is global. The player never sees it as "psi power". Nothing to cut, but see section 6 (the stat stack).

### Applied Psionics: UPGRADE with "Dangersense". Disagree. Do not ship.
- It is a pure buff on the most dominant tree, with no priced answer. "Area weapons ignore it" is not an answer: the fleet's dominant damage vs your line is mostly direct fire and bombardment mixed, and the Keeper never counted which.
- The "first hit of each volley" rule needs a per-unit 6 s timer on every Trooper and Pylon, and a definition of "volley" that does not exist in the code. Hitscan `beamHit` (5617) resolves per beam. This is per-shot logic, which the One-Button Law warns against.
- Dangersense is **Thermokinetic** canon (roadmap 899 to 904), not Psi-Trooper canon. The Keeper is mixing two superhuman types.
- At real cost 480 influence it is not "the worst price-for-payoff". It is the gate to Shapeshifters. **Verdict: KEEP as is.**

### Shapeshifters (node): REWORK with aura-gated regen. Disagree. Hold, and answer the enemy instead.
- **This is a nerf in disguise.** The node's headline (4153) is "All units self-regenerate; ground troops move faster". The change cuts regen from 4.5% to 1.5% for every unit outside a Relay or Foundry aura and cuts `infFast` from 1.6 to 1.3. A promise on the node becomes a lie for two-thirds of the map.
- **The proof is stale.** The "213:1 / 77% of the army / zero lost" run is report_6 (roadmap 842, August). It was an off-cap, 2,228-body, any-altitude, ~1150-range army. Since then: weighted cap (v3.98, each shifter weighs 1.5 and shares one budget with everything), ceil .62 (no explicit `ceil` at 3910), range 560, the Matrix (v4.15), the Undercut. Roadmap 717 calls allRegen "OP today" and then says "design call", not proof. The tenet clarification says nerf only on blatant evidence. There is no post-v4.15 run.
- **The Keeper's own fix contradicts itself.** It forces a Relay carpet to keep regen. Each Relay costs -2 stability cap (real; 8104). The Keeper's other proposal adds a "Psi-Null" jammer that cuts Relay auras. Together: jam the Relays and regen collapses to one third and the aura buffs vanish. That is exactly the tenet's forbidden case: an enemy buff that makes the player's existing army worthless.
- **The canon counter already exists on paper.** Roadmap 899: shapeshifters are "EXTREMELY resistant to gunfire, MODERATELY to explosives... sustained HEAT/ENERGY fire overloads their thermal budget = the built-in counter (no nerf needed)". Build that: an enemy heat/thermal weapon that suspends allRegen on a shifter for a few seconds after each thermal hit. That is a scarier enemy, not a smaller toy.
- **Verdict: HOLD the nerf. Ship the thermal answer on the `enemy` seat's list.** If a fresh headless run still shows a flawless walk, then revisit and cut `infFast` first (speed is cosmetic; regen is the fantasy).

### Psi-Troopers: REWORK (`ceil .62` plus Psi Lash). Disagree. Hold.
- **The evidence is about a different unit.** The 73% ground-kill and "altitude puzzle OFF" finding (roadmap 842) came from a run that was 77% shifters. Shifters no longer have the reach. The Troopers were a small part of that army.
- **The nerf is partial.** Psi Lash gives every Trooper one 132-damage bolt per 8 s at any altitude. At volume that scales linearly. 100 Troopers put 100 bolts into the exosphere every 8 s. The altitude puzzle is not restored. It is renamed.
- **It breaks the game's own text.** Manual line 789 says "psionic beams... have no ceiling". The `weaponCeil` comment (5116 to 5119) lists "psionic beams" with the unlimited class. The Keeper changes the unit and never lists the manual line.
- **It contradicts canon pillar A** (roadmap 842: "NO psi unit reaches space"). The Lash, plus a bigger Pylon, keeps psi reaching space. The Keeper picked the nerf half of pillar A and the buff half of pillar E and never said so.
- **It is a nerf the Keeper admits** ("I flag it honestly") but the proof rule is not met.
- **Verdict: HOLD.** Run Troopers alone (no shifters, no Pylons) through a headless wave test. If their kill share against re-entry is large, then strip `ceil: 0` and **do not add the Lash**. If it is small, leave the unit alone.

### Telekinetic Pylon: UPGRADE (154 to 260 dmg, Focus Beam, Relay link). Disagree. This is the clearest power creep in the paper.
- 154 to 260 is +69% per shot. The Focus Beam adds up to +60% damage taken on the target. Together a Pylon pair on one target does about 2.7x its old per-shot damage. The Pylon would become the *only* psi unit with unlimited reach (the Keeper's own plan), the strongest, and the stacking one.
- The "max +60%" is a stacking cap. Brief rule 4 says "No stacking caps." The Keeper uses one here and refuses one on Relays ("cap none"). Pick one rule.
- The answer ("a 300 HP tower is a decoy target") applies to every fixed gun. It is not a named counter to a 2.7x buff.
- The Keeper's "weakest per-IC damage dealer" rests on the wrong squad cost (see 1a). Real: Trooper 20 dps / 150 IC = 0.13; Pylon 35 dps / 560 IC = 0.06. The gap is 2x, and the Pylon buys 1150 range, unlimited ceiling and 300 HP.
- It is also the unit the President actually fielded and loved: roadmap 855, "26 Telekinetic Pylons" in a flawless win, and "SO strong". The President asked for legibility, not numbers: "Any future work is 'make the payoff visible earlier,' NOT a numbers buff."
- **Verdict: KEEP. Spend the effort on a visible beam and a first-sight card that tells the player what it is. No stat change.**

### Shapeshifter (unit): KEEP and REWORK range, with "Meld". Partly agree.
- The latch is the best piece of the branch; the Keeper is right. Agree: keep it exactly.
- Range 560 to 320: defensible against canon ("short-range"), since the old 1150 lance is already gone. But 320 is barely above the dive reach `LATCH_R = 300` (9877), so it removes their ability to shoot at all outside a latch. That is a bigger nerf than the Keeper says. Make it 400.
- **Meld x1.5 is a buff on an untargetable state.** Latched shifters cannot be targeted by direct fire (5001; roadmap 565). The unit already sits safe for up to 12 s (`LATCH_HOLD`). Multiplying its damage by 1.5 while it cannot be shot back is power creep. Mark uptime is about 0.24 (roadmap 565), so it would not be huge, but no enemy answer is named. **Drop Meld.**
- The Keeper's "enemy answer: the Leviathan's siege range" is wrong: the latch excludes bosses (`e.boss` at 9888), so a Leviathan cannot be latched at all.

### Psionic Relay: UPGRADE (the Network). Disagree. This is the worst proposal in the paper.
1. **It is built on a false cost.** The Keeper says "upkeep scales per Relay, so the cost keeps up". Only the stability cap cost is real. And that cost has a floor: `stabCap` clamps at 20 (8128), and Comms (+7 cap each, 3998) and Radar (+4 each, 4026) can offset it. A player with a full psi spine (35 permanent points plus the +4.5) can hit the floor with about 7 Relays. After that, more Relays cost nothing.
2. **The numbers are quadratic.** Auras ADD (`auraAt`, 4404 to 4408; v3.90.0). The Keeper gives each Relay +5% fire rate per link. With 20 linked Relays each aura is worth +18% + 19 x 5% = +113%. Units inside overlapping auras add all of them: 20 Relays give about +2,260% fire rate. v3.90.0 (title.html 529) was shipped *because* stacking auras ran away. The Keeper's "20 Relays = +100%" counts the chain once, not per aura.
3. **The President's stacking rule does allow "only limited by money".** But the same rule says power gets a named answer. The answer ("a decoy breaks the link for 20 s") can be beaten by building one more Relay.
4. **It misses the real problem: the Relay is dominated.** An Ammunition Depot (4073) gives +25% fire rate in radius 260, costs 160 IC, needs no research, and takes no stability. A Radar gives +12% range and *raises* the cap (4026). The Relay gives +18% fire rate, +8% range, and *lowers* the cap. Nobody builds a Relay except for the Telekinesis gate (4150).
- **Verdict: REWORK, small.** (a) Delete the dead `inf: -2` and fix the ds. (b) Give the Relay a job the Depot cannot do. Cheapest: the Relay aura gives its fire-rate bonus x2 to psi units only (Trooper, Pylon, Shapeshifter). That is specialisation, scales with volume, needs one lookup in `auraAt`, and the answer is a 160 HP building the fleet already hunts. (c) Keep the EMP floor, and say so in the ds.

### Tractor Beam: KEEP. Agree, but the text fix is wrong.
- The ds "drags the highest orbital enemies down" is true for the anchored orbital enemies: bombarder, pickets and shield carriers are spawned with `reentry = false` (6882 to 6884). Changing it to "finished re-entry" swaps player language for engine jargon.
- A real gap the Keeper missed: every Tractor picks the *same* highest target (`e.y < hy`, 10530). Ten beams stack their 150 px/s drag and 150 dps on one enemy and ignore the rest. Not a bug, but "volume" does not spread. Cheap fix: skip enemies already `tractored > 0` from another beam. No new player action.
- One real question for the President: it skips `e.reentry`. The thing it is loved for ("ripping ships from orbit") cannot act on a ship that is still falling in. If that is intended, say it in the ds. If not, it is a bug.

### Mind-Forge: KEEP plus the "Orbital Laser Grid" answer. Disagree with the answer. The real exposure is elsewhere.
- **The answer cannot work.** The column fires with no flight and no warning (`strikeEta` returns null for it, 8881; "a full-height instant beam"). The beam lasts 2.5 s (9576). The Keeper's carrier "gets a 4 s reaction". The beam is gone before the reaction can start. And `mfSlam` (10737) moves the target at 2600 px/s in the same tick.
- **`mfSlam` sets `e.hp = 0` on any airborne enemy in the column, bosses included.** That is not the 3000 dps the Keeper quotes. It is an outright kill that ignores HP. The 3000 dps only hits ground targets.
- **The in-flight v4.18 removes the stability cost** (brief: "strikes cost no stability"). The Mind-Forge's only real brakes become 90 IC, a 12 s cooldown, and 200 antimatter. v3.90.0 was the nerf for "you literally could not lose", and its brake was *rationing antimatter*. But antimatter has no cap on supply: each Extractor yields `amR: 1.2` per second (4072, 8106). About 14 Extractors sustain a shot every 12 s. That is 5,000 IC for an infinite lance.
- **Do not nerf it (the Keeper is right about that).** The brake that is tenet-clean is an enemy that hunts the *feed*: Extractors are `hp: 110, armor: 0`, "Extremely fragile" (4072). Put that on the `enemy` seat: the fleet's Phase 1 screening picks Extractor clusters. The Keeper should also hand `strikes` the text fix (uranium is only a deposit check).
- **Verdict: KEEP the lance. Replace the Laser Grid with "the fleet targets Antimatter Extractors". Fix the ds.**

---

## 3. DEFEND (things the Keeper would cut or kill)

The Keeper issued no CUT verdicts, but two Dead Weight items deserve a defence.

- **The "Persuade them to stay" event choice (1149) and `EVT1.psionicsCapLoss` (1134).** The Keeper calls them dead and says "cut psionics' only event hook". They are parked, not dead. `EVENTS_LIVE = false` (1155) is a deliberate hold ("HELD until the designer has a full BATCH of events"). The in-flight v4.18 revives the event modal (roadmap 529: "the offers engine on the revived event modal"). And the President's own words are that research combos should produce *decisions*, not unit unlocks. The psi branch has one decision in the whole game. Do not cut it. Keep it and add two more.
- **The Hive Mind comment (4152).** Harmless, but it records a design rule: "a bare stat combo that never integrated cleanly". The Keeper's own Network (+5% fire rate per link) is exactly that kind of stat combo. Keep the comment as a warning to the next designer.

---

## 4. PROSECUTE (KEEPs that are stale, invisible or break the One-Button Law)

- **Telekinesis is KEEP, but the player cannot see what it gives.** The row in the buff panel (12331, 12332) lists only the Shapeshifter regen and speed. Telekinesis' +60% build speed and +10 cap, and the three global fire-rate and range bonuses, have no row. Add them. Pure legibility, which the President asked for.
- **The Relay EMP floor** (7400) is invisible. Players learn it by losing a grid. One ds sentence fixes it.
- **`FIRE_CTX.psi` is dead wiring.** Line 10558 sets `FIRE_CTX.psi = b.key === 'psibeam'` in the *building* turret loop. `psibeam` is a unit (3909), not a building. Grep finds no building by that key. So `beamHit` (5617) never takes its `'psi'` branch, and the 'psi' kill-feed stamp for plasma beams never fires for the Pylon. The Keeper's headline ("psionic damage barely exists") is right, but they did not find *why*: there was a path, and it points at a key that no longer exists. Either route the Pylon through it (making the Pylon deal true `psionic` x1 damage that shields do not stop) or delete the dead assignment. That is a tenet-clean buff the Keeper missed: the branch's own name promises damage nothing resists, and at the moment shields cut it to x0.35 (5789). It does need an enemy answer: shielded enemies (`strikewing`, shield carriers) exist and mirror hulls would still apply x1.

---

## 5. TEST THE TENET

| Keeper change | Really is | Named enemy answer | My ruling |
|---|---|---|---|
| Relay Network (+5% per link, uncapped) | Buff, quadratic with aura overlap | Decoy breaks link 20 s (beaten by one more Relay) | **Reject.** Same disease as v3.90.0. |
| Dangersense (6 s dodge) | Buff | "Area weapons ignore it" (unquantified) | Reject. |
| Pylon 154 to 260 plus Focus Beam +60% | Buff, about 2.7x per shot | "It is a 300 HP tower" | Reject. President said no numbers buff (roadmap 855). |
| Psi Lash (132 dmg / 8 s at any altitude) | Buff that undoes the Trooper nerf at volume | None | Reject. |
| Shapeshifter Meld x1.5 | Buff on an untargetable state | "Fast flankers" (but bosses cannot be latched) | Reject. |
| Regen 4.5% to 1.5% outside aura | **Nerf in disguise** | n/a; the proof is a pre-weight-cap run | Hold pending a fresh run. |
| `infFast` 1.6 to 1.3 outside aura | Nerf | n/a | Hold; cheapest fallback. |
| Trooper `ceil 0` to .62 | Nerf | n/a; the proof is about shifters | Hold pending a Trooper-only test. |
| Shifter range 560 to 320 | Nerf | n/a | Soften to 400. |
| Psi-Null jammer + aura-gated regen | Enemy buff that deletes the player's army effect | n/a | Reject the pairing. Brief: "an enemy buff never makes the player's existing army worthless". |
| Orbital Laser Grid vs Mind-Forge | Unworkable | n/a | Replace with Extractor hunting. |

The score: five buffs, four nerfs, one enemy buff. Only the enemy buff is tenet-clean, and it collides with the nerf. This is the opposite of the President's rule ("a player buff names the enemy's answer").

---

## 6. WHAT THE KEEPER MISSED

1. **The branch's global stat stack.** Four nodes give the whole army, not just psi units: +38% fire rate (.08 + .15 + .15), +37% range (.25 + .12), +15% damage, +15% armour, +60% build speed, +10 cap (4149 to 4153). Roadmap 844 option (a) was exactly "psi global buffs apply to PSI UNITS only". The Keeper audited each node on its own and never added them up. This is the single most "could not lose" lever in the branch, and it is far less damaging to the fantasy than the Keeper's regen split. **Add: a node-by-node total to the audit.**
2. **Real costs.** Research is x1.6 (4167). Unit cost is also cut by production buildings: `unitCost` (4465 to 4470) takes -9% per extra production building, floor 22% of sticker, then family discounts (bio, mech). The Keeper's "150 / 300 / 560 IC" are sticker prices. At 10 factories a Trooper is about 33 IC. The only fixed brake is the weight cap. Every per-IC comparison in the paper needs redoing.
3. **The weight cap numbers.** `armyCap` = `(12 + floor(MP/25) + capb + housing) x 6` weight (4433). Every 25 MP is 6 weight, or 4 shifters. The 2,228-shifter report is no longer reachable without a huge Housing count. The Keeper's top-5 ranks "the whole army heals" as the problem. The weight cap already bounds it.
4. **The dead `inf: -2` and the `FIRE_CTX.psi` wiring** (section 4 and 1a).
5. **The Relay is dominated** by Ammunition Depot and Radar (section 2).
6. **Mind-Forge: `mfSlam` is an HP-zeroing kill, the feed has no supply cap, and the uranium "drain" is false text.**
7. **Manual line 789** ("psionic beams... have no ceiling") and the `weaponCeil` comment at 5116 to 5119 will go stale if the Troopers change. Add to the change list.
8. **Psi units and the Fire Control radar** were not checked: the brief's list names Fire Control as "never worked". Pylons (1150 range) are not in the Fire Control list (Bunker, Laser Tower, Orbital Gun, Mass Driver, Microrocket Battery, Particle Cannon), so there is no chain. Fine, but say so.
9. **v4.17 Aegis of Earth "pylons".** The Keeper asks whether it means the Telekinetic Pylon. The roadmap entry (519, 521) gates it on `shieldtech`, not Telekinesis. So it is almost certainly a different pylon. The integrator should confirm and rename one of them to avoid confusion.
10. **v4.18 interplay**: strikes cost no stability removes the Mind-Forge's -24 cost and the Superhuman/Relay cap logic around it; Stability Armour could neutralise the Relay's cap price. Neither is in the Keeper's chains.

---

## THE ADVERSARY'S TOP 5

Ranked by how far I am from the Keeper.

1. **Relay Network (Keeper top 5 #3). Reject. REWORK small instead.**
   The cost it leans on (2 influence per Relay) is dead data. The cap cost floors at 20 and can be offset. The stacking is quadratic under additive auras, which is the exact bug v3.90.0 shipped to cure. The Relay's real problem is that an Ammunition Depot beats it. Fix the false ds, delete the dead `inf`, and give the Relay a psi-only x2 on its own aura bonus.

2. **Shapeshifter regen split (Keeper top 5 #1). Hold.**
   It is a nerf with stale proof (a pre-weight-cap, off-cap, any-altitude run). The fix punishes the node's headline for every tree, forces a Relay carpet, and pairs with a jammer that would delete it. The enemy-answer mechanism the Keeper names does not exist (heat and spall are enemy-target and kinetic only). The canon counter is thermal overload. Build that on the enemy side. Cut `infFast` first if anything must go.

3. **Psi-Troopers to the mesosphere plus Psi Lash (Keeper top 5 #2). Hold, and drop the Lash.**
   The 73% finding was a shifter army. The cost comparison is off by 3x. The Lash puts one orbital bolt per Trooper back in at volume. Manual 789 and the `weaponCeil` comment both call psionic beams unlimited. Test Troopers alone. If the case is proven, strip `ceil: 0` and add nothing back.

4. **Pylon UPGRADE (+69% damage, Focus Beam +60% with a stacking cap). Reject. KEEP.**
   It is the clearest buff with no priced answer. It breaks "no stacking caps". The President fielded 26 of them in a flawless win, called them "SO strong", and asked for visibility, not numbers. Spend the effort on a visible beam, and consider routing its hitscan through the dead `'psi'` path so shields stop blocking the branch that is named after not being blocked.

5. **Mind-Forge "Orbital Laser Grid" answer (Keeper top 5 #5). Replace.**
   The beam is instant, 2.5 s long, and the slam is 2600 px/s: no 4 s reaction can exist. The real weakness is that `mfSlam` zeroes HP on bosses, v4.18 removes the stability brake, and antimatter has no supply cap (about 14 Extractors, 110 HP each, sustain a 12 s cadence). The tenet-clean answer is an enemy that hunts Extractors. Also correct the false uranium "drain" in the ds. No nerf.

**Where I side with the Keeper:** the latch (keep exactly), Telekinesis (keep), the Tractor Beam (keep, text aside), the Mind-Forge's numbers (do not touch), the Shapeshifter range cut (soften to 400), and the finding that psionic damage is mostly a name. The Keeper's best find is that none of the psi units actually use the psionic family. I add why: a dead assignment at 10558.
