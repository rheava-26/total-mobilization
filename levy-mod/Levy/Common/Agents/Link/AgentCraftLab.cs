using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;

namespace Levy.Common.Agents.Link
{
	/// <summary>Lab counters for the agentcraft features (torches, rope, vein mining). Only with LEVY_AGENTMODE=1 and LEVY_AGENTLINK_LAB=1.</summary>
	public sealed class AgentCraftLab : ModSystem
	{
		public override void OnWorldLoad()
		{
			if (!(AgentLinkLab.On && Main.dedServ)) return;
			AgentAdmin.Extra["lab_craft_stats"] = j => new JObject { ["torches_placed"] = Torches.Placed, ["torch_smart_picks"] = Torches.SmartPicks, ["torch_own_picks"] = Torches.OwnPicks, ["torch_no_spot"] = Torches.NoSpot, ["torch_last_reject"] = Torches.LastReject, ["rope_placed"] = Ropes.Placed, ["rope_climbed_tiles"] = Ropes.Climbed, ["veins"] = MineVeinAction.VeinsMined, ["vein_blocks"] = MineVeinAction.BlocksMined, ["drop_walks"] = MineVeinAction.DropWalks, ["drop_digs"] = MineVeinAction.DropDigs, ["last_pickup"] = MineVeinAction.LastPickup };
			AgentAdmin.Extra["lab_torch_probe"] = j =>
			{
				int x = (int)j["x"], y = (int)j["y"]; var it = new Item(); it.SetDefaults(Terraria.ID.ItemID.Torch);
				var d = Terraria.ObjectData.TileObjectData.GetTileData(it.createTile, it.placeStyle);
				bool c1 = false, c2 = false, c3 = false; string err = "";
				try { c1 = Terraria.TileObject.CanPlace(x, y, it.createTile, it.placeStyle, 1, out _, onlyCheck: true); c2 = Terraria.TileObject.CanPlace(x, y, it.createTile, it.placeStyle, -1, out _, onlyCheck: true); c3 = Terraria.TileObject.CanPlace(x, y, it.createTile, it.placeStyle, 0, out _, onlyCheck: true); } catch (System.Exception e) { err = e.Message; }
				Tile t = Main.tile[x, y]; Tile b = Main.tile[x, y + 1];
				return new JObject { ["can_dir1"] = c1, ["can_dir-1"] = c2, ["can_dir0"] = c3, ["err"] = err, ["has_tile"] = t.HasTile, ["liquid"] = (int)t.LiquidAmount, ["below_solid"] = b.HasTile && Main.tileSolid[b.TileType], ["data"] = d == null ? "null" : $"{d.Width}x{d.Height} bottom {d.AnchorBottom.type} left {d.AnchorLeft.type} right {d.AnchorRight.type} wall {d.AnchorWall} alts {d.AlternatesCount}", ["create_tile"] = it.createTile, ["style"] = it.placeStyle };
			};
		}
	}
}
