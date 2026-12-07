# Single-player agent mode: test plan for the designer's PC

Nothing here has run in a real single-player world: the build machine has no graphical client and no vanilla Terraria Content. What was run is marked OBSERVED (the dedicated-server lab, the same decision code run "as if"); everything about the client's own loop is INFERRED until this plan is done. Stop at the first error and keep `tModLoader-Logs/client.log` and the run folder.

## Setup
1. Levy built from branch `agentsp`, enabled with the usual mods.
2. `<tModLoader save dir>/Levy/AgentMode.json`: `{"enabled": true, "port": 9330, "record": "1"}` (no `pauseOn`: no freeze-frames). Close any dedicated server on that port.
3. Start a single-player world (a copy of AdaCmp is fine). Look for the chat line "[Levy] Agent mode is on: the link listens on 127.0.0.1:9330. Tokens: ...". `client.log` has `[AgentLink] agent mode ON (single player)`.
4. `POST /admin/add_agent` for an existing levy (or `spawn_agent`), then `run_agent.sh <run folder>/tokens.json a1`.

## What to do and what to look for
| # | Do | Look for | Why it might fail |
|---|---|---|---|
| 1 | Walk beside the agent for two minutes | The levy moves smoothly, no snapping or rubber-banding (there is no network sync now). The agent's `status` ticks keep rising. | PostUpdateEverything may not fire the way assumed: check `/admin/state` `natural_ticks` rising and `/health` `ticks`. If `natural_ticks` stays 0 the upkeep never ran. |
| 2 | Press Esc (autopause) for 20 s, then close it | `status` (agent side) says "WORLD PAUSED: the game is paused by the player"; `/health` `paused` true; the agent's levy and the clock do not move; on unpause everything resumes with no burst of catch-up. | `Main.gamePaused` may not be set by the Esc menu on this build: the frame pass also treats 0.6 s without a tick as paused. |
| 3 | While paused, have the agent call an acting tool | It waits up to 12 s and then answers "the game is paused by the player". Unpause within 12 s: the call goes through. | |
| 4 | Alt-tab away for 20 s | Same as 2 if the game autopauses; if it does not pause, the agents keep acting (that is fine). | |
| 5 | Type a line in chat: `@a1 hello` and a line with no name | One `chat` event for the named agent only; the unnamed line wakes every agent. Your line is in your own chat as usual. | If the agent hears nothing, `/admin/state`-side counter: look in `client.log` for `chat/attach threw`. The fallback path (`HumanLinesFallback`) exists for a game version whose single-player chat does not end in BroadcastChatMessageAs. |
| 6 | Agent calls `say` | The line shows once in your chat (name in colour, words white) and the words over the levy. Twice means the display counter missed: tell the builder. | `ChatHelper.DisplayMessage` counting (see INFERRED list). |
| 7 | Use the quick-chat keys (Controls) | The line is your own chat line and wakes the agents. | |
| 8 | Check who the commander is: `status` (People line), Levy's follow/banner on the agent levy | The agent levy follows you / obeys your banner; `lab_agent_info`-style `commander` is your name. Right-click an agent levy: the chat opens with `@name `. | |
| 9 | Click, use an item, hold right mouse and open your inventory while the agent mines, crafts, digs with a torch, fishes, opens a chest | Your cursor item, hotbar, held item, selected slot and crafting list never change; no sounds or dust from the agent's item use except the pickup pop-ups; your own mining and placing keep working. Crafting by the agent may reset your crafting scroll position (INFERRED, harmless). | The input isolation covers the mouse buttons and cursor item. Smart Cursor and `Main.LocalPlayer` are the body's dummy inside the frame. |
| 10 | Let a night and a few enemies pass with an agent near you | Natural spawns near the agent (ParityLend) work; nothing teleports or appears in your player slot; your own spawns are not doubled (levy within 2000 px of you shares your spawn area). | Lent dummies stand in slots 253 and down for one vanilla call; slot 0 is yours. |
| 11 | Set `"pauseOn": "death,hp_low"` and restart; get the agent hurt | The world freezes (you too) on the event; "Resume agent freeze-frame" key (Controls, default Pause) ends it; otherwise it ends when the agent answers or after 30 s. | The freeze skips the world update, not `Main.gamePaused`. |
| 12 | Quit to the menu and enter another single-player world | `/health` answers "no world loaded" between, and agent mode starts again in the second world with a new run folder. | The listener is kept for the life of the process. |
| 13 | Unset agent mode (delete the file), start a world | Ordinary Levy: no link, no chat line, levies as before. | |

## OBSERVED (server lab, branch agentsp) vs INFERRED
OBSERVED: the section `sp` of `agentlink_test.py` (`AL_ONLY_SP=1 bash tools/agents/agentlink_lab.sh -t 08`): the world-tick gate runs upkeep only for an unpaused tick that really ran, never while the game is paused or an agent froze the world; the frame pass pause rule; status, `/health` and `wait_for_event` report the player's pause; an acting call waits for the unpause and then goes through, or is refused after the wait; the human's slot is the commander and the roster reaches the process's own client; a typed line (`ChatCommandProcessor.ProcessIncomingMessage` as single player submits it) reaches the agent once; an agent's say is in chat once; the input isolation restores the mouse buttons, cursor item and the human's slot. The server paths (self-step, stand-in, NetThreadGuard, ParityLend gate) are unchanged: the full lab is green.
INFERRED (needs this plan): that `ModSystem.PostUpdateEverything` and `PostUpdateInput` fire as the tModLoader docs say on a client (the first only for a world update; the upkeep is also gated on the DoUpdateInWorld detour having run); that `Main.gamePaused` is set by autopause; that single-player chat ends in `BroadcastChatMessageAs` and whether it also displays the line (both cases are handled); that `HttpListener` can bind on Windows without admin rights for `127.0.0.1` (it can for a loopback prefix); smoothness of the levy; the player's own crafting list after an agent craft; no stray sounds.

