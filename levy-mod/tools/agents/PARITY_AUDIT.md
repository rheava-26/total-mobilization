# Parity audit: an agent body against a Terraria player with the same gear

Branches `parity2` (from `rc328`, ea0a741d) and `parity3` (from `worktree-levy-stardust`, b57f07bf, which has parity2 merged; `worktree-levy-stardust` merged in again at 692a5890, realgoto, before the gates).

Eve's rules:
- 12-22: "If there's any system or mechanic that exists in the game that you're unsure about, check what Terraria actually does to players and try to mimic that."
- 12-23: "Agents should use the exact same measurements as players. Levies can stay the exact same." Earlier the same day: "we should have them act like normal people."

So every claim below about a player comes from Terraria's own code: tModLoader 2026.08.3.0 (`/home/user/tml-bin/tml/tModLoader.dll`) decompiled with ilspycmd 11.3, cited by class and method. Nothing about the player is from memory.

OBSERVED = measured on the real agent body in the agent lab (`AL_ONLY_PARITY2=1`, section `e2e_parity2`, or another lab named on the row). INFERRED = read from the code, not run.

The earlier audit for ordinary levies is `levy-mod/docs/PARITY_AUDIT.md` (11-14, the `levyrules` decisions at its end). Movement (jump, run, climb) is `climbhome`'s and is only noted here. Fall damage is decided (Eve 12-21): agent bodies take full fall damage.

## How the rules are switched

