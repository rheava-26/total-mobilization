using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Common.Agents.Link;
using Levy.Common.Weapons;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	public sealed partial class AgentBody
	{
		[AgentDoc("Dig the way a player digs with Smart Cursor: hold the best pickaxe or drill in the bag and a direction, and walk into the gap as the blocks in front of you break. Every swing is a real use of the tool at the block Smart Cursor picks on your path, at the tool's own speed and pick power. Directions: left, right, down, up, up_left, up_right, down_left, down_right (the diagonals dig stairs). It stops at the time, after the tile limit, at lava, at furniture or a station it will not break, at a block the pickaxe cannot break, or when the body stands still. It places a torch from the bag on its own, as a player digging a dark tunnel does, when its tile is dark and no torch is within 8 tiles; going down it hangs rope from the bag behind it so the shaft can be climbed back (that rope does not catch a fall); it never mines the last block under you over a fall that would hurt: with rope in the bag it hangs rope down the open side beside that block to the ground and climbs down it, else it stops there; and an ore or gem block it breaks draws the rest of that vein in reach. Turn each off with torches, rope, vein set to false. The result says how many blocks were mined, how many torches and rope pieces were placed, how far the body moved and why it stopped.")]
		public AgentActionResult DigHold([AgentParam("left | right | down | up | up_left | up_right | down_left | down_right")] string direction, [AgentParam("seconds to dig, 1 to 120 (default 20)")] int seconds = 20, [AgentParam("stop after this many blocks are mined; 0 means no limit")] int tiles = 0, [AgentParam("place torches from the bag in the dark (default true)")] bool torches = true, [AgentParam("hang rope behind you when digging down, if rope is in the bag (default true)")] bool rope = true, [AgentParam("mine the rest of an ore or gem vein in reach when a block of it breaks (default true)")] bool vein = true) => Begin(new DigHoldAction(direction, seconds, tiles, torches, rope, vein));
	}

	/// <summary>
	/// Digging as a held input: the pickaxe in hand, Smart Cursor on, a direction held. Each tick the action asks vanilla's own Smart Cursor lookup (SmartCursorHelper.SmartCursorLookup, run on the body's dummy player with the
	/// cursor on the nearest block of the body's path) which block the swing hits, and runs the tool's real use on it (ItemCheck: the tool's use time, its pick power, the tile's hit buffer, the drops). The body walks into the gap
	/// through the levy's own movement code, so it pauses at a block it has not broken yet and goes on when the way is clear.
	/// </summary>
	internal sealed class DigHoldAction : AgentAction
	{
		private readonly string _dirText; private readonly int _ticks, _maxTiles; private int _dx, _dy, _slot;
		private int _swings, _prevAnim, _mined, _smart, _fallback, _x0, _y0, _stillTicks, _idleTicks; private float _px; private Vector2 _p0;
		private readonly Dictionary<string, int> _names = new();
		private Dictionary<int, int> _bag0; private int _oreBroken;
		/// <summary>What the bag holds, by item type.</summary>
		internal static Dictionary<int, int> Snap(AgentBody b)
		{
			var d = new Dictionary<int, int>();
			for (int i = 0; i < AgentInventory.CursorSlot && i < b.Bag.Length; i++) { var it = b.Bag[i]; if (it != null && !it.IsAir) d[it.type] = (d.TryGetValue(it.type, out int c) ? c : 0) + it.stack; }
			return d;
		}
		/// <summary>"+6 Iron Ore, +10 Dirt Block" (the largest gains), and whether any ore item arrived.</summary>
		internal static string BagChange(AgentBody b, Dictionary<int, int> before, out int oreGain)
		{
			var now = Snap(b); oreGain = 0; var parts = new List<(int N, string T)>();
			foreach (var kv in now)
			{
				int was = before != null && before.TryGetValue(kv.Key, out int w) ? w : 0; int dl = kv.Value - was; if (dl == 0) continue;
				var it = new Item(); it.SetDefaults(kv.Key);
				if (dl > 0 && it.createTile >= 0 && TileID.Sets.Ore[it.createTile]) oreGain += dl;
				parts.Add((dl, $"{(dl > 0 ? "+" : "")}{dl} {it.Name}"));
			}
			return string.Join(", ", parts.OrderByDescending(p => Math.Abs(p.N)).Take(5).Select(p => p.T));
		}
		private string _stop; private bool _stopOk;
		public static long Mined, SmartPicks, PathPicks, Swings;
		private readonly TorchKeeper _torch = new(); private readonly RopeTrail _rope = new(); private readonly bool _veinOn; private MineVeinAction _vein; private int _veinBlocks;
		public DigHoldAction(string direction, int seconds, int tiles, bool torches = true, bool rope = true, bool vein = true) { _dirText = (direction ?? "").Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_'); _ticks = seconds * 60; _maxTiles = tiles; _torch.On = torches; _rope.On = rope; _veinOn = vein; }
		public override string Name => "dig_hold";
		public override int MaxTicks => _ticks + 120 + (_descent != null ? 60 * 120 : 0);   // (a rope descent runs to the ground past the dig's own time)
		private RopeDescent _descent; private Point _lastTr = new Point(int.MinValue, 0);
		/// <summary>The action ends while the body hangs on the descent's rope (cancelled, replaced): it stays on the rope, as a player who takes its hands off the keys does (LEVY_ROPEIDLE).</summary>
		public override void Cleanup(AgentBody b) { if (_descent != null && _descent.Climbing) _descent.Release(b); }

		public override AgentActionResult Start(AgentBody b)
		{
			switch (_dirText)
			{
				case "left": _dx = -1; _dy = 0; break;
				case "right": _dx = 1; _dy = 0; break;
				case "down": _dx = 0; _dy = 1; break;
				case "up": _dx = 0; _dy = -1; break;
				case "up_left": case "left_up": _dx = -1; _dy = -1; break;
				case "up_right": case "right_up": _dx = 1; _dy = -1; break;
				case "down_left": case "left_down": _dx = -1; _dy = 1; break;
				case "down_right": case "right_down": _dx = 1; _dy = 1; break;
				default: return Fail($"direction must be left, right, down, up, up_left, up_right, down_left or down_right, got '{_dirText}'");
			}
			if (_ticks < 60 || _ticks > 120 * 60) return Fail("seconds must be 1 to 120");
			if (_maxTiles < 0) return Fail("tiles must be 0 (no limit) or more");
			_slot = AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick);
			if (_slot < 0) return Fail("digging needs a pickaxe or drill in the bag");
			if (!WorldAlter.AgentMayUse(b.Rec, b.Bag[_slot])) return Fail("agent mode is off: a levy may not use tools");
			var n = b.Npc.NPC; Point f = TileNav.FeetTile(n.Bottom);
			_x0 = f.X; _y0 = f.Y; _p0 = n.Bottom; _bag0 = Snap(b);
			return null;
		}

		private static bool Solid(int x, int y) => TileNav.InBounds(x, y) && TileNav.IsSolid(x, y);
		private static bool Minable(int x, int y) { if (!TileNav.InBounds(x, y)) return false; Tile t = Main.tile[x, y]; return t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]; }

		/// <summary>The blocks that stand in the body's path for this direction, nearest to the body first. Horizontal: the three body rows of the next three columns; down: the rows under the feet; up: the rows over the head; diagonals: the stair, as DigTo cuts it.</summary>
		private List<Point> PathTiles(SoldierNPCView v)
		{
			var list = new List<Point>();
			int lx = v.Lx, rx = v.Rx, fy = v.Fy, top = v.Top;
			if (_dy == 0)
			{
				for (int k = 1; k <= 3; k++)
				{
					int cx = _dx > 0 ? rx + k : lx - k;
					foreach (int y in new[] { fy - 1, fy, fy - 2 }) if (Minable(cx, y)) list.Add(new Point(cx, y)); // chest height first, then the feet row, then the head row
				}
			}
			else if (_dx == 0 && _dy > 0)
			{
				for (int k = 1; k <= 2; k++) for (int x = lx; x <= rx; x++) if (Minable(x, fy + k)) list.Add(new Point(x, fy + k));
			}
			else if (_dx == 0)
			{
				for (int k = 1; k <= 5; k++) for (int x = lx; x <= rx; x++) if (Minable(x, top - k)) list.Add(new Point(x, top - k));
			}
			else if (_dy < 0)
			{
				int cx = _dx > 0 ? rx + 1 : lx - 1;
				for (int x = lx; x <= rx; x++) if (Minable(x, fy - 3)) list.Add(new Point(x, fy - 3)); // head room for the hop
				for (int y = fy - 1; y >= fy - 3; y--) if (Minable(cx, y)) list.Add(new Point(cx, y));
				int cx2 = _dx > 0 ? rx + 2 : lx - 2;
				for (int y = fy - 3; y <= fy - 2; y++) if (Minable(cx2, y)) list.Add(new Point(cx2, y));
			}
			else
			{
				int cx = _dx > 0 ? rx + 1 : lx - 1;
				for (int y = fy - 1; y <= fy + 1; y++) if (Minable(cx, y)) list.Add(new Point(cx, y));
				if (Minable(cx, fy - 2)) list.Add(new Point(cx, fy - 2));
				int cx2 = _dx > 0 ? rx + 2 : lx - 2;
				for (int y = fy; y <= fy + 1; y++) if (Minable(cx2, y)) list.Add(new Point(cx2, y));
			}
			return list;
		}

		private readonly struct SoldierNPCView { public readonly int Lx, Rx, Fy, Top; public SoldierNPCView(NPC n) { Lx = (int)(n.position.X / 16f); Rx = (int)((n.position.X + n.width - 1) / 16f); Fy = TileNav.FeetTile(n.Bottom).Y; Top = (int)(n.position.Y / 16f); } }

		/// <summary>Lava in the way: the tiles the body is about to step into and the ones around the block about to break.</summary>
		private bool LavaAhead(SoldierNPCView v, Point target, out Point at)
		{
			var check = new List<Point>();
			if (_dy == 0 || _dx != 0)
				for (int k = 1; k <= 2; k++) { int cx = _dx > 0 ? v.Rx + k : v.Lx - k; for (int y = v.Fy - 2; y <= v.Fy + 1; y++) check.Add(new Point(cx, y)); }
			if (_dy > 0) for (int k = 1; k <= 3; k++) for (int x = v.Lx; x <= v.Rx; x++) check.Add(new Point(x, v.Fy + k));
			if (_dy < 0) for (int k = 1; k <= 2; k++) for (int x = v.Lx; x <= v.Rx; x++) check.Add(new Point(x, v.Top - k));
			if (target.X != int.MinValue) for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) check.Add(new Point(target.X + dx, target.Y + dy));
			foreach (var p in check) if (TileNav.HasLava(p.X, p.Y)) { at = p; return true; }
			at = default; return false;
		}

		/// <summary>True when a fall of this many open rows or more waits under the feet (a shaft that opened into a cavern): digging down stops before the body drops into it.</summary>
		private static bool DeepDrop(SoldierNPCView v, out int rows, int limit = 14)
		{
			rows = 0;
			for (int k = 1; k <= limit; k++)
			{
				bool floor = false; for (int x = v.Lx; x <= v.Rx; x++) if (TileNav.IsFloor(x, v.Fy + k)) floor = true;
				if (floor) return false;
				rows = k;
			}
			return true;
		}

		private string WhyStillText(AgentBody b) => HoldAction.WhyStill(b, _dx);
		private static bool AgentParityIsAgent(SoldierNPC s) => global::Levy.Common.Agents.Parity.AgentParity.IsAgent(s);
		private static MethodInfoBox _lookup;
		private sealed class MethodInfoBox { public System.Reflection.MethodInfo M; }
		/// <summary>Vanilla's Smart Cursor lookup for the dummy (cursor already on the aim): the tile it picks, or null.</summary>
		internal static Point? SmartCursorFor(Player d) => SmartCursor(d);
		private static Point? SmartCursor(Player d)
		{
			try
			{
				if (_lookup == null)
				{
					Type t = null;
					foreach (var ty in typeof(Main).Assembly.GetTypes()) if (ty.Name == "SmartCursorHelper") { t = ty; break; }
					_lookup = new MethodInfoBox { M = t?.GetMethod("SmartCursorLookup", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static, null, new[] { typeof(Player) }, null) };
				}
				if (_lookup.M == null) return null;
				bool wasM = Main.SmartCursorWanted_Mouse, wasG = Main.SmartCursorWanted_GamePad, wasShow = Main.SmartCursorShowing; int wx = Main.SmartCursorX, wy = Main.SmartCursorY;
				try
				{
					Main.SmartCursorWanted_Mouse = true; Main.SmartCursorShowing = false;
					_lookup.M.Invoke(null, new object[] { d });
					if (Main.SmartCursorShowing && Main.SmartCursorX > 0 && Main.SmartCursorY > 0) return new Point(Main.SmartCursorX, Main.SmartCursorY);
					return null;
				}
				finally { Main.SmartCursorWanted_Mouse = wasM; Main.SmartCursorWanted_GamePad = wasG; Main.SmartCursorShowing = wasShow; Main.SmartCursorX = wx; Main.SmartCursorY = wy; }
			}
			catch (Exception) { return null; }
		}

		/// <summary>The lab's probe of the lookup: what the dummy sees and what vanilla's Smart Cursor says about it.</summary>
		internal static string Probe(Player d)
		{
			string r = $"item {d.HeldItem?.Name} pick {d.HeldItem?.pick} sel {d.selectedItem} whoAmI {d.whoAmI} myPlayer {Main.myPlayer} IsUsed(before) {Main.SmartCursorIsUsed} mouse {Main.MouseWorld} pos {d.position} tileTarget {Player.tileTargetX},{Player.tileTargetY}; ";
			Type t = null; foreach (var ty in typeof(Main).Assembly.GetTypes()) if (ty.Name == "SmartCursorHelper") { t = ty; break; }
			r += "type " + (t == null ? "none" : t.FullName) + "; methods " + (t == null ? "" : string.Join(",", System.Linq.Enumerable.Select(t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static), m => m.Name + "(" + m.GetParameters().Length + ")"))) + "; ";
			var sc = SmartCursor(d);
			r += "result " + (sc.HasValue ? sc.Value.ToString() : "null");
			return r;
		}

		private AgentActionResult Stop(AgentBody b, string why, bool ok)
		{
			var n = b.Npc.NPC; Point f = TileNav.FeetTile(n.Bottom);
			string dirWord = _dirText.Replace('_', ' ');
			string mined = _mined == 0 ? "mined nothing" : $"mined {_mined} block{(_mined == 1 ? "" : "s")} ({string.Join(", ", _names.OrderByDescending(k => k.Value).Take(4).Select(k => $"{k.Key} {k.Value}"))})";
			int mx = f.X - _x0, my = f.Y - _y0;
			string moved = (mx == 0 && my == 0) ? "did not change tile" : "moved " + string.Join(" and ", new[] { mx != 0 ? $"{Math.Abs(mx)} tile{(Math.Abs(mx) == 1 ? "" : "s")} {(mx < 0 ? "left" : "right")}" : null, my != 0 ? $"{Math.Abs(my)} tile{(Math.Abs(my) == 1 ? "" : "s")} {(my < 0 ? "up" : "down")}" : null }.Where(s => s != null));
			string tool = b.Bag[_slot]?.Name ?? "the pickaxe";
			string extras = string.Join("; ", new[] { _torch.Summary(), _rope.Summary(), _veinBlocks > 0 ? $"{_veinBlocks} more blocks of the vein mined" : null }.Where(x => !string.IsNullOrEmpty(x)));
			string bagChange = BagChange(b, _bag0, out int oreGain);
			string oreNote = _oreBroken > 0 && oreGain <= 0 ? $"; NOTE: {_oreBroken} ore block{(_oreBroken == 1 ? "" : "s")} broke but no ore item reached the bag (the drops lie on the ground near the dig, or fell below: walk over them, or look with look)" : "";
			string text = $"dug {dirWord} for {Math.Round(Age / 60.0, 1)} s with {tool}: {mined}; {moved}{(extras.Length > 0 ? "; " + extras : "")}; bag change: {(bagChange.Length > 0 ? bagChange : "none")}{oreNote}, now at ({f.X},{f.Y}). Stopped: {why}";
			Mined += _mined;
			return ok ? Ok(text) : Fail(text);
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC;
			if (_descent != null) { var dr = _descent.Tick(b, (why, ok) => Stop(b, why, ok)); Progress = _descent.Progress; return dr; }   // (dighold) the way down a player takes past the last floor: it runs to its end, past the dig's time
			Item tool = b.Bag[_slot];
			if (tool == null || tool.IsAir || tool.pick <= 0) return Stop(b, "the pickaxe left the bag", false);
			if (Age >= _ticks) return Stop(b, "the time was up", true);
			if (_maxTiles > 0 && _mined >= _maxTiles) return Stop(b, $"the limit of {_maxTiles} blocks was reached", true);

			if (_vein != null)
			{
				_vein.Age++; var vr = _vein.Tick(b);
				if (vr == null && _vein.Age > 60 * 40) vr = Fail("vein timed out");
				if (vr == null) { Progress = $"mining the vein, {_mined} blocks mined"; return null; }
				_mined += _vein.Mined; _veinBlocks += _vein.Mined; _oreBroken += _vein.Mined; _names[_vein.WhatMined] = (_names.TryGetValue(_vein.WhatMined, out int vc) ? vc : 0) + _vein.Mined; _vein = null;
			}
			if (_torch.Step(b, _dx, _dy)) { Progress = $"placing a torch, {_mined} blocks mined"; return null; }
			if (_dy > 0 && _dx == 0 && _rope.Step(b)) { Progress = $"hanging rope, {_mined} blocks mined"; return null; }
			var v = new SoldierNPCView(n);
			var path = PathTiles(v);
			// the block Smart Cursor goes for: the nearest block of the path that is in reach (the cursor sits on it; vanilla's lookup then names the block the swing hits)
			Point target = new Point(int.MinValue, 0);
			foreach (var p in path) if (AgentWorld.InReach(n.position, p.X, p.Y, tool.tileBoost)) { target = p; break; }
			bool hasTarget = target.X != int.MinValue;
			if (LavaAhead(v, target, out Point lava)) return Stop(b, $"lava is ahead at ({lava.X},{lava.Y})", false);
			var bnd = Bounds.For(b); var ag = AgentRegistry.ByLevy(b.LevyId);
			if (bnd != null && !bnd.Empty && ag != null)
			{
				int nx = _dx > 0 ? v.Rx + 1 : _dx < 0 ? v.Lx - 1 : v.Lx, ny = _dy > 0 ? v.Fy + 1 : _dy < 0 ? v.Top - 1 : v.Fy;
				if (bnd.Violation(ag, v.Lx, v.Fy) is string bv0) return Stop(b, "your bounds: " + bv0, false);
				if (bnd.Violation(ag, nx, ny) is string bv1) return Stop(b, $"your bounds: the next block ({nx},{ny}) is outside them ({bv1})", false);
			}
			if (AgentLinkLab.On && _dy > 0 && Age % 10 == 0) { DigToAction.LastTrace.Add($"t{Main.GameUpdateCount} dig_hold tick: box {v.Lx}-{v.Rx} feet {v.Fy} px {n.position.X:0.0},{n.position.Y:0.0} vel {n.velocity.X:0.00},{n.velocity.Y:0.00} target {(hasTarget ? $"({target.X},{target.Y})" : "none")} rope {_rope.Placed}"); if (DigToAction.LastTrace.Count > 60) DigToAction.LastTrace.RemoveAt(0); }
			if (_dy > 0 && DeepDrop(v, out int rows, bnd?.MaxDrop ?? 14) && !hasTarget) return Stop(b, $"an open drop of {rows}+ tiles is under you at ({v.Lx},{v.Fy + rows}); the way down is open", false);

			// movement: the body presses into the gap, and pauses at a block in the column next to it that is not broken yet
			bool blockedAdjacent = false;
			if (_dx != 0) { int cx = _dx > 0 ? v.Rx + 1 : v.Lx - 1; for (int y = v.Fy - 2; y <= v.Fy + (_dy > 0 ? 1 : 0); y++) if (Minable(cx, y)) { blockedAdjacent = true; break; } }
			if (_dy < 0 && _dx != 0) { for (int x = v.Lx; x <= v.Rx; x++) if (Minable(x, v.Fy - 3)) { blockedAdjacent = true; break; } }
			if (_dy > 0 && _dx != 0 && !blockedAdjacent) { int cx2 = _dx > 0 ? v.Rx + 2 : v.Lx - 2; for (int y = v.Fy; y <= v.Fy + 1; y++) if (Minable(cx2, y)) { blockedAdjacent = true; break; } } // a stair down is two columns wide: the body is wider than a tile and only drops into a notch of two
			b.KeyDropMode = _dy > 0 ? 1 : 0;
			if (_dy > 0 && _dx != 0 && n.Bottom.Y > 0 && b.Npc.MoveBlocked && b.Npc.BlockWhy == 9 && _stillTicks > 5) return Stop(b, WhyStillText(b), false);
			if (_dx == 0) { b.Goal = null; b.Still = true; }
			else if (blockedAdjacent) { b.Goal = null; b.Still = true; }
			else { b.Goal = new Vector2(n.Bottom.X + _dx * 16f * 30f, n.Bottom.Y); b.Still = false; b.Steer = true; }

			if (hasTarget)
			{
				Point chosen = target; bool viaSmart = false; string bad = null; bool protect = false; Point dropAt = new Point(int.MinValue, 0); int dropRows = 0; bool dropLava = false;
				int slot = _slot;
				var o = AgentFrame.Run(b, new Vector2(target.X * 16 + 8, target.Y * 16 + 8), target, slot, d =>
				{
					var sc = SmartCursor(d);
					if (sc.HasValue && path.Contains(sc.Value) && AgentWorld.InReach(n.position, sc.Value.X, sc.Value.Y, tool.tileBoost)) { chosen = sc.Value; viaSmart = true; }
					Player.tileTargetX = chosen.X; Player.tileTargetY = chosen.Y;
					if (DigToAction.Protects(chosen.X, chosen.Y, out int fx, out int fy, b.Inv)) { protect = true; bad = $"{AgentWorld.TileName(fx, fy)} at ({fx},{fy}) stands on or against the block to break at ({chosen.X},{chosen.Y}); a dig goes through decor and what you placed yourself, not through other furniture or stations (mine it with body_mine if you mean to)"; return; }
					int need = AgentWorld.RequiredPickPower(d, chosen.X, chosen.Y);
					if (need < 0) { bad = $"{AgentWorld.TileName(chosen.X, chosen.Y)} at ({chosen.X},{chosen.Y}) cannot be mined with any pickaxe"; return; }
					if (tool.pick < need) { bad = $"{AgentWorld.TileName(chosen.X, chosen.Y)} at ({chosen.X},{chosen.Y}) needs pick power {need}; the best pickaxe in the bag is {tool.Name} ({tool.pick})"; return; }
					if (!WorldGen.CanKillTile(chosen.X, chosen.Y)) { bad = PlaceRules.CantBreak(chosen.X, chosen.Y, $"{AgentWorld.TileName(chosen.X, chosen.Y)} at ({chosen.X},{chosen.Y}) can't be broken now: something rests on it or it is protected"); return; }
					// (dighold) the drop is checked before the swing, not after the block is gone: the last floor under the body over a fall that hurts is not mined (LEVY_DIGHOLDDROP)
					if (DigDrop.On && !n.noGravity && !n.wet && AgentParityIsAgent(s)) { int rows = DigDrop.FallIfGone(s, chosen.X, chosen.Y, out bool hurts, out bool lv); if (rows > 0 && hurts) { dropAt = chosen; dropRows = rows; dropLava = lv; return; } }
					string nm = AgentWorld.TileName(chosen.X, chosen.Y); ushort ty0 = Main.tile[chosen.X, chosen.Y].TileType; bool oreBefore = MineVeinAction.IsVeinTile(Main.tile[chosen.X, chosen.Y]);
					d.controlUseItem = true; d.controlUseTile = false; if (d.itemAnimation == 0) d.releaseUseItem = true;
					d.ItemCheck();
					int anim = d.itemAnimation;
					if (anim > 0 && (_prevAnim == 0 || anim > _prevAnim)) { _swings++; Swings++; }
					_prevAnim = anim;
					if (!Main.tile[chosen.X, chosen.Y].HasTile)
					{
						_mined++; if (oreBefore) _oreBroken++; _names[nm] = _names.TryGetValue(nm, out int c) ? c + 1 : 1; if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, chosen.X, chosen.Y, 3);
						if (_veinOn && oreBefore && _vein == null) // the rest of the vein: any block of the same ore touching the one that broke
							for (int vx = -1; vx <= 1 && _vein == null; vx++) for (int vy = -1; vy <= 1 && _vein == null; vy++)
							{
								int ox = chosen.X + vx, oy = chosen.Y + vy; if ((vx == 0 && vy == 0) || !TileNav.InBounds(ox, oy)) continue;
								Tile ot = Main.tile[ox, oy]; if (!ot.HasTile || ot.TileType != ty0) continue;
								var mv = new MineVeinAction(new Point(ox, oy), 40, false); if (mv.Start(b) == null) _vein = mv;
							}
					}
				});
				if (!o.Ok) return Fail("the body's hands are busy (no free player slot for its item use); try again");
				if (AgentLinkLab.On && (dropAt.X != int.MinValue || _lastTr != chosen)) { _lastTr = chosen; DigToAction.LastTrace.Add($"t{Main.GameUpdateCount} dig_hold: box {v.Lx}-{v.Rx} feet {v.Fy} px {n.position.X:0.0},{n.position.Y:0.0} v {n.velocity.Y:0.00} swing ({chosen.X},{chosen.Y}){(dropAt.X != int.MinValue ? $" DROP {dropRows}" : "")} fall-if-gone {DigDrop.FallIfGone(s, chosen.X, chosen.Y, out bool th, out _)}{(th ? " hurts" : "")}"); if (DigToAction.LastTrace.Count > 60) DigToAction.LastTrace.RemoveAt(0); }
				if (dropAt.X != int.MinValue)
				{
					SwitchHits.Hit("DIGHOLDDROP");
					string why = DigDrop.Why(s, dropAt.X, dropAt.Y, dropRows, dropLava);
					string rwhy = "rope climbing down is off";
					if (DigDrop.RopeOn && !dropLava && dropRows != int.MaxValue)
					{
						var rd = RopeDescent.Plan(b, dropAt, out rwhy);
						if (rd != null) { _descent = rd; Progress = _descent.Progress; return null; }
					}
					DigDrop.Refused++;
					return Stop(b, why + $"; the dig stopped before mining it ({rwhy}). With enough rope in the bag dig_hold down hangs it down the open side beside the block and climbs down it; or dig down beside the drop, or find another way down", false);
				}
				if (viaSmart) { _smart++; SmartPicks++; } else if (bad == null) { _fallback++; PathPicks++; }
				if (bad != null) return Stop(b, bad, false);
				_idleTicks = 0;
			}
			else
			{
				_idleTicks++;
				if (_dy < 0 && _dx == 0 && _idleTicks > 30) return Stop(b, "nothing is left to mine overhead within reach (climb higher with body_build_up, then dig again)", true);
			}

			// the body stands still with nothing to dig: say why
			if (Math.Abs(n.Bottom.X - _px) < 0.5f && n.velocity.Y == 0f) _stillTicks++; else _stillTicks = 0;
			_px = n.Bottom.X;
			if (_dx != 0 && !hasTarget && _stillTicks > 150) return Stop(b, "the body stands still with nothing to dig in front of it: " + HoldAction.WhyStill(b, _dx), false);
			if (_dx == 0 && _dy > 0 && !hasTarget && _stillTicks > 150) return Stop(b, "nothing is left to mine under you within reach", true);
			Progress = $"digging {_dirText.Replace('_', ' ')}, {_mined} blocks mined, {(_ticks - Age) / 60} s left";
			return null;
		}
	}
}
