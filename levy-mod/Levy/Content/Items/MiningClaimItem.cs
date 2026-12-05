using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common;
using Levy.Common.Work;

namespace Levy.Content.Items
{
	/// <summary>
	/// The Mining Claim order. Left-click two corners to mark a rectangle of the world; right-click a claim for its rules, or right-click a levy to put it to work on the nearest claim.
	/// The marking itself, the outline and the rules panel live in <see cref="ClaimUI"/>. Work Bench: wood and a copper or tin bar.
	/// </summary>
	public class MiningClaimItem : ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 32; Item.height = 32; Item.maxStack = 1; Item.useTime = 14; Item.useAnimation = 14; Item.useStyle = ItemUseStyleID.HoldUp;
			Item.UseSound = null; Item.value = Item.buyPrice(silver: 20); Item.rare = ItemRarityID.White; Item.noMelee = true; Item.autoReuse = false;
		}

		public override bool AltFunctionUse(Player player) => true;

		public override bool CanUseItem(Player player) => player.whoAmI == Main.myPlayer;

		public override bool? UseItem(Player player)
		{
			if (player.whoAmI != Main.myPlayer || Main.dedServ) return true;
			ClaimUI.Use(player, player.altFunctionUse == 2);
			return true;
		}

		public override void HoldItem(Player player) { if (player.whoAmI == Main.myPlayer) ClaimUI.Holding(); }

		public override void AddRecipes()
		{
			CreateRecipe()
				.AddRecipeGroup(RecipeGroupID.Wood, 4)
				.AddRecipeGroup("Levy:CopperOrTinBar", 1)
				.AddTile(TileID.WorkBenches)
				.Register();
		}
	}

	/// <summary>The recipe group for "a copper or tin bar".</summary>
	public class MiningClaimGroups : ModSystem
	{
		public override void AddRecipeGroups()
		{
			RecipeGroup.RegisterGroup("Levy:CopperOrTinBar", new RecipeGroup(() => Terraria.Localization.Language.GetTextValue("Mods.Levy.Work.CopperOrTin"), ItemID.CopperBar, ItemID.TinBar));
		}
	}
}
