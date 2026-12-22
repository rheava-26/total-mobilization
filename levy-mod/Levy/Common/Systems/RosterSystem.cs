using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Levy.Common.Config;
using Levy.Common.Dialogue;
using Levy.Common.Flavor;
using Levy.Common.Fear;
using Levy.Common.Movement;
using Levy.Common.Net;
using Levy.Common.Officers;
using Levy.Common.Soldiers;
using Levy.Common.Util;
using Levy.Content.NPCs;
using Levy.Content.TileEntities;

namespace Levy.Common.Systems
{
	/// <summary>
	/// The roster: regulars (persistent), the memorial, command points, tiers, dawn ticks, payday, desertion, respawn queue,
	/// body deployment under the render cap, orders, grades (promote and demote) and the reserve (<see cref="Demobilize"/> / <see cref="Remobilize"/>:
	/// a Regular kept whole but off active duty). Server-authoritative: every mutating member is a no-op on a
	/// multiplayer client; clients hold a display-only copy of <see cref="Regulars"/> fed by roster snapshots.
	/// </summary>
	public partial class RosterSystem : ModSystem
	{
		public static RosterSystem Instance => ModContent.GetInstance<RosterSystem>();

		public readonly List<SoldierRecord> Regulars = new();
		public readonly List<SoldierRecord> Memorial = new();
		public int NextId = 1;
		/// <summary>Day counter (dawns seen) for once-per-day flags.</summary>
		public int DayNumber;
		public int RallyCooldown;

		// ---- runtime ----
		private readonly List<SoldierNPC> _bodies = new();
		private readonly List<Deserter> _deserters = new();
		private readonly List<SoldierRecord> _deployScratch = new();
		private readonly Dictionary<string, int> _onlineByName = new();
		private int _deployTimer, _snapshotTimer, _feedTimer, _spoilsTimer, _spoilsSoundCd;
		private bool _dawnInit, _lastDayTime;

		private sealed class Deserter { public SoldierNPC Body; public int Ticks; }

		private static readonly Comparison<SoldierRecord> DeployOrder = (a, b) =>
		{
			int c = DeployPriority(a).CompareTo(DeployPriority(b)); if (c != 0) return c;
			c = b.Grade.CompareTo(a.Grade); if (c != 0) return c; // Champions first, then Men-at-Arms (an active army size fields the best first)
			return a.Id.CompareTo(b.Id); // then enlistment order, so the same soldiers are fielded every time
		};

		public override void Load() => RosterNet.Register();

		// =====================================================================================================
		// Progression (computed from boss flags every time it is read; never stored)
		// =====================================================================================================
		private static bool AnyMechDown => NPC.downedMechBossAny || NPC.downedMechBoss1 || NPC.downedMechBoss2 || NPC.downedMechBoss3;

		/// <summary>Levies (command points) this world allows, from <see cref="LevyProgression"/>: server-computed share-of-tier-bosses, synced to clients.</summary>
		public virtual int CommandPoints => LevyProgressionSystem.Levies;

		/// <summary>Command points spent by soldiers on active duty. A soldier in reserve holds none.</summary>
		public virtual int CommandPointsUsed { get { int n = 0; foreach (var r in Regulars) n += r.CommandPointsHeld; return n; } }

		/// <summary>Soldiers in reserve across the whole roster (the world's bench, capped by <see cref="LevyConstants.ReserveMax"/>).</summary>
		public virtual int ReserveCount { get { int n = 0; foreach (var r in Regulars) if (r.Reserve) n++; return n; } }

		public virtual int Tier
		{
			get
			{
				if (NPC.downedMoonlord) return 6;
				if (NPC.downedGolemBoss) return 5;
				if (NPC.downedPlantBoss) return 4;
				if (AnyMechDown) return 3;
				if (Main.hardMode) return 2;
				return 1;
			}
		}

		public virtual long LevyWage => LevyConstants.TierLevyWage[Math.Clamp(Tier - 1, 0, LevyConstants.TierLevyWage.Length - 1)];

		public virtual bool GradeUnlocked(Grade g) => g switch
		{
			Grade.Levy => true,
			Grade.ManAtArms => true,
			Grade.Champion => true,
			_ => false,
		};

		// =====================================================================================================
		// Lookups (contract)
		// =====================================================================================================
		public virtual SoldierRecord FindById(int id) { foreach (var r in Regulars) if (r.Id == id) return r; return null; }
		public virtual IEnumerable<SoldierRecord> RegularsOf(Player commander) { if (commander == null) yield break; foreach (var r in Regulars) if (r.CommanderName == commander.name) yield return r; }

		// =====================================================================================================
		// Helpers
		// =====================================================================================================
		/// <summary>Chat line to one player: NewText in single player, a targeted chat message on the server.</summary>
		internal static void SendToPlayer(Player player, string text, Color? color = null)
		{
			if (player == null || string.IsNullOrEmpty(text)) return;
			Color c = color ?? new Color(255, 240, 20);
			if (Main.netMode == NetmodeID.Server) { if (player.whoAmI >= 0 && player.whoAmI < Netplay.Clients.Length && Netplay.Clients[player.whoAmI].IsConnected()) ChatHelper.SendChatMessageToClient(NetworkText.FromLiteral(text), c, player.whoAmI); }
			else if (Main.netMode == NetmodeID.SinglePlayer) Main.NewText(text, c);
		}

		/// <summary>Pushes a barracks tile entity to every client after its treasury/manpower changed (server).</summary>
		internal static void SyncBarracks(BarracksTE te)
		{
			if (te == null || Main.netMode != NetmodeID.Server) return;
			NetMessage.SendData(MessageID.TileEntitySharing, -1, -1, null, te.ID, te.Position.X, te.Position.Y);
		}

		private static SoldierNPC BodyOf(SoldierRecord rec) => rec != null && rec.HasBody ? Main.npc[rec.BodyIndex].ModNPC as SoldierNPC : null;

		/// <summary>The commander if online (refreshes <see cref="SoldierRecord.CommanderIndex"/>), else null.</summary>
		private static Player OnlineCommander(SoldierRecord rec)
		{
			if (rec == null || string.IsNullOrEmpty(rec.CommanderName)) return null;
			int i = rec.CommanderIndex;
			if (i < 0 || i >= Main.maxPlayers || !Main.player[i].active || Main.player[i].name != rec.CommanderName) i = LevyUtil.FindPlayerByName(rec.CommanderName);
			rec.CommanderIndex = i;
			return i >= 0 ? Main.player[i] : null;
		}

		/// <summary>
		/// A record's barracks id is only good for the session that wrote it: tile-entity ids are renumbered on every world load, and a load whose tile entities were not in yet leaves the id stale or -1 (a levy with no home on Return falls in behind the
		/// commander and never walks home, until a respawn re-bases it). The tile position is stable, so the id is re-derived from it whenever it does not already name the barracks standing there. Cheap; run on the deploy tick and before every order.
		/// </summary>
		internal static void RepairHome(SoldierRecord rec)
		{
			if (rec == null || rec.Kind != SoldierKind.Regular || rec.HomePos == Terraria.DataStructures.Point16.NegativeOne) return;
			var cur = SettlementSystem.Instance.GetBarracks(rec.HomeBarracksId);
			if (cur != null && cur.Position == rec.HomePos) return;
			var b = SettlementSystem.Instance.BarracksAt(rec.HomePos);
			if (b != null) rec.HomeBarracksId = b.ID;
		}

		private static BarracksTE HomeOf(SoldierRecord rec) => SettlementSystem.Instance.GetBarracks(rec?.HomeBarracksId ?? -1);
		private static ArmoryTE ArmoryOf(BarracksTE home) => home == null ? null : SettlementSystem.Instance.LinkedArmory(home);

		/// <summary>The barracks that pays this regular: its home, or for the homeless the nearest barracks to the commander (or body).</summary>
		internal static BarracksTE PayingBarracks(SoldierRecord rec)
		{
			var home = HomeOf(rec);
			if (home != null) return home;
			var commander = OnlineCommander(rec);
			var body = BodyOf(rec);
			if (commander != null) return SettlementSystem.Instance.NearestBarracks(commander.Center);
			if (body != null) return SettlementSystem.Instance.NearestBarracks(body.NPC.Center);
			return null;
		}

		private static string GradeName(Grade g) => LevyUtil.T(g switch { Grade.ManAtArms => "UI.GradeManAtArms", Grade.Champion => "UI.GradeChampion", _ => "UI.GradeLevy" });

		/// <summary>"Pvt. Andrew" → "Andrew" (strips a dotted rank prefix only).</summary>
		private static string BaseName(string name)
		{
			if (string.IsNullOrEmpty(name)) return "";
			int sp = name.IndexOf(' ');
			return sp > 0 && name[sp - 1] == '.' && sp + 1 < name.Length ? name.Substring(sp + 1) : name;
		}

		private static T Pick<T>(T[] options) => options[Main.rand.Next(options.Length)];

		private static int DeployPriority(SoldierRecord r)
		{
			if (r.Order == SoldierOrder.Follow && r.CommanderIndex >= 0) return 0;
			if (r.Order == SoldierOrder.Patrol) return 1;
			return 2;
		}

		/// <summary>
		/// Re-binds a living body to its (changed) record so the body re-reads gear, name and stats. Bind resets the brain
		/// to Idle for one think cycle, which is acceptable for promotions and crystal feeding.
		/// CONTRACT-REQUEST: a public SoldierNPC.NotifyGearChanged() that only calls Combat_OnGearChanged would avoid the brain reset.
		/// </summary>
		private static void RebindBody(SoldierNPC body, SoldierRecord rec)
		{
			if (body == null || rec == null || !body.NPC.active) return;
			rec.CurrentHp = Math.Max(1, body.NPC.life);
			body.NPC.GivenName = rec.Name;
			body.NotifyGearChanged(); // re-reads the weapon profile and stats without resetting the brain
		}

		private static void DespawnBody(SoldierNPC body)
		{
			if (body == null) return;
			var npc = body.NPC;
			// Item conservation: whatever the body was hauling goes on the ground, and any kit still on its record goes home. Both are
			// no-ops when there is nothing left, so every despawn path (discharge, desert timeout) is safe.
			body.DropCarriedItems();
			if (body.Record != null) ReturnKit(body.Record, body);
			if (!npc.active) return;
			npc.active = false;
			npc.netUpdate = true;
			if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
		}

		/// <summary>
		/// Takes a living body off the field WITHOUT touching its record or its kit (the reserve keeps the soldier whole): whatever it was hauling goes on the
		/// ground, its summons and thrown weapons go with it, and the NPC is deactivated and synced. A no-op for an already inactive body.
		/// </summary>
		internal static void RetireBody(SoldierNPC body)
		{
			if (body == null) return;
			var npc = body.NPC;
			body.DropCarriedItems();
			body.KillAnchoredProjectiles(); // minions, lashes and boomerangs go with their soldier, as when he falls
			if (!npc.active) return;
			npc.active = false;
			npc.netUpdate = true;
			if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
		}

		/// <summary>Drops one item on the ground and moves it to the back of Terraria's item-slot recycling queue, so a huge kit never evicts itself or silently vanishes when the 400-item cap is reached.</summary>
		internal static void SpillProtected(IEntitySource source, Rectangle box, Item it)
		{
			if (it == null || it.IsAir || it.stack <= 0) return;
			int idx = Item.NewItem(source, box, it);
			if (idx >= 0 && idx < Main.maxItems && Main.item[idx].active)
				Main.item[idx].timeSinceItemSpawned = LevyConstants.ArmorySpillProtectedAge;
		}

		/// <summary>Drops the whole kit with the protected-spill path, then clears the gear. Nothing is cleared when there is nowhere to drop.</summary>
		private static bool DropAllGear(SoldierRecord rec, IEntitySource source, Rectangle box) => rec == null || DropAllGear(rec.Gear, source, box);

		/// <summary>Drops every item of one gear set with the protected-spill path, then clears it. Nothing is cleared when there is nowhere to drop.</summary>
		private static bool DropAllGear(SoldierGear gear, IEntitySource source, Rectangle box)
		{
			if (gear == null) return true;
			if (box == Rectangle.Empty) return false;
			foreach (var it in gear.AllItems())
				SpillProtected(source, box, it);
			gear.Clear();
			return true;
		}

