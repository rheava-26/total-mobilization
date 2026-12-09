using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents;
using Levy.Common.Agents.Body;
using Levy.Common.Movement;
using Levy.Common.Net;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Util;
using Levy.Content.NPCs;
using Levy.Content.TileEntities;

namespace Levy.Common.Work
{
	/// <summary>
	/// The work detail: levies on a Work order dig a Mining Claim. This ticks them (server / single player only; with no claim and no worker it returns at the first line).
	/// A worker is an ordinary levy that borrows the agent body's hands (walk, mine, place, chests; <see cref="AgentSwitch.Body"/>) without agent mode: it keeps its own inventory (<see cref="SoldierRecord.Agent"/>),
	/// takes a pickaxe from its home Armory, looks only at what its eyes reach (<see cref="ClaimSight"/>), explores open ground first, tunnels only when nothing open is left (<see cref="WorkMap"/>) and
	/// hauls what it dug by the claim's rule. Its combat brain is untouched: it defends itself where it stands and is never led away from its work by a chase (the Work order is a leashed Hold).
	/// </summary>
	public sealed class WorkSystem : ModSystem
	{
		public const int CarrySlots = 30, ThinkTicks = 20, LookTicks = 20, ReportTicks = 60 * 20;

		public enum Kind : byte { None, Mine, Explore, Tunnel, Bridge, Haul, Retreat, Travel, Collect, Torch }

		internal sealed class Worker
		{
			public int Id, ClaimId;
			public WorkMap Map;
			public uint NextThink, NextLook, LastReport, NextPickMsg, NoToolSince;
			public string Status = "starting";
			public Kind Doing;
			public Point Target; public int TargetIndex = -1;
			public AgentActionResult SeenResult;
			public int Fails, HaulFails, Mined, DugTiles, WalkedTiles;
			public bool Retreating, Done, Full;
			public int SeenRevisionAtDone = -1;
			public Point LastFeet; public Point LastTorch = new Point(-9999, -9999);
			public readonly Dictionary<int, int> Hauled = new();
			public uint BridgeBanUntil, TunnelBanUntil;
			public string HaulTo = "";
			public int ReachFailsInRow;
			public string Why = "", LastFail = "";
			public readonly Dictionary<int, int> CollectTries = new();
		}

		internal static readonly Dictionary<int, Worker> Workers = new();
		private static readonly Dictionary<long, int> _reserved = new();
		private static bool _scanned;
		private static int _floodBudget;
		public static long Ticks, Decisions, Floods, Tunnels, Scans;

		public override void Load() { LevyPackets.Register(LevyPacket.WorkAssign, OnWorkAssign); WorkChat.Load(); }
		public override void Unload() { Workers.Clear(); _reserved.Clear(); WorkChat.Unload(); }
		public override void OnWorldLoad() { Workers.Clear(); _reserved.Clear(); _scanned = false; }
		public override void OnWorldUnload() { Workers.Clear(); _reserved.Clear(); _scanned = false; }

		public static bool IsWorker(SoldierRecord r) => r != null && r.Order == SoldierOrder.Work && r.WorkClaim >= 0;
		public static int WorkersOn(int claimId) { int n = 0; foreach (var w in Workers.Values) if (w.ClaimId == claimId) n++; return n; }

		/// <summary>The line the levy panel and the order status show for a working levy.</summary>
		public static string StatusOf(SoldierRecord r)
		{
			if (!IsWorker(r)) return "";
			string claim = (ClaimSystem.Get(r.WorkClaim)?.Name) ?? ("Mining Claim " + (r.WorkClaim + 1));
			if (Workers.TryGetValue(r.Id, out var w)) return LevyUtil.T("Work.Status", claim, w.Status);
			return LevyUtil.T("Work.StatusPlain", claim);
		}

		// ------------------------------------------------------------------ assignment
		private static void OnWorkAssign(System.IO.BinaryReader r, int whoAmI)
		{
			int id = r.ReadInt32(), claim = r.ReadInt32();
			if (Main.netMode != NetmodeID.Server || whoAmI < 0 || whoAmI >= Main.maxPlayers || !Main.player[whoAmI].active) return;
			AssignFrom(Main.player[whoAmI], id, claim);
		}

		/// <summary>One levy of the commander takes a claim (or leaves it for the army with -1). Server / single player.</summary>
		public static bool AssignFrom(Player commander, int soldierId, int claimId)
		{
			var roster = RosterSystem.Instance; var rec = roster?.FindById(soldierId);
			if (rec == null || commander == null || rec.CommanderName != commander.name) return false;
			if (claimId < 0) { ReleaseToArmy(rec, SoldierOrder.Follow); return true; }
			var c = ClaimSystem.Get(claimId); if (c == null) return false;
			return Assign(rec, c, commander);
		}

		public static bool Assign(SoldierRecord rec, Claim c, Player commander)
		{
			if (rec.Reserve) { RosterSystem.SendToPlayer(commander, LevyUtil.T("Roster.InReserve", rec.Name)); return false; }
			if (MutinySystem.IsMutinous(rec)) return false;
			if (!(rec.Order == SoldierOrder.Work && rec.WorkClaim == c.Id) && WorkersOn(c.Id) >= c.Workers) { RosterSystem.SendToPlayer(commander, LevyUtil.T("Work.Full", c.Name, c.Workers), new Color(255, 200, 120)); return false; }
			rec.WorkClaim = c.Id; rec.Order = SoldierOrder.Work; rec.StoodDown = false; rec.Agent ??= new AgentInventory();
			var body = rec.HasBody ? Main.npc[rec.BodyIndex].ModNPC as SoldierNPC : null;
			if (body != null) body.ReceiveOrder(SoldierOrder.Work); else rec.HoldPos = c.Center;
			Workers[rec.Id] = new Worker { Id = rec.Id, ClaimId = c.Id };
			WorkChat.Say(rec, LevyUtil.T("Work.Assigned", c.Name), commander);
			RosterSystem.Instance?.SendRosterSnapshot();
			return true;
		}