## The review: every Main.dedServ / netMode / myPlayer / LocalPlayer use under Common/Agents and the lend/owner code
| Where | What | Single-player decision |
|---|---|---|
| AgentWorldDriver.OnWorldLoad | `!Main.dedServ` gate | allowed in a single-player world (`AgentSp.WorldIsSp`); `AgentSp.Active` set; options adjusted (`AgentMode.ApplySinglePlayer`) |
| AgentWorldDriver.LoopPass (OnTick hook) | `Main.dedServ` | single player takes `SpFrame` (drain the queue, chat flush, attach, freeze timeout); no self-step, no stand-in |
| AgentWorldDriver stand-in (`KeepCommander`, Pre/PostUpdateNPCs and Projectiles `Main.myPlayer = 0`, `SelfStep` `Main.netMode = Server`) | server-only | never runs: `_stepping` stays false, so `StandInHere` is false |
| AgentWorldDriver.HoldInWorld | freeze-frame | reused for single player: skips `DoUpdateInWorld` (not `Main.gamePaused`: vanilla rewrites that flag each frame and it would also stop UI and music) and records that a world update ran |
| AgentWorldDriver.IsHumanSlot / AttachTick / SendAgentRoster | `Netplay.Clients` | single player: the local player's slot is the human; the roster is set straight into `AgentClientTalk.Ids` |
| AgentWorldDriver chat spy | `BroadcastChatMessage(As)` | unchanged; plus `ChatCommandProcessor.ProcessIncomingMessage` fallback when the spy did not hear a typed line; `ChatHelper.DisplayMessage` counted so an agent line shows once |
| AgentHttpServer, AgentRunRecorder | none | start at world load, answer "no world loaded" after unload (listener kept for the process: closing one with a pending accept throws) |
| AgentQuickChat.Load / ProcessTriggers | `Main.dedServ`, `whoAmI == myPlayer` | client-only code, right for the human; `Send` in single player with agents sends the line as the human's chat line |
| AgentQuickChat.Send | `netMode == MultiplayerClient` | single player: `ProcessIncomingMessage` with the human's slot when agent mode is active, else the old local line |
| AgentClientTalk.Handle / PostUpdate | `netMode == MultiplayerClient`, `whoAmI == myPlayer` | roster set directly in single player; right-click on an agent levy opens chat for the human (the human's own UI, by the human's own click) |
| AgentEmote | `netMode == MultiplayerClient` throws | not relevant (agent bodies exist where the world runs); the bubble is local in single player |
| AgentPeople.OnNewBubble | `Main.dedServ` | also single player (the human's emote reaches agents); the map-ping listener stays server-only (a ping is not heard in single player) |
| ParityLend.Begin/End, NetThreadGuard | `NetThreadGuard.Needed` = `netMode == Server` | false in single player: no gate; dummies use slots 253 and down, slot 0 is never touched; lends restore `Main.player`, whoAmI, inventories, banks (`End` in a finally, `EndAll` on unload) |
| ParityTeleport.Hook | `Main.dedServ && whoAmI == myPlayer` (inside an owner frame `dedServ` is forced true) | single player uses blank slot 255 as the temporary "not me" local player instead of slot 0 (the human) |
| SoldierOwner.Enter / Unwind | `myPlayer`, `dedServ`, `soundVolume`, mouse and screen position | shared with ordinary levies (unchanged); every frame restores them; an agent frame additionally isolates the human's mouse buttons and cursor item (`AgentSp.BeginIsolate`) and checks slot 0 is the same Player after |
| AgentFrame.Run | owner frame, Smart Cursor statics (`AgentDig.SmartCursor` saves and restores `SmartCursorWanted_*`, `Showing`, X, Y), `Player.tileTargetX/Y` saved and restored | `Main.mouseItem`, `controlUseItem` of the human are not touched (the dummy is `LocalPlayer` inside the frame; selection clamps to slots 0 to 57) |
| AgentActions2 / AgentRecipes `Recipe.FindRecipes()` when `!Main.dedServ` | refreshes the crafting list after the body's craft | kept: it restores the human's list after the dummy's pass (INFERRED: the crafting scroll may reset) |
| AgentBodySystem.Popups, ChestMoveAction, AgentActions, AgentTorch, AgentDig, AgentDrop, AgentTown, AgentActions3 | `netMode == Server` sends | single player: no sends (no clients); tiles and items update locally |
| AgentBodySystem PostUpdateNPCs / blast / expert | `netMode == MultiplayerClient` return | single player runs (it is the host) |
| AgentFishing, AgentParity, ParityBiomes, ParityLoot | `netMode != MultiplayerClient` | single player runs |
| WorldScan players, StatusBuilder/AgentPeople | skips `AgentCommander` | in single player the human is seen as a player (position, biome from the real zone flags) |
| LightModel | estimate | kept: the game's `Lighting` covers only the screen around the human, so an agent far from her would see nothing; the estimate is the same everywhere |
| BodyCalamity `CommanderIndex` | `Main.player[cmd]` | the human's slot; harmless buff on the human |
