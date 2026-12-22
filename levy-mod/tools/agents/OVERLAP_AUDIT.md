# Overlap audit: Levy's own AI against the agent's actions

Branch `overlap`, from `moveplan` (0c71e59, movepass4r merged). Eve's question (12-22): don't only look at pathfinding; what else makes an
agent body fail to move, for example different AI systems overlapping? moveplan proved one overlap (the combat AI holding a body in
Engage, fixed for walks by AGENTMARCH). This audit maps every other Levy system that can move, steer, stop, teleport, redirect or
remove an agent body, measures what the real runs show, and fixes the clear ones for agent bodies only.

OBSERVED = from the run recorder, the code or a lab run. INFERRED = reasoning.

Principle (from the brief): the agent's chosen action leads. Levy's AI may act as a reflex (shoot while walking, step off a
projectile, out of a blast, a hook that catches a fall), but must not cancel, freeze or redirect the agent's goal. Combat-target
write-off and scripts that suspend for a fight belong to `combatleash`, not here.

## The short answer

- Yes, other AI systems overlap the agent's actions. In the real runs one dominates: Levy's combat AI. moveplan's AGENTMARCH covers it
  while an action walks; combatleash covers the scripts that wait out fights. This audit found the same AI also walking bodies off the
  spot a still action holds (mining, placing, crafting): 190 s in the squad run, the body moved 2+ tiles in most of it (OBSERVED).
  Fixed for agent bodies (AGENTSTILL).
- The agents' own stance multiplies it: Haikus on "aggressive" (Search and Destroy) spent 50-70% of their time in Engage (OBSERVED).
- Eleven more Levy systems can take an agent body from its action, or out of the world, when their trigger is present: a boss with
  the body in its sights (the decoy froze a walk for 40 s), fear (a routed body walked 100+ tiles toward the world spawn), no usable
  weapon, a dry weapon near an Armory, the commander on a hook, a flier over a walk with a hook in the kit, a Dungeon Guardian, the
  Autonomy fall-back, the Old One's Army, a full render cap, a Reserve order. None had its trigger in the cloud runs (no boss, no
  Armory, no human, and the stand-in commander is a fear-immune Spectator), so they are INFERRED for play; each one was reproduced in
  the lab with its trigger, and each is fixed for agent bodies only, behind its own switch.
- Everything else is a reflex (dodge, knockback, blast, charge lane, fall catch: ticks, then the walk resumes) or already gated.
- Ordinary levies are unchanged (by construction, and the 15-levy travel course is identical).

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

The map is the base (moveplan 0c71e59); a row this branch changed ends with its rule in **bold**. Agent records only ever carry the
orders Hold, Search and Destroy, Free Rein or Work: `AgentBodySystem.ClearLevyOrders` clears every other order each tick, and every
Levy order path skips agent records.

