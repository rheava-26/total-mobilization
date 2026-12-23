using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Parity;
using Levy.Common.Officers;
using Levy.Common.Systems;
using Levy.Content.TileEntities;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands of the parity3 checks (agentlink_test.py e2e_parity2, the parity3 groups; tools/agents/PARITY_AUDIT.md): a real officer (a town NPC enrolled for the lab's stand-in commander, paid from a lab barracks, its avatar
	/// held at a tile), the officers' services read on the agent body and on an ordinary levy beside it with AGENTOFFICERS off and on, the Autonomy pulse and the combat AI's pick, the Nurse's quote, and a debuff put on the body.
	/// Inert without LEVY_AGENTLINK_LAB=1 (registered by AgentLinkLab only then).
	/// </summary>
	public sealed class AgentParity3Lab : ModSystem
	{
		/// <summary>Town NPCs this lab enrolled (NPC indices), and the tile each one's avatar is held at.</summary>
		private static readonly Dictionary<int, Vector2> _officers = new();

		private static Agent A(JObject j) => AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent " + (string)j["agent"]);
		private static SoldierNPC Body(Agent a) => a.Soldier ?? throw new ArgumentException("no body npc");
		/// <summary>The ordinary levy beside the agent (lab_p2_levies made it): the control of every A/B here.</summary>
		private static SoldierNPC Control(Agent a) => RosterSystem.Instance.ActiveBodies().Where(s => s != null && s.IsAlive && !s.AgentBodyOn && !s.OfficerMode && s.Record != null && s.Record.Name != null && s.Record.Name.StartsWith("Parity Levy"))
			.OrderBy(s => Vector2.DistanceSquared(s.NPC.Center, a.Soldier.NPC.Center)).FirstOrDefault();
		private static JObject Arms(Func<JObject> trial, Action<bool> set, bool was)
		{
			try { set(false); var off = trial(); set(true); var on = trial(); return new JObject { ["off"] = off, ["on"] = on }; }
			finally { set(was); }
		}

		public override void PreUpdateNPCs() => PinOfficers();

		/// <summary>Every lab officer's avatar put back at its tile (before the NPCs update, and again before each read: an officer far from its commander may have caught up to him in its own update).</summary>
		private static void PinOfficers()
		{
			if (_officers.Count == 0 || !AgentLinkLab.On) return;
			foreach (var kv in _officers)
			{
				NPC t = Main.npc[kv.Key];
				if (!t.active) continue;
				SoldierNPC av = OfficerSystem.Instance.AvatarOf(t);
				if (av == null || kv.Value == Vector2.Zero) continue;
				av.NPC.Bottom = kv.Value; av.NPC.velocity = Vector2.Zero;
			}
		}

		public static void Register()
		{
			_officers.Clear();
			// an officer: a town NPC of this type enrolled for the stand-in commander (no fee, no housing check), paid from a lab barracks with a full treasury; its avatar is held at (x, y) (feet). remove: every lab officer goes
			AgentAdmin.Extra["lab_p3_officer"] = j =>
			{
				if ((bool?)j["remove"] ?? false)
				{
					int gone = 0;
					foreach (int i in _officers.Keys.ToList())
					{
						NPC t = Main.npc[i]; var g = OfficerSystem.Data(t);
						if (g != null) { g.Enrolled = false; g.ResetRuntime(); }
						var av = OfficerSystem.Instance.AvatarOf(t); if (av != null) av.NPC.active = false;
						t.active = false; if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
						gone++;
					}
					_officers.Clear();
					return new JObject { ["removed"] = gone };
				}
				if (j["pin"] != null) { int w = (int)j["pin"]; _officers[w] = j["x"] == null ? Vector2.Zero : new Vector2((int)j["x"] * 16f + 8f, (int)j["y"] * 16f + 16f); return new JObject { ["pinned"] = w }; }
				int type = (int)j["type"], x = (int)j["x"], y = (int)j["y"];
				var cmd = AgentSp.Commander(); Player p = Main.player[Math.Max(0, cmd.Slot)];
				BarracksTE bar = SettlementSystem.Instance.NearestBarracks(new Vector2(x * 16f, y * 16f), 200);
				if (bar == null)
				{
					int bx = (int?)j["bx"] ?? x - 8, by = (int?)j["by"] ?? y;
					WorldGen.PlaceObject(bx, by, ModContent.TileType<global::Levy.Content.Tiles.BarracksTile>(), true, 0);
					bar = SettlementSystem.Instance.NearestBarracks(new Vector2(bx * 16f, by * 16f), 10);
					if (bar == null) { int id = ModContent.GetInstance<BarracksTE>().Place(bx - 1, by - 2); bar = TileEntity.ByID.TryGetValue(id, out var te) ? te as BarracksTE : null; }
					if (bar == null) return new JObject { ["error"] = "no barracks" };
				}
				bar.Treasury = Math.Max(bar.Treasury, 100_000_000L);
				int idx = NPC.NewNPC(new EntitySource_WorldEvent(), x * 16 + 8, y * 16 + 8, type);
				NPC n = Main.npc[idx]; n.homeless = true;
				var gd = OfficerSystem.Data(n) ?? throw new ArgumentException("no officer data on " + n.TypeName);
				gd.Enrolled = true; gd.Commander = p.name; gd.Slot = Math.Max(0, OfficerSystem.Instance.FreeSlot(p.name)); gd.BarX = bar.Position.X; gd.BarY = bar.Position.Y; gd.DaysUnpaid = 0; gd.ResetRuntime();
				n.netAlways = true; n.netUpdate = true;
				_officers[idx] = new Vector2(x * 16f + 8f, y * 16f + 16f);
				return new JObject { ["who"] = idx, ["name"] = n.TypeName, ["commander"] = p.name, ["barracks"] = new JArray(bar.Position.X, bar.Position.Y), ["treasury"] = bar.Treasury };
			};
			// the lab officers: town NPC, whether its avatar is on duty, where it is
			AgentAdmin.Extra["lab_p3_officers"] = j =>
			{
				var o = new JArray();
				foreach (var kv in _officers)
				{
					NPC t = Main.npc[kv.Key]; var av = OfficerSystem.Instance.AvatarOf(t);
					o.Add(new JObject { ["who"] = kv.Key, ["type"] = t.TypeName, ["active"] = t.active, ["avatar"] = av?.NPC.whoAmI ?? -1, ["on_duty"] = OfficerSystem.Instance.ActiveBodies.Any(b => b.TownNpc == t),
						["x"] = av == null ? -1 : (int)(av.NPC.Center.X / 16f), ["y"] = av == null ? -1 : (int)(av.NPC.Bottom.Y / 16f) });
				}
				return new JObject { ["officers"] = o, ["active_bodies"] = OfficerSystem.Instance.ActiveBodies.Count };
			};
			// AGENTOFFICERS, the passive services: the aim factor the officers in reach put on a shot, whether ammo is free, whether a Witch Doctor's venom covers the body; agent body and control, switch off then on
			AgentAdmin.Extra["lab_p3_support"] = j =>
			{
				PinOfficers();
				var a = A(j); var s = Body(a); var c = Control(a);
				JObject Read() => new JObject
				{
					["agent_aim"] = Math.Round(OfficerSupport.AimErrorFactor(s), 4), ["agent_free_ammo"] = OfficerSupport.AmmoIsFree(s),
					["control_aim"] = c == null ? -1 : Math.Round(OfficerSupport.AimErrorFactor(c), 4), ["control_free_ammo"] = c != null && OfficerSupport.AmmoIsFree(c),
					["venom_covers"] = global::Levy.Common.Venom.VenomSystem.Covers(s.NPC.Center), ["control"] = c != null,
				};
				if (OfficerSystem.Instance.ActiveBodies.Count == 0) return new JObject { ["on_duty_now"] = 0 }; // the stand-in commander is off line this tick: the caller asks again
				var res = Arms(Read, v => PlayerRules.NoOfficers = v, PlayerRules.NoOfficers);
				var diag = new JArray();
				foreach (var b in OfficerSystem.Instance.ActiveBodies)
				{
					var kit = b.Avatar?.OfficerDef?.Kit; int r = -1; float em = 1f; bool aim = kit != null && kit.AimSupport(out r, out em);
					diag.Add(new JObject { ["town"] = b.TownNpc.TypeName, ["alive"] = b.IsAlive, ["kit"] = kit?.GetType().Name ?? "", ["aim"] = aim, ["radius"] = r, ["mult"] = em, ["tiles_to_agent"] = Math.Round(Vector2.Distance(b.NPC.Center, s.NPC.Center) / 16f, 1), ["tiles_to_control"] = c == null ? -1 : Math.Round(Vector2.Distance(b.NPC.Center, c.NPC.Center) / 16f, 1) });
				}
				res["officers"] = diag; res["agent_at"] = new JArray((int)(s.NPC.Center.X / 16f), (int)(s.NPC.Center.Y / 16f)); res["on_duty_now"] = OfficerSystem.Instance.ActiveBodies.Count;
				return res;
			};
			// AGENTOFFICERS: the Guide's volley called from his avatar, with the agent body and the control both fighting and almost ready (cooldown 3); the cooldown after (0 = pulled forward)
			AgentAdmin.Extra["lab_p3_volley"] = j =>
			{
				PinOfficers();
				var a = A(j); var s = Body(a); var c = Control(a) ?? throw new ArgumentException("no control levy");
				var guide = OfficerSystem.Instance.ActiveBodies.FirstOrDefault(b => b.TownNpc.type == NPCID.Guide);
				if (guide == null) return new JObject { ["on_duty_now"] = 0 }; // the lab's stand-in commander is off line this tick (a dedicated server drops slot 0's active flag between hooks): the caller asks again
				JObject Trial()
				{
					var st = (s.State, c.State, s.AttackCooldown, c.AttackCooldown);
					try
					{
						s.State = SoldierState.Engage; c.State = SoldierState.Engage; s.AttackCooldown = 3; c.AttackCooldown = 3;
						int n = GuideKit.CallVolley(guide.NPC.Center);
						return new JObject { ["called"] = n, ["agent_cooldown"] = s.AttackCooldown, ["control_cooldown"] = c.AttackCooldown };
					}
					finally { s.State = st.Item1; c.State = st.Item2; }
				}
				var res2 = Arms(Trial, v => PlayerRules.NoOfficers = v, PlayerRules.NoOfficers); res2["on_duty_now"] = 1; return res2;
			};
			// AGENTOFFICERS: the Demolitionist's sappers armed from (the agent body's spot) with only the agent body fighting (target: a held NPC), then only the control; grenades thrown each time
			AgentAdmin.Extra["lab_p3_sappers"] = j =>
			{
				var a = A(j); var s = Body(a); var c = Control(a) ?? throw new ArgumentException("no control levy"); int target = (int)j["target"];
				int Throw(SoldierNPC who, SoldierNPC other)
				{
					var st = (who.State, other.State, who.TargetIndex);
					try { who.State = SoldierState.Engage; other.State = SoldierState.Idle; who.TargetIndex = target; return DemolitionistKit.ArmSappers(s.NPC.Center); }
					finally { who.State = st.Item1; other.State = st.Item2; who.TargetIndex = st.Item3; }
				}
				JObject Trial() => new JObject { ["agent_threw"] = Throw(s, c), ["control_threw"] = Throw(c, s) };
				try { return Arms(Trial, v => PlayerRules.NoOfficers = v, PlayerRules.NoOfficers); }
				finally { for (int i = 0; i < Main.maxProjectiles; i++) if (Main.projectile[i].active && Main.projectile[i].type == ProjectileID.Grenade) Main.projectile[i].Kill(); }
			};
			// AGENTOFFICERS: n hits booked for the agent body on a held NPC (the path every soldier hit takes), then n for the control: how many left venom on it (a Witch Doctor on duty within reach)
			AgentAdmin.Extra["lab_p3_venom"] = j =>
			{
				PinOfficers();
				var a = A(j); var s = Body(a); var c = Control(a) ?? throw new ArgumentException("no control levy"); NPC t = Main.npc[(int)j["target"]]; int n = (int?)j["n"] ?? 40;
				int vb = global::Levy.Common.Venom.VenomSystem.BuffType;
				int Hits(SoldierNPC who) { int k = 0; for (int i = 0; i < n; i++) { int b = t.FindBuffIndex(vb); if (b >= 0) t.DelBuff(b); global::Levy.Common.Targeting.LootCredit.OnSoldierHit(t, who, 1); if (t.HasBuff(vb)) k++; } int e = t.FindBuffIndex(vb); if (e >= 0) t.DelBuff(e); return k; }
				JObject Trial() => new JObject { ["agent_envenomed"] = Hits(s), ["control_envenomed"] = Hits(c), ["n"] = n };
				int duty = OfficerSystem.Instance.ActiveBodies.Count(b => b.TownNpc.type == NPCID.WitchDoctor);
				if (duty == 0) return new JObject { ["on_duty_now"] = 0 }; // the stand-in commander is off line this tick: the caller asks again
				var res = Arms(Trial, v => PlayerRules.NoOfficers = v, PlayerRules.NoOfficers); res["on_duty_now"] = duty; return res;
			};
			// AGENTOFFICERS: a marked NPC (the Dryad's and Tax Collector's shred) and a bullet tagged as the agent body's shot, then as the control's: the damage multiplier the game's hit hooks give it (NPCLoader.ModifyHitByProjectile)
			AgentAdmin.Extra["lab_p3_mark"] = j =>
			{
				var a = A(j); var s = Body(a); var c = Control(a) ?? throw new ArgumentException("no control levy"); NPC t = Main.npc[(int)j["target"]];
				global::Levy.Common.Mark.MarkSystem.Mark(t, 600);
				float Mult(SoldierNPC who)
				{
					int pi = Projectile.NewProjectile(new EntitySource_WorldEvent(), who.NPC.Center, Vector2.UnitX, ProjectileID.Bullet, 10, 0f, Main.myPlayer);
					var pr = Main.projectile[pi];
					try
					{
						var tag = pr.GetGlobalProjectile<global::Levy.Common.Globals.SoldierProjectileTag>(); tag.SoldierIndex = who.NPC.whoAmI; tag.CommanderIndex = who.CommanderIndex;
						var mods = new NPC.HitModifiers();
						NPCLoader.ModifyHitByProjectile(t, pr, ref mods);
						return mods.FinalDamage.ApplyTo(100f) / 100f;
					}
					finally { pr.active = false; }
				}
				JObject Trial() => new JObject { ["agent_mult"] = Math.Round(Mult(s), 4), ["control_mult"] = Math.Round(Mult(c), 4) };
				try { return Arms(Trial, v => PlayerRules.NoOfficers = v, PlayerRules.NoOfficers); }
				finally { global::Levy.Common.Mark.MarkSystem.Unmark(t); }
			};
			// AGENTAUTONOMY: the Guide to Autonomy read, one Autonomy pulse, then the combat AI's pick between a near NPC and a far one that hits hard (nearest first unless Autonomous); agent body and control, switch off then on
			AgentAdmin.Extra["lab_p3_autonomy"] = j =>
			{
				var a = A(j); var s = Body(a); var c = Control(a); int near = (int)j["near"], far = (int)j["far"];
				var gs = global::Levy.Common.Flavor.GuideSystem.Instance; bool studied = gs.Autonomy; int bt = ModContent.BuffType<global::Levy.Content.Buffs.AutonomousBuff>();
				void Clear(SoldierNPC b) { if (b == null) return; int k = b.NPC.FindBuffIndex(bt); if (k >= 0) b.NPC.DelBuff(k); }
				int Pick(SoldierNPC b) => b == null ? -2 : global::Levy.Common.Targeting.SoldierTargeting.PickTarget(b, 40f, useFocus: false, preferNearest: true, noLos: true);
				JObject Trial()
				{
					Clear(s); Clear(c);
					global::Levy.Common.Potions.AutonomySystem.Pulse();
					var o = new JObject
					{
						["agent_buff"] = s.NPC.HasBuff(bt), ["agent_autonomous"] = global::Levy.Common.Potions.AutonomySystem.IsAutonomous(s), ["agent_pick"] = Pick(s),
						["control_buff"] = c != null && c.NPC.HasBuff(bt), ["control_pick"] = Pick(c), ["near"] = near, ["far"] = far,
						["commander_spectator"] = global::Levy.Common.Potions.SpectatorPlayer.IsSpectator(s.Commander),
					};
					Clear(s); Clear(c);
					return o;
				}
				try { gs.Autonomy = true; return Arms(Trial, v => PlayerRules.NoAutonomy = v, PlayerRules.NoAutonomy); }
				finally { gs.Autonomy = studied; }
			};
			// AGENTSERVICES: the Nurse's quote for the body's wounds and debuffs, Levy's old rule and vanilla's (Main.GUIChatDrawInner), with the inputs; and the last prices the paid services took
			AgentAdmin.Extra["lab_p3_quote"] = j =>
			{
				var a = A(j); var ab = a.Body as global::Levy.Common.Agents.Body.AgentBody ?? throw new ArgumentException("no real body"); NPC nurse = Main.npc[(int)j["nurse"]];
				var q = global::Levy.Common.Agents.Body.ServiceAction.NurseQuote(ab, nurse);
				NPC b = ab.Npc.NPC; int missing = b.lifeMax - b.life; long old = missing; if (NPC.downedBoss1) old *= 2; if (NPC.downedBoss3) old *= 2; if (Main.hardMode) old *= 2;
				int removable = 0; var debuffs = new JArray();
				for (int i = 0; i < b.buffType.Length; i++) { int t = b.buffType[i]; if (t <= 0 || b.buffTime[i] <= 0 || !Main.debuff[t]) continue; debuffs.Add(Lang.GetBuffName(t)); if (b.buffTime[i] > 60 && !BuffID.Sets.NurseCannotRemoveDebuff[t]) removable++; }
				float adj = 1f; global::Levy.Common.Agents.Body.AgentFrame.Run(ab, null, null, 0, d => adj = (float)Main.ShopHelper.GetShoppingSettings(d, nurse).PriceAdjustment);
				int tier = NPC.downedGolemBoss ? 200 : NPC.downedPlantBoss ? 150 : NPC.downedMechBossAny ? 100 : Main.hardMode ? 60 : NPC.downedBoss3 || NPC.downedQueenBee ? 25 : NPC.downedBoss2 ? 10 : NPC.downedBoss1 ? 3 : 1;
				return new JObject
				{
					["vanilla"] = q.Price, ["levy"] = old, ["missing"] = missing, ["removable_debuffs"] = removable, ["debuffs"] = debuffs, ["tier"] = tier, ["expert"] = Main.expertMode, ["price_adjustment"] = Math.Round(adj, 4),
					["can_heal"] = q.CanHeal, ["last_nurse_price"] = global::Levy.Common.Agents.Body.ServiceAction.LastNursePrice, ["last_nurse_health"] = global::Levy.Common.Agents.Body.ServiceAction.LastNurseHealth, ["last_reforge_price"] = global::Levy.Common.Agents.Body.ServiceAction.LastReforgePrice,
				};
			};
			// the control levy (the first "Parity Levy" on the field): its life set to a fraction of its max with no potion sickness (frac), a fresh weapon (weapon), and what it and the agent body hold (read)
			AgentAdmin.Extra["lab_p3_hurt_control"] = j =>
			{
				SoldierNPC c = RosterSystem.Instance.ActiveBodies().FirstOrDefault(b => b != null && b.IsAlive && !b.AgentBodyOn && !b.OfficerMode && b.Record?.Name != null && b.Record.Name.StartsWith("Parity Levy")) ?? throw new ArgumentException("no control levy");
				if (j["weapon"] != null) { var w = new Item(); w.SetDefaults((int)j["weapon"]); c.Record.Gear.Weapon = w; c.NotifyGearChanged(); }
				if (j["frac"] != null) { c.NPC.life = Math.Max(1, (int)(c.NPC.lifeMax * (double)j["frac"])); c.Record.CurrentHp = c.NPC.life; c.PotionSickness = 0; c.NPC.netUpdate = true; }
				var o = new JObject { ["life"] = c.NPC.life, ["max"] = c.NPC.lifeMax, ["sickness"] = c.PotionSickness, ["weapon"] = c.Record.Gear.Weapon?.AffixName() ?? "" };
				if (j["agent"] != null) { var s = Body(A(j)); o["agent_weapon"] = s.Record.Gear.Weapon?.AffixName() ?? ""; }
				return o;
			};
			// a buff (or debuff) put on the body for some ticks (AGENTHITBY's damage over time; the Nurse's debuffs)
			AgentAdmin.Extra["lab_p3_buff"] = j => { var s = Body(A(j)); int t = (int)j["buff"]; if ((bool?)j["off"] ?? false) { int k = s.NPC.FindBuffIndex(t); if (k >= 0) s.NPC.DelBuff(k); } else { s.NPC.buffImmune[t] = false; s.NPC.AddBuff(t, (int?)j["ticks"] ?? 300); } return new JObject { ["has"] = s.NPC.HasBuff(t) }; };
			// AGENTARMORY: the weapons an Armory's reforge run would work on, with the agent body and the control served by it; whose hands they are in; switch off then on
			AgentAdmin.Extra["lab_p3_armory_reforge"] = j =>
			{
				var a = A(j); var s = Body(a); var c = Control(a) ?? throw new ArgumentException("no control levy"); int x = (int)j["x"], y = (int)j["y"];
				var arm = TileEntity.ByID.Values.OfType<global::Levy.Content.TileEntities.ArmoryTE>().FirstOrDefault(t => Math.Abs(t.Position.X - x) <= 6 && Math.Abs(t.Position.Y - y) <= 8) ?? throw new ArgumentException("no armory near");
				var was = global::Levy.Content.TileEntities.ArmoryTE.TestServed;
				try
				{
					global::Levy.Content.TileEntities.ArmoryTE.TestServed = new List<global::Levy.Common.Soldiers.SoldierRecord> { s.Record, c.Record };
					JObject Trial() { var l = arm.ReforgeCandidates(); return new JObject { ["agent_weapons"] = l.Count(k => k.Holder == s.Record), ["control_weapons"] = l.Count(k => k.Holder == c.Record) }; }
					return Arms(Trial, v => PlayerRules.NoArmoryPotions = v, PlayerRules.NoArmoryPotions);
				}
				finally { global::Levy.Content.TileEntities.ArmoryTE.TestServed = was; }
			};
		}
	}
}
