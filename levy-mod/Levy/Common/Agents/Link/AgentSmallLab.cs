using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands of the give, order-menu and climb checks (agentlink_test.py: input give scenes, player 6, agentfix climb_out). Inert without LEVY_AGENTLINK_LAB=1.
	/// <para/>The give scenes need a human who picks items up. A real client does that on its own machine: it takes a world item only when it owns it, and it learns that it owns an item only from the
	/// server's ItemOwner message (22); every SyncItem (21) the server sends resets the client's owner of that item to nobody (MessageBuffer case 21: netDefaults, then SetDefaults stamps 255 on a client),
	/// and ItemOwner release (39) does the same. <see cref="ClientOwner"/> follows the messages the server really sends (a hook on NetMessage.SendData, lab only), and a stand-in human with
	/// <c>lab_sim_client</c> on takes what its client would: an item its client owns that is within its grab range (Player.GrabItems), then the server sees it go as it would from the client's own SyncItem.
	/// </summary>
	public sealed class AgentSmallLab : ModSystem
	{
		/// <summary>Item slot → the owner the clients were last told (255: nobody).</summary>
		internal static readonly Dictionary<int, int> ClientOwner = new();
		/// <summary>Item slot → the number of ItemOwner (22) messages the server sent for it, and SyncItem (21) messages.</summary>
		internal static readonly Dictionary<int, (int owner22, int sync21)> Sent = new();
		private static readonly HashSet<int> SimSlots = new();
		private static readonly Dictionary<int, Dictionary<int, int>> SimTaken = new();
		private static readonly Dictionary<int, int> InRange = new();
		private static readonly Dictionary<string, List<(int slot, Item item)>> Stash = new();
		private static bool _hooked;
		public override void Unload() { if (_hooked) { On_NetMessage.SendData -= Spy; _hooked = false; } }

		public static void Register()
		{
			if (!_hooked) { _hooked = true; On_NetMessage.SendData += Spy; }
			ClientOwner.Clear(); Sent.Clear(); SimSlots.Clear(); SimTaken.Clear(); InRange.Clear(); Stash.Clear();
			AgentAdmin.Extra["lab_item_info"] = j => Info((int)j["slot"]);
			// every item in an agent's bag marked as reserved for a player slot: what items picked up from the ground in a world with a human in it carry (the server reserved them for the nearest player)
			AgentAdmin.Extra["lab_bag_owner"] = j =>
			{
				var ab = AgentRegistry.ById((string)j["agent"])?.Body as AgentBody ?? throw new ArgumentException("no real body");
				int owner = (int)j["owner"], n = 0;
				for (int i = 0; i < AgentInventory.CursorSlot; i++) { var it = ab.Bag[i]; if (it == null || it.IsAir) continue; it.playerIndexTheItemIsReservedFor = owner; it.keepTime = (int?)j["keep"] ?? 0; n++; }
				return n;
			};
			AgentAdmin.Extra["lab_sim_client"] = j =>
			{
				int slot = (int)j["slot"]; bool on = (bool?)j["on"] ?? true;
				if (on) { SimSlots.Add(slot); if ((bool?)j["reset"] ?? true) SimTaken.Remove(slot); } else SimSlots.Remove(slot);
				var o = new JObject { ["slot"] = slot, ["on"] = SimSlots.Contains(slot) };
				var taken = new JObject(); if (SimTaken.TryGetValue(slot, out var d)) foreach (var kv in d) taken[Lang.GetItemNameValue(kv.Key)] = kv.Value;
				o["taken"] = taken; return o;
			};
			// what the body's own brain is doing (the travel checks sample it beside the script's status)
			AgentAdmin.Extra["lab_body_brain"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body");
				string tn = s.TargetIndex >= 0 && s.TargetIndex < Main.maxNPCs && Main.npc[s.TargetIndex].active ? Main.npc[s.TargetIndex].TypeName + "@" + (int)(Main.npc[s.TargetIndex].Center.X / 16f) : "-";
				return new JObject { ["state"] = s.State.ToString(), ["target"] = s.TargetIndex + ":" + tn, ["why"] = (int)s.WhyB,["fear"] = Math.Round(s.Fear, 1), ["hold_fire"] = s.Record?.HoldFire, ["immune"] = s.ImmuneTime, ["vx"] = Math.Round(s.NPC.velocity.X, 1), ["life"] = s.NPC.life, ["x"] = (int)(s.NPC.Center.X / 16f) };
			};
			// the hostile NPCs within r tiles of a point (a scene's leftovers)
			AgentAdmin.Extra["lab_hostiles_near"] = j =>
			{
				float cx = (float)j["x"] * 16f, cy = (float)j["y"] * 16f, r = (float)((double?)j["r"] ?? 40) * 16f; var o = new JArray();
				for (int i = 0; i < Main.maxNPCs; i++) { var n = Main.npc[i]; if (!n.active || n.friendly || n.townNPC || n.lifeMax <= 5 || Vector2.Distance(n.Center, new Vector2(cx, cy)) > r) continue; o.Add($"{i}:{n.TypeName}@({(int)(n.Center.X / 16f)},{(int)(n.Center.Y / 16f)}) hp {n.life}"); }
				return o;
			};
			AgentAdmin.Extra["lab_climb_aids"] = ClimbAids;
			AgentAdmin.Extra["lab_agent_ui"] = AgentUi;
		}

		private static JObject Info(int i)
		{
			if (i < 0 || i >= Main.maxItems) throw new ArgumentException("slot");
			var it = Main.item[i]; ClientOwner.TryGetValue(i, out int co); Sent.TryGetValue(i, out var s);
			return new JObject
			{
				["slot"] = i, ["active"] = it.active, ["type"] = it.type, ["name"] = it.Name, ["stack"] = it.stack, ["owner"] = it.playerIndexTheItemIsReservedFor, ["client_owner"] = ClientOwner.ContainsKey(i) ? co : -1,
				["grab_delay"] = it.noGrabDelay, ["keep_time"] = it.keepTime, ["own_ignore"] = it.ownIgnore, ["own_time"] = it.ownTime, ["being_grabbed"] = it.beingGrabbed,
				["x"] = Math.Round(it.Center.X / 16f, 1), ["y"] = Math.Round(it.Center.Y / 16f, 1), ["sent22"] = s.owner22, ["sent21"] = s.sync21,
			};
		}

		private static void Spy(On_NetMessage.orig_SendData orig, int msgType, int remoteClient, int ignoreClient, Terraria.Localization.NetworkText text, int number, float number2, float number3, float number4, int number5, int number6, int number7)
		{
			orig(msgType, remoteClient, ignoreClient, text, number, number2, number3, number4, number5, number6, number7);
			if (!AgentLinkLab.On || Main.netMode != NetmodeID.Server || number < 0 || number >= Main.maxItems) return;
			if (msgType == MessageID.SyncItem || msgType == 90 || msgType == 145 || msgType == 148) // the item sync messages (plain, instanced, shimmered, with the enemy-pickup timer)
			{
				if (remoteClient >= 0) return; // a message to one client: the stand-ins are not that client
				ClientOwner[number] = 255; Sent.TryGetValue(number, out var s); Sent[number] = (s.owner22, s.sync21 + 1);
			}
			else if (msgType == MessageID.ItemOwner) { ClientOwner[number] = Main.item[number].playerIndexTheItemIsReservedFor; Sent.TryGetValue(number, out var s); Sent[number] = (s.owner22 + 1, s.sync21); }
			else if (msgType == 39) ClientOwner[number] = 255; // ItemOwner release: the owning client lets go
		}

		/// <summary>The stand-in humans' clients: an item the client owns, in its grab range, is pulled and taken (the client's own Player.GrabItems), and the server drops it as it does when that client reports the pickup.</summary>
		public override void PostUpdateItems()
		{
			if (!AgentLinkLab.On || SimSlots.Count == 0 || Main.netMode != NetmodeID.Server) return;
			foreach (int s in SimSlots)
			{
				var p = Main.player[s]; if (p == null || !p.active || p.dead) continue;
				for (int i = 0; i < Main.maxItems; i++)
				{
					var it = Main.item[i];
					if (!it.active || it.IsAir || !ClientOwner.TryGetValue(i, out int co) || co != s) { InRange.Remove(i); continue; }
					int r = p.GetItemGrabRange(it);
					var box = p.Hitbox; box.Inflate(r, r);
					if (!box.Intersects(it.Hitbox)) { InRange.Remove(i); continue; }
					InRange.TryGetValue(i, out int t); InRange[i] = ++t;
					if (t < 4) continue; // the client's pull takes a few ticks to bring it in
					if (!SimTaken.TryGetValue(s, out var d)) SimTaken[s] = d = new Dictionary<int, int>();
					d.TryGetValue(it.type, out int had); d[it.type] = had + it.stack;
					Into(p, it); // the client's inventory sync (PlayerSlot) tells the server what the player now holds
					it.TurnToAir(); it.active = false; InRange.Remove(i);
					NetMessage.SendData(MessageID.SyncItem, -1, -1, null, i);
				}
			}
		}

		private static void Into(Player p, Item it)
		{
			int left = it.stack;
			for (int k = 0; k < 50 && left > 0; k++) { var s = p.inventory[k]; if (!s.IsAir && s.type == it.type && s.stack < s.maxStack) { int n = Math.Min(left, s.maxStack - s.stack); s.stack += n; left -= n; } }
			for (int k = 0; k < 50 && left > 0; k++) if (p.inventory[k].IsAir) { var c = it.Clone(); c.stack = left; p.inventory[k] = c; left = 0; }
		}

		/// <summary>What in an agent's bag can carry a climb (rope, platforms, Wood for platforms, a pickaxe or drill, solid blocks, a grappling hook); with clear the items are put aside, with restore they come back.</summary>
		private static JToken ClimbAids(JObject j)
		{
			var a = AgentRegistry.ById((string)j["agent"]); var ab = a?.Body as AgentBody ?? throw new ArgumentException("no real body");
			bool clear = (bool?)j["clear"] ?? false, restore = (bool?)j["restore"] ?? false;
			var o = new JObject();
			if (restore)
			{
				int back = 0; if (Stash.TryGetValue(a.Id, out var list)) { foreach (var (slot, it) in list) { if (ab.Inv.Inventory[slot].IsAir) ab.Inv.Inventory[slot] = it; else ab.Inv.AddToBag(it); back += it.stack; } Stash.Remove(a.Id); AgentInventory.Fix(ab.Inv.Inventory); } // each back in its own slot: the later checks find the bag as it was
				o["restored"] = back;
			}
			RecipeGroup wood = null; try { if (RecipeGroup.recipeGroupIDs.TryGetValue("Wood", out int id)) wood = RecipeGroup.recipeGroups[id]; } catch (Exception) { }
			var aids = new JArray(); var removed = new JArray();
			for (int i = 0; i < AgentInventory.CursorSlot; i++)
			{
				var it = ab.Bag[i]; if (it == null || it.IsAir) continue;
				string why = Ropes.IsRopeItem(it) ? "rope" : Scripts.Climber.IsPlatform(it) ? "platform" : (it.type == ItemID.Wood || (wood != null && wood.ContainsItem(it.type))) ? "wood" : it.pick > 0 ? "pickaxe"
					: it.createTile >= 0 && Main.tileSolid[it.createTile] && !Main.tileSolidTop[it.createTile] ? "block" : it.shoot > 0 && Main.projHook[it.shoot] ? "hook" : null;
				if (why == null) continue;
				aids.Add($"{it.Name} x{it.stack} ({why})");
				if (clear) { if (!Stash.TryGetValue(a.Id, out var st)) Stash[a.Id] = st = new List<(int, Item)>(); st.Add((i, it.Clone())); removed.Add($"{it.Name} x{it.stack}"); ab.Inv.Inventory[i] = new Item(); }
			}
			if (clear) AgentInventory.Fix(ab.Inv.Inventory);
			o["aids"] = aids; o["removed"] = removed;
			return o;
		}

		/// <summary>
		/// The client-side order and gear entry points, decided as a client decides them: the server's agent roster (AgentRoster packet) is put into <see cref="AgentClientTalk.Ids"/> for the call, as a client holds it,
		/// then the talk window hooks are asked about an agent levy and an ordinary levy. What the client draws is not seen here; these are the decisions it draws from.
		/// </summary>
		private static JToken AgentUi(JObject j)
		{
			var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent");
			var an = a.Npc ?? throw new ArgumentException("no agent body");
			var ord = global::Levy.Common.Systems.RosterSystem.Instance.FindById((int)j["levy_id"]) ?? throw new ArgumentException("no ordinary levy");
			if (!ord.HasBody) throw new ArgumentException("the ordinary levy has no body");
			var on = Main.npc[ord.BodyIndex];
			var saved = AgentClientTalk.Ids;
			try
			{
				AgentClientTalk.Ids = new HashSet<int> { a.LevyId };
				JObject Ask(NPC n)
				{
					var s = (SoldierNPC)n.ModNPC; string b1 = "x", b2 = "x"; s.SetChatButtons(ref b1, ref b2);
					return new JObject { ["levy"] = s.Record?.Name, ["agent_levy"] = AgentClientTalk.IsAgentLevy(n), ["can_chat"] = s.CanChat(), ["chat_text"] = s.GetChat(), ["button1"] = b1, ["button2"] = b2, ["agent_record"] = AgentClientTalk.IsAgentRecord(s.Record) };
				}
				var o = new JObject { ["agent"] = Ask(an), ["ordinary"] = Ask(on), ["hover"] = AgentClientTalk.HoverText(an), ["prefill"] = AgentClientTalk.Prefill(a.Record?.Name) };
				// a client's copy of the record does not carry the agent flag: the roster alone decides
				var clientCopy = new global::Levy.Common.Soldiers.SoldierRecord { Id = a.LevyId };
				o["client_copy_agent_record"] = AgentClientTalk.IsAgentRecord(clientCopy);
				// a click on either chat button of an agent levy does nothing (no radial, no gear window, nothing taken from the player's hand)
				string thrown = null; try { string shop = null; ((SoldierNPC)an.ModNPC).OnChatButtonClicked(true, ref shop); ((SoldierNPC)an.ModNPC).OnChatButtonClicked(false, ref shop); } catch (Exception e) { thrown = e.GetType().Name + ": " + e.Message; }
				o["click_threw"] = thrown;
				AgentClientTalk.Ids = new HashSet<int>();
				o["no_roster"] = Ask(an); // before the roster arrives (or with agent mode off on the server) the levy is an ordinary levy to the client
				return o;
			}
			finally { AgentClientTalk.Ids = saved; }
		}
	}
}
