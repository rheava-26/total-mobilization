# Seat 11: STRIKES. The Keeper's paper

*Scope: every strategic strike, the silo and the two dispersed launchers, the munitions and warhead stockpile, AUTO fire, strike costs. All line numbers are `title.html` on this branch (v4.16.0, 14,804 lines). v4.18 Desperation is not on this branch; I audit only where it will meet the strikes.*

## Opening

I keep the strikes seat. This is where the President's "say yes" is loudest: one button, a sky full of fire, an economy that turns factories into warheads. The domain is in better shape than most. The munition stockpile and magazines (L8906-8973) are a clean volume system: build more plants, get more rounds, no cap on buildings. But three things are rotten. The stability layer (`taboo`, `stab`, `STRIKE_STAB_FLOOR`) is a half-dead system that v4.18 is about to bury. AUTO is per-launcher and so breaks the One-Button Law. And AUTO will happily fire the wrong strike at the wrong place (EMP on your own base, a nuke on top of your own line, a Combat Drop onto enemies). The nuclear doctrine the President floated attaches cleanly to the stockpile, and I mark every hook below.

One correction to the brief and CLAUDE.md: the **Arsenal Ship is not a launcher**. It is a plain naval gun ship (`battleship`, L3824, no `launcher` flag). The v3.25.0 changelog (L620) removed the dispersed launchers; the TEL and Submarine came back later as `launcher: true` units (L3812-3813). Dispersed launchers are the TEL and the Ballistic Submarine only.

---

## The audit: strikes (`STRAT`, L8840-8851)

Common rules read in code: every strike needs a ready site (`siteReady`, L8931), IC (`stratCost`, L8852, x0.7 with a held uranium deposit), and, if it has `mun`, one loaded round from that site's magazine (`launchStrike`, L8988-8989). There is **no range**: any launcher hits any x on the 6,000 px strip. Cooldown `cd` is per site, ticked at L10519 (buildings) and L8960 (units).

### Heavy Guided Missile (`ballistic`)
- **Does:** 35 IC, 5 s cooldown, 1 round. A `stratmis` that climbs, burns to 1,400 px/s, coasts, and bursts as `detonateHE` (R 150, 360 dmg, L9017, L9641).
- **Verdict: KEEP.**
- **Why:** The cheap workhorse and the right shape for volume: 100 silos each throwing one every 5 s is the fantasy. Its `stab: 5` is a dead number (not taboo, so `stratStab` returns 0, L8853).
- **Clean-up:** drop the dead `stab` field. The `ds` ends with "no special resources needed", which is a comparison and breaks the text rule; end it at "no fallout".

### Nuclear Strike (`nuke`)
- **Does:** 60 IC, 7 s cooldown, 1 warhead, needs a built Uranium Enrichment (`bReq`, L8842). `detonateNuke`: R 230, 720 dmg, crater (L9612-9625).
- **Verdict: UPGRADE** (this is where the nuclear doctrine attaches; see the section below).
- **Why:** The strike is fine. The gate is wrong: `bReq: 'uranenrich'` forces a uranium deposit (Enrichment has `srReq: 'uranium'`, L4069). The President's own complaint (bad-list item 6) is that strategic resources should grant bonuses, not be requirements.
- **Change:** gate it on `warheadplant` (L4077) instead. Uranium stays the fast, cheap route. Reactor plutonium becomes a slow but real route.
- **Also:** a prep-phase nuke triggers the WW3 egg (L9001). KEEP the egg (see its own entry).

### Kinetic Lance (`kinetic`)
- **Does:** 40 IC, 5 s, 1 round, needs a Tungsten Rods satellite in orbit (`unitReq: 'rods'`, checked at L8856). A `krod` falls at 640 px/s; `detonateKinetic` R 118, 620 dmg (L9626-9632). The rod unit is not consumed.
- **Verdict: KEEP.**
- **Why:** Cheap, precise, tied to the Space seat. ROADMAP (L707) already flags it as the one to watch if the cooldown ever goes. The enemy's answer is the Interceptor Frigate and point defence (`pdLanceHit`, L10648, `STRAT_MSL_HP` 90, L5401), which chew its HP.
- **Hook:** the v4.17 Long Gun and monumental Orbital Gun overlap this role. Keep Kinetic Lance as the always-available volume version; do not let the Long Gun replace it.

