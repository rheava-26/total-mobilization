using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.Chat;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands for the single-player paths (agentlink_test.py, section "sp"). A dedicated server cannot be single player, so these run the same decision code "as if":
	/// lab_sp as_if turns <see cref="AgentSp.Active"/> and <see cref="AgentSp.AsIf"/> on with a fake human's slot as the commander (the server's own loop keeps stepping the world; nothing but these decisions changes),
	/// the other ops call the entry points the client's loop would call (the world-tick upkeep gate, the pause flag, the typed-line fallback, the input isolation of an agent frame).
	/// </summary>
	internal static class AgentSpLab
	{
		public static void Register()
		{
			AgentAdmin.Extra["lab_sp"] = Run;
		}

		private static object Run(JObject j)
		{
			string op = (string)j["op"] ?? "state";
			switch (op)
			{
				case "as_if":
				{
					bool on = (bool?)j["on"] ?? true;
					if (on) { AgentSp.AsIfHumanSlot = (int?)j["slot"] ?? 11; AgentSp.AsIf = true; AgentSp.Active = true; AgentSp.HookChat(); AgentSp.WaitMaxMs = (int?)j["wait_max_ms"] ?? 12000; }
					else { AgentSp.Active = false; AgentSp.AsIf = false; AgentSp.AsIfHumanSlot = -1; AgentSp.PlayerPaused = false; AgentSp.WaitMaxMs = 12000; }
					return State();
				}
				case "decide":
				{
					var o = new JObject();
					foreach (bool paused in new[] { false, true }) foreach (bool ran in new[] { false, true }) foreach (bool frozen in new[] { false, true })
						o[$"paused={paused} ran={ran} frozen={frozen}"] = AgentSp.Decide(paused, ran, frozen).ToString();
					o["frame: gamePaused"] = AgentSp.PausedFor(true, false, 0, false); o["frame: menu"] = AgentSp.PausedFor(false, true, 0, false);
					o["frame: no tick for 2 s"] = AgentSp.PausedFor(false, false, 2000, false); o["frame: no tick for 2 s but frozen by an agent"] = AgentSp.PausedFor(false, false, 2000, true); o["frame: running"] = AgentSp.PausedFor(false, false, 16, false);
					return o;
				}
				case "upkeep":
				{
					// the gate the client's PostUpdateEverything uses, run n times with simulated flags; every call that passes runs the agent upkeep once
					int n = (int?)j["n"] ?? 5; bool paused = (bool?)j["paused"] ?? false, ran = (bool?)j["world_ran"] ?? true;
					bool wasPaused = AgentWorldDriver.Paused; if ((bool?)j["frozen"] == true) AgentWorldDriver.Pause("lab sp frozen");
					long r0 = AgentSp.UpkeepRuns, p0 = AgentSp.SkippedPaused, f0 = AgentSp.SkippedFrozen, t0 = AgentSp.SkippedNoTick, nat0 = AgentWorldDriver.NaturalTicks; int ran1 = 0;
					try { for (int i = 0; i < n; i++) if (AgentSp.OnWorldUpdate(paused, ran)) ran1++; }
					finally { if ((bool?)j["frozen"] == true && !wasPaused) AgentWorldDriver.Resume("lab sp frozen done"); }
					return new JObject { ["calls"] = n, ["ran"] = ran1, ["upkeep_runs"] = AgentSp.UpkeepRuns - r0, ["skipped_paused"] = AgentSp.SkippedPaused - p0, ["skipped_frozen"] = AgentSp.SkippedFrozen - f0, ["skipped_no_tick"] = AgentSp.SkippedNoTick - t0, ["natural_ticks"] = AgentWorldDriver.NaturalTicks - nat0 };
				}
				case "player_pause":
					AgentSp.PlayerPaused = (bool?)j["on"] ?? true; return State();
				case "frame":
					AgentWorldDriver.SpFrame(); return State();
				case "attach":
				{
					AgentWorldDriver.AttachTick();
					var rec = j["agent"] != null ? AgentRegistry.ById((string)j["agent"])?.Record : null;
					var cm = AgentSp.Commander();
					return new JObject { ["commander_now"] = cm.Name, ["commander_slot"] = cm.Slot, ["agent_commander"] = rec?.CommanderName, ["agent_commander_index"] = rec?.CommanderIndex, ["roster_ids"] = new JArray(AgentClientTalk.Ids.OrderBy(x => x)), ["levy_id"] = rec?.Id, ["attached_to"] = AgentWorldDriver.AttachedTo };
				}
				case "typed":
				{
					// a line typed in the chat box as the single-player game submits it: ChatCommandProcessor.ProcessIncomingMessage(message, myPlayer)
					int slot = (int?)j["slot"] ?? AgentSp.HumanSlot(); long fb0 = AgentSp.HumanLinesFallback;
					Terraria.UI.Chat.ChatManager.Commands.ProcessIncomingMessage(new ChatMessage((string)j["text"]), slot);
					return new JObject { ["fallback_lines"] = AgentSp.HumanLinesFallback - fb0 };
				}
				case "fallback":
				{
					var o = new JObject();
					o["spy heard it"] = AgentSp.ShouldFallback(true, "hello", 5, 5); o["spy did not, plain line"] = AgentSp.ShouldFallback(false, "hello", 5, 5);
					o["a command"] = AgentSp.ShouldFallback(false, "/help", 5, 5); o["empty"] = AgentSp.ShouldFallback(false, "", 5, 5); o["another slot"] = AgentSp.ShouldFallback(false, "hello", 3, 5);
					return o;
				}
				case "isolate":
				{
					// the human's mouse buttons and cursor item while an agent frame is open (Active only)
					bool l = Main.mouseLeft, r = Main.mouseRight, lr = Main.mouseLeftRelease, rr = Main.mouseRightRelease; Item cur = Main.mouseItem;
					var mine = new Item(); mine.SetDefaults(Terraria.ID.ItemID.Torch); Main.mouseItem = mine; Main.mouseLeft = true; Main.mouseRight = true; Main.mouseLeftRelease = false; Main.mouseRightRelease = false;
					Player p0 = Main.player[0]; var s = AgentSp.BeginIsolate();
					var inside = new JObject { ["left"] = Main.mouseLeft, ["right"] = Main.mouseRight, ["left_release"] = Main.mouseLeftRelease, ["right_release"] = Main.mouseRightRelease };
					Main.mouseItem = new Item(); // a stray write by vanilla code into the cursor item
					Main.player[0] = new Player();   // and into the human's slot
					long f0 = AgentSp.SlotFaults;
					AgentSp.EndIsolate(s);
					var after = new JObject { ["left"] = Main.mouseLeft, ["right"] = Main.mouseRight, ["left_release"] = Main.mouseLeftRelease, ["right_release"] = Main.mouseRightRelease, ["cursor_restored"] = ReferenceEquals(Main.mouseItem, mine), ["slot0_restored"] = ReferenceEquals(Main.player[0], p0), ["slot_faults"] = AgentSp.SlotFaults - f0 };
					Main.mouseLeft = l; Main.mouseRight = r; Main.mouseLeftRelease = lr; Main.mouseRightRelease = rr; Main.mouseItem = cur;
					return new JObject { ["inside"] = inside, ["after"] = after, ["isolated_frames"] = AgentSp.IsolatedFrames };
				}
				default: return State();
			}
		}

		private static JObject State() => new JObject
		{
			["active"] = AgentSp.Active, ["as_if"] = AgentSp.AsIf, ["human_slot"] = AgentSp.HumanSlot(), ["player_paused"] = AgentSp.PlayerPaused, ["agent_paused"] = AgentWorldDriver.Paused, ["held"] = AgentWorldDriver.WorldHeld,
			["upkeep_runs"] = AgentSp.UpkeepRuns, ["skipped_paused"] = AgentSp.SkippedPaused, ["skipped_no_tick"] = AgentSp.SkippedNoTick, ["skipped_frozen"] = AgentSp.SkippedFrozen, ["frame_passes"] = AgentSp.FramePasses,
			["dedserv"] = Main.dedServ, ["netmode"] = Main.netMode, ["my_player"] = Main.myPlayer,
		};
	}
}