		/// <summary>Where a record's kit can land when there is no armory: the live body, else the home muster point / tile, else the commander, else any player.</summary>
		private static bool TryKitDropBox(SoldierRecord rec, SoldierNPC body, out Rectangle box)
		{
			if (body != null && body.NPC.active) { box = body.NPC.Hitbox; return true; }
			var home = HomeOf(rec);
			if (home != null) { box = new Rectangle((int)home.MusterPoint.X - 8, (int)home.MusterPoint.Y - 40, 16, 40); return true; }
			if (rec != null && rec.HomePos != Terraria.DataStructures.Point16.NegativeOne)
			{
				box = new Rectangle((rec.HomePos.X + 1) * LevyConstants.TilePx - 8, (rec.HomePos.Y + 1) * LevyConstants.TilePx - 40, 16, 40);
				return true;
			}
			var c = OnlineCommander(rec);
			if (c != null) { box = c.Hitbox; return true; }
			for (int i = 0; i < Main.maxPlayers; i++)
				if (Main.player[i].active) { box = Main.player[i].Hitbox; return true; }
			box = Rectangle.Empty;
			return false;
		}

		/// <summary>
		/// Conserving kit return for a record that is about to lose its place on the roster (discharge, desertion, despawn). Order: the home
		/// armory (which spills protected if full), else the nearest armory in link range of the old home, else the ground at the body / home /
		/// commander / any player. Returns false only if the kit had nowhere at all to go, in which case the gear is left untouched so the
		/// caller must NOT drop the record. Server / single player only.
		/// </summary>
		private static bool ReturnKit(SoldierRecord rec, SoldierNPC body) => rec == null || ReturnKit(rec, rec.Gear, body);

		/// <summary>
		/// <see cref="ReturnKit(SoldierRecord, SoldierNPC)"/> for any gear set a record is giving up, not only his whole kit (a demotion returns just the accessories its lower
		/// grade has no slot for). The same destinations in the same order; the set that was passed in is cleared on success and left untouched on failure.
		/// </summary>
		private static bool ReturnKit(SoldierRecord rec, SoldierGear gear, SoldierNPC body)
		{
			if (rec == null || gear == null) return true;
			bool any = false;
			foreach (var _ in gear.AllItems()) { any = true; break; }
			if (!any) return true;

			var armory = ArmoryOf(HomeOf(rec));
			if (armory == null && rec.HomePos != Terraria.DataStructures.Point16.NegativeOne)
				armory = SettlementSystem.Instance.NearestArmory(new Vector2((rec.HomePos.X + 1.5f) * LevyConstants.TilePx, (rec.HomePos.Y + 1.5f) * LevyConstants.TilePx), LevyConstants.ArmoryLinkRadius);
			bool ok;
			if (armory != null)
			{
				armory.ReturnGear(gear); // deposits, spills protected when storage is full, then clears the gear
				ok = true;
			}
			else ok = TryKitDropBox(rec, body, out var box) && DropAllGear(gear, new EntitySource_Misc("Levy:KitReturn"), box);
			if (!ok) { Levy.Instance.Logger.Warn("Levy: a soldier's kit had no armory and nowhere to drop; the record was kept so nothing is lost."); return false; }
			if (body != null && body.NPC.active) body.NotifyGearChanged();
			return true;
		}

		// =====================================================================================================
		// Roster ops (server)
		// =====================================================================================================
		public virtual SoldierRecord Enlist(BarracksTE home, Player commander, Grade grade)
		{
			if (LevyUtil.IsClient || home == null || commander == null) return null;
			int gi = (int)grade;
			if (gi < 0 || gi >= LevyConstants.GradeCpCost.Length) return null;
			if (!GradeUnlocked(grade)) { SendToPlayer(commander, LevyUtil.T("UI.GradeLocked")); return null; }
			if (CommandPointsUsed + LevyConstants.GradeCpCost[gi] > CommandPoints) { SendToPlayer(commander, LevyUtil.T("UI.NotEnoughCp")); return null; }
			long fee = EconomySystem.MusterFee(grade);
			if (!EconomySystem.TryPay(home, fee)) { SendToPlayer(commander, LevyUtil.T("UI.NotEnoughMoney")); return null; }

			var rec = NewRecord(grade);
			rec.HomeBarracksId = home.ID; rec.HomePos = home.Position;
			rec.CommanderName = commander.name; rec.CommanderIndex = commander.whoAmI;
			rec.Order = ArmyOnRegroup(commander) ? SoldierOrder.Regroup : SoldierOrder.Follow; rec.StoodDown = false;
			ArmoryOf(home)?.IssueGear(rec);
			Regulars.Add(rec);
			SpawnBody(rec, home.MusterPoint); // -1 under the render cap: the deployment loop picks it up later
			LevyUtil.Chat(LevyUtil.T("Chat.Enlisted", rec.Name, SettlementSystem.Instance.TownName(home)));
			SyncBarracks(home);
			SendRosterSnapshot();
			return rec;
		}

		private SoldierRecord NewRecord(Grade grade)
		{
			var rec = new SoldierRecord
			{
				Id = NextId++, Kind = SoldierKind.Regular, Grade = grade,
				Temperament = (Temperament)Main.rand.Next(4),
				Male = Main.rand.NextBool(),
			};
			var variants = rec.Male ? LevyConstants.MaleSkinVariants : LevyConstants.FemaleSkinVariants;
			rec.SkinVariant = Pick(variants);
			rec.Hair = Main.rand.Next(0, LevyConstants.HairStyleCount);
			rec.HairColor = Pick(LevyConstants.HairPalette); rec.SkinColor = Pick(LevyConstants.SkinPalette); rec.EyeColor = Pick(LevyConstants.EyePalette);
			rec.ShirtColor = Pick(LevyConstants.ShirtPalette); rec.UnderShirtColor = Pick(LevyConstants.UnderShirtPalette);
			rec.PantsColor = Pick(LevyConstants.PantsPalette); rec.ShoeColor = Pick(LevyConstants.ShoePalette);
			string given = DialogueSystem.RandomSoldierName(rec.Male);
			if (string.IsNullOrWhiteSpace(given)) given = rec.Male ? "Andrew" : "Molly";
			rec.Name = rec.RankPrefix + " " + given;
			rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana;
			return rec;
		}

		public virtual bool Promote(SoldierRecord rec, Grade to)
		{
			if (LevyUtil.IsClient || rec == null || rec.Kind != SoldierKind.Regular || !Regulars.Contains(rec)) return false;
			int ti = (int)to;
			if (ti >= LevyConstants.GradeCpCost.Length || to <= rec.Grade) return false;
			var commander = OnlineCommander(rec);
			if (rec.Reserve) { SendToPlayer(commander, LevyUtil.T("Roster.InReserve", rec.Name)); return false; } // recall him first: the command points are checked on active duty
			if (!GradeUnlocked(to)) { SendToPlayer(commander, LevyUtil.T("UI.GradeLocked")); return false; }
			int delta = LevyConstants.GradeCpCost[ti] - LevyConstants.GradeCpCost[(int)rec.Grade];
			if (CommandPointsUsed + delta > CommandPoints) { SendToPlayer(commander, LevyUtil.T("UI.NotEnoughCp")); return false; }
			var payer = PayingBarracks(rec);
			if (payer == null) { SendToPlayer(commander, LevyUtil.T("Roster.NoHome")); return false; }
			if (!EconomySystem.TryPay(payer, EconomySystem.PromotionCost(rec.Grade, to))) { SendToPlayer(commander, LevyUtil.T("UI.NotEnoughMoney")); return false; }

			rec.Grade = to;
			rec.CurrentHp = Math.Clamp(rec.CurrentHp, 1, rec.MaxHp);
			rec.Mana = Math.Clamp(rec.Mana, 0, rec.MaxMana);
			ArmoryOf(HomeOf(rec))?.IssueGear(rec); // fills the new accessory slots
			var body = BodyOf(rec);
			RebindBody(body, rec);
			LevyUtil.Chat(LevyUtil.T("Chat.Promoted", rec.Name, GradeName(to)));
			if (body != null) DialogueSystem.Bark(body, DialogueTrigger.PROMOTED);
			SyncBarracks(payer);
			SendRosterSnapshot();
			return true;
		}

		/// <summary>Dyes[0..2] belong to the armor; the dye for accessory slot <c>i</c> sits at <c>Dyes[AccessoryDyeBase + i]</c>.</summary>
		private const int AccessoryDyeBase = 3;

		/// <summary>The first accessory slot below <paramref name="keep"/> that is empty and not already the destination of a pending move, else -1.</summary>
		private static int FreeAccessorySlot(SoldierGear gear, int keep, List<(int from, int dest)> moves)
		{
			for (int j = 0; j < keep && j < SoldierGear.AccessorySlots; j++)
			{
				Item it = gear.Accessories[j];
				if (it != null && !it.IsAir && it.stack > 0) continue;
				bool taken = false;
				for (int m = 0; m < moves.Count; m++) if (moves[m].dest == j) { taken = true; break; }
				if (!taken) return j;
			}
			return -1;
		}

		/// <summary>
		/// The inverse of <see cref="Promote"/>: lowers a Regular to a lower grade. Nothing is refunded and no command points are charged (the grade's cost is simply lower).
		/// Name, veteran status, growth and gear stay with him. Accessories beyond the lower grade's slots slide into any free slot he keeps, and the rest go back to the Armory
		/// (or the ground) with their dyes, so no gear is lost; if they truly have nowhere to go the demotion is refused. Works on a soldier in reserve too.
		/// A grade that is not below his current one changes nothing, so a repeated request is a no-op. Server / single player only.
		/// </summary>
		public virtual bool Demote(SoldierRecord rec, Grade to)
		{
			if (LevyUtil.IsClient || rec == null || rec.Kind != SoldierKind.Regular || !Regulars.Contains(rec)) return false;
			if ((int)to < 0 || to >= rec.Grade) return false;
			var commander = OnlineCommander(rec);
			var body = BodyOf(rec);
			var gear = rec.Gear;

			// 1. Plan the accessories: what the lower grade has no slot for either moves into a free slot he keeps, or goes into the spare set that is returned.
			int keep = SoldierRecord.AccessorySlotsFor(to);
			var spare = new SoldierGear();
			var moves = new List<(int from, int dest)>();
			for (int i = keep; i < SoldierGear.AccessorySlots; i++)
			{
				Item acc = gear.Accessories[i];
				bool moved = false;
				if (acc != null && !acc.IsAir && acc.stack > 0)
				{
					int dest = FreeAccessorySlot(gear, keep, moves);
					if (dest >= 0) { moves.Add((i, dest)); moved = true; } else spare.Accessories[i] = acc;
				}
				// A slid accessory keeps its colour (its dye rides with it in step 3); a spared or absent one hands its dye back too, so nothing is lost.
				if (!moved)
				{
					Item dye = gear.Dyes[AccessoryDyeBase + i];
					if (dye != null && !dye.IsAir && dye.stack > 0) spare.Dyes[AccessoryDyeBase + i] = dye;
				}
			}

			// 2. Hand the spare set back BEFORE anything on the record changes, so a refusal leaves him exactly as he was.
			if (!ReturnKit(rec, spare, body)) { SendToPlayer(commander, LevyUtil.T("Roster.DemoteBlocked", rec.Name)); return false; }

			// 3. Apply: the slides keep their hand-assigned lock, the vacated slots (and their dyes and locks) are emptied. The returned instances now live in the Armory or on the ground.
			foreach (var (from, dest) in moves)
			{
				gear.Accessories[dest] = gear.Accessories[from];
				gear.Dyes[AccessoryDyeBase + dest] = gear.Dyes[AccessoryDyeBase + from]; // the dye rides with its accessory into the kept slot (the vacated source dye is cleared below)
				gear.SetLocked(SoldierGear.SlotAcc0 + dest, gear.IsLocked(SoldierGear.SlotAcc0 + from));
			}
			for (int i = keep; i < SoldierGear.AccessorySlots; i++)
			{
				gear.Accessories[i] = new Item();
				gear.Dyes[AccessoryDyeBase + i] = new Item();
				gear.SetLocked(SoldierGear.SlotAcc0 + i, false);
			}

			rec.Grade = to;
			RebindBody(body, rec); // the live body re-reads grade, gear and stats and syncs
			LevyUtil.Chat(LevyUtil.T("Roster.Demoted", rec.Name, GradeName(to)));
			SendRosterSnapshot();
			return true;
		}

