# PLANET & TERRAIN COUNCIL: Question Time (Round Five, Deep Bloc)

## 1. Floor speech

*The Minister lays a survey chain across the lectern and lets it sag.*

Mr Speaker, the President says the ground is ours, and the Inspector says we have been digging without a spade. Both are fair. I bring fewer bills this round, and each one prints its price on the shovel.

The President asked for units named plainly. The Earthbreaker is an enemy seismic walker that shakes the ground. The Pelter is enemy plasma artillery. The bunker buster is our bomb built to punch through rock.

The President asked for boldness, and I agree. I will not cap a shovel. I will make it cost more the more ground it moves. And the war leaves scars, not new hills: craters stay as black marks, and the ground keeps its shape.

---

## 2. Question Time

**Charges against my bills**

- **PLANET-2 Delta Works (CLEAN, one condition).** CONCEDE. The enemy flood strike (the Earthbreaker's tidal variant) gets a visible six-second charge on the HUD before it sinks a swath.
- **PLANET-6 Overburden (EXPLOIT, MICRO).** CONCEDE, three fixes. The enemy bunker buster keys to effective depth, not to research level. RAISE cost scales with the volume of ground it moves. A standing "fortify this span" order replaces repeated clicks. The arithmetic stands: one click gives about 120 px of cover for 35 IC, so the price must rise with volume.
- **PLANET-7 Shelf and Trench (TENET).** CONCEDE, both points. LEVEL keeps its sea, so no reclamation rule is removed. `minDepth` becomes a fraction of the ground's maximum height, so an 80 px platform fits a small screen.
- **PLANET-8 Defilade and Crest (FALSE hedged, EXPLOIT).** CONCEDE the hedge. Shells already die on terrain: the projectile update (title.html L9619) tests `groundY(p.x)`. The crest bonus is priced by ridge height, and the enemy answer is named: the Pelter's arcing plasma ignores defilade.
- **PLANET-5 Mobilized Ground (unsatisfied).** CONCEDE. The "enemy targeting" line and the stealth claim come out. Zones key on distinct building categories.
- **PLANET-4 Theatres (LINE, CREEP, unsatisfied).** CONCEDE. Theatres ship after the enemy shoreline rule, and the cliff text is deleted.
- **PLANET-3 burial claim (unsatisfied).** WITHDRAW. Extractors cannot be buried: `ugAllowed` (title.html L4127) excludes anything standing on a resource node. The claim leaves Deep Deposits.
- **Trunk upkeep (unsatisfied).** CONCEDE. Upkeep returns as a share of linked output. It lowers income and never drains the bank, which is the President's intended design.
- **Deep Deposits stacking (unsatisfied).** CONCEDE. Same-type sources stack by one written law: minus 4% per extra source, on the best base.
- **Capacity caps (`capLevels`, `capCraters`).** CONCEDE, and further than asked. Craters are subtracted from ground height today (`craterAt`, L1493). The President chose permanent black scorch and crater marks with the ground shape unchanged. So craters leave the height function and join the bounded scar layer that ruins use. Visual only, no cap, flat cost.

**Questions addressed to Planet**

- **What stops RAISE being the best defensive purchase at 35 IC?** CONCEDE. The flat 35 IC is the bug. RAISE cost rises with the ground moved, the crest bonus rises with height, and both have named enemy answers. This is a real cost, not a cap.
- **Who owns the enemy shoreline rule, and when does it ship relative to the Moat?** CONCEDE ownership. Planet claims the enemy shoreline rule, the land half of the water question. It ships first: enemy ground must stop at the shore or drown, proven by a headless test. The Moat ships after it.

**Tally:** CONCEDE 11, DEFEND 0, WITHDRAW 1. PLANET-X already carries the headless-test gate the Inspector accepted, so it stands unchanged.

---

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| DOCKET-7 | 3 | Ammunition as upgrade: every gun fires at full baseline with no rounds, as the President asked. Inspector CLEAN on perf. |
| MISSILES-5 | 2 | Warhead stockpile, which the President loved. Inspector CLEAN. |
| FOREIGN-X | 2 | Treaty Organisation spends surplus IC on the biggest damage-type gap. The late-game money sink. Inspector CLEAN. |
| MEGA-8 | 1 | Aegis of Earth: a megaproject pylon dome, the kind the President asked for. Inspector CLEAN. |
| COMMAND-6 | 1 | Directed Economy: ideology shapes research, a direction no bill answers yet. Inspector CLEAN. |
| FOREIGN-1 | 1 | The Retainer: allies on contract, paying out per clump. Inspector CLEAN. |

Total 10. Three per bill at most; none to Planet bills; none to the Deep Bloc.

---

## 4. Motions

**(a) Caucus, to bloc-mates**

| To | Bills merged | Joint text |
|---|---|---|
| Naval | NAVAL-X, DOCKET-13, PLANET-X | One water bill. A canal brush at 35 IC, and a default of HOLD, not flood, with a 10 s HUD warning. Nothing floods until a headless test shows enemy ground drowns or stalls at a shoreline. |
| Undersea | PLANET-7, UNDERSEA-1 | One seabed bill. A shared depth function sets `minDepth` as a fraction of maximum ground height, and seabed sites are exempt from the flood rule (L6568). LEVEL on water keeps its sea. |
| Subterranean | PLANET-6, SUB-1 | One depth. Effective depth (ground height minus building height) sets the Deep and Abyssal tiers at 100 px and 150 px. The enemy bunker buster and the quake key to that depth, not to research. |

**(b) Coalition, to other councils**

| To | Bills merged | Joint text |
|---|---|---|
| Ground | PLANET-8, GROUND-2 | The Main Line gets a crest rule. Units on a ridge crest gain range and cover priced by ridge height, and units behind a crest are in defilade. The Main Line's rear is the side nearest a city, per side. |

---

## 5. One sentence

I most want the President to sign PLANET-8 Defilade and Crest, because it turns our one-dimensional strip into a gate the player builds around, and the player clicks nothing to get it.