		/// <summary>The nearest free regulars of the sender (or every regular its orders reach, for the squad) take the claim, up to the claim's worker count.</summary>
		public static void SendWorkers(Player commander, Claim c, bool squad)
		{
			var roster = RosterSystem.Instance; if (roster == null || commander == null || c == null) return;
			int have = WorkersOn(c.Id), want = c.Workers - have;
			if (want <= 0) { RosterSystem.SendToPlayer(commander, LevyUtil.T("Work.Full", c.Name, c.Workers), new Color(255, 200, 120)); return; }
			var cand = new List<(float d, SoldierRecord r)>();
			foreach (var r in roster.Regulars)
			{
				if (r.CommanderName != commander.name || r.Reserve || IsWorker(r) || MutinySystem.IsMutinous(r) || (r.AgentMode && global::Levy.Common.Agents.Body.AgentSwitch.Master)) continue; // an agent body is never sent to a claim
				float d = r.HasBody ? Vector2.Distance(Main.npc[r.BodyIndex].Center, commander.Center) / 16f : 9999f;
				if (squad && d > LevyConstants.OrderRadius && !global::Levy.Content.Items.CommandRadio.Has(commander)) continue;
				cand.Add((d, r));
			}
			cand.Sort((a, b) => a.d.CompareTo(b.d));
			int sent = 0;
			foreach (var (d, r) in cand) { if (sent >= want) break; if (Assign(r, c, commander)) sent++; }
			if (sent == 0) RosterSystem.SendToPlayer(commander, LevyUtil.T("Work.NoneFree"), new Color(255, 200, 120));
		}

		/// <summary>A claim's rules changed: every worker plans again.</summary>
		public static void ClaimChanged(Claim c) { c.Sight?.Rescan(); foreach (var w in Workers.Values) if (w.ClaimId == c.Id) { w.Map = null; w.Done = false; w.NextThink = 0; } }

		/// <summary>A claim was deleted: its workers go back to the army.</summary>
		public static void ClaimRemoved(int id)
		{
			var roster = RosterSystem.Instance; if (roster == null) return;
			foreach (var r in roster.Regulars.ToList()) if (r.Order == SoldierOrder.Work && r.WorkClaim == id) ReleaseToArmy(r, SoldierOrder.Follow);
		}

		/// <summary>Takes a levy off its claim: its work stops, its tools and loot go back to the Armory (or the ground at its feet), and it takes <paramref name="order"/>.</summary>
		public static void ReleaseToArmy(SoldierRecord rec, SoldierOrder order)
		{
			if (rec == null) return;
			Stand_Down(rec);
			rec.Order = order; rec.WorkClaim = -1; rec.StoodDown = order == SoldierOrder.ReturnToBarracks;
			var body = rec.HasBody ? Main.npc[rec.BodyIndex].ModNPC as SoldierNPC : null;
			body?.ReceiveOrder(order);
			RosterSystem.Instance?.SendRosterSnapshot();
		}

		/// <summary>Cleanup shared by every way a levy stops working (any other order, a deleted claim, a discharge).</summary>
		private static void Stand_Down(SoldierRecord rec)
		{
			Workers.Remove(rec.Id);
			foreach (var k in _reserved.Where(kv => kv.Value == rec.Id).Select(kv => kv.Key).ToList()) _reserved.Remove(k);
			try { AgentBodySystem.Controller(rec.Id).Cancel(); AgentBodySystem.Controller(rec.Id).CloseChestNow(); } catch (Exception) { }
			if (rec.Agent == null || rec.AgentMode) return; // an agent body keeps its own bag
			var arm = HomeArmory(rec);
			var body = rec.HasBody ? Main.npc[rec.BodyIndex] : null;
			for (int i = 0; i < AgentInventory.MainSlots; i++)
			{
				var it = rec.Agent.Inventory[i]; if (it == null || it.IsAir) continue;
				rec.Agent.Inventory[i] = new Item();
				if (!Stash(arm, it) && body != null) { int k = Item.NewItem(body.GetSource_Misc("LevyWork"), body.Hitbox, it); if (k >= 0 && k < Main.maxItems) AgentBodySystem.AgentThrown.Add(k); }
			}
			rec.Agent = null; // a levy that is not working carries nothing (agent bodies never come through here: they keep theirs)
		}

		// ------------------------------------------------------------------ the armory (tools and supplies)
		internal static ArmoryTE HomeArmory(SoldierRecord rec)
		{
			var s = SettlementSystem.Instance; if (s == null) return null;
			var b = s.GetBarracks(rec.HomeBarracksId);
			var a = b != null ? s.LinkedArmory(b) : null;
			if (a == null && rec.HasBody) a = s.NearestArmory(Main.npc[rec.BodyIndex].Center, 600);
			return a;
		}

		private static bool Stash(ArmoryTE arm, Item it)
		{
			if (arm == null || it == null || it.IsAir) return false;
			var st = arm.Storage;
			for (int i = 0; i < st.Length && !it.IsAir; i++) if (!st[i].IsAir && st[i].type == it.type && st[i].prefix == it.prefix && st[i].stack < st[i].maxStack) { int mv = Math.Min(it.stack, st[i].maxStack - st[i].stack); st[i].stack += mv; it.stack -= mv; }
			for (int i = 0; i < st.Length && it.stack > 0; i++) if (st[i] == null || st[i].IsAir) { st[i] = it.Clone(); it.stack = 0; }
			arm.MarkDirty();
			return it.stack <= 0;
		}

		/// <summary>Takes up to <paramref name="count"/> of the best matching item out of the home Armory's storage (best by <paramref name="score"/>).</summary>
		private static int Draw(SoldierRecord rec, Func<Item, int> score, int count, AgentInventory into)
		{
			var arm = HomeArmory(rec); if (arm == null) return 0;
			var st = arm.Storage; int got = 0;
			while (got < count)
			{
				int bi = -1, bs = 0;
				for (int i = 0; i < st.Length; i++) { var it = st[i]; if (it == null || it.IsAir) continue; int sc = score(it); if (sc > bs) { bs = sc; bi = i; } }
				if (bi < 0) break;
				int take = Math.Min(count - got, st[bi].stack);
				var one = st[bi].Clone(); one.stack = take;
				st[bi].stack -= take; if (st[bi].stack <= 0) st[bi].TurnToAir();
				var left = into.AddToBag(one);
				if (!left.IsAir) { Stash(arm, left); take -= left.stack; if (take <= 0) break; }
				got += take;
			}
			if (got > 0) arm.MarkDirty();
			return got;
		}

