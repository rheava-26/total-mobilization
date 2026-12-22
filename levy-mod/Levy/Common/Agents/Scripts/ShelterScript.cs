using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// shelter: the night box a player makes. A pit 2 wide and 4 to 6 deep under or beside the body, the body in it, a block roof from the bag, opened at dawn or when told. Only the body's own pickaxe,
	/// blocks and actions. LEVY_SHELTER=0 takes the script away.
	/// </summary>
	public sealed class ShelterScript : ScriptRun
	{
		internal static readonly bool On = Environment.GetEnvironmentVariable("LEVY_SHELTER") != "0";
		public static long Closed, Opened;
		private enum Phase { Walk, Dig, Fill, Roof, Wait, Open, Out }
		private Phase _ph; private int _px, _g, _depth = 4; private bool _openOnly, _untilDawn = true, _sawNight;
		private string _issued; private int _fails, _aligns, _outTries, _issuedFights; private string _lastFail = "";
		/// <summary>Under the ground with the roof going on or in place: hostiles outside do not suspend the script.</summary>
		public override bool Sheltered => _ph >= Phase.Fill && _ph <= Phase.Wait;
		public override bool Leashed => false;

		public override string Progress() => _ph switch
		{
			Phase.Walk => $"walking to the pit at ({_px},{_g})",
			Phase.Dig => $"digging a {_depth}-deep pit at ({_px},{_g})",
			Phase.Fill => "closing the pit's sides",
			Phase.Roof => "putting the roof on",
			Phase.Wait => $"inside, covered, waiting for dawn (pit at ({_px},{_g}))",
			Phase.Open => "opening the roof",
			_ => "climbing out",
		};

		public override void Begin()
		{
			if (!(A.Body is AgentBody b) || b.Npc == null) throw new ArgumentException("shelter: there is no body to shelter");
			_depth = Math.Clamp((int?)Args["depth"] ?? 4, 4, 6);
			string until = ((string)Args["until"] ?? "dawn").Trim().ToLowerInvariant();
			if (until != "dawn" && until != "told") throw new ArgumentException("shelter: until is \"dawn\" or \"told\"");
			_untilDawn = until == "dawn";
			_openOnly = (bool?)Args["open"] ?? false;
			if (_openOnly)
			{
				if (!FindRoof(b)) throw new ArgumentException("shelter: there is no roof close over your head to open");
				_ph = Phase.Open; return;
			}
			if (AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick) < 0) throw new ArgumentException("shelter: digging the pit needs a pickaxe in the bag");
			if (!FindSite(b, out string why)) throw new ArgumentException("shelter: " + why);
			_ph = Phase.Walk;
		}

		private static bool Solid(int x, int y) { Tile t = Main.tile[x, y]; return t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]; }
		private static bool Falls(int x, int y) { Tile t = Main.tile[x, y]; return t.HasTile && TileID.Sets.Falling[t.TileType]; }
		private float CentreX => (_px + 1) * 16f;

		private static bool RoofItem(Item it) => it != null && !it.IsAir && it.createTile >= 0 && Main.tileSolid[it.createTile] && !Main.tileSolidTop[it.createTile] && !Main.tileFrameImportant[it.createTile]
			&& !TileID.Sets.Falling[it.createTile] && !TileID.Sets.Ore[it.createTile] && TileObjectData.GetTileData(it.createTile, it.placeStyle) == null;

		/// <summary>The block to build with: dirt, stone or wood first, else any plain solid block; 0 when the bag has none.</summary>
		private static int BlockInBag(AgentBody b, out int count)
		{
			int best = 0, rank = 9; count = 0;
			for (int i = 0; i < AgentInventory.CursorSlot; i++)
			{
				Item it = b.Bag[i]; if (!RoofItem(it) || it.favorited) continue;
				count += it.stack;
				int r = it.type == ItemID.DirtBlock ? 0 : it.type == ItemID.StoneBlock ? 1 : it.type == ItemID.Wood ? 2 : 3;
				if (r < rank) { rank = r; best = it.type; }
			}
			return best;
		}

		private bool FindSite(AgentBody b, out string why)
		{
			var n = b.Npc.NPC; var f = b.FeetTile; int px0 = (int)Math.Floor((n.Center.X - 8f) / 16f);
			BlockInBag(b, out int have);
			why = "no spot within 8 tiles takes a pit: it needs 2 columns of level ground with solid rock or dirt under them, no water, lava, sand, trees or furniture";
			for (int k = 0; k <= 16; k++)
			{
				int px = px0 + (k % 2 == 0 ? k / 2 : -(k + 1) / 2);
				for (int dg = 0; dg <= 6; dg++)
				{
					int g = f.Y + 1 + (dg % 2 == 0 ? dg / 2 : -(dg + 1) / 2);
					if (!TileNav.InBounds(px - 2, g - 4) || !TileNav.InBounds(px + 3, g + _depth + 2)) continue;
					if (!SiteOk(b, px, g, out int need, out int yields)) continue;
					if (have + yields < need) { why = $"the roof needs {need} blocks and you have {have}; take a few blocks (dirt, stone or wood) first"; continue; }
					_px = px; _g = g; return true;
				}
			}
			return false;
		}

		private bool SiteOk(AgentBody b, int px, int g, out int need, out int yields)
		{
			need = 2; yields = 0;
			if (Math.Abs(px + 1 - Main.spawnTileX) <= 4 && Math.Abs(g - Main.spawnTileY) <= 10) return false; // not where people spawn
			if (!Solid(px, g) && !Solid(px + 1, g)) return false;
			if (!TileNav.IsStandable(px, g - 1) && !TileNav.IsStandable(px + 1, g - 1)) return false;
			int pick = b.Bag[AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick)].pick;
			for (int x = px; x <= px + 1; x++)
			{
				for (int y = g - 3; y < g; y++) if (Solid(x, y) || TileNav.HasLiquid(x, y)) return false;
				for (int y = g; y < g + _depth; y++)
				{
					Tile t = Main.tile[x, y];
					if (TileNav.HasLiquid(x, y) || Falls(x, y)) return false;
					if (!t.HasTile) continue;
					if (!WorldGen.CanKillTile(x, y) || DigToAction.Protects(x, y, out _, out _, b.Inv)) return false;
					int req = AgentWorld.RequiredPickPower(b.Npc.Dummy, x, y); if (req < 0 || req > pick || Main.tileAxe[t.TileType] || Main.tileHammer[t.TileType]) return false;
					if (Solid(x, y) && !TileID.Sets.Ore[t.TileType] && !Main.tileFrameImportant[t.TileType]) yields++;
				}
				if (!Solid(x, g + _depth) || Falls(x, g + _depth) || TileNav.HasLava(x, g + _depth)) return false;
				if (Falls(x, g - 1)) return false;
			}
			foreach (int x in new[] { px - 1, px + 2 })
				for (int y = g; y < g + _depth; y++)
				{
					if (TileNav.HasLiquid(x, y) || Falls(x, y)) return false;
					if (!Solid(x, y)) { if (Main.tile[x, y].HasTile && !Main.tileCut[Main.tile[x, y].TileType]) return false; need++; }
				}
			return true;
		}

		/// <summary>The solid row close over the body's head, for open=true.</summary>
		private bool FindRoof(AgentBody b)
		{
			var n = b.Npc.NPC; int l = (int)(n.position.X / 16f), r = (int)((n.position.X + n.width - 1) / 16f), head = (int)(n.position.Y / 16f);
			for (int y = head - 1; y >= head - 3; y--)
				if (Solid(l, y) || Solid(r, y)) { _px = r > l ? l : Solid(l - 1, y) && !Solid(l + 1, y) ? l : l - 1; _g = y; return true; }
			return false;
		}

		private bool Act(string what, Func<AgentActionResult> act)
		{
			_issued = what; _issuedFights = Suspensions;
			if (Do(what, act)) return true;
			_issued = null; _fails++; _lastFail = Note;
			return false;
		}

		/// <summary>A few ticks of a held key until the body is over the middle of the two columns, so it drops in.</summary>
		private bool Aligned(AgentBody b, float within = 5f)
		{
			float dx = CentreX - b.Npc.NPC.Center.X;
			if (Math.Abs(dx) <= within || _aligns > 60) return true;
			_aligns++;
			b.Hold(dx < 0 ? "left" : "right", Math.Abs(dx) > 16f ? 8 : 3);
			return false;
		}

		public override string Step(IAgentBody body)
		{
			if (!(body is AgentBody b) || b.Npc == null) return null;
			if (b.IsBusy) { Progressed(); return null; }
			if (_issued != null)
			{
				if (b.LastResult != null && !b.LastResult.Ok && Suspensions == _issuedFights) { // (a fight cancels the action under way: that is not the pit's failure)
					_fails++; _lastFail = _issued + ": " + b.LastResult.Reason; }
				_issued = null;
			}
			if (_fails > 6) { Finish("stuck", "shelter could not be finished" + (_ph >= Phase.Fill ? "; the pit is open" : "") + ": " + _lastFail); return null; }
			var s = b.Npc; var n = s.NPC;
			if (!s.AgentGrounded && !n.wet && _ph < Phase.Wait) { Progressed(); return null; }
			switch (_ph)
			{
				case Phase.Walk:
					{
						int tx = TileNav.IsStandable(_px, _g - 1) && (n.Center.X < CentreX || !TileNav.IsStandable(_px + 1, _g - 1)) ? _px : _px + 1;
						var f = b.FeetTile;
						if (Math.Abs(n.Center.X - CentreX) <= 24f && f.Y >= _g - 1) { _ph = Phase.Dig; return null; }
						Act($"walk to the pit at ({tx},{_g - 1})", () => b.GoTo(new Point(tx, _g - 1), true));
						return null;
					}
				case Phase.Dig:
					{
						if (!Aligned(b)) return null;
						for (int y = _g; y < _g + _depth; y++)
						{
							Point? next = null;
							for (int x = _px; x <= _px + 1; x++)
								if (Main.tile[x, y].HasTile && (next == null || Math.Abs(x * 16 + 8 - n.Center.X) > Math.Abs(next.Value.X * 16 + 8 - n.Center.X))) next = new Point(x, y); // the column farther off first: the body keeps its footing until the row is gone
							if (next is Point p) { Act($"mine ({p.X},{p.Y})", () => b.Mine(p)); return null; }
						}
						_ph = Phase.Fill; return null;
					}
				case Phase.Fill:
					{
						// the body is down: its head is under the roof row
						if (n.position.Y < (_g + 1) * 16f) { if (Aligned(b, 2f)) { _fails++; _aligns = 0; _lastFail = $"the body did not drop into the pit at ({_px},{_g})"; } return null; }
						for (int y = _g + _depth - 1; y >= _g; y--)
							foreach (int x in new[] { _px - 1, _px + 2 })
								if (!Solid(x, y)) return PlaceBlock(b, new Point(x, y));
						_ph = Phase.Roof; return null;
					}
				case Phase.Roof:
					{
						if (n.position.Y < (_g + 1) * 16f) { _ph = Phase.Fill; return null; }
						for (int x = _px; x <= _px + 1; x++) if (!Solid(x, _g)) return PlaceBlock(b, new Point(x, _g));
						Closed++; _sawNight = !Main.dayTime;
						if (!_untilDawn) return $"inside, covered. The pit is at ({_px},{_g}), {_depth} deep. Run shelter with open true to get out";
						_ph = Phase.Wait;
						AgentRegistry.Emit(A, "script_progress", $"shelter: inside, covered, until dawn. Run shelter with open true to get out sooner", Describe());
						return null;
					}
				case Phase.Wait:
					{
						Progressed();
						if (!Main.dayTime) _sawNight = true;
						else if (_sawNight) { _ph = Phase.Open; _fails = 0; return null; }
						if (!Solid(_px, _g) || !Solid(_px + 1, _g)) _ph = Phase.Roof; // the roof was broken
						return null;
					}
				case Phase.Open:
					{
						for (int x = _px; x <= _px + 1; x++) if (Solid(x, _g)) { var p = new Point(x, _g); Act($"open ({p.X},{p.Y})", () => b.Mine(p)); return null; }
						Opened++; _ph = Phase.Out; return null;
					}
				default:
					{
						var f = b.FeetTile;
						if (f.Y < _g && s.AgentGrounded) return $"out of the shelter, at ({f.X},{f.Y})";
						if (_outTries >= 3) return $"the roof is open and the body is still in the pit at ({f.X},{f.Y}): climb out with go_to or build_up";
						int ox = -1;
						for (int k = 1; k <= 3 && ox < 0; k++) { if (TileNav.IsStandable(_px - k, _g - 1)) ox = _px - k; else if (TileNav.IsStandable(_px + 1 + k, _g - 1)) ox = _px + 1 + k; }
						var to = new Point(ox < 0 ? _px - 1 : ox, _g - 1); bool walk = _outTries++ == 0;
						Act($"climb out to ({to.X},{to.Y})", () => b.GoTo(to, walk));
						return null;
					}
			}
		}

		private string PlaceBlock(AgentBody b, Point p)
		{
			int type = BlockInBag(b, out _);
			if (type == 0) { Finish("stuck", "shelter: no block left in the bag to finish the pit; it is open"); return null; }
			Act($"place a block at ({p.X},{p.Y})", () => b.Place(p, type));
			return null;
		}
	}
}
