# Seat 2: SPACE — the Adversary's paper

I re-read every line the Keeper cited in `/home/user/total-mobilization/title.html` (14,804 lines) and in `ROADMAP.md`. The Keeper's stat tables and most of the dead-weight list hold up. The proposals do not. Four of the five big changes lean on code claims that are false, and the paper never asks the question the evidence screams: why did the whole orbital fleet die in Report 7?

Method: every code claim below was re-grepped. "FALSE" means the claim is wrong and I give the real line. "WRONG LINE" means the claim is right but the cite points at the wrong place.

---

## 1. FACT-CHECK

### Claims that are FALSE

**F1. The Report 7 evidence is read backwards.**
- The Keeper cites "ROADMAP 721". The text is at `ROADMAP.md` line 739.
- The Keeper says "32 of 64 survived Report 7, the best of the lot" for the Corsair. FALSE. Line 739 lists `42/44 Halos, 37/42 Wardens, 37/37 OSF, 18/18 Volleys, 32/64 Corsairs` as units LOST. It adds that the Corsair "survival" was late production refilling the hole, per the designer. The headline of that line is "**the whole space fleet died**".
- The Keeper also calls the Strike Fighter "already the strongest unit" because "all 37 of 37 lost". A unit that died 37 of 37 is not proof of strength. This is the central misreading of the paper.

**F2. "The second Station adds nothing except lift." FALSE.**
- `recalcBuildings` (line 4392) SUMS every building's `gmod`: `m[k] = (m[k] || 0) + g[k]`.
- So each Station adds another `costSpace: .3`. `unitCost` (4468) subtracts it, and 4471 clamps at `Math.max(.1, cm)`.
- Three Stations already bring space units to 10% of base cost. A fourth adds nothing to cost. It still adds lift and parts.
- On top of that, `unitCost` (4466) gives `disc = max(.22, 1 - .09 × (n-1))` for the count of Space Centers. Eleven Centers means −78% before any Station.
- The Keeper's "−30% space unit cost" understates the real discount by a factor of three. This also explains Report 7: 212k IC unspent at 850 IC/s. IC is not a brake on the orbital fleet at all. Only lift and army cap are.

**F3. "The free Halo is a real bonus per Center." FALSE as stated.**
- The garrison fill loop (8232–8239) only spawns when `garrLive + gw <= G.garrCap`.
- `G.garrCap = garrisonCap()` (8228). That is the sum of `garrisonCap` on Garrison Stockpiles (4041, +20 each) and Fortress HQ (4096).
- With no Stockpile the cap is 0 and the Space Center spawns no Halo. Each fill takes 22 seconds (8235). Each garrisoned unit costs 0.12 IC/s upkeep (`GARRISON_UPKEEP_PER_WEIGHT`, 4437).
- So the free Halo is neither free nor visible. The Keeper's "Station garrisons a Warden-S" would draw on the same shared budget and the same upkeep.

**F4. "A denser constellation raises `spaceReach`." FALSE.**
- Line 7238 adds to `spaceReach` only when `d.weapon` exists AND (`d.ceil === 0` OR weapon is `rod` or `rail`). The term is `dmg / rate`.
- Halo is `beam`, Volley is `rocket`, Warden-S is `missile`. None count. Range is not a term at all.
- Only Zeus, Corsair, Strike Fighter and the surface guns count (the building loop at 7254 reads buildings too).
- So Constellation Link on Halos and Volleys changes nothing the fleet reads. The "no new enemy code needed" line in the Keeper's enemy-answer note is wrong.

**F5. "The answer is a Siege Station or a stratospheric raid." FALSE.**
- `siegestation` (7118) has `weapon: 'none', dmg: 0`. It is a Fear-investment boss hull: while it lives, income ×0.85 and the stability cap −8. It shoots nothing.
- `railsat` holds at `MESO_TOP() + 40..120` (7111), which is lower in the sky than the friendly line at `SPACE_STATION_Y` (48%, line 1733), and its range is 1900 (`RAILSAT_RANGE`, 10632).
- Today the Halo (1200) is outranged by the enemy railsat (1900) and the lasersat (1150) matches it. That is the existing enemy answer to Halo.
- A Halo at +100% range reaches 2400. That outranges both permanently. This is a buff with no enemy answer, which the brief forbids.

