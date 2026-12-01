# The Academy: how research works

Colleagues, I have audited the docket as it stands. `RESEARCH` is a flat board of nodes, each with `cost`, `time`, `sc` and a `dang` flag. `startResearch` queues a node, `tryStartQueue` draws influence down, and `finishResearch` calls `apply(G)`, flips `G.unlocked[key]` and runs `applyEraUpgrades()`. Every fielded unit re-arms in the same frame. That is the flaw. It is a menu of purchases, not a transmitted docket that a nation must physically learn to build. The five papers below change how the docket is read, revealed, scheduled, applied and judged. Each is one standing choice or fully automatic, and none caps the player.

---

## 1. The Docket (structure)

**Pitch:** Replace 28 loose nodes with a few transmitted dockets, each a themed bundle of related techs.

- **Player sees and does:** The board opens as a small number of sealed dockets: Plasma, Autonomy, Biology, Psi, Shielding, Orbital. Each docket is a short strip of tiers. The player picks a docket once and presses RESEARCH. The strip then runs through to its end on the existing queue, so the player never micromanages the order of individual nodes.
- **Mechanic and numbers:** Group the existing nodes by `branch`. A docket has 3–5 tiers. Its cost is the sum of its nodes, and the whole strip is one standing order. Influence draw-down stays as it is: `payRate = cost / time`. A docket completes in tiers, so its first tier pays out early and the player does not wait for the whole thing. Docket cross-links (today's `combo` nodes) become docket-to-docket **junctions**. A junction opens only when both parent dockets reach tier 2, and its payoff is a world change, not only a unit.
- **Enemy answer:** The fleet reads the dockets you complete. Each finished docket adds one Fear term against its theme (Plasma raises Cataphract-class armour, Autonomy raises EMP and flak). This follows the existing Fear 0–4 pattern.
- **Research gate and attachment:** Existing `pre` arrays define the tier order. No new gate is needed.
- **Science:** Real. Technology trees mature in programme families, as with fission, fusion and photonics. The alien transmission is the SCI-FI part, and it is why the whole docket arrives at once.
- **Code hooks:** `RESEARCH` (line 4135 onward, `branch` and `pre`), `tryStartQueue` (5320), `buildResearch` (13308).
- **Size / TM:** M, TM1.
- **Why it's fun:** One click commits the nation to a whole doctrine and you watch it come true.

---

## 2. The Reveal (only what you can reach)

**Pitch:** The board shows only the dockets your current capability can reach. Everything else is a silhouette.

- **Player sees and does:** At start you see two or three dockets. A node shows its name and effect only when its prerequisites, resource (`srReq`) and building (`bReq`) are within reach. Everything one step further out appears as a dark outline labelled "TRANSMISSION INCOMPLETE". Building the right infrastructure, such as a Research Lab or a Rare Earth extractor, fires a "docket decrypted" cinematic and the silhouette fills in.
- **Mechanic and numbers:** `resLocked(key)` already returns a reason. Reuse it with three states: *hidden* (two or more steps out), *silhouette* (one step out, name only) and *open*. Decryption grants a free **first-sight** toast and a +2 influence-momentum kick, so discovery rewards patience and is not a loss.
- **Enemy answer:** Reveal tracks your capability, not the clock. A player who rushes reach is met by a faster fleet investment, so deep dockets carry a Fear term as soon as they are visible. This follows the existing Fear pattern.
- **Research gate and attachment:** Driven by existing `srReq`, `bReq` and `pre`. No new data per node beyond an optional `lore` line.
- **Science:** Real. A research programme only sees the next step when it has the instruments for it. SCI-FI note: the aliens transmitted the full docket and the nation can only decode what its hardware can read.
- **Code hooks:** `resLocked` (5284), `prereqPending` (5307), `buildResearch` (13308), and the First Sight cinematics.
- **Size / TM:** S, TM1.
- **Why it's fun:** The tree becomes a map you uncover, and building a lab feels like opening a door.

---

## 3. Lead Time (you cannot build the array at the last second)

**Pitch:** Big dockets need a **lead-time phase** before they pay out. You pick the docket early and the nation tools up for it.

- **Player sees and does:** Choosing a tier-3 docket starts a visible **Lead** bar before the Pay bar. During Lead the nation prepares: it draws a small steady IC and MP levy, and the bar fills. The player does nothing during Lead except keep playing. When Lead completes, influence draw-down begins.
- **Mechanic and numbers:** Lead = `time × 0.6` for tier 3, `× 0.3` for tier 2, none for tier 1. During Lead, 4% of IC income is diverted. It is refunded in full on cancel and it never drains the bank, because upkeep comes only from income. More Research Labs shorten Lead on the same curve as `resTimeOf` (+14% per lab). Because Lead is slow, the player must pick the late dockets during PREP or the early waves, not at the last moment.
- **Enemy answer:** The fleet scales its investment on a clock. A late docket that pays off in the final waves meets a fleet that has already adapted to everything you showed it. Lead time exists so the player is early, not so the player is punished.
- **Research gate and attachment:** Applies to tier 2 and 3 nodes. Dangerous nodes (`dang`) take the longest Lead, because their unrest `sc` is added at the start of Lead.
- **Science:** Real. Large arrays, accelerators and radar take years of site preparation before first light, as in Terra Invicta's lead times.
- **Code hooks:** `startResearch` (5299), `tryStartQueue`, `resTimeOf` (5297), the `G.research` object.
- **Size / TM:** S–M, TM1.
- **Why it's fun:** Planning ahead matters, and the PREP phase gains a real strategic job.

---

## 4. Refit Convoys (applied refits)

**Pitch:** Finishing a docket does not re-arm your army instantly. A **Refit Yard** converts it, unit type by unit type, at a rate that scales with how many yards you built.

- **Player sees and does:** When Plasma Weapons completes, your infantry do not all change at once. Older units show a small hull-grey tint, and a refit wave sweeps through the army from the nearest yard. The player builds Refit Yards (or the existing Armoury and Drone Assembly Line gain a refit role), then forgets it. Refit is automatic and runs in the background.
- **Mechanic and numbers:** Each unit class has a **refit weight** (infantry 1, tank 6, drone 0.3, capital ship 120). Each Refit Yard processes 12 weight per second. A drone swarm of a billion is fast per unit but long in total, which is exactly the President's point. Un-refitted units fight with their old stats. Refit costs a trickle of IC per weight, drawn from income only. A "Hot Refit" option, one standing toggle, refits units that are in combat last. This leaves the one-button law intact.
- **Enemy answer:** The fleet's investment tracks the refit gap. A large unrefitted army raises its Fear term against exactly those old units, so the player is tempted to build yards early, not punished for being slow.
- **Research gate and attachment:** Every docket with an `UPGRADES` entry (`cdrone`, `inf`, `tank` and the rest) gains a refit weight. The Refit Yard unlocks with the Information Age at no cost.
- **Science:** Real. Mid-life upgrades and depot overhauls take real time and industry.
- **Code hooks:** `UPGRADES` (3927), `effDef` (3971, which currently reads `G.unlocked[era]` for every unit alike), `applyEraUpgrades` (called from `finishResearch`, 5336 onward).
- **Size / TM:** L, TM1. A per-unit `refitted` flag must be added, and `effDef` needs a per-unit variant.
- **Why it's fun:** You watch the new doctrine ripple through your army, and a billion drones cannot be refitted by a click.

---

## 5. Verdicts (saying yes or no to outcomes)

**Pitch:** Each major docket ends in a **Verdict**: a one-time YES/NO on how the nation applies it.

- **Player sees and does:** When a docket's last tier completes, a short card appears: "Superhumans: fielded as a Cadre, or kept as a reserve?" The player picks once and the choice is saved as a society tag. Each docket offers two or three outcomes. The player can also choose NO, in which case the docket is shelved and part of the influence is returned.
- **Mechanic and numbers:** The verdicts reuse the existing YES/NO offer system. Each option names a gain and a standing cost. For example, YES-Cadre gives full Superhuman power and the existing `2 influence/s − 1 cap` upkeep, while the reserve option gives half power with no upkeep. NO refunds 50% of influence paid and removes that docket's `dangCap` hit. A shelved docket can be reopened later at its remaining cost. Verdicts write a society tag, as the Megaproject Ledger already does.
- **Enemy answer:** The fleet answers the verdict, not the docket. A YES-Cadre world draws the anti-psionic and anti-elite answers, while a NO world draws nothing, and both are valid. This respects "a player buff names the enemy's answer".
- **Research gate and attachment:** Applies to dangerous and combo dockets (`dang: true`), which already carry `sc` and `dangCap`.
- **Science:** Real and ethical. Dual-use research gives real choices about deployment, as with gain-of-function and nuclear programmes.
- **Code hooks:** `finishResearch` (5336), the `dang`, `sc` and `dangCap` fields, and `society()` (4171). The Desperation YES/NO offer code is the model.
- **Size / TM:** M, TM1.
- **Why it's fun:** Research becomes a decision about what kind of nation you are.

---

## Hot take

Make the whole tree one **sealed transmission** and make influence the thing that decodes it. The aliens sent the docket, and the nation does not own the hardware to read it. The player starts able to read almost nothing, and every lab, resource node and array that stands decodes a little more. Done well, the research screen stops being a shop and becomes the progress bar of a nation rebuilding itself around an alien instruction manual. The tension is that the fleet is also reading what you decode.