		public static bool IsSupply(Item it)
			=> it != null && !it.IsAir && (ItemID.Sets.Torches[it.type] || it.type == ItemID.Rope || it.type == ItemID.VineRope || it.type == ItemID.SilkRope || it.type == ItemID.WebRope || (it.createTile >= 0 && TileID.Sets.Platforms[it.createTile]));
		public static bool IsTool(Item it) => it != null && !it.IsAir && (it.pick > 0 || it.axe > 0 || it.hammer > 0);
		public static bool IsLoot(Item it) => it != null && !it.IsAir && !IsTool(it) && !IsSupply(it);

		private static int LootSlots(AgentInventory inv) { int n = 0; for (int i = 0; i < AgentInventory.MainSlots; i++) if (IsLoot(inv.Inventory[i])) n++; return n; }

		// ------------------------------------------------------------------ tick
		public override void PostUpdateNPCs()
		{
			if (Main.netMode == NetmodeID.MultiplayerClient) return;
			if (Workers.Count == 0 && ClaimSystem.All.Count == 0 && _scanned) return; // no claims, no workers: nothing to do, ever
			var roster = RosterSystem.Instance; if (roster == null) return;
			if (!_scanned)
			{
				_scanned = true;
				foreach (var r in roster.Regulars)
				{
					if (r.Order != SoldierOrder.Work) continue;
					if (ClaimSystem.Get(r.WorkClaim) == null) { r.Order = SoldierOrder.Follow; r.WorkClaim = -1; continue; }
					Workers[r.Id] = new Worker { Id = r.Id, ClaimId = r.WorkClaim };
					r.Agent ??= new AgentInventory();
				}
			}
			if (Workers.Count == 0) return;
			uint now = Main.GameUpdateCount; Ticks++; _floodBudget = 1;
			List<int> gone = null;
			foreach (var kv in Workers)
			{
				var w = kv.Value; var rec = roster.FindById(w.Id);
				var claim = ClaimSystem.Get(w.ClaimId);
				if (rec == null || rec.Order != SoldierOrder.Work || rec.WorkClaim != w.ClaimId || claim == null) { (gone ??= new()).Add(w.Id); continue; }
				try { Tick(w, rec, claim, now); }
				catch (Exception e) { if (w.Fails++ < 3) Levy.Instance?.Logger.Warn("[Work] " + rec.Name + ": " + e); w.NextThink = now + 120; }
			}
			if (gone != null) foreach (int id in gone)
				{
					var rec = roster.FindById(id);
					if (rec == null) { Workers.Remove(id); continue; }
					if (rec.Order == SoldierOrder.Work && ClaimSystem.Get(rec.WorkClaim) == null) { ReleaseToArmy(rec, SoldierOrder.Follow); continue; }
					Stand_Down(rec); rec.WorkClaim = -1; // another order took it: Stand_Down returns the kit
				}
		}

		private static bool HasBuff(SoldierNPC n, int buff)
		{
			for (int i = 0; i < NPC.maxBuffs; i++) if (n.NPC.buffType[i] == buff && n.NPC.buffTime[i] > 0) return true;
			var d = n.Dummy; if (d != null) for (int i = 0; i < d.buffType.Length; i++) if (d.buffType[i] == buff && d.buffTime[i] > 0) return true;
			return false;
		}

		private static bool CarriesLight(SoldierRecord rec, SoldierNPC n)
		{
			if (HasBuff(n, BuffID.Shine)) return true;
			var inv = rec.Agent; if (inv != null) for (int i = 0; i < AgentInventory.MainSlots; i++) { var it = inv.Inventory[i]; if (it != null && !it.IsAir && (ItemID.Sets.Torches[it.type] || it.type == ItemID.Glowstick || it.type == ItemID.StickyGlowstick)) return true; }
			try { var h = rec.Gear.Get(SoldierGear.SlotHead); if (h != null && (h.type == ItemID.MiningHelmet || h.type == ItemID.UltrabrightHelmet)) return true; } catch (Exception) { }
			return false;
		}

		private static void Tick(Worker w, SoldierRecord rec, Claim c, uint now)
		{
			var ctl = AgentBodySystem.Controller(rec.Id);
			ctl.Tick();
			var n = ctl.Npc;
			if (n == null || !n.IsAlive) { w.Status = LevyUtil.T("Work.St.Down"); w.Doing = Kind.None; w.Map = null; return; }
			AgentBodySystem.PickUp(ctl, n);
			var s = c.Sight ??= new ClaimSight(c);
			if (now >= w.NextLook) { w.NextLook = now + (uint)LookTicks + (uint)(w.Id % 7); Scans++; s.Look(n.NPC.Top + new Vector2(0, 6), CarriesLight(rec, n), HasBuff(n, BuffID.Spelunker), HasBuff(n, BuffID.NightOwl)); }
			// a worker walking in a leashed Hold keeps the leash centred on where it is while it is not fighting
			if (n.TargetIndex < 0 && !ctl.IsBusy) rec.HoldPos = n.NPC.Center;
			if (ctl.IsBusy || now < w.NextThink) return;
			Decisions++;
			Decide(w, rec, ctl, n, c, s, now);
		}