Every change is agent-only: each seam reads `SoldierNPC.AgentBodyOn` (the record's agent flag and the master switch), or `PlayerRules.IsAgent` on a record, before it does anything, so an ordinary levy never takes a new branch. The switches are in `Common/Agents/Parity/PlayerRules.cs`; the lab flips them at run time (`lab_p2_switch`).

**Every switch is on by default** (Eve 12-23). `LEVY_<NAME>=0` gives the agent body the levy rule back. Ordinary levies keep Levy's rules either way: the 0.75 immunity window, the x4 whip lash, the army's perks, fear.

| switch | group | default | on: the agent body gets |
|---|---|---|---|
| `AGENTFORMATION` | decided (Eve 12-22) | on | no formation defense |
| `FIGHTLOSING` | information | on | the `fight_losing` event |
| `AGENTIFRAMES` | fix | on | Player.Hurt's immunity window (40 / 20 / 80 ticks), not 0.75 of it |
| `AGENTRESPAWN` | fix | on | Player.GetRespawnTime (10 s; 15 s in Expert and Master; +10 s with a boss near, multiplayer) |
| `AGENTDEATHDROP` | fix | on | Player.DropCoins per stack by mode, and the large gems |
| `AGENTDROWN` | fix | on | drowning as a player (Player.CheckDrowning) whatever SoldiersCanDrown says; status shows the breath |
| `AGENTLAVA` | fix | on | Player.Update's lava hit (80, its own cooldown, On Fire! 7 s) |
| `AGENTMANA` | fix | on | Player.UpdateManaRegen on the dummy |
| `AGENTUSESPEED` | fix | on | CombinedHooks.TotalUseTime / TotalAnimationTime (attack speed) |
| `AGENTDODGE` | fix | on | the Black Belt and Brain of Confusion dodges; 120-tick dodge windows with a Cross Necklace |
| `AGENTWHIP` | fix | on | a whip lash at the weapon's damage (not x4) |
| `AGENTHAZARDS` | fix | on | Player.ApplyTouchDamage: Burning on hot tiles, suffocation in sand, the spike cooldown slot, whatever SoldiersTakeTileHazards says |
| `AGENTMELEEHIT` | fix | on | Player.ProcessHitAgainstNPC's knockback, armor penetration and luck on a melee swing |
| `AGENTARMORY` | Eve 12-23 | on | no free Armory potions; the Armory's reforge run leaves its weapons alone |
| `AGENTSTATIONS` | Eve 12-23 | on | only the stations a player standing there gets |
| `AGENTARMYBUFFS` | Eve 12-23 | on | no officer auras, Holding Banner, served drinks or meals |
| `AGENTFEAR` | Eve 12-23 | on | no fear (no Shaken, no Routed) |
| `AGENTDMGSETTING` | Eve 12-23 | on | the "Soldier damage" setting never scales it |
| `AGENTAUTONOMY` | Eve 12-23 (parity3) | on | no Autonomous buff: no target reordering, no fall-back |
| `AGENTOFFICERS` | Eve 12-23 (parity3) | on | no officer service (Nurse, Merchant, Goblin Tinkerer, Guide, Arms Dealer, Demolitionist, Witch Doctor, the marks) |
| `AGENTSERVICES` | fix (parity3) | on | the paid Nurse heal, the reforge and the shop at vanilla's price and rules |
| `AGENTHITBY` | fix (parity3) | on | the `hit` event names what hit it |

AGENTARMORY to AGENTDMGSETTING were parity2's questions for Eve, off by default; Eve answered on 12-23 and they are on now. WHIP and DODGE were always in the fix group: the Black Belt and the Brain of Confusion are vanilla dodges in Player.Hurt, and a player's whip lash deals its weapon's damage.

## The table

| # | area | mechanic | Terraria (player) | agent body before parity2 | verdict |
|---|---|---|---|---|---|
| 1 | damage taken | defense formula | `Player.Hurt`: `HurtModifiers.ToHurtInfo(damage, statDefense, DefenseEffectiveness)` | the same sequence on the dummy (`SoldierNPC.PlayerSequence`); G16 OBSERVED (ParityBodyLab: slimes, zombies, demon eyes within range of a vanilla Player) | same |
| 2 | damage taken | damage reduction | `ApplyVanillaHurtEffectModifiers`: endurance, Solar shield, Beetle orbs, Paladin | the same factors (`PlayerSequence`, `IncomingSetScale`), INFERRED | same |
| 3 | damage taken | formation defense | no term for allies near in `Player.Hurt` | 2% per levy within 15 tiles, to 20% (OBSERVED: 6 near, hit 44 for 50) | differs (fixed, `AGENTFORMATION`, decided) |
| 4 | damage taken | immunity after a hit | `Player.Hurt(HurtInfo)`: 40 ticks, 20 for 1 damage, x2 with `longInvince`; slot hits use `hurtCooldowns` | 0.75 of that (`LevyConstants.HitImmuneScale`); OBSERVED hit every 30 ticks | differs (fixed, `AGENTIFRAMES`; Eve 12-23: agents the player's 40, ordinary levies keep 0.75) |
| 5 | damage taken | dodges | `Player.Hurt`: FreeDodge, Black Belt 1 in 10, Brain of Confusion 1 in 6 (4 s cooldown buff 321), Hallowed shadow dodge, ConsumableDodge; windows 80 / 120 | FreeDodge, ConsumableDodge and the Hallowed dodge (80 always); no Black Belt, no Brain of Confusion (OBSERVED 0 of 300) | differs (fixed, `AGENTDODGE`; ordinary levies too since 12-23, `LEVYDODGE`, section 23) |
| 6 | damage taken | knockback taken | `Player.Hurt(HurtInfo)`: velocity = Knockback x dir, Y = -7/9 Knockback | the same velocity (`PlayerOnHit`); steering held up to 12 ticks (`_knockTicks`), INFERRED | same (the steering hold is movement, noted for climbhome) |
| 7 | damage taken | incoming damage roll | `Player.Update_NPCCollision`: `Main.DamageVar(damage, -luck)` | `Main.DamageVar(damage)` (no luck), INFERRED | differs (proposal) |
| 8 | damage taken | hostile projectiles | `Projectile.Damage`: x2, the player's sequence, cooldown slots | the player's sequence (`ModifyHitByProjectile` + `PlayerSequence`); ProjParityCheck OBSERVED for levies, same path, INFERRED for agents | same |
| 9 | damage dealt | weapon damage | `Player.GetWeaponDamage` | `Dummy.GetWeaponDamage` (`SoldierNPC.WeaponDamage`), INFERRED | same |
| 10 | damage dealt | crits | `GetWeaponCrit`, roll `rand(1,101) <= crit`, x2 | the same (`SoldierNPC.CritChance`), INFERRED | same |
| 11 | damage dealt | melee knockback, armor penetration, luck | `ProcessHitAgainstNPC`: `GetWeaponKnockback`, `GetWeaponArmorPenetration`, `ToHitInfo(..., luck)` | item knockback, no gear armor penetration, luck 0 (`MeleeEffects.StrikeNpc`); OBSERVED kb 4.5 with a Titan Glove, no necklace penetration | differs (fixed, `AGENTMELEEHIT`) |
| 12 | damage dealt | shots Levy's own code spawns | the item's shoot through ItemCheck carries `GetWeaponKnockback` and the player's armor penetration | `WeaponUse.Spawn` and 30 call sites pass `item.knockBack`; no armor penetration added, INFERRED | differs (proposal) |
| 13 | damage dealt | use time | `CombinedHooks.TotalUseTime / TotalAnimationTime` (attack speed) | the item's `useTime` / `useAnimation` (`WeaponUse.FinishUse`, `UseCycle`); OBSERVED 25 with Feral Claws | differs (fixed, `AGENTUSESPEED`) |
| 14 | damage dealt | whip lash damage | the whip projectile at the weapon's damage | x4 (`LevyConstants.WhipRealDamageMult`); OBSERVED Leather Whip median 59 a hit | differs (fixed, `AGENTWHIP`; Eve 12-23: agents x1, ordinary levies keep x4) |
| 15 | damage dealt | very fast melee | swings at the item's use time | raised to a floor with damage paid back (`WeaponUse.SwingFloor`, `RateComp`), INFERRED | differs (proposal; question) |
| 16 | damage dealt | the damage setting | none | `SoldierDamageMultiplier` (1 by default) scales the body; OBSERVED 2.0 at setting 2 | differs (fixed, `AGENTDMGSETTING`, Eve 12-23) |
| 17 | regen | life regeneration | `Player.UpdateLifeRegen` | the same method on the dummy (`SoldierNPC.RegenPass`); [LevyRules] OBSERVED for levies, same path, INFERRED for agents | same |
| 18 | regen | mana regeneration | `Player.UpdateManaRegen`, delay `((1 - mana/max) x 240 + 45) x 0.7` after a spend | 12 a second idle, 6 in a fight, or 40% / 20% of the pool (`SoldierNPC.RegenMana`); OBSERVED full in 3 s where a player has 32 | differs (fixed, `AGENTMANA`) |
| 19 | regen | potion sickness | `Player.ApplyPotionDelay` (60 s; 45 s Restoration; x0.75 Philosopher's Stone) | the dummy's own `ApplyPotionDelay` (`PotionDelayFor`); OBSERVED 3480 ticks 2 s after a Lesser Healing Potion | same |
| 20 | regen | free Armory potions | none | a hurt body near an Armory drinks its potions (`SoldierNPC.Potions`); OBSERVED | differs (fixed, `AGENTARMORY`, Eve 12-23) |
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
| 32 | buffs | use stations | Ammo Box, Sharpening Station, Crystal Ball, Bewitching Table, War Table, Slice of Cake give their buff to whoever uses them | also every station by a Levy Armory and the commander's own station buffs (`StationBuffSystem.For`); OBSERVED the commander's Crystal Ball | differs (fixed, `AGENTSTATIONS`, Eve 12-23) |
| 33 | Levy-only | army buffs | none | officer auras (Morale, Dryad's Blessing, Well Fed), the Holding Banner, drinks and meals served to the army; OBSERVED Morale and Ale | differs (fixed, `AGENTARMYBUFFS`, Eve 12-23) |
| 34 | Levy-only | fear | none | Shaken (damage x0.6, wider aim) and Routed; OBSERVED Shaken at 80 fear | differs (fixed, `AGENTFEAR`, Eve 12-23) |
| 35 | Levy-only | Autonomy | none: the Autonomous buff sheds itself off a player (`AutonomousBuff.Update`); a player's shot goes where it aims | the Autonomous buff reorders the combat AI's targets (bosses, then anything hitting for 60 or more); OBSERVED the far hard hitter picked over the near zombie | differs (fixed, `AGENTAUTONOMY`, Eve 12-23) |
| 36 | Levy-only | officers' services | none from an officer (the vanilla NPC's buttons below, rows 41 to 43) | the Nurse heals, the Merchant hands out potions and ammo, the Goblin Tinkerer rerolls the weapon, the Guide and the Arms Dealer steady aim, the Guide's volley, the Arms Dealer's free ammo, the Demolitionist's grenades, the Witch Doctor's venom, the marks' +25% on its shots; OBSERVED each | differs (fixed, `AGENTOFFICERS`, Eve 12-23) |
| 37 | Levy-only | aim | a player aims by hand | the combat AI's aim error by grade and the AimAccuracy setting, INFERRED | kept (Eve 12-23: agents keep the combat AI's aim error) |
| 38 | mining | pick speed and power | `ItemCheck` with `pickSpeed`, `GetPickaxeDamage` | the real `ItemCheck` on the dummy (`AgentFrame`), INFERRED | same |
| 39 | placement | reach | tools: `tileRangeX/Y + tileBoost`; placing: `+ blockRange` (Builder Potion, Toolbelt); range accessories raise the static range for the local player | `AgentWorld.InReach` reads the static `Player.tileRangeX` and is not given `blockRange` for placing, INFERRED | differs (proposal) |
| 40 | information | being hit | the health bar | `hit` named the nearest hostile, not the attacker; nothing said a fight was being lost | differs (fixed: `fight_losing`, task 2; `AGENTHITBY` names what hit it, OBSERVED) |
| 41 | town NPCs | the Nurse's heal | `Main.GUIChatDrawInner`: the Heal button; price = missing life + 100 for each debuff she can remove with over 1 s left, x3 / 10 / 25 / 60 / 100 / 150 / 200 by the world's progress, x2 Expert, x the town's price; tML's ModifyNurseHeal / ModifyNursePrice; removes the debuffs not in `BuffID.Sets.NurseCannotRemoveDebuff` | the `service heal` action: the missing life in copper, x2 after the Eye, Skeletron and the Wall each; removes every debuff but Potion Sickness; OBSERVED 39 copper where vanilla's quote was 210 | differs (fixed, `AGENTSERVICES`) |
| 42 | town NPCs | the reforge | `Main.DrawInventory`, the reforge slot: value x stack, ItemLoader.ReforgePrice, x0.8 with a Discount Card, x the town's price, / 3; `Player.BuyItem`, `ItemLoader.CanReforge`, `PreReforge`, `ResetPrefix`, `Prefix(-2)`, `PostReforge` on the item | the `service reforge` action: value x the town's price / 3 (at least 1), no Discount Card, no reforge hooks, the item made afresh; OBSERVED with a Discount Card: 900 copper where vanilla's slot takes 720 | differs (fixed, `AGENTSERVICES`) |
| 43 | town NPCs | shop prices | `Player.GetItemExpectedPrice`: x0.8 with `discountAvailable`, which `Player.Update` sets from `discountEquipped` (a Discount Card or Greedy Ring) | the dummy never runs `Player.Update`, so the agent's shop never saw the Discount Card; OBSERVED the Merchant's whole stock at full price with one worn | differs (fixed, `AGENTSERVICES`) |
| 44 | Levy-only | the Armory's reforge run | none: nobody rerolls a player's weapons | the commander's Armory reforge run rerolled the weapons in an agent body's hands; OBSERVED on the run's list | differs (fixed, `AGENTARMORY`, Eve 12-23) |
| 45 | buffs | monster banners | `SceneMetrics.ScanAndExportToMain`: the banners in the player's own buff-scan box; `Player.ApplyBannerOffenseBuff` / `ApplyBannerDefenseBuff` | the commander's banners wherever the body is (`BannerBuffs`: "a levy fights under the commander's standard"), INFERRED | differs (proposal) |
| 46 | town NPCs | the Dryad's ward | `Projectile.AI_111_DryadsWard`: while the Dryad casts it, the local player within 300 to 1200 px gets Dryad's Blessing (165) for 2 s; enemies get Dryad's Bane (186) | nothing: the ward reaches only `Main.myPlayer` and town NPCs, INFERRED | differs (proposal) |

Verdict counts (46 rows, parity3): **same 15** (row 29, fall damage, is Eve's decision already); **differs, fixed 24** (row 3 decided by Eve 12-22; rows 16, 20, 32 to 36 and 44 by Eve's 12-23 answer; rows 41 to 43 new in parity3; row 40 also names the attacker now); **kept by Eve's decision 1** (row 37, aim error); **differs, proposal 6** (rows 7, 12, 15, 39, 45, 46). No question is open. Rows 4 and 14 differ between agents and ordinary levies by Eve's 12-23 answer (agents the player's, ordinary levies Levy's).

Parity2's counts (40 rows) were: same 15, fixed 13, proposals 4, questions 8.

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

### 14. The Levy perks, off for agents (Eve 12-23)
Parity2's five questions are on by default now: `AGENTARMORY` (no free Armory potions), `AGENTSTATIONS` (only the stations a player standing there gets), `AGENTARMYBUFFS` (no officer auras, Holding Banner, served drinks or meals), `AGENTFEAR` (no fear), `AGENTDMGSETTING` (the "Soldier damage" setting never scales the body). The code is parity2's; only the default changed, and the A/B checks of parity2 run unchanged. `AGENTARMORY` also keeps an Armory's reforge run off the weapons in an agent body's hands (`ArmoryTE.ReforgeCandidates`, row 44): nobody rerolls a player's weapons. OBSERVED: the run's list held the agent body's weapon with the switch off and not with it on; the ordinary levy's in both arms.

### 15. Autonomy (`AGENTAUTONOMY`)
A player has no Autonomous buff: Levy's own `AutonomousBuff.Update` deletes it from a player, and no game code picks a player's target. For a levy of a Spectator who read the Guide to Autonomy, `AutonomySystem` keeps the buff on, and `SoldierTargeting.PickTarget` ranks bosses first, then anything hitting for 60 or more (`ThreatTier`), and the levy falls back hurt (`Autonomy_FallBack`, already off for agents by overlap's `AGENTFALLBACK`). Now `AutonomySystem.Pulse` passes agent bodies by, and `IsAutonomous` is false for one, so a buff put on another way does nothing. The agent picks a target itself with `set_tactics focus`.

OBSERVED (the guide read, the lab's Spectator commander, a zombie 3 tiles off hitting for 10 and one 9 tiles off hitting for 80): off, the agent body Autonomous and its combat AI's pick the far zombie; on, no buff and the near one. The ordinary levy beside it: Autonomous and the far one in both arms. The overlap section's `AGENTFALLBACK` trial holds `AGENTAUTONOMY` off while it runs (an Autonomous agent body is the levy rule now).

### 16. Officers (`AGENTOFFICERS`)
What a player gets from each of these NPCs, in vanilla:
- **Nurse**: only the paid Heal button (`Main.GUIChatDrawInner`, row 41). Nothing at range, nothing free.
- **Merchant, Arms Dealer, Demolitionist, Witch Doctor**: their shops (`Main.GUIChatDrawInner` opens them with `OpenShop`; the player pays with `Player.BuyItem`). No handouts, no free ammo, no grenades but the ones the player carries.
- **Goblin Tinkerer**: the paid reforge slot (`Main.DrawInventory`, row 42).
- **Guide**: help and the crafting menu (`Main.GUIChatDrawInner`, `InGuideCraftMenu`). Nothing for aim or for when a player shoots.
- **Witch Doctor's venom**: a player's melee hits envenom only under a Flask of Venom (buff 71 sets `meleeEnchant = 1` in `Player.UpdateBuffs`; `Player.StatusToNPC` puts Venom on for 5 to 9 s).
- **The Dryad's and the Tax Collector's mark**: Levy's shred amps the army's shots only, never the commander's own weapon (`MarkSystem.IsArmyProjectile`). Vanilla's Dryad does give a player near her Dryad's Blessing (row 46, a proposal).

Levy's officers served an agent body as a levy. Now, for an agent body: the Nurse's most-wounded scan passes it by (her heal and where she stands, `NurseKit.MostWounded`); the Merchant's handouts skip it (`MerchantKit.HandOut`); the Goblin Tinkerer's reroll skips it (`GoblinTinkererKit.Tick`); the Guide's volley does not pull its shot (`GuideKit.CallVolley`); no officer's aim factor or free ammo reaches it (`OfficerSupport.AimErrorFactor`, `AmmoIsFree`); the Demolitionist's sappers do not use it (`DemolitionistKit.ArmSappers`); the Witch Doctor's venom does not ride its hits (`LootCredit.OnSoldierHit`, `VenomSystem.Covers`); a mark does not add to its shots (`MarkAmpGlobalNPC`). Officer auras (Morale, Dryad's Blessing, Well Fed) were already off by `AGENTARMYBUFFS`. The Painter's paint is the same for everyone: a painted enemy loses defense against any hit and hits a player softer too (`PaintGlobalNPC`). The summoning officers' units fight beside the body, as another player's minions would. An agent still uses these NPCs as a player does: the shop tool and `body_buy` / `body_sell`, `body_service heal` and `body_service reforge` (row 41 to 43).

OBSERVED (a real officer for the lab's stand-in commander, held 3 to 4 tiles off, paid from a lab barracks; an ordinary levy beside the agent body as the control), switch off / on: the Arms Dealer's aim factor 0.6 / 1.0 and free ammo yes / no on the agent body (the control 0.6 and yes in both); the Guide's volley pulled the agent body's cooldown to 0 / left it at 3 (the control 0 in both); the Witch Doctor's venom on 20 / 0 of 40 agent hits (the control 9 and 14); the mark's multiplier on an agent shot 1.25 / 1.0 (the control 1.25 in both); the sappers' grenade from the agent body 1 / 0 (the control 1 in both); the Nurse healed the agent body from 50 to 100 / left it at 53 (the control healed in both); the Merchant's potion took the agent body from 30 to 86 with potion sickness / nothing, life 36 (the control's potion in both); the Goblin Tinkerer made the agent body's plain Copper Shortsword "Strong" / left it plain (he rerolled the control's to "Legendary").

### 17. Paid services at vanilla's price (`AGENTSERVICES`)
- **The Nurse** (`body_service heal`). Vanilla (`Main.GUIChatDrawInner`): the price is the missing life plus 100 for each debuff she can remove that has more than a second left, times 3 after the Eye, 10 after the Eater or the Brain, 25 after Skeletron or the Queen Bee, 60 in Hardmode, 100 after a mechanical boss, 150 after Plantera, 200 after Golem; twice that in Expert; times the town's price (`currentShoppingSettings.PriceAdjustment`, happiness); then tML's `ModifyNurseHeal` and `ModifyNursePrice`. She heals to full and removes the debuffs not in `BuffID.Sets.NurseCannotRemoveDebuff`; with full life and such a debuff she still charges and treats it. Levy's action charged the missing life in copper, doubled after the Eye, Skeletron and the Wall each, and removed every debuff but Potion Sickness. Now the action takes vanilla's quote (`ServiceAction.NurseQuote`, the hooks run on the body's dummy). OBSERVED (no boss down, Classic, the town's price 1.5, 40 life missing and Poisoned): vanilla's quote 210 copper, Levy's 40; with the switch on the paid heal took 210 copper, healed 40 and treated the Poisoned debuff; off, 39 copper (one point had come back).
- **The reforge** (`body_service reforge`). Vanilla (`Main.DrawInventory`): value x stack, `ItemLoader.ReforgePrice` (which may forbid the discount), x0.8 with a Discount Card, x the town's price, / 3; then `Player.BuyItem`, `ItemLoader.CanReforge`, `PreReforge`, `ResetPrefix`, `Prefix(-2)`, `PostReforge` on the item itself. Levy's action had no Discount Card and no hooks, and made the item afresh (losing a mod's data on it). OBSERVED with a Discount Card worn, an Iron Broadsword (value 1800) and the Goblin Tinkerer's town price 1.5: Levy's action charged 900 copper; with the switch on, 720 (vanilla's: 1800 x 0.8 x 1.5 / 3).
- **The shop** (`shop`, `body_buy`, `body_sell`). `Player.GetItemExpectedPrice` takes 20% off with `discountAvailable`, which `Player.Update` sets from `discountEquipped`; the body's dummy never runs `Player.Update`, so the agent never had the Discount Card's price. Now the shop frame sets it as `Player.Update` does. OBSERVED with a Discount Card worn: every item of the Merchant's stock (10 at 1 silver or more) costs 0.8 of the switch-off price with the switch on.

### 18. The hit event (`AGENTHITBY`)
The `hit` event (damage within 45 ticks, summed) named the hostile nearest the body within 30 tiles. Now `AgentWatch` books each tick's lost life to what took it: a strike the body took that tick (`HitsTaken`) goes to the creature that struck it or shot the projectile (`LastAttackerIndex`, a worm's root), else to the projectile, a fall, lava or the spikes; a drowning step to drowning; life lost standing in lava to lava; anything else to the debuffs whose damage over time a player takes (`Player.UpdateLifeRegen`: Poisoned, Venom, On Fire!, Hellfire, Frostburn, Frostbite, Cursed Inferno, Burning, Suffocation, Electrified, The Tongue in Expert; and a modded debuff). Text: "Took 23 damage (Zombie here); HP 77/100." With more than one: "Took 15 damage (8 from Zombie E, 7 from Blue Slime E); HP 85/100." `data.by` is the largest, `data.sources` has each with its kind and damage. OBSERVED (a harmless slime held on the body, a zombie striking it): off, "(Blue Slime here)" each time; on, "(Zombie here)". On Fire! with the slime on it: off "(Blue Slime here)", on "(On Fire!)".

### 19. Eve's decisions recorded (12-23)
- **Aim** (row 37): agent bodies keep the combat AI's aim error (the grade's, the AimAccuracy setting, the books' and Veteran's factors). Officers' aim help is off by `AGENTOFFICERS` (it is an officer's service, not the aim model).
- **Immunity window and whip** (rows 4 and 14): agent bodies keep the player's 40-tick window and the x1 whip lash; ordinary levies keep 0.75 and x4. No change from parity2.

### 20. Same, with the evidence
- Defense, damage reduction, hostile projectiles and debuffs from hits run the player's hit sequence on the dummy (`SoldierNPC.PlayerHit.cs`): ParityBodyLab G16 and ProjParityCheck OBSERVED it for levies; agent bodies take the same path.
- Knockback taken: the same velocity as `Player.Hurt(HurtInfo)`. The steering hold (`Knock_Hold`, up to 12 ticks) is a movement matter for climbhome.
- Life regeneration and potion sickness: `Player.UpdateLifeRegen` and `Player.ApplyPotionDelay` on the dummy ([LevyRules] for levies; OBSERVED 3480 ticks of sickness 2 s after a Lesser Healing Potion here).
- Potions and food: the real `Player.UpdateBuffs` (G6, 27 potions and foods OBSERVED).
- Lava protection, accessory slots, featherfall: G5, G8 OBSERVED (ParityBodyLab).
- Crit and weapon damage: `GetWeaponCrit` and `GetWeaponDamage` on the dummy (INFERRED).
- Mining: vanilla `ItemCheck` on the dummy with its `pickSpeed` (INFERRED).

### 21. Proposals (agent-only, not built)
- Incoming damage roll with luck (row 7): `ContactDamage` passes `-Dummy.luck` to `Main.DamageVar` for an agent body. Small.
- Shots Levy's code spawns (row 12): `WeaponUse.Spawn` takes `Dummy.GetWeaponKnockback(item, kb)` and adds the dummy's armor penetration for agent bodies. About 30 call sites pass `item.knockBack`; one seam in `Spawn` would cover them.
- Reach (row 39): `AgentWorld.InReach` reads the static `Player.tileRangeX`, which the last dummy run as the local player set (a range accessory on one agent body can widen another's until the next pass; INFERRED), and placing is not given `blockRange`. Proposal: compute the body's range from its own dummy (5 / 4, +3 / +2 with `equippedAnyTileRangeAcc`, +1 with a Toolbox, + `blockRange` for placing) and set `Player.tileRangeX/Y` to it for the span of `AgentFrame.Run`. Needs a lab check first (a Builder Potion's extra tile).
- Monster banners (row 45): an agent body takes the banners in its own buff-scan box, as `SceneMetrics.ScanAndExportToMain` gives a player, not the commander's wherever it is. `BannerBuffs.Scan` already reads vanilla's box around a player; it needs a per-body cache and the four call sites (`SoldierNPC.Damage` contact and projectile defense, `MeleeEffects` offense, `BannerGlobalNPC`) given the body. A lab check needs a hung banner (`TileID.Banners` under a ceiling block) near the commander and then near the body.
- The Dryad's ward (row 46): while a town Dryad casts it, an agent body within the ward's radius (300 px, growing to 600 and then 1200 px, as `AI_111_DryadsWard`) gets Dryad's Blessing (165) for 120 ticks, as the local player does. It is a vanilla town NPC's effect on players that never reaches an NPC body.

### 22. Ordinary levies (proposals only, not built)
Every fix above is a mismatch for ordinary levies too: the missing Black Belt and Brain of Confusion dodges (built for ordinary levies since 12-23: section 23), the NPC lava strike, the flat mana regeneration, the item use time with no attack speed, melee knockback and armor penetration, the On Fire! on hot tiles and no suffocation, Levy's coin rule. Each is a one-line widening of the agent seam, and each changes the army's balance, so each is Eve's call. Two are her decisions already (the 0.75 window, the 4x lash) and stay.

### 23. The dodges for ordinary levies (levymove, Eve 12-23: "Dodge accessories should work for levies")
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

## Eve's answers (12-23)

Parity2 asked nine questions; Eve answered on 12-23: "Agents should use the exact same measurements as players. Levies can stay the exact same. I don't mind." (and earlier "we should have them act like normal people"; keep the aim error). So:

1. **Armory potions** (`AGENTARMORY`): on by default; the Armory's reforge run leaves agents' weapons alone too.
2. **Stations** (`AGENTSTATIONS`): on by default.
3. **Army buffs** (`AGENTARMYBUFFS`): on by default.
4. **Fear** (`AGENTFEAR`): on by default.
5. **The "Soldier damage" setting** (`AGENTDMGSETTING`): on by default.
6. **Autonomy**: `AGENTAUTONOMY`, on by default.
7. **Officers' services**: `AGENTOFFICERS`, on by default, covering every officer service that reached the body (the five asked about, and the Arms Dealer's aim and free ammo, the Demolitionist's grenades, the marks' extra damage). The paid services an agent uses instead are at vanilla's price (`AGENTSERVICES`).
8. **Aim**: kept. Agent bodies keep the combat AI's aim error.
9. **The 0.75 window and the x4 whip**: settled. Agent bodies keep the player's 40 ticks and x1; ordinary levies keep 0.75 and x4.

No question is open. The two new mismatches (rows 45 and 46) are proposals, not built.

## Lab checks

`AL_ONLY_PARITY2=1 tools/agents/agentlink_lab.sh -t 08` (also in the full lab, after the agentevents checks). Groups: `AL_MOVE_ARGS="--p2-only defaults,formation,fight,iframes,death,drown,lava,whip,dodge,mana,usespeed,hazards,meleehit,armory,armoryreforge,stations,levy,autonomy,officers,services,hitby"`. Parity3's lab commands are in `Common/Agents/Link/AgentParity3Lab.cs` (`lab_p3_*`: a real officer enrolled for the lab's stand-in commander and paid from a lab barracks, its avatar held at a tile; the passive services, the volley, the sappers, the venom and the mark read on the agent body and on a control levy with the switch off and on; the Autonomy pulse and the combat AI's pick; the Nurse's quote; a buff on the body; the Armory reforge run's list; the control levy's life and weapon). Lab commands: `Common/Agents/Link/AgentParity2Lab.cs` (`lab_p2_*`: switches, a body pin, a life-drop log, the body's numbers, deaths with a set purse and mode, breath, an Armory's potions, the commander's station buff, army buffs, fear, the damage setting, an NPC's numbers, the body's hits, the hit sequence and the melee strike run n times, mana with a fresh Player as the reference, use time). The section turns the lab's hp_low freeze off while it runs (it stopped the world under the fights) and puts it back.

Section results are in the gates below.

## Gates

### parity3

The tip's code is a4d3c875: parity3 with `worktree-levy-stardust` merged in at 692a5890 (realgoto); the commits after it change only the lab's checks and documents.

- **Integration glue (the climbhome merge).** The first full lab (on 142cb405, before the realgoto merge) failed two `bounds` checks: climbhome's `Climber.Kit` (ClimbOut.cs) asks `AgentWorld.BestTool` for every `go_to`'s progress, and `BestTool` read past the end of a stub agent's bag (IndexOutOfRange). The guard it lacked, and its sibling bag scans (`Ropes.Count`, `Platforms`, `WoodCount`) have: stop at the bag's end, none for no bag (cd90f99f). `AL_ONLY_SYS=1` then 65 / 0.
- **This section** (`AL_ONLY_PARITY2=1`, ports 9660 / 9661): 64 checks (parity2's 40 and parity3's 24). On 142cb405 the whole section ran 63 / 0 (the two Discount Card checks came after). Inside the second full lab every check passed but the Discount Card reforge check, whose coin reading was wrong (it read the call's JSON answer, which ends in a quote; and the Goblin Tinkerer's town price moved between the arms); with the reading fixed and the town price taken out of both arms, the `services` group ran 6 / 0 on the same build: the reforge 900 to 720 copper, the shop's ten prices x0.8.
  - While the officers' checks were built, three scene problems were found and fixed in the lab, not in the game: on this dedicated lab server the stand-in commander drops slot 0's active flag between hooks, so an officer is off duty in those ticks (the reads ask again until the officer is on duty); an officer far from its commander catches up to him (the stand-in commander is held near the scene, and the avatars are put back before each read); and hearts dropped by the earlier fights healed a hurt body that walked over them (the heal trials clear them).
- **Full agent lab** (`AL_TIMEOUT=6000 agentlink_lab.sh -b -t 08`, ports 9662 / 9663):
  - run 1 on 142cb405 (before the merge and the glue): 667 / 4. The two `bounds` checks (the glue above). `placefix shelter: a pit is dug, the body is in it under a block roof`: the body stood across the pit's edge column, under the grass of the ground rather than the dirt roof; it passed in run 2. `coop: a client is there, so the stand-in stops self-stepping`: the world was paused by `hp_low` for `s2`, a second agent the store section parks far away and leaves; it passed in run 2.
  - run 2 on a4d3c875 (merged, with the glue): **672 pass / 1 fail, 74 exception lines** (the lab's own fault tests, as on rc328's runs). The one failure is the Discount Card reforge check's coin reading above. All 27 overlap checks passed (their `AGENTFALLBACK` trial holds `AGENTAUTONOMY` off: an Autonomous agent body is the levy rule now), all 40 parity2 checks, and the `bounds`, `placefix shelter` and `coop` checks that failed in run 1.
- **Ordinary levies, CombatHarness travel** (the command in OVERLAP_AUDIT.md "Gates"; 15 levies, the 900-tile walk course; base 692a5890 against the tip a4d3c875, alternating):

  | build | run | arrived | ticks | routes found | route nodes | exception lines |
  |---|---|---|---|---|---|---|
  | base 692a5890 | 1 / 2 / 3 | 15/15 x3 | 5721 / 5702 / 5689 | 105 x3 | 82,324 / 83,226 / 81,054 | 0 x3 |
  | parity3 a4d3c875 | 1 / 2 / 3 | 15/15 x3 | 5689 / 5697 / 5707 | 105 x3 | 84,705 / 83,240 / 82,643 | 0 x3 |

  Inside the base's own spread. Every shared seam parity3 touched reads `AgentBodyOn` (or the record's agent flag) first, so an ordinary levy takes the same path as before; the travel course has no fight and no officer, so for the officers', the Armory's and the Autonomy seams that argument is the evidence (INFERRED), with the lab's control levy beside the agent body in every A/B as the OBSERVED half: its Nurse heal, Merchant potion, Goblin reroll, Arms Dealer aim and free ammo, Guide volley, venom, mark, sapper grenade, Armory reforge run, Autonomy and the five perks are the same in both arms.


### parity2

The code on parity2's tip was f431f721 (the commits after it change only documents).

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
