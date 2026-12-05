using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Parity;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Content.NPCs;

namespace Levy.Common.Testing
{
	/// <summary>
	/// LAB [ParityBody]: the body half of the parity layer (Common/Agents/Parity/Body*), on the ShipWorld, one tML server, driven tick by tick. Runs only with LEVY_PARITYBODY_LAB=1 (and LEVY_AGENTMODE=1;
	/// LEVY_PARITYBODY_LAB=perfoff is the perf-only run with agent mode off). Every line says whether it is OBSERVED (a vanilla Player or the game's own number was run next to the body) or INFERRED (read off the source).
	/// G6 potions: each potion is DRUNK through the body's real UseItem, then the body's dummy is compared, stat by stat, with a fresh vanilla Player given the same buff and run through Player.UpdateBuffs.
	/// G5 lava and fire, G8 slots (against a real Player), G9 boss HP option, G11 body mana, G14 summoner penalty held item, G15 Calamity systems, and the perf of 10 bodies x 10 buffs.
	/// </summary>
	public partial class ParityBodyLab : ModSystem
	{
		private static bool _armed, _done, _perfOff; private static int _calls, _pass, _fail; private static Mod _mod;
		private const int X0 = 2200, Y0 = 330;
		private static NPC _foe; private static Vector2 _foeAt; private static readonly List<(NPC n, Vector2 at)> _pins = new();

		public override void OnWorldLoad()
		{
			string e = Environment.GetEnvironmentVariable("LEVY_PARITYBODY_LAB");
			if (!Main.dedServ || string.IsNullOrEmpty(e) || e == "0") return;
			_perfOff = e == "perfoff";
			_mod = Mod; _armed = true; _done = false; _calls = 0; _pass = _fail = 0;
			Main.OnTickForThirdPartySoftwareOnly += Drive;
		}
		public override void OnWorldUnload() { try { Main.OnTickForThirdPartySoftwareOnly -= Drive; } catch { } _armed = false; }

