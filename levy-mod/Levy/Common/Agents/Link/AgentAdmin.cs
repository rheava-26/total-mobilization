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
				"add_agent" => () => AddAgent(j),
				"spawn_agent" => () => SpawnAgent(j),
				"agents" => () => new JArray(AgentRegistry.Snapshot().Select(a => new JObject { ["id"] = a.Id, ["name"] = a.Name, ["levy_id"] = a.LevyId, ["token"] = a.Token, ["body"] = a.Body != null, ["pos"] = a.Position.HasValue ? new JArray((int)(a.Position.Value.X / 16), (int)(a.Position.Value.Y / 16)) : null, ["script"] = a.Script?.Name })),
				"map_snapshot" => () => new JObject { ["path"] = AgentRunRecorder.MapSnapshot("request", (int?)j["scale"] ?? 2, (bool?)j["explored_only"] ?? false) },
				"perf" => () => Perf(),
				"log" => () => { ModContent.GetInstance<global::Levy.Levy>().Logger.Info((string)j["line"] ?? ""); return true; },
				"emit" => () => { var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent"); return AgentRegistry.Emit(a, (string)j["kind"] ?? "test", (string)j["text"] ?? "")?.ToJson(); },
				_ => Extra.TryGetValue(cmd, out var f) ? () => f(j) : null,
			};
			if (work == null) return AgentHttpServer.Err("unknown admin command '" + cmd + "'");
			var task = MainThread.Post(work);
			if (await Task.WhenAny(task, Task.Delay(30000)) != task) return AgentHttpServer.Err("the game did not answer in 30 s");
			try { var r = await task; return new JObject { ["ok"] = true, ["result"] = r is JToken t ? t : r == null ? JValue.CreateNull() : JToken.FromObject(r) }; }
			catch (Exception e) { return AgentHttpServer.Err(e.GetType().Name + ": " + e.Message); }
		}

		public static JObject State() => new JObject
		{
			["paused"] = AgentWorldDriver.Paused, ["reason"] = AgentWorldDriver.PauseReason, ["tick"] = Main.GameUpdateCount, ["natural_ticks"] = AgentWorldDriver.NaturalTicks, ["self_ticks"] = AgentWorldDriver.SelfTicks,
			["paused_passes"] = AgentWorldDriver.PausedPasses, ["loop_passes"] = AgentWorldDriver.LoopPasses, ["time"] = Main.time, ["day"] = Main.dayTime,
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
			if (rec != null && (bool?)j["make_body"] != false) MakeAgentBody(rec);
			var a = AgentRegistry.Add(id, (string)j["name"] ?? rec?.Name ?? id, levy, (string)j["token"]);
			AgentRunRecorder.WriteTokens();
			return new JObject { ["id"] = a.Id, ["token"] = a.Token, ["levy_id"] = a.LevyId, ["name"] = a.Name };
		}

		/// <summary>Creates a levy record under the stand-in commander and its body (at x,y in tiles or at spawn), and binds an agent to it.</summary>
		public static object SpawnAgent(JObject j)
		{
			string id = (string)j["id"] ?? throw new ArgumentException("id");
			string name = (string)j["name"] ?? ("Pvt. " + char.ToUpperInvariant(id[0]) + id.Substring(1));
			var at = new Vector2(((int?)j["x"] ?? Main.spawnTileX) * 16f + 8f, ((int?)j["y"] ?? Main.spawnTileY) * 16f);
			var rec = NewLevy(name, at, (int?)j["weapon"] ?? ItemID.CopperShortsword);
			if (rec == null) throw new InvalidOperationException("the levy body did not spawn");
			var a = AgentRegistry.Add(id, name, rec.Id, (string)j["token"]);
			AgentRunRecorder.WriteTokens();
			return new JObject { ["id"] = a.Id, ["token"] = a.Token, ["levy_id"] = rec.Id, ["name"] = name, ["body_index"] = rec.BodyIndex };
		}

		/// <summary>Marks a levy as an agent body through the body implementation (agentbody's AgentBodySystem.MakeAgent), found by name so this builds without it. False when there is none.</summary>
		public static bool MakeAgentBody(SoldierRecord rec)
		{
			try
			{
				var t = typeof(AgentAdmin).Assembly.GetType("Levy.Common.Agents.Body.AgentBodySystem");
				var m = t?.GetMethod("MakeAgent", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static, null, new[] { typeof(SoldierRecord) }, null);
				if (m == null) return false;
				m.Invoke(null, new object[] { rec }); return true;
			}
			catch (Exception e) { ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] MakeAgent failed: " + (e.InnerException?.Message ?? e.Message)); return false; }
		}

		public static SoldierRecord NewLevy(string name, Vector2 at, int weapon)
		{
			var rec = new SoldierRecord
			{
				Id = RosterSystem.Instance.NextId++, Kind = SoldierKind.Regular, Grade = Grade.Levy, Temperament = Temperament.Sellsword, Male = true, Name = name,
				CommanderName = AgentWorldDriver.CommanderName, CommanderIndex = 0, HomeBarracksId = -1, StoodDown = false,
			};
			rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana;
			var w = new Item(); w.SetDefaults(weapon); rec.Gear.TrySet(SoldierGear.SlotWeapon, w, rec.AccessorySlots, out _);
			rec.Order = SoldierOrder.Hold; rec.HoldPos = at; rec.LoadoutLocked = true;
			RosterSystem.Instance.Regulars.Add(rec);
			MakeAgentBody(rec);
			int body = RosterSystem.Instance.SpawnBody(rec, at);
			if (body < 0 || !rec.HasBody) return null;
			Main.npc[body].Bottom = at;
			return rec;
		}
	}
}