**F6. The Volley rework rests on false mechanics.**
- There is no `splash` field on any unit def. A grep for `splash` hits nothing in the defs (3800–3911). The change needs new code the Keeper never describes.
- "Bosses and armored hulls (armor 8+) shrug off 12-damage splash" is FALSE. The hit function (5842–5846) applies `ARMOR_NERF = .55`, and for non-building targets multiplies damage by `HIT_BUFF 1.3 × (2.7 if armor<4 else 1.9)` BEFORE subtracting armor. A 12-damage hit on the Siege Station (armor 14) lands about 22. On a bomber (armor 5) it lands about 27.
- "Its rocket is the only one interceptable by enemy point defence" has no cite. I could not find an enemy point-defence loop that targets friendly rockets. `_ciwsCol` (9855) skips friendly projectiles for the player's own CIWS.
- "flakpod / shieldcarrier screen it" is also unsupported. `flakpod` and `shieldcarrier` are `weapon: 'none'` hulls (7115, 7075).

**F7. "Zeus hits ground and air." Half true.**
- The Zeus filter `notSpaceStationed` (5135) allows ground, `reentry`, anything lower than `worldH() × .50`, or an anchored boss. It cannot touch ordinary air above the 50% line. So it is not a general air hitter. That matters for any Constellation Link or Kinetic chain that treats it as one.

**F8. The Orbital Gun fix is contradicted by the paper itself.**
- The Keeper says "do not tune this one now" and then in the same entry sets `dmg: 130`.

**F9. A dangling dependency.**
- Orbital Doctrine "unlocks one standing orbital choice (see Missed chains)". Missed chains defines no such choice. The node has no content.

**F10. The Kinetic Lance chain is cosmetic.**
- `kinetic` costs 40 IC (8843). A −50% cap saves 20 IC. Stability cost is going away in v4.18. The Keeper presents this as "exactly the scaling the President loves". It is a rounding error against 212k unspent IC.

### Wrong line cites (the claims stand)

- `limitAmmo` "(4893)": the real line is 4898 (4794 is the aircraft-spawn copy). 4893 is the ground/space `y =` line.
- Anti-Missile Interceptor "(4030)": the def is 4031. 4030 is its comment block.
- Dead weight 5 "comment at 4883 in a fallback branch of `spawnUnit`": the comment is at line 4882, inside `battlegroupFollowMove` (4876), not `spawnUnit` (4885). The claim that "no eligible unit is currently space-domain" is stale is plausible; the location is wrong.
- `ROADMAP 721`: use 739.

### Verified correct (so the Clerk can trust them)

Lines 3830–3836 unit numbers and the DPS table. `orbitalcmd` at 4130 with `pre: ['fusion']`, the ×1.6 at 4167, and the stale comment at 4129. `unlocked.orbital` and `unlocked.kinetics` true at 4210. `orbCap`, `orbCapUsed` and `orbCapFree` at 4442–4444 and the lift message at 4461. The 60 cap at 8103. `srMult` Rare Earth ×.85 (4440, 12347). The climb at 10163–10164. Station line 1733 and 10180. `drawOrbitalStation` at `SPACE_Y × .5` (11350). The Strike Fighter `bReq` and "no `prod` on Station" (3836, 4075, 5248). `manual: true` is dead: it appears only in the six defs at 4023, 4029, 4033, 4034, 4060, 4076, and nothing reads `.manual`.

---

## 2. ENTRY-BY-ENTRY ATTACK

### Research

**Orbital Command (UPGRADE, split into three).** Disagree.
- *Nerf in disguise.* The node today gives `capb += 12`, which `armyCap` (4433) multiplies by `ARMY_WEIGHT_MULT = 6`, so 72 weight of army. It also gives `range += .12` to everything, not just space. The Keeper drops both and offers nothing back except a second and third node costing about 480 + 670 influence after the ×1.6. The player pays about three times the influence for less than they have now.
- *The army cap is HELD.* The brief says the army cap and its training system are being designed separately. Moving `capb` out of this node touches that.
- *Tenet:* nerfs need blatant overpowering and proof. The Keeper offers neither. The node is the only reason the lift brake can be passed.
- *Verdict:* KEEP the node as it is. Add new nodes only as pure upside, and only if the fleet gets an answer (see section 4).

**Constellation Link (new).** Reject as written.
- It caps at +100% after only 4 other satellites within 400 px. Satellites are placed within ±20 px of the launching Center (`spawnUnit` patrol, 4894; the hold in 10180), so any Center with 5 satellites reaches the cap. It is a flat ×2 range that arrives at 5 units, not a reward that scales with volume.
- F4 and F5 mean the claimed enemy answer does not exist.
- The branch history (4131) says the earlier stat-stick leaves (massdrivers, voidengine) were cut because "invisible stat-stick leaves never touched the world". A range multiplier on satellites is the same kind of leaf.