| # | System (file) | Runs on an agent body? (gate) | Can take the body while an action runs? | What wins today | Trigger in real play |
|---|---|---|---|---|---|
| 1 | Combat engage, walking (`TryEngage`, Brain) | yes | yes | the action (AGENTMARCH, moveplan); the weapon fires | any enemy in reach |
| 2 | Combat engage, still actions (mine, place, a dig's or a build's still step, craft, use) | yes | yes | **the combat AI**: AGENTMARCH covers only an action with a goal | any enemy in reach (OBSERVED); now **AGENTSTILL** |
| 3 | Combat engage, `body_wait` and no action | yes | n/a | the combat AI, by moveplan's decision (a wait lets the body fight), within the hold leash of 15 tiles; now, after the merge of `placefix`: a wait guards its spot, its footwork only strikes what comes within 4 tiles (**WAITGUARD**, placefix), and the rout, flee and decoy never walk it off (**AGENTROUT, AGENTFLEE, AGENTBODYGUARD** count a wait as the agent leading); with no action the combat AI keeps the 15-tile leash | a hostile near a waiting or idle body |
| 4 | Hook toward a flying target (`HookAltitudeIntent` -> `_hkAltSeen` -> `HookTrigger(Altitude)`, Hook.cs) | yes, with a hook equipped | yes, also during an AGENTMARCH walk: the march clears `WantsAltitude` but not this | **the hook** | a flier 4+ tiles above, in reach (Demon Eyes, bats); now **MARCHHOOK** |
| 5 | Fear: Routed (`ThinkRouted`, Fear.cs) | yes, except while the commander has the Spectator buff (`FearSystem.Immune`) | yes: the Routed case never reaches `ThinkOrder` | **the rout**: away from the threat or to the anchor (the commander), for 20 s out of a boss's sight | main-boss fights in single player and co-op (the cloud runs' stand-in commander is a Spectator, so no fear there); now **AGENTROUT** |
| 6 | Fear: Shaken | as 5 | no (it engages like Engage; the action still reads) | the action; Shaken is a damage and aim penalty | as 5 |
| 7 | Flee from the Dungeon Guardian (`ThinkFlee`) | yes | yes | **the flee**: 30 tiles away | a Dungeon Guardian within 60 tiles; now **AGENTFLEE** |
| 8 | Autonomy fall-back (`Autonomy_FallBack`, Autonomy.cs) | yes, with the Autonomous buff: the commander is a Spectator and the Guide to Autonomy is studied | yes | **the fall-back**: the routed retreat plus free regen | the stand-in commander of every cloud run IS a Spectator: one studied Guide to Autonomy (a Slime Rain drop an agent can read) makes it live; now **AGENTFALLBACK** |
| 9 | Talk-hold, call-over (`ThinkTalk`, Talk.cs) | no: the server refuses TalkCall for agent records, a click opens chat | no | - | - |
| 10 | Spawn grace (`ThinkSpawnGrace`) | yes, 45 ticks after every spawn | yes | the grace (steps away from a hostile within 16 tiles, else holds) | every respawn (OBSERVED: about 0.7 s each) |
| 11 | Resupply and top-up (`TryResupply`, `TopUp`) | yes | yes | **the trip**: to an Armory within 40 tiles, taking its ammo; a top-up takes Armory ammo walking past (a parity leak) | a dry gun or bow, an empty mana pool or a thrown stack, near an Armory (Eve's worlds); now **AGENTRESUPPLY** |
| 12 | Unarmed stand-away (`ThinkUnarmed` -> `StandAway`) | yes | yes | **the stand-away**: 10 tiles back from a hostile within 26 tiles, or a walk to the anchor (the commander: the stand-in at the world spawn, or the human) for a hostile within 45 | no usable weapon: a bow with no arrows in the pouch, a starved magic weapon, nothing equipped; now **AGENTUNARMED** |
| 13 | Sit, pastimes (Sit.cs, Leisure.cs) | no (gated) | no | - | - |
| 14 | Regroup snap-back, follow, catch-up teleports, horn, radio, map order, banner, rally, work orders | no (gated: `AgentBodyOn`, `Selected`, `DeclinedHops`, cleared orders) | no | - | - |
| 15 | Bodyguard decoy and lane (`ApplyBodyguard`, Bodyguard.cs) | yes, unless the body positions as melee | yes: it runs after the think and rewrites the goal | **the decoy**: 12-tile legs away from the commander and the clump, then a stand; a non-target steps off the boss's lane | a boss with the agent body in its sights (bosses do target agent bodies: `ParityTargeting.AgentsOnly`); now **AGENTBODYGUARD** |
| 16 | Fight zone (FightZone.cs) | no in effect: needs Order Follow or Regroup | no | - | - |
| 17 | Blast avoid (Blast.cs) | yes | yes, briefly | the blast: sideways out of a telegraphed explosion (a reflex) | Calamity telegraphs |
| 18 | Arena box (ArenaBox.cs) | yes | yes | the box: a world wall a player is held by too | Calamity boss arenas |
| 19 | Threat dodge (Threat.cs) | yes | yes, briefly | the dodge: a step of 8-48 ticks and a hold of up to 30 (90 against a worm), a hop, a dash, a platform drop, a hook to a ledge (a reflex) | hostile shots; bodies moving 4.5+ px a tick (hopping slimes, Demon Eyes) |
| 20 | Charge lane, worm dodge (ChargeLane.cs, WormDodge.cs) | yes | yes, briefly | the reflex | boss charges, worms |
| 21 | Fall catch (`FallCatchCheck`, Fall.cs) | yes, with a hook | yes | the hook to a ledge, on a predicted damaging fall (a reflex) | an unplanned fall |
| 22 | Follow-the-commander hook (`HookFollowCommander`, Hook.cs) | yes: keyed on State Follow, and every agent walk runs in State Follow | yes | **the hook toward the commander** | the commander swinging on a hook 10+ tiles away while the agent walks (single player and co-op); now **AGENTHOOKFOLLOW** |
| 23 | Knockback (`Knock_Hold`), Case of Fizz flight | yes | yes, briefly | physics, as a player | hits |
| 24 | Player nudge (`NudgeOffPlayers`) | yes | yes, a few px | the nudge out of any player hitbox, the stand-in commander's at the world spawn included | a body inside a player |
| 25 | Set-bonus dashes (SetDash.cs, SetBonusKey.cs) | yes | yes | the dash (God Slayer, Solar Flare) | endgame sets |
| 26 | Avatar of Emptiness flight (AvatarFlight.cs, Wrath of the Gods) | yes | yes | **the hold**: in the void a body without the Follow order (every agent body) is held still in the air | that fight only |
| 27 | Stuck handler (`TrackStuck`) | yes | serves the goal: jump, step back; its teleport to the commander is declined for agent bodies | - | - |
| 28 | Old One's Army stand-down (OldOnesArmySystem.cs) | yes | **removes the body**: every Regular body not called up by a sentry is retired, respawn is blocked for the event, and an agent record can be called up to a human's sentry banner | the event | an Old One's Army in the world; now **AGENTOOA** |
| 29 | Boss room (BossSlots.cs) | yes | **removes the body**: the farthest levy body is retired when a boss needs NPC slots; a respawn waits while the room is short | the boss | a full NPC table (a big army) and a boss |
| 30 | Render cap on a respawn (`SpawnBody`) | yes | **no body**: a respawn waits while `ActiveBodyCount >= RenderCap` (Soldiers on screen, 40) | the cap | co-op or single player beside a 40-levy army; now **AGENTROOM** |
| 31 | Reserve, Stand down all (`Demobilize`, `SetReserveAll`) | yes, when the human is the record's commander (single player) | **removes the body** | the human's button | single player; now **AGENTRESERVE** |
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

The agent's own stance multiplies the combat overlap (OBSERVED, squad run, share of each agent's live samples in Engage, and of its
action time): `set_tactics stance aggressive` makes the order Search and Destroy, and the hunt's wider acquire range kept the body
in Engage most of the time:

