using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Levy.Common.Agents.Body
{
	/// <summary>Wire work with the player's own tools: the colored wrench places its wire (Wire from the bag is spent), the Wire Cutter cuts it, an Actuator is placed on a block. Each use is a real <c>Player.ItemCheck</c> of the tool aimed at the tile, so vanilla's rules decide what happens.</summary>
	internal static class AgentWire
	{
		public static long Placed, Cut, Actuated;
		public static int Slot(Item[] bag, params int[] types)
		{
			foreach (int t in types) for (int i = 0; i < AgentInventory.CursorSlot; i++) if (!bag[i].IsAir && bag[i].type == t) return i;
			return -1;
		}
		public static bool Has(Tile t, string color) => color switch { "red" => t.RedWire, "blue" => t.BlueWire, "green" => t.GreenWire, "yellow" => t.YellowWire, _ => false };
		public static int Count(Tile t) => (t.RedWire ? 1 : 0) + (t.BlueWire ? 1 : 0) + (t.GreenWire ? 1 : 0) + (t.YellowWire ? 1 : 0);
		public static Vector2 Center(Point p) => new Vector2(p.X * 16 + 8, p.Y * 16 + 8);
	}

	/// <summary>Uses a held tool a number of times on one tile: a press of three ticks, then the swing runs out, then the next use. (The generic item use presses on while the swing runs, which an auto-reuse tool takes as "keep going" forever.)</summary>
	internal sealed class ToolUseAction : AgentAction
	{
		private readonly int _slot, _uses; private readonly Vector2 _at; private int _done, _t; private bool _started;
		public ToolUseAction(int slot, Vector2 at, int uses) { _slot = slot; _at = at; _uses = uses; }
		public override string Name => "use_tool";
		public override int MaxTicks => 60 * 10 * Math.Max(1, _uses);
		public override AgentActionResult Start(AgentBody b) => b.Bag[_slot].IsAir ? Fail("the tool left the bag") : null;
		public override AgentActionResult Tick(AgentBody b)
		{
			b.Still = true; b.Goal = null;
			if (b.Bag[_slot].IsAir) return Fail("the tool left the bag");
			bool press = _t < 3; int anim = 0;
			var o = AgentFrame.Run(b, _at, null, _slot, d => { d.controlUseItem = press; d.controlUseTile = false; if (press && d.itemAnimation == 0) d.releaseUseItem = true; d.ItemCheck(); anim = d.itemAnimation; });
			if (!o.Ok) return Fail("the body's hands are busy (no free player slot); try again");
			_t++;
			if (anim > 0) _started = true;
			if (_started && anim == 0) { _done++; _t = 0; _started = false; if (_done >= _uses) return Ok("used"); }
			else if (!_started && _t > 12) return Fail("the tool could not be used here (vanilla refused: out of reach, or nothing for it to do)");
			return null;
		}
	}

	/// <summary>Runs a check after the actions before it in a sequence and turns its answer into the result.</summary>
	internal sealed class VerifyAction : AgentAction
	{
		private readonly string _name; private readonly Func<AgentActionResult> _f;
		public VerifyAction(string name, Func<AgentActionResult> f) { _name = name; _f = f; }
		public override string Name => _name;
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b) => _f();
	}
}
