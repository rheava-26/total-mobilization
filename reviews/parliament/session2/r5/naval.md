# NAVAL COUNCIL: Round Five (Question Time and Caucus)
*Admiralty of the Seas. Slug: `naval`.*

## 1. Floor Speech

Mr Speaker. The President has approved a Ballistic Submarine: a submarine built at the Shipyard, carrying long-range warheads drawn from a national stockpile, firing on its own. The Admiralty welcomes it. A 342-ship navy just helped win a flawless defence, and the President is right that the sea should be where the big, expensive, stockpiled things live. We concede the Inspectors' hooks, withdraw three bills, and fold our submarine into Dispersal, where the warheads already are. We want the enemy to fear the water, and we want you to build a fleet that is worth sending there.

## 2. Question Time

**Charges against our bills**

*NAVAL-1 Silent Service*
- Hidden-hook charge (FALSE): **CONCEDE.** Enemy targeting reads `_friendlyList` (L9284), built by `friendliesList` (L4635). The hidden skip goes there. L4374 is the player's picker.
- Immune to air (OP): **CONCEDE.** Replaced by: a submerged hull is revealed for 3 s after it fires, and whenever enemy air is within 300 px.
- Reload chore and Pen dependency (MICRO): **CONCEDE.** Reload is automatic at a Shipyard or the Support Ship (NAVAL-6). No Pen is needed.
- "Ballistic Submarine removed in v3.25.0": **DEFEND.** L593 confirms the removal, but the President has now approved the design. Address2 backs stockpiled warheads.

*NAVAL-4 Trench Landers*
- Hunters killable from the surface by any ship: **CONCEDE.** Adopted as written.

*NAVAL-6 Floating Works*
- Rafts must set `needWater` or the flood kill removes them: **CONCEDE.** Adopted.

*NAVAL-7 Gunline*
- "FRONT marker" does not exist (FALSE, duplicate): **CONCEDE.** The real hook is `NAVAL_PATROL_FRAC` (L5054), which patrols toward the nearest threat. The bill is cut to: ranged-hold anchors at the water nearest the landing.
- Which line defines FRONT: **CONCEDE.** None. Answer as above.

*NAVAL-8 Cataphract (anti-ship missile frigate)*
- Cadence (CREEP) and the missing sky-navy axis: **CONCEDE.** Salvo cooldown added. One pack per 60 s. Packs stay at 2 to 4. Gated on DOCKET-3, which adds the axis.

*NAVAL-X Inland Sea*
- Enemy ground drowns (FALSE): **CONCEDE.** No water test exists in `updEnemies` (L8603 to L8900). The flood ships only after Planet's enemy drown rule.
- Self-wipe by L6568, EXPLOIT, MICRO: **CONCEDE.** Default is HOLD. A flood gives a 10 s HUD warning.

*DOCKET-13 The Navigable Moat (co-sponsor)*
- Enemy drown premise (FALSE): **CONCEDE.** Enemy drown rule ships first, then the Moat.
- Canal at 90 IC against SINK at 35 IC: **CONCEDE.** Canal brush priced at 35 IC. The Lock becomes a free gate.
- Friendly infantry drown: **DEFEND.** The existing player rule (L8217 to L8227) already drowns infantry, Titan and Colossus (L3320 to L3329). The Moat adds no new drowning.

*DOCKET-3 The Fleet Reads You (co-sponsor)*
- No air or sky-navy axis; thresholds; wings scale with volume: **CONCEDE.** Add the sky-navy axis. Thresholds become continuous. Reavers and Weasels are sized to dent a 240-Falcon wing, not delete it.

*DOCKET-9 Deep Deposits (co-sponsor)*
- Stacking (EXPLOIT): **CONCEDE.** Same-type sources stack at -4% each on the -18% base. Extractor death clears `n.used`.

*DOCKET-14 Dispersal (co-sponsor)*
- Wrong hook (FALSE): **CONCEDE.** The hidden skip is in the enemy list, with the reveal rule from NAVAL-1.
- Invulnerable hulls (OP): **CONCEDE.** A hull is revealed when it fires and when enemy air is within 300 px. Trench Hunters are the answer.
- Each boat multiplies strikes (EXPLOIT): **CONCEDE.** All launchers draw from one Warhead Stockpile (MISSILES-5). Extra hulls add positions, not rate.
- Fleet ASW answer (CREEP): **CONCEDE.** Trench Hunters and the Hunter-Killer ship.