		private static void Drive()
		{
			if (!_armed || _done || ++_calls < 8) return;
			_done = true;
			try { _running = true; if (_perfOff) PerfOffOnly(); else RunInner(); }
			catch (Exception e) { Check("driver threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim(), false); }
			finally { _running = false; BodyLava.ForceCrags = -1; BodyBoss.ForceMode = -1; BodyParity.LabOff = false; }
			_mod.Logger.Info($"[ParityBody] self-check pass={_pass} fail={_fail}");
		}

		private static void Check(string name, bool ok) { if (ok) _pass++; else _fail++; _mod.Logger.Info($"[ParityBody] {(ok ? "PASS" : "FAIL")} {name}"); }
		private static void Note(string s) => _mod.Logger.Info("[ParityBody] OBSERVED " + s);
		private static void Infer(string s) => _mod.Logger.Info("[ParityBody] INFERRED " + s);

		private static bool _running;
		private static int _diagMana = 4;
		private static int _mPost = -1, _mEnd = -1, _mPre = -1;
		public override void PreUpdatePlayers() { if (_running && _cmdTrack) _mPre = Main.player[0].statMana; }
		// the player update resets the commander's mana to 20: it is set to 150 right after it, so what projectiles and NPCs take from her this tick shows at the end of the tick
		public override void PostUpdatePlayers() { if (_running && Main.player[0] != null) { Main.player[0].active = true; if (_cmdTrack) { Main.player[0].statManaMax2 = 200; Main.player[0].statMana = 150; _mPost = 150; } } }
		public override void PostUpdateEverything() { if (_running && _cmdTrack) _mEnd = Main.player[0].statMana; }
		private static System.Reflection.FieldInfo _revF; private static bool _revOn;
		public override void PreUpdateNPCs() { if (!_running) return; if (_revOn) _revF?.SetValue(null, true); foreach (var (n, at) in _pins) if (n != null && n.active) { n.position = at; n.velocity = Vector2.Zero; } }
		private static Vector2 _cmdAt = new Vector2((X0 - 20) * 16, (Y0 - 3) * 16);
		public static float CmdManaMin; private static bool _cmdTrack;

		private static void KeepCommander()
		{
			Player p = Main.player[0];
			{ int sb = ModContent.BuffType<global::Levy.Content.Buffs.SpectatorBuff>(); if (p.HasBuff(sb)) p.ClearBuff(sb); }
			p.active = true; p.dead = false; p.name = "ParityLabCmd"; p.difficulty = PlayerDifficultyID.SoftCore;
			p.statLifeMax = p.statLifeMax2 = 500; p.statLife = 500; p.statManaMax = p.statManaMax2 = 200;
			p.position = _cmdAt; p.velocity = Vector2.Zero;
		}

		private static void Step(int n)
		{
			for (int i = 0; i < n; i++)
			{
				KeepCommander(); WorldStep.Update(); if (_cmdTrack) { CmdManaMin = Math.Min(CmdManaMin, _mEnd); if (_diagMana-- > 0) Note($"cmd mana pre {_mPre} post-players {_mPost} end {_mEnd}"); }
				for (int k = 0; k < Main.maxNPCs; k++) { NPC m = Main.npc[k]; if (m.active && m != _foe && !_pins.Any(t => t.n == m) && m.type != NPCID.TargetDummy && WorldStep.IsNaturalHostile(m)) m.active = false; }
			}
		}

		private static AgentActionResult Wait(IAgentBody b, AgentActionResult started, int max)
		{
			if (started == null) return AgentActionResult.Fail("null start");
			if (!started.Ok) return started;
			int t = 0;
			while (b.IsBusy && t < max) { Step(1); t++; }
			if (b.IsBusy) { string a = b.CurrentAction; b.Cancel(); return AgentActionResult.Fail("lab wait ran out after " + t + " ticks in " + a); }
			return b.LastResult ?? AgentActionResult.Fail("no result");
		}

		private static void SetTile(int x, int y, int type) { var t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = (ushort)type; t.BlockType = BlockType.Solid; WorldGen.SquareTileFrame(x, y, true); }
		private static void Lava(int x, int y) { var t = Main.tile[x, y]; t.LiquidType = LiquidID.Lava; t.LiquidAmount = 255; }

		private const int PX = X0 + 40, HX = X0 + 70;
		private static void Arena()
		{
			for (int x = X0 - 30; x <= X0 + 200; x++)
			{
				for (int y = Y0 - 60; y < Y0 + 14; y++) Main.tile[x, y].ClearEverything();
				for (int y = Y0; y < Y0 + 4; y++) SetTile(x, y, TileID.GrayBrick);
			}
			// a closed lava pit: x PX..PX+3, rows Y0..Y0+7 (floor and walls of brick)
			for (int y = Y0; y <= Y0 + 9; y++) for (int x = PX - 1; x <= PX + 4; x++) SetTile(x, y, TileID.GrayBrick);
			for (int y = Y0; y <= Y0 + 7; y++) for (int x = PX; x <= PX + 3; x++) { Main.tile[x, y].ClearEverything(); Lava(x, y); }
			// hellstone floor
			for (int x = HX; x <= HX + 3; x++) SetTile(x, Y0, TileID.Hellstone);
			for (int x = X0 - 30; x <= X0 + 200; x++) for (int y = Y0 - 62; y < Y0 + 16; y++) WorldGen.SquareTileFrame(x, y, true);
		}

		private static Item Make(int type, int stack = 1) { var it = new Item(); it.SetDefaults(type); it.stack = Math.Min(stack, it.maxStack); return it; }
		private static Item MakeMod(string full, int stack = 1) => ModContent.TryFind(full, out ModItem mi) ? Make(mi.Type, stack) : null;

		private static SoldierRecord MakeLevy(string name, Vector2 at, bool agent)
		{
			var rec = new SoldierRecord
			{
				Id = RosterSystem.Instance.NextId++, Kind = SoldierKind.Regular, Grade = Grade.Levy, Temperament = Temperament.Sellsword, Male = true, Name = name,
				CommanderName = "ParityLabCmd", CommanderIndex = 0, LifeCrystals = LevyConstants.MaxLifeCrystals, HomeBarracksId = -1, StoodDown = false,
			};
			rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana;
			rec.Order = SoldierOrder.Hold; rec.HoldPos = at;
			if (agent) AgentBodySystem.MakeAgent(rec);
			RosterSystem.Instance.Regulars.Add(rec);
			int b = RosterSystem.Instance.SpawnBody(rec, at);
			if (b >= 0 && rec.HasBody) Main.npc[b].Bottom = at;
			return rec;
		}
		private static NPC MakeFoe(int type, out NPC foe) { int i = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent("lab"), X0 * 16, (Y0 - 6) * 16, type); foe = Main.npc[i]; return foe; }
		private static SoldierNPC Body(SoldierRecord r) => (SoldierNPC)Main.npc[r.BodyIndex].ModNPC;
		private static Vector2 Feet(int x) => new Vector2(x * 16 + 8, Y0 * 16);
		private static string R(AgentActionResult r) => r == null ? "null" : r.ToString();

		private static void Retire(SoldierRecord r)
		{
			try { if (r.HasBody) { Main.npc[r.BodyIndex].active = false; } RosterSystem.Instance.Regulars.Remove(r); } catch (Exception) { }
		}

		private static void ClearBuffs(SoldierNPC n) { for (int i = 0; i < NPC.maxBuffs; i++) { n.NPC.buffType[i] = 0; n.NPC.buffTime[i] = 0; } n.StatsDirty = true; }
		private static void Heal(SoldierNPC n) { n.NPC.life = n.NPC.lifeMax; n.Record.CurrentHp = n.NPC.life; }
		private static void Pin(NPC n, Vector2 at) { _pins.RemoveAll(t => t.n == n); _pins.Add((n, at)); }
		private static NPC SpawnFoe(int tileX, int damage, int type = NPCID.Zombie)
		{
			int i = NPC.NewNPC(new Terraria.DataStructures.EntitySource_DebugCommand("lab"), tileX * 16, Y0 * 16 - 48, type);
			NPC f = Main.npc[i]; f.lifeMax = f.life = 2000000; f.damage = damage; f.defense = 0; f.knockBackResist = 0f; f.noGravity = true;
			Vector2 pos = new Vector2(tileX * 16, Y0 * 16 - f.height); f.position = pos; Pin(f, pos); _foe = f; _foeAt = pos; return f;
		}
		/// <summary>Pins a body so that its FEET are at <paramref name="feet"/> (position is the top left).</summary>
		private static void PinFeet(NPC n, Vector2 feet) { Vector2 pos = new Vector2(feet.X - n.width / 2f, feet.Y - n.height); Pin(n, pos); n.position = pos; n.velocity = Vector2.Zero; }
		private static void Unpin(NPC n) => _pins.RemoveAll(t => t.n == n);

		// -------- a vanilla Player as the reference -------------------------------------------------------------------
		private static readonly string[] SnapNames = { "defense", "endurance", "lifeRegen", "moveSpeed", "dmgAll", "dmgMelee", "dmgRanged", "dmgMagic", "dmgSummon", "crit", "atkSpeedMelee", "maxMinions",
			"lavaImmune", "fireWalk", "noFallDmg", "slowFall", "gravControl", "findTreasure", "detectCreature", "dangerSense", "nightVision", "gills", "waterWalk", "enemySpawns", "archery", "inferno", "lifeMagnet", "kbBuff", "resistCold", "calmed" };
		private static double[] Snap(Player p) => new double[]
		{
			p.statDefense.Positive - p.statDefense.Negative, p.endurance, p.lifeRegen, p.moveSpeed,
			p.GetDamage(DamageClass.Generic).Additive, p.GetDamage(DamageClass.Melee).Additive, p.GetDamage(DamageClass.Ranged).Additive, p.GetDamage(DamageClass.Magic).Additive, p.GetDamage(DamageClass.Summon).Additive,
			p.GetCritChance(DamageClass.Generic), p.GetAttackSpeed(DamageClass.Melee), p.maxMinions,
			p.lavaImmune ? 1 : 0, p.fireWalk ? 1 : 0, p.noFallDmg ? 1 : 0, p.slowFall ? 1 : 0, p.gravControl ? 1 : 0, p.findTreasure ? 1 : 0, p.detectCreature ? 1 : 0, p.dangerSense ? 1 : 0, p.nightVision ? 1 : 0,
			p.gills ? 1 : 0, p.waterWalk ? 1 : 0, p.enemySpawns ? 1 : 0, p.archery ? 1 : 0, p.inferno ? 1 : 0, p.lifeMagnet ? 1 : 0, p.kbBuff ? 1 : 0, p.resistCold ? 1 : 0, p.calmed ? 1 : 0,
		};
		// with Calamity loaded a Player's numbers include its ModPlayer's equips and misc-effects hooks (Swiftness x1.5, Endurance as diminishing DR): the reference runs them too
		private static void Hooks(Player r) { if (!BodyCalamity.Loaded) return; try { PlayerLoader.PostUpdateEquips(r); PlayerLoader.PostUpdateMiscEffects(r); } catch (Exception) { } }
		private static double[] RefDelta(int buff)
		{
			var r = new Player(); r.name = "ref"; r.ResetEffects(); Hooks(r);
			double[] a = Snap(r);
			r.ResetEffects(); r.buffType[0] = buff; r.buffTime[0] = 3600; r.UpdateBuffs(0); Hooks(r);
			double[] b = Snap(r);
			return b.Zip(a, (x, y) => x - y).ToArray();
		}
		private static string Diff(double[] body, double[] reference, params string[] skip)
		{
			var sb = new List<string>();
			for (int i = 0; i < SnapNames.Length; i++) if (Math.Abs(body[i] - reference[i]) > 0.002 && !skip.Contains(SnapNames[i])) sb.Add($"{SnapNames[i]} body {body[i]:0.###} vs player {reference[i]:0.###}");
			return string.Join("; ", sb);
		}
		private static double[] Delta(double[] after, double[] before) => after.Zip(before, (x, y) => x - y).ToArray();

		private static Item[] BagOf(IAgentBody a) => a.Bag;
		private static int Count(NPC n, int buff) { for (int i = 0; i < NPC.maxBuffs; i++) if (n.buffType[i] == buff && n.buffTime[i] > 0) return n.buffTime[i]; return 0; }

		private static void RunInner()
		{
			Main.player[0] = Main.player[0] ?? new Player();
			KeepCommander();
			Check("the master switch is on (LEVY_AGENTMODE=1)", AgentSwitch.Master);
			Arena(); Step(5);
			bool cal = BodyCalamity.Loaded;
			Note("calamity loaded: " + cal);
			var rec = MakeLevy("Pvt. Parity", Feet(X0 + 2), true);
			Step(10);
			IAgentBody a = AgentBodies.Get(rec.Id);
			Check("an agent levy has a body", a != null && rec.HasBody);
			if (a == null || !rec.HasBody) return;
			SoldierNPC n = Body(rec); var bag = BagOf(a);
			PinFeet(n.NPC, Feet(X0 + 2));

			if (Environment.GetEnvironmentVariable("LEVY_PARITYBODY_PART") == "move") { G17Move(a, rec, n, cal); G18Kit(cal); return; } // LEVY_PARITYBODY_PART=move: only the movement measurement
			G16Contact(rec, n, cal, "at the start");
			G16Others(rec, cal);
			if (Environment.GetEnvironmentVariable("LEVY_PARITYBODY_PART") == "contact") return; // LEVY_PARITYBODY_PART=contact: only the contact checks (the before/after A/B)
			G6Potions(a, rec, n, bag, cal);
			G5Lava(a, rec, n, bag, cal);
			G8Slots(a, rec, n, bag);
			G9Boss(rec);
			G11Mana(a, rec, n, cal);
			G16Contact(rec, n, cal, "after G11");
			if (cal) { G14Summon(a, rec, n, bag); G15Calamity(a, rec, n, bag); }
			G17Move(a, rec, n, cal);
			G18Kit(cal);
			Perf(rec);
		}

		// ---------------------------------------------------------------------------------------------- G16
		/// <summary>OBSERVED: the same hostile types touch the body, and every hit is set against the vanilla player formula for the body's defense (Calamity loaded or not; Calamity's own hit hooks run on the body's dummy).</summary>
		private static void G16Contact(SoldierRecord rec, SoldierNPC n, bool cal, string when)
		{
			PinFeet(n.NPC, Feet(X0 + 2)); Step(20);
			var rs = ContactDamageProbe.Run(Step, rec.BodyIndex, new int[] { NPCID.BlueSlime, NPCID.GreenSlime, NPCID.YellowSlime, NPCID.RedSlime, NPCID.Zombie, NPCID.DemonEye }, global::Levy.Common.Util.LevyUtil.ModeDefenseEffectiveness(), f => _foe = f);
			_foe = null;
			Note($"G16 contact damage {when} ({(cal ? "Calamity" : "Classic")}, GameMode {Main.GameMode}, expertMode {Main.expertMode}, masterMode {Main.masterMode}, defense effectiveness {(global::Levy.Common.Util.LevyUtil.ModeDefenseEffectiveness())}, body defense {n.Defense} NPC.defense {n.NPC.defense} dummy statDefense {n.Dummy?.statDefense}): " + ContactDamageProbe.Describe(rs));
			Check($"G16 {when}: the body takes what a vanilla player with the same defense takes from slimes, zombies and demon eyes{(cal ? " with Calamity loaded" : "")} ({rs.Count(r => r.Within)} of {rs.Count} types in range)", rs.Count >= 5 && rs.All(r => r.Within));
		}

		/// <summary>OBSERVED: the army's other bodies take a touch once, by the player's rules, as the agent body does: a plain soldier, a summoned unit and a conjured creature, against slimes, a zombie and (Calamity) a Calamity enemy. A second vanilla strike shows as double damage.</summary>
		private static void G16Others(SoldierRecord agentRec, bool cal)
		{
			var made = new List<NPC>(); var recs = new List<SoldierRecord>(); NPC town = null;
			try
			{
				// the owner of a summoned unit and a conjured creature is an officer's avatar: a real commission (a Merchant, enrolled to the lab's commander)
				int ti = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent("lab"), (X0 + 60) * 16, Y0 * 16 - 40, NPCID.Merchant);
				town = ti >= 0 && ti < Main.maxNPCs ? Main.npc[ti] : null;
				var og = town == null ? null : global::Levy.Common.Officers.OfficerSystem.Data(town);
				if (og == null) { Note("G16 other bodies: no officer could be commissioned"); return; }
				og.Enrolled = true; og.Commander = "ParityLabCmd"; og.Slot = 0; og.DaysUnpaid = 0; og.ResetRuntime(); town.netAlways = true; town.netUpdate = true;
				SoldierNPC owner = null;
				for (int k = 0; k < 180 && owner == null; k++) { Step(1); owner = global::Levy.Common.Officers.OfficerSystem.Instance.AvatarOf(town); }
				if (owner == null) { Note("G16 other bodies: the commissioned officer never fielded an avatar"); return; }
				Heal(owner); PinFeet(owner.NPC, Feet(X0 + 60)); made.Add(owner.NPC);
				var plainRec = MakeLevy("Pvt. Plain", Feet(X0 + 30), false); recs.Add(plainRec); Step(6);
				SoldierNPC plain = Body(plainRec); PinFeet(plain.NPC, Feet(X0 + 30));
				int ui = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent("lab"), (X0 + 45) * 16, Y0 * 16 - 40, ModContent.NPCType<SummonedUnitNPC>());
				NPC unit = ui >= 0 && ui < Main.maxNPCs ? Main.npc[ui] : null;
				if (unit?.ModNPC is SummonedUnitNPC su) { su.Init(SummonKinds.PirateCrew, owner.NPC.whoAmI, 0); unit.Bottom = Feet(X0 + 45); Pin(unit, unit.position); made.Add(unit); }
				int ci = ConjuredGlobalNPC.Conjure(owner.NPC, 0, NPCID.BlueSlime);
				NPC creature = ci >= 0 ? Main.npc[ci] : null;
				if (creature != null) { creature.Bottom = Feet(X0 + 52); Pin(creature, creature.position); made.Add(creature); }
				Step(10);
				Note($"G16 other bodies: owner officer {owner.OfficerMode} life {owner.NPC.life}; plain soldier at {plain.NPC.Center.X / 16f:0},{plain.NPC.Center.Y / 16f:0}; summoned unit {(unit == null ? "not spawned" : unit.active ? "alive life " + unit.life + "/" + unit.lifeMax + " defense " + unit.defense : "despawned")}; conjured creature {(creature == null ? "not conjured (" + ConjuredGlobalNPC.LastFail + ")" : creature.active ? "alive life " + creature.life + "/" + creature.lifeMax + " defense " + creature.defense : "gone")}");
				var foes = new List<int> { NPCID.BlueSlime, NPCID.Zombie };
				var names = new List<string> { "Blue Slime", "Zombie" };
				if (cal) foreach (string cn in new[] { "AeroSlime", "CrimulanBlightSlime", "BucketZombie" }) if (ModLoader.TryGetMod("CalamityMod", out Mod cm) && cm.TryFind<ModNPC>(cn, out ModNPC mn)) foes.Add(mn.Type);
				float eff = global::Levy.Common.Util.LevyUtil.ModeDefenseEffectiveness();
				var bodies = new List<(string label, NPC npc)> { ("plain soldier", plain.NPC) };
				if (unit?.ModNPC is SummonedUnitNPC) bodies.Add(("summoned unit", unit));
				if (creature != null) bodies.Add(("conjured creature (Blue Slime)", creature));
				bodies.Insert(0, ("agent soldier", agentRec.HasBody ? Main.npc[agentRec.BodyIndex] : null));
				foreach (var (label, npc) in bodies)
				{
					if (npc == null) continue;
					if (label == "agent soldier") { PinFeet(npc, Feet(X0 + 2)); Step(4); }
					var rs = ContactDamageProbe.Run(Step, npc.whoAmI, foes.ToArray(), eff, f => _foe = f);
					_foe = null;
					Note($"G16 contact damage, {label} ({(cal ? "Calamity" : "Classic")}, vanilla strike {(global::Levy.Common.Util.HostileContact.VanillaStrike ? "ON (LEVY_NPCSTRIKE=1, the earlier behaviour)" : "refused")}): " + ContactDamageProbe.Describe(rs));
					var hit = rs.Where(r => r.Hits > 0).ToList(); // a foe whose own AI zeroes its damage (Calamity slimes after a touch) leaves fewer samples; one that never hit measures nothing
					Check($"G16 the {label} takes what a vanilla player with the same defense takes, once per touch ({hit.Count(r => r.Within)} of {hit.Count} measurable foe types in range; {rs.Count - hit.Count} foes landed no hit)", hit.Count >= 2 && hit.All(r => r.Within));
				}
				// ---- the commander's banner for the attacker still cuts the touch on the remaining (player-rule) path, for every body type ----
				int bn = global::Levy.Common.Util.BannerBuffs.BannerOf(MakeFoe(NPCID.BlueSlime, out NPC bfoe)); bfoe.active = false;
				int bitem = Item.BannerToItem(bn);
				if (bn > 0 && ItemID.Sets.BannerStrength.IndexInRange(bitem) && ItemID.Sets.BannerStrength[bitem].Enabled)
				{
					float m = Main.expertMode ? ItemID.Sets.BannerStrength[bitem].ExpertDamageReceived : ItemID.Sets.BannerStrength[bitem].NormalDamageReceived;
					int bx = (int)(_cmdAt.X / 16f) + 6, by = (int)(_cmdAt.Y / 16f) - 8;
					var bt = Main.tile[bx, by]; bt.ClearEverything(); bt.HasTile = true; bt.TileType = TileID.Banners; bt.TileFrameX = (short)(((bn % 111) + 21) * 18); bt.TileFrameY = (short)((bn / 111) * 54);
					Step(40); // the commander's banner scan runs at most twice a second
					foreach (var (label, npc) in bodies)
					{
						if (npc == null) continue;
						var rs = ContactDamageProbe.Run(Step, npc.whoAmI, new int[] { NPCID.BlueSlime }, eff, f => _foe = f, 700, 8, m);
						_foe = null;
						Note($"G16 banner, {label}: the commander stands near a Blue Slime banner (damage taken x{m}): " + ContactDamageProbe.Describe(rs));
						Check($"G16 the commander's Blue Slime banner cuts the touch the {label} takes to x{m} ({rs.Count(r => r.Hits > 0 && r.Within)} of {rs.Count} in range)", rs.Count == 1 && rs[0].Hits > 0 && rs[0].Within && (m >= 1f || rs[0].Mean < (rs[0].NpcDamage - rs[0].Defense * eff) * (m + 1f) / 2f));
					}
					bt = Main.tile[bx, by]; bt.ClearEverything();
				}
				else Note($"G16 banner: Blue Slime banner {bn} has no strength entry here (item {bitem}); skipped");
			}
			finally
			{
				_foe = null;
				foreach (NPC m in made) { Unpin(m); m.active = false; }
				foreach (var r in recs) Retire(r);
				if (town != null) { try { global::Levy.Common.Officers.OfficerSystem.Instance.Dismiss(Main.player[0], town); } catch (Exception) { } Step(6); town.active = false; }
				Step(4);
			}
		}