| agent | stance | Engage, all time | Engage, during actions |
|---|---|---|---|
| a3 (Calypso) | aggressive | 70.1% / 45.3% (stretch 1 / 2) | 72.8% / 31.4% |
| a2 (Montiago) | aggressive | 53.7% | 39.0% |
| a5 (Sydney) | aggressive | 50.1% | 55.1% |
| a6 (Belle) | aggressive | 29.6% / 34.6% | 9.7% / 0% |
| a1 (Ada) | aggressive | 11.1% | 2.6% |
| all six | normal or defensive | 4.5% to 35.2% | 0.2% to 23.8% |

INFERRED: the Haikus read "aggressive" as "fight back"; the tool text says it also hunts. With AGENTMARCH and AGENTSTILL the
action now leads while one runs; between actions the hunt still has the body (that is what the stance asks for).

Stuck spells in walking actions by what was near (OBSERVED, squad and c1-c3): no enemy within 25 tiles 5,292 s; an enemy within 25
tiles but no Engage 1,941 s; Engage 723 s. The spells with an enemy near and no Engage that were opened up (c2 0:43, c3 0:13) were route
waits (the planner refusing or searching), not an overlap.

### Ranked by harm

Real harm first (what the runs show), then what each one does when its trigger is present (the lab A/B below). The cloud runs had
no boss, no Armory, no human and no Old One's Army, so most overlaps never had their trigger there: they are INFERRED for real
play, and OBSERVED in the lab with the trigger.

