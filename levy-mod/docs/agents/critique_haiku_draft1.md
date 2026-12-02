# Adversarial review: "Claude agents in Calamity: run to the Wall of Flesh (draft 1)"

Confidence tags: [H] high, [M] medium, [L] low or unsure. I did not browse the wiki or the Calamity source, and I do not know the "Levy" mod or the Calamity build in use. Anything version-specific should be checked before it is relied on. Where I am unsure I say so rather than fill in a number.

## 1. Factual checks

1. **Eater of Worlds vs Brain of Cthulhu are per-world, not both.** Shadow Scales come from the Eater in Corruption worlds. Tissue Samples come from the Brain in Crimson worlds. The plan lists both bosses together, as if you get both materials. Each world has one of them. The Nightmare and Deathbringer pickaxes are the two halves of one branch. [H on the per-world mapping, M on exact drop tables]. The route has to branch on evil type, and the plan does not mention this at all.
2. **Hellstone and 65% pickaxe power.** Hellstone needs 65% pickaxe power, and the Nightmare and Deathbringer pickaxes provide it. [M]. I am not sure about the exact crafting ingredients, so do not write those into the route without checking.
3. **Hellforge is missing.** Hellstone bars need a Hellforge in the Underworld. Molten armor and Phoenix Blaster need hellstone bars. [M-H]. The route says "hellstone" and never says where it gets smelted.
4. **Shield of Cthulhu.** It is an Expert-mode item. I believe the Eye of Cthulhu drops it there. [L on the exact drop and its chance]. The plan's "cheapest life-saver" claim is reasonable, but the plan should not depend on a drop it has not confirmed.
5. **Skeletron.** You summon him by talking to the Old Man at night near the dungeon. [M-H]. Most of the loot claims are unverified. I am not confident about Cobalt Shield, Handgun, Water Bolt or Muramasa as Skeletron or dungeon-chest drops. [L]. Phoenix Blaster's recipe also needs checking. [L].
6. **Calamity's pre-hardmode bosses.** I believe Desert Scourge, Crabulon, Hive Mind, the Perforators and Slime God are Calamity pre-hardmode bosses. [M]. King Slime, Queen Bee and Deerclops are vanilla. The plan's "skip" list may be wrong on the Crimson side. The Hive Mind and Perforators could be the Crimson counterpart to Brain of Cthulhu in Calamity progression. [L, check]. If that is true, the "skip" call is a route error in Crimson worlds. Aquatic Scourge is also a Calamity boss that the plan omits. [L].
7. **"Master Death" is not a mode name I recognise.** Master is vanilla. Calamity's higher modes are Revengeance and Death. [M]. Pick one name and make sure it is the right one before the agents are configured.
8. **Calamity changes to the Wall of Flesh and Underworld.** I do not know the specific Revengeance or Death changes to the Wall or to Underworld enemies. [L]. The plan does not state them either. Do not plan around numbers from memory. Read the mod's source or its config for the chosen difficulty.
9. **The Voodoo Doll chain.** The Guide Voodoo Doll drops from the Guide Voodoo Demon in the Underworld. It is used in lava in the Underworld. [H]. I believe the Guide NPC must be alive in the world when the doll is used. [M-L]. The plan lists "kill Voodoo Demon" as a job but never tracks the Guide. Guides can die to Blood Moon zombies (see section 4).
10. **Multiplayer boss HP scaling.** In vanilla Terraria boss HP scales with the number of active players. [M]. The plan says it counts players, not NPCs. [M]. This is a bigger problem than the plan admits. Ten real player characters makes the Wall tougher, not easier. The plan treats ten agents as a team bonus. It is a health cost unless the damage rises to match. Check the actual multiplier before you pick team size.
11. **Expert boss loot is per player.** In Expert, boss treasure bags are given to each player. [M-H]. This largely removes the "loot conflict" concern for boss drops. Chest contents and crafted items remain shared and do need an owner.
12. **Life and crystals.** Max life of 400 comes from 15 life crystals, if the base is 100 and each crystal adds 20. [M-H]. The plan's "300+" is only ten crystals. Pick the number you actually want and write it down.
13. **Arms Dealer.** The Arms Dealer moves in once you hold a firearm. [M]. I do not know the Demolitionist's trigger. [L]. The plan lists both as things to unlock without saying how.
14. **Pylons, Wormhole Potion, Fireblossom.** The unlock condition for teleport pylons is not something I can confirm. [L]. The Wormhole Potion recipe is also unconfirmed. [L]. Fireblossom grows in the Underworld as far as I recall. [L]. Check all three before the job board says "farm 20 Fireblossom".
15. **Death penalty.** Vanilla drops coins on death and leaves items in a grave. [M]. I do not know how Calamity Revengeance or Death changes that. [L].
16. **The Underworld.** Demons, Hellbats, Fire Imps and Lava Slimes are deadly to pre-hardmode gear. [H]. The plan mentions lava immunity only as a potion. It never says whether the team has Obsidian Skin, a Lava Charm, or a plan for the Hellevator. [H on the gap].
17. **Eye of Cthulhu at minutes 15-45.** Calamity Expert makes the Eye much harder than vanilla. [M]. With 300 life and no gear, summoning it early is a risk the plan does not price.