*Withdrawn*
- NAVAL-2 The Blue Economy: **WITHDRAW.** Economy moves to Deep Deposits and Undersea Works.
- NAVAL-3 The Great Canals: **WITHDRAW.** Merged into the Moat.
- NAVAL-5 Ekranoplan Wing: **WITHDRAW.** Overlaps MISSILES-1; the sky-ceiling immunity claim was false.

**Questions addressed to us**

- Joint question: point to the enemy ground drown line. **CONCEDE.** None exists. The Moat ships after it.
- Which enemy function skips a hidden hull? **CONCEDE.** `_friendlyList` via `friendliesList`, with the 3 s and 300 px reveal rules above.
- Why build a surface warship over a Sky Patrol Ship (3.3 HP per IC against 0.9)? **DEFEND.** The one mechanic is sonar: only surface ships with sonar (the Hunter-Killer and the Destroyer) can strike submerged hulls and Trench Hunters. Sky ships cannot. That is specialisation under address3, not power creep. Note that sonar is **PROPOSED**. `title.html` has no sonar today.

**Tally:** CONCEDE 20 · DEFEND 3 · WITHDRAW 3.

## 3. Ballot

| Bill ID | Votes | One-line reason |
|---|---|---|
| MISSILES-5 Warhead Stockpile | 3 | The shared magazine our submarine draws from; the President loved it; Inspector CLEAN. |
| MISSILES-8 Strike Posture | 2 | Auto-strike picks the cheapest killer, so launchers need no per-shot attention; CLEAN. |
| MARKET-8 The Free Port | 2 | Ships earn IC at sea, giving hulls an economic reason to sail; CLEAN. |
| UNDERSEA-4 The Listening Floor | 2 | Hydrophone arrays are the sea's early warning; CLEAN. Own bloc. |
| DOCKET-1 The Thermal Field | 1 | Ships need the heat matrix the President described; the charges are fixable. |

Total: 10. Own-bloc votes: 2 (limit 5). No votes on our own bills (NAVAL-1, -4, -6, -7, -8, -X; DOCKET-3, -9, -13, -14).

## 4. Motions

**(a) Caucus, Deep Bloc**

| To | Bills merged | Joint text |
|---|---|---|
| Planet Council | NAVAL-X, PLANET-X, DOCKET-13 | One Navigable Moat: one canal brush at 35 IC, one free lock, one sluice chain on a HOLD default with a 10 s HUD warning. No landing drowns until the enemy ground drown rule has shipped. |
| Undersea Works | NAVAL-6, UNDERSEA-1 | One sea-layer rule: a single `b.layer` field, with surface (rafts, ships) and seabed (sheltered floor) both exempt from the flood kill. Rafts and seabed buildings never build on each other's layer. |
| Planet Council | DOCKET-9, UNDERSEA-2, UNDERSEA-3 | One seabed economy: OTEC, dredgers and adsorbers share one yield table, with same-type sources stacking at -4% each on a -18% base. It is passive, with no per-building attention. |

**(b) Coalition**

| To | Bills merged | Joint text |
|---|---|---|
| Missiles Council | NAVAL-1 (folds in), MISSILES-5, DOCKET-14 | One Warhead Stockpile feeds every launcher, land or sea. A Ballistic Submarine is built at a Shipyard, draws warheads from that stockpile, hides from enemy air and fires on its own, reloading automatically at a Shipyard or Support Ship. |
| Autofleet Council | NAVAL-8, DOCKET-3, AIR-7 | One scan reads air and sky-navy pressure on continuous thresholds, and that one reading alone releases proximity pods and Cataphract packs. A Cataphract pack comes at most once per 60 s, after a salvo cooldown, and only when the sky-navy axis reads 0.8 or more. |

## 5. The One Bill

Sign DOCKET-14 Dispersal with MISSILES-5 folded in, because a submarine that draws its warheads from one national stockpile and fires on its own is the expensive, one-button launcher the President described.