**Orbital Doctrine (new).** Empty (F9). It also removes the Station gate from the Strike Fighter, which the Keeper separately says to keep. Reject.

### Buildings

**Space Center (KEEP).** Prosecute the KEEP.
- The "free Halo" is gated by the Garrison Stockpile (F3), so a player who never built a Stockpile never sees it. That is an invisible rule.
- The 60 parts cap does bind. Batch queueing (`G.prodQty`, max 50, line 13442) times a grp-2 unit (Frigate, Strike Fighter) needs 100 parts, and `unitReqUnmet` (4462) refuses with "NEEDS 100 ROCKET PARTS (have 60)". The Keeper's "never binds" is wrong, and it is a One-Button-Law defect. Agree with uncapping, for a stronger reason than the one given.

**Space Station (UPGRADE).** Partly disagree.
- F2: the Keeper missed the stacking discount. At three Stations space units cost 10% of base, with a floor of 8 IC (4471). This is "only limited by your money" stacking, which the CLAUDE.md clarification marks as intended, so it is not a bug. It is the reason IC is no brake.
- The Warden-S garrison cannot be written as a def field on "stations beyond the first" (garrison is `{key, n}` per building, 8233) and it draws on the shared budget (F3). It also upgrades the unit the Keeper already calls the best defensive pick, with no new enemy answer.
- Moving the platform art to 48% (REWORK): the platform is deliberately in the exosphere (comment at 11349, "platform in the exosphere"). The enemy Siege Station holds at `SPACE_Y × .6` (7118), the same high band, so the friendly tether and the enemy hull share a place by design. Moving the picture into the swarm hides the satellites. Low priority. The tether is spectacle the President loves; leave it.

**Orbital Gun (UPGRADE, +80%).** Reject; MERGE candidate.
- The Keeper never read the Mass-Driver Railway's rule at 10556: each other Railway within 90 px adds +60% damage. Ten in a row gives ×6.4. That is about 82 DPS per piece at 360 IC, or about 4.4 IC per DPS, against the Gun's 35. Same range (1500), same `ceil: 0`.
- The Orbital Gun is dominated by a cheaper, stackable gun. A flat +80% does not fix that. v4.17 replaces the Gun anyway. Do nothing now, or give it its own neighbour stacking. A buff with no enemy answer is not defended.

**Mass-Driver Railway (KEEP, "no change").** Disagree with how thin this entry is. It is the strongest anti-orbital building in the domain and the Keeper listed it in one sentence. It is the best example of "scales with volume" in the whole seat, and it should be named in the opening and the top 5. Also check: 10 Railways in a row are one click each, which is fine, but the ds ("every adjacent segment hits harder") does not say the number.

### Units

The Keeper ranks units on `IC per DPS` and ignores survival.
- Friendly units spawn at `hp0 = round(d.hp × .66)` (4899). A Halo has about 33 HP and the enemy railsat shoots 43 per hit (7111). A table that leaves out HP and enemy range cannot explain why 42 of 44 Halos died.

**Halo (KEEP).** Prosecute. It dies to a single railsat hit from beyond its own range (1900 vs 1200). KEEP the numbers is fine; KEEP the paper's silence is not.

**Volley (REWORK).** Reject the rework. Needs a `splash` field that does not exist and rests on F6. The simpler fix is the one the Keeper rejects: raise its DPS to Halo-level and keep it single-target, or merge it into the Halo. Making it 20 DPS for 300 IC (15 IC/DPS) beats the Halo (23 IC/DPS) and turns the Halo into a dominated unit. The rework creates the next worst unit.

**Zeus (KEEP).** Agree, with F7: do not describe it as a general anti-air unit.

**Frigate, Corsair, Strike Fighter (KEEP).** Prosecute. Mobile units hunt across the whole band (`_hunt`, 10198–10202) and are the units that fly out into the enemy railsat grid. The Strike Fighter's 23.5 DPS did not stop it dying 37 of 37. KEEP is premature.

**Warden-S (UPGRADE).** Agree the intercept counter should show. Disagree with giving it more reach: 37 of 42 died. Its value is already the highest, and the enemy answer in Report 7 was simply to kill it.

### Systems

**Orbital lift (KEEP).** Agree. The text fix is right and cheap. But the Keeper missed the other brake: space units count against the army cap. `deriveWeight` (4423–4429) gives a 33–70 HP satellite weight 1, and `combatWeight` (5204) counts them. So the fleet fights the ground army for the cap. That is a third brake and a One-Button-Law conflict the Keeper never mentions. It is also tied to the HELD army-cap work, so name it as a hook only.

