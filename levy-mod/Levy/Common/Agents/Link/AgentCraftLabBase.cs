using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab probes for the agentcraft checks that read only what the game already has (so the same probes run on the old build): the body's light as the agent's eyes see it, the fall counters, a per-tick motion sampler
	/// (speed per tick, direction flips, how often the NPC is sent to clients), and a tile counter. Only with LEVY_AGENTMODE=1 and LEVY_AGENTLINK_LAB=1.
	/// </summary>
	public sealed class AgentCraftLabBase : ModSystem
	{
		private static bool _on;
		// motion sampler
		private static NPC _m; private static bool _mOn; private static Vector2 _prev; private static int _prevDir = int.MinValue, _prevSprite = int.MinValue;
		private static int _ticks, _flipsDir, _flipsSprite, _sends, _fastTicks, _sendTicks, _airTicks, _maxSendsInTick; private static float _maxDx, _maxDy, _sumDx, _maxVx; private static float _topRun; private static int _sendsThisTick;
		private static readonly List<float> _dxs = new();
		private static bool _hooked;

		public override void OnWorldLoad()
		{
			if (!(AgentLinkLab.On && Main.dedServ)) return;
			_on = true;
			if (!_hooked) { On_NetMessage.SendData += CountSend; _hooked = true; }
			AgentAdmin.Extra["lab_light"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var n = a?.Npc ?? throw new ArgumentException("no body npc");
				int cx = (int)(n.Center.X / 16f), cy = (int)(n.Center.Y / 16f);
				var without = LightModel.Compute(cx - 20, cy - 14, 41, 29, new List<Vector2>());
				var with = LightModel.Compute(cx - 20, cy - 14, 41, 29, new List<Vector2> { n.Center });
				var o = new JObject { ["carries"] = WorldScan.CarriesLight(a), ["body_lit_without"] = without.Lit(cx, cy), ["body_light_without"] = Math.Round(without.At(cx, cy), 3), ["body_light_with"] = Math.Round(with.At(cx, cy), 3), ["view_lit_pct"] = a.View != null && a.View.Tiles > 0 ? (int)(100.0 * a.View.LitTiles / a.View.Tiles) : -1, ["view_carries"] = a.View?.CarriesLight ?? false };
				if (j["tiles"] is JArray ts)
				{
					var seen = new JArray(); var lw = new JArray(); var lc = new JArray();
					foreach (var p in ts) { int x = (int)p[0], y = (int)p[1]; seen.Add(a.View != null && a.View.Light != null && a.View.IsLit(x, y)); lw.Add(without.Contains(x, y) ? Math.Round(without.At(x, y), 3) : -1.0); lc.Add(with.Contains(x, y) ? Math.Round(with.At(x, y), 3) : -1.0); }
					o["seen_by_view"] = seen; o["light_without_carried"] = lw; o["light_with_carried"] = lc;
				}
				return o;
			};
			AgentAdmin.Extra["lab_fall_stats"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body npc");
				return new JObject { ["fall_hits"] = s.FallHits, ["fall_damage_total"] = s.FallDamageTotal, ["last_fall_tiles"] = s.LastFallTiles, ["life"] = s.NPC.life, ["life_max"] = s.NPC.lifeMax, ["defense"] = s.NPC.defense, ["alive"] = s.IsAlive, ["run_speed"] = s.AgentAbilities?.MaxRunSpeed ?? -1f, ["jump_tiles"] = s.AgentAbilities?.JumpTiles ?? -1, ["fall_damage_on"] = global::Levy.Content.NPCs.SoldierNPC.AgentFallDamageEnabled, ["no_fall"] = s.AgentAbilities?.NoFallDamage ?? false, ["extra_fall"] = s.AgentAbilities?.ExtraFall ?? 0 };
			};
			AgentAdmin.Extra["lab_count_tiles"] = j =>
			{
				int n = 0, type = (int)j["type"]; for (int x = (int)j["x0"]; x <= (int)j["x1"]; x++) for (int y = (int)j["y0"]; y <= (int)j["y1"]; y++) { Tile t = Main.tile[x, y]; if (t.HasTile && t.TileType == type) n++; }
				return n;
			};
			AgentAdmin.Extra["lab_clear_liquid"] = j =>
			{
				int n = 0; for (int x = (int)j["x0"]; x <= (int)j["x1"]; x++) for (int y = (int)j["y0"]; y <= (int)j["y1"]; y++) { Tile t = Main.tile[x, y]; if (t.LiquidAmount > 0) { t.LiquidAmount = 0; n++; } }
				return n;
			};
			AgentAdmin.Extra["lab_tile_list"] = j =>
			{
				var o = new JArray(); for (int x = (int)j["x0"]; x <= (int)j["x1"]; x++) for (int y = (int)j["y0"]; y <= (int)j["y1"]; y++) { Tile t = Main.tile[x, y]; if (t.HasTile && (j["type"] == null || t.TileType == (int)j["type"])) o.Add(new JArray(x, y, (int)t.TileType)); }
				return o;
			};
			AgentAdmin.Extra["lab_motion_start"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); _m = a?.Npc ?? throw new ArgumentException("no body npc");
				_ticks = _flipsDir = _flipsSprite = _sends = _fastTicks = _sendTicks = _airTicks = _maxSendsInTick = 0; _maxDx = _maxDy = _sumDx = _maxVx = 0f; _dxs.Clear(); _prev = _m.position; _prevDir = _m.direction; _prevSprite = _m.spriteDirection; _mOn = true; _topRun = (float?)j["top_run"] ?? 3f;
				return true;
			};
			AgentAdmin.Extra["lab_motion_stop"] = j =>
			{
				_mOn = false;
				var d = _dxs.OrderBy(v => v).ToList();
				return new JObject { ["ticks"] = _ticks, ["max_dx_px"] = Math.Round(_maxDx, 2), ["max_dy_px"] = Math.Round(_maxDy, 2), ["max_vx"] = Math.Round(_maxVx, 2), ["mean_abs_dx"] = _ticks > 0 ? Math.Round(_sumDx / _ticks, 3) : 0, ["p99_abs_dx"] = d.Count > 0 ? Math.Round(d[(int)(d.Count * 0.99)], 2) : 0, ["ticks_above_top_run"] = _fastTicks, ["dir_flips"] = _flipsDir, ["sprite_flips"] = _flipsSprite, ["npc_sends"] = _sends, ["ticks_with_send"] = _sendTicks, ["max_sends_in_one_tick"] = _maxSendsInTick, ["air_ticks"] = _airTicks, ["net_always"] = _m?.netAlways ?? false };
			};
		}

		public override void Unload() { if (_hooked) { On_NetMessage.SendData -= CountSend; _hooked = false; } }

		private static void CountSend(On_NetMessage.orig_SendData orig, int msgType, int remoteClient, int ignoreClient, NetworkText text, int number, float number2, float number3, float number4, int number5, int number6, int number7)
		{
			if (_mOn && msgType == MessageID.SyncNPC && _m != null && number == _m.whoAmI) { _sends++; _sendsThisTick++; }
			orig(msgType, remoteClient, ignoreClient, text, number, number2, number3, number4, number5, number6, number7);
		}

		public override void PostUpdateNPCs()
		{
			if (!_on || !_mOn || _m == null || !_m.active) return;
			float dx = _m.position.X - _prev.X, dy = _m.position.Y - _prev.Y;
			_ticks++; _sumDx += Math.Abs(dx); _dxs.Add(Math.Abs(dx));
			if (Math.Abs(dx) > _maxDx) _maxDx = Math.Abs(dx);
			if (Math.Abs(dy) > _maxDy) _maxDy = Math.Abs(dy);
			if (Math.Abs(_m.velocity.X) > _maxVx) _maxVx = Math.Abs(_m.velocity.X);
			if (Math.Abs(dx) > _topRun + 0.01f) _fastTicks++;
			if (_m.direction != _prevDir) _flipsDir++; if (_m.spriteDirection != _prevSprite) _flipsSprite++;
			if (_m.velocity.Y != 0f) _airTicks++;
			if (_sendsThisTick > 0) _sendTicks++; if (_sendsThisTick > _maxSendsInTick) _maxSendsInTick = _sendsThisTick; _sendsThisTick = 0;
			_prev = _m.position; _prevDir = _m.direction; _prevSprite = _m.spriteDirection;
		}
	}
}