		/// <summary>
		/// Demobilize: takes a Regular off active duty WITHOUT discharging him. The record stays whole (name, grade, growth, veteran status and every item he carries),
		/// but the body leaves the field, he takes no orders, draws no wage and holds no command points (<see cref="CommandPointsUsed"/> skips him), so the points are free
		/// for other soldiers. He keeps his wounds until dawn, when a benched soldier is rested to full health and mana. A soldier waiting to respawn may be reserved too:
		/// that wait pauses until he is recalled. Refused for a mutineer and when the world's reserve is full. Server / single player only; a soldier already in reserve is left alone.
		/// </summary>
		public virtual bool Demobilize(SoldierRecord rec)
		{
			if (LevyUtil.IsClient || rec == null || rec.Kind != SoldierKind.Regular || !Regulars.Contains(rec) || rec.Reserve) return false;
			if (global::Levy.Common.Agents.Body.AgentOverlap.Reserve && global::Levy.Common.Agents.Body.AgentSwitch.On(rec)) { global::Levy.Common.Agents.Body.AgentOverlap.Hit("AGENTRESERVE"); return false; } // (agent) Levy's orders never reach an agent body: its body is not stood down into the reserve (AGENTRESERVE)
			var commander = OnlineCommander(rec);
			if (MutinySystem.IsMutinous(rec)) { if (!_reserveBatch) SendToPlayer(commander, LevyUtil.T("Roster.ReserveMutinous", rec.Name), LevyConstants.Mutiny.Alarm); return false; }
			if (ReserveCount >= LevyConstants.ReserveMax) { if (!_reserveBatch) SendToPlayer(commander, LevyUtil.T("Roster.ReserveFull", LevyConstants.ReserveMax)); return false; }

			var body = BodyOf(rec);
			if (body != null)
			{
				rec.CurrentHp = Math.Clamp(body.NPC.life, 1, Math.Max(1, rec.MaxHp)); // the body held the live value
				RetireBody(body);
			}
			rec.BodyIndex = -1; rec.Fear = 0f; rec.EngagedBosses.Clear();
			rec.Reserve = true;
			// Stood down in every other respect (so nothing that reads the order can mistake him for a follower), but Reserve is what keeps him off the books.
			rec.Order = SoldierOrder.ReturnToBarracks; rec.StoodDown = true;
			if (_reserveBatch) return true; // SetReserveAll says one line and sends one snapshot for the whole sweep
			SendToPlayer(commander, LevyUtil.T("Roster.Demobilized", rec.Name));
			SendRosterSnapshot();
			return true;
		}

		/// <summary>
		/// Recall: returns a soldier from reserve to active duty. Needs the command points his grade costs. He comes back Following with everything he was demobilized with;
		/// the Armory fills any slot that stood empty, and he walks out beside his commander (or waits for room under the render cap). A soldier who was waiting to respawn
		/// resumes that wait. Server / single player only; a soldier already on duty is left alone.
		/// </summary>
		public virtual bool Remobilize(SoldierRecord rec)
		{
			if (LevyUtil.IsClient || rec == null || rec.Kind != SoldierKind.Regular || !Regulars.Contains(rec) || !rec.Reserve) return false;
			var commander = OnlineCommander(rec);
			if (CommandPointsUsed + rec.CommandPointCost > CommandPoints) { if (!_reserveBatch) SendToPlayer(commander, LevyUtil.T("UI.NotEnoughCp")); return false; }

			rec.Reserve = false;
			rec.Order = ArmyOnRegroup(commander) ? SoldierOrder.Regroup : SoldierOrder.Follow; rec.StoodDown = false;
			if (!rec.Dead)
			{
				ArmoryOf(HomeOf(rec))?.IssueGear(rec);
				if (SpawnPositionFor(rec, out var pos)) SpawnBody(rec, pos); // -1 under the render cap: the deployment loop picks him up later
			}
			if (_reserveBatch) return true;
			SendToPlayer(commander, LevyUtil.T("Roster.Remobilized", rec.Name));
			SendRosterSnapshot();
			return true;
		}

		private bool _reserveBatch;

		/// <summary>
		/// Stand down every Regular of <paramref name="commander"/> (<paramref name="toReserve"/> true: <see cref="Demobilize"/> each) or bring every one in the reserve back (false: <see cref="Remobilize"/> each, while command points last).
		/// One chat line and one roster snapshot for the whole sweep. Returns how many changed state. Server / single player only.
		/// </summary>
		public virtual int SetReserveAll(Player commander, bool toReserve)
		{
			if (LevyUtil.IsClient || commander == null) return 0;
			var list = new List<SoldierRecord>(RegularsOf(commander));
			int done = 0, refused = 0;
			_reserveBatch = true;
			try
			{
				foreach (var r in list)
				{
					if (r == null || r.Kind != SoldierKind.Regular || r.Reserve == toReserve) continue;
					if (toReserve && global::Levy.Common.Agents.Body.AgentOverlap.Reserve && global::Levy.Common.Agents.Body.AgentSwitch.On(r)) { global::Levy.Common.Agents.Body.AgentOverlap.Hit("AGENTRESERVE"); continue; } // (agent) not one of the army's to stand down (AGENTRESERVE)
					if (toReserve ? Demobilize(r) : Remobilize(r)) done++; else refused++;
				}
			}
			finally { _reserveBatch = false; }
			if (done > 0) SendRosterSnapshot();
			SendToPlayer(commander, done == 0 && refused == 0 ? LevyUtil.T(toReserve ? "Roster.NoneToReserve" : "Roster.NoneInReserve") : LevyUtil.T(toReserve ? "Roster.ReservedAll" : "Roster.RecalledAll", done));
			if (refused > 0) SendToPlayer(commander, LevyUtil.T("Roster.ReserveAllRefused", refused));
			return done;
		}

		public virtual void Discharge(SoldierRecord rec)
		{
			if (LevyUtil.IsClient || rec == null) return;
			var body = BodyOf(rec);
			// Kit first: home armory, else the ground. If it truly cannot go anywhere the discharge is refused rather than deleting it.
			if (!ReturnKit(rec, body)) return;
			bool wasListed = Regulars.Remove(rec);
			DespawnBody(body); // also drops anything the body was hauling
			rec.BodyIndex = -1; rec.Dead = false; rec.RespawnTimer = 0;
			if (wasListed) LevyUtil.Chat(LevyUtil.T("Roster.Discharged", rec.Name));
			SendRosterSnapshot();
		}

		public virtual bool FeedCrystal(SoldierRecord rec, int itemType)
		{
			if (LevyUtil.IsClient || rec == null) return false;
			if (!ApplyCrystal(rec, itemType)) return false;
			SendRosterSnapshot();
			return true;
		}

		/// <summary>Applies the growth for one crystal (never touches any inventory or storage, never sends a snapshot).</summary>
		private bool ApplyCrystal(SoldierRecord rec, int itemType)
		{
			if (LevyUtil.IsClient || rec == null) return false;
			if (!CanAbsorbCrystal(rec, itemType)) return false;
			int hpBefore = rec.MaxHp;
			switch (itemType)
			{
				case ItemID.LifeCrystal: rec.LifeCrystals++; break;
				case ItemID.LifeFruit: rec.LifeFruit++; break;
				case ItemID.ManaCrystal: rec.ManaCrystals++; rec.Mana = rec.MaxMana; break;
			}
			int hpGain = rec.MaxHp - hpBefore; // the cap can swallow part of the last crystal
			int maxHp = Math.Max(1, rec.MaxHp);
			var body = BodyOf(rec);
			if (body != null)
			{
				var npc = body.NPC;
				npc.lifeMax = maxHp;
				npc.life = Math.Clamp(npc.life + hpGain, 1, maxHp);
				rec.CurrentHp = npc.life;
				body.StatsDirty = true;
				npc.netUpdate = true;
			}
			else if (!rec.Dead) rec.CurrentHp = Math.Clamp(rec.CurrentHp + hpGain, 1, maxHp);
			return true;
		}

		public virtual void Rebase(SoldierRecord rec, BarracksTE newHome)
		{
			if (LevyUtil.IsClient || rec == null) return;
			TryRebase(rec, newHome);
			if (rec.Reserve) { SendRosterSnapshot(); return; } // a benched soldier is re-homed quietly (a destroyed barracks would otherwise print a line for every one of them)
			var commander = OnlineCommander(rec);
			var home = HomeOf(rec);
			if (home != null) SendToPlayer(commander, LevyUtil.T("Roster.Rebased", rec.Name, SettlementSystem.Instance.TownName(home)));
			else SendToPlayer(commander, LevyUtil.T("Roster.Homeless", rec.Name));
			SendRosterSnapshot();
		}

		/// <summary>Sets the home (explicit, or the nearest barracks within <see cref="LevyConstants.HomelessRebaseRadius"/>), else homeless. No chat.</summary>
		private static void TryRebase(SoldierRecord rec, BarracksTE newHome)
		{
			if (newHome == null)
			{
				var body = BodyOf(rec);
				Vector2? at = null;
				if (body != null) at = body.NPC.Center;
				else if (rec.HomePos != Point16.NegativeOne) at = new Vector2((rec.HomePos.X + 1.5f) * 16f, (rec.HomePos.Y + 1.5f) * 16f);
				else { var c = OnlineCommander(rec); if (c != null) at = c.Center; }
				if (at.HasValue) newHome = SettlementSystem.Instance.NearestBarracks(at.Value, LevyConstants.HomelessRebaseRadius);
			}
			if (newHome != null) { rec.HomeBarracksId = newHome.ID; rec.HomePos = newHome.Position; }
			else { rec.HomeBarracksId = -1; rec.HomePos = Point16.NegativeOne; }
		}

		// =====================================================================================================
		// Treasury (server / single player)
		// =====================================================================================================
		public virtual bool Deposit(Player player, BarracksTE barracks, long copper)
		{
			if (LevyUtil.IsClient || player == null || barracks == null || copper <= 0) return false;
			if (!player.BuyItem(copper)) return false;
			barracks.Treasury += copper;
			SyncBarracks(barracks);
			return true;
		}

		public virtual bool Withdraw(Player player, BarracksTE barracks, long copper)
		{
			if (LevyUtil.IsClient || player == null || barracks == null || copper <= 0) return false;
			if (barracks.Treasury < copper) return false;
			barracks.Treasury -= copper;
			EconomySystem.GiveCoins(player, copper, player.GetSource_Misc("Levy:Withdraw"));
			SyncBarracks(barracks);
			return true;
		}

		// =====================================================================================================
		// Bodies
		// =====================================================================================================
		public virtual int SpawnBody(SoldierRecord rec, Vector2 position)
		{
			if (LevyUtil.IsClient || rec == null) return -1;
			if (rec.Reserve) return -1; // a soldier in reserve has no body until he is recalled
			if (rec.HasBody) return rec.BodyIndex; // never two bodies for one record
			if (!ArmyHasRoom(rec)) return -1; // the commander's active army size is full: he waits (RosterSystem.ActiveArmy.cs)
			if (global::Levy.Common.Events.OldOnesArmySystem.BlocksSpawn(rec)) return -1; // Old One's Army: regular levies stand down; only sentries call them up
			if (global::Levy.Common.Budget.BossSlots.ExtraReserve > 0 && Main.maxNPCs - global::Levy.Common.Budget.CrowdBudget.LiveFreeNpcs() >= 0 && global::Levy.Common.Budget.CrowdBudget.LiveFreeNpcs() <= global::Levy.Common.Budget.BossSlots.ExtraReserve) return -1; // a boss that needed room: bodies wait while its slots are short
			if (ActiveBodyCount >= LevyConfig.Get.RenderCap - global::Levy.Common.Budget.BossSlots.Squeeze) // a boss that needed the room holds Squeeze bodies off the field until it is gone
			{
				if (!(global::Levy.Common.Agents.Body.AgentOverlap.Room && global::Levy.Common.Agents.Body.AgentSwitch.On(rec))) return -1;
				global::Levy.Common.Agents.Body.AgentOverlap.Hit("AGENTROOM"); // (agent) an agent body is a player: it respawns whatever "Soldiers on screen" the army fills (AGENTROOM)
			}
			int type = ModContent.NPCType<SoldierNPC>();
			if (type <= 0) return -1;
			if (rec.Order == SoldierOrder.Regroup && RegroupSpot(rec, out Vector2 beside)) position = beside; // Regroup: a levy that returns to duty appears beside its commander
			position = SafeSpawnPosition(position); // never materialise inside a fight (falls back to the asked position)
			int idx = NPC.NewNPC(new EntitySource_WorldEvent("Levy:Soldier"), (int)position.X, (int)position.Y, type);
			if (idx < 0 || idx >= Main.maxNPCs) return -1;
			var npc = Main.npc[idx];
			if (npc.ModNPC is not SoldierNPC body) { npc.active = false; return -1; }
			body.Bind(rec);
			npc.Bottom = position;
			npc.netUpdate = true;
			if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, idx);
			_bodies.Add(body);
			return idx;
		}