| rank | overlap (map #) | in the runs (OBSERVED) | with its trigger in the lab (OBSERVED) | status |
|---|---|---|---|---|
| 1 | Combat AI during walks (1) | 2,230 s of walking actions in Engage in the squad run; 48 failed calls with the body held | (moveplan's) | fixed by moveplan (AGENTMARCH) |
| 2 | Scripts waiting out a fight | 2,201 / 1,683 / 2,748 s of script time suspended "fighting" | - | combatleash's |
| 3 | Combat AI during still actions (2) | 190 / 76 / 50 s; the body moved 2+ tiles in 75-90% of it | a 12-block vein with 2 zombies: 14.6 s, footwork 4.8 s; with the rule 9.2 s (no zombies 9.1 s) | fixed here (AGENTSTILL) |
| 4 | Bodyguard decoy (15) | no boss | go_to 35 tiles with King Slime on the body: timed out at 40 s, the decoy held the goal 38 s; with the rule 3.6 s | fixed here (AGENTBODYGUARD) |
| 5 | Rout (5) | none: fear immune in the cloud | routed 1 s into a 40-tile go_to: walked 100+ tiles toward the commander at the world spawn and failed; with the rule 3.5 s | fixed here (AGENTROUT) |
| 6 | Unarmed stand-away (12) | not visible in the samples | no weapon, a zombie 30 tiles ahead: timed out at 30 s, 16 tiles the wrong way; with the rule 2.0 s | fixed here (AGENTUNARMED) |
| 7 | Old One's Army stand-down (28) | none | the body left the field within 3 s; with the rule it stays | fixed here (AGENTOOA) |
| 8 | Render cap on a respawn (30) | none | under a full cap the body stayed dead; with the rule it respawns | fixed here (AGENTROOM) |
| 9 | Reserve order (31) | none | Reserve took the body off the field; with the rule it is refused | fixed here (AGENTRESERVE) |
| 10 | Follow-the-commander hook (22) | none: no human | 9-13 hook plans and 14-20 s on the hook (one timed out at 40 s); with the rule 3.9 s | fixed here (AGENTHOOKFOLLOW) |
| 11 | Hook toward a flier during a march (4) | none recorded | 2 hook plans; once 9 s lost on the hook (13.0 s against 3.9 s); with the rule none | fixed here (MARCHHOOK) |
| 12 | Resupply trip (11) | no Armory | a dry bow, an Armory 20 tiles behind: a 1.8 s errand (6.2 s against 2.6 s), Armory ammo taken; with the rule none | fixed here (AGENTRESUPPLY) |
| 13 | Dungeon Guardian flee (7) | none | timed out at 30 s, 15 tiles back; with the rule 2.2 s | fixed here (AGENTFLEE) |
| 14 | Autonomy fall-back (8) | none | 5 s of fall-back on a 30-tile walk (10.0 s against 3.0 s), free regen; with the rule none | fixed here (AGENTFALLBACK) |
| 15 | Threat dodge, knockback, hop (19, 23) | not visible | 3 slimes on a 45-tile walk: 9 ticks of dodge, 12 of knockback, arrived in 6.6 s | reflexes, left |
| 16 | Spawn grace (10) | about 0.7 s a respawn (the stale-state samples) | - | left (negligible) |

## What changed (agent bodies only; each rule has its own switch)

The rules live in `Common/Agents/Body/AgentOverlap.cs`; every one reads `AgentBodyOn` (the record's agent flag and the master
switch) or an agent controller, so an ordinary levy never takes a new branch. "The agent leads" means an action runs (a
`body_wait` too, since the merge of `placefix`), or a script runs and is not waiting out a fight (`SoldierNPC.AgentLeads`). When
nothing runs, the combat AI keeps its own footing, as moveplan decided for AGENTMARCH.

A `body_wait` is split on purpose, so that this branch and `placefix`'s WAITGUARD agree: the fight's footwork is NOT held during a
wait (`AgentHolding` leaves the wait out), because WAITGUARD lets a waiting body step out up to 4 tiles to strike what comes at it
and keeps it from chasing further; Levy's retreats and decoys (rout, flee, bodyguard) DO give way during a wait (`AgentLeads`
counts it), because none of them is a strike at what comes: each walks the body off the spot the wait guards. The other rules
(unarmed, resupply, fall-back, commander's hook, Old One's Army, render cap, reserve) apply to an agent body whatever it does.

| switch (`LEVY_*=0` turns it off) | where | what it does |
|---|---|---|
| AGENTSTILL | `SoldierNPC.Brain.cs` (TryEngage branch, `MarchWhileEngaged`), `AgentHolding` | an action that holds the body still (mining, placing, a dig's or a build's still step, crafting, using an item; not a wait) keeps it where it is: the fight's footwork gives way, the weapon still fires at a target the body can see. The same march path AGENTMARCH uses for walks. |
| MARCHHOOK | `MarchWhileEngaged` | while an action walks or holds the body, the fight's hook altitude intent (`_hkAltSeen`) is cleared with `WantsAltitude`: no hook toward a flier. |
| AGENTUNARMED | `ThinkUnarmed` | an agent body with no usable weapon never takes the unarmed stand-away (a step back, or a walk to its commander): its action, or its standing still, goes on. |
| AGENTRESUPPLY | `TryResupply`, `TopUp` | no errand to a Levy Armory and no Armory ammo for an agent body (it fights from its own bag); the sidearm swap stays. |
| AGENTBODYGUARD | `ApplyBodyguardBody` | while the agent leads, no decoy legs, no stand at 60 tiles from the commander, no lane step. |
| AGENTROUT | the Routed case of the brain, `AgentRoutLeads`, `UsesPath` | while the agent leads, a routed body does the action: the walk keeps its planned path, the routed target is kept and fired at with the routed aim, the label stays Routed until Fear ends it. |
| AGENTFLEE | the flee branch | while the agent leads, no 30-tile run from a Dungeon Guardian. |
| AGENTFALLBACK | `Autonomy_FallBack` | an agent body never falls back to its commander nor regenerates by the fall-back. |
| AGENTHOOKFOLLOW | `HookFollowCommander` | an agent body never casts its hook after its commander (its walk runs in State Follow). |
| AGENTOOA | `OldOnesArmySystem` (`BlocksSpawn`, `PickCallups`, the stand-down) | the Old One's Army never takes an agent body off the field, never blocks its respawn, never calls it up to a sentry banner. |
| AGENTROOM | `RosterSystem.SpawnBody` | an agent body respawns whatever the render cap ("Soldiers on screen"). The boss-room reserve still holds a respawn while a boss's slots are short. |
| AGENTRESERVE | `RosterSystem.Demobilize`, `SetReserveAll` | Reserve and Stand down all never put an agent body in the reserve. |

Lab infrastructure: a census per agent body (`OvCensus`, lab only) of which system decided for it while its agent led it,
think by think (order, march, hold, engage, routed, rout_led, flee, fallback, grace, resupply, unarmed, bodyguard, blast, arena)
and tick by tick (dodge, charge lane, set dash, hook flight, hook plans by reason, knockback, Avatar flight); `lab_overlap` reads
it, `lab_overlap_switch` flips any rule at run time, and `lab_ov_kit`, `lab_rout`, `lab_autonomous`, `lab_ooa`, `lab_commander`,
`lab_ov_armory`, `lab_ov_npc`, `lab_ov_room`, `lab_ov_reserve` set the triggers (`Common/Agents/Link/AgentOverlapLab.cs`).
`FearSystem.LabNoImmunity` (lab only) lifts the stand-in commander's Spectator fear immunity for the rout trial.

## The lab checks (AL_ONLY_OVERLAP=1, also in the full lab)

`agentlink_test.py e2e_overlap`, on the real body, on the flat strip (x 2351-2530, floor 330; the world spawn and the stand-in
commander at (2102,259), 300 tiles west). Each rule runs twice in one server: switch off (Levy's system acts: the overlap with its
trigger present), then on. Two runs (ov1, ov2) on the first build; the census is in ticks.

| rule | trigger | switch off | switch on |
|---|---|---|---|
| AGENTSTILL | `body_mine_vein`, 12 copper ore in reach, 2 zombies coming | 12/12 in 14.6 s; the fight's footwork decided 288 ticks, the body moved 2 tiles | 12/12 in 9.2 s, held 540 ticks, footwork 0 (no zombies: 9.1 s) |
| MARCHHOOK | go_to 40 tiles, a Demon Eye held 10 tiles over the walk, a Grappling Hook | 2 hook plans toward the eye; ov1 13.0 s with 482 ticks on the hook, ov2 3.9 s | 3.9-4.0 s, no hook plan |
| AGENTUNARMED | no weapon, a zombie held 30 tiles east, go_to 18 tiles east | timed out (30 s) 16 tiles west, stand-away 960-972 ticks | 2.0 s |
| AGENTRESUPPLY | a Wooden Bow with no arrows, an Armory 20 tiles west, go_to 25 tiles east | 6.2-6.4 s, a 108-tick errand to the Armory | 2.5-2.6 s, no errand |
| AGENTBODYGUARD | a bow and arrows, King Slime (harmless) with the body in its sights, go_to 35 tiles | timed out (40 s), the decoy rewrote the goal 2280-2322 ticks | 3.5-3.6 s |
| AGENTROUT | routed 1 s into a go_to 40 tiles east | failed after 11 s, 100+ tiles west (toward the commander), routed 570-600 ticks | 3.5-3.6 s, the rout led 132-138 ticks |
| AGENTFLEE | a Dungeon Guardian held 45 tiles east, go_to 20 tiles east | timed out (30 s) 15 tiles west, flee 966 ticks | 2.2 s |
| AGENTFALLBACK | the Autonomous buff at 20% life, go_to 30 tiles | 10.0-10.1 s, fall-back 294-300 ticks | 3.0 s |
| AGENTHOOKFOLLOW | the commander on a hook 16 tiles east and 10 up, go_to 40 tiles with a Grappling Hook | ov1 timed out (40 s), 13 hook plans, 1,219 ticks on the hook; ov2 30.6 s, 9 plans | 3.9 s |
| AGENTOOA | the Old One's Army running (DD2Event.Ongoing held) | the body left the field within 3 s | the body stayed (7 stand-downs refused) |
| AGENTROOM | 5 ordinary bodies under a render cap of 5; the agent body killed, due to respawn | still dead after 3 s | respawned |
| AGENTRESERVE | Reserve on the agent's record (the Barracks card; Stand down all asks the same of every levy) | the body left the field | refused, the body stays |
| reflexes (measured) | 3 Blue Slimes on a 45-tile walk | - | 6.6 s; dodge 9 ticks, knockback 12, march 384 |

## Left alone, and why

| # | system | why it stays |
|---|---|---|
| 3 | the combat AI during `body_wait` | decided by `placefix` (WAITGUARD, merged here): a waiting body strikes what comes within 4 tiles of its spot and does not chase further; before it, in the squad run the body walked 2+ tiles off in 229 of the 472 s of waits in Engage (OBSERVED). This branch keeps the wait's footwork (AGENTSTILL leaves the wait out) and adds only that the rout, flee and decoy no longer walk a waiting body off its spot (lab: a rout during a wait). |
| 6, 10 | Shaken; spawn grace | Shaken is a damage and aim penalty, not a move; the grace is 45 ticks (OBSERVED about 0.7 s a respawn). |
| 17-21, 23, 24 | blast avoid, arena box, threat dodge, charge lane, worm dodge, fall catch, knockback, player nudge | reflexes or world walls: each lasts ticks, then the action's walk takes over again with its route intact (the 3-slime walk: 9 ticks of dodge, 12-36 of knockback). The nudge pushes a respawned body out of the stand-in commander at the world spawn (a few px). |
| 25 | set-bonus dashes (God Slayer, Solar Flare) | combat moves of endgame sets the agent equipped; INFERRED rare, not measured. |
| 26 | the Avatar of Emptiness void hold (Wrath of the Gods) | every agent body is held still in the void (it has no Follow order). Wrath of the Gods is not in the lab's mods, so it has no lab check; the fix would be one line in `AvatarMode` (an agent body gets mode 0, or 1 with wings). Proposal only. |
| 29 | a boss making room retires the farthest levy body, agent bodies included; its reserve holds a respawn | the NPC table is a hard limit and the boss's segments need the slots. Retiring an agent body is the same overlap as the render cap, but a lab check needs the whole NPC table full of levy bodies (about 195 on a shared 4-core box), so it is a proposal: `BossSlots.FarthestLevy` skips agent records (one line, as AGENTROOM does in `SpawnBody`). |
| 32 | Mind Link (single player) | a human taking a body on purpose. Its "via death" pick takes the next levy, agent bodies included: proposal, `MindControl.PickNext` skips agent records. |

## Other branches on the same seams (for the integrator)

- **placefix** (0d6c0e9, WAITGUARD and the rest): merged here (1da834b). The four conflicts were lines both branches added at
  the same place: the two blocks after `AgentJumpHeld` in `SoldierNPC.Agent.cs` (both kept), the lab registrations in
  `AgentLinkLab.cs` (`AgentPlaceLab.Register(); AgentOverlapLab.Register();`), the flag lines in `agentlink_lab.sh` and the
  argparse line in `agentlink_test.py` (both flags kept). The wait semantics are reconciled as described under "What changed"
  (dd33ab5): `AgentHolding` leaves the wait to WAITGUARD's 4-tile strike, `AgentLeads` counts the wait so no retreat or decoy walks
  a waiting body off its spot.
- **combatleash** (927e568, on moveplan; not merged: still moving). Its edits on the Engage seam are inside `TryEngage`
  (`Leash_Lift` before the target is chosen, `Leash_WriteOff` after) and in `ScriptEngine.InFight` / the suspension (only fights the
  body can take part in; a body in the air is not cut off mid-jump). This branch's edits are after `TryEngage` returns
  (`MarchWhileEngaged`, the AGENTSTILL branch) and in the redirects. They do not touch the same lines: `git merge-tree` of this tip
  and combatleash conflicts only on the argparse line of `agentlink_test.py` (both add a flag); `SoldierNPC.Brain.cs`,
  `ScriptEngine.cs` and `AgentLinkLab.cs` merge on their own. Behaviour, INFERRED from the code (not built together):
  - a target the leash writes off leaves `TryEngage` with no target, so the march or hold path is never entered for it and the
    action simply goes on; a body AGENTSTILL holds never closes on a target, so a target it cannot hurt from its spot is written
    off after 12 s (24 s with a clear line in reach), and comes back if it hits the body (`Leash_Lift`): the two compose;
  - `AgentLeads` reads `ScriptRun.Suspended`; combatleash makes a script suspend for fewer fights, so a script leads more of the
    time and the rout, flee and decoy give way more often: also composes;
  - the census and the recorder's `brain` field will show `order` where combatleash dropped the target, and `march` / `hold` where
    the combat AI kept one while an action ran.

## Proposals that touch ordinary levies (not applied)

- `MarchWhileEngaged` writes `State = Engage` straight over Shaken (a Return or map march; for agent bodies AGENTMARCH and AGENTSTILL
  share the path). Fear relabels the body Shaken on the next tick, before Combat reads it, so the penalty holds; but every think the
  label flips twice, the state clock restarts, an NPC sync is sent and a SHAKEN bark is tried (INFERRED from the code). A fix keeps
  Shaken when it is set.
- The routed anchor of a levy with no barracks is its commander (`RoutedAnchor` with `LEVY_ROUTLEASH`). For an army levy that is the
  intent; noted because every agent-body retreat this audit found walked toward the stand-in commander at the world spawn.

## Suspicions (INFERRED, not measured)

- The stand-in commander of every cloud run is a Spectator. That made every agent body fear immune (no Shaken or Routed sample in any
  run), so the cloud runs never test fear; and one studied Guide to Autonomy would make every agent body Autonomous (fixed for the
  fall-back by AGENTFALLBACK; the Autonomous target priority still applies).
- Formation defence cuts an agent body's damage taken by 2% for each levy (agent bodies included) within 15 tiles: the six-agent squad
  took up to 10% less damage than a player would. A parity leak, not movement.
- The Haikus' "aggressive" stance (above) costs them more than any single movement bug in the squad run. The tool text could say that
  aggressive also chases what it sees, wherever that is.

## Measuring the next run

The run recorder's sample now ends with `brain, move` (viewer/FORMAT.md): which Levy system decided the agent body's goal at its last
think, and which moved it instead of its walk since the last sample. The 12-20 runs could only show the Levy state (Engage, Routed,
...); dodges, hooks, stand-aways and the decoy left it at Follow or Idle. `overlap_measure.py run.jsonl.gz [...] --view view.jsonl.gz
[...]` prints the tables above, and a table of who decided while each action ran when the new fields are there.

## Gates

On the merged tip (placefix merged, dd33ab5):

- Full agent lab, run 1: **504 pass / 9 fail**. Five of the nine are one cascade. The explore check with a zombie held inside the
  rock face (it fails on moveplan's tip too: the script waits on the hidden zombie) kept the body in that fight for 14 s of the
  check's 17 (run of 2f8d38f: 13 s, then 19 tiles east), so "explore heading east" failed and the body came out at 19 HP. The
  queue's gun check then lost the body to its held 100,000-HP zombie: the recorder's new `brain` field shows `engage` for every
  sample (the queue was suspended for the fight and no action ran, so none of this branch's rules acts there). The next four
  sections (agentfix, night, agentfix2, companion detours) then found no body during the 60-s respawn and stopped at their first
  teleport. The other three are the known ones (the hidden hostile, the two craft rope checks). Every overlap check (27, the rout
  during a wait included: off, the waiting body walked 66 tiles west; on, it did not move) and every placefix check (place, wait,
  give, bounds, vein, shelter: 23) passed.

- Full agent lab, run 2 (same build): **559 pass / 5 fail, 74 exception lines** (the lab's own fault tests). Three are the known ones
  (the hidden hostile, the two craft rope checks); the explore-east and queue checks passed this time, so run 1's cascade was the
  hidden-zombie fight running a few seconds longer. The other two passed in run 1 of the same build and in 2f8d38f's run: `craft:
  body_mine_vein mines the whole connected vein ...` (14 of 14 mined; one of the two blocks it must leave was gone; placefix changed
  the vein's drops in `AgentVein.cs`) and `coopux 3` (an agent's say: one floating line expected, 19 -> 21 counted). The
  dig-under-a-world-Work-Bench failure of moveplan's tip is gone (placefix's LEVY_DIGAROUND). All 27 overlap checks and all 23
  placefix checks passed in both runs.
- Ordinary levies on the merged build (the same travel course, two runs each): base 15/15, mean 77.4 s, max 92.8-93.3 s; merged
  15/15, mean 77.2-77.5 s, max 93.2-93.3 s; no stuck, no teleport, 12 falls and 105 routes in every run.

Before the merge (87d129a and earlier, as marked):

- Overlap section (`AL_ONLY_OVERLAP=1`, tML 08, ports 9680/9681): 26/26 pass, 0 exception lines (ov3, the rule build 2f8d38f).
- The same section on the final build (4398646, with the recorder fields): 26/26, 0 exception lines; the lab's own run.jsonl then shows,
  per action, the seconds each system decided (go_to: order 82, bodyguard 38, march 16, flee 16, unarmed 16, routed 10, fall-back 5,
  resupply 2, rout_led 2; moved instead of the walk: hook flight 16, knockback 6, dodge 2), the off arms of the A/B.
- Ordinary levies (CombatHarness travel, `LEVY_HARNESS_SCENARIO=travel`, 15 levies with no gear, boots, wings and hooks, the 900-tile
  walk course carved into a ShipWorld copy, `LEVY_TRAVEL_FROM=20 TO=920 CMDFAR=20 NOHOP=1`, four runs each, alternating):

  | build | arrived | mean arrival | max arrival | stuck | teleports | falls | routes found | route nodes |
  |---|---|---|---|---|---|---|---|---|
  | base 0c71e59 (moveplan) | 15/15 x4 | 77.2-77.4 s | 92.8-93.3 s | 0 | 0 | 12 | 105 | 168,362-170,130 |
  | this branch 4398646 | 15/15 x4 | 77.0-77.3 s | 92.8-93.4 s | 0 | 0 | 12 | 105 | 168,190-169,859 |

  Per levy, the mean arrival differs by -1.25 to +0.68 s (mean -0.12 s): inside the base's own run-to-run spread.
- Movement course (`AL_ONLY_MOVE=1`, 219 trials, one run) on 4398646: **192 pass, 156 reached, 3 deaths, 390 stuck spells**;
  moveplan's tip had 191 / 154 / 3 / 400 (its base 191 / 151 / 4 / 459). The course clears hostiles, so none of these rules has its
  trigger there; the difference is run-to-run noise. Deaths: real05-underground (go), real18-cavern (go_to script), real-explore2
  (explore), all spots that also killed a body on moveplan's base or tip.
- Full agent lab (`AL_TIMEOUT=6000 agentlink_lab.sh -b -t 08`) on 2f8d38f: **535 pass / 4 fail, 74 exception lines**; moveplan's
  tip had 510 / 4 / 74. The 25 new passes are this section; the four failures are the same four moveplan's tip has (the explore
  check with a hostile inside rock, the two craft rope checks, the agentfix dig under a world Work Bench); the 74 lines are the lab's
  own fault tests (34 silently caught, the recipe-hook and bad-argument checks).
