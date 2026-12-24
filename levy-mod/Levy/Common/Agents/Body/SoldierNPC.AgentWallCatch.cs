using System;
using Terraria;
using Levy.Common.Movement;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// (agent) WALL CATCH: an agent body wearing wall-climb gear (Player.spikedBoots: Shoe Spikes, Climbing Claws, Tiger Climbing Gear, Master Ninja Gear) that falls where the landing would hurt
	/// holds toward a wall beside it, as a careful player does, and slides down it as <c>Player.WallslideMovement</c> slides a player: pressed against a wall two rows high while falling, the player's fall
	/// start is reset every tick and the speed is 0.5 px a tick, or 4 with down held (a player who wants down holds it). A shaft is a wall on both sides, so a body knocked off its footing into one catches on it.
	/// d3 1:32:10 (OBSERVED): Ada, with Shoe Spikes, was digging down beside her old open shaft; two Zombie hits knocked her into it and she fell 47 tiles. A player in her boots holding toward either wall
	/// would have slid to the cave at the shaft's foot. Ordinary levies are unchanged. LEVY_WALLCATCH=0 turns it off.
	/// </summary>
	public partial class SoldierNPC
	{
		/// <summary>Lab switch: LEVY_WALLCATCH=0 lets an agent body with wall-climb gear fall past a wall it could catch (A/B).</summary>
		internal static readonly bool AgentWallCatchOn = Environment.GetEnvironmentVariable("LEVY_WALLCATCH") != "0";
		/// <summary>Lab switch: LEVY_WALLROPE=0 skips the slide for a falling body whose centre column has rope at its rows, as if the rope held it (it holds only a body on it: a rope run, climb_rope,
		/// a rope descent, a rope hang, all with gravity off or a rope run under way, which this check already leaves alone). dighold: a body falling past the rope a dig hung behind it did not slide.</summary>
		internal static readonly bool AgentWallRopeOn = Environment.GetEnvironmentVariable("LEVY_WALLROPE") != "0";
		/// <summary>Ticks this body slid on a wall to break a fall (lab telemetry).</summary>
		internal int WallCatchTicks;
		private int _wcDir;

		/// <summary>Player.WallslideMovement's contact test on one side: the column just past the hitbox is solid at the feet row and the row under the feet.</summary>
		private bool WallBeside(int side)
		{
			NPC n = NPC;
			float x = side > 0 ? n.position.X + n.width + 1f : n.position.X - 1f;
			int col = (int)(x / 16f), row = (int)((n.position.Y + n.height + 1f) / 16f);
			return WorldGen.SolidTile(col, row) && WorldGen.SolidTile(col, row - 1);
		}

		/// <summary>Rows the body could fall from here before it lands: the deepest drop under any column its box covers (it may drift over the deeper one), or int.MaxValue past 300; lava under it counts as a fall that kills.</summary>
		private int AgentDropBelow()
		{
			NPC n = NPC;
			int x0 = (int)(n.position.X / 16f), x1 = (int)((n.position.X + n.width - 1f) / 16f), fy = (int)((n.position.Y + n.height - 1f) / 16f), worst = 0;
			for (int x = x0; x <= x1; x++)
			{
				int d = 1;
				for (; d <= 300; d++)
				{
					int y = fy + d;
					if (!TileNav.InBounds(x, y) || TileNav.HasLava(x, y)) return int.MaxValue;
					if (TileNav.IsDeepWater(x, y)) { d = 1; break; }
					if (TileNav.IsFloor(x, y)) break;
				}
				if (d > 300) return int.MaxValue;
				worst = Math.Max(worst, d - 1);
			}
			return worst;
		}

		/// <summary>Called after the AI (PostAI), before vanilla adds gravity and moves the body.</summary>
		internal void AgentWallCatch()
		{
			if (!AgentWallCatchOn || global::Levy.Common.Util.LevyUtil.IsClient || Record == null || Abilities == null || !global::Levy.Common.Agents.Parity.AgentParity.IsAgent(this)) return;
			NPC n = NPC;
			int spikes = Abilities.SpikedBoots;
			if (spikes <= 0 || n.noGravity || n.wet || n.lavaWet || n.honeyWet || _flying || _clmOn || _hkPhase != HookPhase.Idle || Abilities.NoFallDamage) { _wcDir = 0; return; }
			if (!(n.velocity.Y > (spikes >= 2 ? 0f : 0.5f))) { _wcDir = 0; return; }
			// a body on a rope (a route's rope run, climb_rope, a rope hung by a dig) is held by it, as a player on a rope is not sliding
			if (_arPts != null) { _wcDir = 0; return; }
			if (!AgentWallRopeOn) { int rc = (int)(n.Center.X / 16f); for (int ry = (int)(n.position.Y / 16f); ry <= (int)((n.position.Y + n.height - 1f) / 16f); ry++) if (RopeAt(rc, ry)) { _wcDir = 0; return; } }
			int row = (int)(n.position.Y / 16f);
			int fallen = _fallStartRow == int.MinValue ? 0 : Math.Max(0, row - _fallStartRow);
			int free = 25 + Math.Max(0, Abilities.ExtraFall);
			int below = AgentDropBelow();
			if (below != int.MaxValue && fallen + below <= free - 1) { _wcDir = 0; return; }   // a landing that does not hurt: a player just lands
			int side = _wcDir != 0 && WallBeside(_wcDir) ? _wcDir : WallBeside(n.direction >= 0 ? 1 : -1) ? (n.direction >= 0 ? 1 : -1) : WallBeside(-(n.direction >= 0 ? 1 : -1)) ? -(n.direction >= 0 ? 1 : -1) : 0;
			if (side == 0)
			{
				// in the air beside an opening: hold toward a wall a tile away (the knock-back off it wears off at the player's run slowdown)
				int near = 0;
				for (int s = -1; s <= 1 && near == 0; s += 2)
				{
					float x = s > 0 ? n.position.X + n.width + 18f : n.position.X - 18f;
					int col = (int)(x / 16f), r = (int)((n.position.Y + n.height + 1f) / 16f);
					if (WorldGen.SolidTile(col, r) && WorldGen.SolidTile(col, r - 1)) near = s;
				}
				if (near != 0) { float vx = n.velocity.X * near; vx = Math.Min(3f, (vx < -0.2f ? vx + 0.2f : vx) + 0.28f); n.velocity.X = vx * near; }
				return;
			}
			// caught: pressed toward the wall, down held (4 px a tick; strong spikes the same with down held), the fall measured again from here every tick
			_wcDir = side; n.direction = side; n.spriteDirection = side;
			if (n.velocity.X * side < 0f) n.velocity.X = 0f;
			float g = n.gravity > 0f ? n.gravity : 0.3f;
			n.velocity.Y = 4f - g;
			AgentFallReset();
			WallCatchTicks++; if (WallCatchTicks == 1 || WallCatchTicks % 60 == 0) SwitchHits.Hit("WALLCATCH");
			n.netUpdate = true;
		}
	}
}
