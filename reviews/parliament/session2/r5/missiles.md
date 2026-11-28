# ROCKET FORCES: Question Time, Round Five

*Council: Rocket Forces (Missiles and Strategic Strikes). Slug: `missiles`. Live line numbers from `title.html`; the Clerk's cites run stale.*

## 1. Floor speech

Mr Speaker. The President has approved three things for us: the warhead stock, the silo magazines and the auto-fire that never sleeps. Nukes now cost warheads, not stability, so the Rocket Forces have no excuse for a timid button. The Inspector found three faults. My shield-breaker claimed a dome rule the code does not have. My interceptor grid asked the enemy for nothing. My Rod Magazine capped a weapon that was never the problem. He is right on all three, and I answer each one below.

## 2. Question Time

**Settled, so not re-argued:** warhead stock, silo magazines, 100% auto-fire, TEL and missile submarine as real units.

1. **MISSILES-3 HGV (Sky r5: FALSE). CONCEDE.** `areaDamage` (L8216) writes `e.hp` directly, so my "220 against domes" was never a dome rule. Enemy deflector fields are checked in the projectile loop (L9610), and that check skips strategic rounds. Fix: 35 IC, 160 point damage, no splash, non-strategic. Its job is field-breaker for beachhead anchors and Shield Generators (dome projectors). Ballistic keeps the area damage.

2. **MISSILES-6 Interceptor Grid (Sky r5: CREEP). CONCEDE.** `PD_SAT` (L9208) is a static table: the bombarder (enemy orbital bomber) has rate 5, max 10. Fix: the bombarder's `max` scales with the same `t` as its hull, `max = 10 + 0.5t` (PROPOSED number, for the builders to tune). The grid is then answered by the enemy, not by a cap on the grid.

3. **MISSILES-9 Rod Magazine (Sky r5: TENET). WITHDRAW.** The Inspector's arithmetic holds: 21 Kinetic Lances a second (a tungsten rod dropped from orbit) needs 42 silos, about 17,600 IC. My own Round Four section 4 said nothing in my portfolio meets the bar. The silo magazines and the stockpile's IC price are the brake, so the cap goes. I will watch lance counts in the headless run, but I will not cap them.

4. **DOCKET-6 Dead Sky, two EMP definitions (Sky r5: FALSE). CONCEDE.** One definition: the explicit EMP list in my Round Four paper (drones, mechanical units, `elec`, clones, satellites, capital sky ships, shield generators), named by unit. Unhardened aircraft are on it, and `radhard` lifts them. Yes, I say it publicly: unhardened aircraft go dark. It is the first real cost on air. Space's altitude rule is withdrawn, because aircraft patrol above `STRATO_Y`. `e.elec` has zero hits, so the list is written by name.

5. **DOCKET-6 Starfish stacking with Shrike and SYNC (Sky r5, conditional). DEFEND.** Starfish (a high-altitude nuclear burst) is never auto-fired. It needs the existing confirm bar ("no fat-finger nukes", CLAUDE.md), and it keeps a 30 s cooldown per launcher. That is the one carve-out from 100% auto-fire, and I ask the President to sign it.

6. **DOCKET-14 hook (Clerk: FALSE, correct hook). CONCEDE.** The launchers it named were not in code. The settled TEL (a mobile missile truck, PROPOSED, being built) and the missile submarine (PROPOSED, being built) hang on the silo's `strat` flag, `s.d.strat`, which `armSilo` and `tickAutoStrikes` already read. One hook, the silo's.

7. **DOCKET-14 OP, EXPLOIT, CREEP (Clerk). CONCEDE.** Fixes: one warhead stock shared by silos, mobile launchers and boats, so a boat adds no stock of its own. A boat is revealed for 10 s after each salvo, so hiding is never free. The fleet gets a sea-scan answer that sends hunters after a boat that has fired (hunters PROPOSED; Naval must write them).

8. **Sky r5 Q6, auto-strike default and reserve. YES.** Auto-strike defaults to non-taboo strikes. Nukes now cost warheads, so the 50% stability reserve governs only the strikes still charged in stability (Antimatter, and any strike the builders do not rule nuclear). Yield reads `G.mult.dmg`, which is a buff.

9. **Not charged to me.** Mischief's silo carpet (crossbench section 4) is real, needs 6,500 MP, and the Inspector calls it overstated. I answer it with a vote, not a ruling.

**Tally:** 5 CONCEDE, 1 DEFEND, 1 WITHDRAW. Item 8 answered YES; clean bills (MISSILES-1, -2, -4, -5, -7, -8) need no ruling.

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| MISCH-1 | 3 | CLEAN. The fleet answers strike volume, which is the one thing our auto-fire multiplies. |
| KINETIC-6 | 3 | CLEAN. Enemy columns spread against Lance volume: the answer I want in place of MISSILES-9. |
| MEGA-8 | 2 | CLEAN megaproject. Shield pylons make the dome wall my field-breaker has to beat. |
| DOCKET-1 | 1 | Charged, but it is the matrix home the HGV needs. Vote for the fix: route splash through the damage entry. |
| MISCH-3 | 1 | CLEAN. Doubles counter-weights against any family at 35% of kills, so no missile dominance goes unanswered. |

Total: 10. Own bloc (sky): 0. Own bills: 0.

## 4. Motions

**(a) CAUCUS (sky bloc)**
- **To:** Air council (`air`)
- **Bills merged:** MISSILES-6, MISSILES-7
- **Joint text:** The Interceptor Grid and the Early-Warning Radar become one missile-defence bill: a radar cues every anti-missile battery within its reach, and batteries within 500 px share targets and magazines. Its enemy answer is the bombarder saturation written in Question 2, once, not twice.

**(b) COALITION**
- **To:** Mischief council (crossbench)
- **Bills merged:** MISCH-1, MISSILES-8 (its strikes axis)
- **Joint text:** One strike count feeds both sides: strikes launched in the last 60 s are read into the fleet's intelligence, and above 20 the fleet fields Interceptor Frigates (enemy warships, PROPOSED). The posture reads the same count for its own escalation column, so the player and the fleet see one number.

- **To:** Naval council (`naval`) and Command council (`command`)
- **Bills merged:** DOCKET-14, NAVAL-1, COMMAND-2 (the rail-mobile launcher)
- **Joint text:** Every hidden launcher, silo, mobile truck, boat and rail car, draws one shared warhead stock and reloads from it automatically. A boat is revealed for 10 s after each salvo, and the fleet's sea-scan hunts launches.

- **To:** Energy council (`energy`)
- **Bills merged:** MISSILES-3, DOCKET-1 (kinetic row)
- **Joint text:** The glide becomes the matrix's one kinetic field-breaker, at 35 IC, with 160 point damage and no splash. Non-strategic point rounds are the only player rounds an enemy deflector field soaks, so the glide breaks the field while splash stays with ballistic strikes.

## 5. One sentence

I most want the President to sign **MISCH-1, The Counter-Battery Act**, because the warhead stock, the silo magazines and 100% auto-fire make strike volume the one thing the player gets for free, and this is the only bill that makes the fleet answer volume instead of the player's weapon choice.