### Cluster MIRV (`mirv`)
- **Does:** 55 IC, 6 s, 1 warhead, same gate as the nuke. A lob that deploys at apex into 6 `subbomb`s spaced 64 px apart (L9015, L11144-11148).
- **Verdict: KEEP, with the gate change above.**
- **Why:** The only strike that paints a 384 px strip. It is specialisation against ground columns, which is the point. The sub-bomb damage lives in the subbomb branch; I did not audit that number.

### Micromissile Barrage (`micromissile`)
- **Does:** 45 IC, 6 s, 1 round, needs Microrockets research. 3 carriers fan over 180 px and each bursts into 6 homing micro-missiles (L9016, L11150+).
- **Verdict: KEEP.**
- **Why:** The anti-swarm and anti-drone strike; real specialisation. Dead `stab: 8`. The `ds` ends in "(req Microrockets)", which the text rule forbids (the lock line already says what it needs).

### Firestorm (`firestorm`)
- **Does:** 50 IC, 6 s, 1 round, `taboo`, 10% stability (L8846). Spreads to R 340 over 4 s, burns 15 s, 120 hp/s on enemies and **70 hp/s on your own units** (`FIRESTORM_*`, L9633-9640).
- **Verdict: REWORK.**
- **Why:** v4.18 removes the stability cost, and the `ds` says "680 px" which is the diameter of R 340; fine, but a unit-damage friendly-fire fire that sits for 15 s is the strike most likely to cook your own line when AUTO picks a cluster next to it.
- **Change:** once stability is gone, price it in Fear (see Fear section) and have AUTO keep a safe distance from your own ground units (rule under AUTO).

### Antimatter Strike (`antimissile`)
- **Does:** 80 IC, 14 s, no round, 30 antimatter, needs Antimatter research and an Antimatter Extractor (L8847, L9648-9658). R 300, 1,100 dmg.
- **Verdict: KEEP.**
- **Why:** The wide-and-rare tier. Gated by extractor output, not a stockpile, so it scales with how many extractors you build. The legacy key name `antimissile` is noted in code; leave it.

### Mind-Forge (`psilance`)
- **Does:** 90 IC, 12 s, no round, 200 antimatter, needs Antimatter + Telekinesis research and a held Uranium node (L8848, `firePsiLance` L9576). A full-height column, R 120 beam for 2.5 s.
- **Verdict: KEEP.**
- **Why:** The "do the unthinkable" button, and the only strike with a uranium *requirement* (`srReq`). That is the one place uranium is a gate, and it is a good place: late, specialised, once a node is held. Its `ds` ends "Can't be spammed", but the 200 antimatter (cap 300) already says so.

### EMP Burst (`emp`)
- **Does:** 50 IC, 8 s, 1 warhead, no research gate at all (L8849, `detonatePlayerEmp` L9659-9667). R 850: enemy drones fall, other hostiles fire at x0.35 for 10 s; **your own unburied buildings in range go offline** unless a Data Center is within 400 px.
- **Verdict: REWORK (AUTO guard) + KEEP the strike.**
- **Why:** It is a great opening-barrage answer. But AUTO can fire it every 8 s with no regard for your own power plants and turrets (see AUTO bug A1). It is also the only warhead strike you can take on pure reactor plutonium, which is accidental (`bReq` absent).
- **Change:** AUTO only fires EMP when at least N drone-family enemies are in the R 850 circle (N = 30), never when more than half of your surface DEF buildings in range have no Data Center cover. The manual button stays unlimited.

### Combat Drop (`airdrop`)
- **Does:** 55 IC, 7 s, no round. Spawns 3-4 of YOUR units at the target by era (L9006-9012). It is called a strike but is a reinforcement.
- **Verdict: REWORK.**
- **Why:** `launchStrike` charges IC only. The drop branch calls `spawnUnit` directly, with no manpower and no army-cap check, so 55 IC buys 3-4 units free of your manpower economy (the Aegis Infantry costs 30 IC alone). It can also be set to AUTO (L9779 does not exclude it), and AUTO aims at the *enemy cluster*, which drops your own troops onto the enemy.
- **Change:**
  1. Remove `airdrop` from AUTO (no standing toggle for it).
  2. Charge the real unit manpower, or count it against the army cap, so it competes with factories rather than bypassing them.
  3. Keep the manual drop; its job is plugging a hole on a far flank.
