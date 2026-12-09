using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;
using Levy.Common.Agents.Scripts;
using Levy.Common.Soldiers;
using Levy.Common.Systems;

namespace Levy.Common.Testing
{
	/// <summary>
	/// LAB [BuildRoom]: the build_room script from scratch (an agent body, a bag of Wood, Wood Wall, a door, a chair, a bench and a torch) on flat ground, on a small slope and on a steep one,
	/// ending in a room the housing query accepts with the body outside or at the door. Run with LEVY_BUILDROOM_LAB=1 LEVY_AGENTMODE=1. OBSERVED is what the lab measured.
	/// </summary>
	public class BuildRoomLab : ModSystem
	{
		private static bool _armed, _done, _running; private static int _calls, _pass, _fail; private static Mod _mod;
		private const int X0 = 2200, Y0 = 420;

		public override void OnWorldLoad()
		{
			if (!Main.dedServ || Environment.GetEnvironmentVariable("LEVY_BUILDROOM_LAB") != "1") return;
			_mod = Mod; _armed = true; _done = false; _calls = 0; _pass = _fail = 0;
			Main.OnTickForThirdPartySoftwareOnly += Drive;
		}
		public override void OnWorldUnload() { try { Main.OnTickForThirdPartySoftwareOnly -= Drive; } catch { } _armed = false; }
		private static void Drive()
		{
			if (!_armed || _done || ++_calls < 8) return;
			_done = true; _running = true;
			try { RunInner(); }
			catch (Exception e) { Check("driver threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim(), false); }
			finally { _running = false; }
			_mod.Logger.Info($"[BuildRoom] self-check pass={_pass} fail={_fail}");
		}
		private static void Check(string name, bool ok) { if (ok) _pass++; else _fail++; _mod.Logger.Info($"[BuildRoom] {(ok ? "PASS" : "FAIL")} {name}"); }
		private static void Note(string s) => _mod.Logger.Info("[BuildRoom] OBSERVED " + s);
		public override void PostUpdatePlayers() { if (_running && Main.player[0] != null) Main.player[0].active = true; }

		private static void KeepCommander()
		{
			Player p = Main.player[0];
			p.active = true; p.dead = false; p.name = "RoomCmd"; p.difficulty = PlayerDifficultyID.SoftCore;
			p.statLifeMax = p.statLifeMax2 = 500; p.statLife = 500; p.position = new Vector2((X0 - 3) * 16, (Y0 - 12) * 16); p.velocity = Vector2.Zero;
		}
		private static void Step(int n)
		{
			for (int i = 0; i < n; i++)
			{
				KeepCommander(); WorldStep.Update();
				for (int k = 0; k < Main.maxNPCs; k++) { NPC m = Main.npc[k]; if (m.active && WorldStep.IsNaturalHostile(m)) m.active = false; }
			}
		}
		private static Item Make(int type, int stack = 1) { var it = new Item(); it.SetDefaults(type); it.stack = Math.Min(stack, it.maxStack); return it; }
		private static void SetTile(int x, int y, int type) { var t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = (ushort)type; t.BlockType = BlockType.Solid; }

		/// <summary>Ground surface: groundRow(x) is the row of the top solid tile. Everything above is air, everything below to Y0+12 stone.</summary>
		private static void Terrain(Func<int, int> groundRow)
		{
			for (int x = X0 - 40; x <= X0 + 120; x++)
			{
				int g = groundRow(x);
				for (int y = Y0 - 60; y < Y0 + 14; y++) { var t = Main.tile[x, y]; t.ClearEverything(); if (y >= g) SetTile(x, y, TileID.GrayBrick); }
			}
			for (int x = X0 - 42; x <= X0 + 122; x++) for (int y = Y0 - 62; y < Y0 + 16; y++) WorldGen.SquareTileFrame(x, y, true);
		}

		private static void RunInner()
		{
			Main.player[0] = Main.player[0] ?? new Player();
			KeepCommander();
			Check("the master switch is on (LEVY_AGENTMODE=1)", AgentSwitch.Master);
			Terrain(x => Y0); Step(5);
			var rec = new SoldierRecord
			{
				Id = RosterSystem.Instance.NextId++, Kind = SoldierKind.Regular, Grade = Grade.Levy, Temperament = Temperament.Sellsword, Male = true, Name = "Pvt. Builder",
				CommanderName = "RoomCmd", CommanderIndex = 0, LifeCrystals = LevyConstants.MaxLifeCrystals, HomeBarracksId = -1, StoodDown = false,
			};
			rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana; rec.Order = SoldierOrder.Hold; rec.HoldPos = new Vector2(X0 * 16 + 8, Y0 * 16);
			AgentBodySystem.MakeAgent(rec);
			RosterSystem.Instance.Regulars.Add(rec);
			int bi = RosterSystem.Instance.SpawnBody(rec, new Vector2(X0 * 16 + 8, Y0 * 16));
			if (bi >= 0 && rec.HasBody) Main.npc[bi].Bottom = new Vector2(X0 * 16 + 8, Y0 * 16);
			Step(10);
			var body = (AgentBody)AgentBodies.Get(rec.Id);
			Check("an agent levy has a body", body != null && rec.HasBody);
			if (body == null || !rec.HasBody) return;
			var ag = AgentRegistry.Add("br1", rec.Name, rec.Id, null);
			var npc = Main.npc[rec.BodyIndex]; var sn = (global::Levy.Content.NPCs.SoldierNPC)npc.ModNPC;
			// every position the room can be asked for is reached by the body the way a player would, so the lab only describes the world and the order
			var scenarios = new List<(string Name, Func<int, int> Ground, int FloorX, string Extra)>
			{
				("flat ground", x => Y0, X0 + 6, ""),
				("small slope (one tile step under the room)", x => x < X0 + 14 ? Y0 : Y0 - 1, X0 + 6, ""),
				("gentle rise (a tile every 5 columns)", x => Y0 - Math.Max(0, (x - (X0 + 2)) / 5), X0 + 6, ""),
				("flat ground, the body starts to the right of the room", x => Y0, X0 + 6, "right"),
				("a hill: ground climbs 4 tiles over the room", x => Y0 - Math.Clamp((x - (X0 + 4)) / 4, 0, 4), X0 + 6, ""),
			};
			{
				bool threw = false; string msg = "";
				try { ScriptEngine.Start(ag, "build_room", new JObject { ["x"] = X0 + 6, ["y"] = Y0 - 1, ["h"] = 6 }, null); } catch (ArgumentException e) { threw = true; msg = e.Message; }
				Note("build_room h=6: " + msg);
				Check("a ceiling no standing body reaches is refused up front with the reason (not walled in halfway)", threw && msg.Contains("reaches"));
				Check("nothing of that refused room was started", ag.Script == null || ag.Script.Finished);
			}
			foreach (var (name, ground, fx, extra) in scenarios)
			{
				Terrain(ground); Step(5);
				// the body stands on the ground at the left, outside the room
				int bx = extra == "right" ? X0 + 40 : X0; npc.Bottom = new Vector2(bx * 16 + 8, ground(bx) * 16); npc.velocity = Vector2.Zero; npc.life = npc.lifeMax; Step(5);
				var bag = body.Bag; for (int i = 0; i < 58; i++) if (i < 50) bag[i] = new Item();
				bag[0] = Make(ItemID.Wood, 999); bag[1] = Make(ItemID.WoodWall, 999); bag[2] = Make(ItemID.WoodenDoor, 5); bag[3] = Make(ItemID.WoodenChair, 5); bag[4] = Make(ItemID.WorkBench, 5); bag[5] = Make(ItemID.Torch, 20); bag[6] = Make(ItemID.WoodPlatform, 99); bag[7] = Make(ItemID.IronPickaxe);
				int yF = ground(fx) - 1; // the air tile on top of the ground at the room's left edge (the bottom-left floor tile)
				var args = new JObject { ["x"] = fx, ["y"] = yF };
				var run = ScriptEngine.Start(ag, "build_room", args, null);
				int ticks = 0; int max = 60 * 900;
				while (ag.Script != null && !ag.Script.Finished && ticks < max) { Step(1); ScriptEngine.Tick(ag); ticks++; }
				string reason = run.FinalReason ?? "";
				var feet = body.FeetTile; int x1 = fx + 17;
				bool valid = BuildScript.HousingValid(fx + 3, yF - 2);
				Note($"{name}: build_room at ({fx},{yF}) -> {run.Status} after {ticks} ticks ({ticks / 60}s); body at {feet} (room x {fx}..{x1}, floor row {yF}); housing valid={valid}; {BuildScript.HousingQuery(fx + 3, yF - 2)}");
				Note($"{name}: script said: {(reason.Length > 700 ? reason.Substring(0, 700) : reason)}");
				Check($"{name}: the script finished (not stuck, not timed out)", run.Finished && run.Status == "done");
				Check($"{name}: the room is valid housing (housing_query valid:true)", valid);
				bool outside = feet.X < fx || feet.X > x1 || Math.Abs(feet.X - fx) <= 1;
				Check($"{name}: the body ends outside the room or at its door ({feet})", outside);
				// where a player would go: through the door and back out
				int wx = extra == "right" ? x1 + 4 : fx - 4; var back = body.GoTo(new Point(wx, ground(wx) - 1), true); int g = 0; while (body.IsBusy && g++ < 60 * 30) Step(1);
				Check($"{name}: the body can walk away from the room afterwards", back.Ok && Math.Abs(body.FeetTile.X - wx) <= 2);
			}
		}
	}
}
