using Microsoft.Xna.Framework;
using Terraria;

namespace Levy.Common.Agents
{
	/// <summary>The body an LLM agent drives: one agent-mode levy that plays like a player (mine, build, loot, craft, shop, use items)
	/// while Levy's combat brain keeps fighting for it. Every action is asynchronous: it starts now and runs over ticks;
	/// <see cref="IsBusy"/> stays true until it finishes, and the finished result is in <see cref="LastResult"/>.
	/// A returned result with Ok=false means the action was refused up front; Ok=true means it was accepted (or finished at once).</summary>
	public interface IAgentBody
	{
		int LevyId { get; }
		Vector2 Position { get; }
		AgentActionResult GoTo(Point tile);
		AgentActionResult Mine(Point tile, bool wall = false);
		AgentActionResult Place(Point tile, int itemType);
		AgentActionResult OpenChest(int chestIndex);
		AgentActionResult TakeFromChest(int chestIndex, int slot, int count);
		AgentActionResult PutInChest(int chestIndex, int bagSlot);
		AgentActionResult UseItem(int bagSlot, Vector2? target = null, int? targetAgentLevyId = null);
		AgentActionResult Craft(int recipeIndex, int times);
		AgentActionResult Buy(int npcIndex, int shopSlot, int count);
		AgentActionResult Sell(int npcIndex, int bagSlot);
		AgentActionResult Equip(int bagSlot, int equipSlot);
		Item[] Bag { get; }
		bool IsBusy { get; }
		void Cancel();

		// ---- additions (beyond the agreed core) ----
		/// <summary>Result of the last action once it has finished (null while one is running or none ran yet).</summary>
		AgentActionResult LastResult { get; }
		/// <summary>Short name of the action now running ("mine", "goto"...), or null when idle.</summary>
		string CurrentAction { get; }
		/// <summary>Tile coordinate of the body's feet (bottom-centre).</summary>
		Point FeetTile { get; }
		/// <summary>Coins carried, in copper.</summary>
		long Coins { get; }
		/// <summary>Armor (0-2), accessories (3-9) and vanity (10-19) as on a player's armor array.</summary>
		Item[] Armor { get; }
		/// <summary>The chest this body currently has open, or -1.</summary>
		int OpenChestIndex { get; }
		/// <summary>Stand next to a tile (within reach) without reaching it exactly.</summary>
		AgentActionResult GoNear(Point tile, int reachTiles = 4);
		/// <summary>Close the open chest (if any).</summary>
		AgentActionResult CloseChest();
	}

	public class AgentActionResult
	{
		public bool Ok;
		public string Reason;

		public static AgentActionResult Success(string reason = "ok") => new AgentActionResult { Ok = true, Reason = reason };
		public static AgentActionResult Fail(string reason) => new AgentActionResult { Ok = false, Reason = reason };
		public override string ToString() => (Ok ? "OK: " : "FAIL: ") + Reason;
	}

	public static class AgentBodies
	{
		/// <summary>Resolver installed by the body implementation (Common/Agents/Body). Returns null when the levy is not an agent body.</summary>
		public static System.Func<int, IAgentBody> Resolver;

		/// <summary>The body for an agent-mode levy, or null when the id is unknown, not in agent mode, or agent mode is off.</summary>
		public static IAgentBody Get(int levyId) => Resolver?.Invoke(levyId);
	}
}