- **Is it blatantly overpowered?** Not shown yet. Proof needed before any nerf: count units gained per 100 IC against the factory path. Until that run, the AUTO exclusion is the safe fix.

---

## The audit: launchers

### Missile Silo (`silo`, L4027)
- **Does:** 420 IC, 130 MP, `strat: true`, magazine 3, reloads 1.5 s per round from the national stockpile. Can be buried (`ug` reload x1.25, L8963).
- **Verdict: KEEP.**
- **Why:** The anchor. Scales with volume (each silo adds its own 5-14 s cooldown lane), which is exactly the tenet. The enemy answer is that buster missiles hunt `fallout` buildings first (`busterScoreBase`, L9492).

### TEL "Anvil" (`tel`, L3812)
- **Does:** 300 IC, 14 MP, ground launcher, magazine 2, reload 2 s, any strike from wherever it stands (no strike range, so it dodges pre-aimed bombardment).
- **Verdict: UPGRADE.**
- **Why:** On a one-dimensional ground, a mobile launcher is dispersal, not reach. Because no strike has a range, a TEL does nothing a silo does not, except survive. The Davy Crockett idea gives it a real job (below).
- **Change:** introduce the **tactical** class (below) and make the TEL the only launcher that fires it, from within a short reach of the front.

### Ballistic Submarine "Deep" (`sub`, L3813)
- **Does:** 560 IC, 22 MP, naval, submerged, magazine 6, reload 2.5 s, "takes less than half damage".
- **Verdict: KEEP.**
- **Why:** The big-magazine, hard-to-kill launcher, and a sensible sea use for your warheads. Check with the Air/Sea seat that submerged really means unhittable by the enemy's ground and air; I did not audit that.

### Arsenal Ship (listed by the brief)
- **Verdict: NOT A LAUNCHER.** Plain gun ship (L3824). Delete the claim from CLAUDE.md (the Clerk should note it).

---

## The audit: munitions, warheads, costs

### The conventional stockpile (`MUN_*`, L8911-8914; `tickLaunchers`, L8951)
- **Does:** `G.munitions.conv` starts at 6, trickles 0.15/s, +0.3/s per Munition Factory (L4078), storage 20 + 20 per factory.
- **Verdict: KEEP.**
- **Why:** It scales with volume and pays upkeep in plants, not a cap. The `ds` on the Munition Factory is two bonuses glued together (cheaper units and a round-maker); fine.
- **Fix:** the manual (L797) says "More plants mean more rounds, with no cap", but storage is a ceiling (`capC`, `capN`, L8921). It is fine as design (storage you build) but the sentence is false; say "more plants mean more rounds and more room to store them".

### The warhead stockpile and Warhead Plant (L4077, L8920, L8957)
- **Does:** each plant assembles 0.06 warheads/s; flow is `min(fissile, assembly)`. Fissile is 0.05/s per Enrichment on a held uranium node plus 0.008/s per Power Plant (`WH_PP`). Each warhead costs 12 manpower (`WH_MP`). Storage 2 + 6 per plant.
- **Verdict: UPGRADE.**
- **Why:** The design is right and uncapped. Two defects: (1) if manpower is under 12, `nacc` sits at 1 and production silently stalls; the HUD chip (L13522) never says so. (2) Plutonium (Power Plants) is a real fissile route, but it only feeds EMP today because Nuclear and MIRV still demand Enrichment.
- **Change:** chip shows "WARHEADS STALLED: NEED MANPOWER" and "FISSILE: x/s of y/s"; rework the gate per the nuclear section. Enemy answer: the Warhead Plant is `fallout: true` (L8367 detonates a firestorm when destroyed) and buster-priority 92; your arsenal is the thing they hunt.

