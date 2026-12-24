using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// The body of one agent levy (<see cref="IAgentBody"/>). One action runs at a time; it is started by a call (which returns at once: refused with a reason, or accepted) and is then advanced one step a tick
	/// by <see cref="AgentBodySystem"/> until it finishes; the finished result is <see cref="LastResult"/>. Movement goes through the levy's own route planner and goal API (<see cref="SoldierNPC.Agent_Think"/>),
	/// item use through the levy's dummy Player in an owner frame with the agent's inventory lent to it (<see cref="AgentFrame"/>), so vanilla's and mods' own item code runs.
	/// </summary>
	public sealed partial class AgentBody : IAgentBody
	{
		public int LevyId { get; }
		internal AgentBody(int id) { LevyId = id; }

		internal SoldierRecord Rec => RosterSystem.Instance?.FindById(LevyId);
		internal SoldierNPC Npc
		{
			get
			{
				var r = Rec;
				if (r == null || !r.HasBody) return null;
				return Main.npc[r.BodyIndex].ModNPC as SoldierNPC;
			}
		}
		internal AgentInventory Inv { get { var r = Rec; if (r == null) return null; return r.Agent ??= new AgentInventory(); } }

		public Vector2 Position => Npc?.NPC.Center ?? Vector2.Zero;
		public Point FeetTile { get { var n = Npc; return n == null ? new Point(-1, -1) : TileNav.FeetTile(n.NPC.Bottom); } }
		public Item[] Bag => Inv?.Inventory;
		public long Coins => Inv?.CoinValue() ?? 0;
		public int OpenChestIndex { get; internal set; } = -1;

		/// <summary>Armor view: [0..2] head, body, legs; [3..8] the six accessory slots; [9] wings; [10..19] vanity; [20] boots (the levy's own movement slot). References, not copies.</summary>
		public Item[] Armor
		{
			get
			{
				var r = Rec; var a = new Item[32];
				for (int i = 0; i < a.Length; i++) a[i] = new Item();
				if (r == null) return a;
				var g = r.Gear;
				a[0] = g.Head ?? new Item(); a[1] = g.Body ?? new Item(); a[2] = g.Legs ?? new Item();
				for (int i = 0; i < 6 && i < g.Accessories.Length; i++) a[3 + i] = g.Accessories[i] ?? new Item();
				a[9] = g.Wings ?? new Item();
				for (int i = 0; i < 10; i++) a[10 + i] = Inv.Vanity[i];
				a[20] = g.Boots ?? new Item();
				a[31] = Inv.Acc7 ?? new Item(); // the seventh accessory (Master Mode and a used Demon Heart)
				return a;
			}
		}

		// ---------------------------------------------------------------- action state
		private AgentAction _cur;
		public bool IsBusy => _cur != null;
		public string CurrentAction => _cur?.Name;
		/// <summary>The running action's own words on what it is doing (a lab samples it).</summary>
		internal string CurrentProgress => Breath.Surface != null ? Breath.Surface.Progress + (_cur != null ? "; then on with " + _cur.Name : "") : _cur?.Progress;
		/// <summary>The breath guard's state for this body (BreathGuard): the surfacing in hand, the breath_low throttle, the dives an action turned back from.</summary>
		internal readonly BreathGuard.State Breath = new();
		/// <summary>The body is swimming up for air (or breathing at the surface): its action, if any, waits.</summary>
		internal bool Surfacing => Breath.Surface != null;
		public AgentActionResult LastResult { get; private set; }
		/// <summary>A dig_hold or dig_to stood in the world spawn column (within a tile) below the spawn row: its result says if the shaft is a drop there.</summary>
		private bool _dugSpawnColumn;
		/// <summary>Every finished result, newest last (the last 32): a lab and a log read them.</summary>
		public readonly List<string> History = new();

		/// <summary>The agent's own item-use state on the dummy (see <see cref="AgentFrame.UseState"/>); reset at the start of every action.</summary>
		internal AgentFrame.UseState Hands = AgentFrame.UseState.Fresh;

		// what the running action asks of the movement code (read by SoldierNPC.Agent_Think / Agent_Hold)
		internal Vector2? Goal;
		internal bool Still;
		internal Func<SoldierNPC, bool> Kinematic;

		internal bool WantGoal(out Vector2 goal) { goal = Goal ?? default; return Goal.HasValue; }
		internal bool WantStill => Still;
		/// <summary>The running action is a held direction key (hold, or a jump with a direction): the body may step off a ledge (see SoldierNPC.AgentKeyDrop).</summary>
		internal bool KeyDrop { get => KeyDropMode > 0; set => KeyDropMode = value ? 1 : 0; }
		/// <summary>0 no key held; 1 a held key that refuses a drop deeper than a safe fall (the default); 2 the agent asked to drop (hold with drop true): any ledge is walked off.</summary>
		internal int KeyDropMode;
		internal bool KeyDropAny => KeyDropMode >= 2;
		/// <summary>The running action holds the jump key (a hold with jump): every jump from the ground is the full held jump (see SoldierNPC.AgentJumpHeld).</summary>
		internal bool JumpHeld;
		/// <summary>(agent) The running climb jumps as Player.Update does: the speed held at the player's jump speed for the jump's hold, then the coast (LEVY_HELDJUMP); set by the climbs that jump a pillar or a ladder.</summary>
		internal bool HeldJump;
		/// <summary>The goal is a held direction (hold, a jump to a side, dig_hold), not a destination: the body walks that way at once, with no route.</summary>
		internal bool Steer;
		internal bool KinematicTick(SoldierNPC n) => (Kinematic != null && Kinematic(n)) || global::Levy.Common.Agents.Parity.BodyGravity.Hold(n); // PARITY: a gravity-flipped body is carried by the gravity bridge

		/// <summary>Set by the body_* tool call right before it starts an action: when the action runs on past the call, its end is announced to the agent as an action_done or action_failed event.</summary>
		internal bool ToolNext; internal string ToolName; /// <summary>Set for a body action the agent asked for itself (a body_* call or a queue step), not one a script plans.</summary>
		internal bool HandCall; private bool _curTool; private string _curToolName;
		public static long ActionEvents;

		private AgentActionResult Begin(AgentAction a)
		{
			bool byTool = ToolNext; string toolName = ToolName; ToolNext = false; HandCall = false;
			var r = Rec;
			if (r == null) return AgentActionResult.Fail("no levy with id " + LevyId);
			if (!AgentSwitch.Body(r)) return AgentActionResult.Fail("agent mode is off for this levy (needs the master switch, config AgentMode or env LEVY_AGENTMODE=1, and the record's AgentMode flag)");
			var n = Npc;
			if (n == null) return AgentActionResult.Fail(r.Dead ? $"the body is dead; it respawns in about {Math.Max(1, r.RespawnTimer / 60)} s" : r.Reserve ? "the levy is in reserve (no body); recall it first" : "the levy has no body in the world yet");
			if (n.Par != null && n.Par.GravDir < 0 && global::Levy.Common.Agents.Parity.BodyGravity.Refuses(a.Name)) return AgentActionResult.Fail($"{a.Name} walks on the floor and gravity is flipped: flip_gravity back first, or walk_ceiling along the ceiling");
			if (_cur != null) return AgentActionResult.Fail($"the body is busy with {_cur.Name}: wait for it to end (script_status shows how far it is), or call cancel_action to stop it");
			Link.AgentRegistry.ByLevy(LevyId)?.NewActionBounds();
			LastResult = null; Hands = AgentFrame.UseState.Fresh; _dugSpawnColumn = false;
			AgentActionResult res;
			int prevLava = TileNav.LavaAllow; TileNav.LavaAllow = n.Par?.LavaAllow ?? 0; // PARITY: a lava-proof body's own tile questions (stand here? route?) see lava as open
			try { res = a.Start(this); }
			catch (Exception e) { res = AgentActionResult.Fail(a.Name + " failed: " + Link.AgentHttpServer.Plain(e)); }
			finally { TileNav.LavaAllow = prevLava; }
			if (res != null) { End(a, res); return res; }
			_cur = a; _curTool = byTool; _curToolName = toolName ?? a.Name;
			return AgentActionResult.Success("started " + a.Name + (byTool ? ": it ends with an action_done or action_failed event" : ""));
		}

		private void End(AgentAction a, AgentActionResult res, bool quiet = false)
		{
			bool announce = _curTool && !quiet && ReferenceEquals(a, _cur); string toolName = _curToolName; _curTool = false;
			_cur = null; Goal = null; Still = false; Kinematic = null; KeyDropMode = 0; JumpHeld = false; Steer = false; HeldJump = false;
			res = SpawnShaftWarning(a, res);
			LastResult = res;
			History.Add(a.Name + ": " + res); if (History.Count > 32) History.RemoveAt(0);
			try { a.Cleanup(this); } catch (Exception) { }
			Npc?.AgentSettle();
			if (announce) Announce(toolName ?? a.Name, res);
		}

		/// <summary>A dig that went down the world spawn column ends with one sentence on the drop it left there (a fall a body takes unhurt is not news). The dig is never blocked.</summary>
		private AgentActionResult SpawnShaftWarning(AgentAction a, AgentActionResult res)
		{
			try
			{
				bool dug = _dugSpawnColumn; _dugSpawnColumn = false;
				if (!dug || !AgentSafeRespawn.DigWarnOn || res == null || (a.Name != "dig_hold" && a.Name != "dig_to") || !SoldierNPC.AgentFallDamageEnabled) return res;
				int d = AgentSafeRespawn.SpawnDrop();
				if (d <= AgentSafeRespawn.FreeFall) return res;
				string w = d == int.MaxValue ? "an open drop" : $"a {d}-tile drop";
				return new AgentActionResult { Ok = res.Ok, Reason = res.Reason + $" This shaft opens {w} under the spawn point." };
			}
			catch (Exception) { return res; }
		}

		/// <summary>The explicit end of a hand-started body action: an action_done event with what happened, or an action_failed event with the reason.</summary>
		private void Announce(string name, AgentActionResult res)
		{
			try
			{
				var ag = Link.AgentRegistry.ByLevy(LevyId); if (ag == null) return;
				ActionEvents++;
				Link.AgentRegistry.Emit(ag, res.Ok ? "action_done" : "action_failed", $"{name} {(res.Ok ? "done" : "failed")}: {res.Reason}", new Newtonsoft.Json.Linq.JObject { ["action"] = name, ["ok"] = res.Ok, ["reason"] = res.Reason });
			}
			catch (Exception) { }
		}

		public void Cancel()
		{
			if (_cur == null) return;
			End(_cur, AgentActionResult.Fail(_cur.Name + " cancelled"), true); // whoever cancelled it knows
		}

		/// <summary>One step of the running action (called once a tick by <see cref="AgentBodySystem"/>).</summary>
		/// <summary>(agent) The way the body came, for return_home (LEVY_BREADCRUMB).</summary>
		internal readonly Trail Trail = new();

		internal void Tick()
		{
			var n = Npc;
			try { Trail.Tick(this, n); } catch (Exception) { }
			if (OpenChestIndex != -1 && (n == null || !ChestInReach(n, OpenChestIndex, 1))) CloseChestNow();
			if (BreathTick(n)) return;   // (BREATH) up for air: the action waits
			if (_cur == null) return;
			if (n == null || !n.IsAlive) { End(_cur, AgentActionResult.Fail(_cur.Name + " stopped: the body died")); return; }
			if (!AgentSwitch.Body(Rec)) { End(_cur, AgentActionResult.Fail(_cur.Name + " stopped: agent mode was switched off")); return; }
			AgentActionResult res;
			if (AgentSafeRespawn.DigWarnOn && !_dugSpawnColumn && (_cur.Name == "dig_hold" || _cur.Name == "dig_to")) { var f = FeetTile; if (Math.Abs(f.X - Main.spawnTileX) <= 1 && f.Y >= Main.spawnTileY) _dugSpawnColumn = true; }
			try { _cur.Age++; res = _cur.Tick(this); }
			catch (Exception e) { res = AgentActionResult.Fail(_cur.Name + " failed: " + Link.AgentHttpServer.Plain(e)); }
			if (res == null && _cur != null && _cur.Age > _cur.MaxTicks) res = AgentActionResult.Fail(_cur.Name + " timed out after " + _cur.MaxTicks / 60 + " s" + (_cur.Progress != null ? " (" + _cur.Progress + ")" : ""));
			if (res != null && _cur != null) End(_cur, res);
		}

		/// <summary>
		/// BREATH: a player's breath reflex, ahead of the action (<see cref="BreathGuard"/>). Under water with the breath down to what the nearest air takes (and a margin), the body swims up to it and breathes until the
		/// meter is full, then the action goes on from there (<see cref="AgentAction.Resume"/>); an idle body or a script between steps comes up the same way. The agent's own held keys (hold, jump) are left alone: the
		/// breath_low event tells it. An action whose dives turn back three times from the same place ends, failed, with the reason: the way is longer under water than one breath.
		/// True while the body is taken for air this tick.
		/// </summary>
		private bool BreathTick(SoldierNPC n)
		{
			var st = Breath;
			if (n == null || !n.IsAlive || !n.AgentBodyOn) { st.Surface = null; return false; }
			try { BreathGuard.MaybeEvent(this, n, st); } catch (Exception e) { Link.AgentFault.Log("the breath event", e); }
			var ab = n.AgentAbilities; if (ab != null) { BreathGuard.Budget(n, out int dvMax, out int dvSpent); ab.AgentDiveTicks = dvMax; ab.AgentDiveSpent = dvSpent; }   // the planners' dive limit (LEVY_BREATHPLAN)
			if (!BreathGuard.On) return false;
			uint now = Main.GameUpdateCount;
			if (st.Surface != null)
			{
				bool done; string why;
				try { done = st.Surface.Tick(this, n, out why); } catch (Exception e) { done = true; why = "failed: " + Link.AgentHttpServer.Plain(e); }
				if (!done) return true;
				var sf = st.Surface; st.Surface = null; Goal = null; Steer = false; Still = false; st.Cooldown = now + 60;
				if (sf.Pace > 0f) st.Pace = Math.Max(0.8f, 0.5f * st.Pace + 0.5f * sf.Pace);   // the body's own pace for the next turn
				BreathGuard.Note($"surface {(_cur?.Name ?? "idle")}: {why} after {sf.Ticks} ticks (from ({sf.From.X},{sf.From.Y}))");
				if (_cur == null) return true;
				if (ReferenceEquals(st.DivesFor, _cur) && st.DiveSpots.Count >= 3)
				{
					// three dives in a row that turned back no nearer the action's goal (or, with no one goal, from the same spot): one breath does not carry the body there
					var sp = st.DiveSpots; int k = sp.Count; bool same = true; var hg = _cur.HeadedTo;
					if (hg is Point gp) { float D(Point p) => Vector2.Distance(p.ToVector2(), gp.ToVector2()); same = D(sp[k - 1]) > D(sp[k - 3]) - 1.5f && D(sp[k - 2]) > D(sp[k - 3]) - 1.5f; }
					else for (int i = k - 3; i < k && same; i++) for (int j = i + 1; j < k; j++) if (Math.Max(Math.Abs(sp[i].X - sp[j].X), Math.Abs(sp[i].Y - sp[j].Y)) > 4) { same = false; break; }
					if (same)
					{
						BreathGuard.Futile++; var p0 = sp[k - 1];
						End(_cur, AgentActionResult.Fail($"{_cur.Name} stopped: the way goes further under water than one breath carries (three dives turned back for air at ({p0.X},{p0.Y}), none of them nearer the goal). A player needs Gills, a Diving Helmet or another way round"));
						return true;
					}
				}
				AgentActionResult r;
				try { r = _cur.Resume(this); } catch (Exception e) { r = AgentActionResult.Fail(_cur.Name + " failed: " + Link.AgentHttpServer.Plain(e)); }
				if (r != null && _cur != null) End(_cur, r);
				return true;
			}
			if (!st.Force && (now < st.NextCheck || now < st.Cooldown)) return false;
			st.NextCheck = now + 6;
			if (_cur is HoldAction || _cur is JumpAction) return false;   // the agent's own keys: a player holding them decides; the event tells it
			bool want;
			float wayTicks = 0f;
			try { want = BreathGuard.WantAir(n, st, out wayTicks, out _); } catch (Exception e) { Link.AgentFault.Log("the breath guard", e); want = false; }
			if (!want) return false;
			var from = FeetTile;
			bool back = false; try { back = _cur != null && _cur.BackToFace; } catch (Exception) { }
			st.Surface = new SurfaceAction(st.Way, from, back, wayTicks); BreathGuard.Surfacings++;
			if (_cur != null) { if (!ReferenceEquals(st.DivesFor, _cur)) { st.DivesFor = _cur; st.DiveSpots.Clear(); } st.DiveSpots.Add(from); }
			BreathGuard.Meter(n, out int full, out int left, out _);
			BreathGuard.Note($"surface {(_cur?.Name ?? "idle")}: up from ({from.X},{from.Y}) with {left}/{full} ticks of breath, air at ({st.Surface.Air.X},{st.Surface.Air.Y}) {st.Way.Count} steps");
			try { st.Surface.Tick(this, n, out _); } catch (Exception) { }
			return true;
		}

		/// <summary>Starts an action built outside this folder (the mining-claim workers' tunnel, Common/Work); the same refusals as every other call.</summary>
		internal AgentActionResult BeginWork(AgentAction a) => Begin(a);

		// ---------------------------------------------------------------- the interface
		public AgentActionResult GoTo(Point tile, bool walkOnly = false) => Begin(walkOnly || !TravelAction.On ? new GoToAction(tile, 0) : new TravelAction(tile));
		public AgentActionResult GoNear(Point tile, int reachTiles = 4, bool walkOnly = false) => Begin(walkOnly || !TravelAction.On ? new GoToAction(tile, Math.Max(1, reachTiles)) : new TravelAction(tile, Math.Max(1, reachTiles)));
		public AgentActionResult Mine(Point tile, bool wall = false) => Begin(new MineAction(tile, wall) { Approach = true });
		public AgentActionResult Place(Point tile, int itemType) => Begin(new PlaceAction(tile, itemType) { Near = HandCall });
		public AgentActionResult OpenChest(int chestIndex) => Begin(new OpenChestAction(chestIndex));
		public AgentActionResult TakeFromChest(int chestIndex, int slot, int count) => Begin(new SeqAction("take", new OpenChestAction(chestIndex, true), new ChestMoveAction(chestIndex, slot, count, true)));
		public AgentActionResult PutInChest(int chestIndex, int bagSlot) => Begin(new SeqAction("put", new OpenChestAction(chestIndex, true), new ChestMoveAction(chestIndex, bagSlot, -1, false)));
		public AgentActionResult UseItem(int bagSlot = -1, Vector2? target = null, int? targetAgentLevyId = null)
		{
			if (bagSlot < 0)
			{
				if (SelectedSlot < 0) return AgentActionResult.Fail("no bag slot given and none selected: give bag_slot (see status for the bag), or select a slot first");
				bagSlot = SelectedSlot;
			}
			if (!target.HasValue && AimPoint.HasValue) target = AimPoint;
			return Begin(new UseItemAction(bagSlot, target, targetAgentLevyId));
		}
		public AgentActionResult Craft(int recipeIndex, int times) => Begin(new CraftAction(recipeIndex, times));
		public AgentActionResult Buy(int npcIndex, int shopSlot, int count) => Begin(new SeqAction("buy", new WalkToNpcAction(npcIndex), new ShopAction(npcIndex, shopSlot, count, true)));
		public AgentActionResult Sell(int npcIndex, int bagSlot) => Begin(new SeqAction("sell", new WalkToNpcAction(npcIndex), new ShopAction(npcIndex, bagSlot, -1, false)));
		public AgentActionResult Equip(int bagSlot, int equipSlot) => Begin(new EquipAction(bagSlot, equipSlot));
		public AgentActionResult CloseChest() { if (OpenChestIndex < 0) return AgentActionResult.Fail("no chest is open"); CloseChestNow(); return AgentActionResult.Success("closed"); }

		// ---- additions beyond the core interface ----
		/// <summary>Walks toward a tile, mining a two-high passage through whatever is in the way (stairs up, a shaft down). Uses the best pickaxe in the bag.</summary>
		public AgentActionResult DigTo(Point tile) => Begin(new DigToAction(tile));
		/// <summary>The same dig for the scripts (explore, mine_until, the climb's stairs): a dark tunnel gets torches from the bag as a player digging one would put up (see TorchKeeper).</summary>
		internal AgentActionResult DigToLit(Point tile) => Begin(new DigToAction(tile, true));
		/// <summary>Lays platforms (or another placeable, e.g. wood blocks) along the floor row toward a tile across a gap, walking onto each as it goes.</summary>
		public AgentActionResult BridgeTo(Point tile, int itemType = 0) => Begin(new BridgeAction(tile, itemType));
		/// <summary>Climbs by building: a platform over the head, a jump up onto it, repeated.</summary>
		public AgentActionResult BuildUp([AgentParam("how many tiles to climb")] int tiles, [AgentParam("the platform or block to use, by name (e.g. 'Wood Platform', 'Dirt Block'); omit for any platform in the bag, else any solid block")] string item = null)
		{
			int type = 0;
			if (!string.IsNullOrWhiteSpace(item)) { var t = RecipeBook.Resolve(item, out string why); if (t == null) return AgentActionResult.Fail(why); type = t[0]; }
			if (ClimbUpAction.Wants(this, type)) return Begin(new ClimbUpAction(tiles, type)); // rope in the bag: hang it and climb it, platforms (then blocks) when it cannot hang
			if (!ClimbUpAction.HasPlatform(this, type) && PillarUpAction.HasBlocks(this, type)) return Begin(new PillarUpAction(tiles, type)); // no platforms: pillar up with blocks, as a player does
			return Begin(new BuildUpAction(tiles, type));
		}
		/// <summary>Climbs a rope or chain the body stands at, up (negative) or down (positive) by up to <paramref name="tiles"/> tiles.</summary>
		public AgentActionResult ClimbRope(int tiles) => Begin(new ClimbRopeAction(tiles));
		/// <summary>Inventory housekeeping without walking: "trash" (bag slot), "favorite" / "unfavorite" (bag slot), "sort", "quickstack" and "depositall" (into the open chest or bank, or every chest within 12 tiles for quickstack), "loadout" (0..2 in the slot argument: the 1.4 equipment loadouts).</summary>
		public AgentActionResult Inventory(string op, int bagSlot = -1) => Begin(new InventoryAction(op, bagSlot));
		/// <summary>Swaps two bag slots (moving an item to the hotbar or the ammo slots).</summary>
		public AgentActionResult MoveSlot(int fromSlot, int toSlot) => Begin(new InventoryAction("move", fromSlot, toSlot));
		/// <summary>Sets the bed spawn point at a bed (the bed's tile), as a player's right-click on a bed does; vanilla's rule: the bed must be in valid housing.</summary>
		public AgentActionResult SetSpawn(Point bedTile) => Begin(new SetSpawnAction(bedTile));
		/// <summary>A player's right-click on a tile (walks within reach): a door, a lever or switch, a buff station, a mod tile's RightClick.</summary>
		public AgentActionResult Interact(Point tile) => Begin(new InteractAction(tile));
		/// <summary>Vanilla's housing query on the room around a tile (no walking): whether a town NPC could live there, and what is missing.</summary>
		public AgentActionResult HousingQuery(Point tile) => Begin(new HousingAction(tile));
		/// <summary>Talks to a town NPC for a service: "heal" (the Nurse, paid), "reforge" (the Goblin Tinkerer, a bag slot, paid).</summary>
		public AgentActionResult Service(int npcIndex, string service, int bagSlot = -1) => Begin(new SeqAction(service, new WalkToNpcAction(npcIndex), new ServiceAction(npcIndex, service, bagSlot)));

		// ---------------------------------------------------------------- chests
		/// <summary>The tile a personal bank is opened at, as vanilla's chest indices: -2 Piggy Bank, -3 Safe, -4 Defender's Forge, -5 Void Vault.</summary>
		internal static int BankTile(int idx) => idx switch { -2 => TileID.PiggyBank, -3 => TileID.Safes, -4 => TileID.DefendersForge, -5 => TileID.VoidVault, _ => -1 };
		internal static string BankName(int idx) => idx switch { -2 => "Piggy Bank", -3 => "Safe", -4 => "Defender's Forge", -5 => "Void Vault", _ => "chest " + idx };

		/// <summary>The items of a world chest (index 0+) or of this agent's own bank (-2..-5); null when there is none.</summary>
		internal Item[] ChestItems(int idx)
		{
			if (idx >= 0) return idx < Main.maxChests && Main.chest[idx] != null ? Main.chest[idx].item : null;
			var inv = Inv; if (inv == null) return null;
			return idx switch { -2 => inv.Bank, -3 => inv.Bank2, -4 => inv.Bank3, -5 => inv.Bank4, _ => null };
		}

		internal static bool ChestInReach(SoldierNPC n, int chest, int slack = 0)
		{
			if (chest < 0)
			{
				var ai = n.Record?.Agent; // a Money Trough in the bag is the Piggy Bank anywhere; a Void Bag is the Void Vault anywhere
				if (ai != null && ((chest == -2 && ai.HasMoneyTrough) || (chest == -5 && ai.HasVoidBag))) return true;
				int type = BankTile(chest); if (type < 0) return false;
				Point f = TileNav.FeetTile(n.NPC.Bottom);
				for (int x = f.X - 8; x <= f.X + 8; x++) for (int y = f.Y - 8; y <= f.Y + 4; y++)
						if (WorldGen.InWorld(x, y, 2) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type && AgentWorld.InReach(n.NPC.position, x, y, slack)) return true;
				return false;
			}
			if (chest >= Main.maxChests || Main.chest[chest] == null) return false;
			var c = Main.chest[chest];
			Vector2 tl = n.NPC.position;
			for (int dx = 0; dx < 2; dx++) for (int dy = 0; dy < 2; dy++) if (AgentWorld.InReach(tl, c.x + dx, c.y + dy, slack)) return true;
			return false;
		}

		internal void CloseChestNow()
		{
			if (OpenChestIndex >= 0) AgentBodySystem.ChestLocks.Remove(OpenChestIndex);
			OpenChestIndex = -1;
		}

		/// <summary>Short status line: where, what is running, the last result.</summary>
		public override string ToString()
		{
			var n = Npc;
			return $"agent levy {LevyId} at {(n == null ? "-" : FeetTile.ToString())} {(IsBusy ? "busy:" + CurrentAction : "idle")} last={LastResult}";
		}
	}
}
