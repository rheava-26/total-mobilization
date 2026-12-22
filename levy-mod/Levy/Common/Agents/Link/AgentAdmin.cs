using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Perception;
using Levy.Common.Soldiers;
using Levy.Common.Systems;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The run operator's controls (admin token; never given to an agent): pause / resume / step the world, bind or spawn agent levies, map snapshots, perf.
	/// Lab checks register extra commands in <see cref="Extra"/>.
	/// </summary>
	public static class AgentAdmin
	{
		public static readonly Dictionary<string, Func<JObject, object>> Extra = new();

		public static async Task<JObject> Call(string cmd, JObject j)
		{
			Func<object> work = cmd switch
			{
				"pause" => () => { AgentWorldDriver.Pause((string)j["reason"] ?? "operator"); return State(); },
				"resume" => () => { AgentWorldDriver.Resume((string)j["reason"] ?? "operator"); return State(); },
				"step" => () => { AgentWorldDriver.StepTicks((int?)j["n"] ?? 1); return State(); },
				"state" => () => State(),
				"say" => () => HighCommandSay(j),
				"stop_agent" => () => StopAgent(j),
				"add_agent" => () => AddAgent(j),
				"spawn_agent" => () => SpawnAgent(j),
				"set_appearance" => () => SetAppearance(j),
				"set_voice" => () => AgentVoice.SetVoiceAdmin(j),
				"speech" => () => AgentVoice.Feed((long?)j["since"] ?? 0, (int?)j["limit"] ?? 200),
				"agents" => () => new JArray(AgentRegistry.Snapshot().Select(a => new JObject { ["id"] = a.Id, ["name"] = a.Name, ["levy_id"] = a.LevyId, ["token"] = a.Token, ["body"] = a.Body != null, ["pos"] = a.Position.HasValue ? new JArray((int)(a.Position.Value.X / 16), (int)(a.Position.Value.Y / 16)) : null, ["script"] = a.Script?.Name })),
				"map_snapshot" => () => new JObject { ["path"] = AgentRunRecorder.MapSnapshot("request", (int?)j["scale"] ?? 2, (bool?)j["explored_only"] ?? false) },
				"perf" => () => Perf(),
				"mission_state" => () => AgentMission.State(j),
				"mission_act" => () => AgentMission.Act(j),
				"names" => () => AgentViewRecorder.AllNames((bool?)j["vanilla_only"] ?? false),
				"give" => () => Give(j),
				"log" => () => { ModContent.GetInstance<global::Levy.Levy>().Logger.Info((string)j["line"] ?? ""); return true; },
				"emit" => () => { var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent"); return AgentRegistry.Emit(a, (string)j["kind"] ?? "test", (string)j["text"] ?? "")?.ToJson(); },
				_ => Extra.TryGetValue(cmd, out var f) ? () => f(j) : null,
			};
			if (work == null) return AgentHttpServer.Err("unknown admin command '" + cmd + "'");
			if (cmd == "mission_act" && !AgentMode.Experiment) return AgentHttpServer.Err(AgentMission.ExperimentOff);
			var task = MainThread.Post(work);
			if (await Task.WhenAny(task, Task.Delay(30000)) != task) return AgentHttpServer.Err("the game did not answer in 30 s");
			try { var r = await task; return new JObject { ["ok"] = true, ["result"] = r is JToken t ? t : r == null ? JValue.CreateNull() : JToken.FromObject(r) }; }
			catch (Exception e) { return AgentHttpServer.Err(e.GetType().Name + ": " + e.Message); }
		}

		/// <summary>POST /admin/say {text}: a chat line from "High Command" (its own colour) to everyone; every agent gets a chat event from "High Command".</summary>
		internal static object HighCommandSay(JObject j)
		{
			string t = ((string)j["text"] ?? "").Replace('\n', ' ').Trim(); if (t.Length == 0) throw new ArgumentException("say: empty text");
			// a long line is several chat lines, cut at word boundaries (the chat box cuts a line at about 300 characters)
			var parts = AgentChat.SplitLines(t);
			foreach (var part in parts)
			{
				AgentWorldDriver.SayingHighCommand = true; AgentWorldDriver.SayingPlain = part;
				try { AgentSp.Broadcast(Terraria.Localization.NetworkText.FromLiteral(AgentChat.HighCommandLine(part)), Color.White); }
				finally { AgentWorldDriver.SayingHighCommand = false; AgentWorldDriver.SayingPlain = null; }
			}
			return new JObject { ["said"] = t, ["lines"] = parts.Count, ["agents"] = AgentRegistry.Snapshot().Count };
		}

		/// <summary>POST /admin/stop_agent {id}: marks the agent stopped (every further tool call is refused, the supervisor and the MCP bridge see it and exit) and ends what its body was doing. {id, undo:true} lets it play again.</summary>
		private static object StopAgent(JObject j)
		{
			var a = AgentRegistry.ById((string)j["id"] ?? (string)j["agent"]) ?? throw new ArgumentException("no agent " + ((string)j["id"] ?? (string)j["agent"]));
			if ((bool?)j["undo"] == true) { a.Stopped = false; return new JObject { ["id"] = a.Id, ["stopped"] = false }; }
			a.Stopped = true;
			try { if (a.Script != null) Scripts.ScriptEngine.Cancel(a, "the operator stopped this agent"); else if (a.Body != null && a.Body.IsBusy) a.Body.Cancel(); } catch (Exception) { }
			a.Timers.Clear();
			AgentWorldDriver.AgentAnswered(a);
			return new JObject { ["id"] = a.Id, ["stopped"] = true };
		}

		public static JObject State() => new JObject
		{
			["paused"] = AgentWorldDriver.Paused, ["reason"] = AgentWorldDriver.PauseReason, ["tick"] = Main.GameUpdateCount, ["natural_ticks"] = AgentWorldDriver.NaturalTicks, ["self_ticks"] = AgentWorldDriver.SelfTicks,
			["declined_hops"] = Body.AgentBodySystem.DeclinedHops, ["humans"] = new JArray(AgentWorldDriver.HumanNames()), ["attached_to"] = AgentWorldDriver.AttachedTo, ["paused_passes"] = AgentWorldDriver.PausedPasses, ["loop_passes"] = AgentWorldDriver.LoopPasses, ["time"] = Main.time, ["day"] = Main.dayTime,
		};

		public static JObject Perf() => new JObject
		{
			["agents"] = AgentRegistry.Snapshot().Count, ["scan_ms_mean"] = Math.Round(AgentWorldDriver.ScanMsMean, 3), ["scan_ms_max"] = Math.Round(AgentWorldDriver.ScanMsMax, 3), ["scans"] = AgentWorldDriver.ScanCount,
			["scan_every_ticks"] = AgentMode.ScanEvery, ["scan_ms_per_tick"] = Math.Round(AgentWorldDriver.ScanMsPerTick, 4), ["last_upkeep_ms"] = Math.Round(AgentWorldDriver.LastUpkeepMs, 3),
			["clusters"] = WorldScan.LastClusters, ["http_requests"] = AgentHttpServer.Requests, ["http_errors"] = AgentHttpServer.Errors,
		};

		private static object AddAgent(JObject j)
		{
			string id = (string)j["id"] ?? throw new ArgumentException("id"); int levy = (int?)j["levy_id"] ?? throw new ArgumentException("levy_id");
			var rec = RosterSystem.Instance.Regulars.FirstOrDefault(r => r.Id == levy);
			if (rec != null && (bool?)j["make_body"] != false) MakeAgentBody(rec, (bool?)j["start_kit"]);
			// an agent levy of the record's default look (made before looks were rolled) gets its own; an ordinary levy keeps the look it enlisted with; the operator's appearance object always wins
			if (rec != null && rec.AgentMode)
			{
				bool looked = false;
				if (j["appearance"] != null) { Body.AgentAppearance.Apply(rec, j["appearance"]); looked = true; }
				else if (Body.AgentAppearance.IsUnrolled(rec)) { Body.AgentAppearance.Roll(rec); looked = true; }
				if (looked) Body.AgentAppearance.Refresh(rec);
			}
			// a saved levy whose body is not in the world (the server was restarted) comes in the way a player rejoining appears: at its bed, else at the world spawn. It is not dead, so no "death" event and no pause.
			bool rejoined = false; string where = null;
			if (rec != null && !rec.Dead && !rec.HasBody && (bool?)j["make_body"] != false) rejoined = RejoinBody(rec, out where);
			var a = AgentRegistry.Add(id, (string)j["name"] ?? rec?.Name ?? id, levy, (string)j["token"]);
			AgentRunRecorder.WriteTokens();
			if (rejoined) { string pn = Body.AgentSafeRespawn.TakeNote(rec.Id, out var pinfo); AgentRegistry.Emit(a, "rejoined", a.Name + " rejoined the world " + where + "." + (pn != null ? " " + pn : ""), pinfo); }
			return new JObject { ["id"] = a.Id, ["token"] = a.Token, ["levy_id"] = a.LevyId, ["name"] = a.Name, ["rejoined"] = rejoined, ["appearance"] = rec != null ? Body.AgentAppearance.Describe(rec) : null };
		}

		/// <summary>
		/// Operator: changes an agent's look any time, as a character creator would: <c>{ "agent": "a1", "appearance": {gender | male, skin_variant, skin_color, hair, hair_color, eye_color, shirt_color, undershirt_color, pants_color, shoe_color} }</c>,
		/// or the fields flat in the call, or <c>"preset": true</c> (the table in AgentAppearance.Presets by agent id) / <c>"preset": "a3"</c>, or <c>"appearance": "random"</c>. What is left out stays as it is. Saved on the record, sent to clients; the hurt sound follows gender.
		/// An ordinary levy's look is never changed here.
		/// </summary>
		private static object SetAppearance(JObject j)
		{
			Soldiers.SoldierRecord rec;
			string agentId = (string)j["agent"];
			if (agentId != null) rec = (AgentRegistry.ById(agentId) ?? throw new ArgumentException("no agent " + agentId)).Record;
			else { int levy = (int?)j["levy_id"] ?? throw new ArgumentException("agent (an agent id) or levy_id"); rec = RosterSystem.Instance.Regulars.FirstOrDefault(r => r.Id == levy); }
			if (rec == null) throw new ArgumentException("no such levy");
			if (!rec.AgentMode) throw new ArgumentException("this levy is not an agent body: an ordinary levy keeps the look it enlisted with");
			JToken spec = j["appearance"];
			if (spec == null && j["preset"] != null) spec = j["preset"].Type == JTokenType.Boolean ? (((bool)j["preset"]) ? (JToken)(agentId ?? throw new ArgumentException("preset: true needs agent")) : null) : j["preset"];
			if (spec == null) { var flat = new JObject(); foreach (var kv in j) if (kv.Key != "agent" && kv.Key != "levy_id") flat[kv.Key] = kv.Value; spec = flat; }
			Body.AgentAppearance.Apply(rec, spec);
			Body.AgentAppearance.Refresh(rec);
			return new JObject { ["levy_id"] = rec.Id, ["name"] = rec.Name, ["appearance"] = Body.AgentAppearance.Describe(rec) };
		}

		/// <summary>Brings a saved agent levy that has no body into the world: at its bed when the bed is still valid, else at the world spawn. Full health if the record was saved at zero.</summary>
		private static bool RejoinBody(SoldierRecord rec, out string where)
		{
			where = null;
			try
			{
				if (rec.CurrentHp <= 0) rec.CurrentHp = rec.MaxHp;
				int x = Main.spawnTileX, y = Main.spawnTileY; where = "at the world spawn";
				if (rec.Agent != null && rec.Agent.SpawnX >= 0 && WorldGen.InWorld(rec.Agent.SpawnX, rec.Agent.SpawnY, 2) && Player.CheckSpawn(rec.Agent.SpawnX, rec.Agent.SpawnY)) { x = rec.Agent.SpawnX; y = rec.Agent.SpawnY; where = "at its bed"; }
				int b = RosterSystem.Instance.SpawnBody(rec, Body.AgentSafeRespawn.Adjust(rec, new Vector2(x * 16 + 8, y * 16), where == "at its bed" ? "bed" : "spawn"));
				return b >= 0 && rec.HasBody;
			}
			catch (Exception e) { ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] rejoin failed: " + e.Message); return false; }
		}

		/// <summary>Creates a levy record under the stand-in commander and its body (at x,y in tiles or at spawn), and binds an agent to it.</summary>
		public static object SpawnAgent(JObject j)
		{
			string id = (string)j["id"] ?? throw new ArgumentException("id");
			string name = (string)j["name"] ?? ("Pvt. " + char.ToUpperInvariant(id[0]) + id.Substring(1));
			var at = new Vector2(((int?)j["x"] ?? Main.spawnTileX) * 16f + 8f, ((int?)j["y"] ?? Main.spawnTileY) * 16f);
			var rec = NewLevy(name, at, (int?)j["weapon"] ?? ItemID.CopperShortsword, (bool?)j["start_kit"], j["appearance"], j["x"] == null && j["y"] == null);
			if (rec == null) throw new InvalidOperationException("the levy body did not spawn");
			var a = AgentRegistry.Add(id, name, rec.Id, (string)j["token"]);
			AgentRunRecorder.WriteTokens();
			return new JObject { ["id"] = a.Id, ["token"] = a.Token, ["levy_id"] = rec.Id, ["name"] = name, ["body_index"] = rec.BodyIndex, ["appearance"] = Body.AgentAppearance.Describe(rec) };
		}

		/// <summary>Marks a levy as an agent body (the body implementation's <see cref="Body.AgentBodySystem.MakeAgent"/>) and, for a new agent, gives it what a new player character starts with (<see cref="Body.AgentStartKit"/>; off with start_kit false or <see cref="AgentMode.StartKit"/>). False when there was no record.</summary>
		public static bool MakeAgentBody(SoldierRecord rec, bool? startKit = null)
		{
			if (rec == null) return false;
			try
			{
				bool fresh = !rec.AgentMode;
				Body.AgentBodySystem.MakeAgent(rec);
				if (fresh && rec.Agent != null && (startKit ?? AgentMode.StartKit) && rec.Agent.Inventory.All(i => i.IsAir)) Body.AgentStartKit.Grant(rec);
				return true;
			}
			catch (Exception e) { ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] MakeAgent failed: " + e.Message); return false; }
		}

		/// <summary>Operator: puts items in an agent's bag (a run's starting kit, a lab's materials). item = id or name.</summary>
		private static object Give(JObject j)
		{
			var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent " + j["agent"]);
			var bag = a.Body?.Bag ?? throw new ArgumentException("this agent has no body bag");
			int type = Scripts.BuildScript.ItemOf(j["item"]), n = (int?)j["count"] ?? 1;
			var proto = new Item(); proto.SetDefaults(type);
			int left = n;
			for (int i = 0; i < 50 && left > 0; i++) if (!bag[i].IsAir && bag[i].type == type && bag[i].stack < bag[i].maxStack) { int d = Math.Min(left, bag[i].maxStack - bag[i].stack); bag[i].stack += d; left -= d; }
			for (int i = 0; i < 50 && left > 0; i++) if (bag[i].IsAir) { bag[i].SetDefaults(type); int d = Math.Min(left, bag[i].maxStack); bag[i].stack = d; left -= d; }
			return new JObject { ["gave"] = n - left, ["item"] = proto.Name };
		}

		/// <summary>Lab (co-op scene): n levy records under the stand-in commander, ordinary (no agent flag; add_agent marks one) with a body, or without one (a saved levy whose body is not in the world).</summary>
		public static object LabCoopLevy(JObject j)
		{
			bool body = (bool?)j["body"] ?? true; int n = (int?)j["n"] ?? 1; var ids = new JArray(); var bodiesAt = new JArray();
			for (int k = 0; k < n; k++)
			{
				var rec = new SoldierRecord
				{
					Id = RosterSystem.Instance.NextId++, Kind = SoldierKind.Regular, Grade = Grade.Levy, Temperament = Temperament.Sellsword, Male = true, Name = ((string)j["name"] ?? "Coop Levy") + (n > 1 ? " " + (k + 1) : ""),
					CommanderName = AgentSp.Commander().Name, CommanderIndex = AgentSp.Commander().Slot, HomeBarracksId = -1, StoodDown = false,
				};
				rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana;
				var w = new Item(); w.SetDefaults(ItemID.CopperShortsword); rec.Gear.TrySet(SoldierGear.SlotWeapon, w, rec.AccessorySlots, out _);
				rec.Order = SoldierOrder.Hold; rec.HoldPos = new Vector2(Main.spawnTileX * 16f + 8f + 48f * k, Main.spawnTileY * 16f); rec.LoadoutLocked = true;
				RosterSystem.Instance.Regulars.Add(rec);
				ids.Add(rec.Id);
				if (body) bodiesAt.Add(RosterSystem.Instance.SpawnBody(rec, rec.HoldPos));
			}
			return new JObject { ["levy_ids"] = ids, ["body_index"] = bodiesAt };
		}

		public static SoldierRecord NewLevy(string name, Vector2 at, int weapon, bool? startKit = null, JToken appearance = null, bool atSpawn = false)
		{
			var rec = new SoldierRecord
			{
				Id = RosterSystem.Instance.NextId++, Kind = SoldierKind.Regular, Grade = Grade.Levy, Temperament = Temperament.Sellsword, Male = true, Name = name,
				CommanderName = AgentSp.Commander().Name, CommanderIndex = AgentSp.Commander().Slot, HomeBarracksId = -1, StoodDown = false,
			};
			rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana;
			Body.AgentAppearance.Roll(rec); Body.AgentAppearance.Apply(rec, appearance); // its own look, stable by levy id; an invalid operator appearance throws before the record is added
			var w = new Item(); w.SetDefaults(weapon); rec.Gear.TrySet(SoldierGear.SlotWeapon, w, rec.AccessorySlots, out _);
			rec.Order = SoldierOrder.Hold; rec.HoldPos = at; rec.LoadoutLocked = true;
			RosterSystem.Instance.Regulars.Add(rec);
			MakeAgentBody(rec, startKit);
			if (atSpawn) { at = Body.AgentSafeRespawn.Adjust(rec, at); rec.HoldPos = at; } // an agent made at the world spawn appears on a spread spot beside it, as a respawn does
			int body = RosterSystem.Instance.SpawnBody(rec, at);
			if (body < 0 || !rec.HasBody) return null;
			Main.npc[body].Bottom = at;
			return rec;
		}
	}
}