### Uranium Enrichment (`uranenrich`, L4069)
- **Does:** `srReq: uranium`, 0.05 warheads/s of fissile feed, +40% Power Plant output (`ppBonus`, L8101), fallout if destroyed. Unlocks Nuclear and MIRV.
- **Verdict: UPGRADE** (becomes the *fast* fissile route, no longer the gate).
- **Why:** Fits the President's "bonus not requirement" fix. The Power Plant bonus is already a nuclear-powered-economy hook.

### Uranium (the resource) (`SR.uranium`, L3788; `munCensus`, L8919)
- **Does:** while an extractor holds it, strikes cost 70% IC and taboo strikes cost 60% stability; `G.owned.uranium` is refreshed once a second.
- **Verdict: KEEP.**
- **Why:** A true bonus. Once strikes cost no stability (v4.18), the "softens stability" half dies and the manual line (L799) and the loading tip (L12644) are dead text. See Broken.

### Strike costs (IC, cooldown, uranium discount; `stratCost` L8852)
- **Does:** flat per-strike IC, flat cooldown, one 0.7 multiplier.
- **Verdict: KEEP.**
- **Why:** IC cost is small beside a round and a cooldown, so the real limits are rounds and silos. That is volume scaling done right. Do not add rising costs.

### Stability cost layer (`taboo`, `stab`, `stratStab` L8853, `STRIKE_STAB_FLOOR` L8855, `desperate` L8990, AUTO check L9781, UI L8979/L9055)
- **Does:** only Firestorm (10), Antimatter (18) and Mind-Forge (24) are `taboo` and spend stability; the rest have dead numbers.
- **Verdict: CUT** (matches the signed v4.18 "strikes cost no stability").
- **What is lost:** the only brake on firestorm/antimatter/Mind-Forge spam. Replace the brake with Fear, not a cap (see Fear).
- **What depends on it (grep):** `stab:` fields on every STRAT entry; `stratStab` (L8853, called at L8978, L9054, L9073, L9721, L9726, L9781, L8986); `STRIKE_STAB_FLOOR` (L8855, L8991); `desperate` (L8990, L9018); the `⚠ LOW STABILITY` toasts (L9073, L9721, L9726); the `-N% stab` badge (L8979, L9055); AUTO's `sc > 0 && G.stab <= sc + 5` skip (L9781); manual text L797, L799, L859 tip, L12644 loading tip, L14543 tutorial body ("every strike costs Stability").

---

## The audit: control (AUTO, Arm All, aim, panel)

### AUTO fire (`tickAutoStrikes` L9773, `toggleAutoStrike` L13437, `siteWant` L8943)
- **Does:** a launcher with `autoStrike` set fires the instant it has a loaded round, ready cooldown and IC, only in the invasion phase (L9774). The toggle works on `G.sel` only: one launcher at a time.
- **Verdict: REWORK.**
- **Why:** This violates the One-Button Law as it scales. 50 silos mean 50 select-and-toggle clicks, and every new silo needs the same again. It is the system the President wants the most (watch the army win), and it needs one standing order.
- **Change:** a **STANDING FIRE ORDER** on the strike panel: one row per strike type with `OFF / AUTO`, applied to every launcher including ones built later; the per-site toggle stays as an override. Default for a new silo is the national order.
- **Bugs found (A1-A4):**
  - **A1.** AUTO can be set to EMP (no guard) and EMP knocks out your own buildings (L9663-9664).
  - **A2.** AUTO can be set to Combat Drop and aims it at the enemy cluster (L9779-9786 has no `drop` exclusion).
  - **A3.** AUTO has no friendly-fire guard. `areaDamage` (L9582) hurts your units at full damage, and your buildings at 55%. The cluster centroid can sit on your own line; Firestorm's 70 hp/s on units (L9640) is worse.
  - **A4.** AUTO targets exclude re-entry enemies (L9755, L9760) but the missile itself airbursts on anything within 46 px after the climb (L11144); fine, but it means AUTO nukes get wasted on a single fast drone near a cluster centroid. Strongest-target mode on a single boss is the better use of a nuke.