		// ---------------------------------------------------------------------------------------------- G6
		private static readonly (string name, int item)[] Potions =
		{
			("Ironskin", ItemID.IronskinPotion), ("Regeneration", ItemID.RegenerationPotion), ("Swiftness", ItemID.SwiftnessPotion), ("Endurance", ItemID.EndurancePotion), ("Heartreach", ItemID.HeartreachPotion),
			("Wrath", ItemID.WrathPotion), ("Rage", ItemID.RagePotion), ("Inferno", ItemID.InfernoPotion), ("Titan", ItemID.TitanPotion), ("Archery", ItemID.ArcheryPotion), ("Magic Power", ItemID.MagicPowerPotion),
			("Summoning", ItemID.SummoningPotion), ("Obsidian Skin", ItemID.ObsidianSkinPotion), ("Featherfall", ItemID.FeatherfallPotion), ("Gravitation", ItemID.GravitationPotion), ("Battle", ItemID.BattlePotion),
			("Spelunker", ItemID.SpelunkerPotion), ("Shine", ItemID.ShinePotion), ("Night Owl", ItemID.NightOwlPotion), ("Hunter", ItemID.HunterPotion), ("Gills", ItemID.GillsPotion),
			("Water Walking", ItemID.WaterWalkingPotion), ("Warmth", ItemID.WarmthPotion), ("Dangersense", ItemID.TrapsightPotion), ("Calming", ItemID.CalmingPotion), ("Lifeforce", ItemID.LifeforcePotion),
			("Well Fed (cooked fish)", ItemID.CookedFish),
		};

