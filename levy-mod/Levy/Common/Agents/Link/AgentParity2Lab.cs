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
		/// <summary>The watched body's life drops (lab_p2_watch): tick and amount.</summary>
		private static readonly List<(uint Tick, int Dmg)> _drops = new(); private static int _watchLevy = -1, _watchLife = -1;
		/// <summary>Per-tick trace of the watched body (lab_p2_watch trace=n): where it is and what the collision step said.</summary>
		private static readonly List<string> _trace = new(); private static int _traceLeft;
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

		public override void PostUpdateNPCs()
		{
			if (_watchLevy < 0 || !AgentLinkLab.On) return;
			var rec = RosterSystem.Instance?.FindById(_watchLevy);
			if (rec == null || !rec.HasBody || !(Main.npc[rec.BodyIndex].ModNPC is SoldierNPC b)) { _watchLife = -1; return; }
			int life = b.NPC.life;
			if (_watchLife >= 0 && life < _watchLife) lock (_drops) { _drops.Add((Main.GameUpdateCount, _watchLife - life)); if (_drops.Count > 600) _drops.RemoveAt(0); }
			_watchLife = life;
			if (_traceLeft > 0) { _traceLeft--; var n = b.NPC; lock (_trace) _trace.Add($"{Main.GameUpdateCount} pos {n.position.X:0},{n.position.Y:0} bottom {n.Bottom.Y / 16f:0.00} lavaWet {n.lavaWet} wet {n.wet} noTileCollide {n.noTileCollide} lavaImmune {n.lavaImmune} life {n.life} immune255 {n.immune[255]} active {n.active}"); }
		}

		public static void Register()
		{
			_made.Clear(); _pinLevy = -1; _watchLevy = -1; lock (_drops) _drops.Clear();
			// the body held at a tile (feet), or let go (off)
			AgentAdmin.Extra["lab_p2_pin"] = j =>
			{
				if ((bool?)j["off"] ?? false) { _pinLevy = -1; return new JObject { ["pinned"] = false }; }
				_pinFeet = new Vector2((int)j["x"] * 16f + 8f, (int)j["y"] * 16f + 16f);
				SoldierNPC s;
				if (j["levy"] != null) { _pinLevy = (int)j["levy"]; var rec = RosterSystem.Instance?.FindById(_pinLevy); s = rec != null && rec.HasBody ? Main.npc[rec.BodyIndex].ModNPC as SoldierNPC : null; }   // an ordinary levy this lab made (levymove)
				else { var a = A(j); _pinLevy = a.LevyId; s = a.Soldier; }
				if (s != null) { s.NPC.Bottom = _pinFeet; s.NPC.velocity = Vector2.Zero; }
				return new JObject { ["pinned"] = true, ["x"] = (int)j["x"], ["y"] = (int)j["y"] };
			};
			// LEVYDODGE (levymove): the dodge counters (ordinary levies' Black Belt and Brain of Confusion dodges, the confusions after a hit) and an ordinary levy's hits taken
			AgentAdmin.Extra["lab_p2_levy_counts"] = j =>
			{
				var o = new JObject { ["belt"] = SoldierNPC.LevyBeltDodges, ["brain"] = SoldierNPC.LevyBrainDodges, ["confusions"] = SoldierNPC.BrainConfusions, ["switch"] = SoldierNPC.LevyDodgesOn };
				if (j["levy"] != null) { var rec = RosterSystem.Instance?.FindById((int)j["levy"]); if (rec != null && rec.HasBody && Main.npc[rec.BodyIndex].ModNPC is SoldierNPC s) { if ((bool?)j["heal"] ?? false) { s.NPC.life = s.NPC.lifeMax; rec.CurrentHp = s.NPC.life; } o["hits"] = s.HitsTaken; o["life"] = s.NPC.life; o["life_max"] = s.NPC.lifeMax; } }
				if (j["set"] != null) SoldierNPC.LevyDodgesOn = (bool)j["set"];
				return o;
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
				var defs = new JObject(); foreach (var n in PlayerRules.Names) defs[n] = PlayerRules.DefaultOn(n); o["defaults"] = defs;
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
			// ---- a life log: every drop of the watched body's life, by tick (the i-frame, lava and drowning checks read the gaps and the amounts)
			AgentAdmin.Extra["lab_p2_watch"] = j =>
			{
				var a = A(j);
				if ((bool?)j["read"] ?? false) { var o = new JArray(); lock (_drops) foreach (var d in _drops) o.Add(new JArray(d.Tick, d.Dmg)); var tr = new JArray(); lock (_trace) foreach (var t in _trace) tr.Add(t); return new JObject { ["drops"] = o, ["watching"] = _watchLevy >= 0, ["trace"] = tr }; }
				lock (_drops) _drops.Clear(); lock (_trace) _trace.Clear(); _traceLeft = (int?)j["trace"] ?? 0;
				_watchLevy = (bool?)j["off"] ?? false ? -1 : a.LevyId; _watchLife = -1;
				return new JObject { ["watching"] = _watchLevy >= 0 };
			};
			// the body's max life (life crystals and fruit on the record) and its fight numbers
			AgentAdmin.Extra["lab_p2_body"] = j =>
			{
				var a = A(j); var rec = a.Record ?? throw new ArgumentException("no record"); var s = a.Soldier;
				if (j["crystals"] != null) { rec.LifeCrystals = (int)j["crystals"]; rec.LifeFruit = (int?)j["fruit"] ?? 0; if (s != null) s.StatsDirty = true; }
				if (j["mana_crystals"] != null) { rec.ManaCrystals = (int)j["mana_crystals"]; rec.InvalidateGearMana(); if (s != null) s.StatsDirty = true; }
				var o = new JObject { ["max_hp"] = rec.MaxHp, ["max_mana"] = rec.MaxMana, ["mana"] = rec.Mana, ["dead"] = rec.Dead, ["respawn_timer"] = rec.RespawnTimer, ["has_body"] = rec.HasBody };
				if (s != null)
				{
					o["life"] = s.NPC.life; o["life_max"] = s.NPC.lifeMax; o["immune"] = s.ImmuneTime; o["lava_cd"] = s.SlotImmune[ImmunityCooldownID.Lava]; o["drown_hits"] = s.DrownHits; o["drown_damage"] = s.DrownDamageTotal; o["breath"] = s.BreathNow; o["breath_max"] = s.Dummy?.breathMax ?? 0;
					var buffs = new JObject(); for (int i = 0; i < NPC.maxBuffs; i++) if (s.NPC.buffType[i] > 0 && s.NPC.buffTime[i] > 0) buffs[Lang.GetBuffName(s.NPC.buffType[i])] = s.NPC.buffTime[i];
					o["buffs"] = buffs; o["stations"] = (int)s.Stations; o["fear"] = rec.Fear; o["state"] = s.State.ToString(); o["dmg_mult"] = Math.Round(s.DamageMultiplier, 3); o["potion_sickness"] = s.PotionSickness;
					o["lava_wet"] = s.NPC.lavaWet; o["wet"] = s.NPC.wet; o["x"] = (int)(s.NPC.Center.X / 16f); o["y"] = (int)(s.NPC.Bottom.Y / 16f);
				}
				return o;
			};
			// AGENTIFRAMES: the post-hit window the body's own code gives (a 10-damage hit and a 1-damage hit), switch off and on, with what it wears now (a Cross Necklace doubles it)
			AgentAdmin.Extra["lab_p2_iframes"] = j =>
			{
				var s = Body(A(j)); bool was = PlayerRules.FullIFrames;
				try
				{
					PlayerRules.FullIFrames = false; int off10 = s.HitImmuneTicks(10), off1 = s.HitImmuneTicks(1);
					PlayerRules.FullIFrames = true; int on10 = s.HitImmuneTicks(10), on1 = s.HitImmuneTicks(1);
					return new JObject { ["off"] = new JArray(off10, off1), ["on"] = new JArray(on10, on1), ["long_invince"] = s.Dummy?.longInvince ?? false };
				}
				finally { PlayerRules.FullIFrames = was; }
			};
			// AGENTRESPAWN + AGENTDEATHDROP: the body's bag gets exactly these coins (and a Large Ruby), the game mode is set for the death, the body dies; what the bag kept, what fell, and the respawn wait
			AgentAdmin.Extra["lab_p2_die"] = j =>
			{
				var a = A(j); var rec = a.Record ?? throw new ArgumentException("no record"); var s = Body(a); var ab = a.Body as global::Levy.Common.Agents.Body.AgentBody ?? throw new ArgumentException("no real body");
				var inv = ab.Inv; int[] coins = ((JArray)j["coins"] ?? new JArray(1, 3, 5, 7)).Select(t => (int)t).ToArray();
				for (int i = 0; i < inv.Inventory.Length; i++) if (!inv.Inventory[i].IsAir && (inv.Inventory[i].IsACoin || inv.Inventory[i].type == ItemID.LargeRuby)) inv.Inventory[i] = new Item();
				int[] types = { ItemID.PlatinumCoin, ItemID.GoldCoin, ItemID.SilverCoin, ItemID.CopperCoin };
				for (int k = 0; k < 4; k++) if (coins[k] > 0) { var c = new Item(); c.SetDefaults(types[k]); c.stack = coins[k]; inv.Inventory[global::Levy.Common.Agents.Body.AgentInventory.CoinStart + k] = c; }
				if ((bool?)j["gem"] ?? true) { var g = new Item(); g.SetDefaults(ItemID.LargeRuby); inv.AddToBag(g); }
				var before = new HashSet<int>(); for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active) before.Add(i);
				int mode = (int?)j["mode"] ?? -1; int gm = Main.GameMode;
				try { if (mode >= 0) Main.GameMode = mode; s.NPC.StrikeInstantKill(); }
				finally { Main.GameMode = gm; }
				var fell = new JObject(); for (int i = 0; i < Main.maxItems; i++) { var it = Main.item[i]; if (!it.active || before.Contains(i)) continue; string k = it.Name; fell[k] = ((int?)fell[k] ?? 0) + it.stack; }
				var kept = new JObject(); foreach (var it in inv.Inventory) if (!it.IsAir && (it.IsACoin || it.type == ItemID.LargeRuby)) { string k = it.Name; kept[k] = ((int?)kept[k] ?? 0) + it.stack; }
				return new JObject { ["fell"] = fell, ["kept"] = kept, ["respawn_timer"] = rec.RespawnTimer, ["dead"] = rec.Dead, ["mode"] = mode < 0 ? gm : mode };
			};
			// AGENTDROWN: the dummy's breath set (the meter empties in 23 s under water; the check starts it near empty)
			AgentAdmin.Extra["lab_p2_breath"] = j => { var s = Body(A(j)); if (s.Dummy == null) throw new ArgumentException("no dummy"); s.Dummy.breath = (int)j["breath"]; return new JObject { ["breath"] = s.Dummy.breath, ["max"] = s.Dummy.breathMax }; };
			// AGENTARMORY: potions in an Armory's first issue slot (the restorative slot) near (x, y)
			AgentAdmin.Extra["lab_p2_armory_stock"] = j =>
			{
				int x = (int)j["x"], y = (int)j["y"];
				var arm = Terraria.DataStructures.TileEntity.ByID.Values.OfType<global::Levy.Content.TileEntities.ArmoryTE>().FirstOrDefault(t => Math.Abs(t.Position.X - x) <= 6 && Math.Abs(t.Position.Y - y) <= 8) ?? throw new ArgumentException("no armory near");
				var it = new Item(); it.SetDefaults((int?)j["item"] ?? ItemID.LesserHealingPotion); it.stack = (int?)j["count"] ?? 10; arm.IssuePotions[0] = it;
				return new JObject { ["slot0"] = it.Name + " x" + it.stack };
			};
			AgentAdmin.Extra["lab_p2_armory_left"] = j =>
			{
				int x = (int)j["x"], y = (int)j["y"];
				var arm = Terraria.DataStructures.TileEntity.ByID.Values.OfType<global::Levy.Content.TileEntities.ArmoryTE>().FirstOrDefault(t => Math.Abs(t.Position.X - x) <= 6 && Math.Abs(t.Position.Y - y) <= 8);
				return new JObject { ["slot0"] = arm == null || arm.IssuePotions[0] == null || arm.IssuePotions[0].IsAir ? 0 : arm.IssuePotions[0].stack };
			};
			// AGENTSTATIONS: the stand-in commander (player 0) gets a station's buff (Clairvoyance from a Crystal Ball) as a player who used it; the body's stats are asked to refresh
			AgentAdmin.Extra["lab_p2_cmd_buff"] = j =>
			{
				var p = Main.player[0]; int b = (int?)j["buff"] ?? BuffID.Clairvoyance;
				if ((bool?)j["off"] ?? false) { int k = p.FindBuffIndex(b); if (k >= 0) p.DelBuff(k); } else p.AddBuff(b, 60 * 60 * 10);
				foreach (var ag in AgentRegistry.Snapshot()) { var s = ag.Soldier; if (s != null) s.StatsDirty = true; }
				foreach (int id in _made) { var r = RosterSystem.Instance.FindById(id); if (r != null && r.HasBody && Main.npc[r.BodyIndex].ModNPC is SoldierNPC b2) b2.StatsDirty = true; }
				return new JObject { ["has"] = p.HasBuff(b), ["flag_for_commander"] = (int)StationBuffSystem.CommanderFlags(p) };
			};
			// AGENTARMYBUFFS: an officer's Morale aura pulse and a round of Barracks Ale served by the commander, at the body, switch off then on; a levy this lab made beside it is the control
			AgentAdmin.Extra["lab_p2_armybuffs"] = j =>
			{
				var s = Body(A(j)); bool was = PlayerRules.NoArmyBuffs;
				SoldierNPC ctl = _made.Select(id => RosterSystem.Instance.FindById(id)).Where(r => r != null && r.HasBody).Select(r => Main.npc[r.BodyIndex].ModNPC as SoldierNPC).FirstOrDefault(b => b != null);
				int morale = ModContent.BuffType<global::Levy.Content.Buffs.MoraleBuff>(), ale = ModContent.BuffType<global::Levy.Content.Buffs.AleBuff>();
				void Clear(SoldierNPC b) { if (b == null) return; foreach (int t in new[] { morale, ale }) { int k = b.NPC.FindBuffIndex(t); if (k >= 0) b.NPC.DelBuff(k); } }
				JObject Arm(bool on)
				{
					PlayerRules.NoArmyBuffs = on; Clear(s); Clear(ctl);
					global::Levy.Common.Officers.AuraKit.Pulse(s.NPC.Center, new[] { morale }, 20, 600, false);
					string cmd = s.Record.CommanderName; global::Levy.Content.Buffs.DrinkBuffs.Serve(s.NPC.Center, 0, cmd);
					var o = new JObject { ["agent_morale"] = s.NPC.HasBuff(morale), ["agent_ale"] = s.NPC.HasBuff(ale), ["control_morale"] = ctl != null && ctl.NPC.HasBuff(morale), ["control_ale"] = ctl != null && ctl.NPC.HasBuff(ale), ["control_commander_same"] = ctl != null && ctl.Record.CommanderName == cmd };
					Clear(s); Clear(ctl); return o;
				}
				try { return new JObject { ["off"] = Arm(false), ["on"] = Arm(true) }; }
				finally { PlayerRules.NoArmyBuffs = was; }
			};
			// AGENTFEAR: the stand-in commander counts as no Spectator; fear of 80 is put on the body (and on a control levy) through the meter's own setter; read at once and after the fear step has run (second call)
			AgentAdmin.Extra["lab_p2_fear"] = j =>
			{
				var s = Body(A(j));
				SoldierNPC ctl = _made.Select(id => RosterSystem.Instance.FindById(id)).Where(r => r != null && r.HasBody).Select(r => Main.npc[r.BodyIndex].ModNPC as SoldierNPC).FirstOrDefault(b => b != null);
				if ((bool?)j["end"] ?? false)
				{
					global::Levy.Common.Fear.FearSystem.LabNoSpectator = false;
					foreach (var b in new[] { s, ctl }) if (b != null) { if (b.State == SoldierState.Shaken || b.State == SoldierState.Routed) b.Fear_Rally(false); if (b.Record != null) b.Record.Fear = 0f; }
					return new JObject { ["state"] = s.State.ToString() };
				}
				if ((bool?)j["set"] ?? false) { global::Levy.Common.Fear.FearSystem.LabNoSpectator = true; s.Fear = (float)((double?)j["fear"] ?? 80); if (ctl != null) ctl.Fear = (float)((double?)j["fear"] ?? 80); }
				return new JObject { ["fear"] = s.Record.Fear, ["state"] = s.State.ToString(), ["control_fear"] = ctl?.Record?.Fear ?? -1, ["control_state"] = ctl?.State.ToString() ?? "" };
			};
			// AGENTDMGSETTING: the "Soldier damage" setting at 2, switch off then on: the agent body's damage multiplier and a control levy's
			AgentAdmin.Extra["lab_p2_dmgmult"] = j =>
			{
				var s = Body(A(j)); var cfg = global::Levy.Common.Config.LevyConfig.Get; float was = cfg.SoldierDamageMultiplier; bool sw = PlayerRules.NoDamageSetting;
				SoldierNPC ctl = _made.Select(id => RosterSystem.Instance.FindById(id)).Where(r => r != null && r.HasBody).Select(r => Main.npc[r.BodyIndex].ModNPC as SoldierNPC).FirstOrDefault(b => b != null);
				try
				{
					cfg.SoldierDamageMultiplier = (float)((double?)j["setting"] ?? 2.0);
					PlayerRules.NoDamageSetting = false; float off = s.DamageMultiplier, offC = ctl?.DamageMultiplier ?? -1;
					PlayerRules.NoDamageSetting = true; float on = s.DamageMultiplier, onC = ctl?.DamageMultiplier ?? -1;
					return new JObject { ["off"] = off, ["on"] = on, ["control_off"] = offC, ["control_on"] = onC };
				}
				finally { cfg.SoldierDamageMultiplier = was; PlayerRules.NoDamageSetting = sw; }
			};
			// an NPC's numbers (defense, life, damage)
			AgentAdmin.Extra["lab_p2_npc"] = j =>
			{
				var m = Main.npc[(int)j["who"]];
				if (j["defense"] != null) m.defense = m.defDefense = (int)j["defense"];
				if (j["life"] != null) m.lifeMax = m.life = (int)j["life"];
				if (j["damage"] != null) m.damage = m.defDamage = (int)j["damage"];
				return new JObject { ["active"] = m.active, ["life"] = m.life, ["defense"] = m.defense, ["damage"] = m.damage };
			};
			// AGENTWHIP: the hits the body's own attacks landed (from the fight watch's ledger) since the tick given
			AgentAdmin.Extra["lab_p2_dealt"] = j => { var a = A(j); return new JArray(AgentFightWatch.DealtSince(a.LevyId, (uint)((long?)j["since"] ?? 0)).Select(d => (JToken)new JArray(d.Tick, d.Dmg))); };
			// AGENTDODGE: the hit sequence the body takes a contact hit through, run n times against an attacker (no strike lands), switch off and on: the dodges it rolled; the Brain of Confusion's cooldown buff is cleared between tries (clear=true)
			AgentAdmin.Extra["lab_p2_dodge"] = j =>
			{
				var s = Body(A(j)); var npc = Main.npc[(int)j["who"]]; int n = (int?)j["n"] ?? 200; bool clear = (bool?)j["clear"] ?? true; bool was = PlayerRules.Dodges;
				int Run(bool on)
				{
					PlayerRules.Dodges = on; int dodged = 0;
					for (int k = 0; k < n; k++)
					{
						if (clear) { int bi = s.NPC.FindBuffIndex(BuffID.BrainOfConfusionBuff); if (bi >= 0) s.NPC.DelBuff(bi); }
						int imm = s.ImmuneTime, all = s.AllImmune;
						var r = s.PlayerSequence(npc, null, 20, 1, -1);
						if (r.Ran && r.Dodged) dodged++;
						s.ImmuneTime = imm; s.AllImmune = all;
					}
					return dodged;
				}
				try
				{
					long b0 = SoldierNPC.AgentBeltDodges, c0 = SoldierNPC.AgentBrainDodges;
					int off = Run(false), on = Run(true);
					return new JObject { ["n"] = n, ["off"] = off, ["on"] = on, ["belt"] = SoldierNPC.AgentBeltDodges - b0, ["brain"] = SoldierNPC.AgentBrainDodges - c0, ["black_belt"] = s.Dummy?.blackBelt ?? false, ["brain_item"] = s.Dummy?.brainOfConfusionItem?.Name ?? "", ["long_invince"] = s.Dummy?.longInvince ?? false };
				}
				finally { PlayerRules.Dodges = was; int bi = s.NPC.FindBuffIndex(BuffID.BrainOfConfusionBuff); if (bi >= 0) s.NPC.DelBuff(bi); }
			};
			// LEVYDODGE (levymove, Eve 12-23 "Dodge accessories should work for levies"): an ordinary levy this lab made (lab_p2_levies) in the given gear (acc: accessory ids, slot 0 up; boots; armor: head, body, legs; grade Champion so five
			// accessories are worn): the hit sequence its contact hits take, run n times against an attacker with the switch off and on (path=roll: the rolls a fall or a spike takes instead), the dodges counted and the window after the
			// first one; holy: the Hallowed dodge made ready and taken once in each arm (its window); crit: the dummy's crit chance and summon damage without and with Cerebral Mindtrick (buff 321); confuse: k slimes beside the levy,
			// the Brain of Confusion's hurt step run n times in each arm, the slimes confused counted. The switch goes back to what it was; the slimes are removed.
			AgentAdmin.Extra["lab_p2_levy_dodge"] = j =>
			{
				var roster = RosterSystem.Instance; int id = (int?)j["levy"] ?? (_made.Count > 0 ? _made[0] : -1);
				var rec = roster.FindById(id) ?? throw new ArgumentException("no levy " + id);
				if (!rec.HasBody || Main.npc[rec.BodyIndex].ModNPC is not SoldierNPC s) throw new ArgumentException("no body");
				if (s.AgentBodyOn) throw new ArgumentException("levy " + id + " is an agent body");
				Item Mk(int t) { var it = new Item(); if (t > 0) it.SetDefaults(t); return it; }
				rec.LoadoutLocked = true; rec.Grade = Grade.Champion;
				if (j["acc"] is JArray acc) for (int i = 0; i < rec.Gear.Accessories.Length; i++) rec.Gear.Accessories[i] = Mk(i < acc.Count ? (int)acc[i] : 0);
				if (j["boots"] != null) rec.Gear.Boots = Mk((int)j["boots"]);
				if (j["armor"] is JArray ar && ar.Count >= 3) { rec.Gear.Head = Mk((int)ar[0]); rec.Gear.Body = Mk((int)ar[1]); rec.Gear.Legs = Mk((int)ar[2]); }
				rec.InvalidateGearMana(); s.RefreshStats();
				bool was = SoldierNPC.LevyDodgesOn; int n = (int?)j["n"] ?? 300; bool clear = (bool?)j["clear"] ?? true; string path = (string)j["path"] ?? "seq";
				void DelBrainBuff() { int bi = s.NPC.FindBuffIndex(BuffID.BrainOfConfusionBuff); if (bi >= 0) s.NPC.DelBuff(bi); }
				var o = new JObject { ["levy"] = id, ["black_belt"] = s.Dummy?.blackBelt ?? false, ["brain_item"] = s.Dummy?.brainOfConfusionItem?.Name ?? "", ["long_invince"] = s.Dummy?.longInvince ?? false, ["on_hit_dodge"] = s.Dummy?.onHitDodge ?? false, ["slots"] = rec.AccessorySlots };
				var spawned = new List<int>();
				try
				{
					if (j["who"] != null)
					{
						var npc = Main.npc[(int)j["who"]];
						int window = -1;
						int Run(bool on)
						{
							SoldierNPC.LevyDodgesOn = on; int dodged = 0;
							for (int k = 0; k < n; k++)
							{
								if (clear) DelBrainBuff();
								int imm = s.ImmuneTime, all = s.AllImmune; s.ImmuneTime = 0; s.AllImmune = 0;
								bool dg;
								if (path == "roll") dg = s.TryPlayerDodgeRoll();
								else { var r = s.PlayerSequence(npc, null, 20, 1, -1); dg = r.Ran && r.Dodged; }
								if (dg) { dodged++; if (on && window < 0) window = s.AllImmune; }
								s.ImmuneTime = imm; s.AllImmune = all;
							}
							return dodged;
						}
						long b0 = SoldierNPC.LevyBeltDodges, c0 = SoldierNPC.LevyBrainDodges, a0 = SoldierNPC.AgentBeltDodges + SoldierNPC.AgentBrainDodges;
						int off = Run(false), onN = Run(true);
						o["n"] = n; o["path"] = path; o["off"] = off; o["on"] = onN; o["window"] = window;
						o["belt"] = SoldierNPC.LevyBeltDodges - b0; o["brain"] = SoldierNPC.LevyBrainDodges - c0; o["agent_counted"] = SoldierNPC.AgentBeltDodges + SoldierNPC.AgentBrainDodges - a0;
						o["brain_buff_after"] = s.NPC.HasBuff(BuffID.BrainOfConfusionBuff);
						DelBrainBuff();
					}
					if ((bool?)j["holy"] ?? false)
					{
						int Holy(bool on)
						{
							SoldierNPC.LevyDodgesOn = on; s.LabHolyReady();
							int imm = s.ImmuneTime, all = s.AllImmune; s.ImmuneTime = 0; s.AllImmune = 0;
							bool dg = s.TryShadowDodge(); int w = dg ? s.AllImmune : -1;
							s.ImmuneTime = imm; s.AllImmune = all;
							return w;
						}
						o["holy_off"] = Holy(false); o["holy_on"] = Holy(true);
					}
					if ((bool?)j["crit"] ?? false)
					{
						SoldierNPC.LevyDodgesOn = true;
						DelBrainBuff(); s.RefreshStats(); float c0 = s.Dummy.GetCritChance(DamageClass.Generic), m0 = s.Dummy.GetDamage(DamageClass.Summon).Additive;
						s.NPC.buffImmune[BuffID.BrainOfConfusionBuff] = false; s.NPC.AddBuff(BuffID.BrainOfConfusionBuff, 240); s.RefreshStats();
						float c1 = s.Dummy.GetCritChance(DamageClass.Generic), m1 = s.Dummy.GetDamage(DamageClass.Summon).Additive;
						DelBrainBuff(); s.RefreshStats();
						o["crit_without"] = c0; o["crit_with"] = c1; o["summon_without"] = m0; o["summon_with"] = m1;
					}
					if (j["confuse"] != null)
					{
						int k = (int)j["confuse"];
						for (int i = 0; i < k; i++)
						{
							int w = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)s.NPC.Center.X + (i % 2 == 0 ? 1 : -1) * (48 + 16 * (i / 2)), (int)s.NPC.Center.Y, NPCID.BlueSlime);
							if (w >= 0 && w < Main.maxNPCs) { spawned.Add(w); Main.npc[w].SpawnedFromStatue = true; Main.npc[w].buffImmune[BuffID.Confused] = false; }
						}
						int Confuse(bool on)
						{
							SoldierNPC.LevyDodgesOn = on; int got = 0;
							for (int t = 0; t < n; t++)
							{
								foreach (int w in spawned) { int bi = Main.npc[w].FindBuffIndex(BuffID.Confused); if (bi >= 0) Main.npc[w].DelBuff(bi); }
								s.LabBrainOnHurt(20);
								foreach (int w in spawned) if (Main.npc[w].active && Main.npc[w].HasBuff(BuffID.Confused)) got++;
							}
							return got;
						}
						long q0 = SoldierNPC.BrainConfusions;
						o["confuse_n"] = n; o["confuse_slimes"] = spawned.Count; o["confused_off"] = Confuse(false); o["confused_on"] = Confuse(true); o["confusions_counted"] = SoldierNPC.BrainConfusions - q0;
					}
				}
				finally
				{
					SoldierNPC.LevyDodgesOn = was; DelBrainBuff();
					foreach (int w in spawned) { Main.npc[w].active = false; Main.npc[w].netUpdate = true; }
				}
				return o;
			};
			// AGENTMANA: the pool set (mana now, and max through mana crystals); and the reference: a fresh Player's own UpdateManaRegen run for the same ticks from the same start (the delay a spend from full gives), standing still
			AgentAdmin.Extra["lab_p2_mana"] = j =>
			{
				var a = A(j); var rec = a.Record ?? throw new ArgumentException("no record"); var s = a.Soldier;
				if (j["mana"] != null) rec.Mana = Math.Clamp((int)j["mana"], 0, rec.MaxMana);
				var o = new JObject { ["mana"] = rec.Mana, ["max"] = rec.MaxMana, ["regen_total"] = s?.AgentManaRegenTotal ?? 0 };
				if (j["ref_ticks"] != null)
				{
					int max = rec.MaxMana, start = (int)j["ref_from"], from0 = (int?)j["ref_seen"] ?? max, ticks = (int)j["ref_ticks"];
					var p = new Player(); p.statManaMax2 = max; p.statMana = start; p.velocity = Microsoft.Xna.Framework.Vector2.Zero;
					p.manaRegenDelay = start < from0 ? (int)(((1f - (float)from0 / max) * 60f * 4f + 45f) * 0.7f) : 0;
					int my = Main.myPlayer; try { Main.myPlayer = Main.maxPlayers; for (int t = 0; t < ticks; t++) p.UpdateManaRegen(); } finally { Main.myPlayer = my; }
					o["ref"] = p.statMana;
				}
				return o;
			};
			// AGENTUSESPEED: the use time and animation the body's combat code gives an item (switch off and on), with what the body wears now (Feral Claws: +12% melee speed)
			AgentAdmin.Extra["lab_p2_usetime"] = j =>
			{
				var s = Body(A(j)); var it = new Item(); it.SetDefaults((int)j["item"]); bool was = PlayerRules.UseSpeed;
				try
				{
					PlayerRules.UseSpeed = false; int offT = global::Levy.Common.Weapons.UseCycle.UseTimeFor(it, s), offA = global::Levy.Common.Weapons.UseCycle.AnimationFor(it, s);
					PlayerRules.UseSpeed = true; int onT = global::Levy.Common.Weapons.UseCycle.UseTimeFor(it, s), onA = global::Levy.Common.Weapons.UseCycle.AnimationFor(it, s);
					int refT = -1, refA = -1;
					if (s.Dummy != null) { refT = CombinedHooks.TotalUseTime(it.useTime, s.Dummy, it); refA = CombinedHooks.TotalAnimationTime(it.useAnimation, s.Dummy, it); }
					var arm = new JArray(); if (s.Dummy != null) for (int k = 3; k < 10 && k < s.Dummy.armor.Length; k++) if (!s.Dummy.armor[k].IsAir) arm.Add(s.Dummy.armor[k].Name);
					var gear = new JArray(); foreach (var g in s.Record.Gear.Accessories) if (g != null && !g.IsAir) gear.Add(g.Name);
					return new JObject { ["item"] = it.Name, ["use_time"] = it.useTime, ["use_anim"] = it.useAnimation, ["off"] = new JArray(offT, offA), ["on"] = new JArray(onT, onA), ["player"] = new JArray(refT, refA), ["melee_speed"] = s.Dummy == null ? 0 : Math.Round(s.Dummy.GetTotalAttackSpeed(DamageClass.Melee), 3), ["melee_speed_raw"] = s.Dummy == null ? 0 : Math.Round(s.Dummy.GetAttackSpeed(DamageClass.Melee), 3), ["dummy_acc"] = arm, ["gear_acc"] = gear, ["upkeep"] = s.UpkeepActive };
				}
				finally { PlayerRules.UseSpeed = was; }
			};
			// AGENTMELEEHIT: the body's own melee strike (MeleeEffects.StrikeNpc, the code its swings use) run n times on a held target (life put back each time), switch off and on: the mean damage and the knockback used
			AgentAdmin.Extra["lab_p2_meleehit"] = j =>
			{
				var s = Body(A(j)); var npc = Main.npc[(int)j["who"]]; int n = (int?)j["n"] ?? 200; var it = new Item(); it.SetDefaults((int?)j["item"] ?? ItemID.NightsEdge); bool was = PlayerRules.MeleeHit;
				int dmg = Math.Max(1, (int)(s.WeaponDamage(it) * s.DamageMultiplier));
				JObject Run(bool on)
				{
					PlayerRules.MeleeHit = on; long sum = 0; int life = npc.life;
					for (int k = 0; k < n; k++) { int done = global::Levy.Common.Weapons.MeleeEffects.StrikeNpc(s, it, npc, dmg, 1, false, it.knockBack, out _); sum += done; npc.life = life; npc.velocity = Vector2.Zero; }
					return new JObject { ["mean"] = Math.Round((double)sum / n, 2), ["knockback"] = Math.Round(global::Levy.Common.Weapons.MeleeEffects.LastStrikeKnockback, 2) };
				}
				try { return new JObject { ["damage"] = dmg, ["defense"] = npc.defense, ["item_kb"] = it.knockBack, ["armor_pen"] = s.Dummy?.GetWeaponArmorPenetration(it) ?? -1, ["off"] = Run(false), ["on"] = Run(true) }; }
				finally { PlayerRules.MeleeHit = was; }
			};
			// AGENTHAZARDS: what the body carries from touching tiles (suffocation ticks, hazard hits)
			AgentAdmin.Extra["lab_p2_hazard"] = j => { var s = Body(A(j)); return new JObject { ["suffocate_ticks"] = s.SuffocateTicks, ["hazard_hits"] = s.HazardHits }; };
			// a body's life set (keeps it out of the lab's hp_low pause while a fight runs)
			AgentAdmin.Extra["lab_p2_life"] = j => { var a = A(j); var s = Body(a); int v = (int)Math.Clamp((long)j["life"], 1, s.NPC.lifeMax); s.NPC.life = v; if (s.Record != null) s.Record.CurrentHp = v; if ((bool?)j["clear_sickness"] ?? false) s.PotionSickness = 0; return new JObject { ["life"] = v, ["max"] = s.NPC.lifeMax, ["potion_sickness"] = s.PotionSickness }; };
		}
	}
}
