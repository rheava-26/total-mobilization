using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Levy.Common.Net;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Util;

namespace Levy.Common.Work
{
	/// <summary>What a worker takes from a claim.</summary>
	public enum ClaimTake : byte { Ores = 0, OresGems = 1, Everything = 2 }
	/// <summary>Where a worker's haul goes.</summary>
	public enum ClaimHaul : byte { Commander = 0, Chest = 1, Keep = 2 }

	/// <summary>
	/// One Mining Claim: a rectangle of tiles (inclusive) the levies of a work detail dig, with the rules for the detail. Saved with the world, mirrored to every client.
	/// The runtime memory of what the workers have seen (<see cref="Sight"/>) is not part of the data and is rebuilt as they explore.
	/// </summary>
	public sealed class Claim
	{
		public const int MaxW = 300, MaxH = 200, MinSide = 3, MaxWorkers = 12;
		public int Id, X0, Y0, X1, Y1;
		public ClaimTake Take = ClaimTake.Ores;
		public bool Building;
		public ClaimHaul Haul = ClaimHaul.Commander;
		public int ChestX = -1, ChestY = -1;
		public int Workers = 2;
		public string Owner = "";
		/// <summary>The workers' shared memory of this claim (server only; null until a worker looks).</summary>
		internal ClaimSight Sight;

		public int W => X1 - X0 + 1;
		public int H => Y1 - Y0 + 1;
		public string Name => "Mining Claim " + (Id + 1);
		public bool Contains(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
		public Rectangle Tiles => new Rectangle(X0, Y0, W, H);
		public Vector2 Center => new Vector2((X0 + X1 + 1) * 8f, (Y0 + Y1 + 1) * 8f);

		/// <summary>Clamp a requested rectangle to the allowed size and the world.</summary>
		public static bool Normalize(ref int x0, ref int y0, ref int x1, ref int y1)
		{
			if (x1 < x0) (x0, x1) = (x1, x0);
			if (y1 < y0) (y0, y1) = (y1, y0);
			x0 = Math.Max(10, x0); y0 = Math.Max(10, y0);
			x1 = Math.Min(Main.maxTilesX - 11, x1); y1 = Math.Min(Main.maxTilesY - 11, y1);
			if (x1 - x0 + 1 > MaxW) x1 = x0 + MaxW - 1;
			if (y1 - y0 + 1 > MaxH) y1 = y0 + MaxH - 1;
			return x1 - x0 + 1 >= MinSide && y1 - y0 + 1 >= MinSide;
		}

		public void Write(BinaryWriter w)
		{
			w.Write(Id); w.Write(X0); w.Write(Y0); w.Write(X1); w.Write(Y1);
			w.Write((byte)Take); w.Write(Building); w.Write((byte)Haul); w.Write(ChestX); w.Write(ChestY); w.Write((byte)Workers); w.Write(Owner ?? "");
		}

		public static Claim Read(BinaryReader r)
		{
			var c = new Claim { Id = r.ReadInt32(), X0 = r.ReadInt32(), Y0 = r.ReadInt32(), X1 = r.ReadInt32(), Y1 = r.ReadInt32() };
			c.Take = (ClaimTake)Math.Min((byte)2, r.ReadByte()); c.Building = r.ReadBoolean(); c.Haul = (ClaimHaul)Math.Min((byte)2, r.ReadByte());
			c.ChestX = r.ReadInt32(); c.ChestY = r.ReadInt32(); c.Workers = Math.Clamp((int)r.ReadByte(), 1, MaxWorkers); c.Owner = r.ReadString();
			return c;
		}

		public TagCompound Save() => new TagCompound
		{
			["id"] = Id, ["x0"] = X0, ["y0"] = Y0, ["x1"] = X1, ["y1"] = Y1, ["take"] = (byte)Take, ["build"] = Building, ["haul"] = (byte)Haul,
			["cx"] = ChestX, ["cy"] = ChestY, ["workers"] = Workers, ["owner"] = Owner ?? "",
		};

		public static Claim Load(TagCompound t) => new Claim
		{
			Id = t.GetInt("id"), X0 = t.GetInt("x0"), Y0 = t.GetInt("y0"), X1 = t.GetInt("x1"), Y1 = t.GetInt("y1"),
			Take = (ClaimTake)Math.Min((byte)2, t.GetByte("take")), Building = t.GetBool("build"), Haul = (ClaimHaul)Math.Min((byte)2, t.GetByte("haul")),
			ChestX = t.ContainsKey("cx") ? t.GetInt("cx") : -1, ChestY = t.ContainsKey("cy") ? t.GetInt("cy") : -1,
			Workers = Math.Clamp(t.ContainsKey("workers") ? t.GetInt("workers") : 2, 1, MaxWorkers), Owner = t.GetString("owner"),
		};
	}