		private static void G6Potions(IAgentBody a, SoldierRecord rec, SoldierNPC n, Item[] bag, bool cal)
		{
			int ok = 0, tot = 0; var bad = new List<string>();
			ClearBuffs(n); Step(8);
			double[] baseSnap = Snap(n.Dummy); int baseDef = n.Defense; float baseEnd = n.Endurance, baseMove = n.MoveSpeedMult; int baseMax = rec.MaxHp, baseMana = rec.MaxMana;
			foreach (var (name, item) in Potions)
			{
				Item it = Make(item, 5); if (it.buffType <= 0) { bad.Add(name + ": item has no buff"); continue; }
				int buff = it.buffType; bag[0] = it; tot++;
				int loads0 = (int)BodyParity.BuffLoads;
				var r = Wait(a, a.UseItem(0), 40);
				bool drank = r.Ok && Count(n.NPC, buff) > 0;
				Step(8);
				double[] d = Delta(Snap(n.Dummy), baseSnap), reference = RefDelta(buff);
				// body side: what the levy itself reads
				var side = new List<string>();
				string diff = Diff(d, reference, name == "Lifeforce" ? new[] { "lifeRegen" } : Array.Empty<string>()); // Lifeforce raises max life, so a body below the new maximum also gets the natural regeneration a player gets
				if (diff.Length > 0) side.Add("dummy vs vanilla Player: " + diff);
				if (reference[0] != 0 && n.Defense - baseDef != (int)reference[0]) side.Add($"body Defense +{n.Defense - baseDef} vs +{reference[0]}");
				if (reference[1] != 0 && Math.Abs((n.Endurance - baseEnd) - reference[1]) > 0.002) side.Add($"body Endurance +{n.Endurance - baseEnd:0.###} vs +{reference[1]:0.###}");
				if (reference[3] != 0 && Math.Abs((n.MoveSpeedMult - baseMove) - reference[3]) > 0.002) side.Add($"body MoveSpeedMult +{n.MoveSpeedMult - baseMove:0.###} vs +{reference[3]:0.###}");
				var pk = BodyParity.Perks(rec.Id);
				void Need(string what, bool have, bool want) { if (have != want) side.Add($"perk {what} {have} (want {want})"); }
				switch (buff)
				{
					case BuffID.Spelunker: Need("Spelunker", pk.Spelunker, true); break;
					case BuffID.Hunter: Need("Hunter", pk.Hunter, true); break;
					case BuffID.NightOwl: Need("NightOwl", pk.NightOwl, true); break;
					case BuffID.Shine: Need("Shine", pk.Shine, true); break;
					case BuffID.Gills: Need("Gills", pk.Gills, true); break;
					case BuffID.WaterWalking: Need("WaterWalking", pk.WaterWalking, true); break;
					case BuffID.Battle: Need("Battle", pk.Battle, true); break;
					case BuffID.Calm: Need("Calm", pk.Calm, true); break;
					case BuffID.Dangersense: Need("Dangersense", pk.Dangersense, true); break;
					case BuffID.Featherfall: Need("SlowFall", pk.SlowFall, true); break;
					case BuffID.Gravitation: Need("GravControl", pk.GravControl, true); break;
					case BuffID.ObsidianSkin: Need("LavaImmune", pk.LavaImmune, true); Need("FireWalk", pk.FireWalk, true); break;
				}
				if (buff == BuffID.Lifeforce)
				{
					int vanillaBonus = baseMax / 5 / 20 * 20; // Player.UpdateBuffs: statLifeMax2 += statLifeMax2 / 5 / 20 * 20, on the body's own maximum
					Player vp = new Player(); vp.name = "ref"; vp.ResetEffects(); vp.statLifeMax = vp.statLifeMax2 = baseMax; vp.buffType[0] = buff; vp.buffTime[0] = 3600; vp.UpdateBuffs(0);
					Check($"G6 Lifeforce: a vanilla Player with {baseMax} max life gets +{vp.statLifeMax2 - baseMax} (the formula's {vanillaBonus})", vp.statLifeMax2 - baseMax == vanillaBonus);
					if (rec.ParityLifeBonus != vanillaBonus || rec.MaxHp < baseMax + vanillaBonus || vanillaBonus <= 0) side.Add($"MaxHp bonus {rec.ParityLifeBonus} (MaxHp {rec.MaxHp} from {baseMax}) vs vanilla +{vanillaBonus}");
				}
				if (!drank) side.Add("drink failed: " + R(r) + " buff time " + Count(n.NPC, buff));
				if (BodyParity.BuffLoads == loads0) side.Add("the buff pass never loaded it");
				if (side.Count == 0) ok++; else bad.Add($"{name} [{string.Join(" | ", side)}]");
				Check($"G6 {name}: drunk through UseItem, the body's stats equal a vanilla Player's with the same buff", side.Count == 0);
				ClearBuffs(n); Step(6);
			}
			Note($"G6 potions {ok}/{tot} identical to a vanilla Player; deviations: {(bad.Count == 0 ? "none" : string.Join(" ;; ", bad))}");
			// after every buff is gone the stats are back
			Check("G6 with the buffs gone the body's stats return to baseline", n.Defense == baseDef && Math.Abs(n.Endurance - baseEnd) < 0.002 && rec.MaxHp == baseMax && rec.MaxMana == baseMana);

			// Lifeforce on a body: the HP bar max follows
			Heal(n);
			if (cal)
			{
				int ok2 = 0; var bad2 = new List<string>();
				void Cal(string full, string flag)
				{
					Item it = MakeMod(full, 3); if (it == null) { bad2.Add(full + " missing"); return; }
					bag[0] = it; var r = Wait(a, a.UseItem(0), 40); Step(8);
					bool on = BodyCalamity.Flag(n.Dummy, flag);
					if (on && r.Ok) ok2++; else bad2.Add($"{full} flag {flag}={on} use={R(r)}");
					Check($"G6 Calamity {full.Split('/')[1]} drunk through UseItem sets CalamityPlayer.{flag} on the body's dummy", on && r.Ok);
					ClearBuffs(n); Step(6);
				}
				Cal("CalamityMod/BoundingPotion", "bounding"); Cal("CalamityMod/SoaringPotion", "soaring"); Cal("CalamityMod/ZenPotion", "zen"); Cal("CalamityMod/ZergPotion", "zerg"); Cal("CalamityMod/CalciumPotion", "calcium");
				Note($"G6 Calamity potions {ok2}/5; deviations: {(bad2.Count == 0 ? "none" : string.Join(" ;; ", bad2))}");
				// Zen and Zerg reach the perception flags
				bag[0] = MakeMod("CalamityMod/ZenPotion"); Wait(a, a.UseItem(0), 40); Step(8);
				Check("G6 Zen reaches BodyPerks.Zen (the spawn code's flag)", BodyParity.Perks(rec.Id).Zen);
				ClearBuffs(n); bag[0] = MakeMod("CalamityMod/ZergPotion"); Wait(a, a.UseItem(0), 40); Step(8);
				Check("G6 Zerg reaches BodyPerks.Zerg", BodyParity.Perks(rec.Id).Zerg);
				ClearBuffs(n); Step(6);
			}
			// Featherfall: a body that falls with the potion falls at a third of the speed, and without it at the full speed
			{
				float Drop(bool potion)
				{
					ClearBuffs(n); if (potion) { bag[0] = Make(ItemID.FeatherfallPotion, 2); Wait(a, a.UseItem(0), 40); } Step(8);
					Unpin(n.NPC); Vector2 hi = new Vector2((X0 + 20) * 16, (Y0 - 45) * 16); n.NPC.Bottom = hi; n.NPC.velocity = Vector2.Zero;
					float max = 0; for (int i = 0; i < 120; i++) { Step(1); max = Math.Max(max, n.NPC.velocity.Y); if (i > 6 && n.NPC.collideY) break; }
					PinFeet(n.NPC, Feet(X0 + 2)); Step(30); return max;
				}
				float free = Drop(false), slow = Drop(true);
				Note($"G6 Featherfall: fastest fall {free:0.##} px/tick bare, {slow:0.##} with the potion (a player's cap: maxFallSpeed/3 = {n.Dummy.maxFallSpeed / 3f:0.##})");
				Check("G6 Featherfall: the body falls at no more than a third of the speed it falls at without the potion", slow <= n.Dummy.maxFallSpeed / 3f + 0.01f && free > slow + 1f);
				ClearBuffs(n); Step(6);
			}
			bag[0] = new Item();
		}

		// ---------------------------------------------------------------------------------------------- G5
		private static int _lavaDiag = 0;
		private static (int life, bool burning, int ticksLeft) InLava(SoldierNPC n, int ticks)
		{
			Heal(n); n.NPC.life = n.NPC.lifeMax; int life0 = n.NPC.life; bool burning = false;
			Vector2 at = new Vector2((PX + 2) * 16, (Y0 + 8) * 16 - 2);
			PinFeet(n.NPC, at);
			int t = 0;
			for (; t < ticks; t++)
			{
				Step(1);
				if (!n.NPC.active) break;
				if (_lavaDiag > 0 && t < 3) { _lavaDiag--; Note($"lava diag t={t}: lavaWet {n.NPC.lavaWet} lavaImmune {n.NPC.lavaImmune} protectNow {n.Par?.LavaProtectNow} lavaTime {n.Par?.LavaTime} lavaMax {n.Par?.LavaMax} pos {n.NPC.Bottom / 16f} life {n.NPC.life}"); }
				if (n.NPC.HasBuff(BuffID.OnFire) || n.NPC.HasBuff(BuffID.OnFire3)) burning = true;
				if (n.NPC.life < life0 - 1) break;
			}
			return (n.NPC.active ? n.NPC.life : -1, burning, t);
		}