## 2. Route problems

- **Ordering is backwards for the Wall.** The plan needs hellstone before the Wall. Hellstone needs the pick, the pick needs the evil boss, and the evil boss is where the team is most likely to die before gear is built. Build the route as a chain of gates with checks, not as bosses in a list.
- **No gate check.** Nothing in the plan stops the Wall attempt when the team is under-geared. Write a checklist (life, potions, armor, weapon, bridge built, lava immunity, Guide alive) and make the Wall attempt wait for it. The designer's line "you cannot beat the Wall with no boss gear" is already in the brief. The plan does not enforce it.
- **Eye and Skeletron with 10 pre-gear agents.** The plan treats these as ordinary. For a team of ten that is untested. Pair them with a scouting step and a retreat rule.
- **Route is per-world.** Crimson and Corruption worlds need different route logic. Shadow and Tissue materials, the pick recipe, and the Brain-or-Eater choice all change. The plan is one route for two worlds.
- **Underworld access.** The plan names the Underworld but not the access method (Hellevator or hand-dug shaft), nor the bridge's position relative to lava.
- **Clock.** "110 minutes" for a Calamity Revengeance Wall with a team that has never played together is optimistic. I would not commit to it until a dry run exists. [M].

## 3. Team and organisation problems

- **Quartermaster is a single point of failure.** If the QM's session dies or its context is compacted, the job board and the crafting queue stop. The plan does not say where the board's state lives. It has to be a durable store outside any one agent's memory.
- **Job board has no leases or claims.** Two agents can claim the same cave. A job's "done" has to be verified from world state, not from an agent's report. Claims need a timeout so a dead agent frees its job.
- **No dependency graph.** "Bridge segment 3" depends on bridge segments 1 and 2 and on bars. Jobs unlock other jobs. The board has no way to say so.
- **Class mix conflicts with gear.** Each agent picks its class from what it finds, but the mix target (3 ranger, 2 summoner, 2 rogue, 2 mage, 1 melee) is a fixed shape. Pre-hardmode gear strongly favours some classes. The mix will drift toward whatever is strongest and then the target stops meaning anything. Decide whether class mix matters at all.
- **Pairs break on death.** "Pairs never solos" is good, but when one of the pair dies the other is alone. Pair logic needs a rule for that.
- **What idle agents do.** The plan says "everyone picks the next job". When no job fits anyone's gear, the agent has nothing. Idle agents need either a catch-all job or a rule to wait without spamming chat.
- **Chat overhead.** Ten agents on `say` in one world is noise. The team needs a small message protocol, not free text.
- **Shared chests and the crafting queue.** The QM owns both. That is a bottleneck on the critical path.
- **Two agents on one tile.** The plan has no lock on ores, chests or bridge tiles.

## 4. Things nobody has thought of (ranked highest first)