**Rocket parts (UPGRADE, uncap).** Agree on uncapping. Disagree with the Rare Earth chain below.

**Rare Earth +25% parts (UPGRADE).** Contradicts the paper. The Keeper argues parts are a non-gate (120 seconds to fill) and then chains a strategic resource into making more of them. A bonus on a resource that never limits you is the "invisible" problem the President complained about. If Rare Earth should matter, tie it to lift or to the Station discount.

**Launch sequence (KEEP).** Mild prosecution. A Station sets `noLaunch` (4897), so the spectacle the Keeper praises disappears the moment you build the best building. Also every arrival fires `toast('IN ORBIT')` (10168), and `toast` (12638) overwrites the single toast slot. At 40 satellites arriving together, that line wipes out more important messages. Make it one aggregate line.

---

## 3. WHAT THE KEEPER CUT THAT THE PRESIDENT MIGHT LOVE

The Keeper cuts almost nothing, but two losses are real.
- **The +12 army cap and +12% global range on Orbital Command** (see above). Power the player has today and the President likes.
- **The platform at 11% height.** The elevator reaching up to a space station is exactly the spectacle the President praised. Keep it.

---

## 4. WHAT THE KEEPER MISSED

1. **The fleet dies and nobody asked why.** ROADMAP line 739 says it outright and adds a banked note: "the enemy's orbital layer needs a weakness (not the fleet a buff); watch the next match with tripled lift." The Keeper's paper contains no analysis of the railsat range (1900), the 33-HP friendly satellites, or whether Report 8 and later runs tripled lift and kept the fleet alive. Report 8 fielded "0 space units" and won anyway (`ROADMAP.md` 739), which suggests players abandon the branch.
2. **Cost stacking.** F2 means the real space price is 8–32 IC per unit after three Stations. The Keeper never says so.
3. **The Mass-Driver Railway's +60% per neighbour** and its dominance over the Orbital Gun.
4. **Army cap weight** for satellites.
5. **Logistics Hub** also makes rocket parts (4094, `.3/s`); the Keeper lists it only in passing.
6. **Player-facing text.** Every space ds carries a "(req ...)" parenthetical or "Needs orbital lift and a rocket part". The standing text rule says one special rule and no rationale. The Keeper fixes only two lines.

---

## 5. THE ADVERSARY'S TOP 5

1. **Constellation Link and the whole Space-branch split.** I reject it. It is a flat ×2 range reached at 5 satellites, `spaceReach` ignores range (F4), the Siege Station "answer" shoots nothing (F5), and it outranges the enemy railsat for good. Verdict: do not build. If a branch is wanted, make nodes that give the fleet something to survive with, tested against the railsat.
2. **Splitting Orbital Command.** I reject it. It strips 72 weight of army cap and 12% global range, charges about 1,150 extra influence to rebuy a worse version, and touches the HELD army cap. Verdict: KEEP the node as it is; fix the stale comment at 4129 and the text.
3. **The evidence is misread, and the real problem is unaddressed.** Report 7 lost the whole fleet (F1). The Keeper calls the Strike Fighter strongest and the Corsair a survivor. Verdict: the seat's first job is orbital survivability (HP, railsat range, whether tripled lift helped), and the Keeper's KEEPs on Halo, Frigate, Corsair and Strike Fighter are premature.
4. **Station and Rare Earth proposals.** F2 says the Station already stacks; F3 says the garrison route is gated and unwritable as specced; and Rare Earth parts feed a resource the Keeper calls non-binding. Verdict: drop the Warden-S garrison and the Rare Earth parts; instead note the −10% cost floor as the intended "limited only by money" stacking and chain Rare Earth into lift if the President wants it to matter.
5. **Volley rework and Orbital Gun buff.** The Volley needs a field that does not exist and an armor claim that is wrong (F6); the Orbital Gun is dominated by the Mass-Driver Railway's +60% per neighbour. Verdict: do not rework the Volley with splash; do not buff the Gun; promote the Railway to a first-class audited entry and let v4.17 decide the Gun.

**Agreed with the Keeper:** fix the lift error message (4461); uncap rocket parts (stronger case than given: a ×50 batch needs up to 100 parts); delete the dead `req: 'orbital'` and `req: 'kinetics'` gates and the `manual: true` flag; fix the Strike Fighter text; fix the Zeus text.
