using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common;
using Levy.Common.UI;
using Levy.Common.Util;

namespace Levy.Content.Items
{
	/// <summary>
	/// Craftable remote command set. Carrying one anywhere in the inventory makes every order from the orders radial go out
	/// map-wide (atBarracks: true) instead of being limited to soldiers within <c>OrderRadius</c>. Left-click opens the radial from anywhere; right-click calls up or stands down the militia
	/// of the nearest barracks in the world.
	/// </summary>
	public class CommandRadio : ModItem
	{
		public const int RecipeIron = 8, RecipeWood = 10, RecipeWire = 5;

		public override void SetDefaults()
		{
			Item.width = 48; Item.height = 72; Item.useTime = 20; Item.useAnimation = 20; Item.useStyle = ItemUseStyleID.HoldUp;
			Item.UseSound = SoundID.MenuTick; Item.value = Item.buyPrice(gold: 1); Item.rare = ItemRarityID.Green; Item.maxStack = 1; Item.noMelee = true;
			Item.autoReuse = false;
		}

		public override bool AltFunctionUse(Player player) => true;

		public override bool CanUseItem(Player player)
		{
			// a right-click that closes the open radial does not also call the militia
			if (ClickMap.For(player) == ItemClick.Muster && player.whoAmI == Main.myPlayer && Main.netMode != NetmodeID.Server && UISystem.Instance != null && UISystem.Instance.RadialOpen) return false;
			return true;
		}

		public override bool? UseItem(Player player)
		{
			ClickMap.LastClick = ClickMap.For(player);
			if (player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server) return true;
			// Left-click: local client only; the radial itself sends the (map-wide) order packets.
			if (ClickMap.LastClick == ItemClick.Menu) { UISystem.Instance?.ToggleRadial(); return true; }
			// Right-click: the militia of the nearest barracks anywhere.
			var te = UIActions.NearestBarracks(player.Center, float.MaxValue);
			if (te == null) Main.NewText(LevyUtil.T("UI2.NoBarracksAnywhere"), 200, 160, 120);
			else UIActions.ToggleMobilize(te);
			return true;
		}

		/// <summary>True when the player carries a Command Radio anywhere in the inventory (the held item is always in it).</summary>
		public static bool Has(Player player)
		{
			if (player == null) return false;
			int type = ModContent.ItemType<CommandRadio>();
			for (int i = 0; i < 58; i++) { var it = player.inventory[i]; if (it != null && !it.IsAir && it.type == type) return true; }
			return false;
		}

		public override void AddRecipes()
		{
			CreateRecipe()
				.AddRecipeGroup(RecipeGroupID.IronBar, RecipeIron)
				.AddRecipeGroup(RecipeGroupID.Wood, RecipeWood)
				.AddIngredient(ItemID.Wire, RecipeWire)
				.AddTile(TileID.WorkBenches)
				.Register();
		}
	}
}
