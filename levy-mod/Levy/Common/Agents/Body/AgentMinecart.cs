using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	public sealed partial class AgentBody
	{
		public AgentActionResult PlaceTrack(Point from, Point to)
		{
			var tiles = AgentCart.Line(from, to);
			if (tiles.Count == 0) return AgentActionResult.Fail("no track tiles between those points");
			if (tiles.Count > 120) return AgentActionResult.Fail($"{tiles.Count} pieces is too long for one call (120 at most): lay it in sections");
			int need = 0; foreach (var t in tiles) if (!AgentCart.IsTrack(t.X, t.Y)) need++;
			if (need == 0) return AgentActionResult.Fail("that run is already track");
			int have = Inv.Count(ItemID.MinecartTrack);
			if (have < need) return AgentActionResult.Fail($"{need} Minecart Track needed, {have} in the bag");
			var parts = new List<AgentAction>();
			foreach (var t in tiles) if (!AgentCart.IsTrack(t.X, t.Y)) parts.Add(new PlaceAction(t, ItemID.MinecartTrack));
			return Begin(new SeqAction("place_track", parts.ToArray()));
		}

		public AgentActionResult RideTrack(Point destination)
		{
			var n = Npc; if (n == null) return AgentActionResult.Fail("no body");
			var here = AgentCart.NearestTrack(n.NPC.Center, 40);
			if (here == null) return AgentActionResult.Fail("no minecart track within 40 tiles of the body; place some (place_track)");
			var there = AgentCart.NearestTrack(new Vector2(destination.X * 16 + 8, destination.Y * 16 + 8), 3);
			if (there == null) return AgentActionResult.Fail($"({destination.X},{destination.Y}) is not on or within 3 tiles of a track piece");
			int type = AgentCart.CartType(Inv, out string name);
			return Begin(new SeqAction("ride_track", new GoToAction(here.Value, 2), new RideAction(destination, type, name)));
		}
	}

	/// <summary>Minecart helpers: track tiles, the cart item to ride, the track line between two tiles.</summary>
	internal static class AgentCart
	{
		public static bool IsTrack(int x, int y) => TileNav.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.MinecartTrack;

		/// <summary>The track tile nearest a point within r tiles, or null.</summary>
		public static Point? NearestTrack(Vector2 at, int r)
		{
			int cx = (int)(at.X / 16f), cy = (int)(at.Y / 16f); Point? best = null; float bd = float.MaxValue;
			for (int dx = -r; dx <= r; dx++) for (int dy = -r; dy <= r; dy++)
			{
				int x = cx + dx, y = cy + dy; if (!IsTrack(x, y)) continue;
				float d = dx * dx + dy * dy; if (d < bd) { bd = d; best = new Point(x, y); }
			}
			return best;
		}

		/// <summary>The cart the body rides: its equipped cart (misc slot 2), a cart item in the bag, else vanilla's default (13: what a track gives a player with none equipped).</summary>
		public static int CartType(AgentInventory inv, out string name)
		{
			var eq = inv.MiscEquips[2];
			if (eq != null && !eq.IsAir && eq.mountType >= 0 && MountID.Sets.Cart[eq.mountType]) { name = eq.Name; return eq.mountType; }
			foreach (var it in inv.Inventory) if (it != null && !it.IsAir && it.mountType >= 0 && it.mountType < MountID.Sets.Cart.Length && MountID.Sets.Cart[it.mountType]) { name = it.Name; return it.mountType; }
			name = "the default Minecart"; return 13;
		}

		/// <summary>Track tiles from a to b: one tile per column, rising or falling one row per column until the target row, then flat (vanilla's track joins diagonal neighbours as ramps).</summary>
		public static List<Point> Line(Point a, Point b)
		{
			var l = new List<Point>(); int sx = Math.Sign(b.X - a.X); int y = a.Y, x = a.X; int sy = Math.Sign(b.Y - a.Y);
			l.Add(new Point(x, y));
			while (x != b.X) { x += sx; if (y != b.Y) y += sy; l.Add(new Point(x, y)); }
			while (y != b.Y) { y += sy; l.Add(new Point(x, y)); }
			return l;
		}
	}

	/// <summary>
	/// RIDING A TRACK. The body mounts a private rider Player the way vanilla's track mounting does (<c>Minecart.GetOnTrack</c> then <c>Mount.SetMount</c> with the cart), then every tick the rider is run through vanilla's own
	/// <c>Minecart.TrackCollision</c> (ramps, boosters, bumpers, the follow-the-rail rules) with a run speed pushed toward the destination, and the body NPC is carried by the rider's displacement (kinematic, no gravity or
	/// tile collision of its own while riding). When the rider leaves the rails the body is given back to the walker with the speed it had.
	/// </summary>
	internal sealed class RideAction : AgentAction
	{
		private readonly Point _dest; private readonly int _type; private readonly string _cart;
		private Player _r; private Vector2 _lastBoost; private int _offTrack, _stuck, _ticks; private bool _on; private float _prevX; private int _bumps;
		public static long Rides, Mounted;
		public RideAction(Point dest, int type, string cart) { _dest = dest; _type = type; _cart = cart; }
		public override string Name => "ride_track";
		public override int MaxTicks => 60 * 90;

		public override AgentActionResult Start(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC;
			var t = AgentCart.NearestTrack(n.Center, 4);
			if (t == null) return Fail("no track piece within reach of the body to mount at");
			_r = new Player(); _r.whoAmI = SoldierNPC.DummySlot; _r.active = true; _r.width = 20; _r.height = 42; _r.direction = 1;
			Vector2 pos = n.position; int h = _r.height + Mount.GetHeightBoost(_type);
			if (!Minecart.GetOnTrack(t.Value.X, t.Value.Y, ref pos, _r.width, h)) return Fail($"could not get on the track at ({t.Value.X},{t.Value.Y}): a piece of rail needs room above it");
			if (Collision.SolidCollision(pos, _r.width, h - 20)) return Fail("no room above the rail to sit in a cart");
			_r.position = pos; _r.velocity = Vector2.Zero;
			float seatBottom = pos.Y + h;   // the rail's seat as GetOnTrack found it; SetMount grows the hitbox (and lifts the top), so the feet are put back on the seat afterwards
			_r.mount.SetMount(_type, _r, n.Center.X > _dest.X * 16f);
			_r.position = new Vector2(pos.X, seatBottom - _r.height);
			if (!_r.mount.Active || !_r.mount.Cart) return Fail($"{_cart} would not mount (the mount type {_type} is not a cart)");
			_on = true; Mounted++;
			n.noGravity = true; n.noTileCollide = true; n.velocity = Vector2.Zero; _prevX = pos.X;
			b.Kinematic = Step; b.Goal = null; b.Still = false;
			return null;
		}

		private bool Step(SoldierNPC s)
		{
			if (!_on) return false;
			var n = s.NPC; var r = _r;
			float dxTarget = _dest.X * 16f + 8f - r.Center.X; int dir = Math.Sign(dxTarget); if (dir == 0) dir = 1;
			float run = Math.Max(4f, r.mount.RunSpeed);
			// push toward the destination (the cart keeps its way along a ramp: vanilla's own physics decides the rest); slow for the last few tiles so the stop is at the target
			float want = Math.Abs(dxTarget) < 96f ? Math.Max(1.5f, run * Math.Abs(dxTarget) / 96f) : run;
			if (Math.Abs(r.velocity.X) < want || Math.Sign(r.velocity.X) != dir) r.velocity.X += dir * Math.Max(0.15f, r.mount.Acceleration);
			if (Math.Abs(r.velocity.X) > want && Math.Sign(r.velocity.X) == dir) r.velocity.X = dir * Math.Max(want, 1f);
			r.direction = dir;
			Vector2 p0 = r.position;
			BitsByte bits = Minecart.TrackCollision(r, ref r.position, ref r.velocity, ref _lastBoost, r.width, r.height, false, false, (int)(r.position.Y / 16f), false, r.mount.Delegations);
			if (bits[1]) _bumps++;
			if (bits[0]) _offTrack = 0; else { _offTrack++; r.velocity.Y = Math.Min(10f, r.velocity.Y + 0.3f); }
			r.position += r.velocity;   // (vanilla's Player.Update moves the player by the velocity TrackCollision left: along the rail on it, free in the air)
			// the body rides where the cart is: the cart's feet are the body's feet
			Vector2 want0 = new Vector2(r.position.X + r.width / 2f - n.width / 2f, r.position.Y + r.height - n.height);
			n.velocity = want0 - n.position; n.noGravity = true; n.noTileCollide = true;
			return true;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC; var r = _r; _ticks++;
			if (r == null) return Fail("not mounted");
			float dx = r.Center.X - (_dest.X * 16f + 8f), dy = r.Bottom.Y - (_dest.Y * 16f + 16f);
			Progress = $"riding at ({(int)(r.Center.X / 16)},{(int)(r.Bottom.Y / 16)}) speed {r.velocity.X:0.0}, {_bumps} bumper hit(s)";
			if (Math.Abs(dx) <= 24f && Math.Abs(dy) <= 64f) { Dismount(b, true); return Ok($"rode {_cart} to ({_dest.X},{_dest.Y}); stopped at ({(int)(n.Center.X / 16)},{(int)(n.Bottom.Y / 16)})"); }
			if (_offTrack > 12) { Point at = new Point((int)(r.Center.X / 16f), (int)(r.Bottom.Y / 16f)); Dismount(b, false); return Fail($"the track ended or broke at ({at.X},{at.Y}) before ({_dest.X},{_dest.Y}); the cart left the rails and you are off it"); }
			if (Math.Abs(r.position.X - _prevX) < 0.5f) _stuck++; else { _stuck = 0; _prevX = r.position.X; }
			if (_stuck > 90) { Point at = new Point((int)(r.Center.X / 16f), (int)(r.Bottom.Y / 16f)); Dismount(b, false); return Fail($"the cart stopped at ({at.X},{at.Y}) (a bumper or a dead end) and did not reach ({_dest.X},{_dest.Y})"); }
			return null;
		}

		private void Dismount(AgentBody b, bool atRest)
		{
			_on = false; var s = b.Npc; if (s == null) return;
			var n = s.NPC; Rides++;
			try { _r?.mount?.Dismount(_r); } catch (Exception) { }
			n.noGravity = false; n.noTileCollide = false;
			n.velocity = atRest ? Vector2.Zero : _r.velocity;
		}

		public override void Cleanup(AgentBody b) { if (_on) Dismount(b, true); }
	}
}
