using Terraria;

namespace Levy.Content.Items
{
	/// <summary>What a click on the War Horn or the Command Radio does: left opens the levy menu (the orders radial), right calls up or stands down the militia.</summary>
	public enum ItemClick { Menu, Muster }

	public static class ClickMap
	{
		/// <summary>The action of the click that is using the item now (altFunctionUse 2 is the right button).</summary>
		public static ItemClick For(Player player) => player.altFunctionUse == 2 ? ItemClick.Muster : ItemClick.Menu;

		/// <summary>The last click either item handled, for the world checks.</summary>
		public static ItemClick LastClick;
	}
}