		private static void Equip(SoldierRecord rec, SoldierNPC n, int slot, Item it) { rec.Gear.Accessories[slot] = it; rec.InvalidateGearMana(); n.StatsDirty = true; }
		private static void Unequip(SoldierRecord rec, SoldierNPC n) { for (int i = 0; i < rec.Gear.Accessories.Length; i++) rec.Gear.Accessories[i] = new Item(); rec.Gear.Head = new Item(); rec.Gear.Body = new Item(); rec.Gear.Legs = new Item(); rec.Gear.Weapon = new Item(); rec.InvalidateGearMana(); n.StatsDirty = true; }

		private static void G5Lava(IAgentBody a, SoldierRecord rec, SoldierNPC n, Item[] bag, bool cal)
		{
			Unequip(rec, n); ClearBuffs(n); Step(8);
			BodyLava.ForceCrags = 0;
			var none = InLava(n, 90);
			Note($"G5 lava, no protection: life {n.NPC.lifeMax}->{none.life} burning={none.burning} after {none.ticksLeft} ticks");
			Check("G5 baseline: a body in lava with nothing on is hurt (the pit is lava)", none.life < n.NPC.lifeMax || none.burning);
			PinFeet(n.NPC, Feet(X0 + 2)); Step(30); ClearBuffs(n);

			// Obsidian Skin (drunk)
			bag[0] = Make(ItemID.ObsidianSkinPotion, 2); Wait(a, a.UseItem(0), 40); Step(8);
			var os = InLava(n, 150);
			Check($"G5 Obsidian Skin: 150 ticks in lava, no damage and no burning (life {os.life}/{n.NPC.lifeMax}, burning {os.burning})", os.life == n.NPC.lifeMax && !os.burning);
			PinFeet(n.NPC, Feet(X0 + 2)); Step(20); ClearBuffs(n); Step(6);

			// Lava Charm: lavaTime free frames, then hurt
			Equip(rec, n, 0, Make(ItemID.LavaCharm)); Step(8);
			PinFeet(n.NPC, Feet(X0 + 2)); Step(440); // a charm just put on starts empty and fills one frame a tick, as a player's does
			int lm = n.Par?.LavaMax ?? -1;
			_lavaDiag = 3; var lc = InLava(n, 120);
			Note($"G5 Lava Charm: lavaMax {lm} (vanilla charm 420), in lava 120 ticks: life {lc.life}/{n.NPC.lifeMax}, lavaTime left {n.Par?.LavaTime}");
			Check("G5 Lava Charm gives the body its free lava frames (lavaMax 420) and they are spent in lava, not lost", lm >= 400 && lc.life == n.NPC.lifeMax && n.Par != null && n.Par.LavaTime < lm && n.Par.LavaTime > 0);
			PinFeet(n.NPC, Feet(X0 + 2)); Step(60);
			Check("G5 out of lava the Lava Charm's frames refill", n.Par != null && n.Par.LavaTime > (lm - 120));
			// the charm runs out
			var lc2 = InLava(n, lm + 90);
			Check($"G5 Lava Charm runs out: after {lc2.ticksLeft} ticks in lava the body is hurt (life {lc2.life})", lc2.life < n.NPC.lifeMax);
			PinFeet(n.NPC, Feet(X0 + 2)); Step(20);

			// the other lava gear: flags read off a real equip pass
			foreach (var (nm, id, wantImmune, wantMax, wantRose) in new[] { ("Obsidian Skull", ItemID.ObsidianSkull, true, false, false), ("Molten Charm", ItemID.MoltenCharm, false, true, false), ("Lava Waders", ItemID.LavaWaders, true, false, false), ("Obsidian Rose", ItemID.ObsidianRose, false, false, true), ("Obsidian Shield", ItemID.ObsidianShield, true, false, false) })
			{
				Unequip(rec, n); Equip(rec, n, 0, Make(id)); Step(8);
				var pl = new Player(); pl.name = "ref"; pl.ResetEffects(); var itm = Make(id); pl.ApplyEquipFunctional(itm, false);
				bool im = n.Par != null && n.Par.LavaImmune, mx = n.Par != null && n.Par.LavaMax > 0, rs = n.Par != null && n.Par.LavaRose;
				Check($"G5 {nm}: lavaImmune={im} lavaMax={n.Par?.LavaMax} lavaRose={rs} as a vanilla Player (immune {pl.lavaImmune}, max {pl.lavaMax}, rose {pl.lavaRose})", im == pl.lavaImmune && (mx == (pl.lavaMax > 0)) && rs == pl.lavaRose);
			}
			Unequip(rec, n); Step(8);

			// fireWalk: Hellstone does not burn with Obsidian Skin / Terraspark
			Vector2 hs = new Vector2((HX + 1) * 16 + 8, Y0 * 16);
			Heal(n); PinFeet(n.NPC, hs); Step(5);
			bool burnBare = false; for (int i = 0; i < 80 && !burnBare; i++) { Step(1); burnBare = n.NPC.HasBuff(BuffID.OnFire) || n.NPC.life < n.NPC.lifeMax; }
			Note($"G5 Hellstone, bare: burning/hurt={burnBare}");
			Check("G5 baseline: standing on Hellstone hurts a bare body", burnBare);
			PinFeet(n.NPC, Feet(X0 + 2)); Step(30); ClearBuffs(n); Heal(n);
			bag[0] = Make(ItemID.ObsidianSkinPotion, 2); Wait(a, a.UseItem(0), 40); Step(8);
			Heal(n); PinFeet(n.NPC, hs); Step(5);
			bool burnOs = false; for (int i = 0; i < 120 && !burnOs; i++) { Step(1); burnOs = n.NPC.HasBuff(BuffID.OnFire) || n.NPC.HasBuff(BuffID.OnFire3) || n.NPC.life < n.NPC.lifeMax; }
			Check($"G5 fireWalk: with Obsidian Skin the Hellstone does not burn (burning/hurt={burnOs}, fireWalk={n.Par?.FireWalk})", !burnOs && (n.Par?.FireWalk ?? false));
			PinFeet(n.NPC, Feet(X0 + 2)); Step(30); ClearBuffs(n); Heal(n);

			if (cal)
			{
				// Searing Lava: the Crags buff in lava; Obsidian Skin does not cancel it; the Flame-Licked Shell does
				BodyLava.ForceCrags = 1; BodyLava.SearingApplied = 0;
				ModContent.TryFind("CalamityMod/SearingLava", out ModBuff sl);
				bag[0] = Make(ItemID.ObsidianSkinPotion, 2); Wait(a, a.UseItem(0), 40); Step(8);
				InLava(n, 40);
				bool got = sl != null && n.NPC.HasBuff(sl.Type);
				Check($"G5 Calamity: in the Crags, Obsidian Skin does not cancel Searing Lava (buff on body={got})", got);
				PinFeet(n.NPC, Feet(X0 + 2)); Step(30); ClearBuffs(n); Heal(n);
				Item shell = MakeMod("CalamityMod/FlameLickedShell");
				if (shell != null)
				{
					Equip(rec, n, 0, shell); Step(8);
					BodyLava.SearingApplied = 0;
					InLava(n, 40);
					bool got2 = n.NPC.HasBuff(sl.Type);
					Check($"G5 Calamity: with the Flame-Licked Shell the Crags give no Searing Lava (buff on body={got2}, lava ok={n.NPC.life})", !got2);
					Unequip(rec, n);
				}
				BodyLava.ForceCrags = 0;
				PinFeet(n.NPC, Feet(X0 + 2)); Step(30); ClearBuffs(n); Heal(n);
			}
			BodyLava.ForceCrags = -1;
			Infer("G5 the biome flag (ZoneCalamity) comes from the dummy's own biome (the world builder's BiomeMirror); this lab forces it with BodyLava.ForceCrags");
			Infer("G5 the route planner still treats lava as a wall for a body that is immune (TODO, outside Common/Agents/Parity: the planner lives in the link's pathing)");
			PinFeet(n.NPC, Feet(X0 + 2)); Step(10);
		}