		// ------------------------------------------------------------------ deciding
		private static void Decide(Worker w, SoldierRecord rec, AgentBody ctl, SoldierNPC n, Claim c, ClaimSight s, uint now)
		{
			Point feet = TileNav.FeetTile(n.NPC.Bottom);
			int pick = 0; int tool = AgentWorld.BestTool(ctl.Bag, AgentWorld.ToolKind.Pick); if (tool >= 0) pick = ctl.Bag[tool].pick;
			// ---- what the last action did
			var res = ctl.LastResult;
			if (res != null && res != w.SeenResult)
			{
				w.SeenResult = res; if (!res.Ok && w.Doing != Kind.Collect) { string lf = (w.LastFail + " ; " + $"{w.Doing}: {res.Reason} at ({w.Target.X - c.X0},{w.Target.Y - c.Y0}) feet ({feet.X - c.X0},{feet.Y - c.Y0})"); w.LastFail = lf.Length > 900 ? lf.Substring(lf.Length - 900) : lf; }
				switch (w.Doing)
				{
					case Kind.Mine:
						if (!res.Ok) { s.Ban(w.Target.X, w.Target.Y, 1800); _reserved.Remove(Key(c, s.Index(w.Target.X, w.Target.Y))); w.Fails++; } else { w.Mined++; w.Fails = 0; w.CollectTries.Clear(); }
						break;
					case Kind.Explore: s.Visit(w.Target.X, w.Target.Y); if (!res.Ok) s.Ban(w.Target.X, w.Target.Y, 2400); break;
					case Kind.Tunnel: w.Map = null; if (!res.Ok) { w.TunnelBanUntil = now + 900; if (w.TargetIndex >= 0) s.Ban(w.Target.X, w.Target.Y, 1800); } else w.Done = false; break;
					case Kind.Bridge: w.Map = null; if (!res.Ok) w.BridgeBanUntil = now + 3600; break;
					case Kind.Haul: if (!res.Ok) w.HaulFails++; else w.HaulFails = 0; break;
					case Kind.Travel: if (!res.Ok) w.ReachFailsInRow++; else w.ReachFailsInRow = 0; break;
				}
			}
			w.Doing = Kind.None; w.NextThink = now + ThinkTicks;

			// ---- hurt: fall back to the commander and rest
			if (rec.CurrentHp < rec.MaxHp * 0.35f) w.Retreating = true; else if (rec.CurrentHp >= rec.MaxHp * 0.75f) w.Retreating = false;
			if (w.Retreating)
			{
				int pi = LevyUtil.FindPlayerByName(rec.CommanderName);
				Point at = pi >= 0 ? TileNav.FeetTile(Main.player[pi].Bottom) : new Point((int)(rec.HomePos.X), (int)rec.HomePos.Y);
				w.Status = LevyUtil.T("Work.St.Retreat"); w.Doing = Kind.Retreat;
				if (Vector2.Distance(n.NPC.Center, new Vector2(at.X * 16, at.Y * 16)) > 6 * 16) ctl.GoNear(at, 4, true);
				else w.NextThink = now + 60;
				return;
			}

			// ---- a pickaxe
			if (tool < 0)
			{
				if (rec.Agent == null) rec.Agent = new AgentInventory();
				Draw(rec, it => it.pick > 0 && !it.favorited ? it.pick : 0, 1, rec.Agent);
				tool = AgentWorld.BestTool(ctl.Bag, AgentWorld.ToolKind.Pick);
				if (tool < 0)
				{
					w.Status = LevyUtil.T("Work.St.NeedPick"); w.NextThink = now + 120;
					if (now >= w.NextPickMsg) { w.NextPickMsg = now + 60 * 60; int pi = LevyUtil.FindPlayerByName(rec.CommanderName); WorkChat.Say(rec, LevyUtil.T("Work.NeedPick"), pi >= 0 ? Main.player[pi] : null); }
					return;
				}
				pick = ctl.Bag[tool].pick;
			}
			SupplyBuilding(rec, c.Building);
			var dummy = n.Dummy;

			// ---- the bag
			int loot = LootSlots(rec.Agent);
			bool full = loot >= CarrySlots;
			w.Full = full;
			if (loot > 0 && (full || (w.Done && c.Haul != ClaimHaul.Keep)) && c.Haul != ClaimHaul.Keep) { if (Haul(w, rec, ctl, n, c, now)) return; }
			else if (full && c.Haul == ClaimHaul.Keep) { w.Status = LevyUtil.T("Work.St.Full"); w.NextThink = now + 120; return; }

			// ---- loose items nearby (what a dig dropped that the hands have not reached yet)
			if (CollectNearby(w, ctl, n, c, now)) return;

			// ---- a light, if the claim allows building
			if (c.Building && TryTorch(w, rec, ctl, n, c, feet, now)) return;

			// ---- the map
			if (w.Map == null || !w.Map.Reachable(feet.X, feet.Y) || now - w.Map.Stamp > 300)
			{
				if (_floodBudget <= 0) { w.NextThink = now + 1; return; }
				_floodBudget--; Floods++;
				w.Map ??= new WorkMap(c);
				if (!w.Map.Flood(feet))
				{
					// not in the claim's neighbourhood (or not standing): go to it
					Travel(w, ctl, c, s, feet, now);
					return;
				}
			}
			var map = w.Map; { int pi = AgentWorld.BestTool(ctl.Bag, AgentWorld.ToolKind.Pick); map.Boost = pi >= 0 ? ctl.Bag[pi].tileBoost : 0; }
			if (!c.Contains(feet.X, feet.Y) && !map.In(feet.X, feet.Y)) { Travel(w, ctl, c, s, feet, now); return; }
			// seen ore the worker stands within reach of
			if (TryMine(w, ctl, n, c, s, map, feet, pick, dummy, now)) return;
			// walk to where nothing has been seen
			if (TryExplore(w, ctl, n, c, s, map, feet, now)) return;
			// the open ground is explored: bridge a gap, or tunnel
			if (TryOpenUp(w, rec, ctl, n, c, s, map, feet, pick, dummy, now)) return;
			// nothing left
			if (!w.Done) { w.Done = true; w.SeenRevisionAtDone = s.Revision; }
			w.Status = LevyUtil.T("Work.St.Done");
			if (w.Done && loot > 0 && c.Haul != ClaimHaul.Keep) { if (Haul(w, rec, ctl, n, c, now)) return; }
			w.NextThink = now + 180;
			if (now % 3600 < 200) s.ForgetVisits();
			if (s.Revision != w.SeenRevisionAtDone) w.Done = false;
		}

		private static bool Travel(Worker w, AgentBody ctl, Claim c, ClaimSight s, Point feet, uint now)
		{
			// the nearest standing cell at or just above the claim, in its column range
			Point best = default; int bd = int.MaxValue; bool found = false;
			for (int x = c.X0; x <= c.X1; x += 2)
				for (int y = Math.Max(10, c.Y0 - 14); y <= Math.Min(c.Y1, c.Y0 + 30); y++)
				{
					if (!TileNav.IsStandable(x, y) || s.IsBanned(x, y)) continue;
					int d = Math.Abs(x - feet.X) + Math.Abs(y - feet.Y);
					if (d < bd) { bd = d; best = new Point(x, y); found = true; }
				}
			if (!found || w.ReachFailsInRow >= 3)
			{
				w.Status = LevyUtil.T("Work.St.NoWay"); w.NextThink = now + 300; w.ReachFailsInRow = 0; w.Map = null;
				if (found) s.Ban(best.X, best.Y, 3000);
				return true;
			}
			w.Status = LevyUtil.T("Work.St.Travel"); w.Doing = Kind.Travel; w.Target = best;
			var r = ctl.GoTo(best, true);
			if (r != null && !r.Ok) { s.Ban(best.X, best.Y, 3000); w.Doing = Kind.None; w.NextThink = now + 30; }
			return true;
		}

