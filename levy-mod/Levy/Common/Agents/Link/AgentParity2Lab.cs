using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Parity;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands of the parity2 checks (agentlink_test.py e2e_parity2, tools/agents/PARITY_AUDIT.md): the run-time A/B switches of <see cref="PlayerRules"/>, the measurements each rule needs, and the fight watch's counters.
	/// Inert without LEVY_AGENTLINK_LAB=1 (registered by AgentLinkLab only then).
	/// </summary>
	public sealed class AgentParity2Lab : ModSystem
	{
		/// <summary>Ordinary levies this lab made (levy ids), taken away again by lab_p2_levies drop.</summary>
		private static readonly List<int> _made = new();
		/// <summary>A body held at a spot (feet) every tick before the NPCs update (lab_p2_pin): a fight's hits keep landing where the lab put it.</summary>
		private static int _pinLevy = -1; private static Vector2 _pinFeet;

		private static Agent A(JObject j) => AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent " + (string)j["agent"]);
		private static SoldierNPC Body(Agent a) => a.Soldier ?? throw new ArgumentException("no body npc");
		private static JObject Switches() { var sw = new JObject(); foreach (var n in PlayerRules.Names) sw[n] = PlayerRules.Get(n); return sw; }

		public override void PreUpdateNPCs()
		{
			if (_pinLevy < 0 || !AgentLinkLab.On) return;
			var rec = RosterSystem.Instance?.FindById(_pinLevy);
			if (rec == null || !rec.HasBody || !(Main.npc[rec.BodyIndex].ModNPC is SoldierNPC b)) return;
			b.NPC.Bottom = _pinFeet; b.NPC.velocity = Vector2.Zero;
		}

		public static void Register()
		{
			_made.Clear(); _pinLevy = -1;
			// the body held at a tile (feet), or let go (off)
			AgentAdmin.Extra["lab_p2_pin"] = j =>
			{
				var a = A(j);
				if ((bool?)j["off"] ?? false) { _pinLevy = -1; return new JObject { ["pinned"] = false }; }
				_pinLevy = a.LevyId; _pinFeet = new Vector2((int)j["x"] * 16f + 8f, (int)j["y"] * 16f + 16f);
				var s = a.Soldier; if (s != null) { s.NPC.Bottom = _pinFeet; s.NPC.velocity = Vector2.Zero; }
				return new JObject { ["pinned"] = true, ["x"] = (int)j["x"], ["y"] = (int)j["y"] };
			};
			// an accessory in one of the body's accessory slots (item 0 empties it)
			AgentAdmin.Extra["lab_p2_acc"] = j =>
			{
				var a = A(j); var rec = a.Record ?? throw new ArgumentException("no record"); int slot = (int?)j["slot"] ?? 0; int type = (int?)j["item"] ?? 0;
				var it = new Item(); if (type > 0) it.SetDefaults(type);
				rec.Gear.Accessories[slot] = it; rec.InvalidateGearMana();
				var s = a.Soldier; if (s != null) s.StatsDirty = true;
				return new JObject { ["slot"] = slot, ["item"] = it.IsAir ? "" : it.Name };
			};
			AgentAdmin.Extra["lab_p2_switch"] = j =>
			{
				if (j["name"] != null) PlayerRules.Set(((string)j["name"]).ToUpperInvariant(), (bool?)j["on"] ?? true);
				var o = new JObject { ["switches"] = Switches() };
				var acted = new JObject(); lock (PlayerRules.Acted) foreach (var kv in PlayerRules.Acted) acted[kv.Key] = kv.Value;
				o["acted"] = acted;
				return o;
			};
			// ordinary levies made at a spot (n), or taken away (drop: true takes every one this lab made); they hold where they stand
			AgentAdmin.Extra["lab_p2_levies"] = j =>
			{
				var roster = RosterSystem.Instance;
				if ((bool?)j["drop"] ?? false)
				{
					int gone = 0;
					foreach (int id in _made.ToList())
					{
						var rec = roster.FindById(id); if (rec == null) continue;
						if (rec.HasBody && Main.npc[rec.BodyIndex].ModNPC is SoldierNPC b) RosterSystem.RetireBody(b);
						rec.BodyIndex = -1; roster.Regulars.Remove(rec); gone++;
					}
					_made.Clear();
					return new JObject { ["dropped"] = gone };
				}
				int n = (int?)j["n"] ?? 1; int x = (int)j["x"], y = (int)j["y"]; int step = (int?)j["step"] ?? 2;
				var r = (JObject)AgentAdmin.LabCoopLevy(new JObject { ["n"] = n, ["name"] = (string)j["name"] ?? "Parity Levy" });
				var ids = new JArray(); int k = 0;
				foreach (var idt in (JArray)r["levy_ids"])
				{
					var rec = roster.FindById((int)idt); if (rec == null) continue;
					_made.Add(rec.Id); ids.Add(rec.Id);
					var at = new Vector2((x + step * k) * 16f + 8f, y * 16f + 16f); k++;
					rec.HoldPos = at;
					if (rec.HasBody && Main.npc[rec.BodyIndex].ModNPC is SoldierNPC b) { b.NPC.Bottom = at; b.NPC.velocity = Vector2.Zero; }
				}
				return new JObject { ["made"] = ids };
			};
			// TASK 1: formation defense on an agent body, both arms in one call. Allies stand where they are (lab_p2_levies); the agent body and a control (the first ordinary levy this lab made) each take the same
			// strike (no damage variation) with the switch off and on; the second agent (agent2), when given, stands with them and is measured too. Life is put back after each strike.
			AgentAdmin.Extra["lab_p2_formation"] = j =>
			{
				var a = A(j); var s = Body(a); int dmg = (int?)j["damage"] ?? 50;
				SoldierNPC ctl = _made.Select(id => RosterSystem.Instance.FindById(id)).Where(r => r != null && r.HasBody).Select(r => Main.npc[r.BodyIndex].ModNPC as SoldierNPC).FirstOrDefault(b => b != null);
				SoldierNPC s2 = j["agent2"] != null ? AgentRegistry.ById((string)j["agent2"])?.Soldier : null;
				bool was = PlayerRules.NoFormation;
				int Strike(SoldierNPC b)
				{
					if (b == null) return -1;
					int life = b.NPC.life, imm = b.ImmuneTime;
					int done = b.NPC.SimpleStrikeNPC(dmg, 0, false, 0f, null, false, 0f, true);
					b.NPC.life = life; b.ImmuneTime = imm; if (b.Record != null) b.Record.CurrentHp = life;
					return done;
				}
				JObject Arm(bool on)
				{
					PlayerRules.NoFormation = on;
					return new JObject
					{
						["switch"] = on,
						["agent_dr"] = Math.Round(global::Levy.Common.Options.LevyOptions.FormationDr(s), 4), ["agent_hit"] = Strike(s),
						["control_dr"] = ctl == null ? -1 : Math.Round(global::Levy.Common.Options.LevyOptions.FormationDr(ctl), 4), ["control_hit"] = Strike(ctl),
						["agent2_dr"] = s2 == null ? -1 : Math.Round(global::Levy.Common.Options.LevyOptions.FormationDr(s2), 4), ["agent2_hit"] = Strike(s2),
					};
				}
				try
				{
					var off = Arm(false); var on = Arm(true);
					// the control with the agent bodies far away: what they add to an ordinary levy's formation
					Vector2 p1 = s.NPC.position, p2 = s2?.NPC.position ?? Vector2.Zero;
					s.NPC.position += new Vector2(0, -16 * 60); if (s2 != null) s2.NPC.position += new Vector2(0, -16 * 60);
					double ctlAlone = ctl == null ? -1 : Math.Round(global::Levy.Common.Options.LevyOptions.FormationDr(ctl), 4);
					s.NPC.position = p1; if (s2 != null) s2.NPC.position = p2;
					int allies = 0; float r2 = LevyConstants.Formation.Tiles * LevyConstants.TilePx; r2 *= r2;
					foreach (var b in RosterSystem.Instance.ActiveBodies()) if (b != null && !ReferenceEquals(b, s) && b.IsAlive && Vector2.DistanceSquared(b.NPC.Center, s.NPC.Center) <= r2) allies++;
					return new JObject { ["off"] = off, ["on"] = on, ["control_without_agents_dr"] = ctlAlone, ["levies_within_15_tiles"] = allies, ["defense"] = s.Defense, ["surv"] = global::Levy.Common.Options.LevyOptions.Surv.ToString() };
				}
				finally { PlayerRules.NoFormation = was; }
			};
			// TASK 2: the fight watch's counters and the body's fight numbers
			AgentAdmin.Extra["lab_p2_fight"] = j =>
			{
				var a = A(j); var s = a.Soldier;
				var o = new JObject { ["fired"] = AgentFightWatch.Fired, ["evaluated"] = AgentFightWatch.Evaluated };
				if (s != null) { o["life"] = s.NPC.life; o["max"] = s.NPC.lifeMax; o["hits_taken"] = s.HitsTaken; o["last_attacker"] = s.LastAttackerName; o["state"] = s.State.ToString(); }
				if ((bool?)j["reset"] ?? false) AgentFightWatch.Reset(a);
				return o;
			};
			// a body's life set (keeps it out of the lab's hp_low pause while a fight runs)
			AgentAdmin.Extra["lab_p2_life"] = j => { var a = A(j); var s = Body(a); int v = Math.Clamp((int)j["life"], 1, s.NPC.lifeMax); s.NPC.life = v; if (s.Record != null) s.Record.CurrentHp = v; return new JObject { ["life"] = v, ["max"] = s.NPC.lifeMax }; };
		}
	}
}