		/// <summary>The ground beside the commander of a Regroup levy (the follower-teleport search); false with no commander in the world or no ground near him.</summary>
		internal static bool RegroupSpot(SoldierRecord rec, out Vector2 spot)
		{
			spot = default;
			Player cmd = OnlineCommander(rec);
			if (cmd == null || !cmd.active || cmd.dead) return false;
			return Movement.FollowerTravel.FindSafeGround(cmd.Center, LevyConstants.Movement.StandingSpotRadiusTiles, out spot);
		}

		/// <summary>True when most of this commander's regulars in the field are on the Regroup order: a levy raised now joins it.</summary>
		private bool ArmyOnRegroup(Player commander)
		{
			int total = 0, rg = 0;
			foreach (var r in RegularsOf(commander)) { if (r.Reserve) continue; total++; if (r.Order == SoldierOrder.Regroup) rg++; }
			return total > 0 && rg * 2 > total;
		}

		// ---- safe spawn placement ----
		private static readonly Vector2[] _spawnHostileCentre = new Vector2[LevyConstants.SpawnHostileCap];
		private static readonly Rectangle[] _spawnHostileBox = new Rectangle[LevyConstants.SpawnHostileCap];

		/// <summary>
		/// Where a body asked for at <paramref name="wanted"/> (bottom-centre) should really appear. If a hostile NPC is within
		/// SpawnDangerRadiusTiles (hitbox distance) of it, the nearest standable spot within SpawnSafeSearchTiles columns that is clear of
		/// every hostile by that radius is returned instead. Candidates are scored by distance from the wanted point (so a muster point
		/// stays the home side), with a malus for lying on the nearest hostile's side of it. No hostile near, or no safe spot found:
		/// the wanted point comes back unchanged. Server / single player only; bounded to SpawnSafeSearchTiles x (2 x SpawnSafeVerticalTiles + 1) tile tests.
		/// </summary>
		public static Vector2 SafeSpawnPosition(Vector2 wanted)
		{
			if (LevyUtil.IsClient) return wanted;
			try
			{
				float tilePx = LevyConstants.TilePx;
				float dangerPx = LevyConstants.SpawnDangerRadiusTiles * tilePx;
				float dangerSq = dangerPx * dangerPx;
				Vector2 wantedBody = wanted - new Vector2(0f, SoldierNPC.BodyHeight * 0.5f);
				float scanPx = dangerPx + (LevyConstants.SpawnSafeSearchTiles + 2) * tilePx;
				// remember the hostiles that can matter to any candidate (hitbox boxes; contact damage > 0 or a boss)
				int n = 0; bool wantedUnsafe = false; float nearestSq = float.MaxValue; Vector2 nearestCentre = default;
				for (int i = 0; i < Main.maxNPCs && n < _spawnHostileBox.Length; i++)
				{
					NPC h = Main.npc[i];
					if (!h.active || h.ModNPC is SoldierNPC || !LevyUtil.IsHostileTarget(h) || (h.damage <= 0 && !h.boss)) continue;
					if (Math.Abs(h.Center.X - wanted.X) > scanPx + h.width || Math.Abs(h.Center.Y - wanted.Y) > scanPx + h.height) continue;
					// a fast boss is judged by the ground it is about to cover as well as the ground it is on (the swept box over the next ~40 ticks, at most 480 px of it)
					Rectangle hb = h.Hitbox; Vector2 ahead = h.velocity * 40f; float aLen = ahead.Length(); if (aLen > 480f) ahead *= 480f / aLen;
					if (aLen > 1f) { Rectangle moved = hb; moved.Offset((int)ahead.X, (int)ahead.Y); hb = Rectangle.Union(hb, moved); }
					_spawnHostileCentre[n] = h.Center; _spawnHostileBox[n] = hb; n++;
					float dsq = Vector2.DistanceSquared(wantedBody, hb.ClosestPointInRect(wantedBody));
					if (dsq < dangerSq) wantedUnsafe = true;
					if (dsq < nearestSq) { nearestSq = dsq; nearestCentre = h.Center; }
				}
				if (!wantedUnsafe) return wanted;

				int wx = (int)(wanted.X / 16f), wy = (int)((wanted.Y - 1f) / 16f);
				float side = Math.Sign(nearestCentre.X - wanted.X);
				bool found = false; Vector2 best = wanted; float bestScore = float.MaxValue;
				for (int dx = -LevyConstants.SpawnSafeSearchTiles; dx <= LevyConstants.SpawnSafeSearchTiles; dx++)
				{
					int x = wx + dx;
					float colScoreFloor = (Math.Abs(dx) - 1) * tilePx;
					if (colScoreFloor >= bestScore) continue; // columns only get farther out: cannot beat the best already found
					for (int k = 0; k <= LevyConstants.SpawnSafeVerticalTiles * 2; k++)
					{
						int dy = (k & 1) == 0 ? -(k >> 1) : ((k + 1) >> 1); // 0, +1, -1... nearest rows first (alternating)
						int y = wy + dy;
						if (!TileNav.InBounds(x, y) || !TileNav.IsStandable(x, y) || TileNav.HasLiquid(x, y) || TileNav.HasLiquid(x, y - 1)) continue;
						Vector2 bottom = TileNav.BottomCentre(x, y);
						Vector2 body = bottom - new Vector2(0f, SoldierNPC.BodyHeight * 0.5f);
						bool safe = true;
						for (int j = 0; j < n; j++)
							if (Vector2.DistanceSquared(body, _spawnHostileBox[j].ClosestPointInRect(body)) < dangerSq) { safe = false; break; }
						if (!safe) continue;
						float score = Vector2.Distance(bottom, wanted);
						if (side != 0f && Math.Sign(bottom.X - wanted.X) == side) score += LevyConstants.SpawnHostileSideMalusTiles * tilePx;
						if (score < bestScore) { bestScore = score; best = bottom; found = true; }
						break; // the nearest standable row of this column is enough
					}
				}
				return found ? best : wanted;
			}
			catch { return wanted; } // placement is a nicety: a tile read failing must never cost the soldier its body
		}