		// ------------------------------------------------------------------ mining
		private static long Key(Claim c, int idx) => ((long)c.Id << 32) | (uint)idx;

		private static bool TryMine(Worker w, AgentBody ctl, SoldierNPC n, Claim c, ClaimSight s, WorkMap map, Point feet, int pick, Player dummy, uint now)
		{
			w.Why = "";   // the diagnostic describes this think only (the steps after this append to it)
			if (s.Targets.Count == 0) return false;
			var cand = new List<(int d, int idx)>();
			List<int> stale = null;
			foreach (int idx in s.Targets)
			{
				Point t = s.FromIndex(idx);
				if (!ClaimSight.Wanted(c, t.X, t.Y)) { (stale ??= new()).Add(idx); continue; }
				if (s.IsBanned(t.X, t.Y)) continue;
				if (_reserved.TryGetValue(Key(c, idx), out int who) && who != w.Id && Workers.ContainsKey(who)) continue;
				int d = Math.Abs(t.X - feet.X) + Math.Abs(t.Y - feet.Y);
				cand.Add((d, idx));
			}
			if (stale != null) foreach (int i in stale) s.Targets.Remove(i);
			if (cand.Count == 0) { w.Why = "targets " + s.Targets.Count + " but none free"; return false; }
			cand.Sort((a, b) => a.d.CompareTo(b.d));
			int tried = 0, noBreak = 0, noCost = 0, noStand = 0;
			foreach (var (d, idx) in cand)
			{
				if (tried++ >= 24) break;
				Point t = s.FromIndex(idx);
				if (!WorkMap.CanBreak(t.X, t.Y, pick, dummy)) { noBreak++; s.Ban(t.X, t.Y, 3600); continue; }
				if (WorkMap.Cost(t.X, t.Y, pick, dummy) == int.MaxValue) { noCost++; s.Ban(t.X, t.Y, 1200); continue; }
				if (c.Take == ClaimTake.Everything && t.Y == feet.Y + 1 && Math.Abs(t.X - feet.X) <= 1) continue; // not the floor under the feet
				if (!FindStand(map, t, ctl.Bag[AgentWorld.BestTool(ctl.Bag, AgentWorld.ToolKind.Pick)].tileBoost, feet, out Point stand)) { noStand++; continue; }
				_reserved[Key(c, idx)] = w.Id;
				w.Doing = Kind.Mine; w.Target = t; w.TargetIndex = idx;
				w.Status = LevyUtil.T("Work.St.Mining", WorkChat.TileName(t.X, t.Y));
				AgentAction act = Walker.At(n, stand, 0, 0) || AgentWorld.InReach(n.NPC.position, t.X, t.Y, ctl.Bag[AgentWorld.BestTool(ctl.Bag, AgentWorld.ToolKind.Pick)].tileBoost)
					? new MineAction(t, false)
					: new SeqAction("work_mine", new GoToAction(stand, 0), new MineAction(t, false));
				var r = ctl.BeginWork(act);
				if (r != null && !r.Ok) { s.Ban(t.X, t.Y, 1200); _reserved.Remove(Key(c, idx)); w.Doing = Kind.None; w.NextThink = now + 5; }
				return true;
			}
			w.Why = $"cand {cand.Count} noBreak {noBreak} noCost {noCost} noStand {noStand} firstTarget ({s.FromIndex(cand[0].idx).X - c.X0},{s.FromIndex(cand[0].idx).Y - c.Y0}) reach {map.ReachCount} nearReach {NearReach(map, s.FromIndex(cand[0].idx))} feet ({feet.X - c.X0},{feet.Y - c.Y0})";
			return false;
		}

		private static string NearReach(WorkMap map, Point t)
		{
			int bd = int.MaxValue; Point bp = default;
			for (int x = t.X - 15; x <= t.X + 15; x++) for (int y = t.Y - 15; y <= t.Y + 15; y++) if (map.Reachable(x, y)) { int d = Math.Abs(x - t.X) + Math.Abs(y - t.Y); if (d < bd) { bd = d; bp = new Point(x, y); } }
			if (bd == int.MaxValue) return "none";
			var tl = AgentWorld.TopLeftFromBottom(TileNav.BottomCentre(bp.X, bp.Y));
			return $"({bp.X - map.C.X0},{bp.Y - map.C.Y0}) inReach={AgentWorld.InReach(tl, t.X, t.Y, 0)} covers={AgentWorld.CoversTile(tl, t.X, t.Y)} rx={Player.tileRangeX} ry={Player.tileRangeY} tl=({tl.X / 16f:0.0},{tl.Y / 16f:0.0}) t=({t.X},{t.Y})";
		}

		private static bool FindStand(WorkMap map, Point t, int boost, Point from, out Point stand)
		{
			stand = default; int best = int.MaxValue;
			int rx = 7 + Math.Max(0, boost), ry = 7 + Math.Max(0, boost);   // the reach test below decides; the body's top is above its feet, so the box is wider than the tile range
			for (int dx = -rx; dx <= rx; dx++)
				for (int dy = -ry; dy <= ry; dy++)
				{
					int x = t.X + dx, y = t.Y + dy;
					if (!map.Reachable(x, y)) continue;
					if (!AgentWorld.InReach(AgentWorld.TopLeftFromBottom(TileNav.BottomCentre(x, y)), t.X, t.Y, boost)) continue;
					if (AgentWorld.CoversTile(AgentWorld.TopLeftFromBottom(TileNav.BottomCentre(x, y)), t.X, t.Y)) continue;
					int d = Math.Abs(x - from.X) + Math.Abs(y - from.Y);
					if (d < best) { best = d; stand = new Point(x, y); }
				}
			return best != int.MaxValue;
		}

