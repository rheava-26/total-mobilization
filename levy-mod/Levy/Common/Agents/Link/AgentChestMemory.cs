using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Agents.Body;

namespace Levy.Common.Agents.Link
{
	/// <summary>One chest as an agent last saw its contents: when it peeked or opened it, or after its own take or put.</summary>
	public sealed class ChestMemo
	{
		public int Chest, X, Y; public string Label; public bool Locked; public uint Tick; public string Clock; public List<string> Items = new(); public int Slots; public string How;
	}

	/// <summary>
	/// What an agent remembers of the chests it has looked into (peek_chest, an open, its own take or put): the contents as last seen and when. The memory is the agent's own and can be out of date: chests change while nobody
	/// looks. The <c>chests</c> tool lists it. A player's own memory of a chest is the same: what they last saw there.
	/// </summary>
	internal static class AgentChestMemory
	{
		/// <summary>Remember a chest's present contents for an agent (a locked chest is remembered as locked, with no items).</summary>
		public static void Remember(Agent a, int ci, string how)
		{
			if (a == null || ci < 0 || ci >= Main.maxChests || Main.chest[ci] == null) return;
			Chest c = Main.chest[ci];
			var m = new ChestMemo { Chest = ci, X = c.x, Y = c.y, Label = string.IsNullOrWhiteSpace(c.name) ? null : c.name, Tick = Main.GameUpdateCount, Clock = ClockText(), Slots = c.item.Length, How = how };
			if (Chest.IsLocked(c.x, c.y)) m.Locked = true;
			else for (int i = 0; i < c.item.Length; i++) { Item it = c.item[i]; if (it != null && !it.IsAir) m.Items.Add($"{i}: {it.Name}{(it.stack > 1 ? " x" + it.stack : "")}"); }
			lock (a.ChestMemos) a.ChestMemos[ci] = m;
		}

		/// <summary>The agent of a body, for the body's own remembering.</summary>
		public static void Remember(int levyId, int ci, string how) => Remember(AgentRegistry.ByLevy(levyId), ci, how);

		private static string ClockText()
		{
			double t = Main.time; if (!Main.dayTime) t += 54000.0; t = t / 86400.0 * 24.0; t = t - 7.5 - 12.0; if (t < 0) t += 24.0;
			int h = (int)t; return (Main.dayTime ? "day " : "night ") + (h % 12 == 0 ? 12 : h % 12) + (h >= 12 ? " PM" : " AM");
		}

		/// <summary>The <c>chests</c> tool: the remembered chests nearest first, each with its contents as last seen and how long ago; <c>item</c> keeps the chests where that name was seen, <c>chest</c> names one.</summary>
		public static object Run(Agent a, JObject j)
		{
			List<ChestMemo> all; lock (a.ChestMemos) all = a.ChestMemos.Values.ToList();
			string item = ((string)j["item"] ?? "").Trim(); int only = (int?)j["chest"] ?? -1;
			var pos = a.Position; uint now = Main.GameUpdateCount;
			IEnumerable<ChestMemo> q = all;
			if (only >= 0) q = q.Where(m => m.Chest == only);
			if (item.Length > 0) q = q.Where(m => m.Items.Any(s => s.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0));
			var list = q.OrderBy(m => pos.HasValue ? Math.Abs(m.X - pos.Value.X / 16f) + Math.Abs(m.Y - pos.Value.Y / 16f) : 0).ToList();
			var arr = new JArray();
			foreach (var m in list)
			{
				int idx = m.Chest;
				bool gone = idx >= Main.maxChests || Main.chest[idx] == null || Main.chest[idx].x != m.X || Main.chest[idx].y != m.Y;
				var o = new JObject { ["chest"] = m.Chest, ["x"] = m.X, ["y"] = m.Y, ["seen_s_ago"] = (int)((now - m.Tick) / 60), ["seen_at"] = m.Clock, ["seen_by"] = m.How, ["stacks"] = m.Items.Count, ["items"] = new JArray(m.Items) };
				if (m.Label != null) o["label"] = m.Label;
				if (m.Locked) { o["locked"] = true; o["note"] = "it was locked when you saw it: contents unknown"; }
				if (pos.HasValue) o["tiles_away"] = (int)Math.Round(Math.Sqrt(Math.Pow(m.X + 1 - pos.Value.X / 16f, 2) + Math.Pow(m.Y + 1 - pos.Value.Y / 16f, 2)));
				if (gone) o["gone"] = true;
				arr.Add(o);
			}
			string text = list.Count == 0 ? (all.Count == 0 ? "no chest remembered yet: peek_chest or body_open_chest remembers one" : "no remembered chest matches") : string.Join("\n", list.Select(m => $"chest {m.Chest} at ({m.X},{m.Y}), seen {(int)((now - m.Tick) / 60)} s ago ({m.Clock}, {m.How}): " + (m.Locked ? "locked, contents unknown" : m.Items.Count == 0 ? "empty" : string.Join(", ", m.Items.Select(s => s.Substring(s.IndexOf(':') + 2))))));
			var res = new JObject { ["chests"] = arr, ["count"] = arr.Count, ["text"] = text, ["note"] = "what you last saw, not what is there now: another player or agent may have emptied or filled it since. peek_chest looks again." };
			// the Magic Storage networks the agent has looked into (the storage tool), remembered the same way
			var nets = only >= 0 ? new List<AgentStorage.Memo>() : AgentStorage.Memos(a, item);
			if (nets.Count > 0)
			{
				res["storage_networks"] = new JArray(nets.Select(m => new JObject { ["heart"] = new JArray(m.X, m.Y), ["seen_by"] = m.Where, ["seen_s_ago"] = (int)((now - m.Tick) / 60), ["items"] = new JArray(item.Length > 0 ? m.Items.Where(s => s.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0) : m.Items.Take(60)) }));
				res["text"] = (list.Count == 0 ? "" : text + "\n") + string.Join("\n", nets.Select(m => $"storage network (Storage Heart at ({m.X},{m.Y})), seen {(int)((now - m.Tick) / 60)} s ago at {m.Where}: " + (m.Items.Count == 0 ? "empty" : string.Join(", ", (item.Length > 0 ? m.Items.Where(s => s.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0) : m.Items).Take(60)))));
			}
			return res;
		}
	}
}