1. **The clock and the time model.** The plan says "minutes" without saying which minutes. Terraria runs at real time. An agent takes seconds to decide, and a tool call takes longer. Either the server runs at real speed and the agents are always late, or the game is stepped and the clock is game-ticks. The plan has to pick one. The choice changes every phase, the Wall fight and the measurement. Also decide whether the server pauses between agent decisions, and how that interacts with Levy's combat AI, which needs to run continuously.
2. **The architecture is unvalidated.** Option B means a Levy brain on a player body. The plan calls it "the biggest single piece of work" and then schedules nothing for it. Before the plan is credible, there needs to be a spike: one player body, driven by Levy's AI, fighting one enemy, on the real server. If that spike takes a week, the 110-minute target is fiction.
3. **Agent failure modes over a two-hour run.** Context gets compacted, so an agent forgets its job. Coordinates get hallucinated. Pathing loops. A session crashes and its replacement has no state. Rate limits or outages hit mid-run. The plan does not give any of these a recovery path. Every agent needs a durable state record, and every tool call needs a bounded retry.
4. **Deaths and recovery.** Ten players in an Underworld shaft will die. Items go to a grave. Coins drop. The plan has no retrieval job, no rule for a grave in lava, and no rule for a team wiped out in one place. "Wipe means regroup" has no definition: what is kept, what is lost, and does the Wall heal?
5. **Events.** Blood Moon brings zombies at night, and an open base dies to them. Goblin Army and other invasions arrive at random. The plan has nothing for night defence, nothing for invasions, and nothing for slime rain. I am not sure what Calamity adds pre-hardmode. [L].
6. **NPC deaths.** The Guide dies, the Voodoo Doll stops working, and the route stalls. Nurse and Merchant deaths remove healing and shops. The plan has no NPC protection, and the housing check does not cover combat.
7. **World-gen variance.** Evil type, dungeon side, Underworld lava shape, hellstone distance, meteorite position, bridge site, and cave layout all vary by seed. The plan has one route and no contingency for a bad world. A world with a Hellstone pocket that is inaccessible from the team's base is not an edge case.
8. **Economy and supply chains.** Coins are per player. Shops and buying are per player. Ten agents mining the same ore vein exhaust it. Potions need herbs, bottled water and bottles, and the plan orders "potion farm results" without counting what it needs. Hellstone bars need a Hellforge and coal-equivalent fuel. None of this is budgeted.
9. **Visibility.** Caves and the Underworld are dark. The status tool reports a "screen-sized lit area", so agents may simply not see enemies or ore. Lighting needs an explicit job.
10. **Token cost and rate limits.** Ten Claude sessions making tool calls for two hours is a large, unplanned cost. Estimate it before running.
11. **What "fastest" means against "don't wipe".** Speed and safety conflict. The plan does not say which wins when they do. Without that, the agents will optimise the wrong thing.
12. **Levy's unknown behaviour.** The plan assumes Levy has commanders, wages, Follow, an Armory and mutiny. I do not know this mod. Those assumptions need to be checked against the code before the architecture is built on them.

## 5. Ratings and the single biggest change

Scale 1-10. Higher is better.

| Section | Score | Biggest change |
|---|---|---|
| 0. Architecture question | 4 | Run a spike of Levy on a player body on the real server before anything else, and make its result decide the plan's feasibility. |
| 1. Route | 5 | Split the route by evil type, add the Hellforge and Underworld access steps, and gate the Wall on a checklist rather than a clock. |
| 2. Team | 4 | Put all job, claim and chest state in one durable store with leases, and remove the QM as a single point of failure. |
| 3. Phases | 3 | Replace the minute ranges with gate conditions (checklist items), and state the clock as game time or wall time. |
| 4. Tools | 5 | Add the tools that are missing (craft queue, lighting, Hellforge, grave retrieval), and make run_script the default so the agents are not making per-tile decisions. |
| 5. Measurement | 6 | Define the clock, log each agent's wall-clock latency and tool failures, and record a dry run so the 110-minute target has a baseline. |

**Overall biggest change:** stop planning the Wall run and run the architecture spike first. Option B is not a detail. Until a player body can fight with Levy's brain on the real server, every other number in the plan (110 minutes, ten agents, class mix, job board) is guesswork.

**Verification status:** nothing in this review has been checked against a live server, the wiki, or the Calamity source. The confidence tags are the honest state of my knowledge.