		private static bool CollectNearby(Worker w, AgentBody ctl, SoldierNPC n, Claim c, uint now)
		{
			Vector2 me = n.NPC.Center; int bi = -1; float bd = float.MaxValue;
			for (int i = 0; i < Main.maxItems; i++)
			{
				var it = Main.item[i];
				if (!it.active || it.IsAir || it.noGrabDelay > 0 || AgentBodySystem.AgentThrown.Contains(i)) continue;
				if (w.CollectTries.TryGetValue(i, out int tries) && tries >= 4) continue;
				if (it.type == ItemID.Heart || it.type == ItemID.Star || ItemID.Sets.IsAPickup[it.type]) continue;
				float d = Vector2.Distance(it.Center, me);
				if (d < AgentBodySystem.GrabRange - 8f || d > 20 * 16f) continue;
				int tx = (int)(it.Center.X / 16f), ty = (int)(it.Center.Y / 16f);
				if (tx < c.X0 - 6 || tx > c.X1 + 6 || ty < c.Y0 - 6 || ty > c.Y1 + 6) continue;
				if (d < bd) { bd = d; bi = i; }
			}
			if (bi < 0) return false;
			var item = Main.item[bi];
			// only what the worker can walk to (an item lodged in rock or lying where no path leads is left alone)
			if (w.Map == null) return false;
			Point st = default; int sd = int.MaxValue; int itx = (int)(item.Center.X / 16f), ity = (int)(item.Center.Y / 16f);
			for (int dx = -2; dx <= 2; dx++) for (int dy = -3; dy <= 3; dy++) if (w.Map.Reachable(itx + dx, ity + dy)) { int dd = Math.Abs(dx) + Math.Abs(dy); if (dd < sd) { sd = dd; st = new Point(itx + dx, ity + dy); } }
			if (sd == int.MaxValue) { w.CollectTries[bi] = 4; return false; }
			w.CollectTries[bi] = (w.CollectTries.TryGetValue(bi, out int tr) ? tr : 0) + 1;
			w.Doing = Kind.Collect; w.Status = LevyUtil.T("Work.St.Collect");
			var r = ctl.GoTo(st, true);
			if (r != null && !r.Ok) { w.Doing = Kind.None; return false; }
			return true;
		}

		// ------------------------------------------------------------------ exploring
		private static readonly Point[] _ring = { new(7, 0), new(-7, 0), new(0, 7), new(0, -7), new(5, 5), new(-5, 5), new(5, -5), new(-5, -5), new(12, 0), new(-12, 0), new(0, 12), new(0, -12) };

		private static bool TryExplore(Worker w, AgentBody ctl, SoldierNPC n, Claim c, ClaimSight s, WorkMap map, Point feet, uint now)
		{
			Point best = default; int bd = int.MaxValue; bool found = false;
			for (int y = Math.Max(map.Y0, c.Y0 - 6); y < Math.Min(map.Y0 + map.H, c.Y1 + 7); y++)
				for (int x = Math.Max(map.X0, c.X0 - 6); x < Math.Min(map.X0 + map.W, c.X1 + 7); x++)
				{
					if (!map.Reachable(x, y) || s.Visited(x, y) || s.IsBanned(x, y)) continue;
					int unseen = 0;
					foreach (var o in _ring) if (c.Contains(x + o.X, y + o.Y) && !s.Seen(x + o.X, y + o.Y)) unseen++;
					if (unseen < 2) continue;
					int d = Math.Abs(x - feet.X) + Math.Abs(y - feet.Y) * 2;
					if (d < bd) { bd = d; best = new Point(x, y); found = true; }
				}
			if (!found) return false;
			w.Doing = Kind.Explore; w.Target = best; w.TargetIndex = -1; w.Status = LevyUtil.T("Work.St.Explore");
			if (Math.Abs(best.X - feet.X) <= 1 && Math.Abs(best.Y - feet.Y) <= 1) { s.Visit(best.X, best.Y); w.Doing = Kind.None; w.NextLook = 0; w.NextThink = now + 2; return true; }
			var r = ctl.GoTo(best, true);
			if (r != null && !r.Ok) { s.Visit(best.X, best.Y); s.Ban(best.X, best.Y, 2400); w.Doing = Kind.None; w.NextThink = now + 5; }
			return true;
		}

