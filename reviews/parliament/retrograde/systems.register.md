# Seat 14: SYSTEMS, the Clerk's register

The domain is the plumbing: stability, influence, every cap, upkeep, terrain, underground, cities and districts. The Keeper audited 47 items (16 stability, 6 influence, 9 caps, 2 terrain, 5 underground, 7 cities, 2 allies and events). The Keeper proposed 12 changes that are not KEEP, and one dead line inside a KEEP. The Adversary prosecuted six KEEPs and contested most of the Keeper's changes, but agreed with the dead-code sweep and the false-text fixes. The three changes that matter most are: (1) buildings stop costing influence (I3), which the Adversary rejects and which the President should decide first; (2) the permanent district stability penalty (S9), which both papers agree is invisible but disagree on how to fix; (3) the terrain brush (T1), where the one-click-per-210 px problem is real but the price is not yet stated. No entry touches a HELD item. The army cap (C1, HELD) stays a hook; the Adversary asks that its banked-manpower behaviour go into the HELD design.

---

## The register

- [ ] **Buildings cost influence: REWORK**
  Today every placement spends influence and resets influence momentum. Under the change, buildings cost no influence and do not reset momentum; influence goes to research, allies and offers only.
  Concrete: today the cost is round(IC × 0.035) + 2 (+3 per dig level) (infCostOf, L4509), taken from the bank (L4534) with momentum reset (L4535). The Keeper removes both. The IC cost and upkeep stay as the brake. Enemy answer: not needed, no unit gets stronger.
  Adversary: **CONTESTED.** Keep the cost. Lower the coefficient to about 0.02 and exempt anything under about 40 IC. The cost is the "bank, then burst" brake the President's doctrine relies on (ROADMAP L470). The Keeper's replacement brake, upkeep, is inert for rich players (C8).

- [ ] **District stability penalty: REWORK**
  Each lost district adds a permanent +2.5 to the stability loss, and a standard city has four. Under the change, the penalty halves in about 70 s; the −12 for a lost city and the after-action count stay.
  Concrete: cityStabPenalty (L5179) decays 1% per second. Enemy answer (Keeper): stability-heavy players draw more drops. The Adversary found no such link in the code.
  Adversary: **CONTESTED.** Reject the decay. Reconstruction Depots stack (L10504-L10508) and already clear districts with money. Dead cities are skipped (L10506); let Depots rebuild districts in dead cities at 2× IC instead. Decay would also remove the low-stability trigger that Total War needs.
  Adversary: **FALSE CLAIM** on two Keeper figures. "Six dead cities zero out stability" is wrong: 65 − 60 is 5, and with the cap at 100 it is 40 (effStab, L5180). "Phase 4 hits cities harder at low stability" is wrong: tickPhase4 (L7461) does not read stability, and city damage is flat (damageDistrict, L4333).

- [ ] **Society states: REWORK**
  Today society() only repaints the sky and tints the screen (L4171-4176). Only Space Age (machine, L4128) and Superhumans (verdant, L4146) call it, and dystopia is never set. Under the change, society is read from what the player built (machine, verdant, psionic, dystopia), with a small volume-scaling effect each.
  Concrete (Keeper): DYSTOPIA from 8 or more Propaganda Bureaus. If that is too much for this release, cut G.dystopia, society('dystopia'), the +20 cap branch (L8122), the 1984 achievement (L1032) and the event choice (L1147).
  Adversary: **CONTESTED.** Keep the branch until v4.17 and v4.18 decide. The President wants society to become real (ROADMAP L1300, L1013), and the verdict screens are its home. The Keeper's enemy answer is invented (see the FALSE CLAIM on Phase 4 under S9). The proposed +10 influence cap is invisible against 600.

- [ ] **Stability Reserve refill: UPGRADE**
  Each Comms Tower adds 7 to the reserve (L8104). The reserve refills at a flat 0.15/s however many towers exist. Under the change, refill scales with the tower count.
  Concrete: refill = 0.15 × Comms Towers per second. A 15-tower reserve refills in about 47 s, not about 700 s. Enemy answer: the reserve absorbs shocks only; the district penalty and cap losses bypass it, so a siege that wrecks districts still wins.
  Adversary: **CONTESTED.** This is not an honesty fix. The reserve tops stability up to 100, not to the cap (trigger at L8140). With a cap of 86 it lifts stability above the cap, then drift pulls it back and the reserve drains again. A faster refill is a buff with no named answer. Fix the 100-versus-cap behaviour and the HUD tooltip first (L13520), then decide the rate.

