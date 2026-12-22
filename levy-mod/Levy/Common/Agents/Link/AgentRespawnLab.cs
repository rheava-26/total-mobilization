using System;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Body;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands for the respawn checks (agentlink_test.py, e2e_respawn):
	///   lab_spawn_scene   a flat stone block far east of the arena with the world spawn on its floor and a shaft under the spawn point: {depth (0 = no shaft), half (the shaft is 2 x half + 1 wide, default 1), x_off};
	///   lab_spawn_switch  flips the spread, safe-respawn and dig-warning switches, and combatleash's AGENTLEDGE, at run time (A/B): {spread, safe, digwarn, ledge} each 0 or 1.
	/// </summary>
	public static class AgentRespawnLab
	{
		private static void Solid(int x, int y, ushort type) { Tile t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = type; t.BlockType = BlockType.Solid; }
		private static void Air(int x, int y) { Tile t = Main.tile[x, y]; t.ClearEverything(); }

		public static void Register()
		{
			AgentAdmin.Extra["lab_spawn_switch"] = j =>
			{
				if (j["spread"] != null) AgentSafeRespawn.SpreadOn = (int)j["spread"] != 0;
				if (j["safe"] != null) AgentSafeRespawn.SafeOn = (int)j["safe"] != 0;
				if (j["digwarn"] != null) AgentSafeRespawn.DigWarnOn = (int)j["digwarn"] != 0;
				if (j["ledge"] != null) global::Levy.Content.NPCs.SoldierNPC.AgentLedgeOn = (int)j["ledge"] != 0;   // AGENTLEDGE (combatleash), for a control arm that turns off every guard against the old fall
				return new JObject { ["spread"] = AgentSafeRespawn.SpreadOn, ["safe"] = AgentSafeRespawn.SafeOn, ["digwarn"] = AgentSafeRespawn.DigWarnOn, ["ledge"] = global::Levy.Content.NPCs.SoldierNPC.AgentLedgeOn, ["relocated"] = AgentSafeRespawn.Relocated, ["kept_plain"] = AgentSafeRespawn.KeptPlain, ["spread_n"] = AgentSafeRespawn.Spread };
			};
			AgentAdmin.Extra["lab_spawn_scene"] = j =>
			{
				int Y0 = AgentLinkLab.ArenaY0, SX = AgentLinkLab.ArenaX0 + 470;
				int depth = (int?)j["depth"] ?? 0, half = (int?)j["half"] ?? 1, W = 70;
				for (int x = SX - W; x <= SX + W; x++)
				{
					for (int y = Y0 - 42; y < Y0; y++) Air(x, y);
					for (int y = Y0; y < Y0 + 4; y++) Solid(x, y, TileID.GrayBrick);
					for (int y = Y0 + 4; y <= Y0 + 70; y++) Solid(x, y, TileID.Stone);
				}
				for (int y = Y0 - 62; y <= Y0 + 72; y++) { Solid(SX - W - 1, y, TileID.GrayBrick); Solid(SX + W + 1, y, TileID.GrayBrick); }
				if (depth > 0) for (int x = SX - half; x <= SX + half; x++) for (int y = Y0; y < Y0 + depth; y++) Air(x, y);
				if ((int?)j["plug"] == 1) for (int x = SX - 1; x <= SX + 1; x++) Solid(x, Y0 - 1, TileID.Stone); // a plug laid over the hole, in the row the body stands in
				for (int x = SX - W - 2; x <= SX + W + 2; x++) for (int y = Y0 - 44; y <= Y0 + 74; y++) WorldGen.SquareTileFrame(x, y, false);
				Main.spawnTileX = SX; Main.spawnTileY = Y0;
				return new JObject { ["sx"] = SX, ["y0"] = Y0, ["depth"] = depth, ["half"] = half };
			};
		}
	}
}