		// ------------------------------------------------------------------ bridging and tunnelling
		private static bool TryOpenUp(Worker w, SoldierRecord rec, AgentBody ctl, SoldierNPC n, Claim c, ClaimSight s, WorkMap map, Point feet, int pick, Player dummy, uint now)
		{
			// the open ground this worker has seen but cannot walk to
			var area = new HashSet<int>();
			var seenFlood = new HashSet<int>();
			int ax0 = Math.Max(map.X0, c.X0), ax1 = Math.Min(map.X0 + map.W - 1, c.X1), ay0 = Math.Max(map.Y0, c.Y0), ay1 = Math.Min(map.Y0 + map.H - 1, c.Y1);
			var comps = new List<List<int>>();
			for (int y = ay0; y <= ay1; y++)
				for (int x = ax0; x <= ax1; x++)
				{
					int i = map.Ix(x, y);
					if (map.Reach[i] != 0 || seenFlood.Contains(i) || !s.Seen(x, y) || !TileNav.IsStandable(x, y) || s.IsBanned(x, y)) continue;
					var comp = new List<int>(); var q = new Queue<Point>(); q.Enqueue(new Point(x, y)); seenFlood.Add(i);
					while (q.Count > 0 && comp.Count < 400)
					{
						var p = q.Dequeue(); comp.Add(map.Ix(p.X, p.Y));
						for (int dx = -1; dx <= 1; dx += 2)
							for (int dy = -3; dy <= 3; dy++)
							{
								int nx = p.X + dx, ny = p.Y + dy;
								if (nx < ax0 || nx > ax1 || ny < ay0 || ny > ay1) continue;
								int j = map.Ix(nx, ny);
								if (seenFlood.Contains(j) || map.Reach[j] != 0 || !s.Seen(nx, ny) || !TileNav.IsStandable(nx, ny)) continue;
								seenFlood.Add(j); q.Enqueue(new Point(nx, ny));
							}
					}
					if (comp.Count >= 12) comps.Add(comp);
				}
			foreach (var comp in comps) foreach (int i in comp) area.Add(i);

			// a gap in the way that a bridge crosses (only where the claim allows building)
			if (c.Building && now >= w.BridgeBanUntil && area.Count > 0 && TryBridge(w, ctl, n, c, map, area, feet, now)) return true;

			if (now < w.TunnelBanUntil) { w.Why += " | tunnel banned"; return false; }
			// the veins it has seen but cannot reach
			var ores = new List<int>();
			foreach (int idx in s.Targets)
			{
				Point t = s.FromIndex(idx);
				if (s.IsBanned(t.X, t.Y) || !ClaimSight.Wanted(c, t.X, t.Y)) continue;
				if (_reserved.TryGetValue(Key(c, idx), out int who) && who != w.Id && Workers.ContainsKey(who)) continue;
				ores.Add(idx);
				if (ores.Count >= 60) break;
			}
			if (ores.Count == 0 && area.Count == 0) { w.Why += " | open nothing"; return false; }
			if (c.Take == ClaimTake.Everything) ores.Clear(); // everything wanted is reachable once the open ground is dug out: the area rule below does it
			var plan = map.Tunnel(s, pick, dummy, ores, area, n.NPC.Center, true);
			w.Why += $" | open ores={ores.Count} area={area.Count} plan={(plan == null ? "null" : plan.Cost + "/" + plan.Steps.Count + " toOre=" + plan.ToOre + " start=(" + (plan.Start.X - c.X0) + "," + (plan.Start.Y - c.Y0) + ") to=(" + (plan.Target.X - c.X0) + "," + (plan.Target.Y - c.Y0) + ")")}";
			if (plan == null) { w.TunnelBanUntil = now + 600; return false; }
			Tunnels++;
			w.Doing = Kind.Tunnel; w.Target = plan.Target; w.TargetIndex = plan.ToOre ? s.Index(plan.Target.X, plan.Target.Y) : -1;
			w.DugTiles += plan.DigTiles; w.WalkedTiles += plan.WalkTiles;
			w.Status = LevyUtil.T(plan.ToOre ? "Work.St.TunnelOre" : "Work.St.TunnelOpen");
			var r = ctl.BeginWork(new TunnelAction(plan, c));
			if (r != null && !r.Ok) { w.Doing = Kind.None; w.TunnelBanUntil = now + 600; return false; }
			return true;
		}

		private static bool TryBridge(Worker w, AgentBody ctl, SoldierNPC n, Claim c, WorkMap map, HashSet<int> area, Point feet, uint now)
		{
			// a reachable standing cell and an area cell in the same row, with a gap between them and nothing solid at body height
			Point bestA = default, bestR = default; int bd = int.MaxValue; bool found = false;
			foreach (int ai in area)
			{
				int ax = map.X0 + ai % map.W, ay = map.Y0 + ai / map.W;
				for (int dir = -1; dir <= 1; dir += 2)
					for (int k = 2; k <= 24; k++)
					{
						int rx = ax + dir * k;
						if (!map.Reachable(rx, ay)) { if (TileNav.IsSolid(rx, ay) || TileNav.IsSolid(rx, ay - 1) || TileNav.IsSolid(rx, ay - 2)) break; continue; }
						bool clear = true, gap = false;
						for (int x = Math.Min(rx, ax); x <= Math.Max(rx, ax); x++) { if (TileNav.IsSolid(x, ay) || TileNav.IsSolid(x, ay - 1) || TileNav.IsSolid(x, ay - 2)) clear = false; if (!TileNav.IsFloor(x, ay + 1)) gap = true; }
						if (!clear || !gap) break;
						int d = Math.Abs(rx - feet.X) + Math.Abs(ay - feet.Y) + k;
						if (d < bd) { bd = d; bestA = new Point(ax, ay); bestR = new Point(rx, ay); found = true; }
						break;
					}
			}
			if (!found) return false;
			int need = Math.Abs(bestA.X - bestR.X);
			int type = BridgeItem(ctl, need);
			if (type <= 0) return false;
			w.Doing = Kind.Bridge; w.Target = bestA; w.Status = LevyUtil.T("Work.St.Bridge");
			AgentAction act = new SeqAction("work_bridge", new GoToAction(bestR, 0), new BridgeAction(bestA, type));
			var r = ctl.BeginWork(act);
			if (r != null && !r.Ok) { w.Doing = Kind.None; w.BridgeBanUntil = now + 3600; return false; }
			return true;
		}

		private static int BridgeItem(AgentBody ctl, int need)
		{
			var bag = ctl.Bag;
			for (int i = 0; i < AgentInventory.MainSlots; i++) { var it = bag[i]; if (!it.IsAir && it.createTile >= 0 && TileID.Sets.Platforms[it.createTile] && ctl.Inv.Count(it.type) >= need) return it.type; }
			for (int i = 0; i < AgentInventory.MainSlots; i++) { var it = bag[i]; if (!it.IsAir && it.createTile >= 0 && Main.tileSolid[it.createTile] && !Main.tileSolidTop[it.createTile] && it.createTile != TileID.Containers && ctl.Inv.Count(it.type) >= need) return it.type; }
			return 0;
		}

		private static void SupplyBuilding(SoldierRecord rec, bool building)
		{
			var inv = rec.Agent; if (inv == null) return;
			// torches are the worker's light whatever the claim allows (a carried torch lights what it looks at); only a claim that allows building lets it place them
			int torches = 0; for (int i = 0; i < AgentInventory.MainSlots; i++) { var it = inv.Inventory[i]; if (!it.IsAir && ItemID.Sets.Torches[it.type]) torches += it.stack; }
			if (torches < 10 && rec.HomeBarracksId >= 0) Draw(rec, it => ItemID.Sets.Torches[it.type] ? 1 : 0, 20, inv);
			if (!building) return;
			int plat = 0; for (int i = 0; i < AgentInventory.MainSlots; i++) { var it = inv.Inventory[i]; if (!it.IsAir && it.createTile >= 0 && TileID.Sets.Platforms[it.createTile]) plat += it.stack; }
			if (plat < 20) Draw(rec, it => it.createTile >= 0 && TileID.Sets.Platforms[it.createTile] ? 1 : 0, 40, inv);
		}

