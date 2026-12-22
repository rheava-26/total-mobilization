# Overlap audit: Levy's own AI against the agent's actions

Branch `overlap`, from `moveplan` (0c71e59, movepass4r merged). Eve's question (12-22): don't only look at pathfinding; what else makes an
agent body fail to move, for example different AI systems overlapping? moveplan proved one overlap (the combat AI holding a body in
Engage, fixed for walks by AGENTMARCH). This audit maps every other Levy system that can move, steer, stop, teleport, redirect or
remove an agent body, measures what the real runs show, and fixes the clear ones for agent bodies only.

OBSERVED = from the run recorder, the code or a lab run. INFERRED = reasoning.

Principle (from the brief): the agent's chosen action leads. Levy's AI may act as a reflex (shoot while walking, step off a
projectile, out of a blast, a hook that catches a fall), but must not cancel, freeze or redirect the agent's goal. Combat-target
write-off and scripts that suspend for a fight belong to `combatleash`, not here.

## How one tick runs (who can take the body, in order)

Server side, `SoldierNPC.AIBody` (Content/NPCs/SoldierNPC.cs):

1. `Damage_Update`: hits by the player's pipeline; knockback (`Knock_Hold` below).
2. `Brain_Think` every 6 ticks (Content/NPCs/SoldierNPC.Brain.cs, `Brain_ThinkBody`). It only decides: State, TargetIndex, the move goal.
   - Before the switch: `Sit_Guard`, `Leisure_Guard`, `RegroupSnapBack`.
   - The switch: Dead; Desert; **Routed** (`ThinkRouted`); else Hostile, Mutiny, **Flee** (`ThinkFlee`), **Autonomy fall-back**, Talk-hold,
     **spawn grace**, **Engage** (`TryEngage`, with moveplan's AGENTMARCH), **Resupply**, **Unarmed**, Sit, Leisure, Chatter, and last
     `ThinkOrder`, whose first line is the agent's seam `Agent_Think` (Common/Agents/Body/SoldierNPC.Agent.cs).
   - After the switch: **Bodyguard**, Fight zone, **Blast avoid**, Arena box. These rewrite the goal the switch left.
3. `Fear_Update` (every tick): Shaken and Routed.
4. Mind Link (`MindControl_Drive`): a human drives the body.
5. Movement, the first that claims the tick wins: `Sit_Hold`, `Leisure_Hold`, `Fizz_Flight`, `Knock_Hold`, `Agent_Hold` (the agent's own
   rope and kinematic moves), else `Movement_Update`, which itself runs, in order: arena floor, the walk-home teleport timer, lava escape,
   aerial altitude, **Avatar flight**, player nudge, **set-bonus dash**, hooks (route hook, trigger evaluation, **fall catch**,
   **follow-the-commander hook**), wall climb, **charge lane**, **threat dodge**, the hook in flight, the **hook altitude trigger**, then
   the walk to the goal (travel dash, jumps, the stuck handler).
6. `Combat_Update` fires at TargetIndex while the State is Engage, Shaken or Routed.

The agent's action is read in exactly one place, `Agent_Think`, at the top of `ThinkOrder`. Everything that returns before `ThinkOrder`
in the brain, everything after the switch, and every movement branch above the walk can take the body from the action.

## The map

"Runs on an agent body" is what the code does today on this branch. Agent records only ever carry the orders Hold, Search and Destroy,
Free Rein or Work: `AgentBodySystem.ClearLevyOrders` clears every other order each tick, and every Levy order path skips agent records.

| # | System (file) | Runs on an agent body? (gate) | Can take the body while an action runs? | What wins today | Trigger in real play |
|---|---|---|---|---|---|
| 1 | Combat engage, walking (`TryEngage`, Brain) | yes | yes | the action (AGENTMARCH, moveplan); the weapon fires | any enemy in reach |
| 2 | Combat engage, still actions (mine, place, a dig's or a build's still step, craft, use) | yes | yes | **the combat AI**: AGENTMARCH covers only an action with a goal | any enemy in reach (OBSERVED) |
| 3 | Combat engage, `body_wait` and no action | yes | n/a | the combat AI, by moveplan's decision (a wait lets the body fight) | - |
| 4 | Hook toward a flying target (`HookAltitudeIntent` -> `_hkAltSeen` -> `HookTrigger(Altitude)`, Hook.cs) | yes, with a hook equipped | yes, also during an AGENTMARCH walk: the march clears `WantsAltitude` but not this | **the hook** | a flier 4+ tiles above, in reach (Demon Eyes, bats) |
| 5 | Fear: Routed (`ThinkRouted`, Fear.cs) | yes, except while the commander has the Spectator buff (`FearSystem.Immune`) | yes: the Routed case never reaches `ThinkOrder` | **the rout**: away from the threat or to the anchor (the commander), for 20 s out of a boss's sight | main-boss fights in single player and co-op (the cloud runs' stand-in commander is a Spectator, so no fear there) |
| 6 | Fear: Shaken | as 5 | no (it engages like Engage; the action still reads) | the action; Shaken is a damage and aim penalty | as 5 |
| 7 | Flee from the Dungeon Guardian (`ThinkFlee`) | yes | yes | **the flee**: 30 tiles away | a Dungeon Guardian within 60 tiles |
| 8 | Autonomy fall-back (`Autonomy_FallBack`, Autonomy.cs) | yes, with the Autonomous buff: the commander is a Spectator and the Guide to Autonomy is studied | yes | **the fall-back**: the routed retreat plus free regen | the stand-in commander of every cloud run IS a Spectator: one studied Guide to Autonomy (a Slime Rain drop an agent can read) makes it live |
| 9 | Talk-hold, call-over (`ThinkTalk`, Talk.cs) | no: the server refuses TalkCall for agent records, a click opens chat | no | - | - |
| 10 | Spawn grace (`ThinkSpawnGrace`) | yes, 45 ticks after every spawn | yes | the grace (steps away from a hostile within 16 tiles, else holds) | every respawn (OBSERVED: about 0.7 s each) |
| 11 | Resupply and top-up (`TryResupply`, `TopUp`) | yes | yes | **the trip**: to an Armory within 40 tiles, taking its ammo; a top-up takes Armory ammo walking past (a parity leak) | a dry gun or bow, an empty mana pool or a thrown stack, near an Armory (Eve's worlds) |
| 12 | Unarmed stand-away (`ThinkUnarmed` -> `StandAway`) | yes | yes | **the stand-away**: 10 tiles back from a hostile within 26 tiles, or a walk to the anchor (the commander: the stand-in at the world spawn, or the human) for a hostile within 45 | no usable weapon: a bow with no arrows in the pouch, a starved magic weapon, nothing equipped |
| 13 | Sit, pastimes (Sit.cs, Leisure.cs) | no (gated) | no | - | - |
| 14 | Regroup snap-back, follow, catch-up teleports, horn, radio, map order, banner, rally, work orders | no (gated: `AgentBodyOn`, `Selected`, `DeclinedHops`, cleared orders) | no | - | - |
| 15 | Bodyguard decoy and lane (`ApplyBodyguard`, Bodyguard.cs) | yes, unless the body positions as melee | yes: it runs after the think and rewrites the goal | **the decoy**: 12-tile legs away from the commander and the clump, then a stand; a non-target steps off the boss's lane | a boss with the agent body in its sights (bosses do target agent bodies: `ParityTargeting.AgentsOnly`) |
| 16 | Fight zone (FightZone.cs) | no in effect: needs Order Follow or Regroup | no | - | - |
| 17 | Blast avoid (Blast.cs) | yes | yes, briefly | the blast: sideways out of a telegraphed explosion (a reflex) | Calamity telegraphs |
| 18 | Arena box (ArenaBox.cs) | yes | yes | the box: a world wall a player is held by too | Calamity boss arenas |
| 19 | Threat dodge (Threat.cs) | yes | yes, briefly | the dodge: a step of 8-48 ticks and a hold of up to 30 (90 against a worm), a hop, a dash, a platform drop, a hook to a ledge (a reflex) | hostile shots; bodies moving 4.5+ px a tick (hopping slimes, Demon Eyes) |
| 20 | Charge lane, worm dodge (ChargeLane.cs, WormDodge.cs) | yes | yes, briefly | the reflex | boss charges, worms |
| 21 | Fall catch (`FallCatchCheck`, Fall.cs) | yes, with a hook | yes | the hook to a ledge, on a predicted damaging fall (a reflex) | an unplanned fall |
| 22 | Follow-the-commander hook (`HookFollowCommander`, Hook.cs) | yes: keyed on State Follow, and every agent walk runs in State Follow | yes | **the hook toward the commander** | the commander swinging on a hook 10+ tiles away while the agent walks (single player and co-op) |
| 23 | Knockback (`Knock_Hold`), Case of Fizz flight | yes | yes, briefly | physics, as a player | hits |
| 24 | Player nudge (`NudgeOffPlayers`) | yes | yes, a few px | the nudge out of any player hitbox, the stand-in commander's at the world spawn included | a body inside a player |
| 25 | Set-bonus dashes (SetDash.cs, SetBonusKey.cs) | yes | yes | the dash (God Slayer, Solar Flare) | endgame sets |
| 26 | Avatar of Emptiness flight (AvatarFlight.cs, Wrath of the Gods) | yes | yes | **the hold**: in the void a body without the Follow order (every agent body) is held still in the air | that fight only |
| 27 | Stuck handler (`TrackStuck`) | yes | serves the goal: jump, step back; its teleport to the commander is declined for agent bodies | - | - |
| 28 | Old One's Army stand-down (OldOnesArmySystem.cs) | yes | **removes the body**: every Regular body not called up by a sentry is retired, respawn is blocked for the event, and an agent record can be called up to a human's sentry banner | the event | an Old One's Army in the world |
| 29 | Boss room (BossSlots.cs) | yes | **removes the body**: the farthest levy body is retired when a boss needs NPC slots; a respawn waits while the room is short | the boss | a full NPC table (a big army) and a boss |
| 30 | Render cap on a respawn (`SpawnBody`) | yes | **no body**: a respawn waits while `ActiveBodyCount >= RenderCap` (Soldiers on screen, 40) | the cap | co-op or single player beside a 40-levy army |
| 31 | Reserve, Stand down all (`Demobilize`, `SetReserveAll`) | yes, when the human is the record's commander (single player) | **removes the body** | the human's button | single player |
| 32 | Mind Link (MindControl.cs) | yes, when the human is the commander (single player); "via death" picks the next levy, agent bodies included | **a human drives the body**, the brain is skipped | the human | single player with a Mind Link |
| 33 | Active army size | no (`LEVY_AGENTARMY`, exempt) | no | - | - |
| 34 | Payroll, desertion, mutiny, re-arm, Armory issue | no (gated) | no | - | - |

Not movement, found on the way (not changed): formation defence (`LevyOptions.FormationDr`) cuts an agent body's damage taken by 2% per
levy within 15 tiles (six agents together: 10%); the Autonomous buff also changes targeting.

## What the real runs show

Data: the 12-20 squad run (`run-1220-squad`, two stretches, six agents), the three full solo runs c1-c3 and the nine partials
(`run-1220-solo`). Tool: `tools/agents/overlap_measure.py` (standard library). An action instance is a run of samples (every 30 ticks)
with the same body action; the sample carries the Levy state, so Engage, Shaken, Routed, Resupply and the hunt states are visible.
Dodges, hooks, the bodyguard and the stand-aways are not: they leave the state as it was (Follow or Idle).

Totals (OBSERVED):

| | squad | solo c1-c3 | solo partials |
|---|---|---|---|
| body-action time | 18,672 s | 13,770 s | 21,722 s |
| of it in Engage | 2,917 s (15.6%) | 452 s (3.3%) | 558 s (2.6%) |
| stuck spells (10 s+ within a tile) | 5,516 s | 3,210 s | 3,426 s |
| of them in Engage | 801 s | 36 s | 86 s |
| hand calls ended / ok | 449 / 288 (64%) | 193 / 102 (53%) | 166 / 95 (57%) |
| ...with Engage during the call | 142 / 80 (56%) | 46 / 15 (33%) | 29 / 12 (41%) |
| failures with the combat AI holding the body for the last 8 s | 48 of 161 | 9 of 91 | 4 of 71 |
| script time with no action running | 2,234 s | 1,928 s | 3,123 s |
| ...suspended "fighting" | 2,201 s | 1,683 s | 2,748 s |
| other Levy states during actions | SearchDestroy, under 1 s | none | none |

No sample in any run shows Shaken, Routed, Resupply, Haul, Patrol or ReturnHome on an agent body (OBSERVED): the cloud runs' stand-in
commander is a Spectator (fear immune), and there was no Armory, boss or Old One's Army.

Engage during an action, split by what the action was doing in the sample before (OBSERVED):

| | squad | solo c1-c3 | solo partials |
|---|---|---|---|
| walking (Follow before) | 588 s | 215 s | 150 s |
| engaged from the action's start | 1,642 s | 158 s | 356 s |
| holding still (Idle before: mine, place, a dig's or build's still step, craft) | 190 s, the body moved 2+ tiles in 147 s of it | 76 s (65 s) | 50 s (46 s) |
| `body_wait` | 472 s | 0 | 0 |

Stuck spells in walking actions by what was near (OBSERVED, squad and c1-c3): no enemy within 25 tiles 5,292 s; an enemy within 25
tiles but no Engage 1,941 s; Engage 723 s. The spells with an enemy near and no Engage that were opened up (c2 0:43, c3 0:13) were route
waits (the planner refusing or searching), not an overlap.

### Ranked by harm

| rank | overlap | harm in the runs | status |
|---|---|---|---|
| 1 | Combat AI during walks (1) | 2,230 s of walking actions in Engage in the squad run; 48 failed calls held | OBSERVED; fixed by moveplan (AGENTMARCH) |
| 2 | Scripts suspended for a fight | 2,201 / 1,683 / 2,748 s of script time | OBSERVED; combatleash's |
| 3 | Combat AI during still actions (2) | 190 / 76 / 50 s, the body moved off in 75-90% of it | OBSERVED; to fix here (AGENTSTILL) |
| 4 | Hook toward a flier during a march (4) | none recorded (needs a hook; few agents carried one) | INFERRED; to fix here |
| 5 | Unarmed stand-away (12) | not visible in the samples | INFERRED; to fix here |
| 6 | Bodyguard decoy (15) | no boss in the runs | INFERRED; to fix here |
| 7 | Rout (5) | none (fear immune in the cloud) | INFERRED; to fix here |
| 8 | Resupply trip (11) | no Armory in the runs | INFERRED; to fix here |
| 9 | Old One's Army stand-down (28) | none | INFERRED; to fix here |
| 10 | Follow-the-commander hook (22) | none (no human in the runs) | INFERRED; to fix here |
| 11 | Autonomy fall-back (8), flee (7) | none | INFERRED; to fix here |
| 12 | Spawn grace (10) | about 0.7 s a respawn | OBSERVED; left (negligible) |

(Work in progress: the fixes, their switches, lab checks and numbers follow.)