- **Guard (applies to AUTO only, never manual):** skip a target if the nearest own unit or building is within `blast radius + 40 px` (nuke 270, HE 190, antimatter 340, firestorm 380, MIRV strip 230, EMP: skip if >half your surface DEF would go dark). This is not a nerf: the strike still fires at the next cluster. Enemy answer: none needed, it is a safety rail.

### AUTO target mode: Biggest cluster / Strongest target (`siteMode` L8934, `stratMode` L13437)
- **Does:** one standing choice per site, 300 px HP-weighted bins, claim ledger so many silos spread (`pickSpreadTarget` L9757).
- **Verdict: KEEP.**
- **Why:** This is the One-Button-correct shape: one choice, automatic. The claim ledger is what lets 100 silos not dogpile. Put the same mode choice into the Standing Fire Order too.

### ARM ALL and spread fire (`armSiloAll` L9723, `launchTargeting` L9028)
- **Does:** SHIFT-click or ⚡ arms every loaded launcher; one aim, 0.15 s stagger, per-launch cost (L9036).
- **Verdict: KEEP.**
- **Why:** The "counterbattery" button, and spread fire is smart. Silent bug: if IC runs out mid-queue, later launches only toast (L8987) and the queue entry is lost without telling you how many fired; also a unit launcher in the queue that has no round just toasts. Add one summary toast, "7 of 12 fired".

### Strike aiming and confirm (`strikeAimPoint` L8858, `confirmStrike` L13434)
- **Does:** snaps to an airborne enemy within 64 px, else airburst if well above the ground, else ground. Touch needs a second tap.
- **Verdict: KEEP.**
- **Why:** "No fat-finger nukes" is correct and survives. Missing: no ring of the blast radius on your own units while aiming (see Missed chains).

### Strike panel and launcher panel (`buildStrikePanel` L9050, `sitePanelHtml` L8974)
- **Does:** every strike with cost, round type, cooldown, how many are loaded, ⚡ arm all; per-site panel with magazine, AUTO, mode.
- **Verdict: UPGRADE.**
- **Why:** The panel lists all 10 strikes in one tall column including ones that cannot ever fire, and has hotkeys only for the first 10 (L9062). With the standing order above, add a per-type "N sites on AUTO" count.

### Strike ETA (`strikeEta`, L8879)
- **Does:** an offline copy of the flight model so the aim label shows true time to impact.
- **Verdict: KEEP.**
- **Why:** It is honest and cheap. Risk: it duplicates the flight constants (L8884 vs L11126), so a change to one will drift from the other. Share one `STRATMIS` const.

### Repeat-last-strike hotkey (`kbReadySilo`, L13718)
- **Does:** repeats the last strike by key.
- **Verdict: UPGRADE (bug).**
- **Why:** `kbReadySilo` checks only buildings (`b.d.strat`), so with TELs and subs alone it says "NO SILO READY" (L13723) while `launchSites()` has plenty. Use `launchSites()`.

---

## The audit: systems that touch strikes

### WORLD WAR THREE easter egg (`triggerWW3`, L9674; hook L9001)
- **Does:** a nuke in PREP drops stability 90%, rivals salvo back, joke victory.
- **Verdict: KEEP.**
- **Why:** Spectacle and a joke the achievement "Oops" (L1042) depends on. With "no stability cost for strikes" the 90% hit at L9677 still fires (it is separate). Note the interplay: after v4.18 a prep nuke would be free except for this; that is fine.

### Fear's strike axis (`fearStrikes60` L7523; `FEAR.K_S` 0.25, `CAP_S` 1.0 L7517; Interceptor Frigate L7687)
- **Does:** Fear's third term is `0.25 × log2(1 + strikes in the last 60 s)`, capped at 1.0, so 15 strikes a minute hit the cap. Past that, strikes add no more Fear. The Frigate answer (axis `strikes`, need 0.5) swats about 2 of your missiles a second within 500 px.
- **Verdict: UPGRADE.**
- **Why:** Every strike counts as 1, so a Heavy Guided Missile weighs the same as an antimatter warhead. When stability stops being the brake, Fear is the only voice left on heavy ordnance.
- **Change:** weight the log by class when pushing to `_strikeLog` (L8992): HE/Micromissile/Kinetic 1, MIRV/Nuke/EMP 2, Firestorm 2, Antimatter 4, Mind-Forge 6. That is the enemy buff that **answers** the dropped stability cost (the fleet commits answers to your strongest force), and it respects "no power creep" since it only scales with what you chose to use.

