using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>follow(who, distance): stay within a few tiles of a human player, as a companion walking behind. Ends when they leave the world; any stop condition ends it too.</summary>
	public sealed class FollowScript : ScriptRun
	{
		private string _who; private int _dist = 8; private int _refused; private string _name = "";
		public override void Begin()
		{
			_who = (string)Args["who"] ?? (string)Args["name"]; _dist = Math.Clamp((int?)Args["distance"] ?? 8, 3, 60);
			var p = AgentPeople.Find(_who) ?? throw new ArgumentException(_who == null ? "follow: no human player is in the world right now" : $"follow: no human player named '{_who}' is in the world (humans here: {string.Join(", ", AgentPeople.Now().Select(x => x.Name))})");
			_name = p.Name;
		}
		public override string Step(IAgentBody body)
		{
			var p = AgentPeople.Find(_name);
			if (p == null) return $"{_name} left the world";
			float d = Vector2.Distance(body.Position, p.Pos) / 16f;
			if (p.Dead) { Progressed(); Note = $"{_name} is dead; waiting"; return null; }
			if (d <= _dist + 3) { Progressed(); Note = $"beside {_name} ({d:0} tiles)"; _refused = 0; return null; }
			if (body.IsBusy) { var cur = body.CurrentAction; if (d > _dist + 10 && Main.GameUpdateCount % 60 == 0) { body.Cancel(); } return null; }
			var t = p.Tile;
			if (Do($"follow {_name} to ({t.X},{t.Y})", () => body.GoNear(t, _dist, true))) _refused = 0;
			else if (++_refused >= 12) Finish("stuck", $"cannot get to {_name} ({d:0} tiles away): {Note}");
			return null;
		}
		public override string Progress()
		{
			var p = AgentPeople.Find(_name); var pos = A.Position ?? Vector2.Zero;
			return p == null ? $"{_name} is not in the world" : $"{Vector2.Distance(pos, p.Pos) / 16f:0} tiles from {_name} (staying within {_dist})";
		}
	}

	/// <summary>join(who, leash): go to where a human player is and explore alongside: loot, mine what is valuable, look into what is near them, always within <c>leash</c> tiles (default 45) of them.</summary>
	public sealed class JoinScript : BodyScript
	{
		private string _who, _name = ""; private int _leash = 45, _stuck; private bool _arrived;
		public override void Begin()
		{
			base.Begin();
			_who = (string)Args["who"] ?? (string)Args["name"]; _leash = Math.Clamp((int?)Args["leash"] ?? 45, 15, 120);
			var p = AgentPeople.Find(_who) ?? throw new ArgumentException(_who == null ? "join: no human player is in the world right now" : $"join: no human player named '{_who}' is in the world (humans here: {string.Join(", ", AgentPeople.Now().Select(x => x.Name))})");
			_name = p.Name; NoDig = true; Detour = (bool?)Args["detour_loot"] ?? true; DetourMax = Math.Min(40, _leash);
			Mode = "cave";
			Allowed = pt => { var h = AgentPeople.Find(_name); return h != null && Vector2.Distance(new Vector2(pt.X, pt.Y), h.Pos / 16f) <= _leash; };
		}
		public override string Step(IAgentBody body)
		{
			var p = AgentPeople.Find(_name);
			if (p == null) return $"{_name} left the world";
			float d = Vector2.Distance(body.Position, p.Pos) / 16f;
			var surface = p.Layer == "surface"; Mode = surface ? "surface" : "cave";
			if (p.Dead) { Progressed(); Note = $"{_name} is dead; waiting"; return null; }
			if (RunPlan(body)) return null;
			if (d > _leash)
			{
				_arrived = false;
				var t = p.Tile;
				if (!Do($"go to {_name} at ({t.X},{t.Y})", () => body.GoNear(t, 8, true))) { if (++_stuck >= 12) Finish("stuck", $"cannot get to {_name} ({d:0} tiles away): {Note}"); }
				else _stuck = 0;
				return null;
			}
			if (!_arrived) { _arrived = true; Note = $"with {_name}; exploring alongside"; Progressed(); }
			if (PlanLoot(body)) return null;
			if (d > 15 && PlanFollowStep(body, p)) return null;
			if (PlanExplore(body)) return null;
			Progressed(); Note = $"waiting by {_name} (nothing new within {_leash} tiles)";
			if (d > 12) { var t = p.Tile; Do($"close up to {_name}", () => body.GoNear(t, 8, true)); }
			return null;
		}
		/// <summary>Drifts back toward the human when exploring has pulled the body a good way off.</summary>
		private bool PlanFollowStep(IAgentBody body, AgentPeople.Person p) { if (body.IsBusy) return true; var t = p.Tile; Enqueue($"close up to {_name}", b => b.GoNear(t, 10, true)); return true; }
		public override string Progress() { var p = AgentPeople.Find(_name); var pos = A.Position ?? Vector2.Zero; return (p == null ? $"{_name} is not in the world" : $"{Vector2.Distance(pos, p.Pos) / 16f:0} tiles from {_name}") + $"; looted {LootSummary()}"; }
	}
}
