using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;
using Levy.Common.Compat.MagicStorageLink;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The agent tools for a Magic Storage network (storage, storage_deposit, storage_withdraw, storage_craft) and the agent's memory of what it saw in one. This class touches no Magic Storage type:
	/// the tools exist only when Magic Storage is loaded (<see cref="Loaded"/>), and every call goes through a NoInlining method into <see cref="MsAgentStorage"/>, so Levy loads and plays without Magic Storage.
	/// A network is remembered like a chest: its contents as last seen and when; the chests tool lists the remembered networks with the chests.
	/// </summary>
	public static class AgentStorage
	{
		public static bool Loaded => ModLoader.HasMod("MagicStorage");

		public const string ListDesc = "The storage view of a Magic Storage network at a Storage Heart, Storage Access or Remote Storage Access within your reach (or a carried Portable Remote Storage Access in its range). It lists what the network holds with counts; search narrows it by name. What you see is remembered (see chests).";
		public const string DepositDesc = "Put items from your bag into the Magic Storage network you stand at: bag_slot, or item (a name) with an optional count, or all=true for every bag item outside the hotbar that is not favourited.";
		public const string WithdrawDesc = "Take an item from the Magic Storage network you stand at into your bag. item is a name; count defaults to one full stack.";
		public const string CraftDesc = "Craft at a Storage Crafting Interface (Magic Storage) within your reach, from the network's items, with the crafting stations placed in that interface. With no item it lists what the network's items make now. The result goes into your bag.";

		public static object List(Agent a, JObject j) => Ms(a, j, 0);
		public static object Deposit(Agent a, JObject j) => Ms(a, j, 1);
		public static object Withdraw(Agent a, JObject j) => Ms(a, j, 2);
		public static object Craft(Agent a, JObject j) => Ms(a, j, 3);

		private static object Ms(Agent a, JObject j, int op)
		{
			if (!Loaded) throw new ArgumentException("Magic Storage is not loaded in this world, so there is no storage network to use.");
			var b = a.Body as AgentBody ?? throw new ArgumentException("this body has no hands to use a storage network with");
			if (b.Npc == null) throw new ArgumentException("the body is not in the world (dead or in reserve)");
			try { return Call(a, b, j, op); }
			catch (ArgumentException) { throw; }
			catch (Exception e) { AgentFault.Log("a Magic Storage tool", e); throw new ArgumentException("Magic Storage did not answer (" + e.GetType().Name + ": " + e.Message + ")"); }
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static object Call(Agent a, AgentBody b, JObject j, int op) => op switch
		{
			0 => MsAgentStorage.List(a, b, j),
			1 => MsAgentStorage.Deposit(a, b, j),
			2 => MsAgentStorage.Withdraw(a, b, j),
			_ => MsAgentStorage.Craft(a, b, j),
		};

		/// <summary>One line for status when an access tile is near the body (null without Magic Storage or with none near).</summary>
		public static string Near(Agent a)
		{
			if (!Loaded || a?.Body is not AgentBody b || b.Npc == null) return null;
			try { return NearMs(b); } catch (Exception) { return null; }
		}
		[MethodImpl(MethodImplOptions.NoInlining)] private static string NearMs(AgentBody b) => MsAgentStorage.Near(b);

		// ------------------------------------------------------------------------------------------------ memory
		public sealed class Memo { public int X, Y; public string Where; public uint Tick; public List<string> Items = new(); }
		private static readonly Dictionary<string, Dictionary<long, Memo>> _memos = new();

		/// <summary>Remember a network's contents as the agent saw them (keyed by its Storage Heart's tile).</summary>
		public static void Remember(Agent a, int heartX, int heartY, string where, List<string> items)
		{
			if (a == null) return;
			lock (_memos)
			{
				if (!_memos.TryGetValue(a.Id, out var d)) _memos[a.Id] = d = new Dictionary<long, Memo>();
				d[((long)heartX << 32) | (uint)heartY] = new Memo { X = heartX, Y = heartY, Where = where, Tick = Main.GameUpdateCount, Items = items };
			}
		}

		/// <summary>The networks the agent remembers, nearest first; <paramref name="item"/> keeps those where that name was seen.</summary>
		public static List<Memo> Memos(Agent a, string item)
		{
			List<Memo> l; lock (_memos) l = _memos.TryGetValue(a.Id, out var d) ? d.Values.ToList() : new List<Memo>();
			if (!string.IsNullOrEmpty(item)) l = l.Where(m => m.Items.Any(s => s.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
			var p = a.Position;
			return l.OrderBy(m => p.HasValue ? Math.Abs(m.X - p.Value.X / 16f) + Math.Abs(m.Y - p.Value.Y / 16f) : 0).ToList();
		}

		public static void Reset() { lock (_memos) _memos.Clear(); }
	}
}