### Strike point defence (`pdLanceHit` L10648, `STRAT_MSL_HP` L5401)
- **Does:** strategic rounds have 90 hp; each enemy PD lance does 30.
- **Verdict: KEEP.**
- **Why:** Mass wins by saturation, never by individual strength. That is the tenet. A spam of 100 silos saturates 2/s of Frigate point defence.

### Strike achievements and After-Action (`G.ach` L8996-8999, `G.stats.strikes` L8993, AAR L12954)
- **Does:** "This Will Have No Long-Term Consequences" (10 nukes), "Oops", "I Forgot to Research" (20 Heavy Guided Missiles); strikes by type in the report.
- **Verdict: KEEP.**
- **Why:** Cheap, funny, tied to the egg. The Frontend seat owns the screens.

---

## The nuclear doctrine: where it attaches

The President floated Cold War tactical nukes (the Davy Crockett) and "nuclear-powered everything". Everything below reuses code that exists today; nothing needs a new currency.

1. **A third round class, `tac` (tactical warhead).**
   - Add `tac` to `MUN_*` (L8911-8914), `munS`, `munCensus` (L8916), `siteMag` (L8926), `siteWant` (L8943) and `sitePanelHtml`.
   - A Warhead Plant makes it at a cheaper fissile cost (for example 1 tactical per 0.25 warhead of fissile) so the Cold War stockpile of "hundreds of thousands" fits the volume tenet.
   - **Strike `tacnuke`:** 20 IC, 3 s cooldown, R 120, 260 dmg, no crater, no `taboo`. `detonateNuke` (L9612) already scales by constant `R`; add a `detonateTac` copy.
   - **Reach.** This is the one strike with a **range** (the first strike with a `reach` field): about 700 px from the launcher, so it is a front-line weapon, not a map-wide one. That makes the TEL (L3812) the natural carrier, and finally gives the TEL a job a silo does not do.
2. **Davy Crockett unit** (ground, L3812 pattern): a two-man launcher squad, `launcher: true`, `mag: 1`, `reloadT` long. Built at the Factory; fires its tactical round via the standing fire order, so one click covers a thousand of them (the One-Button Law).
   - **Enemy answer:** the fleet's walls and ground tanks sit inside 700 px of your line, so it is a defence weapon with an obvious counter: the Earthbreaker and the Land Leviathan out-range it, and they are the ones it gets used on.
3. **Fallout.** `b.d.fallout` and `igniteFirestorm` (L8367) already turn a destroyed reactor into a fire. Tactical nukes should leave a small, short fire patch (R 60, 6 s, same code), so "I used a nuke on my own line" costs something real without adding any cap.
4. **Nuclear-powered everything.** The existing hooks:
   - `Power Plant` counts toward fissile (`WH_PP`, L8914): more reactors means more warheads.
   - `Enrichment` gives `ppBonus` +40% (L8101): reactors are already a nuclear economy.
   - Add a **nuclear unit/building tag** (`nuclear: true`) for the carriers, submarines, reactors and the Antimatter Dreadnought, with an upkeep paid from income (`upkeep from income, never the bank`) and a fallout burst on death. That is the cost that lets you keep scaling without a cap.
   - **Enemy answer:** buster missiles already rank `fallout` buildings at 92 (L9492); nuclear-powered things become priority targets and bigger bangs when they die.
5. **Warhead gate.** Re-gate `nuke` and `mirv` on `warheadplant`, not `uranenrich` (Nuclear Strike entry). A Warhead Plant on 125 Power Plants gives one warhead per second of fissile (0.008 × 125), so a pure reactor economy becomes a viable, slower, uranium-free doctrine.
6. **v4.18 meeting point.** Deadman Charge, HA-EMP and Reactor Overload (Desperation) all want a warhead or a reactor. Reactor Overload is natural for the `nuclear` tag. Keep `tac` out of Total War's cost cuts so the new class does not double-dip.

---

## Dead weight

