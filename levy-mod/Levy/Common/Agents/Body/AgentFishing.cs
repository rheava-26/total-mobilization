using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// Marks a fishing bobber an agent body cast. Its owner is the body's owner slot (a blank inactive player outside a frame), so the world's own AI call is skipped here (PreAI false: vanilla's bobber AI would
	/// read that blank player's empty hand and kill the line at once) and <see cref="AgentFishing.TickLine"/> runs the real vanilla AI (<c>Projectile.VanillaAI</c>) every tick inside the body's owner frame, where
	/// the dummy is "the local player": the bite timer, <c>FishingCheck</c> (fishing power, bait, water, zone, depth), the reel-in and the catch into the bag are all vanilla's own code.
	/// </summary>
	public sealed class AgentBobberTag : GlobalProjectile
	{
		public override bool InstancePerEntity => true;
		public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => lateInstantiation && entity.aiStyle == 61;
		public int AgentLevy = -1;
		public override bool PreAI(Projectile projectile) => AgentLevy < 0 || !AgentSwitch.Master;
		/// <summary>A line cast inside an agent frame is the body's from the moment it spawns (before the first world update could run its AI).</summary>
		public override void OnSpawn(Projectile projectile, Terraria.DataStructures.IEntitySource source) { if (AgentFrame.CurrentLevy >= 0) AgentLevy = AgentFrame.CurrentLevy; }
	}

	/// <summary>The zone flags of the body's own spot for a cast. An agent body takes the parity layer's per-body biome scan (Parity.ParityBiomes: its own SceneMetrics, vanilla and mod zones for the body's tiles, Main.SceneMetrics left as it was);
	/// the fallback for a body that is not an agent body (the [AgentBody] lab's) is vanilla's scene scan around the body, then <c>Player.UpdateBiomes</c> on the dummy.</summary>
	internal static class AgentZones
	{
		public static void Refresh(AgentBody b, Player d)
		{
			var s = b?.Npc;
			if (s != null && Link.AgentMode.On && Parity.AgentParity.IsAgent(s) && Main.netMode != Terraria.ID.NetmodeID.MultiplayerClient) { Parity.ParityBiomes.Scan(s, Parity.AgentParity.StateOf(s)); return; }
			Main.SceneMetrics.ScanAndExportToMain(new SceneMetricsScanSettings { VisualScanArea = null, BiomeScanCenterPositionInWorld = d.Center, ScanOreFinderData = false });
			try { d.UpdateBiomes(); } catch (NullReferenceException) { } // the zone flags are set before its last lines, the screen-filter calls, which a dedicated server has no screen for
		}
	}

	/// <summary>Fishing as a player does it: a rod and bait from the bag, a real bobber, the real catch roll.</summary>
	internal static class AgentFishing
	{
		public static long Casts, Bites, Reels, Catches;
		private static readonly Dictionary<int, int> _line = new(); // levy id -> projectile index of its bobber
		private static MethodInfo _pond;

		/// <summary>The bobber this body has out, or null.</summary>
		public static Projectile LineOf(AgentBody b)
		{
			if (!_line.TryGetValue(b.LevyId, out int i) || i < 0 || i >= Main.maxProjectiles) return null;
			Projectile p = Main.projectile[i];
			if (!p.active || !p.bobber || !p.TryGetGlobalProjectile(out AgentBobberTag t) || t.AgentLevy != b.LevyId) { _line.Remove(b.LevyId); return null; }
			return p;
		}

		/// <summary>Called by the frame for every new projectile a use made: a bobber stays the body's own line (never re-owned to the commander).</summary>
		public static void Adopt(AgentBody b, Projectile p)
		{
			if (!p.TryGetGlobalProjectile(out AgentBobberTag t)) return;
			t.AgentLevy = b.LevyId; _line[b.LevyId] = p.whoAmI; Casts++;
			p.owner = 255; // vanilla's Projectile.Update kills a projectile whose owner slot is inactive; between frames the body's slot is a blank player, so the line is ownerless and takes its slot only inside a frame (WithSlot)
		}

		public static void Reset() => _line.Clear();

		/// <summary>Runs <paramref name="fn"/> with the line owned by the frame's slot (what vanilla's bobber AI, rod use and Kill read), and ownerless again after.</summary>
		public static void WithSlot(Projectile p, Player d, Action fn)
		{
			p.owner = d.whoAmI;
			try { fn(); } finally { if (p.active) p.owner = 255; }
		}

		public static int BestRod(Item[] bag)
		{
			int best = -1;
			for (int i = 0; i < AgentInventory.CursorSlot; i++) { Item it = bag[i]; if (!it.IsAir && it.fishingPole > 0 && (best < 0 || it.fishingPole > bag[best].fishingPole)) best = i; }
			return best;
		}
		public static int FirstBait(Item[] bag)
		{
			for (int i = AgentInventory.AmmoStart; i < AgentInventory.CursorSlot; i++) if (!bag[i].IsAir && bag[i].bait > 0) return i;
			for (int i = 0; i < AgentInventory.MainSlots; i++) if (!bag[i].IsAir && bag[i].bait > 0) return i;
			return -1;
		}

		/// <summary>The dummy's fishing state for a frame, from the body: its zone, its fishing buffs, worn armor and the fishing gear it carries (a levy's accessory slots refuse fishing accessories, so the ones in the bag count).</summary>
		public static void Prepare(AgentBody b, Player d)
		{
			AgentZones.Refresh(b, d);
			d.fishingSkill = 0; d.accFishingLine = false; d.accTackleBox = false; d.accLavaFishing = false; d.accFishingBobber = false; d.sonarPotion = false; d.cratePotion = false;
			var n = b.Npc?.NPC;
			if (n != null) for (int i = 0; i < n.buffType.Length; i++)
				{
					if (n.buffType[i] <= 0) continue;
					if (n.buffType[i] == BuffID.Fishing) d.fishingSkill += 15;
					else if (n.buffType[i] == BuffID.Sonar) d.sonarPotion = true;
					else if (n.buffType[i] == BuffID.Crate) d.cratePotion = true;
				}
			var g = b.Rec.Gear;
			foreach (var a in new[] { g.Head, g.Body, g.Legs }) if (a != null && !a.IsAir && a.type >= ItemID.AnglerHat && a.type <= ItemID.AnglerPants) d.fishingSkill += 5;
			var seen = new HashSet<int>();
			void Gear(Item it)
			{
				if (it == null || it.IsAir || !seen.Add(it.type)) return;
				switch (it.type)
				{
					case ItemID.AnglerEarring: d.fishingSkill += 10; break;
					case ItemID.HighTestFishingLine: d.accFishingLine = true; break;
					case ItemID.TackleBox: d.accTackleBox = true; break;
					case ItemID.LavaFishingHook: d.accLavaFishing = true; break;
					case ItemID.AnglerTackleBag: d.accFishingLine = true; d.accTackleBox = true; d.fishingSkill += 10; break;
					case ItemID.LavaproofTackleBag: d.accFishingLine = true; d.accTackleBox = true; d.fishingSkill += 10; d.accLavaFishing = true; break;
					default: if (IsGlowBobber(it.type)) d.accFishingBobber = true; break;
				}
			}
			foreach (var a in g.Accessories) Gear(a);
			for (int i = 0; i < AgentInventory.MainSlots; i++) Gear(b.Bag[i]);
			if (d.accFishingBobber) d.fishingSkill += 10;
		}
		private static bool IsGlowBobber(int t) => t == ItemID.FishingBobberGlowingStar || t == ItemID.FishingBobberGlowingLava || t == ItemID.FishingBobberGlowingKrypton || t == ItemID.FishingBobberGlowingXenon || t == ItemID.FishingBobberGlowingArgon || t == ItemID.FishingBobberGlowingViolet || t == ItemID.FishingBobberGlowingRainbow || t == ItemID.FishingBobber;

		/// <summary>Runs once a tick per agent body (from the body system): while a line is out, the bobber's real vanilla AI runs in the body's owner frame.</summary>
		public static void TickLine(AgentBody b)
		{
			Projectile p = LineOf(b);
			if (p == null) return;
			var n = b.Npc;
			int rod = BestRod(b.Bag);
			if (n == null || !n.IsAlive || rod < 0) { p.Kill(); _line.Remove(b.LevyId); return; }
			AgentFrame.Run(b, null, null, rod, d =>
			{
				Prepare(b, d);
				WithSlot(p, d, () => { if (p.active) p.VanillaAI(); });
			});
		}

		/// <summary>Kills the line (a bite in the air still lands: the kill is run in the frame, as vanilla's does when the bobber reaches the player).</summary>
		public static void KillLine(AgentBody b)
		{
			Projectile p = LineOf(b); if (p == null) return;
			int rod = BestRod(b.Bag);
			if (rod >= 0 && b.Npc != null && b.Npc.IsAlive && p.ai[1] > 0f) AgentFrame.Run(b, null, null, rod, d => WithSlot(p, d, () => { if (p.active) p.Kill(); }));
			else if (p.active) p.Kill();
			_line.Remove(b.LevyId);
		}

		public static bool Bite(Projectile p) => p.ai[0] == 0f && p.ai[1] < 0f && p.localAI[1] != 0f;

		/// <summary>Vanilla's pond count at a water tile (GetFishingPondState): lava, honey, water tiles, chum.</summary>
		public static bool Pond(int x, int y, out bool lava, out bool honey, out int water)
		{
			lava = honey = false; water = 0;
			try
			{
				_pond ??= typeof(Projectile).GetMethod("GetFishingPondState", BindingFlags.NonPublic | BindingFlags.Static);
				if (_pond == null) return false;
				var args = new object[] { x, y, false, false, 0, 0 };
				_pond.Invoke(null, args);
				lava = (bool)args[2]; honey = (bool)args[3]; water = (int)args[4];
				return true;
			}
			catch (Exception) { return false; }
		}

		/// <summary>The nearest pond with enough water within reach of the body: its surface tile, or null with the reason.</summary>
		public static Point? FindPond(Vector2 from, bool lavaOk, out string why)
		{
			why = null;
			Point f = TileNav.FeetTile(from);
			var cands = new List<(int d, Point p)>();
			for (int x = f.X - 60; x <= f.X + 60; x++)
				for (int y = f.Y - 30; y <= f.Y + 30; y++)
				{
					if (!WorldGen.InWorld(x, y, 5)) continue;
					Tile t = Main.tile[x, y];
					if (t.LiquidAmount < 100 || Main.tile[x, y - 1].LiquidAmount >= 100 || (Main.tile[x, y - 1].HasTile && Main.tileSolid[Main.tile[x, y - 1].TileType] && !Main.tileSolidTop[Main.tile[x, y - 1].TileType])) continue;
					cands.Add((Math.Abs(x - f.X) + Math.Abs(y - f.Y), new Point(x, y)));
				}
			if (cands.Count == 0) { why = "no water within 60 tiles"; return null; }
			cands.Sort((a, c) => a.d.CompareTo(c.d));
			var tried = new HashSet<long>(); int most = 0; string blocked = null;
			foreach (var (d, p) in cands)
			{
				long key = (long)(p.X / 5) * 100000 + p.Y / 4;
				int wl = p.X, wr = p.X; while (wl > p.X - 8 && Main.tile[wl - 1, p.Y].LiquidAmount > 0) wl--; while (wr < p.X + 8 && Main.tile[wr + 1, p.Y].LiquidAmount > 0) wr++;
				if (wr - wl < 7) continue; // a puddle: skipped without the full count
				if (!tried.Add(key) || tried.Count > 40) continue;
				if (!Pond(p.X, p.Y, out bool lava, out bool honey, out int water)) continue;
				most = Math.Max(most, water);
				if (lava && !lavaOk) { blocked = "the nearest pond is lava and the rod and bait can't fish it (needs a lavaproof rod or lava bait)"; continue; }
				if (water >= 75) return p;
			}
			why = blocked ?? $"no pond with 75+ water tiles within 60 tiles (the largest has {most})";
			return null;
		}

		/// <summary>A standing tile within casting range of the water and the cursor point that puts the bobber on it: the bobber's own flight (a straight start, then gravity and drag) is simulated.</summary>
		public static bool Solve(Vector2 muzzleOffsetFrom, Point water, float speed, out Point stand, out Vector2 aim, out float errTiles, Vector2 bodyBottom)
		{
			stand = default; aim = default; errTiles = 99f;
			// the asked tile first, then water a little further in (a cast onto the very lip of the bank clips the ground)
			var targets = new List<Point> { water };
			foreach (int k in new[] { 2, -2, 3, -3, 5, -5, 8, -8, 12, -12 }) { int x = water.X + k; if (WorldGen.InWorld(x, water.Y, 5) && Main.tile[x, water.Y].LiquidAmount >= 100 && Main.tile[x, water.Y - 1].LiquidAmount < 100) targets.Add(new Point(x, water.Y)); }
			int nStand = 0; float bestAny = 99999f; LastSolve = "";
			foreach (var tgt in targets)
			{
				Vector2 target = new Vector2(tgt.X * 16 + 8, tgt.Y * 16 + 6);
				var order = new List<(float d, Point s)>();
				for (int dx = -26; dx <= 26; dx++)
					for (int dy = -8; dy <= 8; dy++)
					{
						int x = tgt.X + dx, y = tgt.Y + dy;
						if (Math.Abs(dx) < 3 || !TileNav.InBounds(x, y) || !TileNav.IsStandable(x, y) || Main.tile[x, y].LiquidAmount >= 128 || Main.tile[x, y - 1].LiquidAmount >= 128) continue;
						order.Add((Vector2.DistanceSquared(TileNav.BottomCentre(x, y), bodyBottom), new Point(x, y)));
					}
				order.Sort((a, c) => a.d.CompareTo(c.d));
				int tries = 0;
				foreach (var (d0, st) in order)
				{
					if (tries++ > 80) break;
					Vector2 from = TileNav.BottomCentre(st.X, st.Y) + new Vector2(0f, -22f);
					nStand++; bool okc = Cast(from, target, speed, out Vector2 a, out float err); if (okc) bestAny = Math.Min(bestAny, err); if (okc && err < 24f) { stand = st; aim = a; errTiles = err / 16f; return true; }
				}
			}
			LastSolve = $"targets {targets.Count}, stands tried {nStand}, best miss {bestAny / 16f:0.0} tiles, speed {speed}";
			return false;
		}
		public static string LastSolve = "";

		/// <summary>The launch direction that lands the bobber nearest the target, with no block in the way; err in pixels at the level of the water's surface.</summary>
		private static bool Cast(Vector2 from, Vector2 target, float speed, out Vector2 aim, out float err)
		{
			aim = default; err = float.MaxValue;
			float dir = Math.Sign(target.X - from.X); if (dir == 0) dir = 1;
			float bestAng = 0f;
			for (int a = -80; a <= 80; a++)
			{
				float ang = dir > 0 ? (float)(a * Math.PI / 180.0) : (float)(Math.PI - a * Math.PI / 180.0);
				Vector2 v = new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * speed, p = from; bool hit = false;
				for (int t = 0; t < 200; t++)
				{
					v.X *= 0.98f; v.Y = Math.Min(15.9f, v.Y + 0.2f); p += v;
					if (Collision.SolidCollision(p - new Vector2(3f, 3f), 6, 6)) { hit = true; break; }
					if (p.Y >= target.Y && v.Y > 0f) break;
				}
				if (hit) continue;
				float e = Math.Abs(p.X - target.X) + Math.Abs(Math.Min(0f, target.Y - p.Y));
				if (e < err) { err = e; bestAng = ang; }
			}
			if (err == float.MaxValue) return false;
			aim = from + new Vector2((float)Math.Cos(bestAng), (float)Math.Sin(bestAng)) * 160f;
			return true;
		}

		/// <summary>The items in the bag and the Void Vault as {type: count}, to read what a catch added.</summary>
		public static Dictionary<int, int> Snapshot(AgentInventory inv)
		{
			var d = new Dictionary<int, int>();
			foreach (var arr in new[] { inv.Inventory, inv.Bank4 }) foreach (var it in arr) if (it != null && !it.IsAir && !it.IsACoin) d[it.type] = d.GetValueOrDefault(it.type) + it.stack;
			return d;
		}
		public static string Gained(Dictionary<int, int> before, Dictionary<int, int> after, out bool crate, out bool quest)
		{
			var parts = new List<string>(); crate = quest = false;
			foreach (var kv in after)
			{
				int diff = kv.Value - before.GetValueOrDefault(kv.Key);
				if (diff <= 0) continue;
				parts.Add(diff + " " + AgentWorld.ItemName(kv.Key));
				if (ItemID.Sets.IsFishingCrate[kv.Key]) crate = true;
				if (Main.anglerQuest >= 0 && Main.anglerQuest < Main.anglerQuestItemNetIDs.Length && kv.Key == Main.anglerQuestItemNetIDs[Main.anglerQuest]) quest = true;
			}
			return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
		}
	}

	// =============================================================================================== Fish / Cast / ReelIn
	/// <summary>
	/// mode "fish": walk to a stand within casting range of a pond, cast, wait for a bite, reel, repeat. "cast": walk, cast and stop (the line then lives on, driven by the body system). "reel": pull the line in now.
	/// The cast and the reel are real <c>Player.ItemCheck</c> uses of the rod (vanilla's own rule: using the rod with a line out pulls it); the line's bite roll is the vanilla bobber AI.
	/// </summary>
	internal sealed class FishAction : AgentAction
	{
		private readonly string _mode; private Point? _water; private readonly int _want, _seconds;
		private int _rod, _phase, _caught, _casts, _bites, _pressTicks, _prevAnim, _settle, _bobberGone; private Walker _w; private Point _wp; private Vector2 _aim; private float _errTiles;
		private Dictionary<int, int> _before; private readonly List<string> _got = new(); private bool _quest, _crate; private string _power = "";
		public FishAction(string mode, Point? water, int catches, int seconds) { _mode = mode; _water = water; _want = Math.Max(1, catches); _seconds = Math.Max(5, seconds); }
		public override string Name => _mode == "fish" ? "fish" : _mode == "cast" ? "cast" : "reel_in";
		public override int MaxTicks => _mode == "reel" ? 60 * 25 : 60 * (_seconds + 90) + 60 * 120;
		private int _startTick;

		public override AgentActionResult Start(AgentBody b)
		{
			_rod = AgentFishing.BestRod(b.Bag);
			if (_mode == "reel")
			{
				Projectile line = AgentFishing.LineOf(b);
				if (line == null) return Fail("no line is out; cast first");
				if (_rod < 0) return Fail("the rod left the bag");
				_before = AgentFishing.Snapshot(b.Inv); _phase = 3;
				return null;
			}
			if (_rod < 0) return Fail("no fishing rod in the bag (any item with fishing power: a Wooden Fishing Pole, a Reinforced Fishing Pole...)");
			if (AgentFishing.FirstBait(b.Bag) < 0) return Fail("no bait in the bag (Master Bait, a worm, a Truffle Worm, a critter...): a line without bait never bites");
			Item rod = b.Bag[_rod];
			bool lavaOk = ItemID.Sets.CanFishInLava[rod.type];
			if (_water.HasValue)
			{
				Point w = _water.Value;
				if (!WorldGen.InWorld(w.X, w.Y, 5) || Main.tile[w.X, w.Y].LiquidAmount == 0) return Fail($"there is no water at ({w.X},{w.Y})");
				// the surface of that column
				while (Main.tile[w.X, w.Y - 1].LiquidAmount > 0) w.Y--;
				if (!AgentFishing.Pond(w.X, w.Y, out bool lava, out bool honey, out int water)) return Fail("could not read the pond");
				if (water < 75) return Fail($"the pond at ({w.X},{w.Y}) holds {water} water tiles; a bobber needs 75 to bite at all (and 300 for full power near the surface)");
				if (lava && !lavaOk) return Fail("that pond is lava: only a lavaproof rod or lava bait can fish it");
				_water = w;
			}
			else
			{
				var p = AgentFishing.FindPond(b.Npc.NPC.Bottom, lavaOk, out string why);
				if (p == null) return Fail("no pond to fish: " + why);
				_water = p;
			}
			if (AgentFishing.LineOf(b) != null) { if (_mode == "cast") return Ok("a line is already out; reel_in pulls it"); _phase = 2; _startTick = 0; return null; }
			if (!AgentFishing.Solve(b.Npc.NPC.Center, _water.Value, Math.Max(1f, rod.shootSpeed), out _wp, out _aim, out _errTiles, b.Npc.NPC.Bottom))
				return Fail($"no spot within 30 tiles of the pond at ({_water.Value.X},{_water.Value.Y}) lets a cast land on it (open ground with a clear throw, not under a roof); build or dig a place to stand by the water");
			_before = AgentFishing.Snapshot(b.Inv);
			if (!Walker.At(b.Npc, _wp, 0, 1)) { _w = new Walker(_wp, 0, 1); _phase = 0; } else _phase = 1;
			return null;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			var n = b.Npc;
			_startTick++;
			Projectile line = AgentFishing.LineOf(b);
			if (_phase == 0)
			{
				Progress = "walking to the shore";
				var r = _w.Step(b);
				if (r == null) return null;
				if (!r.Ok) return Fail("can't reach a place to cast from: " + r.Reason);
				_phase = 1; b.Goal = null;
			}
			if (_rod < 0 || _rod >= AgentInventory.CursorSlot || b.Bag[_rod].IsAir || b.Bag[_rod].fishingPole <= 0) { _rod = AgentFishing.BestRod(b.Bag); if (_rod < 0) return Fail("the rod left the bag"); }
			b.Still = true; b.Goal = null;
			switch (_phase)
			{
				case 1: // cast
				{
					if (line != null) { _phase = 2; _startTick = 0; return null; }
					if (AgentFishing.FirstBait(b.Bag) < 0) return Done(b, "out of bait");
					Progress = "casting";
					int anim = 0; bool press = _pressTicks < 3;
					var o = AgentFrame.Run(b, _aim, null, _rod, d =>
					{
						AgentFishing.Prepare(b, d);
						d.controlUseItem = press; d.controlUseTile = false; if (d.itemAnimation == 0 && press) d.releaseUseItem = true;
						d.ItemCheck(); anim = d.itemAnimation;
					});
					if (!o.Ok) return Fail("the body's hands are busy (no free player slot); try again");
					_pressTicks++;
					bool made = false; if (o.NewShots != null) foreach (var p in o.NewShots) if (p.bobber) made = true;
					if (made)
					{
						_casts++; _settle = 0; _phase = 2; _startTick = 0; _pressTicks = 0;
						if (_mode == "cast") { _phaseAfterCast = true; }
					}
					else if (_pressTicks > 40) return Fail("the rod could not be cast here and now (vanilla refused the use: a line is already out, or a mod's CanUseItem said no)");
					return null;
				}
				case 2: // wait for a bite
				{
					if (line == null) { if (_casts == 0 && _mode == "fish") { _phase = 1; return null; } _phase = 1; return null; } // the line was lost (it dies if it flies too far): cast again
					if (_phaseAfterCast && _mode == "cast")
					{
						if (++_settle < 20) return null; // let the bobber land and float
						Projectile ln = line; Player dm = n.Dummy;
						string note = ln.wet ? "the bobber floats in the water" : "the bobber is in the air or on the ground, not in water yet";
						return Ok($"cast the line toward ({_water.Value.X},{_water.Value.Y}) ({note}); it bites on its own, then use reel_in");
					}
					Progress = $"waiting for a bite ({_startTick / 60} s, {_caught}/{_want} caught)";
					if (AgentFishing.Bite(line)) { AgentFishing.Bites++; _bites++; _phase = 3; return null; }
					if (_startTick > 60 * _seconds) { AgentFishing.KillLine(b); return Done(b, $"no bite in {_seconds} s"); }
					return null;
				}
				case 3: // reel in
				{
					if (line == null) { return Fail("the line is gone"); }
					int anim = 0;
					var o = AgentFrame.Run(b, _aim == default ? (Vector2?)null : _aim, null, _rod, d =>
					{
						AgentFishing.Prepare(b, d);
						d.controlUseItem = true; d.controlUseTile = false; if (d.itemAnimation == 0) d.releaseUseItem = true;
						if (line != null) AgentFishing.WithSlot(line, d, () => d.ItemCheck()); else d.ItemCheck();
						anim = d.itemAnimation;
					});
					if (!o.Ok) return Fail("the body's hands are busy (no free player slot); try again");
					Progress = "reeling in";
					if (line.active && line.ai[0] >= 1f) { AgentFishing.Reels++; _phase = 4; _bobberGone = 0; }
					else if (_startTick > 60 * 20) return Fail("could not reel in (vanilla refused the rod's use)");
					return null;
				}
				case 4: // the bobber flies in and lands the catch
				{
					Progress = "the line is coming in";
					if (line != null) { if (++_bobberGone > 60 * 8) { AgentFishing.KillLine(b); } return null; }
					// the line is back: what came in
					var after = AgentFishing.Snapshot(b.Inv);
					string got = AgentFishing.Gained(_before, after, out bool crate, out bool quest);
					if (got != "nothing") { _caught++; AgentFishing.Catches++; _got.Add(got); if (crate) _crate = true; if (quest) _quest = true; }
					else _got.Add("nothing (the bait was taken or a monster came up)");
					_before = after;
					if (_mode == "reel") return Ok("reeled in: " + got + (quest ? " (that is today's quest fish)" : "") + (crate ? " (a crate: use it to open it)" : ""));
					if (_caught >= _want) return Done(b, null);
					_phase = 1; _startTick = 0; _pressTicks = 0; _prevAnim = 0;
					return null;
				}
			}
			return null;
		}
		private bool _phaseAfterCast;

		private AgentActionResult Done(AgentBody b, string stop)
		{
			string list = _got.Count == 0 ? "nothing" : string.Join("; ", _got);
			string res = $"fished at ({_water?.X},{_water?.Y}): {_casts} cast(s), {_bites} bite(s), {_caught} catch(es): {list}" + (_quest ? " [includes today's Angler quest fish]" : "") + (_crate ? " [a crate]" : "") + (stop != null ? "; stopped: " + stop : "");
			return _caught > 0 ? Ok(res) : Fail(res);
		}

		public override void Cleanup(AgentBody b) { if (_mode == "fish" || _mode == "reel") AgentFishing.KillLine(b); }
	}
}