	/// <summary>
	/// The world's Mining Claims. The server (or single player) owns them: a client asks through <see cref="LevyPacket.ClaimOp"/> and receives the whole list back through
	/// <see cref="LevyPacket.ClaimList"/>. ClaimOp layouts after the op byte: 0 create: x0 y0 x1 y1 (ints); 1 rules: id, take, building, haul, chestX, chestY, workers; 2 delete: id;
	/// 3 send workers: id (the sender's nearest free regulars, up to the claim's worker count); 4 send squad: id (every regular the sender's orders reach, up to the claim's worker count).
	/// </summary>
	public sealed class ClaimSystem : ModSystem
	{
		public static readonly List<Claim> All = new();
		private static int _next;
		/// <summary>Bumped on every change; the outline and the panel redraw from it.</summary>
		public static int Version;

		public static Claim Get(int id) { for (int i = 0; i < All.Count; i++) if (All[i].Id == id) return All[i]; return null; }

		public static Claim At(int x, int y) { for (int i = All.Count - 1; i >= 0; i--) if (All[i].Contains(x, y)) return All[i]; return null; }

		public override void Load()
		{
			LevyPackets.Register(LevyPacket.ClaimOp, OnClaimOp);
			LevyPackets.Register(LevyPacket.ClaimList, OnClaimList);
		}

		public override void OnWorldLoad() { All.Clear(); _next = 0; Version++; }
		public override void OnWorldUnload() { All.Clear(); _next = 0; Version++; }

		public override void SaveWorldData(TagCompound tag)
		{
			if (All.Count == 0) return;
			var list = new List<TagCompound>();
			foreach (var c in All) list.Add(c.Save());
			tag["claims"] = list; tag["next"] = _next;
		}

		public override void LoadWorldData(TagCompound tag)
		{
			All.Clear(); _next = 0;
			if (tag.ContainsKey("claims")) foreach (var t in tag.GetList<TagCompound>("claims")) { var c = Claim.Load(t); All.Add(c); _next = Math.Max(_next, c.Id + 1); }
			if (tag.ContainsKey("next")) _next = Math.Max(_next, tag.GetInt("next"));
			Version++;
		}

		public override void NetSend(BinaryWriter writer) => WriteAll(writer);
		public override void NetReceive(BinaryReader reader) => ReadAll(reader);

		public static void WriteAll(BinaryWriter w) { w.Write((byte)Math.Min(255, All.Count)); for (int i = 0; i < All.Count && i < 255; i++) All[i].Write(w); }

		public static void ReadAll(BinaryReader r)
		{
			int n = r.ReadByte(); var keep = new Dictionary<int, ClaimSight>();
			foreach (var c in All) if (c.Sight != null) keep[c.Id] = c.Sight;
			All.Clear();
			for (int i = 0; i < n; i++) { var c = Claim.Read(r); if (keep.TryGetValue(c.Id, out var s)) c.Sight = s; All.Add(c); _next = Math.Max(_next, c.Id + 1); }
			Version++;
		}

		/// <summary>Server: tell every client the list changed.</summary>
		public static void Broadcast()
		{
			Version++;
			if (Main.netMode != NetmodeID.Server) return;
			var p = LevyPackets.New(LevyPacket.ClaimList); WriteAll(p); p.Send();
		}

		private static void OnClaimList(BinaryReader r, int whoAmI) { if (Main.netMode == NetmodeID.MultiplayerClient) ReadAll(r); }

		// ------------------------------------------------------------------ requests (client or single player)
		public static void RequestCreate(int x0, int y0, int x1, int y1)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient) { var p = LevyPackets.New(LevyPacket.ClaimOp); p.Write((byte)0); p.Write(x0); p.Write(y0); p.Write(x1); p.Write(y1); p.Send(); }
			else Create(Main.LocalPlayer, x0, y0, x1, y1);
		}

		public static void RequestRules(Claim c)
		{
			if (c == null) return;
			if (Main.netMode == NetmodeID.MultiplayerClient)
			{
				var p = LevyPackets.New(LevyPacket.ClaimOp); p.Write((byte)1); p.Write(c.Id); p.Write((byte)c.Take); p.Write(c.Building); p.Write((byte)c.Haul); p.Write(c.ChestX); p.Write(c.ChestY); p.Write(c.Workers); p.Send();
			}
			else { WorkSystem.ClaimChanged(c); Broadcast(); }
		}