- `stab` numbers on `ballistic`, `kinetic`, `micromissile`, `airdrop` and the 0s on `nuke`, `mirv`, `emp`: never read (L8853 returns 0 unless `taboo`). The whole `stab`/`taboo`/`desperate`/`STRIKE_STAB_FLOOR` stack goes with v4.18.
- The long block comment at L8854 that defends a hard block that no longer exists.
- Loading-screen tip L12644 and tutorial body L14543 still tell the player strikes cost stability.
- `Missile Silo` `ds` at L4027 says "Set it to auto..."; that is fine, but the HUD tip (L859) "Strikes cost stability" is stale.
- Arsenal Ship listed as a launcher in CLAUDE.md and the brief (L3824 shows it is not).

## Broken or invisible

- **A1-A4 above:** AUTO EMP knocks out your own base; AUTO Combat Drop lands troops on the enemy; AUTO has no friendly-fire guard.
- **Combat Drop** (L9006) spawns units for IC alone: no manpower, no cap.
- **Warhead stall is invisible:** with under 12 manpower the plant just stops (L8957); the chip shows `+0.00/s`.
- **Manual L797** says the Enrichment makes warheads and "no cap"; it is the Warhead Plant, and storage is a ceiling.
- **Manual L799 and tip L12644** say uranium softens the stability cost "of every strike"; it only ever did so for taboo ones.
- **`kbReadySilo`** (L13718) ignores TELs and subs.
- **ARM ALL queue** drops launches silently when IC runs out.
- **EMP** is warhead-only with no research gate, so a Warhead Plant on plutonium alone gives EMP but no nukes (L8849 vs L8842).
- **Strike ETA** duplicates the missile model; the two copies can drift (L8884 vs L11126).
- **ds style:** Heavy Guided Missile, Micromissile ("(req Microrockets)") and Mind-Forge ("Can't be spammed") break the text rule.

## Missed chains

- **Strikes to Fear:** all strikes weigh 1, so the heavy ones are not feared more (see Fear entry).
- **Strikes to the Siren Net / cities:** your own nukes should never hurt your own districts; `areaDamage` does not touch cities, but buildings take 55% (L9588). ROADMAP says v4.18 fixes "own-nuke stability leak"; confirm friendly buildings stay damaged on purpose.
- **Silo to Rail Hub / Tunnels:** a buried silo reloads x1.25 (L8963); a silo on the Rail Hub could pull rounds with no stockpile trip. Idea, not a request.
- **Uranium to everything:** now it only discounts IC and gates two items. Tie it to the nuclear tag: held uranium makes every `nuclear` unit cheaper upkeep.
- **Power Plants to warheads:** the reactor route is real but invisible; the chip should show it (see Warhead entry).
- **Aim to blast radius:** the aim reticle should draw the strike's blast ring and shade your own units inside it; that is how a player learns the AUTO guard.
- **Antimatter and Mind-Forge to Desperation (v4.18):** both are WMD-class; HA-EMP and Deadman Charge compete for the same warheads. Decide one shared warhead pool.

## The Keeper's top 5

1. **STANDING FIRE ORDER for AUTO.** One order per strike type for all launchers, with the cluster/strongest choice, applied to new launchers. It fixes the One-Button violation at L13437 and is the single biggest quality-of-life win in this seat.
2. **Guard AUTO.** Remove Combat Drop from AUTO, gate AUTO EMP on a drone count and own-base cover, and add the friendly-fire distance rule to every blast. Fixes A1-A3 without nerfing a single manual strike.
3. **Re-gate Nuclear/MIRV on the Warhead Plant, not Enrichment.** Uranium becomes the fast route, plutonium the slow, uranium-free route. Honours "resources grant bonuses, not requirements" and lets Nuclear exist on any map.
4. **Replace the stability brake with Fear weights.** When strikes go free (v4.18), weight `_strikeLog` by class so heavy ordnance still draws the fleet's answer. Delete the whole `taboo/stab/desperate` stack and its stale text in the same pass.
5. **Add the tactical nuke and Davy Crockett (class `tac`, 700 px reach, TEL carrier, short fallout patch).** It is the nuclear doctrine's front door, gives the TEL a reason to exist, and rides on the existing stockpile and AUTO.