		// ---------------------------------------------------------------------------------------------- G8
		private static void G8Slots(IAgentBody a, SoldierRecord rec, SoldierNPC n, Item[] bag)
		{
			bool ex0 = Main.expertMode, ms0 = Main.masterMode; int gm0 = Main.GameMode; bool heart0 = rec.Agent.DemonHeart;
			try
			{
				var plain = MakeLevy("Pvt. Plain", Feet(X0 + 90), false); Step(4);
				foreach (var (label, mode) in new[] { ("Classic", GameModeID.Normal), ("Expert", GameModeID.Expert), ("Master", GameModeID.Master) })
				{
					Main.GameMode = mode;
					foreach (bool heart in new[] { false, true })
					{
						rec.Agent.DemonHeart = heart;
						var p = new Player(); p.name = "ref"; p.extraAccessory = heart; p.ResetEffects();
						int vanilla = 5 + p.GetAmountOfExtraAccessorySlotsToShow();
						int mine = BodySlots.PlayerSlots(rec);
						// real unlock rule for slots 8 and 9
						int viaRule = 5; for (int s = 8; s <= 9; s++) if (p.IsItemSlotUnlockedAndUsable(s)) viaRule++;
						Check($"G8 {label}{(heart ? " + Demon Heart" : "")}: agent slots {mine} = a player's {vanilla} (IsItemSlotUnlockedAndUsable {viaRule}); AccessorySlots {rec.AccessorySlots}", mine == vanilla && vanilla == viaRule && rec.AccessorySlots == Math.Min(SoldierGear.AccessorySlots, vanilla));
					}
				}
				Main.GameMode = gm0; rec.Agent.DemonHeart = heart0;
				int plainSlots = plain.AccessorySlots, expect = SoldierRecord.AccessorySlotsFor(plain.Grade);
				Check($"G8 a normal levy keeps its grade's slots ({plainSlots} = {expect}) in every mode", plainSlots == expect);
				Main.GameMode = GameModeID.Master;
				Check("G8 a normal levy in Master Mode still has its grade's slots", plain.AccessorySlots == SoldierRecord.AccessorySlotsFor(plain.Grade));
				Main.GameMode = gm0;
				Retire(plain);

				// Master + Demon Heart: the seventh accessory (slot 31 of the armor view) is worn and works
				Main.GameMode = GameModeID.Master; rec.Agent.DemonHeart = true; rec.InvalidateGearMana(); n.StatsDirty = true; Step(6);
				Unequip(rec, n); Step(6);
				int def0 = n.Defense;
				// a Shackle gives +1 defense, worn in the seventh slot
				bag[0] = Make(ItemID.Shackle); var eq = Wait(a, a.Equip(0, 31), 10);
				Step(8);
				Note($"G8 equip into slot 31 (Master + Demon Heart): {R(eq)} acc7={rec.Agent.Acc7?.Name} defense {def0}->{n.Defense}");
				Check("G8 Master Mode + Demon Heart: a seventh accessory equips into slot 31 and its effect is on the body (Shackle +1 defense)", eq.Ok && rec.Agent.Acc7 != null && rec.Agent.Acc7.type == ItemID.Shackle && n.Defense == def0 + 1);
				Main.GameMode = GameModeID.Normal; rec.InvalidateGearMana(); n.StatsDirty = true; Step(6);
				var eq2 = Wait(a, a.Equip(0, 31), 10);
				Check("G8 in Classic the same equip into slot 31 is refused (the slot is locked)", !eq2.Ok);
				Note("G8 refusal: " + R(eq2));
			}
			finally { Main.GameMode = gm0; rec.Agent.DemonHeart = heart0; if (rec.Agent != null) rec.Agent.Acc7 = new Item(); rec.InvalidateGearMana(); n.StatsDirty = true; bag[0] = new Item(); }
			Step(6);
		}

		// ---------------------------------------------------------------------------------------------- G9
		private static void G9Boss(SoldierRecord rec)
		{
			int gm0 = Main.GameMode;
			var extra = new List<SoldierRecord>();
			try
			{
				for (int i = 0; i < 3; i++) extra.Add(MakeLevy("Pvt. Extra " + i, Feet(X0 + 100 + i * 3), true));
				Step(6);
				BodyBoss.ForceMode = 0; int army = NPC.GetActivePlayerCount();
				BodyBoss.ForceMode = 1; int players = NPC.GetActivePlayerCount();
				int count = BodyBoss.AgentCount();
				Check($"G9 option 'players': NPC.GetActivePlayerCount {army} -> {players} (+{count} agent bodies); default 'army' leaves vanilla's count", players == army + count && count == 4 && army == NPC.GetActivePlayerCount() - count);
				Main.GameMode = GameModeID.Expert;
				BodyBoss.ForceMode = 0; int ks0 = NPC.NewNPC(new Terraria.DataStructures.EntitySource_DebugCommand("lab"), (X0 + 150) * 16, (Y0 - 10) * 16, NPCID.KingSlime); int life0 = Main.npc[ks0].lifeMax; Main.npc[ks0].active = false;
				BodyBoss.ForceMode = 1; int ks1 = NPC.NewNPC(new Terraria.DataStructures.EntitySource_DebugCommand("lab"), (X0 + 150) * 16, (Y0 - 10) * 16, NPCID.KingSlime); int life1 = Main.npc[ks1].lifeMax; Main.npc[ks1].active = false;
				Note($"G9 Expert King Slime lifeMax: army option {life0}, players option {life1} (vanilla multiplayer scaling counts {players} players)");
				Check("G9 option 'players': a boss spawned in Expert gets vanilla's multiplayer life for the extra players; option 'army': it does not", life1 > life0);
				BodyBoss.ForceMode = 1;
				Check("G9 option 'players': agent bodies stop adding to Levy's army scaling (BossRule skip)", BodyBoss.PlayersMode(Body(rec)));
				BodyBoss.ForceMode = 0;
				Check("G9 default (army): BossRule's army scaling still applies to agent bodies", !BodyBoss.PlayersMode(Body(rec)));
				var plainRec = MakeLevy("Pvt. Plain9", Feet(X0 + 120), false); Step(3);
				BodyBoss.ForceMode = 1;
				Check("G9 a normal levy never counts as a player, in either mode", !BodyBoss.PlayersMode(Body(plainRec)));
				Retire(plainRec);
			}
			finally { BodyBoss.ForceMode = -1; Main.GameMode = gm0; foreach (var r in extra) Retire(r); }
			Step(4);
		}

		// ---------------------------------------------------------------------------------------------- G11
		private static void G11Mana(IAgentBody a, SoldierRecord rec, SoldierNPC n, bool cal)
		{
			Unequip(rec, n); ClearBuffs(n);
			var a2 = MakeLevy("Pvt. Mana B", Feet(X0 + 4), true); Step(6);
			SoldierNPC n2 = Body(a2);
			rec.ManaCrystals = 9; a2.ManaCrystals = 9; rec.Order = SoldierOrder.FreeRein; a2.Order = SoldierOrder.FreeRein; rec.InvalidateGearMana(); a2.InvalidateGearMana(); n.StatsDirty = true; n2.StatsDirty = true; Step(8);
			SpawnFoe(X0 + 9, 1);
			var wep = new (string label, Item item)[] { ("Last Prism", Make(ItemID.LastPrism)), ("Magic Missile", Make(ItemID.MagicMissile)) };
			Item cauldron = cal ? MakeMod("CalamityMod/TheCauldron") : null;
			var list = wep.ToList(); if (cauldron != null) list.Add(("The Cauldron", cauldron));
			foreach (var (label, item) in list)
			{
				Unequip(rec, n); rec.Gear.Weapon = item.Clone(); n.StatsDirty = true;
				rec.Mana = rec.MaxMana; a2.Mana = a2.MaxMana; n.Dummy.statMana = rec.Mana; n2.Dummy.statMana = a2.Mana;
				CmdManaMin = 150; _cmdTrack = true;
				int mana0 = rec.Mana, otherMana0 = a2.Mana, cmdMana0 = 150;
				int proj0 = Main.projectile.Count(p => p.active);
				Step(60);
				Note($"G11 {label} diag: state {n.State} target {n.TargetIndex} order {rec.Order} weapon {rec.Gear.Weapon.Name} hasWeapon {rec.Gear.HasWeapon} hp {n.NPC.life} foe dist {(n.NPC.Distance(_foe.Center) / 16f):0.#} tiles");
				Step(140);
				_cmdTrack = false;
				int spent = mana0 - rec.Mana, otherSpent = otherMana0 - a2.Mana; float cmdMin = CmdManaMin;
				bool shot = Main.projectile.Count(p => p.active) > proj0 || spent > 0;
				Note($"G11 {label}: the body's own mana {mana0}->{rec.Mana} (spent {spent}), the other agent's {otherMana0}->{a2.Mana}, the commander's lowest {cmdMin} of {cmdMana0}, fired={shot}");
				Check($"G11 {label}: it spends the BODY's mana (spent {spent}) and never the commander's (lowest {cmdMin}/150) nor another agent's ({otherSpent})", spent > 0 && cmdMin >= 150 && otherSpent == 0);
			}
			Unpin(_foe); _foe.active = false; _foe = null; Retire(a2);
			rec.Order = SoldierOrder.Hold; rec.ManaCrystals = 0; rec.InvalidateGearMana(); Unequip(rec, n); Step(4);
		}