		public override void PreUpdateNPCs()
		{
			_bodies.Clear();
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				var n = Main.npc[i];
				// Officer avatars are SoldierNPCs too, but their record is synthetic: keep them out of the roster's body cache so they never
				// count against the render cap, spoils, auto-feed, desertion or the Nurse's heal targets, and never double-register for targeting.
				if (n.active && n.ModNPC is SoldierNPC s && s.Record != null && !s.OfficerMode && !s.Hostile) _bodies.Add(s); // a hostile soldier (Warbands) is nobody's levy
			}
		}

		public virtual IEnumerable<SoldierNPC> ActiveBodies()
		{
			for (int i = 0; i < _bodies.Count; i++)
			{
				var s = _bodies[i];
				if (s.NPC.active && s.Record != null) yield return s;
			}
		}

		public virtual int ActiveBodyCount
		{
			get
			{
				int n = 0;
				for (int i = 0; i < _bodies.Count; i++) if (_bodies[i].NPC.active && _bodies[i].Record != null) n++;
				return n;
			}
		}

		public override void PostUpdateNPCs()
		{
			if (LevyUtil.IsClient) return;
			DrainOpenings(); // an active army size: soldiers who fell in the NPC phase are replaced where they fell, before the deployment pass below
			if (RallyCooldown > 0) RallyCooldown--;
			TickDeserters();
			if (++_deployTimer >= LevyConstants.DeployIntervalTicks)
			{
				_deployTimer = 0;
				ResolveCommanders();
				foreach (var r0 in Regulars) RepairHome(r0);
				TickRespawns(LevyConstants.DeployIntervalTicks);
				Deploy();
			}
			if (++_feedTimer >= LevyConstants.AutoFeedIntervalTicks) { _feedTimer = 0; TickAutoFeed(); TickStarMana(); }
			if (_spoilsSoundCd > 0) _spoilsSoundCd--;
			MutinySystem.Tick(); // Wage Mutiny: settle back pay (no-op unless a mutineer exists)
			if (++_spoilsTimer >= LevyConstants.SpoilsIntervalTicks) { _spoilsTimer = 0; TickSpoils(); }
			if (LevyUtil.IsServer && ++_snapshotTimer >= LevyConstants.SnapshotIntervalTicks) { _snapshotTimer = 0; SendRosterSnapshot(); }
		}

		private readonly List<BarracksTE> _spoilsTouched = new();

		/// <summary>
		/// Every <see cref="LevyConstants.SpoilsIntervalTicks"/>: dropped coins lying within <see cref="LevyConstants.SpoilsRadiusPx"/> of a living
		/// soldier body are removed and their copper value goes to that soldier's home barracks treasury. A coin inside any active
		/// player's pickup range is left alone. A soldier with no home barracks leaves the coin. Server / single player only.
		/// </summary>
		private void TickSpoils()
		{
			if (LevyUtil.IsClient) return;
			var cfg = LevyConfig.Get;
			if (cfg == null || !cfg.Spoils || _bodies.Count == 0) return;
			float r2 = LevyConstants.SpoilsRadiusPx * LevyConstants.SpoilsRadiusPx;
			bool looted = false;
			Vector2 soundAt = default;
			_spoilsTouched.Clear();
			for (int i = 0; i < Main.maxItems; i++)
			{
				var item = Main.item[i];
				if (!item.active || item.stack <= 0 || !item.IsACoin || item.noGrabDelay > 0) continue;
				long value = EconomySystem.CoinValue(item);
				if (value <= 0 || NearAnyPlayer(item)) continue;
				Vector2 c = item.Center;
				for (int b = 0; b < _bodies.Count; b++)
				{
					var s = _bodies[b];
					if (!s.IsAlive || Vector2.DistanceSquared(s.NPC.Center, c) > r2) continue;
					var home = s.Home;
					if (home == null) continue;
					EconomySystem.Deposit(home, value);
					if (!_spoilsTouched.Contains(home)) _spoilsTouched.Add(home);
					soundAt = c;
					looted = true;
					item.TurnToAir();
					if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncItem, -1, -1, null, i);
					break;
				}
			}
			for (int k = 0; k < _spoilsTouched.Count; k++) SyncBarracks(_spoilsTouched[k]);
			_spoilsTouched.Clear();
			if (looted && _spoilsSoundCd <= 0)
			{
				_spoilsSoundCd = LevyConstants.SpoilsSoundCooldownTicks;
				if (Main.netMode == NetmodeID.Server)
				{
					if (SoundID.IndexByName != null && SoundID.IndexByName.TryGetValue("CoinPickup", out ushort idx))
						NetMessage.PlayNetSound(new NetMessage.NetSoundInfo(soundAt, idx));
				}
				else SoundEngine.PlaySound(SoundID.CoinPickup, soundAt);
			}
		}

		/// <summary>True when the item is inside a player's normal pickup reach (their body padded by the vanilla grab range, magnets included).</summary>
		private static bool NearAnyPlayer(Item item)
		{
			Rectangle box = item.Hitbox;
			for (int p = 0; p < Main.maxPlayers; p++)
			{
				var pl = Main.player[p];
				if (!pl.active || pl.dead) continue;
				int g = pl.GetItemGrabRange(item);
				if (new Rectangle((int)pl.position.X - g, (int)pl.position.Y - g, pl.width + g * 2, pl.height + g * 2).Intersects(box)) return true;
			}
			return false;
		}

		/// <summary>Growth crystals a soldier will draw from the home Armory's storage, in the order they are tried.</summary>
		private static readonly int[] AutoFeedItems = { ItemID.LifeCrystal, ItemID.LifeFruit, ItemID.ManaCrystal };

		/// <summary>
		/// Every <see cref="LevyConstants.AutoFeedIntervalTicks"/>: each living soldier on active duty whose home Armory storage holds a growth crystal
		/// it can still absorb takes ONE (at most one per soldier per check). A soldier in reserve takes none. Server / single player only.
		/// </summary>
		private void TickAutoFeed()
		{
			if (LevyUtil.IsClient) return;
			var cfg = LevyConfig.Get;
			if (cfg == null || !cfg.AutoFeedCrystals) return;
			bool changed = false;
			for (int i = 0; i < Regulars.Count; i++)
			{
				var rec = Regulars[i];
				if (rec == null || rec.Dead || rec.Reserve) continue;
				var armory = ArmoryOf(HomeOf(rec));
				if (armory == null) continue;
				for (int k = 0; k < AutoFeedItems.Length; k++)
				{
					int type = AutoFeedItems[k];
					if (!CanAbsorbCrystal(rec, type) || !armory.TryTakeOne(type)) continue;
					if (!ApplyCrystal(rec, type)) { armory.Deposit(new Item(type)); break; } // refused after all: the crystal goes back
					changed = true;
					var body = BodyOf(rec);
					PlayCrystalSound(type, body != null ? body.NPC.Center : armory.Center);
					break;
				}
			}
			if (changed) SendRosterSnapshot();
		}

		/// <summary>
		/// Fallen Stars into levy mana (<see cref="StarMana"/>), at the auto-feed interval: each Armory turns the stars in its storage into Mana Crystals for its magic levies, worst-supplied first,
		/// unless a weapon there or in a levy's hands fires them. Server / single player only.
		/// </summary>
		private void TickStarMana()
		{
			if (LevyUtil.IsClient) return;
			var cfg = LevyConfig.Get;
			if (cfg == null || !cfg.ArmoryTurnsStarsIntoMana) return;
			var byArmory = new Dictionary<ArmoryTE, List<SoldierRecord>>();
			for (int i = 0; i < Regulars.Count; i++)
			{
				var rec = Regulars[i]; if (rec == null) continue;
				var armory = ArmoryOf(HomeOf(rec)); if (armory == null) continue;
				if (!byArmory.TryGetValue(armory, out var list)) byArmory[armory] = list = new List<SoldierRecord>();
				list.Add(rec);
			}
			bool changed = false;
			foreach (var kv in byArmory)
			{
				int given = StarMana.Convert(kv.Key, kv.Value, StarMana.Ratio, CanAbsorbCrystal, r => ApplyCrystal(r, ItemID.ManaCrystal));
				if (given <= 0) continue;
				changed = true;
				var mage = kv.Value.Find(r => BodyOf(r) != null);
				PlayCrystalSound(ItemID.ManaCrystal, mage != null ? BodyOf(mage).NPC.Center : kv.Key.Center);
			}
			if (changed) SendRosterSnapshot();
		}

		/// <summary>
		/// True when the record can still absorb one of this crystal: life crystal up to 15, life fruit only after 15 crystals up to 20, mana crystal by count; each only while the
		/// uncapped total is still under the world's cap (guides move the base and the cap, so nothing is fed to a soldier it can no longer help).
		/// </summary>
		public static bool CanAbsorbCrystal(SoldierRecord rec, int itemType)
		{
			if (rec == null) return false;
			switch (itemType)
			{
				case ItemID.LifeCrystal:
					return rec.LifeCrystals < LevyConstants.MaxLifeCrystals && rec.RawHp < GuideSystem.HpCap;
				case ItemID.LifeFruit:
					return rec.LifeCrystals >= LevyConstants.MaxLifeCrystals && rec.LifeFruit < LevyConstants.MaxLifeFruit && rec.RawHp < GuideSystem.HpCap;
				case ItemID.ManaCrystal:
					return rec.RawMana < GuideSystem.ManaCap;
				default:
					return false;
			}
		}

		/// <summary>The vanilla use sound for a growth crystal (Item4 for Life Crystal / Life Fruit, Item29 for Mana Crystal) and its SoundID field name.</summary>
		public static SoundStyle CrystalSound(int itemType, out string soundName)
		{
			if (itemType == ItemID.ManaCrystal) { soundName = "Item29"; return SoundID.Item29; }
			soundName = "Item4";
			return SoundID.Item4;
		}

		/// <summary>Plays the crystal use sound: locally in single player, broadcast from the server in multiplayer. A client never calls this.</summary>
		public static void PlayCrystalSound(int itemType, Vector2 position)
		{
			var style = CrystalSound(itemType, out string name);
			if (Main.netMode == NetmodeID.Server)
			{
				if (SoundID.IndexByName != null && SoundID.IndexByName.TryGetValue(name, out ushort idx))
					NetMessage.PlayNetSound(new NetMessage.NetSoundInfo(position, idx));
			}
			else SoundEngine.PlaySound(style, position);
		}

		private void ResolveCommanders()
		{
			_onlineByName.Clear();
			for (int i = 0; i < Main.maxPlayers; i++) if (Main.player[i].active && !string.IsNullOrEmpty(Main.player[i].name)) _onlineByName[Main.player[i].name] = i;
			foreach (var rec in Regulars) rec.CommanderIndex = !string.IsNullOrEmpty(rec.CommanderName) && _onlineByName.TryGetValue(rec.CommanderName, out int idx) ? idx : -1;
		}

		private void TickRespawns(int ticks)
		{
			bool changed = false;
			for (int i = 0; i < Regulars.Count; i++)
			{
				var rec = Regulars[i];
				if (!rec.Dead || rec.Reserve) continue; // a fallen soldier in reserve waits (timer frozen) until he is recalled
				if (rec.RespawnTimer > 0) { rec.RespawnTimer -= ticks; if (rec.RespawnTimer > 0) continue; rec.RespawnTimer = 0; }
				if (rec.AgentMode && global::Levy.Common.Agents.Body.AgentBodySystem.TryRespawnAtBed(this, rec)) { changed = true; continue; } // an agent body with a bed spawn wakes at its bed
				var home = HomeOf(rec);
				if (home == null && rec.AgentMode) // an agent body has no barracks: with no valid bed it wakes at the world spawn, as a player does (found in the first agent run: it never respawned)
				{
					rec.Dead = false; rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana; rec.Fear = 0f;
					if (SpawnBody(rec, global::Levy.Common.Agents.Body.AgentSafeRespawn.Adjust(rec, new Vector2(Main.spawnTileX * 16 + 8, Main.spawnTileY * 16))) < 0) rec.Dead = true; else changed = true;
					continue;
				}
				if (home == null) { TryRebase(rec, null); home = HomeOf(rec); if (home == null) continue; }
				if (home.Manpower <= 0) continue; // keep waiting; re-checked every deploy tick
				rec.Dead = false; rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana; rec.Fear = 0f;
				ArmoryOf(home)?.IssueGear(rec);
				SpawnBody(rec, home.MusterPoint);
				SendToPlayer(OnlineCommander(rec), LevyUtil.T("Roster.ReturnsToDuty", rec.Name));
				changed = true;
			}
			if (changed) SendRosterSnapshot();
		}

		internal void Deploy()
		{
			_deployScratch.Clear();
			foreach (var rec in Regulars) if (!rec.Dead && !rec.Reserve && !rec.HasBody) _deployScratch.Add(rec);
			if (_deployScratch.Count == 0) return;
			_deployScratch.Sort(DeployOrder);
			for (int i = 0; i < _deployScratch.Count; i++)
			{
				var rec = _deployScratch[i];
				if (!SpawnPositionFor(rec, out var pos)) continue;
				if (SpawnBody(rec, pos) < 0) { if (!ArmyHasRoom(rec)) continue; break; } // his commander's active army size is full: the next commander's may not be; render cap or no NPC slot: the rest wait
			}
			_deployScratch.Clear();
		}

		private static bool SpawnPositionFor(SoldierRecord rec, out Vector2 pos)
		{
			var commander = OnlineCommander(rec);
			var home = HomeOf(rec);
			if (commander != null && (rec.Order == SoldierOrder.Follow || home == null))
			{
				pos = Movement.FollowerTravel.FindStandingSpot(commander.Center, LevyConstants.SpawnNearCommanderRadius, out var spot) ? spot : commander.Bottom;
				// a saved agent body put back when the world loads stands where its commander does: the stand-in at the world spawn. It lands beside the spawn on safe floor, as a respawn does (over a shaft it would fall the whole way).
				if (rec.AgentMode && global::Levy.Common.Agents.Link.AgentMode.On && Math.Abs(pos.X / 16f - Main.spawnTileX) <= 12f && Math.Abs(pos.Y / 16f - Main.spawnTileY) <= 24f)
					pos = global::Levy.Common.Agents.Body.AgentSafeRespawn.Adjust(rec, new Vector2(Main.spawnTileX * 16 + 8, Main.spawnTileY * 16), "spawn", "Placed"); // the spawn point itself, as for a respawn
				return true;
			}
			if (home != null) { pos = home.MusterPoint; return true; }
			pos = default;
			return false;
		}

		private void TickDeserters()
		{
			for (int i = _deserters.Count - 1; i >= 0; i--)
			{
				var d = _deserters[i];
				var body = d.Body;
				bool live = body != null && body.NPC.active && body.NPC.whoAmI >= 0 && body.NPC.whoAmI < Main.maxNPCs && ReferenceEquals(Main.npc[body.NPC.whoAmI].ModNPC, body);
				if (!live) { _deserters.RemoveAt(i); continue; }
				if (--d.Ticks > 0) continue;
				DespawnBody(body);
				_deserters.RemoveAt(i);
			}
		}

		public virtual void OnBodyDied(SoldierNPC body, int killerNpcType, string killerName)
		{
			if (LevyUtil.IsClient || body == null) return;
			var rec = body.Record;
			if (rec == null) return;
			var npc = body.NPC;
			var home = HomeOf(rec);
			var commander = OnlineCommander(rec);

			byte difficulty = commander != null ? commander.difficulty : PlayerDifficultyID.SoftCore;
			if (difficulty == PlayerDifficultyID.Creative) difficulty = PlayerDifficultyID.SoftCore;
			bool hardcore = difficulty == PlayerDifficultyID.Hardcore;
			bool mediumcore = difficulty == PlayerDifficultyID.MediumCore;

			// ---- drops where they fell ----
			var source = npc.GetSource_Death();
			var box = npc.Hitbox;
			if (hardcore || mediumcore) DropAllGear(rec, source, box); // softcore keeps the whole kit, ammo pouch included
			if (rec.AgentMode) global::Levy.Common.Agents.Body.AgentBodySystem.OnBodyDied(body, hardcore || mediumcore); // an agent body drops its coins as a player does (Common/Agents/Body)

			// ---- manpower ----
			if (home != null) { home.Manpower = Math.Max(0, home.Manpower - 1); SyncBarracks(home); }

			var ctx = new DialogueContext
			{
				Killer = KillerText(killerNpcType, killerName),
				Wage = LevyUtil.Coins(EconomySystem.WagePerDay(rec.Grade, false)),
				Player = commander?.name ?? rec.CommanderName,
				Town = SettlementSystem.Instance.TownName(home),
			};

			rec.Dead = true; rec.BodyIndex = -1; rec.CurrentHp = 0; rec.Fear = 0f; rec.Deaths++;
			rec.LastDeathTick = (int)Main.GameUpdateCount;
			if (rec.Kind == SoldierKind.Regular)
			{
				rec.RespawnTimer = rec.AgentMode && global::Levy.Common.Agents.Body.AgentSwitch.Master && global::Levy.Common.Agents.Parity.PlayerRules.PlayerRespawn ? global::Levy.Common.Agents.Parity.PlayerRules.RespawnTicks(body) : LevyConstants.RegularRespawnTicks; // (agent) a player's wait (Player.GetRespawnTime) where it died (AGENTRESPAWN)
				if (rec.AgentMode && global::Levy.Common.Agents.Body.AgentSwitch.Master && global::Levy.Common.Agents.Parity.PlayerRules.PlayerRespawn) global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTRESPAWN");
				NoteOpening(rec, npc.Bottom, killerNpcType); // an active army size: the next soldier waiting takes his place this tick
				if (hardcore && Regulars.Remove(rec)) Memorial.Add(rec);
				PostDeathLine(body, rec, ctx, LevyConfig.Get.RegularDeathMessages);
				if (hardcore) LevyUtil.Chat(LevyUtil.T("Roster.Memorial", Common.Chat.LevyChatTags.NameTag(rec)));
			}
			else
			{
				// Count mode: SettlementSystem.OnMilitiaBodyDied owns MilitiaLostThisEvent and reports it at stand down; an individual line posts only when asked for (Individual mode, custom text, a Noxus fight).
				PostDeathLine(body, rec, ctx, LevyConfig.Get.MilitiaDeathMessages == MilitiaDeathMessageMode.Individual);
				SettlementSystem.Instance.OnMilitiaBodyDied(home, rec, body);
			}

			bool tombstone = LevyConfig.Get.Tombstones switch { TombstoneMode.Always => true, TombstoneMode.Vanilla => hardcore, _ => false };
			if (tombstone) DropTombstone(body, rec, ctx);

			FearSystem.OnComradeDied(body);
			npc.life = 0;
			if (rec.Kind == SoldierKind.Regular) SendRosterSnapshot(); // militia are not in the regulars list
		}

		/// <summary>The one death line a fallen levy posts: its custom death text, the themed line, or nothing (see <see cref="Common.Death.LevyDeathPost"/>). A Nameless Deity or Avatar of Emptiness fight posts every death.</summary>
		private static void PostDeathLine(SoldierNPC body, SoldierRecord rec, DialogueContext ctx, bool genericOn)
		{
			var cfg = LevyConfig.Get;
			bool nox = Common.Death.NoxusFights.Active;
			string custom = nox || cfg.CustomDeathMessagePercent > 0 ? body.CustomDeathText() : null;
			switch (Common.Death.LevyDeathPost.Decide(custom != null, nox, cfg.CustomDeathMessagePercent, Main.rand.NextFloat(), genericOn))
			{
				case Common.Death.LevyDeathPost.Verdict.Custom: Common.Death.LevyDeathPost.Note(custom); LevyUtil.Chat(custom, new Microsoft.Xna.Framework.Color(225, 25, 25)); break;
				case Common.Death.LevyDeathPost.Verdict.Themed:
				{
					// the chat line: the levy's name in its color, the killer with a sprite (the tombstone keeps the plain context)
					var rich = new DialogueContext { Killer = ctx.Killer, Wage = ctx.Wage, Player = ctx.Player, Town = ctx.Town, Rich = true, KillerRich = RichKiller(body, ctx.Killer) };
					DialogueSystem.ChatLog(DialogueTrigger.DEATH_MESSAGE, rec, rich, force: true);
					break;
				}
			}
		}

		/// <summary>The killer as a sprite tag and name: its NPC, else the projectile; the plain text for lava, falls and the like.</summary>
		private static string RichKiller(SoldierNPC body, string plain)
		{
			int proj = body.LastAttackerProjType > 0 && body.LastAttackerType <= 0 && body.LastAttackerName == body.LastAttackerProjName ? body.LastAttackerProjType : -1;
			return Common.Chat.LevyChatTags.KillerTag(body.LastAttackerType, proj, plain);
		}

		private static string KillerText(int killerNpcType, string killerName)
		{
			if (!string.IsNullOrWhiteSpace(killerName)) return killerName;
			if (killerNpcType > 0 && killerNpcType < NPCLoader.NPCCount)
			{
				string n = Lang.GetNPCNameValue(killerNpcType);
				if (!string.IsNullOrWhiteSpace(n)) return n;
			}
			return killerNpcType switch
			{
				LevyConstants.EnvKillerLava => LevyUtil.T("Roster.KillerLava"),
				LevyConstants.EnvKillerDrowning => LevyUtil.T("Roster.KillerDrowning"),
				LevyConstants.EnvKillerFall => LevyUtil.T("Roster.KillerFall"),
				LevyConstants.EnvKillerHazard => LevyUtil.T("Roster.KillerHazard"),
				LevyConstants.EnvKillerSpray => LevyUtil.T("Roster.KillerSpray"),
				_ => LevyUtil.T("Roster.KillerUnknown"),
			};
		}

		/// <summary>Replicates Player.DropTombstone for a soldier: a cheap-tier tombstone projectile carrying the death line.</summary>
		private static void DropTombstone(SoldierNPC body, SoldierRecord rec, DialogueContext ctx)
		{
			var npc = body.NPC;
			string line = DialogueSystem.PickLine(DialogueTrigger.DEATH_MESSAGE, rec, ctx);
			if (string.IsNullOrWhiteSpace(line)) line = LevyUtil.T("Roster.Fell", rec.Name);
			float drift;
			for (drift = Main.rand.Next(-35, 36) * 0.1f; drift < 2f && drift > -2f; drift += Main.rand.Next(-30, 31) * 0.1f) { }
			int kind = Main.rand.Next(6);
			int type = kind != 0 ? 200 + kind : ProjectileID.Tombstone; // GraveMarker..Obelisk (201-205) or the plain Tombstone (43)
			int dir = npc.direction == 0 ? 1 : -npc.direction;
			int owner = Main.myPlayer;
			float ai0 = rec.CommanderIndex >= 0 ? rec.CommanderIndex : owner;
			int idx = Projectile.NewProjectile(npc.GetSource_Death(), npc.Center.X, npc.Center.Y,
				Main.rand.Next(10, 30) * 0.1f * dir + drift, Main.rand.Next(-40, -20) * 0.1f, type, 0, 0f, owner, ai0);
			if (idx < 0 || idx >= Main.projectile.Length) return;
			DateTime now = DateTime.Now;
			string date = GameCulture.FromCultureName(GameCulture.CultureName.English).IsActive ? now.ToString("MMMM d, yyy") : now.ToString("D");
			Main.projectile[idx].miscText = line + "\n" + date;
		}

		public virtual void OnBodyDeserted(SoldierNPC body)
		{
			if (LevyUtil.IsClient || body == null) return;
			DesertBookkeeping(body);
			SendRosterSnapshot();
		}

		private void DesertBookkeeping(SoldierNPC body)
		{
			var rec = body.Record;
			// The kit goes home BEFORE the record leaves the roster (a deserter walks off unarmed; nothing is deleted with the record).
			if (rec != null && ReturnKit(rec, body)) Regulars.Remove(rec);
			foreach (var d in _deserters) if (ReferenceEquals(d.Body, body)) return;
			_deserters.Add(new Deserter { Body = body, Ticks = LevyConstants.DesertDespawnTicks });
		}

		// =====================================================================================================
		// Dawn: payday, desertion, daily flags, settlements, taxes
		// =====================================================================================================
		public override void PostUpdateTime()
		{
			if (LevyUtil.IsClient) return;
			bool day = Main.dayTime;
			if (!_dawnInit) { _dawnInit = true; _lastDayTime = day; return; }
			if (day && !_lastDayTime) OnDawn();
			_lastDayTime = day;
		}

		internal void OnDawn()
		{
			DayNumber++;
			ResolveCommanders();

			var payers = new Dictionary<int, BarracksTE>();
			var wages = new Dictionary<int, long>();
			var members = new Dictionary<int, List<SoldierRecord>>();
			var orphans = new List<SoldierRecord>();
			bool mutiny = MutinySystem.Enabled;
			foreach (var rec in Regulars)
			{
				if (rec.Reserve)
				{
					// In reserve: off the payroll entirely (no wage, no unpaid day, no desertion roll). A benched soldier rests: he is back to full health and mana by morning.
					if (!rec.Dead) { rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana; }
					continue;
				}
				if (rec.AgentMode) { rec.DaysUnpaid = 0; continue; } // an agent body is on no payroll, also while a player is its commander and a barracks stands near them: no wage, no unpaid day, no mutiny, no desertion
				// Wage Mutiny: a mutineer is not on the daily payroll; his debt grows until he loots it or the treasury clears it (MutinySystem.Tick)
				if (mutiny && MutinySystem.IsMutinous(rec)) { rec.WageOwed += EconomySystem.WagePerDay(rec.Grade, rec.StoodDown); rec.DaysUnpaid++; continue; }
				var te = PayingBarracks(rec);
				if (te == null) { orphans.Add(rec); continue; }
				if (!payers.ContainsKey(te.ID)) { payers[te.ID] = te; wages[te.ID] = 0; members[te.ID] = new List<SoldierRecord>(); }
				wages[te.ID] += EconomySystem.WagePerDay(rec.Grade, rec.StoodDown);
				members[te.ID].Add(rec);
			}
			foreach (var kv in payers)
			{
				var te = kv.Value; long due = wages[kv.Key]; var list = members[kv.Key];
				if (te.Treasury >= due)
				{
					te.Treasury -= due;
					foreach (var r in list) { r.DaysUnpaid = 0; var b = BodyOf(r); if (b != null) DialogueSystem.Bark(b, DialogueTrigger.PAYDAY); }
					if (due > 0) LevyUtil.Chat(LevyUtil.T("Chat.Payday", LevyUtil.Coins(due)));
				}
				else
				{
					foreach (var r in list) { r.DaysUnpaid++; var b = BodyOf(r); if (b != null) DialogueSystem.Bark(b, DialogueTrigger.UNPAID); }
					LevyUtil.Chat(LevyUtil.T("Chat.Unpaid", SettlementSystem.Instance.TownName(te)));
					if (mutiny) MutinySystem.Begin(list, te); // unpaid = immediate mutiny
				}
				SyncBarracks(te);
			}
			foreach (var r in orphans) if (!r.AgentMode) r.DaysUnpaid++; // nobody can pay a homeless regular whose commander is away (an agent body is on no payroll: in the first agent run Pvt. Ada deserted on day 3)

			// desertion rolls
			for (int i = Regulars.Count - 1; i >= 0; i--)
			{
				var r = Regulars[i];
				if (r.Reserve || r.AgentMode || r.DaysUnpaid < 2 || (mutiny && r.Mutinous)) continue; // a mutineer stays and fights for his pay instead of deserting; a soldier in reserve is not on the payroll to desert from
				float chance = LevyConstants.DesertionChanceByDaysUnpaid[Math.Min(r.DaysUnpaid, LevyConstants.DesertionChanceByDaysUnpaid.Length - 1)];
				if (chance <= 0f || Main.rand.NextFloat() >= chance) continue;
				Desert(r);
			}

			foreach (var r in Regulars) r.HazardPaid = false;
			SettlementSystem.Instance.OnDawn(DayNumber);
			RouteTaxes();
			SendRosterSnapshot();
		}

		private void Desert(SoldierRecord rec)
		{
			string weapon = rec.Gear.HasWeapon ? rec.Gear.Weapon.Name : LevyUtil.T("Roster.Nothing");
			var body = BodyOf(rec);
			if (!ReturnKit(rec, body)) return; // nowhere to put the kit: the soldier stays on the roster (retried at the next dawn)
			LevyUtil.Chat(LevyUtil.T("Chat.Deserted", rec.Name, weapon));
			if (body != null)
			{
				DialogueSystem.Bark(body, DialogueTrigger.DESERTED);
				body.State = SoldierState.Desert; body.StateTimer = 0; body.TargetIndex = -1;
				body.NPC.netUpdate = true;
				DesertBookkeeping(body); // the Brain walks the body off the map; it is force-despawned after DesertDespawnTicks
			}
			else Regulars.Remove(rec); // kit already returned above
		}

		/// <summary>Single player only: a housed Tax Collector's take goes to a barracks with TaxToTreasury. In multiplayer taxMoney is per client and stays with the player.</summary>
		private static void RouteTaxes()
		{
			if (Main.netMode != NetmodeID.SinglePlayer) return;
			var player = Main.LocalPlayer;
			if (player == null || !player.active || player.taxMoney <= 0) return;
			foreach (var te in SettlementSystem.Instance.AllBarracks())
			{
				if (!te.TaxToTreasury) continue;
				bool housed = false;
				foreach (var n in SettlementSystem.Instance.TownNpcsOf(te)) if (n != null && n.type == NPCID.TaxCollector) { housed = true; break; }
				if (!housed) continue;
				long amount = player.taxMoney;
				te.Treasury += amount;
				player.taxMoney = 0;
				LevyUtil.Chat(LevyUtil.T("Roster.TaxCollected", LevyUtil.Coins(amount), SettlementSystem.Instance.TownName(te)));
				break;
			}
		}

		// =====================================================================================================
		// Orders
		// =====================================================================================================
		private bool Selected(SoldierRecord rec, Player commander, bool atBarracks, out SoldierNPC body)
		{
			body = null;
			if (rec.CommanderName != commander.name) return false;
			if (rec.AgentMode && global::Levy.Common.Agents.Body.AgentSwitch.Master) return false; // Levy's orders never reach an agent body
			RepairHome(rec);
			if (rec.Reserve) return false; // a soldier in reserve takes no orders (and must not be left Following: that would hold a formation slot open)
			body = BodyOf(rec);
			bool near = body != null && LevyUtil.WithinTiles(body.NPC.Center, commander.Center, LevyConstants.OrderRadius);
			bool picked = OrderReaches(atBarracks, near, body == null, global::Levy.Content.Items.CommandRadio.Has(commander)); // a Command Radio in the commander's pack reaches every levy in the world, whatever the packet said (the server reads the pack, not the client's claim); a soldier on the books with no live body (waiting to respawn, under the render cap) still takes the order, or he would walk out Following
			if (!picked && !MutinySystem.IsMutinous(rec)) _farOrders++; // out of earshot: said so after the order, never silent
			if (picked && MutinySystem.IsMutinous(rec)) { _refusedOrders++; body?.MutinyRefuse(); return false; } // Wage Mutiny: no orders until paid
			return picked;
		}

		/// <summary>Whether an order reaches one levy: from a barracks, within earshot, with no live body to ask (the record takes it), or with a Command Radio in the commander's pack (every levy in the world).</summary>
		internal static bool OrderReaches(bool atBarracks, bool inEarshot, bool noBody, bool commanderHasRadio) => atBarracks || inEarshot || noBody || commanderHasRadio;

		private static readonly HashSet<string> _orderFaults = new();
		/// <summary>An exception while one levy took an order: logged once per kind, and the order goes on to the next levy.</summary>
		internal static void OrderFault(SoldierRecord rec, string what, Exception e)
		{
			if (!_orderFaults.Add(e.GetType().Name + "@" + (e.StackTrace ?? "").Split('\n')[0].Trim())) return;
			Levy.Instance?.Logger.Warn($"[OrderObey] {what} threw on {rec?.Name ?? "-"}; the other levies still took it (logged once per kind): {e}");
		}

		/// <summary>Soldiers that refused the order being issued (Wage Mutiny); reset at the start of each order, reported once at its end.</summary>
		private int _refusedOrders, _farOrders;

		private void ReportRefusals(Player commander)
		{
			if (_refusedOrders > 0) SendToPlayer(commander, LevyUtil.T("Mutiny.Refused", _refusedOrders), LevyConstants.Mutiny.Alarm);
			if (_farOrders > 0) SendToPlayer(commander, LevyUtil.T("Roster.TooFar", _farOrders, LevyConstants.OrderRadius), new Color(255, 200, 120));
			_refusedOrders = 0; _farOrders = 0;
		}

		public virtual void IssueOrder(Player commander, SoldierOrder order, bool atBarracks = false)
		{
			if (LevyUtil.IsClient || commander == null) return;
			bool any = false;
			_refusedOrders = 0; _farOrders = 0;
			var picked = new List<SoldierRecord>();
			for (int i = 0; i < Regulars.Count; i++)
			{
				var rec = Regulars[i];
				// one levy that throws (a stale body, a gear hook of another mod) must never stop the order reaching the rest of the army
				try
				{
					if (!Selected(rec, commander, atBarracks, out var body)) continue;
					rec.Order = order;
					rec.StoodDown = order == SoldierOrder.ReturnToBarracks;
					if (order == SoldierOrder.Hold && body == null) rec.HoldPos = commander.Center;
					any = true; picked.Add(rec);
					body?.ReceiveOrder(order);
				}
				catch (Exception e) { OrderFault(rec, "order " + order, e); }
			}
			OrderAudit.Schedule(commander.name, order, picked);
			try { OfficerSystem.Instance.IssueOrder(commander, order, atBarracks); } catch (Exception e) { OrderFault(null, "officers' order " + order, e); } // his officers obey the same order, by their posture
			ReportRefusals(commander);
			if (any) SendRosterSnapshot();
		}

		public virtual void ToggleHoldFire(Player commander, bool atBarracks = false)
		{
			if (LevyUtil.IsClient || commander == null) return;
			int total = 0, holding = 0;
			_refusedOrders = 0; _farOrders = 0;
			foreach (var rec in Regulars) if (Selected(rec, commander, atBarracks, out _)) { total++; if (rec.HoldFire) holding++; }
			OfficerSystem.Instance.CountStance(commander, atBarracks, spread: false, ref total, ref holding); // his officers vote with the soldiers
			if (total == 0) { ReportRefusals(commander); return; }
			bool set = holding * 2 <= total; // majority holding fire → release; otherwise hold
			for (int i = 0; i < Regulars.Count; i++)
			{
				var rec = Regulars[i];
				try
				{
					if (!Selected(rec, commander, atBarracks, out var body)) continue;
					rec.HoldFire = set;
					if (body != null) { body.NPC.netUpdate = true; if (set) DialogueSystem.Bark(body, DialogueTrigger.HOLD_FIRE); }
				}
				catch (Exception e) { OrderFault(rec, "hold fire", e); }
			}
			OfficerSystem.Instance.SetStance(commander, atBarracks, spread: false, set);
			SendToPlayer(commander, LevyUtil.T(set ? "UI.HoldFire" : "UI.FireAtWill"));
			ReportRefusals(commander);
			SendRosterSnapshot();
		}

		/// <summary>Toggle the wide-formation stance for the commander's soldiers (same majority rule as HoldFire).</summary>
		public virtual void ToggleSpreadOut(Player commander, bool atBarracks = false)
		{
			if (LevyUtil.IsClient || commander == null) return;
			int total = 0, spread = 0, close = 0;
			_refusedOrders = 0; _farOrders = 0;
			foreach (var rec in Regulars) if (Selected(rec, commander, atBarracks, out _)) { total++; if (rec.SpreadOut) spread++; else if (rec.CloseUp) close++; }
			OfficerSystem.Instance.CountFormation(commander, atBarracks, ref total, ref spread, ref close);
			if (total == 0) { ReportRefusals(commander); return; }
			// one button cycles the squad's majority stance: Normal -> Spread out -> Close up -> Normal
			FormationMode next = Formation.Next(Formation.Majority(total, spread, close));
			for (int i = 0; i < Regulars.Count; i++)
			{
				var rec = Regulars[i];
				try
				{
					if (!Selected(rec, commander, atBarracks, out var body)) continue;
					Formation.Apply(rec, next);
					if (body != null) body.NPC.netUpdate = true;
				}
				catch (Exception e) { OrderFault(rec, "spread out", e); }
			}
			OfficerSystem.Instance.ApplyFormation(commander, atBarracks, next);
			SendToPlayer(commander, LevyUtil.T(next == FormationMode.Spread ? "UI.SpreadOut" : next == FormationMode.CloseUp ? "UI.CloseUp" : "UI.NormalRanks"));
			ReportRefusals(commander);
			SendRosterSnapshot();
		}

		// ---- focus target (commander-scoped, runtime only, never saved) ----
		private static readonly Dictionary<string, (int id, int type)> _focusTargets = new();

		/// <summary>Server / single player: the commander's soldiers focus this hostile NPC. -1, an invalid NPC or the same NPC again clears it.</summary>
		public virtual void SetFocusTarget(Player commander, int npcId)
		{
			if (LevyUtil.IsClient || commander == null) return;
			string who = commander.name;
			if (npcId < 0 || npcId >= Main.maxNPCs || !Main.npc[npcId].active || Targeting.SoldierTargeting.IsNeverTarget(Main.npc[npcId]))
			{
				if (_focusTargets.Remove(who)) SendToPlayer(commander, LevyUtil.T("UI2.FocusCleared"));
				return;
			}
			var npc = Main.npc[npcId];
			if (_focusTargets.TryGetValue(who, out var cur) && cur.id == npcId && cur.type == npc.type)
			{
				_focusTargets.Remove(who);
				SendToPlayer(commander, LevyUtil.T("UI2.FocusCleared"));
				return;
			}
			_focusTargets[who] = (npcId, npc.type);
			_focusPositions.Remove(who); // a new designation replaces a standing Focus Attack
			SendToPlayer(commander, LevyUtil.T("UI2.FocusSet", npc.GivenOrTypeName));
		}

		// ---- focus attack position (commander-scoped, runtime only, never saved; sibling of the focus target) ----
		private static readonly Dictionary<string, Vector2> _focusPositions = new();

		/// <summary>
		/// Server / single player: the commander's soldiers attack this world position (and any hostile or critter near it). <paramref name="set"/> false clears;
		/// designating within <see cref="LevyConstants.Targeting.FocusAttackToggleTiles"/> of the standing position clears it too. Replaces a focus target.
		/// </summary>
		public virtual void SetFocusAttack(Player commander, bool set, Vector2 world)
		{
			if (LevyUtil.IsClient || commander == null) return;
			string who = commander.name;
			bool valid = set && !float.IsNaN(world.X) && !float.IsNaN(world.Y) && world.X > 0f && world.Y > 0f
				&& world.X < Main.maxTilesX * LevyConstants.TilePx && world.Y < Main.maxTilesY * LevyConstants.TilePx;
			if (!valid || (_focusPositions.TryGetValue(who, out var cur) && LevyUtil.WithinTiles(cur, world, LevyConstants.Targeting.FocusAttackToggleTiles)))
			{
				if (_focusPositions.Remove(who)) SendToPlayer(commander, LevyUtil.T("UI2.FocusAttackCleared"));
				return;
			}
			_focusPositions[who] = world;
			_focusTargets.Remove(who);
			SendToPlayer(commander, LevyUtil.T("UI2.FocusAttackSet"));
		}

		/// <summary>The world position this commander's soldiers are told to attack, if any.</summary>
		public static bool FocusPositionOf(string commanderName, out Vector2 world)
		{
			world = default;
			return _focusPositions.Count > 0 && !string.IsNullOrEmpty(commanderName) && _focusPositions.TryGetValue(commanderName, out world);
		}

		/// <summary>The NPC index this commander's soldiers should focus, or -1. Clears itself when the NPC died, was replaced in its slot, or stopped being a legal target.</summary>
		public static int FocusTargetOf(string commanderName)
		{
			if (string.IsNullOrEmpty(commanderName) || !_focusTargets.TryGetValue(commanderName, out var f)) return -1;
			if (f.id >= 0 && f.id < Main.maxNPCs)
			{
				var n = Main.npc[f.id];
				if (n.active && n.type == f.type && n.life > 0 && !Targeting.SoldierTargeting.IsNeverTarget(n)) return f.id;
			}
			_focusTargets.Remove(commanderName);
			return -1;
		}

		/// <summary>True when this commander has any focus standing (a locked NPC or an attack position). Server / single player authoritative.</summary>
		public static bool HasFocus(string commanderName)
			=> FocusTargetOf(commanderName) >= 0 || FocusPositionOf(commanderName, out _);

		public static void ClearFocusTargets() { _focusTargets.Clear(); _focusPositions.Clear(); }

		public virtual void Rally(Player commander)
		{
			if (LevyUtil.IsClient || commander == null) return;
			if (RallyCooldown > 0) { SendToPlayer(commander, LevyUtil.T("Roster.RallyCooldown", (RallyCooldown + 59) / 60)); return; }
			FearSystem.Rally(commander.Center, global::Levy.Content.Items.CommandRadio.Has(commander) ? LevyConstants.RadioRallyRadius : LevyConstants.RallyRadius);
			RallyCooldown = LevyConstants.RallyCooldownTicks;
			LevyUtil.Chat(LevyUtil.T("Chat.Rallied"));
		}

		/// <summary>
		/// Re-arm order (server / single player): every living Regular of this commander and every fielded militiaman returns
		/// their kit to the home Armory, then all of them draw again best-first from the current issue slots. Returning
		/// everyone before anyone draws means the whole muster re-deals from one pool. Soldiers with no reachable Armory
		/// keep what they carry. Deployed bodies are told to re-read their weapon profile.
		/// </summary>
		public virtual void Rearm(Player commander)
		{
			if (LevyUtil.IsClient || commander == null) return;
			var batch = ArmedRegulars(commander);
			foreach (var (armory, rec) in batch) armory.ReturnGear(rec.Gear);
			foreach (var (armory, rec) in batch)
			{
				armory.IssueGear(rec);
				RebindBody(BodyOf(rec), rec);
			}
			int total = batch.Count + SettlementSystem.Instance.RearmMilitia();
			SendToPlayer(commander, LevyUtil.T(total > 0 ? "Chat.Rearmed" : "Chat.RearmNone"));
			if (batch.Count > 0) SendRosterSnapshot();
		}

		/// <summary>
		/// Strips one levy's whole kit back to his home Armory (server / single player) and keeps the Armory from issuing him anything until he is issued a kit again (<paramref name="issue"/> true) or loadouts are reset.
		/// Hand locks are dropped; nothing is destroyed: <see cref="ArmoryTE.ReturnGear"/> files every item and spills protected if storage is full. A levy with no Armory keeps his kit.
		/// </summary>
		public virtual bool SetKit(SoldierRecord rec, bool issue)
		{
			if (LevyUtil.IsClient || rec == null || rec.Kind != SoldierKind.Regular || rec.Dead) return false;
			if (rec.AgentMode && global::Levy.Common.Agents.Body.AgentSwitch.Master) return false; // an agent keeps the gear it carries (its gear menu is the agent's own)
			var armory = ArmoryOf(HomeOf(rec));
			if (armory == null) return false;
			rec.LoadoutLocked = false; rec.Gear.LockMask = 0; rec.Gear.Reserved = null;
			if (issue) { rec.Disarmed = false; armory.IssueGear(rec); }
			else { rec.Disarmed = true; armory.ReturnGear(rec.Gear); }
			RebindBody(BodyOf(rec), rec);
			SendRosterSnapshot();
			return true;
		}

		/// <summary>Every living Regular of this commander on active duty, paired with the Armory it draws from; soldiers with no reachable Armory are left out, and a soldier in reserve keeps his kit untouched.</summary>
		private List<(ArmoryTE armory, SoldierRecord rec)> ArmedRegulars(Player commander, bool includeDisarmed = false)
		{
			var batch = new List<(ArmoryTE armory, SoldierRecord rec)>();
			foreach (var rec in Regulars)
			{
				if (rec.CommanderName != commander.name || rec.Dead || rec.Reserve || (rec.Disarmed && !includeDisarmed)) continue;
				if (rec.AgentMode && global::Levy.Common.Agents.Body.AgentSwitch.Master) continue; // an agent body is never re-armed or reset from the Armory
				var armory = ArmoryOf(HomeOf(rec));
				if (armory != null) batch.Add((armory, rec));
			}
			return batch;
		}

		/// <summary>
		/// Full loadout reset (server / single player): every living Regular of this commander gives up every hand lock (<see cref="SoldierRecord.LoadoutLocked"/> and
		/// each per-slot lock in <see cref="SoldierGear.LockMask"/>), returns his whole kit to the home Armory, and then everyone draws again from scratch with the
		/// normal issue pick. The locks are cleared BEFORE the return, so a hand-set item is not held back for its old owner (as a Re-arm does) and goes back into the
		/// one shared pool. Nothing is destroyed: <see cref="ArmoryTE.ReturnGear"/> files every item and spills protected if storage is full. Soldiers with no Armory keep their kit.
		/// </summary>
		public virtual void ResetLoadouts(Player commander)
		{
			if (LevyUtil.IsClient || commander == null) return;
			var batch = ArmedRegulars(commander, true);
			foreach (var (armory, rec) in batch)
			{
				rec.LoadoutLocked = false; rec.Disarmed = false;
				rec.Gear.LockMask = 0;
				rec.Gear.Reserved = null;
				armory.ReturnGear(rec.Gear);
			}
			foreach (var (armory, rec) in batch)
			{
				armory.IssueGear(rec);
				RebindBody(BodyOf(rec), rec);
			}
			SendToPlayer(commander, batch.Count == 0 ? LevyUtil.T("Chat.LoadoutsResetNone") : LevyUtil.T(batch.Count == 1 ? "Chat.LoadoutsResetOne" : "Chat.LoadoutsReset", batch.Count));
			if (batch.Count > 0) SendRosterSnapshot();
		}

		public virtual void AssignPatrol(SoldierRecord rec, Point16 a, Point16 b)
		{
			if (LevyUtil.IsClient || rec == null || rec.Reserve) return;
			rec.PatrolA = a; rec.PatrolB = b;
			rec.Order = SoldierOrder.Patrol; rec.StoodDown = false;
			BodyOf(rec)?.ReceiveOrder(SoldierOrder.Patrol);
			SendRosterSnapshot();
		}

		// =====================================================================================================
		// Hooks for other modules
		// =====================================================================================================
		public virtual void OnMainBossKilled(NPC boss)
		{
			if (LevyUtil.IsClient || boss == null) return;
			// Defer crediting until the whole fight is over: the Twins are two main-boss roots and the Eater of Worlds' head
			// whoAmI shifts as it splits, so crediting per boss NPC would double-count the Twins and miss the Eater.
			if (Common.Fear.FearSystem.AnotherMainBossAlive(boss)) return;
			Common.Dialogue.RosterFacts.BossEndTick = (int)Main.GameUpdateCount;
			int veterans = 0;
			foreach (var r in Regulars) if (r.Veteran) veterans++;
			bool changed = false;
			foreach (var rec in Regulars)
			{
				if (rec.Dead || rec.EngagedBosses.Count == 0) continue; // engaged at least one main boss this fight
				rec.BossFightsSurvived++;
				changed = true;
				var body = BodyOf(rec);
				if (body != null) DialogueSystem.Bark(body, DialogueTrigger.VICTORY);
				if (!rec.Veteran && rec.BossFightsSurvived >= LevyConstants.VeteranBossFights && veterans < LevyConstants.VeteranMaxFraction * Regulars.Count)
				{
					rec.Veteran = true; veterans++;
					rec.Name = rec.RankPrefix + " " + BaseName(rec.Name);
					if (body != null) { body.NPC.GivenName = rec.Name; body.NPC.netUpdate = true; DialogueSystem.Bark(body, DialogueTrigger.VETERAN); }
					LevyUtil.Chat(LevyUtil.T("Chat.Veteran", rec.Name));
				}
			}
			foreach (var rec in Regulars) rec.EngagedBosses.Clear();
			if (changed) SendRosterSnapshot();
		}

		/// <summary>
		/// The commander fell (server / single player, from <c>LevyPlayer.Kill</c>). No order is issued: the roster keeps every standing order through a death, so a fight
		/// that is still on is never abandoned by a command and nothing has to be re-ordered after the respawn. While the commander is down the brain walks a Follow
		/// soldier home on its own (unless the fight goes on without him: a beaten boss with the army in its leash, then it rallies where he fell; EnemyTargeting.LostFightHolds), and it falls in behind again the moment he lives, with its Follow order intact (Hold, Patrol and Search orders are untouched).
		/// Morale is the fear system's business (<c>FearSystem.OnPlayerDied</c>), not an order.
		/// </summary>
		public virtual void OnCommanderDied(Player commander)
		{
		}

		// =====================================================================================================
		// Multiplayer
		// =====================================================================================================
		/// <summary>Server: send the whole regulars list to every client (display-only copies).</summary>
		public void SendRosterSnapshot()
		{
			if (!LevyUtil.IsServer) return;
			var p = LevyPackets.New(LevyPacket.RosterSnapshot);
			WriteRoster(p);
			p.Send();
		}

		private void WriteRoster(BinaryWriter writer)
		{
			writer.Write(Regulars.Count);
			foreach (var r in Regulars) r.WriteSnapshot(writer);
		}

		/// <summary>Client: replace the display-only regulars list with a snapshot.</summary>
		internal void ReadRoster(BinaryReader reader)
		{
			int n = reader.ReadInt32();
			if (n < 0 || n > LevyConstants.MaxSnapshotRecords) return;
			Regulars.Clear();
			for (int i = 0; i < n; i++) Regulars.Add(SoldierRecord.ReadSnapshot(reader));
		}

		public override void NetSend(BinaryWriter writer) => WriteRoster(writer);
		public override void NetReceive(BinaryReader reader) => ReadRoster(reader);

		// =====================================================================================================
		// Persistence
		// =====================================================================================================
		public override void SaveWorldData(TagCompound tag)
		{
			var list = new List<TagCompound>(); foreach (var r in Regulars) list.Add(r.Save()); tag["regulars"] = list;
			var mem = new List<TagCompound>(); foreach (var r in Memorial) mem.Add(r.Save()); tag["memorial"] = mem;
			tag["nextId"] = NextId; tag["day"] = DayNumber;
			var deadIds = new List<int>(); var deadTimers = new List<int>();
			foreach (var r in Regulars) if (r.Dead) { deadIds.Add(r.Id); deadTimers.Add(r.RespawnTimer); }
			tag["deadIds"] = deadIds; tag["deadTimers"] = deadTimers;
		}

		public override void LoadWorldData(TagCompound tag)
		{
			Regulars.Clear(); Memorial.Clear();
			foreach (var t in tag.GetList<TagCompound>("regulars")) Regulars.Add(SoldierRecord.Load(t));
			foreach (var t in tag.GetList<TagCompound>("memorial")) Memorial.Add(SoldierRecord.Load(t));
			NextId = tag.GetInt("nextId"); if (NextId < 1) NextId = 1; DayNumber = tag.GetInt("day");
			foreach (var r in Regulars) if (r.Id >= NextId) NextId = r.Id + 1;
			foreach (var r in Memorial) if (r.Id >= NextId) NextId = r.Id + 1;
			var deadIds = tag.GetList<int>("deadIds"); var deadTimers = tag.GetList<int>("deadTimers");
			for (int i = 0; i < deadIds.Count; i++)
			{
				var r = FindById(deadIds[i]);
				if (r == null) continue;
				r.Dead = true; r.RespawnTimer = i < deadTimers.Count ? Math.Max(0, deadTimers[i]) : 0; r.CurrentHp = 0;
			}
			ResetRuntime();
		}

		private void ResetRuntime()
		{
			foreach (var r in Regulars) { r.BodyIndex = -1; r.CommanderIndex = -1; r.EngagedBosses.Clear(); r.Fear = 0f; }
			foreach (var r in Memorial) { r.BodyIndex = -1; r.CommanderIndex = -1; r.Dead = true; }
			_bodies.Clear(); _deserters.Clear(); _deployScratch.Clear(); _onlineByName.Clear();
			_deployTimer = 0; _snapshotTimer = 0; _feedTimer = 0; _spoilsTimer = 0; _spoilsSoundCd = 0; RallyCooldown = 0; _focusTargets.Clear(); _focusPositions.Clear();
			_dawnInit = false; _lastDayTime = Main.dayTime;
			ResetActiveArmy();
		}

		public override void OnWorldLoad()
		{
			// tModLoader renumbers tile-entity IDs on every world load (WorldFile.cs: tileEntity.ID = num2++), so the saved
			// HomeBarracksId is stale. Re-resolve each home from its saved tile position, which is stable.
			var set = SettlementSystem.Instance;
			void Rehome(SoldierRecord r) { if (r == null) return; if (r.HomePos != Terraria.DataStructures.Point16.NegativeOne) { var b = set.BarracksAt(r.HomePos); r.HomeBarracksId = b?.ID ?? -1; } else r.HomeBarracksId = -1; }
			foreach (var r in Regulars) Rehome(r);
			foreach (var r in Memorial) Rehome(r);
			ResetRuntime();
		}

		public override void ClearWorld()
		{
			Regulars.Clear(); Memorial.Clear(); NextId = 1; DayNumber = 0;
			ResetRuntime();
		}
	}
}
