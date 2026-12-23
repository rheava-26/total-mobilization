# Parity audit: an agent body against a Terraria player with the same gear

Branch `parity2`, from `rc328` (ea0a741d). Eve's rule (12-22): "If there's any system or mechanic that exists in the game that you're unsure about, check what Terraria actually does to players and try to mimic that." So every claim below about a player comes from Terraria's own code: tModLoader 2026.08.3.0 (`/home/user/tml-bin/tml/tModLoader.dll`) decompiled with ilspycmd 11.3, cited by class and method. Nothing about the player is from memory.

OBSERVED = measured on the real agent body in the agent lab (`AL_ONLY_PARITY2=1`, section `e2e_parity2`, or another lab named on the row). INFERRED = read from the code, not run.

The earlier audit for ordinary levies is `levy-mod/docs/PARITY_AUDIT.md` (11-14, the `levyrules` decisions at its end). Movement (jump, run, climb) is `climbhome`'s and is only noted here. Fall damage is decided (Eve 12-21): agent bodies take full fall damage.

## How the rules are switched

Every change is agent-only: each seam reads `SoldierNPC.AgentBodyOn` (the record's agent flag and the master switch) before it does anything, so an ordinary levy never takes a new branch. The switches are in `Common/Agents/Parity/PlayerRules.cs`; the lab flips them at run time (`lab_p2_switch`). Two groups, by the coordinator's rule (12-22):

- **Fixes, on by default** (`LEVY_<NAME>=0` gives the body Levy's rule back): a Terraria mechanic that a player with the same gear gets differently.
- **Questions for Eve, off by default** (`LEVY_<NAME>=1` turns the player's rule on): a Levy mechanic that reaches the body because it is a levy. Off means no change from today.

| switch | group | default | what it does when on |
|---|---|---|---|
| `AGENTFORMATION` | decided (task 1) | on | no formation defense for an agent body |
| `FIGHTLOSING` | information (task 2) | on | the `fight_losing` event |
| `AGENTIFRAMES` | fix | on | Player.Hurt's immunity window (40 / 20 / 80 ticks), not 0.75 of it |
| `AGENTRESPAWN` | fix | on | Player.GetRespawnTime (10 s; 15 s in Expert and Master; +10 s with a boss near, multiplayer) |
| `AGENTDEATHDROP` | fix | on | Player.DropCoins per stack by mode, and the large gems |
| `AGENTDROWN` | fix | on | drowns as a player (Player.CheckDrowning) whatever SoldiersCanDrown says; status shows the breath |
| `AGENTLAVA` | fix | on | Player.Update's lava hit (80, its own cooldown, On Fire! 7 s) |
| `AGENTMANA` | fix | on | Player.UpdateManaRegen on the dummy |
| `AGENTUSESPEED` | fix | on | CombinedHooks.TotalUseTime / TotalAnimationTime (attack speed) |
| `AGENTDODGE` | fix | on | the Black Belt and Brain of Confusion dodges; 120-tick dodge windows with a Cross Necklace |
| `AGENTWHIP` | fix | on | a whip lash deals the weapon's damage (not 4x) |
| `AGENTHAZARDS` | fix | on | Player.ApplyTouchDamage: Burning on hot tiles, suffocation in sand, the spike cooldown slot, whatever SoldiersTakeTileHazards says |
| `AGENTMELEEHIT` | fix | on | Player.ProcessHitAgainstNPC's knockback, armor penetration and luck on a melee swing |
| `AGENTARMORY` | question | off | no free Armory potions |
| `AGENTSTATIONS` | question | off | only the stations a player standing there gets |
| `AGENTARMYBUFFS` | question | off | no officer auras, Holding Banner, served drinks or meals |
| `AGENTFEAR` | question | off | fearless (no Shaken, no Routed) |
| `AGENTDMGSETTING` | question | off | the "Soldier damage" setting never scales the body |

WHIP and DODGE are in the fix group: the Black Belt and the Brain of Confusion are vanilla dodges in Player.Hurt, and a player's whip lash deals its weapon's damage (the 4x is a Levy constant laid on a vanilla projectile, not a Levy system the body belongs to). Both touch an earlier Levy decision for ordinary levies (below), which stays as it is for them.

## The table

| # | area | mechanic | Terraria (player) | agent body before parity2 | verdict |
|---|---|---|---|---|---|
| 1 | damage taken | defense formula | `Player.Hurt`: `HurtModifiers.ToHurtInfo(damage, statDefense, DefenseEffectiveness)` | the same sequence on the dummy (`SoldierNPC.PlayerSequence`); G16 OBSERVED (ParityBodyLab: slimes, zombies, demon eyes within range of a vanilla Player) | same |
| 2 | damage taken | damage reduction | `ApplyVanillaHurtEffectModifiers`: endurance, Solar shield, Beetle orbs, Paladin | the same factors (`PlayerSequence`, `IncomingSetScale`), INFERRED | same |
| 3 | damage taken | formation defense | no term for allies near in `Player.Hurt` | 2% per levy within 15 tiles, to 20% (OBSERVED: 6 near, hit 44 for 50) | differs (fixed, `AGENTFORMATION`, decided) |
| 4 | damage taken | immunity after a hit | `Player.Hurt(HurtInfo)`: 40 ticks, 20 for 1 damage, x2 with `longInvince`; slot hits use `hurtCooldowns` | 0.75 of that (`LevyConstants.HitImmuneScale`); OBSERVED hit every 30 ticks | differs (fixed, `AGENTIFRAMES`; Eve's 0.75 for levies stays) |
| 5 | damage taken | dodges | `Player.Hurt`: FreeDodge, Black Belt 1 in 10, Brain of Confusion 1 in 6 (4 s cooldown buff 321), Hallowed shadow dodge, ConsumableDodge; windows 80 / 120 | FreeDodge, ConsumableDodge and the Hallowed dodge (80 always); no Black Belt, no Brain of Confusion (OBSERVED 0 of 300) | differs (fixed, `AGENTDODGE`; ordinary levies too since 12-23, `LEVYDODGE`, section 17) |
| 6 | damage taken | knockback taken | `Player.Hurt(HurtInfo)`: velocity = Knockback x dir, Y = -7/9 Knockback | the same velocity (`PlayerOnHit`); steering held up to 12 ticks (`_knockTicks`), INFERRED | same (the steering hold is movement, noted for climbhome) |
| 7 | damage taken | incoming damage roll | `Player.Update_NPCCollision`: `Main.DamageVar(damage, -luck)` | `Main.DamageVar(damage)` (no luck), INFERRED | differs (proposal) |
| 8 | damage taken | hostile projectiles | `Projectile.Damage`: x2, the player's sequence, cooldown slots | the player's sequence (`ModifyHitByProjectile` + `PlayerSequence`); ProjParityCheck OBSERVED for levies, same path, INFERRED for agents | same |
| 9 | damage dealt | weapon damage | `Player.GetWeaponDamage` | `Dummy.GetWeaponDamage` (`SoldierNPC.WeaponDamage`), INFERRED | same |
| 10 | damage dealt | crits | `GetWeaponCrit`, roll `rand(1,101) <= crit`, x2 | the same (`SoldierNPC.CritChance`), INFERRED | same |
| 11 | damage dealt | melee knockback, armor penetration, luck | `ProcessHitAgainstNPC`: `GetWeaponKnockback`, `GetWeaponArmorPenetration`, `ToHitInfo(..., luck)` | item knockback, no gear armor penetration, luck 0 (`MeleeEffects.StrikeNpc`); OBSERVED kb 4.5 with a Titan Glove, no necklace penetration | differs (fixed, `AGENTMELEEHIT`) |
| 12 | damage dealt | shots Levy's own code spawns | the item's shoot through ItemCheck carries `GetWeaponKnockback` and the player's armor penetration | `WeaponUse.Spawn` and 30 call sites pass `item.knockBack`; no armor penetration added, INFERRED | differs (proposal) |
| 13 | damage dealt | use time | `CombinedHooks.TotalUseTime / TotalAnimationTime` (attack speed) | the item's `useTime` / `useAnimation` (`WeaponUse.FinishUse`, `UseCycle`); OBSERVED 25 with Feral Claws | differs (fixed, `AGENTUSESPEED`) |
| 14 | damage dealt | whip lash damage | the whip projectile at the weapon's damage | x4 (`LevyConstants.WhipRealDamageMult`); OBSERVED Leather Whip median 59 a hit | differs (fixed, `AGENTWHIP`; the 4.0 for levies stays) |
| 15 | damage dealt | very fast melee | swings at the item's use time | raised to a floor with damage paid back (`WeaponUse.SwingFloor`, `RateComp`), INFERRED | differs (proposal; question) |
| 16 | damage dealt | the damage setting | none | `SoldierDamageMultiplier` (1 by default) scales the body; OBSERVED 2.0 at setting 2 | differs (question, `AGENTDMGSETTING`) |
| 17 | regen | life regeneration | `Player.UpdateLifeRegen` | the same method on the dummy (`SoldierNPC.RegenPass`); [LevyRules] OBSERVED for levies, same path, INFERRED for agents | same |
| 18 | regen | mana regeneration | `Player.UpdateManaRegen`, delay `((1 - mana/max) x 240 + 45) x 0.7` after a spend | 12 a second idle, 6 in a fight, or 40% / 20% of the pool (`SoldierNPC.RegenMana`); OBSERVED full in 3 s where a player has 32 | differs (fixed, `AGENTMANA`) |
| 19 | regen | potion sickness | `Player.ApplyPotionDelay` (60 s; 45 s Restoration; x0.75 Philosopher's Stone) | the dummy's own `ApplyPotionDelay` (`PotionDelayFor`); OBSERVED 3480 ticks 2 s after a Lesser Healing Potion | same |
| 20 | regen | free Armory potions | none | a hurt body near an Armory drinks its potions (`SoldierNPC.Potions`); OBSERVED | differs (question, `AGENTARMORY`) |
| 21 | breath | drowning | `Player.CheckDrowning`: breath 200, -1 a step, 2 life a step when empty | only with SoldiersCanDrown (off by default); OBSERVED no damage | differs (fixed, `AGENTDROWN`) |
| 22 | environment | lava | `Player.Update`: 80 through Hurt (cooldown slot 4: 40 ticks), On Fire! 420; Lava Rose -45 / -210; Ash Wood halves | `NPC.Collision_LavaCollision`: 50 every 30 ticks, On Fire! 420, a 20-tick general window; OBSERVED 50 / 30 | differs (fixed, `AGENTLAVA`) |
| 23 | environment | lava protection | Obsidian Skin, Lava Charm frames, Lava Waders, fireWalk | the same flags off the dummy (`BodyLava`); G5 OBSERVED (ParityBodyLab) | same |
| 24 | environment | tile hazards | `GetHurtTile` / `ApplyTouchDamage`: hot = Burning 20 ticks (30 life a second), sand = Suffocation after 5 touches, spikes hit on cooldown slot 0, always | only with SoldiersTakeTileHazards (on by default); hot = On Fire! 180 (4 a second); no suffocation; spikes on the general window; OBSERVED 8 life in 2 s on hellstone | differs (fixed, `AGENTHAZARDS`) |
| 25 | environment | debuffs from hits | `StatusFromNPC` / `StatusPlayer` through `Player.AddBuff` (Expert duration, gear immunity) | the dummy catches them and they move to the body (`PlayerOnHit`); damage over time by `UpdateLifeRegen` on a scratch player (`DebuffDot`), INFERRED | same |
| 26 | death | respawn wait | `Player.GetRespawnTime`: 600; +600 boss within 4000 px (multiplayer); x1.5 Expert | 3600 always (`LevyConstants.RegularRespawnTicks`); OBSERVED | differs (fixed, `AGENTRESPAWN`) |
| 27 | death | coins and gems dropped | `Player.KillMe`, `DropCoins`: each stack keeps half (Classic), a quarter (Expert), nothing (Master); large gems drop | half the coins' value reminted, any mode; gems kept; OBSERVED | differs (fixed, `AGENTDEATHDROP`) |
| 28 | death | where it respawns | the bed, else the world spawn (`Player.Spawn`) | the bed (`TryRespawnAtBed`), else the world spawn | same |
| 29 | death | fall damage | `Player.Update`: past 25 + extraFall tiles, 10 a tile, through Hurt | the same rule (`SoldierNPC.Fall`), always on for agents | same (decided) |
| 30 | buffs | potions and food | `Player.UpdateBuffs` | the real `UpdateBuffs` on the dummy (`BodyBuffs`); G6 OBSERVED (27 potions and foods) | same |
| 31 | buffs | scene stations | campfire, heart lantern, star in a bottle, sunflower, bast statue in the scan box | the same box (`StationBuffSystem.SceneFlags`), INFERRED | same |
| 32 | buffs | use stations | Ammo Box, Sharpening Station, Crystal Ball, Bewitching Table, War Table, Slice of Cake give their buff to whoever uses them | also every station by a Levy Armory and the commander's own station buffs (`StationBuffSystem.For`); OBSERVED the commander's Crystal Ball | differs (question, `AGENTSTATIONS`) |
| 33 | Levy-only | army buffs | none | officer auras (Morale, Dryad's Blessing, Well Fed), the Holding Banner, drinks and meals served to the army; OBSERVED Morale and Ale | differs (question, `AGENTARMYBUFFS`) |
| 34 | Levy-only | fear | none | Shaken (damage x0.6, wider aim) and Routed; OBSERVED Shaken at 80 fear | differs (question, `AGENTFEAR`) |
| 35 | Levy-only | Autonomy | none | the Autonomous buff (a Spectator commander who read the Guide to Autonomy) reorders the combat AI's targets; the fall-back is gone (overlap's AGENTFALLBACK), INFERRED | differs (question, no switch) |
| 36 | Levy-only | officers' services | none | the Nurse heals, the Merchant hands out ammo and potions, the Goblin Tinkerer reforges the weapon, the Guide steadies aim and calls volleys, the Witch Doctor's venom adds to hits, INFERRED | differs (question, no switch) |
| 37 | Levy-only | aim | a player aims by hand | the combat AI's aim error by grade and the AimAccuracy setting, INFERRED | differs (question, no switch) |
| 38 | mining | pick speed and power | `ItemCheck` with `pickSpeed`, `GetPickaxeDamage` | the real `ItemCheck` on the dummy (`AgentFrame`), INFERRED | same |
| 39 | placement | reach | tools: `tileRangeX/Y + tileBoost`; placing: `+ blockRange` (Builder Potion, Toolbelt); range accessories raise the static range for the local player | `AgentWorld.InReach` reads the static `Player.tileRangeX` and is not given `blockRange` for placing, INFERRED | differs (proposal) |
| 40 | information | being hit | the health bar | `hit` names the nearest hostile, not the attacker; nothing said a fight was being lost | differs (fixed: `fight_losing`, task 2) |

Verdict counts (40 rows): **same 15** (row 29, fall damage, is Eve's decision already); **differs, fixed 13** (row 3 decided by Eve, row 40 the new event); **differs, proposal 4** (rows 7, 12, 15, 39); **questions for Eve 8** (rows 16, 20, 32 to 37; row 15 is a proposal and a question too). Two fixes, rows 4 and 14, change an earlier Eve decision for agent bodies only (question 9).

## Details

### 1. Formation defense (task 1, decided)
`LevyOptions.FormationDr` cut a levy's damage by 2% for each other living, un-routed levy within 15 tiles (`LevyConstants.Formation`), and `SoldierNPC.ModifyIncomingHit` and `ModifyHitByProjectile` applied it. `Player.Hurt` has no such term. Now `FormationDr` returns 0 for an agent body (`AGENTFORMATION`), so no agent body gets a cut, and no agent body lowers another agent body's damage either. An agent body still counts toward an ordinary levy's formation: that is ordinary-levy behaviour, left as it was.

OBSERVED (5 ordinary levies and a second agent body within 15 tiles, the same 50-damage strike, no damage variation): switch off, agent cut 12%, hit 44; on, cut 0, hit 50; the second agent body the same. The ordinary levy beside them: 12% in both arms, 8% with the agent bodies moved away.

### 2. The fight_losing event (task 2)
What an agent learned before: `hit` (damage over 45 ticks, with the NEAREST hostile within 30 tiles, not the attacker), `hp_low` (under `retreat_hp`, 25% by default), `death`, and `status` (its life, enemies' life when damaged). Nothing said "you are losing this fight".

`Common/Agents/Link/AgentFightWatch.cs`, run from `AgentWatch.Detect` every tick. It keeps the last 10 s of the body's life drops with the attacker the soldier recorded (`LastAttackerIndex`, the realLife root for worms), the strikes (`HitsTaken`), and the body's own hits (`LootCredit.OnSoldierHit` feeds `AgentFightWatch.Dealt` for agent bodies; one bool read for ordinary levies). It fires when: named attackers took 15% of max life or more in the window, the body was hit in the last 3 s, its life fell 35% of max in the window or is at half or less, and at the rates seen its life runs out before theirs (their life lost to anyone, allies included). Throttle: once per fight; again only 5 s later and after a further 25% of max life lost; a fight ends after 10 s without a hit. Information only: it never moves, stops or heals the body (Eve: the body does not retreat on its own). `LEVY_FIGHTLOSING=0` turns it off; it is not in the default pauseOn.

Text, OBSERVED: "You are losing a fight with Zombie (beside you). It hit you 4 times for 40 damage in 3 s; your life is 45/100. Zombie is at 100% life, and your hits have not hurt it. At this rate your life runs out in about 2 s." With the body's hits landing: "Zombie is at 98% life; your hits took 160 life from it." `data` carries the numbers (attackers with hits, damage, life, dealt; seconds to the body's and the attackers' end).

OBSERVED: an unarmed body under a 3000-life zombie: one event in 12 s (24 hits, kept alive); a Night's Edge body against a 6000-life zombie hitting for 30: the event, with what its hits took; a Night's Edge body against a 300-life zombie hitting for 10 (5 hits, the zombie down in 3.4 s): no event.

### 3. Immunity after a hit
`Player.Hurt(HurtInfo)`: `immuneTime` 40 for a general hit, 20 when it did 1 damage, plus as much again with `longInvince` (Cross Necklace, Star Veil); a hit with a cooldown slot (0, 1, 3, 4) starts only `hurtCooldowns[slot]`. Levy gives every levy 0.75 of that (`LevyConstants.HitImmuneScale`, "0.4 s to 0.3 s", shipped in 2.0.40). For an agent body `SoldierNPC.ImmuneScaled` returns the player's own number (`AGENTIFRAMES`), in `HitImmuneTicks`, the dodge windows, the gear's real `Player.Hurt` window and the Nameless Deity's short window. OBSERVED: a zombie held against the pinned body hit it every 30 ticks with the switch off and every 40 with it on.

### 4. Dodges
`Player.Hurt` rolls, after `PlayerLoader.FreeDodge`: `blackBelt && rand(10) == 0` -> `NinjaDodge`; `brainOfConfusionItem` and `rand(6) == 0` with no buff 321 -> `BrainOfConfusionDodge` (buff 321 for 240 ticks: +10% crit); `shadowDodge` -> `ShadowDodge`; then `ConsumableDodge`. Each dodge sets every window to 80, 120 with `longInvince`. Levy's sequence ran FreeDodge and ConsumableDodge and the Hallowed dodge (80 always). `AGENTDODGE` adds the two rolls in vanilla's order and the 120-tick window. OBSERVED (300 runs of the body's own hit sequence): Black Belt 0 off, 28 and 33 on (two runs); Brain of Confusion 0 off, 45 and 50 on; without clearing its cooldown, 1 dodge in 60.

### 5. Respawn wait
`Player.KillMe` sets `respawnTimer = GetRespawnTime(pvp)`: 600; +600 when a boss (or an Eater of Worlds segment) is within 4000 px (Manhattan) and `Main.netMode != 0`; x1.5 in Expert (and Master); x2 in For the Worthy with another player present. Levy waited 3600 for every regular. `AGENTRESPAWN` calls the real `GetRespawnTime` on the body's dummy, standing where the body died. OBSERVED: 3600 off, 600 on (Classic), 900 Expert, 900 Master, 1200 with King Slime near (the lab server is multiplayer).

### 6. Coins and gems on death
`Player.KillMe` for softcore and journey: every large gem (1522 to 1527, 3643) drops; `DropCoins` (not in PvP) drops each coin stack minus what it keeps: `stack / 2` in Classic, `(int)(stack * 0.25)` in Expert, 0 in Master. Levy took half the coins' total value and reminted it, in any mode, and kept the gems. OBSERVED with 1 platinum, 3 gold, 5 silver, 7 copper and a Large Ruby: off, 51 gold 52 silver 53 copper fell, the ruby stayed; on, Classic 1 / 2 / 3 / 4 and the ruby fell, Expert 1 / 3 / 4 / 6, Master everything. Mediumcore and hardcore still drop the whole bag (`DropItems`; INFERRED close, not compared slot by slot).

### 7. Drowning and breath
`Player.CheckDrowning`: under water without gills the breath falls 1 a step (`breathCDMax`), at 0 the player loses 2 life a step; air brings it back. Levy ran the same method on the dummy only with SoldiersCanDrown (off by default). `AGENTDROWN` runs it for agent bodies whatever the setting (only the harness override changes it), as fall damage. `status` now shows `breath N/M` when the meter is not full (a player sees the bubbles). OBSERVED (head under water, breath set to 2): off no damage; on 28 drowning steps, 56 life in 3 s. Not done: the route planner does not yet treat a long dive as dangerous (movement, climbhome's).

### 8. Lava
`Player.Update`, the lava block: with no `lavaImmune`, `lavaTime` spent and `hurtCooldowns[4]` run out, `Hurt(ByOther(2), 80, 0, cooldownCounter 4)` and On Fire! 420 (remix 200 / 630; Ash Wood halves and takes 210 off; Obsidian Rose takes 45 and 210 off; both cancel). An agent body took `NPC.Collision_LavaCollision`: 50 every 30 ticks, On Fire! 420, and Levy's HitEffect gave a 20-tick window against every other hit. `AGENTLAVA`: after the body's AI, `lavaImmune` is held on for the collision step only (ProvisionsBody's PreAI puts the real flag back before the AI reads it next tick), and `BodyLava.Tick` takes the player's hit through the body's hit sequence on the lava slot. OBSERVED (body pinned in lava, 500 life): off 50 (51 with an On Fire! tick) every 30 ticks; on 80 every 40 ticks, On Fire! on.

### 9. Mana regeneration
`Player.UpdateManaRegen` with `Player.Update`'s `maxRegenDelay` and `CheckMana`'s delay after a spend. Levy refilled at a flat rate. `AGENTMANA` runs `UpdateManaRegen` on the dummy every tick (its Mana Regeneration Band, potion, Star in a Bottle and Arcane Crystal are on it from the stat pass); a spend seen since the last pass restarts the delay; Levy's own Star in a Bottle tick is skipped (the bottle's bonus is inside the method). OBSERVED, a 100-mana pool emptied at once, 182 ticks: off full (100); on 32, and a fresh Player running its own `UpdateManaRegen` over the same ticks from the same start: 32.

### 10. Use speed
A player's use time is `CombinedHooks.TotalUseTime(useTime, player, item)` (attack speed through `GetWeaponAttackSpeed`, the hooks), the animation `TotalAnimationTime`. The combat AI used the item's own numbers (`WeaponUse.FinishUse`, `UseCycle.AnimationFor`). `AGENTUSESPEED` asks the dummy. Levy's swing floor for very fast melee still applies on top (row 15). OBSERVED, Feral Claws (+12% melee speed), Night's Edge: 25 / 25 off, 22 / 22 on, the same as `CombinedHooks` on the dummy.

### 11. Whip lash damage
A player's whip throws the item's projectile at the weapon's damage. Levy's real lash multiplies it by 4 (`WhipRealDamageMult`, set when the real lash replaced the hand-made one and kept for levies; docs/whipreal/RESULTS.md: per hit 45.7 for a levy, 13.7 for a player with a Leather Whip). `AGENTWHIP` uses 1. OBSERVED, Leather Whip on a 0-defense target: median 59 a hit off, 14 on.

### 12. Tile hazards
`Player.GetHurtTile` and `ApplyTouchDamage`, every tick: a hot tile without `fireWalk` gives Burning (67) for 20 ticks (lifeRegen -60, half speed); a suffocating tile (sand, silt, slush) overlapping the body by more than 2 px counts up `suffocateDelay` to 5, then Suffocation (68) (lifeRegen -40); a bleeding tile gives Bleeding 240 to 600; spikes hit for `DamageVar(touch damage, -luck)` through Hurt on cooldown slot 0; thorns break. Levy, for every levy and only with SoldiersTakeTileHazards: On Fire! 180 on hot tiles, no suffocation ("the player's alone"), checks every 4 ticks and only out of the general window, spikes on the general window. `AGENTHAZARDS` runs the player's step for agent bodies, whatever the setting (as fall damage). OBSERVED on hellstone for 2 s: off On Fire!, 8 life; on Burning, 65 life. Inside a sand column for 2 s: off nothing; on Suffocation, 35 life.

### 13. Melee strikes
`Player.ProcessHitAgainstNPC`: the swing's knockback is `GetWeaponKnockback(item, item.knockBack)` (Titan Glove, Titan Potion, the class knockback), `modifiers.ArmorPenetration += GetWeaponArmorPenetration(item)` (Shark Tooth Necklace, Sharpened, the class penetration), and the damage roll uses the player's luck. Levy's `MeleeEffects.StrikeNpc` used the item's knockback, no gear penetration and luck 0. `AGENTMELEEHIT` adds the three for agent bodies. OBSERVED (Night's Edge, Shark Tooth Necklace, Titan Glove, a defense-30 target, 200 strikes each): off mean 24.94, knockback 4.5; on mean 27.08 (+2.1, the necklace's 5 against defense 30 is 2.5), knockback 9.

### 14. Same, with the evidence
- Defense, damage reduction, hostile projectiles and debuffs from hits run the player's hit sequence on the dummy (`SoldierNPC.PlayerHit.cs`): ParityBodyLab G16 and ProjParityCheck OBSERVED it for levies; agent bodies take the same path.
- Knockback taken: the same velocity as `Player.Hurt(HurtInfo)`. The steering hold (`Knock_Hold`, up to 12 ticks) is a movement matter for climbhome.
- Life regeneration and potion sickness: `Player.UpdateLifeRegen` and `Player.ApplyPotionDelay` on the dummy ([LevyRules] for levies; OBSERVED 3480 ticks of sickness 2 s after a Lesser Healing Potion here).
- Potions and food: the real `Player.UpdateBuffs` (G6, 27 potions and foods OBSERVED).
- Lava protection, accessory slots, featherfall: G5, G8 OBSERVED (ParityBodyLab).
- Crit and weapon damage: `GetWeaponCrit` and `GetWeaponDamage` on the dummy (INFERRED).
- Mining: vanilla `ItemCheck` on the dummy with its `pickSpeed` (INFERRED).

### 15. Proposals (agent-only, not built)
- Incoming damage roll with luck (row 7): `ContactDamage` passes `-Dummy.luck` to `Main.DamageVar` for an agent body. Small.
- Shots Levy's code spawns (row 12): `WeaponUse.Spawn` takes `Dummy.GetWeaponKnockback(item, kb)` and adds the dummy's armor penetration for agent bodies. About 30 call sites pass `item.knockBack`; one seam in `Spawn` would cover them.
- Reach (row 39): `AgentWorld.InReach` reads the static `Player.tileRangeX`, which the last dummy run as the local player set (a range accessory on one agent body can widen another's until the next pass; INFERRED), and placing is not given `blockRange`. Proposal: compute the body's range from its own dummy (5 / 4, +3 / +2 with `equippedAnyTileRangeAcc`, +1 with a Toolbox, + `blockRange` for placing) and set `Player.tileRangeX/Y` to it for the span of `AgentFrame.Run`. Needs a lab check first (a Builder Potion's extra tile).
- The `hit` event names the nearest hostile within 30 tiles, not the attacker. `fight_losing` names the attacker; `hit` could too (`LastAttackerName`).

### 16. Ordinary levies (proposals only, not built)
Every fix above is a mismatch for ordinary levies too: the missing Black Belt and Brain of Confusion dodges, the NPC lava strike, the flat mana regeneration, the item use time with no attack speed, melee knockback and armor penetration, the On Fire! on hot tiles and no suffocation, Levy's coin rule. Each is a one-line widening of the agent seam, and each changes the army's balance, so each is Eve's call. Two are her decisions already (the 0.75 window, the 4x lash) and stay. The dodges were approved on 12-23 and are built (section 17); the rest stay proposals.

### 17. The dodges for ordinary levies (levymove, Eve 12-23: "Dodge accessories should work for levies")
`LEVY_LEVYDODGE` (default on; `=0` gives Levy's rule back). Every vanilla number from tML 2026.08 decompiled (ilspycmd 11.3):

| vanilla dodge (Player.Hurt, in this order) | ordinary levy before | now (LEVYDODGE) |
|---|---|---|
| `PlayerLoader.FreeDodge` (mods) | in the hit sequence | unchanged |
| Black Belt and Master Ninja Gear (`blackBelt`, set by `ApplyEquipFunctional` for 963 and 984): `rand(10) == 0` -> `NinjaDodge` | none | the same roll; window 80, 120 with `longInvince`; the smoke (dust 31, gores 61-63) |
| Brain of Confusion (`brainOfConfusionItem`, 3223): `rand(6) == 0` while buff 321 is off -> `BrainOfConfusionDodge` | none | the same roll; buff 321 for 240 ticks; window 80 / 120; the illusion ring (`brainOfConfusionDodgeAnimationCounter`, drawn by `LegacyPlayerRenderer.DrawPlayerFull` for its first 30 ticks) |
| Cerebral Mindtrick (buff 321, `Player.UpdateBuffs`: `allCrit += 10`, `minionDamage += 0.1`) | no stat case (and an agent body's real buff pass skips it: `Main.debuff[321]`) | in the dummy's buff table, so both kinds of body get it |
| Brain of Confusion's confusion (`Player.Hurt(HurtInfo)` -> `OnHurt_Part3`: each enemy, chance `(300 + 2 x damage) / 500`, within a range that grows with the damage; projectile 565) | only inside the gear frame (`GearOnHurt`), which a Brain alone never starts | the dummy's own `OnHurt_Part3` (reflection, in its frame slot) after a landed hit the frame did not replay; every body |
| Hallowed set, Holy Protection (`shadowDodge` -> `ShadowDodge`: `longInvince ? 120 : 80`) | Levy's own (ready on a hit, 30 s), 80 always | 120 with a Cross Necklace or Star Veil |
| `PlayerLoader.ConsumableDodge` (mods) | in the hit sequence | unchanged |

- **Which hits roll them.** Player.Update hands a player's fall damage and `ApplyTouchDamage` a spike's to `Player.Hurt` with `dodgeable` left true, so the rolls run on Levy's fall, tile-hazard and hostile-blade paths too (`TryPlayerDodgeRoll`); contact and projectile hits roll them inside the player hit sequence (`PlayerDodge`, which replaces parity2's agent-only `AgentPlayerDodge`). Agent bodies keep `AGENTDODGE`; their fall path never ran the sequence, so it gains the same rolls (a consistency fix).
- **Who.** Every friendly body the Hallowed dodge already covered: Regulars and militia. Hostile (Warbands) bodies are left as they were.
- **The window** after a vanilla dodge is the player's 80 / 120 for an ordinary levy, as its Hallowed dodge always was; Levy's 0.75 stays for the window after a hit (Eve's levy value). Agent bodies take theirs through `AGENTIFRAMES`.
- **Not changed.** Levy checks the Hallowed dodge before the hit sequence, where vanilla rolls the belt and the brain first; it matters only with both worn (vanilla keeps Holy Protection when the belt dodged). Lava on an ordinary levy is the NPC's lava strike (no vanilla dodge reaches it for any levy; `AGENTLAVA` is agent-only). Tabi and the Shield of Cthulhu are dashes, not dodges, and already work in the boots slot; the parry is the Brand of the Inferno's (and the Sergeant United Shield's) raised shield, a weapon's right-click guard rather than an accessory, which levies do not raise (Arkhalis has none in vanilla).
- **OBSERVED** (`AL_ONLY_PARITY2=1 AL_MOVE_ARGS="--p2-only levydodge"`, `lab_p2_levy_dodge` on an ordinary levy, 300 tries a check, switch off / on): Black Belt 0 / 29, window 80; Master Ninja Gear in the boots slot 0 / 35; Brain of Confusion 0 / 35 with buff 321 after it, 1 in 60 without clearing its cooldown; Brain with a Cross Necklace 0 / 62, window 120; the fall and spike path with the belt 0 / 36; buff 321 crit 4 -> 14, summon damage 1.0 -> 1.1; the confusion (6 slimes, 20 hurts) 0 / 77; Hallowed 80 / 80, with a Cross Necklace 80 / 120; live, a held zombie on a pinned levy for 12 s each: off 48 hits and no dodge, on 21 hits and 5 dodges. 12 / 0, and parity2's own AGENTDODGE checks unchanged (34 / 300, 43 / 300, 1 / 60).

## Questions for Eve

Each is a Levy mechanic that reaches an agent body because it is a levy. Today's behaviour is kept (the switch is off); turning it on gives the body what a player gets.

1. **Armory potions** (`AGENTARMORY`). Today: a hurt agent body near a Levy Armory drinks the Armory's healing, mana and buff potions for free. A player drinks only what it carries.
2. **Stations** (`AGENTSTATIONS`). Today: an agent body gets every station by an Armory (Ammo Box, Sharpening Station, Crystal Ball, Bewitching Table, War Table, cake) and the station buffs its commander used, without using them. A player gets a use station's buff by using it.
3. **Army buffs** (`AGENTARMYBUFFS`). Today: officer auras (Princess Morale, Dryad's Blessing, the Angler's Well Fed), the Holding Banner, and drinks and meals served to the army reach agent bodies. A player gets none of them.
4. **Fear** (`AGENTFEAR`). Today: an agent body takes fear in a boss fight and turns Shaken (damage x0.6, wider aim) or Routed (overlap's AGENTROUT keeps the agent's action leading). In the cloud runs the stand-in commander is a Spectator, so fear never happened there; in co-op and single player it does. A player has no fear.
5. **The "Soldier damage" setting** (`AGENTDMGSETTING`). Today: the setting (1 by default) scales an agent body's damage. A player's damage comes from its gear.
6. **Autonomy** (no switch built). Today: with a Spectator commander who read the Guide to Autonomy, an agent body carries the Autonomous buff and its combat AI ranks bosses and hard hitters first. A player picks its own targets (the agent can, with `set_tactics focus`).
7. **Officers' services** (no switch built). Today: the Nurse heals agent bodies, the Merchant hands them ammo and potions, the Goblin Tinkerer reforges their weapons, the Guide steadies their aim and calls volleys, the Witch Doctor's venom rides their hits. A player gets none of these from an officer.
8. **Aim** (no switch). Today: the combat AI aims an agent body's weapon with the Levy grade's aim error and the AimAccuracy setting. A player aims by hand; the agent cannot aim the combat AI itself.
9. **Two earlier decisions** I changed for agent bodies only, by the rule above; say if you want them back: the 0.75 immunity window (agent bodies now get a player's 40 ticks) and the 4x whip lash (agent bodies now lash at the weapon's damage). Ordinary levies keep both.

## Lab checks

`AL_ONLY_PARITY2=1 tools/agents/agentlink_lab.sh -t 08` (also in the full lab, after the agentevents checks). Groups: `AL_MOVE_ARGS="--p2-only formation,fight,iframes,death,drown,lava,whip,dodge,mana,usespeed,hazards,meleehit,armory,stations,levy"`. Lab commands: `Common/Agents/Link/AgentParity2Lab.cs` (`lab_p2_*`: switches, a body pin, a life-drop log, the body's numbers, deaths with a set purse and mode, breath, an Armory's potions, the commander's station buff, army buffs, fear, the damage setting, an NPC's numbers, the body's hits, the hit sequence and the melee strike run n times, mana with a fresh Player as the reference, use time). The section turns the lab's hp_low freeze off while it runs (it stopped the world under the fights) and puts it back.

Section results are in the gates below.

## Gates

The code on the tip is f431f721 (the commits after it change only documents).

- **This section** (`AL_ONLY_PARITY2=1`, ports 9670/9671): 40 checks. A standalone run on 3a016fc7 had 34 / 1 (the Armory check's own bound: natural regeneration gave the body 4 life in 2 s; the bound was loosened from 41 to under 60, the switch-on evidence being the untouched potions and no sickness, which it still asserts); the hazard and melee groups were added after and passed on their own (8 / 1 then 3 / 0: the first melee run used the Water Walking Boots' id for the Shark Tooth Necklace). All 40 passed inside the full lab below.
- **Full agent lab** (`AL_TIMEOUT=6000 agentlink_lab.sh -b -t 08`):
  - run 1 on 510b4ac5: stopped by me after the overlap section. A stub agent (a8) parked for the whole run in a 7 x 4 pocket that the world's cave water had flooded now drowned (`AGENTDROWN`), again and again, and each hp_low froze the lab world for 60 s (the lab's pauseOn is hp_low and a stub never answers). Five overlap checks and the respawn section failed under the freezes; the `bounds: explore with max_distance 14` check failed before them (the explore's progress event came before its end; it passed in the next sys run and in run 2). Fix, test plumbing only: `lab_setup` seals the far stubs' pockets with stone (f431f721). `AL_ONLY_SYS=1` then 65 / 0.
  - run 2 on f431f721: **649 pass / 0 fail, 72 exception lines** (the lab's own fault tests: "Silently Caught Exception" for refused arguments, as on rc328's runs, which had 74). All 27 overlap checks and all 40 parity2 checks passed.
- **Ordinary levies, CombatHarness travel** (`LEVY_HARNESS_SCENARIO=travel`, 15 levies with no gear, boots, wings and hooks, the 900-tile walk course carved into a ShipWorld copy, `LEVY_TRAVEL_FROM=20 TO=920 CMDFAR=20 NOHOP=1`, the command in OVERLAP_AUDIT.md "Gates"), alternating builds:

  | build | run | arrived | ticks | routes found | route nodes |
  |---|---|---|---|---|---|
  | base ea0a741d (rc328) | 1 / 2 / 3 | 15/15 x3 | 5695 / 5708 / 5709 | 105 x3 | 82,049 / 83,815 / 84,372 |
  | parity2 f431f721 | 1 / 2 / 3 | 15/15 x3 | 5714 / 5652 / 5678 | 105 x3 | 83,912 / 81,906 / 82,481 |

  Inside the base's own spread. One tip run logged 3 exception lines, all one vanilla race the harness is known for (`AmbienceServer.FindPlayerThatCanSeeBackgroundAmbience`, documented in `Common/Testing/WorldStep.cs`); the others none. Every shared seam this branch touched reads `AgentBodyOn` first, so an ordinary levy takes the same path as before (listed per file in the commit messages); the travel course has no fight, so for the combat seams that argument is the evidence (INFERRED), not a measurement.