		private static bool TryTorch(Worker w, SoldierRecord rec, AgentBody ctl, SoldierNPC n, Claim c, Point feet, uint now)
		{
			if (Math.Abs(feet.X - w.LastTorch.X) + Math.Abs(feet.Y - w.LastTorch.Y) < 14) return false;
			if (!c.Contains(feet.X, feet.Y)) return false;
			// only underground and only in the dark: a tile with no sky above and a wall behind
			if (feet.Y < Main.worldSurface || Main.tile[feet.X, feet.Y].WallType == 0) return false;
			int slot = -1; for (int i = 0; i < AgentInventory.MainSlots; i++) { var it = rec.Agent.Inventory[i]; if (!it.IsAir && ItemID.Sets.Torches[it.type]) { slot = i; break; } }
			if (slot < 0) return false;
			int ty = feet.Y; int tx = -1;
			foreach (int dx in new[] { 1, -1 }) if (!TileNav.IsSolid(feet.X + dx, ty) && !Main.tile[feet.X + dx, ty].HasTile && TileNav.IsFloor(feet.X + dx, ty + 1) && c.Contains(feet.X + dx, ty)) { tx = feet.X + dx; break; }
			if (tx < 0) return false;
			w.LastTorch = feet; w.Doing = Kind.Torch; w.Status = LevyUtil.T("Work.St.Torch");
			var r = ctl.Place(new Point(tx, ty), rec.Agent.Inventory[slot].type);
			if (r != null && !r.Ok) { w.Doing = Kind.None; return false; }
			return true;
		}

		// ------------------------------------------------------------------ hauling
		private static bool Haul(Worker w, SoldierRecord rec, AgentBody ctl, SoldierNPC n, Claim c, uint now)
		{
			var inv = rec.Agent;
			int slot = -1; for (int i = 0; i < AgentInventory.MainSlots; i++) if (IsLoot(inv.Inventory[i])) { slot = i; break; }
			if (slot < 0) { FlushReport(w, rec, now, true); return false; }
			ClaimHaul rule = c.Haul;
			if (w.HaulFails >= 3) { w.Status = LevyUtil.T("Work.St.Stuck"); w.NextThink = now + 300; w.HaulFails = 0; return true; }
			if (rule == ClaimHaul.Chest && !ClaimSystem.ValidChest(c)) rule = ClaimHaul.Commander;
			w.Doing = Kind.Haul;
			if (rule == ClaimHaul.Chest)
			{
				int ci = Chest.FindChest(c.ChestX, c.ChestY);
				w.Status = LevyUtil.T("Work.St.HaulChest"); w.HaulTo = LevyUtil.T("Work.ToChest");
				if (!AgentBody.ChestInReach(n, ci, 0))
				{
					if (!TileNav.NearestStandable(c.ChestX, c.ChestY, 6, out Point st)) { w.HaulFails = 3; return true; }
					var rg = ctl.GoTo(st, true); if (rg != null && !rg.Ok) w.HaulFails++;
					return true;
				}
				var it = inv.Inventory[slot]; int type = it.type, stack = it.stack;
				var r = ctl.PutInChest(ci, slot);
				if (r != null && !r.Ok) { w.HaulFails++; return true; }
				w.Hauled[type] = (w.Hauled.TryGetValue(type, out int h) ? h : 0) + stack;
				return true;
			}
			// to the commander: walk to him or her, then set the stacks down at the feet (the commander's own pick-up takes them)
			int pi = LevyUtil.FindPlayerByName(rec.CommanderName);
			w.Status = LevyUtil.T("Work.St.HaulYou"); w.HaulTo = LevyUtil.T("Work.ToYou");
			if (pi < 0) { w.Status = LevyUtil.T("Work.St.Stuck"); w.NextThink = now + 300; return true; }
			var pl = Main.player[pi];
			w.Why = $"haul to commander: me ({n.NPC.Center.X / 16f:0.0},{n.NPC.Center.Y / 16f:0.0}) you ({pl.Center.X / 16f:0.0},{pl.Center.Y / 16f:0.0}) {pl.name} active={pl.active}";
			if (Vector2.Distance(n.NPC.Center, pl.Center) > 4 * 16f)
			{
				if (!TileNav.NearestStandable((int)(pl.Center.X / 16f), (int)(pl.Bottom.Y / 16f) - 1, 4, out Point st)) { w.HaulFails = 3; return true; }
				var rg = ctl.GoTo(st, true); if (rg != null && !rg.Ok) w.HaulFails++;
				return true;
			}
			for (int i = 0; i < AgentInventory.MainSlots; i++)
			{
				var it = inv.Inventory[i]; if (!IsLoot(it)) continue;
				w.Hauled[it.type] = (w.Hauled.TryGetValue(it.type, out int h) ? h : 0) + it.stack;
				inv.Inventory[i] = new Item();
				int k = Item.NewItem(n.NPC.GetSource_Misc("LevyWork"), pl.Hitbox, it);
				if (k >= 0 && k < Main.maxItems) { Main.item[k].noGrabDelay = 0; Main.item[k].velocity = Vector2.Zero; AgentBodySystem.AgentThrown.Add(k); if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncItem, -1, -1, null, k); }
			}
			w.NextThink = now + 10;
			FlushReport(w, rec, now, false);
			return true;
		}

		/// <summary>Says what was hauled, at most once every 20 s per levy (the rest is added to the next report).</summary>
		internal static void FlushReport(Worker w, SoldierRecord rec, uint now, bool force)
		{
			if (w.Hauled.Count == 0) return;
			if (!force && now - w.LastReport < (uint)ReportTicks) return;
			if (now - w.LastReport < (uint)ReportTicks && !force) return;
			w.LastReport = now;
			WorkChat.ReportHaul(rec, w.Hauled, w.HaulTo);
			w.Hauled.Clear();
		}

		public override void PostUpdateEverything()
		{
			// a pending report whose haul ended: say it once the quiet period has passed
			if (Workers.Count == 0 || Main.netMode == NetmodeID.MultiplayerClient) return;
			uint now = Main.GameUpdateCount;
			if (now % 60 != 0) return;
			foreach (var w in Workers.Values) { if (w.Hauled.Count == 0) continue; var rec = RosterSystem.Instance?.FindById(w.Id); if (rec != null) FlushReport(w, rec, now, false); }
		}
	}
}