- [ ] **Terrain tool (RAISE, LEVEL, SINK): REWORK**
  Each click costs 35 IC and pushes a 105 px feathered edit (doTerrain, L4543-4553). The edit list caps at 220, and the oldest edit then silently reverts (capLevels, L1686). Under the change, the tool becomes a drag brush, the 220 cap goes, and the tooltip is fixed.
  Concrete: hold and drag paints a stroke at a cost per 100 px. Tooltip: "Reshapes the ground. Sink makes water for harbours and moats." Enemy answer: enemy ground units walk around water; they are not stopped. Water-stopping is the v4.18 Drowning (see Missed chains in the Keeper's paper).
  Adversary: **CONTESTED** on the price. One charge per 100 px at 35 IC is more expensive per pixel than today's 35 IC per 210 px. State the price first. Bake the edits into a height array rather than growing the list. The removal of the cap's cost is unproven; no benchmark was run (elevAtRaw, L1676).
  Adversary: **FALSE CLAIM** that LEVEL does nothing a building needs. LEVEL sets height to at least SEA_E + .15 (L4549), and canPlace rejects spots below SEA_E + .02 (L4503). It is the reclaim-land tool. Only "flattens hills" is wrong.

- [ ] **City gun tiers (bDef): UPGRADE**
  Rotary Cannon Works sets tier 1 and Plasma Bastion Works sets tier 2; a city gets 1 + round(w/150) guns (L10457, L10467, L4079-4080). Under the change, each extra Works adds one gun to every city, with no cap, and tier is the highest built.
  Concrete: uncapped +1 gun per Works. Enemy answer (Keeper): bunker-busters and rods hit from above the guns' ceilings, and the Annihilator beam ignores them.
  Adversary: **CONTESTED.** Guns are a fire-rate divisor (cityDefend sets ct.dcd = cfg.rate / guns, L10471). Rotary and plasma are point-defence (cfg.pd), so city guns call acquireIncoming (L10469) and shoot down busters and rods. The Keeper's answer is not what the code does. Ten Works make a 12-gun city that swats the bunker-buster, the threat the President named. Hold until the enemy seat gives a real answer.

- [ ] **Logistics Hub upkeep cut: UPGRADE**
  Each Hub cuts total upkeep by 18%, clamped at 60% (L8119, L4094). Four Hubs reach 72%, so the fourth is wasted. Under the change, the clamp goes and the cut is additive, floored at zero upkeep.
  Concrete: remove the .6 clamp. Enemy answer (Keeper): none needed; upkeep never braked and the IC floor protects. Hubs have 230 HP.
  Adversary: **CONTESTED.** Rule 1 needs a real answer, and 230 HP is thin. Apply the same test to the Research Lab cost floor (L5296) and the unit cost floors (L4466-L4470). Hold until an answer exists.

- [ ] **Superhuman Cadre upkeep: KEEP (optional influence drain offered)**
  Each living Cadre lowers the stability cap by 3 (L8128). The influence drain was removed (comment at L8157). The Keeper offers to add back 0.5 influence/s per Cadre, with income floored at zero. Enemy answer: not applicable.
  Adversary: **CONTESTED** on the offer. The President ordered the drain removed (ROADMAP L961, L972). At 58 Cadres the drain is 29/s against a base of 2/s, a lockout. Keep the cap-only cost. The Adversary also rejects a real −2/s on the Psionic Relay for the same reason.

- [ ] **Upkeep and the IC floor: KEEP (a design hole, President's call)**
  Upkeep lowers income and is floored at +8 IC (L8041, L8118-8121). It is inert for a rich player, which the Keeper calls fair.
  Adversary: **CONTESTED.** Uneasy keep. The tenet names upkeep as the lever against anything too strong, and it does nothing to a rich player. It needs a form that bites without draining the bank. Hold the Hub change (C9) until the President decides this.

- [ ] **Capitulation Crisis: CUT (already scheduled with v4.18 Total War)**
  At effective stability 0.5 or below, the crisis fires once: 30, 45 or 60% of units mutiny, production freezes, and stability is forced up. Four crises in prep end the run as a coup (L8436). Under the change, it is removed.
  What is lost: the forced recovery, the mutiny and the production freeze. Dependents (Keeper's grep): G.crisis gates in placeBuilding and queueUnit (the Adversary corrects these to L4517 and L5252), u.mutiny in updUnits, the CRISIS_* constants (L4474-4481), the HUD word (L13520), the overlay (L12599), tips (L12651, L14152) and the help text (L771, L785). All come out together.
  Adversary: did not contest.

- [ ] **Demolition stability cost: REWORK**
  Demolish refunds 40% of IC and costs a flat 10 stability (demolishSelected, L10571-L10583). Under the change, demolition costs no stability, and a Shift-click demolishes every building of one type in the selected area in one action.
  Concrete: remove the 10 stability cost. Enemy answer: not needed; the change removes a cost, and the 40% refund already existed.
  Adversary: **CONTESTED** in part. The −10 is real friction, though a Comms reserve mostly absorbs it (L8140). Dropping both the stability cost and the influence cost, plus area demolish, lets one misclick erase a base. Charge stability once per action, and build area demolish only if group selection exists.

- [ ] **Component stockpile cap of 60: UPGRADE**
  Heavy Alloy and Rocket Parts each cap at 60 (L8103). A Space Center can pace a big build but cannot stockpile for one. Under the change, the cap rises or goes, and the economy seat sets the number.
  Concrete: the number is for the economy seat to choose. Enemy answer: none named. Any raise needs one before it ships.
  Adversary: no position.

- [ ] **Dangerous research: KEEP (show the permanent half)**
  Each dangerous node adds its sc to the temporary unrest offset (L5326) and to a permanent cap loss (L5340). The nine nodes total 72 points (L4135-L4153). Start is blocked if effStab is below sc + 5 (L5324).
  Adversary: the KEEP stands, but the HUD shows only the temporary −N (L13520) and the manual (L785) never mentions the permanent cap loss. Add a permanent readout beside the warning and Cadre cells.

- [ ] **Stability regen and drift: KEEP**
  Gains are min(0.5, gap × 0.05) per second (L8129). The Keeper says a 12-point loss heals in about 24 s.
  Adversary: **FALSE CLAIM** (small). The gain is 0.5/s only while the gap is 10 or more, then it slows exponentially. From a gap of 10 down to 1 takes about 46 s, so a 12-point loss takes about 50 s.

- [ ] **City death and occupation: KEEP**
  The Keeper says a city at 0 HP costs −12 stability and "kills 45% of nearby units" (L8373).
  Adversary: **FALSE CLAIM** (small). L8375 deals 45% of max HP to each nearby unit. It kills none outright.

- [ ] **Air Command hangar slots: KEEP**
  The Keeper says a Sky capital ship is "blatantly cheap" because of a unitCost bug at L4467. That is for the air and sea seat to decide.
  Adversary: **FALSE CLAIM**. unitCost now reads `d.facKey ? facsForUnit(d) : facsFor(d.domain)` (L4466). The bug the ROADMAP reported (L750) is already fixed. Remove the claim.

- [ ] **HUD influence cell and tooltip: REWORK**
  The cell prints army weight and cap in brackets (hInf, L13517), which duplicates the ARMY cell (L13516). The tooltip says influence "caps your army size" (L854). It does not: the army cap is manpower-driven (armyCap, L4433).
  Concrete: drop the bracket. Tooltip: "Influence buys research and allies. Generated by stability. Saving ramps income up to 3x over about 75 s; any spend resets it."
  Adversary: agrees.

- [ ] **District loss link to stability (K2): REWORK**
  Same decision as the district stability penalty above.
  Adversary: rejects the decay (see above) but accepts a readout of the district penalty in the HUD.

- [ ] **Manual stability lines (L771, L785): REWORK after Total War lands**
  The manual says that at 0 stability you lose. The code gives a recoverable crisis now, and Total War changes it again. Rewrite once, after Total War.
  Adversary adds: L785 also omits the permanent cap loss from dangerous research, and says strikes lower stability. Only taboo strikes do (L8853).

---

## Housekeeping (pure cleanup, approve as one)

- [ ] **Housekeeping bundle: CUT (pure cleanup, no player-facing change)**
  - Psionic Relay `econ.inf: -2` and its "trickles away influence" text (L4065). Never read.
  - `G.res`, `resR` and `mult.res`, plus the leftover `res` cell id (L8102, L8108, L8125, L13237). Nothing reads them.
  - The `.builder` flag guards, about 36 lines. No unit sets the flag.
  - Functions with no caller: nearestIdleConstructor (L4555), countQueued (L5277), prodListFor (L5279), applySafeMode (L994), hideBanner (L12708), tutSwitchTab (L14104), xfFlush (L6364), blip (L1189), autoCamY (L8467).
  - Unused constants: SQUAD_HITBOX_R (L4620) and wyAt (L1738).
  - `STRIKE_STAB_FLOOR = 0` (L8855). Its Math.max is a no-op.
  - Comments at L8131 and L8134 that wrongly say Comms, Propaganda and Radar bank a reserve, and that the cap is "hard at 100". Text only.
  - CLAUDE.md, three stale points: Cadre influence upkeep (none), mechanical units off the cap (they are not), and dangerous research "recoverable" (half is permanent). Doc only.
  - Adversary: verified and agrees. Not included: the dystopia branch (contested under S8) and the EVENTS shell (kept for v4.18).

---

## Missed items (found by the Adversary, not audited by the Keeper)

- [ ] **Stalemate Watchdog (L4482-L4491, L8398-L8407): decide.** A hard 900 game-second cap ends a winning invasion as a draw, and a 240 s drought timer also fires. Check it against the President's "huge army obliterates the invaders" fantasy.
- [ ] **Research Lab cost floor and speed stack (L5296-L5297): decide.** Cost is floored at 0.3 and speed is uncapped. The ROADMAP calls it the strongest influence lever, so it belongs in this seat.
- [ ] **Unit cost floors (L4466-L4470): decide.** The `Math.max(.22, ...)` and `Math.max(.1, ...)` floors are the same kind of cap as the Hub clamp. Decide them with C9.
