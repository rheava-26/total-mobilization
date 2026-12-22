using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Link;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	public sealed partial class AgentBody
	{
		[AgentDoc("Throw items from a bag slot onto the ground, as a player does with the drop key: a real item that leaves your hands with a short toss in the direction you face. Anyone else nearby, a friend or a player, can pick it up at once, even as it flies past them; you cannot pick it back up yourself for 8 seconds. Count 0 throws the whole stack. Ends at once.")]
		public AgentActionResult Drop([AgentParam("bag slot 0..57 (the bag, the coins and the ammo slots)")] int bagSlot, [AgentParam("how many to throw; 0 or empty throws the whole stack")] int count = 0) => Begin(new DropAction(bagSlot, count));

		[AgentDoc("Give items to a friend or a nearby player the way a player does: walk up to them, then throw the stack toward their feet. Name what you give with item: bag slots move as the bag changes. They pick it up like any item; nothing moves between bags. The answer says what was given and whether they picked it up. to is an agent id (a2), an agent's name, or a player's name.")]
		public AgentActionResult Give([AgentParam("who gets it: an agent id such as a2, a name, or a player's name")] string to, [AgentParam("what to give, by name (such as 'Iron Bar')")] string item = null, [AgentParam("how many to give; 0 or empty gives all of that item, up to one stack")] int count = 0, [AgentParam("bag slot 0..57 holding what to give, when item is left out")] int bagSlot = -1)
		{
			if (string.IsNullOrWhiteSpace(item) || !GiveByNameOn)
			{
				if (bagSlot < 0) return AgentActionResult.Fail("name what to give with item (such as 'Iron Bar'), or give the bag_slot that holds it");
				return Begin(new GiveAction(bagSlot, to, count));
			}
			var types = RecipeBook.Resolve(item, out string why); if (types == null) return AgentActionResult.Fail(why);
			if (Npc == null) return Begin(new GiveAction(0, to, count)); // Begin names why there is no body
			int slot = bagSlot >= 0 && bagSlot < AgentInventory.CursorSlot && !Bag[bagSlot].IsAir && types.Contains(Bag[bagSlot].type) ? bagSlot : -1;
			for (int i = 0; slot < 0 && i < AgentInventory.CursorSlot; i++) if (!Bag[i].IsAir && types.Contains(Bag[i].type)) slot = i;
			if (slot < 0) return AgentActionResult.Fail($"no {item} in the bag; nothing was given");
			// the other stacks of the same item are gathered onto this one first, up to one full stack, as a player stacks them before throwing
			Item into = Bag[slot];
			for (int i = 0; i < AgentInventory.CursorSlot && into.stack < into.maxStack && (count <= 0 || into.stack < count); i++)
			{
				Item o = Bag[i]; if (i == slot || o.IsAir || o.type != into.type || o.favorited) continue;
				int n = Math.Min(o.stack, (count <= 0 ? into.maxStack : Math.Min(count, into.maxStack)) - into.stack); if (n <= 0 || !ItemLoader.CanStack(into, o)) continue;
				into.stack += n; o.stack -= n; if (o.stack <= 0) Inv.Inventory[i] = new Item();
			}
			return Begin(new GiveAction(slot, to, count));
		}
		/// <summary>Lab switch: LEVY_GIVENAME=0 gives from the bag slot only.</summary>
		internal static readonly bool GiveByNameOn = Environment.GetEnvironmentVariable("LEVY_GIVENAME") != "0";
	}

	/// <summary>The world item a throw makes and the rules around it (shared by Drop and Give).</summary>
	internal static class Throwing
	{
		public static long Thrown;
		/// <summary>How long the thrower cannot pick its own throw back up (in multiplayer the server keeps a player off their own throw for 100 ticks; an agent that stands still would take it straight back once that ended).</summary>
		public const int ThrowerLockTicks = 480;

		/// <summary>Vanilla's drop (Player.DropSelectedItem): a copy of the stack at the body with an upward toss and a sideways throw of 4 pixels a tick in the facing direction plus the body's own speed, under the multiplayer rule: nobody owns it yet and only the thrower is kept off it.</summary>
		public static int Throw(AgentBody b, int slot, int count, int dir, float sideSpeed, out Item thrown)
		{
			thrown = null;
			var n = b.Npc.NPC; Item src = b.Bag[slot];
			int take = count <= 0 || count > src.stack ? src.stack : count;
			Item part = src.Clone(); part.stack = take;
			Vector2 from = n.Center + new Vector2(dir * 4f, -10f);
			int k = Item.NewItem(n.GetSource_FromAI(), from, Vector2.Zero, part, noBroadcast: true);
			if (k < 0 || k >= Main.maxItems) return -1;
			var it = Main.item[k];
			it.velocity = new Vector2(dir * sideSpeed + n.velocity.X, -2f);
			// A player's throw in multiplayer (MessageBuffer 21 from the thrower's client): nobody owns it yet, so the server hands it to the nearest player that can take it and tells that player's client (ItemOwner),
			// and only the thrower is kept off it for a while (the server's ownIgnore; here DroppedBy). The copy comes from the bag, which keeps the fields a world item had when it was picked up:
			// an owner the server had reserved it for (the client never hears of that, so it never takes it), a keep timer, a grab flag. Those are cleared, and nobody else waits to take it.
			it.playerIndexTheItemIsReservedFor = Main.netMode == NetmodeID.Server ? 255 : Main.myPlayer;
			it.keepTime = 0; it.ownIgnore = -1; it.ownTime = 0; it.beingGrabbed = false;
			it.noGrabDelay = 0;
			AgentBodySystem.DroppedBy[k] = (b.LevyId, Main.GameUpdateCount + (uint)ThrowerLockTicks, it.type);
			src.stack -= take; if (src.stack <= 0) b.Inv.Inventory[slot] = new Item();
			AgentInventory.Fix(b.Inv.Inventory);
			if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncItem, -1, -1, null, k, 1f);
			Thrown++;
			thrown = it;
			return k;
		}

		public static string Check(AgentBody b, int slot, int count, out Item src)
		{
			src = null;
			if (slot < 0 || slot >= AgentInventory.CursorSlot) return $"bag slot {slot} does not exist; slots 0 to 57 are the bag, coins and ammo";
			src = b.Bag[slot];
			if (src == null || src.IsAir) return $"bag slot {slot} is empty";
			if (count < 0) return "count must be 0 (the whole stack) or more";
			return null;
		}
	}

	/// <summary>Throws a stack from the bag onto the ground in front of the body.</summary>
	internal sealed class DropAction : AgentAction
	{
		private readonly int _slot, _count;
		public DropAction(int slot, int count) { _slot = slot; _count = count; }
		public override string Name => "drop";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			string bad = Throwing.Check(b, _slot, _count, out Item src); if (bad != null) return Fail(bad);
			var n = b.Npc.NPC; int dir = n.direction >= 0 ? 1 : -1;
			string name = src.Name; int had = src.stack;
			int k = Throwing.Throw(b, _slot, _count, dir, 4f, out Item it);
			if (k < 0) return Fail("the throw did not start: the world has no room for another item on the ground");
			int left = b.Bag[_slot].IsAir ? 0 : b.Bag[_slot].stack;
			return Ok($"threw {it.stack} x {name} {(dir > 0 ? "right" : "left")} onto the ground ({left} left in slot {_slot}); anyone else can pick it up at once, you can after 8 seconds");
		}
	}

	/// <summary>Walks up to a squadmate or a player and throws the stack toward their feet; then watches whether they pick it up.</summary>
	internal sealed class GiveAction : AgentAction
	{
		private readonly int _slot, _count; private readonly string _to;
		private Walker _w; private Func<Tgt?> _who; private string _whoName; private int _k = -1, _type, _thrownStack, _phaseAt; private bool _thrown; private float _x0; private int _settle;
		/// <summary>How many of the item type the receiver holds (an agent's bag, a player's inventory as the server knows it from the client's slot sync); the give counts what the receiver gained after the throw.</summary>
		private Func<int> _holds; private int _had, _goneAt = -1, _trackStack; private Vector2 _lastPos;
		/// <summary>The receiver's levy id (an agent), or -1 (a player): the stack is kept for them while the give waits for them (<see cref="KeepForReceiverTicks"/>), as the server keeps an item for the player it gave it to, so a squadmate standing beside the receiver does not take it first.</summary>
		private int _forLevy = -1;
		public const int KeepForReceiverTicks = WaitTicks + 30;
		/// <summary>How long the give waits for the receiver to pick the stack up.</summary>
		public const int WaitTicks = 60 * 6;
		/// <summary>What everyone else held of the item type at the throw (agents by levy id, players by slot): a stack that goes to someone else is reported with their name.</summary>
		private Dictionary<int, int> _othersAgents, _othersPlayers;
		private void SnapshotOthers()
		{
			_othersAgents = new Dictionary<int, int>(); _othersPlayers = new Dictionary<int, int>();
			foreach (var x in AgentRegistry.Snapshot()) { var bag = x.Body?.Bag; if (bag != null) _othersAgents[x.LevyId] = CountIn(bag, AgentInventory.CursorSlot, _type); }
			for (int i = 0; i < Main.maxPlayers; i++) { var p = Main.player[i]; if (p != null && p.active) _othersPlayers[i] = CountIn(p.inventory, 58, _type); }
		}
		private string WhoTookIt()
		{
			string who = null; int best = 0;
			if (_othersAgents != null) foreach (var x in AgentRegistry.Snapshot()) { var bag = x.Body?.Bag; if (bag == null || !_othersAgents.TryGetValue(x.LevyId, out int was)) continue; int d = CountIn(bag, AgentInventory.CursorSlot, _type) - was; if (d > best) { best = d; who = x.Name; } }
			if (_othersPlayers != null) foreach (var kv in _othersPlayers) { var p = Main.player[kv.Key]; if (p == null || !p.active) continue; int d = CountIn(p.inventory, 58, _type) - kv.Value; if (d > best) { best = d; who = p.name; } }
			return who;
		}
		private static int CountIn(Item[] items, int n, int type) { int c = 0; for (int i = 0; i < n && i < items.Length; i++) { var it = items[i]; if (it != null && !it.IsAir && it.type == type) c += it.stack; } return c; }
		public GiveAction(int slot, string to, int count) { _slot = slot; _to = (to ?? "").Trim(); _count = count; }
		public override string Name => "give";
		public override int MaxTicks => 60 * 90;
		private const float Near = 3.2f * 16f;
		/// <summary>Where the receiver stands: an agent body or a player.</summary>
		private readonly struct Tgt { public readonly Vector2 Center, Bottom; public Tgt(Vector2 c, Vector2 b) { Center = c; Bottom = b; } }

		public override AgentActionResult Start(AgentBody b)
		{
			string bad = Throwing.Check(b, _slot, _count, out Item src); if (bad != null) return Fail(bad);
			if (_to.Length == 0) return Fail("to must name who gets it: an agent id such as a2, an agent's name, or a player's name");
			Agent self = AgentRegistry.ByLevy(b.LevyId);
			Agent a = null;
			foreach (var x in AgentRegistry.Snapshot())
				if (x.LevyId != b.LevyId && (string.Equals(x.Id, _to, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Name, _to, StringComparison.OrdinalIgnoreCase) || (int.TryParse(_to, out int lid) && x.LevyId == lid))) { a = x; break; }
			if (a == null) foreach (var x in AgentRegistry.Snapshot()) if (x.LevyId != b.LevyId && x.Name != null && x.Name.IndexOf(_to, StringComparison.OrdinalIgnoreCase) >= 0) { a = x; break; }
			if (a != null)
			{
				if (a.LevyId == b.LevyId) return Fail("that is you");
				var an = a; _whoName = a.Name; _forLevy = a.LevyId; _who = () => { var q = an.Npc; return q == null || !q.active ? (Tgt?)null : new Tgt(q.Center, q.Bottom); };
				_holds = () => { var bag = an.Body?.Bag; return bag == null ? 0 : CountIn(bag, AgentInventory.CursorSlot, _type); };
			}
			else
			{
				int pi = -1;
				for (int i = 0; i < Main.maxPlayers; i++) { var p = Main.player[i]; if (p.active && !p.dead && string.Equals(p.name, _to, StringComparison.OrdinalIgnoreCase)) { pi = i; break; } }
				if (pi < 0) return Fail($"no squadmate or player named '{_to}' (agents are named in status; use an agent id such as a2)");
				_whoName = Main.player[pi].name; int pj = pi; _who = () => { var p = Main.player[pj]; return p.active && !p.dead ? new Tgt(p.Center, p.Bottom) : (Tgt?)null; };
				_holds = () => CountIn(Main.player[pj].inventory, 58, _type);
			}
			var t = _who(); if (t == null) return Fail($"{_whoName} is not in the world right now");
			_type = src.type;
			if (Close(b, t.Value)) return null;
			return Retarget(b, t.Value);
		}

		private int MergedNear(Vector2 at)
		{
			for (int i = 0; i < Main.maxItems; i++) { var it = Main.item[i]; if (i != _k && it.active && !it.IsAir && it.type == _type && Vector2.Distance(it.Center, at) < 2.5f * 16f) return i; }
			return -1;
		}

		private static bool Close(AgentBody b, Tgt t) { var n = b.Npc.NPC; return Math.Abs(n.Center.X - t.Center.X) <= Near && Math.Abs(n.Center.Y - t.Center.Y) <= 2.5f * 16f; }

		private AgentActionResult Retarget(AgentBody b, Tgt t)
		{
			Point ft = TileNav.FeetTile(t.Bottom);
			if (!TileNav.NearestStandable(ft.X, ft.Y, 4, out Point st)) return Fail($"no ground to stand on near {_whoName}");
			_w = new Walker(st, 2, 2) { AnyInTile = true };
			return null;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC;
			var tt = _who();
			if (tt == null) return Fail($"{_whoName} left the world before the {AgentWorld.ItemName(_type)} was given");
			var t = tt.Value;
			if (!_thrown)
			{
				if (!Close(b, t))
				{
					if (_w == null || (TileNav.FeetTile(t.Bottom) is Point ft && Math.Abs(ft.X - _w.Stand.X) > 4)) { var r = Retarget(b, t); if (r != null) return r; }
					Progress = "walking to " + _whoName;
					var w = _w.Step(b);
					if (w == null) return null;
					if (!w.Ok) return Fail($"can't get next to {_whoName}: {w.Reason}");
					if (!Close(b, t)) { _w = null; return null; }
				}
				b.Goal = null; b.Still = true;
				if (Math.Abs(n.velocity.X) > 0.4f && ++_settle < 90) { Progress = "coming to a stop next to " + _whoName; return null; } // a throw carries the thrower's own speed: stand still first
				Item src = b.Bag[_slot];
				if (src == null || src.IsAir || src.type != _type) return Fail("the stack left the bag before it could be given");
				int dir = t.Center.X >= n.Center.X ? 1 : -1; n.direction = dir; n.spriteDirection = dir;
				float dxPx = Math.Abs(t.Center.X - n.Center.X);
				float speed = MathHelper.Clamp(dxPx / 20f, 0.6f, 4f); // a toss carries about 20 pixels for each pixel a tick (the item's air drag): it lands at their feet, not over their head
				string nm = src.Name;
				_had = _holds?.Invoke() ?? 0; SnapshotOthers();
				_k = Throwing.Throw(b, _slot, _count, dir, speed, out Item it);
				if (_k < 0) return Fail("the throw did not start: the world has no room for another item on the ground");
				AgentBodySystem.ReservedFor[_k] = (_forLevy, Main.GameUpdateCount + (uint)KeepForReceiverTicks); // handed to them: no other agent body takes it while the give waits (a player receiver's client takes it through the server's ItemOwner)
				_thrown = true; _thrownStack = it.stack; _trackStack = it.stack; _phaseAt = Age; _x0 = it.Center.X;
				Progress = "waiting for " + _whoName + " to pick it up";
				return null;
			}
			// watching the item: gone (picked up), or still lying
			b.Goal = null; b.Still = true;
			var wi = Main.item[_k];
			bool there = wi.active && !wi.IsAir && wi.type == _type;
			if (there) _lastPos = wi.Center;
			else if (AgentBodySystem.ReservedFor.TryGetValue(_k, out var kept) && kept.levy == _forLevy) AgentBodySystem.ReservedFor.Remove(_k); // the slot may hold a new item soon: the keep was for this stack only
			string what = $"{_thrownStack} x {AgentWorld.ItemName(_type)}";
			int gained = Math.Min(_thrownStack, (_holds?.Invoke() ?? 0) - _had);
			if (gained > 0 && (!there || wi.stack < _trackStack))
				return Ok($"gave {_whoName} {gained} x {AgentWorld.ItemName(_type)}: thrown toward them from {Math.Round(Math.Abs(n.Center.X - t.Center.X) / 16f, 1)} tiles away, picked up {(Age - _phaseAt) / 60.0:0.0} s later");
			if (!there)
			{
				// gone without reaching them yet: a player's pickup reaches the server a moment later, or the stack joined another one lying beside it, or someone else took it
				int m = MergedNear(_lastPos);
				if (m >= 0) { _k = m; _trackStack = Main.item[m].stack; return null; }
				if (_goneAt < 0) _goneAt = Age;
				if (Age - _goneAt > 90) { string other = WhoTookIt(); return Fail($"gave nothing: threw {what} toward {_whoName}, but {(other ?? "someone else")} picked it up before they did"); }
				return null;
			}
			if (Age - _phaseAt > WaitTicks)
			{
				if (AgentBodySystem.ReservedFor.TryGetValue(_k, out var keep) && keep.levy == _forLevy) AgentBodySystem.ReservedFor.Remove(_k); // the give is over: the stack is anyone's
				var tf = TileNav.FeetTile(wi.Bottom);
				return Fail($"gave nothing: threw {what} to {_whoName}, but it is still on the ground at ({tf.X},{tf.Y}) after 6 s: they have not picked it up (a full bag, or they are not in reach of it). It is no longer in your bag; pick it up again by walking over it");
			}
			return null;
		}
	}
}