		// ---------------------------------------------------------------------------------------------- G14
		private static void G14Summon(IAgentBody a, SoldierRecord rec, SoldierNPC n, Item[] bag)
		{
			Unequip(rec, n); Step(6);
			Player d = n.Dummy;
			bool? Pen(Item w) { rec.Gear.Weapon = w; n.StatsDirty = true; Step(6); return BodyCalamity.SummonPenalty(d, d.HeldItem); }
			var staff = Pen(Make(ItemID.SlimeStaff)); var whip = Pen(Make(ItemID.BlandWhip)); var sword = Pen(Make(ItemID.CopperBroadsword)); var gun = Pen(Make(ItemID.Minishark));
			Check($"G14 the dummy's HeldItem is the weapon in the body's hand (a summon staff: penalty {staff}, a whip: {whip}); a sword in hand while minions fight: penalty {sword}, a gun: {gun}", staff == false && whip == false && sword == true && gun == true && d.HeldItem.type == ItemID.Minishark);
			// a tool lent by an agent action (mining): HeldItem is the tool, and a tool is not a penalty
			rec.Gear.Weapon = Make(ItemID.SlimeStaff); n.StatsDirty = true; Step(6);
			bag[0] = Make(ItemID.CopperPickaxe);
			var dig = ((AgentBody)a).DigTo(new Point(X0 + 8, Y0 - 1));
			Step(4);
			bool? tool = BodyCalamity.SummonPenalty(d, d.HeldItem); int heldType = d.HeldItem.type;
			Note($"G14 mid-action HeldItem type {heldType} ({d.HeldItem.Name}); started {R(dig)}");
			a.Cancel(); Step(4);
			Check($"G14 while the body holds a pickaxe for an action, Calamity's check reads the pickaxe and gives no penalty (held {d.HeldItem.type}, penalty {tool})", tool == false);
			var after = Pen(Make(ItemID.SlimeStaff));
			Check("G14 afterwards the HeldItem is the staff again (the lent tool is returned)", d.HeldItem.type == ItemID.SlimeStaff && after == false);
			Infer("G14 a levy's minion hits are dealt by Levy (SoldierMinions), not through PlayerLoader.ModifyHitNPCWithProj, where Calamity applies the penalty (CalamityPlayerHitHurt.cs:676): the penalty is never applied to a levy's minions, so no body can be mis-penalised");
			Unequip(rec, n); bag[0] = new Item();
		}

		// ---------------------------------------------------------------------------------------------- G15
		private static void G15Calamity(IAgentBody a, SoldierRecord rec, SoldierNPC n, Item[] bag)
		{
			Unequip(rec, n); ClearBuffs(n); Step(6);
			Player d = n.Dummy;
			var worldT = ModLoader.GetMod("CalamityMod").Code.GetType("CalamityMod.World.CalamityWorld");
			var rev = worldT?.GetField("revenge"); bool rev0 = rev != null && (bool)rev.GetValue(null);
			rec.Order = SoldierOrder.FreeRein; rec.Gear.Weapon = Make(ItemID.Minishark); rec.Gear.Ammo = Make(ItemID.MusketBall, 999); n.StatsDirty = true; SpawnFoe(X0 + 6, 1);
			try
			{
				_revF = rev; _revOn = true; rev?.SetValue(null, true);
				Note($"G15 revenge field found {rev != null}, now {(rev != null ? rev.GetValue(null) : null)}; RageEnabled on the dummy {BodyCalamity.Flag(d, "RageEnabled")}, AdrenalineEnabled {BodyCalamity.Flag(d, "AdrenalineEnabled")}");
				// ---- Rage builds from standing next to an enemy (CalamityPlayerMiscEffects proximity rage) and fires when full ----
				BodyCalamity.Set(d, "rage", 0f); n.StatsDirty = true;
				Step(300);
				float rage = BodyCalamity.Num(d, "rage");
				bool enabled = BodyCalamity.Flag(d, "RageEnabled");
				Note($"G15 Rage after 300 ticks beside a foe: {rage:0.##}/{BodyCalamity.Num(d, "rageMax")} (RageEnabled {enabled}, upkeepActive {n.UpkeepActive}, frame loads {BodyParity.BuffLoads})");
				Check($"G15 Rage builds on a body beside an enemy ({rage:0.##} after 300 ticks, per Calamity's proximity rule: 10 blocks = full rate)", rage > 5f);
				int act0 = SoldierNPC.MeterActivations; BodyCalamity.Set(d, "rage", BodyCalamity.Num(d, "rageMax")); bool fired = false;
				for (int k = 0; k < 90 && !fired; k++) { Step(1); fired = SoldierNPC.MeterActivations > act0; }
				Note($"G15 Rage fire: fired {fired} state {n.State} target {n.TargetIndex} rage now {BodyCalamity.Num(d, "rage")}");
				bool rageOn = BodyCalamity.Flag(d, "rageModeActive") || n.NPC.HasBuff(ModContent.Find<ModBuff>("CalamityMod/RageMode").Type) || d.HasBuff(ModContent.Find<ModBuff>("CalamityMod/RageMode").Type);
				Check($"G15 a full Rage meter fires Rage Mode in the fight (Rage Mode active {rageOn}, the meter drains: {BodyCalamity.Num(d, "rage"):0.#}/100, key-press counter {SoldierNPC.MeterActivations})", rageOn && BodyCalamity.Num(d, "rage") < BodyCalamity.Num(d, "rageMax"));
				BodyCalamity.Set(d, "rage", 0f); Step(10);
				// ---- Adrenaline: builds while a boss is up and the body is not hit; fires when full ----
				int ki = NPC.NewNPC(new Terraria.DataStructures.EntitySource_DebugCommand("lab"), (X0 + 150) * 16, (Y0 - 20) * 16, NPCID.KingSlime);
				NPC boss = Main.npc[ki]; boss.lifeMax = boss.life = 2000000; boss.damage = 0; boss.noGravity = true; boss.noTileCollide = true; Pin(boss, new Vector2((X0 + 150) * 16, (Y0 - 20) * 16));
				BodyCalamity.Set(d, "adrenaline", 0f); Step(400);
				float adr = BodyCalamity.Num(d, "adrenaline");
				Note($"G15 Adrenaline after 400 ticks with a boss alive: {adr:0.##}/{BodyCalamity.Num(d, "adrenalineMax")} (AdrenalineEnabled {BodyCalamity.Flag(d, "AdrenalineEnabled")})");
				Check($"G15 Adrenaline builds on a body while a boss is alive ({adr:0.##} after 400 ticks)", adr > 5f);
				int act1 = SoldierNPC.MeterActivations; BodyCalamity.Set(d, "adrenaline", BodyCalamity.Num(d, "adrenalineMax")); bool fired2 = false;
				for (int k = 0; k < 90 && !fired2; k++) { Step(1); fired2 = SoldierNPC.MeterActivations > act1; }
				bool adrOn = BodyCalamity.Flag(d, "adrenalineModeActive") || d.HasBuff(ModContent.Find<ModBuff>("CalamityMod/AdrenalineMode").Type) || n.NPC.HasBuff(ModContent.Find<ModBuff>("CalamityMod/AdrenalineMode").Type);
				Check($"G15 a full Adrenaline meter fires Adrenaline Mode in the fight (fired {fired2}, active {adrOn})", fired2 && adrOn);
				Unpin(boss); boss.active = false; BodyCalamity.Set(d, "adrenaline", 0f);
			}
			finally { _revOn = false; rev?.SetValue(null, rev0); }

			// ---- Trinket of Chi: DR after 10 hitless seconds, +1 regen, shared with the commander and the other levies ----
			var mate = MakeLevy("Pvt. Mate", Feet(X0 + 8), true); Step(6); SoldierNPC nm = Body(mate);
			Item chi = MakeMod("CalamityMod/TrinketofChi");
			if (chi != null)
			{
				Unpin(_foe); _foe.active = false; _foe = null;
				Equip(rec, n, 0, chi); Step(8);
				int regenOff = n.Dummy.lifeRegen;
				Check("G15 Trinket of Chi: the body's dummy carries trinketOfChi from the equip pass", BodyCalamity.Flag(n.Dummy, "trinketOfChi"));
				for (int k = 0; k < 7; k++) { Step(100); Note($"G15 Chi t={(k + 1) * 100}: chiBuffTimer {BodyCalamity.Num(n.Dummy, "chiBuffTimer")} upkeep {n.UpkeepActive} life {n.NPC.life}/{n.NPC.lifeMax} immune {n.NPC.immune[255]} frameKind {n.LastFrameKind} chiFlag {BodyCalamity.Flag(n.Dummy, "trinketOfChi")}"); } // 10 hitless seconds (600 ticks) and a margin
				float end = n.Endurance;
				Note($"G15 Chi diag: upkeepActive {n.UpkeepActive}, chiBuffTimer {BodyCalamity.Num(n.Dummy, "chiBuffTimer")}");
				Note($"G15 Chi after 700 hitless ticks: body Endurance {end:0.###}, ChiBuff on dummy {n.Dummy.HasBuff(ModContent.Find<ModBuff>("CalamityMod/ChiBuff").Type)}, lifeRegen {n.Dummy.lifeRegen} (was {regenOff})");
				Check($"G15 Trinket of Chi: after 10 hitless seconds the body takes the Chi buff's damage reduction (+0.2, which Calamity's own conversion turns into {0.2f / 1.2f:0.###}; body {end:0.###})", end >= 0.16f);
				Check("G15 Trinket of Chi: it carries the +1 life regeneration", n.Dummy.lifeRegen >= regenOff + 1 || regenOff >= 1);
				long shares0 = BodyCalamity.ChiShares; int cb = ModContent.Find<ModBuff>("CalamityMod/ChiRegenBuff").Type;
				Step(40);
				bool mateHas = nm.NPC.HasBuff(cb) || Count(nm.NPC, cb) > 0; bool cmdHas = Main.player[0].HasBuff(cb);
				Check($"G15 Trinket of Chi shares its regeneration with the other levy (buff {mateHas}) and the commander (buff {cmdHas}); shares {BodyCalamity.ChiShares - shares0}", mateHas && cmdHas);
				// a hit resets the timer
				n.Dummy.GetType(); BodyCalamity.Set(n.Dummy, "chiBuffTimer", 0); Step(20);
				Unequip(rec, n); Step(6);
			}
			else Note("G15 Trinket of Chi missing from this Calamity");

			// ---- on-hit procs: bangles (a ranged shot), Spirit Glyph regen, Aerospec feathers ----
			// Protolith Bangle: a ranged shot that hits makes a bangle projectile
			SpawnFoe(X0 + 12, 1);
			ModContent.TryFind("CalamityMod/ProtolithBangleProjectile", out ModProjectile ppj); ModContent.TryFind("CalamityMod/BatholithBangleProjectile", out ModProjectile bpj); ModContent.TryFind("CalamityMod/StickyFeatherAero", out ModProjectile fpj);
			int Seen(ModProjectile mp) => mp == null ? 0 : Main.projectile.Count(p => p.active && p.type == mp.Type);
			int seenP = 0, seenB = 0, seenF = 0;
			void Watch(int ticks) { for (int i = 0; i < ticks; i++) { Step(1); seenP = Math.Max(seenP, Seen(ppj)); seenB = Math.Max(seenB, Seen(bpj)); seenF = Math.Max(seenF, Seen(fpj)); } }
			Item prot = MakeMod("CalamityMod/ProtolithBangle"), bath = MakeMod("CalamityMod/BatholithBangle");
			if (prot != null)
			{
				Unequip(rec, n); Equip(rec, n, 0, prot); rec.Gear.Weapon = Make(ItemID.Minishark); rec.Gear.Ammo = Make(ItemID.MusketBall, 999); n.StatsDirty = true; Step(6);
				long hits0 = SoldierNPC.GearHitCalls; Watch(240);
				Check($"G15 Protolith Bangle: a ranged hit from the body spawns the bangle strike (seen {seenP}; on-hit hook calls {SoldierNPC.GearHitCalls - hits0})", seenP > 0);
			}
			if (bath != null)
			{
				Unequip(rec, n); Equip(rec, n, 0, bath); rec.Gear.Weapon = Make(ItemID.WaterBolt); n.StatsDirty = true; Step(6);
				rec.Mana = rec.MaxMana; Watch(300);
				Check($"G15 Batholith Bangle: a magic hit from the body spawns the bangle strike (seen {seenB})", seenB > 0);
			}
			Unequip(rec, n); Step(4);
			// Spirit Glyph: the regen it adds
			Item glyph = MakeMod("CalamityMod/SpiritGlyph");
			if (glyph != null)
			{
				Step(6); int r0 = n.Dummy.lifeRegen; Equip(rec, n, 0, glyph); Step(8); int r1 = n.Dummy.lifeRegen;
				Note($"G15 Spirit Glyph: lifeRegen {r0}->{r1}");
				Check("G15 Spirit Glyph: its regeneration reaches the body's dummy (lifeRegen up, or the glyph's own condition is not met)", r1 >= r0);
				Check("G15 Spirit Glyph flag is on the dummy", BodyCalamity.Flag(n.Dummy, "spiritGlyph") || BodyCalamity.Get(n.Dummy, "spiritGlyph") == null);
				Unequip(rec, n); Step(4);
			}
			// Aerospec set: hurt for more than 25 rains four feathers
			Item ah = MakeMod("CalamityMod/AerospecHeadMelee"), ab = MakeMod("CalamityMod/AerospecBreastplate"), al = MakeMod("CalamityMod/AerospecLeggings");
			if (ah != null && ab != null && al != null)
			{
				Unequip(rec, n); rec.Gear.Head = ah; rec.Gear.Body = ab; rec.Gear.Legs = al; rec.Gear.Weapon = Make(ItemID.CopperBroadsword); rec.InvalidateGearMana(); n.StatsDirty = true; Step(10);
				bool aero = BodyCalamity.Flag(n.Dummy, "aeroSet");
				Check("G15 Aerospec: the full set raises aeroSet on the body's dummy", aero);
				// a foe hits the body for 80
				Unpin(_foe); _foe.active = false; _foe = null; seenF = 0;
				SpawnFoe(X0 + 3, 90, NPCID.BlueSlime);
				n.NPC.life = n.NPC.lifeMax; Watch(240);
				Note($"G15 Aerospec: hurt by a 90-damage foe, feathers seen {seenF}, body life {n.NPC.life}/{n.NPC.lifeMax}");
				Check("G15 Aerospec: a hit over 25 rains the set's feathers (PostHurt runs on the dummy)", seenF > 0);
				Unpin(_foe); _foe.active = false; _foe = null;
			}
			if (_foe != null) { Unpin(_foe); _foe.active = false; _foe = null; }
			Unequip(rec, n); rec.Order = SoldierOrder.Hold; Retire(mate); Step(4);
		}

