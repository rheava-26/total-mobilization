using System;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Perception;
using Levy.Common.Compat.MagicStorageLink;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands of the store checks (agentlink_test.py --only-store): a lit strip to stand on, a small real Magic Storage network (when Magic Storage is loaded), its stock, and the shared map's pass and counts.
	/// Registered on world load, only with the lab on (LEVY_AGENTLINK_LAB=1) on a server.
	/// </summary>
	public sealed class AgentStoreLab : ModSystem
	{
		public override void OnWorldLoad()
		{
			if (!AgentLinkLab.On || !Main.dedServ) return;
			AgentAdmin.Extra["lab_store_scene"] = j =>
			{
				int x0 = (int)j["x"], fy = (int)j["floor_y"], w = (int?)j["w"] ?? 44;
				for (int x = x0 - 4; x <= x0 + w; x++)
				{
					for (int y = fy - 24; y < fy; y++) { Tile t = Main.tile[x, y]; t.ClearEverything(); }
					for (int y = fy; y < fy + 4; y++) { Tile t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = TileID.GrayBrick; }
				}
				for (int x = x0 - 2; x <= x0 + w - 2; x += 6) WorldGen.PlaceTile(x, fy - 1, TileID.Torches, true, true);
				for (int x = x0 - 6; x <= x0 + w + 2; x++) for (int y = fy - 26; y < fy + 6; y++) WorldGen.SquareTileFrame(x, y, false);
				if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, x0 + w / 2, fy - 10, w + 10, 32);
				return new JObject { ["x"] = x0, ["floor_y"] = fy, ["ms_loaded"] = AgentStorage.Loaded, ["world_w"] = Main.maxTilesX, ["world_h"] = Main.maxTilesY, ["surface"] = (int)Main.worldSurface, ["day"] = Main.dayTime };
			};
			AgentAdmin.Extra["lab_ms_build"] = j => AgentStorage.Loaded ? Build((int)j["x"], (int)j["floor_y"], (bool?)j["locked"] ?? false) : new JObject { ["ms_loaded"] = false };
			AgentAdmin.Extra["lab_ms_stock"] = j => AgentStorage.Loaded ? Stock((int)j["x"], (int)j["floor_y"], j["put"] as JArray, (int?)j["count_type"] ?? 0) : new JObject { ["ms_loaded"] = false };
			AgentAdmin.Extra["lab_ms_portable"] = j => AgentStorage.Loaded ? Portable(AgentRegistry.ById((string)j["agent"])?.Body as Body.AgentBody ?? throw new ArgumentException("no real body"), (int)j["x"], (int)j["floor_y"], (string)j["kind"] ?? "endgame") : new JObject { ["ms_loaded"] = false };
			AgentAdmin.Extra["lab_map_pass"] = j =>
			{
				int added = MapShare.Pass();
				var o = new JObject { ["added"] = added, ["team_pct"] = Math.Round(ExploredMap.Team.Percent, 3), ["human_cells"] = MapShare.Humans.CellsSeen, ["passes"] = MapShare.Passes, ["humans"] = AgentWorldDriver.HumanSlots().Count };
				if (j["x"] != null) { int x = (int)j["x"], y = (int)j["y"]; o["team_seen"] = ExploredMap.Team.Seen(x, y); o["human_seen"] = MapShare.Humans.Seen(x, y); var a = j["agent"] != null ? AgentRegistry.ById((string)j["agent"]) : null; if (a != null) o["agent_own_seen"] = a.Explored.Seen(x, y); }
				return o;
			};
		}

		[MethodImpl(MethodImplOptions.NoInlining)] private static JObject Build(int x, int fy, bool locked) => MsAgentStorage.LabBuild(x, fy, locked);
		[MethodImpl(MethodImplOptions.NoInlining)] private static JObject Portable(Body.AgentBody ab, int x, int fy, string kind) => MsAgentStorage.LabPortable(ab, x, fy, kind);
		[MethodImpl(MethodImplOptions.NoInlining)] private static JObject Stock(int x, int fy, JArray put, int type) => MsAgentStorage.LabStock(x, fy, put, type);
	}
}
