using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Body
{
	/// <summary>Pylon travel under the vanilla rules (the real <see cref="TeleportPylonsSystem.HandleTeleportRequest"/> does the move; the checks before it only name the refusal).</summary>
	internal static class AgentPylons
	{
		public static long Teleports;
		private static MethodInfo _accepts;

		public static TeleportPylonInfo? At(Point tile)
		{
			foreach (var p in Main.PylonSystem.Pylons) if (Math.Abs(p.PositionInTiles.X - tile.X) <= 1 && Math.Abs(p.PositionInTiles.Y - tile.Y) <= 2) return p;
			return null;
		}

		public static string TypeName(TeleportPylonInfo p) => p.ModPylon != null ? p.ModPylon.Name : p.TypeOfPylon.ToString();

		/// <summary>The pylon nearest a position (pixels), or null.</summary>
		public static TeleportPylonInfo? Nearest(Vector2 pos)
		{
			TeleportPylonInfo? best = null; float bd = float.MaxValue;
			foreach (var p in Main.PylonSystem.Pylons) { float d = Vector2.DistanceSquared(pos, p.PositionInTiles.ToWorldCoordinates()); if (d < bd) { bd = d; best = p; } }
			return best;
		}

		/// <summary>Whether a pylon accepts the teleport (the biome rule); reflected from vanilla's private check. null when it cannot be read.</summary>
		public static bool? Accepts(TeleportPylonInfo p, Player d)
		{
			try
			{
				_accepts ??= typeof(TeleportPylonsSystem).GetMethod("DoesPylonAcceptTeleportation", BindingFlags.NonPublic | BindingFlags.Instance);
				var sys = Main.PylonSystem;
				var sm = typeof(TeleportPylonsSystem).GetField("_sceneMetrics", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(sys) as SceneMetrics;
				sm?.ScanAndExportToMain(new SceneMetricsScanSettings { VisualScanArea = null, BiomeScanCenterPositionInWorld = p.PositionInTiles.ToWorldCoordinates(), ScanOreFinderData = false });
				return _accepts == null ? null : (bool?)_accepts.Invoke(sys, new object[] { p, d });
			}
			catch (Exception) { return null; }
		}

		/// <summary>Why a teleport to <paramref name="dest"/> from a body standing near a pylon would be refused, or null when the rules pass.</summary>
		public static string Why(AgentBody b, TeleportPylonInfo dest)
		{
			var n = b.Npc; if (n == null) return "no body";
			var from = Nearest(n.NPC.Center);
			if (from == null) return "the world has no pylons";
			if (NPC.AnyDanger(quickBossNPCCheck: false, ignorePillarsAndMoonlordCountdown: true)) return "a boss or an invasion is active: pylons refuse to teleport during danger";
			int need = dest.TypeOfPylon == TeleportPylonType.Victory ? 0 : 2;
			if (!TeleportPylonsSystem.DoesPositionHaveEnoughNPCs(need, from.Value.PositionInTiles)) return $"the pylon you stand at has fewer than {need} town NPCs housed near it (homes within its zone, each within 100 tiles of home)";
			if (!TeleportPylonsSystem.DoesPositionHaveEnoughNPCs(need, dest.PositionInTiles)) return $"the destination pylon has fewer than {need} town NPCs housed near it";
			if (!NPC.downedPlantBoss && dest.PositionInTiles.Y > Main.worldSurface && Framing.GetTileSafely(dest.PositionInTiles.X, dest.PositionInTiles.Y).WallType == 87) return "that pylon is inside the Lihzahrd Temple, closed until Plantera is dead";
			return null;
		}
	}

	internal sealed class PylonTeleportAction : AgentAction
	{
		private readonly Point _to; private Point _origin;
		public PylonTeleportAction(Point to) { _to = to; }
		public override string Name => "use_pylon";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			var dest = AgentPylons.At(_to); if (dest == null) return Fail($"no pylon at ({_to.X},{_to.Y}); pylon_list names them");
			string why = AgentPylons.Why(b, dest.Value); if (why != null) return Fail("refused: " + why);
			var n = b.Npc; _origin = TileNav.FeetTile(n.NPC.Bottom);
			bool near = false;
			var o = AgentFrame.Run(b, null, null, 0, d =>
			{
				near = TeleportPylonsSystem.IsPlayerNearAPylon(d);
				if (near) Main.PylonSystem.HandleTeleportRequest(dest.Value, d.whoAmI);
			});
			if (!o.Ok) return Fail("the body's hands are busy; try again");
			if (!near) return Fail("not close enough to a pylon (stand within reach of its tile, as a player must)");
			if (!o.Teleported)
			{
				var acc = AgentPylons.Accepts(dest.Value, n.Dummy);
				return Fail("vanilla refused the teleport" + (acc == false ? ": the destination's biome rule is not met (" + AgentPylons.TypeName(dest.Value) + " pylons need their biome around them)" : " (the pylon you stand at may fail its own biome rule)"));
			}
			AgentPylons.Teleports++;
			return Ok($"teleported from {P(_origin)} to the {AgentPylons.TypeName(dest.Value)} pylon at {P(_to)}");
		}
	}

	internal sealed class PylonListAction : AgentAction
	{
		public override string Name => "pylon_list";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			var list = Main.PylonSystem.Pylons; if (list.Count == 0) return Ok("the world has no pylons");
			var n = b.Npc; var parts = new List<string>(); var here = AgentPylons.Nearest(n.NPC.Center);
			foreach (var p in list)
			{
				string why = AgentPylons.Why(b, p);
				parts.Add($"{AgentPylons.TypeName(p)} {P(new Point(p.PositionInTiles.X, p.PositionInTiles.Y))}: " + (why == null ? "reachable by the town and danger rules (the biome rule is checked at the jump)" : "blocked, " + why));
			}
			return Ok($"{list.Count} pylon(s); nearest to you is {(here.HasValue ? P(new Point(here.Value.PositionInTiles.X, here.Value.PositionInTiles.Y)) : "-")}: " + string.Join(" | ", parts));
		}
	}
}