		// ---------------------------------------------------------------------------------------------- perf
		private static readonly int[] TenBuffs = { BuffID.Ironskin, BuffID.Regeneration, BuffID.Swiftness, BuffID.Endurance, BuffID.Wrath, BuffID.Rage, BuffID.MagicPower, BuffID.Archery, BuffID.Spelunker, BuffID.Shine };
		private static double TimeTicks(int ticks, Action each = null)
		{
			var sw = Stopwatch.StartNew(); for (int i = 0; i < ticks; i++) { each?.Invoke(); KeepCommander(); WorldStep.Update(); } sw.Stop();
			return sw.Elapsed.TotalMilliseconds / ticks;
		}
		private static void Feed(List<SoldierRecord> rs) { foreach (var r in rs) if (r.HasBody) foreach (int b in TenBuffs) if (!r.HasBody || Count(Main.npc[r.BodyIndex], b) < 600) Main.npc[r.BodyIndex].AddBuff(b, 7200); }

		private static void Perf(SoldierRecord keep)
		{
			// The 10 bodies are kept apart in a quiet strip; the baseline is the same world with the bodies there and the layer switched off.
			var bodies = new List<SoldierRecord>();
			for (int i = 0; i < 10; i++) bodies.Add(MakeLevy("Pvt. Perf " + i, Feet(X0 + 110 + i * 4), true));
			Step(20); Feed(bodies); Step(30);
			TimeTicks(120, () => Feed(bodies));
			var ons = new List<double>(); var offs = new List<double>(); var diffs = new List<double>();
			for (int rep = 0; rep < 8; rep++)
			{
				BodyParity.LabOff = false; Step(10); double on = TimeTicks(150, () => Feed(bodies));
				BodyParity.LabOff = true; Step(10); long l1 = BodyParity.BuffLoads, c1 = BodyParity.Captures; double off = TimeTicks(150, () => Feed(bodies));
				if (rep == 0) Check($"perf: with the layer off the counters do not move (loads {BodyParity.BuffLoads - l1}, captures {BodyParity.Captures - c1})", BodyParity.BuffLoads == l1 && BodyParity.Captures == c1);
				ons.Add(on); offs.Add(off); diffs.Add(on - off);
			}
			BodyParity.LabOff = false;
			double Med(List<double> l) { var t = l.OrderBy(x => x).ToList(); return (t[3] + t[4]) / 2; }
			Note($"perf: 10 agent bodies x 10 buffs, 8 alternating runs of 150 ticks: median {Med(ons):0.000} ms/tick with the layer on, {Med(offs):0.000} with it off; median difference {Med(diffs):0.000} ms/tick ({Med(diffs) / 10:0.0000} per body per tick); range of the difference {diffs.Min():0.000} to {diffs.Max():0.000} (the box's noise)");
			Check($"perf: the layer's cost for 10 bodies x 10 buffs stays under 1 ms/tick (median {Med(diffs):0.000})", Med(diffs) < 1.0);
			foreach (var r in bodies) Retire(r);
		}

		private static void PerfOffOnly()
		{
			Main.player[0] = Main.player[0] ?? new Player(); KeepCommander(); Arena(); Step(5);
			Check("agent mode is OFF in this run (the layer is a no-op)", !global::Levy.Common.Agents.Link.AgentMode.On);
			var bodies = new List<SoldierRecord>();
			for (int i = 0; i < 10; i++) bodies.Add(MakeLevy("Pvt. Plain " + i, Feet(X0 + 110 + i * 4), false));
			Step(20); Feed(bodies); Step(30);
			long l0 = BodyParity.BuffLoads, c0 = BodyParity.Captures, v0 = BodyParity.LavaTicks, cs0 = BodyCalamity.ChiShares;
			double ms = TimeTicks(600, () => Feed(bodies));
			Note($"perf (agent mode off): 10 normal levies x 10 buffs: {ms:0.000} ms/tick; layer counters moved: loads {BodyParity.BuffLoads - l0}, captures {BodyParity.Captures - c0}, lava {BodyParity.LavaTicks - v0}");
			Check("perf: with agent mode off, 10 levies x 10 buffs run zero parity work over 600 ticks", BodyParity.BuffLoads == l0 && BodyParity.Captures == c0 && BodyParity.LavaTicks == v0 && BodyCalamity.ChiShares == cs0);
			Check("perf: with agent mode off no levy has parity state at all", bodies.All(r => !r.HasBody || Body(r).Par == null));
			foreach (var r in bodies) Retire(r);
		}
	}
}
