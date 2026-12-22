using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands of the overlap checks (agentlink_test.py e2e_overlap, tools/agents/OVERLAP_AUDIT.md): the census of which Levy system decided for an agent body while its agent led it, the run-time A/B switches of
	/// <see cref="AgentOverlap"/>, and the triggers each check needs (a kit, a rout, the Autonomous buff, the Old One's Army, a commander on a hook, an Armory). Inert without LEVY_AGENTLINK_LAB=1.
	/// </summary>
	public sealed class AgentOverlapLab : ModSystem
	{
		private static bool _ooa, _pin, _grapple; private static Vector2 _pinAt, _cmdWas; private static bool _cmdMoved;

		public static void Register()
		{
			_ooa = _pin = _grapple = false; _cmdMoved = false;
			AgentAdmin.Extra["lab_overlap"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent"); var s = a.Soldier;   // (no body: the census is gone with it; the rest still answers)
				var cen = new JObject();
				if (s?.OvCensus != null) for (int i = 0; i < AgentOverlap.CCount; i++) if (s.OvCensus[i] != 0) cen[AgentOverlap.CNames[i]] = s.OvCensus[i];
				var gave = new JObject(); foreach (var kv in AgentOverlap.Gave) gave[kv.Key] = kv.Value;
				var sw = new JObject(); foreach (var n in AgentOverlap.Names) sw[n] = AgentOverlap.Get(n);
				var o = new JObject { ["census"] = cen, ["gave"] = gave, ["switches"] = sw, ["has_body"] = a.Record?.HasBody ?? false };
				if (s != null) { o["state"] = s.State.ToString(); o["target"] = s.TargetIndex; o["x"] = Math.Round(s.NPC.Center.X / 16f, 1); o["y"] = Math.Round(s.NPC.Bottom.Y / 16f, 1); o["life"] = s.NPC.life; }
				if ((bool?)j["reset"] ?? false) { s?.OvReset(); AgentOverlap.Gave.Clear(); }
				return o;
			};
			AgentAdmin.Extra["lab_overlap_switch"] = j =>
			{
				if (j["name"] != null) AgentOverlap.Set(((string)j["name"]).ToUpperInvariant(), (bool?)j["on"] ?? true);
				var sw = new JObject(); foreach (var n in AgentOverlap.Names) sw[n] = AgentOverlap.Get(n);
				return sw;
			};
			// the body's fighting kit, set straight on its gear (weapon, ammo pouch, hook): 0 empties a slot, an omitted key leaves it
			AgentAdmin.Extra["lab_ov_kit"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var rec = a?.Record ?? throw new ArgumentException("no record"); var g = rec.Gear;
				void Put(int slot, int type, int stack)
				{
					var it = new Item(); if (type > 0) { it.SetDefaults(type); it.stack = Math.Max(1, stack); }
					g.Set(slot, it); g.SetLocked(slot, type > 0);
				}
				if (j["weapon"] != null) Put(SoldierGear.SlotWeapon, (int)j["weapon"], 1);
				if (j["ammo"] != null) Put(SoldierGear.SlotAmmo, (int)j["ammo"], (int?)j["ammo_n"] ?? 99);
				if (j["hook"] != null) Put(SoldierGear.SlotHook, (int)j["hook"], 1);
				rec.LoadoutLocked = true;
				var s = a.Soldier; if (s != null) { s.StatsDirty = true; s.UsingSidearm = false; }
				return new JObject { ["weapon"] = g.Weapon?.Name ?? "", ["ammo"] = g.Ammo == null || g.Ammo.IsAir ? "" : g.Ammo.Name + " x" + g.Ammo.stack, ["hook"] = g.Hook?.Name ?? "" };
			};
			// rout the body now (the lab's stand-in commander is a Spectator, whose levies are fear-immune: that is lifted until off)
			AgentAdmin.Extra["lab_rout"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier;
				bool on = (bool?)j["on"] ?? true;
				if (on) { if (s == null) throw new ArgumentException("no body"); global::Levy.Common.Fear.FearSystem.LabNoImmunity = true; bool ok = s.LabRout(); return new JObject { ["routed"] = ok, ["state"] = s.State.ToString() }; }
				global::Levy.Common.Fear.FearSystem.LabNoImmunity = false;
				if (s == null) return new JObject { ["state"] = "no body" };
				if (s.State == global::Levy.Common.SoldierState.Routed || s.State == global::Levy.Common.SoldierState.Shaken) s.Fear_Rally(false);
				if (s.Record != null) s.Record.Fear = 0f;
				return new JObject { ["state"] = s.State.ToString() };
			};
			// the Autonomous buff (a Spectator commander who read the Guide to Autonomy), and the body's life
			AgentAdmin.Extra["lab_autonomous"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var n = a?.Npc ?? throw new ArgumentException("no body npc");
				int bt = ModContent.BuffType<global::Levy.Content.Buffs.AutonomousBuff>();
				if ((bool?)j["on"] ?? true) n.AddBuff(bt, 60 * 600); else { int k = n.FindBuffIndex(bt); if (k >= 0) n.DelBuff(k); }
				if (j["life"] != null) n.life = Math.Clamp((int)j["life"], 1, n.lifeMax);
				return new JObject { ["autonomous"] = n.HasBuff(bt), ["life"] = n.life, ["max"] = n.lifeMax };
			};
			// the Old One's Army running (DD2Event.Ongoing held true each tick while on; the option "Old One's Army uses levy sentries" is on by default)
			AgentAdmin.Extra["lab_ooa"] = j =>
			{
				_ooa = (bool?)j["on"] ?? true;
				if (!_ooa) DD2Event.Ongoing = false; else DD2Event.Ongoing = true;
				return new JObject { ["ongoing"] = DD2Event.Ongoing, ["active"] = global::Levy.Common.Events.OldOnesArmySystem.Active };
			};
			// the stand-in commander (player 0): pinned at a tile (feet), optionally on a hook (grapCount held at 1); restore puts it back
			AgentAdmin.Extra["lab_commander"] = j =>
			{
				var p = Main.player[0];
				if ((bool?)j["restore"] ?? false)
				{
					_pin = _grapple = false;
					if (_cmdMoved) { p.position = _cmdWas; p.velocity = Vector2.Zero; _cmdMoved = false; }
					return new JObject { ["x"] = (int)(p.Center.X / 16f), ["y"] = (int)(p.Bottom.Y / 16f) };
				}
				if (!_cmdMoved) { _cmdWas = p.position; _cmdMoved = true; }
				_pinAt = new Vector2((int)j["x"] * 16f + 8f - p.width / 2f, (int)j["y"] * 16f - p.height);
				_pin = true; _grapple = (bool?)j["grapple"] ?? false;
				p.position = _pinAt; p.velocity = Vector2.Zero; if (_grapple) p.grapCount = 1;
				return new JObject { ["name"] = p.name, ["x"] = (int)(p.Center.X / 16f), ["y"] = (int)(p.Bottom.Y / 16f), ["grapple"] = _grapple };
			};
			// an NPC's contact damage set (0: harmless, so a boss's trial is about where it sends the body, not about its hits)
			AgentAdmin.Extra["lab_ov_npc"] = j =>
			{
				var m = Main.npc[(int)j["who"]];
				if (j["damage"] != null) { m.damage = m.defDamage = (int)j["damage"]; }
				return new JObject { ["active"] = m.active, ["name"] = m.TypeName, ["damage"] = m.damage, ["boss"] = m.boss, ["target"] = m.target, ["x"] = (int)(m.Center.X / 16f), ["y"] = (int)(m.Center.Y / 16f), ["life"] = m.life };
			};
			// the render cap ("Soldiers on screen") set, and ordinary levy bodies made (n) or taken out again (drop: the ids); returns the bodies on the field
			AgentAdmin.Extra["lab_ov_room"] = j =>
			{
				var roster = global::Levy.Common.Systems.RosterSystem.Instance; var cfg = global::Levy.Common.Config.LevyConfig.Get; int was = cfg.RenderCap;
				if (j["cap"] != null) cfg.RenderCap = (int)j["cap"];
				var made = new JArray();
				if (j["n"] != null) { var r = (JObject)AgentAdmin.LabCoopLevy(new JObject { ["n"] = (int)j["n"], ["name"] = "Room Levy" }); made = (JArray)r["levy_ids"]; }
				if (j["drop"] is JArray drop)
					foreach (var idt in drop)
					{
						var rec = roster.FindById((int)idt); if (rec == null) continue;
						if (rec.HasBody && Main.npc[rec.BodyIndex].ModNPC is SoldierNPC b) global::Levy.Common.Systems.RosterSystem.RetireBody(b);
						rec.BodyIndex = -1; roster.Regulars.Remove(rec);
					}
				return new JObject { ["cap_was"] = was, ["cap"] = cfg.RenderCap, ["bodies"] = roster.ActiveBodyCount, ["made"] = made };
			};
			// a card's Reserve on the agent's record, as the Barracks panel sends it for one levy (Stand down all asks the same of every levy); unreserve puts the record back on duty with a body
			AgentAdmin.Extra["lab_ov_reserve"] = j =>
			{
				var roster = global::Levy.Common.Systems.RosterSystem.Instance;
				var a = AgentRegistry.ById((string)j["agent"]); var rec = a?.Record ?? throw new ArgumentException("no record");
				if ((bool?)j["unreserve"] ?? false)
				{
					if (rec.Reserve) { rec.Reserve = false; rec.StoodDown = false; rec.Order = SoldierOrder.Hold; }
					if (!rec.HasBody) { rec.Dead = false; rec.CurrentHp = rec.MaxHp; roster.SpawnBody(rec, new Vector2(Main.spawnTileX * 16f + 8f, Main.spawnTileY * 16f)); }
					return new JObject { ["reserve"] = rec.Reserve, ["has_body"] = rec.HasBody };
				}
				bool done = roster.Demobilize(rec);
				return new JObject { ["demobilized"] = done, ["reserve"] = rec.Reserve, ["has_body"] = rec.HasBody };
			};
			// an Armory (tile and entity) on the floor at (x, y feet); remove takes every Armory entity within 4 tiles of it away again
			AgentAdmin.Extra["lab_ov_armory"] = j =>
			{
				int x = (int)j["x"], y = (int)j["y"];
				var arms = TileEntity.ByID.Values.OfType<global::Levy.Content.TileEntities.ArmoryTE>().Where(t => Math.Abs(t.Position.X - x) <= 4 && Math.Abs(t.Position.Y - y) <= 6).ToList();
				if ((bool?)j["remove"] ?? false)
				{
					foreach (var t in arms) { t.Kill(t.Position.X, t.Position.Y); }
					int at = ModContent.TileType<global::Levy.Content.Tiles.ArmoryTile>();
					for (int xx = x - 4; xx <= x + 6; xx++) for (int yy = y - 6; yy <= y; yy++) { Tile tt = Main.tile[xx, yy]; if (tt.HasTile && tt.TileType == at) { tt.HasTile = false; } }
					return new JObject { ["removed"] = arms.Count };
				}
				int armType = ModContent.TileType<global::Levy.Content.Tiles.ArmoryTile>();
				WorldGen.PlaceObject(x + 1, y, armType, true, 0);
				if (!arms.Any()) { try { ModContent.GetInstance<global::Levy.Content.TileEntities.ArmoryTE>().Place(x, y - 2); } catch (Exception e) { return new JObject { ["error"] = e.Message }; } }
				var near = global::Levy.Common.Systems.SettlementSystem.Instance.NearestArmory(new Vector2(x * 16f, y * 16f), 10);
				return new JObject { ["armory"] = near != null, ["at"] = near == null ? null : new JArray(near.Position.X, near.Position.Y) };
			};
		}

		public override void PreUpdateNPCs()
		{
			if (!AgentLinkLab.On) return;
			if (_ooa) DD2Event.Ongoing = true;
			if (_pin) { var p = Main.player[0]; p.position = _pinAt; p.velocity = Vector2.Zero; if (_grapple) p.grapCount = 1; }
		}

		public override void PostUpdateTime() { if (AgentLinkLab.On && _ooa) DD2Event.Ongoing = true; }
	}
}
