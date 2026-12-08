using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Net;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// Makes what an agent body does audible and visible on a client. The body acts on the SERVER (its tool swings, tile hits and breaks, placements and item uses run vanilla's own Player.ItemCheck on the lent dummy inside
	/// <see cref="AgentFrame.Run"/>), and a dedicated server plays no sound and keeps no dust, so a client saw and heard nothing (a remote player's own actions reach other clients as input they replay; a body has no client).
	/// While a frame runs on the server, every sound it asks for (Item_1 swing, the tile's own hit and break sound, a placement's, an item's UseSound: the Magic Mirror's) and the dust it makes (digging, the mirror and recall
	/// dust, at both ends of a teleport) are caught at the two engine entry points (SoundEngine.PlaySound for a sound style, Dust.NewDust) and sent in one compact <see cref="LevyPacket.AgentFx"/> to the clients within
	/// earshot, throttled (the same sound from one body at most every few ticks, a global packet budget per tick, a dust batch capped). Single player and a client never install the hooks: there the same code runs in the
	/// process that has the speakers and the dust, and plays on its own. Hurt and death sounds are the body's NPC.HitSound / DeathSound (an ordinary levy's, set the same way), played by the client's own NPC code.
	/// </summary>
	public sealed class AgentSoundRelay : ModSystem
	{
		public static long SoundsRelayed, DustRelayed, PacketsSent;
		public static string LastSound = "";
		/// <summary>Clients this far (px) from the effect hear and see it: a screen and a half.</summary>
		public const float Range = 2600f;
		private const int SoundGapTicks = 4, PacketBudgetPerTick = 16, DustPerBatch = 24, DustGapTicks = 3;
		private static readonly Dictionary<long, uint> _last = new();
		private static uint _budgetTick; private static int _budget;
		private static uint _dustTick; private static readonly List<DustFx> _dust = new(); private static Vector2 _dustAt; private static int _dustLevy = -1;
		private static bool _hooked;

		private struct DustFx { public float X, Y, Vx, Vy, Scale; public byte W, H, Alpha; public short Type; }

		public override void Load()
		{
			LevyPackets.Register(LevyPacket.AgentFx, Handle);
			if (!Main.dedServ) return;
			On_SoundEngine.PlaySound_refSoundStyle_Nullable1_SoundUpdateCallback += SoundDetour;
			On_Dust.NewDust += DustDetour;
			On_WorldGen.KillTile += KillTileDetour;
			_hooked = true;
		}

		public override void Unload()
		{
			if (!_hooked) return;
			On_SoundEngine.PlaySound_refSoundStyle_Nullable1_SoundUpdateCallback -= SoundDetour;
			On_Dust.NewDust -= DustDetour;
			On_WorldGen.KillTile -= KillTileDetour;
			_hooked = false;
		}

		private static ReLogic.Utilities.SlotId SoundDetour(On_SoundEngine.orig_PlaySound_refSoundStyle_Nullable1_SoundUpdateCallback orig, ref SoundStyle style, Vector2? position, SoundUpdateCallback updateCallback)
		{
			try { if (AgentFrame.CurrentLevy >= 0 && Main.netMode == NetmodeID.Server && updateCallback == null && !style.IsLooped) RelaySound(style, position); }
			catch (Exception) { }
			return orig(ref style, position, updateCallback);
		}

		/// <summary>Vanilla plays a tile's hit and break sound only where there is a client (WorldGen.KillTile skips it on a dedicated server: the client that mined it plays its own, a remote client replays the mining packet). A body's hit has no client behind it, so while its frame runs the sound is asked for here, before the tile goes, and the engine hook above relays it.</summary>
		private static void KillTileDetour(On_WorldGen.orig_KillTile orig, int i, int j, bool fail, bool effectOnly, bool noItem)
		{
			try { if (AgentFrame.CurrentLevy >= 0 && Main.netMode == NetmodeID.Server && !effectOnly && WorldGen.InWorld(i, j, 1)) { Tile t = Main.tile[i, j]; if (t.HasTile) WorldGen.KillTile_PlaySounds(i, j, fail, t); } }
			catch (Exception) { }
			orig(i, j, fail, effectOnly, noItem);
		}

		private static int DustDetour(On_Dust.orig_NewDust orig, Vector2 position, int width, int height, int type, float speedX, float speedY, int alpha, Color newColor, float scale)
		{
			try { if (AgentFrame.CurrentLevy >= 0 && Main.netMode == NetmodeID.Server && _dust.Count < DustPerBatch) CaptureDust(position, width, height, type, speedX, speedY, alpha, scale); }
			catch (Exception) { }
			return orig(position, width, height, type, speedX, speedY, alpha, newColor, scale);
		}

		private static bool Budget()
		{
			if (_budgetTick != Main.GameUpdateCount) { _budgetTick = Main.GameUpdateCount; _budget = 0; }
			return _budget++ < PacketBudgetPerTick;
		}

		private static Vector2 BodyPos()
		{
			var r = global::Levy.Common.Systems.RosterSystem.Instance?.FindById(AgentFrame.CurrentLevy);
			return r != null && r.HasBody && r.BodyIndex >= 0 && r.BodyIndex < Main.maxNPCs ? Main.npc[r.BodyIndex].Center : Vector2.Zero;
		}

		private static void RelaySound(SoundStyle style, Vector2? position)
		{
			Vector2 at = position ?? BodyPos();
			long key = ((long)AgentFrame.CurrentLevy << 32) ^ (uint)(style.SoundPath?.GetHashCode() ?? 0);
			if (_last.TryGetValue(key, out uint t) && Main.GameUpdateCount - t < SoundGapTicks) return;
			if (_last.Count > 512) _last.Clear();
			_last[key] = Main.GameUpdateCount;
			SoundsRelayed++; LastSound = style.SoundPath ?? "";
			if (!Budget() || string.IsNullOrEmpty(style.SoundPath)) return;
			var vars = style.Variants.ToArray();
			SendNear(at, p =>
			{
				p.Write((byte)0); p.Write(at.X); p.Write(at.Y); p.Write(style.SoundPath); p.Write((byte)style.Type);
				p.Write((byte)Math.Min(vars.Length, 32)); for (int i = 0; i < vars.Length && i < 32; i++) p.Write((short)vars[i]);
				p.Write(style.Volume); p.Write(style.Pitch); p.Write(style.PitchVariance); p.Write((byte)Math.Clamp(style.MaxInstances, 0, 255));
			});
		}

		private static void CaptureDust(Vector2 pos, int w, int h, int type, float vx, float vy, int alpha, float scale)
		{
			if (_dustTick != Main.GameUpdateCount) { FlushDust(); _dustTick = Main.GameUpdateCount; }
			if (_dust.Count == 0) { _dustAt = pos; _dustLevy = AgentFrame.CurrentLevy; }
			_dust.Add(new DustFx { X = pos.X, Y = pos.Y, W = (byte)Math.Clamp(w, 0, 255), H = (byte)Math.Clamp(h, 0, 255), Type = (short)type, Vx = vx, Vy = vy, Alpha = (byte)Math.Clamp(alpha, 0, 255), Scale = scale });
			DustRelayed++;
		}

		/// <summary>Sends what the last tick's frame made as dust (one packet), at most one batch every few ticks per body. Called from the system's own tick, so a batch never waits more than a tick.</summary>
		private static void FlushDust()
		{
			if (_dust.Count == 0) return;
			var batch = new List<DustFx>(_dust); _dust.Clear();
			long key = (long)_dustLevy << 32 | 0xD057u;
			if (_last.TryGetValue(key, out uint t) && Main.GameUpdateCount - t < DustGapTicks) return;
			_last[key] = Main.GameUpdateCount;
			if (!Budget()) return;
			Vector2 at = _dustAt;
			SendNear(at, p =>
			{
				p.Write((byte)1); p.Write((byte)batch.Count);
				foreach (var d in batch) { p.Write(d.X); p.Write(d.Y); p.Write(d.W); p.Write(d.H); p.Write(d.Type); p.Write(d.Vx); p.Write(d.Vy); p.Write(d.Alpha); p.Write(d.Scale); }
			});
		}

		public override void PostUpdateEverything() { if (_hooked && _dust.Count > 0 && _dustTick != Main.GameUpdateCount) FlushDust(); }

		private static void SendNear(Vector2 at, Action<ModPacket> write)
		{
			for (int i = 0; i < Main.maxPlayers; i++)
			{
				Player pl = Main.player[i];
				if (!pl.active || Netplay.Clients[i] == null || !Netplay.Clients[i].IsConnected() || Vector2.DistanceSquared(pl.Center, at) > Range * Range) continue;
				var p = LevyPackets.New(LevyPacket.AgentFx); write(p); p.Send(toClient: i); PacketsSent++;
			}
		}

		private static void Handle(BinaryReader r, int from)
		{
			if (Main.dedServ) return;
			byte kind = r.ReadByte();
			if (kind == 0)
			{
				float x = r.ReadSingle(), y = r.ReadSingle(); string path = r.ReadString(); var type = (SoundType)r.ReadByte();
				int nv = r.ReadByte(); var vars = new int[nv]; for (int i = 0; i < nv; i++) vars[i] = r.ReadInt16();
				float vol = r.ReadSingle(), pitch = r.ReadSingle(), pv = r.ReadSingle(); int max = r.ReadByte();
				if (Main.netMode != NetmodeID.MultiplayerClient) return;
				SoundStyle s = nv > 0 ? new SoundStyle(path, vars, type) : new SoundStyle(path, type);
				s.Volume = vol; s.Pitch = pitch; s.PitchVariance = pv; if (max > 0) s.MaxInstances = max;
				SoundEngine.PlaySound(in s, new Vector2(x, y));
			}
			else
			{
				int n = r.ReadByte();
				for (int i = 0; i < n; i++)
				{
					float x = r.ReadSingle(), y = r.ReadSingle(); int w = r.ReadByte(), h = r.ReadByte(), type = r.ReadInt16(); float vx = r.ReadSingle(), vy = r.ReadSingle(); int a = r.ReadByte(); float sc = r.ReadSingle();
					if (Main.netMode != NetmodeID.MultiplayerClient || type < 0 || (type >= DustID.Count && DustLoader.GetDust(type) == null)) continue;
					Dust.NewDust(new Vector2(x, y), w, h, type, vx, vy, a, default, sc);
				}
			}
		}
	}
}