		public static void RequestDelete(Claim c)
		{
			if (c == null) return;
			if (Main.netMode == NetmodeID.MultiplayerClient) { var p = LevyPackets.New(LevyPacket.ClaimOp); p.Write((byte)2); p.Write(c.Id); p.Send(); }
			else Delete(c.Id);
		}

		public static void RequestSend(Claim c, bool squad)
		{
			if (c == null) return;
			if (Main.netMode == NetmodeID.MultiplayerClient) { var p = LevyPackets.New(LevyPacket.ClaimOp); p.Write((byte)(squad ? 4 : 3)); p.Write(c.Id); p.Send(); }
			else WorkSystem.SendWorkers(Main.LocalPlayer, c, squad);
		}

		public static void RequestAssign(SoldierRecord rec, int claimId)
		{
			if (rec == null) return;
			if (Main.netMode == NetmodeID.MultiplayerClient) { var p = LevyPackets.New(LevyPacket.WorkAssign); p.Write(rec.Id); p.Write(claimId); p.Send(); }
			else WorkSystem.AssignFrom(Main.LocalPlayer, rec.Id, claimId);
		}

		// ------------------------------------------------------------------ server side
		public static Claim Create(Player owner, int x0, int y0, int x1, int y1)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient || owner == null) return null;
			if (!Claim.Normalize(ref x0, ref y0, ref x1, ref y1)) { RosterSystem.SendToPlayer(owner, LevyUtil.T("Work.TooSmall", Claim.MinSide), new Color(255, 200, 120)); return null; }
			if (All.Count >= 32) { RosterSystem.SendToPlayer(owner, LevyUtil.T("Work.TooMany"), new Color(255, 200, 120)); return null; }
			var c = new Claim { Id = _next++, X0 = x0, Y0 = y0, X1 = x1, Y1 = y1, Owner = owner.name };
			All.Add(c);
			RosterSystem.SendToPlayer(owner, LevyUtil.T("Work.Made", c.Name, c.W, c.H), new Color(160, 230, 160));
			Broadcast();
			return c;
		}

		public static void Delete(int id)
		{
			var c = Get(id); if (c == null) return;
			All.Remove(c);
			WorkSystem.ClaimRemoved(id);
			Broadcast();
		}

		private static void OnClaimOp(BinaryReader r, int whoAmI)
		{
			byte op = r.ReadByte();
			int a = 0, b = 0, cx = 0, d = 0, id = -1; byte take = 0, haul = 0; bool build = false; int chx = -1, chy = -1, workers = 1;
			if (op == 0) { a = r.ReadInt32(); b = r.ReadInt32(); cx = r.ReadInt32(); d = r.ReadInt32(); }
			else if (op == 1) { id = r.ReadInt32(); take = r.ReadByte(); build = r.ReadBoolean(); haul = r.ReadByte(); chx = r.ReadInt32(); chy = r.ReadInt32(); workers = r.ReadInt32(); }
			else id = r.ReadInt32();
			if (Main.netMode != NetmodeID.Server) return;
			if (whoAmI < 0 || whoAmI >= Main.maxPlayers || !Main.player[whoAmI].active) return;
			var sender = Main.player[whoAmI];
			switch (op)
			{
				case 0: Create(sender, a, b, cx, d); break;
				case 1:
				{
					var c = Get(id); if (c == null) return;
					c.Take = (ClaimTake)Math.Min((byte)2, take); c.Building = build; c.Haul = (ClaimHaul)Math.Min((byte)2, haul); c.Workers = Math.Clamp(workers, 1, Claim.MaxWorkers);
					c.ChestX = chx; c.ChestY = chy;
					if (c.Haul == ClaimHaul.Chest && !ValidChest(c)) c.Haul = ClaimHaul.Commander;
					WorkSystem.ClaimChanged(c); Broadcast();
					break;
				}
				case 2: Delete(id); break;
				case 3: { var c = Get(id); if (c != null) WorkSystem.SendWorkers(sender, c, false); break; }
				case 4: { var c = Get(id); if (c != null) WorkSystem.SendWorkers(sender, c, true); break; }
			}
		}

		/// <summary>True when the claim's linked chest tile still holds a chest.</summary>
		public static bool ValidChest(Claim c) => c != null && c.ChestX >= 0 && WorldGen.InWorld(c.ChestX, c.ChestY, 2) && Chest.FindChest(c.ChestX, c.ChestY) >= 0;
	}
}
